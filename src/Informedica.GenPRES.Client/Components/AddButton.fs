namespace Components


/// Shows a small outlined button with a plus before its label, for adding an item such as a feeding or a supplement to
/// a list.
module AddButton =


    open Fable.Core
    open Feliz


    /// The label, the click handler and whether the button is disabled.
    type Props =
        {|
            label: string
            onClick: unit -> unit
            disabled: bool
        |}


    let private buttonSx =
        {|
            marginTop = 1
            marginBottom = 1
        |}


    [<JSX.Component>]
    let View (props: Props) =
        JSX.jsx
            $"""
        import Button from '@mui/material/Button';
        <Button
            variant="outlined"
            size="small"
            startIcon={Mui.Icons.Add}
            disabled={props.disabled}
            onClick={fun _ -> props.onClick ()}
            sx={buttonSx}
        >
            {props.label}
        </Button>
        """
