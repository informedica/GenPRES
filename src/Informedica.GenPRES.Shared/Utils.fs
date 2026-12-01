namespace Informedica.GenPRES.Shared

open System


/// Converts an integer to a weight in gram, a height in cm or an age part in years, months, weeks or days.
module Measures =

    open Informedica.GenPRES.Shared.Types

    let toGram (x: int) = x * 1<gram>

    let toCm (x: int) = x * 1<cm>

    let toYear (x: int) = x * 1<year>

    let toMonth (x: int) = x * 1<month>

    let toWeek (x: int) = x * 1<week>

    let toDay (x: int) = x * 1<day>


/// Holds string functions for testing for empty text, replacing, splitting, trimming and removing trailing zeros from a
/// Dutch number.
module String =


    /// True when the string is null, empty or only white space.
    let isNullOrWhiteSpace (s: String) = String.IsNullOrWhiteSpace(s)


    /// True when the string has a character other than white space. False for a null string.
    let notEmpty = isNullOrWhiteSpace >> not


    /// True when the string is null or has no characters. A string of only white space is not empty.
    let isNullOrEmpty (s: String) = String.IsNullOrEmpty(s)


    let replace (s1: string) s2 (s: string) = s.Replace(s1, s2)


    let split (del: string) (s: string) = s.Split(del)


    /// Applies f to the string s.
    let apply f (s: string) = f s

    /// Returns the string unchanged. Callers use it to fix the type of a value to string for inference.
    let get = apply id

    /// True when the string s2 contains the string s1.
    let contains = fun (s1: string) (s2: string) -> (s2 |> get).Contains(s1)


    let trim (s: string) = s.Trim()


    /// Get the length of s
    let length s = (s |> get).Length


    /// Removes from the end of the string every character that is in chars.
    let removeTrailing chars (s: String) =
        s
        |> Seq.rev
        |> Seq.map string
        |> Seq.skipWhile (fun c -> chars |> Seq.exists ((=) c))
        |> Seq.rev
        |> String.concat ""


    /// Removes the trailing zeros after the decimal comma of a Dutch number.
    /// Removes the comma too when no decimals remain.
    let removeTrailingZerosFromDutchNumber (s: string) =
        s.Split([| "," |], StringSplitOptions.None)
        |> function
            | [| n; d |] ->
                let d = d |> removeTrailing [ "0" ]
                if d |> isNullOrEmpty then n else n + "," + d
            | _ -> s


/// Calculates the number of decimals needed to show a float with a given number of significant digits, and rounds the
/// float to those decimals.
module Math =


    /// Returns the number of decimals that shows f with at least n significant digits.
    /// For example, 0.0666 |> getPrecision 2 = 3 and 6.6666 |> getPrecision 2 = 1.
    /// A negative n counts as 0. Returns n when f is zero, infinite or not a number.
    let getPrecision n f =
        let n = max n 0

        if f = 0. || n = 0 || Double.IsInfinity f || Double.IsNaN f then
            n
        else
            // The base-10 logarithm, rounded down, is the place of the first significant digit:
            // 0 for 6.6, 1 for 66 and -2 for 0.066.
            let first = f |> abs |> log10 |> floor |> int
            // The logarithm of a float just below a power of ten rounds up to that power.
            // The power of ten is read from text, because that gives the exact float.
            let first = if float $"1e%i{first}" > abs f then first - 1 else first

            max 0 (n - 1 - first)

    /// Rounds f to the number of decimals that shows at least n significant digits.
    /// For example, 0.0666 |> fixPrecision 2 = 0.067 and 6.6666 |> fixPrecision 2 = 6.7.
    /// Returns f unchanged when n is negative. The number of decimals is at most 15, because
    /// Math.Round takes at most 15 decimals for a float.
    let fixPrecision n (f: float) =
        if n < 0 then
            f
        else
            // Adding zero turns a negative zero into zero, so that it does not print as "-0".
            Math.Round(f, f |> getPrecision n |> min 15) + 0.


/// Rounds a decimal to a number of significant digits and formats a decimal as a Dutch number with a decimal comma.
[<RequireQualifiedAccess>]
module Decimal =

    open System.Globalization


    //----------------------------------------------------------------------------
    // Precision
    //----------------------------------------------------------------------------


    /// Returns the number of decimals that shows d with at least n significant digits.
    /// For example, 0.0666m |> getPrecision 2 = 3 and 6.6666m |> getPrecision 2 = 1.
    /// A negative n counts as 0. Returns n when d is zero.
    let getPrecision n (d: Decimal) =
        let n = if n < 0 then 0 else n

        if d = 0m || n = 0 then
            n
        else
            // The text is made with string and not with the "G" format, because in the browser
            // that format drops the zeros at the end of a whole number: 1000 becomes "1".
            // The text of a decimal has no exponent.
            let parts = (d |> abs |> string).Split('.')
            let leftPart = parts[0]
            let p = n - (if leftPart = "0" then 0 else leftPart.Length)
            let p = if p < 0 then 0 else p

            if leftPart <> "0" then
                p
            else
                let rightPart = parts[1]
                let zeroCount = rightPart |> Seq.takeWhile (fun c -> c = '0') |> Seq.length
                zeroCount + p


    /// Returns the number of decimals that d is rounded to for n significant digits.
    /// The number is at most 28, because Math.Round takes at most 28 decimals for a decimal.
    let roundingDecimals n (d: decimal) = d |> getPrecision n |> min 28


    /// Rounds d to the number of decimals that shows at least n significant digits.
    /// For example, 0.0666m |> fixPrecision 2 = 0.067m and 6.6666m |> fixPrecision 2 = 6.7m.
    /// Returns d unchanged when n is negative.
    let fixPrecision n (d: decimal) =
        if n < 0 then
            d
        else
            // A stop-gap until #1730 updates Fable: in the browser, Fable 5.0 reads a decimal from text
            // with the zeros after the decimal point kept in its digits, and then rounds 0.041666 to 4
            // decimals as 0.04167. Multiplying by one stores the digits without those zeros; in .NET it
            // changes nothing.
            let d = d * 1m
            Math.Round(d, d |> roundingDecimals n)


    //----------------------------------------------------------------------------
    // String functions
    //----------------------------------------------------------------------------


    /// Formats d as a Dutch number: a narrow no-break space between the thousands and a decimal comma.
    /// The text p gives the number of decimals; an empty p gives the default of the F format, two in .NET.
    let toStringNumberNL p (d: decimal) =
        let invariantStr = d.ToString("F" + p, CultureInfo.InvariantCulture)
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


    /// Formats d as a Dutch number with at least n significant digits and without trailing zeros.
    /// A negative n prints the number in full, without rounding.
    /// Example: 0.0666m with n = 2 gives "0,067".
    let toStringNumberNLWithoutTrailingZerosFixPrecision n d =
        // a decimal has at most 28 decimals
        let decimals = if n < 0 then 28 else d |> roundingDecimals n

        d
        |> fixPrecision n
        |> toStringNumberNL $"%i{decimals}"
        |> String.removeTrailingZerosFromDutchNumber


    /// Formats d as a Dutch number with at least 3 significant digits and without trailing zeros.
    let toStringNumberNLWithoutTrailingZeros d = d |> toStringNumberNLWithoutTrailingZerosFixPrecision 3


/// Parses comma-separated text in which every field is in double quotes into an array of rows, each row an array of
/// trimmed field values. Empty lines are skipped.
module Csv =


    let parseCSV (s: string) =
        s.Split("\n")
        |> Array.filter String.notEmpty
        |> Array.map (String.replace "\",\"" "|")
        |> Array.map (String.replace "\"" "")
        |> Array.map (fun s -> s.Split("|") |> Array.map _.Trim())
