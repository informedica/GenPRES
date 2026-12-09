# Implementation plan for issue #2360: refuse solution, renal and form route rules with a bad range

2026-12-09. Drafted for review. Function names and line numbers are from `master` at `a488af33`.

## Problem description

At load, only the dose rules are checked for their ranges. `DoseRuleData.rangeProblems`
(`src/Informedica.GenFORM.Lib/DoseRuleData.fs:820`) finds a negative value, a value of 0 in a `Max` column and a `Min`
value greater than the `Max` value. `DoseRuleData.refusals` (line 873) and `checkRules` (line 938) then leave out the
rule with a message.

The solution rules, the renal rules and the form route limits have no such check. A `Max` value of 0 in a dose,
volume, dilution or form route range becomes an inclusive maximum of 0 on an order variable (`Constraints.setMinMax`
calls `setMax`, which does not check for 0; the form route limits become inclusive at `DoseRule.fs:419`). An order
variable holds positive values only, so the solver leaves no valid value, and nothing at load reports the rule. A
relative renal rule multiplies the dose limits of the dose rule by its values (`RenalRule.fs:551`), so a factor of 0
in a `Max` column gives a dose maximum of 0 in the same way.

The patient ranges never reach an order variable: Age, Weight and GestAge of a solution rule and Age and GFR of a
renal rule only decide which patients the rule applies to. A `Max` of 0 in a patient range makes a rule that fits no
patient, and a `Min` above the `Max` does the same. The maximum of the GestAge range of a solution rule is exclusive
(`fromTupleInclExcl`, `SolutionRule.fs:574`), the other maximums are inclusive.

A `Min` value of 0 is valid: `Constraints.excludeZero` makes an inclusive minimum of 0 exclusive.

Today a min above the max is reported only as a warning for the solution rules (`SolutionRule.invertedRanges`,
line 706, in `Keys.ruleChecks` at `Resources.fs:777`). The live rules have no such values, so no order is affected
now.

## Approaches considered

For the solution rules:

1. Leave out the solution rule and the dose rules it applies to, each with a message, as a refused renal rule does
   (`RenalRule.withoutRefused`, line 672).
2. Leave out only the solution rule. Its dose rules then make orders without the dilution and volume limits of the
   rule.
3. Report a warning only, as `invertedRanges` does now.

For the form routes:

1. Leave out the dose limits of the row with a message, and keep the row.
2. Leave out the whole row with a message.
3. Report a warning only.

## Chosen approach

Decided by the maintainer on 2026-12-09:

- **Renal rules:** a renal rule with a bad range is refused through the existing refusal path, so the dose rules it
  applies to are left out with it.
- **Solution rules:** approach 1. The solution rule and the dose rules it applies to are left out, each with a
  message. No order is made without the dilution limits of its solution rule.
- **Form routes:** approach 2. The whole form route row is left out, and the dose rules of that form and route are
  left out with it, with a message that counts them. No order is made without the settings of its form route.
- **The shared check:** `rangeProblems` moves to the `MinMax` module in `Utils.fs` (line 201), next to
  `MinMax.invertedRanges`. `Mapping.fs` compiles before `DoseRuleData.fs`, so the form route check cannot reach the
  function where it is now.
- **Value lists:** a negative value in `Volumes` or `Quantities` of a solution rule, or in `Freqs` of a renal rule,
  also refuses the rule. A 0 in these lists is left out since #2361. Without the check, the order fails with an error
  while its constraints are set: `Constraints.setValues` calls `ValueSet.create` (`Variable.fs:975-986`), which
  raises `ValueRangeNegativeValue` for a negative value. The lists reach `setValues` through `Medication.fs:1311`
  (Quantities), `:1068` and `:1624` (Volumes) and `:1790` (Freqs).
- **The old warning:** `SolutionRule.invertedRanges` is deleted in step 2, because after the refusal it can never
  report anything.
- **The products of a refused form route row** load without the settings of the row. The form route rows also
  reach the products: `Product.fromGenPresProducts` gets `Keys.formRoutes` (`Resources.fs:668-677`), uses it to
  decide whether a product must be reconstituted (`Product.fs:615`) and reads the other settings of the row
  (`Product.fs:678`). `Resources.fs:863` also exposes the form routes as `FormRoutes`. The dose rules of the row are
  left out, so no order is made from them; the products still reach the code that uses products besides those
  dose rules.
- **The pH range** (`MinPh`, `MaxPh`) of a solution rule is not checked: it never becomes a limit on an order.
- **Split:** one step per rule kind, each step one pull request.

A bad range is the same in every rule kind as in the dose rules: a negative value in a `Min` or `Max` column, a value
of 0 in a `Max` column, or a `Min` value greater than the `Max` value. A `Min` of 0 and a `Min` equal to the `Max`
are valid.

## Confidence

Medium. The checks repeat the dose rule checks, which are tested. The new refusals change which rules load: a
refused form route row leaves out every dose rule of its form and route.

## Steps

Each step is prototyped in a script with its Expecto tests first, reviewed, and then migrated.

### Step 1: renal rules

- Move `rangeProblems` from `DoseRuleData.fs` to the `MinMax` module in `Utils.fs`. `DoseRuleData.rangeRefusals`
  calls it there; the dose rule tests (`tests/Informedica.GenFORM.Tests/Tests.fs:10224`) pass unchanged.
- Add `RenalRule.rangeRefusals`. Each row of a renal rule group is checked:
  - for the rule: the patient ranges `Age` and `GFR`, the dose interval `Int` and the values in `Freqs`. `Int` is
    the interval between doses, not an integer: the range takes the name of the sheet columns `MinInt` and
    `MaxInt`, so the messages name those columns, as the dose rules do. The rows of a rule can differ in these
    values: the group key (`RenalRule.fs:171-188`) leaves out an interval without a unit and frequencies without a
    unit, and truncates the GFR to an integer. Each row is therefore checked, and a reason that several rows give
    is given once, so the refusal does not depend on the order of the rows;
  - for the row: `Qty`, `QtyAdj`, `PerTime`, `PerTimeAdj`, `Rate` and `RateAdj`.

  The check covers every row, the relative rows too: a relative row holds factors in the same columns, and a factor
  of 0 in a `Max` column gives a dose maximum of 0.
- `RenalRule.checkedGroups` (line 318) adds `rangeRefusals` to `unitRefusals`. `map`, `refused` and
  `withoutRefused` stay as they are, so a renal rule refused for its range leaves out its dose rules with a message,
  as a renal rule refused for its units does now.
- Tests: a renal rule with a negative value, a `Max` of 0, and a `Min` above the `Max` is refused, both for a
  replacing row and for a relative row; so is a rule with a negative value in `Freqs`. A rule with a `Min` of 0 or a
  `Min` equal to the `Max` loads. A refused rule leaves out its dose rules.

### Step 2: solution rules

- Add `SolutionRule.rangeRefusals` over the rows of a rule, grouped by `RuleId`:
  - once for the rule: the patient ranges `Age`, `Weight` and `GestAge`, the ranges `Dose`, `Vol`, `VolAdj`, `Perc`
    and `Drip`, and the values in `Volumes`. These columns are in `ruleKeyFields` (`SolutionRule.fs:200-245`), so
    every row of a rule has the same values;
  - for each row: `Qty`, `QtyAdj` and `Conc`, and the values in `Quantities`: the dilution limits that differ per
    row (`dataIdFields`, line 273).
- Add `SolutionRule.refused`, which returns each refused solution rule with its reasons, as `RenalRule.refused`
  does. `SolutionRule.map` leaves out the rows of a refused rule.
- Add `SolutionRule.withoutRefused`, which leaves out the dose rules that a refused solution rule applies to
  (`appliesToDoseRule`, line 918), with one warning per refused solution rule that counts the dose rules left out.
- `Resources.fs`: a new key `refusedSolutionRules`, and the `doseRules` loader (line 683) calls
  `SolutionRule.withoutRefused` next to `RenalRule.withoutRefused`.
- Delete `SolutionRule.invertedRanges` (line 706), its line in `Keys.ruleChecks` (`Resources.fs:777`) and its two
  tests (`Tests.fs:11920` and `:11930`).
- Tests: a solution rule with a bad range is left out, with a message, and so is a rule with a negative value in
  `Volumes` or `Quantities`; the dose rules it applies to are left out; other dose rules of the same generic load. A
  rule with a `Min` of 0 loads.

### Step 3: form routes

- Add `Mapping.formRouteRefusals` over the form route rows: the ranges `DoseQty` and `DoseQtyKg` from the values of
  `MinDoseQty`, `MaxDoseQty`, `MinDoseQtyPerKg` and `MaxDoseQtyPerKg`. The limits are read when the dose unit, or
  else the unit, resolves (`Mapping.fs:241-276`), so a row with a unit but without a dose unit has limits too.
- `Resources.fs`: the `formRoutes` loader (line 522) keeps only the rows without refusals, and a new key
  `refusedFormRoutes` holds each refused row with its reasons, as `refusedRenalRules` does.
- Add a function that leaves out the dose rules of a refused form route row, matched as `DoseRule.addFormLimits`
  (`DoseRule.fs:384`) matches a form route to a dose rule: by route, form and the form unit of the products of the
  dose rule (`Mapping.filterFormRoutes`, `Mapping.fs:294-313`). A dose rule whose products have no single form unit
  matches every unit (`DoseRule.fs:404-407`). The warning is one per refused row and counts the dose rules left
  out. It needs `DoseRule`, so it goes in a file that compiles after `DoseRule.fs`. The `doseRules`
  loader calls it next to `RenalRule.withoutRefused`.
- Tests: a form route row with a negative limit, a `Max` of 0 and a `Min` above the `Max` is left out with a
  message; a row with a unit but without a dose unit and a bad limit is left out too; a row with a `Min` of 0 loads.
  The dose rules of a refused row are left out; the dose rules of another form, route or form unit load. The
  products of a refused row load, without the settings of the row.
