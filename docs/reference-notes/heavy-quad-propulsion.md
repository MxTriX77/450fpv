# Heavy fiber quads' propulsion: the class's builds against the sim's (w27)

The pilot, after flying model 113: the sim lifts off at 60+ % of the stick, "in real life it lifts off at 20-35 (based on the drones and cargo weight)"; "look into real drones like CHUMA or OTU20". FpvPrep holds a lift-off record for its ЧУМА profile: 26 % power. The sim's drone needs about 50 % at 1.7 kg.

This note pins what can be pinned about ЧУМА, ОТУ-10 and ОТУ-20 and the 10-inch class. It sets the sim's `drone.json` beside them, derives each build's hover power from published thrust tables, and ends with a verdict (§9). It also gathers the motor-heat and prop-failure numbers the pilot's other two points need (§7, §8).

Every number carries a label: **published**, **measured**, **derived**, **assumed** or **pilot**. "Measured" here also covers values read off the pilot's real drones' Betaflight configs. Sources are keyed [S..] (web) and [L..] (local, read-only), listed in §10.

**OPSEC:** the pilot's quad configs are read for their settings only. No hardware id or file name is copied. The only names quoted are makers' model names (ЧУМА / CHUMA O20 and O25, OTU20, БЕШКЕТ); any other craft name is left out.

## 1. Summary
- **The sim's plant is a correct 10-inch, 6S plant, a few points heavy.** With the same 3115 900 KV motors, published 10-inch three-blade benches hover a 5.66 kg drone at **43–46 % of mixer throttle**. The sim's 2-blade APC 10x4.5MR needs **49–51 %**. The gap is mostly the prop (§5).
- **26 % power is not a 10-inch number.** The ЧУМА's config says 660 KV on a forced 6S, with a 9 % idle. Lifting off at 26 % of mixer throttle (32.7 % duty) then takes props of about **13–15 inches**. A 10-inch three-blade at that duty lifts only 2.1–2.4 kg (derived, §4.3).
- **ОТУ-20 is published as a 15-inch.** It has three-blade props, a maximum take-off mass of 10.4 kg ± 10 % and up to 3 kg of payload. The pilot's OTU20 batch flies **8S**.
- **"20–35 % of the stick" is a property of the builders' curves, not of power.**
  - Every builder curve in the pilot's configs except OTU's has `thr_mid 100`.
  - Those curves put 40–50 % of power at 16–32 % of the stick (§6).
  - On the pilot's own sim save (12 / 12), the sim's 50 % sits at 54 % of the stick. On a draining pack it moves past 60 %.

## 2. The builds that can be pinned

### 2.1 ЧУМА (CHUMA), by Covenantum
- **Published** [S5], from a report citing the Brave1 listing:
  - fiber coils of **20 and 25 km**;
  - "4 kg of warhead" over 20 km (the headline);
  - **up to 25 min**, about 50 m up, cruise **60 km/h**;
  - a day or thermal camera.
- **Not published:** the frame or prop size, the motors, the props, the pack, the mass. Searches in Ukrainian, Russian and English found nothing more (§10).
- **From the pilot's FpvPrep configs of six ЧУМА drones** (measured, [L2]):
  - Betaflight 4.5.2 on a GEPRC F405, mixer QUADX (no `mixer` line);
  - **`motor_kv = 660`** on every drone (the builder's own entry);
  - **`force_battery_cell_count = 6`**: 6S;
  - `dshot_idle_value = 900` (a **9 % idle**, against Betaflight's 5.5 %);
  - DShot300, bidirectional;
  - `motor_poles` not set (Betaflight's 14).
  - The two batches carry the coil lengths in their names (O20, O25).
  - Cell limits: on O20, min 2.00 V and warning 2.80 V (Li-ion); on O25, min 3.10 V, warning 3.15 V and max 4.14 V.
  - The builders' curves are `thr_mid 100` with `thr_expo` 70 (O25) or 25 (O20).
  - Airmode is off (`feature -AIRMODE`) on O20.
- **Lift-off records** (pilot: the OSD throttle at lift-off, given to FpvPrep; derived: the power on Betaflight's table [L1]):
  - **OSD 42 on 12 / 62: 25.6 % power**, which FpvPrep rounds to 26;
  - an earlier record, OSD 49 on 12 / 82: 24 %.
  - With the 9 % idle, 26 % of mixer is **32.7 % motor duty** (derived).
  - The cargo, coil and charge at either record are not known (§11, question 1).

### 2.2 OTU, by Українські оборонні технології
The maker's pages [S1]–[S3] say that components "may vary by production batch".

| | ОТУ-10 | ОТУ-15 | ОТУ-20 |
|---|---|---|---|
| Frame | **10 inch** | **13 inch**, 582 × 582 × 90 mm overall | **15 inch** |
| Props | 3-blade (the page as read for [airframes.md](airframes.md); not on it now) | not stated | **4 three-blade props**, diameter not stated |
| Batteries | not stated | not stated | **2 batteries**, capacity not stated |
| Maximum take-off mass | **5.35 kg ± 10 %** | 10.389 kg ± 10 % | **10.389 kg ± 10 %** (the same figure as ОТУ-15's; possibly copied) |
| Payload | up to **2 kg** | up to 3 kg | up to **3 kg** |
| Endurance with payload | 12 min | 15 min | 22 min |
| Speed | up to 80 km/h | up to 50 km/h | up to 80 km/h |
| Fiber | 10 km | 15 km | 20 km |
| Wind | up to 10 m/s | not stated | up to 10 m/s |

All values are published.
- **OTU's Li-ion packs** [S4] (published): 6S2P to 6S6P, and **8S4P, 8S5P and 8S6P**. They have no BMS.
- **The pilot's OTU-family drones** (measured, [L2], [L3]):
  - every one carries craft name OTU20 (in FpvPrep's ОТУ, ОТУ10, ОТУ20 and OTU20 types);
  - Betaflight 4.5.0 on a generic STM32F405, QUADX;
  - **8S**: the FC reads 33.6–33.8 V on a full pack, and its cell count is auto-detected (8S);
  - cell limits 2.80 / 3.00 V (Li-ion);
  - `motor_kv` and `motor_poles` not set;
  - the default 5.5 % idle;
  - the builder's curve 50 / 0;
  - no throttle or motor output limit.
  - **Their idle check:** `motor 255 1050` spun all four at **1186–1214 rpm** on 33.8 V.
    - Derived: Betaflight maps 1050 to DShot 146, a **4.9 % duty**, so 1.66 V mean. That is **about 720 rpm per volt**.
    - A 12N14P motor of 640–900 KV fits this after the ESC's low-duty losses (dead time, about 1 % of duty at 24 kHz, assumed).
    - A 380–400 KV fifteen-inch motor fits only if its pole count were 28, because Betaflight would then read double.
    - **The KV can't be pinned** from the configs.

### 2.3 Vyriy 10 Opto / Amaga 10 Optika (reused from [airframes.md](airframes.md), published)
- Surpass Hobby Bat **S3115 900 KV**, 112 g, 40 A;
- iFlight Chimera CX10 ECO, **452 mm**, 383 g;
- SpeedyBee F405 V4 with BLS 60A;
- LiitoKala Lii-40A **12 Ah 6S3P**;
- payload **up to 1.8 kg** over 10 km;
- cruise 60–80 km/h with 1.5 kg.
- The props' size is 10 inch; their blade count is not published.

### 2.4 Another 10-inch fiber build with published parts
Flash Army's "FPV drone 10 with optics 10 km" [S11] (published): a 10-inch carbon frame, an F722 with a 60 A stack, **6S3P 15 Ah**, payload **up to 2 kg**, **up to 10 min**, cruise 60–70 km/h. Its motors and props are not published.

### 2.5 The class's motors and props: published benches
- **T-Motor 3115 KV900** (XMM3115) [S6], published:
  - 42.71 mΩ, 1.4 A at 10 V, 111.2 g, 12N14P, 6S;
  - recommended with **C10.5×5×3**, a V70A ESC and an X4 10.5-inch frame;
  - its table on C10.5×5×3 at 22.2 V is used in §4;
  - its one temperature reading, 49 °C, is listed against the sweep.
- **T-Motor Velox V3115** [S8], published (T-Motor's data as listed by a reseller):
  - **900 KV:** 38.08 mΩ, 1.57 A at 10 V, 1927 W and 83 A for 10 s.
  - **640 KV:** 67.13 mΩ, 1.10 A, "3–12S".
  - Both on **HQ1050-3**: 900 KV at 24 V (6S) and 640 KV at 32 V (8S).
  - The two tables agree within 4 % at every row: 640 × 32 V ≈ 900 × 24 V.
  - One cell of the 900 KV table is a typo: 408.08 A at 60 %, where its power gives 24 A.
- **Hobbywing XRotor 3115 900 KV** [S9], published:
  - 41 mΩ, 2.0 A at 24 V, 125 g;
  - **rated power output 300 W**, 81 A and 1940 W for 9 s, 5177 g maximum thrust (the prop not stated);
  - **N52** magnets, **220 °C enamelled wire ("C class")**;
  - recommended props on 6S: HQ 9x4x3, 9x5x3, **10x4.5x3, 10x5x3**.
- **HQProp MacroQuad 10x5x3** [S10]: glass-fibre reinforced nylon, **23.3 g**, hub Ø18 × 9.1 mm (published listings, read through a search).
- **T-Motor 4214** [S7], published: 380 / 400 KV, 63.3 mΩ, 211 g, 6–12S. Its tables are **C15×8×3** (380 KV) and **C13×10×3** (400 KV), both at 29.6 V (8S). §4 uses them as the nearest pinned tables for the 13–15-inch class.

### 2.6 What the pilot's configs say about every type (measured, [L2])
Betaflight leaves out of a `diff all` every value at its default. "Default" below means `motor_poles` 14, `dshot_idle_value` 550 (5.5 %), `motor_output_limit` 100 and no throttle limit.

| FpvPrep type | Drones | Board, firmware | Mixer | `motor_kv` | Idle | Pack | Cell min / warn / max, V | Builder's curve | Throttle limit |
|---|---|---|---|---|---|---|---|---|---|
| БЕШКЕТ (10Х4) | 21 | TANTO F405 V2, 4.5.2 | QUADX | not set | 5.5 % | **6S** forced | 2.00 / 2.20 / 4.40 (Li-ion) | **100 / 100** (3 at 45 / 40) | `SCALE`, 100 % (none) |
| БЕШКЕТ10Х8 | 34 | MAMBA F722 2022B, 4.5.2 | **OCTOX8** | not set | 5.5 % | **6S** forced | 2.00 / 2.20 / 4.40 | **100 / 75** | none |
| БЕШКЕТ13Х4 | 4 | FURY F4 OSD, 4.5.2 | QUADX | not set | **16 %** | **12S** forced | 2.00 / 2.20 / 4.40 | 100 / 100 | `SCALE`, 100 % |
| ЧУМА (O20, O25) | 6 | GEPRC F405, 4.5.2 | QUADX | **660** | **9 %** | **6S** forced | 2.00 / 2.80 / 4.30, or 3.10 / 3.15 / 4.14 | 100 / 25, or 100 / 70 | none |
| OTU-family (OTU20) | 12 | STM32F405, 4.5.0 | QUADX | not set | 5.5 % | **8S** (auto) | 2.80 / 3.00 / 4.30 | 50 / 0 | none |

- **Packs:** every type is Li-ion by its cell limits.
- **Cells:** 6S on the 10-inch БЕШКЕТ and the ЧУМА, 8S on OTU, 12S on the 13-inch БЕШКЕТ.
- **The motor's KV** is written only by ЧУМА's builder. Nobody sets the pole count, so every rpm the configs show assumes 14 poles.
- **No builder limits power:** throttle limit and motor output limit are off on every type.

## 3. The builds side by side, with the sim

| | **Sim (`drone.json`)** | Vyriy 10 Opto | ОТУ-10 | ОТУ-20 | ЧУМА |
|---|---|---|---|---|---|
| Size | 10 inch (measured, photo T, 452 mm) | 10 inch (published) | 10 inch (published) | **15 inch** (published) | **13–15 inch** (derived, §4.3); not published |
| Motor | 3115 **900 KV**, 113 g, 12N14P, 31 × 15 mm stator (published) | Surpass S3115 900 KV, 112 g (published) | not published | not published | **660 KV** (measured, config); model not published |
| Winding resistance | **0.11 Ω** lumped with the ESC, leads and heat (derived); the winding's own 0.046 Ω (published) | — | — | — | — |
| The class's winding resistance | 38–43 mΩ on 3115 900 KV, 67 mΩ on 640 KV, 63 mΩ on 4214 (published [S6]–[S9]) | | | | |
| Prop | **APC 10x4.5MR, 2-blade** (pitch assumed; 2 blades measured on T), 16 g, PA66-GF30 | 10 inch, blades not published | **3-blade** 10 inch | **3-blade**, diameter not stated | not published |
| The class's prop | **10x5 three-blade** (HQ 10x5x3, 23.3 g; C10.5×5×3), the makers' recommendation for 3115 900 KV on 6S [S6], [S9] | | | | |
| ESC | BLS 60A, BLHeli_S, **no current limit** (published, D-069) | SpeedyBee BLS 60A (published) | not published | not published | not published; DShot300, bidirectional, idle 9 % (measured) |
| Pack | **2 × 6S2P** Molicel P50B = 6S4P, 20 Ah, **1.76 kg** (derived) | **6S3P, 12 Ah** (published), about 1.25 kg (derived) | not published; OTU sells 6S2P–6S6P and 8S4P–8S6P (published) | 2 batteries (published); the pilot's batch **8S** (measured) | **6S** (measured, config) |
| Frame | CX10 ECO class, 452 mm, 383 g (published) | CX10 ECO, 452 mm, 383 g (published) | not published | not published | not published |
| Mass | **3.96 kg** with no cargo and a full spool; **5.66 kg** at 1.7 kg of cargo (derived, the mass build) | payload up to 1.8 kg (published) | **5.35 kg ± 10 %** maximum, payload ≤ 2 kg (published), so empty 3.35 ± 0.5 kg (derived) | **10.39 kg ± 10 %** maximum, payload ≤ 3 kg (published) | "4 kg warhead", 20 / 25 km coils, 25 min (published) |
| Full thrust a motor | 4.06 kgf at 24 V on a stiff supply (derived); **3.54 kgf on a sagging full pack**, 14.17 kgf in all (`drone.json`) | — | — | — | — |
| The class's full thrust a motor | 3.50 kgf (C10.5×5×3, 22.2 V), **4.61 kgf** (HQ1050-3, 24 V), 5.18 kgf (Hobbywing, prop unstated); 15 inch: 5.64 kgf (4214 380 KV, C15×8×3, 29.6 V) (published) | | | | |
| Hover or lift-off, mixer throttle | **48.7 % lift-off, 49.7 % hover at 1.7 kg** (measured headless: §2d of [fc-profiles.md](fc-profiles.md), between its 1 and 2 kg rows) | 39–42 % at 4.96 kg (derived, §4) | 41–44 % at 5.35 kg (derived, if 6S 900 KV or 8S 640 KV) | 59 % at 10.39 kg, 46 % at 7 kg (derived, on the nearest 15-inch table) | **26 % at lift-off** (pilot, through FpvPrep), cargo unknown |

## 4. The hover's power by build, from the thrust tables (derived)

**Method:**
- The thrust a motor needs is the all-up mass over four, held out of ground effect.
- The throttle comes from interpolating each published table on √thrust, which is close to linear in throttle between its 10 % rows.
- The bench's "throttle" is taken as the motor's duty (assumed). Betaflight's mixer throttle is then (duty − idle) / (1 − idle), with a 5.5 % idle.
- **The sim's plant** is `drone.json`'s DC motor (900 KV, 0.11 Ω, 1.4 A) on the APC table's k_T 1.40e-5 and κ 0.0144 m, solved for the static balance.
- The benches run on a stiff supply. A Li-ion pack sags about 1.5 V at the hover's 80 A (the sim's own pack: 6S4P of 12 mΩ cells, derived), so a flying build sits 1–3 points above its bench at the pack's rest voltage.
- Script: kept in the session's scratchpad, not committed. Every input is in this section.

### 4.1 10-inch, 6S class (duty / mixer, %)

| All-up mass | 3.96 kg | 4.76 kg | 4.96 kg | 5.35 kg | **5.66 kg** | 5.96 kg | 6.96 kg |
|---|---|---|---|---|---|---|---|
| **Sim, headless** (§2d of fc-profiles, hover) | — | — / 44.2 | — / 45.5 | — | **— / 49.7** | — / 51.5 | — / 57.4 |
| **Sim's plant, 24.0 V** (derived) | 43.6 / 40.3 | 48.3 / 45.3 | 49.4 / 46.5 | 51.6 / 48.7 | **53.2 / 50.5** | 54.8 / 52.2 | 59.8 / 57.5 |
| T-Motor 3115 900 KV, C10.5×5×3, 22.2 V | 39.6 / 36.1 | 44.1 / 40.9 | 45.2 / 42.0 | 47.2 / 44.2 | **48.8 / 45.8** | 50.3 / 47.5 | 55.8 / 53.3 |
| T-Motor V3115 900 KV, HQ1050-3, 24 V | 37.9 / 34.2 | 41.6 / 38.3 | 42.6 / 39.3 | 44.4 / 41.2 | **45.8 / 42.6** | 47.1 / 44.0 | 51.5 / 48.7 |
| T-Motor V3115 640 KV, HQ1050-3, **32 V (8S)** | 39.1 / 35.6 | 43.0 / 39.7 | 44.0 / 40.7 | 45.7 / 42.6 | **47.1 / 44.0** | 48.3 / 45.3 | 53.0 / 50.3 |
| Sim's plant on **8S** (30 V loaded), what 900 KV on 8S would do | 34.9 / 31.1 | 38.6 / 35.1 | 39.5 / 36.0 | 41.2 / 37.8 | **42.6 / 39.2** | 43.8 / 40.6 | 47.9 / 44.8 |

- **The sim sits 3–8 points of mixer throttle above the class's three-blade 10-inch benches** at the same mass and voltage. At 1.7 kg (5.66 kg) it reads 50 % against 43–46 %.
- **The headless sim and the static model agree within about 1 point.**
- **6S with 900 KV and 8S with 640 KV hover alike:** KV times volts is about 21–22 krpm on both. Only 900 KV motors on 8S lower the hover, to about 39 % at 5.66 kg. Full throttle would then draw 80–110 A a motor (derived, 2- and 3-blade at 30 V), past the motor's 83 A and 1.9 kW for 10 s [S8]. No published build or config pairs them.
- **The pilot's "loaded about 3.5–4 kg"** (P20, D-066): at 3.5–4 kg the class hovers at **32–36 %** of mixer (derived, the same tables). The sim weighs 3.96 kg with no cargo at all, because of its 20 Ah double pack (D-069 already names it).

### 4.2 13 and 15 inch on 8S (duty, %), the nearest pinned tables for ОТУ-15 and ОТУ-20

| All-up mass | 6 kg | 7 kg | 8 kg | 9 kg | 10.39 kg |
|---|---|---|---|---|---|
| T-Motor 4214 400 KV, C13×10×3, 29.6 V | 52.2 | 56.9 | 61.3 | 65.6 | 71.3 |
| T-Motor 4214 380 KV, C15×8×3, 29.6 V | 45.0 | 49.0 | 52.9 | 56.5 | 61.4 |

ОТУ-20's own motors are not published. At its published maximum it would hover near 60 % duty on the nearest 15-inch table, and lighter loads come down to 45–50 %.

### 4.3 What ЧУМА's 26 % says about its props (derived)
- **The balance:** 26 % of mixer on a 9 % idle is **32.7 % duty**: 7.85 V on a 24 V 6S pack.
- **The props:** k_T and κ are read off each published table at its 50 % row.
- **The motor:** 660 KV with 0.04–0.08 Ω (assumed, bracketing the class's windings and the ESC), and an assumed 1.5 A no-load.

| Prop | k_T, N/(rad/s)² | κ, m | Lift-off rpm | **Mass lifted, 4 motors** |
|---|---|---|---|---|
| 10x5 three-blade (HQ1050-3) | 2.07e-5 | 0.0178 | 4760–4950 | **2.1–2.4 kg** |
| 13x10 three-blade (C13×10×3) | 6.01e-5 | 0.0249 | 4090–4520 | **4.5–5.5 kg** |
| 15x8 three-blade (C15×8×3) | 8.45e-5 | 0.0247 | 3850–4350 | **5.6–7.1 kg** |

- **No 10-inch fiber quad weighs 2.4 kg** with a pack and a 20–25 km coil. A 20 km coil alone is about 1.85 kg (published, [S11]'s shop).
- **So ЧУМА swings props of about 13–15 inches** (derived, moderate confidence: the motor's resistance and the props are assumed).
- Its config's filters don't decide it. The rpm filter's floor is 60–80 Hz and the dynamic notch's 60–75 Hz, near a 13–15-inch prop's 4000–5000 rpm hover, but the 10-inch БЕШКЕТ's builder also lowers the rpm filter's floor, to 50 Hz.
- The ground's cushion at lift-off and a fresh pack would lower these masses a few percent.

## 5. Why the sim's plant sits 3–8 points higher (derived)
On the same 3115 900 KV model at 24 V, hovering 5.66 kg (1.415 kgf a motor):

| Prop and resistance | Hover rpm | Motor current | Duty / mixer |
|---|---|---|---|
| APC 10x4.5MR 2-blade, 0.11 Ω (**the sim**) | 9507 | 20.2 A | **53.3 / 50.6 %** |
| APC 10x4.5MR 2-blade, 0.093 Ω | 9507 | 20.2 A | 51.9 / 49.1 % |
| A 10x5 2-blade at the Flash Hobby bench's k_T 1.62e-5, κ 0.015 (assumed) | 8838 | 21.0 A | 50.5 / 47.7 % |
| HQ 10x5x3 three-blade, 0.11 Ω | 7824 | 24.7 A | 47.5 / 44.5 % |
| HQ 10x5x3 three-blade, 0.093 Ω | 7824 | 24.7 A | **45.8 / 42.6 %**, the bench's own result |

- **The prop explains about 6 points:**
  - The three-blade 10x5 makes 48 % more thrust at a given rpm (k_T 2.07e-5 against 1.40e-5), so it hovers 1700 rpm slower.
  - That is 1.9 V less back-EMF.
  - It costs 0.5 V more in I·R.
- **The resistance explains about 1.5 points.** 0.093 Ω is what the T-Motor bench's own rows imply with its throttle taken as duty. `drone.json` already reads 0.082–0.095 Ω off that bench, and 0.106–0.127 Ω off the Flash Hobby bench.
- **Full thrust:** the sim's 2-blade gives 4.06 kgf a motor at 24 V. The three-blade gives 4.56 kgf on the same motor model, against the bench's 4.61 kgf. That is about 12 % more authority at the top.

## 6. The stick: where each curve puts the power (derived, Betaflight 4.5's 11-point table)

**The stick, in % of travel, at which each curve gives a mixer power:**

| Curve (`thr_mid` / `thr_expo`) | 26 % | 35 % | 43 % | 45 % | **50 %** | 55 % |
|---|---|---|---|---|---|---|
| 12 / 12, the pilot's sim save | 28.0 | 37.9 | 46.6 | 48.7 | **54.0** | 59.4 |
| 12 / 62, ЧУМА's FpvPrep preset | **42.7** | 55.4 | 64.1 | 66.0 | 70.6 | 74.2 |
| 100 / 70, ЧУМА O25's builder | 11.9 | 16.8 | 21.5 | 22.9 | 26.4 | 29.9 |
| 100 / 25, ЧУМА O20's builder | 19.1 | 26.6 | 33.7 | 35.6 | 40.4 | 45.5 |
| 100 / 100, БЕШКЕТ's builder | 9.6 | 13.6 | 17.3 | 18.2 | 20.7 | 23.7 |
| 100 / 75, БЕШКЕТ10Х8's builder | 11.4 | 16.4 | 20.9 | 22.2 | 25.4 | 28.5 |
| 100 / 48, the sim's default (D-150) | 14.5 | 20.5 | 26.6 | 28.1 | 32.3 | 36.8 |
| 50 / 0, OTU's builder | 26.0 | 35.0 | 43.0 | 45.0 | 50.0 | 55.0 |

- **On the builders' `thr_mid 100` curves, 40–50 % of power sits at 16–32 % of the stick** (100 / 48 to 100 / 100), and at 31–40 % on ЧУМА O20's 100 / 25.
  - That is the pilot's "20–35 %" for drones that need the class's 40–55 % to hover.
  - The sim's plant on such a curve lifts off there too: §2d of fc-profiles has 100 / 48 at 30.5–36.0 % of the stick for 0.8–2 kg, and 41.0 % at 3 kg.
- **On the pilot's sim save, 12 / 12,** the curve is nearly linear.
  - The sim's 1.7 kg hover (49.7 %) sits at 53–54 % of the stick.
  - As the pack drains, the hover rises to 56–63 % (§2c of fc-profiles), which is 60–68 % of the stick: the "60+" the pilot flew.
- **The ЧУМА's own preset, 12 / 62,** puts its 26 % at 42.7 % of the stick. The sim's plant needs 50 % there, which that curve gives only at 70.6 % of the stick.

## 7. Motor heat
- **Winding resistance** (published): 38–43 mΩ for 3115 900 KV [S6], [S8], [S9] and 46 mΩ for the Flash Hobby ([L4], `drone.json`); 67 mΩ for the 640 KV.
  - Copper's resistance rises **0.393 % per K** (published, IEC 60028 annealed copper).
  - A winding at 120 °C has 1.39 times its 20 °C resistance; at 180 °C, 1.63 times.
- **Thermal resistance and time constant:** **not published for this class.**
  - The one measured study found [S17] tested four outrunners in Reynolds-matched flow. Steady state came "on the order of minutes". The cooling depends most on the motor's aspect ratio and its own rotation, then on the free stream.
  - It gives no K/W.
- **Derived estimate for a 3115:**
  - **Heat capacity about 55 J/K.** The mass split is assumed: copper 22 g, stator iron 38 g, magnets 14 g, back iron 12 g, aluminium bell 13 g, shaft and bearings 13 g. The specific heats are published: 385, 460, 440, 460, 900, 460 J/(kg·K).
  - **Of that, about 26 J/K is the winding and its stator:** the part that heats first.
  - **Convection:** the bell turns at about 17 m/s at hover. A cylinder correlation gives h ≈ 90 W/(m²·K) (derived). Over the can and its vented inside, about 0.008 m² (assumed), that is **R_th ≈ 1–2 K/W**.
  - **Time constant τ ≈ 1–2 min** (derived).
- **At hover** (5.66 kg, 20 A a motor), derived:
  - copper 17 W plus the no-load loss of about 15 W (1.4 A at 10.6 V of back-EMF): **about 32 W**;
  - **a steady rise of 30–65 K**, so a 55–90 °C winding on a 25 °C day;
  - the hover's shaft power, 200 W a motor at 1.7 kg of cargo and 270 W at 3 kg, is **65–90 % of Hobbywing's 300 W rated output** for its 3115 900 KV [S9]: a heavy hover runs these motors near their continuous rating.
- **Limits** (published):
  - **Enamel:** 220 °C wire on Hobbywing's 3115 [S9]; the stator's coating is rated 180 °C on some Hobbywing motors (read through a search).
  - **Magnets:** maximum working temperature by grade suffix: none 80 °C, M 100, H 120, SH 150, UH 180 °C [S16].
    - Hobbywing's 3115 names plain **N52**, which is 80 °C. GEPRC, BrotherHobby and Foxeer name **N52H**, 120 °C (`drone.json`).
    - Heat lowers the coercivity 0.40–0.65 % per K, several times faster than the remanence [S16].
    - Past the grade's limit the loss is partly irreversible. The motor's KV rises and its torque per amp falls, so it draws more current for the same thrust: a runaway (derived).
- **Grinding** (derived, from §8.3's torque):
  - **The current:** an extra 0.5 N·m of drag is +47 A over the hover's 20 A.
  - **Copper loss:** about 70² × 0.046 × 1.2 ≈ 270 W.
  - **Heating:** the winding and stator at 26 J/K, near-adiabatic over seconds, rise **about 10 K/s**; the whole motor at 55 J/K about 5 K/s. From 70 °C the winding reaches the enamel's 180–220 °C in **about 10–30 s**. The magnets, on the turning bell, lag behind it and pass N52H's 120 °C later.
  - The ESC's FETs see 70 A against the BLS 60A's 60 A continuous and 80 A for 10 s (`drone.json`).
  - "Pretty soon" is seconds to tens of seconds, depending on how hard the prop is held.
- **ESC behaviour** (published):
  - **BLHeli_S** [S12], the class's ESC (D-069):
    - temperature protection is on by default at its 140 °C setting (choices 80–140 °C in 10 °C steps);
    - it then limits power to 192, 128, 64 and 0 of 255 in half-steps above, about 75 / 50 / 25 / 0 %;
    - it has **no current sensing**;
    - a zero-cross timeout drops it out of run mode, and a stall counter adds a start boost on each failed start.
  - **Bluejay 0.21** [S13]: temperature protection **off by default**, because it "has effectively not been working"; the maximum startup power is enforced to protect stuck motors.
  - **BLHeli_32** (its manual, read through a search): temperature protection cuts power to 25 % at about 15 °C over its threshold; current protection is opt-in.
  - **AM32** [S14], secondary: an adjustable temperature limit and current limit (both commonly off on quads), stuck-rotor protection (on) that stops driving a stuck motor, and stall protection (for crawlers).
- **The order of failure** for a motor that keeps being driven while its prop grinds (derived):
  1. the magnets weaken (past 80–120 °C);
  2. the current rises;
  3. the enamel breaks down (180–220 °C), shorting turns;
  4. the motor desyncs, stutters or stops, or the ESC's FETs fail first under a hard stall.
  - With BLHeli_S, nothing on the ESC limits the current before that. Its MCU's temperature step cuts power only once the ESC itself passes about 140 °C.

## 8. Props

### 8.1 Material and mass
- **Material:** the class's props are **glass-fibre reinforced nylon** (HQ MacroQuad 10x5x3, 23.3 g, hub Ø18 × 9.1 mm [S10]). The sim's PA66-GF30 data stays (`drone.json`, BASF's conditioned values).
- **One blade of the sim's prop** (derived from `drone.json`'s blade geometry, which sums to its published 16 g):
  - **6.56 g**, its centre of mass at **50.2 mm (0.396 R)**;
  - the hub 2.9 g.
- A three-blade 10x5's blade: (23.3 − about 3.3 g of hub) / 3 ≈ **6.7 g** at about 0.4 R (derived, the hub assumed).

### 8.2 The imbalance when a blade or a tip goes (derived, m·r·ω²)

| What is lost | Mass, radius | At 9500 rpm (the 5.66 kg hover) |
|---|---|---|
| a 5 mm tip | 0.05 g at 124 mm | **5.9 N** |
| a 15 mm tip | 0.15 g at 119 mm | **17.6 N** at 158 Hz, about a third of the drone's weight |
| a 30 mm tip | 0.42 g at 110 mm | 45.5 N |
| **a whole blade** | 6.56 g at 50.2 mm | **326 N**, at 158 Hz |

- **A whole blade gone from a 2-blade prop**, by blade-element momentum theory (derived: uniform inflow, the sim's a = 5.7 and its 17.1° effective pitch at 0.75 R):
  - the rotor's solidity halves (0.10 to 0.05), so its thrust at the same rpm falls to **59 %**;
  - its torque per thrust falls to 79 %;
  - to keep the hover that motor needs **12 350 rpm and 65 % duty** (63 % mixer), against 53 %;
  - its full thrust drops to 3.09 kgf, so the corner keeps 2.2 times its hover share against 2.9.
  - At 12 350 rpm the remaining blade's imbalance is **551 N at 206 Hz**. That is 10 times the drone's weight, a 97 m/s² rigid-body shake.
  - It is a 99 N·m in-plane bending moment at the arm's root, about 160 MPa in a 25 × 6 mm plate (the plate's section assumed).
  - The motor's 685ZZ bearings are rated **276 N static** (`drone.json`, published).
  - **So the corner can still hold the hover in principle.** The vibration is what bites: the gyro and accelerometer, the arm, the bearings and the motor mount.
- **The published account** [S18], IEEE T-RO 2025: a 1.5 kg F450 quad with 920 KV motors and 10x4.5 plastic props, hovering at about 85 Hz.
  - Symmetric tip cuts of 5–40 mm on both blades kept flying: the damaged rotor sped up, and 5 mm a tip cost about 3 % of thrust and torque.
  - **An asymmetric cut, 0 and 15 mm, "resulted in several crashes during maneuvers".** The vibration made the inertial measurements "extremely noisy".
  - In wind the damaged vehicle's flights were cut short.
  - On that quad the 15 mm chip's force is about 5 N at 85 Hz, a third of its weight (derived). On the heavy 10-inch at 158 Hz the same chip is 17.6 N.

### 8.3 Rubbing and grinding: the extra torque (derived; no published measurement found)
- **On the ground:**
  - the drag torque is μ·N·R at the tip;
  - with μ 0.3–0.6 for glass-filled nylon on soil or concrete (**assumed**: no published coefficient found; §10);
  - and a contact force N of 1–15 N (a light touch to a corner's share of the drone's weight).

  | μ | N = 1 N | N = 5 N | N = 15 N |
  |---|---|---|---|
  | 0.3 | 0.04 N·m (+4 A) | 0.19 N·m (+18 A) | 0.57 N·m (+54 A) |
  | 0.6 | 0.08 N·m (+7 A) | 0.38 N·m (+36 A) | 1.14 N·m (+108 A) |

  - The hover's own torque is 0.20 N·m. The motor gives 0.64 N·m at the ESC's 60 A (Kt 0.0106 N·m/A).
  - A firm grind stalls the motor or drives it into the overheating of §7.
  - Each blade strikes the ground twice a revolution: about 300 hits a second at hover rpm.
  - The wear itself is the sim's Rabinowicz rule (`drone.json`'s hardness). No published abrasive wear rate of PA66-GF30 against soil, sand or concrete was found (§10).
- **In grass**, the power goes into each stem's cut and into flinging the cut piece:
  - the cut: 3–14 mJ a green culm ([stem-properties.md](stem-properties.md) §2.2, derived there);
  - the fling: ½·m·v² of a 10 mg piece at a 100 m/s blade speed is about 50 mJ.
  - Sliding at 1 m/s through a sward of 1000–5000 stems per m², a 0.254 m disc meets 250–1300 stems a second.
  - With pieces of 1–10 mg, that is **about 2–80 W a rotor**, a torque of **0.002–0.08 N·m**: 1–40 % of the hover's.
  - Stems that spring back into the disc below the cut are struck again every turn, and this bound leaves them out.

## 9. Verdict: what of the sim is off for "the class the pilot flies"

| Item | The sim | The class | Off by | Confidence |
|---|---|---|---|---|
| **Motor** | 3115 900 KV, 0.11 Ω lumped | 10-inch: 3115 900 KV on 6S (Vyriy published; T-Motor and Hobbywing recommend it with 10x5 three-blade) | **not off** for a 10-inch on 6S; KV × V matches 8S / 640 KV too | high |
| **Prop** | APC 10x4.5MR, 2-blade | the makers' 10x5 three-blade; OTU publishes three-blade; photo T measures 2-blade | **about 6 points of mixer at hover**; 11 % less full thrust than a 10x5x3 | moderate (photo T's blade count stands against the published builds) |
| **Pack** | 6S Li-ion, 20 Ah, 1.76 kg | 6S Li-ion on БЕШКЕТ and ЧУМА (measured); 8S on the OTU batch (measured); the class's published builds fly 6S3P 12–15 Ah, about 1.25 kg | voltage **not off**; mass about **0.5 kg heavy** against the published builds (D-069) | high on voltage, moderate on mass |
| **Mass** | 3.96 kg empty, full spool; 5.66 kg at 1.7 kg | ОТУ-10: 3.35 ± 0.5 kg empty (derived); the pilot's "loaded about 3.5–4 kg" (P20) | **0.5–0.6 kg heavy** empty | moderate |
| **Hover power** | 50 % at 5.66 kg | 43–46 % for a three-blade 10-inch on 6S at the same mass; 32–36 % at the pilot's 3.5–4 kg | **3–8 points** at equal mass; 14–18 points against the pilot's lighter total | high (published tables, a stated method) |
| **"Lift-off at 26 % power"** | — | ЧУМА, 660 KV on 6S: props of 13–15 inches (derived); ОТУ-20 is a 15-inch (published) | **a different class**: a 10-inch can't lift a fiber drone at 33 % duty | moderate |

- **If the sim stays the 10-inch of photo T**, it is already close to the class. Each of these would move the hover toward the published builds:
  - the class's 10x5 three-blade prop, about −6 points;
  - the class's single 6S3P pack, about −3 points at 1.7 kg (derived: 0.5 kg less, read off §4.1);
  - together the drone with 1.7 kg of cargo would hover near 40–42 % of mixer.
  - None of this reaches 26 %. **The stick's 20–35 % is the curve's job.**
- **If "the class" means ЧУМА and ОТУ-20,** the sim's 10-inch prop is the wrong size for their lift-off numbers. That is a change of the drone, not a tuning, and it needs the pilot's kit facts (§11).

## 10. Sources
**Web:**
- [S1] ОТУ-10 product page, otu-tech.com.ua: https://otu-tech.com.ua/otu10
- [S2] ОТУ-15 product page: https://otu-tech.com.ua/otu15
- [S3] ОТУ-20 product page: https://otu-tech.com.ua/otu20
- [S4] OTU's Li-ion packs: https://otu-tech.com.ua/akumulyatori
- [S5] dev.ua, CHUMA drones by Covenantum (citing the Brave1 listing): https://dev.ua/en/news/drony-chuma-1768478608
- [S6] T-Motor 3115 KV900, spec and C10.5×5×3 table: https://uav-en.tmotor.com/2026/fpv-motor_0126/1338.html
- [S7] T-Motor 4214 KV380 / KV400, C15×8×3 and C13×10×3 tables: https://uav-en.tmotor.com/2026/fpv-motor_0126/1339.html
- [S8] T-Motor Velox V3115, all KVs' tables (LiG Power's listing): https://www.ligpower.com/product/V3115-kv640-fpv-motor.html
- [S9] Hobbywing XRotor 3115: https://www.hobbywing.com/en/products/xrotor3115
- [S10] HQProp MacroQuad 10x5x3 listings (read through a search): https://www.getfpv.com/hqprop-macroquad-10x5x3-3-blade-propeller-set-of-4.html, https://www.readymaderc.com/products/details/86878-hq-macroquad-prop-10x5x3-2ccw-2cw-black-glass-fiber-reinforced-nylon
- [S11] Flash Army, 10-inch fiber drone with a 6S3P pack: https://flasharmy.com.ua/en/fpv-dron-10-z-optikoiu-10km-akb-12000mah; the 20 km coil's 1.85 kg: https://flasharmy.com.ua/en/katushka-optovolokna-20km-astralexpress (read through a search)
- [S12] BLHeli_S source (temperature protection, startup, stall counter): https://raw.githubusercontent.com/bitdump/BLHeli/master/BLHeli_S%20SiLabs/BLHeli_S.asm
- [S13] Bluejay v0.21.0 release notes: https://newreleases.io/project/github/bird-sanctuary/bluejay/release/v0.21.0
- [S14] Oscar Liang, AM32 settings (secondary): https://oscarliang.com/best-am32-settings
- [S15] BLHeli_32 manual, Rev 32.x (read through a search; the PDF's text could not be extracted): https://github.com/bitdump/BLHeli/tree/master/BLHeli_32%20ARM
- [S16] NdFeB grades and temperature suffixes (citing First4magnets): https://rareearthexchanges.com/neodymium-magnet-grades/
- [S17] Heat transfer models and measurements of BLDC motors for small UAS, Aerospace 11(5) 401, 2024: https://doi.org/10.3390/aerospace11050401
- [S18] Propeller damage detection, classification and estimation in multirotor vehicles, IEEE T-RO 41, 2025: https://arxiv.org/abs/2410.05447

**Searched and not found:**
- ЧУМА's size or parts beyond [S5];
- ОТУ's motors and props;
- a published thermal resistance or time constant for a 3115-class motor;
- a friction coefficient or abrasive wear rate of glass-filled nylon on soil or concrete;
- a measured torque of a prop grinding on ground or grass.

**Local (read-only, nothing copied):**
- [L1] FpvPrep's presets and its log of lift-off records (`C:/.dev/FpvPrepConfigurator/presets/`), and its throttle-table code (`fpv.ps1`, `Thr-Table`, `Do-Liftoff`).
- [L2] FpvPrep's saved `diff all` configs of the pilot's drones (FpvPrep's `quads` folders).
- [L3] FpvPrep's notes on the OTU batch's motor check (`C:/FPV_TEST/quads.md`).
- [L4] `assets-src/drone/drone.json`, and [fc-profiles.md](fc-profiles.md) §1–§2d.

## 11. Open: kit facts only the pilot has
1. **ЧУМА:**
   - its prop size and blade count (10, 13 or 15 inch);
   - what it carried at the lift-off at OSD 42 on 12 / 62: cargo, coil and pack.
2. **The OTU20 batch:** its prop size (10 or 15 inch) and its 8S pack's capacity.
3. **Which drone the Svinoriz copies:** photo T's 10-inch two-blade, or the ЧУМА the pilot now flies.
