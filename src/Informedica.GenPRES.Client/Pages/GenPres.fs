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


    /// Holds the state, the messages and the update function of the side menu: the page items and whether the menu is
    /// open. The view selects the item of the page it shows.
    module private Elmish =


        open Global


        type State =
            {
                SideMenuItems: (JSX.Element option * string)[]
                SideMenuIsOpen: bool
            }


        type Msg =
            | SideMenuClick of string
            | ToggleMenu


        let init lang terms isMobile : State * Cmd<Msg> =
            let state =
                {
                    SideMenuItems =
                        Page.all
                        |> List.toArray
                        |> Array.map (fun p ->
                            match p |> pageToString terms lang with
                            | s when p = Global.Pages.LifeSupport -> Mui.Icons.FireExtinguisher |> Some, s
                            | s when p = Global.Pages.ContinuousMeds -> Mui.Icons.Vaccines |> Some, s
                            | s when p = Global.Pages.Prescribe -> Mui.Icons.Message |> Some, s
                            | s when p = Global.Pages.Nutrition -> Mui.Icons.LocalDiningIcon |> Some, s
                            | s when p = Global.Pages.OrderPlan -> Mui.Icons.SummarizeIcon |> Some, s
                            | s when p = Global.Pages.Interactions -> Mui.Icons.WarningAmber |> Some, s
                            | s when p = Global.Pages.Formulary -> Mui.Icons.LocalPharmacy |> Some, s
                            | s when p = Global.Pages.Parenteralia -> Mui.Icons.Bloodtype |> Some, s
                            | s when p = Global.Pages.Settings -> Mui.Icons.Settings |> Some, s
                            | s when p = Global.Pages.Help -> Mui.Icons.HelpOutline |> Some, s
                            | s -> None, s
                        )

                    SideMenuIsOpen = not isMobile
                }

            state, Cmd.none


        let update lang terms updatePage (msg: Msg) (state: State) =
            match msg with

            | ToggleMenu -> { state with SideMenuIsOpen = not state.SideMenuIsOpen }, Cmd.none

            | SideMenuClick s ->
                Page.all
                |> List.map (fun p -> p |> pageToString terms lang, p)
                |> List.tryFind (fst >> ((=) s))
                |> Option.map snd
                |> Option.defaultValue Global.Pages.LifeSupport
                |> updatePage

                state, Cmd.none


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

        // The shell shows the page through a deferred value. The render for a click that changes the page still shows
        // the old page, so it is short, and React renders the new page after that, in a transition. The deferred value
        // is the index of the page in the list of pages, because a union case can be a new object on every render and
        // the deferred value compares by reference.
        let pageIndex = Hooks.useDeferredValue (Page.all |> List.findIndex ((=) props.page))
        let deferredPage = Page.all[pageIndex]
        let pagePending = deferredPage <> props.page
        let props = {| props with page = deferredPage |}

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization
        let isMobile = Mui.Hooks.useIsMobile ()

        let localization = AppEnv.asEnv<AppEnv.ILocalization> props.appEnv
        let localizationTerms = localization.LocalizationTerms
        let getTerm = Global.getLocalizedTerm localizationTerms lang

        let planEnv = AppEnv.asEnv<AppEnv.IOrderPlan> props.appEnv
        let orderPlan = planEnv.OrderPlan
        let auth = AppEnv.asEnv<AppEnv.IAuthentication> props.appEnv
        let session = AppEnv.asEnv<AppEnv.ISession> props.appEnv

        // Every request reads the hospital, the language, the session and the patient, so while any request runs the
        // title bar, the side menu and the patient panel take no click, key or focus. One inert layer does this in
        // place of a disabled flag on every control, so these views do not render again when a request starts or ends.
        let shellBusy = (AppEnv.asEnv<AppEnv.IBusy> props.appEnv).Any

        let updatePageRef = React.useRef props.updatePage
        updatePageRef.current <- props.updatePage

        let isAuthRef = React.useRef auth.IsAuthenticated
        isAuthRef.current <- auth.IsAuthenticated

        // The side menu program starts again only for another language or other terms, which init reads. A new page
        // or order context leaves it running, so the menu stays open or closed as the user left it.
        let deps = [| box lang; box localizationTerms |]

        let guardedUpdatePage page =
            if page = Global.Pages.Settings && not isAuthRef.current then
                ()
            else
                updatePageRef.current page

        let state, dispatch =
            React.useElmish (
                init lang localizationTerms isMobile,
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
                // The patient panel reads IPatient, ILocalization, ISettings and ISession.
                let patView =
                    Components.Memo.View
                        [
                            (AppEnv.asEnv<AppEnv.IPatient> props.appEnv).Deps
                            localization.Deps
                            (AppEnv.asEnv<AppEnv.ISettings> props.appEnv).Deps
                            session.Deps
                        ]
                        (fun () -> Views.Patient.View appEnvProps)

                let sxPatientBox = {| flexBasis = 1 |}

                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box sx={sxPatientBox} inert={shellBusy} data-testid="patient-panel">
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


        // The title bar reads ISession and ILocalization; the props add the login, the title, the hospitals and
        // the dispatch of the side menu. The other props only dispatch or read a reference.
        let titleBar =
            Components.Memo.View
                [
                    session.Deps
                    localization.Deps
                    auth.Deps
                    [| box title; box props.hospitals; box dispatch |]
                ]
                (fun () ->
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
                )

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

        let interactionsIndex = Page.all |> List.tryFindIndex ((=) Global.Pages.Interactions)
        let formularyIndex = Page.all |> List.tryFindIndex ((=) Global.Pages.Formulary)
        let settingsIndex = Page.all |> List.tryFindIndex ((=) Global.Pages.Settings)

        // No page switch while any request is pending: the side menu lies under the inert layer.
        let menuItems =
            state.SideMenuItems
            |> Array.mapi (fun idx (icon, text) ->
                // the item of the page shown is selected, also after a page change that did not come from the menu
                let sel = Page.all |> List.tryItem idx = Some props.page

                if Some idx = interactionsIndex && hasInteractions then
                    icon, text, sel, Some Mui.Styles.warningBg, false
                elif Some idx = formularyIndex && formularyBg |> Option.isSome then
                    icon, text, sel, formularyBg, false
                elif Some idx = settingsIndex && not auth.IsAuthenticated then
                    icon, text, false, None, true
                else
                    icon, text, sel, None, false
            )

        let sideMenu =
            Components.Memo.View
                [ [| box state.SideMenuIsOpen; box isMobile; box menuItems; box dispatch |] ]
                (fun () ->
                    Components.SideMenu.View
                        {|
                            anchor = "left"
                            isOpen = state.SideMenuIsOpen
                            isMobile = isMobile
                            toggle = fun _ -> ToggleMenu |> dispatch
                            menuClick = fun item -> SideMenuClick item |> dispatch
                            items = menuItems
                        |}
                )

        let pageBusy = AppEnv.asEnv<AppEnv.IPageBusy> props.appEnv
        let pharmacy = AppEnv.asEnv<AppEnv.IPharmacy> props.appEnv

        let pageView =
            match props.page with
            | Global.Pages.LifeSupport -> Views.EmergencyList.View appEnvProps
            | Global.Pages.ContinuousMeds -> Views.ContinuousMeds.View appEnvProps
            | Global.Pages.Prescribe ->
                // The Prescribe page reads IOrderContext, IOrderPlan, IPatient, ILocalization and the busy value of
                // its own page.
                Components.Memo.View
                    [
                        (AppEnv.asEnv<AppEnv.IOrderContext> props.appEnv).Deps
                        planEnv.Deps
                        (AppEnv.asEnv<AppEnv.IPatient> props.appEnv).Deps
                        localization.Deps
                        [| box (pageBusy.Page Global.Pages.Prescribe) |]
                    ]
                    (fun () -> Views.Prescribe.View appEnvProps)
            | Global.Pages.Nutrition ->
                // The Nutrition page reads IOrderPlan, INutrition, ILocalization, IPatient for the patient notice and
                // the busy value of its own page. The controls of the page wait for a count themselves.
                Components.Memo.View
                    [
                        planEnv.Deps
                        (AppEnv.asEnv<AppEnv.INutrition> props.appEnv).Deps
                        localization.Deps
                        (AppEnv.asEnv<AppEnv.IPatient> props.appEnv).Deps
                        [| box (pageBusy.Page Global.Pages.Nutrition) |]
                    ]
                    (fun () -> Views.Nutrition.View appEnvProps)
            | Global.Pages.OrderPlan ->
                // The Order Plan page reads IOrderPlan, ISession, ISigning, ILocalization, IPatient for the patient notice
                // and the busy value of its own page. It reads IBusy only for the button of the bar that tells of a newer
                // version, and of IPharmacy only the version its button opens. So a request that leaves the page as it
                // is, such as a send to the pharmacy, does not render the page again.
                Components.Memo.View
                    [
                        planEnv.Deps
                        session.Deps
                        (AppEnv.asEnv<AppEnv.ISigning> props.appEnv).Deps
                        localization.Deps
                        if session.NewerPlan.IsSome then
                            (AppEnv.asEnv<AppEnv.IBusy> props.appEnv).Deps
                        (AppEnv.asEnv<AppEnv.IPatient> props.appEnv).Deps
                        [| box pharmacy.Version; box (pageBusy.Page Global.Pages.OrderPlan) |]
                    ]
                    (fun () -> Views.OrderPlan.View appEnvProps)
            | Global.Pages.Interactions -> Views.Interactions.View appEnvProps
            | Global.Pages.Formulary -> Views.Formulary.View appEnvProps
            | Global.Pages.Parenteralia -> Views.Parenteralia.View appEnvProps
            | Global.Pages.Settings -> Views.Settings.View appEnvProps
            | Global.Pages.Help -> Views.Help.View appEnvProps

        // The element of the page of the last commit. A layout effect stores it after a commit only, because a
        // transition render that React leaves or starts again must not set it.
        let committedPageView = React.useRef pageView

        React.useLayoutEffect (fun () ->
            if not pagePending then
                committedPageView.current <- pageView
        )

        // While the new page renders in the transition, the shell shows the page of the last commit. React skips the
        // same element, so the old page does not render again with the state the message left it in.
        let shownPageView = if pagePending then committedPageView.current else pageView

        // The whole page is disabled while a pending request can change it.
        let pageDisabled = pageBusy.Page props.page

        // The page box scrolls, so the disabled overlay wraps the box and its spinner stays in view.
        let disabledPage =
            Components.Disabled.View
                {|
                    isDisabled = pageDisabled
                    showBusy = pageBusy.BusyLayer props.page
                    children =
                        JSX.jsx
                            $"""
                        import Box from '@mui/material/Box';
                        <Box id="page-box" sx={sxPageBox}>
                            {shownPageView}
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
                (AppEnv.asEnv<AppEnv.IWorkbenchTotals> props.appEnv).WorkbenchTotals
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
                session.Session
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

        // The box of the side menu takes no place in the layout; it only carries the inert layer.
        let sxContents = {| display = "contents" |}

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

        // While the order dialog of the Prescribe page is open, the totals bar behind it shows the totals from when the
        // dialog opened, and renders again when the dialog closes.
        let workbenchDialogOpen =
            props.page = Global.Pages.Prescribe
            && (AppEnv.asEnv<AppEnv.IOrderContext> props.appEnv).Dialog.IsSome

        // The totals of the last commit without an open order dialog. A layout effect stores them after a commit only.
        let committedTotals = React.useRef totalsContent

        React.useLayoutEffect (fun () ->
            if not workbenchDialogOpen then
                committedTotals.current <- totalsContent
        )

        // While the dialog is open, the totals bar shows the stored totals, also while new totals load and are absent.
        let shownTotals =
            if workbenchDialogOpen then
                committedTotals.current
            else
                totalsContent

        // The totals bar renders again only when the totals it shows can have changed: the page, the language and its
        // terms, and the interfaces the totals of that page read. The commands it holds only dispatch. While the order
        // dialog is open the list is empty. The memo compares the length of the dependencies too, so the change back to
        // the full list renders the totals of the closed dialog, also when they did not change after the last answer.
        let totalsDeps =
            if workbenchDialogOpen then
                []
            else
                [
                    [| box props.page; box lang |]
                    localization.Deps
                    match props.page with
                    | Global.Pages.Prescribe -> (AppEnv.asEnv<AppEnv.IWorkbenchTotals> props.appEnv).Deps
                    | Global.Pages.Nutrition ->
                        (AppEnv.asEnv<AppEnv.INutrition> props.appEnv).Deps
                        planEnv.Deps
                    | Global.Pages.OrderPlan -> planEnv.Deps
                    | _ -> ()
                ]

        let totalsView =
            match shownTotals with
            | Some totals ->
                let content = Components.Memo.View totalsDeps (fun () -> totals)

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

        // The pharmacy dialog reads IPharmacy, IOrderPlan for the unsigned changes, and ILocalization. It lies outside
        // the memo of the Order Plan page, so that a message of the dialog renders the dialog alone.
        let pharmacyDialog =
            if props.page = Global.Pages.OrderPlan then
                Components.Memo.View
                    [ pharmacy.Deps; planEnv.Deps; localization.Deps ]
                    (fun () -> Views.PharmacyDialog.View appEnvProps)
            else
                null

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
            <Box sx={sxTitleBarBox} inert={shellBusy} data-testid="title-bar">
                {titleBar}
            </Box>
            <Box sx={sxContents} inert={shellBusy} data-testid="side-menu">
                {sideMenu}
            </Box>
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
            {pharmacyDialog}
        </Box>
        """
