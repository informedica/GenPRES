namespace Informedica.GenPRES.Browser.Tests


/// The admin suite: the login, the log files and their analysis, an expired token and the resource reload.
module AdminTests =


    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// Clicks reload resources on the Settings page and waits until the reload has landed and the client is ready.
    /// Returns the trail lines from the click on.
    let reload (page: IPage) =
        task {
            let! step = page |> Browser.lastStep
            do! page |> Ui.clickPageButton "reload resources"
            do! page |> Browser.waitForTrailLineSince "ReloadDone" step
            do! page |> Browser.waitUntilReady
            return! page |> Browser.linesSince step
        }


    let login =
        testList
            "Login"
            [
                testTask "a login with the password shows the Settings page with the resource files and the log files" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Admin.openSettings
                                let! shown = page |> Ui.shownPageOnceItReads "Settings"
                                let! resourceFiles = (page |> Admin.resourceFileRows).CountAsync()
                                let! files = (page |> Admin.logFileRows).CountAsync()
                                let! logout = (page |> Admin.titleBarButton "logout").CountAsync()

                                shown |> Expect.equal "the Settings page shows" "Settings"
                                resourceFiles |> Expect.equal "the Settings page lists the resource files" 7
                                files > 0 |> Expect.isTrue "the Settings page lists the log files"
                                logout |> Expect.equal "the title bar offers the logout" 1
                            }
                        )
                }

                testTask "a wrong password tells it is invalid and keeps the login dialog" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let! step = page |> Browser.lastStep
                                do! page |> Admin.submitPassword "wrong"
                                do! page |> Browser.waitForTrailLineSince "Admin Landed Login" step
                                do! page |> Browser.waitUntilReady
                                let! alert = (page |> Ui.snackbar).InnerTextAsync()
                                let! dialog = (page |> Ui.dialog).CountAsync()
                                let! logout = (page |> Admin.titleBarButton "logout").CountAsync()

                                alert
                                |> Expect.equal "the snackbar tells the password is invalid" "Invalid password"
                                dialog |> Expect.equal "the login dialog stays open" 1
                                logout |> Expect.equal "the title bar offers no logout" 0
                            }
                        )
                }

                testTask "an expired token logs out and leaves the Settings page" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Admin.openSettings
                                do! page |> Admin.expireToken
                                let! step = page |> Browser.lastStep
                                do! page |> Admin.refreshLogFiles
                                do! page |> Browser.waitForTrailLineSince "Shell LoggedOut" step
                                do! page |> Browser.waitUntilReady
                                let! shown = page |> Ui.shownPageOnceItReads "Emergency List"
                                let! login = (page |> Admin.titleBarButton "login").CountAsync()
                                let! error = (page |> Ui.errorBanner).InnerTextAsync()

                                error |> Expect.stringContains "the server refused the token" "Invalid token"
                                shown |> Expect.equal "the Emergency List shows" "Emergency List"
                                login |> Expect.equal "the title bar offers the login again" 1
                            }
                        )
                }
            ]


    let settings =
        testList
            "Settings page"
            [
                testTask "an analysis of a log file shows its report, and the Settings page waits until it lands" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Admin.openSettings

                                let! outcome =
                                    page
                                    |> Busy.whileHeld
                                        "processAdmin"
                                        (fun () -> task { do! (page |> Admin.logFileRows).First.ClickAsync() })
                                        pending

                                let report = page |> Ui.dialog
                                let! title = report.GetByRole(AriaRole.Heading).InnerTextAsync()
                                let! text = report.Locator("pre").InnerTextAsync()

                                outcome.WhileHeld
                                |> Expect.equal "the Settings page waits while the analysis runs" Admin.settingsParts

                                title |> Expect.equal "the report dialog shows" "Log Analysis Report"
                                text |> Expect.stringContains "the dialog shows the report" "ANALYSIS"
                            }
                        )
                }

                testTask "a picked file that matches no resource file gives a notice and asks no confirmation" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Admin.openSettings
                                do! page |> Admin.pickResourceFile "notes.txt"

                                let! notice =
                                    page.Locator(Part.selector Part.Page).GetByRole(AriaRole.Alert).InnerTextAsync()

                                let! dialogs = (page |> Ui.dialog).CountAsync()

                                notice
                                |> Expect.stringContains "the notice names the file" "notes.txt: no resource file"

                                dialogs |> Expect.equal "no confirmation shows" 0
                            }
                        )
                }

                testTask "a resource reload with a patient seeds the workbench again" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Admin.openSettingsForReload
                                let workbench = page |> Api.count "processOrderContext"
                                let! lines = page |> reload

                                workbench () |> Expect.equal "the seed asks the workbench once" 1

                                lines
                                |> List.exists (fun l -> l.Contains "Loader ResourcesReloaded -> SeedWorkbench reload")
                                |> Expect.isTrue "the reload seeds the workbench"

                                lines
                                |> List.exists (fun l -> l.Contains "OrderContext SeedFilter reload")
                                |> Expect.isTrue "the workbench takes the seed"
                            }
                        )
                }

                testTask "a resource reload without a patient loads the Formulary and Parenteralia pages again" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Browser.noPatientRoute
                                do! page |> Admin.openSettingsForReload
                                let formulary = page |> Api.count "processFormulary"
                                let parenteralia = page |> Api.count "processParenteralia"
                                let! lines = page |> reload

                                lines
                                |> List.exists (fun l ->
                                    l.Contains "Loader ResourcesReloaded -> FetchFormulary"
                                    && l.Contains "FetchParenteralia"
                                )
                                |> Expect.isTrue "the reload loads both pages"

                                lines
                                |> List.exists (fun l -> l.Contains "SeedWorkbench")
                                |> Expect.isFalse "the reload seeds no workbench"

                                formulary () |> Expect.equal "the formulary is loaded once" 1
                                parenteralia () |> Expect.equal "the parenteralia are loaded once" 1
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Admin" [ login; settings ]
