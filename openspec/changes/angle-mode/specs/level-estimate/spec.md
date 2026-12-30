# Spec Delta

## Purpose

The attitude the ANGLE mode levels to (D-196): the board's accelerometer as a sensor, Betaflight 4.5's attitude estimate on it and on the gyro, and the per-flight level error that makes a levelled drone pull to one side. The real controller levels to this estimate, never to the truth. What the estimate does under acceleration is derived from the source's arithmetic and unconfirmed in the field, so each such scenario stands beside a known-wrong that levels to the truth.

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
The attitude estimate SHALL be Betaflight 4.5.0's: a quaternion integrated on the latest value of a 200 Hz first-order low-pass of the filtered gyro, corrected toward the accelerometer's direction with a gain of `imu_dcm_kp`/10000 per second while the accelerometer reads between 0.9 and 1.1 g and not at all outside; ten times that gain disarmed, a hundred times for 0.5 s after 0.25 s of quiet following a disarm; run every 10 ms in acro and every 2 ms in ANGLE; its roll and pitch given in steps of 0.1°. It SHALL run in acro as in ANGLE and SHALL start a flight settled on the resting drone.

#### Scenario: The gyro it reads
- **WHEN** the filtered gyro has read a steady 100 °/s and reads 0 from one loop on
- **THEN** the rate the estimate integrates falls to 37 % of 100 °/s in 0.80 ms within 0.25 ms (a 200 Hz first-order low-pass run every loop), and a task takes its value as it stands, not a mean over the task's period

#### Scenario: It tracks a manoeuvre
- **WHEN** the drone flies 60 s of acro with rolls and flips and returns to a hover
- **THEN** the estimate is within 1.0° of the true roll and pitch 15 s after the hover begins

#### Scenario: It creeps under a held tilt
- **WHEN** the stick holds a 20.6° target (75 %) from the hover in ANGLE with the throttle held, 2 kg, calm
- **THEN** the true tilt runs ahead of the estimate at 4.9 °/s within 20 % between 1 s and 2 s, and is 30.8° at 3 s (27° to 35°) while the estimate reads the target within 2°

#### Scenario: The gate moves out with the speed
- **WHEN** the same stick is held with the height held, 2 kg, calm
- **THEN** the accelerometer's reading stays at or under 1.1 g within 0.01 g while the tilt creeps, and the true tilt is 26.7° at 2 s, 29.8° at 3 s and 35.9° at 6 s, each within 12 %; it does not stop at 24.6°, the gate's edge at rest

#### Scenario: A stick past the gate is let in as the drone speeds up
- **WHEN** the stick holds a 30° target from the hover with the height held, for 6 s
- **THEN** the true tilt is within 2° of the estimate for the first second, while the accelerometer reads above 1.1 g, and is 32.1° at 3 s and 41.8° at 6 s, each within 12 %

#### Scenario: It leans back after a cruise
- **WHEN** a 10° cruise in ANGLE with 2 kg ends with the stick centred and the throttle held
- **THEN** the drone's nose is 2° to 5° above level 3 s later while the estimate reads level within 0.2°, and both are within 1° of level 20 s later

#### Scenario: A switch soon after an acceleration
- **WHEN** the drone holds a true 20° tilt for 2 s from the hover in acro with its height held, and ANGLE is then switched on with the stick centred
- **THEN** the estimate reads 12.6° at the switch within 1.5°, and the true tilt is 8.1° 1 s after it and 6.1° 3 s after, each within 25 %, where levelling to the truth would leave under 1°

#### Scenario: It settles fast on the ground
- **WHEN** the drone is disarmed after a flight and its estimate is 5° off
- **THEN** the estimate is within 0.3° of the resting attitude 1.0 s after the disarm's quiet time

#### Scenario: The known-wrong has no creep
- **WHEN** the held-tilt flight is flown with the mode levelling to the true attitude
- **THEN** the true tilt is within 1° of 20.6° at 3 s, and the three scenarios above that give a tilt past the stick's fail

### Requirement: A level error is drawn for each flight
Each flight with an accelerometer SHALL draw a level error from the named stream `imu.level`: a magnitude read from a quantile table at one uniform draw (0° at 0, 0.4° at 0.70, 1.2° at 0.95, 2.5° at 1) and a direction uniform over 360°, independent of the load's placement, both recorded in the log's header. It SHALL enter only as the accelerometer's zero offset, g·tan ε along that direction; never as a force, a moment or a change to the pose. It SHALL not change an acro flight.

#### Scenario: The shares over many flights
- **WHEN** the draw is made on 10 000 consecutive seeds
- **THEN** 70 % within 1.5 points draw 0.4° or less, 25 % within 1.5 points draw between 0.4° and 1.2°, 5 % within 0.7 points draw more, none draws above 2.5°, and the directions' eight 45° sectors each hold 12.5 % within 1.5 points; a magnitude drawn uniform over 0 to 2.5° fails the first share

#### Scenario: The direction does not know the load
- **WHEN** the level error's direction and the load's drawn offset direction are compared on 10 000 seeds
- **THEN** the angle between them is spread over 0 to 180° with each 45° sector holding 25 % within 2 points

#### Scenario: The pull is the thrust's
- **WHEN** drones with 2 kg hover in ANGLE in calm air with the stick centred at level errors of 0.4°, 1.2° and 2.5° toward the right, the throttle held
- **THEN** each accelerates to the right at a mean of 0.072, 0.215 and 0.448 m/s² over the first second, within 15 %; its true roll is 1.16 times the level error after 1 s and 1.6 times after 3 s, each within 15 %, while the estimate reads level within 0.2°; and the logged net force holds no term but the rotors', the air's and the weight

#### Scenario: Left alone it grows, then settles
- **WHEN** the same three flights are left alone for 40 s
- **THEN** they have drifted 5.2, 15.2 and 30.7 m after 10 s, each within 20 %; the true roll peaks at 3.1, 2.8 and 2.5 times the level error, each within 20 %, between 8 s and 20 s; and from 30 s on the speed is within 35 % of 2.0, 4.5 and 7.2 m/s and no longer grows

#### Scenario: The right stick holds it
- **WHEN** the same three flights hold the right stick 4.8 %, 11.5 % and 20.1 % to the left from the start
- **THEN** from 1 s to 5 s the mean sideways acceleration is under 0.02 m/s² in each, and the true roll is within 0.2° of level

#### Scenario: Idling armed winds it in
- **WHEN** a drone with 2 kg and a level error of 2.5° stands armed in ANGLE on level ground with the throttle at 20 % for 3 s, and then lifts off
- **THEN** the I term grows at 37 units/s within 15 % while it stands, and after liftoff the roll passes the level error by a further 4° to 10° toward the pull (7.5° calculated) before it settles; with the throttle below `min_check` while it stands the I term is zero and the roll passes the level error by under 1°

#### Scenario: Acro does not read it
- **WHEN** one seeded acro flight is flown at level errors of 0° and 2.5°
- **THEN** every field of the step record that existed before this change is bit-identical in the two

#### Scenario: It is logged and replays
- **WHEN** a flight's log is read
- **THEN** the header's randomness entry names `imu.level`, both draws, their bounds and their values, and a headless replay draws the same values

### Requirement: An off-centre load leans and kicks the drone, and does not pull it
With no level error, a load placed off centre SHALL lean the drone toward its heavy side and leave it a sideways speed each time its moment arrives with the I term empty, at liftoff and after a throttle chop below `min_check`, and SHALL leave no steady pull in ANGLE; in acro the lean SHALL stay until the pilot takes it out. The load's placement draws (`build.placement`) SHALL be the existing ones, unchanged.

#### Scenario: In ANGLE the lean passes
- **WHEN** a drone with 2 kg whose centre of mass is 5 mm to the right lifts off in ANGLE with the stick centred, calm, and climbs to 2 m
- **THEN** its roll peaks at 0.71° to the right (0.4° to 1.1°) within 1 s of leaving the ground, is under 0.1° from 3 s on, its sideways acceleration from 3 s on is under 0.02 m/s², and it is left moving right at 0.12 m/s (0.06 to 0.20)

#### Scenario: It scales with the offset
- **WHEN** the same liftoff is flown at 10 mm and at 20 mm
- **THEN** the roll peaks at 1.42° and 2.85°, each within 35 %, and the speeds left are 0.24 and 0.49 m/s, each within 40 %

#### Scenario: A throttle chop brings it back
- **WHEN** the 5 mm drone hovers at 30 m in ANGLE, the throttle is cut below `min_check` for 0.5 s and brought back to the hover's
- **THEN** the I term is zero at the end of the cut, and the roll again peaks 0.4° to 1.1° toward the heavy side within 1 s of the throttle's return

#### Scenario: In acro it stays
- **WHEN** the 5 mm drone lifts off in acro with the stick centred
- **THEN** 3 s after leaving the ground its roll is between 1.0° and 3.2° to the right and it accelerates to the right at 0.2 to 0.55 m/s²

#### Scenario: The existing draws are untouched
- **WHEN** the placement draws of 100 seeds are compared before and after this change
- **THEN** every value is identical
