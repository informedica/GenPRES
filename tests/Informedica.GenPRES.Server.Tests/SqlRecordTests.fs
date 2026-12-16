/// The record on SQLite and PostgreSQL: order plan versions persisted and loaded on a real
/// database, the rows a release cannot read kept as unreadable entries, and the stored fixture of
/// the current JSON structure version read and written as this release reads and writes.
module Informedica.GenPRES.Server.Tests.SqlRecordTests

open System
open System.IO
open Expecto
open Expecto.Flip
open Informedica.GenOrder.Lib
// after Expecto, whose FocusState has a Normal case too
open Informedica.GenPRES.Shared.Types
open ServerApi
open ServerApi.SqlSchema
open Informedica.GenPRES.Server.Tests.SessionStoreTests
open Informedica.GenPRES.Server.Tests.SqlSchemaTests


module GenOrderTypes = Informedica.GenOrder.Lib.Types


/// A fresh database file with the schema applied.
let withRecord engine (f: Database -> 'a) =
    withDb
        engine
        (fun db ->
            SqlSchema.apply db |> ignore
            f db
        )


open Informedica.GenPRES.Server.Tests.TestDates


let v1 = lazy (versionOf 1 prescriber t0 domainPlan.Value)


/// Writes to the database as the server does, in one transaction with the audit entries.
let runWrites db writes = SqlSessions.runWrites db TimeZoneInfo.Utc (fun () -> t0) writes


/// Inserts a row as SQL, without the writes of the server, for rows no release of this code would write.
let insertRowAt (db: Database) (signedAt: int64) (versionId: string) (no: int) (jsonVersion: int) (plan: string) =
    use conn = Database.connect db
    conn.Open()
    use cmd = conn.CreateCommand()

    cmd.CommandText <-
        """
        insert into order_plan
            (version_id, no, patient_id, base, signed_by_user_id, signed_by_display_name,
             signed_at, verified, json_version, plan)
        values (@id, @no, 'stub-patient', null, 'prescriber', 'Stub Prescriber', @at, 1, @jv, @plan)
        """

    cmd |> SqlSchema.addParameter "@id" versionId
    cmd |> SqlSchema.addParameter "@no" no
    cmd |> SqlSchema.addParameter "@at" signedAt
    cmd |> SqlSchema.addParameter "@jv" jsonVersion
    cmd |> SqlSchema.addParameter "@plan" plan
    cmd.ExecuteNonQuery() |> ignore


let insertRow db =
    insertRowAt db (DateTimeOffset(t0, TimeSpan.Zero).ToUnixTimeMilliseconds())


/// The stored fixture of structure version 13, the last version that held the whole version in
/// the plan column, copied to the test output.
let v13FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v13.json"))


/// The stored fixture of structure version 14, the last version with the GenFORM patient.
let v14FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v14.json"))


/// The stored fixture of structure version 15, the last version that named the patient data
/// Patient.
let v15FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v15.json"))


/// The stored fixture of structure version 16, the last version without the component quantity in the
/// orderable per adjust unit.
let v16FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v16.json"))


/// The stored fixture of structure version 17, the last version without the item quantity in the
/// orderable per adjust unit.
let v17FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v17.json"))


/// The stored fixture of structure version 18, the last version without the quantity of the orderable per
/// adjust unit.
let v18FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v18.json"))


/// The stored fixture of structure version 19, the last version with the flag for any department in the
/// department of the patient.
let v19FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v19.json"))


/// The stored fixture of structure version 20, the last version without the norms the prescriber set for the
/// patient.
let v20FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v20.json"))


/// The stored fixture of structure version 21, the last version without the source of the norm of a total.
let v21FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v21.json"))


/// The stored fixture of structure version 22, the last version with the value and the norm of a total in one text.
let v22FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v22.json"))


/// The stored fixture of structure version 23, the last version without the kind of a total.
let v23FixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v23.json"))


/// The plan column as this release writes it, structure version 24. It is the order plan of the
/// version 23 fixture with the totals as a list, each total with its item, name, label and unit.
let currentFixtureText () =
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "order_plan_v24.json"))


let parse (text: string) =
    text |> Canonical.deserialize<OrderPlan.Dto.Dto> |> OrderPlan.Dto.fromDto readAt


/// The stored form of a readable entry; None when it is unreadable.
let storedForm =
    function
    | StoredVersion.Readable(v, _) -> Some(SqlDatabase.toJson v)
    | StoredVersion.Unreadable _ -> None


let reasonOf =
    function
    | StoredVersion.Unreadable u -> Some u.Reason
    | StoredVersion.Readable _ -> None


/// Inserts the order plan version plan-1 of the current fixture under the structure version given, with the
/// patient's name and the parts of the birthdate as given; null leaves a column empty.
let insertNamedRow (db: Database) (jsonVersion: int) (name: obj) (year: obj) (month: obj) (day: obj) =
    use conn = Database.connect db
    conn.Open()
    use cmd = conn.CreateCommand()

    cmd.CommandText <-
        """
        insert into order_plan
            (version_id, no, patient_id, base, signed_by_user_id, signed_by_display_name,
             signed_at, verified, json_version, plan, patient_name, birth_year, birth_month, birth_day)
        values ('plan-1', 1, 'stub-patient', null, 'prescriber', 'Stub Prescriber', @at, 1, @jv, @plan,
                @name, @year, @month, @day)
        """

    let orNull (value: obj) = if isNull value then box DBNull.Value else value

    cmd
    |> SqlSchema.addParameter "@at" (DateTimeOffset(t0, TimeSpan.Zero).ToUnixTimeMilliseconds())

    cmd |> SqlSchema.addParameter "@jv" jsonVersion
    cmd |> SqlSchema.addParameter "@plan" (currentFixtureText ())
    cmd |> SqlSchema.addParameter "@name" (orNull name)
    cmd |> SqlSchema.addParameter "@year" (orNull year)
    cmd |> SqlSchema.addParameter "@month" (orNull month)
    cmd |> SqlSchema.addParameter "@day" (orNull day)
    cmd.ExecuteNonQuery() |> ignore


/// Runs one SQL statement on the database.
let run (db: Database) (sql: string) =
    use conn = Database.connect db
    conn.Open()
    use cmd = conn.CreateCommand()
    cmd.CommandText <- sql
    cmd.ExecuteNonQuery() |> ignore


let tests engine =
    testList
        "SqlDatabase"
        [
            test "whom a version names is in its columns, both cases; a row from before names none" {
                withRecord
                    engine
                    (fun db ->
                        let whom = StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient" |> _.Identity

                        runWrites db [ Session.WriteVersion(v1.Value, whom) ]
                        |> Expect.equal "written" Session.StoreOutcome.Written

                        SqlDatabase.loadRecords readAt db "stub-patient"
                        |> List.map StoredVersion.identity
                        |> Expect.equal "the identity, on the readable version" [ whom ]
                    )

                // the same identity under a structure version this release does not know keeps
                // naming its patient
                withRecord
                    engine
                    (fun db ->
                        let whom =
                            StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient"
                            |> _.Identity
                            |> Option.get

                        insertNamedRow
                            db
                            25
                            (box whom.Name)
                            (box (int64 whom.BirthDate.Year))
                            (box (int64 whom.BirthDate.Month))
                            (box (int64 whom.BirthDate.Day))

                        (SqlDatabase.loadRecords readAt db "stub-patient"
                         |> List.map reasonOf
                         |> List.map Option.isSome,
                         SqlDatabase.loadRecords readAt db "stub-patient"
                         |> List.map StoredVersion.identity)
                        |> Expect.equal "unreadable, and still the identity" ([ true ], [ Some whom ])
                    )

                // a row without the columns: none
                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 24 (currentFixtureText ())

                        SqlDatabase.loadRecords readAt db "stub-patient"
                        |> List.map StoredVersion.identity
                        |> Expect.equal "none" [ None ]
                    )
            }

            test "the identity columns: half present is refused; an impossible date or a blank name is a reason" {
                withRecord
                    engine
                    (fun db ->
                        refusedBy (fun () -> insertNamedRow db 24 (box "Stub") null null null)
                        |> Expect.isTrue "the columns half present are refused by the database"
                    )

                for name, year, day, reason in
                    [
                        ("Stub", 2016L, 30L, "the birthdate 2016-2-30 is no date")
                        // a year too wide for the calendar, as the column can hold it: a reason,
                        // not a failed load of the whole record
                        ("Stub", 9999999999L, 30L, "the birthdate 9999999999-2-30 is no date")
                        // all four present but the name blank: nobody is named so
                        (" ", 2016L, 28L, "the patient's name is empty")
                    ] do
                    withRecord
                        engine
                        (fun db ->
                            insertNamedRow db 24 (box name) (box year) (box 2L) (box day)

                            SqlDatabase.loadRecords readAt db "stub-patient"
                            |> List.map reasonOf
                            |> Expect.equal reason [ Some reason ]
                        )
            }

            test "a persisted order plan version loads back as written" {
                withRecord
                    engine
                    (fun db ->
                        runWrites db [ Session.WriteVersion(v1.Value, None) ]
                        |> Expect.equal "written" Session.StoreOutcome.Written

                        // compared in the stored form: a DateTime reads back as the same instant in UTC
                        SqlDatabase.loadRecords readAt db "stub-patient"
                        |> List.map storedForm
                        |> Expect.equal "the one version, readable" [ Some(SqlDatabase.toJson v1.Value) ]

                        SqlDatabase.loadRecords readAt db "another-patient"
                        |> Expect.isEmpty "another patient has none"
                    )
            }

            test "a version with EHR data, not verified, loads back as written" {
                withRecord
                    engine
                    (fun db ->
                        let v =
                            { v1.Value with
                                Verified = false
                                EhrPatient = Some(StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient")
                            }

                        runWrites db [ Session.WriteVersion(v, None) ]
                        |> Expect.equal "written" Session.StoreOutcome.Written

                        SqlDatabase.loadRecords readAt db "stub-patient"
                        |> Expect.equal "the version" [ StoredVersion.Readable(v, None) ]
                    )
            }

            test "the column plan holds the order plan Dto alone, under structure version 24" {
                withRecord
                    engine
                    (fun db ->
                        runWrites db [ Session.WriteVersion(v1.Value, None) ]
                        |> Expect.equal "written" Session.StoreOutcome.Written

                        scalar db "select plan from order_plan"
                        |> string
                        |> Expect.equal "the order plan" (v1.Value.Plan |> OrderPlan.Dto.toDto |> Canonical.serialize)

                        scalar db "select json_version from order_plan"
                        |> Expect.equal "the structure version" (box 24L)
                    )
            }

            test "EHR data that do not read leave the row unreadable; one EHR column without the other is refused" {
                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 24 (currentFixtureText ())

                        let run = run db

                        run
                            $"insert into order_plan (version_id, no, patient_id, signed_by_user_id, signed_by_display_name, signed_at, verified, json_version, plan, ehr_json_version, ehr_data) select 'plan-2', 2, patient_id, signed_by_user_id, signed_by_display_name, signed_at, 1, 24, plan, %i{SqlEhrPatient.ehrPatientJsonVersion}, 'no json' from order_plan"

                        SqlDatabase.loadRecords readAt db "stub-patient"
                        |> List.head
                        |> reasonOf
                        |> Option.defaultValue ""
                        |> Expect.stringContains "the reason" "the JSON does not read"

                        refusedBy (fun () ->
                            run
                                "insert into order_plan (version_id, no, patient_id, signed_by_user_id, signed_by_display_name, signed_at, verified, json_version, plan, ehr_json_version) select 'plan-3', 3, patient_id, signed_by_user_id, signed_by_display_name, signed_at, 1, 24, plan, 2 from order_plan where no = 1"
                        )
                        |> Expect.isTrue "the EHR structure version without the EHR data is refused by the database"
                    )
            }

            test "the time of signing reads back to the millisecond" {
                withRecord
                    engine
                    (fun db ->
                        runWrites db [ Session.WriteVersion({ v1.Value with SignedAt = t0.AddTicks 12345L }, None) ]
                        |> Expect.equal "written" Session.StoreOutcome.Written

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Readable(v, _) ] ->
                            v.SignedAt |> Expect.equal "whole milliseconds" (t0.AddMilliseconds 1.0)
                        | other -> failtest $"expected one readable row, got %A{other}"
                    )
            }

            test "a second version with the same number is a conflict with the head" {
                withRecord
                    engine
                    (fun db ->
                        runWrites db [ Session.WriteVersion(v1.Value, None) ] |> ignore

                        let rival =
                            { v1.Value with
                                Id = "plan-rival"
                                SignedBy =
                                    {
                                        UserId = other.UserId
                                        DisplayName = other.DisplayName
                                    }
                            }

                        match runWrites db [ Session.WriteVersion(rival, None) ] with
                        | Session.StoreOutcome.Conflict winner ->
                            winner
                            |> storedForm
                            |> Expect.equal "the row that won" (Some(SqlDatabase.toJson v1.Value))
                        | other -> failtest $"expected Conflict, got %A{other}"
                    )
            }

            test "a second version with the same id and a new number fails, it is no conflict" {
                withRecord
                    engine
                    (fun db ->
                        runWrites db [ Session.WriteVersion(v1.Value, None) ] |> ignore

                        match runWrites db [ Session.WriteVersion({ v1.Value with No = 2 }, None) ] with
                        | Session.StoreOutcome.Failed reason ->
                            reason |> Expect.stringContains "the reason names the column" "version_id"
                        | other -> failtest $"expected Failed, got %A{other}"
                    )
            }

            test "a read-only database fails with the reason" {
                withRecord
                    engine
                    (fun db ->
                        match runWrites (readOnlyOf db) [ Session.WriteVersion(v1.Value, None) ] with
                        | Session.StoreOutcome.Failed reason -> reason |> Expect.isNotEmpty "a reason"
                        | other -> failtest $"expected Failed, got %A{other}"

                        SqlDatabase.loadRecords readAt db "stub-patient"
                        |> Expect.isEmpty "nothing written"
                    )
            }

            test "rows this release cannot read load as unreadable, and the newest is the head" {
                withRecord
                    engine
                    (fun db ->
                        let text = currentFixtureText ()
                        insertRow db "plan-1" 1 24 text
                        // a structure version newer than the release knows
                        insertRow db "plan-2" 2 25 text

                        // a Dto the domain refuses: the totals are missing
                        let noTotals =
                            { Canonical.deserialize<OrderPlan.Dto.Dto> text with Totals = Unchecked.defaultof<_> }
                            |> Canonical.serialize

                        insertRow db "plan-3" 3 24 noTotals

                        let loaded = SqlDatabase.loadRecords readAt db "stub-patient"

                        loaded
                        |> List.map StoredVersion.id
                        |> Expect.equal "newest first" [ "plan-3"; "plan-2"; "plan-1" ]

                        loaded
                        |> List.map reasonOf
                        |> List.map Option.isSome
                        |> Expect.equal "two unreadable, the first readable" [ true; true; false ]

                        loaded[1]
                        |> reasonOf
                        |> Option.defaultValue ""
                        |> Expect.stringContains "the reason" "newer than this release knows"

                        loaded[0]
                        |> reasonOf
                        |> Option.defaultValue ""
                        |> Expect.stringContains "the reason" "does not parse"

                        match loaded[0] with
                        | StoredVersion.Unreadable u ->
                            (u.No, u.SignedBy.UserId, u.SignedAt)
                            |> Expect.equal "the identity from the columns" (3, "prescriber", t0)
                        | StoredVersion.Readable _ -> failtest "the head should be unreadable"
                    )
            }

            test "a malformed value in the JSON leaves the row unreadable" {
                withRecord
                    engine
                    (fun db ->
                        // a BigRational that is no number: the converter throws, not the JSON reader
                        currentFixtureText().Replace("\"Value\":[\"30/1\"", "\"Value\":[\"x/y\"")
                        |> insertRow db "plan-1" 1 24

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "does not read"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a signed_at out of range leaves the row unreadable at the earliest time" {
                withRecord
                    engine
                    (fun db ->
                        insertRowAt db Int64.MaxValue "plan-1" 1 24 (currentFixtureText ())

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.SignedAt |> Expect.equal "the earliest time" DateTime.MinValue
                            u.Reason |> Expect.stringContains "the reason" "out of range"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "this release reads and writes structure version 24; 0 to 23 and 25 are reasons" {
                let json = currentFixtureText ()

                SqlDatabase.jsonVersion |> Expect.equal "the version read and written" 24

                SqlDatabase.upgrade 24 json |> Expect.equal "24 is current" (Ok json)

                for version in 0..23 do
                    SqlDatabase.upgrade version json
                    |> Expect.equal
                        $"%i{version}"
                        (Error $"JSON structure version %i{version} is older than this release reads")

                SqlDatabase.upgrade 25 json
                |> Expect.equal "25" (Error "JSON structure version 25 is newer than this release knows")
            }

            test "a stored version 13 row, with the whole version in the plan column, loads as unreadable" {
                let text = v13FixtureText ()
                text |> Expect.stringContains "the signer in the row" "\"SignedBy\""

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 13 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 14 row, with the GenFORM patient, loads as unreadable" {
                let text = v14FixtureText ()
                text |> Expect.stringContains "the GenFORM patient in the row" "\"WeightKg\""

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 14 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 15 row, with the patient data named Patient, loads as unreadable" {
                let text = v15FixtureText ()
                text |> Expect.stringContains "the old name in the row" "\"Patient\":"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 15 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 16 row, without the component quantity per adjust unit, loads as unreadable" {
                let text = v16FixtureText ()
                text.Contains "_orb_qty_adj"
                |> Expect.isFalse "no quantity per adjust unit in the row"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 16 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 17 row, without the item quantity per adjust unit, loads as unreadable" {
                let text = v17FixtureText ()
                text.Contains "paracetamol.paracetamol.paracetamol]_orb_qty_adj"
                |> Expect.isFalse "no item quantity per adjust unit in the row"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 17 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 18 row, without the quantity of the orderable per adjust unit, loads as unreadable" {
                let text = v18FixtureText ()
                text.Contains "f88f23d2eab6.paracetamol]_orb_qty_adj"
                |> Expect.isFalse "no quantity of the orderable per adjust unit in the row"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 18 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 19 row, with the flag for any department, loads as unreadable" {
                let text = v19FixtureText ()
                text |> Expect.stringContains "the flag in the row" "\"AnyDepartment\""

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 19 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 20 row, without the norms, loads as unreadable" {
                let text = v20FixtureText ()
                text.Contains "\"Norms\"" |> Expect.isFalse "no norms in the row"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 20 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 21 row, without the source of the norm of a total, loads as unreadable" {
                let text = v21FixtureText ()
                text.Contains "\"Custom\"" |> Expect.isFalse "no source of a norm in the row"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 21 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 22 row, with the value and the norm of a total in one text, loads as unreadable" {
                let text = v22FixtureText ()
                text.Contains "\"NormText\""
                |> Expect.isFalse "no norm text of a total in the row"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 22 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a stored version 23 row, without the kind of a total, loads as unreadable" {
                let text = v23FixtureText ()

                text.Contains "\"Custom\":true,\"Kind\""
                |> Expect.isFalse "no kind of a total in the row"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 23 text

                        match SqlDatabase.loadRecords readAt db "stub-patient" with
                        | [ StoredVersion.Unreadable u ] ->
                            u.Reason |> Expect.stringContains "the reason" "older than this release reads"
                        | other -> failtest $"expected one unreadable row, got %A{other}"
                    )
            }

            test "a signed version keeps the custom norm of a total" {
                match parse (currentFixtureText ()) with
                | Ok plan ->
                    plan.Totals
                    |> List.tryFind (fun t -> t.Item = GenOrderTypes.TotalItem.Volume)
                    |> Option.map _.Source
                    |> Expect.equal "the custom norm" (Some GenOrderTypes.NormSource.Custom)
                | Error e -> failtest $"%A{e}"
            }

            test "a signed version keeps the item, label and unit of a total" {
                match parse (currentFixtureText ()) with
                | Ok plan ->
                    plan.Totals
                    |> List.tryFind (fun t -> t.Item = GenOrderTypes.TotalItem.Volume)
                    |> Option.map (fun t -> t.Item, t.Label, t.Unit)
                    |> Expect.equal
                        "the item, label and unit"
                        (Some(GenOrderTypes.TotalItem.Volume, "Volume", "mL/kg/dag"))
                | Error e -> failtest $"%A{e}"
            }

            test "a signed version keeps the norms set for the patient" {
                match parse (currentFixtureText ()) with
                | Ok plan -> plan.Norms |> Array.map _.Name |> Expect.equal "the volume norm" [| "volume" |]
                | Error e -> failtest $"%A{e}"
            }

            test "a signed version keeps the mark of an order that could not be calculated" {
                let text = (currentFixtureText ()).Replace("\"NotRecalculated\":false", "\"NotRecalculated\":true")

                match parse text with
                | Ok plan ->
                    plan.Contexts
                    |> Array.collect _.Context.Scenarios
                    |> Expect.all "marked" _.NotRecalculated

                    { v1.Value with Plan = plan }
                    |> SqlDatabase.toJson
                    |> Expect.equal "written as read" text
                | other -> failtest $"expected a parsed order plan, got %A{other}"
            }

            test "a row with an argumentation loads back with it; the current fixture with none" {
                let text = "Sepsis, hogere dosis in overleg met de apotheek"

                let argued =
                    match parse (currentFixtureText ()) with
                    | Ok plan ->
                        { plan with
                            Contexts =
                                plan.Contexts
                                |> Array.mapi (fun i pc ->
                                    if i = 0 then
                                        { pc with Context = { pc.Context with Argumentation = Some text } }
                                    else
                                        pc
                                )
                        }
                    | Error e -> failtest $"%A{e}"

                argued.Contexts |> Array.isEmpty |> Expect.isFalse "the fixture has contexts"

                withRecord
                    engine
                    (fun db ->
                        insertRow db "plan-1" 1 24 (currentFixtureText ())
                        insertRow db "plan-2" 2 24 (argued |> OrderPlan.Dto.toDto |> Canonical.serialize)

                        let texts (v: OrderPlanVersion) =
                            v.Plan.Contexts |> Array.map _.Context.Argumentation |> Array.choose id

                        SqlDatabase.loadRecords readAt db "stub-patient"
                        |> List.choose (
                            function
                            | StoredVersion.Readable(v, _) -> Some(v.Id, texts v)
                            | StoredVersion.Unreadable _ -> None
                        )
                        |> List.sortBy fst
                        |> Expect.equal
                            "the current fixture with none, the argued row with the text"
                            [ "plan-1", [||]; "plan-2", [| text |] ]
                    )
            }

            test "the read snapshot: the current fixture parses and serializes back to its text" {
                let text = currentFixtureText ()

                match parse text with
                | Ok plan ->
                    plan
                    |> OrderPlan.Dto.toDto
                    |> Canonical.serialize
                    |> Expect.equal "the same text" text
                | Error errs -> failtest $"%A{errs}"
            }

            test "the write snapshot: the current fixture, read and written as this release writes, is its text" {
                let text = currentFixtureText ()

                match text |> SqlDatabase.upgrade SqlDatabase.jsonVersion |> Result.map parse with
                | Ok(Ok plan) ->
                    { v1.Value with Plan = plan }
                    |> SqlDatabase.toJson
                    |> Expect.equal "the same text" text
                | other -> failtest $"%A{other}"
            }
        ]


[<Tests>]
let onEachEngine = onEngines "SqlRecord over each engine" (fun engine -> [ tests engine ])
