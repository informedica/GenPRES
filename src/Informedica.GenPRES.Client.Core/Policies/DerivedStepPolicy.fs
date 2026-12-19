namespace Informedica.GenPRES.Client.Core.Policies


/// Decides how a value that follows from the orderable dose is stepped. An item dose or the administration time has no
/// step command of its own, so a step of the orderable dose quantity or dose rate changes it. For an order with several
/// components the preparation stays the same, because such a step never changes the orderable quantity of a component.
module DerivedStepPolicy =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Client.Core.Models


    /// How the derived value changes when the stepped orderable dose changes.
    [<RequireQualifiedAccess>]
    type Relation =
        /// The derived value changes by the same factor, as an item dose does.
        | Proportional
        /// The derived value changes by the inverse factor, as the administration time does with the dose rate.
        | Inverse


    /// A value and the orderable dose that is stepped to change it.
    type Step =
        {
            /// The field of the orderable dose that is stepped.
            Field: QuantityModePolicy.Field
            /// The value of the orderable dose before the step.
            Stepped: decimal
            /// The value that follows, before the step.
            Derived: decimal
            /// The unit of the value that follows.
            Unit: string
            /// How the value follows.
            Relation: Relation
            /// The number of significant digits the value that follows is written with.
            Precision: int
        }


    /// Returns the step when the orderable dose can be stepped and both values are a single value above zero.
    let create ord field stepped relation precision (derived: OrderVariable) =
        let positive ovar =
            ovar |> IntakePolicy.singleValue |> Option.filter (fun v -> v > 0m)

        match
            QuantityModePolicy.decideFor field ord stepped, positive stepped, positive derived, derived.Variable.Vals
        with
        | QuantityModePolicy.Mode.Stepable, Some s, Some d, Some vu ->
            Some
                {
                    Field = field
                    Stepped = s
                    Derived = d
                    Unit = vu.Unit
                    Relation = relation
                    Precision = precision
                }
        | _ -> None


    /// Returns the step of a dose of an item: through the dose rate for a continuous order, otherwise through the
    /// orderable dose quantity. The dose is written with three significant digits. None when the order cannot be
    /// stepped.
    let ofItemDose (ord: Order) dose =
        let field, stepped =
            if ord.Schedule.IsContinuous then
                QuantityModePolicy.Field.DoseRate, ord.Orderable.Dose.Rate
            else
                QuantityModePolicy.Field.DoseQuantity, ord.Orderable.Dose.Quantity

        dose |> create ord field stepped Relation.Proportional 3


    /// Returns the step of the administration time, through the dose rate. The time is written with two significant
    /// digits. None when the schedule has no administration time or the order cannot be stepped.
    let ofTime (ord: Order) =
        if ord.Schedule.IsTimed || ord.Schedule.IsOnceTimed then
            ord.Schedule.Time
            |> create ord QuantityModePolicy.Field.DoseRate ord.Orderable.Dose.Rate Relation.Inverse 2
        else
            None


    /// Returns the derived value when the stepped orderable dose gets the value next.
    let valueAt next step =
        match step.Relation with
        | Relation.Proportional -> step.Derived * next / step.Stepped
        | Relation.Inverse -> step.Derived * step.Stepped / next


    /// Returns the text of the derived value when the stepped orderable dose gets the value next: the number with
    /// the precision of the step in the language lang, followed by the unit.
    let textAt lang next step =
        $"%s{step |> valueAt next |> NumberText.ofDecimal lang step.Precision} %s{step.Unit}"


    /// Returns the step function of the buttons of the derived value, from the step function stepDose of the orderable
    /// dose. The new function takes the small and the large clicks, applies them to the orderable dose, in the opposite
    /// direction for an inverse relation, and returns the key of the orderable dose with the text of the derived value
    /// in the language lang.
    let stepOf lang step (stepDose: int * int -> string * string) =
        let sign =
            match step.Relation with
            | Relation.Proportional -> 1
            | Relation.Inverse -> -1

        fun (small, large) ->
            let key, _ = stepDose (sign * small, sign * large)
            key, step |> textAt lang (decimal key)
