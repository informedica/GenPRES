# Implementation plan for issues #2433 and #2436: localized notices on an order scenario, and a refused order context in the order plan

2026-12-14. Drafted for review. Function names and line numbers are from `master` at `a3e96d82`. The code was
prototyped in a separate worktree first; this plan migrates that prototype.

## Problem description

**#2433.** The notices on an order scenario are fixed Dutch text. `OrderScenario` in
`src/Informedica.GenORDER.Lib/OrderContext.fs` defines them as strings (`notPreparableWarning`, line 120, to
`noPreparationNote`), and `setOrderTableFormat` (line 174) adds them to the prescription text as `Warning` or
`Caution` items. The client shows that text as it is, so the notices are not in `Terms` and `localization.tsv` and
do not follow the language. The five notices are: an order not calculated on the current patient data, rules that no
longer apply, a dose changed to keep the time within its limits, a dose that cannot be prepared, and no preparation.

**#2436.** `OrderContext.ofOutcome` (line 2187) turns every refusal other than `NotSolved`, `NoAdjustedDose`,
`NoDoseFitsTime` and `NoDiluent` into an error message with the fixed Dutch text `noDoseRulesMessage` (line 1709).
The order plan path uses `ofOutcome` (`evaluateContext` in `src/Informedica.GenPRES.Server/ServerApi.Adapters.fs`,
line 213), so a refused order context in the order plan reaches the client as Dutch text, and the reason is lost:
`NoDoseRules`, `NoDoseRulesForPatient`, `NoProducts` and `MeasurementMissing` all give the same text. The single
order context path keeps the refusal as a case, and Client.Core words it through `OrderContextRefusalPolicy`.

## Approaches considered

For #2433:

1. GenORDER keeps the text, and the server translates it. GenORDER is a core library and the server does not know
   the language of the client, so this does not work.
2. Wire fields next to the existing flags: `DoseChangedToFitTime`, and a field for the preparation state, beside
   `RulesNoLongerApply` and `NotRecalculated`.
3. One list of notices on the wire, `Notices: ScenarioNotice list`, in place of the flags `RulesNoLongerApply` and
   `NotRecalculated`. The client looks up the term for each notice.

Where the notices come from: the stored GenORDER scenario Dto could carry them, or the server could work them out
when it maps to the contract.

For the MCP host, which shows the prescription text of GenORDER: keep the notices in that text, or show none.

For #2436:

1. The order plan answers a refusal as a case, through a failure union in the error channel of `processOrderPlan`.
2. The server words the refusal. The server does not know the language of the client, so this does not work.

## Chosen approach

The choices are the user's, made during the prototype.

- **#2433: one notice list on the wire.** `OrderScenario.Notices: ScenarioNotice list` in
  `src/Informedica.GenPRES.Shared/Types.fs` replaces `RulesNoLongerApply` and `NotRecalculated`. The cases are
  `NotRecalculated`, `RulesNoLongerApply`, `DoseChangedToFitTime`, `NotPreparable` and `NoPreparation`, in the order
  the prescription shows them. `FitsOnlyWithoutDivisible` stays a wire flag: it is an input of the order, not a
  notice.
- **GenORDER keeps its flags**, because its own logic reads them. It no longer adds text to the prescription.
  `preparationNotice` returns a `PreparationNotice` union in place of a text block.
- **The stored scenario Dto does not change.** The server works out the preparation notice from the order in
  `OrderContextMapper.scenarioBack`. The dose change is told once, so it is not stored either: the server adds it from
  the domain scenario when it maps a plan context or an order plan to the contract.
- **The MCP host shows no notices**, since GenORDER no longer puts them in the prescription text.
- **Client.Core** gets the five terms, with six languages in `localization.tsv`, and a `ScenarioNoticePolicy` that puts
  the translated notices below the prescription. The policies that read the flags read the list.
- **#2436: a failure union.** `OrderPlanFailure` (`Refused of OrderContextRefusal | Failed of string[]`) becomes the
  error of `processOrderPlan`. `ofOutcome` returns the refusal itself as the error, and `noDoseRulesMessage` goes. The
  client words a refusal in the banner through the `OrderContextRefusalPolicy` terms, with the picks of the order
  context.

## Confidence

High. The prototype passed the GenORDER, Server and Client.Core tests, `CheckLocalization` and the style check. On
2026-12-14 it was checked in the app on the demo data: no preparation shows as a caution; a dose that cannot be
prepared, rules that no longer apply after a weight change, and a dose changed on a rate step of a TPN in the order
plan each show as a warning on the card and in the sign dialog; the dose change notice goes on the next step; the
notices follow a change of the language. No order failed to be calculated on new patient data in the app, so the
notice for that case was checked by the tests only.

## Steps

Each step is one pull request, with its tests moved from the prototype. Steps 1 to 3 close #2433, steps 4 and 5
close #2436. Until step 3, GenORDER still adds the Dutch notices to the prescription text, so the app shows each
notice once at every step.

### Step 1: the notice list on the wire (#2433)

No behaviour changes: the list carries only the two notices that were flags.

- `Shared/Types.fs`: `ScenarioNotice` before `OrderScenario` (line 565), each case with its `///` line. In
  `OrderScenario`, `Notices: ScenarioNotice list` replaces `RulesNoLongerApply` and `NotRecalculated` (line 589).
- `Shared/Models.fs`: `OrderScenario.create` (line 480) takes the notices in place of the two flags, and
  `OrderScenario.hasNotice notice sc` is added.
- `ServerApi.Mappers.OrderContext.fs`: the mapping to the Dto (line 208) sets the two Dto flags from the list;
  `scenarioBack` (line 219) builds the list through `notices`, which takes the two flags of the Dto.
- Client.Core reads the list through `OrderScenario.hasNotice`: `SigningPolicy` (line 109), `PatientDataSummaryPolicy.isMarked`
  (line 15), `PlanContextPolicy` (lines 48 and 166).
- Tests: in `MappersOrderContextTests.fs`, the rule notices go to the Dto and back, in the order the prescription
  shows them. The fixtures in `OrderContextCommandTests.fs`, `MappersOrderPlanTests.fs`, `SigningPolicyTests.fs`,
  `PatientDataSummaryPolicyTests.fs`, `PlanContextPolicyTests.fs`, `PlanCellPolicyTests.fs` and
  `IntakePolicyTests.fs` set the notices in place of the flags.

### Step 2: the notice terms and ScenarioNoticePolicy (#2433)

No behaviour changes: the policy is not used yet.

- `Terms.fs`: five cases after `Prescribe Refusal Contact` (line 74), with a comment: `Prescribe Notice Not
  recalculated`, `Prescribe Notice Rules no longer apply`, `Prescribe Notice Dose changed to fit time`, `Prescribe
  Notice Not preparable`, `Prescribe Notice No preparation`.
- `data/localization/localization.tsv`: the five rows after line 193, in English, Dutch, French, German, Spanish and
  Italian, from the prototype. The Dutch rows keep the current GenORDER texts. The maintainer adds the same rows to the
  Localization sheet, which the app reads.
- `Policies/ScenarioNoticePolicy.fs`, new, after `OrderContextRefusalPolicy.fs` in the project file (line 42):
  `english term`, the English fallback of each term; `notices tr sc`, a caution for `NoPreparation` and a warning for
  every other notice; `prescription tr sc`, the prescription with the notices below it, one per line.
- Tests: `ScenarioNoticePolicyTests.fs` from the prototype: a scenario without notices has none; each notice is a
  translated warning, and no preparation a caution; the notices come below the prescription, one per line.

### Step 3: the server sends the notices and the client words them (#2433)

The behaviour change: GenORDER no longer adds text, the server adds the preparation and dose change notices, and the
views show the translated notices.

An order plan saved before this step keeps the Dutch notices in its stored prescription text, and the client would
show them next to the translated ones. No production database exists yet, so no saved plan needs this; the step reads
no old notice text back and has no migration.

- GenORDER `Types.fs`: `PreparationNotice` (`NotPreparable | NoPreparation`) before the order scenario type (line
  907).
- `OrderContext.fs`: the five strings (lines 118 to 145) go; `preparationNotice` (line 166) returns a
  `PreparationNotice option`; `setOrderTableFormat` (line 174) sets the prescription without notices.
- `ServerApi.Mappers.OrderContext.fs`: `notices` takes the order too, and adds the preparation notice of
  `OrderScenario.preparationNotice` when the order Dto can be read; `scenarioBack` reads the order once, for the
  notices and for the reconstitution and predilution. `addDoseChange scenarios ctx` adds `DoseChangedToFitTime` to each
  scenario whose GenORDER scenario at the same place has the flag, and sorts the notices.
- `ServerApi.Services.fs`: `OrderContextService.toModel` (line 337) adds the dose change.
- `ServerApi.Mappers.Session.fs`: `OrderPlanMapper.ofDomain demo plan` maps a GenORDER order plan to the contract
  and adds the dose change to each context. `ServerApi.Commands.fs`: `OrderPlanCommand.answer` (line 155) uses it.
- Client: `Views/Prescribe.fs` (lines 268 and 571) and `Views/SignDialog.fs` (line 235) show
  `ScenarioNoticePolicy.prescription`, with a `noticeTr` that falls back to `ScenarioNoticePolicy.english`.
- Tests: GenORDER tests no longer look for the text: `DoseQuantityPercTests.fs` and `RuleCheckTests.fs` check the
  flags only; in `PlanOnDataTests.fs` the check of the text goes; in `StrictPreparationTests.fs` the tests "the
  warning names the pharmacy and a second validation" and "printing again after a change gives the line once" go. In
  `MappersOrderContextTests.fs`: the preparation notice comes from the order; a dose changed to fit the time adds its
  notice after the rule notices, and only then. `MappersOrderPlanTests.fs` expects `NotPreparable` for the fixture
  order.

Closes #2433.

### Step 4: a failure type for computed commands and server calls (#2436)

No behaviour changes: both functions are used with the messages as the error.

- `ServerApi.Compute.fs`: `bound` (line 22) becomes `boundWith fail`, where `fail` turns the messages of an unloaded
  formulary or an exception into the error; `bound` is `boundWith id`.
- Client `App.fs`: `underSession` (line 72) becomes `underSessionWith fail` in the same way; `underSession` is
  `underSessionWith id`.

### Step 5: the order plan answers a refusal as a case (#2436)

- GenORDER `Types.fs`: `EvaluationFailure` (`Failed of Message list | Refused of Refusal`) before line 1079.
  `OrderContext.fs`: `noDoseRulesMessage` (line 1709) goes; `ofOutcome` (line 2187) returns the refusal as the error;
  `evaluate` (line 2204) returns an `EvaluationFailure`.
- Shared `Types.fs`: `OrderPlanFailure` before line 1026; `Api.fs`: `processOrderPlan` (line 626) returns it.
- Server: the `evaluateContext` port (`ServerApi.Ports.fs`, line 113) returns `OrderPlanFailure`; the adapter (line
  198) maps a refusal through `OrderContextService.refusalToModel` to `OrderPlanFailure.Refused`, and every other
  failure to `Failed`. In `ServerApi.Commands.fs`, `OrderPlanCommand.evaluateContext` runs an order view command on a
  plan context, and `processCmd` (line 185) maps the failures of the other commands to `Failed`.
  `ServerApi.CompositionRoot.fs` (line 57) uses `Compute.boundWith OrderPlanFailure.Failed`.
- Client.Core: `OrderPlanMsg.Answered` (line 112) carries `OrderPlanFailure`; `OrderPlanEffect.TellRefused of
  OrderContextRefusal * picks` next to `TellError` (line 130); the machine (line 471) tells a refusal with the picks
  of the context of an `EvaluateContext` command. `ShellMsg.ServerRefusalRaised` next to `ServerErrorRaised`
  (`ShellMachine.fs`, line 103). `ServerErrorPolicy`: the error gets `Refusal: (OrderContextRefusal * string) option`
  and `refused source refusal picks`; `english` falls back to `OrderContextRefusalPolicy.english`; `message` (line 90)
  words a refusal through `OrderContextRefusalPolicy.bodyTerm` with the picks. `Client.fs` (line 889) maps
  `TellRefused` to `ServerRefusalRaised`; `Trail.fs` names both.
- Client `App.fs`: `CallPlan` (line 402) uses `underSessionWith OrderPlanFailure.Failed`.
- Tests: `OrderPlanTests.fs`, "evaluate answers the refusal of the rules"; `OrderPlanSwitchTests.fs` expects
  `OrderContextRefusal.NoDoseRules` for a refused context, and `Failed` for the other failures, as do
  `StubAdapterTests.fs` and `LanesTests.fs`; `OrderContextSwitchTests.fs` uses its own message text in place of
  `noDoseRulesMessage`. `OrderPlanMachineTests.fs`: a refusal of the rules is told with the picks of the context,
  other failures as errors. `ServerErrorPolicyTests.fs`: a refusal says why no dose can be shown, naming the picks.

Closes #2436.

## After the migration

Delete the prototype worktree `GenPRES-2433-notice-terms` and its branch `proto/2433-notice-terms`, with
`PROTOTYPE.md`.
