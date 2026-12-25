# Contributing to GenPRES

Thank you for your interest in contributing to the GenPRES project! This document provides guidelines for contributing to our open source medication order entry solution.

## About GenPRES

GenPRES is an open source software initiative to enable a **Safe and Efficient** medication prescriptions, preparation and administration workflow. The project aims to reduce medication errors through Clinical Decision Support Software (CDSS) that handles:

1. Looking up rules and constraints
2. Calculations
3. Verification of correct applications of rules and constraints and subsequent calculations

**Important**: GenPRES is being developed to comply with Medical Device Regulation (MDR) certification guidelines. Documentation and processes related to MDR compliance will be added to the project as development progresses. Contributors should be aware that all code changes must adhere to medical device software development standards and quality requirements.

## How to Contribute

### Ways to Contribute

- **Report bugs** by creating detailed issue reports
- **Suggest features** through feature request issues
- **Improve documentation** by fixing typos, adding examples, or clarifying instructions
- **Submit code changes** via pull requests
- **Help with testing** by running the application and reporting issues
- **Join discussions** in our [Slack workspace](https://genpresworkspace.slack.com)

## Issue Reporting

Fill in information according to the appropriate template:

- [Bug reports](./.github/ISSUE_TEMPLATE/bug_report.md)
- [Feature requests](./.github/ISSUE_TEMPLATE/feature_request.md)
- [UX / Design issues](./.github/ISSUE_TEMPLATE/ux_report.md)

Write the title of an issue as the heading of a commit, `type(scope): description`, for example `fix(genorder): the dose quantity of an enteral feeding cannot be set`. The types and scopes are listed in the [commit message instructions](./.github/instructions/commit-message.instructions.md#issue-titles). A check labels an issue whose title is not in that form with `needs title`; an issue filed with the UX / Design template may keep a plain title.

## Pull Request Process

Maintaining open-source software is difficult, and it's easy to be inefficient with maintainers' and contributors' time. Our pull request process is intended to reduce the amount of time lost to inefficiencies such as slow code reviews and reimplementing (or even rejecting) contributions, and to reduce the likelihood of accepting substandard contributions just because a lot of time has been spent on them.

We acknowledge that the process does place some up-front burden on contributors, but this early communication will help everyone to spot and correct potential problems before a lot of time has been spent. In exchange for contributors following the process, reviewers and maintainers will endeavor to be prompt with responses and reviews.

The process is meant to support productive develpoment, not be a hindrance to it, and maintainers will be pragmatic. In addition, we will monitor its effectiveness, and tweak as necessary; we want to keep the process as light as possible while still achieving the underlying aims.

### Steps

- Before making changes, describe the desired change in an issue.
- If maintainers agree that the change would be valuable, propose a high-level implementation plan in a PR to a markdown file in [./docs/implementation-plans/](./docs/implementation-plans/). The filename should contain the issue number and a short title, e.g. 54-multilingual-user-guide.md.
- Once an implementation plan is agreed, changes can be submitted via implementation PRs. Each implementation PR should have no more than 200 changed source lines, and [ideally 25-100](https://graphite.dev/blog/the-ideal-pr-is-50-lines-long). Use feature flags if necessary to prevent incomplete changes from being surfaced in the application.
- Source lines are the changed lines of the shipped code: the files under `src/` that build into the application (F#, SQL, project files). Not counted: tests, prototype `.fsx` scripts, documentation, and lock or generated files. A PR may therefore change more lines in total, as long as its source change stays within the limit.
- Reviewers may request that complex changes are split into smaller PRs, even if the original PR has fewer than 200 changed
source lines.
- Every PR addresses an issue, or carries out a step of an implementation plan that is based on one or more issues. Certain changes can go straight to implementation PR without an implementation plan, but still address an issue:
  - Code changes of fewer than 25 changed source lines.
  - Documentation-only changes.
- Reviewers will ask authors to rework or resubmit PRs that don't meet the above guidelines.

### Before Submission

1. **Fork and Branch**: Create a feature branch from `master`
2. **Follow Coding Standards**: Ensure your code follows our F# and commit message guidelines
3. **Write Tests**: Include comprehensive tests for new functionality
4. **Update Documentation**: Update relevant documentation and comments
5. **Test Locally**: Run all tests and ensure the application builds successfully
6. **Markdown Lint**: Address any Markdown warnings flagged by the pre-commit hook (see [Markdown Linting](#markdown-linting) below)
7. **Code Style**: Fix any finding of the code style check (see [Code Style Check](#code-style-check) below)

### Submission

Documented in [the pull request template](./.github/PULL_REQUEST_TEMPLATE.md).

### Responsibilities

#### Authors

Authors must ensure that code works and meets requirements (including what was agreed in the implementation plan) before submitting a PR. In particular, they should be confident that there are no bugs or security vulnerabilities.

Before marking PRs as ready for review, authors should review changes themselves, adding comments that highlight important changes or providing justification for something that a reviewer would be likely to ask about.

#### Reviewers

Reviewers should review PRs promptly, or select a new reviewer if they are unable to do so.

Reviewers must check that code changes: work; meet guidelines and standards; are not more complex than necessary.

Suggestions should be clearly categorized as follows: blocking (must be addressed before the PR can be merged); required but not blocking (must be addressed, but could be in a follow-up PR); optional (don't ever have to be addressed).

## AI-Assisted Contributions

GenPRES welcomes contributions that use AI coding tools, but requires transparency and adherence to the project's source code access policy.

### LLM Source Code Access Policy

An LLM writes code in `.fsx` scripts, never in `.fs` source files, and changes a source file only to migrate a script that passes its tests and that the contributor has reviewed, when the contributor asks for it. The exceptions are the ones [AGENTS.md](AGENTS.md) lists: comments and documentation, an explicitly requested refactoring of a single function, and client-side UI code in `src/Informedica.GenPRES.Client/`. The UI exception does not reach `src/Informedica.GenPRES.Client.Core/`: its files are plain F# that runs in FSI, so they go through `.fsx` scripts like any other library. Contributors using AI tools (GitHub Copilot, Claude, Cursor, Warp AI, etc.) follow the [script-based development workflow](AGENTS.md#script-based-development-workflow); prototype scripts stay in the untracked `Scratch/` folder and are deleted once their migration is merged.

### Vibe Coding Disclosure

**Vibe coded** means code that was substantially generated by an LLM with minimal manual modification — e.g., accepting large blocks of AI-suggested code without line-by-line review, or prompting an AI to implement a feature end-to-end.

Contributors must explicitly disclose in their pull request when any code is vibe coded, using the checkbox in the [PR template](.github/PULL_REQUEST_TEMPLATE/implementation.md). When disclosing, describe:

- Which parts of the PR were AI-generated
- Which AI tool was used
- How the generated code was verified (tests, manual review, FSI validation, etc.)

Vibe-coded PRs will receive additional scrutiny during review, given GenPRES's status as medical device software where unvalidated code poses a patient safety risk.

## Community and Communication

### Slack Workspace

Join our [Slack workspace](https://genpresworkspace.slack.com) for:

- **Questions**: Ask questions about the codebase or medical domain
- **Discussions**: Participate in design discussions
- **Collaboration**: Coordinate with other contributors
- **Support**: Get help with setup or development issues

### Code of Conduct

- **Be Respectful**: Treat all contributors with respect and kindness
- **Be Patient**: Remember that contributors have varying levels of experience
- **Be Constructive**: Provide helpful feedback and suggestions
- **Medical Focus**: Keep discussions focused on improving medication safety and efficiency

## Getting Help

- **Documentation**: Check the [README.md](README.md) for setup instructions
- **Issues**: Search existing issues before creating new ones
- **Slack**: Join our [workspace](https://genpresworkspace.slack.com) for real-time help
- **Code Examples**: Look at existing code in the libraries for patterns and examples

## Development

Documented in [./DEVELOPMENT.md](./DEVELOPMENT.md).

## External Dependencies

A new package is noted here with the library that takes it and what for.

- **YamlDotNet** (16.3.0, Main group), in GenORDER: writes and reads the medication text as a
  YAML document, through the medication's Dto.
- **FsToolkit.ErrorHandling**, already in the Main group, now also referenced by GenORDER: it
  collects every error of a medication text that does not read.
- **The system time zone database** (tzdata), in the server: `GENPRES_TIME_ZONE`, default
  `Europe/Amsterdam`, is looked up in it at the start, and a host without the zone refuses to
  start. The Debian-based `aspnet` runtime image ships it; an Alpine or chiseled image may not.
- **Python 3 and the GitHub CLI** (`gh`), for the code health metrics tool in `tools/metrics/` only: it uses
  the Python standard library and reads the pull requests, issues, build logs and CI artifacts through `gh`. Nothing in the build,
  the tests or the application needs either.
- **A share in the local network** (optional), in the server: with `GENPRES_SHARE` set, the server reads the
  cache files, the rules workbook and the help settings from that directory and refuses to start when a required
  file is missing. `compose.share.yaml` mounts the share as a CIFS or an NFS volume; see DEVELOPMENT.md.
- **A folder for uploaded resource files**, in the server and the MCP server: a rules workbook or cache file in
  `data/upload` is read before the original. `compose.yaml` mounts the folder, so an update of the container keeps the
  files; see DEVELOPMENT.md.
- **Npgsql** (10.0.4, Main group), in the server: the driver of the session store on PostgreSQL, the production
  database. The store tests also run on PostgreSQL when `GENPRES_TEST_PG` holds a connection string; CI starts a
  `postgres:17` service container for them on the ubuntu leg. `compose.postgres.yaml` runs the database as a
  `postgres:17` service next to the server; see DEVELOPMENT.md.
- **Microsoft.Data.SqlClient** (6.1.8, Main group), in Informedica.DataServices.Lib: the driver that reads the
  patient data from the SQL Server database of the hospital patient data provider. An installation has its own
  queries in `config/patient-data.sql`. The `admissions` query must return the column `Bed`, the name of the bed,
  which may be null; without the column the read fails and a session opens without EHR data.
- **PDFsharp** and **PDFsharp-MigraDoc** (6.2.4, Main group), in the server: they make the PDF files for the
  pharmacy. 6.2.4 is the last release under the MIT licence; later releases are AGPL-3.0-only, so do not update them.
- **Liberation Sans and Liberation Mono** (2.1.5, SIL Open Font License), in the server: the font files in
  `src/Informedica.GenPRES.Server/fonts`, embedded in the server for the PDF files, with their licence.

## Code Formatting (Pre-Commit Hook)

F# files staged for commit are automatically formatted by [Fantomas](https://github.com/fsprojects/fantomas) via the Husky pre-commit hook. The hook delegates to `.husky/scripts/format-staged.sh`, which receives the staged F# files as positional arguments, runs `dotnet fantomas` on them, and re-stages the formatted output.

> **Caveat**: Fantomas always formats the **full working-tree** version of each file, not just the hunks you staged. If you used `git add -p` to stage only specific hunks, the unstaged hunks of the same file will be silently pulled into the commit. The hook prints a warning when this is about to happen — read it carefully and abort the commit if necessary.

Which files the hook picks up is an allowlist in `.husky/task-runner.json`: `src/`, `tests/`, `benchmark/` and `build/`. It is deliberately the same set that CI's `dotnet fantomas --check .` covers, so a commit cannot pass the hook and then fail the format check.

**`.fsx` scripts are not formatted at all** — `.fantomasignore` excludes them, so the script-based development workflow is free of formatting churn. The same file also excludes `tests/Informedica.Agents.Tests/Tests.fs`, which Fantomas miscompiles (its own output fails validation, still true in 8.0.0).

Two files govern the result and must be bumped together: `.editorconfig` pins the style, and `.config/dotnet-tools.json` pins the Fantomas version. Neither is sufficient alone — Fantomas has changed defaults and removed settings across majors, so a version bump without reviewing the resulting diff can reformat the tree silently. Since Fantomas 8 a misspelled `fsharp_` key warns on stderr instead of being ignored, so a clean `dotnet fantomas --check .` also validates `.editorconfig`.

`git blame` skips the repository-wide reformat commit if you opt in once:

```bash
git config blame.ignoreRevsFile .git-blame-ignore-revs
```

You can also run Fantomas manually on the entire repo:

```bash
dotnet run Format
```

For the full list of helper scripts (run modes, Docker, tests, hooks) and what each one does, see [Helper Shell Scripts](DEVELOPMENT.md#helper-shell-scripts) in DEVELOPMENT.md.

## Code Style Check

`scripts/CheckCodeStyle.fsx` checks the comment and layout rules that Fantomas does not check. For now it covers GenUNITS, GenSOLVER and GenORDER. The pre-commit hook runs it when you commit a file of these libraries, and CI runs it on every build. Unlike the Markdown lint, it blocks the commit.

Old findings are listed in `scripts/CheckCodeStyle.baseline.tsv`. The check fails on a new finding, and on a listed finding that is gone. So:

- Fix a new finding in the code. Do not add it to the baseline.
- When you fix or delete code with a listed finding, run the command below and commit the changed baseline too.

```bash
dotnet fsi scripts/CheckCodeStyle.fsx                    # check
dotnet fsi scripts/CheckCodeStyle.fsx --prune-baseline   # remove the findings that are gone
```

## Markdown Linting

Markdown files are linted automatically as a pre-commit hook using [markdownlint-cli2](https://github.com/DavidAnson/markdownlint-cli2). The hook is **non-blocking** — it prints warnings but never prevents a commit from succeeding.

Lint issues should still be assessed and addressed over time to maintain documentation quality.

### Running the linter manually

```bash
# Lint all Markdown files (node_modules is excluded via the "ignores"
# key in .markdownlint-cli2.jsonc)
npx markdownlint-cli2 "**/*.md"

# Lint a specific file
npx markdownlint-cli2 README.md
```

You can also run it as a FAKE build target:

```bash
dotnet run MarkdownLint
```

### Configuration

Rules are configured in [`.markdownlint-cli2.jsonc`](./.markdownlint-cli2.jsonc) at the project root. The most common style-only rules (line length, duplicate headings, emphasis-as-heading) are disabled to reduce noise. Structural rules (trailing spaces, fenced code block syntax, etc.) remain enabled.

### VS Code integration

Install the [markdownlint extension](https://marketplace.visualstudio.com/items?itemName=DavidAnson.vscode-markdownlint) for inline lint feedback while editing Markdown files.

## Recognition

All contributors will be recognized in our project documentation. We appreciate every contribution, whether it's code, documentation, testing, or community support!

## License

By contributing to GenPRES, you agree that your contributions will be licensed under the same license as the project.

---

Thank you for contributing to GenPRES and helping improve medication safety and efficiency! 🏥💊
