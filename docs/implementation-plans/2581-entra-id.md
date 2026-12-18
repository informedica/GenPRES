# Implementation plan for issue #2581: the Entra ID adapter

2026-12-18. Drafted for review. Function names are from `master` at `d144368d`. The code was prototyped first in the
worktree `GenPRES-2581-entra-id`, which is based on the same commit, and a login through Entra ID was checked end to end
against a test tenant. This implementation plan migrates that prototype.

## Problem description

The identity provider has only a stub adapter: `IdentityProviderPort` in `ServerApi.Ports.fs` is filled by
`StubDirectory.make` in `ServerApi.StubAdapters.fs`. A user cannot log in through Entra ID at a launch. The issue also
asks for a mail adapter; that part is not in this implementation plan.

## Requirements

The issue lists SSRS_GUI_SECURITY_002, SSRS_GUI_PATIENT_002, SSRS_GUI_SIGN_006, SSRS_TI_INTERFACE001_002,
SSRS_TI_INTERFACE002_001, SSRS_TI_INTERFACE003_001 and SSRS_TI_OTHER_003 for the identity provider and the mail service
together. Which of them concern the identity provider alone is unknown.

## Approaches considered

For the claim of the ID token that gives `BrowserIdentity.Login`:

1. A fixed claim: the user principal name, `preferred_username`.
2. A fixed claim: the on-premises account name, which the app registration must send.
3. A setting that names the claim.

For the authentication of GenPRES at the token endpoint:

1. A client secret.
2. A certificate.
3. Either, by a setting.

For the exchange of the code and the check of the ID token:

1. `HttpClient` posts the code to the token endpoint, and Microsoft.IdentityModel validates the ID token with the
   signing keys of the OpenID configuration of the tenant.
2. MSAL, Microsoft.Identity.Client, does the exchange.
3. `HttpClient` only, without a check of the signature, which OpenID Connect allows for a token read from the token
   endpoint over TLS.

## Chosen approach

The decisions are the user's, from the prototype, all on 2026-12-18:

- **A setting names the login claim**, `GENPRES_LOGIN_CLAIM`, with `preferred_username` when it is not set. Of a value
  with an @ or a \, `Users.normalizeLogin` of DataServices.Lib gives the login, the part before the @ and after the \,
  which is the form the user registry looks up. The name of the claim is matched in its exact case.
- **The hospital sets `GENPRES_LOGIN_CLAIM=samaccountname`.** The hospital IT department set the app registration of
  GenPRES to send the claims `samaccountname`, the Windows account name the hospital user registry holds, and `name`,
  the display name.
- **A client secret.**
- **`HttpClient` and Microsoft.IdentityModel.** The package `Microsoft.IdentityModel.Protocols.OpenIdConnect` is in the
  Main group of `paket.lock` already, version 8.17, through Microsoft.Data.SqlClient and, through
  Microsoft.AspNetCore.Authentication.JwtBearer, Saturn; it becomes a direct reference of the server.
- **The settings** are `GENPRES_IDENTITY_PROVIDER` (`entra`, or unset for the stub), `GENPRES_TENANT_ID`,
  `GENPRES_CLIENT_ID`, `GENPRES_CLIENT_SECRET`, `GENPRES_REDIRECT_URI` and `GENPRES_LOGIN_CLAIM`. With `entra` every
  setting but the login claim is required, and the server refuses to start when one is missing.
- **A development registry that knows every login ships**, so that a developer can log in through Entra ID without a
  hospital user registry. Every login is a prescriber whose active patient is the patient of the latest stub launch.
- **The request log of ASP.NET no longer writes the url of a request.** It wrote the callback url with the one-time code
  to the console.
- The production server keeps `Adapters.sessionDisabled`; the decision on what production exposes is #580.

Findings from the prototype, which need no decision but shape the steps:

- **The issuer comes from the OpenID configuration.** With the configuration manager in the validation parameters and no
  `ValidIssuer`, the handler accepts the issuer of the tenant's configuration only. A token of another tenant, for
  another client, expired, or signed with another key, is refused.
- **An error in the callback was not logged.** When Entra ID returns `error` and `error_description` instead of a code,
  the launch was refused as `no-identity` without a reason in the console.
- **Entra ID sends no on-premises account name** unless the app registration is set up for it. The hospital IT
  department added it as `samaccountname`; the first login of the prototype used `preferred_username`.

## Confidence

High: every function of the adapter has unit tests with ID tokens signed by a local key, the login ran end to end
against the tenant of the hospital, and the hospital IT department set the claim that gives the login the hospital user
registry holds.

## Open points for the user

1. **PKCE and a nonce.** The port passes only the state to `authorizeUrl` and only the code to `redeem`, so neither is
   sent. The code is exchanged by the server with the client secret, over TLS, which OpenID Connect allows without them.
   Options: leave them out, or an issue of its own that changes `IdentityProviderPort`.
2. **The Docker Compose file.** `compose.yaml` forwards each `GENPRES_*` key by name and has none of the patient data,
   user registry or identity provider keys. Options: add them in step 3, or an issue of its own for all of them.

## Steps

Each step is one pull request, and a step starts after the pull request of the step before it is merged. The line counts
are the added and changed lines of shipped code under `src/`, measured on the prototype. The code is ported by hand,
edit by edit. Every step runs `dotnet run servertests` in full. The tests move from the prototype with the code they
cover.

| Step | Content | Lines |
| --- | --- | --- |
| 1 | The pure part of the adapter: settings, errors, urls, the token answer, the identity | 150 |
| 2 | The code exchange, the ID token check and the port, with the package | 100 |
| 3 | The settings, the wiring, the development registry, the logs and the docs | 170 |

### Step 1: the pure part of the adapter

About 150 lines.

- `ServerApi.EntraIdAdapter.fs`, new, after `ServerApi.SourceAdapters.fs` in the project file:
  - `EntraIdSettings`: `TenantId`, `ClientId`, `ClientSecret`, `RedirectUri`, `LoginClaim`.
  - `EntraIdError`: `TokenEndpointUnreachable`, `TokenRefused` (HTTP status and OAuth error code), `NoIdToken`,
    `InvalidIdToken`, `NoLoginClaim`. No case carries the code, a token or the secret.
  - `EntraIdAdapter`: `instance`, `scope`, `authority`, `metadataAddress`, `tokenEndpoint`, `authorizeUrl`,
    `tokenForm`, `parseTokenResponse`, `identityOf` and `describe`. `identityOf` takes the login from the claim with
    `Users.normalizeLogin`, the function the user registry uses.
- `tests/Informedica.GenPRES.Server.Tests/EntraIdAdapterTests.fs`, new: the configuration and token addresses of the
  tenant; the authorize url holds the client, the redirect url, the scopes and the escaped state, and never the secret;
  the token form; a token answer with and without an ID token, a refusal with and without a JSON body, a status of 300;
  the login and the display name from the claims, the part before the @, the claim name in its exact case, a missing,
  blank or non-text claim; the text of the warning for each error.

### Step 2: the code exchange, the ID token check and the port

About 100 lines.

- `paket.dependencies` and the `paket.references` of the server: `Microsoft.IdentityModel.Protocols.OpenIdConnect ~> 8`.
  `paket.lock` does not change.
- `ServerApi.EntraIdAdapter.fs`: `validationParameters`, `validate`, `postToken`, `redeemWith` and `port`. `redeemWith`
  takes the post and the validation as functions, so the tests run without Entra ID. `port` makes a configuration
  manager over the metadata address, which reads the configuration of the tenant at the first exchange, not when the
  port is made.
- Tests, added to `EntraIdAdapterTests.fs`, with a signing key made in the test and a static configuration manager: a
  valid token gives its claims; a token for another client, of another tenant, expired, signed with another key, or not
  a token is refused; `redeemWith` returns the identity, or the error of the post, the token answer, the check or the
  claim; the port gives the authorize url, and making the port and the url sends no request through an `HttpClient`
  whose handler counts the requests.

### Step 3: the settings, the wiring, the development registry, the logs and the docs

About 170 lines.

- `ServerApi.EntraIdAdapter.fs`: `defaultLoginClaim`, `preferred_username`, the user principal name, which an ID token
  carries when the profile scope is asked for.
- `Server.fs`, module `Config`:
  - `Settings` gets `IdentityProvider`, `EntraTenantId`, `EntraClientId`, `EntraClientSecret`, `EntraRedirectUri` and
    `EntraLoginClaim`; `fromEnv` reads them, blank as unset.
  - `checkRedirectUri`: an absolute url with the path `/callback`, over https, or over http on the loopback address.
  - `identityProvider`: `None` when `GENPRES_IDENTITY_PROVIDER` is unset; the `EntraIdSettings` for `entra`, with
    `defaultLoginClaim` when `GENPRES_LOGIN_CLAIM` is unset; an error for another value or a missing setting, which
    names the setting and never holds the secret.
  - `validateStartup` checks `identityProvider` after the user registry; `banner` shows `GENPRES_IDENTITY_PROVIDER`,
    never the secret.
- `ServerApi.StubAdapters.fs`: module `StubAnyUserRegistry`, after `StubDirectory`, with `standingOf` and `make`, which
  returns the registry and `launched`. Before the first launch no login has an active patient.
- `Server.fs`, module `Host`:
  - `build` makes the registry, and with `entra` replaces the identity provider of the stub directory with
    `EntraIdAdapter.port` and its registry with the development registry. A configured `GENPRES_USER_REGISTRY` still
    replaces the registry, as today. The `HttpClient` of the port has a timeout of 10 seconds.
  - The stub launch page calls `launched` with the patient id of each launch.
  - The callback writes a warning when the identity provider returns an error, with the text of
    `Http.identityProviderErrorText`, which holds `error` and `error_description`.
  - `Http.hideRequestUrls` raises the log category `Microsoft.AspNetCore.Hosting.Diagnostics` to Warning, and the
    application adds it to its logging. With `GENPRES_LOG` set, the request logger of the server still writes the
    method and the path of every request; with `GENPRES_LOG` unset the console no longer shows a line per request.
- Tests: `ConfigTests.fs` for `GENPRES_IDENTITY_PROVIDER` (unset, every setting, any case, each missing or blank
  setting, an unknown value, the redirect urls refused and accepted, the default login claim, the banner without the
  secret); `StubAdapterTests.fs` for `StubAnyUserRegistry` (a prescriber with the stub mail address, the patient of the
  latest launch, no patient before a launch); `HttpTests.fs` for `Http.identityProviderErrorText` (the error and the
  description in the text) and `Http.hideRequestUrls` (a logger factory with it does not enable Information and
  enables Warning for the category, and enables Information for another category).
- Docs: the six keys in the list of environment keys of `DEVELOPMENT.md`, with a section on logging in through Entra
  ID: the app registration with a Web redirect url, the client secret, the claim, and the development registry; and the
  keys, commented out, in `.env.example`.
- Check in the app: a launch from the stub launch page logs in through Entra ID, asks for a PIN the first time, with the
  confirmation code in the stub mail outbox, and opens the session; a wrong client secret or a missing claim refuses
  the launch with a warning that names the cause; the console does not show the code of the callback.
