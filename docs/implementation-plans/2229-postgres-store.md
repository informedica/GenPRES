# Implementation plan for issue #2229: a PostgreSQL store for production

2026-12-14. Drafted for review. Function names and line numbers are from `master` at `ad45ce82`. The code was
prototyped in a separate worktree first; this plan migrates that prototype.

## Problem description

The session and record store runs on SQLite only, through `Microsoft.Data.Sqlite`
([ADR-0007](../adr/0007-session-persistence.md) § 4). SQLite is one file for one server process, so it cannot serve
several servers or a drain on upgrade, and production refuses `GENPRES_DB_CONNECTION` (`validateStore`,
`Server.fs:202`). Production has no store. The issue asks for a PostgreSQL adapter behind the same port, chosen by
configuration, with the same migrations and insert-only rules; production accepts PostgreSQL and still refuses
SQLite, and the store tests run against both engines.

## Approaches considered

How the adapter reaches two engines:

1. A second adapter for PostgreSQL beside the SQLite one.
2. One adapter written against the generic ADO.NET types (`DbConnection`, `DbTransaction`, `DbDataReader`), with the
   engine only where the SQL or the error codes differ.

Where the SQL of each engine lives:

1. One set of scripts, rewritten for PostgreSQL at load time.
2. A folder of migrations for each engine.

Where the insert-only rule is enforced: in the adapter only, in PostgreSQL only, or in both engines by triggers.

How the PostgreSQL tests run: against a container the tests start themselves, or against a server named by a
setting, which CI provides as a service and which a developer may leave unset.

How the engine is chosen: from the form of the connection string, or by a setting of its own.

The migrations 001 to 010: kept and ported to PostgreSQL one by one, or reset to one schema script per engine.

## Chosen approach

The choices are the user's, made in the issue discussion and during the prototype.

- **One adapter on the generic ADO.NET types.** Parameters are named with `@`, which both drivers accept. The SQL is
  written so both engines run it: `on conflict do nothing` in place of `insert or ignore`, and an `exists` wrapped in
  `case when`, because PostgreSQL returns a boolean.
- **A folder of migrations for each engine**, `Sql/sqlite/` and `Sql/postgres/`, embedded in the server assembly.
  Both build the same tables and columns.
- **The migrations are reset** to one schema script for each engine, `001-schema.sql`. GenPRES is in alpha and holds
  no production data. A SQLite file made before the reset is deleted: the runner would count its old migrations as
  applied and run on the old tables.
- **The insert-only rule is enforced in both engines** by triggers. The 13 tables that keep every row (order plan,
  sessions, credentials, enrolment, audit) refuse an update and a delete, and on PostgreSQL a truncate. The 6 tables
  that a sweep may clear (launch rows, notices, challenges, answers) refuse an update only.
- **Columns that belong together are held together by checks** in the schema, not by the loader: the EHR data and
  its JSON version on `order_plan`, `session_opened_with`, `data_notice` and `challenge`, and the four identity
  columns of `order_plan`. The loader branches for half-present columns go, as unreachable.
- **The migration runner stays in-house.** On PostgreSQL it holds an advisory lock for the whole run, so two servers
  starting together apply each migration once.
- **Npgsql** is the driver, in the `Main` Paket group.
- **`GENPRES_DB_ENGINE`** names the engine of `GENPRES_DB_CONNECTION`: `sqlite`, the default when unset or blank, or
  `postgres`; any other value refuses the start. Production refuses a SQLite store. The parse lives in `Config`, as
  the other settings do.
- **The PostgreSQL tests run when `GENPRES_TEST_PG` holds a connection string**, and are skipped without it. CI sets
  it on the ubuntu leg, with a `postgres:17` service container.
- **The demo credentials are seeded only in demo mode.** `prepareStore` (`ServerApi.Adapters.fs:315`) seeds them on
  every store today; that never mattered while production refused a store.
- Audit retention and its legal basis (#516, #824) are waived for this issue; production still refuses every launch
  until the scope switch (#580).

## Confidence

High. The prototype passed the full server suite, 3101 tests on SQLite alone and 3283 with PostgreSQL (the same
store tests over both engines, plus the truncate refusal and four concurrent migration runners), the dependency rule
check, the schema diagram check and Fantomas. The app ran on a local PostgreSQL 17 with `GENPRES_DB_ENGINE=postgres`:
the migration was applied, the demo credentials seeded, and a signed order plan reached `order_plan` with its
session and audit rows. Not checked: the CI service container on GitHub (an empty image is meant to skip it on the
Windows leg). Step 7, PostgreSQL in Docker Compose, was not prototyped: it is checked in its own pull request.

## Steps

Each step is one pull request that addresses #2229, with its tests moved from the prototype; step 7 has no
prototype. Steps 1 and 3 change no
behaviour. Until step 6 no setting selects PostgreSQL, and production keeps refusing a store. Between steps 6 and 7
the server runs on PostgreSQL from `dotnet run`, but not in the container: `compose.yaml` does not yet forward
`GENPRES_DB_ENGINE`. Steps 1, 2 and 4 go
over the 200-line limit, and their pull requests say so: step 1 because the parameter change touches every
statement, steps 2 and 4 because each holds a schema script of about 360 lines.

### Step 1: the adapter on the generic ADO.NET types (server)

A pure refactor over SQLite: no behaviour changes.

- `src/Informedica.GenPRES.Server/ServerApi.SqlAdapters.fs`: `SqliteConnection`, `SqliteTransaction` and
  `SqliteDataReader` become `DbConnection`, `DbTransaction` and `DbDataReader` in `execute` (line 87), `command`
  (line 510), `rows` (line 521), `exec` (line 801), `run` (line 829), `appendAudit` (line 1260) and every loader that
  takes a connection (`loadLaunch` line 538 to the functions after line 1552). One `SqliteConnection` is still made,
  where a connection is opened (`applyAll` line 101, `loadRecords` line 333, `runWrites` line 1295, `withConnection`
  in `load` line 1866, `seed` line 1938).
- Every parameter is named with `@` in place of `$`, and added through a helper `addParameter` on
  `CreateParameter`, in place of the SQLite-only `AddWithValue`.
- `insert or ignore` becomes `on conflict do nothing` (lines 977, 1008, 1015, 1063, 1084). The `exists` selects of
  `loadCode` (line 1365) and `loadChallenge` (line 1490) are wrapped in `case when ... then 1 else 0 end`.
- `isSameNumber` (line 427) takes an `exn` and tests its type itself, so `runWrites` (line 1307) passes it any
  failure.
- Tests: `SqlSchemaTests.fs`, `SqlRecordTests.fs`, `SqlSessionTests.fs` and `SqlAdapterTests.fs` name their
  parameters with `@` and add them with `addParameter`.

### Step 2: the SQLite schema reset to one script, with its checks and triggers (server)

- `src/Informedica.GenPRES.Server/Sql/sqlite/001-schema.sql` replaces `Sql/001-order-plan.sql` to
  `Sql/010-version-ehr-data.sql`: the 19 tables, with the columns the later migrations added folded into each
  `create table`; the existing checks (`data_notice` data, `credential_event` PIN salt and hash, the session act);
  the new checks (the EHR pair on four tables, the identity columns of `order_plan` all present or all null); and the
  32 triggers of the insert-only rule.
- `Informedica.GenPRES.Server.fsproj` (line 31) embeds `Sql\sqlite\*.sql` as `Sql/sqlite/...`; `.gitignore` gets the
  `!` lines for the folder. `SqlSchema.embedded` (line 75) reads the resources under `Sql/sqlite/`.
- `scripts/SchemaDiagram.fsx` reads `Sql/sqlite/`; the diagrams in `ARCHITECTURE.md` are regenerated with `--write`,
  and the text above them names the folder. `.env.example` and `DEVELOPMENT.md` say to delete a SQLite file made
  before the reset.
- Tests: the schema test checks the one embedded migration, the triggers (an update and a delete refused on a kept
  table, a delete allowed on a swept one) and the new checks. The tests that changed a whole row with `update` insert
  the row they need. The tests that made a row with half of its EHR or identity columns (`SqlRecordTests.fs` lines
  184 to 219, 303 and 306; `SqlSessionTests.fs` line 897) become tests that the schema refuses such a row, on
  `order_plan`, `session_opened_with`, `data_notice` and `challenge`. The test of the old migrations 9 and 10 goes.

### Step 3: the loader without the half-present branches (server)

A deletion of code the checks of step 2 make unreachable.

- `SqlEhrPatient.readEhrPatientColumns` (line 178) takes one `EhrColumns option` (`JsonVersion`, `Json`); the error
  for one column without the other goes. `SqlSessions.readEhrPatientColumns` (line 589) builds that option from the
  reader, the JSON column deciding.
- `SqlDatabase.Row` (line 215) holds `Ehr: EhrColumns option` and `Identity: IdentityColumns option` in place of the
  six separate columns; `readRow` (line 239) loses the branch for identity columns that are not all present.
  `loadRecords` (line 332) builds the options.
- Tests: the loader tests build rows with the options. The tests of half-present columns were replaced in step 2.

### Step 4: the PostgreSQL schema and the engine in the migration runner (server)

- `paket.dependencies` and `paket.lock`: `Npgsql ~> 10` in the `Main` group; `paket.references` of the server and
  `Scripts/load.fsx` reference it. `CONTRIBUTING.md` notes the new dependency.
- `src/Informedica.GenPRES.Server/Sql/postgres/001-schema.sql`: the SQLite schema with `bigint generated always as
  identity` for `integer primary key`, `bigint` for `integer`, `bytea` for `blob`, and the triggers as a plpgsql
  function `refuse_change()` with `before update or delete` row triggers and a `before truncate` statement trigger on
  the kept tables. The fsproj embeds `Sql\postgres\*.sql`, and `.gitignore` gets its `!` lines.
- `SqlSchema`: `Engine` (`Sqlite | Postgres`) with `Engine.folder`; `Database` (`Engine`, `ConnectionString`) with
  `Database.connect`, which opens an `SqliteConnection` or an `NpgsqlConnection`. `embedded engine assembly` reads the
  engine's folder. `applyAll db` (line 100) creates `schema_version` with the engine's types and, on PostgreSQL, takes
  `pg_advisory_lock` on `migrationLockKey` first. `apply db` (line 137) applies the migrations of the engine.
  `prepareStore` (`ServerApi.Adapters.fs:315`) passes a SQLite `Database` to `apply`; the rest of the adapter still
  takes the connection string until step 5. `SqlSchema.apply` takes a `Database` from this step on, so the test
  helpers that call it with a connection string pass a SQLite `Database` too: `SqlRecordTests.fs` line 25,
  `SqlSessionTests.fs` line 23 and `SqlAdapterTests.fs` lines 550, 605 and 882.
- `.github/workflows/build.yml`: a `postgres:17` service on the ubuntu leg, and `GENPRES_TEST_PG` on the test step.
- Tests: `SqlSchemaTests.fs` reads `GENPRES_TEST_PG` (`testServer`) and runs the schema tests over each engine
  (`onEngines`), each on a fresh database it drops afterwards; on PostgreSQL also the truncate refusal and four
  runners applying the migrations at once.

### Step 5: the adapter over either engine (server)

- `SqlDatabase.loadRecords` (line 332), `SqlSessions.runWrites` (line 1285), `seed`, `load` and `store`, and the
  functions between them that took a connection string, take a `Database` named `db` and open it with
  `Database.connect`.
- `SqlDatabase.connectionString` (line 436) becomes `rooted root db`: it roots a relative SQLite `Data Source` and
  returns a PostgreSQL database unchanged.
- `isSameNumber` recognises a duplicate order plan version number on both engines: SQLite extended code 2067, and
  PostgreSQL SqlState 23505 on the constraint `order_plan_patient_id_no_key`.
- `ServerApi.Adapters.fs`: `prepareStore` and `makeAppEnvWith` (line 340) take a `Database option`; `Server.fs`
  passes a SQLite database for `GENPRES_DB_CONNECTION` (lines 817 and 1037).
- Tests: the lists of `SqlRecordTests.fs`, `SqlSessionTests.fs` and `SqlAdapterTests.fs` become functions of the
  engine, registered over each engine; `newStore engine` and `compositionOver engine` replace the SQLite-only
  helpers, so the race tests also run on PostgreSQL. The test "a relative data source is rooted and its folder
  created" in `SqlAdapterTests.fs` (line 540) calls `rooted` in place of `SqlDatabase.connectionString`.

### Step 6: GENPRES_DB_ENGINE, and production on PostgreSQL (server, config)

- `Server.fs`: `Settings.DbEngine` read from `GENPRES_DB_ENGINE`; `Config.parseDbEngine`; `Config.store settings`,
  which returns the `Database option` or the error of the parse. `validateStore` (line 202) refuses a SQLite store in
  production and accepts PostgreSQL; `validateStartup` (line 339) binds the two. The banner (line 500) names the
  engine, or says the value is not a known engine.
- `prepareStore` takes the demo flag and seeds the demo credentials only in demo mode; `Server.fs` passes
  `not settings.IsProd`.
- Documentation: `GENPRES_DB_ENGINE` in the list of environment keys in `DEVELOPMENT.md` and in `.env.example`, with
  a PostgreSQL connection string; `DEVELOPMENT.md` and `SECURITY.md` say production runs the store on PostgreSQL. The
  dated amendment of ADR-0007 § 4 (Proposed) and of the glossary entry "database" in ADR-0008.
- Tests: `ConfigTests.fs` checks the parse (sqlite, postgres, unset and blank as SQLite, any other value an error),
  production refused with SQLite and started with PostgreSQL, an unknown engine refused, `Config.store`, and
  `fromEnv` reading the key; the `prepareStore` tests check that production seeds no demo credential.

### Step 7: PostgreSQL in Docker Compose, for a demo and for production (docker)

Closes #2229.

- `compose.yaml` forwards `GENPRES_DB_ENGINE`, and its comment on `GENPRES_DB_CONNECTION` (now "The SQLite session
  store ... Production refuses to start with it set") names both engines and says production refuses SQLite.
- A new override file, `compose.postgres.yaml`, switched on as `compose.share.yaml` is
  (`COMPOSE_FILE=compose.yaml:compose.postgres.yaml`): a `postgres:17` service `genpres-db` with a health check. The
  `genpres` service waits for it to be healthy, and gets `GENPRES_DB_ENGINE=postgres` and a `GENPRES_DB_CONNECTION`
  to that service.
- One setting, `GENPRES_DB_PASSWORD`, which the override requires (`:?`), as `compose.share.yaml` requires its share
  settings. The database name and the user are fixed to `genpres`.
- The data lives in a named volume, `genpres-db`, which survives a recreated container; `docker compose down -v`
  starts from nothing, and also removes the volume of `compose.share.yaml` when that override is on, which the
  documentation says.
- The PostgreSQL port is not published: the database is reached on the compose network only. To look inside, the
  documentation shows `docker compose exec genpres-db psql -U genpres`.
- The same override serves a demo (`GENPRES_PROD=0`) and a production server on one host. A production server that
  uses a PostgreSQL run elsewhere needs no override: `.env` sets `GENPRES_DB_ENGINE=postgres` and the connection string.
- `DEVELOPMENT.md`, beside the share section: switching the override on, the password, the volume and how to start
  from nothing, and a backup with `docker compose exec genpres-db pg_dump` and its restore. Scheduling and keeping
  the backups is left to operations; compose runs no backup. `.env.example` gets `GENPRES_DB_PASSWORD`, commented
  out.
- Check, in the pull request: `docker compose config` with and without the override; the image started in demo mode
  on the override, a signed order plan in `order_plan`, and the record kept across `docker compose up -d
  --force-recreate`; the image in production mode refusing a SQLite store and starting on the override; a dump
  restored into a fresh volume.

## Not in this plan

- The retention of the store and the reader of the audit (#516, #824), and the scope switch (#580).
