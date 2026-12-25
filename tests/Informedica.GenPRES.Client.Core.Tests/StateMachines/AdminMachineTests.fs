module Informedica.GenPRES.Client.Core.Tests.StateMachines.AdminMachineTests

open Informedica.GenPRES.Client.Core.Helpers
open Informedica.GenPRES.Client.Core.Policies
open Informedica.GenPRES.Client.Core.StateMachines
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Api
open Loads
open AdminMachine


let run msgs =
    msgs
    |> List.fold (fun (state, _) msg -> state |> transition msg) (AdminState.initial, [])


let loggedIn =
    [
        AdminMsg.Login "secret"
        AdminMsg.Landed(Landing.Login(1, Ok(AdminResponse.PasswordValidated(true, "token"))))
    ]


let file =
    {
        FileName = "a.log"
        SizeBytes = 1L
        LastModifiedAt = ""
    }


/// Resource files of a demo server without uploads.
let resourceFiles =
    [|
        ResourceFileKind.Rules, "rules.xlsx"
        ResourceFileKind.Help, "help.json"
        ResourceFileKind.Products, "product.demo"
        ResourceFileKind.Groups, "group.demo"
    |]
    |> Array.map (fun (kind, name) ->
        {
            Kind = kind
            FileName = name
            Uploaded = None
            Use = ResourceFileUse.InUse
            Pending = None
            Original = ResourceFileOriginal.Available
        }
    )


/// A picked file with this name.
let picked name =
    {
        Name = name
        SizeBytes = 1L
        Content = null
    }


let rules = picked "GenPRES rules.xlsx"


let products = picked "product.demo"


/// Logged in, with the resource files listed.
let listed =
    loggedIn
    @ [
        AdminMsg.ListResourceFiles
        AdminMsg.Landed(Landing.ResourceFiles(Ok resourceFiles))
    ]


[<Tests>]
let tests =
    testList
        "AdminMachine"
        [
            testList
                "the login"
                [
                    test "a login asks the server under the next attempt" {
                        let state, effects = run [ AdminMsg.Login "secret" ]

                        effects |> Expect.equal "asked" [ AdminEffect.ValidatePassword(1, "secret") ]
                        state.LoginAttempt |> Expect.equal "the attempt" 1
                    }

                    test "a valid password logs in with the token" {
                        let state, effects = run loggedIn

                        effects
                        |> Expect.equal "succeeded" [ AdminEffect.RequestSucceeded ServerErrorPolicy.ErrorSource.Login ]

                        state.IsAuthenticated |> Expect.isTrue "logged in"
                        state.AuthToken |> Expect.equal "the token" "token"
                    }

                    test "an invalid password is told" {
                        let state, effects =
                            run
                                [
                                    AdminMsg.Login "wrong"
                                    AdminMsg.Landed(Landing.Login(1, Ok(AdminResponse.PasswordValidated(false, ""))))
                                ]

                        effects
                        |> Expect.equal
                            "told"
                            [
                                AdminEffect.RequestSucceeded ServerErrorPolicy.ErrorSource.Login
                                AdminEffect.Alert Alert.Alert.InvalidPassword
                            ]

                        state.IsAuthenticated |> Expect.isFalse "not logged in"
                    }

                    test "a login answer of an earlier attempt lands nowhere" {
                        let state, _ = run [ AdminMsg.Login "a"; AdminMsg.Login "b" ]

                        state
                        |> transition (
                            AdminMsg.Landed(Landing.Login(1, Ok(AdminResponse.PasswordValidated(true, "token"))))
                        )
                        |> Expect.equal "unchanged" (state, [])
                    }

                    test "a login answer after a logout lands nowhere" {
                        let state, _ = run [ AdminMsg.Login "a"; AdminMsg.Logout ]

                        state
                        |> transition (
                            AdminMsg.Landed(Landing.Login(1, Ok(AdminResponse.PasswordValidated(true, "token"))))
                        )
                        |> Expect.equal "unchanged" (state, [])
                    }

                    test "a failed login drops the token and raises the error" {
                        let state, effects =
                            run (
                                loggedIn
                                @ [ AdminMsg.Login "b"; AdminMsg.Landed(Landing.Login(2, Error [| "down" |])) ]
                            )

                        effects
                        |> Expect.equal
                            "raised"
                            [ AdminEffect.RequestFailed(ServerErrorPolicy.ErrorSource.Login, [| "down" |]) ]

                        state.IsAuthenticated |> Expect.isFalse "not logged in"
                        state.AuthToken |> Expect.equal "no token" ""
                    }

                    test "a logout clears the login and the readings" {
                        let state, effects =
                            run (
                                loggedIn
                                @ [
                                    AdminMsg.ListLogFiles
                                    AdminMsg.Landed(Landing.LogFiles(Ok(AdminResponse.LogFilesListed [| file |])))
                                    AdminMsg.Logout
                                ]
                            )

                        effects |> Expect.equal "logged out" [ AdminEffect.LoggedOut ]

                        state |> Expect.equal "cleared" { AdminState.initial with LoginAttempt = 2 }
                    }
                ]

            testList
                "the calls under the token"
                [
                    test "a listing asks under the token and is out" {
                        let state, effects = run (loggedIn @ [ AdminMsg.ListLogFiles ])

                        effects |> Expect.equal "asked" [ AdminEffect.FetchLogFiles "token" ]
                        state |> out |> Expect.equal "out" [ Load.LogFiles ]
                    }

                    test "a listing while one runs changes nothing" {
                        let state, _ = run (loggedIn @ [ AdminMsg.ListLogFiles ])

                        state
                        |> transition AdminMsg.ListLogFiles
                        |> Expect.equal "unchanged" (state, [])
                    }

                    test "the files listed are shown and clear the error" {
                        let state, effects =
                            run (
                                loggedIn
                                @ [
                                    AdminMsg.ListLogFiles
                                    AdminMsg.Landed(Landing.LogFiles(Ok(AdminResponse.LogFilesListed [| file |])))
                                ]
                            )

                        effects
                        |> Expect.equal
                            "succeeded"
                            [ AdminEffect.RequestSucceeded ServerErrorPolicy.ErrorSource.LogFiles ]

                        state.LogFiles |> Expect.equal "shown" (Resolved [| file |])
                    }

                    test "an analysis asks under the token for the file" {
                        let state, effects = run (loggedIn @ [ AdminMsg.AnalyzeLogFile "a.log" ])

                        effects
                        |> Expect.equal "asked" [ AdminEffect.FetchLogAnalysis("token", "a.log") ]
                        state |> out |> Expect.equal "out" [ Load.LogAnalysis ]
                    }

                    test "the reload done ends the reload and is told to the loads" {
                        let state, effects =
                            run (
                                loggedIn
                                @ [
                                    AdminMsg.ReloadResources
                                    AdminMsg.Landed(Landing.Reload(Ok AdminResponse.ResourcesReloaded))
                                ]
                            )

                        effects
                        |> Expect.equal
                            "done"
                            [
                                AdminEffect.RequestSucceeded ServerErrorPolicy.ErrorSource.Reload
                                AdminEffect.ReloadDone
                                AdminEffect.FetchResourceFiles "token"
                            ]

                        state.Reloading |> Expect.equal "ended" (Resolved())
                    }

                    test "a failed call raises the error under its source and keeps the login" {
                        let state, effects =
                            run (
                                loggedIn
                                @ [
                                    AdminMsg.ReloadResources
                                    AdminMsg.Landed(Landing.Reload(Error [| "down" |]))
                                ]
                            )

                        effects
                        |> Expect.equal
                            "raised"
                            [
                                AdminEffect.RequestFailed(ServerErrorPolicy.ErrorSource.Reload, [| "down" |])
                            ]

                        state.Reloading |> Expect.equal "not started" HasNotStartedYet
                        state.IsAuthenticated |> Expect.isTrue "still logged in"
                    }

                    test "a token the server no longer takes logs out" {
                        let state, effects =
                            run (
                                loggedIn
                                @ [
                                    AdminMsg.ListLogFiles
                                    AdminMsg.Landed(Landing.LogFiles(Error [| "Invalid token" |]))
                                ]
                            )

                        effects
                        |> Expect.equal
                            "raised and logged out"
                            [
                                AdminEffect.RequestFailed(ServerErrorPolicy.ErrorSource.LogFiles, [| "Invalid token" |])
                                AdminEffect.LoggedOut
                            ]

                        state |> Expect.equal "cleared" { AdminState.initial with LoginAttempt = 2 }
                    }
                ]

            testList
                "the resource files"
                [
                    test "a listing asks under the token and is out" {
                        let state, effects = run (loggedIn @ [ AdminMsg.ListResourceFiles ])

                        effects |> Expect.equal "asked" [ AdminEffect.FetchResourceFiles "token" ]
                        state |> out |> Expect.equal "out" [ Load.ResourceFiles ]
                    }

                    test "each picked file is uploaded to the resource file it matches" {
                        let _, effects = run (listed @ [ AdminMsg.UploadFiles [| rules; products |] ])

                        effects
                        |> Expect.equal
                            "uploaded"
                            [
                                AdminEffect.Upload(1, "token", ResourceFileKind.Rules, rules)
                                AdminEffect.Upload(1, "token", ResourceFileKind.Products, products)
                            ]
                    }

                    test "a file without a match and a second file for one resource file are not uploaded" {
                        let state, effects =
                            run (
                                listed
                                @ [ AdminMsg.UploadFiles [| rules; picked "notes.txt"; picked "old.xlsx" |] ]
                            )

                        effects
                        |> Expect.equal "one upload" [ AdminEffect.Upload(1, "token", ResourceFileKind.Rules, rules) ]

                        state.UploadProblems
                        |> Expect.equal
                            "the others are told"
                            [ UploadProblem.NotMatched "notes.txt"; UploadProblem.NotMatched "old.xlsx" ]
                    }

                    test "a file over the size limit is reported and not sent, and the other files are" {
                        let limit = ResourceFileKind.maxBytes ResourceFileKind.Rules
                        let atLimit = { rules with SizeBytes = limit }
                        let tooLarge = { picked "help.json" with SizeBytes = limit + 1L }
                        let state, effects = run (listed @ [ AdminMsg.UploadFiles [| tooLarge; atLimit |] ])

                        effects
                        |> Expect.equal "one upload" [ AdminEffect.Upload(1, "token", ResourceFileKind.Rules, atLimit) ]

                        state.UploadProblems
                        |> Expect.equal "reported" [ UploadProblem.TooLarge("help.json", limit) ]
                    }

                    test "sortPicked returns the files to upload and the problems of the other files" {
                        let limit = ResourceFileKind.maxBytes ResourceFileKind.Help
                        let tooLarge = { picked "help.json" with SizeBytes = limit + 1L }

                        [| tooLarge; rules; picked "notes.txt" |]
                        |> sortPicked resourceFiles
                        |> Expect.equal
                            "the uploads and the problems"
                            ([ (ResourceFileKind.Rules, rules) ],
                             [
                                 UploadProblem.NotMatched "notes.txt"
                                 UploadProblem.TooLarge("help.json", limit)
                             ])
                    }

                    test "picking only files without a match leaves the page free" {
                        let state, effects = run (listed @ [ AdminMsg.UploadFiles [| picked "notes.txt" |] ])

                        effects |> Expect.isEmpty "nothing asked"
                        state |> out |> Expect.isEmpty "nothing out"
                    }

                    test "the files are listed again only after the last answer" {
                        let state, first =
                            run (
                                listed
                                @ [
                                    AdminMsg.UploadFiles [| rules; products |]
                                    AdminMsg.Landed(Landing.Upload(1, rules, Ok [||]))
                                ]
                            )

                        let state, last =
                            state
                            |> transition (AdminMsg.Landed(Landing.Upload(1, products, Error [| "incomplete" |])))

                        first |> Expect.isEmpty "one upload still runs"
                        last |> Expect.equal "listed again" [ AdminEffect.FetchResourceFiles "token" ]

                        state.UploadProblems
                        |> Expect.equal "the reason" [ UploadProblem.Refused("product.demo", "incomplete") ]

                        state |> out |> Expect.equal "out until listed" [ Load.ResourceFiles ]
                    }

                    test "the warnings about a stored file are shown until the next upload or restore" {
                        let state, _ =
                            run (
                                listed
                                @ [
                                    AdminMsg.UploadFiles [| rules |]
                                    AdminMsg.Landed(Landing.Upload(1, rules, Ok [| "rows are hidden" |]))
                                    AdminMsg.Landed(Landing.ResourceFiles(Ok resourceFiles))
                                ]
                            )

                        state.UploadProblems
                        |> Expect.equal "the warning" [ UploadProblem.Warned(rules.Name, "rows are hidden") ]

                        for msg in
                            [
                                AdminMsg.UploadFiles [| rules |]
                                AdminMsg.RestoreFile ResourceFileKind.Rules
                            ] do
                            let state, _ = state |> transition msg
                            state.UploadProblems |> Expect.isEmpty $"cleared by %A{msg}"
                    }

                    test "a listing, an upload or a restore while an upload runs changes nothing" {
                        let state, _ = run (listed @ [ AdminMsg.UploadFiles [| rules |] ])

                        for msg in
                            [
                                AdminMsg.ListResourceFiles
                                AdminMsg.UploadFiles [| products |]
                                AdminMsg.RestoreFile ResourceFileKind.Help
                            ] do
                            state |> transition msg |> Expect.equal $"%A{msg}" (state, [])
                    }

                    test "an upload with an invalid token logs out, and the answers after it are ignored" {
                        let state, effects =
                            run (
                                listed
                                @ [
                                    AdminMsg.UploadFiles [| rules; products |]
                                    AdminMsg.Landed(Landing.Upload(1, rules, Error [| "Invalid token" |]))
                                ]
                            )

                        effects
                        |> Expect.equal
                            "raised and logged out"
                            [
                                AdminEffect.RequestFailed(
                                    ServerErrorPolicy.ErrorSource.ResourceFiles,
                                    [| "Invalid token" |]
                                )
                                AdminEffect.LoggedOut
                            ]

                        state
                        |> transition (AdminMsg.Landed(Landing.Upload(1, products, Ok [||])))
                        |> Expect.equal "unchanged" (state, [])
                    }

                    test "an answer to an upload of an earlier login changes nothing while a new upload runs" {
                        let state, _ =
                            run (
                                listed
                                @ [
                                    AdminMsg.UploadFiles [| rules |]
                                    AdminMsg.Logout
                                    AdminMsg.Login "secret"
                                    AdminMsg.Landed(
                                        Landing.Login(3, Ok(AdminResponse.PasswordValidated(true, "token 2")))
                                    )
                                    AdminMsg.ListResourceFiles
                                    AdminMsg.Landed(Landing.ResourceFiles(Ok resourceFiles))
                                    AdminMsg.UploadFiles [| products |]
                                ]
                            )

                        state.Uploading |> Expect.equal "the new upload runs" 1

                        for result in [ Ok [||]; Error [| "incomplete" |]; Error [| "Invalid token" |] ] do
                            state
                            |> transition (AdminMsg.Landed(Landing.Upload(1, rules, result)))
                            |> Expect.equal $"%A{result}" (state, [])
                    }

                    test "a restore asks under the token and lists the files again" {
                        let state, asked = run (listed @ [ AdminMsg.RestoreFile ResourceFileKind.Rules ])
                        let state, effects = state |> transition (AdminMsg.Landed(Landing.Restore(Ok())))

                        asked
                        |> Expect.equal "asked" [ AdminEffect.Restore("token", ResourceFileKind.Rules) ]

                        effects
                        |> Expect.equal
                            "listed again"
                            [
                                AdminEffect.RequestSucceeded ServerErrorPolicy.ErrorSource.ResourceFiles
                                AdminEffect.FetchResourceFiles "token"
                            ]

                        state |> out |> Expect.equal "out until listed" [ Load.ResourceFiles ]
                    }

                    test "a failed restore shows the last list again" {
                        let state, _ =
                            run (
                                listed
                                @ [
                                    AdminMsg.RestoreFile ResourceFileKind.Rules
                                    AdminMsg.Landed(Landing.Restore(Error [| "down" |]))
                                ]
                            )

                        state.ResourceFiles |> Expect.equal "the list" (Resolved resourceFiles)
                    }

                    test "a failed first listing can be asked again" {
                        let state, _ =
                            run (
                                loggedIn
                                @ [
                                    AdminMsg.ListResourceFiles
                                    AdminMsg.Landed(Landing.ResourceFiles(Error [| "down" |]))
                                ]
                            )

                        state.ResourceFiles |> Expect.equal "not started" HasNotStartedYet
                    }

                    test "a reload lists the files again" {
                        let state, effects =
                            run (
                                listed
                                @ [
                                    AdminMsg.ReloadResources
                                    AdminMsg.Landed(Landing.Reload(Ok AdminResponse.ResourcesReloaded))
                                ]
                            )

                        effects
                        |> Expect.equal
                            "done and listed"
                            [
                                AdminEffect.RequestSucceeded ServerErrorPolicy.ErrorSource.Reload
                                AdminEffect.ReloadDone
                                AdminEffect.FetchResourceFiles "token"
                            ]

                        state |> out |> Expect.equal "out" [ Load.ResourceFiles ]
                    }
                ]
        ]
