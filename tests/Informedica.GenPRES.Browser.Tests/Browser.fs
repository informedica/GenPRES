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
    open System.Threading
    open System.Threading.Tasks
    open Microsoft.Playwright


    /// The address of the running client.
    let baseUrl () =
        Environment.GetEnvironmentVariable "GENPRES_BROWSER_URL"
        |> Option.ofObj
        |> Option.defaultValue "http://localhost:5173"


    /// Returns the address of the client at a hash route, in English.
    let clientUrl (route: string) =
        let sep = if route.Contains "?" then "&" else "?"
        $"%s{baseUrl ()}/#%s{route}%s{sep}lan=en"


    /// Whether the browser runs without a window; GENPRES_BROWSER_HEADED set to any value shows the window.
    let headless () =
        Environment.GetEnvironmentVariable "GENPRES_BROWSER_HEADED" |> isNull


    /// The single browser of the test run, started when a test first asks for it.
    let browser =
        lazy
            (task {
                let! pw = Playwright.CreateAsync()
                return! pw.Chromium.LaunchAsync(BrowserTypeLaunchOptions(Headless = headless ()))
             }
             |> Async.AwaitTask
             |> Async.RunSynchronously)


    // The number of browser contexts opened so far, which gives the client address of the next context.
    let private contexts = ref 0


    /// Runs f on a new browser context and closes the context afterwards, also when f fails. No test shares
    /// cookies or storage with another test, so the tests can run in parallel. The console errors and the page
    /// errors of the context go to the test output, marked with the client address of the context.
    let withContext (f: IBrowserContext -> Task<'T>) =
        task {
            // The server limits the requests per client address, and every test runs on this machine. Each context
            // therefore sends an address of its own as X-Forwarded-For, which the server reads from a proxy on the
            // local machine, so each test has the request budget of one user.
            let n = Interlocked.Increment(&contexts.contents)
            let address = $"10.98.%i{n / 250}.%i{n % 250 + 1}"
            let headers = Dictionary()
            headers["X-Forwarded-For"] <- address
            let! ctx = browser.Value.NewContextAsync(BrowserNewContextOptions(ExtraHTTPHeaders = headers))
            use _ = ctx

            ctx.Console.Add(fun m ->
                if m.Type = "error" then
                    eprintfn $"[%s{address}] console error: %s{m.Text}"
            )

            ctx.WebError.Add(fun e -> eprintfn $"[%s{address}] page error: %s{e.Error}")
            return! f ctx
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


    /// Waits until the condition holds, and checks it every 50 milliseconds. After 30 seconds, raises a
    /// TimeoutException with the text that describe returns.
    let waitFor (describe: unit -> string) (condition: unit -> bool) =
        task {
            let sw = Stopwatch.StartNew()

            while not (condition ()) do
                if sw.Elapsed > TimeSpan.FromSeconds 30. then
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


/// Holds, fails and counts the requests of one api method.
module Api =


    open System
    open System.Collections.Concurrent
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


    /// Holds every request of the api method until Release.
    let hold apiMethod (page: IPage) =
        task {
            let arrived = TaskCompletionSource()
            let release = TaskCompletionSource()

            let handler (route: IRoute) =
                task {
                    arrived.TrySetResult() |> ignore
                    do! release.Task
                    do! route.ContinueAsync()
                }
                :> Task

            let! _ = page.RouteAsync(pattern apiMethod, handler)

            return
                {
                    Arrived = arrived.Task
                    Release = fun () -> release.TrySetResult() |> ignore
                }
        }


    /// Answers the first n requests of the api method with a server error and lets later requests through.
    let fail n apiMethod (page: IPage) =
        task {
            let failed = ref 0

            let handler (route: IRoute) =
                if Interlocked.Increment(&failed.contents) <= n then
                    route.FulfillAsync(RouteFulfillOptions(Status = 500))
                else
                    route.ContinueAsync()

            let! _ = page.RouteAsync(pattern apiMethod, handler)
            ()
        }


    /// Counts the requests of the api method from now on, and returns a function that gives the count so far.
    let count apiMethod (page: IPage) =
        let n = ref 0

        page.Request.Add(fun r ->
            if r.Url |> methodOf = Some apiMethod then
                Interlocked.Increment(&n.contents) |> ignore
        )

        fun () -> n.Value


    /// Follows the api requests of the page from now on, and returns a function that gives the api methods of the
    /// requests that have no answer yet.
    let pending (page: IPage) =
        let requests = ConcurrentDictionary<IRequest, string>()

        page.Request.Add(fun r -> r.Url |> methodOf |> Option.iter (fun m -> requests[r] <- m))
        page.RequestFinished.Add(fun r -> requests.TryRemove r |> ignore)
        page.RequestFailed.Add(fun r -> requests.TryRemove r |> ignore)

        fun () -> requests.Values |> List.ofSeq


/// Launches a Session through the stub launch page of the server, as the EHR does.
module Launch =


    open Microsoft.Playwright


    /// Opens the stub launch page in the context, picks the identity, presses Launch and returns the tab the launch opens, once the client is ready in it. The identities are those of the stub
    /// directory, such as prescriber, reader and no-pin.
    let launch identity (ctx: IBrowserContext) =
        task {
            let! form = ctx.NewPageAsync()
            let! _ = form.GotoAsync $"%s{Browser.baseUrl ()}/stub/launch"
            do! form.Locator($"input[name=identity][value='%s{identity}']").CheckAsync()

            let! app = form.RunAndWaitForPopupAsync(fun () -> form.Locator("button[type=submit]").ClickAsync())

            do! app |> Browser.waitUntilReady
            return app
        }
