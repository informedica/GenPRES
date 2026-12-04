# Implementation plan for issues #2244 and #2245: an enteral and a parenteral section with the daily totals of each part

2026-12-04. Drafted for review. Line numbers are from `master` at `0854b4f5`. This implementation plan migrates the
prototype in the worktree `GenPRES-2244-section-volume-totals`, branch `proto/2244-section-volume-totals`, which is not
committed.

## Problem description

The nutrition page has three sections: Lines, Enteral and Parenteral
(`src/Informedica.GenPRES.Client/Views/Nutrition.fs:76`).

- The summary bar of a section shows the orders one by one, with values per order. The user cannot see at a glance
  how much of the daily total each kind of nutrition gives (#2244).
- The Parenteral section mixes TPN, lipids and electrolytes/glucose slots, each in a collapsible panel with its own
  summary bar, while Lines and Enteral have one summary bar for the section. Flush orders are parenteral, but sit in a
  section of their own (#2245).
- The section headings scroll away, so the print button is out of reach further down the page, and the enteral
  section has no print (#2245).

## Approaches considered

For the layout, tried in the prototype:

1. A section of its own for each parenteral category next to Lines. Rejected by the maintainer: too many headings.
2. The flush slots merged into the TPN part. Tried and reverted by the maintainer.
3. Two sections, Enteral and Parenteral, with Lines, TPN, Lipids and Electrolytes/Glucose as collapsible parts of
   Parenteral. Chosen by the maintainer on 2026-12-04.

For the totals in a summary bar, tried in the prototype:

1. The totals of each slot in its heading line as well. Rejected by the maintainer: the totals then show twice.
2. The daily totals of the orders of a part in the summary bar of that part, in place of the order chips. Chosen by
   the maintainer on 2026-12-04: volume, energy, carbohydrate, protein and fat, without the norm, lined up in columns.

For where the totals of a part are asked from the server, see the open points.

## Chosen approach

- The totals of a part come from the existing totals request, `processTotals`
  (`src/Informedica.GenPRES.Shared/Api.fs:586`), sent with the orders of that part: the filtered orders of the plan
  in the categories of the part, and each slot of the part narrowed to a single order with its linked orders turned
  on. This is the combined totals query of `Client.totalsQuery`
  (`src/Informedica.GenPRES.Client.Core/Client.fs:144`), limited to the categories of the part. The server
  calculates the totals; the client does not add up order values.
- The parts and their categories:

  | Section | Part | Categories |
  |---|---|---|
  | Enteral | Enteral feeding | EnteralFeeding, EnteralSupplement |
  | Parenteral | Lines | ContinuousFlush, DiscontinuousFlush |
  | Parenteral | TPN | TPN |
  | Parenteral | Lipids | Lipid |
  | Parenteral | Electrolytes/Glucose | ElectrolyteGlucose |

- Each section heading has a print button and sticks to the top of the page, stacked with the summary bars below it.
- A slot of a parenteral part shows a heading line with its name and remove button, as a flush slot does, instead of
  a collapsible panel inside the panel of its part.

## Confidence

Medium. The prototype builds without warnings and the client compiles with Fable. The maintainer checked the layout,
the sticky headings and the totals in the browser on 2026-12-04, with enteral, flush, TPN and lipid orders. The
prototype has no tests: it asked the server from the view, which step 1 replaces with code that Expecto can test.
The enteral print was not looked at in the browser.

## Open points for the maintainer

- **Where the totals of a part are asked (step 1).** The prototype calls the server from a React effect in the view,
  through two new members on `AppEnv.INutrition`, and hashes the query to see whether it changed. That puts a server
  call and its order of answers in the view, untested. Options:
  - a. The loader machine asks the totals of each part, as it asks the combined totals: `LoaderMachine` keeps a
    deferred answer and a query number per part, and `Client.transition` sends a new query when the query of a part
    changes (`Client.fs:677`). One request per part, five in all.
  - b. One request returns the totals of every part: the totals query gets the groups of categories and the answer a
    totals record per group. Changes the contract and the server.
  - c. As in the prototype, from the view.

  Recommended: a. It follows the combined totals, keeps the answers in order by query number, and is tested in
  Client.Core. Step 1 is written for a; b changes step 1 and adds a server step.
- **How a part is named in Client.Core (step 1).** A part can be a union case with its categories, or the list of
  its categories. The steps write it as a union `NutritionPart` in a new policy; the maintainer decides.
- **The enteral print (step 2b).** The prototype reuses the parenteral print sheet (`ParenteralPrint.View`), which
  lists per order the components, the total volume, the rate and the time. An enteral feeding has a frequency and a
  quantity per feed. Options: reuse the parenteral sheet; a print sheet of its own for enteral orders; leave the
  enteral print out of this implementation plan and file it as an issue of its own.
- **The labels of the totals (step 3).** No localized terms exist for energy, carbohydrate, protein and fat. The
  prototype uses the Dutch row names of the totals table (`TotalsDisplay.intakeRows`,
  `src/Informedica.GenPRES.Client.Core/Models/TotalsDisplay.fs:13`), so the labels are Dutch in every language.
  Options: five new Terms cases with their localization rows, which need no script; or the row names, as the totals
  table shows them.
- **An issue for the precision (step 4).** Neither #2244 nor #2245 asks for two significant digits, and every
  change traces to an issue of its own. Either #2245 gets the precision added, or step 4 gets an issue of its own.
- **Up to seven stacked bars (step 2b).** Scrolled down, two headings and five summary bars stack at the top, which
  takes much of a small screen. Accept, or let the headings stick only on a wide window.

## Steps

Each step is one pull request within the limit of 200 changed source lines. Steps 2a, 2b and 3 are client UI code,
edited directly; step 1 changes Client.Core and step 4 changes GenORDER, and both go through a script. Step 4 does not
depend on the other steps and can go first.

### Step 1: the totals of each part of the nutrition page

For #2244, with open point a. Client.Core through a script,
`src/Informedica.GenPRES.Client.Core/Scripts/NutritionPartTotals.fsx`, with its tests; the effect and the AppEnv
member in the client. Nothing changes on the page.

- `src/Informedica.GenPRES.Client.Core/Policies/NutritionPartPolicy.fs`, new, with its entries in the Client.Core
  fsproj and in `Scripts/load.fsx` after `FlushPolicy.fs`:
  - `NutritionPart`, the five parts of the table above;
  - `categories part`, the nutrition categories of a part;
  - `all`, the parts in the order of the page.
- `src/Informedica.GenPRES.Client.Core/Client.fs`:
  - `partTotalsQuery part state`, after `totalsQuery`: the query of `totalsQuery` with only the plan orders and the
    slots whose nutrition category is one of the part; None without an order plan or without orders in the part.
    The slot contexts that `totalsQuery` collects are taken out into one function that both use.
  - `Client.transition`, in the branch of a lanes step (`Client.fs:666`): for each part whose query changed, a
    `LoaderMsg.QueryPartTotals`.
  - `partTotals part state`: the totals of a part when loaded, None otherwise.
- `src/Informedica.GenPRES.Client.Core/StateMachines/LoaderMachine.fs`, after the combined totals
  (`LoaderMachine.fs:41`, `:100`, `:141`, `:166`, `:531`, `:750`):
  - the state `PartTotals: Map<NutritionPart, Deferred<Totals>>` and `PartTotalsQueryNumbers: Map<NutritionPart, int>`;
  - the message `QueryPartTotals of NutritionPart * TotalsQuery option`, the landing
    `PartTotals of NutritionPart * number: int * from: OpenedToken option * Result<Reply<TotalsAnswer>, string[]>`
    and the effect `FetchPartTotals of NutritionPart * number: int * TotalsQuery`;
  - the transitions as for the combined totals: every query gets a new number per part, an answer with an older
    number is ignored, no query clears the totals of the part, a failed request clears them and reports the error.
- `src/Informedica.GenPRES.Client.Core/Policies/ServerErrorPolicy.fs`: the error source `PartTotals`.
- `src/Informedica.GenPRES.Client.Core/Trail.fs`: the trail text of the new message, landing and effect, next to
  `QueryTotals` (`Trail.fs:816`, `:850`, `:869`).
- `src/Informedica.GenPRES.Client.Core/Models/TotalsDisplay.fs`: `substanceValue intake name`, after
  `substanceToField` (`TotalsDisplay.fs:63`): the text of the total of a substance without the norm, which the
  server writes after the value in brackets (`normText`, `src/Informedica.GenORDER.Lib/Totals.fs:342`). None for a
  total that is not calculated. The prototype stripped the norm with a regular expression over the joined text; the
  script checks how the server splits the text into items and drops the norm item instead, if it is one.
- `src/Informedica.GenPRES.Client/App.fs`: the effect `FetchPartTotals` calls `processTotals`
  (`App.fs:164`), and the member `PartTotals` of `INutrition` (`App.fs:621`).
- `src/Informedica.GenPRES.Client/AppEnv.fs`: `abstract PartTotals: NutritionPart -> Totals option` on
  `INutrition` (`AppEnv.fs:107`).
- Tests, moved from the script:
  - `tests/Informedica.GenPRES.Client.Core.Tests/Policies/NutritionPartPolicyTests.fs`: every nutrition category
    belongs to exactly one part.
  - `tests/Informedica.GenPRES.Client.Core.Tests/ClientTests.fs`: the query of a part holds only the plan orders
    and slots of its categories; None without orders in the part; a lanes step that changes the slots of one part
    queries only that part.
  - `tests/Informedica.GenPRES.Client.Core.Tests/StateMachines/LoaderMachineTests.fs`: an answer with an older
    number is ignored; a failed request clears the totals of that part only; None clears the totals of the part.
  - `tests/Informedica.GenPRES.Client.Core.Tests/Models/`: `substanceValue` without a norm, with a minimum and a
    maximum, with only a maximum, and for a total that is not calculated.

About 150 changed source lines. The script is deleted in this step.

### Step 2a: an enteral and a parenteral section with parts

For #2245. Client UI code. The summary bars keep their order chips until step 3.

- `src/Informedica.GenPRES.Client/Views/ParenteralNutrition.fs`:
  - the slot view (`ParenteralNutrition.fs:39`) shows a heading line with the name of the order and the remove
    button, through `Components.SectionHeading`, as `slotFrame` does for a flush
    (`src/Informedica.GenPRES.Client/Views/NutritionSlot.fs:1435`), in place of its collapsible panel
    (`ParenteralNutrition.fs:243-284`);
  - a part: one collapsible panel with the slots of one category, the order chips of each slot in its summary with
    `adminSummary`, as the enteral summary has, and the button that starts a slot of that category;
  - `Section` (`ParenteralNutrition.fs:291`): the heading with the print button, then the Lines section and the
    parts TPN, Lipids and Electrolytes/Glucose. The parts are not wrapped in an element of their own: a stacked
    summary bar stacks only below the bars in the same container (`Disclosure.stack`,
    `src/Informedica.GenPRES.Client/Components/Disclosure.fs:54`), and in a wrapper the parts slide over the enteral
    summary. The print keeps all parenteral orders and slots (`ParenteralNutrition.fs:322`).
- `src/Informedica.GenPRES.Client/Views/LinesNutrition.fs`: `Section` returns its panel without the heading
  (`LinesNutrition.fs:225`); the Parenteral heading stands above it.
- `src/Informedica.GenPRES.Client/Views/EnteralNutrition.fs`: the add button in a box, so it is as wide as its label,
  as in the parenteral parts (`EnteralNutrition.fs:339`).
- The gap between a summary bar and the content of its panel: `detailsPaddingTop = Some 1` in the enteral panel, the
  Lines panel and the parts (`EnteralNutrition.fs:388`, `LinesNutrition.fs:214`).
- `src/Informedica.GenPRES.Client/Views/Nutrition.fs`: the enteral section, a divider, the parenteral section; the
  comment of the module says so.

About 175 changed source lines.

### Step 2b: sticky section headings with a print button

For #2245, with the open points on the enteral print and the stacked bars.

- `src/Informedica.GenPRES.Client/Components/StickyHeading.fs`, new, after `Disclosure.fs` in the client fsproj: a
  heading that sticks to the top, with the class of a stacked summary bar, so the bars after it count its height,
  and its own top set by `Disclosure.stack` when its container changes height.
- `src/Informedica.GenPRES.Client/Components/Disclosure.fs`: `resizeObserver` (`Disclosure.fs:45`) is no longer
  private, so the sticky heading uses it.
- `src/Informedica.GenPRES.Client/Views/ParenteralNutrition.fs` and `EnteralNutrition.fs`: the heading row with its
  print button goes through `StickyHeading` (`ParenteralNutrition.fs:395`, `EnteralNutrition.fs:399`).
- The enteral print, as the maintainer decides; with the parenteral sheet reused, `ParenteralPrint.fs` moves before
  `EnteralNutrition.fs` in the client fsproj (`Informedica.GenPRES.Client.fsproj:66`, `:68`), and the enteral
  section prints the enteral orders of the plan and of its slots.

About 125 changed source lines with the parenteral sheet reused.

### Step 3: the daily totals in the summary bars

For #2244 and #2245, with the open point on the labels.

- `src/Informedica.GenPRES.Client/Views/NutritionSlot.fs`: a component that shows the totals of a part as chips,
  volume, energy, carbohydrate, protein and fat, each with `TotalsDisplay.substanceValue`. Each total takes a cell
  of a least width, also when it is not calculated, so the same total lines up in a column across the summary bars.
- The summary bars of the enteral panel (`EnteralNutrition.fs:347`), the Lines panel (`LinesNutrition.fs:162`) and
  the parenteral parts show the label and the totals of their part, in place of the order chips.
- Deleted, now without callers: `summaryOf` and `adminSummary` (`NutritionSlot.fs:620`, `:643`), and
  `FlushPolicy.summaryVariables` (`src/Informedica.GenPRES.Client.Core/Policies/FlushPolicy.fs:31`) with its tests
  (`tests/Informedica.GenPRES.Client.Core.Tests/Policies/FlushPolicyTests.fs:74`).
- With new Terms for the labels: the cases in `src/Informedica.GenPRES.Client.Core/Models/Terms.fs` and their rows in
  `data/localization/localization.tsv`.

About 140 changed source lines, of which about 60 are deleted.

### Step 4: the totals in two significant digits

GenORDER through a script, `src/Informedica.GenORDER.Lib/Scripts/TotalsPrecision.fsx`, with its tests. Tried in the
prototype on 2026-12-04, where a total such as 6,67 mL/kg/dag reads 6,7 mL/kg/dag. The precision applies wherever
the totals show: the summary bars, the totals table of the nutrition page and of the order plan, and the parenteral
print.

- `src/Informedica.GenORDER.Lib/Totals.fs`:
  - the value of a total in two significant digits, `ValueRange.toMarkdown 2` in place of `3` (`Totals.fs:541`);
  - the bounds of a norm in at least two significant digits, `boundText` with precision 2 in place of 3
    (`Totals.fs:337`), and its comment (`Totals.fs:333`).
- `tests/Informedica.GenORDER.Tests/TotalsSeverityTests.fs`: the tests of `normText` (`TotalsSeverityTests.fs:764`)
  expect the bounds in two significant digits: 2/3 and 4/3 as (0,67 - 1,3), and the test of three significant
  digits that are not rounded gets a norm of two. A new test checks the text of a total with a value of three
  significant digits, which shows in two. The script also finds the tests that hold the text of a total, if any.

About 5 changed source lines.
