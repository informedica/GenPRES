/// The order context path on the domain-typed port: the contract model parsed in, the verb
/// mapped, the port's plan context mapped out with the environment's demo flag.
module Informedica.GenPRES.Server.Tests.OrderContextSwitchTests

open Expecto
open Expecto.Flip
open Informedica.Utils.Lib.BCL
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
// after Expecto, whose FocusState has a Normal case too
open Informedica.GenPRES.Shared.Types
open ServerApi
open Informedica.GenPRES.Server.Tests.TestTotals
open Informedica.GenPRES.Server.Tests.StubAdapterTests.StubAdapters

module GenOrderTypes = Informedica.GenOrder.Lib.Types
module GenOrderTotals = Informedica.GenOrder.Lib.Totals
module ContractModels = Informedica.GenPRES.Shared.Models

type CoreError = Informedica.GenCore.Lib.Patients.PatientDataError


let patient = StubEhrPatient.contractPatient

let ctx: OrderContext =
    { Informedica.GenPRES.Shared.Models.OrderContext.empty with
        Id = "c-1"
        Category = OrderCategory.Nutrition NutritionCategory.TPN
        DemoVersion = true
        Filter = { Informedica.GenPRES.Shared.Models.OrderContext.filter with Generic = Some "glucose" }
        PatientData = patient
        Totals =
            { Informedica.GenPRES.Shared.Models.Totals.empty with
                Volume =
                    Some
                        {
                            Item = TotalItem.Volume
                            Label = "volume"
                            Unit = "mL/kg/dag"
                            Norm = noNorm
                            Value = Valid [| Normal "10 ml" |]
                            NormText = Valid [||]
                            State = TotalState.WithinNorm
                            Source = NormSource.Standard
                        }
            }
    }

let echo: OrderContextPort =
    {
        evaluate = fun _ pc -> async { return Ok(Evaluated pc) }
        linkedOrders = fun _ -> async { return Ok [||] }
        totals = fun _ _ -> async { return Ok GenOrderTotals.empty }
        volumeCorrection = fun _ _ _ -> async { return Ok None }
    }

/// A port whose totals function notes the norms it is asked with and answers no totals.
let notingTotals (asked: GenOrderTypes.TotalNorm[] list ref) =
    { echo with
        totals =
            fun _ norms ->
                asked.Value <- norms :: asked.Value
                async { return Ok GenOrderTotals.empty }
    }


/// A norm the prescriber set for the volume.
let volumeNorm min max : TotalNorm =
    {
        Name = "volume"
        Min = min
        Max = max
    }

let envOver demo (port: OrderContextPort) =
    { makeEnv (formularyAlwaysOk Informedica.GenPRES.Shared.Models.Formulary.empty) port with demo = demo }


[<Tests>]
let tests =
    testList
        "the order context switch-over"
        [
            testAsync "the answer is the port's plan context as the contract model, the demo flag the environment's" {
                let! answer =
                    OrderContextCommand.processViewCmd
                        (envOver false echo)
                        (Informedica.GenPRES.Shared.Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         ctx)

                match answer with
                | Ok(OrderContextResponse.Evaluated(a, _)) ->
                    a
                    |> Expect.equal "the context as sent, but for the demo flag" { ctx with DemoVersion = false }
                | other -> failtest $"expected the context evaluated, got: %A{other}"

                let! demo =
                    OrderContextCommand.processViewCmd
                        (envOver true echo)
                        (Informedica.GenPRES.Shared.Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         ctx)

                match demo with
                | Ok(OrderContextResponse.Evaluated(a, _)) ->
                    a.DemoVersion |> Expect.isTrue "demo as the environment says"
                | other -> failtest $"expected the context evaluated, got: %A{other}"
            }

            testAsync "the port's refusal is the response, the context as sent with why in the contract's words" {
                let port: OrderContextPort =
                    { echo with evaluate = fun _ pc -> async { return Ok(Refused(pc, Refusal.NoDoseRulesForPatient)) } }

                let! answer =
                    OrderContextCommand.processViewCmd
                        (envOver false port)
                        (Informedica.GenPRES.Shared.Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         ctx)

                match answer with
                | Ok(OrderContextResponse.Refused(a, OrderContextRefusal.NoDoseRulesForPatient)) ->
                    a.Filter.Generic |> Expect.equal "the pick kept" (Some "glucose")
                    a.Id |> Expect.equal "the id kept" "c-1"
                | other -> failtest $"expected the refusal, got: %A{other}"
            }

            test "every refusal maps to the contract's case of the same name" {
                [
                    Refusal.NoDoseRules
                    Refusal.NoDoseRulesForPatient
                    Refusal.NoProducts
                    Refusal.MeasurementMissing
                    Refusal.NoDiluent
                    Refusal.NotSolved
                    Refusal.NoAdjustedDose
                    Refusal.NoDoseFitsTime
                ]
                |> List.map OrderContextService.refusalToModel
                |> Expect.equal
                    "the same cases"
                    [
                        OrderContextRefusal.NoDoseRules
                        OrderContextRefusal.NoDoseRulesForPatient
                        OrderContextRefusal.NoProducts
                        OrderContextRefusal.MeasurementMissing
                        OrderContextRefusal.NoDiluent
                        OrderContextRefusal.NotSolved
                        OrderContextRefusal.NoAdjustedDose
                        OrderContextRefusal.NoDoseFitsTime
                    ]
            }

            test "a refusal shows the user the detail of each message, without the header of its kind" {
                [
                    ErrorMsg(MessageContent.create MessageKind.NoDoseRules [] "No dose rules", None)
                    ErrorMsg(MessageContent.create MessageKind.LoadFailed [ "getData" ] "", None)
                ]
                |> OrderContextService.refusal
                |> Expect.equal
                    "the detail, or the full text when the detail is blank"
                    [| "No dose rules\nLoads that failed: getData" |]
            }

            testAsync "the port receives the verb over the parsed context, id and category included" {
                let seen = ref None

                let port: OrderContextPort =
                    { echo with
                        evaluate =
                            fun cmd pc ->
                                seen.Value <- Some(cmd pc.Context, pc.Id, pc.Category)
                                async { return Ok(Evaluated pc) }
                    }

                let! _ =
                    OrderContextCommand.processViewCmd
                        (envOver false port)
                        (Informedica.GenPRES.Shared.Api.OrderViewCommand.SelectNthOrderScenario 0, ctx)

                match seen.Value with
                | Some(OrderContext.SelectNthOrderScenario(domainCtx, _), id, category) ->
                    domainCtx.Filter.Generic |> Expect.equal "the context parsed" (Some "glucose")
                    id |> Expect.equal "the plan's id" "c-1"

                    category
                    |> Expect.equal
                        "the plan's category"
                        (Informedica.GenOrder.Lib.Types.OrderCategory.Nutrition
                            Informedica.GenOrder.Lib.Types.NutritionCategory.TPN)
                | other -> failtest $"the port saw %A{other}"
            }

            testAsync "a draft that is no patient is refused before the port, with the server's words" {
                let asked = ref false

                let port: OrderContextPort =
                    { echo with
                        evaluate =
                            fun _ pc ->
                                asked.Value <- true
                                async { return Ok(Evaluated pc) }
                    }

                let! answer =
                    OrderContextCommand.processViewCmd
                        (envOver false port)
                        (Informedica.GenPRES.Shared.Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         { ctx with PatientData = Informedica.GenPRES.Shared.Models.PatientData.empty })

                answer |> Expect.equal "no patient" (Error [| Patient.noPatient |])
                asked.Value |> Expect.isFalse "the port never asked"
            }

            testAsync "the port's failure is the answer" {
                let port: OrderContextPort =
                    { echo with evaluate = fun _ _ -> async { return Error [| "ctx error" |] } }

                let! answer =
                    OrderContextCommand.processViewCmd
                        (envOver false port)
                        (Informedica.GenPRES.Shared.Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         ctx)

                answer |> Expect.equal "propagated" (Error [| "ctx error" |])
            }

            testAsync "the norms of a context totals query reach the port as norms of GenORDER" {
                let asked = ref []

                let! answer =
                    OrderContextCommand.processTotals
                        (envOver true (notingTotals asked))
                        {
                            OrderContext = ctx
                            Norms = [| volumeNorm (Some 60.5m) (Some 80m) |]
                        }

                answer |> Expect.equal "the totals of the port" (Ok ContractModels.Totals.empty)

                asked.Value
                |> Expect.equal
                    "60.5 as 121/2"
                    [
                        [|
                            ({
                                Name = "volume"
                                Min = Some(121N / 2N)
                                Max = Some 80N
                            }
                            : GenOrderTypes.TotalNorm)
                        |]
                    ]
            }

            testAsync "a context totals query with a minimum above its maximum is refused before the port" {
                let asked = ref []

                let! answer =
                    OrderContextCommand.processTotals
                        (envOver true (notingTotals asked))
                        {
                            OrderContext = ctx
                            Norms = [| volumeNorm (Some 80m) (Some 60m) |]
                        }

                answer |> Expect.isError "refused"
                asked.Value |> Expect.isEmpty "the port never asked"
            }

            testAsync "a context totals query over a context that is no patient is refused before the port" {
                let asked = ref []

                let! answer =
                    OrderContextCommand.processTotals
                        (envOver true (notingTotals asked))
                        {
                            OrderContext = { ctx with PatientData = ContractModels.PatientData.empty }
                            Norms = [||]
                        }

                answer |> Expect.equal "no patient" (Error [| Patient.noPatient |])
                asked.Value |> Expect.isEmpty "the port never asked"
            }

            test "the words for a Dto that is no context" {
                DtoError.PatientDataNotEnough CoreError.NoAgeOrMeasuredWeightAndHeight
                |> OrderContextMapper.words
                |> Expect.equal "the patient's" Patient.noPatient

                DtoError.PatientData "Weight in kg is too high"
                |> OrderContextMapper.words
                |> Expect.equal "the text of GenCORE" "Weight in kg is too high"

                DtoError.OrderNotCreated "x"
                |> OrderContextMapper.words
                |> Expect.stringContains "the order's" "x"
            }
        ]
