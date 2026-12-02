# Spec Delta

## Purpose

How a flight's setup is assembled: which switches for earlier physics laws the core carries and when one retires, and the one builder that assembles the pilot's flight, so a new law costs one flag fewer to thread and reaches every caller at once (LOG-02, TST-05).

## ADDED Requirements

### Requirement: Only a live known-wrong keeps a law switch
A switch that selects an earlier physics law SHALL stay in the sim core only while a live test or bench judge needs it as a target's known-wrong or as a measurement configuration, or while the pilot's build sets it. A switch or a kept audit whose only use is re-flying a superseded model SHALL be retired. A switch whose "off" side is the law every current flight flies SHALL NOT be classed as an old law. Every switch that stays SHALL be listed with the test or judge that needs it.

#### Scenario: The retired switches are gone
- **WHEN** the runtime, the tests and the tools are searched for the ten switches that `law-switches.md` classes "goes"
- **THEN** none is found outside the log header's read side

#### Scenario: Every remaining known-wrong still fails its target
- **WHEN** the tests that assert a known-wrong, and flightbench's tether judge, run before and after the retirement
- **THEN** each has the same result as before, and a test that is red at the frozen baseline is reported as proving nothing

#### Scenario: The current law is not retired
- **WHEN** the retirement is complete
- **THEN** `FlightSetup.StemWash` and `AeroSpec.HullOn` still exist, each off in the golden flights

#### Scenario: The pilot's build sets no switch
- **WHEN** the test that compares the app's flight setup with the powered golden's runs
- **THEN** it passes field by field: no law switch in the app's setup differs from the powered golden's

### Requirement: Retiring a switch changes no golden and no header byte
Retiring switches and audits SHALL leave the current model's golden hashes and the log header's bytes as they were. The header SHALL keep writing each retired entry as its constant and SHALL keep reading it, so a log that holds one still reads.

#### Scenario: The goldens do not move
- **WHEN** `flightbench --golden`, `flightbench --floor` and `worldbench --golden` run after each retiring unit
- **THEN** every hash is the same as before it, the six current golden pins included, and no golden is re-recorded

#### Scenario: The header's bytes do not move
- **WHEN** the header pin test runs after each retiring unit
- **THEN** it passes with no re-record

#### Scenario: A header with a retired entry still reads
- **WHEN** the summary reader opens a log whose header holds a retired switch set, or wake version 1
- **THEN** it reads the entry and prints its value

#### Scenario: Flown logs still replay
- **WHEN** `tools/replay` replays the newest local flight logs of the current model
- **THEN** it exits 0 for each

### Requirement: The retired proofs keep a home
Before the first retiring unit merges, the frozen base commit SHALL be tagged, and the tag pushed, so every retired audit can be re-run from it. An audit that was already failing at that commit SHALL be named as carrying no proof.

#### Scenario: The tag exists first
- **WHEN** `git ls-remote --tags origin unity/audit-horizon-m109` runs before the first retiring unit merges
- **THEN** it lists the tag, at the frozen base commit

#### Scenario: Red audits are named
- **WHEN** the base's red list is compared by name with the audits that go
- **THEN** the unit's handoff lists every audit found in both, or says there is none

### Requirement: One builder assembles the pilot's flight
The setup of the pilot's flight SHALL be assembled by one builder in the sim core, from the drone's spec, the pilot's options, the world and the data tables. The app's session, the replay tool's scripted flight, the powered golden and the benches that mean the pilot's flight SHALL call it. Introducing it SHALL change no result. The session SHALL map the pilot's rain choice to the sim's rain level through one mapping.

#### Scenario: The same results through the builder
- **WHEN** the goldens, the floor run, the sim suite and `dotnet test tools/inputtests` run after the callers move to the builder
- **THEN** every hash is the same, and the failing tests are the frozen baseline's, by name

#### Scenario: The player flies what the golden flies
- **WHEN** the smoke test flies its flights and replays them in the player
- **THEN** every replay matches bit for bit

#### Scenario: One place switches an effect on
- **WHEN** one effect is switched off in the builder alone
- **THEN** the setups of the app's session, the scripted flight, the powered golden and the pilot's-flight benches all lose it

#### Scenario: Each rain choice maps once
- **WHEN** a test asks the mapping for Sunny, Rain and Severe rain
- **THEN** it gives the sim's matching level for each, and the session's setup uses that mapping

### Requirement: Grouped law switches keep the header's bytes
If the law switches that remain are grouped into one value per area, the grouping SHALL change no header byte and no result.

#### Scenario: The same header after grouping
- **WHEN** the header pin test and the goldens run after the switches are grouped
- **THEN** the pin passes with no re-record and every hash is the same
