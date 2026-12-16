// Utility script: writes every enteral and parenteral nutrition dose rule as a table with the department,
// the patient category, the generic and the totals per kg per time that the dose rule, its products and its solution
// rules allow. The totals are the nutrition totals of the Totals sheet: volume, energy, protein, carbohydrate, fat
// and the electrolytes, minerals and vitamins; the excipients are left out.
//
// The totals are calculated from the rules, without the solver. A component gets the range per kg per day of its
// own limit, narrowed by the limits of its substances divided by their concentration and by the component limit of
// a solution rule. Each total is the component range times the concentration of the substance, summed over the
// components, plus the diluent of the solution rule. A diluent with several products, such as glucose 5% to 50%,
// gives the range from the lowest to the highest concentration.
//
// A dose rule with matching solution rules gives one row for each solution rule; the column SR patient shows the
// patient category of that solution rule. The table is printed and written to nutrition-totals/nutrition-totals.tsv,
// separated by tabs, with a decimal comma. Values are rounded to 2 significant digits.
//
// Issue #2511: an overview of the configured nutrition.
//
// The rules come from the spreadsheet that GENPRES_URL_ID names, in the shell or in the .env file. The products
// come from the production cache in the data directory of the repository, unless GENPRES_PROD is set otherwise.
//
// Usage, after dotnet run build, from this directory:
//     GENPRES_LOG= dotnet fsi NutritionTotals.fsx

#I __SOURCE_DIRECTORY__

#load "load.fsx"
#r "../bin/Debug/net10.0/Informedica.GenFORM.Lib.dll"


open System
open System.IO
open System.Globalization
open Informedica.Utils.Lib
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib


module Api = Informedica.GenForm.Lib.Api
module Log = Informedica.Logging.Lib.Logging
module Limit = Informedica.GenCore.Lib.Ranges.Limit

type MinMax = Informedica.GenCore.Lib.Ranges.MinMax


/// The settings of a run: the .env file of the repository, with defaults for what it does not set.
module Settings =

    /// The root of the repository, whose data directory holds the caches.
    let genpresRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "../../.."))

    /// The directory the TSV file is written to.
    let outputDir = Path.Combine(__SOURCE_DIRECTORY__, "nutrition-totals")


    /// Loads the .env file found upward from this directory, then sets the root and the production cache when
    /// the environment does not set them. Returns the spreadsheet id of GENPRES_URL_ID, and stops the script when
    /// it is not set.
    let init () =
        Environment.CurrentDirectory <- __SOURCE_DIRECTORY__
        Env.loadDotEnv () |> ignore

        let setDefault key value =
            if Env.getItem key |> Option.isNone then
                Environment.SetEnvironmentVariable(key, value)

        setDefault "GENPRES_ROOT" genpresRoot
        setDefault "GENPRES_PROD" "1"

        match Env.getItem "GENPRES_URL_ID" with
        | Some id -> id
        | None -> invalidOp "GENPRES_URL_ID is not set: set it in the shell or in the .env file"


let urlId = Settings.init ()


/// A range of a quantity that cannot be negative: a lowest value and a highest value, None for no highest value.
type Range = { Lo: float; Hi: float option }


module Range =

    /// The range without limits.
    let any = { Lo = 0.; Hi = None }

    /// The range of the value 0.
    let zero = { Lo = 0.; Hi = Some 0. }


    /// Returns the values that lie in both ranges.
    let inter a b =
        {
            Lo = max a.Lo b.Lo
            Hi =
                match a.Hi, b.Hi with
                | Some x, Some y -> Some(min x y)
                | Some x, None
                | None, Some x -> Some x
                | None, None -> None
        }


    /// Returns the range of the sum of a value of each range.
    let add a b =
        {
            Lo = a.Lo + b.Lo
            Hi = Option.map2 (+) a.Hi b.Hi
        }


    /// Returns the range of the product of a value of each range.
    let mul a b =
        {
            Lo = a.Lo * b.Lo
            Hi =
                match a.Hi, b.Hi with
                | Some x, Some y -> Some(x * y)
                | Some 0., _
                | _, Some 0. -> Some 0.
                | _ -> None
        }


    /// Returns the range of a value of range a divided by a value of range b.
    let div a b =
        {
            Lo =
                match b.Hi with
                | Some h when h > 0. -> a.Lo / h
                | _ -> 0.
            Hi =
                match a.Hi with
                | Some h when b.Lo > 0. -> Some(h / b.Lo)
                | _ -> None
        }


    /// Multiplies both bounds of a range by a factor.
    let scale f r =
        {
            Lo = r.Lo * f
            Hi = r.Hi |> Option.map ((*) f)
        }


    /// Whether the lowest value of a range is above its highest value.
    let isEmpty r =
        match r.Hi with
        | Some h -> r.Lo > h * (1. + 1e-9) + 1e-12
        | None -> false


    /// Writes a value rounded to 2 significant digits, with a decimal comma.
    let numText (v: float) =
        let s =
            (v |> Double.fixPrecision 2).ToString("0.##########", CultureInfo.InvariantCulture)

        s.Replace(".", ",")


    /// Writes a range as "lo - hi", one value when both are equal, "lo - ?" without a highest value, and "!" before
    /// an empty range.
    let toString r =
        match r.Hi with
        | _ when r |> isEmpty -> $"! %s{numText r.Lo} - %s{numText r.Hi.Value}"
        | None -> $"%s{numText r.Lo} - ?"
        | Some h when abs (h - r.Lo) < 1e-9 -> numText h
        | Some h -> $"%s{numText r.Lo} - %s{numText h}"


/// The conversions of the limits of the rules to ranges per kg per day.
module Convert =

    let kg = Units.Weight.kiloGram
    let day = Units.Time.day


    /// Returns the unit per kg per day of a unit.
    let perKgDay u = u |> ValueUnit.per kg |> ValueUnit.per day


    /// Returns the value of a ValueUnit in the unit u, or None when the units are not in the same group.
    let toFloat u vu =
        if vu |> ValueUnit.getUnit |> ValueUnit.Group.eqsGroup u then
            vu
            |> ValueUnit.convertTo u
            |> ValueUnit.getValue
            |> Array.tryHead
            |> Option.map BigRational.toDouble
        else
            None


    /// Returns the range of a MinMax in the unit u, or None when the MinMax has no bounds in that unit.
    let ofMinMax u (mm: MinMax) =
        let bound = Option.bind (Limit.getValueUnit >> toFloat u)

        match bound mm.Min, bound mm.Max with
        | None, None -> None
        | lo, hi ->
            Some
                {
                    Lo = lo |> Option.defaultValue 0.
                    Hi = hi
                }


    /// Returns the range of the number of administrations per day of a dose rule: its frequencies, or 1 for a
    /// once only dose, or None.
    let frequency (dr: DoseRule) =
        let perDay = Units.Count.times |> ValueUnit.per day

        match dr.Frequencies with
        | Some freqs when freqs |> ValueUnit.getUnit |> ValueUnit.Group.eqsGroup perDay ->
            let values =
                freqs
                |> ValueUnit.convertTo perDay
                |> ValueUnit.getValue
                |> Array.map BigRational.toDouble

            if values |> Array.isEmpty then
                None
            else
                Some
                    {
                        Lo = values |> Array.min
                        Hi = values |> Array.max |> Some
                    }
        | _ ->
            match dr.DoseType with
            | Once _
            | OnceTimed _ -> Some { Lo = 1.; Hi = Some 1. }
            | _ -> None


    /// Returns the range per kg per day in unit u that a DoseLimit allows: its dose per kg per time, its rate per
    /// kg, and its dose per kg times the frequency, each when given. Returns None without any of them.
    let doseLimitPerDay freq u (dl: DoseLimit) =
        [
            dl.PerTimeAdjust |> ofMinMax (perKgDay u)
            dl.RateAdjust |> ofMinMax (perKgDay u)
            match dl.QuantityAdjust |> ofMinMax (u |> ValueUnit.per kg), freq with
            | Some q, Some f -> Some(Range.mul q f)
            | _ -> None
        ]
        |> List.choose id
        |> List.fold (fun acc r -> acc |> Option.map (Range.inter r) |> Option.orElse (Some r)) None


/// One component of an order: its unit, its range per kg per day and its products.
type Part =
    {
        Name: string
        Unit: Unit
        Quantity: Range
        Products: ProductComponent[]
    }


module Part =

    /// Returns the range of the concentration of a substance in the products of a part, in unit u per unit of the
    /// part. A product without the substance has the concentration 0.
    let concentration u name part =
        let concs =
            part.Products
            |> Array.map (fun p ->
                p.Substances
                |> Array.tryFind (fun s -> s.Name |> String.equalsCapInsens name)
                |> Option.bind _.Concentration
                |> Option.bind (Convert.toFloat (u |> ValueUnit.per part.Unit))
                |> Option.defaultValue 0.
            )

        if concs |> Array.isEmpty then
            Range.zero
        else
            {
                Lo = concs |> Array.min
                Hi = concs |> Array.max |> Some
            }


    /// Returns the total per kg per day of the part for a totals name in unit u: the volume of the part in mL for
    /// the name volume, else the quantity times the concentration of the substance.
    let total name u part =
        if name |> String.equalsCapInsens "volume" then
            match ValueUnit.singleWithUnit part.Unit 1N |> Convert.toFloat u with
            | Some f -> part.Quantity |> Range.scale f
            | None -> Range.zero
        else
            part |> concentration u name |> Range.mul part.Quantity


/// The rows of the table.
module Table =

    /// The name of a substance that a DoseLimit is for, or None for a limit of a component or the orderable.
    let substanceName (dl: DoseLimit) =
        match dl.DoseLimitTarget with
        | SubstanceLimitTarget s -> Some s
        | _ -> None


    /// Returns the dilution limit of a solution rule for the component with the name, if any.
    let dilutionLimit name (sr: SolutionRule) =
        sr.DilutionLimits
        |> Array.tryFind (fun dl ->
            match dl.DilutionLimitTarget with
            | DilutionTarget.Component c -> c |> String.equalsCapInsens name
            | DilutionTarget.Substance _ -> false
        )


    /// Returns the part of a component limit: the range of its own limit, narrowed by the component limit of the
    /// solution rule and by each substance limit divided by the concentration of the substance.
    let ofComponent freq (sr: SolutionRule option) (cl: ComponentLimit) =
        let unit =
            match cl.Limit with
            | Some dl when dl.DoseUnit <> NoUnit -> dl.DoseUnit
            | _ ->
                cl.Products
                |> Array.tryHead
                |> Option.map _.FormUnit
                |> Option.defaultValue Units.Volume.milliLiter

        let part =
            {
                Name = cl.Name
                Unit = unit
                Quantity = Range.any
                Products = cl.Products
            }

        let own = cl.Limit |> Option.bind (Convert.doseLimitPerDay freq unit)

        let fromSolution =
            sr
            |> Option.bind (dilutionLimit cl.Name)
            |> Option.bind (fun dl ->
                match dl.QuantityAdjust |> Convert.ofMinMax (unit |> ValueUnit.per Convert.kg), freq with
                | Some q, Some f -> Some(Range.mul q f)
                | _ -> None
            )

        let fromSubstances =
            cl.SubstanceLimits
            |> Array.choose (fun sl ->
                match sl |> substanceName, sl |> Convert.doseLimitPerDay freq sl.DoseUnit with
                | Some name, Some range -> Range.div range (part |> Part.concentration sl.DoseUnit name) |> Some
                | _ -> None
            )
            |> Array.toList

        let quantity =
            [ own; fromSolution ] |> List.choose id |> List.append fromSubstances |> List.fold Range.inter Range.any

        { part with Quantity = quantity }


    /// Returns the diluent part of a solution rule: the diluents that have a dilution limit, with the range of that
    /// limit, or None when no diluent has one. GenFORM gives the diluent row of the rule one dilution limit for each
    /// diluent, named after the generic of the diluent, all with the same range.
    let ofDiluent freq (sr: SolutionRule) =
        let ml = Units.Volume.milliLiter

        let limited =
            sr.Diluents
            |> Array.choose (fun p -> sr |> dilutionLimit p.Generic |> Option.map (fun dl -> p, dl))

        match limited |> Array.tryHead, freq with
        | Some(_, dl), Some f ->
            dl.QuantityAdjust
            |> Convert.ofMinMax (ml |> ValueUnit.per Convert.kg)
            |> Option.map (fun q ->
                {
                    Name = "diluent"
                    Unit = ml
                    Quantity = Range.mul q f
                    Products = limited |> Array.map fst
                }
            )
        | _ -> None


    /// A column of totals: a name of the Totals sheet with its unit and time unit.
    type Column = { Name: string; Unit: Unit; Time: Unit }


    /// Returns the columns of the nutrition totals, in the order of the Totals sheet, without the excipients.
    let columns (totals: TotalsData[]) =
        totals
        |> Array.filter (fun t -> t.Item |> TotalItem.kind <> TotalKind.Excipient)
        |> Array.choose (fun t ->
            match t.Unit, t.TimeUnit with
            | Some u, Some tu -> Some { Name = t.Name; Unit = u; Time = tu }
            | _ -> None
        )
        |> Array.distinct


    /// The header of a column, such as "eiwit g/kg/dag".
    let header c =
        let u =
            c.Unit
            |> ValueUnit.per Convert.kg
            |> ValueUnit.per c.Time
            |> ValueUnit.unitToReadableDutchString

        $"%s{c.Name} %s{u}"


    /// Returns the total of a column over the parts, converted from per day to the time unit of the column.
    let total parts volume c =
        let perDay =
            if c.Name |> String.equalsCapInsens "volume" then
                volume
            else
                parts |> List.map (Part.total c.Name c.Unit) |> List.fold Range.add Range.zero

        let factor =
            ValueUnit.singleWithUnit (Convert.perKgDay c.Unit) 1N
            |> Convert.toFloat (c.Unit |> ValueUnit.per Convert.kg |> ValueUnit.per c.Time)
            |> Option.defaultValue 1.

        perDay |> Range.scale factor


    /// Returns the departments of a nutrition dose rule: its own department, or else the departments of the rule
    /// set rows of its category that allow its generic, "alle" for a row without a department.
    let departments (rows: RuleSetData[]) category generic (dr: DoseRule) =
        match dr.PatientCategory.Department with
        | Some d -> d
        | None ->
            rows
            |> Array.filter (fun r ->
                r.Category = (category |> RuleSetKind.Nutrition |> RuleSet.kindName)
                && r.Indication |> String.equalsCapInsens dr.Indication
                && (r.Generic |> String.isNullOrWhiteSpace || r.Generic |> String.equalsCapInsens generic)
            )
            |> Array.map (fun r -> r.Department |> Option.defaultValue "alle")
            |> Array.distinct
            |> String.concat ", "


    /// Returns the Dutch name of the kind of a dose type, without its dose text.
    let doseTypeText =
        function
        | Once _ -> "eenmalig"
        | OnceTimed _ -> "eenmalig over tijd"
        | Discontinuous _ -> "onderhoud"
        | Timed _ -> "over tijd"
        | Continuous _ -> "continu"
        | NoDoseType -> ""


    /// Returns the access of a row: the access of the solution rule, else the access of the dose rule, as CVL or
    /// PVL, or an empty text for any access.
    let accessText (sr: SolutionRule option) (dr: DoseRule) =
        match sr |> Option.map _.PatientCategory.Access with
        | Some access when access <> AnyAccess -> access
        | _ -> dr.PatientCategory.Access
        |> Product.Location.toString


    /// Prints a patient category without its department.
    let patientText (pc: PatientCategory) =
        { pc with Department = None } |> PatientCategory.toString


    /// Returns the solution rules that can apply to the same patient, generic, route and dose type as the dose
    /// rule. A solution rule with a dose text applies only to a dose rule with the same dose text, as in GenFORM.
    let solutionRules (srs: SolutionRule[]) generic (dr: DoseRule) =
        srs
        |> Array.filter (fun sr ->
            sr.Generic |> String.equalsCapInsens generic
            && sr.Route |> String.equalsCapInsens dr.Route
            && PatientCategory.canShare sr.PatientCategory dr.PatientCategory
            && (sr.DoseType = NoDoseType
                || if sr.DoseType |> DoseType.getText |> String.isNullOrWhiteSpace then
                       DoseType.eqsType sr.DoseType dr.DoseType
                   else
                       DoseType.eqs sr.DoseType dr.DoseType)
        )


    /// Returns the rows of a nutrition dose rule: the cells before the totals and the totals of each column.
    let rows rsRows srs (cols: Column[]) category (dr: DoseRule) =
        let generic = dr.Generic.Label |> GenericLabel.toString
        let freq = dr |> Convert.frequency

        let row (sr: SolutionRule option) =
            let ml = Units.Volume.milliLiter
            let parts = dr.ComponentLimits |> Array.map (ofComponent freq sr) |> Array.toList
            let volumeOf ps = ps |> List.map (Part.total "volume" ml) |> List.fold Range.add Range.zero

            let solutionVolume =
                match
                    sr
                    |> Option.bind (fun sr ->
                        sr.SolutionLimit.VolumeAdjust |> Convert.ofMinMax (ml |> ValueUnit.per Convert.kg)
                    ),
                    freq
                with
                | Some v, Some f -> Some(Range.mul v f)
                | _ -> None

            // without a limit on the diluent, the diluent is the rest of the volume of the solution
            let diluent =
                match sr |> Option.bind (ofDiluent freq), sr, solutionVolume with
                | Some d, _, _ -> Some d
                | None, Some sr, Some v when sr.Diluents |> Array.isEmpty |> not ->
                    let cmps = parts |> volumeOf

                    Some
                        {
                            Name = "diluent"
                            Unit = ml
                            Quantity =
                                {
                                    Lo = cmps.Hi |> Option.map (fun h -> max 0. (v.Lo - h)) |> Option.defaultValue 0.
                                    Hi = v.Hi |> Option.map (fun h -> max 0. (h - cmps.Lo))
                                }
                            Products = sr.Diluents
                        }
                | _ -> None

            let allParts = parts @ (diluent |> Option.toList)

            let volume =
                match solutionVolume with
                | Some v -> Range.inter (allParts |> volumeOf) v
                | None -> allParts |> volumeOf

            let notes =
                [
                    for p in parts do
                        if p.Quantity.Hi.IsNone then $"%s{p.Name}: geen maximum"
                        if p.Quantity |> Range.isEmpty then $"%s{p.Name}: limieten sluiten elkaar uit"
                ]
                |> String.concat "; "

            [
                yield
                    dr
                    |> departments rsRows category generic
                yield category |> RuleSetKind.Nutrition |> RuleSet.kindName
                yield dr.PatientCategory |> patientText
                yield dr.ScheduleText
                yield generic
                yield dr.Route
                yield dr.DoseType |> doseTypeText
                yield accessText sr dr
                yield
                    match sr |> Option.map (_.PatientCategory >> PatientCategory.toString) with
                    | Some "" -> "alle patiënten"
                    | Some t -> t
                    | None -> ""
                for c in cols do
                    yield total allParts volume c |> Range.toString
                yield notes
            ]

        match dr |> solutionRules srs generic with
        | [||] -> [ row None ]
        | srs -> srs |> Array.map Some |> Array.map row |> Array.toList


    /// The headers of the cells before the totals and after them.
    let headers cols =
        [
            "Afdeling"
            "Categorie"
            "Patiënt"
            "Schema"
            "Generiek"
            "Route"
            "Doseertype"
            "Toegang"
            "SR patiënt"
            yield! cols |> Array.map header
            "Opmerkingen"
        ]


let provider = Workbook.Source.UrlId urlId |> Api.getCachedProvider Log.noOp

let ruleSetRows = provider.Get Resources.Keys.ruleSetData
let ruleSets = ruleSetRows |> RuleSet.ofData
let solutionRules = provider |> Api.getSolutionRules
let columns = provider |> Api.getTotals |> Table.columns


let nutritionRules =
    provider
    |> Api.getDoseRules
    |> Array.choose (fun dr ->
        RuleSet.nutritionCategoryOf
            ruleSets
            (Some dr.Indication)
            (dr.Generic.Label |> GenericLabel.toString |> Some)
        |> Option.map (fun c -> c, dr)
    )
    |> Array.sortBy (fun (c, dr) ->
        RuleSet.categories |> Array.findIndex ((=) c),
        dr.Generic.Label |> GenericLabel.toString,
        dr.PatientCategory |> PatientCategory.sortBy
    )


let table =
    [
        Table.headers columns
        for c, dr in nutritionRules do
            yield! dr |> Table.rows ruleSetRows solutionRules columns c
    ]


/// Returns a cell for the TSV file: a tab or a line break in the text becomes a space.
let tsvCell (s: string) = s.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")


Directory.CreateDirectory Settings.outputDir |> ignore
let tsvPath = Path.Combine(Settings.outputDir, "nutrition-totals.tsv")

table
|> List.map (List.map tsvCell >> String.concat "\t")
|> fun lines -> File.WriteAllLines(tsvPath, lines, Text.UTF8Encoding(true))

for line in table do
    line |> String.concat " | " |> printfn "%s"

printfn $"\n%i{nutritionRules.Length} dose rules, %i{table.Length - 1} rows, written to %s{tsvPath}"
