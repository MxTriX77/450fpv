"""Hold a suite by the names of its tests, never by their count (r0-safety-net 1.1, TST-01, TST-06).

A suite's baseline is a roster (every name that ran) and a red list (the names that fail).
`compare` reads one run against them and prints, by name, what is

  new    failing, and not in the red list;
  fixed  in the red list, and passing;
  gone   in the roster or the red list, and not run: renamed, deleted, filtered out or skipped;
  added  run, and not in the roster.

It exits 1 on any new, fixed or gone name. An added name alone is reported and exits 0; one that
fails is also new. It exits 2, "not comparable", on a result it cannot read or that holds no name.

`freeze` writes the roster and the red list from one or more runs of a suite. A name that fails in
some runs and passes in others is unstable: freeze prints its results, and writes it to the red list
as "~ <name>", where either result is accepted. A name that runs in some runs only does not
reproduce: freeze lists it, writes nothing and exits 1, as it does when a name fails and no red
list is given.

Formats (--format):
  trx    `dotnet test --logger trx`: a name is TestMethod's className + "." + UnitTest's name
  nunit  Unity's test results (NUnit 3 XML): a name is a test-case's fullname
  junit  `pytest --junitxml`: a name is a testcase's classname + "." + its name
  smoke  the player's -smoketest log: each "[Smoke] ok   <check>" or "[Smoke] FAIL <check>" line,
         and the verdict line, its numbers masked as "<n>"
  shots  the smoke test's -smokeshots folder: the name of each .png in it, its numbers masked as "<n>"

A name list is UTF-8, one name a line, and lines starting with "#" are comments. A name that a run
gives more than once is counted by occurrence: " [2]", " [3]" and so on, in the run's order.

  python tools/nets/names.py freeze --format trx --roster <file> --red <file> <run> [<run> ...]
  python tools/nets/names.py compare --format trx --roster <file> --red <file> <run>
"""
import argparse
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

PASS, FAIL, SKIP = "pass", "fail", "skip"
UNSTABLE = "~ "
NUMBER = re.compile(r"[-+]?\d+(?:[.,]\d+)*(?:[eE][-+]?\d+)?")
SMOKE_CHECK = re.compile(r"\[Smoke\] (ok|FAIL) +(.*)")
SMOKE_VERDICT = re.compile(r"\[Smoke\] (PASS|FAIL): (\d+ checks failed.*)")


class NotComparable(Exception):
    """A result that cannot be read as the format says."""


def mask(text):
    return NUMBER.sub("<n>", text).strip()


def local(tag):
    return tag.rsplit("}", 1)[-1]


def xml_root(path):
    try:
        return ET.parse(path).getroot()
    except (OSError, ET.ParseError) as e:
        raise NotComparable(f"{path.name}: {e}") from None


def read_trx(path):
    root = xml_root(path)
    tests = {}
    for unit in (e for e in root.iter() if local(e.tag) == "UnitTest"):
        method = next((c for c in unit if local(c.tag) == "TestMethod"), None)
        cls = method.get("className", "") if method is not None else ""
        tests[unit.get("id")] = f"{cls}.{unit.get('name')}" if cls else unit.get("name")
    for result in (e for e in root.iter() if local(e.tag) == "UnitTestResult"):
        outcome = result.get("outcome")
        yield (tests.get(result.get("testId")) or result.get("testName", ""),
               PASS if outcome == "Passed" else SKIP if outcome == "NotExecuted" else FAIL)


def read_nunit(path):
    for case in xml_root(path).iter("test-case"):
        result = case.get("result")
        yield case.get("fullname", ""), PASS if result == "Passed" else SKIP if result == "Skipped" else FAIL


def read_junit(path):
    for case in xml_root(path).iter("testcase"):
        cls, name = case.get("classname", ""), case.get("name", "")
        kids = {child.tag for child in case}
        yield (f"{cls}.{name}" if cls else name,
               FAIL if kids & {"failure", "error"} else SKIP if "skipped" in kids else PASS)


def read_smoke(path):
    try:
        text = path.read_text(encoding="utf-8", errors="replace")
    except OSError as e:
        raise NotComparable(f"{path.name}: {e}") from None
    for line in text.splitlines():
        if m := SMOKE_CHECK.search(line):
            yield mask(m.group(2)), PASS if m.group(1) == "ok" else FAIL
        elif m := SMOKE_VERDICT.search(line):
            yield "verdict: " + mask(m.group(2)), PASS if m.group(1) == "PASS" else FAIL


def read_shots(path):
    if not path.is_dir():
        raise NotComparable(f"{path.name}: not a folder")
    for png in sorted(path.glob("*.png")):
        yield mask(png.stem), PASS


READERS = {"trx": read_trx, "nunit": read_nunit, "junit": read_junit, "smoke": read_smoke, "shots": read_shots}


def read_run(fmt, path):
    """{name: outcome} of one result, in the result's order."""
    run, seen = {}, {}
    for name, outcome in READERS[fmt](Path(path)):
        name = name.strip()
        seen[name] = seen.get(name, 0) + 1
        run[f"{name} [{seen[name]}]" if seen[name] > 1 else name] = outcome
    if not run:
        raise NotComparable(f"{Path(path).name}: no name read as {fmt}")
    return run


def read_list(path):
    """The names of a list file, and those of them marked unstable."""
    try:
        lines = Path(path).read_text(encoding="utf-8-sig").splitlines()
    except OSError as e:
        raise NotComparable(f"{Path(path).name}: {e}") from None
    names, unstable = set(), set()
    for line in (raw.strip() for raw in lines):
        if not line or line.startswith("#"):
            continue
        if line.startswith(UNSTABLE):
            line = line[len(UNSTABLE):].strip()
            unstable.add(line)
        names.add(line)
    return names, unstable


def ran(run):
    return {n for n, o in run.items() if o != SKIP}


def failed(run):
    return {n for n, o in run.items() if o == FAIL}


def counts(run):
    r, f = ran(run), failed(run)
    return f"ran {len(r)}: passed {len(r - f)}, failed {len(f)}; skipped {len(run) - len(r)}"


def differences(run, roster, red, unstable):
    """The run's names that are new, fixed, gone and added against the roster and the red list."""
    r, f = ran(run), failed(run)
    return {"new": sorted(f - red), "fixed": sorted((red - unstable) & (r - f)),
            "gone": sorted((roster | red) - r), "added": sorted(r - roster)}


TITLES = {"new": "failing, not in the red list", "fixed": "in the red list, passing",
          "gone": "in the baseline, not run", "added": "run, not in the roster"}


def compare(args):
    run = read_run(args.format, args.run)
    roster, _ = read_list(args.roster)
    red, unstable = read_list(args.red) if args.red else (set(), set())
    diff = differences(run, roster, red, unstable)
    for kind, names in diff.items():
        print(f"{kind} {len(names)}: {TITLES[kind]}")
        for n in names:
            print(f"  {n}" + (" (skipped)" if run.get(n) == SKIP else ""))
    print(counts(run))
    moved = {k: len(diff[k]) for k in ("new", "fixed", "gone")}
    if not any(moved.values()):
        print("the same names" + (f", {len(diff['added'])} added" if diff["added"] else ""))
        return 0
    print("different names: " + ", ".join(f"{k} {v}" for k, v in moved.items()))
    return 1


def freeze(args):
    runs = [read_run(args.format, p) for p in args.runs]
    every = set.intersection(*(ran(r) for r in runs))
    some = set.union(*(ran(r) for r in runs)) - every
    red = set.intersection(*(failed(r) for r in runs))
    unstable = set.union(*(failed(r) for r in runs)) - red - some
    for i, run in enumerate(runs, 1):
        print(f"run {i}: {counts(run)}")
    for n in sorted(unstable):
        print(f"unstable: {n}: " + ", ".join(r[n] for r in runs))
    if some:
        print(f"not frozen: {len(some)} names ran in some runs only")
        for n in sorted(some):
            print(f"  {n}: " + ", ".join(r.get(n, "absent") for r in runs))
        return 1
    if (red or unstable) and not args.red:
        print(f"not frozen: {len(red) + len(unstable)} names fail and no --red is given")
        return 1
    source = f"from {len(runs)} run{'s' if len(runs) > 1 else ''} ({args.format})"
    write(args.roster, [f"# The roster, frozen by tools/nets/names.py {source}: {len(every)} names."], sorted(every))
    if args.red:
        write(args.red, [f"# The red names, frozen by tools/nets/names.py {source}: "
                         f"{len(red)} fail in every run, {len(unstable)} unstable.",
                         '# One name a line; "~ " marks an unstable name, which may pass or fail. '
                         "Lines starting with # are comments."],
              sorted(red) + [UNSTABLE + n for n in sorted(unstable)])
    print(f"frozen: {len(every)} names, {len(red)} red, {len(unstable)} unstable")
    return 0


def write(path, header, names):
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    Path(path).write_text("\n".join(header + names) + "\n", encoding="utf-8", newline="\n")


def main(argv=None):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(errors="backslashreplace")
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    sub = parser.add_subparsers(dest="command", required=True)
    frz = sub.add_parser("freeze", help="write a suite's roster and red list from its runs")
    frz.add_argument("runs", nargs="+")
    cmp = sub.add_parser("compare", help="compare one run with a roster and a red list")
    cmp.add_argument("run")
    for p in (frz, cmp):
        p.add_argument("--format", required=True, choices=sorted(READERS))
        p.add_argument("--roster", required=True)
        p.add_argument("--red")
    args = parser.parse_args(argv)
    try:
        return freeze(args) if args.command == "freeze" else compare(args)
    except NotComparable as e:
        print(f"not comparable: {e}")
        return 2


if __name__ == "__main__":
    sys.exit(main())
