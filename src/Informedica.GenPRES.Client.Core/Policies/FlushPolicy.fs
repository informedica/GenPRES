namespace Informedica.GenPRES.Client.Core.Policies


/// Decides the kind of a flush order: a continuous flush runs at a rate, a discontinuous flush is given in doses at a
/// frequency.
module FlushPolicy =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models


    /// The kind of a flush order.
    [<RequireQualifiedAccess>]
    type FlushKind =
        /// A flush that runs at a rate.
        | Continuous
        /// A flush that is given in doses at a frequency.
        | Discontinuous


    /// Returns the kind of flush of an order context; None when the order context is not a flush.
    let kind ctx =
        match OrderContext.nutritionCategory ctx with
        | Some NutritionCategory.ContinuousFlush -> Some FlushKind.Continuous
        | Some NutritionCategory.DiscontinuousFlush -> Some FlushKind.Discontinuous
        | _ -> None
