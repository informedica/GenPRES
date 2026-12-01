namespace Informedica.Utils.Lib

/// Holds the data directory of the application domain, or an empty string when the application domain has none.
module App =

    open System


    /// Get the data directory of the application
    let dataDir =
        if
            AppDomain.CurrentDomain |> isNull
            || AppDomain.CurrentDomain.GetData("DataDirectory") |> isNull
        then
            ""
        else
            AppDomain.CurrentDomain.GetData("DataDirectory").ToString()
