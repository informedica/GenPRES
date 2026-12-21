namespace Informedica.GenPRES.Browser.Tests


/// The dialog suite: a quantity field counts its step clicks for 700 ms and then sends them as one request. While it
/// counts, the client waits as during a request; the order dialog stays open while its page is busy. Ok closes the
/// order dialog in one click and keeps the argumentation in the order.
module DialogTests =


    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// Skips a counting test when its count was sent before the test had read the page. A field sends its count 700 ms
    /// after the last click, and a slow machine can take longer for the reads, so that the test cannot show what the
    /// page did during the count.
    let skipWhenSentBeforeReads sentBeforeReads =
        if sentBeforeReads then
            skiptest
                "the count was sent before the test had read the page, so the reads did not happen during the count"


    let counting =
        testList
            "Counting"
            [
                // The order dialog covers the Prescribe page, so the page stays enabled; the other fields of the
                // dialog wait. Each read happens before the count is sent, which the held request shows.
                testTask "a count in the order dialog disables the other fields, the menu, the title bar and the panel" {
                    let! sentBeforeReads =
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Prescribe.openParacetamolDialog
                                let! before = (page |> Prescribe.stepUps).CountAsync()
                                let pending = page |> Api.pending
                                let! step = page |> Api.hold "processOrderContext"
                                do! (page |> Prescribe.firstStepUp).ClickAsync()
                                let! held = page |> Browser.disabledParts
                                let! stepUps = (page |> Prescribe.stepUps).CountAsync()
                                let sentBeforeReads = step.Arrived.IsCompleted
                                do! pending |> Api.waitUntilHeld "processOrderContext" step
                                step.Release()
                                do! page |> Browser.waitUntilReady
                                let! after = (page |> Prescribe.stepUps).CountAsync()

                                if sentBeforeReads then
                                    return true
                                else
                                    held
                                    |> Expect.equal
                                        "all but the page are disabled"
                                        [ Part.TitleBar; Part.SideMenu; Part.PatientPanel ]

                                    (before, 1) |> Expect.isGreaterThan "several fields step before the count"
                                    stepUps |> Expect.equal "only the counting field steps" 1
                                    after |> Expect.equal "the fields step again after the answer" before
                                    return false
                            }
                        )

                    sentBeforeReads |> skipWhenSentBeforeReads
                }

                // The field of a plan cell is in a popper beside the page, so the Order Plan page waits for the count
                // and shows the spinner over the plan table.
                testTask "a count in a plan cell disables every part and shows the spinner until the step lands" {
                    let! sentBeforeReads =
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Prescribe.paracetamolRoute
                                do! page |> Prescribe.prescribeParacetamol
                                do! page |> OrderPlan.openDoseField
                                let pending = page |> Api.pending
                                let! step = page |> Api.hold "processOrderPlan"
                                do! (page |> OrderPlan.cellStepUp).ClickAsync()
                                let! whileCounting = page |> Browser.disabledParts
                                let! spinnerWhileCounting = page |> Ui.pageSpinnerShown
                                let sentBeforeReads = step.Arrived.IsCompleted
                                do! pending |> Api.waitUntilHeld "processOrderPlan" step
                                let! whileHeld = page |> Browser.disabledParts
                                let! spinnerWhileHeld = page |> Ui.pageSpinnerShown
                                step.Release()
                                do! page |> Browser.waitUntilReady
                                let! spinnerAfter = page |> Ui.pageSpinnerShownOnceGone

                                if sentBeforeReads then
                                    return true
                                else
                                    whileCounting |> Expect.equal "every part waits for the count" Part.all
                                    spinnerWhileCounting |> Expect.isTrue "the spinner shows during the count"
                                    whileHeld |> Expect.equal "every part waits for the step" Part.all
                                    spinnerWhileHeld |> Expect.isTrue "the spinner shows while the step is out"
                                    spinnerAfter |> Expect.isFalse "the spinner goes when the step lands"
                                    return false
                            }
                        )

                    sentBeforeReads |> skipWhenSentBeforeReads
                }


                // The fields of the Nutrition page are on the page, so the page stays enabled while a field counts; the
                // buttons that send a request wait for the count themselves.
                testTask "a count on the Nutrition page keeps the page enabled and the buttons that send waiting" {
                    let! sentBeforeReads =
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Nutrition.startProteinSlot
                                let start = (page |> Ui.pageButton Nutrition.tpnProtein).Last
                                let pending = page |> Api.pending
                                let! step = page |> Api.hold "processOrderContext"
                                do! (page |> Nutrition.firstStepUp).ClickAsync()
                                let! held = page |> Browser.disabledParts
                                let! startWaits = start.IsDisabledAsync()
                                let sentBeforeReads = step.Arrived.IsCompleted
                                do! pending |> Api.waitUntilHeld "processOrderContext" step
                                step.Release()
                                do! page |> Browser.waitUntilReady
                                let! startWaitsAfter = start |> Ui.disabledOnceEnabled

                                if sentBeforeReads then
                                    return true
                                else
                                    held
                                    |> Expect.equal
                                        "all but the page are disabled"
                                        [ Part.TitleBar; Part.SideMenu; Part.PatientPanel ]

                                    startWaits |> Expect.isTrue "the slot start waits for the count"
                                    startWaitsAfter
                                    |> Expect.isFalse "the slot start takes a click after the answer"
                                    return false
                            }
                        )

                    sentBeforeReads |> skipWhenSentBeforeReads
                }
            ]


    /// The argumentation the tests write.
    let reason = "Hogere frequentie op verzoek van de behandelaar"


    /// Writes the argumentation in the order dialog that raiseFrequency left, clicks Ok once and waits until the
    /// dialog has closed. Returns the trail lines from before the click that send the argumentation.
    let argueAndOk (page: IPage) =
        task {
            do! (page |> Prescribe.argumentation).FillAsync reason
            let! n = page |> Browser.lastStep
            do! page |> Prescribe.ok

            do! page |> Prescribe.waitUntilClosed

            do! page |> Browser.waitUntilReady
            return! page |> Browser.linesWith "SetArgumentation" n
        }


    let argumentation =
        testList
            "Argumentation"
            [
                testTask "Ok closes the dialog of the Prescribe page in one click with the argumentation in the order" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Prescribe.openParacetamolDialog
                                do! page |> Prescribe.raiseFrequency
                                let! sent = page |> argueAndOk
                                do! page |> Prescribe.edit
                                let! shown = (page |> Prescribe.argumentation).InputValueAsync()

                                sent |> Expect.hasLength "the argumentation is sent once" 1
                                shown |> Expect.equal "the order holds the argumentation" reason
                            }
                        )
                }

                testTask "Ok closes the dialog of the Order Plan page in one click with the argumentation in the order" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Prescribe.paracetamolRoute
                                do! page |> Prescribe.prescribeParacetamol
                                do! page |> OrderPlan.openFirstOrder
                                do! page |> Prescribe.raiseFrequency
                                let! sent = page |> argueAndOk
                                do! page |> OrderPlan.openFirstOrder
                                let! shown = (page |> Prescribe.argumentation).InputValueAsync()

                                sent |> Expect.hasLength "the argumentation is sent once" 1
                                shown |> Expect.equal "the order holds the argumentation" reason
                            }
                        )
                }
            ]


    let closing =
        testList
            "Closing"
            [
                testTask "Escape and a click beside the dialog leave it open while a dose step is out" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Prescribe.openParacetamolDialog
                                let pending = page |> Api.pending
                                let! step = page |> Api.hold "processOrderContext"
                                do! (page |> Prescribe.firstStepUp).ClickAsync()
                                do! page |> Prescribe.escapeDialog
                                do! pending |> Api.waitUntilHeld "processOrderContext" step
                                do! page |> Prescribe.escapeDialog
                                do! page.Mouse.ClickAsync(5.0f, 5.0f)
                                let! openWhileOut = (page |> Prescribe.dialog).IsVisibleAsync()
                                step.Release()
                                do! page |> Browser.waitUntilReady
                                let! openAfter = (page |> Prescribe.dialog).IsVisibleAsync()
                                do! page |> Prescribe.escapeDialog
                                do! page |> Prescribe.waitUntilClosed

                                openWhileOut |> Expect.isTrue "the dialog stays open while the step is out"
                                openAfter |> Expect.isTrue "the dialog stays open when the step lands"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Dialog" [ counting; argumentation; closing ]
