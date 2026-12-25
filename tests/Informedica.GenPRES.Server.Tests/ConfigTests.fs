module Informedica.GenPRES.Server.Tests.ConfigTests

open Expecto
open Expecto.Flip
open System.IO
open Server
open ServerApi
open Informedica.Utils.Lib
open Informedica.ZIndex.Lib
open Informedica.DataServices.Lib

type Environment = System.Environment
type Engine = ServerApi.SqlSchema.Engine


let loopback = [| System.Net.IPAddress.Loopback; System.Net.IPAddress.IPv6Loopback |]


let trustedProxiesTests =
    testList
        "parseTrustedProxies"
        [
            test "unset falls back to the loopback pair" {
                None |> Config.parseTrustedProxies |> Expect.equal "loopback pair" loopback
            }

            test "whitespace only falls back to the loopback pair" {
                Some "   "
                |> Config.parseTrustedProxies
                |> Expect.equal "loopback pair" loopback
            }

            test "keeps the parseable entries and drops the rest" {
                let exp =
                    [|
                        System.Net.IPAddress.Parse "10.0.0.5"
                        System.Net.IPAddress.Parse "10.0.0.6"
                    |]

                Some "10.0.0.5, bad, 10.0.0.6"
                |> Config.parseTrustedProxies
                |> Expect.equal "two addresses" exp
            }
        ]


let passwordTests =
    let sixteen = String.replicate 16 "x"
    let fifteen = String.replicate 15 "x"

    testList
        "validateProductionPassword"
        [
            test "demo mode accepts no password, nothing to say" {
                Config.validateProductionPassword false None |> Expect.equal "Ok None" (Ok None)
            }

            test "production without a password starts with a warning naming the setting and what is disabled" {
                match Config.validateProductionPassword true None with
                | Ok(Some warning) ->
                    warning |> Expect.stringContains "names the setting" "GENPRES_PASSWORD"
                    warning |> Expect.stringContains "names the cause" "not set"
                    warning |> Expect.stringContains "names the effect" "admin operations disabled"
                | other -> failtest $"expected Ok (Some warning), got {other}"
            }

            test "production with a blank password is the same as none" {
                Config.validateProductionPassword true (Some "  ")
                |> Expect.equal "same warning" (Config.validateProductionPassword true None)
            }

            test "production with 15 characters is refused" {
                match Config.validateProductionPassword true (Some fifteen) with
                | Error msg -> msg |> Expect.stringContains "names the minimum" "16"
                | other -> failtest $"expected Error, got {other}"
            }

            test "production with 16 characters is accepted, nothing to say" {
                Config.validateProductionPassword true (Some sixteen)
                |> Expect.equal "Ok None" (Ok None)
            }
        ]


/// A start-up with nothing to warn about.
let startup urlId : Config.Startup =
    {
        Rules = Workbook.Source.UrlId urlId
        Warnings = []
    }


let validateStartupTests =
    let settings (m: Map<string, string>) = Config.fromEnv (fun key -> m |> Map.tryFind key)

    let sixteen = String.replicate 16 "x"

    testList
        "validateStartup"
        [
            test "demo with a url id starts without warnings" {
                Map [ ("GENPRES_URL_ID", "sheet-id") ]
                |> settings
                |> Config.validateStartup
                |> Expect.equal "Ok with the url id" (Ok(startup "sheet-id"))
            }

            test "demo without a url id is refused" {
                match Map.empty |> settings |> Config.validateStartup with
                | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_URL_ID"
                | Ok _ -> failtest "expected Error"
            }

            test "production without a password starts with one warning and the url id" {
                match
                    Map [ "GENPRES_PROD", "1"; "GENPRES_URL_ID", "sheet-id" ]
                    |> settings
                    |> Config.validateStartup
                with
                | Ok s ->
                    s.Rules |> Expect.equal "url id" (Workbook.Source.UrlId "sheet-id")
                    s.Warnings |> List.length |> Expect.equal "one warning" 1

                    s.Warnings.Head
                    |> Expect.stringContains "the password warning" "admin operations disabled"
                | Error msg -> failtest $"expected Ok, got Error {msg}"
            }

            test "the password warning does not mask a missing url id" {
                match Map [ ("GENPRES_PROD", "1") ] |> settings |> Config.validateStartup with
                | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_URL_ID"
                | Ok _ -> failtest "expected Error"
            }

            test "production with a short password is refused before the url id is checked" {
                match
                    Map [ "GENPRES_PROD", "1"; "GENPRES_PASSWORD", "short" ]
                    |> settings
                    |> Config.validateStartup
                with
                | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_PASSWORD"
                | Ok _ -> failtest "expected Error"
            }

            test "demo with the session store set starts without warnings" {
                Map
                    [
                        "GENPRES_URL_ID", "sheet-id"
                        "GENPRES_DB_CONNECTION", "Data Source=data/db/genpres.db"
                    ]
                |> settings
                |> Config.validateStartup
                |> Expect.equal "Ok with the url id" (Ok(startup "sheet-id"))
            }

            test "production with a SQLite session store is refused, naming the engine setting" {
                for engine in [ None; Some "sqlite" ] do
                    match
                        Map
                            [
                                "GENPRES_PROD", "1"
                                "GENPRES_PASSWORD", sixteen
                                "GENPRES_URL_ID", "sheet-id"
                                "GENPRES_DB_CONNECTION", "Data Source=data/db/genpres.db"
                                match engine with
                                | Some e -> "GENPRES_DB_ENGINE", e
                                | None -> ()
                            ]
                        |> settings
                        |> Config.validateStartup
                    with
                    | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_DB_ENGINE"
                    | Ok _ -> failtest $"expected Error with the engine %A{engine}"
            }

            test "production with a PostgreSQL session store starts without warnings" {
                Map
                    [
                        "GENPRES_PROD", "1"
                        "GENPRES_PASSWORD", sixteen
                        "GENPRES_URL_ID", "sheet-id"
                        "GENPRES_DB_ENGINE", "postgres"
                        "GENPRES_DB_CONNECTION", "Host=db;Database=genpres;Username=genpres"
                    ]
                |> settings
                |> Config.validateStartup
                |> Expect.equal "Ok with the url id" (Ok(startup "sheet-id"))
            }

            test "an unknown engine is refused, naming the setting, with or without a connection string" {
                for connection in [ Some "Data Source=data/db/genpres.db"; None ] do
                    match
                        Map
                            [
                                "GENPRES_URL_ID", "sheet-id"
                                "GENPRES_DB_ENGINE", "mysql"
                                match connection with
                                | Some cs -> "GENPRES_DB_CONNECTION", cs
                                | None -> ()
                            ]
                        |> settings
                        |> Config.validateStartup
                    with
                    | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_DB_ENGINE"
                    | Ok _ -> failtest $"expected Error with the connection %A{connection}"
            }

            test "GENPRES_DB_ENGINE accepts sqlite and postgres only, SQLite when unset or blank" {
                [ Some "sqlite"; Some " Postgres "; Some "mysql"; Some "  "; None ]
                |> List.map Config.parseDbEngine
                |> Expect.equal
                    "parsed"
                    [
                        Ok Engine.Sqlite
                        Ok Engine.Postgres
                        Error "GENPRES_DB_ENGINE is 'mysql'; use sqlite or postgres, or leave it unset for sqlite"
                        Ok Engine.Sqlite
                        Ok Engine.Sqlite
                    ]
            }

            test "the store is the engine and the connection string, SQLite when the engine is unset" {
                Map [ ("GENPRES_DB_CONNECTION", "Data Source=x.db") ]
                |> settings
                |> Config.store
                |> Result.map (Option.map _.Engine)
                |> Expect.equal "SQLite" (Ok(Some Engine.Sqlite))

                Map [ ("GENPRES_DB_ENGINE", "postgres") ]
                |> settings
                |> Config.store
                |> Expect.equal "no connection string, no store" (Ok None)
            }

            test "production with a valid password and a url id starts without warnings" {
                Map
                    [
                        "GENPRES_PROD", "1"
                        "GENPRES_PASSWORD", sixteen
                        "GENPRES_URL_ID", "sheet-id"
                    ]
                |> settings
                |> Config.validateStartup
                |> Expect.equal "Ok with the url id" (Ok(startup "sheet-id"))
            }
        ]


let redactionTests =
    testList
        "banner redaction"
        [
            test "urlId unset" { None |> Config.redactUrlId |> Expect.equal "NOT SET" "NOT SET" }

            test "urlId of five characters or fewer is fully redacted" {
                Some "abcde" |> Config.redactUrlId |> Expect.equal "redacted" "***<redacted>"
            }

            test "urlId keeps only the last five characters" {
                Some "1234567890" |> Config.redactUrlId |> Expect.equal "last five" "***67890"
            }

            test "password unset" {
                None
                |> Config.displayPassword
                |> Expect.equal "not set" "NOT SET (admin operations disabled)"
            }

            test "password set is never shown" { Some "secret" |> Config.displayPassword |> Expect.equal "stars" "***" }
        ]


let fromEnvTests =
    let getEnv (m: Map<string, string>) key = m |> Map.tryFind key

    testList
        "fromEnv"
        [
            test "defaults when nothing is set" {
                let s = Config.fromEnv (getEnv Map.empty)
                s.Port |> Expect.equal "port" 8085us
                s.IsProd |> Expect.isFalse "not prod"
                s.UrlId |> Expect.isNone "no url id"
                s.Password |> Expect.isNone "no password"
                s.TrustedProxies |> Expect.equal "loopback" loopback
                s.Log |> Expect.equal "log" "0"
                s.Debug |> Expect.equal "debug" "0"
                s.Lang |> Expect.isNone "no language"
                s.DbConnection |> Expect.isNone "no session store"
            }

            test "reads every setting" {
                let env =
                    Map
                        [
                            "SERVER_PORT", "9000"
                            "GENPRES_PROD", "1"
                            "GENPRES_URL_ID", "sheet-id"
                            "GENPRES_PASSWORD", "pw"
                            "GENPRES_TRUSTED_PROXIES", "10.0.0.5"
                            "GENPRES_LOG", "d"
                            "GENPRES_DEBUG", "1"
                            "GENPRES_LANG", "en"
                            "GENPRES_DB_CONNECTION", "Data Source=data/db/genpres.db"
                        ]

                let s = Config.fromEnv (getEnv env)
                s.Port |> Expect.equal "port" 9000us
                s.IsProd |> Expect.isTrue "prod"
                s.UrlId |> Expect.equal "url id" (Some "sheet-id")
                s.Password |> Expect.equal "password" (Some "pw")

                s.TrustedProxies
                |> Expect.equal "proxy" [| System.Net.IPAddress.Parse "10.0.0.5" |]

                s.Log |> Expect.equal "log" "d"
                s.Debug |> Expect.equal "debug" "1"
                s.Lang |> Expect.equal "language" (Some "en")

                s.DbConnection
                |> Expect.equal "session store" (Some "Data Source=data/db/genpres.db")
            }

            test "blank secrets are treated as unset" {
                let env = Map [ "GENPRES_URL_ID", " "; "GENPRES_PASSWORD", "" ]
                let s = Config.fromEnv (getEnv env)
                s.UrlId |> Expect.isNone "blank url id"
                s.Password |> Expect.isNone "blank password"
            }

            test "a blank session store is unset" {
                let s = Config.fromEnv (getEnv (Map [ ("GENPRES_DB_CONNECTION", " ") ]))
                s.DbConnection |> Expect.isNone "blank connection string"
            }

            test "the session store engine is read, blank as unset" {
                (Config.fromEnv (getEnv (Map [ ("GENPRES_DB_ENGINE", "postgres") ]))).DbEngine
                |> Expect.equal "read" (Some "postgres")

                (Config.fromEnv (getEnv (Map [ ("GENPRES_DB_ENGINE", " ") ]))).DbEngine
                |> Expect.isNone "blank engine"
            }

            test "a blank language is unset" {
                let s = Config.fromEnv (getEnv (Map [ ("GENPRES_LANG", "  ") ]))
                s.Lang |> Expect.isNone "blank language"
            }
        ]


let languageTests =
    let settings (m: Map<string, string>) = Config.fromEnv (fun key -> m |> Map.tryFind key)

    testList
        "GENPRES_LANG"
        [
            test "unset is Dutch, the client's default until now" {
                Map.empty
                |> settings
                |> Config.language
                |> Expect.equal "default" (Ok Informedica.GenPRES.Shared.Localization.Dutch)
            }

            testList
                "accepted spellings: an ISO 639-1 code, any case"
                [
                    for raw, lang in
                        [
                            "en", Informedica.GenPRES.Shared.Localization.English
                            "NL", Informedica.GenPRES.Shared.Localization.Dutch
                            " fr ", Informedica.GenPRES.Shared.Localization.French
                            "de", Informedica.GenPRES.Shared.Localization.German
                            "es", Informedica.GenPRES.Shared.Localization.Spanish
                            "it", Informedica.GenPRES.Shared.Localization.Italian
                        ] do
                        test $"'{raw}'" {
                            Map [ ("GENPRES_LANG", raw) ]
                            |> settings
                            |> Config.language
                            |> Expect.equal raw (Ok lang)
                        }
                ]

            test "a value that is not a language refuses the start, naming the setting and the value" {
                match
                    Map [ "GENPRES_LANG", "klingon"; "GENPRES_URL_ID", "sheet-id" ]
                    |> settings
                    |> Config.validateStartup
                with
                | Error msg ->
                    msg |> Expect.stringContains "setting" "GENPRES_LANG"
                    msg |> Expect.stringContains "value" "klingon"
                    msg |> Expect.stringContains "accepted values" "nl"
                | Ok _ -> failtest "expected Error"
            }

            test "the language is checked after the password and before the url id" {
                match
                    Map [ "GENPRES_PROD", "1"; "GENPRES_PASSWORD", "short"; "GENPRES_LANG", "klingon" ]
                    |> settings
                    |> Config.validateStartup
                with
                | Error msg -> msg |> Expect.stringContains "password first" "GENPRES_PASSWORD"
                | Ok _ -> failtest "expected Error"

                // a missing password is a warning, so it does not mask the language error
                match
                    Map [ "GENPRES_PROD", "1"; "GENPRES_LANG", "klingon" ]
                    |> settings
                    |> Config.validateStartup
                with
                | Error msg -> msg |> Expect.stringContains "language after the warning" "GENPRES_LANG"
                | Ok _ -> failtest "expected Error"

                match Map [ ("GENPRES_LANG", "klingon") ] |> settings |> Config.validateStartup with
                | Error msg -> msg |> Expect.stringContains "language before the url id" "GENPRES_LANG"
                | Ok _ -> failtest "expected Error"
            }

            test "a valid language starts with the url id" {
                Map [ "GENPRES_LANG", "en"; "GENPRES_URL_ID", "sheet-id" ]
                |> settings
                |> Config.validateStartup
                |> Expect.equal "Ok with the url id" (Ok(startup "sheet-id"))
            }

            test "toServerSettings carries the language, the demo flag, the departments and the locations" {
                Config.toServerSettings (Map [ ("GENPRES_LANG", "en") ] |> settings) [||] [| "AMC"; "UMCU" |]
                |> Expect.equal
                    "demo, English"
                    {
                        Informedica.GenPRES.Shared.Api.ServerSettings.Language =
                            Informedica.GenPRES.Shared.Localization.English
                        IsDemo = true
                        Departments = [| None |]
                        Locations = [| "AMC"; "UMCU" |]
                        DefaultLocation = Some "UMCU"
                        Help = Map.empty
                    }

                Config.toServerSettings (Map [ ("GENPRES_PROD", "1") ] |> settings) [||] [||]
                |> Expect.equal
                    "production, Dutch"
                    {
                        Informedica.GenPRES.Shared.Api.ServerSettings.Language =
                            Informedica.GenPRES.Shared.Localization.Dutch
                        IsDemo = false
                        Departments = [| None |]
                        Locations = [||]
                        DefaultLocation = None
                        Help = Map.empty
                    }
            }

            test "toServerSettings offers no department first, then the departments in the order given" {
                [
                    [||], [| None |]
                    [| "NEO" |], [| None; Some "NEO" |]
                    [| "ICC"; "ICK"; "NEO" |], [| None; Some "ICC"; Some "ICK"; Some "NEO" |]
                ]
                |> List.iter (fun (departments, expected) ->
                    Config.toServerSettings (Map.empty |> settings) departments [||]
                    |> _.Departments
                    |> Expect.equal "no department, then the departments" expected
                )
            }

            test "the banner shows the derived language, or flags the raw value" {
                Map [ ("GENPRES_LANG", "EN") ]
                |> settings
                |> Config.displayLanguage
                |> Expect.equal "derived" "en (English)"

                Map [ ("GENPRES_LANG", "klingon") ]
                |> settings
                |> Config.displayLanguage
                |> Expect.equal "flagged" "klingon (NOT A LANGUAGE)"
            }
        ]


let sessionIdleTests =
    let settings (m: Map<string, string>) = Config.fromEnv (fun key -> m |> Map.tryFind key)

    testList
        "GENPRES_SESSION_IDLE_MINUTES"
        [
            for raw, expected in
                [
                    None, Ok(System.TimeSpan.FromHours 1.0)
                    Some "", Ok(System.TimeSpan.FromHours 1.0)
                    Some "   ", Ok(System.TimeSpan.FromHours 1.0)
                    Some "30", Ok(System.TimeSpan.FromMinutes 30.0)
                    Some " 90 ", Ok(System.TimeSpan.FromMinutes 90.0)
                ] do
                test $"%A{raw} is %A{expected}" {
                    raw |> Config.parseSessionIdle |> Expect.equal "the lifetime" expected
                }

            for raw in [ "0"; "-5"; "1.5"; "an hour"; "60m" ] do
                test $"'%s{raw}' is refused" {
                    Some raw
                    |> Config.parseSessionIdle
                    |> Expect.isError "not a positive whole number of minutes"
                }

            test "fromEnv reads it, blank as unset" {
                (Map [ ("GENPRES_SESSION_IDLE_MINUTES", "45") ] |> settings).SessionIdle
                |> Expect.equal "raw" (Some "45")

                (Map [ ("GENPRES_SESSION_IDLE_MINUTES", " ") ] |> settings).SessionIdle
                |> Expect.isNone "blank"
            }

            test "a lifetime that does not parse refuses the start, naming the setting" {
                match
                    Map [ "GENPRES_URL_ID", "sheet-id"; "GENPRES_SESSION_IDLE_MINUTES", "an hour" ]
                    |> settings
                    |> Config.validateStartup
                with
                | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_SESSION_IDLE_MINUTES"
                | Ok _ -> failtest "expected a refused start"
            }
        ]


let timeZoneTests =
    let settings (m: Map<string, string>) = Config.fromEnv (fun key -> m |> Map.tryFind key)

    testList
        "GENPRES_TIME_ZONE"
        [
            for raw in [ None; Some ""; Some "   " ] do
                test $"%A{raw} is Europe/Amsterdam" {
                    raw
                    |> Config.parseTimeZone
                    |> Result.map _.Id
                    |> Expect.equal "the default" (Ok "Europe/Amsterdam")
                }

            test "a known id is taken, trimmed" {
                Some " UTC "
                |> Config.parseTimeZone
                |> Result.map _.Id
                |> Expect.equal "UTC" (Ok "UTC")
            }

            test "fromEnv reads it, blank as unset" {
                (Map [ ("GENPRES_TIME_ZONE", "Europe/London") ] |> settings).TimeZone
                |> Expect.equal "raw" (Some "Europe/London")

                (Map [ ("GENPRES_TIME_ZONE", " ") ] |> settings).TimeZone
                |> Expect.isNone "blank"
            }

            test "a zone the system does not know refuses the start, naming the setting and the value" {
                match
                    Map [ "GENPRES_URL_ID", "sheet-id"; "GENPRES_TIME_ZONE", "Mars/Olympus" ]
                    |> settings
                    |> Config.validateStartup
                with
                | Error msg ->
                    msg |> Expect.stringContains "names the setting" "GENPRES_TIME_ZONE"
                    msg |> Expect.stringContains "names the value" "Mars/Olympus"
                | Ok _ -> failtest "expected a refused start"
            }
        ]


let locationTests =
    let settings (m: Map<string, string>) = Config.fromEnv (fun key -> m |> Map.tryFind key)

    testList
        "GENPRES_LOCATION"
        [
            test "fromEnv reads it, blank as unset" {
                (Map [ ("GENPRES_LOCATION", "AMC") ] |> settings).Location
                |> Expect.equal "raw" (Some "AMC")

                (Map [ ("GENPRES_LOCATION", " ") ] |> settings).Location
                |> Expect.isNone "blank"
            }

            test "the setting is the default location, in production and outside it" {
                Map [ "GENPRES_PROD", "1"; "GENPRES_LOCATION", "AMC" ]
                |> settings
                |> Config.defaultLocation
                |> Expect.equal "production" (Some "AMC")

                Map [ ("GENPRES_LOCATION", "AMC") ]
                |> settings
                |> Config.defaultLocation
                |> Expect.equal "demo" (Some "AMC")
            }

            test "without the setting, production has no default location" {
                Map [ ("GENPRES_PROD", "1") ]
                |> settings
                |> Config.defaultLocation
                |> Expect.isNone "none"
            }

            test "without the setting, the default location outside production is UMCU" {
                Map.empty
                |> settings
                |> Config.defaultLocation
                |> Expect.equal "UMCU" (Some "UMCU")
            }
        ]


let productionDebugTests =
    let settings (m: Map<string, string>) = Config.fromEnv (fun key -> m |> Map.tryFind key)

    let sixteen = String.replicate 16 "x"

    testList
        "validateProductionDebug"
        [
            testList
                "demo accepts every level and debug mode"
                [
                    for log in [ "0"; "d"; "i"; "w"; "e" ] do
                        for debug in [ "0"; "1" ] do
                            test $"GENPRES_LOG=%s{log}, GENPRES_DEBUG=%s{debug}" {
                                Config.validateProductionDebug false log debug |> Expect.equal "Ok" (Ok())
                            }
                ]

            testList
                "production accepts the levels that keep the calculation record"
                [
                    for log in [ "0"; "i"; "w"; "e" ] do
                        test $"GENPRES_LOG=%s{log}" {
                            Config.validateProductionDebug true log "0" |> Expect.equal "Ok" (Ok())
                        }
                ]

            testList
                "production refuses debug logging, whatever the case or the spaces"
                [
                    for log in [ "d"; "D"; " d " ] do
                        test $"GENPRES_LOG='%s{log}'" {
                            match Config.validateProductionDebug true log "0" with
                            | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_LOG=d"
                            | Ok() -> failtest "expected Error"
                        }
                ]

            test "production refuses debug mode" {
                match Config.validateProductionDebug true "i" "1" with
                | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_DEBUG=1"
                | Ok() -> failtest "expected Error"
            }

            test "the start-up refuses production with debug logging, before anything else is checked" {
                match
                    Map
                        [
                            "GENPRES_PROD", "1"
                            "GENPRES_URL_ID", "sheet-id"
                            "GENPRES_PASSWORD", sixteen
                            "GENPRES_LOG", "d"
                        ]
                    |> settings
                    |> Config.validateStartup
                with
                | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_LOG=d"
                | Ok _ -> failtest "expected Error"
            }

            test "the start-up accepts production with info logging and debug mode off" {
                Map
                    [
                        "GENPRES_PROD", "1"
                        "GENPRES_URL_ID", "sheet-id"
                        "GENPRES_PASSWORD", sixteen
                        "GENPRES_LOG", "i"
                        "GENPRES_DEBUG", "0"
                    ]
                |> settings
                |> Config.validateStartup
                |> Expect.equal "Ok with the url id" (Ok(startup "sheet-id"))
            }
        ]


let helpTests =
    let settings (m: Map<string, string>) = Config.fromEnv (fun key -> m |> Map.tryFind key)

    let json =
        """{
            "UMCU": {
                "pharmacy": "Apotheek UMCU",
                "malfunction": "Servicedesk · 1234",
                "tourUrl": "https://example.org/tour",
                "prescribing": "  ",
                "ehr": 42
            },
            "AMC": {}
        }"""

    testList
        "help settings"
        [
            test "parseHelp reads the help settings per location" {
                let help = json |> Config.parseHelp |> Result.defaultWith failtest
                let umcu = help |> Map.find "UMCU"

                help |> Map.keys |> List.ofSeq |> Expect.equal "two locations" [ "AMC"; "UMCU" ]
                umcu.Pharmacy |> Expect.equal "the pharmacy" (Some "Apotheek UMCU")
                umcu.MalfunctionContact
                |> Expect.equal "the malfunction contact" (Some "Servicedesk · 1234")
                umcu.TourUrl |> Expect.equal "the tour link" (Some "https://example.org/tour")
                umcu.PrescribingContact |> Expect.isNone "a blank field is None"
                umcu.Ehr |> Expect.isNone "a field that is not a string is None"
                umcu.FeedbackUrl |> Expect.isNone "an absent field is None"
                (help |> Map.find "AMC").Pharmacy
                |> Expect.isNone "an empty location has no settings"
            }

            test "parseHelp returns an error for text that is not an object of objects" {
                [ "not json"; "[]"; """{ "UMCU": "Apotheek" }""" ]
                |> List.iter (fun text -> text |> Config.parseHelp |> Expect.isError $"error for %s{text}")
            }

            test "readHelp gives no help settings for a missing file" {
                Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
                |> Config.readHelp
                |> Expect.equal "empty" (Ok Map.empty)
            }

            test "readHelp returns an error for a file that cannot be read" {
                let path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
                File.WriteAllText(path, "{}")

                try
                    // a second reader is refused while the file is open without sharing
                    use _ = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
                    path |> Config.readHelp |> Expect.isError "the file is locked"
                finally
                    File.Delete path
            }

            test "the help settings reach the server settings" {
                let help = json |> Config.parseHelp |> Result.defaultWith failtest

                Config.toServerSettings { settings Map.empty with Help = help } [||] [||]
                |> _.Help
                |> Expect.equal "the same help settings" help
            }

            test "the banner names the locations with help settings, or none" {
                json
                |> Config.parseHelp
                |> Result.map Config.helpSettingsText
                |> Expect.equal "two locations" (Ok "AMC, UMCU")

                Map.empty
                |> Config.helpSettingsText
                |> Expect.equal "none" "none (the help page shows placeholders)"
            }
        ]


let bannerTests =
    let settings =
        { Config.fromEnv (fun _ -> None) with
            Log = ""
            Debug = ""
        }

    let systemInfo =
        [
            "Machine", "test-machine"
            "CPU cores", "16"
            "Memory, managed heap", "188.08 KB"
        ]

    let bannerLines () =
        settings
        |> Config.banner systemInfo []
        |> _.Split(Environment.NewLine)
        |> List.ofArray

    testList
        "banner"
        [
            test "nameValueLines pads the names to the width" {
                [ ("a", "1"); ("bcd", "2") ]
                |> Config.nameValueLines 3
                |> Expect.equal "the lines" [ "    a    1"; "    bcd  2" ]
            }

            test "starts with the heading" {
                settings
                |> Config.banner systemInfo []
                |> Expect.stringStarts "the heading" "GenPRES start-up"
            }

            test "aligns the values of all groups in one column" {
                let lines = bannerLines ()

                let valueStart (value: string) =
                    lines
                    |> List.pick (fun l ->
                        match l.IndexOf value with
                        | -1 -> None
                        | i -> Some i
                    )

                [ "NOT SET"; "unset (an hour)"; "test-machine"; "188.08 KB" ]
                |> List.map valueStart
                |> List.distinct
                |> List.length
                |> Expect.equal "one column" 1
            }

            test "names the uploaded files in use, or none" {
                let uploads names =
                    settings
                    |> Config.banner [] names
                    |> _.Split(Environment.NewLine)
                    |> Array.find _.Contains("uploaded files")

                uploads [] |> Expect.stringEnds "no uploads" "  none"

                uploads [ "rules.xlsx"; "help.json" ]
                |> Expect.stringEnds "the names" "  rules.xlsx, help.json"
            }

            test "shows a blank GENPRES_LOG as unset" {
                bannerLines ()
                |> List.find _.Contains("GENPRES_LOG")
                |> Expect.stringEnds "unset" "unset"
            }
        ]


let bannerVariableTests =
    let banner vars =
        Config.fromEnv (fun key -> vars |> Map.tryFind key) |> Config.banner [] []

    // the value the banner shows for a variable; fails when the variable does not have exactly one line
    let valueOf (name: string) (text: string) =
        text.Split Environment.NewLine
        |> Array.map _.Trim()
        |> Array.filter _.StartsWith($"%s{name} ")
        |> Array.exactlyOne
        |> _.Substring(name.Length).Trim()

    let secrets =
        [
            "GENPRES_PATIENT_DATA_CONNECTION"
            "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION"
            "GENPRES_CLIENT_SECRET"
        ]

    testList
        "banner variables"
        [
            for name, expected in
                [
                    "GENPRES_ROOT", "unset (from .env, data/zindex or the current directory)"
                    "SERVER_PORT", "8085"
                    "GENPRES_TRUSTED_PROXIES", "127.0.0.1, ::1"
                    "GENPRES_DB_ENGINE", "unset (sqlite)"
                    "GENPRES_PATIENT_DATA_CONNECTION", "unset"
                    "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION", "unset"
                    "GENPRES_TENANT_ID", "unset"
                    "GENPRES_CLIENT_ID", "unset"
                    "GENPRES_CLIENT_SECRET", "unset"
                    "GENPRES_REDIRECT_URI", "unset"
                    "GENPRES_LOGIN_CLAIM", "unset (preferred_username)"
                ] do
                test $"shows %s{name} when it is not set" {
                    Map.empty |> banner |> valueOf name |> Expect.equal name expected
                }

            for name, value in
                [
                    "GENPRES_ROOT", "/app"
                    "SERVER_PORT", "9090"
                    "GENPRES_TRUSTED_PROXIES", "10.0.0.5, 10.0.0.6"
                    "GENPRES_DB_ENGINE", "postgres"
                    "GENPRES_TENANT_ID", "the-tenant"
                    "GENPRES_CLIENT_ID", "the-client"
                    "GENPRES_REDIRECT_URI", "https://genpres.example/callback"
                    "GENPRES_LOGIN_CLAIM", "upn"
                ] do
                test $"shows the value of %s{name}" {
                    Map.empty
                    |> Map.add name value
                    |> banner
                    |> valueOf name
                    |> Expect.equal name value
                }

            for name in secrets do
                test $"shows that %s{name} is set and never the value" {
                    let text = Map.empty |> Map.add name "the-secret" |> banner
                    text |> valueOf name |> Expect.equal name "set"
                    text.Contains "the-secret" |> Expect.isFalse "never the value"
                }

            for name in secrets do
                test $"shows a blank %s{name} as unset" {
                    Map.empty
                    |> Map.add name " "
                    |> banner
                    |> valueOf name
                    |> Expect.equal name "unset"
                }

            test "shows the groups in order" {
                Map.empty
                |> banner
                |> _.Split(Environment.NewLine)
                |> List.ofArray
                |> List.filter (fun line -> line.StartsWith "  " && line.StartsWith "   " |> not)
                |> List.map _.Trim()
                |> Expect.equal
                    "the groups"
                    [
                        "Server"
                        "Logging"
                        "Data files and rules"
                        "Hospital"
                        "Session store"
                        "Patient data and users"
                        "Identity provider"
                        "System"
                    ]
            }

            test "shows none when no trusted proxy is a valid address" {
                Map.empty
                |> Map.add "GENPRES_TRUSTED_PROXIES" "bad"
                |> banner
                |> valueOf "GENPRES_TRUSTED_PROXIES"
                |> Expect.equal "no proxy" "none"
            }
        ]


let shareTests =
    let settings (m: Map<string, string>) = Config.fromEnv (fun key -> m |> Map.tryFind key)

    let share = Path.Combine("mnt", "share")

    let demoShare = Map [ (FilePath.GENPRES_SHARE, share) ] |> settings

    let required = Config.requiredShareFiles false share |> Set.ofList

    let rulesOnShare: Config.Startup =
        {
            Rules = Workbook.Source.Path(Path.Combine(share, "rules", "rules.xlsx"))
            Warnings = []
        }

    testList
        "share"
        [
            test "fromEnv reads GENPRES_SHARE and treats a blank value as unset" {
                demoShare.Share |> Expect.equal "the share" (Some share)

                (Map [ (FilePath.GENPRES_SHARE, "  ") ] |> settings).Share
                |> Expect.isNone "blank is unset"
            }

            test "a demo share needs the rules workbook, the localization and the four demo cache files" {
                Config.requiredShareFiles false share
                |> Expect.equal
                    "the files"
                    [
                        Path.Combine(share, "rules", "rules.xlsx")
                        Path.Combine(share, "localization", "localization.tsv")
                        Path.Combine(share, "cache", "product.demo")
                        Path.Combine(share, "cache", "substance.demo")
                        Path.Combine(share, "cache", "rule.demo")
                        Path.Combine(share, "cache", "group.demo")
                    ]
            }

            test "a production share needs the production cache files" {
                Config.requiredShareFiles true share
                |> List.filter (fun f -> f.Contains "cache")
                |> List.forall (fun f -> f.EndsWith ".cache")
                |> Expect.isTrue "only .cache files"
            }

            test "without a share there is nothing to check" {
                Map.empty
                |> settings
                |> Config.validateShare (fun _ -> false) (fun _ -> false)
                |> Expect.equal "Ok" (Ok())
            }

            test "a share that is not a directory refuses the start" {
                match demoShare |> Config.validateShare (fun _ -> false) (fun _ -> true) with
                | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_SHARE"
                | Ok() -> failtest "expected Error"
            }

            test "a share that misses a required file or cannot read it refuses the start and names the file" {
                let missing = Path.Combine(share, "rules", "rules.xlsx")

                match demoShare |> Config.validateShare (fun _ -> true) (fun f -> f <> missing) with
                | Error msg -> msg |> Expect.stringContains "names the file" missing
                | Ok() -> failtest "expected Error"
            }

            test "a share with every required file starts" {
                demoShare
                |> Config.validateShare (fun _ -> true) (fun f -> required |> Set.contains f)
                |> Expect.equal "Ok" (Ok())
            }

            test "with a share the rules come from the workbook on the share and GENPRES_URL_ID is ignored" {
                Map [ FilePath.GENPRES_SHARE, share; "GENPRES_URL_ID", "sheet-id" ]
                |> settings
                |> Config.validateStartup
                |> Expect.equal "the workbook" (Ok rulesOnShare)
            }

            test "with a share GENPRES_URL_ID is not needed" {
                demoShare
                |> Config.validateStartup
                |> Expect.equal "the workbook" (Ok rulesOnShare)
            }

            test "the banner shows the share and that GENPRES_URL_ID is ignored" {
                let lines = demoShare |> Config.banner [] []

                lines |> Expect.stringContains "the share" share
                lines |> Expect.stringContains "url id ignored" "ignored (GENPRES_SHARE is set)"
            }
        ]


let localizationTests =
    testList
        "parseLocalization"
        [
            test "splits the lines on tabs, the header first, and leaves out empty lines" {
                "Term\tEnglish\tDutch\r\nHello\tHello\tHallo\n\n"
                |> Config.parseLocalization
                |> Expect.equal "the rows" [| [| "Term"; "English"; "Dutch" |]; [| "Hello"; "Hello"; "Hallo" |] |]
            }

            test "the localization file of the repository has a header and a row per term" {
                let rows =
                    Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "data", "localization", "localization.tsv")
                    |> Config.readLocalization
                    |> Result.defaultWith failtest

                rows[0][0] |> Expect.equal "the header" "Term"
                rows |> Array.length > 1 |> Expect.isTrue "a row per term"
            }

            test "a missing localization file is an error" {
                Path.Combine(Path.GetTempPath(), "no-such-dir", "localization.tsv")
                |> Config.readLocalization
                |> Expect.isError "an error"
            }
        ]


let patientDataTests =
    let settings m =
        let env = m |> Map.add "GENPRES_URL_ID" "sheet-id"
        Config.fromEnv (fun key -> env |> Map.tryFind key)

    let mappingFile =
        Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "data")
        |> Config.patientDataFileIn

    let withMapping (s: Config.Settings) =
        { s with PatientDataMapping = Some(Config.readPatientDataMapping mappingFile) }

    let refusedNaming name s =
        match s |> Config.validateStartup with
        | Error msg -> msg |> Expect.stringContains "names the setting" name
        | Ok _ -> failtest "expected a refused start"

    testList
        "GENPRES_PATIENT_DATA"
        [
            test "unset reads the stub EHR patients" {
                Map.empty
                |> settings
                |> Config.patientData
                |> Expect.equal "no source" (Ok None)
            }

            test "fromEnv reads the keys, blank as unset" {
                let s =
                    Map
                        [
                            "GENPRES_PATIENT_DATA", "mv6"
                            "GENPRES_PATIENT_DATA_CONNECTION", "prod"
                            "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION", "arch"
                        ]
                    |> settings

                s.PatientData |> Expect.equal "the source" (Some "mv6")
                s.PatientDataConnection |> Expect.equal "the connection" (Some "prod")
                s.PatientDataArchiveConnection |> Expect.equal "the archive" (Some "arch")
                s.PatientDataMapping |> Expect.isNone "the mapping is read by main"

                let blank =
                    Map
                        [
                            "GENPRES_PATIENT_DATA", " "
                            "GENPRES_PATIENT_DATA_CONNECTION", " "
                            "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION", " "
                        ]
                    |> settings

                blank.PatientData |> Expect.isNone "blank source"
                blank.PatientDataConnection |> Expect.isNone "blank connection"
                blank.PatientDataArchiveConnection |> Expect.isNone "blank archive"
            }

            test "mv6 reads both databases, in any case" {
                Map
                    [
                        "GENPRES_PATIENT_DATA", " MV6 "
                        "GENPRES_PATIENT_DATA_CONNECTION", "prod"
                        "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION", "arch"
                    ]
                |> settings
                |> Config.patientDataSource
                |> Expect.equal "mv6" (Ok(Some(PatientDataSource.Mv6("prod", "arch"))))
            }

            test "mv6 without the archive connection refuses the start, naming the setting" {
                Map [ "GENPRES_PATIENT_DATA", "mv6"; "GENPRES_PATIENT_DATA_CONNECTION", "prod" ]
                |> settings
                |> withMapping
                |> refusedNaming "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION"
            }

            test "mv6 without the connection refuses the start, naming the setting" {
                Map
                    [
                        "GENPRES_PATIENT_DATA", "mv6"
                        "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION", "arch"
                    ]
                |> settings
                |> withMapping
                |> refusedNaming "GENPRES_PATIENT_DATA_CONNECTION"
            }

            test "dataplatform needs the connection only" {
                Map
                    [
                        "GENPRES_PATIENT_DATA", "dataplatform"
                        "GENPRES_PATIENT_DATA_CONNECTION", "conn"
                    ]
                |> settings
                |> Config.patientDataSource
                |> Expect.equal "the data platform" (Ok(Some(PatientDataSource.DataPlatform "conn")))

                Map [ ("GENPRES_PATIENT_DATA", "dataplatform") ]
                |> settings
                |> withMapping
                |> refusedNaming "GENPRES_PATIENT_DATA_CONNECTION"
            }

            test "an unknown source refuses the start, naming the setting and the value" {
                match
                    Map [ "GENPRES_PATIENT_DATA", "epic"; "GENPRES_PATIENT_DATA_CONNECTION", "conn" ]
                    |> settings
                    |> withMapping
                    |> Config.validateStartup
                with
                | Error msg ->
                    msg |> Expect.stringContains "names the setting" "GENPRES_PATIENT_DATA"
                    msg |> Expect.stringContains "names the value" "epic"
                | Ok _ -> failtest "expected a refused start"
            }

            test "a source with the mapping of the repository starts" {
                let s =
                    Map
                        [
                            "GENPRES_PATIENT_DATA", "dataplatform"
                            "GENPRES_PATIENT_DATA_CONNECTION", "conn"
                        ]
                    |> settings
                    |> withMapping

                s |> Config.validateStartup |> Expect.isOk "a valid start"

                s
                |> Config.patientData
                |> Result.map (Option.map fst)
                |> Expect.equal "the source" (Ok(Some(PatientDataSource.DataPlatform "conn")))
            }

            test "a source without a mapping that was read refuses the start" {
                let s =
                    Map
                        [
                            "GENPRES_PATIENT_DATA", "dataplatform"
                            "GENPRES_PATIENT_DATA_CONNECTION", "conn"
                        ]
                    |> settings

                s |> Config.validateStartup |> Expect.isError "no mapping"

                { s with PatientDataMapping = Some(Error "the mapping message") }
                |> Config.validateStartup
                |> Expect.equal "the message of the mapping" (Error "the mapping message")
            }

            test "a missing mapping file is an error that names the file" {
                let path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())

                match path |> Config.readPatientDataMapping with
                | Error msg -> msg |> Expect.stringContains "names the file" path
                | Ok _ -> failtest "expected an error"
            }

            test "a mapping file that cannot be parsed is an error that names the mapping file" {
                let path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".json")
                let sqlPath = Path.ChangeExtension(path, ".sql")

                try
                    File.WriteAllText(path, "not json")
                    File.Copy(Path.ChangeExtension(mappingFile, ".sql"), sqlPath)

                    match path |> Config.readPatientDataMapping with
                    | Error msg -> msg |> Expect.stringContains "names the file" $"%s{path} cannot be parsed"
                    | Ok _ -> failtest "expected an error"
                finally
                    File.Delete path
                    File.Delete sqlPath
            }

            test "a queries file that cannot be parsed is an error that names the queries file" {
                let path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".json")
                let sqlPath = Path.ChangeExtension(path, ".sql")

                try
                    File.Copy(mappingFile, path)
                    File.WriteAllText(sqlPath, "SELECT 1")

                    match path |> Config.readPatientDataMapping with
                    | Error msg -> msg |> Expect.stringContains "names the file" $"%s{sqlPath} cannot be parsed"
                    | Ok _ -> failtest "expected an error"
                finally
                    File.Delete path
                    File.Delete sqlPath
            }

            test "a mapping file without a queries file beside it is an error that names the queries file" {
                let path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".json")
                File.Copy(mappingFile, path)

                try
                    match path |> Config.readPatientDataMapping with
                    | Error msg ->
                        msg
                        |> Expect.stringContains "names the file" (Path.ChangeExtension(path, ".sql"))
                    | Ok _ -> failtest "expected an error"
                finally
                    File.Delete path
            }

            test "the banner shows the source and never the connection strings" {
                let lines =
                    Map
                        [
                            "GENPRES_PATIENT_DATA", "mv6"
                            "GENPRES_PATIENT_DATA_CONNECTION", "secret-prod"
                            "GENPRES_PATIENT_DATA_ARCHIVE_CONNECTION", "secret-arch"
                        ]
                    |> settings
                    |> Config.banner [] []

                lines |> Expect.stringContains "the source" "mv6"
                lines.Contains "secret-prod" |> Expect.isFalse "no connection"
                lines.Contains "secret-arch" |> Expect.isFalse "no archive connection"
            }
        ]


let userRegistryTests =
    let settings m =
        let env = m |> Map.add "GENPRES_URL_ID" "sheet-id"
        Config.fromEnv (fun key -> env |> Map.tryFind key)

    let withMapping (s: Config.Settings) =
        let file =
            Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "data")
            |> Config.patientDataFileIn

        { s with PatientDataMapping = Some(Config.readPatientDataMapping file) }

    testList
        "GENPRES_USER_REGISTRY"
        [
            test "unset uses the stub registry" {
                Map.empty
                |> settings
                |> Config.userRegistry
                |> Expect.equal "no source" (Ok None)
            }

            test "fromEnv reads the key, blank as unset" {
                (Map [ ("GENPRES_USER_REGISTRY", "mv6") ] |> settings).UserRegistry
                |> Expect.equal "the source" (Some "mv6")

                (Map [ ("GENPRES_USER_REGISTRY", " ") ] |> settings).UserRegistry
                |> Expect.isNone "blank source"
            }

            test "a source with the mapping of the repository starts, on the patient data connection strings" {
                let s =
                    Map
                        [
                            "GENPRES_USER_REGISTRY", "dataplatform"
                            "GENPRES_PATIENT_DATA_CONNECTION", "conn"
                        ]
                    |> settings
                    |> withMapping

                s |> Config.validateStartup |> Expect.isOk "a valid start"

                s
                |> Config.userRegistry
                |> Result.map (Option.map fst)
                |> Expect.equal "the source" (Ok(Some(PatientDataSource.DataPlatform "conn")))
            }

            test "a source without a mapping that was read refuses the start, naming the setting" {
                match
                    Map
                        [
                            "GENPRES_USER_REGISTRY", "dataplatform"
                            "GENPRES_PATIENT_DATA_CONNECTION", "conn"
                        ]
                    |> settings
                    |> Config.validateStartup
                with
                | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_USER_REGISTRY"
                | Ok _ -> failtest "expected a refused start"
            }

            test "an unknown source or a missing connection string refuses the start, naming the setting" {
                for env in
                    [
                        Map [ "GENPRES_USER_REGISTRY", "epic"; "GENPRES_PATIENT_DATA_CONNECTION", "conn" ]
                        Map [ "GENPRES_USER_REGISTRY", "mv6"; "GENPRES_PATIENT_DATA_CONNECTION", "conn" ]
                    ] do
                    match env |> settings |> withMapping |> Config.validateStartup with
                    | Error msg -> msg |> Expect.stringContains "names the setting" "GENPRES_USER_REGISTRY"
                    | Ok _ -> failtest "expected a refused start"
            }

            test "the banner shows the source" {
                Map [ ("GENPRES_USER_REGISTRY", "mv6") ]
                |> settings
                |> Config.banner [] []
                |> Expect.stringContains "the source" "mv6"
            }
        ]


let identityProviderTests =
    let entra =
        Map
            [
                "GENPRES_URL_ID", "sheet-id"
                "GENPRES_IDENTITY_PROVIDER", "entra"
                "GENPRES_TENANT_ID", "tenant"
                "GENPRES_CLIENT_ID", "client"
                "GENPRES_CLIENT_SECRET", "the-client-secret"
                "GENPRES_REDIRECT_URI", "https://genpres.example/callback"
                "GENPRES_LOGIN_CLAIM", "samaccountname"
            ]

    let settings env = Config.fromEnv (fun key -> env |> Map.tryFind key)

    let refused name env =
        match env |> settings |> Config.validateStartup with
        | Error msg ->
            msg |> Expect.stringContains "names the setting" name
            msg.Contains "the-client-secret" |> Expect.isFalse "never the secret"
        | Ok _ -> failtest "expected a refused start"

    testList
        "GENPRES_IDENTITY_PROVIDER"
        [
            test "unset uses the stub identity provider" {
                Map.empty
                |> settings
                |> Config.identityProvider
                |> Expect.equal "the stub" (Ok None)
            }

            test "entra with every setting gives the app registration and starts" {
                entra |> settings |> Config.validateStartup |> Expect.isOk "a valid start"

                entra
                |> settings
                |> Config.identityProvider
                |> Expect.equal
                    "the app registration"
                    (Ok(
                        Some
                            {
                                TenantId = "tenant"
                                ClientId = "client"
                                ClientSecret = "the-client-secret"
                                RedirectUri = "https://genpres.example/callback"
                                LoginClaim = "samaccountname"
                            }
                    ))
            }

            test "the value is read in any case and with spaces" {
                entra
                |> Map.add "GENPRES_IDENTITY_PROVIDER" " Entra "
                |> settings
                |> Config.identityProvider
                |> Result.map Option.isSome
                |> Expect.equal "entra" (Ok true)
            }

            test "spaces around a setting of the app registration are left out" {
                entra
                |> Map.add "GENPRES_TENANT_ID" " tenant "
                |> Map.add "GENPRES_CLIENT_ID" " client "
                |> Map.add "GENPRES_CLIENT_SECRET" " the-client-secret "
                |> Map.add "GENPRES_REDIRECT_URI" " https://genpres.example/callback "
                |> Map.add "GENPRES_LOGIN_CLAIM" " samaccountname "
                |> settings
                |> Config.identityProvider
                |> Expect.equal "the same app registration" (entra |> settings |> Config.identityProvider)
            }

            test "a missing or blank setting refuses the start, naming it" {
                for name in
                    [
                        "GENPRES_TENANT_ID"
                        "GENPRES_CLIENT_ID"
                        "GENPRES_CLIENT_SECRET"
                        "GENPRES_REDIRECT_URI"
                    ] do
                    entra |> Map.remove name |> refused name
                    entra |> Map.add name " " |> refused name
            }

            test "without a login claim the claim is preferred_username" {
                for env in
                    [
                        entra |> Map.remove "GENPRES_LOGIN_CLAIM"
                        entra |> Map.add "GENPRES_LOGIN_CLAIM" " "
                    ] do
                    env
                    |> settings
                    |> Config.identityProvider
                    |> Result.map (Option.map _.LoginClaim)
                    |> Expect.equal "the default claim" (Ok(Some "preferred_username"))
            }

            test "an unknown identity provider refuses the start" {
                entra
                |> Map.add "GENPRES_IDENTITY_PROVIDER" "okta"
                |> refused "GENPRES_IDENTITY_PROVIDER"
            }

            test "a redirect url that is not the https callback of this server refuses the start" {
                for url in
                    [
                        "genpres.example/callback"
                        "/callback"
                        "https://genpres.example/"
                        "https://genpres.example/callback/extra"
                        "https://genpres.example/callback?x=1"
                        "https://genpres.example/callback#x"
                        "http://genpres.example/callback"
                    ] do
                    entra |> Map.add "GENPRES_REDIRECT_URI" url |> refused "GENPRES_REDIRECT_URI"
            }

            test "http is accepted on the loopback address" {
                for url in [ "http://localhost:8085/callback"; "http://127.0.0.1:5173/callback" ] do
                    url |> Config.checkRedirectUri |> Expect.equal url (Ok url)
            }

            test "the banner shows the identity provider and never the secret" {
                let banner = entra |> settings |> Config.banner [] []
                banner |> Expect.stringContains "the provider" "entra"
                banner.Contains "the-client-secret" |> Expect.isFalse "never the secret"

                Map.empty
                |> settings
                |> Config.banner [] []
                |> Expect.stringContains "the stub" "unset (stub identity provider)"
            }
        ]


[<Tests>]
let tests =
    testList
        "Config Tests"
        [
            trustedProxiesTests
            passwordTests
            validateStartupTests
            redactionTests
            fromEnvTests
            languageTests
            sessionIdleTests
            timeZoneTests
            locationTests
            productionDebugTests
            helpTests
            bannerTests
            bannerVariableTests
            shareTests
            localizationTests
            patientDataTests
            userRegistryTests
            identityProviderTests
        ]
