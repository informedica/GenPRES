# Implementation plan for issue #1618: generate the pharmacy PDF and send it to the pharmacy

2026-12-22. Drafted for review. Function names are from `master` at `5a068ef6`. The code was prototyped first in the
worktree `GenPRES-1618-pharmacy-pdf`, which is based on the same commit. This implementation plan migrates that
prototype. Related issues: #1350, #1543 and #1559.

## Problem description

The pharmacy needs the prescription for continuous medication on the NICU and the TPN prescription on the PICU as PDF
files. GenPRES has no PDF generation and no way to send anything to the pharmacy. The documents must have the layout of
the prints of the AfsprakenProgramma that the pharmacy uses today: the preparation protocol per continuous medication,
the NICU parenteral overview and the PICU TPN letter on the five BAXA forms.

## Requirements

SSRS_TI_INTERFACE006_001 and SSRS_TI_INTERFACE006_002, from #1543, #1350 and #1559. #1618 names none.

## Approaches considered

1. QuestPDF, as in Zaid Ajaj's branch `zaid/pdf-generation` (commit `4e65193a`). QuestPDF needs a paid licence for
   organisations above a revenue limit.
2. PDFsharp and MigraDoc 6.2.4, the last release under the MIT licence. Later releases are AGPL-3.0-only.
3. HTML printed to PDF by a headless browser. This adds a browser to the server image.

## Chosen approach

Option 2. The decisions are the user's, from the prototype:

- **The library**: PDFsharp and PDFsharp-MigraDoc pinned to 6.2.4 (MIT). Fixes from later releases are not taken. The
  library is a new SOUP item.
- **The fonts**: Liberation Sans and Liberation Mono (SIL Open Font License) as files in the repository, embedded in
  the server.
- **The content is data first**: each document is a record built from a signed order plan version, then rendered.
- **The documents**: the NICU set is the parenteral overview and one preparation protocol per continuous medication
  order. The PICU set is the TPN letter.
- **The product name** on the preparation protocol is the G-Standaard label of the GPK.
- **Numbers**: the dose with the significant digits of GenORDER, the strength per 1 ml, the pump rate of the GenPRES
  order.
- **Quantities per bag**: every letter prints the component quantities of the prepared solution, never volumes per
  day. The total fluid intake in the header is per 24 hours.
- **The weight**: the NICU letters print whole gram; the PICU letter prints the weight as the GenPRES UI shows it, in
  kg with at least 3 significant digits.
- **Expiry**: the print time plus the shelf life of the solution rule, followed by the storage condition of the
  solution rule. The storage condition is part of the content the solution rule ids are computed from.
- **The preparation text** of the solution rule is printed as it is, with each bulleted step as a list item.
- **Double preparation** needs no code: the solution rule gives the doubled syringe.
- **The parenteral overview**: all flush orders in the top rows, no fixed arterial line row, no enteral feeding, no
  free-text rows. TPN rows come from the components of the order.
- **The PICU letter**: a copy of the five BAXA forms with their advice columns; the form follows from the protein
  solution of the TPN, otherwise from the weight. No day column is marked. In the review of step 7 the user decided
  that the glucose rows and the advice come from the solution rules, because the letter is a preparation form. The
  prototype has them as fixed texts.
- **An incomplete order** refuses the whole set.
- **The send button** is always available on a signed version, with a preview, and the user picks the set in the
  dialog. The dialog warns about unsigned changes, which are not sent.
- **Sends are recorded**, and a second send of the same set for a version needs a confirmation.
- **The transport** is secure mail with no patient data in the subject. Only the port and a stub are in this
  implementation plan.

Not in the prototype: the red dose warnings on the preparation protocol and the bed from the EHR, which are steps 16
and 17 of this implementation plan, and the mail adapter, which is #2697.

## Confidence

Medium. The code runs in the prototype with 2,763 passing server tests, 2,336 GenFORM tests and 1,971 GenORDER tests,
and the user checked the dialog and the documents in the browser. The layout was compared by eye with the example
prints; there is no automatic check of the layout.

## Names

The code and this implementation plan use English names for the documents; the prototype uses the Dutch names.

- **Preparation protocol** (`PreparationProtocol`): the VTGM protocol, short for voor toediening gereed maken.
- **Parenteral overview** (`ParenteralOverview`): the werkbrief.

Every text a user sees keeps the names VTGM and Werkbrief: the prints, the titles and file names of the PDFs, and the
pharmacy dialog.

## Decisions on the open points

The user decided these on 2026-12-22.

1. **The content lives in GenORDER**: the records and builders of the preparation protocol, the parenteral overview and
   the PICU letter. They take the order plan and the patient as parameters instead of the server's `OrderPlanVersion`.
   GenORDER sets up what is printed, as records; it does not make the PDF. The PDF generation (MigraDoc and the fonts)
   and the sending stay in the server, and GenORDER gets no reference to PDFsharp or MigraDoc.

   In the review of step 2 the user added: GenORDER deals with orders, not with patients. A document record holds
   the patient as the GenCORE PatientIdentity and PatientData, without a copy of them. The texts of the patient that
   a letter prints, such as the weight in gram and the gestational age in weeks and days, are GenCORE functions. The
   server refuses a document for a patient without an identity.
2. **The pharmacy dialog gets a Client.Core state machine**, with an effect for the API call and its texts as Terms
   with localization rows. This is not in the prototype, so it is written and tested in a script first.
3. **A production server refuses every send** until the mail adapter of #2697 exists. The preview works in production.
4. **The red dose warnings and the bed from the EHR are later steps** of this implementation plan. The mail adapter
   is #2697.
5. **Closing the issues**: step 4 closes #1350, step 9 closes #1543, step 15 closes #1559 and the last step closes
   #1618.
6. **Step 4 stays one step**, over the limit of 200 lines.

## Steps

Each step is one pull request with its tests, and a step starts after the pull request of the step before it is merged.
The line counts are the added and changed lines of shipped code under `src/`, without comments, taken from the
prototype; steps 13, 14, 16 and 17 are not in the prototype and are counted after their script. The code is ported by
hand, edit by edit; the prototype is read, never merged or copied. `dotnet run servertests` runs in full before each
pull request.

The content tests of the prototype also render the PDF of their document. In this implementation plan a content step
tests the content only, and the render check of the same cases moves to the PDF step of that document.

| Step | Content | Lines | Closes |
| --- | --- | --- | --- |
| 1 | Preparation text, shelf life and storage condition on the order scenario | 85 | |
| 2 | The orders and the values of a pharmacy document (GenORDER), the patient texts (GenCORE) | 120 | |
| 3 | The preparation protocol content (GenORDER) | 160 | |
| 4 | MigraDoc, the fonts and the preparation protocol PDF | 309 | #1350 |
| 5 | The parenteral overview content (GenORDER) | 230 | |
| 6 | The parenteral overview PDF | 160 | |
| 7 | The PICU forms (GenORDER) | 220 | |
| 8 | The PICU letter content (GenORDER, GenCORE) | 110 | |
| 9 | The PICU letter PDF | 160 | #1543 |
| 10 | The pharmacy port, the stub outbox and sending a set | 170 | |
| 11 | The record of sends | 120 | |
| 12 | The pharmacy commands of the API | 160 | |
| 13 | The state machine of the pharmacy dialog (Client.Core) | 315 | |
| 14 | The pharmacy machine in the lanes, the client and the trail (Client.Core) | 130 | |
| 15 | The pharmacy dialog | 270 | #1559 |
| 16 | The dose warnings on the preparation protocol | 68 | |
| 17 | The bed from the EHR | 61 | #1618 |

### Step 1: preparation text, shelf life and storage condition on the order scenario (GenFORM, GenORDER, Shared)

About 85 lines.

- GenFORM `Types.fs`: `SolutionRuleData.ShelfTemp` (column "ShelfTemp") and `SolutionRule.StorageCondition`, with
  their `///` field comments.
- GenFORM `SolutionRule.fs`: the parser reads "ShelfTemp", the headers list and `dataToCsv` write it, and the mapping
  sets `StorageCondition`. `ruleKeyFields` adds `ShelfTemp` after `ShelfLife`, so every solution rule gets another
  `RuleId`, `RowId` and `Id`. The ids stored in the rules sheets are then out of date; recomputing them is sheet work,
  outside this implementation plan.
- GenORDER `Types.fs`: `OrderScenario.PreparationText`, `ShelfLife` and `StorageCondition`.
- GenORDER `OrderContext.fs`: the defaults, `OrderScenario.setSolutionRule` sets the three fields, and the scenario Dto
  carries them. `fromDto` reads a missing text as an empty string.
- Shared `Types.fs` and `Models.fs`: `PreparationText`, `ShelfLifeMinutes` and `StorageCondition` on the scenario, so
  the signed order plan from the client keeps them. `ServerApi.Mappers.OrderContext.fs` maps both directions.
- Tests:
  - GenFORM: the column-contract list has "ShelfTemp"; the parser reads it and reads an empty cell as an empty string;
    the rule has its storage condition; another storage condition gives another rule id and row id.
  - GenORDER: the Dto round trip of the three fields; a Dto without the text reads an empty string;
    `setSolutionRule` sets them. Hand-built records in `Tests.fs` and `OrderPlanTests.fs` get the new fields.
  - Hand-built solution rule records get `StorageCondition` or `ShelfTemp`: six in the GenFORM `Tests.fs` and one in
    the server `ParenteraliaServiceTests.fs`.
  - Server: `fixtures/order_plan_v1.json` gets the field, so the SQL snapshot tests read it.
- `dotnet fsi scripts/CheckCodeStyle.fsx` passes, because GenORDER is a checked library.

### Step 2: the orders and the values of a pharmacy document (GenORDER), the patient texts (GenCORE)

About 120 lines. The generic `PharmacyDocument.create` and `PharmacyPdf` of the prototype, which print the text
blocks of an order, are not migrated.

The content code of steps 2, 3, 5, 7 and 8 moves from the server file `ServerApi.PharmacyDocument.fs` of the prototype
to GenORDER. Where the prototype reads the server's `OrderPlanVersion`, the GenORDER code takes what it reads as
parameters: the order plan, the patient identity and the patient data of GenCORE, the version number, the name of the
signing prescriber and the signing time. The server passes them from the version. The prototype's `PharmacyPatient`
record, `patientOf` and the refusal of a patient without an identity are not migrated to GenORDER. GenORDER builds the
records of what is printed; the PDF of each record is made in the server (steps 4, 6 and 9). The review of this step
placed the types in the module `Types` of GenORDER and each module in a file of its own name, such as
`PharmacyDocument.fs` and `PreparationProtocol.fs`. Each of these steps moves its tests to the GenORDER test project.
The prototype tests build the server's `OrderPlanVersion` (`versionOf`) and use the server and Shared modules, which
the GenORDER test project does not reference; their fixtures pass the order plan, the identity, the version number, the
signer and the signing time as parameters instead. The fixtures from `OrderPlanTests.Fixtures` and `Scenarios` are
GenORDER test files and stay as they are. In each of these steps `dotnet fsi scripts/CheckCodeStyle.fsx` passes,
because GenORDER is a checked library.

- GenORDER `Types.fs`: `PharmacyDocumentKind` and `PharmacyDocumentError` (no orders of the kind, incomplete
  orders, a missing value).
- GenORDER `PharmacyDocument.fs`: the selection of the scenarios of a document kind with the refusal of incomplete
  orders (`Order.isSolved`); the Dutch date formats; and the single value of an order variable as a decimal in a unit,
  rounded to 2 decimals, or as text. A substance quantity and a product strength are rounded to 3 significant digits
  with `Decimal.fixPrecision`, and numbers are written with the Dutch format of `Utils.Lib`. The parenteral overview
  and the PICU letter also call these.
- GenORDER `PreparationProtocol.fs`: the helpers that only the preparation protocol calls: the unit of a quantity, the
  dose limits as advice text with the minimum in the unit of the maximum, and the product name of a component from a
  lookup of the G-Standaard label by GPK, which the caller passes.
- GenCORE `Patient.fs`: `WeightValue.toStringGram` (whole gram, a half gram away from zero) and
  `AgeWeeksDays.toStringWeeksDays` (weeks and days without the gestation type, "1 dag" for one day).
- Tests: the selection and its refusals, the formats, the rounding and the values of an order variable in the GenORDER
  test project; the two patient texts in the GenCORE test project.

### Step 3: the preparation protocol content (GenORDER)

About 160 lines.

- `PreparationPart`, `SyringeLabel` and `ProtocolDocument`, at the top of the module `PreparationProtocol` and not in
  the module `Types`: `Types` is opened automatically, so a field such as `ProtocolDocument.Rate` would take over the
  record type inference of `dos.Rate` in `Order.fs`.
- `DocumentValue` in `Types`: the values a document can miss, as the second field of `MissingValue` instead of a
  text.
- `PreparationProtocol.create`: one preparation protocol per continuous medication order, with the quantity, the
  product strength, the product and diluent volumes, the rate, the dose, the dose limits, the number of syringes, the
  preparation text, the expiry with the storage condition and the labels (two spare labels plus one per syringe).
- `ProtocolDocument.ProductUnit`: the unit of the product strength. The strength has the unit of the product and the
  quantity in the syringe the unit of the solution rule, and these can differ.
- `PreparationProtocol.preparationParts`: the lines before the first bullet, then a step per bullet.
- The preparation protocol record holds the GenCORE patient identity and patient data, not a copy of them.
- Tests: `protocolTests` (the four cases of the example prints: alprostadil, adrenaline, milrinone and morphine) without
  the render check, `preparationPartsTests`, and the expiry label with and without a storage condition. New, written
  against `PreparationProtocol.create`: an order plan without continuous medication and an incomplete order are refused.

### Step 4: MigraDoc, the fonts and the preparation protocol PDF (server)

309 lines; the font files are not counted. The user accepted an estimate of 230 lines. The migrated step had 274
lines, and the handling of long texts, added in the review, takes 35. Step 4 closes #1350.

- `paket.dependencies`, `paket.lock` and the server `paket.references`: PDFsharp and PDFsharp-MigraDoc 6.2.4, with a
  comment on the licence. CONTRIBUTING.md notes the new dependency.
- The font files and their licence in `src/Informedica.GenPRES.Server/fonts`, embedded through the server project
  file, with `!` lines in `.gitignore` and `.dockerignore`.
- `ServerApi.PharmacyPdf.fs`: `EmbeddedFontResolver`, and `PharmacyPdf.render`, which makes the bytes of the PDF from a
  MigraDoc document. The parenteral overview and the PICU letter also call it.
- `PreparationProtocolPdf.render` renders the preparation protocol record that
  GenORDER builds: the layout of the NICU print on the 17 columns of the sheet, the weight in gram with the GenCORE
  text of step 2, the steps of the preparation text as a list with a hanging indent, and the labels three across. The
  strength is printed per 1 ml with `ProductUnit`, where the prototype prints it with the unit of the quantity. The
  preparation protocol does not print the gestational age.
- The syringe labels are printed on stickers, so they keep an exact place on the page. A page has room for 6 labels; the
  labels of an order with 5 or more syringes continue on a next page, where the prototype loses them. A text that is
  too wide for a label is printed in a smaller font.
- Long texts on the rest of the page: the rows of the header, the composition block and the product table grow. The
  preparation text is printed in a smaller font, from 9,3 to 5 points, so that it ends above the labels. A text that
  does not fit in 5 points continues on a next page.
- Tests: the preparation protocol cases render to PDF bytes, the render check moved from `protocolTests`. New, not in
  the prototype:
  - the volumes of each case, and the rate, the dose, the diluent, the advice and the preparation text of a case;
  - the header and the product table of a case;
  - the strength in the unit of the product, the weight, and a volume in two parts;
  - the text of the labels, and the number of labels and pages for a number of syringes;
  - a long name on the labels, the rows that grow and the rows that do not, and a long preparation text;
  - the font resolver gives the right embedded font for each family and style.
- `scripts/CheckDependencyRule.fsx` passes. The font resolver reads embedded resources, which is allowed in the
  server, a project of the Presentation ring.

### Step 5: the parenteral overview content (GenORDER)

230 lines, of which 30 are the rename of the VTGM code in the preparation protocol and its PDF.

- GenORDER `Types.fs`: `PharmacyDocumentKind.ParenteralOverview`, so that a refused overview names its own kind, and
  `DocumentValue.ComponentVolume` and `DocumentValue.VolumePerDay`.
- GenORDER `PharmacyDocument.fs`: `ordersOf` returns the orders of a document kind with their category. `scenariosOf`
  calls it, so the preparation protocol and the parenteral overview share the selection and the refusal of incomplete
  orders. `require` gives the error for a missing value. `mL`, `mLPerHour` and `PatientIdentity` move here from the
  module of the preparation protocol.
- The VTGM code of steps 3 and 4 is renamed, see the section Names. The prints do not change.
- GenORDER `ParenteralOverview.fs`: `OverviewComponent`, `OverviewSolution`, `OverviewFlush` and `OverviewDocument`. The
  `WerkbriefPart` of the prototype is not migrated, because the category of the order gives its place. Step 8 moves the
  first two to `PharmacyDocument.fs` under the names `SolutionComponent` and `ParenteralSolution`.
- `ParenteralOverview.create`: the TPN, electrolyte and glucose orders, the lipid orders, all continuous medication and
  all flush orders, with the component quantities per bag and the rate of the order rounded up to 0,1. Enteral feeding
  is left out. The total fluid intake per 24 hours is the solutions, the lipids and 24 times the rate of each
  medication, without the flushes.
- Only a continuous order runs all day, so only its rate gives the volume per 24 hours. Every other order uses its dose
  per time, and an order that is given once is refused.
- The exact rate is rounded up, where the prototype first rounds it to 2 decimals. A solution or a continuous flush
  without a rate is refused, where the prototype prints the volume per day divided by 24.
- Tests: `overviewTests` without the render check, with the flush cases (an arterial line and a peripheral line). New,
  not in the prototype: a continuous electrolyte and glucose order, the rounding of the rate, the orders that are left
  out, and the refusal of an incomplete order, of an order without a rate and of an order that is given once.

### Step 6: the parenteral overview PDF (server, GenORDER)

About 160 lines, without the layout code that moves out of the preparation protocol PDF.

- `ServerApi.PharmacyPdf.fs`: the module `PharmacyLayout` holds the layout code that the letters share: the page, the
  table rows, the paragraph formats, the numbers, the weight and the signature. It moves here from
  `PreparationProtocolPdf`, whose print does not change. The PICU letter of step 9 also uses it.
- `ParenteralOverviewPdf.render`: the layout of the parenteral overview print, with
  the flushes in the top rows and the volumes in bold Liberation Mono. `medicationSlots` is the number of medication
  blocks the print has at least, which is ten; the unused blocks stay empty.
- The strength is printed per 1 ml with `ProductUnit`, where the prototype prints it with the unit of the quantity. A row
  grows with a long text, where the prototype cuts the text off. The total fluid intake is rounded half up to whole mL.
- An order plan with many rows takes more than one page. Every page after the first has the name and the number of the
  patient and the captions of the columns at the top, where the prototype prints only "GenPRES". The three rows of a
  medication block stay on the same page, where the prototype can split them. The bottom margin is 10 mm, where the
  prototype has the default of 25 mm, so that more rows fit on the first page.
- GenORDER `PharmacyDocument.fs`: `shortDate`, the date of the header with the year in two digits.
- Tests: the parenteral overview cases render to PDF bytes, the render check moved from `overviewTests`. New, not in
  the prototype: the texts of the header, of the rows of each part and of a medication block, the strength in the unit
  of the product, the number of empty blocks, the font of the volumes, the rounding of the total fluid intake, the patient
  and the captions at the top of a next page, the rows of a block that stay together, lipids with two components, and
  the number of components that fit on a single page.

### Step 7: the PICU forms (GenORDER)

220 lines, over the limit of 200; the user waived the limit.

- GenORDER `PicuTpn.fs`: `PicuForm`, `PicuAdvice`, `PicuRow`, `PicuPart`, `PicuTpnDocument`, `PicuRowTemplate` and
  `PicuPartTemplate`, at the top of the module `PicuTpn`.
- `PicuTpnDocument` holds the GenCORE patient identity and patient data, so the fields of the prototype for the weight
  and the weight in kg are not migrated.
- `PicuTpn.formOfProtein`, `formOfWeight`, `title`, and the row templates of the three blocks. The rows of the
  electrolytes, the protein solution, the vitamins and the lipids are fixed.
- Not in the prototype, written in a script first: `nutritionTemplate` and `lipidTemplate` take the solution rules for
  the patient. The advice for a day is the quantity per kg, and the quantity that does not depend on the weight, in the
  solution rule with the dose text of the day. A quantity per kg always has the unit "ml/kg". A range from 10% below to
  10% above a value is printed as the value, any other range as the range. The glucose row of a day is the first
  diluent of the solution rule for the day. A row without a solution rule has no advice.
- The glucose 10% rows of block C and of the adult form are fixed rows. On the adult form the advice of the row comes
  from the solution rules, in block C the row has no advice.
- Tests: the form of each protein solution and of each weight band. New, not in the prototype: the titles, the fixed
  rows of each form with the names of their components and the number of spare rows, the text of a range and of a
  limit, the solution rules of a day, and the advice and the glucose rows from solution rules.

### Step 8: the PICU letter content (GenORDER, GenCORE)

About 110 lines.

- `PicuTpn.fill` and `PicuTpn.block`: a component goes to its row, or to a spare row of the first part with its own
  name. Each order of a block has its own parts, with its own rate and total; the prototype adds the orders of a block
  together and prints the rate of the first. The weight range of a row in the prototype (`fits`) is not migrated,
  because the solution rules are already selected for the weight. `create` takes the solution rules for the patient as
  a parameter. A TPN without a protein solution goes to block C. The adult form has two parts in block A, which both
  print the rate of the order.
- The parenteral overview and the PICU letter share the solutions: `OverviewComponent`, `OverviewSolution`,
  `mLPerDay`, `rateRoundedUp`, `volumeOf` and `solutionOf` move from `ParenteralOverview` to `PharmacyDocument`, and the
  two types become `SolutionComponent` and `ParenteralSolution`.
- `PharmacyDocumentKind.Tpn` also selects the lipid and the electrolyte and glucose orders.
- `PharmacyDocumentError.NoWeight`: a patient without a weight is refused when the order plan has no TPN with a
  protein solution, because the form then follows from the weight. The prototype uses the form for 2 to 6 kg.
- `PicuTpn.volumePerKg` and `PicuTpn.create`. The prototype's `PicuTpn.weightText`, the weight in the unit of the
  patient data, is not migrated. The letter prints the weight as the GenPRES UI does (`PatientText.weightText` of
  Client.Core), with the new GenCORE function `WeightValue.toStringKg`: kg with a decimal comma and at least 3
  significant digits, such as "10,5 kg", also for a weight in gram.
- Tests: the rest of `picuTpnTests` without the render checks. New, not in the prototype: two orders in a block, a
  block without an order, a component without a free spare row, a patient without a weight and an order that is not
  solved. The tests of `WeightValue.toStringKg` are in the GenCORE test project and replace `picuWeightTests`.

### Step 9: the PICU letter PDF (server)

About 160 lines.

- `ServerApi.PharmacyPdf.fs` holds all pharmacy PDFs, each in its own module. `PreparationProtocolPdf` and
  `ParenteralOverviewPdf`, which had a file each after steps 4 and 6, move into it in this step.
- `PicuTpnPdf.render`: the header with the weight from `WeightValue.toStringKg`, the three blocks with their advice
  columns, and the questions with their answers over two columns.
- The captions differ from the prototype. The volumes are those of the prepared bag or syringe, so their caption is
  "hoeveelheid in ml" and not "per 24 uur". Each advice prints its own unit, so the caption is "advies" without a unit.
  The captions are the first row of the table, so that every page starts with them.
- `PharmacyLayout` gets what the letter shares with the parenteral overview: `addPageHeaders` with the patient on every
  next page and `wholeNumber` for the total fluid intake. `weightText` takes the function that writes the weight, gram
  for the NICU and kg for the PICU.
- Tests: each form renders to a PDF of a single page, the texts of the header and of the table, and a letter of two
  pages.
- Step 9 closes #1543: with it, the content tests of the preparation protocol, the parenteral overview and the PICU
  letter are the scenarios that #1543 asks for.

### Step 10: the pharmacy port, the stub outbox and sending a set (server)

About 170 lines.

- `ServerApi.Ports.fs`: `PharmacyDocumentSet`, `PharmacyFile`, `PharmacyMessage` and `PharmacyPort`.
- `ServerApi.PharmacySending.fs`, a new file: `PharmacySending.send` makes the files of a set and sends them as one
  message. A document that cannot be made sends nothing; a refusal of the port is reported. It takes the identity of
  the patient and the solution rules for the PICU letter.
- `ServerApi.StubAdapters.fs`: `StubPharmacy`, an outbox in memory, and `StubHtml`, the page and the HTML encoding that
  `StubPharmacy` and `StubMail` share. `Server.fs`: the outbox page and its PDF files on development servers only, and
  the outbox put in the environment with `{ env with pharmacy = ... }`.
- AppEnv in `ServerApi.Ports.fs` gets the `pharmacy` field. `ServerApi.Adapters.fs` sets it to `pharmacyDisabled`, a
  port that refuses every send with a reason, so a production server sends nothing until the mail adapter exists.
  `Server.fs` puts the stub outbox in its place on a server that is not production. The hand-built AppEnv records in
  `StubAdapterTests.fs` get the field.
- Tests: `pharmacySendingTests`, `stubPharmacyTests`, and the refusing port: a send returns NotSent with its
  reason. The refusing port is new; the prototype has none.

### Step 11: the record of sends (server)

About 120 lines; SQL counts as shipped code.

- `ServerApi.Ports.fs`: `PharmacySend` and `PharmacySendLog`. Both functions of the log raise an exception when the
  store fails.
- A log in memory (`MemoryPharmacySends`), and an append-only `pharmacy_send` table in both `001-schema.sql` files
  with `SqlPharmacySends`. The table refuses a send of a version that is not in the store and an unknown document set.
- `scripts/SchemaDiagram.fsx` draws the table as a part of its own in the diagrams of `ARCHITECTURE.md`.
- AppEnv gets the `pharmacySends` field, and `ServerApi.Adapters.fs` sets it to the memory log without a store and to
  the SQL log with one. The hand-built AppEnv records in `StubAdapterTests.fs` get the field.
- Tests: `PharmacySendLogTests.fs`, a new file, for both logs and the AppEnv, and the schema tests. The PostgreSQL
  tests run only with `GENPRES_TEST_PG`.

### Step 12: the pharmacy commands of the API (Shared, server)

About 200 lines.

- Shared `Types.fs`: `PharmacySet`, `PharmacyPdf`, `PharmacySendRecord`, `PharmacyValue` and `PharmacyRefusal`.
  `PharmacyValue` names the missing value of an order, so that the client can translate it. Shared `Api.fs`:
  `PharmacyCommand` (preview and send, with a confirmation flag), `PharmacyResponse` and `processPharmacy`.
- `ServerApi.Commands.fs`: `PharmacyCommand.processCmd` answers only for the signed version that the session in the
  cookie shows, and refuses a version of a patient without an identity. A second send of a set for a version without
  the confirmation is refused with the earlier sends. A send that the pharmacy accepted but that cannot be recorded is
  logged, and the user still gets the answer that the documents were sent. While the rules are not loaded, both
  commands are refused, because the PICU letter would be printed without its advice.
- Both commands carry the `OpenedToken` of the tab, like the session commands. When another tab has the session, both
  are refused with `InactiveTab`, so that a send is never recorded under the name of the user of another tab.
- Sends of the same set and version run one at a time within one server, so that of two sends at the same time the
  second is refused with the first as an earlier send. Two servers that use the same database do not wait for each
  other.
- A Reader may preview and send, like a prescriber: only signing is limited to prescribers, and only a signed version
  can be sent. The user decided this in the review of this step.
- The server passes the solution rules that apply to the patient of the version to the PICU letter, with
  `Api.filterSolutionRules` of GenFORM. AppEnv gets the field `solutionRules` for this.
- AppEnv gets the product labels, the clock and the hospital time (`productLabel`, `utcNow`, `localTime`), which
  `ServerApi.Adapters.fs` sets. The documents print the print time and the signing time in the hospital time zone.
  `productLabel` looks up the G-Standaard label of a GPK in ZIndex, not the label of the GenFORM product, which is the
  hospital name when that differs from the G-Standaard name. `ServerApi.CompositionRoot.fs` adds `processPharmacy` to
  the server API. The hand-built AppEnv records in `StubAdapterTests.fs` and in `pharmacyCommandTests` get the fields.
- Tests: `pharmacyCommandTests`, with the refusal of a patient without an identity.

### Step 13: the state machine of the pharmacy dialog (Client.Core)

About 315 lines. Not in the prototype: the prototype keeps the state of the dialog as React state in the view.

- `StateMachines/PharmacyMachine.fs`: the chosen set, the preview, the document on screen, the send, the refusals, the
  earlier sends and the confirmation of a second send, with effects for the two calls to `processPharmacy`. An answer is
  used only for the request it names.
- The server decides whether a send needs a confirmation. Only the send that answers the question of the dialog is
  confirmed. After a lost answer the documents can be sent again without a confirmation, so that the server refuses
  when it recorded the lost send.
- During a send the dialog cannot be closed and no other set can be chosen. When the session ends during a send, the
  dialog closes and the user is told how the send ended.
- `MachinePolicies/PharmacyPolicy.fs`: the texts, the send button, the version the dialog opens for, and the notice for
  the session when another tab has it.
- The texts of the dialog as Terms, with their rows in `localization.tsv`, and `TextFormat.dateTime` for the time of an
  earlier send.
- `Scripts/load.fsx` of Client.Core loads the new files, and the two files of the hand-over between tabs that it
  lacked.
- Tests: `PharmacyMachineTests.fs` and `PharmacyPolicyTests.fs`, with their shared values in `PharmacyFixtures.fs`.

### Step 14: the pharmacy machine in the lanes, the client and the trail (Client.Core)

About 130 lines. Not in the prototype.

- `Lanes.fs`: the state, the messages and the effects of the pharmacy machine next to those of the signing machine. The
  end of an open session tells the pharmacy machine that the session ended, also when a new url starts the app over.
  `pharmacyAnswer` makes the message for an answer of the server. When the answer says that another tab has the session,
  the message carries the notice of `PharmacyPolicy.notice`, which goes to the session machine as `NoticeReceived`.
- `Client.fs`: the state of the dialog and the signed version it can be opened for, and an alert that tells how a send
  ended after the session ended: sent, refused or outcome unknown. The three cases are in `Helpers/Alert.fs`, and their
  texts in `Views/AlertText.fs` of the client. The alert for an unknown outcome has its own text, which says that the
  session has ended and that the patient must be opened again.
- A send in the open dialog counts as a pending request (`Request.PharmacySend` in `Helpers/Loads.fs`): it disables the
  menu, and a url that only changes the page is put back, so that the user sees the outcome in the dialog. It disables
  no page. A preview blocks nothing, because it can be made again.
- `Trail.fs`: the messages, the states and the effects of the machine for the readable trail, without the content of the
  PDFs, the names of the users and the session token.
- `ARCHITECTURE.md`: the row of the entry files names the pharmacy machine.
- Written and tested in a script first, and migrated after the user's review. The tests are in `LanesTests.fs`,
  `ClientTests.fs`, `TrailTests.fs`, `AlertTests.fs` and `BusyTests.fs`.

### Step 15: the pharmacy dialog (client)

About 270 lines, of which 200 in the new view. Step 15 closes #1559: the preview shows each PDF in a frame, from which
the browser prints it.

- `Views/PharmacyDialog.fs`: renders the state of step 13: the choice of NICU or PICU, a button per PDF, the PDF in a
  frame, the send button, the refusals, the warning about unsigned changes, the earlier sends and the confirmation of
  a second send. The unsigned changes are the differences between the order plan on screen and the signed version
  (`PlanDifferences`), compared only while the dialog is open.
- `Views/OrderPlan.fs`: the pharmacy action in the order plan action bar when the session has a signed version.
- `AppEnv.fs` of the client: the interface `IPharmacy`, next to `ISigning`, with its implementation in `App.fs`, which
  also carries out the effects of the pharmacy machine: the two calls to `processPharmacy` with the session token,
  answered through `pharmacyAnswer` of `Lanes.fs`, and the log of a failed request.
- `Pages/GenPres.fs` renders the dialog next to the Order Plan page, each in its own memo, so that a message of the
  dialog does not render the page and its table again. Of the pharmacy state the page reads only the version that its
  button opens. The page depends on `IBusy` only while it shows the bar that tells of a newer version, so that a send
  does not render the page either.
- `PharmacyPolicy.versionToOpen` gives the same version while the dialog is open, so that opening and closing the
  dialog do not render the page. Written and tested in a script first, and migrated after the user's review.
- `Server.fs`: the content security policy allows a frame with a `blob:` url. Without it the browser refuses the PDF when
  the server serves the client. The browser tests cannot show this, because they open the client on the Vite
  development server, which does not send the policy.
- Browser tests in `PharmacyTests.fs`: the PDF of each set, a send and the confirmation of a second send, the warning
  about unsigned changes, a preview and a send without an answer, a set without orders, and that the order plan table
  does not render while the dialog opens, sends and closes. The rules of the browser tests have no diluents, so no
  order has a VTGM there: the buttons that switch between the PDFs are checked in the app.
- In the app: pick the hospital and the department, sign an order plan, open the pharmacy dialog, choose each set and
  view each PDF; send a set, see it on the stub outbox page, send it again and confirm; change the order plan without
  signing and see the warning.
- With the built client served by the server, in Chrome and in Edge: choose the NICU set of an order plan with a
  continuous medication, see both PDFs and print one.

### Step 16: the dose warnings on the preparation protocol (GenORDER, server)

68 lines. Not in the prototype.

- `ProtocolWarning` and `ProtocolDocument.Warnings` in `PreparationProtocol`: the reasons for the pharmacist to check
  the order, printed in red bold next to "Aantal spuiten", as the AfsprakenProgramma does. The user decided on
  2026-12-23 which warnings are printed:
  - "Te hoge dosering" when the dose is above a maximum of the dose rule, per kg or for the whole patient, and
    "Afwijkende dosering" when it is below a minimum;
  - "Onjuiste concentratie" when the concentration in the syringe is outside the limits of the solution rule. A substance
    quantity or a syringe volume outside its limits gives no warning;
  - the notices of the order: not calculated on the current patient data, the rules no longer apply, and not preparable
    with the divisibility of the product.
- The dose of the product, and the dose and the concentration of every substance in it, are checked. A pump rate outside
  the drip rate of the solution rule gives no warning, because it is not a dose.
- `PreparationProtocolPdf.warningText` holds the texts, and `PreparationProtocolPdf.addSyringes` prints each warning on
  a line of its own.
- Tests: a dose at and just past each limit, a dose for the whole patient, a dose of the product, a second substance,
  a concentration above and below its limits, each notice alone and all together, and the red texts and the number of
  pages of the PDF.

### Step 17: the bed from the EHR (GenCORE, DataServices, GenORDER, server)

61 lines. Not in the prototype. Step 17 closes #1618.

The user decided on 2026-12-23:

- The bed is the field `Bed` of the GenCORE `Patient`, next to the identity and the patient data. It is stored with the
  EHR reading, so the API, the client and the database schema do not change.
- The documents print the bed of the latest EHR reading of the session: at the launch, a refresh or the signing. The bed
  is empty without a reading or without a bed.
- A change of only the bed gives no data notice at the signing, because no order depends on the bed.
- The `admissions` query must return the column `Bed`, which may be null. An installation adds the column to its own
  `patient-data.sql`; without it the read of the EHR patient fails and a session opens without EHR data.

The code:

- `Mapping.bed` in DataServices gives the bed of the current admission, without the spaces around it.
- `Session.Reads.sameData` replaces `sameDataApartFromAges` and leaves out the bed as well as the ages.
- `PreparationProtocol.create`, `ParenteralOverview.create` and `PicuTpn.create` take the bed after the identity.
- The test patients of the stub EHR are in the beds "NEO 1" and "ICK 1".
- Tests: the bed in the JSON and in JSON stored without the field, the column of the query, a blank bed, the bed of the
  current admission, a challenge and an accepted notice after a move to another bed, the bed of the session after the
  signing, and the bed on the prints.
