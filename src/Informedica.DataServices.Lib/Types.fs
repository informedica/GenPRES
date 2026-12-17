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


/// The queries on the source, one text per query: with their placeholders as the queries file gives them, or with the
/// placeholders filled in by Queries.forSchema.
type SourceQueries =
    {
        /// The query for the admissions of a hospital number.
        Admissions: string
        /// The query for the signals of the admissions of a hospital number.
        Signals: string
        /// The query for the users with a login.
        Users: string
        /// The query for the patient a user has open.
        ActivePatient: string
    }


/// The schema of the tables in each source, filled in for the placeholder schema of the queries.
type SourceSchemas =
    {
        /// The schema in the MV6 databases.
        Mv6: string
        /// The schema in the data platform's copy of MV6.
        DataPlatform: string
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


/// Where the hospital patient data provider is read from. Each case carries the connection strings, which come from
/// the configuration of the server and are never logged.
[<RequireQualifiedAccess>]
type PatientDataSource =
    /// The MV6 database: the production database and the archive database. A patient's earlier admissions, and the
    /// birth data recorded during them, can be in the archive.
    | Mv6 of prod: string * arch: string
    /// The data platform's copy of the MV6 database, in the schema icc_mv6, read like MV6.
    | DataPlatform of connection: string


/// The role of a registered user.
[<RequireQualifiedAccess>]
type Role =
    /// May prescribe and sign.
    | Prescriber
    /// May prescribe, but not sign.
    | Reader


/// One row of a user of the source: the Users table with the name of one user type of the user. A user with more
/// than one profile has a row per user type.
type UserRow =
    {
        /// The id of the user; the rows of one user have the same id.
        UserId: int
        /// The login of the user in the source, a bare login or a domain login.
        Login: string
        /// The first name of the user.
        FirstName: string option
        /// The last name of the user.
        LastName: string option
        /// The name of the user type (t_UsersType.UserTypeName) of a profile of the user, such as Artsen or
        /// Verpleegkundigen; None for a user without a profile.
        UserType: string option
        /// The eMail column.
        Mail: string option
        /// A deleted user is no user of GenPRES.
        IsDeleted: bool
        /// A service user is no user of GenPRES.
        IsServiceUser: bool
    }
