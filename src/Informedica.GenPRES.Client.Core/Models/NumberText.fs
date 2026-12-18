namespace Informedica.GenPRES.Client.Core.Models

/// Formats a number in the language of the user.
module NumberText =

    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Localization


    /// Formats d in the language lang, with at least prec significant digits and without trailing zeros. A negative
    /// prec keeps every decimal. English has a decimal point and the other languages a decimal comma; every language
    /// has a narrow no-break space between the thousands.
    let ofDecimal lang prec d =
        let text = d |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision prec

        match lang with
        | English -> text |> String.replace "," "."
        | Dutch
        | French
        | German
        | Spanish
        | Italian -> text


    /// Formats d in the language lang with all its decimals, for a value that must not be rounded.
    let exact lang d = d |> ofDecimal lang -1
