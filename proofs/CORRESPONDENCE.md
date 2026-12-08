# Correspondence

The map between the reference semantics of a value range and the F# implementation in
`Informedica.GenSOLVER.Lib`, with every simplification the checks make. Part of
[#2300](https://github.com/informedica/GenPRES/issues/2300), phases 1 and 2. Findings go in the
[defect ledger](BUGS.md).

## Reference semantics

A value range denotes a set of non-negative rationals
([ruling R1](BUGS.md#r1)). The checks compare base values, so a range in
milligram and a range in gram share one scale. `Reference.mem` in
`tests/Informedica.GenSOLVER.Tests/Soundness.fs` defines membership, independently of the
library's `ValueRange.contains`, as x ≥ 0 and:

| Case | Members |
| ---- | ------- |
| `Min m` | every x above m, inclusive or exclusive |
| `MinMax`, `MinIncr`, `MinIncrMax` | the intersection of the parts |
| `ValSet s` | the values of s |

An increment i holds every x with x / v an integer for a value v of i, so 0 lies on every
increment. The non-negative and the positive value ranges are `Min` of 0, inclusive or exclusive,
in the zero unit.

The library matches the reference domain at construction: `Minimum.create`, `Maximum.create` and
`ValueSet.create` raise `ValueRangeNegativeValue` for a negative value, and the cases of `Minimum`
and `Maximum` are internal to GenSOLVER. In min and max mode `calc` computes the bounds of a
result in `MinMaxCalculator` from three sign classes of each operand: a minimum above 0, a minimum
of 0, and the range 0..0. Every non-empty range of the reference domain falls in one of them; any
other range raises `ValueRangeMinMaxException`.

## Properties

| Property | Implementation | Statement | Status |
| -------- | -------------- | --------- | ------ |
| calc all values contains every result | `ValueRange.calc false` (`^*`, `^/`, `^+`, `^-`) | x1 ∈ r1, x2 ∈ r2 and x1 op x2 ≥ 0 imply x1 op x2 ∈ calc op r1 r2 | holds |
| calc min incr max contains every result | `ValueRange.calc true` (`@*`, `@/`, `@+`, `@-`) | as above | holds |
| applyExpr keeps the members of both ranges | `ValueRange.applyExpr` (`@<-`) | x ∈ y and x ∈ e imply x ∈ applyExpr y e | holds |
| applyExpr adds no member | `ValueRange.applyExpr` | x ∈ applyExpr y e implies x ∈ y | holds |
| isSubSetOf accepts members of the range only | `ValueRange.isSubSetOf` | isSubSetOf b a and x ∈ a imply x ∈ b | holds except GS-4 |
| Equation.solve keeps the solution and narrows | `Equation.solve`, both modes | for a solution s with s(v) ∈ D(v) for every v: s(v) ∈ D'(v) and D'(v) ⊆ D(v) | holds except GS-5, GS-6 |
| Solver.solveAll keeps the solution and narrows | `Solver.solveAll`, both modes | as above, for a system of 1 to 4 equations | holds except GS-5, GS-6, GS-7 |

A property holds "except F" when every counterexample it finds is attributed to finding F; a
counterexample without an attribution fails the run. An open finding gets a `Falsified` test with a
fixed counterexample, which fails once the finding no longer reproduces, and an attribution in the
properties. A closed finding keeps its counterexample as a `Closed` regression test. A
counterexample to a claim of section 3.2 is a `Falsified` test named after its `_falsified`
statement. The open findings of the properties are GS-4 to GS-7.

A solve property generates a solution first and then a range per variable that holds its value,
so every system it solves has a solution. An error of such a system counts as a lost solution,
except `SolverTooManyLoops`, a stated outcome by the termination ruling. An exception outside the
solver exceptions counts as a counterexample. Attribution: `ValueRangeEmptyIncrement` to GS-5, a
`DivideByZeroException` to GS-6, `ValueRangeMinOverFlow` and `ValueRangeMaxOverFlow` to GS-7, and
in `isSubSetOf` a range accepted against a value set to GS-4.

## Simplifications

The checks are tests, not proofs. They establish the properties for the sampled cases only:

1. **Sampled members.** A range contributes at most 8 members, built from its bounds and up to 40
   steps of its increment, with offsets in the base unit. A range without a maximum is sampled up
   to its minimum plus 20 base units.
2. **Units.** Milligram and gram only. Count, time and composite units are not generated.
3. **Values.** Numerators 0 to 30, denominators 1, 2, 3, 4 or 10. A value set holds at most 5
   values, so `ValSet × ValSet` in all-values mode always takes the exact branch. The
   `MAX_CALC_COUNT` fallback to minimum and maximum, the `MAX_BIGINT` overflow checks and the
   increment cap of 10 values in `Increment.calcOpt` are not reached.
4. **Increments.** One in three generated increments has two values; the others have one.
5. **Exceptions.** In the properties of single operations a call that raises counts as passing:
   the solver refuses rather than returns a wrong range. A failing property reports the share of
   cases that raised. The solve properties count an error as a lost solution; see Properties.
6. **Systems.** Count units only. 2 or 3 free variables and 1 to 4 equations, each defining a new
   variable as the sum or product of two variables defined before it, so no variable is defined
   through itself; equations share variables. Values of the solution from the value generator,
   products and sums of them for the defined variables. A range per variable of one of eight kinds
   that holds the value of the solution. A variable outside every equation keeps its range.
7. **Scope.** Single operations, `isSubSetOf`, one `Equation.solve` of a single equation, and
   `Solver.solveAll` on the systems above. Systems with a variable defined through itself, equations
   with more than two terms on the right, `Solver.solveVariable`, the order of `sortQue` and the
   `Variable` wrappers are not checked.
