# Implementation plan for issues #2571, #2567 and #2458: solve the preparation before the order plan

2026-12-17. Drafted for review. Function names are from `master` at `734f17ea`. The code was prototyped first in the
worktree `GenPRES-2571-solved-preparation`, which is based on the same commit. This implementation plan migrates that
prototype.

## Problem description

Three issues have one cause: an order is used while its preparation still has a choice of values.

- **#2571.** The median dose rate of a timed order is refused while the preparation is open, because the rates of the
  possible preparations can lie in separate ranges and the median falls between them.
- **#2567.** An order can enter the order plan with an open preparation. The order plan cannot change the preparation,
  so the rate of a continuous order cannot be stepped there.
- **#2458.** A parenteral nutrition order with two components opens with several values for each component quantity,
  while an order with three or more components opens solved.

## Requirements

Unknown for all three issues.

## Approaches considered

For the dose rate of #2571, the options of the issue:

1. The median rate command does nothing while the preparation is open.
2. The median is taken from the rates of the complete orders, per concentration.
3. The client offers no rate choice until the preparation is chosen.

For #2458:

1. Preset only parenteral nutrition orders with two components.
2. Preset every order with two or more components, each with one concentration.

## Chosen approach

Option 3 for #2571 and option 2 for #2458. The decisions are the user's, from the prototype:

- **The order plan cannot change the preparation.** This is so today and needs no code.
- **Only an order with a solved preparation enters the order plan.** The preparation is solved when the concentration
  of every item in its component and the orderable quantity of every component have a single value. Additional items,
  such as excipients, are left out, because the order view offers no choice for them. A component quantity without
  values and without a maximum counts as solved, as a continuous order has before its run time is set.
- **The median preset applies to every order with two or more components, each with one concentration**, on every
  schedule. The rate is preset only when it waits for the dose quantity, as on a timed and a once timed order.
- **The median preset comes before the norm dose.** A norm dose that cannot be set leaves the order as the preset left
  it.
- **The dose rate is fixed while the preparation is open**, in the order view, on the nutrition page and on the order
  plan. So are the item dose and the time that follow from the rate.
- **A notice tells the prescriber to choose the preparation**, once the dose quantity has a single value. Before that,
  choosing the dose can solve the preparation. The scenario card, the order view and the nutrition slot show it.
- **The advice on the emergency list shows the limits of the time and the rate**, not the single values of the preset.

Not in this implementation plan: the guard in GenORDER on the minimum, median and maximum rate commands. That
guard is #2588.

## Confidence

High: the code is in the prototype, with 1954 passing GenORDER tests and 1995 passing Client.Core tests. A script
played the commands the order plan offers on the orders of 45 scenarios, without a refused command. The preparation
changed in one way only: the concentration of an additional item with two values became a range, which follows from
leaving additional items out. The median preset changes how many orders open, so step 1 needs the widest check in the
app.

## Open points for the user

When the solve for the limits of the time and the rate fails (step 1), what must the advice show? Proposed: the time and
the rate of the order.

Decided on 2026-12-17: the advice on the emergency list still shows the limits of the time and the rate, and the
nutrition slot shows the notice too. Neither is in the prototype.

## Steps

Each step is one pull request with its tests, and a step starts after the pull request of the step before it is
merged. The line counts are the added and changed lines of shipped code under `src/`: those of the prototype, plus an
estimate for the two parts that are not in it. The code is ported by hand, edit by edit. `dotnet run servertests` runs
in full before each pull request, and every step is checked in the app.

| Step | Content | Lines | Closes |
| --- | --- | --- | --- |
| 1 | Median preset from two components, before the norm dose | 70 | #2458 |
| 2 | Choose the preparation before the rate and before prescribing | 150 | #2571 |
| 3 | List rows with an open preparation cannot be checked | 50 | #2567 |

Step 1 comes first, because it solves the preparation of many orders that step 2 would otherwise stop.

### Step 1: the median preset from two components (GenORDER)

About 70 lines. Closes #2458.

- `OrderProcessor.fs`, module `OrderAction`: `minPresetComponents` goes from 3 to 2, and `getsPreset` no longer asks
  for a rate that waits.
- `gotRatePreset` is new: the order got the preset and its rate waits. It replaces `gotPreset` wherever that decides
  about the median rate: the percentile, the step of the dose share, the rate selection of a recalculation and
  `SetDoseAndRate`. `presetEffects` sets the median rate only when the rate waits. The reset still uses `gotPreset`.
- `OrderAction.CalcConstraints`: `presetEffects` runs before the norm dose, and the norm dose runs under
  `KeepOrderOnFailure`. Today its failure fails the whole calculation.
- `Types.fs`: the comment of `CalcConstraints`.
- `StandardOrder.fs`: `withTimeAndRate` prints the limits of the time and the rate at the dose of the order. It sets the
  rate and time variables of the order back to their calculated constraints, solves for min and max, and prints the
  result. The order itself is not changed. The calculated constraints alone are not enough: they cover every dose the
  rules allow, so their rate range is wider than the range at this dose. A trial on the once timed fixture gave the
  text of today. For a solve that fails, see the open point. The solve needs a logger,
  so `withTimeAndRate`, `advice` and the functions that call them take one. This part is not in the prototype, so it is
  written and tested in a script first.
- `docs/domain/order-variables-and-equations.md`: the programs of `CalcConstraints` and `Reset` in section 5.3 do not
  name the preset. Add it, with the new order of preset and norm dose. This is not in the prototype.
- Visible change: more orders open with single values, also on the emergency list and the continuous medication list.
  The prescriber can still choose other values in the order view. The advice on the emergency list does not change.
- Tests, in the GenORDER test project:
  - An order with two components, each with one concentration, is solved after `CalcMinMax`, with its component
    quantities, dose quantity and rate written out: discontinuous, timed and once timed. The prototype has no test for
    an order given once, so that one is new.
  - The preset of an order whose rate does not wait sets no rate. An order with one component, and an order with a
    component in two concentrations, get no preset.
  - A continuous order with a norm rate is solved at the volume of the preset; this fails with the old order of preset
    and norm dose. With a norm rate that fits no complete order, the calculation succeeds and every volume is left.
  - A continuous order with two components, each with one concentration, gets the preset, and its rate does not
    wait. For this order, each of the four places where `gotRatePreset` replaces `gotPreset` sets no median rate: a
    percentile, a step of a component quantity, a recalculation of the item rate and `SetDoseAndRate`. The
    recalculation offers the rate list without a selected rate. These tests are new; the prototype has none. The
    existing test that a recalculation of the item rate of tpn sets the median rate stays as it is.
  - Tests about value lists and waiting rates move to new fixtures with a component in two strengths
    (`amfoTwoStrengths`, `amfoTwoStrengthsTimed`, `amfoTwoStrengthsTimedOneHour`,
    `kaliumchlorideTwoStrengthsOnceTimedText`, `tranexaminezuurTwoStrengthsText`), because the old fixtures now get the
    preset.
  - `StandardOrderTests.fs`: the advice of a once timed order with the preset keeps the text the tests expect today,
    "in 60 - 120 min, 16 - 32 mL/uur". The prototype changed these tests to the preset values; those changes are not
    migrated.
  - `GoldenOrders.fs` and `TotalsGolden.fs` record the new output of the `amfo` scenario. `TotalsGolden.fs` also
    records new totals over all the recorded scenarios, in `together`, because they include `amfo`. These are
    records, not proof; review the changed values by hand.
- In the app: a parenteral nutrition order with two components opens solved, as one with more components does; a
  medication with one diluent opens solved for each schedule; a reset gives the preset again.

### Step 2: choose the preparation before the rate and before prescribing (client)

About 150 lines. Closes #2571. The fixed rate, the stopped prescribe and the notice are one step, so that the order
never stops the prescriber without a reason.

- Client.Core `OrderDisplay.fs`: `isPreparationSolved`. `isOpen` moves from inside `isSolved` to the module
  `OrderVariable`, so that both use it.
- Client.Core `QuantityModePolicy.fs`: `canChoose` is false for the dose rate while the preparation is not solved, and
  `decideFor` gives `Fixed` for a field that cannot be chosen.
- Client.Core `FieldOpenPolicy.fs`: `rateField` gives the rate texts to choose from, or the texts that are only shown
  while the rate cannot be chosen. `Views/Order.fs` and `Views/NutritionSlot.fs` render its answer, so the list and the
  recalculation of the rate are closed as well. The prototype does not have the read-only rate. The item dose and the
  time can still be chosen from their lists.
- Client.Core `OrderDisplay.fs`: `fixedTexts` takes the texts that a read-only field shows out of `Views/Order.fs`, so
  that `rateField` shows a read-only rate the same way.
- Client.Core `CompletedOrderPolicy.fs`: `isSolved` also asks for a solved preparation, so a nutrition slot with an
  open preparation is not completed and cannot be prescribed.
- Client.Core `Lanes.fs`: `preparationSolved` for an order context, and `workbenchToPrescribe`, which gives the order
  and its linked orders when all of them can be prescribed. `LanesMsg.Prescribe` uses it and sends nothing otherwise.
- Client.Core `Client.fs`: `workbenchPrescribable` takes the order id and uses `workbenchToPrescribe`, so the button
  and the message follow one rule. `IOrderContext.Prescribable` in `AppEnv.fs`, `App.fs`, `Views/Prescribe.fs` and the
  tests in `ClientTests.fs` change with it.
- The notice: the case ``Prescribe Notice Choose preparation`` in `Terms.fs`, its English text in
  `ScenarioNoticePolicy.english`, its row in `data/localization/localization.tsv`, and
  `ScenarioNoticePolicy.preparationNotice`. `Views/Prescribe.fs` shows it on the scenario card above the buttons, and
  `Views/Order.fs` below the heading of the preparation. `Views/NutritionSlot.fs` shows it in `scenarioNotice`, when the
  order is not locked and there is a single scenario; this part is not in the prototype. The translations need
  review, and the row in the Localization sheet is the maintainer's.
- Client.Core `SectionFoldPolicy.fs`: `preparationOpens` also opens the preparation when the notice shows, so the
  fields to choose from are visible.
- While the rate is fixed, the item dose and the time that follow from the rate cannot be stepped either, in the order
  view and on the order plan, because `DerivedStepPolicy.create` asks `decideFor` for the dose rate.
- An order with an open preparation that is in the order plan already keeps its place, with a fixed rate, item dose
  and time. It has to be removed and prescribed again to change them.
- Gap until step 3: an order from the emergency list or the continuous medication list can still enter the order plan
  with an open preparation, as today.
- Tests, in the Client.Core test project:
  - `OrderDisplayTests.fs`: `isPreparationSolved` for a second item with several concentrations, an additional item, a
    second component quantity with several values, and a component quantity without values, with and without a maximum.
  - `QuantityModePolicyTests.fs`: a rate range is `Fixed` with an open preparation and `Navigable` with a solved one; a
    component quantity with several values stays `Selectable`.
    `canChoose` is false for the rate with an open preparation and true with a solved one, and true for a component
    quantity. `OrderDisplayTests.fs`: `fixedTexts` shows several values as one range when none is selected.
    `FieldOpenPolicyTests.fs`: `rateField` lists the rates with a solved preparation and shows them as one range with
    an open one.
  - `DerivedStepPolicyTests.fs`: with a single rate and an item in several concentrations, the item dose of a
    continuous order and the time of a timed order are not stepped. These tests are new; the prototype has none.
  - `LanesTests.fs`: the prescribe adds an order and its linked order when both are solved, and sends nothing when
    either is not. `CompletedOrderPolicyTests.fs`: several concentrations are not completed.
  - `ScenarioNoticePolicyTests.fs`: the notice, and no notice with several dose quantities or a solved preparation.
    `SectionFoldPolicyTests.fs`: the preparation opens.
  - `OrderFixtures.fs` gets the shared variables, which move from `OrderDisplayTests.fs`, and the preparation fixtures.
    The items in `PlanCellPolicyTests.fs` get a single concentration in their component.
  - `dotnet fsi scripts/CheckLocalization.fsx`.
- In the app: the timed order of #2571, where the rate cannot be chosen until the volume is; an order with an excipient
  in two concentrations, which can be prescribed; an order with an open preparation in the order view and on the order
  plan, where the rate, the item dose and the time cannot be stepped; an order with a linked order; a nutrition slot
  with an open preparation, with its notice; an order with several dose quantities and an open preparation, which
  cannot be prescribed and shows no notice until the dose is chosen; the mobile layout of the notice.

### Step 3: list rows with an open preparation cannot be checked (client)

About 50 lines. Closes #2567.

- Client.Core `Lanes.fs`: `LanesMsg.PrescribeContexts` adds only the contexts with a solved preparation, and sends
  nothing when there is none.
- Client.Core `Client.fs`: `uncheckableRows`, and from it `emergencyListUncheckable` and `continuousListUncheckable`. A
  calculated row without an order context can still be checked, as today.
- `AppEnv.fs` and `App.fs`: `EmergencyListUncheckable` and `ContinuousListUncheckable`.
- `Components/ResponsiveTable.fs`: the property `uncheckableRows` disables the checkbox of those rows, in the table and
  on the cards, and checking all rows leaves them out. `EmergencyList.fs` and `ContinuousMeds.fs` pass their rows;
  `OrderPlan.fs` passes none.
- A row that cannot be checked can still be clicked. That opens the order on the workbench, where the preparation can
  be chosen.
- Tests: `ClientTests.fs`, the rows of both lists that cannot be checked, with a calculated row and without rows;
  `LanesTests.fs`, a prescribe from a list adds only the solved order and sends nothing without one.
- In the app: on both lists, the disabled checkbox, checking all rows, and the row click; the order plan table as
  before. Then the continuous order of #2567: it enters the order plan only after its volume is chosen, and its rate
  can be stepped there.

After step 3 the prototype worktree and its branch are removed, when the user agrees.
