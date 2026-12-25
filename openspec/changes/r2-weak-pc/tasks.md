# Tasks

Task ids are the unit ids of the refactor's plan (D-130, D-179), so they are not consecutive. One fresh agent per unit (D-029).

- **Who:** owner role · model (**F** Fable 5.2 high, **O** Opus 5.6 xhigh, D-178) · size (**S** half a day or less, **M** two days or less).
- **Branches:** each unit branches `unity/<its role's prefix>/physics-integration-2--<unit>` from the physics line (`unity/physics/physics-integration-2--w26-close`) and opens its PR into it.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back. D-181's fenced files belong to the physics work until the golden re-record.
- **Marks:** **U** needs Unity, one at a time · **GPU** needs the pilot away, AC power and the power mode printed (PLT-07) · ◇ runs only if its condition holds.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `app/` = `unity/Assets/_Project/Scripts/` · `settings/`, `shaders/`, `editor/` = the same under `unity/Assets/_Project/`.
- **The step's own cuts** are in `r2-flight-threads` (2.01, 2.02, 2.18) and `r2-step-speed` (2.50, 2.51, 2.07 to 2.10, 2.13); gate W needs them.

## 1. The lane

- [x] 1.19 [qa-engineer] The profile switches: `-Profile S1|W1|W2|W3` in the player bench, the player's copy with its job-worker count, and every result printing what the player saw. Verify: a dry run prints the four profiles' lines; S1 is today's bench.
  - **Who:** O · S
  - **Files:** `tools/bench_farmland.ps1`, new `tools/bench_profile.ps1`
- [ ] 1.20 [qa-engineer] The step on model 124: `flightbench --bench heavy-step`, the same with `--no-cell`, `--bench`, `worldbench --bench` and `--wakes`, and one model-124 player log's phases. Re-base the heavy bench's share gate (set on model 109). Verify: two runs agree; the page names each phase's mean, p50, p99 and max by stretch.
  - **Who:** O · S · a quiet machine
  - **Files:** `tools/flightbench/FarmlandLineCase.cs` (the share gate only), a page in this change
- [ ] 1.21 [qa-engineer] The existing model-124 player on S1, W1, W2 and W3, then one lever off at a time on W3. Verify: each profile twice, the two runs agree; the adapter and the mask are the profile's.
  - **Who:** O · M · GPU
  - **Files:** none (a page in this change; the results stay local)
- [ ] 1.22 [tech-artist] The flight bench: GPU time per pass in the flight view on each play map, fields drawn and skipped, bytes allocated a frame and collections in flight (`r0-safety-net` 4.1, with 1.16). Verify: PLT-07's protocol; two runs agree.
  - **Who:** O · M · U · GPU
  - **Files:** `app/App/FarmlandBench.cs`, `tools/bench_farmland.ps1`
- [ ] 1.23 [game-developer] The load bench: start to menu, menu to flyable per map, restarts, memory growth, frames over 40 ms in the first 10 s (`r0-safety-net` 4.2). Verify: two runs agree on each profile.
  - **Who:** O · M · U · GPU
  - **Files:** new `tools/bench_load.ps1`, the app's bench hooks

## 2. The cuts outside the step

- [ ] 2.52 ◇ [game-developer] No managed allocation a frame in flight, app side: each site 1.22 names. Verify: 1.22's bytes a frame and collections in flight go to 0. **If** 1.22 finds any.
  - **Who:** O · S per site
- [ ] 2.53 [tech-artist] Depth priming on the scene renderer: the opaque pass shades each pixel once against the depth the SSAO prepass already lays. Verify: the stills' exact cases byte-equal on the test range, the farmland's views, a storm view and a grass close-up; the frame's gain on W2. Not merged if it does not gain.
  - **Who:** F · M · U · GPU
  - **Files:** `settings/URP-High-Renderer.asset`, the lit shaders' depth passes, the render pin's one line
- [ ] 2.54 ◇ [tech-artist] The scene's rows cut toward what the field reads, the columns kept. Verify: fine structure along and across on the feed card inside the noise floor; the Godot still A/B unchanged. **If** W2 still misses after 2.53; else dropped. If it shows, it is a named drop or dropped.
  - **Who:** F · M · U · GPU
  - **Files:** `app/Feed/{FeedSettings,FpvCamera}.cs`
- [ ] 2.55 ◇ [tech-artist] Coarser shading in the lens's minified periphery, behind a capability gate. **If** 2.54's result leaves W2 short.
  - **Who:** F · M · U · GPU
  - **Files:** `app/Feed/FpvCamera.cs`, a renderer feature

## 3. Load

- [ ] 3.15 [tech-artist] Pipeline states warmed at load, in place of the empty library. Verify: 1.23's frames over 40 ms in the first 10 s on W3, before and after; pixels identical.
  - **Who:** F · M · U · GPU
  - **Files:** `app/Feed/PsoLibrary.cs`, `editor/Build.cs`

## 9. Closing

- [ ] 9.1 [qa-engineer] Gate W's page: the lane again on the gate's build, before and after, per profile, and a review against the spec scenarios.
