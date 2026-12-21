namespace Informedica.GenPRES.Browser.Tests


/// The interactions suite: the Interactions page checks the medications it lists, the snackbar tells the number of
/// interactions found, and the notice is withdrawn when the interactions are gone.
module InteractionsTests =


    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// A vitamin K antagonist, which interacts with cotrimoxazol in the interaction data.
    let acenocoumarol = "acenocoumarol"


    /// An antibiotic, which interacts with acenocoumarol in the interaction data.
    let cotrimoxazol = "cotrimoxazol"


    /// A medication that interacts with neither acenocoumarol nor cotrimoxazol in the interaction data.
    let acetylsalicylzuur = "acetylsalicylzuur"


    /// The text of the snackbar for one interaction found, in English.
    let oneFound = "1 interaction(s) found."


    /// The text of the snackbar for a failed request, in English.
    let requestFailed = "Something went wrong; reload the page."


    /// Waits until the client has handled a change of the medications of the Interactions page made after step n,
    /// with the answer of the check when the change asks one, and the client is ready.
    let waitUntilChecked n (page: IPage) =
        task {
            do! page |> Browser.waitForTrailLineSince "Loader CheckInteractions" n
            let! asked = page |> Browser.linesWith "FetchInteractions check" n

            if not asked.IsEmpty then
                do! page |> Browser.waitForTrailLineSince "Loader Landed Interactions check" n

            do! page |> Browser.waitUntilReady
        }


    /// Adds the medication to the medications of the Interactions page and waits until it is checked, as
    /// waitUntilChecked does.
    let addMedication medication (page: IPage) =
        task {
            let! n = page |> Browser.lastStep
            do! page |> Ui.pick (page |> Ui.pageField "Medication") medication
            do! page |> waitUntilChecked n
        }


    /// The chip of the medication among the medications of the Interactions page.
    let chip (medication: string) (page: IPage) =
        page
            .Locator(Part.selector Part.Page)
            .Locator(".MuiChip-root")
            .Filter(LocatorFilterOptions(HasText = medication))


    /// Removes the medication from the medications of the Interactions page with the delete icon of its chip, and
    /// waits until the rest is checked, as waitUntilChecked does.
    let removeMedication medication (page: IPage) =
        task {
            let! n = page |> Browser.lastStep

            do! (page |> chip medication).Locator(".MuiChip-deleteIcon").ClickAsync()

            do! page |> waitUntilChecked n
        }


    /// Returns the text of the snackbar, or None when no snackbar shows.
    let snackbarText (page: IPage) =
        task {
            let snackbar = page |> Ui.snackbar

            match! snackbar.CountAsync() with
            | 0 -> return None
            | _ ->
                let! text = snackbar.InnerTextAsync()
                return Some(text.Trim())
        }


    /// Waits until the snackbar has closed, which leaves its box in the page until its exit transition ends.
    let waitUntilSnackbarClosed (page: IPage) =
        task { do! (page |> Ui.snackbar).WaitForAsync(LocatorWaitForOptions(State = WaitForSelectorState.Detached)) }


    /// Opens the Interactions page for the test patient and adds acenocoumarol and cotrimoxazol, which interact once.
    let openWithInteraction (page: IPage) =
        task {
            do! page |> Browser.openClient (Browser.patientRoute "ia")
            do! page |> addMedication acenocoumarol
            do! page |> addMedication cotrimoxazol
        }


    /// The generic of cotrimoxazol in the test rules, which the interaction data knows by trimethoprim.
    let cotrimoxazolGeneric = "trimethoprim/sulfamethoxazol"


    /// Prescribes oral cotrimoxazol suspension for a bacterial infection, a single scenario of the test rules, from
    /// the Prescribe page, and waits until the client is ready on the Order Plan page.
    let prescribeCotrimoxazol (page: IPage) =
        task {
            do! page |> Browser.openClient (Browser.patientRoute "pr")
            do! page |> Prescribe.pickFilter "prescribe-medication" cotrimoxazolGeneric
            do! page |> Browser.waitForTrailLine "Loader FilterAnswered"
            do! page |> Browser.waitUntilReady
            do! page |> Prescribe.pickFilter "prescribe-route" "ORAAL"
            do! page |> Prescribe.pickFilter "prescribe-indication" "Bacteriele infecties"
            do! page |> Prescribe.pickFilter "prescribe-form" "suspensie voor oraal gebruik"
            do! page |> Prescribe.edit
            do! page |> Prescribe.ok
            do! page |> Prescribe.prescribe
            do! page |> Browser.waitUntilReady
        }


    let notice =
        testList
            "Notice"
            [
                testTask "two interacting medications show the interaction and warn with the number found" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> openWithInteraction
                                let! alert = page |> snackbarText
                                let! n = (page |> Ui.tableRows).CountAsync()

                                alert |> Expect.equal "the snackbar tells one interaction found" (Some oneFound)
                                n |> Expect.equal "the table shows one interaction" 1
                            }
                        )
                }

                // The interaction data has no interaction between two medications of the test rules, so the order
                // plan holds one of the two interacting medications and the page adds the other.
                testTask "an order plan with an interacting order warns with the number found" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> prescribeCotrimoxazol
                                do! page |> Ui.showPage "Interactions"
                                do! page |> addMedication acenocoumarol
                                let! alert = page |> snackbarText
                                let! n = (page |> Ui.tableRows).CountAsync()

                                let! planChip = (page |> chip cotrimoxazolGeneric).CountAsync()

                                planChip |> Expect.equal "the page lists the medication of the order plan" 1
                                alert |> Expect.equal "the snackbar tells one interaction found" (Some oneFound)
                                n |> Expect.equal "the table shows one interaction" 1
                            }
                        )
                }

                testTask "a medication removed until one is left withdraws the notice and clears the rows" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> openWithInteraction
                                let! step = page |> Browser.lastStep
                                do! page |> removeMedication cotrimoxazol
                                do! page |> waitUntilSnackbarClosed
                                let! n = (page |> Ui.tableRows).CountAsync()
                                let! withdrawn = page |> Browser.linesWith "WithdrawInteractionsFound" step

                                n |> Expect.equal "the table shows no interaction" 0
                                withdrawn |> Expect.isNonEmpty "the trail shows the notice withdrawn"
                            }
                        )
                }

                testTask "a check without interactions withdraws the notice and clears the rows" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> openWithInteraction
                                do! page |> addMedication acetylsalicylzuur
                                let! step = page |> Browser.lastStep
                                do! page |> removeMedication cotrimoxazol
                                let! asked = page |> Browser.linesWith "FetchInteractions check" step
                                do! page |> waitUntilSnackbarClosed
                                let! n = (page |> Ui.tableRows).CountAsync()
                                let! withdrawn = page |> Browser.linesWith "WithdrawInteractionsFound" step
                                let! noneFound = page.GetByText("No interactions found").CountAsync()

                                asked |> List.length |> Expect.equal "the two medications left are checked" 1
                                n |> Expect.equal "the table shows no interaction" 0
                                noneFound |> Expect.equal "the page says no interactions are found" 1
                                withdrawn |> Expect.isNonEmpty "the trail shows the notice withdrawn"
                            }
                        )
                }

                // A failed check shows its own alert on the snackbar. The next check finds no interactions and
                // withdraws the notice, which no longer shows, so the alert of the failure stays.
                testTask "another alert shown after the notice stays when the notice is withdrawn" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> openWithInteraction
                                do! page |> Api.fail 1 "processInteraction"
                                do! page |> addMedication acetylsalicylzuur
                                let! failed = page |> snackbarText
                                let! step = page |> Browser.lastStep
                                do! page |> removeMedication cotrimoxazol
                                let! alert = page |> snackbarText
                                let! withdrawn = page |> Browser.linesWith "WithdrawInteractionsFound" step

                                failed |> Expect.equal "the failed check shows its alert" (Some requestFailed)
                                withdrawn |> Expect.isNonEmpty "the trail shows the notice withdrawn"
                                alert |> Expect.equal "the alert of the failure stays" (Some requestFailed)
                            }
                        )
                }
            ]


    let checkedAgain =
        testList
            "Checked again"
            [
                testTask "the rows shown stay while the medications are checked again" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                do! page |> openWithInteraction
                                let! h = page |> Api.hold "processInteraction"
                                do! page |> Ui.pick (page |> Ui.pageField "Medication") acetylsalicylzuur
                                do! pending |> Api.waitUntilHeld "processInteraction" h
                                let! whileHeld = (page |> Ui.tableRows).CountAsync()
                                h.Release()
                                do! page |> Browser.waitUntilReady
                                let! after = (page |> Ui.tableRows).CountAsync()

                                whileHeld |> Expect.equal "the interaction shows while the check is held" 1
                                after |> Expect.equal "the interaction shows after the answer" 1
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Interactions" [ notice; checkedAgain ]
