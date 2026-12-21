namespace Informedica.GenPRES.Browser.Tests


/// The url suite: what a url change does to the patient, the orders and the Session.
module UrlTests =


    open System
    open System.Threading
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// Returns the hash route of a second test patient, a child of 8 years and 26 kg on the ICK department, on the page
    /// with the page code, without the disclaimer.
    let otherPatientRoute pageCode = $"/patient?yrs=8&wgt=26000&dep=ICK&pag=%s{pageCode}&dsc=n"


    /// Prescribes paracetamol for the patient of the url the client shows, so the order plan has unsigned work.
    let prescribeParacetamol (page: IPage) =
        task {
            do! page |> Prescribe.pickFilter "prescribe-medication" "paracetamol"
            do! page |> Prescribe.prescribeParacetamol
        }


    /// What one animation frame showed: whether the patient panel showed the patient of 26 kg, and the number of
    /// orders the order plan table showed.
    [<CLIMutable>]
    type Frame =
        {
            NewPatient: bool
            Orders: int
        }


    /// The script that records, at every animation frame until window.genpresRecording is false, whether the patient
    /// panel shows the weight of 26 kg and how many order rows show, in window.genpresFrames.
    let frameRecorder =
        """rows => {
            window.genpresFrames = [];
            window.genpresRecording = true;
            const record = () => {
                const panel = document.querySelector('[data-testid=patient-panel]')?.innerText ?? '';
                const orders = document.querySelectorAll(rows).length;
                window.genpresFrames.push({ newPatient: panel.includes('26 kg'), orders: orders });
                if (window.genpresRecording) requestAnimationFrame(record);
            };
            record();
        }"""


    let anonymous =
        testList
            "Anonymous"
            [
                testTask
                    "a url with another medication during a filter request starts over, the first answer lands nowhere" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Prescribe.paracetamolRoute
                                let pending = page |> Api.pending
                                let! filter = page |> Api.hold "processOrderContext"
                                do! page |> Ui.pick (page |> Prescribe.filter "prescribe-route") "RECTAAL"
                                do! pending |> Api.waitUntilHeld "processOrderContext" filter
                                let! n = page |> Browser.lastStep
                                // A route set later takes a request first, so this hold takes the new filter request
                                // and the first one stays with the earlier hold.
                                let! newFilter = page |> Api.hold "processOrderContext"
                                do! page |> UrlChange.go (Browser.patientRoute "pr" + "&med=morfine")
                                do! page |> UrlChange.leave
                                do! newFilter.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)
                                filter.Release()
                                do! page |> Browser.waitForTrailLineSince "paracetamol/RECTAAL" n
                                newFilter.Release()
                                do! page |> Browser.waitUntilReady
                                do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                let! medication = page |> Prescribe.filter "prescribe-medication" |> Ui.shownText
                                // The first answer lands while the new filter request is out, and changes nothing.
                                let! firstAnswer = page |> Browser.linesWith "OrderContext Answered" n


                                medication.Trim() |> Expect.equal "the url's medication is picked" "morfine"

                                firstAnswer
                                |> List.filter (fun l -> l.Contains "RECTAAL")
                                |> List.map (fun l -> l.Contains "-> none |")
                                |> Expect.equal "the answer to the first filter request changes nothing" [ true ]
                            }
                        )
                }

                testTask
                    "a url with the page alone during a request is put back, after the answer Back changes the page alone" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let pending = page |> Api.pending
                                let! filter = page |> Api.hold "processOrderContext"
                                do! page |> Prescribe.pickMedication "paracetamol"
                                do! pending |> Api.waitUntilHeld "processOrderContext" filter
                                let! n = page |> Browser.lastStep
                                do! page |> UrlChange.go "/patient?pag=fm&dsc=n"
                                do! page |> Browser.waitForTrailLineSince "PutBackUrl" n
                                let putBack = page.Url |> UrlChange.route
                                filter.Release()
                                do! page |> Browser.waitUntilReady
                                let! _ = page.GoBackAsync()
                                do! page.Locator(Part.selector Part.TitleBar).GetByText("Formulary").WaitForAsync()
                                do! page |> Browser.waitUntilReady
                                do! page |> Ui.openPatientPanel
                                let! weight = page |> Ui.shownWeight
                                let! startedOver = page |> Browser.linesWith "StartOver" n

                                putBack
                                |> Expect.stringContains "the url of the Prescribe page is put back" "pag=pr"
                                weight.Trim() |> Expect.equal "the patient stays" "22"
                                startedOver |> Expect.isEmpty "nothing starts over"
                            }
                        )
                }

                testTask "Back with unsigned work asks, and Cancel leaves the page as it was" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (otherPatientRoute "pr")
                                do! page |> UrlChange.go (Browser.patientRoute "pr")
                                do! page |> Browser.waitUntilReady
                                do! page |> prescribeParacetamol
                                do! page |> UrlChange.go (otherPatientRoute "pr")
                                do! page |> UrlChange.stay
                                do! page |> Browser.waitForTrailLine "UrlKept"
                                let! n = page |> Browser.lastStep
                                let! _ = page.GoBackAsync()
                                do! (page |> UrlChange.question).WaitForAsync()
                                do! page |> UrlChange.stay
                                do! page |> Browser.waitUntilReady
                                do! page |> Ui.openPatientPanel
                                let! weight = page |> Ui.shownWeight
                                let! orders = page |> OrderPlan.orderCount
                                let! startedOver = page |> Browser.linesWith "StartOver" n

                                weight.Trim() |> Expect.equal "the patient stays" "22"
                                orders |> Expect.equal "the order stays" 1
                                startedOver |> Expect.isEmpty "nothing starts over"
                            }
                        )
                }

                testTask "a start-over on a patient url shows the new patient and the empty order plan in one frame" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Prescribe.paracetamolRoute
                                do! page |> Prescribe.prescribeParacetamol
                                do! page |> UrlChange.go (otherPatientRoute "op")
                                do! (page |> UrlChange.question).WaitForAsync()
                                let! _ = page.EvaluateAsync(frameRecorder, OrderPlan.rowSelector)
                                do! page |> UrlChange.leave
                                do! page |> Browser.waitUntilReady
                                let! frames =
                                    page.EvaluateAsync<Frame[]>
                                        "() => { window.genpresRecording = false; return window.genpresFrames; }"

                                let mixed = frames |> Array.filter (fun f -> f.NewPatient && f.Orders > 0)
                                let first = frames |> Array.head
                                let last = frames |> Array.last

                                first.NewPatient |> Expect.isFalse "the first frame shows the old patient"
                                first.Orders |> Expect.equal "the first frame shows the old order" 1
                                mixed |> Expect.isEmpty "no frame shows the new patient beside the old orders"
                                last.NewPatient |> Expect.isTrue "the last frame shows the new patient"
                                last.Orders |> Expect.equal "the last frame shows an empty order plan" 0
                            }
                        )
                }
            ]


    let launched =
        testSequencedGroup Launch.prescriberGroup
        <| testList
            "Launched"
            [
                testTask "a url with a patient asks, and Leave shows the url's patient with no Session" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Launch.showPage "op"
                                do! app |> UrlChange.go Prescribe.paracetamolRoute
                                let! title = (app |> UrlChange.question).InnerTextAsync()
                                do! app |> UrlChange.leave
                                do! app |> Browser.waitUntilReady
                                let! sessionOpen = app |> UrlChange.sessionOpen
                                do! app |> Ui.openPatientPanel
                                let! weight = app |> Ui.shownWeight
                                let! medication = app |> Prescribe.filter "prescribe-medication" |> Ui.shownText

                                title
                                |> Expect.stringContains "the question is about the Session" "Leave the session?"
                                sessionOpen |> Expect.isFalse "the Session is closed"
                                weight.Trim() |> Expect.equal "the url's patient shows" "22"
                                medication.Trim() |> Expect.equal "the url's medication is picked" "paracetamol"
                            }
                        )
                }

                testTask "a url with a patient asks, and Cancel keeps the Session and puts the url back" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Launch.showPage "op"
                                do! app |> UrlChange.go (otherPatientRoute "pr")
                                do! (app |> UrlChange.question).WaitForAsync()
                                do! app |> UrlChange.stay
                                do! app |> Browser.waitUntilReady
                                let! sessionOpen = app |> UrlChange.sessionOpen
                                let! shownPage = app |> Ui.shownPageOnceItReads "Order Plan"

                                sessionOpen |> Expect.isTrue "the Session stays open"
                                shownPage |> Expect.equal "the page stays" "Order Plan"

                                app.Url
                                |> UrlChange.route
                                |> Expect.stringStarts "the url of the Session is put back" "/patient?pag=op"
                            }
                        )
                }

                testTask "a launch url is erased from the history and presented once" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                // The launch tab loads the client twice, so its presents are counted on the context.
                                let presents = ref 0

                                ctx.Request.Add(fun r ->
                                    if r.Url |> Api.methodOf = Some "processLaunch" then
                                        Interlocked.Increment(&presents.contents) |> ignore
                                )

                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                let address = app.Url
                                let! startOvers = app |> Browser.linesWith "StartOver" 0
                                let! _ = app.GoBackAsync()
                                do! app.WaitForLoadStateAsync LoadState.NetworkIdle

                                address
                                |> UrlChange.route
                                |> Expect.equal "the address reads the session" "/session"
                                presents.Value |> Expect.equal "the launch is presented once" 1
                                startOvers |> Expect.isEmpty "the first url report starts nothing over"
                                app.Url |> Expect.isNotMatch "Back does not return to the launch url" "launch="
                            }
                        )
                }

                testTask "a launch url during a signature is put back and the snackbar says to open the patient again" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                let! otherLaunch = ctx |> Launch.launchUrl "prescriber" (Signing.newPatientId ())
                                let pending = app |> Api.pending
                                let! challenge = app |> Api.hold "processSigning"
                                do! app |> Signing.sign
                                do! pending |> Api.waitUntilHeld "processSigning" challenge
                                let before = app.Url |> UrlChange.route
                                let! _ = app.GotoAsync otherLaunch
                                let alert = app |> Ui.snackbar
                                do! alert.WaitForAsync()
                                let! text = alert.InnerTextAsync()
                                let after = app.Url |> UrlChange.route
                                challenge.Release()
                                do! app |> Signing.cancel
                                let! sessionOpen = app |> UrlChange.sessionOpen

                                after |> Expect.equal "the url of the Session is put back" before

                                text
                                |> Expect.stringContains
                                    "the snackbar says to open the patient again"
                                    "Open the patient again from the EHR."

                                sessionOpen |> Expect.isTrue "the Session stays open"
                            }
                        )
                }

                testTask "a page load on a url with a patient does not resume the Session" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! _ = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                let! page = ctx.NewPageAsync()
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let! sessionOpen = page |> UrlChange.sessionOpen
                                let! resumed = page |> Browser.linesWith "ResumeSession" 0
                                do! page |> Ui.openPatientPanel
                                let! weight = page |> Ui.shownWeight

                                sessionOpen |> Expect.isFalse "no Session is open"
                                resumed |> Expect.isEmpty "the Session is not resumed"
                                weight.Trim() |> Expect.equal "the url's patient shows" "22"
                            }
                        )
                }

                testTask
                    "a url with a patient while a launch is presented ignores the launch and shows the url's patient" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! launch = ctx |> Launch.launchUrl "prescriber" (Signing.newPatientId ())
                                let! page = ctx.NewPageAsync()
                                let! presentation = page |> Api.hold "processLaunch"
                                let! _ = page.GotoAsync launch
                                do! presentation.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)
                                do! page |> UrlChange.go (Browser.patientRoute "pr")
                                presentation.Release()
                                do! page |> Browser.waitUntilReady
                                let! sessionOpen = page |> UrlChange.sessionOpen
                                do! page |> Ui.openPatientPanel
                                let! weight = page |> Ui.shownWeight

                                page.Url
                                |> UrlChange.route
                                |> Expect.stringContains "the url's patient stays" "wgt=22000"
                                sessionOpen |> Expect.isFalse "no Session is open"
                                weight.Trim() |> Expect.equal "the url's patient shows" "22"
                            }
                        )
                }

                testTask
                    "a launch url in a tab with a Session and a new order asks, and Leave opens the new launch over an empty order plan" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launch "prescriber"
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                let! launch = ctx |> Launch.launchUrl "prescriber" (Signing.newPatientId ())
                                let! _ = app.GotoAsync launch
                                let! text = (app |> UrlChange.question).InnerTextAsync()
                                do! app |> UrlChange.leave

                                do! app |> Launch.waitUntilOpen

                                do! app |> Browser.waitUntilReady
                                do! app |> Launch.showPage "op"
                                do! app |> Ui.openPatientPanel
                                let! weight = app |> Ui.shownWeight
                                let! orders = app |> OrderPlan.orderCount

                                text |> Expect.stringContains "the question names the new launch" "new session"
                                weight.Trim() |> Expect.equal "the patient of the new launch shows" "32"
                                orders |> Expect.equal "the order plan is empty" 0
                            }
                        )
                }

                testTask "Back with unsigned work in a Session asks, and Cancel leaves the page as it was" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                do! app |> UrlChange.go (otherPatientRoute "pr")
                                do! app |> UrlChange.stay
                                do! app |> Browser.waitForTrailLine "UrlKept"
                                let! _ = app.GoBackAsync()
                                do! (app |> UrlChange.question).WaitForAsync()
                                do! app |> UrlChange.stay
                                do! app |> Browser.waitUntilReady
                                let! sessionOpen = app |> UrlChange.sessionOpen
                                let! orders = app |> OrderPlan.orderCount

                                sessionOpen |> Expect.isTrue "the Session stays"
                                orders |> Expect.equal "the order stays" 1
                            }
                        )
                }

                testTask "Back to a url with a patient during a signature puts the url back without a question" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                // Back goes to a url with a patient, which a Session asks about when no signature is
                                // under way.
                                do! app |> UrlChange.go (otherPatientRoute "pr")
                                do! app |> UrlChange.stay
                                do! app |> Browser.waitForTrailLine "UrlKept"
                                do! app |> Browser.waitUntilReady
                                let shown = app.Url |> UrlChange.route
                                let pending = app |> Api.pending
                                do! app |> Signing.sign
                                do! app |> Signing.enterPin
                                let! submission = app |> Api.hold "processSigning"
                                do! app |> Signing.submit
                                do! pending |> Api.waitUntilHeld "processSigning" submission
                                let! n = app |> Browser.lastStep
                                let! _ = app.GoBackAsync()
                                do! app |> Browser.waitForTrailLineSince "PutBackUrl" n
                                let putBack = app.Url |> UrlChange.route
                                let! asked = (app |> UrlChange.question).CountAsync()
                                submission.Release()
                                do! app |> Signing.waitUntilClosed
                                do! app |> Browser.waitUntilReady
                                let! askedLater = (app |> UrlChange.question).CountAsync()
                                let! putBacks = app |> Browser.linesWith "PutBackUrl" n

                                putBack |> Expect.equal "the url shown is put back" shown
                                asked |> Expect.equal "no question" 0
                                askedLater |> Expect.equal "no question after the signature" 0
                                putBacks |> Expect.hasLength "one url is put back" 1
                            }
                        )
                }

                testTask "Back to a url with a patient during a patient refresh shows that patient with no Session" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Launch.showPage "pr"
                                do! app |> UrlChange.go (otherPatientRoute "pr")
                                do! app |> UrlChange.stay
                                do! app |> Browser.waitForTrailLine "UrlKept"
                                do! app |> Browser.waitUntilReady
                                do! app |> Ui.openPatientPanel
                                let pending = app |> Api.pending
                                let! refresh = app |> Api.hold "processSession"
                                do! app |> Ui.refreshFromEhr
                                do! pending |> Api.waitUntilHeld "processSession" refresh
                                let! _ = app.GoBackAsync()
                                do! app |> UrlChange.leave
                                refresh.Release()
                                do! app |> Browser.waitUntilReady
                                let! sessionOpen = app |> UrlChange.sessionOpen
                                do! app |> Ui.openPatientPanel
                                let! weight = app |> Ui.shownWeight

                                sessionOpen |> Expect.isFalse "no Session is open"
                                weight.Trim() |> Expect.equal "the url's patient shows" "26"
                            }
                        )
                }

                testTask "Back after a signature keeps the signed plan as the last signed order plan" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                do! app |> Signing.signPlan
                                do! (app |> OrderPlan.firstRowCheckbox).CheckAsync()
                                do! app |> OrderPlan.delete
                                do! app |> OrderPlan.confirmDelete
                                do! app |> Browser.waitUntilReady
                                let! removed = app |> OrderPlan.orderCount
                                let! n = app |> Browser.lastStep
                                let! _ = app.GoBackAsync()
                                do! app |> Browser.waitForTrailLineSince "Shell UrlChanged" n
                                do! app |> Browser.waitUntilReady
                                let! startOvers = app |> Browser.linesWith "StartOver" n
                                let! sessionOpen = app |> UrlChange.sessionOpen
                                do! app |> Launch.showPage "op"
                                do! app |> Ui.clickPageButton OrderPlan.lastSignedButton
                                do! app |> Browser.waitUntilReady
                                let! orders = app |> OrderPlan.orderCount

                                removed |> Expect.equal "the signed order is removed" 0
                                startOvers |> Expect.isEmpty "Back does not start over"
                                sessionOpen |> Expect.isTrue "the Session stays open after Back"
                                orders |> Expect.equal "the last signed order plan has the signed order" 1
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Url" [ anonymous; launched ]
