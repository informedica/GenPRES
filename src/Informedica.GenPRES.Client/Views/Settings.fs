namespace Views


/// Shows the settings page: a button that reloads the resources, the resource files with their uploads, the list of log
/// files and the analysis report of a chosen log file.
module Settings =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines.AdminMachine

    open Browser.Types
    open Fable.Core
    open Feliz
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api
    open type System.Math


    /// Formats a file size in B, KB or MB as a number in the language lang, KB and MB with at most one decimal.
    let private formatSize lang (bytes: int64) =
        let oneDecimal (size: decimal) = Round(size, 1) |> NumberText.ofDecimal lang -1

        if bytes < 1024L then
            $"%s{decimal bytes |> NumberText.ofDecimal lang -1} B"
        elif bytes < 1024L * 1024L then
            $"%s{decimal bytes / 1024m |> oneDecimal} KB"
        else
            $"%s{decimal bytes / (1024m * 1024m) |> oneDecimal} MB"


    /// A change of the resource files that waits for the confirmation of the admin.
    [<RequireQualifiedAccess>]
    type FileChange =
        /// Upload the picked files.
        | Upload of PickedFile[]
        /// Remove the upload of this resource file.
        | Restore of ResourceFile


    /// Shows the resource files, a button that uploads files from disk, and a button per file that removes its upload.
    /// An upload and a removal ask for a confirmation first. The upload button is disabled when no files are listed, the
    /// remove button when there is no upload to remove.
    [<JSX.Component>]
    let ResourceFiles (props: {| appEnv: obj |}) =
        let env = AppEnv.asEnv<AppEnv.IResourceFiles> props.appEnv
        let auth = AppEnv.asEnv<AppEnv.IAuthentication> props.appEnv
        let localizationTerms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization
        let getTerm = Global.getLocalizedTerm localizationTerms lang

        let inputRef = React.useRef<HTMLInputElement option> None
        let change, setChange = React.useState<FileChange option> None

        React.useEffect (
            fun () ->
                if auth.IsAuthenticated then
                    env.ListResourceFiles()
            , [||]
        )

        let titleText = Terms.``Settings Resource Files`` |> getTerm "Resource files"
        let uploadText = Terms.``Settings Upload Files`` |> getTerm "Upload files"
        let resourceHeading = Terms.``Settings Resource`` |> getTerm "Resource"
        let fileNameHeading = Terms.``Settings File Name`` |> getTerm "File Name"
        let fileHeading = Terms.``Settings File`` |> getTerm "File"
        let restartHeading = Terms.``Settings After Restart`` |> getTerm "After a restart"
        let originalText = Terms.``Settings Original File`` |> getTerm "Original file"
        let uploadedText = Terms.``Settings Uploaded File`` |> getTerm "Uploaded {0}, {1}"
        let noFileText = Terms.``Settings No File`` |> getTerm "No file"
        let removeText = Terms.``Settings Remove Upload`` |> getTerm "Remove the uploaded file"

        let noOriginalText =
            Terms.``Settings No Original File``
            |> getTerm "There is no original file on the server."

        let afterReloadText =
            Terms.``Settings After Reload``
            |> getTerm "{0}. Not in use yet: click Reload resources"

        let rulesAfterRestartText =
            Terms.``Settings Rules After Restart``
            |> getTerm "{0}. Not in use yet: restart the server"

        let noteText =
            Terms.``Settings Resource Files Note``
            |> getTerm
                "An uploaded rules workbook is used after Reload resources, the localization and the help settings after the page is reloaded, and the G-Standaard files after a restart of the server."

        let notMatchedText =
            Terms.``Settings File Not Matched``
            |> getTerm "{0}: no resource file with this name and extension, or picked twice"

        let tooLargeText =
            Terms.``Settings File Too Large``
            |> getTerm "{0}: not uploaded. The file is larger than {1}"

        let refusedText = Terms.``Settings File Refused`` |> getTerm "{0}: not uploaded. {1}"
        let warningText = Terms.``Settings File Warning`` |> getTerm "{0}: uploaded. {1}"

        let files = env.ResourceFiles |> Deferred.defaultValue [||]

        let nameOf kind =
            let term = ResourceFileText.term kind
            term |> getTerm (ResourceFileText.english term)

        let describe upload =
            uploadedText
            |> TermText.fill [ upload.UploadedAt; formatSize lang upload.SizeBytes ]

        let handleUploadClick = fun _ -> inputRef.current |> Option.iter _.click()

        let handlePicked (e: Event) =
            let input: HTMLInputElement = unbox e.target

            let picked =
                [|
                    for i in 0 .. input.files.length - 1 do
                        let file = input.files[i]

                        {
                            Name = file.name
                            SizeBytes = int64 file.size
                            Content = file
                        }
                |]

            // Without this, picking the same file again raises no event.
            input.value <- ""

            match picked |> sortPicked files |> fst with
            // Nothing is uploaded, so there is nothing to confirm. The page shows the problems.
            | [] -> env.UploadFiles picked
            | _ -> FileChange.Upload picked |> Some |> setChange

        let rows =
            files
            |> Array.map (fun file ->
                let nameText = nameOf file.Kind

                let withoutUploadText =
                    match file.Original with
                    | ResourceFileOriginal.Available -> originalText
                    | ResourceFileOriginal.Missing -> noFileText

                let fileText = file.Uploaded |> Option.map describe |> Option.defaultValue withoutUploadText

                let useText, useColor =
                    match file.Use with
                    | ResourceFileUse.InUse -> fileText, "text.primary"
                    | ResourceFileUse.AfterReload -> afterReloadText |> TermText.fill [ fileText ], "warning.main"
                    | ResourceFileUse.AfterRestart ->
                        rulesAfterRestartText |> TermText.fill [ fileText ], "warning.main"

                let restartText =
                    match file.Pending with
                    | None -> ""
                    | Some(PendingFile.Replace upload) -> describe upload
                    | Some PendingFile.Restore -> withoutUploadText

                let restoreDisabled = file |> ResourceFilePolicy.canRestore |> not
                let handleRestore = fun _ -> FileChange.Restore file |> Some |> setChange
                let restoreLabel = $"%s{removeText}: %s{nameText}"

                JSX.jsx
                    $"""
                    <TableRow key={file.FileName}>
                        <TableCell>{nameText}</TableCell>
                        <TableCell>{file.FileName}</TableCell>
                        <TableCell sx={ {| color = useColor |} }>{useText}</TableCell>
                        <TableCell>{restartText}</TableCell>
                        <TableCell align="right">
                            <IconButton
                                size="small"
                                title={removeText}
                                aria-label={restoreLabel}
                                disabled={restoreDisabled}
                                onClick={handleRestore}>
                                {Mui.Icons.Restore}
                            </IconButton>
                        </TableCell>
                    </TableRow>
                    """
            )

        let confirmDialog =
            let dialog title text run =
                let onConfirm () =
                    setChange None
                    run ()

                Components.ConfirmDialog.View
                    {|
                        isOpen = true
                        title = title
                        text = text
                        confirmLabel = Terms.Confirm |> getTerm "Confirm"
                        cancelLabel = Terms.Cancel |> getTerm "Cancel"
                        onConfirm = onConfirm
                        onCancel = fun () -> setChange None
                    |}

            match change with
            | None -> null
            | Some(FileChange.Upload picked) ->
                let names =
                    picked
                    |> sortPicked files
                    |> fst
                    |> List.map (fun (kind, file) -> $"%s{nameOf kind} (%s{file.Name})")
                    |> String.concat ", "

                let text =
                    Terms.``Settings Upload Confirm``
                    |> getTerm
                        "These files replace the files the server uses, for all users: {0}. Do you want to continue?"
                    |> TermText.fill [ names ]

                dialog uploadText text (fun () -> env.UploadFiles picked)
            | Some(FileChange.Restore file) ->
                let confirmText =
                    Terms.``Settings Restore Confirm``
                    |> getTerm "The uploaded file is removed, for all users: {0}. Do you want to continue?"
                    |> TermText.fill [ nameOf file.Kind ]

                let text =
                    match file.Original with
                    | ResourceFileOriginal.Available -> confirmText
                    | ResourceFileOriginal.Missing -> TermText.sentences [ noOriginalText; confirmText ]

                dialog removeText text (fun () -> env.RestoreFile file.Kind)

        let problems =
            env.UploadProblems
            |> List.map (fun problem ->
                let kind, message =
                    match problem with
                    | UploadProblem.NotMatched name ->
                        Components.Notice.Kind.Error, notMatchedText |> TermText.fill [ name ]
                    | UploadProblem.TooLarge(name, maxBytes) ->
                        Components.Notice.Kind.Error, tooLargeText |> TermText.fill [ name; formatSize lang maxBytes ]
                    | UploadProblem.Refused(name, reason) ->
                        Components.Notice.Kind.Error, refusedText |> TermText.fill [ name; reason ]
                    | UploadProblem.Warned(name, warning) ->
                        Components.Notice.Kind.Warning, warningText |> TermText.fill [ name; warning ]

                "problem",
                Components.Notice.View
                    {|
                        kind = kind
                        title = None
                        message = message
                        action = None
                        onClose = None
                    |}
            )
            |> List.toArray

        let headerSx =
            {|
                display = "flex"
                alignItems = "center"
                gap = 2
                mb = 1
            |}

        let uploadDisabled = files |> Array.isEmpty
        let hiddenStyle = {| display = "none" |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Button from '@mui/material/Button';
        import Stack from '@mui/material/Stack';
        import Typography from '@mui/material/Typography';
        import Table from '@mui/material/Table';
        import TableBody from '@mui/material/TableBody';
        import TableCell from '@mui/material/TableCell';
        import TableContainer from '@mui/material/TableContainer';
        import TableHead from '@mui/material/TableHead';
        import TableRow from '@mui/material/TableRow';
        import Paper from '@mui/material/Paper';
        import IconButton from '@mui/material/IconButton';

        <Box sx={ {| mb = 3 |} }>
            <Box sx={headerSx}>
                <Typography variant="subtitle1">{titleText}</Typography>
                <Button
                    variant="outlined"
                    size="small"
                    disabled={uploadDisabled}
                    startIcon={Mui.Icons.UploadFile}
                    onClick={handleUploadClick}>
                    {uploadText}
                </Button>
                <input
                    ref={inputRef}
                    type="file"
                    multiple={true}
                    accept=".xlsx,.tsv,.json,.cache,.demo"
                    style={hiddenStyle}
                    onChange={handlePicked} />
            </Box>
            <Typography variant="body2" color="text.secondary" sx={ {| mb = 1 |} }>{noteText}</Typography>
            <Stack spacing={1} sx={ {| mb = 1 |} }>
                {problems |> withKey}
            </Stack>
            {confirmDialog}
            <TableContainer component={{Paper}} data-testid="resource-files">
                <Table size="small">
                    <TableHead>
                        <TableRow>
                            <TableCell>{resourceHeading}</TableCell>
                            <TableCell>{fileNameHeading}</TableCell>
                            <TableCell>{fileHeading}</TableCell>
                            <TableCell>{restartHeading}</TableCell>
                            <TableCell />
                        </TableRow>
                    </TableHead>
                    <TableBody>
                        {rows}
                    </TableBody>
                </Table>
            </TableContainer>
        </Box>
        """


    [<JSX.Component>]
    let View (props: {| appEnv: obj |}) =
        let resources = AppEnv.asEnv<AppEnv.IResources> props.appEnv

        let logAnalyzer = (AppEnv.asEnv<AppEnv.ILogAnalyzer> props.appEnv)
        let auth = (AppEnv.asEnv<AppEnv.IAuthentication> props.appEnv)

        let localizationTerms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization

        let getTerm = Global.getLocalizedTerm localizationTerms lang

        let logFilesText = Terms.``Settings Log Files`` |> getTerm "Log Files"
        let fileNameHeading = Terms.``Settings File Name`` |> getTerm "File Name"
        let sizeHeading = Terms.``Settings Size`` |> getTerm "Size"
        let lastModifiedHeading = Terms.``Settings Last Modified`` |> getTerm "Last Modified"
        let refreshText = Terms.``Settings Refresh`` |> getTerm "Refresh"
        let noLogFilesText = Terms.``Settings No Log Files`` |> getTerm "No log files found."
        let reportTitleText = Terms.``Settings Log Analysis Report`` |> getTerm "Log Analysis Report"
        let noReportText = Terms.``Settings No Report`` |> getTerm "No report available."
        let closeText = Terms.Close |> getTerm "Close"
        let analyzingText = Terms.``Settings Analyzing Log File`` |> getTerm "Analyzing log file..."

        let refreshIcon = Mui.Icons.RefreshIcon

        // Log analyzer local state
        let reportDialogOpen, setReportDialogOpen = React.useState false

        let isLoading =
            match resources.Reload with
            | InProgress -> true
            | _ -> false

        // Load log files on mount only when authenticated
        React.useEffect (
            fun () ->
                if auth.IsAuthenticated then
                    logAnalyzer.ListLogFiles()
            , [||]
        )

        // When analysis report resolves, open the report dialog
        React.useEffect (
            fun () ->
                match logAnalyzer.LogAnalysisReport with
                | Resolved _ -> setReportDialogOpen true
                | _ -> ()
            , [| box logAnalyzer.LogAnalysisReport |]
        )

        let backdrop =
            Components.Progress.backdrop
                isLoading
                (Terms.``Settings Reloading Resources`` |> getTerm "Reloading resources...")

        // The page is reached only after sign-in, so the reload sends the admin token instead of a password.
        let handleReload = fun _ -> resources.ReloadResources()

        let handleRefreshLogs = fun _ -> logAnalyzer.ListLogFiles()

        let handleFileClick (fileName: string) = fun _ -> logAnalyzer.AnalyzeLogFile fileName

        let handleReportClose = fun _ -> setReportDialogOpen false

        let isAnalyzing =
            match logAnalyzer.LogAnalysisReport with
            | InProgress -> true
            | _ -> false

        let analysisBackdrop = Components.Progress.backdrop isAnalyzing analyzingText

        let centeringSx =
            {|
                display = "flex"
                justifyContent = "center"
                p = 4
            |}

        // While the files are listed again, the table stays and a progress indicator shows above it.
        let refreshing =
            match logAnalyzer.LogFiles with
            | Refreshing _ -> Components.Progress.circular
            | _ -> null

        // Log file table content
        let logFileTable =
            match logAnalyzer.LogFiles with
            | InProgress ->
                JSX.jsx
                    $"""
                    <Box sx={centeringSx}>
                        <CircularProgress />
                    </Box>
                    """
            | Resolved files
            | Refreshing files when files.Length = 0 ->
                JSX.jsx
                    $"""
                    <>
                    {refreshing}
                    <Typography variant="body2" sx={ {| p = 2 |} }>{noLogFilesText}</Typography>
                    </>
                    """
            | Resolved files
            | Refreshing files ->
                let rows =
                    files
                    |> Array.map (fun f ->
                        let onClick = handleFileClick f.FileName
                        let sizeText = formatSize lang f.SizeBytes

                        JSX.jsx
                            $"""
                            <TableRow
                                key={f.FileName}
                                hover={true}
                                onClick={onClick}
                                sx={ {| cursor = "pointer" |} }>
                                <TableCell>{f.FileName}</TableCell>
                                <TableCell align="right">{sizeText}</TableCell>
                                <TableCell>{f.LastModifiedAt}</TableCell>
                            </TableRow>
                            """
                    )

                JSX.jsx
                    $"""
                    <>
                    {refreshing}
                    <TableContainer component={{Paper}} data-testid="log-files" sx={ {| maxHeight = 500 |} }>
                        <Table stickyHeader={true} size="small">
                            <TableHead>
                                <TableRow>
                                    <TableCell>{fileNameHeading}</TableCell>
                                    <TableCell align="right">{sizeHeading}</TableCell>
                                    <TableCell>{lastModifiedHeading}</TableCell>
                                </TableRow>
                            </TableHead>
                            <TableBody>
                                {rows}
                            </TableBody>
                        </Table>
                    </TableContainer>
                    </>
                    """
            | _ -> JSX.jsx $"""<></>"""

        // Analysis report content
        let reportContent =
            match logAnalyzer.LogAnalysisReport with
            | InProgress ->
                JSX.jsx
                    $"""
                    <Box sx={centeringSx}>
                        <CircularProgress />
                    </Box>
                    """
            | Resolved report ->
                let reportBoxSx =
                    {|
                        overflow = "auto"
                        maxHeight = "70vh"
                    |}

                let preStyle =
                    {|
                        whiteSpace = "pre-wrap"
                        wordBreak = "break-word"
                        fontFamily = "monospace"
                        fontSize = "0.8rem"
                        margin = 0
                    |}

                JSX.jsx
                    $"""
                    <Box sx={reportBoxSx}>
                        <pre style={preStyle}>
                            {report}
                        </pre>
                    </Box>
                    """
            | _ -> JSX.jsx $"""<Typography>{noReportText}</Typography>"""

        let resourceFiles = ResourceFiles {| appEnv = props.appEnv |}

        let buttonRowSx =
            {|
                display = "flex"
                gap = 2
                mb = 3
            |}

        let logHeaderSx =
            {|
                display = "flex"
                alignItems = "center"
                gap = 1
                mb = 1
            |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Button from '@mui/material/Button';
        import Typography from '@mui/material/Typography';
        import Dialog from '@mui/material/Dialog';
        import DialogTitle from '@mui/material/DialogTitle';
        import DialogContent from '@mui/material/DialogContent';
        import DialogActions from '@mui/material/DialogActions';
        import Table from '@mui/material/Table';
        import TableBody from '@mui/material/TableBody';
        import TableCell from '@mui/material/TableCell';
        import TableContainer from '@mui/material/TableContainer';
        import TableHead from '@mui/material/TableHead';
        import TableRow from '@mui/material/TableRow';
        import Paper from '@mui/material/Paper';
        import CircularProgress from '@mui/material/CircularProgress';
        import IconButton from '@mui/material/IconButton';

        <Box sx={ {| p = 2 |} }>
            <Typography variant="h6" sx={ {| mb = 2 |} }>
                {Terms.Settings |> getTerm "Settings"}
            </Typography>
            <Box sx={buttonRowSx}>
                <Button
                    variant="contained"
                    disabled={isLoading}
                    startIcon={refreshIcon}
                    onClick={handleReload}>
                    {Terms.``Reload resources`` |> getTerm "Reload resources"}
                </Button>
            </Box>
            {backdrop}
            {analysisBackdrop}
            {resourceFiles}
            <Box sx={logHeaderSx}>
                <Typography variant="subtitle1">{logFilesText}</Typography>
                <IconButton size="small" onClick={handleRefreshLogs} title={refreshText}>
                    {refreshIcon}
                </IconButton>
            </Box>
            {logFileTable}
            <Dialog open={reportDialogOpen} onClose={handleReportClose} maxWidth="lg" fullWidth={true}>
                <DialogTitle>{reportTitleText}</DialogTitle>
                <DialogContent>
                    {reportContent}
                </DialogContent>
                <DialogActions>
                    <Button onClick={handleReportClose}>
                        {closeText}
                    </Button>
                </DialogActions>
            </Dialog>
        </Box>
        """
