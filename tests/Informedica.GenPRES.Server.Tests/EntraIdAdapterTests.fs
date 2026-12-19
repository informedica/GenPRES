module Informedica.GenPRES.Server.Tests.EntraIdAdapterTests

open System
open System.Collections.Generic
open System.Net
open System.Net.Http
open System.Security.Cryptography
open System.Threading.Tasks
open Expecto
open Expecto.Flip
open Microsoft.IdentityModel.Tokens
open Microsoft.IdentityModel.JsonWebTokens
open Microsoft.IdentityModel.Protocols
open Microsoft.IdentityModel.Protocols.OpenIdConnect
open ServerApi


let settings =
    {
        TenantId = "11111111-2222-3333-4444-555555555555"
        ClientId = "client-id"
        ClientSecret = "the-client-secret"
        RedirectUri = "https://genpres.example/callback"
        LoginClaim = "samaccountname"
    }


let issuer = $"https://login.microsoftonline.com/%s{settings.TenantId}/v2.0"


/// Returns a new signing key with the key id tenant. The key holds its parameters and no RSA object, because tests
/// that run at the same time cannot share one RSA object.
let signingKey () =
    use rsa = RSA.Create 2048
    RsaSecurityKey(rsa.ExportParameters true, KeyId = "tenant")


/// The signing key of the tenant, made once for all tests.
let tenantKey = lazy (signingKey ())


/// The key of someone else with the key id of the tenant key, made once for all tests.
let otherKey = lazy (signingKey ())


/// Returns the public part of the tenant key.
let tenantPublicKey () =
    let key = tenantKey.Value.Parameters
    RSAParameters(Modulus = key.Modulus, Exponent = key.Exponent)


/// Returns the configuration of the tenant as the configuration manager reads it, with the public tenant key.
let configuration () =
    let config = OpenIdConnectConfiguration(Issuer = issuer)
    config.SigningKeys.Add(RsaSecurityKey(tenantPublicKey (), KeyId = tenantKey.Value.KeyId))
    StaticConfigurationManager<OpenIdConnectConfiguration> config


/// Returns an ID token with the claims, signed with the key for the issuer and the audience, issued 61 minutes ago
/// and valid until expires.
let idToken (key: SecurityKey) iss aud (expires: DateTime) (claims: (string * obj) list) =
    let now = DateTime.UtcNow

    SecurityTokenDescriptor(
        Issuer = iss,
        Audience = aud,
        IssuedAt = now.AddMinutes -61.,
        NotBefore = now.AddMinutes -61.,
        Expires = expires,
        SigningCredentials = SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        Claims = (claims |> dict |> Dictionary)
    )
    |> JsonWebTokenHandler().CreateToken


/// Returns an ID token with the claims of the tenant for the client, valid for an hour.
let validToken claims =
    idToken tenantKey.Value issuer settings.ClientId (DateTime.UtcNow.AddHours 1.) claims


/// Validates the token against the configuration of the tenant.
let validate token =
    token
    |> EntraIdAdapter.validate (JsonWebTokenHandler()) (EntraIdAdapter.validationParameters settings (configuration ()))
    |> Async.RunSynchronously


let urlTests =
    testList
        "urls"
        [
            test "the OpenID configuration and the token endpoint are those of the tenant" {
                settings
                |> EntraIdAdapter.metadataAddress
                |> Expect.equal
                    "the configuration"
                    "https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/v2.0/.well-known/openid-configuration"

                settings
                |> EntraIdAdapter.tokenEndpoint
                |> Expect.equal
                    "the token endpoint"
                    "https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/oauth2/v2.0/token"
            }

            test "authorizeUrl goes to the authorize endpoint of the tenant" {
                "a state"
                |> EntraIdAdapter.authorizeUrl settings
                |> Expect.stringStarts
                    "the endpoint"
                    "https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/oauth2/v2.0/authorize?"
            }

            test "authorizeUrl asks for a code for the client, the redirect url, the scopes and the escaped state" {
                let query =
                    [
                        "client_id=client-id"
                        "response_type=code"
                        "redirect_uri=https%3A%2F%2Fgenpres.example%2Fcallback"
                        "response_mode=query"
                        "scope=openid%20profile"
                        "state=a%20state%2F%2B%3D"
                    ]
                    |> String.concat "&"

                "a state/+="
                |> EntraIdAdapter.authorizeUrl settings
                |> Expect.equal
                    "the url"
                    $"https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/oauth2/v2.0/authorize?%s{query}"
            }

            test "authorizeUrl never holds the client secret" {
                "state"
                |> EntraIdAdapter.authorizeUrl settings
                |> _.Contains(settings.ClientSecret)
                |> Expect.isFalse "no secret"
            }
        ]


let tokenFormTests =
    testList
        "tokenForm"
        [
            test "exchanges the code with the secret for the same redirect url" {
                "the-code"
                |> EntraIdAdapter.tokenForm settings
                |> Map.ofList
                |> Expect.equal
                    "the form"
                    (Map
                        [
                            "client_id", "client-id"
                            "client_secret", "the-client-secret"
                            "grant_type", "authorization_code"
                            "code", "the-code"
                            "redirect_uri", "https://genpres.example/callback"
                            "scope", "openid profile"
                        ])
            }
        ]


let parseTests =
    testList
        "parseTokenResponse"
        [
            test "reads the ID token of a success" {
                """{"token_type":"Bearer","id_token":"a.b.c","access_token":"x"}"""
                |> EntraIdAdapter.parseTokenResponse 200
                |> Expect.equal "the token" (Ok "a.b.c")
            }

            test "a success without an ID token, or that is not a JSON object, gives no ID token" {
                for body in
                    [
                        """{"access_token":"x"}"""
                        """{"id_token":""}"""
                        """{"id_token":" "}"""
                        """{"id_token":1}"""
                        "not json"
                        "[]"
                    ] do
                    body
                    |> EntraIdAdapter.parseTokenResponse 200
                    |> Expect.equal body (Error EntraIdError.NoIdToken)
            }

            test "a refusal gives the status and the OAuth error code" {
                """{"error":"invalid_grant","error_description":"AADSTS70008: expired"}"""
                |> EntraIdAdapter.parseTokenResponse 400
                |> Expect.equal "refused" (Error(EntraIdError.TokenRefused(400, "invalid_grant")))
            }

            test "a refusal without a JSON body gives an empty error code" {
                "<html>Bad gateway</html>"
                |> EntraIdAdapter.parseTokenResponse 502
                |> Expect.equal "refused" (Error(EntraIdError.TokenRefused(502, "")))
            }

            test "a status of 300 is a refusal, also with an ID token" {
                """{"id_token":"a.b.c"}"""
                |> EntraIdAdapter.parseTokenResponse 300
                |> Expect.equal "refused" (Error(EntraIdError.TokenRefused(300, "")))
            }
        ]


let identityTests =
    let claims (pairs: (string * obj) list) = pairs |> dict |> Dictionary :> IDictionary<string, obj>

    testList
        "identityOf"
        [
            test "reads the login from the login claim and the display name from the name claim" {
                claims [ "samaccountname", box "jjansen"; "name", box "Jan Jansen" ]
                |> EntraIdAdapter.identityOf "samaccountname"
                |> Expect.equal
                    "the identity"
                    (Ok
                        {
                            Login = "jjansen"
                            DisplayName = "Jan Jansen"
                        })
            }

            test "a user principal name in the login claim gives the part before the @" {
                claims [ ("preferred_username", box "jjansen@umcutrecht.nl") ]
                |> EntraIdAdapter.identityOf "preferred_username"
                |> Result.map _.Login
                |> Expect.equal "the login" (Ok "jjansen")
            }

            test "without a name claim the display name is the login" {
                claims [ ("samaccountname", box "jjansen") ]
                |> EntraIdAdapter.identityOf "samaccountname"
                |> Result.map _.DisplayName
                |> Expect.equal "the login" (Ok "jjansen")
            }

            test "a display name with spaces around it is trimmed" {
                claims [ "samaccountname", box "jjansen"; "name", box " Jan Jansen " ]
                |> EntraIdAdapter.identityOf "samaccountname"
                |> Result.map _.DisplayName
                |> Expect.equal "the name" (Ok "Jan Jansen")
            }

            test "the name of the login claim is matched in its exact case" {
                claims [ ("samAccountName", box "jjansen") ]
                |> EntraIdAdapter.identityOf "samaccountname"
                |> Expect.equal "no login" (Error(EntraIdError.NoLoginClaim "samaccountname"))
            }

            test "a missing, blank or non-text login claim gives no identity" {
                for pairs in
                    [
                        [ ("name", box "Jan Jansen") ]
                        [ ("samaccountname", box "  ") ]
                        [ ("samaccountname", box 42) ]
                    ] do
                    claims pairs
                    |> EntraIdAdapter.identityOf "samaccountname"
                    |> Expect.equal $"%A{pairs}" (Error(EntraIdError.NoLoginClaim "samaccountname"))
            }
        ]


let describeTests =
    testList
        "describe"
        [
            for error, text in
                [
                    (EntraIdError.TokenEndpointUnreachable "no answer in time",
                     "the token endpoint cannot be reached: no answer in time")
                    (EntraIdError.TokenRefused(400, "invalid_grant"),
                     "the token endpoint refused the code with status 400: invalid_grant")
                    (EntraIdError.TokenRefused(502, ""), "the token endpoint refused the code with status 502")
                    (EntraIdError.NoIdToken, "the token endpoint answered without an ID token")
                    (EntraIdError.InvalidIdToken "expired", "the ID token is not valid: expired")
                    (EntraIdError.NoLoginClaim "samaccountname",
                     "the ID token has no value for the login claim samaccountname")
                ] do
                test $"the warning for %A{error} names the cause" {
                    error |> EntraIdAdapter.describe |> Expect.equal "the text" text
                }
        ]


let validateTests =
    let refusedWith name result =
        match result with
        | Error(EntraIdError.InvalidIdToken reason) -> reason |> Expect.stringStarts "the exception" name
        | other -> failtest $"expected an invalid ID token, got %A{other}"

    testList
        "validate"
        [
            test "a token of the tenant for the client gives its claims" {
                validToken [ ("samaccountname", box "jjansen") ]
                |> validate
                |> Result.map (fun claims -> claims["samaccountname"])
                |> Expect.equal "the claim" (Ok(box "jjansen"))
            }

            test "a token for another client is refused" {
                idToken tenantKey.Value issuer "other-client" (DateTime.UtcNow.AddHours 1.) []
                |> validate
                |> refusedWith "SecurityTokenInvalidAudienceException"
            }

            test "a token of another tenant is refused" {
                idToken
                    tenantKey.Value
                    "https://login.microsoftonline.com/other/v2.0"
                    settings.ClientId
                    (DateTime.UtcNow.AddHours 1.)
                    []
                |> validate
                |> refusedWith "SecurityTokenInvalidIssuerException"
            }

            test "an expired token is refused" {
                idToken tenantKey.Value issuer settings.ClientId (DateTime.UtcNow.AddMinutes -10.) []
                |> validate
                |> refusedWith "SecurityTokenExpiredException"
            }

            test "a token signed with another key is refused" {
                idToken otherKey.Value issuer settings.ClientId (DateTime.UtcNow.AddHours 1.) []
                |> validate
                |> refusedWith "SecurityTokenInvalidSignatureException"
            }

            test "a text that is not a token is refused" {
                "not a token" |> validate |> refusedWith "SecurityTokenMalformedException"
            }
        ]


let redeemTests =
    let postAnswer result _ = async.Return result

    let tokenAnswer token = Ok(200, $"""{{"id_token":"%s{token}"}}""")

    let redeem post =
        "the-code"
        |> EntraIdAdapter.redeemWith post (validate >> async.Return) settings
        |> Async.RunSynchronously

    testList
        "redeemWith"
        [
            test "posts the code and returns the identity from a valid ID token" {
                let mutable sent = []

                let post form =
                    sent <- form
                    validToken [ "samaccountname", box "jjansen"; "name", box "Jan Jansen" ]
                    |> tokenAnswer
                    |> async.Return

                redeem post
                |> Expect.equal
                    "the identity"
                    (Ok
                        {
                            Login = "jjansen"
                            DisplayName = "Jan Jansen"
                        })

                sent |> Expect.equal "the form" (EntraIdAdapter.tokenForm settings "the-code")
            }

            test "an unreachable token endpoint gives no identity" {
                let unreachable = EntraIdError.TokenEndpointUnreachable "no answer in time"
                redeem (postAnswer (Error unreachable))
                |> Expect.equal "unreachable" (Error unreachable)
            }

            test "a refused code gives no identity" {
                redeem (postAnswer (Ok(400, """{"error":"invalid_grant"}""")))
                |> Expect.equal "refused" (Error(EntraIdError.TokenRefused(400, "invalid_grant")))
            }

            test "an ID token of another client gives no identity" {
                let token =
                    idToken
                        tenantKey.Value
                        issuer
                        "other-client"
                        (DateTime.UtcNow.AddHours 1.)
                        [ ("samaccountname", box "jjansen") ]

                match redeem (postAnswer (tokenAnswer token)) with
                | Error(EntraIdError.InvalidIdToken _) -> ()
                | other -> failtest $"expected an invalid ID token, got %A{other}"
            }

            test "an ID token without the login claim gives no identity" {
                let token = validToken [ ("name", box "Jan Jansen") ]

                redeem (postAnswer (tokenAnswer token))
                |> Expect.equal "no login" (Error(EntraIdError.NoLoginClaim "samaccountname"))
            }
        ]


/// An HTTP handler that answers each request with respond and keeps the method, the url and the body of each
/// request.
type FakeHandler(respond: HttpRequestMessage -> HttpResponseMessage) =
    inherit HttpMessageHandler()

    member val Requests: (string * string * string) list = [] with get, set

    override this.SendAsync(request, _) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync()

            this.Requests <- this.Requests @ [ (request.Method.Method, string request.RequestUri, body) ]
            return respond request
        }


/// Returns an HTTP response with the status and the body.
let answer (status: HttpStatusCode) (body: string) =
    new HttpResponseMessage(status, Content = new StringContent(body))


let tokenUrl =
    "https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/oauth2/v2.0/token"


let postTokenTests =
    let post respond =
        let handler = new FakeHandler(respond)
        use http = new HttpClient(handler)

        let result =
            [ ("code", "the code"); ("scope", "openid") ]
            |> EntraIdAdapter.postToken http settings
            |> Async.RunSynchronously

        result, handler.Requests

    testList
        "postToken"
        [
            test "posts the form to the token endpoint and returns the status and the body" {
                let body = """{"error":"invalid_grant"}"""
                let result, requests = post (fun _ -> answer HttpStatusCode.BadRequest body)

                result |> Expect.equal "the answer" (Ok(400, body))

                requests
                |> Expect.equal "the request" [ ("POST", tokenUrl, "code=the+code&scope=openid") ]
            }

            test "a token endpoint that cannot be reached gives the reason" {
                post (fun _ -> raise (HttpRequestException "connection refused"))
                |> fst
                |> Expect.equal "unreachable" (Error(EntraIdError.TokenEndpointUnreachable "connection refused"))
            }

            test "a token endpoint that does not answer in time is unreachable" {
                post (fun _ -> raise (TaskCanceledException()))
                |> fst
                |> Expect.equal "unreachable" (Error(EntraIdError.TokenEndpointUnreachable "no answer in time"))
            }
        ]


let portTests =
    let urls (handler: FakeHandler) = handler.Requests |> List.map (fun (_, url, _) -> url)

    testList
        "port"
        [
            test "the port gives the authorize url of the settings and sends no request to make it" {
                let handler = new FakeHandler(fun _ -> answer HttpStatusCode.NotFound "")
                use http = new HttpClient(handler)
                let port = EntraIdAdapter.port ignore http settings

                "s"
                |> port.authorizeUrl
                |> Expect.equal "the url" (EntraIdAdapter.authorizeUrl settings "s")

                handler.Requests |> Expect.isEmpty "no requests"
            }

            test "a refused code gives no identity and a warning with the cause" {
                let warnings = ResizeArray()
                let handler = new FakeHandler(fun _ -> answer HttpStatusCode.NotFound "")
                use http = new HttpClient(handler)
                let port = EntraIdAdapter.port warnings.Add http settings

                "the-code"
                |> port.redeem
                |> Async.RunSynchronously
                |> Expect.isNone "no identity"

                warnings
                |> List.ofSeq
                |> Expect.equal "the warning" [ "the token endpoint refused the code with status 404" ]

                handler |> urls |> Expect.equal "the requests" [ tokenUrl ]
            }

            test "a code for a valid ID token gives the identity, with the configuration read at the exchange" {
                let key = tenantPublicKey ()
                let modulus = Base64UrlEncoder.Encode key.Modulus
                let exponent = Base64UrlEncoder.Encode key.Exponent
                let metadataUrl = EntraIdAdapter.metadataAddress settings
                let keysUrl = $"https://login.microsoftonline.com/%s{settings.TenantId}/discovery/v2.0/keys"
                let token = validToken [ "samaccountname", box "jjansen"; "name", box "Jan Jansen" ]

                let respond (request: HttpRequestMessage) =
                    match string request.RequestUri with
                    | url when url = tokenUrl -> answer HttpStatusCode.OK $"""{{"id_token":"%s{token}"}}"""
                    | url when url = metadataUrl ->
                        answer HttpStatusCode.OK $"""{{"issuer":"%s{issuer}","jwks_uri":"%s{keysUrl}"}}"""
                    | url when url = keysUrl ->
                        answer
                            HttpStatusCode.OK
                            $"""{{"keys":[{{"kty":"RSA","use":"sig","kid":"tenant","n":"%s{modulus}","e":"%s{exponent}"}}]}}"""
                    | _ -> answer HttpStatusCode.NotFound ""

                let warnings = ResizeArray()
                let handler = new FakeHandler(respond)
                use http = new HttpClient(handler)
                let port = EntraIdAdapter.port warnings.Add http settings

                let identity = "the-code" |> port.redeem |> Async.RunSynchronously

                warnings |> List.ofSeq |> Expect.equal "no warnings" []

                identity
                |> Expect.equal
                    "the identity"
                    (Some
                        {
                            Login = "jjansen"
                            DisplayName = "Jan Jansen"
                        })

                handler
                |> urls
                |> Expect.equal "the requests" [ tokenUrl; metadataUrl; keysUrl ]
            }
        ]


[<Tests>]
let tests =
    testList
        "EntraIdAdapter"
        [
            urlTests
            tokenFormTests
            parseTests
            identityTests
            validateTests
            redeemTests
            describeTests
            postTokenTests
            portTests
        ]
