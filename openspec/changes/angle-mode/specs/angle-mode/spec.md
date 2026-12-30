# Spec Delta

## Purpose

The controller's ANGLE (self-levelling) mode beside acro (D-196): Betaflight 4.5's own law on the pilot's saved settings, its switching, the flight effects it must show by calculation with nothing added for them, its log and its cost. Every number is the design's hand calculation with its band (`tools/flightbench/handcalc/angle_mode.py`); a miss is a finding about the model or the calculation, never a constant to tune.

## ADDED Requirements

### Requirement: The controller flies Betaflight 4.5's ANGLE mode
While the ANGLE switch is on and the board has an accelerometer, the flight controller SHALL set the roll and pitch rate setpoints by Betaflight 4.5.0's level law: the angle target is `angle_limit` times the stick's rate setpoint over the full-stick rate; the rate asked is the target less the estimated angle times `angle_p_gain`/10, plus the angle feedforward and the earth-referenced share of the yaw setpoint, the estimated angle taken less `acc_trim_roll` or `acc_trim_pitch`, through a 50 Hz third-order low-pass; the yaw setpoint is scaled by the cosine of the larger angle target. The rate loop beneath SHALL be the acro one, with the roll and pitch feedforward term zero and I-term relax's threshold at 8 °/s. The defaults SHALL be `angle_limit` 45 and `angle_p_gain` 30 (the pilot's saved profiles) and Betaflight's for the rest; `thr_corr_value`, `level_race_mode` and `imu_dcm_ki` other than their defaults SHALL be refused.

#### Scenario: The stick's angle
- **WHEN** the right stick is held at 25, 50, 75 and 100 % on the player's default rates (50 / 250 °/s, expo 0.45, deadband 4) in ANGLE
- **THEN** the angle target is 3.4, 9.6, 20.6 and 45.0°, each within 0.1°, and 1.5 s after the stick is set the estimated tilt is within 1° of the target less the level loop's lag behind the accelerometer's creep, `imu_dcm_kp`·sin(the true tilt) over its 3.0 /s (0.3, 0.9, 2.0 and 3.7°)

#### Scenario: The level loop's time
- **WHEN** the drone has held 20.6° of roll target for 1 s from the hover in ANGLE, no wind, 2 kg, and the stick is centred in one RC frame
- **THEN** the estimated tilt falls to 37 % of its start in 0.40 s (0.33 to 0.50 s) and does not pass level by more than 1.5°

#### Scenario: Yaw turns about the vertical
- **WHEN** the drone cruises at a steady 20° of pitch target in ANGLE and the yaw stick asks 100 °/s for a full turn
- **THEN** the yaw setpoint is 94 °/s within 1 °/s, the estimated pitch stays within 6° of 20° and the estimated roll within 6° of level at the 22 m/s that tilt settles at (the air on the turning airframe; 1.3° without it); with `angle_earth_ref` 0 the estimated roll or pitch wanders by more than 9°

#### Scenario: The accelerometer's trim is flown
- **WHEN** a flight is built with `acc_trim_roll` 20 (2.0°) and hovers in ANGLE with the stick centred and no level error
- **THEN** the estimated roll settles at 2.0° within 0.2°, the side an imported Betaflight trim of that sign gives

#### Scenario: A setting it does not model is refused
- **WHEN** a flight is built with `thr_corr_value` 20, with `level_race_mode` ON, or with `imu_dcm_ki` 10
- **THEN** the controller refuses each at construction, naming the setting

#### Scenario: No accelerometer, no mode
- **WHEN** a flight without an accelerometer flies with the ANGLE switch on
- **THEN** it flies acro, bit for bit the same flight with the switch off but for the logged switch bit

### Requirement: Acro keeps its bits
A flight whose ANGLE switch is never on SHALL fly exactly as before this change: with the accelerometer and at any level error, every field of the step record that existed before SHALL be bit-identical to the same seed and inputs flown without the accelerometer, to the log's last step, a DROP failsafe included. The one exception SHALL be an AUTO-LAND failsafe's landing, which the mode levels as Betaflight does.

#### Scenario: The same flight with and without the board's accelerometer
- **WHEN** a 60 s seeded flight with stick activity, wind and contacts is flown twice in acro, once with the accelerometer and a level error of 2.5°, once without the accelerometer
- **THEN** every field of the step record that existed before this change is identical in the two logs at every step to the last, and the events are the same

#### Scenario: The goldens
- **WHEN** every golden flight is flown on the build with this change
- **THEN** each matches its pin from before the change, with no re-record

### Requirement: Switching is Betaflight's, at any time and attitude
The mode SHALL follow the switch at every RC frame, armed or disarmed, on the ground or in the air, at any attitude. At entry the rate setpoint SHALL rise through the 50 Hz filter from that filter's kept state; the I term SHALL be kept; at exit the setpoint SHALL be the stick's acro rate at once. Nothing else SHALL ramp, reset or step. While the controller's failsafe is in its stage 2 the mode SHALL be on, and not before it: through the signal's loss, the hold and stage 1 the mode SHALL be what the last frame's switch made it.

#### Scenario: The switch's own ramp
- **WHEN** ANGLE is switched on in a 22.7° cruise with the stick centred
- **THEN** the roll and pitch setpoint reaches 90 % of its new value 9.2 ms after the frame that read the switch (8 to 11 ms), no motor's command changes by more than 1.0 % of its range in one 4 kHz loop, and the I term in the loop after the switch equals the I term before it

#### Scenario: The known-wrong steps
- **WHEN** the same switch is flown with the 50 Hz filter bypassed
- **THEN** a motor's command changes by more than 5 % of its range in one loop, and the scenario above fails

#### Scenario: Out of acro at speed and back
- **WHEN** ANGLE is switched on and off ten times, 0.5 s apart, in a 15 m/s cruise with the stick held at 30 %
- **THEN** the drone stays in controlled flight, each entry asks a rate of 3.0 °/s per degree between the estimate and the target within 5 %, and each exit's setpoint is the stick's acro rate within one RC frame

#### Scenario: From inverted
- **WHEN** ANGLE is switched on with the drone upside down at 30 m of height, at the hover's throttle, the stick centred
- **THEN** the rate asked is 540 °/s within 5 % at first, the mixer's saturation is logged, and the drone is within 10° of level in under 2.0 s

#### Scenario: On the ground
- **WHEN** the drone stands armed in ANGLE on a 5° slope with the throttle at 20 % for 2 s, then with the throttle below `min_check`
- **THEN** the roll or pitch setpoint is 15 °/s within 1 °/s, the I term grows at 73 units/s within 15 % while the throttle is up and is zero below `min_check`

#### Scenario: On at launch and at arm
- **WHEN** a flight starts with the switch already on and arms
- **THEN** it arms as with the switch off and is in ANGLE from its first armed loop

#### Scenario: The failsafe's landing levels
- **WHEN** the line breaks in a 20° banked acro flight with `failsafe_procedure` AUTO-LAND and `failsafe_off_delay` 10 (1.0 s), the switch off
- **THEN** the mode is off through the 1.5 s before stage 2 and on from the step stage 2 begins; the estimated bank is 1.2° when the motors stop 1.0 s later (under 2.5°), and with `failsafe_off_delay` 30 it is under 0.5° 2 s after stage 2 begins

#### Scenario: A DROP failsafe is untouched
- **WHEN** the same flight is flown with `failsafe_procedure` DROP, once with the accelerometer and once without
- **THEN** the mode's flag is never set, and every field of the step record that existed before this change is bit-identical in the two logs to their last step

### Requirement: The climb at the switch comes from the rotors alone
Switching to ANGLE in tilted flight with the throttle held SHALL make the drone climb by the thrust turned upright and the levelled rotors' own gain, with no force or moment added by the mode.

#### Scenario: The climb's size
- **WHEN** a drone with 2 kg and a full spool, in calm air, is trimmed level in acro at a 10° tilt, at a 22.7° tilt, and held at 30° at 5 m/s with its height held, and ANGLE is switched on with the stick centred and the throttle held
- **THEN** the height gained 3 s after the switch is 0.9 to 3.9 m, 5.3 to 16.1 m and 3.9 to 9.2 m, and the thrust over the weight 0.5 s after it is 1.02 to 1.14, 1.15 to 1.58 and 1.11 to 1.26

#### Scenario: Nothing is added
- **WHEN** the three flights' logs are read
- **THEN** at every step the logged net force is the sum of the logged rotor, aerodynamic, contact and line forces and the weight to rounding, and integrating the rotors' own steady thrust at the logged speeds, tilts and rotor speeds reproduces each logged height at 3 s within 10 %

#### Scenario: Easing the throttle holds the height
- **WHEN** the 30° flight is repeated with the throttle brought to the hover's at the switch
- **THEN** the height gained at 3 s is under half of the held-throttle flight's

### Requirement: The stick a thrust and a load need is the calculated one
In ANGLE the sideways acceleration SHALL be the thrust's sideways part over the mass, and the tilt a speed needs SHALL be the airframe's drag over the weight, so that less throttle or a lighter drone needs more stick, by the design's tables.

#### Scenario: Less thrust, more tilt
- **WHEN** a drone with 2 kg holds a thrust of 1.0, 0.6 and 0.4 of its weight in ANGLE and the stick asks 5.9°, 9.8° and 14.8° from the hover's attitude
- **THEN** the sideways acceleration at the moment the true tilt first reaches the asked angle is 1.0 m/s² within 10 % in each, and at any moment it is the thrust over the mass times the sine of the true tilt within 5 %

#### Scenario: A lighter drone, more tilt
- **WHEN** drones with 0, 2 and 3 kg fly level at 10 m/s in calm air in ANGLE
- **THEN** the mean tilt over 5 s is 6.2°, 4.3° and 3.7°, each within 20 %, and falls as the load rises; at 15 m/s 14.2°, 9.2° and 7.8° within 20 %

#### Scenario: The loop is slower on eased throttle, not weaker
- **WHEN** a 10° stick step is flown in ANGLE at the hover's thrust and at 0.6 of it with 2 kg
- **THEN** the estimated tilt is within 1.5° of 10° after 1.5 s in both, and the gyro reaches half of the level loop's demanded rate later at the eased throttle than at the hover's

### Requirement: The mode's other effects fall out
Height lost on tilting, the lean the estimate leaves, wind drift and the top speed at the angle limit SHALL each come from the existing flight model and the estimator, within the design's bands.

#### Scenario: Height lost as the tilt grows
- **WHEN** a hovering drone with 2 kg takes a 20.6° stick (75 %) in ANGLE with the throttle held
- **THEN** it has lost 2.6 m of height 3 s later (1.7 to 3.5 m) and sinks at 2.3 m/s (1.5 to 3.1), at a true tilt of 30.8° (27° to 35°)

#### Scenario: A level drone drifts with the wind
- **WHEN** a drone with 2 kg hovers in ANGLE with the stick centred and no level error in a steady 2 m/s and 3 m/s wind
- **THEN** its mean acceleration downwind over the first second is 0.072 and 0.121 m/s², each within 30 %

#### Scenario: The top speed at the limit
- **WHEN** drones with 0 and 2 kg hold full forward stick in ANGLE with the height held
- **THEN** they settle at 26.4 and 32.4 m/s, each within 15 %, at a tilt of 45° within 2°

### Requirement: The mode is logged, replays and costs little
The ANGLE switch SHALL be part of the logged stick sample and SHALL replay exactly without Unity. The mode's state SHALL be in the step record, its settings and the accelerometer in the header, and each change of mode an event with the estimated and the true roll and pitch and whether the switch or a failsafe made it. Logs of the format before SHALL still be read. The step SHALL allocate nothing and use IEEE basic operations only.

#### Scenario: It replays
- **WHEN** a 60 s flight with twenty switches, wind and a landing is logged and replayed headless
- **THEN** every record matches bit for bit, Debug against Release and the editor against the tools included

#### Scenario: An old log reads
- **WHEN** a log of the format before this change is opened
- **THEN** it is read over its own record size, shows the switch off at every step, and a replay refuses it by its model number as before

#### Scenario: The crash report names the mode
- **WHEN** a flight that crashed in ANGLE with a level error of 2.5° is summarised
- **THEN** the report gives the mode at the crash, the times of the switches and the estimate's distance from the true attitude at the last switch within 0.1°

#### Scenario: The cost
- **WHEN** the step is timed on AC power with the power mode printed, 60 s in acro and 60 s in ANGLE
- **THEN** the mode's parts add under 0.05 µs a step in acro and under 0.5 µs in ANGLE, and the step allocates 0 B after the first
