# Tasks

Each task is its own branch off the build branch (`unity/physics/physics-integration-2--w3-preview`) and its own PR into it (D-131). Order: 1.1, 1.2 and 1.3 at once (no shared files); 1.4 after 1.2's names; 2.1 after all; 2.2 on the pilot's word. Every design goes in `design.md` first, in its own section, every number labelled measured, published, derived or assumed.

## 1. Build

- [x] 1.1 [physics-engineer] **The lens's water at speed and its impacts** (D-144, FEED-13). Fable, Complex. No GPU.
  - Done in design.md 1.1: an impact's splash, its lamella past the glass's edge and the standing water it carries off; the sheet gathering; evaporation. The air's and the manoeuvres' forces were found right against the published thresholds and stand. Left out for want of a published law: receding break-up's satellite drops.
  - Owed before the merge (written with the machine on battery, never built or run): `dotnet test tools/simtests -c Release`, `flightbench -- --golden`, `-- --floor`, `worldbench -- --golden`, `flightbench -- --lens` (the headless table) and `-- --lens-log <log>` on a rain flight.
  - Evidence first: why a drop stays on the lens in forward flight and through sharp yaws and rolls (the shear the model applies at a vertical lens, the adhesion it holds against, the frame forces), shown on recorded rain flights replayed headlessly.
  - Research: air shear on a small protruding lens or dome at 5-30 m/s (boundary layer, stagnation flow on a vertical face), drop shedding under shear (published critical Weber or Bond numbers for drops on glass), drop impact on glass at the relative speed (deposition, spreading, splashing, rebound by the impact Weber and Reynolds numbers), and arrivals on a vertical lens at the camera's 0° uptilt.
  - The pilot's addition: drops that the physics holds stay (small drops resist the shear more, by their size; any other computed cause), and the Severe thunderstorm wets the lens more often by its rate and wind. Both must fall out of the physics, not be added.
  - Fix by the physics, never by tuning; deterministic from the flight's seed, 0 B steady state, bounded drop count; the drops' blur stays the optics' (D-126). The flight unchanged: `flightbench --golden`, `worldbench --golden` identical.
  - Files: the lens's water in the sim (`LensWater` and its spec), its tests; the drawing side (`App/LensView`, `Feed/Core/LensMap`) only if a new kind of water must be drawn (ask the orchestrator first).
- [ ] 1.2 [physics-engineer] **The Severe thunderstorm's wind** (D-146). Fable, Complex. No GPU.
  - Research: published thunderstorm and gust-front wind records (gust factors, the timing of bursts and lulls, their correlation, the turning of the wind), and how a storm's wind stacks on the ambient wind.
  - Design: the storm on top of the chosen wind, inside the pilot's bounds (mean +3 m/s, gusts up to 7 m/s); seeded named streams, every draw logged; the wind field's sheltering, height scaling and the hills unchanged in law.
  - A new model number; every golden with the storm audited case by case; flights without the storm byte for byte. The sim's rain choice renamed with the old name still read (setups and logs).
  - Waits: `r1-measurements` 1.07's merge if it adds a header entry.
  - **Built, not yet proven** (the PC was on battery: nothing was built or run): design 2, the storm in the sim (model 110, header entry 38), its tests and `flightbench --storm` are written and reviewed by reading. The task is ticked when design 2.9's proofs pass (the build, the suite, the goldens, `--storm`, the phase timer, the storm golden's pin and the header's pasted blocks).
- [ ] 1.3 [tech-artist] **Rain in the air** (D-145, VIS-03). Fable, Complex. GPU, on AC, the pilot away.
  - Research: a published rain-rendering method (for example Garg and Nayar's streak model, the drops' appearance by size, distance, exposure and light), the drop spectrum from the flight's rate (as the lens and the extinction use it), the camera's exposure from the feed.
  - The drops carried by the flight's wind at their position; through the analog feed; Sunny draws nothing.
  - Proof: captures in Rain and Severe thunderstorm, hover and forward flight, through the feed; the frame cost on AC.
- [ ] 1.4 [game-developer] **The setup says "Severe thunderstorm"** (D-146). Opus, Quick. The label, the saved string (the old one still loads, through `JsonStore`'s rain names), the summary and the OSD where they name the rain. Waits 1.2's names.

- [ ] 1.5 [physics-engineer] **The lens drawn per flight: bare or coated** (D-147). Fable, Complex. Stacked on 1.1 (PR 310). Research: water-repellent coatings on small camera lenses (silicone and fluoro coatings of the Rain-X kind, factory hydrophobic coatings): static, advancing and receding angles, hysteresis, wear with time, UV and abrasion; how common they are on FPV cameras (assumed and labelled if unpublished). Design in `design.md` (§1.5) first. The lens's spec drawn per flight in the lens's own stream (bare glass, or a coating at a drawn wear), logged and replayable; shedding, impacts and drying follow the drawn angles by 1.1's laws. The flight unchanged.
- [ ] 1.6 [tech-artist] **Steep drops drawn** (D-147, FEED-13). Fable, Complex. `Feed/Core/LensMap` and the lens passes in `Shaders/Feed.shader` take caps at the drawn receding angle up to the coating's (today they reject 90° and over), with the rim's total internal reflection from Snell's law (`lens-drops.md` §8: a drop steeper than 49° at its edge reflects and draws a dark band), never by eye. `App/LensView` passes the flight's drawn angle. GPU proofs owed.
  - **Design:** `design.md` §1.6; hand numbers `tools/feedbench/handcalc/lens_drops_steep.py`.
  - **Coded on battery (2026-12-02): nothing was built or run but the hand calculation.** `Feed/Core/LensMap.cs` (a steep lens's caps held as spheres, `Steep`, `SteepFrom`, `Water`), the Lens pass of `Shaders/Feed.shader` (its `FEED_LENS_STEEP` variant), `Tests/EditMode/Feed/LensMapTests.cs`. With the orchestrator's yes, outside the first fence: `Feed/FeedOutput.cs` (`LensSteep`), `Feed/FpvCamera.cs` (`ShowLens` passes it), `Feed/FeedFeature.cs` (the keyword), `Editor/Stills/RainFields.cs` (the glass image through `LensMap.Water`). `App/LensView.cs` is unchanged: it already builds the map from `LensWater.Spec.RecedingAngle`, the flight's drawn lens once 1.5 lands. Must land before 1.5: until then a coated flight's map throws.
  - **Owed, on AC, in this order** (a Unity run is `& $env:UNITY -batchmode -quit -projectPath unity -executeMethod <method> <its arguments> -logFile - | Out-Host`, with graphics):
    1. `dotnet test tools/feedtests --filter "FullyQualifiedName~LensMapTests"`, then `dotnet test tools/feedtests` (14 map tests, 9 of them new).
    2. `& $env:UNITY -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile - | Out-Host` (the project compiles; `LensMapTests`, `LensLeavesTheFlightTests`, `FpvCameraTests`).
    3. The steep variant's compile: `& $env:UNITY -batchmode -quit -projectPath unity -executeMethod Fpv450.Build.Windows -logFile - | Tee-Object build.log | Out-Host`, then `python tools/shader_report.py build.log --top 0`: `Hidden/Fpv450/Feed` keeps 9 fragment programs (8 before), its Lens pass 2. No standalone `fxc` line exists for a pass that includes URP's library; the build compiles it.
    4. A bare lens byte for byte: `Fpv450.RainFields.Run -log <a rain log> -out <folder>` on this branch and on the build branch before it, with the same log (`dotnet run -c Release --project tools/replay -- --record <log> --rain severerain`); every PNG the same (`fc /b`, or a hash of each).
    5. A coated lens, after 1.5: a rain log whose flight draws a coating (1.5 names how), fresh and worn, then `Fpv450.RainFields.Run -log <log> -out <folder> -dump <map>`: the beads, their dark rings and the glass image beside the dry view, and the same flight on a bare lens beside it.
    6. `Fpv450.Feed.FeedCapture.Lens` (the lens's k1 fit, which this task does not touch: exit 0).
    7. The cost: `Fpv450.Build.TestRange -developmentBuild`, then `unity/Builds/Windows-TestRange/450fpv-test-range.exe -feedcost -feedlens <map>` for a bare map and a coated one (FEED-10: 1.0 ms; PLT-07: AC, vsync off, the power mode printed).
    8. `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate w23-storm-and-rain --strict`.

## 2. Close

- [ ] 2.1 [qa-engineer] **Review** against the spec's scenarios; a build of the build branch with all four, smoke test PASS.
- [ ] 2.2 [user-review] **The pilot flies** Rain and the Severe thunderstorm in the new build.
