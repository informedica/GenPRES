namespace Informedica.DataServices.Lib


/// Runs the queries of the queries file on the source and reads their rows.
module Sql =

    open System
    open System.Data
    open System.Data.Common
    open System.Threading
    open System.Threading.Tasks
    open Microsoft.Data.SqlClient


    /// The value of the column name in the current row of the reader; None for a database null.
    let private opt<'T> (r: DbDataReader) name =
        let i = r.GetOrdinal name
        if r.IsDBNull i then None else Some(r.GetFieldValue<'T> i)


    /// Raises an error when a query does not return every column of its contract. The message holds no values.
    let checkColumns contract (r: DbDataReader) =
        match
            [ for i in 0 .. r.FieldCount - 1 -> r.GetName i ]
            |> Queries.missingColumns contract
        with
        | [] -> ()
        | missing ->
            let missing = missing |> String.concat ", "
            raise (InvalidOperationException $"the %s{contract.Name} query does not return: %s{missing}")


    /// Reads every row of a reader, mapped by row. A query without a column of its contract is an error, also when it
    /// returns no rows.
    let readRows contract row (r: DbDataReader) (ct: CancellationToken) =
        task {
            checkColumns contract r
            let rows = ResizeArray()

            while! r.ReadAsync ct do
                rows.Add(row r)

            return rows |> List.ofSeq
        }


    /// Reads every row of a query, with the parameters addParameters adds, mapped by row. The token cancels the
    /// connection, the query and the read of the rows.
    let private readAll conn (timeout: TimeSpan) contract sql addParameters row (ct: CancellationToken) =
        task {
            use connection = new SqlConnection(conn)
            do! connection.OpenAsync ct
            use cmd = new SqlCommand(sql, connection)
            cmd.CommandTimeout <- int timeout.TotalSeconds
            addParameters cmd.Parameters
            use! r = cmd.ExecuteReaderAsync ct
            return! readRows contract row r ct
        }


    /// Adds the hospital number as @hn.
    let private addHospitalNumber (hn: string) (ps: SqlParameterCollection) =
        ps.Add("@hn", SqlDbType.VarChar, 50).Value <- hn


    /// Returns the rows when isRequested holds for every row, else raises an error: a query that returns the data of
    /// another patient or user is wrong, so none of its rows is used. The message holds no values.
    let onlyRequested (contract: Queries.Contract) isRequested rows =
        if rows |> List.forall isRequested then
            rows
        else
            raise (InvalidOperationException $"the %s{contract.Name} query returns rows of another patient or user")


    /// Whether the hospital number of a row is the hospital number hn, without the spaces around it. A row without a
    /// hospital number is not.
    let isHospitalNumberOf hn (hospitalNumber: string option) =
        hospitalNumber |> Option.exists (fun other -> other.Trim() = hn)


    /// Runs a read with a time limit of twice the query timeout: the result, or the message of the failure. At the
    /// time limit the token of the read is cancelled, which stops the read, and a read that does not stop is no longer
    /// waited for. No thread waits for the read. When the caller cancels, the read stops and the returned work ends in
    /// a cancellation, not an Error.
    let run (timeout: TimeSpan) (read: CancellationToken -> Task<'T>) =
        let attempt (caller: CancellationToken) =
            task {
                use cts = CancellationTokenSource.CreateLinkedTokenSource caller
                cts.CancelAfter(timeout + timeout)

                try
                    let reading = read cts.Token
                    // Ends when the token is cancelled, also when the read ignores the token.
                    let limit = Task.Delay(Timeout.Infinite, cts.Token)
                    let! first = Task.WhenAny(reading, limit)

                    if obj.ReferenceEquals(first, reading) then
                        let! value = reading
                        return Ok value
                    else
                        return! Task.FromCanceled<Result<'T, string>> cts.Token
                with
                | :? OperationCanceledException when caller.IsCancellationRequested ->
                    return! Task.FromCanceled<Result<'T, string>> caller
                | e -> return Error e.Message
            }

        async {
            let! caller = Async.CancellationToken
            return! attempt caller |> Async.AwaitTask
        }


    /// The admission of the current row of the reader.
    let admissionRow (r: DbDataReader) =
        {
            AdmissionId = r.GetInt32(r.GetOrdinal "AdmissionId")
            HospitalNumber = r.GetString(r.GetOrdinal "HospitalNumber")
            LastName = opt r "LastName"
            FirstName = opt r "FirstName"
            BirthDate = opt r "BirthDate"
            AdmissionDate = opt r "AdmissionDate"
            DischargeDate = opt r "DischargeDate"
            LogicalUnit = opt r "LogicalUnit"
            Bed = opt r "Bed"
        }


    /// Reads the admissions of a hospital number.
    let readAdmissions conn timeout (queries: SourceQueries) hn ct =
        task {
            let! rows =
                readAll conn timeout Queries.admissions queries.Admissions (addHospitalNumber hn) admissionRow ct

            return
                rows
                |> onlyRequested Queries.admissions (fun a -> Some a.HospitalNumber |> isHospitalNumberOf hn)
        }


    /// The hospital number and the signal of the current row of the reader; no signal for a row without a value.
    let signalRow (r: DbDataReader) =
        let value =
            match opt<decimal> r "NumberValue", opt<DateTime> r "DateValue", opt<string> r "TextValue" with
            | Some v, _, _ -> Some(SignalValue.Number(v, opt r "UnitName"))
            | None, Some dt, _ -> Some(SignalValue.Date dt)
            | None, None, Some t -> Some(SignalValue.Text t)
            | None, None, None -> None

        opt<string> r "HospitalNumber",
        value
        |> Option.map (fun value ->
            {
                ParameterId = r.GetInt32(r.GetOrdinal "ParameterId")
                Time = r.GetDateTime(r.GetOrdinal "Time")
                Value = value
            }
        )


    /// Reads the signals of a hospital number. A row without a value is left out, so that it does not hide an earlier
    /// signal with a value.
    let readSignals conn timeout (queries: SourceQueries) hn ct =
        task {
            let! rows = readAll conn timeout Queries.signals queries.Signals (addHospitalNumber hn) signalRow ct
            return
                rows
                |> onlyRequested Queries.signals (fst >> isHospitalNumberOf hn)
                |> List.choose snd
        }


    /// Reads the record of a hospital number from one database, until the token is cancelled.
    let readRecord conn timeout queries hn ct =
        task {
            let! admissions = readAdmissions conn timeout queries hn ct
            let! signals = readSignals conn timeout queries hn ct

            return
                {
                    Admissions = admissions
                    Signals = signals
                }
        }


    /// The LIKE pattern of a domain login: any domain, a backslash, then the login with the LIKE characters escaped by
    /// an exclamation mark.
    let domainLoginPattern (login: string) =
        let escaped = login.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_").Replace("[", "![")

        $"%%\\%s{escaped}"


    /// Adds the login as @login and its domain login pattern as @domainLogin.
    let private addLogin (login: string) (ps: SqlParameterCollection) =
        ps.Add("@login", SqlDbType.NVarChar, 255).Value <- login
        ps.Add("@domainLogin", SqlDbType.NVarChar, 600).Value <- domainLoginPattern login


    /// The user of the current row of the reader.
    let userRow (r: DbDataReader) =
        {
            UserId = r.GetInt32(r.GetOrdinal "UserId")
            Login = r.GetString(r.GetOrdinal "Login")
            FirstName = opt r "FirstName"
            LastName = opt r "LastName"
            UserType = opt r "UserType"
            Mail = opt r "Mail"
            IsDeleted = r.GetBoolean(r.GetOrdinal "IsDeleted")
            IsServiceUser = r.GetBoolean(r.GetOrdinal "IsServiceUser")
        }


    /// Whether a login of a row is the bare login, compared as a bare login without case.
    let isLoginOf login other =
        String.Equals(Users.normalizeLogin other, login, StringComparison.OrdinalIgnoreCase)


    /// Reads the rows of the users of a bare login.
    let readUsers conn timeout queries login ct =
        task {
            let! rows = readAll conn timeout Queries.users queries.Users (addLogin login) userRow ct
            return rows |> onlyRequested Queries.users (fun u -> u.Login |> isLoginOf login)
        }


    /// The login and the hospital number of the current row of the reader.
    let activePatientRow (r: DbDataReader) =
        r.GetString(r.GetOrdinal "Login"), opt<string> r "HospitalNumber"


    /// Reads the login and the hospital number of each row of the active patient query for a bare login and a time
    /// since when the patient is open. The first row is the patient that counts.
    let readActivePatient conn timeout queries login (since: DateTime) ct =
        task {
            let! rows =
                readAll
                    conn
                    timeout
                    Queries.activePatient
                    queries.ActivePatient
                    (fun ps ->
                        addLogin login ps
                        ps.Add("@since", SqlDbType.DateTime).Value <- since
                    )
                    activePatientRow
                    ct

            return rows |> onlyRequested Queries.activePatient (fst >> isLoginOf login)
        }
