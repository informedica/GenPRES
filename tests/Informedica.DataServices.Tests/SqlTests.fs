module SqlTests

open System
open System.Data
open System.Threading
open System.Threading.Tasks
open Expecto
open Expecto.Flip
open Informedica.DataServices.Lib


/// A database null.
let none = box DBNull.Value


/// A reader over rows with these columns, each with its name and type.
let reader columns rows =
    let table = new DataTable()

    for name, t: Type in columns do
        table.Columns.Add(name, t) |> ignore

    for row: obj list in rows do
        row |> Array.ofList |> table.Rows.Add |> ignore

    table.CreateDataReader()


/// A read that stores its token and then waits until the token is cancelled.
let readUntilCancelled (token: CancellationToken ref) ct =
    token.Value <- ct

    task {
        do! Task.Delay(Timeout.Infinite, ct)
        return 1
    }


[<Tests>]
let tests =
    testList
        "Sql"
        [
            testTask "the signals are read by the names of the columns, in any order, a row without a value as none" {
                let time = DateTime(2026, 12, 1, 8, 0, 0)
                let date = DateTime(2026, 11, 19)

                use reader =
                    reader
                        [
                            "TextValue", typeof<string>
                            "DateValue", typeof<DateTime>
                            "UnitName", typeof<string>
                            "NumberValue", typeof<decimal>
                            "Time", typeof<DateTime>
                            "ParameterId", typeof<int>
                            "HospitalNumber", typeof<string>
                        ]
                        [
                            [ none; none; "kg"; 1.2m; time; 3; "1234567" ]
                            [ none; date; none; none; time; 1; "1234567" ]
                            [ "Male"; none; none; none; time; 8; "1234567" ]
                            [ none; none; none; none; time.AddDays 1.; 3; "1234567" ]
                        ]

                let! rows = Sql.readRows Queries.signals Sql.signalRow reader CancellationToken.None

                let signal id value =
                    Some "1234567",
                    Some
                        {
                            ParameterId = id
                            Time = time
                            Value = value
                        }

                rows
                |> Expect.equal
                    "a number, a date, a text and no signal"
                    [
                        signal 3 (SignalValue.Number(1.2m, Some "kg"))
                        signal 1 (SignalValue.Date date)
                        signal 8 (SignalValue.Text "Male")
                        Some "1234567", None
                    ]
            }

            testTask "the admissions are read by the names of the columns, in any order" {
                let birthDate = DateTime(2026, 11, 19)
                let admitted = DateTime(2026, 11, 20)
                let discharged = DateTime(2026, 11, 25)

                use reader =
                    reader
                        [
                            "Bed", typeof<string>
                            "LogicalUnit", typeof<string>
                            "DischargeDate", typeof<DateTime>
                            "AdmissionDate", typeof<DateTime>
                            "BirthDate", typeof<DateTime>
                            "FirstName", typeof<string>
                            "LastName", typeof<string>
                            "HospitalNumber", typeof<string>
                            "AdmissionId", typeof<int>
                        ]
                        [
                            [
                                "12"
                                "Demo NICU"
                                discharged
                                admitted
                                birthDate
                                "Piet"
                                "Jansen"
                                "1234567"
                                1
                            ]
                            [ none; none; none; none; none; none; none; "1234567"; 2 ]
                        ]

                let! rows = Sql.readRows Queries.admissions Sql.admissionRow reader CancellationToken.None

                rows
                |> Expect.equal
                    "a full admission and one with only the required columns"
                    [
                        {
                            AdmissionId = 1
                            HospitalNumber = "1234567"
                            LastName = Some "Jansen"
                            FirstName = Some "Piet"
                            BirthDate = Some birthDate
                            AdmissionDate = Some admitted
                            DischargeDate = Some discharged
                            LogicalUnit = Some "Demo NICU"
                            Bed = Some "12"
                        }
                        {
                            AdmissionId = 2
                            HospitalNumber = "1234567"
                            LastName = None
                            FirstName = None
                            BirthDate = None
                            AdmissionDate = None
                            DischargeDate = None
                            LogicalUnit = None
                            Bed = None
                        }
                    ]
            }

            testTask "a query without a column of its contract fails, also without rows" {
                use reader = reader [ ("Login", typeof<string>) ] []

                let! result =
                    Sql.run (TimeSpan.FromSeconds 5.) (Sql.readRows Queries.activePatient Sql.activePatientRow reader)

                result
                |> Expect.equal "the column" (Error "the activePatient query does not return: HospitalNumber")
            }

            testTask "an admissions query without the column Bed fails" {
                use reader =
                    Queries.admissions.Columns
                    |> List.filter ((<>) "Bed")
                    |> List.map (fun name -> name, typeof<string>)
                    |> fun columns -> reader columns []

                let! result =
                    Sql.run (TimeSpan.FromSeconds 5.) (Sql.readRows Queries.admissions Sql.admissionRow reader)

                result
                |> Expect.equal "the column" (Error "the admissions query does not return: Bed")
            }

            test "a hospital number of a row is the requested one when it is the same without spaces" {
                [ Some "1234567"; Some " 1234567 "; Some "7654321"; None ]
                |> List.map (Sql.isHospitalNumberOf "1234567")
                |> Expect.equal "the same number, also padded" [ true; true; false; false ]
            }

            testTask "rows that are not all requested fail without a value in the message" {
                let check rows =
                    Sql.run
                        (TimeSpan.FromSeconds 5.)
                        (fun _ ->
                            task {
                                return rows |> Sql.onlyRequested Queries.signals (Sql.isHospitalNumberOf "1234567")
                            }
                        )

                let! same = check [ Some "1234567"; Some " 1234567 " ]

                same
                |> Expect.equal "the requested rows" (Ok [ Some "1234567"; Some " 1234567 " ])

                let! other = check [ Some "1234567"; Some "7654321" ]
                let! missing = check [ Some "1234567"; None ]

                [ other; missing ]
                |> List.distinct
                |> Expect.equal "refused" [ Error "the signals query returns rows of another patient or user" ]
            }

            testAsync "run cancels a read at the time limit" {
                let token = ref CancellationToken.None
                let! result = Sql.run (TimeSpan.FromMilliseconds 50.) (readUntilCancelled token)
                result |> Expect.isError "the read failed"
                token.Value.IsCancellationRequested |> Expect.isTrue "the read is stopped"
            }

            testAsync "run ends at the time limit when the read ignores the token" {
                let never = TaskCompletionSource<int>()
                let! result = Sql.run (TimeSpan.FromMilliseconds 50.) (fun _ -> never.Task)
                result |> Expect.isError "the read failed"
            }

            testAsync "a caller that cancels stops the read, and the run ends in a cancellation, not an Error" {
                let token = ref CancellationToken.None
                use cts = new CancellationTokenSource()

                // Runs on this thread until the read waits, so the read has started before the caller cancels.
                let run =
                    Async.StartImmediateAsTask(
                        Sql.run (TimeSpan.FromMinutes 1.) (readUntilCancelled token),
                        cancellationToken = cts.Token
                    )

                token.Value.CanBeCanceled |> Expect.isTrue "the read started"
                cts.Cancel()

                // Cancel has cancelled the token of the read when it returns. Checked before the wait, because the time
                // limit of the run also cancels the token.
                token.Value.IsCancellationRequested |> Expect.isTrue "the read is stopped"

                // Ends when the run ends and does not raise the cancellation.
                let! _ = Task.WhenAny [| run :> Task |] |> Async.AwaitTask

                let cancelled =
                    run.IsCanceled
                    || run.IsFaulted
                       && run.Exception.InnerExceptions
                          |> Seq.forall (fun e -> e :? OperationCanceledException)

                cancelled |> Expect.isTrue "the run ends in a cancellation"
            }
        ]


[<Tests>]
let userTests =
    testList
        "Sql users"
        [
            test "the domain login pattern escapes the LIKE characters" {
                Sql.domainLoginPattern "jan_de%vries"
                |> Expect.equal "escaped" @"%\jan!_de!%vries"
            }

            test "a login of a row is the requested one as a domain login and in another case, not as another login" {
                [ "jan"; "DEMO\\JAN"; "jan@example.org"; "DEMO\\piet" ]
                |> List.map (Sql.isLoginOf "jan")
                |> Expect.equal "the login" [ true; true; true; false ]
            }

            test "the active patient is the hospital number of the first row" {
                [
                    [ "jan", Some " 1234567 "; "jan", Some "7654321" ]
                    [ "jan", None; "jan", Some "7654321" ]
                    [ ("jan", Some " ") ]
                    [ ("jan", None) ]
                    []
                ]
                |> List.map UserRegistry.firstPatient
                |> Expect.equal "the first" [ Some "1234567"; None; None; None; None ]
            }

            testTask "the users are read by the names of the columns, in any order" {
                use reader =
                    reader
                        [
                            "IsServiceUser", typeof<bool>
                            "IsDeleted", typeof<bool>
                            "Mail", typeof<string>
                            "UserType", typeof<string>
                            "LastName", typeof<string>
                            "FirstName", typeof<string>
                            "Login", typeof<string>
                            "UserId", typeof<int>
                        ]
                        [
                            [ false; true; "jan@example.org"; "Demo doctor"; "Jansen"; "Jan"; "jan"; 1 ]
                            [ true; false; none; none; none; none; "service"; 2 ]
                        ]

                let! rows = Sql.readRows Queries.users Sql.userRow reader CancellationToken.None

                rows
                |> Expect.equal
                    "a full user and one with only the required columns"
                    [
                        {
                            UserId = 1
                            Login = "jan"
                            FirstName = Some "Jan"
                            LastName = Some "Jansen"
                            UserType = Some "Demo doctor"
                            Mail = Some "jan@example.org"
                            IsDeleted = true
                            IsServiceUser = false
                        }
                        {
                            UserId = 2
                            Login = "service"
                            FirstName = None
                            LastName = None
                            UserType = None
                            Mail = None
                            IsDeleted = false
                            IsServiceUser = true
                        }
                    ]
            }

            testTask "the active patients are read by the names of the columns, in any order" {
                use reader =
                    reader
                        [ "HospitalNumber", typeof<string>; "Login", typeof<string> ]
                        [ [ "1234567"; "jan" ]; [ none; "jan" ] ]

                let! rows = Sql.readRows Queries.activePatient Sql.activePatientRow reader CancellationToken.None

                rows
                |> Expect.equal "with and without a number" [ "jan", Some "1234567"; "jan", None ]
            }

            test "the users are read from the production database of mv6 or the data platform, each in its schema" {
                [ PatientDataSource.Mv6("prod", "arch"); PatientDataSource.DataPlatform "conn" ]
                |> List.map (fun source ->
                    UserRegistry.connectionOf source, (MappingTests.settings |> Mapping.queriesOf source).Users
                )
                |> Expect.equal
                    "the connection and the users query"
                    [
                        "prod", "SELECT * FROM demo.U WHERE L = @login OR L LIKE @domainLogin"
                        "conn", "SELECT * FROM demo_copy.U WHERE L = @login OR L LIKE @domainLogin"
                    ]
            }
        ]
