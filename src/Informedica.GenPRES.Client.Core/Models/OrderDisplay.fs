namespace Informedica.GenPRES.Client.Core.Models

/// An order with the component and the item a page step works on.
type OrderLoader =
    {
        Component: string option
        Item: string option
        Order: Informedica.GenPRES.Shared.Types.Order
    }


/// Creates an OrderLoader from a component, an item and an order.
module OrderLoader =

    let create cmp itm o =
        {
            Component = cmp
            Item = itm
            Order = o
        }


/// Renders order values as text and tells whether an order variable or an order is solved.
module OrderDisplay =

    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types


    /// Renders the values or the range of a variable, or of the variables of one component, as text with the unit.
    module Variable =

        /// Renders a variable as its single value, or as its range, with the unit and precision prec. The values are
        /// numbers in the language lang.
        /// Returns an empty string for a variable without values and without a minimum and maximum.
        let renderValue lang prec (var: Variable) =
            let render pick (vu: ValueUnit) = vu.Value |> pick |> snd |> NumberText.ofDecimal lang prec

            match var.Min, var.Max, var.Vals with
            | _, _, Some vals when vals.Value.Length = 1 -> $"%s{vals |> render Array.head} %s{vals.Unit}"
            | _, _, Some vals when vals.Value.Length > 1 ->
                $"%s{vals |> render (Array.minBy snd)} - %s{vals |> render (Array.maxBy snd)} %s{vals.Unit}"
            | Some min, Some max, _ ->
                $"%s{min |> render (Array.minBy snd)} - %s{max |> render (Array.maxBy snd)} %s{min.Unit}"
            | _ -> ""


        /// <summary>Renders the variables of the items of one component as one string, grouped by unit.</summary>
        /// <param name="lang">The language of the numbers.</param>
        /// <param name="prec">The precision.</param>
        /// <param name="vars">The variables, one per item.</param>
        let renderValues lang prec (vars: Variable[]) =
            // Splits a rendered variable into its value and its unit. The unit is the last token,
            // because a unit never contains a space.
            let split s =
                let tokens = s |> String.split " " |> Array.filter String.notEmpty

                {|
                    Value = tokens |> Array.truncate (tokens.Length - 1) |> String.concat ""
                    Unit = tokens |> Array.tryLast |> Option.defaultValue ""
                |}

            vars
            |> Array.map (renderValue lang prec)
            |> Array.filter String.notEmpty
            |> Array.map split
            |> Array.groupBy _.Unit
            |> Array.map (fun (unit, items) ->
                let values = items |> Array.map _.Value
                // A value can be a range, such as 10-20; a spaced separator keeps the ranges apart.
                let sep =
                    if values |> Array.exists (String.contains "-") then
                        " / "
                    else
                        "/"

                $"%s{values |> String.concat sep} %s{unit}"
            )
            |> String.concat ", "


    /// Tells whether an order variable has a single value or a range or list to navigate, and renders the first value
    /// with the unit.
    module OrderVariable =

        let isSolved (ovar: OrderVariable) =
            ovar.Variable.Vals
            |> Option.map (_.Value >> Array.length >> ((=) 1))
            |> Option.defaultValue false


        /// Whether the variable has no values and no maximum, as a quantity of a continuous order has before its run
        /// time is set.
        let isOpen (ovar: OrderVariable) = ovar.Variable.Vals.IsNone && ovar.Variable.Max.IsNone


        /// Whether the variable has at least one value, or a range to show when it has no values.
        let hasValsOrRange (ovar: OrderVariable) =
            match ovar.Variable.Vals with
            | Some vu -> vu.Value |> Array.isEmpty |> not
            | None -> ovar.Variable.Min.IsSome && ovar.Variable.Max.IsSome


        /// Whether the order variable still has to be chosen: it has no single value, but several values or a range.
        let hasToBeChosen ovar = ovar |> isSolved |> not && ovar |> hasValsOrRange


        let isNavigable (ovar: OrderVariable) =
            if ovar |> isSolved then
                false
            else
                // An order variable with an increment always has a minimum, because every order variable
                // is positive and a minimum is a multiple of the increment.
                (ovar.Variable.Max.IsSome && ovar.DefinedConstraints.Incr.IsSome)
                || ovar.Variable.Vals
                   |> Option.map (_.Value >> Array.length >> (fun c -> c > 1))
                   |> Option.defaultValue false


        /// Returns the precision to show the values and the range of an order variable with: all decimals (-1) when
        /// the order variable has an increment with at most six decimals, because the solver keeps its values, its
        /// minimum and its maximum on a multiple of the increment. Otherwise three significant digits: without an
        /// increment, and for an increment such as 1/3, which has no short decimal form and neither have its
        /// multiples.
        let precision (ovar: OrderVariable) =
            let isShort (d: decimal) = round (d * 1000000m) = d * 1000000m

            match [ ovar.DefinedConstraints.Incr; ovar.Variable.Incr ] |> List.tryPick id with
            | Some incr when incr.Value |> Array.forall (snd >> isShort) -> -1
            | _ -> 3


        /// Returns the values of an order variable as keys and texts, each number written by format with the unit.
        /// Returns an empty array without values.
        let valueTextsWith format (ovar: OrderVariable) =
            ovar.Variable.Vals
            |> Option.map (fun v -> v.Value |> Array.map (fun (s, d) -> s, $"%s{d |> format} %s{v.Unit}"))
            |> Option.defaultValue [||]


        /// Returns the values of an order variable as keys and texts, or the range with the key "range" when it has
        /// no values, with precision prec. The numbers are in the language lang. Empty without values and range.
        let valueTexts lang prec (ovar: OrderVariable) =
            match ovar.Variable.Vals with
            | Some _ -> ovar |> valueTextsWith (NumberText.ofDecimal lang prec)
            | None ->
                match ovar.Variable |> Variable.renderValue lang prec with
                | "" -> [||]
                | s -> [| "range", s |]


        /// Returns the label of a field: the name with the unit of the values of the order variable, or the name alone
        /// when the order variable has no values.
        let label name (ovar: OrderVariable) =
            ovar.Variable.Vals
            |> Option.map (fun v -> $"%s{name} (%s{v.Unit})")
            |> Option.defaultValue name


        /// Returns the value texts of an order variable with the precision of the order variable: all decimals with
        /// an increment, three significant digits without one.
        let valueTextsByIncrement lang (ovar: OrderVariable) = ovar |> valueTexts lang (ovar |> precision)


        /// Renders the first value of an order variable with its unit, as a number in the language lang with
        /// precision prec. Returns an empty string for an order variable without values.
        let displayString lang prec (ovar: OrderVariable) =
            ovar.Variable.Vals
            |> Option.bind (fun v ->
                v.Value
                |> Array.tryHead
                |> Option.map (fun (_, d) -> $"%s{d |> NumberText.ofDecimal lang prec} %s{v.Unit}")
            )
            |> Option.defaultValue ""


    /// Returns the value texts xs as a field shows them when it cannot open, with selected the key of the
    /// selected value. A text that occurs more than once is shown once. Several values with none selected are
    /// shown as one range from the first text to the last, because a field that cannot open would show them blank.
    let fixedTexts selected (xs: (string * string)[]) =
        let xs = xs |> Array.distinctBy snd

        if xs |> Array.length > 1 && selected |> Option.isNone then
            [| "fixed", $"%s{xs |> Array.head |> snd} – %s{xs |> Array.last |> snd}" |]
        else
            xs


    /// Tells whether an order is solved: each quantity, the rate and the frequency the order has holds a single
    /// value. A continuous order needs its rate solved. Its quantities are rate times run time, and a quantity
    /// whose run time is not set has no values and no maximum; such a quantity also counts as solved.
    let isSolved (ord: Order) =
        let quantities =
            [
                yield! ord.Orderable.Components |> Array.map _.OrderableQuantity
                ord.Orderable.OrderableQuantity
                ord.Orderable.Dose.Quantity
            ]

        if ord.Schedule.IsContinuous then
            ord.Orderable.Dose.Rate |> OrderVariable.isSolved
            && quantities
               |> List.forall (fun q -> q |> OrderVariable.isSolved || q |> OrderVariable.isOpen)
        else
            [
                yield! quantities

                if ord.Schedule.IsOnceTimed || ord.Schedule.IsTimed then
                    ord.Orderable.Dose.Rate

                if ord.Schedule.IsDiscontinuous || ord.Schedule.IsTimed then
                    ord.Schedule.Frequency
            ]
            |> List.forall OrderVariable.isSolved


    /// Tells whether the preparation of an order is solved: the concentration of every item in its component
    /// has a single value, and the orderable quantity of every component has a single value. An additional
    /// item, such as an excipient, is left out, because its concentration can differ between products with the
    /// same strength. A component quantity without values and without a maximum, as a continuous order has
    /// before its run time is set, counts as solved.
    let isPreparationSolved (ord: Order) =
        let isSolvedItem (itm: Item) =
            itm.IsAdditional || itm.ComponentConcentration |> OrderVariable.isSolved

        let isSolvedComponent (cmp: Component) =
            (cmp.OrderableQuantity |> OrderVariable.isSolved
             || cmp.OrderableQuantity |> OrderVariable.isOpen)
            && cmp.Items |> Array.forall isSolvedItem

        ord.Orderable.Components |> Array.forall isSolvedComponent


    /// Whether the order is continuous and the dose rate of an item still has to be chosen. Only a continuous order
    /// lets the user choose the dose rate of an item. The adjusted dose rate is chosen together with the dose rate,
    /// because the patient has a single weight and body surface area.
    let hasItemDoseRateToChoose (ord: Order) =
        ord.Schedule.IsContinuous
        && ord.Orderable.Components
           |> Array.collect _.Items
           |> Array.exists (fun itm -> itm.Dose.Rate |> OrderVariable.hasToBeChosen)


    /// Turns a single value per hour into the value per day: 24 times the value, with uur or hour in the unit
    /// replaced by dag or day. Returns None for a range, for several values and for a unit not per hour.
    let perDay (vu: ValueUnit) =
        let unit =
            [ "/uur", "/dag"; "/hour", "/day" ]
            |> List.tryFind (fun (hour, _) -> vu.Unit.EndsWith hour)
            |> Option.map (fun (hour, day) -> vu.Unit.Substring(0, vu.Unit.Length - hour.Length) + day)

        match vu.Value, unit with
        | [| (_, v) |], Some unit ->
            let day = v * 24m

            Some
                { vu with
                    Value = [| string day, day |]
                    Unit = unit
                }
        | _ -> None
