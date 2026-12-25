// Plays the commands the client sends through the server api composed in this process, without a
// browser or HTTP. A run takes a patient and filter picks by name, selects the
// dose rules with the filter commands, selects a scenario, and then sets the frequency and the dose
// quantity, the dose rate and the component quantities to their median until the order is solved.
// The runs are written to a markdown file in replay-results, which git does not track. The clock is
// fixed, so the ages of the test patients are the same on every day.
//
// Build first (dotnet run build). The rules come from the spreadsheet that GENPRES_URL_ID names, and
// the G-Standaard cache from the data directory of this repository. Run it from this directory with
// GENPRES_LOG empty, so the server logs stay off the console:
//
//   GENPRES_LOG= GENPRES_URL_ID=<spreadsheet id> dotnet fsi ScenarioReplay.fsx

#I __SOURCE_DIRECTORY__
System.Environment.CurrentDirectory <- __SOURCE_DIRECTORY__

#load "load.fsx"
#r "../../Informedica.GenPRES.Client.Core/bin/Debug/net10.0/Informedica.GenPRES.Client.Core.dll"


open System
open System.IO
open System.Security.Cryptography
open Informedica.Utils.Lib
open Informedica.GenPRES.Shared
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Api
open ServerApi


module Ctx = Models.OrderContext
module Display = Informedica.GenPRES.Client.Core.Models.OrderDisplay
module GenFormApi = Informedica.GenForm.Lib.Api
module Log = Informedica.Logging.Lib.Logging


/// The settings of a replay: the fixed time and where the rules and the G-Standaard cache come from.
module Settings =

    /// The time a replay is played at, in UTC.
    let now = DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc)


    /// The application root whose data directory holds the G-Standaard cache: the root of this repository.
    let genpresRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "../../.."))

    /// The spreadsheet with the rules, which GENPRES_URL_ID names.
    let urlId =
        match Env.getItem "GENPRES_URL_ID" with
        | Some id -> id
        | None -> invalidOp "GENPRES_URL_ID is not set; set it to the id of the spreadsheet with the rules"

    /// The directory the markdown reports are written to.
    let outputDir = Path.Combine(__SOURCE_DIRECTORY__, "replay-results")


// The root and the production cache must be set before anything resolves the application path.
Environment.SetEnvironmentVariable("GENPRES_ROOT", Settings.genpresRoot)
Environment.SetEnvironmentVariable("GENPRES_PROD", "1")


/// The server api composed in this process, as the server composes it, without a session.
module Server =

    let provider =
        lazy (Workbook.Source.UrlId Settings.urlId |> GenFormApi.getCachedProvider Log.noOp)


    let private noCookie: SessionCookie =
        {
            read = fun () -> None
            write = ignore
            delete = ignore
        }


    let private noStateCookie: LaunchStateCookie =
        {
            read = fun _ -> None
            write = ignore
        }


    let private noEnrolment: EnrolmentCookie =
        {
            read = fun () -> None
            write = fun _ _ -> ()
            delete = ignore
        }


    let private settings departments locations : ServerSettings =
        {
            Language = Localization.Dutch
            IsDemo = false
            Departments = departments |> Array.map Some
            Locations = locations
            DefaultLocation = None
            Help = Map.empty
        }


    let api =
        lazy
            (let env =
                Adapters.makeAppEnvWithSources
                    // the stub EHR patients and the stub registry
                    None
                    None
                    false
                    None
                    None
                    (LocalDate.defaultZone ())
                    Session.defaultIdleLifetime
                    (LaunchSeal.newKey RandomNumberGenerator.GetBytes)
                    (StubDirectory.make (fun () -> Settings.now) PublicKey.randomId)
                    (StubMail.make ()).port
                    provider.Value

             CompositionRoot.compose (fun () -> None) settings env noCookie noStateCookie noEnrolment)


    /// Sends an order view command with the order context, as the client does, and waits for the reply.
    let send cmd ctx =
        {
            Opened = None
            Command = OrderContextCommand.Command(cmd, ctx)
        }
        |> api.Value.processOrderContext
        |> Async.RunSynchronously
        |> Result.map _.Response


    /// Sends the patient data and returns them completed by the server with the estimates.
    let completePatient pat =
        {
            Opened = None
            Command = PatientDataCommand.ChangePatientData pat
        }
        |> api.Value.processPatientData
        |> Async.RunSynchronously
        |> Result.map _.Response


/// The test patients of the stub launch page, found by a short name such as toddler or neo-26wk.
module TestPatient =

    module ServerPatient = ServerApi.Patient


    /// The short name of a test patient: its id without the department, such as toddler for ick-toddler.
    let shortName (tp: StubEhrPatient.TestPatient) =
        match tp.Id.Split('-', 2) with
        | [| "ick"; rest |] -> rest
        | _ -> tp.Id


    let names () =
        StubEhrPatient.testPatients |> List.map shortName |> String.concat ", "


    /// Returns the patient data of the test patient with the short name, the id or the name, measured today,
    /// as the stub EHR reads it.
    let find (name: string) =
        let eq (a: string) = String.Equals(a, name.Trim(), StringComparison.OrdinalIgnoreCase)
        let today = Settings.now |> LocalDate.ofUtc (LocalDate.defaultZone ())

        StubEhrPatient.testPatients
        |> List.tryFind (fun tp -> eq (shortName tp) || eq tp.Id || eq tp.Name)
        |> function
            | Some tp -> tp |> StubEhrPatient.testPatient today |> _.Data |> ServerPatient.ofPatientData
            | None -> invalidArg (nameof name) $"no test patient '%s{name}'; the test patients are: %s{names ()}"


/// The filter picks by name; a pick left empty is tried with every option. Scenario picks one scenario,
/// counted from 0; None plays every scenario.
type Pick =
    {
        Indication: string option
        Generic: string option
        Route: string option
        Form: string option
        DoseType: string option
        Scenario: int option
    }


module Pick =

    let empty =
        {
            Indication = None
            Generic = None
            Route = None
            Form = None
            DoseType = None
            Scenario = None
        }


    let generic name = { empty with Generic = Some name }


/// One command of a run and what came back.
type Step =
    {
        Command: string
        Outcome: string
        Context: OrderContext
    }


/// One play of the commands: from the empty context to a solved order, or to where it stopped.
type Run =
    {
        Steps: Step list
        Context: OrderContext
        Stopped: string option
    }


/// Reads the filter fields of a context and plays the commands of the filter, the scenario and the medians.
module Replay =

    let doseTypeKind =
        function
        | Once s -> "once", s
        | Discontinuous s -> "discontinuous", s
        | Continuous s -> "continuous", s
        | Timed s -> "timed", s
        | OnceTimed s -> "oncetimed", s
        | NoDoseType -> "none", ""


    let doseTypeText dt =
        match dt |> doseTypeKind with
        | kind, "" -> kind
        | kind, label -> $"%s{kind} %s{label}"


    /// Tells whether a name the user wrote picks the option: equal without case, and for a dose type also
    /// the kind or the label alone.
    let picks field (name: string) (option: string) =
        let eq (a: string) (b: string) = String.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase)

        match field with
        | Ctx.FilterField.DoseType ->
            let parts = option.Split(' ', 2)
            eq name option || eq name parts[0] || (parts.Length = 2 && eq name parts[1])
        | _ -> eq name option


    let options field (f: Filter) =
        match field with
        | Ctx.FilterField.Indication -> f.Indications
        | Ctx.FilterField.Generic -> f.Generics
        | Ctx.FilterField.Route -> f.Routes
        | Ctx.FilterField.Form -> f.Forms
        | Ctx.FilterField.DoseType -> f.DoseTypes |> Array.map doseTypeText


    let chosen field (f: Filter) =
        match field with
        | Ctx.FilterField.Indication -> f.Indication
        | Ctx.FilterField.Generic -> f.Generic
        | Ctx.FilterField.Route -> f.Route
        | Ctx.FilterField.Form -> f.Form
        | Ctx.FilterField.DoseType -> f.DoseType |> Option.map doseTypeText


    let wanted field (p: Pick) =
        match field with
        | Ctx.FilterField.Indication -> p.Indication
        | Ctx.FilterField.Generic -> p.Generic
        | Ctx.FilterField.Route -> p.Route
        | Ctx.FilterField.Form -> p.Form
        | Ctx.FilterField.DoseType -> p.DoseType


    let refusalText (r: OrderContextRefusal) = $"refused: %A{r}"


    /// Sends a command and adds the step; returns the steps and the context of the answer, or the reason
    /// the command did not give a context.
    let play cmd (steps: Step list) ctx =
        let text = OrderViewCommand.toString (cmd, ctx)

        match Server.send cmd ctx with
        | Ok(OrderContextResponse.Evaluated(next, _)) ->
            let step =
                {
                    Command = text
                    Outcome = "evaluated"
                    Context = next
                }

            Ok(steps @ [ step ], next)
        | Ok(OrderContextResponse.Refused(same, reason)) ->
            let step =
                {
                    Command = text
                    Outcome = refusalText reason
                    Context = same
                }

            Error(steps @ [ step ], same, refusalText reason)
        | Error msgs ->
            let msg = msgs |> String.concat "; "

            let step =
                {
                    Command = text
                    Outcome = $"error: %s{msg}"
                    Context = ctx
                }

            Error(steps @ [ step ], ctx, $"error: %s{msg}")


    let stopped (steps, ctx, why) =
        {
            Steps = steps
            Context = ctx
            Stopped = Some why
        }


    /// The next filter field to pick: first a field the pick names, then any other field with more than one
    /// option, in the order of the filter steps.
    let nextField pick (ctx: OrderContext) =
        let unpicked =
            Ctx.chain ctx
            |> List.concat
            |> List.filter (fun fld ->
                chosen fld ctx.Filter |> Option.isNone && (options fld ctx.Filter).Length > 1
            )

        unpicked
        |> List.tryFind (fun fld -> wanted fld pick |> Option.isSome)
        |> Option.orElse (unpicked |> List.tryHead)


    /// Picks the filter fields by name and tries every option of a field the pick leaves empty. Returns one
    /// leaf per dose rule selection, with the steps that led to it.
    let rec selectRules pick (steps, ctx) =
        match nextField pick ctx with
        | None -> [ Ok(steps, ctx) ]
        | Some fld ->
            let opts = options fld ctx.Filter

            let nths =
                match wanted fld pick with
                | Some name ->
                    match opts |> Array.tryFindIndex (picks fld name) with
                    | Some i -> Ok [ i ]
                    | None ->
                        let all = opts |> String.concat ", "
                        Error $"no %A{fld} option '%s{name}' among: %s{all}"
                | None -> Ok [ 0 .. opts.Length - 1 ]

            match nths with
            | Error msg -> [ Error(steps, ctx, msg) ]
            | Ok nths ->
                nths
                |> List.collect (fun n ->
                    match play (OrderViewCommand.SetNthFilterProperty(fld, n)) steps ctx with
                    | Ok next -> selectRules pick next
                    | Error e -> [ Error e ]
                )


    /// The median command for the first value of dose, administration or preparation that is not solved:
    /// the frequency and the dose quantity, then the dose rate, then the quantity of each component.
    /// Commands in tried were refused or changed nothing and are passed over.
    let nextMedian tried (ord: Order) =
        let s = ord.Schedule
        let unsolved = Display.OrderVariable.isSolved >> not

        [
            if (s.IsDiscontinuous || s.IsTimed) && unsolved s.Frequency then
                OrderViewCommand.SetMedianScheduleFrequencyProperty
            if unsolved ord.Orderable.Dose.Quantity then
                OrderViewCommand.SetMedianOrderableDoseQuantityProperty
            if (s.IsContinuous || s.IsOnceTimed || s.IsTimed) && unsolved ord.Orderable.Dose.Rate then
                OrderViewCommand.SetMedianOrderableDoseRateProperty
            for c in ord.Orderable.Components do
                if unsolved c.OrderableQuantity then
                    OrderViewCommand.SetMedianComponentOrderableQuantityProperty c.Name
        ]
        |> List.tryFind (fun cmd -> tried |> Set.contains (OrderViewCommand.toString (cmd, Ctx.empty)) |> not)


    let orderOf (ctx: OrderContext) =
        ctx.Scenarios |> Array.tryExactlyOne |> Option.map _.Order


    /// Sets the medians until the order is solved or no median command is left.
    let solve (steps, ctx) =
        let rec loop tried steps ctx =
            match orderOf ctx with
            | None -> stopped (steps, ctx, "no single scenario")
            | Some ord when ord |> Display.isSolved ->
                {
                    Steps = steps
                    Context = ctx
                    Stopped = None
                }
            | Some ord ->
                match nextMedian tried ord with
                | None -> stopped (steps, ctx, "not solved, no median command left")
                | Some cmd ->
                    let key = OrderViewCommand.toString (cmd, Ctx.empty)
                    let tried = tried |> Set.add key

                    match play cmd steps ctx with
                    | Ok(steps, next) -> loop tried steps next
                    | Error(steps, same, _) -> loop tried steps same

        loop Set.empty steps ctx


    /// Plays the scenario the pick names, or every scenario, from a dose rule selection.
    let scenarios pick (steps, ctx: OrderContext) =
        match ctx.Scenarios with
        | [||] -> [ stopped (steps, ctx, "no scenarios") ]
        | [| _ |] -> [ solve (steps, ctx) ]
        | scs ->
            let nths =
                match pick.Scenario with
                | Some n -> [ n ]
                | None -> [ 0 .. scs.Length - 1 ]

            nths
            |> List.map (fun n ->
                match play (OrderViewCommand.SelectNthOrderScenario n) steps ctx with
                | Ok next -> solve next
                | Error e -> stopped e
            )


    /// Plays a pick for the patient data: the new patient as the client sends it, the filter, the
    /// scenarios and the medians.
    let runPick (pat: PatientData) pick =
        let start = { Ctx.empty with PatientData = pat }

        match play OrderViewCommand.ClearAllFilterProperty [] start with
        | Error e -> [ stopped e ]
        | Ok first ->
            selectRules pick first
            |> List.collect (
                function
                | Ok leaf -> scenarios pick leaf
                | Error e -> [ stopped e ]
            )


/// Renders the runs as markdown.
module Markdown =

    let cell (s: string) =
        s.Replace("|", "\\|").Replace("\n", " ").Trim()


    // The numbers are Dutch, as the units of the order are.
    let value (ovar: OrderVariable) =
        ovar.Variable |> Display.Variable.renderValue Localization.Dutch 3 |> cell


    let textItem =
        function
        | Normal s -> s
        | Bold s -> $"**%s{s}**"
        | Italic s -> $"*%s{s}*"


    let textBlock =
        let items xs = xs |> Array.map textItem |> String.concat ""

        function
        | Valid xs -> items xs
        | Caution xs -> $"[caution] %s{items xs}"
        | Warning xs -> $"[warning] %s{items xs}"
        | Alert xs -> $"[alert] %s{items xs}"


    let textLines (tbs: TextBlock[][]) =
        tbs
        |> Array.map (Array.map textBlock >> String.concat " ")
        |> Array.filter (String.IsNullOrWhiteSpace >> not)
        |> Array.map (fun l -> $"- %s{l}")


    let patient (pat: PatientData) =
        let age =
            pat.Age
            |> Option.map (fun a -> $"%i{a.Years} y %i{a.Months} m %i{a.Weeks} w %i{a.Days} d")
            |> Option.defaultValue "-"

        let ga =
            match pat.GestationalAge with
            | GestationalAge.NoGestationalAge -> "-"
            | ga -> $"%A{ga}"

        let pma =
            pat.PostMenstrualAge
            |> Option.map (fun a -> $"%i{a.Weeks} w %i{a.Days} d")
            |> Option.defaultValue "-"

        let grams (w: Weight) =
            match w.Measured, w.Estimated with
            | Some m, _ -> $"%i{m} g (measured)"
            | None, Some e -> $"%i{e} g (estimated)"
            | None, None -> "-"

        let cms (h: Height) =
            match h.Measured, h.Estimated with
            | Some m, _ -> $"%i{m} cm (measured)"
            | None, Some e -> $"%i{e} cm (estimated)"
            | None, None -> "-"

        let bsa =
            pat.BodySurfaceArea |> Option.map (fun b -> $"%.2f{b} m2") |> Option.defaultValue "-"

        let access = pat.Access |> List.map (sprintf "%A") |> String.concat ", "
        let renal = pat.RenalFunction |> Option.map (sprintf "%A") |> Option.defaultValue "-"
        let dep = pat.Department |> Option.defaultValue "-"

        [
            "| Age | Gest. age | PMA | Weight | Height | BSA | Gender | Access | Renal | Department |"
            "|---|---|---|---|---|---|---|---|---|---|"
            $"| %s{age} | %s{cell ga} | %s{pma} | %s{grams pat.Weight} | %s{cms pat.Height} | %s{bsa} | %A{pat.Gender} | %s{access} | %s{cell renal} | %s{dep} |"
        ]


    let selection (ctx: OrderContext) =
        let f = ctx.Filter
        let o = Option.defaultValue "-"

        let sc =
            ctx.Scenarios |> Array.tryExactlyOne |> Option.map _.Name |> Option.defaultValue "-"

        [
            o f.Indication
            o f.Generic
            o f.Route
            o f.Form
            f.DoseType |> Option.map Replay.doseTypeText |> o
            sc
        ]
        |> List.map cell


    let steps (run: Run) =
        [
            "| # | Command | Outcome | Frequency | Dose quantity | Dose rate | Orderable quantity | Component quantity | Solved |"
            "|---|---|---|---|---|---|---|---|---|"
            for i, s in run.Steps |> List.indexed do
                match Replay.orderOf s.Context with
                | Some ord ->
                    let cmps =
                        ord.Orderable.Components
                        |> Array.map (fun c -> $"%s{c.Name}: %s{value c.OrderableQuantity}")
                        |> String.concat "<br>"

                    let solved = if ord |> Display.isSolved then "yes" else "no"

                    $"| %i{i + 1} | %s{cell s.Command} | %s{cell s.Outcome} | %s{value ord.Schedule.Frequency} | %s{value ord.Orderable.Dose.Quantity} | %s{value ord.Orderable.Dose.Rate} | %s{value ord.Orderable.OrderableQuantity} | %s{cmps} | %s{solved} |"
                | None ->
                    $"| %i{i + 1} | %s{cell s.Command} | %s{cell s.Outcome} | | | | | | |"
        ]


    let scenarioText (ctx: OrderContext) =
        match ctx.Scenarios |> Array.tryExactlyOne with
        | None -> []
        | Some sc ->
            [
                "**Prescription**"
                yield! textLines sc.Prescription
                ""
                "**Preparation**"
                yield! textLines sc.Preparation
                ""
                "**Administration**"
                yield! textLines sc.Administration
                if sc.Notices |> List.isEmpty |> not then
                    ""
                    let notices = sc.Notices |> List.map (sprintf "%A") |> String.concat ", "
                    $"**Notices:** %s{notices}"
            ]


    let outcome (run: Run) =
        match run.Stopped with
        | None -> "solved"
        | Some why -> why


    /// Numbers the runs from 1 across the patients, in the order they were played.
    let numbered (cases: (PatientData * Run list) list) =
        cases
        |> List.mapFold
            (fun first (pat, runs) ->
                let runs = runs |> List.mapi (fun i run -> first + i + 1, run)
                (pat, runs), first + runs.Length
            )
            0
        |> fst


    let report title (cases: (PatientData * Run list) list) =
        [
            $"# %s{title}"
            ""
            let at = Settings.now.ToString "yyyy-MM-dd HH:mm"
            $"Played at %s{at} UTC; rules from spreadsheet %s{Settings.urlId}; G-Standaard cache of %s{Settings.genpresRoot}."
            for pat, runs in numbered cases do
                ""
                "## Patient"
                ""
                yield! patient pat
                ""
                "| Run | Indication | Generic | Route | Form | Dose type | Scenario | Commands | Outcome |"
                "|---|---|---|---|---|---|---|---|---|"

                for no, run in runs do
                    let cols = selection run.Context |> String.concat " | "
                    $"| [%i{no}](#run-%i{no}) | %s{cols} | %i{run.Steps.Length} | %s{cell (outcome run)} |"

                for no, run in runs do
                    let sel = selection run.Context |> List.filter ((<>) "-") |> String.concat " · "
                    ""
                    $"### Run %i{no}"
                    ""
                    $"%s{sel}. Outcome: **%s{outcome run}**."
                    ""
                    yield! steps run
                    ""
                    yield! scenarioText run.Context
        ]
        |> String.concat "\n"


/// Plays the picks for each test patient, named as TestPatient.find takes it, and writes the report to the
/// output directory; returns its path.
let replay name (cases: (string * Pick list) list) =
    let played =
        cases
        |> List.map (fun (patient, picks) ->
            match patient |> TestPatient.find |> Server.completePatient with
            | Error msgs -> invalidOp $"""the patient data were not accepted: %s{msgs |> String.concat "; "}"""
            | Ok pat -> pat, picks |> List.collect (Replay.runPick pat)
        )

    Directory.CreateDirectory Settings.outputDir |> ignore
    let path = Path.Combine(Settings.outputDir, $"%s{name}.md")
    File.WriteAllText(path, Markdown.report name played)
    path


// Example: paracetamol for the toddler, every indication, route, form and dose type.
replay "paracetamol-toddler" [ "toddler", [ Pick.generic "paracetamol" ] ]
