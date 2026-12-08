# The PID wobble's band in the clips (w26-pid-wobble 1.5)

The pilot's clips read the way the sim reads its wobble (`WobbleScenario`): the roll's 6–14 Hz band, its narrowband peak, and roll against pitch. They are set against `flightbench --wobble` on the builder's numbers and on the builder's loop (the PIDs × 1.34, design §6). Nothing was tuned. The note measures and gives verdicts; the choice of loop is task 1.6's.

Clips are cited by letter and frame (`B f231` = clip B, frame 231, 1-based, about 30 frames a second). Every number is labelled: **measured** (read off the clips or the bench), **derived** (computed from measured or published numbers), **assumed**.

Run it again (the clips' logs are local, under the git-ignored `reference/_frames/`):

```
python -m pytest tools/reference/tests/test_motion_bands.py
dotnet run -c Release --project tools/flightbench -- --wobble > wobble.txt
python tools/reference/motion_bands.py --sim wobble.txt
python tools/reference/motion_bands.py --letter C --segment hover=2-120 --segment advance=121-180 --segment whole=2-286
python tools/reference/motion_bands.py --csv reference/_frames/S/ground.csv --segment field=2-240 --segment whole=2-736
```

§8 lists every clip's command.

## 0. The answer

- **No clip flies the wobble's trigger.** None holds a light, fresh, hard punch from a hover, a hard climb, or a punch out of a descent (§2). So the sim's punch, arrest and 75 % climb get **no verdict** on either loop. The clips neither confirm the builder's loop nor rule it out.
- **No clip shows a regular 9–11 Hz roll twist** (measured, §5). Over 2.7 minutes of tracked flight in ten clips, 10 of 367 one-second windows hold a roll-led line at 9–11 Hz (2.7 %). Against that, 27 hold a pitch-led line (7.4 %), and a random walk gives 3–4 %. They form 6 events, each 1.1–1.6 s long, and each is explained:
  - 5 are the recorder's field step in a turn (B, C, H)
  - 1 is weed contact (D)
  
  A line the size of the sim's punch fills more than 80 % of the windows when planted in a test, so it would not be missed.
- **Hover: too shaky, on both loops.**
  - The sim's 3 kg hover holds 0.029° RMS (measured). The light hover is 0.036° on either loop (derived, design §8).
  - The near-ground hovers C, D and E hold 0.000–0.014° (measured): the sim is 2–4 times livelier in 6–14 Hz.
  - The clips' hover motion above 4 Hz sits at 4–6 Hz: in E, 7 % of the 4–15 Hz power falls in 6–14 Hz (measured).
  - The loop doesn't cause it: both loops give the same 0.036° (design §8). The excitation's spectrum above 6 Hz does.
- **Cruise: no sim cell.** The clips' cruise holds 0.000–0.031° (B, G, S, calm and dry) and 0.014–0.044° (P, severe wind and rain), all measured. These are the targets for a cruise cell on each loop. The design (§6) warns that the builder's loop raises this band by about a third.
- **Surprises:**
  - The recorder's own field-step line sits at 9.95–10.01 Hz, inside the twist band.
  - In one block of B, the retime against that line doubles it instead of removing it: 0.050° on the frames' clock, 0.084° retimed (§5).

## 1. The measure

**The sim's terms** (`WobbleScenario`, loop-margins.md §5):
- the camera's turn at 1 kHz over a 1 s hold, with a rectangular window
- the RMS between 6 and 14 Hz, of the angle and of the rate (each bin's rate over 2πf)
- the mean spectrum's peak over 2–40 Hz
- `PeaksIn`: the peak lies at 8.5–11 Hz and stands above twice the 4–6 Hz level

**The same terms on the clips** (`motion_bands.py`):
- the frame-to-frame turn of the tracker's log (rotation-only registration, `track_motion.py`; or the ground fit, `ground_motion.py`, which takes forward flight's parallax out of a cruise)
- a Welch spectrum, Hann, 64 frames (2.1 s); 32 frames where no run holds 64
- per axis, the 6–14 Hz RMS of the angle and the rate, the same as `WobbleScenario.BandRms`
- per segment, the roll rate's narrowband peak over 6–14 Hz:
  - its frequency, interpolated only when the top bin is inside the band
  - its width at half power; a pure line reads the window's own width, 0.67 Hz at 64 frames and 1.35 Hz at 32
  - its power over the band's median
  - roll against pitch, over the band and at the peak

**The real bounds** take out the measurement's own share, as hover-micro-motion.md §2.4 does for P:
- both bounds: the tracker's noise (the turn fitted on two checkerboard halves of the grid)
- the low bound also: the parallax (top half against bottom)
- both bounds also, in a band from 4 Hz up: the single-frame glitches

**The twist scan** looks for the wobble where the sim makes it: briefly.
- 32-frame windows (1.07 s, the sim's 1.0 s hold), every 8 frames
- each window is put to `PeaksIn`'s test: the roll rate's top over 2 Hz to the Nyquist lies at **9–11 Hz** (`TWIST`), above twice its 4–6 Hz level
- a **twist** also has roll at least equal to pitch and at least twice the window's own noise
- a **control** is the same test led by pitch. A real roll wobble outnumbers its controls; the recorder's and the tracker's lines don't.
- runs of twist windows are **events**

**The recorder's clock is put right first.** A frame shows the newest whole field: about 30 frames a second from 50 fields, advancing 2, 2, 1 fields (ground-micro-motion.md §6). In a turn, that alone makes a line at fps/3, 9.95–10.01 Hz here, inside the twist band.
- `retime()` fits the field step per 150 frames and rescales each frame's turn
- it keeps the frames' clock where the fit doesn't lower the second-difference power

**Checked on planted signals** (measured, `tests/test_motion_bands.py` and 6 random phases each, through the field pick and a 0.4 Hz sway):

| Planted roll | Read RMS over planted | Roll / pitch read over planted | Twist windows |
|---|---|---|---|
| 0.10° at 9.5 Hz, pitch at half (the test) | 0.85–1.05 | 0.70–1.05 (asserted 1.4–2.1 for a planted 2) | > 80 % (asserted) |
| 7 Hz | 0.988–0.997 | 0.98–1.00 | — |
| 8.5 Hz | 0.976–0.993 | 0.944–0.987 | — |
| 9.5 Hz | 0.911–0.926 | 0.726–0.966 | 90–109 of 109 |
| 10 Hz | 0.943–1.025 | 0.788–1.029 | — |
| 10.5 Hz | 0.904–0.952 | 0.608–0.967 | 67–99 of 109 |
| 12 Hz | 0.963–0.980 | — | — |
| 6–14 Hz, frames' clock (no retime) | 0.965–1.062 | 0.90–1.04 | — |

- **A steady 10 °/s turn:** on the frames' clock, every window is a false twist at fps/3. Retimed, there are none (asserted).
- **Broadband motion** (a random walk, seeds 1–3): 3–4 false twists in 109 windows (3–4 %). The band's peak stands only 1.2–1.5 times over its median.
- **A 2 s burst at 9.5 Hz** inside a quiet flight: one event, where the burst is (asserted).
- **So the retime reads a line at 9.5–10.5 Hz up to 10 % low,** and roll over pitch up to 40 % low. Its bias is small next to the 2–4 times of §4.

## 2. The clips and their flight states

| Letter | Segment | Frames | State, height | View (terrain.md §1) |
|---|---|---|---|---|
| A | glide | f2–240 | a shallow descent at 2–6°, high to low | steppe meadow, overcast, flat light |
| A | low | f241–390 | the descent's last, a few m above the grass | |
| B | cruise | f2–230 | a low pass over a dry field | cratered dry field, low warm sun |
| B | end | f231–305 | the last approach, fast and close to the ground (speed over depth 5.2 /s); the picture is lost after it | |
| C | hover | f2–120 | a hover at about 1–1.5 m | village yard, bright sun |
| C | advance | f121–180 | a slow advance at about 1 m | |
| D | hover | f2–150 | a hover at about 1 m, weed tops at the lens | overgrown yard, sun ahead |
| D | push | f151–205 | forward through weeds: contact | |
| E | hover | f2–150 | a steady hover at about 1–1.5 m, the cleanest segment | damaged house front, soft clear light |
| E | advance | f151–235 | a slow advance, nose down | |
| F | drift | f2–210 | a drift at 0.5–1 m inside a tree belt, in the rotors' own dust (ground effect) | tree belt, sun through branches |
| G | cruise | f2–100 | a fast low pass along a tree strip; it dives into vegetation at f100–118 | low warm sun |
| H | creep | f2–600 | a slow weave at 0.3–0.6 m along a belt edge, lodged grass at the lens | overcast |
| P | belt | f121–360 | straight flight high above the fields across a tree belt and its scrub, in severe wind and heavy rain | stubble fields, overcast, rain (wind.md) |
| P | field | f361–673 | the same, over open field | |
| P | later | f688–1417 | the same, the rest of the clip | |
| S | field, village, road | f2–240, f241–420, f421–736 | a low cruise at about 6–12 m along a village street | bright high overcast, damp |

Heights and states from ground-micro-motion.md §1 and wind.md §1 (measured there). The clips carry no record of throttle, cargo or pack that this note uses: the state is read from the picture's motion.

**Not used:**
- **L:** at night the tracker locks onto the on-screen display, so it reads 0.003° in every band (measured). That is the display's stillness, not the drone's.
- **X and Y:** another game, not a drone (hunter-track.md).
- **The photos:** they are not feed footage.

**Which manoeuvres the clips hold:** hovers, slow advances, creeps and drifts near the ground; low and high cruise; a long descent; contact. None holds a punch-out, a hard climb from a hover, or an arrest out of a descent.

## 3. The sim's cells

`flightbench --wobble`, model 113, the board's gyro. All measured on the bench's 200 seeds (punch, arrest) or 40 seeds (descent, hover); run on AC, Balanced plan. The roll angle's 6–14 Hz RMS gives the seeds' median with their 5–95 % range in brackets. `motion_bands.py --sim` reads the bench's print into these terms.

| Cell | Loop | Roll 6–14 Hz | Pitch | Roll / pitch | Mean spectrum's peak | 8.5–11 Hz peak over 4–6 Hz level | Seeds peaking at 8.5–11 Hz |
|---|---|---|---|---|---|---|---|
| Punch, 0.8 kg, full pack, 1 s at full throttle from a hover | builder's loop (× 1.34) | **0.108°** (0.060–0.214) | 0.085° | 1.32 | 9.4 Hz | × 10.4: a line | 195 of 200 |
| the same | builder's numbers | **0.078°** (0.047–0.116) | 0.070° | 1.10 | 8.1 Hz | × 3.1: no line | 58 of 200 |
| the same, no filter chain (known-wrong) | builder's loop | 0.029° | 0.030° | 1.00 | 8.1 Hz | × 1.5 | — |
| the same, 3 kg (known-wrong) | builder's loop | 0.052° | 0.038° | 1.42 | 7.6 Hz | × 1.4 | — |
| Arrest: a chop, then a full punch until the fall stops | builder's numbers (the bench's default) | 0.174° (0.082–0.302) | 0.172° | 0.99 | 8.4 Hz | × 3.6: no line | 90 of 200 |
| Descent at 25 % throttle, in the ring | builder's numbers | 0.049° (0.035–0.082) | 0.042° | 1.23 | 3.8 Hz | × 0.5 | 0 of 40 |
| Hover, 3 kg, 60 s, 20 m up, calm | builder's numbers | **0.029°** (0.027–0.031) | 0.017° | 1.69 | 5.1 Hz | × 0.5 | 0 of 40 |

**Not flown by the bench:** the light hover, the 75 % climb, the cruise, and every state but the punch on the builder's loop. Design §8 derives them:

| Cell | Builder's numbers | Builder's loop |
|---|---|---|
| hover, 0.8–1 kg | 0.036° (a peak of 2.9 at 7.9 Hz) | 0.036° (4.7 at 9 Hz) |
| 75 % climb | 0.05° | 0.05–0.07° |

**What the feed shows:**
- **The threshold:** one luma sample, 0.088° (D-106).
- **A 10 Hz roll of amplitude A** twists a field by 1.09 A, first row against last (design §8). So a 10 Hz band RMS of about 0.057° is where a twist starts to show (derived).
- **The sim's punch is above that on both loops.** It is a line on the builder's loop and broad on the builder's numbers.

## 4. The clips against the sim, per manoeuvre and letter

Each clip's 6–14 Hz roll is given as its real bounds (measured, §1). The sim's value is the seeds' median, measured unless marked derived.

| Manoeuvre | Clip, frames | Clips' roll 6–14 Hz | Sim, builder's numbers | Sim, builder's loop | Verdict |
|---|---|---|---|---|---|
| **Full punch from a hover** | none | — | 0.078° (0.047–0.116), no line | 0.108° (0.060–0.214), a line at 9.4 Hz | **no verdict**: no clip flies it |
| **Hard climb (75 %)** | none | — | 0.05° (derived) | 0.05–0.07° (derived) | **no verdict** |
| **Arrest out of a descent** | none | — | 0.174° (0.082–0.302) | not flown | **no verdict** |
| **Hover near the ground** | C f2–120 | 0.008–0.014°; roll/pitch 1.45; peak 9.93 Hz, the recorder's line (fps/3 10.01) | 3 kg at 20 m: 0.029° (0.027–0.031); light: 0.036° (derived) | light: 0.036° (derived) | **too shaky**: × 2.1–3.7 (3 kg), × 2.6–4.7 (light) |
| | D f2–150 | 0.000–0.007°; roll/pitch 0.77; its top at the 6 Hz edge | the same | the same | **too shaky**: × 3.9 or more |
| | E f2–150 | 0.0105–0.011°; roll/pitch 1.00; its top at the 6 Hz edge | the same | the same | **too shaky**: × 2.6–2.7 (3 kg), × 3.2–3.4 (light) |
| **Slow advance near the ground** | C f121–180 | 0.011–0.053°; roll/pitch 2.38; broad (width 3.1 Hz) | no cell | no cell | no verdict; the clips' number is the target |
| | E f151–235 | 0.000–0.007°; roll/pitch 0.59 | no cell | no cell | the same |
| **Drift in own dust, 0.5–1 m** | F f2–210 | 0.030–0.039°; roll/pitch 2.35; broad (3.85 Hz) | no cell | no cell | the same |
| **Creep, grass at the lens, 0.3–0.6 m** | H f2–600 | 0.021–0.035°; roll/pitch 0.98; broad (1.9 Hz) at 10.05 Hz, the recorder's line | no cell | no cell | the same |
| **Contact (a push into weeds)** | D f151–205 | 0.150–0.202°; pitch 0.375°, roll/pitch 0.54; 10.03 Hz, broad (2.5 Hz) | no cell (contact) | no cell | outside the wobble: pitch-led contact |
| **Long shallow descent** | A f2–240, f241–390 | 0.004–0.014°, 0.008–0.009° | the descent cell is a 25 % drop in the ring (0.049°, a 3.8 Hz peak): another state | — | **not comparable** |
| **Low cruise, calm** | B f2–230 | 0.000–0.006°; roll/pitch 0.84 | not flown | not flown | target only; see the note below |
| | G f2–100 | 0.000–0.040°; roll/pitch 2.35; its top at the 6 Hz edge | not flown | not flown | the same |
| | S f2–736 (field, village, road) | 0.018–0.025° (0.021–0.028, 0.025–0.031, 0.012–0.021); roll/pitch 0.79–1.41; no line | not flown | not flown | the same |
| **Fast final approach** | B f231–305 | 0.000–0.044°; a 10.7 Hz peak that is the recorder's (§5) | no cell | no cell | no verdict |
| **Cruise in severe wind and rain** | P f361–673 | 0.026–0.044°; roll/pitch 1.17; its top at the 6 Hz edge | not flown | not flown | target only |
| | P f688–1417 | 0.014–0.037°; roll/pitch 0.55; broad | not flown | not flown | the same |
| **Crossing a tree belt in that wind** | P f121–360 | 0.057–0.080°; roll/pitch 1.72; broad (3.2 Hz) at 10.8 Hz | no cell | no cell | the loudest broadband roll in any clip's flight; no sim cell |

**The hover verdict, and what could move it:**
- The gap is 2–4 times. The measure's quantified biases total under 15 %:
  - the retime's: up to 10 % low, 2.5 % high (§1)
  - a field's exposure averaging a 10 Hz roll over up to 20 ms: 6 % low (derived; the exposure assumed)
  - compression can only read low, by an amount not quantified (§6). Were it large, the gap would shrink by it.
- **The states differ.**
  - The clips hover at 1–1.5 m, in ground effect, with an unknown cargo.
  - The sim's measured cell is 3 kg at 20 m in calm air.
  - The light cell is derived, not flown.
- **The spectrum's shape, not only its level.**
  - D-106 put the sim's hover above 4 Hz at E's top: 0.042° roll, model 94.
  - In 6–14 Hz the sim holds 0.029° of that, about half the 4–15 Hz power (derived across models).
  - E holds 0.011° of its 0.042°, 7 % of the power (measured). C holds 20–27 %.
  - So the sim's hover carries too much of its motion above 6 Hz; the clips' falls off past 6 Hz.
  - Neither loop changes this: design §8 gives 0.036° on both.
- **No hover line.** No near-ground hover holds an 8–11 Hz roll line above about 0.005° (E and D, measured: their 6–14 Hz top sits at the 6 Hz edge, with noise at 0.001–0.004°). C's line is the recorder's (§5).

**The cruise, for 1.6:**
- The bench flies no cruise, so there is no verdict.
- The design places the cruise's margin (4.9 dB, measured in 1.1) between the light hover's (5.3 dB) and the 75 % climb's (3.6 dB). Read off §8, the sim's cruise band would be 0.036–0.05° on the builder's numbers (derived, not flown).
- That is 1.2 times S's loudest segment to over 6 times B's calm cruise, and at or just above P's storm cruise (0.044° at its top).
- The builder's loop would add about a third (design §6).

## 5. A regular 9–11 Hz roll twist?

**No, in no flight state.** The twist scan over each clip's whole length (measured):

| Letter | Windows | Peaks at 9–11 Hz | Roll-led (twists) | Pitch-led (controls) | Events |
|---|---|---|---|---|---|
| A | 46 | 1 | 0 | 6 | — |
| B | 35 | 4 | 3 | 2 | f226–273: 3 windows, 0.086° at 10.4 Hz |
| C | 18 | 1 | 1 | 0 | f10–41: 1 window, 0.012° at 10.1 Hz |
| D | 21 | 4 | 2 | 1 | f130–169: 2 windows, 0.160° at 9.8 Hz |
| E | 27 | 1 | 0 | 4 | — |
| F | 21 | 0 | 0 | 0 | — |
| G | 9 | 0 | 0 | 1 | — |
| H | 71 | 5 | 4 | 4 | f258–289: 0.097° at 9.8 Hz; f334–373: 2 windows, 0.078° at 10.2 Hz; f590–621: 0.074° at 10.3 Hz |
| P | 31 | 2 | 0 | 9 | — |
| S | 88 | 0 | 0 | 0 | — |
| **All ten** | **367** | **18** | **10 (2.7 %)** | **27 (7.4 %)** | **6 in 161 s: 2.2 a minute** |

Roll-led windows are fewer than pitch-led ones. They also come at the random walk's rate (3–4 %).

**Each event explained** (measured, unless marked):
- **B f226–273, the fast final approach: the recorder.**
  - From f240 to f256 the drone banks steadily at about −8 °/s.
  - Every third frame turns about half as far as its neighbours: f242, 245, 248, 251 and 254 turn −0.12 to −0.24°, the others −0.25 to −0.50°. That is the 2-2-1 field step.
  - On the frames' clock the line reads 0.050° at 10.35 Hz. At 8.3 °/s the field pick predicts 0.048° (derived: the rate × the frame's 5.8 ms lag spread, hover-micro-motion.md §2.3).
  - Retimed it reads 0.084°: this block's field-step fit (f152–301, residual power × 0.81) is off here, and it adds a line instead of removing one.
  - The rotation-only log shows the same pattern in these frames (f242, 245, 248, 251, 254 again the small ones). A low-confidence frame (f252) breaks its run, so its scan holds one window there and no event.
- **C f10–41, the hover: the recorder.**
  - 0.012° at 10.1 Hz, the recorder's line within 0.1 Hz, during a slow roll (1.8 °/s RMS).
  - Its size is the field pick's on that roll: 0.011° (derived).
  - It is 7 times under the visible line.
- **H f258–289, f334–373 and f590–621, the creep: the recorder.**
  - They come in turns of 6–20 °/s, where the field pick gives 0.035–0.12° (derived).
  - They read 0.074–0.097°.
  - H's pitch-led controls (4) equal its twists (4).
- **D f130–169: contact.**
  - These are the windows that run into the push into the weeds (it starts at f151): 0.16° at 9.8 Hz.
  - The push as a whole is pitch-led: roll 0.20°, pitch 0.37°.

**The loudest second of roll in each clip** (the twist scan's 6–14 Hz raw band, before the noise and glitch bounds; measured). Seconds over the visible line, 0.088°, are in bold:

| Letter, segment | Median window | Loudest window | Its top | Pitch there | What it is |
|---|---|---|---|---|---|
| A glide / low | 0.011° / 0.009° | 0.042° / 0.013° | 1.8 / 2.8 Hz | 0.027° / 0.009° | slow motion's tail |
| B cruise / end | 0.007° / 0.069° | 0.012° / 0.084° | 1.9 / 10.2 Hz | 0.012° / 0.012° | the end's is the recorder (above) |
| C hover / advance | 0.012° / 0.026° | 0.028° / **0.090°** | 9.7 / 1.7 Hz | 0.017° / 0.037° | the advance's is broad |
| D hover / push | 0.007° / 0.202° | 0.017° / **0.202°** | — / 10.0 Hz | 0.006° / 0.375° | contact, pitch-led |
| E hover / advance | 0.010° / 0.006° | 0.015° / 0.068° | 4.0 / 11.0 Hz | 0.010° / 0.172° | pitch-led |
| F drift | 0.008° | **0.170°** (f146–177) | 11.6 Hz | 0.065° | broad (3.9 Hz wide); real 0.049–0.096° once the single-frame glitches are out |
| G cruise | 0.018° | 0.077° | 0.2 Hz | 0.025° | slow motion's tail |
| H creep | 0.024° | **0.097°** | 9.8 Hz | 0.033° | the recorder (above) |
| P belt / field / later | 0.022° / 0.028° / 0.028° | **0.137°** / 0.072° / 0.081° | 10.8 / 5.2 / 11.7 Hz | 0.064° / 0.063° / 0.130° | the belt's is the wind, broad, not above twice its 4–6 Hz level |
| S field / village / road | 0.020° / 0.018° / 0.017° | 0.059° / 0.058° / 0.036° | 12.3 / 2.3 / 2.8 Hz | 0.030° / 0.029° / 0.036° | — |

**What this says:**
- Outside B's end and D's push, the clips' ordinary seconds hold 0.006–0.028° of 6–14 Hz roll (medians).
- Seconds past the visible line come with contact, with severe wind over a belt, in the rotors' own dust, or with the recorder in a turn.
- None is a narrow roll line at 9–11 Hz.

## 6. What the clips cannot resolve

**The field rate.**
- The frames sample at about 30 a second, from 50 fields. The Nyquist is 15 Hz, so 9–11 Hz sits at 0.6–0.73 of it.
- Motion at 16–24 Hz folds into 6–14 Hz (derived: 30 − f), and the band can't tell it from its own.
- The recorder's 2-2-1 field step makes a line at fps/3 (9.95–10.01 Hz) in any turn: the very band where the wobble lives.
  - The retime takes it out of steady turns. It reads a real line up to 10 % low (§1).
  - Where its fit is off, it can double the line (B f240–256, §5).
  - So a line within about 0.3 Hz of fps/3 is never attributed to the drone without the frames' own pattern being checked.
- **The twist within a field is not measured.**
  - The tracker fits one turn per frame, and its per-row residual (row wobble, 0.7–1.9 px in these clips) is set by parallax and compression.
  - A field's twist follows from its frame-to-frame roll instead: 1.09 A at 10 Hz (design §8).
  - A twist of 0.218° moves the picture's sides by about 2.5 luma samples between the first row and the last (derived from D-106's 0.088° a sample) and the centre by none. No clip's frames show that as a separate measure.

**Compression.**
- The messenger's H.264 re-encode (video-feed.md §1) quantises small motion and can hold a still block still.
- Its random error is inside the checkerboard noise below. A common hold, where the whole picture freezes a little, would read as less motion, never more. It is not quantified.
- So compression can only make the quietest numbers (the hovers' 0.000–0.014°) too low. Where it acts, the true band is larger, and the hover's gap (§4) shrinks by that much.
- The picture behind it is a PAL field of about 450 × 286 luma samples.

**The motion estimator's floor** (measured, per segment):
- **The noise:** the checkerboard noise in 6–14 Hz is 0.001–0.007° in roll, and up to 0.010–0.014° in B's end, C's advance and G.
- **The parallax:** in low or close flight the parallax reaches 0.013–0.032°, which takes every low bound in B's end, G and P's belt to near zero.
- **The glitches:** single-frame fit jumps hold more than half the power of F's loudest second (its 0.17° reads 0.049–0.096° without them).
- **The twist scan:** it fires on broadband motion in 3–4 % of windows.
- **What it detects:** a line stands out from about 0.005–0.01° in a quiet hover and from about 0.03° in a busy creep or storm (derived from the noise and the windows' medians; C's 0.012° event was caught).
- **The estimators differ:** for B's end, the rotation-only log and the ground fit give different bands (0.021–0.039° and 0.000–0.044°). Where they differ, neither is taken alone.

**What the clips don't record.**
- Throttle, cargo and pack charge are not read. A clip's state is inferred from its motion.
- The camera's mount (rigid in the sim) is the builds' own.

## 7. For task 1.6

- **The clips can't decide the loop on the punch.** Neither the builder's numbers (0.078°, broad) nor the builder's loop (0.108°, a 9.4 Hz line) has a clip to match.
- **The clips do bound the loop elsewhere** (measured):
  - no 8–11 Hz roll line above about 0.005–0.01° in a near-ground hover
  - no regular roll twist in 2.7 minutes of hover, creep, cruise, storm and descent
  - 0.000–0.031° of 6–14 Hz roll in a calm cruise, and up to 0.044° in severe wind
  
  A loop that puts a line into a hover or a cruise fails these. Design §8 says the builder's loop makes its line only in a punch and a hard climb.
- **Cells worth flying,** so these bounds become verdicts:
  - a light hover on both loops, with the narrowband peak
  - a 20 m/s cruise on both loops
  - a 75 % climb on both loops
- **The hover's 6–14 Hz excess (× 2–4) is the excitation's, not the loop's.** It belongs to the wake spectrum's work (D-068's A8), not to 1.6.
- **The pilot's account** (a distinctive wobble, sometimes, on a hard throttle-up) is not in this footage. One recording of that moment would settle the punch: a light, fresh pack, the throttle up hard, the picture twisting.

## 8. Reproduce

Each clip was tracked first:
- `track_motion.py`, with `--fields` for B and G
- `ground_motion.py` for the ground fits of A, B, G and S

Then `motion_bands.py`, run from the repo root, with `--root` at the checkout holding `reference/`. Outputs go only under `reference/_frames/` (local).

```
python tools/reference/motion_bands.py --csv reference/_frames/A/ground.csv --segment glide=2-240 --segment low=241-390 --segment whole=2-420
python tools/reference/motion_bands.py --csv reference/_frames/B/ground.csv --segment cruise=2-230 --segment end=231-305 --segment whole=2-310
python tools/reference/motion_bands.py --letter C --segment hover=2-120 --segment advance=121-180 --segment whole=2-286
python tools/reference/motion_bands.py --letter D --segment hover=2-150 --segment push=151-205 --segment whole=2-313
python tools/reference/motion_bands.py --letter E --segment hover=2-150 --segment advance=151-235 --segment whole=2-258
python tools/reference/motion_bands.py --letter F --segment drift=2-210 --segment descent=211-245 --segment whole=2-250
python tools/reference/motion_bands.py --csv reference/_frames/G/ground.csv --segment cruise=2-100 --segment whole=2-118
python tools/reference/motion_bands.py --letter H --segment creep=2-600 --segment whole=2-736
python tools/reference/motion_bands.py --letter L --segment whole=2-210
python tools/reference/motion_bands.py --letter P --segment belt=121-360 --segment field=361-673 --segment later=688-1417 --segment whole=2-1417
python tools/reference/motion_bands.py --csv reference/_frames/S/ground.csv --segment field=2-240 --segment village=241-420 --segment road=421-736 --segment whole=2-736
python tools/reference/motion_bands.py --csv reference/_frames/B/ground.csv --no-retime --segment end=231-305
python tools/reference/motion_bands.py --csv reference/_frames/B/motion.csv --segment end=231-305 --segment cruise=2-230
python tools/reference/motion_bands.py --sim wobble.txt
```

The loudest-window table (§5) is the same twist scan with each window's roll kept. The side-by-side sheet, with the clips' bands, the sim's cells and the windows, stays local in `reference/_compare/` (REAL-03).
