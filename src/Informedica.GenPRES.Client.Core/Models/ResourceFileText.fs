namespace Informedica.GenPRES.Client.Core.Models

/// Names the resource files on the settings page.
module ResourceFileText =

    open Informedica.GenPRES.Shared.Api


    /// The term with the name of a resource file.
    let term kind =
        match kind with
        | ResourceFileKind.Rules -> Terms.``Resource File Rules``
        | ResourceFileKind.Localization -> Terms.``Resource File Localization``
        | ResourceFileKind.Help -> Terms.``Resource File Help``
        | ResourceFileKind.Products -> Terms.``Resource File Products``
        | ResourceFileKind.Substances -> Terms.``Resource File Substances``
        | ResourceFileKind.DoseRules -> Terms.``Resource File Dose Rules``
        | ResourceFileKind.Groups -> Terms.``Resource File Groups``


    /// The English text of a resource file term, used when the localization has no translation or has not loaded.
    /// Returns the name of any other term.
    let english =
        function
        | Terms.``Resource File Rules`` -> "Rules"
        | Terms.``Resource File Localization`` -> "Localization"
        | Terms.``Resource File Help`` -> "Help settings"
        | Terms.``Resource File Products`` -> "G-Standaard products"
        | Terms.``Resource File Substances`` -> "G-Standaard substances"
        | Terms.``Resource File Dose Rules`` -> "G-Standaard dose rules"
        | Terms.``Resource File Groups`` -> "G-Standaard ATC groups"
        | term -> $"{term}"
