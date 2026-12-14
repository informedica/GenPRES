namespace Informedica.GenForm.Lib


/// Creates product ids from GPK and HPK codes and parses the codes of a sheet cell separated by semicolons.
module ProductId =

    open Informedica.Utils.Lib.BCL

    let gpks sl = sl |> List.map Gpk

    let hpks sl = sl |> List.map Hpk


    /// Returns the product codes of a sheet cell with codes separated by ';', trimmed, without empty codes and
    /// each code once.
    let parseCodes cell =
        cell
        |> String.splitAt ';'
        |> Array.map String.trim
        |> Array.filter String.notEmpty
        |> Array.distinct


/// Builds dose rules from grouped sheet rows, adds form limits and products, reconstitutes and pre-dilutes the products
/// of a dose rule, removes empty limits and the dose rules left without limits, maps dose rules back to rows, filters
/// dose rules and reports warnings.
module DoseRule =

    open System
    open Informedica.Utils.Lib.BCL

    open Informedica.Utils.Lib
    open Informedica.GenCore.Lib.Ranges

    open Utils


    /// Prints the schedule and the doses of a dose rule and writes the dose rules of a generic as Markdown.
    module Print =


        open Informedica.GenUnits.Lib

        let printFreqs (r: DoseRule) =
            r.Frequencies
            |> Option.map (Utils.ValueUnit.toString 0)
            |> Option.defaultValue ""


        let printInterval (dr: DoseRule) =
            if dr.IntervalTime = MinMax.empty then
                ""
            else
                dr.IntervalTime
                |> MinMax.toString "min. interval " "min. interval " "max. interval " "max. interval "


        let printTime (dr: DoseRule) =
            if dr.AdministrationTime = MinMax.empty then
                ""
            else
                dr.AdministrationTime |> MinMax.toString "min. " "min. " "max. " "max. "


        let printDuration (dr: DoseRule) =
            if dr.Duration = MinMax.empty then
                ""
            else
                dr.Duration
                |> MinMax.toString "min. duur " "min. duur " "max. duur " "max. duur "


        let printDose wrap (dr: DoseRule) =
            let substDls = dr.ComponentLimits |> Array.collect _.SubstanceLimits

            let formDls = dr.ComponentLimits |> Array.choose _.Limit

            let useSubstDl = substDls |> Array.length > 0
            // Uses the component limits only when there are no substance limits.
            if useSubstDl then substDls else formDls
            |> Array.map (fun dl ->
                let perDose = "/dosis"
                let emptyS = ""

                [
                    $"%s{dl.Rate |> DoseLimit.printMinMaxDose emptyS}"
                    $"%s{dl.RateAdjust |> DoseLimit.printMinMaxDose emptyS}"
                    $"%s{dl.PerTimeAdjust |> DoseLimit.printMinMaxDose emptyS}"

                    $"%s{dl.PerTime |> DoseLimit.printMinMaxDose emptyS}"
                    $"%s{dl.QuantityAdjust |> DoseLimit.printMinMaxDose perDose}"

                    $"%s{dl.Quantity |> DoseLimit.printMinMaxDose perDose}"
                ]
                |> List.map String.trim
                |> List.filter String.notNullOrEmpty
                |> String.concat ", "
                |> fun s -> $"%s{dl.DoseLimitTarget |> LimitTarget.toString} %s{wrap}%s{s}{wrap}"
            )


        /// <summary>
        /// Writes the dose rules of one generic as markdown: per indication, route and patient category the
        /// products, synonyms, dose types, schedules and dose limits, and per dose type the formulary link with the
        /// patient text and the schedule text of the source.
        /// </summary>
        /// <remarks>
        /// With rules of several generics, only the last generic is written; use <c>printGenerics</c> for those.
        /// For the anonymous record in the fold, see https://github.com/dotnet/fsharp/issues/6699.
        /// </remarks>
        /// <param name="getLink">
        /// Returns the formulary link of a dose rule source, route and generic; without a link the text is the name
        /// of the source in italics.
        /// </param>
        /// <param name="rules">The dose rules to write.</param>
        let toMarkdown (getLink: Source.LinkProvider) (rules: DoseRule array) =
            let generic_md generic = $"\n\n# %s{generic}\n\n---\n"

            let route_md route products synonyms =
                if synonyms |> String.isNullOrWhiteSpace then
                    $"\n\n### Route: %s{route}\n\n#### Producten\n%s{products}\n"
                else
                    $"\n\n### Route: %s{route}\n\n#### Producten\n%s{products}\n\n#### Synoniemen\n%s{synonyms}\n"

            let product_md product = $"* %s{product}"

            let synonyms_md names =
                if names |> Seq.isEmpty then
                    ""
                else
                    let names = names |> String.concat ", "
                    $"* %s{names}"

            let indication_md indication = $"\n\n## Indicatie: %s{indication}\n\n---\n"

            let doseCapt_md = "\n\n#### Doseringen\n\n"

            let dose_md dt dose freqs intv time dur =
                let dt = dt |> DoseType.toDescription

                let freqs =
                    if freqs |> String.isNullOrWhiteSpace then
                        ""
                    else
                        $" in %s{freqs}"

                let s =
                    [
                        if intv |> String.notEmpty then
                            $" %s{intv}"
                        if time |> String.notEmpty then
                            $" inloop tijd %s{time}"
                        if dur |> String.notEmpty then
                            $" %s{dur}"
                    ]
                    |> String.concat ", "
                    |> fun s ->
                        if s |> String.isNullOrWhiteSpace then
                            ""
                        else
                            $" (%s{s |> String.trim})"

                $"* *%s{dt}*: %s{dose}%s{freqs}%s{s}"

            let patient_md patient =
                let patient =
                    if patient |> String.notEmpty then
                        patient
                    else
                        "alle patienten"

                $"\n\n##### Patient: **%s{patient}**\n\n"

            let printDoses (rules: DoseRule array) =
                ("", rules |> Array.groupBy _.DoseType)
                ||> Array.fold (fun acc (dt, ds) ->
                    let sourceText =
                        // Without a link, the name of the source is written in italics.
                        let link =
                            let dr = ds |> Array.head

                            dr.Generic.Label
                            |> getLink dr.Source dr.Route
                            |> Option.defaultValue $"*%s{dr.Source |> Source.name}*"

                        // A text is written only when all rules of the dose type have the same text.
                        let sameText texts =
                            texts
                            |> Array.distinct
                            |> function
                                | [| s |] -> Some s
                                | _ -> None

                        let patient = ds |> Array.map _.PatientText |> sameText |> Option.filter String.notEmpty

                        let schedule = ds |> Array.map _.ScheduleText |> sameText

                        match [ patient; schedule ] |> List.choose id with
                        | [] -> ""
                        | texts ->
                            // Two spaces at the end of a markdown line break the line within the paragraph.
                            let texts = texts |> List.filter String.notEmpty |> String.concat "  \n"
                            $"\n\n%s{link}: %s{texts}"

                    ds
                    |> Array.fold
                        (fun acc r ->
                            let dose = r |> printDose "" |> Array.distinct |> String.concat ", "

                            let freqs = r |> printFreqs
                            let intv = r |> printInterval
                            let time = r |> printTime
                            let dur = r |> printDuration

                            let md = dose_md dt dose freqs intv time dur

                            if acc |> String.containsCapsInsens md then
                                acc // a rule repeats per product form, so a dose already written is skipped
                            else
                                $"%s{acc}\n%s{md}%s{sourceText}"

                        )
                        acc
                )

            ({|
                md = ""
                rules = [||]
             |},
             rules |> Array.groupBy _.Generic)
            ||> Array.fold (fun acc (generic, rs) ->
                {| acc with
                    md = generic_md (generic |> Generic.toString)
                    rules = rs
                |}
                |> fun r ->
                    if r.rules = Array.empty then
                        r
                    else
                        (r, r.rules |> Array.groupBy _.Indication)
                        ||> Array.fold (fun acc (indication, rs) ->
                            {| acc with
                                md = acc.md + (indication_md indication)
                                rules = rs
                            |}
                            |> fun r ->
                                if r.rules = Array.empty then
                                    r
                                else
                                    (r, r.rules |> Array.groupBy _.Route)
                                    ||> Array.fold (fun acc (route, rs) ->
                                        let prods =
                                            rs
                                            |> Array.collect _.ComponentLimits
                                            |> Array.collect _.Products
                                            |> Array.sortBy (fun p ->
                                                p.Substances
                                                |> Array.sumBy (fun s ->
                                                    s.Concentration
                                                    |> Option.map ValueUnit.getValue
                                                    |> Option.bind Array.tryHead
                                                    |> Option.defaultValue 0N
                                                )
                                            )
                                            |> Array.map (fun p ->
                                                if p.GPK |> String.isNullOrWhiteSpace then
                                                    p.Label
                                                else
                                                    $"{p.GPK} - {p.Label}"
                                                |> product_md
                                            )
                                            |> Array.distinct
                                            |> String.concat "\n"

                                        let synonyms =
                                            rs
                                            |> Array.collect _.ComponentLimits
                                            |> Array.collect _.Products
                                            |> Array.collect _.Synonyms
                                            |> Array.distinct
                                            |> synonyms_md

                                        {| acc with
                                            md = acc.md + (route_md route prods synonyms) + doseCapt_md
                                            rules = rs
                                        |}
                                        |> fun r ->
                                            if r.rules = Array.empty then
                                                r
                                            else
                                                (r,
                                                 r.rules
                                                 |> Array.sortBy (fun d ->
                                                     d.PatientCategory |> PatientCategory.sortBy
                                                 )
                                                 |> Array.groupBy _.PatientCategory)
                                                ||> Array.fold (fun acc (pat, rs) ->
                                                    let doses =
                                                        rs
                                                        |> Array.sortBy (fun r -> r.DoseType |> DoseType.sortBy)
                                                        |> printDoses

                                                    let pat = pat |> PatientCategory.toString

                                                    {| acc with
                                                        rules = rs
                                                        md = acc.md + (patient_md pat) + $"\n{doses}"
                                                    |}
                                                )
                                    )
                        )
            )
            |> _.md


        let printGenerics (getLink: Source.LinkProvider) generics (doseRules: DoseRule[]) =
            doseRules
            |> generics
            |> Array.sort
            |> Array.map (fun g -> doseRules |> Array.filter (fun dr -> dr.Generic = g) |> toMarkdown getLink)


    open Informedica.GenUnits.Lib

    module GenPresProduct = Informedica.ZIndex.Lib.GenPresProduct
    module GenericProduct = Informedica.ZIndex.Lib.GenericProduct


    /// <summary>
    /// Replaces each product of a dose rule that needs reconstitution by its reconstituted products.
    /// Returns the dose rule and the distinct reconstitution warnings.
    /// </summary>
    /// <param name="mapping">The route mapping.</param>
    /// <param name="loc">The location that selects the reconstitution.</param>
    /// <param name="dep">The department that selects the reconstitution.</param>
    /// <param name="fits">Whether a reconstitution applies to the patient.</param>
    /// <param name="dr">The dose rule.</param>
    let reconstitute mapping loc dep fits (dr: DoseRule) =
        let warns = ResizeArray<string>()
        let reconstitute = Product.reconstitute mapping loc dep fits

        let dr =
            { dr with
                ComponentLimits =
                    dr.ComponentLimits
                    |> Array.map (fun dl ->
                        { dl with
                            Products =
                                dl.Products
                                |> Array.collect (fun prod ->
                                    let prods, newWarns = reconstitute dr.Route prod
                                    warns.AddRange(newWarns)
                                    prods
                                )
                        }
                    )
            }

        dr, warns |> Seq.distinct


    /// Pre-dilutes the products of a dose rule with Product.predilute for the route and the indication of
    /// the dose rule. Run it after DoseRule.reconstitute, so that a powder is first a liquid.
    let predilute mapping loc dep fits preds (dr: DoseRule) =
        { dr with
            ComponentLimits =
                dr.ComponentLimits
                |> Array.map (fun dl ->
                    { dl with
                        Products =
                            dl.Products
                            |> Array.collect (Product.predilute mapping loc dep fits dr.Route dr.Indication preds)
                    }
                )
        }


    let fromTupleInclExcl = MinMax.fromTuple Inclusive Exclusive


    let fromTupleInclIncl = MinMax.fromTuple Inclusive Inclusive


    /// Returns the form routes that apply to a dose rule: those of its route, its form and the form unit of its
    /// products. A dose rule whose products have more than one form unit, or no products, matches every unit, and a
    /// dose rule without a form matches no form route.
    let formRoutesOf routeMapping formRoutes (dr: DoseRule) =
        if dr.Generic.Form |> PharmaceuticalForm.toString |> String.isNullOrWhiteSpace then
            [||]
        else
            dr.ComponentLimits
            |> Array.collect _.Products
            |> Array.map _.FormUnit
            |> Array.distinct
            |> Array.tryExactlyOne
            |> Option.defaultValue NoUnit
            |> Mapping.filterFormRoutes
                routeMapping
                formRoutes
                dr.Route
                (dr.Generic.Form |> PharmaceuticalForm.toString)


    let addFormLimits routeMapping formRoutes (dr: DoseRule) =
        let prods = dr.ComponentLimits |> Array.collect _.Products

        let droplets =
            prods
            |> Array.filter (fun p -> p.Form |> String.containsCapsInsens "druppel")
            |> Array.choose _.Divisible
            |> Array.distinct
            |> Array.tryExactlyOne

        let setDroplet vu =
            let v, u = vu |> ValueUnit.get

            match droplets with
            | None -> vu
            | Some m -> u |> Units.Volume.dropletSetDropsPerMl m |> ValueUnit.withValue v

        dr
        |> formRoutesOf routeMapping formRoutes
        |> Array.map (fun rsu ->
            { DoseLimit.limit with
                DoseLimitTarget = OrderableLimitTarget
                Quantity =
                    {
                        Min = rsu.MinDoseQty |> Option.map Limit.Inclusive
                        Max = rsu.MaxDoseQty |> Option.map Limit.Inclusive
                    }
                QuantityAdjust =
                    match dr.AdjustUnit with
                    | Some unt when unt |> Units.eqsUnit Units.Weight.kiloGram ->
                        {
                            Min = rsu.MinDoseQtyPerKg |> Option.map Limit.Inclusive
                            Max = rsu.MaxDoseQtyPerKg |> Option.map Limit.Inclusive
                        }
                    | _ -> DoseLimit.limit.QuantityAdjust
            }
            |> fun dl ->
                if droplets |> Option.isNone then
                    dl
                else
                    { dl with
                        DoseUnit =
                            droplets
                            |> Option.map Units.Volume.dropletWithDropsPerMl
                            |> Option.defaultValue rsu.DoseUnit
                        Quantity =
                            {
                                Min = dl.Quantity.Min |> Option.map (Limit.apply setDroplet setDroplet)
                                Max = dl.Quantity.Max |> Option.map (Limit.apply setDroplet setDroplet)
                            }

                    }
        )
        |> Array.distinct
        |> Array.tryExactlyOne
        |> function
            | None -> dr
            | Some formLimit ->
                if formLimit |> DoseLimit.hasNoLimits then
                    dr
                else
                    { dr with FormLimit = Some formLimit }


    /// Returns the dose rules without those a refused form route applies to, and one warning per refused form
    /// route. Without this, the dose rules would make orders without the settings of the form route.
    let withoutRefusedFormRoutes routeMapping (refused: (FormRoute * string list)[]) (doseRules: DoseRule[]) =
        let applies fr dr = dr |> formRoutesOf routeMapping [| fr |] |> Array.isEmpty |> not

        doseRules
        |> Array.filter (fun dr -> refused |> Array.exists (fun (fr, _) -> applies fr dr) |> not),
        [
            for fr, reasons in refused do
                let n = doseRules |> Array.filter (applies fr) |> Array.length

                MessageContent.create
                    MessageKind.FormRouteLeftOut
                    (fr |> Mapping.formRouteSubject)
                    $"""%s{reasons |> String.concat "; "}; %i{n} dose rules are left out with it, until the sheet is fixed"""
                |> Warning
        ]


    let getDoseLimits (rs: DoseRuleData[]) =
        rs
        |> Array.map (fun r ->
            // the adjust unit
            let adj = r.ScheduleData.AdjustUnit |> Utils.Units.adjustUnit
            // the dose unit
            let du = r.ScheduleData.DoseLimitData.DoseUnit |> UnitsParse.fromString
            // the adjusted dose unit
            let duAdj =
                match adj, du with
                | Some adj, Some du -> du |> ValueUnit.per adj |> Some
                | _ -> None
            // the time unit
            let tu = r.ScheduleData.FreqUnit |> Utils.Units.timeUnit
            // the dose unit per time unit
            let duTime =
                match du, tu with
                | Some du, Some tu -> du |> ValueUnit.per tu |> Some
                | _ -> None
            // the adjusted dose unit per time unit
            let duAdjTime =
                match duAdj, tu with
                | Some duAdj, Some tu -> duAdj |> ValueUnit.per tu |> Some
                | _ -> None
            // the rate unit
            let ru = r.ScheduleData.RateUnit |> UnitsParse.fromString
            // the dose unit per rate unit
            let duRate =
                match du, ru with
                | Some du, Some ru -> du |> ValueUnit.per ru |> Some
                | _ -> None
            // the adjusted dose unit per rate unit
            let duAdjRate =
                match duAdj, ru with
                | Some duAdj, Some ru -> duAdj |> ValueUnit.per ru |> Some
                | _ -> None

            {
                DoseLimitTarget =
                    if r.ScheduleData.DoseLimitData.Substance |> String.isNullOrWhiteSpace then
                        r.ScheduleData.DoseLimitData.Component |> ComponentLimitTarget
                    else
                        r.ScheduleData.DoseLimitData.Substance |> SubstanceLimitTarget
                AdjustUnit = adj
                DoseUnit = du |> Option.defaultValue NoUnit
                Quantity =
                    (r.ScheduleData.DoseLimitData.MinQty, r.ScheduleData.DoseLimitData.MaxQty)
                    |> fromTupleInclIncl du
                QuantityAdjust =
                    (r.ScheduleData.DoseLimitData.MinQtyAdj, r.ScheduleData.DoseLimitData.MaxQtyAdj)
                    |> fromTupleInclIncl duAdj
                PerTime =
                    (r.ScheduleData.DoseLimitData.MinPerTime, r.ScheduleData.DoseLimitData.MaxPerTime)
                    |> fromTupleInclIncl duTime
                PerTimeAdjust =
                    (r.ScheduleData.DoseLimitData.MinPerTimeAdj, r.ScheduleData.DoseLimitData.MaxPerTimeAdj)
                    |> fromTupleInclIncl duAdjTime
                Rate =
                    (r.ScheduleData.DoseLimitData.MinRate, r.ScheduleData.DoseLimitData.MaxRate)
                    |> fromTupleInclIncl duRate
                RateAdjust =
                    (r.ScheduleData.DoseLimitData.MinRateAdj, r.ScheduleData.DoseLimitData.MaxRateAdj)
                    |> fromTupleInclIncl duAdjRate
            }
        )


    /// Returns the fields of a patient category that go into the Id of a dose rule: every field except the access,
    /// each as its exact value, with an empty text for a field without a value.
    let patientHashFields (pat: PatientCategory) =
        // the exact value with its unit, and whether the limit is inclusive
        let limit =
            Option.map (fun lim ->
                match lim with
                | Inclusive vu -> $"incl %s{vu |> ValueUnit.toStringDutchShort}"
                | Exclusive vu -> $"excl %s{vu |> ValueUnit.toStringDutchShort}"
            )
            >> Option.defaultValue ""

        let range (mm: MinMax) = [ mm.Min |> limit; mm.Max |> limit ]

        [
            pat.Location |> Option.defaultValue ""
            pat.Department |> Option.defaultValue ""
            pat.Gender |> Gender.toString
            match pat.Age with
            | IsAdult -> yield! [ "adult"; ""; "" ]
            | AbsoluteAge mm -> yield! "" :: range mm
            yield! range pat.Weight
            yield! range pat.BSA
            yield! range pat.GestAge
            yield! range pat.PMAge
        ]


    /// Returns the Id of a dose rule: a hash of the unit group of its products and the fields that select the dose
    /// rule.
    let setDoseRuleHashId unitGroup (dr: DoseRule) =
        dr.Generic.Products
        |> List.map (fun id ->
            match id with
            | Gpk s
            | Hpk s -> s
        )
        |> List.append
            [
                // The text of a general unit group has the name of its unit, such as General(dosis): two general
                // units are not equivalent, so each is a unit group of its own.
                unitGroup |> Group.toStringLong
                dr.Source |> Source.toString
                dr.Generic.Label |> GenericLabel.toString
                dr.Generic.Form |> PharmaceuticalForm.toString
                dr.Route
                dr.Indication
                yield! dr.PatientCategory |> patientHashFields
                dr.DoseType |> DoseType.toString
            ]
        |> HashId.ofFields


    let mapToComponentLimits (prods: ProductComponent[]) dd =
        dd
        |> Array.map (fun r ->
            let cmp = r.ScheduleData.DoseLimitData.Component
            r, prods |> Array.filter (_.Generic >> (String.equalsCapInsens cmp))
        )
        |> Array.groupBy (fst >> _.ScheduleData.DoseLimitData.Component)
        |> Array.map (fun (cmp, rs) ->
            let prods = rs |> Array.collect snd
            let rs = rs |> Array.map fst

            let lim =
                rs
                // if no substance the dose limit is a component limit
                |> Array.filter (_.ScheduleData.DoseLimitData.Substance >> String.isNullOrWhiteSpace)
                |> getDoseLimits
                |> Array.filter (DoseLimit.hasNoLimits >> not)
                |> Array.tryExactlyOne

            {
                Name = cmp
                ProductIds =
                    let hpks =
                        rs
                        |> Array.collect (_.Generic.HPKs >> Array.toList >> ProductId.hpks >> List.toArray)

                    rs
                    |> Array.collect (_.Generic.GPKs >> Array.toList >> ProductId.gpks >> List.toArray)
                    |> Array.append hpks
                Limit = lim
                Products =
                    let dosis = "dosis" |> Units.General.general

                    prods
                    |> Array.filter (fun p ->
                        match lim with
                        | None -> true
                        | Some l ->
                            // special case where dosis is the dose unit
                            l.DoseUnit |> Units.eqsUnit dosis
                            ||
                            // special case where dosis is count unit
                            l.DoseUnit |> ValueUnit.Group.eqsGroup Units.Count.times
                            || l.DoseUnit |> ValueUnit.Group.eqsGroup p.FormUnit
                    )
                    |> Array.distinct
                SubstanceLimits =
                    rs
                    // if a substance the limit is a substance limit
                    |> Array.filter (_.ScheduleData.DoseLimitData.Substance >> String.notEmpty)
                    |> getDoseLimits
            }
        )


    /// Whether the patient data mark a dose rule for adults: IsAdult is set and there is no minimum and no
    /// maximum age. Patient data with IsAdult and an age give the age range instead.
    let marksAdults (p: PatientCategoryData) =
        p.IsAdult && p.MinAge |> Option.isNone && p.MaxAge |> Option.isNone


    /// Maps the patient data of a dose rule to its patient category.
    let patientCategory (p: PatientCategoryData) =
        let cat = PatientCategory.ofAgeAndWeight p.MinAge p.MaxAge p.MinWeight p.MaxWeight

        { cat with
            Location =
                if p.Location |> String.isNullOrWhiteSpace then
                    None
                else
                    p.Location |> Some

            Department =
                if p.Dep |> String.isNullOrWhiteSpace then
                    None
                else
                    p.Dep |> Some
            Gender = p.Gender
            Age = if p |> marksAdults then IsAdult else cat.Age
            BSA = (p.MinBSA, p.MaxBSA) |> fromTupleInclExcl (Some Utils.Units.bsaM2)
            GestAge = (p.MinGestAge, p.MaxGestAge) |> fromTupleInclExcl (Some Utils.Units.day)
            PMAge = (p.MinPMAge, p.MaxPMAge) |> fromTupleInclExcl (Some Utils.Units.day)
        }


    let mapToDoseRule (grp: GroupedRuleData) =
        let identifySource s =
            match s with
            | _ when s = "FTK" -> s |> Source.identified
            | _ when s = "NKF" -> s |> Source.identified
            | _ -> s |> Source.other

        let toForm = PharmaceuticalForm.fromString

        let r = grp.DoseRuleData[0]

        // The ids of the rows as the data has them, in the order of the rows. The rows of a rule have the same
        // RuleId and GrpId, so the first row gives them.
        let dataId =
            grp.DoseRuleData
            |> Array.sortBy _.RowNo
            |> Array.toList
            |> List.map (fun d -> d.RowId, d.Id)
            |> RuleDataId.create r.RuleId (Some r.GrpId)

        if grp.Forms |> Array.isEmpty then
            [| r.Generic.Form |]
        else
            grp.Forms
        // expand the DoseRuleData to all available product forms
        |> Array.collect (fun frm ->
            if grp.Products |> Array.isEmpty then // make a placeholder product component without a GPK
                grp.DoseRuleData
                |> Array.map _.ScheduleData.DoseLimitData.Component
                |> Array.distinct
                |> Array.map (fun cmp ->
                    grp.DoseRuleData
                    |> Array.filter (_.ScheduleData.DoseLimitData.Component >> String.equalsCapInsens cmp)
                    |> Array.map _.ScheduleData.DoseLimitData.Substance
                    |> Array.filter String.notEmpty
                    |> Array.distinct
                    |> Product.create cmp grp.DataGroupKey.Generic.Form grp.DataGroupKey.Route
                )
            else
                grp.Products
            |> Array.filter (_.Form >> String.equalsCapInsens frm)
            |> Array.groupBy (_.FormUnit >> ValueUnit.Group.unitToGroup)
            |> Array.map (fun (unitGroup, prods) ->
                unitGroup,
                {
                    Id = HashId.empty
                    DataId = dataId
                    GrpNo = r.GrpNo
                    Source = r.Source |> identifySource
                    SourceText = r.SourceText
                    Indication = r.Indication
                    Generic =
                        // The label uses the form or brand of the sheet row, not the expanded product form.
                        let lbl = r.Generic |> GenericLabel.ofGenericData

                        let frm = frm |> toForm

                        let ids =
                            match r.Generic.GPKs, r.Generic.HPKs with
                            | _ when r.Generic.GPKs.Length > 0 -> r.Generic.GPKs |> Array.toList |> ProductId.gpks
                            | _ when r.Generic.HPKs.Length > 0 -> r.Generic.HPKs |> Array.toList |> ProductId.hpks
                            | _ -> []

                        Generic.create lbl frm ids
                    Route = r.Route
                    ScheduleText = r.ScheduleText
                    PatientText = r.PatientText
                    PatientCategory = r.Patient |> patientCategory
                    DoseType = r.ScheduleData.DoseText |> DoseType.fromString r.ScheduleData.DoseType
                    AdjustUnit = r.ScheduleData.AdjustUnit |> Units.adjustUnit
                    Frequencies =
                        match r.ScheduleData.FreqUnit |> Units.freqUnit with
                        | None -> None
                        | Some u ->
                            if r.ScheduleData.Freqs |> Array.isEmpty then
                                None
                            else
                                r.ScheduleData.Freqs |> ValueUnit.withUnit u |> Some
                    AdministrationTime =
                        (r.ScheduleData.MinTime, r.ScheduleData.MaxTime)
                        |> fromTupleInclIncl (r.ScheduleData.TimeUnit |> Utils.Units.timeUnit)
                    IntervalTime =
                        (r.ScheduleData.MinInt, r.ScheduleData.MaxInt)
                        |> fromTupleInclIncl (r.ScheduleData.IntUnit |> Utils.Units.timeUnit)
                    Duration =
                        (r.ScheduleData.MinDur, r.ScheduleData.MaxDur)
                        |> fromTupleInclIncl (r.ScheduleData.DurUnit |> Utils.Units.timeUnit)
                    FormLimit = None
                    ComponentLimits = grp.DoseRuleData |> mapToComponentLimits prods
                    RenalRuleSource = None
                    Validated = r.Validated
                    Check =
                        {
                            FreqCheck = r.FreqCheck
                            DoseCheck = r.DoseCheck
                        }
                }
            )
        )
        |> Array.map (fun (unitGroup, dr) -> { dr with Id = dr |> setDoseRuleHashId unitGroup })


    /// Checks whether a component limit has no limit value and no substance limit with a value.
    let componentHasNoLimits (cl: ComponentLimit) =
        cl.Limit |> Option.forall DoseLimit.hasNoLimits
        && cl.SubstanceLimits |> Array.forall DoseLimit.hasNoLimits


    /// Checks whether no component of a dose rule has a limit value.
    let hasNoLimits (dr: DoseRule) = dr.ComponentLimits |> Array.forall componentHasNoLimits


    /// <summary>
    /// Removes substance limits without values, then component limits without any limit, then dose rules without
    /// component limits. A row without dose values passes <c>validateData</c>, so its dose rule has only empty limits.
    /// </summary>
    /// <remarks>
    /// A dose rule without limits for which <c>hasLimitingSolutionRule</c> is true is returned unchanged: its limits
    /// are in a solution rule, and an order needs its components.
    /// </remarks>
    let removeEmptyLimits hasLimitingSolutionRule (drs: DoseRule[]) =
        drs
        |> Array.map (fun dr ->
            // The rule stays in its place, so the rules keep the order of the sheet.
            if dr |> hasNoLimits && dr |> hasLimitingSolutionRule then
                dr
            else
                { dr with
                    ComponentLimits =
                        dr.ComponentLimits
                        |> Array.choose (fun cl ->
                            let substLims = cl.SubstanceLimits |> Array.filter (DoseLimit.hasNoLimits >> not)
                            let cmpLim = cl.Limit |> Option.filter (DoseLimit.hasNoLimits >> not)

                            if substLims |> Array.isEmpty && cmpLim |> Option.isNone then
                                None
                            else
                                Some
                                    { cl with
                                        Limit = cmpLim
                                        SubstanceLimits = substLims
                                    }
                        )
                }
        )
        |> Array.filter (_.ComponentLimits >> Array.isEmpty >> not)


    // -----------------------------------------------------------------------
    // Reverse mapping from a dose rule to dose rule rows.
    //
    // The rows leave out the expansion per product form and the form limit, which mapToDoseRule derives again.
    // The form, brand, GPKs and HPKs come from the generic label and products. A sheet row gives a dose rule per
    // product form, so the rows of all rules contain duplicates; Array.distinct removes them. The ids and the
    // row and group numbers are not restored.
    // -----------------------------------------------------------------------


    /// Returns a unit as short text without the unit group, which UnitsParse.fromString reads back as the same unit.
    let unitStr (u: Unit) = u |> Units.toStringEngShortWithoutGroup


    /// Returns "kg" or "m2" for an adjust unit, or an empty string for any other or no unit.
    let adjStr (u: Unit option) =
        match u with
        | Some uu when uu |> Units.eqsUnit Units.Weight.kiloGram -> "kg"
        | Some uu when uu |> Units.eqsUnit Units.BSA.m2 -> "m2"
        | _ -> ""


    /// Returns the time unit of a frequency unit, such as the day of times per day, or an empty string.
    let freqUnitStr (vuOpt: ValueUnit option) =
        match vuOpt with
        | Some vu ->
            match vu |> ValueUnit.getUnit with
            | CombiUnit(_, OpPer, t) -> t |> unitStr
            | _ -> ""
        | None -> ""


    /// Returns the unit after the last "per" of a range unit, such as the time unit of a rate, or an empty string.
    let perUnitStr (mm: MinMax) =
        match mm |> MinMax.getUnit with
        | Some(CombiUnit(_, OpPer, d)) -> d |> unitStr
        | _ -> ""


    /// Returns the unit of a time range, such as an administration time, or an empty string.
    let timeUnitStr (mm: MinMax) =
        match mm |> MinMax.getUnit with
        | Some u -> u |> unitStr
        | None -> ""


    let emptyDoseLimitData: DoseLimitData =
        {
            CmpBased = false
            Component = ""
            Substance = ""
            DoseUnit = ""
            MinQty = None
            MaxQty = None
            MinQtyAdj = None
            MaxQtyAdj = None
            MinPerTime = None
            MaxPerTime = None
            MinPerTimeAdj = None
            MaxPerTimeAdj = None
            MinRate = None
            MaxRate = None
            MinRateAdj = None
            MaxRateAdj = None
        }


    /// Maps a dose limit back to the dose limit columns of a row for the component cmpName.
    /// cmpBased is true for a component limit, a row without a substance.
    let reverseDoseLimit (cmpBased: bool) (cmpName: string) (dl: DoseLimit) : DoseLimitData =
        let substance =
            match dl.DoseLimitTarget with
            | SubstanceLimitTarget s -> s
            | _ -> ""

        let mmTuple = MinMax.toValueTuple

        let q = mmTuple dl.Quantity
        let qa = mmTuple dl.QuantityAdjust
        let pt = mmTuple dl.PerTime
        let pta = mmTuple dl.PerTimeAdjust
        let rt = mmTuple dl.Rate
        let rta = mmTuple dl.RateAdjust

        { emptyDoseLimitData with
            CmpBased = cmpBased
            Component = cmpName
            Substance = substance
            DoseUnit = dl.DoseUnit |> unitStr
            MinQty = fst q
            MaxQty = snd q
            MinQtyAdj = fst qa
            MaxQtyAdj = snd qa
            MinPerTime = fst pt
            MaxPerTime = snd pt
            MinPerTimeAdj = fst pta
            MaxPerTimeAdj = snd pta
            MinRate = fst rt
            MaxRate = snd rt
            MinRateAdj = fst rta
            MaxRateAdj = snd rta
        }


    /// Maps a generic back to the generic columns of a row. The form and brand come from the label and the
    /// GPKs and HPKs from the products; the expanded form of the generic is not used.
    let reverseGeneric (g: Generic) : GenericData =
        let name = g.Label |> GenericLabel.genericName

        let form =
            match g.Label with
            | GenericForm(_, f) -> f
            | _ -> ""

        let brand =
            match g.Label with
            | GenericBrand(_, b) -> b
            | _ -> ""

        let gpks =
            g.Products
            |> List.choose (
                function
                | Gpk s -> Some s
                | _ -> None
            )
            |> List.toArray

        let hpks =
            g.Products
            |> List.choose (
                function
                | Hpk s -> Some s
                | _ -> None
            )
            |> List.toArray

        {
            Name = name
            Form = form
            Brand = brand
            GPKs = gpks
            HPKs = hpks
        }


    /// Maps a patient category back to the patient columns of a row.
    let reversePatient (pc: PatientCategory) : PatientCategoryData =
        let isAdult = (pc.Age = IsAdult)

        let mmTuple = MinMax.toValueTuple

        let minAge, maxAge =
            match pc.Age with
            | IsAdult -> None, None
            | AbsoluteAge mm -> mmTuple mm

        let minW, maxW = mmTuple pc.Weight
        let minB, maxB = mmTuple pc.BSA
        let minG, maxG = mmTuple pc.GestAge
        let minP, maxP = mmTuple pc.PMAge

        {
            Location = pc.Location |> Option.defaultValue ""
            Dep = pc.Department |> Option.defaultValue ""
            IsAdult = isAdult
            Gender = pc.Gender
            MinAge = minAge
            MaxAge = maxAge
            MinWeight = minW
            MaxWeight = maxW
            MinBSA = minB
            MaxBSA = maxB
            MinGestAge = minG
            MaxGestAge = maxG
            MinPMAge = minP
            MaxPMAge = maxP
        }


    /// Maps the schedule of a dose rule and a dose limit back to the schedule columns of a row.
    let reverseSchedule (dr: DoseRule) (dl: DoseLimit) (dld: DoseLimitData) : ScheduleData =
        let doseType = dr.DoseType |> DoseType.toCategory
        let doseText = dr.DoseType |> DoseType.getText

        let mmTuple = MinMax.toValueTuple

        let freqs = dr.Frequencies |> Option.map ValueUnit.getValue |> Option.defaultValue [||]

        {
            DoseType = doseType
            DoseText = doseText
            Freqs = freqs
            AdjustUnit = dr.AdjustUnit |> adjStr
            FreqUnit = freqUnitStr dr.Frequencies
            RateUnit =
                match perUnitStr dl.Rate with
                | "" -> perUnitStr dl.RateAdjust
                | s -> s
            MinTime = fst (mmTuple dr.AdministrationTime)
            MaxTime = snd (mmTuple dr.AdministrationTime)
            TimeUnit = timeUnitStr dr.AdministrationTime
            MinInt = fst (mmTuple dr.IntervalTime)
            MaxInt = snd (mmTuple dr.IntervalTime)
            IntUnit = timeUnitStr dr.IntervalTime
            MinDur = fst (mmTuple dr.Duration)
            MaxDur = snd (mmTuple dr.Duration)
            DurUnit = timeUnitStr dr.Duration
            DoseLimitData = dld
        }


    /// Maps a dose rule back to its sheet rows: one CmpBased row for a component without substance limits, or one
    /// row per substance limit. A component without any limit gives a row without values. The form limit is left
    /// out, because it comes from the form routes.
    let toData (dr: DoseRule) : DoseRuleData[] =
        let gen = reverseGeneric dr.Generic
        let pat = reversePatient dr.PatientCategory

        let mkRow (cmpBased: bool) (cmpName: string) (dl: DoseLimit) : DoseRuleData =
            let dld = reverseDoseLimit cmpBased cmpName dl

            {
                Id = HashId.empty
                RowId = HashId.empty
                RowNo = 0
                RuleId = HashId.empty
                GrpId = HashId.empty
                GrpNo = 0
                Source = dr.Source |> Source.toString
                SourceText = dr.SourceText
                Generic = gen
                Indication = dr.Indication
                Route = dr.Route
                PatientText = dr.PatientText
                Patient = pat
                ScheduleText = dr.ScheduleText
                ScheduleData = reverseSchedule dr dl dld
                Validated = dr.Validated
                FreqCheck = dr.Check.FreqCheck
                DoseCheck = dr.Check.DoseCheck
            }

        dr.ComponentLimits
        |> Array.collect (fun cl ->
            // A component with substance limits gives only the substance rows, without the component limit.
            if cl.SubstanceLimits |> Array.isEmpty then
                let l =
                    cl.Limit
                    |> Option.defaultValue { DoseLimit.limit with DoseLimitTarget = ComponentLimitTarget cl.Name }

                [| mkRow true cl.Name l |]
            else
                cl.SubstanceLimits |> Array.map (mkRow false cl.Name)
        )


    /// <summary>Returns the dose rules that match the filter; an empty filter returns all of them.</summary>
    /// <param name="routeMapping">The route mapping that matches the route names.</param>
    /// <param name="filter">The filter.</param>
    /// <param name="drs">The dose rules.</param>
    let filter routeMapping (filter: DoseFilter) (drs: DoseRule array) =
        if filter = Filter.doseFilter then
            drs
        else
            let eqs a b =
                a |> Option.map (String.equalsCapInsens b) |> Option.defaultValue true

            [|
                fun (dr: DoseRule) -> dr.Indication |> eqs filter.Indication
                fun (dr: DoseRule) -> dr.Generic.Label |> GenericLabel.toString |> eqs filter.Generic
                fun (dr: DoseRule) -> dr.Generic.Form |> PharmaceuticalForm.toString |> eqs filter.Form
                fun (dr: DoseRule) ->
                    filter.Route |> Option.isNone
                    || dr.Route |> Mapping.eqsRoute routeMapping filter.Route
                // a rule that names a department is for the patients of that department only
                if filter.PatientData |> PatientData.department |> Option.isSome then
                    fun (dr: DoseRule) ->
                        filter.PatientData
                        |> PatientData.department
                        |> PatientCategory.departmentMatches dr.PatientCategory.Department
                // Filters on the patient only when the filter has patient data other than the department.
                if filter.PatientData |> PatientData.hasDataBesidesDepartment then
                    fun (dr: DoseRule) -> dr.PatientCategory |> PatientData.matchesCategory filter.PatientData
                fun (dr: DoseRule) -> filter.DoseType |> Option.map ((=) dr.DoseType) |> Option.defaultValue true
            |]
            |> Array.fold (fun (acc: DoseRule[]) pred -> acc |> Array.filter pred) drs


    let private getMember getter (drs: DoseRule[]) =
        drs
        |> Array.map getter
        |> Array.map String.trim
        |> Array.distinctBy String.toLower
        |> Array.sortBy String.toLower


    /// Returns the distinct indications of the dose rules, sorted, ignoring case.
    let indications = getMember _.Indication


    /// Returns the distinct generic labels of the dose rules, sorted, ignoring case.
    let generics = getMember (_.Generic.Label >> GenericLabel.toString)


    /// Returns the distinct pharmaceutical forms of the dose rules, sorted, ignoring case.
    let forms = getMember (_.Generic.Form >> PharmaceuticalForm.toString)


    /// Returns the distinct routes of the dose rules, sorted, ignoring case.
    let routes = getMember _.Route


    let doseTypes (dsrs: DoseRule[]) = dsrs |> Array.map _.DoseType |> Array.distinct


    /// Returns the distinct departments of the dose rules, sorted, ignoring case.
    let departments = getMember (_.PatientCategory.Department >> Option.defaultValue "")


    /// Returns the distinct genders of the dose rules, sorted, ignoring case.
    let genders = getMember (_.PatientCategory.Gender >> Gender.toString)


    /// Returns the distinct patient categories of the dose rules as text, in patient category order.
    let patientCategories (drs: DoseRule array) =
        drs
        |> Array.map _.PatientCategory
        |> Array.sortBy PatientCategory.sortBy
        |> Array.map PatientCategory.toString
        |> Array.distinct


    /// Returns the distinct frequencies of the dose rules as text.
    let frequencies (drs: DoseRule array) = drs |> Array.map Print.printFreqs |> Array.distinct


    /// Returns all dose limits of a dose rule: each component limit with its substance limits, then the form limit.
    let allLimits (dr: DoseRule) =
        Array.append
            (dr.ComponentLimits
             |> Array.collect (fun cl -> Array.append (cl.Limit |> Option.toArray) cl.SubstanceLimits))
            (dr.FormLimit |> Option.toArray)


    /// Returns the subject fields of a warning about a dose rule: the generic, route, indication, patient category
    /// and dose type, so a sheet author can find it.
    let subject (dr: DoseRule) =
        [
            dr.Generic |> Generic.toString
            dr.Route
            dr.Indication
            dr.PatientCategory |> PatientCategory.toString
            dr.DoseType |> DoseType.toString
        ]


    /// Returns all ranges of a dose rule with their names: patient, schedule, form limit and component limits.
    let ranges (dr: DoseRule) =
        [
            yield! dr.PatientCategory |> PatientCategory.ranges
            "administration time", dr.AdministrationTime
            "interval time", dr.IntervalTime
            "duration", dr.Duration
            match dr.FormLimit with
            | Some dl -> yield! dl |> DoseLimit.ranges "form"
            | None -> ()
            for cl in dr.ComponentLimits do
                match cl.Limit with
                | Some dl -> yield! dl |> DoseLimit.ranges cl.Name
                | None -> ()

                for sl in cl.SubstanceLimits do
                    yield! sl |> DoseLimit.ranges cl.Name
        ]


    /// Returns a warning for each range with a minimum above its maximum. A dose rule is expanded for each product
    /// form, so duplicate warnings are removed.
    let invertedRanges (rules: DoseRule[]) =
        rules
        |> Array.toList
        |> List.collect (fun dr ->
            dr
            |> ranges
            |> MinMax.invertedRanges
            |> List.map (MessageContent.create MessageKind.MinimumAboveMaximum (dr |> subject))
        )
        |> List.distinct
        |> List.map Warning


    /// Returns a warning for each dose rule with an inclusive minimum administration time equal to its inclusive
    /// maximum. The time of a timed order follows from the dose quantity and the rate, so a fixed time can reject
    /// doses. A dose rule is expanded for each product form, so duplicate warnings are removed.
    let fixedAdministrationTimes (rules: DoseRule[]) =
        rules
        |> Array.toList
        |> List.choose (fun dr ->
            match dr.AdministrationTime.Min, dr.AdministrationTime.Max with
            | Some(Inclusive min as minLim), Some(Inclusive max as maxLim) when min =? max ->
                $"administration time %s{minLim |> Limit.toString true} = %s{maxLim |> Limit.toString false}"
                |> MessageContent.create MessageKind.FixedAdministrationTime (dr |> subject)
                |> Some
            | _ -> None
        )
        |> List.distinct
        |> List.map Warning


    /// Returns one warning per product without a Divisible, by GPK. A product without a GPK is skipped:
    /// it stands for a generic without a product in the formulary and has no row to give a Divisible.
    let missingDivisibles (rules: DoseRule[]) =
        rules
        |> Array.collect (_.ComponentLimits >> Array.collect _.Products)
        |> Array.filter (fun p -> p.GPK |> String.notEmpty && p.Divisible |> Option.isNone)
        |> Array.distinctBy _.GPK
        |> Array.map (fun p -> MessageContent.create MessageKind.NoDivisible [ $"GPK %s{p.GPK}"; p.Label; p.Form ] "")
        |> Array.toList
        |> List.map Warning


    /// Returns a warning of a kind for each component limit for which the check returns a detail, with the dose rule
    /// and the component as the subject; a component with the name of the generic is left out. Duplicate warnings,
    /// from the dose rules per product form, are removed.
    let componentWarnings kind check (rules: DoseRule[]) =
        rules
        |> Array.toList
        |> List.collect (fun dr ->
            dr.ComponentLimits
            |> Array.toList
            |> List.choose (fun cl ->
                // A component with the name of the generic adds nothing to the subject.
                let componentName =
                    if cl.Name |> String.equalsCapInsens (dr.Generic |> Generic.toString) then
                        ""
                    else
                        cl.Name

                cl
                |> check
                |> Option.map (MessageContent.create kind ((dr |> subject) @ [ componentName ]))
            )
        )
        |> List.distinct
        |> List.map Warning


    /// Returns a warning for each component limit with products both with and without a Divisible.
    let mixedDivisibles rules =
        rules
        |> componentWarnings
            MessageKind.ComponentWithoutDivisible
            (fun cl ->
                match cl.Products |> Array.partition (_.Divisible >> Option.isSome) with
                | [||], _
                | _, [||] -> None
                | _, without -> without |> Array.map _.Label |> String.concat ", " |> Some
            )


    /// Returns a warning for each component limit whose products in a volume unit have different Divisible values.
    let disagreeingDivisibles rules =
        rules
        |> componentWarnings
            MessageKind.DivisibleDiffers
            (fun cl ->
                let values =
                    cl.Products
                    |> Array.filter (_.FormUnit >> ValueUnit.Group.eqsGroup Units.Volume.milliLiter)
                    |> Array.choose (fun p -> p.Divisible |> Option.map (fun d -> p.Label, d))

                match values |> Array.distinctBy snd with
                | [||]
                | [| _ |] -> None
                | _ ->
                    let shown =
                        values
                        |> Array.map (fun (l, d) -> $"%s{l}: %s{d |> BigRational.toStringNl}")
                        |> String.concat ", "

                    Some shown
            )


    /// Returns all warnings for the Divisible of the products in the dose rules.
    let divisibleWarnings rules =
        (rules |> missingDivisibles)
        @ (rules |> mixedDivisibles)
        @ (rules |> disagreeingDivisibles)
