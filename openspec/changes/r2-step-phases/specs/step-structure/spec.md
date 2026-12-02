# Spec Delta

## Purpose

How the step's code is laid out, so that a new effect is one phase with stated inputs and outputs and a phase can be timed, benched or moved on its own: a fixed order of named phases, the line's and the contact model's steps cut along their phases, and the sim's folders as layers checked by a test (PLT-04).

## ADDED Requirements

### Requirement: The step is a fixed order of named phases with stated inputs and outputs
The flight core's step SHALL be one fixed sequence of direct calls to named phases, in the order it has today, with no list object, no delegate and no virtual call. Each phase SHALL be one method whose signature states what it reads and what it writes; a phase SHALL read what another phase wrote in the same step only through an argument. The phases SHALL be the ones the step's phase timer names. Laying the step out this way SHALL change no result and SHALL not slow it.

#### Scenario: No result moves
- **WHEN** `flightbench --golden`, `flightbench --floor` and `worldbench --golden` run, the sim suite runs, and the newest local flight logs are replayed
- **THEN** every hash is the same as before, the suite fails only the frozen baseline's tests by name, and every replay exits 0

#### Scenario: The order is checked
- **WHEN** the step-order test reads the step's source
- **THEN** it finds each phase called once, in the stated order, and a planted swap of two phases fails it

#### Scenario: The step is not slower
- **WHEN** the heavy bench and a logged flight's replay run before and after, interleaved in one run
- **THEN** the step's mean time after is no more than 1.03 times the mean before

#### Scenario: Nothing is allocated
- **WHEN** the allocation probe flies 60 s
- **THEN** it allocates 0 B after the first step

### Requirement: The line's step is cut along its phases
The fiber line's step SHALL be cut into its phases, each a method with stated inputs and outputs: its contact pass (gather, ask, apply), its air, its solve, its cuts and its trail. The cut SHALL change no result, SHALL not slow the step, and SHALL need no change to a test.

#### Scenario: The line's tests fly unchanged
- **WHEN** the unit that cuts the air, the solve, the cuts and the trail is merged
- **THEN** its diff holds no file of the sim suite, and the suite fails only the frozen baseline's tests by name

#### Scenario: The tether goldens do not move
- **WHEN** `flightbench --golden`, `flightbench --floor`, `flightbench --tether` and `flightbench --cuts` run
- **THEN** every hash and every judged figure is the same as before

#### Scenario: The line is not slower
- **WHEN** the heavy bench runs before and after, interleaved
- **THEN** the line's mean time after is no more than 1.03 times the mean before

### Requirement: The contact model is cut along its phases
When the contact model is cut, it SHALL be cut into partial files along its phases, one phase at a time: the sweeps; the legs and the soil; the body pairs and the blades. Each cut SHALL first move the methods with their bodies unchanged, and only then state their inputs and outputs, and SHALL change no result. It SHALL be done only while no open change holds an unfinished task on the contact model's files.

#### Scenario: A move is only a move
- **WHEN** the goldens, the floor run and the sim suite run after a phase's methods are moved, and again after their signatures are stated
- **THEN** every hash is the same both times, and the suite fails only the frozen baseline's tests by name

#### Scenario: The window is quiet
- **WHEN** the first contact unit is due
- **THEN** the orchestrator's check lists no open change with an unticked task on the contact model's files, or the unit does not start

### Requirement: The sim's folders are layers, checked by a test
The sim core SHALL stay one assembly, and a test SHALL fix which of its folders may use which: the math and the data folder at the bottom, then the world, then the areas (wind, contact, tether, flight and the controller), then the log's composition. An edge outside that order SHALL fail the test unless the test lists it with its reason. The JSON reader SHALL live in the data folder.

#### Scenario: The accident is gone
- **WHEN** the layering test runs after the JSON reader has moved
- **THEN** it finds no use of the flight folder from the world folder

#### Scenario: A new upward edge fails
- **WHEN** a file in the world folder is made to use a type from the flight folder
- **THEN** the layering test fails and names the file and the type

#### Scenario: The move breaks nothing
- **WHEN** the tools and the Unity project are built after the move, and the static-state test runs
- **THEN** both build, and the test's list of type names is unchanged
