module Informedica.GenPRES.Server.Tests.TotalsTests

open System
open Informedica.Utils.Lib.BCL
open Informedica.GenPRES.Shared
open Informedica.GenPRES.Shared.Types
open Expecto
open Informedica.GenForm.Lib
open Swensen.Unquote

open Informedica.GenPRES.Server.Tests.TestDates
open Informedica.GenPRES.Server.Tests.TestProviders


module GenOrderTypes = Informedica.GenOrder.Lib.Types
module GenOrderTotals = Informedica.GenOrder.Lib.Totals
module PlanContext = Informedica.GenOrder.Lib.PlanContext


type TotalsSpy() =
    let mutable callCount = 0
    member this.CallCount = callCount

    interface Resources.IResourceProvider with
        // the rule set rows answer one TPN row, a nutrition slot reads them; there are no route mappings and
        // no FormRoute rows, so no order counts in the totals; every other resource raises
        member _.Get(key: Resources.ResourceKey<'T>) : 'T =
            if key.Name = Resources.Keys.ruleSetData.Name then
                unbox<'T>(
                    box
                        [|
                            {
                                RuleSetData.Category = "TPN"
                                RuleSetData.Label = "TPN"
                                RuleSetData.Indication = "TPN"
                                RuleSetData.Generic = ""
                                RuleSetData.Location = None
                                RuleSetData.Department = None
                            }
                        |]
                )
            else
                raise (NotImplementedException())
        member _.GetData() = raise (NotImplementedException())
        member _.GetDoseRules() = raise (NotImplementedException())
        member _.GetEnteralFeeding() = raise (NotImplementedException())
        member _.GetFormRoutes() = [||]
        member _.GetFormularyProducts() = raise (NotImplementedException())
        member _.GetGStandProvider() = raise (NotImplementedException())
        member _.GetDepartments() = raise (NotImplementedException())
        member _.GetLocations() = raise (NotImplementedException())
        member _.GetParenteralMeds() = raise (NotImplementedException())
        member _.GetProducts() = raise (NotImplementedException())
        member _.GetReconstitution() = raise (NotImplementedException())
        member _.GetRenalRules() = raise (NotImplementedException())
        member _.GetResourceInfo() = raise (NotImplementedException())
        member _.GetRouteMappings() = [||]
        member _.GetSolutionRules() = raise (NotImplementedException())

        member _.GetTotals() =
            callCount <- callCount + 1
            [||]

        member _.GetUnitMappings() = raise (NotImplementedException())
        member _.GetValidForms() = raise (NotImplementedException())

/// A provider holding no rules that counts every read of the totals data, so that an evaluation gets as
/// far as the totals of its context.
type EvaluatingTotalsSpy() =
    inherit OrderPlanTests.RulesOf([||])

    let mutable callCount = 0
    member this.CallCount = callCount

    interface Resources.IResourceProvider with
        member _.GetDoseRules() = [||]
        member _.GetRouteMappings() = [||]

        member _.GetTotals() =
            callCount <- callCount + 1
            [||]


/// The stub platform's patient in the domain: the port is typed on domain values.
let patient () =
    ServerApi.Patient.parse readAt ServerApi.StubEhrPatient.contractPatient
    |> Result.defaultWith (fun e -> invalidOp $"no patient: %A{e}")


let emptyPlan () = Informedica.GenOrder.Lib.OrderPlan.create (patient ()) [||]


let emptyContext () =
    ServerApi.OrderContextService.parse
        readAt
        { Models.OrderContext.empty with PatientData = ServerApi.StubEhrPatient.contractPatient }
    |> Result.defaultWith (fun e -> invalidOp $"no plan context: %A{e}")

[<Tests>]
let tests =
    testList
        "Totals Tests"
        [
            testAsync "recalculate doesn't cache totals" {
                let spy = TotalsSpy()
                let sut = Adapters.makeAppEnv spy
                let countBefore = spy.CallCount

                let! _ = sut.orderPlan.recalculate (emptyPlan ())

                let countAfter = spy.CallCount
                countBefore <! countAfter
            }

            // the totals data is read only when an evaluation records totals, so the spy's evaluation must
            // get that far
            testAsync "evaluateContext does not cache totals" {
                let spy = EvaluatingTotalsSpy()
                let sut = Adapters.makeAppEnv spy
                let countBefore = spy.CallCount

                let dummyCmd = Informedica.GenOrder.Lib.OrderContext.UpdateOrderContext
                let! _ = sut.orderPlan.evaluateContext (emptyPlan ()) "dummy ID" dummyCmd (emptyContext ())

                let countAfter = spy.CallCount
                countBefore <! countAfter
            }

            testAsync "openWith recomputes the totals over the contexts opened" {
                let spy = TotalsSpy()
                let sut = Adapters.makeAppEnv spy
                let countBefore = spy.CallCount

                let! _ = sut.orderPlan.openWith (patient ()) [||] [||]

                let countAfter = spy.CallCount
                countBefore <! countAfter
            }

            testAsync "openWith keeps the norms of the version opened" {
                let norm: GenOrderTypes.TotalNorm =
                    {
                        Name = "volume"
                        Min = Some 60N
                        Max = Some 80N
                    }

                let sut = Adapters.makeAppEnv (TotalsSpy())
                let! opened = sut.orderPlan.openWith (patient ()) [||] [| norm |]

                opened |> Result.map _.Norms =! Ok [| norm |]
            }

            testAsync "removeOrderContexts doesn't cache totals" {
                let spy = TotalsSpy()
                let sut = Adapters.makeAppEnv spy
                let countBefore = spy.CallCount

                let! _ = sut.orderPlan.removeOrderContexts (emptyPlan ()) [| "dummy ID" |]

                let countAfter = spy.CallCount
                countBefore <! countAfter
            }
        ]


/// The totals of an order context from the order context port, for the totals query of a context.
module ContextTotalsFixtures =

    open OrderPlanTests.Fixtures
    open OrderPlanTests.TotalsOverFixtures


    /// The port over a volume row of 0.5 to 3 mL/kg/day; the infusion of 0.525 to 2.1 mL/kg/day lies within it.
    /// The provider raises on every rule read, so a total that is answered was calculated without an evaluation.
    let port () =
        TotalsOnly(formRoutes, [| volumeRow (Some(1N / 2N)) (Some 3N) |])
        |> Adapters.makeAppEnv
        |> _.orderContext


    /// A plan context for the child of 32 kg with a scenario of the infusion for every id.
    let planContext (ids: string[]) =
        ids
        |> Array.map (fun id -> { infusion with Name = id })
        |> context
        |> fun ctx -> { ctx with PatientData = child }
        |> PlanContext.create "c-1" GenOrderTypes.OrderCategory.Medication


    /// The state and the source of the volume total of the plan context with the norms.
    let volumeOf norms pc =
        async {
            let! totals = port().totals pc norms

            return
                totals
                |> Result.map (
                    List.tryFind (fun t -> t.Item = GenOrderTypes.TotalItem.Volume)
                    >> Option.map (fun v -> v.State, v.Source)
                )
        }


[<Tests>]
let contextTotalsTests =
    testList
        "the totals of a context from the port"
        [
            testAsync "a context with one scenario is checked against the standard norm, without an evaluation" {
                let! volume =
                    ContextTotalsFixtures.planContext [| "o-1" |]
                    |> ContextTotalsFixtures.volumeOf [||]

                volume
                =! Ok(Some(GenOrderTypes.TotalState.WithinNorm, GenOrderTypes.NormSource.Standard))
            }

            // two infusions are 1.05 to 4.2 mL/kg/day, partly above the maximum of 3
            testAsync "a context with two scenarios counts both" {
                let! volume =
                    ContextTotalsFixtures.planContext [| "o-1"; "o-2" |]
                    |> ContextTotalsFixtures.volumeOf [||]

                volume
                =! Ok(Some(GenOrderTypes.TotalState.AboveNorm, GenOrderTypes.NormSource.Standard))
            }

            testAsync "a norm gives a total checked against it, with a custom norm" {
                let norm: GenOrderTypes.TotalNorm =
                    {
                        Name = "volume"
                        Min = Some 1N
                        Max = Some 3N
                    }

                let! volume =
                    ContextTotalsFixtures.planContext [| "o-1" |]
                    |> ContextTotalsFixtures.volumeOf [| norm |]

                volume
                =! Ok(Some(GenOrderTypes.TotalState.BelowNorm, GenOrderTypes.NormSource.Custom))
            }

            testAsync "a context without scenarios has a volume of 0" {
                let! volume = ContextTotalsFixtures.planContext [||] |> ContextTotalsFixtures.volumeOf [||]

                volume
                =! Ok(Some(GenOrderTypes.TotalState.BelowNorm, GenOrderTypes.NormSource.Standard))
            }
        ]
