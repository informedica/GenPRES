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
        BirthDate = 1
        BirthWeight = 2
        Weights = [ 3; 4 ]
        Height = 5
        GestationalWeeks = 6
        GestationalDays = 7
        Gender = 8
    }


let settings: Mapping.Settings =
    {
        Parameters = ids
        Departments =
            [
                "Demo PICU", Department.pediatricICU "ICK"
                "Demo NICU", Department.neonatalICU "NEO"
            ]
        Genders = [ "Man", Male; "Vrouw", Female ]
        UserTypes = [ "Demo doctor", Role.Prescriber; "Demo nurse", Role.Reader ]
        Schemas =
            {
                Mv6 = "demo"
                DataPlatform = "demo_copy"
            }
        Queries =
            {
                Admissions = "-- @hn is the hospital number\nSELECT * FROM {schema}.A\n\nWHERE Hn = @hn"
                Signals =
                    "SELECT * FROM {schema}.S WHERE Hn = @hn AND (N IN ({numberIds}) OR D IN ({dateIds}) OR T IN ({textIds}))"
                Users = "SELECT * FROM {schema}.U WHERE L = @login OR L LIKE @domainLogin"
                ActivePatient = "SELECT * FROM {schema}.P WHERE (L = @login OR L LIKE @domainLogin) AND T >= @since"
            }
    }


let mappingJson =
    """
{
  "_comment": "a test mapping",
  "parameters": {
    "birthDate": 1, "birthWeight": 2, "weights": [ 3, 4 ], "height": 5,
    "gestationalWeeks": 6, "gestationalDays": 7, "gender": 8
  },
  "genders": { "Man": "male", "Vrouw": "female", "genders_comment": "ignored" },
  "departments": {
    "Demo PICU": { "kind": "pediatricICU", "name": "ICK" },
    "Demo NICU": { "kind": "neonatalICU", "name": "NEO" }
  },
  "userTypes": { "Demo doctor": "prescriber", "Demo nurse": "reader" },
  "schemas": { "mv6": "demo", "dataplatform": " demo_copy " }
}
"""


let queriesSql =
    """
-- a test file, with @hn in a comment
  -- an indented comment
-- name: admissions
-- @hn is the hospital number
SELECT * FROM {schema}.A

WHERE Hn = @hn
-- name: signals
SELECT * FROM {schema}.S WHERE Hn = @hn AND (N IN ({numberIds}) OR D IN ({dateIds}) OR T IN ({textIds}))
--name:users
SELECT * FROM {schema}.U WHERE L = @login OR L LIKE @domainLogin
-- name: activePatient
SELECT * FROM {schema}.P WHERE (L = @login OR L LIKE @domainLogin) AND T >= @since
"""


/// Parses a mapping file with the test queries.
let parse json = Mapping.parseSettings json queriesSql


let admission id admitted discharged =
    {
        AdmissionId = id
        HospitalNumber = "1234567"
        LastName = Some "Jansen"
        FirstName = Some "Piet"
        BirthDate = Some(DateTime(2026, 11, 20))
        AdmissionDate = Some admitted
        DischargeDate = discharged
        LogicalUnit = Some "Demo NICU"
        Bed = Some $" NEO %i{id} "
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
                number 3 (DateTime(2026, 12, 10, 8, 0, 0)) 1.1m (Some "kg")
                number 4 (DateTime(2026, 12, 14, 8, 0, 0)) 1.2m (Some "kg")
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
                    pat.Data.Department |> Expect.equal "Demo NICU" (Department.neonatalICU "NEO")
                    pat.Bed |> Expect.equal "the bed of the open admission, trimmed" (Some "NEO 2")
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
                    pat.Data.Age
                    |> Option.map AgeValue.getAgeInDays
                    |> Expect.equal "the age in days, from the birth date to now" (Some 26<day>)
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

            for name, bed in [ "a blank bed", Some " "; "no bed", None ] do
                test $"an admission with %s{name} gives no bed" {
                    { admission 1 now None with Bed = bed } |> Mapping.bed |> Expect.isNone "no bed"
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
                Mapping.department settings (Some "demo PICU")
                |> Expect.equal "ICK" (Department.pediatricICU "ICK")
            }

            test "a weight of zero is no weight" {
                number 3 now 0m (Some "kg") |> Mapping.weightValue |> Expect.isNone "zero"
            }

            test "a height in meter" {
                number 5 now 0.5m (Some "m")
                |> Mapping.heightValue
                |> Expect.equal "0.5 m" (Some(HeightValue.heightInMeter 0.5m))
            }

            test "a weight or a height without a unit name is in kg or in cm" {
                number 3 now 1.2m None
                |> Mapping.weightValue
                |> Expect.equal "1.2 kg" (Some(WeightValue.weightInKg 1.2m))

                number 5 now 38m None
                |> Mapping.heightValue
                |> Expect.equal "38 cm" (Some(HeightValue.heightInCm 38m))
            }

            test "a weight or a height in another unit is no weight or height" {
                number 3 now 1200m (Some "mg") |> Mapping.weightValue |> Expect.isNone "mg"
                number 5 now 500m (Some "mm") |> Mapping.heightValue |> Expect.isNone "mm"
            }
        ]


[<Tests>]
let settingsTests =
    testList
        "Mapping.parseSettings"
        [
            test
                "the mapping file gives the parameter ids, the genders, the departments, the user types and the schemas" {
                mappingJson |> parse |> Expect.equal "the test settings" (Ok settings)
            }

            test "the demo mapping file in data/config parses" {
                Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "data", "config", "patient-data.json")
                |> fun path -> File.ReadAllText path, File.ReadAllText(Path.ChangeExtension(path, ".sql"))
                ||> Mapping.parseSettings
                |> Expect.isOk "the demo file parses"
            }

            test "a department without a kind names the logical unit in the error" {
                mappingJson.Replace("\"kind\": \"neonatalICU\", ", "")
                |> parse
                |> Expect.equal
                    "the unit"
                    (Error(
                        Mapping.SettingsError.InvalidDepartment("Demo NICU", Mapping.SettingsError.MissingField "kind")
                    ))
            }

            test "a weight that is not a whole number is an error" {
                mappingJson.Replace("[ 3, 4", "[ \"3\", 4")
                |> parse
                |> Expect.equal "the weights" (Error(Mapping.SettingsError.NotWholeNumber "weights"))
            }

            test "a missing field, an unknown gender or an unknown department kind is an error" {
                [
                    mappingJson.Replace("\"height\": 5,", "")
                    mappingJson.Replace("\"female\"", "\"woman\"")
                    mappingJson.Replace("\"neonatalICU\"", "\"neonatal\"")
                ]
                |> List.map parse
                |> Expect.equal
                    "the three errors"
                    [
                        Error(Mapping.SettingsError.MissingField "height")
                        Error(Mapping.SettingsError.UnknownGender "Vrouw")
                        Error(
                            Mapping.SettingsError.InvalidDepartment(
                                "Demo NICU",
                                Mapping.SettingsError.UnknownDepartmentKind "neonatal"
                            )
                        )
                    ]
            }

            test "a user type with a role other than prescriber or reader is an error" {
                mappingJson.Replace("\"reader\"", "\"admin\"")
                |> parse
                |> Expect.equal "the user type" (Error(Mapping.SettingsError.UnknownRole "Demo nurse"))
            }

            test "a blank schema is an error" {
                mappingJson.Replace("\"demo\"", "\" \"")
                |> parse
                |> Expect.equal "the schema" (Error(Mapping.SettingsError.BlankText "mv6"))
            }

            test "a queries file that cannot be parsed is an InvalidQueries error" {
                Mapping.parseSettings mappingJson ""
                |> Expect.equal
                    "no queries"
                    (Error(Mapping.SettingsError.InvalidQueries(Queries.ParseError.MissingQuery "admissions")))
            }

            test "a file that is not JSON is an InvalidJson error" {
                match "not json" |> parse with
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
