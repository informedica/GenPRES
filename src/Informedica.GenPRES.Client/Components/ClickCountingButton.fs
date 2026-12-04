namespace Components


/// Shows a button that calls the step handler on each click and every 150 ms while pressed, with a badge for a count
/// above 1.
module ClickCountingButton =


    open Fable.Core
    open Feliz


    /// A step button that calls onStep on each click and every 150 ms while it is pressed. The
    /// caller counts the steps and gives the count. The badge shows the count when it is above one.
    [<JSX.Component>]
    let View
        (props:
            {|
                disabled: bool
                count: int
                onStep: unit -> unit
                icon: JSX.Element
            |})
        =

        let intervalRef = React.useRef (None: int option)

        // the hold timer calls the step handler of the latest render, so a handler that steps from a value
        // steps from the value the previous step set
        let onStepRef = React.useRef props.onStep
        onStepRef.current <- props.onStep

        let clearHoldInterval () =
            intervalRef.current |> Option.iter JS.clearInterval
            intervalRef.current <- None

        // Cleanup the hold timer on unmount
        React.useEffect ((fun () -> fun () -> intervalRef.current |> Option.iter JS.clearInterval), [||])

        // a disabled button fires no mouseup, so the hold timer stops when the button is disabled
        React.useEffect (
            (fun () ->
                if props.disabled then
                    clearHoldInterval ()
            ),
            [| box props.disabled |]
        )

        let handleClick = fun (_: Browser.Types.MouseEvent) -> props.onStep ()

        let handleHoldStart =
            fun (_: Browser.Types.Event) ->
                clearHoldInterval ()
                let id = JS.setInterval (fun () -> onStepRef.current ()) 150
                intervalRef.current <- Some id

        let handleHoldEnd = fun (_: Browser.Types.Event) -> clearHoldInterval ()

        let badgeContent = if props.count > 1 then props.count |> box else null

        JSX.jsx
            $"""
        import IconButton from "@mui/material/IconButton";
        import Badge from "@mui/material/Badge";

        <IconButton
            size="small"
            sx={Mui.Styles.stepButtonSx}
            disabled={props.disabled}
            onClick={handleClick}
            onMouseDown={handleHoldStart}
            onMouseUp={handleHoldEnd}
            onMouseLeave={handleHoldEnd}
            onTouchStart={handleHoldStart}
            onTouchEnd={handleHoldEnd}
            onTouchCancel={handleHoldEnd}
        >
            <Badge badgeContent={badgeContent} color="primary" max={999}>
                {props.icon}
            </Badge>
        </IconButton>
        """
