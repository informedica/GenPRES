namespace Informedica.Utils.Lib.BCL

open System.Globalization


/// Parses a float from text, checks whether a float is valid, rounds a float to significant digits, converts a float to
/// a fraction and formats a float as a Dutch number.
[<RequireQualifiedAccess>]
module Double =

    open System
    open System.Numerics

    open MathNet.Numerics


    //----------------------------------------------------------------------------
    // Logic
    //----------------------------------------------------------------------------

    /// Check whether a Double is a NaN value
    let isNaN = Double.IsNaN


    /// Check whether a Double is positive or
    /// negative infinity
    let isInfinity n = (n = infinity) || (n = -infinity)


    /// Check whether a Double is valid
    let isValid n =
        (isNaN n || isInfinity n || n >= Double.MaxValue || n <= Double.MinValue) |> not


    /// Check whether a float has any
    /// decimal digits
    let floatHasDecimals (v: float) =
        v <> 0.
        && (if v > 0. then
                v > float (BigInteger v)
            else
                v < float (BigInteger v))


    //----------------------------------------------------------------------------
    // Parsing
    //----------------------------------------------------------------------------

    /// Get the double value of a string
    /// using InvariantCulture
    let parse (s: string) = Double.Parse(s, CultureInfo.InvariantCulture)


    /// Get the finite float a string holds, read with the float number style and the invariant culture:
    /// none for a decimal comma, a thousands separator, a currency sign, parentheses, not a number, an
    /// infinity or an overflow. Spaces around the number are allowed.
    let tryParse (s: string) =
        match Double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture) with
        | true, v when Double.IsFinite v -> Some v
        | _ -> None


    /// Get a float32 from a string
    /// returns a 0 value when the string
    /// cannot be parsed
    let stringToFloat32 s =
        match s |> tryParse with
        | Some v -> float32 v
        | None -> 0.f


    //----------------------------------------------------------------------------
    // Precision
    //----------------------------------------------------------------------------

    /// Calculates the number of decimal digits that
    /// should be shown according to a precision
    /// number n that specifies the number of non
    /// zero digits in the decimals.
    /// * 66.666 |> getPrecision 1 = 0
    /// * 6.6666 |> getPrecision 1 = 0
    /// * 0.6666 |> getPrecision 1 = 1
    /// * 0.0666 |> getPrecision 1 = 2
    /// * 0.0666 |> getPrecision 0 = 0
    /// * 0.0666 |> getPrecision 1 = 2
    /// * 0.0666 |> getPrecision 2 = 3
    /// * 0.0666 |> getPrecision 3 = 4
    /// * 6.6666 |> getPrecision 0 = 0
    /// * 6.6666 |> getPrecision 1 = 0
    /// * 6.6666 |> getPrecision 2 = 1
    /// * 6.6666 |> getPrecision 3 = 2
    /// etc
    /// If n < 0 then n = 0 is used.
    let getPrecision n (f: float) =
        let n = if n < 0 then 0 else n

        if f = 0. || n = 0 then
            n
        else
            let absF = abs f
            let s = absF.ToString("G", CultureInfo.InvariantCulture)

            if s.Contains "E" then
                let eIndex = s.IndexOf("E") + 2
                let h = int s[eIndex..]
                h + n - 1
            else
                let parts = s.Split('.')
                let leftPart = parts[0]
                let p = n - (if leftPart = "0" then 0 else leftPart.Length)
                let p = if p < 0 then 0 else p

                if leftPart <> "0" then
                    p
                else
                    let rightPart = parts[1]
                    let zeroCount = rightPart |> Seq.takeWhile (fun c -> c = '0') |> Seq.length
                    zeroCount + p


    /// Returns the number of decimals that f is rounded to for n significant digits.
    /// The number is at most 15, because Math.Round takes at most 15 decimals for a float.
    let roundingDecimals n (f: float) = f |> getPrecision n |> min 15


    /// Fix the precision of a float f to
    /// match a minimum of non zero digits n
    /// * 66.666 |> fixPrecision 1 = 67
    /// * 6.6666 |> fixPrecision 1 = 7
    /// * 0.6666 |> fixPrecision 1 = 0.7
    /// * 0.0666 |> fixPrecision 1 = 0.07
    /// * 0.0666 |> fixPrecision 1 = 0.07
    /// * 0.0666 |> fixPrecision 2 = 0.067
    /// * 0.0666 |> fixPrecision 3 = 0.0666
    /// * 6.6666 |> fixPrecision 1 = 7
    /// * 6.6666 |> fixPrecision 2 = 6.7
    /// * 6.6666 |> fixPrecision 3 = 6.67
    /// etc
    /// If n < 0 then the value is not changed.
    let fixPrecision n (f: float) =
        if n < 0 then
            f
        else
            // Adding zero turns a negative zero into zero, so that it does not print as "-0".
            Math.Round(f, f |> roundingDecimals n) + 0.


    //----------------------------------------------------------------------------
    // Math functions
    //----------------------------------------------------------------------------


    /// Return a float as a fraction of
    /// two BigIntegers
    let floatToFract v =
        if v = infinity || v = -infinity || v |> isNaN then
            None
        else
            let rec fract (v: float) m =
                match v |> floatHasDecimals with
                | false -> (BigInteger(v), m)
                | true -> fract (v * 10.) (m * 10N)

            fract v 1N |> (fun (n, d) -> (n, d.Numerator)) |> Some


    //----------------------------------------------------------------------------
    // String functions
    //----------------------------------------------------------------------------

    /// Returns a string representation of a float in Dutch format, with a decimal comma and a narrow no-break
    /// space between the thousands.
    let toStringNumberNL p (n: float) =
        let invariantStr = n.ToString("F" + p, CultureInfo.InvariantCulture)
        let parts = invariantStr.Split('.')
        let integerPart = parts[0]
        let decimalPart = if parts.Length > 1 then parts[1] else ""

        // the groups of thousands are joined with a narrow no-break space, the separator of SI and ISO 80000,
        // so a line never breaks within the number
        let formattedInteger =
            integerPart
            |> Seq.rev
            |> Seq.chunkBySize 3
            |> Seq.map (Seq.rev >> Seq.map string >> String.concat "")
            |> Seq.rev
            |> String.concat "\u202F"

        if decimalPart |> String.isNullOrEmpty then
            formattedInteger
        else
            formattedInteger + "," + decimalPart


    /// Formats f as a Dutch number with at least n significant digits and without trailing zeros.
    /// A negative n counts as 15, the most significant digits that a float holds exactly.
    /// Example: 0.0666 with n = 2 gives "0,067".
    let toStringNumberNLWithoutTrailingZerosFixPrecision n f =
        let n = if n < 0 then 15 else n

        f
        |> fixPrecision n
        |> toStringNumberNL $"%i{f |> roundingDecimals n}"
        |> String.removeTrailingZerosFromDutchNumber


    /// Formats f as a Dutch number with at least 3 significant digits and without trailing zeros.
    let toStringNumberNLWithoutTrailingZeros f = f |> toStringNumberNLWithoutTrailingZerosFixPrecision 3
