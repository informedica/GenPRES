# Implementation plan for issues #2421, #2402 and #2426: keep the TPN dose share on a composition change, and a rate rule for a step of a timed order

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

**#2421.** While the dose quantity of a TPN order is less than its orderable quantity, the client locks the
composition (`IntakePolicy.isCompositionLocked`, `src/Informedica.GenPRES.Client.Core/Policies/IntakePolicy.fs:56`;
`NutritionSlot.fs:1079`), because `Recipe.componentOrderableQuantityStep` (`OrderProcessor.fs:1126`) cannot keep a
partial dose: with more than one component it sets the dose count to 1, the dose quantity back to its minimum and
increment, and keeps the rate. The dose then becomes the whole orderable quantity at the rate of the partial dose,
and the step is refused or the dose silently goes to 100%. The issue gives the measurements.

Both issues have the same cause: a step that keeps the rate.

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

Approach 4 for the component step, and for both steps one rate rule. Decided by the maintainer during the prototype
(2026-12-13):

- **Rate rule.** A step or a change of the dose share keeps the rate while the time stays within its constraints.
  When the time leaves its constraints, the rate goes to the smallest rate that fits, so the time ends just under
  its maximum. When the time came out past its maximum, this raises the rate by the least amount that fits; when
  the time came out under its minimum, it lowers the rate to the longest time, not only as far as the time minimum
  needs (confirmed after the app check). There is no margin before the next administration.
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

The app check found two points, both changed in the prototype since:

- When a component was turned off, setting the quantities again still set the old quantity of the removed
  component, and the log warned "Try kept the order, the effects failed: NoSuchVariable" for it. Setting the
  quantities again now leaves out the components that the order does not have; checked in the app at 16:13
  (CaCl2 3,3% turned off, no NoSuchVariable warning).
- Setting the dose share set the median rate on an order that got the preset and did not keep a rate the
  prescriber set. It now follows the rate rule; in the app, "Set to 70%" took 11 to 4.1 mL/uur at 23.5 uur.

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
  set-backs inside a `FirstOf`. The prototype tests these effects only through the recipes of steps 2 to 4, so these
  tests are new.

### Step 2: the rate rule for a dose quantity step (#2402)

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
  - The percentile branch of `effects` (line 1484), which `SetOrderableDoseQuantityPerc` and
    `SetOrderableDoseQuantityNearest` both reach: on a schedule with a time and with a single rate,
    `keepRateElseSmallest` follows the selected dose quantity; otherwise `medianRate` when the order got the preset,
    as now.
- Tests: `Tests.fs` `RecipeTests` (lines 3439 and 3457) pass `StepRate.Kept`. From the prototype, in
  `DoseQuantityPercTests.fs`: a dose quantity step of +1, +50, +100, -10 and -100 mL after the user set the rate
  gives the expected rate, solved and within the constraints; a raised rate is the smallest rate that fits, 0.1
  mL/uur less puts the time over its maximum; a move to each percentage after the user set the rate keeps the rate
  when the time fits, else sets the smallest rate that fits. That last test replaces "a move to p% after the user
  set the rate gives the time its constraints back" (`DoseQuantityPercTests.fs:435`), which fails once the rate is
  kept.

Closes #2402.

### Step 3: a component step keeps the dose share (#2421, the order)

- `OrderAction.doseShare ord`: the dose quantity as a whole percentage of the orderable quantity, when both have a
  single value and the orderable quantity is above 0.
- In `OrderAction.effects`, before `SetCommand.WithRecipe recipe`: a step of a component orderable quantity on a
  schedule with a time, with more than one component and a dose share, runs the released step, then the percentile
  recipe of the dose quantity with the percentile of the old share, then `keepRateElseSmallest`; when the rate has no
  single value and the order got the preset, `medianRate` (line 1335).
- Tests from the prototype, in `DoseQuantityPercTests.fs`: a step of gluc 10% at 30%, 50%, 70% and 90% keeps the
  dose at that share of the orderable quantity, solved and within the constraints; a step of gluc 10% at 50% keeps
  the rate the user set when the time fits.

The client still locks the composition below 100%; step 5 removes the lock.

### Step 4: a diluent choice and a component selection set the dose and the rate again (#2426)

This is behaviour that #2421 does not describe: with the lock gone, a diluent choice or a component selection below
100% has to keep the dose as well. Its own issue is #2426.

- `Types.fs`:
  - `DoseTarget` (`Quantity of ValueUnit | Share of perc: int`) after `NearestSide` (line 324).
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
    value nearest at or above the dose quantity for `Quantity`, the percentile for `Share`, solve, then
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
  constraints replaces it.

Closes #2426.

### Step 5: the client no longer locks the composition (#2421, the client)

- `IntakePolicy.isCompositionLocked` (`IntakePolicy.fs:56`) becomes `isDoseBelowTotal`, with its `///` line;
  `IntakePolicyTests.fs` follows the rename.
- `Terms.fs:362`: `Nutrition Composition Locked` becomes `Nutrition Dose Share`; the row in
  `data/localization/localization.tsv` (line 283) becomes "The dose quantity is {0}% of the total." in English, with
  the Dutch, French, German, Spanish and Italian texts from the prototype.
- `NutritionSlot.fs`: the component fields (line 1095) and the checkboxes and the diluent choice (line 1118) no
  longer wait while the dose is below 100%. The notice (line 1515) shows the share and the "Set to 100%" action, with
  the comments and names that said "locked" renamed for the dose share.

Closes #2421.

## After the migration

Delete the prototype worktree `GenPRES-2421-tpn-dose-share` and its branch `proto/2421-tpn-dose-share`, with
`PROTOTYPE.md` and the scripts in `proto-scratch/`.
