namespace Informedica.GenPRES.Client.Core.Policies


/// Decides whether a nutrition slot shows the dose type field, and in which form.
module DoseTypeFieldPolicy =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models


    /// How a nutrition slot shows the dose type field.
    [<RequireQualifiedAccess>]
    type Field =
        /// The field is not shown.
        | Hidden
        /// The field lists the descriptions of the dose types, with the same control as the composition.
        | Descriptions
        /// The field lets the user choose a dose type from a select.
        | Choice


    /// Decides the dose type field of an order context. The field shows once a composition and an indication are
    /// chosen. A TPN or lipid slot always shows the descriptions. An enteral feeding shows the choice only until a
    /// dose type is chosen. Any other slot shows the choice when hadChoice is true: the slot offered more than one
    /// dose type since the composition or the indication last changed.
    let decide hadChoice (ctx: OrderContext) =
        let category = ctx |> OrderContext.nutritionCategory

        if ctx.Filter.Generic.IsNone || ctx.Filter.Indication.IsNone then
            Field.Hidden
        else
            match category with
            | Some NutritionCategory.EnteralFeeding when ctx.Filter.DoseType.IsSome -> Field.Hidden
            | Some NutritionCategory.TPN
            | Some NutritionCategory.Lipid -> Field.Descriptions
            | _ when hadChoice -> Field.Choice
            | _ -> Field.Hidden
