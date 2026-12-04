namespace Components


/// Shows a section heading that sticks to the top of the page, stacked with the summaries of the sections: below the
/// stacked headings and summaries before it in the same container, and counted by the stacked summaries after it.
module StickyHeading =


    open Fable.Core
    open Fable.Core.JsInterop
    open Feliz


    // The heading has the background of the page, so the content scrolls out of sight below it, and sits above the
    // content as a stacked summary does.
    let private headingSx =
        {|
            position = "sticky"
            top = 0
            zIndex = 2
            bgcolor = "background.paper"
        |}


    [<JSX.Component>]
    let View (props: {| children: JSX.Element |}) =
        let headingRef = React.useRef null

        // The heading moves when a stacked element before it changes height; that changes the height of the
        // container, which is observed.
        React.useEffect (
            (fun () ->
                let heading = headingRef.current

                if isNull heading then
                    ignore
                else
                    let container = heading?parentElement
                    let observer = Disclosure.resizeObserver (fun () -> Disclosure.stack heading container)
                    observer?observe (container)
                    fun () -> observer?disconnect ()
            ),
            [||]
        )

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';

        <Box ref={headingRef} className={Disclosure.stackedClass} sx={headingSx}>
            {props.children}
        </Box>
        """
