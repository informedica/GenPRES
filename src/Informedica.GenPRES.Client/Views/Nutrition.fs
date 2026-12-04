namespace Views


#nowarn "1104"

/// Shows the nutrition page: the patient notice, the enteral section and the parenteral section with the lines.
/// Shows no sections without patient data.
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
                busy: bool
                getTerm: string -> Terms -> string
            |})
        =
        let completed = props.nutrition.CompletedSlotIds
        // The prescribe also waits while a field counts its step clicks.
        let counting = React.useContext Global.counting

        if CompletedOrderPolicy.shows completed then
            let message =
                Terms.``Nutrition Completed Orders``
                |> props.getTerm "{0} order(s) completed and ready to prescribe"
                |> TermText.fill [ completed |> List.length |> string ]

            let prescribeButton =
                Components.ActionBar.prescribe
                    props.getTerm
                    props.nutrition.PrescribeCompleted
                    (props.busy || counting.Counting)
                |> Components.ActionBar.ActionButton

            JSX.jsx
                $"""
            import Alert from '@mui/material/Alert';

            <Alert severity="success" sx={completedNoticeSx} action={prescribeButton}>
                {message}
            </Alert>
            """
        else
            null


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
        let busy = (AppEnv.asEnv<AppEnv.IBusy> props.appEnv).Page Global.Pages.Nutrition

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

                let enteral = EnteralNutrition.Section sectionProps
                let parenteral = ParenteralNutrition.Section sectionProps

                JSX.jsx
                    $"""
                import Stack from '@mui/material/Stack';
                import Divider from '@mui/material/Divider';

                <Stack direction="column" spacing={1}>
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
