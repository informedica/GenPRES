namespace Informedica.GenForm.Lib


/// Reads the Units, Routes, FormRoute, ValidForms, Totals, RuleSets and LinkRules sheets into rows and maps unit names
/// and route names.
module Mapping =

    open System

    open Informedica.Utils.Lib
    open Informedica.Utils.Lib.BCL
    open Informedica.GenUnits.Lib

    open Utils


    /// Holds the names of the sheets read by the mapping functions.
    module Constants =

        [<Literal>]
        let unitsSheet = "Units"

        [<Literal>]
        let routesSheet = "Routes"

        [<Literal>]
        let validFormsSheet = "ValidForms"

        [<Literal>]
        let formRouteSheet = "FormRoute"

        [<Literal>]
        let totalsSheet = "Totals"

        [<Literal>]
        let ruleSetsSheet = "RuleSets"

        [<Literal>]
        let linkRulesSheet = "LinkRules"


    let parseSheet apply (data: string[][]) =
        try
            match data |> Array.tryHead with
            | None ->
                [
                    (MessageContent.create MessageKind.DataNotRead [] "empty or not found", None)
                    |> ErrorMsg
                ]
                |> Error
            | Some h ->
                let getStringColumn = Csv.getStringColumn h
                let getFloatOptColumn = Csv.getFloatOptionColumn h

                data
                |> Array.tail
                |> Array.map (fun r ->
                    let getString = getStringColumn r
                    let getFloat = getFloatOptColumn r

                    apply getString getFloat
                )
                |> Ok
        with exn ->
            Result.createError "getData" exn


    let getData source sheet apply = Workbook.getDataFromSheet source sheet |> parseSheet apply


    /// Map one row of the "Routes" sheet. A separate function so the column-contract test runs without IO.
    let routeMappingRow (get: string -> string) (_: string -> float option) =
        {
            Long = get "ZIndex"
            Short = get "ShortDutch"
        }


    let getRouteMapping source =
        routeMappingRow
        |> getData source Constants.routesSheet
        |> Result.mapErrorSource "getRouteMapping"


    /// Map one row of the "Units" sheet.
    let unitMappingRow (get: string -> string) (_: string -> float option) =
        {
            Long = get "ZIndexUnitLong"
            Short = get "Unit"
            MV = get "MetaVisionUnit"
            Group = get "Group"
        }


    let getUnitMapping source =
        unitMappingRow
        |> getData source Constants.unitsSheet
        |> Result.mapErrorSource "getUnitMapping"


    /// Holds the reading of the Item column of a Totals rule.
    module TotalItem =

        /// Returns the item of the text in the Item column, in any case, with the name of the rule for a
        /// micronutrient or an excipient. Returns None for an empty or unknown text.
        let tryParse name text =
            match text |> String.trim |> String.toLower with
            | "volume" -> Some TotalItem.Volume
            | "energy" -> Some TotalItem.Energy
            | "carbohydrate" -> Some TotalItem.Carbohydrate
            | "protein" -> Some TotalItem.Protein
            | "fat" -> Some TotalItem.Fat
            | "micronutrient" -> Some(TotalItem.Micronutrient name)
            | "excipient" -> Some(TotalItem.Excipient name)
            | _ -> None


    /// A problem with a row of the Totals sheet.
    [<RequireQualifiedAccess>]
    type TotalsRowIssue =
        /// The row with this name has an empty or unknown Item and is left out
        | UnknownItem of name: string * item: string
        /// The row with this name is kept, but its x in IsNutr, IsMicr and IsExc does not mark the kind of its Item
        | KindNotItem of name: string * item: string * columns: string list


    /// A row of the Totals sheet: the rule, or None when the row is left out, and the problems of the row.
    type TotalsRow =
        {
            Data: TotalsData option
            Issues: TotalsRowIssue list
        }


    /// The columns of the Totals sheet that mark the kind of a total, each with the kind it marks.
    let kindColumns =
        [
            "IsNutr", TotalKind.Macronutrient
            "IsMicr", TotalKind.Micronutrient
            "IsExc", TotalKind.Excipient
        ]


    /// Returns the kind columns with an x, in any case, each with the kind it marks.
    let markedKinds get =
        kindColumns |> List.filter (fst >> get >> String.equalsCapInsens "x")


    /// Returns the KindNotItem issue for a row whose marked kind columns do not mark only the kind of the item, or
    /// None when they do.
    let kindIssue marked name itemText item =
        match marked with
        | [ (_, kind) ] when kind = (item |> TotalItem.kind) -> None
        | _ -> TotalsRowIssue.KindNotItem(name, itemText, marked |> List.map fst) |> Some


    /// Map one row of the "Totals" sheet. A row with an empty or unknown Item is left out; a row whose x in IsNutr,
    /// IsMicr and IsExc does not mark the kind of its Item is kept with an issue.
    let totalsRow (get: string -> string) (_: string -> float option) =
        let toBrOpt = BigRational.toBrs >> Array.tryHead
        let name = get "Name"
        let itemText = get "Item"

        // every column, the kind columns IsNutr, IsMicr and IsExc included, is read before the item, so a sheet
        // without a column fails to parse whatever the item of a row; the item Volume stands in until the item of
        // the row is known
        let row =
            {
                TotalsData.Name = name
                TotalsData.Item = TotalItem.Volume
                TotalsData.Label =
                    match get "Label" |> String.trim with
                    | "" -> name
                    | label -> label
                TotalsData.MinAge = get "MinAge" |> toBrOpt
                TotalsData.MaxAge = get "MaxAge" |> toBrOpt
                TotalsData.MinWeight = get "MinWeight" |> toBrOpt
                TotalsData.MaxWeight = get "MaxWeight" |> toBrOpt
                TotalsData.MinGestAge = get "MinGestAge" |> toBrOpt
                TotalsData.MaxGestAge = get "MaxGestAge" |> toBrOpt
                TotalsData.Unit = get "Unit" |> UnitsParse.fromString
                TotalsData.Adj = get "Adj" |> UnitsParse.fromString
                TotalsData.TimeUnit = get "TimeUnit" |> UnitsParse.fromString
                TotalsData.MinPerTime = get "MinPerTime" |> toBrOpt
                TotalsData.MaxPerTime = get "MaxPerTime" |> toBrOpt
                TotalsData.MinPerTimeAdj = get "MinPerTimeAdj" |> toBrOpt
                TotalsData.MaxPerTimeAdj = get "MaxPerTimeAdj" |> toBrOpt
            }

        let marked = markedKinds get

        match itemText |> TotalItem.tryParse name with
        | None ->
            {
                Data = None
                Issues = [ TotalsRowIssue.UnknownItem(name, itemText) ]
            }
        | Some item ->
            {
                Data = Some { row with TotalsData.Item = item }
                Issues = kindIssue marked name itemText item |> Option.toList
            }


    /// Returns the warning for a problem with a row of the Totals sheet, with the number of the row in the sheet.
    let totalsRowWarning row issue =
        match issue with
        | TotalsRowIssue.UnknownItem(name, item) -> name, MessageKind.TotalsRowLeftOut, $"unknown Item '%s{item}'"
        | TotalsRowIssue.KindNotItem(name, item, columns) ->
            let marked = columns |> String.concat ", "
            name, MessageKind.TotalsRowKindNotItem, $"Item %s{item} with an x in '%s{marked}'"
        |> fun (name, kind, detail) -> MessageContent.create kind [ $"row %i{row}"; name ] detail


    /// Returns the rules of the Totals sheet that are not left out, with a warning for each problem with a row.
    /// The first parsed row is row 2 of the sheet, below the header.
    let validTotals rows =
        let warnings =
            rows
            |> Array.indexed
            |> Array.collect (fun (i, row) ->
                row.Issues |> List.map (totalsRowWarning (i + 2) >> Warning) |> List.toArray
            )
            |> Array.toList

        rows |> Array.choose _.Data, warnings


    let getTotals source =
        totalsRow
        |> getData source Constants.totalsSheet
        |> Result.mapErrorSource "getTotals"


    /// Map one row of the "RuleSets" sheet, every cell trimmed; an empty Loc or Dep is None.
    let ruleSetRow (get: string -> string) (_: string -> float option) =
        let getOpt col =
            let s = get col |> String.trim
            if s |> String.isNullOrWhiteSpace then None else s |> Some

        {
            RuleSetData.Category = get "Category" |> String.trim
            RuleSetData.Label = get "Label" |> String.trim
            RuleSetData.Indication = get "Indication" |> String.trim
            RuleSetData.Generic = get "Generic" |> String.trim
            RuleSetData.Location = getOpt "Loc"
            RuleSetData.Department = getOpt "Dep"
        }


    /// Returns the rows of the "RuleSets" sheet, without the rows that have no category.
    let getRuleSets source =
        ruleSetRow
        |> getData source Constants.ruleSetsSheet
        |> Result.map (Array.filter (fun r -> r.Category |> String.notEmpty))
        |> Result.mapErrorSource "getRuleSets"


    /// A row of the "LinkRules" sheet, every cell trimmed.
    let linkRuleRow (get: string -> string) (_: string -> float option) =
        {
            LinkRuleData.Generic = get "Generic" |> String.trim
            LinkRuleData.Route = get "Route" |> String.trim
            LinkRuleData.Indication = get "Indication" |> String.trim
            LinkRuleData.DoseType = get "DoseType" |> String.trim
            LinkRuleData.DoseText = get "DoseText" |> String.trim
            LinkRuleData.MainGeneric = get "MainGeneric" |> String.trim
            LinkRuleData.MainRoute = get "MainRoute" |> String.trim
            LinkRuleData.MainIndication = get "MainIndication" |> String.trim
            LinkRuleData.MainDoseType = get "MainDoseType" |> String.trim
            LinkRuleData.MainDoseText = get "MainDoseText" |> String.trim
            LinkRuleData.Required = get "Required" |> String.trim
        }


    /// Returns the rows of the "LinkRules" sheet, blank rows included, so each row keeps its sheet row number.
    let getLinkRules source =
        linkRuleRow
        |> getData source Constants.linkRulesSheet
        |> Result.mapErrorSource "getLinkRules"


    /// Fetches the rows of each of the sheets, by sheet name. Returns an error when any sheet fails to load.
    /// GenCORE parses and checks the rows.
    let getSheetRows source sheets : Result<Map<string, string[][]>, Message list> =
        sheets
        |> List.fold
            (fun acc sheet ->
                acc
                |> Result.bind (fun rows ->
                    Workbook.getRowsFromSheetSync source sheet
                    |> Result.mapError (fun e ->
                        [ ErrorMsg(MessageContent.create MessageKind.DataNotRead [ sheet ] e, None) ]
                    )
                    |> Result.map (fun data -> rows |> Map.add sheet data)
                )
            )
            (Ok Map.empty)


    let mapUnit (mapping: UnitMapping array) s =
        if s |> String.isNullOrWhiteSpace then
            None
        else
            let s = s |> String.trim

            mapping
            |> Array.tryFind (fun r ->
                r.Long |> String.equalsCapInsens s
                || r.Short |> String.equalsCapInsens s
                || r.MV |> String.equalsCapInsens s
            )
            |> function
                | Some r -> $"{r.Short}[{r.Group}]" |> UnitsParse.fromString
                | None -> None


    let mapRoute (mapping: RouteMapping array) s =
        if s |> String.isNullOrWhiteSpace then
            None
        else
            let s = s |> String.trim

            mapping
            |> Array.tryFind (fun r -> r.Long |> String.equalsCapInsens s || r.Short |> String.equalsCapInsens s)
            |> Option.map _.Long


    /// Returns None for an empty route, which asks for no route, and the route otherwise.
    let routeOption rte = if rte |> String.isNullOrWhiteSpace then None else Some rte


    let eqsRoute routeMapping r1 r2 =
        let mapRoute = mapRoute routeMapping

        if r1 |> Option.isNone then
            true
        else
            match r1.Value |> mapRoute, r2 |> mapRoute with
            | Some r1, Some r2 -> r1 = r2
            | _ -> false


    /// <summary>
    /// Map one row of the "FormRoute" sheet, using the unit mappings to parse the units.
    /// The dose limits are read only when the dose unit, or else the unit, resolves.
    /// </summary>
    let formRouteRow unitMapping =
        let mapUnit = mapUnit unitMapping

        fun (getStr: string -> string) (getFlt: string -> float option) ->
            let un = getStr "Unit" |> mapUnit |> Option.defaultValue NoUnit
            let du = getStr "DoseUnit" |> mapUnit |> Option.defaultValue un

            {
                Route = getStr "Route"
                Form = getStr "Form"
                Unit = un
                DoseUnit = getStr "DoseUnit" |> mapUnit |> Option.defaultValue NoUnit
                MinDoseQty =
                    if du = NoUnit then
                        None
                    else
                        getFlt "MinDoseQty"
                        |> Option.bind BigRational.fromFloat
                        |> Option.map (ValueUnit.singleWithUnit du)
                MaxDoseQty =
                    if du = NoUnit then
                        None
                    else
                        getFlt "MaxDoseQty"
                        |> Option.bind BigRational.fromFloat
                        |> Option.map (ValueUnit.singleWithUnit du)
                MinDoseQtyPerKg =
                    if du = NoUnit then
                        None
                    else
                        let du = du |> ValueUnit.per Units.Weight.kiloGram

                        getFlt "MinDoseQtyKg"
                        |> Option.bind BigRational.fromFloat
                        |> Option.map (ValueUnit.singleWithUnit du)
                MaxDoseQtyPerKg =
                    if du = NoUnit then
                        None
                    else
                        let du = du |> ValueUnit.per Units.Weight.kiloGram

                        getFlt "MaxDoseQtyKg"
                        |> Option.bind BigRational.fromFloat
                        |> Option.map (ValueUnit.singleWithUnit du)
                Divisibility = getFlt "Divisible" |> Option.bind BigRational.fromFloat
                Timed = getStr "Timed" |> String.equalsCapInsens "true"
                Reconstitute = getStr "Reconstitute" |> String.equalsCapInsens "true"
                IsSolution = getStr "IsSolution" |> String.equalsCapInsens "true"
                Totals = getStr "Totals" |> String.equalsCapInsens "true"
            }


    let getFormRoutes source unitMapping =
        formRouteRow unitMapping
        |> getData source Constants.formRouteSheet
        |> Result.mapErrorSource "getFormRoutes"


    /// Returns the dose limit ranges of a form route, each as the name of its columns without Min or Max, the min
    /// and the max. A limit is absent when neither the dose unit nor the unit resolves.
    let formRouteRanges (fr: FormRoute) =
        let value = Option.bind (ValueUnit.getValue >> Array.tryExactlyOne)

        [
            "DoseQty", fr.MinDoseQty |> value, fr.MaxDoseQty |> value
            "DoseQtyKg", fr.MinDoseQtyPerKg |> value, fr.MaxDoseQtyPerKg |> value
        ]


    /// Returns a reason for each dose limit range of a form route that has a problem.
    let formRouteRefusals fr =
        fr
        |> formRouteRanges
        |> MinMax.rangeProblems
        |> List.map (fun problem -> $"the form route has %s{problem}")


    /// Returns the subject fields of a warning about a form route: the route, the form and the unit.
    let formRouteSubject (fr: FormRoute) =
        [ fr.Route; fr.Form; fr.Unit |> Units.toStringEngShortWithoutGroup ]


    let filterFormRoutes routeMapping (mapping: FormRoute[]) rte form unt =
        let mapRoute = mapRoute routeMapping

        mapping
        |> Array.filter (fun sr ->
            let eqsRte =
                rte |> String.isNullOrWhiteSpace
                || rte |> String.trim |> String.equalsCapInsens sr.Route
                || sr.Route
                   |> mapRoute
                   |> Option.map (String.equalsCapInsens (rte |> String.trim))
                   |> Option.defaultValue false

            let eqsForm =
                form |> String.isNullOrWhiteSpace
                || form |> String.trim |> String.equalsCapInsens sr.Form

            let eqsUnt = unt = NoUnit || unt |> Units.eqsUnit sr.Unit
            eqsRte && eqsForm && eqsUnt
        )


    let requiresReconstitution routeMapping formRoutes (rtes, unt, form) =
        rtes
        |> Array.collect (fun rte -> filterFormRoutes routeMapping formRoutes rte form unt)
        |> Array.map _.Reconstitute
        |> Array.exists id


    /// Map one row of the "ValidForms" sheet.
    let validFormRow (get: string -> string) (_: string -> float option) = get "Form"


    let getValidForms source =
        validFormRow
        |> getData source Constants.validFormsSheet
        |> Result.mapErrorSource "getValidFormResult"
