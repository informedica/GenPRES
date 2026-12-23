/// A slow read of the EHR keeps no other session request waiting: the session port reads with the gate open and
/// checks the state again under the gate before it stores the result.
module Informedica.GenPRES.Server.Tests.SessionGateTests

open System
open System.Threading.Tasks
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open ServerApi
open Informedica.GenPRES.Server.Tests.TestHelpers
open Informedica.GenPRES.Server.Tests.StubAdapterTests.SessionStubTests
open Informedica.GenPRES.Server.Tests.IdleSessionTests


module Stub = Informedica.GenPRES.Server.Tests.StubAdapterTests.StubAdapters


/// An EHR port whose read counts itself in Started and then waits until Release is set.
type SlowEhr =
    {
        Port: EhrPatientPort
        Started: int ref
        Release: TaskCompletionSource
    }


let slowEhr () =
    let started = ref 0
    let release = TaskCompletionSource()

    {
        Port =
            { Stub.ehrPatients with
                read =
                    fun pid ->
                        async {
                            started.Value <- started.Value + 1
                            do! release.Task |> Async.AwaitTask
                            return! Stub.ehrPatients.read pid
                        }
            }
        Started = started
        Release = release
    }


let twoSessions =
    { Session.emptyState with Sessions = Map [ ("s1", record "s1" openedAt); ("s2", record "s2" openedAt) ] }


/// An in-memory session port over two sessions with the EHR port given, at a minute after the open.
let portWith ehr =
    let now () = openedAt + TimeSpan.FromMinutes 1.
    let directory = StubDirectory.make now (fun () -> $"code-{Guid.NewGuid()}")

    StubDatabase.makeSessionPortWith
        StubDatabase.inMemory
        ignore
        TimeZoneInfo.Utc
        hour
        now
        (fun () -> $"id-{Guid.NewGuid()}")
        (codes ())
        salts
        codeMac
        (fun launch -> LaunchSeal.verify (now ()) sealKey launch)
        directory.idp
        directory.registry
        ehr
        (fun () -> None)
        (StubMail.make ()).port
        twoSessions


/// Starts a request on this thread. The request runs until it has to wait, so a refresh has started its EHR read when
/// this returns.
let start request = request |> Async.StartImmediateAsTask


/// Waits for the answer of a request. Raises a TimeoutException when the request never answers.
let answerOf (request: Task<'T>) = request.WaitAsync hangLimit


let tokenOf sid = Some(OpenedToken $"opened-%s{sid}")


[<Tests>]
let tests =
    testList
        "The session gate"
        [
            testTask "a request on another session is answered while an EHR read runs" {
                let ehr = slowEhr ()
                let port = portWith ehr.Port
                let refresh = port.refresh "s1" (tokenOf "s1") |> start
                ehr.Started.Value |> Expect.equal "the read started" 1

                // Without the answer of find on s2, this wait never ends: the read ends only after it.
                let! _ = port.find "s2" |> start |> answerOf

                refresh.IsCompleted |> Expect.isFalse "the refresh still waits for its read"
                ehr.Release.SetResult()

                match! refresh |> answerOf with
                | OnOwnToken.Done(Some opened) -> opened.EhrPatient |> Expect.isSome "refreshed on the read"
                | other -> failtest $"expected a refresh, got %A{other}"
            }

            testTask "a session closed while its EHR read runs is not refreshed" {
                let ehr = slowEhr ()
                let port = portWith ehr.Port
                let refresh = port.refresh "s1" (tokenOf "s1") |> start
                ehr.Started.Value |> Expect.equal "the read started" 1

                // The read ends only after the close, so the session is closed during the read.
                do! port.close "s1" |> start |> answerOf
                ehr.Release.SetResult()

                let! refreshed = refresh |> answerOf
                refreshed |> Expect.equal "nothing refreshed" (OnOwnToken.Done None)
            }

            testTask "a refresh whose token changed during the read is an inactive tab" {
                let ehr = slowEhr ()
                let port = portWith ehr.Port
                let first = port.refresh "s1" (tokenOf "s1") |> start
                let second = port.refresh "s1" (tokenOf "s1") |> start
                ehr.Started.Value |> Expect.equal "both reads started" 2
                ehr.Release.SetResult()

                let! first = first |> answerOf
                let! second = second |> answerOf

                [ first; second ]
                |> List.filter ((=) OnOwnToken.InactiveTab)
                |> Expect.hasLength "one refresh finds the token of the other" 1
            }
        ]
