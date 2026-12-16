# Implementation plan for issues #2529 and #2190: the totals as the items of the Totals rules, each with the unit of its rule

2026-12-16. Drafted for review. Function names are from `master` at `7f0eb64e`. The code was prototyped first in the
worktree `GenPRES-2529-total-items`, which is based on `f16242e9`; the commits between the two touch no code of this
plan. This plan migrates that prototype.

## Problem description

**#2529.** The client writes a fixed unit after the norm of a total, on the parenteral print
(`ParenteralPrint.fs`, `totalsRows`) and in the title of the dialog that adjusts a norm (`Views/Totals.fs`,
`normEditor`). The unit comes from `TotalsDisplay.intakeRows` (`src/Informedica.GenPRES.Client.Core/Models/TotalsDisplay.fs`),
not from the Totals rule that applies to the patient, so a norm can be shown in a unit other than the unit it is
checked in. `IntakeTotal` in the contract holds no unit, so the client cannot know the unit of the rule.

**#2190.** Which totals exist is data, but the code repeats the list of totals as a record with 17 fields, `Totals`,
in GenORDER (`Types.fs`), in its Dto (`Totals.Dto.Dto`, `toDto`, `fromDto`), in the contract (`Types.fs` and
`Totals.empty` in `Models.fs`), in the two server mappers (`ServerApi.Mappers.OrderContext.fs`, `totals` and
`totalsBack`) and in the client (`TotalsDisplay.intakeRows` and `substanceToTotal`). `Totals.getTotals` fills each field
from the Totals rule with a name written in the code. A rule with another name is calculated and then left out
without a message, and the client holds its own spelling of the names, labels and units.

## Requirements

SSRS_GUI_TPN_002 (#2529 and #2190), SSRS_GUI_PLAN_007 (#2190).

## Approaches considered

1. Fix #2529 alone: add the unit of the rule to `IntakeTotal` and show it. The fixed list of #2190 stays.
2. Carry each total with the name of its rule, and keep the names the client treats on its own (volume and the
   macronutrients) as text in the client.
3. A union `TotalItem` that tells what a total is, read from a new column of the Totals rules, in every layer; the
   totals become a list of the totals of the rules that apply to the patient, each with its item, label and unit.

## Chosen approach

Approach 3, as the user decided it for the prototype (2026-12-16):

- **`TotalItem`** with the cases `Volume`, `Energy`, `Carbohydrate`, `Protein`, `Fat`, `Micronutrient of name` and
  `Excipient of name`, the name being the Name of the Totals rule. It is declared in GenFORM (`Types.fs`), aliased in
  GenORDER, and declared again in the contract (`Shared/Types.fs`), with mappers in the server.
- **Two new columns of the Totals rules**: `Item`, which sets the case, and `Label`, the text shown for the total;
  an empty Label shows the Name. The code reads no Name of a Totals rule.
- **The columns IsNutr, IsMicr and IsExc stay.** A rule whose x in these columns does not mark the kind of its Item
  gives a Warning at load; the rule is kept. A rule with an empty or unknown Item is left out with a Warning that names
  the row and the value. `TotalsData.Kind` goes; the kind follows from the item.
- **`IntakeTotal` carries the item, the label and the unit** per kg per time of the rule, as text, filled by the
  server. The client shows the label and the unit of the total.
- **`Totals` becomes a list of `IntakeTotal`**, in GenORDER and in the contract, with the totals of every rule that
  applies to the patient: the first rule for each name counts. Volume, energy, carbohydrate, protein and fat come
  first, in that order, then the micronutrients and excipients in the order in which their name first appears in the
  rules. A total that is not calculated is not in the list.
- **The totals view** puts at most 5 totals in a column: the macronutrients in their own columns, then the
  micronutrients followed by the excipients.
- **The stored order plan** keeps its JSON structure version: there are no stored plans to migrate, so the fixture
  `order_plan_v24.json` changes in place to the new shape of the totals. The Dto of a total stores the name of a
  micronutrient or an excipient in a field of its own, `Name`, next to `Item`.
- **A total without a Totals rule** is no longer shown; it returns when the maintainer adds a rule for it.

## Confidence

High. The user checked the prototype in the app. The prototype builds; the server tests pass, except the GenFORM and ZForm tests that need the G-Standaard files
under `data/zindex`, which the prototype worktree does not have. `CheckCodeStyle.fsx` finds nothing new, and 18
baseline entries of the old `Totals.Dto.Dto` go. New tests cover the reading of Item and Label, an unknown Item, an
Item that does not match IsNutr, IsMicr and IsExc, a micronutrient that the code does not name, the unit of the rule,
the order of the totals and the round trip of the Dto.

## Open points for the user

None. The review of the prototype (2026-12-16) is in the prototype: `calc` returns the totals without a name,
`totalsRow` reads the row as a value, `TotalsDisplay` uses `Totals.tryFind`, the view names `key` and `totalLabel`,
and `TotalItem.kind` sits next to the type in GenFORM `Types.fs`.

## Steps

Each step is one pull request with its tests moved from the prototype. The line counts are estimates of the added and changed
lines of shipped code under `src/`; deleted lines and pure refactors do not count against the 200-line limit, and a
pull request with many deleted lines says so in its body. Every step changes the server tests that build totals; `dotnet run servertests` runs in full before each
pull request.

### Step 1: the Item and Label columns of the Totals rules (genform)

About 200 lines. Addresses #2190.

- `Types.fs`: the union `TotalItem`, after `TotalKind`, and a module `TotalItem` with `kind`; `TotalsData` gains `Item` and `Label` with their `///` column
  comments, loses `Kind`, and gets `[<RequireQualifiedAccess>]`, so its field `Label` does not take over the inference
  of `_.Label` on other records; the remarks on the record name the Item rule. `MessageKind.TotalsRowKindNotItem`.
- `Mapping.fs`: a module `TotalItem` with `tryParse`, which reads the Item column; `TotalsRowError` becomes `TotalsRowIssue` with the
  cases `UnknownItem` (the rule is left out) and `KindNotItem` (the rule is kept); the record `TotalsRow`; `totalsRow`,
  which reads every column into a row before it reads the item, `totalsRowWarning` and `validTotals` as in the
  prototype. `markedKinds` and `kindIssue` replace `totalKind`.
- `MessageContent.fs`: the heading of `TotalsRowKindNotItem`. `Resources.fs`: the type of `Keys.totalsRows`.
- GenORDER `Totals.fs`: `toTotal` and `getTotals` take the kind from `row.Item` with `TotalItem.kind` in place of `row.Kind`, so the build
  stays green; `IntakeTotal.Kind` stays until step 2.
- `Scripts/NutritionTotals.fsx`: `Table.columns` leaves out the excipients by the kind of `t.Item` in place of
  `t.Kind`. The script is not compiled, so the build does not show it.
- Tests: `tests/Informedica.GenFORM.Tests/Tests.fs`, the column contract with Item and Label and the tests of the
  rows; the GenORDER tests that build a `TotalsData`.

### Step 2: the item, label and unit of a total (genorder, api, server, client)

About 170 lines. Closes #2529.

- GenORDER `Types.fs`: the alias `TotalItem`; `IntakeTotal` gains `Item`, `Label` and `Unit` and loses `Kind`;
  `DtoError.UnknownTotalKind` becomes `UnknownTotalItem`.
- GenORDER `Totals.fs`: `toTotal` fills the item and label of the rule and the unit per kg per time with
  `ValueUnit.unitToReadableDutchString`; `TotalDto` gains `Item`, `Name`, `Label` and `Unit` and loses `Kind`;
  `itemToString`, `itemName` and `itemFromString` replace `kindToString` and `kindFromString`; `totalToDto` writes the
  item and its name, and `totalFromDto` reads the item from `Item` and `Name`.
- Contract `Types.fs`: the union `TotalItem`; `IntakeTotal` gains `Item`, `Label` and `Unit` and loses `Kind`.
  `Models.fs`: the module `TotalItem` with `kind`.
- Server `ServerApi.Mappers.OrderContext.fs`: `totalItem` and `totalItemBack` replace `totalKind` and `totalKindBack`;
  `total`, `totalBack` and the text of `UnknownTotalItem`. The fixture `order_plan_v24.json` changes in place;
  `jsonVersion` stays 24.
- Client.Core `TotalsDisplay.kindColumns`: the kind of a total from its item, with `TotalItem.kind`.
- Client: `ParenteralPrint.fs` and the norm dialog in `Views/Totals.fs` write the unit of the total after the norm,
  in place of the unit of `intakeRows`.
- Tests: the GenORDER tests of the Dto and of the totals; the server tests of the mappers, the stored plan and the
  fixtures; `TotalsDisplayTests.fs` for the columns.

### Step 3: the item functions of the totals, and the print by item (client)

About 120 lines. Addresses #2190.

- Contract `Models.fs`: `Totals.tryFind`, which finds a total by its item, and a function that gives the totals of
  the record as a list, which step 6 removes.
- Client.Core `TotalsDisplay.fs`: the functions that take a `TotalItem`, each through `Totals.tryFind` (`itemLabel`, `itemUnit`, `itemValue`,
  `itemNorm`, `itemSeverity`, `itemState`, `itemIsCustom`, `key`), with `shownItems` and `customLabels`. They are
  added next to the functions that take a substance name, which the totals view and the nutrition summary still call
  until step 4.
- Client: `ParenteralPrint.fs` shows the totals by item, each with its label and the unit of the total.
- Tests: the Client.Core tests of the new functions.

### Step 4: the totals view and the nutrition summary by item (client)

About 190 lines, and about 100 deleted. Addresses #2190.

- Client.Core `TotalsDisplay.fs`: `kindColumns` takes the items, with `maxColumnRows`; `remainingVolumeText` takes the
  unit of the volume total. `TotalsChangePolicy.changedItems` gives the changed items.
- Client: `Views/Totals.fs` keeps the item of a row, the flashed items and the edited item, and shows the label of a
  total with `totalLabel`, which replaces `nameLabel`; the key of a row is `TotalsDisplay.key`. `TotalIcon.ofName` becomes `ofItem`. `NutritionSlot.fs` builds the chips of the summary by item.
- Client.Core `TotalsDisplay.fs`: `intakeRows`, `substanceToTotal`, `substanceValue`, `substanceNorm`,
  `substanceSeverity`, `substanceState`, `substanceIsCustom`, `substanceKind` and `customSubstances` go, with their
  tests; after this step nothing calls them.
- Tests: the Client.Core tests of `kindColumns`, `remainingVolumeText`, `TotalsChangePolicy` and the policies and
  machines that build totals.

### Step 5: the totals of every rule that applies to the patient (genorder)

About 160 lines. Addresses #2190.

- GenORDER `Totals.fs`: `calc` takes the item, with volume as the volume of the orders, and returns the total per
  time and per kg per time as an option, without a name; `highestVolumePerKg` calls it with the item `Volume`; `volumeRow` finds the volume rule by its item; `itemOrder`. A new function gives a
  total for every rule that applies to the patient, the first rule for each name, sorted by `itemOrder`, as in the
  prototype's `getTotals`. `getTotals` still returns the record: it fills each field from that list by the name of the
  rule, with the names it has today.
- Tests: the GenORDER tests of `calc`, `volumeRow`, `itemOrder` and the new function, with a micronutrient that the
  code does not name.

### Step 6: the totals as a list (genorder, api, server, client)

About 30 lines, and about 300 deleted: the 17-field record and its 17-line mappings. Closes #2190.

- GenORDER `Types.fs` and contract `Types.fs`: `Totals` becomes a list of `IntakeTotal`; `Totals.empty` is the empty
  list in GenORDER and in `Models.fs`, and the list function of step 3 goes. `getTotals` returns the list of step 5,
  and the record with its names goes.
- GenORDER `Totals.fs`: `Totals.Dto.Dto` becomes an array of `TotalDto`, read with `Nested.items`.
- Server: `totals` and `totalsBack` map the list. The fixture `order_plan_v24.json` changes in place to an array of
  totals; `jsonVersion` stays 24.
- `scripts/CheckCodeStyle.baseline.tsv`: `dotnet fsi scripts/CheckCodeStyle.fsx --prune-baseline` removes the 18
  entries of `Totals.Dto.Dto` and its fields, which no longer match a finding.
- Tests: the GenORDER tests of the totals (`Tests.fs`, `OrderPlanTests.fs`, `TotalsGestAgeTests.fs`,
  `TotalsGolden.fs`, `TotalsRemainingVolumeTests.fs`, `TotalsSeverityTests.fs`); the server tests of the mappers, the
  stored plan and the fixtures; the Client.Core tests that build totals.

After step 6, #2529 and #2190 are closed and the prototype worktree and its branch are removed.
