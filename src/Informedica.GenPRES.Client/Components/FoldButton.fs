namespace Components


/// Shows the button beside a section name that opens or folds the section, with a dot on the icon while a value in
/// the folded section is still to be chosen.
module FoldButton =


    open Fable.Core
    open Feliz


    /// The section name as the label of the button, whether the section is open, whether a value is still to be
    /// chosen, and the action that opens or folds the section.
    type Props =
        {|
            label: string
            isOpen: bool
            pending: bool
            onToggle: unit -> unit
        |}


    [<JSX.Component>]
    let View (props: Props) =
        let icon =
            if props.isOpen then
                Mui.Icons.ExpandLessIcon
            else
                Mui.Icons.ExpandMoreIcon

        let onClick = fun _ -> props.onToggle ()

        // The button gets the section name as its label, because a screen reader cannot read the icon and the name
        // beside it is not linked to the button.
        JSX.jsx
            $"""
        import Badge from '@mui/material/Badge';
        import IconButton from '@mui/material/IconButton';

        <IconButton size="small" onClick={onClick} aria-label={props.label} aria-expanded={props.isOpen}>
            <Badge variant="dot" color="warning" invisible={not props.pending}>
                {icon}
            </Badge>
        </IconButton>
        """
