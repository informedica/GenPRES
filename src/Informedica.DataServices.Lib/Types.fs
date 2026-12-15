namespace Informedica.DataServices.Lib

open System


/// The parameter ids of the signals the patient data is read from, as the mapping file gives them.
type ParameterIds =
    {
        /// The birth date, a date signal.
        BirthDate: int
        /// The birth weight.
        BirthWeight: int
        /// The weights; the latest signal of any of them is the measured weight.
        Weights: int list
        /// The height.
        Height: int
        /// The weeks part of the gestational age at birth.
        GestationalWeeks: int
        /// The days part of the gestational age at birth.
        GestationalDays: int
        /// The gender, a text signal: a choice from the texts of its parameter.
        Gender: int
    }


/// One admission row of a patient: the Patients table, one row per admission, with the name of its logical unit.
type AdmissionRow =
    {
        /// The id of the admission in the source.
        AdmissionId: int
        /// The hospital number, the PatientId GenPRES gets in the launch.
        HospitalNumber: string
        /// The last name of the patient.
        LastName: string option
        /// The first name of the patient.
        FirstName: string option
        /// The birth date column of the admission; the birth date signal takes precedence.
        BirthDate: DateTime option
        /// The date and time of the admission.
        AdmissionDate: DateTime option
        /// None while the patient is admitted.
        DischargeDate: DateTime option
        /// The name of the logical unit (the ward) of the admission.
        LogicalUnit: string option
    }


/// The value of a signal.
[<RequireQualifiedAccess>]
type SignalValue =
    /// A number with the name of the unit of its parameter.
    | Number of value: decimal * unit: string option
    /// A date and time.
    | Date of DateTime
    /// The text of the choice of a list parameter.
    | Text of string


/// One signal of a patient, from any admission of the patient.
type SignalRow =
    {
        /// The id of the parameter the signal is a value of.
        ParameterId: int
        /// The time the value is recorded for, local time of the source.
        Time: DateTime
        /// The value of the signal: a number, a date or a text.
        Value: SignalValue
    }


/// What the source holds for one hospital number.
type SourceRecord =
    {
        /// Every admission of the patient.
        Admissions: AdmissionRow list
        /// The signals of the parameters the mapping reads, from every admission.
        Signals: SignalRow list
    }
