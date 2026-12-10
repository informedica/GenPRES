# Maintaining tools/metrics

This file is for whoever changes the metrics tool. The README explains what the report measures and how to read it,
while this file covers how the code is laid out, the caches, the defaults behind the verdict, the known limits, the
evidence for each measure and the approaches already tried and dropped.

## Layout

`metrics.py` is the entry point. It collects the data, works out every period and the verdict, and writes the three
output files. It calls four modules for data:

- `collect.py` reads git and gh: the landings, the merged PRs and their builds, the fix blame, the code shape and the
  survival blame, each cached by commit
- `units.py` reads the libraries and modules from the source text with no build
- `classc.py` fetches the issues labelled bug and maps them to libraries
- `coverage.py` reads the Cobertura artifacts of the CI coverage job

`render.py` draws the HTML and Markdown reports, with the units and class C sections in `render_units.py` and the
shared formatting in `fmt.py`. A change to what is measured belongs in `metrics.py` or a collector, and a change to
how it looks belongs in a renderer. The line is not clean in either direction. `render_units.py` totals the dosing
libraries and pools their coverage for its summary lines, and `render.py` holds its own display thresholds
(`NEAR_CALL`, `PACE_STEP` and a copy of `SMALL_N`, which must match the one in `metrics.py`). `metrics.py` in turn
builds the English notes and imports a few text helpers from `render.py`.

The calculations are functions of their arguments that return new values and change nothing they are given. `main`
collects the data, builds each period and the result in one pass, and writes the files, so the order of `main` is the
order of dependence. The verdict reads two frozen records rather than module state: `Rules` holds its policy choices,
with the report's own in `DEFAULT_RULES`, and `Context` holds the closed weeks, the open weeks, the weeks at the other
week starts and the rules. The reads of git and gh happen in the collectors (`collect.py`, `units.py`, `classc.py` and
`coverage.py`), behind caches. Some calculations in `metrics.py` still call git or a cached collector directly: the
age, the hotspots and their check, the survival and the verdict's test-line count, which reaches the shape cache.

The code uses the standard library only, so it runs on Python 3 with `gh` signed in. Keep it that way, as the tool
should run from a plain checkout with nothing to install.

## Caches

Everything fetched or computed per commit is cached as JSON in `out/cache/` and never changes once written. Each file
carries its version in its name, and the version constant lives beside the code that fills it. The other caches hold
data that can change and are refreshed as the README describes: the merged PRs (the current and previous months are
fetched again), the PR details of PRs whose builds were pending, the build failures (an entry written while a
build was still running is dropped and read again) and the issues labelled bug (rewritten on every online run):

| Cache | Constant | Current |
| ----- | -------- | ------- |
| Fix blame | `collect.FIX_BLAME_VERSION` | v4 |
| Code shape and conformance | `collect.SHAPE_VERSION` | v5 |
| Survival blame | `collect.SURVIVAL_VERSION` | v2 |
| Dosing-code age blame | `collect.KNOWLEDGE_VERSION` | v1 |
| Test diffs | `collect.TEST_DIFF_VERSION` | v1 |
| Dosing diffs | `collect.DOSING_DIFF_VERSION` | v1 |
| PR detail | `collect.DETAIL_VERSION` | v2 |
| Units | `units.UNITS_VERSION` | v2 |
| Coverage | `coverage.COVERAGE_VERSION` | v1 |

A change to the code that fills a cache needs its version raised, or the old figures stay. The three blame caches also
carry a hash of the blame ignore lists in their names, so adding a commit to `.git-blame-ignore-revs` or
`collect.KNOWLEDGE_IGNORE` blames everything again, which takes about six minutes.

The cache lives only on the machine that ran the tool, and a first run rebuilds it, so the tool needs nothing kept
between machines. What GitHub has dropped is lost to a new cache: check runs after about a year, build logs after about
90 days and coverage artifacts after 7 days. The README says how each measure reads such a gap. A change to
`coverage.parse` or a raised `COVERAGE_VERSION` applies only to artifacts GitHub still holds.

An offline run takes about 16 seconds from a full cache, and a weekly online run about a minute. A change of the week
start takes about three minutes and a units version change about 75 seconds, because each recomputes from the source.

## Verdict defaults

The verdict rests on a few choices that are policy rather than measurement. The seven below are fields of the `Rules`
record in `metrics.py`, which `validation/verdict/replay.py` can vary. The statistical settings (`ALPHA`, `RATE_TESTS`,
`BASELINE_WEEKS`, `VERDICT_WEEKS`, `SMALL_N` and the other module constants) also move calls but are not in `Rules`,
so judging a change to one of them means moving it into `Rules` first. Changing one moves calls, so replay the
history with `validation/verdict/replay.py` first.

A rate call that fails the busy-week check is shown but not counted toward the overall word (`busy_fail_counts`
false), because the headline should not rest on a call its own check doubts. Replayed over the 172 weekly positions
from August 2023 to November 2026, counting those calls would say "getting worse" at 10 positions rather than 6.

A level is called only when it is past its step in two consecutive weeks (`level_persist`), which cut the
one-week episodes from 7 to 3 at the price of a week's delay. Levels move at a fixed step (`level_step` 10%,
`repeat_step` one point) because they have no sampling error to set a step from.

A share where smaller is better is called on its count when its total grew more than 20% (`diluted_uses_count`,
`dilution_growth`), because a share falls with growth alone. When the count rose but the added items are better than
the old ones, the call is no change. The share of modules using the most-used module is exempt, as file splits raise
the module count by themselves.

The trend of a share above 95% or below 5% is not read (`trend_ceiling`), since near either end a few points are a
large change in odds. The eight rates are tested together at a Bonferroni level (`ALPHA`, `RATE_TESTS`), and the 80%
power points in each note (`POWER`) were checked by simulation to be called 77% to 91% of the time.

The dispersion that drives a rate call is the all-weeks estimate averaged over the seven possible week start days,
because one start day alone gave estimates from 1.12 to 1.86 for the same rate. The busy-week estimate is a check
only, as replaying it as the driver only removed calls that already failed the check.

Context figures enter no call: the weeks of similar volume (`COMPARABLE_BAND`, `COMPARABLE_LOOKBACK`,
`COMPARABLE_MIN_WEEKS`), the chart limits (`CHART_SIGMA`, `CHART_MIN_EVENTS`), the habit of merging before the builds
passed (`HABIT_SHARE`), and likely reported problems (`classc.REPORT_HOURS`). The commit-lint check counts as a
required build in the gating rate only (`collect.LINT_CHECK`), because its runs are restarted on every push and its
latest run says little about the code.

## Known limits and open work

The 7-day fix rate overstates defects, but by how much is not settled. A hand-checked sample found 35% of counted
pairs to be real defects, and a second sample read by a language model found 22%. A reader who knows the dosing code
could settle the figure, which matters for how a class C case may use the rate. A new sample would draw fix pairs
from `out/cache/` (the fix blame), stratified by whether the landing touched a dosing library. Weight the strata
before quoting the figure more precisely than about a fifth to a third.

Several scanner faults are known and small. Auto-open names are matched as bare words, and at least 9 of 128 such
module edges are cases of a `RequireQualifiedAccess` union, which skipping those unions in `units.resolve` would fix.
In a test file that opens a module, a local value with the name of a public function counts as naming it, which can
affect at most 110 functions.

`collect.CI_FAULT` misses `exit code: 137` and treats any F# script error as NU1101, and `failed_job` reads the log of
a run's latest attempt rather than the one asked for. A fix applies to new failures only, as old logs have expired,
so the `build_failures.json` cache must keep its old entries when it is versioned.

Two dosing bug issues, #1287 and #1302, map to no library. A fix was blamed on two merges that changed only SQL files
(#805 and #820), possibly stacked branches whose commits belong to the later merge, and this has not been
investigated.

Coverage history only grows while the tool runs at least once a week on the same machine, because the coverage
artifact lasts 7 days. Raising `retention-days` of that artifact in `.github/workflows/build.yml` to 90 would let any
run, on any machine, see 13 weeks, more than the 8 the coverage table shows.

Some ideas were proposed and not built. An identifier convention for requirements and risk controls in commits and
tests would close the traceability gap, and the report already counts such identifiers. Signature files, once they
exist, would let units be read from the interface the compiler checks. A known-vulnerability scan of the pinned
packages, an occasional mutation sample per dosing library and a severity label on bug issues would each add to the
class C evidence.

## Validation scripts

`validation/` keeps only the scripts still needed to change the tool safely. The figures in the table below were
measured by earlier studies whose scripts were retired once their results were in, so a figure without a script
here is a recorded result rather than something to rerun.

`validation/verdict/` replays the verdict over its history, which is the check to run before changing a verdict
default, once an online run of the tool has filled the cache. Run `series.py` first, as it builds the weekly series at
`origin/master` that `replay.py` reads (about 5 minutes the first time, seconds after). `replay.py` then counts the
overall word at every week since 2023 under the current rules and under each variant listed in its `VARIANTS`, so a
proposed default is judged by adding a variant, a `Rules` record made from `DEFAULT_RULES` with `dataclasses.replace`.
Each script finds the tool from its own path, so run it from its own folder with `python3 -I`.

## Validation figures

| Proxy or detector | Sample | Result |
| ----------------- | ------ | ------ |
| 7-day fix pairs that are real defects, hand checked | 20 | 7 real (35%, 95% 18 to 57%), 9 wrong landing, 2 not defects, 2 unclear |
| Same, second sample, judged by a language model | 40, from 15 Sep 2026 | 9 real (22%, 95% 12 to 38%), fix-level bootstrap 10 to 39% |
| Commits with a fix-like word not labelled fix | 20 | 0 clean repairs, 3 mixed |
| Conformance detectors, sample of hits per detector | 2 to 25 each | sprintf 12/12, interpolation 12/12, interface 2/2, lambda 2/2, undocumented 25/25, IO 8 of 11, scripts 3 of 4, PR size 12/12, no issue 13 of 15 |
| Function splitter | 24 + 21 blind + 8 long | 22/24 (fixed since), 21/21 blind, 8/8 long |
| Structural nesting | 27 design + 21 blind | 26/27, 21/21 blind; indentation proxy 13/21, dropped |
| Branches per function | 27 + 21 blind | 26/27 (fixed since), 21/21 blind |
| Second reader, same functions | 43 | nesting 38/43 (kappa 0.83), branches 42/43 (kappa 0.97) |
| Module dependencies | 1,669 matches, 3 files by hand | 0.6% impossible by compile order, 19 of 21 right |
| Named by no test | 20 named + 20 unnamed | 20/20 named right, 0/20 unnamed wrong (95% 0 to 16%) |
| Bug issue mapping by text alone | 5 | right library 5/5, an extra library in 4/5 |
| Bug issue mapping, second reviewer | 14 | 9 right, 4 right plus extras, 1 wrong |
| Mutation sample, two GenORDER files | 56 mutants | 5 killed |
| Coverage per assembly against the CI summary | 16 assemblies | 16/16 equal; two runs of one commit within 2 points of branches |
| Hotspot ranking as a predictor of later fixes | 47 files | rho 0.24 (95% -0.05 to 0.52), size alone 0.51 |
| Change measures against size as a merge risk score | 1,574 merges | AUC 0.649 against 0.660 for size alone |
| Rate rule, simulated | 2,000 null and 3,000 shifted series | 0.34 false alarms a year for the 7-day rate, a 10-point rise called within 8 weeks in 33% |
| Power points in the notes, simulated | 95 cases | called 80.9% on average, 77% to 91% in every case |
| Level persistence | 175 weekly positions | one-week episodes 7 to 3 |
| Overall verdict, old and new rules | 172 weekly positions | getting worse 13 to 6 positions |
| Newcombe interval | published example | reproduced |

## Tried and dropped

- An adaptive step per level from the history's four-week changes, because file splits inflate the plain deviation
  until nothing fires and the robust deviation falls below the fixed step for every level
- A test with the week as the unit, because four weeks give 3 degrees of freedom and could call nothing short of a
  collapse
- Non-overlap of two intervals as a test, because it is not a test of a difference and gave about 10% false alarms
- The busy-week dispersion as the driver of the call, because it rests on 5 to 10 degrees of freedom and was tuned
  and judged on the same positions
- CUSUM and EWMA charts, which gave no more power at equal false alarms and are harder to read
- An 8-week recent window, which gains a little power at 8 to 12 weeks but halves the calls within 4 weeks
- Indentation depth as nesting, because Fantomas indents records, lists and pipelines and the proxy was off by up to
  four levels
- Hotspots by density or by branches per function, which depend less on size but predict later fixes worse
- Not following copies in blame, because every file split would then count as the death of its lines
- Mapping issues by their text first, because the text names libraries in passing
- Filtering bot PRs, because the tool never reads authorship and filtering by account would read it
