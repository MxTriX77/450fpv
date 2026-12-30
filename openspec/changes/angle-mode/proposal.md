# Proposal: angle-mode

**Owner:** physics-engineer · **Reviewers:** game-developer (the switch's binding, the input path, the OSD's content), tech-artist (the OSD's glyphs), qa-engineer
Tier: Complex (D-033). Requirements: PHB-01, PHY-24, INP-01, INP-02, INP-03, INP-04, INP-05, INP-07, OSD-02, OSD-03, APP-05, LOG-01, LOG-02, LOG-03, PLT-04, TST-02, TST-05, TST-06, PRD-08. Decisions: D-196 (this change), D-023, D-024, D-066, D-072, D-086, D-150 stand. VISION: §2 (the flight is the real drone's, its randomness physical) and §3 (the TX12).

## Why

The pilot, 2026-12-30:

> the next scope is adding the ANGLE capability. the physics must apply smoothly, because we must have prepared all the calculations i believe.
> briefly from my real flights - the moment you switch to angle the throttle makes the quad go up - this is obvious because more torque goes vertically. also the less throttle you are hovering at the more rate is required to move the drone. these are only examples, in general you must calculate everything and make no mistakes
> the imbalanced cargo weight feels that moment - even if the drone is calibrated it may sometimes haul the drone to some direction (usually it's light, but sometimes it may be a bit more tangible), so the pilot needs to control this with the right stick. but 70% of times it's balanced.
> there should be a binding in the settings, and the app should detect automatically which AUX was used to bind that TX controller for angle.
> on OSD it should say "ANGL"

The sim's controller is Betaflight 4.5 in acro only. Everything the pilot describes was calculated by hand from the sim's own drone before any code (the design, `tools/flightbench/handcalc/angle_mode.py`):

- **The climb at the switch needs no new force.** Levelling a tilted drone with the throttle held turns the same thrust upright, and the levelled rotors lose the air that was blowing through them. From a 22.7° cruise that is 1.2–1.4 times the weight half a second after the switch and 8–12 m of height in 3 s; from a 10° cruise 1.5–2.9 m. The thrust turned upright is nearly all of it at low speed and a fifth to a third of it out of a fast cruise.
- **"Less throttle, more stick" is the thrust's direction and the drone's weight, not a weak loop.** The sideways force is the thrust times the sine of the tilt, so at 0.6 of the hover's thrust 1 m/s² needs 9.8° where the hover needs 5.9°; and the lighter the drone, the more tilt a speed or a wind needs (10 m/s: 6.2° empty, 3.7° with 3 kg). The loop's authority also falls with the rotors' speed (0.75 of the hover's at 0.6 of the thrust), which makes the answer slower, not smaller. The sim already has every part of it.
- **An off-centre load alone does not pull a levelled drone.** The rate loop's I term carries its moment with a time constant of 0.76 s; what is left is the load's own signature, a lean and a kick toward the heavy side at liftoff and after each throttle chop (0.7° and 0.12 m/s at 5 mm). A steady pull in ANGLE is the board's level standing off the rotors' axis, which acro never reads: that is why it is felt "at that moment". It becomes one named, drawn, logged sensor parameter.
- **The real controller levels to an estimate,** and that estimate leans under a held acceleration (4.9° a second at a 20° tilt, so a stick held at 20.6° is a true 30° three seconds later) and ignores the accelerometer past 1.1 g. It is modelled, not truth; its size is derived and unconfirmed in the field, so a known-wrong that levels to the truth flies beside it.

## What Changes
- **The controller gains Betaflight 4.5's ANGLE mode,** from its source: the stick's angle through the rate curve and `angle_limit`, the level strength (`angle_p_gain`), the angle feedforward, the earth-referenced yaw, the 50 Hz filter that is the switch's own ramp, I-term relax's tighter threshold, the accelerometer's trims, and the rate loop under it unchanged. As in Betaflight, a failsafe's stage 2 forces the mode: the pilot's DROP is untouched, an AUTO-LAND landing levels. Defaults: the pilot's saved profiles' `angle_limit = 45` and `angle_p_gain = 30`, Betaflight's for the rest.
- **The board gets an accelerometer and Betaflight's attitude estimate** (the Mahony filter of `imu.c`): its 0.9–1.1 g gate, its gains by arm state, its 100 and 500 Hz rates, its 0.1° output.
- **A level error, drawn per flight** from its own stream (`imu.level`): about 70 % of flights within 0.4°, a quarter up to 1.2°, a twentieth up to 2.5°, in any direction, as the accelerometer's zero. Acro flights do not read it.
- **The stick sample carries the ANGLE switch,** logged with every step and replayed; the mode's state joins the step record. One model and one log-format number for the whole change, assigned at landing (D-072).
- **Calibrate gets an ANGLE row with Bind:** flip the switch and the app finds its channel and shows whether ANGLE is on as it is flipped, with OK, Reverse and Cancel (two- and three-position switches, buttons), stored in the calibration profile. Two limits are told when they matter: no ANGLE on the arm switch's own channel (none of the pilot's 154 saved profiles has it), and no three-position middle on channels 9–32, which arrive as buttons.
- **The OSD's flight-mode element reads "ANGL"** while the mode is on by its switch and the drone armed; in a failsafe it stays as today.
- **Scenarios with the hand numbers as their bands:** the climb, the tilt a thrust and a load need, the pull and the stick that holds it, the load's lean at liftoff, the estimator's lean, the switch from any attitude, and the mode's cost.

## Non-goals
- No force, moment or noise on the pose for the climb, the pull or anything else (PHY-24). No throttle compensation: Betaflight's `thr_corr_value` is 0 in every saved profile and is refused otherwise.
- No HORIZON, acro trainer, level race mode, GPS rescue, crash recovery or headfree: not flown by the pilot, refused or absent.
- No change to acro: a flight that never switches ANGLE on keeps its bits, to the log's end, a DROP failsafe included. The one named exception is an AUTO-LAND failsafe's landing.
- No change to the load's placement draws (`build.placement`, D-086): reused as they are. No link between the pull's direction and the load until the pilot says the level is taken with the load on (the gate item).
- No "!FS!" on the OSD, no ANGLE on the arm switch's channel.
- No rate on the gyro for its drift, no accelerometer noise or vibration, no magnetometer: each written off with its number in the design.
- No new settings in the app's UI beyond the binding (INP-07 keeps the room: the new values are Betaflight's CLI names in `FcSettings`).
- No touch control: iOS is on hold; a touch ANGLE toggle belongs to that work and feeds the same stick sample.
- No runtime code in this planning commit.

## Capabilities
### New Capabilities
- `angle-mode`: the controller's ANGLE mode, its switching, the flight effects it must show by calculation, its log and its cost.
- `level-estimate`: the board's accelerometer, the attitude estimate the mode levels to, and the per-flight level error.
- `angle-switch`: binding the ANGLE switch in Calibrate and carrying it to the flight.
- `osd-flight-mode`: the OSD's flight-mode element with ANGLE.
### Modified Capabilities
- None in the main specs. (`p6-flight-core`'s controller and `p6-input-app`'s input specs are still in flight; this change adds to them without changing their scenarios.)

## Impact
- **Sim core:** `Runtime/Control/` (`FlightController.cs`, `FcSettings.cs`, `FcState.cs`, `StickSample.cs`, a new estimator), `Runtime/Flight/` (a new accelerometer, `FlightCore.cs`, `FlightState.cs`, `FeedSignals.cs`), `Runtime/Log/` (the stick's bit, the record's block, a header entry, two events). One new stream, `imu.level`. Goldens fly no accelerometer and keep their pins; the app's flights take the change's model number.
- **App:** `Scripts/Input/Radio/` (`CalibrationProfile.cs`, `RestartSwitch.cs`, `RadioReader.cs`, `CalibrationStore.cs`), `Scripts/UI/CalibrateScreen.cs`, `Scripts/UI/Osd/FlightOsd.cs`, `Scripts/App/` (the flight's setup).
- **Tools:** `tools/flightbench` (`--angle`, its scenarios), `tools/flightbench/handcalc/angle_mode.py` (the design's numbers), `tools/replay` (the new format).
- **Docs:** `docs/reference-notes/fc-profiles.md` gains the saved profiles' level settings (task 1.1, so the defaults stand on a committed note); `docs/requirements.md` gains the mode's IDs and `docs/decisions.md` an entry on the pull's cause and the AUTO-LAND exception (the orchestrator's).
