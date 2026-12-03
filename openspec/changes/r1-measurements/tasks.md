# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing task is 9.1. One fresh agent per unit (D-029).

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r1-measurements--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) once the rain build is merged into it, and opens its PR into that branch. That merge is "the base commit".
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Each Standard unit gets one QA pass** before its PR merges. Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` · `app/` = `unity/Assets/_Project/Scripts/` · `editor/` = `unity/Assets/_Project/Editor/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07). When the pilot plays, the unit hands back "paused on GPU".
- **Gate R1** (its task is in `r1-build-time`) needs 1.05's report, 1.07 and 1.10 from here.

**P-sim**, the proof that no result moved:
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `dotnet run -c Release --project tools/flightbench -- --floor`
- `dotnet run -c Release --project tools/worldbench -- --golden`
- `dotnet test tools/simtests -c Release` (`tools/test.ps1 full` once `r1-test-loop` 1.06 lands): the failures are the frozen baseline's list and no more
- `tools/replay` on the newest local flight logs, exit 0 (the logs stay where they are and are never named)

## 1. Phase 1 units

- [x] 1.04 [physics-engineer] Put per-phase step timing in the core, always compiled and switched at run time, and make lagprobe read it instead of patching source. Verify: P-sim passes with the switch on and off, the allocation probe reads 0 B, the phases sum to the step within 1 %, and `flightbench --replay-step <log> --phases` on the slow flight's local log gives the physics audit's §1.2 shares within 3 points.
  - **Who:** F · Standard · M · group 1A
  - **Files:** `sim/Flight/{StepTimes,FlightCore}.cs` ⛓, `sim/Tether/FiberLine.cs` ⛓, `sim/Contact/PropStrikes.cs`, `tools/flightbench/{ReplayStepCase,Program}.cs` (`Program.cs`: the `--phases` flag only), `tools/lagprobe/` (drops `timed_sources.py`), `simtests/StepPurityTests.cs` (one allowed row: the timer's clock reads in `StepTimes.cs`), new `simtests/PhaseTimesTests.cs`
  - **Risk:** bit-identical
  - **Proof:** P-sim · the allocation probe · `dotnet run -c Release --project tools/flightbench -- --replay-step <log> --phases` · lagprobe's own bit check · `PhaseTimesTests` (the timer on against off, bit for bit)
  - **Waits:** nothing
- [ ] 1.05 [qa-engineer] Fly the player A/B that finds what slowed the Severe-rain session, and write it up on one page in this change's folder. Verify: one cell of the matrix shows a step p50 at least 2 times its neighbour's, or no cell does and the cause closes as that session's machine state; every run prints its power mode and clocks.
  - **Who:** O · Standard · S–M · group 1A, at the first free GPU slot · GPU
  - **Files:** none in the product; the report `openspec/changes/r1-measurements/rain-session-ab.md`
  - **Risk:** none
  - **Proof:** the matrix of the design's decision 7 (Sunny against Severe rain first; plants on against `-plants 0`; Performance against the quiet mode), 4 to 8 one-minute scripted runs back to back, each run's "[Flight] … step times" line pasted. Flown on today's build; repeated on the first build with 1.07 if it does not separate
  - **Waits:** nothing but a GPU slot
- [x] 1.07 [physics-engineer] Make the log carry the phase times and one host block, as log format 73, and replace the header's sort lambda with a static comparer. Verify: P-sim passes with no re-record, 1.02's pin is re-recorded once and its difference is the new entries only, a format-72 flight still replays, and `StaticInitTests` names no lambda ordinal.
  - **Who:** O · Standard · M · group 1B
  - **Files:** `sim/Log/{LogFormat,LogHeader,FlightLogReader}.cs` ⛓, the host-state interface `sim/Flight/HostState.cs`, `tools/replay` (the summary), `simtests/StaticInitTests.cs`; added with the orchestrator's yes: `sim/Log/FlightRecorder.cs` (Close writes the close block), `tools/replay/ScriptedFlight.cs` (one line: `--record` closes with the core's phases), new `simtests/HostBlockTests.cs`, `simtests/StepPurityTests.cs` (one allowed row: `Flight/HostState.cs`'s LOG-05 guard), `simtests/LogHeaderPinTests.cs` (the re-record)
  - **Risk:** step records bit-identical; **log format 72 → 73**
  - **Proof:** P-sim · the pin's decoded difference · `tools/replay` on a format-72 log and its `--summary` on a format-73 one
  - **Waits:** 1.02, 1.04
- [x] 1.09 [physics-engineer] Script the heavy case as a seeded bench: a start standing in grass, then a low pass along buildings with 50 to 60 line nodes, in Severe wind and Severe rain at 1.5 kg with legs. Verify: two runs give the same hash, its phase shares match the physics audit's §1.2 within 5 points, and it prints three budget lines: the tools', the player's and the floor phone's (D-130), the last marked as derived.
  - **Who:** O · Standard · S–M · group 1B
  - **Files:** `tools/flightbench/FarmlandLineCase.cs` (the bench, `HeavyStepCase`), `tools/flightbench/{Program.cs,flightbench.csproj}` (its registration and the script's one link), new `tools/replay/HeavyFlight.cs` (the script, compiled by both tools), `tools/replay/{Program,ScriptedFlight}.cs` (`--record --heavy`)
  - **Risk:** none
  - **Proof:** the bench run twice, with its phase table · P-sim · `replay --record <log> --heavy`, then `replay <log>` matches. Written on battery power: every run is owed (PR's list)
  - **Waits:** 1.04
- [ ] 1.11 [physics-engineer] Build simbench: a small headless player that runs the goldens, replays a folder of logs and runs the heavy bench in the player's compiler. Verify: it prints the same hashes as `flightbench --golden` and "Match" wherever `tools/replay` does, and its printed IL2CPP arguments equal the game build's.
  - **Who:** F · Standard · M · group 1C · U
  - **Files:** `editor/Build.cs` ⛓ (`Fpv450.Build.SimBench`), new `app/SimBench/` with its own assembly, the replay-step case moved to a folder both flightbench and simbench compile
  - **Risk:** none
  - **Proof:** `& $env:UNITY -batchmode -quit -projectPath unity -executeMethod Fpv450.Build.SimBench -logFile - | Out-Host` · simbench's golden, replay and heavy-bench runs with `-batchmode -nographics` · the two builds' printed IL2CPP arguments side by side
  - **Waits:** 1.04, 1.09
- [ ] 1.14 [physics-engineer] Set the floating-point contract in every player build, print the flags, and scan each build for fused multiply-adds. Verify: the scan passes on today's Windows build and on simbench, and fails on a planted fused multiply-add.
  - **Who:** O · Standard · S–M · group 1D · U
  - **Files:** `editor/Build.cs` ⛓, `tools/hygiene/fma_scan.py` and its test, `docs/environment.md`
  - **Risk:** none
  - **Proof:** `python -m pytest tools` · the scan's output on both builds · the build log's flag lines
  - **Waits:** 1.11
- [ ] 1.16 [tech-artist] Record GPU time per pass in the flight view, on both play maps, in Sunny and Severe rain. Verify: by PLT-07's protocol two back-to-back runs agree within 5 % for the frame and 10 % for each pass above 0.5 ms, and the report holds the lens passes' cost on AC that `w21-rain-on-camera` task 1.2 owes.
  - **Who:** O · Standard · M · group 1D · GPU
  - **Files:** `app/App/FarmlandBench.cs`, `tools/bench_farmland.ps1`
  - **Risk:** none
  - **Proof:** `pwsh tools/bench_farmland.ps1` twice, with the power mode, the clocks and the per-pass table pasted
  - **Waits:** nothing but a GPU slot

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: `step-budget`, `physics-log` and `flight-measurements`, each scenario with its evidence. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| [x] **1.02** Pin the header's bytes for the golden setups and one full pilot setup per map | physics-engineer · O · Quick · S | `simtests/` (one new file) | none | it passes at the base; a planted one-byte change fails | nothing | 1A |
| [x] **1.10** The Windows host fills the host block | game-developer · O · Quick · S | `app/App/Session/FlightSession.cs` ⛓, a host-readings file (from `tools/flightbench/Power.cs`), `app/App/Plants/FarmlandPlants.cs` (the plant threads), and the whole-log comparisons in `AppTests.cs`, `PlantsLeaveTheFlightTests.cs` and `LensLeavesTheFlightTests.cs` | none | `dotnet test tools/inputtests`; `replay --summary` of a new flight prints the block | 1.07 | 1C |
