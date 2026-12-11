# W27: the drone's response to gusts

The pilot's w27 flight feedback (P53): the wind is nice, but they expected **a little more responsiveness to the gusts**, heavy cargo drone and heavy motors notwithstanding. Ledger P31 says the same in kind: the nose may lift a little **suddenly**, and turn in yaw. This is the physics engineer's diagnosis, link by link: is the response too weak, missing or right, and by how much against what source. Nothing in the sim core changes here; each gap has a design in §5 for the orchestrator's spec.

- **Branch:** `unity/physics/physics-integration-2--w27-gusts`, from the line at `f5f1777f` (model 116).
- **The code:** `flightbench --gusts [seeds]` (`tools/flightbench/GustsCase.cs`) prints every table here; `unity/Packages/com.fpv450.sim/Tests/GustScenario.cs` flies them; `GustTests.cs` holds the computable expectations, each with a known-wrong that fails it. No hook was added to the sim core.
- **The flight:** the pilot's saved setup: the repository's drone with **1.7 kg of cargo, legs on, the coil full: 5.658 kg**, inertia roll / pitch / yaw 0.0548 / 0.0628 / 0.0647 kg·m² (derived, the mass build); the builder's PIDs (D-166) on the pilot's rates (roll and pitch 5 / 22 / 45, yaw 8 / 24 / 20, thr_mid 12, thr_expo 12); every law the player flies (FlightSession's). The hover's rotors turn 9,485 rpm at 13.84 N each.
- **The pilot in the sim** is the closed-loop robot (`SimPilot`: position or velocity hold, no delay). "Sticks frozen" holds the last stick at the gust, so the flight controller corrects alone. "Open loop" is the rigid body's ½(M/I)t² on the flown moment.
- **Labels:** *flown* (the sim's output), *derived* (computed here from a stated form), *published* (a source's value, recalled, not re-read in this task), *assumed* (a named constant), *pilot*, *measured* (K§8's footage readings).

## 1. Verdict

**No link is too weak by a law or a parameter off its source.** Everything the code does matches its own laws (flown against the hand's sum: 0.1 %) and the textbook's (blowback +15 %, updraft lift +4 %). The loop is Betaflight's at the builder's PIDs. The field's σ, its spatial scales and the per-rotor gradient match the surface layer's laws and von Kármán's. Against the footage (K§8.6, re-graded on model 116) roll is inside its band, and pitch is 34 % low with the harness's pilot.

**Two laws are missing from the wind field.** Neither is a gain.

1. **The gusts are Gaussian, so there are no jolts** (§5, design 2). The air's increment over the arms' spacing has kurtosis 2.82 (flown, field alone). The published surface layer gives at least 3.3 (about 3.5). The footage's open-field pitch comes in isolated jolts (kurtosis 3.85, measured), and the harness's pitch reads 2.78 (T9b FAIL). This is the pilot's "suddenly", and most likely what they call "a little more responsiveness". At the same RMS, an intermittent field gives the 3σ kicks about **3× as often**, and inside a burst about 1.4× the RMS (derived, §4).
2. **Near the ground the gusts pass too fast** (§5, design 1). Every height's eddies travel at the 35 m mean (p7c-wind's frozen drift). At 3 m that is 1.76× the local mean, and the integral time reads 0.45 of L(z)/U(z) (flown, field alone; band 0.75–1.25). Built right, it makes the wobble near the ground **calmer, not livelier**: the u-driven pitch residual at 3 m falls to 0.85×, and at 15 m to 0.95× (derived, §4). It moves the opposite way to the pilot's wish, and it is still physics.

**What the pilot feels today** (flown, 4 seeds, plain Severe, hovering at 3 m):
- 0.35° of residual wobble in roll and pitch, 0.14° in yaw;
- about 2° of drift in attitude in 1 s with the sticks still;
- rate peaks of 13°/s, and 0.10° of camera turn per PAL field (0.7 px).

The storm's bursts double all of it. A single 2σ gust (3 m/s) tips the loaded drone 2° and pushes it 1.9 m in 3 s if nobody corrects. §4 has the table.

## 2. Measurements

### 2.1 A gust step (`--gusts`, first table)

A uniform 3 m/s step (about 2σ_u of Severe; its ramp 10 ms, assumed) at 10 m, against the same flight without it on the same seed. The sim is deterministic, so the difference is the gust's response alone. The moment is the air's (`StepTrace.AeroMoment`), over the 5 ms after the ramp. Per m/s it is a third of the table's value.

| State, gust | Air moment, flown | Hand: hubs + H + drag | Hubs' share | Frozen sticks: angle at 0.25 s / max over 2 s | Open loop at 0.25 s | Drift / heave in 3 s |
|---|---|---|---|---|---|---|
| hover, head | pitch 0.246 N·m up | 0.246 (0.231 + 0.023 − 0.008) | 94 % | 1.24° / 2.08° | 9.2° | 1.85 m / 0.43 m |
| hover, side | roll 0.239 | 0.239 (0.231 + 0.023 − 0.016) | 97 % | 1.16° / 2.01° | 10.3° | 1.87 m / 0.44 m |
| hover, up | — | heave +2.89 N (rotors 2.50, body 0.39) | — | — | — | 0.01 m / 2.21 m |
| 6 m/s crosswind, side | roll 0.094 | 0.097 (0.154 + 0.023 − 0.080) | 164 % | 0.78° / 1.28° | 6.4° | 2.34 m / 1.39 m |
| 10 m/s cruise, head | pitch 0.042 | 0.049 (0.084 + 0.022 − 0.057) | 200 % | 0.58° / 0.93° | 4.0° | 2.13 m / 1.38 m |
| 10 m/s cruise, side | roll 0.152 | 0.153 (0.170 + 0.022 − 0.040) | 112 % | 0.72° / 1.23° | 6.3° | 1.96 m / 0.18 m |

- **The hand's sum** is the code's own laws, each isolated rotor at its trimmed speed (GustScenario.Hand). At the hover it matches to 0.1 %. In cruise it is 12–16 % off, from the rotors in each other's wake: the hand's rotors are isolated, and the flown rear rotors' flapping takes their front neighbours' wake as its inflow.
- **The net moment exceeds the air's** because the rotors in each other's wake (Interference) add 0.08–0.10 N·m: a head gust blows the front wakes onto the rear discs, and the tail drops. Without Interference the hover's head gust tips 1.60° instead of 2.08°.
- **Each law switched off in turn** (flown, hover head gust):
  - without the flapping the pitch is 0.62° and the rate 2.9°/s, against 2.08° and 10.2°/s;
  - without the H-force, 1.99°;
  - without drag, 2.14°;
  - without the edgewise thrust, 2.07°.

  **The rotors' blowback carries the response.**
- **With the pilot holding**, the robot counter-pitches: −1.19° and 0.22 m of drift.

### 2.2 The rate loop (`--gusts`, second table)

LoopScenario's map at this trim (D-165's tool): crossover 6.10 Hz roll, 5.26 Hz pitch, 1.36 Hz yaw; phase margin 25.7°, 31.8°, 60.6°; peak of |1/(1 + L)| 2.74, 2.24, 1.13.

The angle that a 1 N·m sinusoidal moment makes, closed loop (open loop in brackets), in degrees:

| f, Hz | 0.1 | 0.25 | 0.5 | 1 | 2 | 4 | 6.5 | 10 |
|---|---|---|---|---|---|---|---|---|
| roll | 7.2 (2,669) | 6.3 (427) | 4.7 (107) | 2.9 (26.7) | 1.8 (6.7) | 1.4 (1.7) | 1.6 (0.63) | 0.54 (0.27) |
| pitch | 7.2 (2,319) | 6.5 (371) | 5.0 (93) | 3.2 (23.2) | 2.0 (5.8) | 1.6 (1.5) | 1.2 (0.55) | 0.40 (0.23) |
| yaw | 22.8 | 23.3 | 24.6 | 19.6 | 5.7 | 1.5 | 0.59 | 0.25 |

- **Below 0.25 Hz the I-term holds the angle**: about 7° per N·m, so a 3 m/s gust's 0.25 N·m settles near 2°, as flown.
- **Above the crossover the loop amplifies**, |S| 2.2–2.7, but the inertia has already taken the moment's angle down to under 1.6°.
- **Yaw's loop barely rejects below 2 Hz.**

### 2.3 Turbulence (`--gusts`, third table)

60 s held, the first 10 s left out, 4 seeds; the mean over the seeds [least–most]:
- **residual:** the footage's, the angle less its Gaussian mean over σ 0.6 s (`wind_stats.py`), so the motion above about 0.27 Hz;
- **1 s hands-off:** the angle's change over 1 s with the sticks frozen, RMS;
- **field turn:** the camera's turn from one PAL field to the next.

| Case | Air at the body (mean; σ u, v, w), m/s | Residual roll / pitch / yaw, ° | Kurtosis roll / pitch | 1 s hands-off roll / pitch, ° | Rate RMS / most, °/s | Field turn RMS, ° (px) |
|---|---|---|---|---|---|---|
| still air (the floor) | 0 | 0.076 / 0.079 / 0.004 | 3.07 / 2.73 | — | 2.3 / 8.1 | 0.059 (0.4) |
| hover 3 m, Severe | 4.40; 1.44, 2.00, 0.65 | 0.35 [0.23–0.59] / 0.34 [0.27–0.45] / 0.14 | 2.84 / 2.82 | 1.68 / 2.15 | 3.9 / 13.6 | 0.104 (0.7) |
| hover 3 m, storm burst | 7.91; 2.65, 2.79, 1.09 | 0.71 / 0.63 / 0.38 | 2.89 / 3.39 | 3.49 / 3.78 | 6.4 / 26.3 | 0.176 (1.1) |
| hover 15 m, Severe | 6.17; 1.43, 2.48, 0.72 | 0.22 / 0.22 / 0.09 | 2.75 / 2.96 | 1.45 / 1.41 | 2.8 / 10.4 | 0.075 (0.5) |
| hover 15 m, storm burst | 12.49; 2.51, 3.01, 1.19 | 0.50 / 0.50 / 0.32 | 2.67 / 3.22 | 2.95 / 3.43 | 4.5 / 16.2 | 0.126 (0.8) |
| cruise 10 m/s at 15 m, Severe | 7.43; 1.42, 2.42, 0.72 | 0.20 / 0.22 / 0.11 | 3.10 / 2.88 | 1.35 / 1.33 | 2.8 / 9.8 | 0.076 (0.5) |
| cruise, storm burst | 11.93; 2.46, 2.91, 1.24 | 0.44 / 0.50 / 0.27 | 2.96 / 2.90 | 2.47 / 2.78 | 4.5 / 17.1 | 0.121 (0.8) |

- **The storm's bursts:** a start second whose 60 s lie wholly in a burst (the storm's slow speed at least the strength plus 5 m/s): 15.2 m/s mean [12.6–18.7].
- **The angles' bands:** at the 3 m hover, 58–65 % of each angle's variance lies at 0.1–0.5 Hz (the pilot's own band). The 2–10 Hz bands are 0.07–0.13°, against the still air's 0.03–0.05°.
- **Each law switched off** (residual pitch, hover 3 m Severe 0.335° / cruise 0.223°):
  - flapping 0.205 / 0.158 (−39 % / −29 %);
  - H-force 0.287 / 0.197;
  - drag 0.293 / 0.183;
  - Interference 0.287 / 0.198;
  - the edgewise thrust 0.325 / 0.205;
  - the own wake and the motors' spreads 0.327 / 0.212.

  **The flapping is the largest single share.** Without drag, the cruise's low band falls from 0.46° to 0.20°: the drag's push sets the robot's speed-hold pitching.

**The belt's lee.** The farmland has no tree belt in the sim on this line (its belts' wakes are W7 1.2, off the line; ledger P30), so no lee was flown on it. The test range's belt is K§8.6's: T3, T7 and T11a below.

### 2.4 The air at each rotor

- **Each hub samples its own air** (FlightCore.Propel → Propulsion.BeginStep). Over the drone the σ of the axial air's front-less-rear difference is:
  - **at 3 m:** 0.444 m/s flown, against von Kármán's 0.405–0.462 (derived: σ_w·√(1 − g(d)) with g von Kármán's transverse correlation at L_w = 0.470·(z − d), d the 0.452 m diagonal; truncated at the field's 0.5 m wave, and not);
  - **at 15 m:** 0.250 flown, against 0.294–0.332.

  **Right**, within 0–25 %.
- **The air's gradient within one disc is not sampled** (a point a hub). Its hub moment is about 3.6·10⁻³ N·m per s⁻¹ of gradient a rotor (derived: (N_b/2)·½ρaΩ∫c·r³dr). The disc-scale eddies that carry it pass at about 30 Hz, where the closed loop's angle is about 0.03° per N·m. That makes about 0.001°: **missing, and negligible**.

### 2.5 K§8.6 re-graded on model 116 (`--wind-harness severe` and its five known-wrongs, `tools/wind/grade_levels.py`)

**13 of 21 targets pass** (D-058: 9 of 21 on model 18).

| Target | Reading, band, footage |
|---|---|
| T0b | spread 0.437 (0.14–0.40), windward 2 of 5 (≥ 4) |
| T2 | 0.184° (0.19–0.38°), footage 0.28° |
| T3 | ratio 1.769 (≥ 1.8) |
| T6d | pitch 0.050 (≤ 0.044) |
| T7 | 26.85/min (7–24), belt share 0.576 (≥ 0.7) |
| T9b | 2.777 (3.3–5.5), footage 3.85 |
| T10a | −0.227 (−0.05 to 0.40) |
| T11a | field 0.817 (0.39–0.81) |

**Known-wrongs that pass their target:**
- T6a with the pose noise;
- T6b without the wake;
- T10b without the belt.

**The harness's own check** (nominal seeds 3 and 4) misses the cruise by −5.2 % and −5.1 % against −5 %, before and after this branch.

**At the pilot's state the pitch residual is not low.** With the robot pilot it reads 0.22–0.34° (§2.3), the footage's 0.28°. T2's miss with the harness's human pilot (0.184°) therefore points at that pilot's pitch hold (D-107's first candidate), not at the drone or the air. This is supported, not proven: the height, the speed and the mass differ.

## 3. The hand physics against the flown

| Quantity | Flown | Hand (form, source) | Ratio |
|---|---|---|---|
| A head gust's air moment at the hover | 0.0820 N·m per m/s | 0.0821, the code's laws summed (GustScenario.Hand) | 1.00 |
| Blowback: the hub moment at the hover | 0.0770 N·m per m/s | 0.0672: Pitt and Peters' skewed-wake first harmonic κ = (15π/32)·tan(χ/2) on a stiff blade, (N_b/2)·½ρaΩ²R⁴·κλᵢ·∫c·x³dx a rotor, four adding (published form, derived) | 1.15 |
| The same with a uniform inflow (known-wrong) | 0.0110 | — | 0.16 |
| An updraft's lift at the hover (1 m/s, inside the table) | 0.318 N a rotor per m/s | 0.306: Padfield's ρA·ΩR·2σaλᵢ/(16λᵢ + σa), σ = 0.0716 thrust-weighted (published form, derived); APC's table slope gives 0.33 | 1.04 |
| The same without the inflow's relief (known-wrong) | — | 0.798 | — |
| A 3 m/s updraft at the hover | 0.21 N a rotor per m/s | 0.31 linear | 0.68: the props' descent branch is held at J −0.05 (2.0 m/s here) by design, where the vortex ring takes over (Propulsion.DescentAdvanceRatioLimit; Johnson's V_z/v_h 0.2) |
| The rotor's inflow lag | — | τ = 0.849/(4λΩ) ≈ 2.6 ms (Pitt and Peters' apparent mass, published form): quasi-steady inflow is right below about 50 Hz | — |
| The H-force | 0.044 N per m/s at 9,000 rpm | blade element, drone.json's derivation (profile drag and the inflow-tilted lift; Johnson) | — |
| σ_u, σ_w | σ_u = 0.164·U_ref | 2.4 and 1.25 u* (Panofsky and Dutton, published), the field's by construction | 1 |
| The along-wind time scale at 3 m | 0.45 of L(z)/U(z) | L(z)/U(z), Taylor at the local mean, Kaimal et al.'s frame (published) | 0.45 (0.57 from the drift, the rest the first-zero estimator's bias: the one-scale field reads 0.88 of its own) |
| The increment's kurtosis at r = 0.32 m, 3 m | 2.82 | 3·(L/r)^0.12 ≈ 3.5 (Anselmet et al. 1984's ζ₄ − 2ζ₂, published; Katul et al. 1994 in the surface layer) | 0.81 |

## 4. The links, sized

| Link | Verdict | Numbers |
|---|---|---|
| The wind field's gusts: σ and spatial scales | right | §3; σ_v at the body exceeds σ_u from the bearing's slow swings (K§8.3's first rule) |
| The wind field's gusts: their timing near the ground | **too fast** (a law, design 1) | 0.45 against 1. Built right, the 3 m u-driven pitch residual falls to 0.85× (0.240° → 0.204°) and at 15 m to 0.95×. Derived: von Kármán's u spectrum through the bench's closed-loop pitch table, a hub moment of 0.082 N·m per m/s, and the residual's high pass |
| The wind field's gusts: their intermittency | **missing** (a law, design 2) | Kurtosis 2.82 against at least 3.3. At the same σ, a field with the footage's 3.85 (as a mixture with 20 % of the time in bursts at 1.44σ, assumed form) gives \|x\| > 3σ 0.77 % of the time against the Gaussian's 0.27 %, **2.9×**. Derived |
| The air at each rotor | right | §2.4; the within-disc gradient is missing and negligible (0.001°) |
| The rotor laws | right | §3. The blowback carries about 60 % of the variance of the hover's turbulent pitch residual and 94 % of a step's moment |
| The body | right | Drag and its centre of pressure (drone.json's silhouettes, derived): the drag opposes the hubs' moment (the CP sits below the CoM) by 3–68 %, and it sets the push (drift). The hull's moment stays off (D-107) |
| The controller | right | §2.2: Betaflight 4.5's loop at the builder's PIDs, as w26's map has it. It takes 87 % of a gust's open-loop angle at 0.25 s (9.2° → 1.24°) |

**What the pilot would see if designs 1 and 2 were built:**
- **The same RMS wobble**, 0.85× near the ground in its u share.
- **Pitch and roll jolts about 3× as often at 3σ.** In plain Severe at 3 m the 3σ residual is 1.0°; inside a burst the local RMS is 1.44× its mean.
- **The camera's largest turns per field** rise from about 0.26° toward 0.36° (derived: the same 1.4× on the peaks).

That is a small change in level and a clear change in character: kicks instead of a smooth wobble.

## 5. Designs (for the orchestrator's spec)

### Design 1: the eddies pass at their height's own mean (Taylor at the local mean)
- **The law.** A sample at height z takes the drift X(t) scaled by the log profile's ratio r(z) = U(z)/U_ref, held at the profile's top, with the cover's taper below it. Each mode's phase becomes φ_m − r(z)·k_m·X(t); Begin keeps k_m·X(t) a mode, and each sample multiplies once a mode. The eddy layers and the canopy's strips (CanopyFlow) take the same ratio.
- **The sources:**
  - Taylor (1938), published;
  - Kaimal et al. (1972), whose spectra in f = n·z/U(z) are a fixed mast's at its own mean (published);
  - the field's own L(z) = 3.132·(z − d), derived from those spectra's inertial range (p7c-wind design 16).

  Large eddies near a wall travel a little faster than the local mean (del Álamo and Jiménez 2009, published). That is a named, assumed ratio of 1.0 for a later check, not part of this design.
- **What it moves:**
  - the integral time at 3 m reads about 0.8 of L/U(z) on the same estimator (inside 0.75–1.25: `GustTests.TheGustsNearTheGroundPassAtTheHeightsOwnMean` turns green);
  - the 3 m u-driven residual falls to 0.85× and the 15 m one to 0.95×;
  - the harness's 20–50 m: r 0.88–1.06, every K§8.6 target within 5 %;
  - the shear tilts the frozen field over time, which is the real sense of it; over a hub's 0.05 m it is nothing.
- **The files:** `Wind/WindField.cs` (Begin's offsets, Turbulence, Scaled, the eddy offsets), `Wind/CanopyFlow.cs`, `WindFieldTests`. Every golden in a pilot's level moves, each audited case by case.

#### Design 1 as written is not to be built (w27-pilot-flight 1.4, measured on the line at db46cc62)

Prototyped and measured before building; nothing of it landed. Field alone, plain Severe, flat ground (flown: `WindField.Turbulence`, the 600 s integral time on seeds 1–4 by GustTests' estimator, the rest on seeds 1–2 at 100 Hz).

| Reading | Model 116 (the reference drift) | Design 1 as written | Convection classes (option a) |
|---|---|---|---|
| Integral time at 3 m over L/U(z) (band 0.75–1.25) | 0.453 | **0.682, fails** | 0.798 |
| σ of the along-wind air's difference, 3.000 m against 3.055 m: first minute / 540–600 s | 0.065 / 0.062; 0.112 / 0.108 m/s | 0.50 / 1.59; 0.90 / 2.00 m/s | 0.068 / 0.061; 0.119 / 0.116 m/s |
| The same for the vertical air | 0.053 / 0.051; 0.067 / 0.068 | 0.55 / 0.77; 0.70 / 0.83 | 0.051 / 0.053; 0.069 / 0.069 |
| Correlation of the along-wind air, 3 m with 5 m / with 10 m (600 s) | 0.675 / 0.284 | 0.008 / −0.014 | 0.551 / 0.168 |
| A point bobbing ±5 cm at 0.5 Hz at 3 m, d(u)/dt RMS: first minute / 540–600 s | 8.9 / 8.2; 16.3 / 12.5 m/s² | 5.3 / 23.6; 10.4 / 39.9 m/s² | 5.2 / 4.8; 9.4 / 7.3 m/s² |
| `Turbulence` a call at 3 m (indicative: this laptop on AC, not a PLT-07 number) | 3.49 µs | 3.87 µs | 6.56 µs |

Flown (`flightbench --gusts`, 4 seeds, 60 s after 10 s): within the first 70 s design 1 as written already moves the drone's air. At the 3 m hover in Severe the front-rear axial difference's kurtosis goes from 2.77 to 3.27 and the air's integral time at the body from 0.90 s to 0.86 s (its target, L/U(z), 1.78 s). In the storm's bursts the diagonals' axial difference goes from 0.434 to 0.692 m/s, and the in-plane front-rear one from 0.606 to 0.975 m/s.

- **The cause (derived).** The phase φ − r(z)·k·X(t) has a vertical gradient −r′(z)·k·X(t), which grows with the drift without bound: X ≈ 9.5 m/s × t in Severe. At 3 m, r′ = 1/((z − d)·ln((z_ref − d)/z₀)) = 0.061 per m, so two points 5.5 cm apart (the hubs of a drone tilted 10°) differ by k·X·0.0034 rad. A 0.5 m eddy decorrelates between them after about 25 m of drift (3 s), and a 10 m eddy after about 470 m (50 s). A point moving vertically at v_z gains an encounter rate k·X(t)·r′·v_z that grows with the flight's time, so the moving drone never sees the slower gusts. Real eddies are not sheared without end: they live a few turnover times (Mann 1994's eddy lifetime, published), which a frozen field lacks. For this reason the frozen boxes of IEC 61400-1 (Mann's and Kaimal's) and of TurbSim are advected at one speed, the hub height's mean (published practice, recalled).
- **The design also missed the plants.** `PlantAirTests.ThePlantsReadTheFlightsField` and `PlantFieldTests.TheTablesAreTheFieldsOwnAir` hold the plants' air to the flight's within 1e-9 m/s. A height-dependent advection needs `WindField.PlantModes` and the GPU port's open-mode phases per band (`PlantField.cs`, `PlantField.compute`: drawn-side files) to follow it.
- **The forms that hold:**
  - **(a) Convection classes (prototyped above).** The open modes run as C independent families (their own phases), each advected rigidly at c_j·U_ref (c_j 0, 0.3, …, 1.2, assumed). A point weights the two families about r(z) by √(1 − a) and √a, a its place between them.
    - Stationary. σ and the scales are exact at every height, and the 3 m integral time passes.
    - 1.9× the open modes' cost a sample, the u correlation over metres lower, and the plants' port as above.
  - **(b) Finite eddy lifetimes (Mann 1994).** The complete form: two staggered renewals a mode, the same 2× cost, a new parameter (Γ), and every height's time spectrum changed.
  - **(c) One convection speed, the drone's height's mean** (the hub-height practice). No added cost, and the drone's own encounter is exact.
    - The field gains state (the convected drift is the body's path's integral), and the plants' thread must read it.
    - A drone at rest (its origin inside the cover) would stop every gust in the world unless the speed is floored.
  - **(d) Defer.** Model 116's reference drift stays, its 1.76× at 3 m documented.
- **Design 2 carries the same flaw.** Its multipliers m_j(x − r·X(t)) shear the same way if r is the sample's own ratio. They are to drift with the field's modes, whichever form design 1 takes.

### Design 2: intermittent gusts (non-Gaussian small scales, variance kept)
- **The law.** A lognormal multiplicative cascade on the field's modes (Kolmogorov 1962's refined similarity). The modes above the integral wavenumber are grouped in octaves. Each octave's amplitudes are multiplied by a positive, frozen multiplier field m_j(x − r·X(t)), drawn once on the seeded stream `wind.cascade` and logged. Each multiplier lives at its parent octave's scale, and the octaves' product carries ln m ~ N(−s²/2, s²) with s² = μ·ln 2 an octave, so ⟨m²⟩ = 1 and σ is unchanged. The multiplier is a bounded perturbation of a named physical parameter (the local dissipation's share), never noise on the pose.
- **Its parameter:** the intermittency exponent **μ = 0.25** (published 0.2–0.3: Anselmet et al. 1984, Frisch 1995). Assumed, named, tunable.
- **Its known-wrong:** μ = 0, the Gaussian field as built.
- **The sources:**
  - Kolmogorov (1962);
  - Anselmet, Gagne, Hopfinger and Antonia (1984), the increments' flatness;
  - Katul, Parlange and Chu (1994), the surface layer's;
  - Mathis, Hutchins and Marusic (2009): the large scales modulate the small ones' amplitude near a wall, which sets the multipliers' coherence along the wind;
  - the footage's T9b, measured.
- **What it moves:**
  - the increment's kurtosis at 0.32 m: 2.82 → about 3.5 (`GustTests.TheGustsAreIntermittentAtTheArmsSpacing` turns green);
  - the harness's T9b toward 3.3–5.5;
  - T1, T2 and T5 unchanged within their noise (σ is kept);
  - T7's events beyond 2σ rise, and the belt's share must be re-read: its rate is already 26.85 against a 24 ceiling, so T7 is the target to watch.
- **The files:** `Wind/WindField.cs` (the modes' amplitude tables a sample), a new `Wind/WindCascade.cs` (its multiplier modes, zero allocations after setup, DetMath only), `WindPreset` (IntermittencyExponent, in the log header), `WindFieldTests`, `GustTests`, the K§8.6 grade. Every golden in a pilot's level moves, each audited case by case.

The two designs are independent. Design 1 is the smaller change and its numbers are firmer; design 2 is the one the pilot will notice.

## 6. Not gaps, and suggestions (outside this branch)

- **The 3 m/s updraft's lift is capped** where the props' descent branch holds at J −0.05 (§3). It is a design choice that hands the descent to the vortex ring. A ring in a sudden updraft needs a few wake transport times to form (R/v_h ≈ 12 ms each), while the hold acts at once. A 2 m/s updraft is a 3σ event at 3 m in Severe and 1.8σ in a storm's burst. **Suggestion:** check the ring's onset lag against the hold when the descent branch is next touched (the lift-off engineer's `--liftoff-yaw` sits beside it). Not a plain bug.
- **The comment on `RotorFlappingSpec`'s H-force** says the thrust's tilt by β₁c is inside it. For these stiff props, β₁c is about 4 % of an articulated blade's ((γ/8)/√((ν² − 1)² + (γ/8)²)), so the tilt's force (about 0.006 N per m/s a rotor at most) is within the H-force's own uncertainty. No change.
- **The yaw residual at the pilot's state is 0.09–0.14°**, against roll's 0.2–0.35°. The yaw loop rejects little below 2 Hz (§2.2), and the gusts' yaw moments are small: 0.002–0.026 N·m for a 3 m/s gust, from the drag's centre of pressure and the rotors' torque in edgewise flow. The harness's T5 (0.59° against the footage's 0.44°) passes; yaw is not a gap here. P31's "turn in yaw" is coupled to the same jolts and should come with design 2.
- **`--scenarios`' still-hover row fails before and after this branch** ("the close hover is never still": 9.5·10⁻⁵ to 3.3·10⁻⁴ rad/s against its 10⁻³ floor). So does `--wind-harness severe`'s cruise check (seeds 3 and 4, −5.2 % and −5.1 %). They are unrelated to gusts and untouched here.
