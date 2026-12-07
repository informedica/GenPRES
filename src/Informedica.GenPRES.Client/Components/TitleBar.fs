namespace Components


/// Shows the top bar with the menu button, the title, the session patient and user, the hospital and language menus and
/// the admin login.
module TitleBar =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Client.Core.MachinePolicies


    open Fable.Core
    open Feliz
    open Fable.Core.JsInterop
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open SessionMachine


    [<JSX.Component>]
    let View
        (props:
            {|
                title: string
                toggleSideMenu: unit -> unit
                languages: Informedica.GenPRES.Shared.Localization.Locales[]
                hospitals: Deferred<string[]>
                switchLang: Informedica.GenPRES.Shared.Localization.Locales -> unit
                switchHosp: string -> unit
                isAuthenticated: bool
                onLogin: string -> unit
                onLogout: unit -> unit
                openHelp: unit -> unit
                // the launch session is read from the app environment, not passed as a prop
                appEnv: obj
            |})
        =

        let context: Global.Context = React.useContext Global.context

        let session = AppEnv.asEnv<AppEnv.ISession> props.appEnv

        let terms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms
        let getTerm = Global.getLocalizedTerm terms context.Localization

        // the hospital, the language, the login and the session change what every request reads,
        // so these controls are disabled while any request runs
        let busy = (AppEnv.asEnv<AppEnv.IBusy> props.appEnv).Any

        let anchorElSession, setAnchorElSession = React.useState None

        let handleOpenSessionMenu = fun ev -> ev?currentTarget |> setAnchorElSession
        let handleCloseSessionMenu = fun _ -> setAnchorElSession None

        let handleCloseSession =
            fun _ ->
                setAnchorElSession None
                session.Close()

        let anchorElHosp, setAnchorElHosp = React.useState None

        let handleOpenHospMenu = fun ev -> ev?currentTarget |> setAnchorElHosp
        let handleCloseHospMenu = fun _ -> setAnchorElHosp None

        let anchorElLang, setAnchorElLang = React.useState None

        // the language label beside the icon button also opens the menu, even while the icon button
        // is disabled, so the handler checks busy as well
        let handleOpenLangMenu =
            fun ev ->
                if not busy then
                    ev?currentTarget |> setAnchorElLang
        let handleCloseLangMenu = fun _ -> setAnchorElLang None

        // Login dialog state
        let loginDialogOpen, setLoginDialogOpen = React.useState false
        let password, setPassword = React.useState ""
        let loginError, setLoginError = React.useState false
        let loginAttempted = React.useRef false

        // Close dialog on successful login
        React.useEffect (
            fun () ->
                if loginAttempted.current then
                    if props.isAuthenticated then
                        loginAttempted.current <- false
                        setLoginDialogOpen false
                        setPassword ""
                        setLoginError false
                    else
                        loginAttempted.current <- false
                        setLoginError true
            , [| box props.isAuthenticated |]
        )

        let onClickLangMenuItem l =
            fun () ->
                handleCloseLangMenu ()
                l |> props.switchLang

        let onClickHospMenuItem s =
            fun () ->
                handleCloseHospMenu ()
                s |> props.switchHosp

        let handleLoginClick =
            fun (e: Browser.Types.MouseEvent) ->
                let target = e.currentTarget :?> Browser.Types.HTMLElement
                target.blur ()

                if props.isAuthenticated then
                    props.onLogout ()
                else
                    setPassword ""
                    setLoginError false
                    setLoginDialogOpen true

        let handleLoginClose = fun _ -> setLoginDialogOpen false

        let handleLoginSubmit (e: Browser.Types.Event) =
            e.preventDefault ()
            loginAttempted.current <- true
            setLoginError false
            props.onLogin password

        let handlePasswordChange (e: Browser.Types.Event) =
            setPassword (e.target?value: string)
            setLoginError false

        let menuItems =
            let sxFlag = {| marginRight = 1 |}

            props.languages
            |> Array.mapi (fun i l ->
                let flag = l |> LocalizationText.toFlag
                let name = l |> Informedica.GenPRES.Shared.Localization.toString

                JSX.jsx
                    $"""
                <MenuItem key={i} value={$"{l}"} onClick={onClickLangMenuItem l} >
                    <Typography sx={sxFlag}>{flag}</Typography>
                    <Typography>{name}</Typography>
                </MenuItem>
                """
            )

        let hospitals =
            props.hospitals
            |> Deferred.defaultValue [||]
            |> Array.mapi (fun i hosp ->
                JSX.jsx
                    $"""
                <MenuItem key={i} value={$"{hosp}"} onClick={onClickHospMenuItem hosp} >
                    <Typography>{$"{hosp}"}</Typography>
                </MenuItem>
                """
            )

        let sxLangBox =
            {|
                display = "flex"
                alignItems = "center"
                marginLeft = 2
            |}

        let loginButtonSx = {| marginLeft = 2 |}
        let helpButtonSx = {| marginLeft = 1 |}
        let handleHelpClick = fun _ -> props.openHelp ()
        let helpText = Terms.``Help and FAQ`` |> getTerm "Help and FAQ"

        let sxLangLabel =
            {|
                cursor = "pointer"
                color = "inherit"
                userSelect = "none"
            |}

        let hospitalText =
            context.Hospital
            |> Option.defaultWith (fun () -> Terms.``Hospital None`` |> getTerm "No hospital chosen")

        let loginText = Terms.Login |> getTerm "Login"
        let logoutText = Terms.Logout |> getTerm "Logout"
        let passwordLabel = Terms.Password |> getTerm "Password"
        let cancelText = Terms.Cancel |> getTerm "Cancel"

        let passwordHelper =
            if loginError then
                Terms.``Invalid password`` |> getTerm "Invalid password"
            else
                ""

        let loginButtonText = if props.isAuthenticated then logoutText else loginText

        let loginButtonIcon =
            if props.isAuthenticated then
                Mui.Icons.Logout
            else
                Mui.Icons.Login

        let flexGrowSx = {| flexGrow = 1 |}
        let menuIconSx = {| marginRight = 2 |}
        let menuSx = {| marginTop = "40px" |}

        let topRightOrigin =
            {|
                vertical = "top"
                horizontal = "right"
            |}

        let sxSessionBox =
            {|
                display = "flex"
                alignItems = "center"
                marginLeft = 2
            |}

        // A single button, like Login, that takes the keyboard focus and is named by its text. Its
        // width is capped, so a long display name cannot push the language and login controls out.
        let sxSessionButton =
            {|
                marginLeft = 1
                textTransform = "none"
                maxWidth = 260
            |}

        let sxSessionLabel =
            {|
                overflow = "hidden"
                textOverflow = "ellipsis"
                whiteSpace = "nowrap"
            |}

        // Three columns with outer columns of equal width, so the middle column is centred on the
        // toolbar while both sides fit. When one side needs more room the middle column moves aside.
        let sxToolbar =
            {|
                display = "grid"
                gridTemplateColumns = "1fr auto 1fr"
                alignItems = "center"
            |}

        let sxLeftBox =
            {|
                display = "flex"
                alignItems = "center"
                minWidth = 0
            |}

        let sxRightBox =
            {|
                display = "flex"
                alignItems = "center"
                justifyContent = "flex-end"
            |}

        let sxTitle =
            {|
                flexGrow = 1
                minWidth = 0
            |}

        // The middle column is always present, empty without a patient, so the controls on the
        // right stay in the third column. The hidden overflow lets it shrink below the width of its
        // text, so a long name or id gives way first.
        let sxMiddleBox =
            {|
                display = "flex"
                justifyContent = "center"
                minWidth = 0
                overflow = "hidden"
            |}

        // The patient on one line: the id, the name and the birth date, shown in full because the
        // user works in the EHR that launched the session. The width is capped and the text clipped;
        // the tooltip shows the full text.
        let sxPatientBox =
            {|
                marginLeft = 2
                marginRight = 2
                textAlign = "center"
                lineHeight = 1.2
                maxWidth = 360
                minWidth = 0
            |}

        // the session terms in the language of the user, else the English text of the policy
        let tr term = getTerm (SessionGatePolicy.english term) term

        let roleName role =
            match role with
            | UserRole.Prescriber -> tr Terms.``Session Role Prescriber``
            | UserRole.Reader -> tr Terms.``Session Role Reader``

        // the open session with a user; None for anonymous use
        let openSession =
            match session.Session with
            | SessionView.Open opened
            | SessionView.Closing opened when opened.User.IsSome -> Some opened
            | SessionView.Open _
            | SessionView.Closing _
            | SessionView.Anonymous
            | SessionView.Launching _
            | SessionView.Resuming
            | SessionView.LaunchRefused _
            | SessionView.LaunchRetryable _
            | SessionView.ServerUnreachable
            | SessionView.Ended _
            | SessionView.Enrolling _
            | SessionView.SupplyingPin _
            | SessionView.EnrolmentFailed _ -> None

        // the patient of the session, when the EHR gave one: the id, the name and the birth date in
        // the middle of the toolbar, for a reader as well as for a prescriber
        let patientView =
            openSession
            |> Option.bind (fun opened ->
                opened.PatientContext
                |> Option.bind (fun context ->
                    context.PatientIdentity
                    |> Option.map (fun who ->
                        let identity = $"{context.PatientId} · {who.Name} · {Global.birthDateText who}"

                        JSX.jsx
                            $"""
                        <Box sx={sxPatientBox}>
                            <Typography variant="body2" component="div" noWrap title={identity}>{identity}</Typography>
                        </Box>
                        """
                    )
                )
            )
            |> Option.defaultValue null

        // the user of this session, shown next to the hospital
        let sessionView =
            let userOf (opened: SessionOpened) =
                opened.User
                |> Option.map (fun user ->
                    let label = $"{user.DisplayName} ({roleName user.Role})"

                    JSX.jsx
                        $"""
                    <Box sx={sxSessionBox}>
                        <Button
                            color="inherit"
                            startIcon={Mui.Icons.Person}
                            onClick={handleOpenSessionMenu}
                            disabled={busy}
                            aria-haspopup="menu"
                            aria-expanded={anchorElSession.IsSome}
                            title={label}
                            sx={sxSessionButton}>
                            <Box component="span" sx={sxSessionLabel}>{label}</Box>
                        </Button>
                        <Menu
                            sx={menuSx}
                            anchorEl={anchorElSession}
                            anchorOrigin={topRightOrigin}
                            keepMounted
                            transformOrigin={topRightOrigin}
                            open={anchorElSession.IsSome}
                            onClose={handleCloseSessionMenu}
                        >
                            <MenuItem onClick={handleCloseSession} disabled={busy}>
                                <Typography>{tr Terms.``Session Close``}</Typography>
                            </MenuItem>
                        </Menu>
                    </Box>
                    """
                )

            openSession |> Option.bind userOf |> Option.defaultValue null

        JSX.jsx
            $"""
        import AppBar from '@mui/material/AppBar';
        import Box from '@mui/material/Box';
        import Toolbar from '@mui/material/Toolbar';
        import Typography from '@mui/material/Typography';
        import Button from '@mui/material/Button';
        import IconButton from '@mui/material/IconButton';
        import MenuIcon from '@mui/icons-material/Menu';
        import Menu from '@mui/material/Menu';
        import MenuItem from '@mui/material/MenuItem';
        import Dialog from '@mui/material/Dialog';
        import DialogTitle from '@mui/material/DialogTitle';
        import DialogContent from '@mui/material/DialogContent';
        import DialogActions from '@mui/material/DialogActions';
        import TextField from '@mui/material/TextField';

        <Box sx={flexGrowSx}>
            <AppBar position="static">
                <Toolbar sx={sxToolbar}>
                    <Box sx={sxLeftBox}>
                        <IconButton
                            size="large"
                            edge="start"
                            color="inherit"
                            aria-label="menu"
                            sx={menuIconSx}
                            onClick={props.toggleSideMenu}
                            >
                            <MenuIcon />

                        </IconButton>
                        <Typography variant="body1" component="div" noWrap sx={sxTitle}>
                            {props.title}
                        </Typography>
                    </Box>
                    <Box sx={sxMiddleBox}>
                        {patientView}
                    </Box>
                    <Box sx={sxRightBox}>
                        <Box sx={ {| paddingLeft = 1 |} }>
                            <IconButton color="inherit" onClick={handleOpenHospMenu} disabled={busy}>
                                {Mui.Icons.LocalHospital}
                            </IconButton>
                            <Menu
                                sx={menuSx}
                                anchorEl={anchorElHosp}
                                anchorOrigin={topRightOrigin}
                                keepMounted
                                transformOrigin={topRightOrigin}
                                open={anchorElHosp.IsSome}
                                onClose={handleCloseHospMenu}
                            >
                                {hospitals}
                            </Menu>
                        </Box>
                        <Typography variant="body1" component="div" >
                            {hospitalText}
                        </Typography>
                        {sessionView}
    
                        <Box sx={sxLangBox}>
                            <IconButton color="inherit" onClick={handleOpenLangMenu} disabled={busy}>
                                {Mui.Icons.Language}
                            </IconButton>
                            <Typography variant="body1" component="div" sx={sxLangLabel} onClick={handleOpenLangMenu}>
                                {context.Localization |> Informedica.GenPRES.Shared.Localization.toShortCode}
                            </Typography>
                            <Menu
                                sx={menuSx}
                                anchorEl={anchorElLang}
                                anchorOrigin={topRightOrigin}
                                keepMounted
                                transformOrigin={topRightOrigin}
                                open={anchorElLang.IsSome}
                                onClose={handleCloseLangMenu}
                            >
                                {menuItems}
                            </Menu>
                        </Box>
                        <IconButton
                            color="inherit"
                            onClick={handleHelpClick}
                            disabled={busy}
                            aria-label={helpText}
                            title={helpText}
                            sx={helpButtonSx}>
                            {Mui.Icons.HelpOutline}
                        </IconButton>
                        <Button
                            color="inherit"
                            onClick={handleLoginClick}
                            startIcon={loginButtonIcon}
                            sx={loginButtonSx}
                            disabled={busy}>
                            {loginButtonText}
                        </Button>
                    </Box>
                </Toolbar>
            </AppBar>
            <Dialog open={loginDialogOpen} onClose={handleLoginClose}>
                <form onSubmit={handleLoginSubmit}>
                    <input
                        type="text"
                        name="username"
                        autoComplete="username"
                        value="genpres"
                        readOnly={true}
                        style={ {| display = "none" |} }
                    />
                    <DialogTitle>{loginText}</DialogTitle>
                    <DialogContent>
                        <TextField
                            autoFocus={true}
                            margin="dense"
                            name="password"
                            autoComplete="current-password"
                            label={passwordLabel}
                            type="password"
                            fullWidth={true}
                            variant="outlined"
                            value={password}
                            error={loginError}
                            helperText={passwordHelper}
                            onChange={handlePasswordChange}
                        />
                    </DialogContent>
                    <DialogActions>
                        <Button onClick={handleLoginClose} type="button">{cancelText}</Button>
                        <Button type="submit" variant="contained">{loginText}</Button>
                    </DialogActions>
                </form>
            </Dialog>
        </Box>
        """
