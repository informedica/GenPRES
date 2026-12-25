/// Holds the entry point of the server, which reads the settings, runs the start-up checks, prepares the session store
/// and starts the web host.
module Server

open Giraffe
open Saturn
open Fable.Remoting.Server
open Fable.Remoting.Giraffe
open Informedica.GenPRES.Shared.Api
open ServerApi
open Informedica.Utils.Lib.ConsoleWriter.NewLineTime
open Microsoft.Extensions.Hosting
open Microsoft.Extensions.DependencyInjection
open System.Threading.Tasks

open Informedica.Utils.Lib
open Informedica.Utils.Lib.BCL

open Microsoft.AspNetCore.Http
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.HttpOverrides
open Microsoft.AspNetCore.RateLimiting
open System.Threading.RateLimiting

module FilePath = Informedica.ZIndex.Lib.FilePath


/// Reads the server settings from an environment getter and checks them at start-up. The check returns a Result, so
/// the entry point decides whether to stop. The module also builds the text of the start-up banner with the secrets
/// hidden, gives the default location of a patient, reads the help settings file and the patient data mapping file,
/// and maps the settings to the settings sent to the client.
module Config =

    open System
    open System.IO
    open System.Text.Json

    open Informedica.DataServices.Lib
    open FsToolkit.ErrorHandling

    /// The GENPRES_* settings (and SERVER_PORT) as the server uses them, the help settings from the help settings file
    /// and the patient data mapping from its file.
    type Settings =
        {
            /// SERVER_PORT, default 8085
            Port: uint16
            /// GENPRES_ROOT, the directory that holds the data directory; None when unset or blank.
            /// Shown in the banner; AppPath reads the variable itself.
            Root: string option
            /// True when GENPRES_PROD is 1.
            IsProd: bool
            /// GENPRES_URL_ID; None when unset or blank
            UrlId: string option
            /// GENPRES_PASSWORD; None when unset or blank
            Password: string option
            /// GENPRES_TRUSTED_PROXIES; the IPv4 and IPv6 loopback addresses when unset
            TrustedProxies: System.Net.IPAddress[]
            /// GENPRES_LOG as given; checked for production and shown in the banner. Logging reads the
            /// variable itself.
            Log: string
            /// GENPRES_DEBUG as given; checked for production and shown in the banner.
            Debug: string
            /// GENPRES_LANG, raw; None when unset or blank. Parsed by language.
            Lang: string option
            /// GENPRES_DB_CONNECTION, the connection string of the session store; None when unset or blank
            DbConnection: string option
            /// GENPRES_DB_ENGINE, raw; None when unset or blank. Parsed by parseDbEngine.
            DbEngine: string option
            /// GENPRES_SESSION_IDLE_MINUTES, raw; None when unset or blank. Parsed by
            /// parseSessionIdle.
            SessionIdle: string option
            /// GENPRES_TIME_ZONE, raw; None when unset or blank. Parsed by parseTimeZone.
            TimeZone: string option
            /// GENPRES_LOCATION; None when unset or blank. Read by defaultLocation.
            Location: string option
            /// GENPRES_PATIENT_DATA, raw: mv6 or dataplatform, the source of the hospital patient data provider; None
            /// when unset or blank, which reads the stub EHR patients. Parsed by patientDataSource.
            PatientData: string option
            /// GENPRES_USER_REGISTRY, raw: mv6 or dataplatform, the source of the user registry, with the connection
            /// strings of the patient data; None when unset or blank, which uses the stub registry. Parsed by
            /// userRegistry.
            UserRegistry: string option
            /// GENPRES_PATIENT_DATA_CONNECTION, the connection string of the source, for mv6 the production database;
            /// None when unset or blank. A secret, never shown.
            PatientDataConnection: string option
            /// GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION, the connection string of the mv6 archive database; None when
            /// unset or blank. A secret, never shown.
            PatientDataArchiveConnection: string option
            /// GENPRES_IDENTITY_PROVIDER, raw: entra, the identity provider the user logs in with; None when unset or
            /// blank, which uses the stub identity provider. Parsed by identityProvider.
            IdentityProvider: string option
            /// GENPRES_TENANT_ID, the directory (tenant) id of the hospital; None when unset or blank.
            EntraTenantId: string option
            /// GENPRES_CLIENT_ID, the application (client) id of the app registration; None when unset or blank.
            EntraClientId: string option
            /// GENPRES_CLIENT_SECRET, the client secret of the app registration; None when unset or blank. A
            /// secret, never shown.
            EntraClientSecret: string option
            /// GENPRES_REDIRECT_URI, the absolute url of the callback of this server as registered in the app
            /// registration; None when unset or blank.
            EntraRedirectUri: string option
            /// GENPRES_LOGIN_CLAIM, the name of the ID token claim that holds the login the user registry knows; None
            /// when unset or blank, which uses preferred_username.
            EntraLoginClaim: string option
            /// GENPRES_SHARE, the directory of the share; None when unset or blank. When set, the cache files, the
            /// rules workbook, the help settings and the patient data mapping are read from it, and GENPRES_URL_ID is
            /// ignored.
            Share: string option
            /// The help settings per location, read from the help settings file and not from the environment.
            Help: Map<string, HelpSettings>
            /// The mapping of the hospital patient data provider, read from its file when GENPRES_PATIENT_DATA or
            /// GENPRES_USER_REGISTRY is set: the mapping, or the message why the file cannot be read. None when the
            /// file was not read.
            PatientDataMapping: Result<Mapping.Settings, string> option
        }


    /// Treats a blank value as unset, so an empty ENV line in a Dockerfile shows as not set and never
    /// reaches the resource loader, where it would fail later with a confusing "cannot find column" error.
    let nonBlank (raw: string option) = raw |> Option.filter String.notEmpty


    /// Banner display string for the password: never the value itself.
    let displayPassword (raw: string option) =
        raw
        |> nonBlank
        |> Option.map (fun _ -> "***")
        |> Option.defaultValue "NOT SET (admin operations disabled)"


    /// Shows in the banner whether a secret is set, never the value.
    let displaySecret raw =
        match raw with
        | Some _ -> "set"
        | None -> "unset"


    /// Shows only the last 5 characters of the Sheet ID in the banner, so the full ID never appears in
    /// logs or screenshots. Returns "NOT SET" when unset.
    let redactUrlId (raw: string option) =
        raw
        |> nonBlank
        |> Option.map (fun s ->
            if s.Length > 5 then
                $"***%s{s.Substring(s.Length - 5)}"
            else
                "***<redacted>"
        )
        |> Option.defaultValue "NOT SET"


    /// Parses GENPRES_TRUSTED_PROXIES, a comma-separated list of IP addresses, into the proxies whose
    /// X-Forwarded-For header is trusted. Returns the loopback addresses when unset. An invalid entry is
    /// dropped, so a list without a valid entry trusts no proxy.
    let parseTrustedProxies (raw: string option) =
        raw
        |> nonBlank
        |> Option.map (fun s ->
            s.Split(',')
            |> Array.choose (fun part ->
                match System.Net.IPAddress.TryParse(part.Trim()) with
                | true, ip -> Some ip
                | false, _ -> None
            )
        )
        |> Option.defaultValue [| System.Net.IPAddress.Loopback; System.Net.IPAddress.IPv6Loopback |]


    /// Shows the trusted proxies in the banner, or "none" without a valid address.
    let displayTrustedProxies proxies =
        match proxies with
        | [||] -> "none"
        | _ -> proxies |> Array.map string |> String.concat ", "


    /// The shortest admin password allowed in production. A shorter password refuses the start; a missing
    /// password starts the server with admin operations disabled and a warning. Demo and development
    /// accept any password or none.
    let minProductionPasswordLength = 16


    /// Checks the admin password in production. Returns Ok None when all is well, Ok with a warning when
    /// the password is missing, which disables admin operations, and an Error when it is too short.
    let validateProductionPassword (isProd: bool) (password: string option) : Result<string option, string> =
        if not isProd then
            Ok None
        else
            // A blank password counts as unset, so it gets the warning instead of the error.
            match password |> nonBlank with
            | None ->
                Ok(
                    Some
                        "GENPRES_PROD=1 but GENPRES_PASSWORD is not set (or is empty). \
                         Starting with admin operations disabled (settings page, log analysis, resource reload). \
                         Set a password of at least 16 characters to enable them; generate one with `openssl rand -base64 32` \
                         and inject it via a secret store. See DEVELOPMENT.md → Password policy."
                )
            | Some pwd when pwd.Length < minProductionPasswordLength ->
                Error
                    $"GENPRES_PROD=1 but GENPRES_PASSWORD is shorter than %i{minProductionPasswordLength} characters. \
                     Refusing to start in production with a weak admin password. \
                     Generate a stronger one with `openssl rand -base64 32`. \
                     See DEVELOPMENT.md → Password policy."
            | Some _ -> Ok None


    /// The result of the start-up checks: the source of the rules workbook to build the host with and the warnings
    /// to print before hosting.
    type Startup =
        {
            /// The rules workbook: the file on the share, else the spreadsheet of GENPRES_URL_ID.
            Rules: Workbook.Source
            Warnings: string list
        }


    /// The UI language when GENPRES_LANG is unset: Dutch.
    let defaultLanguage = Informedica.GenPRES.Shared.Localization.Dutch


    /// Parses GENPRES_LANG, an ISO 639-1 code in any case, into the UI language. Returns defaultLanguage
    /// when unset and an error naming the value when it is not a known language.
    let language (settings: Settings) : Result<Informedica.GenPRES.Shared.Localization.Locales, string> =
        match settings.Lang with
        | None -> Ok defaultLanguage
        | Some raw ->
            match Informedica.GenPRES.Shared.Localization.tryParse raw with
            | Some l -> Ok l
            | None ->
                let accepted =
                    Informedica.GenPRES.Shared.Localization.languages
                    |> Array.map (Informedica.GenPRES.Shared.Localization.toShortCode >> _.ToLower())
                    |> String.concat ", "

                let fallback =
                    defaultLanguage
                    |> Informedica.GenPRES.Shared.Localization.toShortCode
                    |> _.ToLower()

                Error
                    $"GENPRES_LANG=%s{raw} is not a language. Accepted: %s{accepted}. \
                      Unset it for the default (%s{fallback})."


    /// Shows the language in the banner, or the given value marked NOT A LANGUAGE, which validateStartup
    /// refuses.
    let displayLanguage (settings: Settings) =
        match language settings with
        | Ok l ->
            $"{l |> Informedica.GenPRES.Shared.Localization.toShortCode |> _.ToLower()} ({l |> Informedica.GenPRES.Shared.Localization.toString})"
        | Error _ ->
            let raw = settings.Lang |> Option.defaultValue ""
            $"%s{raw} (NOT A LANGUAGE)"


    /// Parses GENPRES_DB_ENGINE into the engine of the session store. Returns SQLite when the value is unset
    /// or blank, and an error for any value other than sqlite or postgres.
    let parseDbEngine (raw: string option) =
        match raw |> Option.map (fun s -> s.Trim().ToLowerInvariant()) |> nonBlank with
        | None
        | Some "sqlite" -> Ok SqlSchema.Engine.Sqlite
        | Some "postgres" -> Ok SqlSchema.Engine.Postgres
        | Some s -> Error $"GENPRES_DB_ENGINE is '%s{s}'; use sqlite or postgres, or leave it unset for sqlite"


    /// Reads the session store from GENPRES_DB_ENGINE and GENPRES_DB_CONNECTION: None without a connection
    /// string, SQLite when the engine is unset. Returns an error for an engine other than sqlite or postgres,
    /// also without a connection string, so that a wrong engine is found before a connection string is set.
    let store settings =
        settings.DbEngine
        |> parseDbEngine
        |> Result.map (fun engine ->
            settings.DbConnection
            |> Option.map (fun cs ->
                {
                    SqlSchema.Engine = engine
                    SqlSchema.ConnectionString = cs
                }
            )
        )


    /// Refuses a SQLite session store in production, because SQLite is for test and development only;
    /// production runs the session store on PostgreSQL.
    let validateStore isProd (store: SqlSchema.Database option) =
        match isProd, store with
        | true, Some db when db.Engine = SqlSchema.Engine.Sqlite ->
            Error
                "GENPRES_PROD=1 with a SQLite session store. \
                 SQLite is for test and development only; \
                 set GENPRES_DB_ENGINE=postgres or unset GENPRES_DB_CONNECTION."
        | _ -> Ok()


    /// Refuses a production start with GENPRES_LOG=d, whose solver trace holds patient data and slows every
    /// calculation, or with GENPRES_DEBUG=1. The levels i, w and e are allowed, because the log files are the
    /// only record of how a dose was calculated.
    let validateProductionDebug (isProd: bool) (log: string) (debug: string) : Result<unit, string> =
        let debugLevel = log.Trim().ToLowerInvariant() = "d"
        let debugMode = debug.Trim() = "1"

        match isProd, debugLevel, debugMode with
        | true, true, _ ->
            Error
                "GENPRES_PROD=1 but GENPRES_LOG=d. \
                 Debug logging is for development against the demo data only; \
                 use GENPRES_LOG=i, w or e in production."
        | true, _, true ->
            Error
                "GENPRES_PROD=1 but GENPRES_DEBUG=1. \
                 Debug mode is for development against the demo data only; set GENPRES_DEBUG=0 in production."
        | _ -> Ok()


    /// Parses GENPRES_SESSION_IDLE_MINUTES into the idle lifetime of a session. Returns one hour when unset
    /// and an error for anything but a positive whole number, so a typo cannot set a lifetime nobody chose.
    let parseSessionIdle (raw: string option) : Result<System.TimeSpan, string> =
        match raw |> Option.map _.Trim() |> nonBlank with
        | None -> Ok ServerApi.Session.defaultIdleLifetime
        | Some s ->
            match System.Int32.TryParse s with
            | true, minutes when minutes > 0 -> Ok(System.TimeSpan.FromMinutes(float minutes))
            | _ ->
                Error
                    $"GENPRES_SESSION_IDLE_MINUTES is '%s{s}', not a positive whole number of minutes. \
                      Leave it unset for the default of %i{int ServerApi.Session.defaultIdleLifetime.TotalMinutes} minutes."


    /// Parses GENPRES_TIME_ZONE into the time zone ages are calculated in. Returns Europe/Amsterdam when
    /// unset and an error for a zone id the system does not know, so a typo cannot shift every age.
    let parseTimeZone (raw: string option) : Result<System.TimeZoneInfo, string> =
        let id =
            raw
            |> Option.map _.Trim()
            |> nonBlank
            |> Option.defaultValue ServerApi.LocalDate.defaultZoneId

        ServerApi.LocalDate.zoneOf id
        |> Result.mapError (fun _ ->
            $"GENPRES_TIME_ZONE is '%s{id}', not a time zone this system knows. \
              Use an IANA id such as Europe/Amsterdam, or leave it unset for %s{ServerApi.LocalDate.defaultZoneId}."
        )


    /// The names of the directories and files in the data directory or on the share.
    [<RequireQualifiedAccess>]
    module Literals =

        /// The name of the directory of the help settings file under the data directory or the share.
        [<Literal>]
        let ConfigDirName = "config"


        /// The name of the help settings file.
        [<Literal>]
        let HelpFileName = "help.json"


        /// The name of the mapping file of the hospital patient data provider.
        [<Literal>]
        let PatientDataFileName = "patient-data.json"


        /// The name of the directory of the localization file under the data directory or the share.
        [<Literal>]
        let LocalizationDirName = "localization"


        /// The name of the localization file.
        [<Literal>]
        let LocalizationFileName = "localization.tsv"


    /// The help settings file under a directory: dir/config/help.json.
    let helpFileIn dir = Path.Combine(dir, Literals.ConfigDirName, Literals.HelpFileName)


    /// The mapping file of the hospital patient data provider under a directory: dir/config/patient-data.json.
    let patientDataFileIn dir =
        Path.Combine(dir, Literals.ConfigDirName, Literals.PatientDataFileName)


    /// The localization file under a directory: dir/localization/localization.tsv.
    let localizationFileIn dir =
        Path.Combine(dir, Literals.LocalizationDirName, Literals.LocalizationFileName)


    /// Returns the files a share must hold: the rules workbook, the localization and the four cache files of the
    /// mode, the .cache files in production and the .demo files otherwise. The help settings are optional, as they
    /// are in the data directory.
    let requiredShareFiles isProd share =
        let cache = share |> FilePath.cacheDirIn

        [
            share |> FilePath.rulesWorkbookIn
            share |> localizationFileIn
            yield!
                [
                    FilePath.productCache
                    FilePath.substanceCache
                    FilePath.ruleCache
                    FilePath.groupCache
                ]
                |> List.map (fun cacheFile -> Path.Combine(cache, cacheFile (not isProd) |> Path.GetFileName))
        ]


    /// Refuses a share that is set but is not a directory, or misses a required file or cannot read it, so the
    /// server does not start on rules or cache files from somewhere else. Takes the checks of the file system as
    /// functions. Returns Ok when no share is set.
    let validateShare dirExists canRead (settings: Settings) =
        match settings.Share with
        | None -> Ok()
        | Some share when not (dirExists share) ->
            Error $"%s{FilePath.GENPRES_SHARE}=%s{share} is not a directory the server can read. Is the share mounted?"
        | Some share ->
            match requiredShareFiles settings.IsProd share |> List.filter (canRead >> not) with
            | [] -> Ok()
            | unreadable ->
                let files = unreadable |> String.concat ", "
                Error $"%s{FilePath.GENPRES_SHARE}=%s{share} misses or cannot read the required files: %s{files}."


    /// Checks the share of the settings on the file system; see validateShare.
    let validateShareOnDisk settings = validateShare Directory.Exists File.canRead settings


    /// Parses a source setting, mv6 or dataplatform, with the connection strings of the patient data. None when the
    /// setting is unset, so the stub is used; an error for an unknown source or a missing connection string.
    let sourceOf variable (value: string option) settings =
        let missing name =
            Error $"%s{variable} is set but %s{name} is not. Set it, or unset %s{variable} for the stub."

        match value |> Option.map (fun s -> s.Trim().ToLowerInvariant()) with
        | None -> Ok None
        | Some "mv6" ->
            match settings.PatientDataConnection, settings.PatientDataArchiveConnection with
            | Some prod, Some arch -> PatientDataSource.Mv6(prod, arch) |> Some |> Ok
            | None, _ -> missing "GENPRES_PATIENT_DATA_CONNECTION"
            | _, None -> missing "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION"
        | Some "dataplatform" ->
            match settings.PatientDataConnection with
            | Some conn -> PatientDataSource.DataPlatform conn |> Some |> Ok
            | None -> missing "GENPRES_PATIENT_DATA_CONNECTION"
        | Some other -> Error $"%s{variable} is '%s{other}'; use mv6 or dataplatform, or leave it unset."


    /// Parses GENPRES_PATIENT_DATA into the source of the hospital patient data provider; None reads the stub EHR
    /// patients.
    let patientDataSource (settings: Settings) = sourceOf "GENPRES_PATIENT_DATA" settings.PatientData settings


    /// Reads the mapping file of the hospital patient data provider at path, and the queries file beside it, with the
    /// same name and the extension sql. A file that is missing, cannot be read or cannot be parsed gives an error.
    let readPatientDataMapping path =
        let read path =
            let failed msg = Error $"The patient data file %s{path} cannot be read: %s{msg}"

            if File.Exists path then
                try
                    path |> File.ReadAllText |> Ok
                with
                | :? IOException as e -> failed e.Message
                | :? UnauthorizedAccessException as e -> failed e.Message
            else
                failed "the file is missing"

        let sqlPath = Path.ChangeExtension(path, ".sql")

        result {
            let! json = read path
            let! sql = read sqlPath

            return!
                Mapping.parseSettings json sql
                |> Result.mapError (fun err ->
                    let path =
                        match err with
                        | Mapping.SettingsError.InvalidQueries _ -> sqlPath
                        | _ -> path

                    $"The patient data file %s{path} cannot be parsed: %A{err}"
                )
        }


    /// Pairs the source read from a setting with the patient data mapping; None uses the stub. variable is the name
    /// of the setting, for the error. An error when the setting is not valid, or when it is set and the mapping file
    /// was not read or cannot be read.
    let withMapping variable source (settings: Settings) =
        match source, settings.PatientDataMapping with
        | Error msg, _ -> Error msg
        | Ok None, _ -> Ok None
        | Ok(Some source), Some(Ok mapping) -> Ok(Some(source, mapping))
        | Ok(Some _), Some(Error msg) -> Error msg
        | Ok(Some _), None -> Error $"%s{variable} is set, but the patient data mapping file was not read."


    /// Returns the source of the hospital patient data provider with its mapping; None reads the stub EHR patients.
    /// An error when GENPRES_PATIENT_DATA is not valid, or when it is set and the mapping file was not read or cannot
    /// be read.
    let patientData settings =
        withMapping "GENPRES_PATIENT_DATA" (patientDataSource settings) settings


    /// Returns the source of the user registry with the mapping, which holds the roles of the user types; None uses
    /// the stub registry. An error when GENPRES_USER_REGISTRY is not valid, or when it is set and the mapping file was
    /// not read or cannot be read.
    let userRegistry settings =
        let source = sourceOf "GENPRES_USER_REGISTRY" settings.UserRegistry settings
        withMapping "GENPRES_USER_REGISTRY" source settings


    /// Checks GENPRES_REDIRECT_URI: an absolute url with the path /callback and without a query or a fragment, over
    /// https, or over http on the loopback address, the only http url Entra ID accepts.
    let checkRedirectUri (raw: string) =
        let variable = "GENPRES_REDIRECT_URI"

        match Uri.TryCreate(raw, UriKind.Absolute) with
        | true, uri when uri.AbsolutePath <> "/callback" ->
            Error $"%s{variable} is '%s{raw}', which is not the callback of this server; its path must be /callback."
        | true, uri when uri.Query <> "" || uri.Fragment <> "" ->
            Error $"%s{variable} is '%s{raw}'; leave out the query and the fragment."
        | true, uri when uri.Scheme = Uri.UriSchemeHttps -> Ok raw
        | true, uri when uri.Scheme = Uri.UriSchemeHttp && uri.IsLoopback -> Ok raw
        | true, _ -> Error $"%s{variable} is '%s{raw}'; use https, or http only on localhost."
        | _ -> Error $"%s{variable} is '%s{raw}', not an absolute url."


    /// Returns the settings of the Entra ID app registration when GENPRES_IDENTITY_PROVIDER is entra, and None when it
    /// is unset, which uses the stub identity provider. An error for another value, or for entra with a missing Entra
    /// ID setting or a redirect url that is not valid. The error names the setting and never holds the client secret.
    let identityProvider settings =
        let required name value =
            value
            |> Result.requireSome $"GENPRES_IDENTITY_PROVIDER is entra but %s{name} is not set."

        match settings.IdentityProvider |> Option.map _.Trim().ToLowerInvariant() with
        | None -> Ok None
        | Some "entra" ->
            result {
                let! tenant = settings.EntraTenantId |> required "GENPRES_TENANT_ID"
                let! client = settings.EntraClientId |> required "GENPRES_CLIENT_ID"
                let! secret = settings.EntraClientSecret |> required "GENPRES_CLIENT_SECRET"
                let! redirect = settings.EntraRedirectUri |> required "GENPRES_REDIRECT_URI"
                let! redirect = redirect.Trim() |> checkRedirectUri

                let claim = settings.EntraLoginClaim |> Option.defaultValue EntraIdAdapter.defaultLoginClaim

                return
                    Some
                        {
                            TenantId = tenant.Trim()
                            ClientId = client.Trim()
                            ClientSecret = secret.Trim()
                            RedirectUri = redirect
                            LoginClaim = claim.Trim()
                        }
            }
        | Some other -> Error $"GENPRES_IDENTITY_PROVIDER is '%s{other}'; use entra, or leave it unset for the stub."


    /// Runs the start-up checks in order: session store, production debugging, idle lifetime, time zone, patient data
    /// source, user registry source, identity provider, password, language, then the rules workbook: the file on the
    /// share, else the spreadsheet of GENPRES_URL_ID. Returns the source of the rules workbook and the warnings to
    /// print, or the message the server exits with.
    let validateStartup (settings: Settings) : Result<Startup, string> =
        store settings
        |> Result.bind (validateStore settings.IsProd)
        |> Result.bind (fun () -> validateProductionDebug settings.IsProd settings.Log settings.Debug)
        |> Result.bind (fun () -> parseSessionIdle settings.SessionIdle)
        |> Result.bind (fun _ -> parseTimeZone settings.TimeZone)
        |> Result.bind (fun _ -> patientData settings)
        |> Result.bind (fun _ -> userRegistry settings)
        |> Result.bind (fun _ -> identityProvider settings)
        |> Result.bind (fun _ -> validateProductionPassword settings.IsProd settings.Password)
        |> Result.bind (fun warning ->
            language settings
            |> Result.bind (fun _ ->
                match FilePath.rulesSource settings.Share settings.UrlId with
                | Some rules ->
                    Ok
                        {
                            Rules = rules
                            Warnings = warning |> Option.toList
                        }
                | None -> Error "Neither GENPRES_SHARE nor GENPRES_URL_ID is set"
            )
        )


    /// Returns the location the server fills in for a patient without a Location: GENPRES_LOCATION, else UMCU
    /// outside production and none in production.
    let defaultLocation settings =
        settings.Location
        |> Option.orElse (if settings.IsProd then None else Some "UMCU")


    /// Maps the settings, the departments and the locations to the settings sent to the client. The departments to
    /// choose from are None first, for no department, then the departments the rules name. Call after
    /// validateStartup, which refuses an invalid language, so the default language is never used as a fallback
    /// here.
    let toServerSettings (settings: Settings) departments locations : Informedica.GenPRES.Shared.Api.ServerSettings =
        {
            Language = language settings |> Result.defaultValue defaultLanguage
            IsDemo = not settings.IsProd
            Departments = departments |> Array.map Some |> Array.append [| None |]
            Locations = locations
            DefaultLocation = defaultLocation settings
            Help = settings.Help
        }


    /// Reads every setting except the help settings and the patient data mapping through getEnv; Help is empty,
    /// PatientDataMapping is None, and main fills them from their files. Pure: pass Env.getItem for the real
    /// environment, a Map.tryFind in tests.
    let fromEnv (getEnv: string -> string option) : Settings =
        {
            Port = "SERVER_PORT" |> getEnv |> Option.map uint16 |> Option.defaultValue 8085us
            Root = getEnv AppPath.GENPRES_ROOT |> nonBlank
            IsProd =
                getEnv "GENPRES_PROD"
                |> Option.map (fun v -> v = "1")
                |> Option.defaultValue false
            UrlId = getEnv "GENPRES_URL_ID" |> nonBlank
            Password = getEnv "GENPRES_PASSWORD" |> nonBlank
            TrustedProxies = getEnv "GENPRES_TRUSTED_PROXIES" |> parseTrustedProxies
            Log = getEnv "GENPRES_LOG" |> Option.defaultValue "0"
            Debug = getEnv "GENPRES_DEBUG" |> Option.defaultValue "0"
            Lang = getEnv "GENPRES_LANG" |> nonBlank
            DbConnection = getEnv "GENPRES_DB_CONNECTION" |> nonBlank
            DbEngine = getEnv "GENPRES_DB_ENGINE" |> nonBlank
            SessionIdle = getEnv "GENPRES_SESSION_IDLE_MINUTES" |> nonBlank
            TimeZone = getEnv "GENPRES_TIME_ZONE" |> nonBlank
            Location = getEnv "GENPRES_LOCATION" |> nonBlank
            PatientData = getEnv "GENPRES_PATIENT_DATA" |> nonBlank
            UserRegistry = getEnv "GENPRES_USER_REGISTRY" |> nonBlank
            PatientDataConnection = getEnv "GENPRES_PATIENT_DATA_CONNECTION" |> nonBlank
            PatientDataArchiveConnection = getEnv "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION" |> nonBlank
            IdentityProvider = getEnv "GENPRES_IDENTITY_PROVIDER" |> nonBlank
            EntraTenantId = getEnv "GENPRES_TENANT_ID" |> nonBlank
            EntraClientId = getEnv "GENPRES_CLIENT_ID" |> nonBlank
            EntraClientSecret = getEnv "GENPRES_CLIENT_SECRET" |> nonBlank
            EntraRedirectUri = getEnv "GENPRES_REDIRECT_URI" |> nonBlank
            EntraLoginClaim = getEnv "GENPRES_LOGIN_CLAIM" |> nonBlank
            Share = getEnv FilePath.GENPRES_SHARE |> Option.map _.Trim() |> nonBlank
            Help = Map.empty
            PatientDataMapping = None
        }


    /// Parses the help settings file: a JSON object with an object of help settings per location. A field that is
    /// absent, blank or not a string is None. Returns an error when the text is not an object of objects.
    let parseHelp (json: string) =
        let field (name: string) (help: JsonElement) =
            match help.TryGetProperty name with
            | true, value when value.ValueKind = JsonValueKind.String -> Some(value.GetString()) |> nonBlank
            | _ -> None

        let helpSettings help =
            {
                Pharmacy = help |> field "pharmacy"
                Ehr = help |> field "ehr"
                MalfunctionContact = help |> field "malfunction"
                PrescribingContact = help |> field "prescribing"
                FeedbackContact = help |> field "feedback"
                UnavailableContact = help |> field "unavailable"
                FeedbackUrl = help |> field "feedbackUrl"
                ProblemUrl = help |> field "problemUrl"
                TourUrl = help |> field "tourUrl"
            }

        try
            use doc = JsonDocument.Parse json

            doc.RootElement.EnumerateObject()
            |> Seq.map (fun location -> location.Name, helpSettings location.Value)
            |> Map.ofSeq
            |> Ok
        with
        | :? JsonException as e -> Error e.Message
        | :? InvalidOperationException as e -> Error e.Message


    /// Reads the help settings file at path. A missing file gives no help settings; a file that cannot be read or
    /// parsed gives an error.
    let readHelp path =
        if File.Exists path then
            try
                path |> File.ReadAllText |> parseHelp
            with
            | :? IOException as e -> Error e.Message
            | :? UnauthorizedAccessException as e -> Error e.Message
        else
            Ok Map.empty


    /// Parses the text of a localization file: a line per term, the cells separated by tabs, the header line first.
    /// Leaves out empty lines.
    let parseLocalization (text: string) =
        text.Split([| "\r\n"; "\n" |], StringSplitOptions.None)
        |> Array.filter String.notEmpty
        |> Array.map _.Split('\t')


    /// Reads the localization file at path. Returns an error when the file cannot be read.
    let readLocalization path =
        try
            path |> File.ReadAllText |> parseLocalization |> Ok
        with
        | :? IOException as e -> Error $"The localization file %s{path} cannot be read: %s{e.Message}"
        | :? UnauthorizedAccessException as e -> Error $"The localization file %s{path} cannot be read: %s{e.Message}"


    /// Returns the locations that have help settings, or "none" when no location has them.
    let helpSettingsText help =
        match help |> Map.keys |> List.ofSeq with
        | [] -> "none (the help page shows placeholders)"
        | locations -> locations |> String.concat ", "


    /// Returns a line per name and value, indented, with the names padded to width so the values line up.
    let nameValueLines width pairs =
        pairs
        |> List.map (fun (name: string, value) -> $"    %s{name.PadRight width}  %s{value}")


    /// The start-up banner, with the settings in groups and the system information as names and values in two aligned
    /// columns. Secrets are redacted. The system information and the names of the uploaded files in use are passed in,
    /// because collecting them is an effect.
    let banner systemInfo uploads (settings: Settings) =
        let unsetWhenBlank s = if String.IsNullOrWhiteSpace s then "unset" else s

        let groups =
            [
                "Server",
                [
                    "GENPRES_PROD", (if settings.IsProd then "1" else "0")
                    "SERVER_PORT", $"%i{settings.Port}"
                    "GENPRES_TRUSTED_PROXIES", settings.TrustedProxies |> displayTrustedProxies
                    "GENPRES_PASSWORD", settings.Password |> displayPassword
                ]
                "Logging",
                [
                    "GENPRES_LOG", settings.Log |> unsetWhenBlank
                    "GENPRES_DEBUG", settings.Debug |> unsetWhenBlank
                ]
                "Data files and rules",
                [
                    AppPath.GENPRES_ROOT,
                    settings.Root
                    |> Option.defaultValue "unset (from .env, data/zindex or the current directory)"
                    FilePath.GENPRES_SHARE,
                    settings.Share
                    |> Option.defaultValue "unset (data directory and GENPRES_URL_ID)"
                    "GENPRES_URL_ID",
                    (match settings.Share with
                     | Some _ -> $"ignored (%s{FilePath.GENPRES_SHARE} is set)"
                     | None -> settings.UrlId |> redactUrlId)
                    "uploaded files",
                    (match uploads with
                     | [] -> "none"
                     | names -> names |> String.concat ", ")
                ]
                "Hospital",
                [
                    "GENPRES_LOCATION",
                    settings.Location
                    |> Option.defaultValue (
                        if settings.IsProd then
                            "unset (no default location)"
                        else
                            "unset (UMCU)"
                    )
                    "GENPRES_LANG", settings |> displayLanguage
                    "GENPRES_TIME_ZONE", settings.TimeZone |> Option.defaultValue $"unset (%s{LocalDate.defaultZoneId})"
                    "help settings", settings.Help |> helpSettingsText
                ]
                "Session store",
                [
                    "GENPRES_DB_ENGINE", settings.DbEngine |> Option.defaultValue "unset (sqlite)"
                    "GENPRES_DB_CONNECTION",
                    (match store settings with
                     | Ok(Some db) when db.Engine = SqlSchema.Engine.Postgres -> "set (PostgreSQL session store)"
                     | Ok(Some _) -> "set (SQLite session store)"
                     | Ok None -> "unset (in-memory session store)"
                     | Error _ -> "NOT A KNOWN GENPRES_DB_ENGINE")
                    "GENPRES_SESSION_IDLE_MINUTES", settings.SessionIdle |> Option.defaultValue "unset (an hour)"
                ]
                "Patient data and users",
                [
                    "GENPRES_PATIENT_DATA", settings.PatientData |> Option.defaultValue "unset (stub EHR patients)"
                    "GENPRES_USER_REGISTRY", settings.UserRegistry |> Option.defaultValue "unset (stub user registry)"
                    "GENPRES_PATIENT_DATA_CONNECTION", settings.PatientDataConnection |> displaySecret
                    "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION", settings.PatientDataArchiveConnection |> displaySecret
                ]
                "Identity provider",
                [
                    "GENPRES_IDENTITY_PROVIDER",
                    settings.IdentityProvider
                    |> Option.defaultValue "unset (stub identity provider)"
                    "GENPRES_TENANT_ID", settings.EntraTenantId |> Option.defaultValue "unset"
                    "GENPRES_CLIENT_ID", settings.EntraClientId |> Option.defaultValue "unset"
                    "GENPRES_CLIENT_SECRET", settings.EntraClientSecret |> displaySecret
                    "GENPRES_REDIRECT_URI", settings.EntraRedirectUri |> Option.defaultValue "unset"
                    "GENPRES_LOGIN_CLAIM",
                    settings.EntraLoginClaim
                    |> Option.defaultValue $"unset (%s{EntraIdAdapter.defaultLoginClaim})"
                ]
                "System", systemInfo
            ]

        let width = groups |> List.collect snd |> List.map (fst >> String.length) |> List.max

        [
            "GenPRES start-up"
            ""
            for title, pairs in groups do
                $"  %s{title}"
                yield! pairs |> nameValueLines width
                ""
        ]
        |> String.concat Environment.NewLine


/// Holds the HTTP handlers, the cookie readers and writers, the security header and rate limiting middleware and the
/// logger shutdown service.
module Http =

    open System
    open System.IO
    open Microsoft.AspNetCore.Http.Features
    open Microsoft.Extensions.Logging

    open ResourceUpload

    type ResourceFileEvent = Logging.ServerLogging.ResourceFileEvent


    /// Returns the IP address of the peer, or "unknown". Behind a trusted proxy, UseForwardedHeaders has
    /// replaced it with the client IP, so a client cannot pick its own rate-limiter partition by sending
    /// an X-Forwarded-For header.
    let getClientIP (context: HttpContext) =
        match context.Connection.RemoteIpAddress with
        | null -> "unknown"
        | ip -> ip.ToString()


    let sessionCookieName = "genpres_session"


    /// Returns the options of the session cookie, a bearer credential: HttpOnly, SameSite=Strict, Path=/,
    /// and Secure over HTTPS, which behind a proxy comes from X-Forwarded-Proto. Without a Domain the cookie
    /// stays on this host and passes the Vite development proxy unchanged.
    let sessionCookieOptions (isHttps: bool) =
        CookieOptions(HttpOnly = true, Secure = isHttps, SameSite = SameSiteMode.Strict, Path = "/")


    /// Names the launch state cookie after the state, so two tabs can launch at once without overwriting
    /// each other's cookie. The state is base64url, which is valid in a cookie name.
    let launchStateCookieName (state: string) = $"genpres_launch_state.{state}"


    /// Returns the options of the launch state cookie: HttpOnly, SameSite=Lax so the redirect back from the
    /// identity provider carries it, Path=/callback, Max-Age the launch lifetime and Secure over HTTPS.
    /// The cookie grants nothing; it only proves which browser started the launch.
    let launchStateCookieOptions (isHttps: bool) =
        CookieOptions(
            HttpOnly = true,
            Secure = isHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/callback",
            MaxAge = StubLaunch.lifetime
        )


    /// The most characters of an error or of its description that the warning of a callback error shows.
    let callbackErrorLength = 500


    /// Returns the text of the warning for a callback on which the identity provider returns an error instead of a
    /// code, with the description when there is one. Any caller can send these values in the query string, so each
    /// is cut to callbackErrorLength characters, and a control character, such as a line break, becomes a space.
    let identityProviderErrorText error description =
        let clean value =
            value
            |> Seq.truncate callbackErrorLength
            |> Seq.map (fun c -> if Char.IsControl c then ' ' else c)
            |> Seq.toArray
            |> String

        match description with
        | Some description -> $"identity provider: the callback has the error %s{clean error} %s{clean description}"
        | None -> $"identity provider: the callback has the error %s{clean error}"


    /// Raises the request log of ASP.NET to Warning, so it no longer writes the url of a request with its query,
    /// which at the callback holds the one-time code of the identity provider.
    let hideRequestUrls (logging: ILoggingBuilder) =
        logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning)


    /// Returns the options of the cookie that carries the identity chosen on the stub launch page to the
    /// stub /authorize: HttpOnly, SameSite=Lax, Path=/ and Max-Age the launch lifetime. It is not a credential.
    let stubIdentityCookieOptions (isHttps: bool) =
        CookieOptions(
            HttpOnly = true,
            Secure = isHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = StubLaunch.lifetime
        )


    /// Reads and writes the launch state cookies of this request.
    let launchStateCookie (ctx: HttpContext) : LaunchStateCookie =
        {
            read =
                fun state ->
                    match ctx.Request.Cookies.TryGetValue(launchStateCookieName state) with
                    | true, value when value |> String.notEmpty -> Some value
                    | _ -> None
            write =
                fun state ->
                    ctx.Response.Cookies.Append(
                        launchStateCookieName state,
                        state,
                        launchStateCookieOptions ctx.Request.IsHttps
                    )
        }


    let enrolmentCookieName = "genpres_enrolment"


    /// Returns the options of the enrolment cookie, which holds the enrolment attempt of a launch waiting
    /// for the PIN: HttpOnly, SameSite=Strict, Path=/, Max-Age the time from now to until, or zero, and
    /// Secure over HTTPS. The cookie grants nothing without the mailed confirmation code.
    let enrolmentCookieOptions (isHttps: bool) (now: System.DateTime) (until: System.DateTime) =
        CookieOptions(
            HttpOnly = true,
            Secure = isHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            MaxAge = (if until > now then until - now else System.TimeSpan.Zero)
        )


    /// Reads, writes and deletes the enrolment cookie of this request.
    let enrolmentCookie (ctx: HttpContext) : EnrolmentCookie =
        {
            read =
                fun () ->
                    match ctx.Request.Cookies.TryGetValue enrolmentCookieName with
                    | true, value when value |> String.notEmpty -> Some value
                    | _ -> None
            write =
                fun attempt until ->
                    ctx.Response.Cookies.Append(
                        enrolmentCookieName,
                        attempt,
                        enrolmentCookieOptions ctx.Request.IsHttps System.DateTime.UtcNow until
                    )
            delete =
                fun () ->
                    let now = System.DateTime.UtcNow
                    ctx.Response.Cookies.Delete(enrolmentCookieName, enrolmentCookieOptions ctx.Request.IsHttps now now)
        }


    /// Reads, writes and deletes the session cookie of this request.
    let sessionCookie (ctx: HttpContext) : SessionCookie =
        {
            read =
                fun () ->
                    match ctx.Request.Cookies.TryGetValue sessionCookieName with
                    | true, value when value |> String.notEmpty -> Some value
                    | _ -> None
            write =
                fun id -> ctx.Response.Cookies.Append(sessionCookieName, id, sessionCookieOptions ctx.Request.IsHttps)
            delete = fun () -> ctx.Response.Cookies.Delete(sessionCookieName, sessionCookieOptions ctx.Request.IsHttps)
        }


    /// Returns the Cache-Control value for a response. A successful response for a content-hashed file under
    /// /assets/ is cached for a year; any other response gets no-cache, so the browser revalidates it with
    /// the ETag on every load. Without the header a browser guesses a lifetime and can keep an old index.html.
    /// An error for an asset is never cached, because the asset may still arrive in a rolling deploy.
    /// The path is null for a request without one, such as OPTIONS *.
    let cacheControlFor (statusCode: int) (path: string) =
        let isAsset =
            path |> String.notNullOrEmpty
            && path.StartsWith("/assets/", System.StringComparison.OrdinalIgnoreCase)

        if isAsset && statusCode >= 200 && statusCode < 300 then
            "public, max-age=31536000, immutable"
        else
            "no-cache"


    /// Sets the security headers and Cache-Control on every response, static files and errors included,
    /// through Response.OnStarting. Cache-Control is set here because Saturn's use_static offers no hook for it.
    /// The content security policy allows styles and fonts from the own origin only, and the Sheet fetches from
    /// docs.google.com. Inline styles are allowed because MUI injects style tags at run time; scripts
    /// stay limited to the own origin, so an injection cannot run code. A frame shows only a file that the client
    /// made itself, with a blob url: the PDF of the pharmacy dialog. X-Powered-By is removed.
    let securityHeadersMiddleware (ctx: HttpContext) (next: System.Func<Task>) : Task =
        ctx.Response.OnStarting(fun () ->
            let h = ctx.Response.Headers
            h["Strict-Transport-Security"] <- "max-age=31536000; includeSubDomains"
            h["X-Content-Type-Options"] <- "nosniff"
            h["X-Frame-Options"] <- "DENY"
            h["Referrer-Policy"] <- "no-referrer"
            h["Permissions-Policy"] <- "geolocation=(), camera=(), microphone=()"
            h["Cache-Control"] <- cacheControlFor ctx.Response.StatusCode ctx.Request.Path.Value

            h["Content-Security-Policy"] <-
                "default-src 'self'; \
                 script-src 'self'; \
                 style-src 'self' 'unsafe-inline'; \
                 font-src 'self'; \
                 img-src 'self' data:; \
                 connect-src 'self' https://docs.google.com; \
                 frame-src blob:; \
                 frame-ancestors 'none'"

            h.Remove "X-Powered-By" |> ignore
            Task.CompletedTask
        )

        next.Invoke()


    /// Registers a rate limiter per client IP for every request: 60 requests per 10-second window, no queue,
    /// and a 429 for each request over the limit. A form action fans out to a few calls, so normal use fits,
    /// while scripted guessing of the admin password is slowed. The client IP comes from getClientIP, so a
    /// forged forwarded header cannot bypass the limiter.
    let addRateLimiting (services: IServiceCollection) =
        services.AddRateLimiter(fun (opts: RateLimiterOptions) ->
            opts.RejectionStatusCode <- 429

            opts.GlobalLimiter <-
                PartitionedRateLimiter.Create<HttpContext, string>(fun ctx ->
                    let ip = getClientIP ctx

                    RateLimitPartition.GetFixedWindowLimiter(
                        ip,
                        fun _ ->
                            FixedWindowRateLimiterOptions(
                                PermitLimit = 60,
                                Window = System.TimeSpan.FromSeconds(10.0),
                                QueueLimit = 0
                            )
                    )
                )
        )


    let logClientIP: HttpHandler =
        fun (next: HttpFunc) (ctx: HttpContext) ->
            match Logging.loggingLevel with
            | None -> next ctx
            | Some _ ->
                let clientIP = getClientIP ctx
                let path = ctx.Request.Path.ToString()
                let method = ctx.Request.Method
                let logger = Logging.getLogger Logging.RequestLogger

                Logging.ServerLogging.logRequest logger method path clientIP

                next ctx


    /// Turns a MissingMethodException or TypeLoadException from the API into a plain 400 response, so a
    /// library version mismatch never puts a .NET type signature in the response body.
    let safeWebApi (webApi: HttpHandler) : HttpHandler =
        fun (next: HttpFunc) (ctx: HttpContext) ->
            task {
                try
                    return! webApi next ctx
                with ex when (ex :? System.MissingMethodException || ex :? System.TypeLoadException) ->
                    // Writes the fault to stderr, and to the log when logging is on. A response that has
                    // started cannot be changed, so then this is the only trace of the fault.
                    let msg =
                        $"safeWebApi caught %s{ex.GetType().Name} on %s{ctx.Request.Path.ToString()}: %s{ex.Message}"

                    eprintfn $"{msg}"

                    match Logging.loggingLevel with
                    | Some _ ->
                        let logger = Logging.getLogger Logging.RequestLogger

                        Logging.ServerLogging.Error msg
                        |> Informedica.Logging.Lib.Logging.logError logger
                    | None -> ()

                    if not ctx.Response.HasStarted then
                        ctx.Response.StatusCode <- 400
                        ctx.Response.ContentType <- "application/json; charset=utf-8"
                        do! ctx.Response.WriteAsync "\"Bad Request\""

                    return Some ctx
            }


    /// Receives an upload of the resource file with this key. The file is the body of the request, and the admin token
    /// is the bearer token. The token is checked before the body is read. Answers 204 when the file is stored, 200 with
    /// one warning per line when the file is stored with warnings, and otherwise an error status with the reason as
    /// text. The function log is called for each stored and each refused file.
    let receiveResourceFile dir isDemo isAdmin maxBytes check log key : HttpHandler =
        fun next ctx ->
            let answer status (msg: string) = (setStatusCode status >=> text msg) next ctx

            let token =
                match ctx.Request.Headers.Authorization.ToString() with
                | header when header.StartsWith("Bearer ", StringComparison.Ordinal) -> header.Substring 7
                | _ -> ""

            match FileKind.ofKey key with
            | _ when not (isAdmin token) -> answer 401 "Invalid token"
            | None -> answer 404 "Unknown resource file"
            | Some kind ->
                let refuse status reason =
                    ResourceFileEvent.Refused reason |> log ctx kind
                    answer status reason

                let checkStored kind path =
                    path
                    |> check kind
                    |> Result.map (fun warnings ->
                        warnings, ResourceFileEvent.Stored(FileInfo(path).Length, sha256 path)
                    )

                // The default limit of Kestrel, 30 MB, is smaller than a cache file. The feature is absent when another
                // server than Kestrel runs the request.
                match ctx.Features.Get<IHttpMaxRequestBodySizeFeature>() with
                | null -> ()
                | feature -> feature.MaxRequestBodySize <- Nullable(maxBytes kind)

                task {
                    try
                        match! storeIn dir isDemo checkStored kind ctx.Request.Body with
                        | Error reason -> return! refuse 422 reason
                        | Ok(warnings, stored) ->
                            stored |> log ctx kind

                            match warnings with
                            // A 204 answer cannot have a body, not even an empty one.
                            | [] -> return! setStatusCode 204 next ctx
                            | _ -> return! answer 200 (warnings |> String.concat "\n")
                    with
                    // A body over the size limit, or a body that breaks off.
                    | :? BadHttpRequestException as e -> return! refuse e.StatusCode e.Message
                    | :? IOException
                    | :? UnauthorizedAccessException as e -> return! refuse 500 e.Message
                }


    /// Stops every logger this process forced into existence when the host shuts down.
    type LoggerShutdown() =
        interface IHostedService with
            member _.StartAsync _ = Task.CompletedTask

            member _.StopAsync _ =
                Logging.disposeAll ()
                Task.CompletedTask


/// Wires the settings, the resource provider and the HTTP handlers into a Saturn application.
module Host =

    open System
    open System.IO
    open System.Net.Http

    open Informedica.ZIndex.Lib
    open ResourceUpload

    module ServerLogging = Logging.ServerLogging
    module GenFormApi = Informedica.GenForm.Lib.Api
    module Resources = Informedica.GenForm.Lib.Resources
    module FormLogging = Informedica.GenForm.Lib.FormLogging
    module LoggingLib = Informedica.Logging.Lib.Logging


    /// The cached GenFORM resource provider, with the resources logger attached when GENPRES_LOG is
    /// set. Every load asks getSource for the source of the rules workbook. Logs a warning for each
    /// category in the RuleSets sheet that is not a rule set category.
    let resourceProvider getSource =
        let logger = Logging.getLogger Logging.ResourcesLogger
        let provider = getSource |> GenFormApi.getCachedProviderFrom logger
        provider |> ServerApi.Adapters.RuleSets.warnUnknownCategories logger
        provider


    /// Applies the uploads and restores that wait under dir for the start of the server. Returns an error when a file
    /// cannot be written.
    let applyPendingUploads dir =
        try
            dir |> applyPendingIn |> Ok
        with
        | :? IOException
        | :? UnauthorizedAccessException as e -> Error $"The uploaded files in %s{dir} cannot be applied: %s{e.Message}"


    /// The first columns of a localization file, in this order. The client reads the terms of each language from a fixed
    /// column.
    let localizationColumns = [| "Term"; "English"; "Dutch"; "French"; "German"; "Spanish"; "Italian" |]


    /// Checks that the rows of a localization file start with the header row, that there is at least one term, and that
    /// each term has a cell for every language. A cell can be empty.
    let checkLocalization (rows: string[][]) =
        let count = localizationColumns.Length
        let columns = localizationColumns |> String.concat ", "

        match rows |> List.ofArray with
        | header :: terms when header |> Array.truncate count = localizationColumns ->
            match terms |> List.tryFind (fun row -> row.Length < count) with
            | Some row ->
                Error
                    $"The term '%s{row[0]}' has %i{row.Length} columns, but the localization needs %i{count}: %s{columns}."
            | None when terms.IsEmpty -> Error "The localization has no terms."
            | None -> Ok rows
        | _ -> Error $"The localization must start with the columns %s{columns}, in this order."


    /// Checks the content of an uploaded file before the server uses the file. Returns the reason when the file is
    /// refused, and a warning for each sheet of a rules workbook with hidden rows. A rules workbook is loaded without
    /// the G-Standaard files, so it can be uploaded before the cache files.
    let checkUpload kind path =
        let withoutWarnings result = result |> Result.map (fun _ -> [])

        match kind with
        | FileKind.Rules ->
            let source = Workbook.Source.Path path

            // Without a logger, so the resources log has no messages about rules that are not in use.
            source
            |> Resources.loadSourceOnly LoggingLib.noOp
            |> Result.mapError (List.map FormLogging.formatMessage >> String.concat "\n")
            |> Result.bind (fun loaded ->
                if loaded.State.Data.DoseRuleData |> Array.isEmpty then
                    Error "The rules workbook has no dose rules."
                else
                    source |> Workbook.getWorkbook |> Async.RunSynchronously
            )
            |> Result.map Workbook.hiddenRowsWarnings
        | FileKind.Localization ->
            path
            |> Config.readLocalization
            |> Result.bind checkLocalization
            |> withoutWarnings
        | FileKind.Help -> path |> Config.readHelp |> withoutWarnings
        | FileKind.Products -> path |> Json.checkCache<Types.GenPresProduct> |> withoutWarnings
        | FileKind.Substances -> path |> Json.checkCache<Types.Substance> |> withoutWarnings
        | FileKind.DoseRules -> path |> Json.checkCache<Types.DoseRule> |> withoutWarnings
        | FileKind.Groups -> path |> Json.checkCache<Types.ATCGroup> |> withoutWarnings
        |> Result.mapError (withoutPath path)


    /// Returns the rows of the localization uploaded under dir, or the given rows when none is uploaded or the file
    /// cannot be read.
    let currentLocalization dir rows =
        match FileKind.Localization |> tryFindIn dir with
        | None -> rows
        | Some path -> path |> Config.readLocalization |> Result.map Some |> Result.defaultValue rows


    /// Returns the settings with the help settings uploaded under dir, or the given settings when none are uploaded or
    /// the file cannot be read.
    let withCurrentHelp dir (settings: Config.Settings) =
        match FileKind.Help |> tryFindIn dir with
        | None -> settings
        | Some path ->
            path
            |> Config.readHelp
            |> Result.map (fun help -> { settings with Help = help })
            |> Result.defaultValue settings


    /// Builds the web host. The uploads are stored in uploadDir. The value localization is the localization of the
    /// start, and the function loadedRules returns the uploaded workbook at the last load of the resources.
    let build uploadDir (settings: Config.Settings) localization loadedRules (provider: Resources.IResourceProvider) =
        let isDemo = not settings.IsProd

        // validated at the start, so the error cannot happen
        let timeZone = Config.parseTimeZone settings.TimeZone |> Result.defaultWith invalidOp

        // These values hold the stub session state, so they are built once per host and not inside
        // Remoting.fromContext, which runs per request. A new launch key per start refuses a launch
        // token from an earlier run.
        let launchKey = LaunchSeal.newKey System.Security.Cryptography.RandomNumberGenerator.GetBytes

        // The registry that knows every login; the stub launch page tells it the patient of each launch.
        let anyUser = StubAnyUserRegistry.make ()

        // The stub identity provider and user registry: /authorize issues one-time codes for an identity
        // and patient, and the callback redeems them. With GENPRES_IDENTITY_PROVIDER=entra the user logs in
        // through Entra ID instead, and the registry that knows every login gives the standing. A configured
        // GENPRES_USER_REGISTRY replaces either registry.
        let directory =
            let stub = StubDirectory.make (fun () -> System.DateTime.UtcNow) PublicKey.randomId

            // validated at the start, so the error cannot happen
            match Config.identityProvider settings |> Result.defaultWith invalidOp with
            | Some entra ->
                let warn msg = writeWarningMessage $"identity provider: %s{msg}"

                let http = new HttpClient(Timeout = TimeSpan.FromSeconds 10.)

                { stub with
                    idp = EntraIdAdapter.port warn http entra
                    registry = anyUser.registry
                }
            | None -> stub

        // The stub mail service: an outbox shown on the stub mail page, where a tester reads the
        // confirmation code.
        let mail = StubMail.make ()

        // The stub pharmacy: an outbox shown on the stub pharmacy page, with the PDF files.
        let pharmacy = StubPharmacy.make ()

        let env =
            let env =
                Adapters.makeAppEnvWithSources
                    // validated at the start, so the error cannot happen
                    (Config.patientData settings |> Result.defaultWith invalidOp)
                    // validated at the start, so the error cannot happen
                    (Config.userRegistry settings |> Result.defaultWith invalidOp)
                    isDemo
                    (Config.defaultLocation settings)
                    // validated at the start, so the error cannot happen
                    (Config.store settings |> Result.defaultWith invalidOp)
                    timeZone
                    // validated at the start, so the error cannot happen
                    (Config.parseSessionIdle settings.SessionIdle |> Result.defaultWith invalidOp)
                    launchKey
                    directory
                    mail.port
                    provider

            let env =
                let isWaiting () = isDemo |> waitsForRestartIn uploadDir

                { env with admin.reloadResources = env.admin.reloadResources |> reloadUnlessWaiting isWaiting }

            // Stop-gap until #580 decides what production exposes: a production server never opens a
            // stub session.
            if settings.IsProd then
                { env with session = Adapters.sessionDisabled }
            else
                { env with pharmacy = pharmacy.port }

        // The uploaded localization and help settings are read by the calls that return them, so an upload is used
        // without a restart.
        let currentLocalization () = localization |> currentLocalization uploadDir

        let serverSettings departments locations =
            Config.toServerSettings (settings |> withCurrentHelp uploadDir) departments locations

        let webApi =
            Remoting.createApi ()
            |> Remoting.fromContext (fun ctx ->
                createServerApi
                    currentLocalization
                    serverSettings
                    env
                    (Http.sessionCookie ctx)
                    (Http.launchStateCookie ctx)
                    (Http.enrolmentCookie ctx)
            )
            |> Remoting.withRouteBuilder routerPaths
            |> Remoting.buildHttpHandler

        let isAdmin token =
            AdminCommand.validateToken env.admin.demo (env.admin.secret ()) (env.admin.now ()) token

        let logResourceFile ctx kind event =
            event
            |> ServerLogging.logResourceFile
                (Logging.getLogger Logging.ResourcesLogger)
                (Http.getClientIP ctx)
                (kind |> FileKind.fileName isDemo)

        let resourceFileApi =
            Remoting.createApi ()
            |> Remoting.fromContext (fun ctx ->
                let logRestored kind =
                    ServerLogging.ResourceFileEvent.Restored |> logResourceFile ctx kind

                ResourceFileCommand.api uploadDir isDemo isAdmin (LocalDate.localTime timeZone) loadedRules logRestored
            )
            |> Remoting.withRouteBuilder routerPaths
            |> Remoting.buildHttpHandler

        let receiveResourceFile =
            let maxBytes = ResourceFileMapper.toSharedKind >> ResourceFileKind.maxBytes
            Http.receiveResourceFile uploadDir isDemo isAdmin maxBytes checkUpload logResourceFile

        // The stub launch routes, not mounted in production, so production never creates a launch.
        // GET shows the launch form, POST creates a launch and redirects.
        let stubLaunch =
            if settings.IsProd then
                []
            else
                [
                    GET >=> route StubLaunch.path >=> htmlString StubLaunch.page
                    // The stub mail outbox page.
                    GET
                    >=> route StubMail.path
                    >=> fun next ctx -> htmlString (StubMail.page (mail.sent ())) next ctx
                    // The stub pharmacy outbox page and its PDF files.
                    GET
                    >=> route StubPharmacy.path
                    >=> fun next ctx -> htmlString (StubPharmacy.page (pharmacy.sent ())) next ctx
                    GET
                    >=> subRoute
                            StubPharmacy.path
                            (routef
                                "/%i/%i"
                                (fun (message, file) ->
                                    match pharmacy.sent () |> StubPharmacy.fileOf message file with
                                    | Some pdf -> setContentType "application/pdf" >=> setBody pdf.Content
                                    | None -> RequestErrors.NOT_FOUND "No such file"
                                ))
                    POST
                    >=> route StubLaunch.path
                    >=> fun next ctx ->
                        task {
                            let! form = ctx.Request.ReadFormAsync()

                            let field (name: string) =
                                match form.TryGetValue name with
                                | true, values -> values.ToString()
                                | _ -> ""

                            // The chosen stub patient, or the typed patient id when Other is chosen.
                            let pid = StubLaunch.patientIdOf (field "patient") (field "pid")

                            let choice =
                                match form.TryGetValue "identity" with
                                | true, values when StubLaunch.choices |> List.contains (values.ToString()) ->
                                    values.ToString()
                                | _ -> "prescriber"

                            let launch = StubLaunch.mint System.DateTime.UtcNow PublicKey.randomId launchKey pid
                            anyUser.launched pid

                            // Stores the chosen identity and patient for the stub /authorize.
                            ctx.Response.Cookies.Append(
                                StubLaunch.identityCookieName,
                                StubLaunch.identityCookie choice pid,
                                Http.stubIdentityCookieOptions ctx.Request.IsHttps
                            )

                            return! redirectTo false (StubLaunch.launchUrl launch) next ctx
                        }
                    // The stub identity provider: redirects to the callback with the received state and a
                    // one-time code for the chosen identity, or with error=no-identity.
                    GET
                    >=> route "/authorize"
                    >=> fun next ctx ->
                        let state = ctx.TryGetQueryStringValue "state" |> Option.defaultValue ""

                        let identity =
                            match ctx.Request.Cookies.TryGetValue StubLaunch.identityCookieName with
                            | true, value -> StubLaunch.parseIdentityCookie (Some value)
                            | _ -> None

                        let url =
                            match identity with
                            | None
                            | Some("none", _) ->
                                $"/callback?state={System.Uri.EscapeDataString state}&error=no-identity"
                            | Some(choice, pid) ->
                                let code = directory.issue choice pid
                                $"/callback?code={System.Uri.EscapeDataString code}&state={System.Uri.EscapeDataString state}"

                        redirectTo false url next ctx
                ]

        // The return from the identity provider, mounted in every mode. With the session disabled the
        // callback is refused as invalid.
        let callback =
            GET
            >=> route "/callback"
            >=> fun next ctx ->
                task {
                    let query name = ctx.TryGetQueryStringValue name

                    let cb: Callback =
                        {
                            State = query "state" |> Option.defaultValue ""
                            StateCookie = None
                            Code = query "code"
                            Error = query "error"
                        }

                    // The identity provider came back with an error instead of a code. The error and its
                    // description are the text the caller sends, written before the state is checked.
                    match cb.Error with
                    | Some error ->
                        query "error_description"
                        |> Http.identityProviderErrorText error
                        |> writeWarningMessage
                    | None -> ()

                    let! redirect =
                        LaunchCommand.processCallback
                            env
                            (Http.sessionCookie ctx)
                            (Http.launchStateCookie ctx)
                            (Http.enrolmentCookie ctx)
                            cb

                    return! redirectTo false redirect next ctx
                }

        // Logs each request once, before the routes are tried.
        let webApp =
            Http.logClientIP
            >=> choose
                    [
                        yield! stubLaunch
                        callback
                        POST >=> routef "/api/resource-file/%s" receiveResourceFile
                        Http.safeWebApi resourceFileApi
                        Http.safeWebApi webApi
                        setStatusCode 404 >=> text "Not Found"
                    ]

        application {
            url ("http://*:" + settings.Port.ToString() + "/")
            use_mime_types [ ".svg", "image/svg+xml"; ".png", "image/png" ]
            use_static "public"
            use_router webApp

            service_config (fun services ->
                services.AddHostedService<Http.LoggerShutdown>() |> ignore

                // The request logger of the server writes the path of a request, without its query.
                services.AddLogging(fun logging -> Http.hideRequestUrls logging |> ignore)
                |> ignore

                // Trusts forwarded headers only from the trusted proxies. X-Forwarded-Proto sets
                // Request.IsHttps, which makes the session cookie Secure behind a TLS-terminating proxy;
                // Kestrel itself listens on http only.
                services.Configure<ForwardedHeadersOptions>(fun (opts: ForwardedHeadersOptions) ->
                    opts.ForwardedHeaders <- ForwardedHeaders.XForwardedFor ||| ForwardedHeaders.XForwardedProto
                    opts.KnownProxies.Clear()

                    for ip in settings.TrustedProxies do
                        opts.KnownProxies.Add(ip)
                )
                |> ignore

                Http.addRateLimiting services |> ignore
                services
            )

            // The forwarded headers run first, so the rate limiter sees the real client IP.
            // UseRateLimiter activates the limiter that addRateLimiting registers.
            app_config (fun app ->
                app
                    .UseForwardedHeaders()
                    .Use(System.Func<HttpContext, System.Func<Task>, Task>(Http.securityHeadersMiddleware))
                    .UseRateLimiter()
            )

            memory_cache
            use_gzip
        }


[<EntryPoint>]
let main _ =
    // One culture on every host: a number parses and prints with a decimal point whatever locale the
    // host or the container gives. This sets a default culture instead of switching on invariant
    // globalization, because invariant globalization switches off ICU, and without ICU a Windows host
    // cannot find a time zone by its IANA name.
    System.Globalization.CultureInfo.DefaultThreadCurrentCulture <- System.Globalization.CultureInfo.InvariantCulture

    // Writes the internal failures of Serilog, such as a full disk, to stderr; otherwise Serilog swallows
    // them and the log stops without a sign. Must run before the first Serilog logger is built.
    Serilog.Debugging.SelfLog.Enable(fun msg -> eprintfn $"[Serilog] {msg}")

    // Loads .env, so the GENPRES_* variables are set when the server starts from an IDE.
    // A variable already set in the environment wins over .env.
    Env.loadDotEnv () |> ignore

    let settings = Config.fromEnv Env.getItem

    // The help settings come from a file; one that cannot be parsed leaves the help page with its placeholders.
    let help =
        settings.Share
        |> Option.defaultWith AppPath.dataDir
        |> Config.helpFileIn
        |> Config.readHelp
        |> Result.defaultWith (fun msg ->
            writeWarningMessage $"The help settings file cannot be read: %s{msg}"
            Map.empty
        )

    // The mapping of the hospital patient data provider is read only when the provider or the user registry is used,
    // as the user registry takes the roles of the user types from it; from the share when it is set. The start-up
    // check refuses a file that cannot be read.
    let patientDataMapping =
        settings.PatientData
        |> Option.orElse settings.UserRegistry
        |> Option.map (fun _ ->
            settings.Share
            |> Option.defaultWith AppPath.dataDir
            |> Config.patientDataFileIn
            |> Config.readPatientDataMapping
        )

    let settings =
        { settings with
            Help = help
            PatientDataMapping = patientDataMapping
        }

    // The root in use differs from GENPRES_ROOT when that directory does not exist.
    let systemInfo = ("Root directory", AppPath.rootPath ()) :: Env.getSystemInfo ()
    let uploadDir = FilePath.uploadDir ()

    // Runs before the first cache file is read, and before the banner names the uploaded files in use.
    let pendingApplied = uploadDir |> Host.applyPendingUploads
    let uploads = not settings.IsProd |> ResourceUpload.activeIn uploadDir
    settings |> Config.banner systemInfo uploads |> writeInfoMessage

    // Refuses a bad configuration before any listener binds, with an exit code and not an exception:
    // a .NET runtime running as PID 1 in Docker can miss its own abort and leave the container up with
    // nothing listening. Other crashes stay unhandled exceptions; tini as PID 1 turns them into exit 134.
    match
        pendingApplied
        |> Result.bind (fun () -> Config.validateShareOnDisk settings)
        |> Result.bind (fun () -> Config.validateStartup settings)
        // the store is made ready here, for the same reason: a file that cannot be migrated or
        // seeded is a refused start with a message and an exit code, not a crash while hosting
        |> Result.bind (fun startup ->
            Config.store settings
            |> Result.bind (Adapters.prepareStore (not settings.IsProd))
            |> Result.map (fun () -> startup)
        )
        // With a share, the localization is read once here; a change on the share takes effect after a restart.
        |> Result.bind (fun startup ->
            match settings.Share with
            | None -> Ok(startup, None)
            | Some share ->
                share
                |> Config.localizationFileIn
                |> Config.readLocalization
                |> Result.map (fun rows -> startup, Some rows)
        )
    with
    | Error msg ->
        writeErrorMessage msg
        1
    | Ok(startup, localization) ->
        // a degraded but permitted configuration is written once, before hosting
        startup.Warnings |> List.iter writeWarningMessage

        // The uploaded workbook at the last load, which tells the settings page whether a reload is needed.
        let loadedRules = ref None

        // Looks for an uploaded workbook at every load, so a reload uses a new upload. The upload is noted before the
        // workbook is read, so an upload during the load waits for the next reload.
        let rulesSource () =
            loadedRules.Value <-
                ResourceUpload.FileKind.Rules
                |> ResourceUpload.tryFindIn uploadDir
                |> Option.bind ResourceUpload.tryStoredFile

            startup.Rules |> FilePath.uploadedRulesIn uploadDir

        Host.resourceProvider rulesSource
        |> Host.build uploadDir settings localization (fun () -> loadedRules.Value)
        |> run

        0
