# Implementation plan for issues #2227, #2232 and #2233: a Lines section with flush orders on the nutrition page

2026-12-03. Drafted for review. Line numbers are from `master` at `62320030`. This implementation plan migrates the
prototype in the worktree `GenPRES-2227-lines-flush`, branch `proto/2227-lines-flush`, which is not committed.

## Problem description

The nutrition page has an Enteral and a Parenteral section. The flushes of lines cannot be ordered there: there is no
category for them, so their volume is not composed and shown next to the other fluid orders (#2227). There are two
kinds of flush: a continuous flush of an arterial line or a central venous line, and discontinuous flushes of a
peripheral venous line. A patient can have more than one flush of each kind, one for each line.

The prototype showed that two changes in GenFORM are needed before a flush order can be made:

- **A route the G-Standaard does not list (#2232).** A dose rule finds its products by its component, on the route of
  the dose rule (`DoseRuleLoader.candidateProducts`, `src/Informedica.GenFORM.Lib/DoseRuleLoader.fs:17`, and
  `Product.filter`). A medication product takes its routes only from the G-Standaard
  (`src/Informedica.GenFORM.Lib/Product.fs:652`). A flush of an arterial line has the route INTRA-ARTERIEEL, which no
  heparine product in the G-Standaard has, so the dose rule gets no products and the order has no composition.
- **A dose rule without limits of its own (#2233).** A flush runs at a fixed volume per hour, at a fixed
  concentration. Those limits belong to the solution rule: the drip rate sets the rate of the whole order
  (`Medication.addSolutionRule`, `src/Informedica.GenORDER.Lib/Medication.fs:1053`), and the substance concentration
  turns that rate into the dose of the substance. A dose rule without limits is kept only when a solution rule
  limits every component with a maximum quantity or a list of quantities (`SolutionRule.canLimitComponent`,
  `src/Informedica.GenFORM.Lib/SolutionRule.fs:1034`, and `PrescriptionRule.limitsComponent`,
  `src/Informedica.GenFORM.Lib/PrescriptionRule.fs:251`). A substance concentration does not count, so the dose
  rule is left out. The same check also keeps a continuous dose rule without a rate when its solution rule has a
  component quantity but no drip rate, so nothing bounds the rate of that order.

## Approaches considered

For a product on a route the G-Standaard does not list:

1. The dose rule takes a route the products have, such as INTRAVENEUS. Rejected: the order then carries the wrong
   route.
2. A virtual product, a parenteral row of the Formulary with the component as its generic. Rejected: a virtual product
   carries only the nutrient columns as substances (`Product.getAdditionalSubstances`), so it cannot hold heparine
   in IE/mL.
3. The Routes column of a medication row in the Formulary adds routes to the G-Standaard product. Chosen by the
   maintainer on 2026-12-03.

For the rate and the amount of a flush:

1. A rate limit on the component in the dose rule. Rejected: a component-based rate limits the rate of the stock
   product, not of the flush. In the prototype, 1 mL/uur of heparine 100 IE/mL diluted to 5 IE/mL gave a flush of
   20 mL/uur.
2. The drip rate of the solution rule for the rate, and a second solution rule row with a quantity of the component
   for the amount. Rejected: that row repeats what the substance concentration and the volume already fix.
3. The drip rate of the solution rule for the rate, and a substance concentration in a bounded volume accepted as a
   limit of the component. Rejected: a concentration in a bounded volume bounds the quantity in the preparation, not
   the dose. For a continuous dose it would keep a dose rule whose rate nothing bounds.
4. A dose rule with one component and no substance limits applies its component limit to the orderable, and the
   solution rule only dilutes. Rejected: the code cannot tell a limit of the component from a limit of the orderable.
   In the rules of 2026-12-03, ten dose rules of that shape with a diluting solution rule have a limit in mL that
   means mL of the stock product (NICU mix, fytomenadion, alcohol and protamine); their dose would change. It also
   moves the change into the order calculation in GenORDER.
5. A solution rule keeps a dose rule without limits only when it determines the dose that the dose rule leaves out,
   by the dose type of the dose rule: for a continuous dose, a maximum drip rate with a component quantity or a
   maximum substance concentration; for any other dose, a component quantity, or a maximum substance concentration
   in a bounded volume. Chosen by the maintainer on 2026-12-03, with the names `canLimitComponentDose`,
   `limitsComponentDoseBySubstanceConcentration` and `limitsComponentDose`.

For the categories, two cases `ContinuousFlush` and `DiscontinuousFlush` of `NutritionCategory`, as #2227 names
them. An order gets its category from the rule set that names its indication and allows its generic
(`OrderCategory.ofRuleSets`, `src/Informedica.GenORDER.Lib/OrderPlan.fs:260`), so no other server logic is needed.

## Chosen approach

- GenFORM adds the routes of the Formulary row of a medication product to its G-Standaard routes (#2232).
- GenFORM keeps a dose rule without limits only when a solution rule determines the dose that the dose rule leaves
  out, while the rules load and for a patient: a maximum drip rate for a continuous dose, and a component quantity
  or a maximum substance concentration as the amount (#2233).
- The two categories go through every layer that lists the nutrition categories: GenFORM, GenORDER, the contract,
  the server and the client.
- The client shows a Lines section at the top of the nutrition page, before the Enteral section. Each flush shows
  its fields on one row, in the columns of the enteral section:

  | Order | Column 1 | Column 2 | Column 3 | Column 4 |
  |---|---|---|---|---|
  | Continuous flush | name | rate | (empty) | quantity per kg/day |
  | Discontinuous flush | name | frequency | quantity | quantity per kg/day |

  The section has a button for each kind of flush. Each click starts a new slot: `LanesMsg.StartSlot`
  (`src/Informedica.GenPRES.Client.Core/Lanes.fs:228`) gives every slot its own id, so more than one flush of a kind
  needs no change in Client.Core.
- The flushes count in the volume totals with no code change: `OrderContext.totalsFor`
  (`src/Informedica.GenORDER.Lib/OrderContext.fs:2100`) counts every order whose route and form are marked Totals,
  whatever its category.

The rule content of the flushes, the rule sets, dose rules, solution rules and Formulary routes, is maintained in the
sheets and is not part of this implementation plan.

## Confidence

High. The prototype builds without warnings and the client compiles with Fable. Its tests pass: GenFORM 2177,
GenORDER 1816, Server 3393 and Client.Core 1582. With the new code disabled, the new tests of #2232 and #2233 fail.
With the rules of 2026-12-03, the condition of step 2 drops no dose rule that is kept today: 18115 dose rules load,
and the same six dose rules without limits are kept, five timed Na/K samenstelling rules and the arterial line
flush. The
maintainer checked a continuous flush of an arterial line in the browser on 2026-12-03: it runs at the drip rate of
the solution rule. A discontinuous flush was not tried in the browser.

## Open points for the maintainer

- **Script-first for the categories (step 3).** Step 3 adds two cases to `NutritionCategory` in GenFORM and in the
  contract, and every exhaustive match follows them. A script cannot shadow a union type for the code that is
  compiled against it, so a script can only test the matches it copies. Either step 3 goes through a script that
  copies the changed functions with their own copy of the type, or the maintainer allows the cases and their matches
  as a direct edit, as for a plain Terms case.
- **The size of step 4.** The new view `LinesNutrition.fs` is 312 lines, above the limit of 200 changed source lines.
  The slot view of a flush repeats much of the slot view of a feeding in `EnteralNutrition.fs`: the filters, the
  remove button, the heading and the prescribe bar. Possible splits:
  - a. Step 4a moves the shared parts of the enteral slot view to `NutritionSlot.fs`, as a refactor of the enteral
    section; step 4b adds the Lines section on top of them.
  - b. Step 4a adds the Lines section with its slots; step 4b adds the summary of the section.
  - c. One pull request with the limit waived.

  The maintainer chose a.
- **The order of the steps.** Steps 1 and 2 do not depend on steps 3 and 4, or on each other. A flush order needs all
  four before it works.
- **The rule set check (#2231).** The check of the rule sets warns about a dose rule generic, which needs no product,
  and is silent about a component without a product on its route. It is a separate fix, not a step of this
  implementation plan.

## Steps

Each step is one pull request within the limit of 200 changed source lines, unless the open points decide otherwise.

### Step 1: a Formulary row adds routes to a G-Standaard product

For #2232. GenFORM, with its tests, through a script.

- `src/Informedica.GenFORM.Lib/Product.fs`: a new function `routes routeMapping fpOpt gp`, before `map`, returns the
  routes of the G-Standaard followed by the routes of the Formulary row, mapped through the route mapping, without
  duplicates. A route that the route mapping does not know is left out, as for a G-Standaard route. Two places use
  it:
  - `map`, for the routes of the product (`Product.fs:652`);
  - `filterGenPresProductsByData` (`Product.fs:876`), for the route check of a dose rule without GPKs or HPKs. The
    resource loader runs this filter before the products are built (`Resources.fs:633`). Without this, a product
    that only a Formulary route selects is left out before `map` adds that route.
- `src/Informedica.GenFORM.Lib/Types.fs`: the comment on `FormularyProduct.Routes` (`Types.fs:305`) says that the
  routes of a medication row are added to the routes of the G-Standaard, where it now says that the column is empty
  on a medication row.
- Tests in `tests/Informedica.GenFORM.Tests/Tests.fs`; the route mapping of these tests gets INTRA-ARTERIEEL:
  - in the tests of `fromGenPresProducts`: a route of a medication row is added to the G-Standaard route; a route the
    G-Standaard already lists appears once; a route that the route mapping does not know is left out;
  - in the tests of `filterGenPresProductsByData`: a dose rule on a route that only the Formulary row adds keeps the
    product; without that route the product is left out; a product the filter keeps on a Formulary route is built
    with that route, through the filter and then `fromGenPresProducts`.

About 26 changed source lines. No medication row in the rules workbooks fills the Routes column today, so no product
changes.

### Step 2: a solution rule keeps a dose rule without limits only when it determines the dose

For #2233. GenFORM, with its tests, through a script.

- `src/Informedica.GenFORM.Lib/SolutionRule.fs`, before `canLimitComponent` (`SolutionRule.fs:1034`):
  - `boundsVolume`: the solution rule has a list of volumes or a maximum volume.
  - `boundsRateWhenContinuous doseType solRule`: for a continuous dose, the solution rule has a maximum drip rate;
    for any other dose type, true.
  - `limitsComponentDoseBySubstanceConcentration doseType solRule name`: a substance limit has a maximum
    concentration and a product whose generic is the component name, without regard to case; and the solution rule
    has a maximum drip rate for a continuous dose, or bounds the volume for any other dose.
- `canLimitComponent` is renamed `canLimitComponentDose` and takes the dose type: the existing condition on the first
  dilution limit of the component, which for a continuous dose also needs `boundsRateWhenContinuous`, or
  `limitsComponentDoseBySubstanceConcentration`. `anyLimitsDoseRule` (`SolutionRule.fs:1046`) passes the dose type
  of the dose rule.
- `src/Informedica.GenFORM.Lib/PrescriptionRule.fs`: `limitsComponent` (`PrescriptionRule.fs:251`) is renamed
  `limitsComponentDose` and takes the dose type, with the same two changes in its branch for a patient without the
  value of the adjust unit. `withLimitingSolutionRules` (`PrescriptionRule.fs:264`) passes the dose type of the
  dose rule. Without this, a dose rule that the load keeps would drop out for the patient.
- The dose type is that of the dose rule, not of the solution rule: a solution rule without a dose type applies to
  dose rules of every dose type (`SolutionRule.appliesToDoseRule`, `SolutionRule.fs:926`).
- Tests in `tests/Informedica.GenFORM.Tests/Tests.fs`, in the tests of `withLimitingSolutionRules`:
  - for a dose rule that is not continuous: a substance concentration in a bounded volume keeps the rule; without a
    bounded volume it does not; a list of volumes bounds the volume; a substance limit whose products belong to
    another component does not count; a drip rate does not replace a bounded volume; the load keeps the dose rule
    (`DoseRule.removeEmptyLimits` with `anyLimitsDoseRule`);
  - for a continuous dose rule: a substance concentration with a maximum drip rate keeps the rule; a substance
    concentration in a bounded volume without a drip rate does not; a component quantity without a drip rate does
    not; a component quantity with a maximum drip rate does; the load keeps the dose rule with a drip rate and drops
    it without one.
  - The test list `limitsComponent` (`Tests.fs:14152`) is renamed and passes the dose type.

About 105 changed source lines. A continuous dose rule without limits whose solution rule has a component quantity
but no drip rate is no longer kept; with the rules of 2026-12-03 there is none.

### Step 3: the categories ContinuousFlush and DiscontinuousFlush

For #2227. GenFORM, GenORDER, the contract, the server and the client, with their tests. See the open point on the
script.

- `src/Informedica.GenFORM.Lib/Types.fs`: the cases `ContinuousFlush` and `DiscontinuousFlush` of `NutritionCategory`
  (`Types.fs:892`), and the two names in the comment on `RuleSetData.Category`.
- `src/Informedica.GenFORM.Lib/RuleSet.fs`: the cases in `categories` (`RuleSet.fs:141`) and their names in
  `kindName` (`RuleSet.fs:161`).
- `src/Informedica.GenORDER.Lib/Dtos.fs`: `OrderCategoryDto` (`Dtos.fs:418`) stores the categories as
  `nutrition:continuous-flush` and `nutrition:discontinuous-flush`, and reads them back.
- `src/Informedica.GenPRES.Shared/Types.fs`: the cases of the contract `NutritionCategory` (`Types.fs:583`).
- `src/Informedica.GenPRES.Shared/Models.fs`: the Dutch names in `NutritionCategory.label` (`Models.fs:572`), with
  the English word flush, as in the localization.
- `src/Informedica.GenPRES.Server/ServerApi.Mappers.OrderContext.fs`: the cases in both directions of `Category`
  (`ServerApi.Mappers.OrderContext.fs:32`). The file wrote every GenORDER case by its full name, so the maintainer
  chose to remove the full names of the whole file in this step: the aliases stand at the head of
  `OrderContextMapper`, with `GenFormTypes` and `SharedScenario` added, and `SharedApi` at the head of `Command`.
- `src/Informedica.GenPRES.Client.Core/Models/Terms.fs` and `data/localization/localization.tsv`: the cases
  `Nutrition Continuous Flush` and `Nutrition Discontinuous Flush`, with their rows. Every language uses the word
  flush.
- `src/Informedica.GenPRES.Client/Views/NutritionSlot.fs`: the two labels in the match of the slot label
  (`NutritionSlot.fs:657`), which is exhaustive.
- Tests:
  - `tests/Informedica.GenFORM.Tests/Tests.fs`: the flush names map to the flush rule set kinds, and flush rule sets
    give the flush categories for their indication and generic.
  - `tests/Informedica.GenORDER.Tests/Tests.fs`: the round trip of every category as a string gets the two cases.
  - `tests/Informedica.GenPRES.Server.Tests/AgreementTests.fs` and `MappersOrderPlanTests.fs`: the lists of
    categories get the two cases.
  - `tests/Informedica.GenPRES.Client.Core.Tests/Models/OrderContextTextTests.fs`: the label of a nutrition order
    gets the two Dutch names.

About 45 changed source lines for the categories and about 150 for the full names of the server mapper, 198 in
all. The list `lines` and the term `Nutrition Lines Section` moved to step 4, which uses them.

Between step 3 and step 4 the categories exist, but the nutrition page has no Lines section, so a flush slot cannot be
started. Before step 3, a rule set row with a flush category is not a rule set category and is left out
(`RuleSet.ofData`). So the rules workbooks get flush rule sets only after step 4.

### Step 4: the Lines section on the nutrition page

For #2227. Client UI code, edited directly. The maintainer chose split a of the open point on the size: step 4a moves
the parts that the slot view of a feeding and the slot view of a flush share, step 4b adds the Lines section.

#### Step 4a: the shared parts of a slot view

A refactor of the enteral section; the page looks and works the same.

- `src/Informedica.GenPRES.Client/Views/NutritionSlot.fs`:
  - `fieldRow`, moved from `EnteralNutrition.fs` (`EnteralNutrition.fs:35`) and no longer private;
  - `slotFrame`, the heading with the remove button, the filters and the details once there is an order, taken out
    of the slot view of a feeding.
- `src/Informedica.GenPRES.Client/Views/EnteralNutrition.fs`: the slot view of a feeding uses `slotFrame`, and the
  section reaches the slot views of the client through the module alias `Client`, as `ParenteralNutrition.fs` does.

About 290 changed source lines, of which about 170 move `fieldRow` unchanged. A move is a pure refactor, so the limit
is waived.

#### Step 4b: the Lines section

- `src/Informedica.GenPRES.Client/Views/LinesNutrition.fs`, new, with its `Compile Include` in
  `Informedica.GenPRES.Client.fsproj` after `EnteralNutrition.fs`:
  - a slot view, which takes the kind of the flush: the row of fields in the columns of the table above and the
    prescribe bar, laid out by `slotFrame`;
  - `Section`: one collapsible panel with the flush slots, the summary of each with `summaryOf` and
    `FlushPolicy.summaryVariables`, and a button for each kind of flush. The slots shown are those with a flush kind.
- `src/Informedica.GenPRES.Client.Core/Policies/FlushPolicy.fs`, new, written first in a script with its tests, so the
  view holds no domain decisions:
  - `FlushKind`, a continuous or a discontinuous flush;
  - `kind`, the kind of flush of an order context, None for any other order context;
  - `summaryVariables`, the order variables that describe a flush: the rate of a continuous flush, or the frequency
    and the dose quantity of a discontinuous flush, then the adjusted dose per time.

  Its tests in `tests/Informedica.GenPRES.Client.Core.Tests/Policies/FlushPolicyTests.fs`.
- `src/Informedica.GenPRES.Client/Views/NutritionSlot.fs`:
  - `summaryOf`, the pills of the order variables a function takes from an order, taken out of `adminSummary`, so
    the summary of a flush reuses it;
  - the comment of `fieldRow` names a flush.
- `src/Informedica.GenPRES.Client.Core/Models/Terms.fs` and `data/localization/localization.tsv`: the case
  `Nutrition Lines Section`, the heading of the section, with its row.
- `src/Informedica.GenPRES.Client/Views/Nutrition.fs`: the Lines section before the enteral section, with a divider,
  and the comment of the module names it.

About 310 changed source lines, still above the limit. Whether step 4b waives the limit or is split once more is open
for the maintainer.
