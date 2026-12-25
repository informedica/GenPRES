namespace Informedica.GenForm.Lib


/// Parses the SolutionRules sheet into solution rules, filters the solution rules, and reports warnings for the rows
/// and against the dose rules.
module SolutionRule =

    open Informedica.Utils.Lib.BCL
    open Informedica.Utils.Lib
    open Informedica.GenUnits.Lib
    open Informedica.GenCore.Lib.Ranges

    open Utils

    type GenPresProduct = Informedica.ZIndex.Lib.Types.GenPresProduct


    /// Returns the name of a dilution target and a key of the kind and the lower case name.
    module DilutionTarget =


        /// The name of the component or the substance.
        let toString =
            function
            | DilutionTarget.Component s
            | DilutionTarget.Substance s -> s


        /// Returns the kind of the target, "component" or "substance", with its name in lower case, so that names
        /// that differ only in case give the same key.
        let key =
            function
            | DilutionTarget.Component s -> "component", s |> String.toLower
            | DilutionTarget.Substance s -> "substance", s |> String.toLower


    /// Creates a dilution limit for a target without any limit set.
    module DilutionLimit =


        /// A DilutionLimit on the target with no limits set.
        let create target =
            {
                DilutionLimitTarget = target
                Quantity = MinMax.empty
                QuantityAdjust = MinMax.empty
                Quantities = None
                Concentration = MinMax.empty
                Products = [||]
            }


    /// Holds the solution limit without any limit set.
    module SolutionLimit =


        /// A SolutionLimit with no limits set.
        let empty =
            {
                Div = None
                Volumes = None
                Volume = MinMax.empty
                VolumeAdjust = MinMax.empty
                DripRate = MinMax.empty
                DoseFraction = MinMax.empty
            }


    let fromTupleInclExcl = MinMax.fromTuple Inclusive Exclusive


    let fromTupleInclIncl = MinMax.fromTuple Inclusive Inclusive


    let parseSolutionRuleData (data: string[][]) : Result<_, Message list> =
        try
            data
            |> fun data ->
                let getColumn = data |> Array.head |> Csv.getStringColumn

                data
                |> Array.tail
                |> Array.map (fun r ->
                    let get = getColumn r >> String.trim

                    let getOpt =
                        getColumn r
                        >> String.trim
                        >> fun s -> if s |> String.isNullOrWhiteSpace then None else Some s

                    let toBrOpt = BigRational.toBrs >> Array.tryHead

                    let toPhOpt = toBrOpt >> Option.map (BigRational.toDecimal >> (*) 1m<pH>)

                    let names = String.split "|" >> List.map String.trim >> List.filter String.notEmpty

                    {
                        Id = get "Id" |> HashId.create
                        RowId = get "RowId" |> HashId.create
                        RuleId = get "RuleId" |> HashId.create
                        RowNo = get "RowNo" |> Int32.tryParse |> Option.defaultValue 0
                        // solution rule section
                        Generic = get "Generic"
                        Form = get "Form"
                        Route = get "Route"
                        Indication = get "Indication"
                        GPKs = get "GPKs" |> ProductId.parseCodes
                        HPKs = get "HPKs" |> ProductId.parseCodes
                        Location = getOpt "Loc"
                        Department = getOpt "Dep"
                        SourceText = get "SourceText"
                        CVL = get "CVL"
                        PVL = get "PVL"
                        MinAge = get "MinAge" |> toBrOpt
                        MaxAge = get "MaxAge" |> toBrOpt
                        MinWeight = get "MinWeight" |> toBrOpt
                        MaxWeight = get "MaxWeight" |> toBrOpt
                        MinGestAge = get "MinGestAge" |> toBrOpt
                        MaxGestAge = get "MaxGestAge" |> toBrOpt
                        MinDose = get "MinDose" |> toBrOpt
                        MaxDose = get "MaxDose" |> toBrOpt
                        DoseType = get "DoseType"
                        DoseText = get "DoseText"
                        Diluents = get "Diluents" |> names
                        Volumes = get "Volumes" |> BigRational.toBrs
                        Div = get "Div" |> toBrOpt
                        MinVol = get "MinVol" |> toBrOpt
                        MaxVol = get "MaxVol" |> toBrOpt
                        MinVolAdj = get "MinVolAdj" |> toBrOpt
                        MaxVolAdj = get "MaxVolAdj" |> toBrOpt
                        AdjustUnit = get "AdjustUnit"
                        MinPerc = get "MinPerc" |> toBrOpt
                        MaxPerc = get "MaxPerc" |> toBrOpt
                        // dilution limit section
                        Component = get "Component"
                        Substance = get "Substance"
                        Unit = get "Unit"
                        Quantities = get "Quantities" |> BigRational.toBrs
                        MinQty = get "MinQty" |> toBrOpt
                        MaxQty = get "MaxQty" |> toBrOpt
                        MinQtyAdj = get "MinQtyAdj" |> toBrOpt
                        MaxQtyAdj = get "MaxQtyAdj" |> toBrOpt
                        MinDrip = get "MinDrip" |> toBrOpt
                        MaxDrip = get "MaxDrip" |> toBrOpt
                        MinConc = get "MinConc" |> toBrOpt
                        MaxConc = get "MaxConc" |> toBrOpt
                        ShelfLife = get "ShelfLife" |> toBrOpt
                        ShelfTemp = get "ShelfTemp"
                        MinPh = get "MinPh" |> toPhOpt
                        MaxPh = get "MaxPh" |> toPhOpt
                        CombY = get "CombY" |> names
                        NonCombY = get "NonCombY" |> names
                        Notes = get "Notes"
                        PrepText = get "PrepText"
                        AdminText = get "AdminText"
                    }
                )
            |> Ok
        with exn ->
            Result.createError "SolutionRule.getResult" exn


    let getData source =
        Workbook.getDataFromSheet source "SolutionRules"
        |> Result.bind parseSolutionRuleData


    /// The Component value of a SolutionRules row that limits the diluent of the rule, whichever diluent
    /// is chosen.
    let diluentComponent = "diluent"


    /// Whether a SolutionRules row is a diluent row: "diluent" in the Component column and no substance.
    let isDiluentRow (r: SolutionRuleData) =
        r.Substance |> String.isNullOrWhiteSpace
        && r.Component |> String.equalsCapInsens diluentComponent


    /// Returns the parenteral products that the Diluents cell of a row names, in the order of the cell, each
    /// product once.
    let diluentProducts (parenteral: ProductComponent[]) (r: SolutionRuleData) =
        r.Diluents
        |> List.toArray
        |> Array.choose (fun s -> parenteral |> Array.tryFind (_.Generic >> String.equalsCapInsens s))
        |> Array.distinctBy _.Generic


    /// Replaces each diluent row with one row per diluent of the row, with the generic of the diluent as the
    /// Component. A diluent row without diluents and the other rows are returned unchanged.
    let expandDiluentRows parenteral rows =
        rows
        |> Array.collect (fun r ->
            match r |> isDiluentRow, r |> diluentProducts parenteral with
            | true, dils when dils |> Array.isEmpty |> not ->
                dils |> Array.map (fun p -> { r with Component = p.Generic })
            | _ -> [| r |]
        )


    /// Returns the fields that identify a solution rule: every field that is the same for all rows of the
    /// rule, except the source text.
    let ruleKeyFields (r: SolutionRuleData) =
        let optToStr toStr = Option.map toStr >> Option.defaultValue ""
        let optBrToStr = optToStr BigRational.toString

        [
            r.Generic
            r.Form
            r.Route
            r.Indication
            r.GPKs |> String.concat ";"
            r.HPKs |> String.concat ";"
            r.DoseType
            r.DoseText
            r.Location |> Option.defaultValue ""
            r.Department |> Option.defaultValue ""
            r.CVL
            r.PVL
            r.MinAge |> optBrToStr
            r.MaxAge |> optBrToStr
            r.MinWeight |> optBrToStr
            r.MaxWeight |> optBrToStr
            r.MinGestAge |> optBrToStr
            r.MaxGestAge |> optBrToStr
            r.MinDose |> optBrToStr
            r.MaxDose |> optBrToStr
            r.Diluents |> String.concat "|"
            r.AdjustUnit
            r.Div |> optBrToStr
            r.Volumes |> Array.map BigRational.toString |> String.concat ";"
            r.MinVol |> optBrToStr
            r.MaxVol |> optBrToStr
            r.MinVolAdj |> optBrToStr
            r.MaxVolAdj |> optBrToStr
            r.MinDrip |> optBrToStr
            r.MaxDrip |> optBrToStr
            r.MinPerc |> optBrToStr
            r.MaxPerc |> optBrToStr
            r.ShelfLife |> optBrToStr
            r.ShelfTemp
            r.MinPh |> optToStr string
            r.MaxPh |> optToStr string
            r.CombY |> String.concat "|"
            r.NonCombY |> String.concat "|"
            r.Notes
            r.PrepText
            r.AdminText
        ]


    /// Returns the dilution target of a row: the substance when the row names a substance, otherwise the component.
    /// An order looks up a dilution limit by this target. Raises an InvalidOperationException for a row without a
    /// substance and a component.
    let dilutionTarget (r: SolutionRuleData) =
        match r.Substance, r.Component with
        | s, _ when s |> String.notEmpty -> s |> DilutionTarget.Substance
        | _, c when c |> String.notEmpty -> c |> DilutionTarget.Component
        | _ -> invalidOp "Dilution limit should be either a substance or a component limit"


    /// Returns the key of the dilution target of a row: the kind and the name in lower case, so that a component and
    /// a substance with the same name are two targets.
    let dilutionTargetKey (r: SolutionRuleData) =
        let kind, name = r |> dilutionTarget |> DilutionTarget.key
        [ kind; name ]


    /// Returns the fields that identify a row of a solution rule: the fields of the rule, with the dilution target
    /// of the row. The dilution limits of the row are left out, so two rows of a rule with the same dilution
    /// target have the same RowId.
    let rowKeyFields (r: SolutionRuleData) = ruleKeyFields r @ dilutionTargetKey r


    /// Returns every field of a SolutionRules row except the ids and the source text: the fields of the rule, with
    /// the component, the substance and the dilution limits of the row.
    let dataIdFields (r: SolutionRuleData) =
        let optBrToStr = Option.map BigRational.toString >> Option.defaultValue ""

        ruleKeyFields r
        @ [
            r.Component
            r.Substance
            r.Unit
            r.Quantities |> Array.map BigRational.toString |> String.concat ";"
            r.MinQty |> optBrToStr
            r.MaxQty |> optBrToStr
            r.MinQtyAdj |> optBrToStr
            r.MaxQtyAdj |> optBrToStr
            r.MinConc |> optBrToStr
            r.MaxConc |> optBrToStr
        ]


    /// Sets the Id of a row to the hash of every field of the row except the ids and the source text.
    let setDataId (r: SolutionRuleData) = { r with Id = r |> dataIdFields |> HashId.ofFields }


    /// Sets the RuleId and the RowId of each row to the hash of its fields, and numbers the rows of each rule
    /// from 0. The rows keep their order.
    let setDataHashIds (data: SolutionRuleData[]) =
        data
        |> Array.mapFold
            (fun counts r ->
                let ruleId = r |> ruleKeyFields |> HashId.ofFields
                let n = counts |> Map.tryFind ruleId |> Option.defaultValue 0

                { r with
                    RowId = r |> rowKeyFields |> HashId.ofFields
                    RuleId = ruleId
                    RowNo = n
                },
                counts |> Map.add ruleId (n + 1)
            )
            Map.empty
        |> fst


    /// Whether a SolutionRules row has a dilution limit: a list of quantities, or a minimum or a maximum of the
    /// quantity, the quantity per adjust unit or the concentration.
    let hasDilutionLimit (r: SolutionRuleData) =
        r.Quantities |> Array.isEmpty |> not
        || [ r.MinQty; r.MaxQty; r.MinQtyAdj; r.MaxQtyAdj; r.MinConc; r.MaxConc ]
           |> List.exists Option.isSome


    /// Removes rows with the same RowId, that is the same rule and dilution target, and keeps the first row with a
    /// dilution limit, or the first row when no row has one. The row that is kept gets the source text of the first
    /// row, so a rule keeps the source text of its first row. Returns a warning for each RowId whose rows have
    /// different dilution limits. The rows keep their order.
    let dedupRowsByRowId (rows: SolutionRuleData[]) =
        let limits (r: SolutionRuleData) =
            r.Unit, r.Quantities, r.MinQty, r.MaxQty, r.MinQtyAdj, r.MaxQtyAdj, r.MinConc, r.MaxConc

        let groups = rows |> Array.groupBy _.RowId

        let warns =
            groups
            |> Array.choose (fun (_, grp) ->
                let n = grp |> Array.filter hasDilutionLimit |> Array.distinctBy limits |> Array.length

                grp
                |> Array.tryHead
                |> Option.filter (fun _ -> n > 1)
                |> Option.map (fun r ->
                    MessageContent.create
                        MessageKind.DuplicateSolutionRuleRow
                        [ r.Generic; r.Route; r.Component; r.Substance ]
                        $"%i{n} rows"
                )
            )
            |> Array.toList

        let kept =
            groups
            |> Array.choose (fun (_, grp) ->
                grp
                |> Array.tryHead
                |> Option.map (fun first ->
                    let r = grp |> Array.tryFind hasDilutionLimit |> Option.defaultValue first
                    { r with SourceText = first.SourceText }
                )
            )

        kept, warns


    /// Sets the Id of each row, expands the diluent rows, sets the other ids and keeps one row for each RowId.
    /// The rows of an expanded diluent row keep the Id of the diluent row. Returns the rows with the warnings of
    /// dedupRowsByRowId.
    let dedupedRows parenteral data =
        data
        |> Array.map setDataId
        |> expandDiluentRows parenteral
        |> setDataHashIds
        |> dedupRowsByRowId


    /// The header line of the solution rules, with the columns in the order that dataToCsv writes them.
    let headers =
        [
            "Id"
            "RowId"
            "RowNo"
            "RuleId"
            "Generic"
            "Form"
            "Route"
            "Indication"
            "GPKs"
            "HPKs"
            "DoseType"
            "DoseText"
            "Loc"
            "Dep"
            "SourceText"
            "CVL"
            "PVL"
            "MinAge"
            "MaxAge"
            "MinWeight"
            "MaxWeight"
            "MinGestAge"
            "MaxGestAge"
            "MinDose"
            "MaxDose"
            "Diluents"
            "Div"
            "Volumes"
            "MinVol"
            "MaxVol"
            "MinVolAdj"
            "MaxVolAdj"
            "MinDrip"
            "MaxDrip"
            "MinPerc"
            "MaxPerc"
            "AdjustUnit"
            "Component"
            "Substance"
            "Unit"
            "Quantities"
            "MinQty"
            "MaxQty"
            "MinQtyAdj"
            "MaxQtyAdj"
            "MinConc"
            "MaxConc"
            "ShelfLife"
            "ShelfTemp"
            "MinPh"
            "MaxPh"
            "CombY"
            "NonCombY"
            "PrepText"
            "AdminText"
            "Notes"
        ]
        |> String.concat "\t"
        |> List.singleton


    /// Writes solution rule rows as tab-separated lines in the column order of headers, after the header line.
    /// Numbers are written as doubles.
    let dataToCsv (data: SolutionRuleData[]) =
        let brToString = BigRational.toDouble >> string
        let brOptToString = Option.map brToString >> Option.defaultValue ""
        let brsToString = Array.map brToString >> String.concat ";"
        let phToString = Option.map string >> Option.defaultValue ""

        data
        |> Array.toList
        |> List.map (fun r ->
            [
                r.Id |> HashId.toString
                r.RowId |> HashId.toString
                string r.RowNo
                r.RuleId |> HashId.toString
                r.Generic
                r.Form
                r.Route
                r.Indication
                r.GPKs |> String.concat ";"
                r.HPKs |> String.concat ";"
                r.DoseType
                r.DoseText
                r.Location |> Option.defaultValue ""
                r.Department |> Option.defaultValue ""
                r.SourceText
                r.CVL
                r.PVL
                r.MinAge |> brOptToString
                r.MaxAge |> brOptToString
                r.MinWeight |> brOptToString
                r.MaxWeight |> brOptToString
                r.MinGestAge |> brOptToString
                r.MaxGestAge |> brOptToString
                r.MinDose |> brOptToString
                r.MaxDose |> brOptToString
                r.Diluents |> String.concat "|"
                r.Div |> brOptToString
                r.Volumes |> brsToString
                r.MinVol |> brOptToString
                r.MaxVol |> brOptToString
                r.MinVolAdj |> brOptToString
                r.MaxVolAdj |> brOptToString
                r.MinDrip |> brOptToString
                r.MaxDrip |> brOptToString
                r.MinPerc |> brOptToString
                r.MaxPerc |> brOptToString
                r.AdjustUnit
                r.Component
                r.Substance
                r.Unit
                r.Quantities |> brsToString
                r.MinQty |> brOptToString
                r.MaxQty |> brOptToString
                r.MinQtyAdj |> brOptToString
                r.MaxQtyAdj |> brOptToString
                r.MinConc |> brOptToString
                r.MaxConc |> brOptToString
                r.ShelfLife |> brOptToString
                r.ShelfTemp
                r.MinPh |> phToString
                r.MaxPh |> phToString
                r.CombY |> String.concat "|"
                r.NonCombY |> String.concat "|"
                r.PrepText
                r.AdminText
                r.Notes
            ]
            |> List.map Tsv.cell
            |> String.concat "\t"
        )
        |> List.append headers


    /// Returns the ranges of a solution rule, each as the name of its columns without Min or Max, the min and the
    /// max: the patient ranges, the dose and the solution limits.
    let ruleRanges (r: SolutionRuleData) =
        [
            "Age", r.MinAge, r.MaxAge
            "Weight", r.MinWeight, r.MaxWeight
            "GestAge", r.MinGestAge, r.MaxGestAge
            "Dose", r.MinDose, r.MaxDose
            "Vol", r.MinVol, r.MaxVol
            "VolAdj", r.MinVolAdj, r.MaxVolAdj
            "Perc", r.MinPerc, r.MaxPerc
            "Drip", r.MinDrip, r.MaxDrip
        ]


    /// Returns the dilution limit ranges of a row of a solution rule, each as the name of its columns without Min
    /// or Max, the min and the max.
    let limitRanges (r: SolutionRuleData) =
        [
            "Qty", r.MinQty, r.MaxQty
            "QtyAdj", r.MinQtyAdj, r.MaxQtyAdj
            "Conc", r.MinConc, r.MaxConc
        ]


    /// Returns the name of the dilution target of a row: the substance when the row names one, otherwise the
    /// component.
    let targetName (r: SolutionRuleData) =
        if r.Substance |> String.notEmpty then
            r.Substance
        else
            r.Component


    /// Returns a reason for each range of a solution rule, given as its rows, that has a problem, and for each
    /// negative value in Volumes or Quantities. Every row is checked. A rule range or a volume that several rows
    /// share gives a single reason.
    let rangeRefusals (rows: SolutionRuleData[]) =
        let negatives = Array.filter (fun v -> v < 0N)

        [
            for r in rows do
                for problem in r |> ruleRanges |> MinMax.rangeProblems do
                    $"the rule has %s{problem}"

                for v in r.Volumes |> negatives do
                    $"the rule has the negative value %s{v |> BigRational.toString} in Volumes"

                for problem in r |> limitRanges |> MinMax.rangeProblems do
                    $"the row for %s{r |> targetName} has %s{problem}"

                for v in r.Quantities |> negatives do
                    let v = v |> BigRational.toString
                    $"the row for %s{r |> targetName} has the negative value %s{v} in Quantities"
        ]
        |> List.distinct


    /// Returns the reasons of each refused solution rule by the id of the rule. The rows are grouped by the
    /// fields of the rule, as ofRows groups them.
    let refusals data =
        data
        |> Array.groupBy (ruleKeyFields >> HashId.ofFields)
        |> Array.choose (fun (ruleId, rows) ->
            match rows |> rangeRefusals with
            | [] -> None
            | reasons -> Some(ruleId, reasons)
        )
        |> Map.ofArray


    /// Whether the rule of a row is refused.
    let isRefused refusals (r: SolutionRuleData) =
        refusals |> Map.containsKey (r |> ruleKeyFields |> HashId.ofFields)


    /// Maps the rows into solution rules, without the range checks.
    let ofRows
        routeMapping
        (parenteral: ProductComponent[])
        (products: ProductComponent[])
        data
        : Result<_, Message list>
        =
        // One row for each dilution target of a rule, the diluent rows expanded to their diluents.
        let rows = data |> dedupedRows parenteral |> fst

        // The Id of each row that is used. A row of an expanded diluent row has the Id of the diluent row.
        let usedIds = rows |> Array.map _.Id |> Set.ofArray

        // The ids of the rows of each rule as the data has them, for the rows that are used. A diluent row is one
        // row here, with the RowId of the diluent row.
        let dataIds =
            data
            |> Array.map setDataId
            |> setDataHashIds
            |> Array.filter (fun r -> usedIds |> Set.contains r.Id)
            // two rows with the same content have the same Id and are one row of the rule
            |> Array.distinctBy _.Id
            |> Array.groupBy _.RuleId
            |> Array.map (fun (ruleId, rs) ->
                let rs = rs |> Array.sortBy _.RowNo |> Array.toList

                ruleId, rs |> List.map (fun r -> r.RowId, r.Id) |> RuleDataId.create ruleId None
            )
            |> Map.ofArray

        rows
        |> Array.groupBy (fun r ->
            let du = r.Unit |> UnitsParse.fromString
            let au = r.AdjustUnit |> Units.adjustUnit

            {
                // a solution rule is one data rule, so the RuleId is unique for the rule
                Id = r.RuleId
                // set below from the rows of the rule as the data has them
                DataId = RuleDataId.empty
                // set below from the first row of the rule: the source text does not identify the rule
                SourceText = ""
                GPKs = r.GPKs
                HPKs = r.HPKs
                Generic = r.Generic
                Form =
                    if r.Form |> String.isNullOrWhiteSpace then
                        None
                    else
                        r.Form |> Some
                Route = r.Route
                Indication =
                    if r.Indication |> String.isNullOrWhiteSpace then
                        None
                    else
                        r.Indication |> Some
                PatientCategory =
                    { PatientCategory.ofAgeAndWeight r.MinAge r.MaxAge r.MinWeight r.MaxWeight with
                        Location = r.Location
                        Department = r.Department
                        Access =
                            if r.CVL = "x" then CVL
                            else if r.PVL = "x" then PVL
                            else AnyAccess
                        GestAge = (r.MinGestAge, r.MaxGestAge) |> fromTupleInclExcl (Some Units.day)
                    }
                Dose = (r.MinDose, r.MaxDose) |> fromTupleInclIncl du
                AdjustUnit = au
                DoseType = DoseType.fromString r.DoseType r.DoseText
                // Keep the order of the cell: an order takes the first diluent when no diluent is chosen.
                Diluents = r |> diluentProducts parenteral
                SolutionLimit =
                    {
                        Div = r.Div
                        Volumes =
                            if r.Volumes |> Array.isEmpty then
                                None
                            else
                                r.Volumes |> ValueUnit.withUnit Units.mL |> Some
                        Volume = (r.MinVol, r.MaxVol) |> fromTupleInclIncl (Some Units.mL)
                        VolumeAdjust =
                            (r.MinVolAdj, r.MaxVolAdj)
                            |> fromTupleInclIncl (au |> Option.map (fun adj -> Units.mL |> ValueUnit.per adj))
                        DripRate =
                            (r.MinDrip, r.MaxDrip)
                            |> fromTupleInclIncl (Some(Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour))
                        DoseFraction = (r.MinPerc, r.MaxPerc) |> fromTupleInclIncl (Some Units.Count.times)
                    }
                DilutionLimits = [||]
                ShelfLife = r.ShelfLife |> Option.map (ValueUnit.singleWithUnit Units.Time.minute)
                StorageCondition = r.ShelfTemp
                MinPh = r.MinPh
                MaxPh = r.MaxPh
                SameLine = r.CombY |> List.toArray
                NotSameLine = r.NonCombY |> List.toArray
                Notes = r.Notes
                PrepText = r.PrepText
                AdminText = r.AdminText
            }
        )
        |> Array.map (fun (solRule, rs) ->
            { solRule with
                // the Id of a solution rule is its RuleId, and every rule has rows in the data
                DataId = dataIds |> Map.find solRule.Id
                SourceText = rs |> Array.head |> _.SourceText
                DilutionLimits =
                    rs
                    // a diluent row is left only when the rule has no diluent, and then limits nothing
                    |> Array.filter (isDiluentRow >> not)
                    |> Array.map (fun l ->
                        let u = l.Unit |> UnitsParse.fromString
                        // a quantity per adjust needs the adjust unit of the rule
                        let uAdj = Option.map2 (fun u adj -> u |> ValueUnit.per adj) u solRule.AdjustUnit

                        {
                            DilutionLimitTarget = l |> dilutionTarget
                            Quantity = (l.MinQty, l.MaxQty) |> fromTupleInclIncl u
                            QuantityAdjust = (l.MinQtyAdj, l.MaxQtyAdj) |> fromTupleInclIncl uAdj
                            Quantities =
                                if l.Quantities |> Array.isEmpty then
                                    None
                                else
                                    match u with
                                    | None -> None
                                    | Some u -> l.Quantities |> ValueUnit.withUnit u |> Some
                            Concentration =
                                let u = u |> Option.map (ValueUnit.per Units.Volume.milliLiter)
                                (l.MinConc, l.MaxConc) |> fromTupleInclIncl u
                            Products =
                                products
                                |> Array.filter (fun p ->
                                    p.Generic = l.Component
                                    && solRule.Form
                                       |> Option.map (fun s -> s |> String.equalsCapInsens p.Form)
                                       |> Option.defaultValue true
                                    && p.Routes |> Array.exists (Mapping.eqsRoute routeMapping (Some solRule.Route))
                                )
                                // the GPKs and HPKs of the rule are products of its generic, not of its diluents
                                // or other components
                                |> fun ps ->
                                    if l.Component |> String.equalsCapInsens solRule.Generic then
                                        ps |> Product.narrow "" solRule.GPKs solRule.HPKs
                                    else
                                        ps
                        }
                    )
                    // filter out dilution limits that are empty
                    |> Array.filter (fun dilutionLimit ->
                        (dilutionLimit.Concentration |> MinMax.isEmpty
                         && dilutionLimit.Quantities |> Option.isNone
                         && dilutionLimit.QuantityAdjust |> MinMax.isEmpty
                         && dilutionLimit.Quantity |> MinMax.isEmpty)
                        |> not
                    )

            }
        )
        |> Ok


    /// Returns the solution rules, without those refused by the range checks.
    let map routeMapping parenteral products data =
        let refusals = data |> refusals

        data
        |> Array.filter (isRefused refusals >> not)
        |> ofRows routeMapping parenteral products


    /// The solution rules refused by the range checks, each with the reasons.
    let refused routeMapping parenteral products data =
        let refusals = data |> refusals

        data
        |> Array.filter (isRefused refusals)
        |> ofRows routeMapping parenteral products
        |> Result.map (Array.map (fun solRule -> solRule, refusals |> Map.find solRule.Id))


    /// Returns the subject fields of a warning about a solution rule: the generic, form, route, indication, patient
    /// category (with the department) and dose type of the rule, as they appear in the sheet.
    let subject (solRule: SolutionRule) =
        [
            solRule.Generic
            solRule.Form |> Option.defaultValue ""
            solRule.Route
            solRule.Indication |> Option.defaultValue ""
            solRule.PatientCategory |> PatientCategory.toString
            solRule.DoseType |> DoseType.toString
        ]


    /// One warning per component or substance with more than one dilution limit in a solution rule.
    /// Names are compared case-insensitively. An order takes only the first dilution limit.
    let repeatedTargets (rules: SolutionRule[]) =
        rules
        |> Array.toList
        |> List.collect (fun solRule ->
            solRule.DilutionLimits
            |> Array.toList
            |> List.groupBy (_.DilutionLimitTarget >> DilutionTarget.key)
            |> List.filter (fun (_, dls) -> dls |> List.length > 1)
            |> List.map (fun ((kind, _), dls) ->
                let name = dls |> List.head |> _.DilutionLimitTarget |> DilutionTarget.toString

                MessageContent.create
                    MessageKind.MultipleDilutionLimits
                    (solRule |> subject)
                    $"%i{dls |> List.length} dilution limits for the %s{kind} %s{name}"
            )
        )
        |> List.distinct
        |> List.map Warning


    /// Returns the limit, or None when the limit is 0, because a limit of 0 counts as empty.
    let nonZeroLimit (lim: Limit option) =
        lim |> Option.filter (Limit.getValueUnit >> ValueUnit.isZero >> not)


    /// Whether a dilution limit bounds the volume of the preparation: it has a maximum quantity or a
    /// maximum quantity per kg, and a minimum concentration above 0. The maximum quantity divided by
    /// the minimum concentration is then a maximum volume.
    let boundsPreparation (dilutionLimit: DilutionLimit) =
        (dilutionLimit.Quantity.Max.IsSome || dilutionLimit.QuantityAdjust.Max.IsSome)
        && dilutionLimit.Concentration.Min
           |> Option.exists (Limit.getValueUnit >> ValueUnit.gtZero)


    /// One warning per solution rule with a maximum dose fraction but no minimum, and no maximum
    /// volume, no list of volumes, no maximum volume per kg and no dilution limit that bounds the
    /// volume. The dose count then has no maximum and the preparation cannot be set.
    let openDoseCounts (rules: SolutionRule[]) =
        rules
        |> Array.filter (fun solRule ->
            let sl = solRule.SolutionLimit

            sl.DoseFraction.Max |> nonZeroLimit |> Option.isSome
            && sl.DoseFraction.Min |> nonZeroLimit |> Option.isNone
            && sl.Volume.Max |> Option.isNone
            && sl.Volumes |> Option.isNone
            && sl.VolumeAdjust.Max |> Option.isNone
            && solRule.DilutionLimits |> Array.exists boundsPreparation |> not
        )
        |> Array.map (fun solRule -> MessageContent.create MessageKind.DoseFractionWithoutLimit (solRule |> subject) "")
        |> Array.toList
        |> List.distinct
        |> List.map Warning


    /// Groups SolutionRules rows by their rule key fields, the fields the RuleId is a hash of. The groups and the
    /// rows in each group keep the order of the rows.
    let rowsByRuleKeyFields data = data |> Array.groupBy ruleKeyFields |> Array.map snd


    /// Maps rows together to solution rules and returns the subject fields of a warning about the first solution
    /// rule; None when the rows map to no solution rule. Rows with the same rule key fields and a dose range in
    /// different units map to more than one solution rule.
    let subjectOfRows parenteral rows =
        match rows |> map [||] parenteral [||] with
        | Ok rules -> rules |> Array.tryHead |> Option.map subject
        | Error _ -> None


    /// One warning per solution rule whose Diluents cell names no parenteral product, so the rule
    /// loads without diluents.
    let missingDiluents parenteral data =
        data
        |> Array.filter (fun r -> r.Diluents |> List.exists String.notEmpty)
        |> Array.filter (diluentProducts parenteral >> Array.isEmpty)
        |> rowsByRuleKeyFields
        |> Array.choose (fun rows ->
            let diluents =
                rows
                |> Array.collect (_.Diluents >> List.toArray)
                |> Array.filter String.notEmpty
                |> Array.distinct
                |> String.concat "|"

            rows
            |> subjectOfRows parenteral
            |> Option.map (fun subject ->
                MessageContent.create MessageKind.NoProductForDiluents subject diluents
                |> Warning
            )
        )
        |> Array.toList


    /// One warning per solution rule with a diluent row but no diluent, because its Diluents cell is
    /// empty or names no parenteral product. The diluent row then limits nothing.
    let diluentRowsWithoutDiluent parenteral data =
        data
        |> rowsByRuleKeyFields
        |> Array.filter (Array.exists (fun r -> r |> isDiluentRow && r |> diluentProducts parenteral |> Array.isEmpty))
        |> Array.choose (
            subjectOfRows parenteral
            >> Option.map (fun subject ->
                MessageContent.create MessageKind.DiluentRowWithoutDiluent subject "" |> Warning
            )
        )
        |> Array.toList


    /// Whether a SolutionRules row has a volume or a quantity per adjust.
    let hasLimitPerAdjust (r: SolutionRuleData) =
        [ r.MinVolAdj; r.MaxVolAdj; r.MinQtyAdj; r.MaxQtyAdj ]
        |> List.exists Option.isSome


    /// One warning per solution rule with a row that has a volume or a quantity per adjust but no adjust unit,
    /// so the limit is left out.
    let missingAdjustUnits parenteral data =
        data
        |> rowsByRuleKeyFields
        |> Array.filter (
            Array.exists (fun r -> r |> hasLimitPerAdjust && r.AdjustUnit |> Units.adjustUnit |> Option.isNone)
        )
        |> Array.choose (
            subjectOfRows parenteral
            >> Option.map (fun subject ->
                MessageContent.create MessageKind.AdjustValueWithoutAdjustUnit subject ""
                |> Warning
            )
        )
        |> Array.toList


    /// Returns the rule key fields of a row without the adjust unit and the volume per adjust. Rows with the same
    /// fields have the same rule key fields when they also give the same adjust unit and the same volume per adjust.
    let ruleKeyFieldsWithoutAdjust (r: SolutionRuleData) =
        { r with
            AdjustUnit = ""
            MinVolAdj = None
            MaxVolAdj = None
        }
        |> ruleKeyFields


    /// One warning per solution rule whose rows give different adjust units, so the rows form separate rules.
    let mixedAdjustUnits parenteral data =
        data
        |> Array.groupBy ruleKeyFieldsWithoutAdjust
        |> Array.choose (fun (_, rows) ->
            let units = rows |> Array.map (_.AdjustUnit >> Units.adjustUnit) |> Array.distinct

            if units |> Array.length > 1 then
                let text =
                    units
                    |> Array.map (fun u ->
                        match DoseRule.adjStr u with
                        | "" -> "none"
                        | s -> s
                    )
                    |> String.concat ", "

                rows
                |> subjectOfRows parenteral
                |> Option.map (fun subject ->
                    MessageContent.create MessageKind.SolutionRuleAdjustUnitsDiffer subject text
                    |> Warning
                )
            else
                None
        )
        |> Array.toList


    /// Returns one warning for each solution rule whose rows give different source texts. A source text is the
    /// text one rule is a translation of, so rows with different source texts cannot be one rule.
    let mixedSourceTexts (data: SolutionRuleData[]) =
        data
        |> setDataHashIds
        |> Array.groupBy _.RuleId
        |> Array.filter (snd >> Array.distinctBy _.SourceText >> Array.length >> (<) 1)
        |> Array.map (fun (_, rs) ->
            MessageContent.create MessageKind.SolutionRuleSourceTextsDiffer [ rs[0].Generic; rs[0].Route ] ""
            |> Warning
        )
        |> Array.toList


    /// Returns one warning for each rule and dilution target whose rows give different dilution limits.
    let duplicateRows parenteral (data: SolutionRuleData[]) = data |> dedupedRows parenteral |> snd |> List.map Warning


    /// Whether a solution rule applies to a dose rule: the same generic and route, and the same form,
    /// indication and dose type when the solution rule names them, matched as the function filter
    /// matches them for an order. Rules that name different departments or different locations do
    /// not match.
    let appliesToDoseRule routeMapping (solRule: SolutionRule) (dr: DoseRule) =
        solRule.Generic |> String.equalsCapInsens (dr.Generic |> Generic.genericName)
        && PatientCategory.canMeet solRule.PatientCategory.Department dr.PatientCategory.Department
        && PatientCategory.canMeet solRule.PatientCategory.Location dr.PatientCategory.Location
        && solRule.Form
           |> Option.forall (String.equalsCapInsens (dr.Generic.Form |> PharmaceuticalForm.toString))
        && solRule.Indication |> Option.forall (String.equalsCapInsens dr.Indication)
        && solRule.Route |> Mapping.eqsRoute routeMapping (Some dr.Route)
        && (solRule.DoseType = NoDoseType
            || if solRule.DoseType |> DoseType.getText |> String.isNullOrWhiteSpace then
                   DoseType.eqsType solRule.DoseType dr.DoseType
               else
                   DoseType.eqs solRule.DoseType dr.DoseType)


    /// Returns the dose rules without those a refused solution rule applies to, and one warning per refused
    /// solution rule. Without this, the dose rules would make orders without the dilution limits of the rule.
    let withoutRefused routeMapping (refused: (SolutionRule * string list)[]) (doseRules: DoseRule[]) =
        let applies dr =
            refused
            |> Array.exists (fun (solRule, _) -> appliesToDoseRule routeMapping solRule dr)

        doseRules |> Array.filter (applies >> not),
        [
            for solRule, reasons in refused do
                let n =
                    doseRules
                    |> Array.filter (appliesToDoseRule routeMapping solRule)
                    |> Array.length

                MessageContent.create
                    MessageKind.SolutionRuleLeftOut
                    (solRule |> subject)
                    $"""%s{reasons |> String.concat "; "}; %i{n} dose rules of %s{solRule.Generic} are left out with it, until the sheet is fixed"""
                |> Warning
        ]


    /// Whether the adjust unit of the solution rule fits the adjust unit of the dose rule: the two are the same,
    /// or the dose rule or the solution rule has none.
    let adjustUnitsMatch (dr: DoseRule) (solRule: SolutionRule) =
        match dr.AdjustUnit, solRule.AdjustUnit with
        | Some du, Some su -> du |> Units.eqsUnit su
        | _ -> true


    /// Whether a solution rule applies to a dose rule and can meet a patient of that dose rule.
    let canShareDoseRule routeMapping (dr: DoseRule) (solRule: SolutionRule) =
        dr |> appliesToDoseRule routeMapping solRule
        && PatientCategory.canShare solRule.PatientCategory dr.PatientCategory


    /// Whether a solution rule applies to a dose rule, can meet a patient of that dose rule, and fits its adjust
    /// unit.
    let canMeetDoseRule routeMapping dr solRule =
        canShareDoseRule routeMapping dr solRule && adjustUnitsMatch dr solRule


    /// Leaves out the solution rules whose adjust unit differs from the adjust unit of the dose rule. A solution
    /// rule stays when it or the dose rule has no adjust unit.
    let forDoseRule dr solRules = solRules |> Array.filter (adjustUnitsMatch dr)


    /// Whether the solution rule applies to one of the products. A rule without GPKs and HPKs applies to all
    /// products. A rule with GPKs needs a product with one of the GPKs, and a rule with HPKs needs a product with a
    /// trade product with one of the HPKs; a rule with both needs a product that meets both.
    let appliesToProducts products (solRule: SolutionRule) =
        (solRule.GPKs |> Array.isEmpty && solRule.HPKs |> Array.isEmpty)
        || products |> Product.narrow "" solRule.GPKs solRule.HPKs |> Array.isEmpty |> not


    /// One warning per dose rule and solution rule that apply to each other and can meet the same patient, but
    /// whose adjust units differ, so the solution rule does not apply to the dose rule.
    let adjustUnitMismatches routeMapping (doseRules: DoseRule[]) (rules: SolutionRule[]) =
        rules
        |> Array.toList
        |> List.collect (fun solRule ->
            doseRules
            |> Array.toList
            |> List.filter (fun dr -> canShareDoseRule routeMapping dr solRule && adjustUnitsMatch dr solRule |> not)
            |> List.map (fun dr ->
                MessageContent.create
                    MessageKind.SolutionRuleAdjustUnitMismatch
                    ((solRule |> subject) @ (dr |> DoseRule.subject))
                    $"%s{solRule.AdjustUnit |> DoseRule.adjStr} differs from %s{dr.AdjustUnit |> DoseRule.adjStr}"
            )
        )
        |> List.distinct
        |> List.map Warning


    /// Returns the range of the number of doses in the preparation: the reciprocal of the dose
    /// fraction, so the maximum fraction gives the minimum count and the minimum fraction the maximum
    /// count. Without a maximum fraction the maximum fraction is 1, unless the minimum fraction is
    /// above 1. A fraction of 0 counts as absent. Without either fraction the range is empty.
    let doseCountRange (solRule: SolutionRule) =
        let valueReciprocal = ValueUnit.applyToValue (Array.map (fun v -> 1N / v))
        let limitReciprocal = Limit.apply valueReciprocal valueReciprocal
        let sl = solRule.SolutionLimit

        match sl.DoseFraction.Min |> nonZeroLimit, sl.DoseFraction.Max |> nonZeroLimit with
        | None, None -> MinMax.empty
        | min, max ->
            let max =
                match min, max with
                // a minimum fraction above 1 with a maximum of 1 would be an empty range
                | Some lim, None when lim |> Limit.getValue |> Option.exists (fun v -> v > 1N) -> None
                | _, None -> Some Limit.one
                | _, Some _ -> max

            { MinMax.empty with
                Min = max |> Option.map limitReciprocal
                Max = min |> Option.map limitReciprocal
            }


    /// Whether the dose count of the solution rule is at least 1, so that a dose is at most the whole
    /// preparation. An empty dose count counts as 1, because the order builder then sets it to 1.
    let hasDoseCountOfAtLeastOne solRule =
        match solRule |> doseCountRange with
        | {
              Min = None
              Max = None
          } -> true
        | count -> count.Min |> Option.bind Limit.getValue |> Option.exists (fun c -> c >= 1N)


    /// Returns the first dilution limit of the component, the one an order takes. Names are compared
    /// case-insensitively.
    let componentLimit name (solRule: SolutionRule) =
        solRule.DilutionLimits
        |> Array.tryFind (fun dl ->
            match dl.DilutionLimitTarget with
            | DilutionTarget.Component c -> c |> String.equalsCapInsens name
            | DilutionTarget.Substance _ -> false
        )


    /// Returns the first dilution limit of the substance, the one an order takes. Names are compared
    /// case-insensitively.
    let substanceLimit name (solRule: SolutionRule) =
        solRule.DilutionLimits
        |> Array.tryFind (fun dl ->
            match dl.DilutionLimitTarget with
            | DilutionTarget.Substance s -> s |> String.equalsCapInsens name
            | DilutionTarget.Component _ -> false
        )


    /// Whether the solution rule bounds the volume of the solution: it has a list of volumes or a maximum volume.
    let boundsVolume (solRule: SolutionRule) =
        solRule.SolutionLimit.Volumes |> Option.isSome
        || solRule.SolutionLimit.Volume.Max |> Option.isSome


    /// Whether the solution rule bounds the rate of a continuous dose with a maximum drip rate. For a dose of
    /// any other dose type there is no rate to bound, so the result is true.
    let boundsRateWhenContinuous doseType (solRule: SolutionRule) =
        match doseType with
        | Continuous _ -> solRule.SolutionLimit.DripRate.Max |> Option.isSome
        | Once _
        | Discontinuous _
        | Timed _
        | OnceTimed _
        | NoDoseType -> true


    /// Whether the solution rule determines the dose of the component through a substance, for a dose of the
    /// dose type. A substance of the component has a maximum concentration, and the solution rule bounds the drip
    /// rate of a continuous dose or the volume of any other dose. The dose of the substance is then at most the
    /// concentration times that rate or volume. A substance limit belongs to the component when one of its
    /// products has the component name as its generic and holds the substance, both without regard to case, as
    /// the order applies the limit only to a substance of that name.
    let limitsComponentDoseBySubstanceConcentration doseType name (solRule: SolutionRule) =
        let boundsRateOrVolume =
            match doseType with
            | Continuous _ -> solRule.SolutionLimit.DripRate.Max |> Option.isSome
            | Once _
            | Discontinuous _
            | Timed _
            | OnceTimed _
            | NoDoseType -> solRule |> boundsVolume

        boundsRateOrVolume
        && solRule.DilutionLimits
           |> Array.exists (fun dl ->
               match dl.DilutionLimitTarget with
               | DilutionTarget.Substance s ->
                   dl.Concentration.Max |> Option.isSome
                   && dl.Products
                      |> Array.exists (fun p ->
                          p.Generic |> String.equalsCapInsens name
                          && p.Substances |> Array.exists (_.Name >> String.equalsCapInsens s)
                      )
               | DilutionTarget.Component _ -> false
           )


    /// Whether the solution rule can determine the dose of the component for some patient, for a dose of the
    /// dose type. The first dilution limit of the component has a maximum quantity, a maximum quantity per adjust
    /// unit or a list of quantities, and for a continuous dose the solution rule also has a maximum drip rate. Or
    /// a substance of the component has a maximum concentration, as limitsComponentDoseBySubstanceConcentration
    /// describes.
    let canLimitComponentDose doseType name (solRule: SolutionRule) =
        solRule |> boundsRateWhenContinuous doseType
        && solRule
           |> componentLimit name
           |> Option.exists (fun dl ->
               dl.Quantity.Max |> Option.isSome
               || dl.QuantityAdjust.Max |> Option.isSome
               || dl.Quantities |> Option.isSome
           )
        || limitsComponentDoseBySubstanceConcentration doseType name solRule


    /// Whether a solution rule that applies to the dose rule and can meet its patient can determine the dose
    /// of every component of the dose rule, with a dose count of at least 1.
    let anyLimitsDoseRule routeMapping (solutionRules: SolutionRule[]) (dr: DoseRule) =
        let names = dr.ComponentLimits |> Array.map _.Name

        solutionRules
        |> Array.exists (fun solRule ->
            solRule |> canMeetDoseRule routeMapping dr
            && solRule |> hasDoseCountOfAtLeastOne
            && names
               |> Array.forall (fun name -> canLimitComponentDose dr.DoseType name solRule)
        )


    /// Whether no dose count in the range meets both the dose range and the range in the preparation:
    /// the dose minimum is above the preparation maximum divided by the minimum dose count, or the dose
    /// maximum is below the preparation minimum divided by the maximum dose count. An empty dose count
    /// range counts as a dose count of 1. Ranges in different unit groups are not compared.
    let noDoseCountMeets (count: MinMax) (dose: MinMax) (prep: MinMax) =
        let countMin, countMax =
            match count.Min, count.Max with
            | None, None -> Some 1N, Some 1N
            | min, max -> min |> Option.bind Limit.getValue, max |> Option.bind Limit.getValue

        let outOfReach f doseLimit prepLimit count =
            match doseLimit |> Option.map Limit.getValueUnit, prepLimit |> Option.map Limit.getValueUnit, count with
            | Some d, Some p, Some c when ValueUnit.eqsGroup d p ->
                f d (p |> ValueUnit.applyToValue (Array.map (fun v -> v / c)))
            | _ -> false

        outOfReach ValueUnit.gt dose.Min prep.Max countMin
        || outOfReach ValueUnit.st dose.Max prep.Min countMax


    /// Returns a warning per component and per substance that both rules limit, when the dose range and the range
    /// in the preparation meet for no dose count of the solution rule. Quantities and quantities per adjust are
    /// compared separately, with the first dilution limit of the component or the substance.
    let pairConflicts (solRule: SolutionRule) (dr: DoseRule) =
        let count = solRule |> doseCountRange
        let rangeText = MinMax.toString "min. " "min. " "max. " "max. "

        let componentPairs =
            dr.ComponentLimits
            |> Array.toList
            |> List.choose (fun cl ->
                match cl.Limit, solRule |> componentLimit cl.Name with
                | Some doseLimit, Some dilutionLimit -> Some(cl.Name, doseLimit, dilutionLimit)
                | _ -> None
            )

        let substancePairs =
            dr.ComponentLimits
            |> Array.toList
            |> List.collect (_.SubstanceLimits >> Array.toList)
            |> List.choose (fun doseLimit ->
                match doseLimit.DoseLimitTarget with
                | SubstanceLimitTarget name ->
                    solRule
                    |> substanceLimit name
                    |> Option.map (fun dilutionLimit -> name, doseLimit, dilutionLimit)
                | NoLimitTarget
                | OrderableLimitTarget
                | ComponentLimitTarget _ -> None
            )

        componentPairs @ substancePairs
        |> List.collect (fun (name, doseLimit, dilutionLimit) ->
            [
                name, "quantity", doseLimit.Quantity, dilutionLimit.Quantity
                name,
                $"quantity per %s{solRule.AdjustUnit |> DoseRule.adjStr}",
                doseLimit.QuantityAdjust,
                dilutionLimit.QuantityAdjust
            ]
        )
        |> List.filter (fun (_, _, dose, prep) -> noDoseCountMeets count dose prep)
        |> List.map (fun (name, kind, dose, prep) ->
            MessageContent.create
                MessageKind.DoseOutsidePreparation
                ((solRule |> subject) @ (dr |> DoseRule.subject) @ [ name ])
                $"the dose %s{kind} %s{dose |> rangeText} and the %s{kind} in the preparation %s{prep |> rangeText}"
        )


    /// One warning per dose rule, solution rule and component or substance, when the rules apply to each other
    /// and can meet the same patient, and the dose range and the range in the preparation of the component or the
    /// substance meet for no dose count of the solution rule.
    let conflictingLimits routeMapping (doseRules: DoseRule[]) (rules: SolutionRule[]) =
        rules
        |> Array.toList
        |> List.collect (fun solRule ->
            doseRules
            |> Array.toList
            |> List.filter (fun dr -> solRule |> canMeetDoseRule routeMapping dr)
            |> List.collect (pairConflicts solRule)
        )
        |> List.distinct
        |> List.map Warning


    /// One warning per dose rule without limits that a solution rule can meet, when no solution rule
    /// limits every component of it. Loading leaves such a dose rule out.
    let unlimitedDoseRules routeMapping (doseRules: DoseRule[]) (rules: SolutionRule[]) =
        doseRules
        |> Array.filter (fun dr ->
            dr |> DoseRule.hasNoLimits
            && rules |> Array.exists (canMeetDoseRule routeMapping dr)
            && dr |> anyLimitsDoseRule routeMapping rules |> not
        )
        |> Array.map (fun dr ->
            let names = dr.ComponentLimits |> Array.map _.Name |> String.concat ", "

            MessageContent.create MessageKind.NoComponentLimits (dr |> DoseRule.subject) names
        )
        |> Array.toList
        |> List.distinct
        |> List.map Warning


    /// One warning per pair of solution rules that apply to the same dose rule and can meet the same
    /// patient. Ranges that overlap two by two share a common value, so checking each pair of the two
    /// solution rules and the dose rule is enough. Each solution rule gives its own scenario, so the
    /// user must choose between them. The dose range of a solution rule is not part of the matching,
    /// so rules that differ only in dose range also compete. Each warning shows the dose range of both rules, and
    /// their rule ids when the two rules would otherwise read the same, or when another pair gives the same warning.
    let competingRules routeMapping (doseRules: DoseRule[]) (rules: SolutionRule[]) =
        let appliesToBoth a b dr =
            a |> canMeetDoseRule routeMapping dr && b |> canMeetDoseRule routeMapping dr

        let pairs (rules: SolutionRule[]) =
            rules
            |> Array.indexed
            |> Array.collect (fun (i, a) -> rules[i + 1 ..] |> Array.map (fun b -> a, b))

        // a dose rule has one generic, and the matching ignores the case of its name
        let overlapping =
            rules
            |> Array.groupBy (_.Generic >> String.toLower)
            |> Array.collect (snd >> pairs)
            |> Array.filter (fun (a, b) ->
                PatientCategory.canShare a.PatientCategory b.PatientCategory
                && doseRules |> Array.exists (appliesToBoth a b)
            )
            |> Array.toList

        let dose (solRule: SolutionRule) = solRule.Dose |> MinMax.toString "min " "min " "max " "max "

        let doseFields solRule = (solRule |> subject) @ [ dose solRule ]

        let withId solRule =
            (solRule |> doseFields) @ [ $"id %s{solRule.Id |> HashId.toString}" ]

        let join fields = fields |> List.filter String.notEmpty |> String.concat ", "

        // The first rule is the subject of the warning and the second rule is its detail.
        let content fields (a, b) =
            MessageContent.create MessageKind.OverlappingSolutionRules (a |> fields) (b |> fields |> join)

        let plain = overlapping |> List.map (content doseFields)
        let repeated = plain |> List.countBy id |> List.filter (fun (_, n) -> n > 1) |> List.map fst

        // The rule ids are added when the two rules read the same, or when another pair gives the same
        // warning, so that every warning points to its own two rules.
        List.zip overlapping plain
        |> List.map (fun ((a, b), msg) ->
            let readsTheSame = (a |> doseFields |> join) = (b |> doseFields |> join)

            if readsTheSame || repeated |> List.contains msg then
                content withId (a, b) |> Warning
            else
                msg |> Warning
        )


    /// The names of the diluents of the solution rule that are also components of the dose rule. An
    /// order with such a pair would hold that component twice, so the pair is refused.
    let componentDiluents (dr: DoseRule) (solRule: SolutionRule) =
        solRule.Diluents
        |> Array.map _.Generic
        |> Array.filter (fun dil -> dr.ComponentLimits |> Array.exists (_.Name >> String.equalsCapInsens dil))


    /// One warning per solution rule and dose rule that apply to each other and can meet the same patient,
    /// while a diluent of the solution rule is also a component of the dose rule: the solution rule is not
    /// applied to that dose rule.
    let diluentsThatAreComponents routeMapping (doseRules: DoseRule[]) (rules: SolutionRule[]) =
        [
            for solRule in rules do
                for dr in doseRules do
                    if solRule |> canMeetDoseRule routeMapping dr then
                        match componentDiluents dr solRule with
                        | [||] -> ()
                        | dils ->
                            let names = dils |> String.concat ", "

                            let fields = (solRule |> subject) @ [ dr.Generic |> Generic.toString ]

                            MessageContent.create MessageKind.DiluentIsComponent fields names
        ]
        |> List.distinct
        |> List.map Warning


    /// One warning per name in a Diluents cell whose parenteral Formulary product is not marked
    /// IsDiluent, listing the generics whose solution rules name it. A name without a parenteral
    /// product is reported by missingDiluents.
    let unmarkedDiluents (formulary: FormularyProduct[]) (data: SolutionRuleData[]) =
        let unmarked name =
            formulary
            |> Array.exists (fun fp ->
                fp.ProductType = ParenteralProduct
                && fp.Generic |> String.equalsCapInsens name
                && not fp.CanBeUsedAsDiluent
            )

        data
        |> Array.collect (fun r -> r.Diluents |> List.toArray |> Array.map (fun dil -> dil, r.Generic))
        |> Array.filter (fst >> unmarked)
        // the names match the Formulary in any case, so the spellings of one name give one warning
        |> Array.groupBy (fst >> String.toLower)
        |> Array.map (fun (_, xs) ->
            let dil = xs |> Array.head |> fst
            let generics = xs |> Array.map snd |> Array.distinct |> String.concat ", "
            MessageContent.create MessageKind.DiluentNotMarked [ dil ] $"named by %s{generics}"
            |> Warning
        )
        |> Array.toList


    /// Returns one warning for each solution rule with HPKs that are not trade products of its GPKs in the
    /// G-Standaard products. A rule without GPKs or without HPKs gives no warning. The G-Standaard products are
    /// used, not the loaded products, because a GPK that no dose rule selects is not loaded.
    let hpksOutsideGpks (genPresProducts: GenPresProduct[]) (data: SolutionRuleData[]) =
        data
        |> Array.distinctBy (fun r -> r.Generic, r.Route, r.GPKs, r.HPKs)
        |> Array.choose (fun r ->
            let known =
                genPresProducts
                |> Array.collect _.GenericProducts
                |> Array.filter (fun gp -> r.GPKs |> Array.contains (string gp.Id))
                |> Array.collect (_.PrescriptionProducts >> Array.collect _.TradeProducts)
                |> Array.map (_.Id >> string)

            match r.GPKs, r.HPKs |> Array.filter (fun hpk -> known |> Array.contains hpk |> not) with
            | [||], _
            | _, [||] -> None
            | gpks, hpks ->
                let gpks = gpks |> String.concat ", "
                let hpks = hpks |> String.concat ", "

                MessageContent.create
                    MessageKind.TradeProductNotOfGpk
                    [ r.Generic; r.Route ]
                    $"HPKs %s{hpks}, GPKs %s{gpks}"
                |> Warning
                |> Some
        )
        |> Array.toList


    /// Returns one warning for each generic whose solution rule rows name, in CombY or NonCombY, a generic
    /// that the Formulary does not have. The names are compared without regard to case.
    let unknownLineGenerics (formulary: FormularyProduct[]) (data: SolutionRuleData[]) =
        let known =
            formulary
            |> Array.map (_.Generic >> String.trim >> String.toLower)
            |> Set.ofArray

        data
        |> Array.collect (fun r ->
            r.CombY @ r.NonCombY
            |> List.filter (String.toLower >> known.Contains >> not)
            |> List.map (fun name -> r.Generic, name)
            |> List.toArray
        )
        |> Array.groupBy fst
        |> Array.map (fun (generic, xs) ->
            let names = xs |> Array.map snd |> Array.distinct |> String.concat ", "
            MessageContent.create MessageKind.UnknownCompatibility [ generic ] names
            |> Warning
        )
        |> Array.toList


    /// Returns the substances whose concentration limit allows no strength of the products. A strength
    /// in a unit group that the limit cannot be compared with is skipped, and a substance without a
    /// comparable strength is not returned. The limit is inclusive, so a minimum equal to the maximum
    /// allows that one strength.
    let substancesWithoutAllowedStrength (products: ProductComponent[]) (solRule: SolutionRule) =
        solRule.DilutionLimits
        |> Array.choose (fun dilutionLimit ->
            match dilutionLimit.DilutionLimitTarget with
            | DilutionTarget.Substance s when dilutionLimit.Concentration |> MinMax.isEmpty |> not ->
                let conc = dilutionLimit.Concentration

                let comparable vu =
                    [ conc.Min; conc.Max ]
                    |> List.choose id
                    |> List.forall (Limit.getValueUnit >> ValueUnit.eqsGroup vu)

                let strengths =
                    products
                    |> Array.collect _.Substances
                    |> Array.filter (fun sub -> sub.Name |> String.equalsCapInsens s)
                    |> Array.choose _.Concentration
                    |> Array.filter comparable

                if
                    strengths |> Array.isEmpty |> not
                    && strengths |> Array.forall (Some >> MinMax.inRange conc >> not)
                then
                    Some s
                else
                    None
            | _ -> None
        )


    /// Returns a warning for each solution rule without diluents whose concentration limit allows no strength of
    /// the products it gives undiluted. A solution rule is checked against each dose rule with one component that
    /// it applies to and can share a patient with; a dose rule with more components is left out, because a second
    /// component can dilute the first. The products are reconstituted first, for the location and the department
    /// of the solution rule, or else of the dose rule. When neither rule names a location, the products are
    /// reconstituted for each location that their reconstitution rules name, and for no location; the same holds
    /// for the department. A reconstitution is used only when one patient can be in its age and weight ranges and
    /// in the patient categories of both rules.
    let undilutedRulesWithoutAllowedStrength routeMapping (doseRules: DoseRule[]) (rules: SolutionRule[]) =
        let substances (solRule: SolutionRule) =
            doseRules
            |> Array.filter (fun dr ->
                dr.ComponentLimits |> Array.length = 1
                && solRule |> canShareDoseRule routeMapping dr
            )
            |> Array.collect (fun dr ->
                // the value of the solution rule, else of the dose rule; when neither names one, each value that
                // the reconstitution rules name, and none
                let settings ofCategory ofReconstitution =
                    match solRule.PatientCategory |> ofCategory, dr.PatientCategory |> ofCategory with
                    | Some v, _
                    | None, Some v -> [| Some v |]
                    | None, None ->
                        dr.ComponentLimits
                        |> Array.collect _.Products
                        |> Array.collect _.Reconstitution
                        |> Array.map (_.Rule >> ofReconstitution)
                        |> Array.append [| None |]
                        |> Array.distinct

                Array.allPairs (settings _.Location _.Location) (settings _.Department _.Department)
                |> Array.collect (fun (loc, dep) ->
                    let fits r =
                        let cat = r |> Product.Reconstitution.patientCategory

                        cat |> PatientCategory.canShare solRule.PatientCategory
                        && cat |> PatientCategory.canShare dr.PatientCategory

                    let dr, _ = dr |> DoseRule.reconstitute routeMapping loc dep fits

                    solRule
                    |> substancesWithoutAllowedStrength (dr.ComponentLimits |> Array.collect _.Products)
                )
            )
            |> Array.distinct

        rules
        |> Array.filter (fun solRule -> solRule.Diluents |> Array.isEmpty)
        |> Array.choose (fun solRule ->
            match solRule |> substances with
            | [||] -> None
            | subs ->
                // A single substance with the name of the generic adds nothing to the warning.
                let names =
                    match subs with
                    | [| sub |] when sub |> String.equalsCapInsens solRule.Generic -> ""
                    | _ -> subs |> String.concat ", "

                MessageContent.create MessageKind.UndilutedNoStrength (solRule |> subject) names
                |> Warning
                |> Some
        )
        |> Array.distinct
        |> Array.toList


    /// Returns the solution rules that match the filter. The generic is checked only when given, the
    /// department only when given, and the other patient data only when set, so a lookup without patient
    /// data returns the rules of every patient. With patient data, a rule with a location matches only a
    /// patient at that location. When the filter names a diluent, each rule keeps only that diluent.
    let filter mapping (filter: SolutionFilter) (solutionRules: SolutionRule[]) =
        let eqs a (b: string) =
            a |> Option.map (String.equalsCapInsens b) |> Option.defaultValue true

        [|
            fun (solRule: SolutionRule) -> solRule.Generic |> eqs filter.Generic
            // a rule that names a department is for the patients of that department only
            if filter.PatientData |> PatientData.department |> Option.isSome then
                fun (solRule: SolutionRule) ->
                    filter.PatientData
                    |> PatientData.department
                    |> PatientCategory.departmentMatches solRule.PatientCategory.Department
            // don't filter on the rest of the patient if it is not set; a department alone does not set it
            if filter.PatientData |> PatientData.hasDataBesidesDepartment then
                fun (solRule: SolutionRule) ->
                    PatientCategory.locationMatches solRule.PatientCategory.Location filter.PatientData.Location
                    && solRule.PatientCategory
                       |> PatientData.matchesCategoryWithoutLocationAndGender filter.PatientData
            fun (solRule: SolutionRule) -> solRule.Form |> Option.map (eqs filter.Form) |> Option.defaultValue true
            fun (solRule: SolutionRule) ->
                solRule.Indication
                |> Option.map (eqs filter.Indication)
                |> Option.defaultValue true
            fun (solRule: SolutionRule) ->
                filter.Route |> Option.isNone
                || solRule.Route |> Mapping.eqsRoute mapping filter.Route
            fun (solRule: SolutionRule) ->
                solRule.DoseType = NoDoseType
                || filter.DoseType
                   |> Option.map (
                       if solRule.DoseType |> DoseType.getText |> String.isNullOrWhiteSpace then
                           DoseType.eqsType solRule.DoseType
                       else
                           DoseType.eqs solRule.DoseType
                   )
                   |> Option.defaultValue true
        |]
        |> Array.fold (fun (acc: SolutionRule[]) pred -> acc |> Array.filter pred) solutionRules
        |> Array.map (fun solRule ->
            { solRule with
                Diluents =
                    solRule.Diluents
                    |> Array.filter (fun dil ->
                        filter.Diluent |> Option.map ((=) dil.Generic) |> Option.defaultValue true
                    )
            }
        )


    /// Returns the predilution rules for the route of one of the solution rules. A lookup without patient data
    /// keeps every department; other patient data keep the rules for the department of the patient, and
    /// patient data with more than a department also keep only the rules for the location, the age and the
    /// weight of the patient.
    let filterPredilutions mapping pat (rules: SolutionRule[]) (preds: ProductPredilution[]) =
        preds
        |> Array.filter (fun p ->
            let r = p.Rule

            rules
            |> Array.exists (fun sr -> r.Route |> Mapping.eqsRoute mapping (Some sr.Route))
            && (pat = PatientData.unknown
                || pat |> PatientData.department |> PatientCategory.departmentMatches r.Department
                   && (pat |> PatientData.hasDataBesidesDepartment |> not
                       || PatientCategory.locationMatches r.Location pat.Location
                          && r |> Product.Predilution.matchesPatient pat))
        )


    /// Returns the sorted distinct values of a field of the solution rules.
    let private getMember getter (rules: SolutionRule[]) = rules |> Array.map getter |> Array.distinct |> Array.sort


    /// Returns the sorted distinct generics of the solution rules.
    let generics = getMember _.Generic

    let forms = getMember _.Form >> Array.choose id


    let routes = getMember _.Route


    /// Formats solution rules, reconstitutions and predilutions as a Dutch preparation instruction in Markdown per
    /// generic.
    module Print =


        module Limit = Limit


        /// Formats a MinMax as Dutch text, such as 1 - 20 mg/mL, min. 50 mL or max. 100 mg.
        let minMaxToString = Utils.MinMax.toString "min. " "min. " "max. " "max. "


        /// Joins names as a Dutch enumeration: a, b of c.
        let orList names =
            match names |> List.filter String.notEmpty |> List.rev with
            | [] -> ""
            | [ n ] -> n
            | last :: rest -> $"""%s{rest |> List.rev |> String.concat ", "} of %s{last}"""


        /// Returns the name of a department as the hospital uses it: ICC for AICU.
        let departmentToString dep =
            match dep with
            | Some "AICU" -> "ICC"
            | Some dep -> dep
            | None -> ""


        /// Returns the access of a patient category as a Dutch word; empty for any access.
        let accessToString access =
            match access with
            | CVL -> "centraal"
            | PVL -> "perifeer"
            | EnteralTube -> "sonde"
            | AnyAccess -> ""


        /// Returns the condition a solution rule applies to as one line: the department, the route when the
        /// rules have more than one route, the indication, the dose type, the patient, the dose range and the
        /// access, separated by a middle dot. An empty line means the rule applies to every patient.
        let condition showRoute (r: SolutionRule) =
            let pat = r.PatientCategory

            [
                pat.Department |> departmentToString
                if showRoute then
                    r.Route |> String.toLower
                r.Indication |> Option.defaultValue ""
                r.DoseType |> DoseType.toDescription
                { pat with Department = None } |> PatientCategory.toString
                r.Dose
                |> minMaxToString
                |> fun s ->
                    if s |> String.isNullOrWhiteSpace then
                        ""
                    else
                        $"dosis %s{s}"
                pat.Access |> accessToString
            ]
            |> List.map String.trim
            |> List.filter String.notEmpty
            |> String.concat " · "


        /// Returns the diluents of a solution rule as a Dutch enumeration.
        let diluents (r: SolutionRule) = r.Diluents |> Array.map _.Generic |> Array.toList |> orList


        /// Returns an amount as text: the range, else the possible values, else an empty text; with the amount
        /// per adjust unit beside it when there is one.
        let amount range values perAdjust =
            let a =
                match range |> minMaxToString with
                | s when s |> String.notEmpty -> s
                | _ -> values |> Option.map (Utils.ValueUnit.toString -1) |> Option.defaultValue ""

            match a, perAdjust |> minMaxToString with
            | a, "" -> a
            | "", pa -> pa
            | a, pa -> $"%s{a} (%s{pa})"


        /// Returns the dilution step of a rule: what is diluted to what volume with which diluents. The quantity
        /// is put in the step when it is not empty.
        let dilutionStep stepQuantity (r: SolutionRule) =
            let q =
                if stepQuantity |> String.notEmpty then
                    $"%s{stepQuantity} "
                else
                    ""

            let sl = r.SolutionLimit

            match amount sl.Volume sl.Volumes sl.VolumeAdjust, r |> diluents with
            | "", "" -> $"%s{q}onverdund toedienen"
            | "", d -> $"verdun %s{q}met %s{d}"
            | v, "" -> $"%s{q}in een volume van %s{v}"
            | v, d -> $"verdun %s{q}tot %s{v} met %s{d}"


        /// Returns the dose fraction of a rule as text, such as 100% or 50 - 100%; empty without a dose fraction.
        let doseFraction (r: SolutionRule) =
            let toPerc l =
                l
                |> Limit.getValueUnit
                |> ValueUnit.getValue
                |> Array.item 0
                |> (*) 100N
                |> BigRational.toDouble
                |> fun x -> $"%g{x}"

            match r.SolutionLimit.DoseFraction.Min, r.SolutionLimit.DoseFraction.Max with
            | None, None -> ""
            | Some l, None -> $"min. %s{l |> toPerc}%%"
            | None, Some l -> $"max. %s{l |> toPerc}%%"
            | Some min, Some max when min = max -> $"%s{min |> toPerc}%%"
            | Some min, Some max -> $"%s{min |> toPerc} - %s{max |> toPerc}%%"


        /// Returns the lines of the instruction of a rule, each a labelled list item: the preparation text, the
        /// dilution, the concentration, the administration and then the extra labelled values. A line without
        /// data is left out. With showTarget, or with more than one dilution limit, the quantity and the
        /// concentration are given per dilution target, by name.
        let instruction showTarget extra (r: SolutionRule) =
            let item label text =
                if text |> String.isNullOrWhiteSpace then
                    None
                else
                    $"- **%s{label}:** %s{text}" |> Some

            let quantity (l: DilutionLimit) = amount l.Quantity l.Quantities l.QuantityAdjust

            let limits = r.DilutionLimits |> Array.distinct

            let single =
                match limits with
                | [| l |] when not showTarget -> Some l
                | _ -> None

            let perTarget =
                if single.IsSome then
                    []
                else
                    limits
                    |> Array.toList
                    |> List.choose (fun l ->
                        let target = l.DilutionLimitTarget |> DilutionTarget.toString

                        [
                            l |> quantity
                            l.Concentration
                            |> minMaxToString
                            |> fun s -> if s |> String.notEmpty then $"concentratie %s{s}" else ""
                        ]
                        |> List.filter String.notEmpty
                        |> function
                            | [] -> None
                            | xs -> $"""    - %s{target}: %s{xs |> String.concat ", "}""" |> Some
                    )
                    |> List.distinct

            let administration =
                [
                    r
                    |> doseFraction
                    |> fun s ->
                        if s |> String.notEmpty then
                            $"geef %s{s} van de bereiding"
                        else
                            ""
                    r.SolutionLimit.DripRate
                    |> minMaxToString
                    |> fun s -> if s |> String.notEmpty then $"inloopsnelheid %s{s}" else ""
                    r.AdminText
                ]
                |> List.filter String.notEmpty
                |> String.concat "; "

            [
                item "Bereiden" r.PrepText
                item "Verdunnen" (r |> dilutionStep (single |> Option.map quantity |> Option.defaultValue ""))
                if perTarget |> List.isEmpty |> not then
                    Some("- **Hoeveelheid en concentratie:**\n" + (perTarget |> String.concat "\n"))
                item
                    "Concentratie"
                    (single
                     |> Option.map (_.Concentration >> minMaxToString)
                     |> Option.defaultValue "")
                item "Toedienen" administration
                yield! extra |> List.map (fun (label, value) -> item label value)
            ]
            |> List.choose id


        /// Returns a section with a heading and lines; empty when there are no lines.
        let section heading lines =
            match lines with
            | [] -> ""
            | _ -> $"## %s{heading}\n\n" + (lines |> String.concat "\n") + "\n"


        /// Formats a shelf life in minutes as Dutch text: whole hours as hours, otherwise minutes.
        let shelfLifeToString vu =
            match vu |> ValueUnit.getValue |> Array.tryHead with
            | None -> ""
            | Some m ->
                let h = m / 60N

                if m > 0N && h.Denominator = 1I then
                    $"%s{h |> BigRational.toString} uur"
                else
                    $"%s{m |> BigRational.toString} minuten"


        /// Formats a pH as Dutch text with a decimal comma.
        let phToString (ph: decimal<pH>) = ph |> decimal |> string |> String.replace "." ","


        /// Returns the pH range of a rule as text, such as 4,5 - 7; empty without a pH.
        let phRange (r: SolutionRule) =
            match r.MinPh, r.MaxPh with
            | Some min, Some max when min = max -> min |> phToString
            | Some min, Some max -> $"%s{min |> phToString} - %s{max |> phToString}"
            | Some min, None -> $"vanaf %s{min |> phToString}"
            | None, Some max -> $"tot %s{max |> phToString}"
            | None, None -> ""


        /// Returns the products of the rules, each once, with the products of the lowest concentration first.
        let products (rules: SolutionRule[]) =
            rules
            |> Array.collect _.DilutionLimits
            |> Array.collect _.Products
            |> Array.distinctBy _.Label
            |> Array.sortBy (fun p ->
                p.Substances
                |> Array.sumBy (fun s ->
                    s.Concentration
                    |> Option.map ValueUnit.getValue
                    |> Option.bind Array.tryHead
                    |> Option.defaultValue 0N
                )
            )


        /// Returns the departments of rules as one text. The text is empty when one of the rules names no
        /// department, because that rule applies to every department.
        let departmentsText (deps: string option[]) =
            if deps |> Array.exists Option.isNone then
                ""
            else
                deps |> Array.map departmentToString |> Array.distinct |> String.concat ", "


        /// Returns the route, the location, the indication, the departments, the age range in days and the
        /// weight range in grams that a rule applies to, joined by " · ". An empty value is left out.
        let appliesText route location indication deps (minAge, maxAge) (minWeight, maxWeight) =
            [
                route
                location |> Option.defaultValue ""
                indication |> Option.defaultValue ""
                deps
                (minAge, maxAge)
                |> fromTupleInclIncl (Some Units.Time.day)
                |> PatientCategory.printAgeMinMax
                (minWeight, maxWeight)
                |> fromTupleInclIncl (Some Units.Weight.gram)
                |> PatientCategory.printWeightMinMax
            ]
            |> List.filter String.notEmpty
            |> String.concat " · "


        /// Returns the reconstitution lines of a product: per solvent and volume the routes, locations,
        /// departments and patients it applies to, the expansion volume and the notes. Reconstitution rules that differ only in
        /// the department give one line. A product that requires reconstitution without a reconstitution rule
        /// says so; a product that needs none gives no line.
        let reconstitutionLines (p: ProductComponent) =
            match p.Reconstitution with
            | [||] when p.RequiresReconstitution -> [ $"- **%s{p.Label}:** geen oplosvoorschrift bekend" ]
            | [||] -> []
            | recs ->
                recs
                |> Array.map _.Rule
                |> Array.groupBy (fun r ->
                    r.Route,
                    r.Location,
                    r.MinAge,
                    r.MaxAge,
                    r.MinWeight,
                    r.MaxWeight,
                    r.SolventVolume,
                    r.ExpansionVolume,
                    r.Solvent,
                    r.Notes
                )
                |> Array.toList
                |> List.map
                    (fun
                        ((route, location, minAge, maxAge, minWeight, maxWeight, vol, expansion, solvent, notes), rules) ->
                        let deps = rules |> Array.map _.Department |> departmentsText
                        let applies = appliesText route location None deps (minAge, maxAge) (minWeight, maxWeight)

                        let expansion =
                            expansion
                            |> Option.map (fun v -> $"\n    - volumetoename: %s{v |> Utils.ValueUnit.toString -1}")
                            |> Option.defaultValue ""

                        let notes = notes |> Option.map (fun n -> $"\n    - %s{n}") |> Option.defaultValue ""
                        let vol = vol |> Utils.ValueUnit.toString -1

                        $"- **%s{p.Label}:** los op in %s{vol} %s{solvent} (%s{applies})%s{expansion}%s{notes}"
                    )


        /// Returns the predilution lines of a product: per predilution rule of the product the product volume,
        /// the diluent volume and the diluent, and the route, location, indication, departments and patients it
        /// applies to. Predilution rules that differ only in the department give one line. A product without a
        /// predilution rule gives no line.
        let predilutionLines (preds: ProductPredilution[]) (p: ProductComponent) =
            preds
            |> Array.map _.Rule
            |> Array.filter (fun r -> r.GPK = p.GPK)
            |> Array.groupBy (fun r ->
                r.Route,
                r.Indication,
                r.Location,
                r.MinAge,
                r.MaxAge,
                r.MinWeight,
                r.MaxWeight,
                r.MedVolume,
                r.DiluentVolume,
                r.Diluent
            )
            |> Array.toList
            |> List.map
                (fun
                    ((route, indication, location, minAge, maxAge, minWeight, maxWeight, medVol, dilVol, diluent), rules) ->
                    let deps = rules |> Array.map _.Department |> departmentsText
                    let applies = appliesText route location indication deps (minAge, maxAge) (minWeight, maxWeight)
                    let medVol = medVol |> Utils.ValueUnit.toString -1
                    let dilVol = dilVol |> Utils.ValueUnit.toString -1

                    $"- **%s{p.Label}:** verdun %s{medVol} met %s{dilVol} %s{diluent} (%s{applies})"
                )


        /// Returns the Markdown text of the solution rules of one generic, as a preparation instruction, with
        /// the predilution rules of its products. The text is the title; an empty text gives the generic.
        let genericToMarkdown text preds generic (rules: SolutionRule[]) =
            let title = if text |> String.isNullOrWhiteSpace then generic else text
            let routes = rules |> Array.map _.Route |> Array.distinct
            let cond = condition (routes.Length > 1)

            // The dilution targets are named when there are more of them, or when the only target is not the
            // medication itself, such as one substance of a combination or a diluent.
            let showTarget =
                rules
                |> Array.collect _.DilutionLimits
                |> Array.map (_.DilutionLimitTarget >> DilutionTarget.toString)
                |> Array.distinct
                |> function
                    | [||] -> false
                    | [| target |] -> target |> String.equalsCapInsens generic |> not
                    | _ -> true

            let header =
                [
                    $"""**Toedieningsweg:** %s{routes |> Array.map String.toLower |> String.concat ", "}"""
                    rules
                    |> Array.map (_.PatientCategory.Department >> departmentToString)
                    |> Array.filter String.notEmpty
                    |> Array.distinct
                    |> function
                        | [||] -> ""
                        | deps -> $"""**Afdelingen:** %s{deps |> String.concat ", "}"""
                ]
                |> List.filter String.notEmpty
                |> String.concat "  \n"

            let prods = rules |> products

            let shelfLife (r: SolutionRule) =
                r.ShelfLife |> Option.map shelfLifeToString |> Option.defaultValue ""

            // A value that every rule gives the same is a section of its own. Any other value is a line of
            // the instruction of each rule that gives it, because the rules without it have no data, not
            // another value.
            let uniformValue value =
                match rules |> Array.map value |> Array.distinct with
                | [| v |] when v |> String.notEmpty -> Some v
                | _ -> None

            let uniformSection heading value =
                value
                |> uniformValue
                |> Option.map (fun v -> [ $"- %s{v}" ])
                |> Option.defaultValue []
                |> section heading

            let sameLine (r: SolutionRule) = r.SameLine |> String.concat ", "
            let notSameLine (r: SolutionRule) = r.NotSameLine |> String.concat ", "

            let perRule =
                [
                    "Houdbaar na bereiding", shelfLife
                    "pH", phRange
                    "Wel via dezelfde lijn", sameLine
                    "Niet via dezelfde lijn", notSameLine
                    "Let op", _.Notes
                ]
                |> List.filter (snd >> uniformValue >> Option.isNone)

            // Rules with the same condition are alternatives, for example for another quantity, and share one
            // heading. List.sortBy is stable, so the rules keep their order within a department.
            let instructions =
                rules
                |> Array.toList
                |> List.sortBy (_.PatientCategory.Department >> departmentToString)
                |> List.map (fun r ->
                    let c =
                        match r |> cond with
                        | "" -> "Alle patiënten"
                        | c -> c

                    c,
                    r
                    |> instruction showTarget (perRule |> List.map (fun (label, value) -> label, r |> value))
                )
                |> List.filter (snd >> List.isEmpty >> not)
                |> List.distinct
                |> List.groupBy fst
                |> List.map (fun (c, blocks) ->
                    let blocks = blocks |> List.map (snd >> String.concat "\n") |> String.concat "\n\n**of**\n\n"

                    $"### %s{c}\n\n%s{blocks}\n"
                )

            [
                $"# %s{title}\n\n%s{header}\n"
                prods
                |> Array.toList
                |> List.map (fun p -> $"- %s{p.Label}")
                |> section "Handelsproducten"
                prods
                |> Array.toList
                |> List.collect reconstitutionLines
                |> List.distinct
                |> section "Oplossen"
                prods
                |> Array.toList
                |> List.collect (predilutionLines preds)
                |> List.distinct
                |> section "Voorverdunnen"
                if instructions |> List.isEmpty |> not then
                    "## Bereiden en toedienen\n\n" + (instructions |> String.concat "\n")
                uniformSection "Houdbaarheid na bereiding" shelfLife
                uniformSection "pH" phRange
                [ "Wel", sameLine; "Niet", notSameLine ]
                |> List.choose (fun (label, value) ->
                    value |> uniformValue |> Option.map (fun v -> $"- **%s{label}:** %s{v}")
                )
                |> section "Via dezelfde lijn"
                uniformSection "Bijzonderheden" _.Notes
            ]
            |> List.filter String.notEmpty
            |> String.concat "\n"


        /// Returns the Markdown text of the solution rules as a preparation instruction per generic, with the
        /// predilution rules of their products. The text is the title; an empty text gives the generic.
        let toMarkdown text preds (rules: SolutionRule[]) =
            rules
            |> Array.groupBy _.Generic
            |> Array.map (fun (generic, rs) -> rs |> genericToMarkdown text preds generic)
            |> String.concat "\n---\n\n"
