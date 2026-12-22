/// The migration runner of the session store's database on both engines: the embedded scripts applied in
/// order, once each, each with its `schema_version` row, the append-only rule the schema holds, and the
/// `order_plan` table's unique constraint as the adapter will meet it. The PostgreSQL tests run when
/// GENPRES_TEST_PG holds a connection string to a server whose user may create databases.
module Informedica.GenPRES.Server.Tests.SqlSchemaTests

open System
open System.Data.Common
open System.IO
open Expecto
open Expecto.Flip
open Microsoft.Data.Sqlite
open Npgsql
open ServerApi
open ServerApi.SqlSchema


/// The connection string of the PostgreSQL server for the tests, from GENPRES_TEST_PG.
let testServer () =
    Environment.GetEnvironmentVariable "GENPRES_TEST_PG"
    |> Option.ofObj
    |> Option.filter (String.IsNullOrWhiteSpace >> not)


/// The engines the SQL tests run on: SQLite always, PostgreSQL when GENPRES_TEST_PG is set.
let engines () =
    [
        Engine.Sqlite
        if testServer () |> Option.isSome then
            Engine.Postgres
    ]


/// Runs the tests of an engine once for each engine in engines (), in a test list named after the engine.
let onEngines name (tests: Engine -> Test list) =
    testList name [ for engine in engines () -> testList $"%A{engine}" (tests engine) ]


/// The connection string of the PostgreSQL server for the tests. Raises InvalidOperationException when
/// GENPRES_TEST_PG is not set.
let testServerOrFail () =
    testServer ()
    |> Option.defaultWith (fun () -> invalidOp "GENPRES_TEST_PG is not set")


/// Runs a statement on the PostgreSQL server of GENPRES_TEST_PG, outside any database of a test.
let onTestServer sql =
    use conn = new NpgsqlConnection(testServerOrFail ())
    conn.Open()
    use cmd = conn.CreateCommand()
    cmd.CommandText <- sql
    cmd.ExecuteNonQuery() |> ignore


/// Makes a fresh, empty database of the engine. SQLite: a temporary file without pooling, so that it can be
/// deleted on every OS. PostgreSQL: a new database on the server of GENPRES_TEST_PG.
let freshDb engine =
    match engine with
    | Engine.Sqlite ->
        let path = Path.Combine(Path.GetTempPath(), $"genpres-%s{Guid.NewGuid().ToString()}.db")

        {
            Engine = engine
            ConnectionString = SqliteConnectionStringBuilder(DataSource = path, Pooling = false).ToString()
        }
    | Engine.Postgres ->
        let id = Guid.NewGuid().ToString "N"
        let name = $"genpres_test_%s{id}"
        onTestServer $"create database %s{name}"

        {
            Engine = engine
            ConnectionString =
                NpgsqlConnectionStringBuilder(testServerOrFail (), Database = name, Pooling = false).ToString()
        }


/// Removes a database freshDb made: deletes the SQLite file, drops the PostgreSQL database with force.
let removeDb db =
    match db.Engine with
    | Engine.Sqlite -> File.Delete(SqliteConnectionStringBuilder(db.ConnectionString).DataSource)
    | Engine.Postgres ->
        let name = NpgsqlConnectionStringBuilder(db.ConnectionString).Database
        onTestServer $"drop database %s{name} with (force)"


/// Runs f on a fresh database of the engine and removes the database afterwards.
let withDb engine (f: Database -> 'a) =
    let db = freshDb engine

    try
        f db
    finally
        removeDb db


/// The database as a connection that refuses every write: SQLite opens the file read-only, PostgreSQL makes
/// every transaction read-only.
let readOnlyOf db =
    match db.Engine with
    | Engine.Sqlite ->
        { db with
            ConnectionString =
                SqliteConnectionStringBuilder(db.ConnectionString, Mode = SqliteOpenMode.ReadOnly).ToString()
        }
    | Engine.Postgres ->
        { db with
            ConnectionString =
                NpgsqlConnectionStringBuilder(db.ConnectionString, Options = "-c default_transaction_read_only=on")
                    .ToString()
        }


/// A database of the engine that cannot be opened: a SQLite file in a folder that does not exist, a
/// PostgreSQL server on a port nothing listens on.
let unreachable engine =
    {
        Engine = engine
        ConnectionString =
            match engine with
            | Engine.Sqlite ->
                SqliteConnectionStringBuilder(
                    DataSource = Path.Combine(Path.GetTempPath(), $"genpres-%s{Guid.NewGuid().ToString()}", "x.db"),
                    Pooling = false
                )
                    .ToString()
            | Engine.Postgres -> "Host=localhost;Port=1;Username=x;Password=x;Database=x;Timeout=1;Pooling=false"
    }


/// Runs a statement with named parameters on a connection of its own and returns the count of rows it changed.
let run db (sql: string) (parameters: (string * obj) list) =
    use conn = Database.connect db
    conn.Open()
    use cmd = conn.CreateCommand()
    cmd.CommandText <- sql

    for name, value in parameters do
        cmd |> addParameter name value

    cmd.ExecuteNonQuery()


let scalar db (sql: string) =
    use conn = Database.connect db
    conn.Open()
    use cmd = conn.CreateCommand()
    cmd.CommandText <- sql
    cmd.ExecuteScalar()


/// The names of the tables of the database.
let tablesOf db =
    let sql =
        match db.Engine with
        | Engine.Sqlite -> "select name from sqlite_master where type = 'table'"
        | Engine.Postgres -> "select table_name from information_schema.tables where table_schema = 'public'"

    use conn = Database.connect db
    conn.Open()
    use cmd = conn.CreateCommand()
    cmd.CommandText <- sql
    use r = cmd.ExecuteReader()

    [
        while r.Read() do
            r.GetString 0
    ]


/// The PostgreSQL database with connection pooling on, as a server opens it.
let pooled db =
    { db with ConnectionString = NpgsqlConnectionStringBuilder(db.ConnectionString, Pooling = true).ToString() }


/// Tells whether a new session can take the migration lock. The database of freshDb has pooling off, so
/// the session ends when its connection closes and releases the lock.
let lockIsFree db =
    scalar db $"select pg_try_advisory_lock(%i{migrationLockKey})" :?> bool


/// A migration whose script fails at its second statement, after the first one ran.
let brokenMigration =
    SqlSchema.ofScripts
        [
            ("Sql/001-broken.sql", "create table t (a integer); create table t (a integer);")
        ]


let insertVersion db (versionId: string) (no: int64) =
    run
        db
        """
        insert into order_plan
            (version_id, no, patient_id, base, signed_by_user_id, signed_by_display_name,
             signed_at, verified, json_version, plan)
        values (@id, @no, 'patient-1', null, 'user-1', 'Prescriber', @at, 1, 1, '{}')
        """
        [ "@id", box versionId; "@no", box no; "@at", box 1_765_000_000_000L ]
    |> ignore


/// True when the database refuses what f writes with an error that isExpected accepts.
let refusedWith isExpected (f: unit -> unit) =
    try
        f ()
        false
    with :? DbException as e ->
        isExpected e


/// True when the database refuses what f writes, whatever the error.
let refusedBy f = f |> refusedWith (fun _ -> true)


/// True when the database refuses the statement.
let refuses db sql = refusedBy (fun () -> run db sql [] |> ignore)


/// True when the append-only rule of the table refuses the statement. A refusal by a foreign key, or by the rule of
/// another table, does not count.
let refusesAsAppendOnly db (table: string) sql =
    (fun () -> run db sql [] |> ignore)
    |> refusedWith _.Message.Contains($"%s{table} is append-only")


/// True when the exception is a broken constraint: a reference, a check, a not null or a unique key.
let isConstraintFailure (e: DbException) =
    match e with
    | :? SqliteException as e -> e.SqliteErrorCode = 19
    | :? PostgresException as e -> e.SqlState.StartsWith "23"
    | _ -> false


let tests engine =
    [
        test "a fresh database gets the embedded migrations, in order, and their tables" {
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> Expect.equal "every migration, in order" [ 1 ]

                    scalar db "select count(*) from schema_version"
                    |> Convert.ToInt64
                    |> Expect.equal "schema_version records them" 1L

                    // named one by one, so that a migration missing from the assembly's
                    // resources fails here instead of at the first request that needs its rows
                    let tables = tablesOf db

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
                            "pharmacy_send"
                        ] do
                        tables |> Expect.contains $"the table %s{table}" table
                )
        }

        test "the constraints of the credential tables hold on a migrated database" {
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> ignore

                    // the references are only worth writing while the provider enforces them:
                    // Microsoft.Data.Sqlite turns foreign_keys on by default, and a release
                    // that turned it off would make every reference in the schema decorative
                    if engine = Engine.Sqlite then
                        scalar db "pragma foreign_keys"
                        |> unbox<int64>
                        |> Expect.equal "foreign keys are enforced" 1L

                    let refused what sql parameters =
                        try
                            run db sql parameters |> ignore
                            failtest $"%s{what} should be refused"
                        with :? DbException as e ->
                            e |> isConstraintFailure |> Expect.isTrue $"%s{what} is a constraint failure"

                    refused
                        "a try against a code that does not exist"
                        "insert into code_try (code_id, at) values (99, 0)"
                        []

                    refused
                        "a spending of a code that does not exist"
                        "insert into code_spent (code_id, at) values (99, 0)"
                        []

                    refused
                        "dropping an attempt that was never made"
                        "insert into enrolment_dropped (attempt, at) values ('a-1', 0)"
                        []

                    // a PIN is a salt and a hash together, or neither: half of one would verify
                    // nothing and could not be told from a credential without a PIN
                    refused
                        "a credential with a salt and no hash"
                        "insert into credential_event (user_id, event, pin_salt, wrong_count, at) values ('u', 'pin-set', @salt, 0, 0)"
                        [ ("@salt", box [| 0uy |]) ]

                    run
                        db
                        "insert into credential_event (user_id, event, wrong_count, at) values ('u', 'seeded', 0, 0)"
                        []
                    |> Expect.equal "a credential without a PIN is a credential" 1
                )
        }

        test "a second apply applies nothing" {
            withDb
                engine
                (fun db ->
                    let applied = SqlSchema.apply db |> List.length

                    SqlSchema.apply db |> Expect.isEmpty "nothing above the highest number"

                    scalar db "select count(*) from schema_version"
                    |> Convert.ToInt64
                    |> Expect.equal "the same rows" (int64 applied)
                )
        }

        test "unix milliseconds read back as an int64" {
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> ignore
                    insertVersion db "plan-1" 1L

                    scalar db "select signed_at from order_plan"
                    |> Expect.equal "int64" (box 1_765_000_000_000L)
                )
        }

        test "a PIN derivation reads back as the same bytes" {
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> ignore

                    run
                        db
                        "insert into credential_event (user_id, event, pin_salt, pin_hash, wrong_count, at) values ('u', 'pin-set', @s, @h, 0, 1)"
                        [ "@s", box [| 1uy; 2uy |]; "@h", box [| 3uy; 4uy |] ]
                    |> ignore

                    scalar db "select pin_hash from credential_event"
                    |> Expect.equal "bytes" (box [| 3uy; 4uy |])
                )
        }

        test "a second order plan version with the same number is a unique violation" {
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> ignore
                    insertVersion db "plan-1" 1L

                    try
                        insertVersion db "plan-2" 1L
                        failtest "the insert should be refused"
                    with :? DbException as e ->
                        e |> SqlDatabase.isSameNumber |> Expect.isTrue $"the same number: %s{e.Message}"
                )
        }

        test "a unique violation on another constraint is not the same number" {
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> ignore
                    insertVersion db "plan-1" 1L

                    try
                        insertVersion db "plan-1" 2L
                        failtest "the insert should be refused"
                    with :? DbException as e ->
                        e |> SqlDatabase.isSameNumber |> Expect.isFalse "a repeated version id"
                )
        }

        test "an order plan row holds all four identity columns or none, and both EHR columns or neither" {
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> ignore

                    refuses
                        db
                        """
                        insert into order_plan
                            (version_id, no, patient_id, signed_by_user_id, signed_by_display_name,
                             signed_at, verified, json_version, plan, patient_name)
                        values ('v-1', 1, 'p', 'u', 'U', 0, 1, 1, '{}', 'Name')
                        """
                    |> Expect.isTrue "a name without a birthdate is refused"

                    refuses
                        db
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
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> ignore
                    insertVersion db "plan-1" 1L

                    run db "insert into audit_entry (at, action, outcome) values (1, 'launched', 'ok')" []
                    |> ignore

                    run
                        db
                        "insert into credential_event (user_id, event, wrong_count, at) values ('u', 'seeded', 0, 0)"
                        []
                    |> ignore

                    run
                        db
                        """
                        insert into pharmacy_send
                            (version_id, document_set, sent_by_user_id, sent_by_display_name, sent_at)
                        values ('plan-1', 'nicu', 'u', 'U', 0)
                        """
                        []
                    |> ignore

                    for table, column in
                        [
                            ("order_plan", "plan")
                            ("audit_entry", "outcome")
                            ("credential_event", "event")
                            ("pharmacy_send", "sent_by_display_name")
                        ] do
                        refusesAsAppendOnly db table $"update %s{table} set %s{column} = 'x'"
                        |> Expect.isTrue $"an update of %s{table}"

                        refusesAsAppendOnly db table $"delete from %s{table}"
                        |> Expect.isTrue $"a delete from %s{table}"

                    scalar db "select plan from order_plan" |> Expect.equal "unchanged" (box "{}")
                )
        }

        test "a launch row cannot be updated but can be swept" {
            withDb
                engine
                (fun db ->
                    SqlSchema.apply db |> ignore

                    run
                        db
                        "insert into launch_record (nonce, state, patient_id, public_key, expiry) values ('n', 's', 'p', 'k', 0)"
                        []
                    |> ignore

                    refuses db "update launch_record set patient_id = 'q'"
                    |> Expect.isTrue "an update"
                    refuses db "delete from launch_record" |> Expect.isFalse "a delete"
                )
        }

        test "a failing migration rolls back and records nothing" {
            withDb
                engine
                (fun db ->
                    refusedBy (fun () -> SqlSchema.applyAll db brokenMigration |> ignore)
                    |> Expect.isTrue "the script fails"

                    tablesOf db
                    |> Expect.all "the first statement, which ran, is rolled back" (fun t -> t <> "t")

                    scalar db "select count(*) from schema_version"
                    |> Convert.ToInt64
                    |> Expect.equal "nothing recorded" 0L
                )
        }

        if engine = Engine.Sqlite then

            test "the file is deleted after" {
                let mutable kept = ""
                withDb engine (fun db -> kept <- SqliteConnectionStringBuilder(db.ConnectionString).DataSource)

                File.Exists kept |> Expect.isFalse "withDb deletes the file"
            }

        if engine = Engine.Postgres then
            test "a kept table cannot be truncated" {
                withDb
                    engine
                    (fun db ->
                        SqlSchema.apply db |> ignore
                        insertVersion db "plan-1" 1L

                        refusesAsAppendOnly db "order_plan" "truncate order_plan cascade"
                        |> Expect.isTrue "a truncate"

                        refusesAsAppendOnly db "pharmacy_send" "truncate pharmacy_send"
                        |> Expect.isTrue "a truncate of the sends"
                    )
            }

            test "servers that start together apply each migration once" {
                withDb
                    engine
                    (fun db ->
                        [ 1..4 ]
                        |> List.map (fun _ -> async { return SqlSchema.apply db })
                        |> Async.Parallel
                        |> Async.RunSynchronously
                        |> Array.toList
                        |> List.concat
                        |> Expect.equal "each once" [ 1 ]
                    )
            }

            test "a run on a pooled connection releases the lock" {
                withDb
                    engine
                    (fun db ->
                        pooled db |> SqlSchema.apply |> ignore

                        lockIsFree db |> Expect.isTrue "another session takes the lock"
                    )
            }

            test "a failing run on a pooled connection releases the lock" {
                withDb
                    engine
                    (fun db ->
                        refusedBy (fun () -> SqlSchema.applyAll (pooled db) brokenMigration |> ignore)
                        |> Expect.isTrue "the script fails"

                        lockIsFree db |> Expect.isTrue "another session takes the lock"
                    )
            }
    ]


[<Tests>]
let schemaTests =
    testList
        "SqlSchema"
        [
            onEngines "on each engine" tests

            test "each engine has its own embedded migrations" {
                let assembly = typeof<Migration>.Assembly

                for engine in [ Engine.Sqlite; Engine.Postgres ] do
                    SqlSchema.embedded engine assembly
                    |> List.map _.Name
                    |> Expect.equal $"%A{engine}" [ $"Sql/%s{Engine.folder engine}/001-schema.sql" ]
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
