# Spec Delta

## Purpose

How the physics step is made cheaper without changing a result: every speed-up proven bit for bit and shown by a repeatable measurement, pure work asked in batches, nothing asked twice that did not change, and the player's compiler settings measured one at a time (PLT-04, LOG-02, TST-05).

## ADDED Requirements

### Requirement: A speed-up changes no result
A change made for the step's speed SHALL leave every step record, every event and the log header's bytes as they were: the golden flights, the floor run, the sim suite and the replays of flown logs are the proof. A change that uses the batch runner SHALL give the same bits with 0, 1 and 3 workers. A change that cannot be made bit-identical SHALL NOT be merged as a speed-up; it is a new physics model and the pilot's decision.

#### Scenario: The goldens do not move
- **WHEN** `flightbench --golden`, `flightbench --floor` and `worldbench --golden` run after a speed unit
- **THEN** every hash is the same as before it and no golden is re-recorded

#### Scenario: The suite fails only the baseline
- **WHEN** `tools/test.ps1 full` runs after a speed unit
- **THEN** the failing tests are the frozen baseline's, by name, and no more

#### Scenario: Flown logs still replay
- **WHEN** `tools/replay` replays the newest local flight logs after a speed unit
- **THEN** it exits 0 for each

#### Scenario: Any worker count, the same bits
- **WHEN** a unit that batches work on the runner is flown with 0, 1 and 3 workers
- **THEN** the step records of the three runs are byte-equal

### Requirement: A speed-up is shown by an interleaved measurement
A claimed gain SHALL be measured with the old and the new code run alternately in one run, on the replay of a logged flight and on the scripted heavy bench, with the per-phase table and the machine's load printed. Shares and ratios SHALL be compared, not absolute times from different runs. From the first simbench build on, the same measurement SHALL also be taken in the player's compiler.

#### Scenario: Old and new share the machine
- **WHEN** a unit's handoff reports a gain
- **THEN** its figures come from one run that alternates old and new at least 3 times, and the handoff states the spread of the repeated pairs and the machine's load

#### Scenario: Not worse has a number
- **WHEN** a unit claims only that it is not slower
- **THEN** its new mean step time is no more than 1.03 times the old in that interleaved run

### Requirement: The line asks the world in batches, and never twice for what did not change
The fiber line's contact pass SHALL run in three stages: it gathers the segment and shape pairs to ask, asks the world, and applies the answers in a fixed order. The asks SHALL run in batches on the batch runner. A shape's geometry SHALL be read once and kept with the line's near list while the shape stays near. A segment and a shape that are both bit for bit where they were at the last step SHALL keep that step's answer. Each kept answer SHALL equal what a fresh ask would return, and each SHALL have a switch so a test can fly with it off.

#### Scenario: Kept answers are the asked answers
- **WHEN** the differential tests fly the tether flights with each kept answer on and with it off
- **THEN** the step records are byte-equal

#### Scenario: Fewer asks in the heavy case
- **WHEN** the heavy bench prints its world-query counts a step before and after
- **THEN** the geometry reads for shapes already in the near list are 0 after the change (116 reads a step before, in the slow flight), and the shape-contact asks a step are fewer than before (160 before)

#### Scenario: The batch is not slower
- **WHEN** the heavy bench runs before and after the asks move onto the runner, with one worker, interleaved
- **THEN** the line's prepare phase has a lower mean time than before

### Requirement: The wind at the line's nodes is one batch
The wind and the drag at the line's nodes SHALL be evaluated as one batch over arrays, and the wind's ground samples SHALL be asked in one batch a step. For each point the operations and their order SHALL be those of the code before the change.

#### Scenario: The same wind at every node
- **WHEN** the tether golden, the floor run and the wind's bit tests run after the change
- **THEN** every hash is the same as before

#### Scenario: The loads phase is cheaper
- **WHEN** the heavy bench runs before and after, interleaved
- **THEN** the line's loads phase has a lower mean time than before

### Requirement: The cuts' pass runs only where its inputs changed
The fiber's cuts SHALL be evaluated only for the sections whose inputs changed since the last step. Every random draw SHALL be made from the same stream, in the same order and at the same step as before the change.

#### Scenario: The cut targets hold
- **WHEN** `dotnet run -c Release --project tools/flightbench -- --cuts 40` runs before and after
- **THEN** it passes both times with the same figures

#### Scenario: The draws do not move
- **WHEN** the tether golden and a flown log with cuts are replayed
- **THEN** every logged draw and every event matches bit for bit

### Requirement: The stems' rebuild does not spike the step
The stems' cache SHALL be rebuilt off the step's path only if it is shown to be a pure acceleration structure, whose contents never change a result. If it is, it SHALL be built ahead on a worker and swapped in at a fixed step, so the result does not depend on when the worker finishes. If it cannot be shown, the rebuild SHALL stay where it is and the reason SHALL be recorded.

#### Scenario: The spike is gone
- **WHEN** the heavy bench flies its grass stretch after the change
- **THEN** the stems on the parts are at p99.9 under 200 µs, and the goldens and the floor run give the same hashes as before

#### Scenario: Not provable, not merged
- **WHEN** the cache cannot be shown to be pure
- **THEN** no code is merged, and the unit's report names what in the cache feeds a result

### Requirement: The stems' cache holds every stem its parts can meet
The cache of the stems the drone's parts push SHALL hold every stem the step could make active from any pose the drone can come to before the cache is next rebuilt: at any attitude, with a blade at rest, with the stem's own half thickness, and wherever its state leans it. Its slots SHALL hold the densest cells of every map we ship. Where and when it was rebuilt SHALL then change no bit of a flight. A switch SHALL fly the cache before it, and the header SHALL record which was flown.

#### Scenario: Moved, late or wider, the same bits
- **WHEN** a flight through stems is flown with the cache rebuilt every step, at half the refresh, taken 1, 4 and 16 steps after the pose it was built for, and made 0.05 m and 0.3 m wider and lower
- **THEN** every step's record, every group's push and the count of active stems are the same bits as built

#### Scenario: The stems missed before are met
- **WHEN** a stem's top comes within its half thickness of the lowest part just before a rebuild, a lodged stem leans toward a far corner of the parts (level, rolled, pitched or turning), or the drone is let go into the farmland's densest cell
- **THEN** the flight is the same bits however the cache is moved, and it differs with the switch off

#### Scenario: No map fills it
- **WHEN** the stems of every shipped map's densest cells are counted within the widest reach the drone's parts can have
- **THEN** they are fewer than the cache's slots by six times the root of their number

### Requirement: A stem asks only the parts near it
A stem's link SHALL be tested against the drone's parts through an index that changes no result. The link's bounds SHALL be taken once a link, and a grid over the parts' masses SHALL give the masses of the link's own cells, asked in the masses' order and taken again whenever a part moves the link. With the index off, every mass SHALL be asked as before, and the two SHALL give the same bits at every step. No mass whose bounds a link meets SHALL be missing from the index's answer for that link.

#### Scenario: The same bits with the cells and without
- **WHEN** a flight through stems (ploughing weeds, skimming their tops, a landing on tall stems) is flown with the parts' cells and with every mass asked
- **THEN** every step's record and every group's push are the same bits, and no mass a link's bounds met was missing from the cells' answer

#### Scenario: The steady cost is shown
- **WHEN** the heavy case's start, standing in grass, is timed old and new in turn
- **THEN** the stems on the parts cost less, with the same step records' hash and nothing allocated

### Requirement: The player's compiler settings are measured one at a time
Each change to how the player's code is compiled SHALL be measured alone in simbench: the C++ compiler configuration, the world reached without interface dispatch, and null and bounds checks off with inlining on. Checks SHALL be turned off only in loops that a measurement names, and never in the .NET tools, which keep every check. Each SHALL leave the golden hashes as they were and SHALL pass the scan for fused multiply-adds.

#### Scenario: The same hashes in the player's compiler
- **WHEN** simbench runs the golden flights after each of the three changes
- **THEN** it prints the same hashes as `flightbench --golden`

#### Scenario: No fused multiply-add appears
- **WHEN** the scan of `r1-measurements` runs on the build after each change
- **THEN** it passes

#### Scenario: Build time is weighed
- **WHEN** the Master configuration's report is read
- **THEN** it gives the heavy bench's step times and the build's wall time, before and after, from builds on the same machine

#### Scenario: Checks are off only where measured
- **WHEN** a test scans the sim runtime for the attribute that turns checks off
- **THEN** every use is on a type in the list of measured loops kept beside the test, and a use anywhere else fails it

#### Scenario: The tools keep their checks
- **WHEN** the .NET tools and the sim suite are built and run
- **THEN** the attribute changes nothing in them: `tools/test.ps1 full` gives the frozen baseline's failing names and no more

### Requirement: A wrapped world answers as the bare one
A world wrapped for timing or for a query pass SHALL answer every query the flight asks as the bare world does, the wires' points included.

#### Scenario: Wires through a wrapper
- **WHEN** a flight over a map with wires asks a wrapped world for a wire's points
- **THEN** it gets the same points as from the bare map

#### Scenario: A wrapped replay matches
- **WHEN** `flightbench --replay-step <log> --phases` replays a flown log through its wrapped world
- **THEN** every step record matches the log bit for bit
