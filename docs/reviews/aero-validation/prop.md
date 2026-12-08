# Aero validation: the prop

- **Module:** `prop` (scope item A1, with the "one prop, one truth" test) · **Bench:** `flightbench --aero-validation prop` · **Change:** `openspec/changes/w26-aero-validation`
- **Loose ends:** LA-001, LA-002, LA-058, LA-059; it feeds LA-003, LA-043, LA-045 and LB-028.
- **Status:** researched. The case is not written and no simulation code was run. Every number marked "hand" is printed by `tools/flightbench/handcalc/aero_prop.py` from the rows of the data files; the case replaces it with the core's own.
- **Base:** physics model 112 (`assets-src/drone/drone.json` `props`, `Flight/RotorFlapping.cs`, `Flight/DamagedRotor.cs`, `Flight/DroneSpec.cs:737–757`).

## 1. What is validated

1. **The thrust and torque tables** (`drone.json` `props`: `k_t_n_per_rad2_s2` 1.40e-5, `kappa_m` 0.0144, the two static ratios against rpm and the two inflow ratios against advance ratio). Today they are APC's computed file for the 10×4.5MR, and `pitch_m` is assumed to be that prop's.
2. **The blade sheet** (`props.blade`, `RotorFlappingSpec`, `DamagedRotorSpec`): a 4.5-inch helix, the chord 18 → 26 → 8 mm, lift slope 5.7, α_L0 −6.3° and c_d0 0.049, the last two fitted to APC's static point. It flies the H-force, the flapping, the edgewise thrust, the interference's weights and the damaged rotor.
3. **That the two describe one prop:** the sheet's blade-element C_T and C_Q against the tables over rpm and advance ratio.

## 2. Which prop is flown

| Fact | Value | Label |
|---|---|---|
| The drone's props | 2 blades, 10.0–10.4 inches, black, a slender scimitar widest near a third of the radius | measured (photo T, `docs/object-sheets/drone.md`) |
| The motor and pack | 3115, 900 KV, 6S | published (D-066) |
| The rotor's speed in the model: the hover at 0.8–3 kg of cargo, and full throttle on a full pack | 8,720–10,510 rpm; 14,840 rpm | derived (hand, `motor-prop.md`) |
| APC's speed limits | Multi-Rotor (MR): 105,000 / diameter in inches, so **10,500 rpm** at 10 inches; Thin Electric (E): 150,000 / diameter, **15,000 rpm**; Slow Flyer (SF): 65,000 / diameter, 6,500 rpm | published (apcprop.com, "RPM Limits") |
| maxon's sheet for the 10×4.5MR | "Max. recommended speed 10500 rpm", 15.0 g | published (maxon-ecx32) |

**The flown table's prop cannot be this drone's.** The 10×4.5MR is rated to 10,500 rpm. The model hovers 3 kg of cargo at that speed and turns the prop 41 % past it at full throttle. A builder who puts a 10-inch prop on a 3115 900 KV motor on 6S takes one made for 15,000 rpm.

**The class.** A 10 × 5, two-blade, glass-fibre nylon prop on a 5 mm shaft, sold for long-range and heavy 10-inch quads:

| Prop | Blades | Mass | Speed limit | Data found |
|---|---|---|---|---|
| HQProp MacroQuad 10×5 (the class's FPV member) | 2 | 16 g; hub Ø15 × 9 mm; 5 mm shaft (a reseller's listing, read through a search index: to re-read) | none published | none: no thrust, torque or geometry |
| **APC Thin Electric 10×5** (the class's measured member) | 2 | 20.1 g (0.71 oz, apcprop.com) | 15,000 rpm | wind tunnel: static, advancing and geometry (uiuc-v1); static rows to 12,900 rpm (scorpion-charts); a second wind tunnel (Ohio State, a figure on the UIUC site: to digitise); APC's computed file |
| APC Multi-Rotor 10×4.5 (flown at model 112) | 2 | 15.0 g | 10,500 rpm | a bench with torque, 2,500–9,900 rpm (maxon-ecx32); APC's computed file |
| APC Slow Flyer 10×4.7 | 2 | not read | 6,500 rpm | wind tunnel (uiuc-v1); the MR's nearest measured kin in planform, not a candidate |
| Gemfan 1045 glass nylon; Gemfan F1051 folding | 2 | 13.4 g; 11.5 g | none published | none |
| HQProp 10×5×3; Gemfan 1050 | 3 | 23.3 g; 16.8 g | none published | the motor maker's bench (flash-hobby-a3115): thrust and speed, no torque |

The HQProp and Gemfan masses and hub sizes are resellers' listings read through a search index's summaries; two of the pages refused a direct read. Task 1.3 reads them again.

**No published measurement of an FPV two-blade 10 × 5 was found:** not in web searches for the maker's own data, not in the resellers' listings, not in the UIUC site's volume 1 (its 9- to 11-inch props) or volume 4, and not in the motor makers' benches read. Those benches use three-blade props: two of the three in Flash Hobby's table by their makers' catalogues, and T-MOTOR's 10.5-inch one by its name. The search was not exhaustive; task 1.3 repeats it.

**Recommended (D-TBD decides):** the sim's prop is the class's measured member, the **APC Thin Electric 10×5**. It is the only two-blade 10-inch prop with a measured static curve, measured advancing curves and a measured geometry, and its speed limit fits the motor. `pitch_m` becomes 0.127 m, published. The 10×4.5MR's bench stays in the data as the check from a second prop and a second bench.

**What stays assumed, and its size:** that the pilot's FPV prop has the 10×5E's coefficients. A wider blade would give more thrust per rpm². One kit question at a gate closes it (which props: the name on the blade and the blade count). Each 10 % of thrust is about 2 points of hover throttle and 0.09 of thrust-to-weight at 3 kg (hand).

## 3. Sources

| Id | Source | What was read | How it was measured | Label |
|---|---|---|---|---|
| uiuc-v1 | UIUC Propeller Data Site, volume 1. Brandt, J. B. and Selig, M. S., "Propeller Performance Data at Low Reynolds Numbers", AIAA Paper 2011-1255 | For the APC 10×5E and the APC 10×4.7SF: the static file, the seven advancing runs and the geometry file each | A 2.8 × 4.0 ft wind tunnel; thrust by a load cell on a flexure-pivoted pendulum, torque by a transducer behind the motor, speed by a photoreflector; density from each run's pressure and temperature (the paper's eq. 2); velocity corrected for the walls, the fairing and the prop's inflow (its section III). The rig's motor tops out at 7,500 rpm (its section II.E) | measured |
| maxon-ecx32 | maxon, "ECX 32 flat UAV" data sheets, the page "Propeller 10x4.5MR", "Propulsion system performance table" | 26 rows from 2,500 to 9,900 rpm: speed, current, torque, thrust, power | The maker's bench: 22.2 V, 20 °C, 475 m above sea level ("Bench test data for reference only"). Speed is printed to 100 rpm | measured |
| scorpion-charts | Scorpion Power System, "Motor Propeller Data" charts of seven SII motors | The APC 10×5-E row of each: volts, amps, watts, rpm, thrust | "Actual measurements taken in a controlled test environment"; no density, no stand | measured, conditions incomplete |
| apc-per3 | APC Propellers, performance files v2022-0915 for the 10×4.5MR, 10×5E and 10×4.7SF | Every static row; the advancing block at 9,000 rpm (MR) and at 4,000–7,000 rpm (E, SF) | **Computed:** vortex theory with airfoil polars. APC's own page: "most useful when utilized on a comparative basis", best "when test data exist to anchor performance" | published (a computation) |
| flash-hobby-a3115 | The Flash Hobby A3115 900 KV's test table (`motor-prop/`) | Thrust and speed of three 10 × 5 props at 50–100 % throttle | The maker's bench at about 25 V and 26 °C; no density; blade counts not stated | measured, conditions incomplete |

**Not read yet, named for the units:**
- **The Ohio State wind tunnel's APC 10×5E** (McCrink, M. H. and Gregory, J. W., AIAA Paper 2015-3296), plotted against UIUC's on the UIUC site (`props/comparisons/OSU_UIUC_PROP_DATA`). It is the hold-out for the advancing table.
- **APC's geometry file of the named prop** (the PE0 archive on apcprop.com's downloads page): chord, pitch, thickness and section by station. It is one archive of every prop, so fetching it is a download the orchestrator approves.
- **Brandt's thesis** (UIUC, 2005) for the uncertainty of the tunnel's data and for the line the geometry's pitch angle is taken to. The 2011 paper gives neither.

## 4. Data

In `tools/flightbench/data/aero-validation/prop/` (the format: that folder's `README.md`):

| File | Rows | Use |
|---|---|---|
| `uiuc-apce-10x5-static.csv` | 16 (2,508–6,708 rpm) | the static tables' source below 6,708 rpm |
| `uiuc-apce-10x5-advance.csv` | 104 in 7 runs (4,005–6,710 rpm, J 0.087–0.697) | the inflow tables' source (the two runs near 6,710 rpm) |
| `uiuc-apce-10x5-geometry.csv` | 18 stations | the blade sheet's chord and pitch angle |
| `uiuc-apcsf-10x4.7-static.csv`, `-advance.csv`, `-geometry.csv` | 16, 113, 18 | a second measured prop: the computed files' error, and the known-wrong's judge |
| `maxon-apc-10x4.5mr-static.csv` | 26 (2,500–9,900 rpm) | the hold-out for the static thrust and the torque in the hover's band; the judge of model 112's table |
| `scorpion-apc-10x5e-static.csv` | 8 and 1 (5,682–12,878 rpm) | the 10×5E's static trend above the tunnel's range (reported) |
| `apc-computed-static.csv`, `apc-computed-advance.csv` | 66, 270 | model 112's table as data (the known-wrong), and the computed 10×5E and SF against their measurements |

The UIUC and APC files were written by a text filter from the served files; the others were typed from a page or a PDF's text layer and checked row by row (each file's `read` line says how). The maxon and Scorpion rows are to be read again from the rendered pages before a case asserts on them. `tools/flightbench/tests/test_aero_validation_data.py` holds every file to the format and to its own cross-checks.

## 5. Bench conditions

- **Coefficients:** C_T = T / (ρ n² D⁴), C_P = P / (ρ n³ D⁵), J = V / (n D), n in rev/s, D = 0.254 m. The model's k_T is C_T · ρ D⁴ / 4π², 1.2915e-4 × C_T at 1.225 kg/m³. κ = Q / T = C_P · D / (2π · C_T).
- **Density:** UIUC's coefficients carry each run's own density. The maxon rows are reduced with 1.138 kg/m³ (its 20 °C and 475 m in the standard atmosphere, derived). The Scorpion and Flash Hobby rows have no density: their level is reported at 1.225 kg/m³ and not asserted.
- **The model's side:** the case evaluates the core's own rotor law, `Propulsion.Aero(ω, V)`, at the row's rpm and advance ratio (V = J·n·D along the axis), in still air, out of ground effect, a sound rotor, no per-flight draws. No flight is flown.
- **Reynolds number:** the rows are against rpm at the benches' air. At 75 % of the radius the 10×5E's chord Reynolds number is about 65,000 at 6,000 rpm and 108,000 at 10,000 rpm (derived: chord 16.3 mm, ν 1.5e-5 m²/s).

## 6. Tolerances

Design values, each from its source's own resolution. A unit never loosens one to pass; a change is a D-entry.

| Check | Tolerance | From |
|---|---|---|
| Static C_T against a maxon row, 6,000 rpm and up | ±3 % | speed printed to 100 rpm is ±1.0–1.7 % of n²; density from stated conditions ±1 %; thrust ±0.2 %: 1.5–2 % together, taken twice at the low end |
| Static C_T against a maxon row below 6,000 rpm | ±5 % | the same, the speed's rounding ±1.7–4 % |
| κ against a maxon or a UIUC row | ±3 % | torque printed to 1 mNm of 61–213 mNm and thrust to 1 g (under 1 % together); free of the density and of the speed's rounding |
| Thrust over static thrust against the second wind tunnel's curve of the named prop, J to 0.5 | ±0.03 | assumed until the figure is digitised: its reading's uncertainty and the two tunnels' difference set it. For scale, the two UIUC runs near 6,710 rpm agree within 0.0004 in C_T where they overlap (J 0.366–0.434), 0.4 % of the static value |
| The zero-thrust advance ratio | ±0.02 | 0.678 at 6,710 rpm, 0.670 at 6,018, 0.662 at 4,993, 0.656 at 4,005: the Reynolds spread |
| The sheet's C_T against the table (the consistency test, section 8) | ±5 % of the static value, J to 0.45 | assumed: half the spread the H-force and the hub moments already carry |
| The sheet's C_Q against the table | ±10 % of the static value, J to 0.45 | assumed, as above |

**The hold-out rule.** A table read from a source is not validated by that source: that check only shows the table was built as written. Each validating row comes from a source the table was not built from (section 9).

## 7. Expected result against model 112 (hand)

### 7.1 Static thrust: the flown table against the maxon bench of the same prop

C_T from the rows at 1.138 kg/m³; the table is APC's computed row at that rpm.

| rpm | Thrust, g | Measured C_T | Table C_T | The table reads |
|---|---|---|---|---|
| 3,100 | 113 | 0.0877 | 0.1066 | +22 % |
| 4,500 | 252 | 0.0928 | 0.1069 | +15 % |
| 5,900 | 447 | 0.0957 | 0.1073 | +12 % |
| 6,500 | 539 | 0.0951 | 0.1075 | +13 % |
| 7,600 | 766 | 0.0989 | 0.1078 | +9.0 % |
| 8,200 | 920 | 0.1020 | 0.1080 | +5.9 % |
| 8,500 | 1,004 | 0.1036 | 0.1081 | +4.4 % |
| 9,000 | 1,129 | 0.1039 | 0.1083 | **+4.2 %** |
| 9,300 | 1,219 | 0.1051 | 0.1084 | +3.2 % |
| 9,600 | 1,317 | 0.1065 | 0.1085 | +1.9 % |
| 9,900 | 1,398 | 0.1063 | 0.1087 | +2.2 % |

- **At the hover (8,700–9,000 rpm, 0.8–1 kg of cargo) the table reads 4 % too much thrust per rpm²:** k_T 1.40e-5 against a measured 1.34e-5. Against ±3 % it fails at every row up to 9,300 rpm.
- **Below the hover it reads far too much:** the measured coefficient falls with the Reynolds number, 8 % from 9,000 to 5,900 rpm and 16 % to 3,100; the computed table falls 1–2 %. A descent at low throttle and the landing's last metre fly there.
- **The inventory's "11–21 % more thrust per rpm²" (LA-001) is another prop.** It is the Flash Hobby table's FH1050: 1.55–1.69e-5 at 9,027–14,691 rpm, its blade count not published. The table's other two props are the three-blade Gemfan 1050 and HQProp 10×5×3 by their makers' catalogues, at 1.68–1.82e-5 and 1.89–2.04e-5. Three of the sheet's blades make 1.34 times two blades' thrust at one rpm (hand), so those rows say nothing against a two-blade table. For the measured two-blade props the sign is the other way.

### 7.2 Torque per thrust

κ = Q / T from the maxon rows is **0.0154–0.0156 m at every row from 5,600 to 9,900 rpm** (0.01551 at 6,500, 0.01544 at 9,000, 0.01554 at 9,900). UIUC's 10×5E gives 0.01547 at 4,743 and at 5,596 rpm and 0.01541 at 6,708 rpm. The flown κ is 0.0144: **7 % low**, outside ±3 %. Two props and two benches agree on the number.

So the measured figure of merit is 0.66–0.67 (0.673 for the MR at 9,000 rpm, 0.660 for the 10×5E at 6,708 rpm) against the computed table's 0.735.

### 7.3 The computed files against the tunnel, on the two props both exist for

| Prop | Quantity | Measured (UIUC) | Computed (APC) | The computed file reads |
|---|---|---|---|---|
| 10×5E | static C_T at 3,093 / 5,025 / 6,708 rpm | 0.0937 / 0.0964 / 0.0994 | 0.1002 / 0.1006 / 0.1011 | +7.0 / +4.4 / +1.7 % |
| 10×5E | static C_P at 3,093 / 6,708 rpm | 0.0371 / 0.0379 | 0.0396 / 0.0368 | +6.7 / −2.9 % |
| 10×5E | C_T at J 0.2 / 0.3 / 0.4 / 0.5, near 6,710 rpm | 0.0876 / 0.0749 / 0.0520 / 0.0327 | 0.0803 / 0.0654 / 0.0477 / 0.0283 | −8 / −13 / −8 / −13 % |
| 10×5E | zero-thrust J | 0.678 | 0.641 | −5.5 % |
| 10×4.7SF | static C_T at 2,947 / 5,147 / 6,528 rpm | 0.1079 / 0.1237 / 0.1299 | 0.1346 / 0.1351 / 0.1356 | +25 / +9.3 / +4.4 % |
| 10×4.7SF | C_T at J 0.3 / 0.4 / 0.5, near 6,512 rpm | 0.0845 / 0.0654 / 0.0436 | 0.0838 / 0.0603 / 0.0351 | −0.9 / −8 / −20 % |
| 10×4.7SF | zero-thrust J | 0.661 | 0.637 | −3.6 % |

The computed files miss the Reynolds number's rise (measured C_T rises 6 % from 3,100 to 6,700 rpm on the 10×5E where the file rises 0.9 %) and lose thrust too fast with advance ratio.

### 7.4 The inflow table: thrust in axial flow as a share of static thrust

| J | Flown table (MR, computed) | 10×5E, measured near 6,710 rpm | 10×4.7SF, measured near 6,512 rpm |
|---|---|---|---|
| 0.2 | 0.762 | 0.882 | 0.784 |
| 0.3 | 0.596 | 0.754 | 0.651 |
| 0.4 | 0.403 | 0.523 | 0.504 |
| 0.5 | 0.191 | 0.329 | 0.336 |
| zero thrust at | 0.588 | 0.678 | 0.661 |

- **The flown derate is too steep.** At the cruise's advance ratio (about 0.17) the table keeps 0.81 of the static thrust and the measured 10×5E keeps 0.91. Scaled by pitch to compare like with like, the table is still 4, 8 and 10 points of static thrust under the Slow Flyer at J 0.3, 0.4 and 0.5.
- **The hover's heave damping follows the slope near J 0.** From J 0.09 to 0.2 the thrust over static falls 0.75 per unit J measured on the 10×5E, 1.15 in its computed file and 1.32 in the flown table. The rotors' damping of a climb or a sink is about 0.6 of today's.
- **The advancing curve itself moves with rpm:** at J 0.26 the 10×5E's C_T is 0.066, 0.073, 0.079 and 0.081 at 4,005, 5,000, 6,005 and 6,707 rpm. It is still rising at the top of the tunnel's range, so at the flown 9,000 rpm and up the curve near 6,710 rpm is a floor, not a match (section 12).

### 7.5 The corrected values, from the data

| Quantity | Model 112 | Corrected | From | Label |
|---|---|---|---|---|
| Static C_T, 2,508–6,708 rpm | 0.1065–0.1075 | 0.0914–0.0994 | uiuc-v1, the 10×5E's static rows | measured |
| Static C_T, 10,680–12,878 rpm | 0.1090–0.1102 | 0.1079 (its six rows within 0.9 %) | the six Scorpion rows there, 0.1002–0.1017 at 1.225 kg/m³, put on UIUC's level by the two rows inside the tunnel's range (5,682 and 6,085 rpm: UIUC reads 1.083 and 1.058 times them, 1.070 taken) | derived, on an assumed common density of Scorpion's charts |
| Static C_T, 6,708–10,680 rpm (the hover) | 0.1075–0.1090 | 0.0994 rising to 0.1079: **0.1043 at 9,000 rpm**, 0.1064 at 10,000 | a straight line between the two measured ends | derived; the maxon rows check it |
| Static C_T above 12,878 rpm | 0.1102–0.1166 | 0.1079 times the computed file's own ratio: 0.1090 at 14,500 rpm | apc-per3, the 10×5E | assumed: no measurement; the Flash Hobby table's FH1050 gains 2.8 % from 13,000 to 14,700 rpm where the file gains 1.1 % |
| k_T at 9,000 rpm | 1.400e-5 | **1.347e-5** (−3.8 %) | 0.1043 × 1.2915e-4 | derived |
| κ | 0.0144 m | **0.0154 m** (+7.0 %) | uiuc-v1 at 6,708 rpm; held above | measured; held above: assumed, and measured on the MR to 9,900 rpm |
| Inflow ratios | zero thrust at J 0.588 | the 10×5E's two runs near 6,710 rpm, zero thrust at 0.678 | uiuc-v1 | measured at 6,710 rpm; above it assumed |
| `pitch_m` | 0.1143, assumed | 0.127 | the named prop's | published |

**The line through the hover checks against the other prop's bench:** it gives 0.1032, 0.1039, 0.1043, 0.1049, 0.1056 and 0.1062 at 8,500, 8,800, 9,000, 9,300, 9,600 and 9,900 rpm; the maxon rows of the 10×4.5MR read 0.1036, 0.1041, 0.1039, 0.1051, 0.1065 and 0.1063. Within 0.9 %, from a different prop on a different bench. So the hover's k_T does not depend on which of the two is named.

## 8. One prop, one truth: the consistency test

**The test.** Over rpm 5,000, 7,000, 9,000, 11,000, 13,000 and 15,000 and the table's own advance ratios, compare:
- the table's C_T and C_Q (k_T, κ, the static ratio at the rpm, the inflow ratio at J);
- the sheet's, from both blade-element paths that fly: `RotorFlappingSpec.CombinedFlow(J/π, 0)` (the edgewise thrust's axial end, uniform inflow) and `DamagedRotor`'s intact blade (annular inflow with tip loss).

It passes when both paths are within ±5 % of the static C_T and ±10 % of the static C_Q for J to 0.45, and the zero-thrust advance ratios agree within ±0.02. It lives in the suite (`BladeSheetConsistencyTests`) and the `prop` case prints its rows. **Known-wrong:** model 112's sheet against model 112's table must fail it.

**Across rpm the sheet has nothing to say:** its sections have no Reynolds number, so its C_T is one number where the measured table falls 12 % from 9,000 to 2,500 rpm. The test asserts from 6,700 rpm up and prints the rest. Below 6,700 rpm the blade-element loads are overstated by up to 8 % (at 5,000 rpm), on loads that are a third of the hover's there (they go with rpm²): at most 2.6 % of a hover load. Proposed as negligible by numbers, the D-entry to carry the print.

**Expected on model 112's sheet (hand: the core's uniform-inflow elements, written out again in `aero_prop.py`):**

| | Sheet | Table | |
|---|---|---|---|
| Static C_T | 0.1068 | 0.1084 | −1.5 %: the fit |
| Static κ, m | 0.01425 | 0.0144 | −1 %: the fit |
| C_T / static at J 0.12 | 0.868 | 0.869 | |
| at J 0.20 | 0.765 | 0.758 | +0.7 points |
| at J 0.41 | 0.452 | 0.392 | **+6.0 points: fails** |
| at J 0.45 | 0.381 | 0.307 | **+7.3 points: fails** |
| at J 0.588 | 0.113 | 0 | +11 points |
| Zero thrust at J | 0.644 | 0.588 | **+0.056: fails** |
| C_Q / static at J 0.20 | 1.021 | 0.959 | +6.3 points |
| at J 0.32 | 0.958 | 0.837 | **+12 points: fails** |
| at J 0.41 | 0.864 | 0.705 | **+16 points: fails** |

The sheet and its table agree where the sheet was fitted and part beyond J 0.25. The sheet's zero-thrust advance ratio (0.644) is nearer the measured props' (0.66–0.68) than its own table's (0.588): the table's derate is the worse half of the pair.

**What is wrong in the sheet, from the data:**

| Item | The sheet | The data | Verdict |
|---|---|---|---|
| Chord | 18 mm at 0.1 R, 26 mm at 0.3 R, straight to 8 mm at the tip; written twice (40 stations in `drone.json`, 19 in `BuildFlapping`) | the 10×5E's measured chord: 16.5 mm at 0.15 R, the most, 25.5 mm, at 0.40 R, 24.6 at 0.5 R, 16.3 at 0.75 R, 10.3 at 0.9 R, 5.2 at the tip | The greatest chord sits too far in, from 0.5 to 0.75 R it is 12–17 % too narrow, the tip 54 % too wide. From 0.15 R out, ∫c·x dx is 6.2 % low and ∫c·x³ dx 4.1 % low |
| Twist | the nominal pitch's helix: 25.5°, 16.0°, 10.8° and 8.2° at 0.3, 0.5, 0.75 and 1.0 R | measured: 29.2°, 18.5°, 13.4° and 9.0°; the 5-inch helix is 27.9°, 17.7°, 12.0° and 9.0° | A real blade carries about 1° (0.8–1.4°) over its nominal helix from 0.3 to 0.9 R and none at the tip. The sheet has the wrong pitch and no such margin |
| α_L0 | −6.3°, one value, fitted with the helix to one static point | on the measured geometry the zero-thrust advance ratio (0.678) puts the chord-weighted zero-lift line 4.8° over the measured pitch angle at 6,710 rpm (4.1° at 4,005 rpm); this reading needs no lift slope and no inflow model | The fitted value made up for the 2.3–3.7° of pitch the sheet's helix lacks from 0.3 to 0.9 R. The sections' own value is smaller |
| Lift slope | 5.7 per rad, assumed | no direct reading: 5.7 per rad is 0.1 per degree, to be held against the sections' polars (task 1.3). With the 4.8° and `DamagedRotor`'s tip loss (0.92) it puts the static thrust 6.7 % over the measured | Kept. The 6.7 % is the stalled inner blade at rest, which the tunnel shows as the flat start of C_T(J); linear lift does not have it |
| c_d0 | 0.049, fitted with uniform inflow to the computed table's figure of merit, 0.74 | the measured figure of merit is 0.66–0.67. Lumped the same way it needs 0.062 (the 10×5E on its measured chord, 6,708 rpm) to 0.065 (the MR on the sheet's chord, 9,000 rpm) | The number is not a section's drag: under uniform inflow it also carries the induced loss of a real wake. The data fixes only the sum |

**The corrected sheet (the unit builds it; nothing is tuned):**
1. **Chord and pitch angle by station** are the named prop's measured table (`uiuc-apce-10x5-geometry.csv`; APC's geometry file adds the thickness, LA-059). `BuildFlapping` reads `props.blade`, so the law is written once.
2. **α_L0 and the sections' drag** come from published polars of the prop's sections (APC's page: thin electric props "blend the low Reynolds number Eppler E63 airfoil (inboard) with a Clark-Y similar airfoil near the tip") at the stations' Reynolds numbers. The zero-thrust advance ratio is then a prediction, held to the wind tunnels' within ±0.02.
3. **The induced loss is the inflow model's, not c_d0's:** the annular path with its tip loss already flies in `DamagedRotor`. If the uniform path cannot meet the torque tolerance with a section's true drag, its induced-power factor is named and derived from the annular path, not folded into c_d0.
4. If linear lift cannot meet the static tolerance (the expected 6.7 %), the stall cap the H-force's own note already names (c_l 1.2 inboard) is the candidate. It is new model only if the test shows it is needed, and then by a D-entry.

## 9. What the case asserts

| Check | Rows | Passes when | Role |
|---|---|---|---|
| The tables are their source | the flown static and inflow tables at the source's own points | within the interpolation's error (0.5 %) | guards a hand edit; validates nothing |
| Static thrust in the hover's band | maxon, 8,500–9,900 rpm (6 rows) | each within ±3 % | hold-out: another prop of the class, another bench |
| Torque per thrust | maxon, 5,600–9,900 rpm (15 rows) | each within ±3 % | hold-out |
| Thrust in axial flow | the Ohio State curve of the 10×5E (to digitise) | each point within ±0.03 of static thrust, J to 0.5 | hold-out |
| Zero-thrust advance ratio | the Ohio State curve | within ±0.02 | hold-out |
| The sheet against the table | section 8's grid | section 8's tolerances | consistency |
| **Known-wrong:** model 112's table (`apc-computed-*.csv`, the 10×4.5MR) | the same checks | it **fails** the static band (+4.4, +4.0, +4.2 and +3.2 % at 8,500–9,300 rpm), the torque (6.5–7.9 % under at every row) and the axial flow | proves the checks can fail |
| Reported, not asserted | the maxon rows under 8,500 rpm; the Scorpion rows; the Slow Flyer; the Flash Hobby props; the named prop's speed limit against the full-throttle rpm | printed with their differences | context |

## 10. Result

TBD: the case is not written.

## 11. Verdict by loose-end row

| Row | Proposed resolution | By |
|---|---|---|
| LA-001 (the flown table is APC's computed 10×4.5MR) | **validated**, after the tables are rebuilt from the measured rows: the hold-out rows pass and model 112's table fails. The speed limit alone shows the prop was the wrong one | tasks 1.2, 1.3, 1.4 |
| LA-002 (one sheet, assumed chord and slope, fitted α_L0 and c_d0, the chord law twice) | **validated**: the measured geometry, the sections' published polars, the consistency test | tasks 1.3, 1.5, 1.6 |
| LA-058 (40 spans) | **negligible by numbers**: the test prints 40 against 160 stations | task 1.6 |
| LA-059 (the thickness law) | **validated** once APC's geometry file is read | tasks 1.3, 1.5 |

## 12. What has no data

- **The pilot's own prop.** No measurement of an FPV two-blade 10 × 5 was found (section 2). Cost: about ±2 points of hover throttle (±2.5 at 3 kg) and ±0.09 of thrust-to-weight for each ±10 % of thrust; closed by one kit question.
- **Static thrust above 12,900 rpm** (the last 12 % of the throttle): no two-blade row. Cost: full-throttle thrust ±2 %.
- **Torque above 6,708 rpm for the 10×5E itself:** κ is held at its measured 0.0154; the MR's bench carries the same value to 9,900 rpm.
- **Advancing data above 6,710 rpm.** The curve is still filling out with rpm there. Cost: the cruise's thrust at J 0.2–0.3 is at least the table's, perhaps 3–8 % more (from the trend at J 0.26). A3's cruise check inherits it.
- **The air density of the Scorpion and Flash Hobby benches.**

## 13. What it feeds

- **A2 (`motor-prop.md`):** k_T and κ for the hover and the punch.
- **A3 (forward flight):** the inflow table moves the cruise (thrust at J 0.17 up 13 %) and the heave damping (about 0.6 of today's near J 0); the H-force is re-derived on the corrected sheet (LA-003). D-087's pitch-back proof and PHY-17a's cruise re-run.
- **A4, A7, the damaged rotor:** the sheet's chord and angles (LA-045 and LB-028, the blade's flap mode, from the validated sheet).
- **A5:** below J 0 the table still runs on its static slope (LA-043); the measured slope near J 0 is flatter.
- **`w26-pid-wobble`:** the motor's load and the thrust per duty at the hover (`motor-prop.md`).
- **`w26-air-and-battery`:** the static table's true argument is the blade's Reynolds number, not rpm, and its coefficients can be held and scaled by the density as that change does. D-155 wrote off re-reading the rpm axis at an equal Reynolds number at +0.8 % of C_T in Frost, on the computed table's flat trend (reproduced here: +0.8 %). On the measured line the same sum is +3.9 % at the 1 kg hover and +1.2 % at 3 kg in Frost (−0.7 and −0.3 point of command, −1.4 and −0.5 % of current), −1.6 % in Hot and −1.2 to −2.2 % at 1500 m (hand). That is at D-155's own threshold, so its first line is re-decided when the measured table lands.
