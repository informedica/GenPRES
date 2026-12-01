namespace Components


/// Shows the heading of a form section: a line across with the section name in small type and an optional action beside
/// the name.
module SectionHeading =


    open Fable.Core
    open Feliz


    /// The section name, and an optional action beside it.
    type Props =
        {|
            label: string
            action: JSX.Element option
        |}


    let private rowSx = {| alignItems = "center" |}


    [<JSX.Component>]
    let View (props: Props) =
        let action = props.action |> Option.defaultValue null

        JSX.jsx
            $"""
        import Divider from '@mui/material/Divider';
        import Stack from '@mui/material/Stack';
        import Typography from '@mui/material/Typography';

        <Divider>
            <Stack direction="row" spacing={1} sx={rowSx}>
                <Typography variant="caption">{props.label}</Typography>
                {action}
            </Stack>
        </Divider>
        """
