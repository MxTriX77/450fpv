# Design: w23-storm-and-rain

Each task writes its own section before it builds. Every number is labelled **pilot**, **measured**, **published**, **derived** or **assumed**; a published number says how it was read (**read**: the paper's text; **abstract**; **excerpt**: a search result's lines, the paper not opened; **recalled**: from memory, not re-read).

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

## 2. The Severe thunderstorm's wind (task 1.2, D-146)

Hand numbers: `python tools/flightbench/handcalc/storm_wind.py` prints every derived number below.

### 2.1 What the records say

**The decomposition the storm is built on.** Thunderstorm wind records are read as a slowly-varying mean (a 30 s moving average) times one plus a stationary, Gaussian turbulence of fixed intensity: v(t) = ū(t)·(1 + I·ũ(t)) (published, read: Solari, Burlando, De Gaetano and Repetto 2015, *Wind and Structures* 20(6), 763–791, on the "Wind and Ports" anemometers; their own review of Choi and Hidayat 2002, Chen and Letchford 2004, Holmes et al. 2008).

| Quantity | Value | Label and source |
|---|---|---|
| Peak 1 s over the largest 30 s mean, G | 1.20 (cov 0.08); synoptic 1.19 | published, read: Solari et al. 2015, Tables 10 and 11 |
| Peak 1 s over the 10 min mean, G10 | 1.89 (cov 0.21); synoptic 1.49 (0.11) | the same |
| Peak 1 s over the hour's mean, G60 | 2.58 (cov 0.33); synoptic 1.63 (0.14) | the same |
| Largest 30 s mean over the 10 min mean | 1.575 | derived: G10/G |
| Largest 30 s mean over the hour's mean | 2.15 | derived: G60/G |
| Turbulence intensity about the 30 s mean | 0.12 (cov 0.25); synoptic at the same anemometers 0.17 | published, read: Solari et al. 2015, Table 8 |
| The same moving mean on boundary-layer records | 0.185 falls to 0.129 on 693 records, the same 30 % | published, read: Lombardo, Smith, Schroeder and Mehta 2014, *JWEIA* 125 (NIST's copy) |
| The turbulence's spectrum | the synoptic one's in the inertial range; ramp-up spectra match boundary-layer models | published, read: Solari et al. 2015; Lombardo et al. 2014 |
| Integral scale of the residual | 35 m against 123 m synoptic; 60 m at a 34 s mean | the same two (the moving mean removes the slow part) |
| The residual's shape | Gaussian (kurtosis slightly under 3) | published, read: Solari et al. 2015 |
| Ramp-up, 0.6 to 1 of the largest 30 s mean | mean 116 s (cov 0.72), least 22 s | published, read: Solari et al. 2015, Table 7 |
| Decay, 1 to 0.6 | mean 132 s (cov 0.59), least 27 s | the same |
| Time above 0.6 | mean 248 s (cov 0.52), least 57 s | the same |
| Ramp-up near the surface, raw | 10–200 s over eight events | published, read: Lombardo et al. 2014 |
| The steady stretch holding the peak | 165 s (sd 80 s, least about 70 s) in ramp-up events; 270 s (sd 186 s) in all | the same |
| Slow pulsing inside an outflow | a period near 100 s; three surges from one storm | published, read in Lombardo et al. 2014: Holmes et al. 2008, Chen and Letchford 2007; Fujita 1986, Skinner et al. 2010 |
| Surges inside an established outflow | four in 15 min; a wind direction change often comes with a surge; one raised the 5 s wind by over 14 m/s | published: Skinner et al. 2014 (excerpt); Lee, Finley and Karstens 2012, *MWR* 140 (read) |
| The families of records | 277 records: 51 % show their ramp-up and peak inside 10 min, 38 % inside an hour, 11 % only in 10 h | published, read: Burlando, Zhang and Solari 2018, *NHESS* 18, 2309 |
| The wind surge at a gust front | 4–12 m/s (32 fronts); 1–8 m/s (24 weaker fronts near mountains) | published: Karan and Knupp, AMS paper 14.4 (read); Luchetti et al. 2020, *MWR* 148 (abstract) |
| The largest surface wind in an outflow | 14.5 m/s on average (30 fronts, moving at 8.6 m/s); mean gusts over 15 m/s (39 convective systems) | published, abstracts: Mahoney 1988, *MWR* 116; Engerer, Stensrud and Coniglio 2008, *MWR* 136 |
| The lull | the surface wind is at its least at the front's convergence, just before the surge; a single cell's outflow came as several pulses with lulls between | published, read: Karan and Knupp; Gunter 2019, *Front. Built Environ.* 5:119 |
| The turn of the wind | most of the turn of the slow mean direction falls in the speed's ramp-up; 90 % of events turn 0–90°; cases of 90° and of 100° in a 75 s ramp-up | published, excerpt: Zhang, Solari, Burlando and Yang 2019, *JWEIA* 189 |
| | 10–60° at the surface across weaker fronts; almost 180° when a downburst passes over the anemometer; constant over some ramp-ups | published: Luchetti et al. 2020 (excerpt); Burlando et al. 2018 (read); Lombardo et al. 2014 (read) |
| The profile with height | the fastest air at 50–100 m (a nose), mainly in the ramp-up and the peak; it lowers to 30–50 m later; the direction does not change with height; little change with height in the lowest 300 m of weak fronts | published: Goff 1976 and Wilson et al. 1984 through Solari 2020's review (read); Canepa, Burlando and Solari 2020 (abstract); Gunter 2019 (read); Luchetti et al. 2020 (abstract) |
| Under the nose | a wall jet's inner layer, about a 1/6 power of height on a smooth wall: its 10 m wind is 0.86 of its 35 m wind and its 2 m wind 0.67, for a nose at 80 m | published, recalled, not re-read: Wood et al. 2001; Hjelmfelt 1988 (abstract: wall-jet profiles) |
| The outflow and the wind already there | the cold outflow displaces the air ahead: 4–6 m/s of easterly inflow gave way to over 10 m/s from the north-west; a front advances less three-fifths of a headwind; a travelling downburst's wind is taken as the vector sum of its outflow and its travel, a rule the review doubts | published: Gunter 2019 (read); Simpson and Britter 1980 (abstract); Holmes and Oliver 2000 through Solari 2020 (read) |

**What follows for the design:**
- **The storm's turbulence is the field's own.** Once both are read about a 30 s mean, thunderstorm and boundary-layer records have the same intensity and the same spectrum (Lombardo et al. 2014; Solari's 0.12 against 0.17 is the moving mean's 30 %). So the field's turbulence law stays, and its strength follows the storm's slow speed.
- **The storm's own part is slow.** Its energy lies in the bursts, at periods of a minute and more, below the field's eddies.
- **An outflow does not add its speed to the wind already there.** It replaces the air near the ground, and between surges the wind can fall to nearly nothing, on a day of any wind.

### 2.2 How the pilot's bounds are read

The pilot (D-146): the wind "+3 m/s", gusts "up to 7 m/s", and the wind going from N to nothing, to N/2 and back to N from a bit other direction.

- **Both numbers are rises over the chosen wind's drawn strength U** (the per-flight mean at the 35 m reference height, m/s). An absolute 7 m/s is below Severe's own mean (9.5), so the numbers cannot be speeds.
- **"+3 m/s" is the storm's long-run mean speed:** U + 3 at the reference height, lulls and half-strength spells counted.
- **"Gusts up to 7 m/s" is the strength of the storm's bursts, the pilot's N:** the storm's slow speed (what the records call the largest 30 s mean) never passes U + 7 at the reference height.
- **The field's turbulence rides on the burst and is not inside the 7 m/s.** It cannot be: Severe's own turbulence already lifts a steady U + 3 past U + 7 (12.5 m/s with the field's peak factor of 1.2 to 1.5 reads 15–19 m/s against 16.5). The published G of 1.20 on the top burst gives 1 s peaks near 1.2·(U + 7).
- **The other reading, 7 m/s over the storm's mean** (bursts to U + 10), fits the records better at Severe (below) but is the larger wind, and the pilot said "not too much". It is one number, `StormPreset.GustRise`.

**Where the records disagree with the bounds, the bounds win:**

| Chosen wind | U | Mean U + 3 | Top U + 7 | Top over mean | The records' 1.575 would put the top at |
|---|---|---|---|---|---|
| Calm | 1.425 | 4.425 | 8.425 | 1.90 | 6.97 (U + 5.5) |
| Windy | 4.75 | 7.75 | 11.75 | 1.52 | 12.21 (U + 7.5) |
| Severe | 9.5 | 12.5 | 16.5 | 1.32 | 19.69 (U + 10.2) |

All derived. With the published G of 1.20 the storm's G10 is 2.28, 1.82 and 1.58 against the records' 1.89 (cov 0.21, so 1.49–2.29): each inside one spread of the records, Calm at its upper edge and Severe at its lower. So in a Calm choice the storm is peakier than the records' mean and in a Severe choice flatter: at Severe the bursts fill 72 % of the time and the rests are short.

### 2.3 The storm's spells

The storm's slow speed S(t) and its turn ψ(t) are a chain of **spells**, each held for a while and joined to the next by a ramp:
- **A burst:** S = U + r, r uniform in 5–7 m/s (the top **pilot**; the least **assumed**: one storm's surges differ).
- **A half-strength spell:** S = h·(U + 7), h uniform in 0.4–0.6 (the pilot's N/2; the spread **assumed**).
- **A lull:** S = l·(U + 7), l uniform in 0–0.15 (the pilot's "no wind": under 1.3 m/s in Calm and 2.5 m/s in Severe; the bound **assumed**).
- **The order:** after a burst, a lull or a half-strength spell with equal chance; after either rest, a burst with chance 2/3, else the other rest (**assumed**). A burst has 1.5 rests after it on average, and one time in three the pilot's own sequence (N, nothing, N/2, N).
- **The ramp between two spells:** a half-cosine of duration log-uniform in 10–200 s (**published** range: Lombardo et al. 2014; the distribution **assumed**; median 44.7 s, mean 63.4 s, **derived**). The fastest are the pilot's "suddenly"; Solari's shortest ramps (22 s and 27 s) lie inside it.
- **A hold:** its mean times 0.4 + 0.6·e, e exponential of mean 1, at most 4 means (**assumed**: a least hold and a long tail, cov 0.6 against the records' 0.48–0.69).
- **The turn:** each burst blows from the flight's own direction history (the meander and the shifts, unchanged) plus an offset uniform in ±45° (**assumed**). The offset turns during the ramp into the burst, where the records put it, and holds through the rests after it. Two bursts in a row then differ by 26° at the median, by 10–60° 68 % of the time and by under 90° always (**derived**), against the records' 10–60° and 0–90° for 90 %. The rare reversal of the records is left to the flight's own shifts (45–120°).
- **The timing, derived from the pilot's mean.** With E_b = U + 6 the mean burst, ρ = 0.2875·(U + 7) the mean rest and M = U + 3:
  - a burst's share of the time is p = K/(1 + K), K = (M − ρ)/(E_b − M) (each spell counted with a mean ramp, since a ramp's mean speed is the mean of its two ends)
  - a burst and its rests take a cycle C = 480 s with their ramps (**assumed**: between four surges in 15 min, 225 s, and a front's two convergence maxima 11 min apart, 660 s)
  - so a burst's mean hold is p·C − 63.4 s and a rest's (1 − p)·C/1.5 − 63.4 s

| Chosen wind | Bursts' share p | Burst hold | Rest hold | Monte Carlo mean (bound) | Largest (bound) | Bursts, halves, lulls an hour |
|---|---|---|---|---|---|---|
| Calm, U 1.425 | 0.400 | 129 s | 129 s | 4.412 (4.425) | 8.425 (8.425) | 7.6, 5.8, 5.8 |
| Windy, U 4.75 | 0.593 | 221 s | 67 s | 7.743 (7.750) | 11.750 (11.750) | 7.8, 5.8, 5.7 |
| Severe, U 9.5 | 0.721 | 283 s | 26 s | 12.478 (12.500) | 16.498 (16.500) | 7.8, 5.9, 5.6 |

Derived (the Monte Carlo is 200 histories of 7200 s a level). The burst holds, 113–301 s over the levels' bands, lie inside the records' 165 ± 80 s and 270 ± 186 s. Each level has a burst about every 8 minutes and a rest about every 5.

**History.** The chain starts 10 cycles before second 0 in a burst and is read at each second from the flight's start second for the preset's horizon, as the direction history is; between seconds the mean wind's velocity is linear, as today.

### 2.4 The storm in the field

- **The mean.** The direction history's bearing gains ψ, and its speed becomes S in place of U: the field's mean at the reference height at second i is S_i from the bearing θ_i + ψ_i. Everything that scales the mean is unchanged in law and follows it: the log profile, the hills, a step's lee, the wakes' speed, the canopy's profile, a cut's drive.
- **The drift** is the integral of that mean, so the frozen eddies are carried by the storm's wind and stand still in a lull.
- **The fluctuations** (the open modes, the wake eddies, a strip's eddies, a cut's share) are multiplied by the gain g = S/U, so σ follows the storm's slow speed (2.1). The gain enters with the taper, once a sample. Without the storm it is exactly 1, and a multiplication by 1 leaves every bit.
- **The wake grid** is stepped with the turned bearing, as with the flight's shifts.
- **The plants' reading** of the field (the drawn side, `WindField.PlantParts`) takes the same gain; no flight reads it.
- **Height.** The storm keeps the field's log profile below its 100 m top. A wall jet under an 80 m nose would be 10 % stronger at 10 m and 36 % stronger at 2 m relative to its 35 m wind over a smooth wall (**recalled**); farmland's roughness moves it toward the log law. **Not modelled:** the nose itself (above 50–100 m the storm's air slows, the field's does not), the cold air's density (about 1–3 % from the records' 3–9 K), and a downdraft's vertical wind.
- **Bench air.** Still and Steady air carry no storm: they stay what a bench set.

### 2.5 Randomness and the log

- **One stream, `wind.storm`,** counter-based: spell k reads draws 5k to 5k + 4 (the kind, the level, the hold, the ramp into it, a burst's bearing; a rest leaves the fifth unread). It is opened only when the storm flies, so no other stream's draws move. The chosen wind's own draws (`wind.from_deg`, `wind.mean_speed_m_s`) are the flight's as before.
- **The log:** the stream's name is in the header's randomness entry; the storm's switch and its preset by name are in a new header entry (tag 38); the wind at the body and at each rotor is in every step's record, as before. A replay rebuilds the storm from the seed and the header.
- **Randomness enters only the wind's velocity,** bounded: the storm's slow speed lies in 0 to U + 7, its offset in ±45°.

### 2.6 The rain choice, the names and the model

- **`RainLevel.SevereThunderstorm` (2)** replaces `RainLevel.SevereRain`. Its rain is Severe rain's (the same preset, the same draws, the same wetting). The old identifier stays as a second name of the same value until task 1.4 moves the app off it; `RainLevels.Name` and `RainLevels.TryParse` give one fixed name out and read both names in ("SevereThunderstorm", and "SevereRain" from an old setup or command line). A log holds the byte 2 and reads as before.
- **The storm flies** when a flight's rain is `SevereThunderstorm` and its wind is a pilot's level, unless `FlightSetup.RainWithoutStorm` is set: the switch for the kept audits (model 109's Severe rain, the rain alone) and the storm's known-wrong.
- **Model 110.** A flight without the storm steps as 109 did, byte for byte. Header entry 38 holds the switch and the preset; a log without the entry flew 109's rain alone. No format change (an entry of its own, as tags 34–36).
- **For task 1.4:** the app's rain choice maps to `RainLevel.SevereThunderstorm`; a saved "SevereRain" reads through `RainLevels.TryParse`; the name to print is `RainLevels.Label(level)` ("Severe thunderstorm"); `core.Wind.Storm` (null without) carries the storm's top and mean for a summary; the drawn plants' flutter should scale by `WindField.GainAt(t)`.

### 2.7 The cost

The step pays one multiplication a wind sample and one interpolation a step; the storm's history is built at the flight's start (the horizon's 7201 seconds, two arrays). Zero allocations in the step. To measure, with the phase timer: `flightbench --replay-step <log> --phases` on a Severe flight in the Severe thunderstorm against the same flight with `RainWithoutStorm` (owed, 2.9).

### 2.8 The goldens, case by case

No golden is re-recorded by this task. The plan for each:

| Golden | What it flies | The storm | The plan |
|---|---|---|---|
| powered, contact, tether, range, tumble | Sunny | none | unchanged; `flightbench --golden` must match as it is |
| world goldens (`worldbench --golden`) | no flight | none | unchanged |
| rain (`RainPoweredHash`) and its 40 kept audits of models 22–105 | Calm, Severe rain | would fly | `GoldenFlights.FlyPowered` flies model 109's rain (`storm: false`, the default), so the pin and every kept audit hold as they are. This is the storm's audit too: with the switch the flight is 109's, every record and event |
| contact and range in rain (`FlyContact`, `FlyRange` with a rain) | their own wind | would fly at a pilot's level | the builders fly model 109's rain, as above |
| the line's scenarios (`TetherScenarios.Setup`), the rain's scenario (`RainScenario`) | Calm or Windy with a rain | would fly | they fly model 109's rain by the switch: their subject is the wet line and the drops' force |
| **the storm** (new: `FlyPowered(..., storm: true)`) | Calm, the Severe thunderstorm | flies | `StormWindTests.TheStormMovesTheRainGoldenAndReplays`: without the storm the hash is `RainPoweredHash`; with it the flight differs and repeats bit for bit; it prints the hash and where the records part. **Owed:** read that print (the first step that differs, the wind's speed through the 10 s), then pin the printed hash as `GoldenFlights.StormPoweredHash` |
| the header's pins (`LogHeaderPinTests`, 9 cases) | headers only | three pilot cases | every case moves by the model number (the flight entry) and gains entry 38; the three pilot cases (Severe wind, the Severe thunderstorm) also gain the stream `wind.storm` and the preset in entry 38. **Owed:** paste each printed block; the diff must be those entries only |
| the lens's tests (`LensWaterTests`, task 1.1's) | Windy, Severe rain | flies | not touched here; their flight now has the storm's wind, which is what 1.1's "the storm wets the lens more often" reads |

**Re-recorded at the w23 build** (tasks 1.1-1.6 merged, the orchestrator's audit, case by case; every `flightbench --golden` hash and every `worldbench --golden` hash case unchanged):
- **`worldbench` version lines:** `farmland_wind.version` 1.109 → 1.110 and `farmland_shelter.version` 2.109 → 2.110. Each line is the grid's version and the model number, so model 110 moves them and nothing else (as every model bump has).
- **The header's pins (`LogHeaderPinTests`, 9 cases):** entry 1 (flight) moves by model 110 in each; entry 38 (storm) is new, 3 bytes in the six golden cases (the switch, no preset) and 346 in the three pilot cases (the preset); entry 39 (lens, task 1.5) is new, 85 bytes in each; entry 7 (randomness) gains 12 bytes in the three pilot cases, the stream name `wind.storm`. No other entry moved.
- **`GoldenFlights.StormPoweredHash` = 0x35C5184274AEB6BD**, from the storm test's print: Calm (1.449 m/s) and the Severe thunderstorm; the records part at step 0 (the storm's slow speed, 0.524 m/s in a lull at the start, turned −13.3°, replaces the drawn strength from the first step; top 8.449, mean 4.449 m/s); the flight ends 9.11 m from the rain golden, 144.09 m up, not crashed, and repeats bit for bit. Without the storm the same flight is `RainPoweredHash`.

### 2.9 Proofs owed (the PC was on battery: nothing was built or run)

1. `dotnet build tools/simtests -c Release` (the code was reviewed by reading only).
2. `dotnet test tools/simtests -c Release` at below-normal priority: the red list stays the base's 7, plus `LogHeaderPinTests` (9 cases) until their blocks are pasted.
3. `dotnet run -c Release --project tools/flightbench -- --golden` and `dotnet run -c Release --project tools/worldbench -- --golden`: identical.
4. `dotnet run -c Release --project tools/flightbench -- --storm`: the storm's history over 200 seeds a level against 2.3's table; a 20 min hover at 35 m in each level with the wind sampled at the drone (mean, 1 s, 3 s and 30 s maxima, G and G10 against 2.1, spells and their holds, turns); a hover and a forward pass in Calm, Windy and Severe.
5. `flightbench --replay-step <log> --phases` on a Severe storm flight against the same flight without the storm (2.7).
6. The storm golden's pin and the header's blocks (2.8).

### 2.10 Risks

- **The reading of "gusts up to 7 m/s"** (2.2) is the smaller of two; the other is one number.
- **At Severe the rests are short** (26 s holds between ramps), by the bounds: a deeper or longer lull there needs a lower mean or a higher top.
- **A lull stills the turbulence with the mean.** Real eddies outlast a lull by their turnover time (about 20 s at 10 m); the records' model has no such memory either.
- **Two sources are excerpts, not read** (Zhang et al. 2019; Skinner et al. 2014), and Wood et al.'s profile is recalled.

## 3. Rain in the air (task 1.3, tech artist)

The falling drops in front of the camera, drawn from the flight's rain and wind by a published method, through the feed (D-145, VIS-03). Drawing only: nothing here reaches the flight.

- **Labels:** published / derived / assumed / numerical. "Published, recalled" marks a published number written from memory, not re-read here.
- **Hand numbers:** `tools/feedbench/handcalc/rain_air.py`, independent arithmetic; its output is quoted below.
- **Where the numbers live:** `Scripts/Feed/Core/RainStreaks.cs` (engine-free, tested by `tools/feedtests`); `Scripts/Feed/RainAir.cs` and `Shaders/RainAir.shader` draw them; `Scripts/App/RainView.cs` hands them the flight.

### 3.1 Sources

| Tag | Source | Used for |
|---|---|---|
| GN07 | Garg and Nayar, "Vision and Rain", Int. J. Comput. Vis. 75(1), 3-27, 2007 ([text](https://www.cs.columbia.edu/CAVE/publications/pdfs/Garg_IJCV07.pdf)), read in full | the method: a drop's light (§4.2, eq. 5-14), the streak (§4.3, eq. 15-18, appendix 10.2), the camera (§6, eq. 20-27, appendix 10.3) |
| GN05 | Garg and Nayar, "When does a camera see rain?", ICCV 2005 | the same camera analysis; read through GN07 §6 |
| GN06 | Garg and Nayar, "Photorealistic rendering of rain streaks", ACM Trans. Graph. 25(3), 2006 | the drop's oscillations; read through GN07 §9 and its note 29; not applied (3.10) |
| JD87 | Janiczek and DeYoung, "Computer programs for sun and moon illuminance", US Naval Observatory Circular 171, 1987, read in its transcription (the R package `skylight`, `src/subroutines.h` and its manual) | the clear sky's illuminance by the sun's height, day to twilight |
| KC80 | Kasten and Czeplak, "Solar and terrestrial radiation dependent on the amount and type of cloud", Solar Energy 24, 177-189, 1980 (its abstract's table) | a rain cloud's share of the clear sky's light |
| ISO 2720 | the exposure meters' constants K = 12.5 (already `RollingShutter.MeterK`) and C = 250 (published, recalled) | the scene's luminance for the camera's meter |
| MP48, A73 | Marshall and Palmer 1948; Atlas, Srivastava and Sekhon 1973 | the spectrum and the fall speed: `RainPreset`'s, as the lens and the extinction use them |
| JO20 | Jarzynski and Olano, "Hash functions for GPU rendering", JCGT 9(3), 2020 (published, recalled) | the drops' places (pcg4d) |
| AS | Abramowitz and Stegun, eq. 7.1.26 (published, recalled) | erf in the shader, error under 1.5e-7 |
| camera | the Caddx Ratel 2's product pages: 2.1 mm lens, 1/1.8" sensor, PAL shutter 1/50 to 1/100 000 s (no F-number given) | already `RollingShutter`'s; f/2.0 stays its assumption, the sensitivity of 100 is derived in 3b.3 |

Other real-time methods found: Rousseau, Jolivet and Ghazanfarpour, "Realistic real-time rain rendering", Comput. Graph. 30(4), 507-518, 2006 (each drop textured with the refracted wide-angle view; its preprint's abstract read) and Weber, Jolivet, Gilet and Ghazanfarpour, "A multiscale model for rain rendering in real-time", Comput. Graph. 50, 61-70, 2015 (not read: the archive refused the fetch). Neither is used: at the feed's resolution only a drop's mean light matters (GN07 §4.2.3), which GN07 gives in closed form.

**Not found:** a published measurement of rain through an analog FPV link. What the feed does to a speck is the port's own (its sampling, sharpening, cross-colour and grain); the pilot's flight judges it (task 2.2).

### 3.2 What the method says a small FPV camera records

- **A drop is a lens** (GN07 §4.2): it refracts 165° of what lies behind it toward the camera, 94 % of that light passing, plus a little reflected. So its brightness hardly depends on the patch it hides: against dark ground or trees it is brighter, against the sky darker.
- **A streak** (GN07 eq. 17-18): a pixel the drop crosses for τ of the exposure T changes by ΔI = (τ/T)·(Ē_r − E_b). A drop far enough to be smaller than a pixel is diluted by the share of the pixel it covers (eq. 22), a defocused one by its blur (eq. 24).
- **Visibility falls with the exposure** (GN07 eq. 27, measured there): the rain's standard deviation in the picture goes as 1/√T, each streak's contrast as 1/T.
- **This camera** (the 2.1 mm f/2 class, focused far): by day under a rain cloud it exposes 0.6-2 ms (3.5), so a 2 mm drop is a dash 5 mm long in a hover, new every field; at dusk it sits at 1/50 s and the same drop is a 13 cm streak at about 1 % of a sample, under the feed's grain past 0.4 m (3.7). The one rain reference (letter P, a dim flight; K§8.7 R2) shows no falling rain, as the method gives for its light.

### 3.3 What it reads

- **The flight's rain:** `RainField.RateMmPerHour` (the flight's draw; none when Sunny) and its `RainPreset` (the drop scale and the fall speed's constants).
- **The flight's wind at points:** `PlantAir.Air` on the flight's `WindField` at the drawn instant, as the plants read it (thread-safe on the drawn side).
- **The camera:** its pose and velocity at the drawn instant (`PoseBuffer` at `FlightScene.DrawnStep`; in the FPV view the lens's lever arm, ω × r_lens, is added), whether the field latch reads the rows in turn (`FlightScene.FieldLatched`), and the feed's read (`FeedSettings`, the render's coverage).
- **The light:** the scene's ambient probe (`RenderSettings.ambientProbe`) and the sun's height as drawn (`LookSetup.State`, else the scene's sun).
- **The seed:** the flight's, for the drops' places.

### 3.4 The drops and their motion

- **The spectrum:** the lens's 12 bins, 0.1-6 mm (`LensWater`'s edges), Marshall-Palmer's slope Λ = 3.67/(0.895·R^0.21) per mm, the intercept set so the bins carry the flight's rate at each bin's geometric-mid fall speed V = 9.65 − 10.3·e^(−0.6·D) (derived, as w21 design 3.1: N0 6 770-7 390 against the published 8 000). A drop's diameter is drawn inside its bin from the truncated exponential.
- **Spheres:** a drop is its equal-volume sphere (assumed, as GN07 §3: drops under 1 mm in radius are near spheres; larger ones flatten).
- **Velocity:** the air's at the drop plus its fall, wind(p) + (0, −V, 0) (`RainPreset`'s assumption: a drop takes the air's velocity within V/g, about 0.5 s). Relative to the camera: less the camera's velocity.
- **The wind at the drop:** the flight's field at the 8 corners of a box about the camera, 12 m across and from 6 m under to 6 m over it, its floor never under 0.5 m over the highest ground at its corners (numerical), trilinear inside and held outside.
- **Places:** per bin, a world-fixed random lattice of period L (a hash of the drop's index, its bin and the flight's seed, JO20), carried by the wind at the camera, summed over the flight's time, and by the bin's fall V·t. The camera sees the lattice's copy inside a window of side L. Frame to frame a drop moves by its velocity, so at long exposures its streaks join end to end.
- **The window** (derived): a bin's drops are drawn to its reach z_b (3.7). The frustum inside that range lies in a ball of radius z_b·sin θ_c about the point z_b·cos θ_c ahead of the camera, θ_c the frustum's corner angle (59.8° for the FPV render with its shutter margin). The window is the cube about that point with half side z_b·sin θ_c + 0.5 m: the 0.5 m lets a drop outside the frustum at the reference instant be drawn where its row reads it (numerical: 40 m/s over the half field's 9.2 ms plus the longest daylight exposure, 0.46 m).
- **Counts** (derived): N_b = n_b·L_b³.

| Rate, mm/h | 2.5 | 6.25 | 10 | 30 | 50 |
|---|---|---|---|---|---|
| Λ, 1/mm | 3.383 | 2.791 | 2.528 | 2.007 | 1.803 |
| N0, m⁻³ mm⁻¹ | 6 769 | 6 825 | 6 893 | 7 179 | 7 394 |
| Drops in the windows | 52 500 | 98 400 | 137 800 | 313 900 | 469 000 |
| Over the grain in the render, hover, sun 45° | 4 600 | 10 200 | 15 300 | 40 400 | 64 000 |
| The same at dusk (1/50 s) | 2 | 6 | 13 | 62 | 127 |

At 30 mm/h by bin:

| D, mm | Drops/m³ | Fall, m/s | Reach z_b, m | Window side, m | Drops |
|---|---|---|---|---|---|
| 0.1-0.2 | 532 | 0.19 | 0.39 | 1.67 | 2 476 |
| 0.2-0.3 | 435 | 0.76 | 0.61 | 2.05 | 3 768 |
| 0.3-0.5 | 648 | 1.49 | 1.04 | 2.80 | 14 146 |
| 0.5-0.7 | 433 | 2.43 | 1.46 | 3.53 | 19 049 |
| 0.7-1.0 | 397 | 3.42 | 2.10 | 4.62 | 39 251 |
| 1.0-1.3 | 217 | 4.45 | 2.73 | 5.72 | 40 624 |
| 1.3-1.7 | 145 | 5.43 | 3.57 | 7.17 | 53 611 |
| 1.7-2.2 | 74.7 | 6.42 | 4.63 | 8.99 | 54 298 |
| 2.2-2.8 | 30.2 | 7.33 | 5.89 | 11.18 | 42 208 |
| 2.8-3.5 | 9.77 | 8.08 | 7.36 | 13.72 | 25 249 |
| 3.5-4.5 | 2.75 | 8.70 | 9.47 | 17.36 | 14 382 |
| 4.5-6.0 | 0.41 | 9.19 | 12.62 | 22.81 | 4 816 |

### 3.5 The camera's exposure

**Superseded in part by 3b** (task 1.3b): the cloud is the rain's own by its rate (3b.6), not 0.16 for every rain; the AE meters the frame's sky (3b.9); and the flight feeds the scene's luminance to every reader (3b.7). The table below is the 0.16 cloud on the meter's surface, as 1.3 built it; the streak numbers of 3.2, 3.4 and 3.6 are at its 0.78 ms and 1/50 s.

The feed's exposure is `RollingShutter.ExposureS(L)` = K·N²/(L·S), 1/100 000 to 1/50 s, with L the scene's luminance. That signal is still a stub (0, read as sunlight's 4 096 cd/m², 1/8 192 s), so the rain takes the light a rain cloud leaves:

- **The clear sky** (JD87, published): E_clear(h) = 133 775·M(h) lux for the sun h up, with X = 753.66156, U = sin h, S = asin(X·cos h/(X + 1)), m = X·(cos S − U) + cos S and M = e^(−0.21·m)·U + 0.0289·e^(−0.042·m)·(1 + (h° + 90)·U/57.29577951). 80 015 lux at 45° (sunny-16's 81 900, the stub's own), 757 at the horizon.
- **The rain cloud** (KC80, published): an overcast of nimbostratus passes 0.16 of the clear sky's global irradiance, whatever the sun's height. Taken for the light too, and for both rain classes (assumed: JD87's own scale divides by 10 for "dark stratus"; a storm's cloud is darker than 0.16, so its exposures here are short if anything).
- **The meter** (ISO 2720): the scene's luminance is L = E·K/C = E/20, the surface an incident-light meter stands for (derived).
- **When the scene's light is measured** (`SceneLuminance` > 0, the AE loop of p4-feed 1.7), the rain reads that instead.

| Sun | Clear, lux | Rain, lux | L, cd/m² | Exposure |
|---|---|---|---|---|
| 60° | 102 945 | 16 471 | 824 | 0.61 ms |
| 45° | 80 015 | 12 802 | 640 | 0.78 ms |
| 30° | 51 263 | 8 202 | 410 | 1.22 ms |
| 20° | 30 505 | 4 881 | 244 | 2.05 ms |
| 10° | 11 080 | 1 773 | 88.6 | 5.64 ms |
| 5.3° | 4 400 | 704 | 35.2 | 14.2 ms |
| 0° | 757 | 121 | 6.1 | 20 ms (the shutter's end, from 3.97°) |

**The sun's height** is the drawn one: the look's (`LookSetup.State.SunElevationDeg`) where the scene has it, else the scene's sun light's, else 45° (assumed). The farmland keeps its own light (D-088), so its rain is exposed for that light.

**Each row's own exposure** (p7e-camera-feel): in the FPV view field row r is read (r − 143)·64 µs from the field's reference instant and exposed over the T before it, as the props are drawn. The read sweeps 61.2 rad/s down the picture, so a drop falling with it is stretched: 6.5 m/s at 0.3 m moves 21.7 rad/s and its streak is 1/(1 − 0.354) = 1.55 times as long (derived). The chase view reads every row at the reference instant.

### 3.6 A drop's look

**Its light** (GN07 eq. 14, published). At a point of its disc with incidence θ_i (x = sin²θ_i uniform over the disc's area, θ_t = asin(sin θ_i/n), k Fresnel's reflectance):

> L = (1 − k)²·L_e(r̂) + k·L_e(ŝ) + Σ_N k^N·(1 − k)²·L_e(p̂_N)

the refracted ray turned 2(θ_i − θ_t) from the line of sight, the reflected one π − 2θ_i, the ray reflected N times inside 2(θ_i − θ_t) + N(π − 2θ_t). At the feed's resolution only the disc's mean matters (GN07 §4.2.3): a kernel round the line of sight, whose Legendre factors are (numerical, 20 000 rings, 60 orders):

| Number | Value | Label |
|---|---|---|
| The refracted light's field of view, 4(90° − asin(1/n)) | 165.6° | derived; GN07 print 165° |
| The refracted share, ∫(1 − k)² | 0.881 by area, 0.917 across the radius | derived; GN07 print 94 % (the difference is not explained here) |
| The reflected share, ∫k | 0.0665 | derived (`WetOptics.EntryReflectance`) |
| k0 | 1.00000 | derived: a drop in a uniform sky is as bright as the sky |
| k1, k2 | 0.7643, 0.6252 | derived |

The environment is the scene's ambient probe: the sky and the ground's bounce to band 2. Unity keeps it as irradiance over π (bands times 1, 2/3, 1/4), so the drop's light toward the camera is the probe with its bands scaled by k0, 1.5·k1 and 4·k2 = 1, 1.146, 2.501 (derived), read along the line from the camera through the drop, never under 0. Looking level, a drop is half sky and half ground.

**Its footprint** (numerical). Three blurs act on a drop at depth z: its own disc of diameter D (variance D²/16 per axis), the lens's blur, a disc of the entrance pupil's diameter A = f/N = 1.05 mm in the drop's plane for a lens focused far (assumed: at infinity; `LensMap.PupilRadiusM`), and the feed's sample. The feed reads the render at one point per field line and tap (the thin-wire rule, p7d-tether 1.14): a tent of radius R, the feed's widest sample spacing there in render pixels, of variance R²/6. The three are drawn as one round Gaussian of the summed variance:

> σ² = D²/16 + (A/4)² + (σ_s·z)², σ_s = (R/√6)·(the render's radians per pixel)·√cos θ

θ the drop's angle off the axis (the sample's footprint across the ray is cos θ shorter along the radius; √cos θ keeps its area). At the centre σ_s = 3.914 mrad/√6 = 1.598 mrad. Without the feed R is one pixel.

**Its share of a pixel** (GN07 eq. 17, 21-24, per pixel). With û the pixel's ray, c(τ) = c0 + v·τ the drop against the camera (view space, τ from the reference instant), the drop's distance from the ray is e(τ) = |c|² − (c·û)², a quadratic with its least value s² at τ*. Over the row's exposure [τ_r − T, τ_r]:

> α = min(1, (a²/(2σ²))·e^(−s²/(2σ²))·(√π/2)·(erf x_b − erf x_a)/(x_b − x_a)), x = w·(τ − τ*)/(σ√2)

a = D/2, w the drop's speed across the ray, σ at the depth of the closest approach inside the window. The first factor is the drop's share of the sample (GN07's A, eq. 30), the last the share of the exposure it spends there (their τ/T). Summed over the picture it is the drop's solid angle whatever the speed and the exposure: a still drop gives 2πσ²·a²/(2σ²) = πa². The pixel becomes c·(1 − α) + L_drop·α in linear light.

| A 2 mm drop, 45° off the nose | Across the ray | Path in T | Peak at 1 m | Peak at 0.3 m | Shows to |
|---|---|---|---|---|---|
| sun 45°, hover | 6.5 m/s | 5.1 mm | 0.126 | 0.331 | 4.15 m |
| sun 45°, 10 m/s | 9.6 m/s | 7.5 mm | 0.096 | 0.225 | 4.09 m |
| sun 45°, 20 m/s | 15.6 m/s | 12.2 mm | 0.061 | 0.139 | 3.90 m |
| sun 10°, hover | 6.5 m/s | 36.9 mm | 0.020 | 0.046 | 1.90 m |
| sun 10°, 20 m/s | 15.6 m/s | 87.9 mm | 0.008 | 0.019 | 0.73 m |
| dusk, hover | 6.5 m/s | 131 mm | 0.006 | 0.013 | 0.41 m |
| dusk, 20 m/s | 15.6 m/s | 312 mm | 0.002 | 0.005 | none |

### 3.7 Which drops are drawn, and the far rain

- **The cut** (derived): a drop is drawn while the greatest share of a feed sample it can take, α's peak, is at least the feed's grain, σ 0.011 of full scale (`Shaders/Feed.shader`'s GRAIN, the Godot feed's). Under that even a white drop on black is inside the feed's own noise in every field.
- **A bin's reach** z_b is that of its largest drop, still against the camera, at the picture's centre: D/(2·σ_s·√(2ε)), 2.1 m per mm. Each drop is then cut by its own peak, with its own speed, the exposure and the feed's spacing where it is.
- **What the cut leaves out** (derived): the drops past it would add n·π·a⁴/(4·σ_s²·z_cut) of variance per bin at full contrast: σ 0.0017 at 2.5 mm/h to 0.0062 at 50, under the grain.
- **The far rain is the existing extinction** (w21 design 1.3 §4): Koschmieder's law is the mean of what the drops do, each hiding its share of the background and adding its own light. GN07's note 20 says the same of the drops past the visible range: an aggregate scattering "similar to fog". No veil is added.
- **Counted twice** (derived): the extinction also runs over the range where the drops are drawn, Σ β_b·z_b of optical depth: 0.0006 at 2.5 mm/h, 0.005 at 30, 0.008 at 50, under the grain. The extinction pass is left as it is.

### 3.8 How it is drawn

- **Where:** `RainAir` (static, as `WetLook`) adds one pass to the flight's scene camera before the transparents (after the sky, so the props' blur and the fiber draw over the drops), into the camera's linear colour against its depth, read only. Never on the feed's output camera: the drops are in the render the feed reads, so they take its lens, shutter track, sampling, noise and colour with the rest.
- **What:** `Shaders/RainAir.shader`, one instanced strip of 4 vertices per drop, one draw per bin. The vertex stage places the drop (3.4), finds the stretch of its path some row can see, tests it against the frustum and the cut (3.7) and spans a quad round that stretch, 3σ wide. The fragment stage is 3.6's α.
- **The stretch a row can see** (numerical): a row read at ρ sees the drop at τ only when ρ − T ≤ τ ≤ ρ. Starting from the whole field's read, the path is sampled at 5 points, the rows' reads there bound ρ, and the stretch shrinks to [ρ_min − T − pad, ρ_max + pad]; 3 rounds, pad a tenth of the bound plus the drop's own rows plus two. A drop moving slower than the read ends near T/(1 − ρ') long; one moving with the read keeps its whole path.
- **Blend:** One, OneMinusSrcAlpha on the colour; the alpha is kept.
- **Sunny draws nothing and costs nothing:** no rain field, so `RainAir` is never begun, no pass is queued and the shader is not loaded.
- **The player** carries the shader through `WetShaders.asset` (a new field, written by `WetVariants`).
- **Determinism:** the drops' places are a function of the flight's seed, the bin, the index, the flight's time and the summed wind; a paused flight holds them.

### 3.9 Tests and proof

`RainStreaksTests` (`tools/feedtests`, EditMode):

| Spec scenario | Test |
|---|---|
| Sunny draws no rain | a rate of 0 gives no bins and no drops |
| Faster flight changes the streaks | the peak of a 2 mm drop at 1 m falls from 0.126 to 0.061 between a hover and 20 m/s at 0.78 ms, and its reach from 4.15 m to 3.90 m; at 1/50 s it falls under the grain |
| Drawn from the rate and the spectrum | the bins carry the rate; the counts are 3.4's |
| By a published method | the drop's field of view 165.6°, k0 = 1; the clear sky's 80 015 and 757 lux; the exposures of 3.5; a drop's α summed over a grid of pixels is πa², still and moving |

`RainAirTests` (EditMode, Unity): Sunny begins nothing, a rain begins its classes and End leaves none; the probe's packing against `SphericalHarmonicsL2.Evaluate`; a drop in a uniform sky is as bright as the sky, and level over a sky and a ground it is their mean; the shader compiles and `WetShaders.asset` carries it.

**Owed** (the PC was on battery when this was built; nothing here has been compiled or run):
- the Unity compile and both test sets;
- `flightbench -- --golden` and `worldbench -- --golden`, identical;
- the captures through the feed, `Fpv450.RainAirStills.Run`: Rain and Severe at their classes' middles, hover and 10 and 20 m/s forward, sun 45° and dusk, each beside the dry view, with each still's share of changed pixels;
- the frame cost on AC with the power mode printed (the same tool's cost pass: the scene render with and without the drops, interleaved).

### 3.10 Limits

- **The sensor's sensitivity** sets every exposure here. Task 1.3b found the assumed 100 is the Starlight class's own at unity gain (3b.3: 105, within 63-176), and that the shutter is at 1/50 s at dusk whatever the sensor (3b.4).
- **The props and the shutter track read the same light as the drops** since 1.3b (3b.7).
- **No drop was drawn nearer than the render's near plane,** 5 cm; since 1.3b they are drawn from 1 cm (3b.8).
- **The environment is the ambient probe:** a drop does not see a wall beside it, or the sun. A probe with a point source baked in would ring (band 2 is scaled by 2.5): a ghost of it opposite. The looks' probes hold the sky and the ground's bounce, no sun. Looking straight up or down, band 2's cut misplaces about 17 % of the sky-to-ground difference (estimated for a two-tone sky and ground).
- **No shelter:** drops are drawn under roofs and inside rooms (as the wet look wets them); walls hide what is behind them.
- **No oscillations** (GN06): under an overcast a streak's inner pattern is weak, and near drops are defocused (GN07 note 29).
- **A resolved, frozen drop** nearer than about 0.4 m is a Gaussian clipped at 1 and loses up to 15 % of its weight.
- **The lattice repeats** every L_b in each direction; the bins' periods differ, so the whole does not.
- **The wind carries a bin as one:** the lattice moves with the wind at the camera, while each drop's streak follows the wind where it is.
- **Between rows** the camera's turn is the feed's (its shutter track); a drop's row is taken in the reference camera's picture, as the props'.
- **The props' wash** does not move the drops.
- **Without the feed** (a review build's F) the same drops are drawn, cut for the feed's sampling.

## 3b. The FPV camera's exposure, and the rain it shows (task 1.3b, tech artist)

Task 1.3 exposed its drops for an assumed sensor (ISO 100 at unity gain) under one cloud for every rain. This section asks what the modelled camera really runs, and where "I barely see the rain" comes from.

**The answers:**
- **The sensor is not the cause.** The Starlight class's published sensitivity and saturation, with the level the camera's AE holds, give a sensitivity of 105 on the meter at unity gain (63-176): the assumed 100 stands. "Starlight" is gain and low noise past the shutter's end, not a faster base (3b.3).
- **The AE is shutter first** (3b.4): by day the gain is at unity and the shutter does the work, 0.1-2 ms; from about 500 lux down it is at 1/50 s.
- **The rain's cloud is its own** (3b.6): the light under a rain follows from its rate. A heavier rain's cloud is darker, so its exposure is longer, and a longer exposure makes a drop's streak longer and fainter, never brighter (GN07 eq. 17: the share is τ/T).
- **The AE meters its frame** (3b.9): under a cloud the sky in the picture is 4.2 times the ground, so a level camera exposes 2.6 times shorter than one looking at the ground.
- **Where "barely visible" comes from** (3b.8): the lens and the picture's resolution. A drop is as wide as a field line only within 0.26 m per mm of its diameter, so the rain a 2.1 mm PAL camera shows is the few drops within half a metre. By day that is 5-30 clear dashes and 150-360 faint ones a field in Rain, 12-70 and 400-1 300 in the storm. With the shutter at 1/50 s it is nothing, which is what reference P shows.
- **One light for every reader** (3b.7): the flight sets the scene's luminance from this law, so the props, the plants' pieces, the shutter's track and the rain are exposed alike.

- **Labels:** published / derived / assumed / numerical / measured (the pilot's footage, by letter). "Recalled" marks a published number written from memory; "search excerpt" one read only in a search result's quotation.
- **Hand numbers:** `tools/feedbench/handcalc/camera_exposure.py`, independent arithmetic; its output is quoted below.
- **Where the numbers live:** `Scripts/Feed/Core/RollingShutter.cs` (the light's law, the frame's sky, the exposure), `Scripts/Feed/Core/RainStreaks.cs` (the rain's cloud, the nearest drop), `Shaders/RainAir.shader` (the near drops), `Scripts/App/FlightScene.cs` (`Expose`, `Meter`: where the signal is fed).

### 3b.1 Sources

| Tag | Source | Used for | Read |
|---|---|---|---|
| R2 | Caddx Ratel 2, the maker's specification list as a retailer prints it ([readymaderc.com](https://www.readymaderc.com/products/details/86888-caddx-ratel-2-starlight-analog-camera-black-with-2-1-lens)) | the camera's published numbers | read; the maker's own page refused the fetch |
| BR2 | Caddx Baby Ratel 2 user manual, the EU importer's English edition ([rotorama.com](https://www.rotorama.com/assets/docs/cceb27227ad5fca864de5ca2565e099a/46382-1/caddx-baby-ratel-2-manual-en.pdf)) | the same sensor class's OSD menu | read |
| S290 | Sony, IMX290LQR / IMX291LQR flyer ([copy](https://www.pierro-astro.com/images/fichiers/IMX290.pdf)) | the STARVIS definition, the pixel, the low-light samples' gains | read; its characteristics table (1 300 mV, 914 mV) only as a search excerpt |
| S385 | Sony's catalogue, IMX385LQR | 2 350 mV over 1/30 s, saturation 1 210 mV | search excerpt |
| ISO | ISO 2720 (K = 12.5, C = 250, q = 0.65), ISO 12232 (S_sat = 78/H_sat), ITU-R BT.601's transfer curve | the meter and the sensor's speed | recalled |
| OL | Oscar Liang, "FPV Camera Settings Explained" ([oscarliang.com](https://oscarliang.com/fpv-camera-settings)) | the shutter left on auto, the AGC off or low by day | read |
| AX | Axis, "Troubleshooting guide for image quality" ([help.axis.com](https://help.axis.com/troubleshooting-image-quality)) | "As the light decreases, the shutter speed needs to be slower"; gain adds noise; a device favours low noise or low blur | read |
| HI | HiSilicon's ISP development guide (hiascend.com) | a shutter-first and a gain-first allocation both exist | search excerpt; the pages came back empty |
| RH08 | Roebeling and Holleman, "Validation of rain rate retrievals from SEVIRI using weather radar observations", EUMETSAT conference 2008 ([KNMI](https://cdn.knmi.nl/system/data_center_publications/files/000/068/187/original/paper_darmstadt_roebeling_v3.pdf)) | its eq. 2, Wentz and Spencer 1998's LWP = 180·(1 + √(H·R)); raining water clouds: an effective radius over 16 µm, over 150 g/m² | read |
| ST78 | Stephens 1978, τ = 3·L/(2·ρ·r_e) | a cloud's optical depth from its water | recalled |
| EDD | Eddington's two-stream transmittance of a cloud that absorbs nothing, (2 + 3·μ0)/(4 + 3·(1 − g)·τ) (Shettle and Weinman 1970; Meador and Weaver 1980) | the light a cloud passes | recalled |
| FBW | Fitzpatrick, Brandt and Warren, "Transmission of solar radiation by clouds over snow and ice surfaces", the AMS conference paper | the form checked: (a + b·cos θ)/(1 + (c − d·α)·τ), a ratio to the clear sky at the same sun, raised by the ground's reflection | read; its coefficients are not in that copy |
| CIE | the CIE standard overcast sky (Moon and Spencer 1942): L = Lz·(1 + 2·sin e)/3, E = 7π·Lz/9 | the sky in the frame | recalled |
| WIKI | Wikipedia, "Daylight", its table: a typical overcast day at midday 1 000-2 000 lux, the thickest storm clouds at midday under 200 | a check on the cloud | read; those rows are uncited there |
| JD87, KC80, GN07 | as 3.1 | the clear sky, the overcasts 0.10 and 0.16, the method | as 3.1 |
| footage | `docs/reference-notes/video-feed.md` C1, C4, N13; `docs/knowledge.md` §8.7 | the AE as the pilot's cameras show it | the notes |

**Not found:** the Ratel 2's sensor model, its lens's f-number, what its OSD's AE "ADVANCED" page holds, a published exposure program for any analog FPV camera, a measurement of illuminance under a thunderstorm with its rain rate, and a measurement of falling rain through an analog FPV link.

### 3b.2 The camera

The project models the Caddx Ratel 2 (`RollingShutter`, p7e-camera-feel design 4; its lens in `reference-notes/lens-drops.md` §8).

| Number | Value | Label |
|---|---|---|
| Sensor | 1/1.8 inch "Starlight HDR"; the model is not given | published (R2) |
| Resolution | 1 200 TVL; PAL or NTSC, 16:9 or 4:3 | published (R2) |
| Lens | 2.1 mm, 165°; no f-number given | published (R2); f/2.0 stays assumed (the 2.1 mm class's) |
| Electronic shutter | PAL 1/50 to 1/100 000 s | published (R2): `MinExposureS`, `MaxExposureS` |
| S/N ratio | over 60 dB "(AGC off)": an AGC exists | published (R2) |
| Minimum illumination | 0.0001 lux; no f-number, level or gain given | published (R2); not a sensitivity (3b.3) |
| WDR | "Super WDR (HDR)"; the menu's item is D-WDR, open or close | published (R2, BR2): one exposure, a tone curve (assumed from the menu's name) |
| Noise reduction, day and night | 3DNR; auto, colour, black and white, external | published (R2, BR2) |
| The AE menu | brightness 0-30, exposure mode GLOBE or BLC, BLC 1-8, ADVANCED | published (BR2); GLOBE meters the whole picture |
| PAL's timing | 64 µs a line, 20 ms a field, the rows read in turn | published / assumed, p7e-camera-feel design 4 |

### 3b.3 The sensor's sensitivity

- **What a sensor's data sheet gives** (S290, S385, published): the signal under a 706 cd/m² light box through an F5.6 lens over 1/30 s, and the saturation signal. STARVIS is defined on that test: 2 000 mV or more per µm² over 1 s (S290, read).
- **The test's exposure** (derived): the lens lights the sensor with π·L/(4·N²) = 17.68 lux, 0.589 lux·s over 1/30 s; a real lens and the test's infrared filter pass 0.8-1 of it (assumed).
- **The saturation speed** (derived, ISO 12232): S_sat = 78/H_sat with H_sat the test's exposure times saturation over signal.
- **On the camera's meter** (derived): a K = 12.5 meter puts the frame's mean at q·K/78 = 0.104 of saturation. The pilot's cameras hold the output's mean at 0.47-0.55 of full scale (measured, C1), which is 0.19-0.31 of the sensor's range through a video transfer curve (BT.601's, or a 2.2 gamma). So the meter's sensitivity is S = 0.104·S_sat over that share.

| Sensor (the class's two ends) | Signal, mV | Saturation, mV | S_sat | On the meter |
|---|---|---|---|---|
| IMX385, 3.75 µm, type 1/2 | 2 350 | 1 210 | 257-321 | 86-176 |
| IMX290 / IMX291, 2.9 µm, type 1/2.8 | 1 300 | 914 | 188-235 | 63-129 |

- **The 12 cases** (two sensors, the lens passing 1 or 0.8, the AE's mean at 0.19, 0.25 or 0.31): 63 to 176, median 105. `RollingShutter.Sensitivity` stays 100, relabelled derived.
- **A check** (derived): at S = 100, 400 lux through F1.4 needs 12 ms, inside the 16.7 ms frame of the flyer's 60 frames/s sample at 0 dB; its 0.08 lux sample at F1.4 and 30 frames/s needs 65 dB, and its captions read 48 and 63 dB (S290, read; which caption is which sample's is not clear in the text).
- **"Starlight" and 0.0001 lux:** holding the frame at 0.08 lux needs 76 dB at f/2 and 1/50 s, at 0.0001 lux 134 dB (derived). The published minimum illumination names no f-number, level, gain or frame accumulation, so it cannot be turned into a sensitivity. The class's low-light reach is its gain and its low noise.
- **What a different sensitivity would do** (derived): under a 6.25 mm/h rain's cloud with the sun 45° up, 1.6 ms at 63, 1.0 ms at 100, 0.58 ms at 176 on the meter's surface. Every case is a frozen dash by day.

### 3b.4 The auto-exposure

- **Ranges:** the shutter 1/50 to 1/100 000 s (published, R2); the gain to the sensor's and the processor's limit (the class's flyer shows 48 and 63 dB, S290; the Ratel 2's own is not published).
- **The order: the shutter first** (assumed, on this evidence):
  - by day the gain can be off: the settings guide leaves the shutter on auto and the AGC off or low for day flying (OL, published);
  - the surveillance processors these cameras are built on lengthen the shutter as the light falls and add gain for what it cannot give (AX, published; HI names both orders);
  - the pilot's footage is crisp in sun at rates that smear heavily in a dark interior (measured, C4, letters B, G and E): the shutter lengthens there, which a gain-first camera this sensitive would not do;
  - reference P, the rain flight, is dim (its frame at about half the dry clips' level), steps in level as dim light does (N13), and shows no falling rain (K§8.7 R2): a shutter at its end with little gain behind it.
- **The shutter's end** (derived): 1/50 s under K·N²/(S·T) = 25 cd/m², which is 500 lux on the meter's surface. From there the gain takes the rest: 12-26 dB under a rain's cloud with the sun on the horizon, 47 dB with it 3° under, and the picture dims where the gain ends.
- **`RollingShutter.ExposureS` is unchanged:** K·N²/(L·S), clamped to the shutter's range.

### 3b.5 The law, from the light to the exposure

1. **The clear sky's light** by the sun's height, JD87 (published; 3.5).
2. **The cloud's share** of it: 1 under a clear sky, the rain's own under a rain (3b.6).
3. **On the meter's surface** (ISO 2720, derived): L = E·K/C = E/20, a surface of 15.7 % reflectance. `RollingShutter.SceneLuminance(sun, share)`.
4. **In the camera's frame** under a cloud (3b.9): times `RollingShutter.OvercastFrame(pitch)`, 1 looking at the ground to 2.6 level.
5. **The exposure:** `RollingShutter.ExposureS`.

A night's light is not modelled: the luminance is never under 10⁻⁶ cd/m² (numerical), since 0 reads as unmeasured and would take the daylight's exposure.

| Sun | Clear | Rain 6.25 mm/h, at the ground / level | Storm 30 mm/h, at the ground / level | Task 1.3's 0.16 |
|---|---|---|---|---|
| 60° | 0.097 ms | 0.71 / 0.27 ms | 1.30 / 0.50 ms | 0.61 ms |
| 45° | 0.125 ms | 1.02 / 0.39 ms | 1.86 / 0.72 ms | 0.78 ms |
| 30° | 0.195 ms | 1.87 / 0.72 ms | 3.42 / 1.32 ms | 1.22 ms |
| 20° | 0.328 ms | 3.63 / 1.40 ms | 6.65 / 2.56 ms | 2.05 ms |
| 10° | 0.903 ms | 12.0 / 4.62 ms | 20 / 8.45 ms | 5.64 ms |
| 0° | 13.2 ms | 20 ms | 20 ms | 20 ms |

The shutter is at its end with the sun 0.65° under the horizon under a clear sky; 7.4° up under the cloud of 6.25 mm/h looking at the ground (3.7° level); 10.6° up under the storm's (5.9° level). The stand-in's sunny-16 (4 096 cd/m², 122.1 µs) is a clear sky with the sun 45° up to 2.4 % (4 001 cd/m², 125.0 µs).

### 3b.6 The rain's cloud by its rate

Task 1.3 took a nimbostratus's 0.16 of the clear sky (KC80) for both rain classes, an assumption. A rain's cloud holds the more water the harder it rains, and passes the less light:

1. **The liquid water over a rain** (published, Wentz and Spencer 1998 as RH08 quotes it): L = 180·(1 + √(H·R)) g/m², R in mm/h, H the rain column's height in km. H = 2.3 km, the standard atmosphere's freezing level (derived: 15 °C over 6.5 K/km; assumed for the flight's day).
2. **Its optical depth** (published, ST78): τ = 3·L/(2·ρ·r_e), r_e = 16 µm (published, RH08: a raining water cloud's drops are over 16 µm; taken for the whole column, assumed).
3. **The light it passes** (published, EDD): (2 + 3·sin h)/(4 + 3·(1 − g)·τ) with the sun h up, g = 0.86 for cloud drops in the visible (published, recalled); under the horizon sin h is taken as 0 (numerical).
4. **The ground's light sent back** (derived): divided by 1 − α·(1 − t_d), the cloud returning what the ground reflects, t_d = 4/(4 + 3·(1 − g)·τ) its diffuse transmittance and α = 0.13 the look's ground (`Settings/Sky/sky_model.json`, assumed there).
5. **As a share of the clear sky's light** at the same sun (assumed: the clear air's own losses are the same above the cloud; FBW define their transmittance so).

`RainStreaks.CloudShare(rate, sun)`:

| Rate, mm/h | Water, g/m² | Depth | Sun 60° | 45° | 30° | 20° | 10° | 0° |
|---|---|---|---|---|---|---|---|---|
| 2.5 | 612 | 57 | 0.184 | 0.165 | 0.140 | 0.121 | 0.101 | 0.080 |
| 6.25 | 862 | 81 | 0.137 | 0.123 | 0.104 | 0.090 | 0.075 | 0.060 |
| 10 | 1 043 | 98 | 0.116 | 0.104 | 0.088 | 0.076 | 0.063 | 0.050 |
| 30 | 1 675 | 157 | 0.075 | 0.067 | 0.057 | 0.049 | 0.041 | 0.033 |
| 50 | 2 110 | 198 | 0.060 | 0.054 | 0.046 | 0.040 | 0.033 | 0.026 |

- **Against the published overcasts** (derived): KC80's nimbostratus, 0.16, is this law at 2.8 mm/h with the sun 45° up, and JD87's "dark stratus", 0.10, at 11 mm/h: both inside the Rain class. WIKI's rows are darker than every overcast here (1 000-2 000 lux is 0.012-0.025 of the clear sky at 45°, against this law's 5 400 lux under 30 mm/h); they are uncited there and are not used. If they hold, the exposures are longer still.
- **How sure** (derived): the drops' radius moves it most: 0.095-0.174 at 6.25 mm/h and 0.051-0.098 at 30 for 12-24 µm.
- **The Severe thunderstorm takes its own cloud by its rate,** with no class switch: 0.104-0.054 over its 10-50 mm/h against Rain's 0.165-0.104.
- **A thunderstorm's ice** above the rain column is not in that water path (assumed left out): its cloud is at least this dark.

### 3b.7 One light for every reader

`IFeedSignals.SceneLuminance` was a stub at 0, read as sunlight's 1/8 192 s by the props, the plants' pieces and the shutter's track, while task 1.3's drops took their own exposure. It goes live for flights from the law above: `FlightScene.Expose` (at each flight and each preview, where the look is applied) takes the sun's height as drawn (the look's, else the scene's sun light's, else 45° assumed) and the flight's rain rate, and `FlightScene.Meter` (each drawn instant) the frame's sky by the camera's pitch.

- **It stays the stub's signal** (`FlightFeedSignals.SceneLuminance` returns the stub's, as the time of day does): it is the drawn light's by a law, not the render's measure, which is p4-feed 1.7's AE loop. The log says so (`[Flight] light: ...`).
- **The feed's port is untouched** (D-026): the feed does not read this signal (its grain, its saturation and N13 are 1.7's); only the four readers below do.
- **Unchanged:** the noclip explorer and the stills tools that keep their own stub (the pieces', the lens rain's), which stay at 1/8 192 s; `PropFields` takes the flight's light so its stills show the change (noon is Sunny's, overcast a Rain at its class's middle, level).

**What changes in the look** (derived; a blade's turn at the hover's 8 755 rpm; the camera's turn in render pixels and the track's taps):

| Flight | Exposure before | After | A blade's turn | A 300 °/s yaw | A 100 °/s yaw |
|---|---|---|---|---|---|
| Sunny, sun 45° | 0.122 ms | 0.125 ms | 6.4° → 6.6° | 0.6 px, 1 tap | 0.2 px |
| Sunny, sun 30° | 0.122 | 0.195 | 10° | 1.0 px, 1 tap | 0.3 px |
| Sunny, sun 20° | 0.122 | 0.328 | 17° | 1.7 px, 2 taps | 0.6 px |
| Sunny, sun 10° | 0.122 | 0.903 | 47° | 4.6 px, 5 taps | 1.5 px, 2 taps |
| Rain 6.25 mm/h, sun 45°, level to the ground | 0.122 | 0.39-1.02 | 21-53° | 2.0-5.1 px, 2-6 taps | 0.7-1.7 px, 1-2 taps |
| Storm 30 mm/h, sun 45° | 0.122 | 0.72-1.86 | 38-98° | 3.6-9.4 px, 4-8 taps | 1.2-3.1 px, 2-4 taps |
| Rain, sun 20° | 0.122 | 1.4-3.6 | 73-191° | 7-18 px, 8 taps | 2.4-6.1 px, 3-7 taps |
| Storm, sun 20° | 0.122 | 2.6-6.7 | 134-349° | 13-34 px, 8 taps | 4.3-11 px, 5-8 taps |
| Any, the shutter at its end | 0.122 | 20 | 1 051°: a whole disc | 101 px, 8 taps | 34 px, 8 taps |

- **The props:** from near-frozen blades to a wedge in rain, a disc in dim light.
- **The plants' pieces:** their sweep over the exposure grows by the same factor.
- **The shutter's track:** the scene, the drops with it, smears with the camera's turn within the exposure (C4): nothing visible in sun, 2-9 px at a full-stick yaw in a rain by day, tens of pixels in dim light.
- **The track's 8 taps** are a pixel apart only to an 8 px sweep (p7e-camera-feel design 5). Past it they are copies up to 12.6 px apart at 300 °/s and 1/50 s: a limit that was never reached while the stub held, and needs its still (3b.10).
- **The feed's cost** rises with the taps: up to 8 scene reads a field pixel where the stub had 1. To be measured (3b.10).
- **The farmland** keeps its own light (D-088): its sun's height is the scene's, so Sunny's exposure there is the clear column at that height, and a rain's the rain columns under it.

### 3b.8 What the camera shows of the rain

**Why little** (derived, GN07 §6's camera analysis for this lens):
- **A drop is as wide as a field line** (3.91 mrad) at 0.26 m per mm of its diameter: a 2 mm drop at 0.51 m. Beyond that it takes (that distance over its own)² of a sample. An ordinary video lens of 20 mm on 10 µm pixels holds that size to 4 m, eight times as far.
- **The lens's blur is the pupil's width, 1.05 mm, in the drop's own plane at every distance** (focused far): a drop over a millimetre is sharp wherever it is; a smaller one is spread over the pupil's width. Within centimetres that width is large in the picture: a 0.5 mm drop 3 cm off is 5.9 lines wide at half its height and still takes 0.36 of a sample.
- **How many are near** (derived, the picture's frustum holds 1.243·z³ m³): drops over 1 mm within 0.3 m, about 5 at 6.25 mm/h, 17 at 30, 25 at 50; within 0.1 m, 0.2, 0.6 and 0.9. Drops of all sizes between 1 cm and 5 cm, 0.30, 0.48 and 0.56.
- **A drop's light** is half the sky and half the ground when the camera is level (3.6): 2.1-3.8 times the ground under an overcast, 0.6 of the sky. Over the ground it is a bright dash; over the sky a faint dark one.
- **The exposure** (GN07 eq. 17): a drop crossing a sample in less than the exposure takes the share τ/T of it. A longer exposure makes the streak longer and its share smaller in proportion; the visibility of the whole falls as 1/√T.

**The drops between the lens and the render's near plane.** Task 1.3 cut a drop's path at the render's near plane, 5 cm (`FlightScene`): a limit of the drawing, not of the camera. `RainStreaks.NearestM`, 1 cm (assumed: nearer, a drop is on the glass or the barrel, whose face is 7 mm in radius and whose glass stands 3.8 mm ahead of the pupil; the lens's water is `LensWater`'s), is the nearest drawn now. A drop nearer than the near plane is drawn at that plane's depth: nothing of the scene is nearer, and the fragment's ray is the pixel's whatever the depth. By day these are wide soft streaks: in a hover 0.2-0.5 a field (11-23 a second), 4-5 lines wide and 9-18 long; at 20 m/s 0.08-0.11 a field (4-5 a second), 5-7 wide and 45-100 long.

**What a field shows** (derived, numerical: a level camera's picture, the drops by the greatest share of a feed sample each takes; "clear" 0.2 and over, "faint" 0.05 and over, with the mean length in field lines; the hand script's section 7):

| Rain, light, flight | Before: exposure, clear, faint | After: exposure, clear, faint |
|---|---|---|
| Rain 6.25 mm/h, sun 45°, hover | 0.78 ms: 10 (4 lines), 300 (2) | 0.39 ms: 28 (3), 360 (2) |
| Rain, sun 45°, 20 m/s | 0.78 ms: 3.5 (4), 125 (3) | 0.65 ms: 5 (4), 157 (3) |
| Rain, sun 20°, hover | 2.05 ms: 0.1, 62 (6) | 1.40 ms: 0.8 (10), 168 (4) |
| Rain, sun 20°, 20 m/s | 2.05 ms: 0.6, 26 (5) | 2.33 ms: 0.4, 21 (5) |
| Rain, dusk (sun 0°) | 20 ms: none | 20 ms: none |
| Storm 30 mm/h, sun 45°, hover | 0.78 ms: 61 (4), 1 270 (2) | 0.72 ms: 72 (4), 1 310 (2) |
| Storm, sun 45°, 20 m/s | 0.78 ms: 25 (4), 700 (3) | 1.19 ms: 12 (4), 415 (4) |
| Storm, sun 20°, hover | 2.05 ms: 1 (12), 370 (5) | 2.56 ms: 0.2 (16), 196 (6) |
| Storm, sun 20°, 20 m/s | 2.05 ms: 4 (4), 174 (5) | 4.26 ms: 1 (4), 46 (6) |
| Storm, dusk | 20 ms: none in a hover, 1 faint streak at 20 m/s | the same |

- **Before:** task 1.3 as built: the 0.16 cloud on the meter's surface, no drop nearer than 5 cm.
- **After:** the rain's own cloud in the camera's frame (level in a hover; the nose 17° down at 20 m/s, assumed for the table: 0.06 m² of drag area on the 4.8 kg build), the drops from 1 cm.
- **The cloud alone,** with the camera looking at the ground, would thin the rain: 4 clear dashes in Rain's hover and 2 in the storm's (the script's "cloud" rows). The frame's sky gives them back.
- **At dusk the method shows nothing,** before and after: at 1/50 s a drop is a streak across 60 lines or more at a hundredth of a sample, under the grain. Reference P, the one rain flight, shows no falling rain in any frame.

**What the method leaves out** (each would add to the rain's visibility; none is built here):
- **A near drop's own picture.** A drop is a lens (GN07 §4.2): a resolved one shows the sky in its lower half and the ground in its upper. Its mean is drawn; its bright half is 1.7 times that against the ground, and its dark half would show against the sky. It matters for the drops 3 lines wide and over: 1-3 a field.
- **The feed's sample.** The feed reads the render through a tent two lines across (the thin-wire rule); a sensor row is a box one line across, which gives a speck twice the peak on half the samples.
- **The camera's processing:** its sharpening is the feed's; its gamma and its AE on the picture are p4-feed 1.7's.
- **Water flung by the props and the airframe,** and the splashes on the ground (the proposal's non-goals).

### 3b.9 The frame the AE meters

- **The AE holds the frame's mean,** sky included: in the footage the mean barely moves while the sky's share changes, and the ground darkens when sky enters (measured, C1).
- **Under an overcast the sky is brighter than the ground** by more than under a clear sky: the CIE overcast sky's mean from the horizon to the picture's top (31.7°) is 0.210·E, against the meter's surface's 0.050·E: 4.20 times (derived). Under a clear sky the sky's luminance is about the sunlit ground's (assumed: sunny-16's own premise), so Sunny keeps the meter's surface.
- **By the camera's pitch** (`RollingShutter.OvercastFrame`): the sky's share of the picture is ½ + pitch/(2 × 31.7°) (numerical: the rows as equal steps of elevation over a level horizon, no roll; assumed: nothing hides the sky), at the overcast sky's mean over its band in the picture; the rest at the meter's surface.

| The camera's pitch | 31.7° down | 17° down | 9° down | level | 10° up | 31.7° up |
|---|---|---|---|---|---|---|
| The frame over the meter's surface | 1.00 | 1.56 | 2.00 | 2.60 | 3.39 | 5.45 |

- **Each drawn instant** (`FlightScene.Meter`): the luminance is the flight's light times that factor at the body's pitch (the camera's, at 0° uptilt). The AE's lag (0.3-0.8 s, C1) is left out: the exposure follows the pitch at once, which changes the blur's length, never the picture's level.

### 3b.10 Tests and proofs

`RollingShutterTests` (`tools/feedtests`, EditMode): the drawn light sets the exposure (4 001 cd/m² and 125.0 µs under a clear sky at 45°; 0.781 ms under a 0.16 cloud, 4 taps a row at 300 °/s; the shutter's end at 25 cd/m²; a night is never 0); an overcast sky in the frame shortens it (2.60 level, 1.56 at 17° down, 1 with the horizon at the top, never less with more sky).

`RainStreaksTests`: the rain's cloud (the table's shares; KC80's 0.16 at 2.8 mm/h and JD87's 0.10 at 11; the exposures 1.017 and 1.861 ms; the shutter's end from 7.40° down; a higher sun never lengthens the exposure, a heavier rain always does); a drop near the lens is as wide as the pupil's blur. The streak numbers of 3.6 are kept at their 0.781 ms.

**Owed** (the PC was on battery: nothing here has been compiled or run):
- the Unity compile, `dotnet test tools/feedtests` and the EditMode tests;
- `flightbench -- --golden` and `worldbench -- --golden`, identical (nothing here reaches the flight);
- `Fpv450.RainAirStills.Run`: day and dusk, Rain and Severe, hover and 10 and 20 m/s, with each still's share of changed pixels, to set against the table of 3b.8; and the near drops seen (a wide soft streak in about one field of three);
- `Fpv450.PropFields.Run` before and after: noon (no visible change expected) and overcast (0.39 ms against 0.122 ms: the blades' wedge);
- the shutter's track in dim light: a 300 °/s yaw at 1/50 s through the feed (`NoclipFeed`'s cost run takes an exposure), for the 8 taps' copies;
- the frame cost on AC with the power mode printed: the drops (the near ones are few but large on screen), and the feed's field pass at 2, 4 and 8 taps against the 1.0 ms budget;
- `python tools/hygiene/precommit.py --tree HEAD`.

### 3b.11 Limits

- **The scene's light is the drawn sky's by a law,** not the render's measure. Trees, walls and hills that hide the sky, a room, the sun in the frame: none moves the exposure until p4-feed 1.7 measures the render.
- **The AE has no lag** and no gain here: the grain does not rise at the shutter's end, and the picture does not dim (the feed's own, 1.7).
- **The rain's cloud** is a liquid cloud over a 2.3 km rain column with 16 µm drops: ±40 % by the drops' radius; a thunderstorm's ice is left out; the rate holds for the flight, so the cloud does.
- **The farmland's sun shines in its rain** (D-088): the exposure takes the rain's cloud, the picture keeps the friend's light.
- **The camera's sensor, f-number and AE program are the class's,** not the Ratel 2's own: a stop either way moves every exposure here by that stop and leaves the picture a frozen dash by day.
- **The near drops** are drawn as their footprint's Gaussian, not the pupil's disc, and at the near plane's depth: a prop or the airframe nearer than 5 cm would not hide them (none is: the lens stands ahead of the plates).
- **The table of 3b.8 is arithmetic,** not a capture: a level camera, the picture's rays at the centre's sample, each size class at its mid drop. The captures decide.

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

## 1.6 Steep drops drawn (task 1.6, tech artist)

D-147: each flight draws its lens as bare glass or a water-repellent coating at a drawn wear (task 1.5). On a coating a drop stands as a steep bead, and the feed's drawing (`Feed/Core/LensMap`, the lens passes of `Shaders/Feed.shader`) could not hold one: the map took receding angles under 90° only and described every cap as a height over the glass. This section says how a cap at any angle is held and drawn, by Snell's and Fresnel's laws through the pass's pupil rays, and how a bare lens stays drawn exactly as before.

- **Labels:** published, derived, assumed, numerical, as in `docs/reference-notes/lens-drops.md`.
- **Hand numbers:** `tools/feedbench/handcalc/lens_drops_steep.py`, quoted as "hand". Its output is the source of every derived number below.
- **Read from 1.5:** `LensWater.Spec` is the flight's drawn lens (`RecedingAngle`, `AdvancingAngle`); `LensView` already builds the map from `Spec.RecedingAngle`, so it does not change. A drop is still `Radius` and `Height` with tan(θ/2) = Height/Radius, now up to the advancing angle, so Height can exceed Radius.

| Lens (1.5's numbers) | Receding | Advancing |
|---|---|---|
| Bare glass | 20° | 50° |
| Coating, worn out | 29° | 79° |
| Coating, fresh | 97° | 109° |

### 1. A cap at any angle (derived)

A drop's water is a segment of a sphere over its patch of radius r, at any contact angle θ, past a hemisphere as well:

> h = r·tan(θ/2), R = (r² + h²)/2h = r/sin θ, the sphere's centre at h − R = −R·cos θ over the glass, V = π·h·(3r² + h²)/6

Under 90° the centre lies under the glass and the cap is widest at its contact line. Past 90° the centre lies over the glass, the bead is widest at its equator (radius R, at the centre's height) and overhangs dry glass between r and R.

| θ | h / r | R / r | centre / R | V / r³ | r for 0.1 mm³ | r for 1 mm³ |
|---|---|---|---|---|---|---|
| 20° | 0.176 | 2.924 | −0.940 | 0.280 | 0.710 mm | 1.529 mm |
| 29° | 0.259 | 2.063 | −0.875 | 0.415 | 0.622 | 1.340 |
| 50° | 0.466 | 1.305 | −0.643 | 0.786 | 0.503 | 1.084 |
| 79° | 0.824 | 1.019 | −0.191 | 1.588 | 0.398 | 0.857 |
| 97° | 1.130 | 1.008 | +0.122 | 2.532 | 0.341 | 0.734 |
| 109° | 1.402 | 1.058 | +0.326 | 3.645 | 0.302 | 0.650 |

Hand: the water of a 109° cap summed by discs is 3.64494 r³ against the formula's 3.64494 r³.

### 2. Where a height over the glass stops describing a cap (derived)

Today's map holds, per texel, the distance to the contact line and the surface's slope and curvature, and the pass bends each ray at the slope found straight over the ray's point on the glass. Three things end that:

| | 20° | 29° | 50° | 79° | 89° | 97° | 109° |
|---|---|---|---|---|---|---|---|
| The rim's slope, tan θ | 0.36 | 0.55 | 1.19 | 5.14 | 57 | none | none |
| A ray's shift in the water before it meets the surface, at most | 0.07 r | 0.10 r | 0.18 r | 0.32 r | 0.38 r | 0.44 r | 0.54 r |
| A ray from dry glass meets the cap | no | no | no | yes | yes | yes | yes |

- **Past 90°** the surface has two sheets over the glass between r and R, and its slope is infinite at the equator. No height or slope exists there.
- **The shift:** the steepest ray of the picture meets the glass 28.74° from its normal (hand: the picture's border, the pupil's rim), 21.15° in the water. Over a cap of height h it lands up to h·tan 21.15° from where the height field looks for its slope. Lens-drops.md §8 leaves this out for the 20° caps; at 97° it is 0.44 r.
- **Rays from dry glass:** a cap steeper than 90° − 28.74° = 61.3° turns a part of its surface down toward a leaning ray, which leaves dry glass, enters the cap from the air and crosses it. Under a bead's overhang every ray does.

### 3. What replaces it: the cap itself (derived; the layout numerical)

A steep lens's map holds, per cell, the cap whose outline is nearest: its sphere. The pass then meets that sphere with each ray, so no height, slope or curvature is stored or interpolated.

- **A cell** is two texels side by side (94 × 47 µm, 96 × 192 cells over the clear square; numerical). The map stays `LensMap.Size` square RGBA floats, so its texture and upload do not change.
  - Texel A: the cap's centre from the cell's centre (X, Y, mm), the sphere's centre over the glass (mm), the patch's radius (mm; 0 for dry glass). The patch's radius is held and not the sphere's: a sheet an impact has just spread is a cap of a sphere metres across, and R² less the centre's height squared would lose the patch in single precision. The pass takes R as √(patch² + centre²) and the ray's quadratic from the contact line (numerical).
  - Texel B: the cap's stretch (three numbers, below), and the distance from the cell's centre to the cap's outline (mm, + inside), which decides between two caps reaching one cell.
- **A sliding drop's cap** is today's: the round cap's surface over an elliptical patch e times as long as wide, which is an ellipsoid with half-axes R·√e, R/√e and R. Under the stretch S = a·aᵀ/√e + (1 − a·aᵀ)·√e of the glass's two directions (a the long axis; S symmetric, det 1) it is the sphere of radius R again. The pass intersects in the stretched frame, where the ray stays a line, and takes the true surface's normal as S·(p − c). A round drop has S = 1.
- **The outline** is the cap's widest circle: the contact line under 90°, the equator past it.
- **The reach:** a ray leaning α toward a cap can meet it from up to (R + z_c·sin α)/cos α − outline past the outline (derived; z_c the centre's height). The map writes each cap that far out, at α = 30° (numerical: over the steepest 28.74°), plus a ray's share of the pupil (0.131 mm) and half a cell's diagonal (52 µm). It is none for a cap under 90° − α, whose surface nowhere faces the ray. Hand: none at 50°, 0.063 R at 79°, 0.225 R at 97°, 0.343 R at 109°.
- **Laid over the dome as today:** the cap's place along the glass and its centre's height are taken in the glass's own axes at each ray's point (its normal and its two directions along X and Y), so the contact angle is against the local glass, as the height field's slope was.
- **A trail's pearls** follow from the same laws at any angle: the rivulet's section (θ − sin θ·cos θ)/(4 sin²θ)·w² and the cap's V/r³ hold past 90°. Hand: a 4 µm film 2 mm wide gathers into 0.297 mm pearls 1.36 mm apart at 29°, and into 0.123 mm pearls 0.59 mm apart at 97°.

### 4. One ray through a cap (published laws, derived geometry)

All in the glass's own axes at the ray's point q, the cap's centre c from q, both in the stretched frame.

1. **From wet glass** (q inside the sphere). The ray enters the water through the glass (the glass keeps the dry ray's part along itself, so its index drops out, as today), runs to the sphere, and leaves by Snell's law with the Fresnel transmission, water to air, unpolarised.
2. **Past the critical angle** (48.61°) the ray is reflected and brings no scene. On a sphere this is exact, not a shortcut: a chord meets its sphere at the same angle at both ends, so a ray once reflected is reflected at every later meeting, until it meets the glass and goes back into the lens (derived). For a stretched cap it is assumed.
3. **From dry glass** (q outside the sphere, the ray meeting it ahead). The ray enters the cap from the air (Fresnel, air to water), crosses it along a chord and leaves through the far surface (Fresnel again). If the chord ends on the glass, the ray has gone back into the lens: no scene.
4. **Otherwise** the ray is dry, and the field pass reads it as before.

Left out, with reasons:
- **The reflected share of a transmitted ray** (1 − T: 2 % at the axis, 12 % at 0.70 R) leaves the bead after further meetings, spread over wide angles: a veil of at most a few per cent of the bead's light.
- **The glass's own reflection under water** (0.4 %) and **glare from outside the bundle**, as in lens-drops.md §8.
- **Light reflected off a bead's outside** into another ray's path, and a ray passing through two caps: one cap a ray.

### 5. What a bead does to the picture (derived; hand)

Seen along the glass's normal, in the sphere's radii R:

| | 50° | 79° | 97° | 109° |
|---|---|---|---|---|
| The middle, lit: out to the reflection's edge R/n = 0.750 R | to 0.750 | to 0.750 | to 0.750 | to 0.750 |
| The dark ring: from the edge to the contact line at R·sin θ | to 0.766 | to 0.982 | to 0.993 | to 0.946 |
| Its share of the outline's area | 4.1 % | 41.6 % | 42.2 % | 33.1 % |
| The ring over dry glass, contact line to equator | none | none | 1.5 %, passing 16 % | 10.6 %, passing 51 % |
| The light on the outline that the middle passes | 89.5 % | 54.5 % | 52.5 % | 52.5 % |

- **The dark ring** is the spec's dark rim: a cap whose edge is steeper than 48.61° to a ray reflects it. On a ray along the normal that is every cap past 48.61°; a 20° cap has none (lens-drops.md §8: 39.6° at most). The ring is not drawn: it is where step 2 above finds no scene.
- **The middle is a strong lens:** focal length R/(n − 1) = 3.0 R. Its rays leave turned toward the bead's axis, up to 90° − 48.61° = 41.4° at the edge, so the lit middle holds the scene from 41° either side of each ray's own direction. Fresnel, water to air: 0.980 at the axis, 0.961 at 0.60 R, 0.879 at 0.70 R, 0.632 at 0.74 R, 0 at the edge.
- **The ring over dry glass** is met at 83–90° (97°) or 71–90° (109°) and turns its light 70° or 52° and more across the bead: a thin, dim outer ring, brighter on a fresh coating's advancing beads.
- **Upside down and small, where the pupil lets it show.** Through a bead's middle the scene turns M = 1 − (D + h/n)·(n − 1)/R degrees per degree of picture, with D = 3.82 mm per radian the glass's scale (hand, traced on chief rays, thin lens in brackets):

| Bead | R | As a lens | M | The scene |
|---|---|---|---|---|
| 97°, r 0.33 mm | 0.332 mm | 1.00 mm | −2.97 (−3.10) | upside down at 0.34 of its size |
| 97°, r 0.71 mm | 0.715 mm | 2.15 mm | −0.92 (−1.06) | upside down at 1.08 |
| 109°, r 0.30 mm | 0.317 mm | 0.95 mm | −3.18 (−3.33) | upside down at 0.31 |
| 109°, r 0.65 mm | 0.687 mm | 2.06 mm | −1.02 (−1.18) | upside down at 0.98 |

- **The pupil is as large as the beads** (1.05 mm across; the glass's scale 15.0° per mm, the pupil's blur ±7.9°). A bead whose sphere lies inside the pupil's footprint (R under 0.525 mm: every drop under about 0.4 mm³) is crossed whole by each picture point's bundle, so the point takes the bead's light from all of its ±41° at once. Hand, the light's mean direction through a 97° bead: 0.1 mm³ follows the picture point (−4.0° gives −3.0°: no picture inside, the scene's light gathered); 1 mm³ is upside down (−4.0° gives +2.7°); 10 mm³ shows one direction over its whole middle (−4.0° gives +0.1°).
- **So a small bead is drawn** as a soft patch as wide as the pupil's blur plus its own ±5°, the scene behind it dimmed by the pupil's share it covers, and in its place the scene's light from a wide cone less the reflected part. Hand, a 97° bead of r 0.33 mm (0.09 mm³) at its centre: 40.6 % of the pupil meets it, 21.5 % of the light comes through it, 47 % of what meets it is lost; the picture there is at 0.807 of a white scene.

All of this falls out of step 1 to 4 per ray; none of it is a parameter.

### 6. The pass's sum over the pupil (numerical)

The pass keeps its 16 rays (a Vogel spiral), each standing for a disc of the pupil 0.131 mm in radius. For flat caps one feathered edge was enough. A bead has three edges inside one ray's share, so each ray takes its share of three circles about the cap, all exact for a sphere:

| Circle | The ray is inside when | Radius |
|---|---|---|
| The contact line | its point on the glass is within the patch | √(R² − z_c²) |
| The limb, for a cap ahead of the ray | the dry ray passes the centre closer than R | R |
| The reflection's edge | the ray in the water passes the centre closer than R/n | R/n |

- **A share** of a circle is the feather's ramp, ½ + s/(2 × 0.131 mm) for the edge s inside the ray, as today's contact line, and never more than the circle's own area over the share's (a bead smaller than a share).
- **Wet** is the share inside the cap: the limb's when the cap is ahead of the ray, else the contact line's. **Lit through the middle** is the smaller of the reflection edge's and the contact line's shares. **Lit through the ring over dry glass** is the limb's share less the contact line's. The rest of the wet share is dark.
- **Each lit part is traced once, at its middle:** the cap is slid along the glass toward the ray by half of the part that lies outside it, and steps 1 to 4 run there. One scene read for the middle, one more for the ring where it has a share.
- **The blur** is the mip of the spread the ray's share stands for, as today, with the surface's own turning rate in place of (n − 1)·curvature: (n/cos θ_t − 1/cos θ_i)/R at the leaving surface, which is (n − 1)/R at the axis, and 2·(1/cos θ_i − 1/(n·cos θ_t))/R across the ring.
- **A stretched cap** takes the same circles in its stretched frame (numerical: its reflection's edge is the stretched sphere's).

Hand, the pass against a plain trace of 1500 rays, a white scene, along a row of the layer across each cap:

| Cap | Darkest, traced / drawn | Off by, rms / at most | Largest step, drawn / traced |
|---|---|---|---|
| 97°, r 0.33 mm | 0.807 / 0.803 | 1.3 % / 3.5 % | 4.1 % / 3.3 % |
| 97°, r 0.15 mm | 0.958 / 0.951 | 0.5 % / 1.2 % | 1.8 % / 1.1 % |
| 109°, r 0.60 mm | 0.743 / 0.752 | 1.7 % / 3.8 % | 4.2 % / 4.4 % |
| 79°, r 1.00 mm | 0.671 / 0.666 | 1.5 % / 4.7 % | 7.7 % / 6.9 % |
| 29°, r 1.00 mm | 0.979 / 0.979 | 0.0 % / 0.1 % | 0.2 % / 0.2 % |
| 60°, r 0.60 mm, twice as long as wide | 0.733 / 0.790 | 2.9 % / 6.7 % | 6.0 % / 4.8 % |

Rows 0.03 half-widths lower give 1.5 %, 0.5 %, 2.2 %, 1.5 %, 0.0 % and 2.7 % rms. With only the cap's outer edge feathered, each of the 16 rays would print its own sharp copy of the dark ring into the picture; the three shares remove that, and the drawn steps are about the traced picture's (the table's last column). The error left is the 16 discs' fit to the pupil, the same as a flat cap's wet edge today.

### 7. Which lens is drawn which way, and bare glass exactly as before

- **Steep** is a lens whose resting caps can reflect a ray of the picture: a receding angle of 48.61° − 21.15° = 27.46° or more (derived; `LensMap.SteepFrom`). Bare glass (20°) is under it; every coating 1.5 draws (29° to 97°) is over it. The map decides from the receding angle it is built with, so a saved map loads as it was.
- **At the changeover the two descriptions agree** (hand, the new rule against today's on the same caps): the light within 0.01 % and its mean direction within 0.28° on 20° caps, 0.09 % and 0.60° on 27.46° caps, the worst of each toward the picture's edge.
- **A bare lens draws byte for byte as today, by construction:**
  1. `LensMap` with a receding angle under `SteepFrom` runs the lines it ran before: `Clear` and `Cap` branch away for a steep lens first and are otherwise untouched, so its texels are the same floats.
  2. The Lens pass gets a local keyword of its fragment stage, `FEED_LENS_STEEP` (`multi_compile_local_fragment`: `multi_compile`, since a keyword set from script must survive the player's stripping, and the fragment stage alone, as URP's own post-processing passes declare theirs). All new shader code sits inside that pass's own `HLSLPROGRAM` under `#if defined(FEED_LENS_STEEP)`. Without the keyword the pass's source is today's, token for token, and no other pass's source changes at all (the ported field pass, D-026, among them).
  3. `FeedFeature` sets the keyword only from `LensMap.Steep` (through `FpvCamera.ShowLens` and `FeedOutput.LensSteep`).
- **Shader variants:** 8 fragment programs before (Encode 1, Field 4, Output 1, LensScene 1, Lens 1), 9 after (Lens 2). The vertex stage's 8 do not change.
- **Not changed by this task:** a bare lens's own steeper caps. With 1.1's drops a bare lens holds caps up to its advancing 50°, still drawn by the height field. Hand: at 50° the height field is off the traced cap by up to 3.6 % of a point's light and 2.1°, the new rule by 3.6 % and 1.2°. There is little to gain, and moving bare glass to the new rule would change the picture the pilot flew.

### 8. Files, tests and the proofs owed

- **Files:** `Scripts/Feed/Core/LensMap.cs`; the Lens pass of `Shaders/Feed.shader`; `Tests/EditMode/Feed/LensMapTests.cs`; this hand calculation. Outside the task's first fence, with the orchestrator's yes: `Scripts/Feed/FeedOutput.cs` (one flag), `Scripts/Feed/FpvCamera.cs` (`ShowLens` passes it), `Scripts/Feed/FeedFeature.cs` (the keyword), `Editor/Stills/RainFields.cs` (its glass image reads either kind of map through `LensMap.Water`). `App/LensView.cs` needs no change.
- **Tests** (`LensMapTests`, engine-free): a lens being steep from the angle found again from the picture's steepest ray, and 97° and 109° accepted; a dry steep map; a bead's cells holding its sphere, under its overhang and out to its reach; a cap under 90° on a steep lens keeping its contact line as its outline; a stretched cap being the sphere in its own frame; the nearer of two caps keeping a cell; a steep trail's pearls holding its water; `Water` reading either kind of map; a steep map saved and loaded. The bare lens's tests stand as they were.
- **The pass itself** is proved by pictures and its cost, all owed: the PC was on battery and nothing was built or run but the hand calculation. The commands are in the task's row and the PR.

### 9. Limits

- **One cap a cell and a ray:** a ray leaning toward a second bead across a cell another cap holds does not meet it. Two beads whose spheres cross while their patches are apart are each drawn whole (the physics merges drops by their patches).
- **A stretched cap** is an ellipsoid by today's choice of shape; its reflection's edge and its feather are taken in the stretched frame (the table's last row).
- **A bead smaller than a ray's share** (R under 0.131 mm) is drawn by its area, its middle and ring as one node each.
- **The dome under a cap** is taken as flat at each ray's point, as today: 0.06 mm of sag under a 1 mm bead.
