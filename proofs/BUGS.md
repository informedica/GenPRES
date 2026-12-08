# Defect ledger

The defects of the GenSOLVER value range calculations, and of orders when a defect shows there. A
value range stands for a set of values. A calculation on two value ranges must keep every value it
can give for a value of each range; a value it loses is a solution it loses. Phase 1 of
[#2300](https://github.com/informedica/GenPRES/issues/2300).

A value range is written `[min..increment..max]`: the multiples of the increment from the minimum
to the maximum. A list of values is written `[1; 2; 3]`.

Each defect has one of these states:

| State | Meaning |
| ----- | ------- |
| Suspected | A test failed, but the cause is not yet known |
| Confirmed | A fixed example shows the defect, in a test or with RuleBench |
| Awaiting ruling | The code and the expected result disagree, and either one could be right |
| Ruled | A decision says which one is right; the code does not follow it yet |
| Closed | The code is fixed, or a decision accepts it as it is; the example stays as a regression test |

A GS number is a defect in GenSOLVER, a GO number a defect in orders.

## Suspected

## Confirmed

## Awaiting ruling

## Ruled

## Closed

### GS-1

**A sum loses values when the two increments differ.**

Issue [#2323](https://github.com/informedica/GenPRES/issues/2323). `Increment.calc` gave a sum the
increment of the first value range, and gave no increment when that increment was not among the
increments of the second. A list of values counts as a list of increments here. But a multiple of 2
plus a multiple of 3 is not always a multiple of 2: 2 + 3 = 5. The minimum and maximum were then
rounded to the wrong increment, so true sums also fell outside them.

| Sum | Result before the fix | Lost sum |
| --- | --------------------- | -------- |
| [10..5..15] + [9/5; 2; 5] | [15..5..20] | 10 + 9/5 = 59/5 |
| increment 2 + increment [2; 3] | increment 2 | 2 + 3 = 5 |
| [11/10..11/10..11/5] + [3/5; 11/10] | [11/5..11/10..33/10] | 11/10 + 3/5 = 17/10 |

- Fix: the increment of a sum is the greatest common divisor of each pair of increment values. 2
  and [2; 3] give 1; 11/10 and [3/5; 11/10] give 1/10.
- Cost: the increment of a sum can be smaller than either increment, so a sum can hold more values
  than before.
- Code: `Increment.calc` in `src/Informedica.GenSOLVER.Lib/Variable.fs`.
- Tests: the three `Closed.GS-1` tests.
- In an order: adenosine for a toddler of 15 kg, `toddler|68d085ca4527|0|adenosine` in
  `benchmark/RuleBench/demo-orders.yaml.gz`, a single dose. The dose rule gives exactly 200
  microg/kg and the dilution exactly 300 microg/mL, so the order is 3000 microg in 10 mL. Before
  the fix each RuleBench stage also offered 180 microg/kg in 9 mL, below the dose of the rule.
  With the fix each stage gives 200 microg/kg in 10 mL.
- All orders: RuleBench on e03afc7d, without and with the fix, finds 34 differing stages in 4182
  orders. Adenosine has 3 of them, and no other order that is solved changes. The other 31 stages
  fail with the same error before and after the fix. In 30 of them only a line number of
  `Variable.fs` in the error text differs. In zoledronic acid, `adult|3d656a329fd1|0|zoledroninezuur`,
  the error now shows the orderable quantity from 100.1 mL with an increment of 0.1 mL. Two runs
  without the fix give the same results, and the fix does not change the run time.

### GS-2

**A value set with 0 applied to a range of positive values keeps 0.**

Issue [#2323](https://github.com/informedica/GenPRES/issues/2323). `NonZeroPositive` stands for
every value above 0, but it has no minimum that `setValueSet` can use. So the list [0; 1], applied
to it, gave [0; 1] instead of [1].

- Fix: `setValueSet` leaves out the value 0 when it applies a list to `NonZeroPositive`.
- Code: `ValueRange.setValueSet` in `src/Informedica.GenSOLVER.Lib/Variable.fs`.
- Test: the `Closed.GS-2` test.
- Later: [#1494](https://github.com/informedica/GenPRES/issues/1494) removes `NonZeroPositive`; the
  test stays.

### R1

**A range without a minimum holds 0 for `contains` and leaves it out for `calc`.**

Issue [#1494](https://github.com/informedica/GenPRES/issues/1494). `ValueRange.contains` found 0 in
the range of the multiples of 8/3 without a minimum, because 0 is a multiple of every increment.
`calc` treated the same range as positive: the product of the range above 0 up to 15 and that range
had no 0, although 0 × 8/3 = 0. A range without a minimum also held the negative multiples, which
`calc` never gave.

- Ruling: see R1 under Rulings.
- Fix: a value range holds no negative value. `Minimum.create` and `ValueSet.create` raise
  `ValueRangeNegativeValue` for a negative value. A range without a minimum starts at 0, inclusive.
  The cleared range is a minimum of 0, inclusive, in the zero unit (`ValueRange.nonNegative`), and
  the range of every positive value a minimum of 0, exclusive, in the zero unit
  (`ValueRange.nonZeroPositive`). `calc` takes the lower bound of each range, 0 for the cleared
  range, and gives no negative result.
- Code: `ValueRange` in `src/Informedica.GenSOLVER.Lib/Types.fs` and `Variable.fs`.
- Tests: the three `Closed.R1` tests.
- All orders: RuleBench finds no differing stage in 4182 orders, for each of the four pull requests
  of the fix. The prototype of the fix ran about 6% longer.

## Rulings

- R1 (2026-12-07): a value range holds non-negative values; an order variable holds positive
  values.
