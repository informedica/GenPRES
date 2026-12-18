namespace Views


/// Shows the formulary page: filters for indication, medication, route, form and dose type, the dose rule text and the
/// dose check.
module Formulary =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.StateMachines

    open Fable.Core
    open Fable.React
    open Feliz
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Shared.Types
    open Elmish
    open OrderContextMachine


    /// Applies one filter choice or a clear to the formulary and sends the formulary to the App.
    module private Elmish =


        type Msg =
            | GenericChange of string option
            | IndicationChange of string option
            | RouteChange of string option
            | FormChange of string option
            | DoseTypeChange of string option
            | Clear


        /// Applies one filter choice to the formulary and sends it to the App. The selects read the
        /// formulary of the App, not a copy, so they show what is filtered on.
        let update (formulary: Deferred<Formulary>) updateFormulary (msg: Msg) : unit =
            let clear (form: Formulary) =
                { form with
                    Indications = [||]
                    Indication = None
                    Generics = [||]
                    Generic = None
                    Routes = [||]
                    Route = None
                    Forms = [||]
                    Form = None
                    DoseTypes = [||]
                    DoseType = None
                    PatientCategories = [||]
                    PatientCategory = None
                }

            match msg with
            | Clear ->
                match formulary with
                | Resolved form -> form |> clear |> updateFormulary
                | _ -> ()

            | IndicationChange s ->
                match formulary with
                | Resolved form ->
                    if s |> Option.isNone then
                        { form with
                            Indication = None
                            Indications = [||]
                        }
                    else
                        { form with Indication = s }
                    |> updateFormulary
                | _ -> ()

            | GenericChange s ->
                match formulary with
                | Resolved form ->
                    if s |> Option.isNone then
                        { form with
                            Generic = None
                            Generics = [||]
                            Indication = None
                            Indications = [||]
                            Form = None
                            Forms = [||]
                            DoseType = None
                            DoseTypes = [||]
                        }
                    else
                        { form with Generic = s }
                    |> updateFormulary
                | _ -> ()

            | RouteChange s ->
                match formulary with
                | Resolved form ->
                    { form with
                        DoseType = None
                        DoseTypes = [||]
                        Forms = [||]
                        Form = None
                        Route = s
                    }
                    |> updateFormulary
                | _ -> ()

            | FormChange s ->
                match formulary with
                | Resolved form ->
                    { form with
                        DoseType = None
                        DoseTypes = [||]
                        Form = s
                    }
                    |> updateFormulary
                | _ -> ()

            | DoseTypeChange s ->
                match formulary with
                | Resolved form ->
                    { form with DoseType = s |> Option.map DoseTypeText.doseTypeFromString }
                    |> updateFormulary
                | _ -> ()

    open Elmish


    [<JSX.Component>]
    let View (props: {| appEnv: obj |}) =
        let envFormulary = AppEnv.asEnv<AppEnv.IFormulary> props.appEnv
        let formulary = envFormulary.Formulary
        let updateFormulary = envFormulary.UpdateFormulary

        let localizationTerms = (AppEnv.asEnv<AppEnv.ILocalization> props.appEnv).LocalizationTerms

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization
        let isMobile = Mui.Hooks.useIsMobile ()

        let getTerm = Global.getLocalizedTerm localizationTerms lang

        let dispatch msg = msg |> update formulary updateFormulary

        let select = Components.FilterSelect.scroll
        let autoComplete = Components.FilterSelect.typed


        let isNarrow = Mui.Hooks.useIsNarrow ()

        let stackDirection = if isNarrow then "column" else "row"

        // In a row, typed and scroll filters differ in height, so their input lines meet only at the bottom.
        let stackSx = {| alignItems = if isNarrow then "stretch" else "flex-end" |}

        let markdownBoxSx = {| color = Mui.Colors.Indigo.``900`` |}

        let doseCheckHeading =
            Terms.``Formulary Dose Check``
            |> getTerm "Dose check according to the G-Standaard"

        let doseCheckHeadingSx =
            {|
                marginTop = 2
                fontWeight = "bold"
                color = Mui.Colors.Indigo.``900``
            |}

        let doseCheckLineSx = {| marginTop = 0.5 |}

        let doseCheckAlertSx = {| marginTop = 1 |}

        let textOf = TextBlockDisplay.blockText

        let isAllValid (blocks: TextBlock[]) =
            blocks
            |> Array.forall (
                function
                | Valid _ -> true
                | _ -> false
            )

        let isAllCaution (blocks: TextBlock[]) =
            (blocks |> Array.isEmpty |> not)
            && blocks
               |> Array.forall (
                   function
                   | Caution _ -> true
                   | _ -> false
               )

        let renderDoseCheck (form: Formulary) =
            if form.DoseCheck |> Array.isEmpty then
                null |> toReact
            elif form.DoseCheck |> isAllValid then
                let text = form.DoseCheck |> Array.map textOf |> String.concat " "

                let notice =
                    Components.Notice.View
                        {|
                            kind = Components.Notice.Kind.Success
                            title = None
                            message = text
                            action = None
                            onClose = None
                        |}

                JSX.jsx
                    $"""
                    <Box>
                        <Typography sx={doseCheckHeadingSx}>
                            {doseCheckHeading}
                        </Typography>
                        <Box sx={doseCheckAlertSx}>{notice}</Box>
                    </Box>
                    """
                |> toReact
            elif form.DoseCheck |> isAllCaution then
                let text = form.DoseCheck |> Array.map textOf |> String.concat " "

                let notice =
                    Components.Notice.View
                        {|
                            kind = Components.Notice.Kind.Info
                            title = None
                            message = text
                            action = None
                            onClose = None
                        |}

                JSX.jsx
                    $"""
                    <Box>
                        <Typography sx={doseCheckHeadingSx}>
                            {doseCheckHeading}
                        </Typography>
                        <Box sx={doseCheckAlertSx}>{notice}</Box>
                    </Box>
                    """
                |> toReact
            else
                let lines =
                    form.DoseCheck
                    |> Array.map (fun tb ->
                        JSX.jsx
                            $"""
                            <Box sx={doseCheckLineSx}>
                                {tb |> Mui.TypoGraphy.fromTextBlock}
                            </Box>
                            """
                    )
                    |> unbox<seq<ReactElement>>
                    |> React.Fragment

                JSX.jsx
                    $"""
                    <Box>
                        <Typography sx={doseCheckHeadingSx}>
                            {doseCheckHeading}
                        </Typography>
                        {lines}
                    </Box>
                    """
                |> toReact

        // The heading names the sources of the dose rules when the dose rule text is shown.
        let heading =
            let term = Formulary |> getTerm "Formulary"

            match formulary with
            | Resolved form
            | Refreshing form when form.Sources |> Array.isEmpty |> not ->
                let names = form.Sources |> String.concat ", "
                $"%s{term} %s{names}"
            | _ -> term

        let content =
            JSX.jsx
                $"""
            import CardContent from '@mui/material/CardContent';
            import Typography from '@mui/material/Typography';
            import Stack from '@mui/material/Stack';
            import Paper from '@mui/material/Paper';

            <CardContent>
                <Stack direction="column" spacing={3}>

                    <Typography sx={ {| fontSize = 14 |} } color="text.secondary" gutterBottom>
                        {heading}
                    </Typography>
                    {match formulary with
                     | Resolved form
                     | Refreshing form -> form.Indication, form.Indications
                     | _ -> None, [||]
                     |> fun (sel, items) ->
                         let lbl = Terms.``Formulary Indications`` |> getTerm "Indications"

                         if isMobile then
                             items
                             |> Array.map (fun s -> s, s)
                             |> select lbl sel (IndicationChange >> dispatch)
                         else
                             items |> autoComplete lbl sel (IndicationChange >> dispatch)

                }
                    <Stack direction={stackDirection} sx={stackSx} spacing={3} >
                        {match formulary with
                         | Resolved form
                         | Refreshing form -> form.Generic, form.Generics
                         | _ -> None, [||]
                         |> fun (sel, items) ->
                             let lbl = Terms.``Formulary Medications`` |> getTerm "Medications"

                             if isMobile then
                                 items |> Array.map (fun s -> s, s) |> select lbl sel (GenericChange >> dispatch)
                             else
                                 items |> autoComplete lbl sel (GenericChange >> dispatch)}
                        {match formulary with
                         | Resolved form
                         | Refreshing form -> form.Route, form.Routes
                         | _ -> None, [||]
                         |> fun (sel, items) ->
                             let lbl = Terms.``Formulary Routes`` |> getTerm "Routes"

                             if isMobile then
                                 items |> Array.map (fun s -> s, s) |> select lbl sel (RouteChange >> dispatch)
                             else
                                 items |> autoComplete lbl sel (RouteChange >> dispatch)}
                        {match formulary with
                         | Resolved form
                         | Refreshing form -> form.Form, form.Forms
                         | _ -> None, [||]
                         |> fun (sel, items) ->
                             let lbl = Terms.``Pharmaceutical Form`` |> getTerm "Pharmaceutical form"

                             if isMobile then
                                 items |> Array.map (fun s -> s, s) |> select lbl sel (FormChange >> dispatch)
                             else
                                 items |> autoComplete lbl sel (FormChange >> dispatch)}
                        {match formulary with
                         | Resolved form
                         | Refreshing form ->
                             (form.DoseType, form.DoseTypes)
                             |> fun (sel, items) ->
                                 let lbl = Terms.``Dose Types`` |> getTerm "Dose types"
                                 let sel = sel |> Option.map DoseTypeText.doseTypeToString

                                 items
                                 |> Array.map (fun s -> s |> DoseTypeText.doseTypeToString, s |> DoseTypeText.doseTypeToDescription)
                                 |> select lbl sel (DoseTypeChange >> dispatch)

                         | _ -> null

                }
                    </Stack>

                    <Box sx={ {| marginTop = 2 |} }>
                        <Button variant="text" onClick={fun _ -> Clear |> dispatch} fullWidth startIcon={Mui.Icons.Delete} >
                            {Delete |> getTerm "Delete"}
                        </Button>
                    </Box>
                </Stack>

                <Box sx={markdownBoxSx} >
                    {match formulary with
                     | Resolved form
                     | Refreshing form -> form.Markdown |> Components.MarkdownView.view
                     | _ -> null |> toReact

                }
                </Box>

                {match formulary with
                 | Resolved form
                 | Refreshing form -> renderDoseCheck form
                 | _ -> null |> toReact}

            </CardContent>
            """

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Card from '@mui/material/Card';
        import CardActions from '@mui/material/CardActions';
        import CardContent from '@mui/material/CardContent';
        import Button from '@mui/material/Button';
        import Typography from '@mui/material/Typography';

        <Box>
                {content}
        </Box>
        """
