-- Demo queries of the hospital patient data provider, for SQL Server. The tables and the columns of the tables are
-- made up: an installation replaces this file with its own queries. The server reads it at start-up with
-- patient-data.json, and does not start when a query, a parameter or a placeholder is missing.
--
-- A line "-- name: " starts each query. A query only reads. It returns the columns by the names shown here, and takes
-- its values from the SQL parameters, which the server fills in. {schema} is the schema of the source in
-- patient-data.json.

-- name: admissions
-- Every admission of the hospital number @hn. AdmissionId is an int. Bed is the name of the bed, null when it is not
-- known.
SELECT a.Id AS AdmissionId, a.HospitalNumber, a.LastName, a.FirstName, a.BirthDate,
       a.Admitted AS AdmissionDate, a.Discharged AS DischargeDate, a.Ward AS LogicalUnit, a.Bed
FROM {schema}.DemoAdmissions a
WHERE a.HospitalNumber = @hn

-- name: signals
-- The valid signals of every admission of the hospital number @hn, with the value in the column of its kind: a
-- number with the name of its unit, a date or a text. {numberIds}, {dateIds} and {textIds} are the parameter ids
-- of patient-data.json, by kind. ParameterId is an int and NumberValue a decimal: cast a number of another type, as
-- in CAST(s.Value AS decimal(18, 4)) AS NumberValue. The server leaves out a row without a value.
SELECT s.HospitalNumber, s.ParameterId, s.Time, s.NumberValue, s.UnitName, s.DateValue, s.TextValue
FROM {schema}.DemoSignals s
WHERE s.HospitalNumber = @hn
  AND s.IsValid = 1
  AND (s.ParameterId IN ({numberIds}) OR s.ParameterId IN ({dateIds}) OR s.ParameterId IN ({textIds}))

-- name: users
-- The users with the login @login, or with a domain login that matches the LIKE pattern @domainLogin, which has
-- ! as its escape character; a row per user type of a user. UserId is an int; IsDeleted and IsServiceUser are bits
-- that are never null.
SELECT u.Id AS UserId, u.Login, u.FirstName, u.LastName, u.UserType, u.Mail, u.IsDeleted, u.IsServiceUser
FROM {schema}.DemoUsers u
WHERE u.Login = @login OR u.Login LIKE @domainLogin ESCAPE '!'

-- name: activePatient
-- The login and the hospital number of the patient the user has open, opened at @since or later; the first row
-- counts.
SELECT TOP 1 o.Login, o.HospitalNumber
FROM {schema}.DemoOpenPatients o
WHERE (o.Login = @login OR o.Login LIKE @domainLogin ESCAPE '!')
  AND o.OpenedAt >= @since
ORDER BY o.OpenedAt DESC
