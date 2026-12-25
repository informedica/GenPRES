namespace Informedica.Utils.Lib


/// Loads a workbook from an xlsx file or a Google spreadsheet, caches it by source and reads its sheets.
[<RequireQualifiedAccess>]
module Workbook =

    open System
    open System.Collections.Concurrent
    open System.Collections.Generic
    open System.Threading.Tasks
    open Informedica.Utils.Lib.BCL


    /// Where a workbook is loaded from.
    [<RequireQualifiedAccess>]
    type Source =
        /// The path of an xlsx file, an export of the spreadsheet.
        | Path of string
        /// The id of a Google spreadsheet, downloaded as an xlsx workbook.
        | UrlId of string


    /// Returns the path or the spreadsheet id of a workbook source as text, for a message.
    let sourceText source =
        match source with
        | Source.Path path -> $"file '%s{path}'"
        | Source.UrlId id -> $"URL ID '%s{id}'"


    /// Downloads a Google spreadsheet as an xlsx workbook.
    [<RequireQualifiedAccess>]
    module GoogleSheets =

        open System.Net.Http


        let private client = new HttpClient()


        /// The hint for a spreadsheet that cannot be downloaded because it is not shared.
        let sharingHint = "The spreadsheet is shared publicly (Anyone with the link can view)"


        /// Creates the url that downloads the whole spreadsheet with the given id as an xlsx workbook.
        let createWorkbookUrl id =
            $"https://docs.google.com/spreadsheets/d/%s{id}/export?format=xlsx"


        /// Downloads the bytes at the url. Returns an error when the response is not successful, for example
        /// 404 or 403, or when the network fails.
        let downloadResult url =
            async {
                try
                    use! resp = client.GetAsync(Uri(url)) |> Async.AwaitTask

                    if not resp.IsSuccessStatusCode then
                        return
                            Error
                                $"HTTP %i{int resp.StatusCode} (%A{resp.StatusCode}) downloading the workbook.\n\
                                  URL: %s{url}\n\
                                  Hint: check that:\n\
                                  - %s{sharingHint}\n\
                                  - The GENPRES_URL_ID environment variable is set correctly\n\
                                  - The URL ID has not expired or been rotated"
                    else
                        let! bytes = resp.Content.ReadAsByteArrayAsync() |> Async.AwaitTask
                        return Ok bytes
                with ex ->
                    return
                        Error
                            $"Network error downloading the workbook from %s{url}.\n\
                              Exception: %s{ex.GetType().Name}: %s{ex.Message}"
            }


        /// Downloads and reads the workbook of the spreadsheet with the given id.
        let downloadWorkbook dataUrlId =
            async {
                let! bytes = dataUrlId |> createWorkbookUrl |> downloadResult

                return
                    bytes
                    // Google answers a request for a private spreadsheet with its sign-in page.
                    |> Result.bind (
                        Xlsx.read
                        >> Result.mapError (fun err -> $"%s{err}\nHint: check that:\n- %s{sharingHint}")
                    )
            }


    /// Reads the workbook in the xlsx file at path. Returns an error when the file cannot be read or is not
    /// an xlsx workbook.
    let readFile path =
        async {
            try
                let! bytes = IO.File.ReadAllBytesAsync path |> Async.AwaitTask
                return bytes |> Xlsx.read |> Result.mapError (fun err -> $"%s{err}\nFile: %s{path}")
            with
            | :? IO.IOException
            | :? UnauthorizedAccessException as e ->
                return Error $"The workbook file %s{path} cannot be read: %s{e.Message}"
        }


    // The workbooks read since the last clear, by source. Callers that ask at the same time share
    // one load.
    let private workbooks =
        ConcurrentDictionary<Source, Lazy<Task<Result<Map<string, Xlsx.Sheet>, string>>>>()


    /// Forgets the workbooks read so far, so the next sheet read loads the workbook again.
    let clearWorkbookCache () = workbooks.Clear()


    /// Returns the workbook of the source, loaded with load on the first call after a clear. A failed load is
    /// not kept, so the next call tries again.
    let getWorkbookWith load source =
        async {
            let entry = workbooks.GetOrAdd(source, fun s -> lazy (load s |> Async.StartAsTask))

            let! result = entry.Value |> Async.AwaitTask

            if Result.isError result then
                workbooks.TryRemove(KeyValuePair(source, entry)) |> ignore

            return result
        }


    /// Removes every double quote from the cells of a sheet, as the CSV download did, because the sheet
    /// readers expect that.
    let sheetRows rows = rows |> Array.map (Array.map (String.replace "\"" ""))


    /// Returns the sheets of the workbook of the source by name, and writes the time of the load to the console
    /// when the call loads the workbook. Returns an error when the workbook cannot be loaded.
    let getWorkbook source =
        // The workbook cache runs the load once, so the time is written once per load.
        let load source =
            match source with
            | Source.Path path -> readFile path |> StopWatch.clockAsync "workbook read"
            | Source.UrlId id -> GoogleSheets.downloadWorkbook id |> StopWatch.clockAsync "workbook download"

        getWorkbookWith load source


    /// Returns a sheet of the workbook of the source. Returns an error when the workbook cannot be loaded or has
    /// no sheet with that name.
    let getSheet source name =
        async {
            let! workbook = getWorkbook source

            return
                workbook
                |> Result.bind (fun sheets ->
                    match sheets |> Map.tryFind name with
                    | Some sheet -> Ok sheet
                    | None ->
                        let names = sheets |> Map.keys |> String.concat ", "
                        Error $"The workbook has no sheet '%s{name}'. The sheets are: %s{names}."
                )
                |> Result.mapError (fun err ->
                    $"Failed to load sheet '%s{name}' from the %s{sourceText source}.\n%s{err}"
                )
        }


    /// Returns the warning for the sheet with the given name when it has hidden rows, or None when no row
    /// is hidden.
    let hiddenRowsWarning name (sheet: Xlsx.Sheet) =
        if sheet.HiddenRows = 0 then
            None
        else
            Some $"Sheet '%s{name}': %i{sheet.HiddenRows} rows are hidden, so those rows are not loaded."


    /// Returns the hidden rows warning of every sheet that has hidden rows.
    let hiddenRowsWarnings sheets =
        sheets
        |> Map.toList
        |> List.choose (fun (name, sheet) -> sheet |> hiddenRowsWarning name)


    /// Returns the rows of a sheet as text, the header row first, waiting for the result. Returns an error
    /// when the workbook cannot be loaded or has no sheet with that name. Writes an error to the console, and
    /// a warning when the sheet has hidden rows.
    let getRowsFromSheetSync source name =
        getSheet source name
        |> Async.RunSynchronously
        |> function
            | Ok sheet ->
                hiddenRowsWarning name sheet
                |> Option.iter (fun msg -> ConsoleWriter.writeWarningMessage msg true false)

                sheet.Rows |> sheetRows |> Ok
            | Error msg ->
                ConsoleWriter.writeErrorMessage msg true false
                msg |> Error
