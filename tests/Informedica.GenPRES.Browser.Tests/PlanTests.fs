namespace Informedica.GenPRES.Browser.Tests


/// The order plan suite: the plan commands of the pages and what a prescription shows.
module PlanTests =


    open System
    open System.Threading.Tasks
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// A change of the order plan and how a test brings it about.
    type Case =
        {
            /// What the user does, as the test name says it.
            Name: string
            /// Brings the client to the state the change starts from, after the client is ready.
            Setup: IPage -> Task<unit>
            /// Makes the change.
            Act: IPage -> Task<unit>
        }


    let cases =
        [
            {
                Name = "a prescription"
                Setup = Prescribe.orderParacetamol
                Act = Prescribe.prescribe
            }
            {
                Name = "a removal"
                Setup =
                    fun page ->
                        task {
                            do! page |> OrderPlan.prescribeAndCheck
                            do! page |> OrderPlan.delete
                        }
                Act = OrderPlan.confirmDelete
            }
            {
                Name = "a row filter"
                Setup = Prescribe.prescribeParacetamol
                Act = fun page -> task { do! (page |> OrderPlan.firstRowCheckbox).CheckAsync() }
            }
        ]


    let commands =
        testList
            "Commands"
            [
                for case in cases do
                    testTask $"%s{case.Name} sends one plan call" {
                        do!
                            Browser.withPage (fun page ->
                                task {
                                    do! page |> Browser.openClient Prescribe.paracetamolRoute
                                    do! case.Setup page
                                    let! step = page |> Browser.lastStep
                                    let calls = page |> Api.count "processOrderPlan"
                                    do! case.Act page
                                    do! page |> Browser.waitUntilReady
                                    let! callPlan = page |> Browser.linesWith "CallPlan" step

                                    callPlan |> List.length |> Expect.equal "the trail shows one plan call" 1
                                    calls () |> Expect.equal "one plan request is sent" 1
                                }
                            )
                    }
            ]


    /// The trail text of the workbench reset that follows a prescription.
    let workbenchReset = "OrderContext Reset"


    let prescription =
        testList
            "Prescription"
            [
                testTask "the Order Plan page is disabled until a prescribed order lands, then the workbench is empty" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                do! page |> Browser.openClient Prescribe.paracetamolRoute
                                do! page |> Prescribe.orderParacetamol
                                let! step = page |> Browser.lastStep
                                let! h = page |> Api.hold "processOrderPlan"
                                // Prescribe waits until the title bar names the Order Plan page, which the client
                                // shows before the answer.
                                do! page |> Prescribe.prescribe
                                do! h.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)
                                do! pending |> Api.waitUntilOnly "processOrderPlan"
                                let! held = page |> Browser.disabledParts
                                let! resetsHeld = page |> Browser.linesWith workbenchReset step
                                h.Release()
                                do! page |> Browser.waitUntilReady
                                let! resets = page |> Browser.linesWith workbenchReset step
                                do! page |> Ui.showPage "Prescribe"
                                let! medication = page |> Prescribe.filter "prescribe-medication" |> Ui.shownText

                                held |> Expect.equal "every part is disabled until the order lands" Part.all
                                resetsHeld |> Expect.isEmpty "the workbench is kept until the order lands"
                                resets
                                |> List.length
                                |> Expect.equal "the workbench is reset once the order lands" 1
                                medication |> Expect.equal "the workbench is empty" ""
                            }
                        )
                }

                testTask "a failed prescription leaves the workbench narrowed to the order and tells the error" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Prescribe.paracetamolRoute
                                do! page |> Prescribe.orderParacetamol
                                let! step = page |> Browser.lastStep
                                do! page |> Api.fail 1 "processOrderPlan"
                                do! page |> Prescribe.prescribe
                                do! page |> Browser.waitForTrailLine "ServerErrorRaised OrderPlan"
                                do! page |> Browser.waitUntilReady
                                let! resets = page |> Browser.linesWith workbenchReset step
                                let! banner =
                                    page
                                        .GetByRole(AriaRole.Alert)
                                        .Filter(LocatorFilterOptions(HasText = "Server problem"))
                                        .CountAsync()
                                let! alert = (page |> Ui.snackbar).InnerTextAsync()
                                do! page |> Ui.showPage "Prescribe"
                                let! medication = page |> Prescribe.filter "prescribe-medication" |> Ui.shownText
                                let! route = page |> Prescribe.filter "prescribe-route" |> Ui.shownText

                                resets |> Expect.isEmpty "the workbench is not reset"
                                medication |> Expect.equal "the workbench keeps the medication" "paracetamol"
                                route |> Expect.equal "the workbench keeps the route" "RECTAAL"
                                banner |> Expect.equal "the error banner tells the server problem" 1
                                alert
                                |> Expect.stringContains "the snackbar tells the error" "Something went wrong"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Order plan" [ commands; prescription ]
