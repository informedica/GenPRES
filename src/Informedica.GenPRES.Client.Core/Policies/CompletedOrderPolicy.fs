namespace Informedica.GenPRES.Client.Core.Policies


/// Decides whether a nutrition order is completed, so that it can be prescribed with the other completed orders, and
/// when the notice that counts the completed orders shows.
module CompletedOrderPolicy =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Client.Core.Models


    /// Whether the order context holds a single scenario whose order is solved: the frequency, the dose and the
    /// other values of the order each have a single value, and so has the preparation, because the order plan
    /// cannot change the preparation.
    let isSolved (ctx: OrderContext) =
        ctx
        |> OrderContext.contribution
        |> Option.exists (fun sc -> OrderDisplay.isSolved sc.Order && OrderDisplay.isPreparationSolved sc.Order)


    /// Whether a main order and its linked orders turned on are completed: every one of them is solved.
    let isCompleted (main: OrderContext) (linked: OrderContext[]) = main |> isSolved && linked |> Array.forall isSolved


    /// Whether the notice of the completed orders shows: at least one slot is completed.
    let shows (completed: string list) = completed |> List.isEmpty |> not
