namespace ServerApi

// The adapter behind IdentityProviderPort for Entra ID: the OpenID Connect authorization code flow of a confidential
// client with a client secret. The stub identity provider of StubDirectory stays the test double.

open System
open System.Collections.Generic
open System.Text.Json
open Informedica.DataServices.Lib


/// The app registration of GenPRES in the Entra ID tenant of the hospital.
type EntraIdSettings =
    {
        /// The directory (tenant) id of the hospital.
        TenantId: string
        /// The application (client) id of the app registration.
        ClientId: string
        /// The client secret of the app registration. A secret, never shown or logged.
        ClientSecret: string
        /// The absolute url of the callback of this server, as registered in the app registration.
        RedirectUri: string
        /// The name of the ID token claim that holds the login the user registry knows.
        LoginClaim: string
    }


/// Why the exchange of a callback code gave no identity. No case carries the code, a token or the secret.
[<RequireQualifiedAccess>]
type EntraIdError =
    /// The token endpoint could not be reached or did not answer in time.
    | TokenEndpointUnreachable of reason: string
    /// The token endpoint refused the code, with the HTTP status and the OAuth error code.
    | TokenRefused of status: int * error: string
    /// The token endpoint answered without an ID token.
    | NoIdToken
    /// The ID token did not pass validation of the signature, the issuer, the audience or the lifetime.
    | InvalidIdToken of reason: string
    /// The ID token has no value for the login claim.
    | NoLoginClaim of claim: string


/// The urls, the token request and the identity of a login through Entra ID.
module EntraIdAdapter =

    /// The Entra ID host of the public cloud.
    let instance = "https://login.microsoftonline.com"


    /// The scopes asked for: an ID token with the profile claims.
    let scope = "openid profile"


    /// Returns the authority of the tenant.
    let authority settings = $"%s{instance}/%s{settings.TenantId}"


    /// Returns the address of the OpenID configuration of the tenant, which names the issuer and the signing keys.
    let metadataAddress settings = $"%s{authority settings}/v2.0/.well-known/openid-configuration"


    /// Returns the token endpoint of the tenant.
    let tokenEndpoint settings = $"%s{authority settings}/oauth2/v2.0/token"


    /// Returns the url the browser is sent to for the launch with the state. The url holds no secret.
    let authorizeUrl settings state =
        let query =
            [
                "client_id", settings.ClientId
                "response_type", "code"
                "redirect_uri", settings.RedirectUri
                "response_mode", "query"
                "scope", scope
                "state", state
            ]
            |> List.map (fun (name, value) -> $"%s{name}=%s{Uri.EscapeDataString value}")
            |> String.concat "&"

        $"%s{authority settings}/oauth2/v2.0/authorize?%s{query}"


    /// Returns the form fields of the request that exchanges the code for the tokens.
    let tokenForm settings code =
        [
            "client_id", settings.ClientId
            "client_secret", settings.ClientSecret
            "grant_type", "authorization_code"
            "code", code
            "redirect_uri", settings.RedirectUri
            "scope", scope
        ]


    /// Reads the ID token from the answer of the token endpoint with its HTTP status. A status other than 2xx is a
    /// refusal with the OAuth error code from the body, or an empty code when the body has none.
    let parseTokenResponse status (body: string) =
        let stringField (name: string) =
            try
                use doc = JsonDocument.Parse body

                match doc.RootElement.ValueKind with
                | JsonValueKind.Object ->
                    match doc.RootElement.TryGetProperty name with
                    | true, value when value.ValueKind = JsonValueKind.String -> Some(value.GetString())
                    | _ -> None
                | _ -> None
            with :? JsonException ->
                None

        if status >= 200 && status < 300 then
            match stringField "id_token" with
            | Some token when not (String.IsNullOrWhiteSpace token) -> Ok token
            | _ -> Error EntraIdError.NoIdToken
        else
            Error(EntraIdError.TokenRefused(status, stringField "error" |> Option.defaultValue ""))


    /// Returns the identity from the claims of a valid ID token: the login from the login claim, as the user registry
    /// looks it up, and the display name from the name claim, or the login when the token has no name. An error when
    /// the login claim has no value.
    let identityOf loginClaim (claims: IDictionary<string, obj>) =
        let text name =
            match claims.TryGetValue name with
            | true, (:? string as s) when not (String.IsNullOrWhiteSpace s) -> Some(s.Trim())
            | _ -> None

        match text loginClaim with
        | Some value ->
            let login = Users.normalizeLogin value

            Ok
                {
                    Login = login
                    DisplayName = text "name" |> Option.defaultValue login
                }
        | None -> Error(EntraIdError.NoLoginClaim loginClaim)


    /// Returns the text of a warning for an exchange that gave no identity. The text holds no code, token or secret.
    let describe error =
        match error with
        | EntraIdError.TokenEndpointUnreachable reason -> $"the token endpoint cannot be reached: %s{reason}"
        | EntraIdError.TokenRefused(status, "") -> $"the token endpoint refused the code with status %i{status}"
        | EntraIdError.TokenRefused(status, code) ->
            $"the token endpoint refused the code with status %i{status}: %s{code}"
        | EntraIdError.NoIdToken -> "the token endpoint answered without an ID token"
        | EntraIdError.InvalidIdToken reason -> $"the ID token is not valid: %s{reason}"
        | EntraIdError.NoLoginClaim claim -> $"the ID token has no value for the login claim %s{claim}"
