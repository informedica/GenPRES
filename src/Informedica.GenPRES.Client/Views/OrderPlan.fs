namespace Views


/// Shows the order plan as a table of orders, with cells that step a quantity, removal of the checked orders, the order
/// dialog and the signing of the plan.
module OrderPlan =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Client.Core.MachinePolicies


    open Browser
    open Fable.Core
    open Fable.Core.JsInterop
    open Feliz
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open OrderPlanMachine
    open OrderContextMachine


    // the popper closes this long after the pointer has left the cell and the popper
    let private closeDelayMs = 1000


    /// A plan table cell that steps its order: shows the text and a quantity field in a popper anchored to
    /// the cell. The popper opens when the mouse pointer moves over the cell, and closes one second after the
    /// pointer has left both the cell and the popper. A click, a tap, Enter or Space on the cell opens or closes
    /// the popper; a click outside the cell and the popper closes it, and the popper has its own close button.
    /// The plan view decides which cell is open, so only one is open at a time. Clicks and keys inside the
    /// cell do not reach the row, so the order dialog does not open. The popper stays mounted while closed,
    /// so a step that still counts clicks is sent after the close.
    [<JSX.Component>]
    let PlanCell
        (props:
            {|
                text: string
                field: JSX.Element
                closeLabel: string
                isOpen: bool
                // True when the cell cannot be opened now: it is grey, and only an open popper can be closed.
                disabled: bool
                onOpen: unit -> unit
                onClose: unit -> unit
            |})
        =
        let anchor, setAnchor = React.useState<Browser.Types.Element option> None
        let closeTimer = React.useRef (None: int option)

        // A cell that is mounted anew has no anchor and so shows no popper, also when the table still has it as the
        // open cell; the handlers use isOpen, so that such a cell can be opened again.
        let isOpen = props.isOpen && anchor.IsSome

        let cancelClose () =
            closeTimer.current |> Option.iter JS.clearTimeout
            closeTimer.current <- None

        let toggle (e: Browser.Types.Event) =
            e.stopPropagation ()

            if isOpen then
                props.onClose ()
            elif not props.disabled then
                setAnchor (Some(e.currentTarget :?> Browser.Types.Element))
                props.onOpen ()

        let onKey (e: Browser.Types.KeyboardEvent) =
            if e.key = "Enter" || e.key = " " then
                e.preventDefault ()
                toggle e

        let close (e: Browser.Types.Event) =
            e.stopPropagation ()
            props.onClose ()

        let stop (e: Browser.Types.Event) = e.stopPropagation ()

        // a touch or a pen also sends pointer events, but only a mouse pointer can hover
        let isMouse (e: Browser.Types.Event) = (e?pointerType: string) = "mouse"

        let openOnHover (e: Browser.Types.Event) =
            cancelClose ()

            if isMouse e && not props.disabled && not isOpen then
                setAnchor (Some(e.currentTarget :?> Browser.Types.Element))
                props.onOpen ()

        let keepOpen (_: Browser.Types.Event) = cancelClose ()

        let closeAfterLeave (e: Browser.Types.Event) =
            if isMouse e && isOpen then
                cancelClose ()
                closeTimer.current <- Some(JS.setTimeout props.onClose closeDelayMs)

        let anchorEl = anchor |> Option.map box |> Option.defaultValue null

        // While the popper is open, a click that reaches the document closes it. A click on the cell or in the
        // popper, also in a menu that a field in the popper opens, stops at the cell and does not reach the
        // document. A cell that closes drops its close timer, so the timer cannot close a cell opened after it.
        React.useEffect (
            (fun () ->
                if isOpen then
                    let closeOutside (_: Browser.Types.Event) = props.onClose ()
                    document.addEventListener ("click", closeOutside)

                    fun () ->
                        document.removeEventListener ("click", closeOutside)
                        cancelClose ()
                else
                    ignore
            ),
            [| box isOpen |]
        )

        // a cell that can be stepped reads as a control: the text of the table in a white box with a pencil, with a
        // blue border under the pointer and while its field is open; grey while it cannot be opened. The pencil has
        // the colour of the icon of a nutrition value chip.
        let border, background, text, icon =
            if props.disabled then
                Mui.Colors.Grey.``300``, Mui.Colors.Grey.``100``, Mui.Colors.Grey.``600``, Mui.Colors.Grey.``500``
            elif isOpen then
                Mui.Colors.Blue.``700``, "white", "inherit", "primary.light"
            else
                Mui.Colors.Grey.``400``, "white", "inherit", "primary.light"

        let hover = {| borderColor = if props.disabled then border else Mui.Colors.Blue.``700`` |}

        let cellSx =
            {|
                display = "inline-flex"
                alignItems = "center"
                gap = 0.5
                paddingX = 1.25
                paddingY = 0.5
                borderRadius = 1
                border = $"1px solid %s{border}"
                backgroundColor = background
                color = text
                cursor = (if props.disabled then "default" else "pointer")
                ``& svg`` =
                    {|
                        fontSize = 16
                        color = icon
                    |}
                ``&:hover`` = hover
            |}

        // The table shows cards on a narrow screen, with the dose on the last line of a card. There the popper opens
        // above the cell, so that the dose and its mark stay visible during a step; it opens below the cell when
        // there is no room above. In the table the dose is to the right of the popper.
        let isCard = Mui.Hooks.useIsMobile ()
        let placement = if isCard then "top-start" else "bottom-start"

        let popperSx = {| zIndex = 1300 |}

        let paperSx =
            {|
                display = "flex"
                alignItems = "flex-start"
                gap = 0.5
                padding = 1
            |}

        let tabIndex = if props.disabled && not isOpen then -1 else 0

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import IconButton from '@mui/material/IconButton';
        import Paper from '@mui/material/Paper';
        import Popper from '@mui/material/Popper';

        <Box
            sx={cellSx}
            role="button"
            aria-expanded={isOpen}
            aria-disabled={props.disabled}
            tabIndex={tabIndex}
            onClick={toggle}
            onKeyDown={onKey}
            onPointerEnter={openOnHover}
            onPointerLeave={closeAfterLeave}
        >
            {props.text}{Mui.Icons.Edit}
            <Popper open={isOpen} anchorEl={anchorEl} placement={placement} keepMounted={true} sx={popperSx}>
                <Paper
                    elevation={4}
                    sx={paperSx}
                    onClick={stop}
                    onKeyDown={stop}
                    onPointerEnter={keepOpen}
                    onPointerLeave={closeAfterLeave}
                >
                    {props.field}
                    <IconButton size="small" aria-label={props.closeLabel} title={props.closeLabel} onClick={close}>
                        {Mui.Icons.Close}
                    </IconButton>
                </Paper>
            </Popper>
        </Box>
        """


    [<JSX.Component>]
    let View (props: {| appEnv: obj |}) =
        let envOrderPlan = AppEnv.asEnv<AppEnv.IOrderPlan> props.appEnv
        let orderPlan = envOrderPlan.OrderPlan
        let session = AppEnv.asEnv<AppEnv.ISession> props.appEnv
        let signing = AppEnv.asEnv<AppEnv.ISigning> props.appEnv
        let pharmacy = AppEnv.asEnv<AppEnv.IPharmacy> props.appEnv

        // Finds the context whose scenario contributes the order with this id.
        let contextOf (tp: OrderPlan) (orderId: string) =
            tp.OrderContexts
            |> Array.tryFind (fun c -> OrderContext.contribution c |> Option.exists (fun sc -> sc.Order.Id = orderId))

        // Sends an order context command to the selected context; does nothing without a selection.
        let orderContextMsg cmd =
            match orderPlan with
            | OrderPlanView.Settled(_, Some id)
            | OrderPlanView.Changing(_, Some id) -> envOrderPlan.OrderDialogCommand(id, cmd)
            | OrderPlanView.Settled(_, None)
            | OrderPlanView.Changing(_, None)
            | OrderPlanView.NoPatientData -> ()

        let localizationTerms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization

        // The dialog is open while a context is selected. It shows the selected context as the plan shows
        // it, settled or changing.
        let dialog = OrderContextView.dialog orderPlan
        let handleModalClose = fun () -> envOrderPlan.SelectContext None


        let getTerm = Global.getLocalizedTerm localizationTerms lang

        // Translates a term into the language of the user, with the English of the signing policy as fallback.
        let tr term =
            Global.getLocalizedTerm localizationTerms lang (SigningPolicy.english term) term

        // Finds the plan and the context an order comes from, by order id.
        let planContextOf id =
            match orderPlan with
            | OrderPlanView.Settled(tp, _)
            | OrderPlanView.Changing(tp, _) -> contextOf tp id |> Option.map (fun ctx -> tp, ctx)
            | OrderPlanView.NoPatientData -> None

        let lockSx =
            {|
                display = "flex"
                alignItems = "center"
                gap = 1
            |}

        // the weight of the medication name and the values in the table
        let valueWeight = 600

        // The medication name looks like a link, because a click opens the order: blue, bold and underlined
        // under the pointer.
        let medicationSx =
            {|
                display = "inline-flex"
                alignItems = "center"
                color = Mui.Colors.Blue.``800``
                fontWeight = valueWeight
                gap = 1
                // a name without spaces breaks when it is wider than the column, so it is never cut off
                overflowWrap = "anywhere"
                ``& svg`` = {| fontSize = 18 |}
                ``&:hover`` = {| textDecoration = "underline" |}
            |}

        let medicationCell (id: string) (value: string) =
            let planContext = planContextOf id

            // a linked order is marked with an arrow, under its main order
            let value =
                match planContext |> Option.bind (fun (_, ctx) -> ctx.LinkedTo) with
                | Some _ -> $"↳ %s{value}"
                | None -> value

            let lock =
                planContext
                |> Option.map (fun (tp, ctx) -> PlanContextPolicy.lock tp ctx)
                |> Option.defaultValue PlanContextPolicy.Lock.Unlocked

            let argumentationMark =
                Components.ArgumentationMark.View
                    {|
                        argumentation = planContext |> Option.bind (fun (_, ctx) -> ctx.Argumentation)
                        label = tr Terms.``Order Argumentation``
                    |}

            // A locked order shows a lock icon before the name, with the reason in a tooltip; it opens read-only.
            match lock |> PlanContextPolicy.lockTerm with
            | Some term ->
                let lockedText = tr term

                JSX.jsx
                    $"""
                    import Box from '@mui/material/Box';
                    import Tooltip from '@mui/material/Tooltip';

                    <Box sx={lockSx}>
                        <Tooltip title={lockedText}>
                            <Box sx={lockSx}>{Mui.Icons.LockIcon}<Box sx={medicationSx}>{value}</Box></Box>
                        </Tooltip>
                        {argumentationMark}
                    </Box>
                    """
            | None ->
                JSX.jsx
                    $"""
                    import Box from '@mui/material/Box';

                    <Box sx={lockSx}><Box sx={medicationSx}>{value}</Box>{argumentationMark}</Box>
                    """

        // The key of the open cell, made of the row id and the column; at most one cell is open.
        let openCell, setOpenCell = React.useState<string option> None

        // True when the cells cannot step: the plan is changing or a signature is under way.
        let cellsRest =
            match orderPlan with
            | OrderPlanView.Settled _ -> SigningPolicy.underWay signing.Signing
            | OrderPlanView.Changing _
            | OrderPlanView.NoPatientData -> true

        let fieldTexts = ViewHelpers.quantityFieldTexts getTerm

        // The mode and the label of the field that steps a value of the order in a cell, built as in the order
        // dialog; its commands go to the context of the row.
        let cellMode (ctx: OrderContext) (ord: Order) field =
            let evaluate cmd = envOrderPlan.OrderDialogCommand(ctx.Id, cmd)

            let stepable = QuantityModePolicy.Mode.Stepable

            match field with
            | QuantityModePolicy.Field.Frequency ->
                ViewHelpers.frequencyStepper
                    evaluate
                    stepable
                    Api.OrderViewCommand.SetMinScheduleFrequencyProperty
                    Api.OrderViewCommand.DecreaseScheduleFrequencyProperty
                    Api.OrderViewCommand.SetMedianScheduleFrequencyProperty
                    Api.OrderViewCommand.IncreaseScheduleFrequencyProperty
                    Api.OrderViewCommand.SetMaxScheduleFrequencyProperty,
                Terms.``Order Frequency`` |> getTerm "frequency"
            | QuantityModePolicy.Field.DoseQuantity ->
                ViewHelpers.createDoseQtyStepper
                    lang
                    evaluate
                    ord
                    Api.OrderViewCommand.SetMinOrderableDoseQuantityProperty
                    Api.OrderViewCommand.DecreaseOrderableDoseQuantityProperty
                    Api.OrderViewCommand.SetMedianOrderableDoseQuantityProperty
                    Api.OrderViewCommand.IncreaseOrderableDoseQuantityProperty
                    Api.OrderViewCommand.SetMaxOrderableDoseQuantityProperty,
                Terms.``Order Dose Quantity`` |> getTerm "dose quantity"
            | QuantityModePolicy.Field.DoseRate ->
                ViewHelpers.doseRateStepper
                    lang
                    evaluate
                    stepable
                    ord.Orderable.Dose.Rate
                    Api.OrderViewCommand.SetMinOrderableDoseRateProperty
                    Api.OrderViewCommand.DecreaseOrderableDoseRateProperty
                    Api.OrderViewCommand.SetMedianOrderableDoseRateProperty
                    Api.OrderViewCommand.IncreaseOrderableDoseRateProperty
                    Api.OrderViewCommand.SetMaxOrderableDoseRateProperty,
                Terms.``Order Drip rate`` |> getTerm "drip rate"
            | QuantityModePolicy.Field.ComponentQuantity
            | QuantityModePolicy.Field.Other -> Components.QuantityField.Fixed, ""

        // The quantity field of a cell with the mode, the label and the values given, and the severity mark of ovar.
        let quantityField (mode, label) values ovar =
            values
            |> ViewHelpers.orderFixed
                fieldTexts
                false
                cellsRest
                false
                label
                None
                ignore
                mode
                (ovar |> ViewHelpers.markOf lang)
                None

        // The quantity field of a cell that steps its own order variable.
        let cellField ctx ord (field, ovar) =
            ovar
            |> quantityField (cellMode ctx ord field) (ovar |> OrderDisplay.OrderVariable.valueTextsByIncrement lang)

        // The quantity field of the dose cell: the dose of the only dosed item, stepped through the orderable dose.
        // The dose is written with the precision of the step.
        let doseField ctx ord (step: DerivedStepPolicy.Step) dose =
            let mode, _ = cellMode ctx ord step.Field
            let label = Terms.``Continuous Medication Dose`` |> getTerm "Dose"

            dose
            |> quantityField
                (mode |> ViewHelpers.derivedMode lang step, label)
                (dose |> OrderDisplay.OrderVariable.valueTexts lang step.Precision)

        // The text of a cell with a quantity field in a popper. The key tells which cell is open.
        let poppingCell (column: PlanCellPolicy.Column) (id: string) (value: string) field =
            let key = $"%s{id}/%s{string column}"

            PlanCell
                {|
                    text = value
                    field = field
                    closeLabel = "sluiten"
                    isOpen = openCell = Some key
                    disabled = cellsRest
                    onOpen = fun () -> setOpenCell (Some key)
                    onClose = fun () -> setOpenCell None
                |}

        // A cell of a column that can step: the quantity field in a popper when the plan cell policy lets
        // the cell step, else the text.
        let steppingCell (column: PlanCellPolicy.Column) (id: string) (value: string) =
            let stepping =
                planContextOf id
                |> Option.bind (fun (tp, ctx) ->
                    PlanCellPolicy.stepable tp ctx column
                    |> Option.bind (fun fieldOf ->
                        OrderContext.contribution ctx
                        |> Option.map (fun sc -> cellField ctx sc.Order fieldOf)
                    )
                )

            match stepping with
            | Some field -> field |> poppingCell column id value
            | None -> Html.text value |> toJsx

        // The dose of an order with several dosed items looks like a link, underlined under the pointer, with a blue
        // calculation icon. The text keeps the colour of the table, or of its severity.
        let openOrderSx =
            {|
                display = "inline-flex"
                alignItems = "center"
                gap = 1
                ``& svg`` =
                    {|
                        fontSize = 18
                        color = Mui.Colors.Blue.``800``
                    |}
                ``&:hover`` = {| textDecoration = "underline" |}
            |}

        // The dose cell: a quantity field for an order with one dosed item. With several dosed items it shows the
        // calculation icon and looks like a link, because a click on the row opens the order, where the user steps
        // the dose of one item.
        let doseCell (id: string) (value: string) =
            let cellOf (tp, ctx) =
                OrderContext.contribution ctx
                |> Option.map (fun sc -> PlanCellPolicy.doseCell tp ctx, ctx, sc.Order)

            match planContextOf id |> Option.bind cellOf with
            | Some(PlanCellPolicy.DoseCell.Step(step, dose), ctx, ord) ->
                dose
                |> doseField ctx ord step
                |> poppingCell PlanCellPolicy.Column.Dose id value
            | Some(PlanCellPolicy.DoseCell.OpenOrder, _, _) ->
                JSX.jsx
                    $"""
                    import Box from '@mui/material/Box';

                    <Box sx={openOrderSx}>{Mui.Icons.CalculateIcon}{value}</Box>
                    """
            | Some(PlanCellPolicy.DoseCell.Text, _, _)
            | None -> Html.text value |> toJsx

        // one renderer for both layouts: the grid and the cards pass the row id and the value
        let rendered (cell: string -> string -> JSX.Element) =
            fun (pars: obj) -> cell (pars?id: string) (pars?value: string)

        // A value wraps at a space, after a slash or after the hyphen of a range, never inside a number: 17,5 split
        // over two lines can be misread as two numbers.
        let valueSx =
            {|
                display = "inline-flex"
                alignItems = "center"
                gap = 0.5
                fontWeight = valueWeight
            |}

        // A value of the table, in the weight of the medication name, with the severity mark after it when a value
        // that the cell checks is outside the limits of the rules. The text has the colour of the severity only when
        // the value it shows is outside those limits.
        let marked
            (column: PlanCellPolicy.Column)
            (cell: string -> string -> JSX.Element)
            (id: string)
            (value: string)
            =
            // the name of what a mark is about; none for the value the cell shows
            let markedName about =
                match about with
                | PlanCellPolicy.Marked.Shown -> None
                | PlanCellPolicy.Marked.Item name -> Some name
                | PlanCellPolicy.Marked.Time ->
                    Terms.``Order Administration time`` |> getTerm "administration time" |> Some
                | PlanCellPolicy.Marked.Rate -> Terms.``Order Drip rate`` |> getTerm "drip rate" |> Some
                | PlanCellPolicy.Marked.ItemRate name ->
                    let rate = Terms.``Order Drip rate`` |> getTerm "drip rate"
                    Some $"%s{name} %s{rate}"
                | PlanCellPolicy.Marked.Total -> Terms.``Order Total Quantity`` |> getTerm "total quantity" |> Some
                | PlanCellPolicy.Marked.Quantity name ->
                    let quantity = Terms.``Order Preparation Quantity`` |> getTerm "preparation quantity"
                    Some $"%s{name} %s{quantity}"
                | PlanCellPolicy.Marked.Concentration name ->
                    let concentration = Terms.``Order Concentration`` |> getTerm "concentration"
                    Some $"%s{name} %s{concentration}"

            let markOf marks =
                marks
                |> Array.map (fun (about, ovar) -> about |> markedName, ovar)
                |> SeverityReasonPolicy.markOfAll lang
                |> ViewHelpers.toMark

            let mark, shownMark =
                planContextOf id
                |> Option.bind (snd >> OrderContext.contribution)
                |> Option.map (fun sc ->
                    let marks = sc.Order |> PlanCellPolicy.markedBy column
                    marks |> markOf, marks |> Array.filter (fst >> PlanCellPolicy.isShown) |> markOf
                )
                |> Option.defaultValue (ViewHelpers.noMark, ViewHelpers.noMark)

            let content = value |> TextFormat.breakAfterSlash |> cell id

            let sx =
                match shownMark.severity |> Mui.Styles.severityColor with
                | Some color -> Mui.Styles.mergeSx valueSx {| color = color |}
                | None -> box valueSx

            // The test id names the column, so a browser test finds the cell within its row, whether the cell shows
            // plain text or a quantity field in a popper.
            let testId = $"plan-cell-%s{(string column).ToLowerInvariant()}"

            // The box is there with and without a mark: a cell that changes its structure is mounted anew, which
            // closes its popper during a step.
            JSX.jsx
                $"""
                import Box from '@mui/material/Box';

                <Box sx={sx} data-testid={testId}>{content}{Components.SeverityMark.View mark}</Box>
                """

        let textCell (_: string) (value: string) = Html.text value |> toJsx

        let renderMedicationCell = rendered medicationCell
        let renderRouteCell = Components.RouteCell.render

        let renderMarked column cell = cell |> marked column |> rendered

        let renderStepping column = column |> steppingCell |> marked column |> rendered

        let renderFrequencyCell = renderStepping PlanCellPolicy.Column.Frequency

        let renderQuantityCell = textCell |> renderMarked PlanCellPolicy.Column.Quantity

        let renderSolutionCell = renderStepping PlanCellPolicy.Column.Solution

        let renderDoseCell = doseCell |> renderMarked PlanCellPolicy.Column.Dose

        // The columns share the width of the table in the ratio of flex, so the table never scrolls sideways; a text
        // that does not fit wraps.
        let columns =
            [|
                {|
                    field = "id"
                    headerName = "id"
                    width = 0
                    filterable = false
                    sortable = false
                |}
                |> box
                {|
                    field = "medication"
                    headerName = Terms.``Continuous Medication Medication`` |> getTerm "Medication"
                    flex = 225
                    minWidth = 80
                    filterable = true
                    // no sort, which would part a linked order from its main order
                    sortable = false
                    renderCell = renderMedicationCell
                    renderCard = renderMedicationCell
                |}
                |> box
                {|
                    field = "route"
                    headerName = Terms.Route |> getTerm "Route"
                    flex = 100
                    minWidth = 80
                    filterable = true
                    sortable = false
                    renderCell = renderRouteCell
                    renderCard = renderRouteCell
                |}
                |> box
                {|
                    field = "frequency"
                    headerName = Terms.``Order Plan Frequency`` |> getTerm "Frequency"
                    flex = 130
                    minWidth = 80
                    filterable = false
                    sortable = false
                    renderCell = renderFrequencyCell
                    renderCard = renderFrequencyCell
                |}
                |> box
                {|
                    field = "quantity"
                    headerName = Terms.``Continuous Medication Quantity`` |> getTerm "Quantity"
                    flex = 115
                    minWidth = 80
                    filterable = false
                    sortable = false
                    renderCell = renderQuantityCell
                    renderCard = renderQuantityCell
                |}
                |> box
                {|
                    field = "solution"
                    headerName = Terms.``Continuous Medication Solution`` |> getTerm "Solution"
                    flex = 120
                    minWidth = 80
                    filterable = false
                    sortable = false
                    renderCell = renderSolutionCell
                    renderCard = renderSolutionCell
                |}
                |> box //``type`` = "number"
                {|
                    field = "dose"
                    headerName = Terms.``Continuous Medication Dose`` |> getTerm "Dose"
                    flex = 215
                    minWidth = 80
                    filterable = false
                    sortable = false
                    renderCell = renderDoseCell
                    renderCard = renderDoseCell
                |}
                |> box //``type`` = "number"
            |]

        let rows =
            match orderPlan with
            | OrderPlanView.Settled(tp, _)
            | OrderPlanView.Changing(tp, _) ->
                OrderPlan.orders tp
                |> Array.map _.Order
                |> Array.map (fun o ->
                    let textOf column = o |> PlanCellPolicy.textOf lang column

                    {|
                        cells =
                            [|
                                {|
                                    field = "id"
                                    value = $"{o.Id}"
                                |}
                                {|
                                    field = "medication"
                                    value = $"{o.Orderable.Name}"
                                |}
                                {|
                                    field = "route"
                                    value = $"{o.Route}"
                                |}
                                {|
                                    field = "frequency"
                                    value = textOf PlanCellPolicy.Column.Frequency
                                |}
                                {|
                                    field = "quantity"
                                    value = textOf PlanCellPolicy.Column.Quantity
                                |}
                                {|
                                    field = "solution"
                                    value = textOf PlanCellPolicy.Column.Solution
                                |}
                                {|
                                    field = "dose"
                                    value = textOf PlanCellPolicy.Column.Dose
                                |}
                            |]
                        actions = None
                    |}
                )
            | OrderPlanView.NoPatientData -> [||]

        let rowCreate (cells: string[]) =
            {|
                id = cells[0]
                medication = cells[1]
                route = cells[2]
                frequency = cells[3]
                quantity = cells[4]
                solution = cells[5]
                dose = cells[6]
            |}
            |> box

        // A clicked row selects the context of its order.
        let selectOrder id =
            match orderPlan with
            | OrderPlanView.Settled(tp, _)
            | OrderPlanView.Changing(tp, _) ->
                match contextOf tp id with
                | None -> Logging.error "Order not found" id
                | Some c -> envOrderPlan.SelectContext(Some c.Id)
            | OrderPlanView.NoPatientData -> ()

        // The checked rows, by order id, become the filter by context id; a main order and its linked orders
        // are checked together. Only for a settled plan, because the filter is sent to the server.
        let filterOrders ids =
            match orderPlan with
            | OrderPlanView.Settled(tp, _) ->
                ids
                |> Array.choose (fun id -> contextOf tp id |> Option.map _.Id)
                |> PlanRowPolicy.checkedRows tp
                |> envOrderPlan.FilterRows
            | OrderPlanView.NoPatientData
            | OrderPlanView.Changing _ -> ()

        // The order ids of the contexts in the filter, for the checked rows of the table.
        let selectedRows =
            match orderPlan with
            | OrderPlanView.Settled(tp, _)
            | OrderPlanView.Changing(tp, _) when tp.Filtered |> Array.isEmpty |> not ->
                OrderPlan.filtered tp
                |> Array.choose OrderContext.contribution
                |> Array.map _.Order.Id
            | _ -> [||]

        // Removing asks first: the button opens the confirm dialog, and confirming removes.
        let confirmDeleteOpen, setConfirmDeleteOpen = React.useState false

        let onDelete = fun () -> setConfirmDeleteOpen true

        // Removes the contexts in the filter, each with its order.
        let onDeleteConfirmed =
            fun () ->
                match orderPlan with
                | OrderPlanView.Settled(tp, _) -> envOrderPlan.Remove tp.Filtered
                | OrderPlanView.NoPatientData
                | OrderPlanView.Changing _ -> ()

                setConfirmDeleteOpen false

        let confirmDeleteDialog =
            Components.ConfirmDialog.View
                {|
                    isOpen = confirmDeleteOpen
                    title = Terms.``Order Plan Delete Title`` |> getTerm "Delete Selected Orders"
                    text =
                        Terms.``Order Plan Delete Text``
                        |> getTerm "The selected orders will be removed from the order plan. Do you want to continue?"
                    confirmLabel = Terms.Delete |> getTerm "Delete"
                    cancelLabel = Terms.Cancel |> getTerm "Cancel"
                    onConfirm = onDeleteConfirmed
                    onCancel = fun () -> setConfirmDeleteOpen false
                |}

        let orderContext = dialog |> Option.defaultValue OrderContextView.NoPatientData

        let nothingSelected =
            match orderPlan with
            | OrderPlanView.Settled(tp, _)
            | OrderPlanView.Changing(tp, _) -> tp.Filtered |> Array.isEmpty
            | OrderPlanView.NoPatientData -> true

        // always there with a plan, disabled without a selection, so the row above the table
        // keeps its height and the table does not move when a row is checked
        let deleteAction =
            {|
                label = Terms.Delete |> getTerm "Delete"
                kind = Components.ActionBar.Kind.Destructive
                onClick = onDelete
                disabled = nothingSelected
                icon = Some Mui.Icons.Delete
                testId = None
            |}

        // Signs the plan as shown; does nothing while the plan is changing.
        let onSign =
            fun _ ->
                match orderPlan with
                | OrderPlanView.Settled(tp, _) -> signing.Sign tp
                | OrderPlanView.NoPatientData
                | OrderPlanView.Changing _ -> ()

        // The sign button is never disabled; a click while the plan is changing does nothing.
        let signAction =
            {|
                label = tr Terms.``Signing Sign``
                kind = Components.ActionBar.Kind.Primary
                onClick = fun () -> onSign ()
                disabled = false
                icon = Some Mui.Icons.Assignment
                testId = Some "order-plan-sign"
            |}

        // Opens the last signed order plan again. Shown only when the session has a signed plan.
        let openLastSignedAction =
            SessionPatientPolicy.lastSigned session.Session
            |> Option.map (fun signed ->
                {|
                    label = tr Terms.``Session Open Last Signed``
                    kind = Components.ActionBar.Kind.Secondary
                    onClick = fun () -> session.OpenSignedPlan signed.Head.Id
                    disabled = false
                    icon = Some Mui.Icons.Restore
                    testId = None
                |}
            )

        // Opens the pharmacy dialog. Shown only when the session has a signed version.
        let pharmacyAction =
            pharmacy.Version
            |> Option.map (fun head ->
                {|
                    label =
                        Terms.``Pharmacy Open``
                        |> getTerm (PharmacyPolicy.english Terms.``Pharmacy Open``)
                    kind = Components.ActionBar.Kind.Secondary
                    onClick = fun () -> pharmacy.Open head
                    disabled = false
                    icon = Some Mui.Icons.LocalPharmacy
                    testId = Some "order-plan-pharmacy"
                |}
            )

        // The actions in one row: remove, open the last signed plan, open the pharmacy dialog, and sign.
        let actionBar =
            match orderPlan with
            | OrderPlanView.Settled(tp, _)
            | OrderPlanView.Changing(tp, _) ->
                Components.ActionBar.View
                    {|
                        actions =
                            [|
                                deleteAction
                                yield! openLastSignedAction |> Option.toArray
                                yield! pharmacyAction |> Option.toArray
                                if
                                    SigningPolicy.canSign session.Session (envOrderPlan.PlanDifferences tp) tp
                                    && not envOrderPlan.PlanBehind
                                then
                                    signAction
                            |]
                    |}
            | OrderPlanView.NoPatientData -> null

        // The record has a newer plan than the one this session shows. The bar says who signed it and when,
        // and offers to open it. Nothing is blocked here; signing an older version is refused.
        let newerPlanBar =
            match session.NewerPlan with
            | Some head ->
                let bar =
                    Components.Notice.View
                        {|
                            kind = Components.Notice.Kind.Warning
                            title = None
                            message = SigningPolicy.newerPlanSentence tr head
                            action =
                                Some
                                    {|
                                        label = tr Terms.``Session Open Newest``
                                        onClick = fun () -> session.OpenSignedPlan head.Id
                                        // Opening changes every page, so it waits while any request is out.
                                        disabled = (AppEnv.asEnv<AppEnv.IBusy> props.appEnv).Any
                                    |}
                            onClose = None
                        |}

                JSX.jsx
                    $"""
                <Box sx={ {| marginTop = 2 |} }>
                    {bar}
                </Box>
                """
            | None -> null

        // The editing of the order dialog under the plan context policy: the fields it allows, or nothing
        // when the context is locked.
        let editing =
            match orderPlan with
            | OrderPlanView.Settled(tp, Some id)
            | OrderPlanView.Changing(tp, Some id) -> PlanContextPolicy.editingOf tp id
            | OrderPlanView.Settled(_, None)
            | OrderPlanView.Changing(_, None)
            | OrderPlanView.NoPatientData -> PlanContextPolicy.Editing.PlanContext PlanContextPolicy.DoseShare.Fixed

        let signDialog = SignDialog.View {| appEnv = props.appEnv |}

        // the order whose dialog is open, by its id as the table's rows carry it
        let markedRow =
            dialog
            |> Option.bind OrderContextView.context
            |> Option.bind OrderContext.contribution
            |> Option.map _.Order.Id

        let responsiveTable =
            Components.ResponsiveTable.View
                {|
                    hideFilter = true
                    columns = columns
                    rows = rows
                    rowCreate = rowCreate
                    height = "100%"
                    onRowClick = selectOrder
                    markedRow = markedRow
                    checkboxSelection = true
                    checkboxNameField = Some "medication"
                    selectedRows = selectedRows
                    uncheckableRows = [||]
                    onSelectChange = filterOrders
                    showToolbar = true
                    showFooter = true
                    growRows = true
                    onPrint = None
                    selectedFilter = None
                    onFilterChange = None
                    // no column filter on the plan, so no label to show
                    filterLabel = ""
                    searchLabel = ""
                    actions = None
                |}

        let orderView =
            Order.View
                {|
                    editing = editing
                    orderContext = orderContext
                    command = orderContextMsg
                    restoreOrderScenario = envOrderPlan.RestoreField
                    closeOrder = handleModalClose
                    busy = (AppEnv.asEnv<AppEnv.IPageBusy> props.appEnv).Page Global.Pages.OrderPlan
                    localizationTerms = localizationTerms
                |}

        let orderDialog = if dialog.IsSome then orderView else null

        // the bars above the table keep their height and the table takes what is left, so the
        // grid's footer stays above the totals bar instead of being pushed below the page
        let sxPlan =
            {|
                height = "100%"
                display = "flex"
                flexDirection = "column"
            |}

        let sxBars = {| flexShrink = 0 |}

        let patientNotice =
            Components.PatientNotice.View
                {|
                    appEnv = props.appEnv
                    needs = PatientReadinessPolicy.Needs.Calculation
                |}

        let sxTable =
            {|
                flex = 1
                minHeight = 0
            |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';

        <Box sx={sxPlan}>
            <Box sx={sxBars}>
                {patientNotice}
                {newerPlanBar}
                {actionBar}
            </Box>
            <Box sx={sxTable} data-testid="order-plan-table">
                {responsiveTable}
            </Box>
            {orderDialog}
            {confirmDeleteDialog}
            {signDialog}
        </Box>
        """
