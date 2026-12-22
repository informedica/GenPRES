namespace Informedica.GenPRES.Client.Core

/// Connects the state machines of the patient, the order contexts of the prescribing workbench and the nutrition page,
/// the order plan, the session, the signing and the pharmacy dialog. A message runs the state machine it is for, and an
/// effect meant for another state machine becomes a message for that state machine in the same transition, not in a
/// later update. Every effect is also returned, so that the App can carry out the part that leaves the client.
module Lanes =

    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Client.Core.MachinePolicies
    open Informedica.GenPRES.Shared.Types
    open PatientMachine
    open SessionMachine
    open SigningMachine
    open OrderPlanMachine
    open OrderContextMachine
    open CarryOverMachine
    open PharmacyMachine

    module SharedOrderContext = Informedica.GenPRES.Shared.Models.OrderContext
    module OrderDisplay = Informedica.GenPRES.Client.Core.Models.OrderDisplay


    /// The states of all state machines of the client.
    type LanesState =
        {
            /// The state of the patient machine: the patient data draft and the pending patient request.
            Patient: PatientState
            /// The order context state of the prescribing workbench.
            OrderContext: OrderContextState
            /// The order context state of each nutrition slot, by slot id, in the order the slots were started.
            Slots: (string * OrderContextState) list
            /// The state of the order plan machine.
            OrderPlan: OrderPlanState
            /// The session state; a patient from a url runs in the Anonymous state.
            Session: SessionState
            /// The signing phase of the open Session; Idle whenever no Session is open.
            Signing: SigningState
            /// The hand-over of unsigned orders between the tabs of one browser profile.
            CarryOver: CarryOverState
            /// The pharmacy dialog. Without an open Session it is Closed, or waits for the outcome of a send.
            Pharmacy: PharmacyState
        }


    /// A message for one of the state machines.
    [<RequireQualifiedAccess>]
    type LanesMsg =
        | Signing of SigningMsg
        | Session of SessionMsg
        | Patient of PatientMsg
        | Workbench of OrderContextMsg
        /// A message for the nutrition slot with the id; a message for a removed slot is dropped. A
        /// PatientDataChanged message without patient data removes the slot, because another patient
        /// removes the slots.
        | Slot of slotId: string * OrderContextMsg
        /// Starts a nutrition slot of the category under a slot id made by the client, for the patient data
        /// of the workbench. No slot starts when the workbench has no patient data.
        | StartSlot of slotId: string * NutritionCategory * request: string
        /// Removes the nutrition slot with the id; a later answer for the slot finds no slot and is dropped.
        | RemoveSlot of slotId: string
        | Plan of OrderPlanMsg
        /// A server answer with an optional record notice. The answer goes to its machine and the notice
        /// goes to the session.
        | Answer of LanesMsg * from: OpenedToken option * RecordNotice option
        /// Adds the order with the order id from the workbench to the plan, with the linked orders that are turned
        /// on. The workbench is emptied when the plan has added the orders.
        | Prescribe of orderId: string * request: string
        /// Adds the order contexts from a list to the plan, each without linked orders.
        | PrescribeContexts of OrderContext[] * request: string
        /// Adds the order of every completed nutrition slot to the plan in one request, each with its linked
        /// orders turned on. Each slot is emptied when the plan has added the orders.
        | PrescribeCompleted of request: string
        /// A url brought a patient, a medication or a launch. Sets the patient, the workbench, the slots, the
        /// plan and the signing back to their state at page load with this patient data, and closes the
        /// session. A launch is not part of this message: the App passes it to the session after the browser
        /// key is made, and the session opens it after the close is answered.
        | StartOver of draft: PatientData option
        /// A message of the hand-over of unsigned orders between the tabs.
        | CarryOver of CarryOverMsg
        /// A message of the pharmacy dialog.
        | Pharmacy of PharmacyMsg


    /// An effect of one of the state machines, or of the lanes.
    [<RequireQualifiedAccess>]
    type LanesEffect =
        | Signing of SigningEffect
        | Patient of PatientEffect
        | Workbench of OrderContextEffect
        /// An effect of the nutrition slot with the id.
        | Slot of slotId: string * OrderContextEffect
        | Plan of OrderPlanEffect
        | Session of SessionEffect
        /// Open the plan page: an order was prescribed.
        | GoToPlanPage
        /// The patient data is cleared and new patient data follows, so the pages send no requests for
        /// the cleared state.
        | PatientExpected
        /// An effect of the hand-over of unsigned orders between the tabs.
        | CarryOver of CarryOverEffect
        /// An effect of the pharmacy dialog.
        | Pharmacy of PharmacyEffect


    /// A step of a transition, for the trail: a message of a machine with its new state and effects, a
    /// removed slot, or a start-over.
    [<RequireQualifiedAccess>]
    type LanesStep =
        | Signing of SigningMsg * SigningState * SigningEffect list
        | Patient of PatientMsg * PatientState * PatientEffect list
        | Workbench of OrderContextMsg * OrderContextState * OrderContextEffect list
        | Slot of slotId: string * OrderContextMsg * OrderContextState * OrderContextEffect list
        /// The nutrition slot with the id taken out.
        | SlotRemoved of slotId: string
        | Plan of OrderPlanMsg * OrderPlanState * OrderPlanEffect list
        | Session of SessionMsg * SessionState * SessionEffect list
        /// A step of the hand-over of unsigned orders between the tabs.
        | CarryOver of CarryOverMsg * CarryOverState * CarryOverEffect list
        /// A step of the pharmacy dialog.
        | Pharmacy of PharmacyMsg * PharmacyState * PharmacyEffect list
        /// The patient, the workbench, the slots, the plan and the signing set back to their initial state
        /// by a start-over, not by a message of their own machine.
        | StartedOver of LanesState


    /// Returns the nutrition slot with the id, or None for a removed slot.
    let slotOf id (lanes: LanesState) = lanes.Slots |> List.tryFind (fst >> (=) id) |> Option.map snd


    /// Replaces the nutrition slot with the id, keeping its position.
    let withSlot id next (lanes: LanesState) =
        { lanes with Slots = lanes.Slots |> List.map (fun (i, s) -> i, (if i = id then next else s)) }


    /// Whether the order context holds a single scenario whose order has a solved preparation.
    let preparationSolved (ctx: OrderContext) =
        ctx
        |> SharedOrderContext.contribution
        |> Option.exists (_.Order >> OrderDisplay.isPreparationSolved)


    /// Returns the workbench order context narrowed to the order with the id, and the linked orders turned on, when
    /// they can be prescribed: every linked order turned on is narrowed to one scenario, and every one of the orders
    /// has a solved preparation, because the order plan cannot change the preparation. None otherwise.
    let workbenchToPrescribe orderId (lanes: LanesState) =
        match
            lanes.OrderContext |> OrderContextState.narrowedTo orderId,
            lanes.OrderContext |> OrderContextState.linkedToPrescribe
        with
        | Some ctx, Some linked when Array.append [| ctx |] linked |> Array.forall preparationSolved ->
            Some(ctx, linked)
        | _ -> None


    /// Returns each completed nutrition slot as its order context, narrowed to the single scenario and carrying the
    /// slot id as its id, with its linked orders turned on. A slot is completed when it is settled on a single
    /// scenario, every linked order turned on has a single scenario, and every one of those orders is solved.
    let completedSlots (lanes: LanesState) =
        lanes.Slots
        |> List.choose (fun (id, slot) ->
            match slot |> OrderContextState.view, slot |> OrderContextState.linkedToPrescribe with
            | OrderContextView.Settled ctx, Some linked ->
                ctx
                |> SharedOrderContext.contribution
                |> Option.bind (fun sc -> slot |> OrderContextState.narrowedTo sc.Order.Id)
                |> Option.filter (fun main -> CompletedOrderPolicy.isCompleted main linked)
                |> Option.map (fun main -> { main with Id = id }, linked)
            | _ -> None
        )


    /// The lanes without the nutrition slot with the id.
    let withoutSlot id (lanes: LanesState) =
        { lanes with Slots = lanes.Slots |> List.filter (fst >> (<>) id) }


    /// The lanes at the page load: the patient from the url, if any, every other lane empty and no slots.
    let initial draft =
        {
            Patient = PatientState.init draft
            OrderContext = OrderContextState.noPatientData
            Slots = []
            OrderPlan = OrderPlanState.noPatientData
            Session = SessionState.anonymous
            Signing = SigningState.idle
            CarryOver = CarryOverState.initial
            Pharmacy = PharmacyState.Closed
        }


    /// Returns the message for the answer to the pharmacy request with this id, sent with this session token. When
    /// another tab has the session, the message also carries the notice for the session.
    let pharmacyAnswer request from answer =
        LanesMsg.Answer(LanesMsg.Pharmacy(PharmacyMsg.Answered(request, answer)), from, answer |> PharmacyPolicy.notice)


    /// Runs one message on its machine and returns the new lanes, the effects and the steps. When a
    /// session message ends an open session, also tells the signing machine and the pharmacy machine that the
    /// session ended.
    let rec step msg (lanes: LanesState) =
        // Sends the change to the plan. Without a slot, the plan page opens when the plan request was sent.
        let addToPlan slotId change request lanes =
            let lanes, effects, taken = step (LanesMsg.Plan(OrderPlanMsg.Change(change, request))) lanes

            if slotId |> Option.isNone && lanes.OrderPlan |> OrderPlanState.awaits request then
                lanes, effects @ [ LanesEffect.GoToPlanPage ], taken
            else
                lanes, effects, taken

        match msg with
        | LanesMsg.Signing m ->
            let next, effects = SigningState.transition m lanes.Signing
            { lanes with Signing = next },
            effects |> List.map LanesEffect.Signing,
            [ LanesStep.Signing(m, next, effects) ]
        // While a signature is submitted, the signature makes a new token, so a reply to another request
        // can carry an inactive tab notice that is not true. The notice is ignored; the next request shows
        // whether the tab is inactive. Every notice passes here, also one from the medication names
        // request, which can run during a signature.
        | LanesMsg.Session(SessionMsg.NoticeReceived(_, RecordNotice.Ended SessionEnding.InactiveTab)) when
            (match lanes.Signing |> SigningState.view with
             | SigningView.Submitting _ -> true
             | _ -> false)
            ->
            lanes, [], []
        | LanesMsg.Session m ->
            let next, effects = SessionState.transition m lanes.Session
            let before = SessionState.view lanes.Session
            let nextView = SessionState.view next

            // A session that opens while the page has patient data clears that data first, so that no
            // version opens on the data of the previous patient.
            let opensOverPatient =
                match before, nextView with
                | SessionView.Open _, _ -> false
                | _, SessionView.Open _ -> (lanes.Patient |> PatientState.draft).IsSome
                | _ -> false

            let lanes, cleared, clearing =
                if opensOverPatient then
                    // The Session's patient data, or its absence, follows at once, so the clear sends nothing.
                    step (LanesMsg.Patient PatientMsg.Cleared) lanes
                else
                    lanes, [], []

            let lanes = { lanes with Session = next }
            let taken = clearing @ [ LanesStep.Session(m, next, effects) ]

            let expected =
                match nextView with
                | SessionView.Open opened when
                    opensOverPatient && (opened.PatientContext |> Option.bind _.PatientData).IsSome
                    ->
                    [ LanesEffect.PatientExpected ]
                | _ -> []

            let effects = expected @ cleared @ (effects |> List.map LanesEffect.Session)

            let andThen (lanes, effects, taken) msg =
                let lanes, told, toldTaken = step msg lanes
                lanes, effects @ told, taken @ toldTaken

            let sessionEnded = before.IsOpen && not nextView.IsOpen

            // A signature and the pharmacy dialog belong to an open session. The step that ends the open session
            // tells their machines once; a pending submission or send still reports its outcome. The orders in
            // the plan stay, unsigned.
            let lanes, effects, taken =
                [
                    if sessionEnded && not (SigningState.view lanes.Signing).IsIdle then
                        LanesMsg.Signing SigningMsg.SessionEnded
                    if sessionEnded && not lanes.Pharmacy.IsClosed then
                        LanesMsg.Pharmacy PharmacyMsg.SessionEnded
                ]
                |> List.fold andThen (lanes, effects, taken)

            // A Session that opens for another user or patient asks the other tabs for their unsigned orders. A
            // Session that ends makes the tab forget them, except when another tab took the Session over.
            let carryOver msg = LanesMsg.CarryOver msg |> andThen (lanes, effects, taken)

            match CarryOverPolicy.ownerOf before, CarryOverPolicy.ownerOf nextView, nextView with
            | earlier, Some owner, _ when earlier <> Some owner -> carryOver (CarryOverMsg.OwnerOpened owner)
            | Some _, None, SessionView.Ended SessionEnding.InactiveTab -> lanes, effects, taken
            | Some _, None, _ -> carryOver CarryOverMsg.OwnerClosed
            | _ -> lanes, effects, taken
        | LanesMsg.CarryOver m ->
            let next, effects =
                CarryOverState.transition (CarryOverPolicy.planHolding lanes.OrderPlan) m lanes.CarryOver

            { lanes with CarryOver = next },
            effects |> List.map LanesEffect.CarryOver,
            [ LanesStep.CarryOver(m, next, effects) ]
        | LanesMsg.Pharmacy m ->
            let next, effects = PharmacyState.transition m lanes.Pharmacy
            { lanes with Pharmacy = next },
            effects |> List.map LanesEffect.Pharmacy,
            [ LanesStep.Pharmacy(m, next, effects) ]
        | LanesMsg.Patient m ->
            let next, effects = PatientState.transition m lanes.Patient
            { lanes with Patient = next },
            effects |> List.map LanesEffect.Patient,
            [ LanesStep.Patient(m, next, effects) ]
        | LanesMsg.Plan m ->
            let next, effects = OrderPlanState.transition m lanes.OrderPlan
            { lanes with OrderPlan = next }, effects |> List.map LanesEffect.Plan, [ LanesStep.Plan(m, next, effects) ]
        | LanesMsg.Workbench m ->
            let next, effects = OrderContextState.transition m lanes.OrderContext

            { lanes with OrderContext = next },
            effects |> List.map LanesEffect.Workbench,
            [ LanesStep.Workbench(m, next, effects) ]
        // Another patient arrives as cleared patient data, which removes the slot.
        | LanesMsg.Slot(id, OrderContextMsg.PatientDataChanged(None, _)) -> lanes |> withoutSlot id, [], []
        // an answer to a slot that another patient or a start-over removed finds no slot and is dropped
        | LanesMsg.Slot(id, m) ->
            match lanes |> slotOf id with
            | Some slot ->
                let next, effects = OrderContextState.transition m slot

                lanes |> withSlot id next,
                effects |> List.map (fun e -> LanesEffect.Slot(id, e)),
                [ LanesStep.Slot(id, m, next, effects) ]
            | None -> lanes, [], []
        | LanesMsg.StartSlot(id, category, request) ->
            let pat = lanes.OrderContext |> OrderContextState.patient

            step
                (LanesMsg.Slot(id, OrderContextMsg.PatientDataChanged(pat, request)))
                { lanes with Slots = lanes.Slots @ [ (id, OrderContextState.slot category) ] }
        | LanesMsg.RemoveSlot id -> lanes |> withoutSlot id, [], [ LanesStep.SlotRemoved id ]
        // the answer first, then the notice: the Session decides whether the notice still counts
        | LanesMsg.Answer(answer, from, notice) ->
            let lanes, effects, taken = step answer lanes

            match notice with
            | Some notice ->
                let lanes, told, toldTaken = step (LanesMsg.Session(SessionMsg.NoticeReceived(from, notice))) lanes
                lanes, effects @ told, taken @ toldTaken
            | None -> lanes, effects, taken
        // Nothing is added when the workbench no longer shows the order. The plan page opens at once, but only
        // when the plan request was sent. The workbench is emptied when the answer arrives, so a failed add keeps
        // the order. Nothing changes the workbench meanwhile: a plan request disables every page except the
        // nutrition page and locks the menu.
        | LanesMsg.Prescribe(orderId, request) ->
            match lanes |> workbenchToPrescribe orderId with
            | Some(ctx, linked) -> lanes |> addToPlan None (OrderPlanChange.Add(ctx, linked)) request
            | None -> lanes, [], []
        // As for the workbench, the plan page opens at once, but only when the plan request was sent.
        // Only the orders with a solved preparation are prescribed, because the order plan cannot change the
        // preparation.
        | LanesMsg.PrescribeContexts(contexts, request) ->
            match contexts |> Array.filter preparationSolved with
            | [||] -> lanes, [], []
            | solved ->
                lanes
                |> addToPlan None (OrderPlanChange.AddMany(solved |> Array.map (fun ctx -> ctx, [||]))) request
        // The slots stay on the nutrition page, so that the next slot can be composed, and the plan page does not
        // open. Each prescribed slot waits for the answer, which empties the slot. The server links each linked
        // order to its main order.
        | LanesMsg.PrescribeCompleted request ->
            match lanes |> completedSlots with
            | [] -> lanes, [], []
            | (first, _) :: _ as completed ->
                // A slot id keeps the order plan page closed; which slot does not matter.
                lanes
                |> addToPlan (Some first.Id) (OrderPlanChange.AddMany(completed |> List.toArray)) request
        // an answer to a request of a lane set back finds no request and is dropped
        | LanesMsg.StartOver draft ->
            let carrying = OrderPlanState.carrying lanes.OrderPlan

            // The tab keeps its id and its part in a hand-over; only a reload starts them again. The end of the
            // session closes the pharmacy dialog, and a send under way still reports its outcome.
            let reset =
                { initial draft with
                    Session = lanes.Session
                    CarryOver = lanes.CarryOver
                    Pharmacy = lanes.Pharmacy
                }

            let lanes, effects, taken = step (LanesMsg.Session SessionMsg.UrlMovedOn) reset

            // A start-over while carried orders open empties the order plan, so the tab can get the offer again.
            let lanes, effects, taken =
                if carrying then
                    let lanes, dropped, droppedTaken = step (LanesMsg.CarryOver CarryOverMsg.CarriedDropped) lanes
                    lanes, effects @ dropped, taken @ droppedTaken
                else
                    lanes, effects, taken

            lanes, effects, LanesStep.StartedOver reset :: taken


    /// Returns the messages that an effect becomes for the other machines, including the slots, or an empty
    /// list for an effect that only leaves the client. Makes the request ids with newId.
    let route (newId: unit -> string) (lanes: LanesState) effect =
        match effect with
        // The renewed token with the signed patient data, the ended session and a refusal for a newer
        // version go to the session; a signed plan goes to the plan.
        | LanesEffect.Signing(SigningEffect.RenewSessionToken(token, patient, signed)) ->
            [ LanesMsg.Session(SessionMsg.SignatureRenewedToken(token, patient, signed)) ]
        | LanesEffect.Signing(SigningEffect.EndSession ending) ->
            [ LanesMsg.Session(SessionMsg.SignatureEndedSession ending) ]
        | LanesEffect.Signing(SigningEffect.TellSigned _) -> [ LanesMsg.Plan OrderPlanMsg.Signed ]
        | LanesEffect.Signing SigningEffect.ReadEhrAgain -> [ LanesMsg.Session SessionMsg.RefreshPatient ]
        | LanesEffect.Patient(PatientEffect.GivePlan pat) ->
            [ LanesMsg.Plan(OrderPlanMsg.PatientDataChanged(Some pat, newId ())) ]
        | LanesEffect.Plan OrderPlanEffect.PatientDataNotFollowed -> [ LanesMsg.Patient PatientMsg.PlanNotFollowed ]
        // An order added to the plan empties the context it came from: the workbench or its slot.
        | LanesEffect.Plan(OrderPlanEffect.OrderAdded None) -> [ LanesMsg.Workbench(OrderContextMsg.Reset(newId ())) ]
        // A flush slot is removed instead, because the Lines section starts a new slot for each flush. A reset
        // would also show the prescribed flush again when each pick list of the flush has a single option, which
        // comes back chosen.
        | LanesEffect.Plan(OrderPlanEffect.OrderAdded(Some slotId)) ->
            match lanes |> slotOf slotId |> Option.map OrderContextState.category with
            | Some(OrderCategory.Nutrition NutritionCategory.ContinuousFlush)
            | Some(OrderCategory.Nutrition NutritionCategory.DiscontinuousFlush) -> [ LanesMsg.RemoveSlot slotId ]
            | _ -> [ LanesMsg.Slot(slotId, OrderContextMsg.Reset(newId ())) ]
        | LanesEffect.Signing(SigningEffect.TellRefused(SigningRefusal.Blocked head)) ->
            [ LanesMsg.Session(SessionMsg.SignatureBlocked head) ]
        // The session patient data goes to the patient machine as whole patient data, as any patient data
        // from outside; the signed plan goes to the plan.
        | LanesEffect.Session(SessionEffect.SetPatientData pat) ->
            [ LanesMsg.Patient(PatientMsg.Changed(pat, newId ())) ]
        // The carried orders open in the order plan; an order plan that went to another tab is emptied.
        | LanesEffect.CarryOver(CarryOverEffect.OpenCarried(contexts, norms)) ->
            [ LanesMsg.Plan(OrderPlanMsg.OpenCarried(contexts, norms, newId ())) ]
        | LanesEffect.CarryOver CarryOverEffect.ClearPlan -> [ LanesMsg.Plan OrderPlanMsg.HandedOver ]
        | LanesEffect.Plan OrderPlanEffect.CarriedOpened -> [ LanesMsg.CarryOver CarryOverMsg.CarriedOpened ]
        | LanesEffect.Plan OrderPlanEffect.CarriedNotOpened -> [ LanesMsg.CarryOver CarryOverMsg.CarriedNotOpened ]
        | LanesEffect.Plan OrderPlanEffect.CarriedDropped -> [ LanesMsg.CarryOver CarryOverMsg.CarriedDropped ]
        | LanesEffect.CarryOver CarryOverEffect.CheckSession -> [ LanesMsg.Session SessionMsg.CheckToken ]
        // A tab that another tab took over stops waiting for the workbench and the slots; the plan stays.
        | LanesEffect.Session SessionEffect.DropRequests ->
            [
                LanesMsg.Workbench OrderContextMsg.RequestDropped
                for id, _ in lanes.Slots do
                    LanesMsg.Slot(id, OrderContextMsg.RequestDropped)
            ]
        | LanesEffect.Session(SessionEffect.SetPatientDataRead pat) ->
            [ LanesMsg.Patient(PatientMsg.Refreshed(pat, newId ())) ]
        | LanesEffect.Session(SessionEffect.TakeAge pat) -> [ LanesMsg.Patient(PatientMsg.AgeTaken(pat, newId ())) ]
        | LanesEffect.Session(SessionEffect.LoadSignedPlan head) ->
            [ LanesMsg.Plan(OrderPlanMsg.OpenSignedPlan(head, newId ())) ]
        // Patient data from the server goes to the workbench, to every slot and to the plan; a slot starts
        // again from its rule set.
        | LanesEffect.Patient(PatientEffect.SetPatientData pat) ->
            [
                LanesMsg.Workbench(OrderContextMsg.PatientDataChanged(pat, newId ()))
                for id, _ in lanes.Slots do
                    LanesMsg.Slot(id, OrderContextMsg.PatientDataChanged(pat, newId ()))
                LanesMsg.Plan(OrderPlanMsg.PatientDataChanged(pat, newId ()))
            ]
        | _ -> []


    /// Runs a message and every message its effects become, and returns the new lanes, all effects and all
    /// steps. The messages from an effect run before the waiting messages, so that what an effect causes
    /// comes before anything after it. The routes go one way: signing to the session and the plan, the
    /// session to the patient and the plan, the patient to the workbench, the slots and the plan, and the
    /// plan to the patient and the workbench. The plan sends the patient machine only that the plan did not
    /// follow the patient data, which sends nothing back, and the workbench and the slots send nothing on,
    /// so the queue always empties.
    let transition newId msg (lanes: LanesState) =
        let rec run queue (lanes, effects, steps) =
            match queue with
            | [] -> lanes, effects, steps
            | msg :: rest ->
                let lanes, emitted, taken = step msg lanes
                let follow = emitted |> List.collect (route newId lanes)
                run (follow @ rest) (lanes, effects @ emitted, steps @ taken)

        run [ msg ] (lanes, [], [])


    /// Returns the pending requests that make the pages busy: a field that counts step clicks, the requests
    /// of the machines and the nutrition slots, a plan calculated on older patient data, and the data loads.
    /// A plan on older patient data is not a request but counts as one.
    let out counting (lanes: LanesState) loads =
        [
            if counting then
                Loads.Request.Counting
            if PatientState.changing lanes.Patient then
                Loads.Request.Patient
            if (OrderContextState.inFlightRequest lanes.OrderContext).IsSome then
                Loads.Request.Workbench
            if
                lanes.Slots
                |> List.exists (fun (_, slot) -> (OrderContextState.inFlightRequest slot).IsSome)
            then
                Loads.Request.Slots
            if (OrderPlanState.inFlightRequest lanes.OrderPlan).IsSome then
                Loads.Request.Plan
            if OutPolicy.planBehind lanes.Patient lanes.OrderPlan then
                Loads.Request.PlanBehind
            if
                SessionState.changing lanes.Session
                || (SessionState.reopening lanes.Session).IsSome
            then
                Loads.Request.Session
            if lanes.Signing |> SigningState.view |> SigningPolicy.underWay then
                Loads.Request.Signature
            match lanes.Pharmacy with
            | PharmacyState.Open(_, phase) when phase |> PharmacyPolicy.isSending -> Loads.Request.PharmacySend
            | _ -> ()
            yield! loads |> List.map Loads.Request.Load
        ]
