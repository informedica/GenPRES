module Informedica.GenPRES.Server.Tests.PatientDataAdapterTests

open System
open System.IO
open Expecto
open Expecto.Flip
open Server
open ServerApi
open Informedica.DataServices.Lib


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
