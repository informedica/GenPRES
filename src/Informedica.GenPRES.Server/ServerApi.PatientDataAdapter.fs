namespace ServerApi

// The adapter behind EhrPatientPort that reads the hospital patient data provider through
// Informedica.DataServices.Lib. The stub, StubEhrPatient, stays the test double.

open System
open Informedica.DataServices.Lib


/// Reads the EHR patient from the hospital patient data provider.
module PatientDataAdapter =

    /// How long one query may take; the whole read may take twice this.
    let timeout = TimeSpan.FromSeconds 10.


    /// Returns why the source gives no patient, without the values of the patient, so a warning can carry it.
    let noPatientCause err =
        match err with
        | Mapping.MappingError.NoAdmission -> "no admission"
        | Mapping.MappingError.NoBirthDate -> "no birth date"
        | Mapping.MappingError.BirthDateAfterNow _ -> "a birth date after today"


    /// The EHR port over a source on a clock. A read that fails is reported through warn and gives no patient, so the
    /// session opens without EHR data. The patient id is never put in a warning.
    let portAt warn settings source now : EhrPatientPort =
        {
            read =
                fun pid ->
                    match PatientDataProvider.read settings timeout source (now ()) pid with
                    | Ok pat -> pat
                    | Error PatientDataProvider.ReadError.NotAHospitalNumber ->
                        warn "the patient id is not a hospital number; no patient data read"
                        None
                    | Error(PatientDataProvider.ReadError.NoPatient err) ->
                        warn $"the patient data provider gives no patient: %s{noPatientCause err}"
                        None
                    | Error(PatientDataProvider.ReadError.SourceFailed msg) ->
                        warn $"the patient data provider could not be read: %s{msg}"
                        None
            patientData = _.Data
        }
