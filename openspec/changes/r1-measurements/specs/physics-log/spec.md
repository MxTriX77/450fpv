# Spec Delta

## Purpose

Defines the flight log: what one binary log per flight records, so that the flight replays bit for bit and a slow or failed flight can be explained from its log alone (LOG-01, LOG-02).

## ADDED Requirements

### Requirement: The log says where its time went
From log format 73 the log SHALL carry each step phase's mean, p50, p99 and max time a step, summarised from the core's per-phase histograms the way the end block summarises the whole step's, and one host block, written as the flight starts and again as the log closes: the power source, the power plan, the power mode, the CPU's clock, the flight thread's own CPU time (in the copy at the close), the pacing policy and the worker counts. The host block SHALL hold machine state only: no machine name, user name, path or serial (LOG-05). The core SHALL take the host's readings through an interface the host fills, and SHALL stay engine-free. The summary reader SHALL print the phase times and both copies of the host block. The format step SHALL change no step record and no event.

#### Scenario: A new flight explains itself
- **WHEN** `tools/replay --summary` reads a flight flown on the Windows build
- **THEN** it prints each phase's p50, p99 and share of the step, and the host block at the close with every value filled

#### Scenario: The step records do not move
- **WHEN** the golden flights and saved format-72 flights are replayed by the format-73 tools
- **THEN** every step record and event matches bit for bit, and `flightbench --golden` passes with no re-record

#### Scenario: A format-72 flight still reads
- **WHEN** the summary reader opens a format-72 log
- **THEN** it prints the flight as before and says the host block and the phase times are not in a format-72 log

#### Scenario: The header moves once, by the new entries only
- **WHEN** the pinned header bytes are re-recorded for format 73
- **THEN** the decoded difference from the format-72 pin is the new entries and the format number, and nothing else

#### Scenario: A host that reports nothing
- **WHEN** a flight runs under a host that fills no readings
- **THEN** the log is written with the block's stated defaults, the summary says the host did not report, and the flight's records equal those of the same flight under a host that reports

#### Scenario: No personal data
- **WHEN** the host block of a flight is read
- **THEN** it holds no machine name, user name, file path or hardware serial

### Requirement: The header's bytes are pinned
A test SHALL pin the encoded bytes of the log header for the golden setups and for one full pilot setup per map (legs, the line, Severe wind, Severe rain), so that any change to the header shows as a failing pin.

#### Scenario: The pin holds at the base
- **WHEN** the pin test runs at the refactor's base commit
- **THEN** it passes for every pinned setup

#### Scenario: A one-byte change is caught
- **WHEN** a planted edit changes one byte of an encoded header
- **THEN** the pin test fails and names the setup
