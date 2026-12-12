namespace Informedica.GenForm.Lib


/// Holds helper modules for parallel work, results, messages, sheet downloads, TSV cells, numbers, units, values with a
/// unit and ranges used across the formulary library.
module Utils =

    open System
    open Informedica.Utils.Lib.BCL

    open Informedica.Utils.Lib

    /// Holds a worker count for parallel work, two to the power of the rounded-down natural logarithm of the number of
    /// processors. The dose rule loader and the product module split their work into chunks of this size.
    module Parallel =


        let maxDepth = int (Math.Log(float Environment.ProcessorCount))


        /// The number of workers for parallel work: 2 to the power maxDepth.
        let totalWorkers = int (2.0 ** (float maxDepth))


    /// Creates an error message from a source text and an exception.
    module Message =


        let createExnMsg source exn =
            (MessageContent.create MessageKind.LoadFailed [ source ] "", Some exn)
            |> ErrorMsg


    /// Creates an error result from an exception, replaces the source of error messages, and folds an array of results
    /// into one result.
    module Result =


        let createError source exn : Result<_, Message list> = [ Message.createExnMsg source exn ] |> Error


        let mapErrorSource s r : Result<_, Message list> =
            r
            |> Result.mapError (fun msgs ->
                msgs
                |> List.map (fun msg ->
                    match msg with
                    | Info _
                    | Warning _ -> msg
                    | ErrorMsg(c, exn) -> ({ c with Subject = s :: c.Subject }, exn) |> ErrorMsg
                )
            )


        let foldResults (results: Result<'T array, Message list> array) : Result<'T array, Message list> =
            results
            |> Array.fold
                (fun acc result ->
                    match acc, result with
                    | Ok accValues, Ok values -> Ok(Array.append accValues values)
                    | Ok _, Error msgs -> Error msgs
                    | Error accMsgs, Ok _ -> Error accMsgs
                    | Error accMsgs, Error msgs -> Error(accMsgs @ msgs)
                )
                (Ok [||])


    /// Reads a sheet of a Google spreadsheet as rows of cells. A failed read gives an empty array.
    module Web =

        /// <summary>Reads a sheet of a Google spreadsheet as rows of cells.</summary>
        /// <param name="urlId">The id of the spreadsheet.</param>
        /// <param name="sheet">The name of the sheet.</param>
        /// <returns>The rows of cells; an empty array when the read fails.</returns>
        let getDataFromSheet urlId sheet =
            Web.GoogleSheets.getRowsFromSheetSync urlId sheet |> Result.defaultValue [||]


    /// Cleans a text for a TSV cell by replacing each tab and line break with a space. A null text gives an empty text.
    module Tsv =

        /// Returns the text of a TSV cell on one line: null gives an empty text, and a tab, a carriage return or a
        /// newline becomes a space.
        let cell (s: string) =
            if isNull s then
                ""
            else
                s
                |> String.replace "\t" " "
                |> String.replace "\r" " "
                |> String.replace "\n" " "


    /// Parses a text of numbers separated by semicolons into BigRationals and pairs the first values of two arrays as
    /// options.
    module BigRational =


        /// <summary>Parses a text of numbers separated by ; into an array of BigRationals.</summary>
        /// <remarks>A part that does not parse as a number is skipped.</remarks>
        /// <example>
        /// <code>
        /// let brs = toBrs "1.0;2.0;3.0"
        /// // returns [|1N; 2N; 3N|]
        /// let brs = toBrs "1.0;2.0;3.0;abc"
        /// // returns [|1N; 2N; 3N|]
        /// </code>
        /// </example>
        let toBrs s =
            s
            |> String.splitAt ';'
            |> Array.choose Double.tryParse
            |> Array.choose BigRational.fromFloat


        /// <summary>Returns the first value of each of two arrays as a pair of options; None for an empty
        /// array.</summary>
        /// <example>
        /// <code>
        /// let brs1 = [|1N|]
        /// let brs2 = [|4N|]
        /// tupleBrOpt brs1 brs2
        /// // returns (Some 1N, Some 4N)
        /// let brs1 = [|1N|]
        /// let brs2 = [||]
        /// tupleBrOpt brs1 brs2
        /// // returns (Some 1N, None)
        /// </code>
        /// </example>
        let tupleBrOpt brs1 brs2 = brs1 |> Array.tryHead, brs2 |> Array.tryHead


    /// Holds the units of patient values and parses a time unit, a frequency unit and an adjust unit from a text.
    module Units =

        open Informedica.GenUnits.Lib

        let week = Units.Time.week

        let day = Units.Time.day

        let weightGram = Units.Weight.gram

        let heightCm = Units.Height.centiMeter

        let bsaM2 = Units.BSA.m2

        let timeUnit s =
            if s |> String.isNullOrWhiteSpace then
                None
            else
                // TODO: "keer" and "x" mean times; find a better fix than this special case.
                if s = "keer" || s = "x" then
                    "times[Count]"
                else
                    $"{s}[Time]"
                |> UnitsParse.fromString

        let freqUnit s =
            if s |> String.isNullOrWhiteSpace then
                None
            else
                $"times[Count]/{s}[Time]" |> UnitsParse.fromString

        let adjustUnit s =
            match s with
            | _ when s |> String.equalsCapInsens "kg" -> Units.Weight.kiloGram |> Some
            | _ when s |> String.equalsCapInsens "m2" -> bsaM2 |> Some
            | _ -> None


        let mL = Units.Volume.milliLiter


    /// Holds the adult age in days, creates an optional single value with a unit, and formats a ValueUnit as Dutch
    /// text.
    module ValueUnit =

        open Informedica.GenUnits.Lib
        open Informedica.GenCore.Lib.Patients


        module Measures = Informedica.GenCore.Lib.ValueUnits.ValueUnit.Measures


        /// The adult age of eighteen years, in days as GenCORE counts them, because the age limits in the sheets
        /// are in days.
        let ageAdult = AgeValue.eighteen |> AgeValue.getAgeInDays |> Measures.fromIntDay


        let withOptSingleAndOptUnit u v =
            match v, u with
            | Some v, Some u -> v |> ValueUnit.singleWithUnit u |> Some
            | _ -> None


        let toString prec vu =
            ValueUnit.toStringDecimalDutchShortWithPrec prec vu |> String.replace ";" ", "


    /// Creates a range from a pair of optional values, tests an optional value against a range, formats a range and
    /// reports inverted ranges and the problems of the ranges of a rule.
    module MinMax =

        open Informedica.GenUnits.Lib
        open Informedica.GenCore.Lib.Ranges

        let fromTuple minIncl maxIncl u (min, max) =
            match u with
            | None -> MinMax.empty
            | Some u ->
                {
                    Min = min |> Option.map (ValueUnit.singleWithUnit u) |> Option.map minIncl
                    Max = max |> Option.map (ValueUnit.singleWithUnit u) |> Option.map maxIncl
                }


        let inRange minMax vu =
            if minMax = MinMax.empty && vu |> Option.isNone then
                true
            else
                vu
                |> Option.map (fun v -> minMax |> MinMax.inRange v)
                |> Option.defaultValue false


        /// Formats a MinMax as text, with the given labels for an inclusive or exclusive minimum and maximum.
        /// A value of 10,000 mg or mg/day or more is shown in g or g/day.
        let toString
            minInclStr
            minExclStr
            maxInclStr
            maxExclStr
            {
                Min = min
                Max = max
            }
            =
            let vuToStr vu =
                let milliGram = Units.Mass.milliGram

                let gram = Units.Mass.gram
                let day = Units.Time.day

                let per = ValueUnit.per
                let convertTo = ValueUnit.convertTo

                let milliGramPerDay = milliGram |> per day
                let gramPerDay = gram |> per day

                vu
                |> (fun vu ->
                    match vu |> ValueUnit.get with
                    | v, u when v >= [| 10_000N |] && u = milliGram -> vu |> convertTo gram
                    | v, u when v >= [| 10_000N |] && u = milliGramPerDay -> vu |> convertTo gramPerDay
                    | _ -> vu
                )
                |> ValueUnit.toStringDecimalDutchShortWithPrec -1

            let vuToVal vu =
                vu
                |> ValueUnit.getValue
                |> function
                    | [| br |] ->
                        br
                        |> BigRational.toDecimal
                        |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision 2
                    | _ -> ""


            MinMax.toString
                vuToStr
                vuToVal
                minInclStr
                minExclStr
                maxInclStr
                maxExclStr
                {
                    Min = min
                    Max = max
                }


        /// Returns a text for each named range whose minimum is above its maximum, with the name and both limits.
        /// A range with only a minimum, only a maximum or neither is never inverted.
        let invertedRanges named =
            named
            |> List.choose (fun (name, mm) ->
                match mm |> MinMax.validate with
                | Error(Errors.MinLargerThanMax(min, max)) ->
                    $"%s{name} %s{min |> Limit.toString true} > %s{max |> Limit.toString false}"
                    |> Some
                | _ -> None
            )


        /// Returns what is wrong with each of the ranges: a negative value, a max of 0, or a min greater than the
        /// max. A range is the name of its columns without Min or Max, the min and the max. A min of 0 and a min
        /// equal to the max are valid.
        let rangeProblems ranges =
            [
                for range, min, max in ranges do
                    for column, value in [ ($"Min%s{range}", min); ($"Max%s{range}", max) ] do
                        match value with
                        | Some v when v < 0N -> $"the negative value %s{v |> BigRational.toString} in %s{column}"
                        | _ -> ()

                    if max = Some 0N then
                        $"the value 0 in Max%s{range}"

                    match min, max with
                    | Some mn, Some mx when mn > mx ->
                        let mn = mn |> BigRational.toString
                        let mx = mx |> BigRational.toString

                        $"Min%s{range} %s{mn} greater than Max%s{range} %s{mx}"
                    | _ -> ()
            ]
