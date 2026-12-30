# Flight-controller profiles: real heavy fiber quads

The sources are the pilot's own tool **FpvPrep** (`https://github.com/MxTriX77/FpvPrep`, local copy `C:\FPV_TEST`) and its saved profiles, read for the restart (D-023). The pilot's instruction (verbatim in [../pilot-brief-2026-10-17.md](../pilot-brief-2026-10-17.md), answer 4):

> use those used by me while leaning a little bit towards those sharpy original settings, especially throttle - you dont always get the chance to set comfortable throttle when in combat env. HOWEVER, it's important that you make room for flexibility on this one coz in the future I MAY ask you to introduce betaflight rates, throttle curves, and other fly control related settings you will have seen in this FpvPrep

**OPSEC:** drone hardware ids from the profiles are deliberately not copied here.

## 1. The quads (an OTU batch, 10-inch heavy fiber class)
- **Firmware:** Betaflight **4.5.0** on an STM32F405 board with an ICM-42688-P gyro.
- **Loop rates:** gyro at **8 kHz**, `pid_process_denom = 2`, so the **PID loop runs at 4 kHz**. RC link at **250 Hz**.
- **Motors:** **DShot300, bidirectional** (with dshot_burst), and the **RPM filter on** (`rpm_filter_min_hz = 50`). On the idle test (command 1050), all four motors ran at 1186–1214 rpm.
- **Battery: 8S**, reading 33.6–33.8 V full (4.2 V per cell). Cell thresholds are **2.80 V minimum and 3.00 V warning, so Li-ion**. The pilot's own packs (6S4P/6S5P) are the other end of the class. **The class spans 6S–8S Li-ion.**
- **Throttle and arming:** `min_throttle = 1070`; `failsafe_throttle = 1400`; `small_angle = 100` (arms at any angle).
- **The builder's PIDs**, the same on every drone in the batch, and never overwritten:

  | Axis | P | I | D | D min | Feedforward |
  |---|---|---|---|---|---|
  | roll | 65 | 20 | 70 | 60 | 80 (factory) / 40 (pilot) |
  | pitch | 60 | 20 | 65 | 60 | 80 / 40 |
  | yaw | BF default | 30 | 0 | — | 0 |

  Also `iterm_relax_cutoff = 8`, simplified tuning off, `throttle_boost = 5` (default).
- **Filters (heavy, hand-set by the builder):**
  - gyro LPF1 dynamic 35–90 Hz (biquad) and LPF2 static 90 Hz (biquad)
  - a gyro notch at 50 Hz (cutoff 35)
  - a dynamic notch at 60–200 Hz (Q 500)
  - D-term LPF1 dynamic 35–80 Hz (biquad, static 63) and LPF2 80 Hz (biquad)
  - a D-term notch at 60 Hz (cutoff 45)

  **What this means physically:** strong airframe and arm resonance in the 50–60 Hz region on these frames, and a lot of filter phase delay. Both are part of why a heavy quad feels "behind the sticks", and part of the PR-1 throttle-punch shake.

## 2. Rate profiles

Betaflight ACTUAL rates: the centre sensitivity and the full-stick rate are in °/s, and expo runs 0–1.

| Setting (Betaflight CLI) | OTU factory ("sharp") | **Pilot's flown set ("ideal")** | FpvPrep standard heavy-quad set | **Player default** (D-150, §2d) | **Sim default** (the core's tests) |
|---|---|---|---|---|---|
| `rates_type` | ACTUAL | ACTUAL | ACTUAL | **ACTUAL** | ACTUAL |
| roll / pitch centre (`*_rc_rate` × 10) | 70 | 50 | 50 | **50** | **55** |
| roll / pitch full stick (`*_srate` × 10) | 150 | 250 | 220 | **250** | **225** |
| roll / pitch expo (`*_expo` / 100) | 0 | 0.45 | 0.45 | **0.45** | **0.34** |
| yaw centre | 70 | 90 | 80 | **90** | **85** |
| yaw full stick | 150 | 300 | 240 | **300** | **260** |
| yaw expo | 0 | 0.20 | 0.20 | **0.20** | **0.15** |
| `thr_mid` | 50 | 50 | builder's | **100** (§2d) | **50** |
| `thr_expo` | 0 | 25 | builder's | **48** (§2d) | **10** |
| `deadband` / `yaw_deadband` | 0 / 0 | 3 / 3 | 4 / 5 | **4 / 5** | **2 / 2** |
| `rc_smoothing_auto_factor` | 30 | 60 | 80 | **80** | **50** |
| `f_roll` / `f_pitch` (feedforward) | 80 | 40 | builder's, with `feedforward_transition 40`, `jitter_factor 12`, `boost 0` | **80**, with `feedforward_transition 40`, `jitter_factor 12`, `boost 0` | **50** |
| `f_yaw` | 0 | 0 | — | **0** | **0** |
| `vbat_sag_compensation` | 0 | 0 | 0 (100 in an earlier FpvPrep) | **0** | **0** (offered as an option) |
| `feature AIRMODE` | on (Betaflight 4.5's default; no config disables it) | on (the saved quads' `diff all` never disables it, nor maps an AIRMODE switch) | on (the presets leave it) | **off** (D-086) | **off** (D-086, model 69) |

**Airmode (D-086).** The pilot, asked at G7: "no software mode for this": they find the stick's sweet spot or disarm right before touchdown. Both defaults fly without airmode since model 69, and airmode stays a switch (the compared variant). The configs read here say otherwise: Betaflight 4.5 enables `AIRMODE` by default (`config/feature.c`), and none of the 72 saved quads' `diff all` after FpvPrep's setup (Betaflight 4.5.0 and 4.5.2) prints `feature -AIRMODE` or maps the AIRMODE box (28) to a switch, and no preset sets it. Without airmode Betaflight keeps 0.5 + throttle of the PID mix below half throttle and holds the I term at zero under `min_check` (`mixer.c` `applyMixerAdjustment`, `core.c` `processRxModes`), so the whole flight below half throttle flies with 50–100 % of the mix's authority, not only the touchdown.

**How the sim default was set:** the pilot's flown set moved **25 % of the way toward the factory set**, and **throttle moved 60 %**, because the pilot stressed it: "especially throttle - you dont always get the chance to set comfortable throttle". These are named, tunable defaults. The pilot adjusts them after MVP-1.

**Since D-066 the player flies its own default,** not the sim default column: §2a's, since D-076 §2b's, and since D-150 §2d's, the player default column. The sim core's `FcSettings.Default` keeps the sim default column as the fixed controller of its tests and golden flights. Moving it means re-recording the goldens, audited case by case.

## 2a. The player's default (D-066)

*Superseded by §2b (D-076): its rates stay; the throttle, deadband, smoothing and feedforward now follow the pilot's saved quad configs.*

The pilot, after the first flights: the sim's rates feel "overly smooth". Take FpvPrep's profiles, but "without that 'throttle softer softer' applied". Builders ship high throttle curves, the pilot softens them "only for a little bit", and such drones lift off at 30–45 % throttle.

**What was read:** FpvPrep's saved profiles for 10-inch heavy fiber quads, and the CLI dumps it takes before and after configuring a drone.
- **The rates:** every 10-inch profile holds the same rates, FpvPrep's standard heavy-quad set (§2, with its reasoning in §3).
- **The throttle:** each profile's `thr_mid` / `thr_expo` is the builder's curve after FpvPrep's `throttle softer` command.
  - One step moves `thr_expo` by 10 toward the expo that gives the most stick travel between lift-off power and cruise power (FpvPrep's marks: 50 % and 85 % of power). `thr_mid` stays the builder's.
  - The profile taken holds 100 / 48: its drones arrive from the builder with 100 / 100 (in every rate profile of every "before" dump), and `throttle softer` was applied twice (100 → 68 → 48).
  - **Without that step,** the curve is the builder's: **`thr_mid 100`, `thr_expo 100`**. On Betaflight's table that is power = 1 − (1 − stick)³, so a lot of power comes in the first third of the stick.
- **TPA and the throttle limit:** the profile's builder leaves both at Betaflight 4.5's defaults: TPA on D, 65 % above 1350 µs; `throttle_limit_type SCALE` at 100 %, which limits nothing. The sim core already has these.

| Setting (Betaflight CLI) | The profile as saved | Without `throttle softer` | **Player default** |
|---|---|---|---|
| `rates_type` | ACTUAL | ACTUAL | **ACTUAL** |
| Roll and pitch: centre / full stick, °/s / expo | 50 / 220 / 0.45 | 50 / 220 / 0.45 | **50 / 220 / 0.45** |
| Yaw: centre / full stick, °/s / expo | 80 / 240 / 0.20 | 80 / 240 / 0.20 | **80 / 240 / 0.20** |
| Throttle: `thr_mid` / `thr_expo` | 100 / 48 | 100 / 100 | **100 / 100** |

- **Taken:** only these rows, the ones the Calibrate screen edits (INP-03). Everything else stays the sim default column's.
- **Also in the profile, not taken yet** (INP-07; none is on the screen):
  - `deadband` 4 / `yaw_deadband` 5
  - `rc_smoothing_auto_factor` 80
  - `feedforward_transition` 40, `feedforward_jitter_factor` 12, `feedforward_boost` 0
  - `vbat_sag_compensation` 0, which the sim already has
  - The smoothing and the feedforward transition are both softer around centre than the sim's 50 and 0, so taking them would go against "overly smooth".
- **Where it lives:** `FcSettingsStore.PlayerDefault`. A profile folder with no `fc-settings.json` flies it, and so does the smoke test. Calibrate → Rates → **Defaults** restores it. A saved `fc-settings.json` keeps its own values.

**The rates, before and after.** The profile's rates are 6–12 % gentler than the earlier default from centre to 90 % of the stick: at half stick, roll gives 49 °/s against 56 °/s, and yaw 72 °/s against 80 °/s. So the new rate numbers do not cure "overly smooth". If the sim still feels smooth at the pilot's real rates, the cause lies in the plant's power and inertia (D-066) or the controller's response, not in these numbers.

| Stick | 0.1 | 0.2 | 0.3 | 0.4 | 0.5 | 0.6 | 0.7 | 0.8 | 0.9 | 1.0 |
|---|---|---|---|---|---|---|---|---|---|---|
| Roll and pitch before (55 / 225 / 0.34), °/s | 6.3 | 15.2 | 26.3 | 39.8 | 56.1 | 75.7 | 100.0 | 130.7 | 170.9 | 225.0 |
| Roll and pitch after (50 / 220 / 0.45), °/s | 5.7 | 13.5 | 23.2 | 35.0 | 49.3 | 66.9 | 89.5 | 119.6 | 161.2 | 220.0 |
| Yaw before (85 / 260 / 0.15), °/s | 9.6 | 22.5 | 38.4 | 57.4 | 79.6 | 105.3 | 135.1 | 169.8 | 210.8 | 260.0 |
| Yaw after (80 / 240 / 0.20), °/s | 8.9 | 20.7 | 35.1 | 52.2 | 72.1 | 95.2 | 122.1 | 154.0 | 192.5 | 240.0 |

**The throttle curve, before and after.** The throttle command is rcCommand after `min_check` 1050 and the curve, as a % of 1000–2000 µs. The mixer then spreads it from the 5.5 % idle to full.

| Throttle stick, % | 10 | 20 | 30 | 40 | 50 | 60 | 70 | 80 | 90 | 100 |
|---|---|---|---|---|---|---|---|---|---|---|
| Before, 50 / 10 | 6.1 | 17.7 | 28.2 | 38.1 | 47.6 | 57.1 | 66.7 | 76.9 | 87.8 | 100 |
| After, 100 / 100 | 14.3 | 39.7 | 59.5 | 74.4 | 85.1 | 92.3 | 96.7 | 99.0 | 99.9 | 100 |

Betaflight's table points, at rcData 1050 + 95k µs, are 0, 116, 221, 318, 410, 500, 590, 682, 779, 884, 1000 before, and 0, 271, 488, 657, 784, 875, 936, 973, 992, 999, 1000 after.

**What the curve alone moves.** The lift-off throttle also depends on the drone's thrust and mass, which D-066 re-derives. With the same plant, the same command now comes at a lower stick:
- **The nominal drone's hover:** 0.482 of the stick on 50 / 10 is a 45.9 % command. On 100 / 100 that is **22.7 %** of the stick.
- **A lift-off at 80 % on a near-linear curve** (79 % command) moves to **43.5 %**.
- **For D-066's power check, read through this curve:** the pilot's 30–45 % lift-off stick is a **59.5–80.3 % throttle command**. A command of 50, 55, 62 or 65 % is 24.7, 27.5, 31.4 or 33.1 % of the stick. §3's real lift-off near 62 % power is about 31 % of the stick, consistent with FpvPrep's record of about 28 % on this curve.

## 2b. The player's default (D-076)

The pilot, on the model-26 build: "you never implemented the default controller rates. it's still ultra smooth and slow"; roll and yaw are "super slow"; the throttle should lift off "A LITTLE BIT" earlier.

**Why model 26 flew the old numbers.** The pilot's own `fc-settings.json` on the build machine was saved before D-066. It held the sim default column's rows (55 / 225 / 0.34, 85 / 260 / 0.15) with `thr_mid` moved to 78 and `thr_expo` at 10. A saved file holds every row, so §2a never reached the pilot: model 26 flew those rates on 78 / 10. Now a file of the old format takes today's defaults (see "The file" below).

**What was read:** FpvPrep's presets and the pilot's saved quad configs (the `diff all` FpvPrep keeps after configuring each drone), for the БЕШКЕТ, БЕШКЕТ10Х8, БЕШКЕТ13Х4, ОТУ, ОТУ10 and ОТУ20 builds.
- **The active rate profile is 0 in every config.** `# restore original rateprofile selection` restores `rateprofile 0`, and no adjustment range switches rate profiles (none uses function 12). Profiles 1–3 are the builders' leftovers and are never selected: 120 / 360 °/s with no expo on БЕШКЕТ and БЕШКЕТ13Х4, and 10 / 440 °/s on БЕШКЕТ10Х8.
- **The rates:** profile 0 holds FpvPrep's standard set in every preset and in all but three configs: 50 / 220 / 0.45 on roll and pitch, 80 / 240 / 0.20 on yaw. The three are two БЕШКЕТ still on the builder's 120 / 360, and one БЕШКЕТ13Х4 with yaw at 90 / 280.
- **Deadband, smoothing and feedforward's shaping,** in every preset and in all but the two unconfigured БЕШКЕТ:
  - `deadband` 4, `yaw_deadband` 5
  - `rc_smoothing_auto_factor` 80
  - `feedforward_transition` 40, `feedforward_jitter_factor` 12, `feedforward_boost` 0
- **Set per build; FpvPrep never changes them** (each config's "before" matches its "after"):
  - **The feedforward gains** (`f_roll` / `f_pitch` / `f_yaw`):
    - БЕШКЕТ: 20 / 25 / 45
    - БЕШКЕТ10Х8: 100 / 100 / 100
    - БЕШКЕТ13Х4: 65 / 74 / 65
    - the OTU builds: 80 / 80 / 0, except 40 / 40 / 0 on the one ОТУ that carried the pilot's own tune before FpvPrep
  - **`rc_smoothing`:** OFF on БЕШКЕТ10Х8 and БЕШКЕТ13Х4, on elsewhere.
  - **The sim takes the OTU builder's values,** because it flies that builder's PIDs (§1): feedforward 80 / 80 / 0, with RC smoothing on.
- **The throttle curves in profile 0** (`thr_mid` / `thr_expo`):
  - **100 / 36** (the БЕШКЕТ10Х8 preset) is the most common, about half the configs.
  - **100 / 48** (the БЕШКЕТ10Х4 and VIRIY 10 presets) comes next.
  - Others with `thr_mid` 100: expo 46, 55, 65, 68, 78, 80 and 100.
  - The OTU builds: 50 / 0, 50 / 20 and 50 / 25.

**The throttle: 100 / 36.** It is the curve the pilot's saved configs hold most. It is also the softest of the builder-shaped curves (`thr_mid` 100), so it is the smallest step earlier from what the pilot flew. The OTU builds' 50 / x curves lift off later than 78 / 10 when a bottle is carried, so none of them moves liftoff earlier. The physics (D-066's mass and power) is unchanged.

**Liftoff and hover, before and after.** The stick, as a % of its travel, is shown liftoff / hover.

How it was computed (`LiftoffTests`):
- The session's own setup on the sim core, headless: Calm, a full pack, legs on.
- **The hover** is held 100 m up.
- **The liftoff** is the throttle at which the standing drone leaves the floor, on a slow ramp.

| Bottle | Mixer throttle | Before: the pilot's save, 78 / 10 | Model 26's default, 100 / 100 (never reached the pilot) | After: the default, 100 / 36 | After: the pilot's save as read now, 78 / 36 |
|---|---|---|---|---|---|
| 0 kg | 40.1 / 40.4 % | 40.1 / 40.3 | 20.2 / 20.3 | **31.1 / 31.3** | **32.7 / 32.9** |
| 1 kg | 46.4 / 46.7 % | 46.3 / 46.6 | 23.0 / 23.1 | **36.2 / 36.4** | **38.8 / 39.0** |
| 2 kg | 51.8 / 52.7 % | 51.7 / 52.6 | 25.7 / 26.2 | **40.8 / 41.5** | **44.3 / 45.3** |

- **The pilot's own save:**
  - It keeps its `thr_mid` 78, a value the pilot changed, and takes `thr_expo` 36.
  - Liftoff comes about 7.5 points of stick earlier at every load.
- **A fresh profile, or Calibrate → Rates → Defaults,** gives 100 / 36:
  - Liftoff comes 9–11 points earlier than on 78 / 10.
  - That is inside the pilot's 30–45 % (D-066) at 0–2 kg.
- **The ground's cushion** lifts the drone off 0.3–0.9 points of mixer throttle below its hover.
- **The ramp's rate** moves the liftoff by up to half a point.

**The rates did not get faster.** From centre to 90 % of the stick, FpvPrep's set is 6–12 % gentler than the 55 / 225 / 0.34 the pilot's save flew (§2a's table). If roll and yaw still feel "super slow" at the pilot's real rates, the cause is the drone's response, not these numbers.

**The file (format 2).** `fc-settings.json` now reads `"fpv450 fc settings 2"`.
- **A format-1 file** was written with either the sim default column (before D-066) or §2a's default.
- **Reading one:**
  - every value equal to either old default takes today's default
  - any other value is the pilot's own and stays
- **Saving:** reading writes nothing, and the next change saves format 2.

## 2c. The throttle at the hover (model 108)

The pilot, after ХАНТЕР-09's flights: "i cant seem to find that sweet throttle stick position when trying to slowly fly through objects sometimes… make it a bit more stable", but "you can't hold the position when flying on low alt stabilized that easily - tis life… there should be some balance". They are "more than sure it's the settings, not a faulty physics engine".

**Measured, from the pilot's flights and headless** (the stick in % of its travel, the mixer throttle in % before the idle):
- **The pilot's two Calm flights with 2 kg, legs on** (on their save, 78 / 36), over the level, slow, airborne half-seconds: the hover's mixer throttle is 50.8 and 51.5 %, at 43.1 and 43.9 % of stick. One Calm 1 kg flight: 45.8 %, at 38.2 %.
- **Headless** (`LiftoffTests`: the session's setup, Calm, a full pack, 100 m up): the hover's mixer throttle is 39.1 / 45.5 / 51.5 % at 0 / 1 / 2 kg; another seed gives 50.8 % at 2 kg, 0.75 m up 51.7 %. It rises as the pack drains, to 56.6 / 60.7 / 63.4 % at 70 / 40 / 20 % charge (no sag compensation).
- **The class check (§3):** 51.5 % of mixer is 54 % of motor power, inside the loaded class's 50–65 %.
- **The climb for a point of mixer throttle over the 2 kg hover:** 0.24 m/s after 1 s, 0.43 m/s after 2 s, 0.79 m/s after 5 s, about 1.0 m/s steady. That is a heave time constant of about 4 s (damping 0.24 /s). Blade-element momentum theory at a fixed rotor speed gives 0.21 /s for this rotor (2 blades, solidity 0.10, lift slope 5.7, inflow ratio 0.117 at 93 m/s tip speed). The axis is close to an integrator for the first seconds: the "tis life" part.
- **The physics' own unsteadiness near the ground** (2 kg, the stick held still for 4 s after a closed-loop hover; Calm and Still read alike):
  - The vertical force's fast fluctuation (under 0.2 s) is 0.80 % of the weight at every height, 0.5 m to 100 m: the rotors' own wakes (D-064).
  - Its slow part (0.2 s means) is 0.20 % of the weight at 1 m and at 100 m, 0.25 % at 0.75 m and 0.43 % at 0.5 m, where the rotors are 0.44 m up and the recirculation (inside 4 R) reaches them.
  - With the stick still, the height wanders 6–7 mm about its trend over 4 s at 0.5 m, 1–3 mm at 0.75–1 m and at 100 m, and 0.07 mm with every effect off.
  - Published: Cheeseman and Bennett's mean thrust gain is 0.4 % at 4 R; the multirotor measurements (Sanchez-Cuevas et al., Conyers et al.) put the large gains and the recirculation below about z/R 1–2. Not beyond realistic.
- **The pilot's own thumb in their low hovers** (a rotor within 1.2 m of the ground): the stick moves 0.42 % (sd) within half a second, the height 1.2 cm. On 78 / 36 that is 0.37 points of mixer, about 0.09 m/s², over ten times the physics' own slow push.

So the stick's gain at the hover sets what the pilot feels, and the physics is not the cause.

**The curve: `thr_mid` 52, `thr_expo` 50**, Betaflight's way (D-023: Betaflight 4.5's curve passes through mid at mid):
- **`thr_mid` 52** is the whole number at or just above the full-pack hover with the usual 2 kg (51.5 % headless, 50.8–51.5 % in the pilot's flights), which only rises as the pack drains.
- **`thr_expo` 50** makes the stick's gain at the 2 kg hover 0.53 points of mixer a point of stick (0.55 just below), flat over ±10 % of stick. That is 40 % under the pilot's 78 / 36 and 55 % under the old default 100 / 36. Not an altitude hold: the axis still integrates, and the hover still moves with the pack, the line and the ground. Betaflight guides start `thr_expo` at 0.3–0.65; the pilot's own flown set (§2) was 50 / 25.

| At the 2 kg hover | The pilot's save 78 / 36 | The old default 100 / 36 | **The default 52 / 50** |
|---|---|---|---|
| Hover stick | 44.0 % | 40.6 % | **53.5 %** |
| Mixer points a point of stick | 0.874 | 1.168 | **0.526** |
| Climb for 1 % of stick, after 1 s | 0.206 m/s | 0.276 m/s | **0.124 m/s** |
| Climb for 1 % of stick, after 2 s | 0.374 m/s | 0.500 m/s | **0.225 m/s** |

- **The hover stick moves up:** 33.3 / 42.5 / 53.5 % at 0 / 1 / 2 kg on 52 / 50, against 31.8 / 37.8 / 44.0 % on the pilot's save. The liftoff is 33.1 / 41.2 / 51.4 %: inside the pilot's 30–45 % (D-066) at 0 and 1 kg, not at 2 kg. The OSD's throttle (the stick from `min_check`, D-080) reads about 51 % in the 2 kg hover, against 41 % on the pilot's save. Betaflight 2025.12's hover point would keep the stick lower with the same flat part, but it is past 4.5.
- **The pilot's save is kept:** it holds `thr_mid` 78 (their own, set before D-066) and `thr_expo` 36. A fresh profile, or Calibrate → Rates → Defaults, gives 52 / 50. The file's format stays 2: a saved file holds its throttle.

## 2d. Swifter rates and an earlier liftoff (D-150)

The pilot, 2026-12-07: the default rates "a tad bit more swift as they are in my FpvPrep profiles", and the throttle curve "a bit more powerful - let it lift off at around 35".

**The rates.** The default already was FpvPrep's set (§2b), so the swifter set is the one the pilot named their own (§2's flown set): roll and pitch 50 / 250 °/s, expo 0.45; yaw 90 / 300 °/s, expo 0.20. The centre stays; full stick is 14 % faster on roll and pitch, 25 % on yaw. With the player default's deadband (4 / 5), in °/s:

| Stick | 0.1 | 0.2 | 0.3 | 0.4 | 0.5 | 0.6 | 0.7 | 0.8 | 0.9 | 1.0 |
|---|---|---|---|---|---|---|---|---|---|---|
| Roll and pitch before (50 / 220 / 0.45) | 5.4 | 13.2 | 22.9 | 34.6 | 48.9 | 66.6 | 89.2 | 119.3 | 161.0 | 220.0 |
| Roll and pitch after (50 / 250 / 0.45) | 5.6 | 13.8 | 24.3 | 37.3 | 53.2 | 73.1 | 98.8 | 133.3 | 181.5 | 250.0 |
| Yaw before (80 / 240 / 0.20) | 8.3 | 20.1 | 34.4 | 51.5 | 71.4 | 94.6 | 121.6 | 153.6 | 192.3 | 240.0 |
| Yaw after (90 / 300 / 0.20) | 9.6 | 23.5 | 40.8 | 61.7 | 86.3 | 115.2 | 149.2 | 189.6 | 238.9 | 300.0 |

**The throttle: `thr_mid` 100, `thr_expo` 48.** Measured headless as §2b and §2c (`LiftoffTests`: the session's setup, Calm, a full pack, legs on, flat ground; the hover held 100 m up; the liftoff on a slow ramp). The stick, as a % of its travel, is shown liftoff / hover. The 3 kg row flies drone.json with its payload range raised in the test only, until the setup's cargo reaches 3 kg (D-149).

| Bottle | All up | Mixer throttle | D-125's 65 / 43 (the pilot's save) | The old default 52 / 50 | **The default 100 / 48** |
|---|---|---|---|---|---|
| 0.8 kg | 4.76 kg | 43.3 / 44.2 % | 36.3 / 37.3 | 39.4 / 40.7 | **30.5 / 31.1** |
| 1 kg | 4.96 kg | 44.6 / 45.5 % | 37.7 / 38.7 | 41.2 / 42.5 | **31.4 / 32.0** |
| 2 kg | 5.96 kg | 50.4 / 51.5 % | 44.5 / 46.1 | 51.4 / 53.5 | **36.0 / 37.0** |
| 3 kg | 6.96 kg | 56.3 / 57.4 % | 52.6 / 54.4 | 62.4 / 64.1 | **41.0 / 42.0** |

- **Flown on its own curve,** the stick raised 0.5 % a second, the 2 kg drone lifts off at **35.9 %** of stick.
- **Why `thr_mid` 100:** it is the builder's shape most of the pilot's quads fly (§2b; only the OTU builds keep 50 / x), and it keeps the liftoff well inside D-066's 30–45 % at every cargo from 0.8 to 3 kg. A lower `thr_mid` with a higher expo flattens the 2 kg hover, but only on the ranges' edges (derived: every whole-number curve through Betaflight's table on the mixer throttles above). The flattest that keeps every cargo inside 30–45 %, 67 / 66, has a slope of 0.85 at the 2 kg hover, with liftoff at 30.2 / 37.4 / 44.9 % for 0.8 / 2 / 3 kg; flatter ones leave the range (near 53 / 100: 27 % at 0.8 kg, past 70 % at 3 kg).
- **Why 48:** the second most common curve in the pilot's saved configs, and two presets' (§2b). The most common, 100 / 36, lifts the 2 kg drone off at 39.6 %, outside 35 ± 3. 100 / 50 (35.4 %) is in no config, and 100 / 55 (33.6 %, one quad) lifts 0.8 kg off at 28.9 %, under 30.
- **The cost, the pilot's trade (D-150):** at the 2 kg hover a point of stick moves the mixer throttle 1.168 points, **1.61 times** 65 / 43's 0.726, and more than the pilot's 78 / 36 (0.874, §2c) that made the hover hard to find. With 0.8 or 1 kg it is 1.379 against 0.884. The climb for 1 % of stick over the 2 kg hover is 0.276 m/s after 1 s and 0.500 m/s after 2 s, against 0.171 and 0.311 on 65 / 43.
- **The OSD's throttle** (the stick from `min_check`, D-080) reads about 34 % in the 2 kg hover.

**The file (format 3).** `fc-settings.json` now reads `"fpv450 fc settings 3"`.
- **A format-2 file** was written with D-076's default: the rates 50 / 220 / 0.45 and 80 / 240 / 0.20, the throttle 52 / 50, or the 65 / 43 D-125 settled as the default-to-be.
- **Reading one:** every value equal to one of those takes today's default; any other value is the pilot's own and stays. The pilot's own save holds exactly those rates and 65 / 43, so it reads as all today's defaults.
- **A format-1 file** is read as before (§2b). Reading writes nothing, and the next change saves format 3.

## 2e. The pilot's yaw, and Calibrate's Tuning page (D-173)

The pilot, 2026-12-11: "yaw is super slow … just look into my profile and curves". The game flew the OTU builder's yaw, P 45 / I 30 (§1); the pilot's latest 4UMA configs fly P 120 / I 80 (`docs/reviews/w27-liftoff-yaw.md` §4, "Whose tune").
- **The player default's yaw** (*pilot*): `p_yaw` 120 and `f_yaw` 0, set in the latest 4UMA configs' PID profile; `i_yaw` 80 and `d_yaw` 0, which those configs leave at Betaflight 4.5.0's `PID_YAW_DEFAULT` (*published*, `flight/pid.h`). Roll and pitch stay the builder's (D-165, D-166).
- **Calibrate's Tuning tab** edits, beside the Rates tab, the PIDs per axis (P / I / D / F), feedforward's transition, jitter and boost, `dshot_idle_value` (shown in %), `tpa_rate` and `tpa_breakpoint`, `deadband` and `yaw_deadband`, `rc_smoothing_auto_factor` and the setpoint and feedforward cutoffs (0 shown as auto). Each row holds Betaflight 4.5.0's range from `cli/settings.c` (*published*): P, I, D 0–250, F 0–1000, idle 0–2000, TPA 0–100 % from 1000–2000 µs, transition 0–100, jitter 0–20, boost 0–50, deadband 0–32 and 0–100, auto factor 0–250, cutoffs 0–255 Hz.
- **Not on it, because the model has no such piece:** `dyn_idle_min_rpm` (the 4UMA configs' 10, dynamic idle). Modelled but left off the page: D min, anti-gravity, `feedforward_smooth_factor`, `tpa_mode`, the RC smoothing switch and its throttle cutoff; a saved file still carries them.

**The file (format 4).** `fc-settings.json` now reads `"fpv450 fc settings 4"` and holds every row of both pages.
- **A format-3 file** was written with D-150's default, the builder's yaw included. Reading one, a value equal to that default takes today's; any other value is the pilot's own and stays. Its eleven rows have the same defaults today, so the pilot's own save (the 4UMA rates and 12 / 12) flies its eleven values as saved, with the 4UMA's yaw PIDs and today's defaults for everything else.
- Formats 1 and 2 are read as before. Reading writes nothing, and the next change saves format 4.

## 3. Other class data from FpvPrep's notes
- **Liftoff and hover power.** A loaded heavy quad lifted off at **about 62 % motor power**. Its builder had shaped the throttle as `thr_mid 100, thr_expo 100`, so power = 1 − (1 − stick)³, which spreads the last 10 % of power over almost half the stick. FpvPrep had calculated hover at 31–52 %; the real drone needed more. **Use this as a plant-realism check:** a loaded Svinoriz should lift off around 50–65 % motor power.
- **Rate reasoning (FpvPrep standard set).** A pilot closing the attitude loop through video works at a crossover of about 2.4–2.8 rad/s (the wind study measured about 3.3 rad/s). A 1° error needs about 4.5 % stick, so the centre is about 50–58 °/s. The look-ahead pitch-up needs 100–150 °/s; turns live below 72 °/s of yaw. Yaw authority on these sizes is only **about 500–800 °/s²**.
- **The radio is a TX12 MKII on EdgeTX 2.8.0.** A real failure mode the pilot hit: stick calibration with two axes of nearly zero span (79 / 1 and 85 / 0, against healthy spans of 683–903), which then behave like switches. The sim's calibration wizard must detect this and tell the pilot to recalibrate the radio (INP-02).
- **Payload and PIDs:** a payload adds 40–100 % roll and pitch inertia, against about 35 % more motor gain at the higher hover throttle, leaving the loop 4–32 % weaker than when tuned empty. That is why FpvPrep scales PIDs only in 10 % steps, and why the sim should behave the same way with payload.

## 4. What this means for the sim (decision D-023)
- **The flight-controller model mirrors Betaflight 4.5:**
  - ACTUAL rates
  - the throttle curve (`thr_mid`, `thr_expo`, Betaflight's 11-point table)
  - deadband
  - RC smoothing (auto factor)
  - feedforward (transition, jitter, boost)
  - PID with Betaflight's internal scaling, plus D min and I-term relax
  - throttle boost
  - battery sag compensation
  - optionally the gyro and D-term filter chain (the phase delay matters for feel)
- **The config uses Betaflight CLI names,** so a real `diff all` can be imported later.
- **The first UI** (Calibrate) exposes rates and the throttle curve, like FpvPrep's `set controls -m` and `throttle -m`. **Room is left** for later pilot requests: feedforward, smoothing, deadband, PID stiffness steps, sag compensation, throttle softer/stiffer.
- **Two checks of the physics plant** (phase 6):
  1. The real builder PIDs above give a stable, well-damped loop on the sim plant.
  2. A loaded drone lifts off near 50–65 % motor power.
- **Battery:** the class spans 6S–8S Li-ion. The pack voltage and arrangement for "Svinoriz 10 Opto" (two packs) is researched in phase 5.

## 5. ANGLE on the saved profiles (D-196, `angle-mode`)
The pilot's 154 saved profiles, read for the self-levelling mode's settings. *Pilot* unless said; Betaflight 4.5.0's defaults are *published* (`flight/pid.c`, `flight/imu.c`, `sensors/acceleration_init.c`, `fc/core.c`).

| Setting | Saved profiles | Betaflight's default | **The sim's** |
|---|---|---|---|
| `angle_limit` | 45 on most, 35 or 40 on a few | 60 | **45** |
| `angle_p_gain` | 30 on most, 35 or 40 on a few | 50 | **30** |
| `angle_feedforward`, `angle_feedforward_smoothing_ms`, `angle_earth_ref`, `level_race_mode` | never changed | 50, 80, 100, OFF | the default |
| `thr_corr_value`, `thr_corr_angle` | never changed | 0, 800 | the default |
| `acc_trim_roll`, `acc_trim_pitch` | never changed | 0, 0 | the default |
| `acc_lpf_hz` | 25; 15 on about a seventh | 25 | **25** |
| `imu_dcm_kp`, `imu_dcm_ki` | 2500; 1500 on about a tenth; ki never changed | 2500, 0 | **2500, 0** |
| `small_angle` | 100 or 180 on every one | 25 | not modelled: the drone arms at any tilt |

- **The switch:** 142 of the profiles set ANGLE, on AUX2 or AUX3 and never on the arm's channel (the arm is on AUX1 in all). On many of them its range is the middle of a three-position switch.
- These are `FcSettings.Default`'s values, so the player's defaults carry them too.
