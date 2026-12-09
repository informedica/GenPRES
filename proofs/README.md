# GenSOLVER proofs

Soundness checks of the value range operations in `src/Informedica.GenSOLVER.Lib/Variable.fs`, of
`Equation.solve` and of `Solver.solveAll` against a reference semantics. Part of
[#2300](https://github.com/informedica/GenPRES/issues/2300), phases 1 and 2.

| File | Content |
| ---- | ------- |
| [CORRESPONDENCE.md](CORRESPONDENCE.md) | The reference semantics, each property with its F# function and status, and every simplification of the checks |
| [BUGS.md](BUGS.md) | The defect ledger: each finding with its state, counterexample, fix and regression test |
| `tests/Informedica.GenSOLVER.Tests/Soundness.fs` | The reference membership, the generators, the properties and the regression tests |

## Commands

Run from the repository root:

- Check: `CI=true dotnet run --project tests/Informedica.GenSOLVER.Tests -- --filter Soundness --summary`,
  2000 cases per property, 200 for the solve properties.
- Stress: the same command with `SOUNDNESS_MAX_TEST=50000` in the environment; the solve properties
  run a tenth of that number.
- Orders: `dotnet run -c Release --project benchmark/RuleBench -- run benchmark/RuleBench/demo-orders.yaml.gz <result file>`
  on two builds, then `compare <before> <after>`, lists the orders of the fixture with other
  solved values, and the times.
- Picks: `dotnet run -c Release --project benchmark/RuleBench -- picks benchmark/RuleBench/demo-orders.yaml.gz <result file>`
  lists the value picks of the fixture that fail, the evidence of GO-1.

## Status

Phase 2 adds five property tests: `isSubSetOf`, and `Equation.solve` and `Solver.solveAll` in both
modes, each checking soundness and narrowing on systems with a known solution. They found GS-4
to GS-7: a range accepted as a subset of a value set, a value set of only 0 with an increment
range, a division by a value set with 0, and an overflow error in a system with a solution. Each
open finding has a `Falsified` test, and the properties hold except these findings. The four
properties of phase 1 hold on every sampled case. GS-1, GS-2, GS-3, GS-4, GS-5, SA-2 and
R1 are closed in [BUGS.md](BUGS.md). R1 closed with the `ValueRange` type of
[#1494](https://github.com/informedica/GenPRES/issues/1494): a value range holds non-negative values
only. Its follow-ups are upstream as well: no bound can be negative and an order variable holds
positive values only ([#2335](https://github.com/informedica/GenPRES/issues/2335)), and the bounds
of `calc` use three sign classes ([#2337](https://github.com/informedica/GenPRES/issues/2337)).
GS-3, the subset check without an increment
([#2345](https://github.com/informedica/GenPRES/issues/2345)), came from a code review, not from
the properties. GO-1, an order that offers values no complete order reaches, is closed by the
fixes of [#2324](https://github.com/informedica/GenPRES/issues/2324) and
[#2325](https://github.com/informedica/GenPRES/issues/2325) in GenORDER.
SA-3, the solver loop on a ring without increments, is closed by the termination ruling: the loop
cap is the termination guarantee.

`## Statements` in [BUGS.md](BUGS.md) restates the claims of section 3.2: soundness and narrowing
hold for single operations and, except GS-6 and GS-7, for solves of sampled systems without a variable
defined through itself, termination is falsified and holds within
the loop cap, completeness is falsified, and `solved_statement`, `completeness_except` and
`order_independence_statement` are open.

## The link to the F\#

The properties are tests, not proofs. They run on the F# itself, so the result needs no
correspondence between a model and the code, but they establish each property for the sampled
cases only. [CORRESPONDENCE.md](CORRESPONDENCE.md) lists the bounds of the sample: the units, the
values, the size of value sets and increments, and the scope of single operations.

`Reference.mem` defines membership from the parts of a range, independently of
`ValueRange.contains`. A property compares the result of an operation with the members it must
hold, so a fault shared by `contains` and the operation still fails it.
