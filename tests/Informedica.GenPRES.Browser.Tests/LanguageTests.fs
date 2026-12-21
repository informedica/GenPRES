namespace Informedica.GenPRES.Browser.Tests


/// The language suite: a language picked in the title bar, and how long the pick holds.
module LanguageTests =


    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    [<Tests>]
    let tests =
        testList
            "Language"
            [
                testTask "a language picked in the title bar changes the labels on the page" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let! before = page |> Ui.shownPageOnceItReads "Prescribe"
                                do! page |> Ui.pickLanguage "Nederlands"
                                do! page |> Browser.waitUntilReady
                                let! after = page |> Ui.shownPageOnceItReads "Voorschrijven"
                                let! language = page |> Ui.shownLanguage

                                before |> Expect.equal "the label is English first" "Prescribe"
                                after |> Expect.equal "the label is Dutch after the pick" "Voorschrijven"
                                language |> Expect.equal "the title bar shows Dutch" "NL"
                            }
                        )
                }

                testTask "a language change shows the disclaimer again" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                let! before = (page |> Ui.disclaimerAccept "I understand").IsVisibleAsync()
                                do! page |> Ui.pickLanguage "Nederlands"
                                let accept = page |> Ui.disclaimerAccept "Ik heb dit begrepen"
                                let! shown = accept |> Browser.reaches WaitForSelectorState.Visible
                                do! accept.ClickAsync()
                                let! hidden = accept |> Browser.reaches WaitForSelectorState.Hidden

                                before |> Expect.isFalse "the url turns the disclaimer off"
                                shown |> Expect.isTrue "the disclaimer shows again, in Dutch"
                                hidden |> Expect.isTrue "accepting it hides it"
                            }
                        )
                }

                testTask "a picked language holds over a url without a language, and a later url language wins" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Ui.pickLanguage "Deutsch"
                                do! (page |> Ui.disclaimerAccept "Ich verstehe").ClickAsync()
                                do! page |> Browser.waitUntilReady
                                do! page |> Browser.openRoute (Browser.patientRoute "fm")
                                let! afterUrl = page |> Ui.shownLanguage
                                let! shownPage = page |> Ui.shownPageOnceItReads "Formel"
                                do! page |> Browser.openRoute (Browser.patientRoute "fm" + "&lan=fr")
                                let! afterLan = page |> Ui.shownLanguage

                                shownPage |> Expect.equal "the url's page shows, in German" "Formel"
                                afterUrl |> Expect.equal "the pick holds over a url without a language" "DE"
                                afterLan |> Expect.equal "a later url language wins" "FR"
                            }
                        )
                }
            ]
