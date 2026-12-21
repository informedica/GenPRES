namespace Informedica.GenPRES.Browser.Tests


/// The pages-follow suite: the Formulary and Parenteralia pages follow the answer to a filter of the workbench, and a
/// field with a single option shows that option picked.
module PagesFollowTests =


    open System.Text.Json.Nodes
    open System.Threading.Tasks
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The medication of the demo data with a single route and a single form.
    let amphotericin = "amfotericine b liposomaal"


    /// Waits until the answer to a filter with the medication has landed after step n and the client is ready after
    /// the page loads it starts. The workbench request of a pick on the Formulary page leaves every part enabled, so
    /// the client can be ready before that answer.
    let waitUntilPagesFollowSince (medication: string) n (page: IPage) =
        task {
            do! page |> Browser.waitForTrailLineSince $"Loader FilterAnswered %s{medication}" n
            do! page |> Browser.waitUntilReady
        }


    /// Waits until the answer to a filter with the medication has landed and the client is ready, as
    /// waitUntilPagesFollowSince does from the first step.
    let waitUntilPagesFollow medication page = page |> waitUntilPagesFollowSince medication 0


    /// Removes the zero-width space that an empty select shows, and the white space around the text.
    let withoutEmptyMark (text: string) = text.Replace("\u200b", "").Trim()


    /// Returns the text a list field of the page shown with the label shows, without the zero-width space of an empty
    /// select.
    let shownField label (page: IPage) =
        task {
            let! text = page |> Ui.pageField label |> Ui.shownText
            return text |> withoutEmptyMark
        }


    /// Returns the text the Prescribe filter with the test id shows, without the zero-width space of an empty select.
    let shownFilter testId (page: IPage) =
        task {
            let! text = page |> Prescribe.filter testId |> Ui.shownText
            return text |> withoutEmptyMark
        }


    /// Returns the value of the first property with the name in a request body, searched through every object and
    /// array of the body, or an empty text when the property is absent or has no value. A formulary request names its
    /// options as well as its choices, so a choice is read from its own property, such as Indication; the patient data
    /// are read the same way, such as Weight.
    let propertyIn (name: string) (body: string) =
        let rec find (node: JsonNode) =
            match node with
            | :? JsonObject as o when o.ContainsKey name -> Some o[name]
            | :? JsonObject as o -> o |> Seq.tryPick (fun kv -> kv.Value |> Option.ofObj |> Option.bind find)
            | :? JsonArray as a -> a |> Seq.tryPick (Option.ofObj >> Option.bind find)
            | _ -> None

        match body |> JsonNode.Parse |> Option.ofObj |> Option.bind find with
        | Some(null) -> ""
        | Some(value: JsonNode) -> value.ToJsonString().Trim('"')
        | None -> ""


    /// Returns the number of choices that a trail line describes as a number followed by choices, after the text
    /// that starts the description, such as SeedWorkbench formulary.
    let choicesAfter (text: string) (line: string) =
        let rest = line.Substring(line.IndexOf text + text.Length).TrimStart()
        rest.Split(' ')[0] |> int


    /// Returns the last trail line after step n that holds the text, or raises an exception that names the text.
    let lastLineWith text n (page: IPage) =
        task {
            let! lines = page |> Browser.linesWith text n

            match lines |> List.tryLast with
            | Some line -> return line
            | None -> return invalidOp $"no trail line after step %i{n} holds %s{text}"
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
                                do! page |> Ui.pickWeight "23"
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
                                do! pending |> Api.waitUntilHeld "processFormulary" h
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

                // The picks during the load are put aside, and only the latest is asked once the load has landed.
                testTask
                    "two filter picks during a held formulary load ask the formulary once more, with the second pick" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let contexts = page |> Api.count "processOrderContext"
                                let formulary = page |> Api.calls "processFormulary"
                                let! h = page |> Api.hold "processFormulary"
                                do! page |> Prescribe.pickMedication "paracetamol"
                                do! pending |> Api.waitUntilHeld "processFormulary" h

                                for n, testId, option in
                                    [
                                        2, "prescribe-route", "RECTAAL"
                                        3, "prescribe-indication", "Milde tot matige pijn; koorts"
                                    ] do
                                    do! page |> Ui.pick (page |> Prescribe.filter testId) option

                                    do!
                                        Browser.waitFor
                                            (fun () -> $"the pick of %s{option} is not sent")
                                            (fun () -> contexts () >= n)

                                    do! pending |> Api.waitUntilOnly "processFormulary"

                                h.Release()

                                do!
                                    Browser.waitFor
                                        (fun () -> "the formulary is not asked again")
                                        (fun () -> formulary.Count() >= 2)

                                do! page |> Browser.waitUntilReady
                                let bodies = formulary.Bodies()

                                bodies |> List.length |> Expect.equal "the formulary is asked once more" 2

                                bodies
                                |> List.map (fun b -> propertyIn "Route" b, propertyIn "Indication" b)
                                |> Expect.equal
                                    "the formulary is asked with the medication pick, then with the second pick only"
                                    [ "", ""; "RECTAAL", "Milde tot matige pijn; koorts" ]
                            }
                        )
                }

                // A patient data update clears both list filters and asks both pages again for the new data. The
                // workbench answer for the new data asks the pages once more. Only the emergency list has rows in the
                // test rules, so only its filter can be set.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a patient data update asks both pages for the new data and clears the list filters" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! page = ctx |> Launch.launch "prescriber"
                                do! page |> Launch.showPage "el"
                                do! page |> Ui.pick (page |> Ui.pageField "Filter") "reanimatie"
                                do! page.Keyboard.PressAsync "Escape"
                                let! filtered = page |> shownField "Filter"
                                do! page |> Ui.showPage "Formulary"
                                do! page |> Ui.openPatientPanel
                                let formulary = page |> Api.count "processFormulary"
                                let parenteralia = page |> Api.calls "processParenteralia"
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pickWeight "23"
                                do! page |> Browser.waitForTrailLineSince "Loader PatientSet" step
                                do! page |> Browser.waitUntilReady
                                let! patientSet = page |> lastLineWith "Loader PatientSet" step
                                let! loads = page |> Browser.linesWith "FetchFormulary" step
                                do! page |> Ui.showPage "Emergency List"
                                let! cleared = page |> shownField "Filter"

                                filtered |> Expect.equal "the emergency list filter is set" "reanimatie"

                                patientSet
                                |> Expect.stringContains
                                    "the patient set asks the formulary for the new weight"
                                    "FetchFormulary 0 choices patient 10.0 y 23.0 kg"

                                patientSet
                                |> Expect.stringContains
                                    "the patient set asks the parenteralia page"
                                    "FetchParenteralia"

                                loads
                                |> List.filter (fun l -> not (l.Contains "23.0 kg"))
                                |> Expect.isEmpty "every formulary load is for the new weight"

                                formulary ()
                                |> Expect.equal "the formulary is loaded as often as asked" loads.Length
                                parenteralia.Count() > 0 |> Expect.isTrue "the parenteralia page is loaded"

                                parenteralia.Bodies()
                                |> List.map (propertyIn "Weight" >> propertyIn "Measured")
                                |> Expect.allEqual "every parenteralia load is for the new weight of 23000 g" "23000"

                                cleared |> Expect.equal "the emergency list filter is cleared" ""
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


    /// Picks the first option of the list field of the page shown with the label and waits until the client is
    /// ready. Returns the option picked.
    let pickFirst label (page: IPage) =
        task {
            do! (page |> Ui.pageField label).ClickAsync()
            let option = page.GetByRole(AriaRole.Option).First
            let! text = option.InnerTextAsync()
            do! option.ClickAsync()
            do! page |> Browser.waitUntilReady
            return text.Trim()
        }


    /// Returns the dose type the Formulary page shows, or an empty text for none.
    let doseType (page: IPage) =
        task {
            let! text =
                page.Locator(Part.selector Part.Page).Locator("[role=combobox][id='Dose types']").InnerTextAsync()
            return text |> withoutEmptyMark
        }


    let pageChanges =
        testList
            "Page changes"
            [
                testTask "a formulary change puts its choices on the parenteralia page and in the workbench" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "fm")
                                do! page |> Ui.pick (page |> Ui.pageField "Medications") amphotericin
                                do! page |> waitUntilPagesFollow amphotericin
                                let! step = page |> Browser.lastStep
                                let! indication = page |> pickFirst "Indications"
                                do! page |> Browser.waitForTrailLineSince "Loader FilterAnswered" step
                                do! page |> Browser.waitUntilReady
                                let! changed = page |> lastLineWith "Loader FormularyChanged" step
                                let choices = changed |> choicesAfter "Loader FormularyChanged"
                                do! page |> Ui.showPage "Parenteralia"
                                let! parMedication = page |> shownField "Medications"
                                let! parRoute = page |> shownField "Routes"
                                do! page |> Ui.showPage "Prescribe"
                                let! medication = page |> shownFilter "prescribe-medication"
                                let! route = page |> shownFilter "prescribe-route"
                                let! prescribeIndication = page |> shownFilter "prescribe-indication"

                                choices >= 4 |> Expect.isTrue "the formulary holds four choices or more"

                                changed
                                |> Expect.stringContains
                                    "the workbench is seeded with every choice of the formulary"
                                    $"SeedWorkbench formulary %i{choices} choices"

                                parMedication
                                |> Expect.equal "the parenteralia page has the medication" amphotericin
                                parRoute |> Expect.equal "the parenteralia page has the route" "INTRAVENEUS"
                                medication |> Expect.equal "the workbench has the medication" amphotericin
                                route |> Expect.equal "the workbench has the route" "INTRAVENEUS"
                                prescribeIndication
                                |> Expect.equal "the workbench has the indication" indication
                            }
                        )
                }

                // Without a patient no workbench answer follows the change, so the parenteralia page has the
                // choices only from the formulary change itself.
                testTask "a formulary change without a patient puts its choices on the parenteralia page" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient "/patient?pag=fm&dsc=n"
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pick (page |> Ui.pageField "Medications") amphotericin
                                do! page |> Browser.waitForTrailLineSince "Loader FormularyChanged" step
                                do! page |> Browser.waitUntilReady
                                let! changed = page |> lastLineWith "Loader FormularyChanged" step
                                do! page |> Ui.showPage "Parenteralia"
                                let! medication = page |> shownField "Medications"

                                changed.Contains "SeedWorkbench" |> Expect.isFalse "the workbench is not seeded"
                                medication
                                |> Expect.equal "the parenteralia page has the medication" amphotericin
                            }
                        )
                }

                // The parenteralia page takes over the medication and the route of the formulary choice and offers
                // no other, so the test deletes its choices first and then picks the medication again.
                testTask "a parenteralia change clears the formulary indication and dose type and seeds the workbench" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "fm")
                                do! page |> Ui.pick (page |> Ui.pageField "Medications") "paracetamol"
                                do! page |> waitUntilPagesFollow "paracetamol"
                                let! step = page |> Browser.lastStep
                                let! picked = page |> pickFirst "Indications"
                                do! page |> Browser.waitForTrailLineSince "Loader FormularyChanged" step
                                do! page |> Browser.waitUntilReady
                                let! pickedDoseType = page |> doseType
                                do! page |> Ui.showPage "Parenteralia"
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.clickPageButton "Delete"
                                do! page |> Browser.waitForTrailLineSince "Loader FilterAnswered" step
                                do! page |> Browser.waitUntilReady
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pick (page |> Ui.pageField "Medications") "paracetamol"
                                do! page |> waitUntilPagesFollowSince "paracetamol" step
                                let! changed = page |> lastLineWith "Loader ParenteraliaChanged" step
                                let choices = changed |> choicesAfter "Loader ParenteraliaChanged"
                                do! page |> Ui.showPage "Formulary"
                                let! medication = page |> shownField "Medications"
                                let! indication = page |> shownField "Indications"
                                let! doseTypeAfter = page |> doseType
                                do! page |> Ui.showPage "Prescribe"
                                let! prescribeMedication = page |> shownFilter "prescribe-medication"
                                let! prescribeIndication = page |> shownFilter "prescribe-indication"

                                picked <> "" |> Expect.isTrue "the formulary had an indication"
                                pickedDoseType <> "" |> Expect.isTrue "the formulary had a dose type"
                                changed
                                |> Expect.stringContains
                                    "the workbench is seeded with the parenteralia choices only"
                                    $"SeedWorkbench parenteralia %i{choices} choices"

                                changed
                                |> Expect.stringContains
                                    "the formulary is asked without indication and dose type"
                                    $"FetchFormulary %i{choices} choices"

                                medication |> Expect.equal "the formulary keeps the medication" "paracetamol"
                                indication |> Expect.equal "the formulary has no indication" ""
                                doseTypeAfter |> Expect.equal "the formulary has no dose type" ""
                                prescribeMedication
                                |> Expect.equal "the workbench has the medication" "paracetamol"
                                prescribeIndication |> Expect.equal "the workbench has no indication" ""
                            }
                        )
                }

            ]


    [<Tests>]
    let tests = testList "Pages follow" [ filterAnswers; singleOption; pageChanges ]
