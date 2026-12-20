namespace Views


/// Shows the prescribe page: the medication filters, the matching order scenarios, the orders the link rules offer and
/// the order dialog.
module Prescribe =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines

    open Fable.Core
    open Feliz
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open OrderPlanMachine
    open OrderContextMachine


    let private textCellSx =
        {|
            paddingTop = 1
            paddingRight = 2
            whiteSpace = "normal"
        |}


    // A block in a line of several blocks stays on one line; otherwise the empty last column would
    // squeeze it to its narrowest width.
    let private blockCellSx =
        {|
            paddingTop = 1
            paddingRight = 2
            whiteSpace = "nowrap"
        |}


    // The empty last column takes the extra width that a notice adds, so the text columns stay as wide as
    // their blocks. An automatic table layout would otherwise spread the extra width of a spanning cell
    // over the columns it spans.
    let private fillerCellSx =
        {|
            width = "100%"
            borderBottom = 0
        |}


    let private textTableContainerSx = {| overflowX = "auto" |}


    /// The margin of the notice that asks to choose the preparation first, on the side of the card content.
    let private preparationNoticeSx = {| marginX = 1 |}


    let private textTableSx =
        {|
            tableLayout = "auto"
            width = "auto"
        |}


    /// Renders an order text, such as the prescription of a scenario, as table rows: one row per line and
    /// one cell per block. On a phone the blocks of a line run together. A line of a single block, such as
    /// a notice, spans all columns and the empty last column, so its width does not widen the other
    /// columns. A line of more than one block is padded with empty cells and ends with the empty last column.
    let textRows isMobile (text: TextBlock[][]) =
        let text = if isMobile then text |> TextBlockDisplay.flatten else text

        let columns = text |> Array.map Array.length |> Array.fold max 1

        let filler =
            JSX.jsx
                $"""
            import TableCell from '@mui/material/TableCell';
            <TableCell key="filler" sx={fillerCellSx} />
            """

        let cells row =
            let span, cellSx =
                match row |> Array.length, columns with
                | 1, 1 -> 1, textCellSx
                | 1, _ -> columns + 1, textCellSx
                | _ -> 1, blockCellSx

            let blocks =
                row
                |> Array.mapi (fun i cell ->
                    JSX.jsx
                        $"""
                    import TableCell from '@mui/material/TableCell';
                    <TableCell key={i} colSpan={span} sx={cellSx}>
                        {cell |> Mui.TypoGraphy.fromTextBlock}
                    </TableCell>
                    """
                )

            // A shorter line is padded to all columns, so its empty last column is the last column of the table.
            let padding =
                Array.init
                    (columns - (row |> Array.length))
                    (fun i ->
                        let key = $"pad-%i{i}"

                        JSX.jsx
                            $"""
                    import TableCell from '@mui/material/TableCell';
                    <TableCell key={key} sx={blockCellSx} />
                    """
                    )

            if row |> Array.length > 1 then
                Array.concat [ blocks; padding; [| filler |] ]
            else
                blocks

        text
        |> Array.mapi (fun i row ->
            JSX.jsx
                $"""
                import TableRow from '@mui/material/TableRow';
                <TableRow key={i} sx={ {| border = 0 |} } >
                    {cells row}
                </TableRow>
            """
        )


    /// An order text as a table of its own, as an offer shows its prescription.
    let textTable isMobile (text: TextBlock[][]) =
        let rows = textRows isMobile text

        JSX.jsx
            $"""
        import Table from '@mui/material/Table';
        import TableBody from '@mui/material/TableBody';
        import TableContainer from '@mui/material/TableContainer';
        <TableContainer sx={textTableContainerSx} >
            <Table padding="none" size="small" sx={textTableSx} >
                <TableBody>
                    {rows}
                </TableBody>
            </Table>
        </TableContainer>
        """


    /// A table row without borders, as the name row of an item of the scenario card.
    let private tableRowSx =
        {|
            border = 0
            ``& td`` = {| borderBottom = 0 |}
        |}


    let private labelSx =
        {|
            display = "flex"
            alignItems = "center"
            gap = 1
        |}


    /// Shows the preparation of a scenario as an item of the scenario card, with a button beside the name that
    /// opens or folds the text. The item starts folded and opens only when the user opens it. The button marks a
    /// folded item with a preparation value still to be chosen.
    [<JSX.Component>]
    let private PreparationItem
        (props:
            {|
                icon: JSX.Element
                label: string
                scenario: OrderScenario
                isMobile: bool
            |})
        =
        let ord = props.scenario.Order

        let fold, setFold = React.useState (SectionFoldPolicy.initial false)

        let isOpen = fold |> SectionFoldPolicy.isOpen

        let rows =
            if isOpen then
                textRows props.isMobile props.scenario.Preparation
            else
                [||]

        let pending =
            fold
            |> SectionFoldPolicy.preparationPending (ord |> SectionFoldPolicy.preparationVariables None None)

        let toggle = fun () -> setFold (fold |> SectionFoldPolicy.toggle)

        let foldButton =
            Components.FoldButton.View
                {|
                    label = props.label
                    isOpen = isOpen
                    pending = pending
                    onToggle = toggle
                |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import ListItem from '@mui/material/ListItem';
        import ListItemIcon from '@mui/material/ListItemIcon';
        import Table from '@mui/material/Table';
        import TableBody from '@mui/material/TableBody';
        import TableCell from '@mui/material/TableCell';
        import TableContainer from '@mui/material/TableContainer';
        import TableRow from '@mui/material/TableRow';

        <ListItem>
            <ListItemIcon>
                {props.icon}
            </ListItemIcon>
            <TableContainer sx={textTableContainerSx} >
                <Table padding="none" size="small" sx={textTableSx} >
                    <TableBody>
                        <TableRow sx={tableRowSx} >
                            <TableCell >
                                <Box sx={labelSx} >
                                    {props.label}
                                    {foldButton}
                                </Box>
                            </TableCell>
                        </TableRow >
                        {rows}
                    </TableBody>
                </Table>
            </TableContainer>
        </ListItem>
        """


    /// An order that the link rules offer with the order of the workbench: its name and dose type with a
    /// switch to turn it on. While it is on, it shows the form filter and, when it is narrowed to one
    /// scenario, its prescription. The dose is changed after prescribing, in the order dialog of the plan.
    [<JSX.Component>]
    let private OfferView
        (props:
            {|
                offer: LinkedOffer
                index: int
                envOrderContext: AppEnv.IOrderContext
                formLabel: string
                noticeTr: Terms -> string
                isMobile: bool
                busy: bool
            |})
        =
        let ctx = props.offer.Context

        let formChange picked =
            PickPolicy.filterCommand OrderContext.Form ctx.Filter.Forms picked
            |> ViewHelpers.sendPick (fun cmd -> props.envOrderContext.OfferCommand(props.index, cmd)) picked

        let formFilter =
            if
                FieldOpenPolicy.offerFilter OrderContext.Form
                && ctx.Filter.Forms |> Array.isEmpty |> not
            then
                ctx.Filter.Forms
                |> Array.map (fun f -> f, f)
                |> Components.FilterSelect.scrollWhen (not props.busy) props.formLabel ctx.Filter.Form formChange
            else
                null

        let prescription =
            match ctx.Scenarios with
            | [| sc |] ->
                sc
                |> ScenarioNoticePolicy.prescription props.noticeTr
                |> textTable props.isMobile
            | _ -> null

        let controls =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            <Stack direction="column" spacing={1}>
                {formFilter}
                {prescription}
            </Stack>
            """

        Components.OfferSwitch.View
            {|
                name = OrderContextText.offerName ctx
                switch = props.offer.Switch
                disabled = props.busy
                onTurn = fun switch -> props.envOrderContext.TurnOffer(props.index, switch)
                controls = controls
            |}


    [<JSX.Component>]
    let View (props: {| appEnv: obj |}) =
        let envOrderContext = AppEnv.asEnv<AppEnv.IOrderContext> props.appEnv
        let orderContext = envOrderContext.OrderContext
        let orderContextMsg = envOrderContext.OrderContextMsg
        let envOrderPlan = AppEnv.asEnv<AppEnv.IOrderPlan> props.appEnv
        let orderPlan = envOrderPlan.OrderPlan
        let draft = (AppEnv.asEnv<AppEnv.IPatient> props.appEnv).Draft

        let localizationTerms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization
        let isMobile = Mui.Hooks.useIsNarrow ()

        let getTerm = Global.getLocalizedTerm localizationTerms lang

        // Translates a notice on an order, with the English of the notice policy as fallback.
        let noticeTr term = term |> getTerm (ScenarioNoticePolicy.english term)

        // True while a request that changes the page is out; the dialog and the offers wait for it.
        let busy = (AppEnv.asEnv<AppEnv.IPageBusy> props.appEnv).Page Global.Pages.Prescribe

        // The filters skip a render when their values stay the same, so their handlers read the order context of the
        // latest render and not the one of the render that made them.
        let latestOrderContext = Components.Memo.useStableFn (fun () -> orderContext)

        // Sends a pick as its position in the options of the field, and an emptied field as a clear. A value
        // the field does not offer is a bug: it is logged and not sent.
        let pick buildCommand (options: OrderContext -> 'a[]) (picked: 'a option) =
            match latestOrderContext () with
            | OrderContextView.Settled pr
            | OrderContextView.Refused(pr, _) ->
                buildCommand (pr |> options) picked
                |> ViewHelpers.sendPick orderContextMsg picked
            | _ -> ()

        let filterPick field options picked = pick (PickPolicy.filterCommand field) options picked

        let indicationChange s = filterPick OrderContext.Indication _.Filter.Indications s

        let medicationChange s = filterPick OrderContext.Generic _.Filter.Generics s

        let routeChange s = filterPick OrderContext.Route _.Filter.Routes s

        let formChange s = filterPick OrderContext.Form _.Filter.Forms s

        let diluentChange s = pick PickPolicy.diluentCommand _.Filter.Diluents s

        let componentsChange (cs: string[]) =
            match latestOrderContext () with
            | OrderContextView.Settled pr
            | OrderContextView.Refused(pr, _) ->
                let ns = cs |> Array.choose (fun c -> pr.Filter.Components |> Array.tryFindIndex ((=) c))

                if ns.Length = cs.Length then
                    orderContextMsg (Api.OrderViewCommand.SetNthComponentsProperty ns)
                else
                    Logging.warning "components the field does not offer are not sent" cs
            | _ -> ()

        let doseTypeChange s =
            filterPick OrderContext.DoseType _.Filter.DoseTypes (s |> Option.map DoseTypeText.doseTypeFromString)

        let clear () =
            match latestOrderContext () with
            | OrderContextView.Settled _
            | OrderContextView.Refused _ -> orderContextMsg Api.OrderViewCommand.ClearAllFilterProperty
            | _ -> ()

        // The dialog is open while a scenario is selected.
        let dialog = envOrderContext.Dialog
        let handleModalClose = fun () -> envOrderContext.SelectScenario None

        // The reset button clears all filters. It is an outlined secondary button, because it discards what
        // the user built and must not be where the user clicks by default.
        let resetBar =
            Components.ActionBar.View
                {|
                    actions =
                        [|
                            {|
                                label = Reset |> getTerm "Reset"
                                kind = Components.ActionBar.Kind.Secondary
                                onClick = clear
                                disabled = false
                                icon = Some Mui.Icons.RefreshIcon
                                testId = None
                            |}
                        |]
                |}


        // The whole page is disabled while the workbench changes, so the selects do not disable themselves.
        let select = Components.FilterSelect.scroll

        let multiSelect lbl selected dispatch xs =
            Components.MultiPickField.View
                {|
                    label = lbl
                    options = xs
                    selected = selected
                    onChange = dispatch
                    isLoading = false
                    enabled = true
                |}

        let responsiveFilter = Components.FilterSelect.responsive isMobile

        // A filter in a box with a test id that names the filter for the browser tests, since the filter has no id
        // that stays the same in every language. The box takes no space of its own, so the filter keeps its place
        // in the row. The row spaces the filters with a flex gap, because the box has no margin to space them with.
        let hookSx = {| display = "contents" |}

        let testHook testId filter =
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            <Box sx={hookSx} data-testid={testId}>{filter}</Box>
            """

        // Says above the selects what the patient data lacks for the dose rules: no patient yet, no measured
        // or estimated weight or height, or no age, without which no dose rule with an age bound applies.
        let notice =
            Components.PatientNotice.View
                {|
                    appEnv = props.appEnv
                    needs = PatientReadinessPolicy.Needs.Calculation
                |}

        let noticeSx = {| margin = 1 |}

        // The server refused the picks, so no dose can be shown. The notice says why, and the picks stay
        // above it for the user to change. A patient without a weight or a height gets no second notice,
        // because the notice above already says what to enter.
        let refusalNotice =
            match orderContext with
            | OrderContextView.Refused(ctx, refusal) ->
                let tr (term: Terms) = term |> getTerm (OrderContextRefusalPolicy.english term)

                match OrderContextRefusalPolicy.notice tr ctx refusal with
                | None -> null
                | Some words ->
                    let notice =
                        Components.Notice.View
                            {|
                                kind = Components.Notice.Kind.Warning
                                title = Some words.Title
                                message = words |> OrderContextRefusalPolicy.message
                                action = None
                                onClose = None
                            |}

                    JSX.jsx
                        $"""
                    <Box sx={noticeSx}>{notice}</Box>
                    """
            | _ -> null

        // One change to the plan at a time: while the plan is busy a click on Prescribe would be lost.
        let planBusy =
            match orderPlan with
            | OrderPlanView.Settled _ -> false
            | OrderPlanView.NoPatientData
            | OrderPlanView.Changing _ -> true

        let displayScenario (pr: OrderContext) med (sc: OrderScenario) =
            if med |> Option.isNone then
                null
            else
                let caption =
                    // the access of the preparation, with the same label as in the patient panel
                    let access =
                        sc.Access
                        |> Option.map (
                            PatientText.accessText (Terms.``Patient Enteral Tube`` |> getTerm "Enteral tube")
                        )
                        |> Option.map (fun s -> $" (%s{s})")
                        |> Option.defaultValue ""

                    let renal =
                        sc.RenalRule
                        |> Option.map (fun s ->
                            let text =
                                Terms.``Prescribe Renal Adjustment``
                                |> getTerm "dose adjustment according to {0}"
                                |> TermText.fill [ s ]

                            $" (%s{text})"
                        )
                        |> Option.defaultValue ""

                    let reconstitution =
                        sc.Reconstitution
                        |> Option.map (fun s -> $" in %s{s}")
                        |> Option.defaultValue ""

                    let predilution = sc.Predilution |> Option.map (fun s -> $", %s{s}") |> Option.defaultValue ""

                    $"{sc.Form}{reconstitution}{predilution}{access}{renal}"

                let onClick (sc: OrderScenario) =
                    match pr.Scenarios |> Array.tryFindIndex (fun x -> x.Order.Id = sc.Order.Id) with
                    | Some n -> orderContextMsg (Api.OrderViewCommand.SelectNthOrderScenario n)
                    | None -> ()

                // Adds the order of the scenario to the plan; does nothing while the plan is not settled. The
                // page switches to the plan at the click, and the workbench is emptied when the order is added.
                let prescribe () =
                    match orderPlan with
                    | OrderPlanView.Settled _ -> envOrderPlan.Add sc.Order.Id
                    | _ -> ()

                // the plan holds this order already: the server would refuse it
                let inPlan = orderPlan |> OrderPlanView.hasOrder sc.Order.Id

                // Disabled while the plan is busy, when the plan has the order already, or when the order
                // context is not prescribable, such as with an offer turned on that is not narrowed to one scenario
                // or an order whose preparation is not solved.
                let prescribeDisabled = planBusy || inPlan || not (envOrderContext.Prescribable sc.Order.Id)

                // Selects the scenario and narrows the workbench to it, which calculates it.
                let handleEditClick () =
                    envOrderContext.SelectScenario(Some sc.Order.Id)
                    onClick sc

                let headerSx =
                    {|
                        backgroundColor = Mui.Styles.headerBgColor
                        padding = 1
                        borderRadius = 1
                        display = "flex"
                        alignItems = "center"
                        gap = 1
                    |}

                let argumentationMark =
                    Components.ArgumentationMark.View
                        {|
                            argumentation = pr.Argumentation
                            label = Terms.``Order Argumentation`` |> getTerm "Argumentation"
                        |}

                let listSx =
                    {|
                        width = "100%"
                        maxWidth = 1200
                        bgcolor = Mui.Colors.Grey.``50``
                    |}

                let item key icon prim (sec: TextBlock[][]) =
                    let rows = textRows isMobile sec

                    JSX.jsx
                        $"""
                    import Table from '@mui/material/Table';
                    import TableBody from '@mui/material/TableBody';
                    import TableCell from '@mui/material/TableCell';
                    import TableContainer from '@mui/material/TableContainer';
                    import TableRow from '@mui/material/TableRow';

                    <ListItem key={key} >
                        <ListItemIcon>
                            {icon}
                        </ListItemIcon>
                        <TableContainer sx={textTableContainerSx} >
                            <Table padding="none" size="small" sx={textTableSx} >
                                <TableBody>
                                    <TableRow sx={tableRowSx} >
                                        <TableCell >
                                            {prim}
                                        </TableCell>
                                    </TableRow >
                                    {rows}
                                </TableBody>
                            </Table>
                        </TableContainer>
                    </ListItem>
                    """

                // Keyed by the order of the scenario, so another scenario starts by the rule again.
                let preparation =
                    let key = $"preparation-%s{sc.Order.Id}"

                    let view =
                        PreparationItem
                            {|
                                icon = Mui.Icons.Vaccines
                                label = Terms.``Prescribe Preparation`` |> getTerm "Preparation"
                                scenario = sc
                                isMobile = isMobile
                            |}

                    JSX.jsx
                        $"""
                    import React from 'react';
                    <React.Fragment key={key}>{view}</React.Fragment>
                    """

                let content =
                    JSX.jsx
                        $"""
                    <React.Fragment>
                        <Typography variant="h6" sx={headerSx} >
                            {caption}{argumentationMark}
                        </Typography>
                        <List sx={listSx}>
                            {[|
                                 item
                                     "prescription"
                                     Mui.Icons.Notes
                                     (Terms.``Prescribe Prescription`` |> getTerm "Prescription")
                                     (sc |> ScenarioNoticePolicy.prescription noticeTr)
                                 if sc.Preparation |> Array.length > 0 then
                                     preparation
                                 item
                                     "administration"
                                     Mui.Icons.MedicationLiquid
                                     (Terms.``Prescribe Administration`` |> getTerm "Administration")
                                     sc.Administration
                             |]
                             |> unbox<seq<ReactElement>>
                             |> React.Fragment}
                        </List>
                    </React.Fragment>
                    """

                // Asks to choose the preparation once the dose is chosen and the preparation is still not
                // solved, the reason the prescribe button is disabled.
                let preparationNotice =
                    match sc.Order |> ScenarioNoticePolicy.preparationNotice with
                    | Some term ->
                        let notice =
                            Components.Notice.View
                                {|
                                    kind = Components.Notice.Kind.Info
                                    title = None
                                    message = term |> noticeTr
                                    action = None
                                    onClose = None
                                |}

                        JSX.jsx
                            $"""
                        import Box from '@mui/material/Box';
                        <Box sx={preparationNoticeSx}>{notice}</Box>
                        """
                    | None -> null

                let actions =
                    Components.ActionBar.View
                        {|
                            actions =
                                [|
                                    {|
                                        label = Edit |> getTerm "Edit"
                                        kind = Components.ActionBar.Kind.Secondary
                                        onClick = handleEditClick
                                        disabled = false
                                        icon = Some Mui.Icons.CalculateIcon
                                        testId = None
                                    |}
                                    Components.ActionBar.prescribe getTerm prescribe prescribeDisabled
                                |]
                        |}

                JSX.jsx
                    $"""
                import React from 'react';
                import Card from '@mui/material/Card';
                import CardActions from '@mui/material/CardActions';
                import CardContent from '@mui/material/CardContent';
                import Typography from '@mui/material/Typography';
                import Box from '@mui/material/Box';
                import List from '@mui/material/List';
                import ListItem from '@mui/material/ListItem';
                import Divider from '@mui/material/Divider';
                import ListItemText from '@mui/material/ListItemText';
                import ListItemIcon from '@mui/material/ListItemIcon';
                import Avatar from '@mui/material/Avatar';
                import Typography from '@mui/material/Typography';

                <Box sx={ {| height = "100%" |} } >
                    <Card sx={ {| padding = 0 |} }>
                        <CardContent sx={ {| padding = 0 |} }>
                            {content}
                        </CardContent>
                        {preparationNotice}
                        <CardActions>
                            {actions}
                        </CardActions>
                    </Card>
                </Box>
                """

        let stackDirection = if isMobile then "column" else "row"

        // In a row, typed and scroll filters differ in height, so their input lines meet only at the bottom.
        let stackSx = {| alignItems = if isMobile then "stretch" else "flex-end" |}

        // The orders the link rules offer with the order of the workbench, each with its switch.
        let offers =
            let formLabel = Terms.Form |> getTerm "Form"

            envOrderContext.Offers
            |> Array.mapi (fun i offer ->
                OfferView
                    {|
                        offer = offer
                        index = i
                        envOrderContext = envOrderContext
                        formLabel = formLabel
                        noticeTr = noticeTr
                        isMobile = isMobile
                        busy = busy
                    |}
            )
            |> unbox<seq<ReactElement>>
            |> React.Fragment

        // The cards of the scenarios and the offers.
        let scenarios () =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            <Stack direction="column" spacing={1} >
                {match orderContext with
                 | OrderContextView.Settled pr
                 | OrderContextView.Refused(pr, _)
                 | OrderContextView.Changing pr ->
                     pr.Scenarios
                     |> Array.map (displayScenario pr pr.Filter.Generic)
                     |> unbox<seq<ReactElement>>
                     |> React.Fragment
                 | OrderContextView.NoPatientData -> Seq.empty<ReactElement> |> React.Fragment}
                {offers}
            </Stack>
            """

        // The heading, the filters and the reset button; the scenarios follow them in the same stack.
        let filters () =
            JSX.jsx
                $"""
            import CardContent from '@mui/material/CardContent';
            import Typography from '@mui/material/Typography';
            import Stack from '@mui/material/Stack';

            <React.Fragment>
                    <Typography sx={ {| fontSize = 14 |} } color="text.secondary" >
                        {Terms.``Prescribe Scenarios`` |> getTerm "Medication scenarios"}
                    </Typography>
                    {match orderContext with
                     | OrderContextView.Settled pr
                     | OrderContextView.Refused(pr, _)
                     | OrderContextView.Changing pr -> pr.Filter.Indication, pr.Filter.Indications
                     | OrderContextView.NoPatientData -> None, [||]
                     |> fun (sel, items) ->
                         let lbl = Terms.``Prescribe Indications`` |> getTerm "Indications"

                         items
                         |> responsiveFilter lbl sel indicationChange
                         |> testHook "prescribe-indication"}
                    <Stack direction={stackDirection} sx={stackSx} spacing={if isMobile then 1 else 3} useFlexGap >
                        {match orderContext with
                         | OrderContextView.Settled pr
                         | OrderContextView.Refused(pr, _)
                         | OrderContextView.Changing pr -> pr.Filter.Generic, pr.Filter.Generics
                         | OrderContextView.NoPatientData -> None, [||]
                         |> fun (sel, items) ->
                             let lbl = Terms.``Prescribe Medications`` |> getTerm "Medications"

                             items
                             |> responsiveFilter lbl sel medicationChange
                             |> testHook "prescribe-medication"

                }
                        {match orderContext with
                         | OrderContextView.Settled pr
                         | OrderContextView.Refused(pr, _)
                         | OrderContextView.Changing pr -> pr.Filter.Route, pr.Filter.Routes
                         | OrderContextView.NoPatientData -> None, [||]
                         |> fun (sel, items) ->
                             let lbl = Terms.``Prescribe Routes`` |> getTerm "Routes"

                             items |> responsiveFilter lbl sel routeChange |> testHook "prescribe-route"

                }
                        {match orderContext with
                         | OrderContextView.Settled ctx
                         | OrderContextView.Refused(ctx, _)
                         | OrderContextView.Changing ctx when
                             ctx.Filter.Forms |> Array.length >= 1
                             && (not isMobile || ctx.Scenarios |> Array.length <> 1)
                             ->
                             ctx.Filter.Form, ctx.Filter.Forms
                         | _ -> None, [||]
                         |> fun (sel, items) ->
                             let lbl = Terms.Form |> getTerm "Form"

                             if items |> Array.isEmpty then
                                 null
                             else
                                 items
                                 |> Array.map (fun s -> s, s)
                                 |> select lbl sel formChange
                                 |> testHook "prescribe-form"}
                        {match orderContext with
                         | OrderContextView.Settled pr
                         | OrderContextView.Refused(pr, _)
                         | OrderContextView.Changing pr when
                             pr.Filter.Indication.IsSome
                             && pr.Filter.Generic.IsSome
                             && pr.Filter.Route.IsSome
                             && pr.Filter.Diluents |> Array.length > 1
                             && pr.Scenarios |> Array.length = 1
                             ->

                             let sel = pr.Filter.Diluent
                             let items = pr.Filter.Diluents
                             let lbl = Terms.Diluent |> getTerm "Diluent"

                             items
                             |> Array.map (fun s -> s, s)
                             |> select lbl sel diluentChange
                             |> testHook "prescribe-diluent"

                         | _ -> null}
                        {match orderContext with
                         | OrderContextView.Settled pr
                         | OrderContextView.Refused(pr, _)
                         | OrderContextView.Changing pr when
                             pr.Filter.Indication.IsSome
                             && pr.Filter.Generic.IsSome
                             && pr.Filter.Route.IsSome
                             && pr.Filter.Components |> Array.length > 1
                             && pr.Scenarios |> Array.length = 1
                             ->

                             let items = pr.Filter.Components
                             let lbl = Terms.Components |> getTerm "Components"

                             // every option is checked only when no selection is made
                             let sel =
                                 match pr.Filter.SelectedComponents with
                                 | ComponentSelection.AllComponents -> items
                                 | ComponentSelection.Selected cs -> cs |> List.toArray

                             items
                             |> Array.map (fun s -> s, s)
                             |> multiSelect lbl sel componentsChange
                             |> testHook "prescribe-components"

                         | _ -> null}
                        {match orderContext with
                         | OrderContextView.Settled pr
                         | OrderContextView.Refused(pr, _)
                         | OrderContextView.Changing pr when
                             pr.Filter.Indication.IsSome
                             && pr.Filter.Generic.IsSome
                             && pr.Filter.Route.IsSome
                             ->
                             let sel = pr.Filter.DoseType |> Option.map DoseTypeText.doseTypeToString
                             let items = pr.Filter.DoseTypes
                             let lbl = Terms.``Dose Types`` |> getTerm "Dose types"

                             items
                             |> Array.map (fun s -> s |> DoseTypeText.doseTypeToString, s |> DoseTypeText.doseTypeToDescription)
                             |> select lbl sel doseTypeChange
                             |> testHook "prescribe-dose-type"

                         | _ -> null}
                    </Stack>
                    <Box sx={ {| marginTop = 2 |} }>
                        {resetBar}
                    </Box>
            </React.Fragment>
            """

        let shownContext = orderContext |> OrderContextView.context

        // The filters render again only when the filter, the number of scenarios, the language or the width changes,
        // so a step in the order dialog does not render them.
        let filtersView =
            Components.Memo.View
                [
                    [|
                        box (
                            shownContext
                            |> Option.map (fun ctx -> ctx.Filter, ctx.Scenarios |> Array.length)
                        )
                        box localizationTerms
                        box lang
                        box isMobile
                    |]
                ]
                filters

        // While the order dialog is open, the scenarios behind it show the values from when the dialog opened, and
        // render again when the dialog closes. Otherwise they render again when a value they show changes.
        let scenariosView =
            // Whether the plan holds the order of each scenario, and whether the order can be prescribed.
            let prescribeStates =
                shownContext
                |> Option.map (fun ctx ->
                    ctx.Scenarios
                    |> Array.map (fun sc ->
                        orderPlan |> OrderPlanView.hasOrder sc.Order.Id, envOrderContext.Prescribable sc.Order.Id
                    )
                )
                |> Option.defaultValue [||]

            // The memo compares the length of the dependencies too, so the change from the full list to the empty list
            // renders the scenarios when the dialog opens, and the change back renders them when it closes.
            let deps =
                if dialog.IsSome then
                    [||]
                else
                    [|
                        box shownContext
                        box planBusy
                        box prescribeStates
                        box envOrderContext.Offers
                        box (envOrderContext.Offers |> Array.isEmpty |> not && busy)
                        box localizationTerms
                        box lang
                        box isMobile
                    |]

            Components.Memo.View [ deps ] scenarios

        let cards =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';

            <Stack direction="column" spacing={if isMobile then 1 else 3}>
                {filtersView}
                {scenariosView}
            </Stack>
            """

        let orderView =
            Order.View
                {|
                    editing = PlanContextPolicy.Editing.Workbench
                    orderContext = dialog |> Option.defaultValue OrderContextView.NoPatientData
                    command = orderContextMsg
                    restoreOrderScenario = envOrderContext.RestoreField
                    closeOrder = handleModalClose
                    busy = busy
                    localizationTerms = localizationTerms
                |}

        let orderDialog = if dialog.IsSome then orderView else null

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';

        <div>
            <Box>
                {notice}
                {refusalNotice}
                {cards}
            </Box>
            {orderDialog}
        </div>
        """
