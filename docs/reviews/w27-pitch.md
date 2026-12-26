# W27: the blade's pitch in the break test, on the prop's real root, designed (`w27-pilot-flight` 1.9h)

Two things made this note necessary.

1. **The break test ignores the blade's pitch.** `PropStrikes.Breaks` puts a force in the rotor's disc against a section's edgewise strength alone and a force along the shaft against its flatwise strength alone. A pitched section takes part of each the other way. The review of `w27-root.md` found it caller by caller.
2. **The sim's root is not the prop's.** The sheet follows the 5-inch helix to the hub: 16.3 × 5.5 mm at 55°. `docs/reviews/prop-root-sheet.md` now measures the real HQProp 10x5x3: 21 × 4.5 mm at 21° there.

**Design and hand arithmetic only: no sim code, no test and no `drone.json` value changed.**

- **Branch:** `unity/physics/physics-integration-2--w27-pitch-design`, off the line at 3e3f14d3 (model 134, three blades). The stones (1.9b) and the wall (1.9c) are not on it: their laws are ported here from their branches' hands, and each port prints its check against them. 1.9b has since landed on the line as model 135, with the literals quoted here; the blade sheet is the same from model 126 on.
- **The hand numbers:** `python tools/flightbench/handcalc/w27_pitch.py` prints every number here (§10 holds its key lines). It reads `drone.json`, the root sheet's CSV block, `surfaces.json` and `physics_materials.json`.
- **Labels:** *published*, *measured* (the root sheet's chord and pitch, from photos), *estimated* (the root sheet's thickness), *derived* (worked here), *assumed*, *handed* (another unit's numbers, not re-measured).
- **Signs, used throughout.** A force on a blade has a part along the blade's motion (a drag is negative) and a part along the shaft (positive to the thrust's side). The chord line is pitched θ from the disc, its leading edge to the thrust's side. So the edgewise bending is made by f_t·cos θ + f_a·sin θ, and the flatwise by f_a·cos θ − f_t·sin θ.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| Sh | The sheet inboard of 45 mm | **take the root sheet's three columns at the 11 stations inside it; a model step of its own** | The root station goes from 16.3 × 5.54 mm at 55.0° to 21.1 × 4.46 mm at 20.9°. Its edgewise strength rises from 35.2 to 47.6 N·m, its flatwise one falls from 11.96 to 10.04 N·m. Past 45.6 mm the sheet stays the line's. |
| Fl | The flapping and the static fit | **every powered golden moves, a little** | The flapping reads the chord at 0.10–0.35 R: 16–23 mm becomes 20–29 mm. The fit that holds the tables' thrust and torque moves α_L0 from −7.37° to −7.05° and c_d0 from 0.066 to 0.0655. The inner 35 % of the radius carries 7.9 % of the elements' thrust on the line and 10.2 % after. The thrust and the torque themselves are the tables' and do not move. |
| M | Mass, pull, bearings | **stand** | Three blades and the hub weigh 23.63 g for the published 23.3 (+1.4 %; 22.79–24.48 over the thickness's band). A blade lost at its root pulls 244 N at 7,768 rpm (243 on the line). |
| T | The root's thickness | **a value and a bound; no draw** | 4.6 mm at 12 mm, 3.7–5.4. It is one mould's dimension, the same on every prop, so it is not a per-blade spread: the strength draw's ±12 % stays what it is. The flatwise strength at the root moves 0.69–1.35 with it; the least force in the disc that breaks a blade, 160–215 N. |
| X | Two moments on one section | **neither the larger nor the sum: the root of the squares** | A blade section has no corner. On the sheet's own thickness form the worst fibre under both moments is 1.06–1.36 of the larger share where a drag pulls it; the root of the squares gives 1.03–1.41. The larger alone is 6–36 % under that outline, the sum 17–47 % over it. |
| B | `Breaks` on the section's axes, the real root | **the line is 1.1 to 1.8 times too strong** | A held force in the disc at 124.1 mm breaks the blade at 190 N (160–215) where the line says 320 N. The line's sheet with the pitch alone said 129–133 N: the real root is half again stronger than that. Short loads (a rod, a twig, a stem) move 1.10–1.20; the slap not at all. |
| A | The carve's axial push | **judged, held by the blade's flap give** | The lower face's push is 3.1 times the drag at 0.9 R and flatwise. Bare, it breaks a blade on 10 mm of timber (1.32 of the strength). A blade bends away and rides on its tip along its own pitch: it then carries its own spring wound by that rise, 10–26 N. In soil the bearing is weaker than the spring and the bare push is the true one. |
| St | The stones (1.9b) | **do not move** | A stone's speed is its whole jump on any pitch, so the speed that breaks a blade stays 69.0–79.0 m/s. Shares move in the third decimal; a 3.5 mm stone's force-held shares by 0.01–0.04. |
| W | The wall (1.9c) | **shallow grazes fold as built; from 13 mm of bite they break** | Of 24 grazes, 11 flip from a fold to a break on the line's sheet and 3 on the real root (5 at its thinnest). After four passes of a wall at 10 m/s the blades end at 31–77 mm (17–51 mm with the face leaning the other way) where 1.9c leaves 17–34 mm. |
| Sf | The shafts the wall unit breaks | **the real root does not change it** | The shaft breaks under 1,953 N at the hub. A stub's crush is 11.0–12.3 kN on either sheet. The column a stub passes falls under the shaft's force from 26.7 mm out, for 31.6 mm on the line. The window narrows; it does not close. |
| G | Tip-in grinds | **no carve in a groove lands between the two laws** | Over 180 cells of five soils the largest share is 0.24 as built and 0.41 by the unit. A first pass into uncut soil breaks a blade from 5,100–6,800 rpm at 20 mm where the line needs 7,200–8,700 rpm. |
| L | A tipped landing at the idle | **blades whole** | Through uncut soil to 60 mm deep the unit reads 0.02–0.47 (0.58 at the thinnest root), the line 0.01–0.15. |
| R | A blade at rest pressed into soil | **nearly as built** | The resting pair already has the pitch at the station it loads. On the real root the least push falls by a fifth where the load sits mid-span (99 to 80 N at 117 mm). |
| U | The unit | **two model steps; the sheet first** | The sheet: data, the refit, the drawn blade's planform, every hand's literals re-pinned, every powered golden audited. The law: one switch, header tag 58, no format step, no golden expected to move. §7. |

**In short.** The pitch matters and the real root matters, and they pull opposite ways: the flatter root is weaker along the shaft and stronger in the disc than the sheet's. Judged on its own axes on the real root, a blade breaks at about 0.6 of the force the line asks, not at the 0.4 the pitch alone on the old root gave. Stones do not move, shallow wall grazes do not move, a milling rotor does not move. Deep wall bites, deep bites into timber and bark, and a rotor dropped into soil break blades sooner.

## 1. The sheet inboard of 45 mm

### 1.1 The stations (*measured* and *estimated*, from the root sheet; interpolated here)

The sheet keeps its 40 stations, 2.858 mm apart from 12.7 mm. Eleven lie inside the root sheet's last station (45 mm): 14.1 to 42.7 mm. Each takes the root sheet's chord, thickness and pitch, linear between its rows. The next station, 45.6 mm, and all beyond keep the line's values.

| r mm | Chord mm: line → real (±) | Thickness mm: line → real (low–high) | Pitch: line → real (±) |
|---|---|---|---|
| 14.13 | 16.32 → 21.12 (0.8) | 5.54 → 4.46 (3.70–5.19) | 55.0° → 20.9° (2.6) |
| 16.99 | 16.95 → 22.49 | 5.45 → 4.27 (3.70–4.90) | 50.0° → 21.7° (2.5) |
| 19.84 | 17.57 → 23.92 | 5.34 → 4.11 (3.61–4.62) | 45.5° → 22.9° (2.0) |
| 22.70 | 18.20 → 25.30 | 5.21 → 3.96 (3.58–4.35) | 41.7° → 24.2° |
| 25.56 | 18.84 → 26.49 | 5.06 → 3.82 (3.48–4.18) | 38.3° → 25.2° |
| 28.42 | 19.46 → 27.45 | 4.89 → 3.68 (3.38–4.08) | 35.4° → 26.0° |
| 31.27 | 20.09 → 28.23 | 4.69 → 3.55 (3.25–3.90) | 32.9° → 26.0° |
| 34.13 | 20.73 → 28.74 | 4.48 → 3.43 (3.13–3.67) | 30.6° → 26.0° |
| 36.99 | 21.36 → 28.98 | 4.24 → 3.32 (3.06–3.52) | 28.7° → 25.8° |
| 39.85 | 21.98 → 29.09 | 4.19 → 3.21 (3.00–3.41) | 26.9° → 25.5° |
| 42.70 | 22.61 → 29.05 | 4.27 → 3.09 (2.89–3.29) | 25.3° → 24.7° |
| 45.56 | 23.00, the line's | 4.30, the line's | 23.9°, the line's (the helix) |

- **The fill stays 0.685** at every station (*assumed*, as the sheet has it; the root sheet calls it a fair low value).
- **The lines themselves** are in §11, to seven decimals of a metre and six of a radian. `blade_sheet3.py --write` puts them in; nobody types them.
- **The first station stands for the root.** The blade leaves the hub at 9.0–10.5 mm (*measured*), and the sheet starts at 12.7 mm. By section alone a force at 124.1 mm breaks the blade at 218, 222 and 224 N in the disc at 10, 12 and 14.1 mm, and at 97 N along the shaft at all three. The 2–4 mm the sheet leaves out change the root by under 3 %.
- **The corner at the hub is not in it.** The root sheet sees no fillet over about 1 mm. Seen from above the chord there (20 mm) is as wide as the hub (18–21 mm), so edgewise there is hardly a shoulder. Flatwise the upper face runs flush into the hub and the lower face is not seen. No stress concentration is taken (*assumed*: 1; §9).

### 1.2 The join at 45 mm

Across 42.7 to 45.6 mm the chord steps from 29.0 to 23.0 mm and the thickness from 3.09 to 4.30 mm. The pitch does not step (24.7° to 23.9°; the root sheet reads 24.0° at 45 mm against the helix's 24.2°). The area goes from 61.5 to 67.8 mm², the edgewise strength from 62.4 to 54.4 N·m, the flatwise from 6.64 to 10.19 N·m.

- **The step is the line's outer sheet, not the root's.** The root sheet reads 29 mm of chord and 3.0 mm of thickness at 45 mm. The line's outer blade is 23 mm wide and 4.3 mm thick there: narrower and thicker, at one mass. That is the whole blade's chord, which this unit leaves (§8).
- **What it does.** The last measured station is the weakest flatwise one inboard of mid-span, so a held force in the disc breaks the blade there (190 N). On the real blade the sum by section alone falls slowly, from 224 N at the root station to 190 N at 42.7 mm, as the root sheet's own does (260 to 190 N: no station stands out). So the force is right, and the place is somewhere in the inner third, pinned to 42.7 mm by the join.

### 1.3 The height, a check against the root sheet's side view

T sees the root 8.2 ± 0.5 mm tall at 12 mm (*measured*). The section there as an ellipse stands 8.3 mm. The line's root station stands 16.5 mm against a hub 9.1 mm thick (*published*). `PropStrikes` carves by a rectangle's frontal height, c·sin θ + t·cos θ: 16.5 mm at the line's root station and 11.7 mm at the real one.

## 2. What reads those stations (*derived*)

### 2.1 The flapping's elements and the static fit

`DroneSpec.BuildFlapping` reads the chord at 19 stations (0.10 to 1.00 R) by `ChordAt`, and takes the 5-inch helix for the angle. `BuildInterference` reads the same chords. The fit (`blade_sheet3.py`) picks α_L0 and c_d0 so that these elements give the tables' static point, 18.97 N and κ 0.01787 m at 9,000 rpm.

| | The line's sheet | The real root's chord, the helix kept (**the unit**) | The real root's chord and its measured pitch |
|---|---|---|---|
| The chords read at 0.10–0.35 R, mm | 16.0, 17.4, 18.8, 20.2, 21.6, 22.9 | 20.4, 23.5, 26.4, 28.3, 29.0, 25.4 | the same |
| α_L0 | −7.368° (−0.1286 rad) | −7.047° (−0.1230 rad) | −7.576° (−0.1322 rad) |
| c_d0 | 0.0660 | 0.0655 | 0.0655 |
| The inner 35 % of the radius: of the thrust, of the torque | 7.9 %, 6.4 % | 10.2 %, 8.3 % | 6.1 %, 5.3 % |
| The thrust in a climb over its own at rest, J 0.1 / 0.2 / 0.3 | 0.9049 / 0.7963 / 0.6737 | 0.9016 / 0.7893 / 0.6623 | the same as the unit's |
| ∫c·(θ − α_L0)·x³, the pitch's flap moment | 1.1426 mm | 1.1416 mm (−0.1 %) | 1.1629 mm (+1.8 %) |

- **Without the refit** the new chords alone would give 19.33 N (+1.90 %) and κ +0.41 %. So the sheet and the fit move together, as `blade_sheet3.py --check` already demands.
- **The chord integrals** the flapping and the interference use rise by 10.9 % (∫c), 5.0 % (∫c·x), 2.1 % (∫c·x²) and 0.8 % (∫c·x³).
- **c_d0 needs a fourth decimal.** At `drone.json`'s three places, 0.065, κ reads 0.19 % low; at 0.0655 it is the tables'.
- **Does a powered golden move? Yes: every one that flies `drone.json`'s blade, in its bits.** The flapping's and the interference's chords at six of 19 stations, α_L0 and c_d0 all change, and they fly in every powered step. The kept audits that fly without `props.blade` read no chord from it. The thrust and the torque are the tables' and do not move, so the hover's speed, current and throttle keep their printed digits. What moves is the flapping's own small terms, by the integrals above.
- **The helix is kept inboard, and it is the wrong way round.** A wider chord at the helix's 45–64° adds lift the real root, washed out to 21–26°, does not have: the inner share rises to 10.2 % where the measured pitch would lower it to 6.1 %. The unit keeps the helix because the flapping's angle is by its own rule a fit and not a section's angle, and because the step then stays data only (§7). Reading the sheet's angles there belongs with the whole blade's chord (§8).

### 2.2 The damaged rotor's elements

`DamagedRotor` reads `section_angle_rad` itself, with the fit's α_L0 and c_d0. Its ratios are a damaged rotor's over the whole one's by the same elements, so they hardly move: a blade lost at its root keeps 0.7562 of the thrust on the line and 0.7582 after (torque 0.6546 and 0.6569); 12.7 mm off all three, 0.8363 and 0.8361. The whole rotor's own annular thrust goes from 17.31 to 16.90 N; nothing flies that number.

### 2.3 The blade as material

| | One blade | Three and the hub | Lost at its root | Its pull at 7,768 / 11,912 rpm | Upper bearing |
|---|---|---|---|---|---|
| The line's | 6.794 g | 23.30 g | 6.67 g at 55.0 mm, 0.3667 g·m | 243 / 571 N | 566 / 1,331 N |
| The real root | 6.903 g | 23.63 g (+1.4 %) | 6.78 g at 54.5 mm, 0.3693 g·m | 244 / 575 N | 570 / 1,341 N |
| At its thinnest | 6.625 g | 22.79 g (−2.2 %) | 6.52 g at 55.6 mm | 240 / 564 N | 560 / 1,316 N |
| At its thickest | 7.187 g | 24.48 g (+5.1 %) | 7.04 g at 53.4 mm | 249 / 586 N | 581 / 1,366 N |

- The prop is *published* at 23.3 g. The outer blade's thickness was scaled to make that with the line's root, so the taken root lands 1.4 % over and is left there: a scale on the outer blade to hide it would be a tuned constant.
- Three blades and the hub turn 7.484·10⁻⁵ kg·m² about the shaft (7.464·10⁻⁵ on the line). `rotor_inertia_kg_m2` is its own line, 8.0·10⁻⁵ ± 30 %, and does not move.
- The bearings' loads follow the pull: under 1 % up, against C0r 276 N.

### 2.4 The shaft's caps (`MotorShaft`)

- **The shaft itself** (*derived* from its *assumed* steel): it yields at 14.7 N·m and breaks at 31.3 N·m at the upper bearing, 16 mm under the hub. A side force at the hub of 920 N bends it; 1,953 N breaks it.
- **The blade's own bending it passes** is capped at the first station's flatwise strength: 11.96 N·m on the line, 10.04 on the real root (6.92–13.59).
- **The column a blade passes along its span** (π²·EI_f/4r² on the least EI_f to r, at rest): 6,274, 2,366 and 746 N at 20, 30 and 45 mm on the line; 3,878, 1,421 and 397 N on the real root. It falls under the force that breaks the shaft from 31.6 mm out on the line and from 26.7 mm on the real root (22.7–29.9 over the thickness's band).

### 2.5 The constants 1.9a built for the reach

| Station | a edgewise, m²/s | a flatwise | Z edgewise | Z flatwise | The shear wave across the chord, the thickness |
|---|---|---|---|---|---|
| 14.1 mm | 10.39 → 13.45 | 3.52 → 2.84 | 1.682 → 2.084 | 0.748 → 0.649 | 12.3 → 15.9 µs, 4.2 → 3.4 µs |
| 22.7 mm | 11.59 → 16.11 | 3.32 → 2.52 | 1.872 → 2.464 | 0.733 → 0.614 | 13.7 → 19.1 µs, 3.9 → 3.0 µs |
| 31.3 mm | 12.79 → 17.97 | 2.99 → 2.26 | 2.009 → 2.672 | 0.675 → 0.564 | 15.1 → 21.3 µs, 3.5 → 2.7 µs |
| 42.7 mm | 14.40 → 18.49 | 2.72 → 1.97 | 2.221 → 2.585 | 0.636 → 0.482 | 17.0 → 21.9 µs, 3.2 → 2.3 µs |

- **The taper a wave meets coming in.** From 45.6 mm to the root station a bending wave's moment was carried by Z as 0.738 edgewise and 1.154 flatwise; now 0.915 and 1.002. The line's root narrowed toward the hub and the real one does not, so an edgewise wave arrives at the root a quarter larger, onto a section 35 % stronger.
- **The reach's own time** from a strike at 124.1 mm to the root, π·L²/2a: 1.83 → 1.41 ms edgewise, 5.39 → 6.69 ms flatwise.

### 2.6 The first modes and the tip's springs (Euler; the stations' flexibility by sums, power iteration; at rest)

| | Flat blade, flatwise | Flat blade, edgewise | Pitched | The tip's spring at 124.1 mm, in the disc | Along the shaft (at 7,768 rpm) |
|---|---|---|---|---|---|
| The line's | 228 Hz | 932 Hz | 233 Hz | 4,921 N/m | 1,223 N/m (1,701) |
| The real root | 190 Hz | 1,209 Hz | 190 Hz | 5,905 N/m | 941 N/m (1,459) |
| At its thinnest | 166 Hz | 1,154 Hz | 166 Hz | 4,886 N/m | 809 N/m (1,349) |
| At its thickest | 212 Hz | 1,258 Hz | 212 Hz | 6,873 N/m | 1,054 N/m (1,554) |

- **The method's check:** the line's 228, 932 and 233 Hz and 4,921 N/m are the root review's own beam's 227, 932 (without shear) and 232 Hz and its sums' 4,914 N/m, by a different method.
- **The first flap mode falls to 190 Hz** (166–212) and the edgewise one rises to 1,209 Hz. `ContactSpec.FlapFrequency` flies 150 Hz (*assumed*), which makes k_f 1,370 N/m at the tip. It is not the unit's to change; the real root moves the sheet's own figure toward it.
- **1.9g's spring** (`w27-root.md`, not built) is this in-disc stiffness: 5,905 N/m where its note has 4,914. Its literals are redone on the real root when it is built.

### 2.7 The other readers

- **The resting blade** (`ContactModel`): its stiffness and its section's axes at the loaded station read the inner stations. A blade lying on its inner stations stands 11.7–15.7 mm tall where the line had 13.5–16.5 mm.
- **The stems and the leaves** (`PropStems`, `Heights`): the band a station sweeps is its frontal height, as above.
- **The lens's water** reads the station at 0.75 R: unmoved.
- **The log header** records the sheet's five columns, so every log's header carries the new values with no change of layout.
- **The drawn blade.** `tools/blender/tests/test_drone.py` holds the drawn planform to `chord_m` within 0.01 mm at every station. The D01 parameters' planform must take the eleven chords, and the drawn root its pitch: the asset artist's part of the sheet step (§7).

## 3. The thickness: a value, a bound, no draw

The root sheet *estimates* the root's greatest thickness: 4.6 mm at 12 mm, inside 3.7–5.4. No photo shows the section end-on. It is the weakest number here.

- **What it moves.** The flatwise strength goes with its square: 0.69 to 1.35 of the taken value at the root station, 0.87 to 1.13 at 42.7 mm. The edgewise strength goes with it: 0.83 to 1.16.
- **Is it the strength draw's?** No. `prop.blade_strength` draws each blade's strength once a flight, σ 5 %, held to ±12 %. As a thickness at one strength that is ±0.27 mm of 4.46. It stands for what differs from blade to blade: the plastic, its moisture, the moulding. One mould's props differ in thickness by the moulding's tolerance, about ±0.1 mm (*assumed*), which is ±4.5 % of the flatwise strength: inside the draw's σ already.
- **Is it a new draw?** No. The estimate's band is not a spread between props. Every prop from this mould has the same root. Drawing it would make one flight's props thin and the next flight's thick, which no real set of props is.
- **So:** the value taken is the root sheet's central column. Its bound is written beside it in `drone.json`'s note for `thickness_m`, and the inner stations are labelled the root sheet's estimate. Every verdict below that turns on it prints all three:

| The least held force at 124.1 mm that breaks a station | Thinnest | Taken | Thickest |
|---|---|---|---|
| in the disc (a drag) | 160 N at 14.1 mm | 190 N at 42.7 mm | 215 N at 42.7 mm |
| along the shaft | 67 N at 114.1 mm | 67 N at 114.1 mm | 67 N at 114.1 mm |

- **The pitch's and the chord's own errors** move the same 190 N to 178–205 N (pitch ±) and 185–196 N (chord ±).
- **What would settle it:** calipers on one prop's root. That is a question about the pilot's kit, not about physics, and it is the orchestrator's to ask at a gate or not. Nothing here waits on it.

## 4. The break test on the section's axes

### 4.1 Two moments on one section (*derived*; the thickness form *published*)

The review noted that the line breaks a station by the larger of its two shares, not their sum, and asked which is right by the stress at the section's corner.

**A blade section has no corner.** The sum is exact for a rectangle, whose far fibres for both bendings meet at its corners. A blade is thickest near where the edgewise bending is neutral, and its edges, where the edgewise stress is greatest, are thin. The fibre stress on the outline of the NACA four-digit thickness form (the form whose fill, 0.685, the sheet flies; centroid at 0.420 of the chord; no camber), each moment given as the share of its own limit, over the larger share:

| Flatwise share over the edgewise one | The outline, the edgewise bending pulling the nose | pulling the trailing edge | The larger | The root of the squares | The sum |
|---|---|---|---|---|---|
| 0.5 | 0.95 | 1.01 | 1.00 | 1.12 | 1.50 |
| 1.0 | 1.36 | 1.10 | 1.00 | 1.41 | 2.00 |
| 1.64 (the real root, a force in the disc) | 1.19 | 0.97 | 1.00 | 1.17 | 1.61 |
| 2.66 | 1.10 | 0.95 | 1.00 | 1.07 | 1.38 |
| 4.3 (42.7 mm) | 1.06 | 0.96 | 1.00 | 1.03 | 1.23 |

- **A drag pulls the nose's lower side.** It bends the blade back, which stretches the leading edge, and through the pitch to its upper side, which stretches the lower face. That is the outline's first column, and every strike is a drag.
- **The rule: the root of the squares.** It is exact for an ellipse, which is what the root sheet's fits take the section for. Against the thickness form it is within about 4 % for a drag wherever the flatwise share is the larger, and a force in the disc makes it the larger at every station (1.15 to 4.3 times, §4.2).
- **Where it is over:** when the edgewise bending pulls the trailing edge (the body driving a blade forward through soil) it reads 7–29 % high. Rare, and on the breaking side.
- **Camber** is not seen in any photo and is left out. It would put the edges' fibres off the flatwise neutral line.

### 4.2 The law (*derived*)

A caller gives `Breaks` the force's two parts in the rotor's axes with their signs, f_t along the blade's motion and f_a along the shaft, at r_c for τ. At station k, pitched θ_k (the sheet's angle, the blade's factory pitch and its set):

- **edgewise** b_e = |f_t·cos θ_k + f_a·sin θ_k| · min(arm, the edgewise reach);
- **flatwise** b_f = |f_a·cos θ_k − f_t·sin θ_k| · min(arm, the flatwise reach);
- **the share** √((b_e/M_e)² + (b_f/M_f)²), the strengths at the load's rate with the blade's drawn factor and the chord left, as now. The first station inward past 1 breaks, as now.

Nothing is drawn and no constant is new. `Worst`, which finds a flap set's station, takes the same flatwise part.

| A force in the disc at an arm | θ | c/t | M_e, N·m | M_f, N·m | Flatwise share over edgewise |
|---|---|---|---|---|---|
| 14.1 mm, the line's | 55.0° | 2.95 | 35.24 | 11.96 | 4.22 |
| 14.1 mm, the real root | 20.9° | 4.74 | 47.57 | 10.04 | 1.80 |
| 22.7 mm, the real root | 24.2° | 6.38 | 60.72 | 9.51 | 2.87 |
| 42.7 mm, the real root | 24.7° | 9.39 | 62.39 | 6.64 | 4.32 |
| 62.7 mm (both) | 17.9° | 5.65 | 43.19 | 7.65 | 1.82 |
| 108.4 mm (both) | 10.6° | 6.66 | 7.59 | 1.14 | 1.24 |

### 4.3 The least held force that breaks a station (*derived*)

| The force, at r | The line (its sheet, as built) | The line's sheet on its axes: larger, squares | The real root, as built | The real root on its axes: larger, squares (thin–thick) | The sum |
|---|---|---|---|---|---|
| in the disc, 124.1 mm | 320 N at 14.1 mm | 133, 129 N at 14.1 mm | 433 N at 14.1 mm | 195, **190 N** at 42.7 mm (160–215) | 159 N |
| in the disc, 109.9 mm | 368 N | 152, 148 N | 497 N | 237, **231 N** at 42.7 mm (184–260) | 189 N |
| in the disc, 87.0 mm | 484 N | 200, 195 N | 653 N | 346, **334 N** at 28.4 mm (242–383) | 249 N |
| along the shaft, 124.1 mm | 66 N at 114.1 mm | 67, 67 N | 66 N | 67, **67 N** at 114.1 mm | 65 N |
| along the shaft, 87.0 mm | 164 N at 14.1 mm | 209, 208 N at 37.0 mm | 138 N at 14.1 mm | 147, **147 N** at 14.1 mm (101–187) | 136 N |
| a drag with a third of it to the thrust's side, 124.1 mm | 208 N at 114.1 mm | 113, 113 N at 14.1 mm | 208 N | 119, **119 N** at 42.7 mm (97–133) | 107 N |
| the same to the other side | 208 N | 182, 166 N | 208 N | 433, **320 N** at 114.1 mm | 226 N |
| the lower face's push, normal to the chord, 117.0 mm | 107 N at 97.0 mm | 106, 106 N | 91 N at 42.7 mm | 92, **92 N** at 42.7 mm (68–105) | 90 N |

- **The line's 320 N and the pitch's 133 N are the review's** (320.5 and 132.7 N): the port's check.
- **The root sheet's own rough sum** (the flatwise share only, at 12 mm) gave 260 N in the disc and 100 N along the shaft for the real root. With both shares, every station and the real arm it is 190–224 N and 97 N at the root; along the shaft the blade's outer third goes first, at 67 N, on either sheet.
- **The signs count.** A push to the thrust's side adds to a drag's flatwise bending and takes from its edgewise one. The same push to the other side nearly cancels the flatwise bending: 119 N against 320 N.

### 4.4 Each caller (*derived*; the last column the least force that breaks a station, the line over the unit)

| Caller | What it gives `Breaks` now | The force's parts, with their signs | On the section | Its time | Line over unit |
|---|---|---|---|---|---|
| A resting blade (`RestDamage`) | the sizes of the pair's force along the loaded station's chord and across it, used at every station | f_t = Edge·cos θ_s − Flat·sin θ_s, f_a = Edge·sin θ_s + Flat·cos θ_s, the signs kept | exact at the loaded station already; inboard the twist between the two stations was missing (11° root to tip on the real root, 46° on the line's) | held | 0.9–1.3 (§6.5) |
| A carve, its drag | the drag's size against M_e | f_t = the pass's drag along its motion, negative (positive when the body drives the blade) | cos θ edgewise, sin θ flatwise | the whole arc, 2α/ω | 1.64 |
| A carve, its axial push | **nothing** | f_a to the thrust's side when the lower face leads, held by the flap give (§5) | flatwise | the same | §5 |
| The slap over a pitched face | the peak along the shaft against M_f | f_a = ± the peak, away from the face | cos θ flatwise, sin θ edgewise | a quarter of the tip's flap period | 0.99 |
| The crush past the tip, and the wall's break step (1.9c) | the sizes of the face's force along the blade's motion and along the shaft | f_t = F·ê_t and f_a = F·â of the face's push and its friction, the signs kept | both | the half-arc, α/ω, times the fold's share | 1.79–1.83 |
| The wall's flap limit (1.9c's `Flaps`) | a tip force along the shaft | f_a | through `Breaks` | held | 0.99 |
| The wall's rub (1.9c's `Wound`) | ½·F²·Σ arm²·Δx/EI edgewise at the drag that breaks a station edgewise | the same sum with the pitched section's give, cos²θ/EI_e + sin²θ/EI_f, at the drag that breaks by the rule | | | a softer blade winds up more before it lets go: 3.0–8.4 J a pass that breaks, for 2.3–5.1 J |
| A hard shape inside the rim (a rod, a branch, a wire) | the crush force against M_e | f_t = −F | both | the chord's crossing | 1.10–1.16 |
| A stone (1.9b's `Meet`) | the push against M_e, held to u·√(EI·ρA) by Z | f_t = −F; the speed's jump on both axes, u·cos θ_k·√(EI_e·ρA) by Z_e and u·sin θ_k·√(EI_f·ρA) by Z_f | both | the stone's own | 1.00 (§6.1) |
| A twig; a stem (`PropStems`) | the cut force against M_e | f_t = −F | both | its diameter over the speed | 1.17–1.20 |
| The plough (a held blade dragged through soil) | the sizes of the soil's force along the motion and along the shaft | the same two, signed: the face's pressure is normal to the chord | the face's push all flatwise (as built cos θ of it) | held | 1.68 for its drag |

The numbers behind the last column, a force in the disc:

| The load | r | τ | The line | The line's sheet on its axes | The real root on its axes |
|---|---|---|---|---|---|
| held: a plough's drag, a jam | 124.1 mm | held | 320 N | 129 N | 190 N at 42.7 mm |
| a carve 20 mm deep | 117.0 mm | 0.9–3.6 ms | 521–543 N | 210–219 N | 317–331 N at 42.7 mm |
| a rod or a branch at 0.9 R | 114.3 mm | 117 µs | 841 N | 460 N | 725 N at 17.0 mm |
| at 0.7 R | 88.9 mm | 190 µs | 1,199 N | 671 N | 1,038 N at 19.8 mm |
| at 0.5 R | 63.5 mm | 290 µs | 1,360 N | 777 N | 1,242 N at 14.1 mm |
| a twig at 0.9 R | 114.3 mm | 81 µs | 1,021 N | 559 N | 850 N at 39.8 mm |
| a stem at 0.5 R | 63.5 mm | 100 µs | 2,389 N | 1,364 N | 2,044 N at 25.6 mm |
| the slap at the tip, along the shaft | 127.0 mm | 1.56 ms | 21 N | 22 N | 22 N at 125.6 mm |
| a wall's rub with its normal's part, at its radius | 91.7 mm | 1.0 ms | 724 N | 271 N | 396 N at 28.4 mm |
| | 38.6 mm | 1.57 ms | 2,263 N | 847 N | 1,263 N at 14.1 mm |

Long loads reach the root over the whole arm, where the flatwise share is two to four times the edgewise: they move most. Short loads reach it flatwise over a shorter arm than edgewise, so the pitch costs them less.

## 5. The carve's axial push

### 5.1 The load (*derived*)

`PropStrikes` presses a carving blade's lower face along its normal at the face's crush strength and gives the body that push's part along the shaft. At 0.9 R (chord 10.83 mm at 10.04°, frontal height 3.46 mm) that is 3.09 times the drag, and the face's whole push is 3.14 times the drag. It is normal to the chord, so all of it bends the blade flatwise, where the section is 6.81 times weaker than edgewise. `Breaks` never sees it.

### 5.2 Bare, it over-breaks. What the blade's flap give does to it (*derived*)

The push exists only while the face cuts. A section whose own flatwise speed reaches u·sin θ moves along its own chord line: the face cuts nothing, the leading edge slits a kerf, and the push is gone. The face does not follow a blade that bends away: a soil or a timber that has yielded stays yielded.

So the blade and the face are in series, and the push is the lesser of two:

1. **the face's bearing** on the lower face, the bare push, at the carve's centroid;
2. **what it takes to make the blade ride its own pitch.** The tip is longest in the face, 2α of its turn, and must rise r_tip·2α·tan θ along the shaft. The blade carries its own spring along the shaft at the tip, wound by that rise: k_a·r_tip·2α·tan θ, **at the tip**. k_a is the pitched blade's give from the sheet, Σ arm²·(sin²θ/EI_e + cos²θ/EI_f)·Δx, with the turning blade's tension on that shape (786 N/m at the idle to 1,173 N/m at 7,768 rpm). Under it lies the jump: a section thrown to u·sin θ at once is bent flatwise by u·sin θ·√(EI_f·ρA), carried inboard by Z_f. The sheet's strength is reached at 40.2 m/s of that speed on either axis, and a blade's tip makes 2–16 m/s of it.

**The rule:** at station k the push's flatwise moment is min(bare·cos θ_k·(r_c − x), max(held·cos θ_k·(r_tip − x), the jump's)), each arm at most its reach, added to the drag's flatwise part with its sign. The drag stays the pass's own.

A whole frontal band carved in one pass, the real root, shares of the strength at the pass's rate:

| The face | rpm | Bite | Drag | Bare push | The tip's spring, rise, held push | As built | The drag on its axes | With the bare push | **With the held push** |
|---|---|---|---|---|---|---|---|---|---|
| timber (4.1 MPa) | 7,768 | 3 mm | 20 N | 28 N | 1,173 N/m, 8.9 mm, 10.4 N | 0.04 | 0.07 | 0.39 | **0.24** |
| timber | 7,768 | 10 mm | 124 N | 181 N | 1,173 N/m, 16.3 mm, 19.2 N | 0.24 | 0.40 | 1.32: breaks at 117.0 mm | **0.54** |
| timber | 4,516 | 20 mm | 244 N | 554 N | 911 N/m, 23.3 mm, 21.2 N | 0.46 | 0.76 | 3.23: breaks | **0.91** |
| timber | 1,094 | 40 mm | 519 N | 1,515 N | 786 N/m, 33.4 mm, 26.2 N | 0.94 | 1.48: breaks at 42.7 mm | 6.91: breaks | **1.07: breaks at 45.6 mm** |
| bark (8 MPa) | 7,768 | 10 mm | 236 N | 354 N | 19.2 N | 0.46 | 0.76 | 2.57: breaks | **0.90** |
| bark | 4,516 | 20 mm | 469 N | 1,080 N | 21.2 N | 0.89 | 1.46: breaks | 6.29: breaks | **1.03: breaks at 45.6 mm** |
| deadwood (2 MPa) | 4,516 | 20 mm | 154 N | 270 N | 21.2 N | 0.29 | 0.48 | 1.61: breaks | **0.63** |
| dirt track (154 kPa) | 4,516 | 20 mm | 217 N | 20.8 N | 21.2 N | 0.41 | 0.68 | 0.81 | **0.81** |
| dirt track | 1,094 | 40 mm | 49 N | 57 N | 26.2 N | 0.09 | 0.14 | 0.48 | **0.35** |
| dry crust (103 kPa) | 4,516 | 20 mm | 195 N | 13.9 N | 21.2 N | 0.37 | 0.61 | 0.70 | **0.70** |

- **In timber, bark and deadwood the ride governs.** The bare push is 28 to 2,955 N where the blade carries 10 to 26 N. Bare, every bite of 10 mm into timber breaks the blade; held, a 10 mm bite at the hover's speed loads it to 0.54.
- **In soil the bearing governs** except deep at the idle: a soil's 5–154 kPa is less than the blade's spring asks, so the face yields and the bare push is the true load.
- **Most of what moves is the drag on its axes,** not the push: 0.24 to 0.40 on that timber bite before the push adds 0.14.

### 5.3 The same passes flown by hand (*derived*)

The flat blade's flatwise bending, 40 lumped masses on the real root's sections, clamped, explicit. Each station past the face is pressed along its normal by at most the face's strength over its chord, for as long as it is inside the face and its own flatwise speed is under u·sin θ. No drag.

| The face | rpm | Bite | The beam: worst flatwise share, where | The face's mean push | The law at that station: the spring's share, the jump's | The beam over the law |
|---|---|---|---|---|---|---|
| timber | 7,768 | 3 mm | 0.27 at 122.7 mm | 9.7 N | 0.20, 0.11 | 1.33 |
| timber | 7,768 | 10 mm | 0.34 at 111.3 mm | 17.0 N | 0.21, 0.12 | 1.58 |
| timber | 4,516 | 20 mm | 0.21 at 105.6 mm | 11.5 N | 0.21, 0.10 | 1.00 |
| timber | 1,094 | 20 mm | 0.28 at 102.7 mm | 13.1 N | 0.19, 0.02 | 1.47 |
| timber | 1,094 | 40 mm | 0.43 at 85.6 mm | 35.6 N | 0.21, 0.02 | 1.99 |
| dirt track | 4,516 | 20 mm | 0.17 at 14.1 mm | 9.3 N | the bare push governs: 0.13 | 1.27 |
| dirt track | 1,094 | 40 mm | 0.29 at 42.7 mm | 24.4 N | 0.21, 0.02 | 1.39 |

- **The blade rides.** The beam's mean push on 10 mm of timber is 17 N where the bare push is 181 N, and the law's held push is 19 N.
- **The law is the low side, by up to two.** The beam's worst share is 1.0 to 2.0 times the law's. It is the overshoot of a load put on at once, which 1.9a's law leaves out for every caller (`w27-strikes.md` §11: up to twice). A blade held up along a length and not at a point adds to it. Neither is built here.
- **Timber and bark are the same beam:** the face's strength no longer enters once the blade rides.

### 5.4 What the unit does not change

- **The body's push and the rotor's work stay the carve's.** A blade that rides sweeps its edge's kerf, t·cos θ of the band's height: 45 % at 0.9 R. `PropStrikes` charges the rotor the whole band and gives the body the bare push. So in timber, bark and deadwood the drag the unit judges, and the push the body feels, are a riding blade's upper figures. That is the carve's energy law, a unit of its own (§9).
- **The plough** (a held blade the body drags through soil) keeps its bare push. It is held: the body's travel winds the blade's spring up to the soil's bearing within centimetres, and then the bearing is the load.

## 6. What moves, by hand

### 6.1 The stones (1.9b, *handed* and ported; its tests' literals)

The port prints 1.9b's own literals on the line's sheet: 0.83, 0.83, 0.80, 0.75 and 0.56 at 5,315 rpm, breaks at 117.0, 114.1, 108.4 and 94.1 mm at 7,768 rpm, and least speeds of 69.0, 79.0 and 78.5 m/s (60.5, 69.5 and 69.0 on the weakest blade).

- **The speed's limit does not move.** Edgewise and flatwise a section is bent to its strength at one speed, 69.2 m/s at a stone's rate. A jump of u in the disc is u·cos θ edgewise and u·sin θ flatwise, and the root of their squares is u/69.2 on any pitch. With the larger-share rule it would have been cos θ of that: a rule that made a stone weaker on a steeper blade.
- **An 11 mm stone:** every share and every break of the table above is the same to two decimals (1.08 becomes 1.09, 0.81 becomes 0.82). The least speeds are the same to 0.5 m/s at all three radii, on the mean and the weakest blade.
- **A 3.5 mm stone** is held by its force, not its speed, so the pitch adds its flatwise part: 0.56, 0.41 and 0.22 at 120.9, 118.0 and 112.3 mm at 5,315 rpm become 0.57, 0.43 and 0.26. At 7,768 rpm it chips the apex as before (1.34 and 1.35).
- **A mid-span hit carried inboard to the root's stations** (11 mm at 11,912 rpm, met at 53.5 to 87.0 mm): 1.05–1.15 as built, 0.96–1.05 on the real root. The real root is wider there than the line's, so the taper that carried a wave's moment onto narrower sections is gone. `StoneTests.AStubHitMidSpanBreaksWhereItIsHit`'s far-inboard case moves with the sheet.

### 6.2 The wall (1.9c, *handed* and ported)

The port prints 1.9c's own hand on the line's sheet: grazes of 3, 5, 8, 13 and 20 mm at 4,516 rpm fold to 111.3, 108.4, 99.9, 91.3 and 79.9 mm, and the wall at 10 m/s leaves 105.6, 34.1, 31.3 and 17.0 mm.

**A graze, the rim p into masonry, sin β 0.05, a whole blade.** The face's normal has a small part along the shaft, to the thrust's side or the other by how the face leans; both are given. In brackets the break step's share.

| rpm | p | 1.9c as built | The line's sheet on its axes: thrust's side / other | The real root: thrust's side / other |
|---|---|---|---|---|
| 4,516 | 1 mm | ride (0.09) | ride (0.21) / ride (0.19) | ride (0.18) / ride (0.11) |
| 4,516 | 3 mm | fold to 111.3 mm (0.31) | fold (0.81) / fold (0.73) | fold to 111.3 mm (0.59) / fold (0.41) |
| 4,516 | 5 mm | fold to 108.4 mm (0.27) | fold (0.70) / fold (0.63) | fold to 108.4 mm (0.53) / fold (0.37) |
| 4,516 | 8 mm | fold to 99.9 mm (0.48) | **break at 19.8 mm** / **break at 17.0 mm** | fold to 99.9 mm (0.82) / fold (0.57) |
| 4,516 | 13 mm | fold to 91.3 mm (0.72) | **break at 39.8 mm** / **break at 28.4 mm** | **break at 42.7 mm** (1.11) / fold to 91.3 mm (0.78) |
| 4,516 | 20 mm | fold to 79.9 mm (0.95) | **break at 48.4 mm** / **break at 39.8 mm** | **break at 48.4 mm** (1.05) / fold to 79.9 mm (0.98) |
| 7,768 | 3 mm | fold to 111.3 mm (0.41) | **break at 14.1 mm** / fold (0.92) | fold to 111.3 mm (0.68) / fold (0.48) |
| 7,768 | 8 mm | fold to 102.7 mm (0.63) | **break at 34.1 mm** / **break at 22.7 mm** | fold to 102.7 mm (0.94) / fold (0.67) |
| 7,768 | 13 mm | fold to 94.1 mm (0.95) | **break at 82.7 mm** / **break at 37.0 mm** | **break at 82.7 mm** (1.01) / fold to 94.1 mm (0.91) |
| 7,768 | 20 mm | break at 19.8 mm (1.05) | break at 85.6 mm / break at 45.6 mm | break at 85.6 mm (1.06) / break at 45.6 mm (1.01) |

- **On the line's sheet the review's finding stands and is larger with the squares' rule:** 11 of 24 grazes flip from a fold to a break, from 3 mm of bite, 14–83 mm from the hub.
- **On the real root 3 of 24 flip, from 13 mm of bite,** and only where the face leans to the thrust's side (5 at the thinnest root, 3 at the thickest). Grazes of 3 to 8 mm fold as 1.9c built them: 0.53–0.94 of the strength where the line reads 0.27–0.63.
- **A deep bite breaks further out.** The 20 mm bite at the hover's speed breaks at 46–86 mm, not 19.8 mm: the first station inward that fails is now an outer one, flatwise.
- **A pass that breaks costs the rotor more:** 3.0–8.4 J where 1.9c has 2.3–5.1 J, by the rub until the softer pitched blade lets go.

**10 m/s into masonry at 7,300 rpm** (the faces of `fb --strike-one wall 10 1`: 119.9, 91.7, 64.3, 38.6 and 15.4 mm; blade after blade):

| | Pass 1 | Pass 2 | Pass 3 | Pass 4 | Pass 5 | Thrust left |
|---|---|---|---|---|---|---|
| 1.9c as built | fold to 105.6 mm | break at 34.1 mm | break at 31.3 mm | break at 17.0 mm | fold to 14.1 mm | 0.01 |
| The real root on its axes, the thrust's side | break at 42.7 mm | break at 77.0 mm | break at 51.3 mm | break at 31.3 mm | fold to 14.1 mm | 0.04 |
| The other side | fold to 105.6 mm | break at 51.3 mm | break at 42.7 mm | break at 17.0 mm | fold to 14.1 mm | 0.02 |

The rotor is stubs either way. After the first four passes the blades end at 31–77 mm by the unit (17–51 mm on the other side) for 1.9c's 17–34 mm: each blade lets go at the first section that fails, and that is now further out.

### 6.3 The stubs at the hub and the shafts (*derived*)

The wall unit's review counted 85 of 100 hard hits that lose a prop by a broken shaft (40 on the line before it), and its builder named the cause: stubs at the hub crush at 12–15 kN against a rigid hub. Does the real root change that?

| A stub's tip, the face at | Crush: line, real (thin–thick) | The column it passes its hub: line, real | The push at which the face's rub breaks the stub at its root, on its axes: line, real |
|---|---|---|---|
| 21.3 mm, 19.3 mm | 11.4, 11.9 kN (10.5–13.4) | 6,972 N, 4,393 N | 7.9 kN, 13.8 kN |
| 24.1 mm, 22.1 mm | 11.5, 12.2 kN | 5,147 N, 3,230 N | 5.1 kN, 8.9 kN |
| 27.0 mm, 25.0 mm | 11.6, 12.3 kN | 3,879 N, 2,433 N | 3.8 kN, 6.5 kN |
| 32.7 mm, 30.7 mm | 11.4, 12.1 kN | 2,278 N, 1,469 N | 2.5 kN, 4.3 kN |
| 38.4 mm, 36.4 mm | 11.0, 11.7 kN | 1,360 N, 965 N | 1.8 kN, 3.2 kN |

- **No.** The shaft breaks at 1,953 N at the hub (§2.4). A stub's crush is its section's area, which the real root leaves within 7 %. The column a stub can pass is 0.6 of the line's, and still over the shaft's force for every face inside 26.7 mm (31.6 mm on the line). The real root is stronger in the disc, so the rub breaks a stub at its root only at pushes of 3–14 kN, later than on the line's sheet.
- **The window narrows.** The motor's bell is 18.6 mm in radius (`drone.json`'s 37.2 mm motor, *published*) and meets the same wall. Between it and the column's reach lie 8 mm of approach on the real root for 13 mm on the line. The count should fall and not vanish; the proof's 100 hits say by how much.
- **What would change it** is the hub's give: the shaft's and the arm's, as the wall's builder said. Not this unit.
- **Not in the law:** a stub shorter than its chord shears before it bends, at about 70 MPa (*assumed*, 0.55 of the plastic's *published* stress at break) over its section, 4.7 kN. That too is over the shaft's force.

### 6.4 Tip-in grinds, soil by soil (*derived*)

**A milling rotor in its groove** carves only what the sink brought in since the last pass. Over 36 cells a soil (3,070, 5,315 and 7,768 rpm; 10, 20 and 40 mm deep; fed at 0.025 to 1 m/s), with the band's whole height taken over the rim's chord, an upper figure:

| Soil | At 5,315 rpm, 20 mm, fed at 0.1 m/s: drag, bare push | The largest share over the 36 cells, as built | By the unit | Carves that hold as built and break by the unit |
|---|---|---|---|---|
| dry crust | 7.5 N, 0.39 N | 0.22 | 0.36 | 0 |
| meadow sod | 6.1 N, 0.12 N | 0.18 | 0.29 | 0 |
| dirt track | 8.3 N, 0.58 N | 0.24 | 0.41 | 0 |
| yard litter | 7.9 N, 0.29 N | 0.23 | 0.38 | 0 |
| crater spoil | 5.6 N, 0.02 N | 0.17 | 0.26 | 0 |

**No carve of a milling rotor lands between the old breaking force and the new one.** A groove's passes carry newtons; the blade breaks at hundreds.

**A first pass into uncut soil** carves the whole band at once, and most of its drag is the soil it flings. The rotor's speed from which that breaks a blade, as built → by the unit:

| Soil | 5 mm deep | 10 mm | 20 mm | 40 mm |
|---|---|---|---|---|
| dry crust | 24,800 → 19,000 rpm | 12,800 → 9,700 | 7,500 → 5,600 | 5,000 → 3,500 |
| meadow sod | 27,300 → 20,900 | 14,100 → 10,800 | 8,300 → 6,400 | 5,600 → 4,300 |
| dirt track | 23,600 → 18,000 | 12,100 → 9,100 | 7,200 → 5,100 | 4,700 → 3,300 |
| crater spoil | 28,600 → 21,900 | 14,700 → 11,300 | 8,700 → 6,800 | 5,800 → 4,600 |

- The drag that breaks is 524–582 N as built and 279–363 N by the unit.
- **This is where a grind changes.** A disc dropped 20 mm into soil at the hover's speed held as built on sod and crater spoil and broke on dry crust and the track; by the unit it breaks on all four. It is the upturned drone's entry (`HeatTests.UpsideDownOnTheGroundWithThrottleTheMotorsFailOneAfterAnother`), which the proof re-reads.

### 6.5 A tipped landing at the idle, and a blade at rest

**At the idle** (1,094 rpm, the tip at 14.5 m/s) a blade passes 55 times a second, so at 1 m/s of sink each pass meets 18 mm of uncut soil: the whole band.

| Soil | Depth | Drag | Bare push | Held push | As built | The unit (thin–thick) |
|---|---|---|---|---|---|---|
| meadow sod | 20 / 60 mm | 10.6 / 45.5 N | 4.2 / 21.5 N | 18.3 / 32.6 N | 0.02 / 0.07 | 0.06 / 0.22 (0.31–0.19) |
| dry crust | 20 / 60 mm | 15.6 / 71.7 N | 13.9 / 71.6 N | 18.3 / 32.6 N | 0.03 / 0.12 | 0.15 / 0.43 (0.52–0.40) |
| dirt track | 20 / 60 mm | 19.0 / 89.5 N | 20.8 / 107.4 N | 18.3 / 32.6 N | 0.04 / 0.15 | 0.20 / 0.47 (0.58–0.44) |

- **Blades whole,** on every soil, to 60 mm deep, at the thinnest root. The unit reads three to five times the line because the push is now judged, and it is still under 0.6.
- **The slap of a tip over asphalt** is along the shaft and lands on the outermost stations: 0.07, 0.20 and 0.41 at a flatwise approach of 1, 3 and 6 m/s as built, and 0.07, 0.20 and 0.40 by the unit. The root is not where it loads.
- **Stones** at 14.5 m/s are a fifth of the speed that breaks a blade (§6.1).

**A blade at rest pressed into soil** (`RestDamage`, held). The ground's push along the shaft with half of it as friction against a slide:

| The push at | As built | The unit, the line's sheet | The unit, the real root (thin–thick) |
|---|---|---|---|
| 124.1 mm | 61.6 N at 114.1 mm | 61.3 N | 61.3 N at 114.1 mm (56.5–61.3) |
| 117.0 mm | 98.9 N at 97.0 mm | 97.8 N | 80.0 N at 42.7 mm (60.4–90.7) |
| 100.0 mm | 129.0 N at 14.1 mm | 130.1 N at 37.0 mm | 103.7 N at 42.7 mm (72.4–117.6) |
| 75.0 mm | 179.2 N at 14.1 mm | 196.6 N | 148.2 N at 14.1 mm (102.1–196.3) |
| 50.0 mm | 299.4 N at 14.1 mm | 333.6 N | 251.5 N at 14.1 mm (173.3–340.5) |

- **The law hardly moves it** (the middle column): the pair already resolves its force at the loaded station.
- **The real root lowers it by 16–20 %** where the load sits inboard of the tip, because the real root is the weaker one along the shaft.
- **What a soil can press on a blade lying in it** (its bearing over the lower face from r_in to the tip): on the dirt track 28, 75 and 152 N from 107, 87 and 60 mm, which is 0.29, 0.66 and 1.13 of the strength by the unit (0.26, 0.58 and 0.99 as built). On dry crust 0.19, 0.44 and 0.75; on sod 0.06, 0.13 and 0.23. A blade buried over half its length in the hardest soil and pressed to that soil's bearing is at its strength on either law.

### 6.6 The line's own hands on the proposed sheet (*derived*)

The line's hand scripts were run twice in a scratch copy of what they read: on `drone.json` as it is, and with §11's lines and the refit in it (`w27_pitch.py --hands`; the tree itself is not touched). Their printed numbers are what the tests pin, so the lines that move are the sheet step's re-pinning.

| The hand | Lines that move | Where |
|---|---|---|
| `blade_sheet3.py` | 24 of 35 | all five sections: the fit, the climb's ratios, the damaged rotor, the blade's mass, the pressed disc |
| `w27_strikes.py` (the line's, before 1.9b and 1.9c) | 72 of 260 | the sections (4 of 21), the reach (5 of 19), the strike kinds (7 of 15), the stones (25 of 86), the wall (14 of 37), the column (17 of 24); the rate and the ESC, none |
| `w27_grinding.py` | 2 of 276 | |
| `w27_dirt.py` | 1 of 304 | |
| `w27_root.py` | 72 of 145 | its sheet, and its law's tables and literals (1.9g, not built) |

- **The column (1.9f):** the whole blade's Euler load goes from 31.2 to 30.7 N, and with the tip at 124.1 mm from 60.6 to 56.0 N; the fold's work to the break there from 0.72 to 1.02 J. `ColumnTests` is re-pinned.
- **The wall on the line's own law:** the second pass of the 10 m/s hit breaks at 19.8 mm for 34.1 mm, and the 20 mm graze at 7,768 rpm folds to 82.7 mm where it broke at 19.8 mm. The real root alone, edgewise only, is that much stronger.
- **A cross-check of §2.6:** the root review's own beam, on the proposed sheet, gives the flat blade 189 Hz flatwise and 1,208 Hz edgewise without shear: this note's 190 and 1,209 Hz by another method. The Rayleigh figures `w27-strikes.md` quotes go from 276 and 1,086 Hz to 225 and 1,447 Hz.

## 7. The unit: 1.9h, in two model steps

**Why two.** The sheet moves every powered golden by small amounts through the flapping. The law moves no golden (none holds a hard strike: 1.9a's finding, and 1.9b's and 1.9c's) and many strike literals. In one step an audit could not say which of the two moved a number.

| Step | Files (its fence) | Waits on | Model, tag, format |
|---|---|---|---|
| **1.9h-1 The real root** | `tools/flightbench/handcalc/blade_sheet3.py` (reads the root sheet's CSV block; `--write` and `--check` hold the three columns inboard of 45 mm, α_L0 and c_d0 to four places), its test, `assets-src/drone/drone.json` (written by it; the notes of the five lines), the D01 parameters' planform and `tools/blender/tests/test_drone.py` (the asset artist), every test that pins a hand's literal on the blade (re-pinned from the hands re-run: §6.6), `Log/LogFormat.cs` (the model line), the goldens' pins, `known-red.txt` (its lines) | nothing in `PropStrikes.cs`; the asset artist's planform. It meets 1.9b and 1.9c only in their tests' literals: whichever lands second re-runs the hands | model +1; **no tag** (the header already records the sheet's columns and the fit); no format step |
| **1.9h-2 The section's axes** | `Contact/PropStrikes.cs` (`Breaks`, `Worst`, each caller's signed parts, the carve's push, `Meet`'s two caps, `Wound`, the pitched give and its tension built once in the constructor), `Contact/PropStems.cs` (one call), `Contact/ContactSpec.cs` (the switch `SectionAxes`), `Log/LogHeader.cs` (tag 58), `Log/LogFormat.cs`, `Tests/PitchTests.cs` (new), `Tests/StoneTests.cs`, `Tests/WallTests.cs`, `Tests/StrikeReachTests.cs` (their literals), `known-red.txt` | **1.9h-1**, **1.9b** and **1.9c** (all three edit `PropStrikes.cs`) | model +1; **header tag 58** (the switch); no format step: a break is logged as now |

**The known-wrong.** `ContactSpec.SectionAxes` off flies the line's law. With it off and the line's blade put back (a test helper that restores the eleven stations of the three columns and the fit's two numbers, their literals printed by the hand's section 1), every strike flight is the line's bit for bit. The sheet step being data only is what makes that possible.

**Tests** (`PitchTests`, literals from the hand's section 7):

- `TheSheetsRootIsTheMeasuredOne`: 21.122 × 4.4581 mm at 20.855° at 14.1 mm, 27.446 × 3.6792 mm at 26.000° at 28.4 mm, 29.046 × 3.0918 mm at 24.689° at 42.7 mm; one blade 6.903 g; M_e 47.571 and M_f 10.0402 N·m at the root station (the line's 35.243 and 11.9590).
- `AForceIsJudgedOnTheSectionsAxes`: a held drag at 124.1 mm breaks at 190.3 N at 42.7 mm (the known-wrong 320.5 N at 14.1 mm; the law off on the real root 432.6 N); a push along the shaft there at 66.8 N at 114.1 mm (65.8 N); a drag at 87.0 mm at 333.6 N at 28.4 mm (483.6 N at 14.1 mm).
- `TwoMomentsJoinAsTheRootOfTheirSquares`: 100 N in the disc at 124.1 mm loads the root station 0.2160 edgewise and 0.3899 flatwise, 0.4458 of its strength.
- `TheSignsCount`: a 100 N drag with 50 N along the shaft to the thrust's side, 0.1749 and 0.9017, 0.9185; to the other side, 0.2572 and 0.1218, 0.2846.
- `ACarvesPushIsHeldByTheBladesFlap`: 10 mm of timber at 7,768 rpm, drag 124.29 N at 122.0 mm, bare push 181.26 N, the tip's spring 1,172.9 N/m, its rise 16.333 mm, held 19.157 N: 0.5383 (the drag alone 0.4024; bare, 1.3221 and a break at 117.0 mm). 3 mm of timber: 0.2427. 10 mm of bark: 0.8998. The dirt track 40 mm deep at the idle: 0.3453 (bare 0.4816).
- `AStonesSpeedIsItsWholeJump`: 11 mm at 118.0 mm, 0.8310 at 5,315 rpm (the known-wrong 0.8311) and 1.2277 with a break at 114.1 mm at 7,768 rpm; at 78.0 mm, 0.8156 (0.8148).
- `AGrazeOnTheRealRoot`: at 4,516 rpm a 3 mm bite folds to 111.3 mm with the break step at 0.5946 (the known-wrong 0.3100), 8 mm folds to 99.9 mm at 0.8200 (0.4768), 13 mm breaks at 42.7 mm at 1.1062 (the known-wrong folds to 91.3 mm at 0.7199).
- The header's entry 58; a strike flight replayed bit for bit at 0 B a step; the switch-off probe against the line.

**`fb` proof, before and after each step:**

- `--golden`: at the sheet step every powered case moves and is audited; at the law step none.
- `--aero-validation prop` and `motor-prop`: unmoved at both (the tables).
- `--blade-break`: the thrust a root break keeps (0.7562 → 0.7582 by hand) and its pull (243 → 244 N), at the sheet step only.
- The wall: `--strike-one wall 10 1` (the stubs' lengths), `--strike-rates`, `--damage`, and the 100 hard hits with the shafts counted.
- Tip-in grinds: `--grind tip-in 3 --seconds 10` on dry crust, sod and the dirt track, the stones counted by what they did, the first break's time and the blades' lengths.
- The upturned drone's readings at sticks 0.30, 0.45 and 0.60.
- `--bench` on the contacts' cost: the law takes a sine and a cosine a station in each `Breaks`.

**What a golden audit will meet.**

- **At the sheet step:** the hash of every powered golden that flies `drone.json`'s blade. The cause is the flapping's and the interference's chords at 0.10–0.35 R, α_L0 and c_d0 (§2.1). Expected sizes: the flapping's chord integrals +0.8 to +10.9 %, its pitch moment −0.1 %, the thrust in a climb −0.003 to −0.011 of its ratio; the hover's speed, current and throttle unmoved; the free-body cases unmoved. Then every test that pins a blade number from a hand: §6.6 counts them.
- **At the law step:** no golden. The strike tests' literals and the `fb` tables above.

**Its size.** The sheet step is small in code (the tool and its test) and wide in pins. The law step is `Breaks` and `Worst` (about 30 lines), ten call sites, the carve's push (about 25 lines and two arrays), `Meet`'s caps, `Wound`, a switch and nine tests.

**Before the pilot's build:** both steps. Without the sheet the law is wrong the other way (129 N where the real root holds 190 N); without the law the sheet makes the blade stronger still (433 N).

## 8. Out of scope, named

- **The root's dynamic break after a tip strike, and the reach at mid-span** (unit 1.9g, `w27-root.md` and its review; after the build). Its spring and its literals are redone on the real root: the tip's stiffness in the disc is 5,905 N/m for its 4,914.
- **The whole blade's chord and the maker's thrust table.** The root sheet reads about 29 mm at the widest for `drone.json`'s 23 mm, and the sim reads about 7 % and 13 % over the maker's thrust at two speeds. A propulsion check of those would have to:
  1. read the blade's planform and thickness past 45 mm by the root sheet's method, put them in the sheet at the published 23.3 g, and let the flapping read the sheet's angles in place of the helix inboard (§2.1);
  2. refit α_L0 and c_d0, re-run `fb --aero-validation prop` and `motor-prop` with their hold-out, and decide between the two published thrust sources by the air each was measured in;
  3. audit every powered golden, and re-pin the strikes' outer stations, which are 4.3 mm thick at 45 mm where the blade is 3.0 mm.
- **Which mould the drone carries.** This is the present mould. The older one's root is narrower (14 mm seen from above for 18 at 10 mm): taken as fading to the same at 45 mm (*assumed*), the least force in the disc at 124.1 mm falls from 190 to 170 N and the force along the shaft stays 67 N.

## 9. Assumptions, and what is not built

**Assumed** (each named where it is used):

- **The root's thickness,** 4.6 mm at 12 mm inside 3.7–5.4 (*estimated* by the root sheet); the fill 0.685 and the form 0.7 at the root as everywhere.
- **No stress concentration at the hub's corner.** The fillet is under about 1 mm and the lower face unseen. A shoulder's factor there would lower the root's flatwise strength; short-glass nylon is not very notch sensitive in one slow bend. Not known, not taken.
- **The section as an ellipse** for the rule; no camber.
- **The sheet's angles in the blade's give** (the carve's spring), without a blade's own pitch set or its worn chord.
- **A face that yields and does not follow,** and a blade elastic to its break.
- **The moulding's tolerance,** ±0.1 mm on the root's thickness.
- **A short stub's shear strength,** 0.55 of the stress at break in tension.

**Not built, with its size:**

- **The overshoot of a load put on at once,** and a blade held up along a length: the beam is 1.0–2.0 times the carve's held push (§5.3). 1.9a's own gap, for every caller.
- **The carve's work and drag when the blade rides** (§5.4): the kerf's 45 % of the band at 0.9 R, in timber, bark and deadwood. The rotor's energy and the body's push in those faces are upper figures until it is. A unit of the carve's.
- **The flapping on the sheet's angles** (§2.1): the inner 35 % carries 10.2 % of the elements' thrust where the measured pitch gives 6.1 %.
- **`MotorShaft`'s cap on the blade's own bending:** the first station's flatwise strength alone. On its axes it would be a few per cent more.
- **A stub's shear** (§6.3), and the hub's give.
- **`ContactSpec.FlapFrequency`,** 150 Hz flown where the real root's sections give 190 Hz (166–212).
- **The edgewise bending pulling the trailing edge:** the rule reads up to 29 % high there (§4.1).

## 10. Sources and proof

- **Published:** Abbott and von Doenhoff, Theory of Wing Sections, 1959 (the four-digit thickness form's ordinates, as `drone.json`'s fill cites it); HQProp's MacroQuad 10x5x3 page (23.3 g, the hub), as the root sheet cites it; BASF's Ultramid A3WG6 sheet (as `drone.json` cites it); biaxial bending of a beam's section (any strength-of-materials text; the ellipse's and the rectangle's rules are worked here).
- **Measured and estimated:** `docs/reviews/prop-root-sheet.md` (the chord and the pitch *measured* from photos, the thickness *estimated*), read through its CSV block.
- **Handed, not re-measured:** 1.9b's and 1.9c's laws from their branches' hands (`origin/unity/physics/physics-integration-2--w27-stones` and `--w27-wall`), the wall unit's count of broken shafts, and the root review's 320 and 133 N.
- **Not found:** a published thickness, section or fillet of this prop's root (the root sheet's own finding).

```
python tools/flightbench/handcalc/w27_pitch.py     # exit 0; key lines:
  w27 pitch by hand: drone.json's props.blade (40 stations, R 127 mm, 3 blades), the root sheet's 12 stations to 45 mm; form 0.7, σ_f 205 MPa, E 6.5 GPa
  14.13 |  16.32  21.12 ±0.8        |  5.54  4.46 3.70–5.19          |  55.0  20.9 ±2.6      | 0.339 0.211    |  16.5  11.7
  42.70 |  22.61  29.05 ±0.8        |  4.27  3.09 2.89–3.29          |  25.3  24.7 ±2.0      | 0.189 0.106    |  13.5  14.9
  the join: across 42.7 to 45.6 mm the chord steps 29.0 to 23.0 mm, the thickness 3.09 to 4.30 mm, the pitch 24.7 to 23.9°, the area 61.5 to 67.8 mm², M_e 62.4 to 54.4 N·m, M_f 6.64 to 10.19 N·m
  the real root's chord, the helix kept (the unit: the flapping reads the chord by ChordAt and keeps its helix):
  fitted α_L0 -7.047° (-0.12300 rad), c_d0 0.0655; the inner 35 % of the radius carries 10.2 % of the thrust and 8.3 % of the torque; of ∫c·θ·x² 13.9 %, of ∫c·x 18.4 %, of ∫c·x³ 3.14 %
  with the line's α_L0 -0.1286 and c_d0 0.066 kept: 19.33 N (+1.90 %), κ 0.01794 m (+0.41 %); refitted and rounded as drone.json holds them: -0.123 rad, 0.065: 18.97 N, κ 0.01784 m (-0.19 %); c_d0 to four places, 0.0655: κ 0.01787 m
  the real root: one blade 6.903 g, three and the hub 23.63 g (+1.4 %); about the shaft 2.490e-05 kg·m² a blade; lost at its root 6.78 g at 54.5 mm, first moment 0.3693 g·m: pull 244 N at 7768 rpm (upper bearing 570 N, lower 326 N), 575 N at 11912 rpm (upper bearing 1341 N, lower 766 N)
  2.4 The shaft (MotorShaft): yield 14.7 N·m, ultimate 31.3 N·m at the upper bearing: a side force at the hub of 920 N bends it, 1953 N breaks it
  the real root: the column at rest falls under the force that breaks the shaft from 26.7 mm out
  the real root: flat blade flatwise 190 Hz, edgewise 1209 Hz; pitched 190 Hz; at 124.1 mm the pitched blade's spring in the disc 5905 N/m, along the shaft 941 N/m (at 7,768 rpm 1459); ContactSpec's 150 Hz makes k_f 1372 N/m at the tip
  in the disc (a drag)  : 160 (14.1 mm) / 190 (42.7 mm) / 215 (42.7 mm)
  1.00                      | 1.095                                1.357            | 1.000  | 1.260 | 1.414   | 2.000
  1.64                      | 0.966                                1.188            | 1.000  | 1.070 | 1.171   | 1.610
  in the disc (a drag)                            124.1 |   320 (14.1 mm) |   133 (14.1 mm) |   129 (14.1 mm) |   433 (14.1 mm) |   195 (42.7 mm) |   190 (42.7 mm) (160–215) | 159
  along the shaft                                 124.1 |    66 (114.1 mm) |    67 (114.1 mm) |    67 (114.1 mm) |    66 (114.1 mm) |    67 (114.1 mm) |    67 (114.1 mm) (67–67) | 65
  a drag and a third of it to the thrust's side   124.1 |   208 (114.1 mm) |   113 (14.1 mm) |   113 (14.1 mm) |   208 (114.1 mm) |   119 (42.7 mm) |   119 (42.7 mm) (97–133) | 107
  held: a plough's drag, a jam                124.1     held |     320 (14.1 mm) |     129 (14.1 mm) |     190 (42.7 mm)   line/unit ×1.68
  a rod or a branch at 0.9 R                  114.3   117 µs |     841 (14.1 mm) |     460 (14.1 mm) |     725 (17.0 mm)   line/unit ×1.16
  timber        7768     10    |  0.98  124.3 |     181.3   |   1173   16.3     19.2                   |   16.1   |  0.24          |  0.40                |  1.32 117.0 mm     |  0.54
  timber        7768     10    | 0.34 at 111.3 mm,    17.0 N,   14.0 mm                                        | 0.21, 0.12                       | ×1.58
  the beam over the law where the ride governs: ×1.00 to ×1.99; in soil, where the bare push does: ×1.03 to ×2.46
  dirt_track   over 36 cells (3,070, 5,315 and 7,768 rpm; 10, 20 and 40 mm; 0.025 to 1 m/s): the largest share as built 0.242, by the unit 0.411; carves that hold as built and break by the unit: 0
  dirt_track  : 5 mm 23618 → 18004 (527 → 307 N); 10 mm 12140 → 9120 (524 → 296 N); 20 mm 7156 → 5143 (535 → 279 N); 40 mm 4731 → 3271 (578 → 286 N)
  7768 rpm  118.0 mm   96.0 m/s | breaks at 114.1 mm, 1.23 | breaks at 114.1 mm, 1.23 | breaks at 114.1 mm, 1.23
  118 mm: as built 79.0 (69.5); on the axes, the line's sheet 79.0 (69.5); the real root 79.0 (69.5)
  4516 rpm   13 mm,   753 N |  fold   91.3  4.27 J (0.72) | break   39.8  4.02 J (1.10) | break   28.4  4.48 J (1.03) | break   42.7  3.97 J (1.11) |  fold   91.3  4.27 J (0.78)
  grazes that fold or ride as built and break on the axes, the real root: 3 of 24, from 13 mm of bite, breaking 42.7–82.7 mm from the hub
  the real root on its axes     : break 42.7 mm 4.07 J; break 77.0 mm 7.56 J; break 51.3 mm 5.64 J; break 31.3 mm 3.09 J; fold 14.1 mm 1.35 J; the elements' thrust left 0.04
  24.1   22.1             |  11511   5147  12657 /   5099                         |  12165   3230  17085 /   8860 (10974–13357)
  dirt_track      60    |  17.7   89.5     107.4        32.6     | 0.146                             | 0.474 (holds) (0.58–0.44)
  117.0 |   98.9 (97.0 mm)                                                        |   97.8 (97.0 mm)                                        |   80.0 (42.7 mm) (60.4–90.7)
  AForceIsJudgedOnTheSectionsAxes, a drag at 124.1 mm: breaks at 190.3 N at 42.7 mm; the known-wrong 320.5 N at 14.1 mm; the law off on the real root 432.6 N at 14.1 mm
  ACarvesPushIsHeldByTheBladesFlap, timber 10 mm at 7768 rpm: drag 124.29 N at 122.0 mm, bare push 181.26 N, the tip's spring 1172.9 N/m, its rise 16.333 mm, held 19.157 N, jump 16.129 m/s: share 0.5383; the drag alone 0.4024; with the bare push 1.3221 breaks at 117.0 mm
```

## 11. Proposed lines, task rows and spec scenarios (text only; nothing here is edited)

### `drone.json`, `props.blade` (the first eleven entries of each column; the rest as they are; written by `blade_sheet3.py --write`)

```
chord_m[0:11] = [0.0211225, 0.0224931, 0.0239219, 0.0253039, 0.0264863, 0.0274457, 0.0282293, 0.0287436, 0.0289795, 0.0290939, 0.0290459]
thickness_m[0:11] = [0.0044581, 0.0042676, 0.0041078, 0.0039649, 0.0038221, 0.0036792, 0.003549, 0.0034347, 0.0033205, 0.0032062, 0.0030919]
section_angle_rad[0:11] = [0.363985, 0.378075, 0.400062, 0.422959, 0.439583, 0.453786, 0.453786, 0.453786, 0.450315, 0.445327, 0.430902]
thickness_m at its least[0:11] = [0.0037, 0.0037, 0.0036078, 0.0035766, 0.0034814, 0.0033792, 0.003249, 0.0031347, 0.0030602, 0.0030031, 0.0028919]
thickness_m at its most[0:11] = [0.0051871, 0.0049014, 0.0046156, 0.0043533, 0.0041814, 0.0040792, 0.0038981, 0.0036695, 0.0035205, 0.0034062, 0.0032919]
"zero_lift_angle_rad": -0.123
"profile_drag": 0.0655
```

The notes to go with them: `chord_m` and `section_angle_rad` inboard of 45 mm *measured* (`docs/reviews/prop-root-sheet.md`, ±0.8 mm and ±2.0–2.6°), the helix from 45.6 mm out; `thickness_m` inboard of 45 mm the root sheet's *estimate*, 4.6 mm at 12 mm inside 3.7–5.4, with the two bounding columns of the hand's section 1; three blades and the hub 23.63 g against the published 23.3.

### Task rows (for `tasks.md`)

```
  - [ ] **1.9h-1 [physics-engineer, asset-artist] The real root.** Runs beside 1.9b and 1.9c (no line of `PropStrikes.cs`).
    - `props.blade` inboard of 45 mm takes the root sheet's chord, thickness and pitch at its eleven stations; α_L0 and c_d0 refitted to the tables' static point (−0.123 rad, 0.0655); the drawn blade's planform follows.
    - **Files:** `tools/flightbench/handcalc/blade_sheet3.py` and its test, `assets-src/drone/drone.json` (by `--write`), the D01 parameters' planform and `tools/blender/tests/test_drone.py`, the tests that pin a hand's blade literal, `Log/LogFormat.cs`, the goldens' pins.
    - **Proof:** `blade_sheet3.py --check`; the hands re-run and their tests re-pinned (`w27_pitch.py` section 8 counts the lines); `fb --golden` audited case by case (every powered case moves: the flapping's chords and the fit); `fb --aero-validation prop` and `motor-prop` unmoved; `fb --blade-break` re-read.
  - [ ] **1.9h-2 [physics-engineer] The break test on the section's axes.** After 1.9h-1, 1.9b and 1.9c.
    - `Breaks` and `Worst` take a force's parts along the blade's motion and along the shaft with their signs, resolve them on each station's pitched axes and join the two shares as the root of their squares; a carve's axial push is judged, the lesser of the face's bearing and the blade's own spring wound by its tip's rise along its pitch; a stone's speed is capped on both axes; the wall's rub winds the pitched blade.
    - **Files:** `Contact/PropStrikes.cs`, `Contact/PropStems.cs` (one call), `Contact/ContactSpec.cs` (`SectionAxes`), `Log/LogHeader.cs` (tag 58), `Log/LogFormat.cs`, `Tests/PitchTests.cs` (new), `Tests/StoneTests.cs`, `Tests/WallTests.cs`, `Tests/StrikeReachTests.cs`.
    - **Proof:** `PitchTests` on the hand's literals (`w27_pitch.py` section 7) and the known-wrong fails them; with the switch off and the line's blade the strike flights are the line's bit for bit; `fb --strike-one wall 10 1`, `--strike-rates`, `--damage` and the 100 hard hits with the shafts counted; `fb --grind tip-in` on dry crust, sod and the dirt track; the upturned drone's readings; `fb --golden` unmoved.
```

### Spec scenarios (for `specs/pilot-flight-w27/spec.md`)

```
### Requirement: A blade is judged on its sections' own axes, on the prop's measured root

#### Scenario: The sheet's root is the measured one
- **WHEN** the blade sheet is read
- **THEN** its root station is 21.12 × 4.46 mm pitched 20.9°, its stations to 42.7 mm are the root sheet's, three blades and the hub weigh 23.63 g, and the flapping's elements still give the tables' 18.97 N and κ 0.01787 m at 9,000 rpm

#### Scenario: A force in the disc bends a pitched section both ways
- **WHEN** a held force in the disc acts at 124.1 mm
- **THEN** the blade breaks at 190 N at 42.7 mm, its flatwise and edgewise shares joined as the root of their squares. With the law off it holds to 433 N, and the line's sheet and law hold to 320 N, which is the known-wrong

#### Scenario: The signs of a force's two parts count
- **WHEN** a 100 N drag at 124.1 mm comes with 50 N along the shaft
- **THEN** the root station carries 0.92 of its strength when the push is to the thrust's side and 0.28 when it is to the other

#### Scenario: A carving blade rides its own pitch
- **WHEN** a blade takes a 10 mm bite of timber at 7,768 rpm
- **THEN** it carries its drag and 19 N of push at its tip, 0.54 of its strength, and holds. Judged with the face's bare push, 181 N, it would break at 117.0 mm

#### Scenario: A stone's speed is its whole jump on any pitch
- **WHEN** an 11 mm stone is met at 118.0 mm at 5,315 and at 7,768 rpm
- **THEN** the blade holds at 0.83 and breaks at 114.1 mm at 1.23, as before the law

#### Scenario: A graze on the real root
- **WHEN** a whole blade's rim bites 3, 8 and 13 mm into masonry at 4,516 rpm, the face leaning to the thrust's side
- **THEN** it folds to 111.3 and 99.9 mm and, at 13 mm, breaks at 42.7 mm
```
