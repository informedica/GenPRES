module MappingTests

open System
open System.IO
open Expecto
open Expecto.Flip
open Informedica.GenCore.Lib
open Informedica.GenCore.Lib.Patients
open Informedica.DataServices.Lib


let now = DateTime(2026, 12, 15, 10, 0, 0)


let ids =
    {
        BirthDate = 47
        BirthWeight = 54
        Weights = [ 50; 51; 52; 53; 55; 56 ]
        Height = 42
        GestationalWeeks = 3641
        GestationalDays = 3640
        Gender = 5373
    }


let settings: Mapping.Settings =
    {
        Parameters = ids
        Departments =
            [
                "Intensive Care Kinderen", Department.pediatricICU "ICK"
                "Neonatologie", Department.neonatalICU "NEO"
            ]
        Genders = [ "Man", Male; "Vrouw", Female ]
        UserTypes = [ "Artsen", Role.Prescriber; "Verpleegkundigen", Role.Reader ]
    }


let mappingJson =
    """
{
  "_comment": "a test mapping",
  "parameters": {
    "birthDate": 47, "birthWeight": 54, "weights": [ 50, 51, 52, 53, 55, 56 ], "height": 42,
    "gestationalWeeks": 3641, "gestationalDays": 3640, "gender": 5373
  },
  "genders": { "Man": "male", "Vrouw": "female", "genders_comment": "ignored" },
  "departments": {
    "Intensive Care Kinderen": { "kind": "pediatricICU", "name": "ICK" },
    "Neonatologie": { "kind": "neonatalICU", "name": "NEO" }
  },
  "userTypes": { "Artsen": "prescriber", "Verpleegkundigen": "reader" }
}
"""


let admission id admitted discharged =
    {
        AdmissionId = id
        HospitalNumber = "1234567"
        LastName = Some "Jansen"
        FirstName = Some "Piet"
        BirthDate = Some(DateTime(2026, 11, 20))
        AdmissionDate = Some admitted
        DischargeDate = discharged
        LogicalUnit = Some "Neonatologie"
    }


let number id (time: DateTime) v unit =
    {
        ParameterId = id
        Time = time
        Value = SignalValue.Number(v, unit)
    }


let date id (time: DateTime) dt =
    {
        ParameterId = id
        Time = time
        Value = SignalValue.Date dt
    }


let text id (time: DateTime) t =
    {
        ParameterId = id
        Time = time
        Value = SignalValue.Text t
    }


let record =
    {
        Admissions =
            [
                admission 1 (DateTime(2026, 11, 20)) (Some(DateTime(2026, 11, 25)))
                admission 2 (DateTime(2026, 12, 1)) None
            ]
        Signals =
            [
                date ids.BirthDate (DateTime(2026, 11, 20, 8, 0, 0)) (DateTime(2026, 11, 19))
                number ids.BirthWeight (DateTime(2026, 11, 20, 8, 0, 0)) 900m (Some "gram")
                number 50 (DateTime(2026, 12, 10, 8, 0, 0)) 1.1m (Some "kg")
                number 51 (DateTime(2026, 12, 14, 8, 0, 0)) 1.2m (Some "kg")
                number ids.Height (DateTime(2026, 12, 14, 8, 0, 0)) 38m (Some "cm")
                number ids.GestationalWeeks (DateTime(2026, 11, 20, 8, 0, 0)) 26m None
                number ids.GestationalDays (DateTime(2026, 11, 20, 8, 0, 0)) 3m None
                text ids.Gender (DateTime(2026, 11, 20, 8, 0, 0)) "Man"
            ]
    }


let mapped (settings: Mapping.Settings) rec' = rec' |> Mapping.toPatient settings now "1234567"


[<Tests>]
let tests =
    testList
        "Mapping"
        [
            test "a full record maps to an identified patient" {
                match mapped settings record with
                | Error e -> failtest $"%A{e}"
                | Ok pat ->
                    let identity = pat.Identity |> Option.get
                    identity.Id |> Expect.equal "the hospital number" "1234567"
                    identity.Name |> Expect.equal "first and last name" "Piet Jansen"
                    identity.BirthDate
                    |> Expect.equal
                        "the birth date signal wins over the column"
                        (BirthDate.fromDate (DateTime(2026, 11, 19)))
                    pat.Data.Gender |> Expect.equal "the gender signal Man" Male
                    pat.Data.Department
                    |> Expect.equal "Neonatologie" (Department.neonatalICU "NEO")
                    pat.Data.GestationalAge
                    |> Expect.equal "26 weeks 3 days" (Some(AgeWeeksDays.create 26<week> 3<day>))
                    pat.Data.Weight.Birth
                    |> Expect.equal "the birth weight in gram" (Some(WeightValue.weightInGram 900m))
                    pat.Data.Weight.Calculation
                    |> Expect.equal
                        "the latest weight, measured"
                        (Some(
                            Measured(WeightAtDate.create (Some(DateTime(2026, 12, 14))) (WeightValue.weightInKg 1.2m))
                        ))
                    pat.Data.Height.Calculation
                    |> Expect.equal
                        "the latest height, measured"
                        (Some(Measured(HeightAtDate.create (Some(DateTime(2026, 12, 14))) (HeightValue.heightInCm 38m))))
                    pat.Data.Age |> Expect.isSome "the age is calculated from the birth date"
            }

            test "no admission gives NoAdmission" {
                mapped settings { record with Admissions = [] }
                |> Expect.equal "no admission" (Error Mapping.MappingError.NoAdmission)
            }

            test "the birth date column is used without a birth date signal" {
                match
                    mapped
                        settings
                        { record with
                            Signals = record.Signals |> List.filter (fun s -> s.ParameterId <> ids.BirthDate)
                        }
                with
                | Ok pat ->
                    pat.Identity
                    |> Option.map _.BirthDate
                    |> Expect.equal "the column" (Some(BirthDate.fromDate (DateTime(2026, 11, 20))))
                | Error e -> failtest $"%A{e}"
            }

            test "no birth date at all gives NoBirthDate" {
                {
                    Admissions = record.Admissions |> List.map (fun a -> { a with BirthDate = None })
                    Signals = record.Signals |> List.filter (fun s -> s.ParameterId <> ids.BirthDate)
                }
                |> mapped settings
                |> Expect.equal "no birth date" (Error Mapping.MappingError.NoBirthDate)
            }

            test "a birth date after now gives BirthDateAfterNow" {
                let bd = now.AddDays 1.

                { record with
                    Signals = record.Signals |> List.filter (fun s -> s.ParameterId <> ids.BirthDate)
                    Admissions = record.Admissions |> List.map (fun a -> { a with BirthDate = Some bd })
                }
                |> mapped settings
                |> Expect.equal "after now" (Error(Mapping.MappingError.BirthDateAfterNow bd))
            }

            test "the current admission is the open one" {
                Mapping.currentAdmission record.Admissions
                |> Option.map _.AdmissionId
                |> Expect.equal "admission 2" (Some 2)
            }

            test "without an open admission the latest is current" {
                record.Admissions
                |> List.map (fun a -> { a with DischargeDate = Some(DateTime(2026, 12, 12)) })
                |> Mapping.currentAdmission
                |> Option.map _.AdmissionId
                |> Expect.equal "admission 2" (Some 2)
            }

            test "an unknown unit is an other department with its name" {
                let rec' =
                    { record with
                        Admissions =
                            record.Admissions
                            |> List.map (fun a -> { a with LogicalUnit = Some " Kinderchirurgie " })
                    }

                match mapped settings rec' with
                | Ok pat ->
                    pat.Data.Department
                    |> Expect.equal "other" (Department.otherDepartment "Kinderchirurgie")
                | Error e -> failtest $"%A{e}"
            }

            test "the gender is the text of the latest gender signal, compared without case" {
                [ text ids.Gender now " vrouw "; text ids.Gender (now.AddDays -1.) "Man" ]
                |> Mapping.gender settings
                |> Expect.equal "the latest" Female
            }

            test "an unknown gender text, or no gender signal, is an unknown gender" {
                [ text ids.Gender now "Onbekend" ]
                |> Mapping.gender settings
                |> Expect.equal "an other text" UnknownGender

                [ number ids.Gender now 1m None ]
                |> Mapping.gender settings
                |> Expect.equal "no text signal" UnknownGender
            }

            test "department names compare without case" {
                Mapping.department settings (Some "intensive care KINDEREN")
                |> Expect.equal "ICK" (Department.pediatricICU "ICK")
            }

            test "a weight of zero is no weight" {
                number 50 now 0m (Some "kg") |> Mapping.weightValue |> Expect.isNone "zero"
            }

            test "a height in meter" {
                number 42 now 0.5m (Some "m")
                |> Mapping.heightValue
                |> Expect.equal "0.5 m" (Some(HeightValue.heightInMeter 0.5m))
            }

            test "a weight or a height without a unit name is in kg or in cm" {
                number 50 now 1.2m None
                |> Mapping.weightValue
                |> Expect.equal "1.2 kg" (Some(WeightValue.weightInKg 1.2m))

                number 42 now 38m None
                |> Mapping.heightValue
                |> Expect.equal "38 cm" (Some(HeightValue.heightInCm 38m))
            }

            test "a weight or a height in another unit is no weight or height" {
                number 50 now 1200m (Some "mg") |> Mapping.weightValue |> Expect.isNone "mg"
                number 42 now 500m (Some "mm") |> Mapping.heightValue |> Expect.isNone "mm"
            }
        ]


[<Tests>]
let settingsTests =
    testList
        "Mapping.parseSettings"
        [
            test "the mapping file gives the parameter ids, the genders, the departments and the user types" {
                mappingJson
                |> Mapping.parseSettings
                |> Expect.equal "the test settings" (Ok settings)
            }

            test "the demo mapping file in data/config parses" {
                Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "data", "config", "patient-data.json")
                |> File.ReadAllText
                |> Mapping.parseSettings
                |> Expect.isOk "the demo file parses"
            }

            test "a department without a kind names the logical unit in the error" {
                mappingJson.Replace("\"kind\": \"neonatalICU\", ", "")
                |> Mapping.parseSettings
                |> Expect.equal
                    "the unit"
                    (Error(
                        Mapping.SettingsError.InvalidDepartment(
                            "Neonatologie",
                            Mapping.SettingsError.MissingField "kind"
                        )
                    ))
            }

            test "a weight that is not a whole number is an error" {
                mappingJson.Replace("[ 50, 51", "[ \"50\", 51")
                |> Mapping.parseSettings
                |> Expect.equal "the weights" (Error(Mapping.SettingsError.NotWholeNumber "weights"))
            }

            test "a missing field, an unknown gender or an unknown department kind is an error" {
                [
                    mappingJson.Replace("\"height\": 42,", "")
                    mappingJson.Replace("\"female\"", "\"woman\"")
                    mappingJson.Replace("\"neonatalICU\"", "\"neonatal\"")
                ]
                |> List.map Mapping.parseSettings
                |> Expect.equal
                    "the three errors"
                    [
                        Error(Mapping.SettingsError.MissingField "height")
                        Error(Mapping.SettingsError.UnknownGender "Vrouw")
                        Error(
                            Mapping.SettingsError.InvalidDepartment(
                                "Neonatologie",
                                Mapping.SettingsError.UnknownDepartmentKind "neonatal"
                            )
                        )
                    ]
            }

            test "a user type with a role other than prescriber or reader is an error" {
                mappingJson.Replace("\"reader\"", "\"admin\"")
                |> Mapping.parseSettings
                |> Expect.equal "the user type" (Error(Mapping.SettingsError.UnknownRole "Verpleegkundigen"))
            }

            test "a file that is not JSON is an InvalidJson error" {
                match "not json" |> Mapping.parseSettings with
                | Error(Mapping.SettingsError.InvalidJson _) -> ()
                | other -> failtest $"%A{other}"
            }
        ]


[<Tests>]
let providerTests =
    testList
        "PatientDataProvider"
        [
            test "a hospital number is seven digits" {
                [ "1234567"; "123456"; "12345678"; "123456a"; ""; null ]
                |> List.map PatientDataProvider.isHospitalNumber
                |> Expect.equal "only the first" [ true; false; false; false; false; false ]
            }

            testAsync "a patient id that is not a hospital number never reaches the source" {
                // An unreachable source: the read must refuse before it connects.
                let! result =
                    PatientDataProvider.read
                        settings
                        (TimeSpan.FromSeconds 1.)
                        (PatientDataSource.DataPlatform "Server=nowhere.invalid;Connect Timeout=1")
                        now
                        "no-data"

                result
                |> Expect.equal "refused" (Error PatientDataProvider.ReadError.NotAHospitalNumber)
            }

            testAsync "an unreachable source is a SourceFailed" {
                match!
                    PatientDataProvider.read
                        settings
                        (TimeSpan.FromSeconds 2.)
                        (PatientDataSource.DataPlatform "Server=tcp:127.0.0.1,1;Connect Timeout=1;Encrypt=false")
                        now
                        "1234567"
                with
                | Error(PatientDataProvider.ReadError.SourceFailed _) -> ()
                | other -> failtest $"%A{other}"
            }

            test "merge keeps every admission and signal once" {
                let merged = PatientDataProvider.merge record record
                merged.Admissions |> List.length |> Expect.equal "two admissions" 2

                merged.Signals
                |> List.length
                |> Expect.equal "the signals once" record.Signals.Length
            }
        ]
