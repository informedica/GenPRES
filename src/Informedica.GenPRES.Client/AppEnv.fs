/// Declares the interfaces through which a view reads the client state and sends its commands, and casts the app
/// environment to one interface.
module AppEnv

open Fable.Core
open Informedica.GenPRES.Client.Core.Helpers
open Informedica.GenPRES.Client.Core.Policies
open Informedica.GenPRES.Client.Core.StateMachines
open Informedica.GenPRES.Client.Core.MachinePolicies
open Informedica.GenPRES.Shared
open Informedica.GenPRES.Shared.Types


/// Casts the app environment to the requested interface.
let inline asEnv<'T> (appEnv: obj) : 'T = unbox<'T> appEnv


/// The localization terms.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type ILocalization =
    abstract LocalizationTerms: Deferred<string[][]>
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The server settings loaded at start-up.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type ISettings =
    abstract Settings: Deferred<Api.ServerSettings>
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The start-up state; the start-up screen covers the application until it has started.
[<Interface>]
type IStartup =
    abstract Startup: StartupPolicy.Startup


/// Whether any request is pending.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type IBusy =
    /// Whether a pending request disables the menu, the title bar and the patient panel.
    abstract Any: bool
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// Which pending requests disable a page, apart from IBusy, so a view that reads only IBusy does not render again
/// when a page is disabled or enabled.
[<Interface>]
type IPageBusy =
    /// Whether a pending request can change the page.
    abstract Page: Page.Page -> bool
    /// Whether the page shows the busy layer for a pending request.
    abstract BusyLayer: Page.Page -> bool


/// The workbench order context and its commands.
/// Mangled because one object implements this and IOrderPlan, which share member names;
/// without mangling Fable emits two members with the same name as one property.
[<Interface; Mangle>]
type IOrderContext =
    /// The workbench as the pages show it.
    abstract OrderContext: OrderContextMachine.OrderContextView
    abstract OrderContextMsg: Api.OrderViewCommand -> unit
    /// Restores the workbench as it was before the recalculation, when the recalculation list closes
    /// without a selection.
    abstract RestoreField: unit -> unit
    /// The workbench as the order dialog shows it; None while no scenario is selected.
    abstract Dialog: OrderContextMachine.OrderContextView option
    /// Selects the scenario the dialog shows, by the id of its order, without a server request.
    abstract SelectScenario: string option -> unit
    /// The linked orders the link rules offer with the workbench order, each turned on or off.
    abstract Offers: OrderContextMachine.LinkedOffer[]
    /// Whether the workbench order with the id can be prescribed with its linked orders; false while a linked
    /// order turned on is not narrowed to one scenario, or while one of the orders has a preparation that is not
    /// solved.
    abstract Prescribable: orderId: string -> bool
    /// Turns the linked order at the index on or off.
    abstract TurnOffer: index: int * OrderContextMachine.OfferSwitch -> unit
    /// Sends a command to the linked order at the index.
    abstract OfferCommand: index: int * Api.OrderViewCommand -> unit
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The totals of the workbench order, apart from IOrderContext, so a view of the workbench does not render again when
/// the totals arrive.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type IWorkbenchTotals =
    /// The totals of the workbench order checked against the norms of the plan; None while they are not loaded, on
    /// another page than the Prescribe page and without a context in the workbench.
    abstract WorkbenchTotals: Totals option
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The order plan, nutrition included, and its commands.
/// Mangled because one object implements this and IOrderContext, which share member names.
[<Interface; Mangle>]
type IOrderPlan =
    /// The order plan as the pages show it, with the context selected for the dialog.
    abstract OrderPlan: OrderPlanMachine.OrderPlanView
    /// Adds the workbench order with this id to the plan, with the linked orders that are turned on.
    abstract Add: orderId: string -> unit
    /// Removes the order contexts with these ids from the plan.
    abstract Remove: ids: string[] -> unit
    /// Sends a command from the order dialog to the plan context with this id.
    abstract OrderDialogCommand: string * Api.OrderViewCommand -> unit
    /// Restores the plan as it was before the recalculation, when the recalculation list closes
    /// without a selection.
    abstract RestoreField: unit -> unit
    /// Selects the context the dialog shows, by id, without a server request.
    abstract SelectContext: string option -> unit
    /// Shows only the rows of the contexts with these ids; the totals are calculated for those rows.
    abstract FilterRows: string[] -> unit
    /// Sets the norm of the total with the name of the norm for the patient; the totals are checked against it.
    abstract SetNorm: TotalNorm -> unit
    /// Removes the norm set for the total with this name, so the total has the norm of the Totals sheet again.
    abstract ResetNorm: name: string -> unit
    /// Whether the orders were calculated for other patient data than the panel shows; such a plan
    /// cannot be signed.
    abstract PlanBehind: bool
    /// Returns the order contexts of the plan that are new, changed or removed since the version last
    /// opened or signed.
    abstract PlanDifferences: OrderPlan -> (OrderContext * PlanDifferencePolicy.Difference)[]
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The nutrition slots outside the plan, the combined totals, the totals of each part, and their commands.
/// Mangled because one object implements this and the other interfaces, which share member names.
[<Interface; Mangle>]
type INutrition =
    /// The nutrition slots in the order they were started.
    abstract Slots: Informedica.GenPRES.Client.Core.Client.SlotView list
    /// The combined totals of the plan and the slots when loaded, otherwise the plan totals.
    abstract Totals: Totals option
    /// The volume that is left within the volume norm for the combined totals; None while they are not loaded.
    abstract RemainingVolume: TotalNorm option
    /// The percentage of the linked order with the order id against the feeding volume of its main order;
    /// None while the combined totals are not loaded and when the server gave none.
    abstract FeedingPercentage: orderId: string -> decimal option
    /// Whether a volume correction waits: while the combined totals are being asked or any request runs.
    abstract VolumeCorrectionWaits: bool
    /// Each slot settled on a parenteral nutrition order that is not being prescribed, with that order.
    abstract ParenteralNutritionOrders: (string * Order) list
    /// The query of the combined totals: the orders of the order plan and of the slots, with the norms; None
    /// without an order plan.
    abstract TotalsQuery: Api.TotalsQuery option
    /// The totals of a part of the nutrition page when loaded, also while they are asked again; None before the
    /// first answer and after a failed request.
    abstract PartTotals: NutritionPartPolicy.NutritionPart -> Totals option
    /// Starts a nutrition slot of the category.
    abstract StartSlot: NutritionCategory -> unit
    /// Removes the slot with this id.
    abstract RemoveSlot: slotId: string -> unit
    /// Sends a command to the slot with this id.
    abstract SlotCommand: slotId: string * Api.OrderViewCommand -> unit
    /// Restores the slot with this id as it was before the recalculation, when the recalculation list
    /// closes without a selection.
    abstract SlotRestore: slotId: string -> unit
    /// The ids of the completed slots that are not being prescribed.
    abstract CompletedSlotIds: string list
    /// Adds the orders of every completed slot to the plan in one request.
    abstract PrescribeCompleted: unit -> unit
    /// Whether the prescribe of the completed orders waits for a pending request.
    abstract PrescribeCompletedWaits: bool
    /// Turns the linked order at the index in the slot with this id on or off.
    abstract TurnOffer: slotId: string * index: int * OrderContextMachine.OfferSwitch -> unit
    /// Sends a command to the linked order at the index in the slot with this id.
    abstract OfferCommand: slotId: string * index: int * Api.OrderViewCommand -> unit
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The patient data and their updates.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type IPatient =
    /// The patient data the panel shows and edits; the lists are calculated from these data.
    abstract Draft: PatientData option
    /// Whether a patient data update is in progress; the panel takes no edit until it is answered.
    abstract Changing: bool
    /// The patient data from the server answer, with the estimated weight and height also when a
    /// measured one is present; otherwise the draft. The summary shows these data, the fields show
    /// the draft.
    abstract Current: PatientData option
    /// Clears the patient data, as the reset of the panel does.
    abstract ClearPatient: unit -> unit
    /// Sends an edit of the patient data the panel shows; the server applies it and completes the result.
    abstract EditPatient: Api.PatientDataEdit -> unit
    /// Whether an edit on the panel counts as another patient, so the prescriber is asked first
    /// because orders or a selection would be lost.
    abstract AsksNewPatient: bool
    /// Clears the order plan and the workbench, and sends the edit for the patient data the panel showed.
    abstract NewPatient: Api.PatientDataEdit -> unit
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The formulary and its updates.
[<Interface>]
type IFormulary =
    abstract Formulary: Deferred<Formulary>
    abstract UpdateFormulary: Formulary -> unit


/// The parenteralia and their updates.
[<Interface>]
type IParenteralia =
    abstract Parenteralia: Deferred<Parenteralia>
    abstract UpdateParenteralia: Parenteralia -> unit


/// The medication interactions and their commands.
[<Interface>]
type IInteractions =
    abstract Interactions: Deferred<DrugInteraction[]>
    abstract InteractionDrugNames: Deferred<string[]>
    abstract CheckInteractions: string list -> unit


/// Reloads the server resources with the admin token from the login, so no password is needed.
[<Interface>]
type IResources =
    /// InProgress while the server reloads; Resolved when the server has answered.
    abstract Reload: Deferred<unit>
    abstract ReloadResources: unit -> unit


/// The launch Session as the pages show it, and the actions the UI offers on it.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type ISession =
    abstract Session: SessionMachine.SessionView
    /// Closes the open Session.
    abstract Close: unit -> unit
    /// Presents the same launch again, after the server was unreachable or refused with a retry.
    abstract RetryLaunch: unit -> unit
    /// Continues anonymously, without a Session and without any data from it.
    abstract OpenAnonymously: unit -> unit
    /// Sends the confirmation code and the chosen PIN from the enrolment form.
    abstract SupplyPin: string -> string -> unit
    /// A newer signed plan version than the one the Session has open, if the server reported one.
    abstract NewerPlan: OrderPlanHead option
    /// Opens the signed plan version with this id.
    abstract OpenSignedPlan: string -> unit
    /// Reads the patient data again from the EHR; the plan and the workbench update with them.
    abstract Refresh: unit -> unit
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The signing of the open Session as the dialog shows it, and the actions the dialog offers on it.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type ISigning =
    abstract Signing: SigningMachine.SigningView
    /// The orders that differ from the version last opened or signed, as they were when the signature
    /// was requested; the dialog lists these.
    abstract Differences: (OrderContext * PlanDifferencePolicy.Difference)[]
    /// Requests a signing challenge for the plan as shown.
    abstract Sign: OrderPlan -> unit
    /// Whether the patient was no longer active in the EHR at the challenge; shown before the PIN is asked.
    abstract EhrMovedOn: bool
    /// The identity of the patient being signed for; None when the EHR did not identify the patient.
    abstract SignedFor: PatientIdentity option
    /// Answers the data notice: takes the EHR patient data, or keeps the patient data of the plan.
    abstract TakeEhrData: unit -> unit
    abstract KeepPlanData: unit -> unit
    /// Confirms the signature with the PIN; each confirmation gets a new idempotency key.
    abstract Confirm: string -> unit
    abstract Cancel: unit -> unit
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The pharmacy dialog of the open Session and the actions it offers.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type IPharmacy =
    abstract Pharmacy: PharmacyMachine.PharmacyState
    /// The signed version the button opens the dialog for; the same while the dialog is open. None when the dialog
    /// cannot be opened.
    abstract Version: OrderPlanHead option
    /// Opens the dialog for the signed version.
    abstract Open: OrderPlanHead -> unit
    /// Makes the documents of the set and shows them.
    abstract Choose: PharmacySet -> unit
    /// Shows the document with this index.
    abstract Show: int -> unit
    /// Sends the documents on screen. While the dialog asks for a confirmation, this confirms the second send.
    abstract Send: unit -> unit
    abstract Close: unit -> unit
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The admin authentication state and its commands.
/// Mangled because one object implements this and the other interfaces with a member Deps.
[<Interface; Mangle>]
type IAuthentication =
    abstract IsAuthenticated: bool
    abstract Login: string -> unit
    abstract Logout: unit -> unit
    /// The values the other members read; a memo renders a view again only when one of them changed.
    abstract Deps: obj[]


/// The log files, the log analysis and their commands.
[<Interface>]
type ILogAnalyzer =
    abstract LogFiles: Deferred<LogFileInfo[]>
    abstract LogAnalysisReport: Deferred<string>
    abstract ListLogFiles: unit -> unit
    abstract AnalyzeLogFile: string -> unit


/// The resource files of the server and their commands.
[<Interface>]
type IResourceFiles =
    abstract ResourceFiles: Deferred<Api.ResourceFile[]>
    /// The files of the last upload that are not used or have a warning.
    abstract UploadProblems: AdminMachine.UploadProblem list
    abstract ListResourceFiles: unit -> unit
    /// Uploads each file to the resource file that its name matches.
    abstract UploadFiles: AdminMachine.PickedFile[] -> unit
    /// Removes the upload of this kind. Of two uploads, only the one that waits for the restart is removed.
    abstract RestoreFile: Api.ResourceFileKind -> unit


/// The rows of the emergency list, calculated by the server for the patient data.
[<Interface>]
type IEmergencyList =
    abstract EmergencyList: Deferred<Intervention[]>
    /// Puts the order context of the row with this number, from 1, in the workbench and moves to the
    /// prescribe page. A calculated row has no order context, so nothing happens.
    abstract OnEmergencyListRowChosen: int -> unit
    /// The numbers of the checked rows, from 1.
    abstract EmergencyListChecked: int[]
    /// The numbers of the rows that cannot be checked, from 1: a row whose preparation is not solved.
    abstract EmergencyListUncheckable: int[]
    /// The order contexts of the checked rows; a calculated row has none.
    abstract EmergencyListCheckedContexts: OrderContext[]
    /// Stores the numbers of the checked rows, from 1.
    abstract OnEmergencyListRowsChecked: int[] -> unit
    /// Adds the order contexts of the checked rows to the plan and moves to the plan page.
    abstract OnEmergencyListPrescribe: unit -> unit
    abstract EmergencyListFilter: string[]
    abstract OnEmergencyListFilterChange: string[] -> unit


/// The rows of the continuous medication list, calculated by the server for the patient data.
[<Interface>]
type IContinuousList =
    abstract ContinuousList: Deferred<Intervention[]>
    /// Puts the order context of the row with this number, from 1, in the workbench and moves to the
    /// prescribe page.
    abstract OnContinuousListRowChosen: int -> unit
    /// The numbers of the checked rows, from 1.
    abstract ContinuousListChecked: int[]
    /// The numbers of the rows that cannot be checked, from 1: a row whose preparation is not solved.
    abstract ContinuousListUncheckable: int[]
    /// The order contexts of the checked rows.
    abstract ContinuousListCheckedContexts: OrderContext[]
    /// Stores the numbers of the checked rows, from 1.
    abstract OnContinuousListRowsChecked: int[] -> unit
    /// Adds the order contexts of the checked rows to the plan and moves to the plan page.
    abstract OnContinuousListPrescribe: unit -> unit
    abstract ContinuousListFilter: string[]
    abstract OnContinuousListFilterChange: string[] -> unit
