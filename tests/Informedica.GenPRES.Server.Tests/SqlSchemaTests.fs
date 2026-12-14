/// The migration runner of the session store's SQLite database: the embedded scripts applied in
/// order, once each, each with its `schema_version` row, the append-only rule the schema holds, and
/// the `order_plan` table's unique constraint as the adapter will meet it.
module Informedica.GenPRES.Server.Tests.SqlSchemaTests

open System
open System.IO
open Expecto
open Expecto.Flip
open Microsoft.Data.Sqlite
open ServerApi


/// Runs `f` on the connection string of a fresh temporary database file, without pooling so
/// that the file can be deleted on every OS, and deletes the file afterwards.
let withDb (f: string -> 'a) =
    let path = Path.Combine(Path.GetTempPath(), $"genpres-%s{Guid.NewGuid().ToString()}.db")

    let cs = SqliteConnectionStringBuilder(DataSource = path, Pooling = false).ToString()

    try
        f cs
    finally
        File.Delete path


let scalar (cs: string) (sql: string) =
    use conn = new SqliteConnection(cs)
    conn.Open()
    use cmd = conn.CreateCommand()
    cmd.CommandText <- sql
    cmd.ExecuteScalar()


let insertVersion (cs: string) (versionId: string) (no: int) =
    use conn = new SqliteConnection(cs)
    conn.Open()
    use cmd = conn.CreateCommand()

    cmd.CommandText <-
        """
        insert into order_plan
            (version_id, no, patient_id, base, signed_by_user_id, signed_by_display_name,
             signed_at, verified, json_version, plan)
        values (@id, @no, 'patient-1', null, 'user-1', 'Prescriber', 0, 1, 1, '{}')
        """

    cmd |> SqlSchema.addParameter "@id" versionId
    cmd |> SqlSchema.addParameter "@no" no
    cmd.ExecuteNonQuery() |> ignore


/// True when the database refuses what f writes.
let refusedBy (f: unit -> unit) =
    try
        f ()
        false
    with :? SqliteException ->
        true


/// True when the database refuses the statement.
let refuses (cs: string) (sql: string) = refusedBy (fun () -> scalar cs sql |> ignore)


[<Tests>]
let tests =
    testList
        "SqlSchema"
        [
            test "a fresh file gets the embedded migrations, in order, and their tables" {
                withDb (fun cs ->
                    SqlSchema.apply cs |> Expect.equal "every migration, in order" [ 1 ]

                    scalar cs "select group_concat(migration) from schema_version"
                    |> string
                    |> Expect.equal "schema_version records them" "1"

                    // named one by one, so that a migration missing from the assembly's
                    // resources fails here instead of at the first request that needs its rows
                    let tables =
                        scalar
                            cs
                            "select group_concat(name) from (select name from sqlite_master where type = 'table' order by name)"
                        |> string
                        |> fun names -> names.Split ','

                    for table in
                        [
                            "order_plan"
                            "launch_record"
                            "launch_outcome"
                            "session"
                            "session_opened_with"
                            "session_seen"
                            "session_ending"
                            "session_acknowledged"
                            "credential_event"
                            "confirmation_code"
                            "code_try"
                            "code_spent"
                            "enrolment"
                            "enrolment_dropped"
                            "data_notice"
                            "challenge"
                            "challenge_spent"
                            "submission_answer"
                            "audit_entry"
                        ] do
                        tables |> Expect.contains $"the table %s{table}" table
                )
            }

            test "the constraints of the credential tables hold on a migrated database" {
                withDb (fun cs ->
                    SqlSchema.apply cs |> ignore

                    // the references are only worth writing while the provider enforces them:
                    // Microsoft.Data.Sqlite turns `foreign_keys` on by default, and a release
                    // that turned it off would make every `references` in the schema decorative
                    scalar cs "pragma foreign_keys"
                    |> unbox<int64>
                    |> Expect.equal "foreign keys are enforced" 1L

                    let refused what sql =
                        use conn = new SqliteConnection(cs)
                        conn.Open()
                        use cmd = conn.CreateCommand()
                        cmd.CommandText <- sql

                        try
                            cmd.ExecuteNonQuery() |> ignore
                            failtest $"%s{what} should be refused"
                        with :? SqliteException as e ->
                            e.SqliteErrorCode |> Expect.equal $"%s{what} is a constraint failure" 19

                    refused
                        "a try against a code that does not exist"
                        "insert into code_try (code_id, at) values (99, 0)"

                    refused
                        "a spending of a code that does not exist"
                        "insert into code_spent (code_id, at) values (99, 0)"

                    refused
                        "dropping an attempt that was never made"
                        "insert into enrolment_dropped (attempt, at) values ('a-1', 0)"

                    // a PIN is a salt and a hash together, or neither: half of one would verify
                    // nothing and could not be told from a credential without a PIN
                    refused
                        "a credential with a salt and no hash"
                        "insert into credential_event (user_id, event, pin_salt, wrong_count, at) values ('u', 'pin-set', x'00', 0, 0)"

                    use conn = new SqliteConnection(cs)
                    conn.Open()
                    use cmd = conn.CreateCommand()

                    cmd.CommandText <-
                        "insert into credential_event (user_id, event, wrong_count, at) values ('u', 'seeded', 0, 0)"

                    cmd.ExecuteNonQuery()
                    |> Expect.equal "a credential without a PIN is a credential" 1
                )
            }

            test "a second apply applies nothing" {
                withDb (fun cs ->
                    let applied = SqlSchema.apply cs |> List.length

                    SqlSchema.apply cs |> Expect.isEmpty "nothing above the highest number"

                    scalar cs "select count(*) from schema_version"
                    |> unbox<int64>
                    |> Expect.equal "the same rows" (int64 applied)
                )
            }

            test "a second order plan version with the same number is a unique violation" {
                withDb (fun cs ->
                    SqlSchema.apply cs |> ignore
                    insertVersion cs "plan-1" 1

                    try
                        insertVersion cs "plan-2" 1
                        failtest "the insert should be refused"
                    with :? SqliteException as e ->
                        e.SqliteErrorCode |> Expect.equal "SQLITE_CONSTRAINT" 19
                        e.SqliteExtendedErrorCode |> Expect.equal "SQLITE_CONSTRAINT_UNIQUE" 2067

                        e.Message.Contains "order_plan.patient_id, order_plan.no"
                        |> Expect.isTrue "the message names the two columns"
                )
            }

            test "an order plan row holds all four identity columns or none, and both EHR columns or neither" {
                withDb (fun cs ->
                    SqlSchema.apply cs |> ignore

                    refuses
                        cs
                        """
                        insert into order_plan
                            (version_id, no, patient_id, signed_by_user_id, signed_by_display_name,
                             signed_at, verified, json_version, plan, patient_name)
                        values ('v-1', 1, 'p', 'u', 'U', 0, 1, 1, '{}', 'Name')
                        """
                    |> Expect.isTrue "a name without a birthdate is refused"

                    refuses
                        cs
                        """
                        insert into order_plan
                            (version_id, no, patient_id, signed_by_user_id, signed_by_display_name,
                             signed_at, verified, json_version, plan, ehr_json_version)
                        values ('v-1', 1, 'p', 'u', 'U', 0, 1, 1, '{}', 2)
                        """
                    |> Expect.isTrue "an EHR structure version without EHR data is refused"
                )
            }

            test "a kept row cannot be updated or deleted" {
                withDb (fun cs ->
                    SqlSchema.apply cs |> ignore
                    insertVersion cs "plan-1" 1

                    scalar cs "insert into audit_entry (at, action, outcome) values (1, 'launched', 'ok')"
                    |> ignore

                    scalar
                        cs
                        "insert into credential_event (user_id, event, wrong_count, at) values ('u', 'seeded', 0, 0)"
                    |> ignore

                    for table, column in
                        [
                            ("order_plan", "plan")
                            ("audit_entry", "outcome")
                            ("credential_event", "event")
                        ] do
                        refuses cs $"update %s{table} set %s{column} = 'x'"
                        |> Expect.isTrue $"an update of %s{table}"

                        refuses cs $"delete from %s{table}" |> Expect.isTrue $"a delete from %s{table}"

                    scalar cs "select plan from order_plan" |> Expect.equal "unchanged" (box "{}")
                )
            }

            test "a launch row cannot be updated but can be swept" {
                withDb (fun cs ->
                    SqlSchema.apply cs |> ignore

                    scalar
                        cs
                        "insert into launch_record (nonce, state, patient_id, public_key, expiry) values ('n', 's', 'p', 'k', 0)"
                    |> ignore

                    refuses cs "update launch_record set patient_id = 'q'"
                    |> Expect.isTrue "an update"
                    refuses cs "delete from launch_record" |> Expect.isFalse "a delete"
                )
            }

            test "a failing migration rolls back and records nothing" {
                withDb (fun cs ->
                    let broken =
                        SqlSchema.ofScripts
                            [
                                ("Sql/001-broken.sql", "create table t (a integer); create table t (a integer);")
                            ]

                    Expect.throwsT<SqliteException>
                        "the script fails"
                        (fun () -> SqlSchema.applyAll cs broken |> ignore)

                    scalar cs "select count(*) from sqlite_master where type = 'table' and name = 't'"
                    |> unbox<int64>
                    |> Expect.equal "the first statement, which ran, is rolled back" 0L

                    scalar cs "select count(*) from schema_version"
                    |> unbox<int64>
                    |> Expect.equal "nothing recorded" 0L
                )
            }

            test "the file is deleted after" {
                let mutable kept = ""
                withDb (fun cs -> kept <- SqliteConnectionStringBuilder(cs).DataSource)

                File.Exists kept |> Expect.isFalse "withDb deletes the file"
            }

            test "the embedded migrations are the one SQLite schema" {
                SqlSchema.embedded typeof<SqlSchema.Migration>.Assembly
                |> List.map _.Name
                |> Expect.equal "the schema" [ "Sql/sqlite/001-schema.sql" ]
            }

            test "migrations apply by name, ordinal, and the numbers must rise" {
                SqlSchema.ofScripts [ ("Sql/010-b.sql", ""); ("Sql/002-a.sql", "") ]
                |> List.map _.Number
                |> Expect.equal "zero-padded names sort as numbers" [ 2; 10 ]

                Expect.throwsT<InvalidOperationException>
                    "a name without a number"
                    (fun () -> SqlSchema.ofScripts [ ("Sql/order-plan.sql", "") ] |> ignore)

                Expect.throwsT<InvalidOperationException>
                    "two scripts with one number"
                    (fun () -> SqlSchema.ofScripts [ ("Sql/001-a.sql", ""); ("Sql/001-b.sql", "") ] |> ignore)
            }
        ]
