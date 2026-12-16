"""Renders the metrics result as a Markdown digest (report.md) and a self-contained HTML page (report.html).

The HTML page draws its charts as inline SVG and its tables as HTML, so it opens from disk with no network and
no script needed to read it. The figures as data are in metrics.json, not in the page. Nothing here changes what is
measured: every figure comes from the result of
`metrics.period`, `metrics.survival`, `metrics.hotspots` and `metrics.verdict`.
"""

import datetime as dt
import math
import re

from collect import DOSING_SHORT
from fmt import CALL_TEXT, details, esc, month_name, num, pct
import render_units
from classc import REPORT_HOURS

SMALL_N = 15  # below this many landings or PRs a weekly rate is too noisy to read on its own
CHART_WEEKS = 26  # the weekly charts show at most this many recent weeks; the tables keep every week
AREA_MONTHS = 18  # months in the chart of follow-up fixes by area
CALL_WORDS = {
    "better": "Better",
    "worse": "Worse",
    "holding": "No change",
    "mixed": "Mixed",
    "small": "Not enough data",
    "context": "Context",
}


def call_word(m):
    """The word for a measure's call. A rate that was not called is "No detectable change": the test could not tell
    it from chance, which is not the same as the rate holding still. A level is an exact count, so its "No change"
    stands."""
    return "No detectable change" if m["call"] == "holding" and m["unit"] == "rate" else CALL_WORDS[m["call"]]


def dimension_word(d):
    """The word for a dimension's call: "No detectable change" when every measure behind it is a rate or context, with
    ", not counted" when the overall rule leaves the call out."""
    rates = all(m["unit"] == "rate" or m["call"] == "context" for m in d["measures"])
    word = "No detectable change" if d["call"] == "holding" and rates else CALL_WORDS[d["call"]]
    # a call the busy-week check does not support is shown but left out of the overall rule
    return word + (", not counted" if d.get("counted_call", d["call"]) != d["call"] else "")


OVERALL_WORDS = {
    "better": "Getting better",
    "worse": "Getting worse",
    "one_worse": "Worse in one area",
    "holding": "No change",
    "small": "Not enough data",
}


# formatting


def day(s):
    d = dt.date.fromisoformat(s)
    return f"{d:%b} {d.day}"


def last_day(p):
    """The last day of a period, as a date string; periods store the day after it."""
    return day(f"{dt.date.fromisoformat(p['end']) - dt.timedelta(days=1):%Y-%m-%d}")


def ci_text(ci):
    return "" if ci[0] is None else f"{100 * ci[0]:.0f}-{100 * ci[1]:.0f}%"


# tables, shared by both outputs


def table(head, rows):
    out = ["| " + " | ".join(head) + " |", "|" + "|".join("---" if i == 0 else "---:" for i in range(len(head))) + "|"]
    out += ["| " + " | ".join(r) + " |" for r in rows]
    return "\n".join(out)


def usage_rows(ps):
    for k, p in ps.items():
        u, v = p["usage"], p["volume"]["lines"]
        yield [
            k,
            num(u["commits"]),
            num(u["fix_commits"]),
            num(u["landings"]),
            num(u["direct_pushes"]),
            num(u["prs"]),
            num(v.get("src", 0)),
            num(v.get("tests", 0)),
            num(v.get("fsx", 0)),
            num(v.get("plans", 0)),
            num(p["volume"]["dosing_landings"]),
        ]


USAGE_HEAD = [
    "Period",
    "Commits",
    "Fix commits",
    "Merges",
    "Direct pushes",
    "PRs",
    "Shipped code lines",
    "Test lines",
    ".fsx lines",
    "Plan lines",
    "Dosing merges",
]


def build_rows(ps):
    for k, p in ps.items():
        n, f = p["gate"]["prs"], p["gate"].get("final_builds", {})
        yield [
            k,
            num(n),
            pct(f.get("green", 0), n),
            num(f.get("failed_check", 0)),
            num(f.get("failed_ci", 0)),
            num(f.get("unclassified", 0)),
            num(f.get("pending", 0)),
            pct(f.get("none", 0), n),
        ]


BUILD_HEAD = [
    "Period",
    "PRs",
    "Builds green",
    "Failed: test or check",
    "Failed: CI",
    "Failed: unclassified",
    "Still running",
    "No build",
]


def rate_text(f):
    return "" if f["rate_7d"] is None else f"{100 * f['rate_7d']:.0f}%" + ("" if f["complete"] else " *")


def follow_rows(ps):
    for k, p in ps.items():
        f = p["divergence"]["follow_up"]
        yield [
            k,
            num(f["landings_changing_src"]),
            rate_text(f),
            ci_text(f["rate_7d_ci"]),
            num(f["fixed_within_1h"]),
            "" if f["rate_after_24h"] is None else f"{100 * f['rate_after_24h']:.0f}%",
        ]


FOLLOW_HEAD = [
    "Period",
    "Merges that change shipped code",
    "Fixed within 7 d",
    "95% interval",
    "Fixed within 1 h",
    "Fixed after 1 d",
]


def area_rows(ps):
    for k, p in ps.items():
        a, t = p["divergence"]["follow_up_by_area"], p["divergence"]["fix_targets"]
        d, o = a["dosing"], a["other"]
        yield [
            k,
            num(d["landings_changing_src"]),
            num(d["fixed_within_7d"]),
            rate_text(d),
            num(o["landings_changing_src"]),
            num(o["fixed_within_7d"]),
            rate_text(o),
            num(t.get("earlier", 0)),
            num(t.get("own", 0)),
            num(t.get("untraced", 0)),
        ]


AREA_HEAD = [
    "Period",
    "Dosing merges",
    "Dosing, fixed within 7 d",
    "Dosing rate",
    "Other merges",
    "Other, fixed within 7 d",
    "Other rate",
    "Fixes of an earlier merge",
    "Fixes within their own PR",
    "Fixes not traced",
]


def tests_rows(ps):
    for k, p in ps.items():
        t = p["tests"]
        per_100 = f"{100 * t['rewritten_lines'] / t['src_lines']:.0f}" if t["src_lines"] else ""
        yield [
            k,
            num(t["landings_changing_src"]),
            num(t["rewrite_tests"]),
            pct(t["rewrite_tests"], t["landings_changing_src"]),
            ci_text(t["rate_ci"]),
            num(t["rewritten_lines"]),
            num(t["moved_lines"]),
            per_100,
            num(t["rewrite_golden"]),
        ]


TESTS_HEAD = [
    "Period",
    "Merges that change shipped code",
    "Rewriting tests",
    "Share",
    "95% interval",
    "Test lines rewritten",
    "Test lines moved",
    "Rewritten per 100 code lines",
    "Merges rewriting goldens",
]


def shape_rows(ps):
    for k, p in ps.items():
        s = p.get("shape")
        if not s:
            continue
        n, total = s["code_lines"], s["code_lines"] + s["doc_lines"] + s["comment_lines"]
        yield [
            k,
            num(s["files"]),
            num(n),
            num(s["test_lines"]),
            f"{s['test_lines'] / n:.2f}" if n else "",
            pct(s["repeated_lines"], n),
            pct(s["doc_lines"], total),
            f"{1000 * s['match'] / n:.1f}" if n else "",
            num(s["failwith"]),
            num(s["mutable"]),
            num(s["p90_file"]),
            num(s["files_over_1000"]),
        ]


SHAPE_HEAD = [
    "Period",
    "Code files",
    "Code lines",
    "Test lines",
    "Test lines per code line",
    "Repeated code",
    "Doc comments",
    "match per 1,000 lines",
    "failwith",
    "mutable",
    "90th percentile file",
    "Files over 1,000",
]

RULE_COLUMNS = (
    ("failwith", "failwith"),
    ("sprintf", "sprintf"),
    ("bare_hole", "Hole without specifier"),
    ("dot_index", "Dot indexing"),
    ("projection_lambda", "Lambda for _.Member"),
    ("block_comment", "(* *) comment"),
    ("interface_attribute", "Interface without attribute"),
    ("io_value", "Top-level IO value"),
)


def conformance_rows(ps):
    """Per period: each detector's hits per 1,000 code lines at the period's end, the undocumented share of the public
    module-level declarations, the migration scripts, and the pull requests over the size limit or naming no issue."""
    for k, p in ps.items():
        s, r = p.get("shape"), p.get("pull_requests", {})
        if not s or not s["code_lines"]:
            continue
        per_k = [f"{1000 * s[key] / s['code_lines']:.2f}" for key, _ in RULE_COLUMNS]
        yield [
            k,
            *per_k,
            pct(s["undocumented"], s["public_declarations"]),
            num(s["migration_scripts"]),
            f"{pct(r.get('over_limit', 0), r.get('changing_src', 0))} of {num(r.get('changing_src', 0))}",
            f"{pct(r.get('no_issue', 0), r.get('merged', 0))} of {num(r.get('merged', 0))}",
        ]


CONFORMANCE_HEAD = [
    "Period",
    *(f"{h} per 1,000" for _, h in RULE_COLUMNS),
    "Undocumented declarations",
    "Migration scripts",
    "PRs over 200 code lines",
    "PRs naming no issue",
]


LIBRARIES = (*DOSING_SHORT, "all")


def age_row(label, k):
    return [label, num(k["lines"]), pct(k["young_30"], k["lines"]), pct(k["young_90"], k["lines"])]


AGE_HEAD = ["Period", "Lines", "Under 30 days", "Under 90 days"]


def age_rows(w):
    for k, p in w.items():
        if p.get("age"):
            yield age_row(k, p["age"]["all"])


def library_rows(w):
    week = [k for k, p in w.items() if p.get("age")][-1]
    a = w[week]["age"]
    return [age_row("All four" if lib == "all" else lib, a[lib]) for lib in LIBRARIES if lib in a]


HOTSPOT_HEAD = ["File", "Library", "Lines changed", "Code lines", "Lines using match", "Changed times match"]


# definitions: (anchor, text); the first bold phrase of a text is its term

DEFINITIONS = [
    (
        "verdict",
        """**Verdict.** It compares the last four complete weeks with earlier weeks on six areas. A week is complete
once seven days have passed after it, so every merge in it has had its full chance of a fix. **Rates** are shares of
merges or PRs: a fix within 7 days, a build failing on a test, rewriting tests, PRs over the size limit, PRs naming no
issue, PRs merged without approval from someone other than the author, PRs merged before their required builds passed,
and fixes within 7 days of the dosing merges. A rate is compared with the 26 weeks before the last four, because the
longer comparison roughly doubles the chance of noticing a sustained 10-point move within eight weeks (from about a
third to about three quarters) without more false alarms. The share of PRs naming no issue is compared with the four
weeks just before instead: it fell steadily through 2026, and against half a year it would be called again every week.
Merges come in bursts, so the weekly counts vary more than chance alone would make them; the comparison allows for that
by the measured week-to-week variation (Pearson's chi-square per degree of freedom over eight-week blocks of all
complete weeks, never below one, averaged over the seven days a week could start on, because one start day alone can
give a figure far from the others). A rate is called better or worse only when the likely range of its change
(Newcombe's hybrid score interval) excludes zero. The eight rates are tested together, each at 0.05/8 (the 99.4% in the
notes), so when nothing has changed the eight together raise a false alarm in at most 5% of weeks. With fewer than 15
merges or PRs in either period a rate says not enough data. The note under each rate gives the recent rates at which it
would be called, and the true rate at which a real change would be called 80% of the time. That second figure is a
normal approximation: the recent rate varies by the measured variation, and so does the compared rate around its
observed value, so a simulation through the call itself calls it 77% to 91% of the time. The note also checks a call
again against the larger variation of the busy weeks (15 or more merges or PRs), because the overall figure comes mostly
from quiet weeks. Its 26-week trend is a logistic regression on the week, widened by the same variation, given as the
change in odds per four weeks. It is not read when the share in the last four weeks is above 95% or below 5%, because
near either end a few points are a large change in odds. **Levels** are exact counts of the code at the end of each
four-week period (test lines per code line, file size, rule-breaking lines per 1,000 code lines). They have no chance
variation, so a change is called at a fixed step: 10% of the earlier value, one point for the repeated-code and
undocumented shares. The steps are a choice of how much change is worth reporting. A level is called only when it is
past the step at the end of the week before the last as well, so a value that touches the step in one week is not
called. **Code still there a month later** is the share of the lines present at the end of a month that are still
present a month after. It compares the last three months with the three before, so it lags the weeks by one to two
months, and is called at five points. It is not compared when a period has fewer than 2,000 lines at month end, or when
the older code lost fewer than 1,000 lines in the months after: a quiet month leaves every line in place whatever its
quality. Both limits are a choice. Lines rewritten in the month they were written, as on a PR branch before it merges,
are shown beside it and do not count. An area is better when one of its measures is better and none worse, worse the
other way round, mixed when both. Overall: worse in two or more areas is getting worse; worse in one says worse in that
area; better in more than half the areas compared and worse in none is getting better; otherwise no change. An area that
moved both ways counts as compared and as neither better nor worse. A rate call that would not hold at the variation of
the busy weeks is shown but does not count. The dosing share of merges, the fixes per 1,000 lines, the problem reports
and the dosing rewrites are shown for context and do not count.""",
    ),
    (
        "weekly",
        """**Weekly rates against their baseline.** Each rate of the verdict as one point per week, with the rate it is
compared with as the centre line (the 26 weeks before the recent four, or the four weeks just before for the share of
PRs naming no issue). The limits of a week are 3 standard deviations of that week's rate around the centre, from the
number of merges or PRs in the week and widened by the week-to-week variation of the verdict (a p-chart with the week as
the unit). A week with fewer than 15 trials, or where the rate is so near 0 or 100% that fewer than 5 events (or
non-events) are expected, has no limits, because the normal limits fail there. A point outside its limits is red. A
single week outside the limits is weaker evidence than the verdict, which pools four weeks. The latest week is hollow:
for the rates of 7-day fixes it is still open, and for the others it is complete but not yet in the verdict's window.
**Weeks of similar volume.** The pace of merging roughly tripled from September, so the 26 baseline weeks mix two paces.
The verdict note also compares the recent rate with the complete weeks of the last 52 before the recent window whose
merges to shipped code were between half and twice the recent weekly mean, with the same method and variation, and the
dashed line is that rate. Fewer than four such weeks are not compared. **Counting the latest week.** A rate that needs
no seven days of follow-up (not the 7-day fix rates) is also worked out over the last four weeks including the newest
one, against the same baseline rule, so the verdict's window, which ends at the last complete week for all rates alike,
does not hide the newest week; the call of the verdict is unchanged by it. **Merges that change a .fs file.** Blame
reaches only `.fs` lines, so a merge that changes only project, property, sql, json or sass files cannot be fixed in a
way the 7-day rate sees; the note gives the rate without them beside the rate with them, which stays the one that is
called. **Counts beside shares.** A share is shown with the count and total it is made of. A share where smaller is
better whose total grew more than 20% over the compared span is called on its count, at a relative step of 10% of the
earlier count (the verdict's count is held to the same last-week persistence as its share), and a share that fell while
its count did not fall past the step is said to have fallen by dilution. A count that rose past the step while the added
items carry a smaller share than the earlier ones is called no change, because the new items are better than the old
stock. **Test lines rewritten** per 100 shipped lines merged, and per 1,000 existing test lines a week (the mean over
the weeks of the test lines at each week's start and end) are context beside the share of merges that rewrite tests,
which counts a one-line and a thousand-line rewrite alike.""",
    ),
    (
        "manage",
        """**Is the code getting harder to manage.** The structure figures the report already reads, at the
month ends six, three and one month back and at the end of the week just ended, each compared over the six months.
Harder means: more files over 1,000 code lines, larger files at the 90th percentile, more functions nested more than
four levels deep, more code in repeated six-line blocks, more modules that a busy module depends on (the 90th
percentile of the modules each module uses), a larger share of modules that use the single most-used module (how far
one change can ripple), more exceptions to the dependency rule, fewer test lines per code line, a larger share of
public functions that no test names directly, and a larger share of public declarations without a /// comment. Each
is an exact count, so a change is called at a fixed step: 10% of the value six months ago for a count, a ratio or a
share under 10%, one point for a larger share. A share where smaller is better whose total grew more than 20% over
the six months is called on its count instead, because a share falls by growth alone, and is said to have fallen by
dilution when the count did not fall past the step; a count that rose while the added items are better than the earlier
ones is called no change; reach is exempt. Each share is shown with the count it is made of.
Splitting files into smaller ones changes the per-file and per-module figures by itself, which is why reach is a share
of all modules rather than a count.""",
    ),
    (
        "period",
        """**Period.** Weeks run from Wednesday 00:00 to the next Wednesday, the day the report is run, so the week just
ended is the week since the last run; months are calendar months. Every time is taken in UTC. Commits are
placed by author date, merges and PRs by the time they reached the branch.""",
    ),
    (
        "landing",
        """**Merge.** A change that reached master: a merged PR, or a commit pushed straight to master (in git terms, a
first-parent commit of the branch). Lines
changed are counted against the first parent, renames followed, binary files left out.""",
    ),
    (
        "src",
        """**Shipped code.** Files under `src/` that are not scripts, notebooks, documents or lock files. **Plan
lines** are under `docs/implementation-plans/`. **Dosing merges** change shipped code of GenORDER, GenSOLVER, GenFORM
or GenUNITS, under their current names or the earlier GenOrder, GenSolver, GenForm and GenUnits.""",
    ),
    (
        "builds",
        """**Build outcome.** How the required builds on the head commit of a PR ended (Ubuntu and Windows, and
macOS on a PR where it ran, because it left the build matrix on 2 December 2026), taking the latest run of each
whenever it ran, so a build rerun after merge counts by its rerun. **Green**: all of them succeeded.
**Failed: test or check**: the log of a failed build shows a failing test or project check; this is the outcome that
matters. **Failed: CI**: every failure was the pipeline itself (a runner process killed with exit code
137, NuGet failing inside a script, or a cancelled run). **Unclassified**: a build failed but GitHub no longer keeps its
log, which applies to PRs older than about 90 days at the first run. **No build**: no required build ran, as for a PR
that changes only documents. **Pending**: a required build was still running when the PR was read; it is counted apart,
left out of the build rate (and of the merged-before-green rate when no required build had finished) and read again on
the next online run. **Merged before the builds passed** is the share of
merged PRs whose required builds, and the commit-lint check, had not all passed when the PR merged (a run that finished
green before the merge counts as passed). Branch protection asks for them, but an administrator may merge past it, so
the share says what happened. Beside it the figures say whether any commit of the PR ever had all required builds green
and how the push build on master ended for the merge, or not fetched yet until an online run has fetched them. **The
habit** is the unbroken run of weeks, ending at the latest week, in which at least half of the merges were made
before the builds passed.""",
    ),
    (
        "followup",
        """**Fixed within 7 d.** The share of merges that change shipped code whose lines a `fix` commit from
another merge changes within seven days, found by blame (the SZZ method) over the code lines the fix changes,
ignoring whitespace and comments, with renames followed. It is an upper bound on defects, not a defect count: of 20
counted pairs of a fix and a merge checked by hand, 7 were a defect that merge introduced (95% interval 18 to 57%);
most of the others were real fixes whose blame fell on lines the merge had only renamed, moved or re-signed. A second
sample of 40 pairs from merges since 15 September, read by a language model and not by a domain reviewer, found 9
(22%, 12 to 38%, or 10 to 39% counting the pairs of one fix together; the pairs came from blame without rename
detection, and one rename fix accounts for six of them). Additions-only fixes and
fixes not labelled `fix` cannot be traced, which a hand check found rare. A rate marked * is still open: its seven
days for fixes to arrive have not all passed, and it can still rise. **Fixed within 1 h** counts the merges needing a
fix that soon, the feature-then-fix pairs. **Fixed after 1 d**
leaves out the fixes made within a day.""",
    ),
    (
        "area",
        """**7-day fixes by area.** The 7-day fix rate computed separately for merges that change shipped
code of a dosing library (a dosing merge, even if it changes other code too) and for the other merges that change
shipped code. Same method and caveats as the overall rate. A week often has fewer than 15 dosing merges, so the
weekly rates are in the tables only and the chart is monthly; even a month of 60 dosing merges has a 95% interval
about 20 points wide. **Expected for merges of that size**: the fixes the merges would have needed at the rate of
the 26 weeks before, taken separately for each area and each size band (up to 50, 51 to 200, 201 to 1,000 and over
1,000 changed shipped lines), and added up. It separates riskier work from bigger merges: merge size is the strongest
single predictor of a later fix found in this repository, and a model of nine change measures
did not rank merges better than size alone. In the month chart it is drawn when the 26 weeks hold at least 30
merges of the area; in the verdict note it is context and does not enter the call.""",
    ),
    (
        "merges",
        """**How many merges.** The merges that change shipped code in each month, split into dosing merges and
the rest, as in the chart by area. The overall 7-day fix rate is a mix of the two areas, so when the share of dosing
merges moves, the overall rate moves with it even if neither area changes; the expected rate in the verdict note
allows for that.""",
    ),
    (
        "targets",
        """**Fix commits by what they repair.** Each `fix` commit, placed by its author date, by the merges of the
commits that blame finds behind the shipped `.fs` lines it changes. **An earlier merge**: at least one of those
lines came from another merge; these fixes are what the 7-day fix rate counts. **Its own PR, before merge**: all of
them came from commits of the same merge, which for a PR is a fix made on its branch before it merged and does not
appear in the 7-day fix rate. **Not traced**: the fix only adds lines, or changes no shipped `.fs` line. A commit
pushed straight to master is its own merge, so before 2026, when most work was pushed directly, a fix
could not fall in the second group; compare months of that period with care. Only commits whose subject starts with
`fix` count, so such fixes filed as `feat` or `refactor` are missed.""",
    ),
    (
        "survival",
        """**Line survival.** The shipped `.fs` lines written in a month are the lines its non-merge
commits add, by author date, with renames and copies followed. A line is still present at a snapshot when blame there
names a commit of that month as the last to change it, with moved and copied lines followed and reformatting
commits looked through, so a line that only moved in a file split stays with its month while a line that was
reformatted or rewritten leaves it. The snapshots are the last merge before each month end and the latest merge. The
share at the month end is below 100% when lines were written and rewritten within the month, as happens
on a PR branch before it merges; a line written on the last day of the month has had one day to disappear, so months
whose work merged late in the month read high. The current month is still partial.""",
    ),
    (
        "rewrite",
        """**Rewriting tests.** A merge that changes shipped code and also deletes or changes at least one
existing line of a test `.fs` file, where that line does not reappear anywhere among the lines the same merge
adds. Whitespace is ignored, so a test moved to another file or re-indented counts as **moved**, not rewritten; blank
and comment-only lines are left out. A test that changes in the same merge as the code it checks no longer checks
that code independently, so a rising share means less of the change is verified against an expectation set before
it. It is not a fault count: a deliberate change of behaviour has to change its tests. **Rewritten per 100 code
lines** relates the rewritten test lines to the shipped code lines the merges changed. **Merges rewriting
goldens** counts merges of any kind that rewrite a line of a golden test file.""",
    ),
    (
        "age",
        """**Age of the dosing code.** At the end of each week the shipped `.fs` files of GenORDER, GenSOLVER,
GenFORM and GenUNITS are blamed line by line, following moved and copied lines and looking through reformatting
commits. Each current line belongs to the commit that last changed it, and is **young** when that commit's author
date is fewer than 30 or 90 days before the end of the week. A high young share means much of the dosing code was
rewritten recently; a rewrite makes a line young even when it repeats older logic, so read this as churn, not as new
behaviour.""",
    ),
    (
        "shape",
        """**Shape of the code.** The shipped `.fs` files and the test `.fs` files at the latest merge of each
period. **Code lines** are neither blank nor a comment; **test lines** are the non-blank lines of the test files.
**Repeated code** is the share of code lines inside a block of six consecutive code lines that occurs more than
once, in the same file or another, with whitespace ignored; a near-copy with one changed name is missed, so this
is a lower bound. **Doc comments** is the share of `///` lines among code and comment lines. **match**, **failwith**
and **mutable** count the code lines that use the keyword; the counts show whether a coding rule is followed, and
match per 1,000 lines is a rough measure of branching. File sizes are in code lines.""",
    ),
    (
        "conformance",
        """**Following the coding rules.** Detectors of the rules in AGENTS.md and the coding
instructions, run on the code lines of the shipped `.fs` files at the end of each period, with string literals and
triple-quoted templates left out: `failwith`; `sprintf` or `String.Format` other than a `sprintf "%A"` dump; an
interpolation hole without a format specifier (the Fable client left out, whose JSX holes take none); indexing with a
dot; a lambda that only projects a member, where `_.Member` would do; a `(* *)` comment; an interface without
`[<Interface>]`; and a top-level value with no parameters whose right-hand side reaches IO (file, environment, web,
clock). **Undocumented declarations** are the public module-level `let`, `type` and `module` declarations without a
`///` line above them; members, record fields and union cases are not checked, so this is a lower bound.
**Migration scripts** are the `.fsx` files under `src/*/Scripts/` that name an issue or a plan in their opening
lines. **Pull requests over 200 code lines** change more than 200 lines of F#, SQL and project files under `src/`,
the limit in CONTRIBUTING.md; **naming no issue** means no issue or plan number in the merge subject, title or body
other than the pull request's own. Release pull requests are left out of both.""",
    ),
    (
        "hotspots",
        """**Hotspots.** The files of the four dosing libraries present at the latest merge, ranked by
the lines the merges of the last 90 days changed in them (renames followed) times the number of their code lines
that use `match`. A file that is both changing and branching is hard to review. A file created by a split of another
in those 90 days counts the moved lines as changed. **The check under the table** asks whether the ranking points at
later fixes: at each of the last 12 month ends with 90 days after it, the dosing files are ranked as above and taken
from the top until 20% of the dosing code is covered, and the file touches of the fixes that reached another merge's
lines within seven days in the 90 days after are counted in those files. It is set against a random order and
against ranking by size or by change alone. The 90-day windows overlap, the touches are few, and fixes in files
created after a month end (most often by a file split) cannot be ranked there, so it is a sanity check, not a
measure of accuracy.""",
    ),
]
DEFINITIONS += render_units.DEFINITIONS


def inline(text):
    """Turn the bold and code marks of a definition into HTML."""
    text = esc(re.sub(r"\s*\n\s*", " ", text))
    return re.sub(r"`(.+?)`", r"<code>\1</code>", re.sub(r"\*\*(.+?)\*\*", r"<strong>\1</strong>", text))


# the verdict


def measure_value(m, side):
    """One side of a measure as (figure, detail): a rate with its counts and interval, or a level."""
    v = m[side]
    if m["unit"] == "rate":
        if v["rate"] is None:
            return "none", f"n={v['n']}"
        return f"{100 * v['rate']:.0f}%", f"{v['k']} of {v['n']}; {100 * v['ci'][0]:.0f} to {100 * v['ci'][1]:.0f}%"
    figure = "none" if v["value"] is None else level_value(m["unit"], v["value"])
    return figure, (f"{v['k']:,} of {v['n']:,}" if v.get("k") is not None and v["value"] is not None else "")


def level_value(unit, x):
    """A level as its unit shows it: a ratio to two places, a share as a percentage to one, a count with commas."""
    return f"{x:.2f}" if unit == "ratio" else f"{100 * x:.1f}%" if unit == "share" else num(x)


def measure_text(m, side):
    figure, detail = measure_value(m, side)
    return f"{figure} ({detail})" if detail else figure


def window_text(v):
    """The two windows as dates, each from its first day to its last."""

    def span(s):
        return f"{day(s['start'])} to {last_day(s)}"

    text = f"the last 4 complete weeks ({span(v['recent_span'])}) with the 4 before ({span(v['earlier_span'])})"
    if v.get("baseline_span"):
        text += (
            f"; a rate with the {v['baseline_weeks']} weeks before ({span(v['baseline_span'])}), except the "
            f"share of PRs naming no issue"
        )
    return text


VERDICT_HOW = (
    "A week is complete once seven days have passed for fixes to its merges to arrive, so the verdict "
    "ends a week before the run. A rate (a share of merges or PRs) is called better or worse only when the "
    "change is larger than chance would explain. The note under it gives the recent rates that would be "
    "called, and the true rate at which a real change would be called 80% of the time. A rate call that "
    "would not hold in busy weeks is shown but does not count toward the overall result. A level (a count "
    "of the code at the end of each window) is called when it moves past a fixed step and is past it at the "
    "end of the week before as well. Code still there a month later is compared by month written, so it "
    "lags the weeks."
)


NEAR_CALL = 0.8  # an uncalled rate this far from the compared rate toward the call threshold is named as close


def threshold(m):
    """The recent rate, as a fraction, at which the measure would be called in the direction it moved, rounded away
    from the compared rate as the note rounds it; None when no rate on that side would be called."""
    seen, r, b = m.get("detectable"), m["recent"].get("rate"), m["earlier"].get("rate")
    if not seen or r is None or b is None:
        return None
    if r >= b:
        return math.ceil(1000 * seen["above"]) / 1000 if seen.get("above") is not None else None
    return math.floor(1000 * seen["below"]) / 1000 if seen.get("below") is not None else None


def near_call(m):
    """True for a rate that was not called but moved at least NEAR_CALL of the way from the compared rate to the rate
    that would be called."""
    t, r, b = threshold(m), m["recent"].get("rate"), m["earlier"].get("rate")
    return (
        m["unit"] == "rate"
        and m.get("raw_call", m["call"]) == "holding"
        and t is not None
        and t != b
        and (r - b) / (t - b) >= NEAR_CALL
    )


def detectable_sides(seen):
    """The recent rates at which a call would be made, or the true rates at which it would be made 80% of the time, as
    text: below x% and above y%, each rounded away from the compared rate so the figure shown is on the called side.
    seen is a dict with the keys below and above. Empty for a side with no such rate."""
    return [
        x
        for x in (
            f"below {math.floor(1000 * seen['below']) / 10:g}%" if seen.get("below") is not None else None,
            f"above {math.ceil(1000 * seen['above']) / 10:g}%" if seen.get("above") is not None else None,
        )
        if x
    ]


def short_note(m):
    """The note of a measure in one plain line: for a rate, the move, where it would be called, whether a call holds
    in busy weeks, the trend and the expected rate; for anything else, the note's first clause."""
    if m["unit"] != "rate" or not m.get("difference") or m.get("raw_call", m["call"]) == "context":
        return m["note"].split(";")[0] if m["note"] else ""
    rc, ec = m["recent"], m["earlier"]
    b = ec["rate"]
    parts = [f"{round(100 * (rc['k'] / rc['n'] - ec['k'] / ec['n'])):+d} points against the {ec['weeks']} weeks before"]
    t = threshold(m)
    if m.get("raw_call", m["call"]) == "holding" and t is not None:
        side = f"{'above' if t > b else 'below'} {100 * t:g}%"
        seen = m.get("detectable") or {}
        band = " or ".join(detectable_sides(seen))
        strong = " or ".join(detectable_sides(m.get("power") or {}))
        parts.append(
            f"close to a call, which comes {side}"
            if near_call(m)
            else f"a recent rate {band} would be called" + (f", a true rate {strong} 80% of the time" if strong else "")
        )
    if m.get("call_survives_busy") is False:
        parts.append("the call would not hold in busy weeks")
    tr = m.get("trend")
    if tr and not tr.get("near_edge") and (tr["ci"][0] > 1 or tr["ci"][1] < 1):
        parts.append(f"{'rising' if tr['ci'][0] > 1 else 'falling'} over {tr['weeks']} weeks")
    e = m.get("expected")
    if e and e.get("n"):
        parts.append(f"{100 * e['rate']:.0f}% expected for merges of that size")
    r = m.get("reachable")
    if r and r["recent"]["n"] and r["earlier"]["n"]:
        parts.append(
            f"over the merges that change a .fs file, which blame can reach, {100 * r['recent']['rate']:.1f}% "
            f"against {100 * r['earlier']['rate']:.1f}%"
        )
    c = m.get("comparable")
    if c:
        parts.append(f"against {c['weeks']} weeks of similar volume, {100 * c['rate']:.0f}%, {CALL_TEXT[c['call']]}")
    lt = m.get("latest")
    if lt and (m.get("show_latest") or lt["call"] != m.get("raw_call", m["call"])):
        parts.append(
            f"with the latest week counted, {100 * lt['recent']['rate']:.0f}% ({lt['recent']['k']} of "
            f"{lt['recent']['n']}), {CALL_TEXT[lt['call']]}"
        )
    return "; ".join([*parts, *m.get("short_extra", [])])


def verdict_html(v):
    out = [
        f'<section class="verdict" id="verdict"><h2>Are recent changes causing more problems?</h2>'
        f'<div class="overall {esc(v["overall"]["word"])}">'
        f'<span class="word">{esc(OVERALL_WORDS[v["overall"]["word"]])}</span></div>'
        f'<p class="sub">Compares {esc(window_text(v))}. {esc(VERDICT_HOW)} '
        f'<a href="#d-verdict">Rules</a>.</p><div class="dims">'
    ]
    for d in v["dimensions"]:
        rows = []
        for m in d["measures"]:
            short = short_note(m)
            note = (f'<div class="note">{esc(short)}</div>' if short else "") + (
                f'<details class="note"><summary>Full note</summary>{esc(m["note"])}</details>'
                if m["note"] and m["note"] != short
                else ""
            )
            cells = "".join(
                f'<td><span class="fig">{esc(measure_value(m, side)[0])}</span>'
                f'<span class="detail">{esc(measure_value(m, side)[1])}</span></td>'
                for side in ("recent", "earlier")
            )
            rows.append(
                f"<tr><th>{esc(m['label'])}{note}</th>{cells}"
                f'<td><span class="call {esc(m["call"])}">{esc(call_word(m))}</span></td></tr>'
            )
        out.append(
            f'<div class="dim"><div class="head"><h3>{esc(d["label"])}</h3>'
            f'<span class="call big {esc(d["call"])}">{esc(dimension_word(d))}</span></div>'
            f'<p class="q">{esc(d["question"])}</p><table class="measures"><thead><tr><th>Measure</th>'
            f"<th>Last 4 weeks</th><th>Before</th><th></th></tr></thead><tbody>{''.join(rows)}</tbody></table></div>"
        )
    return "".join(out) + "</div></section>"


def verdict_md(v):
    rows = []
    for d in v["dimensions"]:
        rows.append([f"**{d['label']}**", f"**{dimension_word(d)}**", "", ""])
        for m in d["measures"]:
            short = short_note(m)
            rows.append(
                [
                    m["label"] + (f" ({short})" if short else ""),
                    call_word(m),
                    measure_text(m, "recent"),
                    measure_text(m, "earlier"),
                ]
            )
    notes = [
        f"- {m['label']}: {m['note']}."
        for d in v["dimensions"]
        for m in d["measures"]
        if m["note"] and m["note"] != short_note(m)
    ]
    return "\n".join(
        [
            f"Compares {window_text(v)}. {VERDICT_HOW} The rules are in the definitions in report.html.",
            "",
            table(["Area and measure", "Call", "Last 4 weeks", "Before"], rows),
            *(["", "Full notes:", "", *notes] if notes else []),
        ]
    )


# is the code getting harder to manage

MANAGE_CSS = {"harder": "worse", "easier": "better"}


def manage_value(r, x, counts=None):
    """A level of a table row as text; a share with the count and total it is made of in brackets."""
    if x is None:
        return ""
    text = level_value(r["unit"], x)
    return f"{text} ({num(counts[0])} of {num(counts[1])})" if counts and counts[1] else text


def manage_values(r):
    """The cells of a table row, one per date."""
    return [manage_value(r, x, c) for x, c in zip(r["values"], r.get("counts") or [None] * len(r["values"]))]


def manage_lead(g):
    """One answer to whether the code is getting harder to work on, then what moved each way."""
    h, e = [x.lower() for x in g["harder"]], [x.lower() for x in g["easier"]]
    word = (
        "Harder to manage"
        if h and not e
        else "Easier to manage"
        if e and not h
        else "Mostly harder to manage"
        if len(h) > len(e)
        else "Mostly easier to manage"
        if len(e) > len(h)
        else "Mixed"
        if h
        else "No change"
    )
    text = f"Over six months, harder on {names_text(h)}" if h else "Over six months, nothing got harder"
    text += f"; easier on {names_text(e)}." if e else "; nothing got easier."
    return word, text


def names_text(xs):
    return " and ".join(xs) if len(xs) <= 2 else ", ".join(xs[:-1]) + " and " + xs[-1]


MANAGE_NOTE = (
    "Each figure is an exact count of the code at that date, so there is no chance variation to allow for. "
    "A change is called at a fixed step: 10% of the value six months ago for a count, a ratio or a share "
    "under 10%, one point for a larger share. The steps are a choice of how much change is worth "
    "reporting. A share is shown with the count it is made of. Where its total (functions, code lines, public "
    "declarations) grew more than 20% over the six months, the call is on the count, because a share falls "
    "by growth alone, and a row says when its share fell by dilution. Files were split into many smaller "
    "ones over these months ({0} source files six months ago, {1} now), which moves the per-file and "
    "per-module figures by itself. This section enters no verdict."
)


PACE_STEP = 1.5  # a change in merges a week by this factor or more is named as a faster or slower pace


def pace_text(v):
    """Merges to shipped code and those needing a fix within 7 days, per week, in the verdict's recent weeks against
    its baseline weeks. A steady fix rate at a higher pace still means more repairs a week, which no rate shows.
    Empty when the verdict carries no 7-day fix measure."""
    m = next(
        (
            m
            for d in v["dimensions"]
            for m in d["measures"]
            if m["label"] == "Merges whose code needed a fix within 7 days"
        ),
        None,
    )
    if not m or not m["earlier"].get("weeks"):
        return ""
    r, e = m["recent"], m["earlier"]

    def weeks(span):
        return (dt.date.fromisoformat(span["end"]) - dt.date.fromisoformat(span["start"])).days // 7

    rw, ew = weeks(v["recent_span"]), e["weeks"]
    merges, base = r["n"] / rw, e["n"] / ew
    fixes, base_fixes = r["k"] / rw, e["k"] / ew
    factor = merges / base if base else None
    word = (
        "Faster"
        if factor and factor >= PACE_STEP
        else "Slower"
        if factor and factor <= 1 / PACE_STEP
        else "About the same pace"
    )
    bugs = next(
        (m for d in v["dimensions"] for m in d["measures"] if m["label"] == "Problem reports opened per week"), None
    )
    likely = next(
        (m for d in v["dimensions"] for m in d["measures"] if m["label"] == "Likely reported problems opened per week"),
        None,
    )
    reports = (
        f" Problem reports opened: {bugs['recent']['value']:.1f} a week against {bugs['earlier']['value']:.1f}"
        + (
            f", of which likely reported problems, open longer than {REPORT_HOURS} hours or still open, "
            f"{likely['recent']['value']:.1f} against {likely['earlier']['value']:.1f}"
            if likely and likely["earlier"]["value"] is not None
            else ""
        )
        + "."
        if bugs and bugs["earlier"]["value"] is not None
        else ""
    )
    return (
        f"{word}. {merges:.0f} merges to shipped code a week against {base:.0f} in the {ew} weeks before, and "
        f"{fixes:.0f} a week needed a fix within 7 days against {base_fixes:.0f}.{reports} The rates below are "
        f"per merge, so a steady rate at a faster pace still means more repairs a week."
    )


def in_short(result):
    """The two answers the report exists for, before any detail: is the code getting harder to manage, and is the
    work going worse, each as the word of its section and its one-line reason."""
    v = result["verdict"]["overall"]
    word, text = manage_lead(result["manageability"])

    # the measures behind the call, by name and figure, so the line says what moved rather than only where
    def lower(m):
        return m["label"][0].lower() + m["label"][1:]

    def figures(m):
        return f"{measure_value(m, 'recent')[0]} against {measure_value(m, 'earlier')[0]}"

    every = [m for d in result["verdict"]["dimensions"] for m in d["measures"]]
    moved = {
        c: [
            f"{lower(m)}, {figures(m)}"
            + (", though the call would not hold in busy weeks" if m.get("call_survives_busy") is False else "")
            for m in every
            if m["call"] == c
        ]
        for c in ("worse", "better")
    }
    near = [
        f"{lower(m)}, {figures(m)}, which would be called "
        f"{'above' if threshold(m) > m['earlier']['rate'] else 'below'} "
        f"{100 * threshold(m):g}%"
        for m in every
        if near_call(m) and "raw_call" not in m
    ]
    return [
        ("Is the code getting harder to manage?", f"{word}. {text}"),
        *([("How much is changing?", pace)] if (pace := pace_text(result["verdict"])) else []),
        (
            "Are recent changes causing more problems?",
            f"{OVERALL_WORDS[v['word']]}. {v['text']}"
            + "".join(f" {CALL_WORDS[c]}: " + "; ".join(moved[c]) + "." for c in ("worse", "better") if moved[c])
            + (" Close to a call but not called: " + "; ".join(near) + "." if near else ""),
        ),
    ] + (
        [(CLASS_C_QUESTION, "{0}. {1}".format(*class_c_lead(result["class_c_alignment"])))]
        if result.get("class_c_alignment")
        else []
    )


def manage_md(g):
    rows = [
        [r["label"] + (f" ({r['note']})" if r["note"] else ""), *manage_values(r), r["call"].capitalize()]
        for r in g["rows"]
    ]
    return "\n".join(
        [
            MANAGE_NOTE.format(num(g["modules"][0]), num(g["modules"][-1])),
            "",
            table(["Measure", *g["points"], "Over six months"], rows),
        ]
    )


def note_html(n):
    return f'<div class="note">{esc(n)}</div>' if n else ""


def call_html(css, text):
    return f'<td><span class="call {css}">{esc(text)}</span></td>'


def level_table_html(g, last, css, text):
    """The table of a levels section: a row per measure with its note, its value at each date, and its call, drawn
    with the class css(call) and the words text(row)."""
    head = "".join(f"<th>{esc(x)}</th>" for x in ["Measure", *g["points"], last])
    rows = "".join(
        f"<tr><th>{esc(r['label'])}{note_html(r['note'])}</th>"
        + "".join(f'<td><span class="fig">{esc(x)}</span></td>' for x in manage_values(r))
        + call_html(css(r["call"]), text(r))
        + "</tr>"
        for r in g["rows"]
    )
    return (
        f'<div class="scroll"><table class="measures"><thead><tr>{head}</tr></thead><tbody>{rows}</tbody></table></div>'
    )


def lead_html(anchor, question, css, word, note):
    """The head of a section that answers a question: the question, the one-word answer and the section's note."""
    return (
        f'<section class="verdict" id="{anchor}"><h2>{esc(question)}</h2>'
        f'<div class="overall {css}"><span class="word">{esc(word)}</span>'
        f'</div><p class="sub">{esc(note)}</p>'
    )


def manage_html(g):
    word, _ = manage_lead(g)
    css = "worse" if "harder" in word.lower() else "better" if "easier" in word.lower() else "holding"
    return (
        lead_html(
            "manage",
            "Is the code getting harder to manage?",
            css,
            word,
            MANAGE_NOTE.format(num(g["modules"][0]), num(g["modules"][-1])),
        )
        + level_table_html(
            g, "Over six months", lambda c: MANAGE_CSS.get(c, "context"), lambda r: r["call"].capitalize()
        )
        + "</section>"
    )


# is the evidence for a class C case getting stronger

CLASS_C_QUESTION = "Is the evidence for a class C case getting stronger?"
CLASS_C_CSS = {"stronger": "better", "weaker": "worse", "not started": "worse", "absent": "worse"}
CLASS_C_NOTE = (
    "The figures of this report that bear on an activity IEC 62304 asks of class C software, the standard "
    "an MDR technical file usually cites for software (unverified, as are the clause numbers). A level is "
    "an exact count at each date, called at the steps of the manageability table, against six months ago or the "
    "first date it was measured; one that is zero at every date is not started. A rate reuses the "
    "verdict's call, except the build on master, which is tested the same way but is not part of the verdict. Nothing here is a statement of conformity: it says which way the evidence moves."
)


def class_c_lead(g):
    """One answer to whether the class C evidence is getting stronger, then what moved each way and what has not
    started."""
    s, w, n, a = g["stronger"], g["weaker"], g["not_started"], g.get("absent", [])
    gaps = len(w) + len(n) + len(a)
    word = (
        "Stronger"
        if s and not gaps
        else "Weaker"
        if gaps and not s
        else "Mostly stronger"
        if len(s) > gaps
        else "Mostly weaker"
        if gaps > len(s)
        else "Mixed"
        if s
        else "No change"
    )
    parts = ([f"stronger on {names_text(s)}"] if s else []) + ([f"weaker on {names_text(w)}"] if w else [])
    text = (
        ("; ".join(parts) or "nothing moved")
        + (f"; absent from nearly every change: {names_text(a)}" if a else "")
        + (f"; not started: {names_text(n)}" if n else "")
        + "."
    )
    return word, text[0].upper() + text[1:]


def class_c_call(r):
    return r["call"].capitalize() + (f" since {r['since'][0].lower() + r['since'][1:]}" if r.get("since") else "")


def class_c_rate_rows(g):
    """The class C reading of the verdict's rates: the label, what the rate is evidence of, and its direction. The
    figures stay in the verdict table, so they are not repeated here."""

    def word(r):
        return (
            f"Absent ({100 * r['recent']['k'] / r['recent']['n']:.0f}% of recent merges without it)"
            if r["call"] == "absent"
            else r["call"].capitalize() + (", close to a call" if r.get("measure") and near_call(r["measure"]) else "")
        )

    def note(r):
        return "; ".join([r["note"], *(r.get("measure") or {}).get("short_extra", [])])

    return [[r["label"], note(r), word(r)] for r in g["rates"]]


def class_c_md(g):
    rows = [[r["label"] + f" ({r['note']})", *manage_values(r), class_c_call(r)] for r in g["rows"]]
    rates = [[f"{label} ({n})", call] for label, n, call in class_c_rate_rows(g)]
    return "\n".join(
        [
            CLASS_C_NOTE,
            "",
            table(["Measure", *g["points"], "Direction"], rows),
            "",
            table(["Rate, last 4 complete weeks (figures in the verdict table)", "Direction"], rates),
        ]
    )


def class_c_html(g):
    word, _ = class_c_lead(g)
    css = "better" if word.startswith(("Stronger", "Mostly stronger")) else "worse" if "eaker" in word else "holding"

    def css_of(c):
        return CLASS_C_CSS.get(c, "context")

    rates = "".join(
        f"<tr><th>{esc(label)}{note_html(n)}</th>" + call_html(css_of(r["call"]), c) + "</tr>"
        for r, (label, n, c) in zip(g["rates"], class_c_rate_rows(g))
    )
    return (
        lead_html("classc", CLASS_C_QUESTION, css, word, CLASS_C_NOTE)
        + level_table_html(g, "Direction", css_of, class_c_call)
        + f'<div class="scroll"><table class="measures"><thead><tr><th>Rate, last 4 complete weeks '
        f'(figures in the <a href="#verdict">verdict '
        f"table</a>)</th><th>Direction</th></tr></thead><tbody>{rates}</tbody></table></div></section>"
    )


# the Markdown digest

DIGEST_WEEKS = 4  # weeks the usual figure of the week digest averages over


def gating_text(g):
    """One line on how the week's merged PRs were verified: those whose builds were still running when read, and the
    views from every commit and from the push build on master, which exist only for a PR fetched since 9 Dec 2026."""
    text = (
        f"Of {g['prs']} merged PRs, {g['pending']} had a required build still running when read and none finished, "
        f"and are left out of the rate of merges before the builds passed. "
    )
    if not g["ever_known"] and g["ever_truncated"]:
        return (
            text + f"The {g['ever_truncated']} fetched PRs had more than 100 commits each, so whether a commit "
            "ever had all required builds green was not judged."
        )
    if not g["ever_known"]:
        return (
            text + "Whether a commit of the PR ever had all required builds green, and how the push build on "
            "master ended: not fetched yet (needs an online run)."
        )
    return (
        text + f"{g['ever_green']} of {g['ever_known']} had all required builds green on some commit, "
        f"{g['ever_green_earlier_only']} of them only on an earlier commit than the last. The push build on "
        f"master passed for {g['push_green']}, failed for {g['push_failed']}, was still running for "
        f"{g['push_pending']} and is missing for {g['push_none']}."
    )


def week_bullets(result):
    """The week just ended, as plain bullets: what merged, how the builds ended, the fixes, the tests rewritten, the
    age and shape of the code. Returns the week's period and the bullets."""
    w = result["weekly"]
    week = list(w)[-1]
    p = w[week]
    u, v, g = p["usage"], p["volume"]["lines"], p["gate"]
    before = [w[k]["usage"]["landings"] for k in list(w)[-1 - DIGEST_WEEKS : -1]]
    closed = [k for k in w if w[k]["divergence"]["follow_up"]["complete"]]
    fw = closed[-1]
    fp = w[fw]["divergence"]["follow_up"]
    bullets = [
        f"{u['landings']} merges to master ({u['prs']} PRs, {u['direct_pushes']} direct pushes) with {u['commits']} "
        f"commits, {u['fix_commits']} of them fixes"
        + (
            f"; the {len(before)} weeks before averaged {sum(before) / len(before):.0f} merges a week."
            if before
            else "."
        ),
        f"Lines merged: {num(v.get('src', 0))} shipped code, {num(v.get('tests', 0))} tests, {num(v.get('fsx', 0))} "
        f".fsx, {num(v.get('plans', 0))} plans; {p['volume']['dosing_landings']} merges changed dosing libraries.",
        f"Of {g['prs']} PRs, {g.get('final_builds', {}).get('green', 0)} ended with all required builds green, "
        + names_text(
            [
                f"{g.get('final_builds', {}).get(key, 0)} {what}"
                for key, what in (
                    ("failed_check", "with a failing test or check"),
                    ("failed_ci", "with only a CI pipeline failure"),
                    ("unclassified", "with a failure no log is left to classify"),
                    ("pending", "with a required build still running when read"),
                    ("none", "with no build at all"),
                )
                if key in ("failed_check", "failed_ci") or g.get("final_builds", {}).get(key, 0)
            ]
        )
        + ".",
        f"Merges in the week of {day(fw)}, the latest whose seven days have passed, that needed a fix within 7 days: "
        f"{fp['fixed_within_7d']} of {fp['landings_changing_src']} merges that changed shipped code"
        + (
            f" ({100 * fp['rate_7d']:.0f}%, 95% interval {100 * fp['rate_7d_ci'][0]:.0f} to "
            f"{100 * fp['rate_7d_ci'][1]:.0f}%)"
            if fp["rate_7d"] is not None
            else ""
        )
        + (
            ". That is a small sample: read the rate with its interval."
            if fp["landings_changing_src"] < SMALL_N
            else "."
        ),
    ]
    bullets.append(gating_text(p["pull_requests"]["gating"]["all"]))
    a = w[fw]["divergence"]["follow_up_by_area"]
    bullets.append(
        f"By area for the same week: {a['dosing']['fixed_within_7d']} of {a['dosing']['landings_changing_src']} "
        f"dosing merges and {a['other']['fixed_within_7d']} of {a['other']['landings_changing_src']} other merges "
        f"needed a fix within seven days."
    )
    t = p["divergence"]["fix_targets"]
    bullets.append(
        f"Fix commits this week: {t.get('earlier', 0)} fix code from an earlier merge, {t.get('own', 0)} fix code from "
        f"their own PR before it merged, and {t.get('untraced', 0)} could not be traced."
    )
    t = p["tests"]
    bullets.append(
        f"{t['rewrite_tests']} of the {t['landings_changing_src']} merges that change shipped code also rewrote "
        f"existing test "
        f"lines ({num(t['rewritten_lines'])} lines rewritten"
        + (
            f", {100 * t['rewritten_lines'] / t['src_lines']:.1f} per 100 shipped lines merged"
            if t["src_lines"]
            else ""
        )
        + f", {num(t['moved_lines'])} moved), and "
        f"{t['rewrite_golden']} {'merge' if t['rewrite_golden'] == 1 else 'merges'} rewrote a golden file."
    )
    dz = t.get("dosing")
    if dz and dz["rewrite_code"]:
        bullets.append(
            f"{dz['rewrite_code']} of the {dz['landings']} dosing merges rewrote existing dosing code; "
            f"{dz['rewrite_code_and_tests']} of them also rewrote the dosing libraries' existing tests, and "
            f"{dz['rewrite_code'] - dz['rewrite_code_and_tests']} left those tests as they were."
        )
    age = p.get("age")
    if age:
        k = age["all"]
        libs = ", ".join(
            f"{lib} {pct(age[lib]['young_90'], age[lib]['lines'])}" for lib in LIBRARIES[:-1] if lib in age
        )
        bullets.append(
            f"At the end of the week, {pct(k['young_90'], k['lines'])} of the {num(k['lines'])} current dosing lines "
            f"were last changed in the previous 90 days and {pct(k['young_30'], k['lines'])} in the previous 30 "
            f"({libs} under 90 days)."
        )
    s = p.get("shape")
    if s:
        bullets.append(
            f"At the end of the week the shipped code had {num(s['code_lines'])} code lines in {s['files']} files and "
            f"the tests {num(s['test_lines'])} lines ({s['test_lines'] / s['code_lines']:.2f} per code line); "
            f"{pct(s['repeated_lines'], s['code_lines'])} of the code lines sit in a repeated six-line block, "
            f"{s['failwith']} lines use failwith and {s['mutable']} use mutable."
        )
    surv = result["survival"]["cohorts"]
    full = [k for k, c in surv.items() if not c["partial"]]
    if full:
        c = surv[full[-1]]
        bullets.append(
            f"Of the {num(c['written'])} shipped lines written in {month_name(full[-1])}, "
            f"{pct(c['at'].get('0', 0), c['written'])} were present at the end of the month and "
            f"{pct(c['now'], c['written'])} "
            f"at the latest merge."
        )
    open_weeks = [k for k in w if not w[k]["divergence"]["follow_up"]["complete"]]
    if open_weeks:
        o = w[open_weeks[-1]]["divergence"]["follow_up"]
        bullets.append(
            f"Merges of the week of {day(open_weeks[-1])} still have days left for fixes: "
            f"{o['fixed_within_7d']} of {o['landings_changing_src']} have needed one so far, and the share "
            f"can still rise."
        )
    return p, bullets


def digest(result):
    p, bullets = week_bullets(result)
    parts = [
        "# Code health",
        "",
        f"Branch `{result['ref']}` at `{result['sha'][:10]}`, last commit {result['last_commit']}, generated "
        f"{result['generated']}. Charts and detail: `report.html` next to this file.",
        "",
        *[f"Warning: {w}" for w in result.get("warnings", [])],
        *([""] if result.get("warnings") else []),
        "## In short",
        "",
        "\n".join(f"- **{q}** {a}" for q, a in in_short(result)),
        "",
        "## Is the code getting harder to manage?",
        "",
        manage_md(result["manageability"]),
        "",
        "## Are recent changes causing more problems?",
        "",
        verdict_md(result["verdict"]),
        "",
        *(
            [f"## {CLASS_C_QUESTION}", "", class_c_md(result["class_c_alignment"]), ""]
            if result.get("class_c_alignment")
            else []
        ),
        f"## The week just ended, {day(p['start'])} to {last_day(p)}",
        "",
        "\n".join("- " + b for b in bullets),
        "",
        "Full tables, the per-library and per-module figures, the class C support tables and the definitions are in "
        "report.html; metrics.json holds every figure.",
    ]
    return "\n".join(parts)


# SVG charts

W, H = 560, 238
ML, MR, MT, MB = 46, 10, 10, 34
PW, PH = W - ML - MR, H - MT - MB

SERIES = {
    "src": "Shipped code",
    "tests": "Tests",
    "fsx": ".fsx scripts",
    "plans": "Plans",
    "green": "Green",
    "failed_check": "Failed: test or check",
    "failed_ci": "Failed: CI pipeline",
    "unclassified": "Failed: unclassified",
    "pending": "Still running",
    "none": "No build",
    "earlier": "An earlier merge",
    "own": "Its own PR, before merge",
    "untraced": "Not traced",
    "y30": "Under 30 days",
    "y90": "30 to 90 days",
    "old": "Older than 90 days",
    "dosing": "Dosing libraries",
    "rest": "Other code",
    "code": "Shipped code lines",
    "test_lines": "Test lines",
    "repeated": "Repeated code",
    "doc": "Doc comments",
    "s0": "At month end",
    "s1": "One month later",
    "s3": "Three months later",
    "snow": "At the latest merge",
    "rw_all": "Merges to shipped code that rewrite tests",
    "rw_dosing": "Dosing merges that rewrite dosing code: share that also rewrite its tests",
}


def nice_max(v):
    """The smallest 1, 2, 5 or 10 times a power of ten that is at least v."""
    if v <= 0:
        return 1
    e = 10 ** math.floor(math.log10(v))
    return next(s * e for s in (1, 2, 5, 10) if s * e >= v)


def short(v):
    return f"{v / 1000:g}k" if v >= 1000 else f"{v:g}"


def band_x(i, n):
    return ML + PW * i / n


def y_axis(ticks, y, fmt):
    out = []
    for t in ticks:
        out.append(
            f'<line class="grid" x1="{ML}" x2="{W - MR}" y1="{y(t):.1f}" y2="{y(t):.1f}"/>'
            f'<text class="tick" x="{ML - 6}" y="{y(t) + 4:.1f}" text-anchor="end">{esc(fmt(t))}</text>'
        )
    return "".join(out)


def x_axis(labels):
    """labels: (band index, text, band count) for the bands that carry a label."""
    out = [f'<line class="axis" x1="{ML}" x2="{W - MR}" y1="{MT + PH}" y2="{MT + PH}"/>']
    for i, text, n in labels:
        out.append(
            f'<text class="tick" x="{band_x(i + 0.5, n):.1f}" y="{H - 8}" text-anchor="middle">{esc(text)}</text>'
        )
    return "".join(out)


def week_labels(keys):
    """Label the first week of every month, or of every second month when the weeks span more than half a year."""
    step = 1 if len(keys) <= 26 else 2
    return [
        (i, f"{dt.date.fromisoformat(k):%b}", len(keys))
        for i, k in enumerate(keys)
        if dt.date.fromisoformat(k).day <= 7 and (dt.date.fromisoformat(k).month - 1) % step == 0
    ]


def month_labels(keys):
    return [(i, k[:4], len(keys)) for i, k in enumerate(keys) if k.endswith("-01")]


def quarter_labels(keys):
    """Label every third month, with the year on January."""
    out = []
    for i, k in enumerate(keys):
        d = dt.date.fromisoformat(k[:7] + "-01")
        if d.month % 3 == 1:
            out.append((i, f"{d:%b %Y}" if d.month == 1 or not out else f"{d:%b}", len(keys)))
    return out


def svg(body, label, description):
    return (
        f'<div class="chart"><svg viewBox="0 0 {W} {H}" role="img" aria-label="{esc(label)}">'
        f"<title>{esc(label)}</title><desc>{esc(description)}</desc>{body}</svg></div>"
    )


def legend(names):
    return (
        '<ul class="legend">' + "".join(f'<li><i class="sw s-{n}"></i>{esc(SERIES[n])}</li>' for n in names) + "</ul>"
    )


def stacked_bars(keys, stacks, names, labels, fmt, ymax=None, tip=None):
    """Stacked bars, one per key. stacks[i] maps each series name to its value; the tooltip lists them."""
    n = len(keys)
    top = ymax or nice_max(max(sum(s.values()) for s in stacks))

    def y(v):
        return MT + PH * (1 - v / top)

    ticks = [top * i / 4 for i in range(5)]
    bw = PW / n
    out = [y_axis(ticks, y, fmt), x_axis(labels)]
    for i, (k, s) in enumerate(zip(keys, stacks)):
        base = 0
        for name in names:
            v = s.get(name, 0)
            if v > 0:
                out.append(
                    f'<rect class="f-{name}" x="{band_x(i, n) + 0.5:.1f}" y="{y(base + v):.1f}" '
                    f'width="{max(bw - 1, 0.5):.1f}" height="{max(y(base) - y(base + v), 0):.1f}"/>'
                )
            base += v
        text = tip(k, s) if tip else f"{k}: " + ", ".join(f"{SERIES[a]} {s.get(a, 0):,}" for a in names)
        out.append(
            f'<rect class="hit" x="{band_x(i, n):.1f}" y="{MT}" width="{bw:.1f}" height="{PH}">'
            f"<title>{esc(text)}</title></rect>"
        )
    return "".join(out)


def lines_chart(ps, labels, title, description):
    keys = list(ps)
    names = ["src", "tests", "fsx", "plans"]
    stacks = [{n: p["volume"]["lines"].get(n, 0) for n in names} for p in ps.values()]
    return legend(names) + svg(stacked_bars(keys, stacks, names, labels(keys), short), title, description)


def builds_chart(w):
    keys = list(w)
    names = ["green", "failed_check", "failed_ci", "unclassified", "pending", "none"]
    stacks = [
        {n: p["gate"]["final_builds"].get(n, 0) / p["gate"]["prs"] if p["gate"]["prs"] else 0 for n in names}
        for p in w.values()
    ]

    def tip(k, s):
        return f"{k}, {w[k]['gate']['prs']} PRs: " + ", ".join(f"{SERIES[a]} {100 * s[a]:.0f}%" for a in names)

    body = stacked_bars(keys, stacks, names, week_labels(keys), lambda t: f"{100 * t:.0f}%", ymax=1, tip=tip)
    return legend(names) + svg(
        body, "Build outcome", "Share of PRs by how the three required builds on the head commit ended."
    )


def line_path(points):
    """An SVG path through the points, broken wherever a value is missing."""
    out, pen = [], False
    for p in points:
        if p is None:
            pen = False
            continue
        out.append(f"{'L' if pen else 'M'}{p[0]:.1f} {p[1]:.1f}")
        pen = True
    return " ".join(out)


def follow_up_chart(w):
    """Each week's rate as a point with its 95% interval. Filled points are closed weeks with enough landings,
    grey ones are closed weeks with a small sample, hollow ones are weeks whose seven days have not passed."""
    keys = list(w)
    n = len(keys)

    def y(v):
        return MT + PH * (1 - v)

    out = [y_axis([0, 0.25, 0.5, 0.75, 1], y, lambda t: f"{100 * t:.0f}%"), x_axis(week_labels(keys))]
    first_open = next((i for i, k in enumerate(keys) if not w[k]["divergence"]["follow_up"]["complete"]), None)
    if first_open is not None:
        x = band_x(first_open, n)
        out.append(
            f'<rect class="open" x="{x:.1f}" y="{MT}" width="{W - MR - x:.1f}" height="{PH}"/>'
            f'<text class="note" x="{W - MR - 3}" y="{MT + 12}" text-anchor="end">window open</text>'
        )
    for i, k in enumerate(keys):
        f = w[k]["divergence"]["follow_up"]
        x = band_x(i + 0.5, n)
        if f["rate_7d"] is None:
            continue
        cls = "pt-open" if not f["complete"] else "pt-small" if f["landings_changing_src"] < SMALL_N else "pt-ok"
        lo, hi = f["rate_7d_ci"]
        out.append(
            f'<line class="whisker {cls}" x1="{x:.1f}" x2="{x:.1f}" y1="{y(lo):.1f}" y2="{y(hi):.1f}"/>'
            f'<circle class="{cls}" cx="{x:.1f}" cy="{y(f["rate_7d"]):.1f}" r="3.5"/>'
        )
        status = "open, can still rise" if not f["complete"] else "small sample" if cls == "pt-small" else "closed"
        out.append(
            f'<rect class="hit" x="{band_x(i, n):.1f}" y="{MT}" width="{PW / n:.1f}" height="{PH}"><title>'
            f"{esc(k)}: {f['fixed_within_7d']} of {f['landings_changing_src']} merges, "
            f"{100 * f['rate_7d']:.0f}% (95% interval {100 * lo:.0f} to {100 * hi:.0f}%), {status}"
            f"</title></rect>"
        )
    key = (
        '<ul class="legend"><li><i class="sw pt-ok"></i>Complete week</li>'
        f'<li><i class="sw pt-small"></i>Complete, fewer than {SMALL_N} merges</li>'
        '<li><i class="sw pt-open"></i>Window open (provisional)</li></ul>'
    )
    return key + svg(
        "".join(out),
        "Merges whose code needed a fix within 7 days",
        "Weekly share of merges that change shipped code whose code a fix changed within seven days, with 95% "
        "intervals.",
    )


def fix_targets_chart(w):
    keys = list(w)
    names = ["earlier", "own", "untraced"]
    stacks = [{n: p["divergence"]["fix_targets"].get(n, 0) for n in names} for p in w.values()]

    def tip(k, s):
        return f"{k}, {sum(s.values())} fix commits: " + ", ".join(f"{SERIES[a]} {s[a]}" for a in names)

    body = stacked_bars(keys, stacks, names, week_labels(keys), short, tip=tip)
    return legend(names) + svg(
        body,
        "Fix commits by what they repair",
        "Fix commits per week, by whether the lines they change came from an earlier merge, "
        "from their own merge, or could not be traced.",
    )


AGE = ["y30", "y90", "old"]


def age_split(k):
    """A library's current lines split by age, as shares."""
    n = k["lines"] or 1
    return {
        "y30": k["young_30"] / n,
        "y90": (k["young_90"] - k["young_30"]) / n,
        "old": (k["lines"] - k["young_90"]) / n,
    }


def age_libraries_chart(w):
    week = [k for k, p in w.items() if p.get("age")][-1]
    a = w[week]["age"]
    keys = [lib for lib in LIBRARIES if lib in a]
    stacks = [age_split(a[lib]) for lib in keys]
    labels = [(i, "All four" if lib == "all" else lib, len(keys)) for i, lib in enumerate(keys)]

    def tip(lib, s):
        return f"{lib}, {a[lib]['lines']:,} lines: " + ", ".join(f"{SERIES[x]} {100 * s[x]:.0f}%" for x in AGE)

    body = stacked_bars(keys, stacks, AGE, labels, lambda t: f"{100 * t:.0f}%", ymax=1, tip=tip)
    return legend(AGE) + svg(
        body,
        "Dosing code by age",
        f"The current lines of each dosing library at the end of the week of {week}, by how long "
        "ago they were last changed.",
    )


def age_trend_chart(w):
    keys = [k for k, p in w.items() if p.get("age")]
    stacks = [age_split(w[k]["age"]["all"]) for k in keys]

    def tip(k, s):
        return f"{k}, {w[k]['age']['all']['lines']:,} lines: " + ", ".join(
            f"{SERIES[x]} {100 * s[x]:.0f}%" for x in AGE
        )

    body = stacked_bars(keys, stacks, AGE, week_labels(keys), lambda t: f"{100 * t:.0f}%", ymax=1, tip=tip)
    return legend(AGE) + svg(
        body, "Dosing code by age, weekly", "The four dosing libraries together at the end of each week."
    )


def area_chart(m):
    """Each month's follow-up rate for dosing landings and for the other landings, side by side, with 95% intervals.
    A faded point has fewer than SMALL_N landings behind it; a hollow one is a month whose seven days have not
    passed. A short dash marks the rate expected at the 26 weeks before the month for merges of the same area and
    size."""
    keys = list(m)[-AREA_MONTHS:]
    n = len(keys)

    def y(v):
        return MT + PH * (1 - v)

    out = [y_axis([0, 0.25, 0.5, 0.75, 1], y, lambda t: f"{100 * t:.0f}%"), x_axis(quarter_labels(keys))]
    series = (("dosing", "dosing", -0.17), ("rest", "other", 0.17))
    for i, k in enumerate(keys):
        a = m[k]["divergence"]["follow_up_by_area"]
        parts = []
        for name, key, off in series:
            f = a[key]
            e = f.get("expected_7d")
            parts.append(
                f"{SERIES[name]} "
                + (
                    "no merges"
                    if f["rate_7d"] is None
                    else f"{f['fixed_within_7d']} of {f['landings_changing_src']}, {100 * f['rate_7d']:.0f}% "
                    f"({100 * f['rate_7d_ci'][0]:.0f} to {100 * f['rate_7d_ci'][1]:.0f}%)"
                    + (f", expected for their size {100 * e:.0f}%" if e is not None else "")
                )
            )
            if f["rate_7d"] is None:
                continue
            x = band_x(i + 0.5 + off, n)
            lo, hi = f["rate_7d_ci"]
            faint = f["landings_changing_src"] < SMALL_N
            cls = f"a-{name}" + (" hollow" if not f["complete"] else "") + (" faint" if faint else "")
            # a small sample's interval spans most of the axis and would hide the months that can be read
            whisker = (
                ""
                if faint
                else (f'<line class="whisker" x1="{x:.1f}" x2="{x:.1f}" y1="{y(lo):.1f}" y2="{y(hi):.1f}"/>')
            )
            dash = (
                ""
                if e is None or faint
                else f'<line class="expect" x1="{x - 6:.1f}" x2="{x + 6:.1f}" y1="{y(e):.1f}" y2="{y(e):.1f}"/>'
            )
            out.append(
                f'<g class="{cls}">{whisker}{dash}<circle cx="{x:.1f}" cy="{y(f["rate_7d"]):.1f}" '
                f'r="{2.5 if faint else 3.5}"/></g>'
            )
        out.append(
            f'<rect class="hit" x="{band_x(i, n):.1f}" y="{MT}" width="{PW / n:.1f}" height="{PH}"><title>'
            f"{esc(k)}: {esc('; '.join(parts))}</title></rect>"
        )
    key = (
        '<ul class="legend"><li><i class="sw a-dosing"></i>Dosing libraries</li>'
        '<li><i class="sw a-rest"></i>Other code</li>'
        f'<li><i class="sw a-faint"></i>Faded: fewer than {SMALL_N} merges, interval not drawn</li>'
        '<li><i class="sw sw-expect"></i>Expected for merges of that size</li></ul>'
    )
    return key + svg(
        "".join(out),
        "Merges whose code needed a fix within 7 days, dosing libraries and other code, by month",
        "Monthly share of merges whose code needed a fix within seven days, for merges changing a "
        "dosing "
        "library and for the other merges that change shipped code, with 95% intervals.",
    )


def merges_chart(m):
    """Each month's merges that change shipped code, split into those that change a dosing library and the rest,
    over the same months as the chart by area."""
    keys = list(m)[-AREA_MONTHS:]
    names = ["dosing", "rest"]

    def a(k, key):
        return m[k]["divergence"]["follow_up_by_area"][key]["landings_changing_src"]

    stacks = [{"dosing": a(k, "dosing"), "rest": a(k, "other")} for k in keys]

    def tip(k, st):
        return f"{k}: {st['dosing']} dosing merges, {st['rest']} other merges"

    body = stacked_bars(keys, stacks, names, quarter_labels(keys), lambda t: f"{t:.0f}", tip=tip)
    return legend(names) + svg(
        body,
        "Merges that change shipped code, dosing libraries and other code, by month",
        "Monthly count of merges that change shipped code, split by whether they change a dosing library.",
    )


def rewrite_chart(m):
    """Each month's share of landings changing src that also rewrite existing test lines, with its 95% interval. A
    faded point has fewer than SMALL_N landings behind it and no interval drawn."""
    keys = list(m)
    n = len(keys)

    def y(v):
        return MT + PH * (1 - v)

    out = [y_axis([0, 0.25, 0.5, 0.75, 1], y, lambda t: f"{100 * t:.0f}%"), x_axis(month_labels(keys))]
    for i, k in enumerate(keys):
        t = m[k]["tests"]
        if t["rate"] is None:
            continue
        x = band_x(i + 0.5, n)
        lo, hi = t["rate_ci"]
        faint = t["landings_changing_src"] < SMALL_N
        whisker = (
            "" if faint else f'<line class="whisker" x1="{x:.1f}" x2="{x:.1f}" y1="{y(lo):.1f}" y2="{y(hi):.1f}"/>'
        )
        out.append(
            f'<g class="a-rest{" faint" if faint else ""}">{whisker}<circle cx="{x:.1f}" '
            f'cy="{y(t["rate"]):.1f}" r="{2.5 if faint else 3.5}"/></g>'
            f'<rect class="hit" x="{band_x(i, n):.1f}" y="{MT}" width="{PW / n:.1f}" height="{PH}"><title>'
            f"{esc(k)}: {t['rewrite_tests']} of {t['landings_changing_src']} merges, "
            f"{100 * t['rate']:.0f}% (95% interval {100 * lo:.0f} to {100 * hi:.0f}%); "
            f"{t['rewritten_lines']:,} test lines rewritten, {t['moved_lines']:,} moved</title></rect>"
        )
    key = (
        '<ul class="legend"><li><i class="sw a-rest"></i>Monthly share</li>'
        f'<li><i class="sw a-faint"></i>Faded: fewer than {SMALL_N} merges, interval not drawn</li></ul>'
    )
    return key + svg(
        "".join(out),
        "Merges to shipped code that also rewrite existing tests, by month",
        "Monthly share of merges that change shipped code that also rewrite existing test lines, moves left "
        "out, with 95% intervals.",
    )


def rewrite_weekly_chart(w):
    """Each week's share of merges to shipped code that also rewrite existing test lines, and of dosing merges that
    rewrite existing dosing code that also rewrite the dosing tests. A week with fewer than SMALL_N merges behind a
    share is left out of its line."""
    keys = list(w)

    def share(k, n):
        return k / n if n >= SMALL_N else None

    def tip(k):
        t, d = w[k]["tests"], w[k]["tests"]["dosing"]
        return (
            f"week of {day(k)}: {t['rewrite_tests']} of {t['landings_changing_src']} merges rewrote tests; "
            f"{t['rewritten_lines']:,} test lines rewritten against {t['src_lines']:,} shipped lines merged; "
            f"{d['rewrite_code_and_tests']} of {d['rewrite_code']} dosing merges that rewrote dosing code also "
            f"rewrote its tests"
        )

    return lines_over_time(
        keys,
        [
            ("rw_all", [share(w[k]["tests"]["rewrite_tests"], w[k]["tests"]["landings_changing_src"]) for k in keys]),
            (
                "rw_dosing",
                [
                    share(w[k]["tests"]["dosing"]["rewrite_code_and_tests"], w[k]["tests"]["dosing"]["rewrite_code"])
                    for k in keys
                ],
            ),
        ],
        week_labels(keys),
        lambda t: f"{100 * t:.0f}%",
        1.0,
        tip,
        "Code and tests rewritten together, by week",
        "Weekly share of merges to shipped code that rewrite existing test lines, and of the dosing merges that "
        "rewrite existing dosing code that also rewrite existing dosing test lines.",
    )


def unlimited(p):
    """Whether a week of a control chart gets no limits: it has fewer than SMALL_N trials, or the rate is so near 0 or 1
    that the week expects too few events for the normal limits to hold."""
    return p["n"] < SMALL_N or p.get("thin", False)


def control_chart(m):
    """One rate as a chart of control: each week's rate as a point, the compared rate as the centre line, and for each
    week the limits that its own number of trials sets (a p-chart, with the week as the unit, widened by the measured
    week-to-week variation). A point outside its limits is red. The recent window is shaded, a dashed line marks the
    rate of the weeks of similar volume, and a week still open is hollow."""
    c = m["control"]
    pts = c["weeks"]
    n = len(pts)
    wide = [p for p in pts if not unlimited(p)]
    top = nice_max(max([p["rate"] for p in pts] + [p["ucl"] for p in wide] + [c["centre"], c["comparable"] or 0]))

    def y(v):
        return MT + PH * (1 - min(v, top) / top)

    out = [
        y_axis([top * i / 4 for i in range(5)], y, lambda v: f"{100 * v:g}%"),
        x_axis(week_labels([p["start"] for p in pts])),
    ]
    bw = PW / n
    for i, p in enumerate(pts):
        if p["recent"]:
            out.append(f'<rect class="recent" x="{band_x(i, n):.1f}" y="{MT}" width="{bw:.1f}" height="{PH}"/>')
        if not unlimited(p):
            out.append(
                f'<rect class="band" x="{band_x(i, n):.1f}" y="{y(p["ucl"]):.1f}" width="{bw + 0.5:.1f}" '
                f'height="{max(y(p["lcl"]) - y(p["ucl"]), 0):.1f}"/>'
            )
    out.append(f'<line class="cl" x1="{ML}" x2="{W - MR}" y1="{y(c["centre"]):.1f}" y2="{y(c["centre"]):.1f}"/>')
    if c["comparable"] is not None:
        out.append(
            f'<line class="cl2" x1="{ML}" x2="{W - MR}" y1="{y(c["comparable"]):.1f}" y2="{y(c["comparable"]):.1f}"/>'
        )
    out.append(f'<path class="cc" d="{line_path([(band_x(i + 0.5, n), y(p["rate"])) for i, p in enumerate(pts)])}"/>')
    for i, p in enumerate(pts):
        outside = not unlimited(p) and not p["lcl"] <= p["rate"] <= p["ucl"]
        cls = "pt-open" if p["open"] else "pt-sig" if outside else "pt-small" if unlimited(p) else "pt-ok"
        status = (
            "latest week, outside the window of the call"
            if p["open"]
            else "too few for limits"
            if unlimited(p)
            else "outside its limits"
            if outside
            else "within its limits"
        )
        limits = "no limits" if unlimited(p) else f"limits {100 * p['lcl']:.0f} to {100 * p['ucl']:.0f}%"
        out.append(
            f'<circle class="{cls}" cx="{band_x(i + 0.5, n):.1f}" cy="{y(p["rate"]):.1f}" r="3.2"/>'
            f'<rect class="hit" x="{band_x(i, n):.1f}" y="{MT}" width="{bw:.1f}" height="{PH}"><title>'
            f"{esc(day(p['start']))}: {p['k']} of {p['n']}, {100 * p['rate']:.0f}%; {limits}, {status}</title></rect>"
        )
    key = (
        '<ul class="legend"><li><i class="sw pt-ok"></i>Week</li><li><i class="sw pt-sig"></i>Outside its limits</li>'
        f'<li><i class="sw pt-small"></i>Fewer than {SMALL_N} PRs or too few events, no limits</li>'
        '<li><i class="sw pt-open"></i>Latest week</li><li><i class="sw sw-cl"></i>Compared rate</li>'
        + ('<li><i class="sw sw-cl2"></i>Weeks of similar volume</li>' if c["comparable"] is not None else "")
        + '<li><i class="sw sw-band"></i>Limits of a week</li><li><i class="sw sw-recent"></i>Recent weeks</li></ul>'
    )
    return key + svg(
        "".join(out), m["label"], "Weekly rate with the compared rate as centre line and the limits of each week."
    )


def control_figures(v):
    """A chart of control per rate of the verdict, in the order of the verdict."""
    return [
        figure(
            m["label"],
            "weekly",
            control_chart(m),
            f"The compared rate is {100 * m['control']['centre']:.1f}% ({m['earlier']['weeks']} weeks before the "
            f"recent ones). The limits are {m['control']['sigma']:g} standard deviations of one week's rate, "
            f"allowing for weeks varying {m['control']['phi']:.1f} times as much as chance alone, so they are "
            f"wide in a week with few merges. The recent weeks are shaded.",
        )
        for d in v["dimensions"]
        for m in d["measures"]
        if m.get("control") and m["control"]["weeks"]
    ]


def lines_over_time(keys, series, labels, fmt, ymax, tip, label, description):
    """One line per series over the keys; series is a list of (name, values), a None value breaks its line."""
    n = len(keys)

    def y(v):
        return MT + PH * (1 - v / ymax)

    out = [y_axis([ymax * i / 4 for i in range(5)], y, fmt), x_axis(labels)]
    for name, vals in series:
        pts = [None if v is None else (band_x(i + 0.5, n), y(v)) for i, v in enumerate(vals)]
        out.append(f'<path class="line l-{name}" d="{line_path(pts)}"/>')
        out.extend(f'<circle class="dot l-{name}" cx="{p[0]:.1f}" cy="{p[1]:.1f}" r="2.5"/>' for p in pts if p)
    for i, k in enumerate(keys):
        out.append(
            f'<rect class="hit" x="{band_x(i, n):.1f}" y="{MT}" width="{PW / n:.1f}" height="{PH}">'
            f"<title>{esc(tip(k))}</title></rect>"
        )
    return legend([name for name, _ in series]) + svg("".join(out), label, description)


def survival_chart(surv):
    """The share of each cohort month's written lines present at its month end, one and three months later, and at
    the branch's last landing. A cohort with fewer than MIN_COHORT_SHOWN lines is left out of the lines, because one
    small cohort swings its share to 0 or 100%."""
    cohorts = surv["cohorts"]
    keys = list(cohorts)

    def share(c, v):
        return v / c["written"] if c["written"] >= MIN_COHORT_SHOWN else None

    def at(c, i):
        return share(c, c["at"][str(i)]) if str(i) in c["at"] else None

    series = [
        ("s0", [at(cohorts[k], 0) for k in keys]),
        ("s1", [at(cohorts[k], 1) for k in keys]),
        ("s3", [at(cohorts[k], 3) for k in keys]),
        ("snow", [share(cohorts[k], cohorts[k]["now"]) for k in keys]),
    ]

    def tip(k):
        c = cohorts[k]
        later = ", ".join(
            f"{SERIES['s' + str(i)] if i in (0, 1, 3) else f'{i} months later'} {pct(c['at'][str(i)], c['written'])}"
            for i in range(4)
            if str(i) in c["at"]
        )
        small = f" (fewer than {MIN_COHORT_SHOWN:,} lines, not drawn)" if c["written"] < MIN_COHORT_SHOWN else ""
        return (
            f"{k}{' (partial month)' if c['partial'] else ''}: {c['written']:,} lines written{small}; {later}; "
            f"{SERIES['snow']} {pct(c['now'], c['written'])}"
        )

    return lines_over_time(
        keys,
        series,
        quarter_labels(keys),
        lambda t: f"{100 * t:.0f}%",
        1,
        tip,
        "Line survival by month written",
        "Share of the shipped .fs lines written in each month that are still present at later snapshots.",
    )


MIN_COHORT_SHOWN = 500  # written lines a cohort needs for its survival share to be drawn


def shape_size_chart(m):
    keys = [k for k in m if m[k].get("shape")]
    s = [m[k]["shape"] for k in keys]
    top = nice_max(max(max(x["code_lines"], x["test_lines"]) for x in s))

    def tip(k):
        return (
            f"{k}: {m[k]['shape']['code_lines']:,} code lines in {m[k]['shape']['files']} files, "
            f"{m[k]['shape']['test_lines']:,} test lines"
        )

    return lines_over_time(
        keys,
        [("code", [x["code_lines"] for x in s]), ("test_lines", [x["test_lines"] for x in s])],
        month_labels(keys),
        short,
        top,
        tip,
        "Shipped code and test lines",
        "Code lines of the shipped .fs files and non-blank lines of the test .fs files at the end of each month.",
    )


def shape_share_chart(m):
    keys = [k for k in m if m[k].get("shape")]
    s = [m[k]["shape"] for k in keys]

    def total(x):
        return x["code_lines"] + x["doc_lines"] + x["comment_lines"]

    rep = [x["repeated_lines"] / x["code_lines"] if x["code_lines"] else None for x in s]
    doc = [x["doc_lines"] / total(x) if x["code_lines"] else None for x in s]
    # a multiple of 20%, so the four gridlines fall on whole percentages
    top = math.ceil(max(v for v in rep + doc if v is not None) * 5) / 5

    def tip(k):
        return (
            f"{k}: repeated code {pct(m[k]['shape']['repeated_lines'], m[k]['shape']['code_lines'])}, "
            f"doc comments {pct(m[k]['shape']['doc_lines'], total(m[k]['shape']))}"
        )

    return lines_over_time(
        keys,
        [("repeated", rep), ("doc", doc)],
        month_labels(keys),
        lambda t: f"{100 * t:.0f}%",
        top,
        tip,
        "Repeated code and doc comments",
        "Share of code lines in a repeated six-line block, and share of doc comment lines, at the end of each month.",
    )


def survival_grid(surv):
    """The survival table as a grid shaded by share, one row per cohort month, newest first."""
    cols = ["At month end", "One month later", "Two months later", "Three months later", "At the latest merge"]
    head = "".join(f"<th>{esc(c)}</th>" for c in ["Month", "Lines written"] + cols)
    rows = []
    for m, c in reversed(list(surv["cohorts"].items())):
        values = [c["at"].get(str(i)) for i in range(4)] + [c["now"]]
        cells = []
        for col, v in zip(cols, values):
            if v is None or not c["written"]:
                cells.append("<td></td>")
                continue
            share = v / c["written"]
            style = f' style="background:color-mix(in srgb,var(--c-heat) {70 * min(share, 1):.0f}%,transparent)"'
            text = f"{m}, {col}: {v:,} of {c['written']:,} lines"
            cells.append(f'<td{style} title="{esc(text)}">{100 * share:.0f}%</td>')
        label = m + (" (partial)" if c["partial"] else "")
        rows.append(f"<tr><th>{esc(label)}</th><td>{c['written']:,}</td>{''.join(cells)}</tr>")
    return (
        f'<div class="scroll"><table class="heat"><thead><tr>{head}</tr></thead>'
        f"<tbody>{''.join(rows)}</tbody></table></div>"
    )


def hotspot_check_text(h):
    """One sentence on how the hotspot ranking has pointed at later fixes, or an empty string without a check."""
    c = h.get("check")
    if not c or not c["touches"]:
        return ""
    p = c["caught"]
    return (
        f"Checked at {len(c['month_ends'])} month ends ({c['month_ends'][0]} to {c['month_ends'][-1]}): "
        f"the top-ranked files holding {100 * c['budget']:.0f}% of the dosing code took {c['hotspot_touches']} of "
        f"the {c['touches']} file touches by 7-day fixes in the {h['days']} days after "
        f"({100 * p['hotspot']:.0f}%), against {100 * p['random']:.0f}% for a random order, "
        f"{100 * p['size']:.0f}% for the largest files and {100 * p['churn']:.0f}% for the most changed; "
        f"{c['unranked']} more touches were in files created after the month end. The table shows where change meets "
        f"branching, "
        "not where the next fixes will land."
    )


def hotspots_html(h):
    if not h["top"]:
        return f'<p class="cap">No dosing-library file changed in the last {h["days"]} days.</p>'
    heads = "".join(f"<th>{esc(x)}</th>" for x in HOTSPOT_HEAD)
    rows = []
    for r in h["top"]:
        cells = [
            f'<th title="{esc(r["file"])}">{esc(r["file"].split("/")[-1])}</th>',
            f"<td>{esc(r['library'])}</td>",
            f"<td>{r['churn']:,}</td>",
            f"<td>{r['code_lines']:,}</td>",
            f"<td>{r['match']:,}</td>",
            f"<td>{r['score']:,}</td>",
        ]
        rows.append(f"<tr>{''.join(cells)}</tr>")
    return (
        f'<div class="scroll"><table><thead><tr>{heads}</tr></thead><tbody>{"".join(rows)}</tbody></table></div>'
        f'<p class="cap">{h["files_changed"]} dosing-library files changed in the last {h["days"]} days; the ten '
        f"with the highest product are shown. Hover a name for its path.</p>"
    )


# the page


def figure(title, ref, chart_html, caption):
    return (
        f"<figure><h3>{esc(title)}</h3>{chart_html}<figcaption>{esc(caption)} "
        f'<a href="#d-{ref}">Definition</a></figcaption></figure>'
    )


def newest_first(rows):
    return list(rows)[::-1]


CSS = """
:root{color-scheme:light;--bg:#f9f9f7;--surface:#fcfcfb;--ink:#0b0b0b;--ink2:#52514e;--muted:#898781;
--grid:#e1e0d9;--axis:#c3c2b7;--ring:rgba(11,11,11,.10);--hover:rgba(11,11,11,.06);--good:#006300;--bad:#b3261e;
--mixed:#9a6700;
--c-src:#2a78d6;--c-tests:#eb6834;--c-fsx:#1baf7a;--c-plans:#6250d6;--c-other:#b4b2ab;--c-green:#0ca30c;
--c-failed_ci:#fab219;--c-failed_check:#d03b3b;--c-unclassified:#8c8a83;--c-pending:#d9d7d0;--c-none:#b4b2ab;--c-fix:#52514e;
--c-heat:var(--c-src);--c-y30:#d6457a;--c-y90:#eeaac4;--c-old:#8c8a83;
--c-code:var(--c-src);--c-test_lines:var(--c-tests);--c-repeated:#eda100;--c-doc:var(--c-fsx);
--c-s0:#b4b2ab;--c-s1:var(--c-src);--c-s3:var(--c-plans);--c-snow:var(--c-tests)}
@media (prefers-color-scheme:dark){:root:not([data-theme="light"]){color-scheme:dark;--bg:#0d0d0d;--surface:#1a1a19;
--ink:#f0efec;--ink2:#c3c2b7;--muted:#898781;--grid:#2c2c2a;--axis:#383835;--ring:rgba(255,255,255,.10);
--hover:rgba(255,255,255,.08);--good:#0ca30c;--bad:#f0746c;--mixed:#e0a800;--c-src:#3987e5;--c-tests:#d95926;
--c-fsx:#199e70;--c-plans:#9085e9;--c-other:#5a5955;--c-none:#5a5955;--c-pending:#7a7973;--c-fix:#c3c2b7;--c-repeated:#c98500;
--c-y30:#e0608f;--c-y90:#86405c;--c-old:#6f6e69;--c-s0:#5a5955}}
:root[data-theme="dark"]{color-scheme:dark;--bg:#0d0d0d;--surface:#1a1a19;--ink:#f0efec;--ink2:#c3c2b7;--muted:#898781;
--grid:#2c2c2a;--axis:#383835;--ring:rgba(255,255,255,.10);--hover:rgba(255,255,255,.08);--good:#0ca30c;--bad:#f0746c;
--mixed:#e0a800;--c-src:#3987e5;--c-tests:#d95926;--c-fsx:#199e70;--c-plans:#9085e9;--c-other:#5a5955;--c-none:#5a5955;--c-pending:#7a7973;
--c-fix:#c3c2b7;--c-repeated:#c98500;--c-y30:#e0608f;--c-y90:#86405c;--c-old:#6f6e69;--c-s0:#5a5955}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.5 system-ui,-apple-system,"Segoe UI",sans-serif}
main{max-width:980px;margin:0 auto;padding:20px 16px 48px}
h1{font-size:1.5rem;margin:0 0 4px}h2{font-size:1.2rem;margin:36px 0 4px}h3{font-size:1rem;margin:0 0 6px}
.sub,.cap,figcaption,.meta,.q{color:var(--ink2);font-size:.85rem}
.sub{margin:0 0 16px}.meta{margin-top:32px}
a{color:var(--c-src)}code{font-size:.9em}
.verdict{margin-top:16px}
.overall{display:flex;flex-wrap:wrap;align-items:baseline;gap:6px 14px;padding:14px 16px;border-radius:8px;
background:var(--surface);border:1px solid var(--ring);border-left:6px solid var(--ink2)}
.overall .word{font-size:1.5rem;font-weight:600}.overall .text{font-size:.95rem;color:var(--ink2)}
.overall.better{border-left-color:var(--good)}.overall.worse,.overall.one_worse{border-left-color:var(--bad)}
.overall.small{border-left-color:var(--muted)}
.dims{display:grid;grid-template-columns:1fr;gap:10px}
.dim{background:var(--surface);border:1px solid var(--ring);border-radius:8px;padding:12px}
.dim .head{display:flex;justify-content:space-between;align-items:baseline;gap:8px}
.dim .q{margin:0 0 8px}
.call{display:inline-block;font-size:.72rem;font-weight:600;border-radius:10px;padding:0 8px;white-space:nowrap;
color:var(--ink2);border:1px solid var(--axis)}
.call.big{font-size:.8rem;padding:1px 10px}
.call.better{color:var(--good);border-color:var(--good)}.call.worse{color:var(--bad);border-color:var(--bad)}
.call.mixed{color:var(--mixed);border-color:var(--mixed)}.call.small,.call.context{color:var(--muted)}
table.measures{font-size:.8rem;white-space:normal;width:100%}
table.measures th{font-weight:500;text-align:left;position:static;color:var(--ink);min-width:0}
table.measures thead th{color:var(--ink2);font-weight:600}table.measures td{text-align:left;vertical-align:top}
table.measures .note{font-weight:400;color:var(--ink2);font-size:.75rem}details.note
summary{cursor:pointer;color:var(--muted)}nav.toc{font-size:.85rem;margin:6px 0 14px}nav.toc
a{margin-right:12px;white-space:nowrap}
table.measures th:first-child{width:40%}table.measures .fig{display:block;font-size:1rem;font-weight:600}
table.measures .detail{display:block;color:var(--muted);font-size:.72rem}
figure{margin:18px 0;padding:12px;background:var(--surface);border:1px solid var(--ring);border-radius:8px}
.chart{overflow-x:auto}.chart svg{display:block;width:100%;height:auto}
.legend{display:flex;flex-wrap:wrap;gap:4px 14px;list-style:none;padding:0;margin:0 0 6px;font-size:.8rem;
color:var(--ink2)}
.sw{display:inline-block;width:10px;height:10px;border-radius:2px;margin-right:5px;vertical-align:baseline}
.s-src,.f-src{fill:var(--c-src);background:var(--c-src)}.s-tests,.f-tests{fill:var(--c-tests);background:var(--c-tests)}
.s-fsx,.f-fsx{fill:var(--c-fsx);background:var(--c-fsx)}.s-plans,.f-plans{fill:var(--c-plans);background:var(--c-plans)}
.s-green,.f-green{fill:var(--c-green);background:var(--c-green)}
.s-failed_ci,.f-failed_ci{fill:var(--c-failed_ci);background:var(--c-failed_ci)}
.s-failed_check,.f-failed_check{fill:var(--c-failed_check);background:var(--c-failed_check)}
.s-unclassified,.f-unclassified{fill:var(--c-unclassified);background:var(--c-unclassified)}
.s-pending,.f-pending{fill:var(--c-pending);background:var(--c-pending)}
.s-none,.f-none{fill:var(--c-none);background:var(--c-none)}
svg .grid{stroke:var(--grid)}svg .axis{stroke:var(--axis)}svg .tick{fill:var(--muted);font-size:11px}
svg .note{fill:var(--ink2);font-size:11px}
svg .hit{fill:transparent}svg .hit:hover{fill:var(--hover)}svg .open{fill:var(--hover)}
svg .line{fill:none;stroke:var(--c-fix);stroke-width:2}svg
.dot{fill:var(--c-fix);stroke:var(--surface);stroke-width:1.5}
.pt-ok{fill:var(--c-fix);stroke:var(--c-fix)}.pt-small{fill:var(--muted);stroke:var(--muted)}
.pt-open{fill:var(--surface);stroke:var(--c-fix)}
svg circle.pt-ok,svg circle.pt-small,svg circle.pt-open{stroke-width:1.8}
svg .band{fill:var(--ink);opacity:.08}svg .recent{fill:var(--c-src);opacity:.1}svg
.cc{fill:none;stroke:var(--muted);stroke-width:1}
svg .cl{stroke:var(--ink2);stroke-width:1.5}svg .cl2{stroke:var(--c-src);stroke-width:1.5;stroke-dasharray:5 3}
.pt-sig{fill:var(--bad);stroke:var(--bad)}svg circle.pt-sig{stroke-width:1.8}
i.sw.pt-sig{border-radius:50%;border:2px solid;width:11px;height:11px;background:var(--bad);border-color:var(--bad)}
i.sw.sw-band{background:var(--ink);opacity:.2}i.sw.sw-recent{background:var(--c-src);opacity:.25}
i.sw.sw-cl,i.sw.sw-cl2{height:2px;border-radius:0;vertical-align:middle}i.sw.sw-cl{background:var(--ink2)}i.sw.sw-cl2{background:var(--c-src)}
svg .whisker{stroke-width:1.6}svg .whisker.pt-open{stroke-dasharray:3 2}
i.sw.pt-ok,i.sw.pt-small,i.sw.pt-open{border-radius:50%;border:2px solid;width:11px;height:11px}
i.sw.pt-ok{background:var(--c-fix);border-color:var(--c-fix)}i.sw.pt-small{background:var(--muted);border-color:var(--muted)}
i.sw.pt-open{background:var(--surface);border-color:var(--c-fix)}
details{margin:8px 0;background:var(--surface);border:1px solid var(--ring);border-radius:8px;padding:8px 12px}
summary{cursor:pointer;font-size:.9rem}
.scroll{overflow-x:auto;margin-top:8px}
table{border-collapse:collapse;font-size:.78rem;white-space:nowrap}
th,td{padding:3px 8px;text-align:right;border-bottom:1px solid var(--grid)}
th:first-child{text-align:left;position:sticky;left:0;background:var(--surface)}
thead th{color:var(--ink2);font-weight:600;vertical-align:bottom;white-space:normal;min-width:70px}
.defs p{margin:8px 0;font-size:.88rem}.defs p:target{background:var(--hover);outline:6px solid var(--hover)}
.s-y30,.f-y30{fill:var(--c-y30);background:var(--c-y30)}.s-y90,.f-y90{fill:var(--c-y90);background:var(--c-y90)}
.s-old,.f-old{fill:var(--c-old);background:var(--c-old)}
.s-earlier,.f-earlier{fill:var(--c-fix);background:var(--c-fix)}.s-own,.f-own{fill:var(--c-plans);background:var(--c-plans)}
.s-untraced,.f-untraced{fill:var(--c-other);background:var(--c-other)}
.a-dosing{fill:var(--c-src);stroke:var(--c-src);background:var(--c-src)}
.a-rest{fill:var(--c-fix);stroke:var(--c-fix);background:var(--c-fix)}
svg g.faint{opacity:.4}svg g.hollow circle{fill:var(--surface)}svg g circle{stroke-width:1.8}
svg .expect{stroke:var(--ink);stroke-width:2}i.sw.sw-expect{height:2px;background:var(--ink)}
.s-dosing,.f-dosing{fill:var(--c-src);background:var(--c-src)}.s-rest,.f-rest{fill:var(--c-fix);background:var(--c-fix)}
i.sw.a-dosing,i.sw.a-rest,i.sw.a-faint{border-radius:50%}i.sw.a-faint{background:var(--c-fix);opacity:.4}
.s-code{background:var(--c-code)}.s-test_lines{background:var(--c-test_lines)}
.s-repeated{background:var(--c-repeated)}.s-doc{background:var(--c-doc)}
.s-s0{background:var(--c-s0)}.s-s1{background:var(--c-s1)}.s-s3{background:var(--c-s3)}.s-snow{background:var(--c-snow)}
svg .line.l-code,svg .dot.l-code{stroke:var(--c-code)}svg .line.l-test_lines,svg
.dot.l-test_lines{stroke:var(--c-test_lines)}
svg .line.l-repeated,svg .dot.l-repeated{stroke:var(--c-repeated)}svg .line.l-doc,svg .dot.l-doc{stroke:var(--c-doc)}
svg .line.l-s0,svg .dot.l-s0{stroke:var(--c-s0)}svg .line.l-s1,svg .dot.l-s1{stroke:var(--c-s1)}
svg .line.l-s3,svg .dot.l-s3{stroke:var(--c-s3)}svg .line.l-snow,svg .dot.l-snow{stroke:var(--c-snow)}
svg .dot.l-code{fill:var(--c-code)}svg .dot.l-test_lines{fill:var(--c-test_lines)}svg
.dot.l-repeated{fill:var(--c-repeated)}
svg .dot.l-doc{fill:var(--c-doc)}svg .dot.l-s0{fill:var(--c-s0)}svg .dot.l-s1{fill:var(--c-s1)}svg
.dot.l-s3{fill:var(--c-s3)}
svg .dot.l-snow{fill:var(--c-snow)}svg .dot{stroke:var(--surface)}
.s-rw_all{background:var(--c-tests)}.s-rw_dosing{background:var(--c-src)}
svg .line.l-rw_all,svg .dot.l-rw_all{stroke:var(--c-tests)}svg .dot.l-rw_all{fill:var(--c-tests)}
svg .line.l-rw_dosing,svg .dot.l-rw_dosing{stroke:var(--c-src)}svg .dot.l-rw_dosing{fill:var(--c-src)}
table.heat td{min-width:34px;text-align:center;color:var(--ink)}
table.heat thead th{text-align:center;min-width:34px}
table.heat th:first-child{white-space:normal;min-width:120px;max-width:150px}
.tip{position:fixed;z-index:10;max-width:280px;padding:6px 9px;border-radius:6px;background:var(--ink);
color:var(--bg);font-size:.8rem;line-height:1.35;pointer-events:none;box-shadow:0 2px 8px var(--ring)}
@media (max-width:600px){svg .tick,svg .note{font-size:15px}.overall .word{font-size:1.3rem}
table.measures th:first-child{width:34%}}
"""

SCRIPT = """
function openTarget(){var t=document.querySelector(':target');
if(t){var d=t.closest('details');if(d){d.open=true;t.scrollIntoView();}}}
addEventListener('hashchange',openTarget);openTarget();
// Without this script the native title tooltips remain; with it the text shows at once, and on a tap as well
var tip=document.createElement('div');tip.className='tip';tip.hidden=true;document.body.appendChild(tip);
document.querySelectorAll('svg .hit, table.heat td[title], table th[title]').forEach(function(el){
var t=el.querySelector('title');el.setAttribute('data-tip',t?t.textContent:el.getAttribute('title'));
if(t)t.remove();el.removeAttribute('title');});
function show(e){var el=e.target.closest&&e.target.closest('[data-tip]');
if(!el){tip.hidden=true;return;}tip.textContent=el.getAttribute('data-tip');tip.hidden=false;
var r=tip.getBoundingClientRect(),x=e.clientX+12,y=e.clientY+14;
if(x+r.width>innerWidth-8)x=Math.max(8,e.clientX-r.width-12);if(y+r.height>innerHeight-8)y=e.clientY-r.height-12;
tip.style.left=x+'px';tip.style.top=y+'px';}
addEventListener('pointermove',show);addEventListener('pointerdown',show);
addEventListener('scroll',function(){tip.hidden=true;},{passive:true});
"""


def definitions_html():
    return "".join(f'<p id="d-{a}">{inline(t)}</p>' for a, t in DEFINITIONS)


def recent(w):
    return dict(list(w.items())[-CHART_WEEKS:])


def week_html(result):
    p, bullets = week_bullets(result)
    return (
        f'<section class="verdict" id="week"><h2>The week just ended, {esc(day(p["start"]))} to '
        f"{esc(last_day(p))}</h2><ul>" + "".join(f"<li>{esc(b)}</li>" for b in bullets) + "</ul></section>"
    )


def nav_html(result):
    """A line of links to the answer sections and the detail, under the title."""
    links = [
        ("manage", "Harder to manage?"),
        ("verdict", "Recent changes"),
        ("classc", "Class C evidence"),
        ("week", "The week"),
        ("detail", "Detail"),
        ("rates", "Weekly rates"),
        ("d-verdict", "Definitions"),
    ]
    return (
        '<nav class="toc">'
        + "".join(f'<a href="#{a}">{esc(t)}</a>' for a, t in links if a != "classc" or result.get("class_c_alignment"))
        + "</nav>"
    )


def page(result):
    w, m = result["weekly"], result["monthly"]
    cw = recent(w)
    last = w[list(w)[-1]]
    h = result["hotspots"]
    sections = [
        '<h2 id="detail">Volume</h2>',
        figure(
            "Lines changed per week",
            "src",
            lines_chart(cw, week_labels, "Lines changed per week", "Lines changed per week by kind of file."),
            "Lines changed by merges, by kind of file. Volume only: it sets the scale for the rates below.",
        ),
        figure(
            "Lines changed per month since 2023",
            "src",
            lines_chart(m, month_labels, "Lines changed per month", "Lines changed per month by kind of file."),
            "The long run, by kind of file.",
        ),
        details("Volume tables, weekly", USAGE_HEAD, newest_first(usage_rows(w))),
        details("Volume tables, monthly", USAGE_HEAD, newest_first(usage_rows(m))),
        "<h2>Defects</h2>",
        figure(
            "Merges whose code needed a fix within 7 days",
            "followup",
            follow_up_chart(cw),
            f"Points are weekly rates, bars are 95% intervals. With fewer than {SMALL_N} merges a rate is "
            "noisy; read the interval. Open weeks can still rise.",
        ),
        figure(
            "Dosing libraries and other code, by month",
            "area",
            area_chart(m),
            "The same 7-day rate, split by whether a merge changes a dosing library. Monthly, because a week "
            "has too few dosing merges to read. Hollow points can still rise. The dash is the rate the 26 weeks "
            "before the month give merges of the same size, drawn when those weeks hold at least 30 merges of the "
            "area: a point above its dash needed more fixes than the size of its merges explains.",
        ),
        figure(
            "How many merges, dosing libraries and other code",
            "merges",
            merges_chart(m),
            "The merges behind the chart above. A month with many dosing merges weighs more in the overall "
            "7-day rate, so a shift in this mix moves that rate by itself.",
        ),
        figure(
            "Build outcome",
            "builds",
            builds_chart(cw),
            "Share of PRs, by how the three required builds on the head commit ended. Red is a failing "
            "test or check; amber is a failure of the CI pipeline itself.",
        ),
        figure(
            "Fix commits by what they repair",
            "targets",
            fix_targets_chart(cw),
            "A fix within its own merge was made on the PR's branch before it merged, so the 7-day fix rate "
            "does not see it. Direct pushes cannot fall in that group.",
        ),
        details("7-day fix tables, weekly", FOLLOW_HEAD, newest_first(follow_rows(w))),
        details("7-day fix tables, monthly", FOLLOW_HEAD, newest_first(follow_rows(m))),
        details("7-day fixes by area and fix commits, weekly", AREA_HEAD, newest_first(area_rows(w))),
        details("7-day fixes by area and fix commits, monthly", AREA_HEAD, newest_first(area_rows(m))),
        details("Build outcome tables, weekly", BUILD_HEAD, newest_first(build_rows(w))),
        details("Build outcome tables, monthly", BUILD_HEAD, newest_first(build_rows(m))),
        "<h2>Churn and stability</h2>",
        figure(
            "Line survival by month written",
            "survival",
            survival_chart(result["survival"]),
            f"Of the shipped .fs lines written in a month, the share still present at later snapshots. Months "
            f"under {MIN_COHORT_SHOWN} lines are not drawn; the grid below has them all. A month whose work merged "
            "late in the month has had little time to change.",
        ),
        figure(
            "Line survival, all months",
            "survival",
            survival_grid(result["survival"]),
            "The same shares as a grid, newest month first, shaded by share.",
        ),
        figure(
            "Merges that rewrite existing tests, by month",
            "rewrite",
            rewrite_chart(m),
            "Share of merges that change shipped code that also change existing test lines, tests that only moved "
            "left out. Not a fault count: a deliberate change of behaviour has to change its tests.",
        ),
        figure(
            "Code and tests rewritten together, by week",
            "rewrite",
            rewrite_weekly_chart(w),
            f"The same share by week, beside the share of the dosing merges that rewrite existing dosing code that "
            f"also rewrite existing dosing test lines in the same merge. In such a merge some tests changed with the "
            f"code, so a test can be made to agree with the code rather than the code with the test; the count does "
            f"not show whether other, unchanged tests still check the rewritten code. A share is not drawn for a "
            f"week with fewer than {SMALL_N} merges behind it, for the dosing line fewer than {SMALL_N} merges that "
            f"rewrite dosing code; hover a week for the counts.",
        ),
        figure(
            "Dosing code by age, weekly",
            "age",
            age_trend_chart(cw),
            "The four libraries together at the end of each week, by how long ago each line was last changed. "
            "A large young share is churn in the clinical code.",
        ),
        figure(
            "Dosing code by age, per library",
            "age",
            age_libraries_chart(w),
            "Each library's current lines at the end of the last full week.",
        ),
        details("Age by library, last week", ["Library"] + AGE_HEAD[1:], library_rows(w)),
        details("Age tables, weekly", AGE_HEAD, newest_first(age_rows(w))),
        details("Tests rewritten with the code, weekly", TESTS_HEAD, newest_first(tests_rows(w))),
        details("Tests rewritten with the code, monthly", TESTS_HEAD, newest_first(tests_rows(m))),
        "<h2>Structure</h2>",
        figure(
            "Shipped code and test lines, by month",
            "shape",
            shape_size_chart(m),
            "Size at the end of each month, counted from the code itself.",
        ),
        figure(
            "Repeated code and doc comments, by month",
            "shape",
            shape_share_chart(m),
            "Repeated code finds exact six-line blocks only, so it is a lower bound.",
        ),
        figure(
            f"Hotspots in the dosing libraries, last {h['days']} days",
            "hotspots",
            hotspots_html(h),
            "Files where change meets branching: lines changed in the window times lines using match. "
            + hotspot_check_text(h),
        ),
        details("Shape of the code, weekly", SHAPE_HEAD, newest_first(shape_rows(w))),
        details("Shape of the code, monthly", SHAPE_HEAD, newest_first(shape_rows(m))),
        details("Following the coding rules, weekly", CONFORMANCE_HEAD, newest_first(conformance_rows(w))),
        details("Following the coding rules, monthly", CONFORMANCE_HEAD, newest_first(conformance_rows(m))),
        '<h2 id="rates">Weekly rates against their baseline</h2>',
        '<p class="cap">The rates of the verdict, week by week, each against the rate it is compared with. A week '
        "outside its limits is a week that chance and the usual week-to-week variation do not explain by themselves; "
        "the verdict compares four weeks at once, so it is the more sensitive test.</p>",
        *control_figures(result["verdict"]),
        *render_units.page_sections(result),
        '<h2>Definitions</h2><details class="defs"><summary>Show the definitions</summary>'
        f"{definitions_html()}</details>",
    ]
    return (
        '<!doctype html><html lang="en"><head><meta charset="utf-8">'
        '<meta name="viewport" content="width=device-width,initial-scale=1"><title>Code health</title>'
        f"<style>{CSS}</style></head><body><main>"
        f'<h1>Code health</h1><p class="sub">Is the GenPRES code getting better or worse, and where. Branch '
        f"{esc(result['ref'])} at {esc(result['sha'][:10])}, last commit {esc(result['last_commit'])}; the last full "
        f"week is {esc(day(last['start']))} to {esc(last_day(last))}. Nothing here says who or what wrote a line.</p>"
        + nav_html(result)
        + '<section class="verdict"><h2>In short</h2><ul>'
        + "".join(f"<li><strong>{esc(q)}</strong> {esc(a)}</li>" for q, a in in_short(result))
        + "</ul></section>"
        f"{manage_html(result['manageability'])}"
        f"{verdict_html(result['verdict'])}"
        f"{class_c_html(result['class_c_alignment']) if result.get('class_c_alignment') else ''}"
        f"{week_html(result)}"
        f"{''.join(sections)}"
        f'<p class="meta">Generated {esc(result["generated"])} by tools/metrics/metrics.py. The numbers are also in '
        f"report.md and metrics.json.</p>"
        f"</main><script>{SCRIPT}</script></body></html>"
    )
