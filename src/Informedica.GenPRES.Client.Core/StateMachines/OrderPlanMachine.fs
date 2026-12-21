namespace Informedica.GenPRES.Client.Core.StateMachines

/// Tracks the order plan from no patient data to an open plan, through changes and recalculations, one request at a
/// time. The App carries out the effects.
///
/// The pages are disabled while a request runs. A response is used only when its request id matches, so an older
/// response never replaces a newer plan. Clearing the patient drops the request in progress, and its response is
/// ignored. A failed change leaves the plan unchanged, so the user can retry.
module OrderPlanMachine =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Shared.Api
    open PlanWorkPolicy


    /// The plan; a request in progress is in the InFlight field of the state.
    [<RequireQualifiedAccess>]
    type OrderPlanCart =
        /// No patient data. The signed version of the session, with its patient data, contexts and norms of the
        /// totals, waits here and opens with the first patient data, because the version arrives first.
        | NoPatientData of signedVersion: (PatientData * OrderContext[] * TotalNorm[]) option
        /// The plan from the last response, which a failed change returns to. While a version opens, this is
        /// the empty plan for the current patient, and the version is in the request.
        | Opened of PatientData * OrderPlan


    /// A change a page asks for. It does not carry a plan; the machine builds the command from its own plan.
    [<RequireQualifiedAccess>]
    type OrderPlanChange =
        /// Adds a context from the workbench or a nutrition slot, narrowed to a single scenario, with the
        /// selected linked orders, each narrowed to its selected scenario.
        | Add of OrderContext * linked: OrderContext[]
        /// Adds contexts from a list or from the nutrition slots, each narrowed to a single scenario, each with
        /// its linked orders. The server links each linked order to its main order.
        | AddMany of (OrderContext * OrderContext[])[]
        /// Removes the contexts with these ids.
        | Remove of ids: string[]
        /// Shows only the rows of the contexts with these ids; the totals follow the rows.
        | FilterRows of ids: string[]
        /// Sets the norm of the total with the name of the norm, replacing a norm set before for that total.
        | SetNorm of TotalNorm
        /// Removes the norm set for the total with this name, so the total has the norm of the Totals sheet
        /// again.
        | ResetNorm of name: string
        /// Applies an order dialog command to the context with this id.
        | OrderDialogCommand of contextId: string * OrderViewCommand


    /// Builds the plan command for a change that a page asks for. Returns None for an order dialog command on a missing
    /// or locked context.
    module OrderPlanChange =

        /// Builds the plan command for the change. An order dialog command gives None when the context is not
        /// in the plan or is locked. A norm that is not valid gives None.
        let command (tp: OrderPlan) (change: OrderPlanChange) =
            match change with
            | OrderPlanChange.Add(ctx, linked) -> Some(OrderPlanCommand.AddOrderContext(tp, ctx, linked))
            | OrderPlanChange.AddMany contexts -> Some(OrderPlanCommand.AddOrderContexts(tp, contexts))
            | OrderPlanChange.Remove ids -> Some(OrderPlanCommand.RemoveOrderContexts(tp, ids))
            | OrderPlanChange.FilterRows ids -> Some(OrderPlanCommand.FilterRows(ids, tp))
            | OrderPlanChange.SetNorm norm when norm |> TotalNorm.isValid ->
                Some(OrderPlanCommand.SetNorms(tp.Norms |> TotalNorm.set norm, tp))
            | OrderPlanChange.SetNorm _ -> None
            | OrderPlanChange.ResetNorm name -> Some(OrderPlanCommand.SetNorms(tp.Norms |> TotalNorm.remove name, tp))
            | OrderPlanChange.OrderDialogCommand(id, cmd) ->
                tp.OrderContexts
                |> Array.tryFind (fun c -> c.Id = id)
                |> Option.filter (PlanContextPolicy.locked tp >> not)
                |> Option.map (fun ctx -> OrderPlanCommand.EvaluateContext(tp, id, cmd, ctx))


    /// The state of the order plan machine. It is private; the pages read an OrderPlanView instead.
    type OrderPlanState =
        private
            {
                /// The plan.
                Cart: OrderPlanCart
                /// The command in progress and the request id its response must match.
                InFlight: (OrderPlanCommand * string) option
                /// The id of the context the dialog shows.
                Selected: string option
                /// Whether the plan changed since the version last opened or signed; the leave-page guard
                /// reads it.
                Work: PlanWork
                /// The contexts of the version last opened or signed; new and changed orders are compared
                /// against these.
                Opened: OrderContext[]
                /// Whether the patient data update in progress follows an opened version. Such an update shows
                /// no summary; the orders show their notes and the sign dialog shows the changes.
                Following: bool
                /// Whether the open in progress opens the unsigned orders carried over from another tab. They stay
                /// unsigned, so the version last opened or signed stays the base of the differences.
                Carrying: bool
                /// The state before a recalculation from the dialog, restored when the recalculation list
                /// closes without a selection; None while the list is closed.
                BeforeRecalculation: OrderPlanState option
            }


    /// A message to the order plan machine. A message that starts a request carries the request id, so the
    /// response can be matched to it.
    [<RequireQualifiedAccess>]
    type OrderPlanMsg =
        /// The patient data is set, updated or cleared; the plan is recalculated for it.
        | PatientDataChanged of PatientData option * request: string
        /// The signed version the session opened with. It replaces the plan when no request is in progress.
        | OpenSignedPlan of SignedOrderPlan * request: string
        /// A change from a page, applied to the current plan.
        | Change of OrderPlanChange * request: string
        /// The response to the request with this id; Error when the rules refused the command, or the server or the
        /// call failed.
        | Answered of request: string * Result<OrderPlan, OrderPlanFailure>
        /// Selects the context the dialog shows, by id.
        | SelectContext of string option
        /// The recalculation list closed without a selection. Restores the state before the recalculation,
        /// so the response to the recalculation is ignored.
        | RestoreField
        /// The plan was signed; it had no change meanwhile, so it equals the signed version.
        | Signed
        /// Opens the unsigned orders and the norms of the totals carried over from another tab, on the current
        /// patient data, while the plan is as it opened and no request is in progress.
        | OpenCarried of OrderContext[] * TotalNorm[] * request: string
        /// The unsigned orders went to another tab: the plan is emptied and has nothing unsigned.
        | HandedOver


    /// An effect the App carries out for the order plan machine.
    [<RequireQualifiedAccess>]
    type OrderPlanEffect =
        /// Sends the plan command with this request id.
        | CallPlan of OrderPlanCommand * request: string
        /// Checks the medications for interactions; fewer than two clears the warnings.
        | CheckInteractions of string list
        /// Shows these errors to the user.
        | TellError of string[]
        /// Shows the user why the rules refused the command, naming the picks of the order context.
        | TellRefused of OrderContextRefusal * picks: string
        /// The awaited response arrived, so an earlier error can be closed.
        | TellAnswered
        /// The orders were recalculated for new patient data; shows the prescriber one summary.
        | TellPatientDataChanged of Alert.PatientDataSummary
        /// The plan could not be recalculated for the patient data, so the same data can be sent again.
        | PatientDataNotFollowed
        /// An order was added to the plan, so its source can be cleared: the nutrition slot with this id, or
        /// the workbench when None.
        | OrderAdded of slotId: string option
        /// The orders carried over from another tab opened in the plan.
        | CarriedOpened
        /// The orders carried over from another tab could not be opened in the plan.
        | CarriedNotOpened
        /// The plan was emptied while it opened the orders carried over from another tab.
        | CarriedDropped


    /// The view of the order plan state for the pages. Pages render Settled and Changing the same way, so the
    /// screen stays filled during a request. The dialog works in both; other commands are sent from Settled
    /// only.
    [<RequireQualifiedAccess>]
    type OrderPlanView =
        /// No patient data, so no plan.
        | NoPatientData
        /// The plan from the last response, with the context the dialog shows.
        | Settled of OrderPlan * selected: string option
        /// A change in progress, with the plan to show meanwhile. For a patient data update or a row filter,
        /// this is the sent plan with the change applied, so the selected rows show at once; otherwise the
        /// current plan. While carried orders open, this is the current plan until they are calculated again.
        | Changing of OrderPlan * selected: string option


    /// Tells whether the plan in an order plan view has an order with a given order id.
    module OrderPlanView =

        /// Whether the plan has an order with this order id, so the prescribe button is not offered again.
        /// The id is compared with order ids, not context ids.
        let hasOrder orderId view =
            match view with
            | OrderPlanView.Settled(tp, _)
            | OrderPlanView.Changing(tp, _) -> OrderPlan.orders tp |> Array.exists (fun sc -> sc.Order.Id = orderId)
            | OrderPlanView.NoPatientData -> false


    /// Holds the constructors, the readers and the transition of the order plan machine.
    module OrderPlanState =

        /// The state with no patient data and no request.
        let noPatientData =
            {
                Cart = OrderPlanCart.NoPatientData None
                InFlight = None
                Selected = None
                Work = PlanWork.AsSigned
                Opened = [||]
                Following = false
                Carrying = false
                BeforeRecalculation = None
            }


        /// The state with no patient data and the signed version of the session, its patient data, contexts
        /// and norms, waiting for the first patient data.
        /// Only the tests call it: the state record is private, so the tests cannot build this state themselves.
        let withSignedVersion signedOn contexts norms =
            { noPatientData with Cart = OrderPlanCart.NoPatientData(Some(signedOn, contexts, norms)) }


        /// The state while a version opens: the empty plan is shown and the contexts and norms are in the
        /// request.
        /// Only the tests call it: the state record is private, so the tests cannot build this state themselves.
        let opening pat contexts norms request =
            { noPatientData with
                Cart = OrderPlanCart.Opened(pat, OrderPlan.create pat [||])
                InFlight = Some(OrderPlanCommand.Open(pat, contexts, norms), request)
            }


        /// The state with the plan of an opened version and no request.
        /// Only the tests call it: the state record is private, so the tests cannot build this state themselves.
        let settled pat tp selected =
            { noPatientData with
                Cart = OrderPlanCart.Opened(pat, tp)
                Selected = selected
                Opened = tp.OrderContexts
            }


        /// The state with a change in progress on the plan of an opened version; a failure returns to that
        /// plan.
        /// Only the tests call it: the state record is private, so the tests cannot build this state themselves.
        let changing pat tp selected sent request = { settled pat tp selected with InFlight = Some(sent, request) }


        /// Sets whether the plan changed since the version last opened or signed.
        /// Only the tests call it: the state record is private, so the tests cannot set the field themselves.
        let withWork work (state: OrderPlanState) = { state with Work = work }


        /// Returns whether the plan changed since the version last opened or signed.
        let work state = state.Work


        /// Returns whether the plan is opening the orders carried over from another tab.
        let carrying state = state.Carrying


        /// Sets the contexts of the version last opened or signed.
        /// Only the tests call it: the state record is private, so the tests cannot set the field themselves.
        let withOpened opened (state: OrderPlanState) = { state with Opened = opened }


        /// Returns the work after a patient data update: Changed when orders differ from the version last
        /// opened or signed, else AsSigned, for example after a weight is corrected back.
        let workAfterUpdate opened tp =
            if PlanDifferencePolicy.differences opened tp |> Array.isEmpty then
                PlanWork.AsSigned
            else
                PlanWork.Changed


        /// Returns the patient data of the plan after a response. A patient data update gives the updated data,
        /// an opened version gives its signed patient data, and other commands keep the current data.
        let landedOn sent pat =
            match sent with
            | OrderPlanCommand.UpdatePatientData(updated, _)
            | OrderPlanCommand.Open(updated, _, _) -> updated
            | _ -> pat


        /// Returns the current patient data when an opened version was signed with other patient data, so the
        /// plan must be updated to it; None otherwise.
        let toFollow sent current =
            match sent with
            | OrderPlanCommand.Open(signedOn, _, _) when not (PatientData.sameValues signedOn current) -> Some current
            | _ -> None


        /// Returns the order contexts of the plan that are new, changed or removed since the version last
        /// opened or signed, as the sign dialog lists them.
        let differences plan state = PlanDifferencePolicy.differences state.Opened plan


        /// Returns the plan when there is patient data; the empty plan while a version opens.
        let plan state =
            match state.Cart with
            | OrderPlanCart.NoPatientData _ -> None
            | OrderPlanCart.Opened(_, tp) -> Some tp


        /// Returns the patient data of the plan, if any.
        let patient state =
            match state.Cart with
            | OrderPlanCart.NoPatientData _ -> None
            | OrderPlanCart.Opened(pat, _) -> Some pat


        /// Returns the dialog selection when its context is in the plan, else None.
        let selectionIn (tp: OrderPlan) selected =
            selected
            |> Option.filter (fun id -> tp.OrderContexts |> Array.exists (fun c -> c.Id = id))


        /// Returns the plan to show while a change is in progress. For a patient data update, a row filter or
        /// new norms, this is the sent plan with the change applied, so the change shows at once; otherwise
        /// the current plan.
        let meanwhile tp sent =
            match sent with
            | OrderPlanCommand.UpdatePatientData(pat, sent) -> { sent with PatientData = pat }
            | OrderPlanCommand.FilterRows(ids, sent) -> { sent with Filtered = ids }
            | OrderPlanCommand.SetNorms(norms, sent) -> { sent with Norms = norms }
            | _ -> tp


        /// Returns the view the pages read.
        let view state =
            match state.Cart, state.InFlight with
            | OrderPlanCart.NoPatientData _, _ -> OrderPlanView.NoPatientData
            // Carried orders were calculated on the patient data of another tab, so the plan as it opened shows
            // until they are calculated again.
            | OrderPlanCart.Opened(_, tp), Some _ when state.Carrying -> OrderPlanView.Changing(tp, state.Selected)
            | OrderPlanCart.Opened(_, tp), Some(sent, _) -> OrderPlanView.Changing(meanwhile tp sent, state.Selected)
            | OrderPlanCart.Opened(_, tp), None -> OrderPlanView.Settled(tp, state.Selected)


        /// Returns the context ids of the add in progress: the slot id for a nutrition slot, the empty id for the
        /// workbench or for a context from a list. Empty when no add is in progress.
        let adding state =
            match state.InFlight with
            | Some(OrderPlanCommand.AddOrderContext(_, ctx, _), _) -> [ ctx.Id ]
            | Some(OrderPlanCommand.AddOrderContexts(_, contexts), _) ->
                contexts |> Array.toList |> List.map (fst >> _.Id)
            | _ -> []


        /// Returns the request id in progress; None when no request runs.
        let inFlightRequest state = state.InFlight |> Option.map snd


        /// Whether the recalculation list is open, which means a state to restore is stored.
        let isRecalculating state = state.BeforeRecalculation.IsSome


        /// Whether the request with this id is in progress. Right after a change, this tells whether the
        /// change was sent. A request dropped by clearing the patient or by a restore is not awaited, and its
        /// response is ignored.
        let awaits request state =
            match state.InFlight with
            | Some(_, underWay) -> underWay = request
            | None -> false


        /// The distinct names of the medications in the plan.
        let medicationNames tp =
            Informedica.GenPRES.Shared.Models.OrderPlan.orders tp
            |> Array.map _.Name
            |> Array.distinct
            |> Array.toList


        /// Returns the interaction check for the medications in the plan. It is always sent, so a plan with a
        /// single medication clears the old warnings.
        let interactions tp = medicationNames tp |> OrderPlanEffect.CheckInteractions


        /// Returns the next state and effects for a message.
        ///
        /// While a request is in progress, only a response, a selection, a restore, a signature, a hand-over
        /// and clearing the patient change the state. Any other message then changes nothing; the pages that send
        /// it are disabled.
        ///
        /// The dialog closes on a patient data update, an opened version and a row filter. After a response,
        /// the dialog keeps its selection only when the selected context is in the plan.
        ///
        /// A recalculation stores the state before it, and a restore brings that state back. Most other
        /// messages close the recalculation list. The stored state has no request, so after a restore the
        /// response to the recalculation is ignored.
        let transition msg state =
            // Sends a request; the only place a request is sent.
            let send cmd request state =
                { state with InFlight = Some(cmd, request) }, [ OrderPlanEffect.CallPlan(cmd, request) ]

            // The state to restore when the list of a recalculation from the order dialog closes without a
            // selection; None for any other change, which closes the recalculation list.
            let beforeRecalculation change =
                match change with
                | OrderPlanChange.OrderDialogCommand(_, cmd) when IntentPolicy.isReCalc cmd ->
                    Some { state with BeforeRecalculation = None }
                | _ -> None

            // Sends a change from a page and updates the work for the command; the only place that does so.
            // Does nothing when the command cannot be built, for example for a removed context.
            let change change tp request beforeRecalculation state =
                match OrderPlanChange.command tp change with
                | Some cmd ->
                    let selected =
                        match change with
                        | OrderPlanChange.FilterRows _ -> None
                        | _ -> state.Selected

                    send
                        cmd
                        request
                        { state with
                            Work = state.Work |> PlanWork.afterCommand cmd
                            Selected = selected
                            BeforeRecalculation = beforeRecalculation
                        }
                | None -> { state with BeforeRecalculation = None }, []

            // Opens the version with its signed patient data, so it stays the base of the differences.
            // Meanwhile the empty plan for the current patient is shown. Closes the dialog and the
            // recalculation list.
            let opening pat signedOn contexts norms request state =
                send
                    (OrderPlanCommand.Open(signedOn, contexts, norms))
                    request
                    { state with
                        Cart = OrderPlanCart.Opened(pat, OrderPlan.create pat [||])
                        Selected = None
                        BeforeRecalculation = None
                    }

            match msg, state.Cart, state.InFlight with
            // Only the response to the request in progress is used. A successful open sets the opened version;
            // a failed change leaves the plan unchanged.
            | OrderPlanMsg.Answered(request, result), OrderPlanCart.Opened(pat, before), Some(sent, underWay) when
                underWay = request
                ->
                let following = state.Following
                let carrying = state.Carrying

                let state =
                    { state with
                        InFlight = None
                        Following = false
                        Carrying = false
                    }

                let patientUpdate =
                    match sent with
                    | OrderPlanCommand.UpdatePatientData _ -> true
                    | _ -> false

                match result with
                | Ok tp ->
                    let opened =
                        match sent with
                        | OrderPlanCommand.Open _ -> tp.OrderContexts
                        | _ -> state.Opened

                    let landed = landedOn sent pat

                    // Carried orders were calculated on the patient data of the other tab, so every order is
                    // calculated again on the current patient data before the carried orders count as opened.
                    let carriedOpen =
                        match sent with
                        | OrderPlanCommand.Open _ -> carrying
                        | _ -> false

                    let follow = if carriedOpen then Some pat else toFollow sent pat

                    let work =
                        if patientUpdate then
                            workAfterUpdate opened tp
                        else
                            state.Work

                    let sameMedications = Set.ofList (medicationNames before) = Set.ofList (medicationNames tp)

                    let effects =
                        [
                            // A patient data update can add an order from a restarted nutrition context. With the
                            // same medications no check is sent, so its alert does not replace the summary.
                            // Carried orders are checked only once they are calculated again and shown.
                            if not carriedOpen && (not patientUpdate || not sameMedications) then
                                interactions tp
                            OrderPlanEffect.TellAnswered
                            match sent with
                            // The workbench context has the empty id; a nutrition slot context has its slot id.
                            | OrderPlanCommand.AddOrderContext(_, ctx, _) ->
                                OrderPlanEffect.OrderAdded(if ctx.Id = "" then None else Some ctx.Id)
                            // Each slot of a prescribe of the completed orders is emptied. A
                            // context from a list has no slot, and an empty id would empty the workbench.
                            | OrderPlanCommand.AddOrderContexts(_, contexts) ->
                                for ctx, _ in contexts do
                                    if ctx.Id <> "" then
                                        OrderPlanEffect.OrderAdded(Some ctx.Id)
                            | _ -> ()
                            if carrying && not carriedOpen then
                                OrderPlanEffect.CarriedOpened
                            yield!
                                PatientDataSummaryPolicy.summaryOf sent tp
                                |> Option.filter (fun _ -> not following)
                                |> Option.map OrderPlanEffect.TellPatientDataChanged
                                |> Option.toList
                        ]

                    // The plan keeps showing until the carried orders are calculated again, so a failure of that
                    // calculation leaves the plan as it opened.
                    let state =
                        if carriedOpen then
                            state
                        else
                            { state with
                                Cart = OrderPlanCart.Opened(landed, tp)
                                Selected = selectionIn tp state.Selected
                                Opened = opened
                                Work = work
                            }

                    match follow with
                    | Some current ->
                        // Reuses the request id of the open, whose response is done; this state does not
                        // create ids.
                        let state, call = state |> send (OrderPlanCommand.UpdatePatientData(current, tp)) request

                        { state with
                            Following = true
                            Carrying = carrying
                        },
                        effects @ call
                    | None -> state, effects
                | Error failure ->
                    // Carried orders that could not be opened leave the plan as it opened.
                    let state =
                        if carrying then
                            { state with Work = PlanWork.AsSigned }
                        else
                            state

                    state,
                    [
                        match failure, sent with
                        | OrderPlanFailure.Refused refusal, OrderPlanCommand.EvaluateContext(_, _, _, ctx) ->
                            OrderPlanEffect.TellRefused(refusal, OrderContextRefusalPolicy.picks ctx.Filter)
                        | OrderPlanFailure.Refused refusal, _ -> OrderPlanEffect.TellRefused(refusal, "")
                        | OrderPlanFailure.Failed errs, _ -> OrderPlanEffect.TellError errs
                        // The update failed, so the same data can be sent again.
                        if patientUpdate then
                            OrderPlanEffect.PatientDataNotFollowed
                        if carrying then
                            OrderPlanEffect.CarriedNotOpened
                    ]
            | OrderPlanMsg.Answered _, _, _ -> state, []

            // A selection sends no request and closes the recalculation list. Nothing can be selected until
            // the plan is open.
            | OrderPlanMsg.SelectContext _, OrderPlanCart.Opened _, Some(OrderPlanCommand.Open _, _)
            | OrderPlanMsg.SelectContext _, OrderPlanCart.NoPatientData _, _ ->
                { state with BeforeRecalculation = None }, []
            | OrderPlanMsg.SelectContext id, OrderPlanCart.Opened _, _ ->
                { state with
                    Selected = id
                    BeforeRecalculation = None
                },
                []
            | OrderPlanMsg.RestoreField, _, _ ->
                match state.BeforeRecalculation with
                | Some before -> before, []
                | None -> state, []

            // Clearing the patient works in every state and drops the request in progress. Without patient
            // data nothing is unsigned.
            | OrderPlanMsg.PatientDataChanged(None, _), _, _ ->
                noPatientData,
                [
                    if state.Carrying then
                        OrderPlanEffect.CarriedDropped
                ]
            // The first patient data opens the stored version, or an empty plan.
            | OrderPlanMsg.PatientDataChanged(Some pat, request), OrderPlanCart.NoPatientData signedVersion, None ->
                let signedOn, contexts, norms = signedVersion |> Option.defaultValue (pat, [||], [||])
                opening pat signedOn contexts norms request state
            // The same data again changes nothing.
            | OrderPlanMsg.PatientDataChanged(Some pat, _), OrderPlanCart.Opened(before, _), None when before = pat ->
                state, []
            // Recalculates the plan for the updated patient data. The plan keeps the earlier patient data
            // until the response, so the same data given again after a failure is sent again.
            | OrderPlanMsg.PatientDataChanged(Some pat, request), OrderPlanCart.Opened(_, tp), None ->
                send
                    (OrderPlanCommand.UpdatePatientData(pat, tp))
                    request
                    { state with
                        Selected = None
                        BeforeRecalculation = None
                    }

            // The signed version replaces the plan, which then has nothing unsigned. The version waits for the
            // next patient data, so only one request runs at a time and it opens with the current data.
            | OrderPlanMsg.OpenSignedPlan(head, _), _, None ->
                { state with
                    Cart = OrderPlanCart.NoPatientData(Some(head.PatientData, head.OrderContexts, head.Norms))
                    Work = PlanWork.AsSigned
                    Opened = [||]
                    Selected = None
                    BeforeRecalculation = None
                },
                []

            // A change from a page; a recalculation from the order dialog stores the state before it.
            | OrderPlanMsg.Change(c, request), OrderPlanCart.Opened(_, tp), None ->
                change c tp request (beforeRecalculation c) state

            // The plan equals the signed version.
            | OrderPlanMsg.Signed, cart, _ ->
                let opened =
                    match cart with
                    | OrderPlanCart.Opened(_, tp) -> tp.OrderContexts
                    | OrderPlanCart.NoPatientData _ -> state.Opened

                { state with
                    Work = PlanWork.AsSigned
                    Opened = opened
                    BeforeRecalculation = None
                },
                []

            // The carried orders open on the current patient data and are unsigned. The plan keeps showing
            // until the response.
            | OrderPlanMsg.OpenCarried(contexts, norms, request), OrderPlanCart.Opened(pat, _), None when
                state.Work = PlanWork.AsSigned
                ->
                send
                    (OrderPlanCommand.Open(pat, contexts, norms))
                    request
                    { state with
                        Work = PlanWork.Changed
                        Carrying = true
                        Selected = None
                        BeforeRecalculation = None
                    }
            // The plan is not as it opened or has a request out, so the carried orders do not open.
            | OrderPlanMsg.OpenCarried _, _, _ -> state, [ OrderPlanEffect.CarriedNotOpened ]

            | OrderPlanMsg.HandedOver, OrderPlanCart.Opened(pat, _), _ ->
                { state with
                    Cart = OrderPlanCart.Opened(pat, OrderPlan.create pat [||])
                    InFlight = None
                    Following = false
                    Carrying = false
                    Work = PlanWork.AsSigned
                    Opened = [||]
                    Selected = None
                    BeforeRecalculation = None
                },
                []

            // Any other message changes nothing: the pages that send it are disabled during a request, and
            // without patient data there is nothing to change.
            | _ -> state, []
