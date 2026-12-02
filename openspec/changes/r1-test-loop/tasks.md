# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing tasks are 9.x. One fresh agent per unit (D-029).

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/qa/r1-test-loop--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) once the rain build is merged into it, and opens its PR into that branch. That merge is "the base commit".
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Each Standard unit gets one QA pass** before its PR merges. Every handoff pastes its commands and their output.
- **Paths:** `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` (the sources `tools/simtests` compiles).
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time.

**P-sim**, the proof that no result moved:
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `dotnet run -c Release --project tools/flightbench -- --floor`
- `dotnet run -c Release --project tools/worldbench -- --golden`
- `dotnet test tools/simtests -c Release` (`tools/test.ps1 full` once 1.06 lands): the failures are 1.01's list and no more
- `tools/replay` on the newest local flight logs, exit 0 (the logs stay where they are and are never named)

## 1. Phase 1 units

- [ ] 1.06 [qa-engineer] Give every fixture of the sim suite one category and write the runner `tools/test.ps1` with `fast`, `golden` and `full`, `full` in shards across processes. Verify: `tools/test.ps1 full` gives 1.01's counts and red list by name, and `tools/test.ps1 fast` finishes in under 2 min.
  - **Who:** O · Standard · M · group 1B
  - **Files:** `simtests/**` (one attribute line per fixture; not `StaticInitTests.cs`, which `r1-measurements` 1.07 holds), `tools/test.ps1`
  - **Risk:** none
  - **Proof:** `tools/test.ps1 full` · `tools/test.ps1 fast` with its wall time · the test that fails on a fixture with no category
  - **Waits:** 1.01
- [ ] 1.15 [qa-engineer] Move the scenario, pilot and fixture sources the tools share into one library and point the suite and the six tools at it. Verify: every tool builds, P-sim passes, and the suite's counts equal 1.01's.
  - **Who:** O · Standard · M · group 1D
  - **Files:** `simtests/Scenarios/` ⛓ (moves with `.meta`), `tools/simscenarios.csproj`, the 6 tool projects (flightbench, replay, feedbench, worldbench, inputtests, simtests)
  - **Risk:** none
  - **Proof:** `dotnet build` of each tool · P-sim · `tools/test.ps1 full` against 1.01's counts
  - **Waits:** 1.06, and `r1-measurements` 1.09 and 1.11

## 2. Phase 2 units

- [ ] 2.24 [qa-engineer] Move the golden hashes into data files beside flightbench and the audit notes into one document; the golden flights' file keeps only the flights. Verify: `flightbench --golden` and the suite's golden tests pass with the same hashes as before the move.
  - **Who:** O · Standard · M · group 2F
  - **Files:** `simtests/GoldenFlights.cs` ⛓, `tools/flightbench/golden/*.txt`, `docs/reviews/golden-audits.md`
  - **Risk:** none
  - **Proof:** `dotnet run -c Release --project tools/flightbench -- --golden` · `tools/test.ps1 golden` · a diff showing every hash unchanged
  - **Waits:** 1.15, and `r2-law-switches` 2.06
- [ ] 2.27 [qa-engineer] Give the tests one accessor for the drone's and the tether's data and move the files that read them onto it. Verify: `tools/test.ps1 full` gives the same counts and the same failing names before and after.
  - **Who:** O · Standard · S–M · group 2I
  - **Files:** `simtests/` ⛓ (about 107 files)
  - **Risk:** none
  - **Proof:** `tools/test.ps1 full` before and after · P-sim
  - **Waits:** `r2-law-switches` 2.25

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: `test-loop` and the `unity-project` delta, each scenario with its evidence, the EditMode scenario read against the baseline's names. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| **1.01** Freeze the baseline: the exact red list (17 known) and the per-test times at the base commit | qa-engineer · O · Quick · S | `docs/reviews/refactor-baseline.md`, a known-red list beside `tools/simtests` | none | two runs give the same list: `dotnet test tools/simtests -c Release --logger trx`; EditMode per assembly | D-131's merge | 1A · U |
| **1.12** EditMode runs only the editor-required part of the sim suite, by category | qa-engineer · O · Quick · S | `tools/test.ps1` (an `editmode` mode; no assembly split). The orchestrator updates `CLAUDE.md`'s commands | none | one full EditMode run completes; LOG-04's goldens still run on Mono | 1.06 | 1C · U |
