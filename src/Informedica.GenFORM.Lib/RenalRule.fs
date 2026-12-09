namespace Informedica.GenForm.Lib


/// Parses the RenalRules sheet into renal rules, selects the renal rules for a patient and applies a renal rule to a
/// dose rule.
module RenalRule =

    open Informedica.Utils.Lib.BCL
    open Informedica.Utils.Lib
    open Informedica.Logging.Lib

    open Informedica.GenUnits.Lib
    open Informedica.GenCore.Lib.Ranges

    open Utils

    module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData


    /// Converts a dose reduction to and from its sheet value: repl when the renal values replace the dose limits of the
    /// dose rule, rel when the renal values are factors that scale those dose limits, and the older value abs read as
    /// repl. An unknown value logs a warning and gives no reduction, which is written as an empty text.
    module DoseReduction =

        [<Literal>]
        let REL = "rel"

        [<Literal>]
        let REPL = "repl"

        /// An older sheet value of the replacing reduction, read as well as repl.
        [<Literal>]
        let ABS = "abs"


        /// Whether a sheet value is the replacing reduction: "repl", or the old "abs", in any case.
        let isReplace s =
            s |> String.equalsCapInsens REPL || s |> String.equalsCapInsens ABS


        let fromString logger s =
            match s with
            | _ when s |> isReplace -> Replace
            | _ when s |> String.equalsCapInsens REL -> Relative
            | _ ->
                Warning $"{s} is not a valid dosereduction" |> Logging.logWarning logger
                NoReduction


        let toString =
            function
            | Replace -> REPL
            | Relative -> REL
            | NoReduction -> ""


    /// Creates a renal limit from a target, a dose reduction and the dose ranges.
    module Limit =

        /// Creates a renal limit.
        let create doseLimitTarget doseReduction quantity quantityAdjust perTime perTimeAdjust rate rateAdjust =
            {
                DoseLimitTarget = doseLimitTarget
                DoseReduction = doseReduction
                Quantity = quantity
                QuantityAdjust = quantityAdjust
                PerTime = perTime
                PerTimeAdjust = perTimeAdjust
                Rate = rate
                RateAdjust = rateAdjust
            }


    let create gen rte ind src age dt fr it rf limits : RenalRule =
        {
            Generic = gen
            Route = rte
            Indication = ind
            Source = src
            Age = age
            RenalFunction = rf
            DoseType = dt
            Frequencies = fr
            IntervalTime = it
            RenalLimits = limits
        }


    let parseRenalRuleData (data: string[][]) : Result<_, Message list> =
        try
            data
            |> fun data ->
                let getColumn = data |> Array.head |> Csv.getStringColumn

                data
                |> Array.tail
                |> Array.map (fun r ->
                    let get = getColumn r >> String.trim
                    let toBrOpt = BigRational.toBrs >> Array.tryHead

                    {
                        Generic = get "Generic"
                        Route = get "Route"
                        Indication = get "Indication"
                        Source = get "Source"
                        MinAge = get "MinAge" |> toBrOpt
                        MaxAge = get "MaxAge" |> toBrOpt
                        IntDial = get "IntDial"
                        ContDial = get "ContDial"
                        PerDial = get "PerDial"
                        MinGFR = get "MinGFR" |> toBrOpt
                        MaxGFR = get "MaxGFR" |> toBrOpt
                        DoseType = get "DoseType"
                        DoseText = get "DoseText"
                        Frequencies = get "Freqs" |> BigRational.toBrs
                        DoseRed = get "DoseRed"
                        DoseUnit = get "DoseUnit"
                        AdjustUnit = get "AdjustUnit"
                        FreqUnit = get "FreqUnit"
                        RateUnit = get "RateUnit"
                        MinInterval = get "MinInt" |> toBrOpt
                        MaxInterval = get "MaxInt" |> toBrOpt
                        IntervalUnit = get "IntUnit"
                        Substance = get "Substance"
                        MinQty = get "MinQty" |> toBrOpt
                        MaxQty = get "MaxQty" |> toBrOpt
                        MinQtyAdj = get "MinQtyAdj" |> toBrOpt
                        MaxQtyAdj = get "MaxQtyAdj" |> toBrOpt
                        MinPerTime = get "MinPerTime" |> toBrOpt
                        MaxPerTime = get "MaxPerTime" |> toBrOpt
                        MinPerTimeAdj = get "MinPerTimeAdj" |> toBrOpt
                        MaxPerTimeAdj = get "MaxPerTimeAdj" |> toBrOpt
                        MinRate = get "MinRate" |> toBrOpt
                        MaxRate = get "MaxRate" |> toBrOpt
                        MinRateAdj = get "MinRateAdj" |> toBrOpt
                        MaxRateAdj = get "MaxRateAdj" |> toBrOpt
                    }
                )
            |> Ok
        with exn ->
            Result.createError "Error in RenalRule.getDetails: " exn


    let getData dataUrlId : Result<_, Message list> =
        Web.getDataFromSheet dataUrlId "RenalRules" |> parseRenalRuleData


    let fromTupleInclExcl = MinMax.fromTuple Inclusive Exclusive


    let fromTupleInclIncl = MinMax.fromTuple Inclusive Inclusive


    let createRenalFunction contDial intDial perDial minGFR maxGFR =
        match minGFR, maxGFR with
        | None, None ->
            match contDial, intDial, perDial with
            | "x", _, _ -> ContinuousHemodialysis |> Some
            | _, "x", _ -> IntermittentHemodialysis |> Some
            | _, _, "x" -> PeritonealDialysis |> Some
            | _, _, _ -> None
        | None, Some max -> (None, max |> BigRational.ToInt32 |> Some) |> EGFR |> Some
        | Some min, None -> (min |> BigRational.ToInt32 |> Some, None) |> EGFR |> Some
        | Some min, Some max ->
            (min |> BigRational.ToInt32 |> Some, max |> BigRational.ToInt32 |> Some)
            |> EGFR
            |> Some


    /// The key that the rows of one renal rule share.
    let groupKey (r: RenalRuleData) =
        r.Generic,
        r.Route,
        r.Indication,
        r.Source,
        r.MinAge,
        r.MaxAge,
        DoseType.fromString r.DoseType r.DoseText,
        (match r.FreqUnit |> Units.freqUnit with
         | None -> None
         | Some u ->
             if r.Frequencies |> Array.isEmpty then
                 None
             else
                 r.Frequencies |> ValueUnit.withUnit u |> Some),
        (r.MinInterval, r.MaxInterval)
        |> fromTupleInclIncl (r.IntervalUnit |> Units.timeUnit),
        createRenalFunction r.ContDial r.IntDial r.PerDial r.MinGFR r.MaxGFR


    /// The rows of the sheet with a generic and a source, grouped per renal rule.
    let groups (data: RenalRuleData[]) =
        data
        |> Array.filter (fun r -> r.Generic <> "" && r.Source <> "")
        |> Array.groupBy groupKey


    /// Makes the renal rule of the rows of one group. Returns None when the group has no renal function.
    let ofRows logger ((gen, rte, ind, src, minAge, maxAge, dt, fr, it, rf), rules: RenalRuleData[]) =
        let limits =
            rules
            |> Array.filter (fun r -> r.DoseRed |> String.notEmpty)
            |> Array.map (fun r ->
                let times = Units.Count.times |> Some

                // the adjust unit
                let adj =
                    if r.DoseRed = DoseReduction.REL then
                        None
                    else
                        r.AdjustUnit |> Units.adjustUnit
                // the dose unit
                let du =
                    if r.DoseRed = DoseReduction.REL then
                        times
                    else
                        r.DoseUnit |> UnitsParse.fromString
                // the adjusted dose unit
                let duAdj =
                    if r.DoseRed = DoseReduction.REL then
                        times
                    else
                        match adj, du with
                        | Some adj, Some du -> du |> ValueUnit.per adj |> Some
                        | _ -> None
                // the time unit
                let tu = r.FreqUnit |> Units.timeUnit
                // the dose unit per time unit
                let duTime =
                    if r.DoseRed = DoseReduction.REL then
                        times
                    else
                        match du, tu with
                        | Some du, Some tu -> du |> ValueUnit.per tu |> Some
                        | _ -> None
                // the adjusted dose unit per time unit
                let duAdjTime =
                    if r.DoseRed = DoseReduction.REL then
                        times
                    else
                        match duAdj, tu with
                        | Some duAdj, Some tu -> duAdj |> ValueUnit.per tu |> Some
                        | _ -> None
                // the rate unit
                let ru =
                    if r.DoseRed = DoseReduction.REL then
                        times
                    else
                        r.RateUnit |> UnitsParse.fromString
                // the dose unit per rate unit
                let duRate =
                    if r.DoseRed = DoseReduction.REL then
                        times
                    else
                        match du, ru with
                        | Some du, Some ru -> du |> ValueUnit.per ru |> Some
                        | _ -> None
                // the adjusted dose unit per rate unit
                let duAdjRate =
                    if r.DoseRed = DoseReduction.REL then
                        times
                    else
                        match duAdj, ru with
                        | Some duAdj, Some ru -> duAdj |> ValueUnit.per ru |> Some
                        | _ -> None

                Limit.create
                    (r.Substance |> LimitTarget.SubstanceLimitTarget)
                    (r.DoseRed |> DoseReduction.fromString logger)
                    ((r.MinQty, r.MaxQty) |> fromTupleInclIncl du)
                    ((r.MinQtyAdj, r.MaxQtyAdj) |> fromTupleInclIncl duAdj)
                    ((r.MinPerTime, r.MaxPerTime) |> fromTupleInclIncl duTime)
                    ((r.MinPerTimeAdj, r.MaxPerTimeAdj) |> fromTupleInclIncl duAdjTime)
                    ((r.MinRate, r.MaxRate) |> fromTupleInclIncl duRate)
                    ((r.MinRateAdj, r.MaxRateAdj) |> fromTupleInclIncl duAdjRate)
            )

        let age = (minAge, maxAge) |> fromTupleInclIncl (Some Units.Time.day)

        rf |> Option.map (fun rf -> create gen rte ind src age dt fr it rf limits)


    /// Whether a row has a value in a per kg or per m2 column.
    let hasAdjustedValue (r: RenalRuleData) =
        [
            r.MinQtyAdj
            r.MaxQtyAdj
            r.MinPerTimeAdj
            r.MaxPerTimeAdj
            r.MinRateAdj
            r.MaxRateAdj
        ]
        |> List.exists Option.isSome


    /// Returns the reasons the rows of a renal rule are refused at load: per kg and per m2 bounds in one
    /// rule, which the single adjust quantity of an order cannot hold, and a per kg or per m2 value without
    /// an adjust unit. Only the rows with a replacing reduction are checked, because the relative rows hold
    /// reduction factors without a unit in the same columns.
    let unitRefusals (rows: RenalRuleData[]) =
        let rows =
            rows
            |> Array.filter (fun r -> r.DoseRed |> DoseReduction.isReplace && r |> hasAdjustedValue)

        [
            let units = rows |> Array.choose (_.AdjustUnit >> Units.adjustUnit) |> Array.distinct

            if units |> Array.length > 1 then
                "it has both per kg and per m2 bounds"

            for r in rows |> Array.filter (_.AdjustUnit >> Units.adjustUnit >> Option.isNone) do
                $"the row for %s{r.Substance} has a per kg or per m2 value without an adjust unit"
        ]


    /// Returns the ranges of a renal rule, each as the name of its columns without Min or Max, the min and the max:
    /// the age, the GFR and the interval between doses. Int names the columns MinInt and MaxInt of the interval, not
    /// an integer.
    let ruleRanges (r: RenalRuleData) =
        [
            "Age", r.MinAge, r.MaxAge
            "GFR", r.MinGFR, r.MaxGFR
            "Int", r.MinInterval, r.MaxInterval
        ]


    /// Returns the dose ranges of a row of a renal rule, each as the name of its columns without Min or Max, the
    /// min and the max.
    let doseRanges (r: RenalRuleData) =
        [
            "Qty", r.MinQty, r.MaxQty
            "QtyAdj", r.MinQtyAdj, r.MaxQtyAdj
            "PerTime", r.MinPerTime, r.MaxPerTime
            "PerTimeAdj", r.MinPerTimeAdj, r.MaxPerTimeAdj
            "Rate", r.MinRate, r.MaxRate
            "RateAdj", r.MinRateAdj, r.MaxRateAdj
        ]


    /// Returns a reason for each range of a renal rule, given as its rows, that has a problem, and for each
    /// negative value in Freqs. The ranges of the rule and the frequencies are checked once for the rule, because
    /// the rows of a rule share them; the dose ranges are checked for each row, the relative rows included.
    let rangeRefusals (rows: RenalRuleData[]) =
        let first = rows |> Array.head

        [
            for problem in first |> ruleRanges |> MinMax.rangeProblems do
                $"the rule has %s{problem}"

            for v in first.Frequencies |> Array.filter (fun v -> v < 0N) do
                $"the rule has the negative value %s{v |> BigRational.toString} in Freqs"

            for r in rows do
                for problem in r |> doseRanges |> MinMax.rangeProblems do
                    $"the row for %s{r.Substance} has %s{problem}"
        ]


    /// Returns the groups of the sheet, each with the reasons the unit and the range checks refuse it. A group
    /// that passes has an empty list.
    let checkedGroups data =
        data
        |> groups
        |> Array.map (fun grp -> grp, [ yield! grp |> snd |> unitRefusals; yield! grp |> snd |> rangeRefusals ])


    /// The renal rules of the sheet, without those refused by the unit and the range checks.
    let map logger (data: RenalRuleData[]) : Result<_, Message list> =
        data
        |> checkedGroups
        |> Array.filter (snd >> List.isEmpty)
        |> Array.choose (fst >> ofRows logger)
        |> Ok


    /// The renal rules refused by the unit and the range checks, each with the reasons.
    let refused logger (data: RenalRuleData[]) =
        data
        |> checkedGroups
        |> Array.choose (fun (grp, reasons) ->
            match reasons with
            | [] -> None
            | _ -> grp |> ofRows logger |> Option.map (fun rr -> rr, reasons)
        )


    let get logger dataUrlId : Result<_, Message list> = getData dataUrlId |> Result.bind (map logger)


    /// Whether a renal rule applies to a generic, a route, an indication and a dose type. A value
    /// that is not given, and a field the renal rule leaves blank, match every value.
    let appliesTo mapping generic route indication doseType (rr: RenalRule) =
        let eqs a (b: string) = a |> Option.forall (String.equalsCapInsens b)

        rr.Generic |> eqs generic
        && (rr.Route |> String.isNullOrWhiteSpace
            || rr.Route |> Mapping.eqsRoute mapping route)
        && (rr.Indication |> String.isNullOrWhiteSpace || rr.Indication |> eqs indication)
        && (rr.DoseType = NoDoseType
            || doseType |> Option.forall (DoseType.eqsType rr.DoseType))


    /// Whether a renal rule applies to a dose rule: the generic, and the route, indication and
    /// dose type when the renal rule names them.
    let appliesToDoseRule routeMapping (rr: RenalRule) (dr: DoseRule) =
        rr
        |> appliesTo
            routeMapping
            (dr.Generic |> Generic.genericName |> Some)
            (Some dr.Route)
            (Some dr.Indication)
            (Some dr.DoseType)


    /// Returns the renal rules whose renal function and age apply to the patient. A patient without a renal
    /// function, or younger than 28 days, gets no renal rule.
    let forPatient patientData (renalRules: RenalRule[]) =
        match patientData |> PatientData.renalFunction with
        | None -> [||]
        | Some renalFunction ->
            let pat, ageHolds = patientData |> PatientData.forAdultMatch
            let age = pat |> CorePatientData.ageInDays

            renalRules
            |> Array.filter (fun rr ->
                rr.RenalFunction = renalFunction
                && ageHolds rr.Age
                && age |> MinMax.inRange rr.Age
                // renal rules only apply to patients of at least 28 days of age
                && age
                   |> Option.forall (fun a -> Units.Time.day |> ValueUnit.singleWithValue 28N <=? a)
            )


    /// The unit a per kg or per m2 range is adjusted with: the weight or the BSA unit in its bounds.
    let measureOf (mm: MinMax) =
        [ mm.Min; mm.Max ]
        |> List.choose id
        |> List.collect (Limit.getValueUnit >> ValueUnit.getUnit >> ValueUnit.getUnits)
        |> List.tryFind (
            function
            | Weight _
            | BSA _ -> true
            | _ -> false
        )


    /// The measurements the per kg and per m2 bounds of a renal limit need.
    let limitMeasures (rl: RenalLimit) =
        [ rl.QuantityAdjust; rl.PerTimeAdjust; rl.RateAdjust ] |> List.choose measureOf


    /// Whether two adjust units measure the same: both a weight or both a BSA.
    let sameMeasure u1 u2 =
        match u1, u2 with
        | Weight _, Weight _
        | BSA _, BSA _ -> true
        | _ -> false


    /// Returns the absolute and the per kg or per m2 bounds of one dose under a replacing renal reduction.
    /// The dose rule and the renal rule each give both forms, and adj, the weight or the BSA of the patient,
    /// converts a bound between the forms. A renal rule without any bound for the dose keeps the maximum of
    /// the dose rule and drops its minimum. For a side, minimum or maximum, that the renal rule gives in
    /// either form, the renal bounds replace the dose rule bounds in both forms. For a side the renal rule
    /// does not give, the dose rule bound stays, but moves to a renal bound on the other side that it
    /// conflicts with. Without adj, no per kg or per m2 bound of the dose rule is dropped.
    let replaceDose adj (renal: MinMax, renalAdj: MinMax) (dose: MinMax, doseAdj: MinMax) =
        let convert (f: ValueUnit -> ValueUnit -> ValueUnit) lim =
            adj
            |> Option.map (fun adj -> lim |> Limit.apply (fun vu -> f vu adj) (fun vu -> f vu adj))

        // Returns the renal bounds of one side in one form: the bound in that form and the bound in the
        // other form, converted with adj.
        let renalBounds same other f bound =
            [ same |> bound; other |> bound |> Option.bind (convert f) ] |> List.choose id

        let gives bound =
            renal |> bound |> Option.isSome || renalAdj |> bound |> Option.isSome

        // A dose rule bound moves to each renal bound it conflicts with, so it ends at the tightest one.
        let move conflicts renalBounds kept =
            kept
            |> Option.map (fun k -> renalBounds |> List.fold (fun k r -> if conflicts k r then r else k) k)

        let bounds (mm: MinMax) (renalMm: MinMax) renalBounds =
            {
                Min =
                    if gives _.Min then
                        renalMm.Min
                    else
                        mm.Min |> move (Limit.gt true false) (renalBounds _.Max)
                Max =
                    if gives _.Max then
                        renalMm.Max
                    else
                        mm.Max |> move (Limit.st false true) (renalBounds _.Min)
            }

        let reduced, reducedAdj =
            if renal = MinMax.empty && renalAdj = MinMax.empty then
                { dose with Min = None }, { doseAdj with Min = None }
            else
                bounds dose renal (renalBounds renal renalAdj (*)),
                bounds doseAdj renalAdj (renalBounds renalAdj renal (/))

        let reducedAdj =
            match adj with
            | Some _ -> reducedAdj
            // Without the weight or the BSA of the patient, the per kg and per m2 bounds of the dose rule
            // stay, so the rule shows the measurement it needs.
            | None ->
                {
                    Min = reducedAdj.Min |> Option.orElse doseAdj.Min
                    Max = reducedAdj.Max |> Option.orElse doseAdj.Max
                }

        reduced, reducedAdj


    /// Applies the renal limit for the target of a dose limit. A replacing reduction replaces the bounds and
    /// a relative reduction multiplies them by the renal factors. Without a renal limit for the target, or
    /// without a reduction, the dose limit is unchanged.
    let adjustDoseLimit (patientData: PatientData) (renalRule: RenalRule) (dl: DoseLimit) =
        let relative mmNew mmOrig =
            if mmOrig = MinMax.empty || mmNew = MinMax.empty then
                mmOrig
            else
                {
                    Min =
                        match mmOrig.Min, mmNew.Min with
                        | Some lim1, Some lim2 -> MinMax.calcLimit (*) lim1 lim2 |> Some
                        | _ -> mmOrig.Min
                    Max =
                        match mmOrig.Max, mmNew.Max with
                        | Some lim1, Some lim2 -> MinMax.calcLimit (*) lim1 lim2 |> Some
                        | _ -> mmOrig.Max
                }

        // Returns the adjust unit of the dose limit, or else the unit of the per kg or per m2 bounds of the
        // renal limit.
        let adjustUnit (rl: RenalLimit) =
            dl.AdjustUnit |> Option.orElse (rl |> limitMeasures |> List.tryHead)

        // A renal per kg range for a per m2 dose limit, or the reverse, becomes an absolute range at the
        // weight or the BSA of the patient. Without that measurement the renal range is left out.
        let ownMeasure (renal: MinMax, renalAdj: MinMax) =
            match dl.AdjustUnit, renalAdj |> measureOf with
            | Some du, Some ru when not (sameMeasure du ru) ->
                match Some ru |> PatientData.adjustValue patientData with
                | Some v ->
                    let abs = renalAdj |> MinMax.apply (fun vu -> vu * v)

                    // with an absolute renal bound on the same side, the tighter of the two stays
                    let tighter isTighter lim1 lim2 =
                        match lim1, lim2 with
                        | Some l1, Some l2 -> Some(if isTighter l1 l2 then l1 else l2)
                        | _ -> lim1 |> Option.orElse lim2

                    {
                        Min = tighter (fun l1 l2 -> l1 |> Limit.gt true true <| l2) renal.Min abs.Min
                        Max = tighter (fun l1 l2 -> l1 |> Limit.st false false <| l2) renal.Max abs.Max
                    },
                    MinMax.empty
                | None -> renal, MinMax.empty
            | _ -> renal, renalAdj

        renalRule.RenalLimits
        |> Array.tryFind (fun rl -> rl.DoseLimitTarget = dl.DoseLimitTarget)
        |> function
            | None -> dl
            | Some rl ->
                match rl.DoseReduction with
                | NoReduction -> dl
                | Replace ->
                    let adjUnit = rl |> adjustUnit
                    let adj = adjUnit |> PatientData.adjustValue patientData

                    let dose renal = replaceDose adj (ownMeasure renal)

                    let qty, qtyAdj = (dl.Quantity, dl.QuantityAdjust) |> dose (rl.Quantity, rl.QuantityAdjust)
                    let perTime, perTimeAdj = (dl.PerTime, dl.PerTimeAdjust) |> dose (rl.PerTime, rl.PerTimeAdjust)
                    let rate, rateAdj = (dl.Rate, dl.RateAdjust) |> dose (rl.Rate, rl.RateAdjust)

                    { dl with
                        // a dose limit without an adjust unit takes the unit of the renal per kg or
                        // per m2 bounds, so the order applies them at that measurement
                        AdjustUnit = adjUnit
                        Quantity = qty
                        QuantityAdjust = qtyAdj
                        PerTime = perTime
                        PerTimeAdjust = perTimeAdj
                        Rate = rate
                        RateAdjust = rateAdj
                    }
                | Relative ->
                    { dl with
                        Quantity = dl.Quantity |> relative rl.Quantity
                        QuantityAdjust = dl.QuantityAdjust |> relative rl.QuantityAdjust
                        PerTime = dl.PerTime |> relative rl.PerTime
                        PerTimeAdjust = dl.PerTimeAdjust |> relative rl.PerTimeAdjust
                        Rate = dl.Rate |> relative rl.Rate
                        RateAdjust = dl.RateAdjust |> relative rl.RateAdjust
                    }


    /// Applies a renal rule to the substance limits of a dose rule, and sets the renal source and, when the
    /// renal rule has them, the frequencies. A dose rule without an adjust unit takes the adjust unit that
    /// a substance limit took from the renal rule.
    let adjustDoseRule patientData (renalRule: RenalRule) (doseRule: DoseRule) =

        { doseRule with
            RenalRuleSource = Some renalRule.Source
            Frequencies =
                if renalRule.Frequencies |> Option.isNone then
                    doseRule.Frequencies
                else
                    renalRule.Frequencies
            ComponentLimits =
                doseRule.ComponentLimits
                |> Array.map (fun dl ->
                    { dl with
                        SubstanceLimits = dl.SubstanceLimits |> Array.map (adjustDoseLimit patientData renalRule)
                    }
                )
        }
        |> fun dr ->
            { dr with
                AdjustUnit =
                    dr.AdjustUnit
                    |> Option.orElse (
                        dr.ComponentLimits
                        |> Array.collect _.SubstanceLimits
                        |> Array.tryPick _.AdjustUnit
                    )
            }


    /// Whether a renal function is reduced: an eGFR range that stays at or below 90 mL/min, or
    /// a form of dialysis.
    let isReduced =
        function
        | EGFR(_, Some max) -> max <= 90
        | EGFR(_, None) -> false
        | IntermittentHemodialysis
        | ContinuousHemodialysis
        | PeritonealDialysis -> true


    /// Returns warnings for the replacing renal limits checked against the dose rules they apply to. A per kg
    /// or per m2 renal bound in another measurement than the adjust unit of the dose rule gives a warning for
    /// every renal function. For a reduced renal function, a renal maximum above the dose rule maximum gives
    /// a warning. Only maxima of the same kind and unit group are compared, since there is no patient to
    /// convert a per kg bound with. The rules are used as the sheet gives them.
    let doseRuleWarnings routeMapping (doseRules: DoseRule[]) (renalRules: RenalRule[]) =
        let raises (dose: MinMax) (renal: MinMax) =
            match dose.Max, renal.Max with
            | Some d, Some r when ValueUnit.eqsGroup (d |> Limit.getValueUnit) (r |> Limit.getValueUnit) ->
                r |> Limit.gt false false <| d
            | _ -> false

        [
            for rr in renalRules do
                for dr in doseRules |> Array.filter (appliesToDoseRule routeMapping rr) do
                    for rl in rr.RenalLimits |> Array.filter (fun rl -> rl.DoseReduction = Replace) do
                        for dl in
                            dr.ComponentLimits
                            |> Array.collect _.SubstanceLimits
                            |> Array.filter (fun dl -> dl.DoseLimitTarget = rl.DoseLimitTarget) do
                            let target = dl.DoseLimitTarget |> LimitTarget.toString
                            let rf = rr.RenalFunction |> RenalFunction.toString

                            let renal =
                                $"the renal rule %s{rr.Generic} %s{rr.Route} %s{rr.Indication} (%s{rr.Source}, %s{rf})"

                            let dose =
                                $"the dose rule %s{dr.Generic |> Generic.genericName} %s{dr.Route} %s{dr.Indication} (%s{dr.Source |> Source.toString}, %s{dr.PatientText})"

                            let otherMeasure =
                                rl
                                |> limitMeasures
                                |> List.exists (fun ru -> dl.AdjustUnit |> Option.exists (sameMeasure ru >> not))

                            if otherMeasure then
                                Warning
                                    $"%s{renal} has a per kg or per m2 bound for %s{target} in another measurement than %s{dose}"

                            if rr.RenalFunction |> isReduced then
                                let kinds =
                                    [
                                        "dose", dl.Quantity, rl.Quantity
                                        "dose per kg or m2", dl.QuantityAdjust, rl.QuantityAdjust
                                        "dose per time", dl.PerTime, rl.PerTime
                                        "dose per time per kg or m2", dl.PerTimeAdjust, rl.PerTimeAdjust
                                        "rate", dl.Rate, rl.Rate
                                        "rate per kg or m2", dl.RateAdjust, rl.RateAdjust
                                    ]
                                    |> List.filter (fun (_, dose, renal) -> raises dose renal)
                                    |> List.map (fun (kind, _, _) -> kind)

                                if kinds |> List.isEmpty |> not then
                                    let kinds = kinds |> String.concat ", "
                                    Warning $"%s{renal} has a higher maximum %s{kinds} for %s{target} than %s{dose}"
        ]


    /// Describes a renal rule by generic, route, indication, source and renal function, as a sheet author
    /// finds it.
    let describe (rr: RenalRule) =
        let rf = rr.RenalFunction |> RenalFunction.toString
        $"the renal rule %s{rr.Generic} %s{rr.Route} %s{rr.Indication} (%s{rr.Source}, %s{rf})"


    /// Returns the dose rules without those a refused renal rule applies to, and one warning per refused
    /// renal rule. A refused renal rule matches no patient, so without this a patient in its eGFR range
    /// would get the full dose of the dose rule.
    let withoutRefused routeMapping (refused: (RenalRule * string list)[]) (doseRules: DoseRule[]) =
        let applies dr =
            refused |> Array.exists (fun (rr, _) -> appliesToDoseRule routeMapping rr dr)

        doseRules |> Array.filter (applies >> not),
        [
            for rr, reasons in refused do
                let n = doseRules |> Array.filter (appliesToDoseRule routeMapping rr) |> Array.length
                Warning
                    $"""%s{describe rr} is left out: %s{reasons |> String.concat "; "}; %i{n} dose rules of %s{rr.Generic} are left out with it, until the sheet is fixed"""
        ]
