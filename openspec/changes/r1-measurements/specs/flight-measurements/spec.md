# Spec Delta

## Purpose

The measuring tools around the flight core: a public heavy case, a bench in the player's own compiler, a scan of the compiled floating-point code, and the player's own measurement runs, so that a speed claim or a slowdown is settled by a number anyone can repeat (PLT-04, PLT-07, LOG-04).

## ADDED Requirements

### Requirement: The heavy case is a scripted bench
flightbench SHALL hold a scripted, seeded heavy case that needs no private log: a start standing in grass, then a low pass through grass along buildings with 50 to 60 line nodes, in Severe wind and Severe rain, at 1.5 kg with legs on. It SHALL print the per-phase table and three budget lines: the tools', the player's, and the floor phone's. The floor phone's line SHALL be the time on the dev laptop that equals a 1 ms step on the weakest supported phone, derived from the two machines' single-core speeds.

#### Scenario: The case repeats
- **WHEN** the heavy case runs twice with its seed
- **THEN** both runs give the same step-record hash

#### Scenario: The floor phone's line says what it is
- **WHEN** the heavy case prints its budget lines
- **THEN** the floor phone's line names the phone class, the speed ratio it was derived from for a phone at its peak and for a warm one, and that it is an estimate until a device is measured

#### Scenario: The case is heavy where the flights were
- **WHEN** the heavy case runs on .NET as shipped, with the wind worker on
- **THEN** the line holds 50 to 60 nodes in the low pass, the fiber line's step takes 60 % of the step's mean time within 5 points, and prop strikes and stems take 17 % within 5 points

### Requirement: The player's compiler has its own bench
A headless player target, simbench, SHALL run the golden flights, replay a folder of flight logs and run the heavy case in the player's compiler, with no scene content and no GPU. It SHALL be built with the same IL2CPP arguments as the game's build, and both builds SHALL print them.

#### Scenario: Goldens match in the player's compiler
- **WHEN** simbench runs the golden flights
- **THEN** it prints the same hashes as `flightbench --golden`

#### Scenario: Logs replay in the player's compiler
- **WHEN** simbench replays a folder of flight logs
- **THEN** it prints "Match" for every log that `tools/replay` matches, and otherwise names the first diverging step and field

#### Scenario: The same compiler settings
- **WHEN** the game's build log and simbench's build log are compared
- **THEN** their printed IL2CPP arguments are equal

#### Scenario: No GPU is needed
- **WHEN** simbench runs with `-batchmode -nographics`
- **THEN** it completes, and exits 0 only if every golden and every replay matched

### Requirement: No fused multiply-add reaches the sim's compiled code
Every player build, the game's and simbench's, SHALL set the floating-point contract so that the compiler never fuses a multiply and an add, SHALL print the flags it used, and SHALL be scanned after the build: the scan disassembles the sim's functions and fails the build on any fused multiply-add.

#### Scenario: Today's builds are clean
- **WHEN** the scan runs on the Windows game build and on simbench
- **THEN** it passes on both and prints how many of the sim's functions it read

#### Scenario: A planted fused multiply-add fails
- **WHEN** a fused multiply-add is planted in one sim function of a test binary
- **THEN** the scan fails and names the function

#### Scenario: A forbidden flag fails
- **WHEN** the MSVC flags of a player build hold `/arch` or `/fp:fast`
- **THEN** the build fails and names the flag

### Requirement: Player measurements state their conditions and repeat
A measurement run of the player SHALL follow PLT-07: AC power, the power mode and the CPU and GPU clocks printed, a scripted flight, runs back to back. Its report SHALL state each run's conditions.

#### Scenario: The slow session is explained or closed
- **WHEN** the A/B matrix has flown: Sunny against Severe rain, plants on against off, the Performance power mode against the quiet one, as 4 to 8 one-minute scripted runs back to back
- **THEN** the report names a cell whose step p50 is at least 2 times its neighbour's, or states that no cell reproduces the slowdown and closes it as that session's machine state

#### Scenario: The frame's GPU time is seen per pass
- **WHEN** the flight-view bench runs on each play map in Sunny and in Severe rain
- **THEN** it reports GPU time per pass for the scene camera (shadows, opaques, terrain, transparents, SSAO, pieces, dust, extinction) and for the feed (encode, lens, field, output)

#### Scenario: Two runs agree
- **WHEN** the flight-view bench runs twice back to back
- **THEN** the frame's GPU time agrees within 5 %, and each pass above 0.5 ms within 10 %

#### Scenario: Battery is never evidence
- **WHEN** a measurement run starts on battery power
- **THEN** its report marks the run as not budget evidence
