namespace Views


module Client = Informedica.GenPRES.Client.Core.Client

#nowarn "1104"

/// Shows the parenteral section of the nutrition page: the heading with a button that prints the orders, then the
/// lines and a collapsible part each for the TPN, the lipids and the electrolytes and glucose.
module ParenteralNutrition =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines

    open Fable.Core
    open Fable.Core.JsInterop
    open Fable.React
    open Feliz
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Shared.Models.Order
    open Elmish
    open Utils
    open FSharp.Core
    open OrderPlanMachine
    open NutritionSlot

    /// The pointer event the slider popup reads the release position from.
    type MouseEvent = Browser.Types.MouseEvent

    /// The element type of the field and the popup that the slider popup holds a reference to.
    type HTMLElement = Browser.Types.HTMLElement

    /// The page document, on which the slider popup catches the release of a drag.
    let document = Browser.Dom.document


    /// The style of the dose share popup: a menu-like card, not a dark tooltip, as wide as the slider needs and at
    /// most as wide as the screen.
    let sharePopupSlotProps =
        {|
            tooltip =
                {|
                    sx =
                        {|
                            bgcolor = "background.paper"
                            color = "text.primary"
                            boxShadow = 3
                            padding = 2
                            // 400 pixels, or the screen width less 16 pixels on each side on a narrow screen
                            width = "min(400px, calc(100vw - 32px))"
                            maxWidth = "none"
                        |}
                |}
        |}


    /// The layout of the slider in the popup, which has no fields. The room the slider keeps on its right for the
    /// severity mark of a field is taken away, so the slider stands in the middle, and the caption starts at the left
    /// edge of the popup instead of at the label of a field.
    let popupSliderSx =
        createObj
            [
                "& > *" ==> {| paddingRight = 0 |}
                "& [data-part=\"caption\"]" ==> {| paddingLeft = 0 |}
            ]


    /// Shows a field with a popup that holds a slider. The popup opens when the pointer hovers the field or the
    /// field is clicked, and closes when the pointer leaves the field and the popup. While the slider is dragged
    /// the popup stays open; on release it closes when the pointer is outside both.
    [<JSX.Component>]
    let private SliderPopup
        (props:
            {|
                field: JSX.Element
                slider: JSX.Element
            |})
        =
        let isOpen, setOpen = React.useState false
        let dragging = React.useRef false
        let anchor = React.useElementRef ()
        let popup = React.useElementRef ()

        let handleOpen _ = setOpen true

        let handleClose _ =
            if not dragging.current then
                setOpen false

        // Removes the listeners of the drag that runs, if any.
        let stopListening = React.useRef ignore

        let release (ev: MouseEvent) =
            stopListening.current ()
            dragging.current <- false
            let target = document.elementFromPoint (ev.clientX, ev.clientY)

            let contains (r: IRefValue<HTMLElement option>) = r.current |> Option.exists (fun el -> el.contains target)

            if not (contains anchor || contains popup) then
                setOpen false

        // The end of a drag is caught on the document, because the pointer may be anywhere when the drag ends. A
        // touch that turns into a scroll ends with pointercancel instead of pointerup.
        let handlePointerDown _ =
            stopListening.current ()
            dragging.current <- true
            document?addEventListener ("pointerup", release)
            document?addEventListener ("pointercancel", release)

            stopListening.current <-
                fun () ->
                    document?removeEventListener ("pointerup", release)
                    document?removeEventListener ("pointercancel", release)

        React.useEffectOnce (fun () -> fun () -> stopListening.current ())

        let content =
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            <Box ref={popup} onPointerDown={handlePointerDown} sx={popupSliderSx}>
                {props.slider}
            </Box>
            """

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Tooltip from '@mui/material/Tooltip';
        <Tooltip
            title={content}
            open={isOpen}
            onOpen={handleOpen}
            onClose={handleClose}
            placement="bottom-start"
            leaveDelay={200}
            disableFocusListener={true}
            slotProps={sharePopupSlotProps}
        >
            <Box ref={anchor} onClick={handleOpen}>
                {props.field}
            </Box>
        </Tooltip>
        """


    /// Shows one parenteral order: a heading line with the name of the order, then the composition, the dose type
    /// and the reset and remove buttons on one row, the components and the administration fields.
    [<JSX.Component>]
    let private SlotView
        (props:
            {|
                nutritionContext: OrderContext
                plan: OrderPlan
                evaluateContext: string * Api.OrderViewCommand -> unit
                // Called when the recalculation list closes without a selection.
                planRestore: unit -> unit
                localizationTerms: Deferred<string[][]>
                onRemove: (unit -> unit) option
                busy: bool
            |})
        =
        let slot =
            useSlot
                {|
                    nutritionContext = props.nutritionContext
                    plan = props.plan
                    evaluateContext = props.evaluateContext
                    planRestore = props.planRestore
                    localizationTerms = props.localizationTerms
                    busy = props.busy
                    fieldMinWidth = None
                |}

        let context: Global.Context = React.useContext Global.context
        let getTerm = Global.getLocalizedTerm props.localizationTerms context.Localization

        let genericFilter = slot.GenericFilter
        let doseTypeFilter = slot.DoseTypeFilter

        // For a TPN, the dose quantity opens a popup with the intake slider, which sets the dose as a share of
        // the total once the TPN is composed and its dose count has a single value. The slider sends a request, so
        // it also waits while a field counts its step clicks; the page stays enabled then, because the counting field
        // is on the page.
        let doseQuantity =
            if props.nutritionContext |> isOneOf [ NutritionCategory.TPN ] then
                SliderPopup
                    {|
                        field = slot.DoseQuantityControl
                        slider =
                            Components.CountWait.View
                                {|
                                    waits = props.busy
                                    control =
                                        fun waiting ->
                                            Components.IntakeSlider.View
                                                {|
                                                    labelId = $"intake-label-%s{props.nutritionContext.Id}"
                                                    share = slot.DoseQuantityShare
                                                    disabled = not slot.CanSetDoseShare || waiting
                                                    onCommit = slot.SetDoseQuantityPerc
                                                    order = box slot.Order
                                                    texts = ViewHelpers.intakeSliderTexts getTerm
                                                |}
                                |}
                    |}
            else
                slot.DoseQuantityControl

        // The dose, the rate and the time in the columns of the component rows, stacked as those are.
        // The time has no buttons, so it drops the room for them.
        let administrationRow =
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            <Box sx={Components.QuantityField.dropUnusedSlotsSx}>
                <Box sx={cmpRowEndSx}>
                    <Box>
                        {doseQuantity}
                    </Box>
                    <Box sx={cmpMiddleSx}>
                        {slot.RateField}
                    </Box>
                    <Box sx={cmpRightSx}>
                        {slot.TimeDisplay}
                    </Box>
                </Box>
            </Box>
            """

        let preparationSection =
            JSX.jsx
                $"""
            <>
                {slot.ComponentHeader}
                {slot.ComponentRows |> unbox<seq<ReactElement>> |> React.Fragment}
                {slot.CompositionNotice}
                {slot.IntakeStart}
            </>
            """

        let details =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            <Stack direction={"column"} spacing={1} sx={columnsContainerSx}>
                {preparationSection}
                {slot.AdministrationHeading}
                {administrationRow}
            </Stack>
            """

        let filterSx = {| columnsContainerSx with marginBottom = 2 |}

        // While the component rows show their columns side by side, the composition spans the component
        // and quantity columns and ends where the quantity fields end, before the room of their severity
        // mark; the dose type takes the range column.
        let compositionRowSx =
            createObj
                [
                    "display" ==> "grid"
                    "gridTemplateColumns" ==> "minmax(0, 1fr)"
                    "gap" ==> 2
                    columnsQuery ==> {| gridTemplateColumns = "minmax(0, 7.5fr) minmax(0, 4.5fr)" |}
                ]

        let compositionSx =
            createObj
                [
                    columnsQuery
                    ==> {| paddingRight = $"%i{Components.QuantityField.markWidth}px" |}
                ]

        // The range column shows the dose type on the left, once there is one to choose, and the reset and remove
        // buttons at the right edge, where the remove buttons of the other nutrition orders stand.
        let doseTypeSx =
            {|
                display = "flex"
                alignItems = "flex-start"
                justifyContent = "space-between"
                gap = 2
            |}

        // The reset and remove buttons are centred on the height of the outlined composition field, 56 pixels.
        let actionsSx =
            {|
                display = "flex"
                alignItems = "center"
                minHeight = 56
                marginLeft = "auto"
            |}

        let removeButton = removeButton getTerm props.busy props.onRemove

        let actions = rowActions slot.ResetButton removeButton

        // The composition and the dose type side by side, with the reset and remove buttons at the end of the row.
        let compositionRow =
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            <Box sx={compositionRowSx}>
                <Box sx={compositionSx}>
                    {genericFilter}
                </Box>
                <Box sx={doseTypeSx}>
                    {doseTypeFilter}
                    <Box sx={actionsSx}>
                        {actions}
                    </Box>
                </Box>
            </Box>
            """

        let filterControls =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            <Stack direction="column" spacing={2} sx={filterSx}>
                {compositionRow}
                {slot.IndicationFilter}
                {slot.ScenarioNotice}
            </Stack>
            """

        let orderDetails = if slot.Order.IsSome then details else null

        let heading = slotHeading (props.nutritionContext.Filter.Generic |> Option.defaultValue slot.Label) None

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';

        <Box>
            {heading}
            {filterControls}
            {orderDetails}
        </Box>
        """


    /// Shows one part of the parenteral section as a collapsible panel: the summary shows the label and the daily
    /// totals of the part; the panel shows the slots and the button that starts a slot.
    [<JSX.Component>]
    let private Part
        (props:
            {|
                plan: OrderPlan
                slots: Client.SlotView list
                nutrition: AppEnv.INutrition
                localizationTerms: Deferred<string[][]>
                busy: bool
                category: NutritionCategory
                label: string
            |})
        =
        let isMobile = Mui.Hooks.useIsMobile ()

        let expanded, toggle = props.category |> NutritionPartPolicy.ofCategory |> usePanelOpen

        let slotsShown =
            props.slots
            |> List.choose (fun slot -> contextOf slot |> Option.map (fun ctx -> slot, ctx))
            |> List.filter (snd >> isOneOf [ props.category ])

        // A slot that is being prescribed takes no input, its remove button included.
        let slotOf (slot: Client.SlotView, nc: OrderContext) =
            SlotView
                {|
                    nutritionContext = nc
                    plan = props.plan
                    evaluateContext = fun (_, cmd) -> props.nutrition.SlotCommand(slot.Id, cmd)
                    planRestore = fun () -> props.nutrition.SlotRestore slot.Id
                    localizationTerms = props.localizationTerms
                    onRemove = Some(fun () -> props.nutrition.RemoveSlot slot.Id)
                    busy = props.busy || slot.Prescribing
                |}
            |> busySlot slot.Loading

        let slots = slotsShown |> List.map slotOf |> List.toArray

        // The add button sends a request, so it also waits while a field counts its step clicks.
        let addButton =
            Components.CountWait.View
                {|
                    waits = props.busy
                    control =
                        fun waiting ->
                            Components.AddButton.View
                                {|
                                    label = props.label
                                    onClick = fun () -> props.nutrition.StartSlot props.category
                                    disabled = waiting
                                |}
                |}

        let summary =
            let totals =
                TotalsChips
                    {|
                        totals = props.category |> NutritionPartPolicy.ofCategory |> props.nutrition.PartTotals
                        localizationTerms = props.localizationTerms
                    |}

            JSX.jsx
                $"""
            import Typography from '@mui/material/Typography';
            import Box from '@mui/material/Box';

            <Box sx={flexOverflowSx}>
                <Typography sx={summaryLabelSx}>{props.label}</Typography>
                {totals}
            </Box>
            """

        let children =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            import Box from '@mui/material/Box';
            <Stack direction="column" spacing={{2}}>
                {slots |> unbox<seq<ReactElement>> |> React.Fragment}
                <Box>
                    {addButton}
                </Box>
            </Stack>
            """

        Components.Disclosure.View
            {|
                isOpen = expanded
                onToggle = toggle
                summary =
                    summary
                    |> busySlot (
                        slotsShown
                        |> List.map (fun (slot, _) -> slot.Loading)
                        |> BusyPolicy.summaryBusyLayer expanded
                    )
                children = children
                summaryPlacement = Components.Disclosure.SummaryPlacement.Stacks
                look = Components.Disclosure.Look.Card
                isMobile = isMobile
                detailsPaddingTop = Some 1
                ariaControls = None
                summaryId = None
            |}


    /// Shows the parenteral section: a heading that sticks to the top, with the button that prints the parenteral
    /// orders and the flushes, then the lines and the parts for the TPN, the lipids and the electrolytes and glucose.
    [<JSX.Component>]
    let Section
        (props:
            {|
                plan: OrderPlan
                slots: Client.SlotView list
                nutrition: AppEnv.INutrition
                localizationTerms: Deferred<string[][]>
                busy: bool
            |})
        =
        let context: Global.Context = React.useContext Global.context
        let getTerm = Global.getLocalizedTerm props.localizationTerms context.Localization

        let printOpen, setPrintOpen = React.useState false

        let plan = props.plan

        // The print shows the parenteral orders of the plan, the flushes included, then the parenteral slots on
        // the page, with the totals of the plan and the slots that show a single order.
        let printedCategories =
            parenteral
            @ [ NutritionCategory.ContinuousFlush; NutritionCategory.DiscontinuousFlush ]

        let printed =
            Array.append
                (plan.OrderContexts |> Array.filter (isOneOf printedCategories))
                (props.slots
                 |> List.choose contextOf
                 |> List.filter (isOneOf printedCategories)
                 |> List.toArray)

        let printDisabled = printed |> Array.isEmpty

        let printDialog =
            if printOpen then
                let totals = props.nutrition.Totals |> Option.defaultValue plan.Totals

                ParenteralPrint.View
                    {|
                        plan =
                            { plan with
                                OrderContexts = printed
                                Totals = totals
                            }
                        onClose = fun () -> setPrintOpen false
                        title = Terms.``Nutrition Parenteral`` |> getTerm "Parenteral Nutrition"
                        header =
                            Terms.``Nutrition Parenteral Print Header``
                            |> getTerm "INFUSION ORDERS CENTRAL VENOUS CATHETERS"
                        stateLabels = Components.TotalStateIcon.labels getTerm
                        normAdjustedFor =
                            Terms.``Totals Norm Adjusted For``
                            |> getTerm "The norm is adjusted for this patient for"
                        getTerm = getTerm
                    |}
            else
                null

        let lines = LinesNutrition.Section props

        let partOf category label =
            Part
                {|
                    plan = plan
                    slots = props.slots
                    nutrition = props.nutrition
                    localizationTerms = props.localizationTerms
                    busy = props.busy
                    category = category
                    label = label
                |}

        let tpn =
            Terms.``Nutrition TPN Protein``
            |> getTerm "TPN Protein"
            |> partOf NutritionCategory.TPN

        let lipid =
            Terms.``Nutrition TPN Lipid``
            |> getTerm "TPN Lipid"
            |> partOf NutritionCategory.Lipid

        let electrolyteGlucose =
            Terms.``Nutrition Electrolytes Glucose``
            |> getTerm "Electrolytes/Glucose"
            |> partOf NutritionCategory.ElectrolyteGlucose

        let headingRow =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            import Typography from '@mui/material/Typography';
            import Button from '@mui/material/Button';
            import PrintIcon from '@mui/icons-material/Print';

            <Stack direction="row" sx={alignCenterSx} spacing={1}>
                <Typography variant="h6">{Terms.``Nutrition Parenteral Section`` |> getTerm "Parenteral"}</Typography>
                <Button color="primary" size="small" disabled={printDisabled} onClick={fun _ -> setPrintOpen true} startIcon={{<PrintIcon />}}>
                    {Terms.Print |> getTerm "Print"}
                </Button>
            </Stack>
            """

        let heading = Components.StickyHeading.View {| children = headingRow |}

        // The parts are not wrapped in an element of their own: a stacked summary stacks only below the summaries
        // in the same container, so in a wrapper the summaries of the parts would slide over the enteral summary.
        JSX.jsx
            $"""
        import React from 'react';

        <React.Fragment>
            {heading}
            {lines}
            {tpn}
            {lipid}
            {electrolyteGlucose}
            {printDialog}
        </React.Fragment>
        """
