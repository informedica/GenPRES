# Implementation plan for issue #2399: write the resource warnings grouped and aligned in the console

2026-12-12. Drafted for review. Function names and line numbers are from `master` at `777f1444`. The code was
prototyped in a separate worktree first; this plan migrates that prototype.

## Problem description

A resource load writes several hundred warnings to the console, one line each, as a free text
(`FormLogging.formatMessage`, `src/Informedica.GenFORM.Lib/FormLogging.fs:14`). Warnings of one kind are spread
between other kinds, repeats are written again, and the columns of a line do not align, so a sheet author cannot see
which kinds of problems there are and how many of each.

`Message` (`src/Informedica.GenFORM.Lib/Types.fs:883`) holds a string for each level (`Info`, `Warning`,
`ErrorMsg`), so the text cannot be grouped by kind or split into columns after it is made.

## Approaches considered

1. Parse the text of a warning in the console formatter to find its kind and its fields.
2. Give `Message` a structure: the kind of problem, the fields that name the subject, and the detail. The console
   groups and aligns the messages from the structure; the log file writes each message as it does now.
3. Group the warnings at each warning site and log one text per group.

## Chosen approach

Approach 2. Decided by the maintainer during the prototype:

- **All levels carry the structure.** `Info`, `Warning` and `ErrorMsg` all hold a `MessageContent`
  `{ Kind; Subject; Detail }`; `ErrorMsg` keeps its `exn option`. `MessageKind` is one union, with one case per kind
  of problem, for every level.
- **The log file keeps one event per message.** Only the console is grouped.
- **Other server output is not part of this issue.**
- **`DataNotRead`** is the kind for data that could not be read, whatever way it is read.
- **No level prefix in the text.** `formatMessage` no longer writes "Warning:" or "Error:"; the log line carries the
  level.
- **Console layout.** One group per level and kind, with a header that holds the symbol of the level, the header of
  the kind and the count. One row per subject, the fields in aligned columns, rows sorted without regard to case. An
  exact repeat is one row with ×n before the detail. A subject field longer than 40 characters is cut in the middle
  with an ellipsis; rows that differ but would look the same after the cut keep their fields in full. A detail of up
  to 30 characters stays on its row; when a longer detail would make its row longer than 120 characters, every
  detail of the group goes on the line under its row. A column that is empty in every row is left out.
- **Overlapping solution rules.** The second rule is the detail, so that it is written under the first. Both rules
  show their dose range. The rule ids are added when the two rules would otherwise read the same, or when another
  pair gives the same warning, so that every row points to its own two rules. Pairs are not merged.
- **Subjects without repeats.** A component, or a single substance, with the name of the generic is left out of the
  subject. A link rule side that matches no dose rule names the generic of the side.

## Confidence

High. The prototype builds without warnings and every test passes, and the grouped console was checked on real
resource loads. The messages change text only; no rule loads differently.

## Steps

Each step is one pull request, with its tests moved from the prototype. Step 2 changes the type of every message at
once, so it is larger than 200 lines of shipped code; the change there is mechanical.

### Step 1: the message structure

- `Types.fs`: add `MessageKind` and `MessageContent` before `Message` (line 883), each case and field with its `///`
  line. `Message` itself does not change yet.
- New file `MessageContent.fs` after `Types.fs` in the project file, with `header` (the header of the group of a
  kind), `create` and `toText` (the header, the subject fields and the detail, joined by ": ", empty parts left out).
- Tests (`tests/Informedica.GenFORM.Tests/Tests.fs`, a new `testList` for the message content): `toText` gives the
  header, the subject fields and the detail; it leaves out an empty detail, empty subject fields and an empty
  subject.

### Step 2: every message carries the structure

- `Message` holds `MessageContent`: `Info of MessageContent`, `Warning of MessageContent`,
  `ErrorMsg of (MessageContent * exn option)`. `GroupedRuleData.Warnings` (`Types.fs:1249`) becomes a
  `MessageContent list`.
- Convert every site that makes a message to `MessageContent.create` with its kind, the subject fields and the
  detail. The sites are in `Api.fs`, `DoseRule.fs`, `DoseRuleData.fs`, `LinkRule.fs`, `Mapping.fs`, `Product.fs`,
  `RenalRule.fs`, `Resources.fs`, `RuleSet.fs`, `SolutionRule.fs`, `Utils.fs`, and in GenORDER `OrderContext.fs`
  (lines 1905 and 2078) and `OrderPlan.fs` (line 60). `DoseRuleLoader.fs` wraps the row warnings in `Warning`
  (lines 147-149) and needs no change, because those warnings become `MessageContent`.
- The functions that made a label for a warning return the subject fields: `DoseRule.label` (line 1201) becomes
  `DoseRule.subject`, `DoseRuleData.describe` (line 604) `DoseRuleData.subject`, `SolutionRule.label` (line 767)
  `SolutionRule.subject`, `SolutionRule.warningLabelOfRows` (line 848) `SolutionRule.subjectOfRows`,
  `Mapping.formRouteLabel` (line 375) `Mapping.formRouteSubject`, and `RenalRule.describe` (line 708) moves above
  the renal limit warnings as `RenalRule.subject`. `DoseRule.componentWarnings` (line 1263) takes the kind. The
  functions that made the text of a sheet problem return its content: `Mapping.totalsRowErrorText` becomes
  `totalsRowWarning`, and in `Resources.fs` `normalValueErrorText` becomes `normalValueErrorWarning`,
  `normalValueSheetErrorText` `normalValueSheetError`, `normalValueSheetWarningText` `normalValueSheetWarning` and
  `egfrBandSheetWarningText` `egfrBandSheetWarning`. The GenFORM tests call `normalValueSheetErrorText`
  (`Tests.fs:8857`) and `RenalRule.describe` (`Tests.fs:10109`) and change with them.
- `DoseRuleData.validateData` names the missing column as the detail, and `dedupRowsByRowId` returns
  `MessageContent` warnings.
- `Utils.Message.createExnMsg` (line 29) makes a `LoadFailed` message with the source as the subject and an empty
  detail, so that the message of the exception is written once, by `formatMessage`; replacing the source of an error
  puts the source first in the subject. The sources are bare names, such as `RenalRule.getDetails`.
- `FormLogging.formatMessage` writes `MessageContent.toText`, without the level prefix, and the message of the
  exception of an error on the next line. `Resources.messageText` (line 229) uses `toText` too.
- The texts of a provider that did not load (`ServerApi.Adapters.notLoaded`, line 285) come from `formatMessage`,
  so they lose the "Error:" prefix as well.
- `OrderContextService.refusal` (`ServerApi.Services.fs`), whose text the user sees, writes the detail of each
  message, or its full text when the detail is blank, so that no English header comes before the Dutch text of a
  refusal.
- Tests: the existing text expectations in GenFORM, GenORDER (`OrderPlanTests.fs`, `RuleCheckTests.fs`) and the
  server (`RequiredLinksTests.fs`, `ResourceErrorTests.fs`) check the kind and the subject or the new text. New:
  `formatMessage` writes no level and writes the exception of an error after the text.

### Step 3: the grouped console

- `FormLogging.fs`: add `levelContent`, `LoadMessages` (an `IMessage` with the messages of one level of a resource
  load) and the module `MessageGroup` with `ofMessages`, `toText` and `messagesText`, which group, sort, count and
  align as the chosen approach describes. `formatMessage` writes `LoadMessages` grouped.
- `Api.logGenFormMessages` (line 15) logs one `LoadMessages` event per level instead of one event per message.
- Server `Logging.fs`: `EventFormat.formatMessage` (line 182) registers `LoadMessages`; `JsonLines` (line 217) writes
  one line per message of a `LoadMessages` event, so the log file keeps one event per message; `ConsoleText` writes
  the grouped text.
- MCP `Logging.fs`: `EventFormat.formatMessage` (line 94) registers `LoadMessages` too, and its own `JsonLines`
  (line 134), which the MCP log file uses (line 213), writes one line per message of a `LoadMessages` event, as the
  server's does. The MCP server loads its provider through `Api.getCachedProviderWithDataUrlId` (`Program.fs:51`),
  so without these changes the MCP log writes "cannot format" for every resource load, or one grouped line per
  level. The prototype missed this.
- Tests: the `MessageGroup` tests from the prototype: grouping by kind in first-occurrence order, the symbol of the
  level, sorting without regard to case, a repeat once with its count, no merge for another detail, aligned details
  for subjects of different length, the cut of a long field, the clash rule, the short detail, details under their
  rows, the count before the detail, a detail without subject, the blank line between groups, and the FsCheck
  property that no message is left out. Server `LoggingTests.fs`: the file writes one line per message, the console
  writes them grouped. MCP `Tests.fs`, with the `jsonLine` helper (line 50): a `LoadMessages` event writes one JSON
  line per message, and no line says "cannot format".

### Step 4: subjects for the grouped rows

- `SolutionRule.competingRules` (line 1286): the second rule is the detail; both rules show their dose range; the
  rule ids are added as the chosen approach describes; `List.distinct` goes, so every pair is a warning.
- `DoseRule.componentWarnings`: a component with the name of the generic is left out of the subject.
- `SolutionRule` undiluted strength warning: a single substance with the name of the generic is left out.
- `LinkRule`: a side that matches no dose rule names the generic of the side in the subject.
- Tests: the four competing solution rule tests from the prototype (different dose ranges show no ids, equal dose
  ranges with other weights show no ids, rules that read the same show their ids, pairs that would give the same
  warning show their ids), and the existing component and link rule tests updated.

## After the migration

Delete the prototype worktree and its branch, and drop the superseded script `GroupedWarnings.fsx` from the stash.
