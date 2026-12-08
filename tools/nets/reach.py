"""Measure what the pinned set executes in the sim core (r0-safety-net 2.1; design, decisions 4 and 5; TST-06).

The pinned set is every fixture of the sim suite that asserts a pinned hash. reach.py finds those fixtures in the
suite's sources, runs them under the test SDK's own coverage collector

  dotnet test tools/simtests -c Release --filter <the fixtures> --collect "Code Coverage;Format=cobertura"

and reads which lines of the core (unity/Packages/com.fpv450.sim/Runtime/**) ran. The lines are the collector's:
a line with no code (a comment, a brace, an attribute, a declaration) is not counted, and a line counts as run
when any of its code ran, so the untaken half of a one-line `if (c) return x;` is not seen.

A fixture asserts a pinned hash when its class holds a 64-bit hex literal (16 digits), outside comments and
strings, that is not a hashing constant (FNV-1a's offset basis, the golden ratio's increment, SplitMix64's two
mixers), or names such a literal through the class that declares it (GoldenFlights.PoweredHash). The whole
fixture runs, so a line run only by one of its tests that pins nothing counts as run.

  python tools/nets/reach.py --list
      the pinned fixtures and the first pin of each; nothing runs
  python tools/nets/reach.py [--out <folder>]
      measure this checkout: for each file of the core the share of its lines executed, and for the refactor
      plan's hub files and each file inside an r2-* unit's fence, every method with the lines no pinned test runs
  python tools/nets/reach.py --diff <base>..<head> [--out <folder>]
  python tools/nets/reach.py --diff <base> [--out <folder>]
      measure both sides, each with its own pinned set: the base in a scratch worktree, and the head in another,
      or this checkout's working tree for --diff <base> (untracked files are not in the diff; <base>.. is
      <base>..HEAD, as git reads it). It fails on a changed line of the core that its side's pinned set does not
      execute: a removed or changed line at the base, an added or changed line at the head. It names the file,
      the method and the line.

--out keeps the report (reach.txt), the executed lines by file (executed.txt: two runs of one commit give the
same file), the collector's file and the test run's log; with --diff, one folder a side.

Exit codes: 0 measured, or every changed line executed on its side; 1 a changed line not executed; 2 not
comparable (a revision, the build or the collector failed, or the filter ran no test).
"""
import argparse
import fnmatch
import re
import shutil
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CORE = "unity/Packages/com.fpv450.sim/Runtime/"
TESTS = "unity/Packages/com.fpv450.sim/Tests/"
SIMTESTS = "tools/simtests"
FENCES = "openspec/changes/r2-*/tasks.md"

# The refactor plan's hub files in the core (its section 1.2, "Hub files"; the plan is local, so they are named
# here). "Stems and strikes" are the three files its 1.04, 2.05 and 2.13 hold.
HUBS = ("Log/LogHeader.cs", "Log/LogFormat.cs", "Flight/FlightCore.cs", "Tether/FiberLine.cs",
        "Tether/FiberContacts.cs", "Wind/WindBatch.cs", "Wind/WindField.cs", "Contact/ContactModel*.cs",
        "Contact/PartStems.cs", "Contact/PropStems.cs", "Contact/PropStrikes.cs")

# 64-bit constants of the hash and seed algorithms the tests use: they pin nothing.
NOT_PINS = {
    "CBF29CE484222325": "FNV-1a's offset basis",
    "9E3779B97F4A7C15": "the golden ratio's increment",
    "BF58476D1CE4E5B9": "SplitMix64's first mixer",
    "94D049BB133111EB": "SplitMix64's second mixer",
}

HEX = re.compile(r"\b0[xX]([0-9A-Fa-f]{16})(?:[uU][lL]?|[lL][uU]?)?\b")
DECLARED = re.compile(r"(\w+)\s*=\s*(?:unchecked\s*\(\s*\(\s*\w+\s*\)\s*)?$")
TOKENS = re.compile(r"\bnamespace\s+([\w.]+)|\bclass\s+(\w+)|\[\s*(?:Test|TestCase|TestCaseSource|Theory)\b|[{}]")
QUALIFIED = re.compile(r"\b(\w+)\s*\.\s*(\w+)\b")
SUMMARY = re.compile(r"Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+),\s*Total:\s*(\d+)")
HUNK = re.compile(r"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@")
TASK = re.compile(r"^- \[[ xX]\] (\d+\.\d+)")
SPAN = re.compile(r"`([^`]+)`")


class NotComparable(Exception):
    """A measurement that could not be made."""


# ---- the pinned set, from the suite's sources ----

def string_starts(text, i):
    return text[i] == '"' or text[i:i + 2] in ('@"', '$"') or text[i:i + 3] in ('@$"', '$@"')


def string_end(text, i):
    """The index after the string literal that starts at i, its interpolation holes and their strings included."""
    q = text.index('"', i)
    verbatim, interpolated, j = "@" in text[i:q], "$" in text[i:q], q + 1
    while j < len(text):
        if verbatim and text[j:j + 2] == '""' or interpolated and text[j:j + 2] in ("{{", "}}"):
            j += 2
        elif not verbatim and text[j] == "\\":
            j += 2
        elif interpolated and text[j] == "{":
            j = hole_end(text, j + 1)
        elif text[j] == '"':
            return j + 1
        else:
            j += 1
    return j


def hole_end(text, j):
    """The index after the } that closes an interpolation hole whose code starts at j."""
    depth = 0
    while j < len(text):
        c = text[j]
        if string_starts(text, j):
            j = string_end(text, j)
            continue
        if c == "'":
            j = char_end(text, j)
            continue
        if c == "}" and depth == 0:
            return j + 1
        depth += 1 if c in "({[" else -1 if c in ")}]" else 0
        j += 1
    return j


def char_end(text, i):
    j = i + 1
    while j < len(text) and text[j] != "'":
        j += 2 if text[j] == "\\" else 1
    return j + 1


def blank(text):
    """C# source with its comments, strings and characters blanked, every offset and line kept."""
    out, i, n = [], 0, len(text)
    while i < n:
        two = text[i:i + 2]
        if two == "//":
            j = text.find("\n", i)
            j = n if j < 0 else j
        elif two == "/*":
            j = text.find("*/", i + 2)
            j = n if j < 0 else j + 2
        elif string_starts(text, i):
            j = string_end(text, i)
        elif text[i] == "'":
            j = char_end(text, i)
        else:
            out.append(text[i])
            i += 1
            continue
        out.append("".join(c if c == "\n" else " " for c in text[i:j]))
        i = j
    return "".join(out)


def scan(name, text):
    """One source file: its classes as (full name, start, end, has tests), its pins, its declared pins."""
    code = blank(text)
    classes, stack, depth, pending, namespace = [], [], 0, None, ""
    for m in TOKENS.finditer(code):
        tok = m.group(0)
        if m.group(1):
            namespace = m.group(1)
        elif m.group(2):
            pending = m.group(2)
        elif tok == "{":
            depth += 1
            if pending:
                outer = stack[-1]["name"] + "+" if stack else (namespace + "." if namespace else "")
                stack.append({"name": outer + pending, "simple": pending, "depth": depth, "start": m.start(),
                              "tests": False})
                pending = None
        elif tok == "}":
            if stack and stack[-1]["depth"] == depth:
                c = stack.pop()
                classes.append((c["name"], c["simple"], c["start"], m.end(), c["tests"]))
            depth -= 1
        elif stack:
            stack[-1]["tests"] = True
    if depth or stack:
        raise NotComparable(f"{name}: its braces do not balance once its comments and strings are blanked")
    pins, declared = [], {}
    for m in HEX.finditer(code):
        value = m.group(1).upper()
        if value in NOT_PINS:
            continue
        line = code.count("\n", 0, m.start()) + 1
        pins.append((m.start(), f"0x{value} at {name}:{line}"))
        d = DECLARED.search(code[max(0, m.start() - 120):m.start()])
        owner = innermost(classes, m.start())
        if d and owner:
            declared[(owner[1], d.group(1))] = f"0x{value} ({owner[1]}.{d.group(1)}) at {name}:{line}"
    return code, classes, pins, declared


def innermost(classes, offset):
    inside = [c for c in classes if c[2] <= offset < c[3]]
    return max(inside, key=lambda c: c[2]) if inside else None


def pinned_fixtures(tests_dir):
    """{fixture's full name: (its file, the evidence of its pins)}, from every .cs file of the suite."""
    files = {p: p.read_text(encoding="utf-8-sig") for p in sorted(Path(tests_dir).rglob("*.cs"))}
    scanned = {p: scan(p.name, t) for p, t in files.items()}
    declared = {}
    for _, _, _, d in scanned.values():
        declared.update(d)
    fixtures = {}
    for p, (code, classes, pins, _) in scanned.items():
        for full, simple, start, end, has_tests in classes:
            if not has_tests:
                continue
            why = [w for o, w in pins if start <= o < end]
            for m in QUALIFIED.finditer(code, start, end):
                key = (m.group(1), m.group(2))
                if key in declared and key[0] != simple:
                    line = code.count("\n", 0, m.start()) + 1
                    why.append(f"{declared[key].split(' at ')[0]} at {p.name}:{line}")
            if why:
                fixtures[full] = (p.name, why)
    return dict(sorted(fixtures.items()))


def test_filter(fixtures):
    return "|".join(f"FullyQualifiedName~{name}." for name in fixtures)


# ---- the collector's file ----

def core_path(filename):
    """A cobertura class's file as a path under the core (Contact/ContactModel.cs), or None outside it."""
    norm = (filename or "").replace("\\", "/")
    at = norm.lower().find(CORE.lower())
    return norm[at + len(CORE):] if at >= 0 else None


def method_name(type_name, method, path):
    """The source method a cobertura method belongs to: lambdas, local functions and iterators by their host."""
    parts = type_name.split(".")
    if parts[:2] == ["Fpv450", "Sim"]:
        parts = parts[2:]
        if len(parts) > 1 and parts[0] == path.split("/")[0]:
            parts = parts[1:]
    names = []
    for part in parts:
        host = re.match(r"<(\w+)>d__\d+", part)
        if host:
            method = host.group(1)
        elif not part.startswith("<"):
            names.append(part)
    host = re.match(r"<([\w.]+)>[bg]__", method)
    if host:
        method = host.group(1)
    return ".".join(names + [method])


def read_cobertura(path):
    """{core path: {line: [executed, method]}} for every line the collector lists in a file of the core."""
    try:
        root = ET.parse(path).getroot()
    except (OSError, ET.ParseError) as e:
        raise NotComparable(f"the collector's file: {e}") from None
    lines = {}
    for cls in root.iter("class"):
        rel = core_path(cls.get("filename"))
        if rel is None:
            continue
        for m in cls.iter("method"):
            name = method_name(cls.get("name", ""), m.get("name", ""), rel)
            for ln in m.iter("line"):
                n, hit = int(ln.get("number")), int(ln.get("hits", "0")) > 0
                was = lines.setdefault(rel, {}).setdefault(n, [False, name])
                was[0] = was[0] or hit
    return lines


def ranges(numbers):
    """Sorted line numbers as "3-7, 12"."""
    spans = []
    for n in numbers:
        if spans and n == spans[-1][1] + 1:
            spans[-1][1] = n
        else:
            spans.append([n, n])
    return ", ".join(f"{a}" if a == b else f"{a}-{b}" for a, b in spans)


def unrun_by_method(file_lines):
    """[(method, run, lines, the unrun lines as ranges over the method's own lines)], in the file's order."""
    methods = {}
    for n in sorted(file_lines):
        methods.setdefault(file_lines[n][1], []).append(n)
    out = []
    for name, numbers in methods.items():
        unrun = [n for n in numbers if not file_lines[n][0]]
        runs = [[]]
        for n in numbers:
            if file_lines[n][0]:
                runs.append([])
            else:
                runs[-1].append(n)
        spans = [f"{r[0]}" if len(r) == 1 else f"{r[0]}-{r[-1]}" for r in runs if r]
        out.append((name, len(numbers) - len(unrun), len(numbers), ", ".join(spans)))
    return out


# ---- the r2-* fences ----

def expand(pattern):
    m = re.search(r"\{([^{}]*)\}", pattern)
    if not m:
        return [pattern]
    return [x for alt in m.group(1).split(",") for x in expand(pattern[:m.start()] + alt.strip() + pattern[m.end():])]


def fences(tree, core_files):
    """({core path: [r2 units whose fence names it]}, [fence entries not crossed, and why])."""
    crossed, other = {}, []
    for tasks in sorted(Path(tree).glob(FENCES)):
        change, task = tasks.parent.name, None
        for line in tasks.read_text(encoding="utf-8").splitlines():
            t = TASK.match(line)
            if t:
                task = t.group(1)
            if "**Files:**" not in line or task is None:
                continue
            for span in SPAN.findall(line):
                span = span.strip()
                if not (span.startswith("sim/") or span.startswith(CORE)):
                    continue
                unit = f"{change} {task}"
                for pattern in expand(span.split("sim/", 1)[1] if span.startswith("sim/") else span[len(CORE):]):
                    if not pattern or pattern.endswith("/") or "**" in pattern:
                        other.append(f"{unit}: sim/{pattern} (a folder, not a file)")
                        continue
                    hit = [f for f in core_files if fnmatch.fnmatchcase(f, pattern)]
                    if not hit:
                        other.append(f"{unit}: sim/{pattern} (no file of the core today)")
                    for f in hit:
                        units = crossed.setdefault(f, [])
                        if unit not in units:
                            units.append(unit)
    return crossed, other


def is_hub(path):
    return any(fnmatch.fnmatchcase(path, h) for h in HUBS)


# ---- one measurement ----

def core_files(tree):
    base = Path(tree) / CORE
    return sorted(p.relative_to(base).as_posix() for p in base.rglob("*.cs"))


def measure(tree, out):
    """Run the tree's pinned set under the collector. Returns its fixtures, lines, summary and run time."""
    tree, out = Path(tree), Path(out)
    fixtures = pinned_fixtures(tree / TESTS)
    if not fixtures:
        raise NotComparable(f"no fixture asserts a pinned hash in {TESTS}")
    results = out / "results"
    shutil.rmtree(results, ignore_errors=True)
    results.mkdir(parents=True)
    cmd = ["dotnet", "test", str(tree / SIMTESTS), "-c", "Release", "--filter", test_filter(fixtures),
           "--collect", "Code Coverage;Format=cobertura", "--results-directory", str(results)]
    start = time.monotonic()
    run = subprocess.run(cmd, cwd=tree, capture_output=True, text=True, errors="replace")
    seconds = time.monotonic() - start
    (out / "dotnet-test.log").write_text(run.stdout + run.stderr, encoding="utf-8")
    files = sorted(results.rglob("*.cobertura.xml"))
    summary = SUMMARY.findall(run.stdout)
    if not files or not summary:
        raise NotComparable(f"dotnet test exited {run.returncode} with no coverage (its log: {out / 'dotnet-test.log'})")
    failed, passed, skipped, total = (sum(int(s[i]) for s in summary) for i in range(4))
    if total == 0:
        raise NotComparable("the filter ran no test")
    cobertura = out / "coverage.cobertura.xml"
    shutil.move(str(files[-1]), cobertura)  # its own name holds the user's and the machine's: renamed
    shutil.rmtree(results, ignore_errors=True)
    return {"fixtures": fixtures, "lines": read_cobertura(cobertura), "seconds": seconds,
            "tests": f"{passed} passed, {failed} failed, {skipped} skipped of {total}"}


def git(tree, *args):
    run = subprocess.run(["git", *args], cwd=tree, capture_output=True, text=True, errors="replace")
    if run.returncode:
        raise NotComparable(f"git {' '.join(args)}: {run.stderr.strip()}")
    return run.stdout


def describe(tree):
    head = git(tree, "rev-parse", "--short=12", "HEAD").strip()
    dirty = git(tree, "status", "--porcelain", "--", CORE, TESTS).strip()
    return head + (" with uncommitted changes in the core or the suite" if dirty else "")


# ---- the report ----

def report(commit, m, files, crossed, other):
    lines = m["lines"]
    run = sum(v[0] for f in lines.values() for v in f.values())
    total = sum(len(f) for f in lines.values())
    out = [f"reach of the pinned set at {commit}",
           f"pinned fixtures: {len(m['fixtures'])}; tests: {m['tests']}",
           f"run time: {m['seconds']:.0f} s (the pinned set under the collector, build included)",
           f"executed lines of the core: {run} of {total} ({100 * run / max(total, 1):.1f} %)", "",
           "files: executed / lines with code"]
    for f in files:
        got = lines.get(f, {})
        r = sum(v[0] for v in got.values())
        out.append(f"  {100 * r / len(got):5.1f} %  {r:5d}/{len(got):<5d}  {f}" if got else f"      no code          {f}")
    out += ["", "hub files and files in an r2-* fence: each method with the lines no pinned test runs"]
    for f in [f for f in files if is_hub(f) or f in crossed]:
        got = lines.get(f, {})
        r = sum(v[0] for v in got.values())
        share = f"{100 * r / len(got):.1f} %" if got else "no code"
        units = {}
        for unit in crossed.get(f, []):
            change, task = unit.split(" ")
            units.setdefault(change, []).append(task)
        tags = (["hub"] if is_hub(f) else []) + ([f"{c} {', '.join(t)}" for c, t in units.items()] or ["in no r2-* fence"])
        out.append(f"{f}  {share}  [{'; '.join(tags)}]")
        methods = unrun_by_method(got)
        for name, mr, mn, spans in methods:
            if spans:
                out.append(f"  {name}  {mr}/{mn}  unrun: {spans}")
        whole = sum(1 for x in methods if not x[3])
        out.append(f"  ({whole} of {len(methods)} methods run on every line)")
    out += ["", "r2-* fence entries not crossed"] + [f"  {o}" for o in other]
    out += ["", "pinned fixtures (the first pin of each)"]
    out += [f"  {name} ({file}): {why[0]}" + (f", and {len(why) - 1} more" if len(why) > 1 else "")
            for name, (file, why) in m["fixtures"].items()]
    return "\n".join(out) + "\n"


def executed_text(files, lines):
    out = []
    for f in files:
        got = lines.get(f, {})
        out.append(f"{f}: " + (ranges([n for n in sorted(got) if got[n][0]]) or "-") if got else f"{f}: no code")
    return "\n".join(out) + "\n"


def write(out, name, text):
    if out:
        Path(out).mkdir(parents=True, exist_ok=True)
        Path(out, name).write_text(text, encoding="utf-8", newline="\n")


def measure_here(args):
    with tempfile.TemporaryDirectory(prefix="reach-") as scratch:
        out = Path(args.out) if args.out else Path(scratch)
        commit, files = describe(ROOT), core_files(ROOT)
        m = measure(ROOT, out)
        crossed, other = fences(ROOT, files)
        text = report(commit, m, files, crossed, other)
        print(text, end="")
        write(args.out, "reach.txt", text)
        write(args.out, "executed.txt", executed_text(files, m["lines"]))
    return 0


def list_fixtures(_):
    fixtures = pinned_fixtures(ROOT / TESTS)
    for name, (file, why) in fixtures.items():
        print(f"{name} ({file}): {len(why)} pins, first {why[0]}")
    print(f"{len(fixtures)} fixtures assert a pinned hash")
    print(f"filter: {test_filter(fixtures)}")
    return 0 if fixtures else 2


# ---- the diff check ----

def changed_lines(diff_text):
    """git diff -U0's text as ({base path: removed lines}, {head path: added lines}), for the core's .cs files."""
    base, head, old, new = {}, {}, None, None
    for line in diff_text.splitlines():
        if line.startswith("--- "):
            old = None if line[4:] == "/dev/null" else core_path(line[4:].removeprefix("a/"))
        elif line.startswith("+++ "):
            new = None if line[4:] == "/dev/null" else core_path(line[4:].removeprefix("b/"))
        else:
            h = HUNK.match(line)
            if not h:
                continue
            a, b = int(h.group(1)), int(h.group(2) or 1)
            c, d = int(h.group(3)), int(h.group(4) or 1)
            if old and old.endswith(".cs") and b:
                base.setdefault(old, set()).update(range(a, a + b))
            if new and new.endswith(".cs") and d:
                head.setdefault(new, set()).update(range(c, c + d))
    return base, head


def unrun(changed, lines):
    """The changed lines with code that the side's pinned set did not execute: [(file, line, method)]."""
    out, counted = [], 0
    for f in sorted(changed):
        got = lines.get(f, {})
        for n in sorted(changed[f]):
            if n in got:
                counted += 1
                if not got[n][0]:
                    out.append((f, n, got[n][1]))
    return out, counted


def source_line(tree, f, n):
    try:
        return (Path(tree) / CORE / f).read_text(encoding="utf-8-sig").splitlines()[n - 1].strip()[:100]
    except (OSError, IndexError):
        return ""


def scratch_tree(rev, where):
    git(ROOT, "worktree", "add", "--detach", str(where), rev)
    git(where, "lfs", "checkout")
    return where


def drop_tree(where):
    subprocess.run(["git", "worktree", "remove", "--force", str(where)], cwd=ROOT, capture_output=True)
    shutil.rmtree(where, ignore_errors=True)


def diff(args):
    base_rev, dots, head_rev = args.diff.partition("..")
    head_rev = head_rev or ("HEAD" if dots else "")  # as git reads <base>..
    base_sha = git(ROOT, "rev-parse", "--verify", base_rev + "^{commit}").strip()
    head_sha = git(ROOT, "rev-parse", "--verify", head_rev + "^{commit}").strip() if head_rev else None
    text = git(ROOT, "diff", "-U0", "--no-color", "--no-ext-diff", "-M", base_sha, *([head_sha] if head_sha else []),
               "--", CORE)
    removed, added = changed_lines(text)
    if not removed and not added:
        print(f"no line of the core changed between {base_sha[:12]} and {head_sha[:12] if head_sha else 'the working tree'}")
        return 0
    scratch = Path(tempfile.mkdtemp(prefix="reach-"))
    misses = []
    try:
        sides = (("base", base_sha, removed), ("head", head_sha, added))
        for side, sha, changed in sides:
            if not changed:
                print(f"{side}: no line removed or changed, not measured")
                continue
            tree = scratch_tree(sha, scratch / side) if sha else ROOT
            label = sha[:12] if sha else describe(ROOT) + " (the working tree)"
            out = Path(args.out) / side if args.out else scratch / f"{side}-out"
            m = measure(tree, out)
            miss, counted = unrun(changed, m["lines"])
            print(f"{side} {label}: {len(m['fixtures'])} pinned fixtures, tests {m['tests']}, {m['seconds']:.0f} s; "
                  f"{sum(len(v) for v in changed.values())} changed lines, {counted} with code, {len(miss)} not executed")
            misses += [(side, f, n, meth, source_line(tree, f, n)) for f, n, meth in miss]
            if args.out:
                files = core_files(tree)
                write(out, "executed.txt", executed_text(files, m["lines"]))
            if sha:
                drop_tree(scratch / side)
    finally:
        for side in ("base", "head"):
            if (scratch / side).exists():
                drop_tree(scratch / side)
        shutil.rmtree(scratch, ignore_errors=True)
    for side, f, n, meth, src in misses:
        print(f"not executed at the {side}: {f}:{n}  {meth}  | {src}")
    if misses:
        print(f"fail: {len(misses)} changed lines of the core that the pinned set does not execute on their side; "
              "record a flight that executes them on the base first (design, decision 4)")
        return 1
    print("pass: every changed line of the core with code is executed by the pinned set on its side")
    return 0


def main(argv=None):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(errors="backslashreplace")
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--list", action="store_true", help="list the pinned fixtures and run nothing")
    mode.add_argument("--diff", metavar="BASE..HEAD", help="check a branch's changed core lines on both sides")
    parser.add_argument("--out", help="a folder to keep the report, the executed lines and the collector's file in")
    args = parser.parse_args(argv)
    try:
        return list_fixtures(args) if args.list else diff(args) if args.diff else measure_here(args)
    except NotComparable as e:
        print(f"not comparable: {e}")
        return 2


if __name__ == "__main__":
    sys.exit(main())
