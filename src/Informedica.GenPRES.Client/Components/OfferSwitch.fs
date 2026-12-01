namespace Components


/// Shows the name of an order offered with a main order, a switch to turn the offered order on, and its controls while
/// on.
module OfferSwitch =


    open Fable.Core
    open Feliz
    open Informedica.GenPRES.Client.Core.StateMachines.OrderContextMachine


    /// The name, the switch state, whether the switch is disabled, the switch handler, and the controls.
    type Props =
        {|
            name: string
            switch: OfferSwitch
            disabled: bool
            onTurn: OfferSwitch -> unit
            controls: JSX.Element
        |}


    // indents the controls by the width of the switch, so they line up under the name
    let private offerControlsSx = {| paddingLeft = 6 |}


    [<JSX.Component>]
    let View (props: Props) =
        let isOn = props.switch = OfferSwitch.On
        let handleSwitch _ = props.switch |> OfferSwitch.flip |> props.onTurn

        let controls =
            if isOn then
                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box sx={offerControlsSx}>{props.controls}</Box>
                """
            else
                null

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import FormControlLabel from '@mui/material/FormControlLabel';
        import Switch from '@mui/material/Switch';

        <Box>
            <FormControlLabel
                control={{<Switch checked={isOn} disabled={props.disabled} onChange={handleSwitch} />}}
                label={props.name}
            />
            {controls}
        </Box>
        """
