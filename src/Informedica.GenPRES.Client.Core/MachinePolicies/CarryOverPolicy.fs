namespace Informedica.GenPRES.Client.Core.MachinePolicies

/// Decides what the hand-over machine needs to know of the order plan and the Session of its own tab.
module CarryOverPolicy =

    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines
    open PlanWorkPolicy
    open CarryOverMachine
    open OrderPlanMachine
    open SessionMachine


    /// Returns what the hand-over machine needs to know of an order plan: whether it is as it opened, the orders
    /// and the norms of the totals of an order plan with unsigned changes, and whether a request of the order plan
    /// is out. An order plan without orders has nothing to hand over.
    let planHolding plan =
        let opened = plan |> OrderPlanState.plan
        let idle = (OrderPlanState.inFlightRequest plan).IsNone
        let work = plan |> OrderPlanState.work

        {
            Unchanged = idle && opened.IsSome && work = PlanWork.AsSigned
            Unsigned =
                match opened with
                | Some tp when work = PlanWork.Changed && tp.OrderContexts.Length > 0 ->
                    Some(tp.OrderContexts, tp.Norms)
                | _ -> None
            RequestOut = not idle
        }


    /// Returns the user and the patient of an open Session, also while it closes; None for an anonymous Session or
    /// one without a patient. A close that fails leaves the Session open, so the owner stays until the close ended.
    let ownerOf view =
        match view with
        | SessionView.Open opened
        | SessionView.Closing opened ->
            match opened.User, opened.PatientContext with
            | Some user, Some pc ->
                Some
                    {
                        UserId = user.UserId
                        PatientId = pc.PatientId
                    }
            | _ -> None
        | _ -> None
