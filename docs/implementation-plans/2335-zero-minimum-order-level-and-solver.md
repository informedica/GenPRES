# Implementation plan for issue #2335: exclude 0 at the order level and in the solver

2026-12-08. Drafted for review. Function names and line numbers are from `master` at `661feeea`. The prototype is
in the worktree `GenPRES-2335-zero-minimum-solver`, branch `proto/2335-zero-minimum-solver`, which is not committed.

## Problem description

An order variable holds positive values only, so 0 must be excluded from it. GenORDER and GenSOLVER exclude 0 in
several places:

1. **The solver.** `Solver.mapToSolverEqs` (`src/Informedica.GenORDER.Lib/Solver.fs`) maps
   `Equation.nonZeroOrNegative` over the equations. That function sets every variable of an equation to values
   above zero with `Variable.setNonZeroAndPositive`. `Order.solve` calls `Solver.mapToSolverEqs` before every solve
   (`Order.fs:3865`), and every solve of an order goes through `Order.solve`.
2. **The constraints of a medication.** The constraint builders in `src/Informedica.GenORDER.Lib/Medication.fs` set
   an exclusive minimum of 0 in the dose unit or the orderable unit when a limit has no minimum (lines 1381, 1557,
   1636, 1704, 1710, 1727 and 1737). The comment at line 1378 gives the reason: a dose quantity without a limit still
   needs a unit, so that it can be added up with the others. `OrderVariable.createNew` (line 527) starts a variable
   and its constraints at an exclusive minimum of 0 in its unit.
3. **The reset of an order variable.** `setToNonZeroPositive` (line 1039) sets an exclusive minimum of 0 in the unit
   of the variable, and the same code is copied into `applyOnlyMaxConstraints` (line 648),
   `applyOnlyMinIncrConstraints` (line 665) and `applyConstraints` (line 689). `free` (line 1163),
   `Order.Dose.setToNonZeroPositive` (`Order.fs:217`), `Order.Dose.applyQuantityMinIncrConstraints` (`Order.fs:247`)
   and `SetBackTo.PositiveOffIncrement` (`OrderProcessor.fs:665`) call `setToNonZeroPositive`.

The unit of a value range lives in its values, so for a variable without a limit, the minimum of 0 is the only value
that holds the unit. `Minimum.nonZeroAndPositive` keeps the unit of the minimum, so the solver turns an inclusive
minimum of 0 mg into an exclusive minimum of 0 mg.

The exclusive minimum of 0 is also a state that code reads:

- `Constraints.isNonZeroPositive` (line 350) matches constraints with only an exclusive minimum of 0.
  `hasConstraints` (line 595) and `applyConstraints` read it, so such constraints count as no constraints.
- `OrderVariable.isNonZeroPositive` (line 1012) matches a variable with only an exclusive minimum of 0, in any unit.
  `toValueUnitText` (line 1030) shows no "min" text for it, and `Order.checkOrderDose` (`Order.fs:3495-3530`) leaves
  out the item dose variables in that state.
- `isConstraintsNotApplied` (line 1087) matches the cleared range and a variable with only an exclusive minimum of 0.

## Approaches considered

1. **One place in the solver.** The solver pass stays the only place that excludes 0. Places 2 and 3 keep a
   minimum of 0 only to hold the unit, as an inclusive minimum of 0, and the code that reads the state is changed to
   match. Prototyped first; see below why it does not hold.
2. **Every order variable.** Every path that creates, sets or resets an order variable gives it positive values,
   and the solver pass is deleted. A path that misses it, such as a variable cleared to `ValueRange.nonNegative`,
   lets 0 reach the solver.
3. **The order level and the solver.** No range of an order variable holds an inclusive minimum of 0, whether it
   comes from the constraints or from a reset, and the solver pass stays for every solve. The constraints enforce it
   themselves.

## Chosen approach

Approach 3, decided by the maintainer on 2026-12-08 after the prototype of approach 1.

**Why approach 1 does not hold.** The order program picks a value between two solves. A recipe sets a variable back
to its defined constraints, `SelectOrderVariableValue` picks from that range, and only then `SolveOrder` runs
(`OrderProcessor.fs:1477-1485`; `run`, line 898, runs the effects in order). The range that the pick counts has
not passed the solver. An exclusive minimum of 0 with an increment becomes the first increment
(`Minimum.multipleOf`, `Variable.fs:547`); an inclusive minimum of 0 stays 0, because 0 is a multiple of every
increment. With an inclusive minimum of 0 in the `Medication.fs` builders, the dose quantity of the composed TPN fixture
was set back to [0..1..1079] mL instead of [1..1..1079] mL, and every percentile moved down by one value: 50% gave
539 mL instead of 540 mL, and 0% picked 0 mL, which the next solve rejected with an unexpected exception. So 0 must
also stay out of every range that the order program picks from, and the solver alone cannot do that.

**What the issue asked.** All three places in the problem description stay needed: the solver pass for every solve,
the exclusive minimum of 0 in the constraints and in a reset for the picks between solves. What goes are the four
copies of the reset code.

**What changes:**

- **The constraints refuse an inclusive minimum of 0.** The new `Constraints.excludeZero` makes an inclusive minimum
  of 0 exclusive and returns any other minimum unchanged. `Constraints.create`, `setMin` (and so `setMinMax`, which
  turns a dose limit into constraints), `fromValueRange` and `map` call it. A dose limit is read from the sheet
  without a check for 0 (`DoseRuleData.fs:233`, `BigRational.toBrs` in `GenFORM.Lib/Utils.fs:107`,
  `MinMax.fromTuple`), and `setMinMax` always sets an inclusive minimum (`OrderVariable.fs:328-346`), so a minimum of
  0 in a dose limit gave an inclusive minimum of 0 in the constraints. Whether a dose rule has one has not been
  checked; the guard does not depend on it.
- **One function for the reset.** The four copies become `zeroMinimumInUnit`, which gives an exclusive minimum of 0 in
  the unit of the variable, or `ValueRange.nonZeroPositive` without a unit. That is the behaviour of `master`.
- **`ValueRange.minIsMultipleOf` accepts an inclusive minimum of 0** (`Variable.fs:1677`). It made an increment of the
  value 0 and raised `ValueRangeEmptyIncrement`. It is reached through `isSubSetOf` from
  `OrderVariable.isWithinConstraints`; with an inclusive minimum of 0 in the defined constraints, 5 printout tests
  failed on it. 0 is a multiple of every increment, so it returns true.
- **`Maximum.create` refuses a negative value** (`Variable.fs:663`) with `ValueRangeNegativeValue`, as
  `Minimum.create` and `ValueSet.create` already do. This found that `Maximum.multipleOf` (`Variable.fs:870`) turned
  an exclusive maximum of 0, which holds no non-negative value, into a maximum below 0 (-1/5 for the increments 1/3,
  1/4 and 1/5); that case now raises. The property test "multipleOf run multiple times returns identical" of the
  maximum expects the error for an exclusive maximum of 0.

**What stays:** the solver pass, the exclusive minimum of 0 in `Medication.fs` and `createNew`,
`Constraints.isNonZeroPositive`, `OrderVariable.isNonZeroPositive` and `isConstraintsNotApplied`.

Not in this implementation plan:

- The unused `applyOnlyMaxConstraints` chain with `Constraints.toIncrMaxRange` (#2336).
- The sign analysis for negative ranges in `MinMaxCalculator` (#2337).

## Confidence

High. Every step is prototyped and the guarantee is checked by a property test.

- **Results**: the prototype passes the GenSOLVER (259), GenORDER (1849), server (3135) and Client.Core (1705) tests.
  The dose quantity percentiles of the composed TPN fixture (0, 1, 10, 20, 50, 90 and 100%) are the same as on
  `master`.
- **RuleBench**: on the fixture `benchmark/RuleBench/demo-orders.yaml.gz`, over all 4182 orders, steps 1, 3, 4 and 5
  give no differing stage. Step 2 gives 399 differing stages, all in the min-max calculation, and every one is an
  error both on `master` and on the prototype. Only the text of the error changes: `%A` lays out an `internal` union
  case differently. In 371 of the 373 distinct error texts only the line breaks and indentation differ; in the other 2
  the parentheses around a `Minimum` inside a value range go (`Min (MinExcl (...))` becomes `Min MinExcl (...)`).
  Without `internal` the prototype gives no differing stage.
- **The property test**: about half of the generated actions succeed. In a one-off count over 200 scenarios sampled
  from the same generator, 310 of 603 actions succeeded; the property itself runs 100 scenarios. The property fails
  only when the three guards are all switched off: `excludeZero`, the exclusive minimum of 0 of a reset and the
  solver pass. Each guard alone keeps 0 out of the fixtures.
- **Time**: wall time ratio 1.00 and 1.02 in two runs.
- **Size**: under `src/`, 718 added and 685 deleted lines, most of them the move of the constraints code to
  `Constraints.fs` (537 lines) out of `OrderVariable.fs`, and the shorter names `Constraints.create` and the accessors
  in `Medication.fs`, `Order.fs` and `OrderVariable.fs`. In `tests/`, 295 added and 61 deleted lines.

## Decisions

Decided by the maintainer on 2026-12-08.

1. **Migration from the prototype.** Every step migrates from the prototype, as the steps of #1494 did, without a
   script.
2. **The `Constraints` record becomes private** (step 4). A record expression can now build constraints without
   `excludeZero`. The record moves into the module `Constraints`, in a new file `GenORDER.Lib/Constraints.fs` compiled
   before `Types.fs`, with a private representation, so only that module can build or read it. The type abbreviation
   `type Constraints = Constraints.Constraints` lets `Types.fs` and every other file name the type. A private record
   at namespace level would not do: the namespace `Informedica.GenOrder.Lib` spans every file of GenORDER, so every
   file could still build it. The fields were read 71 times in GenORDER: 65 in `OrderVariable.fs`, 3 in
   `Medication.fs` and 1 each in `Order.fs`, `OrderProcessor.fs` and `EquationMapping.fs`, and also in the GenORDER
   tests. No other project reads them.
3. **The cases of `Minimum` and `Maximum` become internal** (step 2). `MinIncl`, `MinExcl`, `MaxIncl` and `MaxExcl`
   (`GenSOLVER.Lib/Types.fs:25-36`) can now be used without `Minimum.create` and `Maximum.create`, which bypasses the
   check for a negative value. Only GenSOLVER uses the cases: 4 times in `Types.fs` and 51 times in `Variable.fs`.
   Outside GenSOLVER the names occur only as fields of a Dto, and in the frozen
   `benchmark/Informedica.GenSolver.Lib_v1`. An internal representation stops every other project and leaves
   `Variable.fs` unchanged.
4. **An FsCheck property for the solver pass** (step 5). That every solve sees positive values only now rests on the
   code: `Order.solve` is the only caller of `Solver.mapToSolverEqs` (`Order.fs:3865`). The property checks that no
   variable of an order holds 0 or a negative value after a generated sequence of order actions.
5. **Convert.** `excludeZero` converts an inclusive minimum of 0 to an exclusive one; an order with such a constraint
   still builds.
6. **Delete `Api.nonZeroNegative`** (`src/Informedica.GenSOLVER.Lib/Api.fs:90`) in step 1, with the unused binding
   that is its only use (`tests/Informedica.GenSOLVER.Tests/Tests.fs:181`).
7. **The changed error texts of step 2 are accepted.** The 399 differing stages of step 2 change only the layout of
   error texts, as described under Confidence.
8. **The module `Types` of GenSOLVER is no longer recursive** (step 2). `module rec Types` was needed for one forward
   reference only: `SolveResult` names `Exceptions.Message`, which is declared after it. `SolveResult` moves below the
   module `Exceptions`, and nothing else in `Types` refers forward.

## Benchmark results

RuleBench, run on `master` and on the branch on the same machine, and compared with `compare`. Every step must have no
differing stage, except step 2, which changes the layout of 399 error texts (decision 7).

| Step | Min-max calculation (s) | Value calculation (s) | Order solve (s) | Wall time (s) | Differing stages |
|---|---|---|---|---|---|
| prototype of steps 1 and 3, 2026-12-08 | 25.2 (25.1) | 12.1 (12.1) | 4.4 (4.4) | 43.4 (43.3) | 0 |
| prototype of steps 1 to 5, 2026-12-08 | 25.5 (25.1) | 12.2 (12.1) | 4.4 (4.4) | 43.9 (43.3) | 399 |
| step 2, 2026-12-08 | 25.5 (25.5) | 12.2 (12.3) | 4.4 (4.4) | 43.8 (44.1) | 399 |
| step 3, 2026-12-08 | 25.4 (25.7) | 12.3 (12.4) | 4.4 (4.5) | 43.8 (44.2) | 0 |
| step 4, 2026-12-08 | 25.3 (25.3) | 12.2 (12.2) | 4.3 (4.3) | 43.7 (43.5) | 0 |

The `master` times are in parentheses, at `661feeea` for the prototype rows, at `41f63ef6` for the step 2 row, at
`f612ebcf` for the step 3 row and at `bf0d5fd8` for the step 4 row. Each row is the mean of two runs. The `master`
runs of the second row are the runs of the first row, made earlier on the same day. In the step 2 row every
differing stage is an error in the min-max calculation, on `master` and on the branch. Of the 373 distinct error
texts, 371 differ only in line breaks and indentation, and the other 2 also lose the parentheses around a `Minimum`
inside a value range, as described under Confidence.

## Steps

Five pull requests on branches in the main worktree, one at a time, each from the prototype. The GenSOLVER steps come
first, because GenORDER builds on them. The prototype also adds a hook to `benchmark/RuleBench/Program.fs` that writes
the text of every failed result to a file when `RULEBENCH_DUMP` is set. That hook was a debug aid and does not
migrate.

### Step 1: GenSOLVER refuses a negative maximum and accepts a minimum of 0 on an increment

`src/Informedica.GenSOLVER.Lib/Variable.fs` and `Api.fs`:

- `Maximum.create` raises `ValueRangeNegativeValue` for a negative value.
- `ValueRange.minIsMultipleOf` returns true for an inclusive minimum of 0.
- `Api.nonZeroNegative` and the test binding that uses it (`Tests.fs:181`) are deleted.

Tests: a negative maximum, inclusive and exclusive, is refused and a maximum of 0 is allowed; an inclusive minimum of
0 is a multiple of an increment, and a range from 0 on an increment is a subset of itself; the property test of
`Maximum.multipleOf` expects the error for an exclusive maximum of 0.

### Step 2: the cases of Minimum and Maximum are internal, and Types is not recursive

A pure refactor of `src/Informedica.GenSOLVER.Lib/Types.fs`:

- The representations of `Minimum` and `Maximum` are `internal`, so code outside GenSOLVER can no longer build a
  `Minimum` or a `Maximum` without `Minimum.create` or `Maximum.create`, and so cannot build a negative bound.
- `module rec Types` becomes `module Types`, and `SolveResult` moves below the module `Exceptions`.
- The code style baseline loses five entries: the four for the missing comments on the cases, which the check does
  not report for an internal case, and the one for the blank lines before the module `Events`.

Tests: the existing GenSOLVER tests, unchanged. RuleBench: 399 stages with a changed error text (decision 7).

### Step 3: the constraints never hold an inclusive minimum of 0

`src/Informedica.GenORDER.Lib/OrderVariable.fs`:

- `Constraints.excludeZero`, called by `create`, `setMin`, `fromValueRange` and `map`.
- `zeroMinimumInUnit` replaces the copied code in `setToNonZeroPositive`, `applyOnlyMaxConstraints`,
  `applyOnlyMinIncrConstraints` and `applyConstraints`.

Tests: an inclusive minimum of 0 becomes exclusive through `create`, `setMin`, `fromValueRange` and `map`, and a
minimum above 0 stays inclusive; the TPN percentile tests that already exist.

### Step 4: the Constraints record is private

A pure refactor of GenORDER:

- The new file `src/Informedica.GenORDER.Lib/Constraints.fs`, compiled before `Types.fs`, holds the modules
  `ValueUnit` and `Variable` and the module `Constraints`, moved from the head of `OrderVariable.fs`. The module
  `Constraints` declares the record with a private representation, and the file ends with the type abbreviation
  `Constraints`. `Types.fs` loses its declaration of the record.
- `Constraints.getMin`, `getMax`, `getIncr` and `getValues` replace the reads of the fields in GenORDER and its
  tests. The three record expressions outside the module, in `setCalculatedConstraints`, `fixToValues` and the
  frequency of `Frequency.create`, use `Constraints.create`, `setValues` and `setIncr`.
- Call sites name the module `Constraints` instead of `OrderVariable.Constraints`, and the test aliases
  `module Constraints = OrderVariable.Constraints` go.
- Every function of the module that sets a minimum calls `excludeZero`, so no `Constraints` value holds an inclusive
  minimum of 0.
- The moved `fromValueRange` and `Units.noUnit` get a comment, and the code style baseline loses their two entries.

Tests: the existing GenORDER tests, with the accessors in place of the fields.

### Step 5: no variable of an order holds 0 after any order action

The new test file `tests/Informedica.GenORDER.Tests/SolvedOrderPropertyTests.fs`, after `OrderLawsTests.fs`:

- The generators pick a solved fixture of `RecipeTests.solvedFixtures` and one to five order actions on it: a reset,
  values, a readjust, or a set or recalculation of one of its variables (`ReferenceTests.allRefs`) with a generated
  choice (min, max, median, percentile, one of the first six values, or a step of up to three increments).
- A test checks that every solved fixture holds positive values only, and the property checks the same after every
  action that succeeds, over 100 generated scenarios. A failed action leaves the order as it was.

Tests only, nothing under `src/`. Step 5 closes #2335.
