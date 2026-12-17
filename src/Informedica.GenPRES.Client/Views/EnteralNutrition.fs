namespace Views


module Client = Informedica.GenPRES.Client.Core.Client
module QuantityField = Components.QuantityField

#nowarn "1104"

/// Shows the enteral part of the nutrition page: one collapsible section with the feeding slots, each with its fields
/// on one row and its supplements.
module EnteralNutrition =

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


    /// The distance in pixels from the left edge to the vertical line of the connector that links the supplements
    /// to their feeding.
    let connectorLeft = 12


    /// The thickness in pixels of the lines of the connector.
    let connectorWidth = 2


    /// The length in pixels of the horizontal line from the vertical line to a supplement.
    let connectorArm = 16


    /// The indent in pixels of a supplement name: the horizontal line and a gap of 8 pixels.
    let linkedIndent = connectorLeft + connectorArm + 8


    /// The color of the connector, opaque so the lines do not darken where they overlap.
    let connectorColor = "grey.400"


    /// The gap in pixels between two rows of a Stack with spacing 1, which the vertical line spans to reach the
    /// row above.
    let rowGap = 8


    /// The space in pixels between the feeding fields and the top of the vertical line.
    let feedingGap = 4


    /// The least height in pixels of the name of a supplement.
    let nameHeight = 40


    /// The distance in pixels from the top or bottom of the name of a supplement to its middle.
    let nameMiddle = nameHeight / 2


    /// The class of the box around the add button, the one linked item that is not a supplement.
    let linkedAddClass = "linked-add"


    /// The style of the box around one linked item: it draws the vertical line from the row above down to the item,
    /// and at the last item the line stops at its horizontal line. In one column the fields under the name of a
    /// supplement move right of the line.
    let linkedItemSx =
        createObj
            [
                "position" ==> "relative"
                "&::before"
                ==> createObj
                        [
                            "content" ==> "''"
                            "position" ==> "absolute"
                            "left" ==> $"%i{connectorLeft}px"
                            "width" ==> $"%i{connectorWidth}px"
                            "top" ==> $"-%i{rowGap}px"
                            "bottom" ==> 0
                            "bgcolor" ==> connectorColor
                        ]
                "&:first-child::before" ==> {| top = $"-%i{rowGap - feedingGap}px" |}
                "&:last-child::before" ==> {| bottom = $"%i{nameMiddle}px" |}
                $"&.%s{linkedAddClass}:last-child::before" ==> {| bottom = "50%" |}
                stackedQuery
                ==> createObj
                        [
                            $"&:last-child:not(.%s{linkedAddClass})::before"
                            ==> {|
                                    bottom = "auto"
                                    height = $"%i{rowGap + nameMiddle}px"
                                |}
                            $"& .%s{fieldRowClass} > :not(:first-child):not(:last-child)"
                            ==> {| paddingLeft = $"%i{linkedIndent}px" |}
                        ]
            ]


    /// The style of the block of linked items: a container as wide as the field rows, so its items know when the
    /// field rows stack.
    let linkedBlockSx = {| containerType = "inline-size" |}


    /// The style of the box around the notice of a supplement: it starts after the connector, so the line runs
    /// beside it. In one column it moves below the field row, so the name of the supplement stays on top.
    let linkedNoticeSx =
        createObj [ "paddingLeft" ==> $"%i{linkedIndent}px"; stackedQuery ==> {| order = 1 |} ]


    /// The style of a box that starts after the connector and draws the horizontal line at its middle.
    let linkedArmSx =
        createObj
            [
                "position" ==> "relative"
                "paddingLeft" ==> $"%i{linkedIndent}px"
                "&::after"
                ==> createObj
                        [
                            "content" ==> "''"
                            "position" ==> "absolute"
                            "left" ==> $"%i{connectorLeft}px"
                            "width" ==> $"%i{connectorArm}px"
                            "height" ==> $"%i{connectorWidth}px"
                            "top" ==> $"calc(50%% - %i{connectorWidth / 2}px)"
                            "bgcolor" ==> connectorColor
                        ]
            ]


    /// Shows one supplement offer that is switched on: its name, then the frequency, the dose and the percentage
    /// against the feeding volume in the columns of the feeding, a reset button and a remove button that switches it
    /// off. It has no filters, because the link rule sets the composition, indication and dose type, and a nutrition
    /// order has no form to select.
    [<JSX.Component>]
    let private OfferView
        (props:
            {|
                offer: OrderContextMachine.LinkedOffer
                index: int
                slotId: string
                nutrition: AppEnv.INutrition
                plan: OrderPlan
                localizationTerms: Deferred<string[][]>
                busy: bool
            |})
        =
        let slot =
            useSlot
                {|
                    nutritionContext = props.offer.Context
                    plan = props.plan
                    evaluateContext = fun (_, cmd) -> props.nutrition.OfferCommand(props.slotId, props.index, cmd)
                    planRestore = fun () -> props.nutrition.SlotRestore props.slotId
                    localizationTerms = props.localizationTerms
                    busy = props.busy
                    fieldMinWidth = None
                |}

        let context: Global.Context = React.useContext Global.context
        let getTerm = Global.getLocalizedTerm props.localizationTerms context.Localization

        let counting = React.useContext Global.counting
        let waiting = props.busy || counting.Counting

        let bin =
            Components.RemoveIconButton.View
                {|
                    label = Terms.``Delete`` |> getTerm "Delete"
                    onRemove =
                        fun () ->
                            props.nutrition.TurnOffer(props.slotId, props.index, OrderContextMachine.OfferSwitch.Off)
                    busy = waiting
                |}

        let nameSx =
            {|
                display = "flex"
                alignItems = "center"
                minHeight = nameHeight
            |}

        // the percentage of the supplement against the feeding volume of the slot, as the server calculated it
        let feedingPercentage =
            props.offer.Context
            |> OrderContext.contribution
            |> Option.bind (fun sc -> props.nutrition.FeedingPercentage sc.Order.Id)
            |> Option.map (fun p -> $"%s{p |> NumberText.ofDecimal context.Localization 2} %%")
            |> Option.defaultValue ""

        let percentageLabel = Terms.``Nutrition Feeding Percentage`` |> getTerm "percentage"
        let feedingPercentageDisplay = slot.FixedDisplay $"%s{percentageLabel} (%%)" feedingPercentage

        let name =
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            import Typography from '@mui/material/Typography';

            <Box sx={linkedArmSx}>
                <Box sx={nameSx}>
                    <Typography>{OrderContextText.offerName props.offer.Context}</Typography>
                </Box>
            </Box>
            """

        let actions = rowActions slot.ResetButton bin

        let notice =
            if isNull slot.ScenarioNotice then
                null
            else
                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box sx={linkedNoticeSx}>
                    {slot.ScenarioNotice}
                </Box>
                """

        // The gap of the Stack is a flex gap, so it stays right when the notice moves below the field row.
        JSX.jsx
            $"""
        import Stack from '@mui/material/Stack';
        <Stack direction="column" spacing={1} useFlexGap={true}>
            {notice}
            {fieldRow name slot.FrequencyControl slot.DoseQuantityControl feedingPercentageDisplay actions}
        </Stack>
        """


    /// Shows the button that adds a supplement. It opens a menu with the names of the offers that are
    /// switched off; a selection switches that offer on. The menu is anchored to the box around the button.
    [<JSX.Component>]
    let private AddOfferMenu
        (props:
            {|
                label: string
                // The offers that are switched off, each with its index among all offers of the slot.
                offers: (int * string)[]
                onPick: int -> unit
                disabled: bool
            |})
        =
        let anchor = React.useElementRef ()
        let isOpen, setOpen = React.useState false

        let handleClose _ = setOpen false

        let pick index _ =
            setOpen false
            props.onPick index

        let items =
            props.offers
            |> Array.map (fun (index, name) ->
                JSX.jsx
                    $"""
                import MenuItem from '@mui/material/MenuItem';
                <MenuItem key={index} onClick={pick index}>{name}</MenuItem>
                """
            )

        let addButton =
            Components.AddButton.View
                {|
                    label = props.label
                    onClick = fun () -> setOpen true
                    disabled = props.disabled
                |}

        JSX.jsx
            $"""
        import React from 'react';
        import Box from '@mui/material/Box';
        import Menu from '@mui/material/Menu';

        <React.Fragment>
            <Box component="span" ref={anchor}>
                {addButton}
            </Box>
            <Menu anchorEl={anchor.current} open={isOpen} onClose={handleClose}>
                {items |> unbox<seq<ReactElement>> |> React.Fragment}
            </Menu>
        </React.Fragment>
        """


    /// Shows one feeding: its name, the filters, the frequency, the dose, the dose per time and the reset and
    /// remove buttons on one row, and the supplements its link rules offer. A continuous feeding shows its rate,
    /// and its dose quantity and dose per time per day, on that row, and has no separate row for the rate.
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
                // The offers of the feeding that are switched on.
                offers: JSX.Element[]
                // The button with the menu of the offers that are switched off; None when every offer is on.
                addOffer: JSX.Element option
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

        let genericFilter = slot.GenericFilter
        let frequencyControl = slot.FrequencyControl
        let doseQtyControl = slot.DoseQuantityControl
        let dosePerTimeAdjDisplay = slot.DosePerTimeAdjustDisplay

        let context: Global.Context = React.useContext Global.context
        let getTerm = Global.getLocalizedTerm props.localizationTerms context.Localization

        // The add button is the last linked item when it shows; the connector stops at the middle of the button.
        let addItem =
            props.addOffer
            |> Option.map (fun add ->
                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box key="add" className={linkedAddClass} sx={linkedItemSx}>
                    <Box sx={linkedArmSx}>
                        {add}
                    </Box>
                </Box>
                """
            )
            |> Option.toArray

        let offerItems =
            props.offers
            |> Array.mapi (fun i offer ->
                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box key={i} sx={linkedItemSx}>
                    {offer}
                </Box>
                """
            )

        // The supplements and the add button under the feeding, linked to it by the connector.
        let linkedItems =
            match Array.append offerItems addItem with
            | [||] -> null
            | items ->
                JSX.jsx
                    $"""
                import Stack from '@mui/material/Stack';
                <Stack direction="column" spacing={1} sx={linkedBlockSx}>
                    {items |> unbox<seq<ReactElement>> |> React.Fragment}
                </Stack>
                """

        // A read-only field with the value per day of a rate, for a continuous feeding; empty without a single rate.
        // The value per day has all decimals when the rate has an increment.
        let perDayDisplay name (ovar: OrderVariable) =
            let format = NumberText.ofDecimal context.Localization (ovar |> OrderDisplay.OrderVariable.precision)

            match ovar.Variable.Vals |> Option.bind OrderDisplay.perDay with
            | Some day ->
                let value = day.Value |> Array.head |> snd |> format
                slot.FixedDisplay $"%s{name} (%s{day.Unit})" $"%s{value} %s{day.Unit}"
            | None -> slot.FixedDisplay name ""

        // A continuous feeding shows the rate in the column of the frequency, and the dose quantity and the dose
        // per time as the rate per day, with no row below. Any other feeding shows the frequency and the dose fields,
        // and the rate and the run time on a row below when it is timed.
        let rows actions =
            match slot.Order with
            | Some ord when ord.Schedule.IsContinuous ->
                let doseQtyLabel = Terms.``Order Dose Quantity`` |> getTerm "dose quantity"
                let doseQtyPerDay = ord.Orderable.Dose.Rate |> perDayDisplay doseQtyLabel
                let dosePerDay = ord.Orderable.Dose.RateAdjust |> perDayDisplay "dosering"

                // The rate can show all four buttons, so its column has the width of a field with all buttons.
                // The dose quantity per day is read-only, so its column needs no room for buttons and the row
                // is narrower than the row of a feeding with a frequency. The row of the feeding therefore stays on
                // one line at widths where the rows of its supplements already stack.
                let row =
                    fieldRowWith
                        QuantityField.fieldWidth
                        QuantityField.fieldWidthWithoutSlots
                        genericFilter
                        slot.RateField
                        doseQtyPerDay
                        dosePerDay
                        actions

                row, null
            | _ ->
                fieldRow genericFilter frequencyControl doseQtyControl dosePerTimeAdjDisplay actions, slot.RateControl

        let details actions =
            let row, rateRow = rows actions

            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            <Stack direction={"column"} spacing={1} >
                {row}
                {rateRow}
                {linkedItems}
            </Stack>
            """

        // The controls that send a request also wait while a field counts its step clicks. The page
        // itself stays enabled then, because the counting field is on the page.
        let counting = React.useContext Global.counting
        let waiting = props.busy || counting.Counting

        slot |> slotFrame getTerm waiting props.onRemove details props.nutritionContext


    /// Shows the enteral section: a heading that sticks to the top, then one collapsible panel with the feeding
    /// slots, the daily totals of the enteral orders in its summary, and the button that starts a feeding slot. A
    /// supplement is offered inside a feeding slot and is not started on its own.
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

        let isMobile = Mui.Hooks.useIsMobile ()

        let expanded, toggle = usePanelOpen NutritionPartPolicy.NutritionPart.Enteral

        let plan = props.plan

        // The controls that send a request also wait while a field counts its step clicks. The page
        // itself stays enabled then, because the counting field is on the page.
        let counting = React.useContext Global.counting
        let waiting = props.busy || counting.Counting

        let slotsShown =
            props.slots
            |> List.choose (fun slot -> contextOf slot |> Option.map (fun ctx -> slot, ctx))
            |> List.filter (snd >> isOneOf enteral)

        // A slot that is being prescribed takes no input, its remove button and its offers included.
        let slotOf (slot: Client.SlotView, nc: OrderContext) =
            let busy = props.busy || slot.Prescribing

            // Each offer with its index among the offers of the slot; the commands name an offer by
            // this index.
            let offersOn, offersOff =
                slot.Offers
                |> Array.indexed
                |> Array.partition (fun (_, offer) -> offer.Switch = OrderContextMachine.OfferSwitch.On)

            let offers =
                offersOn
                |> Array.map (fun (index, offer) ->
                    let view =
                        OfferView
                            {|
                                offer = offer
                                index = index
                                slotId = slot.Id
                                nutrition = props.nutrition
                                plan = plan
                                localizationTerms = props.localizationTerms
                                busy = busy
                            |}

                    JSX.jsx
                        $"""
                    import React from 'react';
                    <React.Fragment key={index}>{view}</React.Fragment>
                    """
                )

            let addOffer =
                if offersOff |> Array.isEmpty then
                    None
                else
                    AddOfferMenu
                        {|
                            label = Terms.``Nutrition Add Supplement`` |> getTerm "Add supplement"
                            offers =
                                offersOff
                                |> Array.map (fun (index, offer) -> index, OrderContextText.offerName offer.Context)
                            onPick =
                                fun index ->
                                    props.nutrition.TurnOffer(slot.Id, index, OrderContextMachine.OfferSwitch.On)
                            disabled = busy || waiting
                        |}
                    |> Some

            SlotView
                {|
                    nutritionContext = nc
                    plan = plan
                    evaluateContext = fun (_, cmd) -> props.nutrition.SlotCommand(slot.Id, cmd)
                    planRestore = fun () -> props.nutrition.SlotRestore slot.Id
                    localizationTerms = props.localizationTerms
                    onRemove = Some(fun () -> props.nutrition.RemoveSlot slot.Id)
                    offers = offers
                    addOffer = addOffer
                    busy = busy
                |}
            |> busySlot slot.Loading

        let slots = slotsShown |> List.map slotOf |> List.toArray

        let feedingAddButton =
            Components.AddButton.View
                {|
                    label = Terms.``Nutrition Enteral Feeding`` |> getTerm "Enteral feeding"
                    onClick = fun () -> props.nutrition.StartSlot NutritionCategory.EnteralFeeding
                    disabled = waiting
                |}

        let summary =
            let totals =
                TotalsChips
                    {|
                        totals = props.nutrition.PartTotals NutritionPartPolicy.NutritionPart.Enteral
                        localizationTerms = props.localizationTerms
                    |}

            JSX.jsx
                $"""
            import Typography from '@mui/material/Typography';
            import Box from '@mui/material/Box';

            <Box sx={flexOverflowSx}>
                <Typography sx={summaryLabelSx}>{Terms.``Nutrition Enteral Feeding`` |> getTerm "Enteral feeding"}</Typography>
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
                    {feedingAddButton}
                </Box>
            </Stack>
            """

        let disclosure =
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

        let headingText =
            JSX.jsx
                $"""
            import Typography from '@mui/material/Typography';

            <Typography variant="h6">{Terms.``Nutrition Enteral Section`` |> getTerm "Enteral"}</Typography>
            """

        let heading = Components.StickyHeading.View {| children = headingText |}

        JSX.jsx
            $"""
        import React from 'react';

        <React.Fragment>
            {heading}
            {disclosure}
        </React.Fragment>
        """
