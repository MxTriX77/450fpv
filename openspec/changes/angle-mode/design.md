# Design: angle-mode

Every number is labelled **pilot / measured / published / derived / assumed**. "Published" for Betaflight means its 4.5.0 source, read on 2026-12-30 at `raw.githubusercontent.com/betaflight/betaflight/4.5.0/src/main/` (GPL: read, never copied; the file is named with each constant). The hand numbers are `tools/flightbench/handcalc/angle_mode.py`'s (run it: `python tools/flightbench/handcalc/angle_mode.py`), a model apart from the sim's code, on `drone.json`'s own tables. They were made with no sim running, so **task 1.5's bench runs first and any number outside its band is corrected here, with its cause, before a test pins it** (never the code tuned to the number).

## Context

- **The controller** (`Control/FlightController.cs`) is Betaflight 4.5 in acro at its real 4 kHz, four loops a 1 ms step: the RC frame every 16 loops (rates, feedforward, arming), the filter chain, the PID, the mixer. Its class comment names every other mode as absent. Its state is `FcState`, inside `FlightState`, logged whole and replayed.
- **The board has a gyro** (`Flight/GyroSensor.cs`, the ICM-42688-P as Betaflight sets it) and no accelerometer. Nothing estimates attitude.
- **The stick sample** (`Control/StickSample.cs`) carries four axes, `Arm` and `Failsafe`; the step record logs it (`stick.*`, flags bits 1 and 3) and replay reads it back.
- **The load's placement is already drawn** (`Flight/BuildTolerance.cs`, stream `build.placement`, D-086): the bottle ±5 mm across and ±15 mm along, the packs, the coil, the leads. Goldens fly none (`FlightSetup.Placement` null); the app's flights do.
- **A switch is already bound in Calibrate** (`Input/Radio/RestartSwitch.cs`'s `SwitchChoice`): flip a switch, the axis or button that moved by a quarter of its range and held is taken, the sticks and the arm switch are never offered. It stores an axis and one threshold.
- **The OSD's flight-mode element** (`UI/Osd/FlightOsd.cs`, row 0 from column 0) reads "AIR" armed and "DISARMED" disarmed (D-057).
- **The physics line** is at model 138 and log format 79 as this is written. This change's model, format, header-tag and event numbers are **assigned at landing** (D-072); none is named here.

## Goals / Non-Goals

**Goals:** Betaflight 4.5's ANGLE mode as its source runs it, on an attitude estimate as its source makes it; every effect of the mode on this drone calculated before it is flown, the calculations kept as acceptance tests; one drawn physical parameter for the pull; the switch bound by flipping it; "ANGL" on the OSD; acro untouched to the bit.

**Non-Goals:** see the proposal. At design level also: no second controller (the level loop only makes the rate loop's setpoint); no new thread, no allocation, no `System.Math` transcendental (DetMath only).

## Decisions

### 1. The controller is Betaflight 4.5.0's `pidLevel`, on the settings the pilot's quads carry

**The law** (published: `flight/pid.c` `pidLevel`, `pidController`; `pid_init.c`; `fc/rc.c`), per 4 kHz loop, for roll and pitch while ANGLE is on:

```
angleTarget   = angle_limit × setpointRate / maxRate                  (°)      maxRate = the rate curve at full stick
angleFf       = PT3_ff( angle_limit × feedforward × (angle_feedforward/100) / maxRate )
errorAngle    = angleTarget − (attitude − acc_trim)                   (°, the estimate's 0.1° steps, decision 2)
angleRate     = errorAngle × (angle_p_gain/10) + angleFf
angleRate    += yawSetpoint × sin(angleTarget of the other axis) × (angle_earth_ref/100)      roll takes it negated (*)
setpoint      = PT3_50Hz(angleRate)                                   (°/s, the rate loop's setpoint)
```

(*) In Betaflight's axes, where yaw is positive to the left. In the sim's (the pilot's, yaw positive to the right) pitch takes it negated and roll as it is: nose down in a turn to the right the body must roll right to stay level (task 1.2).

And for yaw: `yawSetpoint × cos( (angle_earth_ref/100) × max(|angleTarget roll|, |angleTarget pitch|) )`. The rate loop below is the one flown today, with three differences Betaflight makes in ANGLE: the roll and pitch feedforward term is zero (the level loop carries its own), so D min's setpoint factor is zero too; I-term relax's threshold is 40 × 0.2 = 8 °/s; the attitude task runs at 500 Hz in place of 100 Hz (decision 2).

- **The stick's angle follows the rate curve.** `setpointRate` is the acro rate after the deadband, the ACTUAL curve and the RC smoothing (`rc.c` applies the rates in every mode), so the expo applies to the angle. On the player's rates (50 / 250 °/s, expo 0.45, deadband 4; D-150) and `angle_limit` 45: the centre's slope is 9.0° a full stick's worth, and 25 / 50 / 75 / 100 % of stick ask 3.4 / 9.6 / 20.6 / 45.0° (derived).
- **The level loop is P only:** 3.0 °/s per degree, a time constant of 0.33 s (derived from `angle_p_gain` 30). So while a tilt is held it stands under the stick's angle by the rate the estimate's creep asks of it (decision 2), Kp·sin(the true tilt) over 3.0 /s: 0.9° at a 10° stick, 2.0° at 20.6°, 3.7° at 45° (derived; the sim 1.2, 2.3 and 4.4° at 1.5 s, task 1.2).
- **Order inside a loop is Betaflight's:** roll, pitch, yaw. Roll's earth-reference term reads pitch's target of the loop before and the yaw setpoint of the loop before; yaw reads this loop's targets.
- **The two PT3 filters** run at the loop's rate with Betaflight's cutoff correction (1.961459177): the attitude filter at `ATTITUDE_CUTOFF_HZ` 50 (published, `pid_init.c`), the angle feedforward's at 1000 / (2π × `angle_feedforward_smoothing_ms`) = 1.99 Hz (derived from the published 80 ms).

**The settings** join `FcSettings` under their Betaflight CLI names, so a real `diff all` still imports field for field (INP-07):

| Setting | Value | Label |
|---|---|---|
| `angle_limit` | 45 | pilot: the saved profiles' commonest (35 and 40 on a few); Betaflight's default is 60 |
| `angle_p_gain` | 30 | pilot: the same profiles (35, 40 on a few); Betaflight's default is 50 |
| `angle_feedforward` | 50 | published (`pid.c` `resetPidProfile`, `[PID_LEVEL]` F); no saved profile changes it |
| `angle_feedforward_smoothing_ms` | 80 | published |
| `angle_earth_ref` | 100 | published |
| `level_race_mode` | OFF | published; ON is refused (not modelled) |
| `thr_corr_value`, `thr_corr_angle` | 0, 800 | published (`fc/core.c`); no saved profile changes them; a non-zero value is refused |
| `acc_trim_roll`, `acc_trim_pitch` | 0, 0 | published (`acceleration_init.c` resets them; tenths of a degree, −300…300); no saved profile changes them; `pidLevel` subtracts them from the estimate, so an imported `diff all` that carries a trim flies it |
| `acc_lpf_hz` | 25 | published (`sensors/acceleration_init.c`); 15 on about a seventh of the saved quads |
| `imu_dcm_kp`, `imu_dcm_ki` | 2500, 0 | published (`flight/imu.c`); kp 1500 on about a tenth of the saved quads; a non-zero ki is refused |
| `imu_process_denom` | 2 | published |

`small_angle` is 100 or 180 on every saved quad (pilot, fc-profiles §1): they arm at any tilt, so no arming rule is added.

**Not modelled, each a deliberate departure:** HORIZON, the acro trainer, GPS rescue, crash recovery (off by default), headfree. Betaflight's `sin_approx`, `cos_approx`, `atan2_approx` and `acos_approx` become DetMath's functions (assumed: the difference is under 0.005°, a twentieth of the estimate's 0.1° step). Double precision throughout, as the rate loop.

*Alternatives:* a hand-made levelling law (rejected: D-023, the controller is Betaflight's); Betaflight's defaults 60 / 50 (rejected: the pilot's quads fly 45 / 30); a linear stick-to-angle map (rejected: 4.5 shapes it by the rates).

### 2. The mode levels to Betaflight's estimate, from a modelled accelerometer

The real controller does not know its attitude. It integrates the gyro and pulls the result toward the accelerometer, and the accelerometer on a multirotor reads the thrust and the drag over the mass, not gravity (published: Martin and Salaün, ICRA 2010). Levelling to the true attitude would hide things a pilot meets (below), so the estimator is flown as the source has it.

**The accelerometer** (new, beside the gyro): one sample a 1 ms step (published: `gyro_sync.c`, 1000 Hz for an 8 kHz gyro), the board's specific force in body axes over the step just ended: the centre of mass's acceleration less gravity, plus α × r + ω × (ω × r) at the board's place r from `drone.json` (as `FlightCore.CameraAcceleration` does for the camera); plus the level error's offset (decision 6); rounded to a code of 1/2048 g and clipped at ±16 g (published: Betaflight's ICM-426xx driver); then Betaflight's PT2 at `acc_lpf_hz` at the sample rate (`acceleration.c` `accUpdate`).

**The estimate** (published: `imu.c` `imuMahonyAHRSupdate`, `imuCalcKpGain`, `imuIsAccelerometerHealthy`, `imuUpdateEulerAngles`; `sensors/gyro.c`), at each attitude task:

```
ω      = the latest value of a PT1 at 200 Hz on the filtered gyro, run every loop    (rad/s; gyro.c, GYRO_IMU_DOWNSAMPLE_CUTOFF_HZ)
use    = 0.81 < |a|² / g² < 1.21                                                     (0.9 g to 1.1 g)
e      = (a / |a|) × û          û the estimate's world-up in body axes; zero when !use
q     += ½·dt·q ⊗ (ω + Kp·e)    then normalised; dt the time since the last task
roll   = atan2 of û's side and up parts, −180…180°;  pitch = 90° − acos of û's fore-aft part, −90…90°; each rounded to 0.1°
```

- **The gyro it reads** is not a mean over the task's period: Betaflight low-passes the filtered gyro at 200 Hz in the gyro's own loop and the task takes that filter's value as it stands (`gyroGetFilteredDownsampled`). The filter's three states join the record; the gain's time step is the PID loop's, `targetLooptime` (confirmed in `gyro_init.c`, task 1.1).
- **Kp** = `imu_dcm_kp`/10000 = 0.25 /s armed; × 10 disarmed; after a disarm, 0.25 s of quiet at the armed gain (every gyro axis under 15 °/s and the accelerometer inside its gate, or the quiet time starts again), then × 100 for 0.5 s, then × 10 (published: `ATTITUDE_RESET_QUIET_TIME`, `_ACTIVE_TIME`, `_GYRO_LIMIT`; `imuCalcKpGain` read again in task 1.1, which added the quiet time's own gain and the gate's part). Ki is 0, so the integral path does not exist.
- **Rate:** every 10th step in acro (100 Hz), every 2nd step in ANGLE (`acc.sampleRateHz / imu_process_denom` = 500 Hz; published, `fc/core.c` `processRxModes`), at the step's first loop (assumed phase, as the battery task's).
- **It runs in acro too,** as the board's does, so the estimate a switch finds is the one the flight before it made. It reads state and writes only its own.
- **At a flight's start** it is settled on the resting drone: the true attitude seen through the accelerometer's offset (a board that has stood powered).
- **A flight without an accelerometer** (`FlightSetup.Accel` null: the goldens) has no estimate and ignores the switch, as a board without one does (`sensors(SENSOR_ACC)`).

**What the estimator does to the flight.** All of it is **derived, and unconfirmed in the field**: it is the source's arithmetic (Kp 0.25 /s, the gate) on this drone, the principle is published, but no pilot's or developer's account was found that states its size. The known-wrong that levels to the truth is kept beside each scenario so the difference is always on show (script section 6; 2 kg):

| Case | What the board does | Number |
|---|---|---|
| A tilt held from rest | the specific force lies along the thrust, so the estimate creeps toward "level" and the loop tilts the drone further to hold the stick's angle | Kp·sin(the stick's angle): 2.5 °/s at 10°, 4.9 °/s at 20°, at first |
| The gate while it creeps, the height held | \|f\| = g·√(1 + (tan φ − D/W)²): at rest the 1.1 g edge is at 24.6°, and drag moves it out as the drone gathers speed, so the creep follows the edge instead of stopping there | a 20.6° stick: 21.9 / 26.7 / 29.8 / 35.9° true at 1 / 2 / 3 / 6 s; a 30° stick starts past the edge and is let in as it speeds up: 30.6 / 31.6 / 32.1 / 41.8° |
| The same with the throttle held at the hover's | \|f\| stays near 1 g, inside the gate throughout | a 20.6° stick: 30.8° at 3 s, 34.9° at 6 s; a 10° stick 15.1° at 3 s; levelled to the truth, 20.6° |
| Levelling out of a 10° cruise | the drag's deceleration reads as a lean, and the drone noses up while it slows | 3.0–3.6° nose up 3 s after the stick is centred |
| A balloon (decision 3) | \|f\| is 1.2–1.4 g: ignored | no lean |
| A drift under a level error or a breeze | the push reads as a lean the same way, so the lean grows while the drone speeds up | 1.6 times the level error after 3 s, 2.5–3.1 times at most (decision 6) |
| A switch soon after an acceleration in acro | the estimate has crept at its acro rate too | 20° held for 2 s: the estimate reads 12.6°; ANGLE then "levels" to a true 8.1° after 1 s, 6.1° after 3 s |
| A steady cruise or a steady drift | thrust and drag sum to the weight: the reading is true | error decays at 1/Kp = 4 s |

**Written off, each with its number:**
- *The accelerometer's noise:* 70 µg/√Hz (published: TDK's ICM-42688-P page) through the 25 Hz filter is 0.4 mg RMS; through Kp's 0.04 Hz it moves the estimate 0.001° (derived).
- *Vibration:* zero mean. A 1 g line at 120 Hz leaves 0.09 g after the PT2 and swings the estimate 3 × 10⁻⁵ rad, 0.002° (derived: Kp × 0.09 / (2π × 120)); it can only shorten the time inside the gate, which scales Kp, with no bias.
- *The chip's own filter* (about 250 Hz, assumed second order) ahead of a 25 Hz one: under 1° of phase at 2.5 Hz (derived).
- *The gyro's zero-rate drift* (0.005 °/s per K, published, `imu_budget.py`): 20 K of warming is 0.1 °/s, a lean of 0.1 / 0.25 = 0.40° (derived). It is real and it is **not** put on the gyro: that would turn every acro flight at 0.1 °/s (written off in w26-pid-wobble) and move every golden. It is carried inside the level error's bound (decision 6).
- *Magnetometer and GPS heading:* the board has neither; the estimate's heading is the gyro's, and only roll and pitch are read.

*Alternatives:* level to the true attitude (rejected: it deletes the creep, the lean after a cruise and the pull, which the real mode has by its source; kept as the known-wrong); a complementary filter of our own (rejected: D-023).

### 3. The climb at the switch falls out of the rotors, with nothing added

Nothing in this change touches a force. With the throttle held, levelling does two things the sim already computes: the thrust turns upright (T·cos θ → T), and the air that was blowing down through the tilted discs (v·sin θ) now blows across them, so the same throttle makes more thrust (PHB-03's axial inflow; D-087's edgewise ratios).

**Predicted** (derived; script section 5; 2 kg load, full spool, 5.99 kg, calm, the stick centred and the throttle held at the switch; with the estimator of decision 2). Three routes: **T**, the props' axial tables for thrust and torque with the motor's torque balance at the held duty; **R**, the same tables with the rotors' speed held; **G**, Glauert's blade-element thrust with momentum inflow, which adds the levelled disc's gain (its torque is a hand law, since the tables hold no edgewise flow):

| From | Geometric part, g(1/cos θ − 1) | Thrust over weight at 0.5 s | Height gained at 1 / 2 / 3 s | Climb rate at 3 s | The upright thrust's share of the excess |
|---|---|---|---|---|---|
| a 10° cruise, 15.6 m/s | 0.15 m/s² | 1.04–1.10 | 0.1–0.3 / 0.6–1.4 / 1.5–2.9 m | 1.0–1.5 m/s | 15–42 % |
| a 22.7° cruise, 22.6 m/s | 0.82 m/s² | 1.23–1.44 | 0.7–1.3 / 3.5–5.9 / 7.9–11.8 m | 5.1–6.3 m/s | 19–37 % |
| 30° held at 5 m/s, height held | 1.52 m/s² | 1.17–1.19 | 0.5–0.6 / 2.6–2.9 / 5.9–6.4 m | 3.9–4.0 m/s | 80–93 % |
| 45° held at 5 m/s, height held | 4.06 m/s² | 1.42–1.45 | 1.3–1.4 / 6.3–6.5 / 13.9–14.1 m | 8.3–8.6 m/s | 91–98 % |

So the pilot's reading ("more torque goes vertically") is nearly the whole of it at low speed, and **a fifth to a third** of it out of a fast cruise, where the rest is the air no longer blowing through the discs and, in route G, the levelled discs' own gain. The rotors' speed hardly moves: the prop's torque table changes by 4 % over that inflow, which is why routes T and R agree. The cross-check of the hand model: it hovers at a 39.8 / 51.4 % mixer throttle with 0 / 2 kg where the sim's `LiftoffTests` fly 39.1 / 51.5 % (measured), and it trims 4.8 kg at 22.7° at 20.3 m/s where the sim flies 20.6 (D-058). The review's own model, written apart from this one, gives 1.4, 7.9–12.1, 5.9–6.9 and 13.9–14.6 m at 3 s for the four rows.

**The acceptance bands** take both models' span and a third more on each side (neither has wake skew or rotor interference, and each holds one bus voltage): height at 3 s of 0.9–3.9 m, 5.3–16.1 m and 3.9–9.2 m for the first three rows, thrust over weight at 0.5 s of 1.02–1.14, 1.15–1.58 and 1.11–1.26. **The bench runs first** (task 1.5): the low edges are the rotor-speed-held, axial-only route's, and the sim's edgewise ratios decide where inside the band it lands. A second, tight check holds the flown climb to the sim's own statics: integrating `Propulsion.Steady`'s thrust at the logged speeds reproduces the logged height within 10 %, and the step's logged net force is the sum of the logged rotor, aerodynamic, contact and line forces to rounding, so a force added for the climb fails it.

### 4. "Less throttle, more stick": the thrust's direction and the weight, already in the sim

The pilot's second observation was derived cause by cause (script sections 2–4; 2 kg load unless said).

**(a) The sideways force is T·sin θ.** With the throttle eased (a descent, or coming off a climb) the same tilt pushes less:

| Thrust over weight | Tilt for 1 m/s² sideways | ANGLE: stick held | Acro: stick to reach that tilt in 0.5 s |
|---|---|---|---|
| 1.2 | 4.9° | 32 % | 15 % |
| 1.0 (the hover) | 5.9° | 37 % | 18 % |
| 0.8 | 7.3° | 42 % | 21 % |
| 0.6 | 9.8° | 51 % | 26 % |
| 0.4 | 14.8° | 64 % | 34 % |
| 0.25 | 24.1° | 80 % | 47 % |

**(b) A light drone hovers at less throttle and needs more tilt for the same speed or wind,** because the tilt is the drag over the weight and the drag is the airframe's:

| Load | Mass | Hover, mixer throttle | Tilt (ANGLE stick) for 10 m/s | for 15 m/s | for 20 m/s | to stand in an 8 m/s wind |
|---|---|---|---|---|---|---|
| 0 kg | 3.99 kg | 39.8 % | 6.2° (38 %) | 14.2° (62 %) | 26.9° (84 %) | 4.2° (29 %) |
| 0.8 kg | 4.79 kg | 44.7 % | 5.2° (34 %) | 11.6° (56 %) | 22.0° (77 %) | — |
| 2 kg | 5.99 kg | 51.4 % | 4.3° (30 %) | 9.2° (49 %) | 17.0° (69 %) | 2.9° (23 %) |
| 3 kg | 6.99 kg | 56.8 % | 3.7° (27 %) | 7.8° (44 %) | 14.3° (63 %) | 2.6° (21 %) |

**(c) The loop's authority follows the rotors' speed,** which changes how fast the tilt arrives, not how much is needed. A PID unit's moment is the thrust's slope against the command (it rises with the rotors' speed) times the airmode-off mixer's transition (0.5 + throttle below half throttle, D-086):

| State (2 kg) | Mixer throttle | Transition | Moment per PID unit | Against the hover |
|---|---|---|---|---|
| thrust = weight | 51.4 % | × 1.00 | 28.2 mN·m | 1.00 |
| 0.8 | 44.2 % | × 0.94 | 25.1 | 0.89 |
| 0.6 | 36.3 % | × 0.86 | 21.3 | 0.75 |
| 0.4 | 27.5 % | × 0.77 | 16.1 | 0.57 |
| 0.25 | 19.7 % | × 0.70 | 11.3 | 0.40 |

Across loads at the hover it runs the other way: 22.5 mN·m a unit empty against 29.7 with 3 kg, but the roll inertia is 0.038 against 0.062 kg·m², so the empty drone turns 34 °/s² a unit against 28 (derived; the inertia a hand figure within 10 %). TPA (on D only, from 35 % throttle) leaves D at 0.95 empty and 0.78 with 3 kg; anti-gravity acts only while the throttle moves. None of these changes the steady answer.

**Which part is which:** the steady need for more stick is (a) and (b), exactly; (c) adds lag with the throttle eased (the rate loop's gain at 0.6 of the thrust is 0.75 of the hover's). **What the sim already has:** all of it: the thrust vector, the drag, the props' tables, the motor, the mixer's transition, TPA, anti-gravity and the mass build are flown today. ANGLE adds only the stick-to-angle map, which is what makes the need visible as a held stick. **Missing: nothing.** Rows of (a) and (b) are acceptance tests. One caution from decision 2: at the hover's thrust the accelerometer is trusted and the tilt creeps past the stick's (5.9° asked is 6.3° after 1 s and 7.7° after 2 s), while below 0.9 of the weight it is ignored and the tilt is the stick's; so (a) is tested on the true tilt, at the moment it reaches the row's angle.

### 5. Every other effect of the mode, and where it comes from

| Effect on a heavy quad | Verdict | Number (derived unless said) |
|---|---|---|
| Height lost as the tilt grows, throttle held | falls out, with decision 2's creep | from the hover: a 10° stick loses 0.6 m in 3 s, the true tilt 15.1° by then; 20.6° (75 % stick) 2.6 m, sinking 2.3 m/s, at 30.8°; 45° 11.7 m, sinking 9.5 m/s, at 56° (levelled to the truth the tilt stays the stick's) |
| The brake and the balloon on levelling out of fast flight | falls out | decision 3's rows: the stick let go is the same event as the switch |
| The nose-up lean after a cruise, the creep under a held tilt | falls out of decision 2 | 3.0–3.6° at 3 s; 4.9 °/s at 20° at first, 30.8° true at 3 s |
| A switch soon after an acceleration | falls out of decision 2; scenario in `level-estimate` | acro, 20° held 1 / 2 s with the height held: the estimate reads 15.7 / 12.6° at the switch, and ANGLE with the stick centred leaves a true 5.6 / 8.1° 1 s later, 4.5 / 6.1° after 3 s |
| Idling armed above `min_check` with a level error | falls out; scenario in `level-estimate` | the loop asks 3 °/s per degree of error against the ground and the I term winds: 6 / 18 / 37 units/s at 0.4 / 1.2 / 2.5°. Lifting off after 1 s of it leans the drone a further 0.4 / 1.2 / 2.5° into the pull, after 3 s a further 1.2 / 3.6 / 7.5°, for 0.76 s. Below `min_check` the I term is held at zero and none of it happens |
| The nose-up lean after a cruise, against the line's exit | falls out; no scenario of its own | the nozzle points 27.5° below aft (D-086), so 3.0–3.6° of nose-up for a few seconds adds that much to the line's angle at the hole while the drone still moves. The lean's size is pinned by `level-estimate`'s scenario; what the angle does to the line is the tether's own model and its own tests, and this change adds no number to them |
| The lean a coordinated turn leaves | falls out of decision 2 | while \|f\| is under 1.1 g (a bank under 24.6° with the height held) the estimate decays toward "level" at Kp·sin(bank); past it, none |
| Wind drift while level | falls out | a level drone in a 1 / 2 / 3 m/s breeze is pushed 0.030 / 0.069 / 0.117 m/s², as a lean of 0.18 / 0.40 / 0.68° would, and leans 0.10 / 0.24 / 0.39° downwind by 3 s (the estimate); standing still needs (b)'s wind column |
| The top speed at `angle_limit` | falls out | 45° level: 26.4 m/s empty, 32.4 with 2 kg at a 91.5 % throttle; with 3 kg the thrust runs out first (101 %) |
| The hanging load's swing | none exists | the bottle is strapped rigid (D-050); nothing hangs but the line |
| The line's pull | falls out (the tether's force on the body) | 0.2 / 0.5 / 1.0 N on the level drone is 0.033 / 0.084 / 0.167 m/s², as a lean of 0.20 / 0.49 / 0.98° |
| Propwash and the vortex ring on a level descent | falls out | the ring state is the rotors' (`VortexRing`); ANGLE only makes a level vertical descent easy to fly into |
| Ground contact while the loop levels | falls out | armed on a 5° slope above `min_check`: 15 °/s asked, P 31 units, the I term growing 73 units/s to its 400 limit in 5.5 s; below `min_check` the I term is held at zero (airmode off). Betaflight does this; the drone may rock onto its low legs |
| A hard landing or a strike | falls out | \|f\| leaves the gate, the estimate coasts on the gyro; disarmed it converges 10 times faster |
| Saturation | falls out | 90° or more from level asks 270 °/s or more: P alone is past `pidsum_limit` 500; `MixerLoss` logs it |
| A lost motor or prop | falls out | the loop saturates; nothing in the mode knows |
| Yaw while tilted | needs work (decision 1) | at 20° the yaw setpoint is × cos 20° = 0.94 and roll and pitch take sin 20° = 0.34 of it |
| The failsafe's landing | needs work, one rule (decision 7) | Betaflight forces ANGLE in the failsafe's stage 2 only (`fc/core.c`, `failsafeIsActive()`); the pilot's DROP disarms in the step that stage begins, so only AUTO-LAND flights level: from a 20° bank, 1.2° is left when the default 1.0 s landing ends |
| Throttle compensation with tilt | none | `thr_corr_value` 0 (decision 1) |
| The arms' bend under unequal thrusts | written off | 0.55° at the hover; a 5 / 20 mm off-centre load tilts the net thrust 0.024 / 0.097° |

### 6. The pull to one side is the board's level, not the load

**The honest answer first.** An off-centre load puts a steady moment m·g·d on the frame. The rate loop's I term takes it, in ANGLE as in acro, and a quad's net thrust stays along its rotors' axis whichever rotors work harder. In ANGLE the two loops together are a PID on the angle (the rate loop's I term integrates the level loop's demand): P = 3·kp + ki = 11.13 units per degree, I = 3·ki = 14.66 units per degree-second, so a steady moment leaves no steady lean, with a time constant of kp/ki + 1/3 = 0.76 s. So a levelled drone with a working I term is not pulled by its load.

**The load's own signature** is a lean and a kick toward the heavy side, each time the moment arrives with the I term empty: **at liftoff, and after every throttle chop below `min_check`** (airmode off holds the I term at zero there, D-086; the moment is the thrust times the offset, so it returns with the thrust). Derived (script section 7: the cascade closed on the roll inertia; 2 kg, the hover's thrust):

| Centre of mass off by | Moment | I term it needs | ANGLE: lean at most, then gone at 0.76 s | Speed it leaves | Acro: lean kept until the stick takes it out |
|---|---|---|---|---|---|
| 2 mm | 0.12 N·m | 4 units | 0.28° | 0.05 m/s | 0.85°, 0.15 m/s² |
| 5 mm | 0.29 N·m | 10 units | 0.71° | 0.12 m/s | 2.13°, 0.36 m/s² |
| 10 mm | 0.59 N·m | 21 units | 1.42° | 0.24 m/s | 4.26°, 0.73 m/s² |
| 20 mm | 1.17 N·m | 42 units | 2.85° | 0.49 m/s | 8.52°, 1.47 m/s² |

The bottle's drawn bound (5 mm across, 15 mm along) moves the centre of mass 1.7 and 5.0 mm with 2 kg, so today's draws sit in the first two rows: a kick of 0.04–0.12 m/s. It already falls out of `build.placement`; nothing is added for it. The I term's limit (400) is ten times the worst row. Nothing the load does in flight reaches the size of a pull: the arms' bend under unequal thrusts tilts the net thrust 0.024° at 5 mm and 0.097° at 20 mm, and away from the heavy side (derived); the plates, the stack on its grommets and unequal motors give no sideways force that knows where the load sits.

**The named companion.** What a pilot holds off with the right stick in ANGLE, and never meets in acro, is the angle between the level the board was calibrated to and the rotors' axis: with the stick centred the loop holds the frame at that angle to the true level, and the thrust's sideways part, g·tan ε, moves the drone. It is "felt at that moment" because acro does not read the accelerometer at all. Its sources, with what is known of each:

| Source | Size | Label |
|---|---|---|
| The surface the drone stood on when its accelerometer was calibrated | up to 1° | assumed |
| The gyro's zero-rate drift over Kp (decision 2) | up to 0.40° | derived from the published tempco, 20 K assumed |
| The accelerometer's zero-g change with temperature | about 0.17° over 20 K | assumed at 0.15 mg/K; the data sheet's figure is read in task 1.1 |
| The board on its grommets against the frame | up to 0.5° | assumed |
| The rotors' mean axis against the frame (arm twist, motor seats) | up to 0.3° | assumed |
| The arms' bend under the load | under 0.1° | derived |

Their root-sum-square is 1.2° and their plain sum 2.5°: the draw's two upper bounds. Every one of them is blind to where the load sits.

**The parameter and its draw.** `imu.level_error_deg` and `imu.level_error_azimuth_deg`, two draws from the new stream **`imu.level`** at the flight's start, logged in the header's randomness entry like every other (PHY-24). The magnitude is read from a quantile table through one uniform draw (`FlightRandom.DrawQuantile`, as the fiber's strength), the direction is uniform over 0–360°, **independent of the load** (script section 8; 2 kg, the throttle at the hover's):

| Share of flights | Level error | The pilot's word | Pull at first, g·tan ε | Flown mean over the first second | Left alone for 3 / 5 / 10 s | Right stick that holds it |
|---|---|---|---|---|---|---|
| 0–70 % | 0–0.4° | balanced | up to 0.068 m/s² | 0.072 m/s² | 0.4 / 1.1 / 5.2 m; 0.25 / 0.48 / 1.18 m/s | up to 4.8 % |
| 70–95 % | 0.4–1.2° | light | up to 0.205 m/s² | 0.215 m/s² | 1.1 / 3.2 / 15.2 m; 0.75 / 1.42 / 3.41 m/s | up to 11.5 % |
| 95–100 % | 1.2–2.5° | a bit more tangible | up to 0.428 m/s² | 0.448 m/s² | 2.2 / 6.6 / 30.7 m; 1.57 / 2.93 / 6.66 m/s | up to 20.1 % |

- **Left alone the pull grows, then settles.** The drift's own acceleration reads as more lean (decision 2): the true lean is 1.16 times the level error after 1 s, 1.6 times after 3 s, 2.0 times after 5 s, and peaks at 3.1 / 2.8 / 2.5 times (0.4 / 1.2 / 2.5°) after 16 / 13 / 11 s. The speed overshoots to 3.0 / 6.5 / 10.1 m/s after 29 / 23 / 20 s and ends at 2.0 / 4.5 / 7.2 m/s, where the airframe's drag equals the pull and the estimate is true again. It is stable; a pilot who holds the stick never sees it. (Derived, unconfirmed in the field, as decision 2's creep.)
- **The shares are the pilot's** (70 % balanced; the rest mostly light, a tail more tangible; the 25 / 5 split of the rest is assumed, tunable).
- **"Balanced" is derived:** 0.4° pulls as a 2 m/s breeze pushes a level drone (0.069 m/s², decision 5), which a pilot corrects without naming it; the median balanced flight (0.2°) drifts 0.5 m in 5 s and 2.6 m in 10 s hands-off. "Light" ends at the sources' root-sum-square (1.2°), "tangible" at their plain sum (2.5°). The sizes rest on assumed sources and are named, tunable values.
- **It enters as the accelerometer's zero offset,** g·tan ε along the drawn direction in the board's plane: a sensor's parameter. The estimate then calls that leaning attitude level, the loop holds it, and the pull is the thrust's own. No force, no moment, no noise on the pose.
- **The stick that holds it** is the stick whose angle is ε (decision 1's map, deadband included). Held from the first second, the drone gains under 0.02 m/s² after it.
- **On the ground it winds the I term** while the drone idles armed above `min_check` (decision 5's row): one more reason the pull is met "at that moment".

**In acro** the same draw does nothing: no law reads the estimate. A flight that never switches ANGLE on is the same flight, to the bit, at any level error. **Goldens:** none moves. They fly no accelerometer and no placement, the stream is new, and a new stream shifts no other (`FlightRandom.StreamKey`).

**The load's placement draws are reused unchanged** (`build.placement`, D-086), and the pull's direction is not tied to them. One route would tie them, and it is the only one of the right size: a level taken **with the load on**, the drone standing on yielding legs or ground. One side 1 / 3 / 5 mm lower across the 284 mm leg track is 0.20 / 0.60 / 1.01°, toward the heavy side, growing with the load and its offset (derived). Whether the pilot's quads are calibrated that way is their own practice, not physics: it is the gate item below, and until it is answered the direction stays independent.

*Alternatives:* a force toward the heavy side (rejected: PHY-24, and wrong: the load does not pull); a larger centre-of-mass draw (rejected: it would be felt mostly in acro, the opposite of the account); a per-rotor axis tilt per motor (rejected: four more draws for the same single angle).

### 7. Switching: the mode follows the switch at every RC frame, and the only ramp is Betaflight's filter

- **When:** the stick sample's `Angle` is read at each RC frame (250 Hz), armed or not, in any attitude; the next loop runs the level law. There is no arming block for it (Betaflight has none for the ANGLE switch). On at launch or at arm: the mode is simply on.
- **What Betaflight itself does at entry** (published; nothing is added or removed):
  - The rate setpoint's source changes from the stick's rate to the attitude filter's output. That PT3 was last run when the mode was last on (zero at a flight's start), so the demand rises through it: 90 % of the step in 9.2 ms, 37 loops (derived).
  - The demand is 3.0 °/s per degree from level: 68 °/s and a P term of 142 PID units from 22.7°; 135 °/s and 281 units from 45°; from 90° and beyond the P term alone passes `pidsum_limit` 500 and the mixer saturates (540 °/s is asked from inverted).
  - The I term is kept, not reset; I-term relax holds it while the setpoint's high-pass is above 8 °/s, so it does not wind during the levelling.
  - The roll and pitch feedforward term drops to zero at once; the angle feedforward's own filter takes over.
  - The estimate's task goes from 100 to 500 Hz; its next `dt` is the time since its last run.
- **At exit:** the setpoint is the stick's acro rate at once (a stick held for an angle is then a rate, as on the real quad); the level filters keep their state for the next entry.
- **Inverted and past ±90° of pitch:** the angles are Betaflight's Euler pair (roll ±180°, pitch ±90°); the loop asks the rate that pair's error gives, and the drone comes round the way the real one does.
- **On the ground:** decision 5's rows. **Disarmed:** the law runs, the motors are stopped, the estimate uses its disarmed gain.
- **The failsafe forces the mode in its stage 2 only** (`fc/core.c`: `IS_RC_MODE_ACTIVE(BOXANGLE) || failsafeIsActive()`, and `failsafeIsActive()` is the procedure, not the signal's loss). The sim reads `Failsafe.Stage == Stage2`, never `Failsafe.Active`, which is true from the break, 1.5 s earlier: through the hold and stage 1 Betaflight keeps the AUX channels as the last frame left them, and so does the sim's held sample.
  - **DROP (the pilot's, the default) is untouched to the log's end:** the sim's failsafe passes from stage 1 to disarmed in one step, so no loop ever reads stage 2, the mode's flag is never forced and no field of the record changes.
  - **AUTO-LAND is the one named exception to "acro keeps its bits":** during its landing (`failsafe_off_delay`, 1.0 s by default) the mode is on and the drone levels, as the real one does. From a 20° bank 1.2° is left when the motors stop at the default delay (derived: 0.07 s of lag, then the level loop's 0.33 s). It needs a decisions entry, since D-196 says "bit for bit".
- **"Smoothly":** the largest change of any motor's command in one 4 kHz loop at the switch is the PT3's (0.55 % of the motor's range in a loop from 22.7° and 1.1 % from 45°, derived: 142 and 281 units × the filter's steepest 3.9 % a loop / 1000); a switch without the filter would step 14 % at once and is the scenario's known-wrong.

### 8. The binding: Calibrate's switch choice, widened to a window

- **Where:** Calibrate, beside Arm and Restart: a row "ANGLE" with what it is bound to, its state now (on / off, live) and **Bind** / **Unbind**. Bind says: "Flip the ANGLE switch on, or press its button."
- **Detection reuses `SwitchChoice`'s rules** (the sticks and the arm switch are never offered; a change of a quarter of the axis's range or a button's bit), with these additions:
  - **Settled, not moving:** a position counts once the candidate has stayed within 2 % of its range for 0.1 s (assumed: over a contact's bounce, two radio updates at 50 Hz and a pass through a three-position switch's middle, under a tap). The switch is found when it settles a quarter of the range or more from where it last settled, so a pot, a slider or a stick in motion is never taken: in slow motion each place it settles at is near the last, in fast motion it never settles. Noise is under the quarter-range rule.
  - **On is where the first flip settles** (`p`), off is where it was (`r`). That is right for a switch flipped on and left, for one flipped on and straight back off (the restart switch's gesture), and for a button tapped or held.
  - **The pilot confirms it:** a switch that was **already on** gives the same reports the other way round, and a three-position switch paused in its middle gives the middle; the first plan's rule, on is where it rests for 1.0 s, bound four common habits inverted, and no timing rule can tell them apart. So the page stays once the switch is found: "Channel 6. ANGLE is ON now.", following the switch from every report, with **OK**, **Reverse** and **Cancel**. Reverse swaps on and off: from a place that reads on, the other becomes on (`p` and `r` change places); from a place that reads off, that place becomes on and the old on place is off, so a three-position switch's third place can be reached too. Nothing is saved before OK; Cancel keeps the old binding. A slider left half-way is found as a switch is, and Cancel is enough for it.
  - **What moves with the arm or the restart switch is theirs:** a channel or button that settles within 0.1 s of either switch's own move is refused by that switch's name, or arming would switch ANGLE on.
  - **A window, not a threshold:** the switch is on while the raw value is within **a quarter of |p − r|** of `p`; when `p` is in the outer quarter of the axis's range the window runs on to that end. On a TX12's 172 / 992 / 1811 (script section 11): a two-position switch or a three-position switch's end is on from 1401 up, so the middle (992) is off with 409 counts to spare; the middle bound from an end is on from 787 to 1197, so both ends are off. A button is on while its bit is as it is at the on position.
  - **Level, not flip:** the mode is on while the channel is in the window, as Betaflight's mode ranges are. A momentary button therefore gives ANGLE while held; the radio's own sticky switch makes it latch.
- **Nothing moved for 5 s:** two help lines, in this order. "If the switch is already on, flip it off and back on." Then the mixer help Restart shows (the radio sends this switch on no channel: give it one).
- **Limits, told only when they matter** (D-117, no standing labels): the first in the help after 5 s with nothing moving and under the row when a button is bound as on while released, the second in the arm switch's refusal:
  - **Channels 9–32 arrive as buttons** in joystick mode (a TX12), one bit each, so a three-position switch mixed there has two positions that read the same and its middle cannot be bound: mix the switch onto channels 5–8.
  - **The arm switch's channel is refused,** so one three-position switch for disarmed / ANGLE / acro is not supported: the profile's arm switch is one axis and one threshold. None of the pilot's 154 saved profiles puts ANGLE on the arm's AUX (the arm is on AUX1 in all; ANGLE on AUX2 or AUX3 in the 142 that set it), so the limit is stated, not built.
- **Conflicts:** the arm switch and the restart switch are named and refused ("That is the arm switch (channel 5). Flip it back, and use a switch on another channel for ANGLE."). Rebinding replaces; Unbind clears. Restart bound onto ANGLE's channel unbinds ANGLE, so one flip never does both.
- **Persistence:** in the calibration profile (APP-05), per radio; a profile saved before this change loads with no ANGLE switch, and so does one whose ANGLE entry is damaged, with its sticks kept. A new calibration keeps the last profile's ANGLE binding when the device is the same and the channel is still free, as Restart's is.
- **It lands with its reader:** the row and the flight's reading of the switch (tasks 2.1 and 2.2) reach a build together, so no build shows a row that does nothing.
- **No radio or no profile:** the row says "Connect the radio" or "Calibrate the radio first" and Bind is off.
- **In flight:** the calibrated map sets `StickSample.Angle` from the window on every report, on the input thread, stamped as the sticks are (INP-04). A lost radio's failsafe sample carries it off (INP-05). On at launch or at arm, it is on.
- **Touch:** nothing here; iOS is on hold, and a touch toggle would write the same field.

*Alternative:* guessing the switch from a recorded sweep of every channel (rejected: Restart's flip-to-bind is already the pilot's known gesture).

### 9. The OSD

The flight-mode element (row 0, from column 0) reads **"ANGL"** while the drone is armed and the controller's mode is on by its switch (Betaflight's own string, `osd/osd_elements.c` `osdElementFlymode`). Otherwise it is as today: "AIR" armed, "DISARMED" disarmed (D-057). It follows the controller's flag through the feed signals, not the switch, so a flight without an accelerometer never shows it. It changes at the OSD's own refresh (12 Hz).

**In a failsafe.** Betaflight's order puts "!FS!" above "ANGL", so its OSD never reads "ANGL" for the mode a failsafe forces. The sim's OSD draws no "!FS!" today: through a failsafe row 0 keeps "AIR" until the drop or the landing's end disarms, then "DISARMED". This change keeps exactly that: while the failsafe's stage 2 forces the mode, row 0 stays as today and never reads "ANGL". Drawing "!FS!" is not part of this change. "Svinoriz 10 Opto" and "! SAFE !" are untouched.

### 10. Log and replay

- **The switch is an input:** `stick.angle` is bit 4 of the step record's `flags` byte (bits 0–3 are armed, `stick.arm`, crashed, `stick.failsafe`). Replay reads it with the rest of the sample, so the mode replays exactly.
- **The mode's state** is appended after the record that exists today, about 240 bytes (the implementer names each field in `LogFormat`): the estimate's quaternion, the accelerometer's filter stages and its last reading, the three states of the gyro's 200 Hz filter, the Kp machine's state and time, the estimate's roll and pitch, the two PT3s per axis, the two angle targets, the yaw setpoint kept for the earth reference. The controller's mode is a new `FcFlags` bit, set only by the switch or by the failsafe's stage 2.
- **The header:** a new entry with the accelerometer's values (rate, range, code, the board's place) and the level error's quantile table; the new `FcSettings` fields ride the settings entry as every setting does; `imu.level` and its two draws ride the randomness entry.
- **Events:** `AngleOn` and `AngleOff`, each with the estimate's and the true roll and pitch at that step and whether the switch or the failsafe set it, so a crash report can say which mode flew and how far the board's level stood off (LOG-03).
- **Numbers:** **one model number and one log-format number for the whole change, one header tag and two event kinds, all assigned at landing (D-072).** The tasks land on the change's own branch, where no log is kept between them, and the numbers are taken once, when that branch joins the physics line. If the tasks were to land on the physics line one by one instead, three of them change what a replay reads and each would need its own model number: 1.1 (the record grows and the estimate's state is in it), 1.2 (the mode flies) and 1.4 (the app's flights draw the level error).
- **Old logs still read:** a log of the format before is read over its own record size and its bit 4 is zero, so it shows acro throughout; replay refuses another model as it does today (LOG-02).
- **Acro's bits:** with an accelerometer and the switch never on, every field of the record that exists today is the same flight's without one, bit for bit, to the log's end; only the appended block differs. The one exception is an AUTO-LAND failsafe's landing (decision 7).

### 11. Cost

Per 1 ms step, steady state, zero allocations, DetMath only (assumed until the bench measures it, task 1.5; AC power, the power mode printed):

| Part | Acro | ANGLE |
|---|---|---|
| The accelerometer: lever arm, code, PT2 | about 15 ns | about 15 ns |
| The estimate: the gyro's PT1 every loop, one task every 10 / 2 steps (two square roots, an atan2 and an acos) | about 20 ns | about 75 ns |
| The level law: four loops × (four PT3s, two sines, a cosine) | 0 | about 300 ns |
| **Budget** | **0.05 µs** | **0.5 µs** |

## Risks / Trade-offs

- **The balloon out of a fast cruise is large** (8–12 m in 3 s) → it is what a fixed-pitch rotor does, and two models written apart agree on its span; the bench prints the sim's own figure before any test pins it. If the sim's edgewise ratios land outside the band, that is a finding about D-087's tables or about these hand models, not a number to tune here.
- **The hand models are not the sim** (one bus voltage, no interference, no wake skew; route G's torque is a hand law) → bands of both models' span and a third; the tight check is against the sim's own statics.
- **The level error's sizes rest on assumed sources** → the shares are the pilot's, the bands are tunable named values, and the header logs the table.
- **The estimator's creep is large on this drone and unconfirmed in the field** (a held 20.6° stick is a true 30° after 3 s; a pull left alone grows to 2.5–3.1 times its size) → it is the source's arithmetic (Kp 0.25 /s, the 0.9–1.1 g gate) on a heavy drone that takes seconds to build drag, and the principle is published, but its size on a real quad is not; the known-wrong that levels to the truth shows the difference, and if the pilot's quads do not behave so, the cause to look for is in what the accelerometer reads, not a gain to turn down.
- **The pilot names the cargo as the cause; the physics names the board's level** → from the seat it is the same flight (a pull in ANGLE held by the right stick; from the load a lean and a kick at liftoff and after a throttle chop). D-196's wording needs a decisions entry; the gate item settles whether the two share a direction.
- **AUTO-LAND flights change** → named in decision 7; DROP, the default, does not.
- **Hub files** (`FlightCore.cs`, `LogFormat.cs`, `LogHeader.cs`, `FlightController.cs`) are shared with the running physics round → the core tasks start after its golden re-record and take the files in sequence.
- **Float and trig departures from Betaflight** (double, DetMath) → under 0.005°, below the estimate's step.
- **The estimate's task phase against the loops is assumed** → a 2 ms shift moves the level loop's phase by 0.4° at its 0.5 Hz corner.
- **One switch for disarm / ANGLE / acro is not supported,** nor a three-position middle on channels 9–32 → stated limits (decision 8); none of the saved profiles needs the first.

## Migration Plan

Additive. A saved calibration profile without the ANGLE switch loads unbound; saved FC settings without the new fields take the defaults; old logs read as acro. Rollback is the model number: the mode's code is unreachable with `FlightSetup.Accel` null.

## Open Questions

- **For the pilot, at the next build (their own kit, not physics):** is the accelerometer calibrated once on the bench when the quad is prepared, or in the field with the cargo already strapped on? Bench: the pull's direction stays independent of the load, as built. Field: the pull's direction follows the load's heavy side and its size the load's offset (decision 6's last route), a small change to the draw.
- **For the orchestrator:** a decisions entry for the pull's cause and the AUTO-LAND exception (D-196 says "the cargo's imbalance" and "bit for bit"); and whether `build.placement`'s uniform bottle draw should take the pilot's 70 / 25 / 5 shape as well, which this change does not need.
