namespace Informedica.GenOrder.Lib


/// Returns the weight of patient data and reads patient data from a Dto. Reading returns the errors when a value is
/// invalid or the data cannot select rules.
module Patient =


    open Informedica.GenForm.Lib
    open Validus

    module CoreAgeValue = Informedica.GenCore.Lib.Patients.AgeValue
    module CoreSource = Informedica.GenCore.Lib.Patients.Source
    module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData


    /// Holds the age parts years, months, weeks and days and the age value of an age part.
    [<AutoOpen>]
    module AgeParts =


        type Age =
            | Years of int
            | Months of int
            | Weeks of int
            | Days of int


        /// The age value of one age part.
        let ageValueOf =
            function
            | Years x -> CoreAgeValue.zero |> CoreAgeValue.SetGet.setIntYears x
            | Months x -> CoreAgeValue.zero |> CoreAgeValue.SetGet.setIntMonths x
            | Weeks x -> CoreAgeValue.zero |> CoreAgeValue.SetGet.setIntWeeks x
            | Days x -> CoreAgeValue.zero |> CoreAgeValue.SetGet.setIntDays x


    /// The weight used for calculation, measured or estimated.
    let getWeight (p: PatientData) =
        p.Weight.Calculation |> Option.map (CoreSource.value >> _.Weight)


    /// Reads patient data from a Dto on a date. Returns the errors when a value is invalid or when
    /// the data is not enough to select rules.
    let fromDto today dto =
        dto
        |> CorePatientData.Dto.fromDto today None
        |> Result.mapError (ValidationErrors.toList >> List.map DtoError.PatientData)
        |> Result.bind (
            CorePatientData.checkMinimumData
            >> Result.mapError (DtoError.PatientDataNotEnough >> List.singleton)
        )
