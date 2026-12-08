# Spec Delta

## Purpose

The board's gyro as a sensor (the scope's B4, inventory row LA-010; D-TBD-3 to D-TBD-5): the ICM-42688-P as Betaflight 4.5 sets it, reading the board's rate at its own instants; what a damaged prop does to its reading, to the D term and to its motor; and the propwash through it, with the ideal gyro as the known-wrong. Every number is the design's hand calculation with its band; a miss is a finding, never a tuning target.

## ADDED Requirements

### Requirement: The controller reads the board's gyro
The flight controller SHALL read the frame's rate through a model of the board's ICM-42688-P as Betaflight 4.5 configures it: samples at 8 kHz of the board's rate at their own instants, with no lag from the plant's step; a second-order 258 Hz anti-alias section and the output section at 2096 Hz; rate noise of 0.0028 °/s/√Hz from the named stream `imu.noise`; 16-bit codes of 1/16.4 °/s clipped at the code range; then Betaflight's own chain in the board's order. It SHALL use IEEE basic operations only in the step, allocate nothing, and replay bit for bit.

#### Scenario: The chain's delay and gain
- **WHEN** the board turns with an amplitude of 10 °/s at 10 Hz, the noise off
- **THEN** the reading lags it by 0.98 ± 0.03 ms with its amplitude within 0.2 %; a 150 Hz turn reads 0.947 ± 0.010 of its size and a 230 Hz turn 0.783 ± 0.010

#### Scenario: The noise floor
- **WHEN** the board is still for 10 s
- **THEN** the reading's RMS is 0.050 ± 0.006 °/s, its spectrum from 5 to 100 Hz is flat at 0.0028 °/s/√Hz within 20 %, and no draw passes 3.46 times the stream's σ

#### Scenario: The codes and the range
- **WHEN** the board turns at 2500 °/s
- **THEN** the reading is 1998.0 °/s, and every reading is a whole multiple of 1/16.4 °/s

#### Scenario: The step adds no lag
- **WHEN** the roll rate rises at a constant 500 °/s² under two rotors' held duties, with the sensor's sections and noise off
- **THEN** each loop's sample equals the true rate at that loop's instant within 0.2 °/s, where model 112's ramp reads 0.375 °/s low

#### Scenario: The fold is the board's
- **WHEN** a 2.5 kHz tone of 100 °/s is put on the board's rate at the sensor
- **THEN** the 4 kHz loop's gyro shows a line at 1.5 kHz, its level the product of the sensor's sections' and LPF2's own responses at 2.5 kHz within 10 %, and nothing between 4 and 500 Hz above the floor

#### Scenario: It replays, allocates nothing and says what flew
- **WHEN** a 60 s flight with the sensor is logged and replayed without Unity
- **THEN** every record matches bit for bit, the step allocates 0 B after the first, the header names the sensor's values and its stream, and the step's cost rises by under 2 µs on AC power

#### Scenario: Model 112's reading is kept
- **WHEN** each golden flies with `FlightSetup.Gyro` null
- **THEN** it is model 112's pin bit for bit, and the app's one place that builds a flight names no such switch

### Requirement: The record carries the loop's terms
The step record SHALL carry the roll, pitch and yaw P, D and feedforward terms of the step's last loop beside the I term and the gyro's reading, so that a log shows what the loop did.

#### Scenario: The terms add up
- **WHEN** a flight's log is dumped at a step where the mixer delivers the whole demand
- **THEN** `fc.pterm`, `fc.iterm`, `fc.dterm` and `fc.fterm` sum, per axis, to the PID sum that made that step's logged motor commands, to rounding

### Requirement: A damaged prop shows in the gyro, in the D term and in its motor
A prop that has lost material SHALL raise the gyro's reading at its rotor's frequency, SHALL put a line at that frequency into the D term where the RPM notches let it through, and SHALL change its motor's speed, current and winding temperature by the thrust it must make up and the torque that thrust costs, each by the blades' and the rotor's own laws.

#### Scenario: The gyro reads it
- **WHEN** one blade of one prop has lost its outer 12.7 mm and the drone hovers for 120 s with 1 kg on four seeds, each against the same seed with sound props
- **THEN** the raw gyro's RMS between 100 and 250 Hz is at least 5 times the sound drone's on roll on every seed (computed 13; flown 16.6–50.1), and on yaw the four damaged drones' band, pooled, is at least 1.5 times the four sound drones' (flown 3.1–3.2, not the hand's 40: the sound floor is the frame's own vibration, and the arms' in-plane bend passes about 0.15 of the damaged rotor's pull, design 11)

#### Scenario: The D term carries a line, not work
- **WHEN** the same two drones hover, and then descend at 15 % throttle
- **THEN** in the hover the roll D term's amplitude at the damaged rotor's frequency stays under 0.01 PID unit on every seed; in the descent it stays under 0.5 unit on every seed, and the four damaged drones' line, pooled, is at least 2 times the four sound drones' (flown 6.5–8.7, not the hand's 137: at 15 % the drone falls through its ring into the windmill state, whose buffeting is the sound drone's floor at the rotor's frequency, design 11)

#### Scenario: Its motor turns faster and runs cooler
- **WHEN** the damaged drone has hovered for 120 s, against the same seed with sound props
- **THEN** the damaged rotor's motor turns at least 2 % faster than its sound self, draws at least 1 % less current and its winding is at least 0.3 °C cooler (flown +4.0–4.15 %, −2.05 to −2.11 %, −0.58 to −0.80 °C on 40 seeds). The lost tip takes more of the rotor's torque than of its thrust (0.907 against 0.932, the blades' own sum), so at the thrust it makes up the torque, the current and the heat fall: the hand's "hotter" is reversed by the physics (design 11)

### Requirement: The propwash wobble emerges through the sensor, and an ideal gyro fails it
The wobble of a descent and of its arrest SHALL emerge from the rotors' ring and wash acting on the rate loop through the sensor: slow, broad and on every axis in the descent, at the loop's own mode in the arrest. A gyro with no chain SHALL fail the arrest's test.

#### Scenario: The punch state's peak
- **WHEN** the map is made at the arrest's state (0.8 kg, a full pack, the rotors at full throttle with no inflow) with the sensor
- **THEN** roll's peak of 1/(1 + L) is 7.5 ± 1.0 between 8 and 10.5 Hz (flown 7.46 at 8.51 Hz; the hand's 6.0 corrected for 1.1's map at this state and the sensor's net 0.20 ms over model 112's ramp, design 12)

#### Scenario: The ideal gyro fails it
- **WHEN** the same map is made with a gyro that reads the true rate with no chain
- **THEN** its peak is 0.76 ± 0.05 of the sensor's (flown 5.66 against 7.46), under the scenario's lower edge, 6.5

#### Scenario: The arrest rings at the loop's mode
- **WHEN** the drone with 0.8 kg arrests a 9 m/s descent with a full punch on 200 seeds, with the sensor and with the ideal gyro on the same seeds
- **THEN** the roll rate's spectrum over the arrest peaks at 8–11 Hz, and its RMS between 6 and 12 Hz with the sensor is 1.17 ± 0.08 times the ideal gyro's

#### Scenario: The descent wallows on every axis
- **WHEN** the drone with 0.8 kg sinks into its ring at 25 % throttle on 40 seeds
- **THEN** roll and pitch both move, their RMS between 3 and 8 Hz within a factor of 2 of each other, and the roll rate's spectrum peaks at 3–6 Hz (flown 4.8 Hz over 400 seeds: the body integrates the ring's torque, so the rate peaks under the loop's own 5.5 Hz, design 12)

#### Scenario: The descent's known-wrongs fail it
- **WHEN** the same descent is flown at the arrest's loop gain (the builder's numbers × 2.36), and again with no vortex ring
- **THEN** at the arrest's gain the roll rate's spectrum peaks above 6 Hz, and with no ring the lesser axis's RMS between 3 and 8 Hz is under the visible line (0.088°)
