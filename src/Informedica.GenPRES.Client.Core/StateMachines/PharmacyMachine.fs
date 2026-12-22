namespace Informedica.GenPRES.Client.Core.StateMachines

/// Tracks the pharmacy dialog: the chosen set of documents, the preview and the send, one request at a time. The App
/// carries out the effects and adds the session token to each call.
///
/// The server decides whether a send needs a confirmation: it refuses a set that was sent before, and the dialog then
/// asks the user. An answer is used only for the request it names.
module PharmacyMachine =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api


    /// The documents of a set as the dialog shows them.
    type PharmacyDocuments =
        {
            Set: PharmacySet
            Files: PharmacyPdf[]
            /// The index in Files of the document on screen.
            Shown: int
            /// The sends of the version before the documents were made, of both sets.
            Earlier: PharmacySendRecord[]
        }


    /// How far the documents on screen are sent.
    [<RequireQualifiedAccess>]
    type PharmacySending =
        | NotSent
        /// The send with this request id is under way.
        | Sending of request: string
        /// The set was sent before; the user has to confirm a second send.
        | AskingConfirmation of earlier: PharmacySendRecord[]
        | Sent
        | Refused of PharmacyRefusal
        /// The answer was lost, so it is not known whether the documents were sent.
        | OutcomeUnknown


    /// What the open dialog shows.
    [<RequireQualifiedAccess>]
    type PharmacyPhase =
        /// No set is chosen.
        | Choosing
        /// The preview of the set with this request id is under way.
        | Making of PharmacySet * request: string
        /// The server refused the preview of the set.
        | NotMade of PharmacySet * PharmacyRefusal
        /// The request for the preview of the set failed.
        | MakingFailed of PharmacySet
        | Made of PharmacyDocuments * PharmacySending


    /// The state of the pharmacy dialog.
    [<RequireQualifiedAccess>]
    type PharmacyState =
        | Closed
        /// The dialog is open for this signed version.
        | Open of OrderPlanHead * PharmacyPhase
        /// The session ended during the send with this request id. The dialog is closed; the user is told the outcome
        /// when the answer arrives.
        | SendingAfterSessionEnd of request: string


    /// What moves the pharmacy machine.
    [<RequireQualifiedAccess>]
    type PharmacyMsg =
        /// Open the dialog for this signed version.
        | Open of OrderPlanHead
        /// Make the documents of the set, under a request id the caller made.
        | Choose of PharmacySet * request: string
        /// Show the document with this index.
        | Show of index: int
        /// Send the documents on screen, under a request id the caller made. While the dialog asks for a
        /// confirmation, this confirms the second send.
        | Send of request: string
        | Close
        /// The answer to the request with this id; Error is a failed request.
        | Answered of request: string * Result<PharmacyResponse, string>
        /// The session is no longer open.
        | SessionEnded


    /// What the App carries out for the pharmacy machine.
    [<RequireQualifiedAccess>]
    type PharmacyEffect =
        /// Ask the server for the documents of the set, with the token of the session.
        | CallPreview of versionId: string * PharmacySet * request: string
        /// Ask the server to send the documents of the set, with the token of the session.
        | CallSend of versionId: string * PharmacySet * confirmed: bool * request: string
        /// Tell the user how a send ended after the session ended.
        | TellOutcome of PharmacySending
        /// Log why a request failed.
        | LogError of reason: string


    /// Holds the transition of the pharmacy machine.
    module PharmacyState =

        /// Returns what the dialog shows after the answer to the preview of the set. Sent is not a valid answer to a
        /// preview and counts as a failed request.
        let previewAnswered set (answer: Result<PharmacyResponse, string>) =
            match answer with
            | Ok(PharmacyResponse.Preview(files, earlier)) ->
                PharmacyPhase.Made(
                    {
                        Set = set
                        Files = files
                        Shown = 0
                        Earlier = earlier
                    },
                    PharmacySending.NotSent
                )
            | Ok(PharmacyResponse.Refused refusal) -> PharmacyPhase.NotMade(set, refusal)
            | Ok PharmacyResponse.Sent
            | Error _ -> PharmacyPhase.MakingFailed set


        /// Returns how a send ended. Preview is not a valid answer to a send and leaves the outcome unknown.
        let sendAnswered (answer: Result<PharmacyResponse, string>) =
            match answer with
            | Ok PharmacyResponse.Sent -> PharmacySending.Sent
            | Ok(PharmacyResponse.Refused(PharmacyRefusal.AlreadySent earlier)) ->
                PharmacySending.AskingConfirmation earlier
            | Ok(PharmacyResponse.Refused refusal) -> PharmacySending.Refused refusal
            | Ok(PharmacyResponse.Preview _)
            | Error _ -> PharmacySending.OutcomeUnknown


        /// Returns the effect that logs a failed request, and no effect for an answer of the server.
        let logged (answer: Result<PharmacyResponse, string>) =
            match answer with
            | Ok _ -> []
            | Error reason -> [ PharmacyEffect.LogError reason ]


        /// Returns the next state and the effects for a message.
        let transition msg state =
            match msg, state with
            | PharmacyMsg.Open head, PharmacyState.Closed -> PharmacyState.Open(head, PharmacyPhase.Choosing), []
            | PharmacyMsg.Open _, _ -> state, []

            | PharmacyMsg.Show index, PharmacyState.Open(head, PharmacyPhase.Made(documents, sending)) when
                index >= 0 && index < documents.Files.Length
                ->
                PharmacyState.Open(head, PharmacyPhase.Made({ documents with Shown = index }, sending)), []
            | PharmacyMsg.Show _, _ -> state, []

            // During a send no other set is chosen, nothing else is sent and the dialog stays open, so that the user
            // sees the outcome.
            | PharmacyMsg.Choose _, PharmacyState.Open(_, PharmacyPhase.Made(_, PharmacySending.Sending _))
            | PharmacyMsg.Send _, PharmacyState.Open(_, PharmacyPhase.Made(_, PharmacySending.Sending _))
            | PharmacyMsg.Close, PharmacyState.Open(_, PharmacyPhase.Made(_, PharmacySending.Sending _)) -> state, []

            // Another set can be chosen while the documents of a set are made; the earlier answer is then ignored.
            | PharmacyMsg.Choose(set, request), PharmacyState.Open(head, _) ->
                PharmacyState.Open(head, PharmacyPhase.Making(set, request)),
                [ PharmacyEffect.CallPreview(head.Id, set, request) ]
            | PharmacyMsg.Choose _, _ -> state, []

            // Documents that were sent are sent again only after the set is chosen again, which shows the new send.
            | PharmacyMsg.Send _, PharmacyState.Open(_, PharmacyPhase.Made(_, PharmacySending.Sent)) -> state, []
            | PharmacyMsg.Send request, PharmacyState.Open(head, PharmacyPhase.Made(documents, sending)) ->
                // Only the answer to the question confirms a second send. After a lost answer the server is asked
                // without a confirmation, so that it refuses when the lost send did arrive.
                let confirmed =
                    match sending with
                    | PharmacySending.AskingConfirmation _ -> true
                    | _ -> false

                PharmacyState.Open(head, PharmacyPhase.Made(documents, PharmacySending.Sending request)),
                [ PharmacyEffect.CallSend(head.Id, documents.Set, confirmed, request) ]
            | PharmacyMsg.Send _, _ -> state, []

            | PharmacyMsg.Close, PharmacyState.Open _ -> PharmacyState.Closed, []
            | PharmacyMsg.Close, _ -> state, []

            | PharmacyMsg.Answered(answered, answer), PharmacyState.Open(head, PharmacyPhase.Making(set, request)) when
                answered = request
                ->
                PharmacyState.Open(head, answer |> previewAnswered set), logged answer
            | PharmacyMsg.Answered(answered, answer),
              PharmacyState.Open(head, PharmacyPhase.Made(documents, PharmacySending.Sending request)) when
                answered = request
                ->
                PharmacyState.Open(head, PharmacyPhase.Made(documents, sendAnswered answer)), logged answer
            | PharmacyMsg.Answered(answered, answer), PharmacyState.SendingAfterSessionEnd request when
                answered = request
                ->
                let outcome =
                    match sendAnswered answer with
                    // The dialog is closed, so there is no question to answer.
                    | PharmacySending.AskingConfirmation earlier ->
                        PharmacySending.Refused(PharmacyRefusal.AlreadySent earlier)
                    | outcome -> outcome

                PharmacyState.Closed, PharmacyEffect.TellOutcome outcome :: logged answer
            | PharmacyMsg.Answered _, _ -> state, []

            | PharmacyMsg.SessionEnded, PharmacyState.Open(_, PharmacyPhase.Made(_, PharmacySending.Sending request)) ->
                PharmacyState.SendingAfterSessionEnd request, []
            | PharmacyMsg.SessionEnded, PharmacyState.SendingAfterSessionEnd _ -> state, []
            | PharmacyMsg.SessionEnded, _ -> PharmacyState.Closed, []
