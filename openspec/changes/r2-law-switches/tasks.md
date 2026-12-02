# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing task is 9.1. One fresh agent per unit (D-029). ◇ marks a conditional unit: it runs only if its trigger holds.

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r2-law-switches--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) and opens its PR into that branch. "The base" is the frozen baseline of `r1-test-loop` 1.01.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **The working list is `law-switches.md` in this folder** (QA's, unit 1.17). Its line numbers are the audited commit's: match by name.
- **Each Standard unit gets one QA pass** before its PR merges. Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` · `app/` = `unity/Assets/_Project/Scripts/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07).

**P-sim**, the proof that no result moved:
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `dotnet run -c Release --project tools/flightbench -- --floor`
- `dotnet run -c Release --project tools/worldbench -- --golden`
- `tools/test.ps1 full` (`dotnet test tools/simtests -c Release` until `r1-test-loop` 1.06 lands): the failures are the frozen baseline's list by name and no more
- `tools/replay` on the newest local flight logs, exit 0 (the logs stay where they are and are never named)

**P-pin**, the proof that the header's bytes did not move: the header pin test of `r1-measurements` 1.02 passes with no re-record.

## 2. Phase 2 units

- [ ] 2.04 [physics-engineer] Retire the tether's six superseded switches (the one strength and the sliding trail with their step code; the wake reach, the line before design 21, the hold without press and the intact edge as fields, their paths staying), delete the 70 superseded audits with flightbench's mirror, the two old fixtures and the helpers only audits used, flip the contact golden builder's known-wrong defaults, and move `FlightSetup` to its own file. Verify: P-sim and P-pin pass, the six current golden pins are unchanged, the tests that assert a known-wrong pass as before, none of the six names is left outside the header's read side, and the handoff names any audit that was red at the base.
  - **Who:** F · Standard · M · group 2A
  - **Files:** `sim/Flight/FlightCore.cs` ⛓ → new `sim/Flight/FlightSetup.cs`, `sim/Tether/{FiberLine,CableChain,FiberCuts}.cs` ⛓, `sim/Log/LogHeader.cs` ⛓ (each retired entry written as its constant and still read; the names leave the name lists and the setup mapping), `simtests/` ⛓ (`GoldenFlights.cs`, `GoldenFlightTests.cs`, `TestDrones.cs`, `FiberContactTests.cs`, `FlightControllerTests.cs`, `Fixtures/drone-model70.json` and `drone-model13.json` with their `.meta`), `tools/flightbench/{PoweredFlightCase,RateTrackingCase}.cs` and `flightbench.csproj`. Not `FlightSession.cs`: the app names no retiring switch
  - **Risk:** bit-identical for model 109. **It drops the ability to re-fly the retired models** (by design; planned as D-132)
  - **Proof:** P-sim · P-pin · the six current pins' hashes before and after, the builder's default flip in a commit of its own · `tools/test.ps1 golden` · a search for the six names over `sim/`, `simtests/` and `tools/` · the base's red list crossed with the 70 audits, by name
  - **Waits:** `r1-measurements` 1.07, `r1-test-loop` 1.15, the tag `unity/audit-horizon-m109` on the frozen base (the orchestrator pushes it), and the old-law decision on record
- [ ] 2.05 [physics-engineer] Retire the blade root, the part push and the strike load, and the three whole audits outside the golden tests that belong to contact, legs and wet ground. Verify: P-sim and P-pin pass, the tests that assert a contact known-wrong pass as before, and the handoff says which known-wrong tests are red at the base and so prove nothing.
  - **Who:** O · Standard · M · group 2B
  - **Files:** `sim/Contact/{ContactSpec,PropStrikes,PartStems}.cs` and the readers of the two switches in `sim/Contact/` ⛓, `sim/Flight/AirframeModes.cs`, `sim/Flight/FlightCore.cs` ⛓ (the strike load's one read), `sim/Log/LogHeader.cs` ⛓, `simtests/` ⛓ (`GoldenFlights.cs` for what 2.04 left, `RangeContactTests.cs`, `WetGroundTests.cs`, `LegDamageTests.cs`)
  - **Risk:** as 2.04
  - **Proof:** P-sim · P-pin · a search for the three names · the contact known-wrong tests named in `law-switches.md` §2, before and after
  - **Waits:** 2.04
- [ ] 2.06 [physics-engineer] Retire the version-1 wake layout and the old pins that flew it; the header keeps writing wake version 2 and keeps reading a version-1 log's value. Verify: P-sim and P-pin pass, `worldbench --wakes` passes, the wind's by-height pins pass unchanged, and a header that holds wake version 1 still reads.
  - **Who:** O · Standard · S · group 2C
  - **Files:** `sim/Wind/{WindField,WindSetup}.cs` ⛓, `sim/World/{WakeGrid,WakeGridObstacles}.cs` (the world builder's folder; not `WakeGridWorker.cs`, which `r2-flight-threads` 2.02 holds), `sim/Log/LogHeader.cs` ⛓, `simtests/` ⛓ (`MapWindTests.cs`)
  - **Risk:** as 2.04
  - **Proof:** P-sim · P-pin · `dotnet run -c Release --project tools/worldbench -- --wakes` · the header round-trip test with wake version 1 · the world builder's reading of the wake grid's diff
  - **Waits:** 2.05
- [ ] 2.25 [physics-engineer] Write one builder for the pilot's flight in the sim core and call it from the app's session setup, the replay tool's scripted flight, the powered golden and the benches that mean "the pilot's flight". With it, move the session's own rain mapping beside the one mapping of `r2-app-seams` 2.44, and give the session's profile load the calibration store's tolerant load. Verify: P-sim passes, the test that compares the app's setup with the powered golden's field by field passes, the session tests pass, the smoke test's own replay matches, and switching one effect off in the builder alone changes all four callers' setups.
  - **Who:** O · Standard · M · group 2H · U · GPU (the smoke run only)
  - **Files:** a new builder file in `sim/Flight/`, `app/App/Session/FlightSession.cs` ⛓ (its setup builder, and the two follow-ups at its rain mapping and its profile load), `tools/replay/ScriptedFlight.cs`, flightbench's cases that build the pilot's flight, `simtests/GoldenFlights.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim · `dotnet test tools/inputtests` · the EditMode session tests · `450fpv.exe -smoketest -windowed` with its `[Smoke] ok` lines and its replay · the one-effect mutation, shown and reverted
  - **Waits:** `r2-flight-threads` 2.18, `r1-test-loop` 2.24
- [ ] 2.26 ◇ [physics-engineer] Group the switches that remain into one value per area, with the same header bytes. Runs only if the orchestrator finds it still pays after 2.25; on count its trigger holds (13 tether and 16 contact booleans stay). Verify: P-sim and P-pin pass, and the known-wrong tests pass as before.
  - **Who:** O · Standard · S–M · group 2J
  - **Files:** `sim/Flight/FlightSetup.cs`, `sim/Contact/ContactSpec.cs`, their readers, the setup sites, `sim/Log/LogHeader.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim · P-pin
  - **Waits:** `r2-log-contract` 2.21, 2.25, `r2-step-phases` 2.30

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: `flight-setup`, each scenario with its evidence, and `law-switches.md` against what was retired. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| [x] **1.17** QA's list: which old-law switches and kept audits retire, per area | qa-engineer · O · Quick · S | `law-switches.md` in this change (no code) | none | every switch classed "a target's known-wrong: stays" or "a superseded model's audit: goes", with the test that needs it | nothing | 1D |
