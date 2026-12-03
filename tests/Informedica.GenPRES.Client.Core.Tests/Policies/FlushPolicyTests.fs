namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// The kind of a flush order and the order variables that describe it.
module FlushPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types

    module OrderFixtures = Informedica.GenPRES.Client.Core.Tests.OrderFixtures


    let withCategory category =
        { OrderFixtures.context "s-1" "flush" with Category = OrderCategory.Nutrition category }


    let named name = { OrderFixtures.defaultFor<OrderVariable>() with Name = name }


    /// An order whose frequency, rate, dose quantity and adjusted dose per time each carry their own name.
    let order =
        let ord = OrderFixtures.defaultFor<Order>()

        { ord with
            Schedule = { ord.Schedule with Frequency = named "frequency" }
            Orderable =
                { ord.Orderable with
                    Dose =
                        { ord.Orderable.Dose with
                            Quantity = named "quantity"
                            Rate = named "rate"
                            PerTimeAdjust = named "perTimeAdjust"
                        }
                }
        }


    [<Tests>]
    let tests =
        testList
            "FlushPolicy"
            [
                testList
                    "kind"
                    [
                        test "a continuous flush is continuous" {
                            withCategory NutritionCategory.ContinuousFlush
                            |> FlushPolicy.kind
                            |> Expect.equal "should be continuous" (Some FlushPolicy.FlushKind.Continuous)
                        }

                        test "a discontinuous flush is discontinuous" {
                            withCategory NutritionCategory.DiscontinuousFlush
                            |> FlushPolicy.kind
                            |> Expect.equal "should be discontinuous" (Some FlushPolicy.FlushKind.Discontinuous)
                        }

                        test "an enteral feeding is no flush" {
                            withCategory NutritionCategory.EnteralFeeding
                            |> FlushPolicy.kind
                            |> Expect.isNone "should be none"
                        }

                        test "a medication is no flush" {
                            OrderFixtures.context "s-1" "paracetamol"
                            |> FlushPolicy.kind
                            |> Expect.isNone "should be none"
                        }
                    ]

                testList
                    "summaryVariables"
                    [
                        test "a continuous flush is described by its rate and its adjusted dose per time" {
                            order
                            |> FlushPolicy.summaryVariables FlushPolicy.FlushKind.Continuous
                            |> Array.map _.Name
                            |> Expect.equal "should be the rate and the dose per time" [| "rate"; "perTimeAdjust" |]
                        }

                        test "a discontinuous flush is described by its frequency, dose and adjusted dose per time" {
                            order
                            |> FlushPolicy.summaryVariables FlushPolicy.FlushKind.Discontinuous
                            |> Array.map _.Name
                            |> Expect.equal
                                "should be the frequency, the quantity and the dose per time"
                                [| "frequency"; "quantity"; "perTimeAdjust" |]
                        }
                    ]
            ]
