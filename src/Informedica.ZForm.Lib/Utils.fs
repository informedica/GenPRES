namespace Informedica.ZForm.Lib


/// Turns an age range in days, weeks, months or years and a gestational age range in weeks into Dutch text.
module MinMax =

    open Informedica.Utils.Lib.BCL

    open Informedica.GenUnits.Lib
    open Informedica.GenCore.Lib.Ranges


    let private toString =
        MinMax.toString (ValueUnit.toStringDecimalDutchShortWithPrec 2) (ValueUnit.toStringDecimalDutchShortWithPrec 2)


    /// Print a MinIncrMax value as an age string.
    let ageToString minIncrMax =
        let {
                Min = min
                Max = max
            } =
            minIncrMax

        let oneWk = 1N |> ValueUnit.createSingle Units.Time.week
        let oneMo = 1N |> ValueUnit.createSingle Units.Time.month
        let oneYr = 1N |> ValueUnit.createSingle Units.Time.year

        let convert =
            let c vu =
                match vu with
                | _ when vu <? oneWk -> vu ==> Units.Time.day
                | _ when vu <? oneMo -> vu ==> Units.Time.week
                | _ when vu <? oneYr -> vu ==> Units.Time.month
                | _ -> vu ==> Units.Time.year

            Option.bind (Limit.apply c c >> Some)

        {
            Min = min |> convert
            Max = max |> convert
        }
        |> toString "van " "van " "tot " "tot "


    /// Print a MinIncrMax value as a gestational age string.
    let gestAgeToString minIncrMax =
        let {
                Min = min
                Max = max
            } =
            minIncrMax

        let convert =
            let c vu = vu ==> Units.Time.week
            Option.bind (Limit.apply c c >> Some)

        {
            Min = min |> convert
            Max = max |> convert
        }
        |> toString "van " "van " "tot " "tot "


/// Reads the rows of a sheet of the uploaded rules workbook, else of the workbook on the share named by the
/// GENPRES_SHARE setting, else of the spreadsheet named by the GENPRES_URL_ID setting. Raises an
/// InvalidOperationException when neither setting is present, and returns an empty array when the sheet cannot be read.
module Workbook =


    open Informedica.Utils.Lib
    open Informedica.ZIndex.Lib


    let private _genpresUrlId () =
        Env.loadDotEnv () |> ignore
        Env.getItem "GENPRES_URL_ID"


    /// The configured GENPRES_URL_ID, resolved on first use rather than at module
    /// initialisation, so it sees the process's final working directory and
    /// environment. Memoized, so .env is read at most once.
    let genpresUrlId: unit -> string option = Memoization.memoize _genpresUrlId


    /// <summary>
    /// Get the data from the GenPres sheet.
    /// </summary>
    /// <param name="sheet">The sheet name</param>
    let getDataFromSheet sheet =
        // The url id is read first, because reading it loads .env, which can set GENPRES_SHARE.
        let urlId = genpresUrlId ()

        match
            FilePath.rulesSource (FilePath.share ()) urlId
            |> Option.map FilePath.uploadedRulesOr
        with
        | None ->
            let msg = "Neither GENPRES_SHARE nor GENPRES_URL_ID is set"
            ConsoleWriter.writeErrorMessage msg true false
            invalidOp msg
        | Some source -> sheet |> Workbook.getRowsFromSheetSync source |> Result.defaultValue [||]
