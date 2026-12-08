# Spec Delta

## Purpose

The rate loop's margins as a measured, tested quantity; how they move with the flight; the PID wobble that emerges where they are thin; and how the feed reads it (the pilot's ask of 2026-12-08, D-TBD-1, D-TBD-2). Every number is the design's hand calculation with its band; where the bench of task 1.1 lands outside a band, the cause is found and the design corrected before a test pins it. Nothing is tuned.

## ADDED Requirements

### Requirement: The rate loop's margins are measured from the flown loop
The tools SHALL give, for roll, pitch and yaw in a named flight state, the rate loop's gain crossover, phase margin, phase crossover, gain margin and the peak of 1/(1 + L). They SHALL take the controller from the flown filter sections, gains and state, and the plant from the sim's own propulsion at that state, checked against the response identified in a flown hover. They SHALL print the map over cargo, throttle state, pack charge and tune. Nothing SHALL be added to the sim core for it.

#### Scenario: The light hover
- **WHEN** the exact build (no per-flight draws) with 1 kg of cargo and a full pack hovers in still air and the loop is measured from 0.5 to 40 Hz (yaw's crossovers lie at 1.5 and 18.5 Hz)
- **THEN** roll crosses unity gain at 6.5 ± 0.7 Hz with 24 ± 5° of phase margin and reaches −180° at 10.8 ± 0.8 Hz with 5.8 ± 1.2 dB of gain margin; the peak of 1/(1 + L) is 2.9 ± 0.5 between 7 and 9 Hz; pitch's gain margin is at least 1 dB above roll's and yaw's at least 12 dB above it

#### Scenario: The envelope's ends
- **WHEN** the map is made with 0.8 kg at the rotor speed full throttle holds with no inflow, with 3 kg in a hover, and with 0.8 kg at the rotor speed 25 % throttle holds, each on a full pack
- **THEN** roll's gain margin is 3.3 ± 1.2 dB, 8.3 ± 1.2 dB and 9.3 ± 1.5 dB, in that order from least to most, and no state's is under 0 dB

#### Scenario: The plant from the propulsion agrees with the flown one
- **WHEN** a roll setpoint sine of 5 °/s is flown at 5, 8 and 11 Hz in the light hover and the ratio of the gyro to the roll mix is taken from the log
- **THEN** it equals the plant the map uses within 5 % in size and 3° in phase at each frequency

#### Scenario: The ring-down agrees with the map
- **WHEN** a roll setpoint doublet of ±20 °/s, 60 ms a side, is flown in the light hover with feedforward off
- **THEN** the roll rate rings at the frequency of the closed loop's pole continued from the map (7.3 Hz) and each peak-to-peak swing is the pole's decay a cycle (0.20) of the one a cycle before, each within how far that pole moves when the loop is changed by the plant check's own 5 % and 3° (± 0.28 Hz, ± 0.05); and the decay read as a damping ratio of one over twice the map's peak (0.36) falls outside that band

#### Scenario: Without the filter chain the loop is well damped
- **WHEN** the light hover is measured with every gyro and D-term filter off
- **THEN** roll's phase margin is above 40°, and the light hover's band fails on it

### Requirement: The margin moves with the flight, by the plant's own gains
The roll loop's gain margin SHALL fall with lighter cargo, a fuller pack and higher static thrust, and rise with their opposites, through the mass build, the rotors, the pack and Betaflight 4.5's own terms alone. No term outside those SHALL trim it.

#### Scenario: Cargo, pack and thrust each move it
- **WHEN** the map is printed for 0.8, 1, 2 and 3 kg in a hover; for a pack at 100, 50 and 20 % in the 1 kg hover; and for the hover, 75 % and full throttle with no inflow at 0.8 kg
- **THEN** roll's gain margin rises with each step of cargo and by 2.7 ± 0.7 dB from 0.8 to 3 kg; rises by 1.6 ± 0.5 dB from a full pack to 20 %; and falls by 2.3 ± 0.8 dB from the hover to full throttle

#### Scenario: Anti-gravity's push is Betaflight's
- **WHEN** the throttle command falls from 0.7 to 0.3 in 60 ms in a hover
- **THEN** the roll P term's boost peaks at 1.3–1.5 and the roll I gain at 8–11 times its value at rest, both within 10 % of rest again inside 0.4 s; with `anti_gravity` off neither moves

#### Scenario: The builder's bus makes 1.35 times the gain
- **WHEN** the thrust's response to a unit of duty at 10 Hz is measured at the hover's rotor speed on the drone and on a bench fixture of it on 8S with 800 KV motors (the winding's share of the resistance scaled with K_e², everything else drone.json's)
- **THEN** the fixture's is 1.35 ± 0.05 times the drone's, and the drone flying the same PIDs × 1.34 has the fixture's loop gain at 10 Hz within 5 %

### Requirement: The PID wobble emerges where the margin is thin, and nowhere else
A roll oscillation at the loop's phase crossover SHALL show in the camera's motion where the roll loop's gain margin is thin and SHALL stay at the hover's own floor where it is not. It SHALL come from the flown loop alone: no term in the renderer, the feed or the pose SHALL add it, and no constant SHALL be tuned to make it show.

#### Scenario: Heavy and gentle does not wobble
- **WHEN** a drone with 3 kg hovers for 60 s in Calm on 40 seeds, the per-flight draws on
- **THEN** its roll angle's RMS between 6 and 14 Hz is under 0.05° on every seed (computed 0.03°; flown 0.026–0.033° on 1000 fresh seeds), and at most 4 of the 40 seeds show a field by D-108's measure (flown: 14 of 1000 fresh seeds; a 60 s hover reads twenty of D-108's 3 s null windows against the same threshold, design 8)

#### Scenario: Light, fresh and hard wobbles on the builder's loop
- **WHEN** a drone with 0.8 kg and a full pack flies the builder's PIDs × 1.34, hovers, and takes a throttle step to full held for 1.0 s, on 200 seeds
- **THEN** over the hold the roll rate's spectrum peaks at 8.5–11 Hz; the roll angle's RMS between 6 and 14 Hz is at least 0.10° on at least half the seeds (computed 0.1–0.5°; flown 0.108° on the median seed) and above 3.5° on none; and roll's is at least 1.2 times pitch's on the median seed (computed 1.40: the punch's climb damps both modes within half a second, roll's to ζ 0.031 and pitch's to 0.076 at 1 s, design 8; flown 1.37)

#### Scenario: On the numbers as flown the same punch is smaller
- **WHEN** the same 200 punches fly the builder's numbers as they stand
- **THEN** the median roll RMS between 6 and 14 Hz is at most 0.8 of the builder's loop's (flown 0.078° against 0.108°, 0.71: the climb's inflow raises the builder's thin loop's damping twenty times over in the first second and the numbers' by 1.4 times, so the loop's punch is smaller than the hand's 0.2° and more, design 8)

#### Scenario: The known-wrongs fail it
- **WHEN** the light, fresh, hard punch is flown with every gyro and D-term filter off, again with 3 kg in place of 0.8 kg, and again with pitch flying roll's loop (its gains scaled by the inertias' ratio)
- **THEN** without the filters the spectrum has no peak at 8.5–11 Hz above twice its level at 4–6 Hz, with 3 kg fewer than half the seeds reach 0.10°, and with pitch on roll's loop roll's lead on the median seed is under 1.2: each fails the scenario

#### Scenario: The wobble is the body's
- **WHEN** a wobbling flight's log is replayed without Unity
- **THEN** every state record matches bit for bit, and the camera's roll between 6 and 14 Hz in the pose history equals the body's own with the frame's elastic turn, to rounding

### Requirement: The feed reads the wobble as a twist about the picture's centre
The feed's line-by-line read SHALL turn a roll oscillation of the camera into a twist of each field's rows about the picture's centre, of the size the rows' read times give, with no smoothing; a pitch oscillation SHALL move the centre.

#### Scenario: A 10 Hz roll twists a field
- **WHEN** the camera's history holds a roll of 0.20° amplitude at 10 Hz and a field is built whose read spans the roll's zero crossing
- **THEN** the first and last rows' rotations differ by 0.218 ± 0.005° about the optical axis, and the centre of the picture moves under 0.001°

#### Scenario: A 5 Hz roll twists half as much
- **WHEN** the same roll is at 5 Hz
- **THEN** the first and last rows differ by 0.113 ± 0.005°

#### Scenario: A pitch bob moves the centre
- **WHEN** the camera's history holds a pitch of 0.30° amplitude at 5 Hz
- **THEN** the centre of the picture moves by the pitch itself at each row's read, up to 0.30° over the fields, with no rotation about the optical axis
