module SqlTests

open System
open System.Threading
open System.Threading.Tasks
open Expecto
open Expecto.Flip
open Informedica.DataServices.Lib


[<Tests>]
let tests =
    testList
        "Sql"
        [
            test "the mv6 queries read dbo" {
                let sql = Sql.admissionsQuery Sql.mv6 + Sql.signalsQuery Sql.mv6 MappingTests.ids
                sql |> Expect.stringContains "dbo" "dbo.Patients"
                sql.Contains "icc_mv6" |> Expect.isFalse "not the data platform schema"
            }

            test "the data platform queries read icc_mv6" {
                let sql =
                    Sql.admissionsQuery Sql.dataPlatform
                    + Sql.signalsQuery Sql.dataPlatform MappingTests.ids
                sql |> Expect.stringContains "schema" "icc_mv6.Signals"
                sql.Contains "dbo." |> Expect.isFalse "not the mv6 schema"
            }

            test "the hospital number is a parameter, the ids are inlined" {
                let sql = Sql.signalsQuery Sql.mv6 MappingTests.ids
                sql |> Expect.stringContains "parameter" "@hn"
                sql
                |> Expect.stringContains "number ids" "IN (54, 42, 3640, 3641, 50, 51, 52, 53, 55, 56)"
                sql |> Expect.stringContains "date ids" "IN (47)"
                sql |> Expect.stringContains "text ids" "IN (5373)"
            }

            test "the signals of junk admissions are left out" {
                let sql = Sql.signalsQuery Sql.mv6 MappingTests.ids

                sql.Split "ISNULL(p.IsJunk, 0) = 0"
                |> Array.length
                |> Expect.equal "in the number, date and text signals" 4
            }

            testAsync "run cancels a read at the time limit" {
                let work = ref Task.CompletedTask

                let read (ct: CancellationToken) =
                    work.Value <- Task.Delay(Timeout.Infinite, ct)

                    task {
                        do! work.Value
                        return 1
                    }

                let! result = Sql.run (TimeSpan.FromMilliseconds 50.) read
                result |> Expect.isError "the read failed"
                SpinWait.SpinUntil((fun () -> work.Value.IsCompleted), TimeSpan.FromSeconds 1.)
                |> ignore
                work.Value.IsCanceled |> Expect.isTrue "the read is stopped"
            }

            testAsync "run ends at the time limit when the read ignores the token" {
                let never = TaskCompletionSource<int>()
                let! result = Sql.run (TimeSpan.FromMilliseconds 50.) (fun _ -> never.Task)
                result |> Expect.isError "the read failed"
            }

            test "a caller that cancels stops the read, and the run ends in a cancellation, not an Error" {
                let work = ref Task.CompletedTask

                let read (ct: CancellationToken) =
                    work.Value <- Task.Delay(Timeout.Infinite, ct)

                    task {
                        do! work.Value
                        return 1
                    }

                use cts = new CancellationTokenSource(TimeSpan.FromMilliseconds 50.)

                let run = Async.StartAsTask(Sql.run (TimeSpan.FromSeconds 30.) read, cancellationToken = cts.Token)

                SpinWait.SpinUntil((fun () -> run.IsCompleted), TimeSpan.FromSeconds 5.)
                |> ignore
                let cancelled =
                    run.IsCanceled
                    || run.IsFaulted
                       && run.Exception.InnerExceptions
                          |> Seq.forall (fun e -> e :? OperationCanceledException)

                cancelled |> Expect.isTrue "the run ends in a cancellation"
                work.Value.IsCanceled |> Expect.isTrue "the read is stopped"
            }

            test "a text signal reads the text of its choice" {
                let sql = Sql.signalsQuery Sql.dataPlatform MappingTests.ids
                sql |> Expect.stringContains "text signals" "icc_mv6.TextSignals s"

                sql
                |> Expect.stringContains "the choice" "pt.ParameterID = s.ParameterID AND pt.TextID = s.TextID"
            }
        ]


[<Tests>]
let userTests =
    testList
        "Sql users"
        [
            test "the users query reads the user types through the role tables and matches a domain login" {
                let sql = Sql.usersQuery Sql.mv6
                sql |> Expect.stringContains "profiles" "dbo.Roles_UserRoles"
                sql |> Expect.stringContains "user type" "ut.UserTypeID = rpc.UserTypeID"
                sql
                |> Expect.stringContains "login" "u.Login = @login OR u.Login LIKE @domainLogin"
            }

            test "the data platform users query reads icc_mv6" {
                let sql = Sql.usersQuery Sql.dataPlatform + Sql.activePatientQuery Sql.dataPlatform
                sql |> Expect.stringContains "the schema" "icc_mv6.Users"
                sql.Contains "dbo." |> Expect.isFalse "not the mv6 schema"
            }

            test "the domain login pattern escapes the LIKE characters" {
                Sql.domainLoginPattern "jan_de%vries"
                |> Expect.equal "escaped" @"%\jan!_de!%vries"
            }

            test "the active patient query takes the open file the login opened last" {
                let sql = Sql.activePatientQuery Sql.mv6
                sql |> Expect.stringContains "log" "dbo.UsersPatientsLog upl"
                sql |> Expect.stringContains "open" "upl.ToTime IS NULL"
                sql |> Expect.stringContains "not stale" "upl.FromTime >= @since"
                sql |> Expect.stringContains "latest" "ORDER BY upl.FromTime DESC"
            }

            test "the active patient query leaves out deleted users and service users" {
                let sql = Sql.activePatientQuery Sql.mv6
                sql |> Expect.stringContains "deleted" "ISNULL(u.IsDeleted, 0) = 0"
                sql |> Expect.stringContains "service" "ISNULL(u.IsServiceUser, 0) = 0"
            }
        ]
