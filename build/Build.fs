open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Net.Sockets
open System.Text.RegularExpressions
open System.Threading
open System.Xml.Linq

open Fake.Core
open Fake.IO

open Helpers


initializeContext ()


let sln = "GenPRES.sln"

let sharedPath = Path.getFullName "src/Informedica.GenPRES.Shared"
let serverPath = Path.getFullName "src/Informedica.GenPRES.Server"
let clientPath = Path.getFullName "src/Informedica.GenPRES.Client"
let dataPath = Path.getFullName "data"

let deployPath = Path.getFullName "deploy"

let envPath = Path.getFullName ".env"
let envExamplePath = Path.getFullName ".env.example"

Target.create
    "Clean"
    (fun _ ->
        Shell.cleanDir deployPath
        Shell.cleanDir (Path.combine clientPath "dist")
        run dotnet [ "fable"; "clean"; "--yes"; "-e"; ".jsx" ] clientPath // Delete *.fs.js files created by Fable
    )


Target.create "RestoreClient" (fun _ -> run npm [ "ci" ] clientPath)


Target.create
    "Bundle"
    (fun _ ->
        [
            "server", dotnet [ "publish"; "-c"; "Release"; "-o"; deployPath ] serverPath
            "client",
            dotnet
                [
                    "fable"
                    //                    "--test:MSBuildCracker"
                    "-o"
                    "output"
                    "-s"
                    "-e"
                    ".jsx"
                    "--run"
                    "npx"
                    "vite"
                    "build"
                    "--emptyOutDir"
                ]
                clientPath
        ]
        |> runParallel

        let deployDataPath = Path.combine deployPath "data"
        printfn $"Copying data to {deployDataPath} ..."

        // Copy only the curated subset needed at runtime: the cache and the help settings.
        [ "cache"; "config" ]
        |> List.iter (fun sub ->
            Shell.copyDir (Path.combine deployDataPath sub) (Path.combine dataPath sub) (fun _ -> true)
        )

        let logPath = Path.combine deployDataPath "logs"
        Shell.cleanDir logPath

        let result = Directory.Exists(deployDataPath)
        printfn $"Copying data ... done: {result}"
    )


let serverProj = Path.combine serverPath "Informedica.GenPRES.Server.fsproj"


// Builds only the server and the libraries it depends on. Skips the test projects
// and the client toolchain entirely, so it is the fastest loop for anyone working on
// just the server or a domain library.
Target.create
    "ServerBuild"
    (fun _ ->
        run dotnet [ "restore"; serverProj ] "."
        run dotnet [ "build"; serverProj; "--no-restore" ] "."
    )


// Builds the client's browser output: Fable compiles F# to .jsx, then Vite bundles
// it into deploy/public (vite.config.js sets the outDir). Depends on RestoreClient
// (npm ci), declared below. `Bundle` keeps its own copy of this because it runs the
// client build in parallel with publishing the server.
Target.create
    "ClientBuild"
    (fun _ ->
        run
            dotnet
            [
                "fable"
                "-o"
                "output"
                "-s"
                "-e"
                ".jsx"
                "--run"
                "npx"
                "vite"
                "build"
                "--emptyOutDir"
            ]
            clientPath
    )


// Builds the benchmark suite, which is deliberately excluded from GenPRES.sln (issue #513).
// Nothing depends on this target; the `benchmark` job in .github/workflows/build.yml runs it so
// the directory cannot rot silently again, and it compiles everything with one command locally.
Target.create
    "BenchmarkBuild"
    (fun _ ->
        [
            "benchmark/benchmark.fsproj"
            "benchmark/RationalXBench/RationalXBench.fsproj"
            "benchmark/RuleBench/RuleBench.fsproj"
            "benchmark/ScenarioBench/ScenarioBench.fsproj"
            "benchmark/ValueUnitBench/ValueUnitBench.fsproj"
        ]
        |> List.iter (fun proj -> run dotnet [ "build"; proj; "-c"; "Release" ] ".")
    )


// Umbrella target: restores and builds every project in the solution (libraries, server, tests, and client).
// Its body is deliberately unchanged by the ServerBuild/ClientBuild split, so the chains that hang off it
// behave exactly as before. In particular it still involves no npm, which is what keeps `Build ==> ServerTests`
// cheap in CI, and it still builds the test projects, which `ServerTests` needs since it runs with --no-restore.
Target.create
    "Build"
    (fun _ ->
        run dotnet [ "restore"; sln ] "."
        run dotnet [ "build"; sln; "--no-restore" ] "."
    )


// Generates the HTML API reference for the libraries with fsdocs (issue #460). fsdocs finds GenPRES.sln,
// documents every project in it that sets <GenerateDocumentationFile>true</...> and is not a test project
// (all 16 src/Informedica.*.Lib today), and renders their /// XML doc comments alongside the literate
// content under docs/reference/. Output goes to ./output/ (gitignored); .github/workflows/docs.yml
// publishes it to GitHub Pages on push to master.
//
// Self-contained rather than chained off Build: fsdocs cracks the projects and reads their compiled .dll + .xml.
// It cracks them as Debug unless told otherwise, finds no Release assemblies, and still exits 0 with an empty
// reference; so this builds Release and passes Configuration=Release to fsdocs, with --strict to fail the run
// instead of publishing an empty reference. Set FSDOCS_ROOT to the site's base URL (docs.yml passes
// https://informedica.github.io/GenPRES/ for the project Pages site); left unset the links are site-root relative,
// which is what a local `--output` preview wants.
let fsdocsReleaseArgs = [ "--properties"; "Configuration=Release" ]


let fsdocsRootArgs () =
    match Environment.GetEnvironmentVariable "FSDOCS_ROOT" with
    | root when String.IsNullOrWhiteSpace root -> []
    | root -> [ "--parameters"; "root"; root ]


// The compiler writes the member id of a function that takes an anonymous record with a raw <>f__AnonymousType
// inside the name attribute which is not well-formed XML; fsdocs then throws on the whole file and documents
// nothing of that library. Fix is to escape the angle brackets inside name attributes only.
let escapeXmlDocMemberNames () =
    let escapeNameAttr (m: Match) = m.Value.Replace("<", "&lt;").Replace(">", "&gt;")

    let nameAttr = Regex("\\bname=\"[^\"]*\"", RegexOptions.Compiled)

    if not (Directory.Exists "src") then
        failwith "Directory 'src' not found; run from the repository root"

    Directory.EnumerateDirectories "src"
    |> Seq.map (fun dir -> Path.combine dir "bin/Release")
    |> Seq.filter Directory.Exists
    // Every target framework folder, so a library moving off net10.0 is not silently skipped.
    |> Seq.collect Directory.EnumerateDirectories
    |> Seq.collect (fun bin -> Directory.EnumerateFiles(bin, "Informedica.*.xml"))
    |> Seq.iter (fun path ->
        let text = File.readAsString path
        let escaped = nameAttr.Replace(text, MatchEvaluator escapeNameAttr)

        if escaped <> text then
            File.writeString false path escaped
    )


Target.create
    "ApiDocs"
    (fun _ ->
        run dotnet [ "tool"; "restore" ] "."
        run dotnet [ "restore"; sln ] "."
        run dotnet [ "build"; sln; "-c"; "Release"; "--no-restore" ] "."
        escapeXmlDocMemberNames ()

        run
            dotnet
            ([
                "fsdocs"
                "build"
                "--input"
                "docs/reference"
                "--output"
                "output"
                "--clean"
                "--strict"
             ]
             @ fsdocsReleaseArgs
             @ fsdocsRootArgs ())
            "."
    )


// Local live-preview server for iterating on the API reference: rebuilds and reloads the  browser on changes
// to docs/reference/ or to the libraries' XML doc comments. Serves on http://localhost:8901 by default.
Target.create
    "ApiDocsWatch"
    (fun _ ->
        run dotnet [ "tool"; "restore" ] "."
        run dotnet [ "build"; sln; "-c"; "Release" ] "."
        escapeXmlDocMemberNames ()
        run dotnet ([ "fsdocs"; "watch"; "--input"; "docs/reference" ] @ fsdocsReleaseArgs) "."
    )


// A fresh clone or worktree has no .env (it is gitignored), and the server refuses to start
// without GENPRES_URL_ID. .env.example ships the public demo sheet ID and GENPRES_PROD=0, so
// seeding .env from it gives a working demo run with no manual step. .env.example leaves
// GENPRES_PASSWORD empty, so the seeded server has admin operations disabled (fail-closed)
// rather than a repository-visible password. An existing .env is never touched, so local or
// production settings stay as they are. Only the dev-server launch needs this: Build,
// ServerTests and Bundle keep running without a .env, as they do in CI.
let ensureEnvFile () =
    if not (File.exists envPath) then
        Shell.copyFile envPath envExamplePath
        Trace.logfn "No .env found; created %s from .env.example (demo settings)." envPath


Target.create
    "Run"
    (fun _ ->
        ensureEnvFile ()

        [
            "server", dotnet [ "run"; "--no-restore" ] serverPath
            "client",
            dotnet
                [
                    "fable"
                    "watch" (*"--test:MSBuildCracker";*)
                    "-o"
                    "output"
                    "-s"
                    "-e"
                    ".jsx"
                    "--run"
                    "npx"
                    "vite"
                ]
                clientPath
        ]
        |> runParallel
    )


Target.create
    "ServerTests"
    (fun _ ->
        let totalPassed = ref 0
        let totalFailed = ref 0
        let totalSkipped = ref 0
        let totalTests = ref 0

        let started = ref false

        // Wall-clock since the target began, stamped on each assembly summary below.
        let sw = Stopwatch.StartNew()

        // Capture all output so we can surface the failing tests on a non-zero
        // exit. The per-assembly progress lines replace the raw `dotnet test`
        // output, so without this the CI log shows no indication of *what* failed.
        let captured = ResizeArray<string>()

        let parseLine (line: string) =
            captured.Add line

            if line.Contains("Passed:") && line.Contains("Failed:") && line.Contains("Total:") then
                let grab (key: string) =
                    let i = line.IndexOf(key)

                    if i >= 0 then
                        let start = i + key.Length

                        line.Substring(start).TrimStart().Split([| ','; ' ' |], StringSplitOptions.RemoveEmptyEntries)
                        |> Array.tryHead
                        |> Option.bind (fun s ->
                            match Int32.TryParse(s) with
                            | true, n -> Some n
                            | _ -> None
                        )
                        |> Option.defaultValue 0
                    else
                        0

                totalFailed.Value <- totalFailed.Value + grab "Failed:"
                totalPassed.Value <- totalPassed.Value + grab "Passed:"
                totalSkipped.Value <- totalSkipped.Value + grab "Skipped:"
                totalTests.Value <- totalTests.Value + grab "Total:"

                if not started.Value then
                    started.Value <- true
                    printfn "Running tests ..."

                // One line per assembly rather than a bare dot, so a slow *assembly* can be
                // told apart from a slow *platform*. `dotnet test` runs the test projects
                // concurrently, so the stamp is when this assembly finished, while VSTest's
                // own `Duration:` inside the line is how long it took.
                printfn "  [%6.1fs] %s" sw.Elapsed.TotalSeconds (line.Trim())

        // Build the process directly rather than via the `dotnet` helper: that
        // helper attaches an `addOnExited` that throws on a non-zero exit code
        // from inside `Proc.run`, which would pre-empt the result handler below
        // (so the captured output would never be printed and the test summary
        // never shown). Here we handle the exit code ourselves.
        CreateProcess.fromRawCommand
            "dotnet"
            [
                "test"
                sln
                // ServerTests depends on Build, which has just run `dotnet build` over the
                // whole solution (test projects included). Without --no-build, `dotnet test`
                // evaluates the project graph and up-to-date-checks every project a second
                // time: measured locally that second pass is 16 of the target's 29 seconds,
                // more than the test run itself. The `totalTests = 0` guard below turns a
                // genuinely unbuilt tree into a loud failure rather than a green no-op.
                "--no-build"
                "--no-restore"
                "--verbosity"
                "quiet"
                "--logger"
                "console;verbosity=minimal"
                "--logger"
                "trx;LogFileName=test-results.trx"
            ]
        |> CreateProcess.withWorkingDirectory "."
        |> CreateProcess.redirectOutputIfNotRedirected
        |> CreateProcess.withOutputEventsNotNull
            parseLine
            (fun line ->
                captured.Add line
                eprintfn "%s" line
            )
        |> Proc.run
        |> fun result ->
            printfn ""
            printfn "====================================================================="

            printfn
                "Test Summary: %d passed, %d failed, %d skipped, %d total"
                totalPassed.Value
                totalFailed.Value
                totalSkipped.Value
                totalTests.Value

            printfn "====================================================================="

            if result.ExitCode <> 0 then
                // The per-assembly progress lines replace the raw `dotnet test` output, so dump
                // the captured output to reveal *what* failed. At minimal verbosity
                // this is just the per-project summaries plus the failure blocks
                // (no passing-test noise), so it stays readable.
                printfn "------------------------- dotnet test output ----------------------------"
                captured |> Seq.iter (printfn "%s")
                printfn "-------------------------------------------------------------------------"

                if totalFailed.Value = 0 then
                    // Results are missing rather than failing: every assembly that did report
                    // reported no failures, so whatever went wrong produced no summary at all.
                    // A discovery failure does this (a static initializer that throws yields no
                    // results — see issue #523), but so does a crashed or cancelled test host,
                    // so name the likely cause without asserting it.
                    invalidOp
                        $"dotnet test exited %i{result.ExitCode}, but no assembly reported a \
                          failing test (%i{totalPassed.Value} passed). Results are missing \
                          rather than failing. Most often an assembly threw during discovery, \
                          before Expecto could enumerate its tests — look for a top-level \
                          `let` VALUE binding that performs IO, and search the dumped output \
                          above for TypeInitializationException (see issue #523). A crashed \
                          or cancelled test host looks the same, so check the output above \
                          for a project that reported no summary line at all."
                else
                    invalidOp $"Tests failed with exit code %d{result.ExitCode}"

            if totalTests.Value = 0 then
                invalidOp
                    "No tests were discovered or run. The solution was likely not built/restored before `dotnet test`."
    )


// Every project in the solution, in the order the solution lists them. Read from
// GenPRES.sln rather than kept as a list here, because a list here would rot: the
// debugTests.sh this replaced carried nine projects and had silently fallen six behind.
// `scripts/DependencyRule.fsx` reads the solution the same way, for the same reason.
let solutionProjects () =
    File.readAsString sln
    |> fun text -> Regex.Matches(text, "\"([^\"]+\\.fsproj)\"")
    |> Seq.map (fun m -> m.Groups[1].Value.Replace('\\', '/'))
    |> Seq.distinct
    |> List.ofSeq


let browserTestsProj = "tests/Informedica.GenPRES.Browser.Tests"


// The browser tests are left out: they need a running server and client, which the BrowserTests target starts.
let testProjects () =
    solutionProjects ()
    |> List.filter (fun path -> path.StartsWith "tests/" && not (path.StartsWith browserTestsProj))


// Runs each test assembly on its own, with Expecto's own runner rather than `dotnet test`:
// --debug names the test that is running, --summary lists the outcome per test, and
// --sequenced stops the assembly running its tests in parallel. That combination is what
// makes a flaky test or an interaction between two tests findable, which `ServerTests`
// (quiet, parallel, one `dotnet test` over the solution) is not meant for. Slow by design.
//
// Other Expecto options worth swapping in while chasing something:
//   --summary-location    the source location of each test in the summary
//   --filter <substring>  only the tests whose name starts with it
//   --list-tests          name them without running them
//
// `run` throws on a non-zero exit, so the first failing assembly ends the target and the
// ones after it do not run -- the same behaviour debugTests.sh had. On a checkout without
// the G-Standaard files under data/zindex that first failure is ZIndex.Tests, which reads
// them; set CI=true to make those tests skip instead, as they do on the CI runners.
Target.create
    "DebugTests"
    (fun _ ->
        let projects = testProjects ()

        Trace.logfn "Running %i test projects in debug mode ..." projects.Length

        projects
        |> List.iter (fun proj ->
            Trace.logfn "\n--- %s" proj
            run dotnet [ "run"; "--project"; proj; "--"; "--debug"; "--summary"; "--sequenced" ] "."
        )
    )

Target.create "CheckVersions" (fun _ -> run dotnet [ "fsi"; "scripts/CheckSolutionVersions.fsx" ] ".")


// The localization file checked against the Terms union (every case has a row, every locale a
// column, every cell filled) and the client's English fallbacks against their English cells, then
// its rows, tab separated, to paste over the Localization sheet.
Target.create "Localization" (fun _ -> run dotnet [ "fsi"; "scripts/CheckLocalization.fsx"; "--print" ] ".")


// The whole suite through `dotnet test`, with its own output rather than the per-assembly
// summary ServerTests prints. It used to start the Vite dev server after the tests, which
// never returns, so the target ran the tests and then hung; nothing could call it.
Target.create "TestHeadless" (fun _ -> run dotnet [ "test"; sln; "--no-build"; "--no-restore" ] ".")


let browserLogPath = Path.getFullName "browser-test-logs"
let browserSharePath = Path.getFullName "browser-test-share"
let browserFailurePath = Path.combine browserLogPath "failures"
let browserRulesFixture = Path.combine browserTestsProj "Share/rules.xlsx" |> Path.getFullName
// The administration password of the test server, which the tests use to log in. It guards nothing: the test server
// runs on the local machine for the length of the test run.
let browserTestPassword = "browser-tests"


/// Reads a port number from the environment variable name, or returns the port fallback when the variable is not
/// set. Raises an exception when the value is not a port number.
let portFromEnv name fallback =
    match Environment.GetEnvironmentVariable name with
    | v when String.IsNullOrWhiteSpace v -> fallback
    | v ->
        match Int32.TryParse v with
        | true, port when port > 0 && port < 65536 -> port
        | _ -> invalidOp $"%s{name} is '%s{v}'; set it to a port number."


/// The port of the Vite client in a browser test run, from GENPRES_TEST_CLIENT_PORT, default 5173. Another port lets
/// a second worktree run its browser tests at the same time.
let clientPort () = portFromEnv "GENPRES_TEST_CLIENT_PORT" 5173


/// The port of the server in a browser test run, from GENPRES_TEST_SERVER_PORT, default 8085.
let serverPort () = portFromEnv "GENPRES_TEST_SERVER_PORT" 8085


/// Builds the share the server reads in a browser test run: the rules workbook of the test project, so that a run
/// does not depend on the live demo spreadsheet, and links to the cache, localization and config directories under
/// data, which are too large to copy.
let buildBrowserShare () =
    if Directory.Exists browserSharePath then
        Directory.Delete(browserSharePath, true)

    Directory.ensure (Path.combine browserSharePath "rules")
    File.Copy(browserRulesFixture, Path.combine browserSharePath "rules/rules.xlsx")

    for dir in [ "cache"; "localization"; "config" ] do
        Directory.CreateSymbolicLink(Path.combine browserSharePath dir, Path.combine dataPath dir)
        |> ignore


/// Whether a process listens on the local port.
let portInUse port =
    try
        use client = new TcpClient()
        client.Connect("localhost", port)
        true
    with :? SocketException ->
        false


/// Starts a long-running process with the browser test settings, GENPRES_PROD=0 and GENPRES_LOG=d, and the extra
/// environment variables. The output goes to a log file named after the process in browser-test-logs. Returns the
/// process and the writer of its log, which stopTree stops and closes.
let startLogged name (exe: string) (args: string list) dir env =
    let logFile = Path.combine browserLogPath $"%s{name}.log"
    let writer = new StreamWriter(logFile, false, AutoFlush = true)
    let info = ProcessStartInfo(exe, args)
    info.WorkingDirectory <- dir
    info.RedirectStandardOutput <- true
    info.RedirectStandardError <- true
    info.Environment["GENPRES_PROD"] <- "0"
    info.Environment["GENPRES_LOG"] <- "d"

    for key, value in env do
        info.Environment[key] <- value

    let proc = new Process(StartInfo = info)

    let write (e: DataReceivedEventArgs) =
        if not (isNull e.Data) then
            lock writer (fun () -> writer.WriteLine e.Data)

    proc.OutputDataReceived.Add write
    proc.ErrorDataReceived.Add write

    // A process that does not start leaves no process to stop, so its log is closed here.
    try
        proc.Start() |> ignore
    with _ ->
        proc.Dispose()
        writer.Dispose()
        reraise ()

    proc.BeginOutputReadLine()
    proc.BeginErrorReadLine()
    Trace.logfn "%s started, log in %s" name logFile
    proc, writer


/// Stops a process started with startLogged, with every process it started, and closes its log.
let stopTree (proc: Process, writer: StreamWriter) =
    if not proc.HasExited then
        proc.Kill true
        proc.WaitForExit 10000 |> ignore

    writer.Dispose()


/// Waits until the client answers on the client port and the server listens on the server port. Raises an exception
/// when one of the processes stops first or when the timeout passes. The first Fable compile takes most of that time.
let waitForServerAndClient clientPort serverPort (timeout: TimeSpan) (procs: (Process * StreamWriter) list) =
    use http = new HttpClient()
    let sw = Stopwatch.StartNew()

    let answers () =
        try
            http.GetAsync($"http://localhost:%i{clientPort}/").Result.IsSuccessStatusCode
            && portInUse serverPort
        with :? AggregateException ->
            false

    let rec wait () =
        match procs |> List.tryFind (fun (p, _) -> p.HasExited) with
        | Some _ -> invalidOp $"The server or the client stopped before it answered; see the logs in %s{browserLogPath}"
        | None when answers () -> Trace.logfn "Server and client answer after %.0f s" sw.Elapsed.TotalSeconds
        | None when sw.Elapsed > timeout ->
            invalidOp
                $"The server and the client did not answer within %.0f{timeout.TotalSeconds} s; see the logs in %s{browserLogPath}"
        | None ->
            Thread.Sleep 1000
            wait ()

    wait ()


// The browser tests against the real server and the Vite development server. The target starts both with
// GENPRES_PROD=0 and GENPRES_LOG=d, so that the server mounts its stubs and the client records the trail, and the
// server with the rules of the test project and the administration password the tests log in with. It waits until
// both answer, runs the tests and stops both, whatever the outcome. Fable runs in Debug, since without watch it
// compiles in Release, which drops the trail. The server runs without a launch profile, since a local
// launchSettings.json would move it off its port. GENPRES_TEST_CLIENT_PORT and GENPRES_TEST_SERVER_PORT move the client
// and the server to other ports, so that another worktree can run its browser tests at the same time. Not part of
// ServerTests, since the tests need both servers and a browser.
Target.create
    "BrowserTests"
    (fun _ ->
        let clientPort = clientPort ()
        let serverPort = serverPort ()

        for port in [ clientPort; serverPort ] do
            if portInUse port then
                let move = "move the browser tests with GENPRES_TEST_CLIENT_PORT and GENPRES_TEST_SERVER_PORT"
                invalidOp $"Port %i{port} is in use; stop the running app, or %s{move}."

        ensureEnvFile ()
        Directory.ensure browserLogPath
        // The failure files of an earlier run would stand next to those of this run under the same names.
        Shell.deleteDir browserFailurePath
        buildBrowserShare ()

        // An empty value hides the value of the same key in .env, which the server reads only for keys that are not
        // set. The test server therefore runs on the in-memory store, the stub patient data, users and identity
        // provider, and trusts the X-Forwarded-For of the local machine only, whatever .env sets.
        let isolated =
            [
                "GENPRES_DB_CONNECTION"
                "GENPRES_DB_ENGINE"
                "GENPRES_PATIENT_DATA"
                "GENPRES_USER_REGISTRY"
                "GENPRES_IDENTITY_PROVIDER"
                "GENPRES_TRUSTED_PROXIES"
            ]
            |> List.map (fun key -> key, "")

        let server =
            startLogged
                "server"
                "dotnet"
                [ "run"; "--no-restore"; "--no-build"; "--no-launch-profile" ]
                serverPath
                (("GENPRES_SHARE", browserSharePath)
                 :: ("GENPRES_PASSWORD", browserTestPassword)
                 :: ("SERVER_PORT", string serverPort)
                 :: isolated)

        try
            let client =
                startLogged
                    "client"
                    "dotnet"
                    [
                        "fable"
                        "--configuration"
                        "Debug"
                        "-o"
                        "output"
                        "-s"
                        "-e"
                        ".jsx"
                        "--run"
                        "npx"
                        "vite"
                        "--port"
                        string clientPort
                        "--strictPort"
                    ]
                    clientPath
                    [ ("SERVER_PROXY_PORT", string serverPort) ]

            try
                [ server; client ]
                |> waitForServerAndClient clientPort serverPort (TimeSpan.FromMinutes 5.)

                CreateProcess.fromRawCommand
                    "dotnet"
                    [ "run"; "--project"; browserTestsProj; "--no-build"; "--"; "--summary" ]
                |> CreateProcess.withEnvironment [ ("GENPRES_BROWSER_URL", $"http://localhost:%i{clientPort}") ]
                // Replaces a password that the environment of the build already holds.
                |> CreateProcess.setEnvironmentVariable "GENPRES_PASSWORD" browserTestPassword
                |> CreateProcess.ensureExitCode
                |> Proc.run
                |> ignore
            finally
                stopTree client
        finally
            stopTree server
    )


let coveragePath = Path.getFullName "coverage"


type AssemblyCoverage =
    {
        Assembly: string
        LinesCovered: int
        Lines: int
        BranchesCovered: int
        Branches: int
    }


// Line and branch coverage of the assemblies whose name satisfies includes, from a cobertura report.
// A source line occurs once per method and class it is compiled into (an inline function compiles
// twice); it counts once, as covered when any occurrence was hit, with the branches of its best
// covered occurrence. The method-level copies are read too, as class-level lines can lack branches.
let coverageByAssembly includes (reportPath: string) =
    let attr (n: string) (e: XElement) = e.Attribute n |> Option.ofObj |> Option.map _.Value

    let branches line =
        match attr "condition-coverage" line with
        | Some cc ->
            // The attribute reads "50% (1/2)".
            let m = Regex.Match(cc, @"\((\d+)/(\d+)\)")
            int m.Groups[1].Value, int m.Groups[2].Value
        | None -> 0, 0

    let ofPackage (pkg: XElement) =
        let lines =
            pkg.Descendants "class"
            |> Seq.collect (fun cls ->
                cls.Descendants "line"
                |> Seq.map (fun line -> (attr "filename" cls, attr "number" line), line)
            )
            |> Seq.groupBy fst
            |> Seq.map (fun (_, occurrences) ->
                let occurrences = occurrences |> Seq.map snd
                let hit = occurrences |> Seq.exists (fun line -> attr "hits" line <> Some "0")
                hit, occurrences |> Seq.map branches |> Seq.max
            )
            |> List.ofSeq

        {
            Assembly = (attr "name" pkg).Value
            LinesCovered = lines |> List.filter fst |> List.length
            Lines = lines.Length
            BranchesCovered = lines |> List.sumBy (snd >> fst)
            Branches = lines |> List.sumBy (snd >> snd)
        }

    XDocument.Load(reportPath).Descendants "package"
    |> Seq.filter (attr "name" >> Option.exists includes)
    |> Seq.map ofPackage
    |> List.ofSeq


// Runs the suite once with the Code Coverage collector and prints line and branch coverage per GenPRES
// assembly, also written to coverage/summary.md. A src project that no test loads is absent from the
// report, so it is listed below the table.
Target.create
    "Coverage"
    (fun _ ->
        Shell.cleanDir coveragePath

        run
            dotnet
            [
                "test"
                sln
                "--no-build"
                "--no-restore"
                "--collect"
                "Code Coverage;Format=cobertura"
                "--results-directory"
                coveragePath
            ]
            "."

        let reports = Directory.GetFiles(coveragePath, "*.cobertura.xml", SearchOption.AllDirectories)

        // dotnet test merges the runs of a solution into one report; more than one would split the figures per run.
        match reports with
        | [| report |] ->
            let isGenPres (name: string) = name.StartsWith "Informedica." && not (name.EndsWith ".Tests")

            let rows = coverageByAssembly isGenPres report |> List.sortBy _.Assembly

            let total =
                {
                    Assembly = "Total"
                    LinesCovered = rows |> List.sumBy _.LinesCovered
                    Lines = rows |> List.sumBy _.Lines
                    BranchesCovered = rows |> List.sumBy _.BranchesCovered
                    Branches = rows |> List.sumBy _.Branches
                }

            let pct covered total =
                if total = 0 then
                    "-"
                else
                    $"%.1f{100.0 * float covered / float total}"

            let row r =
                $"| %s{r.Assembly} | %i{r.LinesCovered}/%i{r.Lines} | %s{pct r.LinesCovered r.Lines} | %s{pct r.BranchesCovered r.Branches} |"

            let measured = rows |> List.map _.Assembly |> Set.ofList

            let unmeasured =
                solutionProjects ()
                |> List.filter (fun path -> path.StartsWith "src/")
                |> List.map Path.GetFileNameWithoutExtension
                |> List.filter (measured.Contains >> not)
                |> List.sort

            let table =
                [
                    "| Assembly | Lines | Line % | Branch % |"
                    "|---|---|---|---|"
                    yield! rows |> List.map row
                    row total
                    ""
                    match unmeasured with
                    | [] -> ()
                    | names -> $"""Not loaded by any test, so not measured: %s{String.concat ", " names}."""
                ]

            table |> List.iter (printfn "%s")
            File.writeNew (Path.combine coveragePath "summary.md") table
            Trace.logfn "\nReport: %s" report
        | _ -> invalidOp $"Expected one merged cobertura report under %s{coveragePath}, found %i{reports.Length}."
    )


Target.create "Format" (fun _ -> run dotnet [ "fantomas"; "." ] ".")


// The Markdown files the repository holds, asked of git rather than globbed off disk.
// A `**/*.md` glob also reports on whatever untracked folders a contributor keeps in
// their working copy, so the count depended on who ran it and buried the tracked files
// it was meant to be about. An entry staged as deleted is dropped, since it has an index
// entry but no file to read.
let trackedMarkdown () =
    CreateProcess.fromRawCommand "git" [ "ls-files"; "*.md" ]
    |> CreateProcess.withWorkingDirectory "."
    |> CreateProcess.redirectOutput
    |> Proc.run
    |> fun result -> result.Result.Output.Split('\n')
    |> Array.map (fun line -> line.Trim())
    |> Array.filter (fun line -> line <> "" && File.exists line)
    |> List.ofArray


Target.create
    "MarkdownLint"
    (fun _ ->
        try
            match trackedMarkdown () with
            | [] -> Trace.traceImportant "MarkdownLint: git reported no tracked Markdown files."
            | files ->
                // markdownlint-cli2 exits non-zero as soon as it reports anything, and this
                // target is advisory: the pre-commit hook never blocks a commit on a Markdown
                // finding. So the exit code becomes a notice. Built here rather than run through
                // `run`, whose failure message repeats the argument list back -- which is now
                // every tracked Markdown file.
                let result =
                    CreateProcess.fromRawCommand (findOnPath "npx") ([ "--yes"; "markdownlint-cli2" ] @ files)
                    |> CreateProcess.withWorkingDirectory "."
                    |> Proc.run

                if result.ExitCode <> 0 then
                    Trace.traceImportant "⚠️  MarkdownLint reported issues; see the summary above."
        with ex ->
            // npx or git missing, say. The target reports on documentation and must not be the
            // reason a build fails.
            Trace.traceImportant $"⚠️  MarkdownLint could not run: {ex.Message}"
    )


let requireEnvVar name =
    match Environment.GetEnvironmentVariable name with
    | v when String.IsNullOrWhiteSpace v ->
        invalidOp $"%s{name} is not set. Load it from .env first (see DEVELOPMENT.md)."
    | v -> v


// Override via DOCKER_IMAGE if you're pushing to your own registry/namespace
// rather than the project's `informedica/genpres` on Docker Hub (the same image
// tag-release.yml's publish-docker-image job publishes on release).
let dockerImage =
    match Environment.GetEnvironmentVariable "DOCKER_IMAGE" with
    | null
    | "" -> "informedica/genpres"
    | image -> image


let buildDockerImage () =
    let version =
        XDocument.Load("Directory.Build.props").Descendants(XName.Get "Version")
        |> Seq.tryHead
        |> Option.map (fun e -> e.Value.Trim())
        |> Option.filter (String.IsNullOrWhiteSpace >> not)
        |> Option.defaultWith (fun () -> invalidOp "Directory.Build.props: <Version> element is missing or empty.")

    // Cross-build for a different target platform, e.g. amd64 from Apple
    // Silicon, via: DOCKER_PLATFORM=linux/amd64 dotnet run DockerBuild
    let platformArgs =
        match Environment.GetEnvironmentVariable "DOCKER_PLATFORM" with
        | null
        | "" -> []
        | platform -> [ "--platform"; platform ]

    // The final stage uses the floating aspnet:10.0 tag, and without --pull a machine that still holds
    // an older copy builds an image with an older ASP.NET Core runtime, one that may lack a security fix.
    run
        docker
        ([ "build"; "--pull" ]
         @ platformArgs
         @ [ "--build-arg"; $"APP_VERSION={version}"; "-t"; dockerImage; "." ])
        "."


// `docker` wraps CreateProcess with addOnExited, which raises on any non-zero exit.
// This is unusable here since "no such image" is an expected outcome we need to branch on, not a build failure.
let dockerImageExistsLocally () =
    let result =
        CreateProcess.fromRawCommand "docker" [ "image"; "inspect"; dockerImage ]
        |> CreateProcess.redirectOutput
        |> Proc.run

    if result.ExitCode = 0 then
        true
    // Only "no such image" means missing. Any other failure (daemon down, permission
    // denied, wrong context) is a real Docker problem, not something a build can fix,
    // so surface it immediately instead of letting it masquerade as a routine first build.
    elif result.Result.Error.Contains "No such image" then
        false
    else
        invalidOp $"docker image inspect failed:\n%s{result.Result.Error}"


Target.create "DockerBuild" (fun _ -> buildDockerImage ())


Target.create
    "DockerRun"
    (fun _ ->
        // Fail fast with a clear message, but don't pass the values as `-e NAME=value` args: `createProcess`
        // (Helpers.fs) renders the full argument list into its failure message on any non-zero docker exit,
        // which would leak GENPRES_URL_ID/GENPRES_PASSWORD as plain text. `-e NAME` (no `=value`) makes docker
        // forward the variable from its own environment instead, so the secrets never appear in the args.
        requireEnvVar "GENPRES_URL_ID" |> ignore
        requireEnvVar "GENPRES_PASSWORD" |> ignore

        if dockerImageExistsLocally () |> not then
            Trace.traceImportant $"Docker image '{dockerImage}' not found locally, building it..."
            buildDockerImage ()

        run
            docker
            [
                "run"
                "-it"
                "--rm"
                "-p"
                "8080:8085"
                // The image ships only the *.demo cache files, so production data has to come
                // from the host. compose.yaml mounts the same folder; without it a run started
                // with GENPRES_PROD=1 finds no *.cache and is production in name only.
                "-v"
                $"{dataPath}/cache:/app/data/cache"
                "-e"
                "GENPRES_URL_ID"
                "-e"
                "GENPRES_PASSWORD"
                // optional: forwarded only when set in the caller's environment
                "-e"
                "GENPRES_PROD"
                "-e"
                "GENPRES_LANG"
                dockerImage
            ]
            "."
    )


open Fake.Core.TargetOperators


let dependencies =
    [
        // Two independent prongs: a self-sufficient server build (Build restores
        // and builds GenPRES.sln itself, no npm involved) and a client toolchain
        // (Clean clears stale Fable/.jsx output, then RestoreClient runs npm ci).
        // Each leaf target below declares only the prong(s) its body actually uses,
        // rather than chaining everything through one sequence.
        "Clean" ==> "RestoreClient"

        "RestoreClient" ==> "Bundle"
        "RestoreClient" ==> "ClientBuild"

        "Build" ==> "Run"
        "RestoreClient" ==> "Run"

        "Build" ==> "TestHeadless"
        "Build" ==> "Coverage"

        "Build" ==> "ServerTests"
        "Build" ==> "BrowserTests"
        "RestoreClient" ==> "BrowserTests"
        "Build" ==> "CheckVersions"
    ]


[<EntryPoint>]
let main args = runOrDefault args
