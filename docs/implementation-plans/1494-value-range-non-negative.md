# Implementation plan for issue #1494: a value range holds non-negative values only

2026-12-08. Drafted for review; open points decided on 2026-12-08. Function names are from `master` at `474c635b`. This
implementation plan migrates the value range part of the prototype in the worktree `GenPRES-2300-gensolver-proofs`,
branch `proto/2300-gensolver-proofs`, which is not committed. The prototype is based on `474c635b`.

## Problem description

`ValueRange` in GenSOLVER has five cases without a minimum: `Unrestricted`, `NonZeroPositive`, `Max`, `Incr` and
`IncrMax`. Every order variable is a positive quantity, so GenORDER never needs a range without a lower bound, but the
type allows one, and the solver treats such a range in two ways. `ValueRange.contains` counts 0 and the negative
multiples of the increment as members of `<..8/3..>`. `ValueRange.calc` treats the same range as positive:
`<0..15] * <..8/3..>` gives `<0..>`, which lacks 0 × 8/3 = 0. The issue describes the cases, where they are still
made, and what removing them simplifies.

The ruling on R1 in the prototype's defect ledger (2026-12-07): a value range holds non-negative values; an order
variable holds positive values.

## Approaches considered

1. Keep the five cases and make `contains` agree with `calc`. Leaves the negative values in the type, and the
   branches for the cases in every combinator of `Variable.fs`.
2. Remove the five cases and give every value range a lower bound, as the issue proposes. Prototyped.
3. Replace `Unrestricted` with a cleared state on `OrderVariable`, as the issue also proposes. Not prototyped; it
   changes GenORDER, the shared DTO, the server mapper and the client.

## Chosen approach

Approach 2, as the prototype does it:

- `ValueRange` keeps `Min`, `MinMax`, `MinIncr`, `MinIncrMax` and `ValSet`.
- `Minimum.create` and `ValueSet.create` raise the new error `ValueRangeNegativeValue` for a negative value.
- The former `Unrestricted`, the cleared state, becomes `Min` of 0, inclusive, in the zero unit:
  `ValueRange.nonNegative`. The former `NonZeroPositive` becomes `Min` of 0, exclusive, in the zero unit:
  `ValueRange.nonZeroPositive`. The active patterns `ValueRange.NonNegative` and `ValueRange.NonZeroPositive` match the
  two values. A minimum of 0 in the zero unit combines with any unit.
- A range created without a minimum starts at 0, inclusive.
- `calc` takes the lower bound of each operand, the 0 of `nonNegative` included (`getLowerBound`). It clamps a
  negative minimum to 0, inclusive, and drops the negative differences of two value sets. A divisor range from 0,
  inclusive, gives no limit instead of raising `DivideByZeroException`.
- GenORDER shows a range from 0, inclusive, as its maximum only, as it showed `Max` before.

The cleared state stays a value range (`nonNegative`), so approach 3 is not needed. GenORDER, the server and the
client keep the same meaning for a cleared variable.

The plan migrates the change in four steps. Step 1 adds the non-negative contract while all cases still exist.
Step 2 stops making `Max`, `Incr` and `IncrMax`. Step 3 deletes those three cases, which no code makes any longer.
Step 4 replaces `Unrestricted` and `NonZeroPositive` with the two values in the zero unit.

Not migrated by this plan:

- The rest of the prototype, which belongs to #2300: the soundness properties and their generators in
  `tests/Informedica.GenSOLVER.Tests/Soundness.fs`, the `Falsified` tests, the RuleBench `picks` command, and the
  entries of `proofs/BUGS.md` other than R1.
- What the issue lists beyond the type change. The prototype keeps all of them, and each has a follow-up issue
  (open point 4):
  - #2335: the paddings of a missing minimum (`Medication.fs`, `OrderVariable.setToNonZeroPositive`,
    `Equation.nonZeroOrNegative`). An order variable still holds positive values only, so 0 must still be excluded
    somewhere.
  - #2336: the unused `applyOnlyMaxConstraints` chain with `Constraints.toIncrMaxRange`.
  - #2337: the sign analysis for negative ranges in `MinMaxCalculator`.

## Confidence

High for the results, medium for the step boundaries.

- **Results**: the prototype passes the GenSOLVER and GenORDER test suites. RuleBench on the fixture
  `benchmark/RuleBench/demo-orders.yaml.gz` gives no differing stage between `master` at `474c635b` and the
  prototype, over all 4182 orders.
- **Time**: the prototype is slower on RuleBench: wall time 45.4 s against 43.0 s (1.06), min-max calculation 1.03,
  value calculation 1.08, order solve 1.16. Measured on 2026-12-08, one run each.
- **Step boundaries**: the prototype makes the whole change at once. The intermediate states of steps 1 to 3 have
  not been built; each step proves its own state with its tests and with RuleBench.

## Open points for the maintainer

None. Decided by the maintainer on 2026-12-08:

1. **No scripts.** A script cannot change a union type, and the code inside `Variable.fs` keeps calling the original
   functions, so no step goes through a script. The prototype worktree is the prototype; each step takes its change
   from there, and its tests move straight into the test projects.
2. **Step 3 as one pull request.** It deletes code that no caller reaches after step 2, about 250 changed source
   lines. The 200-line limit is waived for it as a pure deletion; the pull request says so in its body.
3. **Time.** The cost of about 6% wall time on RuleBench is accepted. Each step records its times under Benchmark
   results, and a step that costs clearly more than expected is looked into before it is merged.
4. **The rest of #1494.** The paddings, the unused `applyOnlyMaxConstraints` chain and the sign analysis in
   `MinMaxCalculator` have the follow-up issues #2335, #2336 and #2337. Step 4 closes #1494.
5. **The defect ledger.** Step 4 adds the R1 entry under Closed and the R1 ruling under Rulings in
   `proofs/BUGS.md`.

## Benchmark results

Each step fills in its row from RuleBench, run on `master` and on the branch of the step on the same machine, and
compared with `compare`. Every step must have no differing stage.

| Step | Min-max calculation (s) | Value calculation (s) | Order solve (s) | Wall time (s) | Differing stages |
|---|---|---|---|---|---|
| prototype, 2026-12-08 | 26.2 (25.3) | 12.7 (11.7) | 4.6 (4.0) | 45.4 (43.0) | 0 |
| 1 | 26.2 (25.8) | 12.8 (12.2) | 4.6 (4.1) | 45.5 (43.9) | 0 |
| 2 | 27.4 (26.3) | 13.1 (12.7) | 4.7 (4.7) | 47.1 (45.6) | 0 |
| 3 | 28.3 (27.6) | 13.5 (13.3) | 4.9 (4.8) | 48.7 (47.5) | 0 |
| 4 | 25.5 (26.0) | 12.3 (12.5) | 4.4 (4.5) | 44.1 (44.8) | 0 |

Each row gives `master` in parentheses: at `474c635b` for the prototype, at the commit the step branches from for a
step. A step row is the mean of two runs of `master` and the branch in turn; the prototype row is one run of each.

## Steps

Each step is one pull request on a branch in the main worktree, without a script (open point 1). The
tests named in a step come from the prototype, in `tests/Informedica.GenSOLVER.Tests/Tests.fs` and the `Closed`
module of `tests/Informedica.GenSOLVER.Tests/Soundness.fs`. A test of the MinMaxCalculator fixtures that a step makes
fail is filtered out by the part of the prototype's `inDomain` and `resultNonNeg` filter that excludes it: a scenario
with a negative limit or without a minimum, or a division by a range from 0, inclusive. Each step runs
`dotnet fsi scripts/CheckCodeStyle.fsx`, with `--prune-baseline` where it removes a listed finding, and RuleBench
against `master`. The line counts are estimates from the prototype diff.

### Step 1: a value range holds no negative value

`src/Informedica.GenSOLVER.Lib/Types.fs`, `SolverLogging.fs` and `Variable.fs`; all cases of `ValueRange` stay.

- `Exceptions.ValueRangeNegativeValue of ValueUnit`, with its message in `SolverLogging`.
- `Minimum.create` raises it for a negative value; `ValueSet.create` too.
- The calculation of two value sets drops the negative values of the result before it creates the value set.
- `MinMaxCalculator.calcMin` gives 0, inclusive, for a negative minimum.
- `MinMaxCalculator`: a divisor range from 0, inclusive or exclusive, gives no limit. Before, a divisor of 0,
  inclusive, raised `DivideByZeroException`.
- Tests: `Closed.R1 a negative minimum cannot be created`, `Closed.R1 a value set with a negative value cannot be
  created`, the division test "x1 = Some 1 and x2 = Some 0, incl" as the prototype has it, and the fixture filter for
  negative limits and a divisor from 0.

About 35 changed source lines.

### Step 2: a range without a minimum starts at 0

`src/Informedica.GenSOLVER.Lib/Variable.fs` and `src/Informedica.GenORDER.Lib/OrderVariable.fs`. No code makes
`Max`, `Incr` or `IncrMax` any longer; the cases and the code that reads them stay until step 3.

- `Minimum.zero isIncl`: a minimum of 0 in the zero unit.
- `ValueRange.create` uses a minimum of 0, inclusive, when it has none, and so does every function that builds a
  range from its parts: `createMax`, `createIncr`, `minIncrToValueRange`, which keeps a minimum of 0 in the zero unit
  rather than starting at the smallest increment, `Property.toValueRange` for `MaxProp` and `IncrProp`, and `setIncr`
  and `setMax` on an `Unrestricted` range.
- `OrderVariable.toValueUnitMarkdown` and `toValueUnitText` show a range from 0, inclusive, as its maximum only.
- Tests: `Closed.R1 <0..15] * [0..8/3..> holds 0 * 8/3 = 0`, "an increment with a maximum below it gives the value set
  of 0, which cannot restrict itself" in place of "an increment with a maximum of 0 can restrict", the GenORDER test
  "the text of a range with only a maximum is max with the limit", and the fixture filter for a scenario without a
  minimum.

About 50 changed source lines.

### Step 3: delete Max, Incr and IncrMax

`src/Informedica.GenSOLVER.Lib/Types.fs` and `Variable.fs`. A deletion: the cases are not made since step 2.

- The three cases of `ValueRange`, and their branches in every match.
- `ValueRange.map` and `ValueRange.apply` lose the three parameters for them, at every call site.
- `incrMaxToValueRange`, `createIncrMax` and `Variable.isMax`; `maxMultipleOf` compares the unit groups itself.
- The clause of `ValueRange.cannotRestrict` for an `IncrMax` with a maximum of 0.
- `scripts/CheckCodeStyle.baseline.tsv`: pruned of the findings on deleted code.
- `docs/domain/order-variables-and-equations.md`, section 5.2: the sentence on the other cases of the solver's range
  type no longer names `<..max>`, `<..incr..>` and `<..incr..max>`.

About 250 changed source lines, waived as a pure deletion (open point 2). No new tests; tests of the deleted functions
go with them.

### Step 4: replace Unrestricted and NonZeroPositive

`src/Informedica.GenSOLVER.Lib/Types.fs`, `Variable.fs` and `Equation.fs`, `src/Informedica.GenORDER.Lib/Order.fs`
and `OrderVariable.fs`.

- `ValueRange.nonNegative` and `ValueRange.nonZeroPositive` become `Min` of `Minimum.zero true` and of
  `Minimum.zero false`. The active patterns `NonNegative` and `NonZeroPositive` replace the two cases in every match.
- `ValueRange.unrestricted` goes; its callers, in GenSOLVER and in `OrderVariable`, use `nonNegative`.
- `getLowerBound`: the minimum of a range, 0 for `nonNegative`. `calc` and `setValueSet` use it in place of `getMin`;
  `getMin` gives no minimum for `nonNegative` and an exclusive 0 for `nonZeroPositive`. The three branches of `calc`
  that returned `unrestricted` for a result without limits create the range from its parts instead.
- `ValueRange.print` and the print function in `ValueRange.toMarkdown` take the minimum as a `Minimum` rather than
  an option, now that every range has one, and lose the branches for a range without a minimum.
- `Variable.isUnrestricted` becomes `Variable.isNonNegative`; `Variable.isNonZeroPositive` matches the active
  pattern. `Variable.clear`, `Variable.empty`, the DTO mapping, `Equation.isSolvable`, `OrderVariable.isCleared`,
  `isConstraintsNotApplied`, `isSolved` and `Constraints.fromValueRange` follow.
- Tests: the GenSOLVER tests that named `Unrestricted` name `nonNegative`, as in the prototype, and so do
  `withoutBounds` in `tests/Informedica.GenORDER.Tests/LargeIncrementTests.fs` and the type test in
  `tests/Informedica.GenORDER.Tests/Tests.fs`.
- `benchmark/RuleBench/Program.fs`: `rangeText` loses the matches on `Unrestricted` and `NonZeroPositive`, which no
  longer exist. Its matches on a minimum of 0 already cover the two values.
- `docs/domain/order-variables-and-equations.md`: in section 5.2, the unrestricted range `<..>` becomes the
  non-negative range `[0..>`, and the sentence that #1494 removes the cases goes. The two rows of the table of current
  against intended behaviour that call the cleared state unrestricted call it the non-negative range.
- `proofs/BUGS.md`: the R1 entry under Closed, with the `Closed.R1` tests, and the R1 ruling under Rulings
  (open point 5). The pull request closes #1494.

About 140 changed source lines.
