namespace Informedica.GenPRES.Browser.Tests


/// A part of the client that a pending request disables.
[<RequireQualifiedAccess>]
type Part =
    /// The content of the page shown.
    | Page
    /// The title bar with the hospital, the session, the language and the help.
    | TitleBar
    /// The side menu that switches pages.
    | SideMenu
    /// The patient panel.
    | PatientPanel


/// The CSS selectors of the parts of the client.
[<RequireQualifiedAccess>]
module Part =


    /// Returns the CSS selector of a part.
    let selector =
        function
        | Part.Page -> "#page-box"
        | Part.TitleBar -> "[data-testid=title-bar]"
        | Part.SideMenu -> "[data-testid=side-menu]"
        | Part.PatientPanel -> "[data-testid=patient-panel]"


    /// Every part, in the order of the Part cases.
    let all = [ Part.Page; Part.TitleBar; Part.SideMenu; Part.PatientPanel ]


/// Starts the browser and opens the client, which runs at GENPRES_BROWSER_URL or else at the Vite development server.
module Browser =


    open System
    open System.Collections.Generic
    open System.Diagnostics
    open System.IO
    open System.Text.RegularExpressions
    open System.Threading
    open System.Threading.Tasks
    open Microsoft.Playwright


    /// The time after which a test stops waiting for something that never happens. It only keeps a fault from blocking
    /// the test run: a slow machine must not reach it.
    let hangLimit = TimeSpan.FromMinutes 2.


    /// The address of the running client.
    let baseUrl () =
        Environment.GetEnvironmentVariable "GENPRES_BROWSER_URL"
        |> Option.ofObj
        |> Option.defaultValue "http://localhost:5173"


    /// Returns the address of the client at a hash route, as the route gives it.
    let routeUrl (route: string) = $"%s{baseUrl ()}/#%s{route}"


    /// Returns the address of the client at a hash route, in English.
    let clientUrl (route: string) =
        let sep = if route.Contains "?" then "&" else "?"
        $"%s{routeUrl route}%s{sep}lan=en"


    /// The hash route of the test patient, a child of 6 years and 22 kg on the ICK department, without the disclaimer,
    /// a page or a language. The parenteralia rules are given per department.
    let patientKeys = "/patient?yrs=6&wgt=22000&dep=ICK&dsc=n"


    /// Returns the hash route of the test patient, as patientKeys gives it, on the page with the page code.
    let patientRoute pageCode = $"%s{patientKeys}&pag=%s{pageCode}"


    /// The hash route of a page load without a patient and without the disclaimer.
    let noPatientRoute = "/patient?dsc=n"


    /// Whether the browser runs without a window; GENPRES_BROWSER_HEADED set to any value shows the window.
    let headless () =
        Environment.GetEnvironmentVariable "GENPRES_BROWSER_HEADED" |> isNull


    /// The single browser of the test run, started when a test first asks for it.
    let browser =
        lazy
            (task {
                let! pw = Playwright.CreateAsync()
                return!
                    pw.Chromium.LaunchAsync(
                        BrowserTypeLaunchOptions(Headless = headless (), Timeout = float32 hangLimit.TotalMilliseconds)
                    )
             }
             |> Async.AwaitTask
             |> Async.RunSynchronously)


    // The number of browser contexts opened so far, which gives the client address of the next context.
    let private contexts = ref 0


    // The number of api requests sent so far, which gives the client address of the next api request.
    let private requests = ref 0


    /// Returns the address of number n in the network 10.prefix, one of 62500 addresses.
    let address prefix n =
        let n = n % 62500
        $"10.%i{prefix}.%i{n / 250}.%i{n % 250 + 1}"


    /// Sends the api request on with an X-Forwarded-For address of its own.
    let continueFromNewAddress (route: IRoute) =
        let headers = Dictionary(route.Request.Headers)
        headers["x-forwarded-for"] <- address 99 (Interlocked.Increment(&requests.contents))
        route.ContinueAsync(RouteContinueOptions(Headers = headers))


    /// The folder the screenshots and the trails of failing tests go to, under the folder the tests run in.
    let failurePath = Path.Combine("browser-test-logs", "failures")


    /// Saves a screenshot and the trail of each page of the context to the failure folder, in files named after the
    /// client address of the context and the number of the page, and writes the file names to the test output. A
    /// page that cannot be read is reported in the test output and skipped, and so is a failure folder that cannot
    /// be made; saveFailure itself never fails.
    let saveFailure contextAddress (ctx: IBrowserContext) =
        task {
            try
                let dir = Directory.CreateDirectory failurePath

                for i, page in ctx.Pages |> Seq.indexed do
                    let name = Path.Combine(dir.FullName, $"%s{contextAddress}-page-%i{i + 1}")

                    try
                        let! _ = page.ScreenshotAsync(PageScreenshotOptions(Path = $"%s{name}.png", FullPage = true))

                        let! trail =
                            page.EvaluateAsync<string>(
                                "() => typeof window.genpresTrail === 'function' ? window.genpresTrail() : 'no trail'"
                            )

                        do! File.WriteAllTextAsync($"%s{name}-trail.txt", trail)
                        eprintfn $"[%s{contextAddress}] failure saved to %s{name}.png and %s{name}-trail.txt"
                    with e ->
                        eprintfn $"[%s{contextAddress}] page %i{i + 1} not saved: %s{e.Message}"
            with e ->
                eprintfn $"[%s{contextAddress}] failure not saved: %s{e.Message}"
        }


    /// Runs f on a new browser context and closes the context afterwards, also when f fails. No test shares
    /// cookies or storage with another test, so the tests can run in parallel. The console errors and the page
    /// errors of the context go to the test output, marked with the client address of the context. When f fails,
    /// the pages of the context are saved as saveFailure does before the context closes.
    let withContext (f: IBrowserContext -> Task<'T>) =
        task {
            // The server limits the requests per client address, and every test runs on this machine. The server
            // reads the address from X-Forwarded-For when a proxy on the local machine sends it. Each context sends
            // an address of its own, and each api request one more, so no test meets the limit. A page route that
            // holds or fails requests hands the requests it lets go on to this route.
            let contextAddress = address 98 (Interlocked.Increment(&contexts.contents))
            let headers = Dictionary()
            headers["X-Forwarded-For"] <- contextAddress
            let! ctx = browser.Value.NewContextAsync(BrowserNewContextOptions(ExtraHTTPHeaders = headers))
            use _ = ctx
            ctx.SetDefaultTimeout(float32 hangLimit.TotalMilliseconds)
            let! _ = ctx.RouteAsync("**/api/**", continueFromNewAddress)

            // The client logs that it continues without the Redux DevTools debugger when the browser has no Redux
            // DevTools extension, which the browser of the tests never has, so that error is left out.
            ctx.Console.Add(fun m ->
                if m.Type = "error" && not (m.Text.StartsWith "[ELMISH DEBUGGER]") then
                    eprintfn $"[%s{contextAddress}] console error: %s{m.Text}"
            )

            ctx.WebError.Add(fun e -> eprintfn $"[%s{contextAddress}] page error: %s{e.Error}")

            try
                return! f ctx
            with e ->
                do! ctx |> saveFailure contextAddress
                // A faulted task throws e again with the stack trace it had.
                return! Task.FromException<'T> e
        }


    /// Runs f on a new page in a browser context of its own, which is closed afterwards as in withContext.
    let withPage (f: IPage -> Task<'T>) =
        withContext (fun ctx ->
            task {
                let! page = ctx.NewPageAsync()
                return! f page
            }
        )


    /// The CSS selector of the session gate card.
    let gateSelector = "[aria-labelledby=session-gate-title]"


    /// Returns the script expression that tells whether the element of a CSS selector lies in inert content. The
    /// expression gives false when the element is absent.
    let inertExpression sel = $"!!document.querySelector('%s{sel}')?.closest('[inert]')"


    /// Whether the part lies in inert content, so that it takes no click, key or focus.
    let isDisabled part (page: IPage) =
        page.EvaluateAsync<bool>($"() => %s{part |> Part.selector |> inertExpression}")


    /// Returns the parts that are disabled, in the order of the Part cases.
    let disabledParts (page: IPage) =
        task {
            let! states = Part.all |> List.map (fun part -> page |> isDisabled part) |> Task.WhenAll
            return List.zip Part.all (List.ofArray states) |> List.filter snd |> List.map fst
        }


    /// The script that describes the state the readiness check reads: the url, the page box, the session gate, the
    /// inert parts and the last trail lines. A timeout of waitUntilReady reports this text.
    let stateScript =
        let inertParts =
            Part.all
            |> List.map (fun part -> $"%A{part} ${{%s{part |> Part.selector |> inertExpression}}}")
            |> String.concat " "

        $"""() => {{
            const q = s => document.querySelector(s);
            const trail = typeof window.genpresTrail === 'function' ? window.genpresTrail().split('\n').slice(-6).join('\n') : 'no trail';
            return `url ${{location.href}}; page box ${{!!q('%s{Part.selector Part.Page}')}}; gate ${{q('%s{gateSelector}')?.innerText?.replace(/\s+/g,' ') ?? 'none'}}; `
                + `inert %s{inertParts}\n${{trail}}`;
        }}"""


    /// Waits until the page box shows, no part is disabled and the session gate is gone. On a timeout, raises a
    /// TimeoutException that says which of these did not hold, with the last trail lines.
    let waitUntilReady (page: IPage) =
        task {
            let notInert =
                Part.all
                |> List.map (fun part -> $"!%s{part |> Part.selector |> inertExpression}")

            let noGate = $"!document.querySelector('%s{gateSelector}')"
            let hasBox = $"!!document.querySelector('%s{Part.selector Part.Page}')"
            let script = $"""() => %s{(hasBox :: noGate :: notInert) |> String.concat " && "}"""

            try
                let! _ = page.WaitForFunctionAsync script
                ()
            with :? TimeoutException ->
                let! state = page.EvaluateAsync<string> stateScript
                return raise (TimeoutException $"the client did not become ready: %s{state}")
        }


    /// Opens the client at a hash route, in English, and waits until it is ready, as in waitUntilReady.
    let openClient route (page: IPage) =
        task {
            let! _ = page.GotoAsync(clientUrl route)
            do! page |> waitUntilReady
        }


    /// Opens the client at a hash route as the route gives it, without a language added, and waits until it is ready,
    /// as in waitUntilReady.
    let openRoute route (page: IPage) =
        task {
            let! _ = page.GotoAsync(routeUrl route)
            do! page |> waitUntilReady
        }


    /// Waits until the condition holds, and checks it every 50 milliseconds. After hangLimit, raises a
    /// TimeoutException with the text that describe returns.
    let waitFor (describe: unit -> string) (condition: unit -> bool) =
        task {
            let sw = Stopwatch.StartNew()

            while not (condition ()) do
                if sw.Elapsed > hangLimit then
                    raise (TimeoutException(describe ()))

                do! Task.Delay 50
        }


    /// Returns the trail of machine steps, or None when the client records no trail.
    let trail (page: IPage) =
        task {
            let! text =
                page.EvaluateAsync<string>
                    "() => typeof window.genpresTrail === 'function' ? window.genpresTrail() : null"

            return text |> Option.ofObj
        }


    /// Returns the step number of a trail line, which starts with # and the number, or 0 for a line without one.
    let stepNo (line: string) =
        match Int32.TryParse(line.TrimStart('#').Split(' ')[0]) with
        | true, n -> n
        | false, _ -> 0


    /// Returns the lines of the trail, or raises an exception that says to start the server with GENPRES_LOG when
    /// the client records no trail.
    let trailLines (page: IPage) =
        task {
            match! page |> trail with
            | Some text -> return text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            | None -> return invalidOp "the client records no trail: start the server with GENPRES_LOG set"
        }


    /// Returns the step number of the last trail line, or 0 for an empty trail.
    let lastStep (page: IPage) =
        task {
            let! lines = page |> trailLines
            return lines |> Array.tryLast |> Option.map stepNo |> Option.defaultValue 0
        }


    /// Returns the trail lines after step n. The trail keeps only its newest lines, so the lines are found by their
    /// step number and not by their place.
    let linesSince n (page: IPage) =
        task {
            let! lines = page |> trailLines
            return lines |> Array.filter (fun l -> stepNo l > n) |> List.ofArray
        }


    /// Returns the trail lines after step n that hold the text.
    let linesWith (text: string) n (page: IPage) =
        task {
            let! lines = page |> linesSince n
            return lines |> List.filter (fun l -> l.Contains text)
        }


    /// Returns the trail lines after step n of a message the client dropped.
    let droppedSince n (page: IPage) =
        task {
            let! lines = page |> linesSince n
            return lines |> List.filter (fun l -> l.Contains " dropped")
        }


    /// The requests of a page load that the gate waits for, each with the load the trail names it by.
    let startupRequests =
        [
            "getSettings", "Settings"
            "getLocalization", "Localization"
            "processFormulary", "Formulary"
            "processParenteralia", "Parenteralia"
        ]


    /// The loads of all start-up requests, as the trail names them.
    let startupLoads = startupRequests |> List.map snd


    /// Waits until the element reaches the state, and returns whether it did within hangLimit.
    let reaches state (locator: ILocator) =
        task {
            try
                do! locator.WaitForAsync(LocatorWaitForOptions(State = Nullable state))
                return true
            with :? TimeoutException ->
                return false
        }


    /// Returns the loads a Loader line of the trail lists as loaded, or an empty list for another line. It reads
    /// the pattern the script of waitUntilLoaded reads in the page.
    let loadedIn (line: string) =
        match Regex.Match(line, " Loader .*loaded ([^;]*)") with
        | m when m.Success -> m.Groups[1].Value.Split(',') |> Array.map _.Trim() |> List.ofArray
        | _ -> []


    /// Waits until a Loader line of the trail lists each load as loaded, which the client records once it has
    /// handled the answer of that load. A load is named as the trail names it, such as Settings or Formulary. The
    /// trail records nothing before Settings has landed, but its first Loader line lists every load handled before.
    /// On a timeout, raises a TimeoutException with the state of the client and the last trail lines.
    let waitUntilLoaded loads (page: IPage) =
        task {
            let wanted = loads |> List.map (fun load -> $"'%s{load}'") |> String.concat ", "

            let script =
                "() => { const trail = typeof window.genpresTrail === 'function' ? window.genpresTrail() : ''; "
                + "return trail.split('\\n').some(line => { const m = line.match(/ Loader .*loaded ([^;]*)/); "
                + "if (!m) return false; const loaded = m[1].split(',').map(s => s.trim()); "
                + $"return [%s{wanted}].every(load => loaded.includes(load)); }}); }}"

            try
                let! _ = page.WaitForFunctionAsync script
                ()
            with :? TimeoutException ->
                let! state = page.EvaluateAsync<string> stateScript
                return raise (TimeoutException $"the trail does not list %A{loads} as loaded: %s{state}")
        }


    /// Waits until a trail line after step n holds the text. On a timeout, raises a TimeoutException with the state
    /// of the client and the last trail lines.
    let waitForTrailLineSince (text: string) (n: int) (page: IPage) =
        task {
            let script =
                "([text, n]) => typeof window.genpresTrail === 'function' && window.genpresTrail().split('\\n')"
                + ".some(line => parseInt(line.replace(/^#/, ''), 10) > n && line.includes(text))"

            try
                let! _ = page.WaitForFunctionAsync(script, [| box text; box n |])
                ()
            with :? TimeoutException ->
                let! state = page.EvaluateAsync<string> stateScript
                return raise (TimeoutException $"no trail line after step %i{n} holds %s{text}: %s{state}")
        }


    /// Waits until a trail line holds the text, as waitForTrailLineSince does from the first step.
    let waitForTrailLine text page = page |> waitForTrailLineSince text 0


    /// Returns the text of the session gate, or None when the gate does not show.
    let gateText (page: IPage) =
        task {
            let gate = page.Locator gateSelector

            match! gate.CountAsync() with
            | 0 -> return None
            | _ ->
                let! text = gate.InnerTextAsync()
                return Some text
        }


/// Holds, fails and counts the requests of one api method.
module Api =


    open System
    open System.Collections.Concurrent
    open System.Collections.Generic
    open System.Threading
    open System.Threading.Tasks
    open Microsoft.Playwright


    /// The requests of one api method that are held: a task for their arrival, and the release that lets them go on.
    type Hold =
        {
            /// Completes when the first request of the method arrives.
            Arrived: Task
            /// Lets every held request go on to the server.
            Release: unit -> unit
        }


    /// Returns the url pattern that matches every request of the api method.
    let pattern apiMethod = $"**/api/*/%s{apiMethod}"


    /// Returns the api method of a request url, such as processFormulary for /api/IServerApi/processFormulary, or
    /// None when the url is not an api call.
    let methodOf (url: string) =
        match Uri(url).AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries) with
        | [| "api"; _; m |] -> Some m
        | _ -> None


    /// Holds every request of the api method until Release, and then hands it to the routes set before, such as a
    /// failure.
    let hold apiMethod (page: IPage) =
        task {
            let arrived = TaskCompletionSource()
            let release = TaskCompletionSource()

            let handler (route: IRoute) =
                task {
                    arrived.TrySetResult() |> ignore
                    do! release.Task
                    do! route.FallbackAsync()
                }
                :> Task

            let! _ = page.RouteAsync(pattern apiMethod, handler)

            return
                {
                    Arrived = arrived.Task
                    Release = fun () -> release.TrySetResult() |> ignore
                }
        }


    /// Answers the first n requests of the api method with a server error and hands later requests to the routes set
    /// before, such as a hold.
    let fail n apiMethod (page: IPage) =
        task {
            let failed = ref 0

            let handler (route: IRoute) =
                if Interlocked.Increment(&failed.contents) <= n then
                    route.FulfillAsync(RouteFulfillOptions(Status = 500))
                else
                    route.FallbackAsync()

            let! _ = page.RouteAsync(pattern apiMethod, handler)
            ()
        }


    /// Answers every request of the api method with a server error until the returned function is called, and hands
    /// later requests to the routes set before.
    let failUntilStopped apiMethod (page: IPage) =
        task {
            let stopped = ref false

            let handler (route: IRoute) =
                if stopped.Value then
                    route.FallbackAsync()
                else
                    route.FulfillAsync(RouteFulfillOptions(Status = 500))

            let! _ = page.RouteAsync(pattern apiMethod, handler)
            return fun () -> stopped.Value <- true
        }


    /// Counts the requests of the api method from now on, and returns a function that gives the count so far.
    let count apiMethod (page: IPage) =
        let n = ref 0

        page.Request.Add(fun r ->
            if r.Url |> methodOf = Some apiMethod then
                Interlocked.Increment(&n.contents) |> ignore
        )

        fun () -> n.Value


    /// The requests of one api method sent from a moment on.
    type Calls =
        {
            /// Gives the number of requests sent so far.
            Count: unit -> int
            /// Gives the largest number of requests that had no answer at the same time.
            MostAtOnce: unit -> int
            /// Gives the bodies of the requests sent so far, in the order they were sent.
            Bodies: unit -> string list
        }


    /// Follows the requests of the api method from now on.
    let calls apiMethod (page: IPage) =
        let gate = obj ()
        let bodies = ResizeArray<string>()
        // The requests sent from now on that have no answer yet; a request sent before is not counted.
        let unanswered = HashSet<IRequest>()
        let most = ref 0
        let isMethod (r: IRequest) = r.Url |> methodOf = Some apiMethod

        let ended (r: IRequest) = lock gate (fun () -> unanswered.Remove r |> ignore)

        page.Request.Add(fun r ->
            if isMethod r then
                lock
                    gate
                    (fun () ->
                        bodies.Add(r.PostData |> Option.ofObj |> Option.defaultValue "")
                        unanswered.Add r |> ignore
                        most.Value <- max most.Value unanswered.Count
                    )
        )

        page.RequestFinished.Add ended
        page.RequestFailed.Add ended

        {
            Count = fun () -> lock gate (fun () -> bodies.Count)
            MostAtOnce = fun () -> lock gate (fun () -> most.Value)
            Bodies = fun () -> lock gate (fun () -> List.ofSeq bodies)
        }


    /// Follows the api requests of the page from now on, and returns a function that gives the api methods of the
    /// requests that have no answer yet.
    let pending (page: IPage) =
        let requests = ConcurrentDictionary<IRequest, string>()

        page.Request.Add(fun r -> r.Url |> methodOf |> Option.iter (fun m -> requests[r] <- m))
        page.RequestFinished.Add(fun r -> requests.TryRemove r |> ignore)
        page.RequestFailed.Add(fun r -> requests.TryRemove r |> ignore)

        fun () -> requests.Values |> List.ofSeq


    /// Waits until the held request of the api method is the only api request without an answer, as pending
    /// gives them. Any request without an answer disables parts of the client, so a test reads the parts then.
    let waitUntilOnly apiMethod (pending: unit -> string list) =
        Browser.waitFor
            (fun () -> $"the held %s{apiMethod} request is not the only pending request: %A{pending ()}")
            (fun () -> pending () = [ apiMethod ])


    /// Waits until the first request of the api method that the hold holds has arrived, and then until it is the only
    /// api request without an answer, as pending gives them.
    let waitUntilHeld apiMethod (hold: Hold) pending =
        task {
            do! hold.Arrived.WaitAsync Browser.hangLimit
            do! pending |> waitUntilOnly apiMethod
        }


/// Reads the client while one request is held.
module Busy =


    open System
    open System.Threading.Tasks
    open Microsoft.Playwright


    /// The parts of the client that are disabled while the request is held, and the messages the client dropped
    /// from the action on.
    type Outcome =
        {
            /// The parts disabled while the request is the only one without an answer.
            WhileHeld: Part list
            /// The trail lines of the messages dropped from the action on.
            Dropped: string list
        }


    /// Holds the requests of the api method and runs act, which makes such a request. Reads the disabled parts once
    /// the held request is the only one without an answer, releases it and waits until the client is ready, which
    /// times out when a part stays disabled after the answer. The pending requests must be followed from before the
    /// page was opened.
    let whileHeld apiMethod (act: unit -> Task<unit>) pending (page: IPage) =
        task {
            let! step = page |> Browser.lastStep
            let! h = page |> Api.hold apiMethod
            do! act ()
            do! pending |> Api.waitUntilHeld apiMethod h
            let! held = page |> Browser.disabledParts
            h.Release()
            do! page |> Browser.waitUntilReady
            let! dropped = page |> Browser.droppedSince step

            return
                {
                    WhileHeld = held
                    Dropped = dropped
                }
        }


/// Launches a Session through the stub launch page of the server, as the EHR does.
module Launch =


    open System.Threading.Tasks
    open Microsoft.Playwright


    /// The test group of the launches as prescriber. A launch supersedes the Session of an earlier launch of the
    /// same identity, so the tests that launch as prescriber run one after another.
    let prescriberGroup = "launch as prescriber"


    /// The test id of the close item of the session menu. The title bar has the item, hidden until the menu opens,
    /// while a Session with a user is open.
    let sessionClose = "session-close"


    /// Waits until the session menu holds the item that closes the Session, which shows that a Session is open.
    let waitUntilOpen (page: IPage) =
        page.GetByTestId(sessionClose).WaitForAsync(LocatorWaitForOptions(State = WaitForSelectorState.Attached))


    /// Opens the stub launch page in the context, picks the identity, lets pickPatient pick the patient on the form,
    /// presses Launch and returns the tab the launch opens, without waiting for anything in that tab.
    let openLaunch (pickPatient: IPage -> Task) identity (ctx: IBrowserContext) =
        task {
            let! form = ctx.NewPageAsync()
            let! _ = form.GotoAsync $"%s{Browser.baseUrl ()}/stub/launch"
            do! form.Locator($"input[name=identity][value='%s{identity}']").CheckAsync()
            do! pickPatient form
            return! form.RunAndWaitForPopupAsync(fun () -> form.Locator("button[type=submit]").ClickAsync())
        }


    /// Launches as openLaunch does and returns the tab once the Session is open and the client is ready in it. The tab
    /// loads the client, presents the launch and loads the client again with the Session, so the client is ready once
    /// before the Session opens.
    let launchWith (pickPatient: IPage -> Task) identity (ctx: IBrowserContext) =
        task {
            let! app = ctx |> openLaunch pickPatient identity
            do! app |> waitUntilOpen
            do! app |> Browser.waitUntilReady
            return app
        }


    /// Launches the patient the stub launch page checks as openLaunch does, and returns the tab once the session gate
    /// shows in it. For a launch that does not open a Session at once, such as the login no-pin, whose launch asks to
    /// set a PIN first.
    let launchToGate identity (ctx: IBrowserContext) =
        task {
            let! app = ctx |> openLaunch (fun _ -> Task.CompletedTask) identity
            do! app.Locator(Browser.gateSelector).WaitForAsync()
            return app
        }


    /// Launches the patient the stub launch page checks, the ICK adolescent, as launchWith does. The identities are
    /// those of the stub directory, such as prescriber, reader and no-pin.
    let launch identity (ctx: IBrowserContext) = ctx |> launchWith (fun _ -> Task.CompletedTask) identity


    /// Launches the patient with the patient id, as launchWith does. The stub EHR gives the same patient data for
    /// every id that is not one of its test patients: 10 years, 32 kg and 140 cm. The server keeps a signed order
    /// plan per patient id, so a test that signs launches an id of its own.
    let launchPatient identity (patientId: string) (ctx: IBrowserContext) =
        let pickPatient (form: IPage) =
            task {
                do! form.Locator("input[name=patient][value=other]").CheckAsync()
                do! form.Locator("input[name=pid]").FillAsync patientId
            }
            :> Task

        ctx |> launchWith pickPatient identity


    /// Returns the client address of a new launch of the patient with the patient id for the identity, as the stub
    /// launch page gives it. The stub stores the identity for the launch in a cookie of the context, so the address
    /// is opened in a tab of the same context.
    let launchUrl (identity: string) (patientId: string) (ctx: IBrowserContext) =
        task {
            let form = ctx.APIRequest.CreateFormData()
            form.Set("identity", identity) |> ignore
            form.Set("patient", "other") |> ignore
            form.Set("pid", patientId) |> ignore

            let! response =
                ctx.APIRequest.PostAsync(
                    $"%s{Browser.baseUrl ()}/stub/launch",
                    APIRequestContextOptions(Form = form, MaxRedirects = 0)
                )

            match response.Headers.TryGetValue "location" with
            | true, location -> return $"%s{Browser.baseUrl ()}%s{location}"
            | false, _ ->
                let! body = response.TextAsync()
                let start = body.Substring(0, min 300 body.Length)
                return
                    invalidOp
                        $"the stub launch answered %i{response.Status} %s{response.StatusText} without a redirect: %s{start}"
        }


    /// Shows the page with the page code, such as pr, in the tab of a launch, and waits until the client is ready. A
    /// url with only a page and a language keeps the Session. The client puts such a url back while a request is out,
    /// so the url is given once the launch has no request left.
    let showPage pageCode (app: IPage) =
        task {
            do! app.WaitForLoadStateAsync LoadState.NetworkIdle
            let! _ = app.GotoAsync(Browser.clientUrl $"/patient?pag=%s{pageCode}")
            do! app |> Browser.waitUntilReady
        }


/// Works the controls of the client.
module Ui =


    open System.Text.RegularExpressions
    open System.Threading.Tasks
    open Microsoft.Playwright


    /// The box of a step up button of a quantity field.
    let stepUpBox = "span[aria-label='step up']"


    /// A step up button of a quantity field that takes a click.
    let stepUp = $"%s{stepUpBox} button:not([disabled])"


    /// Returns the list field inside the element: an autocomplete or a select, either of which opens its list on a
    /// click.
    let field (container: ILocator) = container.Locator "[role=combobox]"


    /// Returns the text a list field shows: the input text of an autocomplete, or the text of a select.
    let shownText (field: ILocator) = field.EvaluateAsync<string> "el => el.value ?? el.innerText"


    /// Clicks the opener of a list and then the option with the name, matched in full.
    let pick (opener: ILocator) (option: string) (page: IPage) =
        task {
            do! opener.ClickAsync()
            do! page.GetByRole(AriaRole.Option, PageGetByRoleOptions(Name = option, Exact = true)).ClickAsync()
        }


    /// The rows of the body of the table on the page shown.
    let tableRows (page: IPage) = page.Locator(Part.selector Part.Page).Locator "tbody tr"


    /// The snackbar that tells an alert.
    let snackbar (page: IPage) = page.Locator ".MuiSnackbar-root"


    /// The dialog open on the page, such as the login dialog or a confirmation.
    let dialog (page: IPage) = page.GetByRole AriaRole.Dialog


    /// The error banner above the pages, titled "Server problem" in English.
    let errorBanner (page: IPage) =
        page.GetByRole(AriaRole.Alert).Filter(LocatorFilterOptions(HasText = "Server problem"))


    /// Closes the error banner with its close button.
    let dismissErrorBanner (page: IPage) =
        task {
            do! (page |> errorBanner).GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "Close")).ClickAsync()
        }


    /// Returns the list field of the page shown with the label.
    let pageField label (page: IPage) =
        page.Locator(Part.selector Part.Page).GetByRole(AriaRole.Combobox, LocatorGetByRoleOptions(Name = label))


    /// Returns the field of the patient panel with the test id, such as patient-weight.
    let patientField testId (page: IPage) =
        page.Locator $"[data-testid=patient-panel] [data-testid=%s{testId}]"


    /// Picks the weight in kg in the patient panel, which sends a patient data update. The panel must be open.
    let pickWeight (kg: string) (page: IPage) = page |> pick (page |> patientField "patient-weight" |> field) kg


    /// Returns the weight the patient panel shows. The panel must be open.
    let shownWeight (page: IPage) = page |> patientField "patient-weight" |> field |> shownText


    /// Returns the button of the page shown with the label, matched in any case.
    let pageButton (label: string) (page: IPage) =
        page.Locator(Part.selector Part.Page).GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = label))


    /// Clicks the button of the page shown with the label, matched in any case.
    let clickPageButton label (page: IPage) = task { do! (page |> pageButton label).ClickAsync() }


    /// Returns the side menu item with the label, matched in full.
    let menuItem (label: string) (page: IPage) =
        page
            .Locator(Part.selector Part.SideMenu)
            .GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = label, Exact = true))


    /// Shows the page of the side menu item with the label, matched in full, and waits until the client is ready.
    let showPage label (page: IPage) =
        task {
            do! (page |> menuItem label).ClickAsync()
            do! page |> Browser.waitUntilReady
        }


    /// Returns the label of the side menu item of the page shown.
    let shownPage (page: IPage) =
        page.Locator($"%s{Part.selector Part.SideMenu} .Mui-selected").InnerTextAsync()


    /// Waits for a Playwright assertion, which retries until it holds or its time-out ends, and ignores a failed
    /// assertion. React can draw a step later than the trail records it, so a test that reads the page once can read
    /// the page from before the step. A test waits with settle for the state it expects and then reads the page, so
    /// that a failed test still reports what the page shows.
    let settle (assertion: Task) =
        task {
            try
                do! assertion
            with :? PlaywrightException ->
                ()
        }


    /// Waits until the side menu item of the page shown reads label, as settle does, and returns the label that the
    /// item reads then.
    let shownPageOnceItReads (label: string) (page: IPage) =
        task {
            let selected = page.Locator($"%s{Part.selector Part.SideMenu} .Mui-selected")
            do! Assertions.Expect(selected).ToHaveTextAsync(label) |> settle
            return! page |> shownPage
        }


    /// Waits until the button takes a click, as settle does, and returns whether the button is disabled then.
    let disabledOnceEnabled (button: ILocator) =
        task {
            do! Assertions.Expect(button).ToBeEnabledAsync() |> settle
            return! button.IsDisabledAsync()
        }


    /// The two-letter code of the language in the title bar, such as EN, which opens the language menu on a click.
    let languageCode (page: IPage) =
        page
            .Locator(Part.selector Part.TitleBar)
            .Locator(".MuiTypography-root")
            .Filter(LocatorFilterOptions(HasTextRegex = Regex "^[A-Z]{2}$"))


    /// Returns the two-letter code of the language the title bar shows, such as EN.
    let shownLanguage (page: IPage) = (page |> languageCode).InnerTextAsync()


    /// Picks the language with the name, such as Nederlands, from the language menu of the title bar.
    let pickLanguage (name: string) (page: IPage) =
        task {
            do! (page |> languageCode).ClickAsync()

            do! page.GetByRole(AriaRole.Menuitem).Filter(LocatorFilterOptions(HasText = name)).ClickAsync()
        }


    /// The button of the title bar that opens the menu of the hospitals.
    let hospitalMenu (page: IPage) = page.Locator "[data-testid=hospital-menu]"


    /// Opens the hospital menu of the title bar and picks the hospital with the name.
    let pickHospital (name: string) (page: IPage) =
        task {
            do! (page |> hospitalMenu).ClickAsync()
            do! page.GetByRole(AriaRole.Menuitem).Filter(LocatorFilterOptions(HasText = name)).ClickAsync()
        }


    /// The button with the label that accepts the disclaimer, such as I understand in English.
    let disclaimerAccept (label: string) (page: IPage) =
        page.GetByRole(AriaRole.Button, PageGetByRoleOptions(Name = label, Exact = true))


    /// The spinner of the busy layer over the page. The busy layer follows the page box, outside it.
    let pageSpinner (page: IPage) =
        page
            .Locator(Part.selector Part.Page)
            .Locator("xpath=../following-sibling::*[contains(@class,'MuiBackdrop-root')]")
            .Locator(".MuiCircularProgress-root")


    /// Whether the spinner of the busy layer shows over the page.
    let pageSpinnerShown (page: IPage) = (page |> pageSpinner).IsVisibleAsync()


    /// Waits until the spinner of the busy layer is gone, as settle does, and returns whether it shows then.
    let pageSpinnerShownOnceGone (page: IPage) =
        task {
            do! Assertions.Expect(page |> pageSpinner).ToBeHiddenAsync() |> settle
            return! page |> pageSpinnerShown
        }


    /// Opens the patient panel when it is folded, so its fields show.
    let openPatientPanel (page: IPage) =
        task {
            let folded = page.Locator "[data-testid=patient-panel] [aria-expanded=false]"

            match! folded.CountAsync() with
            | 0 -> ()
            | _ -> do! folded.First.ClickAsync()
        }


    /// Clicks Refresh from the EHR in the patient panel, which reads the EHR again. The panel must be open.
    let refreshFromEhr (page: IPage) =
        task {
            let panel = page.Locator(Part.selector Part.PatientPanel)

            do! panel.GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "Refresh from the EHR")).ClickAsync()
        }


/// Works the Prescribe page and the order dialog it opens.
module Prescribe =


    open System.Text.RegularExpressions
    open Microsoft.Playwright


    /// Returns the list field of the Prescribe filter with the test id, such as prescribe-route.
    let filter testId (page: IPage) = page.Locator $"[data-testid=%s{testId}]" |> Ui.field


    /// The hash route of the test patient on the Prescribe page with paracetamol picked by the url.
    let paracetamolRoute = Browser.patientRoute "pr" + "&med=paracetamol"


    /// Picks the medication in the medication filter of the Prescribe page.
    let pickMedication medication (page: IPage) =
        page |> Ui.pick (page |> filter "prescribe-medication") medication


    /// Picks the option of the Prescribe filter with the test id and waits until the client is ready.
    let pickFilter testId option (page: IPage) =
        task {
            do! page |> Ui.pick (page |> filter testId) option
            do! page |> Browser.waitUntilReady
        }


    /// Narrows a paracetamol order to the single rectal scenario for mild to moderate pain and fever.
    let narrowParacetamol (page: IPage) =
        task {
            do! page |> pickFilter "prescribe-route" "RECTAAL"
            do! page |> pickFilter "prescribe-indication" "Milde tot matige pijn; koorts"
        }


    /// Opens the scenario in the order dialog and waits until the client is ready.
    let edit (page: IPage) =
        task {
            do! page |> Ui.clickPageButton "edit"
            do! page |> Browser.waitUntilReady
        }


    /// The order dialog, found by its Ok button, since the dialog has no role of its own.
    let dialog (page: IPage) = page.Locator ".MuiModal-root:has([data-testid=order-dialog-ok])"


    /// Returns the list field of the order dialog with the id, which is the label of the field, such as frequency.
    let dialogField (id: string) (page: IPage) = (page |> dialog).Locator $"[role=combobox][id='%s{id}']"


    /// Sends Escape to the order dialog. A key press goes to the element with the focus, which a step that disables
    /// its button takes away from the dialog, so the key event is sent to the dialog itself.
    let escapeDialog (page: IPage) =
        (page |> dialog).DispatchEventAsync("keydown", dict [ "key", box "Escape"; "bubbles", box true ])


    /// The step up buttons of the order dialog that take a click.
    let stepUps (page: IPage) = (page |> dialog).Locator Ui.stepUp


    /// The first step up button of the order dialog that takes a click.
    let firstStepUp (page: IPage) = (page |> stepUps).First


    /// Picks the first option with text of the order dialog field with the id and waits until the client is ready.
    let chooseFirst id (page: IPage) =
        task {
            do! (page |> dialogField id).ClickAsync()

            let option =
                page.GetByRole(AriaRole.Option).Filter(LocatorFilterOptions(HasTextRegex = Regex @"\S")).First

            do! option.ClickAsync()
            do! page |> Browser.waitUntilReady
        }


    /// Chooses the product strength, the dose and the frequency of the paracetamol order in the dialog, which
    /// solves the preparation, so the order can be prescribed.
    let chooseDose (page: IPage) =
        task {
            do! page |> chooseFirst "product strength"
            do! page |> chooseFirst "dose (mg)"
            do! page |> chooseFirst "frequency"
        }


    /// Closes the order dialog with Ok.
    let ok (page: IPage) = task { do! page.GetByTestId("order-dialog-ok").ClickAsync() }


    /// Waits until the order dialog has closed.
    let waitUntilClosed (page: IPage) =
        task { do! (page |> dialog).WaitForAsync(LocatorWaitForOptions(State = WaitForSelectorState.Hidden)) }


    /// The argumentation field of the order dialog, which shows when the rules mark a value of the order.
    let argumentation (page: IPage) = (page |> dialog).Locator "#order-argumentation"


    /// The step up button of the frequency field of the order dialog.
    let frequencyStepUp (page: IPage) =
        (page |> dialog)
            .Locator("div")
            .Filter(LocatorFilterOptions(Has = page.Locator "[id='frequency']"))
            .Filter(LocatorFilterOptions(Has = page.Locator Ui.stepUpBox))
            .Last.Locator($"%s{Ui.stepUpBox} button")


    /// Steps the frequency of the paracetamol order in the order dialog up twice, from 3 to 5 times a day, above the
    /// frequencies of the rules, so the dialog asks for an argumentation.
    let raiseFrequency (page: IPage) =
        task {
            for _ in 1..2 do
                do! (page |> frequencyStepUp).ClickAsync()
                do! page |> Browser.waitUntilReady

            do! (page |> argumentation).WaitForAsync()
        }


    /// Clicks Prescribe and waits until the title bar names the Order Plan page, which the prescription shows. The
    /// request goes out before the page shows.
    let prescribe (page: IPage) =
        task {
            do! page |> Ui.clickPageButton "prescribe"
            do! page.Locator(Part.selector Part.TitleBar).GetByText("Order Plan").WaitForAsync()
        }


    /// Narrows the paracetamol order of the Prescribe page to one scenario, chooses its dose in the order dialog and
    /// closes the dialog with Ok, so the order can be prescribed. The client opened at paracetamolRoute.
    let orderParacetamol (page: IPage) =
        task {
            do! page |> narrowParacetamol
            do! page |> edit
            do! page |> chooseDose
            do! page |> ok
        }


    /// Opens the client at paracetamolRoute, narrows the order to one scenario, opens it in the order dialog and
    /// chooses its dose, so the fields of the dialog step.
    let openParacetamolDialog (page: IPage) =
        task {
            do! page |> Browser.openClient paracetamolRoute
            do! page |> narrowParacetamol
            do! page |> edit
            do! page |> chooseDose
        }


    /// Prescribes the paracetamol order of the Prescribe page, as orderParacetamol makes it, and waits until the
    /// client is ready on the Order Plan page.
    let prescribeParacetamol (page: IPage) =
        task {
            do! page |> orderParacetamol
            do! page |> prescribe
            do! page |> Browser.waitUntilReady
        }


    /// Shows the Prescribe page in the tab of a launch, picks paracetamol and prescribes it, as prescribeParacetamol
    /// does, so the order plan has an order.
    let prescribeParacetamolInLaunch (app: IPage) =
        task {
            do! app |> Launch.showPage "pr"
            do! app |> pickFilter "prescribe-medication" "paracetamol"
            do! app |> prescribeParacetamol
        }


/// Works the Order Plan page.
module OrderPlan =


    open Microsoft.Playwright


    /// The selector of the check boxes of the orders in the plan table, one for each order.
    let rowSelector = "[data-testid=order-plan-table] input[aria-label='Select row']"


    /// The check boxes of the orders in the plan table, one for each order.
    let rowCheckboxes (page: IPage) = page.Locator rowSelector


    /// The check box of the first order in the plan table.
    let firstRowCheckbox (page: IPage) = (page |> rowCheckboxes).First


    /// Returns the number of orders the plan table shows.
    let orderCount (page: IPage) = (page |> rowCheckboxes).CountAsync()


    /// The medication cell of the first order in the plan table; a click on it opens the order in the order dialog.
    let firstMedicationCell (page: IPage) =
        page.Locator("[data-testid=order-plan-table] [role=gridcell][data-field=medication]").First


    /// Opens the first order of the plan table in the order dialog and waits until the client is ready.
    let openFirstOrder (page: IPage) =
        task {
            do! (page |> firstMedicationCell).ClickAsync()
            do! page |> Browser.waitUntilReady
        }


    /// The dose cell of the first order in the plan table, with the text of the dose.
    let firstDoseCell (page: IPage) =
        page.Locator("[data-testid=order-plan-table] [data-testid=plan-cell-dose]").First


    /// Opens the quantity field of the dose cell of the first order, which shows in a popper beside the cell.
    let openDoseField (page: IPage) =
        task {
            do! (page |> firstDoseCell).Locator("[role=button]").ClickAsync()
            do! page.Locator(".MuiPopper-root:visible").WaitForAsync()
        }


    /// The step up button of the quantity field in the popper that is open.
    let cellStepUp (page: IPage) = page.Locator($".MuiPopper-root:visible %s{Ui.stepUp}").First


    /// The text of the button on the Order Plan page that opens the last signed order plan.
    let lastSignedButton = "Open the last signed order plan"


    /// Prescribes the paracetamol order, as Prescribe.prescribeParacetamol does, and checks it in the plan table.
    let prescribeAndCheck (page: IPage) =
        task {
            do! page |> Prescribe.prescribeParacetamol
            do! (page |> firstRowCheckbox).CheckAsync()
            do! page |> Browser.waitUntilReady
        }


    /// Clicks Delete above the plan table, which asks to confirm the removal of the checked orders.
    let delete (page: IPage) = page |> Ui.clickPageButton "delete"


    /// Confirms the removal in the dialog that Delete opened.
    let confirmDelete (page: IPage) =
        task {
            do! (page |> Ui.dialog).GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "delete")).ClickAsync()
        }


    /// Deletes every order of the plan table, if it has any, and waits until the client is ready.
    let deleteAll (page: IPage) =
        task {
            let! orders = page |> orderCount

            if orders > 0 then
                for i in 0 .. orders - 1 do
                    do! (page |> rowCheckboxes).Nth(i).CheckAsync()

                do! page |> delete
                do! page |> confirmDelete
                do! page |> Browser.waitUntilReady
        }


    /// Counts in window.tableRenders how often React renders the plan table. React calls the hook of its developer
    /// tools after every commit; the script visits the components of the commit and skips the parts React left as they
    /// were. Flag 1 marks a component that rendered.
    let countRendersScript =
        """
        window.tableRenders = 0;
        const nameOf = t => t && (t.name || (t.render && t.render.name) || nameOf(t.type));
        const visit = fiber => {
            if ((fiber.flags & 1) && nameOf(fiber.type) === 'GridVirtualScroller') window.tableRenders++;
            if (fiber.alternate && fiber.alternate.child === fiber.child) return;
            for (let child = fiber.child; child; child = child.sibling) visit(child);
        };
        window.__REACT_DEVTOOLS_GLOBAL_HOOK__ = {
            renderers: new Map(), supportsFiber: true, isDisabled: false, inject: () => 1,
            onScheduleFiberRoot() {}, onCommitFiberUnmount() {}, onPostCommitFiberRoot() {},
            onCommitFiberRoot: (_, root) => visit(root.current)
        };
        """


    /// Counts the renders of the plan table in every page the context opens from now on.
    let countRenders (ctx: IBrowserContext) =
        task {
            let! _ = ctx.AddInitScriptAsync countRendersScript
            ()
        }


    /// Waits until the plan table has not rendered for half a second, and returns how often it rendered since the page
    /// loaded. The context counts the renders, see countRenders. An answer that the table waits for, such as the totals
    /// of the checked orders, can land after the client is ready.
    let renders (page: IPage) =
        task {
            let steady =
                """
                () => {
                    const last = window.lastRenders;
                    if (!last || last.count !== window.tableRenders) {
                        window.lastRenders = { count: window.tableRenders, at: performance.now() };
                        return false;
                    }
                    return performance.now() - last.at > 500;
                }
                """

            let! _ = page.EvaluateAsync "() => { window.lastRenders = undefined; }"
            let! _ = page.WaitForFunctionAsync steady
            return! page.EvaluateAsync<int> "() => window.tableRenders"
        }


/// Works the slots of the Nutrition page.
module Nutrition =


    open Microsoft.Playwright


    /// The button that folds out the TPN Protein section, or that starts its slot.
    let tpnProtein = "TPN Protein"


    /// Starts the TPN Protein slot of the Nutrition page and narrows it to the composition on day 1, so the slot shows
    /// the fields of its order, and waits until the client is ready. The first TPN Protein button folds out the
    /// section, the last starts the slot.
    let startComposition composition (page: IPage) =
        task {
            do! (page |> Ui.pageButton tpnProtein).First.ClickAsync()
            do! (page |> Ui.pageButton tpnProtein).Last.ClickAsync()
            do! page |> Browser.waitUntilReady
            do! page |> Ui.pick (page |> Ui.pageField "Composition") composition
            do! page |> Browser.waitUntilReady
            do! page |> Ui.pick (page |> Ui.pageField "Dose type") "dag 1"
            do! page |> Browser.waitUntilReady
        }


    /// Opens the Nutrition page and starts the TPN Protein slot with the composition Samenstelling D on day 1.
    let startProteinSlot (page: IPage) =
        task {
            do! page |> Browser.openClient (Browser.patientRoute "nu")
            do! page |> startComposition "Samenstelling D"
        }


    /// The first step up button on the page that takes a click.
    let firstStepUp (page: IPage) = page.Locator(Part.selector Part.Page).Locator(Ui.stepUp).First


/// Works the signature of the order plan and the session menu in the tab of a launch.
module Signing =


    open System
    open Microsoft.Playwright


    /// The PIN of every stub prescriber.
    let stubPin = "1234"


    /// Returns a patient id that no other test launches, so the signed order plans of tests do not meet.
    let newPatientId () = $"""sign-%s{Guid.NewGuid().ToString("N")}"""


    /// The sign dialog, found by its title.
    let dialog (page: IPage) =
        page.GetByRole(AriaRole.Dialog, PageGetByRoleOptions(Name = "Sign the order plan"))


    /// Clicks Sign above the order plan table, which asks the server for a challenge.
    let sign (page: IPage) = task { do! page.GetByTestId("order-plan-sign").ClickAsync() }


    /// The selector of the PIN field of the sign dialog.
    let pinField = "#sign-dialog-pin"


    /// Enters the stub PIN in the sign dialog, once the dialog asks for it.
    let enterPin (page: IPage) = task { do! page.Locator(pinField).FillAsync stubPin }


    /// Clicks Cancel in the sign dialog, which ends the signature.
    let cancel (page: IPage) =
        task {
            let button =
                (page |> dialog).GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "Cancel", Exact = true))

            do! button.ClickAsync()
        }


    /// Clicks Sign in the sign dialog, which submits the signature.
    let submit (page: IPage) =
        task {
            let button =
                (page |> dialog).GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "Sign", Exact = true))

            do! button.ClickAsync()
        }


    /// Waits until the sign dialog has closed.
    let waitUntilClosed (page: IPage) =
        task { do! (page |> dialog).WaitForAsync(LocatorWaitForOptions(State = WaitForSelectorState.Hidden)) }


    /// Signs the order plan with the stub PIN and waits until the dialog has closed and the client is ready.
    let signPlan (page: IPage) =
        task {
            do! page |> sign
            do! page |> enterPin
            do! page |> submit
            do! page |> waitUntilClosed
            do! page |> Browser.waitUntilReady
        }


    /// The selector of the button that opens the session menu, the only menu button of the title bar.
    let sessionMenuButton = $"""%s{Part.selector Part.TitleBar} button[aria-haspopup=menu]"""


    /// Clicks the close item of the session menu. With unsigned work the client asks to confirm the close first;
    /// without, the close goes out at once.
    let closeSession (page: IPage) =
        task {
            do! page.Locator(sessionMenuButton).ClickAsync()
            do! page.GetByTestId(Launch.sessionClose).ClickAsync()
        }


/// Works the pharmacy dialog of the Order Plan page.
module Pharmacy =


    open Microsoft.Playwright


    /// The names of the two sets of documents, as their buttons in the dialog show them.
    let nicu = "NICU: Werkbrief and VTGM"
    let picu = "PICU: TPN letter"


    /// The dialog, found by the start of its title.
    let dialog (page: IPage) =
        page.GetByRole(AriaRole.Dialog, PageGetByRoleOptions(Name = "Send to the pharmacy"))


    /// The button above the order plan table that opens the dialog.
    let openButton (page: IPage) = page.GetByTestId "order-plan-pharmacy"


    /// The button of the dialog that sends the documents.
    let sendButton (page: IPage) = page.GetByTestId "pharmacy-send"


    /// The frame with the PDF on screen.
    let pdfFrame (page: IPage) = page.GetByTestId "pharmacy-pdf"


    /// Launches the ICK toddler of the stub launch page as prescriber and prescribes the TPN Samenstelling C on day 1,
    /// which completes by itself. Returns the tab on the Order Plan page. The patients with an id of their own are too
    /// heavy for a composition of the PICU letter. The server keeps the signed order plan of the toddler, so the orders
    /// that an earlier test signed are deleted first, and the order plan has the TPN alone.
    let launchWithTpn (ctx: IBrowserContext) =
        task {
            let pickToddler (form: IPage) =
                form.Locator("input[name=patient][value='ick-toddler']").CheckAsync()
            let! app = ctx |> Launch.launchWith pickToddler "prescriber"
            do! app |> Launch.showPage "op"
            do! app |> OrderPlan.deleteAll
            do! app |> Launch.showPage "nu"
            do! app |> Nutrition.startComposition "Samenstelling C"
            do! app.GetByRole(AriaRole.Button, PageGetByRoleOptions(Name = "prescribe")).Last.ClickAsync()
            do! app |> Browser.waitUntilReady
            do! app |> Launch.showPage "op"
            return app
        }


    /// Opens the dialog.
    let openDialog (page: IPage) = task { do! (page |> openButton).ClickAsync() }


    /// Clicks the button of the set, which makes its documents.
    let choose (set: string) (page: IPage) =
        task {
            let button =
                (page |> dialog).GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = set, Exact = true))

            do! button.ClickAsync()
        }


    /// Clicks the send button of the dialog.
    let send (page: IPage) = task { do! (page |> sendButton).ClickAsync() }


    /// Clicks the button of the dialog that closes it.
    let close (page: IPage) = task { do! page.GetByTestId("pharmacy-close").ClickAsync() }


    /// Waits until the dialog shows the text.
    let waitForText (text: string) (page: IPage) =
        task { do! (page |> dialog).GetByText(text).First.WaitForAsync() }


    /// Returns the first bytes of the PDF in the frame as text. Headless Chromium has no viewer for a PDF, so a test
    /// reads the file behind the frame.
    let pdfStart (page: IPage) =
        task {
            do! (page |> pdfFrame).WaitForAsync()

            return!
                (page |> pdfFrame)
                    .EvaluateAsync<string>("async f => (await (await fetch(f.src)).text()).substring(0, 5)")
        }


/// Works the question a url change asks and reads what the url left.
module UrlChange =


    open Microsoft.Playwright


    /// The question whether the orders, or the Session, may be left for a newer url. It is found by its Leave button.
    let question (page: IPage) =
        page
            .GetByRole(AriaRole.Dialog)
            .Filter(
                LocatorFilterOptions(
                    Has = page.GetByRole(AriaRole.Button, PageGetByRoleOptions(Name = "Leave", Exact = true))
                )
            )


    /// Answers the question with Leave, which starts over on the newer url.
    let leave (page: IPage) =
        task {
            do!
                (page |> question)
                    .GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "Leave", Exact = true))
                    .ClickAsync()
        }


    /// Answers the question with Cancel, which puts the url the client shows back in the address bar.
    let stay (page: IPage) =
        task {
            do!
                (page |> question)
                    .GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "Cancel", Exact = true))
                    .ClickAsync()
        }


    /// Changes the url of the tab to the hash route, in English, without waiting for the client.
    let go route (page: IPage) =
        task {
            let! _ = page.GotoAsync(Browser.clientUrl route)
            ()
        }


    /// Changes the url of the tab to the hash route as the route gives it, without a language added, and waits until
    /// the client has handled the url change and is ready.
    let apply route (page: IPage) =
        task {
            let! n = page |> Browser.lastStep
            let! _ = page.GotoAsync(Browser.routeUrl route)
            do! page |> Browser.waitForTrailLineSince "Shell UrlChanged" n
            do! page |> Browser.waitUntilReady
        }


    /// Returns the hash route of a client address. The client writes a url it puts back as /patient/?, so the slash
    /// before the question mark is left out.
    let route (address: string) =
        match address.IndexOf '#' with
        | -1 -> ""
        | i -> address.Substring(i + 1).Replace("/?", "?")


    /// Whether a Session is open in the tab: the title bar has the close item of the session menu only then. Waits
    /// until the network is idle first, so a Session that is closing has closed.
    let sessionOpen (page: IPage) =
        task {
            do! page.WaitForLoadStateAsync LoadState.NetworkIdle
            let! n = page.GetByTestId(Launch.sessionClose).CountAsync()
            return n > 0
        }


/// Logs in to the administration of the client.
module Admin =


    open System
    open System.Text
    open System.Text.RegularExpressions
    open Microsoft.Playwright


    /// The administration password the server of the test run has, from GENPRES_PASSWORD. Raises an exception that
    /// says to set it when it is not set.
    let password () =
        match Environment.GetEnvironmentVariable "GENPRES_PASSWORD" with
        | null
        | "" -> invalidOp "GENPRES_PASSWORD is not set: set it for the server and the browser tests"
        | p -> p


    /// The parts of the client on the Settings page, which shows no patient panel.
    let settingsParts = [ Part.Page; Part.TitleBar; Part.SideMenu ]


    /// Returns the button of the title bar with the label, matched in any case, such as login or logout.
    let titleBarButton (label: string) (page: IPage) =
        page.Locator(Part.selector Part.TitleBar).GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = label))


    /// Opens the login dialog through the title bar, enters the password and clicks login.
    let submitPassword (pw: string) (page: IPage) =
        task {
            do! (page |> titleBarButton "login").ClickAsync()
            let dialog = page |> Ui.dialog
            do! dialog.GetByRole(AriaRole.Textbox, LocatorGetByRoleOptions(Name = "Password")).FillAsync pw
            do! dialog.GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "login")).ClickAsync()
        }


    /// Logs in with the password through the title bar and waits until the client is ready.
    let login (page: IPage) =
        task {
            do! page |> submitPassword (password ())
            do! page |> Browser.waitUntilReady
        }


    /// Logs in, shows the Settings page and waits until its list of log files has landed. The page asks the list
    /// once it shows.
    let openSettings (page: IPage) =
        task {
            do! page |> login
            do! page |> Ui.showPage "Settings"
            do! page |> Browser.waitForTrailLine "Admin Landed LogFiles"
            do! page |> Browser.waitUntilReady
        }


    /// The rows of the table of resource files on the Settings page.
    let resourceFileRows (page: IPage) = page.GetByTestId("resource-files").Locator "tbody tr"


    /// Picks a file with this name in the file input of the Settings page, which has one file input.
    let pickResourceFile name (page: IPage) =
        task {
            let file = FilePayload(Name = name, MimeType = "text/plain", Buffer = "content"B)
            do! page.Locator("input[type=file]").SetInputFilesAsync file
        }


    /// The rows of the table of log files on the Settings page, the newest first.
    let logFileRows (page: IPage) = page.GetByTestId("log-files").Locator "tbody tr"


    /// Clicks the refresh button of the log files on the Settings page, which lists the log files again.
    let refreshLogFiles (page: IPage) = task { do! page.GetByTitle("Refresh").ClickAsync() }


    /// Sends every later listing of the log files with a token the server does not know, as when the token of the
    /// login has expired. The server answers such a listing with the error "Invalid token".
    let expireToken (page: IPage) =
        task {
            let handler (route: IRoute) =
                let body =
                    Regex.Replace(
                        route.Request.PostData,
                        "\"ListLogFiles\": ?\"[^\"]*\"",
                        "\"ListLogFiles\": \"expired\""
                    )

                route.FallbackAsync(RouteFallbackOptions(PostData = Encoding.UTF8.GetBytes body))

            let! _ = page.RouteAsync(Api.pattern "processAdmin", handler)
            ()
        }


    /// Answers every later resource reload in the browser with the answer of a successful reload, and hands the other
    /// admin requests to the routes set before. A reload on the server makes every request of the tests that run
    /// beside it wait until it ends, so no test reloads the server that all tests share.
    let answerReloads (page: IPage) =
        task {
            let handler (route: IRoute) =
                if route.Request.PostData.Contains "\"ReloadResources\"" then
                    route.FulfillAsync(
                        RouteFulfillOptions(
                            Status = 200,
                            ContentType = "application/json; charset=utf-8",
                            Body = """{"Ok":"ResourcesReloaded"}"""
                        )
                    )
                else
                    route.FallbackAsync()

            let! _ = page.RouteAsync(Api.pattern "processAdmin", handler)
            ()
        }


    /// Logs in and shows the Settings page as openSettings does, with every later resource reload answered in the
    /// browser as answerReloads does.
    let openSettingsForReload (page: IPage) =
        task {
            do! page |> answerReloads
            do! page |> openSettings
        }
