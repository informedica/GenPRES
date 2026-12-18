namespace Views


#nowarn "1104"

/// Shows the nutrition page: the patient notice, the medication section with the medication totals, the enteral
/// section and the parenteral section with the lines. Shows no sections without patient data.
module Nutrition =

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


    let private dividerSx =
        {|
            marginTop = 2
            marginBottom = 2
        |}


    /// Centres the text of the completed orders notice on its prescribe button, with room above the notice.
    let completedNoticeSx =
        {|
            marginTop = 1
            alignItems = "center"
        |}


    /// Shows the notice that counts the completed orders, with the prescribe button that prescribes them all. The
    /// notice cannot be closed; it shows while at least one order is completed.
    [<JSX.Component>]
    let CompletedNotice
        (props:
            {|
                nutrition: AppEnv.INutrition
                getTerm: string -> Terms -> string
            |})
        =
        let completed = props.nutrition.CompletedSlotIds

        if CompletedOrderPolicy.shows completed then
            let message =
                Terms.``Nutrition Completed Orders``
                |> props.getTerm "{0} order(s) completed and ready to prescribe"
                |> TermText.fill [ completed |> List.length |> string ]

            // The prescribe button sends a request, so it also waits while a field counts its step clicks.
            let prescribeButton =
                Components.CountWait.View
                    {|
                        waits = props.nutrition.PrescribeCompletedWaits
                        control =
                            fun waiting ->
                                Components.ActionBar.prescribe props.getTerm props.nutrition.PrescribeCompleted waiting
                                |> Components.ActionBar.ActionButton
                    |}

            JSX.jsx
                $"""
            import Alert from '@mui/material/Alert';

            <Alert severity="success" sx={completedNoticeSx} action={prescribeButton}>
                {message}
            </Alert>
            """
        else
            null


    /// Returns the style of the medication card, a closed card with the size of a closed summary of another section,
    /// 48 pixels high and 32 pixels on a phone. The right padding includes the 24 pixels of the expand icon that the
    /// other summaries have, so the totals line up with theirs.
    let medicationCardSx isMobile =
        {|
            display = "flex"
            alignItems = "center"
            minHeight = (if isMobile then "32px" else "48px")
            paddingLeft = "15px"
            paddingRight = "39px"
            border = "1px solid"
            borderColor = "divider"
            borderRadius = "8px"
            marginBottom = "6px"
        |}


    /// The style of the box around the medication card. The box takes no part in the layout, so the stack of the page
    /// does not set the margins of the card.
    let cardBoxSx = {| display = "contents" |}


    /// Shows the medication section: the heading and a card with the totals of the medication orders in the order
    /// plan. The section cannot be opened; it has no slots and no fields. Without medication the card shows only
    /// its label.
    [<JSX.Component>]
    let private MedicationSection
        (props:
            {|
                nutrition: AppEnv.INutrition
                localizationTerms: Deferred<string[][]>
            |})
        =
        let context: Global.Context = React.useContext Global.context
        let getTerm = Global.getLocalizedTerm props.localizationTerms context.Localization

        let isMobile = Mui.Hooks.useIsMobile ()

        let cardSx = medicationCardSx isMobile

        let label = Terms.``Nutrition Medication Section`` |> getTerm "Medication"

        let totals =
            TotalsChips
                {|
                    totals = props.nutrition.PartTotals NutritionPartPolicy.NutritionPart.Medication
                    localizationTerms = props.localizationTerms
                |}

        let headingText =
            JSX.jsx
                $"""
            import Typography from '@mui/material/Typography';

            <Typography variant="h6">{label}</Typography>
            """

        let heading = Components.StickyHeading.View {| children = headingText |}

        JSX.jsx
            $"""
        import React from 'react';
        import Typography from '@mui/material/Typography';
        import Box from '@mui/material/Box';

        <React.Fragment>
            {heading}
            <Box sx={cardBoxSx}>
                <Box sx={cardSx}>
                    <Box sx={flexOverflowSx}>
                        <Typography sx={summaryLabelSx}>{label}</Typography>
                        {totals}
                    </Box>
                </Box>
            </Box>
        </React.Fragment>
        """


    [<JSX.Component>]
    let View (props: {| appEnv: obj |}) =
        // The nutrition slots are not in the order plan until they are prescribed. The order plan exists
        // only with patient data.
        let envOrderPlan = AppEnv.asEnv<AppEnv.IOrderPlan> props.appEnv
        let orderPlan = envOrderPlan.OrderPlan
        let nutrition = AppEnv.asEnv<AppEnv.INutrition> props.appEnv

        let localizationTerms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms

        // Without patient data, the notice tells what is missing.
        let patientNotice =
            Components.PatientNotice.View
                {|
                    appEnv = props.appEnv
                    needs = PatientReadinessPolicy.Needs.Calculation
                |}

        // True while a request that changes the page is under way. A disabled page only blocks clicks,
        // so the intake effect of a slot, which sends without a click, checks this value itself. A field
        // that counts its step clicks does not disable the page, because the field is on the page; the
        // controls that send a request wait for the count. A prescribe under way does not disable the
        // page: only the slot being prescribed waits, and the other slots can still be composed.
        let busy = (AppEnv.asEnv<AppEnv.IPageBusy> props.appEnv).Page Global.Pages.Nutrition

        // At most one section panel is open, so the page stays short; the page opens with the enteral panel.
        let openPart, setOpenPart = React.useState (Some NutritionPartPolicy.NutritionPart.Enteral)

        let panel =
            {
                Open = openPart
                SetOpen = setOpenPart
            }

        let content =
            match orderPlan with
            | OrderPlanView.Settled(plan, _)
            | OrderPlanView.Changing(plan, _) ->
                let sectionProps =
                    {|
                        plan = plan
                        slots = nutrition.Slots
                        nutrition = nutrition
                        localizationTerms = localizationTerms
                        busy = busy
                    |}

                let medication =
                    MedicationSection
                        {|
                            nutrition = nutrition
                            localizationTerms = localizationTerms
                        |}

                let enteral = EnteralNutrition.Section sectionProps
                let parenteral = ParenteralNutrition.Section sectionProps

                JSX.jsx
                    $"""
                import Stack from '@mui/material/Stack';
                import Divider from '@mui/material/Divider';

                <Stack direction="column" spacing={1}>
                    {medication}
                    <Divider sx={dividerSx} />
                    {enteral}
                    <Divider sx={dividerSx} />
                    {parenteral}
                </Stack>
                """
                |> toReact
                |> fun sections -> openPanel.Provider(panel, React.Fragment [ sections ])
            | OrderPlanView.NoPatientData -> null

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';

        <Box>
            {patientNotice}
            {content}
        </Box>
        """
