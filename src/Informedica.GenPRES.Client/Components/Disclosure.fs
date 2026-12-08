namespace Components


/// Shows a section that folds to a summary and unfolds to its content. The caller holds whether the section is open,
/// and a click on the summary only calls the toggle handler of the caller. A summary either scrolls away with the page
/// or sticks to the top of the page below the summaries of the sections before it.
module Disclosure =

    open Fable.Core
    open Fable.Core.JsInterop
    open Feliz


    /// Where the summary of a section goes when the page scrolls.
    [<RequireQualifiedAccess>]
    type SummaryPlacement =
        /// The summary scrolls away with the page.
        | Scrolls
        /// The summary sticks to the top of the scrolling page, below the stacked summaries of
        /// the sections before it in the same container.
        | Stacks


    /// How a section looks.
    [<RequireQualifiedAccess>]
    type Look =
        /// The summary has the header colour, open or closed.
        | Header
        /// The section is a rounded box with a light border. The summary has the header colour only while the section
        /// is open; closed, the summary is white, so the colour marks the section the user works in.
        | Card


    /// Whether the section is open, the toggle handler, the summary shown always, the content
    /// shown when open, where the summary goes when the page scrolls, how the section looks, and the layout options
    /// and ids.
    type Props =
        {|
            isOpen: bool
            onToggle: unit -> unit
            summary: JSX.Element
            children: JSX.Element
            summaryPlacement: SummaryPlacement
            look: Look
            isMobile: bool
            detailsPaddingTop: int option
            ariaControls: string option
            summaryId: string option
        |}


    /// The class that marks a summary that stacks.
    let stackedClass = "disclosure-stacked"


    /// Creates a browser ResizeObserver that calls the callback when an observed element changes size.
    [<Emit("new ResizeObserver($0)")>]
    let resizeObserver (callback: unit -> unit) : obj = jsNative


    [<Emit("Array.from($0)")>]
    let private toArray (nodes: obj) : obj[] = jsNative


    /// Sets the top of a stacked summary to the total height of the stacked summaries before it
    /// in the container of its section.
    let stack (summary: obj) (container: obj) =
        let tops =
            container?querySelectorAll ($".%s{stackedClass}")
            |> toArray
            |> Array.takeWhile (fun other -> not (obj.ReferenceEquals(other, summary)))
            |> Array.sumBy (fun other -> other?offsetHeight: float)

        summary?style?top <- $"%.0f{tops}px"


    [<JSX.Component>]
    let View (props: Props) =
        let stacks = props.summaryPlacement = SummaryPlacement.Stacks

        let summaryRef = React.useRef null

        // A stacked summary moves when a summary before it changes height, or when a section is
        // added or removed; each of those changes the height of the container, which is observed.
        React.useEffect (
            (fun () ->
                let summary = summaryRef.current

                if stacks && not (isNull summary) then
                    let container = summary?closest(".MuiAccordion-root")?parentElement
                    let observer = resizeObserver (fun () -> stack summary container)
                    observer?observe (container)
                    fun () -> observer?disconnect ()
                else
                    ignore
            ),
            [| box stacks |]
        )

        let sx =
            {|
                bgcolor =
                    match props.look, props.isOpen with
                    | Look.Card, false -> "background.paper"
                    | _ -> Mui.Styles.headerBgColor
                paddingTop = (if props.isMobile then 0 else 1)
                paddingBottom = (if props.isMobile then 0 else 1)
                minHeight = 0
                ``&.Mui-expanded`` = {| minHeight = 0 |}
                ``& .MuiAccordionSummary-content`` =
                    {|
                        margin = 0
                        display = "flex"
                        alignItems = "center"
                    |}
                ``& .MuiAccordionSummary-content.Mui-expanded`` = {| margin = 0 |}
            |}

        // A stacked summary escapes its section: the boxes of the section and of its heading are
        // removed from the layout, so the summary sticks within the container of all sections, and
        // the stacked summaries keep to the top until the end of that container. The z-index keeps a
        // stacked summary above the content, where input labels sit at z-index 1. The border in the
        // background colour leaves room between the stacked summaries and hides the content that
        // scrolls below them; the border is part of the height that stack adds up.
        let stackedSummarySx =
            {|
                position = "sticky"
                top = 0
                zIndex = 2
                borderBottom = "6px solid"
                borderColor = "background.paper"
            |}

        let isCard = props.look = Look.Card

        // The border of a card is drawn in two parts, so the summary can still escape its section and stack: the
        // summary draws the top of the border, and the open content draws the sides and the bottom. The border of the
        // summary is a layer over the summary. The layer is placed within the border of the summary, so it ends above
        // the gap below a stacked summary; while the section is open, the layer reaches 6px further down over the gap,
        // so the sides of the card run on.
        let cardSummarySx =
            {|
                position = "relative"
                borderTopLeftRadius = "8px"
                borderTopRightRadius = "8px"
                // more than the height of a small chip, so a summary with chips is as high as a summary without, and the
                // summary reads as the title of the card
                ``& .MuiAccordionSummary-content`` = {| minHeight = "32px" |}
                ``&::after`` =
                    {|
                        content = "''"
                        position = "absolute"
                        top = 0
                        left = 0
                        right = 0
                        bottom = (if stacks && props.isOpen then "-6px" else "0")
                        borderStyle = "solid"
                        borderColor = "divider"
                        borderWidth = (if props.isOpen then "1px 1px 0 1px" else "1px")
                        borderRadius = (if props.isOpen then "8px 8px 0 0" else "8px")
                        pointerEvents = "none"
                    |}
            |}

        let cardContentSx =
            {|
                ``& > .MuiCollapse-root:not(.MuiCollapse-hidden)`` =
                    {|
                        borderStyle = "solid"
                        borderColor = "divider"
                        borderWidth = "0 1px 1px 1px"
                        borderRadius = "0 0 8px 8px"
                        marginBottom = "6px"
                    |}
            |}

        let accordionSx =
            {|
                display = "contents"
                ``&::before`` = {| display = "none" |}
                ``& > .MuiAccordion-heading`` = {| display = "contents" |}
            |}

        let summarySx =
            [|
                box sx
                if isCard then
                    box cardSummarySx
                if stacks then
                    box stackedSummarySx
            |]

        let summaryClass = if stacks then stackedClass else ""

        let rootSx =
            [|
                if stacks then
                    box accordionSx
                if isCard then
                    box cardContentSx
            |]

        let detailsPadding = props.detailsPaddingTop |> Option.defaultValue (if props.isMobile then 1 else 2)

        let ariaControls = props.ariaControls |> Option.defaultValue ""

        let summaryId = props.summaryId |> Option.defaultValue ""

        let onChange = fun _ -> props.onToggle ()

        JSX.jsx
            $"""
        import Accordion from '@mui/material/Accordion';
        import AccordionDetails from '@mui/material/AccordionDetails';
        import AccordionSummary from '@mui/material/AccordionSummary';
        import ExpandMoreIcon from '@mui/icons-material/ExpandMore';


        <Accordion expanded={props.isOpen} onChange={onChange} sx={rootSx}>
            <AccordionSummary
            ref={summaryRef}
            className={summaryClass}
            sx={summarySx}
            expandIcon={{ <ExpandMoreIcon /> }}
            aria-controls={ariaControls}
            id={summaryId}
            >
            {props.summary}
            </AccordionSummary>
            <AccordionDetails sx={ {| paddingTop = detailsPadding |} }>
                {props.children}
            </AccordionDetails>
        </Accordion>
        """
