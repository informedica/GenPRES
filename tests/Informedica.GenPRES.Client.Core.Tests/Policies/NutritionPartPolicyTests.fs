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
            ]
