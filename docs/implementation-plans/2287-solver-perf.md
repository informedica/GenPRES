# Implementation plan for issue #2287: skip solver work that cannot change a variable

2026-12-07. Drafted for review. Line numbers are from `master` at `1631d600`. This implementation plan migrates the
prototype in the worktree `GenPRES-solver-perf`, branch `proto/solver-perf`, which is not committed. The prototype is
based on `b7717a2b`; GenSOLVER has not changed on `master` since then.

## Problem description

Solving the equations of an order takes most of the time of an order calculation, and most of that work changes
nothing. On the GenORDER test suite, 69% of the equation solves change no variable, and 82% of the single
calculations inside them change nothing. The issue lists five places where the solver does work whose result is
known in advance or is not used: the detection of the operator, the sorting of the queue, the calculation of a
variable from unchanged variables, applying a result that cannot restrict a variable, and building the increment of
a value set.

## Approaches considered

1. Change GenORDER so that it solves only the equations of the changed variables instead of calling `solveAll`.
   Attacks the 69% directly, but changes when GenORDER calls the solver; out of scope of #2287.
2. Faster arithmetic: cache results of BigRational and ValueUnit calculations. Not prototyped; the profile points at
   work that need not be done at all, not at slow arithmetic.
3. Skip the work whose result is known, in GenSOLVER alone, without a change to the results. Prototyped.

## Chosen approach

Approach 3, the five changes of the issue, in seven plan steps: the skip of a calculation from unchanged variables
is split into the part inside an equation and the part across equations, and the replacement of the changed
variables in one pass is a separate small step. Every step leaves the result of every solve unchanged: the same variables, the same
equations, the same errors. What a step changes is only how much work the solver does to get there.

The prototype instrumentation does not migrate: the counters and timers in `Utils.Perf`, the switches read from the
environment variables `P_OPS`, `P_SORT`, `P_DIRTY`, `P_REPL`, `P_FAST`, `P_INCR`, `P_LAZY`, `P_DETAIL` and
`P_REPORT`, and the verify modes. GenSOLVER is in the core ring, which reads no environment variables. Each step
ships only the new behaviour, without a switch. The lazy error list of `P_LAZY` gave no gain and is left out.

## Confidence

High for the results, medium for the size of the gain per step.

- **Results**: with every change on, all 1832 GenORDER and 209 GenSOLVER tests pass, with the same number of changed
  equations and changed calculations. The three changes that skip work (steps 4, 5 and 6) also ran in a verify mode
  that computes the original result too and raises on a difference; neither test suite raised. A benchmark of every
  prescribable production dose rule for the seven sample patients (25,257 orders) gave identical results for all
  66,762 stage results.
- **Gain**: solver time on the GenORDER test suite went from 33.2 s to 16.3 s with all changes, from 347 s to 227 s
  wall time on the production benchmark. The changes of steps 1 and 2 were measured together, not one by one; the
  numbers per step below are from the prototype and are not measured again.

## Open points for the maintainer

- **How the operator is detected once (step 1).** The prototype keeps the detection as it is and caches its result
  per closure class, when the closure captures no values; it reads the fields of the class through reflection. The
  alternative is that the callers pass the operator itself, for example as a union, so that no detection is needed.
  That changes the signature of the operators in `Variable` and `Equation`. The step follows the prototype.
- **How the solver knows which variables changed since an equation was last solved (step 5).** The prototype keeps a
  mutable dictionary inside `Solver.solve`, local to one solve, keyed by the kind of the equation and the names of
  its variables. The alternative is to carry the changed names with each equation on the queue. The step follows the
  prototype.
- **Step 3 is worth about 0.1 s.** Replacing the changed variables in one pass, without the duplicate check, saves
  little. It can be dropped.
- **The benchmark.** `benchmark/RuleBench` in the prototype worktree is not tracked. It compares the results of the
  current solver with those of a changed one over all production rules, and needs the production cache files. It
  can be added to `benchmark/` in its own pull request, so that every step can be checked with it, or stay outside
  the repository.
- **How a step shows its gain.** Without the instrumentation, a pull request can report the wall time of the GenORDER
  test suite, run in Release and sequenced, before and after. The prototype measured with
  `DOTNET_TieredCompilation=0` to make the runs comparable.

## Steps

Each step is one pull request within the limit of 200 changed source lines, through a script in
`src/Informedica.GenSOLVER.Lib/Scripts/` with its tests. Most changed functions are private (`Equation.calcVars`,
`Equation.loop`, `Equation.solve_`), so a script copies them with their callers up to the public function it shadows
(`Equation.solve`, `Solver.solve`). The tests in each script check the new function against the original for the
same input, besides the cases of the new behaviour. Step 5 needs step 4, which gives the equation solve the
variable to skip; the other steps do not depend on each other and can go in any order. The order below runs from the
smallest change to the largest. Each step deletes its script, and the step that
completes the plan closes #2287. Each step runs `dotnet fsi scripts/CheckCodeStyle.fsx`,
since GenSOLVER is a checked library.

### Step 1: detect the operator once

`src/Informedica.GenSOLVER.Lib/Utils.fs`: the active pattern `(|Mul|Div|Add|Sub|)` (`Utils.fs:89`) detects the
operator by calculating with it, about 3.5 times per calculation. The prototype keeps a concurrent dictionary from
the class of the operator closure to the detected case, and stores an entry only for a closure class without
fields, since a closure that captures a value could behave differently per instance. See the open point.

- Tests: each of the four operators, passed as `(*)`, `(/)`, `(+)` and `(-)` and as a lambda, gives the same case
  as the original pattern, the first and the second time; a closure that captures a value is detected again each
  time.

About 15 changed source lines. Saves about 2.3 s on the test suite.

### Step 2: sort the queue only after equations were put back

`src/Informedica.GenSOLVER.Lib/Solver.fs`, the inner `loop` of `solve` (`Solver.fs:107`):

- The queue is sorted (`Solver.fs:119`) only when equations were put back on it in the step before. An equation that
  is taken from the head of a sorted queue leaves a sorted tail, so after an unchanged or skipped equation the tail
  needs no sort. The loop carries whether its queue is sorted; the first pass sorts.
- The bound on the number of loops (`Solver.fs:113`) counts the equations once before the loop instead of in every
  pass. The number of equations on the queue and the accumulated equations together does not change in the loop.
- Tests: for the equations of the existing solver tests, the result of the new solve equals that of the original.

About 15 changed source lines. Saves about 3.2 s on the test suite.

### Step 3: replace the changed variables in one pass

- `src/Informedica.GenSOLVER.Lib/Equation.fs`: after `replace` (`Equation.fs:260`), `replaceAll vars eq`: each
  variable of the equation is replaced by the variable with the same name in vars, without building the equation
  again through the constructor with its duplicate check.
- `src/Informedica.GenSOLVER.Lib/Solver.fs`: `replace` (`Solver.fs:62`) maps `Equation.replaceAll` over the equations
  that contain a changed variable, instead of a fold that replaces one variable at a time.
- Tests: `replaceAll` gives the same equation as the fold of `replace`, for a product and a sum equation, with no,
  one and several matching variables.

About 10 changed source lines. Saves about 0.1 s; see the open point.

### Step 4: skip the calculation of a variable from unchanged variables, in an equation

`src/Informedica.GenSOLVER.Lib/Equation.fs`:

- `calcVars` (`Equation.fs:351`) takes the name of a variable to skip: that variable is not calculated in this pass.
- `loop` (`Equation.fs:419`) passes the name of the variable that changed in the pass before. A pass ends at the
  first variable that changes, so the other variables did not change since that variable was calculated from them,
  and calculating it again cannot change it. The first pass skips nothing.
- `solve_` (`Equation.fs:446`) and `solve` (`Equation.fs:539`) take the name to skip for the first pass;
  `solve onlyMinIncrMax log eq` keeps its signature and skips nothing, so the callers outside `Solver` do not change.
  The name of the function that takes the name is left to the step.
- Tests: for the equations of the existing equation tests, the result with the skip equals the result without it.

About 25 changed source lines. Measured together with step 5.

### Step 5: skip the calculation of a variable from unchanged variables, across equations

`src/Informedica.GenSOLVER.Lib/Solver.fs`, `solve` (`Solver.fs:92`):

- Per equation, the names of the variables that changed since the equation was last solved; no entry for an
  equation not yet solved. After a solve the entry is emptied; after an error it is removed. When a changed
  variable is replaced in an equation that has an entry, its name is added to that entry.
- When exactly one variable of an equation changed since it was last solved, the equation is solved with that
  variable skipped in the first pass (step 4). The equation was solved before, and only that variable changed since,
  so it cannot change by a calculation from the others.
- See the open point on how the changed names are kept.
- Tests: for the equations of the existing solver tests, the result equals that of the original solve; a solve with
  a variable that changes twice in a row gives the same result as the original.

About 40 changed source lines. Steps 3, 4 and 5 together with steps 1 and 2 took the solver time from 33.2 s to
22.7 s; steps 4 and 5 save about 5 s.

### Step 6: return the variable unchanged when the result cannot restrict it

`src/Informedica.GenSOLVER.Lib/Variable.fs`, in `ValueRange`, before `applyExpr` (`Variable.fs:3200`):

- `sortedSubset xs ys`: true when every value of the sorted array xs is in the sorted array ys, in one pass over both.
- `cannotRestrict y expr`: true when expr cannot restrict y, false when that is not known:
  - an unrestricted expr cannot restrict;
  - a value set cannot restrict a value set with the same unit whose values are all in it;
  - otherwise, when neither is a value set: the increment of expr is absent or equal to that of y, the minimum of
    expr is absent or not above that of y, and the maximum of expr is absent or not below that of y, each limit in
    the same unit, since a limit in another unit is converted by applying it, which is a change;
  - false in every other case.
- `applyExpr` returns y when `cannotRestrict y expr` is true, and applies expr as it does now otherwise.
- Tests: `cannotRestrict` for each case above and its counterpart; for generated value ranges, `applyExpr` returns
  the same value as the original, with the existing generators of `tests/Informedica.GenSOLVER.Tests/Tests.fs:11`.

About 50 changed source lines. Saves about 5.4 s.

### Step 7: do not build the increment of a value set that is not used

`src/Informedica.GenSOLVER.Lib/Variable.fs`, in `ValueRange.calc` (`Variable.fs:2914`), the case of a value set with
an increment, the last branch (`Variable.fs:3009`). `Increment.calcOpt` (`Variable.fs:216`) returns no increment for
an operator other than multiplication or addition, and none when the increments have more than 10 values together.
The branch builds the increment of the whole value set before `calcOpt` decides that:

- For an operator other than multiplication or addition, no increment, without building one.
- For multiplication or addition, the positive values of the set are taken in order, keeping each value that is not a
  multiple of a kept value, and stopping as soon as more than 10 are kept: then no increment. Otherwise the branch
  goes on as it does now.
- Tests: for value sets with no positive value, with 10 and with 11 values that are not multiples of each other, and
  with many multiples of few values, for each operator, the new branch gives the same increment as the original.

About 35 changed source lines. Saves about 1.0 s.
