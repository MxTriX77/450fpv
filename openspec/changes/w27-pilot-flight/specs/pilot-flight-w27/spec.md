# Spec Delta

## Purpose

The pilot's model-113 flight of 2026-12-11 (D-171 to D-173; ledger P47–P54). Each band below comes from its diagnosis or reference note, and the unit that builds it pins the literal.

## ADDED Requirements

### Requirement: The drone hovers and lifts off where the heavy class does
The plant SHALL be the heavy 10-inch class's on its published and measured benches (D-171). The motor, the prop's tables, the winding and the pack SHALL each be labelled with their source. The hover's mixer at each take-off mass SHALL fall inside the class's band in `docs/reference-notes/heavy-quad-propulsion.md` §4, and never be tuned to it.

#### Scenario: The hover at each cargo
- **WHEN** the hover is solved on a full pack, in calm air on dry ground, at 0, 1, 1.7, 2 and 3 kg of cargo
- **THEN** at 1.7 kg (5.66 kg take-off mass) the mixer is within the class's 43–46 %, and each other cargo is inside the band the note's §4 gives for its mass

#### Scenario: The lift-off on the pilot's curves
- **WHEN** the drone lifts off from dry ground at 1.7 kg on a builder's curve (thr_mid 100, thr_expo 48) and on FpvPrep's 4UMA curve (12 / 62)
- **THEN** the stick at lift-off is inside the pilot's 20–35 % on the builder's curve. Both are printed with the OSD's number. Model 116's plant, flown on the same curves, fails this scenario.

### Requirement: A thunderstorm flight starts in a burst
A Severe thunderstorm flight SHALL start its storm chain at a point where a burst holds, chosen by the flight's seed. Lulls, half spells and shifts SHALL follow at D-146's timings (D-172).

#### Scenario: Every start is windy
- **WHEN** 1,000 thunderstorm flights start on different seeds
- **THEN** on every one the storm's slow speed at t = 0 is a burst's. Over each flight's first 600 s, the share of time in bursts, lulls and half spells is within 2 points of the chain's own

### Requirement: The player's yaw is the pilot's, and Calibrate sets the profile
A profile with no saved yaw PIDs SHALL fly the pilot's 4UMA yaw PIDs. Roll and pitch SHALL stay the builder's. Calibrate SHALL edit the profile's PIDs, the motor idle, TPA, feedforward, the deadbands and RC smoothing, in Betaflight 4.5's units and ranges. A saved file SHALL keep every value its pilot changed across the format change (D-173).

#### Scenario: Yaw responds as the pilot's drone
- **WHEN** a fresh profile flies a half-stick yaw step at hover with 1.7 kg
- **THEN** the rate reaches 63 % of its setpoint within 40 ms, against 87 ms on the builder's yaw, which is the known-wrong

#### Scenario: A saved file keeps the pilot's values
- **WHEN** the pilot's format-3 file (the 4UMA rates and a 12 / 12 throttle) is read
- **THEN** its 11 values fly as saved, every setting it leaves out takes today's default, and the first save writes format 4

### Requirement: Gusts near the ground pass at that height's mean
The wind field SHALL advect each height's eddies at that height's own mean wind (`w27-gusts.md` design 1).

#### Scenario: The integral time at 3 m
- **WHEN** plain Severe is sampled at 3 m over 4 seeds of 600 s
- **THEN** the along-wind integral time is 0.75–1.25 of L(z)/U(z). Model 116 reads 0.453, which is the known-wrong

### Requirement: Gusts are intermittent
The wind field's small scales SHALL be intermittent, keeping the field's variance (`w27-gusts.md` design 2; its exponent labelled with its source).

#### Scenario: The jolts at the arms' spacing
- **WHEN** the vertical air's increment over 0.32 m is sampled at 3 m in plain Severe
- **THEN** its kurtosis is at least 3.3 (model 116: 2.819, the known-wrong), and the variance is within 5 % of model 116's
