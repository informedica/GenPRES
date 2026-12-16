namespace Informedica.GenPRES.Client.Core.Models

/// Returns, for a total item, the total, its label and unit, the text items of its value and its norm, the severity
/// and the state, whether the total was checked against a custom norm, and the items of the totals that are shown.
module TotalsDisplay =

    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models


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


    /// The most totals in one column.
    let maxColumnRows = 5


    /// Returns the items as columns of at most maxColumnRows items: the macronutrients, then the micronutrients
    /// followed by the excipients, each in the order of the items. A macronutrient never shares a column with
    /// another kind; an excipient goes on in the column of the last micronutrient.
    let kindColumns items =
        let ofKinds kinds =
            kinds
            |> Array.collect (fun kind -> items |> Array.filter (TotalItem.kind >> (=) kind))
            |> Array.chunkBySize maxColumnRows

        Array.append
            (ofKinds [| TotalKind.Macronutrient |])
            (ofKinds [| TotalKind.Micronutrient; TotalKind.Excipient |])


    /// Returns the labels of the items whose total was checked against a custom norm, in the order of the items.
    let customLabels intake items =
        items |> Array.filter (itemIsCustom intake) |> Array.map (itemLabel intake)


    /// Returns the text of the volume that is left within the volume norm, with the unit of the volume total:
    /// "22,7 - 42,7 ml/kg/dag" for a minimum and a maximum and "min 22,7 ml/kg/dag" for a minimum only. Returns
    /// None without a remaining volume or without a minimum.
    let remainingVolumeText intake (remaining: TotalNorm option) =
        let number = Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision 3
        let unit = TotalItem.Volume |> itemUnit intake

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
        match TotalItem.Volume |> itemState intake with
        | Some TotalState.AboveNorm
        | Some TotalState.OutsideNorm -> true
        | _ -> false
