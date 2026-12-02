# Spec Delta

## Purpose

Defines how the player measures its own physics steps and how the flight scheduler bounds its lag behind real time, so a slow stretch costs one bounded hiccup instead of growing control lag (PLT-04, INP-04, LOG-01).

## ADDED Requirements

### Requirement: A step's time is split by phase
The flight core SHALL time the phases of every step with the host clock: at least the fiber line's step, prop strikes and stems, propulsion and the controller, contact sweeps, contact forces, the wind, and drag and rain. The timing SHALL be always compiled, switched at run time, and on in the player. It SHALL keep one fixed-bin histogram per phase per flight without any managed allocation, and SHALL never feed the flight's state. The lag tool SHALL read these marks and SHALL compile the core's sources unmodified.

#### Scenario: Timing changes no result
- **WHEN** `flightbench --golden`, `flightbench --floor` and `worldbench --golden` run with the switch on and again with it off
- **THEN** every hash is the same in both runs and no golden is re-recorded, and a logged flight replays bit for bit with either setting

#### Scenario: The phases sum to the step
- **WHEN** a logged flight is replayed with `dotnet run -c Release --project tools/flightbench -- --replay-step <log> --phases`
- **THEN** the phases' mean times sum to the whole step's mean within 1 %

#### Scenario: The timer costs nothing in steady state
- **WHEN** the allocation probe flies 60 s with the switch on
- **THEN** it allocates 0 B after the first step

#### Scenario: The lag tool holds no text anchor
- **WHEN** the lag tool is built
- **THEN** it compiles the sim core's sources as they are and inserts nothing into them
