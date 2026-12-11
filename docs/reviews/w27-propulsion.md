# W27: the class's plant, designed (`w27-pilot-flight` 1.3, first half)

The pilot, after flying model 113: the drone lifts off "at 60+ throttle when in real life it lifts off at 20-35 (based on the drones and cargo weight)". D-171 keeps the Svinoriz a 10-inch and re-pins its propulsion on the heavy class's published benches. This note picks the prop, the motor and the pack with their sources, and works the hover, the full throttle and the lift-off by hand against model 116 and against the class's band. **Design and hand arithmetic only: nothing in the sim or in `drone.json` changed.**

- **Branch:** `unity/physics/physics-integration-2--w27-propulsion`, off the line at 7fd686ac (model 116).
- **The hand numbers:** `python tools/flightbench/handcalc/w27_propulsion.py` prints every table here (§9 holds its output's key lines). It reuses `aero_prop.py`'s data readers, model 116's flown table and D-158's measured line (`docs/reviews/aero-validation/prop.md` 7.5); it flies nothing.
- **The conditions:** a static hover out of ground effect, a full pack (25.2 V open circuit), 1.225 kg/m³ (15 °C, sea level, `drone.json`'s air), the 5.5 % idle. Cargo 0, 1, 1.7, 2 and 3 kg on 3.958 kg (the mass build, the coil full).
- **Labels:** *pilot*, *measured* (a bench, the sim's bench `fb --liftoff-yaw`, or a photo), *published*, *derived* (worked here), *assumed*.
- **Photos** are cited by letter only.

## Verdict

| Part | The pick | Model 116 | Confidence |
|---|---|---|---|
| **Prop** | **Photo T's two blades, on D-158's measured APC Thin Electric 10×5 tables** (`w26-aero-validation` 1.4, unchanged) | APC 10×4.5MR, computed | moderate: no FPV two-blade 10×5 is measured (D-158) |
| **Motor** | the class's **3115 900 KV**; Kv, no-load current, mass and winding unchanged; the chain's resistance **0.11 → 0.096 Ω** (both makers' benches at the hover's rows) | 3115 900 KV, 0.11 Ω (one maker's 80 % row) | high on the motor; ±0.009 Ω (±0.8 point) on the resistance |
| **Pack** | **D-069's two 6S2P packs (6S4P, 20 Ah, 1.76 kg) stand** | the same | high: the pilot's own words |

**What it does** (*derived*):
- **The hover at 1.7 kg is 49.6 % of mixer** against model 116's 49.5 % by hand and 49.8 % on the bench. The measured prop adds 1.5 points and the resistance takes 1.4 off: the lift-off stays where model 116 has it.
- **The class's band is not met.** At 1.7 kg the band is 42.6–45.8 %; the pick sits 3.8–7.0 points above it, and 3.3–8.2 points over 0–3 kg. No real part closes the gap while the prop has T's two blades (§3.3).
- **On the player default curve (100 / 48) the 1.7 kg drone lifts off dry at OSD 31**, inside the pilot's 20–35. It reads OSD 52 on the pilot's own 12 / 12 and 69 on FpvPrep's 12 / 62.
- **The gap is the blade count.** A class three-blade 10×5 on the same motor and pack hovers 1.7 kg at 42.1–43.8 %, at or just under the band's 42.6–45.8. It is not flown: T and PRD-02 fix two blades, D-158 is accepted, and no three-blade 10-inch table with its air density and torque exists in the repository. Choosing it to pass the band would be tuning a part to pass. Photo W shows three blades, so the kit question D-158 names decides it (§3.3).
- **The spec's two scenarios cannot stand as written** (§4.4). The hover band is a three-blade band, which D-159 forbids asserting on a two-blade plant. The lift-off scenario's known-wrong, model 116, also passes (OSD 31).

## 1. The pick

### 1.1 The prop

| Fact | Value | Label |
|---|---|---|
| Photo T | **2 blades** on every motor, 10.0–10.4 inches (`docs/object-sheets/drone.md`, Letter T) | measured |
| Photo W | **3 blades**, 13 % larger than a 10-inch on its frame's scale; the sheet takes W for the legs only and says so ("Not taken: W's 3-blade props") | measured |
| PRD-02, DRN-01 | "10-inch with 2-blade props, as letter T shows them" (D-043) | pilot (through T) |
| D-158 | the prop flown is the class's measured two-blade 10×5: the APC Thin Electric 10×5, its tables built by `w26-aero-validation` 1.4's rule | decided |
| The class's makers | T-Motor recommends C10.5×5×3 for its 3115 900 KV; Hobbywing recommends 9×4×3, 9×5×3, 10×4.5×3 and 10×5×3 on 6S (heavy-quad-propulsion.md [S6], [S9]) | published |
| ОТУ-10 / ОТУ-20 | three-blade props (heavy-quad-propulsion.md §2.2) | published |

**The coefficients at the hover's speeds** (*derived*, §9 section 1):

| | k_T at 9,500 rpm, N/(rad/s)² | κ, m | Source |
|---|---|---|---|
| Model 116 (APC 10×4.5MR, computed) | 1.403e-5 | 0.0144 | APC's PER3 file (published, a computation) |
| **The pick: APC 10×5E, measured line** | **1.361e-5** (−3.0 %) | **0.0154** (+7 %) | UIUC volume 1 and Scorpion's rows, by prop.md 7.5's rule (measured, derived between) |
| 10×5 of unpublished blade count (Flash Hobby's FH1050) | 1.547e-5 at its 50 % row | not measured | flash-hobby-a3115 (measured, no density) |
| 3-blade (a): HQ1050-3 on the T-Motor V3115 | 2.07e-5 | 0.0178 | the V3115's 50 % row at 24 V, as heavy-quad-propulsion.md §4.3 reads it (published; not in the repository's data) |
| 3-blade (b): HQ 10×5×3 on Flash Hobby's bench | 1.886e-5 | 0.0175 | k_T from its 50 % row (measured, no density); κ from T-Motor's C10.5×5×3 torque at 50 %, 0.0183 m × 10/10.5 (derived) |

**The sim flies T's two blades on the 10×5E tables. Why:**
1. **The copy is T** (D-028, D-043, PRD-02, DRN-01), and D-158 decided the tables. The 3-blade evidence is the published builds and photo W, not the drone the Svinoriz copies.
2. **The two-blade has a measured table:** static, advancing and geometry, with its density and torque. The three-blade readings above come from benches with no air density, and one of them borrows a 10.5-inch prop's torque. By D-159 such rows are reported, never asserted.
3. **Picking the three-blade because it meets the band would be tuning a part to pass.**

**What it costs, and what would change it:**
- Three blades take **5.8–7.5 points** off the 1.7 kg hover on the same motor and pack (*derived*, §2.1). That is D-171's "about 6 points".
- D-158's kit question closes it, now with photo W in hand. Show the pilot T's and W's crops side by side, and ask which their 10-inch heavy quads fly, with the name on a blade. A kit question is allowed; a physics question is not.
- If the answer is three, PRD-02 and D-158 are superseded by a D-entry first. Then `w26-aero-validation` 1.3 finds a measured three-blade 10-inch table, and 1.4's rule is re-run on it. That is a separate unit.

**Mass:** the prop stays 16 g (D-158, until the kit question). Two blades stay, and with them the rotor's inertia, the damaged rotor and the blade passage.

### 1.2 The motor

**The class's 10-inch-on-6S motors** (*published*, heavy-quad-propulsion.md §2.5, `drone.json`):

| Motor | Kv | Winding resistance | No-load current | Mass |
|---|---|---|---|---|
| T-Motor 3115 900 KV [S6] | 900 | 42.71 mΩ | 1.4 A at 10 V | 111.2 g with its cable |
| T-Motor Velox V3115 900 KV [S8] | 900 | 38.08 mΩ | 1.57 A at 10 V | not read |
| Hobbywing XRotor 3115 900 KV [S9] | 900 | 41 mΩ | 2.0 A at 24 V | 125 g |
| Flash Hobby Arthur A3115 900 KV | 900 | 46 mΩ | not published | 117 g |
| Surpass Hobby Bat S3115 900 KV (Vyriy 10 Opto's build) | 900 | not published | not published | 112 g |
| Tarot 3115 900 KV (`drone.json`'s mass note) | 900 | not published | not published | 113 g |

- **Kv 900 stays.** Every published 10-inch heavy build and every maker's 10-inch-on-6S recommendation is 900 KV. ЧУМА's 660 KV is a 13–15-inch's (heavy-quad-propulsion.md §4.3). On a 10-inch on 6S a lower Kv raises the hover's duty: about 52.6 % against 49.6 % at 640 KV, even on 8S (the script's section 9c).
- **The no-load current stays 1.4 A** (T-Motor 3115's). It is measured at 10 V, where the motor turns about 8,940 rpm with no load. The 1.7 kg hover turns 9,630 rpm, so the published figure is taken at the hover's own speed (*derived*). Hobbywing's 2.0 A at 24 V is at 21,600 rpm and does not apply.
- **The mass stays 113 g** (the class: 111–125 g).
- **The winding stays 0.046 Ω** (Flash Hobby's), inside the class's 38–46 mΩ. Only this share heats; Hobbywing's 41 mΩ would make the motor 11 % cooler at the same current.

**The chain's resistance is re-pinned.** `resistance_ohm` is the DC model's lump: the winding, the ESC, the leads, and the ESC's duty-to-voltage loss (dead time, commutation). It is read off a bench as (d·V − Ke·ω)/(I/d), with the bench's throttle taken as the duty. That is the same assumption the class's band in heavy-quad-propulsion.md §4 rests on, so the sim's motor and the band are read alike.

| Throttle | T-Motor 3115, C10.5×5×3 | Flash Hobby, FH1050 / GF1050 / HQ1050 |
|---|---|---|
| 40 % | 0.0819 Ω | — |
| **50 %** | **0.0850** | **0.1060 / 0.1044 / 0.1017** |
| **60 %** | **0.0903** | **0.1070 / 0.1056 / 0.1041** |
| 70 % | 0.0950 | 0.1077 / 0.1068 / 0.1093 |
| 80 % | 0.1018 | 0.1099 / 0.1097 / 0.1119 |
| 100 % | 0.1224 | 0.1271 / 0.1286 / 0.1347 |

- **The rule, written before the result:**
  1. Take each maker's rows at 50 and 60 %. These are the throttles both tables share inside the hover's duties at 0–3 kg (42–60 %).
  2. Average each maker's rows: T-Motor 0.0877 Ω, Flash Hobby 0.1048 Ω.
  3. Take the mean of the two makers: **0.0962, so 0.096 Ω** (*derived*). The makers' half-spread, ±0.0086 Ω, is ±0.8 point of hover throttle.
- **Model 116's 0.11 Ω is Flash Hobby's 80 % row.** That row is above the hover and from one maker. The second maker's bench, T-Motor's, was never used to set it (`motor-prop.md` 2).
- **The top end stays open.** The 100 % rows imply 0.122–0.135 Ω (dwell unknown, the motor hot), and one lumped number cannot hold both ends. With 0.096 Ω the model's full throttle reads stronger than the benches' (§2.2). This is `motor-prop.md` 6.1's open row, now wider; it is `w26-pid-wobble`'s motor and ESC to weigh.
- **The makers' benches disagree in shape, not only in level.** T-Motor's resistance rises 0.082 → 0.102 Ω from 40 to 80 %, while Flash Hobby's three props stay at 0.102–0.112 Ω. The excess over the winding is the ESC and the drive, and neither bench says how it behaves at low speed (§5, grinding).

### 1.3 The pack

**D-069's 20 Ah double pack stands.** The pilot's own words decide it:
- "different 20k-35k mAh, 6s4p, 6s5p +-" and "a couple of batteries" (*pilot*, `docs/knowledge.md`, `docs/pilot-questions.md`). The 6S4P of 20 Ah is the lightest pack the pilot names.
- Photo T shows two packs (*measured*), and DRN-01 says "two battery packs".
- D-149's label: the drone without cargo is "about 3.8kg" (*pilot*). With the double pack the mass build gives 3.61 kg (the coil half paid out) to 3.95 kg (full). With the class's single 6S3P it would give 3.15–3.50 kg, under the pilot's label.

| Pack | Mass | Energy | Hover time at 1.7 kg | Hover at 1.7 kg (mixer) | Label |
|---|---|---|---|---|---|
| **two 6S2P = 6S4P, 20 Ah (D-069)** | **1.752 kg** (`drone.json` 1.76) | 432 Wh | **21.4 min** | 49.6 % | derived |
| one 6S3P, 15 Ah (the class's published builds) | 1.299 kg | 324 Wh | 18.0 min | 47.5 % | derived |

- **The flight time** is a static hover from a full pack to 10 % charge on `drone.json`'s open-circuit table (*derived*; the 10 % cutoff is *assumed*). The single pack would take 0.45 kg and 2.1 points off the 1.7 kg hover, and 16 % off its hover time.
- **D-171's "the pack's mass (0.5–0.6 kg)" is the gap between the pilot's kit and the published builds,** and the pilot's words win. So it is not part of what closes the lift-off.

## 2. The expected numbers

### 2.1 The hover (static, full pack, 15 °C, sea level)

| Cargo | All up | Model 116, bench (*measured*): mixer / rpm | Model 116, hand: mixer / motor A / bus A | **The pick: mixer / duty / rpm / motor A / bus A / bus V** | 3-blade (a) / (b): mixer |
|---|---|---|---|---|---|
| 0 kg | 3.958 kg | 39.1 / 7,924 | 38.9 / 14.7 / 24.8 | **39.4 / 42.8 / 8,175 / 15.5 / 26.5 / 24.72** | 32.5 / 33.9 |
| 1 kg | 4.958 kg | 45.5 / 8,857 | 45.2 / 17.9 / 34.6 | **45.5 / 48.5 / 9,066 / 19.1 / 37.0 / 24.53** | 38.3 / 39.8 |
| **1.7 kg** | **5.658 kg** | **49.8 / 9,453** | **49.5 / 20.2 / 42.2** | **49.6 / 52.4 / 9,629 / 21.6 / 45.1 / 24.39** | **42.1 / 43.8** |
| 2 kg | 5.958 kg | 51.6 / 9,696 | 51.2 / 21.1 / 45.6 | **51.3 / 54.0 / 9,858 / 22.6 / 48.8 / 24.32** | 43.8 / 45.5 |
| 3 kg | 6.958 kg | 57.4 / 10,462 | 57.1 / 24.4 / 57.9 | **56.9 / 59.2 / 10,577 / 26.2 / 62.0 / 24.08** | 49.2 / 51.0 |

- **The hand model of model 116 sits 0.19–0.35 point under the bench** at every cargo, inside the brief's 0.5. The script exits 1 past 0.5.
  - The bench turns 0.5 % slower and needs 0.3 point more duty. Both point to what the static hand leaves out: 8 s of the hover's winding and magnet heat, and the rotors' interference. The residual is reported, not resolved.
- **The shares at 1.7 kg:** the measured prop +1.47 points, the resistance −1.36, together **+0.11**. The motor current rises 6.9 %, because κ is 7 % higher.
- **The current** is the motor's (each) and the bus's (the four ESCs' input, what a current sensor reads).

### 2.2 Full throttle and the punch

| Plant | Thrust | rpm | A a motor | T/W at 0 / 1 / 1.7 / 2 / 3 kg | Punch at 3 kg |
|---|---|---|---|---|---|
| Model 116 | 14.21 kgf | 14,843 | 47.8 | 3.59 / 2.87 / 2.51 / 2.39 / 2.04 | 1.04 g |
| D-158's prop, 0.11 Ω (`motor-prop.md` 6.3) | 13.44 kgf | 14,608 | 49.3 | 3.40 / 2.71 / 2.38 / 2.26 / 1.93 | 0.93 g |
| **The pick (0.096 Ω)** | **14.03 kgf** | **14,912** | **51.4** | **3.55 / 2.83 / 2.48 / 2.36 / 2.02** | **1.02 g** |
| The pick at the benches' 100 % rows (0.126 Ω) | 12.82 kgf | 14,281 | 47.1 | 3.24 / 2.59 / 2.27 / 2.15 / 1.84 | 0.84 g |

- **The pick's full throttle turns 14,912 rpm,** under the 10×5E's published 15,000 rpm limit (APC: 150,000 / diameter in inches).
- **The punch's true value lies between the pick's row and the 0.126 Ω row.** The benches' full-throttle rows carry an unstated dwell, and the sim's heat model raises the winding's resistance and weakens the magnets on its own as a punch is held.

### 2.3 The lift-off

**The ground's share** (*derived*): the lift-off off the floor needs 0.975–0.993 of the out-of-ground-effect thrust. This is read from model 116's measured lift-off and hover duties (`fb --liftoff-yaw` §3a): 0.992, 0.993, 0.975, 0.973 and 0.979 at 0, 1, 1.7, 2 and 3 kg. It is the cushion and the legs' unloading, set by the rotors' height, not by the prop, so it is carried over to the pick.

**The wet hold** is 8–16 N on the legs (*measured*, `w27-liftoff-yaw.md` 3b, D-171), added to the weight.

**The pick's lift-off,** as mixer %, then stick % / OSD on each curve (the OSD is Betaflight's throttle number, which the pilot reads):

| Cargo | Ground | Mixer | 100 / 48 (player default) | 12 / 12 (the pilot's save) | 12 / 62 (FpvPrep's 4UMA) |
|---|---|---|---|---|---|
| 0 kg | dry | 39.2 | 27.5 / **23** | 45.4 / 42 | 62.4 / 60 |
| 1 kg | dry | 45.3 | 31.9 / **28** | 51.6 / 49 | 68.0 / 66 |
| **1.7 kg** | **dry** | **48.8** | **34.6 / 31** | **55.1 / 52** | **71.2 / 69** |
| 1.7 kg | wet 8 N | 53.3 | 38.4 / **35** | 59.7 / 57 | 74.4 / 73 |
| 1.7 kg | wet 16 N | 57.7 | 42.2 / 39 | 63.9 / 62 | 77.4 / 76 |
| 2 kg | dry | 50.4 | 36.0 / **32** | 56.7 / 54 | 72.4 / 70 |
| 3 kg | dry | 56.1 | 40.8 / 37 | 62.4 / 60 | 76.3 / 75 |
| 3 kg | wet 16 N | 65.3 | 49.8 / 47 | 70.9 / 69 | 82.4 / 81 |

- **Model 116's rows are the same within 0.5 point of mixer and 1 of OSD at every cargo.** The script prints both, plus every cargo's wet rows. Model 116's 1.7 kg dry row matches the bench: 34.5 / 31, 55.0 / 52, 71.1 / 69, against the bench's 34.6 / 31, 55.2 / 52, 71.3 / 69.
- **On the builders' curves of the pilot's real drones,** at 1.7 kg dry (heavy-quad-propulsion.md §6):

  | Curve | Stick % | OSD |
  |---|---|---|
  | 4UMA O25, 100 / 70 | 29.3 | **25** |
  | 4UMA O20, 100 / 25 | 42.3 | 39 |
  | БЕШКЕТ 10Х4, 100 / 100 | 24.0 | 19 |
  | БЕШКЕТ10Х8, 100 / 75 | 28.3 | **24** |
  | OTU, 50 / 0 | 51.3 | 48 |

- **The three-blade (a) at 1.7 kg dry:** 41.4 % mixer; OSD 25 on 100 / 48, 44 on 12 / 12, 62 on 12 / 62.

## 3. Against the bands

### 3.1 The hover against the class's band (heavy-quad-propulsion.md §4.1, mixer %)

The band is the three-blade benches on a stiff supply: T-Motor's C10.5×5×3 at 22.2 V, and the V3115's HQ1050-3 at 24 V (900 KV) and 32 V (640 KV). The script re-derives T-Motor's column from the repository's rows by the note's method, within 0.1 point.

| Cargo | Band as written | The band at the pick's bus volts | Model 116 | **The pick** | FH1050 (blades not published) | 3-blade (a) / (b) | **The pick over the band** |
|---|---|---|---|---|---|---|---|
| 0 kg | 34.2–36.1 | 31.8–33.0 | 38.9 | **39.4** | 36.5 | 32.5 / 33.9 | +3.3 to +5.2 |
| 1 kg | 39.3–42.0 | 37.5–38.3 | 45.2 | **45.5** | 42.6 | 38.3 / 39.8 | +3.5 to +6.2 |
| **1.7 kg** | **42.6–45.8** | 41.2–41.8 | 49.5 | **49.6** | 46.7 | 42.1 / 43.8 | **+3.8 to +7.0** |
| 2 kg | 44.0–47.5 | 42.8–43.3 | 51.2 | **51.3** | 48.4 | 43.8 / 45.5 | +3.8 to +7.3 |
| 3 kg | 48.7–53.3 | 48.5–48.7 | 57.1 | **56.9** | 54.1 | 49.2 / 51.0 | +3.6 to +8.2 |

- **"At the pick's bus volts"** restates the 900 KV benches at the voltage the pick hovers on (each bench's duty times its volts, over the pick's bus volts; *derived*). T-Motor's 22.2 V bench is 2.2 V under the pick's hover bus (24.4 V), so the band as written is lenient by up to 4.6 points.
- **The class's three-blade on the pick's motor and pack lands at or just under the band as written** (42.1–43.8 at 1.7 kg), and 0.3–2.6 points over it restated. The prop is nearly the whole gap; the rest is within the three-blade readings' spread (they have no air density).
- **The one recorded lift-off of a loaded heavy quad** (*pilot*, fc-profiles.md §3) was about **62 % motor power**, on a builder's 100 / 100 curve: about 31 % of its stick. Its size, cargo and props are not known. The pick's 49–57 % at 1.7–3 kg sits below it, not above it.

### 3.2 The lift-off against the pilot's 20–35 (the OSD)
- **On the player default 100 / 48, dry, it is inside up to 2 kg:** OSD 23, 28, 31 and 32 at 0, 1, 1.7 and 2 kg. At 3 kg it is 37.
- **On the wet hold at 1.7 kg** it is OSD 35 at 8 N and 39 at 16 N.
- **On three of the five builders' curves of the pilot's drones** it is inside or just under: OSD 25, 19 and 24. On 4UMA O20's 100 / 25 it is 39, and on OTU's 50 / 0 it is 48.
- **On the pilot's 12 / 12 it is OSD 52 dry and 57–62 wet.** With the quick stick's +6 (`w27-liftoff-yaw.md` 3d), that is the "60+" again.
- **No 10-inch of the class lifts 1.7 kg at OSD 20–35 on 12 / 12.** That curve is nearly linear, so OSD 20–35 is 19–32 % of power. Only the 13–15-inch class gives that (heavy-quad-propulsion.md §4.3, ЧУМА's 26 %). The pilot's "20–35" is the stick on their builders' `thr_mid 100` curves, as D-171 reads it.

### 3.3 What cannot be met, plainly
- **The class's hover band cannot be met with photo T's two blades by any real part of the class.**
  - The pick is 3.8–7.0 points over it at 1.7 kg.
  - The most favourable 10×5 with any published row, Flash Hobby's FH1050 (+14 % thrust per rpm², blade count unknown), would still sit 0.9–4.1 points over at 1.7 kg.
  - A lower resistance than the benches' is not real. A lighter pack is not the pilot's. A higher-Kv motor on 6S is not the class's.
- **Nothing is tuned to pass.** The resistance moved by a rule written before its result, and the result moved the hover by −1.4 points, which the measured prop's +1.5 cancels.
- **The band is met only with the class's three-blade props:** photo W's, OTU's, the makers' recommendation. That is the kit question of §1.1, and a decision.
- **The 20–35 % stick is met on the builders' curves** (§3.2), and not on 12 / 12 by any 10-inch.

## 4. The build list for the next unit

### 4.1 `assets-src/drone/drone.json`

| Field | Today | New | Label and note |
|---|---|---|---|
| `props.*` tables (`k_t_n_per_rad2_s2`, `kappa_m`, `reference_rpm`, `pitch_m`, `static_*`, `inflow_*`) | APC 10×4.5MR, computed | **as `w26-aero-validation` 1.4 builds them** (D-158): 1.347e-5 and 0.0154 at 9,000 rpm, `pitch_m` 0.127 | as that task's rule table labels each part |
| `props.blades` | 2 | **2** (unchanged) | measured (T) |
| `motors[0..3].resistance_ohm` | 0.11, derived | **0.096** | **derived**: the two makers' benches with the throttle taken as the duty, each maker's rows at 50 and 60 % (T-Motor 3115 on C10.5×5×3: 0.0850, 0.0903; Flash Hobby A3115 on FH1050, GF1050, HQ1050: 0.1017–0.1070), each maker averaged (0.0877, 0.1048), then the two (0.0962); ±0.0086 the makers' half-spread (±0.8 point of hover throttle); the 100 % rows imply 0.122–0.135 (the top end open, `motor-prop.md` 6.1); 0.11 was Flash Hobby's 80 % row |
| `motors[*].kv_rpm_per_v`, `no_load_current_a`, `internals.winding_resistance_ohm`; `parts` motor mass | 900, 1.4, 0.046, 0.113 | unchanged | the no-load current's note may add: T-Motor's 1.4 A at 10 V is measured at about 8,940 rpm, the hover's speed |
| `packs`, `parts` pack masses | 2 × 6S2P, 0.88 kg each | **unchanged** | the pack's note may add: the pilot's 20–35 Ah and D-149's 3.8 kg label hold it against the published single 6S3P |
| `parts` prop mass | 0.016 | unchanged (D-158) | |

- `DroneSpec`'s check that `winding_resistance_ohm` is below `resistance_ohm` holds: 0.046 < 0.096.

### 4.2 Which `w26-aero-validation` tasks come first
1. **1.1, the bench mode** (bit-identical).
2. **1.2 (the prop case) and 1.7 (the motor-prop case), both on model 116** (bit-identical). Each prints its known-wrong failing.
   - 1.7's duty and supply-current columns move with the resistance. T-Motor's own rows read 0.082–0.102 Ω from 40 to 80 % (§1.2), so 0.096 sits nearer them than 0.11 does; the case is re-run at 0.096 before 1.4 lands, and its 0.046 Ω known-wrong must still fail.
3. **1.4, the measured tables, with the resistance in the same physics change.** That is one model number and one golden audit.
   - **1.4 comes after 1.2 and 1.3,** by the change's order line. 1.3 reads the Ohio State curve (1.4's hold-out for the inflow table), Brandt's thesis and APC's PE0 geometry archive; the archive is a download the orchestrator approves with its name and size.
   - **1.4's "expected moves" line changes with the resistance.** It reads, from `motor-prop.md` 6.2 and 6.3 at 0.11 Ω: the hover's duty +1.4 points, its current +9–10 %, full thrust −5.5 %. With 0.096 Ω in the same change it is, at 1.7 kg against model 116 (§2.1, §2.2): the duty +0.2 point, the bus current +6.9 % (the motor's own current is +6.9 % at either resistance), full thrust −1.3 %. The thrust at J 0.17 (+13 %) does not depend on it.
4. **1.8, the hover and punch table, after 1.4 and 1.7.** Its literals are **this note's "pick" columns** (§2.1, §2.2), not `motor-prop.md` 6.2's "corrected" ones, which carry 0.11 Ω. `motor-prop.md` 6.2 and 6.3 are re-printed by the case (as 1.8 says).

### 4.3 What moves, and why

**Every powered golden moves** (TST-02, each audited alone): the powered, rain, storm, contact, range and tether flights. The tumble (unpowered) does not. The causes, each with its size at 1.7 kg (*derived*, this note and `prop.md` 7):

| Cause | Size |
|---|---|
| The hover's rotor speed | +1.4 % (9,497 → 9,629 rpm) |
| The hover's current | +6.9 % (κ +7 %) |
| The duty | +0.2 point |
| Full thrust | −1.3 % |
| The thrust at J 0.17 (the cruise) | up 13 % at one rotor speed |
| The rotors' heave damping near the hover | about 0.6 of today's |
| The motor's time constant | −13 % (§5) |

**The historical reproductions** (`GoldenFlightTests`' `With…EachGoldenIsModelNN` family) read today's `drone.json`. Each needs model 116's plant put back, the APC 10×4.5MR table and 0.11 Ω, through a `WithModel116Plant(DroneSpec)` like `WithModel22Drone`. Otherwise each turns red and enters `known-red.txt` with its reason.

**Test literals likely to move** (to be listed by hand with their new values when they do):
- `DroneSpecTests` (k_T, κ, the resistance);
- the lift-off and hover tests;
- `HeatTests` (the hover's current);
- the shake and punch scenarios (`ShakeScenario`, `--shake`, `--pitch-back`, since both ride on the tables, as 1.4 says);
- `FlightControllerTests`' plant-dependent checks;
- the PID-wobble cases (the loop's plant, §5).

### 4.4 The spec's scenarios (suggestions for the orchestrator; the spec is not edited here)
1. **"The hover at each cargo"** asserts the mixer inside the class's 43–46 % at 5.66 kg. **No two-blade plant of real parts can pass it** (§3.3), and D-159 forbids asserting on rows of another blade count with no air density.
   - Suggested: assert the plant's two legs on their hold-outs (the `prop` and `motor-prop` cases), print the hover beside the class's band as reported context, and pin the hover's literal to this note's 49.6 % ± 0.8 at 1.7 kg (the resistance's spread).
   - If three blades are taken by a D-entry, the band becomes assertable on a measured three-blade table.
2. **"The lift-off on the pilot's curves":** the pick passes it (OSD 31 on 100 / 48 at 1.7 kg dry). **So does model 116 (OSD 31), the scenario's named known-wrong.**
   - Suggested known-wrong: the same plant on the pilot's 12 / 12 (OSD 52), which fails. That shows the band belongs to the builders' curves.
   - Suggested wording: "the OSD's throttle number", not "the stick", for the pilot's 20–35. The stick reads 3.5 points higher.
3. **The 3 kg drone leaves the 20–35 band on 100 / 48** (OSD 37 dry by hand for the pick and model 116 alike; model 116's bench reads 38). The scenario names 1.7 kg only. The pilot's band is "based on the drones and cargo weight", so 3 kg above 35 is not a contradiction. The spec may print it.

## 5. What this changes elsewhere
- **Grinding heat** (`w27-prop-damage.md`, landed on the base during this work; its designs G and E are `w27-pilot-flight` 1.6):
  - At the 1.7 kg hover the winding carries 21.6 A against 20.2 A, so **21.4 W of copper loss against 18.7 W** (+14 %). The motor starts a grind a few kelvin warmer: 2.7 W × 1–2 K/W (heavy-quad-propulsion.md §7's derived thermal resistance).
  - **Design E's hand currents scale as 1/R** (*derived*, the script's section 9a, on design E's own inputs). With 0.096 Ω:
    - the turning grind at 2,000 rpm and stick 0.4 draws **74 A against 65 A** (252 W against 192 W in the winding, +31 %);
    - a held rotor's start floor draws **25.5 A against 22.3 A**.
  - **1.6's proof** reads "the grind's current against the hand's about 64 A". That literal belongs to 0.11 Ω. If 1.4 lands first it becomes about 74 A, or the proof takes R from `drone.json`.
  - **Model 116's unprotected stall at the hover's duty** (116 A at 0.11 Ω, 133 A at 0.096) is design E's known-wrong, not a flown state, once E lands.
  - **For 1.6:** the lump's excess over the winding (0.05 Ω) is the ESC and the drive, and the benches measure it only from 30 % throttle up (§1.2). At the grind's 2,000 rpm and 37–40 % duty the chain's resistance lies between the winding alone (0.046 Ω: 154 A, a bound) and the lump. Neither bench measures it there. It is worth carrying as a named, bounded parameter, not as the hover's lump.
- **Flight time:** a static hover to 10 % charge at 1.7 kg is **21.4 min against model 116's 22.9** (−6.6 %, the prop's κ). The pick reads 36.5, 26.1, 21.4, 19.7 and 15.5 min at 0–3 kg.
  - The class publishes **10–12 min with payload**: ОТУ-10 12 min (its pack not published), Flash Army's 10-inch up to 10 min on 6S3P 15 Ah with up to 2 kg (heavy-quad-propulsion.md §2.2, §2.4). The hand's static hover gives 16.5 min at 2 kg on 15 Ah, about 1.6 times that. Published figures include the climb, the cruise at 60–70 km/h and a reserve, so the factor is a check for A3's cruise power (`w26-aero-validation` 2.1), not a contradiction.
- **The punch:** T/W 2.02 at 3 kg (model 116: 2.04), punch margin 1.02 g. At the benches' full-throttle 0.126 Ω it would be 1.84 and 0.84 g. The truth lies between, by the heat model and the punch's length.
- **The 8S option** (the OTU batch flies 8S; the same 24 cells as 8S3P keep the mass and the energy):
  - **640 KV on 8S hovers like 900 KV on 6S:** 52.6 % against 49.6 % at 1.7 kg. Kv times volts is the same, so it is no lift-off fix.
  - **900 KV on 8S** hovers at 35.7 %. Its full throttle turns 16,870 rpm, past the 10×5E's 15,000 rpm limit, at 66 A a motor on the 8S3P's sag, past the BLS 60A's 60 A continuous (heavy-quad-propulsion.md §4.1 reads 80–110 A on a stiff 30 V). No published build pairs them. Not for the Svinoriz.
- **The loop's plant** (`w26-pid-wobble`, D-165), at the 1 kg hover:
  - Thrust per unit duty is 47.3 N against 45.1 N (+5 %).
  - The motor's time constant is **37.4 ms against 43.0 ms** (−13 %), from the lower resistance (Ke²/R).
  - D-165's phase-crossover wobble should be re-flown on the new plant, as part of 1.4's audit.
- **Yaw** (D-173): κ +7 % gives 7 % more yaw torque per newton of thrust at the same motor spread. D-173's 4UMA yaw step (33 ms t63, half stick) gets a little quicker; its spec band (within 40 ms) is not at risk.
- **The idle** (D-173 gives Calibrate `dshot_idle_value`): at the 4UMA's 9 % the same lift-off duty reads about 1.9 points less mixer, and about 2 less OSD on 12 / 12 (`w27-liftoff-yaw.md` 3d).

## 6. Assumptions and what has no data
- **That the pilot's FPV prop has the APC 10×5E's coefficients** (D-158): ±2 points of hover throttle for each ±10 % of thrust. The FH1050's +14 % bounds the two-blade side at about −2.9 points.
- **The benches' throttle as the ESC's duty** (assumed, as the class's band assumes it): one point of duty moves a row's resistance by about 0.01 Ω (`motor-prop.md` 2).
- **The three-blade readings** come from benches with no stated air density. One borrows a 10.5-inch prop's torque, the other the V3115 rows read in heavy-quad-propulsion.md (not in the repository's data). They are context, never asserted (D-159).
- **The pack's cell resistance** (12 mΩ, assumed in `drone.json`) until `w26-air-and-battery`'s equivalent circuit lands. The bus sags about 0.8 V at the 1.7 kg hover.
- **The ground's share** is model 116's, carried over. The flight time's 10 % cutoff is assumed.
- **The hand model** leaves out the hover's 8 s of motor heat and the rotors' interference: the 0.19–0.35 point it reads under the bench.

## 7. Sources
- **Published:** heavy-quad-propulsion.md [S6] T-Motor 3115 900 KV (its table and specification), [S8] T-Motor Velox V3115 (as read there), [S9] Hobbywing XRotor 3115, [S10] HQProp MacroQuad 10×5×3; APC's speed limits (prop.md 2); the Flash Hobby A3115's specification (`drone.json`, the data file's header).
- **Measured:**
  - `tools/flightbench/data/aero-validation/motor-prop/t-motor-3115-900kv.csv` and `flash-hobby-a3115-900kv.csv` (makers' benches);
  - `prop/uiuc-apce-10x5-static.csv` and `scorpion-apc-10x5e-static.csv` through prop.md 7.5's line;
  - photos T and W (`docs/object-sheets/drone.md`);
  - `fb --liftoff-yaw` at 7fd686ac.
- **Pilot:** `docs/knowledge.md` (the packs), D-149 (the cargo and the 3.8 kg label), D-171, `w27-liftoff-yaw.md` (the curves), fc-profiles.md §3 (FpvPrep's record of 62 %).
- **Decided:** D-028, D-043, D-069, D-149, D-158, D-159, D-171; PRD-02, DRN-01.

## 8. Not done here
- No sim code, no `drone.json` value and no data file changed. No golden moved.
- No download. The next unit's only pending download is `w26-aero-validation` 1.3's APC geometry archive (PE0, apcprop.com's downloads page), which the orchestrator approves with its name and size.

## 9. Proof

```
python tools/flightbench/handcalc/w27_propulsion.py     # exit 0; key lines:
   0.0 kg  3.958 kg   bench 39.1 / hand 38.91  (-0.19)   rpm 7924 / 7965   pack V 24.74 / 24.75
   1.0 kg  4.958 kg   bench 45.5 / hand 45.24  (-0.26)   rpm 8857 / 8900   pack V 24.56 / 24.58
   1.7 kg  5.658 kg   bench 49.8 / hand 49.47  (-0.33)   rpm 9453 / 9497   pack V 24.42 / 24.44
   2.0 kg  5.958 kg   bench 51.6 / hand 51.25  (-0.35)   rpm 9696 / 9741   pack V 24.35 / 24.38
   3.0 kg  6.958 kg   bench 57.4 / hand 57.06  (-0.34)   rpm 10462 / 10509   pack V 24.12 / 24.16
   the rows at 50 % and 60 %: T-Motor 3115 0.0877; Flash Hobby A3115 0.1048; their mean 0.0962: R = 0.096 ohm (model 116: 0.11); the makers' half-spread 0.0086 ohm
   at 1.7 kg the shares: the measured prop +1.47 points, R 0.11 -> 0.096 ohm -1.36, together +0.11; the motor current +6.9 %; R's half-spread (0.0086 ohm) is +-0.8 points
   the pick: 10x5E, 0.096 ohm: 14.03 kgf, 14912 rpm, 51.4 A a motor; T/W 0.0 kg 3.55, 1.0 kg 2.83, 1.7 kg 2.48, 2.0 kg 2.36, 3.0 kg 2.02; punch at 3 kg 1.02 g
   check of the note's method on T-Motor's rows (sqrt-thrust interpolation, throttle as duty): 0.0 kg 36.1 (note 36.1), 1.0 kg 42.0 (note 42.0), 1.7 kg 45.8 (note 45.8), 2.0 kg 47.4 (note 47.5), 3.0 kg 53.3 (note 53.3)

dotnet run -c Release --project tools/flightbench -- --liftoff-yaw     # exit 0; section 3a:
| Bottle | All up, kg | T/W | Hover: mixer / duty / rpm / pack V | Lift-off: mixer / duty | the pilot's 12 / 12: lift-off stick / OSD, hover OSD | 4UMA's 12 / 62: lift-off stick / OSD, hover OSD | the player default 100 / 48: lift-off stick / OSD, hover OSD | Rotors on the ground at 4UMA's lift-off command: kgf / duty |
| 0.0 kg | 3.958 | 3.58 | 39.1 / 42.5 / 7924 / 24.74 | 39.0 / 42.3 | 45.1 / 42, 42 | 62.2 / 60, 60 | 27.3 / 23, 23 | 2.07 / 29.7 |
| 1.0 kg | 4.958 | 2.86 | 45.5 / 48.5 / 8857 / 24.56 | 45.3 / 48.3 | 51.6 / 48, 49 | 68.0 / 66, 66 | 31.9 / 28, 28 | 2.07 / 29.7 |
| 1.7 kg | 5.658 | 2.50 | 49.8 / 52.5 / 9453 / 24.42 | 48.8 / 51.7 | 55.2 / 52, 53 | 71.3 / 69, 70 | 34.6 / 31, 32 | 2.07 / 29.7 |
| 2.0 kg | 5.958 | 2.38 | 51.6 / 54.2 / 9696 / 24.35 | 50.6 / 53.3 | 57.0 / 54, 55 | 72.5 / 71, 71 | 36.2 / 32, 33 | 2.07 / 29.7 |
| 3.0 kg | 6.958 | 2.04 | 57.4 / 59.7 / 10462 / 24.12 | 56.5 / 58.9 | 62.8 / 60, 61 | 76.5 / 75, 75 | 41.2 / 38, 38 | 2.07 / 29.7 |
```
