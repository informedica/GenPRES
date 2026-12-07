# Implementation plan for issue #1561: a help page with frequently asked questions, contacts and the symbols

2026-12-07. Drafted for review. Line numbers are from `master` at `b9a57df3`. This implementation plan migrates the
prototype in the worktree `GenPRES-1561-help-page`, branch `proto/1561-help-page`, which is not committed.

## Problem description

GenPRES has no page that tells a user what GenPRES is, what the coloured severity lines under an order mean, whom
to contact for a malfunction, a question about prescribing or feedback, and what to do when GenPRES is not
available. The issue asks for such a page, after the design proposal in Figma, with frequently asked questions whose
content the design team provides later (#1561).

## Approaches considered

For the questions and answers:

1. Localization terms, a pair of terms per question, translated like every other text of the client. Chosen by the
   maintainer on 2026-12-07.
2. A sheet of the medication rules spreadsheet, loaded as a resource.
3. A Markdown file served by the server.

For the contact details, which differ per hospital:

1. Settings of the deployment, sent to the client with the server settings. Chosen by the maintainer on 2026-12-07.
   No setting per hospital existed before. The maintainer chose on 2026-12-07, during step 1, that they are not
   environment settings but a JSON file, `data/config/help.json`, with a set of settings per location.
2. Localization terms, the same for every deployment.
3. A sheet of the spreadsheet.

For the give feedback card, the report a problem card and the guided tour: links from the same settings. Chosen by
the maintainer on 2026-12-07.

For the introduction "What is GenPRES?": the text is a term, with the names of the hospital, the pharmacy and the
EHR filled in from the same settings. Chosen by the maintainer on 2026-12-07.

For a setting that is not set: the page shows the placeholder of the design, such as `[afdeling] · [telefoon/e-mail]`.
Chosen by the maintainer on 2026-12-07.

For the content of the questions, which the design team provides later: steps 4 and 5 ship with an empty list of
questions, and a category then shows "No questions found." The questions follow later, how is still to be
determined. Chosen by the maintainer on 2026-12-07.

## Chosen approach

- The help settings file `data/config/help.json`, read by the server at start-up: an object per location with nine
  fields, `pharmacy`, `ehr`, `malfunction`, `prescribing`, `feedback`, `unavailable`, `feedbackUrl`, `problemUrl` and
  `tourUrl`. Each is one line of text; an absent or blank field counts as not set. A missing file gives no settings;
  a file that cannot be parsed gives a warning at start-up and no settings. The page shows the set of the hospital in
  use, which starts as `GENPRES_LOCATION`, and names that hospital in the introduction; there is no setting for the
  name of the hospital. Chosen by the maintainer on 2026-12-07.
- The contract gets a record `HelpSettings` with an optional string per field, and the field
  `Help: Map<string, HelpSettings>` on `ServerSettings`, keyed by location. The client already loads the server
  settings at start-up, so the page needs no new API call. While the server settings load, and when they fail to
  load, the page shows every placeholder.
- The start-up banner names the locations that have help settings, or says that none has.
- Client.Core gets the page case `Page.Help`, its trail name `Help`, and the terms of the page. A term's fallback
  text equals its English row.
- The categories and the questions, and the filter of the questions by search text and category, move from the
  view of the prototype to Client.Core, so that tests reach them. Chosen by the maintainer on 2026-12-07.
- The client gets the view `Views/Help.fs`, a help button in the title bar and a menu item at the end of the side
  menu. The title bar reads "GenPRES FAQ" on the help page.
- The page shows, from top to bottom:
  - the card "What is GenPRES?" with the filled introduction and the line of the guided tour, a link when the tour
    link is set;
  - the card of the symbols, the alert, warning and caution marks in their severity colours with their meaning, and
    the card "Reporting and help" with the four contacts;
  - the frequently asked questions: a heading, a search field and four category cards, Account, Working with
    GenPRES, Errors and malfunctions, and Other questions. The questions show when the user searches or chooses a
    category; a second click on the chosen category shows all categories again. A search matches the question or the
    answer, ignoring case;
  - "Need help?" with the give feedback card and the report a problem card, which open their link in a new tab when
    the link is set.

## Confidence

High for the settings and the page layout. The prototype builds, and ran in the browser with sample settings and
without settings, where it shows the placeholders. The tests of the prototype cover the settings, the blank setting
and the banner text. The agent did not run the full test suites on the prototype. The page has no questions yet, so
the search and the category filter were only seen with an empty list.

## Open points for the maintainer

- **The contract record and the page case (steps 1 and 2).** `HelpSettings`, the field on `ServerSettings` and the
  union case `Page.Help` cannot be shadowed in a script for the code compiled against them, as in the plans of #1616
  and #2227. Either the scripts copy the server functions with a copy of the records, or the maintainer allows the
  type changes and their uses as a direct edit. The steps write them as a direct edit with the tests moved from the
  prototype. A new term needs no script.
- **Access to the page.** In the prototype the help page opens without login, unlike the settings page, and hides
  the patient panel, like the settings page. The help button is disabled while a request is pending, like the other
  buttons of the title bar.
- **The translations.** The agent wrote the Dutch, French, German, Spanish and Italian text of the 41 terms in
  `data/localization/localization.tsv`. They need the maintainer's review before they are pasted into the sheet.

## Steps

Each step is one pull request within the limit of 200 changed source lines. Step 1 changes the contract and the
server. Steps 2 to 6 change the client view, which is edited directly, and add terms to Client.Core; step 4 also adds
the question filter to Client.Core through a script. Each step needs
the step before it. Step 1 changes nothing a user sees. From step 2 on the page is reachable and grows a section per
step, so a user sees a page that is not complete yet between the steps.

### Step 1: the server sends the help settings

The contract and the server, with the open point on the record type.

- `src/Informedica.GenPRES.Shared/Api.fs`: after `routerPaths` (`Api.fs:549`), the record `HelpSettings` with its
  nine fields, each with its comment; the field `Help: Map<string, HelpSettings>` on `ServerSettings`, after
  `DefaultLocation` (`:567`).
- `src/Informedica.GenPRES.Server/Server.fs`, module `Config`:
  - the field `Help` on `Settings`, after `Location` (`Server.fs:59`), empty in `fromEnv`;
  - `toServerSettings` passes it on, after `DefaultLocation` (`:288`);
  - `helpPath`, `parseHelp` and `readHelp`, before `banner` (`:316`): the path of the file, the parse of its JSON with
    `System.Text.Json` into a map per location, and the read, which gives no settings for a missing file;
  - `helpSettingsText help`: the locations with help settings, joined by commas, or
    "none (the help page shows placeholders)";
  - the banner gets the line `help settings = ...` after the line of `GENPRES_LOCATION` (`:333`);
  - `main` reads the file before the banner (`:861`) and writes a warning when it cannot be parsed.
- `DEVELOPMENT.md`: the section "Help page" with an example file, the table of the nine fields and the Docker
  mount, before "Password policy" (`:576`).
- Tests:
  - `tests/Informedica.GenPRES.Server.Tests/ConfigTests.fs`: the expected settings of `:358` and `:370` get the empty
    `Help`; a new list `helpTests`: the parse per location with a blank, an absent and a non-string field as None,
    the parse errors, the missing file, the settings reaching the server settings, and the banner text.
  - The fixtures of `ServerSettings` get the empty `Help`:
    `tests/Informedica.GenPRES.Server.Tests/StubAdapterTests.fs:3884`, `:3911`, `:4888`, `:5281` and
    `tests/Informedica.GenPRES.Client.Core.Tests/StateMachines/ShellMachineTests.fs:56`.

About 90 changed source lines.

### Step 2: the help page with the introduction

Client.Core without a script, with the open point on the page case; the client edited directly.

- `src/Informedica.GenPRES.Client.Core/Helpers/Page.fs`: the case `Help` after `Settings` (`Page.fs:18`).
- `src/Informedica.GenPRES.Client.Core/Trail.fs`: the trail name `"Help"` after `Settings` (`Trail.fs:783`).
- `tests/Informedica.GenPRES.Client.Core.Tests/StateMachines/ShellMachineTests.fs`: two tests after the tests of the
  settings page (`ShellMachineTests.fs:82`): the help page shows to a user not logged in, and a logout leaves the
  user on the help page.
- `src/Informedica.GenPRES.Client.Core/Policies/BusyPolicy.fs` is not changed: through the cases of `changes` that
  match any page (`BusyPolicy.fs:15-24`), a patient, plan behind, session, signature, settings, localization or
  counting request disables the help page, and no other request does.
- `tests/Informedica.GenPRES.Client.Core.Tests/MachinePolicies/BusyTests.fs`: `Page.Page.Help` in `allPages`
  (`BusyTests.fs:22`), so the tests over every page cover the help page. No expected list of pages changes: the
  test that expects every page to be disabled compares with `allPages` (`:233`), and no other list holds the help
  page.
- `src/Informedica.GenPRES.Client.Core/Models/Terms.fs`: after `Totals Fat` (`Terms.fs:418`), the terms
  `Help and FAQ`, `Help FAQ`, `Help What Is GenPRES`, `Help What Is GenPRES Text`, `Help Tour`,
  `Help Placeholder Hospital`, `Help Placeholder Pharmacy`, `Help Placeholder Ehr` and `Help Placeholder Link`; their
  rows in `data/localization/localization.tsv` after `Totals Fat` (`localization.tsv:327`).
- `src/Informedica.GenPRES.Client/MUI.fs`: the icon `HelpOutline` after `Settings` (`MUI.fs:60`).
- `src/Informedica.GenPRES.Client/Global.fs`: the page name of `Pages.Help` (`Global.fs:37`).
- `src/Informedica.GenPRES.Client/Components/TitleBar.fs`: the prop `openHelp` after `onLogout` (`TitleBar.fs:34`),
  and the help button before the login button, after the last menu (`:451`).
- `src/Informedica.GenPRES.Client/Pages/GenPres.fs`: the menu item after `Settings` (`GenPres.fs:54`, `:77`); no
  patient panel on the help page (`:181`); the title "GenPRES FAQ" on the help page; `openHelp` opens the page
  through `guardedUpdatePage`; the view of the page (`:274`).
- `src/Informedica.GenPRES.Client/Views/Help.fs`, new, and its line in the project file after `Views/Settings.fs`
  (`Informedica.GenPRES.Client.fsproj:76`): the module, the styles of a card and of the page, the help settings of
  the hospital in use from the server settings with the placeholder for a setting that is not set, and the card
  "What is GenPRES?" with the introduction filled through `TermText.fill` and the tour line.
- `dotnet fsi scripts/CheckLocalization.fsx` passes.

About 170 changed source lines.

### Step 3: the symbols and the contacts

The client edited directly.

- `Terms.fs` and `localization.tsv`: the terms `Help Symbols`, `Help Symbols Text`, `Help Symbol Alert`,
  `Help Symbol Warning`, `Help Symbol Caution`, `Help Report`, `Help Report Malfunction`, `Help Report Prescribing`,
  `Help Report Feedback`, `Help Report Unavailable`, `Help Placeholder Contact`, `Help Placeholder Feedback Contact`
  and `Help Placeholder Unavailable`.
- `Views/Help.fs`: a symbol row with the mark of `Components.SeverityMark` in the colour of
  `Mui.Styles.severityColor`; the card of the symbols; the card "Reporting and help" with the four contacts; both
  cards in two columns under the introduction.
- `dotnet fsi scripts/CheckLocalization.fsx` passes.

About 180 changed source lines.

### Step 4: the search in the frequently asked questions

Client.Core through a script, `src/Informedica.GenPRES.Client.Core/Scripts/HelpQuestion.fsx`, with its tests; the
client view edited directly.

- `Terms.fs` and `localization.tsv`: the terms `Help FAQ Heading`, `Help FAQ Text`, `Help FAQ Search` and
  `Help No Questions`.
- `src/Informedica.GenPRES.Client.Core/Models/HelpQuestion.fs`, new, in the project file after
  `Models/OrderContextText.fs` (`Informedica.GenPRES.Client.Core.fsproj:25`): the category of a question with its
  four cases, the question with its category, its text and its answer, the function that creates a question, and
  the filter that keeps the questions that contain the search text in the question or the answer, ignoring case and
  the spaces around the search text, and that belong to the chosen category when one is chosen. The names are the
  maintainer's to choose at review of the script.
- `tests/Informedica.GenPRES.Client.Core.Tests/Models/HelpQuestionTests.fs`, new, in the project file after
  `Models/TotalNormTests.fs` (`Informedica.GenPRES.Client.Core.Tests.fsproj:32`): an empty or blank search keeps
  every question; a match in the question; a match in the answer; the case ignored; no match gives an empty list; a
  category keeps only its questions; a category and a search together.
- `Views/Help.fs`: the filter from Client.Core; the empty list of questions; the state of the search text and of
  the chosen category, which stays None until step 5; the heading, the search field with its search icon, and the
  list of questions that match, with "No questions found." when none matches.
- `dotnet fsi scripts/CheckLocalization.fsx` passes.

About 170 changed source lines. The script is deleted in this step.

### Step 5: the categories of the frequently asked questions

The client edited directly.

- `Terms.fs` and `localization.tsv`: the terms `Help Categories`, `Help Category Account`,
  `Help Category Account Text`, `Help Category Working`, `Help Category Working Text`, `Help Category Errors`,
  `Help Category Errors Text`, `Help Category Other` and `Help Category Other Text`.
- `Views/Help.fs`: a category card with its icon, title and subtitle, marked when chosen; the four cards in three
  columns under the heading "What is your question about?". A click chooses the category; a second click on the
  chosen category shows all categories again.
- `dotnet fsi scripts/CheckLocalization.fsx` passes.

About 110 changed source lines.

### Step 6: need help, with the feedback and problem cards

The client edited directly.

- `Terms.fs` and `localization.tsv`: the terms `Help Need Help`, `Help Need Help Text`, `Help Feedback`,
  `Help Feedback Text`, `Help Problem` and `Help Problem Text`.
- `Views/Help.fs`: an action card that opens its link in a new tab when the link is set and shows the link
  placeholder otherwise; the give feedback card and the report a problem card under "Need help?".
- `dotnet fsi scripts/CheckLocalization.fsx` passes.

About 90 changed source lines.

### Later: the questions

Waits for the content from the design team; how the questions are added is still to be determined.
