# Proposal: r2-flight-threads

**Owner:** physics-engineer. **Also building:** qa-engineer (the default's measurement, 2.18). **Reviewers:** qa-engineer, and a fresh code review and plan-conformance review per unit (D-034). **Tier:** Complex (D-033); 2.01 and 2.03 are Fable's, 2.02 is Opus's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 1: the physics as fast as each kind of hardware allows, without losing quality; goal 3: a starting ground for phones) and the hardware they named for it: phones from the iPhone 11 up, with the full physics on each, and laptops weaker than this one; VISION.md §3 (it must run smoothly). **Requirements:** PLT-04, INP-04.

## Why

Two of the sim's threads hold a full core each for the whole flight, whatever a step costs: the flight thread never sleeps at 1 kHz, and the wind worker spins between its batches (measured in the running game: 99.6 % and 96.9 % of a core). Nothing else in the step uses a third core, and the core reads the machine's core count itself in two places. On the weakest phone the pilot named, which has two fast cores, the two spinning threads would take both and leave the picture the slow ones. On a four-core laptop they crowd the frame. On this laptop in its quiet power mode they compete with the frame for the power budget.

## What Changes

- **Pacing becomes the host's policy** (unit 2.01): **Spin**, today's behaviour and the default, or **Park**, a precise wait until shortly before the step and a spin for the last tens of microseconds only. The wind worker spins only while a batch runs.
- **One place decides the sim's threads** (2.02): the batch workers, the wake grid's helpers, the plants' helpers and their priority, the spin budgets, and one hook where the host sets a thread's priority or core. The core stops reading the machine's core count.
- **One deterministic batch runner** (2.03): the wind worker's claim protocol made general, for 0 to 3 workers. The wind moves onto it first. Any worker count, zero included, gives the same bits.
- **Park as the Windows default, by measurement only** (2.18, Quick, beside this change): if the stick-to-motor latency and the hitches are no worse.

## Non-goals

- No physics result changes: the model stays 109 and no golden is re-recorded. Pacing and thread counts change when a step runs, never what it computes.
- No Batch policy (several steps per wake-up): it changes what a hitch is, and it is left to the port.
- No log format step: the host block of log format 73 (`r1-measurements` 1.07) already holds the pacing and the worker counts. These units fill them.
- No thread is pinned on Windows. The hook is there; a phone's affinity and quality-of-service calls are the port's.
- The line's and the contacts' work is not moved onto the runner here. That is `r2-step-speed` (2.08, 2.14).
- The wake grid's fixed rebuild deadline does not change. It is measured under each policy.
- The plants' helpers keep today's count and priorities. Changing them is `r2-step-speed` 2.19 ◇, and only if the rain-session A/B names them.

## Capabilities

### New Capabilities

- `flight-threads`: how the sim's threads are paced, counted and fed with work: the pacing policy, the one thread policy and its hook, and the deterministic batch runner.

### Modified Capabilities

None. `step-budget`'s two requirements (the player measures its own steps; a late flight never builds growing lag) hold as written under either pacing.

## Impact

- **New:** `HostThreads.cs` in the sim's `Flight/` folder; a precise wait beside the host clock, with its Windows implementation beside the session's timer period; the runner's determinism tests.
- **Changed:** `HostClock.cs`, `FlightScheduler.cs`, `WindBatch.cs` (it becomes the runner), `FlightCore.cs` (the wind's posting), `WakeGridWorker.cs`, `MapWorld.cs`, `FlightSession.cs`, `PlantField.cs`, `LatencyTest.cs`.
- **Decisions:** the pacing default is recorded after 2.18 (planned as D-137).
- **Branches:** the units branch from the build branch and open their PRs into it, and this change lives there too (D-131).
