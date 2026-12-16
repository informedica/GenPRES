/// Helpers the tests use to build patients, to read patient data and to find a total; the libraries do not offer them.
[<AutoOpen>]
module TestHelpers

open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
open Informedica.GenOrder.Lib.Patient.AgeParts

module Conversions = Informedica.GenCore.Lib.Conversions
module CoreAgeValue = Informedica.GenCore.Lib.Patients.AgeValue
module CoreSource = Informedica.GenCore.Lib.Patients.Source


/// Returns the number of days of a list of age parts.
let daysOfParts ags =
    ags
    |> List.sumBy (ageValueOf >> CoreAgeValue.getAgeInDays >> int)
    |> Conversions.dayFromInt


/// Returns the total of the item, or None when the totals have no total of the item.
let totalOf item (totals: Totals) = totals |> List.tryFind (fun t -> t.Item = item)


/// Reads the gender, the age, the department and the height of patient data.
[<RequireQualifiedAccess>]
module Patient =

    /// Returns the age parts of an age as GenCORE splits the whole days, without the parts that are zero.
    let partsOfAge age =
        let ys, ms, ws, ds =
            age
            |> CoreAgeValue.getAgeInDays
            |> CoreAgeValue.fromDays
            |> CoreAgeValue.getDef0
            |> fun (y, m, w, d) -> int y, int m, int w, int d

        [ Years ys; Months ms; Weeks ws; Days ds ]
        |> List.filter (
            function
            | Years n
            | Months n
            | Weeks n
            | Days n -> n > 0
        )


    /// Returns the gender of the patient data.
    let getGender (p: PatientData) = p.Gender


    /// Returns the age of the patient data as a list of age parts, or an empty list without an age.
    let getAge (p: PatientData) = p.Age |> Option.map partsOfAge |> Option.defaultValue []


    /// Returns the name of the department of the patient data.
    let getDepartment (p: PatientData) = p |> PatientData.department


    /// Returns the height used for calculation, measured or estimated, or None without a height.
    let getHeight (p: PatientData) =
        p.Height.Calculation |> Option.map (CoreSource.value >> _.Height)
