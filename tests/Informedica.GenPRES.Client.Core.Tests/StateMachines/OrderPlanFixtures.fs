/// The order plan machine states and messages the machine tests share.
module Informedica.GenPRES.Client.Core.Tests.StateMachines.OrderPlanFixtures

open Informedica.GenPRES.Client.Core.Policies
open Informedica.GenPRES.Client.Core.StateMachines
open System
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Api
open PlanWorkPolicy
open OrderPlanMachine
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures


let noPatientData = OrderPlanState.noPatientData

let settled = OrderPlanState.settled patient

/// The patient machine with no change under way, and with one under way.
let noPatientChange = PatientMachine.PatientState.init (Some draft)

let patientChanging =
    noPatientChange
    |> PatientMachine.PatientState.transition (PatientMachine.PatientMsg.Changed(Some otherDraft, "p-1"))
    |> fst

/// A change under way over the plan in the cart for the patient, the one a failed change goes back to.
let recalculatingFor pat (tp: OrderPlan) (selected: string option) request (sent: OrderPlanCommand) =
    OrderPlanState.changing pat tp selected sent request

let recalculating = recalculatingFor patient

/// The state while a version without norms opens.
let loading pat contexts request = OrderPlanState.opening pat contexts [||] request

let shown = settled one None

let transition = OrderPlanState.transition

/// The page's message for a wire command, the plan in it left out: the machine builds the
/// command over the plan it holds.
let pageMsg (cmd: OrderPlanCommand, request) =
    let change =
        match cmd with
        | OrderPlanCommand.AddOrderContext(_, ctx, linked) -> OrderPlanChange.Add(ctx, linked)
        | OrderPlanCommand.AddOrderContexts(_, contexts) -> OrderPlanChange.AddMany contexts
        | OrderPlanCommand.RemoveOrderContexts(_, ids) -> OrderPlanChange.Remove ids
        | OrderPlanCommand.FilterRows(ids, _) -> OrderPlanChange.FilterRows ids
        | OrderPlanCommand.EvaluateContext(_, id, ctxCmd, _) -> OrderPlanChange.OrderDialogCommand(id, ctxCmd)
        | OrderPlanCommand.UpdatePatientData _
        | OrderPlanCommand.SetNorms _
        | OrderPlanCommand.Open _ -> invalidArg (nameof cmd) "no page sends this command"

    OrderPlanMsg.Change(change, request)
