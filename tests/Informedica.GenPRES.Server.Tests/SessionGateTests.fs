/// A slow read of the EHR keeps no other session request waiting: the session port reads with the gate open and
/// checks the state again under the gate before it stores the result.
module Informedica.GenPRES.Server.Tests.SessionGateTests

open System
open System.Threading.Tasks
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open ServerApi
open Informedica.GenPRES.Server.Tests.StubAdapterTests.SessionStubTests
open Informedica.GenPRES.Server.Tests.IdleSessionTests


module Stub = Informedica.GenPRES.Server.Tests.StubAdapterTests.StubAdapters


/// An EHR port whose read starts, signals started and then waits until release is set.
type SlowEhr =
    {
        Port: EhrPatientPort
        Started: TaskCompletionSource
        Release: TaskCompletionSource
    }


let slowEhr () =
    let started = TaskCompletionSource()
    let release = TaskCompletionSource()

    {
        Port =
            { Stub.ehrPatients with
                read =
                    fun pid ->
                        async {
                            started.TrySetResult() |> ignore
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


/// Waits for a task at most a few seconds; false when the task did not complete.
let completes (task: Task) = task.Wait(TimeSpan.FromSeconds 5.)


let tokenOf sid = Some(OpenedToken $"opened-%s{sid}")


[<Tests>]
let tests =
    testList
        "The session gate"
        [
            test "a request on another session is answered while an EHR read runs" {
                let ehr = slowEhr ()
                let port = portWith ehr.Port
                let refresh = port.refresh "s1" (tokenOf "s1") |> Async.StartAsTask

                ehr.Started.Task |> completes |> Expect.isTrue "the read started"

                port.find "s2"
                |> Async.StartAsTask
                |> completes
                |> Expect.isTrue "find on s2 answered during the read"

                refresh.IsCompleted |> Expect.isFalse "the refresh still waits for its read"
                ehr.Release.SetResult()

                match refresh.Result with
                | OnOwnToken.Done(Some opened) -> opened.EhrPatient |> Expect.isSome "refreshed on the read"
                | other -> failtest $"expected a refresh, got %A{other}"
            }

            test "a session closed while its EHR read runs is not refreshed" {
                let ehr = slowEhr ()
                let port = portWith ehr.Port
                let refresh = port.refresh "s1" (tokenOf "s1") |> Async.StartAsTask

                ehr.Started.Task |> completes |> Expect.isTrue "the read started"
                let closed = port.close "s1" |> Async.StartAsTask
                let closedDuringRead = closed |> completes
                ehr.Release.SetResult()
                closedDuringRead |> Expect.isTrue "closed during the read"

                refresh.Result |> Expect.equal "nothing refreshed" (OnOwnToken.Done None)
            }

            test "a refresh whose token changed during the read is an inactive tab" {
                let ehr = slowEhr ()
                let port = portWith ehr.Port
                let first = port.refresh "s1" (tokenOf "s1") |> Async.StartAsTask
                let second = port.refresh "s1" (tokenOf "s1") |> Async.StartAsTask

                ehr.Started.Task |> completes |> Expect.isTrue "the reads started"
                ehr.Release.SetResult()

                [ first.Result; second.Result ]
                |> List.filter ((=) OnOwnToken.InactiveTab)
                |> Expect.hasLength "one refresh finds the token of the other" 1
            }
        ]
