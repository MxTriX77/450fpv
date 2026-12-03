# Tasks

Task ids are the unit ids of the refactor's plan (D-130), so they are not consecutive; the closing task is 9.1. One fresh agent per unit (D-029). ◇ marks a conditional unit: it runs only if its trigger holds.

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less) · the plan's parallel group.
- **Branches (D-131):** each unit branches `unity/<its role's prefix>/r2-map-catalog--<unit>` from the build branch (`unity/physics/physics-integration-2--w3-preview`) and opens its PR into that branch. "The base" is the frozen baseline of `r1-test-loop` 1.01.
- **A unit's file list is its fence.** If it must edit outside it, it stops and hands back. **No file under a map's own folder, and no hashed data file, is in any fence here.**
- **Each Standard unit gets one QA pass** before its PR merges. Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `app/` = `unity/Assets/_Project/Scripts/` · `editor/` = `unity/Assets/_Project/Editor/`.
- **Marks:** ⛓ a shared file, held by one unit at a time in the design's order · **U** needs Unity batch runs, one Unity at a time · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07). When the pilot plays, the unit hands back "paused on GPU".

**P-world**, the proof that no world and no hash moved:
- `dotnet run -c Release --project tools/worldbench -- --golden`
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `python tools/map/validate.py maps/<map-id>` for each map
- `tools/replay` on a local flight log of each map, exit 0 (the logs stay where they are and are never named)
- `git diff --stat` of the unit: no file under `maps/<id>/`, and none of the drone's, the tether's, the surfaces' or the materials' files

## 2. Phase 2 units

- [ ] 2.39 [world-builder] Put the packaged data behind one reader: three functions in the app's data class (a file's text, its bytes, whether it exists), used by the session's host, and an overload of the sim's map loader that takes them, which the path version calls. Verify: P-world passes, the player-files test passes, and every remaining packaged-data read in the app is listed with its owning unit.
  - **Who:** O · Standard · S · free slot · U (the EditMode player-files test)
  - **Files:** `app/App/{AppData,FlightSessionHost}.cs`, `sim/World/{MapWorldLoad,Terrain}.cs`, plus tests; this change's `tasks.md`, `design.md` and `proposal.md` (the reads left to 2.40 and 2.49)
  - **Risk:** bit-identical (the same bytes; no hash moves)
  - **Proof:** P-world · the player-files test in the app's EditMode tests · `dotnet test tools/inputtests`
  - **Waits:** nothing
  - **Reads left after 2.39** (the player's code, `app/`; the editor's and the tests' reads of the repository are not packaged data):
    - **2.40**, the worlds: `FlightWorlds.{TestRange,Farmland,Hunter}` and `FlightWorlds.TestRangeFiles` (`app/App/Session/FlightWorlds.cs`), through the sim's path loader or file calls; `PlayMaps`' world opening (`World`, `Starts`); `AppFlow.cs:140` (the setup's starts) and `:959` (the bench's farmland); the host's `map.World(AppData.Root)` (`FlightSessionHost.cs:69`).
    - **2.49**: `MapGround.cs:51, 81` (a package's heights and grass counts), `PlayMaps.cs:62-64` (the cards' stills), `UI/MapPanel.cs:89-103` (the top-down map's json and image) and `FlightScene.cs:290` (`drone.json`).
- [ ] 2.40 [game-developer] Add the map catalog, `maps/catalog.json`, and make every map list read it: the Play screen's cards, one function that opens a world by id, the player's file list, the build's and the project setup's scene lists and the stills; the flight scene and the plants' drawing read an entry's features in place of scene names. The worlds take 2.39's reader: `FlightWorlds.{TestRange,Farmland,Hunter}` and `FlightWorlds.TestRangeFiles` (or the one function by id that replaces them), `PlayMaps`' world opening, `AppFlow.cs:140` and `:959` and the host's `map.World(AppData.Root)` read through AppData's reader and the sim's reader overload of `MapWorld.Load`. Verify: P-world passes, the Play tests pass, the catalog test passes (every entry's package and scene exist, and every package folder is listed or named as left out), the map stills match, and a search finds no scene-name comparison that decides a map's feature.
  - **Who:** O · Standard · M · group 2H · U · GPU
  - **Files:** new `maps/catalog.json` (never a block in a hashed `map.json`), `app/App/{PlayMaps,AppData}.cs`, `app/App/FlightScene.cs` ⛓, `app/App/Session/FlightWorlds.cs`, `app/App/Plants/FarmlandPlantDrawing.cs` (its one scene-name branch), `app/App/FlightSessionHost.cs` (its world line), `app/App/AppFlow.cs` ⛓ (its two world calls), `editor/Build.cs` ⛓, `editor/ProjectSetup.cs` (the scene list), `editor/Stills/`, the Play tests
  - **Risk:** bit-identical
  - **Proof:** P-world · the Play tests and the catalog test in the app's EditMode tests · the map stills before and after · `Fpv450.Build.Windows` builds with the same scenes as before · the world builder's reading of the diff
  - **Waits:** `r2-step-speed` 2.15, `r2-app-seams` 2.38, 2.39
- [ ] 2.41 ◇ [world-builder] Turn the package map's scene builder into one builder for any package map by id; the farmland stays the vendor-scene case, flagged in the catalog. Runs only when the next package map is asked for. Verify: the regenerated scene of today's package map is unchanged, the map stills match, and P-world passes.
  - **Who:** O · Standard · M · group 2K · U · GPU
  - **Files:** `editor/TestRange/`, `editor/Farmland/`
  - **Risk:** look-identical
  - **Proof:** `git diff --stat` after regenerating the scene (no change) · the map stills before and after · P-world
  - **Waits:** 2.40
- [ ] 2.49 [game-developer] Read the app's last packaged files through AppData's reader (2.39): a package's heights and grass counts (`MapGround`), the cards' stills (`PlayMaps.LoadStill`), the top-down map's json and image (`UI/MapPanel`) and the flight scene's `drone.json` (`FlightScene`). Verify: P-world passes, the player-files test passes, and a search finds no other file read of packaged data in the app.
  - **Who:** O · Quick · S · free slot · U (the player-files test)
  - **Files:** `app/App/{MapGround,PlayMaps}.cs`, `app/App/FlightScene.cs` ⛓, `app/UI/MapPanel.cs`
  - **Risk:** bit-identical (the same bytes)
  - **Proof:** P-world · the player-files test · the search, its command and output in the handoff
  - **Waits:** 2.40, and `FlightScene.cs`'s order (after `r2-app-seams` 2.42), so it lands last on those files

## 9. Close

- [ ] 9.1 [qa-engineer] Review against spec scenarios: `map-catalog`, each scenario with its evidence; the conditional requirement only if 2.41 ran. Verify: the review file's verdict is green, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.
