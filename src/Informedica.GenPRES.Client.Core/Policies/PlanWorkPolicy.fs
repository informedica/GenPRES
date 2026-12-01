namespace Informedica.GenPRES.Client.Core.Policies

/// Holds the PlanWork type, which says whether the order plan changed since the version last opened or signed.
module PlanWorkPolicy =

    open Informedica.GenPRES.Shared.Api


    /// Whether the order plan has changed since the version last opened or signed.
    [<RequireQualifiedAccess>]
    type PlanWork =
        /// The plan is the version last opened or signed, or empty when none was opened.
        | AsSigned
        /// Commands changed the plan since; the changes are not signed.
        | Changed


    /// Tells whether an order plan command changes the plan and returns the plan work state after a command.
    module PlanWork =

        /// Whether a plan command changes the plan: evaluating an order context, adding orders, opening a
        /// new nutrition context and removing contexts do; a row filter, the norms of the totals and opening a
        /// version do not, since a norm is set for the patient, as the patient data are. A patient data update
        /// does not by itself; the returned plan shows whether the orders changed.
        let changedBy (cmd: OrderPlanCommand) =
            match cmd with
            | OrderPlanCommand.UpdatePatientData _
            | OrderPlanCommand.FilterRows _
            | OrderPlanCommand.SetNorms _
            | OrderPlanCommand.Open _ -> false
            | OrderPlanCommand.EvaluateContext _
            | OrderPlanCommand.AddOrderContext _
            | OrderPlanCommand.AddOrderContexts _
            | OrderPlanCommand.RemoveOrderContexts _ -> true


        /// The plan work state after a command.
        let afterCommand (cmd: OrderPlanCommand) (work: PlanWork) = if changedBy cmd then PlanWork.Changed else work
