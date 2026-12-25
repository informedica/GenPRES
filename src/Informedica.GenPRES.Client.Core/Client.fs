namespace Informedica.GenPRES.Client.Core

/// Combines four parts into one transition: the connected state machines of the patient, the order contexts, the order
/// plan, the session, the signing and the pharmacy dialog; the data loader; the admin login; and the state around the
/// pages. A message runs the part it is for, or becomes messages for the parts, using the current state. An effect of
/// one part that another part acts on becomes a message for that part in the same transition, in one direction only, so
/// a transition always ends. Every effect is also returned, in the order the parts emitted them, and the App carries
/// out the effects that leave the client.
module Client =

    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Client.Core.MachinePolicies
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api
    open Page
    open Loads
    open Lanes
    open PatientMachine
    open SessionMachine
    open SigningMachine
    open OrderPlanMachine
    open OrderContextMachine
    open LoaderMachine
    open AdminMachine
    open ShellMachine
    open CarryOverMachine
    open PharmacyMachine

    module Models = Informedica.GenPRES.Shared.Models


    /// The states of the four parts.
    type ClientState =
        {
            /// The patient, the workbench, the plan, the Session, the signing and the pharmacy dialog.
            Lanes: LanesState
            /// The start-up loads and the pages that follow the workbench filter.
            Loader: LoaderState
            /// The admin login and the admin loads.
            Admin: AdminState
            /// The url, the page, the language, the snackbar, the error banner and the other state around
            /// the pages.
            Shell: ShellState
        }


    /// A nutrition slot as the nutrition page shows it.
    type SlotView =
        {
            /// The slot id the client created when the slot started.
            Id: string
            /// The view of the slot context from the order context machine.
            Context: OrderContextView
            /// The linked orders the link rules offer with the order of the slot, each turned on or off.
            Offers: LinkedOffer[]
            /// Whether the order of this slot is being added to the plan; the slot accepts no input meanwhile.
            Prescribing: bool
            /// Whether a request of the slot is out, for its context or for one of its offers.
            Loading: bool
        }


    /// A message to the client: a message for one part, or a user action that needs the state of several
    /// parts.
    [<RequireQualifiedAccess>]
    type ClientMsg =
        | Lanes of LanesMsg
        | Loader of LoaderMsg
        | Admin of AdminMsg
        | Shell of ShellMsg
        /// The user chose a page; the settings page shows only to a logged-in admin.
        | PageChosen of Page
        /// The patient panel was reset, so the patient data is cleared.
        | PanelCleared of request: string
        /// The patient panel made an edit to the patient data it shows.
        | PanelEdited of PatientDataEdit * request: string
        /// Another patient from the panel, after the prescriber agreed. Unlike a patient data update, which
        /// recalculates the orders, this clears everything first and then sends the edit for the patient data
        /// the panel showed.
        | NewPatient of PatientDataEdit * request: string
        /// The url changed in the address bar, as path segments and as parsed parts.
        | UrlChanged of string list * Url.UrlParts
        /// The order context of a row chosen on the emergency list.
        | EmergencyListRowChosen of OrderContext
        /// The order context of a row chosen on the continuous medication list.
        | ContinuousListRowChosen of OrderContext
        /// Signs the plan with this request id.
        | Sign of OrderPlan * request: string
        /// Takes the EHR data in the sign dialog.
        | TakeEhrData


    /// An effect of one of the parts, as the part emitted it.
    [<RequireQualifiedAccess>]
    type ClientEffect =
        | Lanes of LanesEffect
        | Loader of LoaderEffect
        | Admin of AdminEffect
        | Shell of ShellEffect


    /// A step of the transition, for the trail: a message to a part with the new state and the effects.
    [<RequireQualifiedAccess>]
    type ClientStep =
        | Lanes of LanesStep
        | Loader of LoaderMsg * LoaderState * LoaderEffect list
        | Admin of AdminMsg * AdminState * AdminEffect list
        | Shell of ShellMsg * ShellState * ShellEffect list
        /// A client message that produced no message for any part.
        | Dropped of ClientMsg


    /// The result of one message: the new state, the emitted effects, the steps taken and the follow-up
    /// messages for the parts.
    type Stepped =
        {
            State: ClientState
            Emitted: ClientEffect list
            Taken: ClientStep list
            Follow: ClientMsg list
        }


    /// Creates the client state at a page load, with the patient data from the url in the lanes.
    let initial (url: Url.UrlParts) =
        {
            Lanes = Lanes.initial url.Patient
            Loader = LoaderState.initial
            Admin = AdminState.initial
            Shell = ShellState.initial
        }


    /// Returns the draft when it is valid patient data, the patient the workbench and the plan are for.
    let patient (state: ClientState) = state.Lanes.Patient |> PatientState.patient


    /// Returns the order contexts of each nutrition slot that counts in the totals: the slot narrowed to a single
    /// order, followed by its linked orders that are turned on. A slot uses the context of its last response, not
    /// the context shown during a request. The slot context gets the slot id as its id, and each linked order is
    /// linked to it, so the server can calculate the percentage of a linked order against the slot.
    let slotTotalsContexts (state: ClientState) =
        state.Lanes.Slots
        |> List.choose (fun (slotId, slot) ->
            match slot |> OrderContextState.workbenchContext with
            | Some ctx when ctx |> Models.OrderContext.contribution |> Option.isSome ->
                let main = { ctx with Id = slotId }

                let linked =
                    slot
                    |> OrderContextState.linkedTurnedOn
                    |> Array.map (fun c -> { c with LinkedTo = Some slotId })

                Some(Array.append [| main |] linked)
            | _ -> None
        )


    /// Builds the combined totals query of the nutrition page: the patient data, the filtered orders of the
    /// plan, and each nutrition slot narrowed to a single order with its linked orders turned on. The query is
    /// also built without such a slot, because its answer has the volume that is left within the volume norm.
    /// None without an order plan.
    let totalsQuery (state: ClientState) =
        state.Lanes.OrderPlan
        |> OrderPlanState.plan
        |> Option.map (fun plan ->
            // The annotation selects the TotalsQuery record, which has the same field names as the plan.
            let query: TotalsQuery =
                {
                    PatientData = plan.PatientData
                    OrderContexts =
                        state
                        |> slotTotalsContexts
                        |> Array.concat
                        |> Array.append (plan |> Models.OrderPlan.filtered)
                    Norms = plan.Norms
                }

            query
        )


    /// Builds the totals query of a part of the nutrition page: the query of totalsQuery with only the filtered
    /// orders of the plan and the slots that the part shows. A slot brings its linked orders turned on. None
    /// without an order plan or without an order of the part.
    let partTotalsQuery part (state: ClientState) =
        state.Lanes.OrderPlan
        |> OrderPlanState.plan
        |> Option.bind (fun plan ->
            let planOrders =
                plan
                |> Models.OrderPlan.filtered
                |> Array.filter (NutritionPartPolicy.holds part)

            let slotOrders =
                state
                |> slotTotalsContexts
                |> List.filter (Array.head >> NutritionPartPolicy.holds part)
                |> Array.concat

            match Array.append planOrders slotOrders with
            | [||] -> None
            | contexts ->
                let query: TotalsQuery =
                    {
                        PatientData = plan.PatientData
                        OrderContexts = contexts
                        Norms = plan.Norms
                    }

                Some query
        )


    /// Builds the totals query of the workbench: on the Prescribe page, the context in the workbench with the
    /// norms of the order plan, or without norms when there is no order plan. None on another page and without a
    /// context in the workbench. The query holds the context the server last answered, which is empty before the
    /// first answer and after a reset. A change the page shows while a request runs is not in the query until the
    /// server answers.
    let workbenchTotalsQuery (state: ClientState) =
        match state.Shell.Page, state.Lanes.OrderContext |> OrderContextState.workbenchContext with
        | Page.Prescribe, Some ctx ->
            Some
                {
                    OrderContext = ctx
                    Norms =
                        state.Lanes.OrderPlan
                        |> OrderPlanState.plan
                        |> Option.map _.Norms
                        |> Option.defaultValue [||]
                }
        | _ -> None


    /// The patient data the emergency list is calculated for: the patient from the last server answer, when the
    /// patient data are enough for the server to calculate with: an adult mark, an age, or a measured weight with
    /// a measured height. None otherwise.
    let emergencyListPatient (state: ClientState) =
        state.Loader.Patient
        |> Option.filter (Models.PatientData.validate >> Result.isOk)


    /// The patient data the continuous medication list is calculated for: the patient from the last server answer,
    /// when the patient has a Location and the patient data are enough for the server to calculate with: an adult
    /// mark, an age, or a measured weight with a measured height. None otherwise.
    let continuousListPatient (state: ClientState) =
        state.Loader.Patient
        |> Option.filter (fun pat -> pat.Location.IsSome && pat |> Models.PatientData.validate |> Result.isOk)


    /// Whether the emergency list page is shown.
    let emergencyListShown (state: ClientState) = state.Shell.Page.IsLifeSupport


    /// Whether the continuous medication list page is shown.
    let continuousListShown (state: ClientState) = state.Shell.Page.IsContinuousMeds


    /// The patient data a list is queried for: the patient data of the list while its page is shown; None on
    /// another page, which empties the list.
    let listQuery patientOf shown state = if shown state then patientOf state else None


    /// Whether a launched Session is open or closing.
    let launched (state: ClientState) =
        match SessionState.view state.Lanes.Session with
        | SessionView.Open _
        | SessionView.Closing _ -> true
        | _ -> false


    /// Returns the contexts of the nutrition slots.
    let slotContexts (state: ClientState) =
        state.Lanes.Slots
        |> Seq.map snd
        |> Seq.choose OrderContextState.context
        |> Seq.toList


    /// Returns the nutrition slot views in the order the slots were started.
    let slots (state: ClientState) =
        let adding = state.Lanes.OrderPlan |> OrderPlanState.adding

        state.Lanes.Slots
        |> List.map (fun (id, slot) ->
            {
                Id = id
                Context = slot |> OrderContextState.view
                Offers = slot |> OrderContextState.linkedOffers
                Prescribing = adding |> List.contains id
                Loading = (OrderContextState.inFlightRequest slot).IsSome
            }
        )


    /// Returns the ids of the completed nutrition slots that are not being prescribed.
    let completedSlotIds (state: ClientState) =
        let adding = state.Lanes.OrderPlan |> OrderPlanState.adding

        state.Lanes
        |> Lanes.completedSlots
        |> List.map (fst >> _.Id)
        |> List.filter (fun id -> adding |> List.contains id |> not)


    /// Returns each nutrition slot that is settled on a parenteral nutrition order context with a single scenario and
    /// is not being prescribed, with the order of that scenario. A volume correction changes the dose of such an
    /// order.
    let parenteralNutritionOrders (state: ClientState) =
        state
        |> slots
        |> List.choose (fun slot ->
            match slot.Context with
            | OrderContextView.Settled ctx when
                not slot.Prescribing
                && ctx.Category = OrderCategory.Nutrition NutritionCategory.TPN
                ->
                ctx.Scenarios |> Array.tryExactlyOne |> Option.map (fun sc -> slot.Id, sc.Order)
            | _ -> None
        )


    /// Returns the totals of the nutrition page: the combined totals of the plan and the slots when loaded,
    /// otherwise the plan totals.
    let nutritionTotals (state: ClientState) =
        match state.Loader.Totals with
        | Resolved answer
        | Refreshing answer -> Some answer.Totals
        | HasNotStartedYet
        | InProgress -> state.Lanes.OrderPlan |> OrderPlanState.plan |> Option.map _.Totals


    /// Returns the totals of a part of the nutrition page when loaded, also while they are asked again; None before
    /// the first answer and after a failed request.
    let partTotals part (state: ClientState) =
        match state.Loader |> LoaderState.partTotals part with
        | Resolved totals
        | Refreshing totals -> Some totals
        | HasNotStartedYet
        | InProgress -> None


    /// Returns the volume that is left within the volume norm for the totals of the nutrition page; None while the
    /// combined totals are not loaded and when the orders reach the minimum of the norm.
    let nutritionRemainingVolume (state: ClientState) =
        match state.Loader.Totals with
        | Resolved answer
        | Refreshing answer -> answer.RemainingVolume
        | HasNotStartedYet
        | InProgress -> None


    /// Returns the percentage of the linked order with the order id against the feeding volume of its main
    /// order, from the combined totals of the nutrition page, also while they are asked again; None while they are
    /// not loaded and when the server gave no percentage for the order.
    let nutritionFeedingPercentage orderId (state: ClientState) =
        match state.Loader.Totals with
        | Resolved answer
        | Refreshing answer ->
            answer.FeedingPercentages
            |> Array.tryFind (fun fp -> fp.OrderId = orderId)
            |> Option.map _.Percentage
        | HasNotStartedYet
        | InProgress -> None


    /// Whether the totals of the nutrition page are being asked from the server, so the totals shown can be out of
    /// date.
    let nutritionTotalsPending (state: ClientState) = state.Loader.Totals |> isOut


    /// Returns the totals of the workbench the server answered; None while they are not loaded.
    let workbenchTotals (state: ClientState) =
        match state.Loader.WorkbenchTotals with
        | Resolved totals
        | Refreshing totals -> Some totals
        | HasNotStartedYet
        | InProgress -> None


    /// Whether leaving the page would lose work.
    let unsignedWork (state: ClientState) =
        UnsignedWorkPolicy.hasUnsignedWork
            (state.Lanes.OrderContext |> OrderContextState.context)
            (slotContexts state)
            (state.Lanes.Signing |> SigningState.view)
            (state.Lanes.OrderPlan |> OrderPlanState.work)


    /// Returns the message for "Close session": ask first when there is unsigned work, otherwise close.
    let closeSession state =
        if unsignedWork state then
            SessionMsg.AskClose
        else
            SessionMsg.CloseSession


    /// Whether the question before closing the session is open.
    let closeAsked (state: ClientState) = state.Lanes.Session |> SessionState.closeAsked


    /// Whether the patient was no longer active in the EHR at the signing challenge.
    let ehrMovedOn (state: ClientState) = state.Lanes.Signing |> SigningState.ehrMovedOn


    /// Returns the identity of the patient being signed for; None when the EHR did not identify the patient.
    let signedFor (state: ClientState) =
        SessionState.view state.Lanes.Session |> SessionPatientPolicy.identity


    /// Whether an edit on the panel counts as another patient, so the prescriber is asked first.
    let asksNewPatient (state: ClientState) =
        NewPatientPolicy.asks
            (SessionState.view state.Lanes.Session)
            (state.Lanes.OrderPlan |> OrderPlanState.plan)
            (state.Lanes.OrderContext |> OrderContextState.context)
            (slotContexts state)


    /// Lists every loader and admin load with its load state, except the server check.
    let loads (state: ClientState) =
        LoaderState.readings state.Loader @ AdminState.readings state.Admin


    /// Returns the requests in progress in the lanes and the loads.
    let busy (state: ClientState) =
        Lanes.out state.Shell.Counting state.Lanes (state |> loads |> outOf)


    /// Whether any request is in progress.
    let busyAny (state: ClientState) = state |> busy |> BusyPolicy.any


    /// Whether a request that changes this page is in progress.
    let busyPage page (state: ClientState) = state |> busy |> BusyPolicy.page page


    /// Whether the page shows the busy layer for a request in progress.
    let busyLayerPage page (state: ClientState) = state |> busy |> BusyPolicy.busyLayer page


    /// Whether the prescribe of the completed nutrition orders waits for a pending request.
    let prescribeCompletedWaits (state: ClientState) = state |> busy |> BusyPolicy.prescribeCompletedWaits


    /// Whether a volume correction waits: while the totals of the nutrition page are being asked, because the
    /// direction comes from the totals shown, and while a request other than a count runs, because the correction
    /// carries the order contexts of the last answers. The view waits for a count of step clicks itself.
    let volumeCorrectionWaits (state: ClientState) =
        nutritionTotalsPending state || state |> busy |> BusyPolicy.anyButCount


    /// Returns the start-up status; once started, it stays started.
    let startup (state: ClientState) =
        if state.Shell.Started then
            StartupPolicy.Startup.Started
        else
            StartupPolicy.status (busy state) (state |> loads |> loadedOf) state.Loader.Failed


    /// Returns the state a url change is checked against.
    let urlCheck (state: ClientState) =
        {
            SigningUnderWay = state.Lanes.Signing |> SigningState.view |> SigningPolicy.underWay
            Out = busy state
            UnsignedWork = unsignedWork state
            Launched = launched state
        }


    /// The localization terms.
    let localization (state: ClientState) = state.Loader.Localization


    /// The settings the server sent.
    let settings (state: ClientState) = state.Loader.Settings


    /// The formulary page.
    let formulary (state: ClientState) = state.Loader.Formulary


    /// The parenteralia page.
    let parenteralia (state: ClientState) = state.Loader.Parenteralia


    /// The interactions found.
    let interactions (state: ClientState) = state.Loader.Interactions


    /// The medication names the interactions can be checked for.
    let drugNames (state: ClientState) = state.Loader.DrugNames


    /// The rows of the emergency list.
    let emergencyList (state: ClientState) = state.Loader.EmergencyList


    /// Returns the numbers of the checked rows of the emergency list.
    let emergencyListChecked (state: ClientState) = state.Loader.EmergencyListChecked


    /// Returns the order context of the list row with this number, from 1. Returns None for a row without an
    /// order context or a number without a row.
    let rowContext (rows: Deferred<Intervention[]>) number =
        rows
        |> Deferred.defaultValue [||]
        |> Array.tryItem (number - 1)
        |> Option.bind _.OrderContext


    /// Returns the numbers, from 1, of the list rows that cannot be checked: the rows whose order context has a
    /// preparation that is not solved, because the order plan cannot change the preparation. A row without an order
    /// context, such as a calculated row, is not among them.
    let uncheckableRows (rows: Deferred<Intervention[]>) =
        rows
        |> Deferred.defaultValue [||]
        |> Array.indexed
        |> Array.choose (fun (i, row) ->
            match row.OrderContext with
            | Some ctx when not (ctx |> preparationSolved) -> Some(i + 1)
            | _ -> None
        )


    /// Returns the numbers, from 1, of the emergency list rows that cannot be checked.
    let emergencyListUncheckable (state: ClientState) = uncheckableRows state.Loader.EmergencyList


    /// Returns the order context of the emergency list row with this number, from 1. Returns None for a
    /// calculated row or a number without a row.
    let emergencyListRowContext (state: ClientState) number = rowContext state.Loader.EmergencyList number


    /// Returns the order contexts of the checked rows of the emergency list; a calculated row has none.
    let emergencyListCheckedContexts (state: ClientState) =
        state.Loader.EmergencyListChecked
        |> Array.choose (emergencyListRowContext state)


    /// The rows of the continuous medication list.
    let continuousList (state: ClientState) = state.Loader.ContinuousList


    /// Returns the numbers of the checked rows of the continuous medication list.
    let continuousListChecked (state: ClientState) = state.Loader.ContinuousListChecked


    /// Returns the numbers, from 1, of the continuous medication list rows that cannot be checked.
    let continuousListUncheckable (state: ClientState) = uncheckableRows state.Loader.ContinuousList


    /// Returns the order context of the continuous medication list row with this number, from 1. Returns None for
    /// a number without a row.
    let continuousListRowContext (state: ClientState) number = rowContext state.Loader.ContinuousList number


    /// Returns the order contexts of the checked rows of the continuous medication list.
    let continuousListCheckedContexts (state: ClientState) =
        state.Loader.ContinuousListChecked
        |> Array.choose (continuousListRowContext state)


    /// The hospitals to choose from: the locations of the server settings.
    let hospitals (state: ClientState) = state.Loader.Settings |> Deferred.map _.Locations


    /// The resources reload.
    let reloading (state: ClientState) = state.Admin.Reloading


    /// Whether the admin is logged in.
    let isAuthenticated (state: ClientState) = state.Admin.IsAuthenticated


    /// The log files listed.
    let logFiles (state: ClientState) = state.Admin.LogFiles


    /// The report of the log file analysed.
    let logAnalysisReport (state: ClientState) = state.Admin.LogAnalysisReport


    /// The resource files with their uploads.
    let resourceFiles (state: ClientState) = state.Admin.ResourceFiles


    /// The files of the last upload that are not used or have a warning.
    let uploadProblems (state: ClientState) = state.Admin.UploadProblems


    /// The workbench as the page shows it.
    let orderContext (state: ClientState) = state.Lanes.OrderContext |> OrderContextState.view


    /// The linked orders the link rules offer with the workbench order, each turned on or off.
    let workbenchOffers (state: ClientState) = state.Lanes.OrderContext |> OrderContextState.linkedOffers


    /// Whether the workbench order with the id can be prescribed with its linked orders; false while a linked order
    /// turned on is not narrowed to one scenario, or while one of the orders has a preparation that is not solved.
    let workbenchPrescribable orderId (state: ClientState) =
        state.Lanes |> workbenchToPrescribe orderId |> Option.isSome


    /// The workbench dialog, if one is open.
    let orderContextDialog (state: ClientState) = state.Lanes.OrderContext |> OrderContextState.dialog


    /// The order plan as the page shows it.
    let orderPlan (state: ClientState) = state.Lanes.OrderPlan |> OrderPlanState.view


    /// The patient data the panel shows.
    let draft (state: ClientState) = state.Lanes.Patient |> PatientState.draft


    /// Whether a patient data update is in progress.
    let changing (state: ClientState) = state.Lanes.Patient |> PatientState.changing


    /// Whether the orders were calculated for other patient data than the panel shows, after a failed update.
    let planBehind (state: ClientState) = OutPolicy.planBehind state.Lanes.Patient state.Lanes.OrderPlan


    /// Returns the number of orders that another tab offers to hand over, or None when no offer shows: the offer
    /// shows only while the order plan of this tab is as it opened.
    let carryOverOffer (state: ClientState) =
        state.Lanes.CarryOver
        |> CarryOverState.offerShown (CarryOverPolicy.planHolding state.Lanes.OrderPlan)


    /// Returns the message that tells the other tabs that this tab closes or reloads, or None before the tab started
    /// the hand-over.
    let tabClosedMessage (state: ClientState) = state.Lanes.CarryOver |> CarryOverState.closedMessage


    /// Returns the patient data from the server answer, with its estimates; otherwise the draft, even an
    /// incomplete one, so the summary shows what was entered and what is missing.
    let currentPatient (state: ClientState) =
        state.Lanes.Patient |> PatientState.answered |> Option.orElse (draft state)


    /// The Session as the page shows it.
    let session (state: ClientState) = state.Lanes.Session |> SessionState.view


    /// The OpenedToken of the Session, sent with every calculation request; None without an open Session.
    let opened (state: ClientState) = state.Lanes.Session |> SessionState.token


    /// A newer signed order plan than the open one, if the Session has one.
    let newerPlan (state: ClientState) = state.Lanes.Session |> SessionState.newerPlan


    /// The signing as the page shows it.
    let signing (state: ClientState) = state.Lanes.Signing |> SigningState.view


    /// The differences the signature is requested for.
    let differences (state: ClientState) = state.Lanes.Signing |> SigningState.differences


    /// The order contexts of the plan that are new, changed or removed since the version last opened or
    /// signed.
    let planDifferences (state: ClientState) plan = state.Lanes.OrderPlan |> OrderPlanState.differences plan


    /// The pharmacy dialog as the page shows it.
    let pharmacy (state: ClientState) = state.Lanes.Pharmacy


    /// The signed version the pharmacy button opens the dialog for; the same while the dialog is open. None when the
    /// dialog cannot be opened.
    let pharmacyVersion (state: ClientState) = pharmacy state |> PharmacyPolicy.versionToOpen (session state)


    /// The page shown.
    let page (state: ClientState) = state.Shell.Page


    /// The language the terms are shown in.
    let language (state: ClientState) = state.Shell.Language.Current


    /// The hospital chosen.
    let hospital (state: ClientState) = state.Shell.Hospital


    /// The alert in the snackbar, if one is shown.
    let snackbar (state: ClientState) = state.Shell.Snackbar


    /// The error banner, if it is raised.
    let serverError (state: ClientState) = state.Shell.ServerError


    /// Whether a quantity field is counting step clicks.
    let counting (state: ClientState) = state.Shell.Counting


    /// Whether the server serves the demo data.
    let isDemo (state: ClientState) = state.Shell.IsDemo


    /// The filter of the emergency list.
    let emergencyListFilter (state: ClientState) = state.Shell.EmergencyListFilter


    /// The filter of the continuous medication list.
    let continuousMedsFilter (state: ClientState) = state.Shell.ContinuousMedsFilter


    /// Whether the disclaimer shows: only when the shell asks for it and the Session is anonymous.
    let showDisclaimer (state: ClientState) =
        state.Shell.ShowDisclaimer
        && (
            match session state with
            | SessionView.Anonymous -> true
            | _ -> false
        )


    /// Whether the url question is open.
    let urlAsked (state: ClientState) = state.Shell.Url |> UrlPolicy.UrlState.asked |> Option.isSome


    /// Whether the url the question waits on carries a launch.
    let asksLaunch (state: ClientState) =
        state.Shell.Url
        |> UrlPolicy.UrlState.askedUrl
        |> Option.bind _.Launch
        |> Option.isSome


    /// Seeds the workbench filter when there is patient data; otherwise raises an alert, because the patient
    /// is part of the filter.
    let seedOrAlert newId seed state =
        match patient state with
        | Some _ ->
            [
                ClientMsg.Lanes(LanesMsg.Workbench(OrderContextMsg.SeedFilter(seed, newId ())))
            ]
        | None -> [ ClientMsg.Shell(ShellMsg.AlertRaised Alert.Alert.NoPatientForMedication) ]


    /// Returns the message that queries or empties a list after a step. When the patient data of the list changed,
    /// the list is queried for the new patient data while its page is shown and emptied on another page. When the
    /// page of the list was opened and the list is empty, the list is queried for the patient data. Otherwise no
    /// message, so leaving the page keeps the rows.
    let listFollow patientOf shown rowsOf query before after =
        let pat = patientOf after

        if pat <> patientOf before then
            [ after |> listQuery patientOf shown |> query ]
        elif
            shown after
            && not (shown before)
            && rowsOf after = HasNotStartedYet
            && pat.IsSome
        then
            [ query pat ]
        else
            []


    /// Returns the message that queries or empties the emergency list after a step; otherwise no message.
    let emergencyListFollow before after =
        listFollow
            emergencyListPatient
            emergencyListShown
            _.Loader.EmergencyList
            (LoaderMsg.QueryEmergencyList >> ClientMsg.Loader)
            before
            after


    /// Returns the message that queries or empties the continuous medication list after a step; otherwise no
    /// message.
    let continuousListFollow before after =
        listFollow
            continuousListPatient
            continuousListShown
            _.Loader.ContinuousList
            (LoaderMsg.QueryContinuousList >> ClientMsg.Loader)
            before
            after


    /// Returns the message that queries the workbench totals when the query of the state after a step differs
    /// from the query of the state before it; otherwise no message.
    let workbenchTotalsFollow before after =
        let query = workbenchTotalsQuery after

        [
            if query <> workbenchTotalsQuery before then
                ClientMsg.Loader(LoaderMsg.QueryWorkbenchTotals query)
        ]


    /// Returns the messages that query the totals of each part of the nutrition page whose totals query differs between
    /// the state before a step and the state after it.
    let partTotalsFollow before after =
        NutritionPartPolicy.all
        |> List.choose (fun part ->
            let query = after |> partTotalsQuery part

            if query <> (before |> partTotalsQuery part) then
                Some(ClientMsg.Loader(LoaderMsg.QueryPartTotals(part, query)))
            else
                None
        )


    /// Returns the messages that clear the checked rows of both lists when a lanes step sent order contexts from a
    /// list to the order plan, so that the same rows are not prescribed twice; otherwise no message.
    let prescribedRowsFollow msg effects =
        match msg with
        | LanesMsg.PrescribeContexts _ when effects |> List.contains LanesEffect.GoToPlanPage ->
            [
                ClientMsg.Loader(LoaderMsg.CheckEmergencyListRows [||])
                ClientMsg.Loader(LoaderMsg.CheckContinuousListRows [||])
            ]
        | _ -> []


    /// Runs one message: a step of a part, or follow-up messages for the parts. A client message without
    /// follow-up messages is recorded as dropped.
    let step newId msg (state: ClientState) =
        let ran state emitted taken =
            {
                State = state
                Emitted = emitted
                Taken = taken
                Follow = []
            }

        let becomes follow =
            {
                State = state
                Emitted = []
                Taken =
                    if List.isEmpty follow then
                        [ ClientStep.Dropped msg ]
                    else
                        []
                Follow = follow
            }

        match msg with
        // Queries the totals again when a lanes step changed the totals query, the totals query of a part or the
        // workbench totals query, and clears the checked rows of the lists after a prescribe from a list.
        | ClientMsg.Lanes m ->
            let lanes, effects, taken = Lanes.transition newId m state.Lanes
            let next = { state with Lanes = lanes }
            let query = totalsQuery next

            {
                State = next
                Emitted = effects |> List.map ClientEffect.Lanes
                Taken = taken |> List.map ClientStep.Lanes
                Follow =
                    [
                        if query <> totalsQuery state then
                            ClientMsg.Loader(LoaderMsg.QueryTotals query)

                        yield! partTotalsFollow state next
                        yield! workbenchTotalsFollow state next
                        yield! prescribedRowsFollow m effects
                    ]
            }
        // Queries or empties a list when a loader step changed the patient data of the list.
        | ClientMsg.Loader m ->
            let loader, effects = LoaderMachine.transition m state.Loader
            let next = { state with Loader = loader }

            { ran next (effects |> List.map ClientEffect.Loader) [ ClientStep.Loader(m, loader, effects) ] with
                Follow = emergencyListFollow state next @ continuousListFollow state next
            }
        | ClientMsg.Admin m ->
            let admin, effects = AdminMachine.transition m state.Admin
            ran
                { state with Admin = admin }
                (effects |> List.map ClientEffect.Admin)
                [ ClientStep.Admin(m, admin, effects) ]
        // Queries a list when a shell step opened its page with the list empty, and the workbench totals again when
        // the step changed the page.
        | ClientMsg.Shell m ->
            let shell, effects = ShellMachine.transition m state.Shell
            let next = { state with Shell = shell }

            { ran next (effects |> List.map ClientEffect.Shell) [ ClientStep.Shell(m, shell, effects) ] with
                Follow =
                    emergencyListFollow state next
                    @ continuousListFollow state next
                    @ workbenchTotalsFollow state next
            }
        // No page switch while a request is pending: every request reads the hospital, the language, the session
        // and the patient, and the page shown decides which answers apply.
        | ClientMsg.PageChosen _ when busyAny state -> becomes []
        | ClientMsg.PageChosen page ->
            becomes [ ClientMsg.Shell(ShellMsg.PageChosen(page, state.Admin.IsAuthenticated)) ]
        | ClientMsg.PanelCleared request ->
            becomes [ ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Changed(None, request))) ]
        | ClientMsg.PanelEdited(edit, request) ->
            becomes
                [
                    ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Edited(edit, draft state, request)))
                ]
        // Ignored while a launch can identify the patient, because the orders of that patient are never
        // cleared.
        | ClientMsg.NewPatient _ when not (NewPatientPolicy.startsNewPatient (SessionState.view state.Lanes.Session)) ->
            becomes []
        | ClientMsg.NewPatient(edit, request) ->
            becomes
                [
                    ClientMsg.Loader LoaderMsg.PatientExpected
                    // A failed patient call gives no plan, so the interaction warnings are cleared here.
                    ClientMsg.Loader(LoaderMsg.CheckInteractions [])
                    ClientMsg.Lanes(LanesMsg.Patient PatientMsg.Cleared)
                    // The edit applies to the patient data the panel showed before the clear.
                    ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Edited(edit, draft state, request)))
                ]
        | ClientMsg.UrlChanged(sl, url) -> becomes [ ClientMsg.Shell(ShellMsg.UrlChanged(sl, url, urlCheck state)) ]
        // a list has rows only for a patient, so a chosen row needs no alert
        | ClientMsg.EmergencyListRowChosen ctx
        | ClientMsg.ContinuousListRowChosen ctx ->
            becomes
                [
                    ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                    ClientMsg.Lanes(LanesMsg.Workbench(OrderContextMsg.Chosen ctx))
                ]
        // The differences are taken now, so a plan change during signing does not alter what is signed.
        | ClientMsg.Sign(plan, request) ->
            let differences = planDifferences state plan
            becomes
                [
                    ClientMsg.Lanes(LanesMsg.Signing(SigningMsg.Sign(plan, differences, request)))
                ]
        | ClientMsg.TakeEhrData -> becomes [ ClientMsg.Lanes(LanesMsg.Signing SigningMsg.TakeEhrData) ]


    /// Routes an effect to messages for other parts, using the current state; no messages for an effect that
    /// only leaves the client.
    let route newId effect (state: ClientState) =
        let alert a = [ ClientMsg.Shell(ShellMsg.AlertRaised a) ]
        let failed source errs = [ ClientMsg.Shell(ShellMsg.ServerErrorRaised(source, errs)) ]
        let succeeded source = [ ClientMsg.Shell(ShellMsg.ServerErrorCleared source) ]
        let first errs = errs |> Array.tryHead

        match effect with
        // Lanes effects: alerts, the plan error banner, the pages and the interactions.
        | ClientEffect.Lanes(LanesEffect.Signing(SigningEffect.TellSigned signed)) ->
            alert (Alert.Alert.OrderPlanSigned signed)
        | ClientEffect.Lanes(LanesEffect.Signing(SigningEffect.TellRefused refusal)) ->
            alert (Alert.Alert.SigningRefused refusal)
        | ClientEffect.Lanes(LanesEffect.Signing(SigningEffect.TellError _)) -> alert Alert.Alert.SigningSendFailed
        | ClientEffect.Lanes(LanesEffect.Session(SessionEffect.TellSignedPlanOpened head)) ->
            alert (Alert.Alert.SignedPlanOpened head)
        | ClientEffect.Lanes(LanesEffect.Session SessionEffect.TellPatientRefreshFailed) ->
            alert Alert.Alert.PatientRefreshFailed
        | ClientEffect.Lanes(LanesEffect.Session(SessionEffect.TellNewerSignedPlan head)) ->
            alert (Alert.Alert.NewerSignedPlan head)
        | ClientEffect.Lanes(LanesEffect.Session(SessionEffect.Alert a)) -> alert a
        | ClientEffect.Lanes(LanesEffect.Pharmacy(PharmacyEffect.TellOutcome PharmacySending.Sent)) ->
            alert Alert.Alert.PharmacySent
        | ClientEffect.Lanes(LanesEffect.Pharmacy(PharmacyEffect.TellOutcome(PharmacySending.Refused refusal))) ->
            alert (Alert.Alert.PharmacyRefused refusal)
        | ClientEffect.Lanes(LanesEffect.Pharmacy(PharmacyEffect.TellOutcome PharmacySending.OutcomeUnknown)) ->
            alert Alert.Alert.PharmacyOutcomeUnknown
        // The hospital a patient answer names becomes the hospital shown, so the lists and the calculations agree.
        | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.SetPatientData pat)) ->
            [
                ClientMsg.Shell ShellMsg.ListFiltersCleared
                ClientMsg.Loader(LoaderMsg.PatientSet pat)
                match pat |> Option.bind _.Location with
                | Some hospital -> ClientMsg.Shell(ShellMsg.PatientHospitalLanded hospital)
                | None -> ()
            ]
        | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.TellError errs)) ->
            alert (Alert.Alert.PatientChangeFailed(first errs))
        | ClientEffect.Lanes(LanesEffect.Workbench(OrderContextEffect.SyncPages filter)) ->
            [ ClientMsg.Loader(LoaderMsg.FilterAnswered filter) ]
        // A slot error shows the same alert as a workbench error. A slot SyncPages is not routed, because the
        // formulary and parenteralia pages follow only the workbench.
        | ClientEffect.Lanes(LanesEffect.Workbench(OrderContextEffect.TellError errs))
        | ClientEffect.Lanes(LanesEffect.Slot(_, OrderContextEffect.TellError errs)) ->
            alert (Alert.Alert.WorkbenchFailed(first errs))
        | ClientEffect.Lanes(LanesEffect.Workbench(OrderContextEffect.TellNotApplied refusal))
        | ClientEffect.Lanes(LanesEffect.Slot(_, OrderContextEffect.TellNotApplied refusal)) ->
            alert (Alert.Alert.ChangeNotApplied refusal)
        | ClientEffect.Lanes(LanesEffect.Plan(OrderPlanEffect.CheckInteractions drugs)) ->
            [ ClientMsg.Loader(LoaderMsg.CheckInteractions drugs) ]
        | ClientEffect.Lanes(LanesEffect.Plan(OrderPlanEffect.TellError errs)) ->
            failed ServerErrorPolicy.ErrorSource.OrderPlan errs
        | ClientEffect.Lanes(LanesEffect.Plan(OrderPlanEffect.TellRefused(refusal, picks))) ->
            [
                ClientMsg.Shell(ShellMsg.ServerRefusalRaised(ServerErrorPolicy.ErrorSource.OrderPlan, refusal, picks))
            ]
        | ClientEffect.Lanes(LanesEffect.Plan OrderPlanEffect.TellAnswered) ->
            succeeded ServerErrorPolicy.ErrorSource.OrderPlan
        | ClientEffect.Lanes(LanesEffect.Plan(OrderPlanEffect.TellPatientDataChanged summary)) ->
            alert (Alert.Alert.PatientDataChanged summary)
        | ClientEffect.Lanes LanesEffect.PatientExpected -> [ ClientMsg.Loader LoaderMsg.PatientExpected ]
        | ClientEffect.Lanes LanesEffect.GoToPlanPage -> [ ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.OrderPlan) ]

        // Loader effects: the seed goes to the workbench, the settings and alerts to the shell, the notice to
        // the Session.
        | ClientEffect.Loader(LoaderEffect.SeedWorkbench seed) ->
            [
                ClientMsg.Lanes(LanesMsg.Workbench(OrderContextMsg.SeedFilter(seed, newId ())))
            ]
        | ClientEffect.Loader(LoaderEffect.SettingsLanded settings) ->
            [ ClientMsg.Shell(ShellMsg.SettingsLanded settings) ]
        | ClientEffect.Loader(LoaderEffect.Alert a) -> alert a
        | ClientEffect.Loader LoaderEffect.WithdrawInteractionsFound ->
            [ ClientMsg.Shell ShellMsg.WithdrawInteractionsFound ]
        | ClientEffect.Loader(LoaderEffect.RequestFailed(source, errs)) -> failed source errs
        | ClientEffect.Loader(LoaderEffect.RequestSucceeded source) -> succeeded source
        | ClientEffect.Loader(LoaderEffect.NoticeReceived(from, notice)) ->
            [ ClientMsg.Lanes(LanesMsg.Session(SessionMsg.NoticeReceived(from, notice))) ]

        // Admin effects: the reload goes to the loader and the lists, the logout and alerts to the shell.
        // After a reload both lists are queried again while their page is shown, because the rules may have
        // changed, and emptied on another page.
        | ClientEffect.Admin AdminEffect.ReloadDone ->
            [
                ClientMsg.Loader LoaderMsg.ResourcesReloaded
                ClientMsg.Loader(
                    LoaderMsg.QueryEmergencyList(state |> listQuery emergencyListPatient emergencyListShown)
                )
                ClientMsg.Loader(
                    LoaderMsg.QueryContinuousList(state |> listQuery continuousListPatient continuousListShown)
                )
            ]
        | ClientEffect.Admin AdminEffect.LoggedOut -> [ ClientMsg.Shell ShellMsg.LoggedOut ]
        | ClientEffect.Admin(AdminEffect.Alert a) -> alert a
        | ClientEffect.Admin(AdminEffect.RequestFailed(source, errs)) -> failed source errs
        | ClientEffect.Admin(AdminEffect.RequestSucceeded source) -> succeeded source

        // Shell effects: the page goes to the loader, the url results to the lanes and the Session.
        | ClientEffect.Shell(ShellEffect.PageShown page) -> [ ClientMsg.Loader(LoaderMsg.PageShown page) ]
        // The hospital chosen becomes the Location of the patient the panel shows.
        | ClientEffect.Shell(ShellEffect.HospitalShown hospital) when (draft state).IsSome ->
            [ ClientMsg.PanelEdited(PatientDataEdit.SetLocation(Some hospital), newId ()) ]
        // An empty interaction check ends any check for the old plan, so its answer is ignored.
        | ClientEffect.Shell(ShellEffect.StartOver pat) ->
            [
                ClientMsg.Loader(LoaderMsg.CheckInteractions [])
                ClientMsg.Lanes(LanesMsg.StartOver pat)
            ]
        // An open launched Session supplies the patient, so the patient from the url is ignored.
        | ClientEffect.Shell(ShellEffect.PatientFromUrl _) when launched state -> []
        | ClientEffect.Shell(ShellEffect.PatientFromUrl pat) ->
            [ ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Changed(pat, newId ()))) ]
        | ClientEffect.Shell(ShellEffect.SeedWorkbench seed) -> state |> seedOrAlert newId seed
        | ClientEffect.Shell(ShellEffect.LaunchRefused refusal) ->
            [ ClientMsg.Lanes(LanesMsg.Session(SessionMsg.LaunchRefused refusal)) ]
        | ClientEffect.Shell ShellEffect.ResumeSession -> [ ClientMsg.Lanes(LanesMsg.Session SessionMsg.Resume) ]
        | ClientEffect.Shell ShellEffect.LeaveSession -> [ ClientMsg.Lanes(LanesMsg.Session SessionMsg.UrlMovedOn) ]
        | _ -> []


    /// An item in the run queue: a message to run or an effect to route.
    [<RequireQualifiedAccess>]
    type Queued =
        | Run of ClientMsg
        | Pass of ClientEffect


    /// Returns the effect with the hospital as the Location of the patient data a patient call sends; the effect as
    /// it is when no hospital is chosen or it is no patient call. The server answer then names the hospital chosen,
    /// so no edit has to follow it.
    let withHospital hospital effect =
        match hospital, effect with
        | Some _, ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallPatient(pat, request))) ->
            ClientEffect.Lanes(
                LanesEffect.Patient(PatientEffect.CallPatient({ pat with Location = hospital }, request))
            )
        | Some _, ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallEdit(edit, pat, request))) ->
            ClientEffect.Lanes(
                LanesEffect.Patient(PatientEffect.CallEdit(edit, { pat with Location = hospital }, request))
            )
        | _ -> effect


    /// Returns the next state, the effects and the steps for these messages. The effects of a message are
    /// routed one by one with the current state, and the resulting messages run before the rest of the queue.
    /// Routes go in one direction only, so the queue ends. Every patient call sends the hospital chosen. The
    /// start-up is marked as ended in the first transition after which it is started.
    let run newId msgs (state: ClientState) =
        let rec go queue (state, effects, steps) =
            match queue with
            | [] -> state, effects, steps
            | Queued.Run msg :: rest ->
                let stepped = state |> step newId msg
                let emitted = stepped.Emitted |> List.map (withHospital stepped.State.Shell.Hospital)

                let queue =
                    (stepped.Follow |> List.map Queued.Run)
                    @ (emitted |> List.map Queued.Pass)
                    @ rest

                go queue (stepped.State, effects @ emitted, steps @ stepped.Taken)
            | Queued.Pass effect :: rest ->
                let follow = state |> route newId effect |> List.map Queued.Run
                go (follow @ rest) (state, effects, steps)

        let state, effects, steps = go (msgs |> List.map Queued.Run) (state, [], [])

        match startup state with
        | StartupPolicy.Startup.Started when not state.Shell.Started ->
            let state, ended, taken = go [ Queued.Run(ClientMsg.Shell ShellMsg.StartupEnded) ] (state, [], [])
            state, effects @ ended, steps @ taken
        | _ -> state, effects, steps


    /// Returns the next state, the effects and the steps for a message.
    let transition newId msg state = state |> run newId [ msg ]


    /// Runs the page load: applies the url, checks the server and starts the start-up loads.
    let pageLoad newId sl (url: Url.UrlParts) state =
        state
        |> run
            newId
            [
                ClientMsg.Shell(ShellMsg.PageLoaded(sl, url))
                ClientMsg.Loader LoaderMsg.CheckServer
                for load in
                    [
                        Load.Settings
                        Load.Localization
                        Load.Formulary
                        Load.Parenteralia
                        Load.DrugNames
                    ] do
                    ClientMsg.Loader(LoaderMsg.Start load)
            ]
