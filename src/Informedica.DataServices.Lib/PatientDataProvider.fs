namespace Informedica.DataServices.Lib


/// Reads a patient from the hospital patient data provider: the queries of Sql on the configured source, mapped by
/// Mapping.
module PatientDataProvider =

    open System


    /// Why a read gives no patient.
    [<RequireQualifiedAccess>]
    type ReadError =
        /// The patient id is not a hospital number (seven digits); the source is not asked.
        | NotAHospitalNumber
        /// The source has the hospital number, but it gives no patient.
        | NoPatient of Mapping.MappingError
        /// The source could not be read: unreachable, refused, timed out.
        | SourceFailed of message: string


    /// A hospital number is seven digits.
    let isHospitalNumber (pid: string) =
        not (isNull pid) && pid.Length = 7 && pid |> Seq.forall Char.IsDigit


    /// Merges the records of the production and the archive database: every admission and every signal once.
    let merge a b =
        {
            Admissions = a.Admissions @ b.Admissions |> List.distinctBy _.AdmissionId
            Signals = a.Signals @ b.Signals |> List.distinct
        }


    /// Reads the record of a hospital number from the source with the queries of the settings: MV6 from both its
    /// databases, the data platform from its single database. The token cancels the read.
    let fetch settings timeout source hn ct =
        let queries = settings |> Mapping.queriesOf source

        task {
            match source with
            | PatientDataSource.Mv6(prod, arch) ->
                let! p = Sql.readRecord prod timeout queries hn ct
                let! a = Sql.readRecord arch timeout queries hn ct
                return merge p a
            | PatientDataSource.DataPlatform conn -> return! Sql.readRecord conn timeout queries hn ct
        }


    /// Reads the patient with a patient id at now. Ok None when the source has no admission for the hospital number.
    let read settings timeout source now pid =
        async {
            if not (isHospitalNumber pid) then
                return Error ReadError.NotAHospitalNumber
            else
                match! Sql.run timeout (fetch settings timeout source pid) with
                | Error msg -> return Error(ReadError.SourceFailed msg)
                | Ok record ->
                    match record |> Mapping.toPatient settings now pid with
                    | Ok pat -> return Ok(Some pat)
                    | Error Mapping.MappingError.NoAdmission -> return Ok None
                    | Error err -> return Error(ReadError.NoPatient err)
        }
