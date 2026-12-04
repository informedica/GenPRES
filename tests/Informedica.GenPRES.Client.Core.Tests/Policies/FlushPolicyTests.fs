namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// The kind of a flush order.
module FlushPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types

    module OrderFixtures = Informedica.GenPRES.Client.Core.Tests.OrderFixtures


    let withCategory category =
        { OrderFixtures.context "s-1" "flush" with Category = OrderCategory.Nutrition category }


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
            ]
