namespace Informedica.GenPRES.Browser.Tests


/// The signing suite: the signature of the order plan in a launched Session, and the end of the Session. Every test
/// launches as a stub prescriber, so the tests run one after another in the group of the launches.
module SigningTests =


    open System
    open System.Text.Json
    open System.Threading.Tasks
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// A Session request of the signing suite and how a test brings it about.
    type Case =
        {
            /// What the user does, as the test name says it.
            Name: string
            /// Brings the launch to the state the action starts from, after the client is ready.
            Setup: IPage -> Task<unit>
            /// The api method of the request the action makes.
            ApiMethod: string
            /// Makes the request.
            Act: IPage -> Task<unit>
        }


    let cases =
        [
            {
                Name = "a patient refresh"
                Setup = Ui.openPatientPanel
                ApiMethod = "processSession"
                Act = Ui.refreshFromEhr
            }
            {
                Name = "a signature"
                Setup =
                    fun app ->
                        task {
                            do! app |> Prescribe.prescribeParacetamolInLaunch
                            do! app |> Signing.sign
                            do! app |> Signing.enterPin
                        }
                ApiMethod = "processSigning"
                Act = Signing.submit
            }
        ]


    let requests =
        testList
            "Requests"
            [
                for case in cases do
                    testSequencedGroup Launch.prescriberGroup
                    <| testTask $"%s{case.Name} disables every part until its answer" {
                        do!
                            Browser.withContext (fun ctx ->
                                task {
                                    let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                    do! app |> Launch.showPage "op"
                                    let pending = app |> Api.pending
                                    do! case.Setup app

                                    let! outcome =
                                        app |> Busy.whileHeld case.ApiMethod (fun () -> case.Act app) pending

                                    outcome.WhileHeld
                                    |> Expect.equal "every part is disabled while the request is held" Part.all

                                    outcome.Dropped |> Expect.isEmpty "no message is dropped"
                                }
                            )
                    }

                // A signature is under way from the sign click until it is answered or cancelled, so the parts stay
                // disabled while the dialog asks for the PIN.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a sign click disables every part until the signature is cancelled" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                let pending = app |> Api.pending
                                let! challenge = app |> Api.hold "processSigning"
                                do! app |> Signing.sign
                                do! pending |> Api.waitUntilHeld "processSigning" challenge
                                let! held = app |> Browser.disabledParts
                                challenge.Release()
                                do! app.Locator(Signing.pinField).WaitForAsync()
                                let! asking = app |> Browser.disabledParts
                                do! app |> Signing.cancel
                                do! app |> Browser.waitUntilReady

                                held
                                |> Expect.equal "every part is disabled while the challenge is held" Part.all
                                asking
                                |> Expect.equal "every part stays disabled while the PIN is asked" Part.all
                            }
                        )
                }
            ]


    /// The text of the button of the newer-version bar on the Order Plan page.
    let openNewest = "Open the newest version"


    /// The button of the newer-version bar on the Order Plan page.
    let openNewestButton (page: IPage) =
        page.GetByRole(AriaRole.Button, PageGetByRoleOptions(Name = openNewest))


    /// Signs paracetamol for the patient as the second stub prescriber, in a context of its own, so the Sessions of
    /// the first prescriber for that patient hear of a newer version.
    let signAsSecondPrescriber patientId =
        Browser.withContext (fun other ->
            task {
                let! b = other |> Launch.launchPatient "prescriber-b" patientId
                do! b |> Prescribe.prescribeParacetamolInLaunch
                do! b |> Signing.signPlan
            }
        )


    /// Launches the first stub prescriber again, for another patient, in a context of its own. The server then ends
    /// the open Session of that login, and tells it on the next reply to that Session.
    let supersede () =
        Browser.withContext (fun other ->
            task {
                let! _ = other |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                ()
            }
        )


    /// Whether the button that opens the session menu, and with it the close item, lies in inert content.
    let closeWaits (page: IPage) =
        page.EvaluateAsync<bool>(Browser.inertExpression Signing.sessionMenuButton)


    let session =
        testList
            "Session"
            [
                // A second prescriber signs the same patient, so the next reply in the first Session tells of a newer
                // version. A page load disables only its own page, so the Order Plan page with the bar stays enabled
                // while the title bar waits for the load.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "the newer-version button waits with the title bar while a page load is out" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! app = ctx |> Launch.launchPatient "prescriber" patientId
                                do! app |> Launch.showPage "op"

                                do! signAsSecondPrescriber patientId

                                do! app |> Ui.openPatientPanel
                                do! app |> Ui.pickWeight "33"
                                do! app |> Browser.waitUntilReady
                                let button = app |> openNewestButton
                                do! button.WaitForAsync()
                                let pending = app |> Api.pending
                                let! load = app |> Api.hold "processFormulary"
                                do! app |> Ui.pickWeight "34"
                                do! pending |> Api.waitUntilHeld "processFormulary" load
                                let! held = app |> Browser.disabledParts
                                let! disabledWhileHeld = button.IsDisabledAsync()
                                load.Release()
                                do! app |> Browser.waitUntilReady
                                let! disabledAfter = button |> Ui.disabledOnceEnabled

                                held
                                |> Expect.equal
                                    "the page load disables all but the Order Plan page"
                                    [ Part.TitleBar; Part.SideMenu; Part.PatientPanel ]

                                disabledWhileHeld |> Expect.isTrue "the button waits while the page load is out"
                                disabledAfter |> Expect.isFalse "the button takes a click after the answer"
                            }
                        )
                }

                testSequencedGroup Launch.prescriberGroup
                <| testTask "the close item waits from the sign click until the signature's answer" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                let pending = app |> Api.pending

                                let! challenge = app |> Api.hold "processSigning"
                                do! app |> Signing.sign
                                do! pending |> Api.waitUntilHeld "processSigning" challenge
                                let! waitsForChallenge = app |> closeWaits
                                challenge.Release()
                                do! app |> Signing.enterPin
                                do! app.UnrouteAsync(Api.pattern "processSigning")

                                let! submission = app |> Api.hold "processSigning"
                                do! app |> Signing.submit
                                do! pending |> Api.waitUntilHeld "processSigning" submission
                                let! waitsForSubmission = app |> closeWaits
                                submission.Release()

                                do! app |> Signing.waitUntilClosed

                                do! app |> Browser.waitUntilReady
                                let! waitsAfter = app |> closeWaits
                                let! step = app |> Browser.lastStep
                                do! app |> Signing.closeSession
                                do! app |> Browser.waitForTrailLine "Session SessionClosed"
                                let! closed = app |> Browser.linesWith "Session SessionClosed" step

                                waitsForChallenge |> Expect.isTrue "the close item waits for the challenge"
                                waitsForSubmission |> Expect.isTrue "the close item waits for the submission"
                                waitsAfter |> Expect.isFalse "the close item takes a click after the answer"

                                closed
                                |> List.length
                                |> Expect.equal "the close after the answer closes the Session" 1
                            }
                        )
                }

                // The ending rides on the reply of a page load that is out during the submission: the formulary load
                // after the prescription disables only its own page, so the order plan can be signed meanwhile. A
                // second launch of the same login ends the Session before the load's reply.
                testSequencedGroup Launch.prescriberGroup
                <| testTask
                    "a Session the server ends during a submission keeps the dialog, tells the outcome, then the gate" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Launch.showPage "pr"
                                let pending = app |> Api.pending
                                do! app |> Prescribe.pickFilter "prescribe-medication" "paracetamol"
                                do! app |> Prescribe.orderParacetamol
                                let! load = app |> Api.hold "processFormulary"
                                do! app |> Prescribe.prescribe
                                do! pending |> Api.waitUntilHeld "processFormulary" load
                                do! app |> Signing.sign
                                do! app |> Signing.enterPin
                                let! submission = app |> Api.hold "processSigning"
                                do! app |> Signing.submit
                                do! submission.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)

                                do! supersede ()

                                load.Release()
                                // The close the ending sends is answered after the ending has rendered.
                                do! app |> Browser.waitForTrailLine "Session SessionClosed"
                                // The PIN field is disabled only while the dialog shows the submission out; a dialog
                                // that closes shows it enabled while it fades.
                                let! submittingAfterEnding =
                                    app.EvaluateAsync<bool>(
                                        $"document.querySelector('%s{Signing.pinField}')?.disabled === true"
                                    )

                                let! gateAfterEnding = app |> Browser.gateText

                                submittingAfterEnding
                                |> Expect.isTrue "the sign dialog stays with the submission out"

                                gateAfterEnding |> Expect.isNone "the gate waits for the submission's answer"
                                submission.Release()
                                do! (app |> Ui.snackbar).WaitForAsync()
                                let! alert = (app |> Ui.snackbar).InnerTextAsync()
                                do! app.Locator(Browser.gateSelector).WaitForAsync()
                                let! gate = app |> Browser.gateText

                                alert
                                |> Expect.stringContains "the outcome is told" "There is no session to sign in"

                                gate
                                |> Option.defaultValue ""
                                |> Expect.stringContains "the gate says the Session ended" "Your session was ended"
                            }
                        )
                }
            ]


    /// Waits until the snackbar tells an alert that holds the text, and returns the text of the alert. When no such
    /// alert shows, fails the test with the text the snackbar shows instead.
    let alertWith (text: string) (page: IPage) =
        task {
            let alert = (page |> Ui.snackbar).Filter(LocatorFilterOptions(HasText = text))

            try
                do! alert.WaitForAsync()
                return! alert.InnerTextAsync()
            with :? TimeoutException ->
                let! shown = (page |> Ui.snackbar).AllInnerTextsAsync()
                let! state = page.EvaluateAsync<string> Browser.stateScript
                return failtest $"no alert holds '%s{text}'; the snackbar shows %A{List.ofSeq shown}; %s{state}"
        }


    /// The ids of the three fields of the enrolment form on the session gate.
    let enrolmentFields =
        [
            "#session-enrolment-code"
            "#session-enrolment-pin"
            "#session-enrolment-repeat"
        ]


    /// Returns the values of the fields of the enrolment form, in the order of enrolmentFields.
    let enrolmentValues (page: IPage) =
        task {
            let! values =
                enrolmentFields
                |> List.map (fun f -> page.Locator(f).InputValueAsync())
                |> Task.WhenAll
            return List.ofArray values
        }


    /// Returns the Session token a request body carries as the raw JSON of its Opened field, or None for a request
    /// without a token. A request body is an array with a request whose Opened field holds the token, or null.
    let openedOf (body: string) =
        use doc = JsonDocument.Parse body
        let request = doc.RootElement[0]

        match request.TryGetProperty "Opened" with
        | true, opened when opened.ValueKind <> JsonValueKind.Null -> Some(opened.GetRawText())
        | _ -> None


    /// Picks paracetamol on the Prescribe page in the tab of a launch, so the workbench holds a medication, and shows
    /// the Order Plan page.
    let seedWorkbench (app: IPage) =
        task {
            do! app |> Ui.showPage "Prescribe"
            do! app |> Prescribe.pickFilter "prescribe-medication" "paracetamol"
            do! app |> Ui.showPage "Order Plan"
        }


    let wiring =
        testList
            "Wiring"
            [
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a close that does not reach the server says so, and the Session stays open" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Launch.showPage "op"
                                do! app |> Api.fail 1 "processSession"
                                do! app |> Signing.closeSession
                                let! alert = app |> alertWith "could not be closed"
                                let! sessionOpen = app |> UrlChange.sessionOpen
                                let! gate = app |> Browser.gateText

                                alert
                                |> Expect.stringContains
                                    "the snackbar says the session could not be closed"
                                    "The session could not be closed. Try again."

                                sessionOpen |> Expect.isTrue "the Session stays open"
                                gate |> Expect.isNone "the gate does not show"
                            }
                        )
                }

                // The PIN never reaches the server, so any well-formed confirmation code serves. The gate shows
                // before a page of the client, so in the language of the server, Dutch.
                testTask "a PIN that does not reach the server says so, and the form comes back as it was" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchToGate "no-pin"
                                let entered = [ "123456"; "2468"; "2468" ]

                                for field, value in List.zip enrolmentFields entered do
                                    do! app.Locator(field).FillAsync value

                                do! app |> Api.fail 1 "processSession"

                                do!
                                    app
                                        .GetByRole(
                                            AriaRole.Button,
                                            PageGetByRoleOptions(Name = "Pincode instellen", Exact = true)
                                        )
                                        .ClickAsync()

                                let! alert = app |> alertWith "kon niet worden verstuurd"
                                let! values = app |> enrolmentValues
                                let! gate = app |> Browser.gateText

                                alert
                                |> Expect.stringContains
                                    "the snackbar says the PIN could not be sent"
                                    "De pincode kon niet worden verstuurd. Probeer het opnieuw."

                                values |> Expect.equal "the form keeps what was entered" entered

                                gate
                                |> Option.defaultValue ""
                                |> Expect.stringContains
                                    "the gate still asks for a PIN"
                                    "Stel een pincode in om verder te gaan"
                            }
                        )
                }

                // The workbench holds paracetamol while the order plan is signed, so a second evaluation after the
                // signature would show as a workbench request. The patient data the signature returns has no
                // estimates, so it differs from the patient data answered before, and the patient data and the two
                // pages are asked again. The answer equals the patient data the workbench and the plan hold, so
                // they ask nothing.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a signature sends no second evaluation, and a weight edit still recalculates" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                do! app |> seedWorkbench
                                do! app.WaitForLoadStateAsync LoadState.NetworkIdle
                                let! step = app |> Browser.lastStep
                                let workbench = app |> Api.calls "processOrderContext"
                                let plan = app |> Api.calls "processOrderPlan"
                                do! app |> Signing.signPlan
                                do! app.WaitForLoadStateAsync LoadState.NetworkIdle
                                let afterSignature = workbench.Count(), plan.Count()
                                let! signatureLines = app |> Browser.linesSince step
                                do! app |> Ui.openPatientPanel
                                do! app |> Ui.pickWeight "33"
                                do! app |> Browser.waitUntilReady
                                do! app.WaitForLoadStateAsync LoadState.NetworkIdle

                                let trail = signatureLines |> String.concat "\n"

                                let noEvaluation =
                                    $"the signature sends no evaluation and no plan recalculation, trail:\n%s{trail}"

                                afterSignature |> Expect.equal noEvaluation (0, 0)

                                (workbench.Count(), 0)
                                |> Expect.isGreaterThan "the weight edit evaluates the workbench"

                                (plan.Count(), 0)
                                |> Expect.isGreaterThan "the weight edit recalculates the order plan"
                            }
                        )
                }

                // A second prescriber signs the same patient after the first, so the first Session hears of a newer
                // version, its next signature is refused, and it can open the newer version. The snackbar shows one
                // alert at a time, so the notice rides on the first load of the Formulary page, which tells nothing
                // else.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "the signing alerts read: plan signed, newer version, signature refused, version opened" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! app = ctx |> Launch.launchPatient "prescriber" patientId
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                do! app |> Signing.signPlan
                                let! signed = app |> alertWith "was signed by"

                                do! signAsSecondPrescriber patientId

                                do! app |> Ui.showPage "Formulary"
                                let! newer = app |> alertWith "signed a newer version at"
                                do! app |> Ui.showPage "Order Plan"
                                do! app |> Signing.sign
                                let! refused = app |> alertWith "Open the patient again"
                                do! app |> Browser.waitUntilReady

                                do! (app |> openNewestButton).ClickAsync()

                                let! opened = app |> alertWith "is now open"

                                signed
                                |> Expect.stringContains
                                    "the signature tells the version signed"
                                    "Version 1 was signed by"

                                newer
                                |> Expect.stringContains
                                    "the newer version names who signed it"
                                    "Prescriber B signed a newer version at"

                                refused
                                |> Expect.stringContains
                                    "the refusal says to open the patient again"
                                    "signed a newer version at"

                                opened |> Expect.stringContains "the opened version is told" "Version 2 by"
                            }
                        )
                }

                // A second launch of the same login supersedes the Session. The Formulary page is first shown after
                // that, so its first load is the request whose reply tells the ending. Continuing without the launch
                // clears the patient, which loads the Formulary page again.
                testSequencedGroup Launch.prescriberGroup
                <| testTask
                    "a Session ended by a notice on a page landing shows the gate; later pages send no token of it" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Launch.showPage "pr"
                                let formulary = app |> Api.calls "processFormulary"

                                do! supersede ()

                                let! step = app |> Browser.lastStep
                                do! (app |> Ui.menuItem "Formulary").ClickAsync()
                                do! app.Locator(Browser.gateSelector).WaitForAsync()
                                let! gate = app |> Browser.gateText
                                let! landings = app |> Browser.linesWith "Loader Landed Formulary" step
                                let token = formulary.Bodies() |> List.tryHead |> Option.bind openedOf
                                let sentBefore = formulary.Count()

                                do!
                                    app
                                        .GetByRole(
                                            AriaRole.Button,
                                            PageGetByRoleOptions(Name = "Continue without launch", Exact = true)
                                        )
                                        .ClickAsync()

                                do! app |> Browser.waitUntilReady
                                do! app.WaitForLoadStateAsync LoadState.NetworkIdle
                                let later = formulary.Bodies() |> List.skip sentBefore |> List.map openedOf

                                gate
                                |> Option.defaultValue ""
                                |> Expect.stringContains "the gate says the Session ended" "Your session was ended"

                                token |> Expect.isSome "the formulary load went out with the Session's token"
                                landings
                                |> List.filter (fun l -> l.Contains "Ended SupersededByLaunch")
                                |> List.length
                                |> Expect.equal "the formulary load lands with the notice of the ending" 1
                                later |> Expect.isNonEmpty "a later formulary load goes out"

                                later
                                |> List.filter ((=) token)
                                |> Expect.isEmpty "no later page request carries the ended Session's token"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Signing" [ requests; session; wiring ]
