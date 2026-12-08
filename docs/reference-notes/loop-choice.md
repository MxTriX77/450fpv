# Which PID set flies: the evidence per set (w26-pid-wobble 1.6a)

D-TBD-2 (design §15) asks which PID set the player's drone flies. It has three candidates:
- **the builder's numbers** on 6S: today's default;
- **the fleet's OTU10:** the numbers × 1.2 on roll and pitch;
- **the builder's loop:** the numbers × 1.34, the 8S bus ratio of design §6.

The clips can't settle it, because no clip flies a light, fresh, hard punch (pid-wobble-clips.md §0). This note asks what else can rule a set in or out by evidence. It flies the three sets on the same seeds, in every cell where a pilot's account, a clip or a decision gives a target. It measures only: no model change, no core edit, no golden moved, no default changed.

Run it again (13.6–17.5 min on AC; `--loopchoice 5` is a one-minute smoke run). It is deterministic: two runs print the same numbers.

```
dotnet run -c Release --project tools/flightbench -- --loopchoice
```

## 0. The answer

| | Builder's numbers | OTU10 (× 1.2) | Builder's loop (× 1.34) |
|---|---|---|---|
| **Verdict** | **consistent** with every target the bench can apply | **no verdict:** at the edge of PR-1's band, consistent elsewhere | **against, on PR-1,** as the plant stands; consistent elsewhere |
| PR-1: the empty drone's shake after a fast descent lasts 0.3–0.7 s (pilot) | met: 178 of 200 inside, median 0.54 s | edge: 131 of 200 inside (the bench's "most" is 70 %), median 0.70 s | missed: 32 of 200 inside, median 0.88 s, 90 % by 1.08 s |
| A regular roll line, as 1.5 defines it (> 80 % of windows), in a state the clips fly | none (at most 3.7 % of windows) | none (at most 15.1 %) | none (at most 37.0 %) |
| A cruise read as S reads (88 windows, no twist), 0.8 kg / 3 kg | 13.3 % / 85.5 % of stretches | 0 of 3120 / 64.9 % | 0 of 3120 / 41.4 % |
| D-045's step band, 20–40 % | 31.3 % | 36.2 % | 38.3 % |
| PHY-10: no shake from a hover or a gentle step | 0 of 800 | 0 of 800 | 0 of 800 |
| The light punch: a roll line, unlike propwash's broad shake | no line (× 3.1) | a line (× 6.0) | a line (× 10.4) |

All measured on model 113, unless labelled.

- **The loop is the only set a pilot's number speaks against.** Its 0.88 s shake after a 9 m/s drop is outside the pilot's 0.3–0.7 s (§3). That holds on the sim's re-ingested wash, which D-069 and D-108 name as the shake's main cause (three fifths of it). No measurement of this drone pins that wash's strength. A weaker wash would lower every set's shake, but that is not flown here (§8).
- **The clip states rule out no set.** None shows a regular line. At a light load, OTU10 and the loop never fly a cruise stretch as long as S's without a twist, and the numbers manage it 13 % of the time. At 3 kg all three read as S most of the time. Three things come before the set:
  - the clips' cargo, which is unknown and decides whether the sets differ at all;
  - the sim's excitation, which is too flat above 6 Hz;
  - the clips' detection floor.

  See §2 and §8.
- **The step rules out no set.** The loop's 38.3 % is inside D-045's band. D-TBD-2 expected it to overshoot past the band; on model 113 it doesn't (§4).
- **The pilot's wobble account** ("a little bit like propwash … but still looks somehow different") is reproduced as a roll line in the light punch on OTU10 and on the loop. On the numbers it comes out as a broad shake (§5). Which of these is the pilot's drone is the kit answer (§7).

## 1. The sets and the bench

| Set | Roll P / I / D, D min | Pitch P / I / D, D min | Yaw P / I | Where from |
|---|---|---|---|---|
| Builder's numbers | 65 / 20 / 70, 60 | 60 / 20 / 65, 60 | 45 / 30 | `FcSettings.Default`, the builder's configs (fc-profiles.md) |
| OTU10 | 78 / 24 / 84, 72 | 72 / 24 / 78, 72 | 45 / 30 | the fleet's configs (rate-tracking.md §4b) |
| Builder's loop | 87.1 / 26.8 / 93.8, 80.4 | 80.4 / 26.8 / 87.1, 80.4 | 60.3 / 40.2 | the numbers × 1.34 on every axis (design §6, `LoopScenario.Scaled`) |

**What the bench holds fixed:**
- Feedforward stays at 50 on every set, so only the PIDs differ.
- Everything else is model 113 as it stands:
  - the player's drone (`PoweredFlightCase.Drone`) on its 6S 900 KV drive;
  - the board's gyro and Betaflight 4.5's chain (TPA, D min, anti-gravity, airmode off);
  - the 1 kHz step with 4 kHz PID loops;
  - D-064's wake.
- Each cell flies the three sets on the same seeds.

**What it reads, as 1.5 read the clips** (`tools/reference/motion_bands.py`, ported):
- **The 6–14 Hz roll:** the camera's roll angle, as an RMS over the window (the clips' measure).
- **The narrowband peak** (`narrow_peak`) of a Welch spectrum, Hann over 2.048 s with half overlap. It gives the frequency, the width at half power (a pure line reads 0.70 Hz here), the peak over the band's median, and roll over pitch there.
  - The bench also gives the share of the 4–15.5 Hz roll power that falls in 6–14 Hz. That is the clips' band up to their Nyquist; E holds 7 %, C 20–27 % (measured, 1.5 §4).
- **The twist scan** (`twist_scan`) on the turn as the recorder's frames sample it:
  - 30 frames a second from 50 fields, advancing 2-2-1;
  - each frame is the mean over its field's 18.4 ms read;
  - windows of 32 frames, every 8 frames.
  - A window is a twist when the roll rate tops at 9–11 Hz, above twice its 4–6 Hz level, and roll leads pitch over 6–14 Hz.
  - The clips' third clause, roll at least twice the tracker's noise, has no counterpart: the sim has no tracker.
  - What the scan gives elsewhere (1.5): broadband motion fires it on 3–4 % of windows; a planted line of the sim's size fills over 80 %.
- **A clip-long stretch without a twist,** new here. Every start in each flight is tried with a window count equal to a clip's: E's 27 for the hover, and S's 88 and G's 9 for the cruise. The bench counts the share of those stretches that hold no twist. That share is how often a clip of that length, flown on the set at a random moment, would read as the clip did. It is counted from the flown series, because the windows overlap and the twists come in runs.
- **D-108's shake** (`ShakeScenario`, unchanged). A field shows the shake when it reaches 3.77 × the same flight's hover and at least 0.088°. It lasts "past the kick" when shown for 0.3 s or more.
- **The 200 °/s roll step on two rigs, each mirrored line for line:**
  - PropulsionTests' `TheBuildersPidsHoldAStableLoop`. The mirror reproduces that test's own print: 51 ms, 31.3 %.
  - RateTrackingCase's full-stick roll. The mirror reproduces `--rate-tracking`'s rows: 52 ms (31.5 %) and 48 ms (35.7 %).
- **The light punch** (`WobbleScenario.Punch`, 1.4's cell), held 3 s and read second by second.

**Seeds** (D-053):
- The hovers and cruises fly 40 seeds each: 60 s and 45 s a flight, 8880 and 6600 scan windows a cell.
- The climb, the shake cells and the punch fly 200 seeds each.
- The differences are paired by seed:
  - each set's roll over the numbers', seed by seed, is resolved when its 5–95 % spread excludes 1;
  - the shake's past-the-kick counts use McNemar's discordant flights, resolved when |b − c| > 2√(b + c).

## 2. The states the clips fly

**The hover:** Calm, 20 m up, a full pack, 60 s, seeds 1–40 (measured). The clips (1.5, measured):
- C, D and E hover at 1–1.5 m and hold 0.000–0.014°.
- No 8–11 Hz roll line stands above about 0.005°.
- E's 27 windows hold no twist.

| | 0.8 kg, numbers | 0.8 kg, OTU10 | 0.8 kg, loop | 3 kg, numbers | 3 kg, OTU10 | 3 kg, loop |
|---|---|---|---|---|---|---|
| Roll 6–14 Hz, median (5–95 %) | 0.0456° (0.0424–0.0484) | 0.0507° (0.0474–0.0530) | 0.0557° (0.0518–0.0588) | 0.0288° (0.0267–0.0313) | 0.0345° (0.0319–0.0372) | 0.0371° (0.0344–0.0399) |
| Over the numbers, seed by seed | — | 1.114 (1.078–1.145) | 1.212 (1.158–1.286) | — | 1.192 (1.176–1.217) | 1.281 (1.257–1.335) |
| Mean spectrum's peak in 6–14 Hz | 7.10 Hz, 3.09 Hz wide, × 4.6 | 8.19 Hz, 2.28 Hz, × 3.4 | 8.74 Hz, 1.82 Hz, × 5.7 | at the 6 Hz edge, 3.60 Hz | at the edge, 2.91 Hz | 6.87 Hz, 2.77 Hz, × 6.8 |
| Roll over pitch at the peak | 1.33 | 1.50 | 1.68 | 1.72 | 1.62 | 1.76 |
| 6–14 Hz share of 4–15.5 Hz (E 7 %, C 20–27 %) | 64 % | 81 % | 88 % | 31 % | 48 % | 60 % |
| Twists (seeds' 5–95 %) | 1.5 % (0.0–3.2) | 8.5 % (5.4–11.3) | 25.0 % (18.5–32.4) | 0.1 % (0.0–0.5) | 0.3 % (0.0–0.9) | 1.0 % (0.0–2.3) |
| E-long stretches with no twist (seeds' 5–95 %) | 68.0 % (39.8–100) | 14.7 % (0.5–33.7) | 0.8 % (0.0–4.6); none on 31 of 40 seeds | 95.9 % (86.2–100) | 92.3 % (72.4–100) | 79.1 % (50.5–100) |

**The cruise:** 20 m/s in Calm with the rotors' interference, 20 m up, 45 s after 15 s to settle, seeds 1–40 (measured). It trims to a tilt of 22.8° and 47.8 % mixer throttle at 0.8 kg, and 15.0° and 55.8 % at 3 kg. The clips (1.5, measured):
- The calm cruises B, G and S hold 0.000–0.040°; S holds 0.018–0.025° with no line.
- Twists: S none in 88 windows, G none in 9, B 3 in 35 (the recorder's).
- P, in severe wind, holds 0.014–0.044°.

| | 0.8 kg, numbers | 0.8 kg, OTU10 | 0.8 kg, loop | 3 kg, numbers | 3 kg, OTU10 | 3 kg, loop |
|---|---|---|---|---|---|---|
| Roll 6–14 Hz, median (5–95 %) | 0.0172° (0.0156–0.0200) | 0.0193° (0.0177–0.0217) | 0.0217° (0.0199–0.0241) | 0.0123° (0.0113–0.0147) | 0.0147° (0.0135–0.0173) | 0.0159° (0.0144–0.0187) |
| Over the numbers, seed by seed | — | 1.123 (1.051–1.181) | 1.258 (1.173–1.408) | — | 1.190 (1.169–1.212) | 1.286 (1.239–1.335) |
| Mean spectrum's peak in 6–14 Hz | 7.66 Hz, 3.17 Hz wide, × 3.4 | 8.47 Hz, 2.24 Hz, × 3.7 | 9.05 Hz, 1.95 Hz, × 5.5 | at the 6 Hz edge, 3.77 Hz | at the edge, 3.10 Hz | 6.90 Hz, 2.85 Hz, × 6.0 |
| Roll over pitch at the peak | 1.26 | 1.34 | 1.55 | 1.62 | 1.53 | 1.66 |
| 6–14 Hz share of 4–15.5 Hz | 69 % | 84 % | 90 % | 32 % | 49 % | 61 % |
| Twists (seeds' 5–95 %) | 3.7 % (0.6–7.3) | 15.1 % (6.7–23.6) | 37.0 % (18.8–51.5) | 0.2 % (0.0–0.6) | 0.6 % (0.0–1.2) | 1.2 % (0.0–2.4) |
| S-long stretches with no twist (seeds' 5–95 %) | 13.3 % (0–76.9); none on 29 of 40 seeds | 0 of 3120; none on 40 of 40 | 0 of 3120; none on 40 of 40 | 85.5 % (25.6–100) | 64.9 % (0–100); none on 4 of 40 | 41.4 % (0–100); none on 14 of 40 |
| G-long stretches with no twist (seeds' 5–95 %) | 74.6 % (52.2–94.3) | 32.3 % (14.0–58.6) | 7.3 % (0.0–21.0) | 98.1 % (94.3–100) | 95.2 % (88.5–100) | 91.4 % (82.8–100) |

**The 75 % climb:** 0.8 kg, a full pack, still air, from 1 s to 4 s after the step, seeds 1–200 (measured). It climbs at 14.0 m/s. No clip flies it.

| | Numbers | OTU10 | Loop |
|---|---|---|---|
| Roll 6–14 Hz, median (5–95 %) | 0.0383° (0.0289–0.0492) | 0.0436° (0.0338–0.0574) | 0.0573° (0.0387–0.0782) |
| Over the numbers, seed by seed | — | 1.132 (0.980–1.419) | 1.453 (0.998–2.087) |
| Mean spectrum's peak | 7.91 Hz, 2.06 Hz wide, × 3.9 | 8.86 Hz, 1.84 Hz, × 6.8 | 9.49 Hz, 1.28 Hz, × 16.8 |
| Roll over pitch at the peak | 1.56 | 1.68 | 2.22 |
| Twists (seeds' 5–95 %) | 6.4 % (0–25) | 30.9 % (0–62.5) | 62.6 % (25–100) |

**Read against the clips:**
- **No set puts a regular line into a state the clips fly.**
  - The most is the loop's light cruise: 37.0 % of windows, and 52.7 % on its loudest seed. A sim-sized line fills over 80 %.
  - Every mean spectrum is 1.8–3.8 Hz wide, against a pure line's 0.70 Hz: broad.
  - Only the loop's climb comes near a line: 62.6 % of windows, 1.28 Hz wide. No clip flies a climb.
- **The size matches S's on every set.** The light cruise's 0.017–0.022° falls inside or just under S's 0.018–0.025°, and the 3 kg cruise's 0.012–0.016° under it. Every cell is inside the calm clips' 0.000–0.040°.
  - 1.5 §4 had derived 0.036–0.05° for the numbers' cruise; flown, it is half that.
- **The hover is 3–4 times too lively on every set,** as 1.5 found: 0.029–0.056° against 0.000–0.014°. A set changes it by 11–28 %; the excitation sets it.
- **The shape is the excitation's first.**
  - The clips' motion falls off past 6 Hz: E holds 7 % of its 4–15 Hz power in 6–14 Hz.
  - The sim holds 31–90 % there. Even its most damped cell, the numbers at 3 kg, holds 31 %.
  - The twist scan compares 9–11 Hz with 4–6 Hz, so it is a test of that shape. A flat excitation raises every set's twists. The stretch rows show it: at 0.8 kg only 13.3 % of the numbers' S-long cruise stretches hold no twist, where S holds none in all 88 windows.
  - Until D-068's A8 corrects the wake's spectrum above 6 Hz, the twist counts can't be held against a set. What they show is the order: on the same excitation, the numbers read nearest the clips and the loop furthest.
- **The load decides as much as the set.** At 3 kg every set is under 1.2 % twists, near the 1.5 % that the numbers give at 0.8 kg. The clips record no cargo (1.5 §2).
- **Read stretch by stretch, as the clips are:**
  - At 0.8 kg, no S-long cruise stretch on OTU10 or the loop is free of twists (0 of 3120 each); 13.3 % are on the numbers. E-long hover stretches are clean on 68.0 %, 14.7 % and 0.8 %.
  - At 3 kg every set reads as S and as E most of the time: 41–86 % and 79–96 %.
  - So if S and E flew light, the clips speak against OTU10 and the loop on the sim's excitation, and only weakly for the numbers. If they flew heavy, the clips are consistent with all three.
- **The twists are under the feed's visible line in every hover and cruise.**
  - A twist starts to show at a 10 Hz band RMS of about 0.057° (derived, 1.5 §3).
  - The loudest hover or cruise cell, the loop's light hover, holds 0.0557° (median): just under that line, and at a level the excitation sets (above).
  - Of the climbs, the loop's median reaches it (0.057°), and OTU10's top 5 % (0.057°).

## 3. D-108's punch-out shake and PR-1

ShakeScenario: the drone 300 m up in still air, 0.9 of a pack, seeds 1–200 a cell (measured). PR-1 (pilot): the empty drone, a fast descent arrested by a sharp throttle increase, the image vibrating 0.3–0.7 s. The bench's reading of the pilot's "most", at least 70 % of seeds inside with the median inside too, is assumed (`ShakeScenario.Most`, D-108).

| Cell | Numbers | OTU10 | Loop |
|---|---|---|---|
| 0 kg, out of a 1.0 s drop (9 m/s): length median, 90 %, longest | 0.54 s, 0.64 s, 0.72 s | 0.70 s, 0.82 s, 0.96 s | **0.88 s, 1.08 s, 1.28 s** |
| the same, inside 0.3–0.7 s | **178 of 200: PR-1 met** | 131 of 200: missed by the "most" | **32 of 200: missed** |
| the same, the peak's median | 0.491° | 0.727° | 1.327° |
| 0 kg, out of a 0.6 s drop (5.3 m/s): past the kick; median | 54 of 200; 0.16 s | 101; 0.30 s | 140; 0.38 s |
| 0 kg, out of a 0.3 s drop (2.5 m/s): past the kick | 12 of 200 | 23 | 30 |
| 2 kg, out of 1.0 / 0.6 / 0.3 s drops: past the kick | 56 / 4 / 2 | 69 / 5 / 3 | 82 / 5 / 4 |
| 2 kg, out of a 1.0 s drop: median | 0.22 s | 0.24 s | 0.26 s |
| Past the kick on the six full punches out of a descent | **298 of 1200 (24.8 %)** | **390 (32.5 %)** | **458 (38.2 %)** |
| Against the numbers, flight by flight: only here / only on the numbers | — | 124 / 32: resolved (> 25.0) | 194 / 34: resolved (> 30.2) |
| A full punch or a gentle ramp from the hover, 0 and 2 kg: past the kick | 0 of 800 | 0 of 800 | 0 of 800 |

- **The numbers meet PR-1:** 89 % of the empty drone's shakes after a 9 m/s drop last 0.3–0.7 s, with the median at 0.54 s.
- **OTU10 is at the band's edge.** Its median of 0.70 s rounds inside. Its 65.5 % inside (59–72 % at 95 % confidence, binomial, derived) can't be told from the assumed 70 %.
- **The loop misses the band.** Its median is 0.88 s; only 16 % of shakes fall inside, and one in ten lasts past 1.08 s. Its loop rings longer per swing, and its swings start 2.7 times larger (1.33° against 0.49°).
- **"Doesn't happen much"** is the pilot's qualitative account, met by D-108 at 21.5 % on model 96. On model 113 the numbers give 24.8 %, OTU10 32.5 % and the loop 38.2 %. Each difference is resolved, but no pilot number bounds the rate.
- **PHY-10 holds on every set:** no shake past the kick from a held hover or a gentle step.

## 4. The 200 °/s roll step

Measured; both rigs are deterministic.

| Rig | Numbers | OTU10 | Loop |
|---|---|---|---|
| PropulsionTests' (the skids fixture, nominal, 500 m, still air): 90 % in, overshoot | 51 ms, 31.3 % | 46 ms, 36.2 % | 45 ms, 38.3 % |
| the same: within 5 % from; the last second's peak to peak | 189 ms; 5.22 °/s | 283 ms; 4.72 °/s | 273 ms; 4.45 °/s |
| rate-tracking's (the session's drone, 1 kg, Calm, full stick to 220 °/s; 3 seeds): 90 % in, overshoot | 52 ms, 31.5 % | 48 ms, 35.7 % | 47 ms, 37.2 % |
| D-045's regression band, 20–40 % | inside | inside | inside, 1.7 points under its top |

- **No set is ruled out by the step.** D-045's band is a regression band, not a real aircraft's measure. rate-tracking §5 found no published step data for the class, and D-045 leaves the feel to the pilot at G7.
- **OTU10's "45 ms with 38 %"** (rate-tracking §3) is the sim's own number on model 36, not a real aircraft's. On model 113 the same rig gives 48 ms with 35.7 %. It can't be read as evidence for or against a set.

## 5. The light, fresh, hard punch (1.4's cell)

`WobbleScenario.Punch`: 0.8 kg, a full pack, still air 300 m up; a 3 s hover, then the throttle to full with the sticks centred, held 3 s. Seeds 1–200, measured.

| | Numbers | OTU10 | Loop |
|---|---|---|---|
| First second, roll 6–14 Hz, median (5–95 %) | 0.0783° (0.0468–0.1159) | 0.0884° (0.0552–0.1456) | 0.1081° (0.0600–0.2142) |
| Over the numbers, seed by seed | — | 1.154 (0.833–1.570) | 1.401 (0.792–2.494) |
| At 0.10° or more | 33 of 200 | 64 of 200 | 118 of 200 |
| Mean spectrum's peak; its 8.5–11 Hz peak over the 4–6 Hz level | 8.1 Hz; × 3.1, no line | 9.0 Hz; × 6.0, a line | 9.4 Hz; × 10.4, a line |
| Seeds peaking at 8.5–11 Hz | 58 of 200 | 154 of 200 | 195 of 200 |
| Roll over pitch, the median seed | 1.10 | 1.17 | 1.32 |
| Median by second of the hold | 0.078 / 0.041 / 0.028° | 0.088 / 0.048 / 0.032° | 0.108 / 0.062 / 0.037° |

- **Every set's punch is visible:** above the 0.057° where a twist starts to show (derived, 1.5 §3).
- **It is a line on OTU10 and on the loop, and broad on the numbers.** Each set's ring decays to about a third by the third second (seed medians 0.35, 0.35 and 0.33).
- **The numbers and the loop match 1.4's cell** to the last digit: 0.078° with 58 of 200 seeds, and 0.108° with 195. That confirms the bench flies the same cell.
- **No clip flies it,** so it gives no verdict on its own (1.5 §0). It is the cell where the pilot's account can speak (§6).

## 6. Per set: what the evidence says

**The builder's numbers (65 / 20 / 70 on 6S): consistent.**
- PR-1 met (§3).
- PHY-10 holds.
- D-045's band: 31.3 %.
- No regular line in any clip state; the nearest of the three to the clips' shape. S-long cruise stretches without a twist: 13.3 % at 0.8 kg, 85.5 % at 3 kg.
- **Not reproduced:** a distinct roll line anywhere. In the light punch it shakes visibly but broadly (× 3.1, roll over pitch 1.10), like the punch-out shake.
  - That is against the set only if the pilot's drones fly these numbers on this plant and wobble as described. Then the question goes to the plant, not the set.

**OTU10 (78 / 24 / 84): no verdict.**
- PR-1 at its edge: median 0.70 s; 131 of 200 against the assumed 70 % (§3).
- PHY-10 holds.
- D-045's band: 36.2 %.
- No regular line in any clip state. At 0.8 kg it never flies a cruise stretch as long as S's without a twist (0 of 3120); at 3 kg it does on 64.9 %. That counts against it only if S flew light, and only on the sim's excitation.
- The punch-out shake 1.3 times as often as on the numbers: 32.5 % against 24.8 %, resolved.
- A roll line in the light punch (× 6.0, 154 of 200 seeds), as the pilot's account describes.

**The builder's loop (× 1.34 on 6S): against, on PR-1, as the plant stands.**
- The empty drone's shake after a 9 m/s drop has a median of 0.88 s, and only 16 % fall inside the pilot's 0.3–0.7 s (§3).
- PHY-10 holds.
- D-045's band: 38.3 %.
- No regular line in any clip state, but the most twists of the three, in every state. At 0.8 kg no S-long cruise stretch and almost no E-long hover stretch (0.8 %) is free of them; at 3 kg 41.4 % and 79.1 % are. That counts against it only if the clips flew light, and only on the sim's excitation.
- The punch-out shake 1.5 times as often as on the numbers: 38.2 %, resolved.
- The clearest roll line in the light punch (× 10.4, 195 of 200).
- **What would reopen it:**
  - the re-ingested wash (σ up to 10 % of thrust, design §8) proving weaker than the sim's;
  - or PR-1's drone flying a different loop gain from the one asked about here (§7).

**What D-TBD-2 listed as the loop's costs, measured now:**
- "The roll step overshoots more than D-045's band": no, 38.3 %.
- "The punch-out shake comes more often than D-108's 21.5 %": yes, 38.2 % against the numbers' 24.8 %.
- "The cruise's 4–15 Hz band rises by about a third": by a quarter in 6–14 Hz, 1.258 at 0.8 kg and 1.286 at 3 kg.

## 7. What remains for the pilot's kit answer

The pilot's gate answer, which PID set and pack their 6S drones fly, maps onto the decision as follows. PR-1's drone is the pilot's own, so its set is part of the same answer.

| The kit answer | What the evidence then says |
|---|---|
| **The builder's numbers on 6S** | The sim's default is the pilot's set, and it meets PR-1. If those drones wobble as described, the account is not reproduced as a line: a plant question (what makes the line on their drone), not a set question. |
| **OTU10 on 6S** | The sim's OTU10 is the pilot's set. PR-1 sits at the edge of its band, and the light punch gives the described line. Nothing in this bench rules it out. |
| **The builder's numbers on 8S** (the builder's loop) | The × 1.34 set is the pilot's loop, and it misses PR-1 on the sim's wash. The wash's strength becomes the open question before that set can fly. |
| **Not known / something else** | The evidence orders the sets, nothing more: the numbers meet every target; OTU10 is at PR-1's edge; the loop is outside it. |

**What the answer can't settle:** the clips' cargo, which decides whether a light-load twist is held against a set (§2), and the excitation's shape above 6 Hz (A8).

## 8. What this bench can't resolve

- **The excitation's spectrum (A8).** Every twist count and every hover level is the loop's response to a wake spectrum that is too flat above 6 Hz (1.5 §4). The order of the sets survives a correction; the counts do not.
- **The clips' load.** OTU10 and the loop differ from the numbers mostly at a light load. At 3 kg all three are under 1.2 % twists, and they read as S on 41–86 % of stretches.
- **The clips' detection floor.**
  - A line stands out from about 0.005–0.01° in a quiet hover and about 0.03° in a busy flight (1.5 §6).
  - The 3 kg cruise's 0.012–0.016° is near that floor.
  - The scan's noise clause, not applied here, would remove some of the sim's quietest twists.
- **The wash's strength.** PR-1's verdict on the loop rests on the re-ingested wash (D-108: three fifths of the shake). No measurement of this drone pins its strength (σ up to 10 % of thrust, design §8), and the bench does not vary it.
- **The 8S plant.** The loop is flown as × 1.34 on the 6S drive, design §6's equivalence at equal mixer throttle. The 8S drive's own hover sits at a lower throttle (1.9 dB, loop-margins.md), which is not flown.
- **Feedforward and yaw.** Feedforward is held at 50 on every set. The loop scales yaw too, as design §6 does; OTU10 keeps the builder's yaw.

**Earlier numbers this run corrects** (measured, model 113; their notes are not edited here):
- **PropulsionTests' comment** says 34.3 % for the builder's chain. The test prints 31.3 %, and D-TBD-2's "keeps its 34 %" quotes the comment.
- **rate-tracking §3's model 36 rows:** 49 ms (33 %) and 45 ms (38 %) are now 52 ms (31.5 %) and 48 ms (35.7 %).
- **Design §8's light hover:** "0.036° on either loop" flies as 0.046° on the numbers and 0.056° on the loop. The loop adds 21 %; it doesn't leave the hover alone.
- **Design §8's 75 % climb:** 0.05° and 0.05–0.07° fly as 0.038° and 0.057° (medians).
- **1.5 §4's cruise:** the derived 0.036–0.05° flies as 0.017°.
