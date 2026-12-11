# Spec Delta

## Purpose

The pilot's model-113 flight of 2026-12-11 (D-171 to D-173; ledger P47–P54). Each band below comes from its diagnosis or reference note, and the unit that builds it pins the literal.

## ADDED Requirements

### Requirement: The drone hovers and lifts off where the heavy class does
The plant SHALL be the heavy 10-inch class's on its published and measured benches (D-171). The motor, the prop's tables, the winding and the pack SHALL each be labelled with their source. The hover's mixer at each take-off mass SHALL fall inside the class's band in `docs/reference-notes/heavy-quad-propulsion.md` §4, and never be tuned to it.

#### Scenario: The hover at each cargo
- **WHEN** the hover is solved on a full pack, in calm air on dry ground, at 0, 1, 1.7, 2 and 3 kg of cargo, on the three-blade prop's tables (D-174)
- **THEN** at 1.7 kg (5.66 kg take-off mass) the mixer is within the class's three-blade band in `docs/reviews/w27-propulsion.md` §2.1 (42.1–43.8 %, with the band's own spread as its tolerance), and each cargo's row is printed beside the note's. Model 117's two-blade plant (49.6 %) is the known-wrong

#### Scenario: The lift-off on the pilot's curves
- **WHEN** the drone lifts off from dry ground at 1.7 kg on the player's default curve (thr_mid 100, thr_expo 48), and on the pilot's saved 12 / 12 and FpvPrep's 4UMA 12 / 62
- **THEN** the stick at lift-off on the default curve is inside the pilot's 20–35 % of the OSD. The other two curves are printed with their OSD numbers, and the wet holds of `w27-liftoff-yaw.md` beside them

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

### Requirement: A prop in the ground grinds, and its ESC protects a stall
A resting blade SHALL bear on soil as a plastic face and cut its groove pass by pass, and a rotor SHALL keep turning against what it grinds (`w27-prop-damage.md` design G). The ESC SHALL fly BLHeli_S's low-rpm duty limit, stall restarts and stop, as its source sets them (design E).

#### Scenario: Grinding in soil
- **WHEN** a drone rests a prop on dry crust and holds 0.4 of stick for 2 s
- **THEN** the rotor turns at least 20 times and the gap does not pack within 0.1 s. Model 116 makes 0.5 turns and packs at 0.03 s, which is the known-wrong

#### Scenario: A held rotor draws the low-rpm limit
- **WHEN** a rotor is held under 300 rpm at 0.4 of stick
- **THEN** its current stays at or under 25 A. Model 116 draws 94.7 A, which is the known-wrong

### Requirement: A broken blade loads its bearings
The rotor's unbalance pull SHALL load its motor's bearings through the brinell law and their fatigue life (design B).

#### Scenario: A root break dents a bearing
- **WHEN** a blade breaks at its root in a hover
- **THEN** a bearing brinells within 1 s. Model 116 pulls 299 N with no motor event, which is the known-wrong

### Requirement: A wall met edge-on cuts the blades back
A blade's bend past its elastic flap SHALL take the crush branch (design S).

#### Scenario: A near-level drone into masonry at 10 m/s
- **WHEN** the edge-on passes of `--strike-one wall 10 1` are flown
- **THEN** no pass leaves a tip more than 2.86 mm past the face. On model 116, 9 of 9 passes are past, which is the known-wrong
