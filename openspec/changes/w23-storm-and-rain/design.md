# Design: w23-storm-and-rain

## 1.1 The lens's water at speed and its impacts (physics engineer)

D-144, FEED-13. The lens's water stays w21's model (`Runtime/Wind/LensWater.cs`, [w21 design 1.1](../w21-rain-on-camera/design.md)): engine-free, on the published poses once a PAL field, never feeding back. This section changes what an impact leaves, lets a drop's patch differ from its resting cap, and adds evaporation. The drawing side is unchanged: every new state is a drop's `Radius`, `Height` or `Volume`, or a trail point's `Film`, which the feed's optics already draw.

- **Sources:** [lens-drops.md](../../../docs/reference-notes/lens-drops.md) §9–§13 (cited "note §n"), every number labelled there.
- **Hand numbers:** `tools/flightbench/handcalc/lens_water.py` (`storm()`), independent arithmetic, quoted below as "hand".
- **Labels:** pilot / measured / published / derived / assumed / numerical. Every assumed number is a named field of `LensSpec`.

### 1. Evidence: why drops stay today

Two of the pilot's recorded Severe-rain flights of the rain build (model 109) were replayed headless, every step record equal to the log's bit for bit, with the lens stepped on the poses as the app steps it (`flightbench --lens-log <log>`). Measured:

| | Flight A (85 s, 32.6 mm/h) | Flight B (68 s, 17.8 mm/h) |
|---|---|---|
| Speed | 12–14 m/s for 10 s, then under 2 m/s for 60 s | 5–7 m/s for 15 s, then under 2 m/s |
| Drops arrived / merged / shed | 45 / 36 / 1 | 11 / 3 / 1 |
| Water arrived, all of it kept by the impact law | 16.3 mm³ | 1.7 mm³ |
| At speed | 21 merges in 5 s made one drop of 3.5 mm patch radius holding 12 mm³; it slid off | 3 drops, the largest 1.8 mm |
| The last 60 s | the same 7–8 drops, median patch radius 0.30 mm, unchanged through a 331°/s yaw and a 534°/s roll | the same 7 drops |

Each drop's forces against its adhesion, every field (the most each reached, as a share of the adhesion):

| Patch radius | Air's drag | Weight and frame forces | Sliding |
|---|---|---|---|
| under 0.5 mm | 0.01 | 0.08 (A), 0.27 (B) | never |
| 0.5–1 mm | 0.29 | 0.59 | never |
| 1–1.5 mm | 0.38 | 0.79 | never |
| over 1.5 mm | 0.91 | 1.75 | 1.3 % of drop-fields (A) |

So the drops stay for three reasons, in the model's own numbers:
1. **The forces are far below the adhesion for a small drop.** A 0.3 mm drop's weight is 0.6 % of its adhesion, so the frame forces reached 8 % and 27 % of it only in each flight's hardest field (tens of g; derived from the shares). It also lies inside the air's sublayer (its 53 µm height under a layer of 70–140 µm), near the stagnation point, so the air's drag on it is under 1 %.
2. **Nothing else removes water.** A pinned drop keeps its water for the whole flight: no evaporation, and an impact only merges it into the newcomer.
3. **Every impact keeps its whole drop,** even one whose lamella spreads to twice the glass's radius. So speed builds one large drop that covers most of the glass.

### 2. What the published physics gives

| Mechanism | Applies? | What it gives, and its time scale | Label |
|---|---|---|---|
| The air's shear on a pinned drop | yes, already modelled | measured thresholds: a Weber number on the drop's height of 7.5–7.9 on a plate and 2–4 in impinging jets, for surfaces of hysteresis 0.54 and more; smaller drops need more speed, by V^(−1/6) to V^(−1/3). On this glass only drops over about 5 mm³ move at 20–25 m/s, and a drop centred under a face-on stream never does (note §9). The model's law gives the same order | published; hand |
| The manoeuvres' frame forces | yes, already modelled | a yaw reaching 600°/s in 50 ms puts 2.5 g on the lens: 130 µN on a 5 mm³ drop against 114, and 26 on a 1 mm³ drop against 67. Capillarity holds anything under a few mm³ | derived; hand |
| A splash's secondary droplets | yes, new | water drops splash on dry glass from 15 m/s at 0.3 mm, 7.9 at 1 mm and 5.0 at 2.5 mm; the ejected share is 0–17 % up to 20 m/s. The droplets are 10–30 µm and leave at the impact's speed | published; hand |
| The lamella passing the glass's edge | yes, new | a 2.5 mm drop at 15 m/s spreads to 9.0 mm radius on a 4.5 mm glass: 25 % of it stays. Under 1 ms | published spread; derived share |
| Erosion by later impacts | yes, new | the lamella carries the water it meets by its share of the momentum, 89 % of 1 mm³ for a 2.5 mm drop, and most of that passes the edge. At 15 m/s in 30 mm/h a drop over 1 mm arrives every 2 s and one over 1.5 mm every 6 s | derived |
| The sheet gathering | yes, new | the contact line recedes at up to 2.0 cm/s: a sheet over the whole glass gathers into its drop in 0.12–0.18 s | published |
| Evaporation | yes, new | at 90 % humidity a 0.1 mm drop lasts 31 s in still air and 18 s at 15 m/s; 0.3 mm, 299 s and 108 s; 1 mm, 56 min and 10 min | published laws; assumed humidity |
| Rebound | not on this glass | only above a receding angle of 100°; the glass's is 20° | published |
| Vibration | no | a steady 32 g would be needed to depin 0.1 mm³ and 6.8 g for 1 mm³; a camera mount's 1–5 g (assumed) at 150–300 Hz is above a large drop's rocking mode and below a small one's threshold | published thresholds; left out |
| Creep under a sub-critical force | no | a pinned line does not move (the published dewetting and sliding laws start at the threshold) | left out |
| Receding break-up's satellite drops | yes, but no law | published as an outcome on wettable surfaces, with no size or count law found | left out |

So on untreated glass the forward wind's wash is mostly the rain's own: at speed the impacts come faster, spread wider than the glass and carry the standing water over its edge, while the air and gravity drive off what gathers into a large drop. The small drops between impacts stay, and fade by evaporation over tens of seconds to minutes. This is the pilot's account (D-144, and "drops sit on the lens even in fast flight, and sometimes travel with the airflow").

### 3. The model's changes

#### 3.1 A drop's patch and its cap

A drop is its volume V and its patch radius r, now a state of its own. Its water is a spherical cap over the patch: t = tan(θ/2) solves t·(3 + t²) = 6V/(π·r³) (exact, by the cubic's closed form), and its height is r·t.

- **At rest** the angle lies between the receding and the advancing angle (hysteresis, published). A patch too small for its water (θ over θ_A) advances at once to the cap at θ_A (derived: capillary spreading takes milliseconds).
- **Receding:** a patch too wide for its water (θ under θ_R) recedes at Cox–Voinov's speed, U = (γ/μ)·Ca*·(1 − (t/t_R)³), with Ca* = θ_R³/(9·ln(b/a)), w21's trail onset (published; tan(θ/2) for θ/2, within 1 % under 20°). Hand: at most 2.03 cm/s, 0.41 mm a field. The step never passes the cap at θ_R.
- **A drop set by `Place`** rests as its cap at θ_R, as before.

#### 3.2 An impact

A drop of diameter D strikes at normal speed u_n (the stream's part onto the facet, as before: published practice for oblique impacts).

1. **Rebound** (published: Antonini et al. 2013): on a glass whose receding angle is over 100° (`LensSpec.ReboundAngle`) the drop leaves whole. Never on the default glass.
2. **Splash** (published: Riboux and Gordillo 2014, validated on glass at 1 atm). With radius-based Re and We, the ejection time t_e solves (√3/2)/(Re·√t_e) + 1/We = 1.21·t_e^(3/2) (numerical: 64 bisections). The sheet's speed is V_t = (√3/2)·u_n/√t_e and its thickness H_t = (√12/π)·R·t_e^(3/2). The parameter is β = √((K_l·μ_g·V_t + K_u·ρ_g·V_t²·H_t)/(2γ)), with K_l = 2·ln(1 + H_t/(19.2·λ)) for their 60° wedge, K_u = 0.3 and λ the air's mean free path, 68 nm.
3. **The ejected share** (published: Burzynski, Roisman and Bansmer 2020, measured on smooth dry glass): 3.5β² − 0.7β + 0.02 of the drop's volume for β over 0.19, none under it. It replaces w21's We/(We + 10⁶), which gave 0.1–1.4 % where this gives 0–17 %. The droplets leave (`SplashedWater`).
4. **The lamella** spreads to Laan et al.'s radius R_m on the normal speed (w21's), not under the cap at θ_A. Its mean thickness is the deposit over π·R_m² (derived; hand: within 20 % of Roisman's published residual film 0.79·D·Re^(−2/5) above 8 m/s).
5. **The water it meets:** every drop whose patch the lamella reaches gives it the share w = V_deposit/(V_deposit + V_met) of its water and keeps the rest where it is (derived: the common velocity of an inelastic merge, taken as uniform over the lamella; no published law for a lamella over sessile drops was found). A drop left under the smallest kept is carried whole.
6. **The share over the glass:** the lamella's disc and the clear glass's are two circles; their shared area A over π·R_m² of the carried water stays, and the rest has passed the glass's edge onto the barrel (`ShedWater`; assumed, as w21's shedding at the edge: the joint parts the film). The shared part's centroid lies A_L/A of the way from the axis to the impact, with A_L the lamella's segment (derived: the two segments share their chord, so their moments about it cancel).
7. **The sheet:** what stays is one drop at that centroid, its patch the shared area's equal-area radius, its water the kept share. It then recedes to its cap (3.1) and merges with what it touches (3.3).

Hand, on the axis: 0.3 mm at 15 m/s spreads to 0.65 mm and stays whole; 1 mm at 15 m/s, 2.9 mm, whole less 2 %; 1.5 mm at 15 m/s, 4.8 mm, 85 % kept; 2.5 mm at 8 m/s, 7.4 mm, 37 %; 2.5 mm at 15 m/s, 9.0 mm, 23 % (1.9 of 8.2 mm³); 2.5 mm at 25 m/s, 10.3 mm, 14 %.

#### 3.3 Merging

Two drops whose patches touch coalesce as before (volume, volume-weighted place and velocity, the larger's Id, trail and axis). The merged patch keeps both patches' area, r = √(r₁² + r₂²), or the larger's radius when the smaller lay inside it (assumed: the line stays where it was; published in kind, a merged drop's footprint relaxes slowly). It then recedes to its cap (3.1). w21 set the merged cap at once.

#### 3.4 The forces

w21's law is unchanged: the specific force in the lens's frame and the air's drag against k·γ·w·(cos θ_R − cos θ_A). Two things follow the drop's own shape now: the side silhouette is the cap's at its own angle, r²·(θ − sin θ·cos θ)/sin² θ, and its height is its own.

- **C_D stays 1** (assumed). The new sources bound it: the model gives a critical Weber number 3k·Δcos/(C_D·Φ) of 1.6–2.3 for White and Schmucker's surface against their measured 7.9 on a plate, and Zhang et al.'s 2–4 in impinging jets, the lens's kind of flow. Their drops stood at 60° and more, where form drag is all; a 20° cap's friction over its patch is 0.6–1 of a form drag at C_D 0.36 (hand, note §9), an effective 0.6–0.7. So 1 is at the mobile end of what the sources support: the model does not hold drops the published thresholds would move, and lowering it would hold more.
- **Published per drop** for the forensics: `AirForce`, `BodyForce` and `Hold`, N, of the newest field.

#### 3.5 Evaporation

- **The drive:** Δc = ρ_sat(T_air + ΔT_glass) − H·ρ_sat(T_air), with Bolton's saturation pressure (published), T_air 15 °C (the sim's ISA), H = 0.90 (assumed; measured during rain: 85–90 % in a front's rain, 80–90 % in short rain, 93 % in long rain; note §11) and ΔT_glass = 0 (assumed: no measurement of an FPV camera's lens was found; 1 K of warmth takes 40 % off a drop's life). A thin drop on glass is at the glass's temperature (published).
- **A drop** loses Q = Nu·D_v·Δc·r kg/s (D_v 2.34·10⁻⁵ m²/s, published).
  - Still air: Nu₀ = π·(1.30 + 0.27θ²) (published: Hu and Larson 2002).
  - In the air's shear: Nu = 2.157·Pe^(1/3) + 3.55·Pe^(−1/6) for Pe = γ̇·r²/D_v of 10 and over (published: Stone 1989, a wet disc under a wall shear; its leading term is Lévêque's, checked by hand), and a straight bridge from Nu₀ at Pe 0 to its value at 10 (numerical).
  - The wall shear under the drop is the air's speed outside the sublayer over the sublayer's thickness, both w21's, γ̇ = √(|U_e|² + k_s²·r²/2)/δ, the second term the stagnation flow's spread over the patch (derived: the mean square of a linear field over a disc).
- **Its patch** stays while its angle is over θ_R, then recedes at θ_R (3.1): the published constant-radius and constant-angle modes fall out. A drop under the smallest kept (a 25 µm cap) has dried (`Dried`, `EvaporatedWater`).
- **A trail's film** thins at the wetted wall's rate, h_w·Δc/ρ_w, with h_w the larger of Sibulkin's stagnation value 0.763·Sc^0.4·D_v·√(k/ν) and the plate's 0.332·Sc^(1/3)·D_v·√(u_t/(ν·a_b)) (published laws; the larger: the thinner layer governs, as w21's sublayer). Hand: a 4 µm film lasts 38 s at 5 m/s and 20 s at 20 m/s. A point whose film has gone draws nothing.

Hand, at 90 %: in still air a drop of 0.05 mm patch radius lasts 6 s, 0.1 mm 31 s, 0.3 mm 299 s, 0.5 mm 14 min, 1 mm 56 min; twice as long if it landed gently and rests at the advancing angle. At 15 m/s pitched 20°, 2 mm off the axis: 0.1 mm 18 s, 0.3 mm 108 s, 1 mm 10 min. At 85 % two thirds of that, at 95 % twice, at 97 % 3.3 times.

#### 3.6 The books and the counts

`ArrivedWater` is now the whole of every drop that struck (and `Place` set). Arrived = on the glass + `SplashedWater` + `ShedWater` + `TrailWater` + `EvaporatedWater`. `Shed` still counts drops that left over the edge or were pulled off; `Dried` counts those that evaporated.

### 4. Left out, with reasons

- **Receding break-up's satellite drops and the rim's fingers:** the finger count is published (1.14·We^(1/2)), the water they leave is not. The sheet gathers whole.
- **A sheet torn into several drops** as its film ruptures between thicker spots: no law; one body.
- **Vibration:** §2's numbers. The lens reads no vibration signal.
- **A centred drop split by a face-on stream** (published for a 200 µL drop at 13 m/s): the lens's drops are 20 to 20 000 times smaller.
- **An oblique lamella's skew downstream:** the spread is round, as in w21.
- **The lamella's rim:** the water is taken as a uniform disc (the published residual film agrees within 20 %); a rim's share on glass was not found.
- **Condensation** (a glass colder than the dew point): Δc is not taken below 0.
- **The humidity as a draw:** one assumed value for every rain; the storm's drier outflow (published 65–97 %) would dry the lens faster.
- **A water-repellent lens:** the default glass is w21's weathered, untreated one. On a treated lens (θ over 90°) drops bead and run off: hand, a 1 mm³ bead at 8–13 m/s edge-on and a 0.01 mm³ bead at 16–27 m/s (note §12). The feed's `LensMap` cannot draw them (it takes a receding angle under 90°). Which the pilot's camera has is a question about their kit, raised in the handoff.

### 5. Determinism, cost and bounds

- **Determinism:** no new draw. An arrival still takes its four uniforms from "lens.rain" by the field's index; everything after is DetMath and basic operations in fixed loop order.
- **No allocation** after the constructor; `Capacity` and `TrailPoints` unchanged. An impact adds at most one drop.
- **Cost a field:** per drop two cube roots and one cubic more than w21; per arrival 64 bisections. Under w21's millisecond.
- **The drawn side:** a wet lens's water now changes every field (evaporation), so `LensView` redraws its map every field while the lens is wet. Its hash reads `Volume`, not `Radius`: with `Humidity` 1 a receding sheet would not redraw (a suggestion for the drawn side's owner, in the handoff).

### 6. The public shape

- `LensDrop` adds `AirForce`, `BodyForce`, `Hold` (N). `Radius` and `Height` keep their meaning; a drop's cap is now any spherical cap, not only the one at θ_R.
- `LensWater` adds `Strike(x, y, diameter, normalSpeed)` (one raindrop on the glass, for a test or a bench, as `Place`), `SplashedWater`, `EvaporatedWater` and `Dried`.
- `LensSpec` adds `ReboundAngle`, `MeanFreePath`, `Humidity`, `AirTemperature`, `GlassWarmth`, `VapourDiffusivity`, and drops `SplashWeber`.

### 7. The spec's scenarios as tests (`tools/simtests`, `LensWaterTests`)

| Scenario | Test |
|---|---|
| Speed clears the lens | a hover's water (5, 0.3 and 0.05 mm³) holds in a level hover in a 3 m/s headwind; at 25 m/s pitched 30° the 5 mm³ drop is driven down and off (hand: 245 µN against 114) and the lens holds less |
| Small drops hold on longer | the same flight: the 0.3 and 0.05 mm³ drops stay (hand: 12 µN against 45); w21's fast-flight test stands |
| The storm wets the lens more often | `ArrivalRate` by the law at Rain's and the Severe class's middle rates, and with 3 m/s more wind onto the lens: each more |
| A sharp yaw or roll moves the drops | a yaw gaining 3 rad/s in a field (150 rad/s², 17 m/s² at the lens): a 10 mm³ drop slides across (hand: 198 µN against 144), away from the lens's acceleration; a 1 mm³ drop stays (20 against 67) |
| Fast impacts splash | `Strike`: 1 mm at 3 m/s stays whole with nothing ejected; 2.5 mm at 20 m/s on the axis ejects Burzynski's share of Riboux and Gordillo's β and keeps the glass's share of the rest, both written again with System.Math; 1 mm at 15 m/s 3 mm off the axis keeps the two circles' share; a glass receding at 110° keeps nothing |
| A later impact carries the standing water off | `Strike` of 2.5 mm at 15 m/s onto a glass holding 1 mm³: the water left against the law written again (hand: 2.2 mm³ of 9.2) |
| The sheet gathers | after the flooding impact the patch is the whole glass, recedes by at most the published speed a field, and ends at its cap with its water unchanged |
| The stubborn drops fade | a 0.1 mm drop in still air at 90 % dries at the closed form's time (hand: 31 s) and a 0.2 mm drop in four times that; at 100 % nothing is lost |
| The flight is unchanged | w21's test stands; `flightbench --golden`, `--floor`, `worldbench --golden` |
| Bounds, books and 0 B | w21's test with the new books |

`flightbench --lens` flies the repository's drone on the floor with the simulated pilot: a hover into the wind, forward flight at 8, 14, 20 and 26 m/s, and 14 m/s with sharp yaws and with sharp rolls, in Rain with the Windy wind and in Severe rain with the Severe wind (the storm's wind until task 1.2 lands). It prints the drops, the share of the time wet, the water, and, after the rain stops, what is left at 10, 30 and 60 s and how long the last drops lived.

## 1.5 The lens drawn per flight: bare glass or a water-repellent coating (physics engineer)

D-147, FEED-13. Stacked on 1.1. The pilot does not know whether their lenses are treated: some drones are, some are not. So the glass is a named physical parameter drawn per flight. The lens's water stays 1.1's model and **no law is new**: the draw sets the two angles every law already reads. This section gives the draw, where it is recorded, what the laws give at a coating's angles, and what the drawn side reads.

- **Sources:** [lens-drops.md](../../../docs/reference-notes/lens-drops.md) §13 (cited "note §13"), every number labelled there.
- **Hand numbers:** `tools/flightbench/handcalc/lens_water.py` (`coating()`), independent arithmetic, quoted below as "hand".
- **Labels:** pilot / measured / published / derived / assumed / numerical.

### 1. What is published

| | Value | Label |
|---|---|---|
| A fresh silicone repellent on glass (the Rain-X kind) | advancing 109°, receding 97°; a 10 µL drop slides at a tilt of 12° | measured (Teisala et al. 2020) |
| The same after 1, 2 and 3 months under water | 98° / 59°, 86° / 31°, 79° / 29° | measured (the same) |
| The same stored 6 months in the dark, or 5 days under UV-A | unchanged | measured (the same) |
| The same applied briefly (2 h, 15 min) | 106° / 80°, 97° / 65°: a thin coat reads as a worn one | measured (the same) |
| Rain-X on glass | 92–108°; static 92° falling to 68° and 45° with washing | measured (a maker's patent) |
| A fluorinated factory coating | static 111–115° fresh; 103° after rubbing; under 90° after 2000 h of xenon arc | measured |
| How many FPV lenses carry one | no maker of an analog FPV camera states one; action cameras' cover glass does; pilots wipe one on | nothing published |

### 2. The draw

- **When:** once, when the flight's lens is made. `new LensWater(spec, airframe, rate, seed)` with no glass given takes `LensSpec.Draw(seed)`. A glass passed in (a test's, a bench's row, a log's) is used as it is.
- **Stream:** "lens.glass", keyed by `FlightRandom.StreamKey(seed, "lens.glass")`. It is the lens's own and new, so "lens.rain"'s field draws stay where they were (a bare lens's drops are 1.1's bit for bit) and the flight's own `FlightRandom` never opens it.
- **Draw 0, "lens.coating":** uniform over 0–1. The lens is coated when it is under `LensSpec.CoatedShare`, **0.25 (assumed:** nothing is published; the pilot's "from time to time").
- **Draw 1, "lens.coating_wear":** uniform over 0–1 (assumed), read only for a coated lens. 0 is fresh, 1 is worn.
- **The wear's angles** (measured, note §13): the water series at wear 0, ⅓, ⅔ and 1, read piecewise linearly: advancing 109°, 98°, 86°, 79°; receding 97°, 59°, 31°, 29°.
- **The sliding slope follows the angles** (derived, as w21's own derivation of it): `SlideSlope` = 0.006·(θ_A + θ_R)/70°, 0.018 fresh and 0.009 worn. Bare glass keeps 0.006 exactly.
- **Nothing else moves:** k, C_D, the humidity and every other number of `LensSpec` are the bare lens's.
- **Bare glass** is `new LensSpec()`, w21's: 50° and 20°.

Of all flights (hand, 4000 seeds): 25 % coated; a receding angle over 49°, where a resting drop's rim reflects (1.6), in 11 %; adhesion under bare glass's (wear under 0.2) in 5 %; a receding angle over 90° in 2 %.

### 3. What 1.1's laws give at the drawn angles

Each law reads `LensSpec.AdvancingAngle` and `RecedingAngle` as before; hand numbers are for the fresh coat unless said.

| Law (1.1, w21) | Reads | On a fresh coat (109° / 97°) | On bare glass (50° / 20°) |
|---|---|---|---|
| A drop at rest: the cap at θ_R | θ_R | 1 mm³ is a 0.73 mm patch, 0.83 mm high | 1.53 mm, 0.27 mm |
| Adhesion k·γ·w·(cos θ_R − cos θ_A) | both | 22 µN for 1 mm³ | 67 µN |
| The air's drag on the cap's side silhouette | θ (the drop's own) | the bead stands through the sublayer | most of the cap lies in it |
| An edge-on stream moves the drop at | both | 25, 12, 7.2 and 5.2 m/s for 0.01, 0.1, 1 and 5 mm³ | 92, 43, 21 and 14 m/s |
| Gravity alone slides drops over | both | 3.4 mm³ | 17.7 mm³ |
| The line's receding speed, a sheet's gathering | θ_R | 2.3 m/s: within one field | 2 cm/s: 6–9 fields |
| A trail's onset Ca* = θ_R³/(9·ln(b/a)) | θ_R | never reached: a bead lays no film | from 2 cm/s |
| A slow impact's cap at θ_A; rebound over θ_R 100° | θ_A, θ_R | no rebound (97°) | no rebound |
| Splash, spread, the edge's share, the water met | neither | as bare glass (assumed: note §13) | 1.1's |
| Drying in still air, Hu and Larson at the drop's angle | θ | 0.01 mm³ lasts 474 s | 361 s |

- **By wear** (hand, note §13's table): the hysteresis grows faster than the drop stands up. A 1 mm³ drop goes at 7.2 m/s edge-on at wear 0, 10 at 0.1, 13 at 0.2, 16 at ⅓ and 24–25 from ⅔, against bare glass's 21. So only a fresh coat sheds; past a wear of 0.2 the coated lens holds its drops as bare glass does or harder, as steep narrow drops.
- **The spec's scenario** (hand): at 25 m/s pitched 30°, a 1 mm³ drop 1.7 mm up and to the right of the axis feels 70 µN against 22 on the fresh coat and 39 against 67 on bare glass; a 0.3 mm³ drop, 23 against 15 and 12 against 45. In a hover in a 3 m/s headwind both glasses hold both (10 against 22 at most).
- **Against the source's tilt test** (hand, note §13): the law with k = 1 holds 10 µL on the fresh coat to 26° where 12 ± 2° was measured. Wind pins 1.75 times as hard as gravity (note §9), so k = 1 is within 18 % for the air's push and twice too firm for gravity and the manoeuvres on a fresh coat. A month under water the source's drops slid at 19 ± 8°, where the law holds them at any tilt. **k and C_D stay 1** (assumed): the sources' spans (k 0.47–1, a bead's C_D 0.36–1) move a shedding speed by 0.69–1.67 times.

### 4. The log

- **Header entry 39, "lens"** (38 is 1.2's): coated or bare, the wear, the advancing and receding angles (rad), and the draws as the randomness entry writes one (stream, parameter, bounds, value, index).
- **Written** for every flight by `LogHeader.For`, from the seed: `LensSpec.Draw(setup.Seed)`, the same pure function the lens takes. `FlightCore` is untouched.
- **Read** as `LogHeader.Lens`. A log without the entry flew bare glass (`Lens` null): a recorded flight keeps the lens it flew.
- **No format and no model change;** no step record moves, so no flight golden moves. The nine header pins gain an entry each and are re-recorded once after 1.2 and this have both landed.
- **Replay:** `flightbench --lens-log` makes the lens from the header's glass and names it.

### 5. The public shape (the drawn side's, 1.6)

- `LensSpec` adds `Coated`, `CoatingWear` (0–1) and `Draws`; `LensSpec.Draw(seed)` (the flight's glass), `LensSpec.Coating(wear)` (a coated glass at a wear), `LensSpec.Recorded(...)` (a log's); the constants `GlassStream` and `CoatedShare`.
- `LensWater.Spec.RecedingAngle` and `AdvancingAngle` are the flight's drawn angles, where the drawn side reads them today. `LensView` needs no change.
- **A drop's cap is still `Radius` and `Height`,** tan(θ/2) = Height/Radius, anywhere from θ_R to θ_A. On a coated lens Height can pass Radius (θ over 90°): the drop overhangs its patch, its widest circle Radius/sin θ.
- **A trail's pearls** take the receding angle as before; a fresh coat lays none.
- **Order of landing:** `LensMap` rejects a receding angle of 90° and over today, and 2 % of flights draw one. This lands after 1.6.

### 6. Left out, with reasons

- **A splash's lower threshold on a repellent, a receding lamella's break-up, a partial bounce:** published in kind, with no law for the water left (note §13). The coated lens splashes as bare glass.
- **A bead's drying in the stream:** Stone's law is a flat patch's; a bead stands above the sublayer and may dry about 3 times faster (hand: a transfer of 51 against 16 for 0.1 mm³ at 15 m/s). No law for a sessile bead in a wall's shear was found.
- **Hu and Larson's fit past 90°:** under Popov's exact form by 2.8 % at 97° and 6.3 % at 109° (hand). Past 107° it lies over Stone's law at Pe 10, so 1.1's bridge between them falls by 1.2 % there instead of rising (numerical).
- **A retention that differs for wind and for gravity** (White and Schmucker's 1.75): one k serves both, as on bare glass.
- **A running bead gathering the drops in its way:** a bead on a fresh coat crosses the glass within a field or two (hand: 0.2–0.8 m/s), and drops merge only where they lie at a field's end (w21's), so it leaves alone. On bare glass drops slide at centimetres a second and the same rule misses little.
- **A fluorinated factory coating as a second kind,** and **the coating wearing during a flight:** one kind, one state a flight.

### 7. The spec's scenarios as tests (`tools/simtests`, `LensWaterTests`)

| Scenario | Test |
|---|---|
| Each flight draws its lens | the same seed draws the same glass and another seed its own; over 4000 seeds the coated share is 0.25 and the mean wear 0.5 (an always-bare or always-fresh draw fails); every coated glass lies inside the published angles; seeds 0x450F (bare) and 3 (coated, wear 0.031) are pinned; a lens made with no glass has its seed's |
| The wear's angles | wear 0, ⅓, ⅔ and 1 give the published pairs and the halfway wears their means; the sliding slope follows; bare glass is `new LensSpec()` unchanged |
| A coated lens sheds beads at speed | at 25 m/s pitched 30° the fresh coat sheds its 1 and 0.3 mm³ drops and lays no trail; bare glass keeps both; in a hover both keep both; a 5 mm³ drop runs off the fresh coat under gravity alone and stays on bare glass |
| The laws follow the drawn angles | a resting drop's cap and adhesion at the coat's angles against the law written again; a flooding impact's sheet gathers within one field (bare glass: 5–12); a 0.1 mm bead dries in still air at the closed form's time for its angle (hand: 182 s) |
| The draw is logged and replayable | `LogHeader.For` holds the seed's glass; written and read back it is the same, draws and all; a header without the entry reads as bare glass |
| Steep drops draw a dark rim | the drawn side's (1.6) |
| The flight is unchanged | 1.1's test stands (its lens is now its seed's); `flightbench --golden`, `worldbench --golden` |

`flightbench --lens` adds, before its flights, the airspeed that sheds a drop of each size from each glass (bare, and coated at wear 0, 0.1, 0.2, ⅓, ⅔ and 1), found on the model itself; and flies each flight once with four lenses on its poses (bare, and coated at wear 0, ⅓ and 1), a row each: the time wet, the water, and the stubborn drops' lives after the rain stops.
