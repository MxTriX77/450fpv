# Proposal: r2-map-catalog

**Owner:** world-builder. **Also building:** game-developer (the catalog and the app's readers of it, 2.40; the app's last direct reads, 2.49). **Reviewers:** qa-engineer; world-builder reads 2.40's diff. **Tier:** Standard (D-033); all four units are Opus's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 2: later changes to the map must be easier; goal 3: a starting ground for phones); VISION.md §4 (the map format comes first, and the map is the first module). **Requirements:** LOG-02 (the files a log's header hashes do not move).

## Why

A map is data for the sim and code for the app. The sim's loader already reads any map package by its id. But the last map added, a package like the others, edited about 17 existing code files and brought a scene builder of its own. The map list is code. Three near-identical functions open the three worlds, three more list their files, and three hand-written loops gather the player's files. The flight scene and the plants' drawing decide a map's grass and plants by comparing scene names.

The packaged data is also read straight from disk in four places. An Android package holds those files inside its archive, where they are not files at all.

## What Changes

- **Packaged data behind one reader** (units 2.39, then 2.40 for the worlds and 2.49 for the last direct reads): the app reads the drone's, the materials', the surfaces', the tether's and the maps' files through one reader, and the sim's map loader takes that reader. The same bytes are read.
- **A map catalog** (2.40): one file, `maps/catalog.json`, lists each map's id, its card name, its scene, where its starts come from and its features. The Play screen, the worlds, the player's file list, the build's scenes and the stills loop over it, and the flight scene reads features, not scene names.
- **One scene builder for package maps** (2.41 ◇, conditional): when the next package map is asked for.

## Non-goals

- No map changes: no file of any map package is edited, and no world hash moves. A flight on each map replays bit for bit.
- The catalog is never a new block in a map's own `map.json`: map files are hashed into every log's header.
- No new map, and no change to the map compilers or to `tools/map/validate.py`'s rules for a package.
- The farmland stays the vendor-scene case: its scene is not rebuilt from its package.
- No Android or iOS reader is written: the one reader reads files, as today.
- The app's own folders (the profile, the flight logs) in one place are phase 3.

## Capabilities

### New Capabilities

- `map-catalog`: how the app knows its maps and reads their data: one reader for packaged data, one catalog file that every map list is read from, and one scene builder for package maps.

### Modified Capabilities

None. `play-maps` and `hunter-track` are still deltas of open changes; nothing they require changes.

## Impact

- **New:** `maps/catalog.json`; the reader's functions in the app's data class and a loader overload in the sim core that takes them.
- **Changed:** `AppData.cs`, `FlightSessionHost.cs`, `MapWorldLoad.cs`, `Terrain.cs`, `PlayMaps.cs`, `FlightWorlds.cs`, `AppFlow.cs` (its two world calls), `MapGround.cs`, `MapPanel.cs`, `FlightScene.cs` (the scene-name branches, the drone file's read), the plants' drawing (one branch), `Build.cs` and the project setup (the scene lists), the map stills, the Play tests.
- **Not changed:** every file under `maps/<id>/`, and `drone.json`, `tether.json`, `surfaces.json` and the materials file.
- **Branches:** the units branch from the build branch and open their PRs into it, and this change lives there too (D-131).
