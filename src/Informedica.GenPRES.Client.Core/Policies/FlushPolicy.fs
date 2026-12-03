namespace Informedica.GenPRES.Client.Core.Policies


/// Decides the kind of a flush order and the order variables that describe it: a continuous flush runs at a rate, a
/// discontinuous flush is given in doses at a frequency.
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


    /// Returns the order variables that describe a flush of the kind: the rate of a continuous flush, or the
    /// frequency and the dose quantity of a discontinuous flush, then the adjusted dose per time.
    let summaryVariables kind (ord: Order) =
        match kind with
        | FlushKind.Continuous -> [| ord.Orderable.Dose.Rate; ord.Orderable.Dose.PerTimeAdjust |]
        | FlushKind.Discontinuous ->
            [|
                ord.Schedule.Frequency
                ord.Orderable.Dose.Quantity
                ord.Orderable.Dose.PerTimeAdjust
            |]
