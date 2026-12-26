# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing tasks are 9.x. One fresh agent per unit (D-029). ◇ marks a conditional unit: it runs only if its trigger holds.

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r2-step-speed--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) and opens its PR into that branch. "The base" is the frozen baseline of `r1-test-loop` 1.01.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Bit-identical or not merged.** Every unit below proves P-sim; P-step shows its gain.
- **Each Complex unit gets two fresh-agent reviews** before its PR merges: a code review and a plan-conformance review (D-034). Each Standard unit gets one QA pass. Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` · `editor/` = `unity/Assets/_Project/Editor/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07). When the pilot plays, the unit hands back "paused on GPU".

**P-sim**, the proof that no result moved:
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `dotnet run -c Release --project tools/flightbench -- --floor`
- `dotnet run -c Release --project tools/worldbench -- --golden`
- `tools/test.ps1 full` (`dotnet test tools/simtests -c Release` until `r1-test-loop` 1.06 lands): the failures are the frozen baseline's list by name and no more
- `tools/replay` on the newest local flight logs, exit 0 (the logs stay where they are and are never named)

**P-step**, the proof of a gain: `dotnet run -c Release --project tools/flightbench -- --replay-step <log> --phases` and the heavy bench of `r1-measurements` 1.09, old and new **interleaved in one run**, with the machine's load printed; from 1.11 on, the same in simbench. Shares and ratios are compared, not absolute microseconds. "Not worse" is a new mean of no more than 1.03 times the old.

## 2. Phase 2 units

- [ ] 2.07 [physics-engineer] Cut the line's contact pass into three stages: gather the segment and shape pairs to ask, ask the world, apply the answers in the fixed order. Verify: P-sim passes and P-step is not worse.
  - **Who:** F · Complex · M · group 2B
  - **Files:** `sim/Tether/FiberContacts.cs` ⛓, `sim/Tether/FiberLine.cs` ⛓ (the call site)
  - **Risk:** bit-identical
  - **Proof:** P-sim · P-step
  - **Waits:** `r2-law-switches` 2.04
- [ ] 2.08 [physics-engineer] Run the line's asks in batches on the batch runner, answers stored by index and applied by the flight thread in the fixed order. Verify: P-sim passes with 0, 1 and 3 workers with byte-equal step records, and P-step shows the line's prepare phase cheaper with one worker than before.
  - **Who:** F · Complex · M · group 2D
  - **Files:** `sim/Tether/FiberContacts.cs` ⛓, `sim/Tether/FiberLine.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim with 0, 1 and 3 workers · P-step
  - **Waits:** `r2-flight-threads` 2.03, and 2.07
- [ ] 2.09 [physics-engineer] Stop the line asking what did not change: keep a shape's geometry with the near list, and keep last step's answer for a segment and a shape that are both bit for bit where they were. Each memo gets a switch for its differential test. Verify: P-sim passes, each memo's differential test gives the same bits on and off, and P-step shows each item's gain alone.
  - **Who:** F · Standard · M · group 2E
  - **Files:** `sim/Tether/FiberContacts.cs` ⛓ only, and its differential tests in `simtests/`
  - **Risk:** bit-identical
  - **Proof:** P-sim · the differential tests · P-step, each item A/B'd alone, with the world-query counts a step before and after (160 shape contacts and 116 geometry reads before)
  - **Waits:** 2.08
- [ ] 2.10 [physics-engineer] Take the line's node wind and drag as one batch over arrays, with each point's operations in the same order as today. Verify: P-sim passes and P-step shows the line's loads phase cheaper.
  - **Who:** F · Standard · M · group 2E
  - **Files:** `sim/Tether/FiberLine.cs` ⛓ (the loads), `sim/Wind/WindField.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim · P-step
  - **Waits:** `r2-law-switches` 2.06, and 2.08
- [ ] 2.11 [physics-engineer] Run the cuts' pass only for the sections whose inputs changed, with every draw made in the same order as before. Verify: P-sim passes, `flightbench --cuts 40` passes with the same figures as before, and P-step shows the cuts' time down.
  - **Who:** F · Standard · S–M · group 2F
  - **Files:** `sim/Tether/{FiberCuts,FiberLine}.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim · `dotnet run -c Release --project tools/flightbench -- --cuts 40` before and after · P-step
  - **Waits:** 2.10
- [ ] 2.12 [physics-engineer] Ask the wind's ground samples in one batch a step. Verify: P-sim passes and P-step is not worse, with the ground-sample calls a step before and after (13 before).
  - **Who:** F · Standard · S–M · group 2F
  - **Files:** `sim/Wind/WindField.cs` ⛓, `sim/Flight/FlightCore.cs` ⛓ (the wind frame)
  - **Risk:** bit-identical
  - **Proof:** P-sim · P-step
  - **Waits:** 2.10, 2.14
- [x] 2.13 [physics-engineer] Establish whether the stems' cache is a pure acceleration structure; if it is, build it ahead on a worker and swap it in at a fixed step; if it is not, stop and report why. Verify: P-sim passes, and in the heavy bench's grass stretch the stems on the parts are at p99.9 under 200 µs; or the report shows why the cache cannot be proven pure and nothing is merged.
  - **Outcome:** stopped at its first step. The cache behaves as pure in every flight flown and cannot be shown pure: design decision 17 names the three places that feed a result. No code changed.
  - **Who:** F · Complex · M · group 2D
  - **Files:** `sim/Contact/{PartStems,PropStems,PropStrikes}.cs`
  - **Risk:** it must be bit-identical, or it is dropped
  - **Proof:** the purity argument, with the test that backs it · P-sim · P-step on the grass stretch, with the stems' p50, p99 and p99.9 before and after
  - **Waits:** `r2-law-switches` 2.05
- [ ] 2.14 [physics-engineer] Run the contact sweeps and the rotors' rays in batches on the batch runner, applied in the fixed order. Verify: P-sim passes with 0, 1 and 3 workers with byte-equal step records, and P-step is not worse with one worker.
  - **Who:** F · Standard · S–M · group 2D
  - **Files:** `sim/Contact/ContactModel.cs` ⛓ (its sensing), `sim/Flight/FlightCore.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** P-sim with 0, 1 and 3 workers · P-step
  - **Waits:** `r2-flight-threads` 2.03, and `r2-law-switches` 2.05
- [ ] 2.15 [game-developer] Build the player with the C++ compiler configuration Master and measure it alone. Verify: simbench's goldens print the same hashes, the fused multiply-add scan passes, and the report gives the heavy bench's step times and the build's time before and after.
  - **Who:** O · Standard · S · group 2C · U
  - **Files:** `editor/Build.cs` ⛓
  - **Risk:** bit-identical
  - **Proof:** simbench's golden and heavy-bench runs before and after · `python tools/hygiene/fma_scan.py` on both builds · the two builds' wall times
  - **Waits:** `r1-measurements` 1.14
- [ ] 2.16 [physics-engineer] Turn null and bounds checks off and inlining on in the measured loops only: the wind, `DetMath`, the chain, the world's queries, the shape math and the stems; the tools keep every check. Verify: simbench's goldens print the same hashes after each of the two steps, P-sim passes, and the heavy bench's step times are reported before and after each step.
  - **Who:** F · Standard · M · group 2G · U
  - **Files:** attributes on the hot types in `sim/**`, new `Il2CppSetOptionAttribute.cs` in the sim core
  - **Risk:** bit-identical. **A bug in those loops shows in the player as memory corruption, not as an exception;** the tools keep every check
  - **Proof:** simbench before and after each step · P-sim · the fused multiply-add scan
  - **Waits:** 2.09, 2.11, 2.12, 2.13, 2.14, 2.17
- [ ] 2.17 [physics-engineer] Let a flight reach its world without interface dispatch: `FlightWorld` holds the sealed map or floor world directly, and a wrapped world keeps the interface path. Verify: simbench's goldens print the same hashes, a replay through a wrapped world matches bit for bit, and the heavy bench's step times are reported before and after.
  - **Who:** O · Standard · S · group 2F · U
  - **Files:** `sim/Flight/FlightWorld.cs`
  - **Risk:** bit-identical
  - **Proof:** simbench before and after · P-sim · `flightbench --replay-step <log> --phases` (it flies a wrapped world)
  - **Waits:** 2.15, 2.48
- [x] 2.50 [physics-engineer] Cut the steady cost of the stems the parts push (D-179, `r2-weak-pc`). First a scratch probe, never committed, splits the phase into the shape pass, the cache scan, the bend loop and the cache rebuild; then the largest part is cut with the same stems made active in the same order. Stop with a report if no part is worth more than a tenth of the phase. Verify: every pinned hash equal, base against head (the heavy start's records included); `flightbench --contact-cost 10 5` alternated three times shows the phase's mean and p99.
  - **Who:** F · Complex · M
  - **Files:** `sim/Contact/PartStems.cs` only (`PropStems.cs` if the begin phase's share is taken too); every member keeps its name (the class is a partial with `PropStrikes.cs`, which w27 holds); the unit's own test, `simtests/PartStemCellTests.cs`
  - **Risk:** bit-identical, or not merged. Two earlier attempts did not pay: read `w16-plants-in-the-air`'s design first
  - **Proof:** measured 2026-12-25: the phase is 38.1 % of the heavy start's mean step and 163 µs of its p99
  - **Waits:** nothing
- [x] 2.56 [physics-engineer] Close the three places where the parts' stems' cache can miss a stem its parts then meet (design decision 17), so that it is pure by construction: a model step behind `ContactSpec.StemsHeld` (header entry 57). Verify: `StemsHeldTests` fly the same bits with the cache rebuilt every step, at half the refresh, taken 1, 4 and 16 steps late, and 0.05 and 0.3 m wider and lower; on the constructed misses the switch off differs; with it off every golden and pin is as before, and with it on each that moves is audited.
  - **Outcome:** design decision 18. No golden moves.
  - **Who:** O · Standard · M
  - **Files:** `sim/Contact/{PartStems,ContactSpec}.cs`, `sim/Log/{LogHeader,LogFormat}.cs`, `simtests/StemsHeldTests.cs`, the header pins
  - **Risk:** a model step: a result moves where a contact with a stem was missed
  - **Proof:** the purity tests with their constructed misses · the goldens' audit · the cost's ratios (design decision 18)
  - **Waits:** 2.13
- [ ] 2.51 [physics-engineer] Compute once a step what does not change between the four contact passes (D-179). Verify: every pinned hash equal, base against head; `flightbench --contact-cost 10 5`: the contact phase.
  - **Who:** F · Complex · M
  - **Files:** `sim/Contact/ContactModel.cs` (`Step`, `Forces`)
  - **Risk:** bit-identical, or not merged
  - **Proof:** measured 2026-12-25: the passes add 17.5 of the heavy start's 200.9 µs
  - **Waits:** w27 and the golden re-record (D-181's fence)
- [ ] 2.19 ◇ [tech-artist or physics-engineer, by the finding] Act on the rain-session A/B's finding, by the design's decision 13: the rain's drawing (tech-artist), the plants' helpers (physics-engineer), or nothing in code. Runs only if `r1-measurements` 1.05 names a cell. Verify: the A/B's matrix flown again shows that cell's step p50 under 2 times its neighbour's; or the finding closes with no code and the report says so.
  - **Who:** the finding's owner · O · Standard · by the finding · group 2G · GPU
  - **Files:** by the finding, named when it is known
  - **Risk:** named when the finding is known; the look unchanged, or the change named
  - **Proof:** 1.05's matrix again, each run's "[Flight] … step times" line and power mode pasted
  - **Waits:** `r1-measurements` 1.05 and 1.16

## 9. Close

- [ ] 9.1 [user-review] Gate R2 (D-130), a smoother flight: update the build pointer once 2.16, 2.19 ◇ and `r2-flight-threads` 2.03 and 2.18 are in, and the pilot flies the build. Verify: the report shows the heavy bench in simbench against the bar (p99 ≤ 0.80 ms, p50 ≤ 0.30 ms) and against the warm line (p99 ≤ 0.55 ms), each marked as derived, with the distance to PLT-04's 300 µs; a new flight's summary prints its phase times, its host block and its pacing; the pilot is told how PLT-02's flight-view row is read (planned as D-135); and the pilot's notes are recorded in `docs/pilot-questions.md` or the ledger.
- [ ] 9.2 [qa-engineer] Review against spec scenarios: `step-speed` and the `step-budget` delta, each scenario with its evidence. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| [x] **2.48** A wrapped world answers its wires: `FlightWorld.WirePoints` reads the terrain's map it holds, not the query's type (a follow-up of `r1-measurements` 1.04; it has no number in the plan) | physics-engineer · O · Quick · S | `sim/Flight/FlightWorld.cs`, one test in `simtests/` | tools only: the player never wraps its world. Under a wrapper the tools' flights gain the wires they lacked | P-sim; a test that a wrapped world answers the same wire points as the bare one; `flightbench --replay-step <log> --phases` still matches its log bit for bit | nothing (`r1-measurements` 1.04 is merged) | free slot, before 2.17 |
