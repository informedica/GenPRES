# Code health metrics

Each week, `metrics.py` checks whether GenPRES code health is improving or declining. It reads the history of
`origin/master` and merged pull requests, then reports on code complexity, change volume, defects, and evidence for
an IEC 62304 class C case.

The tool is in `tools` because it helps the GenPRES team but is not part of the application. The build, tests, and
server do not use it. It does not track who or what wrote each line, since commit trailers and author names are
unreliable and authorship does not determine code health.

## Running it

The tool needs Python 3 with no extra packages and `gh` signed in with read access to `informedica/GenPRES`. It
measures `origin/master` whichever branch is checked out, so fetch first and run it from the repository root:

```bash
git fetch origin master
python3 tools/metrics/metrics.py
```

The run writes three files to the git-ignored `tools/metrics/out/` directory. `report.html` is a standalone report
with inline charts that works offline in light or dark mode. `report.md` is a roughly 120-line summary for issues or
chat, and `metrics.json` contains the data used by both reports.

Four options control the data. `--ref` selects a branch or commit. Pinning a commit makes runs comparable while
master changes. `--weekly-since` and `--monthly-since` set the start of the weekly and monthly series. The weekly
date is moved back to Wednesday. `--offline` rebuilds the reports from cache without calling `gh`, so it needs one
online run first.

Weeks run from Wednesday 00:00 UTC to the following Wednesday, matching the usual report run day. `WEEK_START`
sets the start day. The weekly series begins on 29 July 2026 because earlier weeks had only two or three merges each.
The monthly series begins in January 2023.

## The cache

The first run fetches every merged PR since 2023, blames each fix commit, and reads the code at every week and month
end. Whole-tree blame for line survival makes this run slow. Results are cached in `out/cache/`, so later weekly runs
fetch only new data and take about a minute. Offline runs take about 16 seconds.

Each online run refreshes three kinds of data that can change: issues labelled bug, PRs from the current and previous
calendar months, and PRs whose required builds were still running when last checked.

Cache filenames include a version, such as `shape_v5.json`. If the code that builds a cache changes, raise its version
so old results are not reused. Blame caches also include a hash of the ignore lists. Changing `.git-blame-ignore-revs`
or `KNOWLEDGE_IGNORE` therefore triggers a fresh blame. MAINTAINING.md lists the current versions.

Nothing needs to be kept between machines, as a first run rebuilds the whole cache from git and GitHub. Each
measure then reaches back only as far as GitHub keeps its data. Check runs last about a year, so an older PR counts
as having no build, which the gating figures leave out rather than count as a failure. Build logs last about 90 days,
so an older failed build has an unknown cause. Coverage artifacts last 7 days, as the next section explains.

If git fails, the run stops and shows git's error. Failed `gh` calls are never cached as empty results. Online runs
warn when the branch's latest commit is more than two days old, usually because `git fetch` was not run.

## What it measures

The report uses plain language for code terms. A **merge** is a merged PR or direct push to master. A **complete
week** is one with seven days of follow-up.

### Defects

The main defect measure is the share of merges whose shipped code is changed by a fix within seven days, identified
through blame (the SZZ method). It is not a defect count, and it errs both ways. A counted pair need not be a defect,
because a fix can touch lines that were only moved or renamed, and a defect is missed when its fix is not titled as a
fix or only adds lines. A hand check found real defects in 35% of counted pairs, and a second sample read by a language
model found 22% (MAINTAINING.md gives both samples). Treat changes in the rate as a signal to check against the
underlying fixes.

The report separates the dosing libraries (GenORDER, GenSOLVER, GenFORM, and GenUNITS) from other code because
dosing code carries the clinical risk. It also shows fixes per 1,000 merged lines, which is not reduced by splitting
work into more merges, and the outcome of each PR's required builds. Test or check failures are distinguished from
pipeline failures using the failed job's log.

Problem reports are issues labelled bug, although most are work tickets closed within hours. Issues open for more
than 72 hours, or still open, count as likely reported problems (`classc.REPORT_HOURS`). The tool maps issues to
libraries using the closing PR, the title's scope, or the libraries named in it.

### Churn and stability

Line survival follows the shipped lines written in each month and reports how many are still there one, two and three
months later, with moved and copied lines followed by blame. A quiet month keeps its lines because nothing touched
them, so a month's 100% says little until later months have changed the code around it.

The rewrite rate is the share of merges that also delete or change an existing test line that does not reappear
elsewhere in the merge. A test changed together with its code no longer checks that code independently, although an
intended change of behaviour has to change its tests, so the trend matters more than any one week. The age of the
dosing code gives the share of its lines changed in the last 30 and 90 days.

### Structure and conformance

The shape of the code is read from the files at each week and month end: code and test lines, repeated six-line
blocks, file sizes, documentation, and counts of `match`, `failwith` and `mutable`. Hotspots are the ten dosing files
with the largest product of recent change and `match` lines. The ranking mostly names large, busy files and predicts
later fixes only weakly, so the table says where change meets branching, not where the next
fix will land.

Conformance counts how far the code and the pull requests are from the written rules in AGENTS.md, the coding
instructions and CONTRIBUTING.md, per 1,000 code lines. Each detector was checked by hand against a sample of its
hits, and the results are in the validation table of MAINTAINING.md. Rules that Fantomas, the dependency rule check
or the commit hook already enforce are not counted again.

### Units

Per library (a project under `src/`) and per module (a shipped `.fs` file), the report reads signature files, the
public surface and its documentation, coupling between projects and modules, the dependency rule's recorded
exceptions, nesting and branches per function, and the tests per library (`units.py`). These are read from the text
with no build, and none enters the verdict yet, because a call needs a history showing how much each figure moves when
nothing changes.

"Public functions named by no test" is a measure of direct naming, not of coverage, since a function tested through
its callers counts as unnamed. The two read far apart in the report, as the tests run most of the dosing code while
over half of GenORDER's public functions are named by no test.

### Coverage

Line and branch coverage come from the `coverage` job in `.github/workflows/build.yml`, which runs coverlet on every
build and uploads a Cobertura file (`coverage.py`). GitHub keeps that artifact for 7 days, so each online run reads
every master artifact that still exists and keeps the figures in its cache. The coverage history therefore starts 7
days before the first run on a machine, and a gap of more than a week between runs leaves a gap in it that cannot be
filled. Raising the job's `retention-days` to 90 would let any run see 13 weeks, which covers the 8-week coverage
table.

A line reported by several compiled classes counts once, and the sums per assembly match the job's own summary
exactly. Two runs of one commit differ by up to 2 points of branch coverage because the property tests draw random
inputs, so a smaller weekly change is noise. The branch figure also counts the branches F# compiles for matches and
closures, so it reads lower than the source suggests. Coverage shows that a line ran under a test, not that a test
checked what it did.

### Class C support

This section gathers the figures that bear on an IEC 62304 activity and says which way the evidence moves, without
claiming conformity. The clause references in it were recalled, not checked against the standard. It covers the SOUP
inventory from `paket.lock` and `package-lock.json`, the script references that pin no version, the problem reports,
whether merges were approved and built before they landed, and traceability identifiers such as REQ-12 in commits and
tests. No commit or test carries such an identifier yet, so the report counts it in order that a convention, once
adopted, shows.

Two review and gating rates matter here. Most recent merges landed before their required builds had all passed, which
an administrator can do past the branch protection, but almost every one of those PRs had all its required builds
green on some commit. The merges are early rather than unverified. The verdict counts the early merges, and the
class C row counts the merges whose push build on master failed or is missing, which is not part of the verdict.

## How the verdict works

The verdict compares the last four complete weeks with the weeks before them on each dimension and calls each measure
better, worse or no detectable change. Weeks are used rather than months because the work is uneven, and July and
August 2026 changed almost no shipped code. A dimension is better when a measure is better and none worse, and the
overall word is getting worse only when two or more dimensions are worse.

A rate, such as the 7-day fix rate, is pooled over the recent four weeks and compared with the 26 complete weeks
before them, using Newcombe's interval for the difference of two proportions. Merges cluster by day and by burst of
work, so the counts vary more than independent trials would (up to about five times as much). The test therefore
divides them by that measured dispersion and tests the eight rates together at a Bonferroni level, so that, when
nothing has changed, a false alarm from one of the eight rate calls comes in at most 5% of weeks. The level calls
below carry no such error rate, so the overall word does not either.

The price is sensitivity, and each rate's note states it. On 9 December 2026 the 7-day rate needed to fall below 12.4%
or rise above 33.3% from 22% to be called. A rate that is not called reads "no detectable change", which is not
evidence that it held still. The note also gives the trend over 26 weeks, the rate expected for the mix of merges, and
the same comparison against only the past weeks of similar volume, since the pace of merging roughly tripled in
September 2026.

A rate call that would not hold at the higher variation of busy weeks is shown but does not count toward the overall
word. The replays of the verdict over its history are in `validation/verdict/`, and MAINTAINING.md gives the
simulation results behind the rules.

A level, such as test lines per code line, is an exact count with no sampling error, so it is called when it moves by
a fixed policy step: 10% of its earlier value, one point for a share of 10% or more, and five points for line
retention. It must be past the step in two consecutive weeks, so that a
value touching the step once is not called. A share that falls only because the code grew is called on its count
instead, because a share drops by growth alone. Repeated code fell from 18.9% to 13.4% of the code while the repeated
lines barely changed.

Retention is compared by month, three months against the three before, and only when the older code changed enough
around those months for survival to mean something. Each chart of a rate draws its weekly values against limits set by
the week's own size, so a single unusual week stands out without being mistaken for the four-week verdict.

## What it does not measure

Time to merge, review comments and who wrote what are not measured. Three other checks are left out because they do
not fit a weekly run. The plausibility sweep of the dose rules needs a build, the mutation sample takes
about an hour, and classifying how each defect was found needs someone to read each fix.

## Keeping it right

A few changes in the repository need a matching change here, or the figures go wrong without an error.

When the CI build matrix changes, update `REQUIRED_BUILDS` in `collect.py` and move a build that leaves the matrix to
`RETIRED_BUILDS`. A stale list shows as PRs with no build or with a failure no log is left to classify. A new kind of
pipeline fault reads as a code failure until `CI_FAULT` matches its log, and GitHub keeps logs for about 90 days.

A formatting-only commit claims every line it rewrapped, which makes the code look young. Add it to
`.git-blame-ignore-revs`, and keep the checkout's copy equal to master's, as the blame reads the checked-out file. A
reformat missing from that file can go in `collect.KNOWLEDGE_IGNORE` instead, which is where the Fantomas commit
f5e863af1 is listed.

Libraries are matched by name ignoring case, and test projects by the name `Informedica.X.Tests`, so a library renamed
to a new name starts a new row and drops out of the dosing figures until `DOSING_SHORT` lists it. A lock file with an
unusual name counts as shipped code until `is_lock` recognises it.

The text scans assume Fantomas layout, with four-space indentation and arms at the level of their match. Scripts and
the lines of the client's JSX templates are left out for that reason.

Blame has two known biases that stay small. It can credit boilerplate lines of a new merge to an old copy of the same
text elsewhere, and a block copied into a second file counts for both copies while they exist. Both move survival by
tens of lines in 120,000, so read a cohort by its trend rather than by a single change of a few percent.

A first-parent walk shows the merge of another remote's branch as one landing and hides the PRs it brought in. Nine
such landings exist and only one falls in a window the verdict reads, where it moves the size rule by a tenth of a
point.

Problem-report figures for past months can change between runs, because a label, a close or a reopen can change at
any time. The rest of the report is all but fixed once its weeks are complete: a fix is dated by its author date, so
one that lands a few days after its seven days can still add to a closed week, which happened to 6 of 453 pairs.

The drawing lives in `render.py`, `render_units.py` and `fmt.py`, while `metrics.py` measures and decides the verdict.
The renderers recompute no verdict figure, though they total and pool a few figures for their summary lines.
MAINTAINING.md covers the code layout, the caches, the verdict defaults, the known limits and the validation figures,
so this file does not repeat them.
