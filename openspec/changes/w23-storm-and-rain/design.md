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
| camera | the Caddx Ratel 2's product pages: 2.1 mm lens, 1/1.8" sensor, PAL shutter 1/50 to 1/100 000 s (no F-number given) | already `RollingShutter`'s; f/2.0 and ISO 100 stay its assumptions |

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

- **The sensor's sensitivity** (ISO 100 at unity gain, p7e-camera-feel's assumption) sets every exposure here. A Starlight sensor is likely stops more sensitive: its exposures would be shorter, the drops sharper and visible further, most of all at dusk.
- **The props and the shutter track still read the stub's 1/8 192 s**, so in rain the drops are exposed longer than the props' blur. Both agree once `SceneLuminance` is live.
- **The environment is the ambient probe:** a drop does not see a wall beside it, or the sun. A probe with a point source baked in would ring (band 2 is scaled by 2.5): a ghost of it opposite. The looks' probes hold the sky and the ground's bounce, no sun. Looking straight up or down, band 2's cut misplaces about 17 % of the sky-to-ground difference (estimated for a two-tone sky and ground).
- **No shelter:** drops are drawn under roofs and inside rooms (as the wet look wets them); walls hide what is behind them.
- **No oscillations** (GN06): under an overcast a streak's inner pattern is weak, and near drops are defocused (GN07 note 29).
- **A resolved, frozen drop** nearer than about 0.4 m is a Gaussian clipped at 1 and loses up to 15 % of its weight.
- **The lattice repeats** every L_b in each direction; the bins' periods differ, so the whole does not.
- **The wind carries a bin as one:** the lattice moves with the wind at the camera, while each drop's streak follows the wind where it is.
- **Between rows** the camera's turn is the feed's (its shutter track); a drop's row is taken in the reference camera's picture, as the props'.
- **The props' wash** does not move the drops.
- **Without the feed** (a review build's F) the same drops are drawn, cut for the feed's sampling.
