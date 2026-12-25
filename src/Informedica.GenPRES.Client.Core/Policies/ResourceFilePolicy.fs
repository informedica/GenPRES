namespace Informedica.GenPRES.Client.Core.Policies

/// Finds the resource file that a file picked by the user is meant for, reads the answer to an upload, and decides
/// whether an upload can be removed.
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


    /// Reads the HTTP status and the text of the answer to an upload. Returns the warnings about the stored file, or
    /// the reason why the file is not stored. The status is 0 when there is no answer. A proxy in front of the server
    /// answers with an HTML page, which is not shown.
    let uploadResult status (text: string) =
        let isHtml = text.TrimStart().StartsWith "<"

        match status with
        | 0 ->
            Error
                [|
                    "The connection failed. The server cannot be reached, or the upload was broken off."
                |]
        | 413 when isHtml ->
            Error
                [|
                    "The file is too large for a proxy in front of the server (HTTP status 413)."
                |]
        | _ when isHtml -> Error [| $"The answer does not come from the server (HTTP status %i{status})." |]
        // The answer has one warning per line, and no text without warnings.
        | 200
        | 204 -> text.Split '\n' |> Array.filter ((<>) "") |> Ok
        | _ when text = "" -> Error [| $"HTTP status %i{status}" |]
        | _ -> Error [| text |]


    /// Whether an upload can be removed. False when there is no upload, and when the upload in use is already
    /// removed at the next restart.
    let canRestore file =
        match file.Uploaded, file.Pending with
        | _, Some(PendingFile.Replace _)
        | Some _, None -> true
        | None, None
        | _, Some PendingFile.Restore -> false
