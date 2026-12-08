# Spec Delta

## Purpose

What holds the physics, the log and the world query bit for bit while the sim core is refactored and sped up: the pinned flights' measured reach, the flights that pin what no golden flies, the pilot's flight as the app builds it, the record's bytes, a world golden for every play map, one row per runtime, and step cost compared against a sized tolerance (LOG-02, LOG-04, PLT-04, TST-02, TST-03, TST-05, TST-06). It adds no physics: every flight here is flown by the core as it is, at 1 kHz, on the fixed seed its case names.

## ADDED Requirements

### Requirement: The pinned flights' reach is measured and published
The share of the sim core that the hash-asserting fixtures execute SHALL be measured by line at the restart base and published in `docs/reviews/refactor-baseline/reach.md`: per file of the core, and for the hub files of the refactor's plan each method with the lines no pinned flight runs. A unit SHALL NOT change a line of the sim core that the pinned set does not execute, at its base or at its head: the flight that executes it is recorded at the base first. The page SHALL be measured again at gates R1, R2 and R3.

#### Scenario: The table reproduces
- **WHEN** `python tools/nets/reach.py` runs twice at the restart base
- **THEN** both runs list the same lines as executed, and the page gives each method of the hub files with its lines that no pinned flight runs

#### Scenario: An unreached edit stops the unit
- **WHEN** `python tools/nets/reach.py --diff <base>..<head>` measures a branch that changes a line inside a branch of the code that no pinned flight takes at the base
- **THEN** it exits 1 and names the file, the method and the line

#### Scenario: New code must be flown too
- **WHEN** a branch adds a path to the core that no pinned flight executes at its head
- **THEN** the same command exits 1 and names the new lines

#### Scenario: A hole is closed before the edit
- **WHEN** a characterization flight that executes those lines is recorded on the base and the branch is measured again
- **THEN** the same command exits 0

### Requirement: Characterization flights pin what the refactor edits
The paths the refactor edits and no golden flies SHALL each be flown by a seeded, scripted flight whose every encoded step record and event is hashed and pinned, registered in `flightbench --golden` and in the sim suite: the heavy case (the track map, Severe wind, the Severe thunderstorm, 1.5 kg, legs on, a line of 50 to 60 nodes beside the houses); a leg bent, broken and detached; a blade chipped with the drone flying on; a tip onto soil, dry and in rain; the line run out, and the line cut by a prop; a wire met; the stand; both ends of the cargo; a storm start that is refused and settles; the wind turning until the wake grid's rebuild takes over; a second flight on the same world; and the lens's water through a storm flight, hashed a field, since it is not in the step record. One seed sweep per play map SHALL pin the per-flight draws over 16 seeds as one combined hash (the count assumed, sized by its run time).

#### Scenario: The heavy case is pinned
- **WHEN** `dotnet run -c Release --project tools/flightbench -- --golden` runs twice
- **THEN** the heavy case's hash equals its pin both times, where before the bench only compared its two runs with each other

#### Scenario: Each flight reaches the path it is for
- **WHEN** each characterization flight's events are read
- **THEN** each holds the event that names its path: the leg's detachment, the blade's damage, the line's break by run-out and by a cut, the wire's strike, the refused start, the wake grid's takeover

#### Scenario: Every value of every option is flown
- **WHEN** the setups of the pinned flights are listed
- **THEN** every play map, legs on and off, every wind level, every rain level and the cargo's 0.8 and 3.0 kg each appear in at least one, and so does every value of an option added later that reaches the core

#### Scenario: The sweep holds the draws
- **WHEN** the seed sweep runs twice on each play map
- **THEN** each map's combined hash equals its pin, and a change to one per-flight draw's stream moves it

#### Scenario: The flights fit their time
- **WHEN** the characterization flights run in Release on the dev machine
- **THEN** together they take no more than `TBD` s (set by the unit that writes them; the target of 60 s is assumed), and the sweep is not part of the editor's subset

### Requirement: The pilot's flight is pinned as the app builds it
The flight the app's session builds from the pilot's choices SHALL be pinned for each play map in Sunny and in the Severe thunderstorm, and with legs off and at both ends of the cargo on one map: the hash of its records and the hash of its header's bytes, on fixed seeds and scripted sticks, equal on .NET and on Mono.

#### Scenario: Each map and weather holds
- **WHEN** the session's pinned flights run in `dotnet test tools/inputtests` and in the EditMode session assembly
- **THEN** each flight's records and header hash to their pins on both runtimes, and each log replays bit for bit

#### Scenario: A draw the app leaves out is seen
- **WHEN** the session's setup is made to omit one per-flight draw that the tools' setup makes
- **THEN** at least one of the session's pins fails

### Requirement: The step record's bytes are pinned field by field
One test SHALL set every field of the state, the stick, the trace, each event kind, the end block and the close block to a distinct bit pattern, pin the hash of the encoded bytes for the log's format, and decode them back to the same fields. A field that the test gives no value SHALL fail it.

#### Scenario: The bytes hold
- **WHEN** `dotnet test tools/simtests -c Release --filter FullyQualifiedName~LogRecordPin` runs at the restart base
- **THEN** it passes, on .NET and in the editor's subset

#### Scenario: A swapped field fails
- **WHEN** two fields that no golden flight moves have their offsets swapped in the encoder and the decoder alike
- **THEN** the pin fails, though the round trip still passes

#### Scenario: A new field must be given a value
- **WHEN** a field is added to the trace and the test is not extended
- **THEN** the test fails and names the field

### Requirement: Every play map has a world-query golden
`worldbench --golden` SHALL check a golden file for the track map with the farmland file's kinds of case, and a file of the fiber line's queries on each play map: `ShapeContact`, `Geometry`, `StemsNear`, `MicroDetailNear`, `WiresNear` and `SnagsNear`, 10,000 cases a kind. Each query SHALL give the same bits asked one at a time, in a batch and from four threads. Adding the files SHALL move no existing golden and no query version.

#### Scenario: The new files pass
- **WHEN** `dotnet run -c Release --project tools/worldbench -- --golden` runs twice, and once with `-c Debug`
- **THEN** every file passes each time, the two new ones among them

#### Scenario: One unit in the last place fails
- **WHEN** one answer of `ShapeContact` is moved by one unit in the last place
- **THEN** the line's file fails and names the case

#### Scenario: Batches and threads agree
- **WHEN** the line's queries are asked singly, in batches and from four threads at once
- **THEN** every answer has the same bits

### Requirement: The pinned set gives the same bits on every runtime
The pinned set (the goldens, the characterization flights, the sweep, the record's and the header's pins, the world goldens) SHALL give the same hashes on .NET in Release and in Debug, on Mono in the editor, and in the player's compiler (IL2CPP). The rows SHALL be on record before the first unit that edits the sim core merges, and again at each gate.

#### Scenario: Debug is Release
- **WHEN** `flightbench --golden` and `worldbench --golden` run with `-c Debug`
- **THEN** every hash equals its Release pin

#### Scenario: Mono is .NET
- **WHEN** `tools/test.ps1 editmode` runs once `r1-test-loop` 1.06 and 1.12 are in
- **THEN** the hash-asserting fixtures pass on Mono, the new ones among them except the sweep

#### Scenario: The player's compiler is .NET
- **WHEN** simbench's golden mode runs once `r1-measurements` 1.11 is in
- **THEN** it prints the same hashes as `flightbench --golden`, the characterization flights and the sweep among them

#### Scenario: One changed operation fails every row
- **WHEN** one polynomial step of `DetMath` is evaluated in another order
- **THEN** each of the four rows fails, so each row is known to see a single moved bit

### Requirement: Flights recorded by the player replay on .NET
Every scripted run of the player (the smoke test, the flight bench, the load bench) SHALL keep its flights' logs in a folder of its own, and `python tools/nets/replay_logs.py <folder>` SHALL replay each on .NET and print it by index with its model, its world, the runtime that recorded it and the outcome. It SHALL print no log's file name or path. A folder with no log of the current model SHALL be reported as no evidence, never as a pass.

#### Scenario: A run's own logs match
- **WHEN** the smoke test has run on a build of the line and the tool reads its logs' folder
- **THEN** every log of the current model is listed as recorded by IL2CPP with the outcome Match, and the tool exits 0

#### Scenario: No log is no evidence
- **WHEN** the folder holds only logs of an older model, or none
- **THEN** the tool lists the older ones as refused, prints "no evidence" and does not exit 0

#### Scenario: No name is printed
- **WHEN** the tool runs on any folder
- **THEN** its output holds no file name and no path of a log

### Requirement: Step cost is compared interleaved against a sized tolerance
The benches SHALL print their results as data (`--json`): per case the step's mean, p50, p99 and p99.9, each timed phase's mean and p99, the bytes allocated a step, the queries' time and the power state. `python tools/nets/step_ab.py` SHALL build flightbench at two commits and run them in turn, and judge each metric by the median of the per-round ratios against a tolerance sized from one long run of the base against itself, resampled into trials of the tool's round count: at most 1 trial in 20 failing on any metric, and a planted slowdown of 5 % of the heavy case's step failing in at least 19 trials of 20 (the three figures assumed as the bar; the tolerance and the round count `TBD` until measured). PLT-04's own lines SHALL be printed with their margin, met or not.

#### Scenario: The base against itself passes
- **WHEN** the rounds of one long run of the restart base against itself are resampled into 20 trials of the sized round count
- **THEN** at least 19 trials pass on every metric, and the page records the rounds, the spread and the tolerance

#### Scenario: A planted slowdown fails
- **WHEN** redundant work is planted in the wind's phase until the bench reads 5 % more for the heavy case's step, and one long run of the base against it is resampled the same way
- **THEN** at least 19 trials of 20 fail the wind's phase and the step

#### Scenario: One allocation a step fails
- **WHEN** one object is allocated in each step of the heavy case
- **THEN** the bench's allocation line reads above 0 B and the case fails

#### Scenario: The requirement's lines carry their margin
- **WHEN** the heavy case's bench runs on AC power
- **THEN** it prints the step's p99 against PLT-04's 300 µs and the queries' time against 60 µs, each with its margin and "met" or "not met"

#### Scenario: Battery gives no verdict
- **WHEN** the tool runs on battery power
- **THEN** it gives "not comparable" and no ratio counts

### Requirement: The purity scan covers the world's folder
The step-purity scan SHALL read the sim core's world folder with the same rules as the step's other folders, each exception of today listed with its reason.

#### Scenario: A new read of the host fails
- **WHEN** a file of the world folder reads the processor count, a clock or the thread's identity outside the listed exceptions
- **THEN** `StepPurityTests` fails and names the file and the rule

#### Scenario: Today's exceptions are named
- **WHEN** the scan's allowed rows are read
- **THEN** each of the world folder's exceptions has a row with its file, its rule and why it cannot reach a step's result
