namespace Views


/// Shows the help page: what GenPRES is, what the severity symbols mean, whom to contact, the frequently asked
/// questions by category with a search field, and the cards to give feedback or report a problem, with the names,
/// contacts and links of the help settings of the hospital in use.
module Help =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers

    open Fable.Core
    open Feliz


    let cardSx =
        {|
            padding = 2
            height = "100%"
        |}

    let reportCardSx =
        {|
            padding = 2
            height = "100%"
            bgcolor = Mui.Styles.headerBgColor
            borderColor = "primary.light"
        |}

    let titleSx =
        {|
            color = Mui.Styles.accentColor
            fontWeight = 500
            marginBottom = 1
        |}

    let pageSx =
        {|
            maxWidth = 900
            marginX = "auto"
            display = "flex"
            flexDirection = "column"
            gap = 4
        |}

    let twoColumnSx =
        {|
            display = "grid"
            gridTemplateColumns =
                {|
                    xs = "1fr"
                    md = "1fr 1fr"
                |}
            gap = 2
        |}

    let threeColumnSx =
        {|
            display = "grid"
            gridTemplateColumns =
                {|
                    xs = "1fr"
                    sm = "1fr 1fr"
                    md = "1fr 1fr 1fr"
                |}
            gap = 2
        |}

    let symbolRowSx =
        {|
            display = "flex"
            alignItems = "center"
            gap = 1.5
            marginTop = 1.5
        |}

    let paragraphSx = {| marginBottom = 1.5 |}
    let contactSx = {| marginTop = 1.5 |}

    let sectionTitleSx =
        {|
            color = Mui.Styles.accentColor
            fontWeight = 500
        |}

    let accentIconSx =
        {|
            color = Mui.Styles.accentColor
            display = "flex"
        |}

    let actionRowSx =
        {|
            display = "flex"
            gap = 2
            alignItems = "flex-start"
        |}


    /// Shows a severity symbol in the colour of its severity, with the text that explains it.
    let symbolRow severity text =
        let iconSx =
            {|
                color =
                    Mui.Styles.severityColor severity
                    |> Option.defaultValue Mui.Styles.mutedTextColor
                display = "flex"
            |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Typography from '@mui/material/Typography';
        <Box sx={symbolRowSx}>
            <Box sx={iconSx}>{Components.SeverityMark.icon severity}</Box>
            <Typography variant="body2">{text}</Typography>
        </Box>
        """


    /// Shows a contact with its title and its details.
    let contactRow title details =
        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Typography from '@mui/material/Typography';
        <Box sx={contactSx}>
            <Typography variant="subtitle2" component="div">{title}</Typography>
            <Typography variant="caption">{details}</Typography>
        </Box>
        """


    [<JSX.Component>]
    let View (props: {| appEnv: obj |}) =
        let localizationTerms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms

        let context: Global.Context = React.useContext Global.context
        let getTerm = Global.getLocalizedTerm localizationTerms context.Localization

        // the help settings of the hospital in use; None until the server settings have loaded, when no hospital is
        // chosen, or when the hospital has no help settings
        let help =
            (AppEnv.asEnv<AppEnv.ISettings> props.appEnv).Settings
            |> Deferred.map (fun settings -> context.Hospital |> Option.bind (fun h -> settings.Help |> Map.tryFind h))
            |> Deferred.defaultValue None

        // the value of a help setting, or the placeholder when the setting is not set
        let setting get placeholder = help |> Option.bind get |> Option.defaultValue placeholder

        let linkPlaceholder = Terms.``Help Placeholder Link`` |> getTerm "[link]"

        let whatIsTitle = Terms.``Help What Is GenPRES`` |> getTerm "What is GenPRES?"

        let hospitalName =
            context.Hospital
            |> Option.defaultWith (fun () -> Terms.``Help Placeholder Hospital`` |> getTerm "[hospital]")

        let pharmacyName =
            Terms.``Help Placeholder Pharmacy``
            |> getTerm "[pharmacy]"
            |> setting _.Pharmacy

        let ehrName = Terms.``Help Placeholder Ehr`` |> getTerm "[EHR]" |> setting _.Ehr

        let whatIsText =
            Terms.``Help What Is GenPRES Text``
            |> getTerm
                "GenPRES is software that helps care providers prescribe total parenteral nutrition and continuous medication for patients of the PICU and NICU of {0}. GenPRES combines the data of the child, such as weight and age, with knowledge from, among others, the Kinderformularium and the pharmacy. With that, GenPRES makes a proposal for the patient. GenPRES rounds this proposal to the strengths and volumes the pharmacy of {1} has. The care provider evaluates the proposal, decides on the final prescription and takes it over in {2}."
            |> TermText.fill [ hospitalName; pharmacyName; ehrName ]

        let tourText =
            Terms.``Help Tour``
            |> getTerm "Follow the guided tour of all functions of GenPRES."

        // the tour line is a link when the tour link is set, else the text with the link placeholder
        let tourLine =
            match help |> Option.bind _.TourUrl with
            | Some url ->
                JSX.jsx
                    $"""
                import Link from '@mui/material/Link';
                <Link href={url} target="_blank" rel="noopener" variant="body2" fontWeight="500">{tourText}</Link>
                """
            | None ->
                let text = $"%s{tourText} %s{linkPlaceholder}"

                JSX.jsx
                    $"""
                import Typography from '@mui/material/Typography';
                <Typography variant="body2" fontWeight="500">{text}</Typography>
                """

        let symbolsTitle = Terms.``Help Symbols`` |> getTerm "What do the symbols mean?"

        let symbolsText =
            Terms.``Help Symbols Text``
            |> getTerm "A coloured line with an icon under your prescription means there is something to note:"

        let alertRow =
            Terms.``Help Symbol Alert``
            |> getTerm "This is not right."
            |> symbolRow Severity.Alert

        let warningRow =
            Terms.``Help Symbol Warning``
            |> getTerm "Note. GenPRES cannot check this."
            |> symbolRow Severity.Warning

        let cautionRow =
            Terms.``Help Symbol Caution``
            |> getTerm "This differs from what is normal."
            |> symbolRow Severity.Caution

        let contactPlaceholder = Terms.``Help Placeholder Contact`` |> getTerm "[department] · [phone/e-mail]"

        let feedbackContactPlaceholder =
            Terms.``Help Placeholder Feedback Contact``
            |> getTerm "[contact person] · [phone/e-mail]"

        let unavailablePlaceholder =
            Terms.``Help Placeholder Unavailable`` |> getTerm "[fallback option] · [phone]"

        let malfunctionRow =
            contactPlaceholder
            |> setting _.MalfunctionContact
            |> contactRow (Terms.``Help Report Malfunction`` |> getTerm "Malfunction or error message")

        let prescribingRow =
            contactPlaceholder
            |> setting _.PrescribingContact
            |> contactRow (Terms.``Help Report Prescribing`` |> getTerm "Question about prescribing")

        let feedbackRow =
            feedbackContactPlaceholder
            |> setting _.FeedbackContact
            |> contactRow (Terms.``Help Report Feedback`` |> getTerm "Feedback or improvement")

        let unavailableRow =
            unavailablePlaceholder
            |> setting _.UnavailableContact
            |> contactRow (Terms.``Help Report Unavailable`` |> getTerm "GenPRES not available")

        let reportTitle = Terms.``Help Report`` |> getTerm "Reporting and help"

        // The questions and their answers will be localization terms; the questions are still to be provided.
        let questions: HelpQuestion list = []

        let search, setSearch = React.useState ""

        // the chosen category; None shows every category
        let category, setCategory = React.useState (None: HelpCategory option)

        let faqHeading = Terms.``Help FAQ Heading`` |> getTerm "Frequently asked questions"
        let faqText =
            Terms.``Help FAQ Text``
            |> getTerm "Answers to questions about the use of GenPRES."

        let searchPlaceholder = Terms.``Help FAQ Search`` |> getTerm "Search the frequently asked questions..."

        let searchField =
            Components.SearchField.View
                {|
                    label = searchPlaceholder
                    value = search
                    onChange = setSearch
                    disabled = false
                |}

        let categoryCard cat icon title subtitle =
            let selected = category = Some cat

            // a second click on the chosen category shows all categories again
            let onClick = fun _ -> (if selected then None else Some cat) |> setCategory

            let paperSx =
                {|
                    height = "100%"
                    borderColor = if selected then "primary.main" else "divider"
                |}

            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            import CardActionArea from '@mui/material/CardActionArea';
            import Paper from '@mui/material/Paper';
            import Typography from '@mui/material/Typography';
            <Paper variant="outlined" sx={paperSx}>
                <CardActionArea onClick={onClick} sx={cardSx} aria-pressed={selected}>
                    <Box sx={accentIconSx}>{icon}</Box>
                    <Typography variant="subtitle1" sx={sectionTitleSx}>{title}</Typography>
                    <Typography variant="body2" color="text.secondary">{subtitle}</Typography>
                </CardActionArea>
            </Paper>
            """

        let personIcon =
            JSX.jsx
                $"""
            import PersonOutline from '@mui/icons-material/PersonOutlineOutlined';
            <PersonOutline />
            """

        let infoIcon =
            JSX.jsx
                $"""
            import InfoOutlined from '@mui/icons-material/InfoOutlined';
            <InfoOutlined />
            """

        let accountCard =
            categoryCard
                HelpCategory.Account
                personIcon
                (Terms.``Help Category Account`` |> getTerm "Account")
                (Terms.``Help Category Account Text`` |> getTerm "PIN code and privacy")

        let workingCard =
            categoryCard
                HelpCategory.Working
                infoIcon
                (Terms.``Help Category Working`` |> getTerm "Working with GenPRES")
                (Terms.``Help Category Working Text``
                 |> getTerm "Questions about prescribing and the software")

        let errorsCard =
            categoryCard
                HelpCategory.Errors
                Mui.Icons.WarningAmber
                (Terms.``Help Category Errors`` |> getTerm "Errors and malfunctions")
                (Terms.``Help Category Errors Text``
                 |> getTerm "Something does not work or is not right")

        let otherCard =
            categoryCard
                HelpCategory.Other
                Mui.Icons.HelpOutline
                (Terms.``Help Category Other`` |> getTerm "Other questions")
                (Terms.``Help Category Other Text``
                 |> getTerm "Is your question not listed? Look here.")

        let categoriesHeading = Terms.``Help Categories`` |> getTerm "What is your question about?"

        // the questions show when the user searches or chooses a category
        let questionList =
            if search.Trim() = "" && category.IsNone then
                null
            else
                match questions |> HelpQuestion.filter search category with
                | [] ->
                    let noQuestionsText = Terms.``Help No Questions`` |> getTerm "No questions found."

                    JSX.jsx
                        $"""
                    import Typography from '@mui/material/Typography';
                    <Typography variant="body2" color="text.secondary">{noQuestionsText}</Typography>
                    """
                | qs ->
                    let items =
                        qs
                        |> List.toArray
                        |> Array.mapi (fun i q ->
                            JSX.jsx
                                $"""
                            import Accordion from '@mui/material/Accordion';
                            import AccordionSummary from '@mui/material/AccordionSummary';
                            import AccordionDetails from '@mui/material/AccordionDetails';
                            import Typography from '@mui/material/Typography';
                            <Accordion key={i} variant="outlined">
                                <AccordionSummary expandIcon={Mui.Icons.ExpandMoreIcon}>
                                    <Typography variant="subtitle2">{q.Question}</Typography>
                                </AccordionSummary>
                                <AccordionDetails>
                                    <Typography variant="body2">{q.Answer}</Typography>
                                </AccordionDetails>
                            </Accordion>
                            """
                        )

                    JSX.jsx
                        $"""
                    import Box from '@mui/material/Box';
                    <Box>{items}</Box>
                    """

        // an action card that opens its link in a new tab when the link is set, else shows the link placeholder
        let actionCard icon title text url =
            let content body =
                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                import Typography from '@mui/material/Typography';
                <Box sx={actionRowSx}>
                    <Box sx={accentIconSx}>{icon}</Box>
                    <Box>
                        <Typography variant="subtitle1" sx={sectionTitleSx}>{title}</Typography>
                        <Typography variant="body2" color="text.secondary">{body}</Typography>
                    </Box>
                </Box>
                """

            match url with
            | Some href ->
                JSX.jsx
                    $"""
                import CardActionArea from '@mui/material/CardActionArea';
                import Paper from '@mui/material/Paper';
                <Paper variant="outlined">
                    <CardActionArea href={href} target="_blank" rel="noopener" sx={cardSx}>
                        {content text}
                    </CardActionArea>
                </Paper>
                """
            | None ->
                let body = $"%s{text} %s{linkPlaceholder}"

                JSX.jsx
                    $"""
                import Paper from '@mui/material/Paper';
                <Paper variant="outlined" sx={cardSx}>{content body}</Paper>
                """

        let mailIcon =
            JSX.jsx
                $"""
            import MailOutline from '@mui/icons-material/MailOutlineOutlined';
            <MailOutline />
            """

        let supportIcon =
            JSX.jsx
                $"""
            import Support from '@mui/icons-material/Support';
            <Support />
            """

        let feedbackCard =
            actionCard
                mailIcon
                (Terms.``Help Feedback`` |> getTerm "Give feedback")
                (Terms.``Help Feedback Text``
                 |> getTerm "Do you have an idea, remark or complaint about GenPRES? Let us know.")
                (help |> Option.bind _.FeedbackUrl)

        let problemCard =
            actionCard
                supportIcon
                (Terms.``Help Problem`` |> getTerm "Report a problem")
                (Terms.``Help Problem Text`` |> getTerm "Report an error or a malfunction.")
                (help |> Option.bind _.ProblemUrl)

        let needHelpHeading = Terms.``Help Need Help`` |> getTerm "Need help?"

        let needHelpText =
            Terms.``Help Need Help Text``
            |> getTerm "Can you not find your answer in the frequently asked questions? We are happy to help."

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Paper from '@mui/material/Paper';
        import Typography from '@mui/material/Typography';
        <Box sx={pageSx}>
            <Paper variant="outlined" sx={cardSx}>
                <Typography variant="h6" sx={titleSx}>{whatIsTitle}</Typography>
                <Typography variant="body2" sx={paragraphSx}>{whatIsText}</Typography>
                {tourLine}
            </Paper>
            <Box sx={twoColumnSx}>
                <Paper variant="outlined" sx={cardSx}>
                    <Typography variant="h6" sx={titleSx}>{symbolsTitle}</Typography>
                    <Typography variant="body2">{symbolsText}</Typography>
                    {alertRow}
                    {warningRow}
                    {cautionRow}
                </Paper>
                <Paper variant="outlined" sx={reportCardSx}>
                    <Typography variant="h6" sx={titleSx}>{reportTitle}</Typography>
                    {malfunctionRow}
                    {prescribingRow}
                    {feedbackRow}
                    {unavailableRow}
                </Paper>
            </Box>
            <Box>
                <Typography variant="h5" sx={sectionTitleSx}>{faqHeading}</Typography>
                <Typography variant="body2" color="text.secondary" sx={paragraphSx}>{faqText}</Typography>
                {searchField}
            </Box>
            <Box>
                <Typography variant="h6" sx={titleSx}>{categoriesHeading}</Typography>
                <Box sx={threeColumnSx}>
                    {accountCard}
                    {workingCard}
                    {errorsCard}
                    {otherCard}
                </Box>
            </Box>
            {questionList}
            <Box>
                <Typography variant="h6" sx={titleSx}>{needHelpHeading}</Typography>
                <Typography variant="body2" color="text.secondary" sx={paragraphSx}>{needHelpText}</Typography>
                <Box sx={twoColumnSx}>
                    {feedbackCard}
                    {problemCard}
                </Box>
            </Box>
        </Box>
        """
