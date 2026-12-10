"""Collect the raw history the weekly and monthly metrics are computed from, with a cache under out/cache.

From git: every landing on the reference branch (a PR merge or a commit pushed directly, which is what a first-parent
walk gives), with its lines changed against its first parent; every non-merge commit with its date and its files; for
every fix commit, the commits that introduced the shipped lines it changes, found by blame; for every landing that
changes a test file, which existing test lines it moved and which it rewrote; the shape of the code at any commit
asked for; the shipped lines written per month and, at any commit asked for, which commit each shipped line comes
from. From gh: every merged PR, its reviews, and the check runs on its commits and its merge commit.

Nothing here reads a Co-Authored-By trailer or an author name. Who or what wrote a line cannot be told from the
history, and the report does not try.

What is cached never changes once written (a commit's blame, a merged PR's checks), so a later run only fetches what is
new. The PR list of the last two months is fetched again on every run, because a PR merged late in a month may be
missing from an earlier fetch.
"""

import collections
import datetime as dt
import functools
import hashlib
import itertools
import json
import os
import re
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "out")
CACHE = os.path.join(OUT, "cache")
REPO_SLUG = "informedica/GenPRES"
HUNK = re.compile(r"@@ -(\d+)(?:,(\d+))? \+")
BLAME_HEADER = re.compile(r"^[0-9a-f]{40} \d+ \d+")
SEP = "\x1f"


class GitError(RuntimeError):
    """A git call that exited with a non-zero code. A failed call must not be read as an empty result, which the
    caches would keep for good."""


def run_git(args, cwd):
    """The standard output of a git call in cwd. A non-zero exit code raises GitError with git's message."""
    r = subprocess.run(["git", *args], capture_output=True, text=True, cwd=cwd)
    if r.returncode:
        raise GitError(f"git {' '.join(args[:4])} exited with code {r.returncode}: {r.stderr.strip()[:300]}")
    return r.stdout


@functools.cache  # the repository does not move during a run
def root():
    """The top of the repository the tool sits in, found on first use rather than at import. Outside a repository it
    raises GitError."""
    return run_git(["rev-parse", "--show-toplevel"], HERE).strip()


def git(*args):
    """The standard output of a git call in the repository. A non-zero exit code raises GitError with git's message."""
    return run_git(args, root())


@functools.cache  # a run parses the same few thousand date strings millions of times, one period at a time
def utc(s):
    return dt.datetime.fromisoformat(s.replace("Z", "+00:00")).astimezone(dt.timezone.utc)


def percentile(xs, q):
    """The nearest-rank percentile of a list of numbers: the smallest value with at least q of the list at or below
    it; None for an empty list."""
    if not xs:
        return None
    xs = sorted(xs)
    return xs[max(0, -(-int(q * 100) * len(xs) // 100) - 1)]


def is_lock(f):
    """A package manager's lock file, by file name: package-lock.json, packages.lock.json, paket.lock, yarn.lock."""
    name = os.path.basename(f).lower()
    return name == "package-lock.json" or name.endswith((".lock", ".lock.json"))


@functools.cache
def is_shipped(f):
    """Source that ships: under src/, not a script, notebook, document or lock file."""
    return (
        f.startswith("src/")
        and "/Scripts/" not in f
        and not f.endswith((".fsx", ".md", ".dib", ".ipynb"))
        and not is_lock(f)
    )


def read_text(path, default=""):
    """The text of the file at path, or default when there is no such file."""
    if not os.path.exists(path):
        return default
    with open(path) as f:
        return f.read()


def read_json(path, default=None):
    """The JSON value in the file at path, or default when there is no such file."""
    if not os.path.exists(path):
        return default
    with open(path) as f:
        return json.load(f)


def write_text(path, text):
    with open(path, "w") as f:
        f.write(text)


def write_json(path, value, **options):
    """Writes value as JSON to the file at path, with the options of json.dump."""
    with open(path, "w") as f:
        json.dump(value, f, **options)


def load(name, default):
    """The cache file name under out/cache, or default when it has not been written yet."""
    return read_json(os.path.join(CACHE, name), default)


def save(name, value):
    os.makedirs(os.path.dirname(os.path.join(CACHE, name)), exist_ok=True)
    write_json(os.path.join(CACHE, name), value)


# git

RENAME = re.compile(r"\{([^{}]*) => ([^{}]*)\}")


def new_path(f):
    """The path a numstat line names, after a rename: "a/{b => c}/d" and "a => b" give the new path. A part moved out of
    a directory, "a/{b => }/c", gives "a/c"."""
    if "=>" not in f:
        return f
    return RENAME.sub(r"\2", f).split(" => ")[-1].replace("//", "/")


def landings(ref):
    """Each first-parent commit of ref: hash, time it landed, subject, whether it is a merge, and the lines it changed
    against its first parent per file."""
    out = []
    cur = None
    log = git(
        "log",
        ref,
        "--first-parent",
        "--diff-merges=first-parent",
        "-M",
        "--numstat",
        f"--format=@@{SEP}%H{SEP}%P{SEP}%cI{SEP}%s",
    )
    for line in log.splitlines():
        if line.startswith("@@" + SEP):
            _, h, parents, landed, subj = line.split(SEP, 4)
            cur = {"hash": h, "parents": parents.split(), "landed": landed, "subject": subj, "files": {}}
            out.append(cur)
        elif line.strip() and cur is not None:
            added, deleted, f = line.split("\t", 2)
            if added == "-":
                continue
            f = new_path(f)
            cur["files"][f] = cur["files"].get(f, 0) + int(added) + int(deleted)
    return out


def landing_commits(ls, workers=8):
    """The landing each commit arrived in: a merge brings in the commits of its second parent's branch. What a merge
    brought in never changes once it has landed, so the list is cached per merge."""
    cache = load("merge_commits_v1.json", {})
    todo = [landing for landing in ls if len(landing["parents"]) == 2 and landing["hash"] not in cache]

    def brought(landing):
        return git("rev-list", f"{landing['parents'][0]}..{landing['hash']}").split()

    for landing, cs in zip(todo, ThreadPoolExecutor(workers).map(brought, todo)):
        # a merge always brings in at least itself, and git raises when a call fails
        cache[landing["hash"]] = cs
    if todo:
        save("merge_commits_v1.json", cache)
    owner = {}
    for landing in ls:
        cs = cache[landing["hash"]] if len(landing["parents"]) == 2 else [landing["hash"]]
        for c in cs:
            owner.setdefault(c, landing["hash"])
    return owner


def commits(ref):
    """Every non-merge commit of ref: hash, author date, subject and the files touched."""
    out = []
    cur = None
    log = git("log", ref, "--no-merges", "--name-only", f"--format=@@{SEP}%H{SEP}%aI{SEP}%s")
    for line in log.splitlines():
        if line.startswith("@@" + SEP):
            _, h, date, subj = line.split(SEP, 3)
            cur = {"hash": h, "date": date, "subject": subj, "files": []}
            out.append(cur)
        elif line.strip() and cur is not None:
            cur["files"].append(line.strip())
    return out


def written(ref):
    """Shipped .fs lines added per month of author date, over every non-merge commit of ref, with moved and copied
    lines followed as blame follows them, so a file rename or split adds only the lines that changed."""
    out = collections.Counter()
    month = None
    for line in git(
        "log", ref, "--no-merges", "--numstat", "-M", "-C", f"--format=@@{SEP}%aI", "--", "src/"
    ).splitlines():
        if line.startswith("@@" + SEP):
            month = utc(line.split(SEP, 1)[1]).strftime("%Y-%m")
        elif line.strip() and month:
            added, _, f = line.split("\t", 2)
            f = new_path(f)
            if added != "-" and is_shipped(f) and f.endswith(".fs"):
                out[month] += int(added)
    return dict(out)


def changed_ranges(h):
    """The line ranges of shipped .fs files a fix deletes or changes, as they were at its parent. A hunk that only adds
    lines has no old line for blame to follow. Whitespace is ignored, so a line the fix only re-indents is not one it
    changes. Renames are followed (-M), so a fix that moves a file is blamed for the lines it changes in it, not for the
    whole file."""
    ranges = collections.defaultdict(list)
    cur = None
    for line in git("diff", "-U0", "-w", "-M", f"{h}^", h, "--", "src/").splitlines():
        if line.startswith("--- "):
            cur = line[6:] if line.startswith("--- a/") else None
        elif line.startswith("@@") and cur and is_shipped(cur) and cur.endswith(".fs"):
            m = HUNK.match(line)
            start, count = int(m.group(1)), int(m.group(2) or 1)
            if count > 0:
                ranges[cur].append((start, count))
    return ranges


def is_code(text):
    """A line that is neither blank nor a comment. A fix that touches only comments next to a defect, or a TODO left
    by an earlier landing, does not repair that landing."""
    t = text.strip()
    return bool(t) and not t.startswith(("//", "(*", "*"))


@functools.cache
def ignore_list():
    """What blame looks through: the arguments that name the reformatting commits (the worktree's
    .git-blame-ignore-revs, which git blame reads, and KNOWLEDGE_IGNORE), and a short hash of that list. The hash is
    part of the name of every cache file that holds blame, so a change to the list blames again."""
    path = os.path.join(root(), ".git-blame-ignore-revs")
    text = read_text(path)
    args = ["--ignore-revs-file", ".git-blame-ignore-revs"] if text else []
    for rev in KNOWLEDGE_IGNORE:
        args += ["--ignore-rev", rev]
    return args, hashlib.sha1("\n".join([text, *KNOWLEDGE_IGNORE]).encode()).hexdigest()[:8]


def blame_name(kind, version):
    """The cache file of the blame results of one kind and version, for the current ignore list."""
    return f"{kind}_v{version}_{ignore_list()[1]}.json"


def blame(h, f, ranges):
    """How many of the ranges' code lines each commit introduced, by blame at the fix's parent, looking through the
    reformatting commits."""
    args = ["blame", "-w", "-M", "-C", "--line-porcelain", *ignore_list()[0]]
    for start, count in ranges:
        args += ["-L", f"{start},+{count}"]
    out, cur = collections.Counter(), None
    for line in git(*args, f"{h}^", "--", f).splitlines():
        if BLAME_HEADER.match(line):
            cur = line.split()[0]
        elif line.startswith("\t") and is_code(line[1:]):
            out[cur] += 1
    return out


# part of the cache name: a change to which lines a fix is blamed for (is_shipped, changed_ranges, blame, is_code)
# blames every fix again (a change to the ignore list does too, through its hash in the name)
FIX_BLAME_VERSION = "4"


def attribute(fix, workers=8):
    """Each fix with the commits that introduced the shipped lines it changes, from the cache where it has been
    worked out before."""
    cache = load(blame_name("fix_blame", FIX_BLAME_VERSION), {})
    todo = [h for h in fix if h not in cache]
    diffs = dict(zip(todo, ThreadPoolExecutor(workers).map(changed_ranges, todo)))
    jobs = [(h, f, rs) for h, ranges in diffs.items() for f, rs in ranges.items()]
    intro = collections.defaultdict(collections.Counter)
    for h, c in ThreadPoolExecutor(workers).map(lambda j: (j[0], blame(*j)), jobs):
        intro[h] += c
    for h in todo:
        cache[h] = {"intro": dict(intro[h])}
    save(blame_name("fix_blame", FIX_BLAME_VERSION), cache)
    print(f"blame: {len(todo)} new fixes, {len(cache)} cached", file=sys.stderr)
    return {h: cache[h] for h in fix}


# gh


class GhError(RuntimeError):
    """A gh call that still failed after its retries. A caller that can leave one item aside catches it; the entry
    point turns it into an exit."""


def gh(*args, retries=4):
    """Run gh and parse its JSON. GitHub's search and GraphQL endpoints time out now and again on large results (a 504
    on a month of PRs with their checks), so a failed call is retried after a pause. A call that fails every time
    raises GhError."""
    for attempt in range(retries):
        r = subprocess.run(["gh", *args], capture_output=True, text=True)
        if r.returncode == 0:
            return json.loads(r.stdout or "null")
        time.sleep(5 * (attempt + 1))
    raise GhError(f"gh {' '.join(args[:3])} failed: {r.stderr.strip()}")


def month_keys(since, until):
    """The (year, month) of every month from the month of since to the month of until."""
    y, m = since.year, since.month
    while (y, m) <= (until.year, until.month):
        yield y, m
        y, m = (y + 1, 1) if m == 12 else (y, m + 1)


def merged_prs(since, now):
    """Every PR merged from the month of since to now, one cache file per month. The current and the previous calendar
    month are fetched again on every run, because a PR merged late in a month may be missing from an earlier fetch."""
    prs = {}
    previous = now.replace(day=1) - dt.timedelta(days=1)
    recent = {(now.year, now.month), (previous.year, previous.month)}
    for y, m in month_keys(since, now):
        name = f"prs/{y:04d}-{m:02d}.json"
        month = load(name, None)
        if month is None or (y, m) in recent:
            last = (dt.date(y + (m == 12), m % 12 + 1, 1) - dt.timedelta(days=1)).day
            month = gh(
                "pr",
                "list",
                "--repo",
                REPO_SLUG,
                "--state",
                "merged",
                "--limit",
                "1000",
                "--search",
                f"merged:{y:04d}-{m:02d}-01..{y:04d}-{m:02d}-{last:02d}",
                "--json",
                "number,author,title,createdAt,mergedAt,mergeCommit,body",
            )
            # a month at the limit is cut short, so it is not kept
            if len(month) >= 1000:
                sys.exit(f"{y}-{m:02d} has 1000 merged PRs, the limit of one search; split the month")
            save(name, month)
        for p in month:
            prs[p["number"]] = p
    print(f"PRs: {len(prs)} merged since {since:%Y-%m}", file=sys.stderr)
    return prs


# The head commit's check runs (as before), every commit of the PR with the runs of the builds and the lint check, and
# the merge commit on master with the same. The reviews and checks are read by the gating measure; the commits and the
# merge commit give the "ever verified" figures.
DETAIL = """
  pr{n}: pullRequest(number: {n}) {{
    reviews(first: 50) {{ nodes {{ author {{ login }} state submittedAt }} }}
    head: commits(last: 1) {{ nodes {{ commit {{ statusCheckRollup {{ contexts(first: 100) {{ nodes {{
      __typename ... on CheckRun {{ name conclusion startedAt completedAt }}
      ... on StatusContext {{ context state createdAt }} }} }} }} }} }} }}
    all: commits(first: 100) {{ totalCount nodes {{ commit {{ oid statusCheckRollup {{ contexts(first: 100) {{
      totalCount nodes {{ __typename ... on CheckRun {{ name conclusion startedAt completedAt }} }} }} }} }} }} }}
    mergeCommit {{ oid statusCheckRollup {{ contexts(first: 100) {{ totalCount nodes {{
      __typename ... on CheckRun {{ name conclusion startedAt completedAt }} }} }} }} }}
  }}"""
# part of the cache name: a change to the query or to what is kept from it fetches every PR again
DETAIL_VERSION = "2"
DETAIL_FILE = f"pr_detail_v{DETAIL_VERSION}.json"


def is_pending(detail):
    """Whether a required build of a PR still had a run that had started and not finished when the PR was fetched. Its
    outcome is not known yet, so it is neither a pass nor a failure, and it is read again on the next online run."""
    return any(r and not r.get("completedAt") for r in final_runs(detail).values())


def needs_refresh(detail):
    """Whether a PR is fetched again: a required build on its head commit, or on its merge commit, was still running
    when the PR was fetched."""
    return is_pending(detail) or build_state((detail.get("merge") or {}).get("runs", [])) == "pending"


def compact_runs(contexts):
    """The check runs of a commit that the measures read: the builds and the lint check."""
    return [
        {"name": c["name"], "conclusion": c["conclusion"], "startedAt": c["startedAt"], "completedAt": c["completedAt"]}
        for c in contexts.get("nodes") or []
        if c.get("__typename") == "CheckRun" and c["name"] in GATE_NAMES
    ]


def commit_record(commit):
    """One commit's id, the number of its check runs and statuses, and the compact runs among the first hundred."""
    contexts = ((commit or {}).get("statusCheckRollup") or {}).get("contexts") or {}
    return {"oid": (commit or {}).get("oid"), "contexts": contexts.get("totalCount", 0), "runs": compact_runs(contexts)}


def detail_record(pr):
    """What is kept of one PR from the query: reviews, the head commit's check runs, every commit of the PR (its total
    when more than a hundred) and the merge commit."""
    head = ((pr.get("head") or {}).get("nodes") or [{}])[0].get("commit") or {}
    checks = ((head.get("statusCheckRollup") or {}).get("contexts") or {}).get("nodes") or []
    commits = pr.get("all") or {}
    return {
        "reviews": [
            {"by": (r["author"] or {}).get("login"), "state": r["state"], "at": r["submittedAt"]}
            for r in (pr.get("reviews") or {}).get("nodes") or []
        ],
        "checks": [c for c in checks if c.get("__typename") == "CheckRun"],
        "commit_total": commits.get("totalCount", 0),
        "commits": [commit_record(n["commit"]) for n in commits.get("nodes") or []],
        "merge": commit_record(pr["mergeCommit"]) if pr.get("mergeCommit") else None,
    }


def cached_details():
    """The PR details kept so far. GitHub drops the check runs of a PR after about a year, so an old PR fetched for
    the first time reads as having no build."""
    return load(DETAIL_FILE, {})


def pr_details(numbers, batch=10):
    """Reviews, head-commit checks, every commit's builds and the merge commit's builds per PR, ten PRs to a GraphQL
    query, from the cache where fetched before. A PR with a required build still running on its head or merge commit is
    fetched again. A PR the query returns as null is left out until a later run."""
    cache = load(DETAIL_FILE, {})
    todo = sorted(n for n in numbers if str(n) not in cache or needs_refresh(cache[str(n)]))
    owner, name = REPO_SLUG.split("/")
    for i in range(0, len(todo), batch):
        part = todo[i : i + batch]
        query = 'query { repository(owner: "%s", name: "%s") {%s } }' % (
            owner,
            name,
            "".join(DETAIL.format(n=n) for n in part),
        )
        data = gh("api", "graphql", "-f", f"query={query}")["data"]["repository"]
        for n in part:
            # a PR the query returned as null is left uncached and tried again, not stored as a PR without commits
            if data.get(f"pr{n}"):
                cache[str(n)] = detail_record(data[f"pr{n}"])
            else:
                print(f"PR details: PR {n} came back empty, left uncached", file=sys.stderr)
        save(DETAIL_FILE, cache)
        print(f"PR details: {min(i + batch, len(todo))}/{len(todo)}", file=sys.stderr)
    return {int(n): cache[str(n)] for n in numbers if str(n) in cache}


# the dosing libraries by short name, in the order the report lists them; their projects are Informedica.<name>.*
DOSING_SHORT = ("GenORDER", "GenSOLVER", "GenFORM", "GenUNITS")


# Reformatting commits missing from .git-blame-ignore-revs, looked through when blaming the current code. Fantomas
# rewrapped lines in "chore: enable fantomas for all projects except ui code", so -w cannot see through it.
KNOWLEDGE_IGNORE = ("f5e863af1e0f45f9cb65bf9625a9dcf79285b8b3",)
# part of the cache name: a change to how blame_file reads a file blames every snapshot again (a change to the ignore
# list does too, through its hash in the name)
KNOWLEDGE_VERSION = "1"


def blame_file(sha, f):
    """How many of a file's lines each commit last changed, at one commit, following moved and copied lines."""
    args = ["blame", "-w", "-M", "-C", "--line-porcelain", *ignore_list()[0]]
    return dict(
        collections.Counter(
            line.split()[0] for line in git(*args, sha, "--", f).splitlines() if BLAME_HEADER.match(line)
        )
    )


def snapshots(shas, workers=8):
    """For each commit, the dosing libraries' shipped .fs files blamed line by line: file to commit to lines. A commit
    never changes, so each is blamed once and cached."""
    cache = load(blame_name("knowledge_blame", KNOWLEDGE_VERSION), {})
    todo = [s for s in dict.fromkeys(shas) if s not in cache]
    for s in todo:
        files = [f for f in git("ls-tree", "-r", "--name-only", s, "src/").splitlines() if library(f)]
        cache[s] = dict(zip(files, ThreadPoolExecutor(workers).map(functools.partial(blame_file, s), files)))
        save(blame_name("knowledge_blame", KNOWLEDGE_VERSION), cache)
        print(f"knowledge blame: {s[:10]}, {len(files)} files", file=sys.stderr)
    return {s: cache[s] for s in shas}


# part of the cache name: a change to blame_file blames every snapshot again (the ignore list through its hash)
SURVIVAL_VERSION = "2"


def blame_tree(sha, workers=8):
    """Every shipped .fs file at one commit blamed line by line and summed: commit to lines, over the whole tree."""
    files = [
        f for f in git("ls-tree", "-r", "--name-only", sha, "src/").splitlines() if is_shipped(f) and f.endswith(".fs")
    ]
    total = collections.Counter()
    for c in ThreadPoolExecutor(workers).map(lambda f: blame_file(sha, f), files):
        total.update(c)
    return dict(total)


def survival_snapshots(shas):
    """For each commit, how many of the shipped .fs lines at that commit each commit last changed. A commit never
    changes, so each is blamed once and cached; a snapshot of the whole tree takes about ten seconds."""
    cache = load(blame_name("survival_blame", SURVIVAL_VERSION), {})
    todo = [s for s in dict.fromkeys(shas) if s not in cache]
    for s in todo:
        cache[s] = blame_tree(s)
        save(blame_name("survival_blame", SURVIVAL_VERSION), cache)
        print(f"survival blame: {s[:10]}, {sum(cache[s].values())} lines", file=sys.stderr)
    return {s: cache[s] for s in shas}


# tests and the shape of the code

# part of the cache keys: a change to how a test diff or a snapshot is read computes them again
TEST_DIFF_VERSION = "1"
SHAPE_VERSION = "5"
WINDOW = 6  # code lines in a block that counts as repeated when it occurs more than once
MATCH = re.compile(r"\bmatch\b")
FAILWITH = re.compile(r"\bfailwithf?\b")
MUTABLE = re.compile(r"\bmutable\b")
# detectors of the coding rules in AGENTS.md and .github/instructions/, run on the code part of a line (string literals
# blanked, a trailing // comment cut); each was checked against a sample of its hits, see MAINTAINING.md
STRING_LITERAL = re.compile(r'"(?:\\.|[^"\\])*"')
SPRINTF = re.compile(r"\b(?:sprintf|String\.Format)\b")
SPRINTF_DUMP = re.compile(r'\bsprintf\s+"%A"')  # a diagnostic dump, which the rules allow
DOT_INDEX = re.compile(r"[\w)\]]\.\[")
PROJECTION = re.compile(r"\bfun\s+([a-z_]\w*)\s*->\s*\1(?:\.[A-Za-z_]\w*)+(?:\(\))?\s*\)")
BLOCK_COMMENT = re.compile(r"\(\*(?!\))")
INTERPOLATED = re.compile(r'\$"((?:\\.|[^"\\])*)"')
HOLE = re.compile(r"(?<!\{)\{(?!\{)")
SPECIFIER = re.compile(r"%[-+0 #]*\d*(?:\.\d+)?[a-zA-Z]$")
INTERFACE = re.compile(r"type\s+I[A-Z]\w*\b[^=]*=\s*$")
DECLARATION = re.compile(
    r"(?:let|type|module)\s+(?:rec\s+|inline\s+|mutable\s+)*(private\s+|internal\s+)?"
    r"(?:``|[A-Za-z_])"
)
VALUE = re.compile(r"let\s+(?:mutable\s+)?[a-z_][\w']*\s*(?::[^=]*)?=\s*(.*)$")
IO = re.compile(
    r"(?<![\w.])(?:File\.|Directory\.|Web\.|Env\.|Environment\.(?!ProcessorCount|NewLine)|"
    r"Async\.RunSynchronously|DateTime\.(?:Utc)?Now|DateTimeOffset\.(?:Utc)?Now|Guid\.NewGuid|AppPath|"
    r"getDataFromSheet)"
)
ISSUE = re.compile(r"#\d{2,}|\bplan\s+\d+|\bissue\b")
RULES = (
    "sprintf",
    "bare_hole",
    "dot_index",
    "projection_lambda",
    "block_comment",
    "interface_attribute",
    "undocumented",
    "io_value",
)


def normal(line):
    """A line with its whitespace collapsed, so a line that only moved or was re-indented compares equal."""
    return " ".join(line.split())


def is_test(f):
    return f.startswith("tests/") and f.endswith(".fs")


def diff_lines(diff):
    """The added and deleted lines of a diff with no context lines, as (sign, path, text): the path the line belongs to
    (the old path of a deleted line, the new path of an added one), the text with its whitespace collapsed. Blank and
    comment-only lines, and lines of a deleted or created file whose path git does not give, are left out."""
    old = new = None
    header = False
    for line in diff.splitlines():
        if line.startswith("diff --git "):
            header = True
        elif header and line.startswith("--- "):
            old = line[6:] if line.startswith("--- a/") else None
        elif header and line.startswith("+++ "):
            new = line[6:] if line.startswith("+++ b/") else None
        elif line.startswith("@@"):
            header = False
        elif not header and line[:1] in "-+":
            text = normal(line[1:])
            path = old if line[0] == "-" else new
            if text and not text.startswith("//") and path:
                yield line[0], path, text


def test_diff(landing):
    """What one landing did to the existing lines of the test .fs files, against its first parent: how many deleted
    lines reappear among the lines it added (moved), how many do not (rewritten), how many of those rewritten lines are
    in a golden file, and how many lines it added. Blank lines and comment-only lines are left out."""
    removed, added = [], collections.Counter()
    for sign, path, text in diff_lines(
        git("diff", "-U0", "--no-renames", "--no-color", landing["parents"][0], landing["hash"], "--", "tests/")
    ):
        if not is_test(path):
            continue
        if sign == "-":
            removed.append((text, "Golden" in path))
        else:
            added[text] += 1
    out = collections.Counter(added=sum(added.values()))
    for text, golden in removed:
        if added[text] > 0:
            added[text] -= 1
            out["moved"] += 1
        else:
            out["rewritten"] += 1
            out["golden"] += golden
    return dict(out)


DOSING_DIFF_VERSION = "1"


@functools.cache
def dosing_names(f):
    """The short names of the dosing libraries whose project a path is under, in the report's order, matched ignoring
    case so the names from before the rename (GenOrder and the others) count too."""
    return tuple(d for d in DOSING_SHORT if f"informedica.{d.lower()}." in f.lower())


def library(f):
    """The dosing library a shipped .fs file belongs to; None for any other file."""
    names = dosing_names(f)
    return names[0] if names and is_shipped(f) and f.endswith(".fs") else None


def dosing_kind(f):
    """ "src" for a shipped .fs file of a dosing library, "tests" for a test .fs file of a dosing library's test
    project, None for any other file."""
    if not dosing_names(f):
        return None
    return "src" if is_shipped(f) and f.endswith(".fs") else "tests" if is_test(f) else None


def dosing_diff(landing):
    """What one landing did to the existing lines of the dosing libraries and of their tests, against its first
    parent: per kind (src, tests), the deleted lines that do not reappear among the added lines of the same kind
    (rewritten), those that do (moved), and the lines added. Blank and comment-only lines are left out, and whitespace
    is collapsed, so a re-indented or moved line is not a rewrite."""
    removed, added = collections.defaultdict(list), collections.defaultdict(collections.Counter)
    for sign, path, text in diff_lines(
        git("diff", "-U0", "--no-renames", "--no-color", landing["parents"][0], landing["hash"], "--", "src/", "tests/")
    ):
        kind = dosing_kind(path)
        if not kind:
            continue
        if sign == "-":
            removed[kind].append(text)
        else:
            added[kind][text] += 1
    out = {}
    for kind in ("src", "tests"):
        c = collections.Counter(added=sum(added[kind].values()))
        for text in removed[kind]:
            if added[kind][text] > 0:
                added[kind][text] -= 1
                c["moved"] += 1
            else:
                c["rewritten"] += 1
        out[kind] = dict(c)
    return out


def dosing_diffs(ls, workers=8):
    """The dosing diff of every landing that changes a dosing library's shipped .fs files, by landing hash; cached,
    since a landing never changes."""
    cache = load(f"dosing_diff_v{DOSING_DIFF_VERSION}.json", {})
    todo = [
        landing
        for landing in ls
        if landing["parents"]
        and landing["hash"] not in cache
        and any(dosing_kind(f) == "src" for f in landing["files"])
    ]
    for landing, d in zip(todo, ThreadPoolExecutor(workers).map(dosing_diff, todo)):
        cache[landing["hash"]] = d
    if todo:
        save(f"dosing_diff_v{DOSING_DIFF_VERSION}.json", cache)
    print(f"dosing diffs: {len(todo)} new, {len(cache)} cached", file=sys.stderr)
    return cache


def test_diffs(ls, workers=8):
    """The test diff of every landing that changes a test .fs file, by landing hash. A landing never changes, so each
    is diffed once and cached; a landing missing from the result changed no test file."""
    cache = load(f"test_diff_v{TEST_DIFF_VERSION}.json", {})
    todo = [
        landing
        for landing in ls
        if landing["parents"] and landing["hash"] not in cache and any(is_test(f) for f in landing["files"])
    ]
    for landing, d in zip(todo, ThreadPoolExecutor(workers).map(test_diff, todo)):
        cache[landing["hash"]] = d
    if todo:
        save(f"test_diff_v{TEST_DIFF_VERSION}.json", cache)
    print(f"test diffs: {len(todo)} new, {len(cache)} cached", file=sys.stderr)
    return cache


def blobs(sha, paths):
    """The text of each path at one commit, read through one git cat-file process."""
    r = subprocess.run(
        ["git", "cat-file", "--batch"],
        input="".join(f"{sha}:{p}\n" for p in paths).encode(),
        capture_output=True,
        cwd=root(),
    )
    if r.returncode:
        raise GitError(f"git cat-file --batch exited with code {r.returncode}: {r.stderr.decode().strip()[:300]}")
    raw = r.stdout
    out, i = [], 0
    for p in paths:
        end = raw.index(b"\n", i)
        head = raw[i:end].split()
        if head[-1:] == [b"missing"]:
            raise GitError(f"{sha}:{p} is not in the repository")
        size = int(head[2])
        out.append(raw[end + 1 : end + 1 + size].decode("utf-8", "replace"))
        i = end + 1 + size + 1
    return out


def code_part(s):
    """A line with the text of its string literals blanked and a trailing // comment cut."""
    s = STRING_LITERAL.sub('""', s)
    i = s.find("//")
    return s[:i] if i >= 0 else s


def bare_holes(s):
    """The holes of the one-line interpolated strings in a line that have no format specifier before them."""
    return sum(
        1
        for m in INTERPOLATED.finditer(s)
        for h in HOLE.finditer(m.group(1))
        if not SPECIFIER.search(m.group(1)[: h.start()])
    )


def indented_past(ind, item):
    """Whether the line of item, a pair of line number and line, is indented by more than ind."""
    line = item[1]
    return len(line) - len(line.lstrip()) > ind


def rules(path, text):
    """Counts of the lines of one shipped .fs file that break a coding rule, and the number of public module-level
    declarations. Lines inside a triple-quoted string (a JSX template) are left out. The Fable client is left out of
    the format-specifier count, because its JSX holes take no specifier."""
    out = collections.Counter()

    def hit(rule, found):
        if found:
            out[rule] += 1

    lines = text.splitlines()
    client = "/Informedica.GenPRES.Client/" in path
    sig, quoted = [], False
    for i, raw in enumerate(lines):
        q = raw.count('"""') % 2
        if not quoted and raw.strip() and not raw.strip().startswith("//"):
            sig.append((i, raw))
        quoted = quoted != bool(q)
    stack = []
    for n, (i, raw) in enumerate(sig):
        s, ind = raw.strip(), len(raw) - len(raw.lstrip())
        c = code_part(s)
        hit("sprintf", SPRINTF.search(c) and not SPRINTF_DUMP.search(s))
        hit("bare_hole", not client and '$"""' not in s and bare_holes(s) > 0)
        hit("dot_index", DOT_INDEX.search(c))
        hit("projection_lambda", PROJECTION.search(c))
        hit("block_comment", BLOCK_COMMENT.search(c))
        if INTERFACE.match(re.sub(r"^(\[<[^\]]*>\]\s*)+", "", s)):
            after = next((line.strip() for _, line in sig[n + 1 : n + 2]), "")
            attrs = " ".join(lines[max(0, i - 3) : i + 1])
            hit("interface_attribute", after.startswith("abstract") and "Interface" not in attrs)
        # a declaration is at module level when the nearest less-indented line is a module or namespace line
        while stack and stack[-1][0] >= ind:
            stack.pop()
        parent = stack[-1][1] if stack else ""
        stack.append((ind, s))
        if stack[:-1] and not re.match(r"(?:module|namespace)\b", parent):
            continue
        d = re.sub(r"^(\[<[^\]]*>\]\s*)+", "", s)
        m = DECLARATION.match(d)
        if not m or m.group(1) or (d.startswith("module") and not d.endswith("=")):
            continue
        out["public_declarations"] += 1
        j = i - 1
        while j >= 0 and lines[j].strip().startswith("[<"):
            j -= 1
        hit("undocumented", not (j >= 0 and lines[j].strip().startswith("///")))
        v = VALUE.match(d)
        if v and not v.group(1).startswith(("lazy", "fun ", "function")):
            deeper = itertools.takewhile(functools.partial(indented_past, ind), sig[n + 1 :])
            body = [v.group(1)] + [line.strip() for _, line in deeper]
            # a lambda in the body runs when it is called, not when the file is initialised
            hit("io_value", any(IO.search(code_part(b).split("fun ")[0]) for b in body))
    return out


def shape(sha):
    """The shape of the shipped .fs code and the test .fs code at one commit: files, code lines (not blank, not a
    comment), documentation and other comment lines, test lines (not blank), code lines inside a block of WINDOW code
    lines that occurs more than once, and counts of match, failwith and mutable."""
    files = git("ls-tree", "-r", "--name-only", sha).splitlines()
    src = [f for f in files if is_shipped(f) and f.endswith(".fs")]
    tests = [f for f in files if is_test(f)]
    c = collections.Counter()
    sizes, blocks = [], []
    seen = collections.Counter()
    for f, text in zip(src, blobs(sha, src)):
        c.update(rules(f, text))
        code = []
        for raw in text.splitlines():
            s = normal(raw)
            if not s:
                continue
            if s.startswith("///"):
                c["doc_lines"] += 1
            elif s.startswith("//"):
                c["comment_lines"] += 1
            else:
                code.append(s)
                c["match"] += bool(MATCH.search(s))
                c["failwith"] += bool(FAILWITH.search(code_part(s)))
                c["mutable"] += bool(MUTABLE.search(s))
        sizes.append(len(code))
        ws = ["\n".join(code[i : i + WINDOW]) for i in range(len(code) - WINDOW + 1)]
        seen.update(ws)
        blocks.append(ws)
    for ws in blocks:
        mark = [False] * (len(ws) + WINDOW)
        for i, w in enumerate(ws):
            if seen[w] > 1:
                mark[i : i + WINDOW] = [True] * WINDOW
        c["repeated_lines"] += sum(mark)
    sizes.sort()
    test_lines = sum(sum(1 for line in t.splitlines() if line.strip()) for t in blobs(sha, tests))
    # a script under src/*/Scripts/ that names an issue or a plan in its opening lines is a migration script; the
    # policy deletes it with the pull request that completes its migration
    scripts = [
        f
        for f in files
        if f.startswith("src/")
        and "/Scripts/" in f
        and f.endswith(".fsx")
        and not os.path.basename(f).startswith("load")
    ]
    migration = sum(bool(ISSUE.search("\n".join(t.splitlines()[:12]))) for t in blobs(sha, scripts))
    return dict(
        files=len(src),
        code_lines=sum(sizes),
        test_lines=test_lines,
        p90_file=percentile(sizes, 0.9) or 0,
        files_over_1000=sum(s > 1000 for s in sizes),
        migration_scripts=migration,
        public_declarations=c["public_declarations"],
        **{k: c[k] for k in ("doc_lines", "comment_lines", "repeated_lines", "match", "failwith", "mutable") + RULES},
    )


def file_measures(sha, files):
    """Code lines (not blank, not a comment) and lines using match, per file, at one commit."""
    out = {}
    for f, text in zip(files, blobs(sha, files)):
        code = [s for s in map(normal, text.splitlines()) if s and not s.startswith("//")]
        out[f] = {"code_lines": len(code), "match": sum(bool(MATCH.search(s)) for s in code)}
    return out


def shapes(shas, report=True):
    """The shape of the code at each commit. A commit never changes, so each is read once and cached. report=False
    leaves out the progress line, for a caller that asks for one commit at a time."""
    cache = load(f"shape_v{SHAPE_VERSION}.json", {})
    todo = [s for s in dict.fromkeys(shas) if s not in cache]
    for s in todo:
        cache[s] = shape(s)
    if todo:
        save(f"shape_v{SHAPE_VERSION}.json", cache)
    if report or todo:
        print(f"shapes: {len(todo)} new, {len(cache)} cached", file=sys.stderr)
    return {s: cache[s] for s in shas}


REQUIRED_BUILDS = ("build (ubuntu-latest)", "build (windows-latest)")
# required only on a PR where it ran: the macOS build left the matrix on 2 Dec 2026 (3fc7cb5d)
RETIRED_BUILDS = ("build (macOS-latest)",)
BUILDS = REQUIRED_BUILDS + RETIRED_BUILDS
# the commit title check branch protection also requires; the gating measure counts it only on a PR where it ran
LINT_CHECK = "commit-lint"
GATE_NAMES = BUILDS + (LINT_CHECK,)
# a runner killed for memory, NuGet failing inside a script, NuGet's cache listing failing: the pipeline, not the code
CI_FAULT = re.compile(r"code 137\b|error FS0999|dotnet nuget locals", re.I)
ANSI = re.compile(r"\x1b\[[0-9;?]*[A-Za-z]")


def latest_runs(runs, names):
    """The run of each name that started last, whenever it ran, by name; None for a name that never ran."""
    runs = [c for c in runs if c.get("startedAt")]
    return {n: max((c for c in runs if c["name"] == n), key=lambda c: c["startedAt"], default=None) for n in names}


def final_runs(detail):
    """The latest run of each required build on a PR's head commit, whenever it ran, by build name; None for a build
    that never ran. A retired build counts only on a PR where it ran."""
    runs = [c for c in detail["checks"] if c["name"] in BUILDS]
    names = REQUIRED_BUILDS + tuple(n for n in RETIRED_BUILDS if any(c["name"] == n and c["startedAt"] for c in runs))
    return latest_runs(runs, names)


def is_green(detail):
    return all(r and r["conclusion"] == "SUCCESS" for r in final_runs(detail).values())


def build_state(runs):
    """How the required builds ended on one commit, from its compact runs: green (the latest run of each is a
    success), pending (one has started and not finished), none (no required build ran) or failed."""
    final = latest_runs([c for c in runs if c["name"] in BUILDS], REQUIRED_BUILDS)
    if not any(final.values()):
        return "none"
    if all(r and r["conclusion"] == "SUCCESS" for r in final.values()):
        return "green"
    return "pending" if any(r and not r.get("completedAt") for r in final.values()) else "failed"


# what gh prints when GitHub no longer keeps a job's log (HTTP 410 for an expired log, 404 for a log never kept)
LOG_GONE = re.compile(r"HTTP (?:404|410)\b|log not found|logs? (?:has|have) expired", re.I)


def gh_text(*args):
    """The standard output of a gh call as text, and for a failed call None with gh's message."""
    r = subprocess.run(["gh", *args], capture_output=True, text=True)
    return (r.stdout, "") if r.returncode == 0 else (None, r.stderr.strip())


def failed_job(job_id):
    """The failed steps of one build job and what its log shows: a fault of the pipeline (ci), a failing test or
    check (check), or nothing to tell by, when GitHub no longer keeps the log (unknown). A failed gh call for any
    other reason raises, so that it is not cached as an unknown cause. The same holds for the job's step names."""
    out, err = gh_text(
        "api",
        f"repos/{REPO_SLUG}/actions/jobs/{job_id}",
        "--jq",
        '[.steps[] | select(.conclusion == "failure") | .name]',
    )
    if out is None and not LOG_GONE.search(err):
        raise RuntimeError(f"gh api job {job_id} failed: {err[:300]}")
    # a job whose metadata is gone has no step names to show; its log may still tell the cause
    steps = json.loads(out or "[]")
    log, err = gh_text("run", "view", "--repo", REPO_SLUG, "--job", str(job_id), "--log-failed")
    if log is None and not LOG_GONE.search(err):
        raise RuntimeError(f"gh run view job {job_id} failed: {err[:300]}")
    if not log:
        return {"steps": steps, "cause": "unknown", "reason": "log not available"}
    fault = CI_FAULT.search(ANSI.sub("", log))
    return {
        "steps": steps,
        "cause": "ci" if fault else "check",
        "reason": fault.group(0) if fault else "failed: " + ", ".join(steps),
    }


def classify(n, detail):
    """Why the required builds of PR n did not all end green, as one cache entry."""
    ends = list(final_runs(detail).values())
    if all(r and r["conclusion"] in ("SUCCESS", "CANCELLED") for r in ends):
        return {"cause": "ci", "reason": "cancelled", "jobs": []}
    sha = gh("pr", "view", str(n), "--repo", REPO_SLUG, "--json", "headRefOid")["headRefOid"]
    runs = gh(
        "api",
        f"repos/{REPO_SLUG}/commits/{sha}/check-runs?per_page=100",
        "--jq",
        '[.check_runs[] | select(.conclusion == "failure") | {id, name, started_at}]',
    )
    latest = {}
    for r in runs:
        if r["name"] in BUILDS and r["started_at"] >= latest.get(r["name"], {}).get("started_at", ""):
            latest[r["name"]] = r
    jobs = [
        dict(name=name, **failed_job(r["id"]))
        for name, r in latest.items()
        if (final_runs(detail).get(name) or {}).get("conclusion") == "FAILURE"
    ]
    causes = {j["cause"] for j in jobs}
    cause = "check" if "check" in causes else "unknown" if "unknown" in causes or not jobs else "ci"
    return {"cause": cause, "reason": "; ".join(f"{j['name']}: {j['reason']}" for j in jobs), "jobs": jobs}


def written_while_running(entry, detail):
    """Whether a cached failure entry cannot be trusted any more: the PR's builds are still running, or all green, or
    its builds failed where the entry found no failed job (it was written while a build was running)."""
    return (
        is_pending(detail)
        or is_green(detail)
        or (
            entry["cause"] == "unknown"
            and not entry["jobs"]
            and any(r and r["conclusion"] == "FAILURE" for r in final_runs(detail).values())
        )
    )


def build_failures(prs, detail):
    """For each PR whose required builds did not all end green, why they did not: ci when every failure was the
    pipeline or a cancellation, check when a test or a project check failed, unknown when no log tells. Cached per PR,
    so the logs of a PR are read once. A PR with a build still running gets no entry, and an entry written while a
    build was running is dropped. A PR whose log could not be read because a gh call failed gets no entry either, and is
    tried again on the next run."""
    cache = load("build_failures.json", {})
    for n in [n for n in prs if str(n) in cache and n in detail and written_while_running(cache[str(n)], detail[n])]:
        del cache[str(n)]
    todo = [
        n
        for n in prs
        if n in detail
        and detail[n]["checks"]
        and not is_green(detail[n])
        and not is_pending(detail[n])
        and str(n) not in cache
    ]
    failed = []
    for n in todo:
        try:
            cache[str(n)] = classify(n, detail[n])
        except RuntimeError as e:
            print(f"build failures: PR {n} left uncached, {e}", file=sys.stderr)
            failed.append(n)
            continue
        save("build_failures.json", cache)
    save("build_failures.json", cache)
    print(
        f"build failures: {len(todo) - len(failed)} new, {len(failed)} left uncached, {len(cache)} cached",
        file=sys.stderr,
    )
    return {int(n): v for n, v in cache.items()}


def collect(ref, since, now, offline=False):
    """Everything the metrics need, as one dict. Offline, the PRs come from the cache alone."""
    ls = landings(ref)
    cs = commits(ref)
    owner = landing_commits(ls)
    fixes = [c["hash"] for c in cs if c["subject"].lower().startswith("fix") and utc(c["date"]) >= since]
    blames = attribute(fixes)
    if offline:
        prs = {
            p["number"]: p
            for f in sorted(os.listdir(os.path.join(CACHE, "prs")))
            for p in read_json(os.path.join(CACHE, "prs", f))
        }
        detail = {int(n): d for n, d in cached_details().items()}
        failures = {int(n): v for n, v in load("build_failures.json", {}).items()}
    else:
        prs = merged_prs(since, now)
        detail = pr_details(list(prs))
        failures = build_failures(list(prs), detail)
    return {
        "landings": ls,
        "commits": cs,
        "owner": owner,
        "fix_blame": blames,
        "prs": prs,
        "pr_detail": detail,
        "build_failures": failures,
        "test_diff": test_diffs(ls),
        "dosing_diff": dosing_diffs(ls),
        "written": written(ref),
    }
