namespace Informedica.GenPRES.Client.Core.MachinePolicies

/// Decides what the pharmacy dialog says and offers, with texts that the caller translates.
module PharmacyPolicy =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api
    open SessionMachine
    open PharmacyMachine


    /// The English of the pharmacy terms, used when the sheet has no row for a term or has not loaded. Any other term
    /// shows the English of the session terms.
    let english term =
        match term with
        | Terms.``Pharmacy Open`` -> "Pharmacy"
        | Terms.``Pharmacy Title`` -> "Send to the pharmacy: version {0}, signed by {1}"
        | Terms.``Pharmacy Unsigned Changes`` ->
            "The order plan has changes that are not signed. Only signed version {0} is sent. Sign the changes first to send them."
        | Terms.``Pharmacy Set Nicu`` -> "NICU: Werkbrief and VTGM"
        | Terms.``Pharmacy Set Picu`` -> "PICU: TPN letter"
        | Terms.``Pharmacy Choose`` -> "Choose the documents to show."
        | Terms.``Pharmacy Making`` -> "The documents are being made."
        | Terms.``Pharmacy Preview Failed`` -> "The documents could not be made. Try again."
        | Terms.``Pharmacy Sending`` -> "The documents are being sent."
        | Terms.``Pharmacy Sent`` -> "The documents were sent to the pharmacy."
        | Terms.``Pharmacy Send Failed`` ->
            "It is not known whether the documents were sent. Send them again: if they were sent before, you are asked to confirm first."
        | Terms.``Pharmacy Outcome Unknown`` ->
            "The session has ended. It is not known whether the documents were sent to the pharmacy. Open the patient again and send them again: if they were sent before, you are asked to confirm first."
        | Terms.``Pharmacy Send`` -> "Send"
        | Terms.``Pharmacy Send Again`` -> "Send again"
        | Terms.``Pharmacy Send Again Question`` -> "Send them again?"
        | Terms.``Pharmacy Earlier Sends`` -> "Sent before for this version"
        | Terms.``Pharmacy Earlier Send`` -> "{0}, sent by {1} on {2}"
        | Terms.``Pharmacy Refusal Not Loaded`` -> "The rules and the products are not loaded yet. Try again later."
        | Terms.``Pharmacy Refusal No Signed Version`` ->
            "The session has ended, or it has no signed version that can be sent."
        | Terms.``Pharmacy Refusal Not Shown Version`` ->
            "The session now has another signed version open. Close this window and open it again."
        | Terms.``Pharmacy Refusal No Patient Identity`` ->
            "The signed version has no name and birth date of the patient."
        | Terms.``Pharmacy Refusal No Weight`` -> "The patient has no weight."
        | Terms.``Pharmacy Refusal No Orders`` -> "The signed version has no orders for these documents."
        | Terms.``Pharmacy Refusal Incomplete Orders`` -> "These orders are not complete: {0}."
        | Terms.``Pharmacy Refusal Missing Value`` -> "The order {0} has no single value for: {1}."
        | Terms.``Pharmacy Refusal Already Sent`` -> "These documents were sent before: {0}."
        | Terms.``Pharmacy Refusal Not Sent`` -> "The documents were not sent: {0}"
        | Terms.``Pharmacy Value Component`` -> "component"
        | Terms.``Pharmacy Value Substance`` -> "substance"
        | Terms.``Pharmacy Value Volume`` -> "volume"
        | Terms.``Pharmacy Value Rate`` -> "rate"
        | Terms.``Pharmacy Value Volume Per Day`` -> "volume per day"
        | Terms.``Pharmacy Value Product Volume`` -> "volume of the product"
        | Terms.``Pharmacy Value Component Volume`` -> "volume of a component"
        | Terms.``Pharmacy Value Substance Quantity`` -> "quantity of the substance"
        | Terms.``Pharmacy Value Product Concentration`` -> "strength of the product"
        | Terms.``Pharmacy Value Dose`` -> "dose"
        | _ -> SessionGatePolicy.english term


    /// Returns the term that names a set of documents.
    let setTerm set =
        match set with
        | PharmacySet.Nicu -> Terms.``Pharmacy Set Nicu``
        | PharmacySet.Picu -> Terms.``Pharmacy Set Picu``


    /// Returns the term that names a value of an order.
    let valueTerm value =
        match value with
        | PharmacyValue.Component -> Terms.``Pharmacy Value Component``
        | PharmacyValue.Substance -> Terms.``Pharmacy Value Substance``
        | PharmacyValue.Volume -> Terms.``Pharmacy Value Volume``
        | PharmacyValue.Rate -> Terms.``Pharmacy Value Rate``
        | PharmacyValue.VolumePerDay -> Terms.``Pharmacy Value Volume Per Day``
        | PharmacyValue.ProductVolume -> Terms.``Pharmacy Value Product Volume``
        | PharmacyValue.ComponentVolume -> Terms.``Pharmacy Value Component Volume``
        | PharmacyValue.SubstanceQuantity -> Terms.``Pharmacy Value Substance Quantity``
        | PharmacyValue.ProductConcentration -> Terms.``Pharmacy Value Product Concentration``
        | PharmacyValue.Dose -> Terms.``Pharmacy Value Dose``


    /// The line for an earlier send: the documents, the sender and the local date and time.
    let earlierSend (tr: Terms -> string) (send: PharmacySendRecord) =
        tr Terms.``Pharmacy Earlier Send``
        |> TermText.fill [ send.Set |> setTerm |> tr; send.SentBy; send.SentAt |> TextFormat.dateTime ]


    /// The sentence for a refusal, with its orders, values and earlier sends filled in.
    let refusalSentence (tr: Terms -> string) refusal =
        match refusal with
        | PharmacyRefusal.NotLoaded -> tr Terms.``Pharmacy Refusal Not Loaded``
        | PharmacyRefusal.InactiveTab -> tr Terms.``Session Ending Inactive Tab``
        | PharmacyRefusal.NoSignedVersion -> tr Terms.``Pharmacy Refusal No Signed Version``
        | PharmacyRefusal.NotTheShownVersion -> tr Terms.``Pharmacy Refusal Not Shown Version``
        | PharmacyRefusal.NoPatientIdentity -> tr Terms.``Pharmacy Refusal No Patient Identity``
        | PharmacyRefusal.NoWeight -> tr Terms.``Pharmacy Refusal No Weight``
        | PharmacyRefusal.NoOrders -> tr Terms.``Pharmacy Refusal No Orders``
        | PharmacyRefusal.IncompleteOrders generics ->
            tr Terms.``Pharmacy Refusal Incomplete Orders``
            |> TermText.fill [ generics |> String.concat ", " ]
        | PharmacyRefusal.MissingValue(generic, value) ->
            tr Terms.``Pharmacy Refusal Missing Value``
            |> TermText.fill [ generic; value |> valueTerm |> tr ]
        | PharmacyRefusal.AlreadySent earlier ->
            tr Terms.``Pharmacy Refusal Already Sent``
            |> TermText.fill [ earlier |> Array.map (earlierSend tr) |> String.concat "; " ]
        | PharmacyRefusal.NotSent reason -> tr Terms.``Pharmacy Refusal Not Sent`` |> TermText.fill [ reason ]


    /// The title of the dialog: the number and the signer of the version.
    let title (tr: Terms -> string) (head: OrderPlanHead) =
        tr Terms.``Pharmacy Title``
        |> TermText.fill [ string head.No; head.By.DisplayName ]


    /// The warning that only the signed version is sent; None when the order plan has no unsigned changes.
    let unsignedChanges (tr: Terms -> string) differences (head: OrderPlanHead) =
        if differences |> Array.isEmpty then
            None
        else
            tr Terms.``Pharmacy Unsigned Changes``
            |> TermText.fill [ string head.No ]
            |> Some


    /// A sentence of the dialog and how serious it is.
    [<RequireQualifiedAccess>]
    type Status =
        | Info of string
        | Success of string
        | Warning of string
        | Error of string


    /// Returns what the dialog says about the send of the documents on screen; None before they are sent.
    let sendingStatus (tr: Terms -> string) sending =
        match sending with
        | PharmacySending.NotSent -> None
        | PharmacySending.Sending _ -> tr Terms.``Pharmacy Sending`` |> Status.Info |> Some
        | PharmacySending.AskingConfirmation earlier ->
            [
                PharmacyRefusal.AlreadySent earlier |> refusalSentence tr
                tr Terms.``Pharmacy Send Again Question``
            ]
            |> TermText.sentences
            |> Status.Warning
            |> Some
        | PharmacySending.Sent -> tr Terms.``Pharmacy Sent`` |> Status.Success |> Some
        | PharmacySending.Refused refusal -> refusal |> refusalSentence tr |> Status.Error |> Some
        | PharmacySending.OutcomeUnknown -> tr Terms.``Pharmacy Send Failed`` |> Status.Error |> Some


    /// Returns what the dialog says; None when the documents are on screen and not sent.
    let status (tr: Terms -> string) phase =
        match phase with
        | PharmacyPhase.Choosing -> tr Terms.``Pharmacy Choose`` |> Status.Info |> Some
        | PharmacyPhase.Making _ -> tr Terms.``Pharmacy Making`` |> Status.Info |> Some
        | PharmacyPhase.NotMade(_, refusal) -> refusal |> refusalSentence tr |> Status.Error |> Some
        | PharmacyPhase.MakingFailed _ -> tr Terms.``Pharmacy Preview Failed`` |> Status.Error |> Some
        | PharmacyPhase.Made(_, sending) -> sending |> sendingStatus tr


    /// Returns the set that is chosen; None before a choice.
    let chosenSet phase =
        match phase with
        | PharmacyPhase.Choosing -> None
        | PharmacyPhase.Making(set, _)
        | PharmacyPhase.NotMade(set, _)
        | PharmacyPhase.MakingFailed set -> Some set
        | PharmacyPhase.Made(documents, _) -> Some documents.Set


    /// Whether a send is under way. No other set can be chosen then, and the dialog cannot be closed.
    let isSending phase =
        match phase with
        | PharmacyPhase.Made(_, PharmacySending.Sending _) -> true
        | _ -> false


    /// Returns the term of the send button when the documents can be sent, and None when they cannot.
    let sendTerm phase =
        match phase with
        | PharmacyPhase.Made(_, PharmacySending.AskingConfirmation _) -> Some Terms.``Pharmacy Send Again``
        | PharmacyPhase.Made(_, PharmacySending.NotSent)
        | PharmacyPhase.Made(_, PharmacySending.Refused _)
        | PharmacyPhase.Made(_, PharmacySending.OutcomeUnknown) -> Some Terms.``Pharmacy Send``
        | _ -> None


    /// Returns the signed version the pharmacy button opens the dialog for: the version of the open session. It stays
    /// the same while the dialog is open. None without a session or a signed version, and while a send of an ended
    /// session is under way.
    let versionToOpen session state =
        match session, state with
        | SessionView.Open _, PharmacyState.SendingAfterSessionEnd _ -> None
        | SessionView.Open opened, _ -> opened.Head |> Option.map _.Head
        | _ -> None


    /// Returns the notice for the session that an answer carries: another tab has the session. None for any other
    /// answer.
    let notice (answer: Result<PharmacyResponse, string>) =
        match answer with
        | Ok(PharmacyResponse.Refused PharmacyRefusal.InactiveTab) -> Some(RecordNotice.Ended SessionEnding.InactiveTab)
        | _ -> None
