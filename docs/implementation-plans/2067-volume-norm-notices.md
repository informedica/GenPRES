# Implementation plan for issue #2067: the totals view names a volume outside the norm and offers a correction

2026-12-01. Drafted for review. Line numbers are from `master` at `da21e03c`, where step 1 is merged (#2188). This
implementation plan migrates the prototype in the worktree `GenPRES-2067-tpn-remaining-volume`, branch
`proto/2067-tpn-remaining-volume`, which is not committed.

## Problem description

The volume of a parenteral nutrition order is set from its dose rules, independent of the other fluids in the
order plan. The prescriber works out by hand how much volume the parenteral nutrition has to bring to meet the volume
norm of the patient. The totals view shows afterwards whether the volume total is below or above the norm, with a
colour and an arrow in the volume row, but it does not say how much volume is missing and it offers no way to
correct the order.

Before the first order the totals view shows no rows at all, because a total is calculated only from orders
(`Totals.calc`, `src/Informedica.GenORDER.Lib/Totals.fs:142`). So the prescriber does not see the norms of the
patient until an order is there.

## Approaches considered

For the place of the remaining volume:

1. In the summary of the parenteral nutrition slot, beside the dose per kg. Tried first in the prototype and dropped
   by the maintainer.
2. As a notice in the totals view, above the rows. The totals view already shows a notice for the totals with a
   custom norm (`src/Informedica.GenPRES.Client/Views/Totals.fs:617`).

For the way the remaining volume reaches the client:

- i. A field `RemainingVolume` on the totals, in GenORDER and in the contract. Built first in the prototype and
  dropped by the maintainer on 2026-12-01: the totals are stored with every order plan and with every order context
  of it (`OrderPlan.fs:220`, `:551`), as a record of what the totals showed, so the field would be stored too and the
  structure version of the stored order plan would go up. The remaining volume is a live calculation that guides a
  change of a parenteral nutrition order, nothing more.
- ii. Beside the totals, in the answer to the totals query of the nutrition page. The totals record and the stored
  order plan do not change. Chosen by the maintainer on 2026-12-01.
- The client cannot calculate it: the contract has the volume total as text only, and the state `BelowNorm` also
  holds for a volume that is only partly below the minimum (`Totals.normState`, `Totals.fs:266`).

For the calculation of the dose that corrects the volume:

- a. The client calculates it from the totals and the order. The client has the totals as text only, so it would
  need the numbers and the conversion of a dose to a volume per kg per day, which is domain logic.
- b. The server calculates it with the totals and puts the result on the totals, and the client sends the result
  with the command of the intake slider. Built first in the prototype and dropped by the maintainer: the result
  of a calculation then travels with every totals answer and is stored with every order plan, and the client can
  send a result that was calculated for an earlier state.
- c. A command. The client sends a command with the order context, the other order contexts and the norms, and the
  server calculates the dose and sets it in one request.

For the way the server sets the dose:

- As a percentage with the command of the intake slider, `SetOrderableDoseQuantityPercProperty`. Built first in the
  prototype and dropped: the command takes the value at a percentage of the way through the values of the dose
  range (`Variable.setPercValue`, `src/Informedica.GenSOLVER.Lib/Variable.fs:3544`), not a percentage of the
  orderable quantity. The two differ when the dose range starts above 0 or has coarse steps, a percentage reaches
  only 101 places, and the place is rounded down.
- As the nearest value of the dose range to a target dose, on a given side. Chosen by the maintainer on
  2026-12-01.

For the scope of the remaining amount: the volume only, or every nutrition total. The maintainer chose the volume
only.

## Chosen approach

Approach 2 with ii and c, as built in the prototype and decided by the maintainer during the prototype.

- **Without an order that counts, every nutrition total with a Totals row for the patient is 0.** The totals view
  then shows the norms of the patient before the first order. A total is a nutrition total when its Totals row is
  marked with an x in the new column `IsNutr` of the Totals sheet, short for is nutrition; the code holds no list of
  names for this. A total whose row is not marked, such as the total of an excipient, is not shown at 0. Once an
  order counts in the totals, a total without an amount is not calculated, as now. Decided by the maintainer on
  2026-12-01.
- **The answer to the totals query carries the remaining volume while the volume is below the minimum of the volume
  norm**: each bound of the norm minus the highest volume of the orders, per kg per time. The norm is the norm the
  prescriber set for the patient (#2142), or else the norm of the Totals row. There is no remaining volume when the
  volume reaches the minimum, and for a norm without a minimum. The remaining volume is not a field of the totals
  and is not stored: GenORDER calculates it with a function next to the totals, the plan port returns it beside the
  totals, and the reply of `processTotals` (`src/Informedica.GenPRES.Shared/Api.fs:567`) becomes `TotalsAnswer`,
  the totals and the remaining volume. `processContextTotals` keeps its reply.
- **The nutrition page asks the totals whenever there is an order plan.** `Client.totalsQuery`
  (`src/Informedica.GenPRES.Client.Core/Client.fs:143`) builds the query also when no slot is narrowed to a single
  order, because only the answer has the remaining volume. The totals shown on the nutrition page then come from the
  answer instead of from the totals of the order plan, and a change of the totals query sends a query
  (`Client.fs:629`).
- **A command sets the dose of an order so that the volume comes within the volume norm.** The order view
  command `SetOrderableDoseQuantityToVolumeNorm` carries the order contexts of the other orders and the norms; the
  order context of the order itself comes with every order view command. The server calculates the target dose
  of the order and sets the dose quantity to the nearest value of its range, in one request. Nothing of the
  calculation is put on the totals or stored with the order plan.
  - The dose range is the range the intake slider walks: the recipe of the percentile, which sets the dose quantity
    back to its defined constraints up to the orderable quantity (`OrderProcessor.fs:1060`), runs for the nearest
    value too. The nearest value is counted from the minimum and the increment of the range, as the nth value is
    (`Variable.setNthValue`, `Variable.fs:3499`).
  - Above the maximum, the dose is the highest value at most the dose that fits the maximum. The floor is 10
    percent of the orderable quantity, the lowest step of the intake slider: when the dose that fits is below it,
    the dose is the lowest value at least 10 percent, also when the volume then stays above the maximum. Decided by
    the maintainer on 2026-12-01.
  - Below the minimum, the dose is the lowest value at least the dose that reaches the minimum, and at most the
    orderable quantity, also when the volume then stays below the minimum. A dose that already is the whole
    orderable quantity has no room to be raised.
  - When the dose needs no correction or cannot be corrected, the server returns the order context as it was read,
    as it does for the argumentation (`OrderContextCommand.processViewCmd`,
    `src/Informedica.GenPRES.Server/ServerApi.Commands.fs:461`).
  - The mapper of an order view command to GenORDER refuses the command, as it refuses the argumentation
    (`ServerApi.Mappers.OrderContext.fs:476`), because the server handles it first. The order plan command
    `EvaluateContext` passes an order view command to that mapper, so the command is for an order in a slot and not
    for a prescribed order; the client sends it for a slot only.
- **The totals view shows a notice for a volume outside the norm.** Below the minimum: an information notice with
  the remaining volume. Above the maximum: a warning notice. A volume within the norm shows no notice. The notice
  of the volume is the first notice from the top, above the notice of the totals with a custom norm.
- **Each notice has an action button when a parenteral nutrition order in a slot can go that way**: the slot is
  settled on one order of the category parenteral nutrition and is not being prescribed, the intake slider can set
  the dose of the order (`IntakePolicy.canSetDoseQuantityPerc`,
  `src/Informedica.GenPRES.Client.Core/Policies/IntakePolicy.fs:50`), and the dose share of the order
  (`IntakePolicy.doseShare`, `IntakePolicy.fs:42`) is below 100 percent for raising or above 10 percent for
  lowering. The client decides this from what it has; the server is not asked.
- **The button sends the command to the slot** through `INutrition.SlotCommand`
  (`src/Informedica.GenPRES.Client/AppEnv.fs:117`), with the order contexts of the totals query of the nutrition
  page (`Client.totalsQuery`, `src/Informedica.GenPRES.Client.Core/Client.fs:143`) except the context of the order
  itself, and the norms of that query. An order of another category, such as lipids, is never corrected, but its
  volume counts when the order counts in the totals. A prescribed order is not changed by the button, and the
  Prescribe page and the order plan page have no button.
- **The button is disabled while the totals are asked from the server.** The client takes the direction of the
  button from the totals shown, and while new totals are asked, those can be out of date: the totals of the
  earlier query (`Refreshing`), or the totals of the order plan without the slots (`InProgress`,
  `Client.nutritionTotals`, `src/Informedica.GenPRES.Client.Core/Client.fs:251`). A raise button could then lower
  the dose. A page acts on a server answer only when it is resolved (`Deferred`,
  `src/Informedica.GenPRES.Client.Core/Helpers/Deferred.fs:8`); `Loads.isOut` (`Loads.fs:90`) tells both cases.
  Decided by the maintainer on 2026-12-01.

## Confidence

High for the calculation and the command: the prototype builds and its tests pass, among them tests that set the
calculated dose on a parenteral nutrition order and check the volume against the norm, and tests of the
command handler. High for the client as well: the maintainer checked the notices and the buttons of the prototype in
the browser on 2026-12-01, and they work, also after the remaining volume moved from the totals to the answer of the
totals query.

## Open points for the maintainer

- **The issues.** The volume that #2067 proposes to the prescriber is the volume norm of the patient, which the
  prescriber can set (#2142); so stated by the maintainer on 2026-12-01. The prescriber accepts it with the button
  of the notice, or leaves the order as it is. Two decisions of #2067 are worded differently from what this
  implementation plan builds: a mark when the remaining volume changed, where the notice shows the current
  remaining volume instead, and no proposal when no volume is left, where the button lowers the parenteral nutrition
  instead. Either the body of #2067 is brought in line, or new issues are filed for the steps. The totals of 0
  without orders (step 1) are not part of #2067 and have their own issue, #2187. The action buttons are an instance
  of #2111.
- **Rounding.** The nearest value at or above the dose that reaches the minimum can bring the volume above the
  maximum when the norm is narrower than one step of the dose. The prototype does not guard against this.
- **A button that changes nothing.** The client decides on the button from the dose share of the order, without
  the dose range. A lower button shows while the dose share is above 10 percent, also when the dose already is the
  lowest value at least 10 percent or the minimum of its range; a click then leaves the dose as it is. Accepted by
  the maintainer on 2026-12-01.
- **The button during the request of the slot.** While a request of the slot runs, the slot is not settled, so the
  notice shows without the button. #2111 asks that an action is disabled while a request it depends on is out, not
  hidden.
- **The plan port returns a tuple.** `OrderPlanPort.totals` returns the totals and the remaining volume as a tuple,
  where the coding guidelines prefer a record; the contract has the record `TotalsAnswer`.
- **The size of the command.** The command carries every order context of the totals query, as the totals query
  does. The order plan commands carry the whole order plan in the same way.

## Steps

Each step is one pull request within the limit of 200 changed source lines.

### Step 1: without an order that counts, every total marked as a nutrition total is 0

Merged in #2188, for #2187.

GenFORM and GenORDER, with their tests, and a new column in the Totals sheet.

- `src/Informedica.GenFORM.Lib/Types.fs`: `TotalsData.IsNutrition: bool`, with the sheet column `IsNutr` on the field.
- `src/Informedica.GenFORM.Lib/Mapping.fs`: `totalsRow` (`Mapping.fs:97`) reads the column `IsNutr`, true for an
  x in any case and with spaces around it (`String.equalsCapInsens`).
- `src/Informedica.GenORDER.Lib/Totals.fs`: `zero`, a total of 0 in a unit; `getTotals` (`Totals.fs:365`) adds a
  total of 0 for each row marked `IsNutr` that applies to the patient when no order counts and the patient has a
  weight.
- Content update: the Totals sheet of the rules workbooks gets the column `IsNutr`. A column that is missing fails
  the parse of the sheet (`Csv.getColumn`), and the Totals resource then loads as no rows with a warning, so no
  total is calculated at all until the workbook has the column.
- Tests in `tests/Informedica.GenFORM.Tests/Tests.fs`: the column-contract test of the Totals sheet gets `IsNutr`,
  and `totalsRow` reads true only for an x, in either case.
- Tests in the new file `tests/Informedica.GenORDER.Tests/TotalsRemainingVolumeTests.fs`, with its
  `Compile Include` in `Informedica.GenORDER.Tests.fsproj` after `TotalsSeverityTests.fs`, whose fixtures it uses:
  without orders a total marked as a nutrition total is 0 and is checked against its norm; a total that is not
  marked is not calculated; without a weight no total is calculated; with an order, a nutrition total without an
  amount is not calculated. Five tests that expect empty totals without an order that counts change to a volume
  of 0 (`OrderPlanTests.fs`, `TotalsSeverityTests.fs`).
- The six places in `tests/Informedica.GenORDER.Tests/` that build a whole Totals row get the new field
  (`OrderPlanTests.fs` twice, `Tests.fs`, `TotalsGestAgeTests.fs`, `TotalsGolden.fs`, `TotalsSeverityTests.fs`).
- `tests/Informedica.GenPRES.Server.Tests/TotalsTests.fs`: a context without scenarios has a volume of 0.

About 35 added source lines. Issue #2184, the vitamin D total that is never calculated, is not solved by the
column: a row is still found by its name.

### Step 2: the answer to the totals query carries the remaining volume

GenORDER, the contract, the server and the loader of Client.Core, with their tests. The totals record and the stored
order plan do not change.

- `src/Informedica.GenORDER.Lib/Totals.fs`: `highestVolumePerKg`, the highest volume per kg per time of the orders
  that count; `volumeRow`, the volume row for the patient with the norm of the patient; `remainingVolume`, the
  remaining volume of the orders, or None.
- `src/Informedica.GenORDER.Lib/OrderPlan.fs`: `remainingVolumeOver`, the remaining volume over the orders of the
  contexts with exactly one scenario, next to `totalsOver` (`OrderPlan.fs:299`).
- `src/Informedica.GenPRES.Shared/Api.fs`: the record `TotalsAnswer` with `Totals` and `RemainingVolume`, after
  `TotalsQuery` (`Api.fs:436`); `processTotals` (`Api.fs:567`) replies a `TotalsAnswer`.
- `src/Informedica.GenPRES.Server/ServerApi.Ports.fs` and `ServerApi.Adapters.fs`: `OrderPlanPort.totals`
  (`ServerApi.Ports.fs:125`) returns the totals and the remaining volume; the adapter (`ServerApi.Adapters.fs:224`)
  calls `totalsOver` and `remainingVolumeOver` with the same provider data.
- `src/Informedica.GenPRES.Server/ServerApi.Commands.fs`: `OrderPlanCommand.processTotals`
  (`ServerApi.Commands.fs:277`) maps both to the `TotalsAnswer`.
- `src/Informedica.GenPRES.Client.Core/StateMachines/LoaderMachine.fs`: the combined totals of the nutrition page
  and the message that brings them hold a `TotalsAnswer` (`LoaderMachine.fs:40`, `:99`).
- `src/Informedica.GenPRES.Client.Core/Client.fs`: `nutritionTotals` (`Client.fs:251`) takes the totals of the
  answer.
- Tests added to `tests/Informedica.GenORDER.Tests/TotalsRemainingVolumeTests.fs`, the file of step 1, in a test list
  of their own: no orders, orders below the minimum, at the minimum, within the norm, above the maximum, a norm with
  only a minimum, a norm with only a maximum, a norm of the patient, an order that does not count, a row without
  bounds, no weight.
- The stubs of the plan port in the server tests return the tuple (`OrderPlanSwitchTests.fs` twice,
  `StubAdapterTests.fs` twice); the test of the totals query checks the totals and no remaining volume; the
  fixtures of `LoaderMachineTests.fs` hold a `TotalsAnswer`, and so does the reply that the test of the combined
  totals lands (`tests/Informedica.GenPRES.Client.Core.Tests/ClientTests.fs:1427`).
- Tests that `remainingVolumeOver` gives the remaining volume over the contexts and leaves out a context without
  exactly one scenario, and that a remaining volume from the plan port reaches the `TotalsAnswer`. The prototype
  does not have these tests; they are written in this step.

About 120 added source lines.

### Step 3a: GenORDER sets the dose of an order to the volume norm

GenSOLVER and GenORDER, with their tests.

- `src/Informedica.GenSOLVER.Lib/Variable.fs`: `nearestNth`, the place of the value nearest to a target in a value
  set or in a minimum, increment and maximum with a value count; `setNearestValueAtMost` and
  `setNearestValueAtLeast`, next to `setPercValue` (`Variable.fs:3544`). The places are rounded with
  `BigRational.toMaxMultipleOf` and `toMinMultipleOf`.
- `src/Informedica.GenORDER.Lib/Types.fs`: the union `Nearest` with the cases `AtMost` and `AtLeast`; the choice
  `Choice.Nearest`; the order command `SetOrderableDoseQuantityNearest`.
- `src/Informedica.GenORDER.Lib/OrderVariable.fs`: `setNearestValue`, which calls the GenSOLVER function of the
  side.
- `src/Informedica.GenORDER.Lib/OrderProcessor.fs`: `Choice.select` takes the nearest value for the dose quantity
  only, from a list and from a range, as the percentile; the nearest value of the dose quantity runs the recipe of
  the percentile (`OrderProcessor.fs:965`); the order command maps to the choice (`OrderProcessor.fs:1619`).
- `src/Informedica.GenORDER.Lib/OrderContext.fs`: the order context command
  `SetOrderableDoseQuantityNearestProperty`, with its context, its text in the log and its processing.
- `src/Informedica.GenORDER.Lib/Totals.fs`: `minDosePerc` and `correctedDose`, the target dose of an order and
  the side of its nearest value that bring the volume of the orders within the volume norm.
- `src/Informedica.GenORDER.Lib/OrderPlan.fs`: `OrderPlan.volumeCorrection`, the same for the order of a plan
  context with the orders of the other plan contexts, for the patient data of the context.
- Tests in `tests/Informedica.GenORDER.Tests/Tests.fs`: the nearest value from a list and from a range with a
  minimum above 0, at most and at least, for a target between two values, on a value, below every value and above
  every value; the nearest value is only for the dose quantity; the nearest value of the dose quantity runs the
  recipe of the percentile on a timed order and not on a continuous order.
- Tests in `tests/Informedica.GenSOLVER.Tests/`: the two GenSOLVER functions on a value set and on a minimum,
  increment and maximum, and a variable without a value count kept as it is. The prototype does not have these
  tests; they are written in this step.
- Tests in the new file `tests/Informedica.GenORDER.Tests/TotalsVolumeCorrectionTests.fs`, with its
  `Compile Include` in `Informedica.GenORDER.Tests.fsproj` after `DoseQuantityPercTests.fs`, whose fixture it uses:
  a dose at twice the maximum is lowered to at most half the dose; the lowered dose has a volume of at most the
  maximum; a volume at the maximum is not lowered; a dose that cannot fit is lowered to the lowest value at least
  10 percent, and no further; a dose that is not a single value gets no correction; a dose at half the orderable
  quantity is raised to reach the minimum; a dose that cannot reach the minimum is raised to the whole orderable
  quantity; a dose of the whole orderable quantity is not raised; a volume at the minimum is not raised; the order
  of a plan context is corrected for the volume of the orders of the other plan contexts.

About 205 added source lines, above the limit of 200. The step is one change: the choice, its command and the
calculation that uses it.

### Step 3b: a command of the contract sets the dose of an order to the volume norm

The contract and the server, with their tests.

- `src/Informedica.GenPRES.Shared/Api.fs`: the order view command `SetOrderableDoseQuantityToVolumeNorm` with the
  other order contexts and the norms; `OrderViewCommand.offersLinked` and `toString` get the case. The log names
  the number of other order contexts only.
- `src/Informedica.GenPRES.Server/ServerApi.Ports.fs` and `ServerApi.Adapters.fs`:
  `OrderContextPort.volumeCorrection` calls `OrderPlan.volumeCorrection` with the provider data and returns the
  target dose with its side.
- `src/Informedica.GenPRES.Server/ServerApi.Commands.fs`: `OrderContextCommand.volumeCorrection` parses the order
  contexts, checks the norms with `validNorms` and asks the port; `processViewCmd` runs
  `SetOrderableDoseQuantityNearestProperty` with the target dose and its side, or returns the order context as
  read without a dose. The two lines that write the argumentation, in `OrderContextCommand` and in
  `OrderPlanCommand`, reach the contract module through the module alias `SharedOrderContext` instead of its full
  name.
- `src/Informedica.GenPRES.Server/ServerApi.Mappers.OrderContext.fs`: `Command.toDomain` refuses the command, as
  it refuses the argumentation.
- Tests in `tests/Informedica.GenPRES.Server.Tests/OrderContextCommandTests.fs`: the command sets the dose the port
  calculates; without a dose the order context is returned as read and the port is not asked to evaluate; a norm
  that is not valid is refused. The four stubs of the order context port in the server tests get the new member
  (`OrderContextCommandTests.fs`, `OrderContextSwitchTests.fs`, `StubAdapterTests.fs` twice).

About 105 added source lines.

### Step 4: the client reads the remaining volume and decides on the correction

Client.Core, with its tests, and four terms.

- `src/Informedica.GenPRES.Client.Core/Models/TotalsDisplay.fs`: `remainingVolumeText`, the remaining volume as
  text with the unit of the volume row, from the remaining volume of the answer, and `volumeIsAboveNorm`.
- `src/Informedica.GenPRES.Client.Core/Policies/IntakePolicy.fs`: the union `VolumeCorrection` with the cases
  `Raise` and `Lower`; `lowestDoseShare`; `volumeCorrection` takes the totals and the remaining volume and returns
  the direction, the slot and the order, when the volume total is outside its norm and the dose of a parenteral
  nutrition order in a slot can go that way; `contextsWithout` returns the order contexts without the contexts
  that hold an order, the other orders the command carries.
- `src/Informedica.GenPRES.Client.Core/Client.fs`: `totalsQuery` (`Client.fs:143`) builds the query whenever there
  is an order plan; `nutritionRemainingVolume`, the remaining volume of the answer, None while the answer is not
  there; `nutritionTotalsPending`, whether the totals of the nutrition page are asked from the server, with
  `Loads.isOut`.
- `src/Informedica.GenPRES.Client.Core/Models/Terms.fs` and `data/localization/localization.tsv`: the terms of the
  two notices and the two buttons, in every language.
- Tests in `tests/Informedica.GenPRES.Client.Core.Tests/`: the text of a remaining volume with a minimum and a
  maximum and with a minimum only; no text without a remaining volume; a volume total above its norm; a volume
  above its norm lowers the composed order of a slot and a volume below its norm raises it; a dose of the whole
  orderable quantity is not raised; a dose at the lowest share is not lowered; a volume within the norm gives no
  correction; the order contexts without the contexts that hold the order; the remaining volume of the answer, and
  none before the answer; another patient sends the query of the order plan alone; the totals are pending while
  they are asked, the first time and again.

About 90 added source lines. `scripts/CheckLocalization.fsx` passes.

### Step 5: the totals view shows the notices and the buttons

Client UI code, without a script.

- `src/Informedica.GenPRES.Client/AppEnv.fs` and `App.fs`: `INutrition.TotalsQuery`, from `Client.totalsQuery`,
  `INutrition.RemainingVolume`, from `Client.nutritionRemainingVolume`, and `INutrition.TotalsPending`, from
  `Client.nutritionTotalsPending`. The comment of `TotalsQuery` in the prototype still says None when no slot is
  narrowed; it says None without an order plan.
- `src/Informedica.GenPRES.Client/Views/Totals.fs`: the prop `remainingVolume`; the prop `correctVolume`, the
  direction, whether the button is disabled and the handler of the button; the notice of a volume below the norm with
  the remaining volume and the button that raises the parenteral nutrition; the notice of a volume above the norm
  with the button that lowers it. Both stand above the notice of the totals with a custom norm.
- `src/Informedica.GenPRES.Client/Pages/GenPres.fs`: on the nutrition page (`GenPres.fs:325`) the totals view gets
  `remainingVolume` from `INutrition.RemainingVolume`, and `correctVolume` from `IntakePolicy.volumeCorrection`
  with the totals, the remaining volume and the slots that are settled on one parenteral nutrition order and are not
  being prescribed, and the totals query; the handler sends the command to the slot with the order
  contexts of `IntakePolicy.contextsWithout`, disabled while the totals are pending. The page holds no logic of its
  own for this. The Prescribe page and the order plan page pass None.

About 115 added source lines, checked by hand on the nutrition page: without orders the rows marked as nutrition
totals show 0 with their norms and the notice names the remaining volume; with a parenteral nutrition order in its
slot at less than its whole volume and a volume below the norm, the button raises the dose and the notice goes or
the dose is at 100 percent; with a volume above the norm, the button lowers the dose and the notice goes or the dose
is at the lowest value at least 10 percent; after a change in a slot the button is disabled until the new totals
show; with a volume within the norm there is no notice; with a custom norm the notice of the volume
stands above the notice of the custom norms; with a lipid order beside the parenteral nutrition, the button changes
the parenteral nutrition only; on the Prescribe page and the order plan page the notices have no button.
