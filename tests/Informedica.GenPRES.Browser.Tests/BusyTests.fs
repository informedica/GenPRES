namespace Informedica.GenPRES.Browser.Tests


/// The busy suite for the workbench pages: each request disables the parts of the client it changes until its
/// answer, and no message is dropped meanwhile.
module BusyTests =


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
                Act = Prescribe.clickPageButton "reset"
                Disabled = Part.all
            }
            {
                Name = "a scenario choice"
                Route = paracetamol
                Setup = Prescribe.narrowParacetamol
                ApiMethod = "processOrderContext"
                Act = Prescribe.clickPageButton "edit"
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
                for case in cases do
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


    [<Tests>]
    let tests = testList "Busy" [ requests ]
