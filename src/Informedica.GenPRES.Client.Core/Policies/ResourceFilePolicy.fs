namespace Informedica.GenPRES.Client.Core.Policies

/// Finds the resource file that a file picked by the user is meant for.
module ResourceFilePolicy =

    open Informedica.GenPRES.Shared.Api


    /// Returns the extension of a file name in lower case, with the dot. Empty for a name without a dot.
    let extension (name: string) =
        match name.LastIndexOf "." with
        | -1 -> ""
        | i -> name.Substring(i).ToLowerInvariant()


    /// Returns the resource file that a picked file is meant for, or None when no resource file matches. The extension
    /// must be the same. When more than one resource file has the extension, the start of the name decides, so
    /// product (1).cache matches the products.
    let tryMatch (name: string) files =
        match files |> Array.filter (fun file -> extension file.FileName = extension name) with
        | [| file |] -> Some file
        | sameExtension ->
            sameExtension
            |> Array.tryFind (fun file -> name.ToLowerInvariant().StartsWith(ResourceFileKind.key file.Kind))
