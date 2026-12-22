namespace Informedica.GenPRES.Browser.Tests


/// The pharmacy suite: the pharmacy dialog shows the documents of the signed order plan and sends them. Every test
/// launches as a stub prescriber, so the tests run one after another in the group of the launches.
module PharmacyTests =


    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The sentence of the dialog after a send.
    let sent = "The documents were sent to the pharmacy."


    [<Tests>]
    let tests =
        testList
            "Pharmacy"
            [
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a signed order plan is shown as a PDF and sent, and a second send asks to confirm" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Pharmacy.launchWithTpn
                                do! app |> Signing.signPlan
                                do! app |> Pharmacy.openDialog
                                let! beforeChoice = (app |> Pharmacy.sendButton).IsDisabledAsync()
                                do! app |> Pharmacy.choose Pharmacy.picu
                                let! letter = app |> Pharmacy.pdfStart
                                do! app |> Pharmacy.send
                                do! app |> Pharmacy.waitForText sent
                                let! afterSend = (app |> Pharmacy.sendButton).IsDisabledAsync()

                                do! app |> Pharmacy.choose Pharmacy.nicu
                                do! app |> Pharmacy.waitForText "Sent before for this version"
                                let! overview = app |> Pharmacy.pdfStart

                                do! app |> Pharmacy.choose Pharmacy.picu
                                do! (app |> Pharmacy.dialog).GetByText("tpn.pdf").WaitForAsync()
                                do! app |> Pharmacy.send
                                do! app |> Pharmacy.waitForText "Send them again?"
                                do! app |> Pharmacy.send
                                do! app |> Pharmacy.waitForText sent

                                beforeChoice |> Expect.isTrue "nothing to send before a set is chosen"
                                letter |> Expect.equal "the TPN letter is a PDF" "%PDF-"
                                afterSend |> Expect.isTrue "the documents are sent once"
                                overview |> Expect.equal "the Werkbrief is a PDF" "%PDF-"
                            }
                        )
                }

                testSequencedGroup Launch.prescriberGroup
                <| testTask "the dialog warns only when the order plan has changes that are not signed" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let warning = "The order plan has changes that are not signed."
                                let! app = ctx |> Pharmacy.launchWithTpn
                                do! app |> Signing.signPlan
                                do! app |> Pharmacy.openDialog
                                do! app |> Pharmacy.waitForText "Choose the documents to show."
                                let! signed = (app |> Pharmacy.dialog).GetByText(warning).CountAsync()
                                do! app |> Pharmacy.close
                                do! (app |> OrderPlan.firstRowCheckbox).CheckAsync()
                                do! app |> OrderPlan.delete
                                do! app |> OrderPlan.confirmDelete
                                do! app |> Browser.waitUntilReady
                                do! app |> Pharmacy.openDialog
                                do! app |> Pharmacy.waitForText warning

                                signed |> Expect.equal "no warning for the order plan as signed" 0
                            }
                        )
                }

                testSequencedGroup Launch.prescriberGroup
                <| testTask "the dialog tells that the documents could not be made or that the send has no answer" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Pharmacy.launchWithTpn
                                do! app |> Signing.signPlan
                                do! app |> Pharmacy.openDialog
                                do! app |> Api.fail 1 "processPharmacy"
                                do! app |> Pharmacy.choose Pharmacy.picu
                                do! app |> Pharmacy.waitForText "The documents could not be made. Try again."
                                do! app |> Pharmacy.choose Pharmacy.picu
                                do! (app |> Pharmacy.pdfFrame).WaitForAsync()
                                do! app |> Api.fail 1 "processPharmacy"
                                do! app |> Pharmacy.send
                                do! app |> Pharmacy.waitForText "It is not known whether the documents were sent."
                                let! canSend = (app |> Pharmacy.sendButton).IsEnabledAsync()

                                canSend |> Expect.isTrue "the documents can be sent again"
                            }
                        )
                }

                // Paracetamol by suppository is on neither document of the NICU set.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a set without orders for the pharmacy is refused and cannot be sent" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                do! app |> Signing.signPlan
                                do! app |> Pharmacy.openDialog
                                do! app |> Pharmacy.choose Pharmacy.nicu
                                do!
                                    app
                                    |> Pharmacy.waitForText "The signed version has no orders for these documents."
                                let! cannotSend = (app |> Pharmacy.sendButton).IsDisabledAsync()
                                let! frames = (app |> Pharmacy.pdfFrame).CountAsync()

                                cannotSend |> Expect.isTrue "nothing to send"
                                frames |> Expect.equal "no document on screen" 0
                            }
                        )
                }

                // The dialog lies outside the memo of the Order Plan page. Checking an order shows that the count sees
                // a render of the table.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "the order plan table does not render while the dialog opens, sends and closes" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                do! ctx |> OrderPlan.countRenders
                                let! app = ctx |> Pharmacy.launchWithTpn
                                do! app |> Signing.signPlan
                                let! start = app |> OrderPlan.renders
                                do! (app |> OrderPlan.firstRowCheckbox).CheckAsync()
                                do! app |> Browser.waitUntilReady
                                let! before = app |> OrderPlan.renders
                                do! app |> Pharmacy.openDialog
                                do! app |> Pharmacy.choose Pharmacy.picu
                                do! (app |> Pharmacy.pdfFrame).WaitForAsync()
                                do! app |> Pharmacy.send
                                do! app |> Pharmacy.waitForText sent
                                do! app |> Pharmacy.close
                                do!
                                    (app |> Pharmacy.dialog)
                                        .WaitForAsync(LocatorWaitForOptions(State = WaitForSelectorState.Hidden))
                                do! app |> Browser.waitUntilReady
                                let! after = app |> OrderPlan.renders

                                before > start |> Expect.isTrue "checking an order renders the table"
                                after |> Expect.equal "the dialog does not render the table" before
                            }
                        )
                }
            ]
