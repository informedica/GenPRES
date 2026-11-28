namespace Components


/// The mark on an order that carries an argumentation: a comment icon with the text of the argumentation
/// in a tooltip on hover or focus. Shows nothing for an order without an argumentation.
module ArgumentationMark =

    open Fable.Core


    /// The argumentation of the order, and the name of the mark for a screen reader.
    type Props =
        {|
            argumentation: string option
            label: string
        |}


    let markSx =
        {|
            display = "inline-flex"
            alignItems = "center"
        |}


    /// The tooltip keeps the line breaks of the text as written in the dose dialog.
    let tooltipSlotProps = {| tooltip = {| sx = {| whiteSpace = "pre-wrap" |} |} |}


    [<JSX.Component>]
    let View (props: Props) =
        match props.argumentation with
        | None -> null
        | Some text ->
            // The mark takes the keyboard focus and names the text for a screen reader, so the tooltip opens
            // on focus as well as on hover.
            let ariaLabel = $"%s{props.label}: %s{text}"

            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            import Tooltip from '@mui/material/Tooltip';
            import CommentOutlined from '@mui/icons-material/CommentOutlined';

            <Tooltip title={text} arrow slotProps={tooltipSlotProps}>
                <Box sx={markSx} role="img" aria-label={ariaLabel} tabIndex={0}>
                    <CommentOutlined fontSize="small" />
                </Box>
            </Tooltip>
            """
