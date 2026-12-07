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
variables in one pass is a separate small step. Every step leaves the result of every solve unchanged: the same
variables, the same equations, the same errors. What a step changes is only how much work the solver does to get there.

A step 0 before them adds a benchmark that runs the orders of a representative data fixture through the solver and
records the outcome, a hash of the results and the time of each order. It gives the baseline, and every later step
is compared with the step merged before it: the same results, and the time it saves.

The prototype instrumentation does not migrate: the counters and timers in `Utils.Perf`, the switches read from the
environment variables `P_OPS`, `P_SORT`, `P_DIRTY`, `P_REPL`, `P_FAST`, `P_INCR`, `P_LAZY`, `P_DETAIL` and
`P_REPORT`, and the verify modes. GenSOLVER is in the core ring, which reads no environment variables. Each step
ships only the new behaviour, without a switch. The lazy error list of `P_LAZY` gave no gain and is left out.

## Confidence

High for the results, medium for the size of the gain per step.

- **Results**: with every change on, all 1832 GenORDER and 209 GenSOLVER tests pass, with the same number of changed
  equations and changed calculations. The three changes that skip work (steps 4 and 5 together, step 6, step 7)
  also ran in a verify mode that computes the original result too and raises on a difference; neither test suite
  raised. The verify mode compares results, not errors; see step 6. A benchmark of every
  prescribable production dose rule for the seven sample patients (25,257 orders) gave identical results for all
  66,762 stage results.
- **Gain**: solver time on the GenORDER test suite went from 33.2 s to 16.3 s with all changes, from 347 s to 227 s
  wall time on the production benchmark. The changes of steps 1 and 2 were measured together, not one by one; the
  numbers per step below are from the prototype and are not measured again.

## Open points for the maintainer

None.

## Benchmark results

Each step fills in its row, from the benchmark of step 0, run on the same machine with the same settings as the
baseline. A step is compared with the row above it, which is the step merged before it.

| Step | Min-max calculation (s) | Value calculation (s) | Order solve (s) | Wall time (s) | Differing results |
|---|---|---|---|---|---|
| 0, baseline | 33.4 | 11.5 | 7.1 | 54.7 | |
| 1, dropped | | | | | |
| 2 | 29.4 | 9.9 | 5.8 | 47.5 | 30 error texts, stack frames only |
| 3, dropped | | | | | |
| 4 | 26.6 | 9.3 | 5.9 | 44.2 | 30 error texts, stack frames only |
| 5, dropped | | | | | |
| 6 | 22.5 | 7.7 | 4.5 | 37.2 | 30 error texts, stack frames only |
| 7, dropped | | | | | |

## Steps

Step 0 adds the benchmark and records the baseline; every other step needs it. Steps 1 to 7 are each one pull
request within the limit of 200 changed source lines, through a script in `src/Informedica.GenSOLVER.Lib/Scripts/`
with its tests. Most changed functions are private (`Equation.calcVars`, `Equation.loop`, `Equation.solve_`), so a
script copies them with their callers up to the public function it shadows (`Equation.solve`, `Solver.solve`). The
tests in each script check the new function against the original for the same input, besides the cases of the new
behaviour. Step 5 needs step 4, which gives the equation solve the variable to skip; the other steps do not depend on
each other and can go in any order. The order below runs from the smallest change to the largest. Each step deletes
its script, and the step that completes the plan closes #2287. Each step runs `dotnet fsi scripts/CheckCodeStyle.fsx`,
since GenSOLVER is a checked library.

Every step from 1 to 7 ends with the same benchmark check: the benchmark of step 0 runs on the branch of the step,
in Release with `DOTNET_TieredCompilation=0`, on the machine of the baseline, and its result file is compared with
the result file of the step merged before it. The step passes when no order has a different outcome or hash in any
stage; the summary goes into its row under Benchmark results.

### Step 0: the benchmark and the baseline

A new benchmark project, `benchmark/RuleBench/`, after the prototype's, with the existing `benchmark/ScenarioBench/`
as the model for the project file. It references GenORDER and compiles
`tests/Informedica.GenORDER.Tests/SamplePatients.fs`, as `ScenarioBench` compiles `Scenarios.fs`.

- **Data fixture**: the benchmark runs on a representative data fixture in the repository,
  `benchmark/RuleBench/demo-orders.yaml.gz`, so that anyone can run it without the production cache files. It holds
  the medications of the orders as medication text (`MedicationText.toString`), gzipped. Chosen by the maintainer on
  2026-12-07, apart from the gzip.
- **Fixture command**: builds the full set once: for each sample patient, the medications of every prescribable rule
  (`FilterHelpers.getPrescribableRules`, `Medication.fromRule`), as the prototype enumerates them. The products come
  from the demo cache files; the command refuses to run when `GENPRES_PROD` is 1. The rules come from the
  spreadsheet that `GENPRES_URL_ID` names, read from the environment and then from the `.env` file, as the maintainer
  chose on 2026-12-07: the demo spreadsheet has no `calc_weight` and `calc_height` sheets, without which the
  resources do not load. Without `GENPRES_URL_ID` the command stops. A medication whose text does not read back is
  left out and counted. The key of an entry is the patient, the id of the dose rule, the number of the medication
  for that rule and the generic. The full set, 25,111 medications, is not kept in the repository.
- **Sample command**: the fixture is a sample of the full set, as the maintainer chose on 2026-12-07. Within each
  patient and order type, the orders are sorted by their time in a run of the full set, and every sixth is taken:
  4,182 orders. Against the full set, the sample has the same share of each patient (within 0.1%) and of each stage
  outcome (within 0.2%), the same share of the time per stage (64, 22 and 14%, within 1%), and a time per order of
  11.8 ms against 12.5 ms on average. A run takes under a minute instead of 5 to 6 minutes.
- **Run**: every order of the fixture (`Medication.toOrder`) runs through the min-max calculation, the value
  calculation and the order solve (`OrderProcessor.processPipeline` with `CalcMinMax`, `CalcValues`, `SolveOrder`).
  A stage that fails ends the order. Reading the fixture and building the orders is not timed.
- **Result file**: per order and stage, the outcome (a result, an error or an exception), a hash of every value of
  every variable, and the time. The hash is taken over its own text of each value range, with every value: the
  display text of a value range leaves out the middle values of a value set with more than 10 values. The hash
  leaves out what differs between two runs of the same solver: the order id and the line numbers in an exception
  text. The run prints the wall time and the time per stage.
- **Compare**: a second command takes two result files and prints the orders and stages whose outcome or hash
  differs, and the time per stage and the wall time of both, with the ratio. The prototype has no compare command;
  it compared the files by hand.
- The prototype's references to the instrumentation (`Perf.reset`, `Perf.report`) are left out.
- **Baseline**: the benchmark runs on `master` before step 1; its summary is the first row under Benchmark results.
  The result files are not kept in the repository: a step runs the benchmark on `master` and on its branch, on the
  same machine, and compares the two. On the full set, two runs of the same build gave no differing results and
  times within 2%.
- **Numbers**: every step writes its summary into its row of the table under Benchmark results in this plan. Chosen
  by the maintainer on 2026-12-07.
- **No script**: the benchmark is a tool in `benchmark/`, outside `src/`, like the existing benchmarks, and is added
  without a script. Chosen by the maintainer on 2026-12-07.

- `SamplePatients.fs` opens `Expecto.Flip`, so the benchmark references Expecto from the Test group.
- `build/Build.fs`: the benchmark is added to the `BenchmarkBuild` target, which the `benchmark` job of
  `.github/workflows/build.yml` runs. That job only builds the benchmarks; it never runs them.

No shipped source lines. The benchmark is about 370 lines, besides the fixture.

### Step 1: detect the operator once (dropped)

Dropped by the maintainer on 2026-12-07, because neither way of detecting the operator less often gave a notable
gain. On the sample fixture, two runs of each variant gave these mean wall times:

- the prototype without switches: 55.8 s, the same as the baseline
- the prototype with the operator cache of `P_OPS`: 53.0 s
- the operator detected once at the start of `ValueRange.calc` and passed to the minimum and maximum calculation and
  to the increment calculation: 55.2 s

Two runs of the same build differ by up to 3 s, so neither gain stands out from the noise. One detection takes
about 2.9 microseconds. None of the variants changed a result.

The step as it was planned:

`src/Informedica.GenSOLVER.Lib/Utils.fs`: the active pattern `(|Mul|Div|Add|Sub|)` (`Utils.fs:89`) detects the
operator by calculating with it, about 3.5 times per calculation. The prototype keeps a concurrent dictionary from
the class of the operator closure to the detected case, and stores an entry only for a closure class without
fields, since a closure that captures a value could behave differently per instance.

- Tests: each of the four operators, passed as `(*)`, `(/)`, `(+)` and `(-)` and as a lambda, gives the same case
  as the original pattern, the first and the second time; a closure that captures a value is detected again each
  time.
- Benchmark: compared with the baseline; no differing result, and the summary in row 1 under Benchmark results.

About 15 changed source lines. Saves about 2.3 s on the test suite.

### Step 2: sort the queue only after equations were put back

`src/Informedica.GenSOLVER.Lib/Solver.fs`, the inner `loop` of `solve` (`Solver.fs:107`):

- The queue is sorted (`Solver.fs:119`) only when equations were put back on it in the step before. An equation that
  is taken from the head of a sorted queue leaves a sorted tail, so after an unchanged or skipped equation the tail
  needs no sort. The loop carries whether its queue is sorted; the first pass sorts.
- `solve` takes the sort function as the parameter `sortQue` (`Solver.fs:92`), and `Api.solve` and
  `Constraint.solve` pass on the function of their caller. The step holds for a sort function that returns the tail
  of a sorted queue in the same order. The default `sortQue` (`Solver.fs:76`), a stable sort on the count of each
  equation, does, and so does the function that keeps the order, used in
  `tests/Informedica.GenSOLVER.Tests/Tests.fs:162`. No caller in `src/` outside GenSOLVER passes a sort function.
- The bound on the number of loops (`Solver.fs:113`) counts the equations once before the loop instead of in every
  pass. The number of equations on the queue and the accumulated equations together does not change in the loop.
- Tests: for the equations of the existing solver tests, the result of the new solve equals that of the original.
- Benchmark: compared with the step merged before it; no differing result, and the summary in row 2 under
  Benchmark results.

About 15 changed source lines. Saves about 3.2 s on the test suite.

Measured on 2026-12-07, three runs of `master` and of the branch in turn: wall time 50.8 s on `master` against
47.5 s, 6.6% less, with each stage between 5% and 12% faster. In 30 stages the error text differs, in the stack trace
of an exception only: `loop` takes two more parameters, which changes its frame. With the stack trace lines left
out, the text of all 719 stages that end in an error or an exception is the same on both.

### Step 3: replace the changed variables in one pass (dropped)

Dropped by the maintainer on 2026-12-07, because replacing the changed variables in one pass gave no gain. On the
sample fixture, with step 2 merged, three alternating runs of each build gave these mean wall times:

- master: 47.6 s
- the changed variables replaced in one pass with replaceAll: 47.8 s

No stage differed by more than 2% in any run, which is within the noise between two runs of the same build. The
differing results were the same 30 error texts as in step 2, whose stack frames change with the call path.

The step as it was planned:

- `src/Informedica.GenSOLVER.Lib/Equation.fs`: after `replace` (`Equation.fs:260`), `replaceAll vars eq`: each
  variable of the equation is replaced by the variable with the same name in vars, without building the equation
  again through the constructor with its duplicate check.
- `src/Informedica.GenSOLVER.Lib/Solver.fs`: `replace` (`Solver.fs:62`) maps `Equation.replaceAll` over the equations
  that contain a changed variable, instead of a fold that replaces one variable at a time.
- Tests: `replaceAll` gives the same equation as the fold of `replace`, for a product and a sum equation, with no,
  one and several matching variables.
- Benchmark: compared with the step merged before it; no differing result, and the summary in row 3 under
  Benchmark results.

About 10 changed source lines. Saves about 0.1 s.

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
- Benchmark: compared with the step merged before it; no differing result, and the summary in row 4 under
  Benchmark results.

About 25 changed source lines. Measured together with step 5.

Measured on 2026-12-07, three runs of `master` and of the branch in turn: wall time 47.7 s on `master` against
44.2 s, 7.2% less; the min-max calculation is 10% faster and the value calculation 6%, the order solve is the same.
`solve_` and `solve` do not take the name to skip: step 5, which was to add the parameter with its caller, was
dropped. The same 30 stages as in step 2 differ, in the stack trace of an exception only; with the stack
trace lines left out, the text of all 719 stages that end in an error or an exception is the same on both.

### Step 5: skip the calculation of a variable from unchanged variables, across equations (dropped)

Dropped by the maintainer on 2026-12-07, because the gain was about 2%, below the 5% a step must give. On the sample
fixture, with step 4 merged, three alternating runs of each build gave these mean wall times:

- master: 45.3 s
- the variable that changed alone since the last solve skipped in the first pass: 44.4 s

The min-max and value calculations were 1% to 7% faster, the order solve 0% to 3% slower; one of the three runs
alone gave 4%. The new tests did pass. The changed names were kept in a dictionary inside `Solver.solve`, local to
one solve, keyed by the kind of the equation and the names of its variables.

The step as it was planned:

`src/Informedica.GenSOLVER.Lib/Solver.fs`, `solve` (`Solver.fs:92`):

- Per equation, the names of the variables that changed since the equation was last solved; no entry for an
  equation not yet solved. After a solve the entry is emptied; an error ends the solve. When a changed
  variable is replaced in an equation that has an entry, its name is added to that entry.
- When exactly one variable of an equation changed since it was last solved, the equation is solved with that
  variable skipped in the first pass (step 4). The equation was solved before, and only that variable changed since,
  so it cannot change by a calculation from the others.
- The changed names are kept in a mutable dictionary inside `Solver.solve`, local to one solve, keyed by the kind of
  the equation and the names of its variables.
- Tests: for the equations of the existing solver tests, the result equals that of the original solve; a solve with
  a variable that changes twice in a row gives the same result as the original.
- Benchmark: compared with the step merged before it; no differing result, and the summary in row 5 under
  Benchmark results.

About 40 changed source lines. Steps 3, 4 and 5 together with steps 1 and 2 took the solver time from 33.2 s to
22.7 s; steps 4 and 5 save about 5 s.

### Step 6: return the variable unchanged when the result cannot restrict it

`src/Informedica.GenSOLVER.Lib/Variable.fs`, in `ValueRange`, before `applyExpr` (`Variable.fs:3200`):

- `sortedSubset xs ys`: true when the values of the sorted array xs are distinct and every one of them is in the
  sorted array ys, in one pass over both. `ValueSet.create` sorts the values but keeps a duplicate, and an
  intersection removes it, so a value set with a duplicate value changes when a value set is applied to it.
- `cannotRestrict y expr`: true when expr cannot restrict y, false when that is not known:
  - an unrestricted expr cannot restrict;
  - a value set cannot restrict a value set with the same unit whose values are all in it;
  - false when y has an increment and a maximum of 0: `create` makes such a range when the maximum is below the
    increment, and applying any maximum to it raises `ValueRangeMaxShouldHaveOneValue`;
  - otherwise, when neither is a value set: the increment of expr is absent or equal to that of y, the minimum of
    expr is absent or not above that of y, and the maximum of expr is absent or not below that of y, each limit in
    the same unit, since a limit in another unit is converted by applying it, which is a change;
  - false in every other case.
- `applyExpr` returns y when `cannotRestrict y expr` is true, and applies expr as it does now otherwise.
- Applying a minimum or a maximum checks the numerator and the denominator of the new limit first, and raises
  `ValueRangeMinOverFlow` or `ValueRangeMaxOverFlow` for a value above `Constants.MAX_BIGINT`, also when the new
  limit does not restrict (`Minimum.restrict`, `Variable.fs:604`; `Maximum.restrict`, `Variable.fs:917`). The
  shortcut keeps that error: the minimum and the maximum of expr pass the same checks before `applyExpr` returns y.
  The prototype skips these checks; its verify mode could not see this, because it raised the error of the original
  in either case.
- Tests: `cannotRestrict` for each case above and its counterpart; a minimum and a maximum of expr that do not
  restrict y but have a denominator above `Constants.MAX_BIGINT` raise the same error as the original; for generated
  value ranges, `applyExpr` returns the same value, or raises the same error, as the original. The generators in
  `tests/Informedica.GenSOLVER.Tests/Tests.fs:11` make BigRational values, pairs and lists of them, and no value
  ranges, so the step adds a generator of value ranges built on them.
- Benchmark: compared with the step merged before it; no differing result, and the summary in row 6 under
  Benchmark results.

About 50 changed source lines. Saves about 5.4 s.

### Step 7: do not build the increment of a value set that is not used (dropped)

Dropped by the maintainer on 2026-12-07, because the gain was about 2.6%, below the 5% a step must give. On the
sample fixture, with step 6 merged, three alternating runs of each build gave these mean wall times:

- master: 37.4 s
- the increment of a value set not built when it is not used: 36.5 s

The min-max calculation was 1% to 3% faster, the value calculation 2% to 4% and the order solve 5% to 6%; no stage
gave a different result. The new tests did pass.

The step as it was planned:

`src/Informedica.GenSOLVER.Lib/Variable.fs`, in `ValueRange.calc` (`Variable.fs:2914`), the case of a value set with
an increment, the last branch (`Variable.fs:3009`). `Increment.calcOpt` (`Variable.fs:216`) returns no increment for
an operator other than multiplication or addition, and none when the number of values of the first increment is
more than 10 divided by the number of values of the second (`Variable.fs:223`).
The branch builds the increment of the whole value set before `calcOpt` decides that:

- A value set without a positive value goes the current way: `Increment.create` raises `ValueRangeEmptyIncrement`
  (`Variable.fs:83`), for every operator. The prototype checks this first as well.
- Otherwise, for an operator other than multiplication or addition, no increment, without building one.
- Otherwise, for multiplication or addition, the positive values of the set are taken in order, keeping each value
  that is not a multiple of a kept value, and stopping as soon as more than 10 are kept: then no increment, since 10
  divided by more than 10 is 0. Otherwise the branch goes on as it does now.
- Tests: for value sets with no positive value, with 10 and with 11 values that are not multiples of each other, and
  with many multiples of few values, for each operator, `ValueRange.calc` gives the same value range, or raises the
  same error, as the original; among them a subtraction of an increment of 1 from a value set of 0, which raises
  `ValueRangeEmptyIncrement`.
- Benchmark: compared with the step merged before it; no differing result, and the summary in row 7 under
  Benchmark results.

About 35 changed source lines. Saves about 1.0 s.
