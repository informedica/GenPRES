/// The order plan path on the domain-typed port: the contract model parsed in, the verb
/// mapped, the port's plan mapped out with the environment's demo flag, the refusals in the
/// server's words.
module Informedica.GenPRES.Server.Tests.OrderPlanSwitchTests

open Expecto
open Expecto.Flip
open Informedica.Utils.Lib.BCL
open Informedica.GenOrder.Lib
// after Expecto, whose FocusState has a Normal case too
open Informedica.GenPRES.Shared.Types
open ServerApi
open Informedica.GenPRES.Server.Tests.StubAdapterTests.StubAdapters
open Informedica.GenPRES.Server.Tests.TestDates
open Informedica.GenPRES.Server.Tests.TestProviders


module GenOrderTypes = Informedica.GenOrder.Lib.Types
module GenOrderTotals = Informedica.GenOrder.Lib.Totals


let patient = StubEhrPatient.contractPatient

let ctx: OrderContext =
    { Informedica.GenPRES.Shared.Models.OrderContext.empty with
        Id = "c-1"
        Category = OrderCategory.Nutrition NutritionCategory.TPN
        DemoVersion = true
        PatientData = patient
    }

let plan: OrderPlan =
    { Informedica.GenPRES.Shared.Models.OrderPlan.create patient [| ctx |] with Filtered = [| "c-1" |] }


/// A norm the prescriber set for the volume.
let volume: TotalNorm =
    {
        Name = "volume"
        Min = Some 60.5m
        Max = Some 80m
    }


let answering (seen: string list ref) name (p: Informedica.GenOrder.Lib.Types.OrderPlan) =
    seen.Value <- name :: seen.Value
    async { return Ok p }


let echoPort seen : OrderPlanPort =
    {
        recalculate = answering seen "recalculate"
        followPatientData = answering seen "followPatientData"
        evaluateContext = fun p _ _ _ -> answering seen "evaluateContext" p
        addOrderContexts = fun p _ _ -> answering seen "addOrderContexts" p
        removeOrderContexts = fun p _ -> answering seen "removeOrderContexts" p
        openWith =
            fun pat cs norms ->
                answering seen "openWith" { Informedica.GenOrder.Lib.OrderPlan.create pat cs with Norms = norms }
        totals =
            fun _ _ _ ->
                seen.Value <- "totals" :: seen.Value
                async { return Ok(GenOrderTotals.empty, None) }
    }


let envOver demo (port: OrderPlanPort) =
    { makeEnv (formularyAlwaysOk Informedica.GenPRES.Shared.Models.Formulary.empty) (orderContextAlwaysOk ctx) with
        orderPlan = port
        demo = demo
    }


[<Tests>]
let tests =
    testList
        "the order plan switch-over"
        [
            testAsync "every case reaches its port member, the answer the plan as the contract model" {
                let seen = ref []
                let run = OrderPlanCommand.processCmd (envOver true (echoPort seen))

                let! recalculated =
                    run (Informedica.GenPRES.Shared.Api.OrderPlanCommand.FilterRows(plan.Filtered, plan))

                recalculated
                |> Expect.equal "the plan back, demo as the environment says" (Ok plan)

                let! _ =
                    run (
                        Informedica.GenPRES.Shared.Api.OrderPlanCommand.EvaluateContext(
                            plan,
                            "c-1",
                            Informedica.GenPRES.Shared.Api.OrderViewCommand.SeedFilter(
                                Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                                None,
                                None,
                                None,
                                None,
                                None
                            ),
                            ctx
                        )
                    )

                let! _ = run (Informedica.GenPRES.Shared.Api.OrderPlanCommand.AddOrderContext(plan, ctx, [||]))
                let! _ = run (Informedica.GenPRES.Shared.Api.OrderPlanCommand.RemoveOrderContexts(plan, [| "c-1" |]))
                let! opened =
                    run (Informedica.GenPRES.Shared.Api.OrderPlanCommand.Open(patient, [| ctx |], [| volume |]))

                seen.Value
                |> List.rev
                |> Expect.equal
                    "each to its port"
                    [
                        "recalculate"
                        "evaluateContext"
                        "addOrderContexts"
                        "removeOrderContexts"
                        "openWith"
                    ]

                match opened with
                | Ok p ->
                    p.OrderContexts
                    |> Array.map _.Id
                    |> Expect.equal "the contexts as given" [| "c-1" |]

                    p.Filtered |> Expect.isEmpty "nothing filtered on an open"
                    p.Norms |> Expect.equal "the norms as signed" [| volume |]
                | Error e -> failtest $"open refused: %A{e}"
            }

            testAsync "the norms set recalculate the plan with the norms" {
                let seen = ref []

                let! answer =
                    OrderPlanCommand.processCmd
                        (envOver true (echoPort seen))
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.SetNorms([| volume |], plan))

                seen.Value |> Expect.equal "the plan recalculated" [ "recalculate" ]
                answer |> Result.map _.Norms |> Expect.equal "the norms set" (Ok [| volume |])
            }

            testAsync "a norm with a minimum above its maximum is refused before the port" {
                let seen = ref []

                let! answer =
                    OrderPlanCommand.processCmd
                        (envOver true (echoPort seen))
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.SetNorms(
                            [|
                                volume
                                { volume with
                                    Name = "energie"
                                    Min = Some 90m
                                }
                            |],
                            plan
                        ))

                answer |> Expect.isError "refused"
                seen.Value |> Expect.isEmpty "the port never asked"
            }

            testAsync "a negative bound is refused before the port" {
                let seen = ref []

                let! answer =
                    OrderPlanCommand.processCmd
                        (envOver true (echoPort seen))
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.SetNorms(
                            [| { volume with Min = Some -1m } |],
                            plan
                        ))

                answer |> Expect.isError "refused"
                seen.Value |> Expect.isEmpty "the port never asked"
            }

            testAsync "a patient update calculates the plan for that patient, each context keeping its own" {
                let seen = ref []
                let updated = { patient with Department = Some "NEO" }

                let! answer =
                    OrderPlanCommand.processCmd
                        (envOver true (echoPort seen))
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.UpdatePatientData(updated, plan))

                seen.Value |> Expect.equal "every order on the patient" [ "followPatientData" ]

                answer
                |> Result.map (fun p -> p.PatientData.Department, p.OrderContexts |> Array.map _.PatientData.Department)
                |> Expect.equal
                    "the plan's patient updated, the context's kept"
                    (Ok(Some "NEO", [| patient.Department |]))
            }

            testAsync "the linked orders reach the port with the main order" {
                let received = ref None

                let port =
                    { echoPort (ref []) with
                        addOrderContexts =
                            fun p main linked ->
                                received.Value <- Some(main.Id, linked |> Array.map _.Id)
                                async { return Ok p }
                    }

                let! _ =
                    OrderPlanCommand.processCmd
                        (envOver true port)
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.AddOrderContext(
                            plan,
                            ctx,
                            [| { ctx with Id = "l-1" }; { ctx with Id = "l-2" } |]
                        ))

                received.Value
                |> Expect.equal "the main order and both linked orders" (Some("c-1", [| "l-1"; "l-2" |]))
            }

            testAsync "a linked order that is no patient is refused before the port" {
                let seen = ref []

                let! answer =
                    OrderPlanCommand.processCmd
                        (envOver true (echoPort seen))
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.AddOrderContext(
                            plan,
                            ctx,
                            [|
                                { ctx with PatientData = Informedica.GenPRES.Shared.Models.PatientData.empty }
                            |]
                        ))

                answer
                |> Expect.equal "no patient" (Error(OrderPlanFailure.Failed [| Patient.noPatient |]))
                seen.Value |> Expect.isEmpty "the port never asked"
            }

            testAsync "a linked order whose argumentation is too long is refused before the port" {
                let seen = ref []
                let tooLong = String.replicate (OrderContextService.Argumentation.maxLength + 1) "a"

                let! answer =
                    OrderPlanCommand.processCmd
                        (envOver true (echoPort seen))
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.AddOrderContext(
                            plan,
                            ctx,
                            [| { ctx with Argumentation = Some tooLong } |]
                        ))

                answer |> Expect.isError "too long"
                seen.Value |> Expect.isEmpty "the port never asked"
            }

            testAsync "the totals query reaches the plan port over the contexts asked for" {
                let seen = ref []

                let! answer =
                    OrderPlanCommand.processTotals
                        (envOver true (echoPort seen))
                        {
                            PatientData = patient
                            OrderContexts = [| ctx; { ctx with Id = "l-1" } |]
                            Norms = [||]
                        }

                seen.Value |> Expect.equal "the totals asked" [ "totals" ]

                answer
                |> Result.map (fun answer -> answer.Totals, answer.RemainingVolume)
                |> Expect.equal
                    "empty totals and no remaining volume"
                    (Ok(Informedica.GenPRES.Shared.Models.Totals.empty, None))
            }

            testAsync "the remaining volume from the plan port reaches the answer to the totals query" {
                let remaining: GenOrderTypes.TotalNorm =
                    {
                        Name = "volume"
                        Min = Some(45N / 2N)
                        Max = Some 40N
                    }

                let port =
                    { echoPort (ref []) with
                        totals = fun _ _ _ -> async { return Ok(GenOrderTotals.empty, Some remaining) }
                    }

                let! answer =
                    OrderPlanCommand.processTotals
                        (envOver true port)
                        {
                            PatientData = patient
                            OrderContexts = [| ctx |]
                            Norms = [||]
                        }

                answer
                |> Result.map _.RemainingVolume
                |> Expect.equal
                    "22.5 to 40"
                    (Ok(
                        Some
                            {
                                Name = "volume"
                                Min = Some 22.5m
                                Max = Some 40m
                            }
                    ))
            }

            testAsync "the norms of a totals query reach the plan port as norms of GenORDER" {
                let received = ref None

                let port =
                    { echoPort (ref []) with
                        totals =
                            fun _ _ norms ->
                                received.Value <- Some norms
                                async { return Ok(GenOrderTotals.empty, None) }
                    }

                let! _ =
                    OrderPlanCommand.processTotals
                        (envOver true port)
                        {
                            PatientData = patient
                            OrderContexts = [| ctx |]
                            Norms = [| volume |]
                        }

                received.Value
                |> Expect.equal
                    "60.5 as 121/2"
                    (Some
                        [|
                            ({
                                Name = "volume"
                                Min = Some(121N / 2N)
                                Max = Some 80N
                            }
                            : GenOrderTypes.TotalNorm)
                        |])
            }

            testAsync "a totals query whose own patient is no patient is refused before the port" {
                let seen = ref []

                let! answer =
                    OrderPlanCommand.processTotals
                        (envOver true (echoPort seen))
                        {
                            PatientData = Informedica.GenPRES.Shared.Models.PatientData.empty
                            OrderContexts = [| ctx |]
                            Norms = [||]
                        }

                answer |> Expect.equal "no patient" (Error [| Patient.noPatient |])
                seen.Value |> Expect.isEmpty "the port never asked"
            }

            testAsync "a totals query over a context that is no patient is refused before the port" {
                let seen = ref []

                let! answer =
                    OrderPlanCommand.processTotals
                        (envOver true (echoPort seen))
                        {
                            PatientData = patient
                            OrderContexts =
                                [|
                                    { ctx with PatientData = Informedica.GenPRES.Shared.Models.PatientData.empty }
                                |]
                            Norms = [||]
                        }

                answer |> Expect.equal "no patient" (Error [| Patient.noPatient |])
                seen.Value |> Expect.isEmpty "the port never asked"
            }

            testAsync "a row filter recalculates the plan over the rows chosen" {
                let seen = ref []
                let run = OrderPlanCommand.processCmd (envOver true (echoPort seen))

                let! none = run (Informedica.GenPRES.Shared.Api.OrderPlanCommand.FilterRows([||], plan))
                let! one =
                    run (
                        Informedica.GenPRES.Shared.Api.OrderPlanCommand.FilterRows(
                            [| "c-1" |],
                            { plan with Filtered = [||] }
                        )
                    )

                seen.Value |> Expect.equal "recalculated twice" [ "recalculate"; "recalculate" ]

                [ none; one ]
                |> List.map (Result.map _.Filtered)
                |> Expect.equal "the rows as chosen" [ Ok [||]; Ok [| "c-1" |] ]
            }

            testAsync "the demo flag on every context is the environment's, not the wire's" {
                let! answer =
                    OrderPlanCommand.processCmd
                        (envOver false (echoPort (ref [])))
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.FilterRows(plan.Filtered, plan))

                answer
                |> Result.map (_.OrderContexts >> Array.map _.DemoVersion)
                |> Expect.equal "not demo" (Ok [| false |])
            }

            testAsync "the port receives the parsed plan, the verb and the plan context" {
                let seen = ref None

                let port =
                    { echoPort (ref []) with
                        evaluateContext =
                            fun p id cmd pc ->
                                seen.Value <- Some(p.Filtered, id, cmd pc.Context, pc.Category)
                                async { return Ok p }
                    }

                let! _ =
                    OrderPlanCommand.processCmd
                        (envOver false port)
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.EvaluateContext(
                            plan,
                            "c-1",
                            Informedica.GenPRES.Shared.Api.OrderViewCommand.SelectNthOrderScenario 0,
                            ctx
                        ))

                match seen.Value with
                | Some(filtered, "c-1", OrderContext.SelectNthOrderScenario _, category) ->
                    filtered |> Expect.equal "the plan parsed" [| "c-1" |]

                    category
                    |> Expect.equal
                        "the context's category"
                        (Informedica.GenOrder.Lib.Types.OrderCategory.Nutrition
                            Informedica.GenOrder.Lib.Types.NutritionCategory.TPN)
                | other -> failtest $"the port saw %A{other}"
            }

            testAsync "a draft plan is refused before the port with the server's words" {
                let seen = ref []

                let! refused =
                    OrderPlanCommand.processCmd
                        (envOver false (echoPort seen))
                        (Informedica.GenPRES.Shared.Api.OrderPlanCommand.FilterRows(
                            [||],
                            Informedica.GenPRES.Shared.Models.OrderPlan.empty
                        ))

                refused
                |> Expect.equal "no patient" (Error(OrderPlanFailure.Failed [| Patient.noPatient |]))
                seen.Value |> Expect.isEmpty "the port never asked"
            }

            test "the refusals in the server's words" {
                let words = OrderPlanMapper.words

                OrderPlanError.NotNarrowed 2
                |> words
                |> Expect.equal "not narrowed" "Choose one order first: 2 candidates remain"

                OrderPlanError.OrderHeld "o"
                |> words
                |> Expect.equal "held" "The plan already holds this order"

                OrderPlanError.BrokenLink(LinkError.NoSuchMainOrder "c-9")
                |> words
                |> Expect.equal "no main order" "The main order c-9 is not in the plan"

                OrderPlanError.BrokenLink(LinkError.NotAllowed "paracetamol")
                |> words
                |> Expect.equal "not allowed" "No link rule links this order to the main order paracetamol"

                OrderPlanError.OrderRefused("ataluren", OrderPlanError.BrokenLink LinkError.MainOrderRequired)
                |> words
                |> Expect.equal "an order of a group" "ataluren: This order is only prescribed with its main order"

                OrderPlanError.BrokenLink LinkError.MainOrderRequired
                |> words
                |> Expect.equal "main order required" "This order is only prescribed with its main order"

                DtoError.BrokenLink("c-2", LinkError.MainOrderLinked "c-1")
                |> OrderContextMapper.words
                |> Expect.equal "a stored link" "Context c-2: The main order c-1 is itself linked to another order"

                OrderPlanError.NoSuchContext "c-9"
                |> words
                |> Expect.equal "no context" "The plan holds no context c-9"
            }

            testAsync "the port refuses a pick the rules no longer offer, with the refusal" {
                let picked =
                    { ctx with
                        Category = OrderCategory.Medication
                        Filter = { Informedica.GenPRES.Shared.Models.OrderContext.filter with Generic = Some "glucose" }
                    }

                match
                    OrderContextService.parse readAt picked,
                    OrderPlanCommand.parsePlan readAt { plan with OrderContexts = [| picked |] }
                with
                | Ok pc, Ok p ->
                    let sut = Adapters.makeAppEnv (SolutionRulesProvider([||], [||]))
                    let! answer = sut.orderPlan.evaluateContext p "c-1" OrderContext.UpdateOrderContext pc

                    match answer with
                    | Error(OrderPlanFailure.Refused refusal) ->
                        refusal |> Expect.equal "says why" OrderContextRefusal.NoDoseRules
                    | other -> failtest $"expected the refusal, got %A{other}"
                | parsed -> failtest $"expected a context and a plan, got %A{parsed}"
            }
        ]
