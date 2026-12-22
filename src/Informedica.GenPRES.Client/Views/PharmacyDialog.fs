namespace Views


/// Shows the pharmacy dialog over the order plan: the choice between the NICU and the PICU documents, the documents as
/// PDF files in a frame, from which the browser prints them, and the button that sends them to the pharmacy.
///
/// Only the signed version is shown and sent, so the dialog warns when the order plan has unsigned changes.
/// PharmacyPolicy decides what the dialog says and offers, and the pharmacy state machine decides what happens.
module PharmacyDialog =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Client.Core.MachinePolicies

    open Fable.Core
    open Feliz
    open Informedica.GenPRES.Shared.Types
    open OrderPlanMachine
    open PharmacyMachine


    /// Returns a browser url for the bytes of a PDF, which revokeUrl releases.
    let pdfUrl (bytes: byte[]) : string =
        JsInterop.emitJsExpr bytes "URL.createObjectURL(new Blob([$0], { type: 'application/pdf' }))"


    /// Releases a url made by pdfUrl.
    let revokeUrl (url: string) : unit = JsInterop.emitJsExpr url "URL.revokeObjectURL($0)"


    let private frameSx =
        {|
            width = "100%"
            height = "65vh"
            border = "1px solid"
            borderColor = "divider"
        |}


    let private rowSx =
        {|
            display = "flex"
            gap = 1
            flexWrap = "wrap"
        |}


    // the parts of the dialog under each other
    let private contentSx =
        {|
            display = "flex"
            flexDirection = "column"
            gap = 2
        |}


    /// Shows a PDF in a frame. The url of the PDF is released when another PDF is shown or the frame disappears.
    [<JSX.Component>]
    let PdfFrame (props: {| pdf: PharmacyPdf |}) =
        let url, setUrl = React.useState<string option> None

        let showPdf () : unit -> unit =
            let made = pdfUrl props.pdf.Content
            setUrl (Some made)
            fun () -> revokeUrl made

        React.useEffect (showPdf, [| box props.pdf |])

        match url with
        | Some url ->
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';

            <Box component="iframe" title={props.pdf.FileName} src={url} sx={frameSx} data-testid="pharmacy-pdf" />
            """
        | None -> null


    /// Shows the dialog while the pharmacy machine has it open, and nothing otherwise.
    [<JSX.Component>]
    let View (props: {| appEnv: obj |}) =
        let pharmacy = AppEnv.asEnv<AppEnv.IPharmacy> props.appEnv
        let envOrderPlan = AppEnv.asEnv<AppEnv.IOrderPlan> props.appEnv
        let terms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms
        let context: Global.Context = React.useContext Global.context

        let getTerm = Global.getLocalizedTerm terms context.Localization

        // Translates a term into the language of the user, with the English of the policy as fallback.
        let tr term = getTerm (PharmacyPolicy.english term) term

        let notice kind message =
            Components.Notice.View
                {|
                    kind = kind
                    title = None
                    message = message
                    action = None
                    onClose = None
                |}

        // Compares the orders of the plan on screen with the signed version; called only while the dialog is open.
        let differences () =
            match envOrderPlan.OrderPlan with
            | OrderPlanView.Settled(plan, _)
            | OrderPlanView.Changing(plan, _) -> envOrderPlan.PlanDifferences plan
            | OrderPlanView.NoPatientData -> [||]

        let button key isChosen disabled onClick (label: string) =
            let variant = if isChosen then "contained" else "outlined"
            let onClick = fun _ -> onClick ()

            JSX.jsx
                $"""
            import Button from '@mui/material/Button';

            <Button key={key} size="small" variant={variant} aria-pressed={isChosen} disabled={disabled} onClick={onClick}>
                {label}
            </Button>
            """

        let setButtons phase =
            [| PharmacySet.Nicu; PharmacySet.Picu |]
            |> Array.mapi (fun i set ->
                let isChosen = PharmacyPolicy.chosenSet phase = Some set
                let onChoose = fun () -> pharmacy.Choose set

                set
                |> PharmacyPolicy.setTerm
                |> tr
                |> button i isChosen (PharmacyPolicy.isSending phase) onChoose
            )

        let status phase =
            match phase |> PharmacyPolicy.status tr with
            | Some(PharmacyPolicy.Status.Info text) -> notice Components.Notice.Kind.Info text
            | Some(PharmacyPolicy.Status.Success text) -> notice Components.Notice.Kind.Success text
            | Some(PharmacyPolicy.Status.Warning text) -> notice Components.Notice.Kind.Warning text
            | Some(PharmacyPolicy.Status.Error text) -> notice Components.Notice.Kind.Error text
            | None -> null

        let earlierSends (documents: PharmacyDocuments) =
            match documents.Earlier with
            | [||] -> null
            | earlier ->
                let lines =
                    earlier
                    |> Array.mapi (fun i send ->
                        let line = send |> PharmacyPolicy.earlierSend tr

                        JSX.jsx
                            $"""
                        <li key={i}>{line}</li>
                        """
                    )

                JSX.jsx
                    $"""
                import Typography from '@mui/material/Typography';

                <div>
                    <Typography variant="subtitle2">{tr Terms.``Pharmacy Earlier Sends``}</Typography>
                    <ul>{lines}</ul>
                </div>
                """

        // The earlier sends, a button for each document and the document on screen.
        let documentsView phase =
            match phase with
            | PharmacyPhase.Made(documents, _) ->
                let fileButtons =
                    documents.Files
                    |> Array.mapi (fun i file ->
                        file.FileName
                        |> button i (i = documents.Shown) false (fun () -> pharmacy.Show i)
                    )

                let frame =
                    match documents.Files |> Array.tryItem documents.Shown with
                    | Some pdf -> PdfFrame {| pdf = pdf |}
                    | None -> null

                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';

                <>
                    {earlierSends documents}
                    <Box sx={rowSx}>{fileButtons}</Box>
                    {frame}
                </>
                """
            | PharmacyPhase.Choosing
            | PharmacyPhase.Making _
            | PharmacyPhase.NotMade _
            | PharmacyPhase.MakingFailed _ -> null

        let actions phase =
            let sendTerm = phase |> PharmacyPolicy.sendTerm

            Components.ActionBar.View
                {|
                    actions =
                        [|
                            {|
                                label = Terms.Close |> getTerm "Close"
                                kind = Components.ActionBar.Kind.Secondary
                                onClick = pharmacy.Close
                                disabled = PharmacyPolicy.isSending phase
                                icon = None
                                testId = Some "pharmacy-close"
                            |}
                            {|
                                label = sendTerm |> Option.defaultValue Terms.``Pharmacy Send`` |> tr
                                kind = Components.ActionBar.Kind.Primary
                                onClick = pharmacy.Send
                                disabled = sendTerm.IsNone
                                icon = None
                                testId = Some "pharmacy-send"
                            |}
                        |]
                |}

        match pharmacy.Pharmacy with
        | PharmacyState.Open(head, phase) ->
            // The machine keeps the dialog open during a send.
            let onClose = fun _ -> pharmacy.Close()

            let unsignedChanges =
                match head |> PharmacyPolicy.unsignedChanges tr (differences ()) with
                | Some text -> notice Components.Notice.Kind.Warning text
                | None -> null

            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            import Dialog from '@mui/material/Dialog';
            import DialogActions from '@mui/material/DialogActions';
            import DialogContent from '@mui/material/DialogContent';
            import DialogTitle from '@mui/material/DialogTitle';

            <Dialog open={true} onClose={onClose} fullWidth={true} maxWidth="lg" aria-labelledby="pharmacy-dialog-title">
                <DialogTitle id="pharmacy-dialog-title">{PharmacyPolicy.title tr head}</DialogTitle>
                <DialogContent>
                    <Box sx={contentSx}>
                        {unsignedChanges}
                        <Box sx={rowSx}>{setButtons phase}</Box>
                        {status phase}
                        {documentsView phase}
                    </Box>
                </DialogContent>
                <DialogActions>
                    {actions phase}
                </DialogActions>
            </Dialog>
            """
        | PharmacyState.Closed
        | PharmacyState.SendingAfterSessionEnd _ -> null
