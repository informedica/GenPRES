namespace Informedica.GenPRES.Client.Core.Policies


/// Decides which items of the totals changed since the totals were last shown. Totals from another source give no
/// changed items.
module TotalsChangePolicy =

    open Informedica.GenPRES.Client.Core.Models

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models


    /// The totals last shown and where they came from.
    type Seen =
        {
            /// What the totals are of, such as the plan of one patient.
            Source: string
            /// The totals as last shown.
            Totals: Totals
        }


    /// The names of the shown items whose value differs between two totals. An item without a value is not
    /// shown, so an item that disappeared is not listed.
    let changedItems previous current =
        TotalsDisplay.intakeRows
        |> Array.map Array.head
        |> Array.filter (fun name ->
            let now = TotalsDisplay.substanceValue current name

            not (Array.isEmpty now) && now <> TotalsDisplay.substanceValue previous name
        )


    /// The totals as first shown: nothing changed yet.
    let initial source totals =
        {
            Source = source
            Totals = totals
        }


    /// Returns the totals after they are shown again, with the names of the changed items; no names when
    /// the source changed.
    let observe source totals seen =
        let changed =
            if source = seen.Source then
                changedItems seen.Totals totals
            else
                [||]

        initial source totals, changed
