# Spec Delta

## Purpose

What holds the picture while the rendering, the shaders, the loading and the quality tiers are refactored and optimized: one stated measure for two pictures, the feed alone pinned on a fixed card, the scene pinned through the feed per map, light, weather and tier, the render settings pinned line by line, and the built player's own picture checked. The baseline is the look that passed its side-by-side against the references (REAL-01, REAL-03), so "unchanged" keeps that verdict and nothing here is judged by taste (FEED-00, FEED-12, VIS-01, VIS-03, VIS-04, VIS-07, OSD-01, OSD-04, TST-04, TST-06).

## ADDED Requirements

### Requirement: Two pictures are compared by one stated measure
`python tools/nets/look.py` SHALL compare two 8-bit pictures of one size by eight figures, with luma Y = 0.299 R + 0.587 G + 0.114 B: M1 the SHA-256 of the decoded pixels; M2 the difference of the mean luma; M3 the largest difference of mean luma over a 16 × 9 grid of tiles; M4 the largest difference of mean R − Y or B − Y over the same tiles; M5 and M6 the mean absolute step of luma between neighbours along and across the lines over the picture's middle half, as a ratio to the baseline's; M7 the mean absolute difference of the pixels; M8 the largest M7 over a 32 × 18 grid. A case's committed fingerprint SHALL hold what M1 to M6 need, so they run without the baseline's picture. Across two GPUs only M2 to M6 SHALL be used.

#### Scenario: A picture equals itself
- **WHEN** a picture is compared with a copy of itself
- **THEN** M1 is equal, M2, M3, M4, M7 and M8 are 0 and M5 and M6 are 1

#### Scenario: One code value everywhere is seen
- **WHEN** every pixel of a picture is raised by one code value
- **THEN** M2 reads 1.00 and M1 differs

#### Scenario: A softer picture is seen
- **WHEN** a picture with fine detail is blurred by a 3 × 3 box
- **THEN** M5 and M6 read below 0.9 while M2 stays within 0.05

#### Scenario: A small thing gone is found
- **WHEN** one 60 × 60 patch of a picture is replaced by its mean
- **THEN** M8 is the largest in that patch's tile, though M2 stays within 0.05

#### Scenario: The fingerprint is enough for six
- **WHEN** a capture is compared against a committed fingerprint with no baseline picture at hand
- **THEN** M1 to M6 are given, and M7 and M8 are reported as not measured, never as passed

### Requirement: The feed alone is pinned on a fixed card
The feed's output on one procedural card SHALL be captured and pinned at a fixed seed and fixed fields for every stage and state: the clean picture, each event kind, each loss stage, the OSD through the channel and off it, the stick overlay, the wet lens layer, a rolling-shutter track and the low-light end. The card and its case table SHALL live in the feed's engine-free core, and the card's own pixels SHALL be pinned by a test that needs neither Unity nor a GPU. The feed card SHALL be the same on every quality tier.

#### Scenario: The card itself is fixed
- **WHEN** `dotnet test tools/feedtests --filter FullyQualifiedName~FeedCard` runs
- **THEN** the generated card's pixels hash to the pinned value, on .NET and in the editor alike

#### Scenario: Every state has a case
- **WHEN** the card's case list is read against the feed core's event kinds and loss stages
- **THEN** each has a case, and a kind added without one fails a test by name

#### Scenario: Three captures are one
- **WHEN** the card is captured three times on one bench state
- **THEN** every case is byte-identical across the three, as the feed's stills on a fixed input frame already are (measured)

#### Scenario: A changed constant is seen
- **WHEN** the grain's amplitude is multiplied by 1.1, or the OSD is shifted by one cell, or the chroma trap is replaced by a low-pass
- **THEN** the card's hashes differ in the cases that draw it

#### Scenario: A tier does not touch the feed
- **WHEN** the card is captured at each quality tier on one bench state
- **THEN** every case's hash equals the top tier's

### Requirement: The scene is pinned through the feed per map, light, weather and tier
A committed case list SHALL name each scene case: a play map, a pose (a still pose, or one field of a seeded scripted flight drawn as the flight's field latch draws it), a time of day, a wind, a rain, a quality tier, and the feed's seed and field. The list SHALL cover every play map under every light preset and every rain level; a belt at 200 m (VIS-04), an opening and a night; each physics-driven layer at least once (the props, the legs, the line, the lens drops, the wet look, the rain in the air, the dust and pieces, a loss state); and one run of 25 consecutive fields a map. The capture SHALL pin every clock it can. A case SHALL be classed exact when three captures at the base are byte-identical, else noisy, with the three captures' largest spread as its floor. Each top-tier case SHALL name the reference letter whose recreated view it stands nearest (REAL-02), where one exists, so a failure is read on that letter's local sheet (REAL-03).

#### Scenario: The rule of cover is checked
- **WHEN** the case list's own test runs
- **THEN** it passes only if every map appears under every light preset and every rain level, every layer of the list above appears, and each map has its run of fields

#### Scenario: Each case has its class
- **WHEN** each case is captured three times at the restart base on one bench state
- **THEN** the baseline's page lists it as exact or noisy, a noisy one with its floor on each of M2 to M8 and the clock that could not be pinned

#### Scenario: A capture says what drew it
- **WHEN** a capture's folder is read
- **THEN** a file beside the pictures holds the adapter, the driver, the Unity version, the tier, each case's parameters and the measure's version, and holds no reference frame and no reference's file name

#### Scenario: Known changes are seen on the top tier
- **WHEN** each of these is applied in turn by the capture's own option: SSAO off, the shadows ended at 50 m, soft shadows off, the grass ended at 80 m, the scene read at 1280 samples across, LDR grading, the texture mip limit at 1, the LOD bias halved, the wet look off in rain, the lens drops off in the storm, the props hidden
- **THEN** at least one core case fails for each, and one that passes every case is recorded as a hole with what covers it

### Requirement: The top tier does not move, and a lower tier moves only by named drops
On the baseline's bench state, every exact case of the top tier SHALL keep its hash and every noisy case SHALL stay within its tolerance, `TBD` times its floor. The factor SHALL be set from the base's three captures and checked against every later capture at an unchanged base, the bar being one false failure in 20 captures of the full set (assumed); a tolerance that fails falsely SHALL be widened only as an instrument change with its evidence. A lower tier SHALL be held to its own baseline once the pilot has accepted it at gate R3, each of its named drops shown side by side against the reference letter it changes (REAL-03) and held within a stated bound against the top tier. What never scales SHALL hold on every tier: the feed card, the drawn terrain equal to the touched one near the drone, and every physics-driven layer present. Until a lower tier is accepted it SHALL be captured as it stands, for the record only.

#### Scenario: The top tier holds
- **WHEN** the full set is captured at the top tier on the baseline's bench state after a refactor unit
- **THEN** every exact case's hash equals the baseline's and every noisy case is within its tolerance on every measure

#### Scenario: A drift under the floor is the pin's
- **WHEN** a change as small as SSAO at half size (luma 0.03, measured) is made on a noisy case
- **THEN** the picture check may pass, and the render pin fails naming the setting

#### Scenario: A layer never vanishes on a lower tier
- **WHEN** a lower tier's cases for the props, the lens drops, the wet look and the dust are captured with and without the layer
- **THEN** each pair differs by more than the case's floor

#### Scenario: A lower tier is not judged before the pilot has
- **WHEN** a lower tier that the pilot has not accepted is compared
- **THEN** the result is reported for the record and no verdict is given on its look

### Requirement: The render settings are pinned line by line
One EditMode test that needs no GPU SHALL compare generated `key = value` lines with a committed file: every quality level; the three pipeline assets and their renderers, with each renderer feature and its order; the pipeline's global settings; the volume profile; the feed's settings; the sky model and the light presets; the levers kept as constants in code (the grass's distance through the feed, the near terrain's pixel error and radius, the dust's divisor, the lens layer's size, the scene's samples across); and for each play scene its counts, LOD distances, terrain and detail settings, lights and fog. A refactor unit that changes a line SHALL show the pictures unchanged; a tier's change SHALL name its drop.

#### Scenario: The pin holds
- **WHEN** the render pin's test runs in EditMode with `-nographics` at the restart base
- **THEN** it passes

#### Scenario: A changed setting is named
- **WHEN** the top tier's shadow distance is changed
- **THEN** the test fails and its message holds the key, the committed value and the new one

#### Scenario: The top tier's lines are the reference
- **WHEN** the tiers are rebuilt by a later change
- **THEN** the top tier's lines are byte for byte the ones committed here

#### Scenario: A scene that cannot be read is not passed
- **WHEN** the farmland's local content is not linked into the checkout
- **THEN** the farmland's lines are reported as not checked, never as passed

### Requirement: The drawn side's own physics is pinned
What the drawn side computes from a flight and never logs (the cut pieces, the dust and the bits, and the wash grids that move the plants) SHALL be pinned on a pinned flight: its state hashed at fixed ticks, ticked from the flight's poses on one thread, in a test that needs no GPU. The lens's water SHALL be pinned with the characterization flights. "The flight's log is the same with it drawn" SHALL NOT be taken as proof that the drawn side itself is unchanged.

#### Scenario: The same flight, the same pieces, the same hash
- **WHEN** the drawn side's pin test runs twice in EditMode with `-nographics`
- **THEN** both runs give the pinned hashes

#### Scenario: A changed draw is seen
- **WHEN** one piece's eddy is drawn from another tick
- **THEN** the pieces' pin fails, while the flight's log stays the same with the plants drawn

#### Scenario: The lens's water holds
- **WHEN** the lens's water is stepped along the storm flight of the characterization set, on .NET and in the editor
- **THEN** its hash a field equals the pin on both

### Requirement: The built player's picture is checked
The player build SHALL take an option that turns on strict shader variant matching for that build alone, so that a missing variant draws the error shader and logs an error; the pilot's build SHALL never pass it. The smoke test's shots and the flight bench's shots, taken on that build, SHALL be compared with their own baselines: the still ones on every measure, the ones taken in motion on M2 to M4 only. The missing variants of the base's own build, if any, SHALL be frozen by name.

#### Scenario: The option leaves the project as it was
- **WHEN** `Fpv450.Build.Windows` runs with the option
- **THEN** the build's log prints that strict matching is on, and the project's setting after the build is what it was before

#### Scenario: A stripped variant is loud
- **WHEN** a variant that the storm draws is stripped and the smoke test runs on the net build
- **THEN** the player's log holds an error that names the shader and its keywords, and the smoke test fails

#### Scenario: The player draws what it drew
- **WHEN** the smoke test's still shots (the menu, Calibrate, the setup, Play's cards, the loading screen, the drone at rest, the pause, the summary) from the net build are compared
- **THEN** each is within its tolerance, and every shot's name is in the recorded list
