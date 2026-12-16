/// The macronutrient totals, which are 0 while no order that counts in the totals holds their substance, and the
/// volume that is left within the volume norm of a patient after the orders that count in the totals.
module TotalsRemainingVolumeTests

open Informedica.Utils.Lib.BCL
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip

open TotalsSeverityTests.Fixtures


// the infusion has a volume of 0.525 to 2.1 mL/kg/day for the patient of 32 kg
let used = 21N / 10N

let remaining norms row ords =
    ords
    |> Totals.remainingVolume routeMapping formRoutes [| row |] norms None weight None

let norm min max : TotalNorm =
    {
        Name = "volume"
        Min = min
        Max = max
    }


[<Tests>]
let tests =
    testList
        "macronutrient totals without an order that holds them"
        [
            test "without orders a macronutrient total is 0 and below its minimum" {
                [||]
                |> Totals.getTotals routeMapping formRoutes [| adj (Some 80N) (Some 100N) |] [||] None weight None
                |> totalOf TotalItem.Volume
                |> Option.map (fun total -> total.State, total.Value, total.NormText)
                |> Expect.equal
                    "0 below the norm"
                    (Some(TotalState.BelowNorm, Warning "#0# mL||/kg||/dag||", Valid "(80 - 100)"))
            }

            test "without orders an excipient total is not calculated" {
                [||]
                |> Totals.getTotals
                    routeMapping
                    formRoutes
                    [|
                        { adj None (Some 75N) with
                            Name = "ethanol"
                            Item = TotalItem.Excipient "ethanol"
                        }
                    |]
                    [||]
                    None
                    weight
                    None
                |> Expect.isEmpty "no totals"
            }

            test "without orders and without a weight no total is calculated" {
                [||]
                |> Totals.getTotals routeMapping formRoutes [| adj (Some 80N) (Some 100N) |] [||] None None None
                |> totalOf TotalItem.Volume
                |> Expect.isNone "no total"
            }

            test "with an order, a macronutrient total that no order holds is 0 and below its minimum" {
                [| infusion.Value |]
                |> Totals.getTotals
                    routeMapping
                    formRoutes
                    [|
                        { adj (Some 1N) (Some 2N) with
                            Name = "eiwit"
                            Item = TotalItem.Protein
                            Label = "eiwit"
                        }
                    |]
                    [||]
                    None
                    weight
                    None
                |> totalOf TotalItem.Protein
                |> Option.map (fun total -> total.State, total.Value, total.NormText)
                |> Expect.equal
                    "0 below the norm"
                    (Some(TotalState.BelowNorm, Warning "#0# mL||/kg||/dag||", Valid "(1 - 2)"))
            }
        ]


[<Tests>]
let remainingVolumeTests =
    testList
        "remaining volume"
        [
            test "without orders the remaining volume is the volume norm" {
                [||]
                |> remaining [||] (adj (Some 80N) (Some 100N))
                |> Expect.equal "the norm" (Some(norm (Some 80N) (Some 100N)))
            }

            test "orders below the norm leave the norm minus their highest volume" {
                [| infusion.Value |]
                |> remaining [||] (adj (Some 80N) (Some 100N))
                |> Expect.equal "the norm minus 2.1" (Some(norm (Some(80N - used)) (Some(100N - used))))
            }

            test "orders at the minimum of the norm give no remaining volume" {
                [| infusion.Value |]
                |> remaining [||] (adj (Some used) (Some 100N))
                |> Expect.equal "within the norm" None
            }

            test "orders within the norm give no remaining volume" {
                [| infusion.Value |]
                |> remaining [||] (adj (Some 1N) (Some 100N))
                |> Expect.equal "within the norm" None
            }

            test "orders above the maximum of the norm give no remaining volume" {
                [| infusion.Value |]
                |> remaining [||] (adj (Some(1N / 2N)) (Some 1N))
                |> Expect.equal "above the norm" None
            }

            test "a norm with only a maximum gives no remaining volume" {
                [| infusion.Value |]
                |> remaining [||] (adj None (Some 100N))
                |> Expect.equal "no minimum" None
            }

            test "a norm with only a minimum leaves a minimum only" {
                [| infusion.Value |]
                |> remaining [||] (adj (Some 80N) None)
                |> Expect.equal "a minimum only" (Some(norm (Some(80N - used)) None))
            }

            test "a norm set for the patient replaces the norm of the Totals row" {
                [| infusion.Value |]
                |> remaining [| norm (Some 50N) (Some 60N) |] (adj (Some 80N) (Some 100N))
                |> Expect.equal "the patient norm minus 2.1" (Some(norm (Some(50N - used)) (Some(60N - used))))
            }

            test "an order that does not count in the totals takes no volume" {
                [| withRoute "ORAAL" |]
                |> remaining [||] (adj (Some 80N) (Some 100N))
                |> Expect.equal "the norm" (Some(norm (Some 80N) (Some 100N)))
            }

            test "a volume row without bounds gives no norm" {
                [| infusion.Value |]
                |> remaining [||] (adj None None)
                |> Expect.equal "no norm" None
            }

            test "without a weight there is no norm" {
                [| infusion.Value |]
                |> Totals.remainingVolume routeMapping formRoutes [| adj (Some 80N) (Some 100N) |] [||] None None None
                |> Expect.equal "no norm" None
            }
        ]
