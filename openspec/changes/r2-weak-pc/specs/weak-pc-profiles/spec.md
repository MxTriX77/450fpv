# Spec Delta

## Purpose

What "a weaker PC" is as a measurable profile on the dev laptop, what the game must hold on it, and how a cut is shown to help it without changing a physics result or the picture (PLT-02, PLT-04, PLT-05, PLT-06, PLT-07, D-179, D-180).

## ADDED Requirements

### Requirement: The bench runs the player as a weaker PC
The player bench SHALL run under a named profile, S1, W1, W2 or W3, set per process with no Windows setting changed, and SHALL print with every result the profile, the affinity mask read back from the process, the adapter the player reported, the processor and job-worker counts the player saw, the power source and plan, and the other heavy processes.

#### Scenario: S1 is today's bench
- **WHEN** the bench runs with no profile named
- **THEN** it starts the player exactly as before this change

#### Scenario: W2 names its adapter or fails
- **WHEN** the bench runs under W2 or W3
- **THEN** the player's log names the built-in GPU, or the run fails before any number is written

#### Scenario: The pilot's build is not edited
- **WHEN** a profile needs another job-worker count
- **THEN** the player runs from a copy of the build folder, and the copy is removed after the run

### Requirement: Measurements come before cuts
Before a cut for weaker PCs merges, the lane SHALL have measured the step on the current model and the player on S1, W1, W2 and W3, each on AC power on a machine that runs nothing else, with the power line printed.

#### Scenario: The lane's page
- **WHEN** the lane ends
- **THEN** one page gives, per profile, the fields drawn a second, the average and 1 % low frame rate, the step's p50, p99 and p99.9 by phase, the hitches a minute, each sim thread's CPU share, the memory and the load time, and what each lever switched off gives on W3

### Requirement: The game holds the weak laptop's bars
On W3 the flight view SHALL draw at least 99 % of the 50 fields a second with a display average of 60 fps or more, the flight's log SHALL show a step p99 of at most 700 µs on the dev laptop's clock with no dropped step, private memory SHALL stay at or under 5 GB, and the menu SHALL reach a flyable map within 30 s.

#### Scenario: Gate W
- **WHEN** the gate's build runs the storm flight on the village map under W3, and the same run was made on the build before the cuts
- **THEN** the page shows both, and the gate's build meets the bars or names each one it misses with its number

### Requirement: A cut changes no result
A cut for weaker PCs SHALL leave every pinned flight's hash equal, base against head, or leave the picture's exact cases byte-equal and its noisy cases inside their floor. A cut that cannot show this SHALL NOT merge as an identical cut.

#### Scenario: A sim cut
- **WHEN** a step cut's base and head run `flightbench --golden`, `--floor`, `--contact-cost 2 1`, `--bench heavy-step` and `worldbench --golden` in one session
- **THEN** every printed hash line is equal and nothing is allocated in steady state

#### Scenario: A picture cut
- **WHEN** a picture cut's base and head capture the test range, the farmland's views, a storm view and a grass close-up on one bench state
- **THEN** the exact cases are byte-equal and the noisy cases sit inside their stated floor
