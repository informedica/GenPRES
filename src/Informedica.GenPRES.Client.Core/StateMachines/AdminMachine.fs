namespace Informedica.GenPRES.Client.Core.StateMachines

/// Handles the admin login on the settings page and the calls that need the admin token: the log file list, a log file
/// analysis, the resource reload, and the listing, the upload and the restore of the resource files. An answer to a
/// login or an upload of an earlier attempt is ignored, and an answer that reports an invalid token logs the user out.
module AdminMachine =

    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api
    open Loads


    /// A file the user picked from disk.
    type PickedFile =
        {
            /// The name of the file on the disk of the user.
            Name: string
            /// The size of the file in bytes.
            SizeBytes: int64
            /// The file object of the browser, which only the App reads.
            Content: obj
        }


    /// What the user must know about a picked file.
    [<RequireQualifiedAccess>]
    type UploadProblem =
        /// The name of the file matches no resource file, or another picked file matches the same resource file.
        | NotMatched of fileName: string
        /// The file is larger than this limit and was not sent.
        | TooLarge of fileName: string * maxBytes: int64
        /// The upload failed or the server refused the file, for this reason.
        | Refused of fileName: string * reason: string
        /// The server stored the file and gave this warning about it.
        | Warned of fileName: string * warning: string


    /// The login state, the token and the state of the admin loads.
    type AdminState =
        {
            /// Whether the server accepted the password.
            IsAuthenticated: bool
            /// The token from the login; empty when not logged in.
            AuthToken: string
            /// Counts logins and logouts, so an answer to a login or an upload of an earlier attempt is ignored.
            LoginAttempt: int
            /// The log files on the server.
            LogFiles: Deferred<LogFileInfo[]>
            /// The analysis of one log file.
            LogAnalysisReport: Deferred<string>
            /// The resource reload, in progress from the request until the server has reloaded.
            Reloading: Deferred<unit>
            /// The resource files; being refreshed from an upload or a restore until the files are listed again.
            ResourceFiles: Deferred<ResourceFile[]>
            /// The number of uploads without an answer.
            Uploading: int
            /// The files of the last upload that are not used or have a warning.
            UploadProblems: UploadProblem list
        }


    /// The answer to an admin call.
    [<RequireQualifiedAccess>]
    type Landing =
        /// The answer to a login, with the attempt it belongs to.
        | Login of attempt: int * Result<AdminResponse, string[]>
        /// The answer to the log listing.
        | LogFiles of Result<AdminResponse, string[]>
        /// The answer to the analysis of a log file.
        | LogAnalysis of Result<AdminResponse, string[]>
        /// The answer to the resource reload.
        | Reload of Result<AdminResponse, string[]>
        /// The answer to the listing of the resource files.
        | ResourceFiles of Result<ResourceFile[], string[]>
        /// The answer to the upload of this file, with the login attempt it was sent under: the warnings about the
        /// stored file, or the errors.
        | Upload of attempt: int * PickedFile * Result<string[], string[]>
        /// The answer to a restore.
        | Restore of Result<unit, string[]>


    /// A message to the admin machine.
    [<RequireQualifiedAccess>]
    type AdminMsg =
        /// The user logs in with this password.
        | Login of password: string
        /// The user logs out.
        | Logout
        /// Requests the log files.
        | ListLogFiles
        /// Requests the analysis of this log file.
        | AnalyzeLogFile of fileName: string
        /// Requests a resource reload.
        | ReloadResources
        /// Requests the resource files.
        | ListResourceFiles
        /// Uploads each file to the resource file that its name matches.
        | UploadFiles of PickedFile[]
        /// Removes the upload of this kind. Of two uploads, only the one that waits for the restart is removed.
        | RestoreFile of ResourceFileKind
        /// The answer to an admin call.
        | Landed of Landing


    /// An effect the App carries out: a server call whose answer returns as a message, or a notice to the
    /// user or the loader.
    [<RequireQualifiedAccess>]
    type AdminEffect =
        /// Asks the server to validate this password, for this attempt.
        | ValidatePassword of attempt: int * password: string
        /// Requests the log files with the token.
        | FetchLogFiles of token: string
        /// Requests the analysis of this log file with the token.
        | FetchLogAnalysis of token: string * fileName: string
        /// Asks the server to reload its resources with the token.
        | Reload of token: string
        /// Requests the resource files with the token.
        | FetchResourceFiles of token: string
        /// Uploads the file as this kind with the token, for this login attempt.
        | Upload of attempt: int * token: string * ResourceFileKind * PickedFile
        /// Asks the server to remove the upload of this kind with the token.
        | Restore of token: string * ResourceFileKind
        /// The server has reloaded its resources.
        | ReloadDone
        /// The user is logged out, by a logout or by an invalid token.
        | LoggedOut
        /// Shows the alert on the snackbar.
        | Alert of Alert.Alert
        /// Reports that a request from this source failed with these errors.
        | RequestFailed of ServerErrorPolicy.ErrorSource * string[]
        /// Reports that a request from this source succeeded.
        | RequestSucceeded of ServerErrorPolicy.ErrorSource


    /// Holds the initial admin state and lists each admin load with the state of the load.
    module AdminState =

        /// The state with no login and no load started.
        let initial =
            {
                IsAuthenticated = false
                AuthToken = ""
                LoginAttempt = 0
                LogFiles = HasNotStartedYet
                LogAnalysisReport = HasNotStartedYet
                Reloading = HasNotStartedYet
                ResourceFiles = HasNotStartedYet
                Uploading = 0
                UploadProblems = []
            }


        /// Lists each load with its load state, without the loaded value.
        let readings (state: AdminState) =
            let reading deferred = deferred |> Deferred.map ignore

            [
                Load.LogFiles, reading state.LogFiles
                Load.LogAnalysis, reading state.LogAnalysisReport
                Load.ResourceFiles, reading state.ResourceFiles
                Load.Reload, reading state.Reloading
            ]


    /// Returns the admin loads that are in progress.
    let out state = state |> AdminState.readings |> outOf


    /// Logs out and clears all loads. The login attempt count goes up, so a late answer to a login or an upload is
    /// ignored.
    let loggedOut (state: AdminState) =
        { AdminState.initial with LoginAttempt = state.LoginAttempt + 1 }, [ AdminEffect.LoggedOut ]


    /// Applies an admin answer to the state, whichever call it answers. A rejected password shows an alert.
    let answered response (state: AdminState) =
        match response with
        | AdminResponse.PasswordValidated(true, token) ->
            { state with
                IsAuthenticated = true
                AuthToken = token
            },
            []
        | AdminResponse.PasswordValidated(false, _) ->
            { state with
                IsAuthenticated = false
                AuthToken = ""
            },
            [ AdminEffect.Alert Alert.Alert.InvalidPassword ]
        | AdminResponse.LogFilesListed files -> { state with LogFiles = Resolved files }, []
        | AdminResponse.LogFileAnalyzed report -> { state with LogAnalysisReport = Resolved report }, []
        // The files are listed again, because the reload has loaded the rules that waited for it.
        | AdminResponse.ResourcesReloaded ->
            { state with
                Reloading = Resolved()
                ResourceFiles = state.ResourceFiles |> Deferred.refresh
            },
            [ AdminEffect.ReloadDone; AdminEffect.FetchResourceFiles state.AuthToken ]


    /// Reports the errors of a call from this source and logs the user out.
    let tokenRefused source errs (state: AdminState) =
        let state, effects = state |> loggedOut
        state, AdminEffect.RequestFailed(source, errs) :: effects


    /// Applies the answer of a call from this source. On success, reports the success and applies the answer with the
    /// function apply. On failure, reports the errors and resets the load; an invalid token logs the user out instead.
    let settle apply source reset result (state: AdminState) =
        match result with
        | Ok response ->
            let state, effects = state |> apply response
            state, AdminEffect.RequestSucceeded source :: effects
        | Error errs ->
            if errs |> Array.contains "Invalid token" then
                state |> tokenRefused source errs
            else
                reset state, [ AdminEffect.RequestFailed(source, errs) ]


    /// Ends the refresh of the resource files and shows the last list again.
    let endRefresh (state: AdminState) =
        { state with
            ResourceFiles =
                match state.ResourceFiles |> Deferred.toOption with
                | Some files -> Resolved files
                | None -> HasNotStartedYet
        }


    /// Pairs each picked file with the kind of the resource file its name matches. Returns the pairs and the files
    /// without a resource file. Of two files for the same resource file, only the first is paired.
    let matchFiles files (picked: PickedFile[]) =
        let pairs, rest =
            picked
            |> Array.fold
                (fun (pairs, rest) file ->
                    match files |> ResourceFilePolicy.tryMatch file.Name with
                    | Some target when pairs |> List.exists (fst >> (=) target.Kind) |> not ->
                        (target.Kind, file) :: pairs, rest
                    | _ -> pairs, file :: rest
                )
                ([], [])

        List.rev pairs, List.rev rest


    /// Sorts the picked files. Returns the files to upload, each with the kind of its resource file, and the problems
    /// of the other files: a file without a match, and a file that is too large.
    let sortPicked files picked =
        let pairs, notMatched = picked |> matchFiles files

        let uploads, tooLarge =
            pairs
            |> List.partition (fun (kind, file) -> file.SizeBytes <= ResourceFileKind.maxBytes kind)

        uploads,
        [
            for file in notMatched do
                UploadProblem.NotMatched file.Name
            for kind, file in tooLarge do
                UploadProblem.TooLarge(file.Name, ResourceFileKind.maxBytes kind)
        ]


    /// Starts the upload of each picked file that matches a resource file and is not too large. The other files are
    /// reported as problems.
    let startUploads picked (state: AdminState) =
        let uploads, problems = picked |> sortPicked (state.ResourceFiles |> Deferred.defaultValue [||])

        { state with
            ResourceFiles =
                if uploads.IsEmpty then
                    state.ResourceFiles
                else
                    state.ResourceFiles |> Deferred.refresh
            Uploading = uploads.Length
            UploadProblems = problems
        },
        uploads
        |> List.map (fun (kind, file) -> AdminEffect.Upload(state.LoginAttempt, state.AuthToken, kind, file))


    /// Applies the answer to the upload of a file. The resource files are listed again after the last answer, also
    /// when an upload failed, because another upload may have succeeded.
    let uploaded file result (state: AdminState) =
        let problems =
            match result with
            | Ok warnings -> [ for warning in warnings -> UploadProblem.Warned(file.Name, warning) ]
            | Error errs -> [ UploadProblem.Refused(file.Name, errs |> String.concat "; ") ]

        let state =
            { state with
                Uploading = state.Uploading - 1
                UploadProblems = state.UploadProblems @ problems
            }

        state,
        [
            if state.Uploading = 0 then
                AdminEffect.FetchResourceFiles state.AuthToken
        ]


    /// Returns the next state and the effects for a message.
    let transition msg (state: AdminState) =
        match msg with
        | AdminMsg.Login password ->
            let attempt = state.LoginAttempt + 1
            { state with LoginAttempt = attempt }, [ AdminEffect.ValidatePassword(attempt, password) ]
        | AdminMsg.Logout -> state |> loggedOut
        // Only one listing runs at a time, so an earlier answer cannot clear the error of a later one.
        // The table shown stays until the answer.
        | AdminMsg.ListLogFiles when isOut state.LogFiles -> state, []
        | AdminMsg.ListLogFiles ->
            { state with LogFiles = state.LogFiles |> Deferred.refresh }, [ AdminEffect.FetchLogFiles state.AuthToken ]
        | AdminMsg.AnalyzeLogFile fileName ->
            { state with LogAnalysisReport = InProgress }, [ AdminEffect.FetchLogAnalysis(state.AuthToken, fileName) ]
        | AdminMsg.ReloadResources -> { state with Reloading = InProgress }, [ AdminEffect.Reload state.AuthToken ]

        // One listing, upload or restore runs at a time, so the list shown always belongs to the last change.
        | AdminMsg.ListResourceFiles
        | AdminMsg.UploadFiles _
        | AdminMsg.RestoreFile _ when isOut state.ResourceFiles -> state, []
        | AdminMsg.ListResourceFiles ->
            { state with ResourceFiles = state.ResourceFiles |> Deferred.refresh },
            [ AdminEffect.FetchResourceFiles state.AuthToken ]
        | AdminMsg.UploadFiles picked -> state |> startUploads picked
        | AdminMsg.RestoreFile kind ->
            { state with
                ResourceFiles = state.ResourceFiles |> Deferred.refresh
                UploadProblems = []
            },
            [ AdminEffect.Restore(state.AuthToken, kind) ]

        // An answer to an earlier attempt is ignored: the user logged out or logged in again since.
        | AdminMsg.Landed(Landing.Login(attempt, _))
        | AdminMsg.Landed(Landing.Upload(attempt, _, _)) when attempt <> state.LoginAttempt -> state, []
        | AdminMsg.Landed(Landing.Login(_, Ok response)) ->
            let state, effects = state |> answered response
            state, AdminEffect.RequestSucceeded ServerErrorPolicy.ErrorSource.Login :: effects
        // A failed login clears the token but keeps the loaded data.
        | AdminMsg.Landed(Landing.Login(_, Error errs)) ->
            { state with
                IsAuthenticated = false
                AuthToken = ""
            },
            [ AdminEffect.RequestFailed(ServerErrorPolicy.ErrorSource.Login, errs) ]
        | AdminMsg.Landed(Landing.LogFiles result) ->
            state
            |> settle
                answered
                ServerErrorPolicy.ErrorSource.LogFiles
                (fun s -> { s with LogFiles = HasNotStartedYet })
                result
        | AdminMsg.Landed(Landing.LogAnalysis result) ->
            state
            |> settle
                answered
                ServerErrorPolicy.ErrorSource.LogAnalysis
                (fun s -> { s with LogAnalysisReport = HasNotStartedYet })
                result
        | AdminMsg.Landed(Landing.Reload result) ->
            state
            |> settle
                answered
                ServerErrorPolicy.ErrorSource.Reload
                (fun s -> { s with Reloading = HasNotStartedYet })
                result
        | AdminMsg.Landed(Landing.ResourceFiles result) ->
            state
            |> settle
                (fun files s -> { s with ResourceFiles = Resolved files }, [])
                ServerErrorPolicy.ErrorSource.ResourceFiles
                endRefresh
                result
        // The files stay in refresh until they are listed again.
        | AdminMsg.Landed(Landing.Restore result) ->
            state
            |> settle
                (fun () s -> s, [ AdminEffect.FetchResourceFiles s.AuthToken ])
                ServerErrorPolicy.ErrorSource.ResourceFiles
                endRefresh
                result
        | AdminMsg.Landed(Landing.Upload(_, _, Error errs)) when errs |> Array.contains "Invalid token" ->
            state |> tokenRefused ServerErrorPolicy.ErrorSource.ResourceFiles errs
        | AdminMsg.Landed(Landing.Upload(_, file, result)) -> state |> uploaded file result
