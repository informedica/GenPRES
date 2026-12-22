/// The record of the sends to the pharmacy, in memory and in the database of the session store.
module Informedica.GenPRES.Server.Tests.PharmacySendLogTests

open System
open Expecto
open Expecto.Flip
open ServerApi
open ServerApi.SqlSchema
open Informedica.GenPRES.Server.Tests.SqlAdapterTests
open Informedica.GenPRES.Server.Tests.SqlSchemaTests


/// Makes a send of the set of the version by Dr. Test, at the hour on 22 December 2026.
let sendAt hour versionId set =
    {
        VersionId = versionId
        DocumentSet = set
        SentBy =
            {
                UserId = "dr-test"
                DisplayName = "Dr. Test"
            }
        SentAt = DateTime(2026, 12, 22, hour, 30, 15, DateTimeKind.Utc)
    }


/// Sends of two versions. The second send of plan-1 repeats the first set, and the third send of plan-1 has the
/// earliest time, so the order of recording is not the order of the times.
let sends =
    [
        sendAt 9 "plan-1" PharmacyDocumentSet.Nicu
        sendAt 10 "plan-2" PharmacyDocumentSet.Picu
        sendAt 11 "plan-1" PharmacyDocumentSet.Nicu
        sendAt 8 "plan-1" PharmacyDocumentSet.Picu
    ]


/// Records the sends in the log, one after the other.
let recordAll (log: PharmacySendLog) sends =
    for send in sends do
        send |> log.record |> Async.RunSynchronously


/// Checks that the log returns the sends for the version they belong to.
let returnsTheSends (log: PharmacySendLog) =
    [ "plan-1"; "plan-2"; "plan-3" ]
    |> List.map (log.sendsOf >> Async.RunSynchronously)
    |> Expect.equal
        "the sends of each version, in the order they were recorded"
        [ [ sends[0]; sends[2]; sends[3] ]; [ sends[1] ]; [] ]


/// Runs f on a migrated database of the engine with the versions plan-1 and plan-2.
let withVersions engine f =
    withDb
        engine
        (fun db ->
            SqlSchema.apply db |> ignore
            insertVersion db "plan-1" 1L
            insertVersion db "plan-2" 2L
            f db
        )


[<Tests>]
let memoryPharmacySendsTests =
    testList
        "MemoryPharmacySends"
        [
            test "the log returns the sends of a version" {
                let log = MemoryPharmacySends.make ()
                sends |> recordAll log
                returnsTheSends log
            }

            test "the environment of a server without a store keeps the sends in memory" {
                let env = unloadedProvider () |> TestProviders.Adapters.makeAppEnv
                sends |> recordAll env.pharmacySends
                returnsTheSends env.pharmacySends
            }
        ]


[<Tests>]
let sqlPharmacySendsTests =
    onEngines
        "SqlPharmacySends"
        (fun engine ->
            [
                test "a second log over the same database returns the sends the first recorded" {
                    withVersions
                        engine
                        (fun db ->
                            sends |> recordAll (SqlPharmacySends.make db)
                            returnsTheSends (SqlPharmacySends.make db)
                        )
                }

                test "the environment of a server with a store records the sends in the database" {
                    withVersions
                        engine
                        (fun db ->
                            let env = unloadedProvider () |> TestProviders.Adapters.makeAppEnvOver (Some db)
                            sends |> recordAll env.pharmacySends
                            returnsTheSends (SqlPharmacySends.make db)
                        )
                }

                test "a send of a version that is not in the store is refused" {
                    withVersions
                        engine
                        (fun db ->
                            let log = SqlPharmacySends.make db

                            refusedWith
                                isConstraintFailure
                                (fun () -> [ sendAt 9 "plan-3" PharmacyDocumentSet.Nicu ] |> recordAll log)
                            |> Expect.isTrue "refused"
                        )
                }

                test "a set with an unknown word is refused by the table" {
                    withVersions
                        engine
                        (fun db ->
                            let sql =
                                """
                                insert into pharmacy_send
                                    (version_id, document_set, sent_by_user_id, sent_by_display_name, sent_at)
                                values ('plan-1', 'ward', 'u', 'U', 0)
                                """

                            refusedWith isConstraintFailure (fun () -> run db sql [] |> ignore)
                            |> Expect.isTrue "refused"
                        )
                }
            ]
        )


[<Tests>]
let setOfTests =
    testList
        "SqlPharmacySends.setOf"
        [
            test "an unknown word raises" {
                Expect.throwsT<FormatException> "no set" (fun () -> SqlPharmacySends.setOf "ward" |> ignore)
            }
        ]
