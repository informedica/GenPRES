# Implementation plan for issue #2494: a slow EHR read blocks the session requests of every user

2026-12-15. Drafted for review. Function names and line numbers are from `master` at `d37c3c47`. The code was
prototyped first in the worktree `GenPRES-2494-session-lock`, which is based on `d37c3c47`. This plan migrates that
prototype.

## Problem description

The session port runs every session request under one lock per server: `update` and `guarded` in
`StubDatabase.makeSessionPortWith` (`ServerApi.StubAdapters.fs:828`) take `lock gate` (line 847). Inside that lock
the session functions call the ports that read outside the process:

- the EHR patient, `ehrPatients.read`: in `Session.openWith` (`ServerApi.Session.fs:817`), `Session.refresh`
  (line 1419) and `Session.challenge` (line 1498);
- the identity provider, `redeemCode`, in `Session.redeem` (line 1006);
- the user registry, `standing`: in `Session.redeem` (line 1012), `Session.supplyPin` (line 1157),
  `Session.challenge` (line 1538) and `Session.commit` (line 1602).

With the hospital patient data provider one read can take up to twice `PatientDataAdapter.timeout`. While it runs,
every other session request of every user waits. `Sql.run` (`Sql.fs:112`) also holds a thread for the whole read.

## Approaches considered

1. Keep the lock and make the reads asynchronous inside it. The other requests still wait; this does not fix the
   issue.
2. Read before the lock, with the ports as they are, and check the session again inside the lock. Fixes the waiting,
   but every read still holds a thread.
3. The same as 2, with the reads asynchronous from the database up: `Sql.run` returns an `Async`, the three ports
   return an `Async`, and the session functions take the values read in place of the ports. The lock becomes a
   `SemaphoreSlim`, whose wait holds no thread.

## Chosen approach

Approach 3, the approach of the prototype:

- **The session functions take values, not ports.** `Session.redeem` takes the identity and the standing;
  `openWith`, `openAfterRedeem`, `supplyPin`, `refresh` and `challenge` take the EHR reading; `supplyPin`,
  `challenge` and `commit` take the standing. The session functions stay pure.
- **A request reads in three parts.** Under the gate it looks up what to read: `Session.ReadKeys`, the patient and
  the identity of a session (`Session.sessionKeys`) or of an enrolment (`Session.enrolmentKeys`), or, for a callback,
  the launch record and its code (`Session.checkCallback`, which returns `Session.CallbackCheck`). With the gate open
  it reads. Under the gate it loads the rows again and runs the session function on them, so a session that was
  closed or changed during the read is handled as it is then.
- **The reads are asynchronous.** `Sql.run` starts the read with a token linked to the caller and stops waiting at
  the time limit, also for a read that ignores its token; a caller that cancels gets a cancellation, not an `Error`.
  `PatientDataProvider.read`, `UserRegistry.read` and `UserRegistry.activePatient` return an `Async`, and so do
  `IdentityProviderPort.redeem`, `UserRegistryPort.standing` and `EhrPatientPort.read` (`ServerApi.Ports.fs`
  lines 195, 199 and 207).
- **The gate is a `SemaphoreSlim`**, entered with `WaitAsync` and the caller's token and released in a `finally`.
  The challenge and the launch PIN read the EHR and the registry at the same time with `Async.StartChild`.

A request may now read a value that the session function then does not use: the EHR at a callback of a prescriber
without a PIN, and the EHR and the standing at a PIN with a wrong code. Before, these were read only when used.

## Confidence

High. The prototype builds without warnings; the server tests (3131) and the DataServices tests (47, 3 integration
tests skipped) pass. Three new tests run a slow EHR port: another session is answered during the read, a session
closed during the read is not refreshed, and two refreshes at the same time give one inactive tab. With the read put
back under the gate, two of these three tests fail. The new tests of `Sql.run` check that a read that ignores its
token ends at the time limit, and that a caller that cancels stops the read.

## Open points for the user

- Steps 3 and 4 hold the reads outside the lock first with the ports as they are, and make them asynchronous after.
  Step 3 adds code that step 4 rewrites. The two steps can also be one pull request of about 280 lines under `src/`,
  over the 200-line limit, which its body then says.

## Steps

Each step is one pull request that addresses #2494, with its tests moved from the prototype. The line counts are of
shipped code under `src/` and are estimates.

### Step 1: asynchronous reads in the library (dataservices)

About 95 lines.

- `Sql.fs`: `run` returns an `Async` as in the prototype.
- `PatientDataProvider.fs`: `read` returns an `Async`. `UserRegistry.fs`: `read` and `activePatient` return an
  `Async`.
- `ServerApi.SourceAdapters.fs`: `PatientDataAdapter.portAt`, `UserRegistryAdapter.port` and `activePatientFrom` run
  the reads with `Async.RunSynchronously`, so the ports keep their types until step 4.
- Tests: the two new tests of `SqlTests.fs`; `MappingTests.fs` and `IntegrationTests.fs` run the reads as `Async`.

### Step 2: the session functions take values (server)

About 230 lines, a pure refactor: the reads stay inside the lock, and the pull request says so for the size.

- `ServerApi.Session.fs`: `ReadKeys`, `CallbackCheck`, `checkCallback`, `sessionKeys` and `enrolmentKeys`; `redeem`,
  `openWith`, `openSession`, `openAfterRedeem`, `supplyPin`, `refresh`, `challenge` and `commit` take the values, as
  in the prototype.
- `ServerApi.StubAdapters.fs`: inside `update` and `guarded`, the session port looks up the keys, reads the ports and
  passes the values to the session functions.
- Tests: the `Session.Ports` helpers of `TestHelpers.fs`, which read the ports and call the session function, here
  over the ports as they are; their callers in `SessionWritesTests.fs`, `StubAdapterTests.fs`, `RefreshTests.fs`,
  `SessionStoreTests.fs` and `VersionIdentityTests.fs`; the launch test of `SourceAdaptersTests.fs`, which calls
  `Session.redeem` with the identity and the standing read before it.

### Step 3: the reads outside the lock (server)

About 90 lines.

- `ServerApi.StubAdapters.fs`: `keysOf` and `guardedKeysOf` look up the keys under the lock; `callbackReads`,
  `ehrOf` and `standingOf` read with the lock open; `update` and `signing` then run the session function on the rows
  loaded again. The comment on `makeSessionPortWith` says how a request reads.
- Tests: `SessionGateTests.fs`, after `IdleSessionTests.fs` in the project file, with a slow EHR port that blocks
  its thread.

### Step 4: asynchronous ports and the gate (server)

About 190 lines.

- `ServerApi.Ports.fs`: `redeem`, `standing` and `read` return an `Async`.
- `ServerApi.SourceAdapters.fs`: the adapters return the `Async` of the library, without `Async.RunSynchronously`;
  `UserRegistryAdapter.standing` takes the active patient read before it.
- `ServerApi.StubAdapters.fs`: the stub identity provider, the stub registry and `StubEhrPatient.portAt` return
  their values with `async.Return`. In `makeSessionPortWith`, `gate` is a `SemaphoreSlim` entered by `inGate`; the
  collected mail needs no lock of its own; `bothOf` reads the EHR and the registry at the same time; the members
  that only change the state return `update` without an `async` wrapper.
- Tests: the `Session.Ports` helpers take the asynchronous ports; `SourceAdaptersTests.fs` runs the ports as
  `Async`; the ports the tests build or read directly return or run an `Async`, in `RefreshTests.fs`,
  `StubAdapterTests.fs` and `SessionWritesTests.fs`; the slow EHR port of `SessionGateTests.fs` waits without a
  thread.

After step 4, #2494 is closed and the prototype worktree and its branch are removed.
