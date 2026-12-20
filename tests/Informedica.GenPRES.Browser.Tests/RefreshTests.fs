namespace Informedica.GenPRES.Browser.Tests


/// The refresh suite: Refresh from the EHR reads the patient again and the order plan follows; the Order Plan page
/// opens the last signed order plan. Every test launches as a stub prescriber, so the tests run one after another in
/// the group of the launches.
module RefreshTests =


    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The trail text of an order plan call that recalculates the orders for new patient data.
    let planFollows = "CallPlan UpdatePatientData"


    /// Whether the Order Plan page shows the button that opens the last signed order plan.
    let lastSignedShown (page: IPage) =
        (page |> Ui.pageButton OrderPlan.lastSignedButton).IsVisibleAsync()


    let patientRefresh =
        testList
            "Patient refresh"
            [
                // The stub EHR gives the same data on every reading, so the weight edit in the panel stands in for a
                // weight that changed: the refresh brings back the weight of the EHR.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a refresh after a weight change keeps the orders and recalculates them" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                do! app |> Ui.openPatientPanel
                                let! ehrWeight = app |> Ui.shownWeight
                                do! app |> Ui.pickWeight "33"
                                do! app |> Browser.waitUntilReady
                                let! n = app |> Browser.lastStep
                                do! app |> Ui.refreshFromEhr
                                do! app |> Browser.waitForTrailLineSince planFollows n
                                do! app |> Browser.waitUntilReady
                                let! weight = app |> Ui.shownWeight
                                let! orders = app |> OrderPlan.orderCount
                                let! recalculations = app |> Browser.linesWith planFollows n

                                weight |> Expect.equal "the panel shows the weight of the EHR" ehrWeight
                                orders |> Expect.equal "the order stays" 1
                                recalculations |> Expect.hasLength "the order plan is recalculated once" 1
                            }
                        )
                }

                // A new order that is not signed yet stays through a refresh, and the refresh asks nothing. The stub
                // EHR gives the data the launch opened on, so the order plan has no new data to follow.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "a refresh with a new order keeps the order and opens no dialog" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                do! app |> Ui.openPatientPanel
                                let! n = app |> Browser.lastStep
                                do! app |> Ui.refreshFromEhr
                                do! app |> Browser.waitForTrailLineSince "PatientRefreshed" n
                                do! app |> Browser.waitUntilReady
                                let! dialogs = app.GetByRole(AriaRole.Dialog).CountAsync()
                                let! orders = app |> OrderPlan.orderCount

                                dialogs |> Expect.equal "no dialog opens" 0
                                orders |> Expect.equal "the new order stays" 1
                            }
                        )
                }
            ]


    let lastSigned =
        testList
            "Last signed order plan"
            [
                testSequencedGroup Launch.prescriberGroup
                <| testTask "the Order Plan page offers the last signed order plan only after a signature" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                let! before = app |> lastSignedShown
                                do! app |> Signing.signPlan
                                let! after = app |> lastSignedShown

                                before |> Expect.isFalse "no last signed order plan before the signature"
                                after |> Expect.isTrue "the last signed order plan after the signature"
                            }
                        )
                }

                // The signed order is changed by a step of its dose, and a second order is prescribed.
                testSequencedGroup Launch.prescriberGroup
                <| testTask "the last signed order plan shows the signed orders without the new and changed ones" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                let! app = ctx |> Launch.launchPatient "prescriber" (Signing.newPatientId ())
                                do! app |> Prescribe.prescribeParacetamolInLaunch
                                do! app |> Signing.signPlan
                                let! signedDose = (app |> OrderPlan.firstDoseCell).InnerTextAsync()
                                do! app |> OrderPlan.openDoseField
                                let! n = app |> Browser.lastStep
                                do! (app |> OrderPlan.cellStepUp).ClickAsync()
                                do! app |> Browser.waitForTrailLineSince "CallPlan" n
                                do! app |> Browser.waitUntilReady
                                do! app.Keyboard.PressAsync "Escape"
                                let! changedDose = (app |> OrderPlan.firstDoseCell).InnerTextAsync()
                                do! app |> Ui.showPage "Prescribe"
                                do! app |> Prescribe.pickFilter "prescribe-medication" "paracetamol"
                                do! app |> Prescribe.prescribeParacetamol
                                let! changedOrders = app |> OrderPlan.orderCount
                                do! app |> Ui.clickPageButton OrderPlan.lastSignedButton
                                do! app |> Browser.waitUntilReady
                                let! orders = app |> OrderPlan.orderCount
                                let! dose = (app |> OrderPlan.firstDoseCell).InnerTextAsync()

                                changedDose |> Expect.notEqual "the step changes the dose" signedDose
                                changedOrders |> Expect.equal "a second order is prescribed" 2
                                orders |> Expect.equal "the signed order alone" 1
                                dose |> Expect.equal "the signed dose" signedDose
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Refresh" [ patientRefresh; lastSigned ]
