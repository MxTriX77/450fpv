# Proposal: r1-measurements

**Owner:** physics-engineer. **Also building:** qa-engineer (the player A/B, 1.05), tech-artist (GPU time per pass, 1.16), game-developer (the Windows host's readings, 1.10). **Reviewer:** qa-engineer. **Tier:** Standard (D-033); 1.04 and 1.11 are Fable's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 1: the physics as fast as each kind of hardware allows, without losing quality) and the hardware they named for it: phones from the iPhone 11 up, and laptops weaker than this one; VISION.md §3 (it must run smoothly on this machine) and §4 (the log must say what happened in the physics). **Requirements:** PLT-04, PLT-07, LOG-01, LOG-04.

## Why

The physics falls behind real time in some of the pilot's flights, and the log cannot say why: in one flight 13,917 of 84,334 steps took over 1 ms. The physics audit replayed those flights and found the step's own work the same as in the fast flights, with the slowdown beside the step: either what else ran, or the machine's state, and a log records neither. Phase 2's speed-ups also need two things that do not exist: a heavy case anyone can run, and a bench in the player's own compiler.

## What Changes

- **Per-phase step timing in the core** (unit 1.04): always compiled, switched at run time, on in the player. The lag tool reads the same marks instead of patching source text.
- **The header's bytes pinned** (1.02, Quick, beside this change): a test that fails on any change to the log header, for the golden setups and one full pilot setup per map.
- **The log explains its own timing** (1.07, with 1.10 Quick beside): the phase histograms and one host block (power source, power plan, power mode, CPU clock, the flight thread's CPU time, pacing, worker counts). **Log format 72 → 73.** Step records stay bit-identical and a format-72 flight still replays.
- **The rain-session A/B** (1.05): a scripted matrix in the player that finds which condition reproduces the slowdown, or closes it as that session's machine state. One page.
- **The heavy case as a scripted bench** (1.09): a start in grass and a low pass along buildings on a long line, so every later speed claim has a public target, read against this laptop's budgets and against the floor phone's (D-130).
- **Simbench** (1.11): a small headless player that runs the goldens, replays a folder of logs and runs the heavy bench in the player's compiler.
- **The floating-point contract set and scanned in every build** (1.14): no fused multiply-add can reach the sim's compiled code unseen.
- **GPU time per pass in the flight view** (1.16): the frame's cost seen, where today it is inferred.

## Non-goals

- No physics result changes: the model stays 109 and no golden is re-recorded. The header's pin moves once, by the new entries only.
- No speed-up of the step. That is phase 2, which needs these measurements first.
- No change to pacing or threads: the host block reports today's values.
- No second log format step in this phase.
- Simbench is built for Windows x64 only, and no phone build is made. The same target becomes the on-device check when the port starts, for iPhone and Android both (D-130).
- The known start fault in Rain and Severe rain (some headings throw at the first step) is not fixed here; 1.05 flies a heading that starts.
- PLT-02's and PLT-04's wording does not change here. QA proposes that after 1.16 and 1.11.

## Capabilities

### New Capabilities

- `flight-measurements`: the measuring tools around the flight core: the scripted heavy bench, simbench, the scan of the compiled floating-point code, and the player's own measurement runs.

### Modified Capabilities

- `step-budget`: adds the split of each step's time by phase. The build branch holds this capability since `p7h-step-budget` was archived there; the trunk does not hold it yet. The delta only adds a requirement.
- `physics-log`: adds the host block and the phase histograms of log format 73, and the pinned header. It is still a delta of the open change `p6-flight-core`. The delta only adds requirements.

## Impact

- **New:** a host-state interface in the sim core, `Fpv450.Build.SimBench` and `unity/Assets/_Project/Scripts/SimBench/`, `tools/hygiene/fma_scan.py`, a header pin test, the A/B report in this change's folder.
- **Changed:** the flight core, the fiber line and the prop strikes (clock marks only), the log format, header and reader, `tools/replay`'s summary and `--record`, flightbench's replay-step and farmland line cases, `tools/lagprobe` (its source patcher goes), `Build.cs`, `FlightSession.cs`, the farmland bench and its script, `docs/environment.md`.
- **Log format:** 72 → 73. Tools read both.
- **Branches:** the units branch from the build branch and open their PRs into it; this change's planning files and the A/B report are on the trunk (D-131).
