# Implementation plan for issues #2672 and #518: the Session ending in the client and the hand-over between tabs

2026-12-21. Drafted for review. Function names are from `master` at `32e2b818`. The code was prototyped first in the
worktree `GenPRES-2672-server-ending`, which is based on the same commit. This implementation plan migrates that
prototype.

## Problem description

- **#2672.** When the server ends a Session, the client keeps the patient, the workbench and the order plan of that
  Session, and a workbench request that is out lands after the ending. A close by the user clears them.
- **#518.** A relaunch in a new tab of the same browser profile makes the old tab inactive. Its unsigned orders stay in
  the old tab, where they cannot be signed, and the new tab starts without them.

The two issues meet at one point: when another tab takes the Session over, the old tab must keep its order plan, so
that it can hand the orders over. Every other ending clears the patient.

## Requirements

- #2672: SSRS_GUI_SECURITY_003, SSRS_GUI_SECURITY_004.
- #518: SSRS_GUI_PLAN_006.

## Approaches considered

For #2672, an ending from the server can:

1. Clear the patient for every ending.
2. Clear the patient for every ending but the one where another tab took the Session over. That tab keeps the patient
   and the order plan, and drops only the requests of the workbench and the nutrition slots.

For #518, the issue lists the alternatives: `localStorage`, `sessionStorage`, a `SharedWorker`, taking the Session back
in the old tab, and a hand-over through the server. The issue chooses a `BroadcastChannel` between the tabs.

## Chosen approach

Option 2 for #2672, and the `BroadcastChannel` of #518. The decisions are the user's, from the prototype:

- **An ending from the server clears the patient**, as a close by the user does, except when another tab took the
  Session over. A submission that is out still tells its outcome.
- **A tab that another tab took over keeps the patient and the order plan.** It drops the requests of the workbench and
  the nutrition slots. A request of the order plan stays out.
- **The new tab offers the carried orders only while its own order plan is unchanged** since it opened: empty, or the
  signed version as it opened. Accepting replaces that order plan.
- **The carried orders open on the patient data of the new tab's own Session.** After the open, the new tab updates
  the order plan to its current patient data, so the server calculates every order again, as after a change of the
  weight. The carried orders count as opened only once that update answers.
- **Only the order plan is carried**, not the workbench and not the nutrition slots.
- **With several old tabs holding orders, the first that answers wins.** The new tab ignores the other answers.
- **The answers carry the user and the patient.** The new tab drops an answer for another user or patient.
- **The old tab keeps its orders until the new tab tells that they opened.** When they do not open, the new tab asks
  again.
- **The old tab learns at once that it is no longer active.** When a new tab asks for orders of the same user and
  patient, the old tab checks its token with the server. A new session command answers whether the token is still the
  token of the Session, and changes nothing.
- **A carried open that is cut off can start again.** When the patient data are cleared, or the tab starts over for a
  new address, while the carried orders open, the tab can ask again when a Session opens for the same user and
  patient.
- **A start-over keeps the tab's part in the hand-over**, so the tab keeps its id and still asks and answers.
- **Nothing is stored in the browser.** Local Storage and Session Storage stay empty, and IndexedDB holds only the
  launch keys.

## Confidence

High: the code is in the prototype. On `32e2b818` the solution builds without warnings; 2102 Client.Core tests, 2692
Server tests and 106 Shared tests pass, and the whole browser suite passes, with nine browser tests for these issues
in `TabTests.fs`.

## Script first

As in earlier migrations of a prototype, the reviewed prototype stands in for the script of the Client.Core code.

## Steps

Each step is one pull request with its tests, and a step starts after the pull request of the step before it is
merged. The line counts are the added and changed lines of shipped code under `src/`, comments left out, as in the
prototype. The code is ported by hand, edit by edit. `dotnet run servertests` runs in full before each pull request,
and the browser tests of the step run with `dotnet run BrowserTests`.

| Step | Content | Lines | Closes |
| --- | --- | --- | --- |
| 1 | An ending from the server clears the patient; a takeover drops the requests | 20 | #2672 |
| 2 | The token check | 40 | |
| 3 | The order plan opens carried orders | 75 | |
| 4 | The hand-over machine | 190 | |
| 5 | The channel between the tabs, the lane and the offer | 115 | #518 |
| 6 | The documents of #518 | 0 | |

Steps 2, 3 and 4 add code that no tab reaches until step 5 connects it.

### Step 1: an ending from the server clears the patient (Client.Core)

About 20 lines. Closes #2672.

- `SessionMachine.fs`: `SessionEffect.DropRequests`. A notice that ends the Session, and `SignatureEndedSession` from
  an open Session, give `SetPatientData None` before `CallCloseSession`. The ending `InactiveTab`, from a notice or from
  `SessionMsg.InactiveTab`, gives `DropRequests` and keeps the patient.
- `OrderContextMachine.fs`: `OrderContextMsg.RequestDropped` drops the request under way and keeps the workbench.
- `Lanes.fs`: `DropRequests` goes as `RequestDropped` to the workbench and to every nutrition slot.
- `Trail.fs`: the texts of `DropRequests` and `RequestDropped`.
- Tests:
  - `SessionMachineTests.fs`: every ending from the server clears the patient; `InactiveTab` drops the requests and
    keeps the patient.
  - `LanesTests.fs`: an ending from the server with the workbench and order plan requests out clears the patient, and
    a late workbench answer changes nothing. A takeover drops the workbench and slot requests and keeps the order plan.
    The prototype's takeover test opens no nutrition slot; the migrated test also starts a slot with a request out and
    checks that the slot request is dropped.
  - Browser, a new `TabTests.fs`: a Session the server ends during a filter request clears the patient; a Session
    another tab took over keeps the patient and the order plan. Until step 5 the old tab learns of the takeover at its
    next request, so this test sends one, as the first version in the prototype did.

### Step 2: the token check (Shared, Server, client)

About 40 lines. Part of #518: the token check is a new session command that serves the hand-over between the tabs.

- `Api.fs`: `SessionCommand.CheckToken` with the token of the tab, and `SessionResponse.TokenCurrent`. The match that
  gives the log name of a session command gets the case `CheckToken`.
- `ServerApi.Ports.fs`: `SessionPort.checkTab`. `ServerApi.StubAdapters.fs`: `Session.whenOwnToken` with no change.
  `ServerApi.Adapters.fs`: the disabled session port answers `Done`. `ServerApi.Commands.fs`: `CheckToken` answers
  `InactiveTab` for an old token and `TokenCurrent` otherwise, also without a session cookie.
- `SessionMachine.fs`: `SessionMsg.CheckToken` gives `SessionEffect.CallCheckToken` from an open Session, and nothing
  while the tab closes its Session or has no open Session.
- `App.fs`: `CallCheckToken` sends the command and dispatches `SessionMsg.InactiveTab` only for `InactiveTab`; a
  failed call is logged. `TokenCurrent` joins the answers that the other session calls do not expect.
- `Trail.fs`: the texts of `CheckToken` and `CallCheckToken`.
- Tests: `InactiveTabTests.fs`, a token check tells an old tab that another tab has the Session and changes nothing;
  `StubAdapterTests.fs`, `checkTab` in the empty session port; `SessionMachineTests.fs`, `CheckToken`.

### Step 3: the order plan opens carried orders (Client.Core)

About 75 lines.

- `OrderPlanMachine.fs`:
  - `OrderPlanMsg.OpenCarried` opens the carried orders and norms with `OrderPlanCommand.Open` on the current patient
    data, only while the order plan is as signed and has no request out. The orders stay unsigned: the opened version
    stays the base of the differences.
  - `OrderPlanCommand.Open` recalculates only the totals, and the update that follows an open is sent only when the
    patient data differ from those of the open. So the answer to a carried open is always followed by
    `OrderPlanCommand.UpdatePatientData` on the current patient data, under the same request id, and the server
    calculates every carried order again. The order plan as it opened keeps showing until that update answers.
  - `OrderPlanMsg.HandedOver` empties the order plan.
  - `OrderPlanEffect.CarriedOpened`, `CarriedNotOpened` and `CarriedDropped` tell the outcome. `CarriedOpened` comes
    with the answer to the update, not with the answer to the open. A failed open or a failed update leaves the order
    plan as it opened, as signed, and gives `CarriedNotOpened`. Clearing the patient data during a carried open or
    its update gives `CarriedDropped`.
  - `OrderPlanState.carrying`.
- `Trail.fs`: the texts of the new messages and effects.
- Tests in `OrderPlanMachineTests.fs`: a carried open sends the update on the current patient data and keeps the
  order plan as it opened until the update answers; a refused open; a failed open; a failed update leaves the order
  plan as it opened; `CarriedOpened` only after the update of a carried open, and not after an ordinary open;
  `CarriedDropped` when the patient data are cleared during a carried open.

### Step 4: the hand-over machine (Client.Core)

About 190 lines.

- `StateMachines/CarryOverMachine.fs`, new: `TabMessage` (`Asking`, `Holding`, `Requesting`, `Handover`, `Opened`),
  `CarryOverState`, `CarryOverMsg`, `CarryOverEffect` and the transition. It answers an `Asking` for its own user and
  patient with `Holding` and `CheckSession`, offers the first `Holding` for its owner, posts `Requesting` on accept,
  and clears the order plan only on `Opened`.
- `MachinePolicies/CarryOverPolicy.fs`, new: `planHolding` reads the order plan as unchanged or holding unsigned
  orders; `ownerOf` reads the user and patient of an open Session.
- `Trail.fs`: the texts of the messages, effects and state of the hand-over machine. The `carryOver` step and the
  `LanesStep.CarryOver` case in `lanes` wait for step 5, which adds that case to `Lanes.fs`.
- Tests: `CarryOverMachineTests.fs` and `CarryOverPolicyTests.fs`.

### Step 5: the channel between the tabs, the lane and the offer (Client.Core, client)

About 115 lines. Closes #518.

- `Lanes.fs`: the `CarryOver` lane. A Session that opens for another user or patient sends `OwnerOpened`. The routes:
  `OpenCarried` and `ClearPlan` to the order plan, the carried outcomes back to the hand-over, `CheckSession` to
  `SessionMsg.CheckToken`. A start-over keeps the hand-over state, and gives `CarriedDropped` during a carried open.
- `Trail.fs`: the `carryOver` step, and the `LanesStep.CarryOver` case in `lanes`.
- `TabChannel.fs`, new: the `BroadcastChannel` `genpres-carryover-v1`, with messages as JSON text through
  `Fable.SimpleJson`; a message that does not parse is dropped.
- `App.fs`: the tab id at init, the listener that reads the latest dispatch through a ref, `Post`, and the offer as an
  info notice with "Take over" and a close button, disabled while a request is out.
- `Terms.fs` and `localization.tsv`: `Carry Over Offer` and `Carry Over Accept`, after the Signing terms.
- `ARCHITECTURE.md`: `CarryOver` in the state machines of the diagram and in the row of the entry files.
- Tests:
  - `LanesTests.fs`: two tabs hand the orders over on accept, and the new tab updates the carried orders to its own
    patient data before the old tab is told that they opened; carried orders that do not open stay in the old tab and
    the new tab asks again; a start-over keeps the tab id; a start-over during a carried open lets the tab ask again.
  - `TabTests.fs`: the takeover test waits for the inactive screen without a request and checks the token check. New:
    the hand-over, no offer for another patient, another user, an empty order plan or across browser profiles, two new
    tabs where only the last can take the orders over, nothing in the browser storage, and carried orders calculated
    again in a new tab with another weight than the old tab.
- In the app: the stub launch steps of #518, Verification 3 to 7.

### Step 6: the documents of #518

- `docs/scenarios/integration/uc-08-session-ends.md`: the "Not built" entry, the paragraph on carry-over, and the note
  "step 3, the carry-over: not built" in the sequence diagram.
- `docs/scenarios/integration/actors-and-edges.md`: the edge between the tabs of one browser profile.
- `docs/scenarios/integration/Integration.fsx`: the edge between the tabs in the design model.
