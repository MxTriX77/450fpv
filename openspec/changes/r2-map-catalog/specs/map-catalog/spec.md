# Spec Delta

## Purpose

How the app knows its maps and reads their data, so that a new package map is a package and one catalog entry with no code edit, and a host that keeps its data in an archive can serve it: one reader for packaged data, one catalog every map list is read from, and one scene builder for package maps (LOG-02).

## ADDED Requirements

### Requirement: Packaged data is read through one reader
The app SHALL read its packaged data (the drone's file, the materials', the surfaces', the tether's and every map's files) through one reader: a file's text, a file's bytes, and whether a file exists, from the data root. The sim's map loader SHALL take that reader, and its path version SHALL call it. Reading through the reader SHALL deliver the same bytes: no world hash and no data file's hash SHALL move.

#### Scenario: The worlds are the same
- **WHEN** `worldbench --golden` and `flightbench --golden` run after the reader is in
- **THEN** every hash is the same and no golden is re-recorded

#### Scenario: Flown logs still match their world
- **WHEN** `tools/replay` replays a local flight log of each map
- **THEN** it exits 0 for each: the header's world and data hashes are accepted and every step matches

#### Scenario: One place reads the files
- **WHEN** the app's sources are searched for direct file reads of packaged data
- **THEN** the reader is the only one, and the player-files test passes

### Requirement: The map list is one catalog file
The maps the app offers SHALL be listed in one catalog file beside the map packages. Each entry SHALL give the map's id, its card name, its scene, where its start points come from and its features: where its terrain comes from, whether the feed draws its grass and to what distance, whether it has plants in the flight's air, and whether it keeps its own light. The Play screen, the function that opens a world, the player's file list, the build's scene lists and the map stills SHALL read the catalog, and no code SHALL decide a map's feature by comparing scene names. The catalog SHALL be a file of its own: it SHALL NOT be part of any file a log's header hashes, and adding it SHALL change no result.

#### Scenario: The same maps, the same flights
- **WHEN** the Play tests run, and a local flight log of each map is replayed, after the lists move to the catalog
- **THEN** the tests pass with the three maps in the same order, and each replay exits 0

#### Scenario: No hashed file changed
- **WHEN** the unit's diff is listed
- **THEN** it holds no file under any map's own folder, and `worldbench --golden` passes with no re-record

#### Scenario: The catalog and the packages agree
- **WHEN** the catalog test runs
- **THEN** every entry's package folder exists, every entry's scene is in the build, and every package folder under the maps' folder is in the catalog or named in the test as left out

#### Scenario: Features, not scene names
- **WHEN** the app's sources are searched for a scene-name comparison that decides grass, plants, light or terrain
- **THEN** none is found

#### Scenario: The pictures are the same
- **WHEN** the map stills are captured before and after
- **THEN** every still that was byte-stable across two captures at the base is byte for byte the same, and every other still's luma and fine-structure measures stay within its own base-to-base noise

### Requirement: One scene builder for package maps
When a further package map is added, its scene SHALL be built by one builder that takes a map's id and builds any package map: its placements as prefabs, and the package's terrain and grass. A map whose scene is a vendor scene SHALL be flagged so in the catalog and left as it is. Generalising the builder SHALL leave the scene it builds today unchanged.

#### Scenario: Today's scene is unchanged
- **WHEN** the builder regenerates the scene of today's package map
- **THEN** the scene file's diff is empty, and that map's stills match as in the scenario above
