namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// Whether a nutrition slot shows the dose type field, and in which form.
module DoseTypeFieldPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures
    open DoseTypeFieldPolicy


    /// An order context of the category with a chosen composition and indication, and the dose type given.
    let chosen category doseType =
        let ctx = context "c-1" "MM"

        { ctx with
            Category = OrderCategory.Nutrition category
            Filter =
                { ctx.Filter with
                    Generic = Some "MM"
                    Indication = Some "voeding"
                    DoseType = doseType
                }
        }


    [<Tests>]
    let tests =
        testList
            "DoseTypeFieldPolicy"
            [
                test "the field is hidden before a composition is chosen" {
                    let ctx = chosen NutritionCategory.TPN None

                    { ctx with Filter = { ctx.Filter with Generic = None } }
                    |> decide true
                    |> Expect.equal "hidden" Field.Hidden
                }

                test "the field is hidden before an indication is chosen" {
                    let ctx = chosen NutritionCategory.TPN None

                    { ctx with Filter = { ctx.Filter with Indication = None } }
                    |> decide true
                    |> Expect.equal "hidden" Field.Hidden
                }

                test "an enteral feeding shows the choice until a dose type is chosen" {
                    chosen NutritionCategory.EnteralFeeding None
                    |> decide true
                    |> Expect.equal "choice" Field.Choice
                }

                test "an enteral feeding hides the field once a dose type is chosen" {
                    chosen NutritionCategory.EnteralFeeding (Some(Continuous ""))
                    |> decide true
                    |> Expect.equal "hidden" Field.Hidden
                }

                test "a TPN or lipid slot shows the descriptions, also with a dose type chosen" {
                    for category in [ NutritionCategory.TPN; NutritionCategory.Lipid ] do
                        for doseType in [ None; Some(Continuous "") ] do
                            chosen category doseType
                            |> decide false
                            |> Expect.equal "descriptions" Field.Descriptions
                }

                test "any other slot shows the choice after it offered more than one dose type" {
                    chosen NutritionCategory.EnteralSupplement (Some(Discontinuous ""))
                    |> decide true
                    |> Expect.equal "choice" Field.Choice
                }

                test "any other slot hides the field when it offered one dose type" {
                    chosen NutritionCategory.EnteralSupplement (Some(Discontinuous ""))
                    |> decide false
                    |> Expect.equal "hidden" Field.Hidden
                }
            ]
