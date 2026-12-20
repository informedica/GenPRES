namespace Informedica.GenPRES.Browser.Tests


/// The pages-follow suite: the Formulary and Parenteralia pages follow the answer to a filter of the workbench, and a
/// field with a single option shows that option picked.
module PagesFollowTests =


    open System
    open System.Text.Json.Nodes
    open System.Threading.Tasks
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The medication of the demo data with a single route and a single form.
    let amphotericin = "amfotericine b liposomaal"


    /// Waits until the answer to a filter with the medication has landed and the client is ready after the page loads
    /// it starts. The workbench request of a pick on the Formulary page leaves every part enabled, so the client can be
    /// ready before that answer.
    let waitUntilPagesFollow (medication: string) (page: IPage) =
        task {
            do! page |> Browser.waitForTrailLine $"Loader FilterAnswered %s{medication}"
            do! page |> Browser.waitUntilReady
        }


    let filterAnswers =
        testList
            "Filter answers"
            [
                testTask "a filter answer that picks the only route shows the route on the Formulary page" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Prescribe.pickMedication amphotericin
                                do! page |> waitUntilPagesFollow amphotericin
                                do! page |> Ui.showPage "Formulary"
                                let! route = (page |> Ui.pageField "Routes").InputValueAsync()

                                route
                                |> Expect.equal "the Formulary page shows the route of the answer" "INTRAVENEUS"
                            }
                        )
                }

                testTask "a filter answer with one route and one form shows both picked after one command" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let! step = page |> Browser.lastStep
                                do! page |> Prescribe.pickMedication amphotericin
                                do! page |> waitUntilPagesFollow amphotericin
                                let! route = page |> Prescribe.filter "prescribe-route" |> Ui.shownText
                                let! form = page |> Prescribe.filter "prescribe-form" |> Ui.shownText
                                let! commands = page |> Browser.linesWith "CallContext" step

                                route |> Expect.equal "the route is picked" "INTRAVENEUS"
                                form |> Expect.equal "the form is picked" "poeder voor oplossing voor infusie"
                                commands |> List.length |> Expect.equal "the pick sends one command" 1
                            }
                        )
                }

                // A panel edit of an identified patient is a patient data update, which clears the filter of the
                // workbench; without an identified patient a panel edit asks to start another patient. Both pages then
                // load the filter as the workbench answers it for the new data, without the earlier choices.
                testSequencedGroup Launch.prescriberGroup
                <| testTask
                    "a patient data update with a filter set ends both pages on the cleared filter for the new data" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! page = ctx |> Launch.launch "prescriber"
                                do! page |> Launch.showPage "fm"
                                do! page |> Ui.pick (page |> Ui.pageField "Medications") amphotericin
                                do! page |> waitUntilPagesFollow amphotericin
                                do! page |> Ui.openPatientPanel
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pick (page |> Ui.patientField "patient-weight" |> Ui.field) "23"
                                do! page |> Browser.waitUntilReady
                                let! formulary = page |> Browser.linesWith "FetchFormulary" step
                                let! parenteralia = page |> Browser.linesWith "FetchParenteralia" step
                                let! medication = (page |> Ui.pageField "Medications").InputValueAsync()

                                let lastFormulary =
                                    formulary |> List.tryLast |> Option.defaultValue "no formulary load"

                                lastFormulary
                                |> Expect.stringContains "the last formulary load is for the new weight" "23.0 kg"

                                lastFormulary
                                |> Expect.stringContains "the last formulary load has no earlier choice" "0 choices"

                                parenteralia
                                |> List.tryLast
                                |> Option.defaultValue "no parenteralia load"
                                |> Expect.stringContains "the last parenteralia load has no earlier choice" "0 choices"

                                medication |> Expect.equal "the Formulary page shows no medication" ""
                            }
                        )
                }

                testTask "a dose step in the order dialog fetches neither page" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Prescribe.paracetamolRoute
                                do! page |> Prescribe.narrowParacetamol
                                do! page |> Prescribe.edit
                                do! page |> Prescribe.chooseDose
                                let contexts = page |> Api.count "processOrderContext"
                                let formulary = page |> Api.count "processFormulary"
                                let parenteralia = page |> Api.count "processParenteralia"
                                do! (page |> Prescribe.firstStepUp).ClickAsync()

                                do! Browser.waitFor (fun () -> "the step is not sent") (fun () -> contexts () > 0)

                                do! page |> Browser.waitUntilReady

                                formulary () |> Expect.equal "the formulary page is not fetched" 0
                                parenteralia () |> Expect.equal "the parenteralia page is not fetched" 0
                            }
                        )
                }

                // The Prescribe page takes picks while the page loads that follow a pick run, so a second pick can
                // meet a formulary load under way.
                testTask
                    "a second filter pick during a formulary load gives one more load of each page, never two at once" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let contexts = page |> Api.count "processOrderContext"
                                let formulary = page |> Api.calls "processFormulary"
                                let parenteralia = page |> Api.calls "processParenteralia"
                                let! h = page |> Api.hold "processFormulary"
                                do! page |> Prescribe.pickMedication "paracetamol"
                                do! h.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)
                                do! pending |> Api.waitUntilOnly "processFormulary"
                                do! page |> Ui.pick (page |> Prescribe.filter "prescribe-route") "RECTAAL"

                                do!
                                    Browser.waitFor
                                        (fun () -> "the second pick is not sent")
                                        (fun () -> contexts () > 1)

                                do! pending |> Api.waitUntilOnly "processFormulary"
                                h.Release()
                                do! page |> Browser.waitUntilReady

                                formulary.Count() |> Expect.equal "the formulary page is loaded twice" 2
                                formulary.MostAtOnce() |> Expect.equal "one formulary load at a time" 1
                                parenteralia.Count() |> Expect.equal "the parenteralia page is loaded twice" 2
                                parenteralia.MostAtOnce() |> Expect.equal "one parenteralia load at a time" 1

                                formulary.Bodies()
                                |> List.last
                                |> Expect.stringContains "the second formulary load has the second pick" "RECTAAL"
                            }
                        )
                }
            ]


    /// Answers the settings request with the settings of the server, but with a department list that holds only the
    /// option without a department, as the server answers before the resources are loaded.
    let noDepartments (page: IPage) =
        task {
            let handler (route: IRoute) =
                task {
                    let! response = route.FetchAsync()
                    let! body = response.TextAsync()
                    let settings = JsonNode.Parse body
                    settings["Departments"] <- JsonArray(null: JsonNode)

                    do! route.FulfillAsync(RouteFulfillOptions(Response = response, Body = settings.ToJsonString()))
                }
                :> Task

            let! _ = page.RouteAsync(Api.pattern "getSettings", handler)
            ()
        }


    let singleOption =
        testList
            "Single option"
            [
                testTask "a department list of one shows that department picked" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> noDepartments
                                do! page |> Browser.openClient "/patient?yrs=6&wgt=22000&pag=pr&dsc=n"
                                do! page |> Ui.openPatientPanel
                                let department = page |> Ui.patientField "patient-department" |> Ui.field
                                let! text = department.InnerTextAsync()
                                let! disabled = department.GetAttributeAsync "aria-disabled"

                                text |> Expect.equal "the only department shows picked" "No department"
                                disabled |> Expect.equal "the field takes no pick" "true"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Pages follow" [ filterAnswers; singleOption ]
