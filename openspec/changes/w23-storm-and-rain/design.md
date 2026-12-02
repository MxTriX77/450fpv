# Design: w23-storm-and-rain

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
