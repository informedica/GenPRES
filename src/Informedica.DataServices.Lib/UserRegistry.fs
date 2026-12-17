namespace Informedica.DataServices.Lib


/// Looks up a login of the identity provider in the users of the source: the queries of the settings, mapped by Users.
module UserRegistry =

    open System


    /// The connection the users are read from: MV6 from the production database, as users are not archived; the data
    /// platform from its single database.
    let connectionOf source =
        match source with
        | PatientDataSource.Mv6(prod, _) -> prod
        | PatientDataSource.DataPlatform conn -> conn


    /// Looks up a login, with the roles of the user types in the settings. Ok None when the source has no single active
    /// user with a role for it; Error with the message when the source could not be read.
    let read settings timeout source login =
        async {
            match Users.normalizeLogin login with
            | "" -> return Ok None
            | login ->
                let queries = settings |> Mapping.queriesOf source
                let! users = Sql.run timeout (Sql.readUsers (connectionOf source) timeout queries login)
                return users |> Result.map (Users.toRegisteredUser settings)
        }


    /// How long an open patient file counts as the active patient: an entry opened longer ago is taken to be left
    /// open by a crash or a lost connection.
    let maxOpenAge = TimeSpan.FromHours 24.


    /// The hospital number of the first row; None without a row or with a blank number.
    let firstPatient rows =
        rows
        |> List.tryHead
        |> Option.bind snd
        |> Option.map (fun (hn: string) -> hn.Trim())
        |> Option.filter (String.IsNullOrWhiteSpace >> not)


    /// The hospital number of the patient a login has open in the source, opened within maxOpenAge before now, in the
    /// local time of the source. Ok None when there is none.
    let activePatient settings timeout source (now: DateTime) login =
        async {
            match Users.normalizeLogin login with
            | "" -> return Ok None
            | login ->
                let queries = settings |> Mapping.queriesOf source
                let read = Sql.readActivePatient (connectionOf source) timeout queries login (now - maxOpenAge)
                let! rows = Sql.run timeout read
                return rows |> Result.map firstPatient
        }
