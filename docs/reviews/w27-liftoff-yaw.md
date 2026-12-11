# W27: the rates, the yaw and the lift-off throttle

The pilot, after flying model 113: the rates "seem too primitive or maybe they don't work as intended", "yaw is super slow", and "throttle lifts the drone off at 60+ throttle when in real life it lifts off at 20–35". This note measures what the game does with the pilot's own settings, headless through the real chain (stick → curve → controller → mixer → ESCs → motors → rotors → body → legs → ground), and gives a verdict per item. **Nothing in the sim core changed.** Propulsion and mass are untouched: the reference analyst is researching the real 4UMA (ЧУМА) and OTU20 propulsion in parallel.

- **Branch:** `unity/physics/physics-integration-2--w27-liftoff-yaw`, from the line at model 116.
- **The bench:** `dotnet run -c Release --project tools/flightbench -- --liftoff-yaw` prints §1–§5's tables (`tools/flightbench/LiftoffYawCase.cs`). `--liftoff-log <log>...` reads the lift-offs and near-hovers of flight logs; `--rate-log <log>...` reads their rate tracking.
- **The pilot's flights:** their 43 latest flights (model 113, hunter-09, 1.7 kg, legs on, Severe wind, Severe thunderstorm, a full pack), read with `--liftoff-log` and `--rate-log`. Model 116 changed nothing these numbers depend on: the bench's hover matches the logs' (§3).
- **Labels:** *pilot* (their words or their saved settings and configs), *measured* (this bench or the pilot's logs), *published* (Betaflight 4.5.0's source), *derived* (worked here from those), *assumed*.

## Verdicts

| Item | Verdict | Cause |
|---|---|---|
| 1. The settings reach the flight | **Correct as is** | The file is read with no problem and flown bit for bit; each curve change the pilot made is in their logs' headers. |
| 2. The formulas against Betaflight 4.5 | **Correct as is** | Rates, deadband, throttle table, `min_check`, the OSD's throttle number, the mixer's airmode-off transition and the DShot endpoints match the source. No bug. |
| 3. Lift-off at 60+ | **Model gap: propulsion against the pilot's account**, plus two effects that work as designed | Calm and dry, the 1.7 kg drone needs 49–50 % of power to leave the ground (OSD 53 on the pilot's 12 / 12). The pilot's wet spawn holds the legs down with 8–13 N (+5 to +8 OSD), and their quick stick against that hold adds about +6. Curve, OSD and calibration add nothing. |
| 4. Slow yaw | **Default gap (the yaw tune), physics correct** | The game flies the OTU builder's yaw, P 45 / I 30, which matches the pilot's OTU configs. Their 4UMA configs fly P 120 / I 80: small yaw inputs track 2.8 times faster with it. Full-stick yaw is limited by the physics, about 160 ms to 90 % under either tune. |
| 5. Roll and pitch | **Correct as is** | They reach 220 °/s in 54 / 62 ms (t90). In the pilot's flights, roll and pitch lag the stick by about 30 ms; yaw lags by about 80 ms. |
| 6. "Too primitive" | **Screen gap** | Calibrate edits 11 of the about 60 settings the model flies. The pilot's quads set PIDs, idle, TPA, feedforward and RC smoothing, which the screen can't reach. |

## 1. The settings reach the flight

**The chain.** Calibrate's rates panel saves `fc-settings.json`. When a flight scene loads, `FlightSessionHost.OnEnable` reads it through `SessionInputs.FromProfile` → `FcSettingsStore.Load`. `SessionSetup.Build` hands it to the setup, and `FlightCore` builds its `FlightController` from it.
- R restarts reuse the scene's inputs.
- Calibrate is reached from the menu, so the next flight scene reads the file again. Nothing is read once and kept stale.
- The pilot's `Player.log` holds no settings error.

**The pilot's file** (*pilot*): format 3, roll and pitch 5 / 22 / 45, yaw 8 / 24 / 20, `thr_mid` 12, `thr_expo` 12. Format 3 is read as written: only formats 1 and 2 swap old defaults. Every field the file lacks is the player default's: deadband 4 / 5 µs, RC smoothing auto 80, feedforward 80 / 80 / 0 (transition 40, jitter 12, boost 0), the builder's PIDs, airmode off, `dshot_idle_value` 550 and `min_check` 1050.

**Measured, through the game's own classes:**

| Setting | The file | Flown (`FlightCore.Settings`) |
|---|---|---|
| roll and pitch rc_rate / srate / expo | 5 / 22 / 45 | 5 / 22 / 45 |
| yaw rc_rate / srate / expo | 8 / 24 / 20 | 8 / 24 / 20 |
| thr_mid / thr_expo | 12 / 12 | 12 / 12 |

| Axis | Centre, °/s | Setpoint at stick 0.25 / 0.5 / 0.75 / 1.0, °/s |
|---|---|---|
| roll, pitch | 50 | 17.8 / 48.9 / 103.1 / 220.0 |
| yaw | 80 | 26.9 / 71.4 / 136.9 / 240.0 |

**The logs agree.** The headers of the pilot's 43 flights record what each flew: 100 / 48 (the player default, 14 flights), then 100 / 4 (8), 12 / 62 (5) and 12 / 12 (16). Each change the pilot saved reached the next flight.

**Pinned by** `SessionTests.ThePilotsSettingsFileIsTheOneFlown`. It saves the file's exact text to a profile folder, reads it with `FromProfile` (no problem), builds the flight, and checks the eleven rows flown, the rest the player default's, 220 and 240 °/s at full stick, and 12 / 12's command at the OSD's 42 %.

## 2. The formulas against Betaflight 4.5.0's source (*published*)

Each was read in Betaflight 4.5.0's source and compared with `FlightController`:

| Piece | Betaflight 4.5.0 | The model |
|---|---|---|
| ACTUAL rates | `rc.c applyActualRates`: centre·f + max(0, srate − centre)·\|f\|·(f⁵·expo + f·(1 − expo)) | the same |
| Deadband | `updateRcCommands`: \|rcData − 1500\| − deadband, over 500 − deadband | the same (4 / 5 µs) |
| Throttle | `updateRcCommands`: rcData constrained to `min_check`…2000, ×1000 / (2000 − `min_check`), then `rcLookupThrottle` on `initRcProcessing`'s 12-point integer table | the same table; the lookup interpolated, not truncated (0.6 µs at most: a documented departure) |
| OSD throttle | `core.c calculateThrottlePercent`: (rcData − `min_check`)·100 / (2000 − `min_check`), 0–100 | `FlightOsd.ThrottlePercent`, the same |
| Mixer | `mixer.c applyMixerAdjustment`: airmode off below 50 % throttle scales the mix by 0.5 + throttle | the same |
| `throttle_limit` | `applyThrottleLimit`: a no-op at its default (type OFF, 100 %) | not modelled; none of the pilot's configs sets it |
| DShot range | `dshot.c`: low = 48 + idle·1999, high = 2047 − 1999·(1 − `motor_output_limit`) | the same |
| `min_throttle` 1070 | `motor.c`: analog protocols only | unused for DShot300, so it changes nothing |

**The throttle tables** (*derived*, by hand in C's integer arithmetic). For i = 0…10, with tmp = 10·i − mid, and y = mid below the mid point or 100 − mid above it: 10·mid + tmp·(100 − expo + expo·tmp² / y²) / 10, truncated. The 50 / 10 and 100 / 100 tables the suite already pins come out of the same formula.

| Curve | Table, µs at 0, 10 … 100 % of the throttle after `min_check` |
|---|---|
| 12 / 12 (the pilot's file) | 1000 1103 1190 1278 1369 1462 1556 1659 1766 1876 2000 |
| 12 / 62 (FpvPrep's 4UMA) | 1000 1113 1150 1192 1243 1306 1388 1491 1630 1790 2000 |
| 100 / 48 (the player default, D-150) | 1000 1190 1344 1475 1586 1680 1764 1832 1894 1948 2000 |

**FpvPrep's 4UMA lift-off** (*pilot*: its "liftoff: 26" at the OSD's 42 on 12 / 62). OSD 42 is rcData 1050 + 0.42·950 = 1449 µs. That is a throttle of (1449 − 1050)·1000 / 950 = 420, which the table turns into 1243 + 0.2·(1306 − 1243) = 1255.6 µs, a command of **25.6 %**. This matches FpvPrep's record.

**The ACTUAL rates by hand.** Take roll at stick 0.5: f = (250 − 4) / 496 = 0.496, so 50·0.496 + 170·0.496·(0.496⁵·0.45 + 0.496·0.55) = 48.9 °/s. Yaw at 0.5: f = 245 / 495 = 0.495, so 80·0.495 + 160·0.495·(0.495⁵·0.2 + 0.495·0.8) = 71.4 °/s.

**Pinned by:**
- `FlightControllerTests.ThePilotsCurvesAreBetaflightsTables`: the three tables, and 25.6 % at the OSD's 42 on 12 / 62.
- `ThePilotsRatesAreBetaflightsActual`: the pilot's rates against the formula at eight sticks, 220 / 240 °/s at full stick, both deadbands, and the centre sensitivity over the deadband's divider.

**Stick calibration.** The TX12 calibration (*pilot*) spans raw 0–2047 with deadband 0; the game maps it linearly onto 1000–2000 µs. Betaflight's CRSF input maps the TX12's full travel onto about 988–2012 µs (*published*, `crsf.c`). At the lift-off's stick (0.555), that is 1556 against 1555 µs: **+0.1 of an OSD point** (*derived*). It is no cause.

## 3. The lift-off

### 3a. Calm and dry: what the physics needs (*measured*)

Setup: the session's drone (drone.json at each cargo), legs on, Calm, the floor, a full 6S pack. The hover is held 100 m up by the closed-loop pilot. The lift-off comes on a slow ramp, the stick raised 0.5 % a second.
- *Mixer* is the throttle command after the curve, the same as FpvPrep's "power".
- *Duty* is the ESCs' mean duty, 5.5 % idle plus 94.5 % of the mixer.
- *T/W* is drone.json's derived 14.17 kgf at full duty over the all-up mass.

One flight on a straight curve serves every curve: its mixer throttle is read back through each curve as a stick and an OSD number. The 1.7 kg drone flown on the pilot's own 12 / 12 confirms it: lift-off at stick 55.5 %, OSD 53, mixer 49.2 %.

| Cargo | All up, kg | T/W | Hover: mixer / duty / rpm / pack V | Lift-off: mixer / duty | 12 / 12: lift-off OSD, hover OSD | 12 / 62: lift-off OSD, hover OSD | 100 / 48: lift-off OSD, hover OSD |
|---|---|---|---|---|---|---|---|
| 0 kg | 3.958 | 3.58 | 39.1 / 42.5 / 7924 / 24.74 | 39.0 / 42.3 | 42, 42 | 60, 60 | 23, 23 |
| 1 kg | 4.958 | 2.86 | 45.5 / 48.5 / 8857 / 24.56 | 45.3 / 48.3 | 48, 49 | 66, 66 | 28, 28 |
| **1.7 kg** | 5.658 | 2.50 | 49.8 / 52.5 / 9453 / 24.42 | **48.8 / 51.7** | **52, 53** | 69, 70 | 31, 32 |
| 2 kg | 5.958 | 2.38 | 51.6 / 54.2 / 9696 / 24.35 | 50.6 / 53.3 | 54, 55 | 71, 71 | 32, 33 |
| 3 kg | 6.958 | 2.04 | 57.4 / 59.7 / 10462 / 24.12 | 56.5 / 58.9 | 60, 61 | 75, 75 | 38, 38 |
| 1.7 kg, the pack at 50 % | 5.658 | 2.50 | 57.4 / 59.8 / 9450 / 21.45 | 56.5 / 58.9 | 60, 61 | 75, 75 | 38, 38 |

**At the 4UMA's lift-off command.** With the throttle held at 25.6 %, the rotors standing on the floor make **2.07 kgf** at a duty of 29.7 %, at every cargo (*measured*). That is 37 % of the 1.7 kg drone's weight. To leave the ground there, the rotors would need **2.7 times** the thrust the model gives at that command (*derived*).

**The model's thrust against duty** (*derived* from the hover rows). Thrust scales as about duty^1.5: ln(5.658 / 14.17) / ln(0.525) = 1.43, and ln(2.07 / 14.17) / ln(0.297) = 1.58. This is not a square law, because at full duty the motors lose voltage to their current.

### 3b. The pilot's spawn: the wet ground holds the legs (*measured*)

The same slow ramp was flown at the hunter-09 spawn on the pilot's 12 / 12, in Calm air. The rain was set without the storm's wind (`RainWithoutStorm`), so the ground's effect is isolated. Three seeds were flown, each drawing its own leg stiffness. The fiber line is flown but never cut (see §7). *Least Fy* is the contacts' least vertical force in the 0.5 s before the lift-off; negative means the ground pulls the legs down. The weight is 55.5 N.

| Rain (the soil) | Lift-off mixer %, seeds 0 / 1 / 2 | OSD on 12 / 12 | Least Fy, N |
|---|---|---|---|
| Sunny (dry) | 49.9 / 50.4 / 49.2 | 53 / 54 / 53 | −0.6 / −0.5 / −0.5 |
| Rain (wet) | 54.2 / 52.9 / 53.4 | 58 / 57 / 57 | −7.1 / −4.9 / −7.0 |
| Severe thunderstorm (saturated) | 56.9 / 54.6 / 54.5 | 61 / 58 / 58 | −11.4 / −8.4 / −10.2 |

This is the leg stiction the pilot described: "legs stick sometimes, more on soft ground, most of the time in rain" (*pilot*, `docs/pilot-questions.md`). Dry, the spawn's lift-off is the floor's.

### 3c. The pilot's own lift-offs (*measured*, `--liftoff-log`)

Every flight started at the spawn in the Severe thunderstorm and Severe wind with 1.7 kg. Each row is the first lift-off off the ground of a flight: armed, touching for 0.5 s, then free for 0.3 s.

| Curve flown | Flights | OSD at lift-off: median (range) | Mixer at lift-off: median (range) | Least Fy, N | Stick rise in the last 0.5 s, % a second | Time at or above the hover's 49 % before leaving, s |
|---|---|---|---|---|---|---|
| 100 / 48 | 13 | 44 (40–55) | 63.1 (59.5–72.3) | −10.6 to −14.1 (one −1.2) | 7–82 | 0.24–1.07 |
| 100 / 4 | 5 | 56 (55–62) | 58.6 (57.2–64.2) | −11.4 to −13.4 | 0–16 | 0.60–1.14 |
| 12 / 62 | 4 | 79.5 (76–85) | 63.3 (58.5–72.5) | −13.1 to −15.3 | 0–63 | 0.36–0.85 |
| **12 / 12** | 12 | **65.5 (62–77)** | 61.9 (57.8–73.8) | −6.9 to −16.0 | 0–49 | 0.28–1.17 |

- **The physics is the same on every curve:** the spawn's first lift-off needs about 62 % mixer. Only the OSD number moves with the curve.
- **Later lift-offs leave near the hover's throttle.** After short touches mid-flight, before the ground has taken hold, the drone leaves at 48–58 % mixer (mostly 48–54) with a hold of at most 2 N.
- **The pilot's near-hovers match the bench.** Airborne at under 2 m/s, under 0.3 m/s climb and under 10° of tilt, 12 / 12 sits at OSD 50–53 with mixer 46–50 %, against the bench's 53 and 49.8 %. On 100 / 48 they sit at OSD 30–32, against the bench's 32.

### 3d. Where "60+" comes from

The OSD numbers below are on the pilot's 12 / 12 and add up to their median of 65.5. One command point near the hover is 1.06 OSD points on this curve (*derived* from the §2 table).

| Share | OSD points | How |
|---|---|---|
| The real 4UMA's recorded lift-off power, 25.6 % | 27.5 | *derived*: 25.6 % on 12 / 12's table |
| **Propulsion: thrust against weight** | **+23.5** | *measured*: the model needs 49.2 % at 1.7 kg, Calm and dry, flown on 12 / 12 (OSD 53) |
| Idle: the model's 5.5 % against the 4UMA configs' 9 % | +2 | *derived*: on 9 % the same 52.0 % duty is (52.0 − 9) / 91 = 47.3 % of command, 1.9 points lower |
| The saturated spawn's hold (8–11 N, slow ramp) | +5 to +8 | *measured*, §3b |
| The pilot's quick stick against that hold, and the storm's gusts | about +6 (range 3 to 18) | *measured*, §3c: the hold lets go over 0.3–1.2 s while the stick keeps rising |
| The curve (12 / 12) | 0 | Near-linear: it shows the power almost as it is. On 12 / 62 the same lift-off reads about 17 points higher, on 100 / 48 about 22 lower. |
| The OSD formula | 0 | Betaflight's own (§2) |
| Stick calibration | +0.1 | §2 |
| The pack | 0 | Every lift-off at 99.9 % charge. A half pack would add 8 points (row 6 of §3a). |

**Verdict: a model gap in propulsion.** The pilot's "20–35" reads as 15–44 % of power, depending on the curve they mean (*derived*):
- 19–32 % on 12 / 12;
- 15–22 % on the 4UMA's 12 / 62;
- 27–44 % on the 100 / 25 their latest 4UMA configs hold.

All of these are below the 49–50 % the model needs for the 1.7 kg drone, Calm and dry. So whatever the curve, the gap is the model's thrust against its weight. It is **not** the rates, the curve, the OSD or the calibration.

The project's own plant check disagrees with the pilot's new account:
- D-066 and fc-profiles §3 say a loaded drone lifts off near 50–65 % of motor power. The model passes it: 49 % at 1.7 kg, 56.5 % at 3 kg.
- The pilot's new words say 15–44 %.

That check came from one FpvPrep record of a loaded heavy quad. The pilot's words beat it (CLAUDE.md), but propulsion is the reference analyst's to settle. One observation for them: the 4UMA configs declare `motor_kv` 660 (*pilot*), while drone.json flies a 3115 at 900 KV on 10 × 4.5 props.

**The wet-ground hold is the pilot's own account and stays.** Its size, 8–13 N on a 55.5 N drone, comes from named parameters of the soil table: adhesion, suction and the shaft's grip. QA may want to check it against a published wet-soil pull-out. It is not why the dry lift-off is at OSD 53.

## 4. The yaw

**The setup** (*measured*): the session's drone at 1.7 kg, 100 m up, Calm, a full pack, the pilot's file, three seeds. The step is from centre to the stick, held for 1.2 s.
- t63 and t90 are measured from the stick's step to 63 % and 90 % of the setpoint.
- *Steady* is the mean rate from 0.5 s to the end of the hold.
- *Peak accel* is the largest 5 ms rise of the rate.
- *Sat* is the share of steps where the axis's PID sum is at its limit.

| Where | Stick | Setpoint °/s | t63 ms | t90 ms | Steady | Peak (overshoot) | Peak accel °/s² | Stop ms | Sat % |
|---|---|---|---|---|---|---|---|---|---|
| hover | 1.0 | 240.0 | 97 | 167 | 248.4 | 300.5 (25 %) | 2419 | 154 | 14.3 |
| hover | 0.5 | 71.4 | 87 | 153 | 74.9 | 88.2 (24 %) | 780 | 145 | 0 |
| cruise 18 m/s | 1.0 | 240.0 | 100 | 174 | 260.0 | 283.8 (18 %) | 2426 | 232 | 14.7 |
| cruise 18 m/s | 0.5 | 71.4 | 89 | 157 | 68.6 | 83.9 (18 %) | 794 | 139 | 0 |

**What limits it.** Each row changes one element from the pilot's file (*measured*, hover):

| Variant | Stick | t63 ms | t90 ms | Overshoot | Peak accel °/s² | Sat % | Motors at full / idle, % of steps |
|---|---|---|---|---|---|---|---|
| as flown: yaw P 45 / I 30 / F 0, `pidsum_limit_yaw` 400 | 1.0 | 97 | 167 | 25 % | 2419 | 14.3 | 0 / 0 |
| | 0.5 | 87 | 153 | 24 % | 780 | 0 | 0 / 0 |
| `pidsum_limit_yaw` 1000 | 1.0 | 93 | 164 | 23 % | 2434 | 0 | 0 / 0 |
| airmode on | 1.0 | 97 | 166 | 25 % | 2425 | 14.1 | 0 / 0 |
| 4UMA's earlier yaw: P 80 / I 60 | 1.0 | 94 | 164 | 16 % | 2663 | 16.6 | 0 / 0 |
| | 0.5 | 47 | 84 | 17 % | 1359 | 0 | 0 / 0 |
| **4UMA's yaw: P 120 / I 80** | 1.0 | 93 | 163 | 12 % | 2684 | 16.6 | 0 / 0 |
| | **0.5** | **33** | **55** | 12 % | 1929 | 0 | 0 / 0 |
| 4UMA's yaw, `pidsum_limit_yaw` 1000 | 1.0 | 74 | 152 | 8 % | 3202 | 5.1 | 1.7 / 5.3 |
| drag torque κ × 1.25 | 1.0 | 96 | 158 | 28 % | 2403 | 12.8 | 0 / 0 |
| | 0.5 | 86 | 146 | 26 % | 785 | 0 | 0 / 0 |

**Reading it:**
- **Small and medium yaw is limited by the tune, not the physics.** Half stick (71 °/s) reaches 90 % in 153 ms on the builder's P 45 / I 30, and in 55 ms on the 4UMA's P 120 / I 80. That is about P's ratio of 2.7 (*derived*, a linear loop well below its limits).
- **Full stick (240 °/s) is limited by the physics.** Every tune reaches 90 % in 152–167 ms. The steady yaw authority at the PID-sum limit is 840–890 °/s² (rate-tracking.md), and the rotors' spin-up reaction adds a short kick of up to 2400–3200 °/s². With the limit raised, the motors reach full and idle.
- **The physics is in the class's range, so it is no cause.** fc-profiles §3's class figure is 500–800 °/s², itself calculated rather than measured. Airmode, the PID-sum limit and a 25 % stronger drag torque each move full stick by at most 9 ms.
- **The pilot's flights** (*measured*, `--rate-log`, their 16 flights on 12 / 12, 11 of them with free flight). In free flight, yaw follows its setpoint with a best lag of 60–96 ms (median 82). Roll and pitch lag 14–52 ms (median 29). The yaw stick stayed under half in 9 of the 11, the region the tune limits.

**Whose tune** (*pilot*, their saved configs):
- The OTU10 and OTU20 configs fly yaw P 45 (Betaflight's default), I 30, F 0, which is exactly the model's builder default (fc-profiles §1).
- The 4UMA configs fly P 80 / I 60 (the earlier ones) and P 120 / I 80 (the latest), with F 0.
- So the game flies an OTU's yaw. The pilot's "super slow" fits a pilot used to the 4UMA, and Calibrate gives them no way to set the yaw tune.

**Verdict: a default gap, not a physics bug.**

**Proposed** (a decision for the orchestrator; D-023 names the builder's PIDs as the defaults):
1. Expose the PID profile (P / I / D / F per axis) in Calibrate (§6). With the pilot's 4UMA yaw (P 120 / I 80), half-stick yaw t90 drops from 153 to 55 ms (expected, *measured* above), overshoot from 24 to 12 %, and the in-flight yaw lag from about 80 to about 30 ms (*derived*: t63 33 / 87 × 80). Full stick stays at about 163 ms.
2. Or default the yaw to the 4UMA's P 120 / I 80. That moves every golden that flies the player default and needs a decision superseding D-023's yaw.

## 5. Roll and pitch (*measured*, the same setup)

| Where | Axis | Stick | Setpoint °/s | t63 ms | t90 ms | Steady | Peak (overshoot) | Peak accel °/s² |
|---|---|---|---|---|---|---|---|---|
| hover | roll | 1.0 | 220.0 | 43 | 54 | 219.2 | 286.9 (30 %) | 5709 |
| hover | roll | 0.5 | 48.9 | 37 | 47 | 47.4 | 67.4 (38 %) | 1460 |
| hover | pitch | 1.0 | 220.0 | 48 | 62 | 219.4 | 273.4 (24 %) | 4756 |
| hover | pitch | 0.5 | 48.9 | 42 | 54 | 47.0 | 63.9 (31 %) | 1175 |
| cruise 18 m/s | roll | 1.0 | 220.0 | 44 | 55 | 220.0 | 285.2 (30 %) | 5609 |
| cruise 18 m/s | pitch | 1.0 | 220.0 | 48 | 61 | 218.9 | 275.0 (25 %) | 4867 |

Both axes reach their setpoints without saturating. The 24–38 % overshoot on a step comes with feedforward 80 (the player default, the OTU builder's). The latest 4UMA configs fly F 0 and the earlier ones F 43 / 51; that difference was not measured here.

**Verdict: correct as is.**

## 6. "Too primitive": what Calibrate reaches

Calibrate's rates panel edits 11 rows: rc_rate, srate and expo per axis, `thr_mid` and `thr_expo`. The file can carry every other field of `FcSettings`, because the store reads any Betaflight name the model has, but no screen writes them. The pilot's saved configs (*pilot*) set these:

| Setting | 4UMA configs | OTU configs | The model | On the screen |
|---|---|---|---|---|
| rates_type | ACTUAL | ACTUAL | ACTUAL, fixed | no (and needs none) |
| PIDs per axis, F, D-min | roll 58–75 / 20–26 / 58–75 F 0, pitch 67–87 / 24–31 / 66–86 F 0, yaw 120 / 80 / 0 (simplified RP, master 120–130) | builder's: roll 65–78 / 20–24 F 80, yaw 45 / 30 F 0 | yes (FcSettings) | **no** |
| `dshot_idle_value` | 900 | 550 (default) | yes | **no** |
| `dyn_idle_min_rpm` | 10 (1000 rpm) | 0 | **not modelled** | no |
| TPA | breakpoint 1750 | default | yes | **no** |
| feedforward transition / jitter / boost / smoothing | 40 / 12 / 0 / 0 | default | yes | **no** |
| RC smoothing | auto 80; setpoint and FF cutoff fixed at 25 Hz | auto | yes | **no** |
| deadband / yaw_deadband | 4 / 5 | default | yes (player default 4 / 5) | **no** |
| anti-gravity | 20 | default | yes | **no** |
| airmode | off | off | off by default | **no** |
| throttle curve | 12 / 82, 100 / 25 | 50 / 20, 50 / 40 | yes | yes |
| `throttle_limit` | not set | not set | not modelled (a no-op at its default) | no |
| gyro and D-term filters | light (lpf1 off, lpf2 400, one dynamic notch) | default | a lumped filter | no |

**Verdict: a screen gap.** The rates work as Betaflight's, but the screen shows only the rates and the curve. The pilot's quads differ mostly in what it can't reach.

**Proposed** (the game developer's; a separate change):
- A Calibrate page for the PID profile.
- Rows for idle, deadbands, TPA and feedforward.
- Ideally, a paste of the pilot's Betaflight `diff`, which the store would read name by name. It already knows the names.
- `dyn_idle_min_rpm` would be a new model piece for the physics engineer. It matters for prop wash and descents, not for the lift-off.

## 7. Side findings

- **The fiber wears through on the ground during a long near-hover stand.** On the slow ramp at the hunter-09 spawn, dry, seed 0, the line parted by abrasion 9.0 s into the flight, after about 6 s standing at 44–47 % mixer (node 12, tension 1.29 N). The motors stopped (failsafe) and the drone disarmed. The pilot's quick lift-offs never stand that long. It may be physical: the wash drags the line over rough ground. It is a question for the tether model, not this change. §3b flies the line with `TetherWithoutCuts`.
- **`--rate-log` stopped at model-113 logs.** It took every non-step block for an event, and newer logs also hold loose and close blocks. It now reads only event blocks, in its own commit.

## Proposed changes, in order

1. **Propulsion** (reference analyst, then the physics engineer): settle the real lift-off power against the pilot's "20–35". Expected: a lift-off command at 1.7 kg inside 15–44 % instead of 49 %. At that command, that needs 1.2 times (at 44 %) to 4.4 times (at 15 %) the thrust the model gives today, and 2.7 times at the 4UMA's 25.6 % (*derived* from §3a's thrust ∝ duty^1.5, and *measured* at 25.6 %). Supersede D-066's 50–65 % plant check with the pilot's account in the same decision.
2. **Yaw tune** (orchestrator's decision, then the game developer or the physics engineer): expose the PIDs, or default the yaw to P 120 / I 80. Expected numbers are in §4.
3. **Idle** (game developer): a row for `dshot_idle_value`. At 900 the lift-off OSD falls about 2 points.
4. **Calibrate's reach** (game developer): §6's rows, or a Betaflight diff paste.
5. **The wet spawn's hold** (QA): check 8–13 N against a published pull-out.
6. **The line's abrasion while standing** (physics engineer, tether): §7.
