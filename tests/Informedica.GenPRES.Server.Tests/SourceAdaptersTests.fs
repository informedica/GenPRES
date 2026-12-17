module Informedica.GenPRES.Server.Tests.SourceAdaptersTests

open System
open System.IO
open Expecto
open Expecto.Flip
open Server
open ServerApi
open Informedica.DataServices.Lib
open Informedica.GenPRES.Shared.Types

module SessionStub = Informedica.GenPRES.Server.Tests.StubAdapterTests.SessionStubTests
module SessionWrites = Informedica.GenPRES.Server.Tests.SessionWritesTests


let mapping () =
    Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "data")
    |> Config.patientDataFileIn
    |> Config.readPatientDataMapping
    |> Result.defaultWith failtest


/// Reads a patient id through the port over source, and returns the patient and the warnings.
let readWith source pid =
    let warnings = ResizeArray<string>()

    let pat =
        (PatientDataAdapter.portAt warnings.Add (mapping ()) source (fun () -> DateTime(2026, 12, 15))).read pid
        |> Async.RunSynchronously

    pat, List.ofSeq warnings


[<Tests>]
let tests =
    testList
        "PatientDataAdapter"
        [
            test "a source that cannot be read gives no patient and a warning without the patient id" {
                let pat, warnings = readWith (PatientDataSource.DataPlatform "not a connection string") "1234567"

                pat |> Expect.isNone "no patient"
                warnings |> Expect.hasLength "one warning" 1
                warnings[0] |> Expect.stringContains "the cause" "could not be read"
                warnings[0].Contains "1234567" |> Expect.isFalse "no patient id"
            }

            test "a patient id that is not a hospital number gives no patient and a warning without the id" {
                let pat, warnings = readWith (PatientDataSource.DataPlatform "not a connection string") "stub-42"

                pat |> Expect.isNone "no patient"
                warnings |> Expect.hasLength "one warning" 1
                warnings[0].Contains "stub-42" |> Expect.isFalse "no patient id"
            }

            test "the cause of a birth date after today does not hold the birth date" {
                let cause =
                    DateTime(2027, 1, 3)
                    |> Mapping.MappingError.BirthDateAfterNow
                    |> PatientDataAdapter.noPatientCause

                cause |> Expect.equal "the cause" "a birth date after today"
                cause.Contains "2027" |> Expect.isFalse "no birth date"
            }
        ]


/// The identity of a login of the identity provider.
let identity =
    {
        Login = "jdoe@hospital.nl"
        DisplayName = "J. Doe"
    }


/// A registered user with a role and a mail address.
let registered role mail : Users.RegisteredUser =
    {
        FullName = "Jan Doe"
        Role = role
        MailAddress = mail
    }


/// The registry port over a source that cannot be read, with the warnings it gives.
let unreadable () =
    let warnings = ResizeArray<string>()
    let source = PatientDataSource.DataPlatform "not a connection string"

    let port =
        UserRegistryAdapter.port
            warnings.Add
            (UserRegistryAdapter.activePatientFrom warnings.Add (mapping ()) source (fun () -> DateTime(2026, 12, 15)))
            (mapping ())
            source

    port, warnings


[<Tests>]
let userRegistryTests =
    testList
        "UserRegistryAdapter"
        [
            test "a registered user gets the role, the full name and the login as the user id" {
                for role, expected in [ Role.Prescriber, UserRole.Prescriber; Role.Reader, UserRole.Reader ] do
                    let standing =
                        registered role (Some "jdoe@hospital.nl")
                        |> UserRegistryAdapter.standing ignore (Some "1234567") identity

                    standing.User
                    |> Expect.equal
                        "the user"
                        {
                            UserId = "jdoe@hospital.nl"
                            DisplayName = "Jan Doe"
                            Role = expected
                        }

                    standing.ActivePatientId |> Expect.equal "the active patient" (Some "1234567")
                    standing.MailAddress |> Expect.equal "the mail address" "jdoe@hospital.nl"
            }

            test "a user without a mail address gets an empty address and a warning" {
                let warnings = ResizeArray<string>()

                let standing =
                    registered Role.Prescriber None
                    |> UserRegistryAdapter.standing warnings.Add None identity

                standing.MailAddress |> Expect.equal "an empty address" ""
                warnings |> Expect.hasLength "one warning" 1
            }

            test "a source that cannot be read gives no standing and a warning without the login" {
                let port, warnings = unreadable ()

                port.standing identity |> Async.RunSynchronously |> Expect.isNone "no standing"
                warnings |> Expect.hasLength "one warning" 1
                warnings[0] |> Expect.stringContains "the cause" "could not be read"
                warnings[0].Contains "jdoe" |> Expect.isFalse "no login"
            }

            test "a source that cannot be read gives no active patient and a warning without the login" {
                let warnings = ResizeArray<string>()

                identity
                |> UserRegistryAdapter.activePatientFrom
                    warnings.Add
                    (mapping ())
                    (PatientDataSource.DataPlatform "not a connection string")
                    (fun () -> DateTime(2026, 12, 15))
                |> Async.RunSynchronously
                |> Expect.isNone "no active patient"

                warnings |> Expect.hasLength "one warning" 1
                warnings[0].Contains "jdoe" |> Expect.isFalse "no login"
            }

            test "a launch without a standing is refused, without a session" {
                let d = SessionWrites.directory ()

                let state, cb =
                    SessionStub.seeded
                    |> SessionWrites.presentedFor "prescriber" "n-1" d (SessionWrites.ids ())

                let port, _ = unreadable ()

                let standing = port.standing identity |> Async.RunSynchronously

                match Session.redeem SessionStub.t0 (Some identity) standing state cb with
                | Session.Redeemed.Answered(state, result, _) ->
                    match result with
                    | CallbackResult.Refused(LaunchRefusal.NoRole, _) -> ()
                    | other -> failtest $"expected NoRole, got %A{other}"

                    state.Sessions |> Map.isEmpty |> Expect.isTrue "no session"
                | other -> failtest $"expected a refusal, got %A{other}"
            }
        ]
