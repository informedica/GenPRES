namespace Informedica.GenPRES.Browser.Tests


/// The tab suite: a Session that the server ends, and a Session that another tab of the same browser took over. Every
/// test launches as a stub prescriber, so the tests run one after another in the group of the launches.
module TabTests =


    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// Launches the patient in the context as prescriber and prescribes paracetamol, so the tab holds one unsigned
    /// order on the Order Plan page.
    let launchWithOrder patientId (ctx: IBrowserContext) =
        task {
            let! app = ctx |> Launch.launchPatient "prescriber" patientId
            do! app |> Prescribe.prescribeParacetamolInLaunch
            return app
        }


    /// Sends a request from the tab, a weight change in the patient panel, so that the tab learns of its ending.
    let sendRequest (page: IPage) =
        task {
            do! page |> Browser.waitUntilReady
            do! page |> Ui.openPatientPanel
            do! page |> Ui.pickWeight "33"
        }


    /// Waits until the gate shows and returns its text.
    let waitForGate (page: IPage) =
        task {
            do! page.Locator(Browser.gateSelector).WaitForAsync()
            let! text = page |> Browser.gateText
            return text |> Option.defaultValue ""
        }


    let ending =
        testList
            "Server ending"
            [
                // The ending rides on the reply of the held filter request: a launch of the same login in another
                // browser profile supersedes the Session before the reply.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a Session the server ends during a filter request clears the patient" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Launch.showPage "pr"
                                let pending = app |> Api.pending
                                let! step = app |> Browser.lastStep
                                let! filter = app |> Api.hold "processOrderContext"
                                do! app |> Prescribe.pickMedication "paracetamol"
                                do! pending |> Api.waitUntilHeld "processOrderContext" filter

                                do!
                                    Browser.withContext (fun other ->
                                        task {
                                            let! _ =
                                                other |> Launch.launchPatient "prescriber" (Signing.newPatientId ())

                                            ()
                                        }
                                    )

                                filter.Release()
                                let! gate = app |> waitForGate
                                do! app |> Browser.waitForTrailLineSince "Session SessionClosed" step
                                let! cleared = app |> Browser.linesWith "SetPatientData no patient" step

                                gate
                                |> Expect.stringContains "the gate says the Session ended" "Your session was ended"
                                cleared |> Expect.isNonEmpty "the ending clears the patient"
                            }
                        )
                }

                // A second launch in the same browser profile takes the Session over; the first tab learns it at its
                // next request.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a Session another tab took over keeps the patient and the order plan" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! old = ctx |> launchWithOrder patientId
                                let! step = old |> Browser.lastStep
                                let! _ = ctx |> Launch.launchPatient "prescriber" patientId
                                do! old |> sendRequest
                                let! gate = old |> waitForGate
                                let! dropped = old |> Browser.linesWith "DropRequests" step
                                let! cleared = old |> Browser.linesWith "SetPatientData no patient" step
                                let! orders = old |> OrderPlan.orderCount

                                gate
                                |> Expect.stringContains "the gate says the tab is inactive" "no longer active"
                                dropped |> Expect.isNonEmpty "the ending drops the requests"
                                cleared |> Expect.isEmpty "the ending keeps the patient"
                                orders |> Expect.equal "the order plan keeps its order" 1
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Tabs" [ ending ]
