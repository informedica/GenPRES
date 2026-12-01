module Informedica.GenPRES.Client.Core.Tests.Models.TotalsDisplayTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Models
open Informedica.GenPRES.Client.Core.Models
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures


let private warning = Warning [| Bold "142"; Normal " ml/kg/dag (120 - 150)" |]

let private valid = Valid [| Bold "80"; Normal " kCal/kg/dag" |]

let private intake =
    { Totals.empty with
        Volume =
            Some
                {
                    Norm = noNorm
                    Text = warning
                    State = TotalState.AboveNorm
                    Source = NormSource.Custom
                }
        Energy =
            Some
                {
                    Norm = noNorm
                    Text = valid
                    State = TotalState.WithinNorm
                    Source = NormSource.Standard
                }
    }


[<Tests>]
let tests =
    testList
        "TotalsDisplay"
        [
            test "the items of a total are the items of its block" {
                "volume"
                |> TotalsDisplay.substanceToField intake
                |> Expect.equal "the items" (warning |> Severity.items)
            }

            test "a total that is not there has no items" {
                "eiwit" |> TotalsDisplay.substanceToField intake |> Expect.isEmpty "no items"
            }

            test "an unknown name has no items" {
                "onbekend" |> TotalsDisplay.substanceToField intake |> Expect.isEmpty "no items"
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
        ]
