namespace Pages


/// Lays out the app: the title bar, the side menu, the patient panel, the current page, the totals bar, the disclaimer
/// and the session gate.
module GenPres =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Client.Core.MachinePolicies


    open Fable.Core
    open Fable.React
    open Feliz
    open Elmish
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open OrderPlanMachine


    /// Holds the state, the messages and the update function of the side menu: the page items, the selected page and
    /// whether the menu is open.
    module private Elmish =


        open Global


        type State =
            {
                SideMenuItems: (JSX.Element option * string * bool * string option * bool)[]
                SideMenuIsOpen: bool
            }


        type Msg =
            | SideMenuClick of string
            | ToggleMenu


        let pages =
            [
                Global.Pages.LifeSupport
                Global.Pages.ContinuousMeds
                Global.Pages.Prescribe
                Global.Pages.Nutrition
                Global.Pages.OrderPlan
                Global.Pages.Interactions
                Global.Pages.Formulary
                Global.Pages.Parenteralia
                Global.Pages.Settings
                Global.Pages.Help
            ]


        let init lang terms page isMobile : State * Cmd<Msg> =
            let state =
                {
                    SideMenuItems =
                        pages
                        |> List.toArray
                        |> Array.map (fun p ->
                            let b = p = page

                            match p |> pageToString terms lang with
                            | s when p = Global.Pages.LifeSupport ->
                                Mui.Icons.FireExtinguisher |> Some, s, b, None, false
                            | s when p = Global.Pages.ContinuousMeds -> Mui.Icons.Vaccines |> Some, s, b, None, false
                            | s when p = Global.Pages.Prescribe -> Mui.Icons.Message |> Some, s, b, None, false
                            | s when p = Global.Pages.Nutrition -> Mui.Icons.LocalDiningIcon |> Some, s, b, None, false
                            | s when p = Global.Pages.OrderPlan -> Mui.Icons.SummarizeIcon |> Some, s, b, None, false
                            | s when p = Global.Pages.Interactions -> Mui.Icons.WarningAmber |> Some, s, b, None, false
                            | s when p = Global.Pages.Formulary -> Mui.Icons.LocalPharmacy |> Some, s, b, None, false
                            | s when p = Global.Pages.Parenteralia -> Mui.Icons.Bloodtype |> Some, s, b, None, false
                            | s when p = Global.Pages.Settings -> Mui.Icons.Settings |> Some, s, b, None, false
                            | s when p = Global.Pages.Help -> Mui.Icons.HelpOutline |> Some, s, b, None, false
                            | s -> None, s, b, None, false
                        )

                    SideMenuIsOpen = not isMobile
                }

            state, Cmd.none


        let update lang terms updatePage (msg: Msg) (state: State) =
            match msg with

            | ToggleMenu -> { state with SideMenuIsOpen = not state.SideMenuIsOpen }, Cmd.none

            | SideMenuClick s ->
                pages
                |> List.map (fun p -> p |> pageToString terms lang, p)
                |> List.tryFind (fst >> ((=) s))
                |> Option.map snd
                |> Option.defaultValue Global.Pages.LifeSupport
                |> updatePage

                { state with
                    SideMenuItems =
                        state.SideMenuItems
                        |> Array.map (fun (icon, item, _, bg, dis) ->
                            if item = s then
                                icon, item, true, bg, dis
                            else
                                icon, item, false, bg, dis
                        )
                },
                Cmd.none


    open Elmish


    [<JSX.Component>]
    let View
        (props:
            {|
                appEnv: obj
                showDisclaimer: bool
                isDemo: bool
                acceptDisclaimer: bool -> unit
                updatePage: Global.Pages -> unit
                page: Global.Pages
                languages: Localization.Locales[]
                hospitals: Deferred<string[]>
                switchLang: Localization.Locales -> unit
                switchHosp: string -> unit
            |})
        =

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization
        let isMobile = Mui.Hooks.useIsMobile ()

        let localizationTerms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms
        let getTerm = Global.getLocalizedTerm localizationTerms lang

        let orderContext = (AppEnv.asEnv<AppEnv.IOrderContext> props.appEnv).OrderContext
        let planEnv = AppEnv.asEnv<AppEnv.IOrderPlan> props.appEnv
        let orderPlan = planEnv.OrderPlan
        let auth = AppEnv.asEnv<AppEnv.IAuthentication> props.appEnv
        let busy = AppEnv.asEnv<AppEnv.IBusy> props.appEnv

        let updatePageRef = React.useRef props.updatePage
        updatePageRef.current <- props.updatePage

        let isAuthRef = React.useRef auth.IsAuthenticated
        isAuthRef.current <- auth.IsAuthenticated

        let deps = [| box props.page; box lang; box localizationTerms; box orderContext |]

        let guardedUpdatePage page =
            if page = Global.Pages.Settings && not isAuthRef.current then
                ()
            else
                updatePageRef.current page

        let state, dispatch =
            React.useElmish (
                init lang localizationTerms props.page isMobile,
                (fun msg state -> update lang localizationTerms guardedUpdatePage msg state),
                deps
            )

        let sxPageBox =
            {|
                marginTop = 3
                paddingRight = 1
                paddingBottom = 3
                flexGrow = 1
                minHeight = 0
                overflowY = "auto"
            |}

        let appEnvProps = {| appEnv = props.appEnv |}

        let patientBox =
            match props.page with
            | Global.Pages.Settings
            | Global.Pages.Help -> Unchecked.defaultof<JSX.Element>
            | _ ->
                let patView = Views.Patient.View appEnvProps

                let sxPatientBox = {| flexBasis = 1 |}

                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box sx={sxPatientBox} >
                    {patView}
                </Box>
                """

        let demoText = Terms.``Demo Version`` |> getTerm "DEMO VERSION!"

        let title =
            // the help page has a short title, so the title bar reads GenPRES FAQ
            let pageText =
                match props.page with
                | Global.Pages.Help -> Terms.``Help FAQ`` |> getTerm "FAQ"
                | _ -> props.page |> Global.pageToString localizationTerms lang

            let s = $"GenPRES {pageText}"

            if props.isDemo then $"%s{s} - %s{demoText}" else s


        let titleBar =
            Components.TitleBar.View
                {|
                    title = title
                    toggleSideMenu = fun _ -> ToggleMenu |> dispatch
                    languages = props.languages
                    hospitals = props.hospitals
                    switchLang = props.switchLang
                    switchHosp = props.switchHosp
                    isAuthenticated = auth.IsAuthenticated
                    onLogin = auth.Login
                    onLogout = auth.Logout
                    openHelp = fun () -> guardedUpdatePage Global.Pages.Help
                    appEnv = props.appEnv
                |}

        let interactions = (AppEnv.asEnv<AppEnv.IInteractions> props.appEnv).Interactions

        let hasInteractions =
            match interactions with
            | Resolved arr
            | Refreshing arr -> arr.Length > 0
            | _ -> false

        let formulary = (AppEnv.asEnv<AppEnv.IFormulary> props.appEnv).Formulary

        // The formulary menu item is tinted by the highest severity of the dose check.
        let formularyBg =
            match formulary with
            | Resolved form
            | Refreshing form -> form.DoseCheck |> Severity.ofTextBlocks |> Mui.Styles.severityBg
            | _ -> None

        let interactionsIndex = pages |> List.tryFindIndex ((=) Global.Pages.Interactions)
        let formularyIndex = pages |> List.tryFindIndex ((=) Global.Pages.Formulary)
        let settingsIndex = pages |> List.tryFindIndex ((=) Global.Pages.Settings)

        // No page switch while any request is pending.
        let menuItems =
            state.SideMenuItems
            |> Array.mapi (fun idx (icon, text, sel, _, _) ->
                if Some idx = interactionsIndex && hasInteractions then
                    icon, text, sel, Some Mui.Styles.warningBg, busy.Any
                elif Some idx = formularyIndex && formularyBg |> Option.isSome then
                    icon, text, sel, formularyBg, busy.Any
                elif Some idx = settingsIndex && not auth.IsAuthenticated then
                    icon, text, false, None, true
                else
                    icon, text, sel, None, busy.Any
            )

        let sideMenu =
            Components.SideMenu.View
                {|
                    anchor = "left"
                    isOpen = state.SideMenuIsOpen
                    isMobile = isMobile
                    toggle = fun _ -> ToggleMenu |> dispatch
                    menuClick = SideMenuClick >> dispatch
                    items = menuItems
                |}

        let pageView =
            match props.page with
            | Global.Pages.LifeSupport -> Views.EmergencyList.View appEnvProps
            | Global.Pages.ContinuousMeds -> Views.ContinuousMeds.View appEnvProps
            | Global.Pages.Prescribe -> Views.Prescribe.View appEnvProps
            | Global.Pages.Nutrition -> Views.Nutrition.View appEnvProps
            | Global.Pages.OrderPlan -> Views.OrderPlan.View appEnvProps
            | Global.Pages.Interactions -> Views.Interactions.View appEnvProps
            | Global.Pages.Formulary -> Views.Formulary.View appEnvProps
            | Global.Pages.Parenteralia -> Views.Parenteralia.View appEnvProps
            | Global.Pages.Settings -> Views.Settings.View appEnvProps
            | Global.Pages.Help -> Views.Help.View appEnvProps

        // The whole page is disabled while a pending request can change it.
        let pageDisabled = busy.Page props.page

        // The page box scrolls, so the disabled overlay wraps the box and its spinner stays in view.
        let disabledPage =
            Components.Disabled.View
                {|
                    isDisabled = pageDisabled
                    showBusy = busy.BusyLayer props.page
                    children =
                        JSX.jsx
                            $"""
                        import Box from '@mui/material/Box';
                        <Box id="page-box" sx={sxPageBox}>
                            {pageView}
                        </Box>
                        """
                |}

        let stateLabels = Components.TotalStateIcon.labels getTerm

        // the norms can be set where the totals of the plan show, not for the workbench order on the Prescribe page; a
        // plan request ignores a change, so the norms cannot be set while one runs
        let normEdit: Views.Totals.NormEdit =
            {|
                setNorm = planEnv.SetNorm
                resetNorm = planEnv.ResetNorm
                isBusy =
                    match orderPlan with
                    | OrderPlanView.Changing _ -> true
                    | OrderPlanView.Settled _
                    | OrderPlanView.NoPatientData -> false
            |}

        // Puts the notice of the completed orders above the nutrition totals, so it is always in view. Returns None
        // when there are no totals and no completed orders.
        let withCompletedNotice (nutrition: AppEnv.INutrition) totals =
            if
                totals |> Option.isNone
                && not (CompletedOrderPolicy.shows nutrition.CompletedSlotIds)
            then
                None
            else
                let notice =
                    Views.Nutrition.CompletedNotice
                        {|
                            nutrition = nutrition
                            getTerm = getTerm
                        |}

                let totals = totals |> Option.defaultValue null

                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box>
                    {notice}
                    {totals}
                </Box>
                """
                |> Some

        let totalsContent =
            match props.page with
            // The Prescribe page shows the totals of the workbench order, checked against the norms of the plan.
            | Global.Pages.Prescribe ->
                (AppEnv.asEnv<AppEnv.IOrderContext> props.appEnv).WorkbenchTotals
                |> Option.map (fun totals ->
                    Views.Totals.View
                        {|
                            source = "context"
                            totals = totals
                            stateLabels = stateLabels
                            normEdit = None
                            remainingVolume = None
                            correctVolume = None
                            getTerm = getTerm
                        |}
                )
            // The nutrition page shows the combined totals of the plan and the slots, so the combined intake
            // is seen before an order is prescribed.
            | Global.Pages.Nutrition ->
                let nutrition = AppEnv.asEnv<AppEnv.INutrition> props.appEnv

                nutrition.Totals
                |> Option.map (fun totals ->
                    // The server calculates the dose from the orders and the norms the command carries.
                    let correctVolume =
                        match
                            IntakePolicy.volumeCorrection
                                totals
                                nutrition.RemainingVolume
                                nutrition.ParenteralNutritionOrders,
                            nutrition.TotalsQuery
                        with
                        | Some(direction, slotId, ord), Some query ->
                            let command =
                                Api.OrderViewCommand.SetOrderableDoseQuantityToVolumeNorm(
                                    query.OrderContexts |> IntakePolicy.contextsWithout ord,
                                    query.Norms
                                )

                            Some
                                {|
                                    direction = direction
                                    disabled = nutrition.VolumeCorrectionWaits
                                    onClick = fun () -> nutrition.SlotCommand(slotId, command)
                                |}
                        | _ -> None

                    Views.Totals.View
                        {|
                            source = "nutrition"
                            totals = totals
                            stateLabels = stateLabels
                            normEdit = Some normEdit
                            remainingVolume = nutrition.RemainingVolume
                            correctVolume = correctVolume
                            getTerm = getTerm
                        |}
                )
                |> withCompletedNotice nutrition
            | Global.Pages.OrderPlan ->
                match orderPlan with
                | OrderPlanView.Settled(tp, _)
                | OrderPlanView.Changing(tp, _) ->
                    Views.Totals.View
                        {|
                            source = "plan"
                            totals = tp.Totals
                            stateLabels = stateLabels
                            normEdit = Some normEdit
                            remainingVolume = None
                            correctVolume = None
                            getTerm = getTerm
                        |}
                    |> Some
                | OrderPlanView.NoPatientData -> None
            | _ -> None

        let disclaimerView =
            Views.Disclaimer.View
                {|
                    accept = props.acceptDisclaimer
                    languages = props.languages
                    switchLang = props.switchLang
                    localizationTerms = localizationTerms
                |}

        // The session gate covers the app until it has started, while a launch is presented or resumed,
        // and after a refusal. It cannot be dismissed; the state machines decide when it closes.
        let sessionGateOpen =
            StartupPolicy.isGated
                (AppEnv.asEnv<AppEnv.IStartup> props.appEnv).Startup
                (AppEnv.asEnv<AppEnv.ISession> props.appEnv).Session
                (AppEnv.asEnv<AppEnv.ISigning> props.appEnv).Signing

        let sessionGateView = Views.SessionGate.View {| appEnv = props.appEnv |}

        let sxContainer =
            {|
                flex = 1
                minHeight = 0
                display = "flex"
                flexDirection = "column"
                paddingTop = 3
            |}

        let sxStack =
            {|
                flex = 1
                minHeight = 0
                display = "flex"
                flexDirection = "column"
            |}

        let sxRoot =
            {|
                height = "100vh"
                display = "flex"
                flexDirection = "column"
                overflow = "hidden"
            |}

        let sxTitleBarBox =
            {|
                flexShrink = 0
                flexGrow = 0
            |}

        let sxSidebarMargin =
            {|
                marginLeft =
                    if isMobile || not state.SideMenuIsOpen then
                        "0px"
                    else
                        $"%i{Components.SideMenu.drawerWidth}px"
            |}

        let sxMarginBox =
            {|
                marginLeft = sxSidebarMargin.marginLeft
                flex = 1
                overflow = "hidden"
                display = "flex"
                flexDirection = "column"
            |}

        let sxTotalsBar =
            {|
                marginLeft = sxSidebarMargin.marginLeft
                flexShrink = 0
                bgcolor = Mui.Colors.Grey.``100``
                marginTop = 2
            |}

        let totalsView =
            match totalsContent with
            | Some content ->
                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                import Container from '@mui/material/Container';
                <Box sx={sxTotalsBar}>
                    <Container>
                        {content}
                    </Container>
                </Box>
                """
            | None -> Unchecked.defaultof<JSX.Element>

        let onCloseModal = fun () -> ()

        // Neither dialog closes on a click outside: the disclaimer must be accepted and the gate answered.
        let disclaimerDialog =
            Components.DialogShell.View
                {|
                    isOpen = props.showDisclaimer
                    onClose = onCloseModal
                    maxWidth = 400
                    children = disclaimerView
                |}

        let sessionGateDialog =
            Components.DialogShell.View
                {|
                    isOpen = sessionGateOpen
                    onClose = onCloseModal
                    maxWidth = 400
                    children = sessionGateView
                |}

        JSX.jsx
            $"""
        import {{ ThemeProvider }} from '@mui/material/styles';
        import CssBaseline from '@mui/material/CssBaseline';
        import React from 'react';
        import Stack from '@mui/material/Stack';
        import Box from '@mui/material/Box';
        import Container from '@mui/material/Container';
        import Typography from '@mui/material/Typography';

        <Box sx={sxRoot}>
            <Box sx={sxTitleBarBox}>
                {titleBar}
            </Box>
            {sideMenu}
            <Box sx={sxMarginBox}>
                <Container id="page-container" sx={sxContainer} >
                    <Stack sx={sxStack}>
                        {patientBox}
                        {disabledPage}
                    </Stack>
                </Container>
            </Box>
            {totalsView}
            {disclaimerDialog}
            {sessionGateDialog}
        </Box>
        """
