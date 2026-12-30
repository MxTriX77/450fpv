# Spec Delta

## Purpose

The attitude the ANGLE mode levels to (D-196): the board's accelerometer as a sensor, Betaflight 4.5's attitude estimate on it and on the gyro, and the per-flight level error that makes a levelled drone pull to one side. The real controller levels to this estimate, never to the truth, and a pilot meets the difference.

## ADDED Requirements

### Requirement: The board reads an accelerometer
The board SHALL carry an accelerometer sampled once a 1 ms step: the specific force at the board's place in body axes (the acceleration of that point less gravity), plus the flight's level error as a zero offset, in codes of 1/2048 g clipped at ±16 g, through Betaflight's second-order low-pass at `acc_lpf_hz`.

#### Scenario: At rest it reads gravity
- **WHEN** the drone rests level on the ground with no level error
- **THEN** the reading is 1.000 g up within 0.001 g, and 0 along the other two axes within 0.001 g

#### Scenario: In a held tilt it reads the thrust, not gravity
- **WHEN** the drone holds 20° of tilt from the hover with its height held, in the first 0.5 s
- **THEN** the reading lies along the body's up axis within 1° and measures 1.064 g within 0.01 g

#### Scenario: In free fall it reads nothing
- **WHEN** the drone falls disarmed from 30 m
- **THEN** the reading is under 0.05 g for the first 0.5 s

#### Scenario: A crash clips
- **WHEN** the drone strikes the ground at 10 m/s
- **THEN** no axis reads beyond 16 g

### Requirement: The estimate is Betaflight's
The attitude estimate SHALL be Betaflight 4.5.0's: the filtered gyro's mean integrated on a quaternion, corrected toward the accelerometer's direction with a gain of `imu_dcm_kp`/10000 per second while the accelerometer reads between 0.9 and 1.1 g and not at all outside; ten times that gain disarmed, a hundred times for 0.5 s after 0.25 s of quiet following a disarm; run every 10 ms in acro and every 2 ms in ANGLE; its roll and pitch given in steps of 0.1°. It SHALL run in acro as in ANGLE and SHALL start a flight settled on the resting drone.

#### Scenario: It tracks a manoeuvre
- **WHEN** the drone flies 60 s of acro with rolls and flips and returns to a hover
- **THEN** the estimate is within 1.0° of the true roll and pitch 15 s after the hover begins

#### Scenario: It creeps under a held tilt
- **WHEN** the stick holds a 20.6° target (75 %) from the hover in ANGLE with the throttle held, 2 kg, calm
- **THEN** the true tilt runs ahead of the estimate at 4.9 °/s within 20 % between 1 s and 2 s, and is 30.8° at 3 s (27° to 35°) while the estimate reads the target within 2°; with the height held instead, the creep stops within 1.5° of 24.6°, where the accelerometer reads 1.1 g

#### Scenario: Past the gate it does not
- **WHEN** the stick holds a 30° target from the hover with the height held, for 3 s
- **THEN** the true tilt stays within 0.5° of the estimate once the target is reached

#### Scenario: It leans back after a cruise
- **WHEN** a 10° cruise in ANGLE with 2 kg ends with the stick centred and the throttle held
- **THEN** the drone's nose is 2° to 5° above level 3 s later while the estimate reads level within 0.2°, and both are within 1° of level 20 s later

#### Scenario: It settles fast on the ground
- **WHEN** the drone is disarmed after a flight and its estimate is 5° off
- **THEN** the estimate is within 0.3° of the resting attitude 1.0 s after the disarm's quiet time

#### Scenario: The known-wrong has no creep
- **WHEN** the held-tilt flight is flown with the mode levelling to the true attitude
- **THEN** the true tilt is within 1° of 20.6° at 3 s, and the creep scenario fails

### Requirement: A level error is drawn for each flight
Each flight with an accelerometer SHALL draw a level error from the named stream `imu.level`: a magnitude read from a quantile table at one uniform draw (0° at 0, 0.4° at 0.70, 1.2° at 0.95, 2.5° at 1) and a direction uniform over 360°, both recorded in the log's header. It SHALL enter only as the accelerometer's zero offset, g·tan ε along that direction; never as a force, a moment or a change to the pose. It SHALL not change an acro flight.

#### Scenario: The shares over many flights
- **WHEN** the draw is made on 10 000 consecutive seeds
- **THEN** 70 % within 1.5 points draw 0.4° or less, 25 % within 1.5 points draw between 0.4° and 1.2°, 5 % within 0.7 points draw more, none draws above 2.5°, and the directions' eight 45° sectors each hold 12.5 % within 1.5 points

#### Scenario: The pull is the thrust's
- **WHEN** drones with 2 kg hover in ANGLE in calm air with the stick centred at level errors of 0.4°, 1.2° and 2.5° toward the right, the throttle held
- **THEN** each accelerates to the right at a mean of 0.072, 0.215 and 0.448 m/s² over the first second, within 15 %; its true roll is 1.16 times the level error after 1 s and 1.6 times after 3 s, each within 15 %, while the estimate reads level within 0.2°; and the logged net force holds no term but the rotors', the air's and the weight

#### Scenario: The right stick holds it
- **WHEN** the same three flights hold the right stick 4.8 %, 11.5 % and 20.1 % to the left from the start
- **THEN** from 1 s to 5 s the mean sideways acceleration is under 0.02 m/s² in each, and the true roll is within 0.2° of level

#### Scenario: Acro does not read it
- **WHEN** one seeded acro flight is flown at level errors of 0° and 2.5°
- **THEN** every field of the step record that existed before this change is bit-identical in the two

#### Scenario: It is logged and replays
- **WHEN** a flight's log is read
- **THEN** the header's randomness entry names `imu.level`, both draws, their bounds and their values, and a headless replay draws the same values

### Requirement: An off-centre load leans the drone at liftoff and does not pull it
With no level error, a load placed off centre SHALL lean the drone toward its heavy side as it leaves the ground and whenever the throttle moves, and SHALL leave no steady pull in ANGLE; in acro the lean SHALL stay until the pilot takes it out. The load's placement draws (`build.placement`) SHALL be the existing ones, unchanged.

#### Scenario: In ANGLE the lean passes
- **WHEN** a drone with 2 kg whose centre of mass is 5 mm to the right lifts off in ANGLE with the stick centred, calm, and climbs to 2 m
- **THEN** its roll peaks between 0.5° and 2.5° to the right within 1 s of leaving the ground, is under 0.15° from 3 s on, and its sideways acceleration from 3 s on is under 0.02 m/s²

#### Scenario: In acro it stays
- **WHEN** the same drone lifts off in acro with the stick centred
- **THEN** 3 s after leaving the ground its roll is between 1.0° and 3.2° to the right and it accelerates to the right at 0.2 to 0.55 m/s²

#### Scenario: The existing draws are untouched
- **WHEN** the placement draws of 100 seeds are compared before and after this change
- **THEN** every value is identical
