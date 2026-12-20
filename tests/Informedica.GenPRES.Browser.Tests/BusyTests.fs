namespace Informedica.GenPRES.Browser.Tests


/// The busy suite: each request disables the parts of the client it changes until its answer, and no message is
/// dropped meanwhile.
module BusyTests =


    open System
    open System.Threading.Tasks
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// A request of the busy suite and how a test brings it about.
    type Case =
        {
            /// What the user does, as the test name says it.
            Name: string
            /// The hash route the test opens the client at.
            Route: string
            /// Brings the client to the state the action starts from, after the client is ready.
            Setup: IPage -> Task<unit>
            /// The api method of the request the action makes.
            ApiMethod: string
            /// Makes the request.
            Act: IPage -> Task<unit>
            /// The parts disabled while the request is held.
            Disabled: Part list
        }


    /// The Prescribe page with paracetamol picked by the url.
    let paracetamol = Browser.patientRoute "pr" + "&med=paracetamol"


    /// Returns the list field of the page shown with the label.
    let pageField label (page: IPage) =
        page.Locator(Part.selector Part.Page).GetByRole(AriaRole.Combobox, LocatorGetByRoleOptions(Name = label))


    /// Picks paracetamol in the medication filter of the Prescribe page.
    let pickParacetamol (page: IPage) =
        page |> Ui.pick (page |> Prescribe.filter "prescribe-medication") "paracetamol"


    let noSetup (_: IPage) = Task.FromResult()


    let cases =
        [
            {
                Name = "a medication pick on the Prescribe page"
                Route = Browser.patientRoute "pr"
                Setup = noSetup
                ApiMethod = "processOrderContext"
                Act = pickParacetamol
                Disabled = Part.all
            }
            {
                Name = "a reset of the Prescribe filters"
                Route = paracetamol
                Setup = noSetup
                ApiMethod = "processOrderContext"
                Act = Ui.clickPageButton "reset"
                Disabled = Part.all
            }
            {
                Name = "a scenario choice"
                Route = paracetamol
                Setup = Prescribe.narrowParacetamol
                ApiMethod = "processOrderContext"
                Act = Ui.clickPageButton "edit"
                Disabled = Part.all
            }
            {
                Name = "a weight change in the patient panel"
                Route = Browser.patientRoute "pr"
                Setup = Ui.openPatientPanel
                ApiMethod = "processOrderContext"
                Act = fun page -> page |> Ui.pick (page |> Ui.patientField "patient-weight" |> Ui.field) "23"
                Disabled = Part.all
            }
            {
                Name = "a medication pick on the Formulary page"
                Route = Browser.patientRoute "fm"
                Setup = noSetup
                ApiMethod = "processFormulary"
                Act = fun page -> page |> Ui.pick (page |> pageField "Medications") "paracetamol"
                Disabled = Part.all
            }
            {
                Name = "a medication pick on the Parenteralia page"
                Route = Browser.patientRoute "pe"
                Setup = noSetup
                ApiMethod = "processParenteralia"
                Act = fun page -> page |> Ui.pick (page |> pageField "Medications") "amfotericine b liposomaal"
                Disabled = Part.all
            }
            // The page loads that follow a filter pick change other pages, so the Prescribe page takes clicks while
            // the menu, the title bar and the panel wait for them.
            {
                Name = "the parenteralia load after a medication pick on the Prescribe page"
                Route = Browser.patientRoute "pr"
                Setup = noSetup
                ApiMethod = "processParenteralia"
                Act = pickParacetamol
                Disabled = [ Part.TitleBar; Part.SideMenu; Part.PatientPanel ]
            }
        ]


    /// Prescribes paracetamol and checks its order in the plan table.
    let prescribedAndChecked (page: IPage) =
        task {
            do! page |> Prescribe.prescribeParacetamol
            do! (page |> OrderPlan.firstRowCheckbox).CheckAsync()
            do! page |> Browser.waitUntilReady
        }


    /// Logs in, shows the Settings page and waits until its list of log files has landed. The page asks the list
    /// once it shows.
    let loggedIn (page: IPage) =
        task {
            do! page |> Admin.login
            do! page |> Ui.showPage "Settings"
            do! page |> Browser.waitForTrailLine "Admin Landed LogFiles"
            do! page |> Browser.waitUntilReady
        }


    /// Clicks the element.
    let click (element: ILocator) = task { do! element.ClickAsync() }


    /// The parts of the client on the Settings page, which shows no patient panel.
    let settingsParts = [ Part.Page; Part.TitleBar; Part.SideMenu ]


    /// The requests of the order plan, nutrition, interactions and settings pages.
    let planPageCases =
        [
            {
                Name = "a prescription"
                Route = paracetamol
                Setup = Prescribe.orderParacetamol
                ApiMethod = "processOrderPlan"
                Act = Prescribe.prescribe
                Disabled = Part.all
            }
            {
                Name = "a row filter on the Order Plan page"
                Route = paracetamol
                Setup = Prescribe.prescribeParacetamol
                ApiMethod = "processOrderPlan"
                Act = fun page -> task { do! (page |> OrderPlan.firstRowCheckbox).CheckAsync() }
                Disabled = Part.all
            }
            {
                Name = "a removal on the Order Plan page"
                Route = paracetamol
                Setup =
                    fun page ->
                        task {
                            do! page |> prescribedAndChecked
                            do! page |> OrderPlan.delete
                        }
                ApiMethod = "processOrderPlan"
                Act = OrderPlan.confirmDelete
                Disabled = Part.all
            }
            // A click on a row opens the order dialog without a request. The dialog of an order in the plan changes
            // a quantity by its step buttons; the client counts the clicks and then sends them to the plan.
            {
                Name = "a step in the order dialog of the Order Plan page"
                Route = paracetamol
                Setup =
                    fun page ->
                        task {
                            do! page |> Prescribe.prescribeParacetamol
                            do! page |> OrderPlan.firstMedicationCell |> click
                            do! page |> Browser.waitUntilReady
                        }
                ApiMethod = "processOrderPlan"
                Act = fun page -> page |> Prescribe.firstStepUp |> click
                Disabled = Part.all
            }
            {
                Name = "a slot start on the Nutrition page"
                Route = Browser.patientRoute "nu"
                // The first button folds out the TPN Protein section, the last starts its slot.
                Setup = fun page -> (page |> Ui.pageButton "TPN Protein").First |> click
                ApiMethod = "processOrderContext"
                Act = fun page -> (page |> Ui.pageButton "TPN Protein").Last |> click
                Disabled = Part.all
            }
            {
                Name = "an interaction check on the Interactions page"
                Route = Browser.patientRoute "ia"
                Setup = fun page -> page |> Ui.pick (page |> pageField "Medication") "acenocoumarol"
                ApiMethod = "processInteraction"
                Act = fun page -> page |> Ui.pick (page |> pageField "Medication") "acetylsalicylzuur"
                Disabled = Part.all
            }
            {
                Name = "a resource reload"
                Route = Browser.patientRoute "pr"
                Setup = loggedIn
                ApiMethod = "processAdmin"
                Act = Ui.clickPageButton "reload resources"
                Disabled = settingsParts
            }
            // The Settings page waits for the requests that a reload starts, such as the workbench request that
            // seeds the workbench again for the patient.
            {
                Name = "the workbench request after a resource reload"
                Route = Browser.patientRoute "pr"
                Setup = loggedIn
                ApiMethod = "processOrderContext"
                Act = Ui.clickPageButton "reload resources"
                Disabled = settingsParts
            }
        ]


    /// Opens the paracetamol scenario in the order dialog, chooses a dose and returns the dose field. The field of
    /// a chosen dose holds one value, so opening its list recalculates the dose.
    let openChosenDose (page: IPage) =
        task {
            do! page |> Browser.openClient paracetamol
            do! page |> Prescribe.narrowParacetamol
            do! page |> Prescribe.edit
            do! page |> Prescribe.chooseDose
            return page |> Prescribe.dialogField "dose (mg)"
        }


    let requests =
        testList
            "Requests"
            [
                for case in cases @ planPageCases do
                    testTask $"%s{case.Name} disables the parts it changes until its answer" {
                        do!
                            Browser.withPage (fun page ->
                                task {
                                    let pending = page |> Api.pending
                                    do! page |> Browser.openClient case.Route
                                    do! case.Setup page
                                    let! outcome =
                                        page |> Busy.whileHeld case.ApiMethod (fun () -> case.Act page) pending

                                    outcome.WhileHeld
                                    |> Expect.equal "the parts are disabled while the request is held" case.Disabled

                                    outcome.Dropped |> Expect.isEmpty "no message is dropped"
                                }
                            )
                    }

                testTask "a recalculation list opened on a chosen dose disables every part until its answer" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                let! dose = page |> openChosenDose

                                let! outcome =
                                    page
                                    |> Busy.whileHeld
                                        "processOrderContext"
                                        (fun () -> task { do! dose.ClickAsync() })
                                        pending

                                outcome.WhileHeld
                                |> Expect.equal "every part is disabled while the recalculation is held" Part.all

                                outcome.Dropped |> Expect.isEmpty "no message is dropped"
                            }
                        )
                }

                testTask "a recalculation list closed without a pick restores the dose chosen" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let! dose = page |> openChosenDose
                                let! chosen = dose.InnerTextAsync()
                                do! dose.ClickAsync()
                                do! page |> Browser.waitUntilReady
                                let! step = page |> Browser.lastStep
                                do! page.Keyboard.PressAsync "Escape"
                                do! page |> Browser.waitUntilReady
                                let! restored = dose.InnerTextAsync()
                                let! lines = page |> Browser.trailLines

                                let restores =
                                    lines
                                    |> Array.filter (fun l ->
                                        Browser.stepNo l > step && l.Contains "OrderContext RestoreField"
                                    )

                                restores
                                |> Expect.isNonEmpty "the list closed without a pick restores the workbench"

                                restored
                                |> Expect.equal "the list closed without a pick shows the dose chosen" chosen
                            }
                        )
                }

                // The panel is disabled while the weight change is out, as the weight case checks. Once the answer
                // has landed, a length change is sent as well, and both values hold.
                testTask "a weight change followed by a length change sends both changes" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Ui.openPatientPanel
                                let weight = page |> Ui.patientField "patient-weight" |> Ui.field
                                let length = page |> Ui.patientField "patient-length" |> Ui.field

                                let! _ =
                                    page
                                    |> Busy.whileHeld
                                        "processOrderContext"
                                        (fun () -> page |> Ui.pick weight "23")
                                        pending

                                let changes = page |> Api.count "processOrderContext"
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pick length "130"
                                do! page |> Browser.waitUntilReady
                                let! dropped = page |> Browser.droppedSince step
                                let! weightText = weight.InnerTextAsync()
                                let! lengthText = length.InnerTextAsync()

                                changes () |> Expect.equal "the length change is sent" 1
                                dropped |> Expect.isEmpty "no message is dropped"
                                weightText |> Expect.equal "the weight change holds" "23"
                                lengthText |> Expect.equal "the length change holds" "130"
                            }
                        )
                }
            ]


    /// The snackbar that tells an alert.
    let snackbar (page: IPage) = page.Locator ".MuiSnackbar-root"


    // The client asks the medication names of the Interactions page at start-up. A failed request is asked again three
    // seconds later, and after three failures the client stops and warns.
    let drugNames =
        testList
            "Drug names"
            [
                testTask "the drug names failing once are asked again and disable only the Interactions page" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                let requests = page |> Api.count "processInteraction"
                                // The hold is set before the failure, so the failure answers the first request and
                                // the hold takes the request asked again.
                                let! h = page |> Api.hold "processInteraction"
                                do! page |> Api.fail 1 "processInteraction"
                                let! _ = page.GotoAsync(Browser.clientUrl (Browser.patientRoute "ia"))
                                do! h.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)
                                do! pending |> Api.waitUntilOnly "processInteraction"
                                let! held = page |> Browser.disabledParts
                                h.Release()
                                do! page |> Browser.waitUntilReady
                                do! page |> Browser.waitUntilLoaded [ "DrugNames" ]
                                let! dropped = page |> Browser.droppedSince 0
                                let! alerts = (page |> snackbar).CountAsync()

                                held
                                |> Expect.equal "only the page waits for the names asked again" [ Part.Page ]

                                dropped |> Expect.isEmpty "no message is dropped"
                                requests () |> Expect.equal "the names are asked twice" 2
                                alerts |> Expect.equal "no alert shows" 0
                            }
                        )
                }

                testTask "the drug names failing three times are not asked again and an alert says so" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let requests = page |> Api.count "processInteraction"
                                // When the server check answers after the failures, the client asks the names again.
                                // The first request is held until the trail shows the server up, so the three
                                // failures come after the check.
                                do! page |> Api.fail 3 "processInteraction"
                                let! h = page |> Api.hold "processInteraction"
                                let! _ = page.GotoAsync(Browser.clientUrl (Browser.patientRoute "ia"))
                                do! page |> Browser.waitForTrailLine "server up"
                                h.Release()
                                do! page |> Browser.waitForTrailLine "Alert DrugNamesNotLoaded"
                                do! page |> Browser.waitUntilReady
                                let! lines = page |> Browser.trailLines
                                let! alert = (page |> snackbar).InnerTextAsync()

                                lines
                                |> Array.filter (fun l -> l.Contains "AskAgainLater DrugNames")
                                |> Array.length
                                |> Expect.equal "the names are asked again after the first two failures only" 2

                                requests () |> Expect.equal "the names are asked three times" 3

                                alert
                                |> Expect.stringContains
                                    "the alert says the names could not be loaded"
                                    "could not be loaded"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Busy" [ requests; drugNames ]
