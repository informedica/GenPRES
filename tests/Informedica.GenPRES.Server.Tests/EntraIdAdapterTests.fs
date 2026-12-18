module Informedica.GenPRES.Server.Tests.EntraIdAdapterTests

open System.Collections.Generic
open Expecto
open Expecto.Flip
open ServerApi


let settings =
    {
        TenantId = "11111111-2222-3333-4444-555555555555"
        ClientId = "client-id"
        ClientSecret = "the-client-secret"
        RedirectUri = "https://genpres.example/callback"
        LoginClaim = "samaccountname"
    }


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
                claims [ "preferred_username", box "jjansen@umcutrecht.nl" ]
                |> EntraIdAdapter.identityOf "preferred_username"
                |> Result.map _.Login
                |> Expect.equal "the login" (Ok "jjansen")
            }

            test "without a name claim the display name is the login" {
                claims [ "samaccountname", box "jjansen" ]
                |> EntraIdAdapter.identityOf "samaccountname"
                |> Result.map _.DisplayName
                |> Expect.equal "the login" (Ok "jjansen")
            }

            test "the name of the login claim is matched in its exact case" {
                claims [ "samAccountName", box "jjansen" ]
                |> EntraIdAdapter.identityOf "samaccountname"
                |> Expect.equal "no login" (Error(EntraIdError.NoLoginClaim "samaccountname"))
            }

            test "a missing, blank or non-text login claim gives no identity" {
                for pairs in
                    [
                        [ "name", box "Jan Jansen" ]
                        [ "samaccountname", box "  " ]
                        [ "samaccountname", box 42 ]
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


[<Tests>]
let tests =
    testList "EntraIdAdapter" [ urlTests; tokenFormTests; parseTests; identityTests; describeTests ]
