namespace Informedica.DataServices.Lib


/// The queries on the source, one template for MV6 and the data platform: they differ only in the schema.
module Sql =

    open System
    open System.Data
    open System.Threading
    open System.Threading.Tasks
    open Microsoft.Data.SqlClient


    /// The schema of the tables in the MV6 database itself.
    let mv6 = "dbo"


    /// The schema of the tables in the data platform's copy of MV6.
    let dataPlatform = "icc_mv6"


    /// The admissions of the hospital number @hn, with the name of the logical unit. Junk admissions are left out.
    let admissionsQuery schema =
        $"""
SELECT p.PatientID, p.HospitalNumber, p.LastName, p.FirstName, p.BirthDate,
       p.AddmissionDate, p.DischargeDate, lu.Name AS LogicalUnit
FROM %s{schema}.Patients p
LEFT JOIN %s{schema}.LogicalUnits lu ON lu.LogicalUnitID = p.LogicalUnitID
WHERE p.HospitalNumber = @hn
  AND ISNULL(p.IsJunk, 0) = 0
"""


    /// The ids as a comma separated list for an IN condition.
    let idList ids = ids |> List.map string |> String.concat ", "


    /// The number, date and text signals of the parameter ids for every admission of the hospital number @hn, a text
    /// signal with the text of its choice. Signals marked as an error and signals of junk admissions are left out. The
    /// ids are integers of the mapping file, never input.
    let signalsQuery schema ids =
        let numberIds =
            [ ids.BirthWeight; ids.Height; ids.GestationalDays; ids.GestationalWeeks ]
            @ ids.Weights

        $"""
SELECT s.ParameterID, s.Time, CAST(s.Value AS decimal(18, 4)) AS NumberValue, u.UnitName, CAST(NULL AS datetime) AS DateValue,
       CAST(NULL AS nvarchar(255)) AS TextValue
FROM %s{schema}.Signals s
JOIN %s{schema}.Patients p ON p.PatientID = s.PatientID
JOIN %s{schema}.Parameters par ON par.ParameterID = s.ParameterID
LEFT JOIN %s{schema}.Units u ON u.UnitID = par.UnitID
WHERE p.HospitalNumber = @hn
  AND ISNULL(p.IsJunk, 0) = 0
  AND s.ParameterID IN (%s{idList numberIds})
  AND s.Value IS NOT NULL
  AND ISNULL(s.Error, 0) = 0
UNION ALL
SELECT s.ParameterID, s.Time, NULL, NULL, s.Value, NULL
FROM %s{schema}.DateTimeSignals s
JOIN %s{schema}.Patients p ON p.PatientID = s.PatientID
WHERE p.HospitalNumber = @hn
  AND ISNULL(p.IsJunk, 0) = 0
  AND s.ParameterID IN (%s{idList [ ids.BirthDate ]})
  AND s.Value IS NOT NULL
  AND ISNULL(s.Error, 0) = 0
UNION ALL
SELECT s.ParameterID, s.Time, NULL, NULL, NULL, pt.Text
FROM %s{schema}.TextSignals s
JOIN %s{schema}.Patients p ON p.PatientID = s.PatientID
JOIN %s{schema}.ParametersText pt ON pt.ParameterID = s.ParameterID AND pt.TextID = s.TextID
WHERE p.HospitalNumber = @hn
  AND ISNULL(p.IsJunk, 0) = 0
  AND s.ParameterID IN (%s{idList [ ids.Gender ]})
  AND pt.Text IS NOT NULL
  AND ISNULL(s.Error, 0) = 0
"""


    /// The value of the column name in the current row of the reader; None for a database null.
    let private opt<'T> (r: SqlDataReader) name =
        let i = r.GetOrdinal name
        if r.IsDBNull i then None else Some(r.GetFieldValue<'T> i)


    /// Reads every row of a query, with the parameters addParameters adds, mapped by row. The token cancels the
    /// connection, the query and the read of the rows.
    let private readAll conn (timeout: TimeSpan) sql addParameters row (ct: CancellationToken) =
        task {
            use connection = new SqlConnection(conn)
            do! connection.OpenAsync ct
            use cmd = new SqlCommand(sql, connection)
            cmd.CommandTimeout <- int timeout.TotalSeconds
            addParameters cmd.Parameters
            use! r = cmd.ExecuteReaderAsync ct
            let rows = ResizeArray()

            while! r.ReadAsync ct do
                rows.Add(row r)

            return rows |> List.ofSeq
        }


    /// Adds the hospital number as @hn.
    let private addHospitalNumber (hn: string) (ps: SqlParameterCollection) =
        ps.Add("@hn", SqlDbType.VarChar, 50).Value <- hn


    /// Runs a read with a time limit of twice the query timeout: the result, or the message of the failure. At the
    /// time limit the token of the read is cancelled, which stops the read.
    let run (timeout: TimeSpan) (read: CancellationToken -> Task<'T>) =
        use cts = new CancellationTokenSource(timeout + timeout)

        try
            (read cts.Token).WaitAsync(cts.Token).GetAwaiter().GetResult() |> Ok
        with e ->
            Error e.Message


    /// Reads the admissions of a hospital number.
    let readAdmissions conn timeout schema hn ct =
        readAll
            conn
            timeout
            (admissionsQuery schema)
            (addHospitalNumber hn)
            (fun r ->
                {
                    AdmissionId = r.GetInt32(r.GetOrdinal "PatientID")
                    HospitalNumber = r.GetString(r.GetOrdinal "HospitalNumber")
                    LastName = opt r "LastName"
                    FirstName = opt r "FirstName"
                    BirthDate = opt r "BirthDate"
                    AdmissionDate = opt r "AddmissionDate"
                    DischargeDate = opt r "DischargeDate"
                    LogicalUnit = opt r "LogicalUnit"
                }
            )
            ct


    /// Reads the signals of the parameter ids for a hospital number.
    let readSignals conn timeout schema ids hn ct =
        readAll
            conn
            timeout
            (signalsQuery schema ids)
            (addHospitalNumber hn)
            (fun r ->
                let value =
                    match opt<decimal> r "NumberValue", opt<DateTime> r "DateValue", opt<string> r "TextValue" with
                    | Some v, _, _ -> SignalValue.Number(v, opt r "UnitName")
                    | None, Some dt, _ -> SignalValue.Date dt
                    | None, None, Some t -> SignalValue.Text t
                    // The query reads no signal without a value; a number of zero is read as no value.
                    | None, None, None -> SignalValue.Number(0m, None)

                {
                    ParameterId = r.GetInt32(r.GetOrdinal "ParameterID")
                    Time = r.GetDateTime(r.GetOrdinal "Time")
                    Value = value
                }
            )
            ct


    /// Reads the record of a hospital number from one database, with the signals of the parameter ids, until the
    /// token is cancelled.
    let readRecord conn timeout schema ids hn ct =
        task {
            let! admissions = readAdmissions conn timeout schema hn ct
            let! signals = readSignals conn timeout schema ids hn ct

            return
                {
                    Admissions = admissions
                    Signals = signals
                }
        }
