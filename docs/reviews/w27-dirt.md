# W27: the dirt in a motor's gap, re-derived (`w27-pilot-flight` 1.11)

The pilot (D-083): a drone on its back "motors end up scraping directly against the ground… they overheat due to the propellers making direct contact with the ground, and dirt or other debris can also get inside. In such a scenario, the motors begin to fail one after another", by "the duration and intensity of the throttle while scraping".

The review of the groove (unit 1.6d) found that on the line dirt ends nearly every grind in under a second, long before any heat, and did not believe it: 0.64 g of loose dirt takes the undisturbed crust's cohesion, the carved soil is spread evenly toward the hub, and nothing that enters ever leaves. With the ESC's real rules a packed rotor is stopped cold, so the pilot's case, motors failing by heat (D-186), cannot happen while that law stands. This note re-derives what soil does in the gap of this motor. **Design and hand arithmetic only: no sim code and no `drone.json` value changed.**

- **Branch:** `unity/docs/physics-integration-2--w27-dirt`, off the line at d1455905 (model 128, three blades, the blade at rest landed; the groove in review).
- **The hand numbers:** `python tools/flightbench/handcalc/w27_dirt.py` prints every number here (§12 holds its key lines). It imports the blade sheet's kerf, the motor under the firmware's limit and the two heat nodes from `w27_grinding.py`.
- **Handed back by the groove's review, not re-measured:** in 32 crashes from 1 m, 97 of 128 gaps packed (median about 0.5 s); the sim's 47.5–47.6 cm³ at 64 mm.
- **The carved volume is an input here.** The groove's second review found it under-read in some motions and its fling 15–30 % low. Every outcome below is stated per gram carved, or at a named feed.
- **Labels:** *pilot*, *measured*, *published*, *derived* (worked here), *assumed*. A published value not read in place for this note is marked *recalled*.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| T | The carved soil's way to the motor | **wrong law** | The line spreads a carve evenly over a half space: 0.61–1.18 % of it enters. A blade throws soil along its own motion and off its face; no direction of that throw points to the hub. The direct share is 0 until the bell itself is in the ground. |
| A | What does reach the gap from a carve | **missing law: the dust, by the air** | 14–27 % of dry soil broken off clods is dust under 0.1 mm (*published*). The wash carries it over the bell's top; 4.8·10⁻⁵ of the carved soil reaches the gap, 1.2·10⁻³ at the adverse bound. The line: 7.1·10⁻³. |
| W | Wet and saturated soil | **missing law** | No dust: the wet sets hold 4–14 times the water that binds grains (Fécan et al. 1999). Nothing reaches the gap by the air. |
| S | The bell's own scrape | **far too strong** | The line sends 19.8 % of the scraped soil into the gap: packed in 0.1–3 s. A scrape frees dust as a carve does. |
| F | What a loose fill drags | **wrong law** | The line gives it the undisturbed soil's cohesion: 0.453 N·m on dry crust at every speed. Only the bell's spin presses loose grains together, so their drag goes with ω²: at most 0.027 N·m at 5,140 rpm, a grind's order, 0.061 at the hover's speed, 0 at rest. |
| P | Packing to the solids | **no agent for it** | The line packs the fill on to 1.85 N·m. Nothing presses soil into a gap 50 times longer than it is wide; a fill past the loose one is thrown out of its open ends in milliseconds. |
| B | A bind | **does not happen to a turning rotor** | A drag that falls with ω² cannot stop a rotor: 0.5–1.1 % of the torque left at the hump. |
| L | Soil pressed in by the bell's own load | **bounded, under the scrape's own drag** | At most F × 4.05 mm (wet) or F × 6.25 mm (dry), 36–56 % of the scrape's μ·F·R that the sim already charges, and only while an opening bears on the soil. |
| R | A stopped rotor against the ESC's start | **loose dirt holds nothing; a plastic fill can** | Loose grains have no hold at rest. A plastic soil filling the gap holds c·A_face·r_s: 0.014–0.408 N·m on the wet and saturated sets, against the start's 0.040 N·m (Bluejay 0.21) or 0.258 (BLHeli_S). It gets in only where the load fails the soil. |
| H | The dirt's heat | **correct as is** (the path) | Drag times ω into the rest of the motor, as flown. A full gap gives 14 W at 5,140 rpm and 50 W at the hover's speed. At the adverse bound it brings a coil's short 8–15 % sooner. |
| X | The wear on the magnets' face | **nothing in a flight** | 0.005–0.07 µm/s under a full layer; the plating lasts 220–2,800 s of it. |
| O | What ends a grind | **the motor's heat, on every soil** | A coil shorts at 52–56 s milling dry crust at the hover's command and at 1.6–1.8 s under full command (§7.1). The gap does not rub before 199 s by the law's values, and never binds. |

**In short.** Soil that a blade carves is thrown outward; it cannot fly to the hub. What reaches the motor is dust the wash carries, a few hundred-thousandths of the carved soil, and none when the ground is wet. A layer of it rides the magnets, held by the spin alone. Filled, it rubs with a drag that falls with the square of the speed and dies at rest, so it warms the motor and never stops it. The line's dirt was a brake of half the motor's torque from two-thirds of a gram. With the derived law the pilot's ordering comes out of the physics: the props load the motors, the motors overheat, and they fail one after another by their own loads. Dirt gets inside and does little.

## 1. The line as it is (model 128, reproduced by hand)

`Contact/MotorHealth.cs`. The gap is the stator's face times the air gap: 14.61 cm² × 0.3 mm = **0.438 cm³**, 0.64 g of dry crust at its bulk density, 1.16 g at its solids (the cap).

- **Entry.** A carve's swept mass and a turning bell's scraped soil (Archard, k 3·10⁻³) each enter by A_open/(2π·d²), d their distance, at least the can's radius.
- **A disc sinking at 0.1 m/s into dry crust packs the gap at 64.4 mm, after 47.5 cm³ = 69 g, in 0.64 s** (the mean share 0.93 %). Held 20 mm deep: 0.71 %, 90 g, 1.34 s. The shares are of volume, so the times are the same on every soil.
- **The scrape:** 19.8 % of the scraped soil. A bell bearing 13 N on dry crust at the hover's speed packs its gap in 0.39 s; at the idle in 2.7 s; on meadow sod in 0.12 s.
- **The drag.** Under a full gap: none. Full: c·A_face·r_s. Then more soil packs it to its solids, where it adds μ·c·N_c·A_face·r_s.

| Soil | Dry: bridged / packed, N·m | Wet | Saturated |
|---|---|---|---|
| dry crust | 0.453 / 1.850 | 0.272 / 0.942 | 0.136 / 0.387 |
| meadow sod | 0.136 / 0.450 | 0.082 / 0.232 | 0.041 / 0.097 |
| tilled | 0.045 / 0.185 | 0.027 / 0.094 | 0.014 / 0.039 |
| dirt track | 0.679 / 2.426 | 0.408 / 1.246 | 0.204 / 0.518 |

Against 0.810 N·m, the most the motor has left at stick 0.4 (w27-grinding §3.3). On the stiff soils the packed gap stops the rotor; the start's 0.040 N·m cannot turn it again; the motor stays cold. That is the upturned drone's known-red note (2.43 N·m on the dry track) and the review's 0.64 s.

## 2. The motor: its gap, its openings, its pockets

From `drone.json`'s internals (each labelled there) and the drawn bell (`tools/blender/generators/drone.py`, `_motor` and `_vents`).

| Part | Value |
|---|---|
| Radii | stator 15.5 mm, magnets' face 15.8, back iron 17.3, can inside 18.3, outside 18.6 |
| The stack | 8–23 mm above the base; the bell 6–32 mm |
| The gap's mouth | an annulus 0.3 mm wide, 29.5 mm², at each end of 15 mm: 50 times longer than wide |
| Top vents | drawn: six, r 9.0–14.6 mm, half open, 208 mm². `drone.json`: 376 mm² (r 6.0–18.3 mm, 40 % open, *assumed*), 319 mm² of it outside the prop's Ø18 mm hub |
| The lip's slit | drawn 2.0 mm, 234 mm²; `drone.json` 0.5 mm, 58 mm² (*assumed*). The base is Ø34 mm under a Ø37.2 mm bell, so the slit faces outward, not down |
| The ring above the stack | the bell's wall runs 7.5 mm on to its roof, outside the magnets' face: 1.17 cm³, 2.7 gaps, at a larger radius than the gap |
| The prop | its blades turn 4.55 mm above the bell's top; the hub (9.1 mm), the nut (3 mm) and the shaft's end (7 mm) stand over the vents' centre |

Two facts decide most of what follows. The gap is the tightest and one of the innermost passages of a spinning cup. And every opening is either under the prop's hub and roots (the vents) or a thin slit that the bell's own fan blows out of (the lip).

## 3. How soil reaches the gap

### 3.1 The throw (*derived*)

A blade section at radius r moves at u = ω·r along the tangent. Soil it strikes leaves between two limits: off its face's normal with no friction (u·sin θ, mostly across the disc toward the motor's side), and carried at the section's own velocity (u along the tangent). The friction cone between them is atan μ = 31° wide on dry crust.

| r/R | θ | At the hover: u | Off the face, of it along the axis | At 5,140 rpm: u, off the face |
|---|---|---|---|---|
| 0.989 | 9.1° | 102.2 m/s | 16.2, 16.0 m/s | 67.6, 10.7 m/s |
| 0.854 | 10.6° | 88.2 | 16.2, 15.9 | 58.4, 10.7 |
| 0.651 | 13.7° | 67.3 | 16.0, 15.5 | 44.5, 10.6 |

Every direction in that cone has a part along the tangent and none toward the hub. A grain that leaves radius r with no inward speed only moves away from the axis. So the carve's soil passes the motor no nearer than its own inner radius. To meet the can at all, a grain would have to leave within a few degrees of straight inward; the throw lies 90° from that, less the few degrees a swept edge tilts its face (this blade's tip is swept back, which tilts it outward).

| Depth | The carve's inner radius | Clear of the can by | To meet the can, within | The line's share there |
|---|---|---|---|---|
| 5 mm | 122.0 mm | 103.4 mm | 8.8° of straight inward | 0.61 % |
| 20 mm | 107.0 mm | 88.4 mm | 10.0° | 0.71 % |
| 40 mm | 87.0 mm | 68.4 mm | 12.3° | 0.88 % |
| 64.4 mm | 62.6 mm | 44.0 mm | 17.3° | 1.18 % |

**The direct share is 0** at every depth short of 108 mm, where the bell itself is in the ground. This holds upright, on a side and on the back: the throw is the blade's, not gravity's. A rotor sunk flat in its own pit throws the soil to the pit's wall; the motor stands in the eye.

What comes back does so by the air, or by the bell's own contact.

### 3.2 The dust (*published*, with one *assumed* step)

- **Dry soil.** Of the mass abraded from dry clods, 14–27 % is suspension-size dust, under 0.1 mm (Mirzamostafa et al. 1998, wind-tunnel abrasion of Kansas soils). A blade at 60–100 m/s breaks soil harder than saltating sand does, so 20 % is taken with the published range as its bound, and the soil's own silt and clay (1 − `sand_share`, 0.6–0.8) as its ceiling.
- **Wet soil.** Water films bind grains past w′ = 0.0014·clay² + 0.17·clay, 4.0 % by mass at 20 % clay (Fécan et al. 1999, Eq. 14). The wet sets hold 15.6–23.8 % and the saturated 24.8–57.5 %, which raises the erosion threshold 2.7–4.4 times (Eq. 15). Their carved soil leaves as crumbs and clots. **No dust is taken from a wet or saturated set** (*assumed* from that threshold).

### 3.3 The air's route (*derived*; its named values *assumed*)

All of a carve's dust is taken to pass once through its own rotor's disc, evenly. That is the bound: upright it must come back round with the wash, and on its back the inflow crosses the carve first. The disc moves 537 l/s at the hover (10.6 m/s through 507 cm²).

1. **Carried grains.** The air over the vents is the hub's wake: 0.4 of the disc's mean speed (*assumed*, 0.2–1.0). The blade roots there are 16.5 mm tall across the flow and pass 388 times a second; they strike what crosses slower than 6.4 m/s and throw it on toward the bell's top, 4.55 mm below. They are taken as no filter (*assumed*, the adverse end). A grain then has to cross the 1.5 mm roof before a spoke arrives: 0.31 of them do. The openings are 8.49·10⁻³ of the disc. Grains through a vent land on the stack's top, where the gap's mouth is 0.22 of the openings (29.5 mm² beside 102 mm² of slot voids, *derived* from `drone.json`'s slot note).
   - **Carried: 0.4 × 0.31 × 8.49·10⁻³ × 0.22 = 2.4·10⁻⁴ of the dust.**
2. **Pumped fines.** The bell is a fan: its air turns at about half its speed, so the lip's slit stands 14 Pa under the vents and 10 cm³/s goes through the gap (0.34 m/s; laminar, 36 Pa for each m/s; Taylor number 36, under 41.2). But the room above the stack is a centrifuge. Grains over 0.9 µm are thrown to the ring outside the magnets before the air reaches the gap's mouth, and 0.04 % of the dust is finer.
   - **Pumped: 8·10⁻⁹ of the dust.** At the bound (the air inside at the bell's full speed, every grain taken as fine): 8.2·10⁻⁵.

| The share of a carve's dust that reaches the gap, E | Least | **The law's values** | The adverse bound |
|---|---|---|---|
| | 4·10⁻⁹ | **2.38·10⁻⁴** | 1.46·10⁻³ |

| Soil (dry) | Of the carved soil into the gap: the law / the bound | The line | Carved to fill the gap: the law / the bound / the line |
|---|---|---|---|
| dry crust | 4.8·10⁻⁵ / 1.2·10⁻³ | 7.1·10⁻³ | 13.3 kg / 543 g / 90 g |
| meadow sod | 4.8·10⁻⁵ / 8.8·10⁻⁴ | 7.1·10⁻³ | 11.0 kg / 600 g / 74 g |
| tilled | 4.8·10⁻⁵ / 8.8·10⁻⁴ | 7.1·10⁻³ | 9.7 kg / 525 g / 65 g |
| dirt track | 4.8·10⁻⁵ / 1.2·10⁻³ | 7.1·10⁻³ | 14.7 kg / 600 g / 99 g |

**By the drone's pose.** Upright, a vent's grains land on the stack's top and the mouth's share applies. On its side or on its back they fall to the turning roof or wall and are thrown to the ring outside the magnets; only the pumped fines reach the gap (1.5·10⁻⁹ of the soil, 8.2·10⁻⁵ at the bound). **The law flies the upright's share for every pose**: one number, adverse for the other two.

### 3.4 The motor's own scrape

A turning bell on the ground slides at ω·R and breaks soil off (the line's Archard volume stands). That soil is dragged along the bell's motion and thrown out along the ground. The bell's side has no opening. The lip's slit is the fan's outlet. So a scrape's soil reaches the gap as a carve's does: by its dust, through the air. The scraped mass takes the same share.

What the bell's load can press in directly is §5.

## 4. What loose grains do in a turning gap (*derived*)

### 4.1 What can enter

Clay is under 2 µm, silt 2–50 µm, sand 0.05–2 mm (USDA). The 0.3 mm gap passes clay, silt and the fine sand. The table's stones (3.5–35 mm) never enter, nor do clods until they are broken. The dust of §3 is all fine enough.

### 4.2 Where they sit

Grains that turn with the bell are pressed outward at ω²·r: 462 g at a grind's 5,140 rpm, 1,056 g at the hover's speed, 2,483 g at full throttle. They go to the outermost surface they can reach: the ring outside the magnets' face above the stack, and inside the stack the magnets' face itself. Never inward.

- **A layer thinner than the gap rides the magnets and touches nothing.** The line has this right.
- **It stays where it lands.** A cylinder's face gives a grain no push along the axis; the layer's slope of repose would hold 4.9 mm of it at the middle of the 15 mm face, and the gap allows 0.3.
- **At rest the fines stay too.** Grains under about 30 µm are held to a surface by more than their weight (Geldart's group C, *recalled*). A grain of magnetite stays for good, but a soil holds 0.1–0.2 % of it (*recalled*): micrograms in a flight.

### 4.3 What a full layer drags

The line's cohesion is the strength of undisturbed, bonded crust. Dust that came through the air has none of it. The only thing that presses loose grains together in a turning gap is the bell's own spin: a full layer bears ρ_b·ω²·r·g on the magnets, 2.0 kPa at 5,140 rpm and 4.5 kPa at the hover's speed.

**The law: a full layer drags at most T = μ·m·ω²·r̄·r_s**, its whole centrifugal weight borne on a sliding face, μ the soil's kinetic friction on a smooth part.

| rpm | A full layer's pressure | Its most drag (dry crust) | Its heat | The line |
|---|---|---|---|---|
| 2,030 (the hump at stick 0.4) | 0.31 kPa | 0.0042 N·m | 0.9 W | 0.453 N·m |
| 5,140 (a grind's order) | 1.97 kPa | 0.0268 N·m | 14.4 W | 0.453 |
| 7,768 (the hover) | 4.51 kPa | 0.0612 N·m | 49.8 W | 0.453 |
| 11,912 (full throttle, static) | 10.59 kPa | 0.1439 N·m | 179.5 W | 0.453 |

It is an upper bound on purpose. The face the grains press on turns with them, and the stator's face they rub is where their pressure is nil. A cake the spin has pressed keeps a strength of a quarter to a half of that pressure (a cohesive powder's flow function, *recalled*): 0.026–0.051 N·m at the hover, inside the bound's 0.061.

### 4.4 Why it cannot bind

Against the most torque the motor has left under the low-rpm limit, each at its own speed:

| Command | Torque left, at | A full layer's most drag there | The line's |
|---|---|---|---|
| 0.405 (stick 0.4) | 0.810 N·m, 2,030 rpm | 0.0042 N·m, 0.52 % | 0.453 N·m, 56 % |
| 0.449 (the hover) | 0.895 N·m, 2,240 rpm | 0.0051 N·m, 0.57 % | 51 % |
| 1.000 | 1.807 N·m, 4,470 rpm | 0.0203 N·m, 1.12 % | 25 % |

A drag that falls with ω² lets go as the rotor slows. A bind needs a hold that stands at rest, and loose grains have none.

### 4.5 What clears it

If the gap were held full and sheared right through, the grains' collisions would carry the stress (Bagnold 1954, whose rig was this one: grains sheared between a turning and a still cylinder):

| Grain | At the hover: pressure, drag | At 5,140 rpm | At 2,030 rpm | The layer clears in |
|---|---|---|---|---|
| 5 µm | 1.7 kPa, 0.012 N·m | 0.005 N·m | 0.001 N·m | 36 ms |
| 20 µm | 27 kPa, 0.198 N·m | 0.087 | 0.014 | 9 ms |
| 60 µm | 246 kPa, 1.784 N·m | 0.781 | 0.122 | 3 ms |

That stress also goes with ω². And the gap is not held full: both its ends are open. The same collisions throw the grains out along the axis at their own speed γ̇·d, in milliseconds, down to a layer that no longer fills the gap. Soil arrives at 3 mg/s by the law's values and 78 mg/s at the bound (milling dry crust at 0.1 m/s); a 20 µm layer would clear at 71 g/s. So **a fill past the loose one is not kept**, and the packed state the line flies has nothing to make it.

## 5. Wet soil, and the bell's own load (*derived*)

### 5.1 A plastic soil in a slit

A plastic soil pressed at its own bearing pressure c·N_c enters a slit of width g only to L = N_c·g/2 = **0.77 mm**, whatever its strength (the push c·N_c·g meets the walls' 2·c·L). That is 5 % of the gap's length from a mouth. Pressing does not pack this gap.

Sheared by turning magnets it is different: a soil already yielding across the gap has no yield left along it, and flows through (a yield-stress fluid sheared one way flows the other with no threshold: Ovarlez et al. 2010, *recalled*). So a turning rotor with an opening pressed on soft mud pumps mud through its gap and out of the lip's slit.

### 5.2 What the load can push in

The bell's top is 1,087 mm². Under a load F it presses the soil at F/A_top, and the soil yields to it only if c·N_c is less. So the soil that the load can push in is never stronger than the load could fail:

| | The gap's drag under a load F | Of the scrape's own |
|---|---|---|
| Wet: c ≤ F/(A_top·N_c) | T ≤ F·A_face·r_s/(N_c·A_top) = **F × 4.05 mm** | 36 % |
| Dry: grains carrying F/A_top from a mouth to the open end | T ≤ ½·μ·F·A_face·r_s/A_top = **F × 6.25 mm** | 56 % |
| The bell's scrape, which the sim charges already | μ·F·R_can = F × 11.16 mm (a top face's own lever is ⅔·R: F × 7.44 mm) | |

A bell bearing 22 N: its scrape, as flown, 0.246 N·m; the gap under that load at most 0.089 N·m more (wet) or 0.138 (dry), while it bears, and nothing when the load is gone.

- **The dry row is slow to arrive.** The layer is fed from the mouth by the grains' own shear mixing, which fills 15 mm in 134 s for 20 µm dust and 15 s for 60 µm (*recalled* diffusivity, about 0.05·d²·γ̇). It is not built.
- **The scrape law's lever already overcharges** a top-face contact by F × 3.7 mm, most of either row.

### 5.3 A stopped rotor against the ESC's start (D-186)

Loose dirt holds nothing at rest: its drag is the spin's. A full dry gap under gravity alone resists 5.8·10⁻⁵ N·m.

A plastic soil that fills the gap holds c·A_face·r_s; under the roof, c·(2π/3)(r_o³ − r_i³). The start gives 0.040 N·m past Kt·I0 on Bluejay 0.21, and 0.258 N·m on BLHeli_S 16.7 and Bluejay 0.20.

| Soil, level | c | The gap holds | The roof | A bell bearing 22 / 49 N fails it? | The hub's face sinks at 14 / 49 N | Held against |
|---|---|---|---|---|---|---|
| dirt track, wet | 18.0 kPa | 0.408 N·m | 0.223 | no / no | 1.1 / 4.0 mm | every start |
| dirt track, saturated | 9.0 | 0.204 | 0.111 | no / no | 2.3 / 8.0 | Bluejay 0.21 |
| dry crust, saturated | 6.0 | 0.136 | 0.074 | no / yes | 3.0 / 10.6 | Bluejay 0.21 |
| burnt field, saturated | 3.0 | 0.068 | 0.037 | yes / yes | 4.6 / 15.9 | Bluejay 0.21 |
| meadow sod, saturated | 1.8 | 0.041 | 0.022 | yes / yes | 6.1 / 21.2 | Bluejay 0.21, by 3 % |
| tilled, saturated | 0.6 | 0.014 | 0.007 | yes / yes | 22.8 / 79.7 | none: every start turns it |

The loads: a quarter of the drone's weight, 13.9 N, and that with a rotor's own full thrust pressing it down, 48.7 N (the most a bell can bear at rest; the hub and the shaft's end carry part).

- The bell's top reaches the soil only when the hub's face is 9.1 mm in, and a stopped prop's blades bear before that. Under the drone's weight that happens on tilled soil alone, whose hold is the least.
- **With a rotor's full thrust pressing it down, the upturned drone takes mud into its low motors on every saturated set but the track.** Turning, they shear it for at most F × 4.05 mm, 0.197 N·m at 48.7 N, and pump it out.
- **Stopped with it** on crust, yard litter or the burnt field, a rotor is held against Bluejay 0.21's start: the ESC tries three times and stops, and the motor is cold. Out of order, not failed (D-186).
- A stiffer mud, the track's, gets in only by a crash's own force.

**A wedged grain** (not built). A sand grain locks between two walls only if its long side is within 1/cos(atan μ) of the gap, 0.30–0.35 mm, lying thinner than the gap to have entered. Such a quartz grain crushes at about 9 N (*recalled*, the order of 100 MPa). A turning rotor holds 26.5 J at the hover and crushes it for 0.27 mJ: the grit a pilot hears. At rest it holds 0.084 N·m: one grain holds Bluejay 0.21's start, and BLHeli_S's crushes three. How often one lies so needs a grain-shape count no source gives.

## 6. The heat and the wear

- **The heat's path is correct as flown:** the dirt's drag times ω goes into the rest of the motor, which carries the magnets and passes heat to the windings (D-083's first law). A motor maker lists dirt between the stator and the magnets as a cause of a hot motor, not of a stopped one (EMAX's FAQ).
- **Its size:** a full gap gives 14 W at 5,140 rpm and 50 W at the hover's speed, beside 153 W of copper loss in a grind of dry crust. At the adverse bound, with the gap full from 8 s, a coil shorts at 46–50 s on dry crust where it does at 52–56 s clean.
- **The wear** (Archard, three-body, *recalled* coefficient 10⁻³; nickel plating about HV 300 and 15 µm): a full layer bears 2.9–15.5 N on the magnets and wears 0.005–0.067 µm/s. The plating lasts 2,788 s of it at 5,140 rpm and 224 s at 11,912 rpm. A flight's dirt does not reach the magnets' steel. Not built.

## 7. The outcomes, by hand

### 7.1 A rotor milling 20 mm deep at 0.1 m/s of feed

The other three at the hover, from the air's 15 °C. Re-printed since the groove landed (1.6d, model 131): its sheet flings each bit of soil from the radius it is cut at, so a mill asks more and turns 5–7 % slower than this table first said (dry crust 4,830 rpm where it had 5,140). No outcome moved. "Rubs from" is the gap full. A bind is a load that no speed holds.

| Soil, level | Command | As it mills | The line: packs at | The line: bridged, then packed | Derived: rubs from (the law / the bound) | Derived: then | A coil shorts (margin 25–5 K), the motor fails | With the bound's dirt |
|---|---|---|---|---|---|---|---|---|
| dry crust, dry | hover's | 4,830 rpm, 58.2 A | 0.64–1.34 s | 0.453: 3,035 rpm; 1.850: **stops** | 199 / 8.1 s | 0.023 N·m: 4,745 rpm, no bind | 51.6–56.2 s, 59.3 s | 46.3–50.4 s, 53.1 s |
| dry crust, dry | full | 9,425 rpm, 130.3 A | 0.64–1.34 s | 0.453: 7,845 rpm; 1.850: **stops** | 199 / 8.1 s | 0.085 N·m: 9,140 rpm, no bind | 1.6–1.8 s, 1.8 s | 1.5–1.7 s, 1.7 s |
| dry crust, saturated | hover's | 4,320 rpm, 63.9 A | 0.64–1.34 s | 0.136: 3,850 rpm; 0.387: 2,950 rpm | never: no dust | no bind | 35.7–38.8 s, 41.0 s | the same |
| meadow sod, dry | hover's | 5,205 rpm, 54.0 A | 0.64–1.34 s | 0.136: 4,660 rpm; 0.450: 3,335 rpm | 199 / 10.8 s | 0.017 N·m: 5,140 rpm, no bind | 70.0–76.8 s, 81.1 s | 63.2–69.1 s, 72.9 s |
| meadow sod, saturated | hover's | 4,500 rpm, 61.9 A | 0.64–1.34 s | 0.041: 4,355 rpm; 0.097: 4,155 rpm | never: no dust | no bind | 40.5–44.0 s, 46.5 s | the same |
| tilled, dry | hover's | 5,450 rpm, 51.2 A | 0.64–1.34 s | 0.045: 5,260 rpm; 0.185: 4,675 rpm | 199 / 10.8 s | 0.021 N·m: 5,360 rpm, no bind | 87.9–97.3 s, 103.3 s | 74.7–82.2 s, 86.8 s |
| tilled, saturated | hover's | 4,610 rpm, 60.7 A | 0.64–1.34 s | 0.014: 4,560 rpm; 0.039: 4,470 rpm | never: no dust | no bind | 43.8–47.7 s, 50.3 s | the same |
| dirt track, dry | hover's | 4,625 rpm, 60.5 A | 0.64–1.34 s | 0.679: **stops**; 2.426: **stops** | 199 / 8.1 s | 0.019 N·m: 4,550 rpm, no bind | 44.3–48.2 s, 50.9 s | 40.7–44.2 s, 46.6 s |
| dirt track, saturated | hover's | 4,220 rpm, 65.0 A | 0.64–1.34 s | 0.204: 3,520 rpm; 0.518: 2,400 rpm | never: no dust | no bind | 33.3–36.2 s, 38.3 s | the same |
| dirt track, saturated | full | 8,305 rpm, 141.7 A | 0.64–1.34 s | 0.204: 7,670 rpm; 0.518: 6,670 rpm | never: no dust | no bind | 1.3–1.4 s, 1.4 s | the same |

- **On every soil, dry or wet, heat ends the grind.** By the law's values the gap does not rub before 199 s of this feed, which is 13 kg of soil and 20 m of sink: it does not happen. At the adverse bound it rubs from 8–11 s, costs 60–95 rpm, and brings the coil's short 8–15 % sooner. It never binds.
- **Nothing in the derivation is tuned to that order.** The share moves the first rub between 8 s and never; the bind's absence does not depend on the share at all (§4.4).
- **The line** stops the rotor on dry crust, the dirt track, yard litter and the burnt field, and on crust and the track when wet. On the soft soils its own packed gap only slows the rotor (0.10–0.49 N·m, dry).
- The script prints all ten soils at both commands.

### 7.2 A crash from 1 m

What a rotor carves and a bell scrapes in a crash is the run's. Per unit of it:

| | The line | Derived: the law's values / the bound |
|---|---|---|
| 10 g of dry crust carved by a rotor | 11.1 % of a fill | 0.075 % / 1.84 % |
| 100 g | a full gap | 0.75 % / 18.4 % |
| A turning bell on the ground | packed in 0.1–3 s | dust, as a carve |
| Wet or saturated ground | the same shares | none by the air; the load's push as §5 |

The review counted 97 packed gaps of 128. By the law's values none of them rubs: a crash carves grams, and a fill needs kilograms. A rotor that has stopped holds no loose dirt and starts. A plastic soil rammed in by the crash holds it as §5.3's table says.

### 7.3 The drone on its back under throttle (the pilot's case)

D-186: rotors turning in the ground from the start, from the hover's temperatures (80 / 73 °C).

| Load | A, rpm | A coil shorts (25–5 K) | The motor fails | The loose dirt's most drag |
|---|---|---|---|---|
| The most a grind can ask at stick 0.4 | 79.0, 2,030 | 7.3–8.7 s | 9.8 s | 0.0042 N·m, 0.52 % of the torque left |
| At the hover's command | 87.3, 2,240 | 4.2–5.0 s | 5.6 s | 0.0051, 0.57 % |
| At full command | 178.4, 4,470 | 0.5 s | 0.5 s | 0.0203, 1.12 % |
| Saturated track, 20 mm at 0.1 m/s, hover's command | 65.0, 4,220 | 21.2–24.1 s | 26.2 s | none: no dust |
| Saturated track, 0.3 m/s, hover's command | no speed holds it: the rotor stops | | | none |
| Dry track, 0.1 m/s, hover's command | 60.5, 4,625 | 29.7–33.6 s | 36.3 s | 0.020 N·m |
| Dry track, 0.1 m/s, full command | 133.7, 9,085 | 0.9–1.0 s | 1.1 s | 0.077 N·m |

- **The motors fail by heat, sooner with more throttle, each by its own feed.** The pilot flies in saturated ground (the saved setup): no dust at all.
- A bell that bears on the ground adds its scrape's drag and heat, as flown; the gap under that load at most 36 % more (§5.2).
- Under full throttle on saturated ground the low motors do take mud (§5.3): at most 0.197 N·m while they bear, against 1.807 N·m left at full command. Stopped and armed again, they may be held by it. That is 1.11b.
- **On the line** each gap packs within a second of its bell or its prop meeting the soil (2.43 N·m packed, dirt track, dry), past every torque above. The rotor stops, the start cannot turn it, and the motor stays cold. That is the case's known-red note.

## 8. Randomness

No new draw.

- The grain sizes and the moisture are the soil's own: the dust's share is the table's level (dry or not) and a published share of it.
- The gap's dirt no longer decides an outcome, so no draw of it could be seen in one. The dust's share over its whole published range (14–27 %) moves the first rub by −26 to +43 % and nothing else.
- What makes the motors fail "one after another" is already drawn or calculated: each rotor's feed and depth, `soil.cohesion` a groove, each winding's resistance and Kv, `motor.winding_hot_spot`.
- If 1.11b is built, the soft soils' hold against the start sits within 3 % of it on saturated sod. Each motor's drawn Kv and friction decide that, as they should.

## 9. A D-entry for the orchestrator

D-083's dirt clause reads: soil in the gap adds "rubbing drag and raise the gap's friction; enough of it binds the motor". Proposed amendment:

1. **Soil reaches the gap as dust, by the air,** from the prop's carve and the motor's scrape, on dry ground only.
2. **A full gap rubs by the bell's own spin:** its drag goes with the square of the speed, heats the motor, and is nil at rest. It does not bind a turning rotor.
3. **A plastic soil that the bell's own load or a crash presses in** drags while it bears and can hold a stopped rotor against its ESC's start. Built as 1.11b, which may follow the pilot's build.
4. The upturned drone's motors fail by heat (D-186, unchanged).

## 10. The build units

Model numbers are the line's next at landing. Each unit re-runs `w27_dirt.py` and pins its tests to what it prints, re-records the goldens it moves and audits them case by case (TST-02), keeps a switch that flies the law before it (its known-wrong), and edits only its own lines of `known-red.txt`.

| Unit | Files (its fence) | Waits on | Runs beside | Model, tag, format |
|---|---|---|---|---|
| **1.11a The gap's dirt: what enters, what it drags** | `Contact/MotorHealth.cs` (`Scrape`, `Carve`, `Share`, `Enter`, the dirt block of `Step`, the class comment), `Contact/ContactSpec.cs` (three shares, a switch), `Log/LogHeader.cs`, `Tests/HeatTests.cs` (two tests), `Tests/HeatScenarios.cs` (the scenarios' "packed" column reads band 8 as before) | **1.6d** (the groove: it holds `Contact/` now, and its tests pin a grind this unit lengthens) | 1.9a, 1.9c, 1.9d, 1.9e, 1.9f | model +1; header tag 56 (the shares, the switch); no step change (the record's dirt mass and drag stay) |
| **1.11b A plastic soil pressed in by the bell's load** | `Contact/MotorHealth.cs`, `Contact/ContactModel.cs` (the bell pair passes its load and its opening's reach), `Contact/ContactSpec.cs` (a switch), `Tests/BellMudTests.cs` (new) | 1.11a; 1.9d and 1.9f (`ContactModel.cs`) | 1.9b, 1.9c, 1.9e | model +1; the switch in the header's contact entry; no step change |

- **The order in `Contact/`:** the blade at rest (landed, model 128), the groove (1.6d), then **1.11a at once, beside 1.9a**. They meet only in `ContactSpec.cs`'s field list, the header's pins and `known-red.txt`. The flight's wetting level is not in the spec (*as built*): `ContactModel` keeps its `Moisture` and hands it to `MotorHealth`'s constructor, one argument; `PropStrikes.cs` is untouched.
- **1.11a lands before 1.9b's proof.** 1.9b must show field soils milled for 10 s with no break, and 1.6d's own test asks for a rotor still turning after 2 s. On the line's dirt both end at 0.64–1.34 s.
- **Before a build reaches the pilot: 1.11a.** Without it no grind outlasts a second and the upturned motors stay cold. 1.11b may follow the build: it acts on a rotor at rest in mud, and under load by at most F × 4.05 mm (0.089 N·m at 22 N, 0.197 at 48.7 N). It does not change the pilot's case as D-186 states it, rotors turning from the start; it changes what a second arming finds.

### 1.11a The gap's dirt

- **The law** (§3.3, §3.4, §4.3, §4.5):
  - **Entry.** Of a carve's swept mass and of a scrape's Archard mass, on a dry set only: Δm = m × `DustShare` × `VentPassage` × `MouthShare` × A_open/(π·R_prop²). With 0.20 (*published* range 0.14–0.27), 0.12512 (0.4 × 0.3128: the hub wake's air *assumed*, the spokes' passage *derived*) and 0.22425 (*derived*), the share is 4.762·10⁻⁵. A flight on wet or saturated ground gives 0.
  - **The fill.** The gap holds at most its loose fill, V_g of soil, each soil at its own bulk density (their volumes add). More is thrown out and not counted.
  - **The drag.** Under the fill: 0. At the fill: T = μ·m·ω²·(r_s + g/2)·r_s, μ the soils' mass-weighted kinetic friction, ω the rotor's speed. Its heat T·ω into the rest of the motor, as now.
  - **Gone:** the cohesion's bridge, the packing to the solids, `Share`'s half space. The bind law (`MotorBound`) is untouched; the dirt no longer reaches it.
  - **Logged as now:** each motor's dirt mass and drag a step; band 8 once, when the layer first fills the gap.
- **The known-wrong:** a switch that flies model 128's dirt, bit for bit.
- **Tests** (`HeatTests`, literals from the hand's §10):
  - `TheGapTakesTheDustsShareOfDrySoil`: 10 g of dry crust carved puts 476.2 µg in the gap; wet and saturated, 0. The known-wrong: 70.7 mg at 20 mm.
  - `AFullGapRubsByTheSquareOfTheSpeed` (replaces `DirtInTheGapDragsThenBinds`): filled, dry crust holds 635.5 mg and drags 0.0012, 0.0042, 0.0268, 0.0612 and 0.1439 N·m at 1,094, 2,030, 5,140, 7,768 and 11,912 rpm, and 0 at rest; meadow sod 525.9 mg, 0.0380 N·m at 7,768 rpm; the dirt track 701.2 mg, 0.0563. After ten fills the mass is the fill's. The rotor is never bound. The known-wrong: 0.453 N·m at every speed, then bound.
  - `TheDirtsDragHeatsTheMotor`: 49.8 W into the rest at the hover's speed, 179.5 W at 11,912 rpm.
  - `WetGroundPutsNoDustInTheGap`: the same flights on the dirt track, a prop carving it and a bell scraping it, put dust in the gap when it is dry and none in Rain or Severe rain.
  - `ATurningBellOnTheGroundIsRubbedByItsDirtAndNotBound`: a bell under 10 N on the dirt track for 5 s, its gap clean and full: never bound, the drag the hand's at the rotor's own speed. The known-wrong packs and binds it.
  - `TheHeaderKeepsTheGapsDust`: the entry's round trip; a log without it reads the switch off.
  - `AGrindOutlastsItsDirt`: a rotor milling dry crust for 10 s with its gap full and clean, on 1.6d's groove: the rub takes 86 rpm after 1 s and 96 after 10 s, each within 10 %, and binds nothing. The known-wrong packs the gap and stops.
- **`known-red.txt`:** `HeatTests.UpsideDownOnTheGroundWithThrottleTheMotorsFailOneAfterAnother` is re-read. Its note's cause "dirt packs the left bells' gaps before they start" goes; what remains is D-186's restated start, 1.9e's. `HeatTests.TheUpturnedMotorsReplayBitForBitAndAllocateNothing` counts the gaps' packing among its health events: re-pinned on what the run shows.
- **`fb` proof:** `--grind` before and after (the packed gaps, the bound rotors, the shorts and the failures by their times); `--grind tip-in` on dry crust, meadow sod and the dirt track once the groove is in: a rotor mills 10 s unbound; `--damage`'s crashes: the gaps that rub, against the review's 97 of 128.
- **Goldens:** those whose props or bells meet a soil, by the audit. A flight that meets none is the line's bit for bit.

### 1.11b A plastic soil pressed in

- **The law** (§5):
  - A bell pair on a wet or saturated set whose patch reaches an opening (its half-width √(2·R·δ) at least the line's distance to the lip or the top), bearing F.
  - If F/A_top > c·N_c the soil enters and fills the gap: it drags c·A_face·r_s, turning or at rest.
  - A turning rotor that no longer bears throws it out (the spin's head empties 15 mm of sheared mud in about a quarter of a second: taken at once). A stopped rotor keeps it until it has turned.
  - Dry soil under load: not built (§5.2).
- **Tests** (`BellMudTests`, literals from the hand's §7): a bell bearing 22 N (20.2 kPa) on saturated meadow sod takes it in and drags 0.041 N·m; on the saturated dirt track (46 kPa to fail) nothing enters. At rest a gap full of saturated burnt-field soil holds 0.068 N·m: Bluejay 0.21's start fails three times and stops, BLHeli_S's turns it. The known-wrong (the switch off): no hold.
- **Goldens:** the tipped landings in rain, by the audit.

## 11. Assumptions, and what is not built

**Assumed** (each a named value, tunable; the bound in brackets):

- The dust's share of dry soil a blade breaks, 0.20 [0.14–0.27, *published* for clods abraded by saltating sand; the ceiling the soil's silt and clay]. No dust from a wet or saturated set.
- All of a carve's dust passes once through its own rotor's disc, evenly [the bound].
- The air's speed over the vents, 0.4 of the disc's mean [0.2–1.0]; the blade roots as no filter [the bound].
- The mouth's share of the stack's top, 0.224, from the slot's 157 mm² and fill 0.35 of `drone.json`'s copper note; the upright's share flown for every pose [the bound].
- The air inside the bell at half its speed [0.3–1.0], which sets the pumped fines; the dust's median grain, 20 µm [5–50]. Both only move a term that is 10⁻⁴ of the other.
- The loose fill at the soil's bulk density (0.40–0.60 solid; loose packing is 0.55).
- A full layer's whole centrifugal weight on a sliding face [the bound].
- `drone.json`'s air gap, 0.3 mm, and its openings, 430 mm² (both *assumed* there).
- For 1.11b: the remoulded soil's yield taken as the set's cohesion [its upper end]; the load spread over the bell's whole top.

**The share's spread.** Between the least and the bound E spans five orders. The law's value stands on two assumed numbers (the hub wake's air, the roots as no filter). No outcome depends on which end is true: §7.1 gives both.

**Not built, with its size:**

- **Dry soil under the bell's load:** at most F × 6.25 mm, after minutes of bearing (§5.2).
- **The wedged grain** at rest: 0.084 N·m a grain against Bluejay 0.21's 0.040 (§5.3).
- **The fill's place.** Dust lands first near the mouth, so a ring a few millimetres long rubs before the whole face does, with that share of the drag (at most 0.007 N·m at the hover).
- **Magnetic grains,** 0.1–0.2 % of a soil: they stay for good; a flight gathers micrograms.
- **The wear** on the plating (§6) and on the end turns' enamel behind a full ring.
- **Mud on the bell's outside** and plugged vents as lost cooling.
- **Stems and fibres wound round a shaft:** the stems' law's, not this note's.

**Two findings for other owners:**

- **The drawn bell and `drone.json` disagree on the openings:** 208 mm² of vents and a 2.0 mm slit drawn, 376 mm² and 0.5 mm in `open_area_m2`'s note. The law reads `drone.json`. The asset artist's and the physics engineer's to settle; either moves the share by under two times.
- **The motor is one sphere in the contact model.** Its top face, its hub and its lip are not contacts of their own. 1.11b's "an opening bears" is read from the pair's place along the axis, as the line's scrape reads it.

## 12. Sources and proof

- **Published, read here:** Fécan, Marticorena and Bergametti 1999, Annales Geophysicae 17: 149–157 (Eq. 14 and 15, read in the paper); Mirzamostafa, Hagen, Stone and Skidmore 1998, Soil Sci. Soc. Am. J. 62: 1351–1361 (the 14–27 %, from its abstract); the Bagnold number's regimes, 40 and 450 (an encyclopedia's page); EMAX's brushless motor FAQ ("Check for dirt or debris in between the stator and magnets", under a hot motor).
- **Published, recalled, not read here:** Bagnold 1954, Proc. R. Soc. A 225: 49–63 (the constants 0.042 and 0.32); Wroth and Wood 1978 (a remoulded soil's 1.7 kPa at its liquid limit, the order of the saturated sets); Geldart 1973 (group C); a cohesive powder's flow function of 2–4 (Jenike; Schulze 2008); Rabinowicz's three-body wear coefficients; Ovarlez, Barral and Coussot 2010, Nature Materials 9 (a yield-stress fluid under two shears); a quartz grain's crushing stress (McDowell and Bolton 1998; Nakata et al. 2001); soils' magnetic susceptibility (Dearing 1999); Scott 1960 and Onoda and Liniger 1990 (packings 0.64 and 0.55); granular self-diffusion in shear (Savage and Dai 1993); the Taylor–Couette limit 41.2.
- **Not found:** a published air gap for a 3115-class motor (`drone.json`'s 0.3 mm stays *assumed*); any measurement of soil in a small outrunner's gap.
- **As the line cites them:** Prandtl's N_c; Archard; `surfaces.json`'s sources.
- **Pilot:** D-083's words; P26, P47; the saved setup (1.7 kg, severe rain).

```
python tools/flightbench/handcalc/w27_dirt.py     # exit 0; key lines:
  the gap: the stator's face 14.61 cm² × 0.3 mm = 0.438 cm³, 0.64 g of dry crust at its bulk density, 1.16 g at its solids (the cap)
  a disc sinking at 0.1 m/s into dry crust packs it at 64.4 mm, after 47.5 cm³ = 69 g carved, 0.64 s; the mean share 0.93 %
    held 20 mm deep: the share 0.71 %, 62 cm³ = 90 g to pack; at 0.1 m/s of feed 46.2 cm³/s, 1.34 s
    dry_crust       0.453 / 1.850             0.272 / 0.942       0.136 / 0.387
    dry_crust     13 N at the hover's  7768 rpm:   5.74 cm³/s scraped, the gap packs in  0.39 s
      20.0             107.0                        88.4                         10.0                                       0.71
    the law    the air over the vents 0.4 × 10.6 m/s; past the roof's spokes 0.31; the vents' share of the disc 8.49e-03; the mouth's share of the stack's top 0.22: carried 2.38e-04
    the least 4.22e-09, the law's 2.38e-04, the bound 1.46e-03
    dry_crust        0.80       5.9e-10 /  4.8e-05 /  1.2e-03                     7.1e-03              13.3 kg /    543 g /   90 g
      5140      4534 (  462)           1.97                                 0.0268              14.4     0.453   a grind's order, hover's command
    command 0.405: 0.810 N·m at 2030 rpm; the full layer's most drag there 0.0042 N·m, 0.52 %; the line's 0.453 N·m,  56 %
       20            27.35    0.198      10612                 0.087                     0.014                       8.9
  a plastic soil pressed at its own bearing pressure c·N_c enters a slit of width g only to L = N_c·g/2 = 0.77 mm, whatever its strength (c·N_c·g = 2·c·L): 5 % of the gap's length from a mouth
    wet, c ≤ F/(A_top·N_c):  T ≤ F·A_face·r_s/(N_c·A_top) = F × 4.05 mm
    dirt_track   saturated     9.0     0.204         0.111          no  / no                         2.3 /   8.0                     Bluejay 0.21
    dry_crust    dry         0.449    4830   58.2   66.9   |  0.453    3035 rpm  78.4 A;  1.850   the rotor stops    |     199 /   8.1   0.0228    4745 rpm  59.1 A, no bind       |   51.6- 56.2   59.3     46.3- 50.4   53.1
    dirt_track   saturated   0.449    4220   65.0   92.1   |  0.204    3520 rpm  72.9 A;  0.518    2400 rpm  85.5 A   |  never: no dust            as it mills, no bind           |   33.3- 36.2   38.3    the same
    the most a grind can ask, command 0.405         79.0   2030        7.3-  8.7                9.8                 0.0042, 0.52 %
  1.11a: the gap 438.3 mm³; the dust's share 0.2; a vent's passage 0.4 × 0.313 = 0.125; the mouth's share 0.224; the openings over the disc 8.486e-03: E = 2.381e-04 (with the pumped fines 2.381e-04); so of dry soil carved or scraped 4.762e-05 enters, of wet or saturated 0
    dry_crust  : the loose fill 635.5 mg, μ 0.6; bridged, its drag N·m at rpm: 0.0012 at 1094, 0.0042 at 2030, 0.0268 at 5140, 0.0612 at 7768, 0.1439 at 11912; the known-wrong (the line) 0.453 at every speed
```

## 13. As built (1.11a, model 132)

The law is section 10's, with one argument more (the flight's `Moisture`, from `ContactModel.AttachBells`) and each soil filling the gap at its own bulk density. The tests hold the hand's literals to the last printed digit.

**Milling, flown on the groove and the ESC's clock** (models 131 and 132). One rotor 20 mm deep slides its disc at 0.795 m/s, which by the groove's sums cuts what a sink at 0.1 m/s cuts there. No stones, no wear, the file's own motor and soil strength, a hot-spot margin of 24.6 K. "Hand" is the script's 9.4: section 7.1's mill with the current following the heat and the pack's sag, at 25 K.

| Soil, level, command | At 1 s: flown (hand) | Model 128's dirt | The law: a coil shorts (hand), then | The bound: full at (hand); shorts, fails |
|---|---|---|---|---|
| dry crust, dry, hover's | 4,578 rpm, 57.6 A (4,675, 56.7) | full 1.45 s, stops 1.61 s, 20 °C | 59.2 s (61.8), fails 62.5 s | 8.0 s (8.1); 55.8, 59.0 s |
| dry crust, dry, full | 8,190 rpm, 113.0 A (8,352, 113.7) | full 1.45 s, stops 1.74 s | 2.9 s (3.1), fails 3.3 s | not full by then |
| dry crust, saturated, hover's | 3,989 rpm, 63.3 A (4,143, 61.8) | full 1.45 s, stops 3.18 s | 45.6 s (49.0), fails 49.4 s | no dust |
| meadow sod, dry, hover's | 5,005 rpm, 53.3 A (5,066, 52.8) | full 1.45 s, stops 7.65 s | 74.3 s (76.3), fails 78.1 s | 10.9 s (10.8); 70.1, 73.8 s |
| dirt track, dry, hover's | 4,337 rpm, 59.9 A (4,456, 58.8) | full 1.45 s, stops 1.53 s | 52.5 s (55.5), fails 55.6 s | 8.0 s (8.1); 50.4, 53.4 s |
| dirt track, saturated, hover's | 3,859 rpm, 64.5 A (4,036, 62.9) | full 1.45 s, stops 1.89 s | 43.3 s (46.8), then the rotor stops at 45.6 s and does not fail | no dust |

- **Every row holds but one end.** The gap does not fill by the law's values (it holds 195–206 mg when a dry grind ends), nothing binds, and heat ends every grind, 3 to 8 % sooner than the hand. On the saturated track the rotor whose coil has shorted has too little torque left for the mill: it stops 2.3 s later, its ESC gives up, and its winding has cooled to 176 °C at 110 s: shorted, not failed. Section 7.1 has it failing at 38 s.
- **Section 7.1's own times to a short are 6–23 % sooner than the flown ones,** 45 % under full command: it holds the cold motor's current for the whole grind. That is why 9.4 was added.
- **The full gap's part** (`HeatTests.AGrindOutlastsItsDirt`): 85 rpm after 1 s (hand 86) and 92 after 10 s (hand 96), when the rub has warmed the motor too.
- **Before the groove landed** this table was flown on a scratch merge, against a sheet that flung the soil from each station's middle: 108 and 125 rpm, where the hand then had 105. Those numbers are superseded.
