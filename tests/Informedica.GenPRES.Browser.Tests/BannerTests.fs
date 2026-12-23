namespace Informedica.GenPRES.Browser.Tests


/// The error banner suite: a failed request raises the error banner, the next success of the same kind of request
/// clears it, and the user can close it.
module BannerTests =


    open System
    open System.Collections.Concurrent
    open System.Diagnostics
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The snackbar text of a failed request, in English.
    let requestFailed = "Something went wrong; reload the page."


    /// The sentence of the banner when the server check gets no answer, in English.
    let unreachable = "The server cannot be reached. Check that the server has been started."


    /// Records the time elapsed from now until every request of the api method from now on, and returns a function
    /// that gives the times in the order the requests were sent.
    let sentAt apiMethod (page: IPage) =
        let sw = Stopwatch.StartNew()
        let times = ConcurrentQueue<TimeSpan>()

        page.Request.Add(fun r ->
            if r.Url |> Api.methodOf = Some apiMethod then
                times.Enqueue sw.Elapsed
        )

        fun () -> List.ofSeq times


    let serverCheck =
        testList
            "Server check"
            [
                testTask
                    "an unreachable server shows its sentence and no snackbar, and is checked again after five seconds" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let checks = page |> sentAt "testApi"
                                let! stopFailing = page |> Api.failUntilStopped "testApi"
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Browser.waitForTrailLine "ServerErrorRaised Server"
                                let! sentence = (page |> Ui.errorBanner).InnerTextAsync()
                                let! snackbars = (page |> Ui.snackbar).CountAsync()

                                do!
                                    Browser.waitFor
                                        (fun () -> "the client does not check the server again")
                                        (fun () -> checks () |> List.length >= 2)

                                stopFailing ()
                                do! page |> Browser.waitForTrailLine "ServerErrorCleared Server"
                                do! page |> Browser.waitUntilReady
                                let! after = (page |> Ui.errorBanner).CountAsync()

                                let gaps = checks () |> List.pairwise |> List.map (fun (a, b) -> (b - a).TotalSeconds)

                                sentence
                                |> Expect.stringContains "the banner tells the server cannot be reached" unreachable
                                snackbars |> Expect.equal "no snackbar shows" 0

                                // The client waits five seconds after a failed answer, and the test gives that answer
                                // after it has recorded the check, so a slow machine only makes a gap longer.
                                gaps
                                |> List.forall (fun s -> s >= 4.5)
                                |> Expect.isTrue
                                    $"each check comes five seconds or more after the one before: %A{gaps}"

                                after |> Expect.equal "the answer of the server clears the banner" 0
                            }
                        )
                }

                testTask "a server check that answers clears the error of another source" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                // The first check fails, so the client checks again five seconds later; that check is
                                // held until the formulary error is on the banner.
                                let! check = page |> Api.hold "testApi"
                                do! page |> Api.fail 1 "testApi"
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Ui.openPatientPanel
                                let! stopFailing = page |> Api.failUntilStopped "processFormulary"
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pickWeight "23"
                                do! page |> Browser.waitForTrailLineSince "ServerErrorRaised Formulary" step
                                // A patient edit loads the formulary twice. Both loads have failed before the check is
                                // released, so no failure raises the banner again after it.
                                let! raised = page |> Browser.linesWith "ServerErrorRaised Formulary" step
                                let first = raised |> List.head |> Browser.stepNo
                                do! page |> Browser.waitForTrailLineSince "ServerErrorRaised Formulary" first
                                do! check.Arrived.WaitAsync Browser.hangLimit
                                let! before = (page |> Ui.errorBanner).InnerTextAsync()
                                let! step = page |> Browser.lastStep
                                stopFailing ()
                                check.Release()
                                do! page |> Browser.waitForTrailLineSince "ServerErrorCleared Server" step
                                let! cleared = page |> Browser.linesWith "Shell ServerErrorCleared Server" step
                                do! page |> Browser.waitUntilReady
                                let! after = (page |> Ui.errorBanner).CountAsync()

                                before
                                |> Expect.stringContains "the banner tells the formulary error" "processFormulary"

                                cleared
                                |> Expect.isNonEmpty "the trail shows the server check clearing the banner"

                                (cleared |> List.head).Contains "banner"
                                |> Expect.isFalse "the server check clears the formulary error"

                                after |> Expect.equal "the banner is gone" 0
                            }
                        )
                }
            ]


    let sources =
        testList
            "Sources"
            [
                // A patient edit loads the formulary twice: for the patient and for the workbench answer. Each fails
                // here until the test stops it, so the second load cannot clear the banner first.
                testTask "a formulary error stays through a parenteralia answer and clears on a formulary answer" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Ui.openPatientPanel
                                let! stopFailing = page |> Api.failUntilStopped "processFormulary"
                                let! parenteralia = page |> Api.hold "processParenteralia"
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pickWeight "23"
                                do! page |> Browser.waitForTrailLineSince "ServerErrorRaised Formulary" step
                                let! raised = (page |> Ui.errorBanner).CountAsync()
                                let! alert = (page |> Ui.snackbar).InnerTextAsync()
                                let! step = page |> Browser.lastStep
                                parenteralia.Release()
                                do! page |> Browser.waitForTrailLineSince "ServerErrorCleared Parenteralia" step
                                let! cleared = page |> Browser.linesWith "Shell ServerErrorCleared Parenteralia" step
                                do! page |> Browser.waitUntilReady
                                let! afterParenteralia = (page |> Ui.errorBanner).CountAsync()
                                stopFailing ()
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pickWeight "24"
                                do! page |> Browser.waitForTrailLineSince "ServerErrorCleared Formulary" step
                                do! page |> Browser.waitUntilReady
                                let! afterFormulary = (page |> Ui.errorBanner).CountAsync()

                                raised |> Expect.equal "the failed load shows the banner" 1
                                alert |> Expect.stringContains "the snackbar tells the failure" requestFailed

                                cleared |> Expect.isNonEmpty "the trail shows the parenteralia answer"

                                cleared
                                |> List.head
                                |> Expect.stringContains
                                    "the parenteralia answer leaves the formulary error"
                                    "banner Formulary"

                                afterParenteralia
                                |> Expect.equal "the banner shows after the parenteralia answer" 1

                                afterFormulary |> Expect.equal "the next formulary answer clears the banner" 0
                            }
                        )
                }

                testTask "the banner closes with its close button" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Ui.openPatientPanel
                                let! _ = page |> Api.failUntilStopped "processFormulary"
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pickWeight "23"
                                do! page |> Browser.waitForTrailLineSince "ServerErrorRaised Formulary" step
                                do! page |> Browser.waitUntilReady
                                // Both formulary loads have failed once no request is out, so no failure lands
                                // after the close.
                                do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                let! raised = (page |> Ui.errorBanner).CountAsync()
                                do! page |> Ui.dismissErrorBanner
                                do! page |> Browser.waitForTrailLineSince "ServerErrorDismissed" step
                                do! page |> Browser.waitUntilReady
                                let! after = (page |> Ui.errorBanner).CountAsync()

                                raised |> Expect.equal "the failed load shows the banner" 1
                                after |> Expect.equal "the close button closes the banner" 0
                            }
                        )
                }

                testTask "a failed interaction check shows the banner and the next check that answers clears it" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let medication () = page |> Ui.pageField "Medication"
                                do! page |> Browser.openClient (Browser.patientRoute "ia")
                                do! page |> Ui.pick (medication ()) "acenocoumarol"
                                do! page |> Browser.waitUntilReady
                                do! page |> Api.fail 1 "processInteraction"
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pick (medication ()) "acetylsalicylzuur"
                                do! page |> Browser.waitForTrailLineSince "ServerErrorRaised Interactions" step
                                do! page |> Browser.waitUntilReady
                                let! raised = (page |> Ui.errorBanner).CountAsync()
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pick (medication ()) "abacavir"
                                do! page |> Browser.waitForTrailLineSince "ServerErrorCleared Interactions" step
                                do! page |> Browser.waitUntilReady
                                let! after = (page |> Ui.errorBanner).CountAsync()

                                raised |> Expect.equal "the failed check shows the banner" 1
                                after |> Expect.equal "the next check that answers clears the banner" 0
                            }
                        )
                }

                testTask "a failed plan command shows the banner and the next plan answer clears it" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Prescribe.paracetamolRoute
                                do! page |> Prescribe.orderParacetamol
                                do! page |> Api.fail 1 "processOrderPlan"
                                let! step = page |> Browser.lastStep
                                do! page |> Prescribe.prescribe
                                do! page |> Browser.waitForTrailLineSince "ServerErrorRaised OrderPlan" step
                                do! page |> Browser.waitUntilReady
                                let! raised = (page |> Ui.errorBanner).CountAsync()
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.showPage "Prescribe"
                                do! page |> Prescribe.prescribe
                                do! page |> Browser.waitForTrailLineSince "ServerErrorCleared OrderPlan" step
                                do! page |> Browser.waitUntilReady
                                let! after = (page |> Ui.errorBanner).CountAsync()

                                raised |> Expect.equal "the failed command shows the banner" 1
                                after |> Expect.equal "the next plan answer clears the banner" 0
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Error banner" [ serverCheck; sources ]
