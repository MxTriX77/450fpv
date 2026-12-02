# Spec Delta

## Purpose

Defines how the player measures its own physics steps and how the flight scheduler bounds its lag behind real time, so a slow stretch costs one bounded hiccup instead of growing control lag (PLT-04, INP-04, LOG-01).

## ADDED Requirements

### Requirement: The heavy step fits the weakest supported phone's core
The scripted heavy case's step SHALL be held to a bar read against the weakest supported phone, the iPhone 11 (D-130): on the dev laptop, in the player's compiler, on a quiet machine with its load printed, with one batch worker, its p99 SHALL be at or under 0.80 ms and its p50 at or under 0.30 ms. 0.80 ms is the time on the dev laptop that equals a 1 ms step on that phone at its peak, derived from the two machines' single-core speeds. The report SHALL also give the distance to the warm phone's line, 0.55 ms, the figure with no worker, and the distance to PLT-04's 300 µs. Every figure derived from another machine SHALL be marked as an estimate until a device is measured. No physics result SHALL be changed to reach the bar.

#### Scenario: The bar is met at the gate
- **WHEN** simbench runs the heavy bench on the dev laptop on AC power with one worker, with the speed lane's units in the build
- **THEN** the step's p99 is at or under 0.80 ms and its p50 at or under 0.30 ms

#### Scenario: The report says how far the warm phone is
- **WHEN** the gate's report is read
- **THEN** it gives the p99 against 0.55 ms, the p99 with no worker, and the p99 against PLT-04's 300 µs, and marks the two phone lines as derived from single-core scores

#### Scenario: The bar is reached without changing physics
- **WHEN** `flightbench --golden` and `flightbench --floor` run on the build the gate measures
- **THEN** they pass, and no unit of the speed lane re-recorded a golden

#### Scenario: A miss is named
- **WHEN** the heavy bench is over the bar or over the warm line at the gate
- **THEN** the report says by how much, and names the held-back levers as the pilot's decision and a new physics model
