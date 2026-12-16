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
                    Unit = "mL/kg/dag"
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


[<Tests>]
let tests =
    testList
        "TotalsDisplay"
        [
            test "the value of a total is the items of its value block" {
                "volume"
                |> TotalsDisplay.substanceValue intake
                |> Expect.equal "the items" (warning |> Severity.items)
            }

            test "the norm of a total is the items of its norm block" {
                "volume"
                |> TotalsDisplay.substanceNorm intake
                |> Expect.equal "the items" (norm |> Severity.items)
            }

            test "a total without a norm has no norm items" {
                "energie" |> TotalsDisplay.substanceNorm intake |> Expect.isEmpty "no items"
            }

            test "a total that is not there has no value and no norm" {
                "eiwit" |> TotalsDisplay.substanceValue intake |> Expect.isEmpty "no value"
                "eiwit" |> TotalsDisplay.substanceNorm intake |> Expect.isEmpty "no norm"
            }

            test "an unknown name has no value and no norm" {
                "onbekend" |> TotalsDisplay.substanceValue intake |> Expect.isEmpty "no value"
                "onbekend" |> TotalsDisplay.substanceNorm intake |> Expect.isEmpty "no norm"
            }

            test "a Warning block has the severity Warning" {
                "volume"
                |> TotalsDisplay.substanceSeverity intake
                |> Expect.equal "warning" Severity.Warning
            }

            test "the state of a total is the state it carries" {
                "volume"
                |> TotalsDisplay.substanceState intake
                |> Expect.equal "above" (Some TotalState.AboveNorm)
            }

            test "a total that is not there has no state" {
                "eiwit" |> TotalsDisplay.substanceState intake |> Expect.isNone "no state"
            }

            test "a total checked against a custom norm is custom" {
                "volume" |> TotalsDisplay.substanceIsCustom intake |> Expect.isTrue "custom"
            }

            test "a total checked against its standard norm is not custom" {
                "energie"
                |> TotalsDisplay.substanceIsCustom intake
                |> Expect.isFalse "not custom"
            }

            test "a total that is not there is not custom" {
                "eiwit" |> TotalsDisplay.substanceIsCustom intake |> Expect.isFalse "not custom"
            }

            test "the custom substances are the names of the rows with a custom norm" {
                TotalsDisplay.intakeRows
                |> TotalsDisplay.customSubstances intake
                |> Expect.equal "the volume only" [| "volume" |]
            }

            test "totals without a custom norm have no custom substances" {
                TotalsDisplay.intakeRows
                |> TotalsDisplay.customSubstances Totals.empty
                |> Expect.isEmpty "no names"
            }

            test "a Valid block has the severity Normal" {
                "energie"
                |> TotalsDisplay.substanceSeverity intake
                |> Expect.equal "normal" Severity.Normal
            }

            test "a total that is not there has the severity Normal" {
                "eiwit"
                |> TotalsDisplay.substanceSeverity intake
                |> Expect.equal "normal" Severity.Normal
            }

            test "a remaining volume with a minimum and a maximum shows both with the unit" {
                Some
                    { noNorm with
                        Min = Some 22.7m
                        Max = Some 42.7m
                    }
                |> TotalsDisplay.remainingVolumeText
                |> Expect.equal "the range" (Some "22,7 - 42,7 ml/kg/dag")
            }

            test "a remaining volume with only a minimum shows the minimum" {
                Some { noNorm with Min = Some 22.7m }
                |> TotalsDisplay.remainingVolumeText
                |> Expect.equal "the minimum" (Some "min 22,7 ml/kg/dag")
            }

            test "no remaining volume has no text" {
                None |> TotalsDisplay.remainingVolumeText |> Expect.equal "no text" None
            }

            test "a volume total above its norm is above the norm" {
                intake |> TotalsDisplay.volumeIsAboveNorm |> Expect.isTrue "above"
            }

            test "totals without a volume total are not above the norm" {
                Totals.empty |> TotalsDisplay.volumeIsAboveNorm |> Expect.isFalse "not above"
            }

            test "a calculated total has the kind of its item, a total that is not calculated has none" {
                [ "volume"; "vet"; "onbekend" ]
                |> List.map (TotalsDisplay.substanceKind intake)
                |> Expect.equal "macronutrient, none, none" [ Some TotalKind.Macronutrient; None; None ]
            }

            test "the rows are one column per kind, the macronutrients first, each in the order of the rows" {
                let intake =
                    { Totals.empty with
                        Volume = totalOf TotalItem.Volume
                        Sodium = totalOf (TotalItem.Micronutrient "natrium")
                        Energy = totalOf TotalItem.Energy
                        Ethanol = totalOf (TotalItem.Excipient "ethanol")
                        Iron = totalOf (TotalItem.Micronutrient "ijzer")
                    }

                [| "volume"; "natrium"; "energie"; "ethanol"; "ijzer"; "vet" |]
                |> Array.map (fun name -> [| name; ""; "" |])
                |> TotalsDisplay.kindColumns intake
                |> Array.map (Array.map Array.head)
                |> Expect.equal
                    "three columns, fat not calculated"
                    [| [| "volume"; "energie" |]; [| "natrium"; "ijzer" |]; [| "ethanol" |] |]
            }

            test "a kind without a row has no column" {
                [| [| "volume"; ""; "" |] |]
                |> TotalsDisplay.kindColumns intake
                |> Array.map (Array.map Array.head)
                |> Expect.equal "the macronutrient column only" [| [| "volume" |] |]
            }

            test "with two kinds, the second column is split in two, the first half the larger" {
                let intake =
                    { Totals.empty with
                        Volume = totalOf TotalItem.Volume
                        Sodium = totalOf (TotalItem.Micronutrient "natrium")
                        Potassium = totalOf (TotalItem.Micronutrient "kalium")
                        Calcium = totalOf (TotalItem.Micronutrient "calcium")
                    }

                [| "volume"; "natrium"; "kalium"; "calcium" |]
                |> Array.map (fun name -> [| name; ""; "" |])
                |> TotalsDisplay.kindColumns intake
                |> Array.map (Array.map Array.head)
                |> Expect.equal "three columns" [| [| "volume" |]; [| "natrium"; "kalium" |]; [| "calcium" |] |]
            }
        ]
