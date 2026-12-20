namespace Views


/// Shows the intake totals in tables by kind of total, at most 5 totals a table, with a state icon per total, and
/// lights up a total whose value changed. A notice above the tables names the totals checked against a custom norm.
/// Where the norms can be set, a total with a norm has an edit button that opens a dialog to set the minimum and the
/// maximum of the norm for the patient, or to go back to the standard norm. Shows nothing on a mobile screen.
module Totals =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Policies


    open Fable.Core
    open Fable.Core.JsInterop
    open Feliz
    open Informedica.GenPRES.Shared
    open Types

    module ClickCountingButton = Components.ClickCountingButton
    module QuantityField = Components.QuantityField
    module SharedTotals = Informedica.GenPRES.Shared.Models.Totals


    /// Sets and resets the norm of a total for the patient.
    type NormEdit =
        {|
            // Sets the norm of the total with the name of the norm.
            setNorm: TotalNorm -> unit
            // Removes the norm set for the total with this name.
            resetNorm: string -> unit
            // whether a plan request runs; the plan ignores a change then, so the pencils and Ok are disabled
            isBusy: bool
        |}


    // reads a bound with a decimal comma or a decimal point, and with or without the narrow no-break space between
    // the thousands: None for an empty field, an error for anything but a number of zero or more
    let private parseBound (text: string) =
        if System.String.IsNullOrWhiteSpace text then
            Ok None
        else
            match System.Decimal.TryParse(text.Trim().Replace("\u202F", "").Replace(",", ".")) with
            | true, value when value >= 0m -> Ok(Some value)
            | _ -> Error()


    // the text of a bound in the language lang, with every decimal; empty without a bound
    let private boundText lang (bound: decimal option) =
        bound |> Option.map (NumberText.ofDecimal lang -1) |> Option.defaultValue ""


    let private popupHeaderSx =
        {|
            backgroundColor = Mui.Styles.headerBgColor
            paddingY = 1
        |}


    let private popupContentSx = {| padding = 2 |}


    let private popupTitleSlotProps = {| title = {| variant = "h6" |} |}


    // the step up from a bound: 0.1 below 10, 1 below 100 and 10 from 100
    let private stepUpOf value =
        if value < 10m then 0.1m
        elif value < 100m then 1m
        else 10m


    // the step down from a bound takes the step of the range below, so a step down from 10 or 100 undoes a
    // step up: 0.1 up to 10, 1 up to 100 and 10 above 100
    let private stepDownOf value =
        if value <= 10m then 0.1m
        elif value <= 100m then 1m
        else 10m


    // the cell of the number between the step buttons, as the value cell of a quantity field in the order popup;
    // an invalid number has its border in the error colour, above the borders of the buttons
    let private boundCellSx isInvalid =
        {| QuantityField.cellSx false "0" with
            minWidth = 0
            position = "relative"
            zIndex = if isInvalid then 1 else 0
            padding = "0 8px"
            borderColor = if isInvalid then "error.main" else "divider"
        |}


    let private boundInputSx = {| fontSize = "0.875rem" |}


    /// One bound of a norm as a number between a step down and a step up button, laid out as a quantity field of
    /// the order popup. A button steps on each click and every 150 ms while it is held down, and shows the count of
    /// its steps on a badge. A missing step handler gives a disabled button.
    [<JSX.Component>]
    let BoundField
        (props:
            {|
                label: string
                text: string
                isInvalid: bool
                stepDownTitle: string
                stepUpTitle: string
                onChange: string -> unit
                onBlur: unit -> unit
                onDown: (unit -> unit) option
                onUp: (unit -> unit) option
            |})
        =
        let handleChange (e: Browser.Types.Event) = props.onChange (e.target?value: string)
        let handleBlur = fun _ -> props.onBlur ()

        // the caption is not linked to the input, so the input carries the label for a screen reader
        let inputProps =
            {|
                inputMode = "decimal"
                ``aria-label`` = props.label
            |}

        // the badge counts the steps of one button, as in a quantity field; the count is cleared 700 ms after the
        // last step, and a step of the other button starts a new count
        let downCount, setDownCount = React.useState 0
        let upCount, setUpCount = React.useState 0
        let timerRef = React.useRef (None: int option)

        React.useEffect ((fun () -> fun () -> timerRef.current |> Option.iter JS.clearTimeout), [||])

        let clearCounts () =
            timerRef.current <- None
            setDownCount 0
            setUpCount 0

        let counted step count setCount clearOther =
            fun () ->
                step ()
                clearOther 0
                setCount (count + 1)
                timerRef.current |> Option.iter JS.clearTimeout
                timerRef.current <- Some(JS.setTimeout clearCounts 700)

        let button step count setCount clearOther icon =
            let onStep =
                step
                |> Option.map (fun f -> counted f count setCount clearOther)
                |> Option.defaultValue ignore

            ClickCountingButton.View
                {|
                    disabled = step |> Option.isNone
                    count = count
                    onStep = onStep
                    icon = icon
                |}

        let down =
            button props.onDown downCount setDownCount setUpCount Mui.Icons.RemoveIcon
            |> QuantityField.slot true true "4px 0 0 4px" props.stepDownTitle

        let up =
            button props.onUp upCount setUpCount setDownCount Mui.Icons.Add
            |> QuantityField.slot true false "0 4px 4px 0" props.stepUpTitle

        let fieldSx = QuantityField.fieldSx 0 false
        let cellSx = boundCellSx props.isInvalid

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import InputBase from '@mui/material/InputBase';
        import Typography from '@mui/material/Typography';

        <Box sx={fieldSx}>
            <Typography variant="caption" color="text.secondary" sx={QuantityField.innerLabelSx}>{props.label}</Typography>
            <Box sx={QuantityField.innerRowSx}>
                {down}
                <Box sx={cellSx}>
                    <InputBase fullWidth={true} value={props.text} error={props.isInvalid} inputProps={inputProps} sx={boundInputSx} onChange={handleChange} onBlur={handleBlur} />
                </Box>
                {up}
            </Box>
        </Box>
        """


    /// The popup that sets the minimum and the maximum of the norm of a total. A field with a bound that is not
    /// a number of zero or more, or a minimum above the maximum, shows the error colour, and the norm cannot be
    /// confirmed then. The standard norm action removes a norm that was set. A minimum stepped or typed above the
    /// maximum takes the maximum with it, and a maximum below the minimum takes the minimum with it; a typed
    /// bound does so when its field loses the focus. A step never goes below 0.
    [<JSX.Component>]
    let NormDialog
        (props:
            {|
                title: string
                norm: TotalNorm
                isCustom: bool
                isBusy: bool
                getTerm: string -> Terms -> string
                onSet: TotalNorm -> unit
                onReset: unit -> unit
                onClose: unit -> unit
            |})
        =
        let context: Global.Context = React.useContext Global.context
        let boundText = boundText context.Localization
        let minText, setMinText = React.useState (props.norm.Min |> boundText)
        let maxText, setMaxText = React.useState (props.norm.Max |> boundText)
        let min = parseBound minText
        let max = parseBound maxText

        let minInvalid =
            match min, max with
            | Ok(Some mn), Ok(Some mx) -> mn > mx
            | _ -> Result.isError min

        let maxInvalid = Result.isError max
        let isValid = not minInvalid && not maxInvalid

        let handleConfirm () =
            props.onSet
                { props.norm with
                    Min = min |> Result.defaultValue None
                    Max = max |> Result.defaultValue None
                }

        let getTerm = props.getTerm
        let minimum = Terms.``Totals Minimum`` |> getTerm "Minimum"
        let maximum = Terms.``Totals Maximum`` |> getTerm "Maximum"

        let setMin value =
            setMinText (Some value |> boundText)

            match max with
            | Ok(Some mx) when mx < value -> setMaxText (Some value |> boundText)
            | _ -> ()

        let setMax value =
            setMaxText (Some value |> boundText)

            match min with
            | Ok(Some mn) when mn > value -> setMinText (Some value |> boundText)
            | _ -> ()

        // a typed bound past the other bound takes the other bound with it, as it was typed
        let handleMinBlur () =
            match min, max with
            | Ok(Some mn), Ok(Some mx) when mn > mx -> setMaxText minText
            | _ -> ()

        let handleMaxBlur () =
            match min, max with
            | Ok(Some mn), Ok(Some mx) when mx < mn -> setMinText maxText
            | _ -> ()

        let stepDown value = value - stepDownOf value |> Operators.max 0m

        let stepUp value = value + stepUpOf value

        let onDown bound set =
            match bound with
            | Ok(Some value) when value > 0m -> Some(fun () -> stepDown value |> set)
            | _ -> None

        // a step up of an empty minimum starts at 0, of an empty maximum at the minimum
        let onUp bound start set =
            match bound with
            | Ok(Some value) -> Some(fun () -> stepUp value |> set)
            | Ok None -> Some(fun () -> start |> set)
            | Error _ -> None

        let minStart = 0m
        let maxStart = min |> Result.defaultValue None |> Option.defaultValue 0m
        let stepDownTitle = Terms.``Step down`` |> getTerm "step down"
        let stepUpTitle = Terms.``Step up`` |> getTerm "step up"

        let minField =
            BoundField
                {|
                    label = minimum
                    text = minText
                    isInvalid = minInvalid
                    stepDownTitle = stepDownTitle
                    stepUpTitle = stepUpTitle
                    onChange = setMinText
                    onBlur = handleMinBlur
                    onDown = onDown min setMin
                    onUp = onUp min minStart setMin
                |}

        let maxField =
            BoundField
                {|
                    label = maximum
                    text = maxText
                    isInvalid = maxInvalid
                    stepDownTitle = stepDownTitle
                    stepUpTitle = stepUpTitle
                    onChange = setMaxText
                    onBlur = handleMaxBlur
                    onDown = onDown max setMax
                    onUp = onUp max maxStart setMax
                |}

        let action label kind onClick disabled : Components.ActionBar.Action =
            {|
                label = label
                kind = kind
                onClick = onClick
                disabled = disabled
                icon = None
                testId = None
            |}

        let actions =
            Components.ActionBar.View
                {|
                    actions =
                        [|
                            action
                                (Terms.Cancel |> getTerm "Cancel")
                                Components.ActionBar.Kind.Secondary
                                props.onClose
                                false
                            action
                                (Terms.``Totals Standard Norm`` |> getTerm "Standard norm")
                                Components.ActionBar.Kind.Secondary
                                props.onReset
                                (not props.isCustom || props.isBusy)
                            action
                                (Terms.``Ok `` |> getTerm "Ok")
                                Components.ActionBar.Kind.Primary
                                handleConfirm
                                (not isValid || props.isBusy)
                        |]
                |}

        let card =
            JSX.jsx
                $"""
            import Card from '@mui/material/Card';
            import CardHeader from '@mui/material/CardHeader';
            import CardContent from '@mui/material/CardContent';
            import CardActions from '@mui/material/CardActions';
            import Stack from '@mui/material/Stack';

            <Card variant="outlined" raised={true}>
                <CardHeader sx={popupHeaderSx} title={props.title} slotProps={popupTitleSlotProps}></CardHeader>
                <CardContent sx={popupContentSx}>
                    <Stack direction="column" spacing={3}>
                        {minField}
                        {maxField}
                    </Stack>
                </CardContent>
                <CardActions>
                    {actions}
                </CardActions>
            </Card>
            """

        Components.DialogShell.View
            {|
                isOpen = true
                onClose = props.onClose
                maxWidth = 400
                children = card
            |}


    let private editCellSx =
        {|
            width = "1.75rem"
            paddingX = 0
            whiteSpace = "nowrap"
        |}


    let private editButtonSx = {| padding = "2px" |}


    /// The pencil that opens the norm editor of a total; in the primary colour for a norm the prescriber set.
    [<JSX.Component>]
    let EditNormButton
        (props:
            {|
                label: string
                isCustom: bool
                disabled: bool
                onClick: unit -> unit
            |})
        =
        let color = if props.isCustom then "primary" else "default"
        let handleClick = fun _ -> props.onClick ()

        JSX.jsx
            $"""
        import IconButton from '@mui/material/IconButton';
        import Tooltip from '@mui/material/Tooltip';
        import EditOutlinedIcon from '@mui/icons-material/EditOutlined';

        <Tooltip title={props.label} arrow>
            <span>
            <IconButton size="small" color={color} sx={editButtonSx} aria-label={props.label} disabled={props.disabled} onClick={handleClick}>
                <EditOutlinedIcon fontSize="inherit" />
            </IconButton>
            </span>
        </Tooltip>
        """


    let private customNoticeSx = {| marginBottom = 2 |}


    // a changed value lights up, holds its colour and then fades back to the table's own background
    let private flashMs = 3000


    let private flashSx =
        createObj
            [
                "whiteSpace" ==> "nowrap"
                "paddingX" ==> 1
                "animation" ==> $"totalsFlash %i{flashMs}ms ease-out"
                "@keyframes totalsFlash"
                ==> {|
                        ``0%`` = {| backgroundColor = Mui.Styles.changedBgColor |}
                        ``40%`` = {| backgroundColor = Mui.Styles.changedBgColor |}
                        ``100%`` = {| backgroundColor = "transparent" |}
                    |}
            ]


    // the text of a cell stays on one line; the narrow padding keeps the three cards of totals within the page
    // content of a desktop screen
    let private noFlashSx =
        {|
            whiteSpace = "nowrap"
            paddingX = 1
        |}


    // the icon of the state takes only its own width, so the value and the norm keep the room of the row
    let private iconCellSx =
        {|
            width = "1.5rem"
            paddingX = 0
            whiteSpace = "nowrap"
        |}


    // the text in the colour of a severity, or in the colours of the table when there is none
    let private typoGraphy color (items: TextItem[]) =
        let variant = "body2"

        let normalSx =
            {|
                display = "inline"
                color = color |> Option.defaultValue Mui.Colors.Grey.``700``
            |}

        let boldSx =
            {|
                display = "inline"
                color = color |> Option.defaultValue Mui.Colors.BlueGrey.``700``
            |}

        let boxSx = {| display = "inline" |}

        let print item =
            match item with
            | Normal s ->
                JSX.jsx
                    $"""
                <Typography variant={variant} sx={normalSx}>{s}</Typography>
                """
            | Bold s ->
                JSX.jsx
                    $"""
                <Typography
                variant={variant}
                sx={boldSx}
                >
                <strong> {s} </strong>
                </Typography>
                """
            | Italic s ->
                JSX.jsx
                    $"""
                <Typography
                variant={variant}
                sx={normalSx}
                >
                {s}
                </Typography>
                """

        JSX.jsx
            $"""
        import Typography from '@mui/material/Typography';
        import Box from '@mui/material/Box';

        <Box sx={boxSx}>
            {items |> Array.map print |> unbox<seq<ReactElement>> |> React.Fragment}
        </Box>
        """


    // a block flex box, so the cell centres the label like the other cells; an inline box would sit on the text
    // baseline, which the icon or the empty space before the label moves up or down
    let totalLabelSx =
        {|
            display = "flex"
            alignItems = "center"
            gap = 0.75
        |}


    // keeps the labels of the rows in line when a row has no icon
    let iconSpaceSx =
        {|
            display = "inline-block"
            width = Mui.Icons.totalSize
            flexShrink = 0
        |}


    /// The icon of the total of the item; None for a total without an icon. The icon is hidden from a screen reader,
    /// because the label of the total shows next to it.
    let totalIcon item =
        match item with
        | TotalItem.Volume -> Some Mui.Icons.WaterDrop
        | TotalItem.Energy -> Some Mui.Icons.Bolt
        | TotalItem.Carbohydrate -> Some Mui.Icons.Grain
        | TotalItem.Protein -> Some Mui.Icons.EggAlt
        | TotalItem.Fat -> Some Mui.Icons.OilBarrel
        | _ -> None


    /// Shows the label of a total after the icon of its item; a total without an icon keeps the room of one.
    let totalLabel item label =
        let icon =
            match totalIcon item with
            | Some icon -> icon
            | None ->
                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box component="span" sx={iconSpaceSx} />
                """

        let text = [| Normal label |] |> typoGraphy None

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        <Box sx={totalLabelSx}>
            {icon}
            {text}
        </Box>
        """


    [<JSX.Component>]
    let View
        (props:
            {|
                source: string
                totals: Totals
                stateLabels: Components.TotalStateIcon.Labels
                // None where the norms cannot be set, such as the totals of the workbench order on the Prescribe page.
                normEdit: NormEdit option
                // the volume that is left within the volume norm; None where it is not shown and when the volume
                // reaches the minimum of the norm
                remainingVolume: TotalNorm option
                // raises or lowers the dose of the parenteral nutrition order so the volume comes within the norm, with
                // whether the button is disabled; None where no such order can be changed
                correctVolume:
                    {|
                        direction: IntakePolicy.VolumeCorrection
                        disabled: bool
                        onClick: unit -> unit
                    |} option
                getTerm: string -> Terms -> string
            |})
        =
        // the item of the row whose norm the editor shows
        let editing, setEditing = React.useState (None: TotalItem option)

        // the norm of the total of a row, when the total has a norm of a Totals row
        let normOf item =
            props.totals
            |> SharedTotals.tryFind item
            |> Option.map _.Norm
            |> Option.filter (fun norm -> norm.Name <> "")

        let context: Global.Context = React.useContext Global.context
        let isCustom = TotalsDisplay.itemIsCustom props.totals

        let seenRef = React.useRef (TotalsChangePolicy.initial props.source props.totals)
        let timerRef = React.useRef (None: int option)

        let flash, setFlash =
            React.useState
                {|
                    items = Set.empty<TotalItem>
                    revision = 0
                |}

        let observeTotals () =
            let seen, changed = seenRef.current |> TotalsChangePolicy.observe props.source props.totals

            seenRef.current <- seen

            if changed |> Array.isEmpty |> not then
                let revision = flash.revision + 1
                timerRef.current |> Option.iter JS.clearTimeout

                setFlash
                    {|
                        items = Set.ofArray changed
                        revision = revision
                    |}

                timerRef.current <-
                    JS.setTimeout
                        (fun () ->
                            setFlash
                                {|
                                    items = Set.empty
                                    revision = revision
                                |}
                        )
                        flashMs
                    |> Some

        React.useEffect (observeTotals, [| box props.source; box props.totals |])

        React.useEffect ((fun () -> fun () -> timerRef.current |> Option.iter JS.clearTimeout), [||])

        let mapRow (totals: Totals) row =
            let cell sx content =
                {|
                    sx = box sx
                    content = box content
                |}

            row
            |> Array.map (fun item ->
                let key = item |> TotalsDisplay.key
                // a total outside its target range shows its value in the colour of its severity
                let color = TotalsDisplay.itemSeverity totals item |> Mui.Styles.severityColor
                let isChanged = flash.items |> Set.contains item

                {|
                    // the revision in the key remounts a row that changes again while it fades,
                    // so the fade starts over
                    key = if isChanged then $"%s{key}-%i{flash.revision}" else key
                    cells =
                        [|
                            totalLabel item (item |> TotalsDisplay.itemLabel totals) |> cell noFlashSx
                            TotalsDisplay.itemValue totals item
                            |> typoGraphy color
                            |> cell (if isChanged then flashSx else box noFlashSx)
                            Components.TotalStateIcon.View
                                {|
                                    state = TotalsDisplay.itemState totals item
                                    labels = props.stateLabels
                                |}
                            |> cell iconCellSx
                            TotalsDisplay.itemNorm totals item |> typoGraphy None |> cell noFlashSx
                            match props.normEdit, normOf item with
                            | Some edit, Some _ ->
                                EditNormButton
                                    {|
                                        label =
                                            if isCustom item then
                                                Terms.``Totals Change Adjusted Norm``
                                                |> props.getTerm "Change the adjusted norm"
                                            else
                                                Terms.``Totals Adjust Norm`` |> props.getTerm "Adjust the norm"
                                        isCustom = isCustom item
                                        disabled = edit.isBusy
                                        onClick = fun () -> setEditing (Some item)
                                    |}
                                |> cell editCellSx
                            | _ -> ()
                        |]
                |}
            )

        let shownItems = props.totals |> TotalsDisplay.shownItems

        let columns = shownItems |> TotalsDisplay.kindColumns

        let content =
            columns
            |> Array.mapi (fun i col ->
                $"table{i + 1}", Components.BasicTable.View {| rows = mapRow props.totals col |} |> toReact
            )

        // a notice of the kind with an optional action button, above the rows; the action sends a request, so it
        // also waits while a field counts its step clicks
        let notice
            kind
            (action:
                {|
                    label: string
                    onClick: unit -> unit
                    disabled: bool
                |} option)
            message
            =
            let noticeOf action =
                Components.Notice.View
                    {|
                        kind = kind
                        title = None
                        message = message
                        action = action
                        onClose = None
                    |}

            let view =
                match action with
                | Some action ->
                    Components.CountWait.View
                        {|
                            waits = action.disabled
                            control = fun waiting -> noticeOf (Some {| action with disabled = waiting |})
                        |}
                | None -> noticeOf None

            JSX.jsx
                $"""
            import Box from '@mui/material/Box';

            <Box sx={customNoticeSx}>{view}</Box>
            """

        // the totals shown that were checked against a custom norm, so a custom norm is not overlooked
        let customNotice =
            let custom = shownItems |> TotalsDisplay.customLabels props.totals

            if custom |> Array.isEmpty then
                Unchecked.defaultof<JSX.Element>
            else
                let names = custom |> String.concat ", "

                let adjustedFor =
                    Terms.``Totals Norm Adjusted For``
                    |> props.getTerm "The norm is adjusted for this patient for"

                notice Components.Notice.Kind.Warning None $"%s{adjustedFor}: %s{names}"

        // the button that changes the dose of the parenteral nutrition order in the direction, where such an order
        // can be changed that way
        let correctAction direction label =
            match props.correctVolume with
            | Some correct when correct.direction = direction ->
                Some
                    {|
                        label = label
                        onClick = correct.onClick
                        disabled = correct.disabled
                    |}
            | _ -> None

        // the volume that is left within the volume norm while the volume is below the norm, so the prescriber
        // sees what an order still has to add
        let remainingNotice =
            match
                props.remainingVolume
                |> TotalsDisplay.remainingVolumeText context.Localization props.totals
            with
            | None -> Unchecked.defaultof<JSX.Element>
            | Some text ->
                let remaining =
                    Terms.``Totals Remaining Volume``
                    |> props.getTerm "The volume is below the norm. Volume still to add"

                let raise =
                    Terms.``Totals Raise Parenteral Nutrition``
                    |> props.getTerm "Raise the parenteral nutrition"
                    |> correctAction IntakePolicy.VolumeCorrection.Raise

                notice Components.Notice.Kind.Info raise $"%s{remaining}: %s{text}"

        // a volume above the norm is named above the rows, so it is not overlooked
        let aboveNotice =
            if props.totals |> TotalsDisplay.volumeIsAboveNorm then
                let lower =
                    Terms.``Totals Lower Parenteral Nutrition``
                    |> props.getTerm "Lower the parenteral nutrition"
                    |> correctAction IntakePolicy.VolumeCorrection.Lower

                Terms.``Totals Volume Above Norm``
                |> props.getTerm "The volume is above the norm"
                |> notice Components.Notice.Kind.Warning lower
            else
                Unchecked.defaultof<JSX.Element>

        let closeEditor () = setEditing None

        let normEditor =
            match
                props.normEdit,
                editing
                |> Option.bind (fun item -> normOf item |> Option.map (fun n -> item, n))
            with
            | Some edit, Some(item, norm) ->
                let name = item |> TotalsDisplay.itemLabel props.totals
                let unit = item |> TotalsDisplay.itemUnit props.totals

                let normTerm = Terms.``Totals Norm`` |> props.getTerm "Norm"

                NormDialog
                    {|
                        title = $"%s{normTerm} %s{name} (%s{unit})"
                        norm = norm
                        isCustom = isCustom item
                        isBusy = edit.isBusy
                        getTerm = props.getTerm
                        onSet =
                            fun norm ->
                                edit.setNorm norm
                                closeEditor ()
                        onReset =
                            fun () ->
                                edit.resetNorm norm.Name
                                closeEditor ()
                        onClose = closeEditor
                    |}
            | _ -> Unchecked.defaultof<JSX.Element>

        let isMobile = Mui.Hooks.useIsMobile ()

        if isMobile then
            Unchecked.defaultof<JSX.Element>
        else
            let sxBox =
                {|
                    paddingTop = 2
                    paddingBottom = 2
                |}

            // the cards stay on one row: each card is at least as wide as its cells on one line and grows
            // to share the row, so the bar is as wide as the page content above it; on a screen too narrow
            // for the cards the row scrolls. Each card keeps its own height, so a short card does not grow
            // to a longer one. The right padding equals the right padding of the page box in Pages/GenPres.fs, so
            // the cards end where the page content above them ends. The scrolling row also cuts off what lies
            // below it, so the bottom padding leaves room for the shadow of the tallest card
            let sxStack =
                {|
                    alignItems = "flex-start"
                    paddingRight = 1
                    paddingBottom = 0.5
                    overflowX = "auto"
                    ``& > *`` = {| flex = "1 0 auto" |}
                |}

            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            import Box from '@mui/material/Box';
            <Box sx={sxBox}>
                {remainingNotice}
                {aboveNotice}
                {customNotice}
                <Stack sx={sxStack} direction="row" spacing={3} >
                    {content |> withKey}
                </Stack>
                {normEditor}
            </Box>
            """
