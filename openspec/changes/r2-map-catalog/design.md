# Design: r2-map-catalog

## Context

See proposal.md for why. The evidence, by audit and section name (the audits and the plan of works are the orchestrator's local planning files in `.claude/refactor/`, not in the repository, so they are cited and not copied):

- **Architecture audit:** §1.2 "Coupling hot spots" (files touched per recent feature; duplicated logic), §1.3 "Extension points today" (a new map), §1.4 "Data and config", problem P4 "A map is data for the sim and code for Unity", proposals U6, U7 and U8.
- **Mobile audit:** §1.4 row W9 (packaged data read with file calls), proposal MOB-4 (its one reader for packaged data).

| Fact | Value | Label |
|---|---|---|
| Play maps | 3: the test range, the farmland, and one package map with one start | measured (the code) |
| What the last map edited | about 17 existing code files, and it added a compiler and a scene builder of its own | measured (its merge) |
| Copies per map | 3 world functions, 3 file-list functions, 3 loops in the player's file list | measured |
| Where the map list is | code: the Play screen's list, the worlds' constants, the farmland's start as a literal | measured |
| Where a map's features are decided | scene-name comparisons: 2 in the flight scene, 1 in the plants' drawing | measured |
| Where the scenes are listed | by hand in the build script and in the project setup | measured |
| The sim's map loader | reads any package by id; it already takes its file reads through local functions, and the terrain already takes a reader | measured |
| What a log's header hashes | the drone's file, the tether's, the surfaces', the materials', and each map's `map.json` with the files it lists; a replay refuses another hash | measured |
| Packaged data in the latest build | 88 MB, read with file calls from the streaming-assets folder in 4 places | measured |
| An Android package's streaming assets | inside the archive: not files | published (Unity's manual) |
| JSON numbers read by the sim's reader | decimals of up to 15 digits, correctly rounded: the same bits as a literal | measured (the code) |

## Goals / Non-Goals

**Goals:** a new package map is a package and a catalog entry, with no code edit; the app reads packaged data in one place a phone build can replace.

**Non-Goals:** see the proposal. In addition, nothing here feeds a flight's state differently: the same bytes reach the same loader.

## Decisions

**1. One reader, the same bytes** (2.39). The app's data class gets three functions: read a text file, read a file's bytes, and say whether a file exists, each from the data root. The session's host reads its tables through them (2.39), the worlds read through them once 2.40 opens them by id, and the app's last direct reads (a package's ground in `MapGround`, the cards' stills, the top-down map, the flight scene's drone file) move to them in 2.49, after the hub files' other units. The sim's map loader gets an overload that takes the reader's functions; the path version calls it, so the tools keep their call. The terrain already takes a reader. No hash can move, since the bytes are the same; `worldbench --golden` and the player-files test are the proof.

**2. The catalog is a file of its own** (2.40): `maps/catalog.json`. It is never a block in a map's `map.json`, because map files are hashed into every log's header and a replay refuses a mismatch. The catalog is not hashed and the sim never reads it: it is the app's list. It ships with the player's files and is read through the one reader.

**3. A catalog entry holds:** the map's id (its package folder), its card name, its scene, where its start points come from (the package, or the entry itself), and its features: where the terrain comes from (the package or a vendor scene), whether the feed draws its grass and to what distance, whether it has plants in the flight's air, and whether it keeps its own light.

**4. Everything that lists maps loops over the catalog:** the Play screen's cards, one function that opens a world by id in place of three, one that lists a package's files, the player's file list, the build's scene list, the project setup's scene list, and the stills. The flight scene and the plants' drawing read an entry's features in place of comparing scene names. *Fence note:* the plants' drawing and the project setup each hold one such list or branch, so both are added to 2.40's files.

**5. A start point must keep its bits.** The farmland's start is a literal in code today, and a start point feeds the flight's setup. If it moves into the catalog, it is read by the sim's JSON reader, which rounds correctly, so the value has the same bits; a logged farmland flight replaying bit for bit is the proof. If that proof fails, the start stays a literal behind the entry's name for it.

**6. No sixth JSON reader.** The catalog is read with a reader the project already has, in the engine-free session assembly, so the tools can open a map by id as the app does.

**7. One scene builder, when there is a map to build** (2.41 ◇; architecture audit U7). The package map's scene builder becomes a builder for any package map by id: its placements to prefabs, and the package's terrain and grass. The farmland stays the vendor-scene case, flagged in the catalog. It runs when the next package map is asked for; three maps justify the catalog, and a fourth justifies the builder. Its proof is that the regenerated scene of today's package map is unchanged and the map stills match.

**8. The order on the shared files.** `AppData.cs`: 2.39, then 2.40. `FlightScene.cs`: `r2-app-seams` 2.38, then 2.40, then `r2-app-seams` 2.42, then 2.49. `PlayMaps.cs`: 2.40, then 2.49. `Build.cs`: `r2-step-speed` 2.15, then `r2-app-seams` 2.38, then 2.40. The plants' folder: `r2-flight-threads` 2.02 (another file), then 2.40 (one branch), then `r2-app-seams` 2.43.

## Risks / Trade-offs

- [A hashed file changes by accident] → `worldbench --golden`, the player-files test, and a flight on each map replaying bit for bit; the unit's diff holds no file under a map's folder.
- [A start point read from the catalog has other bits] → Decision 5: the replay proves it, or the literal stays.
- [The catalog and the packages drift apart] → A test: every entry's package exists, every entry's scene is in the build, and every package folder is in the catalog or named as left out.
- [A feature flag does not cover what a scene-name branch did] → The Play tests and the map stills before and after; the features are exactly today's branches, no more.
- [The scene builder regenerates a different scene] → 2.41 ◇ merges only with the regenerated scene unchanged.
- [Feature work lands in the same files] → The order above; units rebase as features land.

## Open Questions

- Whether `tools/map/validate.py` should also check the catalog is left to the world builder when 2.40 lands. It does not change the tasks: the C# test of the third risk covers it.
