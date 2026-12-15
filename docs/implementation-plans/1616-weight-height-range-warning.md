# Implementation plan for issue #1616: a warning for a weight or height outside the estimated range

2026-12-04. Drafted for review. Line numbers are from `master` at `9f823a2b`. This implementation plan migrates the
prototype in the worktree `GenPRES-1616-weight-range`, branch `proto/1616-weight-range`, which is not committed.

## Problem description

The patient panel shows the estimated weight range for the age, P3 to P97, next to the weight, but does not compare
the weight with it. A weight outside the range gives no warning, so a wrong weight, such as a typing error or a wrong
value from the hospital patient data provider, can go unnoticed and lead to a wrong dose for a weight-based order. The warning
is a planned risk control for wrong patient data in the risk analysis of the medical device file (#1616).

## Approaches considered

For where the comparison is made:

1. In `PatientReadinessPolicy` in Client.Core, as the implementation notes of the issue suggest. Rejected by the
   maintainer: that policy is about the data the calculations lack, not about a value that is present.
2. A new policy in Client.Core.
3. GenCORE compares, and the server sends the result with the patient data; the client only shows it. Chosen by the
   maintainer on 2026-12-04.
4. A function in the Shared `PatientData` module, for client and server both.

For the result:

1. A plain yes or no.
2. A union with the direction, below P3 or above P97, as an option. Chosen by the maintainer on 2026-12-04.
3. A union with a case for inside the range and a case for no range.

For which weight is compared:

1. The calculation weight: the measured weight rounded to the nearest calculation step, which the doses use and
   the panel shows. Chosen by the maintainer on 2026-12-04.
2. The exact measurement, kept in `Weight.Actual`.

For the field on the contract: on the Shared `Weight` and `Height` records (chosen by the maintainer on 2026-12-04),
on the Shared `PatientData` record, or also on the GenCORE `PatientData` record.

## Chosen approach

- GenCORE owns the comparison: a union `OutsideRange` with the cases `BelowP3` and `AboveP97`, and
  `Estimates.outsideRange value percentiles`, which returns None for a value inside the range. A value equal to P3 or
  P97 is inside the range.
- The server mapper calls it when it maps the GenCORE Dto to the contract (`toModel`,
  `src/Informedica.GenPRES.Server/ServerApi.Mappers.Patient.fs:288`), for a measured calculation weight and height
  only. An estimated value is never compared. Without an estimate, for example without an age, nothing is compared.
  The mapper works from the GenCORE Dto and not from the GenCORE `PatientData`, so the rule that only a measured value
  is compared sits in the mapper; see the open points.
- The contract gets its own union `OutsideRange`, with `[<RequireQualifiedAccess>]`, and a field
  `OutsideRange: OutsideRange option` on `Weight` and on `Height` (`src/Informedica.GenPRES.Shared/Types.fs:81`,
  `:91`).
- The same check for the height as for the weight. The issue left this open; chosen by the maintainer on 2026-12-04.
- Four new terms, a weight or a height, below P3 or above P97, with the measured value and the crossed percentile
  filled in: "Weight {0} above P97 ({1}) for the age: check the weight". A weight is given in gram when the measured
  weight or the percentile is under 3 kg, otherwise in kg as the patient summary gives it. Below 2 kg the calculation
  weights are 50 gram apart and the neonatal percentiles are whole grams, so in kg with three significant digits two
  different weights can read the same. Chosen by the maintainer on 2026-12-04.
- Client.Core turns the field into the sentences in `PatientReadinessPolicy`, next to the sentences for missing
  data, so all patient warnings come from one place with the same words. The decision itself stays on the server.
  Chosen by the maintainer on 2026-12-04.
- The warning shows in three places, for as long as the value is outside the range:
  - in the patient notice at the top of every page with a notice (`Prescribe`, `ContinuousMeds`, `Nutrition`,
    `OrderPlan`, `EmergencyList`, `Interactions`), after the sentences for missing data;
  - in the patient summary of the patient panel;
  - as the warning mark of the weight or the height field on the panel. Chosen by the maintainer on 2026-12-04.
- It is a warning, not a refusal: calculation and signing go on. Every edit on the panel goes to the server
  (`src/Informedica.GenPRES.Client/Views/Patient.fs:98`), so the warning applies to an entered weight as well as to a
  weight from the hospital patient data provider.

## Confidence

High. The prototype builds without warnings, and the GenCORE, Server and Client.Core tests pass with the new tests:
the comparison at and around both percentiles, the mapper for a measured, an estimated and an unranged value, and the
sentences, the notice and the filled message. The agent did not check the prototype in the browser.

## Open points for the maintainer

- **The field on the contract records (step 2).** `Weight` and `Height` in the contract get a field. A record type
  cannot be shadowed in a script for the code compiled against it, the mapper and the client, as in the plans of
  #2227 and #2244. Either the script copies the mapper function with a copy of the two records, or the maintainer
  allows the fields and their uses as a direct edit. The steps write it as a direct edit with the tests moved from the
  prototype.
- **Where the rule "only a measured value" sits (step 2).** In the prototype GenCORE compares a value with the
  percentiles, and the mapper decides that only a measured calculation value is compared, because it maps from the
  GenCORE Dto. A GenCORE function on the Dto, or on the weight and the estimates, would move that rule into GenCORE
  as well. The steps follow the prototype.
- **The translations (step 3).** The agent wrote the Dutch, French, German, Spanish and Italian text of the four
  terms in `data/localization/localization.tsv`. They need the maintainer's review before they are pasted into the
  sheet.

## Steps

Each step is one pull request within the limit of 200 changed source lines. Step 1 changes GenCORE and goes through
a script. Step 2 changes the contract and the server, with the open point on the record type. Step 3 changes
Client.Core through a script; the client views in it are edited directly. Each step needs the step before it. Steps
1 and 2 change nothing a user sees, so there is no gap between the steps.

### Step 1: GenCORE compares a value with the estimated range

GenCORE through a script, `src/Informedica.GenCORE.Lib/Scripts/OutsideRange.fsx`, with its tests.

- `src/Informedica.GenCORE.Lib/Patient.fs`:
  - after `Estimates` (`Patient.fs:262-268`), the union `OutsideRange` with `[<RequireQualifiedAccess>]` and the
    cases `BelowP3` and `AboveP97`, each with its comment;
  - in the module `Estimates` (`Patient.fs:2191`), before `ofAge` (`:2275`), `outsideRange value pct`: `BelowP3` for
    a value below `pct.P3`, `AboveP97` for a value above `pct.P97`, None otherwise. Generic over the type of the
    value, so it compares grams and centimetres alike.
- `tests/Informedica.GenCORE.Tests/Tests.fs`: in the Estimates tests (after `Tests.fs:3216`), one test with the
  percentiles 10, 12 and 14 and the values 9, 10, 12, 14 and 15: below, at P3, inside, at P97, above.

About 20 changed source lines. The script is deleted in this step.

### Step 2: the server sends the result with the patient data

The contract and the server, with the open point on the record type.

- `src/Informedica.GenPRES.Shared/Types.fs`: before `Weight` (`Types.fs:80`), the union `OutsideRange` with
  `[<RequireQualifiedAccess>]` and the cases `BelowP3` and `AboveP97`; the field `OutsideRange: OutsideRange option`
  on `Weight` (`:81`) and on `Height` (`:91`), each with its comment.
- `src/Informedica.GenPRES.Shared/Models.fs`: `OutsideRange = None` in `empty` (`Models.fs:55`, `:62`) and in the
  patient built from its parts (`:228`, `:235`). `withEstimates` (`:255`) keeps the field.
- `src/Informedica.GenPRES.Server/ServerApi.Mappers.Patient.fs`:
  - aliases at the head of the module for the GenCORE `Estimates` module and the GenCORE union
    (`ServerApi.Mappers.Patient.fs:127`, `:135`);
  - in `toModel`, after the percentiles (`:337-343`), a function that compares a measured value with the percentiles
    of its estimate through `Estimates.outsideRange` and maps the GenCORE case to the contract case; None for an
    estimated value or without an estimate;
  - the `OutsideRange` field of `Weight` and `Height` (`:353-366`) filled by it.
- Tests:
  - `tests/Informedica.GenPRES.Server.Tests/MappersPatientTests.fs`: `noWeight` and `noHeight`
    (`MappersPatientTests.fs:1023`, `:1032`) and the expected weight of `:976` get `OutsideRange = None`. Two new
    tests after `:976`, with the estimate fixtures of a boy of two (10 to 14 kg, 80 to 94 cm): the measured weight
    and height below P3, at P3, inside, at P97, above P97, and estimated; and a measured weight and height without an
    age, which are not marked.
  - `tests/Informedica.GenPRES.Client.Core.Tests/Models/PatientTextTests.fs:4258`, `:4266`: the weight and height
    of the test get `OutsideRange = None`.

About 50 changed source lines.

### Step 3: the warning on the pages and on the patient panel

Client.Core through a script,
`src/Informedica.GenPRES.Client.Core/Scripts/WeightRangeWarning.fsx`, with its tests; the client views edited
directly.

- `src/Informedica.GenPRES.Client.Core/Models/Terms.fs`: after `Patient Gestational age unknown` (`Terms.fs:188`),
  the cases `Patient Weight below P3`, `Patient Weight above P97`, `Patient Height below P3` and
  `Patient Height above P97`; their rows, with `{0}` and `{1}`, in `data/localization/localization.tsv`, after
  `Patient Gestational age unknown`.
- `src/Informedica.GenPRES.Client.Core/Policies/PatientReadinessPolicy.fs`:
  - the English of the four terms in `english` (`PatientReadinessPolicy.fs:89`), equal to the English column;
  - `rangeSentences draft`: the term for the weight and the term for the height from their `OutsideRange` field;
    empty without patient data or with both inside;
  - `fillRange draft term text`: fills the measured value and the crossed percentile into the translated sentence
    of a range term, in gram for a weight when either value is under 3 kg, otherwise with `PatientText.weightText`
    and `PatientText.heightText`; any other sentence unchanged;
  - `rangeMessage tr draft`: the range sentences translated, filled and joined; None without a range sentence;
  - `patientNotice needs draft`: the terms of `notice` (`:130`) followed by the range sentences; None when both are
    empty;
  - `patientMessage tr needs draft`: the text of `patientNotice`, translated and filled;
  - `message` (`:145`) is deleted: `PatientNotice` is its only caller in `src/` and calls `patientMessage` instead.
- `src/Informedica.GenPRES.Client/Components/PatientNotice.fs`: the notice shows `patientMessage`
  (`PatientNotice.fs:38-50`), and the module comment names the range warning.
- `src/Informedica.GenPRES.Client/Views/Patient.fs`:
  - the summary adds `rangeMessage` after the sentence of what is missing (`Patient.fs:55`);
  - `createField` (`:308`) and `createMeasureSelect` (`:337`) take the severity of the field; the weight and the
    height field (`:577`, `:588`) get `Severity.Warning` when their `OutsideRange` field is set; the other fields
    (`:332`, `:341`, `:606`, `:618`) keep `Severity.Normal`.
- `tests/Informedica.GenPRES.Client.Core.Tests/Policies/PatientReadinessPolicyTests.fs`:
  - the test of `message` (`PatientReadinessPolicyTests.fs:349`) and the translator `named` (`:14`) that only it
    uses are deleted;
  - a fixture that sets the `OutsideRange` fields of a draft;
  - new tests: the sentence for each case alone and for both; no sentence without patient data; a complete patient
    with a weight outside the range gets the warning on every page; the warning follows the sentence for a missing
    height; a complete patient inside the range gets no notice; the filled message, 18 kg above a P97 of 17 kg; a
    weight under 3 kg in gram, 1950 g below a P3 of 1953 g; every range term has an English sentence.
- `dotnet fsi scripts/CheckLocalization.fsx` passes: every new term has a row, and the English of `english` equals
  the English column.

About 130 changed source lines. The script is deleted in this step, and #1616 is closed by it.
