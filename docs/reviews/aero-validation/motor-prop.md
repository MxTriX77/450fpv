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

TBD: the case is not written.

## 8. Verdict

| Item | Proposed resolution | By |
|---|---|---|
| `resistance_ohm` 0.11 Ω and `no_load_current_a` 1.4 A, through the hover's range | **validated** against an independent bench: within 3 % of the T-Motor rows' current from 20 to 80 % | task 1.7 |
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
  - the named prop's mass: `drone.json` flies 16 g (the FPV member's); the APC 10×5E is 20.1 g, which would add about 1.2e-5 kg·m² to the rotor's 6.0e-5. D-TBD says which.
- **`w26-air-and-battery`:** the currents the cell model must carry: 36–64 A in the hover (0.8–3 kg), 197 A at full throttle with 3.5 V of sag on today's pack; and `prop.md`'s Reynolds note for cold air.
- **`w26-contact-step`:** the hover's duty at each cargo, for the liftoff's throttle.
- **A3:** T-Motor's page gives a flight datum of the class (6 kg take-off, 80 km/h cruise, 20 minutes on 30 Ah of 6S, with its 10.5-inch three-blade prop): a whole-vehicle check of the cruise's power.
- **LA-020 and LB-030 (the motor's heat):** the Flash Hobby table's surface temperatures by throttle (35.1–44.0 °C for the FH1050 at 26 °C ambient).
