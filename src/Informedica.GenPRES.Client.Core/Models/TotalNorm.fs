namespace Informedica.GenPRES.Client.Core.Models

/// The norms of the intake totals that the prescriber sets for a patient. Only the client uses them.
module TotalNorm =

    open Informedica.GenPRES.Shared.Types


    /// Whether a norm is valid: no bound is negative and the minimum does not exceed the maximum. A norm with
    /// only a minimum, only a maximum or no bound is valid.
    let isValid (norm: TotalNorm) =
        let notNegative = Option.forall (fun bound -> bound >= 0m)

        norm.Min |> notNegative
        && norm.Max |> notNegative
        && match norm.Min, norm.Max with
           | Some min, Some max -> min <= max
           | _ -> true


    /// Sets a norm in the norms, replacing the norm with the same name.
    let set (norm: TotalNorm) (norms: TotalNorm[]) =
        norms |> Array.filter (fun n -> n.Name <> norm.Name) |> Array.append [| norm |]


    /// Removes the norm with the name from the norms, so the total has the norm of the Totals sheet again.
    let remove name (norms: TotalNorm[]) = norms |> Array.filter (fun n -> n.Name <> name)


    /// Whether the norms hold a norm with the name, which means the prescriber set the norm of that total.
    let isSet name (norms: TotalNorm[]) = norms |> Array.exists (fun n -> n.Name = name)
