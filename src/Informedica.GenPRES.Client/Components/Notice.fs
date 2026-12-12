namespace Components


/// Shows a message box styled by kind: success, information, warning, error or empty result, with an optional title,
/// action and close button.
module Notice =


    open Fable.Core
    open Feliz


    /// The kind of message, which sets the style of the notice.
    [<RequireQualifiedAccess>]
    type Kind =
        /// Something went well.
        | Success
        /// Something to know.
        | Info
        /// Something to mind.
        | Warning
        /// Something wrong.
        | Error
        /// Nothing to show, such as no result or no data. This is neither a success nor a failure.
        | Empty


    /// The kind, an optional title, the message, an optional action button that can be disabled,
    /// and an optional close handler. Without a close handler the notice has no close button.
    type Props =
        {|
            kind: Kind
            title: string option
            message: string
            action:
                {|
                    label: string
                    onClick: unit -> unit
                    disabled: bool
                |} option
            onClose: (unit -> unit) option
        |}


    /// The props of a notice whose message is an element, such as a text with a part in bold. The other props are
    /// those of a notice with a text message.
    type ElementProps =
        {|
            kind: Kind
            title: string option
            message: JSX.Element
            action:
                {|
                    label: string
                    onClick: unit -> unit
                    disabled: bool
                |} option
            onClose: (unit -> unit) option
        |}


    let private severityOf kind =
        match kind with
        | Kind.Success -> "success"
        | Kind.Info
        | Kind.Empty -> "info"
        | Kind.Warning -> "warning"
        | Kind.Error -> "error"


    // the empty state is outlined, and the view shows it without an icon, so it reads as quiet
    let private variantOf kind =
        match kind with
        | Kind.Empty -> "outlined"
        | _ -> "standard"


    let private noticeSx = {| width = "100%" |}


    /// Shows a notice with an element as its message.
    [<JSX.Component>]
    let ElementView (props: ElementProps) =
        let severity = severityOf props.kind
        let variant = variantOf props.kind
        let hasIcon = props.kind <> Kind.Empty

        let title =
            match props.title with
            | None -> null
            | Some title ->
                JSX.jsx
                    $"""
                import AlertTitle from '@mui/material/AlertTitle';
                <AlertTitle>{title}</AlertTitle>
                """

        // The Alert draws its own close button only without an action, so with an action the close
        // button is drawn here, next to the action button.
        let action =
            match props.action with
            | None -> null
            | Some act ->
                let onClick = fun _ -> act.onClick ()

                let closeButton =
                    match props.onClose with
                    | None -> null
                    | Some close ->
                        let onCloseClick = fun _ -> close ()

                        JSX.jsx
                            $"""
                        import IconButton from '@mui/material/IconButton';
                        import CloseIcon from '@mui/icons-material/Close';
                        <IconButton color="inherit" size="small" aria-label="Close" title="Close" onClick={onCloseClick}>
                            <CloseIcon fontSize="small" />
                        </IconButton>
                        """

                JSX.jsx
                    $"""
                import Button from '@mui/material/Button';
                <>
                    <Button color="inherit" size="small" onClick={onClick} disabled={act.disabled}>{act.label}</Button>
                    {closeButton}
                </>
                """

        let onClose =
            match props.onClose with
            | None -> null
            | Some close -> box (fun _ -> close ())

        JSX.jsx
            $"""
        import Alert from '@mui/material/Alert';

        <Alert severity={severity} variant={variant} icon={if hasIcon then null else box false} action={action} onClose={onClose} sx={noticeSx}>
            {title}
            {props.message}
        </Alert>
        """


    /// Shows a notice with a text as its message.
    [<JSX.Component>]
    let View (props: Props) =
        let message = JSX.jsx $"""<>{props.message}</>"""

        ElementView
            {|
                kind = props.kind
                title = props.title
                message = message
                action = props.action
                onClose = props.onClose
            |}
