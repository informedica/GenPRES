namespace Informedica.GenPRES.Client.Core.Policies

/// Decides when the dose dialog asks for an argumentation of a dose that the rules mark.
module ArgumentationPolicy =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Shared.Api


    /// Returns all order variables of an order, with those of the schedule, the orderable, each component
    /// and each item, including their doses.
    let variables (ord: Order) : OrderVariable list =
        let dose (d: Dose) =
            [
                d.Quantity
                d.PerTime
                d.Rate
                d.Total
                d.QuantityAdjust
                d.PerTimeAdjust
                d.RateAdjust
                d.TotalAdjust
            ]

        let item (i: Item) =
            [
                i.ComponentQuantity
                i.OrderableQuantity
                i.ComponentConcentration
                i.OrderableConcentration
            ]
            @ dose i.Dose

        let comp (c: Component) =
            [
                c.ComponentQuantity
                c.OrderableQuantity
                c.OrderableCount
                c.OrderQuantity
                c.OrderCount
                c.OrderableConcentration
            ]
            @ dose c.Dose
            @ (c.Items |> Array.toList |> List.collect item)

        let orb = ord.Orderable

        [ ord.Adjust; ord.Duration; ord.Schedule.Frequency; ord.Schedule.Time ]
        @ [ orb.OrderableQuantity; orb.OrderQuantity; orb.OrderCount; orb.DoseCount ]
        @ dose orb.Dose
        @ (orb.Components |> Array.toList |> List.collect comp)


    /// Whether the rules mark any variable of the order.
    let marked (ord: Order) =
        variables ord
        |> List.exists (SeverityReasonPolicy.ofOrderVariable >> Option.isSome)


    /// Whether the dialog asks for an argumentation: when the context has one scenario whose order the
    /// rules mark, or when a text is already written.
    let wanted (ctx: OrderContext) =
        ctx.Argumentation.IsSome
        || (ctx |> OrderContext.contribution |> Option.exists (fun sc -> marked sc.Order))


    /// The maximum length of an argumentation text. It equals the server limit, so the server never
    /// refuses a text the client accepts.
    let maxLength = OrderContext.Argumentation.maxLength


    /// The text trimmed and cut to the maximum length; None when empty.
    let normalise = OrderContext.Argumentation.normalise
