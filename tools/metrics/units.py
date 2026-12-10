"""The software's parts and their boundaries at one commit, per library (a project under src/) and per module (a
shipped .fs file): signature files, the public surface and its documentation, project and module coupling, the
dependency rule's recorded violations, nesting and branching per function, and the tests per library. Also the
third-party packages (SOUP) the build pins, the `#r "nuget: X"` references that pin nothing, and identifiers of
requirements or risk controls in the tests.

Everything is read from the text at the commit, through git, with no build. F# layout is significant and Fantomas
fixes the indent at four spaces, so the scanner follows the indentation to tell a module-level declaration from a
body line, and uses the depth of indentation inside a function as its nesting. What a text scan cannot see (type
inference, overload resolution, what an `open` of a namespace brings in) is approximated as each function says; the
validation table of MAINTAINING.md gives the errors measured by hand.

Nothing here reads an author name or a commit trailer.
"""

import collections
import hashlib
import json
import os
import re
import sys

from collect import blobs, git, is_shipped, is_test, load, percentile, save

# part of the cache key: a change to what scan or soup read computes every snapshot again
UNITS_VERSION = "2"
DEEP = 4  # a function nested more than this many levels counts as deeply nested; policy, not a measured limit
INDENT = 4

STRING = re.compile(r'"(?:\\.|[^"\\])*"')
CHAR = re.compile(r"'(?:\\.|[^'\\])'")
ATTRS = re.compile(r"^(\[<[^\]]*>\]\s*)+")
MODULE = re.compile(r"module\s+(?:(private|internal)\s+)?(?:rec\s+)?([A-Za-z_][\w.]*)\s*(=\s*(.*))?$")
NAMESPACE = re.compile(r"namespace\s+(?:rec\s+|global\s*)?([\w.]*)")
TYPE = re.compile(r"(?:type|and)\s+(?:(private|internal)\s+)?(?:\[<[^\]]*>\]\s*)?([A-Za-z_]\w*|``[^`]+``)")
EXCEPTION = re.compile(r"exception\s+([A-Za-z_]\w*)")
LET = re.compile(
    r"(?:let|and)\s+(?:(?:rec|inline|mutable)\s+)*(?:(private|internal)\s+)?(?:(?:rec|inline|mutable)\s+)*"
    r"(\(\|[^)]*\|\)|\([^)\s]+\)|``[^`]+``|[A-Za-z_][\w']*)\s*(.*)$"
)
MEMBER = re.compile(
    r"(?:static\s+)?(?:abstract\s+member|abstract|member|override|default|new)\b\s*(?:(private|internal)\b)?"
    r"\s*(?:[a-z_]\w*\.|__\.|_\.)?([A-Za-z_]\w*)?"
)
OPEN = re.compile(r"open\s+(?:type\s+)?([A-Za-z_][\w.]*)")
ALIAS = re.compile(r"module\s+([A-Z]\w*)\s*=\s*([A-Z][\w.]*)$")
ARM = re.compile(r"\|(?![>|\]}])")
IF = re.compile(r"\bif\b")
ELIF = re.compile(r"\belif\b")
QUALIFIED = re.compile(r"(?<![\w.'])([A-Z][\w]*(?:\.[A-Za-z_][\w]*)+)")
WORD = re.compile(r"(?<![\w.'])([A-Za-z_][\w']*)")
TEST_DEF = re.compile(
    r"(?<![\w.])(?:f|p)?(?:test|testCase|testCaseAsync|testProperty|testPropertyWithConfig|testTask|"
    r"testAsync|testTheory|testSequenced)\s+(?:\w+\s+)?(?:\$)?\""
)
# identifiers a requirement or a risk control would carry: REQ-12, SRS-3, URS_4, RC-7, RCM-2, HAZ-9, RISK-1
TRACE_ID = re.compile(r"\b(?:REQ|SRS|SWRS|SDS|URS|RCM?|HAZ|RISK|RSK)[-_]\d+\b")
NUGET_REF = re.compile(r'#r\s+"nuget:\s*([^",]+?)\s*(?:,\s*([^"]*))?"')


def short(project):
    """The short name of a project, without Informedica. and .Lib: GenORDER, GenPRES.Server."""
    s = project[len("Informedica.") :] if project.startswith("Informedica.") else project
    return s[: -len(".Lib")] if s.endswith(".Lib") else s


INTERPOLATED = re.compile(r'\$"""(.*?)"""|\$"((?:\\.|[^"\\])*)"')
HOLE = re.compile(r"\{([^{}]*)\}")


def code(line):
    """A line with its string and character literals blanked and a trailing // comment cut. The holes of an
    interpolated string are code, so they are kept, after the line."""
    holes = [h for m in INTERPOLATED.finditer(line) for h in HOLE.findall(m.group(1) or m.group(2) or "")]
    s = CHAR.sub("' '", STRING.sub('""', INTERPOLATED.sub('""', line)))
    i = s.find("//")
    s = s[:i] if i >= 0 else s
    return " ".join([s.rstrip()] + holes) if holes else s


def significant(text):
    """The lines of a file that carry code, as (line index, indent, code text): blank lines, comment lines and the
    lines inside a triple-quoted string are left out."""
    out, quoted = [], False
    for i, raw in enumerate(text.splitlines()):
        q = raw.count('"""') % 2
        s = raw.strip()
        if not quoted and s and not s.startswith(("//", "(*", "#if", "#else", "#endif", "#nowarn", "#r ", "#load")):
            c = code(s).rstrip()
            if c:
                out.append((i, len(raw) - len(raw.lstrip()), c))
        quoted = quoted != bool(q)
    return out


def documented(lines, i):
    """Whether the declaration on line i has a /// line above it, attributes between them allowed."""
    j = i - 1
    while j >= 0 and lines[j].strip().startswith("[<"):
        j -= 1
    return j >= 0 and lines[j].strip().startswith("///")


OPENS = re.compile(r"(?:->|\bthen|\belse|\btry|\bfinally|\bdo|\b[a-z]\w*\s*\{)$|^(?:else|try|finally)$")
INLINE = re.compile(r"->\s*\S|\bthen\s+\S")
# a nested let with parameters, annotated, tupled or with a return type: not a value (let x =, let x: T =, let a, b =)
NESTED_FN = re.compile(r"let\s+(?:rec\s+|inline\s+)*[a-z_][\w']*\s+(?![:=,])[^=]*=$")


def opens_block(s):
    """Whether a body line opens a block that the deeper lines under it belong to: a match or function arm, a lambda,
    then, else, try, finally, a loop, a computation expression, or a nested function. A record, a list or a pipeline
    step indents the lines under it without nesting them, and does not count."""
    return bool(OPENS.search(s) or NESTED_FN.match(s))


def inline_block(s):
    """Whether a line holds a block on the line itself: an arm or lambda with its body after the arrow, or a then with
    its result after it."""
    return bool(INLINE.search(s))


def branches(s):
    """The branches a line adds: an arm (a line that starts with a bar and has its arrow, so the first lines of an or-
    pattern do not count) and each if and elif."""
    return bool(ARM.match(s) and "->" in s) + len(IF.findall(s)) + len(ELIF.findall(s))


def has_params(rest):
    """Whether the text after a let-bound name declares parameters: anything other than = or a type annotation, or a
    right-hand side that is a lambda."""
    r = rest.strip()
    if not r:  # the name alone on its line: Fantomas puts a long parameter list on the lines below
        return True
    if r.startswith("<"):  # explicit type parameters
        depth = 0
        for k, ch in enumerate(r):
            depth += ch == "<"
            depth -= ch == ">"
            if depth == 0:
                r = r[k + 1 :].strip()
                break
    if r.startswith(","):  # a tuple pattern, let a, b = ...
        return False
    if r.startswith("="):
        rhs = r[1:].strip()
        return rhs.startswith(("fun ", "function")) or rhs == "function"
    if r.startswith(":"):
        return "->" in r.split("=")[0]
    return bool(r)


def scan(path, text):
    """One file: the modules it declares, its public declarations, its functions with their nesting and branches, and
    the names it opens and qualifies.

    A function is a let with parameters (or a lambda on its right-hand side) at module level, or a member of a type,
    up to the next line indented no deeper than it. Its nesting is the deepest indentation of its body in four-space
    steps below its first line, and its branches are the match and function arms (lines that start with a bar) and the
    if and elif keywords in it. Nested lets belong to the function they are in."""
    raw = text.splitlines()
    sig = significant(text)
    f = {
        "path": path,
        "namespace": "",
        "modules": [],
        "decls": collections.Counter(),
        "documented": collections.Counter(),
        "public": [],
        "functions": [],
        "opens": [],
        "qualified": collections.Counter(),
        "words": set(),
        "aliases": {},
    }
    # the stack holds (indent, kind, info); a top-level module or namespace sits at indent -1
    stack = [
        (-1, "namespace", {"name": "", "private": False, "names": set(), "types": set(), "mods": set(), "auto": False})
    ]
    pending = []  # attributes on their own lines, waiting for the declaration they belong to
    fn = None  # the function whose body is being read: dict(start, indent, depth, branches)
    last = {}  # the kind of the last declaration at each indent, so and continues a type or a let
    for _n, (i, ind, s) in enumerate(sig):
        f["words"].update(WORD.findall(s))
        for q in QUALIFIED.findall(s):
            f["qualified"][q] += 1
        if fn and ind <= fn["indent"]:
            f["functions"].append(fn)
            fn = None
        if fn:
            # the first body line sets the level the indentation is counted from
            fn["body"] = fn["body"] or ind
            fn["indent_depth"] = max(fn["indent_depth"], max(0, ind - fn["body"]) // INDENT)
            blocks = fn["blocks"]
            while blocks and blocks[-1][0] >= ind:
                blocks.pop()
            fn["depth"] = max(fn["depth"], sum(o for _, o in blocks) + inline_block(s))
            blocks.append((ind, opens_block(s)))
            fn["branches"] += branches(s)
            # an arm whose pattern or when guard wraps has its arrow on a later line; an or-pattern's bar lines
            # without an arrow end at a bar line with one, which branches already counts
            arm, arrow = bool(ARM.match(s)), "->" in s
            if arm:
                fn["arm_open"] = not arrow
            elif arrow and fn.get("arm_open"):
                fn["branches"] += 1
                fn["arm_open"] = False
            fn["end"] = i
            # a member defined inside a function body (an object expression) is part of that function
            continue
        while len(stack) > 1 and stack[-1][0] >= ind:
            stack.pop()
        kind, info = stack[-1][1], stack[-1][2]
        m_open = OPEN.match(s)
        if m_open:
            f["opens"].append((m_open.group(1), [x[2]["name"] for x in stack if x[1] in ("module", "namespace")][-1]))
            continue
        attrs = ATTRS.match(s)
        d = s[attrs.end() :] if attrs else s
        if attrs:
            pending.append(attrs.group(0))
        if not d:
            continue
        auto = any("AutoOpen" in a for a in pending)
        pending = []
        if kind in ("module", "namespace"):
            outer_private = any(x[2].get("private") for x in stack)
            ns = NAMESPACE.match(d) if ind == 0 else None
            if ns:
                stack = [
                    (
                        -1,
                        "namespace",
                        {
                            "name": ns.group(1),
                            "private": False,
                            "names": set(),
                            "types": set(),
                            "mods": set(),
                            "auto": False,
                        },
                    )
                ]
                f["namespace"] = ns.group(1)
                continue
            m = MODULE.match(d)
            if m:
                private, name, eq, rhs = m.group(1), m.group(2), m.group(3), (m.group(4) or "").strip()
                if eq and rhs:
                    # a module abbreviation, module VRD = Variable.Dto: a reference, not a module
                    f["aliases"][name] = rhs
                    continue
                full = ".".join(x for x in (info["name"], name) if x)
                mod = {
                    "name": full,
                    "private": bool(private) or outer_private,
                    "names": set(),
                    "types": set(),
                    "mods": set(),
                    "auto": auto,
                    "line": i,
                }
                f["modules"].append(mod)
                info["names"].add(name.split(".")[-1])
                info["mods"].add(name.split(".")[-1])
                if not mod["private"]:
                    f["decls"]["module"] += 1
                    f["documented"]["module"] += documented(raw, i)
                    f["public"].append(("module", full, i))
                stack.append((ind if eq else -1, "module", mod))
                continue
            m = TYPE.match(d) if d.startswith("type ") or (d.startswith("and ") and last.get(ind) == "type") else None
            m = m or EXCEPTION.match(d)
            if m:
                private = (m.group(1) if m.re is TYPE else None) or outer_private
                name = m.group(2) if m.re is TYPE else m.group(1)
                info["names"].add(name)
                info["types"].add(name)
                last[ind] = "type"
                rep_private = bool(re.search(r"=\s*private\b", d))
                t = {
                    "name": name,
                    "private": bool(private),
                    "cases_private": bool(private) or rep_private,
                    "body": None,
                }
                if not private:
                    f["decls"]["type"] += 1
                    f["documented"]["type"] += documented(raw, i)
                    f["public"].append(("type", f"{info['name']}.{name}", i))
                # a union on the type's own line: type T = | A | B
                after = d.split("=", 1)[1] if "=" in d else ""
                if re.match(r"\s*(?:private\s+)?\|", after):
                    for c in re.findall(r"\|\s*([A-Z]\w*)", after):
                        info["names"].add(c)
                        if not t["cases_private"]:
                            f["decls"]["union_case"] += 1
                            f["documented"]["union_case"] += documented(raw, i)
                stack.append((ind, "type", t))
                continue
            m = LET.match(d) if d.startswith(("let ", "and ")) else None
            if m:
                private, name, rest = m.group(1), m.group(2), m.group(3)
                last[ind] = "let"
                is_fn = has_params(rest)
                info["names"].add(name)
                if not private and not outer_private:
                    key = "function" if is_fn else "value"
                    f["decls"][key] += 1
                    f["documented"][key] += documented(raw, i)
                    f["public"].append((key, f"{info['name']}.{name}", i))
                if is_fn:
                    fn = {
                        "name": f"{info['name']}.{name}",
                        "start": i,
                        "end": i,
                        "indent": ind,
                        "body": 0,
                        "depth": 0,
                        "indent_depth": 0,
                        "blocks": [],
                        "branches": len(IF.findall(d)) + len(ELIF.findall(d)),
                        "public": not (private or outer_private),
                    }
                else:
                    stack.append((ind, "value", {}))
                continue
            stack.append((ind, "other", {}))
            continue
        if kind == "type":
            if info["body"] is None:
                info["body"] = ind
                if d == "private":
                    info["cases_private"] = True
                    continue
            if d.startswith("interface ") and d.endswith(" with"):
                stack.append((ind, "type", dict(info, body=None)))
                continue
            if ind == info["body"] and ARM.match(d) and re.match(r"\|\s*([A-Z]\w*)", d):
                case = re.match(r"\|\s*([A-Z]\w*)", d).group(1)
                if not info["cases_private"]:
                    f["decls"]["union_case"] += 1
                    f["documented"]["union_case"] += documented(raw, i)
                stack.append((ind, "other", {}))
                for x in reversed(stack):
                    if x[1] in ("module", "namespace"):
                        x[2]["names"].add(case)
                        break
                continue
            m = MEMBER.match(d)
            if m and not d.startswith("default") and not re.match(r"(?:static\s+)?member\s+val\b", d):
                public = not (
                    m.group(1) or info["private"] or any(x[2].get("private") for x in stack if x[1] == "module")
                )
                if public:
                    f["decls"]["member"] += 1
                    f["documented"]["member"] += documented(raw, i)
                    f["public"].append(("member", f"{info['name']}.{m.group(2) or 'new'}", i))
                if "=" in d and not d.startswith(("abstract", "static abstract")):
                    fn = {
                        "name": f"{info['name']}.{m.group(2) or 'new'}",
                        "start": i,
                        "end": i,
                        "indent": ind,
                        "body": 0,
                        "depth": 0,
                        "indent_depth": 0,
                        "blocks": [],
                        "branches": len(IF.findall(d)) + len(ELIF.findall(d)),
                        "public": public,
                    }
                continue
            if re.match(r"(?:static\s+)?member\s+val\b", d):
                f["decls"]["member"] += 1
                f["documented"]["member"] += documented(raw, i)
                continue
            if d.startswith("member") or d.startswith("default"):
                continue
            stack.append((ind, "other", {}))
            continue
        # a body line of a value or of an expression at module level
        stack.append((ind, "other", {}))
    if fn:
        f["functions"].append(fn)
    for x in f["functions"]:
        x.pop("blocks", None)
    f["top"] = stack[0][2]
    for m in f["modules"] + [f["top"]]:
        for k in ("names", "types", "mods"):
            m[k] = sorted(m[k])
    return f


def complexity(functions):
    """Nesting and branching over a set of functions: how many there are, the deepest nesting, the number nested more
    than DEEP levels, and the 50th, 90th and largest branch counts."""
    b = [x["branches"] for x in functions]
    return {
        "functions": len(functions),
        "depth_max": max((x["depth"] for x in functions), default=0),
        "deep": sum(x["depth"] > DEEP for x in functions),
        "branches_p50": percentile(b, 0.5),
        "branches_p90": percentile(b, 0.9),
        "branches_max": max(b, default=0),
    }


def test_index(text):
    """What a test file names, from its code only (strings and comments left out): the bare words, every run of
    adjacent names in a qualified name (Order.Dto.fromDto gives Order.Dto, Dto.fromDto and Order.Dto.fromDto), and
    the modules it opens, by their last parts."""
    words, chains, opens, aliases = set(), set(), set(), {}
    for _, _, c in significant(text):
        a = ALIAS.match(c)
        if a:
            aliases[a.group(1)] = a.group(2)
            continue
        m = OPEN.match(c)
        if m:
            parts = m.group(1).split(".")
            opens |= {".".join(parts[k:]) for k in range(len(parts))}
            continue
        words.update(WORD.findall(c))
        for q in QUALIFIED.findall(c):
            parts = q.split(".")
            if parts[0] in aliases:  # module FormPatient = Informedica.GenForm.Lib.Patient
                parts = aliases[parts[0]].split(".") + parts[1:]
            chains |= {".".join(parts[a:b]) for a in range(len(parts)) for b in range(a + 2, len(parts) + 1)}
    return {"words": words, "chains": chains, "opens": opens}


def untested(public_fns, tests):
    """The public functions no test file names. A test names a function when its code holds the function's qualified
    name, or the bare name in a file that opens the function's module. When the module's last name is shared by
    another module of the library (Dto, Print), one more part of the module path is required, so Dose.Dto.fromDto is
    not named by Order.Dto.fromDto, but a file that opens Order and writes Dto.fromDto names it. A module alias in the
    test file (module P = A.B.Patient) is expanded before the match."""
    paths = collections.defaultdict(set)
    for full, _ in public_fns:
        mod = full.split(".")[:-1]
        paths[mod[-1] if mod else ""].add(".".join(mod))
    out = []
    for full, _ in public_fns:
        parts = full.split(".")
        name, mod = parts[-1], parts[:-1]
        k = 2 if len(paths[mod[-1] if mod else ""]) > 1 and len(mod) > 1 else 1
        qualifier = ".".join(mod[-k:])
        # with a shared last name, Dto.fromDto names Order.Dto.fromDto in a file that opens Order
        named = any(
            f"{qualifier}.{name}" in t["chains"]
            or (name in t["words"] and qualifier in t["opens"])
            or (k == 2 and f"{mod[-1]}.{name}" in t["chains"] and mod[-2] in t["opens"])
            for t in tests
        )
        if not named:
            out.append(full)
    return out


# projects and module resolution


def projects(sha, files):
    """Every project under src/ at one commit: its directory, its compile items in order, and the projects it
    references."""
    out = {}
    paths = [f for f in files if f.startswith("src/") and f.endswith(".fsproj") and f.count("/") == 2]
    for p, xml in zip(paths, blobs(sha, paths)):
        d = os.path.dirname(p)
        name = os.path.basename(p)[: -len(".fsproj")]
        compile_items = [
            os.path.normpath(os.path.join(d, x.replace("\\", "/")))
            for x in re.findall(r'Compile\s+Include="([^"]+)"', xml)
        ]
        refs = [
            os.path.basename(x.replace("\\", "/"))[: -len(".fsproj")]
            for x in re.findall(r'ProjectReference\s+Include="([^"]+)"', xml)
        ]
        out[name] = {"dir": d, "compile": compile_items, "refs": refs}
    return out


def closure(projs, name):
    """The projects a project references, directly or through another."""
    seen, todo = set(), [name]
    while todo:
        for r in projs.get(todo.pop(), {}).get("refs", []):
            if r in projs and r not in seen:
                seen.add(r)
                todo.append(r)
    return seen


def resolve(scans, projs, restrict=True):
    """The module-level dependencies between shipped files, from the text: a file depends on another when it opens a
    module that file declares, names a module or type of it with a qualified name whose last part the module declares,
    or uses unqualified a capitalised name of an automatically opened module or of a namespace-level type that is in
    scope. With restrict, only files the compiler lets it see count: an earlier file of its own project, or a file of
    a project it references. Without, every match counts, which shows how many matches the compiler would rule out.
    Returns the edges as a set of (from file, to file) and, without restrict, the number of matches that point where
    the compiler cannot."""
    owner = {f: name for name, p in projs.items() for f in p["compile"]}
    order = {f: k for p in projs.values() for k, f in enumerate(p["compile"])}
    modules = collections.defaultdict(list)  # full name of a module or type to the files that declare it
    names = {}  # (file, full module name) to the names the module declares
    autos = collections.defaultdict(list)  # namespace to its automatically opened modules and its own names
    auto_modules = collections.defaultdict(set)  # namespace or module to its automatically opened modules
    for path, s in scans.items():
        top = s["top"]
        if top["name"]:
            for t in top["types"]:
                modules[f"{top['name']}.{t}"].append(path)
            # a namespace brings its own types and their union cases into scope, not its modules' names
            autos[top["name"]].append((path, {x for x in set(top["names"]) - set(top["mods"]) if x[:1].isupper()}))
        for m in s["modules"]:
            if m["private"]:
                continue
            modules[m["name"]].append(path)
            names[(path, m["name"])] = set(m["names"])
            parent = m["name"].rsplit(".", 1)[0] if "." in m["name"] else ""
            if m["auto"]:
                # everything an automatically opened module declares is usable unqualified, functions included
                autos[parent].append((path, set(m["names"]) - set(m["mods"])))
                auto_modules[parent].add(m["name"])
            for t in m["types"]:
                modules[f"{m['name']}.{t}"].append(path)
    edges, impossible = set(), 0

    def visible(a, b):
        pa, pb = owner.get(a), owner.get(b)
        if pa is None or pb is None:
            return False
        if pa == pb:
            return order[b] < order[a]
        return pb in closure(projs, pa)

    for path, s in scans.items():
        prefixes = {""}
        for m in [s["top"]] + s["modules"]:
            parts = m["name"].split(".") if m["name"] else []
            prefixes |= {".".join(parts[:k]) for k in range(1, len(parts) + 1)}
        opened = []
        for target, at in s["opens"]:
            for p in sorted(prefixes | {at}, key=len, reverse=True):
                full = f"{p}.{target}" if p else target
                if full in modules or full in autos:
                    opened.append(full)
                    break
        scope = prefixes | set(opened)
        scope |= {a for ns in list(scope) for a in auto_modules.get(ns, ())}
        hits = set()
        for full in opened:
            hits |= {(f, None) for f in modules.get(full, [])}
        for rhs in s["aliases"].values():
            for p in sorted(scope, key=len, reverse=True):
                full = f"{p}.{rhs}" if p else rhs
                if full in modules:
                    hits |= {(f, None) for f in modules[full]}
                    break
        for q, _ in s["qualified"].items():
            parts = q.split(".")
            if parts[0] in s["aliases"]:
                parts = s["aliases"][parts[0]].split(".") + parts[1:]
            done = False
            for p in sorted(scope, key=len, reverse=True):
                for k in range(len(parts) - 1, 0, -1):
                    full = ".".join(([p] if p else []) + parts[:k])
                    if full in modules:
                        member = parts[k]
                        for f in modules[full]:
                            # a module counts only when it declares the name after it; a type, whatever follows
                            if (f, full) not in names or member in names[(f, full)]:
                                hits.add((f, None))
                                done = True
                        if done:
                            break
                if done:
                    break
        for ns in scope:
            for f, ns_names in autos.get(ns, []):
                if ns_names & s["words"]:
                    hits.add((f, None))
        for f, _ in hits:
            if f == path:
                continue
            if visible(path, f):
                edges.add((path, f))
            elif not restrict:
                edges.add((path, f))
                impossible += 1
    return edges, impossible


# the dependency rule's recorded violations


def ring_allowances(sha, files):
    """The violations the dependency rule check lists as allowed at one commit, per file, read from the check's own
    inventory in scripts/CheckDependencyRule.fsx and scripts/DependencyRule.fsx: the outward project references, the
    files and tokens allowed in the core, the core files allowed to name a setting, and the server files allowed to
    name the contract. None when the check does not exist at that commit. The check fails when an entry no longer
    matches, so on a commit whose build passed, the count is the number of violations."""
    paths = [p for p in ("scripts/CheckDependencyRule.fsx", "scripts/DependencyRule.fsx") if p in files]
    if not paths:
        return None
    text = "\n".join(blobs(sha, paths))
    out = collections.Counter()
    for m in re.finditer(r'allow(?:File|Token)\s+"(src/[^"]+)"', text):
        out[m.group(1)] += 1
    for m in re.finditer(r'^\s*"(src/[^"]+\.fs)"\s*,', text, re.M):
        out[m.group(1)] += 1
    block = re.search(r"let allowedReferences\s*=\s*\[(.*?)\n\s*\]", text, re.S)
    for m in re.finditer(r'\(\s*"([^"]+)"\s*,\s*"([^"]+)"', block.group(1) if block else ""):
        out[f"project:{m.group(1)}->{m.group(2)}"] += 1
    return dict(out)


# third-party packages


def paket(lock, deps):
    """The packages paket.lock pins, per group, with whether paket.dependencies names them (direct) or they come in
    through another package (transitive)."""
    direct = collections.defaultdict(set)
    group = "Main"
    for line in deps.splitlines():
        s = line.strip()
        if s.lower().startswith("group "):
            group = s.split()[1]
        m = re.match(r"nuget\s+([\w.\-]+)", s)
        if m:
            direct[group].add(m.group(1).lower())
    out, group, source = [], "Main", ""
    for line in lock.splitlines():
        if line.startswith("GROUP "):
            group = line.split()[1]
        elif re.match(r"^[A-Z]+$", line.strip()) and not line.startswith(" "):
            source = line.strip()
        else:
            m = re.match(r"^    ([^\s(]+) \(([^)]+)\)", line)
            if m and not line.startswith("     "):
                out.append(
                    {
                        "source": source.lower(),
                        "group": group,
                        "name": m.group(1),
                        "version": m.group(2),
                        "direct": m.group(1).lower() in direct[group],
                    }
                )
    return out


def npm(lock_text):
    """The packages package-lock.json pins, with whether the project's own package.json lists them (direct), and
    whether only as a development dependency. A lock file that is not valid JSON raises ValueError."""
    lock = json.loads(lock_text)
    root = lock.get("packages", {}).get("", {})
    deps, dev = set(root.get("dependencies", {})), set(root.get("devDependencies", {}))
    out = []
    for key, p in lock.get("packages", {}).items():
        if not key:
            continue
        name = key.split("node_modules/")[-1]
        out.append(
            {
                "source": "npm",
                "group": "dev" if p.get("dev") else "runtime",
                "name": name,
                "version": p.get("version", ""),
                "direct": name in deps or name in dev,
            }
        )
    return out


def soup(sha, files):
    """The third-party packages pinned at one commit, and the script references to a NuGet package with no version or
    a floating one, which a later restore can resolve to a different package."""
    out = []
    if "paket.lock" in files and "paket.dependencies" in files:
        lock, deps = blobs(sha, ["paket.lock", "paket.dependencies"])
        out += paket(lock, deps)
    for p in [f for f in files if f.endswith("package-lock.json") and "node_modules" not in f]:
        try:
            out += [dict(x, lock=p) for x in npm(blobs(sha, [p])[0])]
        except ValueError as e:
            # the snapshot is cached, so this prints once, when the snapshot is worked out
            print(f"warning: {p} at {sha[:10]} is not valid JSON ({e}); its packages are not counted", file=sys.stderr)
    scripts = [f for f in files if f.endswith(".fsx")]
    refs = collections.Counter()
    unpinned = []
    for p, t in zip(scripts, blobs(sha, scripts)):
        for i, line in enumerate(t.splitlines()):
            if line.lstrip().startswith("//"):
                continue
            for m in NUGET_REF.finditer(line):
                version = (m.group(2) or "").strip()
                refs["all"] += 1
                if not version or "*" in version:
                    unpinned.append({"file": p, "line": i + 1, "package": m.group(1), "version": version})
    return {"packages": out, "script_refs": refs["all"], "unpinned": unpinned}


# one snapshot


def snapshot(sha):
    """The units at one commit: per library and per module."""
    files = git("ls-tree", "-r", "--name-only", sha).splitlines()
    fileset = set(files)
    projs = projects(sha, files)
    src = [f for f in files if is_shipped(f) and f.endswith((".fs", ".fsi"))]
    texts = dict(zip(src, blobs(sha, src)))
    scans = {f: scan(f, t) for f, t in texts.items() if f.endswith(".fs")}
    edges, _ = resolve(scans, projs)
    fan_out, fan_in = collections.Counter(a for a, _ in edges), collections.Counter(b for _, b in edges)
    lib_of = {f: name for name, p in projs.items() for f in p["compile"]}
    for f in scans:
        lib_of.setdefault(f, "/".join(f.split("/")[:2]).split("/")[-1])
    allow = ring_allowances(sha, fileset)
    tests = [f for f in files if is_test(f)]
    test_texts = dict(zip(tests, blobs(sha, tests)))
    test_lib = {}
    for f in tests:
        d = f.split("/")[1]
        test_lib[f] = d[: -len(".Tests")] if d.endswith(".Tests") else d
    by_short = collections.defaultdict(list)
    for f, lib in test_lib.items():
        by_short[short(lib).lower()].append(f)

    modules = {}
    for f, s in scans.items():
        fsi = f[:-3] + ".fsi" in fileset
        cross_out = {b for a, b in edges if a == f and lib_of.get(b) != lib_of.get(f)}
        modules[f] = dict(
            library=lib_of[f],
            fsi=fsi,
            decls=dict(s["decls"]),
            documented=dict(s["documented"]),
            modules=sum(not m["private"] for m in s["modules"]),
            types=s["decls"]["type"],
            fan_out=fan_out[f],
            fan_in=fan_in[f],
            fan_out_cross=len(cross_out),
            allowances=(allow or {}).get(f, 0),
            **complexity(s["functions"]),
        )
    libs = {}
    ref_in = collections.Counter(r for p in projs.values() for r in p["refs"] if r in projs)
    for name, p in projs.items():
        fs = [f for f in p["compile"] if f in scans]
        decls, docs = collections.Counter(), collections.Counter()
        for f in fs:
            decls.update(scans[f]["decls"])
            docs.update(scans[f]["documented"])
        fns = [x for f in fs for x in scans[f]["functions"]]
        tfiles = by_short.get(short(name).lower(), [])
        ttext = [test_texts[t] for t in tfiles]
        # the public functions of the library that no test file of its test project names: a qualified name
        # (Module.function), or the bare name in a test file that also names the module
        public_fns = [(x[1], f) for f in fs for x in scans[f]["public"] if x[0] == "function"]
        unnamed = untested(public_fns, [test_index(t) for t in ttext])
        lib_allow = (
            sum(n for k, n in allow.items() if k.startswith(p["dir"] + "/") or k.startswith(f"project:{name}->"))
            if allow is not None
            else None
        )
        mod_edges = {(a, b) for a, b in edges if lib_of.get(a) == name}
        libs[name] = dict(
            short=short(name),
            files=len(fs),
            fsi=sum(modules[f]["fsi"] for f in fs),
            has_fsi=any(modules[f]["fsi"] for f in fs),
            decls=dict(decls),
            documented=dict(docs),
            modules=sum(modules[f]["modules"] for f in fs),
            types=decls["type"],
            refs=sorted(r for r in p["refs"] if r in projs),
            fan_out=len([r for r in p["refs"] if r in projs]),
            fan_in=ref_in[name],
            allowances=lib_allow,
            module_edges=len(mod_edges),
            module_edges_cross=sum(lib_of.get(b) != name for _, b in mod_edges),
            test_files=len(tfiles),
            test_lines=sum(sum(1 for line in t.splitlines() if line.strip()) for t in ttext),
            tests=sum(len(TEST_DEF.findall(code(line))) for t in ttext for line in t.splitlines()),
            public_functions=len(public_fns),
            unnamed_functions=len(unnamed),
            **complexity(fns),
        )
    trace_lines = sum(bool(TRACE_ID.search(line)) for t in test_texts.values() for line in t.splitlines())
    return {
        "libraries": libs,
        "modules": modules,
        "allowances_total": sum(allow.values()) if allow is not None else None,
        "trace_id_test_lines": trace_lines,
        "soup": soup(sha, files),
    }


def snapshots(shas):
    """The units at each commit. A commit never changes, so each is read once and cached; the module rows are kept for
    every snapshot, so the module-level figures can be traced back."""
    name = f"units_v{UNITS_VERSION}.json"
    # the third-party package list changes only with the lock files, so the cache keeps each distinct list once and
    # the snapshots point at it by the hash of its text
    stored = load(name, {"soups": {}, "snapshots": {}})
    soups, cache = stored["soups"], stored["snapshots"]
    todo = [s for s in dict.fromkeys(shas) if s not in cache]
    for s in todo:
        snap = snapshot(s)
        text = json.dumps(snap["soup"], sort_keys=True, separators=(",", ":"))
        key = hashlib.sha1(text.encode()).hexdigest()
        soups.setdefault(key, snap["soup"])
        cache[s] = dict(snap, soup=key)
    if todo:
        save(name, stored)
    print(f"units: {len(todo)} new, {len(cache)} cached", file=sys.stderr)
    return {s: dict(cache[s], soup=soups[cache[s]["soup"]]) for s in shas}


def trace_commits(ref):
    """Commit messages on ref that carry an identifier a requirement or a risk control would have, by commit: the
    whole message is read, not only the subject."""
    out = {}
    for chunk in git("log", ref, "--format=%H%x1f%B%x1e").split("\x1e"):
        if "\x1f" in chunk:
            h, body = chunk.strip().split("\x1f", 1)
            ids = sorted(set(TRACE_ID.findall(body)))
            if ids:
                out[h] = ids
    return out
