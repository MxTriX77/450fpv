# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing task is 9.1. One fresh agent per unit (D-029).

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r2-render-seams--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) and opens its PR into that branch. "The base" is the frozen baseline of `r1-test-loop` 1.01.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Each Standard unit gets one QA pass** before its PR merges; 2.47, the Complex unit, gets a code review and a plan-conformance review by fresh agents (D-034). Every handoff pastes its commands and their output.
- **Paths:** `app/` = `unity/Assets/_Project/Scripts/` · `shaders/` = `unity/Assets/_Project/Shaders/` · `settings/` = `unity/Assets/_Project/Settings/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07). When the pilot plays, the unit hands back "paused on GPU".
- None of these units shares a file with the sim's lanes: each takes any free slot and queues for the GPU.

**P-look**, the proof that no drawn pixel moved (GPU): `FeedCapture.Stills`, `FeedCapture.Lens`, `WetStills` and the map stills, before and after, byte for byte. They are captured twice at the base first: where a still is not byte-stable there, its luma and fine-structure measures stand in, with the noise floor stated.

## 2. Phase 2 units

- [ ] 2.45 [tech-artist] Give every lit shader one keyword include in place of its hand-copied URP lines, each shader's keyword set unchanged, and put the surface law's include-order rule in one test. Verify: the shader report's variants after stripping are the same for every shader in a build before and a build after, P-look holds, the order test passes on every shader that pulls the surface law and fails on a planted wrong order, and a search finds no hand-copied URP keyword line left in a lit shader.
  - **Who:** O · Standard · M · group 2H · U · GPU
  - **Files:** `shaders/*.shader`, `shaders/Wet/*`, `unity/Assets/Farm_land/Shaders/*` (the pack's own three, committed), two new includes in `shaders/`, the order test in the EditMode tests
  - **Risk:** the look bit-identical
  - **Proof:** `python tools/shader_report.py` on the two build logs, shader by shader · P-look · the order test and its planted failure
  - **Waits:** `r1-build-time` 1.13
- [ ] 2.46 [tech-artist] Capture today's order of the scene's extra passes in a rain flight with dust and write it down in this change's folder; then give them one owner: a renderer feature that holds that order and the rule for which cameras get the passes, with the two static camera hooks removed. Verify: the written order names each pass and its camera, a rain-and-dust still is byte for byte the same before and after, P-look holds, and a search finds no other hook on the camera's rendering for a scene effect.
  - **Who:** F · Standard · M · group 2I · U · GPU
  - **Files:** a new renderer feature in `app/Feed/`, `app/Feed/WetLook.cs`, `app/App/Plants/PlantPiecesView.cs`, the renderer assets in `settings/` ⛓, `app/Feed/Editor/FeedSetup.cs`, the note `openspec/changes/r2-render-seams/scene-pass-order.md`
  - **Risk:** the look bit-identical
  - **Proof:** the captured frame's pass list before and after · the rain-and-dust still · P-look
  - **Waits:** `r1-build-time` 1.13, `r2-app-seams` 2.36
- [ ] 2.47 [tech-artist] Make the lens layer one slot for optical layers ahead of the sensor: the passes that write the pre-sensor layer are a list scheduled in one place, and the field pass keeps its one lens mix with no new keyword. The ported chain is not touched. Verify: `FeedCapture.Stills` and `FeedCapture.Lens` are byte for byte the same, dry and wet, `dotnet test tools/feedtests` passes, the unit's diff of `Feed.shader` holds lines of passes 3 and 4 only, the shader report shows the feed shader's variants unchanged, and the per-pass GPU times of `r1-measurements` 1.16 are within its own run-to-run tolerance before and after.
  - **Who:** F · Complex · M · group 2J · U · GPU
  - **Files:** `app/Feed/{FeedFeature,FeedOutput,FpvCamera}.cs`, `shaders/Feed.shader` (passes 3 and 4 only)
  - **Risk:** the look bit-identical, dry and wet
  - **Proof:** P-look · `dotnet test tools/feedtests` · `git diff` of `Feed.shader` · `python tools/shader_report.py` on the two build logs · `pwsh tools/bench_farmland.ps1` before and after
  - **Waits:** `r1-measurements` 1.16

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: `render-seams`, each scenario with its evidence. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.
