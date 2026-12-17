# Implementation plan for issues #2368, #1186, #2545 and #2546: the order plan table with a dose that can be stepped and severity marks

2026-12-17. Drafted for review. Function names are from `master` at `090c1efc`. The code was prototyped first in the
worktree `GenPRES-2368-plan-dose-step`, which is based on the same commit. This plan migrates that prototype.

## Problem description

The order plan is the last view before signing, and its table falls short in four ways:

- **#2368.** Only the frequency, the dose rate and the orderable dose quantity can be stepped. `PlanCellPolicy.fieldOf`
  has no field for `Column.Dose`, so the dose, the value prescribers think in, is only text.
- **#1186.** The cells are plain strings, so a value outside the limits of the rules looks like any other value.
- **#2545.** Order values have a decimal point, because `OrderDisplay.Variable.renderValue` and the fields that format
  with `string` do not write Dutch numbers. The weight and the body surface area
  of the patient have the same fault.
- **#2546.** The columns have fixed widths, a long text is cut off, and the values differ in style from cell to cell.

## Requirements

SSRS_GUI_SIGNAL_001 (#1186) and SSRS_GUI_OTHER_001 (#2545). Unknown for #2368 and #2546.

## Approaches considered

For the step of a dose:

1. Add step commands for the item doses to GenORDER, the server and the contract.
2. Step the orderable dose quantity or dose rate, and show the item dose that follows. In the order plan the
   concentration of an item in the orderable does not change, so an item dose is in proportion to the orderable dose.

## Chosen approach

Approach 2. The decisions of the user, from the prototype and the issues:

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
- **Continuous orders** with several items show the values of every item, not only of the first.

**Client code:** `Views/ViewHelpers.fs` holds only functions that need the Fable libraries, such as those that build
or take the props of a component. A function in plain F# goes to Client.Core, in the module where it belongs, with its
tests; `ViewHelpers.fs` keeps at most a function that converts its result to the form a component takes.

The prototype's dose limits column is left out of this plan, so this plan does not cover part 3 of #2061 (the dose
limits). It does not cover part 4 of #2061 (medication info). It does not cover the picks, the recalculation and the
server check of #2060 either.

## Confidence

High: the code is in the prototype, with 1843 passing Client.Core tests, and the user checked most of it in the app.
The changes after the review of 2026-12-17 still need a check in the browser, and the mobile layout was not checked.

## Open points for the user

None. Decided: the value a cell shows takes the colour of its severity, besides the severity mark after it, so step 5
closes #1186. A mark about a value the cell does not show, such as the administration time in the solution cell, gives
the mark but not the colour.

## Steps

Each step is one pull request with its tests, and a step starts after the pull request of the step before it is
merged. The line counts are estimates of the added and changed lines of shipped code under `src/`; deleted lines do not
count against the 200-line limit. `dotnet run servertests` runs in full before each pull request. Every step is checked
in the app, with the mobile layout for steps 2, 4 and 7.

The code comes from the prototype, except the patient line in step 1, which is written and tested in a script first.
The tests of step 3 are not in the prototype either. Code that the prototype puts in `ViewHelpers.fs` but that needs no
Fable library goes to Client.Core, with new tests.

| Step | Content | Lines | Closes |
| --- | --- | --- | --- |
| 1 | Dutch numbers | 60 | #2545 |
| 2 | Layout and style of the table | 110 | |
| 3 | The values a column shows, in Client.Core | 80 | |
| 4 | Severity marks of the values shown | 180 | |
| 5 | Severity marks of the preparation and administration | 100 | #1186 |
| 6 | Step an item dose and the time in the order view | 200 | |
| 7 | Step the dose in the table | 130 | #2368, #2546 |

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

About 180 lines. Addresses #1186.

- Client.Core `PlanCellPolicy.fs`: the union `Marked` with the cases `Shown` and `Item`, and `markedBy`, which gives the
  order variables whose severity marks a cell: the values shown, and the other form of the dose, so a dose above the
  absolute maximum is marked although the cell shows the adjusted dose.
- Client.Core `SeverityReasonPolicy.fs`: `markOfAll` joins the marks of several order variables into one, with the
  highest severity and every reason. The record `Mark`, `markOf` and `reasonText` move there from
  `Views/ViewHelpers.fs`, where `toMark` gives a mark in the form the components take.
- `Views/OrderPlan.fs`: `marked` puts the severity mark after the content of a cell. Its box is always there, because a
  cell that changes its structure is mounted again and loses its popper. The handlers of `PlanCell` use its own
  `isOpen`, so a cell that was mounted again opens again; `onToggle` goes.
- Gap until step 5: the solution cell marks only the dose of the order. A preparation, administration time or dose rate
  outside its limits is not marked in the table, as is the case today.
- Tests: `markedBy` for each column and schedule, and the item names with several items; `reasonText`, `markOf` and
  `markOfAll` in `SeverityReasonPolicyTests.fs`. In the app: step a value until
  its mark appears, let the popper close, and open it again.

### Step 5: the severity marks of the preparation and the administration (client)

About 100 lines. Closes #1186.

- Client.Core `PlanCellPolicy.fs`: `Marked` gains `Time`, `Rate`, `ItemRate`, `Total`, `Quantity` and `Concentration`;
  `componentCautions` names the quantity or the concentration a caution of a component is about; `itemQuantities` gives
  the quantities of the items in the preparation, with their warning; `asCaution` lowers the level of the dose rate of
  a timed order to a caution, as the prescribe view shows it. The solution column of `markedBy` uses these, and marks
  the administration time of a continuous order as well. For a timed or once timed order the dose column of `markedBy`
  also marks the dose rate of each item, as `ItemRate`, with its own level. `isShown` tells whether a mark is about the
  value the cell shows.
- `Views/OrderPlan.fs`: `markedName` translates what a mark is about, with terms that exist already. The text of a cell
  has the colour of the severity of the marks that `isShown` selects.
- Tests: the total, the time and the rate as a caution; a component whose limits show the reason and one whose limits do
  not; the quantity of an item as a warning; the items of the other components of a continuous order; the time of a
  continuous order; the marks that colour the value; the dose rate of an item of a timed and a once timed order.

### Step 6: step an item dose and the administration time in the order view (client)

About 200 lines. Addresses #2368. This step comes before the table, because the dose cell of an order with several
items opens the order view.

- Client.Core `DerivedStepPolicy.fs`, a new file after `IntakePolicy.fs` in the project file: `ofItemDose` and `ofTime`
  give the orderable dose that is stepped, and `valueAt` gives the value that follows, in proportion for an item dose
  and inversely for the time. `textAt` gives the text of that value, with two significant digits and its unit, and
  `stepOf` turns the step function of the orderable dose into one that shows that text, in the opposite direction for
  the time.
- Client.Core `PlanContextPolicy.fs`: `stepsDerived`, true only for an order in the plan that is not locked.
- `Views/ViewHelpers.fs`: `derivedMode` only puts `stepOf` in the mode of the quantity field and, for the time, changes
  the sides of the buttons; it stays there because it takes and returns the mode of that component.
- `Views/Order.fs`: `doseQuantityStepper`, `doseRateStepper` and `selectOrStep`, used by the item dose fields and the
  time field. On the workbench the fields keep their select. The item dose and item quantity fields show two
  significant digits, as the time field does, so the value on a step button is the value the field shows after the
  answer of the server. The product strength of an item is a value of the product and shows with all its decimals. A
  field that can be picked keeps values with the same text, so that each value can be picked; a field that cannot open
  shows such values once.
- Client.Core `PlanCellPolicy.fs`: `textOf` shows the item values of the quantity and the dose column with two
  significant digits too, so the order plan and the order view show the same number.
- A step that the server cannot make is handled as a step of the orderable dose is today, because the same command is
  sent.
- Tests: `DerivedStepPolicyTests.fs`, the field and the value of the orderable dose per schedule, the value that follows
  and its text, the two digits of the time, the step function for an item dose and for the time, an unsolved component
  quantity and a dose with several values; `stepsDerived` for each editing; in `PlanCellPolicyTests.fs` the two digits
  of an item value, and all decimals of an orderable value with an increment and three digits without one. In the app:
  the values on the step buttons are the values the server answers with.

### Step 7: step the dose in the table (client)

About 130 lines; about 40 more lines only move. Closes #2368, and #2546 with the calculation icon.

- Client.Core `PlanCellPolicy.fs`: the union `DoseCell` (`Text`, `Step`, `OpenOrder`) and `doseCell`.
- `Views/OrderPlan.fs`: `cellMode` and `quantityField` are taken out of `cellField`, which stays and calls both, so
  that `doseField` can use them too. `poppingCell`, `doseField` and `doseCell` are new. An order
  with several items shows the calculation icon in its dose cell, and the icon of the medication name goes.
- Tests: `doseCell` for each schedule, without an adjusted dose, with several items, without items, for an unsolved and
  for a locked order.

After step 7 the prototype worktree and its branch are removed, when the user agrees.
