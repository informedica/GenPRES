"""Line and branch coverage per library and per shipped file, read from the Cobertura artifact of the coverage job in
.github/workflows/build.yml. That job has run on every build since 11 Nov 2026, but GitHub keeps its artifact for 7
days only, so each run of this tool reads the artifacts that still exist for pushes to master and keeps the figures in
its cache. The history therefore starts at the first run of this tool, less 7 days, and has a gap wherever two runs
were more than 7 days apart."""

import collections
import os
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

from collect import REPO_SLUG, GhError, gh, is_shipped, load, read_text, save

COVERAGE_VERSION = "1"
COVERAGE_FILE = f"coverage_v{COVERAGE_VERSION}.json"
ARTIFACT = "coverage"
BRANCH = "master"
CONDITION = re.compile(r"\((\d+)/(\d+)\)")
TREE = re.compile(r"/((?:src|tests)/.*)$")  # the repository path in the runner's absolute file name


def repo_path(filename):
    """The path of a file in the repository, from the absolute path on the runner: src/... or tests/...; None for a
    file outside both."""
    m = TREE.search(filename.replace("\\", "/"))
    return m.group(1) if m else None


def parse(paths):
    """Per package (an assembly) and per shipped file, the lines covered, the lines measured, the branches covered and
    the branches measured, over one or more Cobertura files. A line counts once however many classes and methods
    report it, which they do for closures and nested modules: covered when any report gave it a hit, with the most
    branches any report gave it."""
    lines = collections.defaultdict(dict)  # (package, file) -> line -> [hit, branches covered, branches]
    for path in paths:
        package = None
        for event, el in ET.iterparse(path, events=("start", "end")):
            if event == "start" and el.tag == "package":
                package = el.get("name")
            elif event == "end" and el.tag == "class":
                f = repo_path(el.get("filename", ""))
                if f:
                    seen = lines[(package, f)]
                    for ln in el.iter("line"):
                        n = int(ln.get("number"))
                        hit = int(ln.get("hits", "0")) > 0
                        bc = bv = 0
                        if ln.get("branch") == "True":
                            m = CONDITION.search(ln.get("condition-coverage", ""))
                            if m:
                                bc, bv = int(m.group(1)), int(m.group(2))
                        old = seen.get(n)
                        seen[n] = [hit, bc, bv] if old is None else [old[0] or hit, max(old[1], bc), max(old[2], bv)]
                el.clear()
    packages, files = collections.defaultdict(lambda: [0, 0, 0, 0]), {}
    for (package, f), seen in lines.items():
        fig = [
            sum(v[0] for v in seen.values()),
            len(seen),
            sum(v[1] for v in seen.values()),
            sum(v[2] for v in seen.values()),
        ]
        # only the assemblies of the repository, not FSharp.Core or a test project
        if package.startswith("Informedica.") and not package.endswith(".Tests"):
            packages[package] = [a + b for a, b in zip(packages[package], fig)]
        if is_shipped(f):
            files[f] = fig
    return dict(packages), files


UNMEASURED = re.compile(r"Not loaded by any test, so not measured:\s*(.*?)\.?\s*$", re.M)


def unmeasured(summary):
    """The assemblies the job's summary names as loaded by no test, from summary.md."""
    m = UNMEASURED.search(summary)
    return [s.strip() for s in m.group(1).split(",")] if m else []


def artifacts():
    """Every coverage artifact GitHub still holds for a push build of master: run id, artifact id, commit and the time
    the artifact was made, newest first."""
    out, page = [], 1
    while True:
        r = gh("api", f"repos/{REPO_SLUG}/actions/artifacts?name={ARTIFACT}&per_page=100&page={page}")
        batch = r["artifacts"]
        out += [
            {
                "run": a["workflow_run"]["id"],
                "artifact": a["id"],
                "sha": a["workflow_run"]["head_sha"],
                "created": a["created_at"],
            }
            # a pull request from a fork's master branch has its own head repository
            for a in batch
            if not a["expired"]
            and a["workflow_run"]["head_branch"] == BRANCH
            and a["workflow_run"]["head_repository_id"] == a["workflow_run"]["repository_id"]
        ]
        if len(batch) < 100:
            return out
        page += 1


def download(run):
    """The figures of one run's coverage artifact; raises GhError when the download fails."""
    d = tempfile.mkdtemp(prefix="coverage-")
    try:
        r = subprocess.run(
            ["gh", "run", "download", str(run), "-R", REPO_SLUG, "-n", ARTIFACT, "-D", d],
            capture_output=True,
            text=True,
        )
        if r.returncode:
            raise GhError(f"gh run download {run} failed: {r.stderr.strip()[:300]}")
        xmls = [os.path.join(p, f) for p, _, fs in os.walk(d) for f in fs if f.endswith(".cobertura.xml")]
        if not xmls:
            raise GhError(f"run {run}: the coverage artifact holds no Cobertura file")
        summary_path = os.path.join(d, "summary.md")
        summary = read_text(summary_path)
        packages, files = parse(xmls)
        return {"packages": packages, "files": files, "unmeasured": unmeasured(summary)}
    finally:
        shutil.rmtree(d, ignore_errors=True)


def collect(offline):
    """The coverage of every commit of master read so far, keyed by commit: the run, the time of the artifact, the
    figures per package and per shipped file. Online, the artifacts GitHub still holds are read first; a commit
    already in the cache is not read again, and a run that fails to download is left for the next run of the tool and
    returned as a warning."""
    cache, warnings = load(COVERAGE_FILE, {}), []
    if offline:
        return cache, warnings
    found = [a for a in artifacts() if a["sha"] not in cache]
    # one artifact per commit: a rerun of the same commit measures the same tree
    latest = {}
    for a in sorted(found, key=lambda a: a["created"]):
        latest[a["sha"]] = a
    if latest:
        print(f"coverage: {len(latest)} new artifacts to read", file=sys.stderr)
        for a in latest.values():
            try:
                cache[a["sha"]] = dict(run=a["run"], created=a["created"], **download(a["run"]))
            except GhError as e:
                print(f"coverage: {e}", file=sys.stderr)
                warnings.append(f"coverage of {a['sha'][:10]} not read: {e}")
                continue
            save(COVERAGE_FILE, cache)
    return cache, warnings
