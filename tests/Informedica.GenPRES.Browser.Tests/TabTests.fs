namespace Informedica.GenPRES.Browser.Tests


/// The tab suite: a Session that the server ends, and the hand-over of unsigned orders from an old tab to a new tab of
/// the same browser. Every test launches as a stub prescriber, so the tests run one after another in the group of the
/// launches.
module TabTests =


    open System
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The button of the hand-over offer.
    let takeOver (page: IPage) =
        page.GetByRole(AriaRole.Button, PageGetByRoleOptions(Name = "Take over", Exact = true))


    /// Shows the Order Plan page of a launched tab in English, as a launch opens in the language of the settings, and
    /// waits until the tab offers the orders of another tab.
    let waitForOffer (page: IPage) =
        task {
            do! page |> Launch.showPage "op"
            do! (page |> takeOver).WaitForAsync()
        }


    /// Waits until the plan table shows n orders. On a timeout, raises a TimeoutException with the state of the
    /// client.
    let waitForOrders n (page: IPage) =
        task {
            let script = $"() => document.querySelectorAll(\"%s{OrderPlan.rowSelector}\").length === %i{n}"

            try
                let! _ = page.WaitForFunctionAsync script
                ()
            with :? TimeoutException ->
                let! state = page.EvaluateAsync<string> Browser.stateScript
                return raise (TimeoutException $"the plan table does not show %i{n} orders: %s{state}")
        }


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


    /// Waits until the tab has answered the question of another tab, and returns the hand-over line of that answer.
    let answerToAsking step (page: IPage) =
        task {
            do! page |> Browser.waitForTrailLineSince "CarryOver Received Asking" step
            let! lines = page |> Browser.linesWith "CarryOver Received Asking" step
            return lines |> List.last
        }


    /// Returns what the tab keeps in the browser: the number of Local Storage and Session Storage entries, the
    /// IndexedDB databases, and the stores of the database of the launch keys, as "local,session|databases|stores".
    let storedInBrowser (page: IPage) =
        let script =
            """async () => {
                const names = (await indexedDB.databases()).map(d => d.name).sort();
                const stores = await new Promise((resolve, reject) => {
                    const r = indexedDB.open('genpres');
                    r.onsuccess = () => {
                        const found = Array.from(r.result.objectStoreNames).sort();
                        r.result.close();
                        resolve(found);
                    };
                    r.onerror = () => reject(r.error);
                });
                return `${localStorage.length},${sessionStorage.length}|${names.join(',')}|${stores.join(',')}`;
            }"""

        page.EvaluateAsync<string> script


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

                // A second launch in the same browser profile takes the Session over; the first tab learns it when the
                // second tab asks for its orders, by a check with the server.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a Session another tab took over keeps the patient and the order plan" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! old = ctx |> launchWithOrder patientId
                                let! step = old |> Browser.lastStep
                                let! fresh = ctx |> Launch.launchPatient "prescriber" patientId
                                do! fresh |> waitForOffer
                                let! gate = old |> waitForGate
                                let! tokenChecks = old |> Browser.linesWith "CallCheckToken" step
                                let! dropped = old |> Browser.linesWith "DropRequests" step
                                let! cleared = old |> Browser.linesWith "SetPatientData no patient" step
                                let! orders = old |> OrderPlan.orderCount

                                gate
                                |> Expect.stringContains "the gate says the tab is inactive" "no longer active"
                                tokenChecks |> Expect.isNonEmpty "the old tab checks with the server"
                                dropped |> Expect.isNonEmpty "the ending drops the requests"
                                cleared |> Expect.isEmpty "the ending keeps the patient"
                                orders |> Expect.equal "the order plan keeps its order" 1
                            }
                        )
                }
            ]


    let handOver =
        testList
            "Hand-over"
            [
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a new tab takes the unsigned orders over and the old tab clears its order plan" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! old = ctx |> launchWithOrder patientId
                                let! fresh = ctx |> Launch.launchPatient "prescriber" patientId
                                do! fresh |> waitForOffer
                                let! offer = fresh.GetByText("Another tab holds").InnerTextAsync()
                                do! (fresh |> takeOver).ClickAsync()
                                do! fresh |> Browser.waitForTrailLine "OrderPlan OpenCarried"
                                do! fresh |> Launch.showPage "op"
                                do! fresh |> waitForOrders 1
                                do! old |> Browser.waitForTrailLine "OrderPlan HandedOver"
                                do! old |> waitForOrders 0
                                // The question of the new tab made the old tab check with the server.
                                let! gate = old |> waitForGate

                                offer |> Expect.stringContains "the offer counts the order" "(orders: 1)"
                                gate |> Expect.stringContains "the old tab is inactive" "no longer active"
                            }
                        )
                }

                // The old tab changes the weight after its order, so the carried order was calculated on other
                // patient data than those of the new tab.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "carried orders are calculated again on the patient data of the new tab" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! old = ctx |> launchWithOrder patientId
                                do! old |> sendRequest
                                do! old |> Browser.waitUntilReady
                                let! oldWeight = old |> Ui.shownWeight
                                let! fresh = ctx |> Launch.launchPatient "prescriber" patientId
                                do! fresh |> waitForOffer
                                let! step = fresh |> Browser.lastStep
                                do! (fresh |> takeOver).ClickAsync()
                                do! fresh |> Browser.waitForTrailLineSince "CarryOver CarriedOpened" step
                                let! follows = fresh |> Browser.linesWith "CallPlan UpdatePatientData" step
                                do! fresh |> Ui.openPatientPanel
                                let! freshWeight = fresh |> Ui.shownWeight

                                freshWeight |> Expect.notEqual "the tabs have different weights" oldWeight
                                follows |> Expect.isNonEmpty "the new tab calculates the carried order again"
                            }
                        )
                }

                // The new tab launches with the identity and the patient id that newPatient gives for the patient id
                // of the old tab.
                let noOffer name identity (newPatient: string -> string) =
                    testSequencedGroup Launch.prescriberGroup
                    <| testTask $"no offer when %s{name}" {
                        do!
                            Browser.withContext (fun ctx ->
                                task {
                                    let patientId = Signing.newPatientId ()
                                    let! old = ctx |> launchWithOrder patientId
                                    let! step = old |> Browser.lastStep
                                    let! _ = ctx |> Launch.launchPatient identity (newPatient patientId)
                                    let! answer = old |> answerToAsking step

                                    answer.Contains "Holding" |> Expect.isFalse "the old tab does not answer"
                                }
                            )
                    }

                noOffer "the new tab has another patient" "prescriber" (fun _ -> Signing.newPatientId ())
                noOffer "the new tab has another user" "prescriber-b" id

                testSequencedGroup Launch.prescriberGroup
                <| testTask "no offer when the old tab holds no unsigned orders" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! old = ctx |> Launch.launchPatient "prescriber" patientId
                                let! step = old |> Browser.lastStep
                                let! _ = ctx |> Launch.launchPatient "prescriber" patientId
                                let! answer = old |> answerToAsking step

                                answer.Contains "Holding" |> Expect.isFalse "the old tab does not answer"
                            }
                        )
                }

                // Tabs of another browser profile do not share the channel, so the old tab never hears the question.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "no offer across browser profiles" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! old = ctx |> launchWithOrder patientId

                                let! gate, heard, answers =
                                    Browser.withContext (fun other ->
                                        task {
                                            let! fresh = other |> Launch.launchPatient "prescriber" patientId
                                            // The question goes out during the launch, so the old tab would hear it
                                            // before it learns from this request that its Session has ended.
                                            do! old |> sendRequest
                                            let! gate = old |> waitForGate
                                            let! heard = old |> Browser.linesWith "CarryOver Received Asking" 0
                                            let! answers = fresh |> Browser.linesWith "CarryOver Received Holding" 0
                                            return gate, heard, answers
                                        }
                                    )

                                heard |> Expect.isEmpty "the old tab hears no question"
                                answers |> Expect.isEmpty "the new tab hears of no orders to take over"
                                gate
                                |> Expect.stringContains "the old tab's Session ended" "Your session was ended"
                            }
                        )
                }

                // The second launch takes the Session over from the first, and its question makes the first new
                // tab check with the server, so only the second new tab can take the orders over.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "of two new tabs only the last, which has the Session, can take the orders over" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! _ = ctx |> launchWithOrder patientId
                                let! first = ctx |> Launch.launchPatient "prescriber" patientId
                                do! first |> waitForOffer
                                let! second = ctx |> Launch.launchPatient "prescriber" patientId
                                do! second |> waitForOffer
                                let! gate = first |> waitForGate
                                do! (second |> takeOver).ClickAsync()
                                do! second |> Launch.showPage "op"
                                do! second |> waitForOrders 1

                                gate |> Expect.stringContains "the first new tab is inactive" "no longer active"
                            }
                        )
                }

                // The new tab closes while the open of the carried orders is held, so the orders never opened there.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a new tab that closes while the carried orders open leaves them to the next new tab" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! _ = ctx |> launchWithOrder patientId
                                let! fresh = ctx |> Launch.launchPatient "prescriber" patientId
                                do! fresh |> waitForOffer
                                let pending = fresh |> Api.pending
                                let! opening = fresh |> Api.hold "processOrderPlan"
                                do! (fresh |> takeOver).ClickAsync()
                                do! pending |> Api.waitUntilHeld "processOrderPlan" opening
                                do! fresh.CloseAsync()
                                opening.Release()
                                let! next = ctx |> Launch.launchPatient "prescriber" patientId
                                do! next |> waitForOffer
                                do! (next |> takeOver).ClickAsync()
                                do! next |> Launch.showPage "op"
                                do! next |> waitForOrders 1
                            }
                        )
                }

                // Nothing of the hand-over is kept in the browser: no Local or Session Storage, and IndexedDB holds
                // only the store of the launch keys.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a hand-over keeps nothing in the browser storage" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let patientId = Signing.newPatientId ()
                                let! old = ctx |> launchWithOrder patientId
                                let! fresh = ctx |> Launch.launchPatient "prescriber" patientId
                                do! fresh |> waitForOffer
                                do! (fresh |> takeOver).ClickAsync()
                                do! old |> Browser.waitForTrailLine "OrderPlan HandedOver"
                                let! inOld = old |> storedInBrowser
                                let! inFresh = fresh |> storedInBrowser

                                inOld |> Expect.equal "the old tab" "0,0|genpres|keys"
                                inFresh |> Expect.equal "the new tab" "0,0|genpres|keys"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Tabs" [ ending; handOver ]
