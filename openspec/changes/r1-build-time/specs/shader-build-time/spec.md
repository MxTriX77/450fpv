# Spec Delta

## Purpose

How the player build's shader stage is measured and kept short without changing a drawn pixel: a variant report with a budget, only the variant axes that something draws, and a compile cost per lit variant that fits a game with one light (PLT-01, VIS-01).

## ADDED Requirements

### Requirement: Every build reports its shader variants
A tool SHALL read any player build's log and report, per shader, the variants after stripping, the variants compiled, the CPU-seconds and the CPU-seconds per variant, with totals. The build script SHALL print the report after every build and SHALL warn, naming the shaders, when the totals exceed the budget file. A warning SHALL NOT fail the build.

#### Scenario: The report matches the measured build
- **WHEN** the tool reads the wet-look build's log
- **THEN** it totals 10,514 variants after stripping and 65,327 CPU-seconds of shader compiling

#### Scenario: Over budget warns
- **WHEN** a build's shader totals exceed the budget file
- **THEN** the build script prints a warning that names the shaders over it, and the build still completes

### Requirement: No variant axis that nothing draws
The build SHALL NOT compile variant axes for what the project never draws: light cookies while no light has a cookie, terrain holes while no terrain has a hole, unused post-processing variants, and wet terrain keyword sets that no terrain of the project turns on. An axis SHALL be removed only after a scan of every scene, prefab and terrain proves it unused, and removing it SHALL change no drawn pixel.

#### Scenario: The scan decides
- **WHEN** the scan finds no light cookie and no terrain hole in any scene, prefab or terrain
- **THEN** both axes are turned off, and if it finds one, that axis stays and the report says where it was found

#### Scenario: The picture is unchanged
- **WHEN** the feed stills, the lens stills, the wet stills and the map stills are captured before and after the axes go
- **THEN** every still that was byte-stable across two captures at the base is byte for byte the same, and every other still's luma and fine-structure measures stay within its own base-to-base noise

#### Scenario: Fewer variants
- **WHEN** the report compares one build before and one build after
- **THEN** the variants after stripping are fewer than 10,514 in total, and no shader has more than before

### Requirement: A lit variant's compile cost fits a game with one light
The compile cost per lit shader variant SHALL be cut by one of three routes, chosen by a measured A/B on one machine: a lower visible-light limit with Forward+ kept, the plain Forward path, or no cluster light loop in the project's own lit shaders. The chosen route SHALL change no drawn pixel. A change of the rendering path SHALL be recorded as a decision, and in the `unity-project` spec, before it merges.

#### Scenario: The A/B is measured
- **WHEN** the A/B's report is read
- **THEN** it gives the CPU-seconds per variant of the `Fpv450/Impostor` shader before (12.0) and for each route tried, from builds on the same machine

#### Scenario: The chosen route is cheap enough
- **WHEN** a route is chosen
- **THEN** an `Fpv450/Impostor` variant costs 2 CPU-seconds or less, or the report shows that no route that keeps the picture reaches that and the chosen route is the cheapest that keeps it

#### Scenario: The picture is unchanged
- **WHEN** the stills of the test range, the farmland's 10 views and a rain view are captured before and after the chosen route
- **THEN** every still that was byte-stable across two captures at the base is byte for byte the same, and every other still's luma and fine-structure measures stay within its own base-to-base noise

#### Scenario: A new rendering path is on record
- **WHEN** the chosen route is the plain Forward path
- **THEN** a decision entry supersedes "Forward+" in D-001, VIS-01 and PLT-01, and a delta changes the `unity-project` spec's rendering-path requirement, before the route merges
