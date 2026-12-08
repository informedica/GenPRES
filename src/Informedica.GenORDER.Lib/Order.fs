namespace Informedica.GenOrder.Lib


/// Creates, solves, checks and prints an order: an orderable given on a schedule by a route, with a start date and an
/// optional stop date.
module Order =


    open System
    open System.Collections.Generic
    open Informedica.Utils.Lib.BCL
    open Informedica.Utils.Lib
    open Informedica.GenUnits.Lib
    open WrappedString


    module Mapping = EquationMapping
    module Increment = Informedica.GenSolver.Lib.Variable.ValueRange.Increment


    /// The maximum number of values a pruned variable keeps, per schedule. The Max caps apply with
    /// useMaxNumberOfValues.
    type ValueCaps =
        {
            /// Continuous order.
            Continuous: int
            /// Continuous order with useMaxNumberOfValues.
            ContinuousMax: int
            /// Once or discontinuous order.
            Discontinuous: int
            /// Once or discontinuous order with useMaxNumberOfValues and a single component.
            DiscontinuousMaxSingle: int
            /// Once or discontinuous order with useMaxNumberOfValues and more than one component.
            DiscontinuousMaxMultiple: int
            /// Timed order with at most two components.
            TimedFew: int
            /// Timed order with at most two components and useMaxNumberOfValues.
            TimedMaxFew: int
            /// Timed order with more than two components, with or without useMaxNumberOfValues.
            TimedMany: int
        }


    /// Creates, changes, checks and prints an orderable, which holds the components, the quantities and the dose of
    /// what is ordered.
    [<RequireQualifiedAccess>]
    module Orderable =


        open Informedica.GenSolver.Lib


        type Name = Types.Name


        /// Creates a dose from its quantity, per time, rate and total variables, plain and adjusted, and applies
        /// constraints to and checks the dose variables.
        module Dose =

            module Quantity = OrderVariable.Quantity
            module PerTime = OrderVariable.PerTime
            module Rate = OrderVariable.Rate
            module Total = OrderVariable.Total
            module QuantityAdjust = OrderVariable.QuantityAdjust
            module PerTimeAdjust = OrderVariable.PerTimeAdjust
            module RateAdjust = OrderVariable.RateAdjust
            module TotalAdjust = OrderVariable.TotalAdjust
            module Literals = EquationMapping.Literals

            /// Apply f to a Dose
            let apply f (dos: Dose) = f dos


            /// Utility method to facilitate type inference
            let inf = apply id


            /// <summary>Creates a dose from its order variables.</summary>
            /// <param name="qty">The quantity of the dose</param>
            /// <param name="ptm">The per time of the dose</param>
            /// <param name="rte">The rate of the dose</param>
            /// <param name="tot">The total of the dose</param>
            /// <param name="qty_adj">The quantity adjust of the dose</param>
            /// <param name="ptm_adj">The per time adjust of the dose</param>
            /// <param name="rte_adj">The rate adjust of the dose</param>
            /// <param name="tot_adj">The total adjust of the dose</param>
            let create qty ptm rte tot qty_adj ptm_adj rte_adj tot_adj =
                {
                    Quantity = qty
                    PerTime = ptm
                    Rate = rte
                    Total = tot
                    QuantityAdjust = qty_adj
                    PerTimeAdjust = ptm_adj
                    RateAdjust = rte_adj
                    TotalAdjust = tot_adj
                }


            /// <summary>Creates a dose named after n, with every order variable without a unit.</summary>
            /// <param name="n">The name of the dose</param>
            let createNew n =
                let un = Unit.NoUnit
                let n = n |> Name.add Literals.dos

                let qty = Quantity.create n un
                let ptm = PerTime.create n un un
                let rte = Rate.create n un un
                let tot = Total.create n un
                let qty_adj = QuantityAdjust.create n un un
                let rte_adj = RateAdjust.create n un un un
                let ptm_adj = PerTimeAdjust.create n un un un
                let tot_adj = TotalAdjust.create n un un

                create qty ptm rte tot qty_adj ptm_adj rte_adj tot_adj


            /// <summary>
            /// Return a Dose as a list of OrderVariables
            /// </summary>
            /// <param name="dos">The dose</param>
            let toOrdVars dos =
                let qty = (dos |> inf).Quantity |> Quantity.toOrdVar
                let ptm = dos.PerTime |> PerTime.toOrdVar
                let rte = dos.Rate |> Rate.toOrdVar
                let tot = dos.Total |> Total.toOrdVar
                let qty_adj = dos.QuantityAdjust |> QuantityAdjust.toOrdVar
                let ptm_adj = dos.PerTimeAdjust |> PerTimeAdjust.toOrdVar
                let rte_adj = dos.RateAdjust |> RateAdjust.toOrdVar
                let tot_adj = dos.TotalAdjust |> TotalAdjust.toOrdVar

                [ qty; ptm; rte; tot; qty_adj; ptm_adj; rte_adj; tot_adj ]


            /// The order variable of property p of a dose.
            let toOrdVar p (dos: Dose) =
                match p with
                | DoseProperty.Quantity -> dos.Quantity |> Quantity.toOrdVar
                | DoseProperty.QuantityAdjust -> dos.QuantityAdjust |> QuantityAdjust.toOrdVar
                | DoseProperty.PerTime -> dos.PerTime |> PerTime.toOrdVar
                | DoseProperty.PerTimeAdjust -> dos.PerTimeAdjust |> PerTimeAdjust.toOrdVar
                | DoseProperty.Rate -> dos.Rate |> Rate.toOrdVar
                | DoseProperty.RateAdjust -> dos.RateAdjust |> RateAdjust.toOrdVar
                | DoseProperty.Total -> dos.Total |> Total.toOrdVar
                | DoseProperty.TotalAdjust -> dos.TotalAdjust |> TotalAdjust.toOrdVar


            /// Whether the rules constrain a dose: one of its dose variables has defined constraints.
            let isConstrained dos = dos |> toOrdVars |> List.exists OrderVariable.hasConstraints


            /// <summary>
            /// Create a new Dose from a list of OrderVariables using
            /// an old Dose.
            /// </summary>
            /// <param name="ovars">The list of OrderVariables</param>
            /// <param name="dos">The old Dose</param>
            let fromOrdVars ovars dos =
                let qty = (dos |> inf).Quantity |> Quantity.fromOrdVar ovars
                let ptm = dos.PerTime |> PerTime.fromOrdVar ovars
                let rte = dos.Rate |> Rate.fromOrdVar ovars
                let tot = dos.Total |> Total.fromOrdVar ovars
                let qty_adj = dos.QuantityAdjust |> QuantityAdjust.fromOrdVar ovars
                let ptm_adj = dos.PerTimeAdjust |> PerTimeAdjust.fromOrdVar ovars
                let rte_adj = dos.RateAdjust |> RateAdjust.fromOrdVar ovars
                let tot_adj = dos.TotalAdjust |> TotalAdjust.fromOrdVar ovars

                create qty ptm rte tot qty_adj ptm_adj rte_adj tot_adj


            /// Whether the rate of a dose is a min, increment and max.
            let rateIsRange (dos: Dose) = (dos.Rate |> Rate.toOrdVar).Variable |> Variable.isMinIncrMax


            /// Whether the rate of a dose is a list of more than one value.
            let rateIsList (dos: Dose) = dos.Rate |> Rate.toOrdVar |> OrderVariable.hasValues


            /// <summary>
            /// Apply constraints to a Dose
            /// </summary>
            /// <param name="dos">The Dose</param>
            let applyConstraints dos =
                let qty = (dos |> inf).Quantity |> Quantity.applyConstraints
                let ptm = dos.PerTime |> PerTime.applyConstraints
                let rte = dos.Rate |> Rate.applyConstraints
                let tot = dos.Total |> Total.applyConstraints
                let qty_adj = dos.QuantityAdjust |> QuantityAdjust.applyConstraints
                let ptm_adj = dos.PerTimeAdjust |> PerTimeAdjust.applyConstraints
                let rte_adj = dos.RateAdjust |> RateAdjust.applyConstraints
                let tot_adj = dos.TotalAdjust |> TotalAdjust.applyConstraints

                create qty ptm rte tot qty_adj ptm_adj rte_adj tot_adj


            /// <summary>Applies only the max constraints to every variable of a dose.</summary>
            /// <param name="dos">The Dose</param>
            let applyOnlyMaxConstraints dos =
                let qty = (dos |> inf).Quantity |> Quantity.applyOnlyMaxConstraints
                let ptm = dos.PerTime |> PerTime.applyOnlyMaxConstraints
                let rte = dos.Rate |> Rate.applyOnlyMaxConstraints
                let tot = dos.Total |> Total.applyOnlyMaxConstraints
                let qty_adj = dos.QuantityAdjust |> QuantityAdjust.applyOnlyMaxConstraints
                let ptm_adj = dos.PerTimeAdjust |> PerTimeAdjust.applyOnlyMaxConstraints
                let rte_adj = dos.RateAdjust |> RateAdjust.applyOnlyMaxConstraints
                let tot_adj = dos.TotalAdjust |> TotalAdjust.applyOnlyMaxConstraints

                create qty ptm rte tot qty_adj ptm_adj rte_adj tot_adj


            let isWithinConstraints useCalc dos =
                dos |> toOrdVars |> List.forall (OrderVariable.isWithinConstraints useCalc)


            /// <summary>Restricts every variable of a dose to values above zero.</summary>
            /// <param name="dos">The Dose</param>
            let setToNonZeroPositive dos =
                let qty = (dos |> inf).Quantity |> Quantity.setToNonZeroPositive
                let ptm = dos.PerTime |> PerTime.setToNonZeroPositive
                let rte = dos.Rate |> Rate.setToNonZeroPositive
                let tot = dos.Total |> Total.setToNonZeroPositive
                let qty_adj = dos.QuantityAdjust |> QuantityAdjust.setToNonZeroPositive
                let ptm_adj = dos.PerTimeAdjust |> PerTimeAdjust.setToNonZeroPositive
                let rte_adj = dos.RateAdjust |> RateAdjust.setToNonZeroPositive
                let tot_adj = dos.TotalAdjust |> TotalAdjust.setToNonZeroPositive

                create qty ptm rte tot qty_adj ptm_adj rte_adj tot_adj


            /// <summary>
            /// Apply only max quantity constraints to a Dose
            /// </summary>
            let applyQuantityMaxConstraints dos =
                { (dos |> inf) with
                    Quantity = dos.Quantity |> Quantity.applyOnlyMaxConstraints
                    QuantityAdjust = dos.QuantityAdjust |> QuantityAdjust.applyOnlyMaxConstraints
                }


            /// <summary>
            /// Applies only the min and increment constraints to the dose quantity, and restricts the adjusted
            /// dose quantity to values above zero.
            /// </summary>
            let applyQuantityMinIncrConstraints dos =
                { (dos |> inf) with
                    Quantity = dos.Quantity |> Quantity.applyOnlyMinIncrConstraints
                    QuantityAdjust = dos.QuantityAdjust |> QuantityAdjust.setToNonZeroPositive
                }


            /// <summary>
            /// Apply quantity constraints to a Dose
            /// </summary>
            let applyQuantityConstraints dos =
                { (dos |> inf) with
                    Quantity = dos.Quantity |> Quantity.applyConstraints
                    QuantityAdjust = dos.QuantityAdjust |> QuantityAdjust.applyConstraints
                }


            let isQuantityWithinConstraints useCalc dos =
                (dos |> inf).Quantity |> Quantity.isWithinConstraints useCalc
                && dos.QuantityAdjust |> QuantityAdjust.isWithinConstraints useCalc


            /// <summary>
            /// Apply only quantity adjust constraints to a Dose
            /// </summary>
            let applyQuantityAdjustConstraints dos =
                { (dos |> inf) with QuantityAdjust = dos.QuantityAdjust |> QuantityAdjust.applyConstraints }


            /// <summary>
            /// Apply per time constraints to a Dose
            /// </summary>
            let applyPerTimeConstraints dos =
                { (dos |> inf) with
                    PerTime = dos.PerTime |> PerTime.applyConstraints
                    PerTimeAdjust = dos.PerTimeAdjust |> PerTimeAdjust.applyConstraints
                }


            let isPerTimeWithinConstraints useCalc dos =
                (dos |> inf).PerTime |> PerTime.isWithinConstraints useCalc
                && dos.PerTimeAdjust |> PerTimeAdjust.isWithinConstraints useCalc


            let isRateWithinConstraints useCalc dos =
                (dos |> inf).Rate |> Rate.isWithinConstraints useCalc
                && dos.RateAdjust |> RateAdjust.isWithinConstraints useCalc


            /// <summary>
            /// Applies set to the dose rate of a continuous order, and to the dose quantity of the other
            /// orders. A timed or once timed order applies set to the dose rate when setRate is true.
            /// </summary>
            /// <param name="set">The function that sets the value of the order variable</param>
            /// <param name="sch">The schedule of the order</param>
            /// <param name="setRate">Whether a timed or once timed order sets the rate instead of the quantity</param>
            /// <param name="dos">The Dose</param>
            /// <returns>The Dose with the value set</returns>
            let setDose set sch setRate dos =
                match sch with
                | Once -> { (dos |> inf) with Quantity = dos.Quantity |> Quantity.toOrdVar |> set |> Quantity }
                | OnceTimed _ ->
                    if setRate then
                        { dos with Rate = dos.Rate |> Rate.toOrdVar |> set |> Rate }
                    else
                        { (dos |> inf) with Quantity = dos.Quantity |> Quantity.toOrdVar |> set |> Quantity }
                | Discontinuous _ -> { dos with Quantity = dos.Quantity |> Quantity.toOrdVar |> set |> Quantity }

                | Timed _ ->
                    if setRate then
                        { dos with Rate = dos.Rate |> Rate.toOrdVar |> set |> Rate }
                    else
                        { dos with Quantity = dos.Quantity |> Quantity.toOrdVar |> set |> Quantity }
                | Continuous _ -> { dos with Rate = dos.Rate |> Rate.toOrdVar |> set |> Rate }


            let setNthValue nth = setDose (OrderVariable.setNthValue nth)


            let setPercValue perc = setDose (OrderVariable.setPercValue perc)


            /// <summary>
            /// Check if all variables in a Dose are solved
            /// </summary>
            /// <returns>True if all variables are solved, false otherwise</returns>
            let isSolved = toOrdVars >> List.forall OrderVariable.isSolved


            /// Check if the quantity or quantityAdjust of a Dose has a max constraint
            let hasQuantityMaxConstraint dos =
                (dos |> inf).Quantity |> Quantity.hasMaxConstraint
                || dos.QuantityAdjust |> QuantityAdjust.hasMaxConstraint


            /// <summary>
            /// Converts the first unit of every variable of a dose to the dose unit du. For mg/kg/day the first
            /// unit is mg.
            /// </summary>
            /// <param name="du">The dose unit</param>
            /// <param name="dos">The Dose</param>
            /// <returns>The Dose with the dose unit set</returns>
            let setDoseUnit du dos =
                let qty = (dos |> inf).Quantity |> Quantity.convertFirstUnit du
                let ptm = dos.PerTime |> PerTime.convertFirstUnit du
                let rte = dos.Rate |> Rate.convertFirstUnit du
                let tot = dos.Total |> Total.convertFirstUnit du
                let qty_adj = dos.QuantityAdjust |> QuantityAdjust.convertFirstUnit du
                let ptm_adj = dos.PerTimeAdjust |> PerTimeAdjust.convertFirstUnit du
                let rte_adj = dos.RateAdjust |> RateAdjust.convertFirstUnit du
                let tot_adj = dos.TotalAdjust |> TotalAdjust.convertFirstUnit du

                create qty ptm rte tot qty_adj ptm_adj rte_adj tot_adj


            /// <summary>
            /// Create a string list from a Dose where each string is
            /// a variable name with the value range and the Unit
            /// </summary>
            let toString = toOrdVars >> List.map (OrderVariable.toString false)


            /// Prints the quantity, per time and rate of a dose, plain or adjusted, as plain text or Markdown, and the
            /// defined constraints of each as plain text.
            module Print =


                let doseTo getter toStr = inf >> getter >> toStr


                let doseQuantityTo md prec =
                    let toStr =
                        if md then
                            Quantity.toValueUnitMarkdown prec
                        else
                            Quantity.toValueUnitString prec

                    doseTo _.Quantity toStr


                let doseQuantityToString = doseQuantityTo false


                let doseQuantityToMd = doseQuantityTo true


                let doseQuantityAdjustTo md prec =
                    let toStr =
                        if md then
                            QuantityAdjust.toValueUnitMarkdown prec
                        else
                            QuantityAdjust.toValueUnitString prec

                    doseTo _.QuantityAdjust toStr


                let doseQuantityAdjustToString = doseQuantityAdjustTo false


                let doseQuantityAdjustToMd = doseQuantityAdjustTo true


                let dosePerTimeTo md prec =
                    let toStr =
                        if md then
                            PerTime.toValueUnitMarkdown prec
                        else
                            PerTime.toValueUnitString prec

                    doseTo _.PerTime toStr


                let dosePerTimeToString = dosePerTimeTo false


                let dosePerTimeToMd = dosePerTimeTo true


                let dosePerTimeAdjustTo md prec =
                    let toStr =
                        if md then
                            PerTimeAdjust.toValueUnitMarkdown prec
                        else
                            PerTimeAdjust.toValueUnitString prec

                    doseTo _.PerTimeAdjust toStr


                let dosePerTimeAdjustToString = dosePerTimeAdjustTo false


                let dosePerTimeAdjustToMd = dosePerTimeAdjustTo true


                let doseRateTo md prec =
                    let toStr =
                        if md then
                            Rate.toValueUnitMarkdown prec
                        else
                            Rate.toValueUnitString prec

                    doseTo _.Rate toStr


                let doseRateToString = doseRateTo false


                let doseRateToMd = doseRateTo true


                let doseRateAdjustTo md prec =
                    let toStr =
                        if md then
                            RateAdjust.toValueUnitMarkdown prec
                        else
                            RateAdjust.toValueUnitString prec

                    doseTo _.RateAdjust toStr


                let doseRateAdjustToString = doseRateAdjustTo false


                let doseRateAdjustToMd = doseRateAdjustTo true


                let doseConstraints toOvar prec =
                    inf
                    >> toOvar
                    >> _.DefinedConstraints
                    >> OrderVariable.Constraints.toMinMaxString prec


                let doseQuantityConstraints =
                    fun (dos: Dose) -> dos.Quantity |> Quantity.toOrdVar
                    |> doseConstraints


                let doseQuantityAdjustConstraints prec dos =
                    let s =
                        (dos |> inf).QuantityAdjust
                        |> QuantityAdjust.toOrdVar
                        |> _.DefinedConstraints
                        |> OrderVariable.Constraints.toMinMaxString prec

                    match
                        dos.Quantity
                        |> Quantity.toOrdVar
                        |> _.DefinedConstraints
                        |> OrderVariable.Constraints.toMaxString prec
                    with
                    | None -> s
                    | Some max ->
                        if s |> String.isNullOrWhiteSpace then
                            $"max. {max}"
                        else
                            $"{s}, max. {max}"


                let dosePerTimeConstraints =
                    fun dos -> dos.PerTime |> PerTime.toOrdVar
                    |> doseConstraints


                let dosePerTimeAdjustConstraints prec dos =
                    let s =
                        (dos |> inf).PerTimeAdjust
                        |> PerTimeAdjust.toOrdVar
                        |> _.DefinedConstraints
                        |> OrderVariable.Constraints.toMinMaxString prec

                    match
                        (dos.PerTime |> PerTime.toOrdVar).DefinedConstraints
                        |> OrderVariable.Constraints.toMaxString prec
                    with
                    | None -> s
                    | Some max ->
                        if s |> String.isNullOrWhiteSpace then
                            $"max. {max}"
                        else
                            $"{s}, max. {max}"


                let doseRateConstraints =
                    fun dos -> dos.Rate |> Rate.toOrdVar
                    |> doseConstraints


                let doseRateAdjustConstraints prec dos =
                    let s =
                        (dos |> inf).RateAdjust
                        |> RateAdjust.toOrdVar
                        |> _.DefinedConstraints
                        |> OrderVariable.Constraints.toMinMaxString prec

                    match
                        (dos.Rate |> Rate.toOrdVar).DefinedConstraints
                        |> OrderVariable.Constraints.toMaxString prec
                    with
                    | None -> s
                    | Some max ->
                        if s |> String.isNullOrWhiteSpace then
                            $"max. {max}"
                        else
                            $"{s}, max. {max}"


            /// Holds the serializable shape of a dose and converts a dose to and from the Dto.
            module Dto =
                open Informedica.GenOrder.Lib


                module Units = ValueUnit.Units
                module Quantity = OrderVariable.Quantity
                module QuantityPerTime = OrderVariable.PerTime
                module Rate = OrderVariable.Rate
                module Total = OrderVariable.Total
                module QuantityAdjust = OrderVariable.QuantityAdjust
                module QuantityPerTimeAdjust = OrderVariable.PerTimeAdjust
                module RateAdjust = OrderVariable.RateAdjust
                module TotalAdjust = OrderVariable.TotalAdjust


                /// The Dose Dto type
                type Dto() =
                    member val Quantity = OrderVariable.Dto.dto () with get, set
                    member val PerTime = OrderVariable.Dto.dto () with get, set
                    member val Rate = OrderVariable.Dto.dto () with get, set
                    member val Total = OrderVariable.Dto.dto () with get, set
                    member val QuantityAdjust = OrderVariable.Dto.dto () with get, set
                    member val PerTimeAdjust = OrderVariable.Dto.dto () with get, set
                    member val RateAdjust = OrderVariable.Dto.dto () with get, set
                    member val TotalAdjust = OrderVariable.Dto.dto () with get, set


                /// Create a Dose from a Dose Dto
                let fromDto (dto: Dto) =

                    let qty = dto.Quantity |> Quantity.fromDto
                    let ptm = dto.PerTime |> PerTime.fromDto
                    let rte = dto.Rate |> Rate.fromDto
                    let tot = dto.Total |> Total.fromDto
                    let qty_adj = dto.QuantityAdjust |> QuantityAdjust.fromDto
                    let ptm_adj = dto.PerTimeAdjust |> PerTimeAdjust.fromDto
                    let rte_adj = dto.RateAdjust |> RateAdjust.fromDto
                    let tot_adj = dto.TotalAdjust |> TotalAdjust.fromDto

                    create qty ptm rte tot qty_adj ptm_adj rte_adj tot_adj


                /// Create a Dose Dto from a Dose
                let toDto (dos: Dose) =
                    let dto = Dto()

                    dto.Quantity <- dos.Quantity |> Quantity.toDto
                    dto.PerTime <- dos.PerTime |> PerTime.toDto
                    dto.Rate <- dos.Rate |> Rate.toDto
                    dto.Total <- dos.Total |> Total.toDto
                    dto.QuantityAdjust <- dos.QuantityAdjust |> QuantityAdjust.toDto
                    dto.PerTimeAdjust <- dos.PerTimeAdjust |> PerTimeAdjust.toDto
                    dto.RateAdjust <- dos.RateAdjust |> RateAdjust.toDto
                    dto.TotalAdjust <- dos.TotalAdjust |> TotalAdjust.toDto

                    let getLevel b =
                        if b then
                            OrderVariable.Dto.IsNormal
                        else
                            OrderVariable.Dto.IsAlert

                    dto.Quantity.Level <- dos.Quantity |> Quantity.isWithinConstraints false |> getLevel

                    dto.QuantityAdjust.Level <-
                        dos.QuantityAdjust |> QuantityAdjust.isWithinConstraints false |> getLevel

                    dto.PerTime.Level <- dos.PerTime |> PerTime.isWithinConstraints false |> getLevel
                    dto.PerTimeAdjust.Level <- dos.PerTimeAdjust |> PerTimeAdjust.isWithinConstraints false |> getLevel
                    dto.Rate.Level <- dos.Rate |> Rate.isWithinConstraints false |> getLevel
                    dto.RateAdjust.Level <- dos.RateAdjust |> RateAdjust.isWithinConstraints false |> getLevel
                    dto

                /// Create an empty Dose Dto
                let dto () = Dto()


                /// Clean a Dose Dto
                let clean (dto: Dto) =
                    dto.Quantity |> OrderVariable.Dto.cleanVariable
                    dto.PerTime |> OrderVariable.Dto.cleanVariable
                    dto.Rate |> OrderVariable.Dto.cleanVariable
                    dto.Total |> OrderVariable.Dto.cleanVariable
                    dto.QuantityAdjust |> OrderVariable.Dto.cleanVariable
                    dto.PerTimeAdjust |> OrderVariable.Dto.cleanVariable
                    dto.RateAdjust |> OrderVariable.Dto.cleanVariable
                    dto.TotalAdjust |> OrderVariable.Dto.cleanVariable


        /// Creates, changes and checks an item, a substance in a component, with its quantities, concentrations and
        /// dose.
        [<RequireQualifiedAccess>]
        module Item =

            module Concentration = OrderVariable.Concentration
            module Quantity = OrderVariable.Quantity
            module QuantityAdjust = OrderVariable.QuantityAdjust
            module Total = OrderVariable.Total
            module Rate = OrderVariable.Rate
            module Literals = EquationMapping.Literals

            /// Apply f to an item
            let apply f (itm: Item) = itm |> f


            /// Utility method to facilitate type inference
            let inf = apply id


            /// <summary>Creates an item from its name, its order variables and its dose.</summary>
            /// <param name="n">The name of the Item</param>
            /// <param name="cmp_qty">The quantity of the item in the Component</param>
            /// <param name="orb_qty">The quantity of the item in the Orderable</param>
            /// <param name="orb_qty_adj">The quantity of the item in the Orderable per adjust unit</param>
            /// <param name="cmp_cnc">The concentration of the item in the Component</param>
            /// <param name="orb_cnc">The concentration of the item in the Orderable</param>
            /// <param name="dos">The dose of the item</param>
            let create n cmp_qty orb_qty orb_qty_adj cmp_cnc orb_cnc dos =
                {
                    Name = n
                    ComponentQuantity = cmp_qty
                    OrderableQuantity = orb_qty
                    OrderableQuantityAdjust = orb_qty_adj
                    ComponentConcentration = cmp_cnc
                    OrderableConcentration = orb_cnc
                    Dose = dos
                }


            /// <summary>Creates an item with every order variable without a unit.</summary>
            /// <param name="id">The Id of the Item</param>
            /// <param name="orbN">The name of the Orderable</param>
            /// <param name="cmpN">The name of the Component</param>
            /// <param name="itmN">The name of the Item</param>
            let createNew id orbN cmpN itmN =
                let un = Unit.NoUnit
                let n = [ id; orbN; cmpN; itmN ] |> Name.create

                let cmp_qty = let n = n |> Name.add Literals.cmp in Quantity.create n un
                let orb_qty = let n = n |> Name.add Literals.orb in Quantity.create n un
                let orb_qty_adj = let n = n |> Name.add Literals.orb in QuantityAdjust.create n un un
                let cmp_cnc = let n = n |> Name.add Literals.cmp in Concentration.create n un un
                let orb_cnc = let n = n |> Name.add Literals.orb in Concentration.create n un un
                let dos = Dose.createNew n

                create (itmN |> Name.fromString) cmp_qty orb_qty orb_qty_adj cmp_cnc orb_cnc dos


            /// Get the Name of an Item
            let getName itm = (itm |> inf).Name


            /// <summary>
            /// Return an Item as a list of OrderVariables
            /// </summary>
            /// <param name="itm">The Item</param>
            let toOrdVars itm =
                let itm_cmp_qty = (itm |> inf).ComponentQuantity |> Quantity.toOrdVar
                let itm_orb_qty = itm.OrderableQuantity |> Quantity.toOrdVar
                let itm_orb_qty_adj = itm.OrderableQuantityAdjust |> QuantityAdjust.toOrdVar
                let itm_cmp_cnc = itm.ComponentConcentration |> Concentration.toOrdVar
                let itm_orb_cnc = itm.OrderableConcentration |> Concentration.toOrdVar

                [
                    itm_cmp_qty
                    itm_orb_qty
                    itm_orb_qty_adj
                    itm_cmp_cnc
                    itm_orb_cnc
                    yield! itm.Dose |> Dose.toOrdVars
                ]


            /// <summary>
            /// Create a new Item from a list of OrderVariables using
            /// an old Item.
            /// </summary>
            /// <param name="ovars">The list of OrderVariables</param>
            /// <param name="itm">The old Item</param>
            let fromOrdVars ovars itm =
                let cmp_qty = (itm |> inf).ComponentQuantity |> Quantity.fromOrdVar ovars
                let orb_qty = itm.OrderableQuantity |> Quantity.fromOrdVar ovars
                let orb_qty_adj = itm.OrderableQuantityAdjust |> QuantityAdjust.fromOrdVar ovars
                let cmp_cnc = itm.ComponentConcentration |> Concentration.fromOrdVar ovars
                let orb_cnc = itm.OrderableConcentration |> Concentration.fromOrdVar ovars
                let dos = itm.Dose |> Dose.fromOrdVars ovars

                create itm.Name cmp_qty orb_qty orb_qty_adj cmp_cnc orb_cnc dos


            /// <summary>
            /// Apply constraints to an Item
            /// </summary>
            /// <param name="itm">The Item</param>
            let applyConstraints itm =
                let cmp_qty = (itm |> inf).ComponentQuantity |> Quantity.applyConstraints
                let orb_qty = itm.OrderableQuantity |> Quantity.applyConstraints
                let orb_qty_adj = itm.OrderableQuantityAdjust |> QuantityAdjust.applyConstraints
                let cmp_cnc = itm.ComponentConcentration |> Concentration.applyConstraints
                let orb_cnc = itm.OrderableConcentration |> Concentration.applyConstraints
                let dos = itm.Dose |> Dose.applyConstraints

                create itm.Name cmp_qty orb_qty orb_qty_adj cmp_cnc orb_cnc dos


            /// Get the Item dose
            let getDose itm = (itm |> inf).Dose


            let isSolved = toOrdVars >> List.forall OrderVariable.isSolved


            let setDoseUnit sn du itm =
                if itm |> getName |> Name.toStringList |> List.exists ((=) sn) |> not then
                    itm
                else
                    { itm with Dose = itm.Dose |> Dose.setDoseUnit du }


            let isDoseSolved = getDose >> Dose.isSolved


            /// <summary>
            /// Create a string list from an Item where each string is
            /// a variable name with the value range and the Unit
            /// </summary>
            let toString = toOrdVars >> List.map (OrderVariable.toString false)


            /// Prints the concentrations, the quantities and the dose values of an item as plain text or Markdown.
            module Print =


                let private getToStr getter toStr = inf >> getter >> toStr


                let concentrationTo getConc md prec =
                    if md then
                        Concentration.toValueUnitMarkdown prec
                    else
                        Concentration.toValueUnitString prec
                    |> getToStr getConc


                let itemComponentConcentrationTo = concentrationTo _.ComponentConcentration


                let itemComponentConcentrationToString = itemComponentConcentrationTo false


                let itemComponentConcentrationToMd = itemComponentConcentrationTo true


                let itemOrderableConcentrationTo = concentrationTo _.OrderableConcentration


                let itemOrderableConcentrationToString = itemOrderableConcentrationTo false


                let itemOrderableConcentrationToMd = itemOrderableConcentrationTo true


                let quantityTo getQty md prec =
                    if md then
                        Quantity.toValueUnitMarkdown prec
                    else
                        Quantity.toValueUnitString prec
                    |> getToStr getQty


                let componentQuantityTo = quantityTo _.ComponentQuantity


                let itemComponentQuantityToString = componentQuantityTo false


                let itemComponentQuantityToMd = componentQuantityTo true


                let orderableQuantityTo = quantityTo _.OrderableQuantity


                let itemOrderableQuantityToString = orderableQuantityTo false


                let itemOrderableQuantityToMd = itemOrderableConcentrationTo true


                let itemDoseQuantityTo md prec = inf >> _.Dose >> Dose.Print.doseQuantityTo md prec


                let itemDoseQuantityToString = itemDoseQuantityTo false 3


                let itemDoseQuantityToMd = itemDoseQuantityTo true 3


                let itemDoseQuantityAdjustTo md prec = inf >> _.Dose >> Dose.Print.doseQuantityAdjustTo md prec


                let itemDoseQuantityAdjustToString = itemDoseQuantityAdjustTo false 3


                let itemDoseQuantityAdjustToMd = itemDoseQuantityAdjustTo true 3


                let itemDosePerTimeTo md prec = inf >> _.Dose >> Dose.Print.dosePerTimeTo md prec


                let itemDosePerTimeToString = itemDosePerTimeTo false 3


                let itemDosePerTimeToMd = itemDosePerTimeTo true 3


                let itemDosePerTimeAdjustTo md prec = inf >> _.Dose >> Dose.Print.dosePerTimeAdjustTo md prec


                let itemDosePerTimeToAdjustString = itemDosePerTimeAdjustTo false 3


                let itemDosePerTimeAdjustToMd = itemDosePerTimeAdjustTo true 3


                let itemDoseRateTo md prec = inf >> _.Dose >> Dose.Print.doseRateTo md prec


                let itemDoseRateToString = itemDoseRateTo false 3


                let itemDoseRateToMd = itemDoseRateTo true 3


                let itemDoseRateAdjustTo md prec = inf >> _.Dose >> Dose.Print.doseRateAdjustTo md prec


                let itemDoseRateAdjustToString = itemDoseRateAdjustTo false 3


                let itemDoseRateAdjustToMd = itemDoseRateAdjustTo true 3


            /// Holds the serializable shape of an item and converts an item to and from the Dto.
            module Dto =

                module Units = ValueUnit.Units
                module Id = WrappedString.Id
                module Name = WrappedString.Name
                module Quantity = OrderVariable.Quantity
                module QuantityAdjust = OrderVariable.QuantityAdjust
                module Concentration = OrderVariable.Concentration


                type Dto() =
                    member val Name = "" with get, set
                    member val ComponentQuantity = OrderVariable.Dto.dto () with get, set
                    member val OrderableQuantity = OrderVariable.Dto.dto () with get, set
                    member val OrderableQuantityAdjust = OrderVariable.Dto.dto () with get, set
                    member val ComponentConcentration = OrderVariable.Dto.dto () with get, set
                    member val OrderableConcentration = OrderVariable.Dto.dto () with get, set
                    member val Dose = Dose.Dto.dto () with get, set


                let fromDto (dto: Dto) =
                    let n = dto.Name |> Name.fromString
                    let cmp_qty = dto.ComponentQuantity |> Quantity.fromDto
                    let orb_qty = dto.OrderableQuantity |> Quantity.fromDto
                    let orb_qty_adj = dto.OrderableQuantityAdjust |> QuantityAdjust.fromDto
                    let cmp_cnc = dto.ComponentConcentration |> Concentration.fromDto
                    let orb_cnc = dto.OrderableConcentration |> Concentration.fromDto
                    let dos = dto.Dose |> Dose.Dto.fromDto

                    create n cmp_qty orb_qty orb_qty_adj cmp_cnc orb_cnc dos


                let toDto (itm: Item) =
                    let dto = Dto()

                    dto.Name <- itm.Name |> Name.toString
                    dto.ComponentQuantity <- itm.ComponentQuantity |> Quantity.toDto
                    dto.OrderableQuantity <- itm.OrderableQuantity |> Quantity.toDto
                    dto.OrderableQuantityAdjust <- itm.OrderableQuantityAdjust |> QuantityAdjust.toDto
                    dto.ComponentConcentration <- itm.ComponentConcentration |> Concentration.toDto
                    dto.OrderableConcentration <- itm.OrderableConcentration |> Concentration.toDto
                    dto.Dose <- itm.Dose |> Dose.Dto.toDto

                    let getLevel b =
                        if b then
                            OrderVariable.Dto.IsNormal
                        else
                            OrderVariable.Dto.IsWarning

                    dto.OrderableQuantity.Level <-
                        itm.OrderableQuantity |> Quantity.isWithinConstraints false |> getLevel

                    dto.ComponentConcentration.Level <-
                        itm.ComponentConcentration
                        |> Concentration.isWithinConstraints false
                        |> getLevel

                    dto


                /// <summary>
                /// Create a new Item Dto
                /// </summary>
                /// <param name="id">The Id of the Item</param>
                /// <param name="orbN">The name of the Orderable</param>
                /// <param name="cmpN">The name of the Component</param>
                /// <param name="itmN">The name of the Item</param>
                let dto id orbN cmpN itmN = createNew id orbN cmpN itmN |> toDto


        /// Creates, changes and checks a component of an orderable, with its items, quantities, counts, concentration,
        /// dose and products.
        [<RequireQualifiedAccess>]
        module Component =


            module Name = Name
            module Quantity = OrderVariable.Quantity
            module QuantityAdjust = OrderVariable.QuantityAdjust
            module Concentration = OrderVariable.Concentration
            module Count = OrderVariable.Count
            module Literals = EquationMapping.Literals

            /// Apply f to a Component comp
            let apply f (comp: Component) = comp |> f


            /// Utility to facilitate type inference
            let inf = apply id


            /// <summary>Creates a component without products from its order variables, dose and items.</summary>
            /// <param name="id">The Id of the Component</param>
            /// <param name="nm">The name of the Component</param>
            /// <param name="frm">The form of the Component</param>
            /// <param name="cmp_qty">The quantity of the Component</param>
            /// <param name="orb_qty">The quantity of the Component in the Orderable</param>
            /// <param name="orb_qty_adj">The quantity of the Component in the Orderable per adjust unit</param>
            /// <param name="orb_cnt">The count of the Component in the Orderable</param>
            /// <param name="ord_qty">The quantity of the Component in the Order</param>
            /// <param name="ord_cnt">The count of the Component in the Order</param>
            /// <param name="orb_cnc">The concentration of the Component in the Orderable</param>
            /// <param name="dos">The dose of the Component</param>
            /// <param name="ii">The list of Items in the Component</param>
            let create id nm frm cmp_qty orb_qty orb_qty_adj orb_cnt ord_qty ord_cnt orb_cnc dos ii =
                {
                    Id = id
                    Name = nm
                    Form = frm
                    ComponentQuantity = cmp_qty
                    OrderableQuantity = orb_qty
                    OrderableQuantityAdjust = orb_qty_adj
                    OrderableCount = orb_cnt
                    OrderQuantity = ord_qty
                    OrderCount = ord_cnt
                    OrderableConcentration = orb_cnc
                    Dose = dos
                    Items = ii
                    Products = []
                }


            /// <summary>Creates a component without items, with every order variable without a unit.</summary>
            /// <param name="id">The Id of the Component</param>
            /// <param name="orbN">The name of the Orderable</param>
            /// <param name="cmpN">The name of the Component</param>
            /// <param name="frm">The form of the Component</param>
            let createNew id orbN cmpN frm =
                let un = Unit.NoUnit
                let nm = [ id; orbN; cmpN ] |> Name.create
                let id = Id.create id

                let cmp_qty = let n = nm |> Name.add Literals.cmp in Quantity.create n un
                let orb_qty = let n = nm |> Name.add Literals.orb in Quantity.create n un
                let orb_qty_adj = let n = nm |> Name.add Literals.orb in QuantityAdjust.create n un un
                let orb_cnt = let n = nm |> Name.add Literals.orb in Count.create n
                let ord_qty = let n = nm |> Name.add Literals.ord in Quantity.create n un
                let ord_cnt = let n = nm |> Name.add Literals.ord in Count.create n
                let orb_cnc = let n = nm |> Name.add Literals.orb in Concentration.create n un un
                let dos = Dose.createNew nm

                create
                    id
                    (cmpN |> Name.fromString)
                    frm
                    cmp_qty
                    orb_qty
                    orb_qty_adj
                    orb_cnt
                    ord_qty
                    ord_cnt
                    orb_cnc
                    dos
                    []


            let applyToItems pred f cmp =
                { (cmp |> inf) with Items = cmp.Items |> List.map (fun itm -> if itm |> pred then f itm else itm) }


            let applyToAllItems = applyToItems (fun _ -> true)


            let applyToItem s =
                applyToItems (_.Name >> Name.toString >> String.equalsCapInsens s)


            /// Get the name of a Component
            let getName cmp = (cmp |> inf).Name


            /// Get the Items in an Component
            let getItems cmp = (cmp |> inf).Items


            /// The item of a component with the name itm.
            let tryItem itm =
                getItems >> List.tryFind (_.Name >> Name.toString >> String.equalsCapInsens itm)


            let hasItem itm = tryItem itm >> Option.isSome


            /// <summary>
            /// Return a Component as a list of OrderVariables
            /// </summary>
            /// <param name="cmp">The Component</param>
            let toOrdVars cmp =
                let cmp_qty = (cmp |> inf).ComponentQuantity |> Quantity.toOrdVar
                let orb_qty = cmp.OrderableQuantity |> Quantity.toOrdVar
                let orb_qty_adj = cmp.OrderableQuantityAdjust |> QuantityAdjust.toOrdVar
                let orb_cnt = cmp.OrderableCount |> Count.toOrdVar
                let orb_cnc = cmp.OrderableConcentration |> Concentration.toOrdVar
                let ord_qty = cmp.OrderQuantity |> Quantity.toOrdVar
                let ord_cnt = cmp.OrderCount |> Count.toOrdVar

                [
                    cmp_qty
                    orb_qty
                    orb_qty_adj
                    orb_cnt
                    orb_cnc
                    ord_qty
                    ord_cnt
                    yield! cmp.Dose |> Dose.toOrdVars
                    yield! cmp.Items |> List.collect Item.toOrdVars
                ]


            /// Whether the rules constrain the dose of a component or the dose of one of its items. When they
            /// do not, these doses only follow from the other variables, and no recalculation applies to them.
            let isDoseConstrained (cmp: Component) =
                cmp.Dose |> Dose.isConstrained
                || cmp.Items |> List.exists (_.Dose >> Dose.isConstrained)


            /// Returns the component once per combination of item concentrations, with the items fixed to
            /// that combination. With products, a combination is the strengths of one or more products with the
            /// same strengths, and the component quantity is fixed to their form quantities. Without products,
            /// the combinations come from the value lists of the item concentrations. A combination is left out
            /// when it leaves no value for a variable that setsBack does not set back.
            let concentrations setsBack (cmp: Component) =
                let fixItem vu (itm: Item) =
                    itm.ComponentConcentration
                    |> Concentration.toOrdVar
                    |> OrderVariable.fixToValues setsBack vu
                    |> Option.map (fun ovar -> { itm with ComponentConcentration = ovar |> Concentration })

                let withItems (cmp: Component) strengths =
                    List.zip cmp.Items strengths
                    |> List.map (fun (itm, s) ->
                        match s with
                        | Some vu -> itm |> fixItem vu
                        | None -> Some itm
                    )
                    |> List.sequenceOption
                    |> Option.map (fun itms -> { cmp with Items = itms })

                let strengthsOf (itm: Item) =
                    match
                        itm.ComponentConcentration
                        |> Concentration.toOrdVar
                        |> OrderVariable.tryValueList
                    with
                    | Some vs ->
                        let vu = vs |> Informedica.GenSolver.Lib.Variable.ValueRange.ValueSet.toValueUnit

                        vu
                        |> ValueUnit.getValue
                        |> Array.toList
                        |> List.map (fun v -> v |> ValueUnit.singleWithUnit (vu |> ValueUnit.getUnit) |> Some)
                    | None -> [ None ]

                match cmp.Products with
                | [] ->
                    cmp.Items
                    |> List.map strengthsOf
                    |> List.combinations
                    |> List.choose (withItems cmp)
                | pp ->
                    let strengthsOfProduct (p: ComponentProduct) =
                        cmp.Items
                        |> List.map (fun itm ->
                            p.Strengths
                            |> List.tryFind (_.Substance >> String.equalsCapInsens (itm.Name |> Name.toString))
                            |> Option.map _.Strength
                        )

                    pp
                    |> List.groupBy strengthsOfProduct
                    |> List.choose (fun (strengths, group) ->
                        // Fix the component quantity only when every product of the group has form
                        // quantities with values.
                        let qty =
                            match group |> List.map _.FormQuantities with
                            | qts when qts |> List.forall (Option.exists (ValueUnit.isEmpty >> not)) ->
                                cmp.ComponentQuantity
                                |> Quantity.toOrdVar
                                |> OrderVariable.fixToValues
                                    setsBack
                                    (qts |> List.choose id |> ValueUnit.collectValues)
                                |> Option.map (fun ovar -> { cmp with ComponentQuantity = ovar |> Quantity })
                            | _ -> Some cmp

                        qty |> Option.bind (fun cmp -> strengths |> withItems cmp)
                    )


            /// <summary>
            /// Create a new Component from a list of OrderVariables using
            /// an old Component.
            /// </summary>
            /// <param name="ovars">The list of OrderVariables</param>
            /// <param name="cmp">The old Component</param>
            let fromOrdVars ovars cmp =
                let cmp_qty = (cmp |> inf).ComponentQuantity |> Quantity.fromOrdVar ovars
                let orb_qty = cmp.OrderableQuantity |> Quantity.fromOrdVar ovars
                let orb_qty_adj = cmp.OrderableQuantityAdjust |> QuantityAdjust.fromOrdVar ovars
                let orb_cnt = cmp.OrderableCount |> Count.fromOrdVar ovars
                let orb_cnc = cmp.OrderableConcentration |> Concentration.fromOrdVar ovars
                let ord_qty = cmp.OrderQuantity |> Quantity.fromOrdVar ovars
                let ord_cnt = cmp.OrderCount |> Count.fromOrdVar ovars
                let dos = cmp.Dose |> Dose.fromOrdVars ovars

                cmp.Items
                |> List.map (Item.fromOrdVars ovars)
                |> create cmp.Id cmp.Name cmp.Form cmp_qty orb_qty orb_qty_adj orb_cnt ord_qty ord_cnt orb_cnc dos
                |> fun c -> { c with Products = cmp.Products }


            /// <summary>
            /// Apply constraints to a Component
            /// </summary>
            /// <param name="cmp">The Component</param>
            let applyConstraints cmp =
                let cmp_qty = (cmp |> inf).ComponentQuantity |> Quantity.applyConstraints
                let orb_qty = cmp.OrderableQuantity |> Quantity.applyConstraints
                let orb_qty_adj = cmp.OrderableQuantityAdjust |> QuantityAdjust.applyConstraints
                let orb_cnt = cmp.OrderableCount |> Count.applyConstraints
                let orb_cnc = cmp.OrderableConcentration |> Concentration.applyConstraints
                let ord_qty = cmp.OrderQuantity |> Quantity.applyConstraints
                let ord_cnt = cmp.OrderCount |> Count.applyConstraints
                let dos = cmp.Dose |> Dose.applyConstraints

                cmp.Items
                |> List.map Item.applyConstraints
                |> create cmp.Id cmp.Name cmp.Form cmp_qty orb_qty orb_qty_adj orb_cnt ord_qty ord_cnt orb_cnc dos
                |> fun c -> { c with Products = cmp.Products }


            /// Get the Component dose
            let getDose cmp = (cmp |> inf).Dose


            let isSolved = toOrdVars >> List.forall OrderVariable.isSolved


            /// The values of vals that are also values of vu; no values when the two differ in unit group.
            let commonValues vals vu =
                if vu |> ValueUnit.eqsGroup vals then
                    ValueUnit.intersect vals vu
                else
                    vals |> ValueUnit.setValue [||]


            /// Whether a product applies to the values of a component: each strength of the product is among the
            /// concentration values of the item of that substance, and one of its form quantities is among the
            /// values of the component quantity. A variable without a value set excludes no product.
            let productApplies cmp (p: ComponentProduct) =
                let among vu ovar =
                    match ovar |> OrderVariable.getValSetValueUnit with
                    | None -> true
                    | Some vals -> commonValues vals vu |> ValueUnit.isEmpty |> not

                let formQuantityApplies =
                    match p.FormQuantities with
                    | None -> true
                    | Some qts -> (cmp |> inf).ComponentQuantity |> Quantity.toOrdVar |> among qts

                let strengthApplies (ps: ProductStrength) =
                    cmp.Items
                    |> List.filter (_.Name >> Name.toString >> String.equalsCapInsens ps.Substance)
                    |> List.forall (_.ComponentConcentration >> Concentration.toOrdVar >> among ps.Strength)

                formQuantityApplies && p.Strengths |> List.forall strengthApplies


            /// The products of a component that apply to its values.
            let productsThatApply cmp = (cmp |> inf).Products |> List.filter (productApplies cmp)


            /// Narrows the item concentrations and the component quantity to the values of the products that
            /// apply. Returns whether a value was removed, with the component. A component without products is
            /// returned unchanged; a component with products of which none applies is an error.
            let narrowToProducts cmp =
                // Returns the variable with only the allowed values, or None when that removes no value.
                // When a product has no value for the variable, every value is allowed.
                let keep allowed ovar =
                    match ovar |> OrderVariable.getValSetValueUnit, allowed |> List.sequenceOption with
                    | Some vals, Some allowed ->
                        let kept =
                            allowed
                            |> List.filter (ValueUnit.eqsGroup vals)
                            |> List.toArray
                            |> ValueUnit.collect
                            |> Option.map (commonValues vals)
                            |> Option.defaultValue (vals |> ValueUnit.setValue [||])

                        if (kept |> ValueUnit.getValue).Length = (vals |> ValueUnit.getValue).Length then
                            None
                        else
                            ovar
                            |> OrderVariable.setValueRange (
                                kept
                                |> Variable.ValueRange.ValueSet.create
                                |> Informedica.GenSolver.Lib.Types.ValSet
                            )
                            |> Some
                    | _ -> None

                match (cmp |> inf).Products, cmp |> productsThatApply with
                | [], _ -> Ok(false, cmp)
                | _, [] -> Error $"no product of %s{cmp.Name |> Name.toString} applies"
                | _, pp ->
                    let strengthsOf (itm: Item) =
                        pp
                        |> List.map (
                            _.Strengths
                            >> List.tryFind (_.Substance >> String.equalsCapInsens (itm.Name |> Name.toString))
                            >> Option.map _.Strength
                        )

                    let items =
                        cmp.Items
                        |> List.map (fun itm ->
                            itm.ComponentConcentration
                            |> Concentration.toOrdVar
                            |> keep (itm |> strengthsOf)
                            |> Option.map (fun ovar -> { itm with ComponentConcentration = ovar |> Concentration })
                        )

                    let cmpQty =
                        cmp.ComponentQuantity
                        |> Quantity.toOrdVar
                        |> keep (pp |> List.map _.FormQuantities)
                        |> Option.map Quantity

                    let changed = cmpQty.IsSome || items |> List.exists Option.isSome

                    Ok(
                        changed,
                        { cmp with
                            ComponentQuantity = cmpQty |> Option.defaultValue cmp.ComponentQuantity
                            Items = List.map2 Option.defaultValue cmp.Items items
                        }
                    )


            let pickNearestHigherElseLower cmp =
                { (cmp |> inf) with
                    ComponentQuantity =
                        cmp.ComponentQuantity
                        |> Quantity.pickNearestHigherElseLower cmp.OrderableQuantity
                }


            let setDoseUnit sn du = applyToAllItems (Item.setDoseUnit sn du)


            let isDoseSolved = getDose >> Dose.isSolved


            let isItemsDoseSolved = getItems >> List.exists Item.isDoseSolved


            /// <summary>
            /// Create a string list from a Component where each string is
            /// a variable name with the value range and the Unit
            /// </summary>
            let toString = toOrdVars >> List.map (OrderVariable.toString false)


            /// Prints the quantities, the counts, the concentration and the dose values of a component as plain text or
            /// Markdown.
            module Print =


                let private getToStr get toStr = inf >> get >> toStr


                let quantityTo get md prec =
                    let toStr =
                        if md then
                            Quantity.toValueUnitMarkdown prec
                        else
                            Quantity.toValueUnitString prec

                    getToStr get toStr


                let componentQuantityTo = quantityTo _.ComponentQuantity


                let componentQuantityToString = componentQuantityTo false


                let componentQuantityToMd = componentQuantityTo true


                let componentOrderableQuantityTo = quantityTo _.OrderableQuantity


                let componentOrderableQuantityToString = componentOrderableQuantityTo false


                let componentOrderableQuantityToMd = componentOrderableQuantityTo true


                let componentOrderQuantityTo = quantityTo _.OrderQuantity

                let componentOrderQuantityToString = componentOrderQuantityTo false


                let componentOrderQuantityToMd = componentOrderQuantityTo true


                let countTo get md =
                    let toStr =
                        if md then
                            Count.toValueUnitMarkdown -1
                        else
                            Count.toValueUnitString -1

                    getToStr get toStr


                let componentOrderableCountTo = countTo _.OrderableCount


                let componentOrderableCountToString = componentOrderableCountTo false


                let componentOrderableCountToMd = componentOrderableCountTo true


                let componentOrderCountTo = countTo _.OrderCount


                let componentOrderCountToString = componentOrderCountTo false


                let componentOrderCountToMd = componentOrderCountTo true


                let concentrationTo get md =
                    let toStr =
                        if md then
                            Concentration.toValueUnitMarkdown -1
                        else
                            Concentration.toValueUnitString -1

                    getToStr get toStr


                let componentOrderableConcentrationTo = concentrationTo _.OrderableConcentration


                let componentOrderableConcentrationToString prec = componentOrderableConcentrationTo false prec


                let componentOrderableConcentrationToMd prec = componentOrderableConcentrationTo true prec


                let componentDoseQuantityTo md (cmp: Component) = cmp.Dose |> Dose.Print.doseQuantityTo md -1


                let componentDoseQuantityToString = componentDoseQuantityTo false


                let componentDoseQuantityToMd = componentDoseQuantityTo true


                let componentDoseQuantityAdjustTo md prec (cmp: Component) =
                    cmp.Dose |> Dose.Print.doseQuantityTo md prec


                let componentDoseQuantityAdjustToString = componentDoseQuantityAdjustTo false


                let componentDoseQuantityAdjustToMd = componentDoseQuantityAdjustTo true


                let componentDosePerTimeTo md prec (cmp: Component) = cmp.Dose |> Dose.Print.dosePerTimeTo md prec


                let componentDosePerTimeToString = componentDosePerTimeTo false


                let componentDosePerTimeToMd = componentDosePerTimeTo true


                let componentDosePerTimeAdjustTo md prec (cmp: Component) =
                    cmp.Dose |> Dose.Print.dosePerTimeAdjustTo md prec


                let componentDosePerTimeAdjustToString = componentDosePerTimeAdjustTo false


                let componentDosePerTimeAdjustToMd = componentDosePerTimeAdjustTo true


                let componentDoseRateTo md prec (cmp: Component) = cmp.Dose |> Dose.Print.doseRateTo md prec


                let componentDoseRateToString = componentDoseRateTo false


                let componentDoseRateToMd = componentDoseRateTo true


                let componentDoseRateAdjustTo md prec (cmp: Component) = cmp.Dose |> Dose.Print.doseRateAdjustTo md prec


                let componentDoseRateAdjustToString = componentDoseRateAdjustTo false


                let componentDoseRateAdjustToMd = componentDoseRateAdjustTo true


            /// Holds the serializable shapes of a component and of its products, and converts a component to and from
            /// the component Dto.
            module Dto =

                module Units = ValueUnit.Units
                module Id = WrappedString.Id
                module Name = WrappedString.Name
                module Quantity = OrderVariable.Quantity
                module Concentration = OrderVariable.Concentration
                module CT = OrderVariable.Count

                /// The strength of one substance of a product.
                type StrengthDto() =
                    member val Substance = "" with get, set
                    member val Strength: ValueUnit.Dto.Dto option = None with get, set


                /// The reconstitution a product was made with.
                type ReconstitutionDto() =
                    member val Solvent = "" with get, set
                    member val SolventVolume: ValueUnit.Dto.Dto option = None with get, set
                    member val ExpansionVolume: ValueUnit.Dto.Dto option = None with get, set


                /// The predilution a product was made with.
                type PredilutionDto() =
                    member val MedVolume: ValueUnit.Dto.Dto option = None with get, set
                    member val DiluentVolume: ValueUnit.Dto.Dto option = None with get, set
                    member val Diluent = "" with get, set


                /// A product a component can be made of.
                type ProductDto() =
                    member val Id = "" with get, set
                    member val FormQuantities: ValueUnit.Dto.Dto option = None with get, set
                    member val Strengths: StrengthDto list = [] with get, set
                    member val Reconstitution: ReconstitutionDto option = None with get, set
                    member val Predilution: PredilutionDto option = None with get, set


                let productToDto (p: ComponentProduct) =
                    let vuToDto = ValueUnit.Dto.toDto true ValueUnit.Dto.dutch
                    let dto = ProductDto()

                    dto.Id <- p.Id
                    dto.FormQuantities <- p.FormQuantities |> Option.bind vuToDto

                    dto.Strengths <-
                        p.Strengths
                        |> List.map (fun ps ->
                            let s = StrengthDto()
                            s.Substance <- ps.Substance
                            s.Strength <- ps.Strength |> vuToDto
                            s
                        )

                    dto.Reconstitution <-
                        p.Reconstitution
                        |> Option.map (fun r ->
                            let d = ReconstitutionDto()
                            d.Solvent <- r.Solvent
                            d.SolventVolume <- r.SolventVolume |> vuToDto
                            d.ExpansionVolume <- r.ExpansionVolume |> Option.bind vuToDto
                            d
                        )

                    dto.Predilution <-
                        p.Predilution
                        |> Option.map (fun pd ->
                            let d = PredilutionDto()
                            d.MedVolume <- pd.MedVolume |> vuToDto
                            d.DiluentVolume <- pd.DiluentVolume |> vuToDto
                            d.Diluent <- pd.Diluent
                            d
                        )

                    dto


                let productFromDto (dto: ProductDto) =
                    {
                        Id = dto.Id
                        FormQuantities = dto.FormQuantities |> Option.bind ValueUnit.Dto.fromDto
                        Strengths =
                            dto.Strengths
                            |> List.choose (fun s ->
                                s.Strength
                                |> Option.bind ValueUnit.Dto.fromDto
                                |> Option.map (fun vu ->
                                    {
                                        Substance = s.Substance
                                        Strength = vu
                                    }
                                )
                            )
                        Reconstitution =
                            dto.Reconstitution
                            |> Option.bind (fun r ->
                                r.SolventVolume
                                |> Option.bind ValueUnit.Dto.fromDto
                                |> Option.map (fun vol ->
                                    {
                                        Solvent = r.Solvent
                                        SolventVolume = vol
                                        ExpansionVolume = r.ExpansionVolume |> Option.bind ValueUnit.Dto.fromDto
                                    }
                                )
                            )
                        Predilution =
                            dto.Predilution
                            |> Option.bind (fun pd ->
                                Option.map2
                                    (fun med dil ->
                                        {
                                            MedVolume = med
                                            DiluentVolume = dil
                                            Diluent = pd.Diluent
                                        }
                                    )
                                    (pd.MedVolume |> Option.bind ValueUnit.Dto.fromDto)
                                    (pd.DiluentVolume |> Option.bind ValueUnit.Dto.fromDto)
                            )
                    }


                type Dto() =
                    member val Id = "" with get, set
                    member val Name = "" with get, set
                    member val Form = "" with get, set
                    member val ComponentQuantity = OrderVariable.Dto.dto () with get, set
                    member val OrderableQuantity = OrderVariable.Dto.dto () with get, set
                    member val OrderableQuantityAdjust = OrderVariable.Dto.dto () with get, set
                    member val OrderableCount = OrderVariable.Dto.dto () with get, set
                    member val OrderQuantity = OrderVariable.Dto.dto () with get, set
                    member val OrderCount = OrderVariable.Dto.dto () with get, set
                    member val OrderableConcentration = OrderVariable.Dto.dto () with get, set
                    member val Dose = Dose.Dto.dto () with get, set
                    member val Items: Item.Dto.Dto list = [] with get, set
                    member val Products: ProductDto list = [] with get, set


                let fromDto (dto: Dto) =

                    let id = dto.Id |> Id.create
                    let n = dto.Name |> Name.fromString
                    let s = dto.Form
                    let cmp_qty = dto.ComponentQuantity |> Quantity.fromDto
                    let orb_qty = dto.OrderableQuantity |> Quantity.fromDto
                    let orb_qty_adj = dto.OrderableQuantityAdjust |> QuantityAdjust.fromDto
                    let orb_cnt = dto.OrderableCount |> Count.fromDto
                    let orb_cnc = dto.OrderableConcentration |> Concentration.fromDto
                    let ord_qty = dto.OrderQuantity |> Quantity.fromDto
                    let ord_cnt = dto.OrderCount |> Count.fromDto
                    let ii = dto.Items |> List.map Item.Dto.fromDto

                    let dos = dto.Dose |> Dose.Dto.fromDto

                    // A Dto without products has an empty product list, so the component has no products.
                    { create id n s cmp_qty orb_qty orb_qty_adj orb_cnt ord_qty ord_cnt orb_cnc dos ii with
                        Products = dto.Products |> List.map productFromDto
                    }


                let toDto (cmp: Component) =
                    let dto = Dto()

                    dto.Id <- cmp.Id |> Id.toString
                    dto.Name <- cmp.Name |> Name.toString
                    dto.Form <- cmp.Form
                    dto.ComponentQuantity <- cmp.ComponentQuantity |> Quantity.toDto
                    dto.OrderableQuantity <- cmp.OrderableQuantity |> Quantity.toDto
                    dto.OrderableQuantityAdjust <- cmp.OrderableQuantityAdjust |> QuantityAdjust.toDto
                    dto.OrderableCount <- cmp.OrderableCount |> Count.toDto
                    dto.OrderQuantity <- cmp.OrderQuantity |> Quantity.toDto
                    dto.OrderCount <- cmp.OrderCount |> Count.toDto
                    dto.OrderableConcentration <- cmp.OrderableConcentration |> Concentration.toDto
                    dto.Dose <- cmp.Dose |> Dose.Dto.toDto
                    dto.Items <- cmp.Items |> List.map Item.Dto.toDto
                    dto.Products <- cmp.Products |> List.map productToDto

                    let getLevel b =
                        if b then
                            OrderVariable.Dto.IsNormal
                        else
                            OrderVariable.Dto.IsCaution

                    let isCaution =
                        [
                            cmp.OrderableQuantity |> Quantity.toOrdVar
                            cmp.OrderableConcentration |> Concentration.toOrdVar
                            yield!
                                cmp.Items
                                |> List.map _.OrderableConcentration
                                |> List.map Concentration.toOrdVar
                        ]
                        |> List.forall (OrderVariable.isWithinConstraints false)
                        |> getLevel

                    dto.OrderableQuantity.Level <- isCaution

                    dto


                /// <summary>
                /// Create a Component Dto
                /// </summary>
                /// <param name="id">The Id of the Component</param>
                /// <param name="orbN">The name of the Orderable</param>
                /// <param name="cmpN">The name of the Component</param>
                /// <param name="form">The form of the Component</param>
                let dto id orbN cmpN form = createNew id orbN cmpN form |> toDto


        module Quantity = OrderVariable.Quantity
        module QuantityAdjust = OrderVariable.QuantityAdjust
        module Concentration = OrderVariable.Concentration
        module Count = OrderVariable.Count
        module Literals = EquationMapping.Literals


        /// Apply f to Orderable ord
        let apply f (orb: Orderable) = orb |> f


        /// Utility function to facilitate type inference
        let inf = apply id


        /// <summary>Creates an orderable from its order variables, its dose and its components.</summary>
        /// <param name="n">The name of the Orderable</param>
        /// <param name="orb_qty">The quantity of the Orderable</param>
        /// <param name="orb_qty_adj">The quantity of the Orderable per adjust unit</param>
        /// <param name="ord_qty">The quantity of the Orderable in the Order</param>
        /// <param name="ord_cnt">The count of the Orderable in the Order</param>
        /// <param name="dos_cnt">The count of the Orderable dose in the Order</param>
        /// <param name="dos">The dose of the Orderable</param>
        /// <param name="cc">The list of Components in the Orderable</param>
        let create n orb_qty orb_qty_adj ord_qty ord_cnt dos_cnt dos cc =
            {
                Name = n
                OrderableQuantity = orb_qty
                OrderableQuantityAdjust = orb_qty_adj
                OrderQuantity = ord_qty
                OrderCount = ord_cnt
                DoseCount = dos_cnt
                Dose = dos
                Components = cc
            }


        /// <summary>Creates an orderable without components, with every order variable without a unit.</summary>
        /// <param name="id">The Id of the Orderable</param>
        /// <param name="orbN">The name of the Orderable</param>
        let createNew id orbN =
            let un = Unit.NoUnit
            let n = [ id; orbN ] |> Name.create

            let orb_qty = let n = n |> Name.add Literals.orb in Quantity.create n un
            let orb_qty_adj = let n = n |> Name.add Literals.orb in QuantityAdjust.create n un un
            let ord_qty = let n = n |> Name.add Literals.ord in Quantity.create n un
            let ord_cnt = let n = n |> Name.add Literals.ord in Count.create n
            let dos_cnt = let n = n |> Name.add Literals.dos in Count.create n
            let dos = Dose.createNew n

            create (orbN |> Name.fromString) orb_qty orb_qty_adj ord_qty ord_cnt dos_cnt dos []


        /// Get the name of the Orderable
        let getName orb = (orb |> inf).Name


        /// Get the Components in an Orderable
        let getComponents orb = (orb |> inf).Components


        /// The component of an orderable with the name cmp.
        let tryComponent cmp =
            getComponents
            >> List.tryFind (_.Name >> Name.toString >> String.equalsCapInsens cmp)


        let hasComponent cmp = tryComponent cmp >> Option.isSome


        let applyToComponents pred f orb =
            { (orb |> inf) with
                Components =
                    orb
                    |> getComponents
                    |> List.map (fun cmp -> if cmp |> pred then cmp |> f else cmp)
            }


        let applyToAllComponents = applyToComponents (fun _ -> true)


        let applyToComponent s =
            applyToComponents (_.Name >> Name.toString >> String.equalsCapInsens s)


        /// Narrows each component to the values of the products that apply. Returns whether a value was
        /// removed, with the orderable, or an error for each component of which no product applies.
        let narrowToProducts orb =
            let rs = (orb |> inf).Components |> List.map Component.narrowToProducts

            match
                rs
                |> List.choose (
                    function
                    | Error e -> Some e
                    | Ok _ -> None
                )
            with
            | [] ->
                let xs = rs |> List.choose Result.toOption
                Ok(xs |> List.exists fst, { orb with Components = xs |> List.map snd })
            | errs -> Error errs


        /// <summary>
        /// Return an Orderable as a list of OrderVariables
        /// </summary>
        /// <param name="orb">The Orderable</param>
        let toOrdVars orb =
            let ord_qty = (orb |> inf).OrderQuantity |> Quantity.toOrdVar
            let orb_qty = orb.OrderableQuantity |> Quantity.toOrdVar
            let orb_qty_adj = orb.OrderableQuantityAdjust |> QuantityAdjust.toOrdVar
            let ord_cnt = orb.OrderCount |> Count.toOrdVar
            let dos_cnt = orb.DoseCount |> Count.toOrdVar

            [
                ord_qty
                orb_qty
                orb_qty_adj
                ord_cnt
                dos_cnt
                yield! orb.Dose |> Dose.toOrdVars
                yield! orb.Components |> List.collect Component.toOrdVars
            ]


        /// <summary>
        /// Create a new Orderable from a list of OrderVariables using
        /// an old Orderable.
        /// </summary>
        /// <param name="ovars">The list of OrderVariables</param>
        /// <param name="orb">The old Orderable</param>
        /// <returns>The new Orderable</returns>
        let fromOrdVars ovars orb =
            let ord_qty = (orb |> inf).OrderQuantity |> Quantity.fromOrdVar ovars
            let orb_qty = orb.OrderableQuantity |> Quantity.fromOrdVar ovars
            let orb_qty_adj = orb.OrderableQuantityAdjust |> QuantityAdjust.fromOrdVar ovars
            let ord_cnt = orb.OrderCount |> Count.fromOrdVar ovars
            let dos_cnt = orb.DoseCount |> Count.fromOrdVar ovars
            let dos = orb.Dose |> Dose.fromOrdVars ovars

            orb.Components
            |> List.map (Component.fromOrdVars ovars)
            |> create orb.Name orb_qty orb_qty_adj ord_qty ord_cnt dos_cnt dos


        /// <summary>
        /// Return a list of strings from an Orderable where each string is
        /// a variable name with the value range and the Unit
        /// </summary>
        let toString = toOrdVars >> List.map (OrderVariable.toString false)


        let toStringWithConstraints = toOrdVars >> List.map (OrderVariable.toStringWithConstraints true false)


        /// <summary>
        /// Apply constraints to an Orderable
        /// </summary>
        /// <param name="orb">The Orderable</param>
        let applyConstraints orb =
            let ord_qty = (orb |> inf).OrderQuantity |> Quantity.applyConstraints
            let orb_qty = orb.OrderableQuantity |> Quantity.applyConstraints
            let orb_qty_adj = orb.OrderableQuantityAdjust |> QuantityAdjust.applyConstraints
            let ord_cnt = orb.OrderCount |> Count.applyConstraints
            let dos_cnt = orb.DoseCount |> Count.applyConstraints
            let dos = orb.Dose |> Dose.applyConstraints

            orb.Components
            |> List.map Component.applyConstraints
            |> create orb.Name orb_qty orb_qty_adj ord_qty ord_cnt dos_cnt dos


        /// Get the Orderable dose
        let getDose orb = (orb |> inf).Dose


        let hasMaxDoseQuantityConstraint = getDose >> Dose.hasQuantityMaxConstraint


        let isSolved = toOrdVars >> List.forall OrderVariable.isSolved


        /// <summary>
        /// Sets the orderable quantity and every component orderable quantity to one increment from incrs:
        /// the smallest on which every component quantity has at most maxCount values, else the largest on
        /// which every quantity keeps at least two values. The orderable is unchanged when the component
        /// quantities already have at most maxCount values, or when no increment in incrs fits.
        /// </summary>
        /// <param name="logger">The logger</param>
        /// <param name="maxCount">The maximum number of values</param>
        /// <param name="incrs">The increments to choose from</param>
        /// <param name="orb">The Orderable</param>
        let increaseQuantityIncrement logger maxCount incrs orb =
            let cmpQuantities = (orb |> inf).Components |> List.map _.OrderableQuantity
            // The orderable quantity is the sum of the component quantities, so they all get one increment.
            let quantities = orb.OrderableQuantity :: cmpQuantities

            let rangeOf qty = (qty |> Quantity.toOrdVar |> OrderVariable.getVar).Values

            let baseValue incr =
                incr |> Variable.ValueRange.Increment.toValueUnit |> ValueUnit.getBaseValue

            // The number of values of a quantity from its minimum to its maximum with increment incr.
            let count incr qty =
                let vr = qty |> rangeOf

                match vr |> Variable.ValueRange.getMin, vr |> Variable.ValueRange.getMax with
                | Some min, Some max ->
                    try
                        Variable.ValueRange.minIncrMaxCount min incr max |> Some
                    with _ ->
                        None
                | _ -> None

            // A quantity without both a minimum and a maximum has no count, so every increment fits it.
            let fits incr qty = qty |> count incr |> Option.forall (fun n -> n <= maxCount)

            let keepsTwo incr qty =
                qty |> count incr |> Option.forall (fun n -> n >= BigRational.two)

            // A quantity can take increment incr only when incr is a multiple of its own increment.
            let follows incr qty =
                match qty |> rangeOf |> Variable.ValueRange.getIncr with
                | Some own ->
                    Array.allPairs (incr |> baseValue) (own |> baseValue)
                    |> Array.forall (fun (i, o) -> i |> BigRational.isMultiple o)
                | None -> false

            let fitsNow =
                cmpQuantities
                |> List.filter (Quantity.isSolved >> not)
                |> List.forall (fun qty ->
                    qty
                    |> rangeOf
                    |> Variable.ValueRange.getIncr
                    |> Option.exists (fun incr -> qty |> fits incr)
                )

            let bounded =
                cmpQuantities
                |> List.exists (fun qty ->
                    qty
                    |> rangeOf
                    |> Variable.ValueRange.getIncr
                    |> Option.bind (fun incr -> qty |> count incr)
                    |> Option.isSome
                )

            // A solved quantity, such as a fixed total, has no increment to change.
            let open' = quantities |> List.filter (Quantity.isSolved >> not)

            if open' |> List.forall Quantity.hasIncrement |> not || not bounded || fitsNow then
                orb
            else
                // Take the smallest increment on which every component quantity has at most maxCount values,
                // else the largest on which every quantity keeps at least two values.
                incrs
                |> List.filter (fun incr -> open' |> List.forall (follows incr))
                // The value of a solved quantity, such as a fixed total, must be a multiple of the increment.
                |> List.filter (fun incr ->
                    quantities
                    |> List.filter Quantity.isSolved
                    |> List.forall (fun qty ->
                        qty
                        |> Quantity.toOrdVar
                        |> OrderVariable.getValSetValueUnit
                        |> Option.map ValueUnit.getBaseValue
                        |> Option.forall (
                            Array.allPairs (incr |> baseValue)
                            >> Array.forall (fun (i, v) -> v |> BigRational.isMultiple i)
                        )
                    )
                )
                |> List.filter (fun incr -> open' |> List.forall (keepsTwo incr))
                |> List.sortBy baseValue
                |> function
                    | [] -> orb
                    | candidates ->
                        let incr =
                            candidates
                            |> List.tryFind (fun incr -> cmpQuantities |> List.forall (fits incr))
                            |> Option.defaultValue (candidates |> List.last)

                        Logging.logDebugLazy
                            logger
                            (fun () ->
                                $"Increase quantity increment to {incr |> Variable.ValueRange.Increment.toString false}"
                                |> Events.OrderScenario
                            )

                        // Set the increment directly, so a quantity that already fits also gets the increment.
                        let setIncr qty =
                            let ovar = qty |> Quantity.toOrdVar

                            try
                                { ovar with
                                    OrderVariable.Variable.Values =
                                        ovar.Variable.Values |> Variable.ValueRange.setIncr incr
                                }
                                |> Quantity
                                |> Some
                            with _ ->
                                None

                        let cmpQuantities = orb.Components |> List.choose (_.OrderableQuantity >> setIncr)

                        // Change every quantity or none, because a sum with different increments cannot be solved.
                        match orb.OrderableQuantity |> setIncr with
                        | Some orbQuantity when cmpQuantities.Length = orb.Components.Length ->
                            { orb with
                                OrderableQuantity = orbQuantity
                                Components =
                                    List.map2
                                        (fun cmp qty -> { cmp with OrderableQuantity = qty })
                                        orb.Components
                                        cmpQuantities
                            }
                        | _ -> orb


        let setDoseUnit sn du (orb: Orderable) =
            { orb with Components = orb.Components |> List.map (Component.setDoseUnit sn du) }


        let isDoseSolved = getDose >> Dose.isSolved


        let isComponentsDoseSolved = getComponents >> List.exists Component.isDoseSolved


        let isItemsDoseSolved = getComponents >> List.exists Component.isItemsDoseSolved


        /// Prints the orderable quantity, the order quantity, the order count and the dose values of an orderable as
        /// plain text or Markdown.
        module Print =


            let private getToStr get toStr = inf >> get >> toStr


            let quantityTo get md prec =
                if md then
                    Quantity.toValueUnitMarkdown prec
                else
                    Quantity.toValueUnitString prec
                |> getToStr get


            let orderableQuantityTo = quantityTo _.OrderableQuantity


            let orderableQuantityToString = orderableQuantityTo false


            let orderableQuantityToMd = orderableQuantityTo true


            let orderQuantityTo = quantityTo _.OrderQuantity


            let orderQuantityToString = orderQuantityTo false


            let orderQuantityToMd = orderQuantityTo true


            let countTo get md =
                if md then
                    Count.toValueUnitMarkdown -1
                else
                    Count.toValueUnitString -1
                |> getToStr get


            let orderCountTo = countTo _.OrderCount


            let orderCountToString = orderCountTo false


            let orderCountToMd = orderCountTo true


            let doseQuantityTo md prec = getDose >> Dose.Print.doseQuantityTo md prec


            let doseQuantityToString = doseQuantityTo false -1


            let doseQuantityToMd = doseQuantityTo true -1


            let doseQuantityAdjustTo md prec = getDose >> Dose.Print.doseQuantityAdjustTo md prec


            let doseQuantityAdjustToString = doseQuantityAdjustTo false


            let doseQuantityAdjustToMd = doseQuantityAdjustTo true


            let dosePerTimeTo md prec = getDose >> Dose.Print.dosePerTimeTo md prec


            let dosePerTimeToString = dosePerTimeTo false -1


            let dosePerTimeToMd = dosePerTimeTo true -1


            let dosePerTimeAdjustTo md prec = getDose >> Dose.Print.dosePerTimeAdjustTo md prec


            let dosePerTimeAdjustToString = dosePerTimeAdjustTo false


            let dosePerTimeAdjustToMd = dosePerTimeAdjustTo true


            let doseRateTo md prec = getDose >> Dose.Print.doseRateTo md prec


            let doseRateToString = doseRateTo false -1


            let doseRateToMd = doseRateTo true -1


            let doseRateAdjustTo md prec = getDose >> Dose.Print.doseRateAdjustTo md prec


            let doseRateAdjustToString = doseRateAdjustTo false -1


            let doseRateAdjustToMd = doseRateAdjustTo true -1


        /// Holds the serializable shape of an orderable and converts an orderable to and from the Dto.
        module Dto =

            module Units = ValueUnit.Units
            module Id = WrappedString.Id
            module Name = WrappedString.Name
            module Quantity = OrderVariable.Quantity
            module QuantityAdjust = OrderVariable.QuantityAdjust
            module Concentration = OrderVariable.Concentration
            module CT = OrderVariable.Count


            type Dto() =
                member val Name = "" with get, set
                member val OrderableQuantity = OrderVariable.Dto.dto () with get, set
                member val OrderableQuantityAdjust = OrderVariable.Dto.dto () with get, set
                member val OrderQuantity = OrderVariable.Dto.dto () with get, set
                member val OrderCount = OrderVariable.Dto.dto () with get, set
                member val DoseCount = OrderVariable.Dto.dto () with get, set
                member val Dose = Dose.Dto.dto () with get, set
                member val Components: Component.Dto.Dto list = [] with get, set


            let fromDto (dto: Dto) =
                let n = dto.Name |> Name.fromString

                let orb_qty = dto.OrderableQuantity |> Quantity.fromDto
                let orb_qty_adj = dto.OrderableQuantityAdjust |> QuantityAdjust.fromDto
                let ord_qty = dto.OrderQuantity |> Quantity.fromDto
                let ord_cnt = dto.OrderCount |> Count.fromDto
                let dos_cnt = dto.DoseCount |> Count.fromDto

                let cc = dto.Components |> List.map Component.Dto.fromDto

                let dos = dto.Dose |> Dose.Dto.fromDto

                create n orb_qty orb_qty_adj ord_qty ord_cnt dos_cnt dos cc


            let toDto (orb: Orderable) =
                let dto = Dto()

                dto.Name <- orb.Name |> Name.toString
                dto.OrderableQuantity <- orb.OrderableQuantity |> Quantity.toDto
                dto.OrderableQuantityAdjust <- orb.OrderableQuantityAdjust |> QuantityAdjust.toDto
                dto.OrderQuantity <- orb.OrderQuantity |> Quantity.toDto
                dto.OrderCount <- orb.OrderCount |> Count.toDto
                dto.DoseCount <- orb.DoseCount |> Count.toDto
                dto.Dose <- orb.Dose |> Dose.Dto.toDto
                dto.Components <- orb.Components |> List.map Component.Dto.toDto

                let getLevel b =
                    if b then
                        OrderVariable.Dto.IsNormal
                    else
                        OrderVariable.Dto.IsCaution

                dto.OrderableQuantity.Level <- orb.OrderableQuantity |> Quantity.isWithinConstraints false |> getLevel

                dto


            /// <summary>
            /// Create a new Orderable Dto
            /// </summary>
            /// <param name="id">The Id of the Orderable</param>
            /// <param name="orbN">The name of the Orderable</param>
            let dto id orbN = createNew id orbN |> toDto


    /// Creates a once, once timed, continuous, discontinuous or timed schedule and reads, changes, checks and prints
    /// its frequency and time.
    [<RequireQualifiedAccess>]
    module Schedule =


        module Frequency = OrderVariable.Frequency
        module Time = OrderVariable.Time


        /// <summary>
        /// Create a Frequency and Time
        /// </summary>
        /// <param name="tu1">The frequency time unit</param>
        /// <param name="tu2">The time unit</param>
        /// <param name="n">The name of the Frequency and Time</param>
        let freqTime tu1 tu2 n = (Frequency.create n tu1, Time.create n tu2)


        /// Create a Once Schedule
        let once tu1 tu2 n = let _, _ = n |> freqTime tu1 tu2 in Once


        /// Create a OnceTimed Schedule
        let onceTimed tu1 tu2 n = let _, tme = n |> freqTime tu1 tu2 in tme |> OnceTimed


        /// Create a Continuous Schedule
        let continuous tu1 tu2 n = let _, tme = n |> freqTime tu1 tu2 in tme |> Continuous


        /// Create a Discontinuous Schedule
        let discontinuous tu1 tu2 n = let frq, _ = n |> freqTime tu1 tu2 in frq |> Discontinuous


        /// Create a Timed Schedule
        let timed tu1 tu2 n = let frq, tme = n |> freqTime tu1 tu2 in (frq, tme) |> Timed


        /// Check whether a Schedule is Once
        let isOnce =
            function
            | Once -> true
            | _ -> false


        /// Check whether a Schedule is OnceTimed
        let isOnceTimed =
            function
            | OnceTimed _ -> true
            | _ -> false


        /// Check whether a Schedule is Discontinuous
        let isDiscontinuous =
            function
            | Discontinuous _ -> true
            | _ -> false


        /// Check whether a Schedule is Continuous
        let isContinuous =
            function
            | Continuous _ -> true
            | _ -> false


        /// Check whether a Schedule is Timed
        let isTimed =
            function
            | Timed _ -> true
            | _ -> false


        let hasFrequency schedule = schedule |> isDiscontinuous || schedule |> isTimed


        let hasTime schedule =
            schedule |> isTimed || schedule |> isOnceTimed || schedule |> isContinuous


        let getFrequency schedule =
            match schedule with
            | Discontinuous frq
            | Timed(frq, _) -> Some frq
            | _ -> None


        let isFrequencyWithinConstraints useCalc =
            getFrequency
            >> Option.map (Frequency.isWithinConstraints useCalc)
            >> Option.defaultValue true


        let getTime schedule =
            match schedule with
            | Continuous tme
            | Timed(_, tme) -> Some tme
            | _ -> None


        /// Whether the calculated constraints of the time of a continuous or timed schedule hold one value.
        /// The dose quantity is then the rate times that fixed time.
        let isTimeFixed schedule =
            schedule
            |> getTime
            |> Option.exists (Time.toOrdVar >> OrderVariable.hasOneCalculatedValue)


        let isTimeWithinConstraints useCalc =
            getTime
            >> Option.map (Time.isWithinConstraints useCalc)
            >> Option.defaultValue true


        /// <summary>
        /// Return a Schedule as a Frequency OrderVariable option
        /// and a Time OrderVariable option
        /// </summary>
        /// <param name="schedule">The Schedule</param>
        let toOrdVars schedule =
            match schedule with
            | Once -> None, None
            | Continuous tme
            | OnceTimed tme -> None, tme |> Time.toOrdVar |> Some
            | Discontinuous frq -> frq |> Frequency.toOrdVar |> Some, None
            | Timed(frq, tme) -> frq |> Frequency.toOrdVar |> Some, tme |> Time.toOrdVar |> Some


        /// <summary>
        /// Create a new Schedule from a list of OrderVariables using
        /// an old Schedule.
        /// </summary>
        /// <param name="ovars">The list of OrderVariables</param>
        /// <param name="schedule">The old Schedule</param>
        let fromOrdVars ovars schedule =
            match schedule with
            | Once -> schedule
            | Continuous tme -> tme |> Time.fromOrdVar ovars |> Continuous
            | OnceTimed tme -> tme |> Time.fromOrdVar ovars |> OnceTimed
            | Discontinuous frq -> frq |> Frequency.fromOrdVar ovars |> Discontinuous
            | Timed(frq, tme) -> (frq |> Frequency.fromOrdVar ovars, tme |> Time.fromOrdVar ovars) |> Timed


        /// <summary>
        /// Apply constraints to a Schedule
        /// </summary>
        let applyConstraints schedule =
            match schedule with
            | Once -> schedule
            | Continuous tme -> tme |> Time.applyConstraints |> Continuous
            | OnceTimed tme -> tme |> Time.applyConstraints |> OnceTimed
            | Discontinuous frq -> frq |> Frequency.applyConstraints |> Discontinuous
            | Timed(frq, tme) -> (frq |> Frequency.applyConstraints, tme |> Time.applyConstraints) |> Timed


        /// <summary>
        /// Return a list of strings from a Schedule where each string is
        /// a variable name with the value range and the Unit
        /// </summary>
        let toString (schedule: Schedule) =
            match schedule with
            | Once -> [ "eenmalig" ]
            | Continuous tme -> [ tme |> Time.toString ]
            | OnceTimed tme -> [ tme |> Time.toString ]
            | Discontinuous frq -> [ frq |> Frequency.toString ]
            | Timed(frq, tme) -> [ frq |> Frequency.toString; tme |> Time.toString ]


        /// <summary>
        /// Return a list of strings from a Schedule where each string is
        /// a variable name with the value range, the Unit and the constraints
        /// </summary>
        let toStringWithConstraints (schedule: Schedule) =
            match schedule with
            | Once -> [ "eenmalig" ]
            | Continuous tme -> [ tme |> Time.toStringWithConstraints ]
            | OnceTimed tme -> [ tme |> Time.toStringWithConstraints ]
            | Discontinuous frq -> [ frq |> Frequency.toStringWithConstraints ]
            | Timed(frq, tme) ->
                [
                    frq |> Frequency.toStringWithConstraints
                    tme |> Time.toStringWithConstraints
                ]


        let isSolved (schedule: Schedule) =
            schedule
            |> toOrdVars
            |> function
                | Some ovar1, Some ovar2 -> ovar1 |> OrderVariable.isSolved && ovar2 |> OrderVariable.isSolved
                | None, Some ovar
                | Some ovar, None -> ovar |> OrderVariable.isSolved
                | None, None -> true


        let isFrequencySolved schedule =
            schedule
            |> toOrdVars
            |> function
                | Some ovar, _ -> ovar |> OrderVariable.isSolved
                | _ -> true


        let isTimeSolved schedule =
            schedule
            |> toOrdVars
            |> function
                | _, Some ovar -> ovar |> OrderVariable.isSolved
                | _ -> true


        let applyToFrequency f (schedule: Schedule) =
            match schedule with
            | Discontinuous frq -> frq |> f |> Discontinuous
            | Timed(frq, tme) -> (frq |> f, tme) |> Timed
            | _ -> schedule


        let applyToTime f schedule =
            match schedule with
            | OnceTimed tme -> tme |> f |> OnceTimed
            | Continuous tme -> tme |> f |> Continuous
            | Timed(frq, tme) -> (frq, tme |> f) |> Timed
            | _ -> schedule


        /// Prints the frequency, the time and the prescription text of a schedule as plain text or Markdown.
        module Print =


            let frequencyTo md (p: Schedule) =
                let toStr =
                    if md then
                        Frequency.toValueUnitMarkdown -1
                    else
                        Frequency.toValueUnitString -1

                match p with
                | Timed(frq, _)
                | Discontinuous frq -> frq |> toStr
                | _ -> ""


            let frequencyToString = frequencyTo false


            let frequencyToMd = frequencyTo true


            let timeTo md prec (schedule: Schedule) =
                let toStr =
                    if md then
                        Time.toValueUnitMarkdown prec
                    else
                        Time.toValueUnitMarkdown prec >> String.replace "#" "" >> String.replace "|" ""

                match schedule with
                | Continuous tme -> tme |> toStr
                | OnceTimed tme -> tme |> toStr
                | Timed(_, tme) -> tme |> toStr
                | _ -> ""


            let timeToString = timeTo false


            let timeToMd = timeTo true


            let prescriptionTo md (schedule: Schedule) =
                match schedule with
                | Once -> "eenmalig"
                | Continuous _ -> $"continu {schedule |> timeTo md -1}"
                | OnceTimed _ -> schedule |> timeTo md -1
                | Discontinuous _ -> schedule |> frequencyToString
                | Timed _ -> $"{schedule |> frequencyToString} {schedule |> timeTo md -1}"


            let prescriptionToString = prescriptionTo false


            let prescriptionToMd = prescriptionTo true


        /// Holds the serializable shape of a schedule, with one flag per schedule kind, and converts a schedule to and
        /// from the Dto. Reading a Dto raises an InvalidOperationException unless exactly one flag is true.
        module Dto =


            module Units = ValueUnit.Units
            module Id = WrappedString.Id
            module NM = Name


            type Dto() =
                member val IsOnce = false with get, set
                member val IsOnceTimed = false with get, set
                member val IsContinuous = false with get, set
                member val IsDiscontinuous = false with get, set
                member val IsTimed = false with get, set
                member val Frequency = OrderVariable.Dto.dto () with get, set
                member val Time = OrderVariable.Dto.dto () with get, set


            let fromDto (dto: Dto) =
                match dto.IsOnce, dto.IsOnceTimed, dto.IsContinuous, dto.IsDiscontinuous, dto.IsTimed with
                | true, false, false, false, false -> Once
                | false, true, false, false, false -> dto.Time |> Time.fromDto |> OnceTimed
                | false, false, true, false, false -> dto.Time |> Time.fromDto |> Continuous
                | false, false, false, true, false -> dto.Frequency |> Frequency.fromDto |> Discontinuous
                | false, false, false, false, true ->
                    (dto.Frequency |> Frequency.fromDto, dto.Time |> Time.fromDto) |> Timed
                | _ -> invalidOp "dto is neither or both process, continuous, discontinuous or timed"


            let toDto schedule =
                let dto = Dto()

                match schedule with
                | Once -> dto.IsOnce <- true
                | Continuous time ->
                    dto.IsContinuous <- true
                    dto.Time <- time |> Time.toDto
                | OnceTimed time ->
                    dto.IsOnceTimed <- true
                    dto.Time <- time |> Time.toDto
                | Discontinuous freq ->
                    dto.IsDiscontinuous <- true
                    dto.Frequency <- freq |> Frequency.toDto
                | Timed(freq, time) ->
                    dto.IsTimed <- true
                    dto.Frequency <- freq |> Frequency.toDto
                    dto.Time <- time |> Time.toDto


                let getFreqLevel b =
                    if b then
                        OrderVariable.Dto.IsNormal
                    else
                        OrderVariable.Dto.IsWarning

                let getTimeLevel b =
                    if b then
                        OrderVariable.Dto.IsNormal
                    else
                        OrderVariable.Dto.IsCaution

                dto.Frequency.Level <-
                    schedule
                    |> getFrequency
                    |> Option.map (Frequency.isWithinConstraints false >> getFreqLevel)
                    |> Option.defaultValue dto.Frequency.Level

                dto.Time.Level <-
                    schedule
                    |> getTime
                    |> Option.map (Time.isWithinConstraints false >> getTimeLevel)
                    |> Option.defaultValue dto.Time.Level

                dto


            /// <summary>
            /// Create a Schedule Dto
            /// </summary>
            /// <param name="n">The name of the Schedule</param>
            /// <remarks>
            /// Defaults to a Discontinuous Schedule
            /// </remarks>
            let dto n =
                let dto = Dto()
                let f, t = n |> Name.fromString |> freqTime Unit.NoUnit Unit.NoUnit

                dto.Frequency <- f |> Frequency.toDto
                dto.Time <- t |> Time.toDto
                dto.IsDiscontinuous <- true

                dto


            /// Make the Schedule Dto Once
            let setToOnce (dto: Dto) =
                dto.IsOnce <- true
                dto.IsOnceTimed <- false
                dto.IsContinuous <- false
                dto.IsDiscontinuous <- false
                dto.IsTimed <- false

                dto


            /// Make the Schedule Dto OnceTimed
            let setToOnceTimed (dto: Dto) =
                dto.IsOnce <- false
                dto.IsOnceTimed <- true
                dto.IsContinuous <- false
                dto.IsDiscontinuous <- false
                dto.IsTimed <- false

                dto


            /// Make the Schedule Dto Continuous
            let setToContinuous (dto: Dto) =
                dto.IsOnce <- false
                dto.IsOnceTimed <- false
                dto.IsContinuous <- true
                dto.IsDiscontinuous <- false
                dto.IsTimed <- false

                dto


            /// Make the Schedule Dto Discontinuous
            let setToDiscontinuous (dto: Dto) =
                dto.IsOnce <- false
                dto.IsOnceTimed <- false
                dto.IsContinuous <- false
                dto.IsDiscontinuous <- true
                dto.IsTimed <- false

                dto


            /// Make the Schedule Dto Timed
            let setToTimed (dto: Dto) =
                dto.IsOnce <- false
                dto.IsOnceTimed <- false
                dto.IsContinuous <- false
                dto.IsDiscontinuous <- false
                dto.IsTimed <- true

                dto


    /// Formats the start date, or the start and stop dates, of an order as text in the form dd-MM-yy.
    [<RequireQualifiedAccess>]
    module StartStop =


        /// Get the string representation of a StartStop
        let toString startStop =
            match startStop with
            | Start dt -> dt |> DateTime.formattedString "dd-MM-yy" |> sprintf "%s"
            | StartStop(start, stop) ->
                stop
                |> DateTime.formattedString "dd-MM-yy"
                |> sprintf "%s - %s" (start |> DateTime.formattedString "dd-MM-yy")


    /// Lists the order types, returns the name of an order type and maps a Dutch dose type text to an order type,
    /// DiscontinuousOrder when unknown.
    [<RequireQualifiedAccess>]
    module OrderType =

        /// Every case of OrderType. The code that reads an order type and the schema take the names from this
        /// list.
        let all =
            [|
                AnyOrder
                ProcessOrder
                OnceOrder
                OnceTimedOrder
                ContinuousOrder
                DiscontinuousOrder
                TimedOrder
            |]


        let toString =
            function
            | AnyOrder -> $"{AnyOrder}"
            | OnceOrder -> $"{OnceOrder}"
            | OnceTimedOrder -> $"{OnceTimedOrder}"
            | ProcessOrder -> $"{ProcessOrder}"
            | ContinuousOrder -> $"{ContinuousOrder}"
            | DiscontinuousOrder -> $"{DiscontinuousOrder}"
            | TimedOrder -> $"{TimedOrder}"

        let map s =
            match s with
            | _ when s = "eenmalig" -> OnceOrder
            | _ when s = "eenmalig inlooptijd" -> OnceTimedOrder
            | _ when s = "discontinu" -> DiscontinuousOrder
            | _ when s = "continu" -> ContinuousOrder
            | _ when s = "inlooptijd" -> TimedOrder
            | _ -> DiscontinuousOrder


    /// Apply f to Order ord
    let apply f (ord: Order) = ord |> f


    /// Utility function to facilitate type inference
    let inf = apply id


    /// Applies property changes to an order: a function on the frequency, the time, the adjust value, or a variable of
    /// the orderable, component or item.
    module OrderPropertyChange =


        let applyToFrequency f ord =
            { (ord |> inf) with Schedule = ord.Schedule |> Schedule.applyToFrequency f }


        let applyToTime f ord =
            { (ord |> inf) with Schedule = ord.Schedule |> Schedule.applyToTime f }


        let applyToComponents c f ord =
            let cmpPred =
                fun cmp ->
                    c |> String.isNullOrWhiteSpace
                    || cmp |> Orderable.Component.getName |> Name.toString |> String.equalsCapInsens c

            { (ord |> inf) with Orderable = ord.Orderable |> Orderable.applyToComponents cmpPred f }


        let applyToItems c i f ord =
            let cmpPred =
                fun cmp ->
                    c |> String.isNullOrWhiteSpace
                    || cmp |> Orderable.Component.getName |> Name.toString |> String.equalsCapInsens c

            let itmPred =
                fun cmp ->
                    i |> String.isNullOrWhiteSpace
                    || cmp |> Orderable.Item.getName |> Name.toString |> String.equalsCapInsens i

            { (ord |> inf) with
                Orderable =
                    ord.Orderable
                    |> Orderable.applyToComponents cmpPred (Orderable.Component.applyToItems itmPred f)
            }


        let apply ord propChange =
            match propChange with
            | ScheduleFrequency f -> ord |> applyToFrequency f
            | ScheduleTime f -> ord |> applyToTime f
            | OrderAdjust f -> { ord with Adjust = ord.Adjust |> f }
            | OrderableQuantity f ->
                { (ord |> inf) with Order.Orderable.OrderableQuantity = ord.Orderable.OrderableQuantity |> f }
            | OrderableDoseCount f -> { (ord |> inf) with Order.Orderable.DoseCount = ord.Orderable.DoseCount |> f }
            | OrderableDose f -> { (ord |> inf) with Order.Orderable.Dose = ord.Orderable.Dose |> f }
            | ComponentQuantity(s, f) ->
                let f = fun (cmp: Component) -> { cmp with ComponentQuantity = cmp.ComponentQuantity |> f }

                ord |> applyToComponents s f
            | ComponentOrderableQuantity(s, f) ->
                let f = fun (cmp: Component) -> { cmp with OrderableQuantity = cmp.OrderableQuantity |> f }

                ord |> applyToComponents s f
            | ComponentOrderableCount(s, f) ->
                let f = fun (cmp: Component) -> { cmp with OrderableCount = cmp.OrderableCount |> f }

                ord |> applyToComponents s f
            | ComponentOrderableConcentration(s, f) ->
                let f = fun (cmp: Component) -> { cmp with OrderableConcentration = cmp.OrderableConcentration |> f }

                ord |> applyToComponents s f
            | ComponentDose(s, f) ->
                let f = fun (cmp: Component) -> { cmp with Dose = cmp.Dose |> f }
                ord |> applyToComponents s f
            | ItemComponentQuantity(s, i, f) ->
                let f = fun (itm: Item) -> { itm with ComponentQuantity = itm.ComponentQuantity |> f }

                ord |> applyToItems s i f
            | ItemComponentConcentration(s, i, f) ->
                let f = fun (itm: Item) -> { itm with ComponentConcentration = itm.ComponentConcentration |> f }

                ord |> applyToItems s i f
            | ItemOrderableQuantity(s, i, f) ->
                let f = fun (itm: Item) -> { itm with OrderableQuantity = itm.OrderableQuantity |> f }

                ord |> applyToItems s i f
            | ItemOrderableConcentration(s, i, f) ->
                let f = fun (itm: Item) -> { itm with OrderableConcentration = itm.OrderableConcentration |> f }

                ord |> applyToItems s i f
            | ItemDose(s, i, f) ->
                let f = fun (itm: Item) -> { itm with Dose = itm.Dose |> f }
                ord |> applyToItems s i f


        let proc propChanges ord = propChanges |> List.fold apply ord


    module Variable = Informedica.GenSolver.Lib.Variable
    module ValueRange = Variable.ValueRange
    module Equation = Informedica.GenSolver.Lib.Equation
    module Property = ValueRange.Property
    module Quantity = OrderVariable.Quantity
    module QuantityAdjust = OrderVariable.QuantityAdjust
    module Frequency = OrderVariable.Frequency
    module PerTime = OrderVariable.PerTime
    module PerTimeAdjust = OrderVariable.PerTimeAdjust
    module Concentration = OrderVariable.Concentration
    module Rate = OrderVariable.Rate
    module RateAdjust = OrderVariable.RateAdjust
    module Time = OrderVariable.Time
    module Units = ValueUnit.Units
    module Dose = Orderable.Dose


    type Equation = Informedica.GenSolver.Lib.Types.Equation


    /// Get the order id
    let getId ord = (ord |> inf).Id


    /// <summary>Creates an order from its parts.</summary>
    /// <param name="id">The id of the Order</param>
    /// <param name="adj_qty">The quantity the doses are adjusted with, such as the weight</param>
    /// <param name="orb">The Orderable of the Order</param>
    /// <param name="sch">The Schedule of the Order</param>
    /// <param name="rte">The Route of the Order</param>
    /// <param name="tme">The duration of the Order</param>
    /// <param name="sts">The StartStop of the Order</param>
    let create id adj_qty orb sch rte tme sts =
        {
            Id = id
            Adjust = adj_qty
            Orderable = orb
            Schedule = sch
            Route = rte
            Duration = tme
            StartStop = sts
        }


    /// <summary>Create a new <c>Order</c>.</summary>
    /// <param name="start">The moment the Order starts, decided by the caller, in UTC</param>
    /// <param name="id">The id of the Order</param>
    /// <param name="orbN">The name of the Orderable</param>
    /// <param name="nmeToSch">A function to create a Schedule with a Name</param>
    /// <param name="route">The Route of the Order</param>
    let createNew (start: DateTime) id orbN nmeToSch route =
        let orb = Orderable.createNew id orbN
        let n = [ id ] |> Name.create

        let adj = Quantity.create (n |> Name.add Mapping.Literals.adj) Unit.NoUnit

        let tme = Time.create (n |> Name.add Mapping.Literals.ord) Unit.NoUnit

        let sch = n |> Name.add Mapping.Literals.sch |> nmeToSch

        let sts = start |> StartStop.Start

        create (id |> Id.create) adj orb sch route tme sts


    /// Get the Adjust quantity of an Order
    let getAdjust ord = (ord |> inf).Adjust


    /// The values of the adjust quantity of an order, None when the adjust quantity has no value set.
    let adjustValue ord =
        ord |> getAdjust |> Quantity.toOrdVar |> OrderVariable.getValSetValueUnit


    /// Get the Orderable of an Order
    let getOrderable ord = (ord |> inf).Orderable


    /// <summary>
    /// Return an Order as a list of strings where each string is
    /// a variable name with the value range and the Unit
    /// </summary>
    let toString ord =
        [ (ord |> inf).Adjust |> Quantity.toString ]
        |> List.append ("Orderable" :: (ord.Orderable |> Orderable.toString))
        |> List.append ("Schedule" :: (ord.Schedule |> Schedule.toString))
        |> List.append ("Route" :: [ ord.Route ])
        |> List.filter String.notEmpty


    /// <summary>
    /// Return an Order as a list of strings where each string is
    /// a variable name with the value range, the Unit and the constraints
    /// </summary>
    let toStringWithConstraints ord =
        [ (ord |> inf).Adjust |> Quantity.toStringWithConstraints ]
        |> List.append ("Orderable" :: (ord.Orderable |> Orderable.toStringWithConstraints))
        |> List.append ("Schedule" :: (ord.Schedule |> Schedule.toStringWithConstraints))
        |> List.append ("Route" :: [ ord.Route ])
        |> List.filter String.notEmpty


    let print logger ord =
        Logging.logDebugLazy
            logger
            (fun () -> ord |> toStringWithConstraints |> String.concat "\n" |> Events.OrderScenario)

        ord


    let toConsoleTable ord =
        ord
        |> toStringWithConstraints
        |> List.map (fun s -> s |> String.replace "[" "" |> String.replace "]_" "|" |> String.split "|")
        |> List.filter (List.length >> (=) 4)
        |> List.map (fun xs ->
            let v = xs[1] |> String.split " "

            {|
                ``1 - NAME`` = xs[0] |> String.trim
                ``2 - VARIABLE`` = v[0] |> String.trim
                ``3 - VALUE`` = v[1..] |> String.concat " " |> String.trim |> String.replace "]" ""
                ``4 - CONSTRAINTS`` = xs[2] |> String.trim |> String.replace "]" ""
                ``5 - CALCULATED`` = xs[3] |> String.trim |> String.replace "]" ""
            |}
        )
        |> ConsoleTables.from


    let printTable format = toConsoleTable >> ConsoleTables.write format


    let toConsoleTableString = toConsoleTable >> ConsoleTables.toMarkDownString


    /// <summary>
    /// Return an Order as a list of OrderVariables
    /// </summary>
    let toOrdVars ord =
        let adj_qty = (ord |> inf).Adjust |> Quantity.toOrdVar
        let ord_tme = ord.Duration |> Time.toOrdVar

        let sch_vars = ord.Schedule |> Schedule.toOrdVars |> (fun (f, t) -> [ f; t ] |> List.choose id)

        [
            adj_qty
            ord_tme
            yield! sch_vars
            yield! ord.Orderable |> Orderable.toOrdVars
        ]


    /// <summary>
    /// Create a new Order from a list of OrderVariables using
    /// an old Order.
    /// </summary>
    /// <param name="ovars">The list of OrderVariables</param>
    /// <param name="ord">The old Order</param>
    let fromOrdVars ovars ord =
        { (ord |> inf) with
            Adjust = ord.Adjust |> Quantity.fromOrdVar ovars
            Duration = ord.Duration |> Time.fromOrdVar ovars
            Schedule = ord.Schedule |> Schedule.fromOrdVars ovars
            Orderable = ord.Orderable |> Orderable.fromOrdVars ovars
        }


    /// The order with every order variable mapped by f.
    let mapOrdVars f ord = ord |> fromOrdVars (ord |> toOrdVars |> List.map f)


    /// <summary>
    /// Apply constraints to an Order
    /// </summary>
    /// <param name="ord">The Order</param>
    let applyConstraints ord =
        { (ord |> inf) with
            Adjust = ord.Adjust |> Quantity.applyConstraints
            Duration = ord.Duration |> Time.applyConstraints
            Schedule = ord.Schedule |> Schedule.applyConstraints
            Orderable = ord.Orderable |> Orderable.applyConstraints
        }


    let applyCalculatedConstraints ord = ord |> mapOrdVars OrderVariable.applyCalculatedConstraints


    /// Check whether every OrderVariable in an Order is unrestricted or only restricted to values above zero
    let areAllConstraintsNotApplied = toOrdVars >> List.forall OrderVariable.isConstraintsNotApplied


    /// Check whether at least one OrderVariable in an Order has constraints
    let hasConstraints = toOrdVars >> List.exists OrderVariable.hasConstraints


    /// Check whether all OrderVariables in an Order are within their constraints
    let isWithinConstraints useCalc =
        toOrdVars >> List.forall (OrderVariable.isWithinConstraints useCalc)


    /// Check whether there are OrderVariables in an Order that are not within their constraints
    /// and return those OrderVariables
    let checkConstraints useCalc =
        toOrdVars >> List.filter (OrderVariable.isWithinConstraints useCalc >> not)


    let setCalculatedConstraints ord = ord |> mapOrdVars OrderVariable.setCalculatedConstraints


    /// The order without calculated constraints.
    let withoutCalculatedConstraints ord = ord |> mapOrdVars OrderVariable.clearCalculatedConstraints


    /// The order with each variable taken over by take from the variable with the same name in from.
    /// A variable that from does not have stays as it is.
    let withVariablesOf take from ord =
        let byName = from |> toOrdVars |> OrderVariable.byName

        ord
        |> mapOrdVars (fun ovar ->
            match byName |> Map.tryFind ovar.Variable.Name with
            | Some other -> ovar |> take other
            | None -> ovar
        )


    /// The order with the calculated constraints of the variables with the same name in from.
    let withCalculatedConstraintsOf from ord =
        ord
        |> withVariablesOf
            (fun (other: OrderVariable) ovar -> { ovar with CalculatedConstraints = other.CalculatedConstraints })
            from


    /// Whether the order holds a dose count of 1, so that the whole preparation is one dose.
    let isOneDose ord =
        (ord |> inf).Orderable.DoseCount
        |> OrderVariable.Count.toOrdVar
        |> OrderVariable.getValSetValueUnit
        |> Option.exists (ValueUnit.getValue >> (=) [| 1N |])


    /// The orderable quantity of the order and of each component.
    let preparationQuantities (ord: Order) =
        [
            ord.Orderable.OrderableQuantity |> Quantity.toOrdVar
            yield! ord.Orderable.Components |> List.map (_.OrderableQuantity >> Quantity.toOrdVar)
        ]


    /// The names of the preparation variables: the orderable quantity, the orderable quantity, count and
    /// concentration of each component, and the orderable quantity and concentration of each item.
    let preparationNames (ord: Order) =
        [
            yield! ord |> preparationQuantities

            for c in ord.Orderable.Components do
                c.OrderableCount |> OrderVariable.Count.toOrdVar
                c.OrderableConcentration |> OrderVariable.Concentration.toOrdVar

                for i in c.Items do
                    i.OrderableQuantity |> Quantity.toOrdVar
                    i.OrderableConcentration |> OrderVariable.Concentration.toOrdVar
        ]
        |> List.map OrderVariable.getName
        |> Set.ofList


    /// The defined limits of every variable of an order.
    let definedLimits ord = ord |> toOrdVars |> List.map _.DefinedConstraints


    /// The moment an order starts.
    let startOf (ord: Order) =
        match ord.StartStop with
        | Start start
        | StartStop(start, _) -> start


    /// Copies the defined constraints from built, an order built from the same rule with the same id, to
    /// the variables of ord with the same name. A variable that built does not have keeps its constraints.
    /// The adjust quantity always keeps its own constraints, and so do the preparation variables when the
    /// dose count is not 1.
    let withDefinedLimitsOf built (ord: Order) =
        let adjust = ord |> getAdjust |> Quantity.toOrdVar |> OrderVariable.getName

        let fixedNames =
            if ord |> isOneDose then
                Set.singleton adjust
            else
                ord |> preparationNames |> Set.add adjust

        let take (other: OrderVariable) ovar =
            if fixedNames |> Set.contains (ovar |> OrderVariable.getName) then
                ovar
            else
                { ovar with DefinedConstraints = other.DefinedConstraints }

        ord |> withVariablesOf take built


    /// Sets the adjust quantity of an order to the value adjust in its defined and calculated constraints,
    /// and applies the defined constraints to it.
    let withAdjustValue adjust (ord: Order) =
        let setValue = OrderVariable.Constraints.setValues (Some adjust)

        let setConstraints (ovar: OrderVariable) =
            { ovar with
                DefinedConstraints = ovar.DefinedConstraints |> setValue
                CalculatedConstraints = ovar.CalculatedConstraints |> setValue
            }

        { ord with
            Adjust =
                ord.Adjust
                |> Quantity.apply (setConstraints >> OrderVariable.applyDefinedConstraints)
        }


    /// Whether every variable of an order that has constraints is solved. A variable without constraints
    /// is not checked. The order count is not checked either: dosing never sets how many times an order is
    /// dispensed, so the order count stays a range.
    let isSolved ord =
        let orderCount =
            ord.Orderable.OrderCount
            |> OrderVariable.Count.toOrdVar
            |> OrderVariable.getName

        ord
        |> toOrdVars
        |> List.filter OrderVariable.hasConstraints
        |> List.filter (OrderVariable.getName >> (<>) orderCount)
        |> List.forall OrderVariable.isSolved


    /// Whether the order is solved and every variable lies within its calculated constraints. A step or a
    /// percentile can leave a variable outside them; a recalculation then sets that variable back, and the
    /// values of this order are not added to the value lists of the recalculated order.
    let isReachable ord =
        ord |> isSolved
        && ord |> toOrdVars |> List.forall (OrderVariable.isWithinConstraints true)


    /// Whether the order has at most two components; only these orders get value lists.
    let hasAtMostTwoComponents ord = ord.Orderable.Components |> List.length <= 2


    /// The names of the components of an order.
    let components ord = ord.Orderable.Components |> List.map (_.Name >> Name.toString)


    /// The orderable quantity of the main component, the first component of the order.
    let mainComponentQuantity ord =
        ord.Orderable.Components
        |> List.tryHead
        |> Option.map (_.OrderableQuantity >> OrderVariable.Quantity.toOrdVar)


    /// Check whether every component orderable quantity is solved, so the composition of the preparation
    /// is set.
    let isComposed ord =
        ord.Orderable.Components
        |> List.forall (_.OrderableQuantity >> Quantity.toOrdVar >> _.Variable >> Variable.isSolved)


    /// Returns the order once per combination of the item concentrations of its components. Returns the
    /// order alone when there is at most one combination or more than maxCount.
    let splitPerConcentration maxCount setsBack (ord: Order) =
        let perCmp =
            ord.Orderable.Components
            |> List.map (Orderable.Component.concentrations setsBack)
        let count = perCmp |> List.fold (fun n cs -> n * (cs |> List.length)) 1

        if count <= 1 || count > maxCount then
            [ ord ]
        else
            perCmp
            |> List.combinations
            |> List.map (fun cmps -> { ord with Order.Orderable.Components = cmps })


    /// Joins the orders per concentration into one order. Each variable of orig gets the union of its
    /// ranges in ords, and the union of their calculated constraints when records is true. A variable named
    /// in hulls whose union is no value list gets the smallest range on an increment that holds every one of
    /// its ranges.
    let unionPerConcentration maxCount records hulls (orig: Order) (ords: Order list) =
        let byName = ords |> List.map (toOrdVars >> OrderVariable.byName)

        orig
        |> mapOrdVars (fun ovar ->
            let ovars = byName |> List.choose (Map.tryFind ovar.Variable.Name)
            let union = ovars |> OrderVariable.unionPerConcentration maxCount records ovar

            if
                hulls |> Set.contains ovar.Variable.Name
                && union.Variable |> Variable.isValSet |> not
            then
                { union with
                    OrderVariable.Variable.Values =
                        ovars |> List.map _.Variable.Values |> Variable.ValueRange.hullOnIncrement
                }
            else
                union
        )


    /// Whether the orders per concentration can be joined without a range on an increment that holds
    /// values none of the orders allows. That holds when each variable has the same range in every order,
    /// or when each of its ranges with a minimum, an increment and a maximum can be turned into a list of
    /// at most maxCount values. A value list and a range without an increment need no check, and neither
    /// does a variable named in except.
    let isListedUnion except maxCount (ords: Order list) =
        let isOnIncrement vr =
            [
                ValueRange.getMin >> Option.isSome
                ValueRange.getIncr >> Option.isSome
                ValueRange.getMax >> Option.isSome
            ]
            |> List.forall (fun f -> vr |> f)

        ords
        |> List.map toOrdVars
        |> List.transpose
        |> List.filter (fun ovars -> except |> Set.contains ovars.Head.Variable.Name |> not)
        |> List.forall (fun ovars ->
            match ovars |> List.map _.Variable.Values |> List.distinct with
            | [ _ ] -> true
            | vrs ->
                vrs
                |> List.forall (fun vr ->
                    vr |> isOnIncrement |> not
                    || vr |> ValueRange.tryToValueSet maxCount |> Option.isSome
                )
        )


    /// Check whether the orderable quantity and every component orderable quantity are within their
    /// constraints.
    let isPrepWithinConstraints ord =
        ord
        |> preparationQuantities
        |> List.forall (OrderVariable.isWithinConstraints true)


    /// Whether the rate of the order waits for its dose quantity: the rate of a timed or once timed
    /// order gets its values only once the dose quantity has one value.
    let rateWaits ord =
        ord.Schedule |> Schedule.hasTime && ord.Schedule |> Schedule.isContinuous |> not


    /// The names of the dose rates and adjusted dose rates of the order, its components and its items when
    /// the rate waits for its dose quantity, else the empty set. A waiting rate is a range until the dose
    /// quantity has one value, so a join per concentration holds it as a range.
    let waitingRateNames ord =
        if ord |> rateWaits |> not then
            Set.empty
        else
            [
                ord.Orderable.Dose
                for c in ord.Orderable.Components do
                    c.Dose
                    for i in c.Items do
                        i.Dose
            ]
            |> List.collect (fun d -> [ d.Rate |> Rate.toOrdVar; d.RateAdjust |> OrderVariable.RateAdjust.toOrdVar ])
            |> List.map _.Variable.Name
            |> Set.ofList


    /// The order with each waiting rate that is a value list turned into the range from its lowest to its
    /// highest value on the increment of its values, while the dose quantity has more than one value. A
    /// waiting rate then offers no values until the dose quantity has one value, and the rate stage still
    /// makes its list from the range.
    let waitingRatesToRanges ord =
        let waiting = ord |> waitingRateNames

        if
            waiting |> Set.isEmpty
            || ord.Orderable.Dose.Quantity |> Quantity.toOrdVar |> OrderVariable.isSolved
        then
            ord
        else
            ord
            |> mapOrdVars (fun ovar ->
                if waiting |> Set.contains ovar.Variable.Name then
                    { ovar with
                        OrderVariable.Variable.Values =
                            ovar.Variable.Values |> Variable.ValueRange.valueSetToRangeOnIncrement
                    }
                else
                    ovar
            )


    /// The order with each item orderable concentration that is a value list turned into the range from its
    /// lowest to its highest value, without an increment, while the order has more than one component and
    /// the orderable quantity has more than one value. An item orderable concentration then offers no values
    /// until the orderable quantity has one value.
    let orderableConcentrationsToRanges (ord: Order) =
        if
            ord.Orderable.Components |> List.length < 2
            || ord.Orderable.OrderableQuantity |> Quantity.toOrdVar |> OrderVariable.isSolved
        then
            ord
        else
            let names =
                [
                    for c in ord.Orderable.Components do
                        for i in c.Items do
                            (i.OrderableConcentration |> Concentration.toOrdVar).Variable.Name
                ]
                |> Set.ofList

            ord
            |> mapOrdVars (fun ovar ->
                if names |> Set.contains ovar.Variable.Name then
                    { ovar with
                        OrderVariable.Variable.Values = ovar.Variable.Values |> Variable.ValueRange.valueSetToMinMax
                    }
                else
                    ovar
            )


    /// The product volume, the word, the diluent volume and the diluent of a predilution, such as "3 mL verdund
    /// met 7 mL gluc 5%".
    let predilutionToString word (pd: ComponentPredilution) =
        let toString = ValueUnit.toStringDecimalDutchShortWithPrec -1
        $"%s{pd.MedVolume |> toString} %s{word} %s{pd.DiluentVolume |> toString} %s{pd.Diluent}"


    /// The id of a product in a product pick: the product id, followed by the solvent of its reconstitution and
    /// then by its predilution, such as "185663 water 3 mL + 7 mL gluc 5%", so that two reconstitutions or two
    /// predilutions of one product have different ids. The id uses the display text of the volumes, so a change
    /// of that text changes the stored pick ids.
    let pickId id (reconstitution: ComponentReconstitution option) (predilution: ComponentPredilution option) =
        let solvent =
            reconstitution
            |> Option.map (fun r -> $" %s{r.Solvent}")
            |> Option.defaultValue ""

        let predil =
            predilution
            |> Option.map (fun pd -> $""" %s{pd |> predilutionToString "+"}""")
            |> Option.defaultValue ""

        $"%s{id}%s{solvent}%s{predil}"


    /// The pick ids of the products that apply to the values of the components of an order.
    let productIds ord =
        (ord |> inf).Orderable.Components
        |> List.collect Orderable.Component.productsThatApply
        |> List.map (fun p -> pickId p.Id p.Reconstitution p.Predilution)
        |> List.toArray


    let hasValues ord =
        match (ord |> inf).Schedule with
        | Continuous _ ->
            [
                // The orderable dose rate is left out: it always has values or is solved.

                // the dose rate of the first item of the first component
                yield!
                    ord.Orderable.Components
                    |> List.tryHead
                    |> Option.bind (_.Items >> List.tryHead)
                    |> Option.map (_.Dose.Rate >> Rate.toOrdVar >> List.singleton)
                    |> Option.defaultValue []
                // the orderable concentration of the first item of the first component
                yield!
                    ord.Orderable.Components
                    |> List.tryHead
                    |> Option.bind (_.Items >> List.tryHead)
                    |> Option.map (_.OrderableConcentration >> Concentration.toOrdVar >> List.singleton)
                    |> Option.defaultValue []
            ]
            |> List.exists OrderVariable.hasValues
        | Discontinuous _ ->
            ord
            |> toOrdVars
            // TODO flesh out exact filtering criteria
            |> List.filter OrderVariable.hasConstraints
            |> List.filter (fun ovar ->
                let n = ovar.Variable.Name |> Name.toString

                n |> String.contains "_cmp_qty" |> not
                && n |> String.contains "_cmp_cnc" |> not
                && n |> String.contains "_orb_cnt" |> not
                && n |> String.contains "_orb_cnc" |> not
            )
            |> List.exists OrderVariable.hasValues
        | Timed _ ->
            let ordVars =
                [
                    yield!
                        match ord.Schedule |> Schedule.toOrdVars with
                        | Some frq, Some tme -> [ frq; tme ]
                        | _ -> []
                    // Leave out the orderable dose rate: it gets values only after the dose quantity is solved.
                    ord.Orderable.Dose.PerTime |> PerTime.toOrdVar
                    ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                    // the variables of the components
                    yield! ord.Orderable.Components |> List.collect Orderable.Component.toOrdVars
                ]
                // TODO flesh out exact filtering criteria
                |> List.filter OrderVariable.hasConstraints
                |> List.filter (fun ovar ->
                    let n = ovar.Variable.Name |> Name.toString

                    n |> String.contains "_cmp_qty" |> not
                    && n |> String.contains "_cmp_cnc" |> not
                    && n |> String.contains "_orb_cnt" |> not
                    && n |> String.contains "_orb_cnc" |> not
                )

            if ordVars |> List.isEmpty then
                ord.Orderable.Dose.Rate |> Rate.toOrdVar |> OrderVariable.isSolved |> not
            else
                ordVars |> List.exists OrderVariable.hasValues
        | Once ->
            ord
            |> toOrdVars
            // TODO flesh out exact filtering criteria
            |> List.filter OrderVariable.hasConstraints
            |> List.filter (fun ovar ->
                let n = ovar.Variable.Name |> Name.toString

                n |> String.contains "_cmp_qty" |> not
                && n |> String.contains "_cmp_cnc" |> not
                && n |> String.contains "_orb_cnt" |> not
                && n |> String.contains "_orb_qty" |> not
                && n |> String.contains "_orb_cnc" |> not
            )
            |> List.exists OrderVariable.hasValues
        | OnceTimed _ ->
            let ordVars =
                [
                    yield!
                        match ord.Schedule |> Schedule.toOrdVars with
                        | _, Some tme -> [ tme ]
                        | _ -> []
                    // Leave out the orderable dose rate: it gets values only after the dose quantity is solved.
                    ord.Orderable.Dose.PerTime |> PerTime.toOrdVar
                    ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                    // the variables of the components
                    yield! ord.Orderable.Components |> List.collect Orderable.Component.toOrdVars
                ]
                // TODO flesh out exact filtering criteria
                |> List.filter OrderVariable.hasConstraints
                |> List.filter (fun ovar ->
                    let n = ovar.Variable.Name |> Name.toString

                    n |> String.contains "_cmp_qty" |> not
                    && n |> String.contains "_cmp_cnc" |> not
                    && n |> String.contains "_orb_cnt" |> not
                    && n |> String.contains "_orb_cnc" |> not
                )

            if ordVars |> List.isEmpty then
                ord.Orderable.Dose.Rate |> Rate.toOrdVar |> OrderVariable.isSolved |> not
            else
                ordVars |> List.exists OrderVariable.hasValues


    let checkOrderDose pred op ord : bool =
        let checkRte rte = rte |> Rate.toOrdVar |> pred
        let checkQty qty = qty |> Quantity.toOrdVar |> pred
        let checkPtm ptm = ptm |> PerTime.toOrdVar |> pred

        let rates =
            [
                ord.Orderable.Dose.Rate

                // Only a continuous order calculates the item dose rates.
                if ord.Schedule.IsContinuous then
                    // only the item dose rates with constraints on the rate or the adjusted rate, and not only
                    // restricted to values above zero
                    yield!
                        ord.Orderable.Components
                        |> List.collect _.Items
                        |> List.map _.Dose
                        |> List.filter (fun d ->
                            d.Rate |> Rate.isNonZeroPositive |> not
                            && (d.Rate |> Rate.hasConstraints || d.RateAdjust |> RateAdjust.hasConstraints)
                        )
                        |> List.map _.Rate
            ]

        let qty =
            [
                ord.Orderable.Dose.Quantity
                for cmp in ord.Orderable.Components do
                    cmp.Dose.Quantity

                    for itm in cmp.Items do
                        if
                            itm.Dose.Quantity |> Quantity.isNonZeroPositive |> not
                            && (itm.Dose.Quantity |> Quantity.hasConstraints
                                || itm.Dose.QuantityAdjust |> QuantityAdjust.hasConstraints)
                        then
                            itm.Dose.Quantity
            ]

        let ptm =
            [
                ord.Orderable.Dose.PerTime
                for cmp in ord.Orderable.Components do
                    cmp.Dose.PerTime

                    for itm in cmp.Items do
                        if
                            itm.Dose.PerTime |> PerTime.isNonZeroPositive |> not
                            && (itm.Dose.PerTime |> PerTime.hasConstraints
                                || itm.Dose.PerTimeAdjust |> PerTimeAdjust.hasConstraints)
                        then
                            itm.Dose.PerTime
            ]

        let isOr = true |> op <| false

        match ord.Schedule with
        | Continuous tme ->
            tme |> Time.toOrdVar |> pred
            && if isOr then
                   rates |> List.exists checkRte
               else
                   rates |> List.forall checkRte
        | Timed(freq, tme) ->
            tme |> Time.toOrdVar |> pred
            && (if isOr then
                    rates |> List.exists checkRte
                else
                    rates |> List.forall checkRte)
            && freq |> Frequency.toOrdVar |> pred
            && (if isOr then
                    qty |> List.exists checkQty
                else
                    qty |> List.forall checkQty)
               |> op
               <| if isOr then
                      ptm |> List.exists checkPtm
                  else
                      ptm |> List.forall checkPtm
        | Discontinuous freq ->
            freq |> Frequency.toOrdVar |> pred
            && (if isOr then
                    qty |> List.exists checkQty
                else
                    qty |> List.forall checkQty)
               |> op
               <| if isOr then
                      ptm |> List.exists checkPtm
                  else
                      ptm |> List.forall checkPtm
        | Once -> qty |> List.forall checkQty
        | OnceTimed tme ->
            tme |> Time.toOrdVar |> pred
            && (if isOr then
                    rates |> List.exists checkRte
                else
                    rates |> List.forall checkRte)
            && if isOr then
                   qty |> List.exists checkQty
               else
                   qty |> List.forall checkQty


    let doseIsSolved = checkOrderDose OrderVariable.isSolved (&&)


    let doseHasValues = checkOrderDose OrderVariable.hasValues (||)


    /// <summary>
    /// Sets the orderable quantity and the component orderable quantities of an order to one increment from
    /// incrs, so that each component quantity has at most maxCount values when possible.
    /// </summary>
    /// <param name="logger">The logger</param>
    /// <param name="maxCount">The maximum number of values</param>
    /// <param name="incrs">The increments to choose from</param>
    /// <param name="ord">The Order</param>
    let increaseQuantityIncrement logger maxCount incrs ord =
        { (ord |> inf) with Orderable = ord.Orderable |> Orderable.increaseQuantityIncrement logger maxCount incrs }


    /// Whether the norm dose can be set: the dose quantity, or the dose rate of a continuous order, has a
    /// value set.
    let canSetNormDose ord =
        if ord.Schedule |> Schedule.isContinuous then
            ord.Orderable.Dose.Rate |> Rate.toOrdVar |> OrderVariable.hasValues
        else
            ord.Orderable.Dose.Quantity |> Quantity.toOrdVar |> OrderVariable.hasValues


    let hasNormDose ord =
        if ord |> hasAtMostTwoComponents |> not then
            false
        else
            match ord.Schedule with
            | Once
            | OnceTimed _ ->
                (ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.hasNormValue, ord.Orderable.Components)
                ||> List.fold (fun acc cmp ->
                    if acc then
                        true
                    else
                        (cmp.Dose.QuantityAdjust |> QuantityAdjust.hasNormValue, cmp.Items)
                        ||> List.fold (fun acc itm ->
                            if acc then
                                true
                            else
                                itm.Dose.QuantityAdjust |> QuantityAdjust.hasNormValue
                        )
                )
            | Discontinuous _
            | Timed _ ->
                (ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.hasNormValue
                 || ord.Orderable.Dose.PerTimeAdjust |> PerTimeAdjust.hasNormValue,
                 ord.Orderable.Components)
                ||> List.fold (fun acc cmp ->
                    if acc then
                        true
                    else
                        (cmp.Dose.QuantityAdjust |> QuantityAdjust.hasNormValue
                         || cmp.Dose.PerTimeAdjust |> PerTimeAdjust.hasNormValue,
                         cmp.Items)
                        ||> List.fold (fun acc itm ->
                            if acc then
                                true
                            else
                                itm.Dose.QuantityAdjust |> QuantityAdjust.hasNormValue
                                || itm.Dose.PerTimeAdjust |> PerTimeAdjust.hasNormValue
                        )
                )
            | Continuous _ ->
                (ord.Orderable.Dose.RateAdjust |> RateAdjust.hasNormValue, ord.Orderable.Components)
                ||> List.fold (fun acc cmp ->
                    if acc then
                        true
                    else
                        (cmp.Dose.RateAdjust |> RateAdjust.hasNormValue, cmp.Items)
                        ||> List.fold (fun acc itm ->
                            if acc then
                                true
                            else
                                itm.Dose.RateAdjust |> RateAdjust.hasNormValue
                        )
                )


    let setMedianDoseValue ord =
        match ord.Schedule with
        | Once
        | OnceTimed _ ->
            { ord with Order.Orderable.Dose.Quantity = ord.Orderable.Dose.Quantity |> Quantity.setMedianValue }
        | Discontinuous frq
        | Timed(frq, _) ->
            if frq |> Frequency.isSolved |> not then
                ord
            else
                { ord with Order.Orderable.Dose.Quantity = ord.Orderable.Dose.Quantity |> Quantity.setMedianValue }
        | Continuous _ -> { ord with Order.Orderable.Dose.Rate = ord.Orderable.Dose.Rate |> Rate.setMedianValue }


    /// An order variable that only the equations use, with the maximum max and the values vs as its constraints.
    /// The order does not hold it.
    let equationOnlyVariable name max vs =
        let cs = OrderVariable.Constraints.create None None max vs

        OrderVariable.create name None None max vs cs cs


    /// The value 1 times.
    let oneTimes = Units.Count.times |> ValueUnit.singleWithValue 1N


    /// The share of the orderable in itself: the constant value 1 times, which the shares of the components
    /// add up to.
    let orderableShare (ord: Order) =
        let name =
            [ ord.Id |> Id.toString; ord.Orderable.Name |> Name.toString ]
            |> Name.create
            |> Name.add Mapping.Literals.orb
            |> Name.add Mapping.Literals.cnc

        oneTimes |> ValueRange.ValueSet.create |> Some |> equationOnlyVariable name None


    /// The schedule count: the administration time times the frequency, at most 1 times, so that one
    /// administration ends before the next starts. Only the equations of a timed order use it.
    let scheduleCount (ord: Order) =
        let name =
            [ ord.Id |> Id.toString ]
            |> Name.create
            |> Name.add Mapping.Literals.sch
            |> Name.add Mapping.Literals.cnt

        let max = oneTimes |> ValueRange.Maximum.create true |> Some

        equationOnlyVariable name max None


    /// <summary>Maps an order to order equations with a sum mapping and a product mapping.</summary>
    /// <param name="eqMapping">The sum equation mapping and the product equation mapping</param>
    /// <param name="ord">The Order</param>
    /// <returns>A list of OrderEquations</returns>
    /// <exception cref="System.Collections.Generic.KeyNotFoundException">
    /// When a mapping names a variable that is not a variable of the order, the orderable share or the
    /// schedule count.
    /// </exception>
    let mapToOrderEquations eqMapping ord =
        let ovars = (ord |> toOrdVars) @ [ ord |> orderableShare; ord |> scheduleCount ]

        let toEquations operator mapping =
            let eqs, create =
                match mapping with
                | SumMapping eqs -> eqs, OrderSumEquation
                | ProductMapping eqs -> eqs, OrderProductEquation

            let find name =
                match ovars |> List.tryFind (fun v -> v.Variable.Name |> Name.toString = name) with
                | Some v -> v
                | None ->
                    let name =
                        if name |> String.isNullOrWhiteSpace then
                            "'empty string'"
                        else
                            name

                    raise (
                        KeyNotFoundException
                            $"cannot find %s{name} from\n%A{mapping}\nin %s{ovars |> OrderVariable.getNames}"
                    )

            eqs
            |> List.map (String.replace "=" operator)
            |> List.map (String.split operator >> List.map String.trim >> List.filter String.notEmpty)
            |> List.map (fun names ->
                match names with
                | y :: xs ->
                    let y = y |> find
                    let xs = xs |> List.map find
                    // A sum adds only the variables in the unit group of its result.
                    let xs =
                        if operator = "+" then
                            xs |> List.filter (OrderVariable.eqsUnitGroup y)
                        else
                            xs

                    (y, xs) |> create
                | _ -> invalidOp $"cannot map %A{eqs}"
            )

        let sumEqs, prodEqs = eqMapping

        sumEqs |> toEquations "+" |> List.append (prodEqs |> toEquations "*")


    /// <summary>
    /// Map a list of OrderEquations to an Order
    /// </summary>
    /// <param name="ord">The Order</param>
    /// <param name="eqs">The list of OrderEquations</param>
    let mapFromOrderEquations ord eqs =
        let ovars =
            eqs
            |> List.collect (fun e ->
                match e with
                | OrderProductEquation(y, xs)
                | OrderSumEquation(y, xs) -> y :: xs
            )
            |> List.distinct
            |> List.map OrderVariable.setUnit

        ord |> fromOrdVars ovars


    let logOrder logger minMax msg ord =
        // Build the console table lazily: it is expensive, so it is only built when the logger takes an
        // informative message.
        Logging.logInfoLazy
            logger
            (fun () ->
                let s = ord |> toConsoleTableString
                let m = if minMax then "Min/Max" else "All Values"

                $"""
== {msg} {m} ==
{s}
== End of Table ==
"""
                |> Events.OrderScenario
            )


    /// The equation mapping for the schedule of an order.
    let equationMapping ord =
        match ord.Schedule with
        | Once -> Mapping.Literals.once
        | Continuous _ -> Mapping.Literals.continuous
        | OnceTimed _ -> Mapping.Literals.onceTimed
        | Discontinuous _ -> Mapping.Literals.discontinuous
        | Timed _ -> Mapping.Literals.timed
        |> Mapping.getEqsMapping ord


    /// The equations of an order, from the equation mapping of its schedule.
    let equations ord = ord |> mapToOrderEquations (ord |> equationMapping)


    /// <summary>
    /// Solves an order. After each solve the item concentrations are narrowed to the products that apply,
    /// and the order is solved again when that removed a value.
    /// </summary>
    /// <param name="msg">A message for logging</param>
    /// <param name="minMax">Whether to solve only for the minimum and maximum</param>
    /// <param name="printErr">Whether to print the error</param>
    /// <param name="logger">The logger</param>
    /// <param name="ord">The Order</param>
    /// <returns>
    /// The solved Order, or the Order with the error messages. An exception of the solver is returned as
    /// an UnexpectedException message.
    /// </returns>
    let rec solve msg minMax printErr logger (ord: Order) =
        let logOrder = logOrder logger minMax
        ord |> logOrder msg

        // Narrow the item concentrations to the products that still apply, and solve again when that
        // removes a value.
        let narrow ord =
            ord.Orderable
            |> Orderable.narrowToProducts
            |> function
                | Error errs ->
                    Error(
                        ord,
                        errs
                        |> List.map Informedica.GenSolver.Lib.Types.Exceptions.ValueRangeEmptyValueSet
                    )
                | Ok(false, _) -> ord |> Ok
                | Ok(true, orb) -> { ord with Order.Orderable = orb } |> solve "Products" minMax printErr logger

        let oEqs = ord |> equations

        try
            oEqs
            |> Solver.mapToSolverEqs
            |> fun eqs ->
                if minMax then
                    eqs |> Solver.solveMinMax logger
                else
                    eqs |> Solver.solve logger
            |> function
                | Ok eqs -> eqs |> Solver.mapToOrderEqs oEqs |> mapFromOrderEquations ord |> narrow
                | Error(eqs, m) ->
                    eqs
                    |> Solver.mapToOrderEqs oEqs
                    |> mapFromOrderEquations ord
                    |> fun ord ->
                        if printErr then
                            Logging.logDebugLazy
                                logger
                                (fun () ->
                                    $"""Solve errored with: {m}
{ord |> toString |> List.mapi (sprintf "%i. %s") |> String.concat "\n"}"""
                                    |> Events.OrderScenario
                                )

                        Error(ord, m)
        with exn ->
            if printErr then
                Logging.logDebugLazy
                    logger
                    (fun () ->
                        $"""Solve errored with: {exn.Message}
{oEqs
 |> mapFromOrderEquations ord
 |> toString
 |> List.mapi (sprintf "%i. %s")
 |> String.concat "\n"}"""
                        |> Events.OrderScenario
                    )

            let msg = [ exn |> Informedica.GenSolver.Lib.Types.Exceptions.UnexpectedException ]

            Error(ord, msg)
        |> function
            | Ok ord ->
                ord |> logOrder "Finished Solving"
                ord |> Ok
            | Error(ord, msgs) ->
                let msg = $"Finished with {msgs |> List.length} Errors"
                ord |> logOrder msg
                (ord, msgs) |> Error


    /// <summary>
    /// Solve an Order for only the minimum and maximum values
    /// </summary>
    /// <param name="msg">A message for logging</param>
    /// <param name="printErr">Whether to print the error</param>
    /// <param name="logger">The logger</param>
    let solveMinMax msg printErr logger = solve msg true printErr logger


    /// <summary>
    /// Solve an Order for all values
    /// </summary>
    /// <param name="msg">A message for logging</param>
    /// <param name="printErr">Whether to print the error</param>
    /// <param name="logger">The logger</param>
    let solveOrder msg printErr logger = solve msg false printErr logger


    /// The rounded steps from 0.1 to 500 in unit u, up to and including maxStep. An increment is raised
    /// along these steps, and a prune keeps their multiples.
    let roundedSteps maxStep u =
        [ 1N / 10N; 1N / 2N; 1N; 5N; 10N; 50N; 100N; 500N ]
        |> List.filter (fun step -> step <= maxStep)
        |> List.map (ValueUnit.singleWithUnit u)


    /// The rounded steps of a quantity in mL, up to 50 mL.
    let quantitySteps = roundedSteps 50N Units.Volume.milliLiter


    /// The rounded steps of a rate in mL/uur, up to 10 mL/uur.
    let rateSteps = roundedSteps 10N (Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour)


    /// The increments a quantity in mL is raised along.
    let quantityIncrements = quantitySteps |> List.map ValueRange.Increment.create


    /// Raises the increment of the orderable dose quantity to a step in incrs that is a multiple of the
    /// increment of the orderable quantity. This applies only when the dose count has no value set. With a
    /// value set, the dose quantity is the orderable quantity divided by the dose count and follows the
    /// increment of the components. A dose quantity that already has at most maxCount values keeps its
    /// increment.
    let increaseDoseQuantityIncrement maxCount incrs (ord: Order) =
        let countHasValues =
            ord.Orderable.DoseCount
            |> OrderVariable.Count.toOrdVar
            |> OrderVariable.getValSetValueUnit
            |> Option.isSome

        if countHasValues then
            ord
        else
            let baseValue incr =
                incr |> ValueRange.Increment.toValueUnit |> ValueUnit.getBaseValue

            let incrs =
                match
                    ord.Orderable.OrderableQuantity
                    |> Quantity.toOrdVar
                    |> OrderVariable.getVar
                    |> _.Values
                    |> ValueRange.getIncr
                with
                | Some orbIncr ->
                    incrs
                    |> List.filter (fun incr ->
                        Array.allPairs (incr |> baseValue) (orbIncr |> baseValue)
                        |> Array.forall (fun (i, o) -> i |> BigRational.isMultiple o)
                    )
                | None -> incrs

            let dose =
                { ord.Orderable.Dose with
                    Quantity = ord.Orderable.Dose.Quantity |> Quantity.increaseIncrement maxCount incrs
                }

            { ord with Orderable = { ord.Orderable with Dose = dose } }


    /// <summary>
    /// Raises the increment of the orderable quantity and the component quantities, then the increment of
    /// the dose quantity, and solves for the minimum and maximum after each step. Fewer possible values
    /// make the calculation faster. A continuous order, and an order with an orderable quantity in a unit
    /// that is not a volume, are returned unchanged. When a step cannot be solved, the order before that
    /// step is returned.
    /// </summary>
    /// <param name="logger">The OrderLogger to use</param>
    /// <param name="maxQtyCount">The maximum count of the Orderable Quantity</param>
    /// <param name="ord">The Order to increase the increment of</param>
    let increaseIncrements logger maxQtyCount ord =
        let maxQtyCount = maxQtyCount |> BigRational.fromInt

        if (ord |> inf).Schedule |> Schedule.isContinuous then
            ord
        else
            let orbQty = ord.Orderable.OrderableQuantity |> Quantity.toOrdVar
            // TODO: use the increments from the constraints
            // Only raise the increment for a volume unit.
            if
                orbQty.Variable
                |> Variable.getUnit
                |> Option.map (ValueUnit.Group.unitToGroup >> (=) Group.VolumeGroup >> not)
                |> Option.defaultValue false
            then
                ord
            else
                let incrOrd = ord |> increaseQuantityIncrement logger maxQtyCount quantityIncrements

                if ord = incrOrd then
                    Ok ord
                else
                    incrOrd |> Events.OrderIncreaseQuantityIncrement |> Logging.logInfo logger

                    incrOrd |> solveMinMax "Increase Quantity Increment" false logger
                |> function
                    | Error(_, errs) ->
                        Logging.logDebugLazy
                            logger
                            (fun () ->
                                $"""Could not increase orderable quantity increment:
{errs |> List.map string |> String.concat "\n"}"""
                                |> Events.OrderScenario
                            )

                        ord // the order before the increase
                    | Ok ord ->
                        // Then raise the dose quantity increment to a multiple of the orderable quantity increment.
                        let doseOrd = ord |> increaseDoseQuantityIncrement maxQtyCount quantityIncrements

                        if doseOrd = ord then
                            ord
                        else
                            doseOrd
                            |> solveMinMax "Increase Dose Quantity Increment" false logger
                            |> Result.defaultValue ord
        |> Ok


    /// The rounded steps a pruned quantity or rate keeps the multiples of, in mL and in mL/uur.
    let pruneSteps = quantitySteps @ rateSteps


    /// Holds the default maximum numbers of values a pruned variable keeps and returns the maximum for an order by its
    /// schedule and number of components.
    module ValueCaps =


        /// The default caps an order is pruned with.
        let defaults =
            {
                Continuous = 100
                ContinuousMax = 1_000
                Discontinuous = 10
                DiscontinuousMaxSingle = 100
                DiscontinuousMaxMultiple = 20
                TimedFew = 10
                TimedMaxFew = 20
                TimedMany = 5
            }


        /// The same cap n for every schedule.
        let all n =
            {
                Continuous = n
                ContinuousMax = n
                Discontinuous = n
                DiscontinuousMaxSingle = n
                DiscontinuousMaxMultiple = n
                TimedFew = n
                TimedMaxFew = n
                TimedMany = n
            }


        /// The cap for an order, by its schedule and number of components.
        let capOf caps useMaxNumberOfValues ord =
            let count = ord.Orderable.Components |> List.length

            match ord.Schedule with
            | Continuous _ ->
                if useMaxNumberOfValues then
                    caps.ContinuousMax
                else
                    caps.Continuous
            | Once
            | Discontinuous _ ->
                if not useMaxNumberOfValues then caps.Discontinuous
                elif count > 1 then caps.DiscontinuousMaxMultiple
                else caps.DiscontinuousMaxSingle
            | OnceTimed _
            | Timed _ ->
                if count > 2 then caps.TimedMany
                elif useMaxNumberOfValues then caps.TimedMaxFew
                else caps.TimedFew


    /// <summary>
    /// Turns the min, incr and max ranges of the component orderable quantities, the orderable dose
    /// quantity and the orderable dose rate into value lists, one variable at a time, and solves the order
    /// after each.
    /// </summary>
    /// <remarks>
    /// The component quantities, the dose quantity and the rate are pruned to rounded steps. The time
    /// of a timed order is left free, so the rate determines how long the dose quantity runs.
    /// </remarks>
    /// <param name="caps">The maximum number of values a pruned variable keeps, per schedule</param>
    /// <param name="useMaxNumberOfValues">Whether to use the larger Max caps</param>
    /// <param name="skipRate">Whether to skip the orderable dose rate, to expand a timed order in stages</param>
    /// <param name="logger">The logger</param>
    /// <param name="original">An earlier order whose values are added to the value lists when it is reachable</param>
    /// <param name="ord">The Order</param>
    /// <returns>The order with values, or the last order that solved, with the messages</returns>
    let minIncrMaxToValues caps useMaxNumberOfValues skipRate logger original ord =
        let original = original |> Option.filter isReachable

        let originals =
            original
            |> Option.map (toOrdVars >> OrderVariable.byName)
            |> Option.defaultValue Map.empty

        let includeOriginal (ovar: OrderVariable) =
            match originals |> Map.tryFind ovar.Variable.Name with
            | Some o -> ovar |> OrderVariable.includeOriginalValue o
            | None -> ovar

        let mutable isSolved = false

        let rec loop ord =
            // The flag makes sure that only one order variable is set to values before the order is solved.
            let mutable flag = false

            let ovars =
                // only the variables with a natural increment:
                // - component orderable quantities
                // - orderable dose quantity
                // - orderable dose rate (unless skipRate is true)
                [
                    yield! ord.Orderable.Components |> List.map (_.OrderableQuantity >> Quantity.toOrdVar)
                    ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                    if not skipRate then
                        ord.Orderable.Dose.Rate |> Rate.toOrdVar
                ]
                |> List.map (fun ovar ->
                    if
                        flag
                        || ovar.DefinedConstraints.Incr |> Option.isNone
                        || ovar.Variable |> Variable.isMinIncrMax |> not
                    then
                        ovar
                    else
                        flag <- true

                        let n = ord |> ValueCaps.capOf caps useMaxNumberOfValues |> Some

                        ovar
                        |> OrderVariable.minIncrMaxToValues pruneSteps n
                        |> fun ovar ->
                            Events.MinIncrMaxToValues ovar |> Logging.logInfo logger
                            ovar
                )

            if not flag then
                Ok ord
            else
                ord
                |> fromOrdVars ovars
                |> solveOrder "Min Incr Max to Values" true logger // could possibly restrict to solve variable
                |> function
                    | Ok ord ->
                        isSolved <- true
                        loop ord
                    | Error err ->
                        (err |> snd |> List.map (sprintf "%A") |> String.concat "\n", err |> fst)
                        |> Exceptions.OrderCouldNotBeSolved
                        |> Logging.logError logger

                        // the order before the values that could not be solved
                        Error(ord, err |> snd)

        ord
        |> loop
        |> Result.bind (fun ord ->
            // make sure that an order is solved at least once
            if not isSolved then
                ord |> solveOrder "Min Incr Max to Values final Loop" true logger
            else
                Ok ord
        )
        // Add the original values only after every value list is made, so that no list is pruned from a
        // range that the original values widened.
        |> Result.bind (fun ord ->
            match original with
            | None -> Ok ord
            | Some _ -> ord |> mapOrdVars includeOriginal |> solveOrder "Original values" true logger
        )


    let solveNormDose logger ord =
        let normDoseOrd = ord |> setMedianDoseValue

        if normDoseOrd = ord then
            ord |> Ok
        else
            normDoseOrd |> solveMinMax "Solve Normal Dose" false logger


    let setDoseUnit sn du ord =
        { (ord |> inf) with Orderable = ord.Orderable |> Orderable.setDoseUnit sn du }


    let calcMinMax logger = solveMinMax "Calc Min Max" true logger


    let pickNearestHigherElseLowerComponentQuantity logger ord =
        let newOrd =
            { (ord |> inf) with
                Order.Orderable.Components =
                    ord.Orderable.Components
                    |> List.map Orderable.Component.pickNearestHigherElseLower
            }

        if newOrd = ord then
            ord |> Ok
        else
            newOrd |> solve "pick nearest cmp quantity" false false logger


    /// Prints an order as prescription, preparation and administration, as rows of text blocks or as text, with the
    /// reconstitution and predilution of its product.
    module Print =

        open Informedica.GenOrder.Lib


        let wrap tb ovars s =
            if ovars |> List.forall (OrderVariable.isWithinConstraints false) then
                s |> Valid
            else
                s |> tb


        let unwrap tb =
            match tb with
            | Valid s
            | Caution s
            | Warning s
            | Alert s -> s


        let textBlockIsEmpty (tb: TextBlock) =
            match tb with
            | Valid s
            | Caution s
            | Warning s
            | Alert s -> s |> String.isNullOrWhiteSpace


        let textBlockWithParens tb =
            match tb with
            | Valid s
            | Caution s
            | Warning s
            | Alert s ->
                if s |> String.isNullOrWhiteSpace then
                    tb
                else
                    let s = $"({s})"

                    match tb with
                    | Valid _ -> s |> Valid
                    | Caution _ -> s |> Caution
                    | Warning _ -> s |> Warning
                    | Alert _ -> s |> Alert


        /// The solvent volume and the solvent of the reconstitution, such as "10 mL NaCl 0,9%", when exactly one
        /// product applies and that product is reconstituted.
        let reconstitutionText (products: ComponentProduct list) =
            match products with
            | [ { Reconstitution = Some r } ] ->
                let vol = r.SolventVolume |> ValueUnit.toStringDecimalDutchShortWithPrec -1
                Some $"%s{vol} %s{r.Solvent}"
            | _ -> None


        /// The preparation row with the text "oplossen in" and the solvent volume and the solvent in the first
        /// column, when exactly one product applies and that product is reconstituted. Returns no row otherwise.
        let printReconstitution products =
            match products |> reconstitutionText with
            | Some text ->
                [|
                    [| $"oplossen in %s{text}" |> Valid; "" |> Valid; "" |> Valid; "" |> Valid |]
                |]
            | None -> [||]


        /// The product volume, the diluent volume and the diluent of the predilution joined by a word, such as
        /// "3 mL verdund met 7 mL gluc 5%", when exactly one product applies and that product is pre-diluted.
        let predilutionText word (products: ComponentProduct list) =
            match products with
            | [ { Predilution = Some pd } ] -> pd |> predilutionToString word |> Some
            | _ -> None


        /// The preparation row such as "3 mL verdunnen met 7 mL gluc 5%" in the first column, when exactly one
        /// product applies and that product is pre-diluted. Returns no row otherwise.
        let printPredilution products =
            match products |> predilutionText "verdunnen met" with
            | Some text -> [| [| text |> Valid; "" |> Valid; "" |> Valid; "" |> Valid |] |]
            | None -> [||]


        let printPrep printMd sns (ord: Order) =
            let hasCompQty =
                // Print the component quantity only when the first component has a single quantity above 1.
                ord.Orderable.Components
                |> List.tryHead
                |> Option.bind (fun cmp ->
                    cmp.ComponentQuantity
                    |> Quantity.toOrdVar
                    |> OrderVariable.getValSetValueUnit
                    |> Option.bind (fun vu ->
                        vu
                        |> ValueUnit.getValue
                        |> Array.tryExactlyOne
                        |> Option.map (fun br -> br > 1N)
                    )
                )
                |> Option.defaultValue false

            ord.Orderable.Components
            |> List.toArray
            |> Array.mapi (fun i1 c ->
                let cmpQty =
                    c
                    |> Orderable.Component.Print.componentOrderableQuantityTo printMd -1
                    |> wrap
                        Caution
                        [
                            yield! c.Items |> List.map (_.OrderableConcentration >> Concentration.toOrdVar)
                            c.OrderableConcentration |> Concentration.toOrdVar
                            c.OrderableQuantity |> Quantity.toOrdVar
                        ]

                let cItms =
                    c.Items
                    |> List.filter (fun i -> sns |> Array.exists (String.equalsCapInsens (i.Name |> Name.toString)))
                    |> List.toArray

                [|
                    c |> Orderable.Component.productsThatApply |> printReconstitution
                    c |> Orderable.Component.productsThatApply |> printPredilution

                    if i1 > 0 || cItms |> Array.isEmpty then
                        [|
                            [|
                                if cmpQty |> textBlockIsEmpty |> not then
                                    if i1 = 0 && cItms |> Array.isEmpty |> not then
                                        c.Form |> Valid
                                    else
                                        $"{c.Form} ({c.Name |> Name.toString})" |> Valid

                                    cmpQty
                                    "" |> Valid
                                    "" |> Valid
                            |]
                        |]
                    else
                        cItms
                        |> Array.mapi (fun i2 itm ->
                            [|
                                if cmpQty |> textBlockIsEmpty |> not then
                                    if i1 = 0 && i2 = 0 then
                                        c.Form |> Valid

                                        c
                                        |> Orderable.Component.Print.componentOrderableQuantityTo printMd -1
                                        |> wrap
                                            Warning
                                            [
                                                itm.OrderableConcentration |> Concentration.toOrdVar
                                                c.OrderableQuantity |> Quantity.toOrdVar
                                            ]
                                    else
                                        "" |> Valid
                                        "" |> Valid

                                    let itmConc =
                                        itm
                                        |> Orderable.Item.Print.itemComponentConcentrationTo true -1
                                        // Uses the markdown format without the markup, so the concentration is not shown as a value.
                                        |> String.replace "#" ""
                                        |> String.replace "|" ""
                                        |> wrap Warning [ itm.ComponentConcentration |> Concentration.toOrdVar ]

                                    if itmConc |> textBlockIsEmpty |> not then
                                        itm.Name |> Name.toString |> Valid
                                        itmConc

                                    if hasCompQty then
                                        let itmQty = itm.ComponentQuantity |> Quantity.toValueUnitString -1
                                        let cmpQty = c.ComponentQuantity |> Quantity.toValueUnitString -1
                                        $"({itmQty}/{cmpQty})" |> Valid

                            |]
                        )
                |]
            )
            |> Array.collect id
            |> Array.collect id


        let printOrderToTableFormat useAdj printMd sns ord =

            let findItem sn =
                ord.Orderable.Components
                |> List.collect _.Items
                |> List.tryFind (fun i -> i.Name |> Name.toString |> String.equalsCapInsens sn)

            let itms = sns |> Array.filter String.notEmpty |> Array.choose findItem

            let cmpName =
                ord.Orderable.Components
                |> List.tryHead
                |> Option.map (_.Name >> Name.toString)
                |> Option.defaultValue ""

            let withParens s = if s |> String.isNullOrWhiteSpace then s else $"({s})"

            let addPerDosis s = if s |> String.isNullOrWhiteSpace then s else $"{s}/dosis"

            let freq =
                let tb =
                    if
                        ord.Schedule
                        |> Schedule.getFrequency
                        |> Option.map (Frequency.toOrdVar >> OrderVariable.isWithinConstraints false)
                        |> Option.defaultValue true
                    then
                        Valid
                    else
                        Warning

                ord.Schedule |> Schedule.Print.frequencyTo printMd |> tb

            let tme =
                let tb =
                    if
                        ord.Schedule
                        |> Schedule.getTime
                        |> Option.map (Time.toOrdVar >> OrderVariable.isWithinConstraints false)
                        |> Option.defaultValue true
                    then
                        Valid
                    else
                        Caution

                ord.Schedule |> Schedule.Print.timeToString 2 |> tb

            let pres =
                match ord.Schedule with
                | Continuous _ ->
                    if itms |> Array.isEmpty then
                        [|
                            [|
                                if cmpName |> String.notEmpty then
                                    cmpName |> Valid

                                // the orderable dose quantity
                                ord.Orderable
                                |> Orderable.Print.doseQuantityTo printMd -1
                                |> wrap
                                    Alert
                                    [
                                        ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                                        ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                    ]

                                // the orderable dose adjust quantity
                                if useAdj then
                                    ord.Orderable
                                    |> Orderable.Print.doseQuantityAdjustTo printMd 2
                                    |> wrap
                                        Alert
                                        [
                                            ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                                            ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                        ]

                                    // orderable dose rate adjust
                                    ord.Orderable
                                    |> Orderable.Print.doseRateAdjustTo printMd 3
                                    |> wrap
                                        Alert
                                        [
                                            ord.Orderable.Dose.Rate |> Rate.toOrdVar
                                            ord.Orderable.Dose.RateAdjust |> RateAdjust.toOrdVar
                                        ]

                                    if ord.Orderable.Dose.RateAdjust |> RateAdjust.isSolved then
                                        ord.Orderable.Dose
                                        |> Dose.Print.doseRateAdjustConstraints 3
                                        |> withParens
                                        |> Valid
                                else
                                    // orderable dose rate
                                    ord.Orderable
                                    |> Orderable.Print.doseRateTo printMd -1
                                    |> wrap Alert [ ord.Orderable.Dose.Rate |> Rate.toOrdVar ]

                                    if ord.Orderable.Dose.Rate |> Rate.isSolved then
                                        ord.Orderable.Dose |> Dose.Print.doseRateConstraints 3 |> withParens |> Valid
                            |]
                        |]
                    else
                        itms
                        |> Array.map (fun itm ->
                            [|
                                itm.Name |> Name.toString |> Valid

                                // the item dose rate
                                if useAdj then
                                    itm
                                    |> Orderable.Item.Print.itemDoseRateAdjustTo printMd 3
                                    |> wrap
                                        Alert
                                        [ itm.Dose.Rate |> Rate.toOrdVar; itm.Dose.RateAdjust |> RateAdjust.toOrdVar ]

                                    if itm.Dose.RateAdjust |> RateAdjust.isSolved then
                                        itm.Dose |> Dose.Print.doseRateAdjustConstraints 3 |> withParens |> Valid
                                else
                                    itm
                                    |> Orderable.Item.Print.itemDoseRateTo printMd 3
                                    |> wrap Alert [ itm.Dose.Rate |> Rate.toOrdVar ]

                                    if itm.Dose.Rate |> Rate.isSolved then
                                        itm.Dose |> Dose.Print.doseRateConstraints 3 |> withParens |> Valid
                            |]
                        )

                | Discontinuous _
                | Timed _ ->
                    if itms |> Array.isEmpty then
                        [|
                            [|
                                // the frequency
                                freq

                                // the orderable dose quantity
                                ord.Orderable
                                |> Orderable.Print.doseQuantityTo printMd -1
                                |> wrap
                                    Alert
                                    [
                                        ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                                        ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                        ord.Orderable.Dose.PerTimeAdjust |> PerTimeAdjust.toOrdVar
                                    ]

                                // the orderable adjusted dose per time
                                if useAdj then
                                    let tb =
                                        ord.Orderable
                                        |> Orderable.Print.dosePerTimeAdjustTo printMd 2
                                        |> wrap
                                            Alert
                                            [
                                                ord.Orderable.Dose.PerTime |> PerTime.toOrdVar
                                                ord.Orderable.Dose.PerTimeAdjust |> PerTimeAdjust.toOrdVar
                                            ]

                                    if tb |> textBlockIsEmpty |> not then
                                        "=" |> Valid
                                        tb

                                    if ord.Orderable.Dose.PerTimeAdjust |> PerTimeAdjust.isSolved then
                                        [
                                            ord.Orderable.Dose
                                            |> Dose.Print.dosePerTimeAdjustConstraints 3
                                            |> withParens
                                            ord.Orderable.Dose
                                            |> Dose.Print.doseQuantityAdjustConstraints 3
                                            |> addPerDosis
                                            |> withParens
                                        ]
                                        |> List.tryFind String.notEmpty
                                        |> Option.defaultValue ""
                                        |> Valid
                                else
                                    let tb =
                                        ord.Orderable
                                        |> Orderable.Print.dosePerTimeTo printMd -1
                                        |> wrap Alert [ ord.Orderable.Dose.PerTime |> PerTime.toOrdVar ]

                                    if tb |> textBlockIsEmpty |> not then
                                        "=" |> Valid
                                        tb

                                    if ord.Orderable.Dose.PerTime |> PerTime.isSolved then
                                        [
                                            ord.Orderable.Dose |> Dose.Print.dosePerTimeConstraints 3 |> withParens
                                            ord.Orderable.Dose
                                            |> Dose.Print.doseQuantityConstraints 3
                                            |> addPerDosis
                                            |> withParens
                                        ]
                                        |> List.tryFind String.notEmpty
                                        |> Option.defaultValue ""
                                        |> Valid
                            |]
                        |]
                    else
                        itms
                        |> Array.mapi (fun i itm ->
                            // Check whether the constraints are per dose quantity or per dose per time.
                            let isPerDose = itm.Dose.QuantityAdjust |> QuantityAdjust.hasConstraints

                            [|
                                // the frequency
                                if i = 0 then freq else "" |> Valid

                                // the name of the item
                                itm.Name |> Name.toString |> Valid

                                // the item dose quantity
                                itm
                                |> Orderable.Item.Print.itemDoseQuantityTo printMd 3
                                |> wrap Alert [ itm.Dose.Quantity |> Quantity.toOrdVar ]

                                if useAdj then
                                    let tb =
                                        if isPerDose then
                                            itm
                                            |> Orderable.Item.Print.itemDoseQuantityAdjustTo printMd 3
                                            |> wrap
                                                Alert
                                                [
                                                    itm.Dose.Quantity |> Quantity.toOrdVar
                                                    itm.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                                ]
                                        else
                                            itm
                                            |> Orderable.Item.Print.itemDosePerTimeAdjustTo printMd 3
                                            |> wrap
                                                Alert
                                                [
                                                    itm.Dose.PerTime |> PerTime.toOrdVar
                                                    itm.Dose.PerTimeAdjust |> PerTimeAdjust.toOrdVar
                                                ]

                                    if tb |> textBlockIsEmpty |> not then
                                        "=" |> Valid
                                        tb

                                    if itm.Dose.PerTimeAdjust |> PerTimeAdjust.isSolved then
                                        [
                                            itm.Dose |> Dose.Print.dosePerTimeAdjustConstraints 3 |> withParens
                                            itm.Dose
                                            |> Dose.Print.doseQuantityAdjustConstraints 3
                                            |> addPerDosis
                                            |> withParens
                                        ]
                                        |> List.tryFind String.notEmpty
                                        |> Option.defaultValue ""
                                        |> Valid
                                else
                                    let tb =
                                        if isPerDose then
                                            itm
                                            |> Orderable.Item.Print.itemDoseQuantityTo printMd 3
                                            |> wrap Alert [ itm.Dose.Quantity |> Quantity.toOrdVar ]
                                        else
                                            itm
                                            |> Orderable.Item.Print.itemDosePerTimeTo printMd 3
                                            |> wrap Alert [ itm.Dose.PerTime |> PerTime.toOrdVar ]

                                    if tb |> textBlockIsEmpty |> not then
                                        "=" |> Valid
                                        tb

                                    if itm.Dose.PerTime |> PerTime.isSolved then
                                        [
                                            itm.Dose |> Dose.Print.dosePerTimeConstraints 3 |> withParens
                                            itm.Dose
                                            |> Dose.Print.doseQuantityConstraints 3
                                            |> addPerDosis
                                            |> withParens
                                        ]
                                        |> List.tryFind String.notEmpty
                                        |> Option.defaultValue ""
                                        |> Valid
                            |]
                        )

                | Once
                | OnceTimed _ ->
                    if itms |> Array.isEmpty then
                        [|
                            [|
                                // the orderable dose quantity
                                let doseQty = ord.Orderable |> Orderable.Print.doseQuantityTo printMd -1
                                // Print eenmalig when there is no dose quantity.
                                if doseQty |> String.isNullOrWhiteSpace then
                                    "eenmalig" |> Valid
                                else
                                    doseQty
                                    |> wrap
                                        Alert
                                        [
                                            ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                                            ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                        ]

                                // the orderable dose adjust quantity
                                if useAdj then
                                    "=" |> Valid

                                    ord.Orderable
                                    |> Orderable.Print.doseQuantityAdjustTo printMd -1
                                    |> wrap
                                        Alert
                                        [
                                            ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                                            ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                        ]

                                    if ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.isSolved then
                                        ord.Orderable.Dose
                                        |> Dose.Print.doseQuantityAdjustConstraints 3
                                        |> addPerDosis
                                        |> withParens
                                        |> Valid
                                else if ord.Orderable.Dose.Quantity |> Quantity.isSolved then
                                    ord.Orderable.Dose
                                    |> Dose.Print.doseQuantityConstraints 3
                                    |> addPerDosis
                                    |> withParens
                                    |> Valid
                            |]
                        |]
                    else
                        itms
                        |> Array.map (fun itm ->
                            [|
                                itm.Name |> Name.toString |> Valid

                                // the item dose quantity
                                itm
                                |> Orderable.Item.Print.itemDoseQuantityTo printMd 3
                                |> wrap Alert [ itm.Dose.Quantity |> Quantity.toOrdVar ]

                                // the item dose adjust quantity
                                if useAdj then
                                    "=" |> Valid

                                    itm
                                    |> Orderable.Item.Print.itemDoseQuantityAdjustTo printMd 3
                                    |> wrap
                                        Alert
                                        [
                                            itm.Dose.Quantity |> Quantity.toOrdVar
                                            itm.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                        ]

                                    if itm.Dose.QuantityAdjust |> QuantityAdjust.isSolved then
                                        itm.Dose
                                        |> Dose.Print.doseQuantityAdjustConstraints 3
                                        |> addPerDosis
                                        |> withParens
                                        |> Valid

                                else if itm.Dose.Quantity |> Quantity.isSolved then
                                    itm.Dose
                                    |> Dose.Print.doseQuantityConstraints 3
                                    |> addPerDosis
                                    |> withParens
                                    |> Valid

                            |]
                        )

            let prep = ord |> printPrep true sns

            let adm =
                match ord.Schedule with
                | Once
                | OnceTimed _
                | Discontinuous _
                | Timed _ ->
                    if itms |> Array.isEmpty then
                        [|
                            [|
                                // the frequency
                                if ord.Schedule |> Schedule.hasFrequency then
                                    freq

                                ord.Orderable
                                |> Orderable.Print.doseQuantityTo printMd -1
                                |> wrap
                                    Alert
                                    [
                                        ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                                        ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                    ]

                                // if timed, add rate and time
                                if ord.Schedule |> Schedule.hasTime then
                                    ord.Orderable
                                    |> Orderable.Print.doseRateTo printMd -1
                                    |> wrap
                                        Caution
                                        [
                                            ord.Orderable.Dose.Rate |> Rate.toOrdVar
                                            ord.Orderable.Dose.RateAdjust |> RateAdjust.toOrdVar
                                        ]

                                    tme
                            |]
                        |]
                    else
                        let admDoseQty = ord.Orderable |> Orderable.Print.doseQuantityTo printMd -1

                        itms
                        |> Array.mapi (fun i itm ->
                            [|
                                // the frequency
                                if ord.Schedule |> Schedule.hasFrequency then
                                    if i = 0 then
                                        freq

                                        ord.Orderable
                                        |> Orderable.Print.doseQuantityTo printMd -1
                                        |> wrap
                                            Alert
                                            [
                                                ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                                                ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                            ]
                                    else
                                        "" |> Valid
                                        "" |> Valid
                                else if admDoseQty |> String.notEmpty then
                                    if i = 0 then
                                        admDoseQty
                                        |> wrap
                                            Alert
                                            [
                                                ord.Orderable.Dose.Quantity |> Quantity.toOrdVar
                                                ord.Orderable.Dose.QuantityAdjust |> QuantityAdjust.toOrdVar
                                            ]
                                    else
                                        "" |> Valid

                                let itmQty = itm |> Orderable.Item.Print.orderableQuantityTo printMd 3

                                if itmQty |> String.notEmpty then
                                    itm.Name |> Name.toString |> Valid

                                    itm
                                    |> Orderable.Item.Print.orderableQuantityTo printMd 3
                                    |> wrap Warning [ itm.OrderableQuantity |> Quantity.toOrdVar ]

                                    if i = 0 then
                                        "in" |> Valid

                                        ord.Orderable
                                        |> Orderable.Print.orderableQuantityTo printMd -1
                                        |> wrap Caution [ ord.Orderable.OrderableQuantity |> Quantity.toOrdVar ]
                                    else
                                        "" |> Valid
                                        "" |> Valid

                                // if timed, then add rate and time
                                if ord.Schedule |> Schedule.hasTime && itmQty |> String.notEmpty then
                                    if i = 0 then
                                        "=" |> Valid

                                        ord.Orderable
                                        |> Orderable.Print.doseRateTo printMd -1
                                        |> wrap Caution [ ord.Orderable.Dose.Rate |> Rate.toOrdVar ]

                                        tme |> textBlockWithParens
                                    else
                                        "" |> Valid
                                        "" |> Valid
                                        "" |> Valid
                            |]
                        )
                | Continuous _ ->
                    let orbQty =
                        ord.Orderable
                        |> Orderable.Print.orderableQuantityTo printMd -1
                        |> wrap Caution [ ord.Orderable.OrderableQuantity |> Quantity.toOrdVar ]

                    if itms |> Array.isEmpty then
                        [|
                            [|
                                if cmpName |> String.notEmpty then
                                    cmpName |> Valid

                                orbQty

                                ord.Orderable
                                |> Orderable.Print.doseRateTo printMd -1
                                |> wrap
                                    Alert
                                    [
                                        ord.Orderable.Dose.Rate |> Rate.toOrdVar
                                        ord.Orderable.Dose.RateAdjust |> RateAdjust.toOrdVar
                                    ]
                            |]
                        |]
                    else
                        itms
                        |> Array.mapi (fun i itm ->
                            [|
                                itm.Name |> Name.toString |> Valid

                                itm
                                |> Orderable.Item.Print.orderableQuantityTo printMd 3
                                |> wrap Warning [ itm.OrderableQuantity |> Quantity.toOrdVar ]

                                if i = 0 then
                                    if orbQty |> textBlockIsEmpty |> not then
                                        "in" |> Valid

                                        ord.Orderable
                                        |> Orderable.Print.orderableQuantityTo printMd -1
                                        |> wrap Caution [ ord.Orderable.OrderableQuantity |> Quantity.toOrdVar ]

                                        "=" |> Valid

                                    ord.Orderable
                                    |> Orderable.Print.doseRateTo printMd -1
                                    |> wrap Alert [ ord.Orderable.Dose.Rate |> Rate.toOrdVar ]

                                    tme |> textBlockWithParens

                                else
                                    if orbQty |> textBlockIsEmpty |> not then
                                        "" |> Valid
                                        "" |> Valid
                                        "" |> Valid

                                    "" |> Valid
                            |]
                        )

            pres, prep, adm


        let printOrderTo useAdj printMd sns (ord: Order) =
            let prs, prp, adm = ord |> printOrderToTableFormat useAdj printMd sns

            let add xs =
                let plus = [| " + " |]

                xs
                |> Array.map (Array.map unwrap)
                |> Array.fold
                    (fun acc x ->
                        if acc |> Array.isEmpty then
                            x
                        else
                            x |> Array.append plus |> Array.append acc
                    )
                    [||]
                |> String.concat " "

            prs |> add, prp |> add, adm |> add


        /// <summary>
        /// Prints an order as three strings: the prescription, the preparation and the administration. The
        /// substance names in the array pick the items to print.
        /// </summary>
        let printOrderToString useAdj = printOrderTo useAdj false


        /// <summary>
        /// Prints an order as three Markdown strings: the prescription, the preparation and the
        /// administration. The substance names in the array pick the items to print.
        /// </summary>
        let printOrderToMd printAdj = printOrderTo printAdj true


    /// The reconstitution of the first component of an order as text, such as "10 mL NaCl 0,9%". Returns None
    /// when not exactly one product of that component applies or that product is not reconstituted.
    let reconstitutionText (ord: Order) =
        ord.Orderable.Components
        |> List.tryHead
        |> Option.bind (Orderable.Component.productsThatApply >> Print.reconstitutionText)


    /// The predilution of the first component of an order as text, such as "3 mL verdund met 7 mL gluc 5%".
    /// Returns None when not exactly one product of that component applies or that product is not pre-diluted.
    let predilutionText (ord: Order) =
        ord.Orderable.Components
        |> List.tryHead
        |> Option.bind (Orderable.Component.productsThatApply >> Print.predilutionText "verdund met")


    /// Holds the serializable shape of an order, converts an order to and from the Dto and creates a new order Dto for
    /// each schedule kind. Reading a Dto returns OrderCouldNotBeCreated when it fails.
    module Dto =


        type Dto(id, n) =
            member val Id = id with get, set
            member val Adjust = OrderVariable.Dto.dto () with get, set
            member val Orderable = Orderable.Dto.dto id n with get, set
            member val Schedule = Schedule.Dto.dto n with get, set
            member val Route = "" with get, set
            member val Duration = OrderVariable.Dto.dto () with get, set
            member val Start = DateTime.now () with get, set
            member val Stop: DateTime option = None with get, set


        let fromDto (dto: Dto) =
            try
                let id = dto.Id |> Id.create
                let adj_qty = dto.Adjust |> Quantity.fromDto
                let ord_tme = dto.Duration |> Time.fromDto
                let orb = dto.Orderable |> Orderable.Dto.fromDto
                let sch = dto.Schedule |> Schedule.Dto.fromDto

                let sts =
                    match dto.Stop with
                    | Some dt -> (dto.Start, dt) |> StartStop.StartStop
                    | None -> dto.Start |> StartStop.Start

                create id adj_qty orb sch dto.Route ord_tme sts |> Ok
            with exn ->
                exn |> Exceptions.OrderCouldNotBeCreated |> Error


        let toDto ord =
            let id = (ord |> inf).Id |> Id.toString
            let n = ord.Orderable.Name |> Name.toString
            let dto = Dto(id, n)

            dto.Adjust <- ord.Adjust |> Quantity.toDto
            dto.Duration <- ord.Duration |> Time.toDto
            dto.Orderable <- ord.Orderable |> Orderable.Dto.toDto
            dto.Schedule <- ord.Schedule |> Schedule.Dto.toDto
            dto.Route <- ord.Route

            let start, stop =
                match ord.StartStop with
                | StartStop.Start dt -> (dt, None)
                | StartStop.StartStop(start, stop) -> (start, stop |> Some)

            dto.Start <- start
            dto.Stop <- stop

            dto


        /// <summary>Create a new Order Dto.</summary>
        /// <param name="start">The moment the Order starts, decided by the caller, in UTC</param>
        /// <param name="id">The id of the Order</param>
        /// <param name="orbN">The name of the Orderable</param>
        /// <param name="rte">The Route of the Order</param>
        /// <param name="cmps">The components of the Orderable, each a name, a form and the item names</param>
        /// <param name="nmeToSch">A function that creates a Schedule from a Name</param>
        let private dto start id orbN rte cmps nmeToSch =
            let dto = createNew start id orbN nmeToSch rte |> toDto

            dto.Orderable.Components <-
                [
                    for cmpN, form, itms in cmps do
                        let c = Orderable.Component.Dto.dto id orbN cmpN form
                        c.Items <- itms |> List.map (Orderable.Item.Dto.dto id orbN cmpN)
                        c
                ]

            dto


        let cleanDose (dto: Dto) =
            dto.Duration |> OrderVariable.Dto.cleanVariable

            if dto.Schedule.IsDiscontinuous || dto.Schedule.IsTimed then
                dto.Schedule.Frequency |> OrderVariable.Dto.cleanVariable

            if dto.Schedule.IsTimed then
                dto.Schedule.Time |> OrderVariable.Dto.cleanVariable

            if not dto.Schedule.IsContinuous then
                dto.Orderable.OrderableQuantity |> OrderVariable.Dto.cleanVariable

            dto.Orderable.Dose |> Dose.Dto.clean

            dto.Orderable.Components
            |> List.iter (fun c ->
                c.OrderableQuantity |> OrderVariable.Dto.cleanVariable
                c.OrderableConcentration |> OrderVariable.Dto.cleanVariable
                c.OrderableCount |> OrderVariable.Dto.cleanVariable
                c.Dose |> Dose.Dto.clean

                c.Items
                |> List.iter (fun i ->
                    i.OrderableQuantity |> OrderVariable.Dto.cleanVariable
                    i.OrderableConcentration |> OrderVariable.Dto.cleanVariable
                    i.Dose |> Dose.Dto.clean
                )
            )


        /// <summary>
        /// Create a new Order Dto with a Continuous Schedule
        /// </summary>
        /// <param name="start">The moment the Order starts, decided by the caller, in UTC</param>
        /// <param name="id">The id of the Order</param>
        /// <param name="orbN">The name of the Orderable</param>
        /// <param name="rte">The Route of the Order</param>
        /// <param name="cmps">The Components of the Orderable</param>
        let continuous start id orbN rte cmps =
            Schedule.continuous Unit.NoUnit Unit.NoUnit |> dto start id orbN rte cmps


        /// <summary>
        /// Create a new Order Dto with a Once Schedule
        /// </summary>
        /// <param name="start">The moment the Order starts, decided by the caller, in UTC</param>
        /// <param name="id">The id of the Order</param>
        /// <param name="orbN">The name of the Orderable</param>
        /// <param name="rte">The Route of the Order</param>
        /// <param name="cmps">The Components of the Orderable</param>
        let once start id orbN rte cmps =
            Schedule.once Unit.NoUnit Unit.NoUnit |> dto start id orbN rte cmps


        /// <summary>
        /// Create a new Order Dto with a OnceTimed Schedule
        /// </summary>
        /// <param name="start">The moment the Order starts, decided by the caller, in UTC</param>
        /// <param name="id">The id of the Order</param>
        /// <param name="orbN">The name of the Orderable</param>
        /// <param name="rte">The Route of the Order</param>
        /// <param name="cmps">The Components of the Orderable</param>
        let onceTimed start id orbN rte cmps =
            Schedule.onceTimed Unit.NoUnit Unit.NoUnit |> dto start id orbN rte cmps


        /// <summary>
        /// Create a new Order Dto with a Discontinuous Schedule
        /// </summary>
        /// <param name="start">The moment the Order starts, decided by the caller, in UTC</param>
        /// <param name="id">The id of the Order</param>
        /// <param name="orbN">The name of the Orderable</param>
        /// <param name="rte">The Route of the Order</param>
        /// <param name="cmps">The Components of the Orderable</param>
        let discontinuous start id orbN rte cmps =
            Schedule.discontinuous Unit.NoUnit Unit.NoUnit |> dto start id orbN rte cmps


        /// <summary>
        /// Create a new Order Dto with a Timed Schedule
        /// </summary>
        /// <param name="start">The moment the Order starts, decided by the caller, in UTC</param>
        /// <param name="id">The id of the Order</param>
        /// <param name="orbN">The name of the Orderable</param>
        /// <param name="rte">The Route of the Order</param>
        /// <param name="cmps">The Components of the Orderable</param>
        let timed start id orbN rte cmps =
            Schedule.timed Unit.NoUnit Unit.NoUnit |> dto start id orbN rte cmps


        let setToOnce (dto: Dto) =
            dto.Schedule <- dto.Schedule |> Schedule.Dto.setToOnce
            dto


        let setToOnceTimed (dto: Dto) =
            dto.Schedule <- dto.Schedule |> Schedule.Dto.setToOnceTimed
            dto


        let setToContinuous (dto: Dto) =
            dto.Schedule <- dto.Schedule |> Schedule.Dto.setToContinuous
            dto


        let setToDiscontinuous (dto: Dto) =
            dto.Schedule <- dto.Schedule |> Schedule.Dto.setToDiscontinuous
            dto


        let setToTimed (dto: Dto) =
            dto.Schedule <- dto.Schedule |> Schedule.Dto.setToTimed
            dto


        let toString dto =
            dto
            |> fromDto
            |> Result.map toString
            |> Result.defaultValue []
            |> String.concat "\n"
