"""Builds the series the verdict replays read: every week since 2023 at each of the seven week starts, and the shape
of the code at the end of each week of the report's own week start. Offline, from the cache and the git history, at
one commit: the ref given on the command line, origin/master by default.
The shapes come from the tool's own shape cache in out/cache.
Run: python3 -I series.py [ref]   (about 5 minutes the first time, seconds after)"""

import datetime as dt
import os
import pickle
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
MET = os.path.normpath(os.path.join(HERE, "..", ".."))  # tools/metrics
sys.path.insert(0, MET)
import collect as C  # noqa: E402, the tool is found through the path set above
import metrics as M  # noqa: E402

SINCE = dt.datetime(2023, 1, 1, tzinfo=M.UTC)


def with_shapes(weeks, data):
    """The weeks, each with the commit at its end and the shape of the code there, from the tool's own shape cache."""
    shas = [M.snapshot_sha(data, dt.datetime.fromisoformat(p["end"]).replace(tzinfo=M.UTC)) for p in weeks]
    shape = C.shapes([s for s in shas if s])
    return [{**p, "sha": s, "shape": {"sha": s, **shape[s]} if s else None} for p, s in zip(weeks, shas)]


def build(ref):
    """Every week since SINCE at each week start, from the cache at ref, with the shapes on the report's own weeks."""
    data = {**M.collect(ref, SINCE, dt.datetime.now(M.UTC), True), "bugs": M.classc.bug_issues(True)}
    lag = M.follow_ups(data)
    last = max(M.utc(landing["landed"]) for landing in data["landings"])

    def mk(d):
        return [M.period(data, lo, hi, last, lag) for _, lo, hi in M.weeks(SINCE, last, d)]

    others = {d: mk(d) for d in range(7) if d != M.WEEK_START}
    return {"ref": ref, "last": last, "main": with_shapes(mk(M.WEEK_START), data), "others": others}


def main():
    os.chdir(os.path.normpath(os.path.join(MET, "..", "..")))  # the repository root, where git runs
    ref = C.git("rev-parse", sys.argv[1] if len(sys.argv) > 1 else "origin/master").strip()
    out = build(ref)
    with open(os.path.join(HERE, "series.pkl"), "wb") as f:
        pickle.dump(out, f)
    print(len(out["main"]), "weeks", file=sys.stderr)


if __name__ == "__main__":
    main()
