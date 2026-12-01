namespace Informedica.GenForm.Lib


/// Creates a pharmaceutical form from a text, a solution when the text contains vloeistof and a solid otherwise, and
/// returns the text.
module PharmaceuticalForm =

    open Informedica.Utils.Lib.BCL


    let fromString s =
        match s with
        | _ when s |> String.containsCapsInsens "vloeistof" -> s |> Solution
        | _ -> s |> Solid


    let toString =
        function
        | Solution s
        | Solid s -> s
