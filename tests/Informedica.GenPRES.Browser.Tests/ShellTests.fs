namespace Informedica.GenPRES.Browser.Tests


/// The shell suite: the pages of the side menu, the hospital and the language of the title bar, and the disclaimer.
module ShellTests =


    open System
    open System.Text.RegularExpressions
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The labels of the side menu items that show a page without a login, in the order of the menu, each with the
    /// name of the page in the title bar.
    let menuPages =
        [
            "Emergency List", "Emergency List"
            "Continuous Medication", "Continuous Medication"
            "Prescribe", "Prescribe"
            "Nutrition", "Nutrition"
            "Order Plan", "Order Plan"
            "Interactions", "Interactions"
            "Formulary", "Formulary"
            "Parenteralia", "Parenteralia"
            "Help and FAQ", "FAQ"
        ]


    /// Whether the side menu item with the label takes no click.
    let menuItemDisabled label (page: IPage) =
        task {
            let! disabled = (page |> Ui.menuItem label).GetAttributeAsync "aria-disabled"
            return disabled = "true"
        }


    /// Returns the text of the title bar.
    let titleBar (page: IPage) = page.Locator(Part.selector Part.TitleBar).InnerTextAsync()


    /// Waits until the title bar holds the title and the side menu marks the item with the label, which shows that the
    /// page shows. On a timeout, raises a TimeoutException with the title bar and the marked item.
    let waitUntilShown (label: string) (title: string) (page: IPage) =
        task {
            let script =
                "([bar, menu, label, title]) => (document.querySelector(bar)?.innerText ?? '').includes(title) "
                + "&& (document.querySelector(menu + ' .Mui-selected')?.innerText ?? '').trim() === label"

            let args =
                [|
                    box (Part.selector Part.TitleBar)
                    box (Part.selector Part.SideMenu)
                    box label
                    box title
                |]

            try
                let! _ = page.WaitForFunctionAsync(script, args)
                ()
            with :? TimeoutException ->
                let! bar = page |> titleBar
                let! marked =
                    page.EvaluateAsync<string>(
                        "menu => document.querySelector(menu + ' .Mui-selected')?.innerText ?? 'none'",
                        Part.selector Part.SideMenu
                    )

                return
                    raise (TimeoutException $"the page %s{label} does not show: title bar %s{bar}, marked %s{marked}")
        }


    /// Clicks logout in the title bar and waits until the client is ready.
    let logout (page: IPage) =
        task {
            do! (page |> Admin.titleBarButton "logout").ClickAsync()
            do! page |> Browser.waitUntilReady
        }


    let pages =
        testList
            "Pages"
            [
                testTask "each page of the side menu shows when it is chosen" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "el")

                                // The test starts on the Emergency List, the first item, so the pages are chosen in
                                // reverse order and each choice changes the page.
                                for label, title in menuPages |> List.rev do
                                    do! page |> Ui.showPage label
                                    do! page |> waitUntilShown label title
                            }
                        )
                }

                testTask "the Settings page shows only after a login, and a logout from it leaves it" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let! beforeLogin = page |> menuItemDisabled "Settings"
                                do! page |> Admin.login
                                let! afterLogin = page |> menuItemDisabled "Settings"
                                do! page |> Ui.showPage "Settings"
                                do! page |> waitUntilShown "Settings" "Settings"
                                do! page |> logout
                                do! page |> waitUntilShown "Emergency List" "Emergency List"
                                let! afterLogout = page |> menuItemDisabled "Settings"

                                beforeLogin |> Expect.isTrue "Settings takes no click without a login"
                                afterLogin |> Expect.isFalse "Settings takes a click after a login"
                                afterLogout |> Expect.isTrue "Settings takes no click after the logout"
                            }
                        )
                }

                testTask "the Formulary and Parenteralia pages ask their load on each show, other pages never" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Browser.noPatientRoute
                                do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                let! step = page |> Browser.lastStep
                                let formulary = page |> Api.count "processFormulary"
                                let parenteralia = page |> Api.count "processParenteralia"

                                let shown label =
                                    task {
                                        do! page |> Ui.showPage label
                                        do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                        return formulary (), parenteralia ()
                                    }

                                let! afterPrescribe = shown "Prescribe"
                                let! afterFormulary = shown "Formulary"
                                let! afterParenteralia = shown "Parenteralia"
                                let! formularyAgain = shown "Formulary"
                                let! parenteraliaAgain = shown "Parenteralia"
                                let! shownLines = page |> Browser.linesWith "PageShown" step

                                afterPrescribe |> Expect.equal "the Prescribe page asks neither load" (0, 0)
                                afterFormulary
                                |> Expect.equal "the Formulary page asks the formulary once" (1, 0)

                                afterParenteralia
                                |> Expect.equal "the Parenteralia page asks the parenteralia once" (1, 1)

                                formularyAgain
                                |> Expect.equal "the Formulary page asks the formulary again when shown again" (2, 1)

                                parenteraliaAgain
                                |> Expect.equal
                                    "the Parenteralia page asks the parenteralia again when shown again"
                                    (2, 2)

                                [ "Formulary"; "Parenteralia" ]
                                |> List.filter (fun p ->
                                    not (shownLines |> List.exists (fun l -> l.Contains $"Loader PageShown %s{p}"))
                                )
                                |> Expect.isEmpty "the trail shows each page shown to the loader"
                            }
                        )
                }
            ]


    /// The button that accepts the disclaimer, in any language of the localization. A gate over the disclaimer hides
    /// it from the roles a locator finds, so the button is found among the hidden elements as well.
    let disclaimerAcceptAnyLanguage (page: IPage) =
        page.GetByRole(
            AriaRole.Button,
            PageGetByRoleOptions(
                NameRegex = Regex "^(I understand|Ik heb dit begrepen|Je comprends|Ich verstehe|Entiendo|Capisco)$",
                IncludeHidden = true
            )
        )


    /// Whether the disclaimer shows once the network is idle.
    let disclaimerShown (page: IPage) =
        task {
            do! page.WaitForLoadStateAsync LoadState.NetworkIdle
            return! (page |> disclaimerAcceptAnyLanguage).IsVisibleAsync()
        }


    let titleBarChoices =
        testList
            "Title bar"
            [
                testTask "a hospital pick shows the disclaimer again and asks the lists of that hospital" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "el")
                                let! before = page |> disclaimerShown
                                let! barBefore = page |> titleBar
                                let lists = page |> Api.calls "getEmergencyList"
                                do! page |> Ui.pickHospital "AMC"
                                let! shownAgain =
                                    page
                                    |> disclaimerAcceptAnyLanguage
                                    |> Browser.reaches WaitForSelectorState.Visible

                                if shownAgain then
                                    do! (page |> disclaimerAcceptAnyLanguage).ClickAsync()

                                do! page |> Browser.waitUntilReady
                                let! after = page |> disclaimerShown
                                let! bar = page |> titleBar
                                let! rows = page.Locator(Part.selector Part.Page).Locator("[role=row]").CountAsync()

                                before |> Expect.isFalse "the url turns the disclaimer off"

                                barBefore.Contains "AMC"
                                |> Expect.isFalse "the title bar does not show the hospital before the pick"

                                shownAgain |> Expect.isTrue "the hospital pick shows the disclaimer again"
                                after |> Expect.isFalse "accepting the disclaimer hides it"
                                bar |> Expect.stringContains "the title bar shows the hospital" "AMC"

                                lists.Bodies()
                                |> List.tryLast
                                |> Expect.wantSome "the emergency list is asked again"
                                |> Expect.stringContains "the emergency list is asked for the hospital" "\"AMC\""

                                (rows, 1)
                                |> Expect.isGreaterThan "the emergency list shows rows besides the header"
                            }
                        )
                }

                testTask "an alert on screen follows a language switch" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient "/patient?pag=pr&med=paracetamol&dsc=n"
                                let! english = (page |> Ui.snackbar).InnerTextAsync()
                                do! page |> Ui.pickLanguage "Nederlands"
                                let! dutch =
                                    (page |> Ui.snackbar).GetByText "Voer patiëntgegevens in"
                                    |> Browser.reaches WaitForSelectorState.Visible

                                english
                                |> Expect.stringContains "the alert is in English first" "Enter patient data"

                                dutch |> Expect.isTrue "the alert is in Dutch after the switch"
                            }
                        )
                }
            ]


    let disclaimer =
        testList
            "Disclaimer"
            [
                testTask "the disclaimer shows for anonymous use, and once accepted not again on a page change" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient "/patient?pag=pr"
                                let! first = page |> disclaimerShown
                                do! (page |> disclaimerAcceptAnyLanguage).ClickAsync()
                                do! page |> Ui.showPage "Formulary"
                                let! afterPageChange = page |> disclaimerShown

                                first |> Expect.isTrue "the disclaimer shows at the page load"
                                afterPageChange
                                |> Expect.isFalse "the disclaimer does not show again on a page change"
                            }
                        )
                }

                // A launch url asks for the disclaimer, as it has no dsc=n, but the Session it opens is not anonymous.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a launched or resumed Session never shows the disclaimer" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                let! launched = app |> disclaimerShown
                                let! _ = app.ReloadAsync()
                                do! app |> Launch.waitUntilOpen
                                do! app |> Browser.waitUntilReady
                                let! resumed = app |> disclaimerShown

                                launched |> Expect.isFalse "a launched Session shows no disclaimer"
                                resumed |> Expect.isFalse "a resumed Session shows no disclaimer"
                            }
                        )
                }

                testTask "a refused launch never shows the disclaimer" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let! _ = page.GotoAsync(Browser.routeUrl "/session?refused=no-role")
                                do! page |> Browser.waitUntilLoaded [ "Localization" ]
                                do! page.Locator(Browser.gateSelector).WaitForAsync()
                                let! shown = page |> disclaimerShown
                                let! gate = page |> Browser.gateText

                                // A session url carries no language, so the gate is in the language of the server,
                                // Dutch for the test rules.
                                gate
                                |> Option.defaultValue ""
                                |> Expect.stringContains "the gate names the refusal" "U heeft geen rol in GenPRES"

                                shown |> Expect.isFalse "a refused launch shows no disclaimer"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Shell" [ pages; titleBarChoices; disclaimer ]
