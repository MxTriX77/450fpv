# W27: what breaks a blade: stones, a wall, a jam, designed (`w27-pilot-flight` 1.9)

The pilot, after flying model 113 (ledger P48): "a prop blade break doesn't affect the flight realistically. or i am wrong - test. in general props breaking feels too forgiving". And P47: grinding props "get damaged … or they break".

Two things made this note necessary. The groove (unit 1.6d) lets a rotor mill soil, but the table's stones then snap a blade at its root 7 to 96 ms into every grind. The flown ESC (unit 1.6a) drops a stopped rotor at once, so a wall graze now crashes the drone. **Design and hand arithmetic only: no sim code and no `drone.json` value changed.**

- **Branch:** `unity/physics/physics-integration-2--w27-strikes-design`, off the line at acf7cec0 (model 126, three blades, log format 76).
- **The hand numbers:** `python tools/flightbench/handcalc/w27_strikes.py [--beam]` prints every number here (§12 holds its key lines).
- **Measured here** (model 126): `fb --strike-one wall 10 1`, `fb --blade-break 1`. **Handed back by the builders, not re-measured:** the stones' breaks on the groove's build (1.6d's outcome and its known-red note) and the wall touch on the ESC's build (1.6a's review).
- **Read in place:** Bluejay v0.21.0 and v0.20.0 (`bird-sanctuary/bluejay`: `src/Bluejay.asm`, `src/Modules/Timing.asm`, `Power.asm`), its release notes and pull requests 156, 165 and 166, and BLHeli_S 16.7's `BLHeli_S.asm`. Line numbers are those files'.
- **Labels:** *pilot*, *measured*, *published*, *derived* (worked here), *assumed*.
- **Since 1.9h-2 every break here is judged on the section's own axes** (`w27-pitch.md` §4, `ContactSpec.SectionAxes`). Its §2 and §3 state the numbers of a section without pitch on model 126's blade; `w27_strikes.py` prints today's.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| R | How far a load reaches along the blade | **missing law** | `Breaks` takes every push as steady to the root. A load of τ seconds bends a section over the arm min(x, ℓ), ℓ = √(2aτ/π) widened by the taper. At 10 µs ℓ is 7 mm, at 1 ms it is the whole blade. |
| φ | The plastic's strength at a strike's rate | **missing law** | Glass-filled nylon is 11 % stronger a decade of strain rate. A 1 ms strike meets 1.58 times the sheet's 205 MPa, a 10 µs one 1.80 times. |
| St | A 3.5 mm stone (every field soil, 1 %) | **far too strong on the line** | 0.06 g for 2–12 µs. The line breaks the blade at 17–40 mm from the hub. By hand it nicks the edge 0.02–0.2 mm up to the hover's speed, and chips the pointed apex (1.4 mm) past 72 m/s (corrected in §2.1). |
| St | An 11 mm stone (the track, the yard, crater spoil) | **far too strong on the line, and in the wrong place** | 1.85 g, heavier than the blade it can move, so its speed alone decides (§2.1): it breaks a blade of mean strength where it hits past 78–89 m/s over most of its outer span (69–114 in the station near the tip, by where in it the stone lands), as at the hover's speed from the tip to about 100 mm, and nicks a slower one by a tenth of a millimetre. The line breaks both, and puts every stone at one radius. |
| G | A grind on real ground | **follows** | Field soils: nicks and wear, and the motor's heat ends it (2–85 s by the feed, w27-grinding §5.2; as flown the gap's dirt ends it first, in 0.64–1.34 s, until unit 1.11a: w27-dirt.md). The track, the yard and crater spoil: the first stones trim a blade still at the hover's speed by a few stations; at grinding speed they mostly nick it, 9 % of the immersed chord in 10 s on the track (§2.4). Rubble: the first pass. |
| S | A wall met nearly edge-on | **too weak** (design S holds, with one more branch) | On three blades the line still leaves the tips at 122.7–125.6 mm against faces at 15–120 mm. A blade bends over a face only within its flap: 1.4 mm of bite at sin β 0.07. Past that the face's push along the span folds it and it snaps 10–16 mm inside the face, for 1.1–5.4 J with the rub until then; a bite up to about 2 mm it rides over whole (as built, §3.3). |
| S | The crush's friction | **too strong** | The line charges the face's final force over the tip's whole arc: 11.6 J for a 3 mm bite at 4,516 rpm, where the section under crush pays 4.9 J. With the bend's slide this is what asked 35.1 J of a rotor holding 6.9 J. |
| B | A root break on three blades | **correct as is** | Thrust 0.75–0.76, pull 219–392 N (the hand: 244 N at 7,768 rpm), upset 0.7–1.4°, all 24 flights held. That is the true answer for a drone with this headroom. |
| P48 | "Too forgiving" | **three causes, none of them the break's thrust** | The wall that chips instead of cutting (S); the blade judged only in bending (C); the stones and the jam that hide a real grind (St, E). After the units a 3 mm graze takes each blade to 111 mm, and four passes at 10 m/s leave 1 % of the thrust. |
| E | A stopped rotor and the firmware | **too strong on the line** | The firmware loses a rotor only when a zero cross is later than Comm_Period4x_H × 0.512 ms. A rotor stopped at 4,516 rpm and free at once is caught from every position; from the hover's speed it is lost from 70 %. The sim always loses it. |
| E | The limit while stopped | **missing** | The limit by speed is read from the register, which a stopped rotor does not update. So a jam draws the commanded stall current (108–240 A) for 1.5–4.6 ms, not the start's 5 A. |
| F | Bluejay before 0.21 | **settled from the source** | Only 0.20.0 ran a stuck start unlimited, two commutations in three. BLHeli_S 16.7 held it to 25–41 of 255. The pilot's words do not need 0.20: D-183 stands, with one amendment proposed (§6). |
| W | The window between rest and the first pass | **missing law** | A blade turning above the rest speed meets soil only when it crosses the face's azimuth: up to 0.3 s at 7 rad/s. A blade standing inside the face's region must be met in that step. |
| C | A stopped blade driven end-on | **missing law** | The blade is judged in bending only. As a column it carries 31 N (61 N without its apex). In dry soil the tip spears 22–72 mm and the blade survives; on asphalt it loses its apex and folds, and breaks at 111–123 mm if driven on. |

**In short.** One principle covers every strike: a load bends the blade only as far as bending travels in the time it acts, against the strength the plastic has at that rate. A stone is a nick, and a track's gravel breaks only a fast blade. A branch or a wall still break blades, and a wall now cuts them back to its face instead of chipping them. The rotor that a real strike stops is tried by its ESC against a timeout the source gives; the sim flies that rule from the rotor's own angle.

**Corrected 2026-12-25 (`docs/reviews/w27-dirt.md`).** Where this note says the motor's heat ends a grind on a field soil (the verdict G, §2.4, §2.5, §6), it does not count the gap. As flown on the line (model 128) the gap's dirt packs after 69 g of carved crust, 0.64–1.34 s into a grind at 0.1 m/s, and stops the rotor cold before any heat. Heat ends the grind once unit 1.11a replaces the dirt law. The heat's times quoted here are the two-blade sheet's: on three blades `w27_grinding.py` prints 66–73 s for 77–85 s, 13.5–14.9 s for 16–17 s and 1.9–2.0 s for 2.0–2.2 s.

**Corrected 2026-12-26, as 1.9b was built (§2).** This note first let a stone push at its full crush force until it had the blade's speed, as if the blade did not give, and so had an 11 mm stone cut a grinding blade wherever it hit and spend the track's props in 0.6 s. A blade gives: a stone bends it no harder than its speed imposes. The verdicts St and G, §2.1, §2.4 and §2.5 are restated by that.

## 1. The principle: how far a load reaches in the time it acts

### 1.1 The blade (*published* and *derived*)

- **The plastic.** The prop is HQProp's MacroQuad 10 × 5 × 3, 23.3 g. Its maker's page names it "Black-Glass Fiber Reinforced Nylon" (*published*, hqprop.com; the page's own address and part code say "carbon reinforced nylon" and "CRN", so the maker is not consistent). No glass share or base polymer is published. `drone.json` flies PA66-GF30's conditioned values (BASF Ultramid A3WG6: E 6.5 GPa, σ_f 205 MPa, 1,366 kg/m³), *assumed* for this blade since model 26.
- **Waves.** The bar wave √(E/ρ) is 2,181 m/s. The shear wave √(G/ρ) is 1,328 m/s at ν 0.35 (*assumed* inside the makers' 0.35–0.40).
- **Bending diffusivity** a = √(EI/ρA), per station. Edgewise 2.2–14.6 m²/s (6.9 at 0.90 R), flatwise 0.3–3.5 m²/s (1.0 at 0.90 R).
- **First modes at rest** (Rayleigh on the tip-load shape): flatwise 276 Hz, edgewise 1,086 Hz. `ContactSpec.FlapFrequency` flies 150 Hz (*assumed* at model 26; the sheet's own sections give 276: a suggestion, §11).

### 1.2 The reach (*derived*)

A force P·δ(t) on the free end of a uniform beam raises the moment M(x, t) = P·√(2a/(πt))·sin(x²/4at). A force F held for τ therefore bends a section x away over the arm

**ℓ(τ) = √(2aτ/π), and M(x) = F·min(x, ℓ).**

Two corrections make it this blade's:

- **The taper.** A bending wave running into a stiffer section carries a larger moment, as Z = EI^⅜·(ρA)^⅛ (energy flux). So at station k, ℓ_k = ℓ_s·Z_k/Z_s, s the struck station.
- **The section's own time.** A load shorter than the shear wave's crossing of the section (its chord edgewise, its thickness flatwise, over c_s: 2.6–17 µs edgewise) is not yet a beam's load. Its impulse is spread over that time: ℓ = √(2a/π)·τ/√(c/c_s).

| τ | ℓ edgewise at 0.90 R | ℓ flatwise at 0.90 R | Rate φ |
|---|---|---|---|
| 5 µs | 3.7 mm | 1.8 mm | 1.83 |
| 30 µs | 11.5 mm | 4.4 mm | 1.75 |
| 100 µs | 21.0 mm | 8.0 mm | 1.69 |
| 1 ms | 66.3 mm | 25.4 mm | 1.58 |
| 10 ms | the whole blade | 80.3 mm | 1.47 |

**Checked against a beam flown by hand** (40 lumped masses on the sheet's sections, clamped root, 100 N at 0.90 R, explicit differences):

- 30 µs edgewise: the beam's peak moments are 0.64–1.08 of the law's at seven stations.
- 100 µs: 0.89–1.50 edgewise (the 1.50 at the clamped root, where the wave reflects), 0.47–1.00 flatwise.
- 300 µs and longer: the law has reached the steady arm. The beam then overshoots it by up to 2.06–2.26 times, the classical doubling under a suddenly applied load. **That overshoot is not in the law** (§11).

### 1.3 The strength at the strike's rate (*published* for PA6-GF30, *assumed* for this blade)

- Injection-moulded PA6-GF30, conditioned, in tension: 131.1, 144.8, 157.1 and 174.3 MPa at 2.1·10⁻⁴ to 0.21 /s (Pascu and Stefanoaea 2025, read). That is 11 % of the slow strength a decade.
- Long-glass PA6-GF30: +74 to +97 % at 150 /s over 10⁻⁴ /s (Khapra et al. 2024, read).
- PA66-GF30's own high-rate papers (Zhang et al. 2026; Gómez-del Río and Ruiz 2024; Mouhmid et al. 2006) could not be read past their abstracts.

**The law:** φ(τ) = 1 + 0.11·log₁₀(ε̇/ε̇₀), held to 1–2. ε̇ = (σ_f/E)/τ, the elastic line's strain at the break (3.15 %) over the load's time; ε̇₀ = 1.67·10⁻⁴ /s, ISO 178's rate, at which the sheet's 205 MPa was measured. A held load has φ 1. φ multiplies the blade's flexural strengths, edgewise and flatwise, and its crush strength. A break's fracture energy G_c keeps the sheet's value: no rate was read for it, and the hand's breaks pay it so.

### 1.4 The regimes, and where the sim's strike kinds sit

| Regime | Boundary | Where the moment peaks, what fails |
|---|---|---|
| **Local** | τ under the section's shear time, 3–17 µs | at the contact: a nick crushed into the edge, a chip of a thin tip |
| **Partial** | up to τ = πL²/2a: 1.1 ms edgewise, 5.8 ms flatwise, from 0.90 R | about ℓ inboard of the load: a break near the strike, not at the root |
| **Steady** | longer | the first station inward whose steady moment passes its strength; for a tip load that is near the root |

| Strike kind (at the hover's 7,768 rpm, met at 0.90 R) | τ | ℓ | On the line | Verdict |
|---|---|---|---|---|
| a 3.5 mm stone (its push on a rigid blade, §2.1) | 4.9 µs | 3.6 mm | steady: 62 N·m at the root | **wrong** (local) |
| an 11 mm stone (the same) | 52 µs | 15 mm | steady: 196 N·m at the root | **wrong arm**, and too strong: the blade gives (§2.1) |
| a crown twig, 7.5 mm; a stalk, 4 mm | 81 µs; 43 µs | 19; 14 mm | steady | **wrong arm**: fewer breaks far inboard |
| a rod, wire, branch or pole inside the rim | 117 µs (the chord's crossing) | 23 mm | steady | **wrong arm** |
| a wall or slab past the tip | 0.4–1.8 ms | 42 mm to all | steady | right arm; **the rate and the fold missing** (§3) |
| soil carved, 20 mm deep | 1.4 ms | 78 mm | steady | right |
| the slap over a pitched face | 1.56 ms, a quarter of the tip's flap period | the root from any tip, by the taper | its own modal force, steady | right arm; **the rate missing** |
| a blade at rest; a held blade's plough | held | all | steady | right in bending; **no column** (§8) |

## 2. The stones

`surfaces.json` (*assumed* inside FAO 2006's classes): 1 % of 3.5 mm in every field soil; 3.5 % of 11 mm on the dirt track and in yard litter; 10 % of 11 mm in crater spoil; 60 % of 35 mm in rubble.

### 2.1 One stone (*derived*)

**Its push on a blade that does not give.** The stone is free: the soil's cohesion holds 0.06 g with millinewtons. The leading edge crushes into it at F = σ_c·φ·t·w until the stone has the blade's speed, τ = m_s·u/F. A slow blade's stone bounces on the edge's stiffness instead, F = u·√(k·m_s) for π·√(m_s/k). The blade gives it m_s·u in the crush and 2·m_s·u in the bounce, and that impulse's work at its own speed. (As built, the crush is rated at the static crush's time, the section's shear crossing at the least, and the flexural strength at τ itself: at most 10 % apart.)

**A blade gives.** An 11 mm stone weighs 1.85 g, and the blade it can move in those microseconds a few tenths of a gram: the section is thrown back long before the stone has its speed. The full force over all of τ, which this section first had, bends the blade near a grinding hit 2.8 to 4.5 times as hard as a beam flown by hand does (below), and 5.2 times at the tip itself (126.6 mm). The review of 1.9a met the result far inboard: 9 of 176 breaks 22–56 mm in from the hit, one of them by a bounce at 21.6 m/s that brings 0.43 J. Its cause: near the hit the arm itself limits the moment; past the reach nothing in the law makes it fall, and from there inward the wave's moment and the section's strength keep nearly one ratio. So a stone held near its hit at 0.9-odd of the strength passes 1 anywhere further in, up to the root.

**Its speed holds it, with no new constant:** M ≤ **u·√(EI·ρA)** at the section it strikes, carried inboard by the taper's Z_k/Z_s as the reach is.

- *Derived:* drive one point of a long uniform beam at u from t = 0. Euler-Bernoulli's transform gives w̄″(0) = −(s/a)·u/s², so the moment there is EI·u/a = u·√(EI·ρA), at once and for good. No striker imposes more than its speed, however heavy; one that slows, or that hits near the free end, bends the blade less.
- *Published:* the critical velocity of a beam struck across (Duwez, Clark and Bohnenblust 1950, recalled, not read here). `w27-root.md` §2.1 checks the form and the constant against a second beam.
- The limit and the strength both grow as t·c², so every section meets its mean strength at one speed, **69.2 m/s**.
- **A trait of the law as built:** the struck station is judged on the force's short arm, F·(r − x), so the limit first acts one station inboard, where the blade is stronger. The least speed that breaks a blade therefore depends on where in its station the stone lands.

The stone's energy was considered as a second bound and is not one: ½·m_s·u² bounds the whole blade's bending, not a section's moment, and the root reaches its strength for 2.2–4.1 J of it.
Summed along the reach's own bending it stopped root breaks that a beam makes (`w27-root.md` §2.4).

**The nick ends as soon as the edge gives.** The same beam under a point force moves at v = F·√t/(ρA·√(2πa)) (*derived*), so the crush lasts until F·(t/m_s + √t/(ρA·√(2πa))) = u and is F·t·(t/2m_s + √t/(3·ρA·√(2πa))) deep. A rigid blade's would be ½·m_s·u²/F.

| Met 1 mm outboard of a station's middle, mean strength | u | The line (132) | The reach alone (133) | As built | Its nick | A rigid blade's |
|---|---|---|---|---|---|---|
| 3.5 mm, 5,315 rpm, 0.989 R | 70 m/s | breaks at 125.6 mm | chips at 125.6 mm | holds, 0.98 | 0.030 mm | 0.440 mm |
| 0.966 R | 69 m/s | **breaks at 17.0 mm** | holds, 0.77 | holds, 0.61 | 0.080 mm | 0.215 mm |
| 0.921 R | 66 m/s | **breaks at 34.1 mm** | holds, 0.41 | holds, 0.41 | 0.079 mm | 0.126 mm |
| 0.876 R | 63 m/s | **breaks at 39.8 mm** | holds, 0.22 | holds, 0.22 | 0.067 mm | 0.093 mm |
| 3.5 mm, 7,768 rpm, 0.989 R | 103 m/s | breaks at 125.6 mm | chips at 125.6 mm | chips at 125.6 mm | 0.091 mm | 0.949 mm |
| 11 mm, 5,315 rpm, 0.944 R | 67 m/s | breaks at 117.0 mm | breaks at 117.0 mm | holds, 0.83 | 0.050 mm | 1.596 mm |
| 0.921 R | 66 m/s | breaks at 114.1 mm | breaks at 114.1 mm | holds, 0.83 | 0.064 mm | 1.326 mm |
| 0.876 R | 63 m/s | breaks at 108.4 mm | breaks at 108.4 mm | holds, 0.80 | 0.086 mm | 0.968 mm |
| 11 mm, 7,768 rpm, 0.944 R | 98 m/s | breaks at 117.0 mm | breaks at 117.0 mm | breaks at 117.0 mm, 1.23 | | |
| 0.921 R | 96 m/s | breaks at 114.1 mm | breaks at 114.1 mm | breaks at 114.1 mm, 1.23 | | |
| 0.876 R | 91 m/s | breaks at 108.4 mm | breaks at 108.4 mm | breaks at 108.4 mm, 1.08 | | |
| 0.606 R | 63 m/s | breaks at 68.4 mm | breaks at 68.4 mm | holds, 0.81 | 0.180 mm | 0.543 mm |

- **A 3.5 mm stone never breaks a whole blade inboard of its apex** (a nicked one can go at its nick: once, at 126 m/s, in a slide on the range). It takes the last 1.4 mm (0.002 g) past 72 m/s, 5,432 rpm at the tip, and 63.5 m/s on the weakest blade.
- **An 11 mm stone breaks a fast blade where it hits and nicks a slow one.** The table's hits are 1 mm outboard of a station's middle, near each station's weakest place. There the least speed is 69.0 m/s at 124 mm (5,326 rpm) and 78–80 m/s from 118 mm inboard (6,393 rpm there, 7,433 rpm at 101 mm); on the weakest blade, 0.88 of the mean, 60.5 and 68.5–70 m/s. At an exact 5,315 rpm the last two stations sit on the threshold there (1.05 and 1.00).
  - Across a whole station, on a mean blade: 69.0–113.5 m/s at 122.7 mm, 79.0–88.5 at 117.0 mm, 78.0–83.0 at 111.3 mm, 78.5–82.5 at 99.9 mm.
  - Over every place a disc 20 mm deep can meet one, it breaks a mean blade in 13.4 % of hits at 5,315 rpm and 84 % at 7,768 (none and 73 % one σ stronger).
- **"Where it hits" holds to the hover's speed:** over every hit from 14.6 to 126.6 mm and every strength the farthest break is 9.6 mm inboard (63.5 mm by the reach alone). Past it the taper carries a mid-span hit's moment to the root's narrower stations, and one on the weakest blade can break there (75.6 mm out at 9,500 rpm, 61.5 mm in).
- A cut blade is slower at its new tip, so a rotor's first stones trim it until it holds.

**Checked against a beam flown by hand** (`python tools/flightbench/handcalc/w27_stone_beam.py`: a Timoshenko blade on the sheet's sections, its root in the rest of the rotor's inertia, the stone a free mass on the crushing edge; nothing of the law's in it). Shares of the edgewise strength for an 11 mm stone:

| Hit at | 5,315 rpm: as built | the beam near the hit | at the root | 7,768 rpm: as built | the beam near the hit | at the root |
|---|---|---|---|---|---|---|
| 126.6 mm | 1.05 | 0.81 | 1.10 | 1.55 | 1.18 | 1.63 |
| 120.9 mm | 0.83 | 0.67 | 1.02 | 1.23 | 0.99 | 1.49 |
| 118.0 mm | 0.83 | 0.62 | 1.00 | 1.23 | 0.91 | 1.46 |
| 112.3 mm | 0.80 | 0.60 | 0.92 | 1.08 | 0.98 | 1.34 |
| 100.9 mm | 0.75 | 0.73 | 0.79 | 1.05 | 0.91 | 1.08 |
| 78.0 mm | 0.56 | 0.37 | 0.58 | 0.81 | 0.53 | 0.83 |

- Near these hits the law is the beam's upper envelope, 1.0 to 1.6 times it. It is not one across a whole station: in the inner half of the one at 122.7 mm, at the hover's speed, it reads 0.87–0.93 where the beam has 0.99–1.09 (*measured* in 1.9b's review). Its nicks are the beam's within 0.2 mm (0.06 for 0.09 mm at 118 mm and 5,315 rpm, 0.19 for 0.26 at the hover's speed).
- A finer mesh, a clamped root and half the crush force move the beam's shares near the hit by at most 0.11 and at the root by at most 0.14.
- **Not built: the root.** For hits from 101 mm out the beam's most loaded place is the root, 0.8–1.1 of the strength at 5,315 rpm and 1.1–1.6 at 7,768, some 0.2–0.4 ms after the hit, when the whole blade swings against the hub. The law leaves that out, so it may break a fast blade where it was hit where a real one snaps at the root: 1.9g's, designed in `w27-root.md`.

### 2.2 Where a stone sits

The line puts every stone at the carve's centroid. Stones sit anywhere in the soil. **The stone's radius is drawn** from the same stream as its meeting, by the swept segment's area inside each radius (`Segment`, solved by 24 halvings). This is a second draw of `soil.stones` on a pass that meets one.

### 2.3 A nick's wear, and a station nicked through

`Notch` lowers the stations' chord shares. A station whose share reaches 0 still carried the blade beyond it, and `Breaks` skips it. **A station nicked or worn through severs the blade at its inner edge** (a `Trim`, logged as a crush). Before that a nicked station usually breaks: its strength falls as its share squared, while a stone beside it is met by the whole chord.

### 2.4 A grind on each soil, in seconds (*derived*)

A rotor milling 20 mm deep. The stones met a second are the stone fraction times the soil the sink brings in, grown by a stone's size, over a stone's volume.

| Soil | Stones | Met a second at 0.1 m/s | At 5,315 rpm a stone | The blades | What ends the grind |
|---|---|---|---|---|---|
| dry crust, sod, weeds, tilled, burnt field, both belts | 1 % of 3.5 mm | 42 (14 a blade; the first at 24 ms) | nicks 0.07 mm; the apex goes on 5.4 % of hits on the weakest blades, none on the mean (at the hover's speed 5.4 % on every blade) | 21 % of the immersed chord nicked away in 10 s, half in 24 s; 8 s at 0.3 m/s | **the motor**, unless the feed is held: a coil shorts at 77–85 s at 0.1 m/s, 16–17 s at 0.3 m/s, 2.0–2.2 s under full command (w27-grinding §5.2) |
| dirt track, yard litter | 3.5 % of 11 mm | 9.9 (the first at 101 ms) | nicks 0.05 mm; breaks a blade of up to mean strength on 13.4 % of hits, near the tip and on the threshold; at the hover's speed on 84 % | trimmed by a few stations while fast, then 9 % of the immersed chord nicked away in 10 s, half in 53 s; 18 s at 0.3 m/s | **the motor**, as above |
| crater spoil | 10 % of 11 mm | 28 | the same | the same, three times as often: 27 % in 10 s | the motor |
| rubble | 60 % of 35 mm | | a hard face | the first pass | the blades |

**What ten seconds on the track leave:** each blade meets some 33 stones. The first few, met while the rotor still turns near the hover's speed, take 1 to 10 mm off the tips; the rest mostly nick what is left, by a twentieth of a millimetre each. The props come out short, notched and turning. This note first had them gone in 0.6 s.

A feed of 0.1 m/s cannot last 10 s: that is a metre of sink. A grind's real feed comes in bursts of centimetres, so on every soil but rubble the props come out nicked and a little short, and the motor's heat or the ESC's stop decides (with unit 1.11a; on the line the gap's dirt decides first: the correction above). This is the pilot's "they get damaged … or they break", by the ground.

### 2.5 A landing in grass, a tipped landing, the upturned drone

- **A landing in grass.** The discs stay above the soil; the stems are the stems' law. No stone is met.
- **A tipped landing with the rotors turning** (the idle's 1,094 rpm, tip speed 14.5 m/s). At a fifth of the speed that breaks a blade an 11 mm stone nicks it by microns or bounces, and a 3.5 mm one leaves nothing to see. Only a rotor still near the hover's speed loses a tip.
- **Braked or stopped rotors** meet no stone: a stone is met by a turning blade's pass. Their case is §8.
- **The upturned drone with the throttle held** is no grind of §2.4's on flat ground: it drops its discs in at once, and a rotor mills some 10 ms before the soil has all it holds (§10, 1.9b as built). The stones leave its blades 114–127 mm long.

## 3. The wall, on three blades

### 3.1 The line (model 126, *measured*)

`fb --strike-one wall 10 1`: both front rotors meet the masonry at 7,300 rpm with the face 119.9, 91.7, 64.3, 38.6 and 15.4 mm from the hub on five passes in 13 ms. The tips end at 125.6, 125.6, 125.6, 122.7 and 122.7 mm. Each pass takes 0.014–0.057 J. The bells land at 13 ms and the flight ends there. S1 stands on three blades.

### 3.2 The elastic flap's limit (*derived*)

The tip force that breaks the first station flatwise is 31.9 N (22.3 N at the proportional limit). Against k_f = K_β/R² (1,434–1,830 N/m from 4,516 to 11,912 rpm) the tip can flap 12–16 mm elastically and 17–22 mm before it breaks. To clear a face p past its tip it must flap p/sin β:

| sin β | 0.05 | 0.07 | 0.20 | 0.50 | 1.00 |
|---|---|---|---|---|---|
| the deepest bite it can bend over, at 7,768 rpm | 1.0 mm | 1.4 mm | 4.1 mm | 10.2 mm | 20.4 mm |

**The rule:** the bend branch holds while k_f·p/sin β is under the tip force that breaks a station flatwise, and p/sin β is under the blade's length past its root. Otherwise the face stops the blade. The force is the table's, at the sheet's strength. (Corrected as built: the text asked for the rate's strength, which would let the blade over 1.56 times the table's bites, and for the overhang past the face, r_tip − r_m, which no bite under sin β 0.7 clears. The blade's length is what stops a cut blade's stub, whose short arm would hold any swing.)

### 3.3 What the face does to a blade it stops (*derived*; the fold's threshold *assumed*)

The face pushes the blade along its span with up to its section's crush force, σ_c·φ·A(r_m): 0.8 kN at 3 mm, 1.4 kN at 7 mm, 5.3 kN at 35 mm. Three things can happen, in this order:

1. **The fold.** A blade is a slender column: its Euler load is 31 N (§8). A push far over that buckles it flatwise within the pass. Under an axial force P a lateral bow grows as e^(st), s = P/(2·√(EI·ρA)), at the half-wave π·√(2EI/P) (pulse buckling; Lindberg and Florence 1987, *published*). The force rises from nothing as the tip enters, so the exponent over the pass is G = P·τ/(4·√(EI·ρA)), P less the blade's own centrifugal tension past the face. **Past G = 4 the blade folds** (*assumed*: 55 times the first bow; `ContactSpec.FoldGrowth`), at the share √(4/G) of the pass, with the force it had reached by then. Every wall pass here has G of 15–26.
2. **The break.** The face's force at that moment, along its normal and μ against the slide, goes through `Breaks` with the reach and the rate. If a station fails, the blade breaks there. This is today's rule.
3. **Else** a folded blade snaps half a wave inside the face, r_m − π·√(2EI/P), for the fracture's work G_c·A. A blade that did not fold (G under 4) is crushed back to the face as today, **its friction paid on the section under crush**: μ·σ_c·φ·Σ A_k·r_k·Δφ_k over the stations, not the face's final force over the tip's whole arc.

**The ride** (*derived*, added as built). Two bites are too shallow for any of the three:

- A blade takes the first tenths of a millimetre in its own length: a push F shortens it by F·Σ dx/EA, so a bite b raises no more than b/Σ dx/EA. A blade cut at 115.6 mm gives 0.3 mm under 710 N where its section would crush at 1.2 kN.
- A push that folds a blade does work along the bite. Folded, the blade holds no more than the force it had reached at the share e, so the whole of it is F·b·(1 − (1 − e)³)/3. Where that is under the fracture's G_c·A the blade bows and springs back: a whole tip up to about 2 mm in.

Such a blade slides by on its end, pushed in and let out again over the whole arc: it stays whole, for 0.8–5 J of rub. Without this a touch at 0.08 m/s, 0.2–0.5 mm a pass, folded 7 mm off each tip and then snapped two blades at the root, and the pilot's drone went down from every graze.

**The rub until it lets go** (*derived*, added as built). A face can only push along a blade that rubs on it, and that friction is the rotor's to pay. A force that rises to F over the pass and lets go at its share e has pushed for ½·F·τ·e² (e is √(4/G) for a fold; a section that fails under m times its strength failed that much sooner, e/m). The rub is μ times that push over the slide ω·r_m, at most the bending energy that winds the blade up to its strength: ½·f²·Σ x²·dx/EI, f the drag that breaks its first station (1.4–6 J). That cap is *assumed*: it takes the blade's end as held by the face while the hub winds the blade up, where one that slips could rub off more. So a fold and a break take the fracture's work and the rub, 1.1–5.4 J a pass, and not the fracture's 0.05–0.84 J alone.

**What the drone gets** (*derived*, added as built). The pass gives the drone what it took from the rotor, ΔL:

- the drag ΔL/r_c along the blade's motion, its mean over the arc; r_c is where the face's force is: r_m for a blade it stops, never inside the blade's root, and the tip for one that slides over it;
- the push above along the face's normal, whose friction at r_c is never more than ΔL;
- no moment about the rotor's axis, which its bearing cannot pass. A blade broken at its root is lost and meets nothing.

The line (to model 135) took the meeting's own radius for r_c: 0.09 mm from the axis, 0.67 J gave the drone 101.87 N·s. And it pushed for the whole crush force over the pass whatever the pass cost the rotor: up to 11 N·s where the blade broke for 0.8 J.

**Checked against a blade flown into the wall by hand** (`w27_strikes.py --beam`: 40 lumped masses in three dimensions, each section on its pitch, the hub as free as the rotor, friction 0.55):

| rpm | Face, from the tip | Flown: tip, push, the hub's speed left | The law |
|---|---|---|---|
| 4,516 | 126.7 from 127.0 mm | whole, 0.018 N·s, 99 % | whole, 0.024 N·s, 96 % |
| 4,516 | 126.0 | whole, 0.043 N·s, 90 % | whole, 0.034 N·s, 94 % |
| 7,768 | 126.0 | whole, 0.027 N·s, 99 % | whole, 0.024 N·s, 97 % |
| 4,516 | 125.5 | 121.3 mm, 0.061 N·s, 85 % | whole, 0.039 N·s, 93 % |
| 7,768 | 125.5 | whole, 0.035 N·s, 97 % | whole, 0.028 N·s, 97 % |
| 4,516 | 125.0 | 121.3 mm, 0.045 N·s, 84 % | whole, 0.042 N·s, 92 % |
| 7,768 | 125.0 | 121.3 mm, 0.035 N·s, 96 % | whole, 0.030 N·s, 97 % |
| 4,516 | 115.3 from 115.6 mm | whole, 0.065 N·s, 97 % | whole, 0.108 N·s, 80 % |
| 7,768 | 115.3 from 115.6 mm | whole, 0.045 N·s, 101 % | whole, 0.063 N·s, 94 % |
| 4,516 | 114.6 from 115.6 mm | whole, 0.186 N·s, 68 % | 22.7 mm, 0.119 N·s, 71 % |
| 4,516 | 124.0 from 127.0 mm | 121.3 mm, 0.037 N·s, 90 % | 111.3 mm, 0.027 N·s, 94 % |
| 4,516 | 119.0 | 115.6 mm, 0.075 N·s, 89 % | 99.9 mm, 0.065 N·s, 86 % |
| 4,516 | 114.0 | 112.7 mm, 0.090 N·s, 77 % | 91.3 mm, 0.131 N·s, 72 % |
| 7,768 | 124.0 | 121.3 mm, 0.026 N·s, 95 % | 111.3 mm, 0.027 N·s, 97 % |
| 7,768 | 107.0 | 14.1 mm, 0.132 N·s, 93 % | 19.8 mm, 0.089 N·s, 90 % |
| 7,300 | 119.9 | 112.7 mm, 0.075 N·s, 86 % | 105.6 mm, 0.065 N·s, 92 % |
| 7,300 | 91.7 | 14.1 mm, 0.158 N·s, 94 % | 34.1 mm, 0.089 N·s, 90 % |
| 7,300 | 64.3 | 14.1 mm, 0.092 N·s, 102 % | 31.3 mm, 0.089 N·s, 93 % |
| 7,300 | 38.6 from 105.6 mm | 14.1 mm, 0.158 N·s, 101 % | 17.0 mm, 0.089 N·s, 95 % |

- **The threshold stays 4.** With it the law's push is the flown blade's within a factor of 1.8 at every face, and the bites that leave a blade whole, cut and a stub are the same but for two: the ride, below, and a 1 mm bite on a cut blade, which the flown one holds at 0.78 of its root's strength and the law breaks at 1.0.
- **The law rides about 1 mm further.** The flown blade stays whole to 1.0 mm of bite at 4,516 rpm and 1.5 mm at 7,768 rpm, and from there loses its tip to 121.3 mm. The law rides whole past 2 mm, and then cuts to 111–117 mm. (The impulse that folds a blade is 2·G·√(EI·ρA), so the push is in proportion to the threshold.)
- **The law cuts a graze 7–21 mm deeper than the flown blade,** which breaks station by station from its thin tip and stops as soon as it clears the face.
- **The flown blade breaks at its root** (14.1 mm) from every face inside 107 mm, where the law's reach stops 3–20 mm short of it. `Breaks` judges the drag against the edgewise strength without the section's pitch, and the root is loaded past the reach by the wave the clamp turns back: `docs/reviews/w27-root.md` has both, and they are later units'.
- **The blade lets go in 100–600 µs,** by its thin tip first.

### 3.4 The passes by hand

**10 m/s into masonry at 7,300 rpm** (the rotor holds 23.4 J; the faces are the line's):

| Pass | Face | τ | Outcome | Tip after | Work | Push | The line's tip | Elements' thrust left |
|---|---|---|---|---|---|---|---|---|
| 1 | 119.9 mm | 0.44 ms | fold | 105.6 mm | 3.53 J | 0.065 N·s | 125.6 mm | 0.90 |
| 2 | 91.7 mm | 1.00 ms | break | 34.1 mm | 4.26 J | 0.089 N·s | 125.6 mm | 0.58 |
| 3 | 64.3 mm | 1.36 ms | break | 31.3 mm | 3.24 J | 0.089 N·s | 125.6 mm | 0.25 |
| 4 | 38.6 mm | 1.57 ms | break | 17.0 mm | 2.27 J | 0.089 N·s | 122.7 mm | 0.01 |

A crush alone would ask 25, 253 and 585 J of those passes: it never happens. The front rotors are stubs 11 ms after the first touch, before the bells land.

**A graze, the rim p into masonry, one blade's pass:**

| rpm | p | The rotor holds | Outcome | Tip after | Work | Push | Speed after | The line's friction alone |
|---|---|---|---|---|---|---|---|---|
| 4,516 | 3 mm | 8.9 J | fold | 111.3 mm | 1.07 J | 0.027 N·s | 94 % | 11.6 J |
| 4,516 | 5 mm | | fold | 108.4 mm | 1.09 J | 0.027 N·s | 94 % | 14.9 J |
| 4,516 | 8 mm | | fold | 99.9 mm | 2.31 J | 0.065 N·s | 86 % | 33.2 J |
| 4,516 | 13 mm | | fold | 91.3 mm | 4.27 J | 0.131 N·s | 72 % | 66.7 J |
| 7,768 | 3 mm | 26.5 J | fold | 111.3 mm | 1.70 J | 0.027 N·s | 97 % | 11.8 J |
| 7,768 | 20 mm | | break | 19.8 mm | 5.09 J | 0.089 N·s | 90 % | 120.4 J |

(The works and speeds here and above are the build's; the design left the rub out and read 0.05–0.84 J and 97 % or more.)

- **A graze no longer stops the rotor.** The 35.1 J asked of a rotor holding 6.9 J was the bend branch's slide at k_f·p/sin β and the crush's friction. Neither survives the flap's limit and the fold.
- **A 3 mm graze costs each blade 16 mm.** Three blades cut to 111 mm are balanced and keep about 0.83 of the rotor's thrust (elements, c·r²: 0.88 at 114 mm, 0.66 at 102 mm).
- **Whether the fold is right at 3 mm rests on its one assumed number.** At a threshold of 8 e-folds instead of 4 the same graze folds later in the pass, under more force and on a shorter wave, and leaves the tip at 114 mm rather than 111.

### 3.5 After a strike: thrust, unbalance, bearings

| What is left | Mass off | Elements' thrust | Pull at 5,280 / 7,768 / 8,700 / 11,912 rpm |
|---|---|---|---|
| one tip chip, 7 mm | 0.02 g | 0.98 | 1 / 2 / 2 / 4 N |
| one blade cut to 94 mm | 0.71 g at 105 mm | 0.84 | 23 / 49 / 61 / 115 N |
| one blade lost at its root | 6.79 g at 54 mm | 0.67 (the sim's rotor: 0.75–0.76) | 113 / 244 / 306 / 573 N |
| three blades cut to 111 mm (a graze) | 3 × 0.16 g, balanced | 0.83 | none |
| three stubs (a wall at speed) | balanced | 0.01–0.25 | none |

The upper bearing carries 2.33 times the pull: 570–914 N at the hover's speeds against C0r 276 N, which unit 1.7 flies (dents of 1.2–1.7 µm, *measured* here).

## 4. P48: is a blade break too forgiving?

**What the sim does with a root break now** (`fb --blade-break 1`, model 126, *measured*, 24 flights): the rotor keeps 0.746–0.761 of its thrust and 0.645–0.659 of its torque; it speeds from 7,470 to 8,700 rpm at a command of 0.50–0.51; the drone tilts 0.7–1.4°, drops 0.13–0.16 m, yaws at up to 124 °/s and holds. The camera's 50–200 Hz band goes from 0.39 to 99–105 m/s². The arm carries 0.39–0.52 of its strength.

**By hand that is right.** Two blades of three make 0.67 of the thrust by elements and 0.77 by the published count rule (T as B^0.65); the sim's inflow gives 0.75. The corner then needs 1.15 times its speed, which a drone that hovers at 46 % has. A real drone of this class holds a lost blade while the throttle stays in a band:

- **A punch.** At 11,912 rpm the pull is 573 N, 1.9 times the hover's after the break. The arm's 0.52 becomes about 1.0: at its strength (*derived*, not flown here).
- **A chop.** The 1/rev crosses the arm's 88 Hz twist mode at 5,280 rpm with 113 N. On two blades that broke the arm in 12 of 12 flights (w27-prop-damage B2); three blades pull 13 % more there.

**So the break's thrust is not what feels forgiving. These are:**

1. **A wall chips where it should cut** (S): now 1.4–2.9 mm a pass; after 1.9c a 3 mm graze takes 16 mm of each blade and a deeper strike leaves stubs.
2. **A strike that stops a rotor** (E): the real ESC either catches it or leaves the corner without thrust for about 0.43 s (2.7 N·m unanswered on a 0.19 m lever). On model 126 nothing was lost; on 127 everything is. After 1.9e the rotor's own angle decides.
3. **The ground breaks blades by its stones**, the track's far more than a field's (St), and a stopped blade pushed end-on folds (C).

**Not found missing:** the motor's desync from a lost blade (the zero crosses do not feel a radial load, and the firmware tolerates a sector 16.6 times its last). **Not checked here:** whether the goggles' feed shows the camera's 100 m/s² (the feed reads a vibration signal; w27-prop-damage's suggestion to the tech artist stands), and the punch and the chop on three blades (§11).

## 5. A jam against the firmware's timeout

### 5.1 The source (Bluejay 0.21.0, the BB2 at 48 MHz, *published*)

- **The register.** `Comm_Period4x` is the time of four commutations in ticks of 0.5 µs: 11,428,571 / rpm on 7 pole pairs. It is updated at each commutation from the period just measured (`calc_next_comm_period`, `Timing.asm` 141–217): ¾ old + new at H ≥ 8 (under 5,580 rpm), ⅞ old + ½ new at H 4–7, 15/16 old + ¼ new below.
- **The waits after a zero cross** (commutation timing 4, the default, `Bluejay.asm` 157): 7.5° to the commutation, 22.5° more, 7.5° more to the scan's start: 37.5° of the register's time (`Timing.asm` 396–461).
- **The timeout.** The scan's first read finds the comparator on the wrong side, as it is before a zero cross, and loads Timer3 with H × 8 × 256 ticks of 0.25 µs: **H × 0.512 ms**, at most 16.32 ms (`comp_read_wrong_low_rpm`, 708–734). When it runs out, `evaluate_comparator_integrity` (771–788) cuts the power and leaves the run. BLHeli_S 16.7 loads the same wait (its 2621–2646, by the ESC unit's review).
- **The limit by speed** is set once an electrical revolution, in run 2, from H (`Bluejay.asm` 845; `Power.asm` 50–100). A stopped rotor makes no commutation, so the limit stays what it was.
- **The speed check** `run6_check_speed` (983–987) leaves the run when H ≥ 0xF0, once a revolution: 1,302 eRPM by the register.
- **After a loss:** `exit_run_mode_on_timeout` (1033–1035) counts a stall only if the motor never ran; then `wait100ms` and `motor_start` (1084–1086).

| rpm | Register | H | Timeout | Limit by speed |
|---|---|---|---|---|
| 3,000 | 1.905 ms | 14 | 7.17 ms | 64 % |
| 4,516 | 1.265 ms | 9 | 4.61 ms | 99 % |
| 7,768 | 0.736 ms | 5 | 2.56 ms | 100 % |
| 11,912 | 0.480 ms | 3 | 1.54 ms | 100 % |

**A rotor that is only slowed keeps its run:** one sector may take 16.6 times its last. Its speed must fall under 6 % within one sector (8.57° of the rotor) to be lost.

### 5.2 The law: fly the register (*derived*)

The zero crosses sit at fixed angles of the rotor, every 2π/(6p). In run mode each rotor carries the register and the time since its last zero cross:

1. Each sub-step the rotor's turn is counted in sectors. Each sector crossed updates the register by the firmware's own averaging from the time that sector took.
2. **The run is lost when the time since the last zero cross passes 37.5° of the register's time plus H × 0.512 ms** (at most 16.32 ms), or when H ≥ 0xF0 at a revolution's end.
3. The limit by speed reads the register's H, once a revolution.
4. **Where the sectors lie on the rotor is a drawn, physical number:** `motor.pole_clocking`, the angle between blade 0 and a magnet's edge, uniform over one sector (0 to 8.57°), once a motor, logged. Nobody sets it when a prop goes on.

Nothing else is drawn. The outcome of a jam is computed from where the rotor stopped, what holds it, and the torque its motor makes.

### 5.3 The outcomes by hand (`drone.json`'s rotor, 23 V; the rotor free the instant after the stop)

| Speed before | Duty | Stall current | A sector from rest | Timeout | Caught from |
|---|---|---|---|---|---|
| 4,516 rpm | 0.25 | 60 A | 6.30 ms | 4.61 ms | 55 % of positions |
| 4,516 rpm | 0.45 | 108 A | 4.65 ms | 4.61 ms | 100 % |
| 3,000 rpm | 0.20 | 48 A | 7.08 ms | 7.17 ms | 100 % |
| 7,768 rpm (the hover) | 0.449 | 108 A | 4.66 ms | 2.56 ms | 30 % |
| 7,768 rpm | 0.80 | 192 A | 3.47 ms | 2.56 ms | 56 % |
| 11,912 rpm | 1.00 | 240 A | 3.10 ms | 1.54 ms | 24 % |

- The ESC unit's reviewer found the same from their own reading: nothing lost at H 9 with 104–110 A, and 58–67 % lost from the hover's speed.
- **Held on the face first**, at 4,516 rpm and duty 0.45: caught from 100, 63, 31, 11, 1 and 0 % of positions after 0, 1, 2, 3, 4 and 5 ms. A rotor the wall or the soil holds for 5 ms is always lost. That is the pilot's motor going "out of order" in a grind.
- **Caught late**, the register jumps: a sector taken in 4.0 ms at 4,516 rpm gives ¾ × 2,531 + 8,000 = 9,898 ticks, H 38. The limit falls to 21 % and the next timeout is 16.3 ms, so a caught rotor climbs back under the staircase.
- **The current of a stopped rotor is the commanded stall current** for the wait, 1.5–4.6 ms: 13 J into the winding at 250 A. Harmless to the motor; it is the torque that frees the rotor.

### 5.4 The wall touch, by hand

`StrikeTests.TheDroneFliesOnAfterAWallTouch` flies the skids drone, on BLHeli_S's rules. Its third strike asked 35.1 J of 6.9 J at 4,516 rpm (*measured* by the builder and the reviewer). Two units each remove the crash, by different causes:

- **1.9c:** the pass is a fold for 1–4 J. The rotor keeps 72–94 % of its speed and no run is at risk.
- **1.9e:** were it still stopped, H 9 gives 4.61 ms against 3.95 ms for a sector at 104–110 A: caught from every position, if the blade is free.

The test goes off `known-red.txt` with whichever lands second, and its note is corrected (0.21 s off on this drone, not 0.1 s).

### 5.5 What the unit builds of the review's list

| Item | Built by 1.9e |
|---|---|
| The register, its averaging, the zero-cross wait, the speed check by H | **yes** (§5.2) |
| The limit read from the register once a revolution (about 8 ms slower on a punch from idle) | **yes**: it is the same register |
| The initial run's own limit from its first commutation: max(5, 9 × (127 div H)), 9 of 255 on a pack over about 21 V | **yes** |
| "Stopped until a disarm" needs zero throttle for about 0.3 s (`Rcp_Stop_Cnt ≥ 10`, 647–651) | **yes** |
| BLHeli_S: the timeout's loss counts a stall; the speed check's does not | **yes** |
| The 348 rpm hang on a 15 V pack | **no.** It is a true fixed point of the staircase, 1.1 % under a step. What breaks it on a real ESC is the scatter of its period measure, which would be a new drawn parameter with no published bound. Named, not built. |
| Demag (a stopped rotor's commutation under 100–240 A) | **no** (*assumed* small: the comparator is taken to read true once the phase current has decayed, tens of microseconds) |
| BLHeli_S's `Pwm_Limit` climbing 16 of 255 between run 6's resets in the startup | **no.** A stuck start on it is held to 25–41 of 255, flown as 25. Named. |

### 5.6 What the source corrected as 1.9e was built

The hand's section 7 prints each of these; sections 5.1 to 5.5 above keep the design's figures.

1. **The next timeout is held to 16.32 ms.** §5.3's caught-late rotor (H 38) waits that, not the design's 19.5 ms: the timer's high byte stops at 0xFF (`Timing.asm` 708–734).
2. **How slow one sector may be depends on H's rounding.** 16.6 times its last holds only where H is whole. It is 15.2 at 4,516 rpm, 14.6 at 7,768 and 13.4 at 11,912.
3. **A caught rotor can be lost at its next zero cross.** One that stands just before a zero cross meets it in time while it barely turns; the register then still expects a fast rotor. So §5.3's shares, which ask only for the first zero cross, are 28.5 % and 20 % where it has 30 % and 24 %; the others stand.
4. **The run's first limit is 5 of 255 on this motor, not 9** (§5.5's third row). The law is as written, but at 2 % of duty the motor's own loss leaves it near 320 rpm, H over 127, on any pack voltage. It lasts to the run's second zero cross.
5. **The 37.5° are the register's before the last commutation** (the timers are reloaded one wait ahead, `Timing.asm` 745–866), the timeout the register's after it. The startup averages the last two commutations' time together, in 16 bits (94–139), so Bluejay's register leaves the startup at up to twice the rotor's, and the initial run brings it down.

**Assumed or left out, by 1.9e:** a commutation is booked at its zero cross, not 7.5° later; the timers' 1 µs reductions are dropped; a start's blind commutations keep a held rotor's times. BLHeli_S's return from a stop is taken as long as Bluejay's 0.304 s.

**Not built: a zero cross before the scan opens.** The scan opens at 37.5° of the register's 60°, 0.625 of its sector. The sim takes an earlier zero cross when it comes.

- **What the firmware's run does with one** is its demagnetisation path. The first read already finds the comparator right, so `Flag_Demag_Detected` stays set. The read is refused until the 15° timeout, and the commutation comes up to 15° late with a stale register (`Timing.asm` 598–666, 745–777). Each such commutation raises the demag metric, which advances the timing (367–387) and at its threshold turns every FET off (803–849). A late commutation also costs torque, which the DC model has no term for. So it is that machinery or nothing, and it is named here and not built.
- **In the initial run** the flag is cleared (608–609) and the zero cross is taken as the scan opens. Bluejay's start brings a few, at 0.615, 1 % of a sector early; no limit or time moves by it.
- **How soon one comes**, over the register's sector, at 25.2 V and full command, with no air on the prop (*derived*, the least over the sector's and the revolution's places; `w27_strikes.py`, section 7):

| Rotor | Caught from a stop at 600 rpm | 1,094 rpm (the idle) | 4,516 rpm | 7,768 rpm | Speeding up from the idle |
|---|---|---|---|---|---|
| Sound, 8.0e-5 kg·m² | **0.615** | 0.632 | 0.664 | 0.712 | 0.832 |
| Its least draw, −3 % | **0.614** | 0.631 | 0.664 | 0.712 | 0.829 |
| 4e-5 (blades lost) | **0.579** | **0.600** | 0.647 | 0.720 | 0.751 |
| 3e-5 | **0.559** | **0.586** | 0.639 | 0.713 | 0.714 |
| 2e-5 (most of the prop lost) | **0.531** | **0.557** | **0.624** | 0.705 | 0.657 |

So a sound rotor from the idle up never outruns its register, though the margin is 1 %. One stopped from under the idle can, and so can one that has lost most of its prop: there the sim's ESC keeps a rotor in step a little better than the real one. `EscCatchTests.OnlyALightRotorOutrunsTheScan` counts them.

## 6. The firmware before 0.21, and D-183

**What was unenforced, by the source:**

- The limit by speed is set in run 2. Before 0.21 that routine began "default full power" and left at once in the startup phase (BLHeli_S 16.7, 1683–1684; Bluejay 0.20.0, `Power.asm` 55–56). So for four commutations in six of the startup phase the limit by speed was 255.
- **BLHeli_S 16.7** has a second limit, `Pwm_Limit`, set to the start's 25 at every run 6 of the startup (4424) and raised by 16 between (1859–1867). The throttle is held to the smaller of the two (1438–1443). So a stuck start on BLHeli_S is held to 25–41 of 255. **The sim's BLHeli_S family, at 25, is right for a stuck rotor** to within that flicker. Bluejay to 0.19 did the same (its pull request 165 says so; 0.19's source was not read).
- **Bluejay 0.20.0** set `Pwm_Limit` to 255 at the start (its `Bluejay.asm` 776). Nothing then held the startup phase between run 2 and run 6: **two commutations in three ran at the commanded duty**. That is the release notes' "a couple fried ESCs and AIOs". 0.21.0 enforces the start's limit in both places and lowers it from 25 to 5 of 255.

**A stuck rotor on each** (*derived*: 24 blind commutations of 26.5 ms, 16 of them unlimited on 0.20.0, so 0.42 s an attempt at the commanded current; three attempts):

| Firmware | A stuck rotor draws | At stick 0.4 (about 93 A commanded) | At full command (about 220 A) |
|---|---|---|---|
| BLHeli_S 16.7, Bluejay to 0.19 | 25.7–42 A in the start | warm; stopped after 4 (3) starts | the same |
| Bluejay 0.20.0 | the commanded current for 0.42 s of each 1.54 s, 25.7 A between | 1.27 s at 93 A: about 500 J into 4.62 J/K, the windings near 130 °C; stopped, not burnt | 2.2 kW in the copper: a coil at its cut-through after about 0.5 s of it, in the first or second attempt |
| Bluejay 0.21.0 | 5.1 A | cold; stopped at 4.9 s | the same |

**What the pilot's words imply:**

- P47 names its own cause: the motors overheat "because it requires more power for rotating against what the props are grinding at". That is a rotor that turns under load. It draws 50–180 A on every firmware (w27-grinding §2.3, §3.3).
- P26, "the motors begin to fail one after another", and P47's "get out of order, or one by one" do not say burnt. A rotor its ESC stops until a disarm is out of order from the pilot's seat.
- Nothing in either needs a stuck rotor to burn. And 0.20.0 was the current release for eleven months only.

**Recommendation for a D-entry amending D-183:**

1. The flown firmware stays Bluejay 0.21.0's defaults. `esc_disarm` does not name a pre-0.21 behaviour.
2. A motor "fails" or is "out of order" when it fails by heat **or its ESC has stopped it until a disarm**. `HeatTests.UpsideDownOnTheGroundWithThrottleTheMotorsFailOneAfterAnother` counts both, each by its cause in the log. Its owners stay 1.6c and 1.6d (a blade that bears, a rotor that mills): the grinding rotors still have to heat.
3. With 1.9e, a turning rotor that a grind stops is lost after 2.6–16 ms, restarted at 2 %, and stopped after three starts that never ran. A grinding rotor that keeps turning draws 53 A at 0.1 m/s of feed, 78 A at 0.3 m/s and 122–162 A under full command, and a coil shorts at 77–85 s, 16–17 s and 2.0–2.2 s (w27-grinding §5.2, unchanged; on three blades 66–73 s, 13.5–14.9 s and 1.9–2.0 s, and on the line the gap's dirt stops the rotor before any of them: w27-dirt.md).
4. Bluejay 0.20.0's start may be added as a third rule set, compared and not flown, if the pilot's kit is ever found to carry it.

## 7. The window between rest and the first pass

**The gap** (from 1.6c's builder): a rotor above the rest speed (6.74 rad/s) is not a resting part, and a blade is counted only when it crosses the azimuth of the face's nearest point. At 7 rad/s that is up to 0.3 s. A braking rotor's blade was carried 34–73 mm into the soil with no resistance, and at the first step under the rest speed that overlap was read as a pressed spring.

**The law that covers it: the passes, by one more way of meeting.** A blade meets a face when it enters the face's region. It can enter by its own turn, which is the crossing the line counts. Or the region can come to it, when the hub's motion carries the face over a blade that stands in it.

- **The entry rule.** Each step, after the crossings: on a rotor above the rest speed, a blade that stands inside a face's region (its azimuth within the half-arc α of the meeting's, its tip past r_m), with the face further past the groove's envelope than the blade's frontal height (or, on a hard face, past it by more than a station's span), and no pass of it counted since the face came that far, **takes its pass now**. On soil the pass pays what the motion brought in (the groove's law), each step the blade dwells.
- **At the rest speed** a pair that begins in overlap begins with that overlap as its slack. No stored spring appears.
- **What does not move:** a rotor whose blades cross the azimuth more often than the hub advances a frontal height keeps its envelope inside that height and never meets the rule. At 2 m/s that is every rotor above about 4,000 rpm (2π·v/(B·h), h 10 mm).

So no speed is left where a blade is a ghost: under the rest speed the resting pairs, above it the passes, by crossing or by entry.

**As built (1.9d, model 139; `PropStrikes.Wade`, `Stands`, `Dents`).** The entry holds. Taken with whole passes it does not: a pass is the blade's whole arc at once, so a blade that stands in the soil would pay for the arc before and behind it, 10 mm deep at 50 rad/s 1.2 cm³ for the 0.1 to 0.2 it moves through in the step, and be thrown back to the arc's start when that stops it. What is built is the pass itself, taken as long as it lasts.

- **Which rotors.** One whose blades come 5 ms apart or more: under 4,000 rpm on three blades (`StandTime`, *numerical*). It is this section's bound h/v at one height and one speed, 10 mm at 2 m/s, and no property of the blade: at 3 mm, the outer third's, it would be 13,000 rpm, and at 5 m/s 10,000. It switches between two ways of taking one law, and they agree where they meet: held at 3,950 rpm and let 30 mm into dry crust at 0.2 m/s, wading and passes cut the same soil within 0.7 %, for the same work within 4.6. For the momentum the soil takes from the rotor each pushes the drone by its own lever as the hand has it, 7.7 N·s a N·m·s along the way and 8.1 by whole passes (`TheHandOverAt4000RpmIsContinuous`; the hand's section 4b). Faster in, a pass's lump stops a held rotor and a wading step does not. A faster rotor's passes are the line's bit for bit (`AFastRotorsPassesAreTheLines`).
- **In soil a slow blade wades.** Each step it pays for the soil it moved into: the part of its solid between where it stood and where it stands, its own width across it, that no pass, blade or dent has cut (*derived*; the groove's memory, asked for one blade: `GrooveMemory.Sweep.Half`). No threshold is needed, since in its own slot that is nothing. The law is the carve's over the step:
  - edgewise p + ρ·u² on the frontal area that met it, at most h·L; the rotor's speed after it is the one the push is taken at, so soil stops a blade and never throws it back;
  - end-on, what else the hub's fall brought in, p over the end that met it: the body pays;
  - flatwise the blade is its flap's spring, K_β/r², 1.6 N/mm at 0.9 R against the 100 N and more that soil under its face can bear: it bends behind its hub's way until that yields. Taken rigid, a drone falling on its slow props met 250 N a blade in one step, and one blade of the braked tumble snapped at its root.
  - what bends it is that drag and that push, each with its sign, on the sections' axes, and it rides its pitch as a carving blade does (1.9h-2, `w27-pitch.md` §4.4). Soil that lifts a blade to the thrust's side adds to what the drag bends flatwise; soil over an upturned drone's blade takes from it.
- **One jam a stay.** A motor that drives on lifts a stopped rotor back over the rest speed within a step, and it creeps on through the soil, stopped again every millisecond. It is one jam, however the soil first caught it, until the rotor has run: a blade's interval turned without falling under the rest speed, so that every blade has been past the place where one was held (`Jams`). Its ESC reads the rotor's speed as before. A face stops a rotor blow by blow, each its own jam.
- **Nothing is owed.** A rotor the soil stops comes to rest in the next step, its blades unloaded in their own holes, and bears from there by the tip law (`w27-grinding.md` 2.1).
- **One hole.** A resting blade's dent is cut out of its rotor's memory as it is pressed in (`Dents`, each half cell it moves). A rotor its load throws loose then pays for the soil it turns into, 4.2 cm³ over 0.2 rad with a blade 40 mm deep, and not for the 3.3 cm³ the blade lies in, nor for a first pass's 23.2 cm³. The bend of the pressed blade, under 1.5 mm, is left out.
- **A hard face, or a softer one that is no soil,** keeps no groove. A slow blade whose tip lies, or by the next step along its own arc will lie, a station's span further past it than its passes there have met takes its pass where it stands. How deep they have met it falls as the tip comes out, by its turn or by what a pass cut off it. Kept at the depth of the pass, a blade that had broken from 126 to 100 mm went on 6.8 mm into asphalt unmet. A rotor stopped and set down on the face (below) meets it anew: its motor can drive it on within a step, at 11 rad/s, before it has rested there.
- **A passage is paid once.** A blade that crosses the bottom takes the line's pass, as deep as it is there: that depth says what becomes of it. Of the rub, or on timber of the carve, it owes what its standing passes have not paid in the same passage. Under a span of bite there is no standing pass, and passes and work are the line's (`APassageOverAFaceIsPaidOnce`). The tip's way in was first read along a straight line, which called for a standing pass a step before each crossing; where the bite rode by whole both were paid, up to 90 % more work (on model 126's blade). Sparing the crossing instead, within a span of the standing pass, would let a blade ride by whole that the bottom's depth cuts back.
- **A rotor a pass has stopped on a hard face stands on it and not in it** (`Aside`), whatever speed it came with: a fast one's pass is the line's, only where it stands after it is not. The face's push turns its deepest blade out on the side of the bottom it stands on: back where its turn went in, on where its turn had begun to take it out. It goes until its corner on the bottom's side is at the face, half a width off the line the strikes meet a face with, or until another blade's tip would lie as deep as its own and the rotor is wedged between the two. So no tip ends deeper than the deepest was, and a stop on one blade leaves its corner within 0.01 mm of the face. Each way this was wrong first is a test now: the corner left 3.4 mm inside a block, which a graze then dragged it through, a tunnel (`AStoppedBladeIsNotDraggedThroughTheWall`); a blade stopped on its way out left 3.0 mm in; one blade turned out by swinging another in, 26 mm beside a blade broken to a stub; a whole blade left 6.7 mm in because a stub's corner would have gone deeper (`AWedgedRotorSharesTheFaceBetweenTwoTips`); and a stub that stood straight down, its corners out and its tip in, turned to no angle at all (`ARotorWithAStubIsTurnedToAnAngle`).
- **On timber a stop is a stopped carve,** held where the blade stands, and what the rotor has paid of it takes it on from there. The pass itself still charges the whole arc, which this section rejects for soil: on a 30 mm branch at 3 m/s 0.84 J, where the blade's own end in the wood is about 0.4 (section 11; both on model 126's blade).
- **At the rest speed** a pair on a rigid face the blade did not last rest on begins with its overlap as its slack, as soil's has since 1.6c. One over the place it last rested keeps its load, as before, so a rack's motor cannot work a blade into the rail a step at a time.

*Measured* (`EntryTests`; a rotor braking to rest from 50 to 400 rad/s, lowered at 2 m/s, 16 phases of its blades; the known-wrong from 50):

| | The rule | The known-wrong |
|---|---|---|
| Dry crust: a turning blade in uncut soil, at most | 1.0 mm, 0.2 of its height | 14 to 79 mm; past 34 mm in 13 phases |
| the soil cut, against a grid of the blades' outlines | within 2 % in all | |
| who pays | rotor and body, 0.80 of the law (the rest is the last step's, cut whole as the rotor stops) | |
| the first step at rest, the drone held still | 0 N | 0 N (since 1.6c) |
| Asphalt: a blade's own tip past what its passes met, at most, sunk at 0.05 to 4 m/s | 2.85 mm, of the span's 2.86 | |
| its tip past the face, at most | 2.85 mm; 3.45 in one stop, a second blade wedged as deep as the pass that stopped the first | 66 mm |
| the first step at rest, the drone held still | up to 244 N, on a blade within 10° of straight down: that step's own 2 mm, at most 0.72 of it by hand | up to 20 kN |

At rest and still sinking at 2 m/s the blades carry the soil's strength against it, 8 to 25 N, where the last wading step pushed 7 to 11 N: the note's "no force over the step before's" holds for a stored force, not for the soil's.

**What it moves.** A slow rotor digs deeper before it stops: it pays its fling as it slows and not at the speed it enters with (w27-grinding 2.2, "Near the hump"). In a flight every rotor that slows in soil under 4,000 rpm moves; a hover's, a wall's touch and a fast mill's do not. A hit that stops a rotor moves too, since a stopped rotor that starts again is stopped again where it stands. *Measured* against model 138 (`fb --strike-rates 40`, the 360 grazes of `--damage 40`, 100 hard hits):

| | Model 138 | The rule |
|---|---|---|
| Timber branch, 30 mm: fly on of 40 at 3, 6, 10 m/s | 13, 3, 2 | 1, 14, 8 |
| Masonry wall | 0, 0, 0 | 0, 0, 0 |
| Steel pole, 80 mm | 24, 0, 0 | 30, 0, 0 |
| Dry crust, a 20° descent: a blade broken on, of 40 | 3, 37, 38 | 2, 35, 40 |
| 360 grazes along masonry: flights that crash, flights with a tunnel | 74, 1 | 57, 0 |
| their jams: in soil, on a face | 566, 1,110 | 475, 1,334 |
| 100 hard hits: flights that crash, flights with a tunnel | 77, 6 | 74, 7 |
| their jams: in soil, on a face | 180, 874 | 141, 2,328 |

- The branch's rows are `Stands`' alone. In the one flight traced, 3 m/s and seed 1 on model 135, the first difference is a stopping blade that pays 0.025 J where it stands in the wood. No source says which rate is right; by QA's hand the rule is nearer in what it does, as no restart gets a blade through 30 mm of wood while the disc overlaps it.
- A jam on a face is mostly a stopped rotor whose motor tries it again: in the hard hits 1,712 of the 2,328 stop it with less than 0.1 J, a rotor of 11 to 14 rad/s, every 15 to 22 ms while the drone lies at the wall, and step after step where the body has driven the hub on. Model 138 logs 347 such stops of its 874: there most of those rotors turned on through the masonry unmet.
- In soil a jam is one a stay, where model 138 logs each stop.
- The tunnels are the contacts' latch (section 11): six of the rule's seven are a resting blade slid past the end of a box, 2 to 12 mm past its face, and one a leg.
- The fixture drone (`BellTests`: skids, two blades; `drone.json`'s does not tip there), tipped over on landing, comes down on its stopped blades and less on its motors: over 16 seeds a bell scrapes for 12 to 32 ms a flight on the dry and the wet track and S04's dry soil, where model 138 reads 104 to 310. On S04's wet soil it stays on its side on every seed, one bell in the mud for 2.4 s, where model 138 rolls it right over. There the slowing blades went into the ground unmet and let the drone down on its bells.
- The upturned drone with the throttle held (§2.5; `HeatTests.UpsideDownOnTheGroundWithThrottleTheMotorsFailOneAfterAnother`) stays red, by another road. A stopped rotor's blades now carve on as its motor turns it, so in 30 s each rotor loses its run 20 to 25 times and is started again. No ESC stops one, where nine of model 138's twelve do, and the windings reach 42 °C. The ESC's rule set is 1.10f's.
- No step of the 360 grazes and the 100 hard hits pushes past 10 kN, where five of model 138's do, up to 29 kN.
- The kick of the range's #86 Slide, 34 kN on model 135, is gone. Of 1,792 Slides (4 seeds) two push past 10 kN in a step, each an airframe's own crash (#430 at 9.7 m/s, and #61, the same on model 138). Ten rotors come to rest with a blade in a face that is no soil, all among straw or bark stems thinner than the disc's reach (section 11).

**The switches' order.** `Groove` is read first, then `BladeRestSoil`, then `BladeEntry`, which acts only with both (and with the strikes, the tip slide and the resting blades: `ContactSpec.Enters`), and `GrooveEnds`, which acts with the groove. So each older known-wrong flies as it did before the rule (`TheSwitchesAreReadInOrder`: the 16 combinations through the header, the rule's effect only where it may).

**Beside it, on the groove's state** (`GrooveEnds`):

- **The sliver.** A tip a nanometre in the soil is over it for 0.25 mrad, and the memory's lattice still gave it up to 10 mm³, its cells being counted by their middles: 5 kN a nanometre in, 160 kN a picometre, meganewtons over the microradian 1.9a met. What such a pass is, is its blade's own solid under the face, (2/3)·h·R²·α³ and on up its stations (*derived*, `Holds`): so a pass that reaches less than a cell past the face carves no more than that, the rest of the cells left for later passes. Its push is then under (p + ρ·u²)·h·d, 0.04 N at a micrometre. 1.9a's floor on the hub's time still stretches the touches under 0.4 µm, the ones shorter than their section's shear crossing (5.8 µs at the measured tip); none of them asks over 15 mN, so it bounds nothing. It stays.
- **A carve stopped short of a break,** in soil or in any softer face. Design 6 lets the section hold when the rotor has less than the fracture's work. The line then logged a crush, and the blade was held by nothing and owed nothing, though it stands in what it carved, soil or wood. It is a stopped carve like any other: the rest of its crush stays owed (`ACarveStoppedShortOfABreakStaysOwed`). On the timber floor this moves the flat drone's row too (`UnderTheFloor` at 0°). Design 6's order is upstream of this unit: it holds a blade worn to a fifth of its chord 15 times past its strength, where the fracture asks 0.05 J of the rotor's 26.8.

## 8. A stopped blade driven end-on

**The fact** (from 1.6c's builder): `Breaks` judges a resting blade in bending only, flatwise and edgewise apart. The force along the blade enters no check.

### 8.1 The column (*derived*: the elastica on the sheet's sections, clamped at the hub, the tip free to sway)

| Tip at | Euler load | The fold until a station breaks: shortening, tip offset | Breaks at | Work to there |
|---|---|---|---|---|
| 127.0 mm (whole) | 31.2 N | 0.2 mm, 2.6 mm | 125.6 mm (the apex) | 0.006 J |
| 124.1 mm | 60.6 N | 10.9 mm, 32.0 mm | 122.7 mm | 0.72 J |
| 121.3 mm | 74.2 N | 33.4 mm, 53.3 mm | 111.3 mm | 3.1 J |
| 115.6 mm | 101.1 N | 38.3 mm, 57.4 mm | 97.0 mm | 4.9 J |
| 101.3 mm | 186.0 N | 33.6 mm, 54.4 mm | 74.1 mm | 7.4 J |

- The strength is taken at the fold's 30 ms, 1.42 times the sheet's.
- `MotorShaft.ColumnLoad`'s bound for the whole blade (the least EI over the whole length) is 0.03 N: a bound, far under the column's 31 N.
- Held at the tip without sway, a uniform column carries 8.2 times more (*assumed* to carry to the taper): about 255 N.

### 8.2 What it does at 2–3 m/s (*derived*)

2.5 m/s is 3.1 J for every kilogram behind the blade.

- **Dry soil.** The tip spears in on the table's tip law. The soil holds the buried tip sideways, so the blade is a held column. It reaches the free column's 31 N at 22–26 mm (the track, dry crust) and the held column's 255 N at 63–72 mm, having given the soil 5.4–6.0 J. **A blade end-on into dry soil spears 2–7 cm and survives.** Softer soils take it deeper for more work (meadow sod: 104 mm, 9.3 J).
- **Asphalt.** The tip cannot enter. At 31 N the apex kinks and breaks (1.4–3 mm lost; a rigid face would otherwise blunt it by under 1.4 mm). The blade then carries 61–74 N and folds. **It survives a fold of 11–33 mm and breaks at 111–123 mm if the hub is driven further along its line.** Driven on end-on for about 85 mm in all, it breaks again near 88–100 mm.
- **It rarely stays end-on.** The rotor turns freely on its shaft: 31 N at a 5 mm offset swings the blade 60° in 33 ms with no brake, while the hub travels 82 mm. A prop on edge comes to rest on two tips (w27-grinding §2.1). So a tumble on asphalt takes 3–16 mm of a tip on some blades and none on others, by the rotor's angle.

### 8.3 The law

- **The force along a resting blade's span is held to its column's load**, P₁·(1 + δ/2L): P₁ the Euler load of the blade as it is now, from its root to the load, built once for each tip station by the linear column on the sheet's sections (IEEE operations only); δ the pair's depth along the span. Past it the pair gives along the span, elastically: the fold.
- **The fold breaks the first station whose moment P₁·y passes its flatwise strength at the fold's rate**, y the linear mode's offset at the fold's amplitude. The table above is its hand.
- **On a soil the buried tip holds the blade:** the column's load is 8.2 times P₁ while the tip is deeper than its own chord.
- This is `ContactModel`'s blade pair and `PropStrikes.RestDamage`. p7f-damage's scenario "the braked props survive the tumble" is restated by its owner when the fixed 1.6c build's numbers are in; this note gives it the two bounds above.

## 9. Randomness

| Stream | The parameter | The draw | Bound | When |
|---|---|---|---|---|
| `soil.stones` (existing) | whether a pass meets a stone | as built | | a pass |
| `soil.stones` (**new use**, built) | where along the immersed span the stone sits | uniform by the segment's swept area | the immersed span | a second draw on a pass that met one, logged in its `StoneStrike` |
| `motor.pole_clocking` (**new**) | the angle between blade 0 and a magnet's edge | uniform | 0 to one sector, 8.57° | once a motor, logged |
| `prop.blade_strength`, `soil.cohesion` (existing) | as built | | | |

Nothing about a strike's outcome or a jam's is drawn. No draw touches the pose.

## 10. The build units

Model numbers are the line's next at landing. Each unit re-runs `w27_strikes.py` and pins its tests to what it prints, re-records the goldens it moves and audits them case by case (TST-02), keeps a switch that flies the law before it (its known-wrong), and edits only its own lines of `known-red.txt`.

| Unit | Files (its fence) | Waits on | Runs beside | Model, tag, format |
|---|---|---|---|---|
| **1.9a The reach and the rate** | `Contact/PropStrikes.cs` (`Breaks` and its eight callers), `Contact/PropStems.cs` (one call), `Contact/ContactSpec.cs`, `Log/LogHeader.cs`, `Tests/StrikeReachTests.cs` (new) | **1.6d** (the groove, in `PropStrikes.cs`) | 1.9e, 1.6c | model +1; header tag 52 (ν, the rate's slope and cap, the switch); no step change |
| **1.9b The stones** | `Contact/PropStrikes.cs` (`Stone`, `Notch`, the draw in `Pass`), `Tests/StoneTests.cs` (new), `Tests/PropDamageTests.cs` (one test), `tools/flightbench/GrindCase.cs` (the stones' column) | 1.9a | 1.9c, 1.9d, 1.9e | model +1; the switch in the header's contact entry; no step change |
| **1.9c The wall** | `Contact/PropStrikes.cs` (`Pass`'s hard face past the tip), `Contact/ContactSpec.cs` (`FoldGrowth`, a switch), `Log/LogHeader.cs`, `Tests/PropDamageTests.cs` (one test), `Tests/StrikeTests.cs` (one test), `Tests/WallTests.cs` (new) | 1.9a | 1.9b, 1.9d, 1.9e | model +1; header tag 53 (the fold's growth); no step change (a fold is logged as a break, its growth in the pass's record) |
| **1.9d The entry rule** | `Contact/PropStrikes.cs` (`Apply`'s loop, the groove's state), `Contact/ContactModel.cs` (a pair that begins in overlap), `Tests/EntryTests.cs` (new) | 1.6c, 1.6d, 1.9a | 1.9b, 1.9c, 1.9e | model +1; the switch in the header's contact entry; no step change |
| **1.9e The ESC catches or loses a rotor** | `Flight/Propulsion.cs`, `Flight/DroneSpec.cs` (`EscFirmware`), `Flight/FlightRandom` and `MotorAsymmetry` (the clocking), `Flight/StepTrace.cs`, `Log/LogFormat.cs`, `Log/LogHeader.cs`, `Tests/EscProtectionTests.cs`, `Tests/EscCatchTests.cs` (new) | **1.6a** | every other unit | model +1; header tag 54 (the timing's constants, the clocking's bound); format +1 (the register's H and the wait a rotor) |
| **1.9f The column** | `Contact/ContactModel.cs` (the blade pair), `Contact/PropStrikes.cs` (`RestDamage`), `Contact/ContactSpec.cs` (a switch), `Tests/ColumnTests.cs` (new) | 1.6c (fixed), 1.9a | 1.9b, 1.9c, 1.9e | model +1; the switch in the header's contact entry; no step change |

- **The order in `PropStrikes.cs`:** the groove (1.6d), then 1.9a, which changes `Breaks` for every caller. After it 1.9b, 1.9c, 1.9d and 1.9f each work in their own function and meet only in `LogFormat.cs`'s model line and `known-red.txt`, the line's usual merge.
- **Before a build reaches the pilot:** 1.9a and 1.9b (without them no grind happens on real ground), 1.9c and 1.9e (without them a wall touch is a crash by the ESC). 1.9d should be in: its ghost is what a tumble with braked props meets. 1.9f may follow the build.

### 1.9a The reach and the rate

- **The law:** §1.2 and §1.3. `Breaks` takes the load's time τ. Each station's arm is min(arm, ℓ) edgewise and flatwise; its strengths are multiplied by φ(τ). The stations' a, Z and shear times are built once (square roots only).
- **Each caller's τ:** a resting blade and the plough, held (the arm and the strength as now); a carve, its whole arc over ω; the slap, a quarter of the tip's flap period, π/(2·√(k_f/m_tip)); the crush, α/ω; a hard shape inside the rim, the chord's crossing c/u; a stone, §2.1's; a twig and a stem, its diameter over u.
- **Tests** (`StrikeReachTests`, literals from the hand's §2 and §3): 100 N at 0.90 R for 30 µs bends the stations 31, 51 and 100 mm inboard with 2.94, 4.25 and 3.57 N·m (steady: 3.1, 5.1, 10.0); for 1 ms the steady arm at every station; φ 1.83, 1.75, 1.58 and 1.00 at 5 µs, 30 µs, 1 ms and held. The known-wrong (the switch off): the steady arm and φ 1.
- **Likely to move:** every strike that broke a station by a steady arm longer than its reach, and every crush's work (φ). `StrikeTests`' breaks and `fb --strike-rates` are re-read.
- **`fb` proof:** `--strike-rates`, `--damage` and `--blade-break` before and after.
- **Goldens:** those with a hard strike, by the audit.
- **As built** (model 133, header tag 52, no format step; the known-wrong `ContactSpec.StrikeReach` off, the line's bit for bit over 98 strike flights):
  - **The carve acts for its whole arc, 2α/ω**, a step or many: the time a load acts is not the step length's to say. This list first held it to the step, which 20 mm deep at the hover would reach 47, 66 or 78 mm for a step of 0.5, 1 or 2 ms. The two are not the same in flight: 4 of the 60 flights of `--strike-rates` step differently and 2 of them break other blades (QA's review).
  - **Only φ acts on the slap.** From any tip a break leaves, a quarter of the flap's period reaches the root (by the taper, 1.24 times the arm at the least at 14,000 rpm). A slap's set is judged at the same strength as its break.
  - **A stone's φ** is taken at its static crush's time (the section's own at the least), as the hand has it, and its crush force and time follow.
  - **The hub's load too.** The shaft takes a pass's impulse over the pass's contact time. A groove leaves passes of a microradian of arc and 0.2 mN·s, meganewtons over their own time. The false break at the apex used to bound them; now the hub takes them over the section's shear crossing at the least, §1.2's second correction.
  - **The goldens hold no hard strike.** None moves.

### 1.9b The stones

- **The law:** §2.1–§2.3: the stone's radius drawn; its force, time and impulse; its bending through 1.9a's `Breaks`, held to what its speed imposes; the nick until the edge gives; a station nicked or worn through severs the blade.
- **Tests** (`StoneTests`, literals from the hand's §5; the known-wrong is model 133's stone):
  - `AFieldStoneNicksTheEdgeAndChipsOnlyTheApex`: 3.5 mm at 5,315 rpm holds at 0.98 of the strength at the apex and leaves nicks of 0.030, 0.080, 0.084, 0.079 and 0.067 mm at 0.989, 0.966, 0.944, 0.921 and 0.876 R; at 7,768 rpm it chips the apex at 125.6 mm.
  - `ATrackStoneNicksAGrindingBladeAndBreaksAFastOne`: 11 mm at 5,315 rpm holds at 0.83, 0.83, 0.80, 0.75 and 0.56 from 0.944 to 0.606 R; at 7,768 rpm it breaks at 122.7, 117.0, 114.1, 108.4 and 94.1 mm, and holds at 0.606 R.
  - `ATrackStoneBreaksTheBladeWhereItHitsPastItsSpeed`: whole 0.5 m/s under the least speed, broken within 10 mm of the hit at it (69.0, 79.0 and 78.5 m/s at 124, 118 and 101 mm; 60.5, 69.5 and 69.0 on the weakest blade). The known-wrong breaks at half of it.
  - `AStubHitMidSpanBreaksWhereItIsHit`: 9.6 mm inboard at the most to the hover's speed (63.5 mm), and the 21.6 m/s bounce at 0.30–0.35 of the strength.
  - `AStoneBendsNoHarderThanItsSpeed` and `AWornBladeIsBentByWhatIsLeftOfIt`: the limit over every hit, and on 0.9 of the chord.
  - `TheStonesPlaceFollowsTheSegmentsArea`: 10,000 draws at 20 mm deep against the area's shares.
  - `AFlightsStonesAreTheLaws`: the stones a sunk disc meets sit off the centroid and do what the law says.
  - `AStationNickedThroughSeversTheBlade`; the header; a flight with stones replayed bit for bit at 0 B a step.
- **`fb` proof:** `--grind tip-in` on dry crust, sod and the dirt track, with the stones counted by what they did.
- **Goldens:** those whose discs meet a soil with stones, by the audit.
- **As built** (model 135; the switch `ContactSpec.StoneLaw`, last in the header's contacts entry; no format step and no new tag; with the reach, so `StrikeReach` off still flies model 132):
  - **A limit the design did not have**, the stone's speed (§2.1), and with it the restated track: an 11 mm stone nicks a blade at grinding speed. The design's "the track's blades are cut within a second" is gone.
  - **The rates' two times** stay as 1.9a has them (§2.1).
  - **Flown**, `fb --grind tip-in 3 --seconds 10`, three duties by four feeds on three seeds, before (model 133) and after:

    | Soil, 36 flights | Stones that nicked | took the apex | broke inboard of it | were pushed aside |
    |---|---|---|---|---|
    | dry crust | 549, now 772 | 23, now 22 | 0, now 0 | 572, now 343 |
    | sod | 621, now 840 | 23, now 24 | 0, now 0 | 668, now 414 |
    | dirt track | 39, now 290 | 23, now 13 | 183, now 7 | 5, now 13 |

    - Fed at 25 mm/s every rotor mills the ten seconds on all three soils. On the track its shortest blade then ends at 117–127 mm (17–80 before) and its windings at 27–68 °C (20–39 before): whole blades keep their load. At 0.1 m/s and faster the soil stops the rotor in 0.03–0.95 s, with stones or without.
    - The seven breaks left on the track are at 117–123 mm, by the first stones, met near the hover's speed.
  - **The upturned drone** (`HeatTests.UpsideDownOnTheGroundWithThrottleTheMotorsFailOneAfterAnother`, still red; three seeds at sticks 0.30, 0.45 and 0.60): the shortest blade is 127, 123–127 and 114–127 mm (94–100, 74–94 and 77–100 before). No motor fails. A rotor mills some 10 ms an entry; then its ESC loses the run and gives it up after three starts at 4–5 A, at 16–34 °C on the test's seed. What is left is the drop into the soil and the start's limit. Once, at 0.60, a winding reached 216 °C, its whole blades turning clear in their slot at full command.
  - **Left as they were:** the stone is crushed across its whole diameter (§11), the first stone of a pass only, and the rotor's price of a crush, m_s·u² (the beam throws the stone at 1.0–1.4 of the blade's speed, for up to 1.4 times that).

### 1.9c The wall

- **The law:** §3.2 and §3.3.
- **Tests** (`WallTests`, literals from the hand's §6):
  - `ABladeBendsOverAFaceOnlyWithinItsFlap`: at 7,768 rpm the bend holds to 1.0, 1.4, 4.1, 10.2 and 20.4 mm of bite at sin β 0.05, 0.07, 0.20, 0.50 and 1.
  - `AGrazeFoldsTheTipsAndTheRotorTurnsOn`: at 4,516 rpm a 3, 5, 8 and 13 mm bite leaves the tip at 111.3, 108.4, 99.9 and 91.3 mm and the rotor at 94, 94, 86 and 72 % of its speed (97 % or more in the design, without the rub).
  - `AWallAtSpeedLeavesStubs`: at 7,300 rpm the faces at 119.9, 91.7, 64.3 and 38.6 mm leave 105.6, 34.1, 31.3 and 17.0 mm, for 3.53, 4.26, 3.24 and 2.27 J (each under 1 J in the design).
  - `TheCrushPaysItsFrictionOnTheSectionUnderIt`: with the fold off, a 3 mm bite at 4,516 rpm pays 0.71 J of crush and 4.94 J of friction (the line's 11.6 J).
- **Off `known-red.txt`:** `PropDamageTests.AWallCutsTheLeadingBladesBackToItsFace`; and `StrikeTests.TheDroneFliesOnAfterAWallTouch` if 1.9e is in (else its note is corrected and 1.9e takes it off).
- **`fb` proof:** `--strike-one wall 10 1` and `--strike-rates` before and after.
- **Goldens:** those that strike a hard face past the tip.
- **As built** (model 136, header tag 53, no format step; the known-wrongs `ContactSpec.StrikeLever` and `WallFold`, both off the line's, model 135, bit for bit over 88 flights):
  - **The lever, the ride, the rub and the push** are §3.3's additions. The flap's limit is §3.2's as corrected.
  - **A rotor short of a fold's work stops on the wall** with its blade crushed back only as far as its energy crushes it, not by the fracture's share.
  - **The hub's load** is the force the push had risen to, for the time that gives the push.
  - **A hard hit is not flown out.** `StrikeTests.AHardHitOnAWallIsFlownOut` asked for no crash event, and the flights without one lay on the ground: none of its 23 flew on at any model. By hand the drone closes about 4 mm between two passes at 1.2 m/s, each takes 1–6 J of the rotor's 24 J, and nothing stops the rotor until its blades are stubs: a corner without thrust. That is what flies, on 23 of 23, and the test is `AHardHitCutsTheLeadingRotorBackToTheWall` now. Model 135's wall stopped the rotor on its second pass.
  - **Of 100 hard hits** 38 crash (65 on model 135), rotors jam 798 times (2,039), the largest single impulse is 3.5 N·s (101.9), and 85 lose a prop by a broken shaft (40): a stub at the hub meets the wall with the root's whole section.
  - **A gentle touch is rubbed off,** on `drone.json`'s drone at the pilot's setup (`fb --damage`, 8 seeds each): 1–5 mm in at 1–2 m/s the front-left rotor slows by a third in a dozen passes of 1–3 J, its push turns the drone away, and the blades come off the wall at 125.6–127 mm in the median (114–123 on model 135); 47 of the 48 fly on, as before. At 4 m/s the touch is a hit.
  - **The tunnels are the contacts',** not the strikes': 7 flights of the 100 (6 on model 135). Each is a part pressed into a box's face past its own radius (a leg's or a resting blade's give) that then slides off the box's side: the latched plane goes on past the edge, presses it for 100 mm more, and the pair leaves as a tunnel. `ContactSpec.RollOff` ends that on round shapes only. With the same rule tried on boxes, before the stones merged, the 100 hits logged none, on either wall.

### 1.9d The entry rule

- **The law:** §7.
- **Tests** (`EntryTests`): a rotor braking from 50 to 7 rad/s lowered into dry crust at 2 m/s has no blade deeper in uncarved soil than its frontal height at any step; into asphalt, none deeper than a station's span; the first step under the rest speed raises no force over the step before's; a hover-speed rotor's flight is the line's bit for bit. The known-wrong (the switch off): 34–73 mm.
- **Goldens:** the tumble's, by the audit.
- **As built** (model 139, no format step, no tag; `ContactSpec.BladeEntry` and `GrooveEnds`, last in the header's contacts entry; both off, the line's bit for bit over 116 flights): section 7's "As built". `GrooveMemory` cuts one blade alone, which the dent needed: recorded as a pass, a blade 40 mm deep would have freed 18.4 cm³ round it.

### 1.9e The ESC catches or loses a rotor

- **The law:** §5.2, with §5.5's list.
- **Tests** (`EscCatchTests`, literals from the hand's §7):
  - `TheRegisterIsTheFirmwares`: H, the timeout and the limit at §5.1's speeds; the three averaging rules.
  - `ARotorOnlySlowedKeepsItsRun`: a sector 16 times its last keeps the run, 17 times loses it.
  - `AStoppedRotorIsCaughtByWhereItStopped`: over the clocking's range, 100 % at 4,516 rpm and duty 0.45, 55 % at 0.25, 30 % at the hover's 7,768 rpm, 24 % at full throttle.
  - `AHeldRotorIsLost`: held 5 ms at 4,516 rpm, lost from every position; the stall current is the commanded one until then.
  - `APunchFromTheIdleLagsByTheRegister`.
  - The known-wrong (the switch off): 1.6a's loss at once.
- **Off `known-red.txt`:** `StrikeTests.TheDroneFliesOnAfterAWallTouch`, if 1.9c is in.
- **`fb` proof:** `--grind tip-in`, `--strike-rates` and `--liftoff-yaw` before and after; `--aero-validation motor-prop` unmoved.
- **Goldens:** every powered one that slows a rotor under 4,961 rpm (the limit's lag) and every jam.

### 1.9f The column

- **The law:** §8.3.
- **Tests** (`ColumnTests`, literals from the hand's §8): the Euler load 31.2 N whole and 60.6, 74.2, 101.1 and 186.0 N with the tip at 124.1, 121.3, 115.6 and 101.3 mm; a whole blade pressed end-on on a rigid face loses its apex and carries 60.6 N; driven 10.9 mm further it breaks at 122.7 mm; end-on into dry crust at 2.5 m/s it stops inside 72 mm, whole. The known-wrong: the rigid span's force.
- **Goldens:** those that rest a blade end-on, by the audit.

## 11. Assumptions, and what is not built

**Assumed** (each a named value, tunable):

- The blade's plastic is PA66-GF30 (the maker says only glass-reinforced nylon), and PA6-GF30's 11 % a decade is its rate rule, capped at twice.
- ν 0.35, in the shear time of a section.
- The fold's 4 e-folds, and the force rising linearly through a pass.
- A stone is crushed across its whole diameter (the line's rule), so its force is an upper bound, and a sharp point's nick would be deeper and narrower than §2.1's. Its speed's limit takes the blade as long and uniform about the hit, the plastic's modulus at the sheet's rate (a stiffer one at a strike's rate would raise it by its root).
- The stone's place by the segment's area, though a groove's fresh soil lies elsewhere: at the rim and the slot's walls as it sinks. How many stones a pass meets follows the fresh soil; where they sit does not. In a 25 mm/s feed the drawn stones sit a median 19 mm inboard of the fresh soil's rms radius, 57 mm at the most (*measured* in 1.9b's review).
- A stopped rotor's comparator reads true (no demag), and a start's torque is the DC model's.
- The held column's 8.2 times, a uniform column's.
- `surfaces.json`'s stone classes themselves.

**Not built, with its size:**

- **The root under a fast stone** (§2.1's beam: 0.8–1.1 of its strength at 5,315 rpm and 1.1–1.6 at the hover's 7,768, for an 11 mm stone met from 101 mm out). The built law may break a fast blade where it was hit where a real one snaps at the root. Checked by a second beam and designed as 1.9g in `w27-root.md`, with what a stone keeps of its jump as it slows.
- **The whip of the blade outboard of a mid-span hit:** 0.7–1.0 of the strength near the tip in the same beam; `Breaks` looks inboard only.
- **The same limit on a twig, a stem and a rod:** the blade gives under them too. Their pushes last 43–117 µs; not measured.
- **A `StoneTests` case on where a flight's stones sit.** The tests hold the place's law and that a flight's stones lie off the centroid; a place taken from the meeting's own draw is caught only by the tipped landing. 1.9g's tests should hold it.
- **`fb --grind tip-in` feeds on after a rotor stops.** Its stand has no force limit, so it drives a stopped blade into the ground until its root goes: one run of the track's 36 ends at 14 mm that way, with the stones' law on or off. The bench should stop the feed there, or count such breaks apart.
- **The overshoot of a suddenly applied load:** up to twice the steady moment where the load outlasts half the mode's period (§1.2's beam: 2.06–2.26). The laws cap at the steady arm. The loads that ramp (a wall, a carve) overshoot less; a rod met head-on at full speed is the case it matters for.
- **`ContactSpec.FlapFrequency`** flies 150 Hz where the sheet's sections give 276 Hz at rest. It sets k_f, so the flap's limit in §3.2 would fall to about a third. A suggestion: derive it from the sheet.
- **The punch and the chop after a root break on three blades** (§4): `fb --blade-break` flies neither. By hand both break the arm.
- **A held rotor's other blades** (§7): a carve that stops a fast rotor holds one blade, and the plough is that blade's. Another in the same soil meets nothing until the rotor turns; it takes a disc half its radius deep at the least (63 mm), or one lying flat in the soil. The plough's own way is not cut out of the groove either (0.4–0.7 cm³ a blade's width at 20 mm).
- **A slow blade beside a rod, a wire or a branch wholly inside its rim** meets it only by crossing its azimuth: past such a shape the tip lies in the open. Where the tip lies inside the branch, `Stands` meets it as it meets a face, which is what moves the branch's rates (§7).
- **A standing pass charges the whole arc at its depth** (§7), the ride's rub on a hard face as timber's carve, though the blade has only begun it; what is left of its passage is spared that much. On timber that is 0.84 J where the blade's own end in a 30 mm branch is about 0.4 J, and turning a stopped blade aside 0.03 J (on model 126's blade). `Wade`'s way of paying it step by step would need a memory of the wood.
- **`UnderTheFloor`'s passes are mostly not passes.** 97 to 99 % of the records behind the timber floor's rows are steps a rotor spends held by a carve it owes. They say how long the wood holds a rotor, not how often a blade strikes.
- **A rotor braked under the rest speed with a face already less than a span past a tip** meets no pass and rests that far in, unloaded: 2.5 mm by its tip at the most, sunk at up to 2 m/s.
- **A resting blade far inside a block can jump faces.** Carried 24 to 86 mm into one unmet, as model 135 carried them, its pair read 56 mm from another face a step after 24, and the 32 between was a pressed spring: 21 kN (range #86, the rule off until the rotor's stop). On the range's Slides the rule leaves one only among stems. At a wall it does: a hub the body drives on into masonry takes its stopped blades with it. The jump is the contacts' owner's, the depth the hub's give's.
- **A hub is not held off a wall** (the hub's give). A stopped or wedged rotor's whole blades end tens of millimetres in masonry as the body drives on, and nothing charges the body. A driven rotor that cannot turn hammers the face, every 15 to 22 ms at a wall and step after step where the body has driven its hub on, each blow a jam of a few millijoules; the real one leans on it.
- **A blade that stands in two hard shapes at once** has one met depth between them (`Stay.Past`), so faces at different depths may call for the deeper one's pass again; and a stopped rotor is turned out of the shape that stopped it, without a look at another. By reading, not flown.
- **A blade pressed steeply on a rigid face reads its pair too shallow** (`ContactModel.Depth`, the core's point nearest the plane's own): straight down on asphalt 1.5 mm at 6.4 mm in, 2.9 at 24; 15° off it 2.3 at 6.6. In soil it reads its deepest end (`AtEnd`) and is right. For 1.9f, whose column is that blade's load.
- **A resting blade pressed into masonry at 2 m/s goes in with its core** (its spring gives 4 mm) and can be dragged off the block's end, a tunnel (§7). Model 138 has it as often. For the contact's owner.
- **The feed's shake** after a break: the tech artist's, as before.
- **A break's wind-up elsewhere:** a rod, a branch or a stone that breaks a blade is paid the fracture alone, without the 1.5–6 J that wind it up (§3.3's rub).
- **The band of the ride:** between about 1 and 2.5 mm of bite the law leaves whole a tip the flown blade cuts to 121.3 mm, and past it cuts 4–10 mm more than the flown blade (§3.3's table). A fold that takes the thin tip's stations one after another would close both.
- **The slap inside the flap:** a cut blade that flaps 0.3–1 mm over a nearly edge-on face is broken 6–17 mm inboard by the slap's peak, its tip taken to the whole flatwise speed u_n/sin β for a quarter of its flap period. The flown blade clears those bites whole, and twice the force that holds the swing, 2·k_f·p/sin β, would match it.
- **The heat of a rub:** 1–3 J a pass on a few square millimetres of nylon would melt a millimetre or two off each tip in a long touch; only Archard's wear is paid.
- **The hub's give:** a stub's crush, 12–15 kN for 0.2 ms, meets a rigid hub; the shaft and the arm would give a good part of its millimetre.
- **The strike tests' drone:** `StrikeTests` fly the skids drone on BLHeli_S's rules and the old two-blade sheet. The units' new tests fly `drone.json`'s.
- **The ESC's period scatter** (the 15 V hang), **demag**, and **BLHeli_S's `Pwm_Limit` flicker** (§5.5).

## 12. Sources and proof

- **Published:** hqprop.com's MacroQuad 10 × 5 × 3 page (the material's name, 23.3 g, the hub); BASF's Ultramid A3WG6 sheet (as `drone.json` cites it); Duwez, Clark and Bohnenblust, The behavior of long beams under impact loading, J. Applied Mechanics 17, 1950 (the critical velocity, recalled, not read here; the bound is derived in §2.1); Pascu and Stefanoaea, Applied Sciences 15(21):11454, 2025 (PA6-GF30 by rate); Khapra et al., CANCOM 2024 (long-glass PA6 to 150 /s); Lindberg and Florence, Dynamic Pulse Buckling, 1987 (the growth rate and the preferred wave, recalled, not read here); Timoshenko and Gere's elastica (recalled; the hand integrates its own); FAO 2006, Guidelines for Soil Description (as `surfaces.json` cites it); Bluejay v0.21.0 and v0.20.0, its release notes and pull requests 156, 165, 166; BLHeli_S 16.7.
- **Not readable:** PA66-GF30's own high-rate papers; no published test of gravel on a small spinning propeller was found.
- **Measured:** `fb --strike-one wall 10 1` and `fb --blade-break 1` on the line at acf7cec0.
- **Pilot:** P26, P27, P47, P48.

```
python tools/flightbench/handcalc/w27_strikes.py --beam     # exit 0; key lines:
  one blade 6.79 g; first modes at rest (Rayleigh on the tip-load shape): flatwise 276 Hz (ContactSpec.FlapFrequency 150, A), edgewise 1086 Hz
    edgewise, τ    30 µs: 6 mm 0.55/0.57, 11 mm 0.84/1.14, 20 mm 1.34/2.00, 31 mm 2.20/2.94, 51 mm 2.73/4.25, 71 mm 3.57/4.72, 100 mm 3.84/3.57; the beam over the law ×0.64 to ×1.08
    edgewise, τ  1000 µs: ... 100 mm 22.64/10.00; the beam over the law ×1.00 to ×2.26
   5 µs ×1.83, 30 µs ×1.75, 300 µs ×1.64, 1 ms ×1.58, 10 ms ×1.47, 100 ms ×1.36, 1 s ×1.25, held ×1.00
  it reaches the blade's mean strength (φ at 50 µs) at 69.2–69.2 m/s, whatever the section
     5315  0.966  123.7   68.9    656    6.2     breaks at  17.0     holds, 0.77    holds, 0.61 (0.61, the force's)    0.080     0.215
     5315  0.921  118.0   65.7   3003   40.4     breaks at 114.1     breaks at 114.1    holds, 0.83 (0.83, the speed's)    0.064     1.326
     7768  0.921  118.0   96.0   2971   59.7     breaks at 114.1     breaks at 114.1 breaks at 114.1 (1.23, the speed's)    0.194     2.863
    11.0 mm to the hover's speed  as built 9.6 mm (at 86.6 mm, 7750 rpm, strength 0.88, 1.01 of it); model 133 63.5 mm (at 77.6 mm, 1750 rpm, strength 1.00, 1.00 of it)
    dry_crust     1.0 %  3.5 mm     41.9     14.0     24 ms     5.4 % / 0.0 % / 0.0 %    5.4 % / 5.4 % / 5.4 %     0.066     20.8 %     24 s,     8 s
    dirt_track     3.5 % 11.0 mm     9.9     3.3     101 ms     13.4 % / 13.4 % / 0.0 % 84.4 % / 84.4 % / 72.8 %     0.050     9.4 %     53 s,     18 s
    7768     1564              22.3              31.9                  14.3             20.4
                            1    119.9   0.44  18.25    633   fold         105.6    3.53     0.065               25.0         0.90   125.6
                            2     91.7   1.00  18.98   2436  break          34.1    4.26     0.089              253.0         0.58   125.6
      4516     3      8.9     0.71        4.94        11.6  25.67    301     fold         111.3    1.07     0.027         94 %
    4516  1.265 ms   9    0.198 ms   4.61 ms            99 %            ¾ old + new
          4516  0.45      108             4.65 ms  4.61 ms        100 %
          7768  0.45      108             4.66 ms  2.56 ms         30 %
    0 ms 100 %, 1 ms 63 %, 2 ms 31 %, 3 ms 11 %, 4 ms 1 %, 5 ms 0 %
        127.0     31.2        24°            0.2            2.6         125.6   0.006              27.0
        124.1     60.6        76°           10.9           32.0         122.7   0.719              14.4
    dry_crust       3.00        31 N at  25.5 mm,  0.26 J   255 N at  72.0 mm,  6.04 J

python tools/flightbench/handcalc/w27_stone_beam.py     # exit 0; key lines:
   11.0 mm   5315  118.0   65.7 |   2.70   0.83   0.62   1.00   0.72 |   0.064   0.085   1.326 |   1.40
   11.0 mm   7768  118.0   96.0 |   2.70   1.23   0.91   1.46   0.93 |   0.194   0.255   2.863 |   1.40

dotnet run --no-build -c Release --project tools/flightbench -- --strike-one wall 10 1     # the line, model 126
      0.001 BladeStrike idx 33 prop_fr A 0.01523 B 0.1199 C 39.43
      0.004 BladeStrike idx 32 prop_fr A 0.01517 B 0.09167 C 72.41
      0.013 BladeDamaged idx 32 prop_fr A 0.9663 B 1.045E-05 C 0.9663
      0.014 Crash idx 1 motor_fr A 7.781 B 1.631 C 511.9

dotnet run --no-build -c Release --project tools/flightbench -- --blade-break 1
  root, hover: held 4 of 4; thrust 0.754, pull 219-392 N; upset 0.7-1.3°, drop 0.15 m max, yaw 124°/s max; gyro peak 246°/s; camera 0.39 -> 101.88 m/s²; arm load 0.522 max, 0 arms broke
```
