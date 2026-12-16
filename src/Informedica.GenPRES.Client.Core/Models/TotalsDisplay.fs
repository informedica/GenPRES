namespace Informedica.GenPRES.Client.Core.Models

/// Holds the intake rows of the totals, one per substance, and returns the total, the text items of its value and its
/// norm, the severity and the state for a substance name, whether the total of a substance was checked against a
/// custom norm, and the substances of the rows whose total was checked against a custom norm. Returns the same for a
/// total item, with the label and the unit of its total, and the items of the totals that are shown.
module TotalsDisplay =

    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models


    /// The intake rows: the substance, an empty value and the unit.
    let intakeRows =
        [|
            [| "volume"; ""; "ml/kg/dag" |]
            [| "energie"; ""; "kCal/kg/dag" |]
            [| "koolhydraat"; ""; "mg/kg/min" |]
            [| "eiwit"; ""; "g/kg/dag" |]
            [| "vet"; ""; "g/kg/dag" |]
            [| "natrium"; ""; "mmol/kg/dag" |]
            [| "kalium"; ""; "mmol/kg/dag" |]
            [| "chloride"; ""; "mmol/kg/dag" |]
            [| "calcium"; ""; "mmol/kg/dag" |]
            [| "magnesium"; ""; "mmol/kg/dag" |]
            [| "fosfaat"; ""; "mmol/kg/dag" |]
            [| "ijzer"; ""; "mmol/kg/dag" |]
            [| "vit D"; ""; "mmol/kg/dag" |]
            [| "ethanol"; ""; "mg/kg/dag" |]
            [| "propyleenglycol"; ""; "mg/kg/dag" |]
            [| "boorzuur"; ""; "mmol/kg/dag" |]
            [| "benzylalcohol"; ""; "mmol/kg/dag" |]
        |]


    /// Returns the total for the substance name of a row, or None for an unknown name or a total that is not
    /// calculated.
    let substanceToTotal (intake: Totals) =
        function
        | "volume" -> intake.Volume
        | "energie" -> intake.Energy
        | "koolhydraat" -> intake.Carbohydrate
        | "eiwit" -> intake.Protein
        | "vet" -> intake.Fat
        | "natrium" -> intake.Sodium
        | "kalium" -> intake.Potassium
        | "chloride" -> intake.Chloride
        | "calcium" -> intake.Calcium
        | "magnesium" -> intake.Magnesium
        | "phosphaat"
        | "fosfaat" -> intake.Phosphate
        | "ijzer" -> intake.Iron
        | "vitamine D"
        | "vit D" -> intake.VitaminD
        | "ethanol" -> intake.Ethanol
        | "propyleenglycol" -> intake.Propyleenglycol
        | "boorzuur" -> intake.BoricAcid
        | "benzylalcohol" -> intake.BenzylAlcohol
        | _ -> None


    /// Returns the text items of the value of the total for the substance name of a row, or an empty array for an
    /// unknown name or a total that is not calculated.
    let substanceValue intake name =
        name
        |> substanceToTotal intake
        |> Option.map (_.Value >> Severity.items)
        |> Option.defaultValue [||]


    /// Returns the text items of the norm of the total for the substance name of a row, or an empty array for an
    /// unknown name, a total that is not calculated or a total without a norm.
    let substanceNorm intake name =
        name
        |> substanceToTotal intake
        |> Option.map (_.NormText >> Severity.items)
        |> Option.defaultValue [||]


    /// Returns the severity of the value of the total for the substance name of a row, or Normal for an unknown
    /// name or a total that is not calculated.
    let substanceSeverity intake name =
        name
        |> substanceToTotal intake
        |> Option.map (_.Value >> Severity.ofTextBlock)
        |> Option.defaultValue Severity.Normal


    /// Returns the state of the total for the substance name of a row, or None for an unknown name or a total
    /// that is not calculated.
    let substanceState intake name = name |> substanceToTotal intake |> Option.map _.State


    /// Returns whether the total for the substance name of a row was checked against a custom norm. Returns
    /// false for an unknown name or a total that is not calculated.
    let substanceIsCustom intake name =
        name
        |> substanceToTotal intake
        |> Option.exists (fun total -> total.Source = NormSource.Custom)


    /// Returns the kind of the total for the substance name of a row, by the item of the total, or None for an
    /// unknown name or a total that is not calculated.
    let substanceKind intake name =
        name |> substanceToTotal intake |> Option.map (_.Item >> TotalItem.kind)


    /// Returns the rows as columns, one per kind of total: the macronutrients, the micronutrients and the excipients,
    /// each in the order of the rows. A kind without a row has no column, and a row without a calculated total is in
    /// no column. With two columns, the second column is split in two halves, the first half the larger, so the
    /// totals keep three columns.
    let kindColumns intake rows =
        let columns =
            [| TotalKind.Macronutrient; TotalKind.Micronutrient; TotalKind.Excipient |]
            |> Array.map (fun kind -> rows |> Array.filter (Array.head >> substanceKind intake >> (=) (Some kind)))
            |> Array.filter (Array.isEmpty >> not)

        match columns with
        | [| first; second |] when second |> Array.length > 1 ->
            let half = (Array.length second + 1) / 2
            [| first; second[.. half - 1]; second[half..] |]
        | _ -> columns


    /// Returns the substance names of the rows whose total was checked against a custom norm, in the order
    /// of the rows.
    let customSubstances intake rows =
        rows |> Array.map Array.head |> Array.filter (substanceIsCustom intake)


    /// Returns a text that tells the items apart, such as volume or micronutrient-natrium, for a key of a row.
    let key item =
        match item with
        | TotalItem.Volume -> "volume"
        | TotalItem.Energy -> "energy"
        | TotalItem.Carbohydrate -> "carbohydrate"
        | TotalItem.Protein -> "protein"
        | TotalItem.Fat -> "fat"
        | TotalItem.Micronutrient name -> $"micronutrient-%s{name}"
        | TotalItem.Excipient name -> $"excipient-%s{name}"


    /// Returns the label of the total of the item, or the empty text for a total that is not calculated.
    let itemLabel intake item =
        intake |> Totals.tryFind item |> Option.map _.Label |> Option.defaultValue ""


    /// Returns the unit of the total of the item, such as g/kg/dag, or the empty text for a total that is not
    /// calculated.
    let itemUnit intake item =
        intake |> Totals.tryFind item |> Option.map _.Unit |> Option.defaultValue ""


    /// Returns the text items of the value of the total of the item, or an empty array for a total that is not
    /// calculated.
    let itemValue intake item =
        intake
        |> Totals.tryFind item
        |> Option.map (_.Value >> Severity.items)
        |> Option.defaultValue [||]


    /// Returns the text items of the norm of the total of the item, or an empty array for a total that is not
    /// calculated or a total without a norm.
    let itemNorm intake item =
        intake
        |> Totals.tryFind item
        |> Option.map (_.NormText >> Severity.items)
        |> Option.defaultValue [||]


    /// Returns the severity of the value of the total of the item, or Normal for a total that is not calculated.
    let itemSeverity intake item =
        intake
        |> Totals.tryFind item
        |> Option.map (_.Value >> Severity.ofTextBlock)
        |> Option.defaultValue Severity.Normal


    /// Returns the state of the total of the item, or None for a total that is not calculated.
    let itemState intake item = intake |> Totals.tryFind item |> Option.map _.State


    /// Returns whether the total of the item was checked against a custom norm. Returns false for a total that is
    /// not calculated.
    let itemIsCustom intake item =
        intake
        |> Totals.tryFind item
        |> Option.exists (fun total -> total.Source = NormSource.Custom)


    /// Returns the items of the totals with a value, in the order of the totals.
    let shownItems intake =
        intake
        |> Totals.toList
        |> List.filter (_.Value >> Severity.items >> Array.isEmpty >> not)
        |> List.map _.Item
        |> List.toArray


    /// Returns the labels of the items whose total was checked against a custom norm, in the order of the items.
    let customLabels intake items =
        items |> Array.filter (itemIsCustom intake) |> Array.map (itemLabel intake)


    /// Returns the text of the volume that is left within the volume norm, with the unit of the volume row:
    /// "22,7 - 42,7 ml/kg/dag" for a minimum and a maximum and "min 22,7 ml/kg/dag" for a minimum only. Returns
    /// None without a remaining volume or without a minimum.
    let remainingVolumeText (remaining: TotalNorm option) =
        let number = Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision 3

        let unit =
            intakeRows
            |> Array.tryFind (fun cells -> cells[0] = "volume")
            |> Option.map Array.last
            |> Option.defaultValue ""

        remaining
        |> Option.bind (fun norm ->
            match norm.Min, norm.Max with
            | Some min, Some max -> Some $"%s{number min} - %s{number max} %s{unit}"
            | Some min, None -> Some $"min %s{number min} %s{unit}"
            | None, _ -> None
        )


    /// Returns whether a part of the volume total lies above a maximum of its norm. Returns false when the volume
    /// total is not calculated.
    let volumeIsAboveNorm intake =
        match "volume" |> substanceState intake with
        | Some TotalState.AboveNorm
        | Some TotalState.OutsideNorm -> true
        | _ -> false
