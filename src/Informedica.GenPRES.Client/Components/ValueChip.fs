namespace Components


/// Shows a derived or reference value, such as a dose per day, in a chip coloured by the severity of the value.
module ValueChip =

    open Informedica.GenPRES.Client.Core.Models


    open Fable.Core
    open Feliz
    open Informedica.GenPRES.Shared


    /// The value as text, its severity, and an optional label. The icon of the label shows in the chip and its text
    /// in a tooltip; a screen reader reads the text with the value.
    type Props =
        {|
            value: string
            severity: Severity
            label:
                {|
                    icon: JSX.Element
                    text: string
                |} option
        |}


    let private colorOf (severity: Severity) =
        match severity with
        | Severity.Normal -> "default"
        | Severity.Caution -> "info"
        | Severity.Warning -> "warning"
        | Severity.Alert -> "error"


    let private rowSx =
        {|
            display = "inline-flex"
            alignItems = "center"
            gap = 0.5
            marginRight = 1
        |}


    // slightly rounded corners, as the cells of the order plan table that can be stepped
    let private chipSx =
        {|
            fontWeight = "bold"
            borderRadius = 1
        |}


    // The chip draws its icon in its own colour, so the colour of the label icon is set here again.
    let iconChipSx =
        {|
            fontWeight = "bold"
            borderRadius = 1
            backgroundColor = "common.white"
            ``& .MuiChip-icon`` = {| color = "primary.light" |}
        |}


    [<JSX.Component>]
    let View (props: Props) =
        let color = colorOf props.severity

        // a raised severity also shows an icon, for users who cannot tell the colours apart
        let severityIcon = SeverityMark.icon props.severity

        let chip icon sx ariaLabel =
            JSX.jsx
                $"""
            import Chip from '@mui/material/Chip';
            <Chip label={props.value} color={color} variant="outlined" size="small" icon={icon} sx={sx} aria-label={ariaLabel} />
            """

        let content =
            match props.label with
            | None -> chip severityIcon chipSx null
            | Some label ->
                let chip = chip label.icon iconChipSx $"%s{label.text}: %s{props.value}"

                JSX.jsx
                    $"""
                import Tooltip from '@mui/material/Tooltip';
                <Tooltip title={label.text}>{chip}</Tooltip>
                """

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';

        <Box sx={rowSx}>
            {content}
        </Box>
        """
