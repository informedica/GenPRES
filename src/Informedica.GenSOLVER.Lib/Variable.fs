namespace Informedica.GenSolver.Lib


/// Creates a variable with a name and a value range, restricts and calculates with the value range, and sets the
/// variable to a single value.
module Variable =

    open System
    open Informedica.Utils.Lib.BCL

    open Informedica.GenUnits.Lib

    let raiseExc errs m = m |> Exceptions.raiseExc None errs


    /// Creates the name of a variable from a string and writes the name as text. Fails for a blank string or a string
    /// longer than 1000 characters.
    module Name =


        /// Create with continuation with succ function
        /// when success and fail function when failure.
        /// Creates a Name from a string.
        let create succ fail s =
            let s = s |> String.trim

            if s |> String.isNullOrWhiteSpace then
                Exceptions.NameNullOrWhiteSpaceException |> fail
            else if s |> String.length <= 1000 then
                s |> Name |> succ
            else
                s |> Exceptions.NameLongerThan1000 |> fail


        /// Create a Name that, raises
        /// an NameException when it fails.
        let createExc = create id (raiseExc [])


        /// Return the string value of a Name.
        /// If replace is true then
        /// replace any GUID in the name by "[ord".
        let toStringReplace replace (Name s) =
            if replace |> not then
                s
            else
                let n = s |> String.split "." |> List.collect (String.split "]")

                match n |> List.tryHead with
                | None -> s
                | Some g ->
                    match g |> String.replace "[" "" |> Guid.TryParse with
                    | false, _ -> s
                    | true, _ -> s |> String.replace g "[ord"


        /// Return the string value of a Name.
        let toString = toStringReplace false


    /// Creates a value range, restricts the range with a minimum, increment, maximum or value set, and calculates with
    /// two value ranges.
    module ValueRange =

        open Informedica.GenSolver.Lib
        open Informedica.Utils.Lib


        /// Checks whether a ValueUnit has a negative value.
        let hasNegative vu = vu |> ValueUnit.getValue |> Array.exists (fun v -> v < 0N)


        /// Creates an increment from the positive values of a ValueUnit, removing multiples of a smaller value, and
        /// restricts and calculates with increments. Raises a solver exception for an empty increment.
        module Increment =


            /// <summary>
            /// Creates an <c>Increment</c> from a <c>ValueUnit</c>.
            /// </summary>
            /// <param name="vu">The ValueUnit</param>
            /// <returns>An <c>Increment</c></returns>
            /// <exception cref="Exceptions.ValueRangeEmptyIncrementException">When the <c>ValueUnit</c> is empty</exception>
            /// <remarks>
            /// Filters out negative values and removes multiples.
            /// </remarks>
            let create vu =
                vu
                |> ValueUnit.filter ((<) 0N)
                |> ValueUnit.removeBigRationalMultiples
                |> fun vu ->
                    if vu |> ValueUnit.isEmpty |> not then
                        vu |> Increment
                    else
                        Exceptions.ValueRangeEmptyIncrement |> raiseExc []


            /// <summary>
            /// Apply a function over the ValueUnit of <c>Increment</c>.
            /// </summary>
            /// <param name="f">The function to apply</param>
            /// <returns>The result of applying f to the ValueUnit</returns>
            let apply f (Increment vu) = vu |> f


            /// <summary>
            /// Maps a function over the ValueUnit of <c>Increment</c>.
            /// </summary>
            /// <param name="f">The function to map</param>
            /// <returns>A new <c>Increment</c></returns>
            let map f (Increment vu) = vu |> f |> create


            /// <summary>
            /// Convert an <c>Increment</c> to a <c>ValueUnit</c>.
            /// </summary>
            let toValueUnit (Increment vu) = vu


            /// <summary>
            /// Convert the Unit of an <c>Increment</c> to u.
            /// </summary>
            /// <param name="u">The unit to convert to</param>
            let convertToUnit u = map (ValueUnit.convertTo u)


            /// <summary>
            /// Get the smallest increment value
            /// </summary>
            /// <returns>
            /// The smallest increment value as a ValueUnit option.
            /// </returns>
            let minElement = toValueUnit >> ValueUnit.minValue


            /// <summary>
            /// Check if 'incr1' equals 'incr2'
            /// </summary>
            /// <param name="incr1">The first increment</param>
            /// <param name="incr2">The second increment</param>
            /// <example>
            /// <remarks>
            /// Uses ValueUnit equality, so 1000 milligram equals 1 gram
            /// </remarks>
            /// <code>
            /// let incr1 = Increment.create ( [| 1000N |] |> ValueUnit.create Units.Mass.milliGram)
            /// let incr2 = Increment.create ( [| 1N |] |> ValueUnit.create Units.Mass.gram)
            /// incr1 |> Increment.eqs incr2
            /// // returns true, i.e. 1000 milligram equals 1 gram
            /// </code>
            /// </example>
            let eqs incr1 incr2 =
                let vu1 = incr1 |> toValueUnit
                let vu2 = incr2 |> toValueUnit
                vu1 =? vu2


            /// <summary>
            /// Get the intersection of two <c>Increment</c>.
            /// </summary>
            /// <returns>
            /// The intersection of the two increments.
            /// </returns>
            /// <remarks>
            /// Returns the ValueUnit with Unit of the first increment.
            /// </remarks>
            /// <example>
            /// <code>
            /// let incr1 = Increment.create ( [| 2000N; 3000N |] |> ValueUnit.create Units.Mass.milliGram)
            /// let incr2 = Increment.create ( [| 3N; 5N |] |> ValueUnit.create Units.Mass.gram)
            /// incr1 |> Increment.intersect incr2
            /// // returns Increment (ValueUnit ([|3000N|], Mass (MilliGram 1N)))
            /// </code>
            /// </example>
            let intersect (Increment incr1) (Increment incr2) = incr1 |> ValueUnit.intersect incr2 |> create


            /// <summary>
            /// Calculates the resulting increment of a calculation with op in
            /// an equation: y = x1 op x2, where incr1 is the increment of x1,
            /// incr2 is the increment of x2 and y.incr is the resulting increment.
            /// </summary>
            /// <param name="op">The operator, can be mult, div, add, sub</param>
            /// <param name="incr1">Increment 1</param>
            /// <param name="incr2">Increment 2</param>
            /// <remarks>
            /// An increment is calculated for multiplication and addition only. A product lies on the
            /// products of the increments; a sum lies on the greatest common divisors of the increments,
            /// one for each pair of values.
            /// </remarks>
            let calc op incr1 incr2 =
                match op with
                // y.incr = x1.incr * x2.incr
                | ValueUnit.Operators.Mul -> incr1 |> op <| incr2 |> create |> Some
                // a multiple of a plus a multiple of b is a multiple of gcd(a, b)
                | ValueUnit.Operators.Add ->
                    let vs1 = incr1 |> ValueUnit.getBaseValue
                    let vs2 = incr2 |> ValueUnit.getBaseValue

                    let gcds =
                        [|
                            for v1 in vs1 do
                                for v2 in vs2 -> BigRational.gcd v1 v2
                        |]

                    incr1 |> ValueUnit.setValue gcds |> ValueUnit.toUnit |> create |> Some

                | _ -> None


            /// <summary>
            /// Calculate an increment with
            /// incr1 of x1 and incr2 of x2
            /// in an equation: y = x1 op x2
            /// </summary>
            /// <returns>
            /// The resulting increment or <c>None</c> if the increment cannot be calculated.
            /// </returns>
            /// <remarks>
            /// An increment is calculated for multiplication and addition only, as in calc, and only
            /// when the two increments give no more than 10 pairs of values.
            /// </remarks>
            let calcOpt op incr1 incr2 =
                match incr1, incr2 with
                | Some(Increment i1), Some(Increment i2) ->
                    // set a cap on the number of increments to
                    // avoid a value overflow
                    let c1 = i1 |> ValueUnit.getValue |> Array.length
                    let c2 = i2 |> ValueUnit.getValue |> Array.length
                    if c1 > 10 / (max c2 1) then None else calc op i1 i2
                | _ -> None


            /// <summary>
            /// Get the increment as a list of BigRationals
            /// </summary>
            let toList (Increment incr) = incr |> ValueUnit.getValue |> Array.toList


            /// <summary>
            /// Check if the increment is empty, i.e., has no values
            /// </summary>
            let isEmpty (Increment incr) = incr |> ValueUnit.isEmpty


            /// <summary>
            /// Get the number of values in the increment
            /// </summary>
            let count (Increment incr) = incr |> ValueUnit.getValue |> Array.length


            /// <summary>
            /// Check if incr1 is a multiple of incr2
            /// </summary>
            /// <param name="incr1">The first increment</param>
            /// <param name="incr2">The second increment</param>
            /// <returns>True if incr1 is a multiple of incr2</returns>
            let isMultipleOf incr2 incr1 =
                incr2
                |> toValueUnit
                |> ValueUnit.filter (fun i2 ->
                    incr1
                    |> toValueUnit
                    |> ValueUnit.getBaseValue
                    |> Array.forall (fun i1 -> i1 |> BigRational.isMultiple i2)
                )
                |> ValueUnit.isEmpty
                |> not


            /// <summary>
            /// Restrict an oldIncr with a newIncr.
            /// </summary>
            /// <param name="newIncr">The new increment</param>
            /// <param name="oldIncr">The old increment</param>
            /// <returns>
            /// The restricted increment: the least common multiple of every pair of a new
            /// and an old increment value, without the values that are a multiple of another.
            /// The values on both increments lie on these least common multiples.
            /// </returns>
            /// <example>
            /// <code>
            /// let oldIncr = Increment.create ( [| 3N; 5N |] |> ValueUnit.create Units.Mass.gram)
            /// let newIncr = Increment.create ( [| 2N; 3N |] |> ValueUnit.create Units.Mass.gram)
            /// Increment.restrict newIncr oldIncr
            /// // the pairs give 6, 3, 10 and 15; without the multiples of 3 this
            /// // returns Increment (ValueUnit ([|3N; 10N|], Mass (Gram 1N)))
            /// </code>
            /// </example>
            let restrict newIncr oldIncr =
                let (Increment newVu) = newIncr
                let (Increment oldVu) = oldIncr

                if newVu =? oldVu then
                    oldIncr
                else
                    let newVs = newVu |> ValueUnit.getBaseValue
                    let oldVs = oldVu |> ValueUnit.getBaseValue

                    // base values, so the two increments only need convertible units
                    [|
                        for n in newVs do
                            for o in oldVs do
                                BigRational.lcm n o
                    |]
                    |> Array.distinct
                    |> fun vs -> oldVu |> ValueUnit.setValue vs |> ValueUnit.toUnit |> create


            /// <summary>
            /// Get the string representation of an <c>Increment</c>.
            /// </summary>
            /// <param name="exact">Print exact or not</param>
            let toString exact (Increment incr) = $"{incr |> ValueUnit.toStr exact}"


        /// Creates an inclusive or exclusive minimum from a single value, compares and restricts minimums, and rounds a
        /// minimum up to a multiple of an increment. Raises a solver exception when the ValueUnit does not hold a
        /// single value.
        module Minimum =


            /// <summary>
            /// Creates a <c>Minimum</c> that is
            /// either inclusive or exclusive.
            /// </summary>
            /// <param name="isIncl">Whether the <c>Minimum</c> is inclusive or exclusive</param>
            /// <param name="vu">The ValueUnit</param>
            /// <returns>A <c>Minimum</c></returns>
            /// <exception cref="Exceptions.ValueRangeEmptyMinimumException">When the <c>ValueUnit</c> is empty of has more than one value</exception>
            /// <exception cref="Exceptions.ValueRangeNegativeValue">When the value is negative</exception>
            let create isIncl vu =
                if vu |> ValueUnit.isSingleValue |> not then
                    vu |> Exceptions.ValueRangeMinShouldHaveOneValue |> raiseExc []
                elif vu |> hasNegative then
                    vu |> Exceptions.ValueRangeNegativeValue |> raiseExc []
                elif isIncl then
                    vu |> MinIncl
                else
                    vu |> MinExcl


            /// A minimum of 0 in the zero unit, which combines with any unit.
            let zero isIncl = [| 0N |] |> ValueUnit.create ZeroUnit |> create isIncl


            /// <summary>
            /// Apply fIncl or fExcl to the BigRational
            /// value of <c>Minimum</c>
            /// </summary>
            /// <param name="fIncl">The function to apply to an inclusive <c>Minimum</c></param>
            /// <param name="fExcl">The function to apply to an exclusive <c>Minimum</c></param>
            let apply fIncl fExcl =
                function
                | MinIncl m -> m |> fIncl
                | MinExcl m -> m |> fExcl


            /// <summary>
            /// Map fIncl or fExcl to the BigRational value of <c>Minimum</c>
            /// </summary>
            /// <param name="fIncl">The function to apply to an inclusive <c>Minimum</c></param>
            /// <param name="fExcl">The function to apply to an exclusive <c>Minimum</c></param>
            let map fIncl fExcl = apply (fIncl >> (create true)) (fExcl >> (create false))


            /// <summary>
            /// Convert the unit of a <c>Minimum</c> to u.
            /// </summary>
            /// <param name="u">The unit to set</param>
            let setUnit u = map (ValueUnit.convertTo u) (ValueUnit.convertTo u)


            /// Convert a Minimum to a ValueUnit.
            let toValueUnit =
                function
                | MinIncl v
                | MinExcl v -> v


            /// <summary>
            /// Checks whether the <c>Minimum</c> has a ZeroUnit.
            /// </summary>
            let hasZeroUnit = toValueUnit >> ValueUnit.hasZeroUnit


            /// Convert a Minimum to a ValueUnit and a bool
            /// that signifies inclusive or exclusive
            let toBoolValueUnit = apply (fun vu -> true, vu) (fun vu -> false, vu)


            /// <summary>
            /// Check if 'min1' equals 'min2'
            /// </summary>
            /// <param name="min1">The first Minimum</param>
            /// <param name="min2">The second Minimum</param>
            /// <remarks>
            /// Uses ValueUnit equality, so 1000 milligram equals 1 gram. Also
            /// takes into account whether the Minimum is inclusive or exclusive.
            /// </remarks>
            let eqs min1 min2 =
                let b1, vu1 = min1 |> toBoolValueUnit
                let b2, vu2 = min2 |> toBoolValueUnit
                vu1 =? vu2 && b1 = b2


            /// <summary>
            /// Checks whether <c>Minimum</c> minLeft &gt; minRight
            /// </summary>
            /// <remarks>
            /// Note that the fact that a Minimum is inclusive or exclusive
            /// must be taken into account.
            /// </remarks>
            /// <example>
            /// <code>
            /// let min1 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let min2 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// min2 |> Minimum.minGTmin min1 // returns false
            ///
            /// // make min2 exclusive
            /// let min2 = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// min2 |> Minimum.minGTmin min1 // returns true!
            /// </code>
            /// </example>
            let minGTmin minRight minLeft =
                match minLeft, minRight with
                | MinIncl m2, MinIncl m1
                | MinExcl m2, MinExcl m1
                | MinIncl m2, MinExcl m1 -> m2 >? m1
                | MinExcl m2, MinIncl m1 -> m2 >=? m1


            /// <summary>
            /// Checks whether <c>Minimum</c> minLeft &lt;= minRight
            /// </summary>
            /// <remarks>
            /// Note that the fact that a Minimum is inclusive or exclusive
            /// must be taken into account.
            /// </remarks>
            /// <example>
            /// <code>
            /// let min1 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let min2 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// min2 |> Minimum.minSTEmin min1 // returns true
            ///
            /// // make min2 exclusive
            /// let min2 = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// min2 |> Minimum.minSTEmin min1 // returns false!
            /// </code>
            /// </example>
            let minSTEmin minRight minLeft = minRight |> eqs minLeft || minLeft |> minGTmin minRight |> not


            /// <summary>
            /// Checks whether <c>Minimum</c> minLeft &gt;= minRight
            /// </summary>
            /// <remarks>
            /// Note that the fact that a Minimum is inclusive or exclusive
            /// must be taken into account.
            /// </remarks>
            /// <example>
            /// <code>
            /// let min1 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let min2 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// min2 |> Minimum.minGTEmin min1 // returns true
            ///
            /// // make min1 exclusive
            /// let min1 = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// min2 |> Minimum.minGTEmin min1 // returns false!
            /// </code>
            /// </example>
            let minGTEmin minRight minLeft = minRight |> eqs minLeft || minGTmin minRight minLeft


            /// <summary>
            /// Checks whether <c>Minimum</c> minLeft &lt; minRight
            /// </summary>
            /// <remarks>
            /// Note that the fact that a Minimum is inclusive or exclusive
            /// must be taken into account.
            /// </remarks>
            /// <example>
            /// <code>
            /// let min1 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let min2 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// min2 |> Minimum.minSTmin min1 // returns false
            ///
            /// // make min1 exclusive
            /// let min1 = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// min2 |> Minimum.minSTmin min1 // returns true!
            /// </code>
            /// </example>
            let minSTmin minRight minLeft = minLeft |> minGTEmin minRight |> not


            /// <summary>
            /// Checks whether <c>Minimum</c> is exclusive.
            /// </summary>
            let isExcl =
                function
                | MinIncl _ -> false
                | MinExcl _ -> true


            /// Checks whether Minimum is inclusive.
            let isIncl = isExcl >> not


            /// Checks whether Minimum is non-zero and positive.
            let isNonZeroPositive =
                function
                | MinExcl vu -> vu |> ValueUnit.isZero
                | _ -> false


            /// Creates a Minimum from a ValueUnit.
            /// Returns None if an empty set.
            let minElement = ValueUnit.minValue >> Option.map MinIncl


            /// <summary>
            /// Convert the Unit of a <c>Minimum</c> to the Unit of the second <c>Minimum</c>.
            /// </summary>
            /// <example>
            /// <code>
            /// let min1 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let min2 = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.milliGram)
            /// min1 |> Minimum.convertTo min2
            /// // returns Minimum (ValueUnit ([|3000N|], Mass (MilliGram 1N)))
            /// </code>
            /// </example>
            let convertTo min =
                let u = min |> toValueUnit |> ValueUnit.getUnit

                map (ValueUnit.convertTo u) (ValueUnit.convertTo u)


            /// <summary>
            /// Recalculate the minimum value of a <c>Minimum</c> as a multiple of incr.
            /// </summary>
            /// <param name="incr">The increment</param>
            /// <param name="min">The minimum</param>
            /// <remarks>
            /// The recalculated minimum is always inclusive as it has to
            /// be a multiple of the increment.
            /// </remarks>
            /// <example>
            /// <code>
            /// let incr = Increment.create ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let min = Minimum.create false ( [| 5N |] |> ValueUnit.create Units.Mass.gram)
            /// min |> Minimum.multipleOf incr
            /// // returns Minimum (ValueUnit ([|6N|], Mass (Gram 1N)))
            /// </code>
            /// </example>
            let multipleOf incr min =
                let incr = incr |> Increment.toValueUnit

                match min |> toBoolValueUnit with
                | true, vu -> vu |> ValueUnit.minInclMultipleOf incr
                | false, vu -> vu |> ValueUnit.minExclMultipleOf incr
                |> create true


            /// <summary>
            /// Check if either the numerator or denominator of the <c>Minimum</c>
            /// is too large, i.e., there is an 'overflow'.
            /// </summary>
            /// <remarks>
            /// In theory a Minimum can have a numerator or denominator of any size.
            /// However, in practice, this will lead to performance issues. Therefore,
            /// we limit the size of the numerator and denominator to a maximum value.
            /// </remarks>
            let checkOverflow min =
                let xs =
                    min
                    |> toValueUnit
                    |> ValueUnit.numerator
                    |> Array.append (min |> toValueUnit |> ValueUnit.denominator)

                if xs |> Array.exists (fun x -> x > Constants.MAX_BIGINT) then
                    min |> Exceptions.ValueRangeMinOverFlow |> raiseExc []


            /// <summary>
            /// Make a <c>Minimum</c> non-zero and non-negative.
            /// </summary>
            let nonZeroAndPositive =
                let fIncl vu =
                    let vu = vu |> ValueUnit.filter (fun br -> br > 0N)

                    if vu |> ValueUnit.isEmpty |> not then
                        vu |> create true
                    else
                        vu |> ValueUnit.setZeroOrPositive |> create false

                let fExcl vu =
                    let vu = vu |> ValueUnit.filter (fun br -> br > 0N)

                    if vu |> ValueUnit.isEmpty |> not then
                        vu |> create false
                    else
                        vu |> ValueUnit.setZeroOrPositive |> create false

                apply fIncl fExcl


            /// <summary>
            /// Restrict an oldMin with a newMin. Effectively this means
            /// that the newMin is the new minimum if it is larger than the
            /// old minimum.
            /// </summary>
            /// <param name="newMin">The new minimum</param>
            /// <param name="oldMin">The old minimum</param>
            /// <returns>
            /// The restricted minimum. This is the old minimum if the new minimum
            /// is smaller than the old minimum, or the new minimum if the new minimum
            /// is larger than the old minimum.
            /// </returns>
            let restrict newMin oldMin =
                newMin |> checkOverflow

                let oldMin =
                    if oldMin |> hasZeroUnit |> not then
                        oldMin
                    else
                        oldMin |> convertTo newMin

                if newMin |> minGTmin oldMin then
                    newMin |> convertTo oldMin
                else
                    oldMin


            /// <summary>
            /// Get the string representation of a <c>Minimum</c>.
            /// </summary>
            /// <param name="exact">Print exact or not</param>
            /// <param name="min">The minimum</param>
            let toString exact min =
                let b, vu = min |> toBoolValueUnit

                $"""{if b then "[" else "<"}{vu |> ValueUnit.toStr exact}"""


            /// <summary>
            /// Get the markdown representation of a <c>Minimum</c>.
            /// </summary>
            /// <param name="isWithUnit">whether to print the unit</param>
            /// <param name="prec">The precision</param>
            /// <param name="min">The minimum</param>
            let toMarkdown isWithUnit prec min =
                let _, vu = min |> toBoolValueUnit

                $"""{vu |> ValueUnit.toDelimitedString isWithUnit prec}"""


        /// Creates an inclusive or exclusive maximum from a single value, compares and restricts maximums, and rounds a
        /// maximum down to a multiple of an increment. Raises a solver exception when the ValueUnit does not hold a
        /// single value.
        module Maximum =


            /// <summary>
            /// Create a <c>Maximum</c> that is
            /// either inclusive or exclusive.
            /// </summary>
            /// <param name="isIncl">Whether the <c>Maximum</c> is inclusive or exclusive</param>
            /// <param name="vu">The ValueUnit</param>
            /// <returns>A <c>Maximum</c></returns>
            /// <exception cref="Exceptions.ValueRangeEmptyMaximumException">When the <c>ValueUnit</c> is empty of has more than one value</exception>
            let create isIncl vu =
                if vu |> ValueUnit.isSingleValue then

                    if isIncl then vu |> MaxIncl else vu |> MaxExcl
                else
                    vu |> Exceptions.ValueRangeMaxShouldHaveOneValue |> raiseExc []


            /// <summary>
            /// Apply fIncl or fExcl to the BigRational
            /// value of <c>Maximum</c>
            /// </summary>
            /// <param name="fIncl">The function to apply to an inclusive <c>Maximum</c></param>
            /// <param name="fExcl">The function to apply to an exclusive <c>Maximum</c></param>
            let apply fIncl fExcl =
                function
                | MaxIncl m -> m |> fIncl
                | MaxExcl m -> m |> fExcl


            /// <summary>
            /// Map fIncl or fExcl to the BigRational value of <c>Maximum</c>
            /// </summary>
            /// <param name="fIncl">The function to apply to an inclusive <c>Maximum</c></param>
            /// <param name="fExcl">The function to apply to an exclusive <c>Maximum</c></param>
            let map fIncl fExcl = apply (fIncl >> (create true)) (fExcl >> (create false))


            /// <summary>
            /// Convert the unit of a <c>Maximum</c> to u.
            /// </summary>
            /// <param name="u">The unit to set</param>
            let setUnit u = map (ValueUnit.convertTo u) (ValueUnit.convertTo u)


            /// Convert a Maximum to a ValueUnit.
            let toValueUnit =
                function
                | MaxIncl v
                | MaxExcl v -> v


            /// <summary>
            /// Checks whether the <c>Maximum</c> has a ZeroUnit.
            /// </summary>
            let hasZeroUnit = toValueUnit >> ValueUnit.hasZeroUnit


            /// Convert a Maximum to a ValueUnit and a bool
            /// that signifies inclusive or exclusive
            let toBoolValueUnit = apply (fun m -> true, m) (fun m -> false, m)


            /// <summary>
            /// Check if 'max1' equals 'max2'
            /// </summary>
            /// <param name="max1">The first Maximum</param>
            /// <param name="max2">The second Maximum</param>
            /// <remarks>
            /// Uses ValueUnit equality, so 1000 milligram equals 1 gram. Also
            /// takes into account whether the Maximum is inclusive or exclusive.
            /// </remarks>
            let eqs max1 max2 =
                let b1, vu1 = max1 |> toBoolValueUnit
                let b2, vu2 = max2 |> toBoolValueUnit
                (vu1 =? vu2) && (b1 = b2)


            /// <summary>
            /// Checks whether <c>Maximum</c> maxLeft &gt; maxRight
            /// </summary>
            /// <remarks>
            /// Note that the fact that a Maximum is inclusive or exclusive
            /// must be taken into account.
            /// </remarks>
            /// <example>
            /// <code>
            /// let max1 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let max2 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// max2 |> Maximum.maxGTmax max1 // returns false
            ///
            /// // make max1 exclusive
            /// let max1 = Maximum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// max2 |> Maximum.maxGTmax max1 // returns true!
            /// </code>
            /// </example>
            let maxGTmax maxRight maxLeft =
                match maxLeft, maxRight with
                | MaxIncl m2, MaxIncl m1
                | MaxExcl m2, MaxExcl m1
                | MaxExcl m2, MaxIncl m1 -> m2 >? m1
                | MaxIncl m2, MaxExcl m1 -> m2 >=? m1


            /// <summary>
            /// Checks whether <c>Maximum</c> maxLeft &lt;= maxRight
            /// </summary>
            /// <remarks>
            /// Note that the fact that a Maximum is inclusive or exclusive
            /// must be taken into account.
            /// </remarks>
            /// <example>
            /// <code>
            /// let max1 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let max2 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// max2 |> Maximum.maxSTEmax max1 // returns true
            ///
            /// // make max1 exclusive
            /// let max1 = Maximum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// max2 |> Maximum.maxSTEmax max1 // returns false!
            /// </code>
            /// </example>
            let maxSTEmax maxRight maxLeft = maxLeft |> eqs maxRight || maxLeft |> maxGTmax maxRight |> not


            /// <summary>
            /// Checks whether <c>Maximum</c> maxLeft &gt;= maxRight
            /// </summary>
            /// <remarks>
            /// Note that the fact that a Maximum is inclusive or exclusive
            /// must be taken into account.
            /// </remarks>
            /// <example>
            /// <code>
            /// let max1 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let max2 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// max2 |> Maximum.maxGTEmax max1 // returns true
            ///
            /// // make max2 exclusive
            /// let max2 = Maximum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// max2 |> Maximum.maxGTEmax max1 // returns false!
            /// </code>
            /// </example>
            let maxGTEmax maxRight maxLeft = maxLeft |> eqs maxRight || maxLeft |> maxGTmax maxRight


            /// <summary>
            /// Checks whether <c>Maximum</c> maxLeft &lt; maxRight
            /// </summary>
            /// <remarks>
            /// Note that the fact that a Maximum is inclusive or exclusive
            /// must be taken into account.
            /// </remarks>
            /// <example>
            /// <code>
            /// let max1 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let max2 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// max2 |> Maximum.maxSTmax max1 // returns false
            ///
            /// // make max2 exclusive
            /// let max2 = Maximum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// max2 |> Maximum.maxSTmax max1 // returns true!
            /// </code>
            /// </example>
            let maxSTmax maxRight maxLeft = maxLeft |> maxGTEmax maxRight |> not


            /// Checks whether Maximum is exclusive.
            let isExcl =
                function
                | MaxIncl _ -> false
                | MaxExcl _ -> true


            /// Checks whether Maximum is inclusive.
            let isIncl = isExcl >> not


            /// Creates a Maximum from a ValueUnit.
            /// Returns None if an empty set.
            let maxElement = ValueUnit.maxValue >> Option.map MaxIncl


            /// <summary>
            /// Convert the Unit of a <c>Maximum</c> to the Unit of the second <c>Maximum</c>.
            /// </summary>
            /// <example>
            /// <code>
            /// let max1 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
            /// let max2 = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.milliGram)
            /// max1 |> Maximum.convertTo max2
            /// // returns Maximum (ValueUnit ([|3000N|], Mass (MilliGram 1N)))
            /// </code>
            /// </example>
            let convertTo max =
                let u = max |> toValueUnit |> ValueUnit.getUnit

                map (ValueUnit.convertTo u) (ValueUnit.convertTo u)


            /// <summary>
            /// Recalculate the maximum value of a <c>Maximum</c> as a multiple of incr.
            /// </summary>
            /// <param name="incr">The increment</param>
            /// <param name="max">The maximum</param>
            /// <remarks>
            /// The recalculated maximum is always inclusive as it has to
            /// be a multiple of the increment.
            /// </remarks>
            /// <example>
            /// <code>
            /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram)
            /// let max = Maximum.create false ( [| 5N |] |> ValueUnit.create Units.Mass.gram)
            /// max |> Maximum.multipleOf incr
            /// // returns Maximum (ValueUnit ([|4N|], Mass (Gram 1N)))
            /// </code>
            /// </example>
            let multipleOf incr max =
                let incr = incr |> Increment.toValueUnit

                match max |> toBoolValueUnit with
                | true, vu -> vu |> ValueUnit.maxInclMultipleOf incr
                | false, vu -> vu |> ValueUnit.maxExclMultipleOf incr
                |> create true


            /// <summary>
            /// Check if either the numerator or denominator of the <c>Maximum</c>
            /// is too large, i.e., there is an 'overflow'.
            /// </summary>
            /// <remarks>
            /// In theory a Maximum can have a numerator or denominator of any size.
            /// However, in practice, this will lead to performance issues. Therefore,
            /// we limit the size of the numerator and denominator to a maximum value.
            /// </remarks>
            let checkOverflow max =
                let xs =
                    max
                    |> toValueUnit
                    |> ValueUnit.numerator
                    |> Array.append (max |> toValueUnit |> ValueUnit.denominator)

                if xs |> Array.exists (fun x -> x > Constants.MAX_BIGINT) then
                    max |> Exceptions.ValueRangeMaxOverFlow |> raiseExc []


            /// <summary>
            /// Make a <c>Maximum</c> non-zero and non-negative.
            /// </summary>
            let nonZeroAndPositive max =
                max
                |> toValueUnit
                |> ValueUnit.getUnit
                |> ValueUnit.singleWithValue 0N
                |> Minimum.create false,
                max
                |> map (ValueUnit.filter (fun br -> br > 0N)) (ValueUnit.filter (fun br -> br > 0N))


            /// <summary>
            /// Restrict an oldMax with a newMax. Effectively this means
            /// that the newMax is the new maximum if it is smaller than the
            /// old maximum.
            /// </summary>
            /// <param name="newMax">The new maximum</param>
            /// <param name="oldMax">The old maximum</param>
            /// <returns>
            /// The restricted maximum. This is the old maximum if the new maximum
            /// is greater than the old maximum, or the new maximum if the new maximum
            /// is smaller than the old maximum.
            /// </returns>
            let restrict newMax oldMax =
                newMax |> checkOverflow

                if newMax |> maxSTmax oldMax then
                    newMax |> convertTo oldMax
                else
                    oldMax


            /// <summary>
            /// Get the string representation of a <c>Maximum</c>.
            /// </summary>
            /// <param name="exact">Print exact or not</param>
            /// <param name="max">The maximum</param>
            let toString exact max =
                let b, vu = max |> toBoolValueUnit

                $"""{vu |> ValueUnit.toStr exact}{if b then "]" else ">"}"""


            /// <summary>
            /// Get the markdown representation of a <c>Maximum</c>.
            /// </summary>
            /// <param name="prec">The precision</param>
            /// <param name="max">The maximum</param>
            let toMarkdown prec max =
                let _, vu = max |> toBoolValueUnit

                $"""{vu |> ValueUnit.toDelimitedString true prec}"""


        /// Creates a sorted set of values, intersects, prunes and calculates with value sets, and expands a minimum,
        /// increment and maximum to a value set. Raises a solver exception for an empty set.
        module ValueSet =


            module ValueUnit = ValueUnit


            /// <summary>
            /// Create a <c>ValueSet</c> from a <c>ValueUnit</c>.
            /// </summary>
            /// <param name="vu">The ValueUnit</param>
            /// <returns>A <c>ValueSet</c></returns>
            /// <exception cref="Exceptions.ValueRangeEmptyValueSetException">When the <c>ValueSet</c> is empty</exception>
            /// <exception cref="Exceptions.ValueSetOverflow">When the <c>ValueSet</c> has too many values</exception>
            /// <exception cref="Exceptions.ValueRangeNegativeValue">When a value is negative</exception>
            let create vu =
                if vu |> ValueUnit.isEmpty then
                    "ValueSet create cannot be empty"
                    |> Exceptions.ValueRangeEmptyValueSet
                    |> raiseExc []

                else if (vu |> ValueUnit.getValue).Length > (Constants.MAX_CALC_COUNT * Constants.MAX_CALC_COUNT) then
                    (vu |> ValueUnit.getValue).Length |> Exceptions.ValueSetOverflow |> raiseExc []
                else if vu |> hasNegative then
                    vu |> Exceptions.ValueRangeNegativeValue |> raiseExc []
                else
                    vu |> ValueUnit.applyToValue Array.sort |> ValueSet


            /// <summary>
            /// Get the <c>ValueUnit</c> of a <c>ValueSet</c>.
            /// </summary>
            let toValueUnit (ValueSet vu) = vu


            let apply f (ValueSet vu) = vu |> f


            /// <summary>
            /// Map f to the <c>ValueUnit</c> of a <c>ValueSet</c>.
            /// </summary>
            /// <param name="f">The mapping function</param>
            let map f (ValueSet vu) = vu |> f |> create


            /// <summary>
            /// Prune the <c>ValueUnit</c> of a <c>ValueSet</c> to at most n values on rounded steps.
            /// </summary>
            /// <remarks>
            /// With an increment, the multiples of the finest step that leaves at most n values are
            /// kept. A step counts when it is in the unit group of the values and is a multiple of
            /// the increment, compared in the unit of the values. Without a step for the unit group
            /// the step is 1, then multiples of 1. When a step leaves more than n values and the
            /// next fewer than two, or there is no next step, the multiples of that step times m are
            /// kept. The minimum and maximum come back only when fewer than two values remain.
            /// Without an increment, n values are kept spread over the set.
            /// </remarks>
            let prune steps incr n =
                fun vu ->
                    let u = vu |> ValueUnit.getUnit
                    let xs = vu |> ValueUnit.getValue |> Array.distinct

                    // off-grid ends are dropped, unless fewer than two values would remain
                    let withEnds ys =
                        if ys |> Array.length >= 2 then
                            ys
                        else
                            [| xs |> Array.min; yield! ys; xs |> Array.max |]
                            |> Array.distinct
                            |> Array.sort

                    let onGrid s = xs |> Array.filter (BigRational.isMultiple s)

                    let rec timesM s m =
                        let ys = onGrid (s * m)
                        if ys |> Array.length <= n then ys else timesM s (m + 1N)

                    let rec pick steps =
                        match steps with
                        | [] -> [||]
                        | [ s ] ->
                            if onGrid s |> Array.length <= n then
                                onGrid s
                            else
                                timesM s 2N
                        | s :: (next :: _ as rest) ->
                            if onGrid s |> Array.length <= n then onGrid s
                            elif onGrid next |> Array.length < 2 then timesM s 2N
                            else pick rest

                    let v =
                        match
                            incr
                            |> Option.filter (ValueUnit.eqsGroup vu)
                            |> Option.map (ValueUnit.convertTo u >> ValueUnit.getValue)
                        with
                        | _ when xs |> Array.length <= n -> vu |> ValueUnit.getValue
                        | Some [| incr |] ->
                            let ofGroup =
                                steps
                                |> List.filter (ValueUnit.eqsGroup vu)
                                |> List.collect (ValueUnit.convertTo u >> ValueUnit.getValue >> Array.toList)

                            let usable =
                                (if ofGroup |> List.isEmpty then [ 1N ] else ofGroup)
                                |> List.filter (BigRational.isMultiple incr)
                                |> List.distinct
                                |> List.sort

                            // no rounded step fits the increment: the multiples of the increment
                            if usable |> List.isEmpty then
                                timesM incr 1N |> withEnds
                            else
                                usable |> pick |> withEnds
                        | _ -> vu |> ValueUnit.getValue |> Array.prune n

                    vu |> ValueUnit.setValue v
                |> map


            /// <summary>
            /// Convert the unit of a <c>ValueSet</c> to u.
            /// </summary>
            let setUnit u = map (ValueUnit.convertTo u)


            /// <summary>
            /// Get the minimum value of a <c>ValueSet</c>.
            /// </summary>
            let getMin (ValueSet vu) = vu |> Minimum.minElement


            /// <summary>
            /// Get the maximum value of a <c>ValueSet</c>.
            /// </summary>
            let getMax (ValueSet vu) = vu |> Maximum.maxElement


            /// <summary>
            /// Get the median value of a <c>ValueSet</c>.
            /// </summary>
            let getMedian =
                fun vu -> vu |> ValueUnit.medianValue |> Option.defaultValue vu
                |> map


            /// <summary>
            /// Count the number of values in a <c>ValueSet</c>.
            /// </summary>
            let count (ValueSet vu) = vu |> ValueUnit.getValue |> Array.length


            /// <summary>
            /// Check if a <c>ValueSet</c> is solved
            /// </summary>
            let isSolved = count >> ((=) 1)


            /// <summary>
            /// Check if a <c>ValueSet</c> is empty.
            /// </summary>
            let isEmpty (ValueSet vu) = vu |> ValueUnit.isEmpty


            /// <summary>
            /// Check if a <c>ValueSet</c> contains a value.
            /// </summary>
            /// <param name="v">The value to check</param>
            /// <remarks>
            /// Uses ValueUnit equality, so 1000 milligram equals 1 gram.
            /// </remarks>
            let contains v (ValueSet vu) = vu |> ValueUnit.containsValue v


            /// <summary>
            /// Calculate the intersection of two <c>ValueSet</c>s.
            /// </summary>
            /// <remarks>
            /// Returns a 'ValueSet' that contains the values that are
            /// in both 'ValueSet's and that has the unit of the first 'ValueSet'.
            /// </remarks>
            let intersect (ValueSet vu1) (ValueSet vu2) =
                vu1
                |> ValueUnit.intersect vu2
                |> ValueUnit.convertTo (vu1 |> ValueUnit.getUnit)
                |> create


            /// <summary>
            /// Check if the first <c>ValueSet</c> is a subset of the second <c>ValueSet</c>.
            /// </summary>
            let isSubset vs1 vs2 =
                let ValueSet vu1, ValueSet vu2 = vs1, vs2
                ValueUnit.isSubset vu1 vu2


            /// <summary>
            /// Check if the first <c>ValueSet</c> is equal to the second <c>ValueSet</c>.
            /// </summary>
            /// <remarks>
            /// Uses ValueUnit equality, so 1000 milligram equals 1 gram.
            /// </remarks>
            let eqs (ValueSet vu1) (ValueSet vu2) = vu1 =? vu2


            /// <summary>
            /// Filters out the values that are zero or negative.
            /// </summary>
            /// <remarks>
            /// Will throw an exception if the resulting <c>ValueSet</c> is empty.
            /// </remarks>
            let nonZeroAndPositive = map (ValueUnit.filterValues (fun br -> br > 0N))


            /// <summary>
            /// Get the indices of the values in the first <c>ValueSet</c> that are also in the second <c>ValueSet</c>.
            /// </summary>
            let getIndices vs1 vs2 =
                let ValueSet vu1, ValueSet vu2 = vs1, vs2

                ValueUnit.getIndices vu1 vu2


            /// <summary>
            /// Pick the values at the given indices from a <c>ValueSet</c>.
            /// </summary>
            /// <param name="indices">The indices of the values to pick</param>
            /// <returns>A <c>ValueSet</c> with the picked values</returns>
            let pickIndices indices =
                function
                | ValueSet vu -> vu |> ValueUnit.pickIndices indices |> ValueSet


            /// <summary>
            /// Apply a binary operator to two <c>ValueSet</c>s.
            /// </summary>
            /// <param name="op">The operator to apply</param>
            /// <param name="vs1">The first <c>ValueSet</c></param>
            /// <param name="vs2">The second <c>ValueSet</c></param>
            let calc op vs1 vs2 =
                let ValueSet vu1, ValueSet vu2 = vs1, vs2
                // a negative difference lies outside the domain of a value set
                vu1 |> op <| vu2 |> ValueUnit.filter (fun v -> v >= 0N) |> create


            /// <summary>
            /// Create a <c>ValueSet</c> from an <c>Increment</c>, <c>Minimum</c> and a <c>Maximum</c>.
            /// </summary>
            /// <param name="min">The minimum</param>
            /// <param name="incr">The increment</param>
            /// <param name="max">The maximum</param>
            /// <remarks>
            /// If the increment is the result of a calculation, it is possible
            /// that the set will contain more values that would be obtained by the
            /// calculation. If you multiply a <c>ValueSet</c> [3;6] with a <c>ValueSet</c>
            /// [2;4;6] you get [6;12;18;24;36]. However, if you create a value set
            /// using a minimum of 6, an increment of 6 and a maximum of 36, you get
            /// [6;12;18;24;30;36]. However, 30 cannot be multiplying [3;6] with [2;4;6].
            /// </remarks>
            let minIncrMaxToValueSet min incr max =
                let min = min |> Minimum.toValueUnit |> ValueUnit.getBaseValue

                let max = max |> Maximum.toValueUnit |> ValueUnit.getBaseValue

                incr
                |> Increment.toValueUnit
                |> ValueUnit.toBase
                |> ValueUnit.applyToValue (fun incr ->
                    [|
                        for mi in min do
                            for ma in max do
                                BigRational.minIncrMaxToSeq mi incr ma |> Seq.toArray
                    |]
                    |> Array.collect id
                )
                |> ValueUnit.toUnit
                |> create


            /// <summary>
            /// Get a string representation of a <c>ValueSet</c>.
            /// </summary>
            /// <param name="exact">Whether values should be printed 'exact'</param>
            /// <param name="vs">The <c>ValueSet</c></param>
            let toString exact vs =
                let (ValueSet vu) = vs
                let count = ValueUnit.getValue >> Array.length

                if vu |> count <= 10 then
                    $"""[{vu |> ValueUnit.toStr exact}]"""
                else
                    let first3 = vu |> ValueUnit.takeFirst 3
                    let last3 = vu |> ValueUnit.takeLast 3
                    $"[{first3 |> ValueUnit.toStr exact} .. {last3 |> ValueUnit.toStr exact}]"


            /// <summary>
            /// Get a markdown representation of a <c>ValueSet</c>.
            /// </summary>
            /// <param name="prec">The precision to print values with</param>
            /// <param name="vs">The <c>ValueSet</c></param>
            let toMarkdown prec vs =
                let (ValueSet vu) = vs
                let count = ValueUnit.getValue >> Array.length

                if vu |> count <= 3 then
                    $"""{vu |> ValueUnit.toDelimitedString true prec}"""
                else

                    let first1 = vu |> ValueUnit.takeFirst 1
                    let last1 = vu |> ValueUnit.takeLast 1

                    let first1 = first1 |> ValueUnit.toDelimitedString false prec

                    $"{first1} - {last1 |> ValueUnit.toDelimitedString true prec}"


        /// Creates a minimum, maximum, increment or value set property of a variable, and converts a property to a
        /// value range or to text.
        module Property =


            let createMinProp b v = v |> Minimum.create b |> MinProp
            let createMinInclProp = createMinProp true
            let createMinExclProp = createMinProp false
            let createMaxProp b v = v |> Maximum.create b |> MaxProp
            let createMaxInclProp = createMaxProp true
            let createMaxExclProp = createMaxProp false
            let createIncrProp vs = vs |> Increment.create |> IncrProp
            let createValsProp vs = vs |> ValueSet.create |> ValsProp


            let mapValue f =
                function
                | MinProp min -> min |> Minimum.map f f |> MinProp
                | MaxProp max -> max |> Maximum.map f f |> MaxProp
                | IncrProp incr -> incr |> Increment.map f |> IncrProp
                | ValsProp vs -> vs |> ValueSet.map f |> ValsProp


            let toValueRange p =

                match p with
                | MinProp min -> min |> Min
                | MaxProp max -> (Minimum.zero true, max) |> MinMax
                | IncrProp incr -> (Minimum.zero true, incr) |> MinIncr
                | ValsProp vs -> vs |> ValSet


            let getMin =
                function
                | MinProp min -> min |> Some
                | _ -> None


            let getMax =
                function
                | MaxProp max -> max |> Some
                | _ -> None


            let getIncr =
                function
                | IncrProp incr -> incr |> Some
                | _ -> None


            let toString exact =
                function
                | MinProp min -> $"{min |> Minimum.toString exact}.."
                | MaxProp max -> $"..{max |> Maximum.toString exact}"
                | IncrProp incr -> $"..{incr |> Increment.toString exact}.."
                | ValsProp vs -> vs |> ValueSet.toString exact


        // === START ValueRange ===

        /// <summary>
        /// Map a function over a <c>ValueRange</c>.
        /// </summary>
        /// <param name="fMin">The function to apply to a <c>Minimum</c></param>
        /// <param name="fMax">The function to apply to a <c>Maximum</c></param>
        /// <param name="fMinMax">The function to apply to a <c>MinMax</c></param>
        /// <param name="fIncr">The function to apply to an <c>Increment</c></param>
        /// <param name="fMinIncr">The function to apply to a <c>MinIncr</c></param>
        /// <param name="fIncrMax">The function to apply to an <c>IncrMax</c></param>
        /// <param name="fMinIncrMax">The function to apply to a <c>MinIncrMax</c></param>
        /// <param name="fValueSet">The function to apply to a <c>ValueSet</c></param>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>The mapped <c>ValueRange</c></returns>
        let map fMin fMax fMinMax fIncr fMinIncr fIncrMax fMinIncrMax fValueSet vr =
            match vr with
            | Unrestricted -> vr
            | NonZeroPositive -> vr
            | Min min -> min |> fMin |> Min
            | Max max -> max |> fMax |> Max
            | MinMax(min, max) -> (min, max) |> fMinMax |> MinMax
            | Incr incr -> incr |> fIncr |> Incr
            | MinIncr(min, incr) -> (min, incr) |> fMinIncr |> MinIncr
            | IncrMax(incr, max) -> (incr, max) |> fIncrMax |> IncrMax
            | MinIncrMax(min, incr, max) -> (min, incr, max) |> fMinIncrMax |> MinIncrMax
            | ValSet vs -> vs |> fValueSet |> ValSet


        /// <summary>
        /// Apply a function to a <c>ValueRange</c>.
        /// </summary>
        /// <param name="unr">Constant for <c>Unrestricted</c></param>
        /// <param name="nonZero">Constant for <c>NonZeroNoneNegative</c></param>
        /// <param name="fMin">The function to apply to a <c>Minimum</c></param>
        /// <param name="fMax">The function to apply to a <c>Maximum</c></param>
        /// <param name="fMinMax">The function to apply to a <c>MinMax</c></param>
        /// <param name="fIncr">The function to apply to an <c>Increment</c></param>
        /// <param name="fMinIncr">The function to apply to a <c>MinIncr</c></param>
        /// <param name="fIncrMax">The function to apply to an <c>IncrMax</c></param>
        /// <param name="fMinIncrMax">The function to apply to a <c>MinIncrMax</c></param>
        /// <param name="fValueSet">The function to apply to a <c>ValueSet</c></param>
        /// <returns>The result of applying the function to the <c>ValueRange</c></returns>
        let apply unr nonZero fMin fMax fMinMax fIncr fMinIncr fIncrMax fMinIncrMax fValueSet =
            function
            | Unrestricted -> unr
            | NonZeroPositive -> nonZero
            | Min min -> min |> fMin
            | Max max -> max |> fMax
            | MinMax(min, max) -> (min, max) |> fMinMax
            | Incr incr -> incr |> fIncr
            | MinIncr(min, incr) -> (min, incr) |> fMinIncr
            | IncrMax(incr, max) -> (incr, max) |> fIncrMax
            | MinIncrMax(min, incr, max) -> (min, incr, max) |> fMinIncrMax
            | ValSet vs -> vs |> fValueSet


        /// <summary>
        /// Prune, limit the number of values, in a <c>ValueRange</c>.
        /// </summary>
        /// <remarks>
        /// Only a <c>ValueSet</c> can be pruned. The other <c>ValueRange</c>s
        /// are left untouched.
        /// </remarks>
        let prune steps incr n = map id id id id id id id (ValueSet.prune steps incr n)


        /// <summary>
        /// Map a function to the ValueUnit of a <c>ValueRange</c>.
        /// </summary>
        /// <param name="f">The function to apply to the <c>ValueUnit</c></param>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>The mapped <c>ValueRange</c></returns>
        let mapValueUnit f vr =
            vr
            |> map
                (Minimum.map f f)
                (Maximum.map f f)
                (fun (min, max) -> (min |> Minimum.map f f, max |> Maximum.map f f))
                (Increment.map f)
                (fun (min, incr) -> (min |> Minimum.map f f, incr |> Increment.map f))
                (fun (incr, max) -> (incr |> Increment.map f, max |> Maximum.map f f))
                (fun (min, incr, max) -> (min |> Minimum.map f f, incr |> Increment.map f, max |> Maximum.map f f))
                (ValueSet.map f)


        /// <summary>
        /// Check whether all <c>ValueUnit</c>s in a <c>ValueRange</c> belong to the same
        /// <c>ValueUnit.Group</c>.
        /// </summary>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>True if all <c>ValueUnit</c>s belong to the same <c>ValueUnit.Group</c></returns>
        let allSameUnitGroup vr =
            let fMinMax (min, max) =
                min |> Minimum.toValueUnit |> ValueUnit.eqsGroup (max |> Maximum.toValueUnit)

            let fMinIncr (min, incr) =
                min |> Minimum.toValueUnit |> ValueUnit.eqsGroup (incr |> Increment.toValueUnit)

            let fIncrMax (incr, max) =
                incr |> Increment.toValueUnit |> ValueUnit.eqsGroup (max |> Maximum.toValueUnit)

            let fMinIncrMax (min, incr, max) =
                min |> Minimum.toValueUnit |> ValueUnit.eqsGroup (incr |> Increment.toValueUnit)
                && incr |> Increment.toValueUnit |> ValueUnit.eqsGroup (max |> Maximum.toValueUnit)

            vr
            |> apply
                true
                true
                (fun _ -> true)
                (fun _ -> true)
                fMinMax
                (fun _ -> true)
                fMinIncr
                fIncrMax
                fMinIncrMax
                (fun _ -> true)


        /// <summary>
        /// Map a function to the ValueUnit of a <c>ValueRange</c>.
        /// </summary>
        /// <param name="f">The function to apply to the <c>ValueUnit</c></param>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>The mapped <c>ValueRange</c></returns>
        let applyValueUnit f vr =
            vr
            |> apply
                None
                None
                (Minimum.apply f f)
                (Maximum.apply f f)
                (fun (min, _) -> min |> Minimum.apply f f)
                (Increment.apply f)
                (fun (min, _) -> min |> Minimum.apply f f)
                (fun (incr, _) -> incr |> Increment.apply f)
                (fun (min, _, _) -> min |> Minimum.apply f f)
                (ValueSet.apply f)


        /// <summary>
        /// Convert the unit of a <c>ValueRange</c> to u.
        /// </summary>
        /// <param name="u">The unit to convert to</param>
        let convertToUnit u = mapValueUnit (ValueUnit.convertTo u)


        /// <summary>
        /// Get the unit of a <c>ValueRange</c> if all <c>ValueUnit</c>s belong to
        /// the same <c>ValueUnit.Group</c>. Otherwise return <c>None</c>.
        /// </summary>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>The unit of the <c>ValueRange</c> or <c>None</c></returns>
        let getUnit vr =
            if vr |> allSameUnitGroup then
                vr |> applyValueUnit (ValueUnit.getUnit >> Some)
            else
                None


        /// <summary>
        /// Check whether two <c>ValueRange</c>s have the same <c>ValueUnit.Group</c>.
        /// </summary>
        /// <param name="vr1">The first <c>ValueRange</c></param>
        /// <param name="vr2">The second <c>ValueRange</c></param>
        /// <returns>True if both <c>ValueRange</c>s have the same <c>ValueUnit.Group</c></returns>
        let eqsUnitGroup vr1 vr2 =
            match vr1 |> getUnit, vr2 |> getUnit with
            | Some un1, Some un2 -> un1 |> ValueUnit.Group.eqsGroup un2
            | _ -> true


        /// <summary>
        /// Set the unit of a <c>ValueRange</c> to unt.
        /// </summary>
        /// <param name="unt">The unit to set</param>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>The <c>ValueRange</c> with the new unit</returns>
        let setUnit unt vr = vr |> mapValueUnit (ValueUnit.setUnit unt)


        /// <summary>
        /// Count the number of values in a <c>ValueRange</c>.
        /// Returns 0 if no count is possible.
        /// </summary>
        /// <remarks>
        /// Only when value range is a ValueSet there can be a count.
        /// </remarks>
        let cardinality =
            let zero _ = 0
            apply 0 0 zero zero zero zero zero zero zero ValueSet.count


        let isSolved =
            let returnFalse = Boolean.returnFalse

            apply
                false
                false
                returnFalse
                returnFalse
                returnFalse
                returnFalse
                returnFalse
                returnFalse
                returnFalse
                ValueSet.isSolved


        /// <summary>
        /// Checks whether a <c>BigRational</c> is between an optional
        /// min and an optional max
        /// </summary>
        /// <param name="min">The optional minimum</param>
        /// <param name="max">The optional maximum</param>
        /// <param name="br">The <c>BigRational</c> to check</param>
        /// <returns>True if br is between min and max</returns>
        /// <example>
        /// <code>
        /// let min = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let max = Maximum.create true ( [| 5N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let br = 4N
        /// br |> isBetweenMinMax min max // returns true
        /// let br = 6N
        /// br |> isBetweenMinMax min max // returns false
        /// let max = None
        /// br |> isBetweenMinMax min max // returns true
        /// </code>
        /// </example>
        let isBetweenMinMax min max br =
            let fMin =
                function
                | None -> true
                | Some(Minimum.MinIncl m) -> m |> ValueUnit.getBaseValue |> Array.forall (fun v -> br >= v)
                | Some(Minimum.MinExcl m) -> m |> ValueUnit.getBaseValue |> Array.forall (fun v -> br > v)

            let fMax =
                function
                | None -> true
                | Some(Maximum.MaxIncl m) -> m |> ValueUnit.getBaseValue |> Array.forall (fun v -> br <= v)

                | Some(Maximum.MaxExcl m) -> m |> ValueUnit.getBaseValue |> Array.forall (fun v -> br < v)

            (fMin min) && (fMax max)


        /// <summary>
        /// Checks whether a <c>BigRational</c> is a multiple of an optional
        /// incr.
        /// </summary>
        /// <param name="incrOpt"></param>
        /// <param name="br"></param>
        /// <example>
        /// <code>
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let br = 4N
        /// br |> isMultipleOfIncr incr // returns true
        /// let br = 5N
        /// br |> isMultipleOfIncr incr // returns false
        /// let incr = None
        /// br |> isMultipleOfIncr incr // returns true
        /// </code>
        /// </example>
        let isMultipleOfIncr incrOpt br =
            let isDiv i = br |> BigRational.isMultiple i

            match incrOpt with
            | None -> true
            | Some(Increment incr) -> incr |> ValueUnit.getBaseValue |> Seq.exists isDiv


        /// <summary>
        /// Filter a set of <c>ValueSet</c> according
        /// to min max and incr constraints
        /// </summary>
        /// <param name="minOpt">The optional minimum</param>
        /// <param name="incrOpt">The optional increment</param>
        /// <param name="maxOpt">The optional maximum</param>
        /// <returns>
        /// A <c>ValueSet</c> that contains the values that are between min and max
        /// and that are a multiple of incr.
        /// </returns>
        /// <example>
        /// <code>
        /// let vs = [| 1N; 2N; 3N; 4N; 5N; 6N; 7N; 8N; 9N; 10N |] |> ValueUnit.create Units.Mass.gram |> ValueSet.create
        /// vs |> filter (Some (Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram))) None None
        /// // returns ValueSet (ValueUnit ([|3N; 4N; 5N; 6N; 7N; 8N; 9N; 10N|], Mass (Gram 1N)))
        /// vs |> filter None None None // will return the same ValueSet
        /// </code>
        /// </example>
        let filter minOpt incrOpt maxOpt (ValueSet vs) =
            try
                vs
                |> ValueUnit.filter (fun v -> v |> isBetweenMinMax minOpt maxOpt && v |> isMultipleOfIncr incrOpt)
                |> ValueSet.create
            with e ->
                let min = minOpt |> Option.map (Minimum.toString false) |> Option.defaultValue ""

                let incr = incrOpt |> Option.map (Increment.toString false) |> Option.defaultValue ""

                let max = maxOpt |> Option.map (Maximum.toString false) |> Option.defaultValue ""
                let vs = vs |> ValueUnit.toStringDutchShort

                $"filter with min = '%s{min}', incr = '%s{incr}', max = '%s{max}' and vs = '%s{vs}' gives empty set"
                |> Exceptions.ValueRangeEmptyValueSet
                |> raiseExc []


        /// <summary>
        /// Check if max = min.
        /// </summary>
        /// <param name="max">The maximum</param>
        /// <param name="min">The minimum</param>
        /// <remarks>
        /// Min can only be equal to max if both are inclusive!
        /// </remarks>
        let minEQmax max min =
            match min, max with
            | Minimum.MinIncl min, Maximum.MaxIncl max -> min =? max
            | _ -> false


        /// <summary>
        /// Checks whether <c>Minimum</c> min > <c>Maximum</c> max.
        /// Note that inclusivity or exclusivity of a minimum and maximum must be
        /// accounted for.
        /// </summary>
        /// <param name="max">The maximum</param>
        /// <param name="min">The minimum</param>
        /// <example>
        /// <code>
        /// let min = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
        /// let max = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
        /// min |> minGTmax max // returns true
        /// </code>
        /// </example>
        let minGTmax max min =
            match min, max with
            | Minimum.MinIncl min, Maximum.MaxIncl max -> min >? max
            | Minimum.MinExcl min, Maximum.MaxIncl max
            | Minimum.MinExcl min, Maximum.MaxExcl max
            | Minimum.MinIncl min, Maximum.MaxExcl max -> min >=? max


        /// <summary>
        /// Checks whether <c>Minimum</c> min &lt;= <c>Maximum</c> max
        /// </summary>
        /// <param name="max">The maximum</param>
        /// <param name="min">The minimum</param>
        /// <remarks>
        /// Note that inclusivity or exclusivity of a minimum and maximum must be
        /// accounted for.
        /// </remarks>
        /// <example>
        /// <code>
        /// let min = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
        /// let max = Maximum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
        /// min |> minSTEmax max // returns false
        /// </code>
        /// </example>
        let minSTEmax max min = min |> minGTmax max |> not


        let minIsMultipleOf incr min =
            let b, vu = min |> Minimum.toBoolValueUnit

            if not b then
                false
            else
                vu |> Increment.create |> Increment.isMultipleOf incr


        /// <summary>
        /// Create a <c>Minimum</c> that is a multiple of incr.
        /// </summary>
        /// <param name="incr">The increment</param>
        /// <param name="min">The minimum</param>
        /// <example>
        /// <code>
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram)
        /// let min = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
        /// min |> minMultipleOf incr // returns Minimum.MinIncl (ValueUnit ([|4N|], Mass (Gram 1N)))
        /// </code>
        /// </example>
        /// <remarks>
        /// Note that the resulting min is always inclusive and greater than
        /// or equal to the original min.
        /// </remarks>
        let minMultipleOf incr min =
            if (min, incr) |> MinIncr |> allSameUnitGroup |> not then
                invalidArg (nameof incr) $"{min}, {incr} don't have the same unit group"

            min |> Minimum.multipleOf incr


        /// Check if max is a multiple of incr
        let maxIsMultipleOf incr max =
            let b, vu = max |> Maximum.toBoolValueUnit

            if not b then
                false
            else
                vu |> Increment.create |> Increment.isMultipleOf incr


        /// <summary>
        /// Create a <c>Maximum</c> that is a multiple of incr.
        /// </summary>
        /// <param name="incr">The increment</param>
        /// <param name="max">The maximum</param>
        /// <example>
        /// <code>
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram)
        /// let max = Maximum.create false ( [| 5N |] |> ValueUnit.create Units.Mass.gram)
        /// max |> maxMultipleOf incr // returns Maximum.MaxIncl (ValueUnit ([|4N|], Mass (Gram 1N)))
        /// </code>
        /// </example>
        /// <remarks>
        /// Note that the resulting max is always inclusive and smaller than
        /// or equal to the original max.
        /// </remarks>
        let maxMultipleOf incr max =
            if (incr, max) |> IncrMax |> allSameUnitGroup |> not then
                invalidArg (nameof max) $"{incr}, {max} don't have the same unit group"

            max |> Maximum.multipleOf incr


        /// An Unrestricted ValueRange.
        let unrestricted = Unrestricted


        /// A ValueRange that contains only non-zero, positive values.
        let nonZeroPositive = NonZeroPositive


        /// <summary>
        /// Create a <c>MinMax</c> <c>ValueRange</c>. If min > max raises
        /// an <c>MinLargerThanMax</c> exception. If min equals max, a <c>ValueSet</c> with
        /// value min (= max).
        /// </summary>
        /// <param name="min">The minimum</param>
        /// <param name="max">The maximum</param>
        /// <returns>A <c>MinMax</c> <c>ValueRange</c></returns>
        /// <exception cref="Exceptions.ValueRangeMinLargerThanMaxException">When min > max</exception>
        let minMaxToValueRange min max =
            let minUnit, maxUnit =
                min |> Minimum.toValueUnit |> ValueUnit.getUnit, max |> Maximum.toValueUnit |> ValueUnit.getUnit

            let min, max =
                match minUnit, maxUnit with
                | ZeroUnit, _ when maxUnit <> NoUnit && maxUnit <> ZeroUnit -> min |> Minimum.setUnit maxUnit, max
                | _, ZeroUnit when minUnit <> NoUnit && minUnit <> ZeroUnit -> min, max |> Maximum.setUnit minUnit
                | _ -> min, max

            if (min, max) |> MinMax |> allSameUnitGroup |> not then
                invalidArg (nameof max) $"{min}, {max} don't have the same unit group"

            if min |> minGTmax max then
                // printfn $"min:\n{min}\nmax:\n{max}"
                (min, max) |> Exceptions.Message.ValueRangeMinLargerThanMax |> raiseExc []

            elif min |> minEQmax max then
                min |> Minimum.toValueUnit |> ValueSet.create |> ValSet

            else
                (min, max) |> MinMax


        /// <summary>
        /// Create a <c>MinIncr</c> <c>ValueRange</c>.
        /// </summary>
        /// <param name="min">The minimum</param>
        /// <param name="incr">The increment</param>
        /// <returns>A <c>MinIncr</c> <c>ValueRange</c></returns>
        /// <example>
        /// <code>
        /// let min = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram)
        /// minIncrToValueRange min incr
        /// // returns MinIncr (Minimum.MinIncl (ValueUnit ([|4N|], Mass (Gram 1N))), Increment (ValueUnit ([|2N|], Mass (Gram 1N))))
        /// </code>
        /// </example>
        /// <remarks>
        /// Note that the resulting min is always inclusive and greater than
        /// or equal to the original min and is a multiple of incr.
        /// </remarks>
        let minIncrToValueRange min incr =
            // note that incr cannot have a ZeroUnit or NoUnit!
            let minUnit, incrUnit =
                min |> Minimum.toValueUnit |> ValueUnit.getUnit, incr |> Increment.toValueUnit |> ValueUnit.getUnit

            let min =
                match minUnit with
                | ZeroUnit when incrUnit <> ZeroUnit && incrUnit <> NoUnit -> min |> Minimum.setUnit incrUnit
                | _ -> min

            if (min, incr) |> MinIncr |> allSameUnitGroup |> not then
                invalidArg (nameof incr) $"{min}, {incr} don't have the same unit group"

            let min =
                if min |> Minimum.hasZeroUnit then
                    min
                else
                    min |> minMultipleOf incr

            (min, incr) |> MinIncr


        /// <summary>
        /// Create an <c>IncrMax</c> <c>ValueRange</c>.
        /// </summary>
        /// <param name="incr">The increment</param>
        /// <param name="max">The maximum</param>
        /// <returns>An <c>IncrMax</c> <c>ValueRange</c></returns>
        /// <example>
        /// <code>
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram)
        /// let max = Maximum.create false ( [| 5N |] |> ValueUnit.create Units.Mass.gram)
        /// incrMaxToValueRange incr max
        /// // returns IncrMax (Increment (ValueUnit ([|2N|], Mass (Gram 1N))), Maximum.MaxIncl (ValueUnit ([|4N|], Mass (Gram 1N))))
        /// </code>
        /// </example>
        /// <remarks>
        /// Note that the resulting max is always inclusive and smaller than
        /// or equal to the original max and is a multiple of incr.
        /// </remarks>
        let incrMaxToValueRange incr max =
            // note that incr cannot have a ZeroUnit or NoUnit!
            let maxUnit, incrUnit =
                max |> Maximum.toValueUnit |> ValueUnit.getUnit, incr |> Increment.toValueUnit |> ValueUnit.getUnit

            let max =
                match maxUnit with
                | ZeroUnit when incrUnit <> ZeroUnit && incrUnit <> NoUnit -> max |> Maximum.setUnit incrUnit
                | _ -> max

            if (incr, max) |> IncrMax |> allSameUnitGroup |> not then
                invalidArg (nameof max) $"{incr}, {max} don't have the same unit group"

            (incr, max |> maxMultipleOf incr) |> IncrMax


        /// <summary>
        /// Create a <c>MinIncrMax</c> <c>ValueRange</c>.
        /// </summary>
        /// <param name="min">The minimum</param>
        /// <param name="incr">The increment</param>
        /// <param name="max">The maximum</param>
        /// <exception cref="Exceptions.ValueRangeMinLargerThanMaxException">When min > max</exception>
        let minIncrMaxToValueRange min incr max =
            // note that incr cannot have a ZeroUnit or NoUnit!
            let minUnit, incrUnit, maxUnit =
                min |> Minimum.toValueUnit |> ValueUnit.getUnit,
                incr |> Increment.toValueUnit |> ValueUnit.getUnit,
                max |> Maximum.toValueUnit |> ValueUnit.getUnit

            let min =
                if minUnit <> ZeroUnit then
                    min
                else
                    min |> Minimum.setUnit incrUnit

            let max =
                if maxUnit <> ZeroUnit then
                    max
                else
                    max |> Maximum.setUnit incrUnit

            if (min, incr, max) |> MinIncrMax |> allSameUnitGroup |> not then
                invalidArg (nameof max) $"{min}, {incr}, {max} don't have the same unit group"

            let min = min |> minMultipleOf incr
            let max = max |> maxMultipleOf incr

            if min |> minGTmax max then
                (min, max) |> Exceptions.Message.ValueRangeMinLargerThanMax |> raiseExc []
            else if (min |> minEQmax max) then
                ValueSet.minIncrMaxToValueSet min incr max |> ValSet
            else
                MinIncrMax(min, incr, max)


        /// Create a Minimum Range that is
        /// either inclusive or exclusive.
        let createMin isIncl m = m |> Minimum.create isIncl |> Min


        /// Create a range from 0, inclusive, to a maximum that is
        /// either inclusive or exclusive.
        let createMax isIncl m =
            m |> Maximum.create isIncl |> minMaxToValueRange (Minimum.zero true)


        /// <summary>
        /// Create a <c>Range</c> with a <c>Minimum</c> and a <c>Maximum</c>.
        /// </summary>
        /// <param name="min">The minimum</param>
        /// <param name="minIncl">Whether the minimum is inclusive</param>
        /// <param name="max">The maximum</param>
        /// <param name="maxIncl">Whether the maximum is inclusive</param>
        let createMinMax min minIncl max maxIncl =
            let min = min |> Minimum.create minIncl
            let max = max |> Maximum.create maxIncl

            minMaxToValueRange min max


        /// Create a range of the multiples of an increment, from 0.
        let createIncr incr =
            incr |> Increment.create |> minIncrToValueRange (Minimum.zero true)


        /// Create a ValueSet ValueRange.
        let createValSet brs = brs |> ValueSet.create |> ValSet


        /// Create a MinIncr ValueRange.
        let createMinIncr min minIncl incr =
            incr |> Increment.create |> minIncrToValueRange (Minimum.create min minIncl)


        /// Create a IncrMax ValueRange.
        let createIncrMax incr max maxIncl =
            max |> Maximum.create maxIncl |> incrMaxToValueRange (incr |> Increment.create)


        /// <summary>
        /// Create a ValueRange depending on the values of min, incr and max.
        /// </summary>
        /// <param name="min">Optional Minimum</param>
        /// <param name="incr">Optional Increment</param>
        /// <param name="max">Optional Maximum</param>
        /// <param name="vs">Optional ValueSet</param>
        /// <returns>A <c>ValueRange</c></returns>
        /// <example>
        /// <code>
        /// let min = Minimum.create ( [| 3N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let max = Maximum.create ( [| 5N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let incr = None
        /// let vs = None
        /// create true min incr max vs
        /// // returns MinMax (Minimum.MinIncl (ValueUnit ([|3N|], Mass (Gram 1N))), Maximum.MaxIncl (ValueUnit ([|5N|], Mass (Gram 1N))))
        /// </code>
        /// </example>
        let create min incr max vs =
            match vs with
            | None ->
                match min, incr, max with
                | None, None, None -> unrestricted
                | _ ->
                    // a range without a minimum starts at 0, inclusive
                    let min = min |> Option.defaultValue (Minimum.zero true)

                    match incr, max with
                    | None, None -> min |> Min
                    | None, Some max -> minMaxToValueRange min max
                    | Some incr, None -> minIncrToValueRange min incr
                    | Some incr, Some max -> minIncrMaxToValueRange min incr max
            | Some vs -> vs |> filter min incr max |> ValSet


        /// Get an optional Minimum in a ValueRange
        let getMin =
            apply
                None
                None
                Some
                Option.none
                (fst >> Some)
                Option.none
                (fst >> Some)
                Option.none
                (Tuple.fstOf3 >> Some)
                ValueSet.getMin


        /// Get an optional Increment in a ValueRange
        let getIncr =
            apply
                None
                None
                Option.none
                Option.none
                Option.none
                Some
                (snd >> Some)
                (fst >> Some)
                (Tuple.sndOf3 >> Some)
                Option.none


        /// Get an optional Maximum in a ValueRange
        let getMax =
            apply
                None
                None
                Option.none
                Some
                (snd >> Some)
                Option.none
                Option.none
                (snd >> Some)
                (Tuple.thrdOf3 >> Some)
                ValueSet.getMax


        /// Get an optional ValueSet in a ValueRange
        let getValSet =
            apply None None Option.none Option.none Option.none Option.none Option.none Option.none Option.none Some


        /// Get all of min, incr, max and valSet in a ValueRange
        /// as a tuple
        let getMinIncrMaxOrValueSet vr = vr |> getMin, vr |> getIncr, vr |> getMax, vr |> getValSet


        /// Check whether a ValueRange has a minimum that is exclusive and zero.
        let isMinExclusiveZero vr =
            match vr |> getMinIncrMaxOrValueSet with
            | Some min, None, None, None ->
                match min |> Minimum.toBoolValueUnit with
                | false, vu -> vu |> ValueUnit.isZero
                | _ -> false
            | _ -> false


        /// <summary>
        /// Checks whether a value is in a <c>ValueRange</c>.
        /// </summary>
        /// <param name="vu">The ValueUnit (value)</param>
        /// <param name="vr">The ValueRange</param>
        /// <example>
        /// <code>
        /// let min = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let vr = create true min None None None
        /// let vu = [| 4N |] |> ValueUnit.create Units.Mass.gram
        /// vr |> contains vu // returns true
        /// let incr = Increment.create ( [| 3N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let vr = create true None incr None None
        /// vr |> contains vu // returns false
        /// </code>
        /// </example>
        let contains vu vr =
            match vr with
            | ValSet vs -> vs |> ValueSet.contains vu
            | _ ->
                let min = vr |> getMin
                let max = vr |> getMax

                let incr = vr |> getIncr

                vu |> ValueUnit.getBaseValue |> Array.forall (isBetweenMinMax min max)
                && vu |> ValueUnit.getBaseValue |> Array.forall (isMultipleOfIncr incr)


        /// <summary>
        /// Apply a new newIncr to a <c>ValueRange</c> vr.
        /// </summary>
        /// <param name="newIncr">The new increment</param>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>The resulting (more restrictive) <c>ValueRange</c></returns>
        /// <remarks>
        /// The resulting increment is the least common multiple of the new and the previous
        /// increment, so it holds only the values that lie on both. The resulting ValueRange
        /// will be equal or more restrictive than the original.
        /// </remarks>
        /// <example>
        /// <code>
        /// let min = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let vr = create true min incr None None
        /// // a value range with a minimum = 4 and an increment = 2
        /// let newIncr = Increment.create ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
        /// vr |> setIncr newIncr
        /// // returns [6..6..>, i.e. a ValueRange with a Minimum = 6 and
        /// // an increment = 6, the least common multiple of 2 and 3
        /// </code>
        /// </example>
        let setIncr newIncr vr =
            let restrict = Increment.restrict newIncr

            let nonZero =
                match newIncr |> Increment.toValueUnit |> Minimum.minElement with
                | Some min -> (min, newIncr) |> MinIncr
                | None -> NonZeroPositive

            let fMin min = minIncrToValueRange min newIncr

            let fMax max = incrMaxToValueRange newIncr max

            let fMinMax (min, max) = minIncrMaxToValueRange min newIncr max

            let fIncr = restrict >> Incr

            let fMinIncr (min, incr) = minIncrToValueRange min (incr |> restrict)

            let fIncrMax (incr, max) = incrMaxToValueRange (incr |> restrict) max

            let fMinIncrMax (min, incr, max) = minIncrMaxToValueRange min (incr |> restrict) max

            let fValueSet = filter None (Some newIncr) None >> ValSet

            vr
            |> apply
                (minIncrToValueRange (Minimum.zero true) newIncr)
                nonZero
                fMin
                fMax
                fMinMax
                fIncr
                fMinIncr
                fIncrMax
                fMinIncrMax
                fValueSet


        /// <summary>
        /// Apply a new <c>Minimum</c> newMin to a <c>ValueRange</c> vr.
        /// </summary>
        /// <param name="newMin">The new <c>Minimum</c></param>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>The resulting (more restrictive) <c>ValueRange</c></returns>
        /// <remarks>
        /// A new minimum can only be set if it is larger than the previous minimum.
        /// Also, when an increment is set, the new minimum must be a multiple of the
        /// increment. When a new minimum cannot be set, the original ValueRange is returned.
        /// </remarks>
        /// <example>
        /// <code>
        /// let min = Minimum.create true ( [| 3N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let vr = create true min incr None None
        /// // a value range with a minimum = 4 and an increment = 2
        /// let newMin = Minimum.create true ( [| 5N |] |> ValueUnit.create Units.Mass.gram)
        /// vr |> setMin newMin
        /// // returns [6..2..>, i.e. a ValueRange with a Minimum = 6 and
        /// // and increment = 2
        /// </code>
        /// </example>
        let setMin newMin (vr: ValueRange) =
            let restrict = Minimum.restrict newMin

            let nonZero = newMin |> Minimum.nonZeroAndPositive |> Min

            let fMin = restrict >> Min

            let fMax max = minMaxToValueRange newMin max

            let fMinMax (min, max) = minMaxToValueRange (min |> restrict) max

            let fIncr incr = minIncrToValueRange newMin incr

            let fMinIncr (min, incr) = minIncrToValueRange (min |> restrict) incr

            let fIncrMax (incr, max) = minIncrMaxToValueRange newMin incr max

            let fMinIncrMax (min, incr, max) = minIncrMaxToValueRange (min |> restrict) incr max

            let fValueSet = filter (Some newMin) None None >> ValSet

            vr
            |> apply (newMin |> Min) nonZero fMin fMax fMinMax fIncr fMinIncr fIncrMax fMinIncrMax fValueSet


        /// <summary>
        /// Apply a new <c>Maximum</c> newMax to a <c>ValueRange</c> vr.
        /// </summary>
        /// <remarks>
        /// If maximum cannot be set the original <c>ValueRange</c> is returned.
        /// So it always returns an equal or more restrictive, ValueRange.
        /// </remarks>
        /// <param name="newMax">The new <c>Maximum</c></param>
        /// <param name="vr">The <c>ValueRange</c></param>
        /// <returns>The resulting (more restrictive) <c>ValueRange</c></returns>
        /// <example>
        /// <code>
        /// let max = Maximum.create true ( [| 5N |] |> ValueUnit.create Units.Mass.gram) |> Some
        /// let vr = create true None None max None
        /// // a value range with a maximum = 5
        /// let newMax = Maximum.create true ( [| 4N |] |> ValueUnit.create Units.Mass.gram)
        /// vr |> setMax newMax
        /// // returns a ValueRange with a Maximum = 4
        /// </code>
        ///</example>
        let setMax newMax (vr: ValueRange) =
            let restrict = Maximum.restrict newMax

            let nonZero = newMax |> Maximum.nonZeroAndPositive |> MinMax

            let fMin min = minMaxToValueRange min newMax

            let fMax max = max |> restrict |> Max

            let fMinMax (min, max) = minMaxToValueRange min (max |> restrict)

            let fIncr incr = incrMaxToValueRange incr newMax

            let fMinIncr (min, incr) = minIncrMaxToValueRange min incr newMax

            let fIncrMax (incr, max) = incrMaxToValueRange incr (max |> restrict)

            let fMinIncrMax (min, incr, max) = minIncrMaxToValueRange min incr (max |> restrict)

            let fValueSet = filter None None (Some newMax) >> ValSet

            vr
            |> apply
                (minMaxToValueRange (Minimum.zero true) newMax)
                nonZero
                fMin
                fMax
                fMinMax
                fIncr
                fMinIncr
                fIncrMax
                fMinIncrMax
                fValueSet


        /// <summary>
        /// Apply a new <c>ValueSet</c> newVs to a <c>ValueRange</c> vr.
        /// </summary>
        /// <param name="newVs">The new ValueSet</param>
        /// <param name="vr">The ValueRange</param>
        /// <returns>The resulting (more restrictive) <c>ValueRange</c></returns>
        /// <remarks>
        /// The resulting ValueRange will be equal or more restrictive than the original.
        /// This means that if the new ValueSet is empty, the original ValueRange is returned.
        /// If the new ValueSet contains values the result will be an intersection of the
        /// original ValueRange and the new ValueSet. A NonZeroPositive ValueRange drops the
        /// value 0 from the new ValueSet.
        /// </remarks>
        /// <example>
        /// <code>
        /// let vs = [| 1N..1N..10N |] |> ValueUnit.create Units.Mass.gram |> ValueSet.create
        /// let vr = create true None None None (Some vs)
        /// let newVs = [| 6N..2N..16N |] |> ValueUnit.create Units.Mass.gram |> ValueSet.create
        /// vr |> setValueSet newVs
        /// // returns a ValueRange with a values 6, 8 and 10
        /// </code>
        /// </example>
        let setValueSet newVs (vr: ValueRange) =
            let min, incr, max, oldVs = vr |> getMin, vr |> getIncr, vr |> getMax, vr |> getValSet

            // a NonZeroPositive range has no Minimum, but excludes 0
            let min =
                match vr with
                | NonZeroPositive ->
                    newVs
                    |> ValueSet.toValueUnit
                    |> ValueUnit.getUnit
                    |> ValueUnit.zero
                    |> Minimum.create false
                    |> Some
                | _ -> min

            match oldVs with
            | None -> newVs |> filter min incr max
            | Some vs -> newVs |> ValueSet.intersect vs
            |> ValSet


        /// <summary>
        /// Make a ValueRange non zero and non negative. I.e., with at least
        /// a minimum that excludes zero.
        /// </summary>
        /// <param name="vr">The ValueRange</param>
        /// <returns>The resulting (more restrictive) non zero and non negative <c>ValueRange</c></returns>
        let nonZeroAndPositive vr =
            let fMin min = min |> Minimum.nonZeroAndPositive |> Min

            let fMax max = max |> Maximum.nonZeroAndPositive |> MinMax

            let fMinMax (min, max) =
                let newMin, max = max |> Maximum.nonZeroAndPositive
                let min = min |> Minimum.restrict newMin

                minMaxToValueRange min max

            let fIncr incr =
                match incr |> Increment.toValueUnit |> Minimum.minElement with
                | Some min -> (min, incr) |> MinIncr
                | None -> NonZeroPositive

            let fMinIncr (min, incr) =
                let min = min |> Minimum.nonZeroAndPositive
                minIncrToValueRange min incr

            let fIncrMax (incr, max) =
                let newMin, max = max |> Maximum.nonZeroAndPositive

                minIncrMaxToValueRange newMin incr max

            let fMinIncrMax (min, incr, max) =
                let newMin, max = max |> Maximum.nonZeroAndPositive
                let min = min |> Minimum.restrict newMin

                minIncrMaxToValueRange min incr max

            let fValueSet = ValueSet.nonZeroAndPositive >> ValSet

            vr
            |> apply NonZeroPositive NonZeroPositive fMin fMax fMinMax fIncr fMinIncr fIncrMax fMinIncrMax fValueSet


        /// <summary>
        /// Get the count of a ValueRange with a Minimum, Increment and a Maximum.
        /// </summary>
        /// <param name="min">The Minimum</param>
        /// <param name="incr">The Increment</param>
        /// <param name="max">The Maximum</param>
        /// <returns>The count of the ValueRange</returns>
        /// <remarks>
        /// The Minimum and Maximum are restricted to multiples of the Increment.
        /// Therefore, they will also be inclusive.
        /// </remarks>
        /// <example>
        /// <code>
        /// let min = Minimum.create false ( [| 3N |] |> ValueUnit.create Units.Mass.gram)
        /// let max = Maximum.create true ( [|7N |] |> ValueUnit.create Units.Mass.gram)
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram)
        /// minIncrMaxCount min incr max // returns 2
        /// </code>
        /// </example>
        let minIncrMaxCount min incr max =
            let min = min |> Minimum.multipleOf incr |> Minimum.toValueUnit |> ValueUnit.getBaseValue

            let max = max |> Maximum.multipleOf incr |> Maximum.toValueUnit |> ValueUnit.getBaseValue

            incr
            |> Increment.toValueUnit
            |> ValueUnit.getBaseValue
            |> Array.map (fun i ->
                [|
                    for mi in min do
                        for ma in max do
                            if i > (ma - mi) then 0N else 1N + (ma - mi) / i
                |]
                |> Array.sum
            )
            |> Array.sum


        /// The values of a range as one list, when it is a list, or a min, increment and max of fewer
        /// than maxCount values.
        let tryToValueSet maxCount vr =
            match vr with
            | ValSet vs -> Some vs
            | MinIncrMax(min, incr, max) ->
                let vu = incr |> Increment.toValueUnit
                let single v =
                    [| v |] |> ValueUnit.create (vu |> ValueUnit.getUnit) |> Increment.create

                // each increment is counted on its own before the list is made, so no list of more
                // than maxCount values per increment is built
                if
                    vu
                    |> ValueUnit.getValue
                    |> Array.forall (fun v -> minIncrMaxCount min (single v) max < BigRational.FromInt maxCount)
                then
                    ValueSet.minIncrMaxToValueSet min incr max
                    |> Some
                    |> Option.filter (fun vs -> vs |> ValueSet.count < maxCount)
                else
                    None
            | _ -> None


        /// <summary>
        /// Try and increase the increment of a <c>ValueRange</c> vr to an
        /// increment in incrs such that the resulting ValueRange contains
        /// at most maxCount values.
        /// </summary>
        /// <param name="maxCount">The maximum count</param>
        /// <param name="incrs">The increment list</param>
        /// <param name="vr">The ValueRange</param>
        /// <returns>The resulting (more restrictive) <c>ValueRange</c></returns>
        /// <remarks>
        /// A ValueRange that already holds at most maxCount values is left as it is.
        /// When there is no increment in the list that can be used to increase
        /// the increment of the ValueRange to the maximum count, the largest possible
        /// increment is used.
        /// </remarks>
        /// <example>
        /// <code>
        /// let min = Minimum.create true ( [| 2N |] |> ValueUnit.create Units.Mass.gram)
        /// let max = Maximum.create true ( [| 1_000N |] |> ValueUnit.create Units.Mass.gram)
        /// let incr = Increment.create ( [| 2N |] |> ValueUnit.create Units.Mass.gram)
        /// minIncrMaxCount min incr max // returns 500
        /// let incrs = [2N;20N;50N;100N;500N] |> List.map (fun i -> Increment.create ( [| i |] |> ValueUnit.create Units.Mass.gram))
        /// let vr = create true (Some min) (Some incr) (Some max) None
        /// increaseIncrement 10N incrs vr
        /// // returns a ValueRange with a Minimum = 100 and an Increment = 100
        /// // and a Maximum = 1_000, such that the count of the ValueRange is &lt;= 10
        /// </code>
        /// </example>
        let increaseIncrement maxCount incrs vr =
            match vr with
            // a range that already fits keeps its increment
            | MinIncrMax(min, incr, max) when minIncrMaxCount min incr max <= maxCount -> vr
            | MinIncrMax(min, incr, max) ->
                // only use increments larger than the original
                let incrs =
                    incrs
                    |> List.filter (fun i -> (i |> Increment.toValueUnit) > (incr |> Increment.toValueUnit))

                if incrs |> List.isEmpty then
                    vr
                else
                    incrs
                    |> List.fold
                        (fun (b, acc) i ->
                            if b then
                                (b, acc)
                            else
                                let b = minIncrMaxCount min i max <= maxCount

                                try
                                    let acc = acc |> setIncr i
                                    (b, acc)
                                with _ ->
                                    (false, acc)
                        )
                        (false, vr)
                    |> snd
            | _ -> vr


        /// Set the minimum value of a ValueRange to a ValueSet
        /// with only the minimum value.
        let setMinValue vr =
            let toMin min =
                let b, vu = min |> Minimum.toBoolValueUnit
                if b then ValueSet.create vu |> ValSet else vr

            match vr with
            | Min min
            | MinMax(min, _)
            | MinIncrMax(min, _, _) -> min |> toMin
            | ValSet vs -> vs |> ValueSet.getMin |> Option.map toMin |> Option.defaultValue vr
            | _ -> vr


        /// Set the maximum value of a ValueRange to a ValueSet
        /// with only the maximum value.
        let setMaxValue vr =
            let toMax max =
                let b, vu = max |> Maximum.toBoolValueUnit
                if b then ValueSet.create vu |> ValSet else vr

            match vr with
            | Max max
            | MinMax(_, max)
            | MinIncrMax(_, _, max) -> max |> toMax
            | ValSet vs -> vs |> ValueSet.getMax |> Option.map toMax |> Option.defaultValue vr
            | _ -> vr


        /// Set the median value of a ValueRange to a ValueSet
        /// with only the median value.
        let setMedianValue vr =
            match vr with
            | MinIncrMax(min, incr, max) -> ValueSet.minIncrMaxToValueSet min incr max |> Some
            | ValSet vs -> vs |> Some
            | _ -> None
            |> Option.map (ValueSet.getMedian >> ValSet)
            |> Option.defaultValue vr


        /// Get the indices of the values in a ValueRange vr1
        /// that are also in a ValueRange vr2.
        let getIndices vr1 vr2 =
            match vr1, vr2 with
            | ValSet vs1, ValSet vs2 -> ValueSet.getIndices vs1 vs2
            | _ -> [||]


        /// Pick the values at the given indices from a ValueRange vr.
        let pickIndices indices vr =
            match vr with
            | ValSet vs -> vs |> ValueSet.pickIndices indices |> ValSet
            | _ -> vr


        /// Set the ValueRange to Unrestricted.
        let clear var = { var with Values = Unrestricted }


        /// Check if ValueRange vr1 is equal to ValueRange vr2.
        let eqs vr1 vr2 =
            match vr1, vr2 with
            | Unrestricted, Unrestricted
            | NonZeroPositive, NonZeroPositive -> true
            | Min m1, Min m2 -> m1 |> Minimum.eqs m2
            | Max m1, Max m2 -> m1 |> Maximum.eqs m2
            | MinMax(min1, max1), MinMax(min2, max2) -> min1 |> Minimum.eqs min2 && max1 |> Maximum.eqs max2
            | Incr incr1, Incr incr2 -> incr1 |> Increment.eqs incr2
            | MinIncr(min1, incr1), MinIncr(min2, incr2) -> min1 |> Minimum.eqs min2 && incr1 |> Increment.eqs incr2
            | IncrMax(incr1, max1), IncrMax(incr2, max2) -> max1 |> Maximum.eqs max2 && incr1 |> Increment.eqs incr2
            | MinIncrMax(min1, incr1, max1), MinIncrMax(min2, incr2, max2) ->
                min1 |> Minimum.eqs min2
                && incr1 |> Increment.eqs incr2
                && max1 |> Maximum.eqs max2
            | ValSet vs1, ValSet vs2 -> vs1 |> ValueSet.eqs vs2
            | _ -> false


        /// Create a string (to print) representation of a ValueRange by
        /// supplying the optional min, incr and max of the ValueRange.
        /// Exact true prints exact BigRationals, when false
        /// print as floating numbers
        let print exact isNonZero min incr max vs =
            if isNonZero then
                "<0..>"

            else
                let printRange min incr max =
                    let minToStr = Minimum.toString exact
                    let maxToStr = Maximum.toString exact
                    let incrToStr = Increment.toString exact

                    match min, incr, max with
                    | None, None, None -> "<..>"
                    | Some min, None, None -> $"{min |> minToStr}..>"
                    | Some min, None, Some max -> $"{min |> minToStr}..{max |> maxToStr}"
                    | None, None, Some max -> $"<..{max |> maxToStr}"
                    | None, Some incr, None -> $"<..{incr |> incrToStr}..>"
                    | Some min, Some incr, None -> $"{min |> minToStr}..{incr |> incrToStr}..>"
                    | None, Some incr, Some max -> $"<..{incr |> incrToStr}..{max |> maxToStr}"
                    | Some min, Some incr, Some max -> $"{min |> minToStr}..{incr |> incrToStr}..{max |> maxToStr}"

                match vs with
                | Some vs -> $"{vs |> ValueSet.toString exact}"
                | None -> printRange min incr max


        /// Convert a ValueRange to a string.
        let toString exact vr =
            let fVs vs = print exact false None None None (Some vs)

            let unr = print exact false None None None None

            let nonZero = print exact true None None None None

            let print min incr max = print exact false min incr max None

            let fMin min = print (Some min) None None

            let fMax max = print None None (Some max)

            let fIncr incr = print None (Some incr) None

            let fMinIncr (min, incr) = print (Some min) (Some incr) None

            let fIncrMax (incr, max) = print None (Some incr) (Some max)

            let fMinIncrMax (min, incr, max) = print (Some min) (Some incr) (Some max)

            let fMinMax (min, max) = print (Some min) None (Some max)

            vr
            |> apply unr nonZero fMin fMax fMinMax fIncr fMinIncr fIncrMax fMinIncrMax fVs


        /// Convert a ValueRange to a markdown string.
        let toMarkdown prec vr =
            let print prec isNonZero min max vs =
                if isNonZero then
                    "<0..>"

                else
                    let printRange min max =
                        let minToStr withUnit = Minimum.toMarkdown withUnit prec
                        let maxToStr = Maximum.toMarkdown prec

                        match min, max with
                        | None, None -> ""
                        | Some min, None -> $"{min |> minToStr true} .."
                        | None, Some max -> $".. {max |> maxToStr}"
                        | Some min, Some max -> $"{min |> minToStr false} - {max |> maxToStr}"

                    match vs with
                    | Some vs -> $"{vs |> ValueSet.toMarkdown prec}"
                    | None -> printRange min max

            let fVs vs = print prec false None None (Some vs)

            let unr = print prec false None None None

            let nonZero = print prec true None None None

            let print min max = print prec false min max None

            let fMin min = print (Some min) None

            let fMax max = print None (Some max)

            let fIncr _ = print None None

            let fMinIncr (min, _) = print (Some min) None

            let fIncrMax (_, max) = print None (Some max)

            let fMinIncrMax (min, _, max) = print (Some min) (Some max)

            let fMinMax (min, max) = print (Some min) (Some max)

            vr
            |> apply unr nonZero fMin fMax fMinMax fIncr fMinIncr fIncrMax fMinIncrMax fVs


        /// Calculates the minimum and the maximum of the product, quotient, sum or difference of two ranges from the
        /// limits and signs of both ranges. A divisor range that starts at zero, inclusive or exclusive, gives no
        /// limit.
        ///
        /// For example, <1N..3N] * <4N..5N> = <4N..15N>, where an angle bracket marks an exclusive limit and a square
        /// bracket an inclusive limit.
        module MinMaxCalculator =

            open Utils.ValueUnit.Operators


            /// Calculate x1 and x2 with operator op
            /// and use incl1 and inc2 to determine whether
            /// the result is inclusive. Use constructor c to
            /// create the optional result.
            let calc c op x1 x2 =
                let (vu1Opt, incl1), (vu2Opt, incl2) = x1, x2
                // determine if the result should be inclusive
                let isIncl =
                    match incl1, incl2 with
                    | true, true -> true
                    | _ -> false
                // create a zero with unit by multiplication or division
                let createZero incl u1 u2 =
                    match u1, u2 with
                    | NoUnit, _
                    | ZeroUnit, _
                    | _, NoUnit
                    | _, ZeroUnit -> ValueUnit.zero ZeroUnit
                    | _ ->
                        // multiplication or division with first value = zero
                        // always results in zero
                        (ValueUnit.zero u1) |> op <| (ValueUnit.one u2)
                    |> c incl
                    |> Some

                let u1, u2 =
                    vu1Opt |> Option.map ValueUnit.getUnit |> Option.defaultValue NoUnit,
                    vu2Opt |> Option.map ValueUnit.getUnit |> Option.defaultValue NoUnit

                let vu1IsZero, vu2IsZero =
                    vu1Opt |> Option.map ValueUnit.isZero |> Option.defaultValue false,
                    vu2Opt |> Option.map ValueUnit.isZero |> Option.defaultValue false

                match vu1Opt, incl1, vu2Opt, incl2, vu1IsZero, vu2IsZero, op with
                // if both values are None then the result is None
                | None, _, None, _, _, _, _ -> None
                // if both values are Some and are not zero then the result is Some
                | Some v1, _, Some v2, _, false, false, _ -> v1 |> op <| v2 |> c isIncl |> Some

                // MULTIPLICATION
                // when any of the two values is zero incl, the result
                // of multiplication will always be zero incl
                | _, true, _, _, true, _, Mul
                | _, _, _, true, _, true, Mul -> createZero true u1 u2
                // when any of the two values is zero excl, the result
                // of multiplication will always be zero excl
                | _, false, _, _, true, _, Mul
                | _, _, _, false, _, true, Mul -> createZero false u1 u2
                // multiplication by Some non-zero by a None will result in a None
                | None, _, Some _, _, false, false, Mul
                | Some _, _, None, _, false, false, Mul -> None

                // DIVISION
                // a divisor of zero gives no quotient, so a divisor range that starts at zero, inclusive or
                // exclusive, gives an unbounded result
                | _, _, _, _, _, true, Div -> None
                // a zero value that divided by another value will always result in zero
                | _, _, _, _, true, _, Div -> createZero incl1 u1 u2
                // a None divided by any nonzero Some value will be None
                | None, _, Some _, _, false, false, Div -> None
                // any value divided by an unlimited value will
                // result in zero value that is exclusive, i.e., will
                // approach zero but never reach it
                | Some _, _, None, _, false, false, Div -> createZero false u1 ZeroUnit

                // ADDITION
                // adding a None to another value always results in a None
                | None, _, Some _, _, _, _, Add
                | Some _, _, None, _, _, _, Add -> None
                // in any other case we can calculate the result
                | Some v1, _, Some v2, _, _, _, Add -> v1 |> op <| v2 |> c isIncl |> Some

                // SUBTRACTION
                // subtracting a None to another value always results in a None
                | None, _, Some _, _, _, _, Sub
                | Some _, _, None, _, _, _, Sub -> None
                // in any other case we can calculate the result
                | Some v1, _, Some v2, _, _, _, Sub -> v1 |> op <| v2 |> c isIncl |> Some


            /// Calculate an optional Minimum. A negative minimum becomes 0, inclusive, as a value range holds
            /// non-negative values only.
            let calcMin =
                calc (fun incl vu ->
                    if vu |> hasNegative then
                        vu |> ValueUnit.setValue [| 0N |] |> Minimum.create true
                    else
                        vu |> Minimum.create incl
                )


            /// Calculate an optional Maximum
            let calcMax = calc Maximum.create


            /// get the smallest minimum
            let minimize min1 min2 =
                match min1, min2 with
                | None, None -> None
                | Some _, None
                | None, Some _ -> None
                | Some m1, Some m2 ->
                    if m1 |> Minimum.minSTmin m2 then m1 else m2
                    |> Some


            /// get the largest maximum
            let maximize max1 max2 =
                match max1, max2 with
                | None, None -> None
                | Some _, None
                | None, Some _ -> None
                | Some m1, Some m2 ->
                    if m1 |> Maximum.maxGTmax m2 then m1 else m2
                    |> Some


            /// Match a min, max tuple min, max
            /// to:
            /// * PP: both positive
            /// * NN: both negative
            /// * NP: one negative, the other positive
            let (|PP|NN|NP|NZ|ZP|) (min, max) =
                match min, max with
                | Some min, _ when min |> ValueUnit.gtZero -> PP
                | _, Some max when max |> ValueUnit.stZero -> NN
                | Some min, Some max when min |> ValueUnit.stZero && max |> ValueUnit.gtZero -> NP
                | None, Some max when max |> ValueUnit.gtZero -> NP
                | Some min, None when min |> ValueUnit.stZero -> NP
                | None, None -> NP
                | _, Some max when max |> ValueUnit.isZero -> NZ
                | Some min, _ when min |> ValueUnit.isZero -> ZP
                // failing cases
                | Some min, Some max when min |> ValueUnit.isZero && max |> ValueUnit.isZero ->
                    //printfn "failing case"
                    $"{min} = {max} = 0"
                    |> Exceptions.ValueRangeMinMaxException
                    |> Exceptions.raiseExc None []

                | Some min, Some max when min |> ValueUnit.gteZero && max |> ValueUnit.stZero ->
                    $"{min} > {max}"
                    |> Exceptions.ValueRangeMinMaxException
                    |> Exceptions.raiseExc None []

                | _ ->
                    $"could not handle {min} {max}"
                    |> Exceptions.ValueRangeMinMaxException
                    |> Exceptions.raiseExc None []


            /// Calculate Minimum option and
            /// Maximum option for addition of
            /// (min1, max1) and (min2, max2)
            let addition min1 max1 min2 max2 =
                let min = calcMin (+) min1 min2
                let max = calcMax (+) max1 max2
                min, max


            /// Calculate Minimum option and
            /// Maximum option for subtraction of
            /// (min1, max1) and (min2, max2)
            let subtraction min1 max1 min2 max2 =
                let min = calcMin (-) min1 max2
                let max = calcMax (-) max1 min2
                min, max


            /// Calculate Minimum option and
            /// Maximum option for multiplication of
            /// (min1, max1) and (min2, max2)
            let multiplication min1 max1 min2 max2 =
                //printfn "start multiplication"
                match ((min1 |> fst), (max1 |> fst)), ((min2 |> fst), (max2 |> fst)) with
                | PP, PP -> // min = min1 * min2, max = max1 * max2
                    calcMin (*) min1 min2, calcMax (*) max1 max2
                | PP, ZP -> // min = min1 * min2, max = max1 * max2
                    calcMin (*) min1 min2, calcMax (*) max1 max2
                | PP, NN -> // min = max1 * min2, max = min1 * max2
                    calcMin (*) max1 min2, calcMax (*) min1 max2
                | PP, NZ -> // min = max1 * min2, max = min1 * max2
                    calcMin (*) max1 min2, calcMax (*) min1 max2
                | PP, NP -> // min = min1 * min2, max = max1 * max2
                    calcMin (*) max1 min2, calcMax (*) max1 max2

                | ZP, PP -> // min = min1 * min2, max = max1 * max2
                    calcMin (*) min1 min2, calcMax (*) max1 max2
                | ZP, ZP -> // min = min1 * min2, max = max1 * max2
                    calcMin (*) min1 min2, calcMax (*) max1 max2
                | ZP, NN -> // min = max1 * min2, max = min1 * max2
                    calcMin (*) max1 min2, calcMax (*) min1 max2
                | ZP, NZ -> // min = max1 * min2, max = min1 * max2
                    calcMin (*) max1 min2, calcMax (*) min1 max2
                | ZP, NP -> // min = min1 * min2, max = max1 * max2
                    calcMin (*) min1 min2, calcMax (*) max1 max2

                | NN, PP -> // min = min1 * max2, max = max1 * min2
                    calcMin (*) min1 max2, calcMax (*) max1 min2
                | NN, ZP -> // min = min1 * max2, max = max1 * min2
                    calcMin (*) min1 max2, calcMax (*) max1 min2
                | NN, NN -> // min = max1 * max2, max = min1 * min2
                    calcMin (*) max1 max2, calcMax (*) min1 min2
                | NN, NZ -> // min = max1 * max2, max = min1 * min2
                    calcMin (*) max1 max2, calcMax (*) min1 min2
                | NN, NP -> // min = min1 * max2, max = min1 * min2
                    calcMin (*) min1 max2, calcMax (*) min1 min2

                | NZ, PP -> // min = min1 * max2, max = max1 * min2
                    calcMin (*) min1 max2, calcMax (*) max1 min2
                | NZ, ZP -> // min = min1 * max2, max = max1 * min2
                    calcMin (*) min1 max2, calcMax (*) max1 min2
                | NZ, NN -> // min = max1 * max2, max = min1 * min2
                    calcMin (*) max1 max2, calcMax (*) min1 min2
                | NZ, NZ -> // min = max1 * max2, max = min1 * min2
                    calcMin (*) max1 max2, calcMax (*) min1 min2
                | NZ, NP -> // min = min1 * max2, max = min1 * min2
                    calcMin (*) min1 max2, calcMax (*) min1 min2

                | NP, PP -> // min = min1 * max2, max = max1 * max2
                    calcMin (*) min1 max2, calcMax (*) max1 max2
                | NP, ZP -> // min = min1 * max2, max = max1 * max2
                    calcMin (*) min1 max2, calcMax (*) max1 max2
                | NP, NN -> // min = max1 * min2, max = min1 * min2
                    calcMin (*) max1 min2, calcMax (*) min1 min2
                | NP, NZ -> // min = max1 * min2, max = min1 * min2
                    minimize (calcMin (*) min1 max2) (calcMin (*) min2 max1),
                    maximize (calcMax (*) max1 max2) (calcMax (*) min1 min2)
                | NP, NP -> // min = min1 * max2, max = max1 * max2
                    minimize (calcMin (*) min1 max2) (calcMin (*) min2 max1),
                    maximize (calcMax (*) max1 max2) (calcMax (*) min1 min2)


            /// Calculate Minimum option and
            /// Maximum option for division of
            /// (min1, max1) and (min2, max2)
            let division min1 max1 min2 max2 =
                match (min1 |> fst, max1 |> fst), (min2 |> fst, max2 |> fst) with
                | PP, PP -> // min = min1 / max2, max =	max1 / min2
                    calcMin (/) min1 max2, calcMax (/) max1 min2
                | PP, NN -> // min = max1 / max2	, max = min1 / min2
                    calcMin (/) max1 max2, calcMax (/) min1 min2
                | PP, ZP -> calcMin (/) min1 max2, calcMax (/) max1 min2

                | ZP, PP -> // min = min1 / max2, max =	max1 / min2
                    calcMin (/) min1 max2, calcMax (/) max1 min2
                | ZP, NN -> // min = max1 / max2	, max = min1 / min2
                    calcMin (/) max1 max2, calcMax (/) min1 min2
                | ZP, ZP -> calcMin (/) min1 max2, calcMax (/) max1 min2

                | NN, PP -> // min = min1 / min2, max = max1 / max2
                    calcMin (/) min1 min2, calcMax (/) max1 max2
                | NN, NN -> // min = max1 / min2	, max = min1 / max2
                    calcMin (/) max1 min2, calcMax (/) min1 max2
                | NN, NZ -> calcMin (/) max1 min2, calcMax (/) min1 max2
                | NN, ZP -> calcMin (/) min1 min2, calcMax (/) max1 max2

                | NZ, PP -> // min = min1 / min2, max = max1 / max2
                    calcMin (/) min1 min2, calcMax (/) max1 max2
                | NZ, NN -> // min = max1 / min2	, max = min1 / max2
                    calcMin (/) max1 min2, calcMax (/) min1 max2
                | NZ, NZ -> calcMin (/) max1 min2, calcMax (/) min2 max2

                | NP, PP -> // min = min1 / min2, max = max1 / min2
                    calcMin (/) min1 min2, calcMax (/) max1 min2
                | NP, NN -> // min = max1 / max2, max = min1 / max2
                    calcMin (/) max1 max2, calcMax (/) min1 max2
                // division by range containing zero
                | NN, NP
                | PP, NP
                | NP, NP
                | NZ, NP
                | ZP, NP

                | NP, ZP
                | NZ, ZP

                | PP, NZ
                | NP, NZ
                | ZP, NZ -> None, None


            /// Match the right minmax calculation
            /// according to the operand
            let calcMinMax op =
                match op with
                | Mul -> multiplication
                | Div -> division
                | Add -> addition
                | Sub -> subtraction


        /// <summary>
        /// Applies an infix operator <c>op</c> (either *, /, + or -)
        /// to <c>ValueRange</c> vr1 and vr2. If onlyMinIncrMax then
        /// only the minimum, increment and maximum are calculated.
        /// </summary>
        /// <param name="onlyMinIncrMax">Whether only the minimum, increment and maximum should be calculated</param>
        /// <param name="op">The infix operator</param>
        /// <param name="vr1">The first <c>ValueRange</c></param>
        /// <param name="vr2">The second <c>ValueRange</c></param>
        /// <returns>The resulting <c>ValueRange</c></returns>
        /// <example>
        /// <code>
        /// let vs1 = [| 1N; 2N; 3N |] |> ValueUnit.withUnit Units.Count.times |> ValueSet.create
        /// let vs2 = [| 4N; 5N; 6N |] |> ValueUnit.withUnit Units.Count.times |> ValueSet.create
        /// let vr1 = create true None None None (Some vs1)
        /// let vr2 = create true None None None (Some vs2)
        /// calc true (*) (vr1, vr2)
        /// // returns a ValueRange with a Minimum = 4 and a Maximum = 18
        /// calc false (*) (vr1, vr2)
        /// // returns a ValueRange [|4N; 5N; 6N; 8N; 10N; 12N; 15N; 18N|]
        /// </code>
        /// </example>
        let calc onlyMinIncrMax op (vr1, vr2) =

            let calcMinMax min1 max1 min2 max2 =
                let getMin m =
                    let incl =
                        match m with
                        | Some v -> v |> Minimum.isIncl
                        | None -> false

                    m |> Option.bind (Minimum.toValueUnit >> Some), incl

                let getMax m =
                    let incl =
                        match m with
                        | Some v -> v |> Maximum.isIncl
                        | None -> false

                    m |> Option.bind (Maximum.toValueUnit >> Some), incl

                MinMaxCalculator.calcMinMax op (min1 |> getMin) (max1 |> getMax) (min2 |> getMin) (max2 |> getMax)

            match vr1, vr2 with
            | Unrestricted, Unrestricted -> unrestricted
            | ValSet s1, ValSet s2 ->
                let c1 = s1 |> ValueSet.count
                let c2 = s2 |> ValueSet.count

                if
                    (not onlyMinIncrMax
                     && (c1 = 1 || c2 = 1 || c1 <= Constants.MAX_CALC_COUNT / (max c2 1)))
                    || (onlyMinIncrMax && c1 = 1 && c2 = 1)
                then
                    ValueSet.calc op s1 s2 |> ValSet
                else
                    let min1, max1 = vr1 |> getMin, vr1 |> getMax
                    let min2, max2 = vr2 |> getMin, vr2 |> getMax

                    let min, max = calcMinMax min1 max1 min2 max2

                    match min, max with
                    | None, None -> unrestricted
                    | _ -> create min None max None

            // A set with an increment results in a new set of increment
            // Need to match all scenarios with a ValueSet and an increment
            | ValSet s, Incr i
            | Incr i, ValSet s

            | ValSet s, MinIncr(_, i)
            | MinIncr(_, i), ValSet s

            | ValSet s, IncrMax(i, _)
            | IncrMax(i, _), ValSet s

            | ValSet s, MinIncrMax(_, i, _)
            | MinIncrMax(_, i, _), ValSet s ->

                let min1, max1 = vr1 |> getMin, vr1 |> getMax
                let min2, max2 = vr2 |> getMin, vr2 |> getMax

                let min, max = calcMinMax min1 max1 min2 max2

                // calculate a new Increment based upon the ValueSet and an Increment
                let incr1 = i |> Some

                let incr =
                    let (ValueSet vs) = s

                    match op, vr1 with
                    // the quotients of a value set divided by a range lie closer together
                    // as the range grows, so they have no increment
                    | ValueUnit.Operators.Div, ValSet _ -> None
                    // a range divided by a value set lies on the increment divided by each
                    // value; a value that divides another adds no quotient the larger value
                    // does not give, so only those are dropped, not the multiples
                    | ValueUnit.Operators.Div, _ ->
                        let vs =
                            // base values, as filter applies its predicate to base values
                            let brs = vs |> ValueUnit.getBaseValue

                            vs
                            |> ValueUnit.filter (fun v ->
                                v > 0N
                                && brs |> Array.exists (fun w -> w <> v && w |> BigRational.isMultiple v) |> not
                            )

                        let i = i |> Increment.toValueUnit
                        let c1 = i |> ValueUnit.getValue |> Array.length
                        let c2 = vs |> ValueUnit.getValue |> Array.length

                        // the same cap on the number of increments as Increment.calcOpt
                        if c2 = 0 || c1 > 10 / c2 then
                            None
                        else
                            i |> op <| vs |> Increment.create |> Some
                    | _ -> Increment.calcOpt op incr1 (vs |> Increment.create |> Some)

                match min, incr, max with
                | None, None, None -> unrestricted
                | _ -> create min incr max None // NOTE: need to set incr for correct min/max only calc

            // In any other case calculate min, incr and max
            | _ ->
                let min1, incr1, max1 = vr1 |> getMin, vr1 |> getIncr, vr1 |> getMax

                let min2, incr2, max2 = vr2 |> getMin, vr2 |> getIncr, vr2 |> getMax

                let min, max = calcMinMax min1 max1 min2 max2

                // only a sum of two ranges keeps an increment; a product lies on the product of
                // the increments, but not every multiple of it is a product, and that increment
                // is too fine to offer; a quotient lies on no increment at all
                let incr =
                    match op with
                    | ValueUnit.Operators.Add -> Increment.calcOpt op incr1 incr2
                    | _ -> None

                match min, incr, max with
                | None, None, None -> unrestricted
                | _ -> create min incr max None // NOTE: need to set incr for correct min/max only calc


        /// <summary>
        /// Checks whether a <c>ValueRange</c> vr1 is a subset of
        /// <c>ValueRange</c> vr2.
        /// </summary>
        /// <param name="vr1">The first <c>ValueRange</c></param>
        /// <param name="vr2">The second <c>ValueRange</c></param>
        /// <remarks>
        /// Only checks whether the <c>ValueSet</c> of vr1 is a subset of
        /// the <c>ValueSet</c> of vr2.
        /// </remarks>
        /// <example>
        /// <code>
        /// let vs1 = [| 1N; 2N; 3N |] |> ValueUnit.withUnit Units.Count.times |> ValueSet.create
        /// let vs2 = [| 2N; 3N |] |> ValueUnit.withUnit Units.Count.times |> ValueSet.create
        /// let vr1 = create true None None None (Some vs1)
        /// let vr2 = create true None None None (Some vs2)
        /// vr1 |> isSubSetOf vr2 // returns false
        /// vr2 |> isSubSetOf vr1 // returns true
        /// </code>
        /// </example>
        let valueSetIsSubsetOf vr2 vr1 =
            match vr1, vr2 with
            | ValSet s1, ValSet s2 -> ValueSet.isSubset s1 s2
            | _ -> false


        let isSubSetOf vr2 vr1 =
            match vr1, vr2 with
            | ValSet _, ValSet _ -> vr1 |> valueSetIsSubsetOf vr2
            | _ ->
                let min1, incr1, max1, _ = vr1 |> getMinIncrMaxOrValueSet
                let min2, incr2, max2, _ = vr2 |> getMinIncrMaxOrValueSet

                min2
                |> Option.map (fun m2 ->
                    min1
                    |> Option.map (fun m1 -> m1 |> Minimum.minGTEmin m2)
                    |> Option.defaultValue false
                )
                |> Option.defaultValue true
                && max2
                   |> Option.map (fun m2 ->
                       min1 |> Option.map (fun m1 -> m1 |> minSTEmax m2) |> Option.defaultValue true
                   )
                   |> Option.defaultValue true
                && max2
                   |> Option.map (fun m2 ->
                       max1
                       |> Option.map (fun m1 -> m1 |> Maximum.maxSTEmax m2)
                       |> Option.defaultValue false
                   )
                   |> Option.defaultValue true
                && min2
                   |> Option.map (fun m2 ->
                       max1 |> Option.map (fun m1 -> m2 |> minSTEmax m1) |> Option.defaultValue true
                   )
                   |> Option.defaultValue true
                && incr2
                   |> Option.map (fun i2 ->
                       incr1
                       |> Option.map (fun i1 -> i1 |> Increment.isMultipleOf i2)
                       |> Option.defaultValue true
                   )
                   |> Option.defaultValue true
                && incr2
                   |> Option.map (fun i2 ->
                       min1
                       |> Option.map (fun m1 -> m1 |> minIsMultipleOf i2)
                       |> Option.defaultValue true
                   )
                   |> Option.defaultValue true
                && incr2
                   |> Option.map (fun i2 ->
                       max1
                       |> Option.map (fun m1 -> m1 |> maxIsMultipleOf i2)
                       |> Option.defaultValue true
                   )
                   |> Option.defaultValue true


        /// <summary>
        /// Create a set of <c>Properties</c> from a <c>ValueRange</c>.
        /// </summary>
        /// <param name="vr"></param>
        /// <example>
        /// <code>
        /// let min = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Minimum.create true
        /// let incr = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Increment.create
        /// let max = 8N |> ValueUnit.singleWithUnit Units.Count.times |> Maximum.create false
        /// let vr = create true (Some min) (Some incr) (Some max) None
        /// vr |> toProperties
        /// // returns
        /// //     set
        /// //       [MinProp (MinIncl (ValueUnit ([|2N|], Count (Times 1N))));
        /// //        MaxProp (MaxIncl (ValueUnit ([|6N|], Count (Times 1N))));
        /// //        IncrProp (Increment (ValueUnit ([|2N|], Count (Times 1N))))]
        /// </code>
        /// </example>
        let toProperties vr =
            let unr = set []

            let nonZero = set []

            let fMin min = set [ min |> MinProp ]

            let fMax max = set [ max |> MaxProp ]

            let fMinMax (min, max) = set [ min |> MinProp; max |> MaxProp ]

            let fIncr incr = set [ incr |> IncrProp ]

            let fMinIncr (min, incr) = set [ min |> MinProp; incr |> IncrProp ]

            let fIncrMax (incr, max) = set [ incr |> IncrProp; max |> MaxProp ]

            let fMinIncrMax (min, incr, max) = set [ min |> MinProp; incr |> IncrProp; max |> MaxProp ]

            let fVs vs = set [ vs |> ValsProp ]

            vr
            |> apply unr nonZero fMin fMax fMinMax fIncr fMinIncr fIncrMax fMinIncrMax fVs


        /// <summary>
        /// Get the difference between two <c>ValueRange</c>s.
        /// </summary>
        /// <param name="vr1">The first ValueRange</param>
        /// <param name="vr2">The second ValueRange</param>
        /// <returns>The difference between the two ValueRanges</returns>
        /// <example>
        /// <code>
        /// let min = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Minimum.create true
        /// let incr = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Increment.create
        /// let max = 8N |> ValueUnit.singleWithUnit Units.Count.times |> Maximum.create false
        /// let vr1 = create true (Some min) (Some incr) None None
        /// let vr2 = create true None None (Some max) None
        /// vr1 |> diffWith vr2
        /// </code>
        /// </example>
        let diffWith vr1 vr2 = vr1 |> toProperties |> Set.difference (vr2 |> toProperties)


        /// Returns true when the values of the sorted array xs are distinct and each of them is in the sorted array
        /// ys, in one pass over both. A value set with a duplicate value changes when it is intersected.
        let sortedSubset (xs: BigRational[]) (ys: BigRational[]) =
            let mutable i = 0
            let mutable j = 0

            while i < xs.Length && j < ys.Length do
                if i > 0 && xs[i] = xs[i - 1] then
                    j <- ys.Length
                elif xs[i] = ys[j] then
                    i <- i + 1
                    j <- j + 1
                elif ys[j] < xs[i] then
                    j <- j + 1
                else
                    j <- ys.Length

            i = xs.Length


        /// Returns true when the value range expr cannot restrict the value range y, and false when that is not known.
        let cannotRestrict y expr =
            match y, expr with
            | _, Unrestricted -> true
            | ValSet(ValueSet vuY), ValSet(ValueSet vuE) ->
                ValueUnit.getUnit vuY = ValueUnit.getUnit vuE
                && sortedSubset (vuY |> ValueUnit.getValue) (vuE |> ValueUnit.getValue)
            | ValSet _, _
            | _, ValSet _ -> false
            // a maximum of 0 below the increment cannot be applied again, which raises an error
            | IncrMax(_, max), _ when max |> Maximum.toValueUnit |> ValueUnit.getValue |> Array.forall ((=) 0N) -> false
            | _ ->
                // a limit in another unit is converted when it is applied, which is a change
                let sameUnit vu1 vu2 = ValueUnit.getUnit vu1 = ValueUnit.getUnit vu2

                let check get cmp =
                    match expr |> get, y |> get with
                    | None, _ -> true
                    | Some e, Some o -> cmp e o
                    | Some _, None -> false

                check getIncr (=)
                && check
                    getMin
                    (fun e o ->
                        sameUnit (e |> Minimum.toValueUnit) (o |> Minimum.toValueUnit)
                        && o |> Minimum.minGTEmin e
                    )
                && check
                    getMax
                    (fun e o ->
                        sameUnit (e |> Maximum.toValueUnit) (o |> Maximum.toValueUnit)
                        && o |> Maximum.maxSTEmax e
                    )


        /// <summary>
        /// Set a <c>ValueRange</c> expr to a <c>ValueRange</c> y.
        /// So, the result is equal to or more restrictive than the original <c>y</c>.
        /// When expr cannot restrict y, y is returned; for an expr that is not a value set, after the overflow
        /// checks of its minimum and maximum.
        /// </summary>
        /// <param name="y">The <c>ValueRange</c> to apply to</param>
        /// <param name="expr">The <c>ValueRange</c> to apply</param>
        /// <returns>The resulting (restricted) <c>ValueRange</c></returns>
        /// <example>
        /// <code>
        /// let min = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Minimum.create true
        /// let incr = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Increment.create
        /// let max = 8N |> ValueUnit.singleWithUnit Units.Count.times |> Maximum.create false
        /// let vr1 = create true (Some min) (Some incr) None None
        /// let vr2 = create true None None (Some max) None
        /// vr1 |> applyExpr vr2
        /// // returns
        /// // MinIncrMax
        /// //   (MinIncl (ValueUnit ([|2N|], Count (Times 1N))),
        /// //    Increment (ValueUnit ([|2N|], Count (Times 1N))),
        /// //    MaxIncl (ValueUnit ([|6N|], Count (Times 1N))))
        /// </code>
        /// </example>
        let applyExpr y expr =

            let apply get set vr =
                match expr |> get with
                | Some m -> vr |> set m
                | None -> vr

            match expr with
            | ValSet vs -> if cannotRestrict y expr then y else y |> setValueSet vs
            | _ when cannotRestrict y expr ->
                expr |> getMin |> Option.iter Minimum.checkOverflow
                expr |> getMax |> Option.iter Maximum.checkOverflow
                y
            | _ -> y |> apply getIncr setIncr |> apply getMin setMin |> apply getMax setMax


        /// Holds the operators to calculate with two value ranges, on all values or on minimum, increment and maximum
        /// only, and to restrict a range.
        module Operators =

            let inline (^*) vr1 vr2 = calc false (*) (vr1, vr2)

            let inline (^/) vr1 vr2 = calc false (/) (vr1, vr2)

            let inline (^+) vr1 vr2 = calc false (+) (vr1, vr2)

            let inline (^-) vr1 vr2 = calc false (-) (vr1, vr2)


            let inline (@*) vr1 vr2 = calc true (*) (vr1, vr2)

            let inline (@/) vr1 vr2 = calc true (/) (vr1, vr2)

            let inline (@+) vr1 vr2 = calc true (+) (vr1, vr2)

            let inline (@-) vr1 vr2 = calc true (-) (vr1, vr2)

            let inline (@<-) vr1 vr2 = applyExpr vr1 vr2


    open ValueRange.Operators

    module Minimum = ValueRange.Minimum
    module Maximum = ValueRange.Maximum
    module Increment = ValueRange.Increment
    module ValueSet = ValueRange.ValueSet


    /// Create a Variable and passes
    /// the result to succ
    let create succ n vs =
        {
            Name = n
            Values = vs
        }
        |> succ


    /// Create a Variable and directly
    /// return the result.
    let createSucc = create id


    /// A Variable with an Unrestricted ValueRange
    let empty n = Unrestricted |> createSucc n


    /// Helper create function to
    /// store the result of a Variable
    /// calculation before applying to
    /// the actual result Variable.
    let createRes = createSucc ("Result" |> Name.createExc)


    /// Apply f to Variable var.
    let apply f (var: Variable) = var |> f


    /// Helper function for type inference
    let get = apply id


    /// Get the string representation of a Variable.
    let toString
        exact
        ({
             Name = n
             Values = vs
         }: Variable)
        =
        vs |> ValueRange.toString exact |> sprintf "%s %s" (n |> Name.toString)


    /// Get the string representation of a Variable.
    let toStringShort
        ({
             Name = n
             Values = vs
         }: Variable)
        =
        vs
        |> ValueRange.toString false
        |> sprintf "%s %s" (n |> Name.toStringReplace true)


    /// Get the Name of a Variable.
    let getName v = (v |> get).Name


    /// Get the ValueRange of a Variable.
    let getValueRange v = (v |> get).Values


    /// Check whether a Variable v contains
    /// a value v.
    let contains v vr = vr |> getValueRange |> ValueRange.contains v


    /// Change Name to n.
    let setName n v : Variable = { v with Name = n }


    /// Apply a ValueRange vr to
    /// Variable v.
    let setValueRange vr var =
        try
            { var with Values = (var |> get).Values @<- vr }

        with
        | Exceptions.SolverException errs -> (var, vr) |> Exceptions.VariableCannotSetValueRange |> raiseExc errs
        | e -> raise e


    /// Set the values to a ValueRange
    /// that prevents zero or negative values.
    let setNonZeroAndPositive v = { v with Values = v.Values |> ValueRange.nonZeroAndPositive }


    /// Get the number of distinct values
    /// Note that the valuerange has to be a ValueSet
    /// to get a count
    let count v = v |> getValueRange |> ValueRange.cardinality


    /// Checks whether a Variable has
    /// values (and therefore is a ValueSet).
    let hasValues var = var |> count |> (fun n -> n > 1)


    /// Checks whether v1 and v2 have the
    /// same Name
    let eqName v1 v2 = v1 |> getName = (v2 |> getName)


    /// Check whether the ValueRange of v1
    /// and v2 are equal.
    let eqValues var1 var2 = var1 |> getValueRange = (var2 |> getValueRange)


    let eqsUnitGroup var1 var2 =
        let vr1, vr2 = var1 |> getValueRange, var2 |> getValueRange
        vr1 |> ValueRange.eqsUnitGroup vr2


    /// Checks whether a Variable v is solved,
    /// i.e., there is but one possible value left.
    let isSolved var = var |> getValueRange |> _.IsValSet && var |> count = 1


    /// Checks whether a Variable is *solvable*
    /// i.e., can be further restricted to one value
    /// (or no values at all)
    let isSolvable = isSolved >> not


    /// Checks whether there are no restrictions to
    /// possible values a Variable can contain
    let isUnrestricted = getValueRange >> _.IsUnrestricted


    /// Checks whether the ValueRange of a Variable
    /// is non-zero and positive
    let isNonZeroPositive = getValueRange >> _.IsNonZeroPositive


    /// Checks whether the ValueRange of a Variable
    /// is a Minimum
    let isMin = getValueRange >> _.IsMin


    /// Checks whether the ValueRange of a Variable
    /// is a Maximum
    let isMax = getValueRange >> _.IsMax


    /// Checks whether the ValueRange of a Variable
    /// is a MinMax
    let isMinMax = getValueRange >> _.IsMinMax

    /// Checks whether the ValueRange of a Variable
    /// is an MinIncr
    let isMinIncr = getValueRange >> _.IsMinIncr


    /// Checks whether the ValueRange of a Variable
    /// is a MinIncrMax
    let isMinIncrMax = getValueRange >> _.IsMinIncrMax


    /// Checks whether the ValueRange of a Variable
    /// is a ValSet
    let isValSet = getValueRange >> _.IsValSet


    /// Checks whether the ValueRange of a Variable
    /// Minimum is exclusive zero
    let isMinExclusiveZero = getValueRange >> ValueRange.isMinExclusiveZero


    /// Apply the operator op to v1 and v2
    /// return an intermediate *result* Variable.
    let calc op (v1, v2) =
        try
            (v1 |> getValueRange) |> op <| (v2 |> getValueRange) |> createRes
        with
        | Exceptions.SolverException errs -> (v1, op, v2) |> Exceptions.VariableCannotCalcVariables |> raiseExc errs
        | e -> raise e


    /// <summary>
    /// Try and increase the increment of a <c>ValueRange</c> of a Variable to an
    /// increment in incrs such that the resulting ValueRange contains
    /// at most maxCount values.
    /// </summary>
    /// <param name="maxCount">The maximum count</param>
    /// <param name="incrs">The increment list</param>
    /// <param name="var">The Variable</param>
    /// <returns>The resulting (more restrictive) <c>ValueRange</c></returns>
    /// <remarks>
    /// When there is no increment in the list that can be used to increase
    /// the increment of the ValueRange to the maximum count, the largest possible
    /// increment is used.
    /// </remarks>
    let increaseIncrement maxCount incrs var =
        if var |> isMinIncrMax |> not then
            var
        else
            { var with Values = var.Values |> ValueRange.increaseIncrement maxCount incrs }


    /// <summary>
    /// Calculate a ValueSet for a Variable if the Value of the
    /// Variable is a MinIncrMax
    /// </summary>
    /// <param name="steps">The rounded steps the prune keeps the multiples of</param>
    /// <param name="n">Prune the ValueSet to n</param>
    /// <param name="var">The variable to change min incr max to a ValueSet</param>
    /// <returns>A Variable with a ValueSet if this can be calculated</returns>
    let minIncrMaxToValues steps n var =
        if var |> isMinIncrMax |> not then
            var
        else
            try
                { var with
                    Values =
                        match
                            var.Values |> ValueRange.getMin,
                            var.Values |> ValueRange.getIncr,
                            var.Values |> ValueRange.getMax
                        with
                        | Some min, Some incr, Some max -> ValueSet.minIncrMaxToValueSet min incr max |> ValSet
                        | _ -> var.Values
                        |> fun vr ->
                            if n |> Option.isNone then
                                vr
                            else
                                let incr = var.Values |> ValueRange.getIncr |> Option.map Increment.toValueUnit
                                vr |> ValueRange.prune steps incr n.Value
                }
            with e ->
                raise e


    /// <summary>
    /// Set the unit of a Variable
    /// </summary>
    let convertToUnit unit var =
        { var with Values = var.Values |> ValueRange.convertToUnit unit }


    /// The number of values of a variable: of its value set, or of its min, increment and max when
    /// the increment has one value; None for any other range.
    let valueCount (var: Variable) =
        match var.Values with
        | ValSet vs -> vs |> ValueSet.count |> Some
        | MinIncrMax(min, incr, max) when incr |> Increment.count = 1 ->
            ValueRange.minIncrMaxCount min incr max |> BigRational.ToInt32 |> Some
        | _ -> None


    /// The variable set to its nth value, counted from 0: the nth of its value set, or min plus nth
    /// times the increment, capped at the maximum. A value set without an nth value is kept as it is.
    let setNthValue nth (var: Variable) =
        let min, incr, max, vs = var.Values |> ValueRange.getMinIncrMaxOrValueSet

        let vr =
            match vs with
            | Some vs ->
                vs
                |> ValueSet.map (fun vu ->
                    vu
                    |> ValueUnit.applyToValue (fun brs ->
                        brs
                        |> Array.tryItem nth
                        |> Option.map Array.singleton
                        |> Option.defaultValue brs
                    )
                )
                |> ValSet

            | None ->
                match min, incr with
                | Some min, Some incr ->
                    let nthVal =
                        nth
                        |> BigRational.fromInt
                        |> ValueUnit.singleWithUnit Units.Count.times
                        |> (*) (incr |> Increment.toValueUnit)
                        |> (+) (min |> Minimum.toValueUnit)

                    match max with
                    | None -> nthVal |> ValueSet.create |> ValSet
                    | Some max ->
                        let nthMax = nthVal |> Maximum.create true

                        if nthMax |> Maximum.maxGTmax max then max else nthMax
                        |> Maximum.toValueUnit
                        |> ValueSet.create
                        |> ValSet

                | _ -> var.Values

        { var with Values = vr }


    /// The variable set to the value at perc percent of the way through its values: 0 gives the
    /// first value and 100 the last. A variable without a value count is kept as it is.
    let setPercValue perc (var: Variable) =
        match var |> valueCount with
        | Some n when n > 0 -> var |> setNthValue ((n - 1) * perc / 100 |> max 0 |> min (n - 1))
        | _ -> var


    /// Returns the place, counted from 0, of the value of a variable nearest to the target. In a value set, find
    /// returns the place from the target and the values. In a min, increment and max with a value count, round
    /// makes a whole number of the increments from the min to the target; a target below the min gives the first
    /// place and a target above the max the last place. Returns None when the target is not a single value, and
    /// for a variable without a value set and without a value count.
    let nearestNth find round target (var: Variable) =
        let single vu = vu |> ValueUnit.getBaseValue |> Array.tryExactlyOne

        let lowest, incr, _, vs = var.Values |> ValueRange.getMinIncrMaxOrValueSet

        match target |> single, vs, var |> valueCount with
        | Some t, Some vs, _ -> vs |> ValueSet.toValueUnit |> ValueUnit.getBaseValue |> find t |> Some
        | Some t, None, Some count ->
            match
                lowest |> Option.bind (Minimum.toValueUnit >> single),
                incr |> Option.bind (Increment.toValueUnit >> single)
            with
            | Some lowest, Some step ->
                (t - lowest) / step
                |> round
                |> max 0N
                |> min (BigRational.FromInt(count - 1))
                |> BigRational.ToInt32
                |> Some
            | _ -> None
        | _ -> None


    /// Returns the place of the highest value of a variable at or below the target, or the first place when the
    /// target is below every value. Returns None when nearestNth finds no place.
    let nearestNthAtMost target var =
        let find t values =
            values |> Array.tryFindIndexBack (fun v -> v <= t) |> Option.defaultValue 0

        var |> nearestNth find (BigRational.toMaxMultipleOf 1N) target


    /// Returns the place of the lowest value of a variable at or above the target, or the last place when the
    /// target is above every value. Returns None when nearestNth finds no place.
    let nearestNthAtLeast target var =
        let find t values =
            values
            |> Array.tryFindIndex (fun v -> v >= t)
            |> Option.defaultValue (Array.length values - 1)

        var |> nearestNth find (BigRational.toMinMultipleOf 1N) target


    /// The variable set to its highest value at or below the target, but not below its lowest value at or above
    /// the floor. The variable is kept as it is when nearestNth finds no place for the target or for the floor.
    let setNearestValueAtMost floor target var =
        match var |> nearestNthAtMost target, var |> nearestNthAtLeast floor with
        | Some n, Some lowest -> var |> setNthValue (max n lowest)
        | _ -> var


    /// The variable set to its lowest value at or above the target, or to its last value when the target is
    /// above every value. The variable is kept as it is when nearestNth finds no place.
    let setNearestValueAtLeast target var =
        match var |> nearestNthAtLeast target with
        | Some n -> var |> setNthValue n
        | None -> var


    /// <summary>Set the minimum value of a Variable.</summary>
    /// <param name="var">The Variable to set the minimum value for.</param>
    /// <returns>The Variable with the new minimum value.</returns>
    let setMinValue var = { var with Values = var.Values |> ValueRange.setMinValue }


    /// <summary>Set the maximum value of a Variable.</summary>
    /// <param name="var">The Variable to set the maximum value for.</param>
    /// <returns>The Variable with the new maximum value.</returns>
    let setMaxValue var = { var with Values = var.Values |> ValueRange.setMaxValue }


    /// <summary>Set the median value of a Variable.</summary>
    /// <param name="var">The Variable to set the median value for.</param>
    /// <returns>The Variable with the new median value.</returns>
    let setMedianValue var = { var with Values = var.Values |> ValueRange.setMedianValue }


    /// Get the unit of a Variable
    let getUnit var = var |> getValueRange |> ValueRange.getUnit


    /// <summary>Set the unit of a Variable.</summary>
    /// <param name="unt">The unit to set.</param>
    /// <param name="var">The Variable to set the unit for.</param>
    /// <returns>The Variable with the new unit.</returns>
    let setUnit unt var =
        { var with Values = var |> getValueRange |> ValueRange.setUnit unt }


    /// Clear all restrictions on the values of a Variable
    /// by setting the ValueRange to Unrestricted
    let clear var = { var with Values = Unrestricted }


    /// Holds the operators to calculate with two variables and to restrict a variable, the constants 1, 2 and 3, and
    /// the text of an operator.
    module Operators =

        let inline (^*) vr1 vr2 = calc (^*) (vr1, vr2)

        let inline (^/) vr1 vr2 = calc (^/) (vr1, vr2)

        let inline (^+) vr1 vr2 = calc (^+) (vr1, vr2)

        let inline (^-) vr1 vr2 = calc (^-) (vr1, vr2)


        let inline (@*) vr1 vr2 = calc (@*) (vr1, vr2)

        let inline (@/) vr1 vr2 = calc (@/) (vr1, vr2)

        let inline (@+) vr1 vr2 = calc (@+) (vr1, vr2)

        let inline (@-) vr1 vr2 = calc (@-) (vr1, vr2)

        let inline (@<-) vr1 vr2 = vr1 |> setValueRange (vr2 |> getValueRange)


        /// Constant 1
        let one =
            ValueUnit.Operators.one
            |> ValueRange.createValSet
            |> createSucc (Name.createExc "one")


        /// Constant 2
        let two =
            ValueUnit.Operators.two
            |> ValueRange.createValSet
            |> createSucc (Name.createExc "two")


        /// Constant 3
        let three =
            ValueUnit.Operators.three
            |> ValueRange.createValSet
            |> createSucc (Name.createExc "three")

        /// Check whether the operator is subtraction
        let opIsSubtr op = (three |> op <| two) |> eqValues (three ^- two) // = 1

        /// Check whether the operator is addition
        let opIsAdd op = (three |> op <| two) |> eqValues (three ^+ two) // = 5

        /// Check whether the operator is multiplication
        let opIsMult op = (three |> op <| two) |> eqValues (three ^* two) // = 6

        /// Check whether the operator is division
        let opIsDiv op = (three |> op <| two) |> eqValues (three ^/ two) // = 3/2


        let toString op =
            match op with
            | _ when op |> opIsMult -> "x"
            | _ when op |> opIsDiv -> "/"
            | _ when op |> opIsAdd -> "+"
            | _ when op |> opIsSubtr -> "-"
            | _ -> ""


    /// Holds the Dto of a variable and converts a variable to and from the Dto. Raises a solver exception for an
    /// invalid name or an invalid value range.
    module Dto =

        module ValueSet = ValueRange.ValueSet
        module Increment = ValueRange.Increment

        /// The Dto representation of a Variable
        type Dto() =
            member val Name = "" with get, set
            member val IsNonZeroPositive = false with get, set
            member val MinOpt: ValueUnit.Dto.Dto option = None with get, set
            member val MinIncl = false with get, set
            member val IncrOpt: ValueUnit.Dto.Dto option = None with get, set
            member val MaxOpt: ValueUnit.Dto.Dto option = None with get, set
            member val MaxIncl = false with get, set
            member val ValsOpt: ValueUnit.Dto.Dto option = None with get, set


        let isUnr (dto: Dto) =
            dto.MinOpt.IsNone
            && dto.MaxOpt.IsNone
            && dto.IncrOpt.IsNone
            && dto.ValsOpt.IsNone
            && not dto.IsNonZeroPositive


        let dto () = Dto()

        let withName n =
            let dto = dto ()
            dto.Name <- n
            dto


        /// Create a Variable from a Dto and
        /// raise a DtoException if this fails.
        let fromDto (dto: Dto) =
            let succ = id

            let n = dto.Name |> Name.create succ (fun m -> m |> raiseExc [])

            let vsOpt =
                dto.ValsOpt
                |> Option.bind (fun v -> v |> ValueUnit.Dto.fromDto |> Option.map ValueSet.create)

            let minOpt =
                dto.MinOpt
                |> Option.bind (fun v -> v |> ValueUnit.Dto.fromDto |> Option.map (Minimum.create dto.MinIncl))

            let maxOpt =
                dto.MaxOpt
                |> Option.bind (fun v -> v |> ValueUnit.Dto.fromDto |> Option.map (Maximum.create dto.MaxIncl))

            let incrOpt =
                dto.IncrOpt
                |> Option.bind (fun v -> v |> ValueUnit.Dto.fromDto |> Option.map Increment.create)

            let vr =
                if dto.IsNonZeroPositive then
                    NonZeroPositive
                else
                    ValueRange.create minOpt incrOpt maxOpt vsOpt

            create succ n vr


        /// Return a string representation of a Dto
        let toString exact = fromDto >> toString exact


        /// Create a Dto from a Variable.
        let toDto (v: Variable) =
            let vuToDto = ValueUnit.Dto.toDtoDutchShort

            let dto = dto ()
            dto.Name <- v.Name |> Name.toString

            match v.Values with
            | Unrestricted -> dto
            | NonZeroPositive ->
                dto.IsNonZeroPositive <- true
                dto
            | _ ->
                let incr = v.Values |> ValueRange.getIncr |> Option.map (Increment.toValueUnit >> vuToDto)

                let minIncl =
                    match v.Values |> ValueRange.getMin with
                    | Some m -> m |> Minimum.isExcl |> not
                    | None -> false

                let maxIncl =
                    match v.Values |> ValueRange.getMax with
                    | Some m -> m |> Maximum.isExcl |> not
                    | None -> false

                let min = v.Values |> ValueRange.getMin |> Option.map (Minimum.toValueUnit >> vuToDto)

                let max = v.Values |> ValueRange.getMax |> Option.map (Maximum.toValueUnit >> vuToDto)

                let vals = v.Values |> ValueRange.getValSet |> Option.map (ValueSet.toValueUnit >> vuToDto)

                dto.IncrOpt <- incr
                dto.MinOpt <- min
                dto.MinIncl <- minIncl
                dto.MaxOpt <- max
                dto.MaxIncl <- maxIncl
                dto.ValsOpt <- vals

                dto


        /// Holds a check that a variable converted to a Dto and back equals the original variable.
        module Tests =

            /// there and back again dto test
            let dtoTest () =
                let min = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Minimum.create true
                let incr = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Increment.create
                let max = 8N |> ValueUnit.singleWithUnit Units.Count.times |> Maximum.create false
                let vr = ValueRange.create (Some min) (Some incr) (Some max) None
                let v = createSucc (Name.createExc "test") vr
                let dto = v |> toDto
                let v2 = dto |> fromDto
                v2 = v
