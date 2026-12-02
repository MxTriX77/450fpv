# Design: w23-storm-and-rain

Each task writes its own section before it builds. Every number is labelled **pilot**, **measured**, **published**, **derived** or **assumed**; a published number says how it was read (**read**: the paper's text; **abstract**; **excerpt**: a search result's lines, the paper not opened; **recalled**: from memory, not re-read).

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
