# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing task is 9.1. One fresh agent per unit (D-029). ◇ marks a conditional unit: it runs only if its trigger holds.

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r2-step-phases--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) and opens its PR into that branch. "The base" is the frozen baseline of `r1-test-loop` 1.01.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Each Complex unit gets two fresh-agent reviews** before its PR merges: a code review and a plan-conformance review (D-034). Each Standard unit gets one QA pass, and each contact unit a Fable review of its diff as well. Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time.

**P-sim**, the proof that no result moved:
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `dotnet run -c Release --project tools/flightbench -- --floor`
- `dotnet run -c Release --project tools/worldbench -- --golden`
- `tools/test.ps1 full` (`dotnet test tools/simtests -c Release` until `r1-test-loop` 1.06 lands): the failures are the frozen baseline's list by name and no more
- `tools/replay` on the newest local flight logs, exit 0 (the logs stay where they are and are never named)

**P-step**, the proof that a unit is not slower: `dotnet run -c Release --project tools/flightbench -- --replay-step <log> --phases` and the heavy bench of `r1-measurements` 1.09, old and new **interleaved in one run**, with the machine's load printed, and the same in simbench. "Not worse" is a new mean of no more than 1.03 times the old.

## 2. Phase 2 units

- [ ] 2.29 [physics-engineer] Make each phase of `Advance` one method whose signature states what it reads and what it writes, in today's order, called directly, and add the test that reads the order from the source. Verify: P-sim passes, P-step is not worse, the allocation probe reads 0 B, and the step-order test finds each phase once, in the order the phase timer names them.
  - **Who:** F · Complex · M · group 2H
  - **Files:** `sim/Flight/FlightCore.cs` ⛓, `simtests/` (the step-order test)
  - **Risk:** bit-identical
  - **Proof:** P-sim · P-step · the allocation probe · the step-order test, and a planted swap of two phases that fails it
  - **Waits:** `r2-step-speed` 2.12 and 2.14
- [ ] 2.30 [physics-engineer] Cut the line's step along its phases: its air, its solve, its cuts and its trail, each a method with stated inputs and outputs. No test file changes. Verify: P-sim passes, P-step is not worse, and the unit's diff holds no file under `simtests/`.
  - **Who:** F · Standard · M · group 2I
  - **Files:** `sim/Tether/{FiberLine,CableChain}.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim · P-step · `git diff --stat` of the unit
  - **Waits:** `r2-step-speed` 2.11 and 2.16
- [ ] 2.31 ◇ [physics-engineer] Cut the contact model's sweeps into a partial file of their own, bodies unchanged, then state their inputs and outputs. Runs only when no open change holds an unticked task on the contact model's files. Verify: P-sim passes after the move and again after the signatures, and P-step is not worse.
  - **Who:** O, with a Fable review · Standard · M · group 2K, first of three in series
  - **Files:** `sim/Contact/ContactModel*.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim after each of the two commits · P-step
  - **Waits:** `r2-step-speed` 2.14 and 2.16, and `r2-law-switches` 2.26 ◇ if it runs
- [ ] 2.32 ◇ [physics-engineer] Cut the contact model's legs and soil the same way. Verify: as 2.31.
  - **Who:** O, with a Fable review · Standard · M · group 2K, second in series
  - **Files:** `sim/Contact/ContactModel*.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim after each of the two commits · P-step
  - **Waits:** 2.31
- [ ] 2.33 ◇ [physics-engineer] Cut the contact model's body pairs and blades the same way. Verify: as 2.31, and `ContactModel.cs` holds none of the three phases' methods any more: each phase is in its own partial file, with the files' line counts reported (4,810 in the one file before).
  - **Who:** O, with a Fable review · Standard · M · group 2K, third in series
  - **Files:** `sim/Contact/ContactModel*.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim after each of the two commits · P-step · the files' line counts before and after
  - **Waits:** 2.32

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: `step-structure`, each scenario with its evidence; the conditional requirement only if 2.31 ran. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| **2.28** Layering inside the sim: the JSON reader out of the flight folder into a new low folder, and a test that fixes which folder may use which | physics-engineer · O · Quick · S | `sim/Flight/DetJson.cs` → `sim/Data/` (moved with its `.meta`, namespace kept), `simtests/` (a new layering test; one row in the step-purity test's folder list) | none (compile-time) | it builds in Unity and in .NET; the static-state test's names are unchanged; a planted use of the flight folder from the world folder fails the layering test | nothing | free slot · U |
