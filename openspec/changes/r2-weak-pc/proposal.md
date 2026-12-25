# Proposal: r2-weak-pc

**Owner:** qa-engineer (the profiles, the lane, the gate's page). **Also building:** tech-artist (the flight bench, the picture cuts), game-developer (the load bench, the app's allocations), physics-engineer (the step units, which live in `r2-flight-threads` and `r2-step-speed`). **Reviewers:** qa-engineer. **Tier:** Complex (D-033); the units marked F are Fable's, the rest Opus's (D-178).
**Motivated by:** D-179, the pilot's word of 2026-12-25 (the game runs better on weaker PCs, with no physics fidelity, look or feed quality lost; measure first), continuing D-130 and D-162; VISION.md §3 ("the game should run smoothly 60fps+ on most computer"). **Requirements:** PLT-02, PLT-04, PLT-05, PLT-06, PLT-07.

## Why

The refactor's plan of 2026-12-02 measured one machine in one state. Twelve of its 87 units are in the line; its speed lane has not started, and its shares are stale after models 110 to 124 (in the heavy case's start the stems the parts push are now 38 % of the step, the fiber line 17 %). Nothing yet says what "a weaker PC" is in numbers, so no cut can be shown to help one.

## What Changes

- **Three profiles** make this laptop stand for a weaker one, per process and with no Windows setting changed (D-180): W1 four threads, W2 the built-in GPU, W3 both with the step read at 0.70 of this laptop's core.
- **A short serial measurement lane** runs before any cut: the step on model 124, then the existing player on S1, W1, W2 and W3, then one lever off at a time on W3.
- **Bars** for the gate profile W3, and the flight view's frame bar counted in fields (D-182).
- **The benches the lane lacks:** GPU time per pass in the flight view on each play map, and load time (brought forward from `r0-safety-net` 4.1 and 4.2).
- **Cuts outside the step:** the app's allocations in flight, depth priming, warmed pipeline states, and, only if W2 still misses, the scene's rows and the periphery's shading rate.
- **Gate W:** the build after the w27 physics, the golden re-record and the merge to trunk carries the cuts, with one page of numbers before and after.

## Non-goals

- No physics result changes: every sim unit is bit-identical or not merged (D-181).
- No lower look tier here. A weaker tier is `r3-look-tiers`, written only if the identical cuts leave W3 short, and each of its drops is named for a look gate the pilot accepts.
- No phone work: iOS is on hold.
- No Windows setting is changed by any profile, and no clock cap is used.
- The step's own cuts stay where they live: pacing and threads in `r2-flight-threads` (2.01, 2.02, 2.18), the stems and the line in `r2-step-speed` (2.50, 2.51, 2.07 to 2.10, 2.13).

## Capabilities

### New Capabilities

- `weak-pc-profiles`: the three profiles, what each stands for, the bars, the lane and gate W.

## Impact

- `tools/bench_farmland.ps1`, a new `tools/bench_profile.ps1`; `app/App/FarmlandBench.cs` and the flight bench; `settings/URP-High-Renderer.asset` and the lit shaders' depth passes; `app/Feed/{PsoLibrary,FeedSettings,FpvCamera}.cs`; `editor/Build.cs`.
- While w27 runs, no unit here touches the files D-181 fences.
