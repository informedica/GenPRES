namespace Informedica.GenPRES.Client.Core.Policies

/// Decides what the TPN intake slider shows, and when the nutrition slot sets the dose of a composed TPN to 100% of the
/// orderable quantity.
module IntakePolicy =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Client.Core.Models


    /// What the slot does with the order that arrived.
    [<RequireQualifiedAccess>]
    type Start =
        /// The TPN is not composed: forget the order the move was sent for.
        | Clear
        /// Send the move to 100%, and remember the order it was sent for.
        | Send of sentFor: (string * decimal option[])
        /// Nothing to send.
        | Wait


    /// Returns the value of an order variable that has a single value, else None.
    let singleValue (ovar: OrderVariable) =
        ovar.Variable.Vals
        |> Option.bind (fun vu ->
            match vu.Value with
            | [| _, d |] -> Some d
            | _ -> None
        )


    /// Returns the single value of each component orderable quantity of an order, or None per component.
    let composition (ord: Order) =
        ord.Orderable.Components |> Array.map (_.OrderableQuantity >> singleValue)


    /// Whether every component quantity of an order has a single value, meaning the composition is set.
    let isComposed (ord: Order) = ord |> composition |> Array.forall Option.isSome


    /// Returns the dose quantity as a percentage of the orderable quantity, when both have a single value
    /// and the orderable quantity is positive.
    let doseShare (ord: Order) =
        match ord.Orderable.Dose.Quantity |> singleValue, ord.Orderable.OrderableQuantity |> singleValue with
        | Some dose, Some total when total > 0m -> Some(dose / total * 100m)
        | _ -> None


    /// Whether the intake slider can set the dose: the order is composed and its dose count has a single
    /// value.
    let canSetDoseQuantityPerc (ord: Order) =
        ord |> isComposed && ord.Orderable.DoseCount |> singleValue |> Option.isSome


    /// Whether the composition is locked because the dose is less than 100% of the orderable quantity.
    let isCompositionLocked (ord: Order) = ord |> doseShare |> Option.exists (fun share -> share < 100m)


    /// Decides what the slot does with an arriving TPN order, given the order and composition the move to
    /// 100% was last sent for. The move is sent once per order and composition: a move the server cannot
    /// make returns the order unchanged, and sending it again would loop.
    let start (sentFor: (string * decimal option[]) option) (ord: Order) =
        let key = ord.Id, ord |> composition

        if ord |> isComposed |> not then
            Start.Clear
        elif ord.Orderable.DoseCount |> singleValue |> Option.isSome || sentFor = Some key then
            Start.Wait
        else
            Start.Send key


    /// The direction in which the dose of an order is corrected to bring the volume within the volume norm.
    [<RequireQualifiedAccess>]
    type VolumeCorrection =
        /// The volume is below the minimum of the norm.
        | Raise
        /// The volume is above the maximum of the norm.
        | Lower


    /// The lowest dose share the intake slider sets, as a percentage of the orderable quantity.
    let lowestDoseShare = 10m


    /// Returns the direction of the correction, the slot whose order is corrected and that order, when the volume
    /// total is above its norm or a remaining volume is left within the norm, and the dose of a parenteral nutrition
    /// order can go that way. Each slot is given with the parenteral nutrition order it shows. An order can be
    /// raised when its dose is less than the whole orderable quantity, and lowered when its dose share is above the
    /// lowest share. Returns None for a volume within the norm, and when the intake slider can set the dose of no
    /// such order.
    let volumeCorrection (totals: Totals) (remaining: TotalNorm option) (slotOrders: (string * Order) list) =
        let direction =
            match totals |> TotalsDisplay.volumeIsAboveNorm, remaining with
            | true, _ -> Some VolumeCorrection.Lower
            | false, Some _ -> Some VolumeCorrection.Raise
            | false, None -> None

        let hasRoom direction ord =
            match direction, ord |> doseShare with
            | VolumeCorrection.Raise, Some share -> share < 100m
            | VolumeCorrection.Lower, Some share -> share > lowestDoseShare
            | _, None -> false

        direction
        |> Option.bind (fun direction ->
            slotOrders
            |> List.tryFind (fun (_, ord) -> ord |> canSetDoseQuantityPerc && ord |> hasRoom direction)
            |> Option.map (fun (slotId, ord) -> direction, slotId, ord)
        )


    /// Returns the order contexts without the contexts that hold the order: the other orders a volume correction
    /// of the order is calculated with.
    let contextsWithout (ord: Order) (contexts: OrderContext[]) =
        contexts
        |> Array.filter (fun ctx -> ctx.Scenarios |> Array.exists (fun sc -> sc.Order.Id = ord.Id) |> not)
