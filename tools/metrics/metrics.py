"""Weekly and monthly metrics of what is happening to the GenPRES code: how much of it changes, how often a change
needs a fix soon after it lands or fails its build on a test, how long the lines written in a month survive, how often
a change to the code also rewrites the tests that check it, and the shape of the code at the end of each period. A
verdict at the top compares the last four closed weeks with earlier weeks on each of these. Below it, the units
(per library and per module: signature files, public surface, coupling, ring allowances, nesting, branches, tests)
and the class C figures (SOUP, problem reports, traceability identifiers), which show trends and enter no verdict.

Run from anywhere in the repository, after a git fetch:

    python3 tools/metrics/metrics.py                      # weeks since 2026-08-03, months since 2023-01
    python3 tools/metrics/metrics.py --offline            # recompute from the cache, without gh
    python3 tools/metrics/metrics.py --ref master --weekly-since 2026-01-05

Writes out/metrics.json, out/report.md (a short digest) and out/report.html (the charts) next to this script. Every
period is recomputed on every run: what a past period shows only changes while its follow-up window is still open,
and the report marks those periods.

The report says nothing about who or what wrote a line. Commit trailers and author names do not tell reliably, and
whether the code is getting better or worse does not depend on it.
"""

import argparse
import collections
import datetime as dt
from dataclasses import dataclass
import functools
import math
import os
import random
import re
import statistics
import sys

from collect import (
    DOSING_SHORT,
    LINT_CHECK,
    OUT,
    GhError,
    GitError,
    build_state,
    collect,
    dosing_names,
    file_measures,
    final_runs,
    git,
    is_green,
    is_pending,
    is_shipped,
    latest_runs,
    library,
    shapes,
    snapshots,
    survival_snapshots,
    utc,
    write_json,
    write_text,
)
from fmt import CALL_TEXT
from render import day, detectable_sides, digest, last_day, names_text, page
import classc
import coverage
import units

UTC = dt.timezone.utc
FOLLOW_UP = dt.timedelta(days=7)
FOLLOW_UP_HOURS = FOLLOW_UP.total_seconds() / 3600
STALE_BRANCH = dt.timedelta(days=2)  # an online run warns when the branch's last commit is older than this
PLANS = "docs/implementation-plans/"
PR_LIMIT = 200  # changed shipped lines a pull request may have, CONTRIBUTING.md
AUTOMATED_BRANCHES = ("/release/", "/dependabot/")
ISSUE_REF = re.compile(r"#(\d+)|/(\d+)-")  # an issue named as #123, or as the number of a branch or plan file
YOUNG = (30, 90)  # ages in days at which current code counts as young
SURVIVAL_MONTHS = 24  # cohort months in the survival table; each needs one blame of the whole tree, cached
SURVIVAL_LATER = 3  # months after its own month-end a cohort is followed
HOTSPOT_DAYS = 90  # the churn window of the hotspot table
HOTSPOTS = 10
HOTSPOT_CHECK = (12, 0.20)  # month ends the hotspot ranking is checked at, and the share of dosing code reviewed
SMALL_N = 15  # below this many landings or PRs a rate is too noisy to read on its own; render uses the same value
VERDICT_WEEKS = 4  # closed weeks in each of the two windows the verdict compares
# survival is measured per month, so the churn call compares cohort months instead of weeks
VERDICT_MONTHS = 3
MIN_COHORT = 2000  # lines present at month end a survival window needs before its retention is compared
# lines the code older than a window's cohorts must lose in the months after them before its retention is compared:
# a month that changes little leaves every cohort near 100% whatever its quality
MIN_OLDER_LOSS = 1000
RETENTION_STEP = 0.05  # change in retention, the share of month-end lines still present a month later, that counts
UNCLASSIFIED_MAX = 0.10  # a window with more unclassified build failures than this share of PRs is not compared
# the rate measures that enter the verdict (fixed within 7 days, build failed on a test or check, rewriting tests,
# dosing landings fixed within 7 days, pull requests over the size limit, pull requests naming no issue, merged
# without another account's approval, merged before the required builds passed) are tested together: each
# difference interval is at the Bonferroni level, so when nothing has changed the RATE_TESTS calls together raise a
# false alarm in at most ALPHA of weeks
ALPHA = 0.05
RATE_TESTS = 8
Z_CALL = statistics.NormalDist().inv_cdf(1 - ALPHA / (2 * RATE_TESTS))
TREND_WEEKS = 26  # closed weeks in the trend shown beside each rate
# closed weeks before the recent window that a rate is compared with: a longer baseline than the four adjacent weeks
# doubles the power to call a 10-point move at the same false-alarm rate, in a simulation
BASELINE_WEEKS = 26
# weeks run Wednesday to Wednesday, the day the report is run, so the last full week ends on the day of the run
WEEK_START = 2  # Monday is 0
SIZE_BANDS = (50, 200, 1000)  # upper edges, in changed shipped lines, of the merge sizes the expected fixes use
# a past week whose merges to shipped code are within this factor of the recent window's weekly mean, above or below, is
# a week of similar volume. The pace of merging roughly tripled from September, so the 26 baseline weeks mix two paces
COMPARABLE_BAND = 2.0
COMPARABLE_LOOKBACK = 2 * BASELINE_WEEKS  # weeks before the recent window the weeks of similar volume are looked for in
COMPARABLE_MIN_WEEKS = VERDICT_WEEKS  # fewer weeks of similar volume than this are not compared with
CHART_MIN_EVENTS = (
    5  # a week with fewer expected events (or non-events) than this gets no limits: the normal limits fail
)
CHART_SIGMA = 3.0  # half-width, in standard deviations of one week, of the limits of a weekly rate chart
HABIT_SHARE = 0.5  # a week at or above this share of merges before the required builds passed belongs to the habit


# periods


@dataclass(frozen=True)
class Rules:
    """The policy choices of the verdict, which are judgement rather than measurement. DEFAULT_RULES holds the report's
    choices. validation/verdict/replay.py judges a change by replaying the verdict with a variant made by
    dataclasses.replace."""

    # relative change in a level (test lines per code line, file size) that counts as a change
    level_step: float = 0.10
    # a level is called only when the level at the end of the week before the last is past the step too, against the
    # same earlier end. A level has no chance variation, so it has no error rate to control, but a value that sits on
    # the step flickered from one week to the next (replay.py, variant no level persistence)
    level_persist: bool = True
    # change in the repeated-code share that counts as a change
    repeat_step: float = 0.01
    # whether a rate call that fails the busy-week check counts toward the overall rule. It is shown either way. Left
    # out by default because the check says the call rests on the weeks being no more variable than their quiet average
    busy_fail_counts: bool = False
    # a rate whose share in the last VERDICT_WEEKS weeks of the trend is above this, or below one minus it, has its
    # trend marked as not read: near 0 or 100% a few points are a large change in odds (approval, 94% to 98%, gave
    # odds 2.37)
    trend_ceiling: float = 0.95
    # a share whose denominator (the code, the functions, the declarations) grew by more than this fraction over the
    # span it is compared across falls or rises partly by the growth alone: a share of repeated lines fell from 18.9%
    # to 13.4% while the repeated lines went from 10,818 to 10,728 and the code from 57,214 to 80,069 lines. Such a
    # share where smaller is better is then called on its count when diluted_uses_count is set, and a share that fell
    # while the count did not is flagged
    dilution_growth: float = 0.20
    diluted_uses_count: bool = True


DEFAULT_RULES = Rules()


@dataclass(frozen=True)
class Context:
    """What the rate calls read beside the two windows. closed holds the complete weeks of the whole series, from which
    the dispersion and the trend are estimated. open holds the weeks after the last complete one, whose rates need no
    follow-up for some measures. aligned holds the complete weeks at the six other week starts: the variation estimate
    is the mean over all seven, because on the same data the estimate for one start day ranges widely (the 7-day fix
    rate from 1.12 with Wednesday weeks to 1.86 with Sunday weeks) while the work itself is the same."""

    closed: list
    open: list
    aligned: list
    rules: Rules = DEFAULT_RULES


def weeks(since, until, start_day=None):
    day = WEEK_START if start_day is None else start_day
    start = since - dt.timedelta(days=(since.weekday() - day) % 7)
    while start + dt.timedelta(days=7) <= until:
        yield f"{start:%Y-%m-%d}", start, start + dt.timedelta(days=7)
        start += dt.timedelta(days=7)


def months(since, until):
    # a month starts at midnight whatever the time of day of since, so a month end does not drift with the run
    start = since.replace(day=1, hour=0, minute=0, second=0, microsecond=0)
    while True:
        end = (start + dt.timedelta(days=32)).replace(day=1)
        if end > until:
            return
        yield f"{start:%Y-%m}", start, end
        start = end


def within(lo, hi):
    return lambda t: lo <= t < hi


# classification


@functools.cache
def kind(f):
    if is_shipped(f):
        return "src"
    if f.startswith("tests/"):
        return "tests"
    if f.endswith(".fsx"):
        return "fsx"
    if f.startswith(PLANS):
        return "plans"
    if f.startswith("docs/") or f.endswith(".md"):
        return "docs"
    return "other"


def lines(files):
    out = collections.Counter()
    for f, n in files.items():
        out[kind(f)] += n
        out["all"] += n
        if is_dosing(f):
            out["dosing"] += n
    return out


@functools.cache
def is_dosing(f):
    """Shipped src of a dosing library. The match ignores case, because the libraries were renamed from GenOrder,
    GenSolver, GenForm and GenUnits to the upper-case names in late 2025."""
    return is_shipped(f) and bool(dosing_names(f))


# build outcome


def final_build(pr, detail, failures):
    """How the required builds on a PR's head commit ended, whenever they ran: green, failed_check (a test or a
    project check failed), failed_ci (only the pipeline failed: a killed runner, NuGet tooling, a cancellation),
    unclassified (no log left to tell by), pending (a required build was still running when the PR was read, so
    the outcome is not known), or none (no build ran at all)."""
    if not any(final_runs(detail).values()):
        return "none"
    if is_green(detail):
        return "green"
    if is_pending(detail):
        return "pending"
    return {"check": "failed_check", "ci": "failed_ci"}.get(failures.get(pr["number"], {}).get("cause"), "unclassified")


# follow-up fixes


def blamed_landings(data, h):
    """The landings of the commits blame finds behind the shipped lines fix commit h changes."""
    return {data["owner"][c] for c in data["fix_blame"][h]["intro"] if c in data["owner"]}


def fix_lags(data, h, when, landed):
    """The landings other than its own that fix commit h changes shipped lines of, with the hours from each landing to
    the fix; a landing the fix came before is left out."""
    hit = blamed_landings(data, h) - {data["owner"].get(h)}
    return [(landing, hours) for landing in hit if (hours := (when[h] - landed[landing]).total_seconds() / 3600) >= 0]


def follow_ups(data):
    """For every landing, the hours after it landed at which a fix outside it changed shipped lines it introduced."""
    landed = {landing["hash"]: utc(landing["landed"]) for landing in data["landings"]}
    when = {c["hash"]: utc(c["date"]) for c in data["commits"]}
    out = collections.defaultdict(list)
    for h in data["fix_blame"]:
        for landing, hours in fix_lags(data, h, when, landed):
            out[landing].append(hours)
    return out


def fix_target(data, h):
    """What a fix commit repairs, by the landings of the commits blame finds behind the lines it changes: an earlier
    landing (the follow-ups), only its own landing (a fix-up made on the PR's branch before it merged), or nothing
    blame can trace (the fix only adds lines, or changes no shipped .fs line)."""
    own = data["owner"].get(h)
    hit = blamed_landings(data, h)
    return "earlier" if hit - {own} else "own" if own in hit else "untraced"


def baseline(history, recent):
    """The BASELINE_WEEKS weeks of history that start before the recent window, which a rate is compared with."""
    return [p for p in history if p["start"] < recent[0]["start"]][-BASELINE_WEEKS:]


def wilson_exact(k, n, z=1.96):
    """The Wilson score interval, unrounded, for computations built on it."""
    p = k / n
    den = 1 + z * z / n
    c = (p + z * z / (2 * n)) / den
    h = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / den
    return max(0, c - h), min(1, c + h)


def wilson(k, n, z=1.96):
    """The Wilson score interval rounded to three places, for display."""
    if n == 0:
        return None, None
    lo, hi = wilson_exact(k, n, z)
    return round(lo, 3), round(hi, 3)


def fixed_in_7d(h, lag):
    """Whether a fix from another landing reached landing h within seven days."""
    return any(x <= FOLLOW_UP_HOURS for x in lag.get(h, []))


def follow_up(landings, lag, complete, fs=()):
    """How many of the landings a fix from another landing reached within an hour, a day and seven days. fs holds the
    landings that change a shipped .fs file: blame reaches only .fs lines, so a landing that changes only .fsproj,
    .props, .sql, .json or .sass files cannot be reached by any fix. The rate over the landings in fs is given beside
    the rate over all of them."""
    n = len(landings)
    k1 = sum(any(x <= 1 for x in lag.get(h, [])) for h in landings)
    k24 = sum(any(x <= 24 for x in lag.get(h, [])) for h in landings)
    k7 = sum(fixed_in_7d(h, lag) for h in landings)
    reach = [h for h in landings if h in fs]
    kr = sum(fixed_in_7d(h, lag) for h in reach)
    return {
        "landings_changing_src": n,
        "complete": complete,
        "fixed_within_1h": k1,
        "fixed_within_24h": k24,
        "fixed_within_7d": k7,
        "rate_7d": round(k7 / n, 3) if n else None,
        "rate_7d_ci": wilson(k7, n),
        "rate_after_24h": round((k7 - k24) / n, 3) if n else None,
        "landings_changing_fs": len(reach),
        "fixed_within_7d_fs": kr,
        "rate_7d_fs": round(kr / len(reach), 3) if reach else None,
        "rate_7d_fs_ci": wilson(kr, len(reach)),
    }


# tests changed with the code


def by_size(landings, size, lag):
    """Merges and those a fix reached within seven days, per size band: [merges, fixed] keyed by the band's index in
    SIZE_BANDS, the last index for merges larger than every edge."""
    out = {}
    for h in landings:
        band = str(next((i for i, e in enumerate(SIZE_BANDS) if size[h] <= e), len(SIZE_BANDS)))
        cell = out.setdefault(band, [0, 0])
        cell[0] += 1
        cell[1] += fixed_in_7d(h, lag)
    return out


def pool_cells(cells):
    """The [merges, fixed] cells of several periods summed per key."""
    out = collections.defaultdict(lambda: [0, 0])
    for c in cells:
        for key, (m, k) in c.items():
            out[key][0] += m
            out[key][1] += k
    return out


def dosing_libraries(files):
    """The short names of the dosing libraries whose shipped files a merge changes, matched as is_dosing matches."""
    return sorted({d for f in files if is_dosing(f) for d in dosing_names(f)})


def by_library(landings, lag):
    """Dosing merges and those a fix reached within seven days, per library: [merges, fixed] keyed by the library's
    short name, or "several" for a merge that changes more than one dosing library."""
    out = {}
    for landing in landings:
        libs = dosing_libraries(landing["files"])
        cell = out.setdefault(libs[0] if len(libs) == 1 else "several", [0, 0])
        cell[0] += 1
        cell[1] += fixed_in_7d(landing["hash"], lag)
    return out


def by_library_size(landings, size, lag):
    """The dosing merges of each library, keyed as by_library, split by size band as by_size does."""
    groups = collections.defaultdict(list)
    for landing in landings:
        libs = dosing_libraries(landing["files"])
        groups[libs[0] if len(libs) == 1 else "several"].append(landing["hash"])
    return {k: by_size(hs, size, lag) for k, hs in groups.items()}


def library_split(recent, base):
    """The note text that splits the dosing 7-day rate by library, the recent periods against the base periods; it is
    context and enters no call. Empty when the periods carry no split."""

    def total(ps):
        return pool_cells(p["divergence"]["follow_up_by_area"]["dosing"].get("by_library") or {} for p in ps)

    r, b = total(recent), total(base)
    # the base rate of all dosing merges per size band, so a library's expected fixes allow for the size of its merges
    pool = pool_cells(p["divergence"]["follow_up_by_area"]["dosing"]["by_size"] for p in base)

    def expected(lib):
        if not all("by_library_size" in p["divergence"]["follow_up_by_area"]["dosing"] for p in recent):
            return None
        sized = [p["divergence"]["follow_up_by_area"]["dosing"]["by_library_size"].get(lib, {}) for p in recent]
        return sum(m * pool[band][1] / pool[band][0] for c in sized for band, (m, _) in c.items() if pool[band][0])

    def cell(c, e=None):
        if not c[0]:
            return "none"
        return (
            f"{c[1]} of {c[0]} ({100 * c[1] / c[0]:.0f}%"
            + (f", {e:.0f} expected for their size" if e is not None else "")
            + ")"
        )

    parts = [
        f"{'several libraries' if k == 'several' else k} {cell(r[k], expected(k))} against {cell(b.get(k, [0, 0]))}"
        for k in sorted(r, key=lambda k: (k == "several", -r[k][0]))
    ]
    return f"by library, for context: {', '.join(parts)}" if parts else ""


def expected_fixes(recent, base, areas):
    """The merges of the recent periods a fix would have reached within seven days had each needed one at the rate of
    the base periods' merges of the same area and size band (indirect standardisation). A band with no base merges
    takes its area's base rate. None when the base has no merges in an area the recent periods have."""

    def cells(ps, a):
        return [p["divergence"]["follow_up_by_area"][a]["by_size"] for p in ps]

    total = n = 0
    for a in areas:
        pool = pool_cells(cells(base, a))
        bm, bk = sum(v[0] for v in pool.values()), sum(v[1] for v in pool.values())
        for c in cells(recent, a):
            for b, (m, _) in c.items():
                if pool[b][0]:
                    total += m * pool[b][1] / pool[b][0]
                elif bm:
                    total += m * bk / bm
                else:
                    return None
                n += m
    return {"expected": round(total, 1), "n": n, "rate": round(total / n, 3) if n else None}


def test_rewrites(src_landings, all_landings, diffs):
    """How many of the landings that change shipped src also rewrite existing test lines, rather than only adding
    tests or moving them, and how many landings of any kind rewrite lines of a golden file."""
    d = [diffs.get(h, {}) for h in src_landings]
    n, k = len(d), sum(x.get("rewritten", 0) > 0 for x in d)
    return {
        "landings_changing_src": n,
        "rewrite_tests": k,
        "rate": round(k / n, 3) if n else None,
        "rate_ci": wilson(k, n),
        "rewritten_lines": sum(x.get("rewritten", 0) for x in d),
        "moved_lines": sum(x.get("moved", 0) for x in d),
        "rewrite_golden": sum(diffs.get(h, {}).get("golden", 0) > 0 for h in all_landings),
    }


def dosing_rewrites(landings, diffs):
    """Of the landings that change a dosing library, how many rewrite existing dosing code (a deleted line that does
    not reappear in the landing), and how many of those also rewrite existing lines of the dosing libraries' own tests.
    A rewrite whose tests stay as they were is checked by tests written before it; in one that rewrites both, some
    tests changed with the code, and the count does not show whether other, unchanged tests still check it."""
    d = [diffs.get(h, {}) for h in landings]
    code = [x for x in d if x.get("src", {}).get("rewritten", 0) > 0]
    both = [x for x in code if x.get("tests", {}).get("rewritten", 0) > 0]
    return {
        "landings": len(d),
        "rewrite_code": len(code),
        "rewrite_code_and_tests": len(both),
        "rewritten_code_lines": sum(x["src"]["rewritten"] for x in code),
        "rewritten_test_lines": sum(x["tests"]["rewritten"] for x in both),
    }


# the age of the dosing code


def commit_dates(data, hashes):
    """The author date of each commit, from the history already read, and from git for the few blame names that are
    not in it, such as a merge that resolved a conflict."""
    dates = {c["hash"]: utc(c["date"]) for c in data["commits"]}
    missing = [h for h in hashes if h not in dates]
    for line in git("show", "-s", "--format=%H%x1f%aI", *missing).splitlines() if missing else []:
        h, date = line.split("\x1f")
        dates[h] = utc(date)
    return dates


def age(data, blame, at):
    """How many lines each dosing library has at one moment, and how many of them were last changed fewer than 30 and
    fewer than 90 days before it, per library and in total."""
    dates = commit_dates(data, {c for per_file in blame.values() for c in per_file})
    out = collections.defaultdict(collections.Counter)
    for f, per_commit in blame.items():
        for c, n in per_commit.items():
            days = (at - dates[c]).days
            for key in (library(f), "all"):
                out[key]["lines"] += n
                for d in YOUNG:
                    out[key][f"young_{d}"] += n if days < d else 0
    return {key: dict(k) for key, k in out.items()}


def snapshot_sha(data, hi):
    """The last landing before a moment: the state of the branch at the end of a period."""
    before = [landing for landing in data["landings"] if utc(landing["landed"]) < hi]
    return max(before, key=lambda landing: utc(landing["landed"]))["hash"] if before else None


def test_lines_at(data, hi):
    """The test lines at the last landing before a moment, from the cached shape of that commit (worked out once if it
    is new), or None when nothing had landed."""
    sha = snapshot_sha(data, hi)
    return shapes([sha], report=False)[sha]["test_lines"] if sha else None


# line survival


def survival(data, month_ends, last_sha, last_month):
    """For each cohort month, the shipped .fs lines written in it (added by its commits, by author date) and how many of
    them are still present at the end of that month, one to SURVIVAL_LATER months later, and at the branch's last
    landing. A line is present when blame at the snapshot names a commit of the cohort month as the last to change it,
    with moved and copied lines followed, so a line that only moved in a file split stays with its cohort. For each
    cohort with a snapshot a month later, older holds the lines of all earlier months present at the cohort's month
    end and a month later, which says how much the following month changed the rest of the code. The cohort of the
    current, partial month is included and marked."""
    keys = [k for k in month_ends if month_ends[k]][-SURVIVAL_MONTHS:]
    cohorts = keys + ([last_month] if last_month not in keys else [])
    blames = survival_snapshots([month_ends[k] for k in keys] + [last_sha])
    dates = commit_dates(data, {c for b in blames.values() for c in b})
    by_month = {s: collections.Counter() for s in blames}
    for s, b in blames.items():
        for c, n in b.items():
            by_month[s][f"{dates[c]:%Y-%m}"] += n
    out = {}
    for i, m in enumerate(cohorts):
        at = {}
        for later in range(SURVIVAL_LATER + 1):
            j = i + later
            if j < len(keys):
                at[str(later)] = by_month[month_ends[keys[j]]][m]
        older = {}
        if i + 1 < len(keys):
            end, after = by_month[month_ends[keys[i]]], by_month[month_ends[keys[i + 1]]]
            older = {"at_end": sum(n for c, n in end.items() if c < m), "later": sum(after[c] for c in end if c < m)}
        out[m] = {
            "written": data["written"].get(m, 0),
            "at": at,
            "now": by_month[last_sha][m],
            "partial": m not in keys,
            "older": older,
        }
    return {
        "cohorts": out,
        "snapshots": {k: month_ends[k] for k in keys},
        "now": last_sha,
        "now_lines": sum(blames[last_sha].values()),
    }


# hotspots


def dosing_churn(data, lo, hi=None):
    """The lines changed per dosing-library file by the landings from lo, up to hi when given."""
    churn = collections.Counter()
    for landing in data["landings"]:
        if lo <= utc(landing["landed"]) and (hi is None or utc(landing["landed"]) < hi):
            for f, n in landing["files"].items():
                if library(f):
                    churn[f] += n
    return churn


def hotspots(data, sha, last_commit):
    """The dosing-library files where the lines changed in the last HOTSPOT_DAYS days meet branching: churn times the
    number of lines using match, for the files present at the branch's last landing."""
    churn = dosing_churn(data, last_commit - dt.timedelta(days=HOTSPOT_DAYS))
    present = [f for f in git("ls-tree", "-r", "--name-only", sha, "src/").splitlines() if library(f)]
    measures = file_measures(sha, present)
    rows = [
        dict(file=f, library=library(f), churn=churn[f], score=churn[f] * measures[f]["match"], **measures[f])
        for f in present
        if churn[f]
    ]
    rows.sort(key=lambda r: (-r["score"], -r["churn"], r["file"]))
    return {"days": HOTSPOT_DAYS, "files_changed": len(rows), "top": rows[:HOTSPOTS]}


def ranked(files, score):
    """The files by score, highest first, and by name where the scores tie."""
    return sorted(files, key=lambda f: (-score[f], f))


def touches_caught(order, meas, touches, budget):
    """The fix touches in the files of order, read from the top until budget code lines have been read."""
    spent = n = 0
    for f in order:
        if spent >= budget:
            break
        spent += meas[f]["code_lines"]
        n += touches[f]
    return n


def hotspot_check(data, last_commit):
    """How well the hotspot ranking points at later fixes. At each of the last HOTSPOT_CHECK[0] month ends with
    HOTSPOT_DAYS days after it, the dosing files present are ranked by churn times match over the HOTSPOT_DAYS days
    before; going down the ranking until HOTSPOT_CHECK[1] of their code lines is reached (the file that crosses it
    included), the share of the fix commits' file touches in the HOTSPOT_DAYS days after that land in those files. A
    fix counts when it reached another merge's lines within seven days, as in the 7-day fix rate. Ranking by code
    lines alone, by churn alone and the mean of 200 random orders are given beside it. Touches of files created after
    a month end cannot be ranked there and are counted apart."""
    when = {c["hash"]: utc(c["date"]) for c in data["commits"]}
    files = {c["hash"]: c["files"] for c in data["commits"]}
    landed = {landing["hash"]: utc(landing["landed"]) for landing in data["landings"]}
    fixes = []
    for h in data["fix_blame"]:
        if any(hours <= FOLLOW_UP_HOURS for _, hours in fix_lags(data, h, when, landed)):
            fixes.append((when[h], [f for f in files.get(h, []) if library(f)]))
    span = dt.timedelta(days=HOTSPOT_DAYS)
    ends = [hi for _, _, hi in months(last_commit - dt.timedelta(days=800), last_commit) if hi + span <= last_commit]
    ends = ends[-HOTSPOT_CHECK[0] :]
    got = collections.Counter()
    total = unranked = 0
    for t in ends:
        sha = snapshot_sha(data, t)
        churn = dosing_churn(data, t - span, t)
        present = [f for f in git("ls-tree", "-r", "--name-only", sha, "src/").splitlines() if library(f)]
        meas = file_measures(sha, present)
        touches = collections.Counter(f for d, fs in fixes if t <= d < t + span for f in fs)
        total += sum(touches[f] for f in present)
        unranked += sum(n for f, n in touches.items() if f not in meas)
        budget = HOTSPOT_CHECK[1] * sum(meas[f]["code_lines"] for f in present)
        scores = {
            "hotspot": {f: churn[f] * meas[f]["match"] for f in present},
            "size": {f: meas[f]["code_lines"] for f in present},
            "churn": {f: churn[f] for f in present},
        }
        for name, score in scores.items():
            got[name] += touches_caught(ranked(present, score), meas, touches, budget)
        samples = (random.Random(i).sample(present, len(present)) for i in range(200))
        got["random"] += sum(touches_caught(order, meas, touches, budget) for order in samples) / 200
    return {
        "month_ends": [f"{t - dt.timedelta(days=1):%Y-%m-%d}" for t in ends],
        "budget": HOTSPOT_CHECK[1],
        "touches": total,
        "unranked": unranked,
        "hotspot_touches": got["hotspot"],
        "caught": {k: round(v / total, 3) if total else None for k, v in got.items()},
    }


# one period


def period(data, lo, hi, last_commit, lag):
    inside = within(lo, hi)
    cs = [c for c in data["commits"] if inside(utc(c["date"]))]
    ls = [landing for landing in data["landings"] if inside(utc(landing["landed"]))]
    prs = [p for p in data["prs"].values() if inside(utc(p["mergedAt"]))]

    lc = {landing["hash"]: lines(landing["files"]) for landing in ls}
    loc = collections.Counter()
    for landing in ls:
        loc += lc[landing["hash"]]
    dosing_landings = sum(lc[landing["hash"]]["dosing"] > 0 for landing in ls)

    usage = {
        "commits": len(cs),
        "fix_commits": sum(c["subject"].lower().startswith("fix") for c in cs),
        "landings": len(ls),
        "direct_pushes": sum(len(landing["parents"]) == 1 for landing in ls),
        "prs": len(prs),
    }
    volume = {"lines": dict(loc), "dosing_landings": dosing_landings}

    detail = data["pr_detail"]
    gate = {
        "prs": len(prs),
        "final_builds": dict(
            collections.Counter(
                final_build(p, detail[p["number"]], data["build_failures"]) for p in prs if p["number"] in detail
            )
        ),
    }

    src_landings = [landing["hash"] for landing in ls if lc[landing["hash"]]["src"] > 0]
    dosing = {landing["hash"] for landing in ls if lc[landing["hash"]]["dosing"] > 0}
    complete = hi + FOLLOW_UP <= last_commit
    fs = {landing["hash"] for landing in ls if any(is_shipped(f) and f.endswith(".fs") for f in landing["files"])}
    divergence = {"follow_up": follow_up(src_landings, lag, complete, fs)}
    divergence["follow_up_by_area"] = {
        "dosing": follow_up([h for h in src_landings if h in dosing], lag, complete, fs),
        "other": follow_up([h for h in src_landings if h not in dosing], lag, complete, fs),
    }
    size = {landing["hash"]: lc[landing["hash"]]["src"] for landing in ls}
    for area, hs in (
        ("dosing", [h for h in src_landings if h in dosing]),
        ("other", [h for h in src_landings if h not in dosing]),
    ):
        divergence["follow_up_by_area"][area]["by_size"] = by_size(hs, size, lag)
    divergence["follow_up_by_area"]["dosing"]["by_library"] = by_library(
        [landing for landing in ls if landing["hash"] in dosing], lag
    )
    divergence["follow_up_by_area"]["dosing"]["by_library_size"] = by_library_size(
        [landing for landing in ls if landing["hash"] in dosing], size, lag
    )
    divergence["fix_targets"] = dict(
        collections.Counter(fix_target(data, c["hash"]) for c in cs if c["hash"] in data["fix_blame"])
    )
    # the pull request rules: at most PR_LIMIT changed source lines (F#, SQL and project files under src/), and an
    # issue or plan named in the merge subject, title or body other than the pull request's own number; the pull
    # requests from the branches a workflow or Dependabot opens are left out, by branch name
    by_merge = {(p.get("mergeCommit") or {}).get("oid"): p for p in prs}
    merged = [
        landing
        for landing in ls
        if len(landing["parents"]) == 2 and not any(b in landing["subject"] for b in AUTOMATED_BRANCHES)
    ]

    def rule_lines(landing):
        return sum(n for f, n in landing["files"].items() if is_shipped(f) and f.endswith((".fs", ".fsproj", ".sql")))

    def refs(landing, p):
        return {
            a or b
            for a, b in ISSUE_REF.findall(" ".join([landing["subject"], p.get("title", ""), p.get("body") or ""]))
        } - {str(p.get("number", ""))}

    pull_requests = {
        "merged": len(merged),
        "changing_src": sum(rule_lines(landing) > 0 for landing in merged),
        "over_limit": sum(rule_lines(landing) > PR_LIMIT for landing in merged),
        "no_issue": sum(not refs(landing, by_merge.get(landing["hash"], {})) for landing in merged),
    }
    pull_requests["gating"] = gating(
        [(by_merge.get(landing["hash"]), landing["hash"] in dosing) for landing in merged], detail
    )
    opened = [i for i in data.get("bugs", []) if inside(utc(i["created"]))]
    pull_requests["bugs_opened"] = len(opened)
    pull_requests["bugs_reported"] = sum(classc.is_reported(i) for i in opened)
    pull_requests["bugs_young_open"] = sum(classc.is_young_open(i, data.get("bugs_fetched")) for i in opened)
    tests = test_rewrites(src_landings, [landing["hash"] for landing in ls], data["test_diff"])
    tests["src_lines"] = loc["src"]
    tests["dosing"] = dosing_rewrites([h for h in src_landings if h in dosing], data.get("dosing_diff", {}))
    return {
        "start": f"{lo:%Y-%m-%d}",
        "end": f"{hi:%Y-%m-%d}",
        "usage": usage,
        "volume": volume,
        "gate": gate,
        "divergence": divergence,
        "tests": tests,
        "pull_requests": pull_requests,
    }


# the verdict


def pooled(ps, get):
    """The counts k and n of a rate summed over periods; get returns (k, n) for one period."""
    k = n = 0
    for p in ps:
        a, b = get(p)
        k, n = k + a, n + b
    return k, n


def newcombe(k1, n1, k0, n0, z):
    """The interval for the difference of two proportions, k1/n1 - k0/n0, by Newcombe's hybrid score method (method
    10 of Newcombe 1998), built from the two Wilson intervals at the same z. The counts may be fractional, as they are
    after a dispersion correction."""
    p1, p0 = k1 / n1, k0 / n0
    l1, u1 = wilson_exact(k1, n1, z)
    l0, u0 = wilson_exact(k0, n0, z)
    d = p1 - p0
    return d - math.sqrt((p1 - l1) ** 2 + (u0 - p0) ** 2), d + math.sqrt((u1 - p1) ** 2 + (p0 - l0) ** 2)


def dispersion(history, get):
    """How much more the weekly counts of a rate vary than a binomial count would: Pearson's chi-square of each block
    of 2 * VERDICT_WEEKS closed weeks around the block's own pooled rate, summed over the blocks and divided by the
    degrees of freedom. The blocks are aligned to the last closed week, as the verdict's windows are. A block with
    fewer than 2 * SMALL_N trials, or with no event or only events, is left out. Landings cluster by day and by burst
    of work, so the weeks vary more than independent trials would, and the dispersion widens the comparison. It is
    floored at 1 when used, never narrowing it."""
    size = 2 * VERDICT_WEEKS
    x2 = df = 0
    for end in range(len(history), size - 1, -size):
        ks, ns = zip(*(get(p) for p in history[end - size : end]))
        k, n = sum(ks), sum(ns)
        if n < 2 * SMALL_N or k in (0, n):
            continue
        p = k / n
        x2 += sum((a - b * p) ** 2 / (b * p * (1 - p)) for a, b in zip(ks, ns) if b)
        df += sum(1 for b in ns if b) - 1
    return {"phi": round(x2 / df, 2) if df else None, "df": df}


def aligned(estimate, ctx, get):
    """An estimate of the week-to-week variation (dispersion or busy_dispersion) as the mean over the seven week
    starts: the closed weeks of ctx and the six in ctx.aligned. Each start's value is kept in by_start. None when no
    start gives an estimate."""
    each = [estimate(h, get) for h in [ctx.closed, *ctx.aligned]]
    phis = [e["phi"] for e in each if e and e["phi"] is not None]
    if not phis:
        return None if estimate is busy_dispersion else {"phi": None, "df": 0, "by_start": []}
    return {
        "phi": round(sum(phis) / len(phis), 2),
        "df": (each[0] or {}).get("df", 0),
        "by_start": [e["phi"] if e else None for e in each],
    }


def busy_dispersion(history, get):
    """The dispersion of the weeks that carry volume: within each block of 2 * VERDICT_WEEKS closed weeks, aligned as
    in dispersion, the weeks with at least SMALL_N trials against the pooled rate of those weeks alone, Pearson's
    chi-square summed over the blocks and divided by the weeks used minus the blocks used. A block needs two such weeks
    and a rate that is neither 0 nor 1; None below 5 degrees of freedom. Dispersion grows with weekly volume, so this
    is usually the larger and the more relevant at today's volume, but it rests on few weeks; it checks whether a call
    survives, and does not make one."""
    size = 2 * VERDICT_WEEKS
    x2 = df = 0
    for end in range(len(history), size - 1, -size):
        b = [kn for kn in (get(p) for p in history[end - size : end]) if kn[1] >= SMALL_N]
        k, n = sum(x[0] for x in b), sum(x[1] for x in b)
        if len(b) < 2 or k in (0, n):
            continue
        p = k / n
        x2 += sum((a - c * p) ** 2 / (c * p * (1 - p)) for a, c in b)
        df += len(b) - 1
    return {"phi": round(x2 / df, 2), "df": df} if df >= 5 else None


def trend(history, get, phi, ceiling):
    """The weekly trend of a rate over the last TREND_WEEKS closed weeks: a logistic regression of the weekly counts on
    the week, fitted by Newton's method, with its standard error widened by the dispersion (quasi-binomial). Returns
    the odds ratio per VERDICT_WEEKS weeks with its 95% interval, or None when the weeks hold too few trials. near_edge
    is true when the share in the last VERDICT_WEEKS weeks is beyond ceiling at either end, where the odds ratio
    overstates how far the share moved."""
    pts = [(i, *get(p)) for i, p in enumerate(history[-TREND_WEEKS:])]
    pts = [(i, k, n) for i, k, n in pts if n]
    k, n = sum(x[1] for x in pts), sum(x[2] for x in pts)
    # with fewer than five events or non-events the slope rests on a handful of weeks and its interval is meaningless
    if n < 2 * SMALL_N or min(k, n - k) < 5 or len(pts) < 3:
        return None
    mean = sum(i * n for i, _, n in pts) / n
    a, b = math.log(k / (n - k)), 0.0
    for _ in range(50):
        converged = False
        g0 = g1 = h00 = h01 = h11 = 0.0
        for i, k, n in pts:
            x = i - mean
            p = 1 / (1 + math.exp(-(a + b * x)))
            w = n * p * (1 - p)
            g0, g1 = g0 + k - n * p, g1 + (k - n * p) * x
            h00, h01, h11 = h00 + w, h01 + w * x, h11 + w * x * x
        det = h00 * h11 - h01 * h01
        if det <= 0:
            return None
        da, db = (h11 * g0 - h01 * g1) / det, (h00 * g1 - h01 * g0) / det
        a, b = a + da, b + db
        if abs(da) + abs(db) < 1e-10:
            converged = True
            break
    # a series the slope separates, all events at one end, has no finite fit
    if not converged:
        return None
    se = math.sqrt(max(1.0, phi or 1.0) * h00 / det)

    def per(v):
        return round(math.exp(VERDICT_WEEKS * v), 2)

    last_k, last_n = pooled(history[-VERDICT_WEEKS:], get)
    edge = last_n > 0 and not 1 - ceiling <= last_k / last_n <= ceiling
    return {
        "weeks": len(history[-TREND_WEEKS:]),
        "odds_ratio": per(b),
        "ci": (per(b - 1.96 * se), per(b + 1.96 * se)),
        "near_edge": edge,
        "recent_share": round(last_k / last_n, 3) if last_n else None,
    }


def rate_call(k1, n1, k0, n0, worse="up", phi=None):
    """Compares a pooled rate in the recent window (k1 of n1) with the earlier one (k0 of n0). The counts are divided
    by the dispersion (at least 1), which gives the effective number of independent trials, and the change counts
    only when Newcombe's interval for the difference at Z_CALL excludes zero. With fewer than SMALL_N in either window
    nothing is said. Returns the call and the interval for the difference."""
    if min(n1, n0) < SMALL_N:
        return "small", None
    f = max(1.0, phi or 1.0)
    lo, hi = newcombe(k1 / f, n1 / f, k0 / f, n0 / f, Z_CALL)
    ci = (round(lo, 3), round(hi, 3))
    if lo > 0:
        return ("worse" if worse == "up" else "better"), ci
    if hi < 0:
        return ("better" if worse == "up" else "worse"), ci
    return "holding", ci


def level_call(v1, v0, step, worse="up", relative=True, floor=0, before=None, *, persist):
    """Compares a level at the end of the recent window with the one at the end of the earlier window: a change
    counts when it is at least step, relative to the earlier value or absolute, and at least floor in absolute terms.
    With persist and before, the level at the end of the week before the last, the same comparison with before
    must give the same call, so a level that crossed the step in the last week only is not called yet."""
    if v1 is None or v0 is None:
        return "small"
    d = v1 - v0
    size = abs(d) / v0 if relative and v0 else abs(d)
    if size < step or abs(d) < floor:
        return "holding"
    call = "worse" if (d > 0) == (worse == "up") else "better"
    if persist and before is not None and level_call(before, v0, step, worse, relative, floor, persist=persist) != call:
        return "holding"
    return call


def diluted(k1, n1, k0, n0, worse="up", before_k=None, *, rules):
    """For a share of k out of n, now (k1 of n1) against before (k0 of n0), where a smaller share is better (worse is
    up): None when the denominator grew by at most rules.dilution_growth or the share is not one a growing denominator
    flatters. Otherwise the growth of the denominator, the call on the counts alone (k1 against k0, at rules.level_step
    of the earlier count, with before_k, the count at the end of the week before the last, held to the same persistence
    as level_call) and whether the share fell by dilution, that is fell while the count did not fall past the step. When
    the count rose past the step but the net rise of the denominator carries a smaller share than the earlier items did,
    the new items are better than the old ones and the count rose with the growth alone: the two disagree, so the count
    call is holding and added_better is set."""
    if worse != "up" or not n0 or n1 / n0 - 1 <= rules.dilution_growth:
        return None
    count_call = level_call(k1, k0, rules.level_step, "up", before=before_k, persist=rules.level_persist)
    added_better = count_call == "worse" and n1 > n0 and (k1 - k0) / (n1 - n0) < k0 / n0
    return {
        "growth": round(n1 / n0 - 1, 3),
        "count_call": "holding" if added_better else count_call,
        "added_better": added_better,
        "by_dilution": k0 > 0 and k1 / n1 < k0 / n0 and count_call != "better" and not added_better,
    }


def dilution_text(dil, noun, k1, k0, n1, n0):
    """The sentence that says a share was called on its count: how much its denominator grew and how the count moved,
    and the share the net rise of the denominator itself carries, beside the earlier share, because new items better
    than the old ones are a real change that the count call does not credit."""
    text = (
        f"the {noun} grew {100 * dil['growth']:.0f}%, so the call is on the count, {k0:,} to {k1:,}"
        + ("; the share fell by dilution" if dil["by_dilution"] else "")
        + (
            f"; the count rose, but the added {noun} are better than the earlier ones, so no change is called"
            if dil["added_better"]
            else ""
        )
    )
    if n1 > n0 and n0:
        text += (
            f"; the net rise of {n1 - n0:,} {noun} came with a net change of {k1 - k0:+,} in the count "
            f"({100 * (k1 - k0) / (n1 - n0):.1f}%), against {100 * k0 / n0:.1f}% of the earlier {noun}"
        )
    return text


def detectable(n1, k0, n0, phi):
    """The recent rates at which rate_call would first call a change, below and above the compared rate k0/n0, with n1
    trials in the recent window: the size of move the test can see. None on a side where no rate would be called."""
    p0 = k0 / n0

    def called(p1):
        return rate_call(p1 * n1, n1, k0, n0, "up", phi)[0] in ("better", "worse")

    def edge(lo, hi):
        # lo is not called and hi is; halve until the gap is below a tenth of a point
        if not called(hi):
            return None
        for _ in range(40):
            mid = (lo + hi) / 2
            lo, hi = (lo, mid) if called(mid) else (mid, hi)
        # to a tenth of a point, away from the compared rate, so the value stays on the called side
        return math.ceil(1000 * hi) / 1000 if hi > p0 else math.floor(1000 * hi) / 1000

    down, up = edge(p0, 0.0), edge(p0, 1.0)
    return {"below": down, "above": up}


POWER = 0.80  # the chance with which a real change is called at the rates power_points gives
Z_POWER = statistics.NormalDist().inv_cdf(POWER)


def power_points(n1, phi, seen, k0=None, n0=None):
    """The true recent rates at which rate_call would call a change POWER of the time, below and above the compared
    rate, from the rates seen that it would first call (detectable). By a normal approximation: the recent rate varies
    around its true value with variance phi * p * (1 - p) / n1, phi being at least 1 as in rate_call, and with k0 and
    n0 the compared rate, taken as the true baseline, varies too, with variance phi * p0 * (1 - p0) / n0, which a
    rate_call on the observed counts carries. Without them the compared rate is taken as known, which gives a rate
    nearer the call rate than the call can deliver. The rate p solves p = c + z * sd(p) above the call rate c and
    p = c - z * sd(p) below it. None on a side with no call rate, or where the rate would pass 0 or 1."""
    f = max(1.0, phi or 1.0)
    base_var = f * (k0 / n0) * (1 - k0 / n0) / n0 if k0 is not None and n0 else 0.0

    def solve(c, sign):
        p = c
        for _ in range(200):
            if not 0 < p < 1:
                return None
            q = c + sign * Z_POWER * math.sqrt(f * p * (1 - p) / n1 + base_var)
            if abs(q - p) < 1e-9:
                break
            p = q
        return round(p, 4) if 0 < p < 1 else None

    return {
        "below": solve(seen["below"], -1) if seen.get("below") is not None else None,
        "above": solve(seen["above"], 1) if seen.get("above") is not None else None,
    }


def gating(prs, detail):
    """How the merged pull requests of the pull-request rules were let in, overall and for those that change a dosing
    library: approved, before the merge, by an account other than the pull request's author, and merged after every
    required build on the head commit had passed. The lint check counts as a required build on a pull request where it
    ran. Logins are compared for equality only; nothing is attributed to anyone. A pull request with no required build
    run is counted under no_build and left out of the build gate, and one with required builds still running when it was
    read and none finished under pending, which is left out too. A pull request not green with a finished required run
    counts as before_green whether or not another build was still running, because it was read after the merge.

    Beside these, two views from every commit of the pull request and from the merge commit, which the cache holds
    only for a pull request fetched since 9 Dec 2026: ever_green (a commit of the pull request had all required builds
    green, whether or not it was the last), ever_green_earlier_only (only a commit before the last did) and the state
    of the push build on master (push_green, push_failed, push_pending, push_none). Without that data each of these is
    None and ever_known is 0, never a count of 0."""
    keys = (
        "prs",
        "approved_other",
        "with_build",
        "before_green",
        "no_build",
        "pending",
        "ever_known",
        "ever_truncated",
        "ever_green",
        "ever_green_earlier_only",
        "push_green",
        "push_failed",
        "push_pending",
        "push_none",
    )
    out = {k: dict.fromkeys(keys, 0) for k in ("all", "dosing")}
    for p, is_dosing in prs:
        if not p or p["number"] not in detail:
            continue
        d, author = detail[p["number"]], (p.get("author") or {}).get("login")
        approved = any(
            r.get("state") == "APPROVED"
            and r.get("by")
            and r["by"] != author
            and r.get("at")
            and r["at"] <= p["mergedAt"]
            for r in d["reviews"]
        )
        # the required builds of this PR: a retired build counts where it ran, as in final_runs
        required = tuple(final_runs(d))
        runs = [c for c in d["checks"] if c["name"] in required and c.get("completedAt")]
        done = runs + [c for c in d["checks"] if c["name"] == LINT_CHECK and c.get("completedAt")]
        lint = latest_runs(d["checks"], (LINT_CHECK,))[LINT_CHECK]
        needed = required + ((LINT_CHECK,) if lint else ())
        # every required build, and the lint check where it ran, had a green run that finished before the merge
        green = all(
            any(c["name"] == n and c["conclusion"] == "SUCCESS" and c["completedAt"] <= p["mergedAt"] for c in done)
            for n in needed
        )
        # details are read after the merge, so a required run unfinished at the read had not finished before the merge:
        # with a finished required run the PR is a merge before green, and pending only when none had finished
        pending = not green and not runs and is_pending(d)
        # a PR with no run anywhere is not known: GitHub drops the runs of an old PR, and a dropped run cannot be told
        # from one that never ran
        any_run = d["checks"] or any(c["runs"] for c in d.get("commits", ())) or (d.get("merge") or {}).get("runs")
        known, whole = bool(d.get("commits")) and bool(any_run), d.get("commit_total", 0) == len(d.get("commits", ()))
        states = [build_state(c["runs"]) for c in d.get("commits", ())]
        push = build_state(d["merge"]["runs"]) if known and d.get("merge") else "none"
        for k in ("all", "dosing") if is_dosing else ("all",):
            o = out[k]
            o["prs"] += 1
            o["approved_other"] += approved
            if pending:
                o["pending"] += 1
            elif runs:
                o["with_build"] += 1
                o["before_green"] += not green
            else:
                o["no_build"] += 1
            if known:
                o["ever_truncated" if not whole else "ever_known"] += 1
                if whole:
                    o["ever_green"] += "green" in states
                    o["ever_green_earlier_only"] += "green" in states and states[-1:] != ["green"]
                o["push_" + push] += 1
    for o in out.values():
        if not o["ever_known"]:
            o["ever_green"] = o["ever_green_earlier_only"] = None
        if not o["ever_known"] + o["ever_truncated"]:
            o.update(dict.fromkeys(("push_green", "push_failed", "push_pending", "push_none")))
    return out


def comparable_weeks(history, recent):
    """The weeks of similar volume to the recent window, and the recent window's mean merges to shipped code a week:
    the complete weeks of the COMPARABLE_LOOKBACK before the window whose merges to shipped code were within
    COMPARABLE_BAND times that mean, above or below. The pace of merging changed within the baseline, so a rate may
    be compared with these weeks as well as with all of them."""

    def merges(p):
        return p["divergence"]["follow_up"]["landings_changing_src"]

    mean = sum(merges(p) for p in recent) / len(recent)
    before = [p for p in history if p["start"] < recent[0]["start"]][-COMPARABLE_LOOKBACK:]
    return [p for p in before if mean / COMPARABLE_BAND <= merges(p) <= mean * COMPARABLE_BAND], mean


def control_limits(centre, n, phi):
    """The limits, CHART_SIGMA standard deviations either side of centre, of a rate over n trials in one week when the
    weeks vary phi times as much as chance alone (a p-chart, with the week as the unit). Kept within 0 and 1. The
    normal approximation behind them fails where n * centre or n * (1 - centre) is below CHART_MIN_EVENTS, so
    control_chart marks such a week thin and the chart draws no limits for it."""
    half = CHART_SIGMA * math.sqrt(phi * centre * (1 - centre) / n)
    return round(max(0.0, centre - half), 4), round(min(1.0, centre + half), 4)


def control_chart(weeks, get, centre, phi, comparable=None, recent=(), open_weeks=()):
    """The weekly points of a rate chart: each week's k and n, its rate and its limits around centre. A week still open
    (open_weeks, no complete week after it) is marked, and so is a week whose start is in recent. comparable is the rate
    of the weeks of similar volume, drawn as a second line, or None."""
    points, still_open = [], {p["start"] for p in open_weeks}
    for p in weeks:
        k, n = get(p)
        if n:
            lcl, ucl = control_limits(centre, n, phi)
            points.append(
                {
                    "start": p["start"],
                    "end": p["end"],
                    "k": k,
                    "n": n,
                    "rate": round(k / n, 4),
                    "lcl": lcl,
                    "ucl": ucl,
                    "thin": n * min(centre, 1 - centre) < CHART_MIN_EVENTS,
                    "open": p["start"] in still_open,
                    "recent": p["start"] in recent,
                }
            )
    return {"centre": round(centre, 4), "sigma": CHART_SIGMA, "phi": phi, "comparable": comparable, "weeks": points}


def latest_view(ctx, get, worse, phi, against):
    """The rate over the last VERDICT_WEEKS weeks counting the weeks after the last complete one, against the same
    baseline rule as the verdict, for a rate that needs no seven days of follow-up. None without such a week."""
    if not ctx.open:
        return None
    every = [*ctx.closed, *ctx.open]
    now = every[-VERDICT_WEEKS:]
    ref = baseline(every, now) if against == "baseline" else every[-2 * VERDICT_WEEKS : -VERDICT_WEEKS]
    (k1, n1), (k0, n0) = pooled(now, get), pooled(ref, get)
    if not n1 or not n0:
        return None
    call, diff = rate_call(k1, n1, k0, n0, worse, phi)
    return {
        "start": now[0]["start"],
        "end": now[-1]["end"],
        "call": call,
        "difference": diff,
        "weeks": len(ref),
        "recent": {"k": k1, "n": n1, "rate": round(k1 / n1, 3)},
        "earlier": {"k": k0, "n": n0, "rate": round(k0 / n0, 3)},
    }


def rate_measure(
    label, recent, earlier, get, ctx, worse="up", note="", against="baseline", areas=None, needs_follow_up=False
):
    """A rate in the recent window compared with the BASELINE_WEEKS closed weeks before it (against="baseline") or
    with the earlier window of VERDICT_WEEKS weeks (against="adjacent"), with the dispersion and the trend estimated
    from ctx.closed, the closed weeks of the whole series. The note gives the other comparison too, and the rates at
    which a call would be made. With areas, the note also gives the fixes expected at the baseline's rate for merges
    of the same area and size; that figure is context and does not enter the call. The note and the comparable key
    also give the rate against the weeks of similar volume (comparable_weeks). A rate that needs no follow-up
    (needs_follow_up false) also gets the latest key, the rate counting the weeks after the last complete one. The
    control key holds the weekly points and limits of the chart."""
    k1, n1 = pooled(recent, get)
    k4, n4 = pooled(earlier, get)
    base = baseline(ctx.closed, recent)
    kb, nb = pooled(base, get)
    k0, n0 = (kb, nb) if against == "baseline" else (k4, n4)
    disp = aligned(dispersion, ctx, get)
    call, diff = rate_call(k1, n1, k0, n0, worse, disp["phi"])
    other = rate_call(k1, n1, k4, n4, worse, disp["phi"]) if against == "baseline" else None
    tr = trend(ctx.closed, get, disp["phi"], ctx.rules.trend_ceiling)
    seen = detectable(n1, k0, n0, disp["phi"]) if diff else None
    power = power_points(n1, disp["phi"], seen, k0, n0) if seen else None
    busy = aligned(busy_dispersion, ctx, get)
    # the check never narrows: it uses the busy-week estimate only where that is the larger
    checked = max(busy["phi"], disp["phi"] or 1) if busy else None
    survives = rate_call(k1, n1, k0, n0, worse, checked)[0] == call if busy and call in ("better", "worse") else None
    expect = expected_fixes(recent, base, areas) if areas and against == "baseline" else None
    sim, volume = comparable_weeks(ctx.closed, recent)
    kc, nc = pooled(sim, get)
    comp = None
    if len(sim) >= COMPARABLE_MIN_WEEKS and nc:
        call_c, diff_c = rate_call(k1, n1, kc, nc, worse, disp["phi"])
        merges = [p["divergence"]["follow_up"]["landings_changing_src"] for p in sim]
        comp = {
            "weeks": len(sim),
            "volume": round(volume, 1),
            "low": min(merges),
            "high": max(merges),
            "k": kc,
            "n": nc,
            "rate": round(kc / nc, 3),
            "ci": wilson(kc, nc),
            "call": call_c,
            "difference": diff_c,
        }
    latest = None if needs_follow_up else latest_view(ctx, get, worse, disp["phi"], against)
    control = control_chart(
        [*base, *recent, *ctx.open],
        get,
        k0 / n0 if n0 else 0.0,
        max(1.0, disp["phi"] or 1.0),
        comp and comp["rate"],
        {p["start"] for p in recent},
        open_weeks=ctx.open,
    )
    span = f"the {len(base)} weeks before" if against == "baseline" else f"the {VERDICT_WEEKS} weeks before"
    if diff and not note:
        level = 100 * (1 - ALPHA / RATE_TESTS)
        note = (
            f"against {span}: {round(100 * (k1 / n1 - k0 / n0)):+d} points, likely range {100 * diff[0]:+.0f} to "
            f"{100 * diff[1]:+.0f} ({level:.1f}%)"
            + (
                f", allowing for weeks varying {disp['phi']:.1f} times as much as chance alone"
                if (disp["phi"] or 0) > 1
                else ""
            )
        )
        sides = detectable_sides(seen)
        if sides:
            note += f"; a recent rate {' or '.join(sides)} would be called"
            strong = detectable_sides(power)
            if strong:
                note += f", and a true rate {' or '.join(strong)} would be called {round(100 * POWER)}% of the time"
        if expect and expect["n"]:
            note += (
                f"; at the {len(base)} weeks' rate for merges of the same "
                + ("area and " if len(areas) > 1 else "")
                + f"size, {expect['expected']:.0f} of {expect['n']} "
                f"({100 * expect['rate']:.0f}%) would have needed a fix"
            )
        if survives is not None:
            note += (
                f"; the call {'still holds' if survives else 'would not hold'} at the larger variation of the "
                f"busy weeks ({checked:.1f} times chance)"
            )
        if other:
            note += (
                f"; against the {VERDICT_WEEKS} weeks just before, "
                + (f"{100 * k4 / n4:.0f}% ({k4} of {n4}), " if n4 else "")
                + CALL_TEXT[other[0]]
            )
        if comp:
            note += (
                f"; against {comp['weeks']} weeks of similar volume ({comp['low']} to {comp['high']} merges to "
                f"shipped code a week against {comp['volume']:.0f} in the recent weeks), {100 * kc / nc:.0f}% "
                f"({kc} of {nc}), {CALL_TEXT[comp['call']]}"
            )
        if latest:
            note += (
                f"; counting the latest week as well ({day(latest['start'])} to {last_day(latest)}), "
                f"{100 * latest['recent']['rate']:.0f}% ({latest['recent']['k']} of {latest['recent']['n']}) "
                f"against {100 * latest['earlier']['rate']:.0f}%, {CALL_TEXT[latest['call']]}"
            )
        if tr:
            way = "rising" if tr["ci"][0] > 1 else "falling" if tr["ci"][1] < 1 else "no clear trend"
            if tr["near_edge"]:
                way = (
                    f"not read, the share is {100 * tr['recent_share']:.0f}% in the last {VERDICT_WEEKS} weeks, "
                    f"where a few points are a large change in odds"
                )
            note += (
                f"; {tr['weeks']}-week trend: {way} (odds times {tr['odds_ratio']:.2f} per {VERDICT_WEEKS} "
                f"weeks, 95% {tr['ci'][0]:.2f} to {tr['ci'][1]:.2f})"
            )
    return {
        "label": label,
        "unit": "rate",
        "call": call,
        "note": note,
        "difference": diff,
        "dispersion": disp,
        "trend": tr,
        "busy_dispersion": busy,
        "call_survives_busy": survives,
        "against": against,
        "compared": span,
        "expected": expect,
        "detectable": seen,
        "power": power,
        "adjacent_call": other[0] if other else None,
        "comparable": comp,
        "latest": latest,
        "control": control,
        "recent": {"k": k1, "n": n1, "rate": round(k1 / n1, 3) if n1 else None, "ci": wilson(k1, n1)},
        "earlier": {
            "k": k0,
            "n": n0,
            "rate": round(k0 / n0, 3) if n0 else None,
            "ci": wilson(k0, n0),
            "weeks": len(base) if against == "baseline" else VERDICT_WEEKS,
        },
    }


def level_measure(
    label,
    unit,
    v1,
    v0,
    step,
    worse="up",
    relative=True,
    floor=0,
    note="",
    span=None,
    before=None,
    counts=None,
    noun="",
    before_k=None,
    *,
    rules,
):
    """unit is ratio, share or count and says how the renderer formats the value. span says in words what the level is
    compared with, the end of the weeks before by default. before is the level at the end of the week before the last,
    which level_call asks to be past the step too. A call it holds back is named in the note. counts is (k1, n1, k0,
    n0), the count and the total a share or a rate per line is made of, now and before, which are shown beside it, with
    before_k the count at the end of the week before the last. Where noun, what the total counts, grew by more than
    rules.dilution_growth the call is made on the counts (see diluted), held to the same persistence, and the share it
    replaces is kept as share_call."""
    call = level_call(v1, v0, step, worse, relative, floor, before, persist=rules.level_persist)

    def held(c, level, level0, st, rel, fl, b):
        return (
            c == "holding"
            and rules.level_persist
            and b is not None
            and level_call(level, level0, st, worse, rel, fl, persist=rules.level_persist) in ("better", "worse")
        )

    recent, earlier, dil, share_call = {"value": v1}, {"value": v0}, None, None
    persistence = "past the step at the end of the last week only, so not called yet"
    if held(call, v1, v0, step, relative, floor, before):
        note = "; ".join(x for x in (note, persistence) if x)
    if counts:
        k1, n1, k0, n0 = counts
        recent.update(k=k1, n=n1)
        earlier.update(k=k0, n=n0)
        note = "; ".join(x for x in (note, f"{k1:,} of {n1:,} against {k0:,} of {n0:,}") if x)
        dil = diluted(k1, n1, k0, n0, worse, before_k, rules=rules)
        if dil:
            share_call = call
            if rules.diluted_uses_count:
                # the call is now the count's, so a hold on the share's persistence no longer applies to it
                note = note.replace("; " + persistence, "").replace(persistence + "; ", "").replace(persistence, "")
                call = dil["count_call"]
                if held(call, k1, k0, rules.level_step, True, 0, before_k):
                    note = "; ".join(x for x in (note, persistence) if x)
            note += "; " + dilution_text(dil, noun, k1, k0, n1, n0)
    return {
        "label": label,
        "unit": unit,
        "call": call,
        "note": note,
        "compared": span or f"the {VERDICT_WEEKS} weeks before",
        "recent": recent,
        "earlier": earlier,
        "dilution": dil,
        "share_call": share_call,
    }


def dimension_call(measures):
    """better when at least one measure is better and none worse, worse the other way round, mixed when both, small
    when no measure that is called could be compared, holding otherwise. A context row is never called, so it does not
    turn a dimension of measures that could not be compared into holding."""
    calls = {m["call"] for m in measures} - {"context"}
    if "better" in calls and "worse" in calls:
        return "mixed"
    if "worse" in calls:
        return "worse"
    if "better" in calls:
        return "better"
    return "small" if calls <= {"small"} else "holding"


def counted_call(m, rules):
    """The call of a measure as the overall rule counts it. A rate call that the busy-week check says would not hold
    counts only when rules.busy_fail_counts is set. No busy-week estimate (None) leaves the call counting."""
    return (
        "holding"
        if m["call"] in ("better", "worse") and m.get("call_survives_busy") is False and not rules.busy_fail_counts
        else m["call"]
    )


def dimension(key, label, measures, question, rules):
    """counted_call is the call that enters the overall rule, which leaves out the calls counted_call drops."""
    counted = dimension_call([dict(m, call=counted_call(m, rules)) for m in measures])
    return {
        "key": key,
        "label": label,
        "question": question,
        "call": dimension_call(measures),
        "counted_call": counted,
        "measures": measures,
    }


def reachable(recent, base):
    """The 7-day fix rate over the merges that change a shipped .fs file, recent against base, as a dict. Blame reaches
    only .fs lines, so a merge that changes only project, property, sql, json or sass files cannot be fixed in a way the
    rate sees; it stays in the main rate's denominator, and this shows the rate without it."""

    def k(ps, key):
        return sum(p["divergence"]["follow_up"][key] for p in ps)

    def cell(ps):
        return {
            "k": k(ps, "fixed_within_7d_fs"),
            "n": k(ps, "landings_changing_fs"),
            "left_out": k(ps, "landings_changing_src") - k(ps, "landings_changing_fs"),
        }

    out = {"recent": cell(recent), "earlier": cell(base)}
    for c in out.values():
        c["rate"] = round(c["k"] / c["n"], 3) if c["n"] else None
    return out


def defects(recent, earlier, ctx):
    def fu(p):
        return (p["divergence"]["follow_up"]["fixed_within_7d"], p["divergence"]["follow_up"]["landings_changing_src"])

    # a PR whose builds were still running has not passed or failed yet, so it is left out of the rate
    def fb(p):
        return (
            p["gate"]["final_builds"].get("failed_check", 0),
            p["gate"]["prs"] - p["gate"]["final_builds"].get("pending", 0),
        )

    # every window the call can be compared with: the adjacent weeks and the baseline, whose older logs expire first
    unclassified = [
        sum(p["gate"]["final_builds"].get("unclassified", 0) for p in w) / max(1, sum(p["gate"]["prs"] for p in w))
        for w in (recent, earlier, baseline(ctx.closed, recent))
    ]
    build = rate_measure("PRs whose build failed on a test or check", recent, earlier, fb, ctx)
    if max(unclassified) > UNCLASSIFIED_MAX:
        build["call"] = "small"
        build["note"] = "too many build failures are unclassified (their logs have expired) to compare"
    base = baseline(ctx.closed, recent)

    def fixes(ps):
        return sum(p["divergence"]["follow_up"]["fixed_within_7d"] for p in ps)

    def src(ps):
        return sum(p["tests"]["src_lines"] for p in ps)

    per_k = level_measure(
        "Merges needing a fix within 7 days per 1,000 shipped lines merged",
        "ratio",
        1000 * fixes(recent) / src(recent) if src(recent) else None,
        1000 * fixes(base) / src(base) if src(base) else None,
        ctx.rules.level_step,
        span=f"the {len(base)} weeks before",
        note=f"by lines rather than by merge, so splitting work into more merges does not lower "
        f"it; {fixes(recent)} in {src(recent):,} lines against {fixes(base)} in "
        f"{src(base):,} lines in the {len(base)} weeks before",
        rules=ctx.rules,
    )
    per_k["call"] = "context"

    def bugs(ps, key="bugs_opened"):
        return sum(p["pull_requests"].get(key, 0) for p in ps)

    span = f"the {len(base)} weeks before"
    opened = level_measure(
        "Problem reports opened per week",
        "ratio",
        bugs(recent) / len(recent),
        bugs(base) / len(base) if base else None,
        ctx.rules.level_step,
        span=span,
        note=f"issues labelled bug, by the week they were opened; more reports can mean more "
        f"use and testing rather than worse code; {bugs(recent)} in {len(recent)} weeks "
        f"against {bugs(base)} in {len(base)}",
        rules=ctx.rules,
    )
    opened["call"] = "context"
    young = bugs(recent, "bugs_young_open") + bugs(base, "bugs_young_open")
    reported = level_measure(
        "Likely reported problems opened per week",
        "ratio",
        bugs(recent, "bugs_reported") / len(recent),
        bugs(base, "bugs_reported") / len(base) if base else None,
        ctx.rules.level_step,
        span=span,
        note=f"the issues labelled bug that stayed open longer than {classc.REPORT_HOURS} hours "
        f"or are still open, so most likely a problem someone met and not a work ticket "
        f"opened and closed within hours, read as they were when the issues were fetched; "
        + (
            f"{young} still open issues younger than that count, so it is an upper bound; "
            if young
            else "no still open issue in these weeks is younger than that, so the "
            "count is final unless an issue is reopened or relabelled; "
        )
        + f"{bugs(recent, 'bugs_reported')} of {bugs(recent)} in "
        f"{len(recent)} weeks against {bugs(base, 'bugs_reported')} of {bugs(base)} in "
        f"{len(base)}",
        rules=ctx.rules,
    )
    reported["call"] = "context"
    fix_rate = rate_measure(
        "Merges whose code needed a fix within 7 days",
        recent,
        earlier,
        fu,
        ctx,
        areas=("dosing", "other"),
        needs_follow_up=True,
    )
    # a series stored before the .fs counts were kept (validation/verdict/series.pkl) has no such figure
    reach = (
        reachable(recent, base)
        if all("landings_changing_fs" in p["divergence"]["follow_up"] for p in [*recent, *base])
        else None
    )
    fix_rate["reachable"] = reach
    if fix_rate["note"] and reach and reach["recent"]["n"] and reach["earlier"]["n"]:
        r, e = reach["recent"], reach["earlier"]
        fix_rate["note"] += (
            f"; blame reaches only merges that change a shipped .fs file, so over those alone it is "
            f"{100 * r['rate']:.1f}% ({r['k']} of {r['n']}) against {100 * e['rate']:.1f}% "
            f"({e['k']} of {e['n']}), with {r['left_out']} and {e['left_out']} merges left out"
        )
    return dimension(
        "defects",
        "Defects",
        [fix_rate, build, per_k, opened, reported],
        "Does new code need fixing soon after it lands, or fail its build on a test?",
        rules=ctx.rules,
    )


def share(k, n):
    return round(k / n, 3) if n else None


def churn(recent, earlier, ctx, surv, cohorts, test_lines_at=None):
    """Retention compares the last VERDICT_MONTHS cohorts whose one-month-later snapshot exists with the cohorts
    before, so it lags the weekly windows. Retention is the share of the lines present at a cohort's month end that
    are still present a month later. It is not compared when the code older than either window's cohorts lost fewer
    than MIN_OLDER_LOSS lines in the months after them, because a cohort followed by a quiet month keeps its lines
    whatever their quality, and the row is then left out. Rework within the month is shown with the survival
    figures, not in the verdict. The rate of merges that rewrite tests is joined by two context rows on the lines
    rewritten: per 100 shipped lines merged, and per 1,000 existing test lines a week, where the test lines are the mean
    of those at the start and at the end of each window. test_lines_at(date) gives the test lines at a date, or None."""
    known = [m for m in cohorts if "1" in surv[m]["at"] and not surv[m]["partial"]]
    rec, ear = known[-VERDICT_MONTHS:], known[-2 * VERDICT_MONTHS : -VERDICT_MONTHS]

    def total(ms, key):
        return sum(surv[m][key] if key == "written" else surv[m]["at"][key] for m in ms)

    e1, e0 = total(rec, "0"), total(ear, "0")
    s1, s0 = total(rec, "1"), total(ear, "1")
    span = f"months {rec[0]} to {rec[-1]} against {ear[0]} to {ear[-1]}" if rec and ear else ""

    # a cohort with no lines at its month end has nothing to lose, so the months after it do not count
    def older_loss(ms):
        return sum(surv[m]["older"]["at_end"] - surv[m]["older"]["later"] for m in ms if surv[m]["at"]["0"])

    o1, o0 = older_loss(rec), older_loss(ear)
    retention = level_measure(
        "Lines present at a month end still present a month later",
        "share",
        share(s1, e1),
        share(s0, e0),
        RETENTION_STEP,
        worse="down",
        relative=False,
        span=f"the {VERDICT_MONTHS} months before",
        note=f"{span}; {s1:,} of {e1:,} against {s0:,} of {e0:,} lines; in the months after, "
        f"the older code lost {o1:,} against {o0:,} lines",
        rules=ctx.rules,
    )
    if min(e1, e0) < MIN_COHORT or min(o1, o0) < MIN_OLDER_LOSS:
        retention["call"] = "small"

    def rw(p):
        return (p["tests"]["rewrite_tests"], p["tests"]["landings_changing_src"])

    rate = rate_measure("Merges to shipped code that also rewrite existing tests", recent, earlier, rw, ctx)
    # needs no follow-up, so the newest week is as good as the others: it is named in the short note whatever its call
    rate["show_latest"] = True
    # a retention that cannot be compared says nothing a verdict row should; the survival table keeps its figures
    return dimension(
        "churn",
        "Churn and stability",
        [
            *([retention] if retention["call"] != "small" else []),
            rate,
            *rewritten_lines(recent, ctx, test_lines_at),
        ],
        "Does code that has merged stay, and do changes leave the tests that check them alone?",
        rules=ctx.rules,
    )


def rewritten_lines(recent, ctx, test_lines_at):
    """Two context rows beside the share of merges that rewrite tests: the test lines rewritten per 100 shipped lines
    merged, and per 1,000 existing test lines a week. A share of merges counts a one-line and a thousand-line rewrite
    alike, and falls when work is split into more merges, so the lines are the check on it. The existing test lines of a
    window are the mean over its weeks of the test lines at each week's start and end, because the stock grew
    several-fold within the baseline and the mean of the window's two ends overstates what its early weeks held. The
    per-line row is empty when a window has no test lines."""
    base = baseline(ctx.closed, recent)

    def rewritten(ps):
        return sum(p["tests"]["rewritten_lines"] for p in ps)

    def shipped(ps):
        return sum(p["tests"]["src_lines"] for p in ps)

    rows = [
        (
            "Test lines rewritten per 100 shipped lines merged",
            "ratio",
            *[100 * rewritten(ps) / shipped(ps) if shipped(ps) else None for ps in (recent, base)],
            f"{rewritten(recent):,} lines rewritten in {shipped(recent):,} shipped lines merged against "
            f"{rewritten(base):,} in {shipped(base):,} in the {len(base)} weeks before",
        )
    ]

    def present(ps):
        # the mean over the weeks of each week's own stock, so a stock that grew late in the window weighs by its time
        stocks = (
            [[test_lines_at(date_of(p["start"])), test_lines_at(date_of(p["end"]))] for p in ps]
            if test_lines_at
            else []
        )
        return sum(sum(e) / 2 for e in stocks) / len(stocks) if stocks and all(None not in e for e in stocks) else None

    pr, pb = present(recent), present(base)

    def per_week(ps, mean):
        return 1000 * rewritten(ps) / len(ps) / mean if mean else None

    rows.append(
        (
            "Test lines rewritten per 1,000 existing test lines a week",
            "ratio",
            per_week(recent, pr),
            per_week(base, pb),
            f"existing test lines are the mean over the weeks of the stock at each week's start and end: "
            f"{'unknown' if pr is None else f'{pr:,.0f}'} in the recent weeks against "
            f"{'unknown' if pb is None else f'{pb:,.0f}'} in the {len(base)} weeks before",
        )
    )
    out = []
    for label, unit, v1, v0, note in rows:
        m = level_measure(
            label, unit, v1, v0, ctx.rules.level_step, note=note, span=f"the {len(base)} weeks before", rules=ctx.rules
        )
        m["call"] = "context"
        out.append(m)
    return out


def structure(s1, s0, s1p, rules):
    """s1 and s0 are the shapes at the end of the last closed week and of the earlier window, s1p the shape at the end
    of the week before the last."""

    def tests(s):
        return ratio(s["test_lines"], s["code_lines"]) if s else None

    def rep(s):
        return ratio(s["repeated_lines"], s["code_lines"]) if s else None

    return dimension(
        "structure",
        "Structure",
        [
            level_measure(
                "Test lines per code line",
                "ratio",
                tests(s1),
                tests(s0),
                rules.level_step,
                worse="down",
                before=tests(s1p),
                rules=rules,
            ),
            level_measure(
                "Share of code in a repeated six-line block",
                "share",
                rep(s1),
                rep(s0),
                rules.repeat_step,
                relative=False,
                before=rep(s1p),
                counts=(s1["repeated_lines"], s1["code_lines"], s0["repeated_lines"], s0["code_lines"]),
                noun="code",
                before_k=s1p and s1p["repeated_lines"],
                rules=rules,
            ),
            level_measure(
                "90th percentile file size in code lines",
                "count",
                s1["p90_file"],
                s0["p90_file"],
                rules.level_step,
                before=s1p and s1p["p90_file"],
                rules=rules,
            ),
        ],
        "Is the code growing with its tests, staying unrepeated, and in files of a workable size?",
        rules=rules,
    )


# the coding rules a line can break, as collect.rules finds them, with failwith from the shape counts
RULE_NAMES = {
    "failwith": "failwith",
    "sprintf": "sprintf or String.Format",
    "bare_hole": "interpolation hole without a format specifier",
    "dot_index": "indexing with a dot",
    "projection_lambda": "lambda where _.Member would do",
    "block_comment": "(* *) comment",
    "interface_attribute": "interface without [<Interface>]",
    "io_value": "top-level value that reaches IO",
}


def conformance(recent, earlier, ctx):
    """How far the code and the pull requests are from the repository's written rules: the lines breaking a rule
    that a detector can find per 1,000 code lines, the share of public module-level declarations without a ///
    comment, and the pull request rules on size and on naming an issue."""
    s1, s0, s1p = recent[-1]["shape"], earlier[-1]["shape"], recent[-2]["shape"]

    def broken(s):
        return sum(s[k] for k in RULE_NAMES)

    def per_k(s):
        return round(1000 * broken(s) / s["code_lines"], 2) if s and s["code_lines"] else None

    def undoc(s):
        return s["undocumented"] / s["public_declarations"] if s and s["public_declarations"] else None

    counts = ", ".join(f"{RULE_NAMES[k]} {s1[k]:,}" for k in RULE_NAMES if s1[k] or s0[k])

    def over(p):
        return (p["pull_requests"]["over_limit"], p["pull_requests"]["changing_src"])

    def no_issue(p):
        return (p["pull_requests"]["no_issue"], p["pull_requests"]["merged"])

    return dimension(
        "conformance",
        "Following the coding rules",
        [
            level_measure(
                "Lines breaking a coding rule per 1,000 code lines",
                "ratio",
                per_k(s1),
                per_k(s0),
                ctx.rules.level_step,
                before=per_k(s1p),
                note=f"at the end of the last 4 weeks: {counts}",
                counts=(broken(s1), s1["code_lines"], broken(s0), s0["code_lines"]),
                noun="code",
                before_k=broken(s1p),
                rules=ctx.rules,
            ),
            level_measure(
                "Public module-level declarations without a /// comment",
                "share",
                undoc(s1),
                undoc(s0),
                ctx.rules.repeat_step,
                relative=False,
                before=undoc(s1p),
                counts=(s1["undocumented"], s1["public_declarations"], s0["undocumented"], s0["public_declarations"]),
                noun="public declarations",
                before_k=s1p["undocumented"],
                rules=ctx.rules,
            ),
            rate_measure(
                f"Pull requests changing more than {PR_LIMIT} lines of shipped code", recent, earlier, over, ctx
            ),
            # against the adjacent weeks: its fall from two thirds to a few percent ran over most of 2026, and a
            # baseline
            # of half a year would call that fall again every week while the trend in the note already shows it
            rate_measure("Pull requests naming no issue or plan", recent, earlier, no_issue, ctx, against="adjacent"),
        ],
        "Does the code keep to the rules in AGENTS.md and the coding instructions, and do the pull requests keep to "
        "the size and issue rules?",
        rules=ctx.rules,
    )


def gate_split(recent, base, k, n):
    """The note text that gives a gating rate for the dosing merges alone, recent against base; context only."""

    def cell(ps):
        return f"{k(ps)} of {n(ps)} ({100 * k(ps) / n(ps):.0f}%)" if n(ps) else "none"

    return f"dosing merges, for context: {cell(recent)} against {cell(base)}"


def ever_verified(ps):
    """From the PRs of the weeks ps that were fetched since the per-commit build states were kept: how many had every
    required build green on some commit of the PR, and how many of those only on an earlier commit than the last.
    known is 0 when no PR of the weeks was fetched that way, as offline today, never a count of 0 green."""
    gs = [p["pull_requests"]["gating"]["all"] for p in ps]
    known = sum(g["ever_known"] for g in gs)
    if not known:
        return {"known": 0}
    return {
        "known": known,
        "green": sum(g["ever_green"] or 0 for g in gs),
        "earlier_only": sum(g["ever_green_earlier_only"] or 0 for g in gs),
    }


def ever_text(ever, short=False):
    """The ever_verified figures of the recent weeks and the baseline as text. A merge before the required builds passed
    can still have had green builds on an earlier commit of the PR; this says how often."""
    r, e = ever["recent"], ever["earlier"]
    if not r["known"]:
        return (
            "whether an earlier commit of the PR had the required builds green: not fetched yet"
            if short
            else "whether any commit of a PR ever had all required builds green, and so whether a merge before the "
            "builds passed had been verified on an earlier commit: not fetched yet, needs an online run"
        )
    text = (
        f"{r['green']} of {r['known']} recent PRs had all required builds green on some commit, "
        f"{r['earlier_only']} of them only on an earlier commit than the last"
    )
    return text + (f" against {e['green']} of {e['known']} before" if e["known"] and not short else "")


def gating_habit(ctx):
    """The run of weeks, ending at the latest week (open weeks included, as the builds need no follow-up), in each of
    which at least HABIT_SHARE of the merges were made before their required builds had all passed. A week with no
    merge that had a build is skipped, and the first week below the share ends the run. None when the latest week is
    below the share. A merge before the builds passed gets past the branch protection of master, which an
    administrator may do."""
    run = []
    for p in reversed([*ctx.closed, *ctx.open]):
        g = p["pull_requests"]["gating"]["all"]
        if not g["with_build"]:
            continue
        if g["before_green"] / g["with_build"] < HABIT_SHARE:
            break
        run.append({"start": p["start"], "k": g["before_green"], "n": g["with_build"]})
    if not run:
        return None
    run.reverse()
    rates = [x["k"] / x["n"] for x in run]
    text = (
        f"a merge before the required builds passed gets past the branch protection of master, which an "
        f"administrator may do; at least {100 * HABIT_SHARE:.0f}% of the merges with a build did so in each of "
        f"the {len(run)} weeks since the week of {day(run[0]['start'])} ({100 * min(rates):.0f}% to "
        f"{100 * max(rates):.0f}%)"
    )
    return {"share": HABIT_SHARE, "start": run[0]["start"], "weeks": len(run), "series": run, "text": text}


# a merge whose push build on master failed or never ran; a build still running when read is left out
MASTER_LABEL = "Merges whose build on master did not pass"


def review_gating(recent, earlier, ctx):
    """Whether a change is let in by someone other than its author and after its required builds passed. The branch
    protection of master asks for both, but administrators may bypass it, so the rates show what happened, not what
    the rule says."""

    def g(p, area="all"):
        return p["pull_requests"]["gating"][area]

    def unapproved(p):
        return (g(p)["prs"] - g(p)["approved_other"], g(p)["prs"])

    def early(p):
        return (g(p)["before_green"], g(p)["with_build"])

    base = baseline(ctx.closed, recent)
    a = rate_measure("Merged PRs with no approval from someone other than the author", recent, earlier, unapproved, ctx)
    a["note"] += "; " + gate_split(
        recent,
        base,
        lambda ps: sum(g(p, "dosing")["prs"] - g(p, "dosing")["approved_other"] for p in ps),
        lambda ps: sum(g(p, "dosing")["prs"] for p in ps),
    )
    b = rate_measure(
        "Merged PRs whose required builds had not all passed before the merge", recent, earlier, early, ctx
    )
    b["note"] += "; " + gate_split(
        recent,
        base,
        lambda ps: sum(g(p, "dosing")["before_green"] for p in ps),
        lambda ps: sum(g(p, "dosing")["with_build"] for p in ps),
    )
    ever = {"recent": ever_verified(recent), "earlier": ever_verified(base)}
    habit = gating_habit(ctx)
    b["ever_verified"], b["habit"] = ever, habit
    b["short_extra"] = [ever_text(ever, short=True), *([habit["text"]] if habit else [])]
    b["note"] += "; " + ever_text(ever) + ("; " + habit["text"] if habit else "")

    # the class C row reads the build on master after the merge, not the timing of the merge; this rate is not one
    # of the verdict's, so it does not count toward the overall word
    def unverified_on_master(p):
        o = g(p)
        if o["push_green"] is None:
            return (0, 0)
        return (o["push_failed"] + o["push_none"], o["push_green"] + o["push_failed"] + o["push_none"])

    m = rate_measure(MASTER_LABEL, recent, earlier, unverified_on_master, ctx)
    k, n = pooled(recent, unverified_on_master)
    m["short_extra"] = [f"{k} of {n} recent merges ({100 * k / n:.1f}%)" if n else "no recent merge with a build"]
    b["on_master"] = m
    return dimension(
        "gating",
        "Review and merge gating",
        [a, b],
        "Is each change approved by someone other than its author, and merged only after its required builds passed?",
        rules=ctx.rules,
    )


def change_risk(recent, earlier, ctx):
    def d(p):
        return (
            p["divergence"]["follow_up_by_area"]["dosing"]["fixed_within_7d"],
            p["divergence"]["follow_up_by_area"]["dosing"]["landings_changing_src"],
        )

    def touch(p):
        return (
            p["divergence"]["follow_up_by_area"]["dosing"]["landings_changing_src"],
            p["divergence"]["follow_up"]["landings_changing_src"],
        )

    exposure = rate_measure("Share of merges to shipped code that touch a dosing library", recent, earlier, touch, ctx)
    exposure["call"] = "context"
    exposure["note"] = "exposure, not quality: it does not enter the verdict"
    rate = rate_measure(
        "Dosing merges whose code needed a fix within 7 days",
        recent,
        earlier,
        d,
        ctx,
        areas=("dosing",),
        needs_follow_up=True,
    )
    split = library_split(recent, baseline(ctx.closed, recent))
    if split:
        rate["note"] += f"; {split}"
    together = rate_measure(
        "Dosing merges that rewrite existing dosing code and its tests together",
        recent,
        earlier,
        lambda p: (p["tests"]["dosing"]["rewrite_code_and_tests"], p["tests"]["dosing"]["rewrite_code"]),
        ctx,
    )
    # a class C figure, not part of the verdict: its call is kept for that section and the verdict sees context
    together["raw_call"], together["call"] = together["call"], "context"
    together["note"] = (
        ("share of the dosing merges that rewrite existing dosing code; it enters no verdict: " + together["note"])
        if together["note"]
        else "it enters no verdict"
    )
    return dimension(
        "risk",
        "Fixes needed in the dosing code",
        [rate, exposure, together],
        "Do the changes to the dosing libraries, where the clinical risk sits, need fixing soon after?",
        rules=ctx.rules,
    )


def windows(d, call, rules):
    """The comparisons behind a dimension's counted call: what the measures that give that call were compared with."""
    return list(dict.fromkeys(m["compared"] for m in d["measures"] if counted_call(m, rules) == call))


def say(dims, call, one, many, rules):
    """A sentence per group of the dimensions with the counted call, grouped by what their measures were compared with:
    the names, then one or many (is better than in, are worse than in), then the comparison."""
    groups = collections.defaultdict(list)
    for d in dims:
        if d["counted_call"] == call:
            groups[tuple(windows(d, call, rules))].append(d["label"].lower())
    return " ".join(
        f"{names_text(ns).capitalize()} {one if len(ns) == 1 else many} " + " and ".join(w) + "."
        for w, ns in groups.items()
    )


def overall(dims, rules):
    """One line from the dimension calls that count (counted_call): worse in two or more dimensions is getting worse;
    worse in one is worse in that dimension, not getting worse overall; better in more than half of the compared
    dimensions and worse in none is getting better; otherwise holding, naming any dimension that is better. Each
    sentence names what the measures behind it were compared with. A dimension with too small a sample is named and
    left out of the compared dimensions. A mixed dimension is named and counts as compared but as neither better nor
    worse, so it makes getting better harder to reach, because a dimension that moved both ways is not evidence that
    the work improved. A call that fails the busy-week check is named as not counted unless rules.busy_fail_counts."""
    by = collections.defaultdict(list)
    for d in dims:
        by[d["counted_call"]].append(d["label"].lower())
    compared = len(dims) - len(by["small"])
    worse, better = by["worse"], by["better"]

    def is_better():
        return say(dims, "better", "is better than in", "are better than in", rules)

    if len(worse) >= 2:
        word, text = "worse", say(dims, "worse", "is worse than in", "are worse than in", rules)
    elif worse:
        word, text = (
            "one_worse",
            " ".join(
                [say(dims, "worse", "is worse than in", "are worse than in", rules), *([is_better()] if better else [])]
            ),
        )
    elif better and 2 * len(better) > compared:
        word, text = "better", f"{is_better()} No area got worse."
    elif better:
        word, text = "holding", f"{is_better()} The rest is within the noise."
    elif compared:
        word, text = "holding", "No area changed beyond the noise."
    else:
        word, text = "small", "Too little activity in the compared months to say."
    if by["mixed"]:
        text += f" {names_text(by['mixed']).capitalize()} moved both ways. Read the measures."
    for call in ("worse", "better"):
        # by the measures, not the dimension call: a dimension that is mixed on its raw calls can count as the other
        # call
        dropped = [
            d["label"].lower()
            for d in dims
            if d["counted_call"] != call
            and any(m["call"] == call and counted_call(m, rules) != call for m in d["measures"])
        ]
        if dropped:
            text += (
                f" {names_text(dropped).capitalize()} {'is' if len(dropped) == 1 else 'are'} {call} on a call that "
                f"would not hold in busy weeks, so {'it does' if len(dropped) == 1 else 'they do'} not count."
            )
    if by["small"]:
        text += f" Not judged, not enough data: {names_text(by['small'])}."
    return {"word": word, "text": text}


def verdict(weekly, surv, ctx, test_lines_at=None):
    """The last VERDICT_WEEKS closed weeks against the VERDICT_WEEKS before them for a level, and against the
    BASELINE_WEEKS before them for a rate (the share of PRs naming no issue keeps the adjacent weeks). A week is closed
    when the seven days of follow-up after it have passed, so every landing in both windows has had its full chance of a
    fix. ctx holds the complete weeks of the series, from which the rates' dispersion and trend are estimated, and the
    rules."""
    closed = [k for k, p in weekly.items() if p["divergence"]["follow_up"]["complete"]]
    recent_keys, earlier_keys = closed[-VERDICT_WEEKS:], closed[-2 * VERDICT_WEEKS : -VERDICT_WEEKS]
    if len(earlier_keys) < VERDICT_WEEKS:
        sys.exit(f"the verdict needs {2 * VERDICT_WEEKS} complete weeks; start the weeks earlier with --weekly-since")
    recent, earlier = [weekly[k] for k in recent_keys], [weekly[k] for k in earlier_keys]
    dims = [
        defects(recent, earlier, ctx),
        churn(recent, earlier, ctx, surv["cohorts"], list(surv["cohorts"]), test_lines_at),
        structure(recent[-1]["shape"], earlier[-1]["shape"], recent[-2]["shape"], ctx.rules),
        conformance(recent, earlier, ctx),
        review_gating(recent, earlier, ctx),
        change_risk(recent, earlier, ctx),
    ]

    def span(ps):
        return {"start": ps[0]["start"], "end": ps[-1]["end"]}

    base = baseline(ctx.closed, recent)
    return {
        "recent": recent_keys,
        "earlier": earlier_keys,
        "recent_span": span(recent),
        "earlier_span": span(earlier),
        "baseline_span": span(base),
        "baseline_weeks": len(base),
        "dimensions": dims,
        "overall": overall(dims, ctx.rules),
    }


# units and class C support

PUBLIC_KINDS = ("function", "type", "union_case", "member")


def public_count(decls):
    """The public declarations of the kinds the report counts, from a count per kind."""
    return sum(decls.get(k, 0) for k in PUBLIC_KINDS)


def canonical(snaps):
    """The display name of each library across the history: the short name as the latest snapshot spells it, so
    GenOrder at an old commit and GenORDER now are one library."""
    names = {}
    for snap in snaps:
        for lib in snap["libraries"].values():
            names[lib["short"].lower()] = lib["short"]
    return names


def unit_order(names):
    """Dosing libraries first, in the order the report uses elsewhere, then the rest by name."""
    dosing = [d for d in DOSING_SHORT if d in names]
    return dosing + sorted(n for n in names if n not in dosing)


def module_summary(rows):
    """The module-level figures over a set of shipped files: how many, how many have a signature file, the 50th, 90th
    and largest fan-in and fan-out, and the files with a function nested more than units.DEEP levels."""
    if not rows:
        return None
    fo, fi = [r["fan_out"] for r in rows], [r["fan_in"] for r in rows]
    return {
        "modules": len(rows),
        "fsi": sum(r["fsi"] for r in rows),
        "fan_out_p50": units.percentile(fo, 0.5),
        "fan_out_p90": units.percentile(fo, 0.9),
        "fan_out_max": max(fo),
        "fan_in_p50": units.percentile(fi, 0.5),
        "fan_in_p90": units.percentile(fi, 0.9),
        "fan_in_max": max(fi),
        "with_deep": sum(r["deep"] > 0 for r in rows),
    }


def unit_period(snap, names):
    """The units at the end of one period: per library, the module-level summary per library and overall, the
    dependency rule's recorded violations, and the third-party packages."""
    libs = {}
    for lib in snap["libraries"].values():
        key = names[lib["short"].lower()]
        decls, docs = lib["decls"], lib["documented"]
        libs[key] = dict(
            {
                k: lib[k]
                for k in (
                    "files",
                    "fsi",
                    "has_fsi",
                    "modules",
                    "types",
                    "fan_in",
                    "fan_out",
                    "allowances",
                    "module_edges",
                    "module_edges_cross",
                    "test_files",
                    "test_lines",
                    "tests",
                    "public_functions",
                    "unnamed_functions",
                    "functions",
                    "depth_max",
                    "deep",
                    "branches_p50",
                    "branches_p90",
                    "branches_max",
                )
            },
            public=public_count(decls),
            public_documented=public_count(docs),
            decls=decls,
            documented=docs,
            refs=[names.get(units.short(r).lower(), units.short(r)) for r in lib["refs"]],
        )
    by_lib = collections.defaultdict(list)
    for r in snap["modules"].values():
        by_lib[names.get(units.short(r["library"]).lower(), units.short(r["library"]))].append(r)
    for key, rows in by_lib.items():
        if key in libs:
            libs[key]["module_summary"] = module_summary(rows)
    return {
        "libraries": libs,
        "modules": module_summary(list(snap["modules"].values())),
        "allowances": snap["allowances_total"],
        "trace_id_test_lines": snap["trace_id_test_lines"],
        "soup": classc.soup_summary(snap["soup"]),
        "libraries_total": len(libs),
        "libraries_with_fsi": sum(lib["has_fsi"] for lib in libs.values()),
    }


def unit_rows_now(snap, names):
    """Every shipped file at the last landing with its module-level figures, dosing libraries first."""
    order = {n: k for k, n in enumerate(unit_order(set(names.values())))}
    rows = []
    for f, r in snap["modules"].items():
        lib = names.get(units.short(r["library"]).lower(), units.short(r["library"]))
        decls, docs = r["decls"], r["documented"]
        rows.append(
            dict(
                file=f,
                library=lib,
                fsi=r["fsi"],
                public=public_count(decls),
                public_documented=public_count(docs),
                **{
                    k: r[k]
                    for k in (
                        "modules",
                        "types",
                        "fan_in",
                        "fan_out",
                        "fan_out_cross",
                        "allowances",
                        "functions",
                        "depth_max",
                        "deep",
                        "branches_p50",
                        "branches_p90",
                        "branches_max",
                    )
                },
            )
        )
    rows.sort(key=lambda r: (order.get(r["library"], 99), r["file"]))
    return rows


def coverage_at(data, hi):
    """The coverage of the last commit of the branch at or before a moment that the coverage job measured: its commit,
    the day it landed and its figures; None when no measured commit landed by then."""
    landed = {landing["hash"]: utc(landing["landed"]) for landing in data["landings"]}
    measured = [s for s in data["coverage"] if s in landed and landed[s] < hi]
    if not measured:
        return None
    s = max(measured, key=landed.get)
    return dict(sha=s, landed=f"{landed[s]:%Y-%m-%d}", at=landed[s], **data["coverage"][s])


def coverage_libraries(c, names):
    """The coverage per library, by the library's display name: lines covered, lines measured, branches covered and
    branches measured."""
    return {names.get(units.short(p).lower(), units.short(p)): fig for p, fig in c["packages"].items()}


def period_coverage(data, p, names):
    """The coverage of the last measured commit in the period p, by library; None when that commit landed before the
    period began, which reads as not measured."""
    lo, hi = date_of(p["start"]), date_of(p["end"])
    c = coverage_at(data, hi)
    return (
        {"sha": c["sha"], "landed": c["landed"], "libraries": coverage_libraries(c, names)}
        if c and c["at"] >= lo
        else None
    )


def latest_coverage(c, data, names):
    """The coverage c of the last measured merge by library, with the libraries no test loads and the number of commits
    measured; None when no commit was measured."""
    return c and {
        "sha": c["sha"],
        "landed": c["landed"],
        "run": c["run"],
        "libraries": coverage_libraries(c, names),
        "unmeasured": [names.get(units.short(p).lower(), units.short(p)) for p in c["unmeasured"]],
        "commits_measured": len(data["coverage"]),
    }


def issue_mapping(data, order, names):
    """The libraries each problem report maps to, among the libraries of the current tree in order."""
    # only the libraries of the current tree: the projects of 2023 had names such as Server and Client, which an
    # issue uses as ordinary words
    current = set(order)

    def lib_of(f):
        return names.get(units.short(f.split("/")[1]).lower()) if is_shipped(f) and f.count("/") >= 2 else None

    return classc.map_issues(
        data["bugs"],
        data["prs"],
        data["landings"],
        lambda f: lib_of(f) if lib_of(f) in current else None,
        sorted(current),
    )


def class_c_period(data, mapping, trace, p):
    """The problem reports and the traceability identifiers of the period p."""
    lo, hi = date_of(p["start"]), date_of(p["end"])
    return {
        "problems": classc.issue_period(data["bugs"], mapping, lo, hi),
        "trace": classc.trace_period(data["commits"], trace, lo, hi),
    }


def class_c(data, mapping, trace, offline, last_snap):
    """Problem reports, traceability identifiers and the third-party inventory over the whole history."""
    issues = data["bugs"]
    by_lib = collections.Counter(lib for m in mapping.values() for lib in m["libraries"])
    method = collections.Counter(m["method"] for m in mapping.values())
    return {
        "issues": {
            "total": len(issues),
            "open": sum(i["state"] == "OPEN" for i in issues),
            "reopened": sum(bool(i["reopens"]) for i in issues),
            "mapped_by_pr": method["pr"],
            "mapped_by_scope": method["scope"],
            "mapped_by_text": method["text"],
            "mapped": sum(bool(m["libraries"]) for m in mapping.values()),
            "with_closing_pr": sum(bool(i["prs"]) for i in issues),
            "by_library": dict(by_lib),
            "fetched": not offline,
        },
        "trace": {
            "commits_with_id": len(trace),
            "ids": sorted({x for v in trace.values() for x in v}),
            "test_lines_with_id": last_snap["trace_id_test_lines"],
        },
        "soup": dict(
            classc.soup_summary(last_snap["soup"]),
            inventory=last_snap["soup"]["packages"],
            unpinned_refs=last_snap["soup"]["unpinned"],
        ),
    }


# is the code getting harder to manage

MANAGE_MONTHS = (6, 3, 1)  # month ends looked back to, beside the end of the last full week


def month_label(n, p):
    """The column label of a month end n months before the last one, with its date: 6 months ago, 31 May."""
    end = date_of(p["end"]) - dt.timedelta(days=1)
    return f"{f'{n} months ago' if n > 1 else 'Last month end'}, {end.day} {end:%b}"


def week_label(p):
    """The column label of the end of the last full week, with the date of its last day."""
    end = date_of(p["end"]) - dt.timedelta(days=1)
    return f"End of last week, {end.day} {end:%b}"


def table_points(result):
    """The month ends MANAGE_MONTHS back and the end of the last full week, as (column label, period), with the keys
    of the months and weeks that have a shape and units. n months back counts from the last month end, so the six
    months span six months of code."""
    mk = [k for k, p in result["monthly"].items() if p.get("shape") and p.get("units")]
    wk = [k for k, p in result["weekly"].items() if p.get("shape") and p.get("units")]

    def month(n):
        return result["monthly"][mk[-1 - n if n > 1 else -1]]

    points = [(month_label(n, month(n)), month(n)) for n in MANAGE_MONTHS if len(mk) > n] + [
        (week_label(result["weekly"][wk[-1]]), result["weekly"][wk[-1]])
    ]
    return mk, wk, points


def ratio(a, b):
    return a / b if b else None


def lib_sum(p, key):
    """A units figure summed over the libraries of a period."""
    return sum(lib.get(key) or 0 for lib in p["units"]["libraries"].values())


def step_call(v1, v0, unit, worse, rules):
    """The call of a table level against the fixed steps: one point for a share of 10% or more, 10% of the earlier
    value otherwise, as a count moves; one point would never fire on a small share."""
    point = unit == "share" and v0 is not None and v0 >= 0.1
    return level_call(
        v1, v0, rules.repeat_step if point else rules.level_step, worse, relative=not point, persist=rules.level_persist
    )


# the words of the manageability and class C tables for the calls of level_call and rate_call
MANAGE_WORDS = {"better": "easier", "worse": "harder", "holding": "no change", "small": "not enough data"}
CLASS_C_WORDS = {"better": "stronger", "worse": "weaker", "holding": "no change", "small": "not enough data"}
# a rate that was not called could not be told from chance, which is not the same as holding still
CLASS_C_RATE_WORDS = dict(CLASS_C_WORDS, holding="no detectable change")


def manageability(result, rules):
    """Whether the code is getting harder to work on: the structure figures already measured (file size, nesting,
    repeated code, coupling between modules, dependency-rule exceptions, tests, documentation), at the month ends six,
    three and one month back and at the end of the last full week. Each is an exact count of the code, so a change is
    called against a fixed step, the same as the verdict's levels: 10% of the earlier value for a count, a ratio or a
    share under 10%, one point for a larger share. The call compares now with six months back. A share whose total grew
    by more than rules.dilution_growth over those months is called on its count (see diluted), and each share is shown
    with the count it is made of. It enters no verdict."""
    _, _, points = table_points(result)
    top = max(result["units"]["modules"], key=lambda r: r["fan_in"])
    # the label, how to show it, which way is harder, the figure, a note, a short name for the summary line, and for a
    # share the count and the total it is made of with what the total counts and whether the total rises by itself
    # (the module count rises with file splits, so a share of modules is called as a share)
    measures = [
        ("Code lines", "count", None, lambda p: p["shape"]["code_lines"], "size, for context", "", None),
        (
            "Files over 1,000 code lines",
            "count",
            "up",
            lambda p: p["shape"]["files_over_1000"],
            "",
            "very large files",
            None,
        ),
        (
            "File size, 90th percentile, code lines",
            "count",
            "up",
            lambda p: p["shape"]["p90_file"],
            "",
            "file size",
            None,
        ),
        (
            "Functions nested more than four levels",
            "share",
            "up",
            lambda p: ratio(lib_sum(p, "deep"), lib_sum(p, "functions")),
            "share of all functions",
            "deep nesting",
            (lambda p: (lib_sum(p, "deep"), lib_sum(p, "functions")), "functions", False),
        ),
        (
            "Code in a repeated six-line block",
            "share",
            "up",
            lambda p: ratio(p["shape"]["repeated_lines"], p["shape"]["code_lines"]),
            "copy and paste",
            "repeated code",
            (lambda p: (p["shape"]["repeated_lines"], p["shape"]["code_lines"]), "code", False),
        ),
        (
            "Modules a module uses, 90th percentile",
            "count",
            "up",
            lambda p: p["units"]["modules"]["fan_out_p90"],
            "how many other modules a busy module depends on",
            "dependencies per module",
            None,
        ),
        (
            "Share of modules that use the most-used module",
            "share",
            "up",
            lambda p: ratio(p["units"]["modules"]["fan_in_max"], p["units"]["modules"]["modules"]),
            f"how far a change to the most shared module reaches; now {top['file'].removeprefix('src/Informedica.')}",
            "reach of the most shared module",
            (lambda p: (p["units"]["modules"]["fan_in_max"], p["units"]["modules"]["modules"]), "modules", True),
        ),
        (
            "Dependency-rule exceptions",
            "count",
            "up",
            lambda p: p["units"]["allowances"],
            "known breaks of the layering rule; counted only since the rule check existed",
            "dependency-rule exceptions",
            None,
        ),
        (
            "Test lines per code line",
            "ratio",
            "down",
            lambda p: ratio(p["shape"]["test_lines"], p["shape"]["code_lines"]),
            "",
            "amount of test code",
            None,
        ),
        (
            "Public functions no test names directly",
            "share",
            "up",
            lambda p: ratio(lib_sum(p, "unnamed_functions"), lib_sum(p, "public_functions")),
            "share of public functions; a function tested only through its callers counts here",
            "functions without a direct test",
            (lambda p: (lib_sum(p, "unnamed_functions"), lib_sum(p, "public_functions")), "public functions", False),
        ),
        (
            "Public declarations without a /// comment",
            "share",
            "up",
            lambda p: ratio(p["shape"]["undocumented"], p["shape"]["public_declarations"]),
            "",
            "undocumented code",
            (lambda p: (p["shape"]["undocumented"], p["shape"]["public_declarations"]), "public declarations", False),
        ),
    ]
    rows = []
    for label, unit, worse, get, note, short, parts in measures:
        vals = [get(p) for _, p in points]
        call = "context" if worse is None else MANAGE_WORDS[step_call(vals[-1], vals[0], unit, worse, rules)]
        counts, dil, share_call = None, None, None
        if parts:
            fn, noun, rises_alone = parts
            counts = [fn(p) for _, p in points]
            (k1, n1), (k0, n0) = counts[-1], counts[0]
            dil = None if rises_alone else diluted(k1, n1, k0, n0, worse, rules=rules)
            if dil:
                share_call = call
                call = MANAGE_WORDS[dil["count_call"]] if rules.diluted_uses_count else call
                note = "; ".join(x for x in (note, dilution_text(dil, noun, k1, k0, n1, n0)) if x)
            elif rises_alone:
                note = "; ".join(
                    x for x in (note, f"the count of {noun} rises with file splits, so the share is called") if x
                )
        rows.append(
            {
                "label": label,
                "short": short,
                "unit": unit,
                "note": note,
                "values": vals,
                "call": call,
                "counts": counts,
                "dilution": dil,
                "share_call": share_call,
            }
        )

    def pick(c):
        return [r["short"] for r in rows if r["call"] == c]

    harder, easier = pick("harder"), pick("easier")
    return {
        "points": [name for name, _ in points],
        "rows": rows,
        "harder": harder,
        "easier": easier,
        "modules": [p["units"]["modules"]["modules"] for _, p in points],
    }


# does the evidence for a class C case get stronger

# the verdict's rates that bear on a class C case, with what each one shows; the verdict's call is reused as it is
CLASS_C_RATES = (
    (
        "Dosing merges whose code needed a fix within 7 days",
        "changes to the clinical code that needed repair soon "
        "after; problem resolution and risk control, clauses 9 and 7, unverified",
        "dosing fixes",
    ),
    (
        "Merges to shipped code that also rewrite existing tests",
        "a test changed with the code it checks no longer "
        "checks that code independently; verification, clauses 5.5 to 5.7, unverified",
        "independent tests",
    ),
    (
        "Dosing merges that rewrite existing dosing code and its tests together",
        "such a merge is checked only by "
        "tests that changed with it: right for an intended change of behaviour, but for a refactor no fixed test shows "
        "the behaviour was kept; regression testing of a change, clauses 5.7 and 9.7, unverified",
        "dosing rewrites checked by unchanged tests",
    ),
    (
        "Merged PRs with no approval from someone other than the author",
        "a change reviewed by someone other than "
        "its author before it is accepted; change control, clause 8.2, and design review, ISO 13485 7.3, unverified",
        "independent review",
    ),
    (
        MASTER_LABEL,
        "the merged code verified by the required builds on master, failed or missing; a merge made before its PR "
        "builds passed is counted by the verdict's gating rate instead; verification, clause 5.5, unverified",
        "verified on master",
    ),
    (
        "Pull requests naming no issue or plan",
        "each change traced to the issue it answers; change control, clause 8.2, unverified",
        "changes traced to an issue",
    ),
)


# a class C rate that reads as absent when the share of recent changes missing the practice is at least this
ABSENT_WHEN = {"Merged PRs with no approval from someone other than the author": 0.95}


def class_c_alignment(result, rules):
    """Whether the evidence a software safety class C case can draw on is getting stronger: the figures of the
    report that bear on an IEC 62304 activity, as levels at the dates of the manageability table and as the verdict's
    rates with the verdict's calls. A level is called against the earliest date it has a value at, with the steps of
    the manageability table; a level that is zero at every date is called not started. Context rows enter no call.
    Nothing here is a statement of conformity: it says which way the measurable evidence moves."""
    mk, wk, points = table_points(result)
    # a figure counted over a window takes the month for a month end and the last VERDICT_WEEKS weeks for the end of
    # the last week, so the last column does not rest on a single week
    windows = [[p] for _, p in points[:-1]] + [[result["weekly"][k] for k in wk[-VERDICT_WEEKS:]]]

    def traced_parts(ps):
        return (sum(p["trace"]["with_id"] for p in ps), sum(p["trace"]["commits"] for p in ps))

    def traced(ps):
        return ratio(*traced_parts(ps))

    def unnamed_parts(p):
        return (lib_sum(p, "unnamed_functions"), lib_sum(p, "public_functions"))

    def reports(key):
        return lambda p, ps: sum(x["problems"][key] for x in ps) if all(x.get("problems") for x in ps) else None

    # the label, how to show it, which way is weaker (None for context), the figure at a point and its window, the
    # activity it supports, a short name for the summary line, and for a share the count and total it is made of
    levels = [
        (
            "Commits naming a requirement or risk control",
            "share",
            "down",
            lambda p, ps: traced(ps),
            "requirements traced to the change; clauses 5.1.1 and 7.3.3, unverified",
            "traceability of changes",
            lambda p, ps: traced_parts(ps),
        ),
        (
            "Test lines naming a requirement or risk control",
            "count",
            "down",
            lambda p, ps: p["units"]["trace_id_test_lines"],
            "requirements traced to their tests; clause 5.7.4, unverified",
            "traceability of tests",
            None,
        ),
        (
            "Dependency-rule exceptions",
            "count",
            "up",
            lambda p, ps: p["units"]["allowances"],
            "known breaks of the layering rule; architecture and its segregation, clause 5.3, unverified",
            "dependency-rule exceptions",
            None,
        ),
        (
            "Public functions no test names directly",
            "share",
            None,
            lambda p, ps: ratio(lib_sum(p, "unnamed_functions"), lib_sum(p, "public_functions")),
            "a function tested only through its callers counts here; how much is tested, not how well, so this is "
            "context; unit verification, clause 5.5, unverified",
            "",
            lambda p, ps: unnamed_parts(p),
        ),
        (
            "Test lines per code line",
            "ratio",
            None,
            lambda p, ps: ratio(p["shape"]["test_lines"], p["shape"]["code_lines"]),
            "the amount of test code, not "
            "whether it catches a fault: a sample of 56 mutants in two GenORDER files killed 5, so this is context; "
            "unit verification, clause 5.5, unverified",
            "",
            None,
        ),
        (
            "Script package references with no fixed version",
            "count",
            "up",
            lambda p, ps: p["units"]["soup"]["unpinned"],
            "a later restore can bring in another package; SOUP identification, clause 8.1.2, unverified",
            "pinned script packages",
            None,
        ),
        (
            "Third-party packages pinned",
            "count",
            None,
            lambda p, ps: p["units"]["soup"]["packages"],
            "the SOUP list, for context",
            "",
            None,
        ),
        (
            "Problem reports open at the end",
            "count",
            None,
            lambda p, ps: p["problems"]["open_at_end"] if p.get("problems") else None,
            "issues labelled bug; more reports can mean more use rather than worse code, so this is context",
            "",
            None,
        ),
        (
            "Problem reports opened",
            "count",
            None,
            reports("opened"),
            "all issues labelled bug, opened in the month, or in the last 4 weeks for the last column; most are work "
            "tickets opened and closed within hours by the developer, so this is context",
            "",
            None,
        ),
        (
            "Likely reported problems opened",
            "count",
            None,
            reports("reported"),
            f"those of them still open or open longer than {classc.REPORT_HOURS} hours, most likely a problem someone "
            f"met "
            f"and not a work ticket; an upper bound, as still open issues younger than that count; opened in the "
            f"month, or "
            f"in the last 4 weeks for the last column",
            "",
            None,
        ),
    ]
    rows = []
    for label, unit, weaker, get, note, short, parts in levels:
        vals = [get(p, ps) for (_, p), ps in zip(points, windows)]
        counts = [parts(p, ps) for (_, p), ps in zip(points, windows)] if parts else None
        seen = [(i, x) for i, x in enumerate(vals) if x is not None]
        since = None
        if weaker is None:
            call = "context"
        elif seen and all(x == 0 for _, x in seen):
            call = "not started"
        elif not seen:
            call = "not enough data"
        else:
            first, v0 = seen[0]
            if first:
                # a figure measured only recently is compared with the first month end that has it, not with the
                # first column that does
                month = next((p for p in (result["monthly"][k] for k in mk) if get(p, [p]) is not None), None)
                if month:
                    v0 = get(month, [month])
                    end = date_of(month["end"]) - dt.timedelta(days=1)
                    since = f"{end.day} {end:%b}"
            if len(seen) < 2 and not since:
                call = "not enough data"
            else:
                call = CLASS_C_WORDS[step_call(vals[-1], v0, unit, weaker, rules)]
        rows.append(
            {
                "label": label,
                "short": short,
                "unit": unit,
                "note": note,
                "values": vals,
                "call": call,
                "since": since,
                "counts": counts,
            }
        )
    measures = {m["label"]: m for d in result["verdict"]["dimensions"] for m in d["measures"]}
    # the rate of the build on master rides on the gating measure, outside the verdict
    measures.update({x["on_master"]["label"]: x["on_master"] for x in list(measures.values()) if "on_master" in x})

    # the call as the verdict counts it, so a rate that would not hold in busy weeks is not read as a change here either
    def raw(m):
        return m["raw_call"] if "raw_call" in m else counted_call(m, rules)

    rates = [
        {
            "label": label,
            "short": short,
            "note": note,
            "unit": "rate",
            "measure": measures[label],
            "recent": measures[label]["recent"],
            "earlier": measures[label]["earlier"],
            "call": CLASS_C_RATE_WORDS.get(raw(measures[label]), raw(measures[label])),
        }
        for label, note, short in CLASS_C_RATES
        if label in measures
    ]
    # a practice the rate says is missing from nearly every recent change is absent, whatever its direction: a test of
    # change cannot see a level that has stayed at the floor
    for r in rates:
        if (
            r["label"] in ABSENT_WHEN
            and r["recent"]["n"]
            and r["recent"]["k"] / r["recent"]["n"] >= ABSENT_WHEN[r["label"]]
        ):
            r["call"] = "absent"

    def pick(c):
        return [r["short"] for r in rows + rates if r["call"] == c]

    return {
        "points": [name for name, _ in points],
        "rows": rows,
        "rates": rates,
        "stronger": pick("stronger"),
        "weaker": pick("weaker"),
        "not_started": pick("not started"),
        "absent": pick("absent"),
    }


def tracks_remote(ref):
    """Whether ref names a remote-tracking branch, which git fetch moves, rather than a commit or a local branch."""
    try:
        return git("rev-parse", "--symbolic-full-name", ref).strip().startswith("refs/remotes/")
    except GitError:
        return False


def stale_fetch(ref, now, last_commit, offline):
    """A warning, printed and returned for metrics.json, when an online run measures a branch whose last commit is more
    than STALE_BRANCH older than the run: the branch was probably not fetched first. An offline run never warns, and
    neither does a ref that is not a remote-tracking branch, a commit pinned on purpose or a local branch."""
    if offline or now - last_commit <= STALE_BRANCH or not tracks_remote(ref):
        return []
    text = (
        f"the last commit of {ref} is from {last_commit:%Y-%m-%d %H:%M} UTC, {(now - last_commit).days} days "
        f"before this run: run git fetch first, or the newest merges are missing"
    )
    print(f"warning: {text}", file=sys.stderr)
    return [text]


def date_of(s):
    return dt.datetime.fromisoformat(s).replace(tzinfo=UTC)


def closed_weeks(ps):
    """The weeks of ps whose seven days of follow-up have passed."""
    return [p for p in ps if p["divergence"]["follow_up"]["complete"]]


def with_expected(month, lo, closed):
    """The month with its expected 7-day rate per area, at the rate of the BASELINE_WEEKS closed weeks that end by
    lo, the month's start; None for an area whose base has too few merges."""
    base = [p for p in closed if date_of(p["end"]) <= lo][-BASELINE_WEEKS:]

    def expected(area):
        seen = sum(p["divergence"]["follow_up_by_area"][area]["landings_changing_src"] for p in base)
        # a base with few merges in the area gives a rate too noisy to compare a month with
        e = expected_fixes([month], base, (area,)) if len(base) == BASELINE_WEEKS and seen >= 2 * SMALL_N else None
        return e and e["rate"]

    by_area = month["divergence"]["follow_up_by_area"]
    return {
        **month,
        "divergence": {
            **month["divergence"],
            "follow_up_by_area": {
                **by_area,
                **{area: {**by_area[area], "expected_7d": expected(area)} for area in ("dosing", "other")},
            },
        },
    }


def main():
    a = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    a.add_argument("--ref", default="origin/master")
    a.add_argument("--weekly-since", default="2026-08-03")
    a.add_argument("--monthly-since", default="2023-01-01")
    a.add_argument("--offline", action="store_true", help="use the cached PRs, call no gh")
    args = a.parse_args()

    now = dt.datetime.now(UTC)
    weekly_since, monthly_since = date_of(args.weekly_since), date_of(args.monthly_since)
    since = min(weekly_since, monthly_since)
    try:
        sha = git("rev-parse", args.ref).strip()
    except GitError as e:
        sys.exit(f"unknown ref {args.ref}: {e}")
    if args.offline and not os.path.isdir(os.path.join(OUT, "cache", "prs")):
        sys.exit("--offline needs the cache of an earlier online run, and out/cache holds none yet")
    try:
        # in the order of the reads, so a failed coverage listing leaves the PR, build and issue caches refreshed
        found = collect(args.ref, since, now, args.offline)
        # only the PRs whose merge commit is on the measured ref, so a pinned commit is not credited with later merges
        on_ref = {landing["hash"] for landing in found["landings"]}
        found["prs"] = {n: p for n, p in found["prs"].items() if (p.get("mergeCommit") or {}).get("oid") in on_ref}
        # the problem reports, loaded before the periods so every week, the history included, counts those opened in it
        bugs, bugs_fetched = classc.bug_issues(args.offline), classc.fetched_at()
        cov, coverage_warnings = coverage.collect(args.offline)
        data = {**found, "bugs": bugs, "bugs_fetched": bugs_fetched, "coverage": cov}
    except GhError as e:
        sys.exit(str(e))
    last = max(data["landings"], key=lambda landing: utc(landing["landed"]))
    last_commit = utc(last["landed"])
    lag = follow_ups(data)
    warnings = stale_fetch(args.ref, now, last_commit, args.offline) + coverage_warnings
    # a month ends at the last full month before the branch's last commit; a week at the last full week before the
    # run, so a run on the morning the week ends counts that week whether or not anything was committed since midnight.
    # An offline run has no fresh fetch, so it keeps to the branch's last commit. A pinned commit or a local branch
    # also ends at its last commit, so a rerun of the same ref gives the same weeks
    as_of = last_commit if args.offline or not tracks_remote(args.ref) else max(now, last_commit)
    week_ends = {k: hi for k, _, hi in weeks(weekly_since, as_of)}
    week_shas = {k: snapshot_sha(data, hi) for k, hi in week_ends.items()}
    month_shas = {k: snapshot_sha(data, hi) for k, _, hi in months(monthly_since, last_commit)}
    blames = snapshots([s for s in week_shas.values() if s])
    shape = shapes([s for s in [*month_shas.values(), *week_shas.values()] if s])
    unit_snaps = units.snapshots([s for s in [*month_shas.values(), *week_shas.values(), last["hash"]] if s])
    names = canonical(unit_snaps.values())
    # the unit snapshot at the last merge, which the units, the class C figures and the module table read
    last_snap = unit_snaps[last["hash"]]
    order = unit_order(set(names.values()) & {names[lib["short"].lower()] for lib in last_snap["libraries"].values()})
    mapping = issue_mapping(data, order, names)
    trace = units.trace_commits(args.ref)
    # every week since the start of the monthly series, for the dispersion and trend of the rates; not reported
    history = [period(data, lo, hi, as_of, lag) for _, lo, hi in weeks(monthly_since, as_of)]
    ctx = Context(
        closed=closed_weeks(history),
        open=[p for p in history if not p["divergence"]["follow_up"]["complete"]],
        aligned=[
            closed_weeks(period(data, lo, hi, as_of, lag) for _, lo, hi in weeks(monthly_since, as_of, d))
            for d in range(7)
            if d != WEEK_START
        ],
        rules=DEFAULT_RULES,
    )

    def at_end(p, s):
        """What a period gets beside its own figures: the shape and the units of the code at its end commit s, its
        coverage, its problem reports and its traceability identifiers."""
        return {
            "shape": {"sha": s, **shape[s]} if s else None,
            "units": unit_period(unit_snaps[s], names) if s else None,
            "coverage": period_coverage(data, p, names),
            **class_c_period(data, mapping, trace, p),
        }

    def week(k, lo, hi):
        p, s = period(data, lo, hi, as_of, lag), week_shas[k]
        return {**p, "age": {"sha": s, **age(data, blames[s], hi)} if s else None, **at_end(p, s)}

    def month(k, lo, hi):
        p = period(data, lo, hi, last_commit, lag)
        return with_expected({**p, **at_end(p, month_shas[k])}, lo, ctx.closed)

    c = coverage_at(data, dt.datetime.max.replace(tzinfo=UTC))
    # the files of the measured commit: a file added after it has no coverage yet, not a file without code lines
    measured = set(git("ls-tree", "-r", "--name-only", c["sha"]).splitlines()) if c else set()
    result = {
        "ref": args.ref,
        "sha": sha,
        "last_commit": f"{last_commit:%Y-%m-%d %H:%M} UTC",
        "generated": f"{now:%Y-%m-%d %H:%M} UTC",
        "warnings": warnings,
        "weekly": {k: week(k, lo, hi) for k, lo, hi in weeks(weekly_since, as_of)},
        "monthly": {k: month(k, lo, hi) for k, lo, hi in months(monthly_since, last_commit)},
        "units": {
            "sha": last["hash"],
            "order": order,
            "now": unit_period(last_snap, names),
            "modules": [
                {**r, "coverage": c["files"].get(r["file"]) if c else None, "measured": r["file"] in measured}
                for r in unit_rows_now(last_snap, names)
            ],
            "deep_limit": units.DEEP,
            "coverage": latest_coverage(c, data, names),
        },
        "class_c": class_c(data, mapping, trace, args.offline, last_snap),
    }
    result = {**result, "manageability": manageability(result, DEFAULT_RULES)}
    surv = survival(data, month_shas, last["hash"], f"{last_commit:%Y-%m}")
    result = {
        **result,
        "survival": surv,
        "hotspots": {**hotspots(data, last["hash"], last_commit), "check": hotspot_check(data, last_commit)},
        "verdict": verdict(result["weekly"], surv, ctx, lambda d: test_lines_at(data, d)),
    }
    result = {**result, "class_c_alignment": class_c_alignment(result, DEFAULT_RULES)}
    os.makedirs(OUT, exist_ok=True)
    write_json(os.path.join(OUT, "metrics.json"), result, indent=1)
    write_text(os.path.join(OUT, "report.md"), digest(result))
    write_text(os.path.join(OUT, "report.html"), page(result))
    print(
        f"{len(result['weekly'])} weeks, {len(result['monthly'])} months -> {OUT}/report.html, report.md",
        file=sys.stderr,
    )


if __name__ == "__main__":
    main()
