namespace Informedica.GenPRES.Browser.Tests


/// The signing suite: the signature of the order plan in a launched Session, and the end of the Session. Every test
/// launches as a stub prescriber, so the tests run one after another in the group of the launches.
module SigningTests =


    open System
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


    /// Clicks Refresh from the EHR in the patient panel, which reads the EHR again.
    let refresh (page: IPage) =
        task {
            let panel = page.Locator(Part.selector Part.PatientPanel)

            do! panel.GetByRole(AriaRole.Button, LocatorGetByRoleOptions(Name = "Refresh from the EHR")).ClickAsync()
        }


    let cases =
        [
            {
                Name = "a patient refresh"
                Setup = Ui.openPatientPanel
                ApiMethod = "processSession"
                Act = refresh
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

                                do!
                                    Browser.withContext (fun other ->
                                        task {
                                            let! b = other |> Launch.launchPatient "prescriber-b" patientId
                                            do! b |> Prescribe.prescribeParacetamolInLaunch
                                            do! b |> Signing.signPlan
                                        }
                                    )

                                do! app |> Ui.openPatientPanel
                                do! app |> Ui.pickWeight "33"
                                do! app |> Browser.waitUntilReady
                                let button = app.GetByRole(AriaRole.Button, PageGetByRoleOptions(Name = openNewest))
                                do! button.WaitForAsync()
                                let pending = app |> Api.pending
                                let! load = app |> Api.hold "processFormulary"
                                do! app |> Ui.pickWeight "34"
                                do! pending |> Api.waitUntilHeld "processFormulary" load
                                let! held = app |> Browser.disabledParts
                                let! disabledWhileHeld = button.IsDisabledAsync()
                                load.Release()
                                do! app |> Browser.waitUntilReady
                                let! disabledAfter = button.IsDisabledAsync()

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

                                do!
                                    Browser.withContext (fun other ->
                                        task {
                                            let! _ =
                                                other |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                            ()
                                        }
                                    )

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


    [<Tests>]
    let tests = testList "Signing" [ requests; session ]
