# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing task is 9.1. One fresh agent per unit (D-029).

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group. "O (interface F)": the interface is in this change's `design.md`, written on Fable; Opus applies it and hands back if a case does not fit.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r2-app-seams--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) and opens its PR into that branch. "The base" is the frozen baseline of `r1-test-loop` 1.01.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Each Standard unit gets one QA pass** before its PR merges; 2.43, the Complex unit, gets a code review and a plan-conformance review by fresh agents (D-034). Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `app/` = `unity/Assets/_Project/Scripts/` · `editor/` = `unity/Assets/_Project/Editor/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07). When the pilot plays, the unit hands back "paused on GPU".

**P-app**, the proof that the app behaves as before:
- `dotnet test tools/inputtests`
- the app's EditMode tests in batch mode: `& $env:UNITY -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile - | Out-Host` (`tools/test.ps1 editmode` once `r1-test-loop` 1.12 lands), the failures being the frozen baseline's by name and no more
- the smoke test in a fresh build: `450fpv.exe -smoketest -windowed`, with the same `[Smoke] ok` lines as before and zero error lines in its log (GPU)

**P-frames**, the proof that no drawn frame moved (GPU): the smoke run's shots at a fixed seed with the feed's noise off, before and after. Captured twice at the base first: a shot that is byte-stable there must be byte for byte the same; any other must keep its luma and fine-structure measures within its own base-to-base noise, which the handoff states.

## 2. Phase 2 units

- [ ] 2.35 [game-developer] Move the smoke test out of the app's flow into an assembly of its own, cut its walk into steps (the menu, the keyboard flight, the stand flight, the crash, the house, the hills, the leg shots), and give the flow a small driver for it. Verify: the `[Smoke] ok` lines of a run before and a run after are the same as text with the varying figures masked, the smoke log has zero error lines, and the flow file holds no smoke code.
  - **Who:** O · Standard · M · group 2C · U · GPU
  - **Files:** `app/App/AppFlow.cs` ⛓, a new smoke assembly beside it
  - **Risk:** none to the game; the checks must be the same
  - **Proof:** P-app, with the two runs' `[Smoke] ok` lines side by side
  - **Waits:** 2.34
- [ ] 2.36 [game-developer] Put the view interface of the design's decision 4 into the flight scene: the line, the legs, the props, the lens, the plants, the wet look and the map marker implement it, and the scene keeps one list in today's call order. Verify: P-frames holds, the three tests that prove the log is the same with a drawn part on pass, and the app's 46 EditMode tests give the baseline's results.
  - **Who:** O (interface F) · Standard · M · group 2A · U · GPU
  - **Files:** `app/App/FlightScene.cs` ⛓, the views (`app/App/{LegView,PropView,LensView}.cs`, `app/Fiber/FiberView.cs`, the plants' and the marker's view classes), `app/Feed/WetLook.cs`, a new file for the interface
  - **Risk:** look-identical
  - **Proof:** P-frames · P-app
  - **Waits:** `r1-test-loop` 1.01
- [ ] 2.37 [game-developer] Split the flight scene: the camera's field latch and the HUD (the keys' hints, the pause and summary screens) become classes of their own; the scene keeps the pose and the list of views. Verify: as 2.36.
  - **Who:** O · Standard · S–M · group 2B · U · GPU
  - **Files:** `app/App/FlightScene.cs` ⛓, two new files beside it
  - **Risk:** look-identical
  - **Proof:** P-frames · P-app
  - **Waits:** 2.36
- [ ] 2.38 [game-developer] Parse the launch options once into one typed value, with a file in the profile folder as a second source that the command line overrides, and move every reader of the command line to it. Verify: the smoke test passes with its usual flags given on the command line and again given only in the file, the app's EditMode tests give the baseline's results, and a search finds the command line read in the parser alone.
  - **Who:** O · Standard · S–M · group 2E · U · GPU
  - **Files:** new launch-options files in `app/App/`, `app/App/AppFlow.cs` ⛓, `app/App/FlightScene.cs` ⛓, the smoke assembly, and the other files that read the command line (24 in all: 8 player files, 16 editor files, `editor/Build.cs` ⛓ among them)
  - **Risk:** none
  - **Proof:** P-app, the smoke test run both ways · the search for the command line's reads · `Fpv450.Build.Windows` builds
  - **Waits:** `r1-measurements` 1.16, `r2-step-speed` 2.15 (it holds `Build.cs` first), 2.35, 2.37
- [ ] 2.42 [game-developer] Add the app commands of the design's decision 8: a keyboard source fills the frame's set of commands, the features ask the set, and the smoke script gives commands in place of queued key presses. With it, give the flow's, the Play screen's and the Calibrate screen's calibration loads the store's tolerant load, and take the setup screen's rain names from the one mapping. Verify: the app's command tests pass (the view and map keys among them), the smoke test passes with its window behind another, a test finds the keyboard read only in the three listed places, and a calibration file that cannot be read gives its defaults and its reason on each of the three screens.
  - **Who:** O (interface F) · Standard · M · group 2I · U · GPU
  - **Files:** new command files in `app/App/`, the 11 files that read the keyboard (`app/App/{AppFlow,FlightScene,PlayScreen}.cs` ⛓, `app/Feed/NoclipFeed.cs`, `app/Input/{KeyboardFallback,NoclipCamera}.cs`, `app/UI/MapPanel.cs`, `app/World/{GalleryBoot,LightPresets,TestRangeBoot,ViewpointKeys}.cs`), the smoke assembly, and for the two follow-ups `app/UI/{CalibrateScreen,SetupScreen}.cs`
  - **Risk:** none
  - **Proof:** P-app, the smoke test once focused and once behind another window · the keyboard-reads test · the EditMode test of the three calibration loads
  - **Waits:** 2.38, `r2-map-catalog` 2.40
- [ ] 2.43 [physics-engineer] Give the drawn side a read-only flight readout: one interface in the sim core with exactly what the plants, the pieces, the lens and the line's view read, each member's thread rule stated; pass it to the views in their context; make the session's flight core internal, with the test and smoke assemblies named as friends in one place. Verify: the three tests that prove the log is the same with a drawn part on pass, P-sim passes, the app's assembly holds no read of the flight core and does not compile with one, and P-frames holds.
  - **Who:** F · Complex · M · group 2J · U · GPU
  - **Files:** a new interface file in `sim/Flight/`, `app/App/Plants/*`, `app/App/LensView.cs`, `app/App/FlightScene.cs` ⛓, `app/App/Session/FlightSession.cs` ⛓ (the core's access and the friends list)
  - **Risk:** bit-identical (access paths only; no step code changes)
  - **Proof:** P-app · P-frames · `dotnet run -c Release --project tools/flightbench -- --golden` and `-- --floor` · `tools/test.ps1 full` against the baseline by name · a planted read of the core from a view, shown not to compile and reverted
  - **Waits:** `r2-flight-threads` 2.02, `r2-law-switches` 2.25, 2.42

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: `app-seams`, each scenario with its evidence. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.

## Quick units beside this change

No change folder covers them (D-033); they are listed so nothing is lost. The orchestrator reads each diff and merges.

| Unit | Who | Files | Risk | Proof | Waits | Group |
|---|---|---|---|---|---|---|
| **2.34** Scripted runs ignore window focus; the guess confirmed first by one run behind another window | game-developer · O · Quick · S | `app/App/AppFlow.cs` ⛓ or an Input System settings asset | none | the smoke test passes with its window behind another; if the guess is wrong, the report says what failed and nothing is merged | `r1-test-loop` 1.01 | free slot · U · GPU |
| [x] **2.44** One JSON store with a tolerant load; one rain mapping (merged, PR 294). Its follow-ups are in 2.42 here and in `r2-law-switches` 2.25: the calibration store's four callers still use its throwing load, and the session and the setup screen keep rain mappings of their own | game-developer · O · Quick · S | `app/App/Session/FlightChoices.cs`, `app/App/QualityPreset.cs`, `app/Input/Radio/{CalibrationStore,FcSettingsStore,JsonStore}.cs` | none | `dotnet test tools/inputtests`; old files still load | nothing | free slot |
