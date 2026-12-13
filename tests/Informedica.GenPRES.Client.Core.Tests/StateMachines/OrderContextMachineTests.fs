module Informedica.GenPRES.Client.Core.Tests.StateMachines.OrderContextMachineTests

open Informedica.GenPRES.Client.Core.Helpers
open Informedica.GenPRES.Client.Core.StateMachines
open Informedica.GenPRES.Client.Core.Tests
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Api
open FilterSeed
open OrderContextMachine


module Fixtures =

    let ten = { Informedica.GenPRES.Shared.Models.PatientData.Age.ageZero with Age.Years = 10<year> }

    /// The data a context carries, and the patient it is: an age makes the draft a patient.
    let draft = { Informedica.GenPRES.Shared.Models.PatientData.empty with Age = Some ten }

    let asPatient (dto: PatientData) =
        match dto |> Informedica.GenPRES.Shared.Models.PatientData.validate with
        | Ok pat -> pat
        | Error err -> invalidOp $"the fixture is no patient: %A{err}"

    let patient = draft |> asPatient
    let otherDraft = { draft with Department = Some "other" }
    let other = otherDraft |> asPatient

    let empty = OrderContextState.emptyMedication patient

    let paracetamol = { empty with OrderContext.Filter.Generic = Some "paracetamol" }

    let noPatientData = OrderContextState.noPatientData

    let settledFor = OrderContextState.evaluated
    let settled = settledFor patient

    /// A command under way over the context sent; the one in the workbench is what a failed change goes back to.
    let inFlightFor = OrderContextState.changing
    let inFlight = inFlightFor patient

    /// The context evaluated as it is: a reload's seed, which changes nothing.
    let asIs = OrderViewCommand.SeedFilter(SeedSource.Reload, None, None, None, None, None)

    /// An evaluation under way: the context evaluated as it is.
    let evaluatingFor pat = inFlightFor pat asIs

    let evaluating = evaluatingFor patient

    let opening = OrderContextState.opening

    let shown = settled paracetamol

    /// A failure: told; the pages keep what they show.
    let restored (_: OrderContext) errs = [ OrderContextEffect.TellError errs ]

    /// The call of a command over a context.
    let callContext (cmd, ctx, request) =
        OrderContextEffect.CallContext(OrderContextCommand.Command(cmd, ctx), request)

    /// An evaluation of the context: the call; the pages follow its answer.
    let evaluated (ctx: OrderContext) request = [ callContext (asIs, ctx, request) ]

    /// A patient change: the clear over the empty context of the patient; the pages follow its
    /// answer.
    let patientChanged pat request =
        [
            callContext (OrderViewCommand.ClearAllFilterProperty, OrderContextState.emptyMedication pat, request)
        ]

    /// A command over a context: the call; the pages follow its answer.
    let replacing cmd (ctx: OrderContext) request = [ callContext (cmd, ctx, request) ]

    /// The pages put on the filter of an answer.
    let synced (ctx: OrderContext) = [ OrderContextEffect.SyncPages ctx.Filter ]

    /// The url's paracetamol.
    let urlSeed =
        {
            Source = SeedSource.Url
            Indication = None
            Generic = Some "paracetamol"
            Route = None
            Form = None
            DoseType = None
        }

    let transition = OrderContextState.transition


open Fixtures


[<Tests>]
let tests =
    testList
        "OrderContextState.transition"
        [
            testList
                "the patient"
                [
                    test "a patient set evaluates the empty workbench under the request; the answer shows it" {
                        let loading, effects =
                            transition (OrderContextMsg.PatientDataChanged(Some patient, "r-1")) noPatientData

                        loading |> Expect.equal "loading" (opening patient "r-1")

                        effects
                        |> Expect.equal
                            "the empty workbench evaluated"
                            [ callContext (OrderViewCommand.ClearAllFilterProperty, empty, "r-1") ]

                        transition
                            (OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(paracetamol, [||]))))
                            loading
                        |> Expect.equal "shown, the pages on its filter" (settled paracetamol, synced paracetamol)
                    }

                    test
                        "a patient changed clears the selection and evaluates the empty workbench; a failure stays empty, for the new patient" {
                        let state, effects = transition (OrderContextMsg.PatientDataChanged(Some other, "r-2")) shown

                        let cleared = OrderContextState.emptyMedication other

                        OrderContextState.view state
                        |> Expect.equal "nothing of the selection shows" (OrderContextView.Changing cleared)

                        effects
                        |> Expect.equal "the clear for the new patient" (patientChanged other "r-2")

                        transition (OrderContextMsg.Answered("r-2", Error [| "not loaded" |])) state
                        |> Expect.equal
                            "a failure stays on the empty workbench, for the new patient"
                            (settledFor other cleared, restored cleared [| "not loaded" |])
                    }

                    test "no patient: no workbench, whatever was in flight answers to nothing" {
                        transition (OrderContextMsg.PatientDataChanged(None, "r-1")) shown
                        |> Expect.equal "no patient" (noPatientData, [])

                        let busy = evaluating paracetamol paracetamol "r-1"
                        let state, effects = transition (OrderContextMsg.PatientDataChanged(None, "r-2")) busy

                        (state, effects)
                        |> Expect.equal "no patient during a request" (noPatientData, [])

                        transition
                            (OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(paracetamol, [||]))))
                            state
                        |> Expect.equal "the answer dropped" (noPatientData, [])
                    }
                ]

            testList
                "the seed"
                [
                    test "a seed before a patient waits for it and is sent over the empty workbench" {
                        let waiting, effects = transition (OrderContextMsg.SeedFilter(urlSeed, "r-1")) noPatientData

                        (OrderContextState.view waiting, effects)
                        |> Expect.equal "no workbench, nothing sent" (OrderContextView.NoPatientData, [])

                        let emptyForOther = OrderContextState.emptyMedication other
                        let cmd = FilterSeed.command urlSeed

                        transition (OrderContextMsg.PatientDataChanged(Some other, "r-2")) waiting
                        |> Expect.equal
                            "the seed sent for the patient, over the empty workbench"
                            (inFlightFor other cmd emptyForOther emptyForOther "r-2", replacing cmd emptyForOther "r-2")
                    }

                    test "a seed with a patient goes over the context in the workbench" {
                        let cmd = FilterSeed.command urlSeed

                        transition (OrderContextMsg.SeedFilter(urlSeed, "r-1")) shown
                        |> snd
                        |> Expect.equal "over the context in the workbench" (replacing cmd paracetamol "r-1")
                    }

                    test "a seed waiting goes with a cleared patient" {
                        let waiting, _ = transition (OrderContextMsg.SeedFilter(urlSeed, "r-1")) noPatientData

                        transition (OrderContextMsg.PatientDataChanged(None, "r-2")) waiting
                        |> fst
                        |> transition (OrderContextMsg.PatientDataChanged(Some patient, "r-3"))
                        |> fst
                        |> Expect.equal "the empty workbench opened, nothing waited" (opening patient "r-3")
                    }

                    test "a seed waiting that fails goes back to the empty workbench" {
                        let waiting, _ = transition (OrderContextMsg.SeedFilter(urlSeed, "r-1")) noPatientData
                        let seeded, _ = transition (OrderContextMsg.PatientDataChanged(Some patient, "r-2")) waiting

                        transition (OrderContextMsg.Answered("r-2", Error [| "refused" |])) seeded
                        |> Expect.equal "back to the empty workbench" (settled empty, restored empty [| "refused" |])
                    }

                    test "a command before a patient is dropped" {
                        transition (OrderContextMsg.Command(asIs, "r-1")) noPatientData
                        |> Expect.equal "dropped" (noPatientData, [])
                    }
                ]

            testList
                "a command"
                [
                    test
                        "a filter pick goes over the context in the workbench and takes the pages along; a step calls alone" {
                        let pick =
                            OrderViewCommand.SetNthFilterProperty(
                                Informedica.GenPRES.Shared.Models.OrderContext.Route,
                                0
                            )

                        let busy, effects = transition (OrderContextMsg.Command(pick, "r-1")) shown

                        busy
                        |> Expect.equal
                            "in flight over the context in the workbench"
                            (inFlight pick paracetamol paracetamol "r-1")

                        effects
                        |> Expect.equal "the call and the syncs" (replacing pick paracetamol "r-1")

                        transition
                            (OrderContextMsg.Command(OrderViewCommand.IncreaseScheduleFrequencyProperty, "r-2"))
                            busy
                        |> Expect.equal "dropped while busy" (busy, [])

                        transition
                            (OrderContextMsg.Command(OrderViewCommand.IncreaseScheduleFrequencyProperty, "r-2"))
                            shown
                        |> Expect.equal
                            "a step calls alone"
                            (inFlight OrderViewCommand.IncreaseScheduleFrequencyProperty paracetamol paracetamol "r-2",
                             [
                                 callContext (OrderViewCommand.IncreaseScheduleFrequencyProperty, paracetamol, "r-2")
                             ])
                    }

                    test "the answer lands on its request; a stale one is dropped" {
                        let busy = evaluating paracetamol paracetamol "r-1"

                        let answer =
                            { paracetamol with OrderContext.Filter.Generics = [| "paracetamol"; "ibuprofen" |] }

                        transition
                            (OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(answer, [||]))))
                            busy
                        |> Expect.equal "shown, the pages on its filter" (settled answer, synced answer)

                        transition
                            (OrderContextMsg.Answered("r-9", Ok(OrderContextResponse.Evaluated(answer, [||]))))
                            busy
                        |> Expect.equal "stale" (busy, [])
                    }

                    test "a refused command leaves the workbench as the request found it, and says why" {
                        let busy = evaluating paracetamol paracetamol "r-1"

                        transition (OrderContextMsg.Answered("r-1", Error [| "not loaded" |])) busy
                        |> Expect.equal "as found" (settled paracetamol, restored paracetamol [| "not loaded" |])

                        transition (OrderContextMsg.Answered("r-1", Error [| "not loaded" |])) (opening patient "r-1")
                        |> Expect.equal "the empty workbench" (settled empty, restored empty [| "not loaded" |])
                    }

                    test "a refused step restores the context last evaluated" {
                        let busy, _ =
                            transition
                                (OrderContextMsg.Command(OrderViewCommand.IncreaseScheduleFrequencyProperty, "r-1"))
                                shown

                        busy
                        |> Expect.equal
                            "the step over the context in the workbench"
                            (inFlight OrderViewCommand.IncreaseScheduleFrequencyProperty paracetamol paracetamol "r-1")

                        transition (OrderContextMsg.Answered("r-1", Error [| "not loaded" |])) busy
                        |> Expect.equal
                            "the last evaluated"
                            (settled paracetamol, restored paracetamol [| "not loaded" |])
                    }
                ]

            testList
                "the reset"
                [
                    test "the workbench's filter cleared for the current patient; nothing without a patient" {
                        let clear = OrderViewCommand.ClearAllFilterProperty
                        let state, effects = transition (OrderContextMsg.Reset "r-1") shown

                        state
                        |> Expect.equal
                            "clearing, back to the empty workbench on a failure"
                            (inFlight clear paracetamol empty "r-1")

                        effects
                        |> Expect.equal "the clear and the syncs" (replacing clear paracetamol "r-1")

                        transition (OrderContextMsg.Reset "r-1") noPatientData
                        |> Expect.equal "nothing" (noPatientData, [])
                    }
                ]
        ]


[<Tests>]
let viewTests =
    testList
        "OrderContextState.view"
        [
            test "no patient; the context in the workbench: settled" {
                noPatientData
                |> OrderContextState.view
                |> Expect.equal "no patient" OrderContextView.NoPatientData

                shown
                |> OrderContextState.view
                |> Expect.equal "the context in the workbench" (OrderContextView.Settled paracetamol)
            }

            test "the first evaluation: the empty context, changing; a change under way: the context sent" {
                opening patient "r-1"
                |> OrderContextState.view
                |> Expect.equal "the empty context shown while it is evaluated" (OrderContextView.Changing empty)

                let stepped = { paracetamol with OrderContext.Filter.Route = Some "stepped" }

                inFlight OrderViewCommand.IncreaseScheduleFrequencyProperty stepped paracetamol "r-1"
                |> OrderContextState.view
                |> Expect.equal "the context sent" (OrderContextView.Changing stepped)
            }

            test "the order dialog's context: the selected context, settled or changing as the plan is" {
                let inPlan = { paracetamol with Id = "c-1" }
                let plan = Informedica.GenPRES.Shared.Models.OrderPlan.create patient [| inPlan |]

                OrderPlanMachine.OrderPlanState.settled patient plan (Some "c-1")
                |> OrderPlanMachine.OrderPlanState.view
                |> OrderContextView.dialog
                |> Expect.equal "settled with the plan" (Some(OrderContextView.Settled inPlan))

                OrderPlanMachine.OrderPlanState.changing
                    patient
                    plan
                    (Some "c-1")
                    (OrderPlanCommand.FilterRows(plan.Filtered, plan))
                    "r-1"
                |> OrderPlanMachine.OrderPlanState.view
                |> OrderContextView.dialog
                |> Expect.equal "changing with the plan" (Some(OrderContextView.Changing inPlan))

                OrderPlanMachine.OrderPlanState.settled patient plan None
                |> OrderPlanMachine.OrderPlanState.view
                |> OrderContextView.dialog
                |> Expect.equal "no selection, no dialog" None

                OrderPlanMachine.OrderPlanState.settled patient plan (Some "c-9")
                |> OrderPlanMachine.OrderPlanState.view
                |> OrderContextView.dialog
                |> Expect.equal "a selection the plan does not hold" None

                OrderPlanMachine.OrderPlanState.noPatientData
                |> OrderPlanMachine.OrderPlanState.view
                |> OrderContextView.dialog
                |> Expect.equal "no plan" None
            }
        ]


[<Tests>]
let workbenchTests =
    testList
        "what the workbench holds"
        [
            test "a failed change keeps the context in the workbench, not the one sent" {
                let stepped = { paracetamol with OrderContext.Filter.Route = Some "stepped" }

                inFlight asIs stepped paracetamol "r-1"
                |> transition (OrderContextMsg.Answered("r-1", Error [| "not loaded" |]))
                |> Expect.equal "the original, told" (settled paracetamol, restored paracetamol [| "not loaded" |])
            }

            test "nothing lands where nothing was asked: no patient" {
                transition
                    (OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(paracetamol, [||]))))
                    noPatientData
                |> Expect.equal "no request under way to land on" (noPatientData, [])
            }

            test
                "the context shown is the one sent while a change is under way, else the one in the workbench; none before the first evaluation" {
                let stepped = { paracetamol with OrderContext.Filter.Route = Some "stepped" }

                let busy = inFlight OrderViewCommand.IncreaseScheduleFrequencyProperty stepped paracetamol "r-1"

                busy |> OrderContextState.context |> Expect.equal "the one sent" (Some stepped)

                busy
                |> OrderContextState.patient
                |> Expect.equal "the current patient" (Some patient)

                shown
                |> OrderContextState.context
                |> Expect.equal "the one in the workbench" (Some paracetamol)

                opening patient "r-1"
                |> OrderContextState.context
                |> Expect.equal "the empty context while the first evaluation runs" (Some empty)
            }

            test "a chosen context replaces the workbench as it is, without a request, and the pages follow its filter" {
                let chosen = { paracetamol with OrderContext.Filter.Route = Some "INTRAVENEUS" }

                shown
                |> transition (OrderContextMsg.Chosen chosen)
                |> Expect.equal "the chosen context, synced" (settled chosen, synced chosen)
            }

            test "a chosen context without patient data changes nothing" {
                noPatientData
                |> transition (OrderContextMsg.Chosen paracetamol)
                |> Expect.equal "no workbench to put it in" (noPatientData, [])
            }
        ]


[<Tests>]
let selectionTests =
    // a context whose one scenario has an order the dialog can select
    let withOrder = { paracetamol with Scenarios = [| OrderFixtures.scenario "o-1" "paracetamol" |] }

    let select = OrderContextState.select
    let dialog = OrderContextState.dialog
    let selected = settled withOrder |> select (Some "o-1")

    let busy = inFlight OrderViewCommand.IncreaseScheduleFrequencyProperty withOrder withOrder "r-1"

    let busySelected = busy |> select (Some "o-1")

    testList
        "OrderContextState.select"
        [
            test "selected over a context in the workbench that holds the order; none over one that does not" {
                selected
                |> dialog
                |> Expect.equal
                    "the dialog shows the context in the workbench"
                    (Some(OrderContextView.Settled withOrder))

                selected
                |> OrderContextState.view
                |> Expect.equal "the view is unchanged" (OrderContextView.Settled withOrder)

                settled paracetamol
                |> select (Some "o-1")
                |> Expect.equal "an order the context does not hold" (settled paracetamol)
            }

            test "nothing to select without a patient, nor during the first evaluation" {
                noPatientData |> select (Some "o-1") |> Expect.equal "no patient" noPatientData

                opening patient "r-1"
                |> select (Some "o-1")
                |> Expect.equal "the empty context under evaluation" (opening patient "r-1")
            }

            test "stored beside a request under way; none closes the dialog, whatever is in flight" {
                busySelected
                |> dialog
                |> Expect.equal "the dialog shows the context sent" (Some(OrderContextView.Changing withOrder))

                transition (OrderContextMsg.SelectScenario None) busySelected
                |> Expect.equal "closed, the request still under way" (busy, [])

                transition (OrderContextMsg.SelectScenario(Some "o-1")) (settled withOrder)
                |> Expect.equal "selected through the machine" (selected, [])
            }

            test "dropped by a patient change, a seed and a reset" {
                transition (OrderContextMsg.PatientDataChanged(Some other, "r-1")) selected
                |> fst
                |> dialog
                |> Expect.equal "a patient change" None

                transition (OrderContextMsg.SeedFilter(urlSeed, "r-1")) selected
                |> fst
                |> dialog
                |> Expect.equal "a seed" None

                transition (OrderContextMsg.Reset "r-1") selected
                |> fst
                |> dialog
                |> Expect.equal "a reset" None
            }

            test "an answer keeps it while the context answered holds the order, and drops it otherwise" {
                transition
                    (OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(withOrder, [||]))))
                    busySelected
                |> fst
                |> dialog
                |> Expect.equal "the order answered" (Some(OrderContextView.Settled withOrder))

                transition
                    (OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(paracetamol, [||]))))
                    busySelected
                |> fst
                |> dialog
                |> Expect.equal "the order gone from the answer" None

                transition (OrderContextMsg.Answered("r-1", Error [| "not loaded" |])) busySelected
                |> fst
                |> dialog
                |> Expect.equal
                    "a failed change keeps the context in the workbench, and the order"
                    (Some(OrderContextView.Settled withOrder))
            }
        ]


[<Tests>]
let refusalTests =
    // a context whose one scenario has an order the dialog can select
    let withOrder = { paracetamol with Scenarios = [| OrderFixtures.scenario "o-1" "paracetamol" |] }

    let refused = OrderContextState.refused patient
    let view = OrderContextState.view
    let dialog = OrderContextState.dialog
    let evaluatedAnswer ctx = Ok(OrderContextResponse.Evaluated(ctx, [||]))
    let refusedAnswer ctx r = Ok(OrderContextResponse.Refused(ctx, r))

    testList
        "a refused answer"
        [
            test "an evaluated answer is shown" {
                transition
                    (OrderContextMsg.Answered("r-1", evaluatedAnswer paracetamol))
                    (evaluating paracetamol empty "r-1")
                |> Expect.equal "shown, the pages on its filter" (settled paracetamol, synced paracetamol)
            }

            test "a refused answer keeps the picks, drops the scenarios and holds why; the pages follow it" {
                let busy = evaluating withOrder empty "r-1"

                transition
                    (OrderContextMsg.Answered("r-1", refusedAnswer withOrder OrderContextRefusal.NoDoseRules))
                    busy
                |> Expect.equal
                    "refused, as sent, without scenarios"
                    (refused paracetamol OrderContextRefusal.NoDoseRules, synced withOrder)
            }

            test "a refused first evaluation holds the empty context and why" {
                transition
                    (OrderContextMsg.Answered("r-1", refusedAnswer empty OrderContextRefusal.NoProducts))
                    (opening patient "r-1")
                |> Expect.equal
                    "the empty workbench, refused"
                    (refused empty OrderContextRefusal.NoProducts, synced empty)
            }

            test "the page shows the refusal while idle, a change while a request runs" {
                let shown = refused paracetamol OrderContextRefusal.NoDoseRulesForPatient

                shown
                |> view
                |> Expect.equal
                    "refused"
                    (OrderContextView.Refused(paracetamol, OrderContextRefusal.NoDoseRulesForPatient))

                let busy, effects = transition (OrderContextMsg.Command(asIs, "r-2")) shown

                effects
                |> Expect.equal "the context refused, evaluated again" (evaluated paracetamol "r-2")
                busy
                |> view
                |> Expect.equal "changing meanwhile" (OrderContextView.Changing paracetamol)

                busy
                |> Expect.equal
                    "the refusal gone while the request is out"
                    (inFlight asIs paracetamol paracetamol "r-2")
            }

            test "the next evaluated answer clears the refusal" {
                let shown = refused paracetamol OrderContextRefusal.NoDoseRules
                let again = { paracetamol with OrderContext.Filter.Route = Some "or" }

                let busy, _ = transition (OrderContextMsg.Command(asIs, "r-2")) shown

                transition (OrderContextMsg.Answered("r-2", evaluatedAnswer again)) busy
                |> Expect.equal "settled" (settled again, synced again)
            }

            test "a failure after a refusal restores the context refused, the refusal gone" {
                let shown = refused paracetamol OrderContextRefusal.NoDoseRules
                let again = { paracetamol with OrderContext.Filter.Route = Some "or" }

                let busy, _ = transition (OrderContextMsg.Command(asIs, "r-2")) shown

                transition (OrderContextMsg.Answered("r-2", Error [| "not loaded" |])) busy
                |> Expect.equal "as found, told" (settled paracetamol, restored paracetamol [| "not loaded" |])
            }

            test "a patient change, a seed and a reset clear the refusal" {
                let shown = refused paracetamol OrderContextRefusal.NoDoseRules

                transition (OrderContextMsg.PatientDataChanged(Some other, "r-2")) shown
                |> fst
                |> view
                |> Expect.equal
                    "changing for the other patient"
                    (OrderContextView.Changing(OrderContextState.emptyMedication other))

                transition (OrderContextMsg.SeedFilter(urlSeed, "r-2")) shown
                |> fst
                |> view
                |> Expect.equal
                    "changing over the seed"
                    (OrderContextView.Changing(CommandPreview.shown (FilterSeed.command urlSeed) paracetamol))

                transition (OrderContextMsg.Reset "r-2") shown
                |> fst
                |> view
                |> Expect.equal "changing over the empty context" (OrderContextView.Changing empty)

                transition (OrderContextMsg.PatientDataChanged(None, "r-2")) shown
                |> fst
                |> view
                |> Expect.equal "no patient" OrderContextView.NoPatientData
            }

            test "a refusal drops the dialog's selection" {
                let busy = evaluating withOrder withOrder "r-1" |> OrderContextState.select (Some "o-1")

                let landed, effects =
                    transition
                        (OrderContextMsg.Answered("r-1", refusedAnswer withOrder OrderContextRefusal.NoDoseRules))
                        busy

                effects |> Expect.equal "only the pages follow" (synced withOrder)
                landed |> dialog |> Expect.equal "the dialog closed" None
                landed
                |> view
                |> Expect.equal "refused" (OrderContextView.Refused(paracetamol, OrderContextRefusal.NoDoseRules))
            }

            for refusal in
                [
                    OrderContextRefusal.NotSolved
                    OrderContextRefusal.NoAdjustedDose
                    OrderContextRefusal.NoDoseFitsTime
                ] do
                test
                    $"a change that cannot be applied keeps the context in the workbench and the dialog, and says why: %A{refusal}" {
                    // a reset goes out without the argumentation, so the answer lacks it
                    let argued = { withOrder with Argumentation = Some "Sepsis" }

                    let busy =
                        inFlight OrderViewCommand.ResetOrderScenario withOrder argued "r-1"
                        |> OrderContextState.select (Some "o-1")

                    let landed, effects =
                        transition (OrderContextMsg.Answered("r-1", refusedAnswer withOrder refusal)) busy

                    effects
                    |> List.head
                    |> Expect.equal "told first" (OrderContextEffect.TellNotApplied refusal)
                    landed
                    |> dialog
                    |> Expect.equal "the dialog stays open" (Some(OrderContextView.Settled argued))
                    landed
                    |> view
                    |> Expect.equal "the context in the workbench, not refused" (OrderContextView.Settled argued)
                }

            test "a missing measurement refuses the workbench with the picks and no scenarios" {
                let busy = evaluating withOrder withOrder "r-1"

                let landed, _ =
                    transition
                        (OrderContextMsg.Answered("r-1", refusedAnswer withOrder OrderContextRefusal.MeasurementMissing))
                        busy

                landed
                |> view
                |> Expect.equal
                    "refused, without the scenarios"
                    (OrderContextView.Refused(
                        { withOrder with Scenarios = [||] },
                        OrderContextRefusal.MeasurementMissing
                    ))
            }

            test "a selection that cannot be calculated keeps the dialog on the scenario selected" {
                let scenario id = OrderFixtures.scenario id "paracetamol"

                let argued =
                    { paracetamol with
                        Scenarios = [| scenario "o-1"; scenario "o-2" |]
                        Argumentation = Some "Sepsis"
                    }

                let narrowed = { argued with Scenarios = [| scenario "o-2" |] }

                let busy =
                    inFlight (OrderViewCommand.SelectNthOrderScenario 1) argued argued "r-1"
                    |> OrderContextState.select (Some "o-2")

                transition (OrderContextMsg.Answered("r-1", refusedAnswer narrowed OrderContextRefusal.NotSolved)) busy
                |> fst
                |> dialog
                |> Expect.equal "the one scenario selected" (Some(OrderContextView.Settled narrowed))
            }

            test "a failed change still keeps the context in the workbench and the order, and says why" {
                let busy = evaluating withOrder withOrder "r-1" |> OrderContextState.select (Some "o-1")

                transition (OrderContextMsg.Answered("r-1", Error [| "not loaded" |])) busy
                |> fst
                |> dialog
                |> Expect.equal "the order stays" (Some(OrderContextView.Settled withOrder))
            }

            test "a stale answer lands nowhere, refused or not" {
                let shown = settled paracetamol

                transition (OrderContextMsg.Answered("r-9", refusedAnswer empty OrderContextRefusal.NoDoseRules)) shown
                |> Expect.equal "stale" (shown, [])
            }
        ]


/// The argumentation on the workbench: a command like any other, written by the server.
[<Tests>]
let argueTests =
    let text = "Sepsis, hogere dosis in overleg met de apotheek"
    let argued =
        paracetamol
        |> Informedica.GenPRES.Shared.Models.OrderContext.Argumentation.write text
    let argue = OrderViewCommand.SetArgumentationProperty text

    testList
        "the argumentation"
        [
            test "goes as a command over the context in the workbench, shown with the text meanwhile" {
                let state, effects = settled paracetamol |> transition (OrderContextMsg.Command(argue, "r-1"))

                effects |> Expect.equal "the call" [ callContext (argue, paracetamol, "r-1") ]

                state
                |> OrderContextState.view
                |> Expect.equal "changing, with the text" (OrderContextView.Changing argued)

                state
                |> transition (OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(argued, [||]))))
                |> Expect.equal "the answer as the server wrote it" (settled argued, [])
            }

            test "a reset goes over the context in the workbench, text and all; the answer has it cleared" {
                let reset = OrderViewCommand.ResetOrderScenario
                let state, effects = settled argued |> transition (OrderContextMsg.Command(reset, "r-1"))

                effects
                |> Expect.equal "the context in the workbench sent" [ callContext (reset, argued, "r-1") ]

                state
                |> transition (OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(paracetamol, [||]))))
                |> Expect.equal "the answer without the text" (settled paracetamol, [])
            }
        ]


[<Tests>]
let reCalcTests =
    let context id name =
        { paracetamol with
            Id = id
            Scenarios = [| OrderFixtures.scenario $"o-{id}" name |]
        }

    let c1 = context "c-1" "paracetamol"
    // the context as the server answers a clear
    let recalculated = context "c-1" "paracetamol-recalculated"

    let open' = settled c1 |> OrderContextState.select (Some "o-c-1")

    let move = transition
    let run msgs state = msgs |> List.fold (fun s m -> move m s |> fst) state
    let view = OrderContextState.view

    let reCalc =
        OrderContextMsg.Command(OrderViewCommand.ReCalcScheduleProperty ScheduleProperty.Time, "r-1")

    let answered ctx = Ok(OrderContextResponse.Evaluated(ctx, [||]))

    testList
        "OrderContextState.transition, a recalculation and a restore"
        [
            test "a recalculation goes out over the context in the workbench and shows it changing" {
                let state, effects = open' |> move reCalc

                effects
                |> Expect.equal
                    "the recalculation goes out"
                    [
                        callContext (
                            OrderViewCommand.ReCalcScheduleProperty ScheduleProperty.Time,
                            { c1 with PatientData = patient },
                            "r-1"
                        )
                    ]

                state |> view |> _.IsChanging |> Expect.isTrue "changing"
            }

            test "a recalculation keeps the state before it" {
                let cmd = OrderViewCommand.ReCalcItemProperty("cmp", "itm", ItemProperty.DoseQuantity)

                let viaCommand = open' |> move (OrderContextMsg.Command(cmd, "r-1"))

                viaCommand
                |> fst
                |> OrderContextState.isRecalculating
                |> Expect.isTrue "recalculating"

                open'
                |> run
                    [
                        OrderContextMsg.Command(cmd, "r-1")
                        OrderContextMsg.Answered("r-1", answered recalculated)
                    ]
                |> move OrderContextMsg.RestoreField
                |> Expect.equal "a restore puts the state before it back" (open', [])
            }

            test "a pick is no recalculation: the recalculation list stays closed" {
                let pick = OrderViewCommand.SetNthItemProperty("cmp", "itm", ItemProperty.DoseQuantity, 0)

                open'
                |> move (OrderContextMsg.Command(pick, "r-1"))
                |> fst
                |> OrderContextState.isRecalculating
                |> Expect.isFalse "not recalculating"
            }

            test "a restore before the answer puts the context back, and the late answer is dropped" {
                let restored = open' |> run [ reCalc; OrderContextMsg.RestoreField ]

                restored |> Expect.equal "the state before the click" open'

                restored
                |> move (OrderContextMsg.Answered("r-1", answered recalculated))
                |> Expect.equal "the answer finds no request" (open', [])
            }

            test "a restore after the answer puts the context back" {
                let answered = open' |> run [ reCalc; OrderContextMsg.Answered("r-1", answered recalculated) ]

                answered
                |> view
                |> Expect.equal "the list shows the answer" (OrderContextView.Settled recalculated)

                answered
                |> move OrderContextMsg.RestoreField
                |> Expect.equal "the state before the click" (open', [])
            }

            test "a pick ends the look: a restore after it changes nothing" {
                let picked =
                    open'
                    |> run
                        [
                            reCalc
                            OrderContextMsg.Answered("r-1", answered recalculated)
                            OrderContextMsg.Command(
                                OrderViewCommand.SetNthScheduleProperty(ScheduleProperty.Frequency, 0),
                                "r-2"
                            )
                        ]

                picked
                |> move OrderContextMsg.RestoreField
                |> Expect.equal "nothing to put back" (picked, [])
            }

            test "a restore without a recalculation changes nothing" {
                open'
                |> move OrderContextMsg.RestoreField
                |> Expect.equal "nothing to put back" (open', [])
            }

        ]


[<Tests>]
let specificCommandTests =
    let newCases =
        [
            OrderViewCommand.SetNthFilterProperty(Informedica.GenPRES.Shared.Models.OrderContext.Generic, 0)
            OrderViewCommand.ClearFilterProperty Informedica.GenPRES.Shared.Models.OrderContext.Route
            OrderViewCommand.ClearAllFilterProperty
            OrderViewCommand.SetNthDiluentProperty 0
            OrderViewCommand.ClearDiluentProperty
            OrderViewCommand.SetNthComponentsProperty [| 0 |]
            OrderViewCommand.SelectNthOrderScenario 0
            OrderViewCommand.SetNthScheduleProperty(ScheduleProperty.Frequency, 0)
            OrderViewCommand.ReCalcScheduleProperty ScheduleProperty.Time
            OrderViewCommand.SetNthOrderableProperty(OrderableProperty.DoseQuantity, 0)
            OrderViewCommand.ReCalcOrderableProperty OrderableProperty.Quantity
            OrderViewCommand.SetNthComponentProperty("cmp", ComponentProperty.OrderableQuantity, 0)
            OrderViewCommand.ReCalcComponentProperty("cmp", ComponentProperty.OrderableQuantity)
            OrderViewCommand.SetNthItemProperty("cmp", "itm", ItemProperty.DoseQuantity, 0)
            OrderViewCommand.ReCalcItemProperty("cmp", "itm", ItemProperty.DoseRate)
        ]

    let withFrequency freq (sc: OrderScenario) =
        { sc with Order = { sc.Order with Schedule = { sc.Order.Schedule with Frequency = freq } } }

    let twoGenerics = { empty with OrderContext.Filter.Generics = [| "ibuprofen"; "paracetamol" |] }

    // a context whose one scenario offers two frequencies
    let twoFrequencies =
        let sc = OrderFixtures.scenario "o-1" "paracetamol"

        let freq =
            { sc.Order.Schedule.Frequency with
                OrderVariable.Variable.Vals =
                    Some
                        {
                            Value = [| "1", 1m; "2", 2m |]
                            Unit = "x/dag"
                            Group = ""
                            Short = false
                            Language = ""
                            Json = ""
                        }
            }

        { paracetamol with Scenarios = [| sc |> withFrequency freq |] }

    // the context as today's dialog sends a pick of the second frequency
    let secondFrequency =
        let sc = twoFrequencies.Scenarios[0]

        let freq =
            sc.Order.Schedule.Frequency
            |> Informedica.GenPRES.Shared.Models.Order.OrderVariable.setOvar (Some "2")

        { twoFrequencies with Scenarios = [| sc |> withFrequency freq |] }

    let pickSecond = OrderViewCommand.SetNthScheduleProperty(ScheduleProperty.Frequency, 1)

    testList
        "the specific commands"
        [
            test "a filter pick goes out as is and shows the filter it makes; the pages wait for the answer" {
                let cmd =
                    OrderViewCommand.SetNthFilterProperty(Informedica.GenPRES.Shared.Models.OrderContext.Generic, 1)
                let picked =
                    twoGenerics
                    |> Informedica.GenPRES.Shared.Models.OrderContext.medicationChange (Some "paracetamol")

                let state, effects = transition (OrderContextMsg.Command(cmd, "r-1")) (settled twoGenerics)

                effects
                |> Expect.equal "the call with the context as it is, no sync" [ callContext (cmd, twoGenerics, "r-1") ]

                state
                |> OrderContextState.view
                |> Expect.equal "the pick shown while it runs" (OrderContextView.Changing picked)
            }

            test "a value pick goes out as is and shows as today's dialog sends it" {
                let state, effects = transition (OrderContextMsg.Command(pickSecond, "r-1")) (settled twoFrequencies)

                effects
                |> Expect.equal "the call with the context as it is" [ callContext (pickSecond, twoFrequencies, "r-1") ]

                state
                |> OrderContextState.context
                |> Expect.equal "the pick shown while it runs" (Some secondFrequency)
            }

        ]


/// The formulary and parenteralia pages follow the answer, never the request.
[<Tests>]
let syncTests =
    let answered ctx = Ok(OrderContextResponse.Evaluated(ctx, [||]))

    testList
        "the pages follow the answer"
        [
            test "a filter command syncs on its answer and not before" {
                let pick =
                    OrderViewCommand.SetNthFilterProperty(Informedica.GenPRES.Shared.Models.OrderContext.Generic, 0)
                let busy, effects = transition (OrderContextMsg.Command(pick, "r-1")) (settled empty)

                effects |> Expect.equal "the call alone" (replacing pick empty "r-1")

                transition (OrderContextMsg.Answered("r-1", answered paracetamol)) busy
                |> snd
                |> Expect.equal "the pages on the filter answered" (synced paracetamol)
            }

            test "new patient data with a request out is dropped, since the panel is disabled then" {
                let busy, _ = transition (OrderContextMsg.PatientDataChanged(Some other, "r-1")) (settled paracetamol)

                transition (OrderContextMsg.PatientDataChanged(Some patient, "r-2")) busy
                |> Expect.equal "the state stays, no request" (busy, [])
            }

            test "the same patient data given again leaves the selection" {
                transition (OrderContextMsg.PatientDataChanged(Some patient, "r-1")) (settled paracetamol)
                |> Expect.equal "as it was, no request" (settled paracetamol, [])
            }

            test "a patient update syncs on its answer with the filter answered" {
                let busy, effects =
                    transition (OrderContextMsg.PatientDataChanged(Some other, "r-1")) (settled paracetamol)

                effects |> Expect.equal "the call alone" (patientChanged other "r-1")

                let forOther = { paracetamol with OrderContext.Filter.Routes = [| "or" |] }

                transition (OrderContextMsg.Answered("r-1", answered forOther)) busy
                |> snd
                |> Expect.equal "the pages on the filter for the other patient" (synced forOther)
            }

            test "a value pick syncs nothing" {
                let step = OrderViewCommand.IncreaseScheduleFrequencyProperty
                let busy, _ = transition (OrderContextMsg.Command(step, "r-1")) (settled paracetamol)

                transition (OrderContextMsg.Answered("r-1", answered paracetamol)) busy
                |> snd
                |> Expect.isEmpty "no fetch of either page"
            }

            test "a failure syncs nothing" {
                let pick =
                    OrderViewCommand.SetNthFilterProperty(Informedica.GenPRES.Shared.Models.OrderContext.Generic, 0)
                let busy, _ = transition (OrderContextMsg.Command(pick, "r-1")) (settled paracetamol)

                transition (OrderContextMsg.Answered("r-1", Error [| "not loaded" |])) busy
                |> snd
                |> Expect.equal "told, the pages as they were" [ OrderContextEffect.TellError [| "not loaded" |] ]
            }

            test "a stale answer syncs nothing" {
                let pick =
                    OrderViewCommand.SetNthFilterProperty(Informedica.GenPRES.Shared.Models.OrderContext.Generic, 0)
                let busy, _ = transition (OrderContextMsg.Command(pick, "r-1")) (settled paracetamol)

                transition (OrderContextMsg.Answered("r-9", answered paracetamol)) busy
                |> snd
                |> Expect.isEmpty "nothing"
            }
        ]


[<Tests>]
let answeredTests =
    testList
        "the context last answered"
        [
            test "is the one in the workbench while a request is under way, not the one sent" {
                let pick =
                    OrderViewCommand.SetNthFilterProperty(Informedica.GenPRES.Shared.Models.OrderContext.Generic, 0)
                let busy, _ = transition (OrderContextMsg.Command(pick, "r-1")) (settled paracetamol)

                busy
                |> OrderContextState.workbenchContext
                |> Expect.equal "the context in the workbench" (Some paracetamol)
            }

            test "is the empty context after a reset, before its answer" {
                let busy, _ = transition (OrderContextMsg.Reset "r-1") (settled paracetamol)

                busy
                |> OrderContextState.workbenchContext
                |> Expect.equal "the empty context" (Some empty)
            }

            test "is none without a patient" {
                noPatientData
                |> OrderContextState.workbenchContext
                |> Expect.isNone "no context"
            }
        ]


/// The workbench narrowed to the order prescribed, as it goes into the plan.
[<Tests>]
let narrowedToTests =
    let scenario id form = { OrderFixtures.scenario id "paracetamol" with Form = form }

    let twoForms = { paracetamol with Scenarios = [| scenario "o-1" "tablet"; scenario "o-2" "zetpil" |] }

    testList
        "the workbench narrowed to an order"
        [
            test "is the scenario with that order, with its form chosen" {
                settled twoForms
                |> OrderContextState.narrowedTo "o-2"
                |> Expect.equal
                    "the zetpil alone"
                    (Some
                        { twoForms with
                            OrderContext.Filter.Form = Some "zetpil"
                            Scenarios = [| twoForms.Scenarios[1] |]
                        })
            }

            test "is none for an order the workbench does not show" {
                settled twoForms
                |> OrderContextState.narrowedTo "o-9"
                |> Expect.isNone "no such order"
            }

            test "is none while a request is under way" {
                inFlight asIs twoForms twoForms "r-1"
                |> OrderContextState.narrowedTo "o-1"
                |> Expect.isNone "not settled"
            }
        ]


/// With a request out nothing but its answer and the patient cleared reaches the workbench: its
/// pages are disabled, and whatever comes anyway falls to the closing arm.
[<Tests>]
let requestOutTests =
    let step = OrderViewCommand.IncreaseScheduleFrequencyProperty
    let busy = evaluating paracetamol paracetamol "r-1"

    testList
        "the workbench with a request out"
        [
            test "a command, a seed, a reset and a patient set leave the state and send nothing" {
                for msg in
                    [
                        OrderContextMsg.Command(step, "r-2")
                        OrderContextMsg.SeedFilter(urlSeed, "r-2")
                        OrderContextMsg.Reset "r-2"
                        OrderContextMsg.PatientDataChanged(Some other, "r-2")
                    ] do
                    transition msg busy |> Expect.equal $"%A{msg}" (busy, [])
            }

            test "the patient cleared still resets it" {
                transition (OrderContextMsg.PatientDataChanged(None, "r-2")) busy
                |> Expect.equal "no patient" (noPatientData, [])
            }
        ]


/// Two real link rules of the LinkRules sheet: the evening dose of ataluren linked to its morning and midday
/// dose, and the supplement Nutrilon Nenatal BMF pdr linked to an enteral feeding.
module LinkedOfferFixtures =

    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures


    /// The patient the offers are evaluated for.
    let patient = Informedica.GenPRES.Client.Core.Tests.OrderFixtures.patient

    /// Other patient data.
    let other = Informedica.GenPRES.Client.Core.Tests.OrderFixtures.other


    let duchenne = "Spierdystrofie van Duchenne bij ambulante patienten"


    let ataluren doseText orderId =
        let ctx = context "" "ataluren"

        { ctx with
            Filter =
                { ctx.Filter with
                    Generic = Some "ataluren"
                    Indication = Some duchenne
                    Route = Some "ORAAL"
                    DoseType = Some(DoseType.Discontinuous doseText)
                }
            Scenarios = [| scenario orderId "ataluren" |]
        }


    /// The morning and midday dose of ataluren on the workbench, the order o-main.
    let atalurenMain = ataluren "ochtend middag" "o-main"

    /// The evening dose of ataluren the link rule offers, the order o-avond.
    let atalurenEvening = ataluren "avond" "o-avond"


    let feeding =
        { context "" "Nutrilon Nenatal 1" with
            Category = OrderCategory.Nutrition NutritionCategory.EnteralFeeding
            Scenarios = [| scenario "o-feeding" "Nutrilon Nenatal 1" |]
        }


    let bmf =
        let ctx = context "" "Nutrilon Nenatal BMF pdr"

        { ctx with
            Category = OrderCategory.Nutrition NutritionCategory.EnteralSupplement
            Filter =
                { ctx.Filter with
                    Generic = Some "Nutrilon Nenatal BMF pdr"
                    Indication = Some "Enterale toevoeging"
                }
            Scenarios = [| scenario "o-bmf" "Nutrilon Nenatal BMF pdr" |]
        }


    /// The state after the command was answered with the context and its offers.
    let answered cmd (main: OrderContext) offers =
        OrderContextState.changing patient cmd main main "r-1"
        |> OrderContextState.transition (
            OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(main, offers)))
        )
        |> fst


    let selectScenario = OrderViewCommand.SelectNthOrderScenario 0
    let doseStep = OrderViewCommand.SetMedianOrderableDoseQuantityProperty


    /// The workbench with ataluren narrowed to its morning and midday dose, the evening dose offered.
    let atalurenOffered = answered selectScenario atalurenMain [| atalurenEvening |]

    let turnOn offer state =
        state |> OrderContextState.transition (OrderContextMsg.TurnOfferOn offer) |> fst

    /// The evening dose turned on.
    let eveningOn = atalurenOffered |> turnOn 0


    let turnedOn state =
        state
        |> OrderContextState.linkedOffers
        |> Array.map (fun offer ->
            offer.Context.Filter.Generic,
            match offer.Switch with
            | OfferSwitch.On -> offer |> LinkedOffer.narrowed |> Option.map _.Scenarios[0].Order.Id
            | OfferSwitch.Off -> None
        )


open LinkedOfferFixtures


[<Tests>]
let linkedOfferTests =
    testList
        "the linked offers"
        [
            test "a scenario selected offers the evening dose of ataluren, turned off" {
                atalurenOffered
                |> turnedOn
                |> Expect.equal "the evening dose, off" [| (Some "ataluren", None) |]
            }

            test "the evening dose is turned on with its scenario, and off again" {
                eveningOn
                |> turnedOn
                |> Expect.equal "on, with o-avond" [| (Some "ataluren", Some "o-avond") |]

                eveningOn
                |> OrderContextState.transition (OrderContextMsg.TurnOfferOff 0)
                |> fst
                |> turnedOn
                |> Expect.equal "off" [| (Some "ataluren", None) |]
            }

            test "a dose step of the feeding leaves BMF offered and turned on" {
                let bmfOn = answered selectScenario feeding [| bmf |] |> turnOn 0

                bmfOn
                |> OrderContextState.transition (OrderContextMsg.Command(doseStep, "r-2"))
                |> fst
                |> OrderContextState.transition (
                    OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Evaluated(feeding, [||])))
                )
                |> fst
                |> turnedOn
                |> Expect.equal "BMF still on" [| (Some "Nutrilon Nenatal BMF pdr", Some "o-bmf") |]
            }

            test "a pick that answers no offers drops the offers" {
                let pick =
                    OrderViewCommand.SetNthFilterProperty(Informedica.GenPRES.Shared.Models.OrderContext.Generic, 0)

                eveningOn
                |> OrderContextState.transition (OrderContextMsg.Command(pick, "r-2"))
                |> fst
                |> OrderContextState.transition (
                    OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Evaluated(atalurenMain, [||])))
                )
                |> fst
                |> turnedOn
                |> Expect.isEmpty "no offers"
            }

            test "a refused pick drops the offers, a failed one leaves them" {
                let pick =
                    OrderViewCommand.SetNthFilterProperty(Informedica.GenPRES.Shared.Models.OrderContext.Generic, 0)
                let sent =
                    eveningOn
                    |> OrderContextState.transition (OrderContextMsg.Command(pick, "r-2"))
                    |> fst

                sent
                |> OrderContextState.transition (
                    OrderContextMsg.Answered(
                        "r-2",
                        Ok(OrderContextResponse.Refused(atalurenMain, OrderContextRefusal.NoDoseRules))
                    )
                )
                |> fst
                |> turnedOn
                |> Expect.isEmpty "refused: no offers"

                sent
                |> OrderContextState.transition (OrderContextMsg.Answered("r-2", Error [| "down" |]))
                |> fst
                |> turnedOn
                |> Expect.equal "failed: as they were" [| (Some "ataluren", Some "o-avond") |]
            }

            test "a reset and new patient data drop the offers" {
                eveningOn
                |> OrderContextState.transition (OrderContextMsg.Reset "r-2")
                |> fst
                |> turnedOn
                |> Expect.isEmpty "reset"

                eveningOn
                |> OrderContextState.transition (OrderContextMsg.PatientDataChanged(Some other, "r-2"))
                |> fst
                |> turnedOn
                |> Expect.isEmpty "new patient data"
            }
        ]


/// Commands on a linked offer, over the evening dose of ataluren and the supplement BMF.
module OfferCommandFixtures =

    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures


    /// The evening dose with two scenarios, the granulate sachets of two strengths, not yet narrowed.
    let eveningOfTwo =
        { atalurenEvening with Scenarios = [| scenario "o-avond-1" "ataluren"; scenario "o-avond-2" "ataluren" |] }


    let step msg state = state |> OrderContextState.transition msg


    let next msg state = state |> step msg |> fst


    /// The evening dose of two scenarios offered and turned on.
    let eveningOfTwoOn =
        answered selectScenario atalurenMain [| eveningOfTwo |]
        |> next (OrderContextMsg.TurnOfferOn 0)


    /// The offers by their generic and switch.
    let switches state =
        state
        |> OrderContextState.linkedOffers
        |> Array.map (fun offer -> offer.Context.Filter.Generic, offer.Switch)


    let orderIds (contexts: OrderContext[]) = contexts |> Array.collect (_.Scenarios >> Array.map _.Order.Id)


    let reCalc = OrderViewCommand.ReCalcScheduleProperty ScheduleProperty.Time


    /// The evening dose after a dose step on it went out as r-2.
    let eveningStepped = eveningOn |> step (OrderContextMsg.OfferCommand(0, doseStep, "r-2"))


open OfferCommandFixtures


[<Tests>]
let offerCommandTests =
    testList
        "commands on a linked offer"
        [
            test "a feeding turns on one supplement of two" {
                let liquigen = { bmf with Filter = { bmf.Filter with Generic = Some "Liquigen pdr" } }

                answered selectScenario feeding [| bmf; liquigen |]
                |> next (OrderContextMsg.TurnOfferOn 1)
                |> switches
                |> Expect.equal
                    "Liquigen on"
                    [|
                        (Some "Nutrilon Nenatal BMF pdr", OfferSwitch.Off)
                        (Some "Liquigen pdr", OfferSwitch.On)
                    |]
            }

            test "an offer turned on and narrowed counts and is prescribed" {
                eveningOn
                |> OrderContextState.linkedTurnedOn
                |> orderIds
                |> Expect.equal "o-avond" [| "o-avond" |]

                eveningOn
                |> OrderContextState.linkedToPrescribe
                |> Option.map orderIds
                |> Expect.equal "o-avond" (Some [| "o-avond" |])
            }

            test "an offer turned on with two scenarios is left out of the totals and refuses the prescribe" {
                eveningOfTwoOn
                |> OrderContextState.linkedTurnedOn
                |> Expect.isEmpty "none counted"

                eveningOfTwoOn |> OrderContextState.linkedToPrescribe |> Expect.isNone "refused"
            }

            test "an offer turned off is not prescribed, also with two scenarios" {
                answered selectScenario atalurenMain [| eveningOfTwo |]
                |> OrderContextState.linkedToPrescribe
                |> Expect.equal "none" (Some [||])
            }

            test "a command goes out over the offer, for the current patient" {
                eveningStepped
                |> snd
                |> Expect.equal
                    "the offer sent"
                    [
                        OrderContextEffect.CallContext(
                            OrderContextCommand.Command(doseStep, { atalurenEvening with PatientData = patient }),
                            "r-2"
                        )
                    ]
            }

            test "the lane waits on the command, and the main order stays settled" {
                let state = eveningStepped |> fst

                state |> OrderContextState.inFlightRequest |> Expect.equal "r-2" (Some "r-2")

                state
                |> OrderContextState.view
                |> Expect.equal "settled, the offers apart" (OrderContextView.Settled atalurenMain)
            }

            test "the answer replaces the offer and keeps it turned on" {
                let stepped =
                    { atalurenEvening with Scenarios = [| OrderFixtures.scenario "o-avond" "ataluren stepped" |] }

                let state =
                    eveningStepped
                    |> fst
                    |> next (OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Evaluated(stepped, [||]))))

                state |> OrderContextState.inFlightRequest |> Expect.isNone "nothing out"

                state
                |> OrderContextState.linkedOffers
                |> Array.map (fun o -> o.Context.Scenarios[0].Name, o.Switch)
                |> Expect.equal "stepped, on" [| ("ataluren stepped", OfferSwitch.On) |]
            }

            test "an answer of two scenarios to a form clear leaves the offer on, not counted" {
                let state =
                    eveningStepped
                    |> fst
                    |> next (OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Evaluated(eveningOfTwo, [||]))))

                state |> switches |> Expect.equal "on" [| (Some "ataluren", OfferSwitch.On) |]
                state
                |> OrderContextState.linkedToPrescribe
                |> Expect.isNone "refuses the prescribe"
            }

            test "a refusal keeps the offer as sent back and tells why" {
                let back =
                    { atalurenEvening with Scenarios = [| OrderFixtures.scenario "o-avond" "ataluren as sent" |] }

                let state, effects =
                    eveningStepped
                    |> fst
                    |> step (
                        OrderContextMsg.Answered(
                            "r-2",
                            Ok(OrderContextResponse.Refused(back, OrderContextRefusal.NotSolved))
                        )
                    )

                effects
                |> Expect.equal "told" [ OrderContextEffect.TellNotApplied OrderContextRefusal.NotSolved ]

                state
                |> OrderContextState.linkedOffers
                |> Array.map _.Context.Scenarios[0].Name
                |> Expect.equal "as sent" [| "ataluren as sent" |]
            }

            test "a failure leaves the offer as it was and tells the error" {
                let state, effects =
                    eveningStepped
                    |> fst
                    |> step (OrderContextMsg.Answered("r-2", Error [| "down" |]))

                effects |> Expect.equal "told" [ OrderContextEffect.TellError [| "down" |] ]

                state
                |> OrderContextState.linkedOffers
                |> Array.map _.Context
                |> Expect.equal "as it was" [| atalurenEvening |]
            }

            test "the main order's pages do not follow an offer's answer" {
                eveningStepped
                |> fst
                |> step (OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Evaluated(atalurenEvening, [||]))))
                |> snd
                |> Expect.isEmpty "no page synced"
            }

            test "the main order's answer to a command of its own keeps the offers" {
                eveningOn
                |> next (OrderContextMsg.Command(doseStep, "r-2"))
                |> next (OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Evaluated(atalurenMain, [||]))))
                |> switches
                |> Expect.equal "still on" [| (Some "ataluren", OfferSwitch.On) |]
            }

            test "a refused reset of an offer keeps the explanation the offer holds" {
                let argued = { atalurenEvening with Argumentation = Some "a higher evening dose, as agreed" }

                let offered =
                    answered selectScenario atalurenMain [| argued |]
                    |> next (OrderContextMsg.TurnOfferOn 0)
                    |> next (OrderContextMsg.OfferCommand(0, OrderViewCommand.ResetOrderScenario, "r-2"))

                offered
                |> next (
                    OrderContextMsg.Answered(
                        "r-2",
                        Ok(
                            OrderContextResponse.Refused(
                                { argued with Argumentation = None },
                                OrderContextRefusal.NotSolved
                            )
                        )
                    )
                )
                |> OrderContextState.linkedOffers
                |> Array.map _.Context.Argumentation
                |> Expect.equal "the explanation stays" [| Some "a higher evening dose, as agreed" |]
            }

            test "a recalculation on an offer closed without a pick puts the offer back" {
                let recalculated =
                    { atalurenEvening with Scenarios = [| OrderFixtures.scenario "o-avond" "recalculated" |] }

                eveningOn
                |> next (OrderContextMsg.OfferCommand(0, reCalc, "r-2"))
                |> next (OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Evaluated(recalculated, [||]))))
                |> next OrderContextMsg.RestoreField
                |> OrderContextState.linkedOffers
                |> Array.map _.Context
                |> Expect.equal "as before" [| atalurenEvening |]
            }

            test "a command on an offer closes a recalculation list of the main order" {
                let mainReCalc =
                    eveningOn
                    |> next (OrderContextMsg.Command(reCalc, "r-2"))
                    |> next (OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Evaluated(atalurenMain, [||]))))

                mainReCalc
                |> OrderContextState.isRecalculating
                |> Expect.isTrue "the main order's state unchanged"

                mainReCalc
                |> next (OrderContextMsg.OfferCommand(0, doseStep, "r-3"))
                |> OrderContextState.isRecalculating
                |> Expect.isFalse "closed"
            }
        ]


/// MM narrowed in a feeding slot, offering Nutrilon Nenatal BMF pdr and Fantomalt pdr, as the LinkRules sheet
/// links them to MM.
module OffersOfAnswerFixtures =

    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures

    let supplement name =
        { context "" name with
            Category = OrderCategory.Nutrition NutritionCategory.EnteralSupplement
            Scenarios = [| scenario $"o-%s{name}" name |]
        }

    let mm =
        { context "" "MM" with
            Category = OrderCategory.Nutrition NutritionCategory.EnteralFeeding
            Scenarios = [| scenario "o-mm" "MM" |]
        }

    let offers = [| supplement "Nutrilon Nenatal BMF pdr"; supplement "Fantomalt pdr" |]

    /// The slot after the answer to the pick of MM, which carries the two offers.
    let answered =
        OrderContextState.changing patient (OrderViewCommand.SelectNthOrderScenario 0) mm mm "r-0"
        |> OrderContextState.transition (
            OrderContextMsg.Answered("r-0", Ok(OrderContextResponse.Evaluated(mm, offers)))
        )
        |> fst


open OffersOfAnswerFixtures


[<Tests>]
let offersOfAnswerTests =
    testList
        "the offers come in the answer"
        [
            test "the slot takes the two offers of the answer to MM, and keeps them after a command on MM" {
                answered
                |> OrderContextState.linkedOffers
                |> Array.map _.Context
                |> Expect.equal "the two offers" offers

                answered
                |> OrderContextState.transition (
                    OrderContextMsg.Command(OrderViewCommand.ClearAllFilterProperty, "r-1")
                )
                |> fst
                |> OrderContextState.linkedOffers
                |> Array.length
                |> Expect.equal "still two" 2
            }
        ]


/// Chlooramfenicol eye drops on the workbench, offering the eye ointment "aanvulling op oogdruppels", whose own
/// answer offers it again, as the LinkRules row with an empty MainDoseText does.
module OfferAnswerFixtures =

    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures

    let chlooramfenicol doseText orderId =
        let ctx = context "" "chlooramfenicol"

        { ctx with
            Filter =
                { ctx.Filter with
                    Generic = Some "chlooramfenicol"
                    Indication = Some "Ooginfecties (geen trachoma)"
                    Route = Some "OCULAIR"
                    DoseType = Some(DoseType.Discontinuous doseText)
                }
            Scenarios = [| scenario orderId "chlooramfenicol" |]
        }

    let drops = chlooramfenicol "" "o-drops"
    let ointment = chlooramfenicol "aanvulling op oogdruppels" "o-ointment"

    let offered =
        OrderContextState.changing patient (OrderViewCommand.SelectNthOrderScenario 0) drops drops "r-0"
        |> OrderContextState.transition (
            OrderContextMsg.Answered("r-0", Ok(OrderContextResponse.Evaluated(drops, [| ointment |])))
        )
        |> fst


open OfferAnswerFixtures


[<Tests>]
let offerAnswerTests =
    testList
        "the answer to a command on an offer"
        [
            test "a pick on the ointment offer takes the ointment, not the offer its answer carries" {
                offered
                |> OrderContextState.transition (
                    OrderContextMsg.OfferCommand(0, OrderViewCommand.SelectNthOrderScenario 0, "r-1")
                )
                |> fst
                |> OrderContextState.transition (
                    OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(ointment, [| ointment |])))
                )
                |> fst
                |> OrderContextState.linkedOffers
                |> Array.map _.Context
                |> Expect.equal "the ointment alone" [| ointment |]
            }

            test "the view gives the context it shows" {
                offered
                |> OrderContextState.view
                |> OrderContextView.context
                |> Option.map _.Scenarios[0].Order.Id
                |> Expect.equal "the drops" (Some "o-drops")
            }
        ]


[<Tests>]
let offerSwitchTests =
    testList
        "OfferSwitch"
        [
            test "the switch of an offer flips both ways" {
                [ OfferSwitch.On; OfferSwitch.Off ]
                |> List.map OfferSwitch.flip
                |> Expect.equal "the other way" [ OfferSwitch.Off; OfferSwitch.On ]
            }
        ]
