# Reach of the pinned set

What the pinned set executes in the sim core (`unity/Packages/com.fpv450.sim/Runtime/**`), by line, and the methods of the refactor's hub files with lines that no pinned flight runs (`r0-safety-net` 2.1; design, decisions 4 and 5; physics-nets, "The pinned flights' reach is measured and published").

**Status: the tool is written; nothing here is a baseline yet.** The tables below are filled at the restart base, which the orchestrator names, and measured again at gates R1, R2 and R3.

## What is measured

- **The pinned set** is every fixture of the sim suite that asserts a pinned hash. `tools/nets/reach.py` finds them in the suite's sources on every run, so a pinned flight added later (2.2, 2.3) joins it with no edit here. A fixture is pinned when its class holds a 64-bit hex literal (16 digits) outside comments and strings that is not a hashing constant (FNV-1a's offset basis, the golden ratio's increment, SplitMix64's two mixers), or names such a literal through the class that declares it (`GoldenFlights.PoweredHash`). `python tools/nets/reach.py --list` prints the set, each fixture's first pin and the filter.
- **The collector** is the test SDK's own: `Microsoft.CodeCoverage` 17.14.1, a dependency of `Microsoft.NET.Test.Sdk` 17.14.1, through `dotnet test tools/simtests -c Release --filter <the fixtures> --collect "Code Coverage;Format=cobertura"`. Nothing was installed for it. A one-test check on `DetMath.Cbrt` gave lines 81 and 82 run and 83 to 95 not run for the root of 0 (its early return), and every line run for the root of 8.
- **A line** is one the collector lists: comments, braces, attributes and declarations are not counted. A line counts as run when any of its code ran.

### What the lines do and do not show

- **A static initializer runs when its type's static fields are first read,** not when its code first runs (C#'s `beforefieldinit`, for a class with no static constructor). So `LogHeader`'s name lists (lines 115 to 303), which only tests outside the pinned set read, count as not run, even though the pinned set runs `LogHeader.Encode` on every line. A one-test run showed it: `Encode` 181 of 181 lines run, the initializer 0 of 161. The collector is right there: no pinned flight depends on those lines.
- **Within a line:** the untaken half of `if (c) return x;`, or a lambda that is declared on a run line and never called, are not seen.
- **Within a fixture:** the whole fixture runs (the design's unit), so a line run only by one of its tests that pins nothing counts as run. Most tests of some pinned fixtures pin nothing: of the test methods of `CableChainTests` and of `FiberContactTests`, one each asserts a pin.
- **Outside the suite:** `flightbench --golden` and `worldbench --golden` are console programs that the collector of `dotnet test` cannot run. Their flights are the suite's goldens; the world goldens' queries count only as far as the suite's pinned flights ask them.

## How to run it

```powershell
python tools/nets/reach.py --list                       # the pinned set, nothing runs
python tools/nets/reach.py --out <folder>               # measure this checkout
python tools/nets/reach.py --diff <base>..<head>        # a unit's check: both commits, each in a scratch worktree
python tools/nets/reach.py --diff <base>                # the same, with this checkout's working tree as the head
```

`--out` keeps `reach.txt` (the report), `executed.txt` (the executed lines of every file, which two runs of one commit must give identically), the collector's file (renamed: its own name holds the user's and the machine's) and the test run's log. The collector's file and the log stay local.

**A run is long:** 2,440 s and 3,082 s for two runs at the line's head `2d2bd101` (202 tests in 13 fixtures), on a CPU shared with other agents' test runs, the second beside a third run of the collector. That is 2.1's own reading, not a budget. `--diff` measures two sides, so it takes about twice as long. Run it in the background.

Exit codes: 0 measured, or every changed line executed on its side; 1 a changed line not executed; 2 not comparable (a revision, the build or the collector failed, or the filter ran no test).

## How to read the page

1. **The header:** the commit, the number of pinned fixtures and their tests' results, the run's time (the build included), and the executed share of the whole core.
2. **Files:** each file of the core with its executed lines over its lines with code. A file with no code (an interface, an enum) says so.
3. **Hub files and files in an `r2-*` fence:** for each, its share and its tags: `hub` for the refactor plan's hub files, and each `r2-*` change with the unit ids whose fence names the file. Under it, every method with a line no pinned test runs, as `Type.Method  run/lines  unrun: <ranges>`. A range runs over the method's own lines with code, so `11-13` may hold comments. Lambdas, local functions and iterators are listed under the method that holds them. A file's last line counts the methods run on every line.
4. **The fence entries not crossed:** an `r2-*` unit's file list entry that names a folder (`sim/Flight/`, `sim/**`) or a file the core does not hold yet (`sim/Flight/FlightSetup.cs`). These units' lines are still held: each unit's own `--diff` check reads its changed lines, whatever its fence says.
5. **The pinned fixtures**, with the first pin of each.

**Section 3 is 2.2's input.** A method listed there with unrun lines is "in a phase 2 unit's fence, executed by no pinned flight": the unit that would edit those lines needs a characterization flight that executes them, recorded on the base first (decision 4).

**The hub files** are the sim rows of the refactor plan's "Hub files" (its section 1.2; the plan is local, so `reach.py` names them): `Log/LogHeader.cs`, `Log/LogFormat.cs`, `Flight/FlightCore.cs`, `Tether/FiberLine.cs`, `Tether/FiberContacts.cs`, `Wind/WindBatch.cs`, `Wind/WindField.cs`, `Contact/ContactModel*.cs`, and the stems and strikes (`Contact/PartStems.cs`, `PropStems.cs`, `PropStrikes.cs`, the files its 1.04, 2.05 and 2.13 hold). **The fences** are read from `openspec/changes/r2-*/tasks.md` on every run: each task's `**Files:**` entries under `sim/`, braces expanded and `*` matched within a folder.

## The diff check

`--diff` measures both sides, each with its own pinned set, and reads the core's changed `.cs` lines from `git diff -U0 -M`. A removed or changed line must be executed at the base, so the old behaviour was held; an added or changed line must be executed at the head, so the new code is the code that was proven. A changed line with no code is not counted. Each miss is printed as

```
not executed at the base: <file>:<line>  <Type.Method>  | <the line's text>
```

and the check exits 1. The way out is decision 4's: record the flight that executes the lines on the base in its own small PR, then measure the branch again. With `--diff <base>` the head is the working tree, as `git diff <base>` reads it: an untracked new file is not in the diff until it is added.

## The table at the restart base

`TBD`: measured at the restart base, twice, with both runs' `executed.txt` identical.

| | Value |
|---|---|
| Commit | `TBD` |
| Pinned fixtures, tests | `TBD` |
| Executed lines of the core | `TBD` |
| Run time, two runs | `TBD` |

### Files

`TBD`: section 2 of `reach.txt`.

### Hub files and files in an `r2-*` fence

`TBD`: section 3 of `reach.txt`, the list that 2.2 reads.
