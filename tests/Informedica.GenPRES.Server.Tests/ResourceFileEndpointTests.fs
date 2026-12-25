/// The endpoint that receives an uploaded resource file, the check of its content, and the uploads in the running
/// server.
module Informedica.GenPRES.Server.Tests.ResourceFileEndpointTests

open System
open System.IO
open System.IO.Compression
open System.Net
open System.Net.Http
open System.Net.Http.Headers
open System.Text
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Expecto
open Expecto.Flip
open Giraffe
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Hosting
open Microsoft.AspNetCore.Hosting.Server
open Microsoft.AspNetCore.Hosting.Server.Features
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting
open Microsoft.Extensions.Logging
open Informedica.Utils.Lib
open Informedica.ZIndex.Lib
open Server
open ServerApi
open ResourceUpload
open Informedica.GenPRES.Server.Tests.ResourceUploadTests
open Informedica.GenPRES.Server.Tests.TestProviders

type ResourceFileEvent = Logging.ServerLogging.ResourceFileEvent

module Resources = Informedica.GenForm.Lib.Resources
module NoLogging = Informedica.Logging.Lib.Logging


/// A body that raises an exception when it is copied.
type UnreadableStream() =
    inherit MemoryStream()
    override _.CopyToAsync(_: Stream, _: int, _: CancellationToken) = invalidOp "the body is read"


/// Sends the body to the endpoint, which accepts the token "token" only. Returns the status, the text of the answer
/// and the logged events.
let post dir check key token body =
    task {
        let events = ResizeArray()
        let log _ kind event = events.Add((kind, event))
        let ctx = DefaultHttpContext()
        ctx.Request.Headers.Authorization <- $"Bearer %s{token}"
        ctx.Request.Body <- body
        use answer = new MemoryStream()
        ctx.Response.Body <- answer

        let! _ =
            Http.receiveResourceFile dir true ((=) "token") (fun _ -> 1000L) check log key (Some >> Task.FromResult) ctx

        return ctx.Response.StatusCode, answer.ToArray() |> Encoding.UTF8.GetString, events |> Seq.toList
    }


/// The body of a request with this text.
let bodyOf (text: string) = new MemoryStream(Encoding.UTF8.GetBytes text)


/// Runs the test with the url of a Kestrel server on a free port, on which the endpoint accepts every token and files
/// of at most maxBytes.
let withKestrel dir maxBytes run =
    task {
        let builder = WebApplication.CreateBuilder()
        builder.Logging.ClearProviders() |> ignore

        builder.WebHost
            .UseUrls("http://127.0.0.1:0")
            // Without this Kestrel refuses a body that arrives slowly, as it can on a busy machine.
            .ConfigureKestrel(fun options -> options.Limits.MinRequestBodyDataRate <- null)
        |> ignore

        builder.Services.AddGiraffe() |> ignore
        use app = builder.Build()

        let receive =
            Http.receiveResourceFile dir true (fun _ -> true) (fun _ -> maxBytes) accept (fun _ _ _ -> ())

        app.UseGiraffe(routef "/%s" receive)
        do! app.StartAsync()

        try
            do! app.Urls |> Seq.head |> run
        finally
            app.StopAsync().Wait()
    }


/// Uploads this number of bytes as the help settings and returns the status.
let postBytes url size =
    task {
        use client = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)
        use content = new ByteArrayContent(Array.zeroCreate size)
        use! answer = client.PostAsync($"%s{url}/help", content)
        return answer.StatusCode
    }


/// Writes the text to a file with this name in dir and returns the path.
let write dir name (text: string) =
    Directory.CreateDirectory dir |> ignore
    let path = Path.Combine(dir, name)
    File.WriteAllText(path, text)
    path


let endpointTests =
    testList
        "receiveResourceFile"
        [
            testInDir
                "a stored file gives a 204 and is logged with its size and hash"
                (fun dir ->
                    task {
                        let! status, text, events = "abc" |> bodyOf |> post dir accept "help" "token"
                        status |> Expect.equal "the status" 204
                        text |> Expect.equal "no text" ""

                        // the published SHA-256 hash of the text abc
                        let hash = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"

                        events
                        |> Expect.equal "the event" [ (FileKind.Help, ResourceFileEvent.Stored(3L, hash)) ]

                        Path.Combine(dir, "help.json")
                        |> File.ReadAllText
                        |> Expect.equal "the content" "abc"
                    }
                )

            testInDir
                "a file with warnings gives a 200 with one warning per line"
                (fun dir ->
                    task {
                        let check _ _ = Ok [ "one"; "two" ]
                        let! status, text, _ = "abc" |> bodyOf |> post dir check "rules" "token"
                        status |> Expect.equal "the status" 200
                        text |> Expect.equal "the warnings" "one\ntwo"
                    }
                )

            testInDir
                "an invalid token gives a 401 for a known and an unknown key, and the body is not read"
                (fun dir ->
                    task {
                        for key in [ "help"; "other" ] do
                            use body = new UnreadableStream()
                            let! status, _, events = body |> post dir accept key "wrong"
                            status |> Expect.equal "the status" 401
                            events |> Expect.isEmpty "nothing is logged"

                        Directory.Exists dir |> Expect.isFalse "nothing is written"
                    }
                )

            testInDir
                "an unknown key gives a 404"
                (fun dir ->
                    task {
                        let! status, _, _ = "abc" |> bodyOf |> post dir accept "other" "token"
                        status |> Expect.equal "the status" 404
                    }
                )

            testInDir
                "a refused file gives a 422 with the reason, which is logged"
                (fun dir ->
                    task {
                        let check _ _ = Error "wrong"
                        let! status, text, events = "abc" |> bodyOf |> post dir check "help" "token"
                        status |> Expect.equal "the status" 422
                        text |> Expect.equal "the reason" "wrong"

                        events
                        |> Expect.equal "the event" [ (FileKind.Help, ResourceFileEvent.Refused "wrong") ]

                        Directory.GetFiles dir |> Expect.isEmpty "nothing is stored"
                    }
                )

            testInDir
                "a file that cannot be written gives a 500 and is logged as refused"
                (fun dir ->
                    task {
                        // A file with the name of the pending directory, so the directory cannot be created.
                        write dir "pending" "" |> ignore

                        let! status, text, events = "abc" |> bodyOf |> post dir accept "product" "token"
                        status |> Expect.equal "the status" 500

                        events
                        |> Expect.equal "the event" [ (FileKind.Products, ResourceFileEvent.Refused text) ]

                        Directory.GetFiles dir
                        |> Array.map Path.GetFileName
                        |> Expect.equal "no temporary file is left" [| "pending" |]
                    }
                )

            testInDir
                "a body over the default limit of Kestrel is stored"
                (fun dir ->
                    withKestrel
                        dir
                        40_000_000L
                        (fun url ->
                            task {
                                let! status = 30_000_001 |> postBytes url
                                status |> Expect.equal "stored" HttpStatusCode.NoContent

                                FileInfo(Path.Combine(dir, "help.json")).Length
                                |> Expect.equal "the size" 30_000_001L
                            }
                        )
                )

            testInDir
                "a body over the size limit gives a 413"
                (fun dir ->
                    withKestrel
                        dir
                        1000L
                        (fun url ->
                            task {
                                let! status = 1001 |> postBytes url
                                status |> Expect.equal "too large" HttpStatusCode.RequestEntityTooLarge
                                Directory.GetFiles dir |> Expect.isEmpty "nothing is stored"
                            }
                        )
                )
        ]


/// The rules workbook of the browser tests.
let rulesWorkbook =
    Path.Combine(__SOURCE_DIRECTORY__, "..", "Informedica.GenPRES.Browser.Tests", "Share", "rules.xlsx")


/// Writes a copy of the rules workbook to path, with the function change applied to the XML of the DoseRules sheet, the
/// first sheet.
let writeWithDoseRules change path =
    File.Copy(rulesWorkbook, path)
    use zip = ZipFile.Open(path, ZipArchiveMode.Update)
    let sheet = "xl/worksheets/sheet1.xml"
    let entry = zip.GetEntry sheet

    let xml =
        use reader = new StreamReader(entry.Open())
        reader.ReadToEnd()

    entry.Delete()
    use writer = new StreamWriter(zip.CreateEntry(sheet).Open())
    writer.Write(change xml: string)


/// Removes every row but the header row from the XML of a sheet.
let withoutRows (xml: string) =
    let endOfHeader = xml.IndexOf "</row>" + "</row>".Length
    xml.Substring(0, endOfHeader) + xml.Substring(xml.IndexOf "</sheetData>")


/// Hides the second row, the first row below the header row, in the XML of a sheet.
let withHiddenRow (xml: string) = xml.Replace("<row r=\"2\">", "<row r=\"2\" hidden=\"1\">")


/// The text of a localization file with the given rows below the header row.
let localization rows =
    Array.append [| Host.localizationColumns |> String.concat "\t" |] rows
    |> String.concat "\n"


let checkUploadTests =
    // Each case has a description, the kind and the content of the file.
    let accepted =
        [
            "a localization with an empty translation",
            FileKind.Localization,
            localization [| "Hello\tHello\tHallo\t\t\t\t" |]
            "help settings", FileKind.Help, """{ "UMCU": { "pharmacy": "Apotheek" } }"""
        ]

    let refused =
        [
            "a localization with two languages in another order",
            FileKind.Localization,
            "Term\tDutch\tEnglish\tFrench\tGerman\tSpanish\tItalian\nHello\tHallo\tHello\t\t\t\t"
            "a localization without terms", FileKind.Localization, localization [||]
            "an empty localization", FileKind.Localization, ""
            "help settings that are not JSON", FileKind.Help, "text"
            "rules that are not a workbook", FileKind.Rules, "text"
        ]

    let demoCache kind =
        Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "data", "cache", kind |> FileKind.fileName true)

    let caches = FileKind.all |> List.filter FileKind.isCache

    testList
        "checkUpload"
        [
            for name, kind, content in accepted do
                testInDir
                    $"%s{name} is accepted"
                    (fun dir ->
                        task {
                            write dir "upload" content
                            |> Host.checkUpload kind
                            |> Expect.equal "no warnings" (Ok [])
                        }
                    )

            for name, kind, content in refused do
                testInDir
                    $"%s{name} is refused"
                    (fun dir ->
                        task {
                            write dir "upload" content
                            |> Host.checkUpload kind
                            |> Expect.isError "the reason"
                        }
                    )

            testInDir
                "a localization with a term without a cell for Italian is refused with a reason that names the term"
                (fun dir ->
                    task {
                        localization
                            [|
                                "Yes\tYes\tJa\tOui\tJa\tSí\tSì"
                                "Hello\tHello\tHallo\tBonjour\tHallo\tHola"
                            |]
                        |> write dir "upload"
                        |> Host.checkUpload FileKind.Localization
                        |> Expect.equal
                            "the reason"
                            (Error
                                "The term 'Hello' has 6 columns, but the localization needs 7: Term, English, Dutch, French, German, Spanish, Italian.")
                    }
                )

            test "the localization of the repository is accepted" {
                Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "data", "localization", "localization.tsv")
                |> Host.checkUpload FileKind.Localization
                |> Expect.equal "no warnings" (Ok [])
            }

            for file in caches do
                test $"%s{file |> FileKind.fileName true} is accepted for its own kind only" {
                    caches
                    |> List.filter (fun kind -> file |> demoCache |> Host.checkUpload kind |> Result.isOk)
                    |> Expect.equal "its own kind" [ file ]
                }

            test "a rules workbook without hidden rows is accepted without warnings" {
                rulesWorkbook
                |> Host.checkUpload FileKind.Rules
                |> Expect.equal "no warnings" (Ok [])
            }

            testInDir
                "a rules workbook with a hidden row is accepted with a warning that names the sheet"
                (fun dir ->
                    task {
                        Directory.CreateDirectory dir |> ignore
                        let path = Path.Combine(dir, "rules.xlsx")
                        path |> writeWithDoseRules withHiddenRow

                        path
                        |> Host.checkUpload FileKind.Rules
                        |> Expect.equal
                            "the warning"
                            (Ok [ "Sheet 'DoseRules': 1 rows are hidden, so those rows are not loaded." ])
                    }
                )

            testInDir
                "the reason for rules that are not a workbook does not show the path"
                (fun dir ->
                    task {
                        let path = write dir "upload" "text"

                        match path |> Host.checkUpload FileKind.Rules with
                        | Ok _ -> failtest "the file must be refused"
                        | Error reason ->
                            reason |> Expect.stringContains "the replacement" "from the uploaded file"
                            reason.Contains path |> Expect.isFalse "no path"
                    }
                )

            testInDir
                "a rules workbook without dose rules is refused"
                (fun dir ->
                    task {
                        Directory.CreateDirectory dir |> ignore
                        let path = Path.Combine(dir, "rules.xlsx")
                        path |> writeWithDoseRules withoutRows

                        Workbook.Source.Path path
                        |> Resources.loadSourceOnly NoLogging.noOp
                        |> Expect.isOk "the workbook itself loads"

                        path
                        |> Host.checkUpload FileKind.Rules
                        |> Expect.equal "the reason" (Error "The rules workbook has no dose rules.")
                    }
                )
        ]


let currentFileTests =
    testList
        "the uploaded localization and help settings"
        [
            testInDir
                "an uploaded localization goes before the localization of the start"
                (fun dir ->
                    task {
                        let atStart = Some [| [| "Term" |] |]

                        atStart
                        |> Host.currentLocalization dir
                        |> Expect.equal "without an upload" atStart

                        write dir "localization.tsv" "Term\tEnglish" |> ignore

                        atStart
                        |> Host.currentLocalization dir
                        |> Expect.equal "with an upload" (Some [| [| "Term"; "English" |] |])
                    }
                )

            testInDir
                "uploaded help settings go before the help settings of the start, unless they cannot be read"
                (fun dir ->
                    task {
                        let help = Config.parseHelp """{ "AMC": {} }""" |> Result.defaultWith failtest
                        let settings = { Config.fromEnv (fun _ -> None) with Help = help }

                        let locations () =
                            (settings |> Host.withCurrentHelp dir).Help |> Map.keys |> Seq.toList

                        locations () |> Expect.equal "without an upload" [ "AMC" ]

                        write dir "help.json" """{ "UMCU": {} }""" |> ignore
                        locations () |> Expect.equal "with an upload" [ "UMCU" ]

                        write dir "help.json" "text" |> ignore
                        locations () |> Expect.equal "an upload that cannot be read" [ "AMC" ]
                    }
                )

            testInDir
                "uploads that cannot be applied at the start give an error"
                (fun dir ->
                    task {
                        dir |> Host.applyPendingUploads |> Expect.isOk "without uploads"

                        write (pendingDirIn dir) "group.demo" "[]" |> ignore
                        // A directory with the name of the cache file, so the file cannot be moved.
                        Directory.CreateDirectory(Path.Combine(dir, "group.demo")) |> ignore
                        dir |> Host.applyPendingUploads |> Expect.isError "the reason"
                    }
                )
        ]


/// Runs the test with a client of the server over the uploads in dir and an admin token. The server runs on a free
/// port, in demo mode and in the time zone of Tokyo.
let withServer dir run =
    task {
        let settings =
            Map [ "SERVER_PORT", "0"; "GENPRES_TIME_ZONE", "Asia/Tokyo" ]
            |> fun variables -> Config.fromEnv (fun name -> variables |> Map.tryFind name)

        // The admin port reads the password from the environment. No other test of this project reads it.
        let password = "resource-file-tests"
        Environment.SetEnvironmentVariable("GENPRES_PASSWORD", password)

        try
            let provider = TotalsOnly([||], [||])
            use host = (Host.build dir settings None (fun () -> None) provider).Build()
            do! host.StartAsync()

            let address =
                host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses
                |> Seq.head

            use client = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)
            client.BaseAddress <- Uri $"http://127.0.0.1:%i{(BindingAddress.Parse address).Port}"

            try
                do! run client (AdminCommand.generateToken true (Some password) DateTimeOffset.UtcNow)
            finally
                host.StopAsync().Wait()
        finally
            Environment.SetEnvironmentVariable("GENPRES_PASSWORD", null)
    }


/// Calls a function of the server with this JSON as its arguments and returns the text of the answer.
let call (client: HttpClient) route (json: string) =
    task {
        use content = new StringContent(json, Encoding.UTF8, "application/json")
        use! answer = client.PostAsync($"/api/%s{route}", content)
        return! answer.Content.ReadAsStringAsync()
    }


// The tests of the server run one after the other, because they set the admin password of the process.
let serverTests =
    testSequencedGroup "admin password"
    <| testList
        "the running server"
        [
            testInDir
                "a listing shows the time of an upload in the zone of GENPRES_TIME_ZONE"
                (fun dir ->
                    withServer
                        dir
                        (fun client token ->
                            task {
                                let path = write dir "help.json" "{}"
                                File.SetLastWriteTimeUtc(path, DateTime(2026, 1, 31, 20, 30, 0, DateTimeKind.Utc))

                                let! files =
                                    [| token |]
                                    |> JsonSerializer.Serialize
                                    |> call client "IResourceFileApi/listResourceFiles"

                                files |> Expect.stringContains "nine hours later" "2026-02-01 05:30"
                            }
                        )
                )

            testInDir
                "an uploaded localization is used without a restart"
                (fun dir ->
                    withServer
                        dir
                        (fun client token ->
                            task {
                                use request =
                                    new HttpRequestMessage(HttpMethod.Post, "/api/resource-file/localization")

                                request.Headers.Authorization <- AuthenticationHeaderValue("Bearer", token)
                                request.Content <-
                                    new StringContent(localization [| "Uploaded\tUploaded\t\t\t\t\t" |])
                                use! answer = client.SendAsync request
                                answer.StatusCode |> Expect.equal "stored" HttpStatusCode.NoContent

                                let! rows = client.GetStringAsync "/api/IServerApi/getLocalization"
                                rows |> Expect.stringContains "the uploaded term" "Uploaded"
                            }
                        )
                )

            testInDir
                "a reload is refused while an uploaded cache file waits for the restart"
                (fun dir ->
                    withServer
                        dir
                        (fun client token ->
                            task {
                                write (pendingDirIn dir) "group.demo" "[]" |> ignore

                                let! answer =
                                    [| {| ReloadResources = token |} |]
                                    |> JsonSerializer.Serialize
                                    |> call client "IServerApi/processAdmin"

                                answer |> Expect.stringContains "the reason" "Restart the server first"
                            }
                        )
                )
        ]


[<Tests>]
let tests =
    testList "resource file endpoint" [ endpointTests; checkUploadTests; currentFileTests; serverTests ]
