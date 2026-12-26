# Tasks

Work branch: `unity/world/w20-hunter-track`, from the build branch. One fresh agent per task, at most two at once. Each portion ends in a build.

## 1. Portion 1: the layout, flyable with simple shapes

- [x] 1.1 [reference-analyst] From the file and sampled frames of clips X and Y, settle each drawn kind's size and origin, and whether the 11 low objects stand in a dip; write `docs/object-sheets/hunter-track.md` with every number labelled. Verify: all 24 drawn kinds have a row, and each of the 11 low objects has a stated resolution.
- [x] 1.2 [world-builder] Write `tools/map/import_track.py`, which reads the track and race files given on its command line into the neutral layout and race order under `maps/hunter-09/`. Verify: pytest covers the counts (334, 278, 56), the poses, byte-identical reruns, the race walk (101 passages, 56 checkpoints), and refusal of an unknown kind.
- [x] 1.3 [asset-artist] Build the track-kit generator with a params row per kind, drawing simple true-size shapes with collision, surfaces and gate gaps. Verify: `pwsh tools/build_asset.ps1` builds the kit and `python -m pytest tools` passes.
- [x] 1.3b [reference-analyst] Measure the three houses from the file's markers and clips X and Y: footprint, storeys, wall heights and thickness, roof, rooms, every window and door, and what holds the 19 attached objects; add them to `docs/object-sheets/hunter-track.md`, every number labelled. Verify: each of the 23 markers maps to one opening with a size at least the marker's, or a stated enlargement for 416, 394 and 32; each of the 19 objects names its surface.
- [ ] 1.3c [asset-artist] Build the three houses from 1.3b with a parametric generator, in the village's house materials: real wall thickness, rooms, roofs, openings, collision and gaps, plus the stand-in birch and batten that hold 4 attached objects. Verify: a test passes the quad's outline through all 23 openings with 20 mm a side, each house has a review sheet at 1.5, 10, 50 and 200 m, and no local-only file is committed.
- [x] 1.3d [asset-artist] Hold the three houses to the full build audit: land the audit's speed-up with its verdicts unchanged, drop the generator's stand-in audit, and fix at the generator what the full audit finds. Verify: the slow and the fast audit give the same problems in the same order on whole assets of other kinds, on boxes of a house and on two known-wrongs; `python -m pytest tools/blender/tests/test_track_house.py` is green; the review sheets look as before; every pin that reads the houses is audited.
  - **Before:** `T02_south` and `T02_north_east` 11 problems each, `T02_north` 12.
  - **The mesh was wrong, the boxes stay:** the nine piers had no underside (250 mm); the walls' core drew faces inside the solid wall where one cell stands on another (90 mm); the birch's dark bands had caps inside the trunk (150 mm); the floor's boards stood apart by 4 mm slits through the whole deck, which the sim's floor does not have (25-40 mm by an opening), now grooves in a closed deck; the wall boards' relief was 22 mm where 20 mm is allowed by an opening, now 19 mm.
  - **The box was wrong:** the rim over the north house's slot 388 stood 27 mm past the wall's top into the open space under the roof sheet; a slot's rim now ends where the wall does, in pieces within 15 mm.
  - **Pins:** the world goldens' lines that read the houses (`hunter-09.txt` 7, `line-queries.txt` 4). One box of 1,549 became two; every other shape is the same bit for bit, and of a million questions asked of both worlds only those that meet that box are answered otherwise. The render pin's 5 counts of the track scene (one collider and its transform more, 104 triangles fewer). Owed by the sim package's owner: `LogHeaderPinTests`' `pilot hunter-09`, its world entry alone.
- [ ] 1.4 [world-builder] Compile the map package: height tiles from the foot samples and 1.1's result, placements of the kit and the houses, manifest and height probes, with the kit's vendor list in the loader. Verify: `python tools/map/validate.py maps/hunter-09` passes, a test checks the ground and opening scenarios, and `flightbench --golden` passes with no re-record.
- [ ] 1.5 [game-developer] Add the map's scene and the third Play card named ХАНТЕР-09, starting at the race's spawn point. Verify: EditMode tests pass, and a smoke flight on the card replays headless.
- [x] 1.5b [game-developer] The ХАНТЕР-09 card's picture (the pilot, 2026-11-25: show three, they pick one): add the map to `MapStills` with its pose from params, and render three candidates through the feed at the other cards' seed, field and size: A from the start, low, down the line to the first gates; B high over the stacked concrete towers with a house in view; C low through a frame towards the houses. All three stay params rows, the build uses A until the pilot picks. Verify: the three PNGs exist and were looked at, the App EditMode tests pass but for the 5 known leg failures, the OPSEC scan passes; ticked only when the pilot has picked. *Picked:* A, the pilot, 2026-11-26 ("card A").
- [ ] 1.6 [user-review] Merge portion 1 into the build branch without waiting for QA (the pilot, 2026-11-22; D-122), build it, update the build pointer, and the pilot flies the layout. Verify: the build's smoke test passes, and the pilot's notes are recorded in `docs/pilot-questions.md` or the ledger.
- [ ] 1.7 [qa-engineer] Only after the pilot says so: review portion 1 against the layout, neutrality, ground, house, gate and Play scenarios. Verify: the review file lists each scenario's evidence.

## 2. Portion 2: our own objects

- [ ] 2.1 [asset-artist] Model the concrete block (199 placed) with chips and real thickness. Verify: its review sheet at 1.5, 10, 50 and 200 m.
- [ ] 2.2 [asset-artist] Model the gates: the three frame kinds, the light gate and the pylons. Verify: review sheets, and the gate scenario passes on the new collision.
- [ ] 2.3 [asset-artist] Model the ground clutter: tyres, cones, ribbons and steel profiles. Verify: review sheets, with the ribbons' snag flags set.
- [ ] 2.4 [asset-artist] Model the remaining kinds, with no brand marks: boards, tent, notice board, flags, arrows and lights. Verify: review sheets.
- [ ] 2.5 [world-builder] Rebuild the package on the final models and compare views with clips X and Y for layout and scale. Verify: a local compare sheet in `reference/_compare/`, the validator and the goldens pass.
- [ ] 2.6 [qa-engineer] Review portion 2 against the object scenarios, then merge it into the build branch. Verify: the review file lists each scenario's evidence.
- [ ] 2.7 [user-review] Build it, update the build pointer, and the pilot flies it. Verify: the pilot's notes are recorded.

## 3. Portion 3: our own ground

- [ ] 3.1 [world-builder] Add the surround and far ground with gentle relief outside the layout, leaving the ground under it unchanged. Verify: the validator passes and the ground scenario still holds.
- [ ] 3.2 [world-builder] Dress the ground as our own autumn field, with surfaces and grass from the existing materials. Verify: views from the track at the four review distances, and the map's ground classes load in the sim.
- [x] 3.2a [world-builder] Raw grass now, at the pilot's word (2026-11-25, "grass for hunter"): Village's meadow grass, drawn and in the sim, over the field round the track, none inside the houses or under the objects. Verify: the validator, the sim loads it, House and Village unchanged, and a 20 s headless flight on the fiber from the start stays whole.
- [x] 3.2b [world-builder] Trim the grass to the area round the track (the pilot, 2026-11-25: the map runs slowly with 3.89 M grass instances over the whole tile): full meadow density within 60 m of the placed objects' extent, fading linearly to none over the next 60 m, bare beyond (both assumed params rows); the seed and the per-cell draw kept, so the cells round the track are unchanged. Verify: the validator, `python -m pytest tools/map`, a byte-identical recompile, the scene regenerated, `flightbench --golden` with no re-record, and the two 20 s flights on the fiber (calm and severe) whole, their step times against 3.2a's.
- [ ] 3.3 [tech-artist] Check the map's light and feed, and run the PLT-07 benchmark on AC power. Verify: the 1 % low is at least 60 fps and load is at most 20 s, with the power mode printed.
- [ ] 3.4 [user-review] Build it, update the build pointer, and the pilot flies the finished map. Verify: the pilot's notes are recorded.

## 4. Close

- [ ] 4.1 [qa-engineer] Review the whole change against spec scenarios, including the neutrality search and the unchanged goldens. Verify: the review file's verdict is green.
