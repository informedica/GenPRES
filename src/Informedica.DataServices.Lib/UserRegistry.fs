namespace Informedica.DataServices.Lib


/// Looks up a login of the identity provider in the users of the source: the queries of Sql, mapped by Users.
module UserRegistry =

    open System


    /// The connection and the schema the users are read from: MV6 from the production database, as users are not
    /// archived; the data platform from its single database.
    let connectionOf source =
        match source with
        | PatientDataSource.Mv6(prod, _) -> prod, Sql.mv6
        | PatientDataSource.DataPlatform conn -> conn, Sql.dataPlatform


    /// Looks up a login, with the roles of the user types in the settings. Ok None when the source has no single active
    /// user with a role for it; Error with the message when the source could not be read.
    let read settings timeout source login =
        async {
            match Users.normalizeLogin login with
            | "" -> return Ok None
            | login ->
                let conn, schema = connectionOf source
                let! users = Sql.run timeout (Sql.readUsers conn timeout schema login)
                return users |> Result.map (Users.toRegisteredUser settings)
        }


    /// How long an open patient file counts as the active patient: an entry opened longer ago is taken to be left
    /// open by a crash or a lost connection.
    let maxOpenAge = TimeSpan.FromHours 24.


    /// The hospital number of the patient a login has open in the source, opened within maxOpenAge before now, in the
    /// local time of the source. Ok None when there is none.
    let activePatient timeout source (now: DateTime) login =
        async {
            match Users.normalizeLogin login with
            | "" -> return Ok None
            | login ->
                let conn, schema = connectionOf source
                return! Sql.run timeout (Sql.readActivePatient conn timeout schema login (now - maxOpenAge))
        }
