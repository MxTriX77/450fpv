# W27: the blade's pitch in the break test, on the prop as measured (`w27-pilot-flight` 1.9h)

Two things made this note necessary.

1. **The break test ignores the blade's pitch.** `PropStrikes.Breaks` puts a force in the rotor's disc against a section's edgewise strength alone and a force along the shaft against its flatwise strength alone. A pitched section takes part of each the other way. The review of `w27-root.md` found it caller by caller.
2. **The sim's blade was not the prop's.** Models 126 to 137 flew letter T's edge-on reading: 23 mm at its widest, a pointed tip, the 5-inch helix to the hub (16.3 × 5.5 mm at 55°). `docs/reviews/prop-root-sheet.md` measures the real HQProp 10x5x3 from hub to tip: 29 mm at its widest, a blunt tip, 21 × 4.5 mm at 21° at the root.

**Where it stands.** Both steps are built. **1.9h-1** puts the whole measured blade in `drone.json` and the flapping on its angles (§1 to §3, §7). **1.9h-2** judges a break on the section's own axes (§4, §5), behind `ContactSpec.SectionAxes`. "As built" in this note is the law of models 126 to 140, now the known-wrong.

- **The hand numbers:** `python tools/flightbench/handcalc/w27_pitch.py` prints every number here, `blade_sheet3.py` the sheet, its fit and its mass, and `w27_strikes.py` the strike tests' literals on the sections' axes. They read `drone.json`, the reference sheet's CSV block, `surfaces.json` and `physics_materials.json`.
- **"The old sheet"** is model 126's blade, kept in `blade_sheet3.py` (`letter_t`) and in `GoldenFlights.WithModel126sBlade`.
- **Numbers in [..] are the bound's:** the same blade with its mass closed at a section fill of 0.75 in place of 0.685 (§3).
- **Rewritten on the whole blade** after the design's review. The first version measured only the 11 stations inboard of 45 mm; its numbers are in this file's history.
- **Labels:** *published*, *measured* (the reference's chord and pitch, from photos), *estimated* (its thickness), *derived* (worked here), *assumed*, *handed* (another unit's or the review's numbers, not re-measured).
- **Signs, used throughout.** A force on a blade has a part along the blade's motion (a drag is negative) and a part along the shaft (positive to the thrust's side). The chord line is pitched θ from the disc, its leading edge to the thrust's side. So the edgewise bending is made by f_t·cos θ + f_a·sin θ, and the flatwise by f_a·cos θ − f_t·sin θ.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| Sh | The sheet | **the reference's columns at all 40 stations** (built, 1.9h-1) | No join at 45 mm. The root station goes from 16.3 × 5.54 mm at 55.0° to 21.1 × 4.46 mm at 20.9°; the widest chord from 23 to 29.1 mm; the last station from 3.5 × 0.49 to 7.7 × 1.01 mm. |
| Fl | The flapping and the static fit | **it reads the sheet's own angles, refitted** (built, 1.9h-1); every powered golden moves | α_L0 −3.16° and c_d0 0.0520 (−7.37° and 0.066). The chord's integrals rise by 26–27 %, the Lock number by 33 %, the pitch's flap moment by 13 %. Thrust and torque are the tables' and do not move. |
| M | Mass, pull, bearings | **closed at the published 23.3 g** | The thickness past 45 mm is the reference's times 1.026, with the 0.96 g of root inside the first span counted. A blade lost at its root pulls 228 N at 7,768 rpm [219] (243 before). |
| T | What the sheet does not know | **values and bounds; no draw** | The fill the mass leaves open moves the force in the disc from 189 to 134 N. The root's thickness, the pitch's band and the corner at the hub are printed beside it (§3). |
| X | Two moments on one section | **the root of the squares** | It is within 2 % of the fully plastic section (*handed*), which is the strength the sheet carries. Against first yield it is 2–34 % on the strong side under a drag, the more the section is cambered: a bound for a cold, dry or fast break. |
| B | `Breaks` on the section's axes | **built, 1.9h-2: the law before it was 1.3 to 2.5 times too strong on this blade** | A held force in the disc at 124.1 mm breaks it at 189 N at 71.3 mm [134]; before, it held to 433 N. The two steps have to land together in the pilot's build. |
| A | The carve's axial push | **judged, held by the blade's flap give; a blade rides where its whole flatwise load passes what the ride takes, and its drag then lies along its chord** | Bare, the push breaks a blade on 10 mm of timber (1.60 of the strength). Riding it carries 0.34. The design let the push alone decide: in soil at speed that read up to 12 times what a blade flown by hand carries (§5.3). |
| St | The stones (1.9b) | **the law's step does not move them; the sheet's does** | An 11 mm stone at 5,315 rpm loads the blade 0.89, 0.89 and 0.82 where it was 0.83, 0.83 and 0.80. A 3.5 mm stone no longer takes the apex: the tip is blunt. |
| W | The wall (1.9c) | **a graze cuts the tip from a shallower bite** | As built, 1 mm of masonry at the hover's speed folds the tip to 114.1 mm where the old sheet's pointed apex rode over it. On the axes 14 of 24 grazes break it: every one where the face leans to the thrust's side. |
| Sf | The shafts the wall unit breaks | **the measured blade does not change it** | A stub's crush is 11–12 kN on either sheet, against 1,953 N that breaks the shaft. |
| G | Tip-in grinds | **no carve in a groove lands between the two laws** | Over 180 cells of five soils the largest share is 0.27 as built on the old sheet and 0.44 by the unit. |
| L | A tipped landing at the idle | **blades whole** | Through uncut soil to 60 mm deep the unit reads 0.04–0.28 [0.06–0.26]. |
| R | A blade at rest pressed into soil | **weaker where the load sits mid-span** | The least push falls from 98.9 to 63.7 N at 117 mm [44.7]: the outer blade is thinner. |

**In short.** The measured blade is wider and thinner than the one the sim flew. It is a third stronger in the disc at the hub, 0.57 to 0.79 as strong flatwise from 60 to 106 mm, and blunt at the tip, where the old apex was a tenth as strong. Judged on its own axes it breaks in its outer half, at about 0.6 of the force the old line asked.

## 1. The sheet (built, 1.9h-1)

### 1.1 The stations

The sheet keeps its 40 stations, 2.858 mm apart from 12.7 mm. Each takes the reference's chord and pitch (*measured*) and thickness (*estimated*), linear between its rows. `blade_sheet3.py --write` puts them in `drone.json` with their notes; nobody types them.

| r mm | Chord mm: old → measured (±) | Thickness mm: old → taken [bound] (the reference's low–high) | Pitch: old → measured (±) | M_e, N·m | M_f, N·m |
|---|---|---|---|---|---|
| 14.13 | 16.32 → 21.12 (0.8) | 5.54 → 4.46 [4.46] (3.70–5.19) | 55.0° → 20.9° (2.6) | 35.2 → 47.6 | 11.96 → 10.04 [10.04] |
| 28.42 | 19.46 → 27.45 | 4.89 → 3.68 [3.68] (3.38–4.08) | 35.4° → 26.0° (2.0) | 44.3 → 66.3 | 11.13 → 8.89 [8.89] |
| 45.56 | 23.00 → 28.97 | 4.30 → 3.06 [2.56] (2.78–3.20) | 23.9° → 23.9° (2.1) | 54.4 → 61.4 | 10.19 → 6.49 [4.55] |
| 62.71 | 21.69 → 26.50 | 3.84 → 2.61 [2.19] (2.05–3.15) | 17.9° → 20.7° (3.0) | 43.2 → 43.9 | 7.65 → 4.32 [3.03] |
| 79.85 | 18.38 → 22.54 | 3.07 → 2.21 [1.85] (1.60–2.90) | 14.2° → 17.0° | 24.8 → 26.8 | 4.14 → 2.63 [1.84] |
| 97.00 | 15.32 → 18.18 (0.7) | 2.40 → 1.86 [1.55] (1.30–2.52) | 11.8° → 14.3° | 13.5 → 14.7 | 2.12 → 1.50 [1.05] |
| 114.14 | 10.83 → 13.66 | 1.59 → 1.52 [1.27] (1.09–2.00) | 10.0° → 11.8° | 4.46 → 6.77 | 0.66 → 0.75 [0.53] |
| 119.86 | 8.71 → 12.14 (0.8) | 1.25 → 1.36 [1.14] (0.91–1.81) | 9.6° → 11.2° | 2.27 → 4.79 | 0.33 → 0.54 [0.38] |
| 125.57 | 3.47 → 7.73 | 0.49 → 1.01 [0.84] (0.60–1.50) | 9.1° → 10.9° | 0.14 → 1.44 | 0.02 → 0.19 [0.13] |

### 1.2 The mass

- **One factor closes it.** The reference's root rows, to 45 mm, are held and the thickness past them is taken times **1.0256**, so that three blades, their roots and the hub weigh the *published* 23.3 g at a fill of 0.685.
- **The root inside the first span counts.** The blade leaves the hub at 9.0 mm and the sheet starts at 12.7. The 3.7 mm between weigh 0.96 g a prop and were in nobody's mass. `drone.json` carries them as `root_mass_kg`, in the prop's mass and nowhere else. Left out, the factor would be 1.117 and the outer blade 19 % too strong flatwise.
- **The factor changes at a station,** 45.56 mm, by 2.6 % of the thickness (14 % on the bound).

### 1.3 The root

- **The first station stands for it.** By section alone a force at 124.1 mm breaks the blade at 218, 222 and 224 N in the disc at 10, 12 and 14.1 mm, and at 97 N along the shaft at all three.
- **The height checks against T:** 8.2 ± 0.5 mm at 12 mm (*measured*), 8.3 mm for the section as an ellipse. `PropStrikes` carves by a rectangle's frontal height, c·sin θ + t·cos θ: 11.7 mm at the root station (16.5 on the old sheet).
- **The corner at the hub** is not in the sheet; §3 carries its bound.

## 2. What reads the sheet (*derived*)

### 2.1 The flapping's elements and the static fit

`DroneSpec.BuildFlapping` reads the chord and, since 1.9h-1, the sheet's own angles at 19 stations (0.10 to 1.00 R). `BuildInterference` reads the same chords. The fit (`blade_sheet3.py`) picks α_L0 and c_d0 so that these elements give the tables' static point, 18.97 N and κ 0.01787 m at 9,000 rpm.

| | The old sheet on the helix | The measured chord, the helix kept | The measured chord and pitch (**flown**) |
|---|---|---|---|
| α_L0 | −7.37° (−0.1286 rad) | −4.88° | **−3.16°** (−0.0552 rad) |
| c_d0 | 0.0660 | 0.0520 | **0.0520** |
| The inner 35 % of the radius: of the thrust, of the torque | 7.9 %, 6.4 % | 8.9 %, 7.3 % | 3.3 %, 3.1 % |
| The thrust in a climb over its own at rest, J 0.1 / 0.2 / 0.3 | 0.905 / 0.796 / 0.674 | 0.889 / 0.762 / 0.619 | the same |
| ∫c·(θ − α_L0)·x³, the pitch's flap moment | 1.143 mm | 1.268 mm | 1.294 mm (×1.13) |

- **The chord's integrals** ∫c·xⁿ rise ×1.274, 1.260, 1.261 and 1.270 for n of 0 to 3, and the Lock number ×1.33, the blade being 4.5 % lighter about the hub.
- **What it does to a rotor** (`blade_sheet3.py`'s formulas on a step of the powered golden, 827 rad/s in 6.5 m/s of wind across the disc): the moment that tilts the disc away from the wind ×1.28, the dissymmetry's roll ×1.03, the thrust gained by the edgewise flow 6.8 % for 6.0 %.
- **An ordinary section now.** The zero-lift angle no longer hides a missing pitch: −3.2° stands at the edge of the −1 to −3° that UIUC's ordinary 10-inch props need by the same sum.
- **The climb's fall-off is further from the props' table,** 0.681 at J 0.258 for its 0.803 (0.727 on the old sheet). The sim flies the table there. The elements' own curve enters only as the ratio of edgewise to axial flow. The sections' polars are `w26-aero-validation` 1.5's.
- **The switch:** `RotorFlappingSpec.OnTheHelix` puts the 5-inch helix back, and `SheetAngles` in the log's header says which flew.

### 2.2 The damaged rotor's elements

`DamagedRotor` reads the same angles and fit. A blade lost at its root keeps 0.769 of the thrust and 0.666 of the torque (0.756 and 0.655 before); 12.7 mm off all three, 0.8375 (0.8363).

### 2.3 The blade as material

| | One blade and its root | About the hub | Lost at its root | Its pull at 7,768 / 11,912 rpm | Upper bearing |
|---|---|---|---|---|---|
| The old sheet | 6.794 g | 2.48·10⁻⁵ kg·m² | 6.67 g at 55.0 mm, 0.3667 g·m | 243 / 571 N | 566 / 1,331 N |
| The measured blade | 6.473 + 0.320 g | 2.37·10⁻⁵ | 6.35 g at 54.4 mm, 0.3452 g·m | 228 / 537 N | 533 / 1,253 N |
| The bound, a fill of 0.75 | 6.443 + 0.351 g | 2.22·10⁻⁵ | 6.31 g at 52.4 mm, 0.3305 g·m | 219 / 514 N | 510 / 1,200 N |

Three blades and the hub turn 7.13·10⁻⁵ kg·m² about the shaft (7.46). `rotor_inertia_kg_m2` is its own line, 8.0·10⁻⁵ ± 30 %, and does not move.

### 2.4 The shaft's caps (`MotorShaft`)

- **The shaft itself** (*derived* from its *assumed* steel): a side force at the hub of 920 N bends it; 1,953 N breaks it.
- **The blade's own bending it passes** is capped at the first station's flatwise strength: 11.96 N·m on the old sheet, 10.04 now (6.92–13.59 over the root's band).
- **The column a blade passes along its span** (π²·EI_f/4r² on the least EI_f to r, at rest): 6,274, 2,366 and 746 N at 20, 30 and 45 mm on the old sheet; 3,878, 1,421 and 397 N now. It falls under the force that breaks the shaft from 31.6 mm out, now 26.7.

### 2.5 The constants 1.9a built for the reach

| Station | a edgewise, m²/s | a flatwise | Z edgewise | Z flatwise | The shear wave across the chord, the thickness |
|---|---|---|---|---|---|
| 14.1 mm | 10.39 → 13.45 | 3.52 → 2.84 | 1.682 → 2.084 | 0.748 → 0.649 | 12.3 → 15.9 µs, 4.2 → 3.4 µs |
| 42.7 mm | 14.40 → 18.49 | 2.72 → 1.97 | 2.221 → 2.585 | 0.636 → 0.482 | 17.0 → 21.9 µs, 3.2 → 2.3 µs |
| 62.7 mm | 13.81 → 16.87 | 2.44 → 1.66 | 1.999 → 2.118 | 0.546 → 0.373 | 16.3 → 20.0 µs, 2.9 → 2.0 µs |
| 85.6 mm | 11.11 → 13.41 | 1.82 → 1.33 | 1.314 → 1.422 | 0.338 → 0.252 | 13.1 → 15.9 µs, 2.2 → 1.6 µs |
| 114.1 mm | 6.90 → 8.70 | 1.01 → 0.96 | 0.540 → 0.705 | 0.128 → 0.135 | 8.2 → 10.3 µs, 1.2 → 1.1 µs |

- **The taper a wave meets coming in,** Z at the root over Z at 117.0 mm: edgewise 3.71 → 3.24, flatwise 7.01 → 5.18.
- **The reach's own time** from a strike at 124.1 mm to the root, π·L²/2a: 1.83 → 1.41 ms edgewise, 5.39 → 6.69 ms flatwise.

### 2.6 The first modes and the tip's springs (Euler; the stations' flexibility by sums, power iteration; at rest)

| | Flat blade, flatwise | Flat blade, edgewise | The tip's spring at 124.1 mm, in the disc | Along the shaft (at 7,768 rpm) |
|---|---|---|---|---|
| The old sheet | 228 Hz | 932 Hz | 4,921 N/m | 1,223 N/m (1,701) |
| The measured blade | 163 Hz | 1,239 Hz | 4,003 N/m | 607 N/m (1,187) |
| The bound, a fill of 0.75 | 148 Hz | 1,264 Hz | 2,911 N/m | 404 N/m (937) |

- **The first flap mode falls to 163 Hz** (148–171 over the fill's and the root's bounds). `ContactSpec.FlapFrequency` and `RotorFlappingSpec.BendingFrequency` fly 150 Hz (*assumed*): inside that range now, so neither is changed here.
- **An open mismatch, for the flapping's owner:** 150 Hz is not settled, it stands for want of the pair it belongs to. The strikes read the frequency with the blade's rigid flap mass, k_f = I_b·ω₀²/R², and at 150 Hz that spring is already 1,306 N/m at the tip where the sheet's own is 607 at rest. A clamped blade bends mostly at its end, so its first mode moves less mass than I_b/R². Raising the frequency alone to the sheet's 163 Hz would make the spring 1,542 N/m, further off. The frequency and the mass have to be drawn from the sheet together. The value is also the flapping's (`RotorFlappingSpec.BendingFrequency`, which `DroneSpec.BuildContacts` hands to the strikes), so the change moves every powered golden: a unit of its own.
- **1.9g's spring** (`w27-root.md`, not built) is this in-disc stiffness: 4,003 N/m where its note has 4,914.

### 2.7 The other readers

- **The resting blade** (`ContactModel`): its stiffness, its section's axes at the loaded station, and its shapes' thickness and rest speed. The outermost segment's is 1.0 mm thick at the tip for 0.5.
- **The stems and the leaves** (`PropStems`, `Heights`): the band a station sweeps is its frontal height, 4.3 mm at 114 mm for 3.5.
- **The grinds:** the taller band carves a quarter more soil 20 mm deep (0.578 cm³ a millimetre of sink for 0.462), so a milling rotor turns slower on more current.
- **The lens's water** reads the station at 0.75 R.
- **The log header** records the sheet's five columns; entry 60 adds the flapping's switch and the root's mass.
- **The drawn blade** follows `chord_m` within 0.01 mm at every station (`tools/blender/tests/test_drone.py`): the asset artist's unit.

## 3. What the sheet does not know: values and bounds, no draw

Each unknown is moved alone and the mass closed again on the outer blade. The least held force that breaks a station on the section's axes (§4), at 124.1 mm:

| Moved | The outer factor | In the disc | Along the shaft | A drag with a third of it to the thrust's side |
|---|---|---|---|---|
| **The measured blade, as taken** | 1.026 | **189 N at 71.3 mm** | **57 N at 97.0 mm** | 100 N at 88.4 mm |
| **The fill, 0.75 for 0.685 (the bound)** | 0.859 | 134 N at 71.3 mm | 40 N at 97.0 mm | 70 N at 88.4 mm |
| The root at its thinnest, 3.7 mm at 12 mm | 1.105 | 160 N at 14.1 mm | 66 N | 97 N |
| The root at its thickest, 5.4 mm | 0.945 | 162 N at 71.3 mm | 48 N | 85 N |
| The pitch at its least, the published 5 inches | 1.026 | 205 N at 42.7 mm | 56 N | 108 N |
| The pitch at its most, 7 inches | 1.026 | 166 N at 71.3 mm | 58 N | 93 N |
| The chord −0.8 / +0.8 mm | 1.088 / 0.968 | 185 / 175 N | 62 / 53 N | 108 / 92 N |
| The older mould, 14 mm wide at the root for 18 | 1.112 | 170 N at 14.1 mm | 67 N | 110 N |

- **The fill is the open one.** The mass fixes fill times thickness, and the strength goes with the thickness squared. 0.685 is the four-digit form's; a fuller section means a thinner blade. `drone.json`'s `thickness_m` note carries both.
- **The form is an unknown of the same size.** The sheet pairs a form of 0.7 with a fill of 0.685, and no one section has both: a foil's own plastic form is 0.54–0.65, an ellipse's 0.667 with a fill of 0.785 (*handed*). It is named here and not retuned.
- **The corner at the hub.** No fillet over about 1 mm shows, and the lower face is unseen, so a stress concentration K on the first station is a bound of 1.0 to 1.5 (*assumed*). The law takes nothing, 1:

| K | In the disc at 124.1 mm | Along the shaft at 124.1 mm | Along the shaft at 87 mm |
|---|---|---|---|
| 1.0 | 189 N at 71.3 mm [134] | 57 N at 97.0 mm [40] | 147 N at 14.1 mm [120 at 45.6] |
| 1.2 | 187 N at 14.1 mm [134] | the same | 122 N at 14.1 mm [120 at 45.6] |
| 1.5 | 150 N at 14.1 mm [134] | the same | 98 N at 14.1 mm [98] |

- **None of it is a draw.** It is one mould's shape, the same on every prop. `prop.blade_strength` (σ 5 %, held to ±12 %) stands for what differs from blade to blade; the moulding's tolerance, about ±0.1 mm (*assumed*), is ±4.5 % of the root's flatwise strength, inside it.
- **What would settle it:** calipers on one prop. That is a question about the pilot's kit, and nothing here waits on it.

## 4. The break test on the section's axes

### 4.1 Two moments on one section (*derived*; the sections' forms *published*)

The line breaks a station by the larger of its two shares, not their sum. Which is right by the stress in the section?

**A blade section has no corner.** The sum is exact for a rectangle, whose far fibres for both bendings meet at its corners. A blade is thickest near where the edgewise bending is neutral, and its edges are thin. The section is **cambered, with a blunt leading edge** (the reference sheet's reading; corrected, the first version left the camber out). The first fibre's tension under a drag, which pulls the nose and the lower face, over the larger share, each share taken against its own first fibre's limit:

| Flatwise share over the edgewise one | NACA 0010, no camber | 4 % camber | 6 % camber | 4 % camber at the root's 21 % | The larger | The root of the squares | The sum |
|---|---|---|---|---|---|---|---|
| 0.5 | 1.18 | 1.37 | 1.41 | 1.27 | 1.00 | 1.12 | 1.50 |
| 1.0 | 1.55 | 1.83 | 1.89 | 1.68 | 1.00 | 1.41 | 2.00 |
| 1.64 | 1.29 | 1.49 | 1.53 | 1.38 | 1.00 | 1.17 | 1.61 |
| 2.66 | 1.15 | 1.29 | 1.33 | 1.22 | 1.00 | 1.07 | 1.38 |
| 4.3 | 1.09 | 1.18 | 1.20 | 1.13 | 1.00 | 1.03 | 1.23 |

- **The rule: the root of the squares.** It is exact for an ellipse. The strength it is held to, 205 MPa, is a rectangular bar's modulus of rupture, 1.6 times the conditioned tensile strength: a near-plastic limit. Against the fully plastic section the rule is within 2 % for every foil, cambered or not (*handed*: the design review's own hand).
- **Against first yield it is on the strong side under a drag,** by 2–10 % without camber (measured against the nose's own limit; the first version used the tail's and read under 4 %) and 7–34 % with it. That is the bound for a cold, dry or fast break, in which the plastic does not flow.
- **Where it is over:** when the edgewise bending pulls the trailing edge (the body driving a blade forward through soil). Rare, and on the breaking side.

### 4.2 The law (*derived*, built)

A caller gives `Breaks` the force's two parts in the rotor's axes with their signs, f_t along the blade's motion and f_a along the shaft, at r_c for τ. At station k, pitched θ_k (the sheet's angle, the blade's factory pitch and its set):

- **edgewise** b_e = |f_t·cos θ_k + f_a·sin θ_k| · min(arm, the edgewise reach);
- **flatwise** b_f = |f_a·cos θ_k − f_t·sin θ_k| · min(arm, the flatwise reach);
- **the share** √((b_e/M_e)² + (b_f/M_f)²), the strengths at the load's rate with the blade's drawn factor and the chord left, as now. The first station inward past 1 breaks, as now.

Nothing is drawn and no constant is new. `Worst`, which finds a flap set's station, takes the same flatwise part, and the set's side is that part's sign. With `ContactSpec.SectionAxes` off a section has no pitch and the larger share breaks it: the law as built, bit for bit.

| A force in the disc at an arm | θ | c/t | M_e, N·m | M_f, N·m | Flatwise share over edgewise |
|---|---|---|---|---|---|
| 14.1 mm, the old sheet | 55.0° | 2.95 | 35.24 | 11.96 | 4.22 |
| 14.1 mm | 20.9° | 4.74 | 47.57 | 10.04 | 1.80 |
| 22.7 mm | 24.2° | 6.38 | 60.72 | 9.51 | 2.87 |
| 42.7 mm | 24.7° | 9.39 | 62.39 | 6.64 | 4.32 |
| 62.7 mm | 20.7° | 10.15 | 43.87 | 4.32 | 3.83 |
| 85.6 mm | 16.1° | 10.07 | 22.19 | 2.20 | 2.91 |
| 108.4 mm | 12.5° | 9.38 | 8.97 | 0.96 | 2.08 |

### 4.3 The least held force that breaks a station (*derived*)

| The force, at r | The old sheet as built | The measured blade as built | The measured blade on its axes: larger, squares [bound] | The sum |
|---|---|---|---|---|
| in the disc, 124.1 mm | 320 N at 14.1 mm | 433 N at 14.1 mm | 195, **189 N** at 71.3 mm [134] | 153 N |
| in the disc, 109.9 mm | 368 N | 497 N | 237, **231 N** at 42.7 mm [170] | 189 N |
| in the disc, 87.0 mm | 484 N | 653 N | 346, **334 N** at 28.4 mm [265] | 249 N |
| along the shaft, 124.1 mm | 66 N at 114.1 mm | 55 N at 97.0 mm | 57, **57 N** at 97.0 mm [40] | 56 N |
| along the shaft, 87.0 mm | 164 N at 14.1 mm | 138 N at 14.1 mm | 147, **147 N** at 14.1 mm [120] | 136 N |
| a drag with a third of it to the thrust's side, 124.1 mm | 208 N at 114.1 mm | 175 N at 97.0 mm | 101, **100 N** at 88.4 mm [70] | 88 N |
| the same to the other side | 208 N | 175 N | 433, **409 N** at 105.6 mm [313] | 289 N |
| the lower face's push, normal to the chord, 117.0 mm | 107 N at 97.0 mm | 72 N at 85.6 mm | 70, **70 N** at 85.6 mm [49] | 70 N |

- **The old sheet's 320 N, and 133 N on its axes, are the root review's** (320.5 and 132.7 N): the port's check.
- **The blade breaks in its outer half** under a tip load. On the old sheet the root went first.
- **The signs count.** A push to the thrust's side adds to a drag's flatwise bending and takes from its edgewise one; the same push to the other side nearly cancels it: 100 N against 409 N.

### 4.4 Each caller (*derived*; the last column the least force that breaks a station on the measured blade, as built over the unit)

| Caller | What it gave `Breaks` as built | The force's parts, with their signs | On the section | Its time | Line over unit |
|---|---|---|---|---|---|
| A resting blade (`RestDamage`) | the sizes of the pair's force along the loaded station's chord and across it, used at every station | f_t and f_a of the contact's whole force on the blade (`RestLoad.Force`, the review's change), the signs kept | exact at the loaded station already; inboard the twist between the two stations was missing (15° at most on this blade) | held | §6.5 |
| A carve, its drag | the drag's size against M_e | f_t = the pass's drag along its motion, negative (positive when the body drives the blade) | cos θ edgewise, sin θ flatwise | the whole arc, 2α/ω | 2.22 |
| A carve, its axial push | **nothing** | f_a to the thrust's side when the lower face leads, held by the flap give (§5) | flatwise | the same | §5 |
| The slap over a pitched face | the peak along the shaft against M_f | f_a = ± the peak, away from the face | cos θ flatwise, sin θ edgewise | a quarter of the tip's flap period | 0.97 |
| The crush past the tip, and the wall's break step (1.9c) | the sizes of the face's force along the blade's motion and along the shaft | f_t = F·ê_t and f_a = F·â of the face's push and its friction, the signs kept | both | the half-arc, α/ω, times the fold's share | 2.4 |
| The wall's flap limit (1.9c's `Flaps`) | a tip force along the shaft | f_a | through `Breaks` | held | 0.97 |
| The wall's rub (1.9c's `Wound`) | ½·F²·Σ arm²·Δx/EI edgewise at the drag that breaks a station edgewise | the same sum with the pitched section's give, cos²θ/EI_e + sin²θ/EI_f, at the drag that breaks by the rule | | | a softer blade winds up more before it lets go: §6.2 |
| A hard shape inside the rim (a rod, a branch, a wire) | the crush force against M_e | f_t = −F | both | the chord's crossing | 1.3–1.5 |
| A stone (1.9b's `Meet`) | the push against M_e, held to u·√(EI·ρA) by Z | f_t = −F; the speed's jump on both axes, u·cos θ_k·√(EI_e·ρA) by Z_e and u·sin θ_k·√(EI_f·ρA) by Z_f | both | the stone's own | 1.00 (§6.1) |
| A twig; a stem (`PropStems`) | the cut force against M_e | f_t = −F | both | its diameter over the speed | 1.4–1.6 |
| A slow blade wading in soil (1.9d's `Wade`, `w27-strikes.md` §7) | the sizes of its drag and of its spring's push | f_t = the soil's push over the step, against its motion while it slows the rotor; f_a = the flap spring's push, to the thrust's side when the soil lifts the blade | both, held by the ride (§5) | its whole stay in the soil, 2α/ω | flatwise, its two parts add or take from each other by the side the soil lies on |
| The plough (a held blade dragged through soil) | the sizes of the soil's force along the motion and along the shaft | the same two, signed: the face's pressure is normal to the chord | the face's push all flatwise (as built cos θ of it) | held | 2.28 for its drag |

The numbers behind the last column, a force in the disc:

| The load | r | τ | The old sheet, as built | The measured blade, as built | The measured blade on its axes [bound] |
|---|---|---|---|---|---|
| held: a plough's drag, a jam | 124.1 mm | held | 320 N | 433 N | 189 N at 71.3 mm [134] |
| a carve 20 mm deep | 117.0 mm | 0.9–3.6 ms | 521–543 N | 703–733 N | 317–331 N at 42.7 mm [232–242] |
| a rod or a branch at 0.9 R | 114.3 mm | 117 µs | 841 N | 1,064 N | 711 N at 94.1 mm [565] |
| at 0.7 R | 88.9 mm | 190 µs | 1,199 N | 1,287 N | 957 N at 19.8 mm [772] |
| at 0.5 R | 63.5 mm | 290 µs | 1,361 N | 1,580 N | 1,122 N at 39.8 mm [1,005] |
| a twig at 0.9 R | 114.3 mm | 81 µs | 1,021 N | 1,292 N | 818 N at 94.1 mm [654] |
| a stem at 0.5 R | 63.5 mm | 100 µs | 2,389 N | 2,494 N | 1,816 N at 25.6 mm [1,545] |
| the slap at the tip, along the shaft | 127.0 mm | 1.56 ms | 21 N at 125.6 mm | 77 N at 99.9 mm | 80 N at 102.7 mm [56] |

Long loads reach the root over the whole arm, where the flatwise share is two to four times the edgewise: they move most.

## 5. The carve's axial push (built)

### 5.1 The load (*derived*)

`PropStrikes` presses a carving blade's lower face along its normal at the face's crush strength and gives the body that push's part along the shaft. At 0.9 R (chord 13.66 mm at 11.79°, frontal height 4.27 mm) that is 3.13 times the drag, and the face's whole push is 3.20 times the drag. It is normal to the chord, so all of it bends the blade flatwise, where the section is 9.0 times weaker than edgewise. `Breaks` never saw it.

### 5.2 The ride (*derived*)

The push exists only while the face cuts. A section whose own flatwise speed reaches the one the face comes at it with, u·sin θ, moves along its own chord line: the face cuts nothing, the leading edge slits a kerf, and the push is gone. The face does not follow a blade that bends away: a soil or a timber that has yielded stays yielded. So the blade and the face are in series, and a blade carries the lesser of two flatwise loads:

1. **its whole load as if it stood stiff:** the face's push and the drag, at the carve's centroid, each with its part across the chord;
2. **what it takes to make the blade ride its own pitch.** The tip is longest in the face, 2α of its turn, and must rise along the shaft by what its pitch climbs in that time, r_tip·2α·tan θ with the body at rest. The blade's spring along the shaft is wound by that rise: k_a·rise, **at the tip**. k_a is the pitched blade's give from the sheet, Σ arm²·(sin²θ/EI_e + cos²θ/EI_f)·Δx, with the turning blade's tension on that shape (540 N/m at the idle to 1,028 N/m at 7,768 rpm). Under it lies the jump: a section thrown to u·sin θ at once is bent flatwise by u·sin θ·√(EI_f·ρA), carried inboard by Z_f. The sheet's strength is reached at 40.2 m/s of that speed on either axis, and a blade's tip makes 3–19 m/s of it.

**The rule:** at station k, with the drag D, the push along the shaft P and the arms each at most its reach,

- the ride's moment is max(k_a·rise·cos θ_k·(r_tip − x), the jump's);
- where |P·cos θ_k + D·sin θ_k|·(r_c − x) passes it, **the blade rides**: it carries the ride's moment flatwise, and its drag lies along its own chord, edgewise only, D/cos θ_k (the design review's change);
- elsewhere the face bears, and both parts of both forces count as §4.2 has them.

**What the build changed.** The design compared the ride with the face's push alone. In wood the two agree, since the push alone is 3 to 160 times the ride. In soil at speed the push is the bearing's few newtons, so the design never let the blade ride there, and it put the whole of the thrown soil's drag across the chord. The soil a pitched face throws presses that same face, and it stops as the face stops cutting. §5.3 is the check. There is no new constant, and the flatwise load no longer jumps where the ride takes over.

With the body moving, the rise is |(ω·r_tip + v_t)·tan θ − v_a|·2α/ω and the jump's speed the pass's own normal one. A shape inside the rim holds the blade at its middle, and the ride is taken there.

A whole frontal band carved in one pass, shares of the strength at the pass's rate:

| The face | rpm | Bite | Drag | Bare push | The tip's spring, rise, held push | As built, to model 140 | With the bare push | The design's rule | **Built** [bound] |
|---|---|---|---|---|---|---|---|---|---|
| timber (4.1 MPa) | 7,768 | 3 mm | 47 N | 63 N | 1,028 N/m, 10.7 mm, 10.9 N | 0.07 | 0.85 | 0.22 | **0.22** [0.23] |
| timber | 7,768 | 10 mm | 207 N | 296 N | 1,028 N/m, 19.5 mm, 20.1 N | 0.30 | 1.60: breaks at 117.0 mm | 0.34 | **0.34** [0.38] |
| timber | 4,516 | 20 mm | 320 N | 722 N | 698 N/m, 27.8 mm, 19.4 N | 0.45 | 5.35: breaks | 0.50 | **0.50** [0.46] |
| timber | 1,094 | 40 mm | 598 N | 1,783 N | 540 N/m, 39.9 mm, 21.5 N | 0.80 | 12.6: breaks | 0.87 | **0.87** [0.82] |
| bark (8 MPa) | 7,768 | 10 mm | 394 N | 578 N | 20.1 N | 0.56 | 3.12: breaks | 0.62 | **0.62** [0.58] |
| bark | 7,768 | 20 mm | 948 N | 1,409 N | 28.6 N | 1.05: breaks at 19.8 mm | 10.8: breaks | 1.05: breaks | **1.05: breaks at 22.7 mm** |
| bark | 4,516 | 20 mm | 616 N | 1,409 N | 19.4 N | 0.87 | 10.4: breaks | 0.94 | **0.94** [0.88] |
| deadwood (2 MPa) | 4,516 | 20 mm | 203 N | 352 N | 19.4 N | 0.28 | 2.68: breaks | 0.33 | **0.33** [0.33] |
| dirt track (154 kPa) | 7,768 | 10 mm | 362 N | 11 N | 20.1 N | 0.52 | 1.02: breaks | 1.02: breaks at 102.7 mm | **0.57** [0.53] |
| dirt track | 7,768 | 20 mm | 848 N | 27 N | 28.6 N | 1.05: breaks at 17.0 mm | 1.58: breaks | 1.58: breaks at 105.6 mm | **1.03: breaks at 19.8 mm** |
| dirt track | 4,516 | 20 mm | 292 N | 27 N | 19.4 N | 0.41 | 1.00: breaks | 0.93 | **0.46** [0.42] |
| dirt track | 1,094 | 40 mm | 60 N | 67 N | 21.5 N | 0.08 | 0.61 | 0.27 | **0.27** [0.26] |
| dry crust (103 kPa) | 7,768 | 10 mm | 327 N | 7 N | 20.1 N | 0.47 | 1.02: breaks | 1.02: breaks at 94.1 mm | **0.52** [0.49] |
| dry crust | 4,516 | 20 mm | 263 N | 18 N | 19.4 N | 0.37 | 0.93 | 0.93 | **0.42** [0.38] |
| meadow sod (31 kPa) | 1,094 | 20 mm | 14 N | 5 N | 15.0 N | 0.02 | 0.09 | 0.09 | **0.09** [0.13] |

- **In wood the blade always rides.** The bare push is 31 to 3,478 N where the blade carries 11 to 29 N. Bare, every bite of 10 mm into timber breaks the blade; riding, a 10 mm bite at the hover's speed loads it to 0.34.
- **In soil it rides at speed and bears at a crawl.** At the idle 20 mm of sod are softer than the ride, and the true load is the soil's; at the hover's speed the thrown soil makes the blade ride in every soil.
- **The drag is most of a riding share,** edgewise: the ride's own part is 0.15–0.36 of the strength.

### 5.3 The same passes flown by hand (*derived*)

`ridden` in `w27_pitch.py`: the flat blade's flatwise bending, 40 lumped masses on the sheet's sections, clamped, explicit. Each station past the face is pressed for as long as it is inside it and its own flatwise speed v is under u·sin θ:

- along its normal, by the face's strength and the soil it throws, p + ρ·(u·sin θ − v)², over its chord;
- by its edge's force, (p + ρ·u²)·t, against its motion through the face, which has (u·sin θ − v)/u of itself across the chord.

Nothing of the law is in it: no reach, no ride, no rate but the strength's.

| The face | rpm | Bite | The beam: worst flatwise share, where | Its mean push | Built: the largest flatwise share | The design's rule | The beam over built, over the design's |
|---|---|---|---|---|---|---|---|
| timber, bark, deadwood | 7,768 | 10 mm | 0.23 at 85.6 mm | 14.5 N | 0.25 | 0.25 | 0.91, 0.91 |
| timber | 4,516 | 20 mm | 0.18 at 14.1 mm | 9.7 N | 0.25 | 0.25 | 0.72, 0.72 |
| timber | 1,094 | 40 mm | 0.47 at 85.6 mm | 31.5 N | 0.27 | 0.27 | 1.74, 1.74 |
| dirt track | 7,768 | 10 mm | 0.18 at 85.6 mm | 12.6 N | 0.25 | **1.22** | 0.71, 0.15 |
| dirt track | 7,768 | 20 mm | 0.23 at 97.0 mm | 19.8 N | 0.36 | **2.71** | 0.63, 0.08 |
| dirt track | 4,516 | 20 mm | 0.17 at 14.1 mm | 9.1 N | 0.25 | **0.90** | 0.67, 0.18 |
| dirt track | 1,094 | 40 mm | 0.32 at 85.6 mm | 24.3 N | 0.27 | 0.27 | 1.20, 1.20 |
| dry crust | 7,768 | 10 mm | 0.16 at 82.7 mm | 11.5 N | 0.25 | **1.08** | 0.65, 0.15 |
| dry crust | 4,516 | 40 mm | 0.25 at 74.1 mm | 21.0 N | 0.33 | **1.60** | 0.76, 0.16 |
| meadow sod | 4,516 | 20 mm | 0.14 at 14.1 mm | 7.5 N | 0.25 | **0.69** | 0.55, 0.20 |
| meadow sod | 1,094 | 20 mm | 0.09 at 88.4 mm | 5.7 N | 0.09 | 0.09 | 1.05, 1.05 |

- **Built, the law stands 0.5 to 1.2 of the beam's way in soil and 0.7 to 1.7 in wood.** By the design's rule soil at speed read up to 12 times the beam, and a blade broke on 10 mm of dirt track that it takes at a fifth of its flatwise strength. `PitchTests.ACarvesPushIsHeldByTheBladesFlap` holds the built rule against it.
- **The low side is at the idle,** by up to 1.7: the overshoot of a load put on at once, which 1.9a's law leaves out for every caller (`w27-strikes.md` §11: up to twice). A blade held up along a length and not at a point adds to it. Neither is built here.
- **The kerf holds the blade from both sides.** The beam presses it only from below. With nothing above the blade the review's beam threw the tip 19–128 mm under a drag of fixed direction; this one's edge force turns with the blade's own motion.

### 5.4 What the unit does not change

- **The body's push and the rotor's work stay the carve's.** A blade that rides sweeps its edge's kerf, t·cos θ of the band's height: 36 % at 117 mm. `PropStrikes` charges the rotor the whole band and gives the body the bare push. So the drag the unit judges, and the push the body feels, are a riding blade's upper figures, now in soil at speed as in wood. That is the carve's energy law, a unit of its own (§9).
- **The plough** (a held blade the body drags through soil) keeps its bare push. It is held: the body's travel winds the blade's spring up to the soil's bearing within centimetres, and then the bearing is the load.

### 5.5 First passes into uncut soil: upper figures (*derived*)

The rotor's speed from which a first pass, the whole band at once, breaks a blade 20 mm deep:

| Soil | As built, to model 140 | The design's rule | **Built** [bound] | With the drag at the kerf's share |
|---|---|---|---|---|
| dry crust | 7,543 rpm | 4,699 | **7,225** [7,473] | 12,328 |
| dirt track | 7,161 | 4,608 | **6,862** [7,098] | 11,719 |
| meadow sod | 8,328 | 5,450 | **7,965** [8,240] | 13,586 |
| crater spoil | 8,713 | 5,796 | **8,326** [8,614] | 14,205 |

- **They rest on an upper figure of the load,** so a real blade would break at a higher speed than these. At them the blade rides, and what breaks it is its drag along the chord, 663 N. That drag is the whole frontal band's crush and fling. A blade that rides cuts only its edge's kerf, 36 % of that band.
- **The carve's energy unit would move them** to about the last column, 1.7 times the speed: past the hover's rpm in every soil. It would also take less work from the rotor and give the body less push.

## 6. What moves, by hand

Two steps move these numbers. "As built" on the measured blade is what the sim flew between 1.9h-1 and 1.9h-2 (models 138 to 140).

### 6.1 The stones (1.9b, ported; its tests' literals)

- **The speed's limit does not move.** Edgewise and flatwise a section is bent to its strength at one speed, 69.2 m/s at a stone's rate, on any sheet. A jump of u in the disc is u·cos θ edgewise and u·sin θ flatwise, and the root of their squares is u/69.2 on any pitch.
- **The taper moves the shares.** The moment a hit imposes is carried inboard by Z, and the measured blade tapers differently:

| An 11 mm stone met at | The old sheet, 5,315 rpm | The measured blade | The old sheet, 7,768 rpm | The measured blade |
|---|---|---|---|---|
| 120.9 mm | 0.83 | 0.89 | breaks at 117.0 mm | breaks at 117.0 mm |
| 118.0 mm | 0.83 | 0.89 | breaks at 114.1 mm | breaks at 114.1 mm |
| 112.3 mm | 0.80 | 0.82 | breaks at 108.4 mm | breaks at 105.6 mm |
| 100.9 mm | 0.75 | 0.73 | breaks at 94.1 mm | breaks at 91.3 mm |
| 78.0 mm | 0.56 | 0.55 | 0.81 | 0.78 |

- **The least speeds** that break a whole blade of mean strength (and the weakest): 79.0 (70.0) m/s at 124 mm for 69.0 (60.5); 74.0 (65.5) at 118 mm for 79.0 (69.5); 80.0 (70.5) at 101 mm for 78.5 (69.0).
- **A 3.5 mm stone** no longer chips the apex: 0.72 at 126.6 mm and 7,768 rpm where the pointed apex read 1.34 and broke.
- **On the axes** (1.9h-2) an 11 mm stone's shares move in the third decimal, a 3.5 mm stone's by up to a few hundredths.

### 6.2 The wall (1.9c, ported; its tests' literals)

**A graze, the rim p into masonry, sin β 0.05, a whole blade.** In brackets the break step's share.

| rpm | p | The old sheet, as built | **The measured blade, as built** | On its axes: the face leaning to the thrust's side / the other |
|---|---|---|---|---|
| 4,516 | 1 mm | ride (0.09) | fold to 114.1 mm (0.41) | break at 108.4 mm / fold (0.57) |
| 4,516 | 3 mm | fold to 111.3 mm (0.31) | fold to 108.4 mm (0.58) | break at 114.1 mm / fold (0.74) |
| 4,516 | 5 mm | fold to 108.4 mm (0.27) | fold to 105.6 mm (0.50) | break at 108.4 mm / fold (0.69) |
| 4,516 | 8 mm | fold to 99.9 mm (0.48) | fold to 99.9 mm (0.56) | break at 105.6 mm / fold (0.76) |
| 4,516 | 13 mm | fold to 91.3 mm (0.72) | fold to 91.3 mm (0.63) | break at 99.9 mm / fold (0.84) |
| 4,516 | 20 mm | fold to 79.9 mm (0.95) | fold to 82.7 mm (0.64) | break at 91.3 mm / fold (0.90) |
| 7,768 | 3 mm | fold to 111.3 mm (0.41) | fold to 111.3 mm (0.76) | break at 117.0 mm / fold (0.91) |
| 7,768 | 8 mm | fold to 102.7 mm (0.63) | fold to 102.7 mm (0.73) | break at 108.4 mm / fold (0.91) |
| 7,768 | 13 mm | fold to 94.1 mm (0.95) | fold to 94.1 mm (0.82) | break at 105.6 mm / break at 14.1 mm |
| 7,768 | 20 mm | break at 19.8 mm | fold to 85.6 mm (0.85) | break at 97.0 mm / break at 59.8 mm |

- **A shallow bite is no longer ridden over at 1 mm.** The pointed apex of the old sheet gave along its own length and kept the push small. The blunt tip is stiffer along the span, so a 1 mm bite pushes hard enough to fold the tip to 114.1 mm, for 1.4–2.3 J. At 0.3 mm the blade still rides. The gentle touch is re-proved below.
- **The flap clears more:** the face is bent over to 1.7, 2.3, 6.7, 16.6 and 33.3 mm of bite at sin β 0.05, 0.07, 0.20, 0.50 and 1 (1.0, 1.4, 4.1, 10.2 and 20.4 before), since the blade's outer stations, and not its apex, now set the least force.
- **On the axes 14 of 24 grazes that fold as built break:** all twelve where the face leans to the thrust's side, and two on the other [12 on the bound]. They break at 91–117 mm but for two, so the blade that is left is about as long as a fold leaves it.
- **A pass costs the rotor more,** 1.4–6.0 J as built (1.1–5.1) and up to 9.8 J on the axes.

**Against a blade flown into the wall by hand** (`w27_strikes.py --beam`, the measured blade, sections joined by the same rule; what is left of it, mm from the hub; the face leaning to the thrust's side):

| rpm | Bite | Flown | On its axes | As built |
|---|---|---|---|---|
| 4,516 | 0.3 mm | whole | whole | whole |
| 4,516 | 1.0, 1.5, 2.0 mm | whole | 108, 114, 111 | 114, 114, 111 |
| 7,768 | 1.0, 1.5, 2.0 mm | whole | 114, 111, 108 | 114 |
| 4,516 | 3 mm | whole | 114 | 108 |
| 7,768 | 3 mm | whole | 117 | 111 |
| 4,516 | 8, 13 mm | 116, 104 | 106, 100 | 100, 91 |
| 7,300 | 7 mm | whole | 111 | 103 |
| 7,768 | 20 mm | 14 | 97 | 86 |
| 7,300 | 35, 63 mm | 14 | 80, 54 | 14 |

- **From 3 to 13 mm the axes bring the law nearer the flown blade:** 4–16 mm short of it, where as built it was 13–24.
- **A shallower bite is still cut where the flown blade rides it whole,** by 13–19 mm on the axes and 13–16 as built. That is 1.9c's fold and its ride, which read the measured blade as they read the old one. The wall's unit owns both.
- **The flown blade loses its root under a deep strike.** That is the wave its clamp turns back (`w27-root.md`, unit 1.9g), in neither law. As built the root went for the wrong reason, its edgewise strength alone.

**10 m/s into masonry at 7,300 rpm** (the faces of `fb --strike-one wall 10 1`: 119.9, 91.7, 64.3 and 38.6 mm; blade after blade):

| | Pass 1 | Pass 2 | Pass 3 | Pass 4 | Thrust left |
|---|---|---|---|---|---|
| The old sheet, as built | fold to 105.6 mm | break at 34.1 mm | break at 31.3 mm | break at 17.0 mm | 0.01 |
| **The measured blade, as built** | fold to 102.7 mm | break at 14.1 mm | break at 14.1 mm | fold to 14.1 mm | 0.00 |
| On its axes, the thrust's side | break at 111.3 mm | break at 79.9 mm | break at 54.1 mm | break at 28.4 mm | 0.16 |
| On its axes, the other side | fold to 102.7 mm | break at 62.7 mm | break at 42.7 mm | jam | 0.29 |

As built the blade lets go at its root, since the root's edgewise strength alone is asked. On the axes each blade is cut back to about the face.

**A gentle touch, and an edge** (*derived*, the script's 6.2b). The 4.83 kg drone's rim comes to masonry with its rotor at 7,080 rpm and 22.0 J in it. Its motor and its pilot are left out, so the rotor lives on what it holds:

| | On the axes, the face leaning to the thrust's side / the other | As built |
|---|---|---|
| Closing at 0.08 m/s, over 0.2 s | 4 / 5 passes; 14.1 / 9.8 J left; still closing at 0.05 / 0.03 m/s; blades 111–114 mm | 5 passes, 9.8 J, 0.03 m/s, 114 mm |
| At 2.2 m/s into an edge across its way | stopped in 5 passes, 19 ms, and still closing at 2.05 m/s; blades 80–108 mm | 6 passes, 42 ms, 2.03 m/s; 60–91 mm |

- **A touch is turned away.** Each pass pushes the drone by 0.02–0.07 N·s of the 0.39 it closes with, for 1–4 J of a rotor whose motor gives that back.
- **An edge met square on takes the rotor on either law.** The drone closes with 10.6 N·s, and the rotor is stopped after 0.7 of it. A corner without its rotor goes down.

**Flown** (*measured* on model 140's tree with the switch off and on; `drone.json`'s drone along H01_D's wall, 1, 3 and 5 mm asked, 40 seeds each). A flight flies on when it hovers at the end, upright, with nothing pressing on it for a second:

| | Off | On |
|---|---|---|
| 1 m/s: fly on, of 120 | 113 | **120** |
| 2 m/s | 111 | 111 |
| 4 m/s | 49 | 60 |
| touches on the face alone that fly on, all speeds | 196 of 198 | **194 of 194** |
| 1 m/s: the front-left blades' mean length; flights with one left under 25 mm | 77 mm; 87 | 102 mm; 1 |
| tunnels | 0 | 0 |

- **Every flight lost with the law on met an edge across its way.** At 2 m/s that is 9 of 47, a jamb or the wall's end; at 4 m/s 60 of 119.
- **The one crash at 2 m/s** (1 mm asked, seed 1) is such a flight, and it goes down on either law. Its rim closed on the face one step before the wall ended at an opening, so no blade had touched it yet. The bench's pilot backs off after a blade's strike and not after a rim's touch: it flew on 1.1 m, 30 mm deep into the opening, and met the far jamb square on at 2.2 m/s. Five passes stopped the rotor in 18 ms, by hand 19.
- **A crash event is not a loss.** That flight logs none with the law on, and lies on the ground. Three of the 1 m/s flights sag to 0.5–0.8 m on their cut blades and hover there.

### 6.3 The stubs at the hub and the shafts (*derived*)

| A stub's tip, the face at | Crush: old, measured [bound] | The column it passes its hub: old, measured |
|---|---|---|
| 21.3 mm, 19.3 mm | 11.4, 11.9 kN [13.0] | 6,972, 4,379 N |
| 24.1 mm, 22.1 mm | 11.5, 12.2 kN | 5,147, 3,216 N |
| 27.0 mm, 25.0 mm | 11.6, 12.3 kN | 3,879, 2,419 N |
| 32.7 mm, 30.7 mm | 11.4, 12.1 kN | 2,278, 1,455 N |
| 38.4 mm, 36.4 mm | 11.0, 11.7 kN | 1,360, 951 N |

- **The shaft breaks at 1,953 N at the hub,** under the crush and, for every face inside 26.7 mm (31.6 before), under the column. The window narrows; it does not close.
- **What would change it** is the hub's give, the shaft's and the arm's: the shaft's unit.
- **Not in the law:** a stub shorter than its chord shears before it bends, at about 70 MPa (*assumed*) over its section, 4.7 kN. That too is over the shaft's force.

### 6.4 Soil (*derived*)

**A milling rotor in its groove** carves only what the sink brought in since the last pass. Over 36 cells a soil the largest share is 0.18–0.27 as built on the old sheet and 0.32–0.44 by the unit. No carve that holds as built breaks by the unit. The taller frontal band carves a quarter more soil at 20 mm, so the rotor turns slower for the same feed (§6.6).

**A first pass into uncut soil** carves the whole band at once. The rotor's speed from which that breaks a blade, as built on the measured blade → by the unit, **upper figures** (§5.5):

| Soil | 5 mm deep | 10 mm | 20 mm | 40 mm |
|---|---|---|---|---|
| dry crust | 18,600 → 17,600 rpm | 11,400 → 10,900 | 7,500 → 7,200 | 5,200 → 5,000 |
| meadow sod | 20,400 → 19,200 | 12,600 → 12,000 | 8,300 → 8,000 | 5,700 → 5,500 |
| dirt track | 17,600 → 16,800 | 10,900 → 10,400 | 7,200 → 6,900 | 4,900 → 4,700 |
| crater spoil | 21,400 → 20,000 | 13,200 → 12,500 | 8,700 → 8,300 | 6,000 → 5,700 |

**A tipped landing at the idle** (1,094 rpm, 18 mm of uncut soil a pass at 1 m/s of sink):

| Soil | Depth | Drag | Bare push | Held push | The old sheet, as built | The unit [bound] |
|---|---|---|---|---|---|---|
| meadow sod | 20 / 60 mm | 14.2 / 60 N | 5.4 / 25 N | 15.0 / 26.8 N | 0.02 / 0.09 | 0.09 / 0.25 [0.13 / 0.26] |
| dry crust | 20 / 60 mm | 20.8 / 92 N | 18.1 / 84 N | 15.0 / 26.8 N | 0.03 / 0.13 | 0.20 / 0.27 [0.19 / 0.26] |
| dirt track | 20 / 60 mm | 25.2 / 113 N | 27.2 / 126 N | 15.0 / 26.8 N | 0.04 / 0.16 | 0.20 / 0.28 [0.19 / 0.26] |

- **Blades whole,** on every soil, to 60 mm deep.
- **The slap of a tip over asphalt** loads the blade 0.02, 0.05 and 0.11 at a flatwise approach of 1, 3 and 6 m/s (0.07, 0.20 and 0.41 on the old apex).

### 6.5 A blade at rest pressed into soil (`RestDamage`, held)

The ground's push along the shaft with half of it as friction against a slide; the least push that breaks a station:

| The push at | The old sheet, as built | The measured blade on its axes [bound] |
|---|---|---|
| 124.1 mm | 61.6 N at 114.1 mm | 50.6 N at 97.0 mm [35.5] |
| 117.0 mm | 98.9 N at 97.0 mm | 63.7 N at 85.6 mm [44.7] |
| 100.0 mm | 129.0 N at 14.1 mm | 103.6 N at 59.8 mm [72.6] |
| 75.0 mm | 179.2 N at 14.1 mm | 148.2 N at 14.1 mm [138.2] |
| 50.0 mm | 299.4 N at 14.1 mm | 251.5 N at 14.1 mm [251.5] |

What a soil can press on a blade lying in it, its bearing over the lower face from r_in to the tip: on the dirt track 38, 94 and 189 N from 107, 87 and 60 mm, which is 0.53, 0.96 and 1.40 of the strength (0.36, 0.72 and 1.23 before). A blade buried over a third of its length in the hardest soil and pressed to that soil's bearing is at its strength.

### 6.6 The other hands on the measured blade

Every hand script that reads the blade was run on the old sheet and on this one. Their printed numbers are what the tests pin.

| The hand | Lines that move | What it says now |
|---|---|---|
| `blade_sheet3.py` | 26 of 35 | the fit; a blade lost at its root 0.769 of the thrust (0.756) and 211 N at the 1.7 kg hover (224); the last station's slap 0.137 of its strength at 15° (1.37) |
| `w27_strikes.py` | 174 of 282 | §6.1 and §6.2 |
| `w27_stone_beam.py` | 39 of 42 | the beam's own shares, 0.67–0.76 at the tip at 5,315 rpm where the law reads 0.85–0.89 |
| `w27_root.py` | 107 of 145 | 1.9g's (not built): the modes, the springs and its tables |
| `w27_grinding.py` | 138 of 276 | 20 mm deep at 0.1 m/s a rotor mills dry crust at 4,476 rpm on 62.1 A (5,116 and 55.0) and sod at 4,919 on 57.1 (5,497 and 50.7); a millimetre of sink carves 0.578 cm³ (0.462); a blade at rest sinks 2–3 % less, its tip wider |
| `w27_dirt.py` | 86 of 304 | the blades' throw past the vents, 12.7 m/s for 10.7, and the same grinds |


## 7. The unit: 1.9h, in two model steps

**Why two.** The sheet moves every powered golden through the flapping. The law moves no golden (none holds a hard strike: 1.9a's finding, and 1.9b's and 1.9c's) and many strike literals. In one step an audit could not say which of the two moved a number.

| Step | Files | Model, tag, format |
|---|---|---|
| **1.9h-1 The measured blade** (built) | `blade_sheet3.py` and its test, `drone.json` (by `--write`), `Flight/DroneSpec.cs`, `Flight/RotorFlapping.cs`, `Log/LogHeader.cs`, the tests that pin a hand's blade literal | model 138; header tag 60 (the flapping's switch, the root's mass); no format step |
| **1.9h-2 The section's axes** (built) | `Contact/PropStrikes.cs` (`Breaks`, `Worst`, each caller's signed parts, the carve's push and its ride (`Riding`, `Spring`), `Meet`'s two caps, `Wound`), `Contact/PropStems.cs` (one call), `Contact/ContactSpec.cs` (the switch `SectionAxes`), `Log/LogHeader.cs`, `Log/LogFormat.cs`, `Tests/PitchTests.cs` (new) and the strike tests' literals; beside it the sheet's edge columns (`blade_sheet3.py`, `drone.json`, `Flight/DroneSpec.cs`) | model MODEL; header tag 58; no format step: a break is logged as before |

**The known-wrongs.** `ContactSpec.SectionAxes` off flies the law as built. `GoldenFlights.WithModel126sBlade` puts model 126's blade and the flapping's helix back in a setup, and every golden is then the line's bit for bit.

**1.9h-2's tests** (`PitchTests`, literals from the hand's section 7):

- `AForceIsJudgedOnTheSectionsAxes`: a held drag at 124.1 mm breaks at 189.4 N at 71.3 mm (the known-wrong 432.6 N at 14.1 mm); a push along the shaft there at 57.0 N at 97.0 mm (55.3 N); a drag at 87.0 mm at 333.6 N at 28.4 mm (652.8 N at 14.1 mm).
- `TwoMomentsJoinAsTheRootOfTheirSquares`: 100 N in the disc at 124.1 mm loads the root station 0.2160 edgewise and 0.3899 flatwise, 0.4458 of its strength.
- In the same test the signs count: a 100 N drag with 50 N along the shaft to the thrust's side, 0.1749 and 0.9017, 0.9185; to the other side, 0.2572 and 0.1218, 0.2846.
- `ACarvesPushIsHeldByTheBladesFlap`, flown: 3 and 10 mm of timber, 10 mm of bark, the dirt track, dry crust and sod, each pass's drag, push, ride and share of the strength (§5.2). 10 mm of timber at 7,768 rpm: drag 207.18 N, push 296.03 N, held at 20.078 N, 0.3448 (bare, 1.6035 and a break at 117.0 mm). 10 mm of dirt track there: 0.5715 (the design's rule 1.0233 and a break at 102.7 mm).
- `AStonesSpeedIsItsWholeJump`: 11 mm at 118.0 mm, 0.8855 at 5,315 rpm (the known-wrong 0.8854) and 1.0226 with a break at 114.1 mm at 7,768 rpm (1.0080).
- `AGrazeOnTheSectionsAxes`: at 4,516 rpm 3, 8 and 13 mm bites break at 114.1, 105.6 and 99.9 mm; with the face leaning the other way, and on the known-wrong, they fold to 108.4, 99.9 and 91.3 mm.
- `ARestingBladesLoadIsTheWholeForceOnIt`: a drone dropped on one blade, its share written again from the contact's own force.
- The switch's header entry, and a log without it. `StrikeReachTests.EachStrikeActsForItsOwnTime` writes the whole law again and holds every kind of pass to it at 1e-9 %, a carve with the body moving among them.

**1.9h-2's `fb` proof, before and after:** `--golden` unmoved; the gentle touch first (`--damage`), then `--strike-one wall 10 1`, `--strike-rates` and the 100 hard hits with the shafts counted; `--grind tip-in 3 --seconds 10` on dry crust, sod and the dirt track; the upturned drone's readings; `--contact-cost` (a sine and a cosine a station in each `Breaks`).

**The pilot's build wants both steps.** Between them the law as built holds a tip load to 433 N where the blade breaks at 189.

## 8. Out of scope, named

- **The root's dynamic break after a tip strike, and the reach at mid-span** (unit 1.9g, `w27-root.md` and its review; after the build). Its spring and its literals are redone on this sheet: the tip's stiffness in the disc is 4,003 N/m for its 4,914.
- **The maker's own thrust table.** The sim reads about 7 % and 13 % over it at two speeds. It is a propulsion check of its own, with its hold-outs, after the build: the thrust and torque tables did not move here.
- **`ContactSpec.FlapFrequency`,** 150 Hz against the sheet's 163: an open mismatch, the flapping's owner's (§2.6).
- **Which mould the drone carries.** This is the present mould; §3 has the older one's numbers.

## 9. Assumptions, and what is not built

**Assumed** (each named where it is used):

- **The thickness,** the reference's estimate closed by the mass at a fill of 0.685; the bound at 0.75 (§3).
- **The form 0.7 with the fill 0.685,** a pair no one section has (§3).
- **No stress concentration at the hub's corner;** the bound K 1.0 to 1.5 (§3).
- **The outer pitch,** the reference's 18° at 75 mm inside 15–21° (*measured*, fair).
- **A near-plastic break** for the rule; first yield is its bound (§4.1).
- **The sheet's angles in the blade's give** (the carve's spring), without a blade's own pitch set or its worn chord.
- **A face that yields and does not follow,** and a blade elastic to its break.
- **The moulding's tolerance,** ±0.1 mm on the root's thickness. **A short stub's shear strength,** 0.55 of the stress at break in tension.

**Not built, with its size:**

- **The overshoot of a load put on at once,** and a blade held up along a length: the beam is up to 1.7 times the carve's ride (§5.3). 1.9a's own gap, for every caller.
- **The carve's work and drag when the blade rides** (§5.4, §5.5): the kerf's 36 % of the band, in wood and in soil at speed. A unit of the carve's.
- **`MotorShaft`'s cap on the blade's own bending:** the first station's flatwise strength alone.
- **A stub's shear** (§6.3), and the hub's give.
- **The edgewise bending pulling the trailing edge:** the rule reads high there (§4.1).

## 10. Sources and proof

- **Published:** Abbott and von Doenhoff, Theory of Wing Sections, 1959 (the four-digit sections); HQProp's MacroQuad 10x5x3 page (23.3 g, the hub), as the reference sheet cites it; BASF's Ultramid A3WG6 sheet (as `drone.json` cites it); biaxial bending of a beam's section (any strength-of-materials text; the ellipse's and the rectangle's rules are worked here); Johnson, Helicopter Theory, 1980 (the flapping's elements).
- **Measured and estimated:** `docs/reviews/prop-root-sheet.md` (the chord and the pitch *measured* from photos, the thickness *estimated*), read through its CSV block.
- **Handed, not re-measured:** the root review's 320 and 133 N; the design review's fully plastic sections, foil forms and beam with the drag.
- **Not found:** a published thickness, section or fillet of this prop.

```
python tools/flightbench/handcalc/blade_sheet3.py --check     # exit 0, and its four known-wrong sheets fail
python tools/flightbench/handcalc/blade_sheet3.py             # the sheet, the fit, the mass, the damaged rotor
python tools/flightbench/handcalc/w27_pitch.py                # exit 0; every other number here
```

## 11. The spec

The law's scenarios are in the change's spec, `openspec/changes/w27-pilot-flight/specs/pilot-flight-w27/spec.md`, "A blade is judged on its sections' own axes".
