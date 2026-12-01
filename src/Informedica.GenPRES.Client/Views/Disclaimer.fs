namespace Views


/// Shows the disclaimer text with a language menu and a button that reports acceptance to the caller.
module Disclaimer =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers

    open Fable.Core
    open Feliz


    let private text =
        """
ONLY FOR TEST/DEMO!!
This application is intended for use by healthcare professionals only.
It is not intended for use by patients or the general public.
The information provided is not intended to replace the advice of a healthcare professional.
The information provided is not intended to be used for the diagnosis or treatment of a health problem or disease.
Always consult with a healthcare professional if you have any concerns about your condition or treatment.
The information provided is not intended to be used for the diagnosis or treatment of a health problem or disease.
Always consult with a healthcare professional if you have any concerns about your condition or treatment.
This application has not been certified as a medical device and is not intended to be used as such.
        """

    open Informedica.GenPRES.Shared

    [<JSX.Component>]
    let View
        (props:
            {|
                languages: Localization.Locales[]
                switchLang: Localization.Locales -> unit
                localizationTerms: Deferred<string[][]>
                accept: bool -> unit
            |})
        =

        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization

        let getTerm = Global.getLocalizedTerm props.localizationTerms lang

        let langBtn =
            Components.Localization.View
                {|
                    languages = props.languages
                    switchLang = props.switchLang
                |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Card from '@mui/material/Card';
        import CardActions from '@mui/material/CardActions';
        import CardHeader from '@mui/material/CardHeader';
        import CardContent from '@mui/material/CardContent';
        import Button from '@mui/material/Button';
        import Typography from '@mui/material/Typography';

        <Card sx={ {| p = 4 |} } variant="outlined">
            <CardHeader
                action={langBtn}
                title={(Disclaimer |> getTerm "Disclaimer ONLY FOR TEST/DEMO").ToUpper()} />
            <CardContent>
                <Typography variant="body2">
                    {Terms.``Disclaimer text`` |> getTerm text}
                </Typography>
            </CardContent>
            <CardActions>
                <Button
                    variant="contained"
                    color="primary"
                    onClick={fun _ -> props.accept true}>
                    {Terms.``Disclaimer accept`` |> getTerm "I understand"}
                </Button>
            </CardActions>
        </Card>
        """
