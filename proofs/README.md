# GenSOLVER proofs

This folder records the defects found in the value range calculations of GenSOLVER
(`src/Informedica.GenSOLVER.Lib/Variable.fs`) and how each one was checked and fixed. It is
phase 1 of [#2300](https://github.com/informedica/GenPRES/issues/2300).

| File | Content |
| ---- | ------- |
| [BUGS.md](BUGS.md) | The defect ledger: each defect with its state, an example that shows it, the fix and the tests |
| `tests/Informedica.GenSOLVER.Tests/Soundness.fs` | The regression tests of the fixed defects, named after the defect |

## Commands

Run these from the repository root.

- Run the regression tests:
  `CI=true dotnet run --project tests/Informedica.GenSOLVER.Tests -- --filter Soundness --summary`
- Check the effect of a change on orders: run
  `dotnet run -c Release --project benchmark/RuleBench -- run benchmark/RuleBench/demo-orders.yaml.gz <result file>`
  once without and once with the change, then
  `dotnet run -c Release --project benchmark/RuleBench -- compare <result without> <result with>`.
  The comparison lists the orders whose results differ, and the times of both runs.

## Status

GS-1 and GS-2 are fixed. No defect is open.

## Tests, not proofs

The checks are tests. They run on the F# code itself, so no model of the code is needed, but a
test shows that the code is right for the cases it tries, not for every case.
