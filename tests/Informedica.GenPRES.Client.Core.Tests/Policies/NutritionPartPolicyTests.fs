namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// The parts of the nutrition page and the nutrition categories each part shows.
module NutritionPartPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures
    open NutritionPartPolicy


    let tpn = { context "c-tpn" "TPN" with Category = OrderCategory.Nutrition NutritionCategory.TPN }

    let lipid =
        { context "c-lipid" "Intralipid" with Category = OrderCategory.Nutrition NutritionCategory.Lipid }

    /// An order with n components, every other field a default.
    let withComponents n =
        let ord = defaultFor<Order>()

        { ord with Order.Orderable.Components = Array.init n (fun _ -> defaultFor<Component>()) }
        |> Some


    [<Tests>]
    let tests =
        testList
            "NutritionPartPolicy"
            [
                test "every part is in all once" {
                    all |> Expect.equal "each part once" (all |> List.distinct)
                    all |> List.length |> Expect.equal "five parts" 5
                }

                test "a medication belongs to no part" {
                    all
                    |> List.filter (fun part -> context "c-1" "paracetamol" |> holds part)
                    |> Expect.isEmpty "no part"
                }

                test "the TPN belongs to the TPN part only" {
                    all
                    |> List.filter (fun part -> tpn |> holds part)
                    |> Expect.equal "TPN" [ NutritionPart.TPN ]
                }

                testList
                    "showsTotalVolume"
                    [
                        test "a lipid order with a single component shows no total volume" {
                            lipid |> showsTotalVolume (withComponents 1) |> Expect.isFalse "no total volume"
                        }

                        test "a lipid order with two components shows the total volume" {
                            lipid |> showsTotalVolume (withComponents 2) |> Expect.isTrue "total volume"
                        }

                        test "a TPN with a single component shows the total volume" {
                            tpn |> showsTotalVolume (withComponents 1) |> Expect.isTrue "total volume"
                        }

                        test "a slot without an order shows the total volume" {
                            lipid |> showsTotalVolume None |> Expect.isTrue "total volume"
                        }
                    ]
            ]
