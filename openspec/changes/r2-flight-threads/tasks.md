# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing task is 9.1. One fresh agent per unit (D-029).

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r2-flight-threads--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) and opens its PR into that branch. "The base" is the frozen baseline of `r1-test-loop` 1.01.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Each Complex unit gets two fresh-agent reviews** before its PR merges: a code review and a plan-conformance review (D-034). The Standard unit gets one QA pass. Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` · `app/` = `unity/Assets/_Project/Scripts/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07). When the pilot plays, the unit hands back "paused on GPU".
- **Gate R2** (its task is in `r2-step-speed`) needs 2.03 and 2.18 from here.

**P-sim**, the proof that no result moved:
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `dotnet run -c Release --project tools/flightbench -- --floor`
- `dotnet run -c Release --project tools/worldbench -- --golden`
- `tools/test.ps1 full` (`dotnet test tools/simtests -c Release` until `r1-test-loop` 1.06 lands): the failures are the frozen baseline's list by name and no more
- `tools/replay` on the newest local flight logs, exit 0 (the logs stay where they are and are never named)

## 2. Phase 2 units

- [x] 2.01 [physics-engineer] Make flight pacing a host policy: Spin, today's behaviour and the default, and Park, a precise wait from the host with a spin for the last tens of microseconds; the wind worker spins only while a batch runs. Correct the two comments that still say only the scheduler reads the clock. Verify: P-sim passes under Spin and under Park, a flight logged under Park replays bit for bit under Spin, the scheduler's virtual-clock tests pass, the start lag's p50, p99 and max are reported under both policies, and the host block names the policy in force.
  - **Who:** F · Complex · M · group 2A
  - **Files:** `sim/Flight/{HostClock,FlightScheduler}.cs`, `sim/Wind/WindBatch.cs` ⛓, `app/App/Session/FlightSession.cs` ⛓ (the timer part), `app/Input/Radio/LatencyTest.cs`
  - **As built:** also `sim/Flight/HostState.cs` (the policy's name as the core's own value, three lines), new `app/App/Session/HostPacing.cs` (the Windows wait and the host's switch, linked into `tools/replay`), the three tools' `Program.cs` (one call each) and the tests. The Windows wait is one clock interrupt (about 0.53 ms), so Park spins up to about 0.45 ms a step, not tens of microseconds (design 4). The player's own line does not print the start lags yet: that is 2.18's, in `FlightSessionHost.cs`
  - **Risk:** none to results. **Timing, under Park only:** a step may start later by the wait's error, measured here before 2.18 may make it a default
  - **Proof:** P-sim under each policy · the scheduler's tests in `tools/test.ps1 fast` · `dotnet run -c Release --project tools/radioprobe -- --latency --from <recording>` under each policy (today: arrival to first step p50 0.48 ms, arrival to motor command p50 6.45 ms) · the two threads' CPU over a 60 s scripted hover, before and after · `tools/replay --summary` of a flight under each policy
  - **Waits:** `r1-measurements` 1.10
- [x] 2.02 [physics-engineer] Put every thread count the sim uses in one host policy: the batch workers, the wake grid's helpers, the plants' helpers and their priorities, the spin budgets, and one hook called at the top of the flight thread, the workers and the wake grid's threads. The core stops reading the machine's core count. Verify: on this laptop the policy gives today's counts and priorities, P-sim passes under the policies for 2, 4, 8 and 16 cores, `worldbench --wakes` passes with 0 stalls under each, a test finds no read of the processor count in the runtime outside the policy's default, and the host block carries the counts.
  - **Who:** O · Standard · S–M · group 2B
  - **Files:** new `sim/Flight/HostThreads.cs`, `sim/Flight/FlightScheduler.cs` (the flight thread's start only), `sim/World/{WakeGridWorker,MapWorld}.cs`, `sim/Wind/WindBatch.cs` ⛓, `app/App/Session/FlightSession.cs` ⛓, `app/App/Plants/PlantField.cs`
  - **As built:** design 5, 6, 8 and 9. Also `sim/Flight/{HostClock,HostState}.cs`, `sim/Wind/{WindField,WakeGridCache}.cs` (the policy read once as the flight's wind is made, and handed on; no wind line), `app/App/Session/HostPacing.cs` (the host's switch `FPV450_THREADS=N`), the four tools' `Program.cs` and `worldbench.csproj`, and the tests. Until 2.03 the policy takes 0 or 1 batch worker and refuses more. 2.01's review is closed here: the policy is carried with the flight; `WindBatch.Sleeps` and two tests hold the parked worker's sleep and its re-check (so 2.18 need not write them); a second thread is refused the one Windows timer; the pacing name's test bites
  - **Risk:** none to results
  - **Proof:** P-sim under each of the four policies · `dotnet run -c Release --project tools/worldbench -- --wakes` under each · the test that scans the runtime for the processor count · a recording hook's calls, one per thread with its role
  - **Waits:** 2.01
- [ ] 2.03 [physics-engineer] Turn the wind worker into one deterministic batch runner for 0 to 3 workers and move the wind onto it: items posted by index, claimed by the workers and the flight thread, results stored by index, reductions by the flight thread in the fixed order. Verify: P-sim passes with 0, 1 and 3 workers and with a seeded seam that scrambles which thread claims which item, the step records are byte-equal across all of them, the allocation probe reads 0 B, and the heavy bench's mean step with one worker is no more than 1.03 times the mean before (an **assumed** tolerance for an interleaved run).
  - **Who:** F · Complex · M · group 2C
  - **Files:** `sim/Wind/WindBatch.cs` ⛓, `sim/Flight/FlightCore.cs` ⛓ (the wind's posting), new tests in `simtests/`
  - **Risk:** bit-identical
  - **Proof:** P-sim with 0, 1 and 3 workers · the scramble test · a byte comparison of the logs · the allocation probe · the heavy bench (`r1-measurements` 1.09), old and new interleaved in one run, with 0, 1 and 3 workers
  - **Waits:** 2.02, and `r2-law-switches` 2.04 and 2.05 (they hold `FlightCore.cs` first)

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: `flight-threads`, each scenario with its evidence. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| **2.18** Park as the Windows default, if the start lag and the hitches are no worse (QA's call, planned as D-137) | qa-engineer · O · Quick · S | the default in `app/App/Session/HostPacing.cs`; the player's start-lag line in `app/App/Session/FlightSessionHost.cs`; the two tests 2.01's review found missing are in, by 2.02 | none to results; timing as measured | on S1 and on W1 and W3 (`r2-weak-pc`), on AC on a quiet machine: the step's start lag p50, p99 and max, a scripted flight's hitch count and steps over 1 ms no higher than Spin's, the two threads under one core together; the case of steps over about 0.39 ms measured on its own, where Park never sleeps and, unlike Spin, never yields; the latency probe's three figures only once the probe is warmed up (they swing by 0.57 ms run to run today); else Spin stays and the report names the figure | 2.02 | 2G · GPU |
