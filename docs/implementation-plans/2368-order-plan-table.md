# Implementation plan for issues #2368, #1186, #2061, #2545 and #2546: the order plan table with a dose that can be stepped, severity marks and dose limits

2026-12-17. Drafted for review. Function names are from `master` at `090c1efc`. The code was prototyped first in the
worktree `GenPRES-2368-plan-dose-step`, which is based on the same commit. This plan migrates that prototype.

## Problem description

The order plan is the last view before signing, and its table falls short in five ways:

- **#2368.** Only the frequency, the dose rate and the orderable dose quantity can be stepped. `PlanCellPolicy.fieldOf`
  has no field for `Column.Dose`, so the dose, the value prescribers think in, is only text.
- **#1186.** The cells are plain strings, so a value outside the limits of the rules looks like any other value.
- **#2061, part 3.** The table does not show the dose limits.
- **#2545.** Order values have a decimal point, because `OrderDisplay.Variable.renderValue` and the fields that format
  with `string` do not write Dutch numbers. The weight and the body surface area
  of the patient have the same fault.
- **#2546.** The columns have fixed widths, a long text is cut off, and the values differ in style from cell to cell.

## Requirements

SSRS_GUI_SIGNAL_001 (#1186, #2061) and SSRS_GUI_OTHER_001 (#2545). Unknown for #2368 and #2546.

## Approaches considered

For the step of a dose:

1. Add step commands for the item doses to GenORDER, the server and the contract.
2. Step the orderable dose quantity or dose rate, and show the item dose that follows. In the order plan the
   concentration of an item in the orderable does not change, so an item dose is in proportion to the orderable dose.

For the dose limits:

1. Read the limits from the prescription text of the scenario, as the prototype does.
2. Let the server send the text of the limits with the order variable, as #2061 decides.

## Chosen approach

Approach 2 for both. The decisions of the user, from the prototype and the issues:

- **One dosed item:** the dose cell steps the value shown: the adjusted dose, or the dose itself without an adjusted
  dose. **Several dosed items:** the dose cell opens the order view, where the user steps the dose of one item.
- **The administration time** of a timed order can be stepped in the order view opened from the plan, through the dose
  rate.
- **The preparation and the product never change** by such a step when the orderable has several components. No change
  of GenORDER, the server or the contract is needed for the steps.
- **Large steps** of an item dose and of the administration time show arrows without an amount.
- **Severity marks:** the frequency, quantity, solution and dose cells show the severity mark of the order view, with
  the crossed limit in the tooltip. The dose cell also checks the absolute dose. The solution cell also checks the
  preparation, the administration time and the dose rate of a timed order.
- **The dose limits** have a column of their own, without parentheses. The limits of the adjusted dose leave out the
  absolute maximum. The limits of several items are joined when all have the same unit; otherwise each is on its own
  line after the name of its item.
- **Continuous orders** with several items show the values of every item, not only of the first.

This plan does not cover part 4 of #2061 (medication info). It does not cover the picks, the recalculation and the
server check of #2060 either.

## Confidence

High for steps 1 to 7: the code is in the prototype, with 1843 passing Client.Core tests, and the user checked most of
it in the app. The changes after the review of 2026-12-17 still need a check in the browser, and the mobile layout was
not checked. Medium for step 8, because the server field is not prototyped.

## Open points for the user

1. **Which text do limits with a single bound get (step 8)?** The prescription text shows a range only when the rule has
   both a minimum and a maximum. A rule with only a maximum per kg shows no limit per kg there, only the absolute
   maximum when there is one. Proposal: the text of an order variable is its range, or `max. …` when it has only a
   maximum. The column then also shows a maximum per kg that the prescription text leaves out, so the two can differ.
   The alternative is to show exactly what the prescription text shows.
2. **Does an icon close #1186 (step 5)?** The issue asks that the value itself takes the colour of the severity. The
   prototype shows the severity mark after the value, and leaves the colour of the value as it is.

## Steps

Each step is one pull request with its tests, and a step starts after the pull request of the step before it is
merged. The line counts are estimates of the added and changed lines of shipped code under `src/`; deleted lines do not
count against the 200-line limit. `dotnet run servertests` runs in full before each pull request. Every step is checked
in the app, with the mobile layout for steps 2, 4, 7 and 8.

The code comes from the prototype, except two parts that are written and tested in a script first: the patient line in
step 1, and the GenORDER and Client.Core code of step 8. The tests of step 3 are not in the prototype either.

| Step | Content | Lines | Closes |
| --- | --- | --- | --- |
| 1 | Dutch numbers | 60 | #2545 |
| 2 | Layout and style of the table | 110 | |
| 3 | The values a column shows, in Client.Core | 80 | |
| 4 | Severity marks of the values shown | 120 | |
| 5 | Severity marks of the preparation and administration | 100 | #1186 |
| 6 | Step an item dose and the time in the order view | 200 | |
| 7 | Step the dose in the table | 130 | #2368, #2546 |
| 8 | The dose limits column | 130 | |

### Step 1: Dutch numbers (client)

About 60 lines. Closes #2545.

- Client.Core `OrderDisplay.fs`: `Variable.renderValue` formats with
  `Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision`, through one local function for all its cases.
- Client.Core `PatientText.fs`: `weightText` and `estimateText` format a Dutch number, and `toString` does so for the
  body surface area, with all its decimals as today. `SigningPolicy` and `PatientReadinessPolicy` use `weightText` and
  follow. `estimateText` also formats the estimated height; a height is a whole number of cm, so its text does not
  change. This part is not in the prototype.
- Client `ViewHelpers.fs`: `exactNumber`, a Dutch number with all decimals. It replaces the format `string` in
  `ViewHelpers.fs`, `Order.fs`, `NutritionSlot.fs` and `OrderPlan.fs`.
- Tests: `OrderDisplayTests.fs`, a single value and a range with a decimal comma; the tests that expect a decimal
  point in a weight (`PatientTextTests.fs`, `SigningPolicyTests.fs`) or in the body surface area (`PatientTextTests.fs`)
  expect a comma.

### Step 2: the layout and the style of the table (client)

About 110 lines. Addresses #2546.

- `Components/ResponsiveTable.fs`: the property `growRows`. The row height function is one function at module level,
  because the grid calculates all row heights again when it gets another function. `EmergencyList.fs` and
  `ContinuousMeds.fs` pass `false` and look as before.
- `Views/OrderPlan.fs`: the columns share the width with `flex` and `minWidth`; a medication name breaks when it is
  wider than its column; the route has a smaller font; `valueWeight` is the weight of the name and of every value; the
  style of `PlanCell`.
- `Components/ValueChip.fs`: slightly rounded corners.
- The calculation icon of the medication name stays until step 7, because the dose cannot be stepped before that step.
- Tests: none, because this step changes only views. Check the order plan, the emergency list, the continuous
  medication list and the nutrition page in the app.

### Step 3: the values a column shows, in Client.Core (client)

About 80 lines, and about 70 deleted. Addresses #1186 and #2368.

- Client.Core `PlanCellPolicy.fs`: `dosedItems`, `itemDoses` (the adjusted and the absolute dose by schedule),
  `shownDose`, `shownIn` (the order variables a column shows) and `textOf`. `fieldOf` takes its order variable from
  `shownIn`.
- `Views/OrderPlan.fs`: the rows take their texts from `textOf`, and the choice by schedule goes from the view.
- Visible change: a continuous order shows the quantity and the dose of every dosed item.
- Tests: `PlanCellPolicyTests.fs`, the values of `shownIn` and the text of `textOf` for each column and schedule, with
  one and with several items, and without an adjusted dose. The expected values and texts are written out. The prototype
  has only one test of `shownIn`, for a continuous order with several items, so the others are new.
  The present tests of `fieldOf` and `stepable` pass unchanged.

### Step 4: the severity marks of the values shown (client)

About 120 lines. Addresses #1186.

- Client.Core `PlanCellPolicy.fs`: the union `Marked` with the cases `Shown` and `Item`, and `markedBy`, which gives the
  order variables whose severity marks a cell: the values shown, and the other form of the dose, so a dose above the
  absolute maximum is marked although the cell shows the adjusted dose.
- `Views/ViewHelpers.fs`: `markOfAll` joins several marks into one, with the highest severity and every reason.
- `Views/OrderPlan.fs`: `marked` puts the severity mark after the content of a cell. Its box is always there, because a
  cell that changes its structure is mounted again and loses its popper. The handlers of `PlanCell` use its own
  `isOpen`, so a cell that was mounted again opens again; `onToggle` goes.
- Gap until step 5: the solution cell marks only the dose quantity. A preparation, administration time or dose rate
  outside its limits is not marked in the table, as is the case today.
- Tests: `markedBy` for each column and schedule, and the item names with several items. In the app: step a value until
  its mark appears, let the popper close, and open it again.

### Step 5: the severity marks of the preparation and the administration (client)

About 100 lines. Closes #1186, subject to open point 2.

- Client.Core `PlanCellPolicy.fs`: `Marked` gains `Time`, `Rate`, `Total`, `Quantity` and `Concentration`;
  `componentCautions` names the quantity or the concentration a caution of a component is about; `itemQuantities` gives
  the quantities of the items in the preparation, with their warning; `asCaution` lowers the level of the dose rate of
  a timed order to a caution, as the prescribe view shows it. The solution column of `markedBy` uses these.
- `Views/OrderPlan.fs`: `markedName` translates what a mark is about, with terms that exist already.
- Tests: the total, the time and the rate as a caution; a component whose limits show the reason and one whose limits do
  not; the quantity of an item as a warning; the items of the other components of a continuous order.

### Step 6: step an item dose and the administration time in the order view (client)

About 200 lines. Addresses #2368. This step comes before the table, because the dose cell of an order with several
items opens the order view.

- Client.Core `DerivedStepPolicy.fs`, a new file after `IntakePolicy.fs` in the project file: `ofItemDose` and `ofTime`
  give the orderable dose that is stepped, and `valueAt` gives the value that follows, in proportion for an item dose
  and inversely for the time.
- Client.Core `PlanContextPolicy.fs`: `stepsDerived`, true only for an order in the plan that is not locked.
- `Views/ViewHelpers.fs`: `derivedMode` shows the value that follows on the step buttons. For the time the buttons
  change sides.
- `Views/Order.fs`: `doseQuantityStepper`, `doseRateStepper` and `selectOrStep`, used by the item dose fields and the
  time field. On the workbench the fields stay as they are.
- A step that the server cannot make is handled as a step of the orderable dose is today, because the same command is
  sent.
- Tests: `DerivedStepPolicyTests.fs`, the field per schedule, the value that follows, a rate of zero, an unsolved order
  and a dose with several values; `stepsDerived` for each editing. In the app: the values on the step buttons are the
  values the server answers with.

### Step 7: step the dose in the table (client)

About 130 lines; about 40 more lines only move. Closes #2368, and #2546 with the calculation icon.

- Client.Core `PlanCellPolicy.fs`: the union `DoseCell` (`Text`, `Step`, `OpenOrder`) and `doseCell`.
- `Views/OrderPlan.fs`: `cellMode` and `quantityField` are taken out of `cellField`, which stays and calls both, so
  that `doseField` can use them too. `poppingCell`, `doseField` and `doseCell` are new. An order
  with several items shows the calculation icon in its dose cell, and the icon of the medication name goes.
- Tests: `doseCell` for each schedule, without an adjusted dose, with several items, without items, for an unsolved and
  for a locked order.

### Step 8: the dose limits column (genorder, api, server, client)

About 130 lines. Completes part 3 of #2061; the issue stays open for part 4. Needs the answer to open point 1.

- GenORDER `OrderVariable.fs`: `Dto` gains the text of the limits. `Orderable.Dose.Dto.toDto` (`Order.fs`) fills it for
  the variables of a dose, next to their `Level`, with `Constraints.toMinMaxString`, which the prescription text uses
  too. The text of a dose quantity ends with `/dosis`. `fromDto` does not read the text, as it does not read `Level`.
  The text is empty without limits, and for an order variable that is not a dose.
- Contract: `OrderVariable` in `Types.fs` and its `create` in `Models.fs` gain the text. Server
  `ServerApi.Mappers.Order.fs`: `mapToOrderVariable` maps it; `mapFromOrderVariable` leaves it out, as it leaves out
  `LargeIncr`.
- The stored order plan holds the text, as it holds `Level`. The fixture `order_plan_v1.json` changes in place and the
  JSON version stays 1. The digest for signing covers the text too; it is made again from the order each time, so equal
  orders still give equal digests.
- Client.Core `OrderDisplay.fs`: `splitUnit` and `joinByUnit`, taken from `renderValues`. Client.Core
  `PlanCellPolicy.fs`: `doseLimits` takes for each dosed item the first text that is not empty: of the adjusted dose, of
  the dose itself, and for a dose per time then of the dose quantity. An order without dosed items uses the dose of its
  only component when that has limits, otherwise the dose of the orderable, as the prescription text does.
  The text parsing of the prototype (`adjustedLimits`, `limitsOf`) is not migrated.
- `Views/OrderPlan.fs`: the column, in dark grey. `Terms.fs`: ``Order Plan Dose Limits``, with its row in
  `data/localization/localization.tsv`. The maintainer adds that row to the live Localization sheet; until then the
  header is the English fallback.
- Tests: GenORDER, for each schedule a written-out text on the dose variable that has the limits; an adjusted dose with
  an absolute maximum, whose text leaves out that maximum; a norm dose as a single value; an empty text without limits.
  Server, the text reaches the contract. Client.Core, `doseLimits` with one item, with
  several items in one unit and in two units, with an item without limits, with only an absolute maximum, with a limit
  per dose and without items. The tests that build an `OrderVariable` gain the field.

After step 8 the prototype worktree and its branch are removed, when the user agrees.
