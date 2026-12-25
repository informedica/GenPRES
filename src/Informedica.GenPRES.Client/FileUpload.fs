/// Uploads a file from the disk of the user as the body of an HTTP request. The browser streams the file, so a large
/// file is never read into memory.
module FileUpload

open Browser.Types
open Fable.SimpleHttp
open Informedica.GenPRES.Client.Core.Policies


/// Posts the file to the url with the token as bearer token. Returns the warnings of the server about the stored file,
/// or the reason why the file is not stored.
let post url token (file: Blob) =
    async {
        let! response =
            Http.request url
            |> Http.method POST
            |> Http.header (Headers.authorization $"Bearer %s{token}")
            |> Http.content (BodyContent.Binary file)
            |> Http.send

        return response.responseText |> ResourceFilePolicy.uploadResult response.statusCode
    }
