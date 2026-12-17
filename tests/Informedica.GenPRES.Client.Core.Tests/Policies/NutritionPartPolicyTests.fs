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

    let feeding =
        { context "c-feeding" "Nutrilon" with Category = OrderCategory.Nutrition NutritionCategory.EnteralFeeding }


    [<Tests>]
    let tests =
        testList
            "NutritionPartPolicy"
            [
                test "every part is in all once" {
                    all |> Expect.equal "each part once" (all |> List.distinct)
                    all |> List.length |> Expect.equal "six parts" 6
                }

                test "the medication part is the first part of the page" {
                    all |> List.head |> Expect.equal "medication first" NutritionPart.Medication
                }

                test "a medication belongs to the medication part only" {
                    all
                    |> List.filter (fun part -> context "c-1" "paracetamol" |> holds part)
                    |> Expect.equal "medication" [ NutritionPart.Medication ]
                }

                test "an enteral feeding belongs to the enteral part only" {
                    all
                    |> List.filter (fun part -> feeding |> holds part)
                    |> Expect.equal "enteral" [ NutritionPart.Enteral ]
                }

                test "the TPN belongs to the TPN part only" {
                    all
                    |> List.filter (fun part -> tpn |> holds part)
                    |> Expect.equal "TPN" [ NutritionPart.TPN ]
                }
            ]
