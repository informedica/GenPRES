# Implementation plan for issue #2142: the prescriber sets the norms of the intake totals for a patient

2026-11-30. Line numbers are from `master` at `9d0367ea`. The issue was split off from #2067, which uses the volume
target set for the patient to propose the TPN volume.

## Problem description

Each intake total in the totals bar is checked against the norm of the Totals row that applies to the patient.
`Totals.toTotal` (`src/Informedica.GenORDER.Lib/Totals.fs:267`) checks the total per kg per time against
`MinPerTimeAdj` and `MaxPerTimeAdj` of the row, and the total per time against `MinPerTime` and `MaxPerTime`.
`Totals.normText` (`Totals.fs:294`) writes the norm per kg per time beside the total. The rows come from the Totals
sheet, and nothing in the order plan can change them for one patient.

A prescriber who restricts the fluids of a patient, or who aims for more energy, therefore sees the totals checked
against a norm that does not apply to that patient: a total within the restriction can show as too low, and a total
above the restriction as within the norm.

## Approaches considered

1. Norms on the order plan: the plan holds the norms the prescriber set, by the name of the Totals row, and each
   recalculation of the totals replaces the bounds per kg per time of the rows with those names before the totals
   are checked.
2. Norms on the patient data: the norms travel with the patient, like the weight and the height.
3. A copy of the Totals rows on the plan: the plan holds the full rows that apply, which the prescriber edits.

## Chosen approach

Approach 1. The norms are a prescribing decision for the order plan, not a property of the patient, and #2067 asks
for them to be signed with the plan version. Approach 2 would change the patient data that every order context
carries and is compared on, and approach 3 would store every row of the sheet on every plan and keep a stale copy
when the sheet changes.

- **The norm** is the record `TotalNorm` with the name of the Totals row and an optional minimum and maximum, in the
  unit per kg per time of the row. A norm is valid when no bound is negative and the minimum does not exceed the
  maximum; a norm with only a minimum or only a maximum is valid.
- **Only the norm per kg per time** can be set. The norm per time of the row stays as it is.
- **The plan holds the norms**: `OrderPlan.Norms`, empty when every total has the norm of its row. `Totals.adjust`
  replaces `MinPerTimeAdj` and `MaxPerTimeAdj` of every row whose name matches a norm, ignoring case, and
  `OrderPlan.recalculate` adjusts the rows before it calculates the totals. Step 1 of #2149 replaced
  `Totals.adjust` with `Totals.withNorm`, called by `Totals.getTotals` itself; see
  [2149-workbench-totals-norms.md](2149-workbench-totals-norms.md). The totals query of the nutrition page,
  which adds the orders of the nutrition slots to the plan, sends the norms of the plan as well, so the totals there
  match the totals bar.
- **Each total carries the norm it was checked against**: `IntakeTotal.Norm`. The client starts the editor from this
  norm, so it needs no copy of the Totals sheet.
- **The norm text** of a norm with only a minimum reads "(min x)"; today `normText` writes no text for it.
- **One command sets the norms**: `OrderPlanCommand.SetNorms` with the full array, which the server validates and
  refuses with an error when a norm is not valid. The client machine has the changes `SetNorm` and `ResetNorm`, which
  build the new array from the norms of the plan.
- **A norm is not plan work.** Like the patient data, a norm is an input to the plan: setting or resetting it changes
  no order, so it does not count as a change to sign and gives no warning when the page is left. It is signed with
  the next version. The totals view shows instead that a norm was adjusted: a notice above the totals names each
  total whose norm the prescriber set, and the pencil of that total has the primary colour.
- **Signing**: a signed version stores the norms, and `OrderPlanCommand.Open` takes them, so a version opens with
  the norms as they were signed. A norm set after the last signature is in no version yet: opening a signed
  version, closing the session or leaving the page drops it without asking, since a norm is not plan work. The next
  signature of the plan stores it.
- **Stored plans**: the stored JSON of an order plan holds the norms, with each bound written exactly as
  numerator/denominator. Its structure version goes from 20 to 21, and a stored version 20 row loads as unreadable;
  GenPRES is in alpha and has no stored data to keep. A plan Dto with null norms reads as a plan without norms, as
  for the filter.

## Confidence

High for the library steps. A prototype of all steps (the local worktree `GenPRES-adjustable-totals`, branch
`proto/adjustable-totals`, not committed and not for merging) builds. Its test run fails 4 tests that the steps
below must update: the `normText` test that expects no text for a norm with only a minimum (step 1), and 3
`SqlDatabase` tests of the stored signed version, whose snapshot fixture does not hold the norms (step 1). It
changes about 620 lines of source code under `src/`, comments not counted: about 85 in GenORDER, about 100 in Shared
and Server, about 35 in Client.Core and about 400 in the client UI. The work is therefore split into five steps,
each of about 200 lines or fewer.

The prototype was written in the source files. Steps 1 to 3 rewrite its library code as migration scripts with their
tests, following the script-first policy; the prototype only serves as a reference. The migration also corrects these
points of the prototype:

- `Totals.Dto.fromDto` builds the empty norm inline next to `Totals.noNorm`; it uses `noNorm`.
- `Totals.setNorm` in GenORDER is called nowhere and is left out. The client checks a norm in
  `OrderPlanChange.command` before `Models.TotalNorm.set`, and the server checks every norm again on `SetNorms`.
- `ServerApi.Commands.fs` calls `Informedica.GenPRES.Shared.Models.TotalNorm.isValid` by its full name.
- The editor in the client reads a bound with `Double.TryParse` of the current culture and has its labels in Dutch
  in the code; step 4 reads a bound with a decimal comma or a decimal point, and takes the labels from the terms.

## Steps

### Step 1: the norm of a total, adjusted by the plan, in GenORDER

A migration of `src/Informedica.GenORDER.Lib/Scripts/AdjustableTotals.fsx`.

- `src/Informedica.GenORDER.Lib/Types.fs`: the record `TotalNorm` (`Name`, `Min`, `Max` as `BigRational option`);
  the field `Norm` on `IntakeTotal`; the field `Norms` on `OrderPlan`.
- `src/Informedica.GenORDER.Lib/Totals.fs`:
  - `noNorm`, the norm without a name and without bounds;
  - `toTotal` sets the norm of the total from the row;
  - `normText` writes "(min x)" for a norm with only a minimum;
  - `isValidNorm` and `adjust`, which ignores a norm that is not valid;
  - `Totals.Dto`: `NormDto` with the bounds as `BigRational option`, with `normToDto` and `normFromDto`; `TotalDto`
    gets `Norm`.
- `src/Informedica.GenORDER.Lib/OrderPlan.fs`: `create` with no norms; `recalculate` adjusts the rows by
  `plan.Norms`; the plan Dto stores the norms, and null norms read as none.
- `src/Informedica.GenPRES.Server/ServerApi.Mappers.OrderContext.fs` and `ServerApi.Mappers.Session.fs`: the shared
  contract has no norms yet, so `total` sets `noNorm` and both plan Dtos have no norms. These stop-gaps go in step 2
  and carry the issue number.
- `src/Informedica.GenPRES.Server/ServerApi.SqlAdapters.fs`: the structure version of the stored order plan goes
  from 20 to 21.
- Tests in `tests/Informedica.GenORDER.Tests/`:
  - `TotalsSeverityTests.fs`: the `normText` test "a norm with only a minimum shows no norm" now expects "(min x)";
    `adjust` replaces the norm of the row with the name of a norm, ignoring case, and
    leaves the other rows; an invalid norm leaves its row; a total below a norm set for the patient is `BelowNorm`
    where it was `WithinNorm` against the row; `normText` of a norm with only a minimum; `isValidNorm` for a negative
    bound, a minimum above the maximum, one bound only and no bounds; the norm Dto round-trips, and a bound that is
    no decimal round-trips exactly through the canonical JSON; a total carries the norm of its row, or the norm set
    for the patient;
  - `OrderPlanTests.fs`: `recalculate` checks the totals against the norms of the plan; the plan Dto round-trips the
    norms, and a plan Dto with null norms reads with none; the infusion and the volume row are shared fixtures;
  - the fixtures that build an `IntakeTotal` or an `OrderPlan` in `Tests.fs` and `OrderPlanTests.fs`.
- Tests in `tests/Informedica.GenPRES.Server.Tests/`: `SqlRecordTests.fs` reads the fixture `order_plan_v21.json`
  with a volume norm, with every structure version one higher; a stored version 20 row loads as unreadable, and a
  signed version keeps its norms. The fixtures that build an `IntakeTotal` or an order plan Dto in
  `MappersOrderContextTests.fs` and `MappersOrderPlanTests.fs`.

About 80 changed source lines.

### Step 2: the norms reach the client and are signed

A migration of a script for the shared types, the commands and the mappers, with their tests.

- `src/Informedica.GenPRES.Shared/Types.fs`: the record `TotalNorm` with `decimal option` bounds; the field `Norm` on
  `IntakeTotal`; the field `Norms` on `OrderPlan` and on `SignedOrderPlan`.
- `src/Informedica.GenPRES.Shared/Models.fs`: `OrderPlan.create` with no norms.
- `src/Informedica.GenPRES.Shared/Api.fs`: `TotalsQuery.Norms`; the command `SetNorms of TotalNorm[] * OrderPlan`;
  `Open` takes the norms; `OrderPlanCommand.toString` for both.
- `src/Informedica.GenPRES.Server/ServerApi.Ports.fs` and `ServerApi.Adapters.fs`: `openWith` and `totals` take the
  norms, and `totals` adjusts the rows by them.
- `src/Informedica.GenPRES.Server/ServerApi.Commands.fs`: `toNorms` maps the norms to the norms of GenORDER;
  `validNorms` refuses a norm that `Totals.isValidNorm` of GenORDER refuses; `SetNorms` recalculates the plan with
  the norms, or returns the error; `Open` and the totals query pass the norms.
- `src/Informedica.GenPRES.Server/ServerApi.Mappers.OrderContext.fs`: `norm` maps the decimal bounds of the contract
  to the exact BigRational bounds of GenORDER, `normBack` maps them back to the decimal of their float value; `total` and
  `totalBack` map the norm; the stop-gap of step 1 goes.
- `src/Informedica.GenPRES.Server/ServerApi.Mappers.Session.fs`: the plan and the signed version map the norms both
  ways; the stop-gaps of step 1 go.
- `src/Informedica.GenPRES.Client.Core`, since the build needs it once the contract changes:
  - the pattern matches on `Open` take the third field; the plan machine opens a signed version without norms, a
    stop-gap with the issue number until step 3 keeps the norms of a signed version;
  - the totals query in `Client.fs` sends the norms of the plan;
  - `PlanWorkPolicy.changedBy` puts `SetNorms` with the commands that do not change the plan, and `Trail.fs` writes
    the command, since a match without the case warns.
- Tests in `tests/Informedica.GenPRES.Server.Tests/`: `SetNorms` recalculates the plan with the norms and refuses a
  minimum above its maximum and a negative bound before the port; `Open` passes the norms; the totals query passes
  the norms as exact norms of GenORDER (`OrderPlanSwitchTests.fs`); the mappers carry the norm of a total and the
  norms of a plan and of a signed version both ways (`MappersOrderContextTests.fs`, `MappersOrderPlanTests.fs`);
  the fixtures and the stub ports. In `tests/Informedica.GenPRES.Client.Core.Tests/`: `SetNorms` leaves the plan
  work as it was (`PlanWorkPolicyTests.fs`), and the fixtures that build an `OrderPlan`, an `IntakeTotal`, a signed
  version, a totals query or an `Open` command.

About 100 changed source lines.

### Step 3: the plan machine sets and resets a norm

A migration of a script for Client.Core, with its tests.

- `src/Informedica.GenPRES.Client.Core/StateMachines/OrderPlanMachine.fs`: the changes `SetNorm of TotalNorm` and
  `ResetNorm of name`; `OrderPlanChange.command` builds `SetNorms`, and gives `None` for a norm that is not valid;
  `meanwhile` shows the new norms while the request runs; a signed version waits with its norms in `NoPatientData`
  and opens with them.
- `src/Informedica.GenPRES.Client.Core/Models`: the module `TotalNorm` with `isValid`, `set`, `remove` and `isSet`,
  which only the client uses.
- `src/Informedica.GenPRES.Client.Core/Trail.fs`: the trail lines of the two changes.
- Tests in `tests/Informedica.GenPRES.Client.Core.Tests/`: `OrderPlanMachineTests.fs` for a set norm, a reset norm,
  an invalid norm that sends nothing, a signed version that opens with its norms, and a norm set and not signed
  that is gone after the signed version is opened again; `Models/TotalNormTests.fs` for the `TotalNorm` module;
  `TrailTests.fs` for the trail lines; the norms the tests share in `OrderFixtures.fs`.

About 45 changed source lines.

### Step 4: the norm editor in the totals bar

Client UI code, without a script.

- `src/Informedica.GenPRES.Client/AppEnv.fs` and `App.fs`: `SetNorm` and `ResetNorm` on `IOrderPlan`, which dispatch
  the plan changes.
- `src/Informedica.GenPRES.Client/Pages/GenPres.fs`: the totals bar of the plan and the nutrition page get the norm
  editor; the totals of the workbench order on the Prescribe page do not. Since #2149 the Prescribe page shows the
  totals of the workbench order checked against the norms of the plan; see
  [2149-workbench-totals-norms.md](2149-workbench-totals-norms.md).
- `src/Informedica.GenPRES.Client/Views/Totals.fs`: a pencil beside each total that has a norm, in the primary
  colour when the prescriber set the norm; it opens a popup with a field for the minimum and for the maximum, and the
  actions cancel, standard norm (reset, only for a norm that was set) and OK (only for a valid norm). A field with a
  bound that is not valid shows the error colour. While a plan request runs, the pencils, OK and standard norm are
  disabled, since the plan ignores a change then.
- `src/Informedica.GenPRES.Client/Views/Totals.fs`: a warning notice above the totals that names each total whose
  norm the prescriber set, wherever the totals are calculated with the norms of the plan: the totals bar of the plan
  and the nutrition page. The totals of the workbench order on the Prescribe page were calculated with the norms of
  the Totals sheet and showed no notice; since #2149 they are checked against the norms of the plan, and the notice
  names every total with a custom norm on each of the three pages, see
  [2149-workbench-totals-norms.md](2149-workbench-totals-norms.md). The print view does not show the notice yet; that
  follows in a later issue.
- The labels of the pencil and the popup and the text of the notice as terms in `Terms.fs` and `localization.tsv`.

About 280 changed source lines, above the limit of 200: the pull request waives the limit. The pencil, the popup and
the notice only work together, and without the notice the pencil and the popup alone take about 250 lines, so a split
would leave a pencil that opens nothing. No test project covers the Fable views, so this step is checked by hand: set
a norm, see the norm text and the state of the total change and the notice appear, reset it and see the notice go,
sign the plan and open the signed version, try a negative bound and a minimum above the maximum, and see the pencils
and OK disabled while a plan request runs.

### Step 5: step buttons and linked bounds in the norm editor

Client UI code, without a script.

- `src/Informedica.GenPRES.Client/Views/Totals.fs`: each bound field gets the step buttons of `Components.QuantityField`,
  in steps of 0,1 below 10, 1 below 100 and 10 from 100, and never below 0; a step down from 10 or 100 takes the step
  of the range below, so it undoes a step up. A minimum stepped or typed above the maximum takes the maximum with it,
  and a maximum below the minimum takes the minimum with it. A step up of an absent maximum starts at the minimum.

About 150 changed source lines, checked by hand: step each bound up and down, past the other bound and to 0.
