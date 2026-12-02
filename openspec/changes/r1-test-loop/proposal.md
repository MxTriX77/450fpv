# Proposal: r1-test-loop

**Owner:** qa-engineer. **Reviewer:** a fresh qa-engineer that did not do the unit (D-034). **Tier:** Standard (D-033).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 2: later changes to the physics, the map and the graphics must be easier); VISION.md §4 (the physics must be provable, so a crash can be told from a bug). **Requirements:** TST-01, TST-05, LOG-04.

## Why

Every unit of the refactor proves "the same as before" with the tests, and the test loop is the slowest and least certain part of that proof. The sim suite runs serially for about 15 min with no fast subset. It runs a second time on Mono inside every EditMode run, which therefore never completes in one sitting. And it starts from 17 red tests that no file lists by name.

## What Changes

- **A frozen baseline** (unit 1.01, Quick, beside this change): the exact red list and the per-test times at the base commit (D-131), so "the same as before" is a list compared by name.
- **Categories and a runner** (1.06): every fixture of the sim suite carries a category, and `tools/test.ps1` runs `fast`, `golden` or `full`, with `full` in shards across processes.
- **The editor runs only what the editor must prove** (1.12, Quick, beside): the golden and determinism categories (LOG-04, TST-05), so one EditMode run completes.
- **One scenario library** (1.15): the scenario, pilot and fixture sources the tools share become one library that the suite and the tools reference.
- **Goldens as data** (2.24, phase 2): the golden hashes move from C# constants into data files, and the audit notes into one document.
- **One accessor for test data** (2.27, phase 2): the tests reach the drone's and the tether's data through one place.

## Non-goals

- No physics result changes and no golden is re-recorded: every hash stays as it is.
- No test is fixed, deleted, skipped or loosened. The 17 red tests stay as they are unless a unit's own files require otherwise: "the same as the baseline" is the bar (D-130).
- No split of the sim tests' assembly: the editor's subset is chosen by category.
- The app's own slow EditMode tests are not sped up here.
- No new test framework and no CI service.

## Capabilities

### New Capabilities

- `test-loop`: how the suites are frozen, sorted, run and fed: the red baseline by name, the runner's modes, the shared scenario library, goldens as data and the test-data accessor.

### Modified Capabilities

- `unity-project`: the requirement "EditMode tests run in batchmode" narrows from the whole sim suite to the part only the editor can prove.

## Impact

- **New:** `tools/test.ps1`, a known-red list beside `tools/simtests`, `docs/reviews/refactor-baseline.md`, `tools/simscenarios.csproj`, `tools/flightbench/golden/*.txt`, `docs/reviews/golden-audits.md`.
- **Changed:** one attribute line per fixture of the sim suite; the scenario sources move with their `.meta` files; six tool projects reference the library; `GoldenFlights.cs` keeps only the flights; about 107 test files call the accessor; `CLAUDE.md`'s command list (the orchestrator).
- **Branches:** the units branch from the build branch and open their PRs into it; this change's planning files are on the trunk (D-131).
