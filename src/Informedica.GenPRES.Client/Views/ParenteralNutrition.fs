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
                // Adds the order to the plan; None while the slot cannot be prescribed.
                onPrescribe: (unit -> unit) option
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

        // The controls that send a request also wait while a field counts its step clicks. The page
        // itself stays enabled then, because the counting field is on the page.
        let counting = React.useContext Global.counting
        let held = props.busy || counting.Counting

        let genericFilter = slot.GenericFilter
        let doseTypeFilter = slot.DoseTypeFilter

        // The dose, the rate and the time in the columns of the component rows, stacked as those are.
        // The time has no buttons, so it drops the room for them.
        let administrationRow =
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            <Box sx={Components.QuantityField.dropUnusedSlotsSx}>
                <Box sx={cmpRowEndSx}>
                    <Box>
                        {slot.DoseQuantityControl}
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

        // The share of the full intake the TPN gives, beside its total volume. The slider sets the
        // dose once the TPN is composed and its dose count has a single value.
        let intakeSlider =
            if props.nutritionContext |> isOneOf [ NutritionCategory.TPN ] then
                Components.IntakeSlider.View
                    {|
                        labelId = $"intake-label-%s{props.nutritionContext.Id}"
                        share = slot.DoseQuantityShare
                        disabled = not slot.CanSetDoseShare || held
                        onCommit = slot.SetDoseQuantityPerc
                        order = box slot.Order
                        texts = ViewHelpers.intakeSliderTexts getTerm
                    |}
            else
                null

        // The total volume sits in the quantity column of the component rows, with the intake slider
        // in the range column.
        let totalVolumeRow =
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            import Typography from '@mui/material/Typography';
            <Box sx={cmpRowSx}>
                <Box>
                    <Typography variant="body1">Totaal volume</Typography>
                </Box>
                <Box sx={cmpMiddleSx}>
                    <Box sx={cmpQtySx}>
                        {slot.TotalVolumeDisplay}
                    </Box>
                </Box>
                <Box>
                    {intakeSlider}
                </Box>
            </Box>
            """

        // Every slot ends in a bar with the prescribe button on the right.
        let actionBar = prescribeBar getTerm props.onPrescribe

        // Adds room above the divider under the components. It uses padding, because the parent Stack
        // sets the top margin and the divider line is drawn at the bottom of its box.
        let dividerSx = {| paddingTop = 1 |}

        let totalVolumeSection =
            if props.nutritionContext |> NutritionPartPolicy.showsTotalVolume slot.Order then
                JSX.jsx
                    $"""
                import Divider from '@mui/material/Divider';
                <>
                    <Divider sx={dividerSx} />
                    {totalVolumeRow}
                </>
                """
            else
                null

        let preparationSection =
            JSX.jsx
                $"""
            <>
                {slot.ComponentHeader}
                {slot.ComponentRows |> unbox<seq<ReactElement>> |> React.Fragment}
                {slot.CompositionNotice}
                {totalVolumeSection}
            </>
            """

        // Padding, not margin, because the parent Stack sets the top margin of its children.
        let actionBarSx = {| paddingTop = 1 |}

        let details =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            import Box from '@mui/material/Box';
            <Stack direction={"column"} spacing={1} sx={columnsContainerSx}>
                {preparationSection}
                {slot.AdministrationHeading}
                {administrationRow}
                <Box sx={actionBarSx}>
                    {actionBar}
                </Box>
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

        let removeButton =
            match props.onRemove with
            | Some onRemove ->
                // The remove button waits during a request, because the plan takes one change at a time.
                Components.RemoveIconButton.View
                    {|
                        label = Terms.``Delete`` |> getTerm "Delete"
                        onRemove = onRemove
                        busy = held
                    |}
            | None -> null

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
                // True while a change to the plan is under way; no slot can be prescribed then.
                planChanging: bool
                localizationTerms: Deferred<string[][]>
                busy: bool
                category: NutritionCategory
                label: string
            |})
        =
        let isMobile = Mui.Hooks.useIsMobile ()

        let expanded, toggle = props.category |> NutritionPartPolicy.ofCategory |> usePanelOpen

        // The controls that send a request also wait while a field counts its step clicks. The page
        // itself stays enabled then, because the counting field is on the page.
        let counting = React.useContext Global.counting
        let held = props.busy || counting.Counting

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
                    onPrescribe = slot |> prescribeOf props.nutrition props.planChanging held
                    busy = props.busy || slot.Prescribing
                |}

        let slots = slotsShown |> List.map slotOf |> List.toArray

        let addButton =
            Components.AddButton.View
                {|
                    label = props.label
                    onClick = fun () -> props.nutrition.StartSlot props.category
                    disabled = held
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
                summary = summary
                children = children
                summaryPlacement = Components.Disclosure.SummaryPlacement.Stacks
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
                // True while a change to the plan is under way; no slot can be prescribed then.
                planChanging: bool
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
                    planChanging = props.planChanging
                    localizationTerms = props.localizationTerms
                    busy = props.busy
                    category = category
                    label = label
                |}

        let tpn =
            Terms.``Nutrition TPN``
            |> getTerm "Total Parenteral Nutrition"
            |> partOf NutritionCategory.TPN

        let lipid = Terms.``Nutrition Lipids`` |> getTerm "Lipids" |> partOf NutritionCategory.Lipid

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
