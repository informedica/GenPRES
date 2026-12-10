"""Replays the verdict over its history, the check to run before changing a verdict default in metrics.py. Every
complete week since 2023 is taken in turn as the last week of the recent window, with the weeks, the week-to-week
variation and the survival cohorts the report would have had then (nothing after it), and the overall word is
counted per variant. A variant is a metrics.Rules record, so to judge a change add a variant made from
M.DEFAULT_RULES with dataclasses.replace and compare its counts with those of the current rules.
Needs series.pkl (python3 -I series.py) and out/metrics.json for the survival cohorts. metrics.json keeps the cohorts
of the last SURVIVAL_MONTHS months only, so the earlier positions are replayed without retention; the output says from
which position retention is known.
Run: python3 -I replay.py   (under a minute)"""

import collections
import dataclasses
import datetime as dt
import os
import pickle
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
MET = os.path.normpath(os.path.join(HERE, "..", ".."))  # tools/metrics
sys.path.insert(0, MET)
import metrics as M  # noqa: E402, the tool is found through the path set above
from collect import read_json  # noqa: E402

FOLLOW = dt.timedelta(days=7)
FIRST = M.BASELINE_WEEKS + 2 * M.VERDICT_WEEKS - 1  # the first position with a full baseline

# the rules each variant replays; "current" is the report's own
VARIANTS = {
    "current": M.DEFAULT_RULES,
    "busy calls count": dataclasses.replace(M.DEFAULT_RULES, busy_fail_counts=True),
    "no level persistence": dataclasses.replace(M.DEFAULT_RULES, level_persist=False),
}


def day(s):
    return dt.date.fromisoformat(s)


def known(month, at):
    """Whether a cohort's month-later snapshot exists at the date at: the end of the next month is not after it."""
    y, m = map(int, month.split("-"))
    nxt = dt.date(y + (m + 1 > 12), (m + 1 - 1) % 12 + 1, 1)
    after = dt.date(nxt.year + (nxt.month == 12), nxt.month % 12 + 1, 1)
    return after <= at


def known_cohorts(cohorts, at):
    """The survival cohorts whose month-later snapshot exists at the date at, leaving out the partial month."""
    return {m: c for m, c in cohorts.items() if known(m, at) and "1" in c["at"] and not c["partial"]}


def position(series, cohorts, i, rules):
    """The overall word under rules as of the close of week i of the main series, from what was known then."""
    main = series["main"]
    at = day(main[i]["end"]) + FOLLOW
    weekly = {p["start"]: p for p in main[: i + 1]}
    ctx = M.Context(
        closed=[p for p in weekly.values() if p["divergence"]["follow_up"]["complete"]],
        open=[],
        aligned=[[p for p in ps if day(p["end"]) + FOLLOW <= at] for ps in series["others"].values()],
        rules=rules,
    )
    surv = {"cohorts": known_cohorts(cohorts, at)}
    return M.verdict(weekly, surv, ctx)["overall"]["word"]


def runs(flags):
    """The number of runs of consecutive positions where the flag holds."""
    return sum(1 for k, f in enumerate(flags) if f and (k == 0 or not flags[k - 1]))


def report(series, cohorts, words, first, last):
    """The lines that print the counts of each variant, the position from which retention is known and the positions
    where a variant differs from the current rules."""
    main = series["main"]
    yield (
        f"{last - first + 1} positions, last weeks starting {main[first]['start']} to {main[last]['start']}, "
        f"series at {series['ref'][:10]}"
    )
    # the first position with a survival cohort known at its close; the positions before it have no retention
    with_retention = next(
        (i for i in range(first, last + 1) if known_cohorts(cohorts, day(main[i]["end"]) + FOLLOW)), None
    )
    if with_retention is None:
        yield "no position has retention: metrics.json holds no survival cohort known by the last position"
    elif with_retention > first:
        yield (
            f"retention from the position starting {main[with_retention]['start']}; the {with_retention - first} "
            f"positions before it are replayed without retention, because metrics.json keeps the survival cohorts of "
            f"the last {M.SURVIVAL_MONTHS} months"
        )
    yield f"{'variant':22s} {'worse in one or more':>22s} {'getting worse':>16s} {'better':>8s}"
    for name, ws in words.items():
        one = [w in ("worse", "one_worse") for w in ws]
        gw = [w == "worse" for w in ws]
        c = collections.Counter(ws)
        yield f"{name:22s} {sum(one):9d} ({runs(one):2d} runs) {sum(gw):7d} ({runs(gw):2d} runs) {c['better']:8d}"
        diff = [main[first + k]["start"] for k, (a, b) in enumerate(zip(words["current"], ws)) if a != b]
        if diff:
            more = " ..." if len(diff) > 8 else ""
            yield f"{'':22s} differs from current at {len(diff)}: {', '.join(diff[:8])}{more}"


def main():
    with open(os.path.join(HERE, "series.pkl"), "rb") as f:
        series = pickle.load(f)
    path = os.path.join(MET, "out", "metrics.json")
    if not os.path.exists(path):
        sys.exit(f"{path} is missing: run metrics.py first")
    cohorts = read_json(path)["survival"]["cohorts"]
    last = max(i for i, p in enumerate(series["main"]) if p["divergence"]["follow_up"]["complete"])
    words = {
        name: [position(series, cohorts, i, rules) for i in range(FIRST, last + 1)] for name, rules in VARIANTS.items()
    }
    for line in report(series, cohorts, words, FIRST, last):
        print(line)


if __name__ == "__main__":
    main()
