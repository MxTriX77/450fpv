# The rate loop's map, measured (w26-pid-wobble 1.1)

The roll, pitch and yaw rate loops' crossovers, margins and peak of 1/(1 + L), read from the sim's own loop over cargo, throttle state, pack charge and tune. The design (`openspec/changes/w26-pid-wobble/design.md` §2–§7) made the map by hand. This note holds the bench's first print, how it compares with the hand, and what was corrected in the design.

**The rule.** The hand sums were made with no tool running. The bench ran first. Where a number fell outside its band, the cause was found and the design corrected; the code was never tuned to a number. Every correction below names its cause.

Run it again:

```
dotnet test tools/simtests -c Release --filter "FullyQualifiedName~LoopMarginTests"
dotnet run -c Release --project tools/flightbench -- --loop
python tools/flightbench/handcalc/loop_margins.py
```

## 0. The answer

- **The hand map holds.** Every gain margin of design §4 lands inside its ±1 dB band, each 0.2–0.5 dB under the hand's (measured). The light hover: 6.60 Hz, 23.1° of phase margin, 10.69 Hz, 5.54 dB, a peak of 3.08 at 7.80 Hz. No trimmed state is unstable on the builder's numbers as flown; a hard chop's anti-gravity takes the light hover past the boundary for its tenth of a second (§3).
- **The plant is the flown one.** A roll sine flown in the hover gives the map's plant within 0.34 % and 1.23° at 5, 8 and 11 Hz. The controller as run gives its sum within 0.03 % and 0.06° (measured).
- **It rings at 7.3 Hz, and a fifth of each swing survives a cycle.** The flown ring-down gives 7.34 Hz and 0.19–0.20 a cycle, as the map's closed-loop pole does (7.28 Hz, 0.20, a damping ratio of 0.25). It is not the one third that "one over twice the peak" would give.
- **Five numbers were wrong in the design, each corrected with its cause (§3):**
  1. the ring's decay
  2. a hard throttle chop: past the boundary, not 0.7–1.8 dB short of it
  3. the 8S bus: −1.9 dB in a hover, not −2.6
  4. the cruise's trim: 22° of tilt, not 37°
  5. the arms' modes: 57–68 Hz, above the builder's notches, not inside them

## 1. How the map is made

- **The frame:** the exact build (no per-flight draws), rigid, at 500 m in still air. In each state the rotor speed, the bus and the duty are trimmed from the sim's own propulsion:
  - hover: the collective duty bisected until thrust equals weight
  - descent, 75 % and full: the throttle's duty, held
  - cruise: flown by `SimPilot` at 20 m/s for 40 s, the last 5 s averaged
- **The plant:** `Propulsion` alone at the held state, stepped at the 4 kHz sub-step with ±1e-4 duty along the axis's mix column. Its angular acceleration about the CoM, through the full inverse inertia, is identified as an impulse response. It is evaluated at a frequency with the loop's own sub-step timing. Nothing is linearised by hand.
- **The controller:** the flown `FilterBank` sections and `FlightController.Gains`, with TPA, D min, anti-gravity and yaw's P low-pass read from the state of a controller run 2 s at the trim's stick. Four constants are mirrored in the test, because the core doesn't expose them: Betaflight's D-min percentage, its anti-gravity gains, the yaw P cut-off and the mix columns.
- **The margins:** a 0.025 Hz scan from 0.5 to 40 Hz, the phase unwrapped, the crossings bisected and the peak refined.
- **The pole:** 1 + L continued off the jω axis by its Taylor series (4th order, derivatives along the axis) and solved by Newton. Orders 1–4 give 0.189, 0.223, 0.203 and 0.198 a cycle: it has converged.
- **Engine-free and test-side only:** `unity/Packages/com.fpv450.sim/Tests/LoopScenario.cs`, compiled into the .NET tools. No core edit, no model change, no golden moved.

## 2. The printed map

Roll's gain margin and the peak of 1/(1 + L), at a full pack (measured, `flightbench --loop`). The bench also prints 50 % and 20 % packs, and pitch's and yaw's gain margins.

| State | Cargo | Builder's numbers, 6S | × 1.2, 6S | × 1.34, 6S | Builder's numbers, 8S fixture |
|---|---|---|---|---|---|
| descent 25 % | 0.8 kg | 9.07 dB (2.16 at 5.6 Hz) | 7.49 dB (2.47 at 6.2 Hz) | 6.53 dB (2.72 at 6.5 Hz) | 5.71 dB (2.83 at 7.4 Hz) |
| descent 25 % | 1.0 kg | 9.51 dB (2.10 at 5.4 Hz) | 7.93 dB (2.37 at 6.0 Hz) | 6.97 dB (2.60 at 6.4 Hz) | 6.15 dB (2.67 at 7.2 Hz) |
| descent 25 % | 2.0 kg | 11.42 dB (1.87 at 4.8 Hz) | 9.84 dB (2.05 at 5.3 Hz) | 8.88 dB (2.19 at 5.6 Hz) | 8.06 dB (2.20 at 6.4 Hz) |
| descent 25 % | 3.0 kg | 12.94 dB (1.73 at 4.4 Hz) | 11.36 dB (1.87 at 4.8 Hz) | 10.40 dB (1.98 at 5.1 Hz) | 9.58 dB (1.96 at 5.9 Hz) |
| hover | 0.8 kg | 5.30 dB (3.18 at 7.9 Hz) | 3.71 dB (4.25 at 8.7 Hz) | 2.75 dB (5.50 at 9.2 Hz) | 3.39 dB (4.24 at 9.2 Hz) |
| hover | 1.0 kg | 5.54 dB (3.08 at 7.8 Hz) | 3.96 dB (4.03 at 8.6 Hz) | 3.00 dB (5.11 at 9.1 Hz) | 3.65 dB (3.99 at 9.1 Hz) |
| hover | 2.0 kg | 6.74 dB (2.70 at 7.3 Hz) | 5.15 dB (3.32 at 8.1 Hz) | 4.20 dB (3.92 at 8.5 Hz) | 4.78 dB (3.22 at 8.7 Hz) |
| hover | 3.0 kg | 8.02 dB (2.42 at 6.8 Hz) | 6.43 dB (2.84 at 7.5 Hz) | 5.47 dB (3.22 at 8.0 Hz) | 5.58 dB (2.87 at 8.4 Hz) |
| cruise 20 m/s | 0.8 kg | 4.88 dB (3.42 at 8.1 Hz) | 3.30 dB (4.74 at 8.9 Hz) | 2.34 dB (6.42 at 9.4 Hz) | 3.00 dB (4.73 at 9.5 Hz) |
| cruise 20 m/s | 1.0 kg | 5.20 dB (3.26 at 8.0 Hz) | 3.62 dB (4.39 at 8.8 Hz) | 2.66 dB (5.73 at 9.3 Hz) | 3.29 dB (4.37 at 9.3 Hz) |
| cruise 20 m/s | 2.0 kg | 6.60 dB (2.75 at 7.4 Hz) | 5.02 dB (3.39 at 8.1 Hz) | 4.06 dB (4.04 at 8.6 Hz) | 4.66 dB (3.29 at 8.7 Hz) |
| cruise 20 m/s | 3.0 kg | 7.85 dB (2.45 at 6.9 Hz) | 6.26 dB (2.90 at 7.6 Hz) | 5.30 dB (3.29 at 8.0 Hz) | 5.59 dB (2.87 at 8.3 Hz) |
| static 75 % | 0.8 kg | 3.62 dB (4.89 at 8.8 Hz) | 2.04 dB (8.17 at 9.7 Hz) | 1.08 dB (14.84 at 10.2 Hz) | 0.56 dB (26.01 at 11.2 Hz) |
| static 75 % | 1.0 kg | 4.06 dB (4.43 at 8.6 Hz) | 2.48 dB (6.84 at 9.4 Hz) | 1.52 dB (10.75 at 9.9 Hz) | 0.99 dB (14.82 at 10.9 Hz) |
| static 75 % | 2.0 kg | 5.97 dB (3.23 at 7.7 Hz) | 4.38 dB (4.15 at 8.4 Hz) | 3.43 dB (5.13 at 8.9 Hz) | 2.90 dB (5.47 at 9.9 Hz) |
| static 75 % | 3.0 kg | 7.49 dB (2.70 at 7.0 Hz) | 5.90 dB (3.25 at 7.7 Hz) | 4.95 dB (3.76 at 8.1 Hz) | 4.42 dB (3.80 at 9.1 Hz) |
| static full | 0.8 kg | 2.79 dB (6.99 at 8.5 Hz) | 1.21 dB (15.46 at 9.3 Hz) | 0.25 dB (73.24 at 9.8 Hz) | 0.15 dB (109.12 at 10.6 Hz) |
| static full | 1.0 kg | 3.23 dB (6.11 at 8.3 Hz) | 1.64 dB (11.48 at 9.1 Hz) | 0.69 dB (26.79 at 9.6 Hz) | 0.59 dB (28.46 at 10.4 Hz) |
| static full | 2.0 kg | 5.13 dB (4.03 at 7.5 Hz) | 3.55 dB (5.60 at 8.2 Hz) | 2.59 dB (7.48 at 8.6 Hz) | 2.50 dB (7.13 at 9.4 Hz) |
| static full | 3.0 kg | 6.65 dB (3.23 at 6.9 Hz) | 5.07 dB (4.08 at 7.5 Hz) | 4.11 dB (4.91 at 7.9 Hz) | 4.02 dB (4.63 at 8.6 Hz) |

**Against the hand** (design §4, the builder's numbers, 6S, full pack):

| State | Bench | Design | Hand script |
|---|---|---|---|
| descent, 0.8 kg | 9.07 | 9.3 | 9.13 |
| hover 3 / 2 / 1 / 0.8 kg | 8.02 / 6.74 / 5.54 / 5.30 | 8.3 / 6.9 / 5.8 / 5.6 | 8.35 / 7.01 / 5.77 / 5.50 |
| cruise, 0.8 kg | 4.88 | 5.3 | (not modelled) |
| static 75 %, 0.8 kg | 3.62 | 4.0 | 4.12 |
| static full 0.8 / 1 / 2 / 3 kg | 2.79 / 3.23 / 5.13 / 6.65 | 3.3 / 3.7 / 5.6 / 7.1 | 3.43 / 3.87 / 5.78 / 7.29 |

All values are dB.

- **Pitch and yaw**, the 1 kg hover:
  - pitch 6.85 dB (design 7.1)
  - yaw: 1.45 Hz, 63.6°, 18.49 Hz, 20.35 dB (design 1.5 Hz, 63°, 19 Hz, 21 dB)
- **At 10 Hz:**

  | | C | P | L |
  |---|---|---|---|
  | bench | 3.268 at −12.1° | at −163.9° | 0.576 at −176.0° |
  | hand | 3.26 at −11.9° | at −163.3° | 0.57 at −175.3° |

  The gyro chain is 0.987 at −38.4° and the D-term chain −29.3° (the hand's 38.5° and 29.3°).
- **The 0.2–0.5 dB offset:** the bench's plant has 1.4 % more gain and 0.6° more lag at 10 Hz. That lowers the phase crossover by 0.1 Hz, where |L| is higher. The hand leaves out the props' table slopes, the sub-steps' exact timing and the full inertia tensor; the offset is not decomposed among them.
- **The pack:** in the 1 kg hover, 5.54 → 6.54 → 7.16 dB at 100 / 50 / 20 % (design +1.1, +1.6).

## 3. What moved against the design, and why

| Number | Design | Bench | Cause | Label |
|---|---|---|---|---|
| The ring-down | 7.9 ± 1.0 Hz, 0.33 ± 0.10 a cycle | 7.34 Hz, swings 0.192 / 0.200 / 0.191 a cycle | See (a) | measured |
| A chop's anti-gravity, 0.7 → 0.3 in 60 ms | −4 to −5 dB, 0.7–1.8 dB left | P × 1.42, K_i × 9.5: −1.18 dB, −2.0° of phase margin, a peak of 30 at 7.6 Hz | See (b) | measured |
| The 8S fixture, same numbers | −2.6 dB everywhere | −1.9 to −2.4 in a hover, −3.1 at 75 %, −2.6 at full | See (c) | measured; the hand script agrees (−1.9) |
| The cruise's trim | 67 % mixer, 1253 rad/s, 12 m/s through the discs | 47 %, 956 rad/s (925–987), tilted 22.2°, 7.6 m/s through the discs | See (d) | measured |
| The arms' modes | roll 53.9–58.4 Hz, pitch 52.4–57.5 Hz, inside the 50 / 60 Hz notches; 1.35 without the notches at ζ 0.007 | roll 64.4–67.9 Hz, pitch 56.7–65.1 Hz; with the notches ≤ 0.11 (ζ 0.02) and ≤ 0.14 (ζ 0.007); without them 0.19–0.48 and 0.27–0.77 on 6S, up to 0.98 on 8S | See (e) | measured |
| The rotor inertia ± 30 % | about ∓1 dB | −1.58 / +1.22 dB | The hand's net of the motor's gain and lag was set by eye | measured |

**(a) The ring-down.**
- The design read the damping ratio as 1/(2 × peak of 1/(1 + L)), which is 0.16 (0.36 a cycle).
- That rule gives the closed-loop peak of a second-order loop. It doesn't give the sensitivity peak of a loop with lag.
- The map's own pole is −11.8 ± j45.7 /s: 7.28 Hz, 0.198 a cycle, a damping ratio of 0.25.
- The same-side ratio of raw peaks alternates (0.155–0.256), because the I term leaves a slow drift under the ring. The test therefore measures peak-to-peak swings.

**(b) A chop's anti-gravity.**
- The I boost's lag pulls the phase crossover from 10.7 to 7.0 Hz, beside the gain crossover. The hand kept it near 10 Hz.
- For the boost's tenth of a second, the frozen loop is past the boundary. Betaflight's own notes warn of "P and I wobble during throttle chops".
- A punch is −2.2 dB (3.33 dB, 10° of phase margin), as designed.

**(c) The 8S fixture.**
- The thrust a unit of duty is × 1.342 (the design's 1.35).
- In a hover, though, the 8S drive sits at a 36 % mixer throttle against 45 %. There the airmode-off mixer's transition is × 0.86 against 0.95, and TPA leaves D at 0.99 against 0.90.
- At 75 % the 8S rotor turns 1532 rad/s against 1319.
- × 1.34 on 6S is a flat −2.54 dB. It matches the fixture at full throttle within 0.1 dB, is 0.65 dB hotter in a hover and 0.5 dB cooler at 75 %. The hover alone would take × 1.24.

**(d) The cruise's trim.**
- The hand assumed a 37° tilt. The sim's airframe holds 20 m/s at 22°, as clip P's flight state does (22.7°, `wind.md`).
- The margin still lands in its band: 0.4 dB under the hover's.

**(e) The arms' modes.**
- The hand took the cargo, the coil and the pack as turning with the plates.
- As built, they ride on 30 kN/m mounts (assumed), whose modes are at 20–37 Hz. Above those, only the plates counter-turn, which raises the bending modes.
- With the mounts × 1000 stiffer, the bench gives 48.0 / 51.1 / 57.5 / 58.4 Hz at 0.8 kg and 48.0 / 50.0 / 52.4 / 53.9 Hz at 3 kg: the hand's numbers exactly.
- Higher up, the loop's low-passes take more. The props' damping of the hubs (∂T/∂v, flown) adds about 0.015–0.025 to ζ, read from the two dampings' ratio (derived), where the hand took 0.004.

**Inside their bands** (measured, the 1 kg hover's 5.54 dB unless stated):

| Factor | Measured | Design |
|---|---|---|
| Cargo 0.8 → 3 kg | +2.72 dB | 2.7 ± 0.7 |
| Pack full → 20 % | +1.62 dB | 1.6 ± 0.5 |
| Hover → full, 0.8 kg | −2.51 dB | 2.3 ± 0.8 |
| Cold air (ρ only) | −0.36 dB | −0.3 to 0 |
| A punch | −2.2 dB | about −2.5 |
| D min | 0 | 0 |
| The flown dynamic notches (67 / 84 / 91 Hz) | −0.27 dB | −0.45 at 60 Hz |
| R 0.085 Ω | −1.35 dB | about −1.2 |
| k_T 1.55e-5 / 1.69e-5 | −0.33 / −0.64 dB | −0.4 to −0.8 |
| Airmode on | −0.42 dB | −0.4 |
| Without the filter chain | phase margin 53.3° | 54°; the hover's band fails, as the known-wrong must |
| Anti-gravity's push in a chop | P × 1.417 at peak, I × 9.53, both back within 10 % by 0.4 s | 1.3–1.5, 8–11 |
| The builder's bus at 10 Hz | thrust × 1.342; the 8S loop 0.952 of the × 1.34 drone's | 1.35 ± 0.05; within 5 % |

The builder's-bus check passes by 0.2 points. The cause is (c): two effects of the lower hover throttle partly cancel.

## 4. Not measured here

- **The mounts' own modes** (20–37 Hz) inside the 0.5–40 Hz loop: the map's plant is rigid. Their tail shows only as the 40 Hz band-edge values in the arm print, 0.06–0.15 of |L| there.
- **The sensor's chain** in place of the ramp: task 1.2.
- **A cold winding and magnets:** B2.

## 5. The wobble flown on model 113 (w26-pid-wobble 1.4)

The flights of design §8, §11 and §12 on the board's gyro (model 113), measured on the camera's turn: the body's rate with the frame's elastic turn, the roll angle's and rate's RMS between 6 and 14 Hz and the seeds' mean spectrum (`WobbleScenario`). Seeds 1–200 for the punches and the arrests, 1–40 for the hovers and the descents, 1–4 for the damaged prop's pairs. Nothing was tuned: every miss below is the design's number against the flown one, with its cause, for D-TBD-2 and 1.5 to settle.

```
dotnet run -c Release --project tools/flightbench -- --wobble
dotnet test tools/simtests -c Release --filter "FullyQualifiedName~WobbleTests"
```

### The map at the punch's state (0.8 kg, a full pack, full throttle, no inflow), roll

| Loop | Gain margin | Peak of 1/(1 + L) | Design |
|---|---|---|---|
| The builder's numbers, the board's gyro | 2.59 dB | 7.46 at 8.51 Hz | 6.0 ± 1.0 at 8–10.5 Hz: **missed** |
| The same, the ideal gyro | 3.55 dB | 5.66 at 8.63 Hz, 0.759 of the board's | 0.73 ± 0.08 holds; under 5.0: **missed** |
| The same, model 112's ramp (1.1's map) | 2.79 dB | 6.99 at 8.54 Hz | 5.3 by hand |
| The light hover (1 kg), board / ramp | 5.40 / 5.54 dB | 3.14 / 3.08 | −0.2 dB for the chain: −0.14 |
| The builder's loop (× 1.34), the board's gyro | 0.05 dB | 380 at 9.81 Hz | thin: holds |
| The same, pitch | 1.45 dB | 12.7 at 9.23 Hz | not mapped by the design |

The punch state's peak misses by two causes: the base (1.1's map reads 6.99 at this state against the hand's 5.3, its 0.2–0.5 dB offset made large by a 2.8 dB margin), and the sensor's share (+6.7 % on the ramp, not the design's +13 %).

### The flights

| Flight | Flown | Design |
|---|---|---|
| The heavy hover: 3 kg, 60 s, Calm | 0.026–0.032° (median 0.029); no D-108 field on 40; on the fresh seeds 41–240 at most 0.033°, a field on 3 of 200 | 0.03°, under 0.05° on every seed: holds; no field: holds on seeds 1–40, **not to D-053's rule** |
| The punch, the builder's loop (× 1.34) | median 0.108° (0.038–0.255); 0.10° or more on 118 of 200; none above 3.5°; the mean spectrum's peak 9.4 Hz | 0.1–0.5°, half at 0.10°, a peak at 8.5–11 Hz: holds |
| The same, roll over pitch | 1.32 on the median seed (pitch median 0.085°) | at least 1.5: **missed** |
| The punch, the builder's numbers | median 0.078° (0.034–0.137); 0.724 of the loop's | 0.10°; at most 0.7 of the loop's: **missed** |
| Known-wrong: no filter chain | median 0.029°; no peak at 8.5–11 Hz above twice the 4–6 Hz level | must fail: fails |
| Known-wrong: 3 kg on the builder's loop | 0 of 200 at 0.10° (at most 0.085°) | must fail: fails |
| The arrest from 9 m/s, the builder's numbers | median 0.174°; the mean spectrum's peak 8.4 Hz; 6–12 Hz 1.166 of the ideal gyro's (per seed 1.01–1.25) | 8–11 Hz; 1.17 ± 0.08: holds |
| The descent at 25 %, in the ring (1.0–2.6 s after the cut) | 3–8 Hz roll 0.138°, pitch 0.135° on the cell, within × 2 (37 of 40 seeds alone); the mean spectrum's peak 3.8 Hz (the seeds' own 2.8–8.4, median 4.7) | about 0.3°, within × 2: holds; a peak at 4–7 Hz: **missed** |

### The damaged prop (one blade of the rear-right prop 12.7 mm short, 1 kg, hover 120 s, then 15 %)

| Measure | Flown (4 pairs) | Design |
|---|---|---|
| Gyro 100–250 Hz, roll | × 16.6–26.4 | × 13, at least × 5: holds |
| Gyro 100–250 Hz, yaw | × 2.1–4.2 (0.10–0.16 → 0.34–0.45 °/s) | × 40, at least × 15: **missed** |
| The roll D term at the rotor's frequency, hover | 0.00007–0.00025 unit at 148–149 Hz | under 0.01: holds |
| The same, the descent at 15 % | 0.022–0.034 against 0.0015–0.0052 unit, × 6.5–14.8 | 0.08 against 0.0006, × 137, at least × 30: **missed** |
| The damaged motor's current over the others' mean | −6.0 to +1.8 % (−2.0 to −2.1 % against its sound self) | +2–4 %, at least +1.5 %: **missed** |
| Its winding over theirs | −1.8 to +0.8 °C (−0.6 to −0.7 °C against its sound self) | +1.5–2.4 °C, at least +0.5 °C: **missed** |

### The misses' causes

0. **The heavy hover's "no field on every seed" (a claim, not a number):** a 60 s hover reads 3000 fields against the threshold, and on the fresh seeds 41–240 three of 200 show one (their peaks up to 1.04 of the threshold). A fresh 40 then shows none about half the time, so the clause fails D-053's rule at any seed count. Seeds 1–40 pass. Restated as "at most 3 of 40", a fresh set would fail it 0.3 % of the time.

1. **Roll over pitch in the punch (1.32, not 1.5):** pitch's loop is thin at the punch's state too (1.45 dB on the builder's loop). Likely, though not separated here: roll's barely damped mode (ζ about 0.001, a decay time of some 12 s) is still building over the 1 s hold while pitch's (ζ about 0.04) has settled, so the hold does not see the peaks' ratio. *Separated in 1.4b (§6): not so. The climb damps roll's mode, and the lead is about 1.4.*
2. **The numbers' share of the loop's punch (0.724, not 0.7):** the numbers' punch is near the design's 0.10°, the builder's loop's at the bottom of the design's 0.1–0.5°.
3. **The descent's peak (3.8 Hz, not 4–7):** the seeds' own peaks spread from 2.8 to 8.4 Hz around 4.7, and the 1.6 s window resolves 0.63 Hz; the cell's mean sits just under the band.
4. **The gyro's yaw (× 2–4, not × 15):** the sound drone's floor is the frame's own vibration (0.10–0.16 °/s on yaw; 0.02–0.03 with the airframe's modes off, and the sensor's noise off barely moves it), not the sensor's noise in the band (0.036 °/s) the design divided by. The damaged rotor's in-plane pull reaches the body's yaw through the arms' in-plane bend (88 Hz) at about 0.15 of it, not the design's 0.7 (rigid in-plane arms: 2.2 °/s).
5. **The D term's line in the descent (× 6.5–15, not × 30):** at 15 % the drone falls through its ring into the windmill state (18 m/s, in the ring 5 % of the window). Its broadband buffeting is the sound drone's floor at the rotor's 64–67 Hz, 3–9 times the design's 0.0006; the damaged line is 0.022–0.034, under the design's 0.08.
6. **The damaged motor's current and heat (less, not more):** by the blades' own law (`DamagedRotor`'s BET) the trimmed rotor keeps 0.932 of its thrust and 0.907 of its torque. At the thrust it must make up its speed rises 3.6 % (flown: 143 → 149 Hz) and its torque, so its current, falls 2.7 % (flown: −2.0 to −2.1 % against its sound self). The design's "more current for the thrust made up" does not follow from the laws flown. The others' mean is also a weak reference: on sound props the rear-right motor sits −4.3 to +3.7 % from it, by the seed's spreads.

### Read on the pose

The wobble is the body's: a wobbling punch (the builder's loop, seed 2, 0.1009°) replays bit for bit (4016 steps, 9 events), and the camera's roll in the pose history (the body's attitude times the frame's elastic turn, turned step to step) has the 6–14 Hz RMS of the body's rate with the elastic turn rate, what every row above measures, to 3.5e-7 of it. The step's rates differ by 1.8e-4 °/s at most against their 6.0 °/s RMS: the attitude's and the turn's first-order integration, terms of the angles' squares.

### PHY-10's rows re-read on model 113

`flightbench --shake` (seeds 1–120 a cell) and `--scenarios`, on model 113 against the same benches at the board gyro's parent commit (2d2bd101, model 112):

| Row | Model 112 | Model 113 |
|---|---|---|
| The empty drone's full punch from 9 m/s: 0.3–0.7 s, the median | 103/120, 0.52 s | 103/120, 0.54 s |
| The medians by descent, empty / 2 kg | 0.08 / 0.16 / 0.52 s; 0.04 / 0.04 / 0.22 s | 0.08 / 0.18 / 0.54 s; 0.06 / 0.04 / 0.22 s |
| Past the kick, empty / 2 kg | 6 / 34 / 100; 1 / 3 / 36 of 120 | 8 / 37 / 100; 1 / 3 / 38 of 120 |
| Shown, from 2.5–9 m/s | 625/720 | 624/720 |
| Known-wrong, no ring: past the kick | 93 against 180 | 100 against 187 |
| Known-wrong, no motor spreads | 168 against 180 | 175 against 187 |
| D-051's alternative, 40 A: tilting further | 684/720 (the bound is 684): PASS | **682/720: FAIL** |
| The rigid airframe's peak over the flexing one's | 0.96–1.11 | 0.97–1.12 |
| `--scenarios`: the close hover is never still | FAIL (9.58e-5 rad/s at least, floor 1e-3) | FAIL (9.52e-5) |
| `--scenarios`: a gust front's hold, its own wobble (pitch, yaw, roll) | 0.00015, 2e-14, 6e-14 °/s | 0.041, 0.014, 0.046 °/s |

Every PHY-10 claim holds on model 113 but one: D-051's alternative (40 A protection) tilts further on 682 of 720 arrests against the 684 "nearly every" asks. On model 112 it sat exactly on the bound, so the board's gyro moved it by two flights out of 720. `--scenarios` fails on model 112 and 113 alike, on its close-hover row, which the gyro does not move. The gust front's hold now has a wobble of its own: the sensor's noise, flown through the loop.

## 6. The design corrected with the flown numbers (w26-pid-wobble 1.4b)

1.4b corrected each of §5's misses in the design with its cause (design §8, §10, §11, §12, D-TBD-5) and re-pinned each test's bound on the flown band, sized by D-053's rule (a false failure under 1 % on a fresh seed set). Nothing in the loop or the model moved. The large seed pools below were flown with `WobbleScenario`'s and `ShakeScenario`'s own flights on model 113 in a local harness (not committed). The rates are bootstraps of a fresh test-sized set drawn from the pool, with a log-normal fit where its tail is the heavier.

### Roll's lead in the punch, separated

The builder's loop (× 1.34), 0.8 kg, a full pack. The map frozen at the flown punch's state, second by second (seed 2), against the flown punches (seeds 1–1000):

| Time into the punch | Climb | Roll: gain margin, ζ | Pitch: gain margin, ζ | The numbers' roll ζ |
|---|---|---|---|---|
| No inflow (the design's state) | 0 | 0.05 dB, 0.0015 | 1.45 dB, 0.046 | 0.079 |
| 0.25 s | 3.5 m/s | 0.33 dB, 0.010 | 1.73 dB, 0.054 | 0.091 |
| 0.5 s | 7.4 m/s | 0.59 dB, 0.018 | 1.99 dB, 0.063 | 0.098 |
| 1 s | 13.6 m/s | 1.00 dB, 0.031 | 2.40 dB, 0.076 | 0.113 |
| 2 s | 20.4 m/s | 1.35 dB, 0.042 | 2.75 dB, 0.088 | 0.129 |

| Hold | 0.5 s | 1 s | 1.5 s | 2 s | 3 s |
|---|---|---|---|---|---|
| Roll over pitch, the median seed | 1.26 | 1.37 | 1.41 | 1.40 | 1.39 |

- **Roll's mode is not still building.** Its RMS per half second, pooled, is 0.126, 0.126, 0.084, 0.054, 0.041 and 0.035° over 3 s: the climb's inflow damps it within the first second.
- **The lead is the two damped modes' ratio at the climb.** A ring under the same broadband torque goes as 1/√(ζ·f³), so √(0.076/0.031)·(8.74/9.34)^1.5 = 1.40 at 1 s. On five sets of 200 the median seed reads 1.32, 1.41, 1.43, 1.36 and 1.40.
- **It is the loop's.** With pitch flying roll's loop (its gains scaled by the inertias' ratio; the two maps then agree within 0.01 dB at every time above), the median seed reads 0.99.
- **So the design's 1.5 is corrected to about 1.4,** and the scenario's bound is 1.2. A fresh 200 falls under it 0.03 % of the time, and under 1.25 0.6 %.

### The re-pins

| Test | Old bound | New bound | Flown (pool) | A fresh set fails it | What fails it with the effect gone |
|---|---|---|---|---|---|
| The punch state's peak | 6.0 ± 1.0 at 8–10.5 Hz | 7.5 ± 1.0 at 8–10.5 Hz | 7.46 at 8.51 Hz (a map) | never: no seeds | the ideal gyro, 5.66 |
| The ideal gyro fails it | 0.73 ± 0.08, under 5.0 | 0.76 ± 0.05, under 6.5 | 0.759; 5.66 (a map) | never: no seeds | the board read as the ideal: 1.000 |
| The heavy hover | under 0.05° every seed; no field | under 0.05° every seed; a field on at most 4 of 40 | 0.026–0.033° on 1000; a field on 14 of 1000 | 0.02 % (0.17 % at p's upper 95 %) | the loop gain × 2.36 (0.4 dB left): 0.052–0.064° on 40 of 40 |
| Roll leads pitch in the punch | 1.5 | 1.2 | 1.37 on 1000 | 0.03 % | pitch on roll's loop: 0.99 |
| The numbers' share of the loop's punch | at most 0.7 | at most 0.8 | 0.71 on 1000 | never in 20 000 draws (0.784 at 99.9 %) | the same loop on both cells: 1 |
| The descent's peak | 4–7 Hz | 3–6 Hz | 4.8 Hz on 400 | never in 5000 draws (3.7–5.4 Hz at 0.5–99.5 %) | × 2.36: 8.6 Hz; no ring: 0.045° / 0.044°, under the line |
| The gyro's yaw | × 15 a pair | × 1.5 pooled over 4 pairs | × 1.6–9.1 a pair, 3.2 pooled on 40 | never in 200 000 draws; 0.07 % on the fit | the sound drone against itself: 1 |
| The gyro's roll | × 5 a pair | unchanged | × 16.6–50.1 on 40 | 4e-9 on the fit | as above |
| The D term's line, descent | × 30 a pair | × 2 pooled over 4 pairs; under 0.5 a pair | × 2.6–186 a pair, 6.5 pooled on 40 | never in 200 000 draws; 0.5 % on the fit | as above |
| The motor | +1.5 % current, +0.5 °C over the others' mean | against its sound self: ≥ 2 % faster, ≥ 1 % less current, ≥ 0.3 °C cooler | +4.0–4.15 %, −2.05 to −2.11 %, −0.58 to −0.80 °C on 40 | under 1e-12 (spreads 0.04 %, 0.01 %, 0.05 °C) | torque ratio = thrust ratio: +3.6–3.8 %, −0.08 to −0.20 %, −0.01 to +0.03 °C |

### The punch's map read on the board, against model 112's ramp

`LoopScenario.Plant.At` still times the plant as model 112's ramp. Read with the board's own-instant reading and its chain in its place (`BoardLoop`), every pinned margin moves by 0.13–0.20 dB, and none leaves its band:

| State | Ramp | Board | The spec's band |
|---|---|---|---|
| Light hover, roll | 5.54 dB | 5.40 dB | 5.8 ± 1.2 |
| Full, 0.8 kg, roll | 2.79 dB | 2.59 dB | 3.3 ± 1.2 |
| 3 kg hover / descent | 8.02 / 9.07 dB | 7.86 / 8.95 dB | — |
| The ring-down's pole | 7.277 Hz, 0.198 | 7.279 Hz, 0.208 | flown 7.327 Hz, 0.204–0.215 |
| The flown plant at 5 / 8 / 11 Hz | 1.24° / 0.76° / 0.56° | −0.11° / −1.40° / −2.41° | within 3° |

The board reads 0.20 ms after the ramp (0.6° at the 8.1 Hz crossover): the ramp lags the board's own-instant reading by 0.750 ms, and the chain is 0.952 ms. The differences the spec pins move less: the cargo's 2.72 → 2.70 dB, the pack's 1.62 → 1.61 dB and the 0.8 kg hover-to-full 2.51 → 2.57 dB, each inside its band.

### D-051's alternative (40 A current protection), re-read

"Tilting further on nearly every flight" sat on its bound on model 112 (684 of 720) and missed it on model 113 (682). On seeds 1–600 of the six cells it holds on 3451 of 3600, 95.9 %, and on 682–697 of 720 for each 120-seed set. By cell:

| Payload | From 2.5 m/s | From 5.3 m/s | From 9 m/s |
|---|---|---|---|
| Empty | 599 / 600 | 568 / 600 | 510 / 600 |
| 2 kg | 600 / 600 | 595 / 600 | 579 / 600 |

- **The cause.** From 9 m/s the drone's own tilt is the re-ingested wash's (median 4.3°, empty and at 2 kg alike), so the limit adds less to it there.
- **The new bound.** `flightbench --shake` restates the row as at least 93 % over the six cells. A fresh 120 seeds falls under it (670 of 720) 0.06 % of the time; "nearly every" (684) would fail 13 % of the time.
- **What fails it.** Without the protection the drone tilts further than itself on none.
- **Still to restate.** The airframe-effects spec of `p7b-airframe` states this row as "nearly every"; its wording is the orchestrator's to restate.

### The causes behind 1.6a's re-read of design §8 and D-TBD-2

1.6a's bench (`loop-choice.md` §2, §4) found five of the design's numbers stale. Their causes, measured on model 113:

| Number | Flown (1.6a) | Cause |
|---|---|---|
| Light hover, "0.036° on either loop" | 0.046° / 0.056° | The wake alone drives it: 0.0003° / 0.0005° with it off; Calm and still air within 0.4 %. The map's peaks are 3.25 at 7.9 Hz and 5.77 at 9.1 Hz, not 2.9 and 4.7. The 6–14 Hz band under the wake (corner 15 Hz) puts the loop at 1.16 × the numbers. |
| 75 % climb, 0.05° / 0.05–0.07° | 0.038° / 0.057° | The climb's inflow, as in the punch (seed 1, frozen maps). Numbers: 5.1 at 8.8 Hz static → 3.9–4.3 at 1–4 s, 8–17 m/s up. Loop: 17.6 at 10.2 Hz → 7.8–10.2. |
| The step "keeps its 34 %" | 31.3 % | The 34 % is `PropulsionTests`' comment, an older model's. The test prints 31.3 %. |
| The loop's step "past D-045's band" | 38.3 %, inside | It started from the 34 %; × 1.34 adds 7 points to 31.3 %. |
| The cruise band "up about a third" | × 1.26 / × 1.29 in 6–14 Hz | The band rises by the loop's sensitivity under the wake: × 1.21 (0.8 kg) and × 1.19 (3 kg) on the cruise's maps (wake corner 31 Hz), not by the gain's 1.34. |
