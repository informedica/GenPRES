namespace Informedica.GenPRES.Browser.Tests


/// The start-up suite: the gate covers the client until the start-up loads have answered.
module StartupTests =


    open System
    open System.Threading.Tasks
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// Reads the gate ten times, every 100 milliseconds, and returns its last text when it showed each time, or None.
    let gateOverTime (page: IPage) =
        task {
            let texts = ResizeArray()

            for _ in 1..10 do
                let! text = page |> Browser.gateText
                texts.Add text
                do! Task.Delay 100

            return
                if texts |> Seq.forall Option.isSome then
                    Seq.last texts
                else
                    None
        }


    /// Returns the gate text once the client has handled the answers of the other start-up loads. While Settings is
    /// held the trail records nothing, so then the gate is read over a second instead.
    let gateWhileLoadHeld load (page: IPage) =
        match load with
        | "Settings" -> page |> gateOverTime
        | _ ->
            task {
                do!
                    page
                    |> Browser.waitUntilLoaded (Browser.startupLoads |> List.filter ((<>) load))
                return! page |> Browser.gateText
            }


    let gate =
        testList
            "Gate"
            [
                for apiMethod, load in Browser.startupRequests do
                    testTask $"the gate stays while %s{apiMethod} is held and goes after its answer" {
                        do!
                            Browser.withPage (fun page ->
                                task {
                                    let pending = page |> Api.pending
                                    let! h = page |> Api.hold apiMethod
                                    let! _ = page.GotoAsync(Browser.clientUrl Browser.noPatientRoute)
                                    do! pending |> Api.waitUntilHeld apiMethod h
                                    let! whileHeld = page |> gateWhileLoadHeld load
                                    h.Release()
                                    do! page |> Browser.waitUntilReady

                                    whileHeld |> Expect.isSome $"the gate shows while %s{apiMethod} is held"
                                }
                            )
                    }

                testTask "the hospital menu has its hospitals once the gate has gone" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Browser.noPatientRoute
                                let hospital = page |> Ui.hospitalMenu
                                do! hospital.ClickAsync()
                                let! items = page.GetByRole(AriaRole.Menuitem).AllInnerTextsAsync()

                                items
                                |> Seq.filter (String.IsNullOrWhiteSpace >> not)
                                |> Expect.isNonEmpty "the hospital menu lists hospitals"
                            }
                        )
                }

                testTask "a failed localization load stops the start and the gate names it" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Api.fail 1 "getLocalization"
                                let! _ = page.GotoAsync(Browser.clientUrl Browser.noPatientRoute)
                                let failed = page.Locator(Browser.gateSelector).GetByText "GenPRES could not start"
                                do! failed.WaitForAsync()
                                let! text = page |> Browser.gateText

                                let text = text |> Expect.wantSome "the gate shows"
                                text
                                |> Expect.stringContains "the gate names the translations" "the translations"
                                text |> Expect.stringContains "the gate says to reload" "Reload the page"
                            }
                        )
                }
            ]


    /// Holds the order plan requests, runs load and returns the gate text once the held request is the only one
    /// without an answer and the client has handled the answers of the start-up loads. Releases the request and waits
    /// until the client is ready. The pending requests must be followed from before load.
    let gateWhilePlanHeld (load: unit -> Task<IResponse>) pending (page: IPage) =
        task {
            let! h = page |> Api.hold "processOrderPlan"
            let! _ = load ()
            do! pending |> Api.waitUntilHeld "processOrderPlan" h
            do! page |> Browser.waitUntilLoaded Browser.startupLoads
            let! gate = page |> Browser.gateText
            h.Release()
            do! page |> Browser.waitUntilReady
            return gate
        }


    let orderPlan =
        testList
            "Order plan"
            [
                testTask "a page load with a patient url keeps the gate until the order plan has answered" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                let load () = page.GotoAsync(Browser.clientUrl (Browser.patientRoute "pr"))

                                let! gate = page |> gateWhilePlanHeld load pending

                                gate |> Expect.isSome "the gate shows while the order plan is held"
                            }
                        )
                }

                // The Session keeps the orders on the server, so a reload resumes the Session and asks the order plan
                // with the saved order again.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a resumed Session with a saved order keeps the gate until the order plan has answered" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launch "prescriber"
                                let pending = app |> Api.pending
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                let load () = app.ReloadAsync()

                                let! gate = app |> gateWhilePlanHeld load pending

                                gate
                                |> Expect.isSome "the gate shows while the order plan of the Session is held"
                            }
                        )
                }
            ]


    /// Whether a Loader line of the trail lists every start-up load as loaded.
    let allLoaded line =
        let loaded = line |> Browser.loadedIn
        Browser.startupLoads |> List.forall (fun load -> loaded |> List.contains load)


    /// The error banner above the pages, titled "Server problem" in English. The gate hides the page from the roles a
    /// locator finds, so the banner is found among the hidden elements as well.
    let errorBannerUnderGate (page: IPage) =
        page
            .GetByRole(AriaRole.Alert, PageGetByRoleOptions(IncludeHidden = true))
            .Filter(LocatorFilterOptions(HasText = "Server problem"))


    let wiring =
        testList
            "Wiring"
            [
                for name, route in
                    [
                        "without a patient", Browser.noPatientRoute
                        "with a patient", Browser.patientRoute "pr"
                    ] do
                    testTask $"a page load %s{name} ends the start-up once, after every start-up load has answered" {
                        do!
                            Browser.withPage (fun page ->
                                task {
                                    do! page |> Browser.openClient route
                                    do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                    let! lines = page |> Browser.trailLines
                                    let ended = lines |> Array.filter (fun l -> l.Contains "Shell StartupEnded")
                                    let firstAllLoaded = lines |> Array.tryFind allLoaded |> Option.map Browser.stepNo
                                    let endedAt = ended |> Array.tryHead |> Option.map Browser.stepNo

                                    ended |> Array.length |> Expect.equal "the start-up ends once" 1

                                    let loadedAt =
                                        firstAllLoaded
                                        |> Expect.wantSome "a Loader line lists every start-up load as loaded"

                                    endedAt
                                    |> Expect.wantSome "the start-up ends"
                                    |> fun at -> at > loadedAt
                                    |> Expect.isTrue "the start-up ends after every start-up load has answered"
                                }
                            )
                    }

                testTask "a failed localization load raises no error banner and no snackbar" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Api.fail 1 "getLocalization"
                                let! _ = page.GotoAsync(Browser.clientUrl Browser.noPatientRoute)
                                let failed = page.Locator(Browser.gateSelector).GetByText "GenPRES could not start"
                                do! failed.WaitForAsync()
                                do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                let! banners = (page |> errorBannerUnderGate).CountAsync()
                                let! alerts = (page |> Ui.snackbar).CountAsync()
                                let! gate = page |> Browser.gateText

                                banners |> Expect.equal "no error banner shows" 0
                                alerts |> Expect.equal "no snackbar shows" 0

                                gate
                                |> Option.defaultValue ""
                                |> Expect.stringContains "the gate names the translations" "the translations"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Start-up" [ gate; orderPlan; wiring ]
