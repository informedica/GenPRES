# Implementation plan for issue #2149: the workbench totals are checked against the norms of the order plan

2026-11-30. Line numbers are from `master` after the merge of #2154.

## Problem description

Since #2142 the prescriber can set the norm of an intake total for the patient. The norms are part of the order
plan (`OrderPlan.Norms`). The totals of the order plan and of the nutrition page are checked against them, but the
totals of the workbench order on the Prescribe page are not: they come from the evaluation of the workbench context,
and `PlanContext.evaluateSettled` (`src/Informedica.GenORDER.Lib/OrderPlan.fs:168`) reads the Totals rows unadjusted.

So a new order is checked against the standard norm, where the order plan it is added to uses the norm set for the
patient: a workbench order of 10 ml/kg/dag against a standard norm with a minimum of 100 shows too low, also after
the prescriber set the volume norm to 0 - 100 on the order plan.

The three pages that show the totals view also learn in different ways which norms were adjusted: the order plan
page and the nutrition page from the norms of the order plan, the Prescribe page from none
(`src/Informedica.GenPRES.Client/Pages/GenPres.fs:325`). While a request that sets a norm runs, the order plan page
already shows the new norms beside totals calculated with the old ones (`OrderPlanState.meanwhile`), so the notice
of adjusted norms can name a norm the totals beside it do not use yet.

## Approaches considered

For the norms of the workbench totals:

1. The workbench request carries the norms of the order plan, and the workbench machine refreshes its totals when
   the norms change. This copies the norms of the order plan into the state of the workbench machine and needs a
   message to keep the copy right, also when the patient is cleared or changes.
2. The Prescribe page gets the workbench totals from a totals query that the client derives from its state, the
   workbench context and the norms of the order plan, as it derives the totals query of the nutrition page
   (`Client.totalsQuery`, `src/Informedica.GenPRES.Client.Core/Client.fs:142`). The client queries again whenever
   the derived query changes (`Client.fs:583-597`), so the totals follow every change of the norms and of the patient
   without a copy.

For the notice and the colour of the pencil on each page:

- a. Each page passes the norms its totals were calculated with.
- b. Each total carries whether its norm was adjusted for the patient, set by GenORDER where the totals are
  calculated, and the totals view reads the notice and the colour of the pencil from the totals it shows.

## Chosen approach

Approach 2 with b, chosen by the maintainer. The norms stay in one place, the state of the order plan machine, and
everything else is derived from the state.

- **Every total is calculated in one place.** All totals go through `OrderContext.totalsFor`
  (`src/Informedica.GenORDER.Lib/OrderContext.fs:2070`) to `Totals.getTotals` (`Totals.fs:355`). `getTotals` takes
  the norms, adjusts the Totals rows with `Totals.adjust` itself, and marks each total whose row it adjusted; no
  caller adjusts the rows on its own any more.
- **Each total says whether its norm was adjusted**: `IntakeTotal.Adjusted`, in GenORDER and in the contract. The
  totals view names the adjusted totals in its notice and colours their pencil from this field, so the notice always
  matches the norm text, the state and the colour beside it, on every page and also while a request runs.
- **The workbench totals come from a derived query.** `Client.workbenchTotalsQuery` derives, on the Prescribe page,
  the query of the workbench context (`OrderContextState.workbenchContext`) with the norms of the order plan, and
  no norms when there is no order plan. The loader fetches the totals again whenever the query changes, as it does
  for the nutrition totals. A norm that is set or reset, a cleared patient and a new patient each change the query,
  so the Prescribe totals follow them.
- **The server answers the query with the totals of the context over every scenario**, as the workbench totals are
  calculated today (`OrderContext.contextTotals`), against the Totals rows adjusted with the norms. It does not
  evaluate the context, so the filter, the scenarios and the choices of the prescriber stay as they are. The totals
  query of the nutrition page cannot be used, because it counts only a context narrowed to a single order
  (`OrderPlan.totalsOver`). The server checks the norms as it checks the norms of `SetNorms`.
- **The workbench request does not change.** The totals that the evaluation of the workbench returns are no longer
  shown; the Prescribe page shows the totals of the query.

## Confidence

Medium-high. There is no prototype, but every part follows a pattern that exists: the totals query of the nutrition
page for the derived query and its loader, and #2142 step 2 for the new field in GenORDER, the contract and the
stored order plan.

## Steps

### Step 1: every total is calculated with the norms and says whether its norm was adjusted, in GenORDER

A migration of a script for GenORDER, with its tests.

- `src/Informedica.GenORDER.Lib/Types.fs`: `IntakeTotal.Adjusted: bool`.
- `src/Informedica.GenORDER.Lib/Totals.fs`: `getTotals` takes the norms, adjusts the rows and sets `Adjusted` on
  each total whose row matches a valid norm; the Dto of a total stores the field.
- `src/Informedica.GenORDER.Lib/OrderContext.fs`: `totalsFor`, `contextTotalsFor` and `contextTotals` take the
  norms instead of adjusted rows.
- `src/Informedica.GenORDER.Lib/OrderPlan.fs`: `recalculate` and `totalsOver` pass the norms instead of adjusting the
  rows; `PlanContext.evaluateOutcome` (`OrderPlan.fs:137`) and `PlanContext.evaluateSettled` take the norms.
- The callers pass the norms they have: `ServerApi.Adapters.fs` the norms of the order plan for a context of the
  order plan and for the totals query of the nutrition page, and no norms for the evaluation of the workbench and the
  linked orders, whose totals the Prescribe page no longer shows after step 4; `StandardOrder.fs:48` no norms, since
  a standard order of the emergency list or the standard infusions belongs to no order plan. The contract has no
  `Adjusted` yet, so the server mapper leaves it out, with a stop-gap that carries the issue number.
- `src/Informedica.GenPRES.Server/ServerApi.SqlAdapters.fs`: the structure version of the stored order plan goes from
  21 to 22, since the Dto of a total stores `Adjusted`; a stored version 21 row loads as unreadable, as GenPRES is in
  alpha and has no stored data to keep. `tests/Informedica.GenPRES.Server.Tests/SqlRecordTests.fs` and its fixture
  move to version 22, with `Adjusted` in the fixture.
- Tests in `tests/Informedica.GenORDER.Tests/`: a total with an adjusted norm is checked against it and is marked
  adjusted; a total of a row without a norm is not; an invalid norm adjusts nothing; the Dto round-trips the field.

About 40 changed source lines.

### Step 2: the contract carries the field, and the server answers the totals query of a context

A migration of a script for the contract and the server, with its tests.

- `src/Informedica.GenPRES.Shared/Types.fs`: `IntakeTotal.Adjusted: bool`; the server mapper maps it both ways and
  the stop-gap of step 1 goes.
- `src/Informedica.GenPRES.Shared/Api.fs`: the record `ContextTotalsQuery` with the order context and the norms, and
  `processContextTotals` in the API, which returns the totals.
- `src/Informedica.GenPRES.Server/ServerApi.Ports.fs` and `ServerApi.Adapters.fs`: `OrderContextPort.totals`
  calculates the totals of a context over every scenario with the norms.
- `src/Informedica.GenPRES.Server/ServerApi.Commands.fs` and `ServerApi.CompositionRoot.fs`: the handler parses the
  context, checks the norms with `validNorms` and calls the port.
- Tests in `tests/Informedica.GenPRES.Server.Tests/`: the mapper carries `Adjusted`; the totals of a context with
  two scenarios count both; a norm gives totals checked against it and marked adjusted; the context is not evaluated;
  a norm that is not valid is refused. The fixtures that build a total get the new field.

About 50 changed source lines.

### Step 3: the client derives the workbench totals query and loads it

A migration of a script for Client.Core, with its tests.

- `src/Informedica.GenPRES.Client.Core/Client.fs`: `workbenchTotalsQuery` derives the query from the state: on the
  Prescribe page, the workbench context with the norms of the order plan, or no norms without an order plan; None
  without a workbench context or on another page. `transition` asks the loader to query again when the query
  changed, next to the totals query of the nutrition page.
- `src/Informedica.GenPRES.Client.Core/StateMachines/LoaderMachine.fs`: the message `QueryWorkbenchTotals`, the
  effect `FetchWorkbenchTotals`, the landing and the state `WorkbenchTotals`, numbered as the nutrition totals, so an
  older answer never replaces a newer one.
- `src/Informedica.GenPRES.Client.Core/Policies/BusyPolicy.fs` and `ServerErrorPolicy.fs`: the new load disables no
  page, as the nutrition totals do, and has its error source.
- `src/Informedica.GenPRES.Client.Core/Trail.fs`: the lines of the new message, effect and landing.
- Tests in `tests/Informedica.GenPRES.Client.Core.Tests/`: the query holds the norms of the order plan; a norm set
  or reset changes the query; after a patient with a volume norm is cleared and the next patient opens, the query
  holds no norms; the query is None on another page; the loader keeps only the answer of the last query.

About 50 changed source lines.

### Step 4: the Prescribe page shows the queried totals, and the totals view reads the adjusted norms

Client UI code, without a script.

- `src/Informedica.GenPRES.Client/App.fs` and `AppEnv.fs`: the app carries out `FetchWorkbenchTotals` with
  `processContextTotals` and gives the pages the workbench totals.
- `src/Informedica.GenPRES.Client/Pages/GenPres.fs`: the Prescribe page shows the workbench totals of the query; the
  three totals views lose `norms`, and `planNorms` goes.
- `src/Informedica.GenPRES.Client/Views/Totals.fs`: the notice names the totals whose `Adjusted` is set, and the
  pencil of such a total has the primary colour; the prop `norms` goes.
- `src/Informedica.GenPRES.Client.Core/Models/TotalNorm.fs`: `isSet` loses its only caller and goes, with its tests.
- `docs/implementation-plans/2142-adjustable-totals.md`: the notes on the Prescribe page point to this plan.

About 40 changed source lines, checked by hand on each of the three pages: set a norm and see the totals, their norm
text and state, the notice and the colour of the pencil change together. On the Prescribe page, with a workbench
order of a volume below the standard norm, set a volume norm on the order plan that includes the volume, go back to
the Prescribe page and see the too-low state go and the notice appear without changing the order; reset the norm and
see both go back; clear the patient, open another patient and see the standard norm.
