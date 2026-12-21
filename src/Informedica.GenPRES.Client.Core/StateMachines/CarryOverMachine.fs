namespace Informedica.GenPRES.Client.Core.StateMachines

/// Hands the unsigned orders of the order plan of a tab over to a new tab of the same browser, for the same user and
/// the same patient. The tabs talk over a channel within the browser; nothing is stored and nothing goes through the
/// server. A new tab asks when its Session opens, an old tab with unsigned orders for the same user and patient
/// answers with the number of orders, and the new tab offers them to the user. Only on accept do the orders cross,
/// once; the old tab clears its order plan when the new tab tells that the orders opened.
module CarryOverMachine =

    open Informedica.GenPRES.Shared.Types


    /// The user and the patient of the Session a tab opened.
    type TabOwner =
        {
            /// The id of the user.
            UserId: string
            /// The id of the patient.
            PatientId: string
        }


    /// A message between tabs of the same browser on the hand-over channel. Each tab ignores a message that names
    /// another tab, and an asker ignores an answer for another user or patient than its own.
    [<RequireQualifiedAccess>]
    type TabMessage =
        /// A new tab asks whether a tab holds an order plan with unsigned changes for the user and the patient.
        | Asking of asker: string * owner: TabOwner
        /// A tab tells the asker that its order plan with unsigned changes for the user and the patient has this
        /// number of orders; the orders themselves stay.
        | Holding of holder: string * asker: string * owner: TabOwner * count: int
        /// The asker asks the holder for its orders, after the user accepted the offer.
        | Requesting of asker: string * holder: string
        /// The holder gives the asker its orders for the user and the patient, and the norms of the totals.
        | Handover of asker: string * owner: TabOwner * contexts: OrderContext[] * norms: TotalNorm[]
        /// The holder tells the asker that it cannot give its orders now: a request of its order plan is out, or it
        /// gave them to another tab. The asker stops waiting and asks again.
        | Declined of asker: string * holder: string
        /// The asker tells the holder that the carried orders opened, so the holder can clear its order plan.
        | Opened of asker: string * holder: string
        /// The tab closes or reloads. A holder that gave its orders to this tab keeps them, and can give them to
        /// another tab.
        | Closed of tab: string


    /// What the machine needs to know of the order plan of its own tab.
    type PlanHolding =
        {
            /// Whether the order plan is as it opened: empty or the signed version, with no request out.
            Unchanged: bool
            /// The orders and the norms of the totals when the order plan has orders and unsigned changes; None
            /// otherwise.
            Unsigned: (OrderContext[] * TotalNorm[]) option
            /// Whether a request of the order plan is out. The order plan it shows is then not yet the order plan
            /// the request changes it to, so its orders are not handed over.
            RequestOut: bool
        }


    /// The hand-over state of a tab. It is private; the views read the offer.
    type CarryOverState =
        private
            {
                /// The id of this tab; None until the tab started the machine.
                TabId: string option
                /// The user and the patient of the last Session this tab opened. Kept when another tab takes the
                /// Session over, so that the inactive tab can still answer; forgotten when the Session ends otherwise.
                Owner: TabOwner option
                /// The askers this tab told that it holds orders; only these get the orders.
                Answered: string list
                /// The holder and its number of orders that this tab offers to the user.
                Offer: (string * int) option
                /// The holder this tab asked for its orders after the user accepted, until the carried orders
                /// opened or failed to open.
                Requested: string option
                /// The asker this tab gave its orders to, until the asker tells that the orders opened.
                GivenTo: string option
            }


    /// A message to the hand-over machine.
    [<RequireQualifiedAccess>]
    type CarryOverMsg =
        /// The tab started with this id.
        | Started of tabId: string
        /// A Session opened for this user and patient.
        | OwnerOpened of TabOwner
        /// The Session of this tab ended, other than by another tab taking it over.
        | OwnerClosed
        /// A message from another tab arrived.
        | Received of TabMessage
        /// The user accepted the offer.
        | Accept
        /// The user dismissed the offer.
        | Dismiss
        /// The carried orders opened in the order plan of this tab.
        | CarriedOpened
        /// The carried orders could not be opened in the order plan of this tab.
        | CarriedNotOpened
        /// The order plan of this tab was emptied while it opened the carried orders.
        | CarriedDropped


    /// What the App and the other machines carry out for the hand-over machine.
    [<RequireQualifiedAccess>]
    type CarryOverEffect =
        /// Send the message to the other tabs.
        | Post of TabMessage
        /// Open the carried orders in the order plan of this tab.
        | OpenCarried of OrderContext[] * TotalNorm[]
        /// Clear the order plan of this tab: its orders opened in another tab.
        | ClearPlan
        /// Check with the server whether this tab still has the Session: another tab of this browser opened for
        /// the same user and patient.
        | CheckSession


    /// Holds the constructor, the readers and the transition of the hand-over machine.
    [<RequireQualifiedAccess>]
    module CarryOverState =

        /// A tab that has not started: it neither asks nor answers.
        let initial =
            {
                TabId = None
                Owner = None
                Answered = []
                Offer = None
                Requested = None
                GivenTo = None
            }


        /// Returns the message that tells the other tabs that this tab closes, or None for a tab that has not
        /// started.
        let closedMessage state = state.TabId |> Option.map TabMessage.Closed


        /// Returns the number of orders another tab holds for this tab, if any, whether or not the offer shows.
        let offer state = state.Offer |> Option.map snd


        /// Returns the number of orders the tab offers to the user: the offer shows only while the order plan of
        /// this tab is unchanged.
        let offerShown (plan: PlanHolding) state = if plan.Unchanged then offer state else None


        /// Returns the next state and effects for a message, with what the machine needs to know of the order
        /// plan of this tab.
        let transition (plan: PlanHolding) msg state =
            let isMe id = state.TabId = Some id
            let isOwner owner = state.Owner = Some owner

            let askAgain tabId state =
                match state.Requested, state.Owner with
                | Some _, Some owner ->
                    { state with Requested = None }, [ CarryOverEffect.Post(TabMessage.Asking(tabId, owner)) ]
                | _ -> { state with Requested = None }, []

            match msg, state.TabId with
            | CarryOverMsg.Started id, None -> { state with TabId = Some id }, []
            | CarryOverMsg.Started _, Some _ -> state, []

            // A tab that has not started neither asks nor answers.
            | _, None -> state, []

            // A new user or patient asks once; a renewed Session of the same owner asks nothing.
            | CarryOverMsg.OwnerOpened owner, _ when isOwner owner -> state, []
            | CarryOverMsg.OwnerOpened owner, Some tabId ->
                { state with
                    Owner = Some owner
                    Answered = []
                    Offer = None
                    Requested = None
                    GivenTo = None
                },
                [ CarryOverEffect.Post(TabMessage.Asking(tabId, owner)) ]

            // The tab forgets the user, the patient and any offer, so an offer cannot reach the next patient.
            | CarryOverMsg.OwnerClosed, _ ->
                { state with
                    Owner = None
                    Answered = []
                    Offer = None
                    Requested = None
                    GivenTo = None
                },
                []

            // An old tab answers only for its own user and patient, and only with orders to hand over. A new tab for
            // its own user and patient has taken the Session over, so the old tab checks that with the server.
            | CarryOverMsg.Received(TabMessage.Asking(asker, owner)), Some tabId when asker <> tabId && isOwner owner ->
                // A tab that asks again did not open the orders it was given, so another tab can have them.
                let state = { state with GivenTo = state.GivenTo |> Option.filter ((<>) asker) }

                match plan.Unsigned with
                | Some(contexts, _) ->
                    { state with Answered = asker :: state.Answered },
                    [
                        CarryOverEffect.Post(TabMessage.Holding(tabId, asker, owner, contexts.Length))
                        CarryOverEffect.CheckSession
                    ]
                | None -> state, [ CarryOverEffect.CheckSession ]

            // The first holder that answers for the user and the patient of this tab is kept. The answer can come
            // before the order plan of this tab has opened, so the offer is kept whatever the order plan, and shows
            // only while the order plan is unchanged.
            | CarryOverMsg.Received(TabMessage.Holding(holder, asker, owner, count)), _ when
                isMe asker && isOwner owner && state.Offer.IsNone && state.Requested.IsNone
                ->
                { state with Offer = Some(holder, count) }, []

            | CarryOverMsg.Accept, Some tabId ->
                match state.Offer with
                | Some(holder, _) when plan.Unchanged ->
                    { state with
                        Offer = None
                        Requested = Some holder
                    },
                    [ CarryOverEffect.Post(TabMessage.Requesting(tabId, holder)) ]
                // The order plan changed since the offer: the offer no longer applies.
                | _ -> { state with Offer = None }, []

            | CarryOverMsg.Dismiss, _ -> { state with Offer = None }, []

            // The holder gives its orders to an asker it answered, and keeps them until the asker tells that they
            // opened. While a request of its order plan is out, or after it gave them to another tab, it declines.
            | CarryOverMsg.Received(TabMessage.Requesting(asker, holder)), Some tabId when
                holder = tabId && state.Answered |> List.contains asker
                ->
                let answered = state.Answered |> List.filter ((<>) asker)

                match plan.Unsigned, state.Owner with
                | Some(contexts, norms), Some owner when not plan.RequestOut && state.GivenTo.IsNone ->
                    { state with
                        Answered = answered
                        GivenTo = Some asker
                    },
                    [ CarryOverEffect.Post(TabMessage.Handover(asker, owner, contexts, norms)) ]
                | _ -> { state with Answered = answered }, [ CarryOverEffect.Post(TabMessage.Declined(asker, tabId)) ]

            | CarryOverMsg.Received(TabMessage.Handover(asker, owner, contexts, norms)), _ when
                isMe asker && isOwner owner && state.Requested.IsSome
                ->
                state, [ CarryOverEffect.OpenCarried(contexts, norms) ]

            // The carried orders opened: the holder can clear its order plan.
            | CarryOverMsg.CarriedOpened, Some tabId ->
                match state.Requested with
                | Some holder ->
                    { state with Requested = None }, [ CarryOverEffect.Post(TabMessage.Opened(tabId, holder)) ]
                | None -> state, []

            // The carried orders did not open, or the holder declined; the holder still has them, so this tab asks
            // again.
            | CarryOverMsg.CarriedNotOpened, Some tabId -> askAgain tabId state
            | CarryOverMsg.Received(TabMessage.Declined(asker, holder)), Some tabId when
                asker = tabId && state.Requested = Some holder
                ->
                askAgain tabId state

            // The order plan was emptied during the open; the holder still has the orders. The tab forgets its
            // owner, so that a Session for the same user and patient asks again.
            | CarryOverMsg.CarriedDropped, _ when state.Requested.IsSome ->
                { state with
                    Requested = None
                    Owner = None
                },
                []
            | CarryOverMsg.CarriedDropped, _ -> state, []

            | CarryOverMsg.Received(TabMessage.Opened(asker, holder)), Some tabId when
                holder = tabId && state.GivenTo = Some asker
                ->
                { state with GivenTo = None }, [ CarryOverEffect.ClearPlan ]

            // A tab closed. A holder whose orders went to that tab before they opened keeps them for the next tab. A
            // new tab drops the offer of that tab, and asks again when it waited for the orders of that tab.
            | CarryOverMsg.Received(TabMessage.Closed tab), Some tabId ->
                let state =
                    { state with
                        GivenTo = state.GivenTo |> Option.filter ((<>) tab)
                        Offer = state.Offer |> Option.filter (fst >> (<>) tab)
                    }

                if state.Requested = Some tab then
                    askAgain tabId state
                else
                    state, []

            | CarryOverMsg.Received _, _ -> state, []
