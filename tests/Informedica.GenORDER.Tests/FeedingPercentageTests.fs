/// The percentage of a dose of a supplement against a dose of the main order it is linked to: gram per dL for a
/// powder and mL per dL for a liquid.
module FeedingPercentageTests

open Informedica.Utils.Lib.BCL
open Informedica.GenCore.Lib.Ranges
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip


module Fixtures =

    /// A discontinuous oral order of a product in the unit u, given freq times a day with the dose quantity qty.
    let medication name u qty freq =
        { Medication.template with
            Id = name
            Name = name
            Components =
                [
                    { Medication.productComponent with
                        Name = name
                        Form = "poeder"
                        Quantities = 1N |> ValueUnit.singleWithUnit u |> Some
                        Divisible = Some 1N
                    }
                ]
            Route = "or"
            OrderType = DiscontinuousOrder
            Adjust = 3N |> ValueUnit.singleWithUnit Units.Weight.kiloGram |> Some
            Frequencies =
                [| freq |]
                |> ValueUnit.withUnit (Units.Count.times |> ValueUnit.per Units.Time.day)
                |> Some
            DoseCount = 1N |> ValueUnit.singleWithUnit Units.Count.times |> MinMax.createExact
            Dose =
                { DoseLimit.limit with
                    DoseLimitTarget = OrderableLimitTarget
                    Quantity = qty |> ValueUnit.singleWithUnit u |> MinMax.createExact
                }
                |> Some
        }


    /// A continuous oral order of a liquid in mL with the rate in mL per hour.
    let continuous name rate =
        { medication name Units.Volume.milliLiter 1N 1N with
            OrderType = ContinuousOrder
            Frequencies = None
            Dose =
                { DoseLimit.limit with
                    DoseLimitTarget = OrderableLimitTarget
                    Rate =
                        rate
                        |> ValueUnit.singleWithUnit (Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour)
                        |> MinMax.createExact
                }
                |> Some
        }


    /// Calculates the order of a medication to single values.
    let solved med =
        let run cmd ord =
            match ord |> cmd |> OrderProcessor.processPipeline OrderLogging.noOp with
            | Ok o -> o
            | Error(_, msgs) -> failtest $"the order could not be calculated: %A{msgs}"

        match med |> Medication.toOrder Scenarios.testStart with
        | Ok ord -> ord |> run CalcMinMax |> run CalcValues
        | Error msg -> failtest $"the order could not be created: %A{msg}"


    /// A feeding of 8 x 20 mL a day, 160 mL a day.
    let feeding = lazy (medication "voeding" Units.Volume.milliLiter 20N 8N |> solved)

    /// A feeding of 8 x 8 mL a day, 64 mL a day.
    let smallFeeding = lazy (medication "voeding" Units.Volume.milliLiter 8N 8N |> solved)

    /// A main order of 8 x 20 gram a day, dosed in a unit of mass.
    let massFeeding = lazy (medication "voeding" Units.Mass.gram 20N 8N |> solved)

    /// A feeding of 20 mL an hour.
    let dripFeeding = lazy (continuous "voeding" 20N |> solved)

    /// A powder of 4 x 1 gram a day, 4 gram a day.
    let powder = lazy (medication "poeder" Units.Mass.gram 1N 4N |> solved)

    /// A powder of 8 x 1 gram a day, the frequency of the feeding.
    let powderEight = lazy (medication "poeder" Units.Mass.gram 1N 8N |> solved)

    /// A liquid of 4 x 3 mL a day, 12 mL a day.
    let liquid = lazy (medication "drank" Units.Volume.milliLiter 3N 4N |> solved)


    /// A liquid of 0.5 mL an hour, 12 mL a day.
    let drip = lazy (continuous "sondevoeding" (1N / 2N) |> solved)


    /// A plan context with the id that holds the order as its single scenario, with the order id orderId.
    let contextOf id orderId (ord: Order) =
        let scenario = { OrderPlanTests.Fixtures.scenario orderId with Order = { ord with Id = Id orderId } }

        PlanContext.create id OrderCategory.Medication (OrderPlanTests.Fixtures.context [| scenario |])


    /// A plan context of the order that is linked to the main context with the id main.
    let linkedOf id orderId main ord = { contextOf id orderId ord with LinkedTo = Some main }


open Fixtures


[<Tests>]
let tests =
    testList
        "feeding percentage"
        [
            test "a powder of 4 x 1 gram a day in a feeding of 8 x 20 mL a day is 5 gram per dL" {
                [|
                    feeding.Value |> contextOf "c-f" "o-f"
                    powder.Value |> linkedOf "c-p" "o-p" "c-f"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.equal "the percentage of the powder" [| "o-p", 5m |]
            }

            test "a powder of 8 x 1 gram a day in a feeding of 8 x 20 mL a day is 5 gram per dL" {
                [|
                    feeding.Value |> contextOf "c-f" "o-f"
                    powderEight.Value |> linkedOf "c-p" "o-p" "c-f"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.equal "the percentage of the powder" [| "o-p", 5m |]
            }

            test
                "a powder of 4 x 1 gram a day in a feeding of 8 x 8 mL a day is 12.5 gram per dL, not the 6.25 gram per dL of the doses per day" {
                [|
                    smallFeeding.Value |> contextOf "c-f" "o-f"
                    powder.Value |> linkedOf "c-p" "o-p" "c-f"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.equal "the percentage of the powder" [| "o-p", 12.5m |]
            }

            test "a liquid of 4 x 3 mL a day in a feeding of 8 x 20 mL a day is 15 mL per dL" {
                [|
                    feeding.Value |> contextOf "c-f" "o-f"
                    liquid.Value |> linkedOf "c-l" "o-l" "c-f"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.equal "the percentage of the liquid" [| "o-l", 15m |]
            }

            test "a continuous liquid in a feeding of 8 x 20 mL a day has no percentage" {
                [|
                    feeding.Value |> contextOf "c-f" "o-f"
                    drip.Value |> linkedOf "c-d" "o-d" "c-f"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.isEmpty "no percentage"
            }

            test "a powder in a continuous feeding has no percentage" {
                [|
                    dripFeeding.Value |> contextOf "c-f" "o-f"
                    powder.Value |> linkedOf "c-p" "o-p" "c-f"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.isEmpty "no percentage"
            }

            test "a powder in a main order dosed in gram has no percentage" {
                [|
                    massFeeding.Value |> contextOf "c-f" "o-f"
                    powder.Value |> linkedOf "c-p" "o-p" "c-f"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.isEmpty "no percentage"
            }

            test "two supplements of one feeding each have their own percentage" {
                [|
                    feeding.Value |> contextOf "c-f" "o-f"
                    powder.Value |> linkedOf "c-p" "o-p" "c-f"
                    liquid.Value |> linkedOf "c-l" "o-l" "c-f"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.equal "the percentages" [| "o-p", 5m; "o-l", 15m |]
            }

            test "an order that is not linked has no percentage" {
                [|
                    feeding.Value |> contextOf "c-f" "o-f"
                    powder.Value |> contextOf "c-p" "o-p"
                |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.isEmpty "no percentage"
            }

            test "a supplement whose main order is not among the contexts has no percentage" {
                [| powder.Value |> linkedOf "c-p" "o-p" "c-f" |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.isEmpty "no percentage"
            }

            test "a supplement linked to a main context without exactly one scenario has no percentage" {
                let wide =
                    PlanContext.create
                        "c-f"
                        OrderCategory.Medication
                        (OrderPlanTests.Fixtures.context
                            [|
                                OrderPlanTests.Fixtures.scenario "o-f-1"
                                OrderPlanTests.Fixtures.scenario "o-f-2"
                            |])

                [| wide; powder.Value |> linkedOf "c-p" "o-p" "c-f" |]
                |> OrderPlan.feedingPercentagesOver
                |> Expect.isEmpty "no percentage"
            }
        ]
