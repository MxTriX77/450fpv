# Aero validation: the three-blade prop

- **Module:** `prop` (scope item A1), on D-174's three-blade prop · **Bench:** `flightbench --aero-validation prop` · **Change:** `openspec/changes/w27-pilot-flight` task 1.3b, by `w26-aero-validation`'s rules (design 6.1, task 1.3)
- **Loose ends:** LA-001, LA-002; it feeds 1.3d (the plant built) and `w26-aero-validation` 1.5 (the blade sheet).
- **Status:** researched and digitised. No simulation code was run or changed. Every number marked "hand" is printed by `tools/flightbench/handcalc/aero_prop3.py` from the rows of the data files.
- **Base:** physics model 116 (`assets-src/drone/drone.json` `props`: two blades, 16 g, k_T 1.40e-5, κ 0.0144 m). `prop.md` is the two-blade note; this one replaces its sections 2 and 7 for the prop D-174 names, and keeps its format, its coefficients and its rules.

## 1. What is validated

1. **The thrust and torque tables** of a measured three-blade 10 × 5: k_T and κ at 9,000 rpm, the two static ratios against rpm and the two inflow ratios against advance ratio.
2. **The blade sheet with three blades** (`props.blade`): the blade count, flapping, damage and strikes. No geometry of the prop was found (section 12), so the consistency test of `prop.md` 8 has nothing to hold the sheet to yet.

## 2. Which prop is flown

| Fact | Value | Label |
|---|---|---|
| The drone's props | three blades, 10-inch class, 10 × 5 (D-174, D-171) | pilot |
| The motor and pack | 3115, 900 KV, 6S; R 0.096 Ω in the pick (w27-propulsion) | published (D-066), derived |
| The rotor's speed in the hover, 0–3 kg of cargo, and at full throttle | 6,640–8,590 rpm; 12,570 rpm (hand, section 7.6) | derived |

**The candidates, ranked by how complete they are.** The brief asks for static thrust and torque by rpm to about 12,000 rpm, the air, advancing runs, geometry and mass.

| Rank | Prop and bench | Thrust and torque by rpm | Air | Advancing runs | Geometry | Mass | Verdict |
|---|---|---|---|---|---|---|---|
| 1 | **HQProp MacroQuad 10×5×3 (HQ1050-3) on T-MOTOR's Velox V3115 bench** (t-motor-v3115) | **both**, 30 rows on three motors (400 KV at 48 V, 640 KV at 32 V, 900 KV at 24 V), 1,901–14,013 rpm | not stated | none | none | 23.3 g, hub 18 × 9.1 mm (a listing) | **picked** |
| 2 | The same prop on Hobbywing's XRotor 3115 900 KV sheet | thrust and rpm; torque not known until read | stated by the maker's sheets as 25 °C at sea level (read through a search index, to confirm) | none | none | (as above) | **the hold-out**, behind a download (section 3) |
| 3 | HQ1050 and GF1050 on Flash Hobby's A3115 bench (flash-hobby-a3115, in the repository) | thrust and rpm, 50–100 % only; no torque | 26 °C, no pressure | none | none | GF1050 16.8 g (`prop.md` 2) | reported only: no density, no torque, the blade count not on the page |
| 4 | HQProp 10×4.5×3 (HQ1045-3) on the V3115 1050 KV | both, 20 rows | not stated | none | none | not read | not the class's pitch; not digitised |
| 5 | T-MOTOR T10.5×5-3 / C10.5×5×3 (`motor-prop/t-motor-3115-900kv.csv`) | both | not stated | none | none | not read | a 10.5-inch: another prop |
| 6 | UIUC volume 2's research props, DA4022 9×6.75, DA4052 9×6.75 and NR640 9-inch at 15°, each with 2 and with 3 blades (uiuc-v2) | coefficients, static to 5,460–6,457 rpm | each run's own, reduced | **yes**, to zero thrust | the 2-blade design's | not given | not the class (9-inch, 3D printed); **used for the blade count's effect** |

**Not found anywhere searched:** a three-blade 10 × 5 measured with its air density, or with advancing runs, or with its geometry. Searched: UIUC volumes 1–4; the Tyto Robotics database (user uploads, no air data); miniquadtestbench (5–7-inch props only); IEEE DataPort (a two-blade 10 × 4.5, behind a paywall); NASA Ames's multicopter tests; APC (no three-blade 10 × 5; its files are computed); the motor makers' tables read (T-MOTOR through LIGPOWER, Hobbywing, Flash Hobby); searches in English and Ukrainian. An E3S Web of Conferences paper (2025) answered 403 and was not read.

**Why the HQProp 10×5×3 on T-MOTOR's bench:**
1. It is the only three-blade 10 × 5 with **torque** by rpm, and its rows cover the model's whole range: 1,901–14,013 rpm against the hover's 6,640–8,590 and full throttle's 12,570 (hand).
2. **Three motors turned the same prop on one bench.** Their C_T agree within ±0.3–2.1 % at each throttle step and their κ within ±0.3–1.9 % from 40 % up (hand, section 7.2). That is the prop's own number, not one motor's.
3. It is the class's FPV member. Hobbywing names the HQ10×5×3 as the XRotor 3115 900 KV's prop (hobbywing.com, the product page), so a second maker's bench of the same prop exists: the hold-out.

**Its assumptions, each named:**
- **A1, the bench's air:** 1.184 kg/m³, dry air at 25 °C and 101.325 kPa. T-MOTOR states none. Reason: an indoor maker's bench, and the condition Hobbywing states for its own sheets (read through a search index, to confirm). The band 15–35 °C is 1.225–1.145 kg/m³, ±3.4 % on k_T. A bench at altitude would read thinner air still (−6 % at 500 m at the same temperature); none is stated.
- **A2, the prop's version:** the glass-fibre nylon MacroQuad 10X5X3 (MQ10X5X3B-GRN). HQProp also sells a carbon-reinforced 10×5×3; which one T-MOTOR turned is not printed.
- **A3, steady rows:** no dwell is stated. The rows are taken as steady.
- **A4, the thrust is the prop's:** no correction for the stand's blockage is stated.
- **A5, the throttle steps line up:** the rule averages the three motors' rows at each throttle per cent; their rpm differ by up to 2 % from the step's mean, and the mean rpm is the step's.
- **A6, the blade count's effect transfers:** the inflow ratios add UIUC volume 2's measured difference between three and two blades to the 10×5E's measured two-blade curve (section 7.5).

## 3. Sources

| Id | Source | What was read | How it was measured | Label |
|---|---|---|---|---|
| t-motor-v3115 | T-MOTOR's T-HOBBY Velox V3115 test table, the "Specification" tab as LIGPOWER prints it (`ligpower.com/product/V3115-fpv-motor.html`; its -kv640- and -kv1050- pages print the same table) | the HQ1050-3 block of each motor: throttle, volts, amps, watts, rpm, thrust, torque, g/W; 10 rows a motor | the maker's bench; no air, ESC, dwell or throttle base stated; volts printed to 1 V, torque to 0.01 N·m. T-MOTOR's own shop page answered 404 | measured, conditions incomplete |
| uiuc-v2 | UIUC Propeller Data Site, volume 2, compiled by R. W. Deters; its references: Deters, Ananda and Selig, AIAA Paper 2014-2151, and Deters' dissertation (UIUC, 2014) | the six static files and the twelve advancing runs (the two at each prop's highest speed, which reach zero thrust) of the three props with 2 and with 3 blades | C_P from the measured torque and speed, the true diameter (the index); the rig and the density are in the references, not read | measured |
| uiuc-v1 | (in the repository, `prop.md` 3) | the APC 10×5E's static rows and its two runs near 6,710 rpm | `prop.md` 3 | measured |
| flash-hobby-a3115 | (in the repository, `motor-prop/`) | the HQ1050 and GF1050 rows | 26 °C, no pressure; the blade counts not on the page | measured, conditions incomplete |
| hq-listing | readymaderc.com, the MacroQuad 10X5X3 listing | mass 23.3 g, hub 18 × 9.1 mm, 5 mm shaft, model MQ10X5X3B-GRN | a reseller's listing | published |

**Not read: each needs a download the orchestrator approves.**
- **Hobbywing, XRotor 3115 900 KV "Technical Parameters"** (a PDF): `https://www.hobbywing.com/en/uploads/file/20251117/d033a5d81f23ba27cb86ab0c6b29bc31.pdf`, 288,367 bytes. The 1050 KV sheet: `.../127ab936db412e7ed5c1a50d197e2927.pdf`, 246,663 bytes. Hobbywing's download page puts a disclaimer before them ("If you continue to access, browse and use this interface, you have read, understood and agreed to be bound by this statement"), so reading them accepts terms. **This is the hold-out** (section 9).
- **Deters, Ananda and Selig 2014, and Deters' dissertation:** the rig, the density and the uncertainty of uiuc-v2, and how the third blade sits in its hub.

## 4. Data

In `tools/flightbench/data/aero-validation/prop/` (the format: `../README.md`):

| File | Rows | Use |
|---|---|---|
| `t-motor-hq-10x5x3-static.csv` | 30 (3 motors × 10 throttle steps, 1,901–14,013 rpm) | the static tables' source; three cells printed wrong, kept as printed and named in the file's `note` |
| `uiuc-v2-blades-static.csv` | 117 (6 props-and-hubs) | the blade count's effect on static C_T and C_P |
| `uiuc-v2-blades-advance.csv` | 157 in 12 runs | the blade count's effect on the advancing curve |

The T-MOTOR rows were read from the page's HTML table by a text filter and checked against the live page row for row. The UIUC rows were written by a text filter from the served files and diffed against them. `tools/flightbench/tests/test_aero_validation_data.py` holds each file to the format and to its own cross-checks: T-MOTOR's watts are volts × amps and its g/W thrust over watts, except the three named cells; its κ stays within 0.017–0.019 m from 40 % up; UIUC's η is J·C_T/C_P; each blade-count pair is one prop in a 2- and a 3-blade hub.

## 5. Bench conditions

- **Coefficients:** as `prop.md` 5. C_T = T / (ρ n² D⁴), C_P = 2π Q n / (ρ n³ D⁵), D = 0.254 m; k_T = 1.2916e-4 × C_T at 1.225 kg/m³; κ = Q / T.
- **Density:** T-MOTOR's rows are reduced at 1.184 kg/m³ (A1). UIUC's coefficients carry their own. Flash Hobby's rows are reduced at its 26 °C and an assumed 101.325 kPa, and reported only.
- **The rpm axis:** the rule tabulates against the bench's rpm, as design 6.1 does for the 10×5E. Read at the equal Reynolds number (D-161), the reference air's 9,000 rpm is the bench's 9,561, and C_T moves +0.52 % (hand): inside A1's band. 1.3d decides whether the table's axis is rebased.
- **The model's side:** as `prop.md` 5.

## 6. Tolerances

Written before any case runs; they move only by a decision.

| Check | Tolerance | From |
|---|---|---|
| Static C_T against a Hobbywing row, 6,000 rpm and up | ±4 % | the table's assumed air, ±3.4 % (A1); the hold-out's stated air, ±1 %; the rows' rounding under 0.5 % |
| Static C_T against a Hobbywing row below 6,000 rpm | ±6 % | the same, and T-MOTOR's 20–30 % rows: thrust 254–619 g and their motors 1.2–1.5 % apart |
| κ against a Hobbywing row, if the sheet prints torque | ±3 % | free of the air; T-MOTOR's torque to 0.01 N·m is under 2.8 % from 0.18 N·m up |
| The table at its own steps | the interpolation's error, 0.5 % | identity: guards a hand edit, validates nothing |

## 7. Expected result (hand)

### 7.1 The rows reduced

At 1.184 kg/m³, from 20 % up, C_T rises from 0.127–0.130 at about 3,860 rpm to 0.174–0.176 at 13,700–14,000 rpm, +35 %. Most of the rise is below 40 % (0.129 → 0.158), where the thrust is 254–1,106 g. κ is flat at 0.0177–0.0184 m from 40 % up. Below that it reads 0.018–0.022 m, from torques of 0.05–0.12 N·m, so a 0.005 N·m half-step is 4–10 % of the value. The figure of merit is 0.62–0.67 from 40 % up. The 10 % rows, 28–44 g, scatter (C_T 0.056–0.086) and are reported only.

### 7.2 The rule's static table

The build rule, design 6.1's written for this source:
- at each throttle step the three motors' rows are averaged;
- C_T from 20 %, κ from 40 % (0.18 N·m and up);
- linear between the steps, held past the ends.

| Step % | Mean rpm | C_T (half-spread) | κ, m (half-spread) | k_T at 1.225, N/(rad/s)² |
|---|---|---|---|---|
| 20 | 3,857 | 0.1290 (±1.5 %) | held | 1.666e-5 |
| 30 | 5,346 | 0.1473 (±1.2 %) | held | 1.903e-5 |
| 40 | 6,903 | 0.1582 (±0.9 %) | 0.01807 (±1.9 %) | 2.043e-5 |
| 50 | 8,376 | 0.1636 (±1.2 %) | 0.01804 (±1.7 %) | 2.112e-5 |
| 60 | 9,607 | 0.1654 (±2.1 %) | 0.01786 (±0.9 %) | 2.137e-5 |
| 70 | 10,976 | 0.1695 (±1.2 %) | 0.01801 (±0.5 %) | 2.189e-5 |
| 80 | 12,027 | 0.1717 (±0.6 %) | 0.01794 (±0.7 %) | 2.218e-5 |
| 90 | 13,094 | 0.1734 (±0.7 %) | 0.01802 (±0.8 %) | 2.239e-5 |
| 100 | 13,865 | 0.1749 (±0.3 %) | 0.01811 (±0.3 %) | 2.259e-5 |

Label: measured (the rows), derived (the means), assumed (A1's air; the holds past the ends: under 3,857 rpm a rotor makes under 2.8 N).

### 7.3 At 9,000 rpm

| Quantity | Model 116 | The 10×5E (D-158) | **This rule** | Label |
|---|---|---|---|---|
| C_T at the bench's air | | 0.1043 | **0.1645** | derived |
| k_T at 1.225 kg/m³ | 1.400e-5 | 1.347e-5 | **2.125e-5** (×1.577 over the 10×5E) | derived on A1 |
| κ | 0.0144 m | 0.0154 m | **0.01795 m** (×1.165) | measured, the steps' mean |
| `pitch_m` | | 0.127 | 0.127 (the 10 × 5's name) | published |

- **A1's band** moves k_T by −3.4 % at 15 °C and +3.4 % at 35 °C: 2.054e-5 to 2.196e-5. κ does not move with the air.
- w27-propulsion's 3-blade (a), 2.07e-5, is the 900 KV's 50 % row taken as thrust over ω² with no density scaling. Reproduced here: 2.067e-5.

### 7.4 The other bench of the same prop

Reported, never asserted: no torque, no pressure, and no blade count on the page. Against the rule's C_T at each row's rpm (hand):
- **Flash Hobby's HQ1050** (8,678–13,363 rpm) reads 5.6–7.6 % lower.
- **Its GF1050** reads 16.5–18.3 % lower. That is another prop (the Gemfan 1050), so it says nothing about the rule.

The HQ1050's gap is about twice A1's band. It may be the air, the version of the prop (A2) or the bench. The Hobbywing sheet, with its air stated, is what decides it.

### 7.5 The blade count: the inflow ratios

No three-blade 10-inch has a measured advancing run. UIUC volume 2 measured the same blade in a 2- and a 3-blade hub, three times. At the runs' speed (hand):

| Prop | rpm | Static C_T, 3 over 2 blades | Static C_P, 3 over 2 | κ, 3 over 2 | Zero-thrust J, 2 → 3 |
|---|---|---|---|---|---|
| DA4022 9×6.75 | 5,049 | ×1.350 | ×1.465 | ×1.085 | 0.806 → 0.784 |
| DA4052 9×6.75 | 5,050 | ×1.282 | ×1.354 | ×1.056 | 0.764 → 0.740 (the 2-blade's crossing is extrapolated 0.007 past its last row) |
| NR640 9-inch 15° | 6,036 | ×1.235 | ×1.291 | ×1.045 | 0.674 → 0.633 |

Thrust over static thrust, 3 blades minus 2: the three props' mean (and range).

| J | 0.2 | 0.3 | 0.4 | 0.5 | 0.6 | zero thrust |
|---|---|---|---|---|---|---|
| thrust | −0.012 (−0.018 to −0.006) | −0.020 (−0.025 to −0.016) | −0.027 (−0.045 to −0.017) | −0.043 (−0.085 to −0.018) | −0.056 (−0.105 to −0.028) | −0.030 (−0.041 to −0.023) |
| torque | −0.025 (−0.038 to −0.008) | −0.038 (−0.047 to −0.019) | −0.055 (−0.079 to −0.029) | −0.078 (−0.134 to −0.042) | −0.088 (−0.148 to −0.050) | |

**The proposal for 1.3d** (derived; A6 assumed): the 10×5E's measured ratios near 6,710 rpm plus the mean difference.

| J | 0.2 | 0.3 | 0.4 | 0.5 | 0.6 | zero thrust |
|---|---|---|---|---|---|---|
| thrust, the 10×5E (measured) | 0.882 | 0.754 | 0.523 | 0.329 | 0.149 | 0.678 |
| thrust, three blades (proposed) | 0.870 | 0.733 | 0.496 | 0.285 | 0.093 | 0.648 |
| torque, the 10×5E (measured) | 1.059 | 1.045 | 0.859 | 0.650 | 0.434 | |
| torque, three blades (proposed) | 1.034 | 1.007 | 0.805 | 0.571 | 0.347 | |

With three blades the measured curve falls a little sooner, and zero thrust comes about 0.03 of J earlier. The props' spread grows with J, and NR640 moves most.

### 7.6 The hover, full throttle and the lift-off

Static, out of ground effect, a full pack, 1.225 kg/m³, the pick's 0.096 Ω and D-069's packs (`w27_propulsion.Plant`). The three-blade props add 29.2 g (23.3 g against 16 g a prop): dry 3.987 kg.

| Cargo | All-up kg | **Mixer %** | Duty % | rpm | Motor A | Bus A | Watts | Mixer % at 16 g props | w27 §2.1: 10×5E / 3-blade (a) / (b) |
|---|---|---|---|---|---|---|---|---|---|
| 0 kg | 3.987 | **33.2** | 36.9 | 6,643 | 18.1 | 26.6 | 658 | 33.0 | 39.4 / 32.5 / 33.9 |
| 1 kg | 4.987 | **38.6** | 42.0 | 7,350 | 22.2 | 37.3 | 915 | 38.5 | 45.5 / 38.3 / 39.8 |
| 1.7 kg | 5.687 | **42.3** | 45.5 | 7,808 | 25.1 | 45.7 | 1,114 | 42.2 | 49.6 / 42.1 / 43.8 |
| 2 kg | 5.987 | **43.9** | 47.0 | 7,994 | 26.4 | 49.5 | 1,204 | 43.7 | 51.3 / 43.8 / 45.5 |
| 3 kg | 6.987 | **49.0** | 51.8 | 8,591 | 30.5 | 63.2 | 1,520 | 48.9 | 56.9 / 49.2 / 51.0 |

- **Against §2.1:** at §2.1's own 16 g props the rule lands within 0.5 point of its column (a) at every cargo; with the 23.3 g props it is 0.7 point over at 0 kg and 0.2 under at 3 kg. It is 0.7–2.0 points under (b). The same prop on the same bench reaches the same place two ways. (a) took the 900 KV's 50 % row flat, with no air. At the 1.7 kg hover's 7,808 rpm the rule's k_T is 2.086e-5, 0.9 % over (a)'s: the air adds 3.5 %, and the three motors' mean and the lower speed take 2.5 % off. Its κ there, 0.01805 m, is 1.4 % over (a)'s 0.0178.
- **The air (A1):** at 1.7 kg the hover is 42.9 % at a 15 °C bench and 41.7 % at 35 °C.
- **The class's band at 1.7 kg, 42.6–45.8 % (heavy-quad-propulsion.md §4.1): not a check.** Its low end, 42.6, and its 44.0 are these very V3115 rows. Its 45.8 is the C10.5×5×3, another prop. By D-159 it is never asserted on this table.
- **Full throttle** (hand): 15.75 kgf static at 12,571 rpm, inside the measured rows (to 14,013), at 66.9 A a motor. T/W is 3.95 empty, 2.77 at 1.7 kg and 2.25 at 3 kg. The two-blade pick makes 14.03 kgf at 14,912 rpm.
- **The lift-off** (hand; w27-propulsion's ground share, its section 7). Mixer %, then stick % / OSD on the player default, 100/48:

| Cargo | Dry | Wet, 8 N hold | Wet, 16 N hold |
|---|---|---|---|
| 0 kg | 33.0; 23.1 / 19 | 37.4; 26.2 / 22 | 41.7; 29.3 / 25 |
| 1.7 kg | 41.6; **29.2 / 25** | 45.7; 32.2 / 28 | 49.8; 35.5 / 32 |
| 3 kg | 48.3; 34.2 / 30 | 52.4; 37.7 / 34 | 56.5; 41.2 / 38 |

  D-174 expected about OSD 25 at 1.7 kg, dry, on that curve, and this is it. The other curves and the 1 kg and 2 kg rows are printed by the script.

### 7.7 What 1.3d builds from this (the rule)

| Part | From | Label |
|---|---|---|
| Static C_T, 3,857–13,865 rpm | section 7.2's steps, linear between | measured rows; derived means; A1 |
| Static C_T below 3,857 and above 13,865 rpm | the end steps' values, held | assumed |
| κ, 6,903–13,865 rpm; held below and above | section 7.2 | measured; held: assumed |
| k_T, κ, `reference_rpm` | the table at 9,000 rpm: 2.125e-5, 0.01795 m | derived |
| The inflow ratios | section 7.5's proposal | derived (the difference) on measured (the 10×5E); A6 assumed |
| `pitch_m` | 0.127 | published |
| `blades`; the prop's mass | 3; 0.0233 kg | pilot (D-174); published (hq-listing), A2 |

## 8. One prop, one truth: the consistency test

There is nothing to hold the sheet to: neither HQProp nor anyone else publishes the blade's chord and pitch by station. Before the sheet can be checked, 1.3d or `w26-aero-validation` 1.5 has to choose one of these and label it:
- the 10×5E's measured geometry with three blades (assumed: another blade);
- a scan of the prop (a purchase, the pilot's or the orchestrator's call);
- the sheet fitted to these tables (a fit, which validates nothing).

**What `w27-pilot-flight` 1.3d's second part flies (model 125):** the third, on the drawn blade. The chord is letter T's planform (measured, ±20 %), the angle the prop's 5-inch helix (published), and α_L0 −7.37° and c_d0 0.066 are fitted to section 7.3's static thrust and torque at 9,000 rpm (`tools/flightbench/handcalc/blade_sheet3.py`). It validates nothing, and it fails section 9's inflow shape:

| J | Table | Elements, uniform inflow (flown) | Elements, annular inflow with a tip loss |
|---|---|---|---|
| 0.087 | 0.961 | 0.918 | 0.922 |
| 0.195 | 0.875 | 0.802 | 0.811 |
| 0.258 | 0.803 | 0.727 | 0.739 |

The static thrust needs a mean lift coefficient of 1.20 on this chord, so the blade is near its stall at rest and the measured curve starts flat. A linear lift slope cannot follow that. `EdgewiseThrustTests.TheBladeElementsAxialRatioIsThePropsPublishedTable` (±0.03) stays red until `w26-aero-validation` 1.5 gives the sections their polars.

## 9. What the case asserts

| Check | Rows | Passes when | Role |
|---|---|---|---|
| The tables are their source | section 7.2's steps | within 0.5 % | identity; validates nothing |
| Static thrust | **Hobbywing's HQ10×5×3 rows** (to read: section 3) | ±4 % at 6,000 rpm and up, ±6 % below | **the hold-out**: another maker's bench, its air stated |
| Torque per thrust | Hobbywing's rows, if the sheet prints torque | ±3 % | hold-out; **if it does not, κ has no hold-out** and is not called validated |
| The inflow ratios | none: no three-blade 10-inch run exists | | **no hold-out**: not validated; the props' range in section 7.5 is printed with it |
| **Known-wrong:** the flown two-blade 10×5E table (D-158) and model 116's | the same static and torque rows | it **fails**: k_T −37 % and κ −14 % at 9,000 rpm (hand); model 116's −34 % and −20 % | proves the checks can fail |
| Reported, not asserted | T-MOTOR's own rows (no air); Flash Hobby's HQ1050 and GF1050 (no air, no torque, no blade count); the class's band (built from these rows) | printed with their differences | context |

**Why T-MOTOR's rows are not split into build and hold-out.** By D-159 a row without its air density is never asserted on. Keeping the 640 KV block out of the build would check only that the motor does not matter. The block already shows that: ±0.3–2.1 %.

## 10. Result

`w27-pilot-flight` 1.3d (model 121): `dotnet run -c Release --project tools/flightbench -- --aero-validation prop` on the tables `tools/flightbench/handcalc/prop_tables.py` built into `drone.json`. **It exits 1: the hold-out fails at its two top rows.**

- **The tables are the rule's (identity):** every step within 0.01 % of section 7.2, C_T and κ. They are on the D-161 axis: each bench rpm is rebased to the reference air (× 0.9413 at A1's 25 °C), so k_T at 9,000 rpm is 2.136e-5 and κ 0.01787 m (section 7.3's 2.125e-5 and 0.01795 were the bench's own axis: +0.53 % and −0.46 %).
- **The hold-out (Hobbywing's rows, their air stated): 5 of 7 pass.** From 40 to 80 % (6,999–12,713 rpm) the model is 0.4–2.7 % under the sheet. At 90 % it is 4.15 % under (±4 %) and at 100 % 5.31 % under: there the rebased 13,339 rpm is past the table's last step (13,051), where the table is held. Both rows lie above the drone's own full throttle (12,530 rpm in the reference air, static, a full pack). The two benches of the same prop part by 4 % at the top: T-MOTOR's C_T flattens from 80 % (0.1717 to 0.1749) while Hobbywing's keeps rising (0.1776 to 0.1847). **Measured against measured;** the table is not tuned to it.
- **κ has no hold-out:** Hobbywing prints no torque. κ is built from measured rows, not validated.
- **The known-wrongs fail on every hold-out row:** models 105–119's flown table (the APC 10×4.5MR computed, two blades) is 32–40 % under; the two-blade 10×5E's measured static line (D-158) 38–46 % under.
- **Reported:** Flash Hobby's HQ1050 rows 5.8–8.2 % under the model and its GF1050 rows 20–22 % under (no air, torque or blade count printed: the GF1050 is not the same prop). The inflow ratios against the two-blade 10×5E: 0.006 under at J 0.1, 0.027 at 0.4, 0.056 at 0.6, inside the props' range section 7.5 prints; zero thrust at J 0.648 against the 10×5E's 0.678.

```
# aero-validation prop: docs/reviews/aero-validation/prop3.md
drone.json 0xB5E88E6A6BBC559C, physics model 121; the model's air 1.225 kg/m³ at 15 °C; T-MOTOR's bench assumed and Hobbywing's stated 1.1839 kg/m³ (25 °C, 101.325 kPa); Flash Hobby's 1.1800 (26 °C stated); D-161: a bench rpm in 25 °C air is the reference air's x 0.9413
  tools/flightbench/data/aero-validation/prop/t-motor-hq-10x5x3-static.csv: 30 rows, 0x909B27BDD7E62E5C
  tools/flightbench/data/aero-validation/prop/hobbywing-xrotor-3115-hq-10x5x3-static.csv: 7 rows, 0x79E8C2028B8EB728
  tools/flightbench/data/aero-validation/motor-prop/flash-hobby-a3115-900kv.csv: 18 rows, 0x8F2AC21EDD39DF6B
  tools/flightbench/data/aero-validation/prop/uiuc-apce-10x5-static.csv: 16 rows, 0x0862F5AD1E58358E
  tools/flightbench/data/aero-validation/prop/uiuc-apce-10x5-advance.csv: 104 rows, 0xAD3C9059EFA24918

## 1. The tables at the rule's steps (T-MOTOR's V3115 rows of the HQ1050-3, three motors averaged): identity, validates nothing
| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |
|---|---|---|---|---|---|---|---|---|---|
| t-motor-v3115 | mean of the three motors' rows | 20 %, 3857 rpm (reference air 3631): C_T | 0.12899  | 0.12900  | +0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 30 %, 5346 rpm (reference air 5032): C_T | 0.14733  | 0.14734  | 0.00 % | ±0.5 % | 0.50 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 40 %, 6903 rpm (reference air 6498): C_T | 0.15820  | 0.15822  | +0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 40 %, 6903 rpm (reference air 6498): κ | 0.01807 m | 0.01807 m | -0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 50 %, 8376 rpm (reference air 7884): C_T | 0.16356  | 0.16358  | +0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 50 %, 8376 rpm (reference air 7884): κ | 0.01804 m | 0.01804 m | -0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 60 %, 9607 rpm (reference air 9043): C_T | 0.16544  | 0.16545  | +0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 60 %, 9607 rpm (reference air 9043): κ | 0.01786 m | 0.01786 m | 0.00 % | ±0.5 % | 0.50 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 70 %, 10976 rpm (reference air 10331): C_T | 0.16951  | 0.16952  | +0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 70 %, 10976 rpm (reference air 10331): κ | 0.01801 m | 0.01801 m | 0.00 % | ±0.5 % | 0.50 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 80 %, 12027 rpm (reference air 11321): C_T | 0.17174  | 0.17175  | +0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 80 %, 12027 rpm (reference air 11321): κ | 0.01794 m | 0.01794 m | 0.00 % | ±0.5 % | 0.50 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 90 %, 13094 rpm (reference air 12325): C_T | 0.17336  | 0.17337  | +0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 90 %, 13094 rpm (reference air 12325): κ | 0.01802 m | 0.01802 m | 0.00 % | ±0.5 % | 0.50 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 100 %, 13865 rpm (reference air 13051): C_T | 0.17488  | 0.17489  | +0.01 % | ±0.5 % | 0.49 % | identity | PASS |
| t-motor-v3115 | mean of the three motors' rows | 100 %, 13865 rpm (reference air 13051): κ | 0.01811 m | 0.01811 m | 0.00 % | ±0.5 % | 0.50 % | identity | PASS |

## 2. Static thrust against Hobbywing's XRotor 3115 rows of the HQ10x5x3 (25 °C, sea level stated): the hold-out; κ: no torque printed, no hold-out
| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |
|---|---|---|---|---|---|---|---|---|---|
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 40 %, 6999 rpm (reference air 6588): C_T | 0.15927  | 0.15857  | -0.44 % | ±4.0 % | 3.56 % | hold-out | PASS |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 40 %, 6999 rpm (reference air 6588): C_T | 0.15927  | 0.10757  | -32.46 % | ±4.0 % | -28.46 % | known-wrong: model 119's flown table (APC 10x4.5MR, computed, two blades) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 40 %, 6999 rpm (reference air 6588): C_T | 0.15927  | 0.09940  | -37.59 % | ±4.0 % | -33.59 % | known-wrong: the two-blade APC 10x5E's measured static line (UIUC, held past 6,708 rpm) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 50 %, 8663 rpm (reference air 8154): C_T | 0.16496  | 0.16402  | -0.57 % | ±4.0 % | 3.43 % | hold-out | PASS |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 50 %, 8663 rpm (reference air 8154): C_T | 0.16496  | 0.10806  | -34.49 % | ±4.0 % | -30.49 % | known-wrong: model 119's flown table (APC 10x4.5MR, computed, two blades) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 50 %, 8663 rpm (reference air 8154): C_T | 0.16496  | 0.09940  | -39.74 % | ±4.0 % | -35.74 % | known-wrong: the two-blade APC 10x5E's measured static line (UIUC, held past 6,708 rpm) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 60 %, 10072 rpm (reference air 9481): C_T | 0.16970  | 0.16683  | -1.69 % | ±4.0 % | 2.31 % | hold-out | PASS |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 60 %, 10072 rpm (reference air 9481): C_T | 0.16970  | 0.10859  | -36.01 % | ±4.0 % | -32.01 % | known-wrong: model 119's flown table (APC 10x4.5MR, computed, two blades) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 60 %, 10072 rpm (reference air 9481): C_T | 0.16970  | 0.09940  | -41.43 % | ±4.0 % | -37.43 % | known-wrong: the two-blade APC 10x5E's measured static line (UIUC, held past 6,708 rpm) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 70 %, 11403 rpm (reference air 10733): C_T | 0.17367  | 0.17042  | -1.87 % | ±4.0 % | 2.13 % | hold-out | PASS |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 70 %, 11403 rpm (reference air 10733): C_T | 0.17367  | 0.10916  | -37.14 % | ±4.0 % | -33.14 % | known-wrong: model 119's flown table (APC 10x4.5MR, computed, two blades) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 70 %, 11403 rpm (reference air 10733): C_T | 0.17367  | 0.09940  | -42.76 % | ±4.0 % | -38.76 % | known-wrong: the two-blade APC 10x5E's measured static line (UIUC, held past 6,708 rpm) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 80 %, 12713 rpm (reference air 11967): C_T | 0.17758  | 0.17279  | -2.69 % | ±4.0 % | 1.31 % | hold-out | PASS |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 80 %, 12713 rpm (reference air 11967): C_T | 0.17758  | 0.10978  | -38.18 % | ±4.0 % | -34.18 % | known-wrong: model 119's flown table (APC 10x4.5MR, computed, two blades) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 80 %, 12713 rpm (reference air 11967): C_T | 0.17758  | 0.09940  | -44.02 % | ±4.0 % | -40.02 % | known-wrong: the two-blade APC 10x5E's measured static line (UIUC, held past 6,708 rpm) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 90 %, 13779 rpm (reference air 12970): C_T | 0.18229  | 0.17472  | -4.15 % | ±4.0 % | -0.15 % | hold-out | FAIL |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 90 %, 13779 rpm (reference air 12970): C_T | 0.18229  | 0.11038  | -39.45 % | ±4.0 % | -35.45 % | known-wrong: model 119's flown table (APC 10x4.5MR, computed, two blades) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 90 %, 13779 rpm (reference air 12970): C_T | 0.18229  | 0.09940  | -45.47 % | ±4.0 % | -41.47 % | known-wrong: the two-blade APC 10x5E's measured static line (UIUC, held past 6,708 rpm) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 100 %, 14171 rpm (reference air 13339), past the table's last step: C_T | 0.18469  | 0.17489  | -5.31 % | ±4.0 % | -1.31 % | hold-out | FAIL |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 100 %, 14171 rpm (reference air 13339), past the table's last step: C_T | 0.18469  | 0.11060  | -40.11 % | ±4.0 % | -36.11 % | known-wrong: model 119's flown table (APC 10x4.5MR, computed, two blades) | FAILS (as it must) |
| hobbywing-xrotor-3115 | Load Performance table: 24 V (6S LIPO) HQ10x5x3 block | 100 %, 14171 rpm (reference air 13339), past the table's last step: C_T | 0.18469  | 0.09940  | -46.18 % | ±4.0 % | -42.18 % | known-wrong: the two-blade APC 10x5E's measured static line (UIUC, held past 6,708 rpm) | FAILS (as it must) |

## 3. Flash Hobby's HQ1050 and GF1050 rows (26 °C stated; no pressure, torque or blade count): reported
| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |
|---|---|---|---|---|---|---|---|---|---|
| flash-hobby-a3115 | Test Data table | GF1050 50 %, 8941 rpm: C_T | 0.13515  | 0.16436  | +21.61 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 60 %, 10378 rpm: C_T | 0.13695  | 0.16756  | +22.35 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 70 %, 11647 rpm: C_T | 0.13958  | 0.17080  | +22.37 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 80 %, 12825 rpm: C_T | 0.14133  | 0.17285  | +22.30 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 90 %, 13713 rpm: C_T | 0.14373  | 0.17443  | +21.36 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | GF1050 100 %, 14391 rpm: C_T | 0.14595  | 0.17489  | +19.83 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 50 %, 8678 rpm: C_T | 0.15158  | 0.16396  | +8.17 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 60 %, 10006 rpm: C_T | 0.15407  | 0.16646  | +8.04 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 70 %, 11162 rpm: C_T | 0.15762  | 0.16977  | +7.71 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 80 %, 12134 rpm: C_T | 0.16087  | 0.17180  | +6.80 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 90 %, 12825 rpm: C_T | 0.16327  | 0.17285  | +5.86 % | - | - | reported | REPORT |
| flash-hobby-a3115 | Test Data table | HQ1050 100 %, 13363 rpm: C_T | 0.16420  | 0.17375  | +5.81 % | - | - | reported | REPORT |

## 4. The inflow ratios (C_T(J) over static) against the two-blade 10x5E's runs near 6,710 rpm: reported, no hold-out (no three-blade 10-inch run exists; A6 adds UIUC volume 2's mean 3 - 2 blade difference, whose range over its three props is -0.018 to -0.006 at J 0.2, -0.045 to -0.017 at 0.4, -0.105 to -0.028 at 0.6: prop3.md 7.5)
| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |
|---|---|---|---|---|---|---|---|---|---|
| uiuc-v1 | apce_10x5_kt0825_6707, kt0826_6710 | J 0.1: thrust over static | 0.95708  | 0.95113  | -0.0059  | - | - | reported | REPORT |
| uiuc-v1 | apce_10x5_kt0825_6707, kt0826_6710 | J 0.2: thrust over static | 0.88177  | 0.86975  | -0.0120  | - | - | reported | REPORT |
| uiuc-v1 | apce_10x5_kt0825_6707, kt0826_6710 | J 0.3: thrust over static | 0.75352  | 0.73310  | -0.0204  | - | - | reported | REPORT |
| uiuc-v1 | apce_10x5_kt0825_6707, kt0826_6710 | J 0.4: thrust over static | 0.52197  | 0.49475  | -0.0272  | - | - | reported | REPORT |
| uiuc-v1 | apce_10x5_kt0825_6707, kt0826_6710 | J 0.5: thrust over static | 0.32857  | 0.28556  | -0.0430  | - | - | reported | REPORT |
| uiuc-v1 | apce_10x5_kt0825_6707, kt0826_6710 | J 0.6: thrust over static | 0.14926  | 0.09372  | -0.0555  | - | - | reported | REPORT |
| uiuc-v1 | apce_10x5_kt0826_6710 | the zero-thrust J | 0.67767  | 0.64820  | -0.0295  | - | - | reported | REPORT |
κ: Hobbywing prints no torque, so κ has no hold-out and is not called validated (prop3.md 9).

aero-validation prop: 23 asserted, 21 pass, 2 fail; 2 known-wrong, 2 fail as they must (on every row of theirs, 14 in all); 19 reported; worst margin -1.31 % at hobbywing-xrotor-3115 100 %, 14171 rpm (reference air 13339), past the table's last step: C_T
```

## 11. Verdict by loose-end row

| Row | Proposed resolution | By |
|---|---|---|
| LA-001 (the flown table is not the drone's prop) | **built** from a measured three-blade 10 × 5 (model 121). Static C_T **validated to 80 % throttle** by Hobbywing's rows (within 2.7 %); the top two rows, past the flown range, fail by 0.15 and 1.31 points of margin (section 10). κ and the inflow ratios: built, not validated (no data) | 1.3d (done); the top end stays open |
| LA-002 (the blade sheet) | **built, not validated** (model 125): letter T's planform on three blades, fitted to the static point; its axial ratio misses the table by up to 0.077 (section 8) | 1.3d (done); `w26-aero-validation` 1.5 |

## 12. What has no data

- **The bench's air (A1).** Cost: k_T ±3.4 %, about ±0.6 point of hover mixer at 1.7 kg. Closed by Hobbywing's sheet, whose air is stated.
- **Any advancing run of a three-blade 10-inch.** The inflow ratios rest on the 10×5E's runs at 6,710 rpm and UIUC volume 2's blade-count difference at 5,000–6,000 rpm (A6). Cost: across the three props' range the thrust over static thrust spans ±0.005 at J 0.3 and −0.04 to +0.03 at J 0.5, on top of `prop.md` 12's rpm trend.
- **The geometry** (chord, pitch and thickness by station) and the hub's and blades' inertia. 1.3d derives the inertia from the mass and the drawn planform.
- **The prop's version (A2),** the dwell (A3), what the throttle is a share of, and the stand (A4).
- **Torque below 0.18 N·m** (under about 6,900 rpm): κ is held at the 40 % step's 0.01807 m. The rows there read 0.018–0.022 m within their rounding.

## 13. What it feeds

- **1.3d, the plant built:** section 7.7's tables, the blade count, the 23.3 g prop's mass and inertia, R 0.096 Ω. Expected: the hover in section 7.6 (1.7 kg at 42.3 % mixer, the lift-off at OSD 25 on the default curve), every powered golden moved and audited.
- **`w26-aero-validation` 1.5:** the blade sheet with three blades, and section 8's choice.
- **w27-propulsion §2.1:** its 3-blade columns (a) and (b) become this table's single column once 1.3d lands.
