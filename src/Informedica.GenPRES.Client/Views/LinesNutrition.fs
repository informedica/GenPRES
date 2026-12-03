namespace Views


module Client = Informedica.GenPRES.Client.Core.Client

#nowarn "1104"

/// Shows the lines part of the nutrition page: one collapsible section with the flush orders of the lines, a
/// continuous flush for an arterial line or a central venous line and a discontinuous flush for a peripheral
/// venous line. Each flush shows its fields on one row, in the columns of the enteral section.
module LinesNutrition =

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
    open NutritionSlot


    /// Shows one flush slot: the filters until there is an order, then the name, the rate or the frequency, the
    /// quantity of a discontinuous flush and the quantity per kg per day on one row, and the bar with the
    /// prescribe button.
    [<JSX.Component>]
    let private SlotView
        (props:
            {|
                nutritionContext: OrderContext
                // The kind of the flush, which decides the fields of the row.
                kind: FlushPolicy.FlushKind
                plan: OrderPlan
                evaluateContext: string * Api.OrderViewCommand -> unit
                // Called when the recalculation list closes without a selection.
                planRestore: unit -> unit
                localizationTerms: Deferred<string[][]>
                onRemove: unit -> unit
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

        // A continuous flush runs at a rate and has no quantity per dose, so its third column stays empty.
        let fieldsRow =
            match props.kind with
            | FlushPolicy.FlushKind.Continuous ->
                fieldRow slot.GenericFilter slot.RateField null slot.DosePerTimeAdjustDisplay
            | FlushPolicy.FlushKind.Discontinuous ->
                fieldRow slot.GenericFilter slot.FrequencyControl slot.DoseQuantityControl slot.DosePerTimeAdjustDisplay

        let details =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            <Stack direction={"column"} spacing={1} >
                {fieldsRow}
                {prescribeBar getTerm slot.ResetAction props.onPrescribe}
            </Stack>
            """

        // The controls that send a request also wait while a field counts its step clicks.
        let counting = React.useContext Global.counting
        let waiting = props.busy || counting.Counting

        slot
        |> slotFrame getTerm waiting (Some props.onRemove) details props.nutritionContext


    /// Shows the lines section: one collapsible panel with the flush slots, the administration of each in its
    /// summary, and a button for each kind of flush. A patient can have more than one flush of each kind, one for
    /// each line, so each button starts a new slot.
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

        let isMobile = Mui.Hooks.useIsMobile ()

        let expanded, setExpanded = React.useState true

        // The controls that send a request also wait while a field counts its step clicks.
        let counting = React.useContext Global.counting
        let waiting = props.busy || counting.Counting

        let slotsShown =
            props.slots
            |> List.choose (fun slot ->
                contextOf slot
                |> Option.bind (fun ctx -> FlushPolicy.kind ctx |> Option.map (fun kind -> slot, ctx, kind))
            )

        // A slot that is being prescribed takes no input, its remove button included.
        let slotOf (slot: Client.SlotView, nc: OrderContext, kind) =
            SlotView
                {|
                    nutritionContext = nc
                    kind = kind
                    plan = props.plan
                    evaluateContext = fun (_, cmd) -> props.nutrition.SlotCommand(slot.Id, cmd)
                    planRestore = fun () -> props.nutrition.SlotRestore slot.Id
                    localizationTerms = props.localizationTerms
                    onRemove = fun () -> props.nutrition.RemoveSlot slot.Id
                    onPrescribe = slot |> prescribeOf props.nutrition props.planChanging waiting
                    busy = props.busy || slot.Prescribing
                |}

        let slots =
            slotsShown
            |> List.map (fun (slot, nc, kind) -> slot.Id, slotOf (slot, nc, kind))
            |> List.toArray
            |> withKey

        let addButton category label =
            Components.AddButton.View
                {|
                    label = label
                    onClick = fun () -> props.nutrition.StartSlot category
                    disabled = waiting
                |}

        let continuousAddButton =
            Terms.``Nutrition Continuous Flush``
            |> getTerm "Continuous flush"
            |> addButton NutritionCategory.ContinuousFlush

        let discontinuousAddButton =
            Terms.``Nutrition Discontinuous Flush``
            |> getTerm "Discontinuous flush"
            |> addButton NutritionCategory.DiscontinuousFlush

        let summary =
            let adminSummaries =
                slotsShown
                |> List.choose (fun (slot, nc, kind) ->
                    match nc.Scenarios with
                    | [| sc |] -> (slot.Id, sc.Order |> summaryOf (FlushPolicy.summaryVariables kind)) |> Some
                    | _ -> None
                )
                |> List.toArray
                |> withKey

            JSX.jsx
                $"""
            import Typography from '@mui/material/Typography';
            import Box from '@mui/material/Box';

            <Box sx={flexOverflowSx}>
                <Typography sx={summaryLabelSx}>{Terms.``Nutrition Lines Section`` |> getTerm "Lines"}</Typography>
                {adminSummaries |> unbox<seq<ReactElement>> |> React.Fragment}
            </Box>
            """

        let buttonsSx =
            {|
                display = "flex"
                gap = 2
                flexWrap = "wrap"
            |}

        let children =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            import Box from '@mui/material/Box';
            <Stack direction="column" spacing={{2}}>
                {slots |> unbox<seq<ReactElement>> |> React.Fragment}
                <Box sx={buttonsSx}>
                    {continuousAddButton}
                    {discontinuousAddButton}
                </Box>
            </Stack>
            """

        let disclosure =
            Components.Disclosure.View
                {|
                    isOpen = expanded
                    onToggle = fun () -> setExpanded (not expanded)
                    summary = summary
                    children = children
                    summaryPlacement = Components.Disclosure.SummaryPlacement.Stacks
                    isMobile = isMobile
                    detailsPaddingTop = if isMobile then None else Some 4
                    ariaControls = None
                    summaryId = None
                |}

        JSX.jsx
            $"""
        import React from 'react';
        import Typography from '@mui/material/Typography';

        <React.Fragment>
            <Typography variant="h6">{Terms.``Nutrition Lines Section`` |> getTerm "Lines"}</Typography>
            {disclosure}
        </React.Fragment>
        """
