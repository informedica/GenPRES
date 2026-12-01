/// The totals marked as nutrition totals, which are 0 before the first order that counts in the totals.
module TotalsRemainingVolumeTests

open Informedica.Utils.Lib.BCL
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip

open TotalsSeverityTests.Fixtures


[<Tests>]
let tests =
    testList
        "nutrition totals without orders"
        [
            test "without orders a total marked as a nutrition total is 0 and below its minimum" {
                [||]
                |> Totals.getTotals routeMapping formRoutes [| adj (Some 80N) (Some 100N) |] [||] None weight None
                |> _.Volume
                |> Option.map (fun total -> total.State, total.Text)
                |> Expect.equal
                    "0 below the norm"
                    (Some(TotalState.BelowNorm, Warning "#0# mL||/kg||/dag|| (80 - 100)"))
            }

            test "without orders a total that is not marked as a nutrition total is not calculated" {
                [||]
                |> Totals.getTotals
                    routeMapping
                    formRoutes
                    [|
                        { adj None (Some 75N) with
                            Name = "ethanol"
                            IsNutrition = false
                        }
                    |]
                    [||]
                    None
                    weight
                    None
                |> _.Ethanol
                |> Expect.isNone "no total"
            }

            test "without orders and without a weight no total is calculated" {
                [||]
                |> Totals.getTotals routeMapping formRoutes [| adj (Some 80N) (Some 100N) |] [||] None None None
                |> _.Volume
                |> Expect.isNone "no total"
            }

            test "with an order, a nutrition total without an amount is not calculated" {
                [| infusion.Value |]
                |> Totals.getTotals
                    routeMapping
                    formRoutes
                    [| { adj (Some 1N) (Some 2N) with Name = "eiwit" } |]
                    [||]
                    None
                    weight
                    None
                |> _.Protein
                |> Expect.isNone "no total"
            }
        ]
