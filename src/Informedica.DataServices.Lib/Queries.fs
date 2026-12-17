namespace Informedica.DataServices.Lib


/// The queries on the source, as the queries file gives them: the checks on a query and the text that is sent to the
/// source. Pure: no database.
module Queries =

    open System
    open System.Text.RegularExpressions


    /// What the code needs of a query: the SQL parameters and placeholders its text must hold and the columns it must
    /// return.
    type Contract =
        {
            /// The name of the query in the queries file.
            Name: string
            /// The SQL parameters the code gives a value.
            Parameters: string list
            /// The placeholders the text must hold, without the braces. The placeholder schema is always allowed.
            Placeholders: string list
            /// The columns the code reads, by name.
            Columns: string list
        }


    /// The placeholder of the schema of the source.
    let schemaPlaceholder = "schema"


    /// The admissions of the hospital number @hn.
    let admissions =
        {
            Name = "admissions"
            Parameters = [ "@hn" ]
            Placeholders = []
            Columns =
                [
                    "AdmissionId"
                    "HospitalNumber"
                    "LastName"
                    "FirstName"
                    "BirthDate"
                    "AdmissionDate"
                    "DischargeDate"
                    "LogicalUnit"
                ]
        }


    /// The number, date and text signals of every admission of the hospital number @hn.
    let signals =
        {
            Name = "signals"
            Parameters = [ "@hn" ]
            Placeholders = [ "numberIds"; "dateIds"; "textIds" ]
            Columns =
                [
                    "HospitalNumber"
                    "ParameterId"
                    "Time"
                    "NumberValue"
                    "UnitName"
                    "DateValue"
                    "TextValue"
                ]
        }


    /// The users with the login @login or a domain login like @domainLogin, a row per user type of a user.
    let users =
        {
            Name = "users"
            Parameters = [ "@login"; "@domainLogin" ]
            Placeholders = []
            Columns =
                [
                    "UserId"
                    "Login"
                    "FirstName"
                    "LastName"
                    "UserType"
                    "Mail"
                    "IsDeleted"
                    "IsServiceUser"
                ]
        }


    /// The patient the user with the login @login or a domain login like @domainLogin has open since @since.
    let activePatient =
        {
            Name = "activePatient"
            Parameters = [ "@login"; "@domainLogin"; "@since" ]
            Placeholders = []
            Columns = [ "Login"; "HospitalNumber" ]
        }


    /// Returns the text of a query with every string literal and comment replaced by a space.
    let removeStringsAndComments sql =
        // One pass from left to right, so that a comment sign in a string and a quote in a comment are skipped.
        // Block comments can be nested; n counts the open ones.
        Regex.Replace(sql, @"'[^']*'|--.*|/\*(?:/\*(?<n>)|\*/(?<-n>)|(?!/\*|\*/)[\s\S])*(?(n)(?!))\*/", " ")


    /// Returns the parameters and placeholders that are missing from the text of a query, and the placeholders in the
    /// text that the code does not fill in. A parameter or placeholder in a string or a comment does not count.
    let problems contract sql =
        let sql = removeStringsAndComments sql

        let hasParameter name =
            Regex.IsMatch(sql, $@"(?<![\w@])%s{Regex.Escape name}\b", RegexOptions.IgnoreCase)

        let placeholders =
            [ for m in Regex.Matches(sql, @"\{(\w+)\}") -> m.Groups[1].Value ]
            |> List.distinct

        [
            for p in contract.Parameters do
                if not (hasParameter p) then
                    $"the parameter %s{p} is missing"
            for p in contract.Placeholders |> List.except placeholders do
                $"the placeholder {{%s{p}}} is missing"
            for p in placeholders |> List.except (schemaPlaceholder :: contract.Placeholders) do
                $"the placeholder {{%s{p}}} is unknown"
        ]


    /// Returns the columns of the contract that are not in the columns a query returns, compared without case.
    let missingColumns contract columns =
        contract.Columns
        |> List.filter (fun c ->
            columns
            |> List.exists (fun x -> String.Equals(x, c, StringComparison.OrdinalIgnoreCase))
            |> not
        )


    /// Fills in the placeholders of a query with the values given by name.
    let fill values sql =
        values
        |> List.fold (fun (sql: string) (name, value: string) -> sql.Replace($"{{%s{name}}}", value)) sql


    /// The ids as a comma separated list for an IN condition.
    let idList ids = ids |> List.map string |> String.concat ", "


    /// The values of the placeholders of the signals query. The ids are whole numbers of the mapping file, never input.
    let idValues ids =
        let numberIds =
            [ ids.BirthWeight; ids.Height; ids.GestationalDays; ids.GestationalWeeks ]
            @ ids.Weights

        [
            "numberIds", idList numberIds
            "dateIds", idList [ ids.BirthDate ]
            "textIds", idList [ ids.Gender ]
        ]


    /// The queries with the schema and the parameter ids filled in, as they are sent to the source.
    let forSchema schema ids (queries: SourceQueries) =
        let fill = fill ((schemaPlaceholder, schema) :: idValues ids)

        {
            Admissions = fill queries.Admissions
            Signals = fill queries.Signals
            Users = fill queries.Users
            ActivePatient = fill queries.ActivePatient
        }
