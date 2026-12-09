# Defect ledger

GenSOLVER behavior that disagrees with the reference semantics in
[CORRESPONDENCE.md](CORRESPONDENCE.md), and the order behavior that follows from it. Part of
[#2300](https://github.com/informedica/GenPRES/issues/2300), phases 1 and 2. GS-7 is Awaiting ruling;
`## Suspected`, `## Confirmed` and `## Ruled` are empty. `## Statements`
restates the claims of section 3.2 of
[GenSOLVER: from orders to quantitative solutions](../docs/domain/gensolver-from-orders-to-quantitative-solutions.md#32-monotonic-domain-refinement).

A finding moves through these states:

| State | Meaning |
| ----- | ------- |
| Suspected | A property failed; the cause is not yet isolated |
| Confirmed | A fixed counterexample reproduces it, in a `Falsified` test or a RuleBench command |
| Awaiting ruling | The code and the reference disagree, and either one can be right |
| Ruled | A ruling settles which one is right; the code has yet to follow |
| Closed | Fixed in the code, or settled by a ruling; the `Falsified` test becomes a `Closed` regression test |

GS entries are GenSOLVER findings, GO entries order findings and SA entries the problems of
[GenSOLVER stability analysis](../docs/domain/gensolver-stability-analysis.md). The `picks` command
of RuleBench reproduces GO-1:

```bash
dotnet run -c Release --project benchmark/RuleBench -- picks benchmark/RuleBench/demo-orders.yaml.gz picks.tsv
```

It solves each order of the fixture for the minimum and the maximum and then for the values,
applies each of the first 10 values of each value list a user picks from as one `SetNth…`
command, and writes each list with a failed pick: the order, the list, the picks, the failed picks
and the start of the first error. On the fixture of 2026-12-07 it applies 94063 picks to 3477
orders; 335 fail, in 68 lists of 27 orders. b9a57df3 gives the same totals. With the fix of the
rejected joins in GO-1, 286 of 94509 picks fail, in 52 lists of 20 orders; with the cap of 128
combinations as well, 90 of 96918 picks fail, in 24 lists of 10 orders; with the waiting rates as
ranges as well, 66 of 96585 picks fail, in 21 lists of 8 orders. Of these, 21 lists in 8 orders
fail from errors in the rule configuration, in each of the four runs; this ledger leaves them out.
With the time and the item lists of the preparation section as well, 151 of 104581 picks fail, in
49 lists of 10 orders; with the item concentrations as ranges as well, 107 of 103933 fail, in 40
lists of 8 orders, every one from the rule configuration; see "Preparation lists" in GO-1.

## Suspected

## Confirmed

## Awaiting ruling

### GS-7

**A system with a solution ends in an overflow error.**

With v1 = 15, v2 in <0..56/5>, v3 ≥ 193/15 and v4 in [26/25..626/25], the system
v3 = v1 + v2, v4 = v3 × v2 has the solution v2 = 1/5, v3 = 76/5, v4 = 76/25. The two equations
share v2 and v3, so each pass narrows the bounds again, as in SA-3. The bounds grow numerators
above `MAX_BIGINT`, and `Solver.solveAll` ends with `ValueRangeMaxOverFlow` before the loop cap:
neither a fixpoint nor `SolverTooManyLoops`. A similar system with smaller numbers, t = a + b,
p = t × b, ends in `SolverTooManyLoops`.

- Found by `Solver.solveAll … keeps the solution and narrows` in 1.6% of systems in both modes;
  `SolverTooManyLoops` in 1.0 to 1.2%.
- Test: `Falsified.GS-7 v3 = v1 + v2, v4 = v3 * v2 overflows with a solution`.
- Ruling needed: an overflow is a stated outcome of `termination_except`, next to
  `SolverTooManyLoops`, or the solver reports it as `SolverTooManyLoops`, or rounds the bounds.

## Ruled

## Closed

### GO-1

**An order offers values that no complete order reaches.**

A value of an item dose list, picked as the one change to the order, makes the solve that follows
fail: no complete order has that value. This is `completeness_falsified` in an order.

- Closed: the four fixes in the dose, administration and preparation lists below are merged in
  [#2328](https://github.com/informedica/GenPRES/pull/2328)
  ([#2324](https://github.com/informedica/GenPRES/issues/2324)), the drop of the orderable
  quantities in [#2332](https://github.com/informedica/GenPRES/pull/2332)
  ([#2325](https://github.com/informedica/GenPRES/issues/2325)). Every list of the fixture that
  still fails comes from the rule configuration.
- The counts below were measured on the fixture of 2026-12-07, before the fixes were merged.

- Extent: 47 lists in 19 of the 3477 orders; 269 of their 422 picks fail. In 8 lists every pick
  fails: the item doses of chloor in vancomycine and of natrium in levothyroxine, both items of a
  diluent.
- Lists: item dose quantity, quantity adjust, per time, per time adjust and rate. The frequency,
  the orderable quantity, the orderable dose quantity and rate, and the component orderable
  quantity and dose quantity adjust pass all their 31394 picks.
- First errors: `VariableCannotSetValueRange` (41 lists) and `ValueRangeEmptyValueSet` "no product
  of … applies" (6).
- Examples: `teenager|641646e63cac|0|ceftriaxon`, 7 of 10 item dose quantities fail;
  `adult|92c087ab2e47|0|piperacilline/tazobactam`, 6 of 8; `child|7be181dc1a63|0|methylprednisolon`,
  4 of 10; `adult|62fa20d4be6c|0|heparine`, 1 of 6.
- The order stays correct: a failed pick returns an error, and the order before the pick stays.
  `CompleteOrder.dropProvenImpossible` in `src/Informedica.GenORDER.Lib/OrderProcessor.fs` removes
  values that no complete order reaches, after a `ReCalc` action and for its variable only.
- Not checked: which of these lists the client shows.

Cause. `OrderAction.run` in `src/Informedica.GenORDER.Lib/OrderProcessor.fs` solves an order once
per combination of item component concentrations, in parallel, and joins the results; each value
of the join belongs to a complete order of one concentration. It solves the whole order at once
when there are more than `maxConcentrations` combinations, 16 before #2324, or when `Order.isListedUnion`
rejects the join: a variable differs between the parts and a part holds it as a range on an
increment of more than `maxUnionValues` (200) values. The whole order solves every concentration in
one propagation, and its lists keep values of no concentration. The value lists of the 19 orders
come from these paths:

| Path of the value lists | Orders |
| ----------------------- | ------ |
| Whole order, more than 16 combinations | 9: vancomycine (21, 64 and 69 combinations), ceftriaxon (3 × 20), piperacilline/tazobactam (2 × 19), levothyroxine (17) |
| Whole order, join rejected | 7: methylprednisolon (2), magnesiumsulfaat (2), morfine (2), heparine |
| Join per concentration | 3: deferoxamine, esketamine, levothyroxine (toddler) |

- In each of the 7 rejected joins, at both the minimum and maximum stage and the value stage, the
  join fails only on dose rates: those of the orderable, the components and the items. A timed
  order makes its rate list only when the dose quantity has one value (`Order.rateWaits`), so a
  part with one dose quantity holds one median rate and a part without holds a range, such as
  70 mL/uur beside [300..0.1..750] mL/uur in morfine.
- A failed pick itself runs per concentration: the order after a first pick has 16 or fewer
  combinations, and every part fails.
- In the 3 orders with a join per concentration, a part offers values of its own concentration that
  fail. The values are rates offered before the rate stage; see "Waiting rates as ranges".

Fix of the rejected joins (#2324). `Order.isListedUnion` leaves out the
rates of `Order.waitingRateNames`, the dose rates and adjusted dose rates of an order whose rate
waits. `Order.unionPerConcentration` joins such a rate into a value list when the parts allow, and
else into the smallest range on an increment that holds every part
(`Variable.ValueRange.hullOnIncrement` in `src/Informedica.GenORDER.Lib/Constraints.fs`). The
union without that range drops the increment of a part with a value list, and a later dose pick
then leaves a rate without a list.

- The 7 orders: 0 of 854 offered values fail, against 111 of 434 before; each dose pick gives a rate
  that every rate pick accepts.
- The fixture: `picks` applies 94509 picks; 286 fail, in 52 lists of 20 orders, with no new failing
  list. GO-1 keeps 31 lists in 12 orders, with 220 of 270 picks failing. `run` changes the results
  of 21 orders, none from `Ok` to `Error`; the value stage of `child|7745e7b4d339|0|tobramycine`
  goes from `Error` to `Ok`. The run takes the same time.
- In the 30 orders whose results change at any stage of the fix, every offered value passes
  outside deferoxamine and esketamine. The lists grow: the dose quantities of
  `adult|085b957d2cbc|0|morfine` go from 7 to 23 values. `child|1debd2e0a178|0|heparine` offers no
  rate list until its dose quantity has one value.
- Deferoxamine: the item rate list grows from 269 to 382 values and its failing values from 51 to
  84, all within one concentration.
- Tests: `concentrations.ValueRange.hullOnIncrement` and two tests of the split per concentration in
  `tests/Informedica.GenORDER.Tests/ConcentrationTests.fs`.

Cap of 128 combinations (#2324). `maxConcentrations` in `OrderAction.run` goes from
16 to 128, so the 9 orders with 17 to 69 combinations are solved per concentration. No reason for 16
is recorded; commit 4b3ba2c2 introduced it.

- The fixture, with the fix of the rejected joins: `picks` applies 96918 picks; 90 fail, in 24 lists
  of 10 orders, against 286 in 52. The 28 lists of vancomycine (8), piperacilline/tazobactam (8),
  levothyroxine (6) and ceftriaxon (6) pass, and no list fails that passed. GO-1 keeps 3 lists in 2
  orders: the item rates of esketamine (2, 7 of 10 picks each) and deferoxamine (1, 10 of 10), within
  one concentration.
- `run` changes the results of 73 orders, none from `Ok` to `Error`; the minimum and maximum stage
  of `adult|8cc0ffc35e06|0|vancomycine` goes from `Error` to `Ok`. Most of the 73 are orders with
  more than 16 combinations whose lists had no failing pick among the first 10, such as meropenem,
  cefuroxim, ceftazidim and flucloxacilline.
- Time: the run of the fixture takes 42.1 s against 32.3 s (1.30). Vancomycine with 64 or 69
  combinations takes 0.6 to 1.5 s an order against 0.05 to 0.08 s; ceftriaxon and
  piperacilline/tazobactam about 0.2 s against 0.02 to 0.04 s.
- Tests: the GenORDER suite passes, 1837 tests.
- Not checked: whether an order of the fixture has more than 128 combinations, and whether a join
  of the added orders falls back on the whole order at the 200 values of `maxUnionValues`.

Waiting rates as ranges (#2324). A timed or once timed order makes its rates in
stages: the value stage leaves the orderable dose rate out (`skipRate` of
`Order.minIncrMaxToValues`), and the rate stage makes the rate list once the orderable dose quantity
has one value (`rateValues` and `rateStage` in `src/Informedica.GenORDER.Lib/OrderProcessor.fs`).
`Order.rateWaits` and `Order.waitingRateNames` state that a waiting rate offers no values until
then. The value stage does not enforce it: the solver derives the rates from the dose quantity list,
so the orderable, component and item rates are value lists while the dose quantity has several
values.

- In esketamine, a once timed order over 1 minute, the part of 5 mg/mL with 7 to 14 mL offers an
  orderable rate of 420 to 840 mL/uur, 8 values, and a component rate of 210 to 1176 mL/uur, 28
  values. The rate of 210 mL/uur gives the item rate of chloor of 4.41 mmol/uur, the failing pick:
  0.0735 mmol over 1 minute, below the 0.147 mmol of the lowest dose. The extra values come from
  the propagation over value lists within one concentration.
- After a pick of the orderable dose quantity, the rate stage runs and every rate pick passes:
  0 failures for each of the first 6 dose quantities, in esketamine and in deferoxamine.
- Fix: `Order.waitingRatesToRanges` turns each waiting rate that is a value list into the range from
  its lowest to its highest value on the increment of its values
  (`Variable.ValueRange.valueSetToRangeOnIncrement` in
  `src/Informedica.GenORDER.Lib/Constraints.fs`), while the orderable dose quantity has more than
  one value. `OrderAction.run` applies it to the result of every action. The range stays a min,
  increment and max, so the rate stage still makes the list from it (`Dose.rateIsRange`).
- The fixture, with the fixes above: `picks` applies 96585 picks; 66 fail, in 21 lists of 8 orders,
  every one from the rule configuration. The 3 lists of esketamine and deferoxamine pass; no list
  fails that passed. The lists of the waiting rates before a dose pick are gone: 333 picks fewer.
- `run` changes the results of 17 orders, none from `Ok` to `Error` or back, among them esketamine,
  deferoxamine, morfine, magnesiumsulfaat, lidocaine and dexmedetomidine. The run takes the same
  time, 41.9 s against 42.1 s.
- Tests: `concentrations.ValueRange.valueSetToRangeOnIncrement` (two cases), and
  `a waiting rate offers no values until the dose quantity has one value` on
  `Scenarios.amfoTimedOneHour`, a timed order over exactly 1 hour; it fails without the fix. The
  GenORDER suite passes, 1840 tests.
- Not checked: whether the client offers a rate list before a dose pick, and whether a pick of
  another variable than the orderable dose quantity gives the rate stage its single dose quantity.

With the three fixes no GO-1 list of the dose and administration sections fails in the fixture.

Preparation lists (#2324). The order dialog of the client has three sections:
the dose (item dose quantity, quantity adjust, per time and rate), the preparation and the
administration (frequency, orderable dose quantity and rate, time). The preparation section shows
the component orderable quantity, the strength of each item (`ItemComponentConcentration`), the
concentration of each item in the orderable (`ItemOrderableConcentration`, a schedule that is not
continuous) or its quantity in the orderable (`ItemOrderableQuantity`, a continuous schedule), both
for more than one component, and the orderable quantity. It shows the items with a dose limit in
the rule (`OrderContext.fromRule`). `picks` now also applies the time and these item lists.

- The fixture, with the three fixes: `picks` applies 104581 picks; 151 fail, in 49 lists of 10
  orders. The 21 lists of the rule configuration still fail; no time list fails. The 28 new lists:
  19 item strengths in the 7 orders of the rule configuration, and 9 item concentrations in the
  orderable of tranexaminezuur (infant) and granisetron (toddler, child).
- Every value of every item list, in place of the first 10: the strengths pass in the 1166 lists the
  client shows; the concentrations in the orderable fail in 3 of the 46 shown lists, 128 of 586
  picks; the quantities in the orderable pass in the 13 shown lists. The 3 failing lists are the
  only shown concentration lists with more than 10 values: tranexaminezuur 98 of 145 picks,
  granisetron 13 of 88 and 17 of 94. The hidden lists fail in the same orders, and in the item
  quantity of chloor in lidocaine (3 orders, 60 to 93 of 200 to 310 picks).
- Cause: the concentration of an item in the orderable is the item quantity divided by the
  orderable quantity, and the orderable quantity is the sum of the component quantities, one of
  which sets the item quantity. The solver combines each value of the item quantity with each value
  of the orderable quantity. In tranexaminezuur, one concentration, 0.7, 0.9 or 1 mL of 100 mg/mL
  in 5 to 95 mL of NaCl 0.9%: the list offers 100 mg in 95.9 mL, 1000/959 mg/mL, but 100 mg is 1 mL
  and gives 96 mL; 95.9 mL holds 90 mg. In granisetron, the glucose concentrations of 1/240 to 1/160
  g/mL combine 0.5 mL of glucose 5% with an orderable quantity of 6 mL or more, which needs more
  granisetron than the 3.3 mL of the largest dose.
- This is the completeness ruling within one concentration: the split per concentration, the cap,
  the joins and the rate stages are not involved.
- Confirmed on 71696da3, before the fixes: the same 98 of 145, 13 of
  88 and 17 of 94 picks fail. The server offers the same lists: `evaluateOrder` in
  `OrderContext.fs` runs `CalcMinMax`, a selected scenario `CalcValues`, and a pick
  `ChangeProperty(o, SetNth…)` through `processPipeline`.
- The reference: law 18 (offered values) and law 19 (complete orders) of
  [The variables and equations of an order](../docs/domain/order-variables-and-equations.md#54-the-laws)
  forbid these values; Table 13b allows a select on `itm_orb_cnc`. Table 16, cause 1, "two undecided
  values in one equation", is the cause, with "a limit on a share of a total that is still open".
  In Table 17 an item concentration in the orderable is no decision: the preparation volume
  `orb_orb_qty` (level 1) and the component volumes (level 3) decide it, and a limit that divides by
  the total volume "shapes the offered values only once the total volume is decided".

Item concentrations as ranges (#2324). `Order.orderableConcentrationsToRanges`
turns each item orderable concentration that is a value list into the range from its lowest to
its highest value, without an increment (`Variable.ValueRange.valueSetToMinMax`), while the order
has more than one component and the orderable quantity has more than one value. A range without an
increment offers no values (Table 1b, law 19). `OrderAction.offered` applies it with
`Order.waitingRatesToRanges`, in `OrderAction.run` and in `processPipelineWith` for the commands
without an order program action, `SolveOrder` and `IncreaseIncrements`. Before, `SolveOrder` gave
the waiting rates and the concentrations their lists back.

- The 3 orders: after each pick of the orderable quantity every concentration pick passes, 147,
  375 and 385 picks.
- The fixture: `picks` applies 103933 picks; 107 fail, in 40 lists of 8 orders, every one from the
  rule configuration (21 lists, and the 19 item strengths of #2317). The 9 concentration lists are
  gone. `run` changes the results of 42 orders, none from `Ok` to `Error` or back; it takes 43.7 s
  against 41.9 s.
- The client: the concentration field of the preparation section (`ovarVals`) offers no values
  until the orderable quantity has one value; the prescriber picks the orderable quantity, or both
  component quantities, first.
- Tests: `concentrations.ValueRange.valueSetToMinMax` (two cases), and
  `an item orderable concentration offers no values until the orderable quantity has one value` on
  `Scenarios.amfo`; it fails without the fix. The golden order of amfo changes in its four item
  concentrations, each from a list to the range of the same lowest and highest value. The test
  `an order with at most two components gets the value lists of an order made again` now compares
  the lists without the item concentrations, which the order with its component quantities set
  again offers since its orderable quantity has one value. The GenORDER suite passes, 1843 tests.

The orderable quantity, level 1, still offers values no complete order reaches. Every value of the
orderable quantity of the 3 orders, with and without this fix: tranexaminezuur fails in 8 of 57
picks, granisetron (child) in 1 of 49, each with `VariableCannotSetValueRange`. The failing values
of tranexaminezuur are the sums of 0.7 mL with 70 mL or more of NaCl 0.9%, and of 0.9 mL with
90 mL or more: 0.990 mg/mL, below a minimum concentration of about 1 mg/mL. The orderable quantity
is the sum of the component quantities (equation 56), and the solver keeps a sum whose only pair
breaks the concentration limit. Table 17 checks the first level "per offered value". Fixed in #2332
(#2325): the value stage drops the orderable quantities that no complete order reaches, for an order
with at most two components.

- Not checked: `cmp_orb_cnc`, the share of a component, has the same form and the client does not
  show it; the hidden item quantity of chloor in lidocaine.

### SA-3

**The solver loop does not terminate on a ring without increments.**

[Problem 3 of the stability analysis](../docs/domain/gensolver-stability-analysis.md#problem-3-stability-via-cycles--not-fixed-as-proposed):
on a ring of equations without increments, each pass narrows a bound by a factor and the bound
approaches a limit it does not reach. This is `termination_falsified`.

- Closed by the termination ruling: the loop cap is the termination guarantee. `Solver.solve`
  stops after at most `MAX_LOOP_COUNT` (20) times the equation count equation solves, with a
  fixpoint or with `SolverTooManyLoops` (`termination_except`).
- Test: `Falsified.termination_falsified …`. With t = a + b, a = c × t, t ≤ 100, c ≤ 1/2 and
  b ≤ 5, the maximum of t follows t ≤ t / 2 + 5 toward 10 and the solve ends in
  `SolverTooManyLoops`.
- Not chosen: a cycle detector such as the α/β tracking of thesis chapter 5.

### GS-1

**A sum takes the increment of one operand when the other does not lie on it.**

`Increment.calc` with `Add` returned the increment of the first operand when each of its values
occurred among the increment values of the second. `ValueRange.calc` passes the values of a value
set as the second increment. A sum of a multiple of 2 and a multiple of 3 is not a multiple of 2,
and neither is 11/10 + 3/5. The minimum and maximum were then rounded to that increment, so true
sums also fell outside the bounds: [10..5..15] + [9/5; 2; 5] gave [15..5..20], which lacked
10 + 9/5 = 59/5.

- Fix: the increment of a sum is the set of greatest common divisors of the two increments, one
  per pair of values. [2] + [2; 3] lies on [1]; [11/10] + [3/5; 11/10] lies on [1/10].
- Trade-off: the increment of a sum can be finer than either operand's, so a sum variable can hold
  more values than before. The GenORDER (1832) and GenFORM (2180) suites pass unchanged.
- Code: `Increment.calc` in `src/Informedica.GenSOLVER.Lib/Variable.fs`.
- Tests: `Closed.GS-1 …` (two cases).
- In an order: RuleBench order `toddler|68d085ca4527|0|adenosine` of
  `benchmark/RuleBench/demo-orders.yaml.gz`, a once order for 15 kg. The dose rule sets 200
  microg/kg as minimum and maximum, and the dilution 300 microg/ml as minimum and maximum, so the
  order holds 3000 microg in 10 ml. At b9a57df3 every stage gave a dose of 180 or 200 microg/kg
  and an order quantity of 9 or 10 ml, below the minimum dose of the rule. With this fix applied
  alone to b9a57df3, every stage gives 200 microg/kg in 10 ml, the result of the prototype. Of the
  4182 orders of the fixture, it is the only order with other solved values in the prototype.

### SA-2

**A product of two increment ranges holds values that no product of members reaches.**

[Problem 2 of the stability analysis](../docs/domain/gensolver-stability-analysis.md#problem-2-incorrect-increment-arithmetic--fixed):
`[2..{2}..10] · [6..{3}..12]` held 30, which no product of {2; 4; 6; 8; 10} and {6; 9; 12} gives.
A value without a solution, so a case of `completeness_falsified`, not a lost solution.

- Closed in the code for value sets: `ValueRange.calc` multiplies two value sets member by member.
- Closed by the completeness ruling for increment ranges: in both modes the product is
  `[12..120]`, without an increment, which holds 30 (`Falsified.completeness_falsified SA-2 …`).
- The stability analysis says that no arithmetic assumes an increment pattern for its result.
  `Increment.calc` does for a sum; GS-1 was a sum that lost values by it.

### GS-2

**Applying a value set with 0 to `NonZeroPositive` keeps 0.**

`ValueRange.getMin` returns `None` for `NonZeroPositive`, so `setValueSet` filtered the new set
without a lower bound. `<0..> <- [0; 1]` gave `[0; 1]`.

- Fix: `setValueSet` filters a set applied to `NonZeroPositive` with an exclusive minimum of 0.
- Code: `ValueRange.setValueSet` in `src/Informedica.GenSOLVER.Lib/Variable.fs`.
- Test: `Closed.GS-2 …`.

### GS-3

**A range without an increment passes the subset check against a range with one.**

Issue [#2345](https://github.com/informedica/GenPRES/issues/2345), found in the review of a pull
request of #2335, outside the properties. `ValueRange.isSubSetOf` defaulted the increment check to
`true` when the first range had no increment: `Min(3/2)` passed against `MinIncr(3/2, 3/2)`,
although 2 is not a multiple of 3/2. A value set was checked through its smallest and largest
values only, so `[3/2; 2; 3]` passed as well. `OrderVariable.isWithinConstraints` uses the check,
so a variable off its increment was reported as within its constraints.

- Fix: a range without an increment is no subset of a range with one, and a value set is checked
  value by value with `ValueRange.contains`.
- Code: `ValueRange.isSubSetOf` in `src/Informedica.GenSOLVER.Lib/Variable.fs` (5299c99c).
- Tests: `valuerange is subset of a range with an increment` in
  `tests/Informedica.GenSOLVER.Tests/Tests.fs`, nine cases. The property `isSubSetOf accepts members
  of the range only` now covers `isSubSetOf`; it found GS-4.
- All orders: no order in the test suites changes.

### GS-4

**A range passes the subset check against a value set when its bounds lie within the set.**

Issue [#2356](https://github.com/informedica/GenPRES/issues/2356). `ValueRange.isSubSetOf` checked a
value set against a value set member by member, and a value set against a range with
`ValueRange.contains` (GS-3). A range against a value set took the general branch, which compares
the bounds with the smallest and largest value of the set: `[3..14] isSubSetOf [1; 15]` was true,
although 3 is not in the set. `OrderVariable.isWithinConstraints` uses the check, so a variable with
a range was reported within constraints that hold a value set, such as a `Quantities:` list, when
its bounds lay within the list.

- Found by the property `isSubSetOf accepts members of the range only`, in 0.7% of 5000 cases;
  every counterexample was a range against a value set.
- Fix: a range is a subset of a value set only when it lists as a value set of no more values than
  the set, with every value in the set. A range without a maximum, or without an increment, is no
  subset of a value set.
- Code: `ValueRange.isSubSetOf` in `src/Informedica.GenSOLVER.Lib/Variable.fs`.
- Tests: `Closed.GS-4 [3..14] is no subset of [1; 15]`, and `valuerange is subset of a value set` in
  `tests/Informedica.GenSOLVER.Tests/Tests.fs`. The property holds without an exception.

### GS-5

**A value set of only 0 combined with an increment range raises `ValueRangeEmptyIncrement`.**

Issue [#2357](https://github.com/informedica/GenPRES/issues/2357). `ValueRange.calc` used the
values of a value set as an increment, and an increment of 0 is empty. In both modes
`[0] + [2..2..4]` and `[2..2..4] - [0]` raised instead of giving `[2..2..4]`, and
`[0] * [0..8/3..>` raised instead of giving `[0]`. A value set with 0 and another value, such as
`[0; 1] + [2..2..4]`, did not raise.

- Found by the properties `Equation.solve … keeps the solution and narrows` and
  `Solver.solveAll … keeps the solution and narrows`, which count an error of a system with a
  solution as a lost solution: 0.3% of single equations and 0.7% of systems in all values mode,
  0.4% and 0.6% in min and max mode. The properties of `calc` count a raise as passing and missed it.
- Fix: a sum or difference with a set of only 0 keeps the increment of the range; a product with
  a set of only 0 has no increment, and its bounds give `[0]`.
- Code: `ValueRange.calc` in `src/Informedica.GenSOLVER.Lib/Variable.fs`.
- Tests: `Closed.GS-5 a value set [0] with an increment range keeps the range or gives [0]`, and
  `a value set of only 0 with an increment range` in `tests/Informedica.GenSOLVER.Tests/Tests.fs`.
  The solve properties hold without attributing an empty increment.

### GS-6

**A division by a value set with 0 raised `DivideByZeroException`.**

Issue [#2358](https://github.com/informedica/GenPRES/issues/2358). `ValueSet.calc` applied the
operator to every pair of values. A divisor set with 0 made `BigRational` division raise, outside the
solver exceptions: `[2; 3] / [0; 1]` in all values mode and `[0] / [0]` in both modes. A division by
a range from 0 gives a range without a maximum instead.

- Found by the same properties: 0.5% of single equations and 1.1% of systems in all values mode,
  0.4% and 1.1% in min and max mode.
- In an order: none expected; an order variable holds positive values only (ruling R1).
- Fix: a division by a value set leaves out the divisor 0, so `[2; 3] / [0; 1]` is `[2; 3]`. When
  the dividend and the divisor both hold 0, the quotient is every non-negative value, because
  0 = x × 0 holds for every x. Leaving out the divisor 0 there as well gave no value and lost the
  solution of `v2 = v0 * v1` with v1 = v2 = 0. A divisor of only 0 raises the empty value set
  error, also in `ZeroUnit`, where leaving out the 0 still gives `[0]`. An exclusive 0 is the
  minimum of a range, never a value in a value set, so a division by `<0 ..>` still calculates.
- Code: `ValueSet.calc` and `ValueRange.calc` in `src/Informedica.GenSOLVER.Lib/Variable.fs`.
- Tests: `Closed.GS-6 a division by a value set with 0 leaves out the divisor 0, or has no limit
  for 0 / 0`, and `a division by a value set with 0` in `tests/Informedica.GenSOLVER.Tests/Tests.fs`.
  The solve properties hold without attributing a division by zero.

### R1

**A range without a minimum holds 0 for `contains` and leaves it out for `calc`.**

Issue [#1494](https://github.com/informedica/GenPRES/issues/1494). `ValueRange.contains` found 0 in
the range of the multiples of 8/3 without a minimum, because 0 is a multiple of every increment.
`calc` treated the same range as positive: the product of the range above 0 up to 15 and that range
had no 0, although 0 × 8/3 = 0. A range without a minimum also held the negative multiples, which
`calc` never gave.

- Ruling: see R1 under Rulings.
- Fix: a value range holds no negative value. `Minimum.create`, `Maximum.create` and
  `ValueSet.create` raise `ValueRangeNegativeValue` for a negative value; the cases of `Minimum` and
  `Maximum` are internal, so code outside GenSOLVER builds a bound only through `create`
  ([#2335](https://github.com/informedica/GenPRES/issues/2335)). An inclusive minimum of 0 is a
  multiple of every increment. A range without a minimum starts at 0, inclusive.
  The cleared range is a minimum of 0, inclusive, in the zero unit (`ValueRange.nonNegative`), and
  the range of every positive value a minimum of 0, exclusive, in the zero unit
  (`ValueRange.nonZeroPositive`). `calc` takes the lower bound of each range, 0 for the cleared
  range, and gives no negative result. `MinMaxCalculator` computes the bounds from three sign
  classes, a minimum above 0, a minimum of 0, and the range 0..0, and raises
  `ValueRangeMinMaxException` for any other range
  ([#2337](https://github.com/informedica/GenPRES/issues/2337)).
- Order variables: `Constraints.excludeZero` makes an inclusive constraint minimum of 0 exclusive.
  The `Constraints` record is private, so every constraint minimum passes through it and an order
  variable holds positive values only (#2335).
- Code: `ValueRange` in `src/Informedica.GenSOLVER.Lib/Types.fs` and `Variable.fs`;
  `Constraints` in `src/Informedica.GenORDER.Lib/Constraints.fs`.
- Tests: the three `Closed.R1` tests; `a maximum cannot be negative` and `an inclusive minimum of 0
  is a multiple of every increment` in `Tests.fs`; in GenORDER, a property that one to five order actions on a
  solved fixture leave no order variable that allows 0 or a negative value.
- All orders: RuleBench finds no differing stage in 4182 orders, for each of the four pull requests
  of the fix. The prototype of the fix ran about 6% longer.

## Rulings

- R1 (2026-12-07): a value range holds non-negative values; an order variable holds positive
  values.
- Completeness (2026-12-07): `completeness_statement` is falsified. GenSOLVER keeps every value of
  a solution and can offer values without one; a solved system, every variable with one value,
  satisfies every equation (`solved_statement`).
- Termination (2026-12-07): the loop cap is the termination guarantee. `Solver.solve` ends with a
  fixpoint or with `SolverTooManyLoops` after at most `MAX_LOOP_COUNT` times the equation count
  equation solves; `SolverTooManyLoops` is a stated outcome, not a defect.

## Statements

The claims of section 3.2 and the target theorems of #2300. `_statement` is the general claim,
`_falsified` a counterexample to it and `_except` a weaker form. Every form is checked by tests,
none proved.

- `soundness_statement`: a solve removes no value of a solution of the equations, the "no valid
  solution is lost" of section 3.2. `soundness_except`, for one operation: `ValueRange.calc` in both
  modes and `ValueRange.applyExpr` keep every result of their members (properties
  `calcIsSound`, `applyExprKeeps`). For a solve, on sampled systems in which each variable
  is defined once from variables defined before it: `Equation.solve` and `Solver.solveAll` keep the value of a known solution in every
  variable, except GS-7 (`equationSolveIsSound`, `solverIsSound`). Open for systems
  with a variable defined through itself, such as SA-3.
- `narrowing_statement`: a solve returns domains that are subsets of its input. `narrowing_except`:
  `ValueRange.applyExpr` adds no member (`applyExprNarrows`); `Equation.solve` and
  `Solver.solveAll` return subsets of the first ranges on the same sampled systems
  (`equationSolveIsSound`, `solverIsSound`). Section 3.2 states monotonicity, D₁ ⊑ D₂ ⇒ f(D₁) ⊑ f(D₂); with narrowing, it
  gives termination on a finite lattice only.
- `termination_statement`: `Solver.solve` reaches a fixpoint. `termination_falsified`: SA-3, on
  rationals with bounds and without increments. `termination_except`, by the termination ruling:
  `Solver.solve` stops after at most `MAX_LOOP_COUNT` times the equation count equation solves,
  with a fixpoint or with `SolverTooManyLoops`; it holds by the loop counter of `Solver.solve`.
  GS-7 is a third outcome, an overflow error before the cap, awaiting a ruling.
  Open: a fixpoint within the cap on value sets and increments, the discretised domains.
- `completeness_statement`: every value left in a domain belongs to a solution of the equations,
  the "all feasible solutions remain available" of section 3.2 read as the converse of soundness.
  `completeness_falsified`: `Falsified.completeness_falsified …`, three cases.
  - Min and max mode: x = y × z with y, z ∈ {2; 3} gives x ∈ [4..9], which holds 5, 7 and 8.
  - Increment ranges, both modes: SA-2.
  - Propagation per equation, every domain a value set, all values mode: x = y + z and x = y × z
    with x ∈ {2; 3; 4} and y, z ∈ {1; 2} keep x = 2, y = 1 and z = 1; the only solution is
    y = z = 2, x = 4. Of 326 random systems of two equations with shared variables, 102 kept a value
    without a solution.

  GO-1 is the counterexample in an order. `completeness_except`: for one equation over value sets in
  all values mode, below `MAX_CALC_COUNT`, every value left belongs to a solution. Open; none of 493
  random single equations kept a value without a solution.
- `solved_statement`: when every variable holds one value, the values satisfy every equation. Open.
- `order_independence_statement`: the fixpoint does not depend on the order `sortQue` gives the
  equations. Open.
- `ValueRange.calc` in the `MAX_CALC_COUNT` and `MAX_BIGINT` branches: outside the sample of the
  properties. Open.
