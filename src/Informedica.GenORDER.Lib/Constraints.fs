namespace Informedica.GenOrder.Lib


/// Prints a unit as short Dutch text, moves an adjust unit to the middle of a combined unit and collects value units
/// into one.
module ValueUnit =

    open Informedica.Utils.Lib.BCL
    open Informedica.GenUnits.Lib
    open ValueUnit

    /// <summary>
    /// Return a Unit as a short Dutch string
    /// </summary>
    let unitToString = Units.toString None None false Units.Dutch Units.Short


    /// <summary>
    /// Check if a Unit is an adjust unit, i.e.,
    /// kg or m2.
    /// </summary>
    /// <param name="u">The Unit</param>
    let isAdjust (u: Unit) =
        u |> Group.eqsGroup Units.Weight.kiloGram || u |> Group.eqsGroup Units.BSA.m2


    /// <summary>
    /// Put an adjust unit in the middle of a combined unit.
    /// </summary>
    /// <param name="vu">The ValueUnit</param>
    /// <example>
    /// <code>
    /// let u1 = Units.Mass.milliGram
    /// let u2 = Units.Weight.kiloGram
    /// let u3 = Units.Time.day
    /// // mg/day/kg
    /// let vu1 = withValue [|1N|] (u1 |> per u3 |> per u2)
    /// // = mg/kg/day
    /// let vu2 = vu1 |> correctAdjustOrder
    /// // check
    /// vu1 |> eqsGroup vu2
    /// </code>
    /// </example>
    let correctAdjustOrder vu =
        let v, u = vu |> get

        match u |> getUnits with
        | [ u1; u2; u3 ] when u3 |> isAdjust -> u1 |> per u3 |> per u2 |> withValue v
        | _ -> vu


    /// <summary>
    /// Collects the values of an array of ValueUnits into one ValueUnit in the unit of the first.
    /// </summary>
    /// <param name="vus">The array of ValueUnits</param>
    /// <returns>The ValueUnit, or None when the array or the collected values are empty</returns>
    /// <exception cref="System.ArgumentException">When the units are not all of the same group.</exception>
    let collect (vus: ValueUnit[]) =
        match vus |> Array.tryHead with
        | None -> None
        | Some vu ->
            let u = vu |> getUnit

            if vus |> Array.forall (getUnit >> Group.eqsGroup u) |> not then
                let details =
                    vus
                    |> Array.map (fun vu ->
                        let v = vu |> getValue |> Array.map string |> String.concat ","
                        let u = vu |> getUnit |> unitToString
                        $"{v} {u}"
                    )
                    |> Array.distinct
                    |> String.concat "; "

                invalidArg (nameof vus) $"Cannot collect the ValueUnit array to a single ValueUnit, values: [{details}]"

            let result = vus |> Array.collect (toBase >> getValue) |> withUnit u |> toUnit

            if result |> isEmpty then None else result |> Some


    /// Collects the values of a list of value units into one value unit in the unit of the first,
    /// sorted and without duplicates. Raises an ArgumentException when there is no value.
    let collectValues vus =
        match vus |> List.toArray |> collect with
        | Some vu -> vu |> applyToValue (Array.distinct >> Array.sort)
        | None -> invalidArg (nameof vus) "no value to collect"


    /// The value 1, for a count.
    let oneCount = Units.Count.times |> one


    /// Holds the value NoUnit, for a value without a unit.
    module Units =

        /// The unit of a value without a unit.
        let noUnit = NoUnit


/// Replaces the values of a solver variable with a set of values and holds the added functions for a value range.
module Variable =


    /// Sets an optional minimum, maximum, increment or value set on a value range and returns the union of several
    /// value ranges.
    module ValueRange =

        open Informedica.GenUnits.Lib
        open Informedica.GenSolver.Lib.Variable.ValueRange
        open Informedica.Utils.Lib


        let inline private setOpt aOption set vr =
            try
                match aOption with
                | Some m -> vr |> set m
                | None -> vr
            with _ ->
                vr // TODO: an exception from set returns the range unchanged; replace with a Result


        /// <summary>
        /// Sets an optional minimum value for the value range
        /// </summary>
        /// <param name="min">The optional Minimum</param>
        /// <param name="vr">The ValueRange</param>
        let setOptMin min vr = vr |> setOpt min setMin


        /// <summary>
        /// Sets an optional maximum value for the value range
        /// </summary>
        /// <param name="max">The optional Maximum</param>
        /// <param name="vr">The ValueRange</param>
        let setOptMax max vr = vr |> setOpt max setMax


        /// <summary>
        /// Sets an optional increment value for the value range
        /// </summary>
        /// <param name="incr">The optional Increment</param>
        /// <param name="vr">The ValueRange</param>
        let setOptIncr incr vr = vr |> setOpt incr setIncr


        /// <summary>
        /// Sets an optional value set for the value range
        /// </summary>
        /// <param name="vs">The optional ValueSet</param>
        /// <param name="vr">The ValueRange</param>
        let setOptVs vs vr = vr |> setOpt vs setValueSet


        /// Returns the range from the lowest minimum to the highest maximum of the value ranges, with an
        /// increment made from the values that steps returns for each range. It has no minimum, maximum or
        /// increment when one of the ranges has none.
        let hull steps vrs =
            let all f = vrs |> List.map f |> List.sequenceOption

            let min =
                all getMin
                |> Option.map (List.reduce (fun m1 m2 -> if m2 |> Minimum.minSTmin m1 then m2 else m1))

            let max =
                all getMax
                |> Option.map (List.reduce (fun m1 m2 -> if m2 |> Maximum.maxGTmax m1 then m2 else m1))

            let incr =
                all steps
                |> Option.map (
                    ValueUnit.collectValues
                    >> ValueUnit.removeBigRationalMultiples
                    >> Increment.create
                )

            create min incr max None


        /// Returns the union of value ranges. When every range is a value set, or a min, increment and max
        /// with fewer than maxCount values, the union is one value set. Otherwise the union runs from the
        /// lowest minimum to the highest maximum with the increments of all ranges; it has no minimum,
        /// maximum or increment when one of the ranges has none.
        let unionRanges maxCount (vrs: Informedica.GenSolver.Lib.Types.ValueRange list) =
            match vrs |> List.distinct with
            | [ vr ] -> vr
            | vrs ->
                match vrs |> List.map (tryToValueSet maxCount) |> List.sequenceOption with
                | Some vss ->
                    vss
                    |> List.map ValueSet.toValueUnit
                    |> ValueUnit.collectValues
                    |> ValueSet.create
                    |> Informedica.GenSolver.Lib.Types.ValSet
                | None -> vrs |> hull (getIncr >> Option.map Increment.toValueUnit)


        /// Returns a value set of more than one value as the range from its lowest to its highest value,
        /// both inclusive, on the increment of its values; any other value range unchanged.
        let valueSetToRangeOnIncrement vr =
            match vr |> getValSet with
            | Some vs when vs |> ValueSet.count > 1 ->
                let incr =
                    vs
                    |> ValueSet.toValueUnit
                    |> ValueUnit.removeBigRationalMultiples
                    |> Increment.create

                create (vs |> ValueSet.getMin) (Some incr) (vs |> ValueSet.getMax) None
            | _ -> vr


        /// Returns a value set of more than one value as the range from its lowest to its highest value,
        /// both inclusive, without an increment; any other value range unchanged.
        let valueSetToMinMax vr =
            match vr |> getValSet with
            | Some vs when vs |> ValueSet.count > 1 -> create (vs |> ValueSet.getMin) None (vs |> ValueSet.getMax) None
            | _ -> vr


        /// Returns the smallest range on an increment that holds every value of the value ranges: from the
        /// lowest minimum to the highest maximum, on the increments of the ranges and the values of the value
        /// sets. It has no increment when one of the ranges has neither an increment nor a value set, and no
        /// minimum or maximum when one of the ranges has none.
        let hullOnIncrement vrs =
            match vrs |> List.distinct with
            | [ vr ] -> vr
            | vrs ->
                let steps vr =
                    match vr |> getIncr, vr |> getValSet with
                    | Some incr, _ -> incr |> Increment.toValueUnit |> Some
                    | None, Some vs -> vs |> ValueSet.toValueUnit |> Some
                    | None, None -> None

                vrs |> hull steps


    open Informedica.GenSolver.Lib
    module ValueSet = Variable.ValueRange.ValueSet


    /// <summary>
    /// Replace the Values of a Variable with a ValueSet
    /// </summary>
    /// <param name="vu">The ValueUnit to set as a ValueSet</param>
    /// <param name="var">The Variable to set the ValueSet to</param>
    let replaceValuesWithValueUnit vu (var: Variable) = { var with Values = vu |> ValueSet.create |> ValSet }


/// Creates, changes, checks and prints the constraints of an order variable and converts the constraints to and
/// from a value range.
module Constraints =


    open Informedica.Utils.Lib.BCL

    open Informedica.Utils.Lib
    open Informedica.GenCore.Lib.Ranges
    open Informedica.GenSolver.Lib
    open Informedica.GenUnits.Lib


    module ValueRange = Variable.ValueRange
    module Minimum = ValueRange.Minimum
    module Maximum = ValueRange.Maximum
    module Increment = ValueRange.Increment
    module ValueSet = ValueRange.ValueSet

    module Units = ValueUnit.Units
    module DoseLimit = Informedica.GenForm.Lib.DoseLimit


    /// The constraints of an order variable: an optional minimum, maximum, increment and set of values. The record
    /// is private to this module, so every Constraints value is built here, and no function here allows an inclusive
    /// minimum of 0.
    type Constraints =
        private
            {
                /// The minimum value constraint
                Min: Minimum option
                /// The maximum value constraint
                Max: Maximum option
                /// The increment constraint for stepping values
                Incr: Increment option
                /// A set of allowed values
                Values: ValueSet option
            }


    /// Makes an inclusive minimum of 0 exclusive and returns any other minimum unchanged, so that constraints
    /// never allow 0: an order variable holds positive values only.
    let excludeZero min =
        match min |> Minimum.toBoolValueUnit with
        | true, vu when vu |> ValueUnit.isZero -> vu |> Minimum.create false
        | _ -> min


    /// <summary>
    /// Create a <c>Constraints</c> record
    /// </summary>
    /// <param name="min">An optional Minimum</param>
    /// <param name="incr">An optional Increment</param>
    /// <param name="max">An optional Maximum</param>
    /// <param name="vs">An optional ValueSet</param>
    let create min incr max vs =
        {
            Min = min |> Option.map excludeZero
            Max = max
            Incr = incr
            Values = vs
        }


    /// Get the fields of a Constraints record
    let get (cs: Constraints) = cs.Min, cs.Incr, cs.Max, cs.Values


    /// Returns the optional minimum of the constraints.
    let getMin (cs: Constraints) = cs.Min


    /// Returns the optional maximum of the constraints.
    let getMax (cs: Constraints) = cs.Max


    /// Returns the optional increment of the constraints.
    let getIncr (cs: Constraints) = cs.Incr


    /// Returns the optional set of values of the constraints.
    let getValues (cs: Constraints) = cs.Values


    /// Sets the values the order variable may take, without the value 0. None, an empty ValueUnit or a ValueUnit
    /// with only the value 0 removes the values.
    let setValues vu (cs: Constraints) =
        // the check comes before the filter, because the filter leaves the value 0 in ZeroUnit, the unit of a
        // ValueUnit of only 0 without a unit
        let vs =
            vu
            |> Option.filter (ValueUnit.getValue >> Array.exists ((<>) 0N))
            |> Option.map (ValueUnit.filter ((<>) 0N) >> ValueSet.create)

        { cs with Values = vs }


    /// Sets the increment between the values the order variable may take. None or an empty ValueUnit
    /// removes the increment.
    let setIncr vu (cs: Constraints) =
        { cs with Incr = vu |> Option.filter (ValueUnit.isEmpty >> not) |> Option.map Increment.create }


    /// Sets the minimum, inclusive when incl is true. None removes the minimum.
    let setMin incl vu (cs: Constraints) =
        { cs with Min = vu |> Option.map (Minimum.create incl >> excludeZero) }


    /// Sets the maximum, inclusive when incl is true. None removes the maximum.
    let setMax incl vu (cs: Constraints) = { cs with Max = vu |> Option.map (Maximum.create incl) }


    /// <summary>
    /// Sets the minimum and maximum of a MinMax as inclusive bounds. A bound the MinMax does not have
    /// is left unchanged.
    /// </summary>
    /// <param name="calcNormDose">
    /// When true, a MinMax with an equal minimum and maximum is a norm dose: the minimum becomes 0.9
    /// and the maximum 1.1 times that value, so the solver has a range to work with
    /// </param>
    /// <param name="minMax">The MinMax to take the bounds from</param>
    /// <param name="cs">The Constraints to set the bounds on</param>
    let setMinMax calcNormDose (minMax: MinMax) (cs: Constraints) =
        let isNormDose =
            calcNormDose
            && (
                match minMax.Min, minMax.Max with
                | Some minLimit, Some maxLimit -> minLimit |> Limit.eq maxLimit
                | _ -> false
            )

        let bound factor =
            Option.map Limit.getValueUnit
            >> Option.map (fun vu -> if isNormDose then vu * factor else vu)

        let min = minMax.Min |> bound DoseLimit.normMinFactor
        let max = minMax.Max |> bound DoseLimit.normMaxFactor

        cs
        |> fun cs -> if min |> Option.isSome then cs |> setMin true min else cs
        |> fun cs -> if max |> Option.isSome then cs |> setMax true max else cs


    /// Checks whether a Constraints record has only an exclusive minimum of zero.
    let isNonZeroPositive (cs: Constraints) =
        cs.Max.IsNone
        && cs.Incr.IsNone
        && cs.Values.IsNone
        && cs.Min |> Option.map Minimum.isNonZeroPositive |> Option.defaultValue false


    /// Check whether a Constraints record is empty
    let isEmpty (cs: Constraints) =
        cs.Min.IsNone && cs.Incr.IsNone && cs.Max.IsNone && cs.Values.IsNone


    /// Returns the norm dose when the minimum is 0.9 and the maximum is 1.1 times the same value, as
    /// setMinMax stores a norm dose; otherwise None.
    let getNorm (cs: Constraints) =
        match cs.Min |> Option.map Minimum.toValueUnit, cs.Max |> Option.map Maximum.toValueUnit with
        | Some minVu, Some maxVu ->
            let norm = minVu / DoseLimit.normMinFactor

            if norm = maxVu / DoseLimit.normMaxFactor then
                Some norm
            else
                None
        | _ -> None


    /// Creates a ValueRange from only the Minimum and the Increment of a Constraints record.
    let toMinIncrRange (cs: Constraints) =
        ValueRange.nonNegative
        |> ValueRange.setOptMin cs.Min
        |> ValueRange.setOptIncr cs.Incr


    /// Creates a ValueRange from a Constraints record. A ValueSet, when present, replaces the minimum,
    /// maximum and increment.
    let toValueRange (cs: Constraints) =
        match cs.Values with
        | Some _ -> ValueRange.nonNegative |> ValueRange.setOptVs cs.Values
        | None ->
            ValueRange.nonNegative
            |> ValueRange.setOptVs cs.Values
            |> ValueRange.setOptMin cs.Min
            |> ValueRange.setOptMax cs.Max
            |> ValueRange.setOptIncr cs.Incr


    /// Creates constraints from the minimum, increment, maximum or value set of a value range.
    let fromValueRange vr =
        let min, incr, max, vs = vr |> ValueRange.getMinIncrMaxOrValueSet

        {
            Min = min |> Option.map excludeZero
            Incr = incr
            Max = max
            Values = vs
        }


    /// Get the string representation of a ValueRange from a Constraints record
    let toValueRangeString = toValueRange >> ValueRange.toString false


    /// <summary>
    /// Get the string representation of a <c>Constraints</c> record (in Dutch)
    /// </summary>
    /// <param name="cs">The Constraints record</param>
    /// <remarks>
    /// <code>
    /// let min = 1N |> ValueUnit.singleWithUnit Units.Mass.milliGram |> Minimum.create true
    /// let max = 10N |> ValueUnit.singleWithUnit Units.Mass.milliGram |> Maximum.create false
    /// let incr = 1N |> ValueUnit.singleWithUnit Units.Mass.milliGram |> Increment.create
    /// let cs = Constraints.create (Some min) (Some incr) (Some max) None
    /// cs |> toString
    /// // vanaf 1 mg[Mass] per 1 mg[Mass] tot 10 mg[Mass]
    /// </code>
    /// </remarks>
    let toString (cs: Constraints) =
        let toStr = ValueUnit.toStringDutchShort

        match cs.Values with
        | None ->
            let min = cs.Min |> Option.map Minimum.toBoolValueUnit
            let max = cs.Max |> Option.map Maximum.toBoolValueUnit

            MinMax.Calculator.toStringNL toStr min max
        | Some vs -> vs |> ValueSet.toValueUnit |> ValueUnit.toStringDutchShort


    /// <summary>
    /// Formats the minimum and maximum of a Constraints record as a Dutch string: one value when they
    /// are equal or a norm dose, else "min - max". Returns an empty string when a bound is missing.
    /// </summary>
    /// <param name="prec">The precision for decimal values</param>
    /// <param name="cs">The Constraints record</param>
    let toMinMaxString prec (cs: Constraints) =
        let toStr = ValueUnit.toStringDecimalDutchShortWithPrec prec

        let toVal =
            ValueUnit.getValue
            >> Array.tryHead
            >> Option.map (BigRational.formatDecimal (Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision 3))
            >> Option.defaultValue ""

        match cs.Min |> Option.map Minimum.toValueUnit, cs.Max |> Option.map Maximum.toValueUnit with
        | Some min, Some max ->
            if min |> ValueUnit.eqs max then
                min |> toStr
            else
                cs
                |> getNorm
                |> Option.map toStr
                |> Option.defaultWith (fun () -> $"%s{min |> toVal} - %s{max |> toStr}")
        | _ -> ""


    /// Formats the maximum of a Constraints record as a short Dutch decimal string with precision prec;
    /// None when there is no maximum.
    let toMaxString prec (cs: Constraints) =
        cs.Max
        |> Option.map (Maximum.toValueUnit >> ValueUnit.toStringDecimalDutchShortWithPrec prec)


    /// <summary>
    /// Map the functions, fMin, fMax, fIncr and fVals over the <c>Constraints</c> record
    /// </summary>
    /// <param name="fMin">The function to map the Min</param>
    /// <param name="fMax">The function to map the Max</param>
    /// <param name="fIncr">The function to map the Incr</param>
    /// <param name="fVals">The function to map the Values</param>
    /// <param name="cs">The Constraints record</param>
    let map fMin fMax fIncr fVals (cs: Constraints) =
        { cs with
            Min = cs.Min |> Option.map (fMin >> excludeZero)
            Max = cs.Max |> Option.map fMax
            Incr = cs.Incr |> Option.map fIncr
            Values = cs.Values |> Option.map fVals
        }


    /// Get the Unit from a Constraints record
    let getUnit (cs: Constraints) = cs |> toValueRange |> ValueRange.getUnit


/// The constraints of an order variable, built only by the Constraints module.
type Constraints = Constraints.Constraints
