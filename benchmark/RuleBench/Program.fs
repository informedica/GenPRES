/// Measures the solver on the orders of a data fixture and compares two runs, so that a change to the solver can be
/// checked for the same results and timed against the build before it. It runs on demand only: CI builds it with
/// the other benchmarks and never runs it.
///
/// Run from the repository root, in Release, with dotnet run -c Release --project benchmark/RuleBench -- and then:
///
/// fixture all.yaml.gz                                      the full set of medications
/// run all.yaml.gz all.tsv                                  a run of the full set, for the times of the sample
/// sample all.yaml.gz all.tsv 6 benchmark/RuleBench/demo-orders.yaml.gz   every sixth order, as the fixture
/// run benchmark/RuleBench/demo-orders.yaml.gz result.tsv  a run of the fixture
/// compare before.tsv after.tsv                             the differing results and the times of two runs
/// picks benchmark/RuleBench/demo-orders.yaml.gz picks.tsv the value picks of the fixture that fail
///
/// When a pull request reports a comparison, the output of compare is committed with it in the file
/// benchmark/RuleBench/results/<issue number>-compare.txt, written with compare before.tsv after.tsv > and that path.
/// The run files stay outside the repository.
module RuleBench

open System
open System.Diagnostics
open System.IO
open System.IO.Compression
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions

open Informedica.Utils.Lib
open Informedica.GenUnits.Lib
open Informedica.GenSolver.Lib
open Informedica.ZIndex.Lib
open Informedica.GenOrder.Lib
open Informedica.GenOrder.Lib.Types

module FormApi = Informedica.GenForm.Lib.Api
module HashId = Informedica.GenForm.Lib.HashId
module ValueRange = Variable.ValueRange
module Minimum = ValueRange.Minimum
module Maximum = ValueRange.Maximum
module Increment = ValueRange.Increment
module ValueSet = ValueRange.ValueSet


/// A logger that writes nothing, so that logging does not count in the times.
let logger = OrderLogging.noOp


/// The start time of every order, fixed so that two runs build the same orders.
let start = DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc)


/// The milliseconds since a Stopwatch timestamp.
let elapsedMs t0 =
    float (Stopwatch.GetTimestamp() - t0) * 1000.0 / float Stopwatch.Frequency


/// Builds the fixture: the medications of every prescribable rule, for each sample patient, written as gzipped
/// medication text. The rules come from the spreadsheet that GENPRES_URL_ID names, the products from the demo cache
/// files.
module Fixture =

    /// The line that starts each entry of the fixture, followed by the key of the entry. It is a YAML comment, so the
    /// text of an entry stays a YAML document.
    [<Literal>]
    let entryStart = "# order: "


    /// The seven sample patients of the GenORDER tests, by name.
    let patients =
        [
            "premature", SamplePatients.premature
            "newBorn", SamplePatients.newBorn
            "infant", SamplePatients.infant
            "toddler", SamplePatients.toddler
            "child", SamplePatients.child
            "teenager", SamplePatients.teenager
            "adult", SamplePatients.adult
        ]


    /// Returns the key and the medication of every prescribable rule, for each sample patient.
    let medications () =
        let urlId =
            Env.getItem "GENPRES_URL_ID"
            |> Option.defaultWith (fun () -> invalidOp "GENPRES_URL_ID is not set")
        let provider = FormApi.getCachedProvider logger (Workbook.Source.UrlId urlId)

        [|
            for name, pat in patients do
                let filter = OrderContext.create logger provider pat |> OrderContext.doseFilterFor pat

                match FilterHelpers.getPrescribableRules logger provider filter with
                | Error msgs -> eprintfn $"%s{name}: no rules: %A{msgs}"
                | Ok prs ->
                    for pr in prs do
                        for i, med in pr |> Medication.fromRule logger |> Array.indexed do
                            $"%s{name}|%s{pr.DoseRule.Id |> HashId.toString}|%i{i}|%s{med.Name}", med
        |]


    /// Writes the entries, each a key and a medication text, gzipped to the file path.
    let writeEntries path entries =
        use file = File.Create path
        use zip = new GZipStream(file, CompressionLevel.SmallestSize)
        use writer = new StreamWriter(zip)

        entries
        |> Array.map (fun (key, text) -> $"%s{entryStart}%s{key}\n%s{text}")
        |> String.concat "\n"
        |> writer.Write


    /// Writes the fixture to the file path. A medication whose text does not read back is left out and counted, since
    /// the run could not build its order.
    let write path =
        if FilePath.useDemo () |> not then
            invalidOp "GENPRES_PROD is 1: the fixture is built with the demo products only"

        let meds = medications ()

        let entries =
            meds
            |> Array.choose (fun (key, med) ->
                let text = med |> MedicationText.toString

                match text |> MedicationText.fromString with
                | Ok _ -> Some(key, text)
                | Error _ -> None
            )

        entries |> writeEntries path
        printfn $"medications: %i{meds.Length}, written: %i{entries.Length}, left out: %i{meds.Length - entries.Length}"


    /// Reads the key and the medication text of every entry of the fixture at the file path.
    let read path =
        use file = File.OpenRead path
        use zip = new GZipStream(file, CompressionMode.Decompress)
        use reader = new StreamReader(zip)

        reader.ReadToEnd()
        |> fun s -> s.Split(entryStart, StringSplitOptions.RemoveEmptyEntries)
        |> Array.map (fun entry ->
            let i = entry.IndexOf '\n'
            entry[.. i - 1], entry[i + 1 ..]
        )


    /// Reads the key and the order of every entry of the fixture at fixturePath, and prints the key of each entry
    /// that gives no order.
    let orders fixturePath =
        fixturePath
        |> read
        |> Array.choose (fun (key, text) ->
            match text |> MedicationText.fromString |> Result.map (Medication.toOrder start) with
            | Ok(Ok ord) -> Some(key, ord)
            | _ ->
                eprintfn $"no order: %s{key}"
                None
        )


/// Runs the orders of the fixture through the solver and writes per order and stage the outcome, a hash of the
/// result and the time.
module Run =

    /// An order id, a new GUID in every run, which is part of the variable names.
    let orderId = Regex "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}"


    /// The line number in an exception text, which differs between two builds of the same code.
    let lineNumber = Regex ":line [0-9]+"


    /// The folder of the checkout in an exception text, up to the src folder of the Informedica projects, which differs
    /// between two checkouts.
    let sourceFolder = Regex @" in [^\r\n]*?[/\\]src[/\\](?=Informedica\.)"


    /// Hashes a text without the parts that differ between two runs of the same solver.
    let hash (s: string) =
        let s = lineNumber.Replace(orderId.Replace(s, "ID"), "")
        let s = sourceFolder.Replace(s, " in src/")

        s |> Encoding.UTF8.GetBytes |> SHA1.HashData |> Convert.ToHexStringLower


    /// The value range with every value exact, written by the values it holds, so that two value ranges with the same
    /// values give the same hash: no minimum and an inclusive minimum of 0 both hold every non-negative value, and an
    /// exclusive minimum of 0 holds every positive value. The display text of a value range leaves out the middle
    /// values of a value set with more than 10 values, so a change there would not change the hash.
    let rangeText vr =
        let text = ValueUnit.toStringDutchShort
        let min, incr, max, vs = vr |> ValueRange.getMinIncrMaxOrValueSet

        let isZeroMin isIncl m =
            m |> Minimum.isIncl = isIncl && m |> Minimum.toValueUnit |> ValueUnit.isZero

        match vr with
        | Min m when m |> isZeroMin true -> "non-negative"
        | Min m when m |> isZeroMin false -> "non-zero positive"
        | _ ->
            [
                match min |> Option.filter (isZeroMin true >> not) with
                | Some m -> $"min %b{m |> Minimum.isIncl} %s{m |> Minimum.toValueUnit |> text}"
                | None -> ()
                match incr with
                | Some i -> $"incr %s{i |> Increment.toValueUnit |> text}"
                | None -> ()
                match max with
                | Some m -> $"max %b{m |> Maximum.isIncl} %s{m |> Maximum.toValueUnit |> text}"
                | None -> ()
                match vs with
                | Some v -> $"values %s{v |> ValueSet.toValueUnit |> text}"
                | None -> ()
            ]
            |> String.concat " | "


    /// Every variable of the order with every value exact.
    let orderText ord =
        ord
        |> Order.toOrdVars
        |> List.map (fun ov -> $"%s{ov.Variable.Name |> Variable.Name.toString} %s{ov.Variable.Values |> rangeText}")
        |> String.concat "\n"


    /// Runs one stage on the order; returns the result line and the order for the next stage, or None when the stage
    /// failed.
    let stage name cmd key ord =
        let t0 = Stopwatch.GetTimestamp()

        let r =
            try
                ord |> cmd |> OrderProcessor.processPipeline logger |> Choice1Of2
            with e ->
                Choice2Of2 e

        let ms = elapsedMs t0

        let outcome, text, next =
            match r with
            | Choice1Of2(Ok o) -> "Ok", orderText o, Some o
            | Choice1Of2(Error(o, msgs)) -> "Error", $"%A{msgs}\n%s{orderText o}", None
            | Choice2Of2 e -> "Exception", $"%s{e.GetType().Name}: %s{e.Message}", None

        $"%s{key}\t%s{name}\t%s{outcome}\t%s{hash text}\t%.3f{ms}", next


    /// Runs every order of the fixture at fixturePath and writes the result lines to resultPath, with the wall time on
    /// the last line.
    let write fixturePath resultPath =
        let orders = fixturePath |> Fixture.orders

        let t0 = Stopwatch.GetTimestamp()

        let lines =
            [|
                for key, ord in orders do
                    let line1, next = ord |> stage "1-minmax" CalcMinMax key
                    line1

                    match next with
                    | None -> ()
                    | Some ord ->
                        let line2, next = ord |> stage "2-values" CalcValues key
                        line2

                        match next with
                        | None -> ()
                        | Some ord -> ord |> stage "3-solve" SolveOrder key |> fst
            |]

        let wall = elapsedMs t0
        File.WriteAllLines(resultPath, Array.append lines [| $"wall\t%.3f{wall}" |])
        printfn $"orders: %i{orders.Length}, wall: %.1f{wall / 1000.0} s"


/// Compares two result files: the stages whose outcome or hash differs, and the times.
module Compare =

    /// A stage of an order in a result file.
    type StageResult =
        {
            /// The order key and the stage name.
            Key: string * string
            /// Ok, Error or Exception.
            Outcome: string
            /// The hash of the exact values of the order, or of the error.
            Hash: string
            /// The time the stage took, in milliseconds.
            Ms: float
        }


    /// Reads the stage results and the wall time in milliseconds of the result file at the path.
    let read path =
        let lines = File.ReadAllLines path |> Array.map _.Split('\t')

        let results =
            lines
            |> Array.filter (fun cols -> cols.Length = 5)
            |> Array.map (fun cols ->
                {
                    Key = cols[0], cols[1]
                    Outcome = cols[2]
                    Hash = cols[3]
                    Ms = float cols[4]
                }
            )

        let wall =
            lines
            |> Array.tryFind (fun cols -> cols.Length = 2 && cols[0] = "wall")
            |> Option.map (fun cols -> float cols[1])
            |> Option.defaultValue 0.0

        results, wall


    /// Prints the differing stages, the time per stage and the wall time of both files, and returns the number of
    /// differing stages.
    let print beforePath afterPath =
        let before, wallBefore = read beforePath
        let after, wallAfter = read afterPath
        let afterByKey = after |> Array.map (fun r -> r.Key, r) |> Map.ofArray

        let differing =
            [
                for b in before do
                    match afterByKey |> Map.tryFind b.Key with
                    | Some a when a.Outcome = b.Outcome && a.Hash = b.Hash -> ()
                    | Some a -> $"%A{b.Key}: %s{b.Outcome} %s{b.Hash} -> %s{a.Outcome} %s{a.Hash}"
                    | None -> $"%A{b.Key}: missing after"
            ]
            @ [
                let beforeKeys = before |> Array.map _.Key |> Set.ofArray

                for a in after do
                    if beforeKeys |> Set.contains a.Key |> not then
                        $"%A{a.Key}: missing before"
            ]

        differing |> List.truncate 20 |> List.iter (printfn "%s")
        printfn $"differing stages: %i{differing.Length}"

        let seconds results stage =
            results
            |> Array.filter (fun r -> snd r.Key = stage)
            |> Array.sumBy _.Ms
            |> fun ms -> ms / 1000.0

        let row name b a = printfn $"%-10s{name} %10.1f{b} s %10.1f{a} s %8.2f{a / b}"

        printfn $"""%-10s{"stage"} %12s{"before"} %12s{"after"} %8s{"ratio"}"""

        for stage in [ "1-minmax"; "2-values"; "3-solve" ] do
            row stage (seconds before stage) (seconds after stage)

        row "wall" (wallBefore / 1000.0) (wallAfter / 1000.0)
        differing.Length


/// Takes a sample of a fixture that keeps the spread of the full fixture: within each patient and order type, the
/// orders sorted by their time in a run of the full fixture, and every n-th of them.
module Sample =

    /// The order type of a medication text, from its OrderType line.
    let orderType (text: string) =
        text.Split '\n'
        |> Array.tryFind _.StartsWith("OrderType:")
        |> Option.defaultValue ""


    /// Writes every n-th entry of the fixture at fixturePath to samplePath, with the times of the result file at
    /// resultPath.
    let write fixturePath resultPath n samplePath =
        let entries = fixturePath |> Fixture.read
        let results, _ = resultPath |> Compare.read

        let times =
            results
            |> Array.groupBy (fst << _.Key)
            |> Array.map (fun (key, rs) -> key, rs |> Array.sumBy _.Ms)
            |> Map.ofArray

        let sample =
            entries
            |> Array.groupBy (fun (key, text) -> key.Split('|')[0], text |> orderType)
            |> Array.collect (fun (_, group) ->
                group
                |> Array.sortBy (fun (key, _) -> times |> Map.tryFind key |> Option.defaultValue 0.0)
                |> Array.indexed
                |> Array.filter (fun (i, _) -> i % n = n / 2)
                |> Array.map snd
            )

        sample |> Fixture.writeEntries samplePath
        printfn $"entries: %i{entries.Length}, sample: %i{sample.Length}"


/// Applies each value of a value list that a user can pick to the orders of the fixture, one pick on the order after
/// the values stage, and writes per variable how many picks fail. A pick that fails leaves no complete order with
/// that value.
module Picks =

    /// The value lists a user picks from: the kind of the variable, the reference to it and the command that picks
    /// the nth value.
    let lists (ord: Order) =
        let name = WrappedString.Name.toString

        [
            "frq", OrderVariableReference.ScheduleFrequency, SetNthScheduleFrequency
            "orb_qty", OrderVariableReference.OrderableQuantity, SetNthOrderableQuantity
            "dos_qty", OrderVariableReference.OrderableDose DoseProperty.Quantity, SetNthOrderableDoseQuantity
            "dos_rte", OrderVariableReference.OrderableDose DoseProperty.Rate, SetNthOrderableDoseRate
            "tme", OrderVariableReference.ScheduleTime, SetNthScheduleTime

            let continuous = ord.Schedule |> Order.Schedule.isContinuous
            let more = ord.Orderable.Components |> List.length > 1

            for c in ord.Orderable.Components do
                let c' = c.Name |> name

                // the preparation lists of the client: the strength of each item, the item concentration
                // in the orderable when the schedule is not continuous and the item quantity in the
                // orderable when it is, both only for more than one component
                for i in c.Items do
                    let i' = i.Name |> name

                    $"itm_cmp_cnc %s{i'}",
                    OrderVariableReference.ItemComponentConcentration(c', i'),
                    (fun n -> SetNthItemComponentConcentration(c', i', n))

                    if more && not continuous then
                        $"itm_orb_cnc %s{i'}",
                        OrderVariableReference.ItemOrderableConcentration(c', i'),
                        (fun n -> SetNthItemOrderableConcentration(c', i', n))

                    if more && continuous then
                        $"itm_orb_qty %s{i'}",
                        OrderVariableReference.ItemOrderableQuantity(c', i'),
                        (fun n -> SetNthItemOrderableQuantity(c', i', n))

                "cmp_orb_qty",
                OrderVariableReference.ComponentOrderableQuantity c',
                (fun n -> SetNthComponentOrderableQuantity(c', n))

                "cmp_dos_qty_adj",
                OrderVariableReference.ComponentDose(c', DoseProperty.QuantityAdjust),
                (fun n -> SetNthComponentDoseQuantityAdjust(c', n))

                for i in c.Items do
                    let i' = i.Name |> name

                    for kind, p, cmd in
                        [
                            "itm_dos_qty", DoseProperty.Quantity, (fun n -> SetNthItemDoseQuantity(c', i', n))
                            "itm_dos_qty_adj",
                            DoseProperty.QuantityAdjust,
                            (fun n -> SetNthItemDoseQuantityAdjust(c', i', n))
                            "itm_dos_ptm", DoseProperty.PerTime, (fun n -> SetNthItemDosePerTime(c', i', n))
                            "itm_dos_ptm_adj",
                            DoseProperty.PerTimeAdjust,
                            (fun n -> SetNthItemDosePerTimeAdjust(c', i', n))
                            "itm_dos_rte", DoseProperty.Rate, (fun n -> SetNthItemDoseRate(c', i', n))
                        ] do
                        $"%s{kind} %s{i'}", OrderVariableReference.ItemDose(c', i', p), cmd
        ]


    /// The number of values in the value list of the variable, 0 for a variable without a list.
    let count ord ovarRef =
        match OrderProcessor.OrderVariableReference.tryGet ord ovarRef with
        | Some ovar ->
            match ovar.Variable.Values with
            | ValSet vs -> vs |> ValueSet.count
            | _ -> 0
        | None -> 0


    /// A run of white space.
    let space = Regex "\\s+"


    /// The start of an error text on one line: the case of the first solver message or the type of the exception,
    /// and what follows.
    let summary (text: string) =
        let text = space.Replace(text, " ").TrimStart('[', ' ')
        text.Substring(0, min 200 text.Length)


    /// Runs the command; returns None when it succeeds, or the start of the error text.
    let fails cmd =
        try
            match cmd |> OrderProcessor.processPipeline logger with
            | Ok _ -> None
            | Error(_, msgs) -> Some(summary $"%A{msgs}")
        with e ->
            Some(summary $"%s{e.GetType().Name} %s{e.Message}")


    /// Runs the stage on the order; returns the order, or None when the stage fails.
    let solved stage ord =
        try
            match ord |> stage |> OrderProcessor.processPipeline logger with
            | Ok ord -> Some ord
            | Error _ -> None
        with _ ->
            None


    /// Picks at most the first 10 values of each list of each order of the fixture at fixturePath and writes, for
    /// each variable with a failed pick, the order key, the variable, the picks, the failed picks and the first error
    /// case to resultPath.
    let write fixturePath resultPath =
        let orders = fixturePath |> Fixture.orders

        let results =
            [|
                for key, ord in orders do
                    match ord |> solved CalcMinMax |> Option.bind (solved CalcValues) with
                    | Some ord ->
                        for kind, ovarRef, cmd in lists ord do
                            let n = count ord ovarRef

                            if n > 1 then
                                let errors =
                                    [ 0 .. (min n 10) - 1 ]
                                    |> List.choose (fun i -> ChangeProperty(ord, cmd i) |> fails)

                                key, kind, min n 10, errors
                    | None -> ()
            |]

        let failed = results |> Array.filter (fun (_, _, _, errors) -> errors |> List.isEmpty |> not)

        failed
        |> Array.map (fun (key, kind, n, errors) ->
            $"%s{key}\t%s{kind}\t%i{n}\t%i{errors.Length}\t%s{errors |> List.head}"
        )
        |> fun lines -> File.WriteAllLines(resultPath, lines)

        let picks = results |> Array.sumBy (fun (_, _, n, _) -> n)
        let failedPicks = failed |> Array.sumBy (fun (_, _, _, errors) -> errors.Length)
        let every =
            failed
            |> Array.filter (fun (_, _, n, errors) -> errors.Length = n)
            |> Array.length

        printfn
            $"lists: %i{results.Length}, picks: %i{picks}, failed picks: %i{failedPicks}, lists with a failed pick: %i{failed.Length}, of which every pick failed: %i{every}"


[<EntryPoint>]
let main argv =
    // the environment of the shell goes before the .env file
    Env.loadDotEnv () |> ignore

    match argv with
    | [| "fixture"; path |] ->
        Fixture.write path
        0
    | [| "run"; fixturePath; resultPath |] ->
        Run.write fixturePath resultPath
        0
    | [| "sample"; fixturePath; resultPath; n; samplePath |] ->
        Sample.write fixturePath resultPath (int n) samplePath
        0
    | [| "picks"; fixturePath; resultPath |] ->
        Picks.write fixturePath resultPath
        0
    | [| "compare"; beforePath; afterPath |] -> if Compare.print beforePath afterPath = 0 then 0 else 1
    | _ ->
        [
            "usage:"
            "  fixture <fixture file>"
            "  run <fixture file> <result file>"
            "  sample <fixture file> <result file> <n> <sample file>"
            "  compare <result file> <result file>"
            "  picks <fixture file> <result file>"
        ]
        |> List.iter (eprintfn "%s")

        2
