"""The figures a software safety class C case can draw on that are not about the code's shape: problem reports (the
GitHub issues labelled bug) per period and per library, identifiers of requirements and risk controls in commit
messages, and a summary of the third-party packages.

The issues are fetched again on every run that is not offline, because an issue can be relabelled, closed or
reopened at any time; offline, the last fetch is used. Nothing here reads an author name.
"""

import collections
import datetime as dt
import os
import re
import statistics

from collect import CACHE, REPO_SLUG, gh, load, save, utc

ISSUES = "bug_issues.json"
# An issue that stays open longer than this many hours after it is opened, or is still open, is counted as a likely
# reported problem. Most issues labelled bug are work tickets opened by the developer who fixes them within hours, and
# those are not reports from anyone who met a problem.
REPORT_HOURS = 72
QUERY = """query($after: String) { repository(owner: "%s", name: "%s") {
  issues(labels: ["bug"], first: 50, after: $after, orderBy: {field: CREATED_AT, direction: ASC}) {
    pageInfo { hasNextPage endCursor }
    nodes { number title body createdAt closedAt state
      timelineItems(itemTypes: [CLOSED_EVENT, REOPENED_EVENT], first: 50) {
        nodes { __typename ... on ClosedEvent { createdAt } ... on ReopenedEvent { createdAt } } }
      closedByPullRequestsReferences(first: 10, includeClosedPrs: false) { nodes { number } } } } } }"""


def fetch_issues():
    """Every issue labelled bug now, with its open, close and reopen times and the pull requests GitHub records as
    closing it."""
    owner, name = REPO_SLUG.split("/")
    out, after = [], None
    while True:
        args = ["api", "graphql", "-f", f"query={QUERY % (owner, name)}"] + (["-f", f"after={after}"] if after else [])
        page = gh(*args)["data"]["repository"]["issues"]
        for n in page["nodes"]:
            events = n["timelineItems"]["nodes"]
            out.append(
                {
                    "number": n["number"],
                    "title": n["title"],
                    "body": n["body"] or "",
                    "created": n["createdAt"],
                    "closed": n["closedAt"],
                    "state": n["state"],
                    "closes": [e["createdAt"] for e in events if e["__typename"] == "ClosedEvent"],
                    "reopens": [e["createdAt"] for e in events if e["__typename"] == "ReopenedEvent"],
                    "prs": [p["number"] for p in n["closedByPullRequestsReferences"]["nodes"]],
                }
            )
        if not page["pageInfo"]["hasNextPage"]:
            break
        after = page["pageInfo"]["endCursor"]
    return out


def bug_issues(offline):
    if offline:
        return load(ISSUES, [])
    issues = fetch_issues()
    save(ISSUES, issues)
    return issues


def fetched_at():
    """When the issues were last fetched, from the time their cache file was written, or None without the file. An
    issue's state in the cache is its state at this moment."""
    path = os.path.join(CACHE, ISSUES)
    return dt.datetime.fromtimestamp(os.path.getmtime(path), dt.timezone.utc) if os.path.exists(path) else None


def is_young_open(issue, fetched):
    """Whether an issue was still open at fetched and had been open less than REPORT_HOURS, so is_reported counts it
    although it may be closed soon as a work ticket."""
    return (
        issue["state"] == "OPEN"
        and fetched is not None
        and (fetched - utc(issue["created"])).total_seconds() / 3600 < REPORT_HOURS
    )


GENERIC = ("Utils", "Logging", "Agents")  # words an issue uses in passing; only the project name counts for these


def library_names(short_names):
    """A pattern per library that finds it named in an issue's text: the short name (GenORDER, GenOrder) or the
    project name, ignoring case. For the libraries whose short name is an ordinary word, only the project name
    counts."""
    out = {}
    for s in short_names:
        name = re.escape(s)
        out[s] = re.compile(
            rf"\bInformedica\.{name}(?:\.Lib)?\b" if s in GENERIC else rf"\b(?:Informedica\.)?{name}(?:\.Lib)?\b", re.I
        )
    return out


# the commit scopes that name one library; api names the contract and the server together, so it maps to none
SCOPES = {
    "agents": "Agents",
    "logging": "Logging",
    "nlp": "NLP",
    "genunits": "GenUNITS",
    "gensolver": "GenSOLVER",
    "gencore": "GenCORE",
    "zindex": "ZIndex",
    "zform": "ZForm",
    "nkf": "NKF",
    "ftk": "FTK",
    "genform": "GenFORM",
    "genorder": "GenORDER",
    "geninteract": "GenINTERACT",
    "mcp": "MCP",
    "utils": "Utils",
    "client": "GenPRES.Client",
    "server": "GenPRES.Server",
    "ui": "GenPRES.Client",
}
SCOPE = re.compile(r"^\s*\w+\(([\w-]+)\)!?:")


def map_issues(issues, prs, landings, lib_of_file, short_names):
    """The libraries each issue maps to, by three readings: the shipped files of the pull requests GitHub records as
    closing it, the conventional scope of its title (fix(genform): ...), and the libraries its title or body names.
    The libraries counted for an issue come from the first reading that gives any, in that order, because the text
    names libraries in passing as often as the one at fault."""
    by_number = {p["number"]: (p.get("mergeCommit") or {}).get("oid") for p in prs.values()}
    files = {landing["hash"]: landing["files"] for landing in landings}
    patterns = library_names(short_names)
    out = {}
    for i in issues:
        by_pr = set()
        for n in i["prs"]:
            for f in files.get(by_number.get(n), {}):
                lib = lib_of_file(f)
                if lib:
                    by_pr.add(lib)
        m = SCOPE.match(i["title"])
        by_scope = {SCOPES[m.group(1).lower()]} & set(short_names) if m and m.group(1).lower() in SCOPES else set()
        text = f"{i['title']}\n{i['body']}"
        by_text = {s for s, p in patterns.items() if p.search(text)}
        first = by_pr or by_scope or by_text
        out[i["number"]] = {
            "by_pr": sorted(by_pr),
            "by_scope": sorted(by_scope),
            "by_text": sorted(by_text),
            "libraries": sorted(first),
            "method": "pr" if by_pr else "scope" if by_scope else "text" if by_text else None,
        }
    return out


def is_open(issue, at):
    """Whether an issue was open at a moment: opened before it, and not closed, or reopened after its last close."""
    if utc(issue["created"]) >= at:
        return False
    closes = [utc(c) for c in issue["closes"] if utc(c) < at]
    reopens = [utc(r) for r in issue["reopens"] if utc(r) < at]
    return not closes or bool(reopens and max(reopens) > max(closes))


def is_reported(issue):
    """Whether an issue is a likely reported problem rather than a work ticket: it is still open, or its first close
    came more than REPORT_HOURS after it was opened. An issue with no close time is counted as reported. A still open
    issue younger than REPORT_HOURS counts too, so the count is an upper bound until those issues close."""
    if issue["state"] == "OPEN" or not issue["closes"]:
        return True
    return (utc(issue["closes"][0]) - utc(issue["created"])).total_seconds() / 3600 > REPORT_HOURS


def issue_period(issues, mapping, lo, hi):
    """The problem reports of one period: opened, closed and reopened in it, how many of those opened are likely
    reported problems (is_reported), the days from opening to closing of the issues closed in it (median and largest),
    the issues open at its end, and the libraries the opened ones map to."""

    def inside(s):
        return s is not None and lo <= utc(s) < hi

    opened = [i for i in issues if inside(i["created"])]
    closes = [(i, c) for i in issues for c in i["closes"] if inside(c)]
    reopens = sum(inside(r) for i in issues for r in i["reopens"])
    days = [(utc(c) - utc(i["created"])).total_seconds() / 86400 for i, c in closes]
    open_at_end = sum(is_open(i, hi) for i in issues)
    libs = collections.Counter(lib for i in opened for lib in mapping[i["number"]]["libraries"])
    mapped = sum(bool(mapping[i["number"]]["libraries"]) for i in opened)
    return {
        "opened": len(opened),
        "reported": sum(is_reported(i) for i in opened),
        "closed": len(closes),
        "reopened": reopens,
        "open_at_end": open_at_end,
        "days_to_close_median": round(statistics.median(days), 1) if days else None,
        "days_to_close_max": round(max(days), 1) if days else None,
        "mapped": mapped,
        "libraries": dict(libs),
    }


def trace_period(commits, trace, lo, hi):
    """Of the commits authored in a period, how many carry a requirement or risk-control identifier in their
    message."""
    cs = [c for c in commits if lo <= utc(c["date"]) < hi]
    return {"commits": len(cs), "with_id": sum(c["hash"] in trace for c in cs)}


def soup_summary(soup):
    """The pinned third-party packages by source and group, direct and transitive, and the script references that pin
    no version."""
    by = collections.Counter()
    for p in soup["packages"]:
        by[(p["source"], p["group"], "direct" if p["direct"] else "transitive")] += 1
    return {
        "packages": len(soup["packages"]),
        "by": [{"source": s, "group": g, "kind": k, "count": n} for (s, g, k), n in sorted(by.items())],
        "script_refs": soup["script_refs"],
        "unpinned": len(soup["unpinned"]),
        "unpinned_files": sorted({u["file"] for u in soup["unpinned"]}),
    }
