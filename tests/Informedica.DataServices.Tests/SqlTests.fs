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

            test "run cancels a read at the time limit" {
                let mutable work = Task.CompletedTask

                let read (ct: CancellationToken) =
                    work <- Task.Delay(Timeout.Infinite, ct)

                    task {
                        do! work
                        return 1
                    }

                Sql.run (TimeSpan.FromMilliseconds 50.) read |> Expect.isError "the read failed"
                SpinWait.SpinUntil((fun () -> work.IsCompleted), TimeSpan.FromSeconds 1.)
                |> ignore
                work.IsCanceled |> Expect.isTrue "the read is stopped"
            }

            test "a text signal reads the text of its choice" {
                let sql = Sql.signalsQuery Sql.dataPlatform MappingTests.ids
                sql |> Expect.stringContains "text signals" "icc_mv6.TextSignals s"

                sql
                |> Expect.stringContains "the choice" "pt.ParameterID = s.ParameterID AND pt.TextID = s.TextID"
            }
        ]
