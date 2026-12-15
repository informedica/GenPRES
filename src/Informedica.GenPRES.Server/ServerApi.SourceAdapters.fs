namespace ServerApi

// The adapters behind EhrPatientPort and UserRegistryPort that read the hospital source through
// Informedica.DataServices.Lib. The stubs, StubEhrPatient and the registry of StubDirectory, stay the test doubles.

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
                    // Stop-gap until #2494 makes the port asynchronous: waits for the read.
                    match
                        PatientDataProvider.read settings timeout source (now ()) pid
                        |> Async.RunSynchronously
                    with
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


/// Reads the standing of a user from the users of the hospital source.
module UserRegistryAdapter =

    /// Returns the standing of a registered user: the user of the session, the active patient from activePatient and
    /// the mail address. A user without a mail address gets an empty address and a warning, as a prescriber without
    /// one cannot get a confirmation code.
    let standing warn activePatient (identity: BrowserIdentity) (user: Users.RegisteredUser) =
        let mail =
            match user.MailAddress with
            | Some address -> address
            | None ->
                warn "the user registry has no mail address for the user"
                ""

        {
            User = UserMapper.toUserContext identity user
            ActivePatientId = activePatient identity
            MailAddress = mail
        }


    /// The registry port over a source, with the roles of the user types in settings. An unknown login, and a source
    /// that cannot be read, give no standing, so the launch is refused. The login is never put in a warning.
    let port warn activePatient settings source : UserRegistryPort =
        {
            standing =
                fun identity ->
                    // Stop-gap until #2494 makes the port asynchronous: waits for the read.
                    match
                        UserRegistry.read settings PatientDataAdapter.timeout source identity.Login
                        |> Async.RunSynchronously
                    with
                    | Ok(Some user) -> user |> standing warn activePatient identity |> Some
                    | Ok None ->
                        warn "the user registry has no single active user with a role for the login"
                        None
                    | Error msg ->
                        warn $"the user registry could not be read: %s{msg}"
                        None
        }


    /// Returns the hospital number of the patient the user has open in the source, at now in the local time of the
    /// source. A source that cannot be read gives no active patient and a warning, so the launch is refused.
    let activePatientFrom warn source now (identity: BrowserIdentity) =
        // Stop-gap until #2494 makes the port asynchronous: waits for the read.
        match
            UserRegistry.activePatient PatientDataAdapter.timeout source (now ()) identity.Login
            |> Async.RunSynchronously
        with
        | Ok pid -> pid
        | Error msg ->
            warn $"the active patient could not be read: %s{msg}"
            None
