/// Uploads a file from the disk of the user as the body of an HTTP request. The browser streams the file, so a large
/// file is never read into memory.
module FileUpload

open Browser.Types
open Fable.SimpleHttp


/// Posts the file to the url with the token as bearer token. Returns the warnings of the server about the stored file,
/// or the reason of the server when it refuses the file. An answer without a reason gives the HTTP status, which is 0
/// when the server cannot be reached.
let post url token (file: Blob) =
    async {
        let! response =
            Http.request url
            |> Http.method POST
            |> Http.header (Headers.authorization $"Bearer %s{token}")
            |> Http.content (BodyContent.Binary file)
            |> Http.send

        return
            match response.statusCode, response.responseText with
            // The answer has one warning per line, and no text without warnings.
            | (200 | 204), text -> text.Split '\n' |> Array.filter ((<>) "") |> Ok
            | status, "" -> Error [| $"HTTP status %i{status}" |]
            | _, reason -> Error [| reason |]
    }
