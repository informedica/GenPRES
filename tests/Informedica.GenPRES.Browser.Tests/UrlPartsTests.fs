namespace Informedica.GenPRES.Browser.Tests


/// The url parts suite: what the keys of a patient url and a session url give at a page load.
module UrlPartsTests =


    open System.Collections.Concurrent
    open System.Threading.Tasks
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The text of the warning the client logs for a patient url without a valid age.
    let patientWarning = "could not parse url to patient"


    /// Returns the label of the side menu item of the page shown, once the item reads label, and the language code
    /// the title bar shows.
    let shown label (page: IPage) =
        task {
            let! shownPage = page |> Ui.shownPageOnceItReads label
            let! language = page |> Ui.shownLanguage
            return shownPage, language
        }


    let patientUrl =
        testList
            "Patient url"
            [
                testTask "a url with every three-letter key opens its patient, page, language and medication" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do!
                                    page
                                    |> Browser.openRoute (Browser.patientKeys + "&pag=pr&lan=nl&med=paracetamol")
                                let! shownPage, language = page |> shown "Voorschrijven"
                                let! medication = page |> Prescribe.filter "prescribe-medication" |> Ui.shownText
                                do! page |> Ui.openPatientPanel
                                let! weight = page |> Ui.shownWeight

                                weight.Trim() |> Expect.equal "the url's weight shows" "22"
                                shownPage |> Expect.equal "the Prescribe page shows, in Dutch" "Voorschrijven"
                                language |> Expect.equal "the language is Dutch" "NL"
                                medication.Trim() |> Expect.equal "the url's medication is picked" "paracetamol"
                            }
                        )
                }

                testList
                    "each page code opens its page"
                    [
                        for code, label in
                            [
                                "el", "Emergency List"
                                "cm", "Continuous Medication"
                                "pr", "Prescribe"
                                "fm", "Formulary"
                                "pe", "Parenteralia"
                                "nu", "Nutrition"
                                "op", "Order Plan"
                                "ia", "Interactions"
                            ] do
                            // The test starts on another page, because a page the url does not give is the
                            // Emergency List. For el that also holds for a url without a page, so only the unit
                            // tests of the url parser can tell the el code apart.
                            testTask $"%s{code} opens %s{label}" {
                                do!
                                    Browser.withPage (fun page ->
                                        task {
                                            let start = if code = "fm" then "pr" else "fm"
                                            do! page |> Browser.openClient (Browser.patientRoute start)
                                            do! page |> UrlChange.apply (Browser.patientRoute code)
                                            let! shownPage = page |> Ui.shownPageOnceItReads label

                                            shownPage |> Expect.equal "the page of the code shows" label
                                        }
                                    )
                            }
                    ]

                // Settings has no page code, so a link cannot open it; a code the client does not know opens the
                // first page.
                testTask "a page code for Settings opens the Emergency List" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "se")
                                let! shownPage = page |> Ui.shownPageOnceItReads "Emergency List"

                                shownPage |> Expect.equal "the first page shows" "Emergency List"
                            }
                        )
                }

                testTask
                    "a url with the two-letter keys opens no patient, no page and no medication, and logs names only" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let warnings = ConcurrentQueue<IConsoleMessage>()

                                page.Console.Add(fun m ->
                                    if m.Type = "warning" && m.Text.StartsWith patientWarning then
                                        warnings.Enqueue m
                                )

                                do! page |> Browser.openClient "/patient?ad=10&wt=3500&pg=pr&md=paracetamol&dsc=n"
                                do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                let! shownPage = page |> Ui.shownPageOnceItReads "Emergency List"
                                // A medication read without a patient would raise this alert.
                                let! alerts = (page |> Ui.snackbar).CountAsync()
                                do! page |> Ui.openPatientPanel
                                let! weight = page |> Ui.shownWeight

                                // The second argument of the warning is the list of the parameter names.
                                let! logged =
                                    warnings
                                    |> Seq.map (fun m ->
                                        m.Args
                                        |> Seq.item 1
                                        |> fun names -> names.EvaluateAsync<string>("l => Array.from(l).join(',')")
                                    )
                                    |> Task.WhenAll

                                weight.Trim('\u200b', ' ') |> Expect.equal "no patient shows" ""
                                shownPage |> Expect.equal "the first page shows" "Emergency List"
                                alerts |> Expect.equal "no medication is read" 0
                                logged |> Expect.isNonEmpty "the url is logged"

                                for names in logged do
                                    names |> Expect.equal "the log names the parameters" "ad,dsc,lan,md,pg,wt"
                            }
                        )
                }

                testTask "a url with a medication and no patient drops the medication and says so" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient "/patient?pag=pr&med=paracetamol&dsc=n"
                                let! medication = page |> Prescribe.filter "prescribe-medication" |> Ui.shownText
                                let! alert = (page |> Ui.snackbar).InnerTextAsync()

                                medication.Trim('\u200b', ' ') |> Expect.equal "no medication is picked" ""
                                alert
                                |> Expect.stringContains "the snackbar asks for a patient" "Enter patient data"
                            }
                        )
                }
            ]


    let languageCodes =
        testList
            "Language codes"
            [
                // Each test starts in another language than the one of the code, so the code must change it.
                for code, shownCode in [ "en", "EN"; "nl", "NL"; "fr", "FR"; "de", "DE"; "es", "ES"; "it", "IT" ] do
                    testTask $"lan=%s{code} sets its language" {
                        do!
                            Browser.withPage (fun page ->
                                task {
                                    let start = if code = "en" then "fr" else "en"
                                    do! page |> Browser.openRoute (Browser.patientKeys + $"&lan=%s{start}")
                                    do! page |> UrlChange.apply (Browser.patientKeys + $"&lan=%s{code}")
                                    let! language = page |> Ui.shownLanguage

                                    language |> Expect.equal "the title bar shows the language" shownCode
                                }
                            )
                    }

                // A value that is not an ISO 639-1 code leaves the language as it was. The test starts in English,
                // which is neither the language of the server nor one a wrong reading of the value would give.
                for value in [ "du"; "gr"; "sp"; "Nederlands" ] do
                    testTask $"lan=%s{value} sets no language" {
                        do!
                            Browser.withPage (fun page ->
                                task {
                                    do! page |> Browser.openRoute (Browser.patientKeys + "&lan=en")
                                    do! page |> UrlChange.apply (Browser.patientKeys + $"&lan=%s{value}")
                                    let! language = page |> Ui.shownLanguage

                                    language |> Expect.equal "the language stays English" "EN"
                                }
                            )
                    }
            ]


    let sessionUrl =
        testList
            "Session url"
            [
                // A session url carries no language, so the gate is in the language of the server, Dutch for the
                // test rules.
                testTask "a refused launch shows the refusal on the gate and the address #/session" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let! _ = page.GotoAsync(Browser.routeUrl "/session?refused=no-role")
                                // The gate can show before the localization has landed, in the English the client
                                // falls back to.
                                do! page |> Browser.waitUntilLoaded [ "Localization" ]
                                do! page.Locator(Browser.gateSelector).WaitForAsync()
                                let! gate = page |> Browser.gateText

                                gate
                                |> Option.defaultValue ""
                                |> Expect.stringContains "the gate names the refusal" "U heeft geen rol in GenPRES"

                                page.Url
                                |> UrlChange.route
                                |> Expect.equal "the address is the session" "/session"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Url parts" [ patientUrl; languageCodes; sessionUrl ]
