namespace Views


/// Shows the parenteralia page: filters for medication, form and route, and the preparation instruction as Markdown.
module Parenteralia =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.StateMachines


    open Fable.Core
    open Feliz
    open Feliz.UseElmish
    open Elmish
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Models
    open OrderContextMachine


    /// Applies one filter choice to the parenteralia filter and sends the filter to the App; an emptied select clears
    /// the whole filter.
    module private Elmish =


        type Msg =
            | Clear
            | GenericChange of string option
            | FormChange of string option
            | RouteChange of string option


        /// Applies one choice to the parenteralia filter and sends the filter to the App; an emptied select
        /// clears the whole filter. The selects read the filter of the App, not a copy, so they show what is
        /// filtered on.
        let update (parentaralia: Deferred<Parenteralia>) updateParenteralia (msg: Msg) : unit =

            match msg with
            | Clear ->
                match parentaralia with
                | Resolved par -> Parenteralia.empty |> updateParenteralia
                | _ -> ()

            | GenericChange s ->
                match parentaralia with
                | Resolved par ->
                    if s |> Option.isNone then
                        Parenteralia.empty
                    else
                        { par with Generic = s }
                    |> updateParenteralia
                | _ -> ()

            | FormChange s ->
                match parentaralia with
                | Resolved par ->
                    if s |> Option.isNone then
                        Parenteralia.empty
                    else
                        { par with Form = s }
                    |> updateParenteralia
                | _ -> ()

            | RouteChange s ->
                match parentaralia with
                | Resolved par ->
                    if s |> Option.isNone then
                        Parenteralia.empty
                    else
                        { par with Route = s }
                    |> updateParenteralia
                | _ -> ()


    open Elmish


    [<JSX.Component>]
    let View (props: {| appEnv: obj |}) =
        let envParenteralia = AppEnv.asEnv<AppEnv.IParenteralia> props.appEnv
        let parenteralia = envParenteralia.Parenteralia
        let updateParenteralia = envParenteralia.UpdateParenteralia

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization
        let isMobile = Mui.Hooks.useIsNarrow ()

        let getTerm = Global.getLocalizedTerm HasNotStartedYet lang

        let dispatch msg = msg |> update parenteralia updateParenteralia

        let responsiveFilter = Components.FilterSelect.responsive isMobile

        let stackDirection = if isMobile then "column" else "row"

        // In a row, the filters and the delete button line up at the bottom.
        let stackSx = {| alignItems = if isMobile then "stretch" else "flex-end" |}

        let content =
            let subtitleSx =
                {|
                    fontSize = 14
                    pb = 2
                |}

            // The preparation instruction has three heading levels, each a step smaller: the medication in the
            // colour of the body text, the sections in the primary colour and the conditions in the secondary
            // text colour.
            let markdownSx =
                {|
                    color = "text.primary"
                    ``& h1`` =
                        {|
                            fontSize = "1.5rem"
                            fontWeight = 500
                            mt = 3
                            mb = 1
                        |}
                    ``& h2`` =
                        {|
                            fontSize = "1.15rem"
                            fontWeight = 500
                            color = "primary.main"
                            mt = 3
                            mb = 1
                            pb = 0.5
                            borderBottom = 1
                            borderColor = "divider"
                        |}
                    ``& h3`` =
                        {|
                            fontSize = "1rem"
                            fontWeight = 500
                            color = "text.secondary"
                            mt = 2
                            mb = 0.5
                        |}
                    ``& ul`` =
                        {|
                            mt = 0.5
                            mb = 0.5
                            pl = 3
                        |}
                    ``& li`` = {| mb = 0.25 |}
                    ``& p`` =
                        {|
                            mt = 0.5
                            mb = 0.5
                        |}
                |}

            JSX.jsx
                $"""
            import CardContent from '@mui/material/CardContent';
            import Typography from '@mui/material/Typography';
            import Stack from '@mui/material/Stack';
            import Paper from '@mui/material/Paper';

            <CardContent>
                <Typography sx={subtitleSx} color="text.secondary" gutterBottom>
                    {Terms.Parenteralia |> getTerm "Parenteralia"}
                </Typography>
                <Stack direction={stackDirection} sx={stackSx} spacing={3} >
                    {match parenteralia with
                     | Resolved par
                     | Refreshing par -> par.Generic, par.Generics
                     | _ -> None, [||]
                     |> fun (sel, items) ->
                         items
                         |> responsiveFilter (Terms.``Formulary Medications`` |> getTerm "Medications") sel (GenericChange >> dispatch)

                }
                    {match parenteralia with
                     | Resolved par
                     | Refreshing par -> par.Form, par.Forms
                     | _ -> None, [||]
                     |> fun (sel, items) ->
                         if items |> Array.isEmpty then
                             null
                         else
                             items
                             |> responsiveFilter (Terms.Form |> getTerm "Form") sel (FormChange >> dispatch)}
                    {match parenteralia with
                     | Resolved par
                     | Refreshing par -> par.Route, par.Routes
                     | _ -> None, [||]
                     |> fun (sel, items) ->
                         items
                         |> responsiveFilter (Terms.``Formulary Routes`` |> getTerm "Routes") sel (RouteChange >> dispatch)

                }

                    <Box sx={ {| marginTop = 2 |} }>
                        <Button variant="text" onClick={fun _ -> Clear |> dispatch} fullWidth startIcon={Mui.Icons.Delete} >
                            {Terms.Delete |> getTerm "Delete"}
                        </Button>
                        </Box>

                </Stack>
                <Box sx={markdownSx} >
                    {match parenteralia with
                     | Resolved par
                     | Refreshing par -> par.Markdown |> Components.MarkdownView.view
                     | _ -> null

                }
                </Box>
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

        <Box sx={ {| height = "100%" |} }>
                {content}
        </Box>
        """
