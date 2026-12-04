namespace Informedica.GenPRES.Client.Core.Policies


/// Decides the parts of the nutrition page, each with a summary bar of its own, the nutrition categories each part
/// shows, and whether a parenteral slot shows the total volume of its order.
module NutritionPartPolicy =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models


    /// A part of the nutrition page with a summary bar of its own.
    [<RequireQualifiedAccess>]
    type NutritionPart =
        /// The enteral feedings and supplements
        | Enteral
        /// The continuous and discontinuous flushes of the lines
        | Lines
        /// The total parenteral nutrition
        | TPN
        /// The lipids
        | Lipid
        /// The electrolytes and glucose
        | ElectrolyteGlucose


    /// The parts in the order of the nutrition page.
    let all =
        [
            NutritionPart.Enteral
            NutritionPart.Lines
            NutritionPart.TPN
            NutritionPart.Lipid
            NutritionPart.ElectrolyteGlucose
        ]


    /// Returns the part that shows the orders of a nutrition category.
    let ofCategory category =
        match category with
        | NutritionCategory.EnteralFeeding
        | NutritionCategory.EnteralSupplement -> NutritionPart.Enteral
        | NutritionCategory.ContinuousFlush
        | NutritionCategory.DiscontinuousFlush -> NutritionPart.Lines
        | NutritionCategory.TPN -> NutritionPart.TPN
        | NutritionCategory.Lipid -> NutritionPart.Lipid
        | NutritionCategory.ElectrolyteGlucose -> NutritionPart.ElectrolyteGlucose


    /// Returns whether an order context is a nutrition order that the part shows; false for a medication.
    let holds part ctx =
        ctx
        |> OrderContext.nutritionCategory
        |> Option.map ofCategory
        |> Option.contains part


    /// Returns whether a parenteral slot shows the total volume of its order. An order with a single component shows
    /// no total volume, because the total repeats the quantity of that component. A TPN keeps the total volume for
    /// its intake slider, and a slot without an order shows it.
    let showsTotalVolume (order: Order option) ctx =
        ctx |> holds NutritionPart.TPN
        || order
           |> Option.forall (fun ord -> ord.Orderable.Components |> Array.length <> 1)
