# Implementation plan for issue #2631: render only the waiting controls when a step count starts

2026-12-18. Drafted for review. Function names and line numbers are from `master` at `39dd0db4`. The code was
prototyped first in the worktree `GenPRES-step-count-render`, which is based on `c1d2528b`; between the two commits only
`compose.yaml` changed. This implementation plan migrates that prototype, with the changes named under Chosen approach.

## Problem description

The first click on a step button of a quantity field starts a count of the step clicks. That start renders the whole
Prescribe page behind the order dialog, and on the Nutrition page every slot and the totals bar, with a long task of
more than 200 ms. The issue has the measurements and the causes.

## Requirements

Unknown.

## Approaches considered

For the pages that a count disables today, every page except Nutrition:

1. A count disables no page.
2. A count disables only the pages whose counted field leaves the rest of the page usable.
3. A count disables every page except Nutrition, as today.

For a control on the Nutrition page that must wait while a field counts:

1. The section or slot view reads the counting context and passes the result to its controls, as today, so the whole
   section or slot renders when a count starts and when it ends.
2. A small component reads the counting context for one control and renders only that control again.

For the prescribe of the completed nutrition orders and the volume correction, which sit in the totals bar:

1. Their waits values include the count, as today. Both values are in `INutrition.Deps`, so the totals bar renders when
   a count starts and when it ends.
2. Their waits values leave the count out, and their buttons wait for the count through the small component.

## Chosen approach

The decisions are the user's, from the prototype, on 2026-12-18:

- **Approach 2 for the pages.** A count disables the Order Plan page and no other page. A count can start only from a
  field on the Prescribe, Order Plan or Nutrition page:
  - on the Prescribe page the field is in the order dialog, a MUI `Modal` (`Components/DialogShell.fs:49`) that covers
    the page, so the page needs no disabling; the dialog itself must not close during a count, see below;
  - on the Order Plan page the field of a cell is in a non-modal `Popper` that opens on hover
    (`Views/OrderPlan.fs:189`), so without disabling, another cell, a row and the sign button would be usable during
    the count; the page stays disabled, as today;
  - on the Nutrition page the fields wait for the count themselves, as today.
- **Approach 2 for the controls: one component, `CountWait`, per control that waits for a count.**
- **Approach 2 for the totals bar.**
- **The Nutrition page gets a memo in the shell.**

The order dialog closes through `close` in `Order.View` (`Order.fs:868-871`), from Ok, from Escape and from a click
outside (`DialogShell.fs:41`). `close` and Ok wait for the page busy value that the Prescribe page passes
(`Prescribe.fs:854`). Once a count no longer disables the Prescribe page, the dialog could close during a count; the
quantity field then unmounts and drops the clicks not yet sent (`QuantityField.fs:425-434`), so the step the user saw
is not saved. The frame and the action bar of the dialog therefore wait for the count through `CountWait`, in the same
step that stops the count from disabling the page. The review of this implementation plan found this; the prototype
does not have it.

Three differences from the prototype:

- The close of the order dialog waits for a count, as described above.
- The prototype let a count leave the Order Plan page enabled, and added `IBusy.AnyButCount` and
  `Client.busyAnyButCount` so that the Order Plan memo did not render on a count. With the Order Plan page disabled
  during a count, its memo renders on a count anyway, so neither is migrated. The newer-plan button of the Order Plan
  keeps `IBusy.Any`.
- The prototype's Nutrition memo listed `INutrition.Slots`, `Totals` and `PartTotals`, not `INutrition.Deps`. That
  misses the feeding percentages: `Client.nutritionFeedingPercentage` reads the loaded totals (`Client.fs:356`), while
  `Client.nutritionTotals` falls back to the totals of the plan while the totals load (`Client.fs:330`). When the
  loaded totals equal those of the plan, a feeding percentage that changes from None to a value would not render.
  Once step 3 leaves the count out of `volumeCorrectionWaits` and `prescribeCompletedWaits`, `INutrition.Deps` no
  longer changes on a count, so the memo depends on `INutrition.Deps` as the totals bar does.

## Confidence

Medium-high. The render counts and the interaction times below are measured on the prototype, and the behaviour during
a count was checked in the app. The risk is a control on the Nutrition page that no longer waits for a count, or a memo
that misses a dependency; each step therefore lists the controls and the dependencies, and the review checks them
against the view.

Measured with a React commit hook in a development build, patient 5 years, department ICK, one click on "+", at the
start of the count:

| Place | Components, master | Components, prototype | Long task, master | Long task, prototype |
| --- | --- | --- | --- | --- |
| Prescribe, order dialog, "toedien hoeveelheid" of paracetamol drank | ~1,290 | ~601 | 105-110 ms, INP 152 ms | none, INP 88 ms |
| Nutrition, TPV Eiwitten, Samenstelling D dag 3, "Samenstelling D (mL)" | ~3,396 | ~1,583 | 206-213 ms | 113-129 ms |

The Order Plan row of the prototype (from ~1,870 to ~496) is not part of this plan, by the decision above. Of the
~1,583 on the Nutrition page, most are the 8 quantity fields of the slot, at ~181 components each; a lighter field is a
later change. The send and the answer render the page as before, because they change the order; #2629 covers the
Prescribe page there.

## Steps

Each step is one pull request, and a step starts after the pull request of the step before it is merged. The line counts
are the added and changed lines of shipped code under `src/`, estimated from the prototype. The code is ported by hand,
edit by edit. The client code in `src/Informedica.GenPRES.Client` is Fable code that cannot run in FSI and has no test
project; the Client.Core changes of steps 1 and 3 go through a script in `Scratch/` first, with their tests. Every step
runs `dotnet run servertests` in full, and is checked in the app by the render counts of a React commit hook and the
INP of real clicks, with the steps of the table above.

| Step | Content | Lines |
| --- | --- | --- |
| 1 | CountWait; a count disables the Order Plan page only, and the order dialog does not close during a count | 35 |
| 2 | The controls of a slot and of the parenteral nutrition wait for a count themselves | 175 |
| 3 | The enteral nutrition and the lines, the totals bar, and the memo of the Nutrition page | 140 |

### Step 1: CountWait; a count disables the Order Plan page only, and the order dialog does not close during a count

About 35 lines.

- `Components/CountWait.fs`, new, in the project file after `Components/Memo.fs`: `CountWait.View` takes `waits` and
  `control: bool -> JSX.Element`, reads `Global.counting` and renders `control (waits || counting.Counting)`. Only this
  component reads the count, so a count that starts or ends renders the control and not the view around it.
- `Policies/BusyPolicy.fs` in Client.Core, `changes` (`BusyPolicy.fs:24-25`): the two count cases become
  `| Request.Counting, Page.OrderPlan -> true` and `| Request.Counting, _ -> false`, with a comment that says why: the
  order dialog covers the Prescribe page, the cell field of the Order Plan is in a non-modal popper, and the fields of
  the Nutrition page wait for the count themselves.
- `BusyPolicy.any` does not change: the menu, the title bar and the patient panel stay inert during a count.
- `Views/Order.fs`, `View`: the frame (`Components.DialogShell.View`, `Order.fs:1608-1614`) and the action bar
  (`Order.fs:892-907`) render through `CountWait` with `props.busy`. While the control waits, the `onClose` of the frame
  does nothing and Ok is disabled, so Ok, Escape and a click outside do not close the dialog during a count. The card
  is built once per render of `View` and passed to the frame unchanged, so a count renders the frame and the action
  bar, not the content of the dialog. `close` keeps its own check of `props.busy` for the other requests.
- Test, in `MachinePolicies/BusyTests.fs`: the test "a field counting step clicks disables every page but Nutrition,
  whose fields wait themselves" (`BusyTests.fs:169`) becomes "a field counting step clicks disables only the Order Plan
  page": `Lanes.out true idleLanes []` gives `[ Request.Counting ]`, `BusyPolicy.any` is true, and for every page
  `BusyPolicy.page` is true for `Page.OrderPlan` alone.
- Check in the app: a step in the order dialog of the Prescribe page renders ~600 components at the start of the count,
  not ~1,290, and no long task; during the count the other fields of the dialog wait, Ok is disabled, and Escape and a
  click outside leave the dialog open; after the answer, Ok closes the dialog and the step is saved; a step in a cell of the
  Order Plan still disables the page during the count.

### Step 2: the controls of a slot and of the parenteral nutrition wait for a count themselves

About 175 lines.

- `Views/NutritionSlot.fs`, `useSlot`:
  - The slot no longer reads the counting context (`NutritionSlot.fs:1074-1075`); `held` goes.
  - The controls that send a request wait through `CountWait` with `fieldsWait`: the filter selects, the checkbox, the
    diluent select, the reset button and the action of the composition notice.
  - The start of the TPN intake (`NutritionSlot.fs:1087-1100`), which sets the dose to 100% of the total once the TPN
    is composed, moves into a component `IntakeStart`. It takes the order context, `fieldsWait` and the start
    function, reads the count, runs the start in an effect when neither waits, and renders nothing. The slot gets a
    field `IntakeStart` with this element; the start no longer checks the count itself.
- `Views/NutritionSlot.fs`, `slotFrame` (`NutritionSlot.fs:1721`): the remove button waits through `CountWait`; the
  parameter `waiting` becomes `busy`. Its callers in `EnteralNutrition.fs:438` and `LinesNutrition.fs:86` still pass
  the busy value with the count until step 3, so their remove buttons wait in both steps.
- `Views/ParenteralNutrition.fs`:
  - The slot and the section no longer read the counting context (`ParenteralNutrition.fs:185-186` and `374-375`).
  - The intake slider, the remove button and the add button of the section wait through `CountWait`.
  - The preparation section renders `slot.IntakeStart`; that section shows only when the order exists. Without this
    line the TPN dose would not be set to 100%, so it comes in this step with the move of the start.
- Check in the app: a new TPN slot (TPV Eiwitten, Samenstelling D, dag 3) gets the same values as on master, so the
  intake start still sets the dose; during a count the other fields, the filters, the checkboxes, the reset, the intake
  slider, the add and the remove buttons wait, and all work again after the answer.

### Step 3: the enteral nutrition and the lines, the totals bar, and the memo of the Nutrition page

About 140 lines.

- `Views/EnteralNutrition.fs`: the sections and the slot no longer read the counting context
  (`EnteralNutrition.fs:173-174`, `435-436`, `466-467`). The offer bin, the add-offer menu and the add button of the
  feeding wait through `CountWait`; the call of `slotFrame` passes `props.busy`.
- `Views/LinesNutrition.fs`: the section and the slot no longer read the counting context (`LinesNutrition.fs:82-83`,
  `111-112`). The add button waits through `CountWait`; the call of `slotFrame` passes `props.busy`.
- Client.Core:
  - `BusyPolicy.anyButCount`: `any` of the pending requests without `Request.Counting`.
  - `BusyPolicy.prescribeCompletedWaits` (`BusyPolicy.fs:87`) no longer waits for `Request.Counting`.
  - `Client.volumeCorrectionWaits` (`Client.fs:449`) waits for `anyButCount` instead of `busyAny`.
  - The comments of both waits values say that the view waits for the count itself.
- `Views/Nutrition.fs`, `CompletedNotice`: the prescribe button waits through `CountWait` with
  `PrescribeCompletedWaits`.
- `Views/Totals.fs`, the `notice` helper: a notice with an action renders the action through `CountWait` with the
  `disabled` of the action. Only the volume correction gives a notice an action, on the Nutrition page.
- `Pages/GenPres.fs`: the Nutrition page (`GenPres.fs:314`) is in a `Memo.View` with the `Deps` of `IOrderPlan`,
  `IPatient` (the patient notice), `ILocalization` and `INutrition`, and the busy value of the Nutrition page. The
  waits values change in the same step, so `INutrition.Deps` no longer change on a count.
- Tests:
  - `BusyTests.fs`: `anyButCount` is false for a count alone and for nothing pending, true for a plan request alone
    and for a count with a plan request, and false for a count with the totals load, which does not disable the menu;
    the expected values are written out, not taken from `any`. The test "the prescribe of the completed orders waits
    for a slot, a plan request or a count" (`BusyTests.fs:179`) loses the count, and a new test checks that a count
    alone does not make the prescribe wait.
  - `ClientTests.fs`: the test "a counted field is being counted" (`ClientTests.fs:1919`) becomes "a count alone is
    left to the view", with `volumeCorrectionWaits` false.
- Check in the app: a step in the TPN slot renders ~1,583 components at the start of the count, not ~3,396, and the
  totals bar does not render; during a count the prescribe of the completed orders, the volume correction and the
  enteral and lines controls wait; a feeding percentage shows after the totals load.
