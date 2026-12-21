namespace Informedica.GenPRES.Client.Core.MachinePolicies

/// Decides what the hand-over machine needs to know of the order plan and the Session of its own tab.
module CarryOverPolicy =

    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines
    open PlanWorkPolicy
    open CarryOverMachine
    open OrderPlanMachine
    open SessionMachine


    /// Returns what the hand-over machine needs to know of an order plan: whether it is as it opened, and the
    /// orders and the norms of the totals of an order plan with unsigned changes. An order plan without orders or
    /// one that opens carried orders has nothing to hand over: while the carried orders open, the order plan as it
    /// opened still shows.
    let planHolding plan =
        let opened = plan |> OrderPlanState.plan
        let idle = (OrderPlanState.inFlightRequest plan).IsNone
        let work = plan |> OrderPlanState.work

        {
            Unchanged = idle && opened.IsSome && work = PlanWork.AsSigned
            Unsigned =
                match opened with
                | Some tp when
                    work = PlanWork.Changed
                    && tp.OrderContexts.Length > 0
                    && not (OrderPlanState.carrying plan)
                    ->
                    Some(tp.OrderContexts, tp.Norms)
                | _ -> None
        }


    /// Returns the user and the patient of an open Session; None for an anonymous Session or one without a
    /// patient.
    let ownerOf view =
        match view with
        | SessionView.Open opened ->
            match opened.User, opened.PatientContext with
            | Some user, Some pc ->
                Some
                    {
                        UserId = user.UserId
                        PatientId = pc.PatientId
                    }
            | _ -> None
        | _ -> None
