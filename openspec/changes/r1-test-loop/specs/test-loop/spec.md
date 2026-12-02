# Spec Delta

## Purpose

How the test suites are frozen, sorted, run and fed, so that a change can prove "the same as before" by name and in minutes (TST-01, TST-05, LOG-04).

## ADDED Requirements

### Requirement: The red baseline is frozen by name
The tests that fail at the refactor's base commit SHALL be recorded by name in a known-red list in the repository, for the sim suite and for each EditMode assembly, with each suite's counts and each test's time. A proof that claims "the same as before" SHALL compare the failing tests by name against that list, never by count.

#### Scenario: The baseline reproduces
- **WHEN** `dotnet test tools/simtests -c Release --logger trx` runs twice at the base commit, and each EditMode assembly runs twice
- **THEN** both runs of each suite fail exactly the tests the known-red list names, and a test whose two results differ is listed as unstable with both results

#### Scenario: A new failure cannot hide
- **WHEN** a branch makes one known-red test pass and breaks one other test
- **THEN** the comparison reports both by name, although the count of failures is unchanged

### Requirement: The sim suite runs by category
Every fixture of the sim suite SHALL carry exactly one category: Golden, Determinism, Statistical, Scenario or Unit. `tools/test.ps1` SHALL run the suite as `fast`, `golden` or `full`. `full` SHALL run every test, in shards across processes, and SHALL give the same results as the unsharded suite.

#### Scenario: Full equals the baseline
- **WHEN** `tools/test.ps1 full` runs at the base commit
- **THEN** its test count, its pass count and the names of its failing tests equal the frozen baseline's

#### Scenario: Fast is fast
- **WHEN** `tools/test.ps1 fast` runs on the dev machine
- **THEN** it finishes in under 2 minutes

#### Scenario: No fixture is left out
- **WHEN** a fixture of the sim suite has no category
- **THEN** a test fails and names the fixture

### Requirement: The tools fly scenarios from one library
The scenario, pilot and fixture sources that the tools fly SHALL live in one library that the sim suite, flightbench, replay, feedbench, worldbench and inputtests reference, with no per-file source links. Moving them SHALL change no result.

#### Scenario: Everything builds from the library
- **WHEN** the suite and each of the five tools are built after the move
- **THEN** every one builds, `flightbench --golden` and `worldbench --golden` pass with no re-record, and the suite's counts equal the baseline's

### Requirement: Golden hashes are data
The golden flights' hashes SHALL be held in data files beside flightbench, not as constants in test source, and the notes of each audited re-record SHALL be held in one document. Moving them SHALL change no hash.

#### Scenario: The same hashes pass
- **WHEN** `dotnet run -c Release --project tools/flightbench -- --golden` and the suite's golden tests run after the move
- **THEN** both pass, and every hash in the data files equals the constant it replaced

#### Scenario: A re-record is a data diff
- **WHEN** a golden is re-recorded after the move
- **THEN** the commit's diff shows the changed hash in a data file and its audit note in the audits document (TST-02)

### Requirement: Tests reach shared data through one accessor
Tests that read the drone's or the tether's data SHALL get it from one accessor that names each data set: the live drone, each frozen drone, the tether. Introducing it SHALL change no test result.

#### Scenario: The same results through the accessor
- **WHEN** `tools/test.ps1 full` runs before and after the tests move to the accessor
- **THEN** the counts and the names of the failing tests are equal
