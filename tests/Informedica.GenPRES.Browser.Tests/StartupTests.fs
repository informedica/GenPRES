namespace Informedica.GenPRES.Browser.Tests


/// The start-up suite: the gate covers the client until the start-up loads have answered.
module StartupTests =


    open System
    open System.Threading.Tasks
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The address of a page load without a patient and without the disclaimer.
    let noPatient = "/patient?dsc=n"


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
                do! page |> Browser.waitUntilLoaded (startupLoads |> List.filter ((<>) load))
                return! page |> Browser.gateText
            }


    let gate =
        testList
            "Gate"
            [
                for apiMethod, load in startupRequests do
                    testTask $"the gate stays while %s{apiMethod} is held and goes after its answer" {
                        do!
                            Browser.withPage (fun page ->
                                task {
                                    let pending = page |> Api.pending
                                    let! h = page |> Api.hold apiMethod
                                    let! _ = page.GotoAsync(Browser.clientUrl noPatient)
                                    do! h.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)
                                    do! pending |> Api.waitUntilOnly apiMethod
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
                                do! page |> Browser.openClient noPatient
                                let hospital = page.Locator "[data-testid=hospital-menu]"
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
                                let! _ = page.GotoAsync(Browser.clientUrl noPatient)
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
            do! h.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)
            do! pending |> Api.waitUntilOnly "processOrderPlan"
            do! page |> Browser.waitUntilLoaded startupLoads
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
                                // A url with only a page and a language keeps the Session. The client puts such a url
                                // back while a request is out, so it is given once the launch has no request left.
                                do! app.WaitForLoadStateAsync LoadState.NetworkIdle
                                let! _ = app.GotoAsync(Browser.clientUrl "/patient?pag=pr")
                                do! app |> Browser.waitUntilReady
                                do! app |> Prescribe.pickFilter "prescribe-medication" "paracetamol"
                                do! app |> Prescribe.narrowParacetamol
                                do! app |> Prescribe.edit
                                do! app |> Prescribe.chooseDose
                                do! app |> Prescribe.ok
                                do! app |> Prescribe.clickPageButton "prescribe"
                                do! app |> Browser.waitUntilReady
                                let load () = app.ReloadAsync()

                                let! gate = app |> gateWhilePlanHeld load pending

                                gate
                                |> Expect.isSome "the gate shows while the order plan of the Session is held"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Start-up" [ gate; orderPlan ]
