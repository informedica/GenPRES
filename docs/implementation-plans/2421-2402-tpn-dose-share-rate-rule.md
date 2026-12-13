# Implementation plan for issues #2421, #2402, #2426 and #2428: keep the TPN dose share on a composition change, and a rate rule for a step of a timed order

2026-12-13. Drafted for review. Function names and line numbers are from `master` at `29b31e6e`. The code was
prototyped in a separate worktree first; this plan migrates that prototype.

## Problem description

**#2402.** A step of the dose quantity on a timed order keeps the rate. The time then follows the dose, and when the
time leaves its constraints the solver refuses the order: a dose of 78 mL at a set rate of 3.2 mL/uur and one dose a
day gives a time of 24.375 uur against a maximum of 24 uur, so the schedule count comes out above 1.
`Recipe.orderableDoseQuantityStep` (`src/Informedica.GenORDER.Lib/OrderProcessor.fs:1053`) keeps the rate through
`Recipe.keptRate` (line 1026).

A step down can also put the time below its minimum without a solver error, on `master` too: a step of -100 mL at
50% gave 17.7 uur against 20 to 24 uur.

**#2428.** A step of the dose rate fails the same way, mirrored: `Recipe.orderableDoseRateStep`
(`OrderProcessor.fs:1107`) keeps the dose quantity, so the time follows the rate. In the app, 67 mL at 2.8 mL/uur took
23.9 uur; one step down to 2.7 mL/uur gave 24.8 uur and the solver refused the order, because the schedule count came
out above 1. A step up that puts the time under its minimum is not refused, and leaves the time outside its constraints.

**#2421.** While the dose quantity of a TPN order is less than its orderable quantity, the client locks the
composition (`IntakePolicy.isCompositionLocked`, `src/Informedica.GenPRES.Client.Core/Policies/IntakePolicy.fs:56`;
`NutritionSlot.fs:1079`), because `Recipe.componentOrderableQuantityStep` (`OrderProcessor.fs:1126`) cannot keep a
partial dose: with more than one component it sets the dose count to 1, the dose quantity back to its minimum and
increment, and keeps the rate. The dose then becomes the whole orderable quantity at the rate of the partial dose,
and the step is refused or the dose silently goes to 100%. The issue gives the measurements.

All of these have the same cause: a step keeps one side of dose quantity = rate × time, and the time follows without a
check against its constraints. A dose quantity step and a component step keep the rate; a rate step keeps the dose
quantity.

## Approaches considered

For the component step, #2421 records why the alternatives fail:

1. Keep the dose count. The new dose lies on the 1 mL dose increment only for a few orderable quantities.
2. Release the rate and keep the time. The new rate lies on the 0.1 mL/uur rate increment only by chance.
3. Release the rate without applying the share again. The order is not solved and the partial dose is lost.
4. Release the rate, set the time back to its calculated constraints, set the dose count to 1, step, then apply the
   share again as a percentile of the dose quantity.

For the dose step, #2402 lists two options: adjust the rate, or keep the user from stepping past what the rate
allows.

## Chosen approach

Approach 4 for the component step, with the share applied exactly rather than as a percentile, and for both steps
one rate rule. Decided by the maintainer during the prototype (2026-12-13):

- **Rate rule.** A step or a change of the dose share keeps the rate while the time stays within its constraints.
  When the time leaves its constraints, the rate goes to the smallest rate that fits, so the time ends just under
  its maximum. When the time came out past its maximum, this raises the rate by the least amount that fits; when
  the time came out under its minimum, it lowers the rate to the longest time, not only as far as the time minimum
  needs (confirmed after the app check). There is no margin before the next administration.
- **Dose rule for a rate step.** On every timed order, medication and nutrition alike, a step of the dose rate keeps
  the dose quantity while the time stays within its constraints. When the time leaves its constraints, the dose
  quantity changes by the least amount that fits: the largest dose that fits when the time came out past its
  maximum, the smallest dose that fits when it came out under its minimum. The share of the orderable quantity
  follows the dose. When no dose fits, the step is refused and the order stays as it was.
- **A warning when a rate step changes the dose.** A lower rate can make the time run into the next administration,
  so the dose is lowered; a higher rate can make the time shorter than its minimum, so the dose is raised. In both
  directions the order shows one warning that the dose was changed to keep the time within its constraints. The
  warning comes from the server, as a notice of the scenario, like the notice that the rules no longer apply; the
  next command on the order removes it. When the changed dose falls outside a dose limit, the dose lies outside its
  constraints and the dose warning shows as well (decided after the review of this plan).
- **A refused rate step says why.** When no dose fits the time after a step of the dose rate, the step is refused
  with its own reason, not the general "the order cannot be calculated with it", so the prescriber sees that the
  time would fall outside its constraints at the new rate. A step down that lowers the dose below a dose limit is
  not refused: it gets the dose warning and the warning that the dose was changed (decided after the app check of
  2026-12-13: furosemide 5 mL at 33.3 min, 8 calculated steps down, gave 1 mL at 60 min, 0.235 mg/kg against 1 to 4
  mg/kg/dosis; 13 mL at 142 mL/uur, a step up to 158 mL/uur needed at least 13.2 mL, more than the orderable
  quantity of 13 mL, and was refused with the general message).
- **The orderable quantity stays** when a rate step lowers the dose. On a medication order the dose count then lies
  outside its constraint, and that shows as well.
- **A change of the dose share** (the intake slider, "Set to 100%") follows the rate rule on a timed order with a
  single rate. Only an order without a single rate that got the median preset gets the median rate, as before.
- **No notice** tells the prescriber that the rate was raised.
- **The notice below 100% stays**, with its "Set to 100%" action, but no longer says that the composition is locked:
  "The dose quantity is {0}% of the total." This differs from point 3 of #2421, which removes the notice and its
  button; the maintainer chose to keep them as information.
- **A diluent choice** sets the component quantities again, then the same dose quantity, and the rate by the rate
  rule; the time follows.
- **A component selection** (the checkboxes) sets the component quantities again, then the dose at the same share
  of the changed orderable quantity, and the rate by the rate rule.
- **The share is exact.** The dose at the same share is the old dose quantity divided by the old orderable quantity,
  as an exact fraction, times the new orderable quantity; the dose quantity value closest to that target is
  selected, the lower value when the target lies halfway between two values. A percentile of the dose quantity is
  not used for this, because a percentile is a position between the minimum and the maximum of the dose quantity,
  which equals the share only when the minimum is 0 and the maximum is the orderable quantity. A whole percentage
  is not used either, because rounding it moves the dose a little at every step (decided after the review of this
  plan).
- **A quantity a step set outside its defined constraints** is set again as a component step sets it, both after a
  diluent choice and after a component selection ("Both").
- **A component without a given quantity**, such as a component that was just added, gets the median of its range,
  as the preset of a new order gives it ("Median").

## Confidence

High. The prototype builds and its tests pass, and the replay script (`proto-scratch/Replay.fsx` in the prototype
worktree) replays the client's commands on the demo rules with the expected results. The prototype was also checked
in the running app on 2026-12-13, with the values taken from the server's order log:

- The full flow, on one TPN order: a diluent choice kept the composition, the dose, the rate and the time; a
  component step kept the rate while the time fitted; a component turned off lowered the rate to the smallest rate
  that fits, because the kept rate put the time under its minimum; a component turned on again got its old quantity
  back and the smallest rate that fits, because the lower rate put the time past its maximum; after the dose was set
  to 70%, a component step kept the share at 70% and the rate; a second diluent choice kept everything.
- A diluent choice after two components were stepped outside their defined constraints: the fallback of
  `SetComponentQuantities` set both quantities again, and the composition, the dose, the rate and the time stayed.
  The earlier failure ("Try kept the order, the effects failed: ValueNotInRange KCl 7,4%") was from a session before
  that fallback.

The app check found two points, the review of this plan a third, and a later app check a fourth; all four are
changed in the prototype since:

- When a component was turned off, setting the quantities again still set the old quantity of the removed
  component, and the log warned "Try kept the order, the effects failed: NoSuchVariable" for it. Setting the
  quantities again now leaves out the components that the order does not have; checked in the app at 16:13
  (CaCl2 3,3% turned off, no NoSuchVariable warning).
- Setting the dose share set the median rate on an order that got the preset and did not keep a rate the
  prescriber set. It now follows the rate rule; in the app, "Set to 70%" took 11 to 4.1 mL/uur at 23.5 uur.
- The prototype kept the share as a whole percentage and selected it as a percentile of the dose quantity. Its
  tests passed because the dose quantity in their fixture ranges up to the orderable quantity. The prototype now
  keeps the exact share. Three of its tests fail with the whole percentage: the step of gluc 10% at 50%, and on the
  fixture with a dose quantity maximum below the orderable quantity the component step and setting the dose again at
  a share. The replay gives the dose closest to the exact share after each component change. In the app (session at
  18:43, dose increment 0.1 mL): 50% gave 68.5 of 137.0 mL; gluc 10% four calculated steps down and up again gave
  65.0 of 130.0 and back 67.0 of 134.0, with no drift; Kacetaat five steps up gave 67.1 of 134.3, a target of 67.15
  halfway, so the lower value; Kacetaat six calculated steps up gave 70.0 of 140.2 and raised the rate from 2.9 to
  3 mL/uur, because the time would pass 24 uur.
- A step of the dose rate was refused at 24.8 uur (problem description). The prototype now keeps the dose of a rate step
  while the time fits, else selects the closest dose that fits. On the TPN fixture at 50% (540 of 1079 mL, 24.8 mL/uur):
  22.5 mL/uur keeps 540 mL at 24.0 uur; 22.4 mL/uur gives 537 mL at 23.97 uur; 27.0 mL/uur keeps 540 mL at 20.0 uur;
  27.1 mL/uur gives 542 mL at 20.0 uur. On the amfotericine B fixture that the tests make timed
  (`Scenarios.amfoWithNaClTwoStrengthsTimed`; in the rules amfotericine B is not a timed order), with 50 mL at 40
  mL/uur, 1 to 2 uur and a dose limit of 3 to 5 mg/kg/dag: 30 mL/uur keeps 50 mL; 20 mL/uur gives 40 mL at 2 uur, with
  the orderable quantity at 50 mL and the dose count outside its constraint; 10 mL/uur gives 20 mL, and the dose of 1.71
  mg/kg/dag lies outside its constraints; 60 mL/uur is refused, no dose fits. The replay on the demo rules
  (Samenstelling E at 50%, 950 of 1900 mL, 39.6 mL/uur at 23.9 uur), run again after a raised dose got the warning too:
  one step down gives 948 mL at 24.0 uur with the warning, a step up keeps 950 mL without it, and 80 steps up give 952
  mL at 20.0 uur with the warning, the first step up that changes the dose. In the app (sessions at 19:40, 19:45 and
  19:58): Primene at 50%, 68.9 mL at 2.9 mL/uur, one calculated step down gave 48 mL at 2 mL/uur and 24 uur; furosemide
  IV (5 to 60 min), 4 mL at 13 mL/uur, ten calculated steps down gave 3 mL at 3 mL/uur and 60 min, 0.882 mg/kg below the
  dose limit of 1 mg/kg, with the dose count of 1.33 x outside its constraint, the dose warning and the warning that the
  dose was changed; furosemide 13 mL at 147 mL/uur and 5.31 min, a step up to 162 mL/uur needed at least 13.5 mL, more
  than the orderable quantity of 13 mL, and was refused. Later the same day, with step 4 built (sessions at 20:22,
  20:23, 20:26, 20:28 and 20:31): Samenstelling E at 50%, 950 mL, a rate step from 47 to 48 mL/uur gave 960 mL at 20
  uur, then 980 and 1000 mL at 49 and 50 mL/uur; from 745 mL at 34 mL/uur, steps up gave 800, 860 and 920 mL at 40, 43
  and 46 mL/uur and 20 uur, with the warning that the dose was changed; Samenstelling E at 100%, 1900 mL, 30 calculated
  steps down from 87.1 to 58 mL/uur gave 1392 mL at 24 uur, with the warning. A rate step that no dose fits was refused
  with the reason of step 4: Samenstelling E at 100%, 1900 mL, steps up from 92 to 96 and from 94 to 101 mL/uur;
  furosemide 13 mL at 147 mL/uur, a step up to 177 mL/uur that needed at least 14.8 mL. The snackbar showed the English
  text, because the Localization sheet does not have the row yet. Not yet checked in the app: that another refusal keeps
  the general text.

## Steps

Each step is one pull request, with its tests moved from the prototype. The steps build on each other in this
order. The client lock goes last, so the composition stays locked below 100% until every composition change keeps
the share.

### Step 1: the effects FirstOf and RequireWithinConstraints

No behaviour changes; the effects are not used yet.

- `Types.fs`: add to `OrderEffect` (line 567), after `Try` (line 609), each with its `///` line:
  - `FirstOf of OrderEffect list list`: runs the lists of effects in turn, each on the order as it was before the
    effect, and returns the result of the first list that succeeds; when every list fails, the failure of the last
    list.
  - `RequireWithinConstraints of OrderVariableReference`: fails with `ValueNotInRange` when the variable lies outside
    its defined constraints, so that a `FirstOf` tries its next list.
- `OrderProcessor.fs`, `OrderEffect.apply` (line 807): a case for each effect before `OrderEffect.Try`. `FirstOf`
  logs an info event when it goes on to the next list.
- `OrderEffect.setBackNames` (line 787) becomes recursive and collects the names within every list of a `FirstOf`.
- `OrderEffect.forConcentration` (line 910) adapts the effects within every list of a `FirstOf` too.
- Tests (`tests/Informedica.GenORDER.Tests/Tests.fs`): `FirstOf` returns the first list that succeeds, runs each list
  on the order before the effect, and returns the failure of the last list when every list fails;
  `RequireWithinConstraints` passes an order within its constraints and fails one outside; `setBackNames` sees the
  set-backs inside a `FirstOf`. The prototype tests these effects only through the recipes of steps 3, 4 and 5, so
  these tests are new.

### Step 2: the closest value of a range

No behaviour changes; nothing selects the closest value yet.

- `src/Informedica.GenSOLVER.Lib/Variable.fs`:
  - `nearestNthClosest target var`: `nearestNth` (line 3409) with `Array.nearestIndex` of
    `Informedica.Utils.Lib` for a value set, which takes the lower value on a tie, and for a minimum, increment and
    maximum the number of increments rounded to the nearest whole number, one half down.
  - `setNearestValueClosest target var` after `setNearestValueAtLeast` (line 3462): sets the value at that place,
    and keeps the variable as it is when `nearestNth` finds no place.
  - The module alias `UtilsArray` for `Informedica.Utils.Lib.Array` after `module ValueSet` (line 3097).
- `Types.fs`: `NearestSide.Closest` (line 324), with its `///` line.
- Every match on `NearestSide` gets the case: `OrderVariable.setNearestValue` (`OrderVariable.fs:508`) calls
  `Variable.setNearestValueClosest`; the text of the command in `OrderContext.fs` (line 584) writes "Closest";
  `TotalsVolumeCorrectionTests.fs:76` reads no floor for it. `Totals` does not produce the case.
- Tests (`tests/Informedica.GenSOLVER.Tests/Tests.fs`), next to `nearestTests` (line 3938) and in the list at line
  4013, from the prototype: the closest value of the value set 10, 20, 30 for 14, 16, 15, 25, 0 and 40 is 10, 20,
  10, 20, 10 and 30; of the range 1 to 10 by 1 for 4.4, 4.6, 4.5, 6, 0 and 12 it is 4, 5, 4, 6, 1 and 10; a variable
  without a number of values is kept as it is.

### Step 3: the rate rule for a dose quantity step and the dose rule for a rate step (#2402, #2428)

- `Types.fs`: add `StepRate` (`Kept | Released`) after `Recipe` (line 636), each case with its `///` line.
- `Recipe` (`OrderProcessor.fs:1005`):
  - `stepKeptRate stepRate ord`: `keptRate` for `Kept`, no reference for `Released`.
  - `releasedRate stepRate ord`: for `Released` on a schedule with a time, sets the rate back to its defined
    constraints and the time to its calculated constraints.
  - `orderableDoseQuantityStep` (line 1053) and `componentOrderableQuantityStep` (line 1126) take `stepRate` first,
    use `stepKeptRate` in place of `keptRate`, and end with `releasedRate`.
  - `effects` (line 1248) becomes `effectsWith stepRate`; `effects` stays as `effectsWith StepRate.Kept`, so every
    other caller is unchanged.
- `OrderAction` (line 1308):
  - `rateElseSmallest rate`: a `FirstOf` of [the rate constrained to rate, solve, `RequireWithinConstraints` on the
    time] and [the smallest rate, solve].
  - `keepRateElseSmallest ord`: `rateElseSmallest` with the rate of the order, when the rate has a single value;
    else no effects.
  - In `effects` (line 1380), before `SetCommand.WithRecipe recipe` (line 1493): a step of the dose quantity on a
    schedule with a time runs `FirstOf` [the kept step, then `RequireWithinConstraints` on the time] and [the
    released step, then `keepRateElseSmallest`].
  - In `effects`, before `SetCommand.WithRecipe recipe`: a step of the dose rate on a schedule with a time, with a
    dose quantity of a single value, runs `FirstOf` [the step as `Recipe.OrderableDoseRateStep` gives it, then
    `RequireWithinConstraints` on the time] and [the step after the percentile recipe of the dose quantity, which
    sets the dose quantity, the rate and the time back, then the dose quantity value closest to the old dose with
    `Choice.Nearest(dose, NearestSide.Closest)` (step 2), solve]. The closest value within the range that the rate
    and the time constraints leave is the dose that changes least. A dose quantity without a single value takes the
    step as now. When neither list fits, the `FirstOf` returns the failure of the second list, so the step is
    refused and the order stays as it was. The order type is not checked: the rule holds for every timed order.
  - The percentile branch of `effects` (line 1484), which `SetOrderableDoseQuantityPerc` and
    `SetOrderableDoseQuantityNearest` both reach: on a schedule with a time and with a single rate,
    `keepRateElseSmallest` follows the selected dose quantity; otherwise `medianRate` when the order got the preset,
    as now.
- The warning when a rate step changes the dose:
  - `Types.fs`: `OrderScenario.DoseChangedToFitTime: bool` after `NotRecalculated` (line 923), with its `///` line.
    The field is not in the scenario Dto or on the wire: the notice reaches the client as a line of the
    prescription text, and reading the scenario back from the Dto sets the field to false.
  - `OrderContext.fs`: `OrderScenario.doseChangedNotice` after `notRecalculatedNotice` (line 130), in Dutch: "De
    dosis is aangepast zodat de inlooptijd binnen de grenzen blijft: beoordeel de dosis". `setOrderTableFormat`
    (line 167) adds it as a `Warning` when the field is set. `create` (line 102) and `Dto.fromDto` (line 399) set
    the field to false.
  - `processScenarioOrder` (line 1391) sets the field to false on every command on the order, so the next command
    removes the warning.
  - `markDoseChanged before changed` before `refusedAsSent` (line 1876): sets the field and the text on the single
    scenario of the changed context when its dose quantity differs from the one before the change.
    `DecreaseOrderableDoseRateProperty` and `IncreaseOrderableDoseRateProperty` in `evaluateOutcome` (line 1979)
    apply it to the changed context.
  - Every test that builds an `OrderScenario` record gets the field: `OrderPlanTests.fs` (lines 79 and 613) and
    `Tests.fs` (lines 5263 and 5588).
- Tests: `Tests.fs` `RecipeTests` (lines 3439 and 3457) pass `StepRate.Kept`. From the prototype, in
  `DoseQuantityPercTests.fs`: a dose quantity step of +1, +50, +100, -10 and -100 mL after the user set the rate gives
  the expected rate, solved and within the constraints; a raised rate is the smallest rate that fits, 0.1 mL/uur less
  puts the time over its maximum; a move to each percentage after the user set the rate keeps the rate when the time
  fits, else sets the smallest rate that fits. That last test replaces "a move to p% after the user set the rate gives
  the time its constraints back" (`DoseQuantityPercTests.fs:435`), which fails once the rate is kept. A rate step of -1,
  -23 and +22 steps keeps the dose; a rate step of -24 and -30 steps past the time maximum sets the largest dose that
  fits, 1 mL more does not fit 24 uur; a rate step of +23 and +40 steps under the time minimum sets the smallest dose
  that fits, 1 mL less does not fit 20 uur; each solved and within the constraints. Four of these fail without the
  fallback (checked in the prototype): the steps of -24 and -30 are refused, the steps of +23 and +40 leave the time
  under 20 uur. On the timed amfotericine B fixture, from the prototype: a rate step down that keeps the time within its
  constraints keeps the dose; a step down past the time maximum lowers the dose and keeps the orderable quantity, with
  the dose count outside its constraint; a step down that lowers the dose below the dose limit leaves the dose per kg
  per day outside its constraints; a step up where no dose fits is refused. Through the order context: a step down that
  lowers the dose and a step up on the TPN order that raises it each mark the scenario and show the warning, a step that
  keeps the dose does not, and the next command removes the mark. These tests go in a test list of their own, not in the
  list of the TPN percentage, where the prototype has them.

Closes #2402. Refers to #2428, which step 4 closes.

### Step 4: a refused rate step says why (#2428)

A rate step on a timed order with a dose quantity of a single value is refused when no dose fits the time at the
new rate (step 3). A step of the rate stops at the limits of the rate: on the timed amfotericine B fixture, 100000
steps down give 0.1 mL/uur and are not refused, and only steps up that put the time under its minimum are refused
(checked in the prototype). Today that refusal is `Refusal.NotSolved`, and the client
shows the general text "Prescribe Refusal Not solved". This step gives it a reason of its own, built like
`Refusal.NoAdjustedDose`. The name of the case is open for review; `NoDoseFitsTime` is the working name below.

- GenORDER `Types.fs`: `Refusal.NoDoseFitsTime` after `NoAdjustedDose` (line 1035), with its `///` line: the dose
  rate step leaves the time outside its constraints, and no dose quantity fits the time at the new rate; the order
  stays as it was.
- GenORDER `OrderContext.fs`: `refusedRateStep sent outcome` before `refusedAsSent` (line 1876) turns a
  `Refused(_, Refusal.NotSolved)` into `Refused(_, Refusal.NoDoseFitsTime)` when the single scenario of the sent
  context has a time and a dose quantity of a single value. `DecreaseOrderableDoseRateProperty` and
  `IncreaseOrderableDoseRateProperty` in `evaluateOutcome` (lines 1979 and 1984) pipe their outcome through it.
  `ofOutcome` (line 2074) returns the context as it was sent for the new case, as for `NotSolved`.
- Shared `Types.fs`: `OrderContextRefusal.NoDoseFitsTime` after `NoAdjustedDose` (line 1020).
- Server `ServerApi.Services.fs:332`: maps the case.
- Client.Core: `Terms.fs` gets `Prescribe Refusal No dose fits time`, with a row in
  `data/localization/localization.tsv` after line 191 and the same row in the Localization sheet, which the app reads
  (`Terms.fs:3`); without the sheet row the client shows the English text (seen in the app on 2026-12-13). The
  maintainer adds the sheet row. Dutch, translated from the English: "Deze wijziging kan
  niet worden toegepast: bij deze snelheid valt de tijd buiten de grenzen en past er geen dosis. De order blijft
  zoals die was"; English: "This change cannot be applied: at this rate the time falls outside its limits and
  no dose fits. The order stays as it was"; the French, German, Spanish and Italian texts are drafted in the
  prototype, for review. `OrderContextRefusalPolicy.fs` gets the English text of the term next to the one of
  `No adjusted dose` (line 45), maps the case to the term (line 75) and counts it as a refused change in
  `refusesChange` (line 83), so the snackbar shows it and the order stays as it was. `Trail.fs:88` names the case.
- MCP `McpTools.GenOrder.fs:403`: `refusalReason` gets the text "no dose fits the time at the new rate".
- Tests, from the prototype: GenORDER, a rate step up on the timed amfotericine B fixture where no dose fits is
  refused with `NoDoseFitsTime` and the context as sent, and a step that keeps the dose is not refused. The new case
  joins the lists next to `NoAdjustedDose`: the refusal terms and the term of each refusal in
  `OrderContextRefusalPolicyTests.fs` (lines 46 and 165), the refused changes in `OrderContextMachineTests.fs:651`,
  the mapping to the contract in `OrderContextSwitchTests.fs:153`, and the trail names in `TrailTests.fs:592`.

Closes #2428.

### Step 5: a component step keeps the dose share (#2421, the order)

- `OrderAction.doseShare ord`: the dose quantity divided by the orderable quantity, as an exact fraction, when both
  have a single value and the orderable quantity is above 0.
- `Types.fs`: `OrderEffect.SelectDoseShare of share: BigRational` after `RequireWithinConstraints` (step 1), with its
  `///` line. `OrderEffect.apply` (line 807): the effect multiplies the share by the orderable quantity as it is when
  the effect runs, after the step and the solve, and selects the dose quantity with
  `Choice.Nearest(target, NearestSide.Closest)`; it fails with `ValueNotInRange` of the orderable quantity when that
  has no single value. The target is read while the effects run because the effects of a step are made from the
  order before the step, which does not know the new orderable quantity. `setBackNames` and `forConcentration` need
  no case for it.
- In `OrderAction.effects`, before `SetCommand.WithRecipe recipe`: a step of a component orderable quantity on a
  schedule with a time, with more than one component and a dose share, runs the released step, then the percentile
  recipe of the dose quantity, `SelectDoseShare` with the old share, a solve, and `keepRateElseSmallest`; when the
  rate has no single value and the order got the preset, `medianRate` (line 1335).
- Tests from the prototype, in `DoseQuantityPercTests.fs`: a step of gluc 10% at 30%, 50%, 70% and 90% gives a dose
  within half the dose increment of 1 mL of the old share times the new orderable quantity, solved and within the
  constraints; a step of gluc 10% at 50% keeps the rate the user set when the time fits; on a fixture with a dose
  quantity maximum of 800 mL, below the orderable quantity, a component step keeps the exact share; five steps of
  gluc 10% in a row from 70% each stay within half a dose increment of the first share.

The client still locks the composition below 100%; step 7 removes the lock.

### Step 6: a diluent choice and a component selection set the dose and the rate again (#2426)

This is behaviour that #2421 does not describe: with the lock gone, a diluent choice or a component selection below
100% has to keep the dose as well. Its own issue is #2426.

- `Types.fs`:
  - `DoseTarget` (`Quantity of ValueUnit | Share of BigRational`) after `NearestSide` (line 324); the share is the
    dose quantity divided by the orderable quantity.
  - `OrderCommand.SetDoseAndRate of Order * DoseTarget * rate: ValueUnit option` after `SetComponentQuantities`
    (line 341), and `OrderAction.SetDoseAndRate of DoseTarget * rate: ValueUnit option` after
    `SetComponentQuantities` (line 491).
- `OrderProcessor.fs`:
  - The command runner refuses `SetDoseAndRate` as it refuses `SetComponentQuantities` (line 236): the order
    program runs it.
  - `OrderAction.SetComponentQuantities` (line 1583): each quantity is a `FirstOf` of [constrain, solve] and [the
    released component step, the component set back to any positive value, constrain, solve], inside the `Try` it
    has now. After the given quantities, each component without a given quantity gets the median of its range.
  - `OrderAction.SetDoseAndRate` on a composed order with a time: the percentile recipe of the dose quantity, the
    value nearest at or above the dose quantity for `Quantity`, `SelectDoseShare` (step 5) for `Share`, solve, then
    `rateElseSmallest` with the given rate, or `medianRate` without a rate when the order got the preset. On any
    other order it runs no effects.
  - The order program maps the command to the action (line 1780).
- `OrderContext.fs`: `DoseAgain` (`SameQuantity | SameShare`) and `setDoseAndRate logger doseAgain previous ctx`
  before `restoreQuantities` (line 1604). `restoreQuantities` runs `setDoseAndRate` after `setComponentQuantities`
  (line 1578): `SameQuantity` after a diluent choice, `SameShare` after a component selection.
  `setComponentQuantities` leaves out a quantity of a component that the rebuilt order does not have, such as a
  component that was just turned off, so no effect refers to a variable the order does not have. `setDoseAndRate`
  returns the context unchanged when the previous context has not exactly one scenario, when the previous dose
  quantity has no single value, when a `SameShare` finds no dose share, and when the order is refused; the
  component quantities that `setComponentQuantities` set stay in each case. `OrderPlan.evaluateOutcome`
  (`src/Informedica.GenORDER.Lib/OrderPlan.fs:144`) calls `restoreQuantities` too, so an order in an order plan
  gets the dose and the rate again in the same way; it needs no change of its own.
- Tests from the prototype, in `DoseQuantityPercTests.fs`: a diluent choice and a component selection, each at 50%
  with a rate set by the user and at 30%, set the component quantities, the dose, the rate and the time again as
  sent; a quantity a step set outside its constraints is set again; a component without a given quantity gets one
  value, the median of its range; a component the order made again does not have gets no quantity, the others are
  set again, and the log has no NoSuchVariable warning. The test "a quantity the order does not allow leaves its
  component open, the others are set" (`OrderReCalcTests.fs:457`) goes; the quantity a step set outside its
  constraints replaces it; on the fixture with a dose quantity maximum below the orderable quantity, the dose set
  again at the share of another order is within half a dose increment of that share times the orderable quantity.

Closes #2426.

### Step 7: the client no longer locks the composition (#2421, the client)

- `IntakePolicy.isCompositionLocked` (`IntakePolicy.fs:56`) becomes `isDoseBelowTotal`, with its `///` line;
  `IntakePolicyTests.fs` follows the rename.
- `Terms.fs:362`: `Nutrition Composition Locked` becomes `Nutrition Dose Share`; the row in
  `data/localization/localization.tsv` (line 283) becomes "The dose quantity is {0}% of the total." in English, with
  the Dutch, French, German, Spanish and Italian texts from the prototype. The maintainer changes the same row in the
  Localization sheet, which the app reads (`Terms.fs:3`).
- `NutritionSlot.fs`: the component fields (line 1095) and the checkboxes and the diluent choice (line 1118) no
  longer wait while the dose is below 100%. The notice (line 1515) shows the share and the "Set to 100%" action, with
  the comments and names that said "locked" renamed for the dose share.

Closes #2421.

## After the migration

Delete the prototype worktree `GenPRES-2421-tpn-dose-share` and its branch `proto/2421-tpn-dose-share`, with
`PROTOTYPE.md` and the scripts in `proto-scratch/`.
