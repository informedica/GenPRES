namespace Informedica.GenPRES.Client.Core.Policies

/// Decides which arrow pair and net click count a quantity field sends for the step clicks, and which arrow pair is
/// inactive. The clicks add up to one net count, which the field sends as one command, so no click is lost while the
/// field waits for its own request. Also predicts the value a step shows, and counts the steps that fit below a
/// ceiling.
module StepPolicy =

    open Informedica.GenPRES.Client.Core.Models

    open System
    open Informedica.GenPRES.Shared.Types


    /// The arrows of a field: the inner pair steps by the increment, the outer pair by the larger
    /// step.
    [<RequireQualifiedAccess>]
    type Pair =
        | Inner
        | Outer


    /// The pair and the net count the field sends for its clicks: positive up, negative down; None
    /// when the clicks cancel out.
    let net (inner: int) (outer: int) =
        match inner, outer with
        | 0, 0 -> None
        | n, 0 -> Some(Pair.Inner, n)
        | 0, n -> Some(Pair.Outer, n)
        // Both pairs cannot have clicks, because one pair is inactive while the other has clicks.
        | _ -> None


    /// Whether the pair is inactive: while the other pair has clicks.
    let rests (pair: Pair) (inner: int) (outer: int) =
        match pair with
        | Pair.Inner -> outer <> 0
        | Pair.Outer -> inner <> 0


    /// Returns the value of the first key and value pair of a value unit, or None when it has no values.
    let firstValue (vu: ValueUnit) = vu.Value |> Array.tryHead |> Option.map snd


    /// Returns the defined increment of an order variable, the small step: the increment of the defined constraints,
    /// or else the increment of the variable.
    let definedIncrement (ovar: OrderVariable) =
        [ ovar.DefinedConstraints.Incr; ovar.Variable.Incr ]
        |> List.tryPick (Option.bind firstValue)


    /// Returns the large step of an order variable as its buttons show it, in the language lang with all decimals: the
    /// large increment of the server, or the defined increment when the server sends none.
    let largeStepText lang (ovar: OrderVariable) =
        ovar.LargeIncr
        |> Option.bind firstValue
        |> Option.orElse (definedIncrement ovar)
        |> Option.map (NumberText.exact lang)


    /// Whether the large step of an order variable differs from its small step: the large increment of the server,
    /// when it sends one, against the defined increment.
    let hasLargeStep (ovar: OrderVariable) =
        match ovar.LargeIncr |> Option.bind firstValue, definedIncrement ovar with
        | Some large, Some small -> large <> small
        | Some _, None -> true
        | None, _ -> false


    /// Builds the step function of a solved order variable. It takes the net clicks of the small step (the
    /// defined increment) and of the large step (LargeIncr), and returns the key and label of the predicted
    /// value. Like the server step, the prediction is not bounded by the defined range, which would make it
    /// lower than the server answer. Only the ceiling, which the solver enforces, and a floor of one
    /// increment apply. A large step moves to the next multiple of the large increment, as the server step
    /// does. Returns None without a current value or a positive defined increment.
    let stepTo ceiling format (ovar: OrderVariable) =
        match ovar.Variable.Vals, definedIncrement ovar with
        | Some vals, Some smallIncr when smallIncr > 0M ->
            match firstValue vals with
            | Some cur ->
                let unit = vals.Unit

                // The large step uses LargeIncr, or the defined increment when the server sends none.
                let largeIncr = ovar.LargeIncr |> Option.bind firstValue |> Option.defaultValue smallIncr

                // The server step has no upper bound, so only the ceiling and a floor of one increment
                // apply. The server enforces both; the floor keeps the value above zero.
                let applyBounds v =
                    let v = ceiling |> Option.map (min v) |> Option.defaultValue v
                    max v smallIncr

                // Like the server step, a large step moves to the next multiple of the large increment in its
                // direction, so that a value off those multiples, such as the floor, comes back onto them.
                let snap largeDelta =
                    let r = Math.Round(cur / largeIncr, 10)
                    let k = if largeDelta > 0 then Math.Floor r else Math.Ceiling r
                    (k + decimal largeDelta) * largeIncr

                (fun (smallDelta, largeDelta) ->
                    let start = if largeDelta = 0 then cur else snap largeDelta

                    // The server sends each value as a decimal converted from a float, so the value has about
                    // 15 significant digits. Adding the increments to the current value can then give noise,
                    // such as 0.2499999999999998 for 0.25. Rounding to 10 decimals removes the noise.
                    let next =
                        start + decimal smallDelta * smallIncr
                        |> applyBounds
                        |> fun v -> Math.Round(v, 10)

                    string next, $"%s{format next} %s{unit}"
                )
                |> Some
            | None -> None
        | _ -> None


    /// Builds the step function of a solved order variable as stepTo does, without a ceiling.
    let step format ovar = stepTo None format ovar


    /// Returns the ceiling of the orderable dose quantity: the largest prepared orderable quantity when the
    /// orderable has more than one component, because the components cannot grow with the dose. Returns
    /// None for a single component, whose orderable quantity follows the dose, or without a quantity.
    let doseQuantityCeiling (ord: Order) =
        if ord.Orderable.Components |> Array.length > 1 then
            ord.Orderable.OrderableQuantity.Variable.Vals
            |> Option.bind (fun vu ->
                if vu.Value |> Array.isEmpty then
                    None
                else
                    vu.Value |> Array.map snd |> Array.max |> Some
            )
        else
            None


    /// Counts the defined-increment steps that fit below the ceiling. An increase capped at this count
    /// does not pass the ceiling, which the solver would reject by reverting the value. Returns 0 at the
    /// maximum, and None without a ceiling or a positive increment.
    let stepsToCeiling ceiling (ovar: OrderVariable) =
        match ceiling, ovar.Variable.Vals |> Option.bind firstValue, definedIncrement ovar with
        | Some ceil, Some cur, Some i when i > 0M -> Math.Floor((ceil - cur) / i) |> int |> max 0 |> Some
        | _ -> None


    /// Counts the large steps that fit below the ceiling, of LargeIncr or of the defined increment when the
    /// server sends none. A large step moves to the next multiple of the large increment, so the count is
    /// the number of multiples above the current value and at or below the ceiling, at least 0. Returns
    /// None without a ceiling, a current value or a positive increment.
    let largeStepsToCeiling ceiling (ovar: OrderVariable) =
        let largeIncr =
            ovar.LargeIncr
            |> Option.bind firstValue
            |> Option.orElse (definedIncrement ovar)

        // Rounding to 10 decimals removes the float noise of the server value, as in stepTo. The types are
        // given because Fable cannot infer that the division is on decimals.
        let multiples (v: decimal) (i: decimal) = Math.Floor(Math.Round(v / i, 10))

        match ceiling, ovar.Variable.Vals |> Option.bind firstValue, largeIncr with
        | Some ceil, Some cur, Some i when i > 0M -> multiples ceil i - multiples cur i |> int |> max 0 |> Some
        | _ -> None
