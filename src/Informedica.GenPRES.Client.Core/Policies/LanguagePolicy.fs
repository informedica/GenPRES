namespace Informedica.GenPRES.Client.Core.Policies

/// Decides which language the client shows: the language of the url parameter lan or the choice of the user, else the
/// server default from the setting GENPRES_LANG, else Dutch.
module LanguagePolicy =

    open Informedica.GenPRES.Shared.Localization


    /// The current language, and whether the url or the user chose it. Once chosen, the server
    /// default no longer applies, whatever order the messages arrive in.
    type Language =
        {
            /// The language shown.
            Current: Locales
            /// Whether the url or the user chose it.
            Chosen: bool
        }


    /// Returns the language at the start, after a url change, after a choice by the user and after the server default
    /// arrives.
    module Language =

        /// Dutch: the language until the server settings arrive, and if they never do.
        let fallback = Dutch


        /// The start language: the url language, marked as chosen, or else the fallback, not chosen.
        let initial (url: Locales option) =
            {
                Current = url |> Option.defaultValue fallback
                Chosen = url.IsSome
            }


        /// The language after a navigation: a lan parameter in the url changes it; without one it stays.
        let onUrl (url: Locales option) (language: Language) =
            match url with
            | Some l ->
                {
                    Current = l
                    Chosen = true
                }
            | None -> language


        /// The language the user picks.
        let choose (l: Locales) (_: Language) =
            {
                Current = l
                Chosen = true
            }


        /// The language after the server default arrives: the default, unless the url chose one. The user
        /// cannot choose earlier, because start-up waits for the settings.
        let onServerDefault (l: Locales) (language: Language) =
            if language.Chosen then
                language
            else
                { language with Current = l }
