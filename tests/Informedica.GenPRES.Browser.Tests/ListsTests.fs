namespace Informedica.GenPRES.Browser.Tests


/// The lists suite: a row chosen on the emergency list, and the list without a patient. The emergency list of the test
/// rules holds only calculated rows, such as the tube size, and the continuous medication list holds no rows.
module ListsTests =


    open System.Collections.Concurrent
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The rows of the emergency list on the page shown.
    let listRows (page: IPage) = page.Locator(Part.selector Part.Page).Locator ".MuiDataGrid-row"


    let emergencyList =
        testList
            "Emergency list"
            [
                // The client sends a row choice only for a row with an order context, so a click on a calculated
                // row leaves no step in the trail. A page chosen after it shows that the click came before.
                testTask "a calculated row chosen sends nothing, and the console logs no warning or error" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "el")
                                let row = (page |> listRows).First
                                do! row.WaitForAsync()
                                let! step = page |> Browser.lastStep
                                let logged = ConcurrentQueue<string>()

                                page.Console.Add(fun m ->
                                    if m.Type = "warning" || m.Type = "error" then
                                        logged.Enqueue $"%s{m.Type}: %s{m.Text}"
                                )

                                do! row.Locator("[data-field=intervention]").ClickAsync()
                                do! page |> Ui.showPage "Formulary"
                                let! chosen = page |> Browser.linesWith "RowChosen" step
                                let! dropped = page |> Browser.droppedSince step
                                let! shown = page |> Ui.shownPageOnceItReads "Formulary"

                                chosen |> Expect.isEmpty "no row choice is in the trail"
                                dropped |> Expect.isEmpty "no message is dropped"
                                shown |> Expect.equal "the page chosen after the click shows" "Formulary"
                                // Expect.equal prints the logged messages when it fails; Expect.isEmpty does not.
                                logged
                                |> List.ofSeq
                                |> Expect.equal "the console logs no warning or error after the click" []
                            }
                        )
                }

                testTask "without a patient the list shows no rows and asks for patient data" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient $"%s{Browser.noPatientRoute}&pag=el"

                                let note =
                                    page.Locator(Part.selector Part.Page).GetByText
                                        "Enter an age, or a weight AND a height"

                                do! note.WaitForAsync()
                                let! rows = (page |> listRows).CountAsync()

                                rows |> Expect.equal "the list shows no rows" 0
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Lists" [ emergencyList ]
