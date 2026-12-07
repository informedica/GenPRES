namespace Components


/// Disables the content as a whole while a request runs: the content takes no click, key or focus, and the busy layer
/// lies over the content unless the caller shows it elsewhere.
module Disabled =


    open Fable.Core
    open Feliz


    /// Whether the content is disabled, whether the busy layer shows over it, and the content. Without the busy layer
    /// the content is still disabled, for a page that shows the busy layer over the part that is loading.
    type Props =
        {|
            isDisabled: bool
            showBusy: bool
            children: JSX.Element
        |}


    // the backdrop is clipped by this box, so it never lies over what is around it
    let containerSx =
        {|
            position = "relative"
            display = "flex"
            flexDirection = "column"
            flexGrow = 1
            minHeight = 0
        |}


    let contentSx =
        {|
            display = "flex"
            flexDirection = "column"
            flexGrow = 1
            minHeight = 0
        |}


    let backdropSx = {| position = "absolute" |}


    // the busy layer: a light haze, so the content stays readable, with a spinner of the standard size in its middle
    let busySx =
        {|
            position = "absolute"
            zIndex = 2
            backgroundColor = "rgba(255, 255, 255, 0.6)"
        |}


    /// A light haze with a spinner in its middle over the box it lies in, which has a relative position, while
    /// isOpen. It shows at once and stops at once, so it never lies over content that is no longer loading.
    let busyLayer isOpen =
        JSX.jsx
            $"""
        import Backdrop from '@mui/material/Backdrop';
        import CircularProgress from '@mui/material/CircularProgress';
        <Backdrop sx={busySx} open={isOpen} transitionDuration={0}>
            <CircularProgress />
        </Backdrop>
        """


    [<JSX.Component>]
    let View (props: Props) =
        let busy =
            if props.showBusy then
                busyLayer props.isDisabled
            else
                JSX.jsx
                    $"""
                import Backdrop from '@mui/material/Backdrop';
                <Backdrop sx={backdropSx} open={props.isDisabled} invisible={true} transitionDuration={0} />
                """

        // The backdrop is a sibling of the content, so scrolling content cannot carry it out of
        // view. It has no transition, so it stops catching clicks as soon as the request ends.
        JSX.jsx
            $"""
        import Box from '@mui/material/Box';

        <Box sx={containerSx}>
            <Box sx={contentSx} inert={props.isDisabled}>
                {props.children}
            </Box>
            {busy}
        </Box>
        """
