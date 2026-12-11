# Aero validation: the motor and prop as a system

- **Module:** `motor-prop` (scope item A2) · **Bench:** `flightbench --aero-validation motor-prop` · **Change:** `openspec/changes/w26-aero-validation`
- **Loose ends:** it re-checks `drone.json`'s `resistance_ohm` and `no_load_current_a` (both labelled, neither an inventory row) and the hover line of LA-001; it feeds LA-020, LA-028, LA-038, LA-041 and LB-030.
- **Status:** researched. The case is not written and no simulation code was run. Every number marked "hand" is printed by `tools/flightbench/handcalc/aero_prop.py`; the case replaces it with the core's own.
- **Base:** physics model 112 (`Flight/Propulsion.cs`: the motor, the ESC's duty, the packs' bus; `assets-src/drone/drone.json` `motors`, `packs`).
- **The prop:** `prop.md`. "Corrected" below is its section 7.5: the measured static line of the class's two-blade prop and κ 0.0154 m.

## 1. What is validated

1. **The motor as flown:** a DC motor, d·V = Ke·ω + R·I and Q = Kt·(I − I0), with Kv 900 (Kt = Ke = 0.01061), R 0.11 Ω (the winding, the ESC and the leads) and I0 1.4 A; the supply current is d·I.
2. **The system's numbers the pilot feels:** the hover's throttle and current at each cargo, the thrust-to-weight and the punch margin at 3 kg.

## 2. Sources

| Id | Source | What was read | Label |
|---|---|---|---|
| t-motor-3115 | T-MOTOR, "3115 900KV Unmarked Custom Brushless for Long-Range FPV", its "Test Data" table | 10 rows, 10–100 % throttle: volts, amps, rpm, thrust, shaft power, torque, with a 10.5-inch three-blade prop | measured (a maker's bench; no dwell, no density, no ESC stated) |
| flash-hobby-a3115 | The Flash Hobby Arthur A3115 900 KV's "Test Data" table (a reseller's page) | 18 rows, 50–100 % throttle, three 10 × 5 props: volts, amps, watts, rpm, thrust, surface temperature. No torque | measured (26 °C, 15 s for the temperature; no density, no ESC) |
| fc-profiles | `docs/reference-notes/fc-profiles.md` §2b; the pilot (D-066) | the pilot's saved throttle curve (`thr_mid` 100, `thr_expo` 48); "such drones lift off at 30-45" % | pilot |

**What each can and cannot do:**
- **`resistance_ohm` was derived from the Flash Hobby rows** (the FH1050's, `drone.json`'s note). Those rows cannot validate it. The T-Motor rows can: another maker's motor of the class, another prop, and they carry the shaft's power.
- **The benches' throttle is a label, not a measured duty.** One point of duty moves the resistance the rows imply by 0.01 Ω (hand). So the motor is checked at the row's own speed and load, and the duty it needs is printed beside the label.
- **Neither bench has the class's two-blade prop**, so the system's hover cannot be read off a row. It is the motor's leg and the prop's leg (`prop.md`), each checked alone.

## 3. Data

In `tools/flightbench/data/aero-validation/motor-prop/`: `t-motor-3115-900kv.csv` (10 rows) and `flash-hobby-a3115-900kv.csv` (18 rows), both read from the pages' HTML tables row for row.

## 4. Bench conditions

- **The motor's leg, a T-Motor row at a time.** The load is the row's own: its speed, and its shaft power over that speed as the torque (the power is printed to 1 W, finer than the torque's 0.01 N·m). The model gives the motor's current I = Q/Kt + I0, the duty d = (Ke·ω + R·I)/V at the row's volts, and the supply current d·I. The resistance is the flown 0.11 Ω with no heat rise; no per-flight draws.
- **The heat's share (reported).** The same rows with the motor's own heat model run to a dwell: 15 s (Flash Hobby's) and to steady state. The benches do not state theirs.
- **The system's leg.** A static hover out of ground effect at 1.225 kg/m³, a full pack (25.2 V open circuit, 18 mΩ: today's pack model), the nominal motor, no download on the frame. Take-off masses: 3.958 kg with the coil full, and the cargo. Full throttle is duty 1 in the same state.
- **Units.** Duty is the ESC's; the mixer's throttle is (d − 0.055)/0.945 (the 5.5 % idle); the stick follows by the throttle curve.

## 5. Tolerances

| Check | Tolerance | From |
|---|---|---|
| Supply current, T-Motor rows at 20–80 % throttle | ±5 % | the shaft power's 1 W is 0.1–2.8 % of the row; the dwell is unknown, and below 80 % a winding 40 K warmer is worth under 2 % of the current (I²R under 110 W; hand) |
| The 10 % row | reported | its 2 W of shaft power is printed to 1 W |
| The 90 and 100 % rows | reported, with the winding and magnet temperatures that would close them | the dwell decides them and is not stated |
| The hover and punch table | the case's numbers against this note's, each within 1 % | it guards the arithmetic; it validates nothing |

**Known-wrong:** the winding's own 0.046 Ω as the whole resistance must fail the current check. It reads 11–19 % low from 20 to 80 % throttle, 13 % at the 50 % row (hand).

## 6. Expected result (hand)

### 6.1 The motor against T-Motor's rows

| Throttle | Volts | rpm | Shaft W | Bench A | Model A | The model reads | Model duty |
|---|---|---|---|---|---|---|---|
| 10 % | 22.27 | 1,715 | 2 | 0.24 | 0.24 | −0.3 % | 9.8 % |
| 20 % | 22.25 | 3,428 | 18 | 1.27 | 1.23 | −2.8 % | 20.1 % |
| 30 % | 22.20 | 5,048 | 58 | 3.69 | 3.65 | −1.1 % | 31.1 % |
| 40 % | 22.13 | 6,509 | 125 | 7.91 | 7.84 | −0.9 % | 42.0 % |
| 50 % | 22.02 | 7,815 | 217 | 13.69 | 13.89 | +1.4 % | 52.6 % |
| 60 % | 21.88 | 8,932 | 326 | 21.28 | 21.43 | +0.7 % | 62.6 % |
| 70 % | 21.71 | 9,957 | 457 | 30.46 | 31.01 | +1.8 % | 72.6 % |
| 80 % | 21.52 | 10,778 | 583 | 41.19 | 40.69 | −1.2 % | 81.2 % |
| 90 % | 21.31 | 11,398 | 694 | 52.47 | 49.70 | **−5.3 %** | 88.4 % |
| 100 % | 21.07 | 11,873 | 787 | 64.37 | 57.69 | **−10.4 %** | 94.5 % |

- **From 20 to 80 % throttle the flown motor gives the bench's current within 3 %.** That range holds every hover: the motors draw 17–26 A there, as in the bench's 40–50 % rows.
- **At full throttle the model's motor is too strong.** It reaches the row's speed at 94.5 % duty and draws 10 % less. The Flash Hobby rows say the same: the resistance they imply rises from 0.102–0.106 Ω at 50 % to 0.127–0.135 Ω at 100 % (0.127, 0.129 and 0.135 for the three props, the heavier the prop the more). A hot winding and hot magnets after a held full throttle explain part; the rest is open (section 9).
- **What it does to a punch:** a punch lasts a second or three, a bench's full-throttle row far longer. If a punch saw the benches' full-throttle state (0.125 Ω), full thrust would fall another 4 % (section 6.3).

### 6.2 The hover at each cargo

Static, a full pack, 1.225 kg/m³. "Mixer" is the throttle the mixer holds.

| Cargo | All-up, kg | Today: rpm | duty | mixer | amps | watts | Corrected: rpm | duty | mixer | amps | watts |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 0.8 kg | 4.758 | 8,721 | 47.1 % | 44.0 % | 32.5 | 800 | 8,896 | 48.5 % | 45.5 % | 35.6 | 874 |
| 1 kg | 4.958 | 8,900 | 48.2 % | 45.2 % | 34.6 | 849 | 9,066 | 49.6 % | 46.7 % | 37.8 | 928 |
| 2 kg | 5.958 | 9,741 | 53.9 % | 51.2 % | 45.6 | 1,111 | 9,858 | 55.3 % | 52.7 % | 50.1 | 1,216 |
| 3 kg | 6.958 | 10,509 | 59.4 % | 57.1 % | 57.9 | 1,398 | 10,577 | 60.8 % | 58.6 % | 63.7 | 1,532 |

- **The corrected prop costs 1.4 points of throttle and 9–10 % more current at every cargo.** The current is mostly the torque: κ is 7 % higher than the flown.
- **With the coil half paid out** (3 kg of cargo, 6.613 kg) the corrected hover is 10,337 rpm, 58.9 % and 58.8 A.
- **The pilot's check (D-066: "the check, never a tuning target alone").** On the pilot's saved curve a 30–45 % stick is a 47–63 % command, **50–65 % of duty**. That is PHB-03's "lifts off near 50–65 % motor power". Today's hover is 47.1–59.4 % and the corrected 48.5–60.8 %: with a light cargo both sit at the band's lower edge (49.6 % at 1 kg, corrected), and from 2 kg both are inside it. Which curve the pilot's figure was flown on is their own kit; the saved profile's is taken.

### 6.3 Full throttle, thrust-to-weight and the punch margin

Static, duty 1, a full pack.

| | rpm | A a motor | Bus V | Thrust | T/W at 0.8 / 1 / 2 / 3 kg | Punch margin at 3 kg |
|---|---|---|---|---|---|---|
| Today | 14,843 | 47.8 | 21.76 | 139.4 N (14.21 kgf) | 2.99 / 2.87 / 2.39 / **2.04** | 1.04 g |
| Corrected prop | 14,608 | 49.3 | 21.65 | 131.8 N (13.44 kgf) | 2.83 / 2.71 / 2.26 / **1.93** | 0.93 g |
| Corrected prop, and the benches' 0.125 Ω at full throttle | 14,305 | 47.2 | 21.80 | 126.2 N (12.87 kgf) | 2.70 / 2.60 / 2.16 / **1.85** | 0.85 g |

- **The punch margin** is the thrust left over the weight, in g: the most the drone can accelerate upward from a hover. **At 3 kg it is 0.93 g with the corrected prop against today's 1.04 g: 11 % less.** If a punch sees the benches' full-throttle loss it is 0.85 g, nearly a fifth less.
- With the coil half paid out the 3 kg thrust-to-weight is 2.15 today and 2.03 corrected.
- **The full-throttle speed fits the named prop:** 14,608 rpm against the 10×5E's 15,000 rpm limit. On a bench's stiff 24.6 V the same motor and prop would turn 16,200 rpm (hand); the pack's sag holds the drone under the limit.
- **These are a full pack's.** The margin at a part-used or a cold pack is `w26-air-and-battery`'s to print with its cell model.

### 6.4 The model at the Flash Hobby bench's throttle (reported)

The throttle taken as the duty, the row's volts, a stiff supply. The bench's prop is the FH1050, so the rows differ by the prop: context, not a check.

| Throttle | Bench: rpm | thrust, g | A | Today: rpm | thrust, g | A | Corrected: rpm | thrust, g | A |
|---|---|---|---|---|---|---|---|---|---|
| 50 % | 9,027 | 1,410 | 11.9 | 9,360 | 1,373 | 9.8 | 9,312 | 1,314 | 10.1 |
| 70 % | 11,803 | 2,549 | 28.4 | 12,411 | 2,448 | 23.5 | 12,279 | 2,349 | 24.4 |
| 80 % | 13,011 | 3,108 | 39.5 | 13,809 | 3,054 | 33.1 | 13,648 | 2,916 | 34.4 |
| 100 % | 14,691 | 4,074 | 65.3 | 16,370 | 4,370 | 58.5 | 16,156 | 4,157 | 60.6 |

Up to 80 % the two-blade prop turns 3–6 % faster than the bench's prop for 2–8 % less thrust and 13–18 % less current.

## 7. Result

`w27-pilot-flight` 1.3d (model 120: the three-blade tables, the 23.3 g props with their 8.0e-5 kg·m² rotor, and `resistance_ohm` 0.096 Ω): `dotnet run -c Release --project tools/flightbench -- --aero-validation motor-prop`. **It exits 1: one asserted row, T-Motor's 80 %, fails by 0.17 point.**

- **The motor against T-Motor's rows (the hold-out): 6 of 7 pass,** 1.8–4.7 % under the bench's current from 20 to 70 %. The 80 % row is 5.17 % under (±5 %). The 10, 90 and 100 % rows are reported: the chain's resistance that closes them is 0.113, 0.129 and 0.148 Ω, the 0.046 Ω winding's copper 93, 181 and 286 K over the flown chain's if it alone carried it (the magnets' share is not split out). R is not retuned to pass.
- **The winding against 0.096 Ω:** Hobbywing prints 41 mΩ for its XRotor 3115 and the class's motors 41–46 mΩ; with the throttle as the duty its rows imply 0.081–0.102 Ω of chain, Flash Hobby's 0.102–0.135. The flown 0.096 is the winding plus the ESC's FETs, the leads and warm copper (derived, `drone.json`'s note). **Known-wrong:** the 0.046 Ω winding as the whole chain is 11–19 % under at every asserted row, and fails.
- **The steady law is the core's:** `Propulsion.SubStep` run to rest at duty 0.5 gives the law's duty and current within 1e-6.
- **The hover (the core, static, a full pack):** every cargo's mixer and rpm within 0.02 % of the hand's literals (`prop_tables.py` section 4). At 1.7 kg it is **42.11 %, inside the w27 spec's three-blade band, 42.1–43.8 %, by 0.006 point.** The band was worked out on section 7.2's table before D-161's rebase, which takes 0.25 point off; the 23.3 g props add 0.15. The flown hover, 100 m up in Calm (`fb --liftoff-yaw` 3a, with the heat and the wakes), is 42.3 %. Known-wrong: models 105–119's two-blade plant hovers at 49.6 % and fails.
- **The hover's thrust against Hobbywing's rows** at its own rotor speed (the hold-out, 0–3 kg): within 0.26–1.06 %.
- **Full throttle:** 15.76 kgf at 12,530 rpm, 67.1 A a motor from a bus at 20.4 V, past the ESC's 60 A continuous; T/W 3.95 empty, 2.77 at 1.7 kg, 2.26 at 3 kg; the punch margin at 3 kg 1.26 g.

```
# aero-validation motor-prop: docs/reviews/aero-validation/motor-prop.md
drone.json 0x603FF71F984DDA66, physics model 120; the core's motor: Ke = Kt 0.0106103 V·s/rad, R 0.096 ohm (the winding's 0.046 at 20 °C, copper 0.00393/K), I0 1.40 A; the hover in 1.225 kg/m³
  tools/flightbench/data/aero-validation/motor-prop/t-motor-3115-900kv.csv: 10 rows, 0xDC43AEA8AF8639DE
  tools/flightbench/data/aero-validation/motor-prop/flash-hobby-a3115-900kv.csv: 18 rows, 0x8F2AC21EDD39DF6B
  tools/flightbench/data/aero-validation/prop/hobbywing-xrotor-3115-hq-10x5x3-static.csv: 7 rows, 0x79E8C2028B8EB728

## 1. The DC motor at T-Motor's 3115 900 KV rows (C10.5x5x3), the row's speed and shaft power as the load: supply current
| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |
|---|---|---|---|---|---|---|---|---|---|
| t-motor-3115 | Test Data table | 10 %, 22.27 V, 1715 rpm, 2 W | 0.24000 A | 0.23547 A | -1.89 % | - | - | reported | REPORT |
|  |  | 10 %: closed by R 0.1128 ohm, the winding +93 K over the flown chain's (the magnets' share not split out) |  |  |  |  |  |  |  |
| t-motor-3115 | Test Data table | 20 %, 22.25 V, 3428 rpm, 18 W | 1.270 A | 1.211 A | -4.68 % | ±5.0 % | 0.32 % | hold-out | PASS |
| t-motor-3115 | Test Data table | 20 %, 22.25 V, 3428 rpm, 18 W | 1.270 A | 1.126 A | -11.32 % | ±5.0 % | -6.32 % | known-wrong: the winding's own 0.046 ohm as the whole chain | FAILS (as it must) |
| t-motor-3115 | Test Data table | 30 %, 22.20 V, 5048 rpm, 58 W | 3.690 A | 3.562 A | -3.46 % | ±5.0 % | 1.54 % | hold-out | PASS |
| t-motor-3115 | Test Data table | 30 %, 22.20 V, 5048 rpm, 58 W | 3.690 A | 3.252 A | -11.87 % | ±5.0 % | -6.87 % | known-wrong: the winding's own 0.046 ohm as the whole chain | FAILS (as it must) |
| t-motor-3115 | Test Data table | 40 %, 22.13 V, 6509 rpm, 125 W | 7.910 A | 7.620 A | -3.66 % | ±5.0 % | 1.34 % | hold-out | PASS |
| t-motor-3115 | Test Data table | 40 %, 22.13 V, 6509 rpm, 125 W | 7.910 A | 6.832 A | -13.63 % | ±5.0 % | -8.63 % | known-wrong: the winding's own 0.046 ohm as the whole chain | FAILS (as it must) |
| t-motor-3115 | Test Data table | 50 %, 22.02 V, 7815 rpm, 217 W | 13.690 A | 13.443 A | -1.80 % | ±5.0 % | 3.20 % | hold-out | PASS |
| t-motor-3115 | Test Data table | 50 %, 22.02 V, 7815 rpm, 217 W | 13.690 A | 11.862 A | -13.36 % | ±5.0 % | -8.36 % | known-wrong: the winding's own 0.046 ohm as the whole chain | FAILS (as it must) |
| t-motor-3115 | Test Data table | 60 %, 21.88 V, 8932 rpm, 326 W | 21.280 A | 20.681 A | -2.82 % | ±5.0 % | 2.18 % | hold-out | PASS |
| t-motor-3115 | Test Data table | 60 %, 21.88 V, 8932 rpm, 326 W | 21.280 A | 18.000 A | -15.41 % | ±5.0 % | -10.41 % | known-wrong: the winding's own 0.046 ohm as the whole chain | FAILS (as it must) |
| t-motor-3115 | Test Data table | 70 %, 21.71 V, 9957 rpm, 457 W | 30.460 A | 29.829 A | -2.07 % | ±5.0 % | 2.93 % | hold-out | PASS |
| t-motor-3115 | Test Data table | 70 %, 21.71 V, 9957 rpm, 457 W | 30.460 A | 25.628 A | -15.86 % | ±5.0 % | -10.86 % | known-wrong: the winding's own 0.046 ohm as the whole chain | FAILS (as it must) |
| t-motor-3115 | Test Data table | 80 %, 21.52 V, 10778 rpm, 583 W | 41.190 A | 39.059 A | -5.17 % | ±5.0 % | -0.17 % | hold-out | FAIL |
| t-motor-3115 | Test Data table | 80 %, 21.52 V, 10778 rpm, 583 W | 41.190 A | 33.232 A | -19.32 % | ±5.0 % | -14.32 % | known-wrong: the winding's own 0.046 ohm as the whole chain | FAILS (as it must) |
| t-motor-3115 | Test Data table | 90 %, 21.31 V, 11398 rpm, 694 W | 52.470 A | 47.627 A | -9.23 % | - | - | reported | REPORT |
|  |  | 90 %: closed by R 0.1287 ohm, the winding +181 K over the flown chain's (the magnets' share not split out) |  |  |  |  |  |  |  |
| t-motor-3115 | Test Data table | 100 %, 21.07 V, 11873 rpm, 787 W | 64.370 A | 55.213 A | -14.23 % | - | - | reported | REPORT |
|  |  | 100 %: closed by R 0.1478 ohm, the winding +286 K over the flown chain's (the magnets' share not split out) |  |  |  |  |  |  |  |

## 2. The steady law is the core's: SubStep run to rest at a held duty of 0.5 on a full pack (1e-6)
| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |
|---|---|---|---|---|---|---|---|---|---|
| core | Propulsion.SubStep | duty 0.5: the law's duty at the core's speed and volts | 0.50000  | 0.50000  | 0.00 % | ±0.0001 % | 0.00 % | consistency | PASS |
| core | Propulsion.SubStep | duty 0.5: the law's supply current against the core's | 14.494 A | 14.494 A | 0.00 % | ±0.0001 % | 0.00 % | consistency | PASS |

## 3. Hobbywing's XRotor 3115 rows (HQ10x5x3, 24 V, 25 °C) and Flash Hobby's A3115 rows: the model at the row's throttle and volts, reported
| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |
|---|---|---|---|---|---|---|---|---|---|
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 40 %, 24.0 V: supply current | 7.500 A | 7.736 A | +3.15 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 40 %, 24.0 V: rpm | 6999.0 rpm | 6968.9 rpm | -0.43 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 40 %, 24.0 V: the resistance it implies (the throttle as the duty) | 0.09724 ohm | 0.09600 ohm | -0.0012 ohm | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 50 %, 24.0 V: supply current | 14.200 A | 14.045 A | -1.09 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 50 %, 24.0 V: rpm | 8663.0 rpm | 8373.1 rpm | -3.35 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 50 %, 24.0 V: the resistance it implies (the throttle as the duty) | 0.08361 ohm | 0.09600 ohm | +0.0124 ohm | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 60 %, 24.0 V: supply current | 23.000 A | 22.508 A | -2.14 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 60 %, 24.0 V: rpm | 10072.0 rpm | 9718.8 rpm | -3.51 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 60 %, 24.0 V: the resistance it implies (the throttle as the duty) | 0.08371 ohm | 0.09600 ohm | +0.0123 ohm | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 70 %, 24.0 V: supply current | 34.400 A | 33.910 A | -1.43 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 70 %, 24.0 V: rpm | 11403.0 rpm | 10934.6 rpm | -4.11 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 70 %, 24.0 V: the resistance it implies (the throttle as the duty) | 0.08404 ohm | 0.09600 ohm | +0.0120 ohm | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 80 %, 24.0 V: supply current | 49.900 A | 47.833 A | -4.14 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 80 %, 24.0 V: rpm | 12713.0 rpm | 12114.0 rpm | -4.71 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 80 %, 24.0 V: the resistance it implies (the throttle as the duty) | 0.08135 ohm | 0.09600 ohm | +0.0146 ohm | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 90 %, 24.0 V: supply current | 69.800 A | 64.799 A | -7.16 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 90 %, 24.0 V: rpm | 13779.0 rpm | 13219.3 rpm | -4.06 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 90 %, 24.0 V: the resistance it implies (the throttle as the duty) | 0.08110 ohm | 0.09600 ohm | +0.0149 ohm | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 100 %, 24.0 V: supply current | 80.900 A | 84.715 A | +4.72 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 100 %, 24.0 V: rpm | 14171.0 rpm | 14280.6 rpm | +0.77 % | - | - | reported | REPORT |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | HQ10x5x3 100 %, 24.0 V: the resistance it implies (the throttle as the duty) | 0.10203 ohm | 0.09600 ohm | -0.0060 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 50 %, 25.1 V: supply current | 12.580 A | 15.066 A | +19.76 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 50 %, 25.1 V: rpm | 8941.0 rpm | 8700.5 rpm | -2.69 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 50 %, 25.1 V: the resistance it implies (the throttle as the duty) | 0.10435 ohm | 0.09600 ohm | -0.0084 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 60 %, 25.1 V: supply current | 19.880 A | 24.110 A | +21.28 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 60 %, 25.1 V: rpm | 10378.0 rpm | 10055.2 rpm | -3.11 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 60 %, 25.1 V: the resistance it implies (the throttle as the duty) | 0.10560 ohm | 0.09600 ohm | -0.0096 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 70 %, 25.0 V: supply current | 29.690 A | 36.011 A | +21.29 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 70 %, 25.0 V: rpm | 11647.0 rpm | 11280.0 rpm | -3.15 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 70 %, 25.0 V: the resistance it implies (the throttle as the duty) | 0.10682 ohm | 0.09600 ohm | -0.0108 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 80 %, 24.9 V: supply current | 41.050 A | 50.430 A | +22.85 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 80 %, 24.9 V: rpm | 12825.0 rpm | 12445.5 rpm | -2.96 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 80 %, 24.9 V: the resistance it implies (the throttle as the duty) | 0.10972 ohm | 0.09600 ohm | -0.0137 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 90 %, 24.7 V: supply current | 53.470 A | 67.835 A | +26.87 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 90 %, 24.7 V: rpm | 13713.0 rpm | 13527.3 rpm | -1.35 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 90 %, 24.7 V: the resistance it implies (the throttle as the duty) | 0.11832 ohm | 0.09600 ohm | -0.0223 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 100 %, 24.6 V: supply current | 66.940 A | 87.725 A | +31.05 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 100 %, 24.6 V: rpm | 14391.0 rpm | 14560.6 rpm | +1.18 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 100 %, 24.6 V: the resistance it implies (the throttle as the duty) | 0.12862 ohm | 0.09600 ohm | -0.0326 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 50 %, 25.1 V: supply current | 14.290 A | 15.047 A | +5.30 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 50 %, 25.1 V: rpm | 8678.0 rpm | 8694.8 rpm | +0.19 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 50 %, 25.1 V: the resistance it implies (the throttle as the duty) | 0.10174 ohm | 0.09600 ohm | -0.0057 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 60 %, 25.0 V: supply current | 22.440 A | 24.062 A | +7.23 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 60 %, 25.0 V: rpm | 10006.0 rpm | 10045.9 rpm | +0.40 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 60 %, 25.0 V: the resistance it implies (the throttle as the duty) | 0.10412 ohm | 0.09600 ohm | -0.0081 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 70 %, 24.9 V: supply current | 32.340 A | 35.943 A | +11.14 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 70 %, 24.9 V: rpm | 11162.0 rpm | 11269.5 rpm | +0.96 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 70 %, 24.9 V: the resistance it implies (the throttle as the duty) | 0.10928 ohm | 0.09600 ohm | -0.0133 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 80 %, 24.8 V: supply current | 45.520 A | 50.302 A | +10.51 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 80 %, 24.8 V: rpm | 12134.0 rpm | 12430.6 rpm | +2.44 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 80 %, 24.8 V: the resistance it implies (the throttle as the duty) | 0.11188 ohm | 0.09600 ohm | -0.0159 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 90 %, 24.7 V: supply current | 58.540 A | 67.618 A | +15.51 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 90 %, 24.7 V: rpm | 12825.0 rpm | 13507.5 rpm | +5.32 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 90 %, 24.7 V: the resistance it implies (the throttle as the duty) | 0.12255 ohm | 0.09600 ohm | -0.0265 ohm | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 100 %, 24.6 V: supply current | 72.040 A | 87.461 A | +21.41 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 100 %, 24.6 V: rpm | 13363.0 rpm | 14538.4 rpm | +8.80 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 100 %, 24.6 V: the resistance it implies (the throttle as the duty) | 0.13468 ohm | 0.09600 ohm | -0.0387 ohm | - | - | reported | REPORT |
Hobbywing prints the winding's 41 mohm; the rows' resistance less it is the ESC, the leads and the warm copper. The model flies 0.096 ohm.

## 4. The hover on the core (static, out of ground effect, a full pack, 1.225 kg/m³): mixer % against the hand's literals
| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |
|---|---|---|---|---|---|---|---|---|---|
| hand | prop_tables.py section 4 | 0.0 kg (3.987 kg): mixer % | 32.970 % | 32.968 % | -0.01 % | ±1.0 % | 0.99 % | identity | PASS |
| hand | prop_tables.py section 4 | 0.0 kg (3.987 kg): rpm | 6597.0 rpm | 6596.8 rpm | 0.00 % | ±1.0 % | 1.00 % | identity | PASS |
| hobbywing-xrotor-3115 | its rows' C_T, linear in rpm | 0.0 kg (3.987 kg): the hover's C_T at 6597 rpm (the bench's 7008) | 0.15930  | 0.15860  | -0.44 % | ±4.0 % | 3.56 % | hold-out | PASS |
| hand | prop_tables.py section 4 | 1.0 kg (4.987 kg): mixer % | 38.430 % | 38.431 % | 0.00 % | ±1.0 % | 1.00 % | identity | PASS |
| hand | prop_tables.py section 4 | 1.0 kg (4.987 kg): rpm | 7314.0 rpm | 7314.1 rpm | 0.00 % | ±1.0 % | 1.00 % | identity | PASS |
| hobbywing-xrotor-3115 | its rows' C_T, linear in rpm | 1.0 kg (4.987 kg): the hover's C_T at 7314 rpm (the bench's 7770) | 0.16191  | 0.16138  | -0.33 % | ±4.0 % | 3.67 % | hold-out | PASS |
| hand | prop_tables.py section 4 | 1.7 kg (5.687 kg): mixer % | 42.110 % | 42.106 % | -0.01 % | ±1.0 % | 0.99 % | identity | PASS |
| hand | prop_tables.py section 4 | 1.7 kg (5.687 kg): rpm | 7768.0 rpm | 7768.4 rpm | +0.01 % | ±1.0 % | 0.99 % | identity | PASS |
| hobbywing-xrotor-3115 | its rows' C_T, linear in rpm | 1.7 kg (5.687 kg): the hover's C_T at 7768 rpm (the bench's 8253) | 0.16356  | 0.16313  | -0.26 % | ±4.0 % | 3.74 % | hold-out | PASS |
| w27-propulsion.md 2.1 | the three-blade band (a)-(b) | 1.7 kg (5.687 kg): mixer % inside 42.1-43.8 | 42.950 % | 42.106 % | -0.8445 % | ±0.85 % | 0.0055 % | the spec's scenario | PASS |
| w27-propulsion.md 2.1 | the three-blade band (a)-(b) | 1.7 kg (5.687 kg): mixer % inside 42.1-43.8 | 42.950 % | 49.644 % | +6.6944 % | ±0.85 % | -5.8444 % | known-wrong: models 105-119's two-blade plant (APC 10x4.5MR, 0.11 ohm; the spec's model 117 at 49.6 %) | FAILS (as it must) |
| hand | prop_tables.py section 4 | 2.0 kg (5.987 kg): mixer % | 43.670 % | 43.666 % | -0.01 % | ±1.0 % | 0.99 % | identity | PASS |
| hand | prop_tables.py section 4 | 2.0 kg (5.987 kg): rpm | 7957.0 rpm | 7956.9 rpm | 0.00 % | ±1.0 % | 1.00 % | identity | PASS |
| hobbywing-xrotor-3115 | its rows' C_T, linear in rpm | 2.0 kg (5.987 kg): the hover's C_T at 7957 rpm (the bench's 8453) | 0.16424  | 0.16370  | -0.33 % | ±4.0 % | 3.67 % | hold-out | PASS |
| hand | prop_tables.py section 4 | 3.0 kg (6.987 kg): mixer % | 48.850 % | 48.852 % | +0.01 % | ±1.0 % | 0.99 % | identity | PASS |
| hand | prop_tables.py section 4 | 3.0 kg (6.987 kg): rpm | 8570.0 rpm | 8569.8 rpm | 0.00 % | ±1.0 % | 1.00 % | identity | PASS |
| hobbywing-xrotor-3115 | its rows' C_T, linear in rpm | 3.0 kg (6.987 kg): the hover's C_T at 8570 rpm (the bench's 9104) | 0.16645  | 0.16469  | -1.06 % | ±4.0 % | 2.94 % | hold-out | PASS |
| hand | prop_tables.py section 4 | full throttle: kgf | 15.760 kgf | 15.763 kgf | +0.02 % | ±1.0 % | 0.98 % | identity | PASS |
| hand | prop_tables.py section 4 | full throttle: rpm | 12530.0 rpm | 12529.7 rpm | 0.00 % | ±1.0 % | 1.00 % | identity | PASS |

## 5. The hover and the punch (the core; the stick and the OSD on the player's default 100 / 48 and the pilot's saved 12 / 12)
| Cargo (take-off mass) | Mixer % | Duty % | rpm | Stick % / OSD, 100 / 48 | Stick % / OSD, 12 / 12 | Bus V | Bus A | W | T/W | w27-propulsion.md 2.1, three-blade (a) / (b) | The class's band (heavy-quad-propulsion.md 4.1, P/D: reported) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 0.0 kg (3.987 kg) | 32.97 | 36.65 | 6597 | 23.1 / 19 | 38.9 / 35 | 24.72 | 26.5 | 654 | 3.95 | 32.5 / 33.9 | 36.1 / 34.2 / 35.6 |
| 1.0 kg (4.987 kg) | 38.43 | 41.82 | 7314 | 26.9 / 23 | 44.6 / 41 | 24.53 | 37.1 | 911 | 3.16 | 38.3 / 39.8 | 42.0 / 39.3 / 40.7 |
| 1.7 kg (5.687 kg) | 42.11 | 45.29 | 7768 | 29.6 / 25 | 48.3 / 45 | 24.38 | 45.5 | 1109 | 2.77 | 42.1 / 43.8 | 45.8 / 42.6 / 44.0 |
| 2.0 kg (5.987 kg) | 43.67 | 46.76 | 7957 | 30.7 / 27 | 49.9 / 47 | 24.31 | 49.3 | 1198 | 2.63 | 43.8 / 45.5 | 47.5 / 44.0 / 45.3 |
| 3.0 kg (6.987 kg) | 48.85 | 51.67 | 8570 | 34.7 / 31 | 55.2 / 52 | 24.07 | 62.7 | 1510 | 2.26 | 49.2 / 51.0 | 53.3 / 48.7 / 50.3 |
Full throttle (duty 1, a full pack): 15.76 kgf at 12530 rpm, 67.1 A a motor from the bus at 20.37 V; the punch margin at 3 kg 1.26 g. The 1.7 kg hover: mixer 42.11 %.

aero-validation motor-prop: 27 asserted, 26 pass, 1 fail; 2 known-wrong, 2 fail as they must (on every row of theirs, 8 in all); 60 reported; worst margin -0.17 % at t-motor-3115 80 %, 21.52 V, 10778 rpm, 583 W
```

## 8. Verdict

| Item | Proposed resolution | By |
|---|---|---|
| `resistance_ohm` 0.096 Ω (model 120; 0.11 Ω before) and `no_load_current_a` 1.4 A, through the hover's range | **validated** against an independent bench from 20 to 70 % (within 4.7 %); the 80 % row 5.17 % under, 0.17 point past ±5 % (section 7) | task 1.7, `w27-pilot-flight` 1.3d |
| The motor at 90–100 % throttle | **open**: 5–10 % less current than the bench at the bench's speed; closed by the heat model at a stated dwell, or a finding for `w26-pid-wobble`'s motor and ESC | task 1.7 prints the temperatures; the design is not this change's |
| The hover and punch table | **derived** from the validated motor and the validated prop, printed by the case | task 1.8 |

## 9. What has no data

- **A hover of the class with its current and throttle logged.** The makers' pages read here give none and it was not searched for further. The pilot's 30–45 % stick is the only flight datum in the repository, and it is a band.
- **The benches' dwell and their ESCs.** Without the dwell the 90–100 % rows cannot say how much of the loss a 1–3 s punch sees.
- **The class's two-blade prop on this motor.** The makers' benches read use three-blade props, or do not state the blade count.
- **The download of the rotors' wash on the frame** (LA-028): the inventory's search found no measurement on a small quad, and no hover datum here can stand in for one. It stays a strip sum, outside this module.

## 10. What it feeds

- **`w26-pid-wobble` (the motor and ESC loop):**
  - at the 1 kg hover the thrust per unit of duty is 45.1 N a motor today and 45.5 N with the corrected prop; the motor's time constant on the flown rotor inertia is 43.0 ms and 41.2 ms (hand);
  - the motor's top end reads 5–10 % strong against both benches (section 6.1);
  - the named prop's mass: since model 120 (D-174) `drone.json` flies the HQ MacroQuad 10 × 5 × 3's 23.3 g, and the rotor 8.0e-5 kg·m² (its inertia by m·D² plus the bell's); models 105–119 flew 16 g and 6.0e-5. The motor's time constant at the 1.7 kg hover is about 43 ms (`drone.json`'s note).
- **`w26-air-and-battery`:** the currents the cell model must carry: 36–64 A in the hover (0.8–3 kg), 197 A at full throttle with 3.5 V of sag on today's pack; and `prop.md`'s Reynolds note for cold air.
- **`w26-contact-step`:** the hover's duty at each cargo, for the liftoff's throttle.
- **A3:** T-Motor's page gives a flight datum of the class (6 kg take-off, 80 km/h cruise, 20 minutes on 30 Ah of 6S, with its 10.5-inch three-blade prop): a whole-vehicle check of the cruise's power.
- **LA-020 and LB-030 (the motor's heat):** the Flash Hobby table's surface temperatures by throttle (35.1–44.0 °C for the FH1050 at 26 °C ambient).
