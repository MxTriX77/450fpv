"""Hold the committed baselines to their ledger (r0-safety-net 1.1, design decision 1, TST-02).

A baseline moves only by a ratchet, an audited re-record or an instrument change, and every moved
entry has a line in the ledger of docs/reviews/refactor-baseline.md. This check reads the baseline
files at two commits and exits 1 on

  - a moved entry that no ledger line added between the two commits covers, named;
  - an added ledger line whose kind is not "ratchet", "re-record" or "instrument", or that has no
    evidence;
  - a ratchet that does not make a budget line better: its median moved the wrong way for its
    direction, or something else of the line changed with it.

It exits 0 when every move is covered, and 2 on a range it cannot read.

  python tools/nets/ledger.py <base>..<head>

As in `git log <base>..<head>`, the base side is the merge base of the two: what the branch itself
changed, not what its base gained since.

The baseline files are everything under tools/nets/baseline/ and tools/worldbench/golden/,
tools/simtests/known-red.txt and the render pin's file. Their entries:
  - a budget file (a .json whose top level holds "lines", an object of named lines, each with a
    numeric "median" and a "direction" of "lower", "higher" or "equal"): each line, named
    "<path>: <line>", and the file's other top-level fields together, named "<path>";
  - any other file: the file, named "<path>", without its blank lines and its comment lines (those
    starting with "#"); a .json file is compared as parsed.
An entry moved if it existed at the base and changed or went. An entry that did not exist at the
base (a new file, a new budget line) is a first capture, not a move.

The ledger is every markdown table of docs/reviews/refactor-baseline.md whose header holds the
columns "Entry", "Kind" and "Evidence"; other columns are free. Only the rows added between the two
commits count. A row covers an entry when its Entry cell, backticks aside, names the entry or the
entry's file.
"""
import argparse
import json
import re
import subprocess
import sys
from collections import Counter

ROOTS = ("tools/nets/baseline/", "tools/worldbench/golden/", "tools/simtests/known-red.txt",
         "unity/Assets/_Project/Tests/EditMode/Fixtures/render-pin.txt")
LEDGER = "docs/reviews/refactor-baseline.md"
KINDS = ("ratchet", "re-record", "instrument")
BETTER = {"lower": -1, "higher": 1}
GONE = object()


class RangeError(Exception):
    """A range that git cannot resolve."""


def git(repo, *args):
    r = subprocess.run(["git", "-C", repo, *args], capture_output=True)
    if r.returncode:
        raise RangeError(r.stderr.decode("utf-8", "replace").strip())
    return r.stdout.decode("utf-8", "replace")


def show(repo, commit, path):
    """A file's text at a commit, or None where it does not exist."""
    r = subprocess.run(["git", "-C", repo, "show", f"{commit}:{path}"], capture_output=True)
    return r.stdout.decode("utf-8-sig", "replace") if r.returncode == 0 else None


def entries(path, text):
    """{entry name: value} of one baseline file's text; none for a file that does not exist."""
    if text is None:
        return {}
    if path.endswith(".json"):
        try:
            data = json.loads(text)
        except ValueError:
            data = None
        if isinstance(data, dict) and isinstance(data.get("lines"), dict):
            found = {f"{path}: {name}": line for name, line in data["lines"].items()}
            rest = {k: v for k, v in data.items() if k != "lines"}
            return found | ({path: rest} if rest else {})
        if data is not None:
            return {path: data}
    lines = (line.rstrip() for line in text.splitlines())
    return {path: [s for s in lines if s.strip() and not s.lstrip().startswith("#")]}


def cells(line):
    parts = [c.strip() for c in re.split(r"(?<!\\)\|", line.strip())]
    parts = parts[1:] if parts and not parts[0] else parts
    return parts[:-1] if parts and not parts[-1] else parts


def rows(text):
    """The ledger's rows: a dict a row, keyed by the lower-case column names."""
    found, columns = [], None
    for line in (text or "").splitlines():
        if not line.lstrip().startswith("|"):
            columns = None
            continue
        row = cells(line)
        if columns is None:
            columns = [c.strip("*` ").lower() for c in row]
        elif not all(re.fullmatch(r":?-+:?", c) for c in row) and {"entry", "kind", "evidence"} <= set(columns):
            found.append(dict(zip(columns, row)))
    return found


def named(cell):
    """An Entry cell as an entry's name: backticks aside, "<path>" or "<path>: <line>"."""
    path, sep, line = cell.replace("`", "").partition(":")
    return f"{path.strip()}: {line.strip()}" if sep else path.strip()


def kind(row):
    return row.get("kind", "").strip("*` ").lower()


def ratchet_fault(name, old, new):
    """Why a ratchet of this entry is not a budget line made better, or None."""
    if not isinstance(old, dict) or ": " not in name:
        return "a ratchet moves a budget line, not a file"
    if new is GONE:
        return "the line is gone"
    if {k: v for k, v in old.items() if k != "median"} != {k: v for k, v in new.items() if k != "median"}:
        return "a ratchet moves the median only"
    direction, a, b = old.get("direction"), old.get("median"), new.get("median")
    if direction not in BETTER:
        return f'a line whose direction is "{direction}" has no better value'
    if not all(isinstance(v, (int, float)) and not isinstance(v, bool) for v in (a, b)):
        return f"the median is not a number: {a!r} -> {b!r}"
    if (b - a) * BETTER[direction] <= 0:
        return f'median {a} -> {b}, where {direction} is better'
    return None


def detail(old, new):
    """What moved in a text file: the lines gone and the lines new, a few of each."""
    if not isinstance(old, list):
        return ""
    after = new if isinstance(new, list) else []
    gone, came = Counter(old) - Counter(after), Counter(after) - Counter(old)
    out = [f"    - {s}" for s in list(gone.elements())[:3]] + [f"    + {s}" for s in list(came.elements())[:3]]
    more = sum(gone.values()) + sum(came.values()) - len(out)
    return "".join("\n" + s for s in out + ([f"    and {more} more"] if more > 0 else []))


def check(repo, base, head):
    """The problems of the range, as lines to print, and the count of moved entries."""
    head = git(repo, "rev-parse", "--verify", f"{head}^{{commit}}").strip()
    base = git(repo, "merge-base", git(repo, "rev-parse", "--verify", f"{base}^{{commit}}").strip(), head).strip()
    problems = []
    added = Counter(tuple(sorted(r.items())) for r in rows(show(repo, head, LEDGER)))
    added -= Counter(tuple(sorted(r.items())) for r in rows(show(repo, base, LEDGER)))
    ledger = [dict(r) for r in added.elements()]
    for row in ledger:
        entry = named(row.get("entry", ""))
        if kind(row) not in KINDS:
            problems.append(f'ledger line {entry}: kind "{row.get("kind", "")}" is not ' + ", ".join(KINDS))
        if not row.get("evidence", "").strip():
            problems.append(f"ledger line {entry}: no evidence")
    changed = git(repo, "diff", "--name-only", "--no-renames", "-z", base, head, "--", *ROOTS).split("\0")
    moved = 0
    for path in filter(None, changed):
        old, new = entries(path, show(repo, base, path)), entries(path, show(repo, head, path))
        for name in sorted(old):
            after = new.get(name, GONE)
            if after == old[name]:
                continue
            moved += 1
            covering = [r for r in ledger if named(r.get("entry", "")) in (name, path)]
            if not covering:
                gone = " (gone)" if after is GONE else ""
                problems.append(f"moved with no ledger line: {name}{gone}" + detail(old[name], after))
            elif any(kind(r) == "ratchet" for r in covering) and (fault := ratchet_fault(name, old[name], after)):
                problems.append(f"a ratchet the wrong way: {name}: {fault}")
    return problems, moved


def main(argv=None):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(errors="backslashreplace")
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("range", help="<base>..<head>")
    parser.add_argument("--repo", default=".", help="the repository (default: the current folder)")
    args = parser.parse_args(argv)
    base, sep, head = args.range.partition("..")
    if not sep or not base or not head or head.startswith("."):
        print("not comparable: the range is <base>..<head>")
        return 2
    try:
        problems, moved = check(args.repo, base, head)
    except RangeError as e:
        print(f"not comparable: {e}")
        return 2
    for p in problems:
        print(p)
    verdict = f"{len(problems)} problems" if problems else "each has its ledger line"
    print(f"{moved} baseline entries moved; {verdict}")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
