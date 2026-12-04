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

- A total carries the text of its value and the text of its norm apart, from GenORDER through the contract to the
  client, so a summary bar shows the value without taking the text apart. Chosen by the maintainer on 2026-12-04.
- Each section heading sticks to the top of the page, stacked with the summary bars below it, on every screen size.
  Scrolled down, two headings and five summary bars can stack at the top; the maintainer accepted this on 2026-12-04.
- The parenteral heading keeps its print button, and the parenteral print also prints the flush orders, which now sit
  in the parenteral section. The enteral print is left out of this implementation plan and filed as #2250, because an
  enteral feeding needs a print sheet of its own; chosen by the maintainer on 2026-12-04.
- A slot of a parenteral part shows a heading line with its name and remove button, as a flush slot does, instead of
  a collapsible panel inside the panel of its part.
- The totals chips in a summary bar are labelled with five new localized terms, one each for volume, energy,
  carbohydrate, protein and fat, so the labels follow the language of the user. A chip shows no norm and no severity,
  because a norm applies to the totals of all the orders, not to the totals of a part. On a phone a summary bar shows
  its label and the volume chip only, so a stacked summary bar stays one line high. Chosen by the maintainer on
  2026-12-04.

## Confidence

Medium. The prototype builds without warnings and the client compiles with Fable. The maintainer checked the layout,
the sticky headings and the totals in the browser on 2026-12-04, with enteral, flush, TPN and lipid orders. The
prototype has no tests: it asked the server from the view, which step 2 replaces with code that Expecto can test.
The prototype's enteral print, on the parenteral sheet, was not looked at in the browser; it is left to #2250.

## Open points for the maintainer

- **How a total carries its value and its norm (step 1).** Today a total has one text block with the value and the
  norm (`IntakeTotal.Text`, `src/Informedica.GenORDER.Lib/Types.fs:841` and
  `src/Informedica.GenPRES.Shared/Types.fs:507`). The split can be two text blocks, the value and the norm, or a
  text block for the value and a plain text for the norm, which has no severity of its own. The steps write it as two
  fields, the value and the norm; their names and types are the maintainer's choice. The record type in GenORDER and
  in the contract cannot be shadowed in a script for the code compiled against it, as the cases of a union could not
  in the plan of #2227; either the script copies the functions that build and read a total with a copy of the type,
  or the maintainer allows the fields and their uses as a direct edit.
- **Where the totals of a part are asked (step 2).** The prototype calls the server from a React effect in the view,
  through two new members on `AppEnv.INutrition`, and hashes the query to see whether it changed. That puts a server
  call and its order of answers in the view, untested. Options:
  - a. The loader machine asks the totals of each part, as it asks the combined totals: `LoaderMachine` keeps a
    deferred answer and a query number per part, and `Client.transition` sends a new query when the query of a part
    changes (`Client.fs:677`). One request per part, five in all.
  - b. One request returns the totals of every part: the totals query gets the groups of categories and the answer a
    totals record per group. Changes the contract and the server.
  - c. As in the prototype, from the view.

  Recommended: a. It follows the combined totals, keeps the answers in order by query number, and is tested in
  Client.Core. Step 2 is written for a; b changes step 2 and adds a server step.
- **How a part is named in Client.Core (step 2).** A part can be a union case with its categories, or the list of
  its categories. The steps write it as a union `NutritionPart` in a new policy; the maintainer decides.

## Steps

Each step is one pull request within the limit of 200 changed source lines. Steps 3a, 3b and 4 are client UI code,
edited directly; steps 1, 2 and 5 change GenORDER or Client.Core and go through a script, with the open point on the
type change of step 1. Step 4 needs steps 1, 2 and 3a. Step 5 does not depend on the other steps, but it changes the
same lines of `Totals.fs` as step 1, so it goes after step 1.

### Step 1: a total carries its value and its norm apart

For #2244. GenORDER and Client.Core through a script, with the open point on the type change; the contract, the
server mapper and the client views with it. The page looks the same.

- `src/Informedica.GenORDER.Lib/Types.fs`: `IntakeTotal` (`Types.fs:841`) has the text of the value and the text of
  the norm in place of the text with both, with the comments of the fields.
- `src/Informedica.GenORDER.Lib/Totals.fs`:
  - where the totals are built (`Totals.fs:536-548`), the value and the norm (`normText`, `Totals.fs:342`) go to
    their own fields instead of one text; `toTotal` (`Totals.fs:308`) takes both, and its comment says so;
  - the Dto of a total (`Totals.fs:607-660`) carries both fields, to and from.
- `src/Informedica.GenPRES.Shared/Types.fs`: the contract `IntakeTotal` (`Types.fs:507`) gets the same fields.
- `src/Informedica.GenPRES.Server/ServerApi.Mappers.OrderContext.fs`: `total` and `totalBack`
  (`ServerApi.Mappers.OrderContext.fs:300`, `:311`) map both fields.
- `src/Informedica.GenPRES.Client.Core/Models/TotalsDisplay.fs`: `substanceToField` (`TotalsDisplay.fs:63`) is
  replaced by a function for the value and a function for the norm of the total of a substance, and
  `substanceSeverity` reads the severity of the value.
- The callers of `substanceToField`, which today take the last text item as the norm and the items before it as the
  value:
  - `src/Informedica.GenPRES.Client.Core/Policies/TotalsChangePolicy.fs:30-32`, which compares the values;
  - `src/Informedica.GenPRES.Client/Views/Totals.fs:569`, `:615`, the value and the norm columns of the totals
    table;
  - `src/Informedica.GenPRES.Client/Views/ParenteralPrint.fs:198`, `:207`, the totals of the print.
- Stored totals: an order plan stores its totals through the Dto. The application is in alpha with no stored data
  to keep, so the Dto changes without reading the old form.
- Tests, moved from the script:
  - `tests/Informedica.GenORDER.Tests/TotalsSeverityTests.fs`: the helper that builds a total
    (`TotalsSeverityTests.fs:166`) and the totals of `:1052`, `:1067` take both fields; a new test checks that a
    built total has the value without the norm and the norm in its own field, with a norm, with only a maximum and
    without a norm; the round trip of the Dto (`:1078`) keeps both fields.
  - `tests/Informedica.GenPRES.Server.Tests/MappersOrderContextTests.fs`: the totals of `:977` and `:1017` take both
    fields, and the round trip keeps them.
  - `tests/Informedica.GenPRES.Client.Core.Tests/Models/TotalsDisplayTests.fs:43-52`: the value and the norm of a
    substance, and an unknown substance.
  - `tests/Informedica.GenPRES.Client.Core.Tests/Policies/IntakePolicyTests.fs:236` builds a total with both fields.

About 70 changed source lines. The script is deleted in this step.

### Step 2: the totals of each part of the nutrition page

For #2244, with open point a. Client.Core through a script,
`src/Informedica.GenPRES.Client.Core/Scripts/NutritionPartTotals.fsx`, with its tests; the effect and the AppEnv
member in the client. Nothing changes on the page.

- `src/Informedica.GenPRES.Client.Core/Policies/NutritionPartPolicy.fs`, new, with its entries in the Client.Core
  fsproj and in `Scripts/load.fsx` after `FlushPolicy.fs`:
  - `NutritionPart`, the five parts of the table above;
  - `ofCategory category`, the part of a nutrition category, a match without a wildcard so that every category has a
    part;
  - `holds part context`, whether the order context belongs to the part;
  - `all`, the parts in the order of the page.
- `src/Informedica.GenPRES.Client.Core/Client.fs`:
  - `partTotalsQuery part state`, after `totalsQuery`: the query of `totalsQuery` with only the plan orders and the
    slots whose nutrition category is one of the part; None without an order plan or without orders in the part.
    The slot contexts that `totalsQuery` collects are taken out into one function that both use.
  - `Client.transition`, in the branch of a lanes step (`Client.fs:666`): for each part whose query changed, a
    `LoaderMsg.QueryPartTotals`.
  - `partTotals part state`: the totals of a part when loaded and while a newer request runs, as `nutritionTotals`
    (`Client.fs:270`) returns the combined totals; None before the first answer and after a failed request.
- `src/Informedica.GenPRES.Client.Core/StateMachines/LoaderMachine.fs`, after the combined totals
  (`LoaderMachine.fs:41`, `:100`, `:141`, `:166`, `:531`, `:750`):
  - the state `PartTotals: Map<NutritionPart, Deferred<Totals>>` and `PartTotalsQueryNumbers: Map<NutritionPart, int>`,
    empty in the initial state (`LoaderMachine.fs:206`);
  - the message `QueryPartTotals of NutritionPart * TotalsQuery option`, the landing
    `PartTotals of NutritionPart * number: int * from: OpenedToken option * Result<Reply<TotalsAnswer>, string[]>`
    and the effect `FetchPartTotals of NutritionPart * number: int * TotalsQuery`;
  - the transitions as for the combined totals: every query gets a new number per part, an answer with an older
    number is ignored, no query clears the totals of the part, a failed request clears them and reports the error;
  - a load `Load.PartTotals` in `LoaderState.readings` (`LoaderMachine.fs:231-245`), out while the totals of any
    part are asked, so the page can show that totals are out of date.
- `src/Informedica.GenPRES.Client.Core/Policies/BusyPolicy.fs`: `any` (`BusyPolicy.fs:49-56`) leaves out
  `Load.PartTotals`, as it leaves out the other totals loads, so the menu, the title bar and the patient panel stay
  enabled while the totals of a part are asked.
- `src/Informedica.GenPRES.Client.Core/Policies/ServerErrorPolicy.fs`: the error source `PartTotals`.
- `src/Informedica.GenPRES.Client.Core/Trail.fs`: the trail text of the new load (`Trail.fs:745`), error source
  (`Trail.fs:753-763`), message, landing and effect (`Trail.fs:816`, `:850`, `:869`). The matches of the load and the
  error source have no wildcard, so a new case without its text gives a build warning.
- `src/Informedica.GenPRES.Client/App.fs`: the effect `FetchPartTotals` calls `processTotals`
  (`App.fs:164`), and the member `PartTotals` of `INutrition` (`App.fs:621`).
- `src/Informedica.GenPRES.Client/AppEnv.fs`: `abstract PartTotals: NutritionPart -> Totals option` on
  `INutrition` (`AppEnv.fs:107`).
- Tests, moved from the script:
  - `tests/Informedica.GenPRES.Client.Core.Tests/Policies/NutritionPartPolicyTests.fs`: `all` lists every part once,
    a medication belongs to no part, and the TPN belongs to the TPN part only.
  - `tests/Informedica.GenPRES.Client.Core.Tests/ClientTests.fs`: the query of a part holds only the plan orders
    and slots of its categories; None without orders in the part; a lanes step that changes the slots of one part
    queries only that part; `partTotals` returns the totals when loaded and while a newer request runs, and None
    before the first answer and after a failed request.
  - `tests/Informedica.GenPRES.Client.Core.Tests/StateMachines/LoaderMachineTests.fs`: an answer with an older
    number is ignored; a failed request clears the totals of that part only; None clears the totals of the part;
    `Load.PartTotals` is out while the totals of a part are asked and not out once every part has its answer.
  - `tests/Informedica.GenPRES.Client.Core.Tests/MachinePolicies/BusyTests.fs`: `Load.PartTotals` does not make
    `any` true.

About 160 changed source lines. The script is deleted in this step.

### Step 3a: an enteral and a parenteral section with parts

For #2245. Client UI code. The summary bars keep their order chips until step 4.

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
    summary. The print is unchanged in this step: it prints the TPN, lipid and electrolyte/glucose orders
    (`ParenteralNutrition.fs:322`, `NutritionSlot.parenteral`, `NutritionSlot.fs:45`); step 3b adds the flushes.
- `src/Informedica.GenPRES.Client/Views/LinesNutrition.fs`: `Section` returns its panel without the heading
  (`LinesNutrition.fs:225`); the Parenteral heading stands above it.
- `src/Informedica.GenPRES.Client/Views/EnteralNutrition.fs`: the add button in a box, so it is as wide as its label,
  as in the parenteral parts (`EnteralNutrition.fs:339`).
- The gap between a summary bar and the content of its panel: `detailsPaddingTop = Some 1` in the enteral panel, the
  Lines panel and the parts (`EnteralNutrition.fs:388`, `LinesNutrition.fs:214`).
- `src/Informedica.GenPRES.Client/Views/Nutrition.fs`: the enteral section, a divider, the parenteral section; the
  comment of the module says so.

About 175 changed source lines.

### Step 3b: sticky section headings and the flushes in the parenteral print

For #2245. Client UI code. Line numbers in this step are from `master` at `1a30a27e`, after step 3a.

- `src/Informedica.GenPRES.Client/Components/StickyHeading.fs`, new, after `Disclosure.fs` in the client fsproj: a
  heading that sticks to the top, with the class of a stacked summary bar, so the bars after it count its height,
  and its own top set by `Disclosure.stack` when its container changes height.
- `src/Informedica.GenPRES.Client/Components/Disclosure.fs`: `resizeObserver` (`Disclosure.fs:45`) is no longer
  private, so the sticky heading uses it.
- `src/Informedica.GenPRES.Client/Views/ParenteralNutrition.fs`: the heading row with its print button goes through
  `StickyHeading` (`ParenteralNutrition.fs:456`).
- `src/Informedica.GenPRES.Client/Views/EnteralNutrition.fs`: the heading goes through `StickyHeading`
  (`EnteralNutrition.fs:402`), without a print button; the enteral print is #2250.
- The parenteral print also prints the flush orders of the plan and of the Lines slots: the orders it takes
  (`ParenteralNutrition.fs:384`) are those of `NutritionSlot.parenteral` (`NutritionSlot.fs:45`) and of the two flush
  categories. The print sheet prints the orders it is given, without filtering them again by
  `NutritionSlot.parenteral` (`src/Informedica.GenPRES.Client/Views/ParenteralPrint.fs:53`). The print sheet lists the components, the total volume, the rate and the time of each order; for a
  discontinuous flush the rate and the time are those the order has.

About 110 changed source lines.

### Step 4: the daily totals in the summary bars

For #2244 and #2245.

- `src/Informedica.GenPRES.Client/Views/NutritionSlot.fs`: a component that shows the totals of a part as chips, volume,
  energy, carbohydrate, protein and fat, each with the value of the total from `TotalsDisplay` (step 1), without the
  norm or its severity. The cells of the totals share the width of the summary bar after its label equally, also for a
  total that is not calculated, so the same total lines up in a column across the summary bars. On a phone the component
  shows the volume only.
- The summary bars of the enteral panel (`EnteralNutrition.fs:347`), the Lines panel (`LinesNutrition.fs:162`) and
  the parenteral parts show the label and the totals of their part (`INutrition.PartTotals`, step 2), in place of
  the order chips.
- Deleted, now without callers: `summaryOf` and `adminSummary` (`NutritionSlot.fs:620`, `:643`), the component
  `AdministrationSummary` (`src/Informedica.GenPRES.Client/Components/AdministrationSummary.fs`) that only `summaryOf`
  used, and `FlushPolicy.summaryVariables` (`src/Informedica.GenPRES.Client.Core/Policies/FlushPolicy.fs:31`) with its
  tests (`tests/Informedica.GenPRES.Client.Core.Tests/Policies/FlushPolicyTests.fs:74`).
- The labels: five new Terms cases in `src/Informedica.GenPRES.Client.Core/Models/Terms.fs`, with their rows in
  `data/localization/localization.tsv`.

About 130 changed source lines, of which about 60 are deleted.

### Step 5: the totals in two significant digits

For #2245. GenORDER through a script, `src/Informedica.GenORDER.Lib/Scripts/TotalsPrecision.fsx`, with its tests.
Tried in the prototype on 2026-12-04, where a total such as 6,67 mL/kg/dag reads 6,7 mL/kg/dag. The precision applies
wherever the totals show: the summary bars, the totals table of the nutrition page and of the order plan, and the
parenteral print.

- `src/Informedica.GenORDER.Lib/Totals.fs`:
  - the value of a total in two significant digits, `ValueRange.toMarkdown 2` in place of `3` (`Totals.fs:541`);
  - the bounds of a norm in at least two significant digits, `boundText` with precision 2 in place of 3
    (`Totals.fs:337`), and its comment (`Totals.fs:333`).
- `tests/Informedica.GenORDER.Tests/TotalsSeverityTests.fs`: the tests of `normText` (`TotalsSeverityTests.fs:764`)
  expect the bounds in two significant digits: 2/3 and 4/3 as (0,67 - 1,3), and the test of three significant
  digits that are not rounded gets a norm of two. A new test checks the value of a total with three significant
  digits, which shows in two. The script also finds the tests that hold the text of a total, if any.

About 5 changed source lines.
