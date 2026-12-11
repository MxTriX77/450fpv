# Tasks: w27-pilot-flight

Every agent runs on Opus at xhigh until 2026-12-15 (Fable is limited). Model numbers are taken at landing: the line's next. Every physics task re-records and audits the goldens it moves (TST-02), and edits `known-red.txt` for the names it turns.

- [ ] 1.1 [physics-engineer] **The storm starts in a burst** (D-172; spec "A thunderstorm flight starts in a burst"). Standard.
  - **Files:** `Runtime/Wind/StormWind.cs` (the read's start), its tests, and the storm golden.
  - **Proof:** the 1,000-seed start test, with the shares over the first 600 s; the storm golden audited.
- [ ] 1.2 [game-developer] **The player's yaw and Calibrate's profile** (D-173; spec "The player's yaw is the pilot's"). Complex.
  - **Files:** `Scripts/Input/Radio/FcSettingsStore.cs` (`PlayerDefault`, format 4, the rows), the Calibrate screen and its tests.
  - The 4UMA yaw PIDs come from the pilot's FpvPrep config, read only. No hardware id goes into the repo.
  - **Proof:** the yaw step (fb `--liftoff-yaw`); the format-3 file test; the screen's rows within Betaflight's ranges; Unity EditMode.
- [ ] 1.3 [physics-engineer] **The class's plant** (D-171; spec "The drone hovers and lifts off where the heavy class does"). Complex.
  - **First, a design note** `docs/reviews/w27-propulsion.md`: the prop (photo T's two blades against the class's benches), the winding and the pack, each with its source, and the expected hover per cargo.
  - **Then:** `w26-aero-validation` 1.1, 1.2, 1.4, 1.7 and 1.8 as that change's tasks say, ticked there.
  - **Proof:** the hover and lift-off scenarios; `fb --liftoff-yaw` before and after; every powered golden audited.
- [ ] 1.4 [physics-engineer] **Gusts at the height's own mean** (`w27-gusts.md` design 1). Complex.
  - **Files:** `Wind/WindField.cs`, `CanopyFlow.cs`.
  - **Proof:** `GustTests.TheGustsNearTheGroundPassAtTheHeightsOwnMean` off known-red; `fb --gusts` before and after; K§8.6 re-graded.
- [ ] 1.5 [physics-engineer] **Intermittent gusts** (`w27-gusts.md` design 2). Complex. After 1.4 (the same files).
  - **Files:** `Wind/WindCascade.cs` (new).
  - **Proof:** `GustTests.TheGustsAreIntermittentAtTheArmsSpacing` off known-red; T7 and T9b re-graded; `fb --gusts` before and after.
- [ ] 1.6 [physics-engineer] **Grinding props wear, load and heat their motors** (P47; `w27-prop-damage.md` designs G and E, which land together). Complex. After sockets 1.2 and remedy 1.15 (the same Contact files).
  - **G:**
    - a resting blade bears on soil as a plastic face (q = c·N_c, Prandtl);
    - the groove's memory per rotor (a new log format);
    - `soil.cohesion` drawn within ±30 %.
    - Files: `Contact/ContactModel.cs`, `ContactSpec.cs`, `PropStrikes.cs`.
  - **E:** BLHeli_S's low-rpm duty limit, the zero-cross timeout, restarts with the stall boost, and the stop at the 4th stall until disarm, all read from the source. Files: `Flight/Propulsion.cs`.
  - **Proof:** `PropDamageTests.APropInTheGroundGrindsBeforeItStalls` and `AStalledMotorDrawsTheLowRpmLimit` off known-red; `fb --grind` before and after; the grind's current against the hand's about 64 A on the line's winding.
- [ ] 1.7 [physics-engineer] **A broken blade loads its bearings** (P48; design B). Standard.
  - The unbalance pull reaches MotorShaft's brinell law, plus Lundberg–Palmgren fatigue drawn as `motor.bearing_life`.
  - Files: `Contact/MotorShaft.cs`, `Flight/DamagedRotor.cs`, `Flight/FlightRandom`.
  - **Proof:** `PropDamageTests.ARootBreakLoadsTheBearings` off known-red; `fb --blade-break` before and after.
- [ ] 1.8 [physics-engineer] **The standing line's abrasion** (`w27-tether-abrasion.md`'s verdict).
- [ ] 1.9 [physics-engineer] **A wall cuts the blades back to its face** (P48; design S). Standard. After 1.6 (`PropStrikes.cs`).
  - The bend branch holds only within the blade's elastic flap; past it, the crush branch applies; the slide's pressing force goes through `Breaks`.
  - Files: `Contact/PropStrikes.cs`, `ContactSpec.cs`.
  - **Proof:** `PropDamageTests.AWallCutsTheLeadingBladesBackToItsFace` off known-red; `fb --strike-one wall 10 1` and `--strike-rates` before and after.
- [ ] 2.1 [qa-engineer] **Review** against the scenarios. Each test is mutated once to see it fail (TST-06), and each golden audit is read case by case.
- [ ] 2.2 [orchestrator] **The build:** `tools/build_latest.json` describes it, the pilot's build is made, and the ledger rows P47–P54 carry their status.
