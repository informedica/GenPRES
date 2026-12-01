namespace Informedica.GenPRES.Client.Core.Helpers

/// Copies the choices of the prescribing filter to the formulary page, and the generic, form and route of the
/// prescribing filter to the parenteralia page.
module FilterSync =

    open Informedica.GenPRES.Shared.Types


    /// Copies the choices of the prescribing filter to the formulary.
    let syncFilterToFormulary (filter: Filter) (form: Formulary) : Formulary =
        { form with
            Indication = filter.Indication
            Generic = filter.Generic
            Route = filter.Route
            Form = filter.Form
            DoseType = filter.DoseType
        }


    /// Copies the generic, form and route of the prescribing filter to the parenteralia page.
    let syncFilterToParenteralia (filter: Filter) (par: Parenteralia) : Parenteralia =
        { par with
            Generic = filter.Generic
            Form = filter.Form
            Route = filter.Route
        }
