module Informedica.GenPRES.Client.Core.Tests.Models.TotalsDisplayTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Models
open Informedica.GenPRES.Client.Core.Models
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures


let private warning = Warning [| Bold "142"; Normal " ml/kg/dag" |]

let private norm = Valid [| Normal "(120 - 150)" |]

let private valid = Valid [| Bold "80"; Normal " kCal/kg/dag" |]

let private intake =
    { Totals.empty with
        Volume =
            Some
                {
                    Item = TotalItem.Volume
                    Label = "volume"
                    Unit = "ml/kg/dag"
                    Norm = noNorm
                    Value = warning
                    NormText = norm
                    State = TotalState.AboveNorm
                    Source = NormSource.Custom
                }
        Energy =
            Some
                {
                    Item = TotalItem.Energy
                    Label = "energie"
                    Unit = "kCal/kg/dag"
                    Norm = noNorm
                    Value = valid
                    NormText = Valid [||]
                    State = TotalState.WithinNorm
                    Source = NormSource.Standard
                }
    }


/// A total within its norm, with the item.
let totalOf item =
    {
        Item = item
        Label = ""
        Unit = ""
        Norm = noNorm
        Value = valid
        NormText = Valid [||]
        State = TotalState.WithinNorm
        Source = NormSource.Standard
    }
    |> Some


let private sodium = TotalItem.Micronutrient "natrium"


[<Tests>]
let tests =
    testList
        "TotalsDisplay"
        [
            test "the value of a total is the items of its value block" {
                TotalItem.Volume
                |> TotalsDisplay.itemValue intake
                |> Expect.equal "the items" (warning |> Severity.items)
            }

            test "the norm of a total is the items of its norm block" {
                TotalItem.Volume
                |> TotalsDisplay.itemNorm intake
                |> Expect.equal "the items" (norm |> Severity.items)
            }

            test "a total without a norm has no norm items" {
                TotalItem.Energy |> TotalsDisplay.itemNorm intake |> Expect.isEmpty "no items"
            }

            test "a total that is not there has no value and no norm" {
                TotalItem.Protein |> TotalsDisplay.itemValue intake |> Expect.isEmpty "no value"
                TotalItem.Protein |> TotalsDisplay.itemNorm intake |> Expect.isEmpty "no norm"
            }

            test "the label and the unit come from the total" {
                TotalItem.Energy
                |> TotalsDisplay.itemLabel intake
                |> Expect.equal "the label" "energie"
                TotalItem.Energy
                |> TotalsDisplay.itemUnit intake
                |> Expect.equal "the unit" "kCal/kg/dag"
            }

            test "a total that is not there has an empty label and unit" {
                sodium |> TotalsDisplay.itemLabel intake |> Expect.equal "no label" ""
                sodium |> TotalsDisplay.itemUnit intake |> Expect.equal "no unit" ""
            }

            test "the key tells the items apart" {
                [
                    TotalItem.Volume
                    TotalItem.Energy
                    TotalItem.Carbohydrate
                    TotalItem.Protein
                    TotalItem.Fat
                    sodium
                    TotalItem.Excipient "natrium"
                ]
                |> List.map TotalsDisplay.key
                |> Expect.equal
                    "seven keys"
                    [
                        "volume"
                        "energy"
                        "carbohydrate"
                        "protein"
                        "fat"
                        "micronutrient-natrium"
                        "excipient-natrium"
                    ]
            }

            test "a Warning block has the severity Warning" {
                TotalItem.Volume
                |> TotalsDisplay.itemSeverity intake
                |> Expect.equal "warning" Severity.Warning
            }

            test "a Valid block has the severity Normal" {
                TotalItem.Energy
                |> TotalsDisplay.itemSeverity intake
                |> Expect.equal "normal" Severity.Normal
            }

            test "a total that is not there has the severity Normal" {
                TotalItem.Protein
                |> TotalsDisplay.itemSeverity intake
                |> Expect.equal "normal" Severity.Normal
            }

            test "the state of a total is the state it carries" {
                TotalItem.Volume
                |> TotalsDisplay.itemState intake
                |> Expect.equal "above" (Some TotalState.AboveNorm)
            }

            test "a total that is not there has no state" {
                TotalItem.Protein |> TotalsDisplay.itemState intake |> Expect.isNone "no state"
            }

            test "a total checked against a custom norm is custom" {
                TotalItem.Volume |> TotalsDisplay.itemIsCustom intake |> Expect.isTrue "custom"
            }

            test "a total checked against its standard norm is not custom" {
                TotalItem.Energy
                |> TotalsDisplay.itemIsCustom intake
                |> Expect.isFalse "not custom"
            }

            test "a total that is not there is not custom" {
                TotalItem.Protein
                |> TotalsDisplay.itemIsCustom intake
                |> Expect.isFalse "not custom"
            }

            test "the shown items are the items with a value, in the order of the totals" {
                let intake =
                    { Totals.empty with
                        Sodium = totalOf sodium
                        Protein =
                            totalOf TotalItem.Protein
                            |> Option.map (fun total -> { total with Value = Valid [||] })
                        Volume = totalOf TotalItem.Volume
                    }

                intake
                |> TotalsDisplay.shownItems
                |> Expect.equal "volume and sodium" [| TotalItem.Volume; sodium |]
            }

            test "the empty totals have no shown items" {
                Totals.empty |> TotalsDisplay.shownItems |> Expect.isEmpty "no items"
            }

            test "the custom labels are the labels of the items with a custom norm" {
                let intake =
                    { intake with
                        Sodium =
                            totalOf sodium
                            |> Option.map (fun total ->
                                { total with
                                    Label = "Na"
                                    Source = NormSource.Custom
                                }
                            )
                    }

                intake
                |> TotalsDisplay.shownItems
                |> TotalsDisplay.customLabels intake
                |> Expect.equal "the volume and the sodium label" [| "volume"; "Na" |]
            }

            test "totals without a custom norm have no custom labels" {
                [| TotalItem.Energy |]
                |> TotalsDisplay.customLabels intake
                |> Expect.isEmpty "no labels"
            }

            test "a remaining volume with a minimum and a maximum shows both with the unit" {
                Some
                    { noNorm with
                        Min = Some 22.7m
                        Max = Some 42.7m
                    }
                |> TotalsDisplay.remainingVolumeText intake
                |> Expect.equal "the range" (Some "22,7 - 42,7 ml/kg/dag")
            }

            test "a remaining volume with only a minimum shows the minimum" {
                Some { noNorm with Min = Some 22.7m }
                |> TotalsDisplay.remainingVolumeText intake
                |> Expect.equal "the minimum" (Some "min 22,7 ml/kg/dag")
            }

            test "the remaining volume text uses the unit of the volume total" {
                let intake =
                    { Totals.empty with
                        Volume =
                            totalOf TotalItem.Volume
                            |> Option.map (fun total -> { total with Unit = "ml/dag" })
                    }

                Some { noNorm with Min = Some 22.7m }
                |> TotalsDisplay.remainingVolumeText intake
                |> Expect.equal "the minimum per day" (Some "min 22,7 ml/dag")
            }

            test "no remaining volume has no text" {
                None |> TotalsDisplay.remainingVolumeText intake |> Expect.equal "no text" None
            }

            test "a volume total above its norm is above the norm" {
                intake |> TotalsDisplay.volumeIsAboveNorm |> Expect.isTrue "above"
            }

            test "totals without a volume total are not above the norm" {
                Totals.empty |> TotalsDisplay.volumeIsAboveNorm |> Expect.isFalse "not above"
            }

            test
                "the macronutrients first, then the micronutrients followed by the excipients, in the order of the items" {
                let ethanol = TotalItem.Excipient "ethanol"
                let iron = TotalItem.Micronutrient "ijzer"

                [| TotalItem.Volume; sodium; TotalItem.Energy; ethanol; iron |]
                |> TotalsDisplay.kindColumns
                |> Expect.equal
                    "two columns"
                    [| [| TotalItem.Volume; TotalItem.Energy |]; [| sodium; iron; ethanol |] |]
            }

            test "a kind without an item has no column" {
                [| TotalItem.Volume |]
                |> TotalsDisplay.kindColumns
                |> Expect.equal "the macronutrient column only" [| [| TotalItem.Volume |] |]
            }

            test "a kind with more than 5 items goes on in a next column of the same kind" {
                let micronutrients =
                    [|
                        "natrium"
                        "kalium"
                        "chloor"
                        "calcium"
                        "magnesium"
                        "fosfaat"
                        "ijzer"
                        "VitD"
                    |]
                    |> Array.map TotalItem.Micronutrient

                Array.append [| TotalItem.Volume |] micronutrients
                |> TotalsDisplay.kindColumns
                |> Expect.equal
                    "the macronutrient column, then 5 and 3 micronutrients"
                    [| [| TotalItem.Volume |]; micronutrients[..4]; micronutrients[5..] |]
            }

            test "an excipient goes on in the column of the last micronutrient" {
                let micronutrients =
                    [|
                        "natrium"
                        "kalium"
                        "chloor"
                        "calcium"
                        "magnesium"
                        "fosfaat"
                        "ijzer"
                        "VitD"
                    |]
                    |> Array.map TotalItem.Micronutrient

                let benzylAlcohol = TotalItem.Excipient "benzylalcohol"

                Array.concat [ [| TotalItem.Volume; benzylAlcohol |]; micronutrients ]
                |> TotalsDisplay.kindColumns
                |> Expect.equal
                    "the macronutrient column, 5 micronutrients, then 3 micronutrients and the excipient"
                    [|
                        [| TotalItem.Volume |]
                        micronutrients[..4]
                        Array.append micronutrients[5..] [| benzylAlcohol |]
                    |]
            }

            test "two kinds with at most 5 items each give two columns" {
                let potassium = TotalItem.Micronutrient "kalium"

                [| TotalItem.Volume; sodium; potassium |]
                |> TotalsDisplay.kindColumns
                |> Expect.equal "two columns" [| [| TotalItem.Volume |]; [| sodium; potassium |] |]
            }
        ]
