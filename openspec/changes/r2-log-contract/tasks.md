# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing task is 9.1. One fresh agent per unit (D-029).

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group. "O (design F)": the design is this change's `design.md`, written on Fable; Opus applies it and hands back if it does not fit the code.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r2-log-contract--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) and opens its PR into that branch. "The base" is the frozen baseline of `r1-test-loop` 1.01.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Each Complex unit gets two fresh-agent reviews** before its PR merges: a code review and a plan-conformance review (D-034). The Standard unit gets one QA pass. Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order.

**P-sim**, the proof that no result moved:
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `dotnet run -c Release --project tools/flightbench -- --floor`
- `dotnet run -c Release --project tools/worldbench -- --golden`
- `tools/test.ps1 full` (`dotnet test tools/simtests -c Release` until `r1-test-loop` 1.06 lands): the failures are the frozen baseline's list by name and no more
- `tools/replay` on the newest local flight logs, exit 0 (the logs stay where they are and are never named)

**P-pin**, the proof that the header's bytes did not move: the header pin test of `r1-measurements` 1.02 passes with no re-record.

## 2. Phase 2 units

- [ ] 2.20 [physics-engineer] Give each block of the step record a section beside its subsystem: its field list, its encoder, its decoder and its size, as static calls. `LogFormat` keeps the order and the total, and the layout builder, the writer and the reader move to a file of their own in the low folder. Verify: P-sim and P-pin pass, a new test shows the sections' sizes sum to 3,536 bytes and each section covers exactly its size, the log tests pass, the allocation probe reads 0 B, and `flightbench --bench` is not worse.
  - **Who:** O (design F) · Complex · M · group 2A
  - **Files:** `sim/Log/LogFormat.cs` ⛓, a new section file per subsystem beside its code in `sim/{Flight,Control,Wind,Contact,Tether}/`, the codec's file in the low folder, `simtests/` (the section-size test)
  - **Risk:** bit-identical
  - **Proof:** P-sim (every record is hashed) · P-pin (the layout is in the header) · the flight-log tests in `tools/test.ps1 fast` · the allocation probe · `dotnet run -c Release --project tools/flightbench -- --bench`, old and new interleaved, the new mean no more than 1.03 times the old
  - **Waits:** `r1-measurements` 1.07, and `r2-step-phases` 2.28 (it makes the low folder)
- [ ] 2.21 [physics-engineer] Turn the header's entries into a table: one entry per tag with its write, its read and its default when absent, in static classes beside the specs; one registry in today's write order; the header's encode and read as loops over it. Move `NamedValue` to its own file in the low folder. Verify: P-sim and P-pin pass, the round-trip tests pass, the headers of saved flights read to the same values as before, and a test fails on a planted duplicate tag, on a tag missing from the registry and on an entry with no read.
  - **Who:** O (design F) · Complex · M · group 2E
  - **Files:** `sim/Log/LogHeader.cs` ⛓, new entry files beside the specs in `sim/`, the registry in `sim/Log/`, `NamedValue`'s file in the low folder, `simtests/StaticInitTests.cs` (the registry's one row), `simtests/` (the registry test; the layering test's wind-to-log row goes)
  - **Risk:** bit-identical
  - **Proof:** P-sim · P-pin · the header's round-trip tests · `tools/replay --summary` of saved flights before and after, compared as text · the three planted failures, shown and reverted
  - **Waits:** `r2-law-switches` 2.06, and 2.20
- [ ] 2.22 [physics-engineer] Replace the 43 hand-kept name lists with one reflective check and a short "not logged, because" list: every field of the state, the stick, the trace and each logged spec is set, written, read back and compared. Verify: the check passes on today's types, a field added to a logged type without logging it fails the check and names the field, and the suite fails only the frozen baseline's tests.
  - **Who:** O · Standard · S–M · group 2G
  - **Files:** `sim/Log/{LogHeader,LogFormat}.cs` ⛓ (the name lists go), `simtests/` (the check, and the tests that read the lists), `simtests/StaticInitTests.cs` (the lists' rows go)
  - **Risk:** none
  - **Proof:** `tools/test.ps1 full` · the planted field, shown and reverted · P-pin
  - **Waits:** 2.21, and 2.23 (it holds `LogFormat.cs` first)

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: the `physics-log` delta, each scenario with its evidence. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| **2.23** The model history out of the code: its comment lines to a document, the model's and the format's numbers to a small partial file of the same class; the past layouts' size constants go if a search finds nothing reads them | physics-engineer · O · Quick · S | `sim/Log/LogFormat.cs` ⛓, a new small file beside it, `docs/physics/model-history.md` | none | it builds in .NET and in Unity; `flightbench --golden` and `tools/test.ps1 golden` pass; P-pin | 2.20, and `r2-law-switches` 2.04 for the constants | 2D |
