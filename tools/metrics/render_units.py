"""The units and class C sections of report.md and report.html. Like render.py, it draws what metrics.py measured and
computes no figure of its own beyond formatting and picking the month ends a trend table shows."""

from collect import DOSING_SHORT as DOSING
from fmt import details, esc, month_name, num, pct, row_html

TREND_MONTHS = 6  # month ends in a trend table, before the column for the last landing
COVERAGE_WEEKS = 8  # week ends in the coverage trend table, before the column for the last measured merge


def count_share(k, n):
    """A count with its share in brackets, or the count alone when there is nothing to divide by."""
    return f"{num(k)} ({pct(k, n)})" if n else num(k)


def lib_rows_boundaries(u, order):
    libs = u["now"]["libraries"]
    for name in order:
        lib = libs.get(name)
        if not lib:
            continue
        d = lib["decls"]
        yield [
            name,
            num(lib["files"]),
            num(lib["fsi"]),
            num(lib["public"]),
            f"{d.get('function', 0)}/{d.get('type', 0)}/{d.get('union_case', 0)}/{d.get('member', 0)}",
            pct(lib["public_documented"], lib["public"]),
            num(lib["modules"]),
            num(lib["types"]),
            num(lib["fan_out"]),
            num(lib["fan_in"]),
            num(lib["module_edges"]),
            num(lib["module_edges_cross"]),
            "" if lib["allowances"] is None else num(lib["allowances"]),
        ]


BOUNDARY_HEAD = [
    "Library",
    "Files",
    ".fsi files",
    "Public declarations",
    "Functions/types/cases/members",
    "Documented",
    "Modules",
    "Types",
    "Projects it references",
    "Projects referencing it",
    "Module dependencies",
    "Of which on another library",
    "Dependency-rule exceptions",
]


def coverage_cells(fig):
    """The line and the branch coverage of one library or file as two cells; blank when it was not measured."""
    if not fig:
        return ["", ""]
    lc, lv, bc, bv = fig
    return [pct(lc, lv), pct(bc, bv)]


def lib_coverage(c, name):
    """The coverage cells of a library at the last measured merge: blank with no measurement, and "no test loads it"
    for an assembly the coverage job names as loaded by no test."""
    if not c:
        return ["", ""]
    if name in c["unmeasured"]:
        return ["no test loads it", ""]
    return coverage_cells(c["libraries"].get(name))


def lib_rows_complexity(u, order, deep):
    libs = u["now"]["libraries"]
    for name in order:
        lib = libs.get(name)
        if not lib:
            continue
        yield [
            name,
            num(lib["functions"]),
            num(lib["depth_max"]),
            count_share(lib["deep"], lib["functions"]),
            f"{num(lib['branches_p50'])}/{num(lib['branches_p90'])}/{num(lib['branches_max'])}",
            num(lib["tests"]),
            num(lib["test_lines"]),
            num(lib["public_functions"]),
            count_share(lib["unnamed_functions"], lib["public_functions"]),
            *lib_coverage(u.get("coverage"), name),
        ]


def complexity_head(deep):
    return [
        "Library",
        "Functions",
        "Deepest nesting",
        f"Nested more than {deep}",
        "Branches 50th/90th/largest",
        "Test definitions",
        "Test lines",
        "Public functions",
        "Named by no test",
        "Line coverage",
        "Branch coverage",
    ]


def coverage_columns(w):
    """The last COVERAGE_WEEKS weeks with a measured merge, oldest first."""
    return [k for k, p in w.items() if p.get("coverage")][-COVERAGE_WEEKS:]


def coverage_trend_rows(result, libs):
    """Per library, the line and the branch coverage at the end of each week with a measured merge and at the last
    measured merge, as line/branch."""
    w, c = result["weekly"], result["units"].get("coverage")
    keys = coverage_columns(w)

    def both(fig):
        return "/".join(coverage_cells(fig)) if fig else ""

    for name in libs:
        cells = [both(w[k]["coverage"]["libraries"].get(name)) for k in keys]
        if any(cells) or (c and name in c["libraries"]):
            yield [name, *cells, both(c["libraries"].get(name)) if c else ""]


def coverage_trend_head(result):
    return ["Library", *(f"Week {k}" for k in coverage_columns(result["weekly"])), "Last measured merge"]


# the measures a trend table can show: (key, title, value of one library at one period, as text)
TRENDS = (
    (
        "documented",
        "Public declarations documented with ///",
        lambda lib: count_share(lib["public_documented"], lib["public"]),
    ),
    ("public", "Public declarations", lambda lib: num(lib["public"])),
    ("cross", "Module dependencies on another library", lambda lib: num(lib["module_edges_cross"])),
    ("deep", "Functions nested more than four levels", lambda lib: num(lib["deep"])),
    ("tests", "Test lines", lambda lib: num(lib["test_lines"])),
    (
        "unnamed",
        "Public functions named by no test",
        lambda lib: count_share(lib["unnamed_functions"], lib["public_functions"]),
    ),
    ("allow", "Dependency-rule exceptions", lambda lib: "" if lib["allowances"] is None else num(lib["allowances"])),
)


def trend_columns(m):
    keys = [k for k, p in m.items() if p.get("units")][-TREND_MONTHS:]
    return keys


def trend_rows(result, get, libs):
    m, u = result["monthly"], result["units"]
    keys = trend_columns(m)
    for name in libs:
        cells = []
        for k in keys:
            lib = m[k]["units"]["libraries"].get(name)
            cells.append(get(lib) if lib else "")
        now = u["now"]["libraries"].get(name)
        yield [name, *cells, get(now) if now else ""]


def trend_head(result):
    return ["Library", *(month_name(k) for k in trend_columns(result["monthly"])), "Last merge"]


def period_rows(ps):
    """Per period: the libraries and modules with a signature file, the module fan-out and fan-in, the modules with a
    deeply nested function, and the ring allowances."""
    for k, p in ps.items():
        u = p.get("units")
        if not u or not u["modules"]:
            continue
        s = u["modules"]
        yield [
            k,
            f"{u['libraries_with_fsi']} of {u['libraries_total']}",
            f"{s['fsi']} of {s['modules']}",
            f"{s['fan_out_p50']}/{s['fan_out_p90']}/{s['fan_out_max']}",
            f"{s['fan_in_p50']}/{s['fan_in_p90']}/{s['fan_in_max']}",
            num(s["with_deep"]),
            "" if u["allowances"] is None else num(u["allowances"]),
        ]


PERIOD_HEAD = [
    "Period",
    "Libraries with a .fsi",
    "Modules with a .fsi",
    "Modules a module uses 50th/90th/largest",
    "Modules using a module 50th/90th/largest",
    "Modules with a function nested more than four",
    "Dependency-rule exceptions",
]


def file_coverage(c, r):
    """The coverage cells of a shipped file: its figures, or why it has none when its library was measured: no test
    loads the library, the file is newer than the measured commit, or it has no code lines."""
    if not c:
        return ["", ""]
    if r["library"] in c["unmeasured"]:
        return ["no test loads it", ""]
    if not r.get("measured", True):
        return ["not measured yet", ""]
    # a file of declarations only, types or a namespace, compiles to no line coverlet can count
    return coverage_cells(r["coverage"]) if r.get("coverage") else ["no code lines", ""]


def module_rows(u, libs):
    for r in u["modules"]:
        if r["library"] not in libs:
            continue
        yield [
            r["file"].split("/", 2)[-1],
            r["library"],
            "yes" if r["fsi"] else "",
            num(r["public"]),
            pct(r["public_documented"], r["public"]),
            num(r["fan_out"]),
            num(r["fan_out_cross"]),
            num(r["fan_in"]),
            num(r["functions"]),
            num(r["depth_max"]),
            num(r["deep"]),
            f"{num(r['branches_p50'])}/{num(r['branches_p90'])}/{num(r['branches_max'])}",
            num(r["allowances"]),
            *file_coverage(u.get("coverage"), r),
        ]


MODULE_HEAD = [
    "File",
    "Library",
    ".fsi",
    "Public declarations",
    "Documented",
    "Uses",
    "Of which another library",
    "Used by",
    "Functions",
    "Deepest nesting",
    "Nested more than four",
    "Branches 50th/90th/largest",
    "Dependency-rule exceptions",
    "Line coverage",
    "Branch coverage",
]


def problem_rows(ps):
    for k, p in ps.items():
        q = p.get("problems")
        if q is None:
            continue
        libs = ", ".join(f"{n} {c}" for n, c in sorted(q["libraries"].items(), key=lambda x: (-x[1], x[0]))[:4])
        yield [
            k,
            num(q["opened"]),
            num(q.get("reported")),
            num(q["closed"]),
            num(q["reopened"]),
            num(q["open_at_end"]),
            "" if q["days_to_close_median"] is None else f"{q['days_to_close_median']:.1f}",
            "" if q["days_to_close_max"] is None else f"{q['days_to_close_max']:.0f}",
            f"{q['mapped']} of {q['opened']}" if q["opened"] else "",
            libs,
        ]


PROBLEM_HEAD = [
    "Period",
    "Opened",
    "Likely reported",
    "Closed",
    "Reopened",
    "Open at the end",
    "Median days to close",
    "Longest days to close",
    "Mapped to a library",
    "Libraries mapped most",
]


def soup_rows(s):
    for b in s["by"]:
        yield [b["source"], b["group"], b["kind"], num(b["count"])]


def inventory_rows(s):
    for p in sorted(s["inventory"], key=lambda p: (p["source"], p["group"], not p["direct"], p["name"].lower())):
        yield [p["name"], p["version"], p["source"], p["group"], "direct" if p["direct"] else "transitive"]


def unpinned_rows(s):
    for u in s["unpinned_refs"]:
        yield [f"{u['file']}:{u['line']}", u["package"], u["version"] or "none"]


def summary(result):
    """The opening prose of the units section, from the last landing."""
    u, c = result["units"], result["class_c"]
    now = u["now"]
    libs = now["libraries"]
    dosing = [libs[d] for d in DOSING if d in libs]
    pub = sum(lib["public"] for lib in dosing)
    doc = sum(lib["public_documented"] for lib in dosing)
    fns = sum(lib["functions"] for lib in dosing)
    deep = sum(lib["deep"] for lib in dosing)
    unnamed = sum(lib["unnamed_functions"] for lib in dosing)
    pubf = sum(lib["public_functions"] for lib in dosing)
    i = c["issues"]
    return [
        f"At the latest merge, {now['libraries_with_fsi']} of the {now['libraries_total']} libraries and "
        f"{now['modules']['fsi']} of the {now['modules']['modules']} shipped modules have a signature file (.fsi).",
        f"The four dosing libraries declare {num(pub)} public functions, types, union cases and members, "
        f"{pct(doc, pub)} of them documented with ///; {num(deep)} of their {num(fns)} functions "
        f"({pct(deep, fns)}) are nested more than {u['deep_limit']} levels, and {num(unnamed)} of their {num(pubf)} "
        f"public "
        f"functions ({pct(unnamed, pubf)}) are named by no test of their own test project.",
        f"The dependency rule check lists {num(now['allowances'])} allowed violations.",
        coverage_sentence(u.get("coverage")),
        f"{num(i['total'])} issues are labelled bug, {num(i['open'])} of them open; {num(i['mapped'])} "
        f"({pct(i['mapped'], i['total'])}) map to a library: {num(i['mapped_by_pr'])} through the pull request that "
        f"closed them, {num(i['mapped_by_scope'])} more by the scope of their title and {num(i['mapped_by_text'])} "
        f"more by naming one. Per library, the most problem reports map to "
        + ", ".join(f"{n} ({c})" for n, c in sorted(i["by_library"].items(), key=lambda x: (-x[1], x[0]))[:5])
        + ".",
        f"No commit message and no test line carries a requirement or risk-control identifier "
        f"({num(c['trace']['commits_with_id'])} commits, {num(c['trace']['test_lines_with_id'])} test lines)."
        if not c["trace"]["commits_with_id"] and not c["trace"]["test_lines_with_id"]
        else f"{num(c['trace']['commits_with_id'])} commits and {num(c['trace']['test_lines_with_id'])} test lines "
        f"carry a "
        f"requirement or risk-control identifier.",
        f"The build pins {num(c['soup']['packages'])} third-party packages; {num(c['soup']['unpinned'])} of the "
        f'{num(c["soup"]["script_refs"])} #r "nuget:" references in scripts pin no version, in '
        f"{len(c['soup']['unpinned_files'])} files.",
    ]


def coverage_sentence(c):
    """The coverage of the dosing libraries at the last merge the coverage job measured, or why there is none."""
    if not c:
        return (
            "No coverage is measured yet: the coverage job's artifact lasts 7 days and no run of this tool has "
            "read one."
        )
    figs = [c["libraries"][d] for d in DOSING if d in c["libraries"]]
    lc, lv, bc, bv = (sum(f[i] for f in figs) for i in range(4))
    loaded = ", ".join(c["unmeasured"]) or "none"
    return (
        f"At {c['sha'][:10]} ({c['landed']}), the last merge the coverage job measured, tests run "
        f"{pct(lc, lv)} of the lines of the four dosing libraries ({num(lc)} of {num(lv)}) and {pct(bc, bv)} of "
        f"their branches; libraries no test loads: {loaded}."
    )


def html_table(head, rows, cls=""):
    heads = "".join(f"<th>{esc(h)}</th>" for h in head)
    return (
        f'<div class="scroll"><table{cls}><thead><tr>{heads}</tr></thead>'
        f"<tbody>{''.join(row_html(r) for r in rows)}</tbody></table></div>"
    )


def card(title, ref, body, caption):
    return (
        f"<figure><h3>{esc(title)}</h3>{body}<figcaption>{esc(caption)} "
        f'<a href="#d-{ref}">Definition</a></figcaption></figure>'
    )


def page_sections(result):
    u, c = result["units"], result["class_c"]
    order, deep = u["order"], u["deep_limit"]
    w, m = result["weekly"], result["monthly"]
    out = [
        "<h2>Libraries and modules</h2>",
        '<p class="cap">Per library (a project under src/) and per module (a shipped .fs file), at the last '
        "merge and at each month end. These figures are new: each shows a trend and enters no verdict.</p>",
        '<ul class="cap">' + "".join(f"<li>{esc(b)}</li>" for b in summary(result)) + "</ul>",
        card(
            "Per library: boundaries",
            "units",
            html_table(BOUNDARY_HEAD, lib_rows_boundaries(u, order)),
            "Dosing libraries first. Dependency-rule exceptions are read from the dependency rule check's own "
            "inventory.",
        ),
        card(
            "Per library: complexity and tests",
            "complexity",
            html_table(complexity_head(deep), lib_rows_complexity(u, order, deep)),
            "Nesting counts the blocks opened by arms, lambdas, then and else, try, loops and computation "
            "expressions. Named by no test means no test file of the library's test project names the function. "
            "Coverage is that of the last merge the coverage job measured, which may be a few merges older.",
        ),
    ]
    out.append(
        details(
            "Coverage by library, weekly (line/branch)", coverage_trend_head(result), coverage_trend_rows(result, order)
        )
    )
    for _key, title, get in TRENDS:
        out.append(details(f"Trend by library: {title.lower()}", trend_head(result), trend_rows(result, get, order)))
    out += [
        details("Modules and the dependency rule, weekly", PERIOD_HEAD, list(period_rows(w))[::-1]),
        details("Modules and the dependency rule, monthly", PERIOD_HEAD, list(period_rows(m))[::-1]),
        details("Modules of the dosing libraries at the latest merge", MODULE_HEAD, module_rows(u, DOSING)),
        details(
            "Modules of the other libraries at the latest merge",
            MODULE_HEAD,
            module_rows(u, [x for x in order if x not in DOSING]),
        ),
        "<h2>Class C support</h2>",
        card(
            "Problem reports, monthly",
            "problems",
            html_table(PROBLEM_HEAD, list(problem_rows(m))[::-1][:18]),
            "Issues labelled bug now, by when they were opened, closed and reopened. Likely reported are those of "
            "the opened that stayed open more than 72 hours or are still open; the rest are work tickets. The "
            "last 18 months; the table below has every month.",
        ),
        details("Problem reports, weekly", PROBLEM_HEAD, list(problem_rows(w))[::-1]),
        details("Problem reports, monthly", PROBLEM_HEAD, list(problem_rows(m))[::-1]),
        card(
            "Third-party packages (SOUP) at the latest merge",
            "soup",
            html_table(["Source", "Group", "Kind", "Packages"], soup_rows(c["soup"])),
            "From paket.lock and package-lock.json. The full inventory is folded below.",
        ),
        details(
            "Every pinned package with its version",
            ["Package", "Version", "Source", "Group", "Kind"],
            inventory_rows(c["soup"]),
        ),
        details("Script references that pin no version", ["Where", "Package", "Version"], unpinned_rows(c["soup"])),
    ]
    return out


DEFINITIONS = [
    (
        "units",
        """**Libraries and modules.** A library is a project under `src/`; a module is one shipped `.fs` file, with the
modules nested in it counted inside it. Every figure is read from the text at the commit, with no build. **.fsi files**
are signature files beside a shipped `.fs` file. **Public declarations** are the functions (a `let` with parameters or a
lambda on its right-hand side), types, union cases and members that are not `private` or `internal` and not inside a
private module or type; **documented** means a `///` line above, attributes between allowed. Record fields are not
counted. **Projects it references** and **referencing it** are the `ProjectReference` lines between projects under
`src/`. A **module dependency** is a shipped file that another one uses: it opens a module of it, names one of its
modules or types with a qualified name whose last part the module declares, or uses unqualified a name of an
automatically opened module or a namespace-level type of it that is in scope. Only files the compiler would let it see
count: an earlier file of its own project, or a file of a project it references. **Dependency-rule exceptions** are the
entries of the dependency rule check's own inventory (`scripts/CheckDependencyRule.fsx` and
`scripts/DependencyRule.fsx`): outward project references, files and tokens allowed in the core, core files allowed to
name a setting, and server files allowed to name the contract; the check fails when an entry no longer matches, so at a
commit whose build passed this is the number of violations. Blank before the check existed.""",
    ),
    (
        "complexity",
        """**Nesting and branches.** A function is a module-level `let` with parameters or a member with a
body, up to the next line indented no deeper. Its **nesting** is the deepest count of blocks around a line: a match
or function arm, a lambda, `then` and `else`, `try` and `finally`, a loop, a computation expression or a nested
function, each counted when it holds the lines indented under it, or when its body follows the arrow or `then` on
the same line. A record, a list or a pipeline step indents lines without nesting them and does not count. Its
**branches** are the arms (lines that start with a bar and hold their arrow, so the first lines of an or-pattern do
not count) and each `if` and `elif`. Nested more than four levels is a policy line, not a measured limit. Branches
are shown as the 50th and 90th percentiles (nearest rank) and the largest, over the library's functions. **Test
definitions** count `test`, `testCase`, `testProperty` and their variants in the library's test project; a test
generated in a loop counts once. **Named by no test** is a public function whose qualified name, or bare name in a
file that opens its module, no test file of the library's test project contains; a function tested only through
its callers counts as named by no test.""",
    ),
    (
        "problems",
        """**Problem reports.** The GitHub issues that carry the label bug at the time of the run, by the
period in which each was opened, closed and reopened; an issue relabelled later moves with its label. **Likely
reported** are the issues opened in the period that were still open at the run or stayed open more than 72 hours
(`classc.REPORT_HOURS`) after they were opened; the rest were closed within three days and are taken to be work
tickets, an issue opened by the developer who then fixes it, not a report from someone who met a problem. The
threshold is a choice, and an issue still open counts as reported even when it is younger than the threshold, so
the count is an upper bound. Days to close
are from opening to each close in the period. An issue maps to a library when a pull request GitHub records as
closing it changed the library's shipped files; failing that, when its title has a conventional scope that names one
library (fix(genform): ...); failing that, when its title or body names the library (Utils, Logging and Agents only
by their project name, being ordinary words). Only the first of these that gives a library counts, because the text
names libraries in passing: in a hand-checked sample of five issues mapped by text alone, the text named the
library at fault in all five and a second library besides in four.""",
    ),
    (
        "coverage",
        """**Coverage.** The share of a library's or a file's lines that the tests run, and of its branches
that they take, read from the Cobertura file of the coverage job in `.github/workflows/build.yml` (`dotnet run
Coverage`, coverlet), for the last commit of master that the job measured; a week's figure is that of its last
measured merge, blank when no merge of the week was measured. GitHub keeps the job's artifact for 7 days, so this
tool reads each artifact while it lasts and keeps the figures (`coverage.py`): weeks before the first run of the
tool, and any stretch of more than 7 days between two runs, stay blank. A line reported by several classes (F#
compiles closures and nested modules to classes of their own) counts once. The branch figure counts the branches of
the compiled code, and F# compiles a pattern match, a closure or an option into branches the source does not show,
so it reads lower than the source would suggest; its trend is the useful part. An assembly that no test project
loads is not measured at all. Two runs of one commit differ a little, because the property tests draw random inputs:
at 80b0a03d38 two runs agreed on the lines to within 0.02 percentage points per library and on the branches to
within 2 (GenUNITS, 49.3% and 51.3%), so a weekly change in the branch figure smaller than that is noise. Coverage
says that a line ran under a test, not that a test checked what it did.""",
    ),
    (
        "soup",
        """**Third-party packages.** Every package `paket.lock` pins, by paket group, and every package
`package-lock.json` pins, split by whether npm marks it a development dependency; direct when `paket.dependencies`
or `package.json` names it. A script reference `#r "nuget: X"` with no version, or with a floating one, pins
nothing, so a later restore can bring in a different package. **Traceability
identifiers** are tokens such as REQ-12, SRS-3, RC-7 or HAZ-9 in a commit message or a test line.""",
    ),
]
