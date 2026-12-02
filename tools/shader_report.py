"""Shader variant report and budget check for a Unity player build (r1-build-time, unit 1.03).

    python tools/shader_report.py <build.log> [--top N] [--budget <budget.json>] [--compiler-logs <file or glob> ...]

Reads the build log's "Compiling shader" blocks. For each pass and stage (vp, fp, ...) Unity prints the
stripping funnel, "After scriptable stripping: N" (N grouped with "."), and once the pass is compiled
"Pass <name> (<stage>, <api>) finished in W seconds. Local cache hits H (...), remote cache hits R (...),
compiled C variants (S s CPU time)". Per shader, and per pass under each shader listed, it prints:
- kept: the variants left after scriptable stripping; they do not depend on the cache, so they are the count to compare;
- compiled, cached: compiled by this build, and taken from the local or remote cache;
- CPU-s: the compiler's CPU time for the compiled variants (a cache hit's fetch time is left out);
- CPU-s/var: CPU-s per compiled variant, the cost to compare;
- wall-s: the pass's wall time. A shader's passes compile at once, so a shader's wall time is its longest pass.
Passes with the same name and stage in one shader (one per subshader) are summed into one row marked "xN".
Compute shaders are not counted: the log gives no CPU time for them. Shaders are listed by CPU-s, the --top
largest (0: all); the totals always cover every shader. The stage line sums the shaders' wall times (they
compile one after another) and spreads the CPU-s over the shader compiler processes the log launched.

--compiler-logs reads Unity's shader compiler logs (unity/Logs/shadercompiler-*.log of the session that built):
one "compileSnippet" line per compiled program, with its keywords (uKW=). Under each pass row listed it prints
how many of the pass's compiled programs carried each keyword: a keyword on a part of them is a variant axis,
one on all of them is always on.

--budget reads a JSON file; every key is optional:
    {"note": "where the numbers come from", "variants": 10514, "cpu_s": 65327,
     "shaders": {"Fpv450/Impostor": {"variants": 432, "cpu_s": 5200}}}
"variants" and "cpu_s" bound the totals of kept variants and CPU-s; "shaders" bounds the shaders it names.
Over budget it prints what is over, naming the shaders (for a total, the five largest on it), and exits 1.
Exit 2: no shader block in the log, a compiler log not found, or a budget key it does not know.
"""
import argparse
import collections
import glob
import json
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path

HEAD = re.compile(r'^Compiling (compute )?shader "(.*)"')
FUNNEL = re.compile(r'^\s*Pass "(.*)" \((\w+)\)\s*$')
KEPT = re.compile(r'^\s*After scriptable stripping:\s*([\d.,]+)\s*$')
DONE = re.compile(r'^\s*Pass (.*?) \((\w+), \w+\) finished in ([\d.]+) seconds\. '
                  r'Local cache hits (\d+) \([\d.]+s CPU time\), remote cache hits (\d+) \([\d.]+s CPU time\), '
                  r'compiled (\d+) variants \(([\d.]+)s CPU time\)')
LAUNCH = re.compile(r'Launched and connected shader compiler')
SNIPPET = re.compile(r'\bname=(.*?) pass=(.*?) ppOnly=.*? uKW=(.*?) dKW=.*? type=(\w+)\b')
STAGES = {"Vertex": "vp", "Fragment": "fp", "Geometry": "gp", "Hull": "hp", "Domain": "dp"}
BUDGET_KEYS = {"note", "variants", "cpu_s", "shaders"}
LIMIT_KEYS = {"variants", "cpu_s"}
MEASURES = {"variants": ("variants kept", lambda r: r.kept), "cpu_s": ("CPU-s", lambda r: r.cpu)}


@dataclass
class Row:
    """One pass and stage of a shader, or a sum of them."""
    kept: int = 0
    compiled: int = 0
    cached: int = 0
    cpu: float = 0.0
    wall: float = 0.0
    count: int = 0  # passes of this name and stage in the shader
    programs: int = 0  # compiled programs found in the compiler logs
    keywords: collections.Counter = field(default_factory=collections.Counter)


def parse_build_log(path):
    """({shader: {(pass, stage): Row}} in log order, shader compiler processes launched)."""
    shaders, launched, name, row = {}, 0, None, None
    with open(path, encoding="utf-8", errors="replace") as f:
        for line in f:
            if LAUNCH.search(line):
                launched += 1
            m = HEAD.match(line)
            if m:
                name, row = (None if m.group(1) else m.group(2)), None
                continue
            if name is None:
                continue
            m = FUNNEL.match(line)
            if m:
                row = shaders.setdefault(name, {}).setdefault((m.group(1), m.group(2)), Row())
                row.count += 1
                continue
            m = KEPT.match(line)
            if m and row is not None:
                row.kept += int(re.sub(r"\D", "", m.group(1)))
                continue
            m = DONE.match(line)
            if m:
                r = shaders.setdefault(name, {}).setdefault((m.group(1), m.group(2)), Row())
                r.wall = max(r.wall, float(m.group(3)))
                r.cached += int(m.group(4)) + int(m.group(5))
                r.compiled += int(m.group(6))
                r.cpu += float(m.group(7))
    return shaders, launched


def read_compiler_logs(paths, shaders):
    """Counts each compiled program and its keywords on its pass row; programs of other shaders are skipped."""
    for path in paths:
        with open(path, encoding="utf-8", errors="replace") as f:
            for line in f:
                m = SNIPPET.search(line)
                if not m:
                    continue
                row = shaders.get(m.group(1), {}).get((m.group(2), STAGES.get(m.group(4), m.group(4).lower())))
                if row is not None:
                    row.programs += 1
                    row.keywords.update(m.group(3).split())


def summed(rows):
    t = Row()
    for r in rows:
        t.kept += r.kept
        t.compiled += r.compiled
        t.cached += r.cached
        t.cpu += r.cpu
        t.wall = max(t.wall, r.wall)
    return t


def fmt(x):
    return f"{x:,.0f}"


def over_budget(budget, totals, grand):
    """The lines saying what is over the budget; none when within it."""
    over = []
    for key, (label, get) in MEASURES.items():
        if key in budget and get(grand) > budget[key]:
            largest = sorted(totals.items(), key=lambda kv: -get(kv[1]))[:5]
            over.append(f"{label} {fmt(get(grand))} > {fmt(budget[key])}; largest: "
                        + ", ".join(f"{n} {fmt(get(t))}" for n, t in largest))
    for name, limits in budget.get("shaders", {}).items():
        t = totals.get(name)
        for key, (label, get) in MEASURES.items():
            if t is not None and key in limits and get(t) > limits[key]:
                over.append(f"{name}: {label} {fmt(get(t))} > {fmt(limits[key])}")
    return over


def read_budget(path):
    """The budget, or an error string for a key it does not know."""
    budget = json.loads(Path(path).read_text(encoding="utf-8"))
    unknown = set(budget) - BUDGET_KEYS
    for name, limits in budget.get("shaders", {}).items():
        unknown |= {f"shaders/{name}/{k}" for k in set(limits) - LIMIT_KEYS}
    return (None, f"{path}: unknown budget keys: {', '.join(sorted(unknown))}") if unknown else (budget, None)


def report(shaders, launched, top):
    totals = {name: summed(rows.values()) for name, rows in shaders.items()}
    grand = summed(totals.values())
    stage_wall = sum(t.wall for t in totals.values())
    print(f"{len(shaders)} shaders: {grand.kept:,} variants kept after stripping, {grand.compiled:,} compiled, "
          f"{grand.cached:,} from the cache, {fmt(grand.cpu)} CPU-s")
    print(f"shader stage: {stage_wall / 60:.1f} min of shader wall time"
          + (f"; {grand.cpu / launched / 60:.1f} min of CPU on each of the {launched} compiler processes launched"
             if launched else ""))
    print()

    def line(r, label):
        per = r.cpu / r.compiled if r.compiled else 0.0
        share = 100 * r.cpu / grand.cpu if grand.cpu else 0.0
        print(f"{r.kept:8,} {r.compiled:8,} {r.cached:7,} {r.cpu:10,.1f} {share:5.1f}% {per:9.2f} {r.wall:8.1f}  {label}")

    print(f"{'kept':>8} {'compiled':>8} {'cached':>7} {'CPU-s':>10} {'share':>6} {'CPU-s/var':>9} {'wall-s':>8}  shader / pass (stage)")
    ranked = sorted(totals.items(), key=lambda kv: (-kv[1].cpu, -kv[1].kept, kv[0]))
    shown = ranked[:top] if top > 0 else ranked
    for name, t in shown:
        line(t, name)
        for (pass_name, stage), r in shaders[name].items():
            if r.kept or r.compiled or r.cached:
                line(r, f"  {pass_name or '<unnamed>'} ({stage})" + (f" x{r.count}" if r.count > 1 else ""))
            if r.programs:
                kws = sorted(r.keywords.items(), key=lambda kv: (-kv[1], kv[0]))
                print(f"{'':66}keywords in {r.programs:,} compiled programs: "
                      + (", ".join(f"{k} {n:,}" for k, n in kws) or "none"))
    rest = ranked[len(shown):]
    if rest:
        r = summed(t for _, t in rest)
        print(f"... {len(rest)} more shader{'s' if len(rest) > 1 else ''}: {r.kept:,} kept, {r.compiled:,} compiled, "
              f"{fmt(r.cpu)} CPU-s")
    return totals, grand


def main(argv=None):
    p = argparse.ArgumentParser(prog="shader_report.py", description=__doc__.split("\n")[0])
    p.add_argument("log", help="the Unity player build's log")
    p.add_argument("--top", type=int, default=20, help="shaders to list, by CPU-s (0: all); the totals cover all")
    p.add_argument("--budget", help="a JSON budget file; exit 1 when over it")
    p.add_argument("--compiler-logs", nargs="+", metavar="LOG", help="shader compiler logs: files or globs")
    a = p.parse_args(argv)

    shaders, launched = parse_build_log(a.log)
    if not shaders:
        print(f"no 'Compiling shader' block in {a.log}: not a player build's log, or Unity changed its format",
              file=sys.stderr)
        return 2
    budget = None
    if a.budget:
        budget, error = read_budget(a.budget)
        if error:
            print(error, file=sys.stderr)
            return 2
    if a.compiler_logs:
        paths = [path for pattern in a.compiler_logs for path in (sorted(glob.glob(pattern)) or [pattern])]
        missing = [path for path in paths if not Path(path).is_file()]
        if missing:
            print(f"compiler log not found: {', '.join(missing)}", file=sys.stderr)
            return 2
        read_compiler_logs(paths, shaders)

    totals, grand = report(shaders, launched, a.top)
    if budget is None:
        return 0
    over = over_budget(budget, totals, grand)
    print()
    if over:
        print(f"OVER BUDGET ({a.budget}):")
        for text in over:
            print(f"  {text}")
        return 1
    print(f"within the budget ({a.budget})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
