# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing tasks are 9.x. One fresh agent per unit (D-029).

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/techart/r1-build-time--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) once the rain build is merged into it, and opens its PR into that branch. That merge is "the base commit".
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Each Standard unit gets one QA pass** before its PR merges. Every handoff pastes its commands and their output.
- **Paths:** `app/` = `unity/Assets/_Project/Scripts/` · `settings/` = `unity/Assets/_Project/Settings/` · `shaders/` = `unity/Assets/_Project/Shaders/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07). When the pilot plays, the unit hands back "paused on GPU".

**P-look**, the proof that no drawn pixel moved (GPU): `FeedCapture.Stills`, `FeedCapture.Lens`, `WetStills` and the map stills, before and after, byte for byte. They are captured twice at the base first: where a still is not byte-stable there, its luma and fine-structure measures stand in, with the noise floor stated.

## 1. Phase 1 units

- [ ] 1.08 [tech-artist] Turn off the variant axes nothing draws: light cookies, terrain holes if no terrain has one, unused post-processing variants, and the wet terrain's keyword sets that no terrain turns on. Verify: a scan shows no cookie and no hole in any scene, prefab or terrain, P-look holds, and 1.03's table from one build before and one after shows fewer variants after stripping and no shader with more.
  - **Who:** O · Standard · M · group 1B · U · GPU
  - **Files:** `settings/URP-*.asset` ⛓, `settings/UniversalRenderPipelineGlobalSettings.asset`, `app/Feed/Editor/WetVariants.cs`, `unity/Assets/_Project/Tests/EditMode/WetLookTests.cs`
  - **Risk:** the look bit-identical
  - **Proof:** the scan's output · P-look · `python tools/shader_report.py` on the two build logs · `WetLookTests` in EditMode
  - **Waits:** 1.03
- [ ] 1.13 [tech-artist] Measure the three routes to a cheaper lit variant in one A/B and apply the chosen one: (a) a lower visible-light limit in an embedded copy of URP's config package, (b) the plain Forward path, (c) no cluster light loop in the project's own lit shaders. Verify: the report gives CPU-seconds per variant on `Fpv450/Impostor` before (12.0) and for each route tried, the chosen route is at 2 CPU-seconds or less or is the cheapest that keeps the picture, and P-look holds on the test range, the farmland's 10 views and a rain view.
  - **Who:** F · Standard · M · group 1C · U · GPU
  - **Files:** (a) the embedded URP config package under `unity/Packages/`, or (b) the three renderer assets ⛓, or (c) the lit shaders' pragma blocks in `shaders/`
  - **Risk:** the look bit-identical, expected for (a) and (b); (c) only if the stills prove it
  - **Proof:** `python tools/shader_report.py` on each route's build log · P-look · for (a), the licence check of the design's decision 6 · for (b), the decision entry and the `unity-project` delta before the merge
  - **Waits:** 1.08

## 9. Close

- [ ] 9.1 [user-review] Gate R1 (D-130), a faster build: update the build pointer, and the pilot runs the build script. It needs 1.08 and 1.13 from here, and from `r1-measurements` 1.07, 1.10 and 1.05's report. Verify: the script prints the shader stage's time and the variant report beside the 68 min and 65,327 CPU-seconds measured before, a new flight's summary prints its phase times and host block, and the pilot's notes are recorded in `docs/pilot-questions.md` or the ledger.
- [ ] 9.2 [qa-engineer] Review against spec scenarios: `shader-build-time`, each scenario with its evidence. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| [x] **1.03** The shader variant report and its budget | tech-artist · O · Quick · S | `tools/shader_report.py` and its test, `tools/build_latest.ps1` | none | `python -m pytest tools`; its totals on the audit's two build logs match (10,514 variants, 65,327 CPU-s) | nothing | 1A |
