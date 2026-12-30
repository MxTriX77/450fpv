# W27: grinding props wear, load and heat their motors, designed (`w27-pilot-flight` 1.6)

The pilot, after flying model 113 (ledger P47): "when you grind props they get damanged, as well as motors overheat because it requires more power for rotating against what the props are grinding at, and eventually pretty soon the get our of order, or one buy one - semi random semi calculated realistically as always. or they break".

`docs/reviews/w27-prop-damage.md` diagnosed this at model 116 and proposed designs G (the soil) and E (the ESC), on a two-blade plant with a 0.11 Ω chain. This note re-derives both on the line as it is, adds the heat's limits and the ESC as built, and cuts the work into build units. **Design and hand arithmetic only: no sim code and no `drone.json` value changed.**

- **Branch:** `unity/physics/physics-integration-2--w27-grind-design`, off the line at 8316370d (model 124, log format 75, header tags to 48).
- **The hand numbers:** `python tools/flightbench/handcalc/w27_grinding.py` prints every number here (§10 holds its key lines). It reads `drone.json`, `surfaces.json` and the cells' model as they are, so it is re-run when the blade sheet takes three blades.
- **Measured on the line** (model 124, `fb --grind-one`, `fb --aero-validation motor-prop`): §1.
- **Labels:** *pilot*, *measured* (a bench or the sim's bench), *published*, *derived* (worked here), *assumed*.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| G1 | A blade at rest on soil | **design G1 holds, on another strength** | It bears on the table's tip law (the legs' own, q_t·z/z_ref), not on c·N_c. A tip sinks 6–9 mm on dry crust and 15–24 mm on saturated sod under 5–15 N. On the line it bears nothing and the disc lies 106 mm in. |
| G2 | The groove a turning blade cuts | **design G2 holds, made exact** | A pass pays for the soil the disc's motion brought in since the last pass: 0.41 cm³ a millimetre of sink at 20 mm, against 5.2 cm³ every pass on the line. Without it a rotor at the hover's speed stops in its first pass. |
| G | What grinds | **the fling, not the crush** | At the hover's speed 99 % of a pass's work is throwing the soil. A rotor milling dry crust at 0.1 m/s settles at 5,300 rpm and 53 A, at 0.3 m/s at 3,100 rpm and 78 A. A metre a second stops it. |
| E | The ESC on a slow or held rotor | **design E holds; three things move** | The firmware is Bluejay, not stock BLHeli_S (§3.1). A held rotor draws 5.1 A (25.7 A on BLHeli_S's constants) for three (four) starts of 1.54 s, then nothing until a disarm. The limit also acts in every spin-up below 4,961 rpm. |
| E | The torque a grind can ask | **new: the hump** | Under the low-rpm limit the motor's torque peaks: 0.81 N·m at 2,030 rpm and 79 A at stick 0.4, 1.81 N·m at 4,470 rpm and 178 A at full command. A load past it collapses the rotor to a stop. |
| H | The motor's heat | **the law correct as is; its first limit is misread** | 220 °C is the wire's 20,000-hour class, not a failure. A coil shorts where its hot spot passes the cut-through (300 °C). From a warm hover the stick-0.4 hump shorts a coil at 7–9 s where the line does at 3.9 s; at full command both are under a second. |
| A1 | Asphalt | **moves with E** | Each jam now drops the ESC out of run for 0.1 s and into a start at 2 % duty. The "jam the motor drives through" at stall current is gone. Re-flown by the units, not designed here. |
| 67 A | Full throttle against the ESC's 60 A | **limited by heat over time, never a fault** | On model 124 the current is 72 A at once, 64 A at 5 s and 60–61 A from 10 s (§6). That is inside the rating's 80 A for 10 s and then at its 60 A. The motor's heat is the first limit: its magnets pass 120 °C after 15 s from a warm hover. |

**In short.** The line's soil stops a rotor whole in one pass, and its ESC then feeds a stalled motor 89 A until a coil shorts at 4 s (§1). The real machine does neither. A turning rotor mills only what its motion feeds it and slows under the load, drawing more current the harder it is fed: that is the pilot's overheating. A rotor fed past the hump, or held from the start, stops and is tried three times at a few amps and then left alone: that is the pilot's "out of order". Which rotor goes first follows its load and three drawn numbers (§7).

**Corrected 2026-12-25 (`docs/reviews/w27-dirt.md`).** This note says the motor's heat ends a grind (§2.3, §5.2) and does not count the gap. As flown on the line (model 128) the gap's dirt ends it first: a disc sinking at 0.1 m/s packs its gap after 69 g of crust, 0.64 s in (1.34 s held 20 mm deep), and the packed gap's 1.85 N·m stops the rotor cold. §5.2's times are the heat law's own; they are what ends a grind once unit 1.11a replaces the dirt law. They are also the two-blade sheet's: on three blades `w27_grinding.py` prints 66–73 s where §5.2 has 77–85 s (milling dry crust at 0.1 m/s: 5,140 rpm, 54.7 A).

## 1. The line as it is (model 124, measured)

`fb --grind-one <surface> <stick> 1 10`: the pilot's setup at 1.7 kg rolled 90° onto its left side, settled 2 s, armed 0.5 s, the stick held 10 s.

| Ground, stick | What happens | Motors |
|---|---|---|
| dry crust 0.4 | rl and fl jam at 0.028 s and 0.033 s (the pass's work 107 J and 81 J against the rotor's 2.0 J and 1.5 J), the gap packs at 0.029 s, bound at 0.030 s | 89.0 A and 86.7 A mean; a coil shorts at 3.97 s and 5.37 s; windings 281 °C and 263 °C at 10 s |
| meadow sod 0.2 | rl and fl jam at 0.041 s and 0.047 s (35 J and 28 J against 0.8 J and 0.6 J), packed and bound at once | 51.1 A and 48.9 A mean; windings 82 °C and 76 °C at 10 s |
| asphalt 0.4 | 242 and 287 jams on rl and fl, each driven through; the drone rolls to 180° | rl 42.2 A mean, a coil shorts at 4.27 s, the motor fails at 5.20 s |

`fb --aero-validation motor-prop` (the same build): the 1.7 kg hover at 46.00 % duty, 42.85 % mixer, 7,768 rpm, bus 24.00 V and 46.2 A. Full throttle run to rest: 14.16 kgf at 11,912 rpm, **60.1 A a motor at 19.01 V**. The 67.1 A in `drone.json`'s note is model 121's, before the cells (§6).

**What changed under the model-116 designs:**

| Since 116 | What it moves |
|---|---|
| The three-blade tables, R 0.096 Ω (model 121) | The hover is 25.1 A at 7,768 rpm (was 20.2 A at 9,453). Every stall current is 15 % higher at one voltage. |
| The cells (model 124) | The bus sags 3.9 V at once and 6.0 V after 10 s at full throttle. Hand currents use the cells. |
| The legs' tip law (`tip_resistance_pa`, w17-four-legs) | A second soil strength is in `surfaces.json`: a tip's penetration resistance, 0.06–5 MPa. Design G1 predates its use for anything but the legs. |
| Four contact passes (model 123) | A resting blade's pairs are judged four times a step. G1's cap sits inside that loop. |
| The bearings (model 118) | A resting blade's load already reaches the shaft and the bearings. G1's soil pairs feed the same path. |
| The blade sheet | Still two blades (`props.blades` 2). Part 2 of 1.3d makes it three. §4 says what waits for it. |

## 2. Design G on the line

### 2.1 G1: a blade at rest bears on soil

**Still holds:** a blade at rest in soil takes a contact whose force is capped by the soil's strength, and it sinks while the load passes the cap.

**What moves: the strength.** Model 116 took Prandtl's surface strip, c·N_c (103 kPa on dry crust). The line's table now carries a measured kind of number for exactly this case, a small tool pushed into the ground: the tip law, q(z) = q_t·z/z_ref with z_ref 25 mm (*assumed* values inside *published* penetrometer ranges, `surfaces.json`, w17-four-legs design 1). The legs' tips stand on it. A blade's tip in the same soil must meet the same soil, so G1 takes it.

**The law** (per blade, over its immersed part):

- F_max = (q_t / z_ref) · ∫ z dA over the blade's plan in the soil, the plan seen along the face's normal.
- For a blade lying in a plane normal to the ground at β to it, pressed δ deep at its tip: each span strip of length du at u from the tip is h·cos β·du wide in plan and δ − u·sin β deep, h = c·sin θ + t·cos θ the section's frontal height (`PropStrikes.Section`'s, at no body speed). The tip's end face adds fill·c·t·sin β at δ.
- For a blade lying flat on the ground the plan width is c·cos θ + t·sin θ and the whole strip is at one depth.
- The pair's force is min(the spring's, F_max). Capped, the pair's slack grows to depth − F_max / k_n: the dent (the pair's existing `Slack`). It holds while the blade lies in it and shrinks as the blade lifts, so pressing back into its own hole costs the soil's work again.
- Across the blade's motion the immersed part also meets the soil's cut, c·N_c·h·ℓ (ℓ the immersed length), beside the pair's friction. This is the plough `PropStrikes.Grind` already applies to a blade held in a carve (*assumed* to add).
- Each edge's pair bears on half the section. As built (1.6c, after its review): a section's plan rises with its chord by H = c·cos θ·cos β, each bit of it at its own depth, so the lower edge's half counts z/H of itself until the section is in, z its lowest point's depth, and the upper edge's half its own depth z − H. The two add up to ∫ z dA exactly.

**With three blades the prop stands on two tips.** A prop on edge turns until two blades share the load, 60° either side of straight down, each 30° to the ground (*derived*: the lowest hub of a three-spoke wheel). The hub stays 65.0 mm up less the sink (63.5 mm for the blades' middle line, and the 1.5 mm a tip's lowest corner hangs under it), and the bell is clear of the ground. A two-blade prop turns level and bears on nothing: the bell rests and the hub is 21 mm up.

| Soil | q_t, MPa | Sink at 5 / 10 / 15 N a tip, mm |
|---|---|---|
| dry crust: dry / wet / saturated | 3.00 / 0.90 / 0.45 | 5.8, 7.5, 8.8 / 9.1, 11.9, 13.9 / 11.9, 15.5, 18.2 |
| meadow sod and weeds: dry / wet / saturated | 1.50 / 0.45 / 0.23 | 7.5, 9.8, 11.4 / 11.9, 15.5, 18.2 / 15.5, 20.3, 23.7 |
| tilled: dry / wet / saturated | 0.40 / 0.12 / 0.06 | 12.5, 16.3, 19.0 / 19.8, 25.8, 30.0 / 25.8, 33.4, 38.8 |

(*derived*, on the three-blade sheet, the depth of the tip's lowest point; the known-wrong is the line: no contact, 106 mm.)

Spreading a section's whole frontal height evenly over its chord's rise is an approximation. On the sheet's real section, the NACA four-digit outline its fill comes from (*assumed* uncambered), the same integral gives 4.8 and 5.9 mm at 5 N on dry crust with the leading and the trailing edge down, and 23.8 and 25.8 mm at 15 N on saturated sod. A prop on two tips has one of each. The table lies within 8 % of their mean, over it on dry crust and under it on saturated sod.

**A prop standing on its tips does not start.** To turn, the drive must lift the prop's share of the drone over a tip: W·R·sin 60° = 1.43 N·m at 13 N a prop (*assumed* share: about a quarter of the side-lying drone's 56 N on each low prop, the legs' tips the rest). The start gives 0.040 N·m (Bluejay 0.21) or 0.258 N·m (BLHeli_S) past Kt·I0 (§3), which turns the prop only under 0.4 N or 2.3 N of share. So a drone armed on its side does not grind. Its low rotors are tried and stopped, and stay cold. The free rotors still spin up and roll it over. This is what a real drone does with a prop in the dirt.

**Files:** `Contact/ContactModel.cs` (Sense's skip of soil for blades, line 4478; Forces' blade branch, lines 1342–1354; `YieldsToBlade`'s comment), `Contact/ContactSpec.cs` (a switch for the known-wrong).

### 2.2 G2: the groove

**Still holds:** the soil a pass removed is gone, and a later pass meets only soil outside it.

**Made exact: a pass pays for what the disc's motion brought in.** Between two passes the disc moves a little. The new soil is what its blades' sections sweep by that motion (*derived*, to first order in the motion over R):

- a **sink** d_n along the meeting direction: ΔV = d_n · Σ h_k·Δx_k, with Δx_k the chord length station k cuts at the face, 2·(√(r_hi² − r_m²) − √(r_lo² − r_m²));
- a **slide** d_t along the face in the disc's plane: ΔV = d_t · Σ h_k·Δr_k;
- an **axial** move d_a out of the slot's width: ΔV = |d_a| · A_seg, the blades' flat faces against the slot's wall;
- each sum over the stations between the face's chord r_m and the tip, h_k as G1's; the total held to the whole segment's volume h_c·A_seg, which is the line's pass.

The work is the existing carve's on that volume: q·ΔV of crush and ρ·ω²·Σ(ΔV_k·r_k²) of fling (design 5's m_f·v², each station's soil at its own radius), the stone draw, the wear, the dirt into the gap and the impulses all scaled with it. The tip slide's speed ratio no longer scales the volume, since the motion is the volume now; it still sets the fling's speed and the attack. A pass that jams widens the envelope by the share it carved, and by the rest as its pending work is paid. Nothing else in `Pass` changes.

**The groove's state** (one a rotor, beside `Pending`): the face (object, shape, surface); its frame, fixed when it opens (the meeting direction, the blade's motion there, the axis); the envelope of the hub's travel in that frame (the deepest sink, the slide's two ends, the axial two walls); its drawn strength (§7). A pass reads its motion past the envelope and widens it. A pass on another face, or with the axis tilted more than h_c/R from the frame, opens a new groove. A rotor back in its own slot pays nothing.

**As built (1.6d, model 131, on the three-blade sheet; `PropStrikes.Carves`, `Contact/GrooveMemory.cs`).** Of the law above the first sentence is kept: a pass pays for the soil its blade cuts that no pass has cut. The first-order sums are gone. Two builds read them past an envelope of the hub's travel, and both cut soil for free or charged it twice (PR #436's reviews: a slot kept as one box at one depth paid 17–28 % of the soil under a disc rocking as it sank, nothing on the way back beside its slot, and the whole wedge again each time the rim left the soil). What is built is the geometry itself.

**What is cut** (*derived*). A blade's pass sweeps the solid of revolution of its sections about the rotor's axis: the annulus from its root to its tip, h(r) = c·|sin θ| + t·|cos θ| thick about the disc's plane (16.5 mm at the root, 4.3 mm at 0.84 R and 1.0 mm at the tip on this sheet). The soil a rotor has cut is the union of those solids over its passes, inside the soil. A pass pays for the part of its own solid that is in the soil and not yet in that union: q·ΔV of crush and ρ·ω²·∫r²dV of fling over that part, each bit of soil at its own radius about the axis.

**What the rotor remembers** (*derived*; `GrooveMemory`, one a rotor):

- **A frame fixed in the soil** where the rotor first cut: the blade's motion at the face, the meeting direction, the axis.
- **A lattice of 2.5 mm cells** in that frame's plane, 128 × 128 (0.32 m), laid like bricks: each column is set off along the meeting direction by eighths of a cell, so the rim's lowest arc comes into the cells by eighths of a row. A frame opened by a disc lying within 26° of flat has cells of 5 mm: its cut is the disc's whole face, and a pass reads every cell of it.
- **In each cell the runs along the frame's axis that are cut there,** two at most.

A pass reads the cells whose middle its blade covers. Its solid's run in a cell is about the disc's plane through the cell's column, h/cos φ long (φ the disc's tilt from the frame, h the height of the station the cell's middle lies in). The soil's part of a run is the face's plane's, spread over the cell's footprint. What is not yet in the cell's runs is the pass's soil there, and joins them. A pass that jams cuts the share its rotor's energy paid, and the rest as the motor pays the crush left (design 6).

The memory is fixed in size (0.5 MB a rotor, and as much again to undo one pass, built once), uses + − × ÷ √ only, and is not in the log: a replay re-flies it, and the record keeps the groove's depth and strength as before. A pass costs its cells: 11–16 µs for a cut 20 mm deep (300 cells), 42–97 µs at 60 mm, 75–153 µs for a disc lying flat on its 5 mm cells, and two to three times the flat disc's for one just past 26° from flat, on 2.5 mm cells (161–176 µs with half the disc in the soil, 236–297 µs with its hub 30 mm under). All *measured* on the bench laptop with other jobs running, beside the 380–440 µs the contacts and strikes of a milling step take there.

**Exact for** every motion that leaves one or two runs in a column, to the lattice's quadrature. That is any continuous sweep (a sink, a slide, a move along the axis, a roll, a turn, any of them together, out of the soil and back), and two cuts side by side.

**Its bounds** (the hand's section 4b; `GrooveMemoryTests` holds the memory to a voxel soil of 0.4 mm, `GrooveSoil`, cut by the same solid pose by pose):

- **The lattice's quadrature.** The same rule by hand, against the solid's own integrals, over 200 placements of the disc on the lattice (rms / the most, %):

| Depth | A first cut | The cut's area (a move along the axis) | ∫y dA (a roll) | ∫\|x\| dA (a turn) |
|---|---|---|---|---|
| 5 mm (two rows of cells) | 4.4 / 16.4 | 3.4 / 13.1 | 3.4 / 13.1 | 5.7 / 23.0 |
| 20 mm | 0.32 / 0.90 | 0.69 / 1.98 | 0.71 / 2.06 | 1.23 / 3.52 |
| 40 mm | 0.12 / 0.38 | 0.29 / 0.85 | 0.32 / 0.95 | 0.46 / 1.23 |

- **The rim's lump.** A cell is cut over its whole footprint or not at all, so each cell the rim crosses puts the cut's edge within half a cell: Δ²/√12 of area (rms), √(arc/Δ) of that along the rim's arc in the soil (the table's 0.69 % of the area at 20 mm). A phase that cuts a run ℓ at the rim is off by up to three times that over it, 3·√(arc/Δ)·Δ²/√12·ℓ: 0.08 cm³ for a sink or a slide 20 mm deep (the rim cells' 2 mm of height), 0.52 cm³ for a roll of 0.1 rad (ℓ = R·tan 0.1), 0.28 cm³ for a turn of 0.1 rad, 0.21 cm³ for 5 mm along the axis. It weighs most where a phase cuts only a crescent thinner than a cell over a long run: a disc that sank 2 mm in its last swing and is then rocked in place cuts 2.06 cm³ by the voxels and 2.25 by the memory (1.81 on the rig, from another place on the lattice). It has no sign: over a motion's phases it does not add up (ten swings of a disc rocking as it sinks sum to the voxels' within 0.1 %).
- **Every phase of every motion below is within 2 % and that lump** of the voxels' soil, and so is its ∫r²dV. The tests assert that bound; the figures are what they read.

| The motion (a disc on edge in the ground, 20 mm deep unless said) | The memory, cm³ | The voxels, cm³ |
|---|---|---|
| A sink of 5 mm; then a slide of 50 mm; back; 30 mm past the start | 2.58; 4.08; 0; 2.45 | 2.61; 4.07; 0; 2.44 |
| A slide of 50 mm at 10 mm, back, a sink to 20 mm, the slide again | 1.02, 0, 2.95, 2.46 | 1.03, 0, 2.94, 2.45 |
| Rocked ±0.05 rad in place, rolled: the two wedges; every later swing | 10.50, 10.50; 0 | 10.60, 10.61; 0 |
| The same, turned about the meeting direction | 2.37, 2.37; 0 | 2.41, 2.42; 0 |
| Then sunk 10 mm and rocked again, rolled: the sink; the two deeper wedges | 3.00; 9.02, 9.02 | 2.97; 9.07, 9.06 |
| The same, turned | 3.43; 3.99, 3.99 | 3.41; 4.03, 4.03 |
| Rocking ±0.05 rad while it sinks from 5 to 25 mm, rolled: swings 1 to 10; in all | 2.50–4.14; 34.2 | 2.49–4.18; 34.2 |
| The same, turned | 0.72–2.20; 14.4 | 0.71–2.22; 14.3 |
| Slid 50 mm, stepped 1 / 4 / 20 mm along its axis, slid back beside its slot | 1.28 / 2.56 / 2.56 | 1.31 / 2.57 / 2.58 |
| The step itself, 1 / 4 / 20 mm | 1.55 / 7.13 / 37.0 | 1.55 / 7.10 / 36.8 |
| Rolled until the rim is out of the soil and back, twice (5 mm deep to 0.35 rad; 20 mm to 0.65) | 4.94, 0, 0, 0; 74.0, 0, 0, 0 | 4.77, 0, 0, 0; 73.3, 0, 0, 0 |
| A roll in place to 0.5 rad, by tenths; back | 20.8, 19.3, 16.0, 11.4, 5.70; 0 | 20.9, 19.1, 15.8, 11.1, 5.48; 0 |
| A turn in place to 0.5 rad, by tenths; back | 4.72, 4.74, 4.85, 4.87, 4.92; 0 | 4.81, 4.81, 4.81, 4.81, 4.81; 0 |
| Circles of the hub, 5 mm in radius, in three planes: laps 2 and 3 | 0 | 0 |
| A creep at a hundredth of the step | the same within 0.5 % | |
| Four seeded sequences of twelve mixed moves, one a lift out and back | the running sums within the bound | |

On the rig, the law's own passes against the same voxels (`GrooveTests.ItsPassesPayTheVoxelsSoilAndItsWork`): rocking while it sinks, rolled out of the soil and back, and back beside its slot are the voxels' soil and q·V + ρ·ω²·∫r²dV of work within 3 % and the lump.

**What it forgets,** each named with its number (`GrooveMemoryTests.WhatTheMemoryForgetsIsNamed` and `AFrameKeepsTheCellsItWasOpenedWith`):

- **What leaves the window.** The window follows the disc's cut by the least shift and keeps 0.32 m, so what is kept behind the disc is that less its chord in the soil: 0.18 m at 20 mm deep, 0.105 m at 60 mm. Slid 0.25 m and back at 20 mm, the last 50 mm are still held; the rest of the first slot has left and is paid again: 2.36 cm³ where the slide out paid 14.5. At 60 mm a slide of only 0.15 m and back pays 4.07 cm³ again of 48.9 (the review's reading). A slide one way is exact: 400 mm at 20 mm deep cuts 23.18 cm³ against the kerf's 23.24.
- **What lies behind a frame.** Past 60° from its frame's axis a column would run along the disc's own plane, so a new frame opens holding only the slot the disc stands in. Turned back, the disc pays again what it cut before, the wedge and its first slot at most, and so it does on every later swing wider than 60°, not once (rolled 1.15 rad from 80 mm deep, back and out again: 978, then 1,022 and 978 cm³ where the soil asks nothing). A tumble straight through is exact, and a rock that straddles the 60° line pays once.
- **A frame the disc leans from.** After a roll in the soil the disc leans from its frame, and a column crosses its slab askew, over h·tan φ of radius; the run is read by the station at its middle. Each end is then off by the stations' change over half of that, up to 0.24 mm at the tip for a lean of 0.8 rad (*derived*). Small phases read off by it, either way:

| In a frame the disc leans from | The memory over the voxels: soil, ∫r²dV |
|---|---|
| 0.8 rad, 80 mm deep: a sink of 3 mm | −10.9 %, −11.0 % (0.866 cm³ against 0.971) |
| 0.8 rad, 60 mm deep: 3 mm along the frame's axis | −3.3 %, −6.1 % (7.25 cm³ against 7.50) |
| 1.0 rad, 80 mm deep: 3 mm along the frame's axis | −3.8 %, −8.3 % |
| 0.4 to 1.0 rad, 60 and 80 mm deep: the first 4 mm along the disc's own axis, by millimetres | −0.1 to +3.2 % of the soil |
| 0.96 rad (55°), 10 to 18 mm deep: rolls of 0.05 and 0.1 rad | +6 to +10 %, +6 to +11 % |
| The same: a sink of 3 mm, over 40 placements on the lattice | −21 to −3 % of the soil |

  The sums stay within 4 %, or 6 % where the rolls are most of them. The cut's volume where it stands is not moved (0.6 % in a frame it leans 0.8 rad from), and past 60° the frame is set again.
- **A frame keeps the cells it was opened with.** A disc within 26° of flat opens a frame of 5 mm cells, and is read on them until it leans 60° from that frame, so on a disc stood up to as much as 86° from flat. Its cut is then a row or two of cells deep and a small phase is lumpy, by where the disc falls on the lattice. Opened 20° from flat, its rim 10 mm deep, and stood up 55° about its lowest rim point, a 3 mm sink (0.46 cm³) reads 0.54 to 1.14 of the voxels' over 40 placements, 24 % rms; the review's own placement read +26 %. On 2.5 mm cells the same motion would read 0.76 to 0.89, 18 % rms, which is the leaned frame's own; opened from 27°, on those cells, it is 13 % rms off. The lump does not add up: that sink, 5 mm more, a slide of 20 mm and rolls of 0.05 and 0.1 rad sum to 1.05–1.07 of the voxels' at every placement, on either cells, and what they are over is the rolls' in a leaned frame (above). A drone rolled up off its back reaches it.
- **A third run in one column** joins the nearer of the two there, and the soil between those two then reads as cut. A third slot set down between two others 10 mm apart pays 3.3 of its 4.7 cm³ (its own widening toward the run it joined is free), and the way through to that run nothing where the soil asks 4.6 cm³; the way to the other run is paid. It takes three separate set-downs within the lattice's window, each more than a blade's height from the others along the axis. Nearer one of two, it joins that one: 3 mm from the first and 9 mm from the second, it pays 15.1 of 17.5 cm³ over the slot and both ways through (`AThirdRunJoinsTheNearer`).
- **An undone pass can leave its frame behind.** A pass that would turn past 60° sets the frame again, and if it then meets a stone or stops short its soil is uncut but the new frame stays. It is harmless, because the pass that follows cuts the same sweep.

- **A touch** (1.9d). A pass whose tip is less than a cell past the face reads the cells whole, whatever its depth, so it is held to its blade's own solid there (`w27-strikes.md` 7). Slid along at a depth d under half a cell it still pays for more than its kerf over many passes, (d + w)²/(4·w) for d, w half a cell: 3.6 times the 9 mm³ of 90 mm at 0.1 mm deep; from 1 mm down it is the kerf's within 9 %.
- **One blade alone** (1.9d) is cut whole across its width, its sections' frontal height at every point of it: three times the plastic's own volume for a blade that stands, and exact for one that has moved on by its width.

**What moved with it:**

- **A first pass in uncut soil** pays its blade's solid there by its stations, 4.72 cm³ at 20 mm (0.485 J of crush, 62.2 J of fling at the hover's speed). The older carve's pass took the centroid station's height over the whole segment, 5.71 cm³ and 78.0 J, and still does without the groove.
- **The fling is read where the soil is cut.** A soil point under the face sees the blade's radius fall as the disc sinks, so it is cut wider only where a station is thicker than every one outboard of it, on that station's outer circle. The sums first built put each station's share at its own middle radius along the face's chord: the same volume, less moment.

| Depth | A millimetre of sink, J: as first built / where it is cut | A millimetre of slide, J |
|---|---|---|
| 5 mm | 1.71 / 1.78 | 0.106 / 0.110 |
| 10 mm | 3.30 / 3.57 | 0.291 / 0.310 |
| 20 mm | 5.61 / 6.61 | 0.739 / 0.844 |
| 40 mm | 8.37 / 11.90 | 1.72 / 2.28 |

- **A pass pays its own bite.** The soil between the last pass's place and its own, not the kerf at its end times the move (36 % over for a bite from 3 to 6 mm, 16 % from 13 to 18 mm).
- **A blade cuts only inside its own reach,** and at the same pose a taller blade cuts its own.
- **A tilt needs no rule of its own.** A roll of 0.1 rad at 20 mm cuts 20.8 cm³ and a turn 4.72, against tan 0.1·∫y dA = 21.4 and tan 0.1·∫|x| dA = 4.83 by hand (the rim rises as the disc rolls: the voxels say 20.9 and 4.81).

**The tests' 10 % on speed and current is a motor's drawn spread,** not a tolerance on the law. Seed 1's front-left motor winds 106–108 mΩ against the table's 96, and its rotor turns 3–8 % under the hand's. The passes' own soil and work are held to 5 % and less.

**Near the hump a pass's lump stops the rotor early.** A pass pays its whole fling at the speed it enters with (p7f-damage design 6, every carve's rule), not as the rotor slows in it. Above the hump this costs little: 4,476 rpm against 4,575 at 0.1 m/s and 20 mm deep (*derived*: the hand's section 4b on the measured blade, its soil taken pass by pass and evenly). At 0.1 m/s and 40 mm it is 2,912 against 3,287; at 0.3 m/s the pass-by-pass rotor stops 28 mm deep and the even one at 40; at 1 m/s it stops between 13.9 and 31.3 mm by the first pass's phase (half of 200 phases by 17.7 mm), against 28.5 mm taken evenly. These are on the ESC's own clock (1.9e): the hand flies the firmware's register (`w27_strikes.py` section 7), which sets the limit by speed once an electrical revolution. Read from the speed itself, on model 126's blade, they were 32 mm and 952 rpm, 18.3 to 54.4 mm and 31.3 mm for the clock's 31 and 1,322, 18.3 to 35.2 and 34.2: on the clock the limit follows the slowing rotor late, so it is driven harder through the hump, and the longest stops go. Paying the fling as the rotor slows, ω' = ω·exp(−Σ r²·Δm / J), follows the even hand. It is the strikes' rule, not the groove's, so it is named and not built. **Since 1.9d (model 139) a rotor under 4,000 rpm pays along its way** (`w27-strikes.md` 7, "As built"), its fling at the speed it has there; the hand does it line by line ("as built" in section 4b): 3,314 rpm and 75.3 A at 0.1 m/s and 40 mm, 2,864 and 80.3 at 0.3 m/s and 20 mm, still turning 978 rpm at 40; and at 1 m/s it stops between 14.2 and 52.6 mm (nine phases in ten; half by 41.7), where the sim stops at 46.0.

**On the flown ESC** (1.6a, and its own clock, 1.9e) the points above the hump do not move: its limit by speed cuts the hover's duty only under 2,240 rpm. What moves is a rotor the soil has stopped. Bluejay gives it a start's 0.040 N·m, which cannot turn it out of the crush it owes, so it stays held on 4.5 A, its windings under 40 °C, where the unprotected ESC drew 83 A, until the disc is lifted clear; after three failed starts its ESC gives it up until a disarm. The soil its jam did not reach stays uncut: set back turning, the rotor pays it.

**The numbers on three blades** (the hand's section 4b prints every one the tests assert): 0.462 cm³ a millimetre of sink at 20 mm (6.61 J of fling at the hover's speed), 0.0581 cm³ of slide (0.844 J), 4.72 cm³ a first pass. Fed into dry crust at 0.1 m/s at the hover's duty, 5,116 rpm and 55.0 A as the rotor passes 20 mm (5,160 and 54.5 taken evenly; with the fling at the stations' middles the hand read 5,417 and 51.6); at 25 mm/s on stick 0.4 for 2 s, 5,391 rpm, 41.0 A and 229 J of carve (5,418, 40.7 and 227 J evenly; 5,937, 34.8 and 190 J before). Section 2.3's and section 5.2's milling rows are the design's, on the two-blade sheet with the fling at the stations' middles: a mill of dry crust draws 5–12 % more current than they say at 20 to 40 mm. The tables below are the two-blade sheet's.

| Depth | Chord | A millimetre of sink | A millimetre of slide | Every pass on the line |
|---|---|---|---|---|
| 5 mm | 70.6 mm | 0.163 cm³ (0.24 g of dry crust) | 0.011 cm³ | 0.51 cm³ |
| 20 mm | 136.8 mm | 0.413 cm³ (0.60 g) | 0.056 cm³ | 5.16 cm³ (7.5 g) |
| 40 mm | 185.0 mm | 0.765 cm³ (1.11 g) | 0.146 cm³ | 17.6 cm³ |
| 106 mm | 250.5 mm | 2.357 cm³ (3.42 g) | 0.885 cm³ | 142.7 cm³ (207 g) |

**The known-wrong** (the line): at the hover's 7,768 rpm a pass 20 mm into dry crust asks 0.5 J of crush and 70 J of fling against the rotor's 26.5 J, and at 106 mm 15 J and 1,199 J. It stops in the first pass. §1's 107 J against 2.0 J is the same law at the arming idle.

**Files:** `Contact/PropStrikes.cs` (the carve branch of `Pass`, lines 533–658; `Grind`; the groove's state), `Contact/ContactSpec.cs` (a switch, the strength's bounds).

### 2.3 What a grind is, by hand

(On the line the gap's dirt stops these rotors in 0.64–1.34 s: the correction under "In short".)

With the groove a rotor keeps turning and finds its speed where the motor's torque meets the mill's. The fling's torque is ρ·ω·Σ(…)·ż, so it falls as the rotor slows: the mill limits itself, down to the hump (§3.3).

One rotor milling dry crust 20 mm deep, the other three at the hover, the bus's first second (*derived*):

| Sink | Command | Soil thrown | rpm | Motor A | Copper, W at 20 °C | Thrust left |
|---|---|---|---|---|---|---|
| 0.02 m/s | hover's 0.449 | 12 g/s | 7,140 | 32.2 | 47 | 83 % |
| 0.05 m/s | 0.449 | 30 g/s | 6,345 | 41.1 | 76 | 64 % |
| 0.10 m/s | 0.449 | 60 g/s | 5,315 | 52.7 | 125 | 43 % |
| 0.30 m/s | 0.449 | 179 g/s | 3,070 | 78.0 | 274 | 12 % |
| 0.10 m/s | full | 60 g/s | 10,235 | 122.1 | 672 | 180 % |
| 0.30 m/s | full | 179 g/s | 6,305 | 162.0 | 1,183 | 63 % |
| 1.00 m/s | any | 598 g/s | none holds it: the rotor collapses and stops | | | |

- **The corner sags, so the controller raises its command.** A milling rotor loses thrust (43 % left at 0.1 m/s). The rate loop answers with more duty on it, toward the full-command rows: 122–162 A. This is the pilot's "requires more power".
- **Meadow sod** reads 4–7 % less current at the same feed (its bulk density 1,200 against 1,450 kg/m³): 48.9 A at 0.1 m/s, 72.8 A at 0.3 m/s.
- **The crush is under 1 % of the work at the hover's speed** and about 4 % at 3,000 rpm. The soil's cohesion matters at the start and near the hump. Above it the bulk density and the feed decide.

**The wear** (Archard on the carve's work, the existing law): 0.3–0.9 mm³/s a rotor on dry crust at the hover's command and 1.1–3.7 mm³/s at full command. A tip station (2.86 mm of span, 16.3 mm³, on each of this sheet's two blades) is gone in 36–103 s and 9–31 s. Sod, with twice the sand, wears twice as fast: 4–61 s. Breaks come from the cut's force on the stations (`Breaks`) and from stones (`soil.stones`), as before.

## 3. Design E on the line: the ESC as built

### 3.1 The firmware the class flies: Bluejay

- **The hardware** is the SpeedyBee BLS 60A 4-in-1 (D-069, *published*): "Firmware BLHeli_S J-H-40" on the maker's page (J-H-50 on resellers'), "Continuous Current 60A * 4", "Burst Current 80A(10 sec)", 23.5 g, 45.6 × 44 × 8 mm, an aluminium heat sink, and the maker's configurator link is esc-configurator.com, the tool that flashes Bluejay.
- **The pilot's quads fly DShot300 bidirectional with the RPM filter on** (`fc-profiles.md` §1, *measured* from their configurations). The sim's controller flies the same filter.
- **Stock BLHeli_S 16.7 has no bidirectional DShot.** On this MCU family it comes from Bluejay (open), or from BLHeli_M or JESC.
- **So the firmware is Bluejay** (*derived*). Its current release is 0.21.0 (2024-07-19), whose defaults are flown: rpm power slope 9, startup power 1010–1020, temperature protection off.

**Decided (D-183):** the ESC flies Bluejay 0.21.0's defaults, and `drone.json`'s `esc_disarm` is `bluejay` since model 127 (`blheli_s` to 126). The pilot's kit answer stands: the firmware is unknown to them and does not matter. Unit E builds both rule sets behind the one value. Bluejay 0.20's start is BLHeli_S's (9.8 %), and both are printed below.

### 3.2 The protections, each from its source

BLHeli_S 16.7: `bitdump/BLHeli`, `BLHeli_S SiLabs/BLHeli_S.asm`. Bluejay 0.21.0: `bird-sanctuary/bluejay` at tag v0.21.0, `src/Bluejay.asm` and `src/Modules/`. Line numbers are those files'.

| Protection | BLHeli_S 16.7 | Bluejay 0.21.0 | In the DC model |
|---|---|---|---|
| **Low-rpm power limit** (run mode) | `set_pwm_limit_low_rpm` (1681–1714): 9 × (255 div Comm_Period4x_H), held to 255 and to Pwm_Limit_Beg; on by default (328) | `set_pwm_limit` (`Power.asm`): the same, slope 9 (156) | the duty is min(command, L(ω)); H = floor(44,642.9 / rpm) on 7 pole pairs |
| **The start's limit** | Pwm_Limit_Beg 25 of 255 (`set_startup_pwm`, 1889; startup power 9, line 314) | Pgm_Startup_Power_Max, 5 of 255 (173; 25 in 0.20.0, its line 174) | the duty is at most 9.8 % or 2.0 % in the start |
| **The start's length** | 24 commutations, then 11 electrical revolutions: the counter is set to 12 and the pass that ends the startup already takes one (4433–4438 jump to 4451–4467); there slope 5 (1697–1698) and Pwm_Limit up 16 a revolution (1858–1867) | 24 (the `subb A, #24` under `run6`), then 11: the counter is 12 (808), and `startup_phase_done` (921) falls into `initial_run_phase`, which takes one (925–935); Pwm_Limit held at the start's until the end ("Lift startup power restrictions", 942–954) | 2.14 turns of the rotor |
| **The first start after the arm** | `wait_for_power_on`'s poll, every 10 ms (3980–3981), then 100 ms ("Wait to see if start pulse was only a glitch", 4000–4001) | 100 ms (`wait_for_start_nonzero`, 726–727) | every FET off for 0.105 s (the poll met in its middle, *assumed*) or 0.10 s, then the start |
| **Zero-cross timeout** | `comp_check_timeout` (2556–2570), `evaluate_comparator_integrity` (2712–2715); not in the start phases | `Timing.asm` 636–652, 771–788; the wait is extended to about 4 × Comm_Period4x, at most 16.3 ms (693–734) | run mode ends when the rotor stops within a step, or turns under 186 rpm (`run6_check_speed`, H ≥ 0xF0) |
| **A stall's count** | `run_to_wait_for_power_on_fail` (4546–4547); reset by a full normal revolution (4483) | `exit_run_mode_on_timeout` (1033–1035), only if the motor never ran; reset in `normal_run_checks` (959) | a start that ends on a timeout counts one. BLHeli_S also counts the jam of a running rotor, so three failed starts follow it, not four |
| **The restart** | power off, 100 ms (4555–4564), then `wait_for_power_on`'s 10 ms and 100 ms | `wait100ms`, then `motor_start` (1084–1085) | 0.21 s or 0.10 s with every FET off |
| **The stop** | at the 4th stall, `init_no_signal` (4576–4579); it arms again only below the stop value (`arming_start`) | past 3, `beep_motor_stalled` and `arming_begin` (1073–1107), which waits for "zero for ~300ms" (647–651) | stopped until a disarm. Betaflight never sends zero while armed |
| **Temperature** | on at 140 °C by default (327): Pwm_Limit 192, 128, 64, 0 of 255 in half steps (1832–1854) | **off by default** (163); set, 200, 150, 100, 50 of 255 (`Scheduler.asm` 133–151) | not flown: it is off in the firmware flown, and the board's temperature is not modelled (§6) |
| **Current** | none: no current is sensed | none | none (D-069 stands) |
| **Demag** | power cut after many demag events in a row (2759–2761) | the same (`wait_for_comm`) | not modelled: it needs the phases' currents (*assumed* small in the mean) |

**The low-rpm limit by speed** (*derived*; Pwm_Limit_By_Rpm in run mode, and in BLHeli_S's initial run, where its Pwm_Limit also climbs from the start's 9.8 % by 16 of 255 a revolution; Bluejay's Pwm_Limit holds its whole start at the start's 2.0 %):

| rpm | H | Run mode, % | BLHeli_S's initial run, % |
|---|---|---|---|
| 500 | 89 | 9.8 (Bluejay 0.21: 7.1) | 9.8 |
| 1,000 | 44 | 17.6 | 9.8 |
| 1,500 | 29 | 28.2 | 15.7 |
| 2,000 | 22 | 38.8 | 21.6 |
| 3,000 | 14 | 63.5 | 35.3 |
| 4,000 | 11 | 81.2 | 45.1 |
| 4,961 and up | ≤ 8 | 100 | 60.8 at 5,000 |

**A held rotor** (*derived* from the timers in Bluejay's `Timing.asm`, lines 540–557 and 693–734; BLHeli_S's `wait_before_zc_scan` and `comp_check_timeout` set the same waits. Every zero cross times out, so the start runs blind: 24 commutations at 26.6 ms, 66 at 13.3 ms, then one normal wait of 21 ms; the stop is counted from the arm, the first start's wait in it):

| Firmware | Start duty | A held rotor draws | Torque past Kt·I0 | Failed starts | Stopped at | Heat in the winding |
|---|---|---|---|---|---|---|
| BLHeli_S 16.7 | 9.8 % | 25.7 A | 0.258 N·m | 4, 0.21 s apart | 6.88 s | 183 J |
| Bluejay 0.20 | 9.8 % | 25.7 A | 0.258 N·m | 3, 0.10 s apart | 4.91 s | 137 J |
| **Bluejay 0.21** | **2.0 %** | **5.1 A** | **0.040 N·m** | **3, 0.10 s apart** | **4.91 s** | **5.5 J** |

- An attempt lasts **1.54 s** on any of them. No stall fails a motor: 25.7 A held for good would take 165 s to bring the magnets to 120 °C, and the ESC stops it at 7 s.
- The start's torque is the DC model's Kt·I. A rotor the soil holds does not creep, since a plastic hold has no rate, so the blind steps' torque ripple is left out (*assumed*).

**A free rotor** (*derived*):

| | Arm to 95 % of the idle's 1,094 rpm | A full command from the idle to the hover's speed |
|---|---|---|
| Model 124 (no limit) | 0.195 s | 31 ms |
| BLHeli_S 16.7, Bluejay 0.20 | 0.300 s, 0.295 s | 47 ms |
| Bluejay 0.21 | 0.747 s | 47 ms |

So unit E moves **every powered flight**: the start after arming, and every spin-up of a rotor that was below 4,961 rpm. `drone.json`'s "acts only in the spin-up from idle and is left out" is superseded. The yaw kick's first 50 ms and the shake cases that start from the idle are re-read by the unit.

### 3.3 The hump

Below 4,961 rpm the duty allowed rises with speed, so the motor's torque has a peak. One rotor loaded, the others at the hover (*derived*):

| Command | Free speed, A | The most torque left for a load | At | Current there |
|---|---|---|---|---|
| 0.25 | 4,750 rpm, 9.4 A | 0.503 N·m | 1,210 rpm | 49.2 A |
| 0.405 (stick 0.4) | 7,140 rpm, 21.2 A | 0.810 N·m | 2,030 rpm | 79.0 A |
| 0.449 (the hover) | 7,760 rpm, 25.2 A | 0.895 N·m | 2,240 rpm | 87.3 A |
| 0.60 | 9,750 rpm, 39.8 A | 1.193 N·m | 2,800 rpm | 116.3 A |
| 0.80 | 12,020 rpm, 61.5 A | 1.525 N·m | 3,730 rpm | 149.5 A |
| 1.00 | 13,980 rpm, 84.1 A | 1.807 N·m | 4,470 rpm | 178.4 A |

A load under the peak slows the rotor to a steady speed above it. A load over it has no balance: the rotor falls through the limit to a stop, the ESC leaves run mode, and the start cannot turn it. Nothing limits the current on the way: 79–178 A at the hump is what heats the motor (§5).

**Files:** `Flight/Propulsion.cs` (`SubStep`'s modes, lines 1107–1128, and the drive, 1182–1188; the constants beside `BlheliSExitErpm`), `Flight/DroneSpec.cs` (the firmware's values), `Flight/FlightCore.cs` (the events and the trace; `BlheliSLowRpmFloor`, which the law replaced), `assets-src/drone/drone.json` (`motors[].esc_*`).

**The run exit's speed** is the register's on both families, 1,302 eRPM (`Comm_Period4x_H` ≥ 0xF0; 186 rpm). To model 126 the sim flew the sources' comments, 1,220 and 1,330.

## 4. Three blades

- **The laws are written for any blade count.** G1 is per blade and G2 per pass. Nothing in E or H knows the count.
- **G1's rest state is the count's.** Two blades lie level and bear on nothing; three stand on two tips. Its scenarios and literals are three-blade ones.
- **So G1 and G2 wait for 1.3d part 2** (the same files too: `ContactModel.cs`, `PropStrikes.cs`). E and H do not.
- **The hand numbers here use the sheet's sections with the count named.** Part 2's blade weighs 6.67 g against this sheet's 6.56 g (*derived*: 23.3 g less a 3.3 g hub, over three), so its sections move by 2–4 %. `w27_grinding.py` reads the sheet: each unit re-runs it and pins what it prints.

## 5. The motor's heat

### 5.1 The law, as the line flies it (`Contact/MotorHealth.cs`)

- **Two nodes:** the windings, 4.62 J/K (12 g of copper, *derived*), and the rest of the motor, 45.5 J/K, 3.2 W/K between them (*derived* from Hobbywing's 81 A for 9 s).
- **Copper loss:** ∫i²dt over the sub-steps times the winding's 0.046 Ω (*published*) at its own temperature, 0.393 %/K (*published*). Only the winding's share of the 0.096 Ω chain heats.
- **Iron and bearings:** Kt·I0·ω into the rest, with the bell's drags.
- **To the air:** the bell's own spin (Kays and Bjorklund's rotating cylinder, Cobb and Saunders' disc), the airspeed across it, natural convection, radiation, the arm.
- **Heat's effects:** the copper's resistance; the magnets' flux, −0.12 %/K, with a kept loss past 120 °C.

**Checked here:**

- **The wash.** The bell's side at the hover takes 145 W/(m²·K) from its own spin. The wash along it at v_h 10.6 m/s would add 5.1 % by the law's cubic blend (*derived*, a plate 26 mm long). It is left out: the path is the prop's through its speed already.
- **The hover.** 25.1 A and 7,768 rpm held 30 min: windings 80 °C, the rest 73 °C in 15 °C air. The analyst's estimate was 55–90 °C on a 25 °C day.
- **With E the current is the turning grind's**, 32–178 A (§2.3, §3.3), never a stall's.
- **The lump.** The rest is one node. Its iron stack alone is 22.1 J/K (49 g), so in a grind of seconds the stack may heat up to 2.1 times faster than the node does. No published path splits the stack from the bell (the one measured study gives no K/W), so the lump stays. **The times below are upper bounds.**

### 5.2 What fails at what temperature

| Limit | Temperature | Source | What it does |
|---|---|---|---|
| The magnets' working maximum | 120 °C (N52H) | *published*, grade tables | The flux's loss doubles past it and part stays. Flown. |
| The wire's class | 220 °C | *published*: Hobbywing's "220 ℃" wire. A class is the temperature of a 20,000-hour life (IEC 60172; Elektrisola's table lists its types' indices so) | **Nothing in a flight.** Life halves about every 10 K, so hours remain at 300 °C. |
| Solder at the leads | 217–220 °C | *published* for SAC305 (Indium, AIM) | Not flown: no maker of the class publishes its joints' alloy. A known gap. |
| The enamel's cut-through | 300 °C | *published* (`drone.json`: NEMA MW 35-C's test) | The turns press through and short. This is the failure. |

**H's one change: the first limit.** The line shorts a coil when the windings' mean passes the class rating. By the table that is not a failure. The coil that shorts first is the hottest one, when its hot spot passes the cut-through:

- **A coil shorts** when T_mean + ΔT_hs ≥ the cut-through. ΔT_hs is the motor's hot-spot margin, drawn once a motor (§7).
- **The motor fails** when the mean passes the cut-through, as now.
- **Past the class rating** is logged once, as ageing, and changes nothing.
- **After the short** the copper is without that coil's share, a twelfth of its heat, and the coil's loop gives part of it back: (Ke·ω)²·R_W/(n·(R_W² + X²)), n = 8 coils in the line, X = p·ω·L. At the failure that is 3.5 W at 79 A and 2,030 rpm, and 11.3 W at 60.1 A and 11,912 rpm (*derived*). The coil links its own whole flux, so Ke is the motor's before the short took its share. Model 124 used the reduced one, 16 % low in the loop's heat and drag; H corrects it (1.6b).
- The fail's short is unchanged.

| Case | A, rpm | Line: a coil at 220 °C | H: a coil shorts (margin 25 / 15 / 5 K) | H: the motor fails (margin 25 / 15 / 5 K) | The mean at 300 °C, no coil shorted | Magnets 120 °C |
|---|---|---|---|---|---|---|
| The hump at stick 0.4, from 15 °C | 79.0, 2,030 | 10.2 s | 14.3 / 15.0 / 15.7 s | 17.2 / 16.9 / 16.5 s | 16.1 s | 13.8 s |
| The same, from a warm hover | | 3.9 s | 7.3 / 8.0 / 8.7 s | 10.1 / 9.8 / 9.4 s | 9.0 s | 6.7 s |
| The hump at the hover's command, warm | 87.3, 2,240 | 2.5 s | 4.2 / 4.6 / 5.0 s | 5.7 / 5.6 / 5.4 s | 5.2 s | 5.5 s |
| The hump at full command, warm | 178.4, 4,470 | 0.3 s | 0.5 / 0.5 / 0.5 s | 0.5 / 0.5 / 0.5 s | 0.5 s | 1.6 s |
| Milling dry crust at 0.1 m/s, the hover's command, cold | 52.7, 5,315 | 56.8 s | 77 / 81 / 85 s | 91 / 90 / 89 s | 87 s | 39.4 s |
| Milling at 0.3 m/s, the hover's command, cold | 78.0, 3,070 | 11.1 s | 15.6 / 16.3 / 17.1 s | 18.6 / 18.3 / 17.9 s | 17.5 s | 14.5 s |
| Milling at 0.1 m/s, full command, cold | 122.1, 10,235 | 1.6 s | 2.0 / 2.1 / 2.2 s | 2.3 / 2.3 / 2.3 s | 2.3 s | 5.3 s |
| Full throttle, static, cold | 60.1, 11,912 | 40.1 s | 57 / 60 / 63 s | 68 / 68 / 67 s | 65 s | 30.4 s |
| Full throttle, static, warm | | 24.8 s | 41 / 45 / 48 s | 53 / 53 / 52 s | 50 s | 15.2 s |

(*derived*: the two nodes at a held current and speed; the magnets' and the copper's feedback on the current left out.)

- **"Pretty soon" is 0.5–9 s at the hump from stick 0.4 up and 2–17 s in a hard mill**, a minute or more in a light one. (By the heat. On the line's dirt law the gap packs before any time here over 1.3 s: w27-dirt.md §1 and §7.)
- **H is more forgiving than the line by 3–5 s at stick 0.4, and by nothing at full command.** It is proposed because the class rating is not a failure by its own standard. With the line's rule a coil shorts 40 s into a static full throttle at 60 A, a current under the peak the makers print for the motor (T-Motor's 3115: "Peak Current 64.37A", its duration not printed). If the orchestrator holds H back, H1 stands as built.

**Files:** `Contact/MotorHealth.cs` (the thresholds, lines 272–287; the draw), `Contact/ContactSpec.cs`, `drone.json` (`motors[].internals`: the two insulation notes, the margin's bounds).

## 6. Full throttle against the ESC's 60 A

**The current on model 124** (*derived*, static, a full pack at 15 °C, the cells' pairs from rest):

| Time at full throttle | A a motor | Bus | Pack |
|---|---|---|---|
| 0 s | 72.1 | 21.30 V | 15.0 °C |
| 2 s | 67.9 | 20.52 V | 16.2 °C |
| 5 s | 64.1 | 19.78 V | 18.0 °C |
| 10 s | 61.3 | 19.22 V | 21.4 °C |
| 20–60 s | 60.5–61.1 | 19.1–19.2 V | 28.7–53.1 °C |

`fb`'s run to rest reads 60.1 A at 19.01 V. Model 121's 67.1 A had the pack as one fixed resistance.

**What the rating means** (*published*, SpeedyBee): 60 A continuous a channel, 80 A for 10 s. It is a figure for the FETs and the board, not a limit the ESC enforces: the firmware senses no current. No maker states the test: the airflow, the duration, or how many channels at once.

**The answer:**

1. **Never a fault.** The first 10 s (72 → 61 A) are inside 80 A for 10 s. After that the current sits at the continuous figure.
2. **Not sustainable without end: heat limits it.** The first limit is the motor's, not the ESC's. From a warm hover the magnets pass 120 °C at 15 s, a coil shorts at 41–48 s and the motor fails at 52–53 s (a coil at 25 s by the line's rule; §5.2). The makers print 64.37 A as a 3115's peak and 81 A for 9 s.
3. **The board next** (*assumed* FETs; no part number is published). All four channels at 60 A put 58–76 W into a 23.5 g board that the wash and the leads cool by about 0.38 W/K. It reaches the firmware's 140 °C in 41 s at the middle guess (1.5 mΩ a FET, 0.7 J/(g·K)), and in 15–106 s across 1.0–2.5 mΩ and 0.5–0.9 J/(g·K).
4. **The pack:** 60 A a cell is the P50B's continuous rating (*published*). It warms 38 K in a minute.
5. **In the air it is less.** Climbing, the prop unloads and the current falls. No punch of this drone lasts 15 s: at T/W 2.5 it is past 30 m/s in 3 s (*derived*, no drag).

So full throttle is a punch's worth: seconds are inside every rating, tens of seconds are not. The sim already flies the first limit (the motor's heat) and the pack's. It does not fly the board's (§9).

## 7. Randomness: three named draws

"One by one, semi random, semi calculated." What is calculated: each rotor's feed and depth, its command, its motor's temperature. What is drawn:

| Stream | The parameter | The draw | Bound | When |
|---|---|---|---|---|
| `soil.cohesion` | the soil's strength where a groove opens: its cohesion in the carve | × (1 + δ), nearly normal | ±30 % (*assumed*; σ 15 %) | once a groove, logged in its first strike |
| `motor.winding_hot_spot` | ΔT_hs, the hottest coil over the windings' mean | 15 K + δ | 5–25 K (*assumed*: the 15 K recalled from IEC 60034-1's allowance for class H, not read here; ±10 K) | once a motor at the start, logged |
| existing | each winding's resistance and each motor's Kv and friction (`MotorAsymmetry`), each blade's strength (`prop.blade_strength`), the stones (`soil.stones`), the bearings' life (`motor.bearing_life`) | as built | | |

No draw touches the pose or a timer. A stall's outcome is the firmware's, and firmware is exact.

## 8. The build units

Model numbers are the line's next at landing. Each unit re-runs `w27_grinding.py` and pins its tests to what it prints, re-records the goldens it moves and audits them case by case (TST-02), and edits only its own lines of `known-red.txt`.

| Unit | Files (its fence) | Waits on | Runs beside | Model, tag, format |
|---|---|---|---|---|
| **1.6a E: the ESC's start, limit and stall** | `Flight/Propulsion.cs`, `Flight/DroneSpec.cs`, `Flight/FlightCore.cs`, `Flight/StepTrace.cs`, `Log/LogFormat.cs`, `Log/LogHeader.cs`, `drone.json` `motors[].esc_*`, `Tests/EscProtectionTests.cs` (new), `Tests/PropDamageTests.cs` (one test) | nothing | 1.6b, 1.3d part 2, 1.9 | model +1; header tag 49 (the firmware's constants); format 76 (the ESC's state a rotor; one event kind) |
| **1.6b H: a coil shorts at its hot spot's cut-through** | `Contact/MotorHealth.cs`, `Contact/ContactSpec.cs` (two fields), `drone.json` `motors[].internals`, `Log/LogHeader.cs` (the margin's bounds), `Tests/HeatTests.cs` | nothing | 1.6a, 1.3d part 2, 1.9 (`ContactSpec.cs`: a line each) | model +1; header tag 50; no step change |
| **1.6c G1: a blade at rest bears on soil** | `Contact/ContactModel.cs`, `Contact/ContactSpec.cs` (a switch), `Tests/BladeRestSoilTests.cs` (new), `Tests/RestTests.cs` literals | **1.3d part 2** | 1.6a, 1.6b, 1.6d | model +1; the switch in the header's contact entry; no step change |
| **1.6d G2: the groove** | `Contact/PropStrikes.cs`, `Contact/ContactSpec.cs` (a switch, the draw's bounds), `Log/LogFormat.cs`, `Log/LogHeader.cs`, `Tests/GrooveTests.cs` (new), `Tests/GrindScenarios.cs`, `Tests/PropDamageTests.cs` (one test), `tools/flightbench/GrindCase.cs` | **1.3d part 2**; before **1.9** (one file, another branch of `Pass`) | 1.6a, 1.6b, 1.6c | model +1; header tag 51 (the strength's bounds); format +1 (the groove's depth and strength a rotor) |

- Parallel units meet in `LogFormat.cs`'s model and format lines, in the header pins, and (1.6a and 1.6d) in one test each of `PropDamageTests.cs`. That is the line's usual merge. The bench's esc column (`GrindScenarios`, `GrindCase`) is 1.6d's.
- E and G must both be on the line before a build goes to the pilot. E alone leaves the line's soil with rotors that stop and stay cold.

### 1.6a E

- **The law:** §3.2's table as a mode a rotor: *start* (the startup's 24 commutations, then the initial run's 11 electrical revolutions, counted on the rotor's angle or on the blind timers, whichever comes first), *run*, *off* (the restart's pause), *stopped*. The duty is min(command, the mode's limit). A start that reaches the normal run and loses the rotor before one electrical revolution counts a stall. The constants are the firmware's, selected by `esc_disarm`'s family, each with its source line in its note.
- **Logged:** the mode a rotor each step; an event for each failed start and for the stop.
- **The known-wrong:** a switch that flies model 124's unprotected ESC.
- **Tests** (`EscProtectionTests`, literals from the hand's §1 and §2):
  - `TheLowRpmLimitIsTheFirmwaresStaircase`: the duty at §3.2's speeds, both phases, both families.
  - `AHeldRotorDrawsItsStartAndIsStopped`: 5.1 A (25.7 A), attempts of 1.54 s, stopped 4.91 s (6.88 s) from the arm, still stopped at 30 s, running again after a disarm.
  - `ALoadPastTheHumpStopsTheRotor`: at command 0.405 a held load of 0.70 N·m settles above 2,030 rpm; 0.90 N·m stops it and the ESC stops.
  - `AFreeRotorStartsInItsPhases`: 0.747 s from the arm to 95 % of the idle's speed (0.300 s on BLHeli_S, 0.195 s on the known-wrong); a full command from the idle reaches the hover's speed in 47 ms (31 ms on the known-wrong).
- **Off `known-red.txt`:** `PropDamageTests.AStalledMotorDrawsTheLowRpmLimit`, its bound re-pinned to the start's current by hand (the line: 89.0 A and 86.7 A).
- **Likely to move, to be listed with their hand values:** the arming-on-the-rack cells of `RestTests`, the bind tests (D-073's bound motor now takes the start's drive: a D-entry), `HeatTests`' stall cases, the shake and yaw-kick cases that start from the idle.
- **`fb` proof:** `--grind-one dry_crust 0.4 1 10` and `--grind-one asphalt 0.4 1 10` before and after; `--aero-validation motor-prop` (the steady hover and full throttle unmoved); `--liftoff-yaw`.
- **Goldens:** every powered one, from its first armed step. The cause of each: the start, or a spin-up below 4,961 rpm.

### 1.6b H

- **The law:** §5.2. `insulation_rating_c` no longer shorts a coil; the short is at the cut-through less the motor's drawn margin.
- **Tests** (`HeatTests`, literals from the hand's §5): at 79.0 A and 2,030 rpm from 15 °C a coil shorts at 14.3–15.7 s across the margin's bounds and the motor fails at 17.2–16.5 s (16.1 s is the mean's time with no coil shorted); nothing fails at the class rating; the draw is logged and bounded. The known-wrong (a switch): the line's short at 220 °C, 10.2 s.
- **`fb` proof:** `--grind` before and after (the shorts' times).
- **Goldens:** none expected to move (no golden reaches 220 °C); the header pins do.

### 1.6c G1

- **The law:** §2.1.
- **Tests** (`BladeRestSoilTests`, literals from the hand's §3):
  - `ABladeTipSinksToTheTipLaw`: a tip under 5, 10 and 15 N on dry crust and on saturated sod rests at the table's depths within 3 %.
  - `APropOnEdgeStandsOnTwoTips`: the hub 65.0 mm up less the sink, the bell clear, the two tips' loads within the cap.
  - `AStartCannotTurnAPropOnItsTips` (after 1.6a): no turn, the ESC stopped, the windings under 20 °C.
  - The known-wrong (the switch off): no load, the disc 106 mm in.
- **`fb` proof:** `--grind` (the rest poses and what bears) and `--damage`'s resting-prop cells, before and after.
- **Goldens:** those that rest a blade on soil, by the audit.

### 1.6d G2

- **The law:** §2.2, with §7's `soil.cohesion`.
- **Tests** (`GrooveTests`, literals from the hand's §4):
  - `ASecondPassInPlaceTakesNoWork`.
  - `ASinkingDiscPaysForTheSoilItBringsIn`: 0.413 cm³ a millimetre at 20 mm, its crush and its fling.
  - `ASlidingDiscPaysItsKerf`: 0.056 cm³ a millimetre.
  - `OutOfItsSlotAPassPaysTheWholeSegment`.
  - The known-wrong (the switch off): 5.16 cm³ every pass.
- **Off `known-red.txt`:** `PropDamageTests.APropInTheGroundGrindsBeforeItStalls`, rewritten as `ARotorThatEntersTheGroundTurningGrindsBeforeItStalls` on a tip-in pose of `GrindScenarios` (a low hover rolled until a disc's rim meets the ground). It asserts that the rotor still turns after 2 s of milling, that its speed and current lie in the hand's band for the feed the run itself logs, that the gap does not pack within 0.1 s, and that the passes' work equals the kerf's volume times the soil's law within 5 %. The old test's "20 turns from rest" is not what a prop on its tips does (§2.1).
- **`fb` proof:** `--grind` and a new `--grind tip-in`, before and after: the rpm, the current, the windings and the blades against §2.3's rows.
- **Goldens:** those whose discs meet soil, by the audit.

## 9. Assumptions, and what is not built

**Assumed** (each a named value, tunable):

- The firmware's version (Bluejay 0.21.0's defaults) and that the builder left them. The family itself is derived (§3.1).
- A start's torque is the DC model's while the rotor is held; the blind steps' ripple is left out.
- `soil.cohesion`'s ±30 % and the hot-spot margin's 5–25 K.
- The soil's cut adds to a resting pair's friction across the blade (G1).
- The share of the drone on a low prop, 13 N, in the 1.43 N·m; the sim's own statics replace it, and the verdict holds down to 2.3 N.
- The surfaces' values themselves (`tip_resistance_pa`, the cohesion, the bulk density: all *assumed* inside published ranges, as the table labels them).
- The board's FETs (§6).

**Not read:** IEC 60034-1 and IEC 60317-13 themselves (the margin's 15 K and a 320 °C cut-through are recalled; the cut-through flown stays `drone.json`'s published 300 °C). Elektrisola's table was read through a search result.

**Suggestions, outside 1.6:**

- **The board's heat.** One node for the 4-in-1, its FETs' loss and the wash, with the firmware's temperature steps. It is the limit after the motor in a long full throttle (§6). It needs the FETs' part, which no source gives.
- **`motor-prop`'s identity rows** fail on model 124 (10 of 27: its hand literals are model 121's, before the cells).
- **The solder at the leads** (217–220 °C for SAC305), once a maker's alloy is known.
- **The stator and the bell as two nodes**, once a measured path between them exists (§5.1).

## 10. Sources and proof

- **Published:** BLHeli_S 16.7 (github.com/bitdump/BLHeli, `BLHeli_S SiLabs/BLHeli_S.asm`); Bluejay v0.21.0 and v0.20.0 (github.com/bird-sanctuary/bluejay, `src/Bluejay.asm`, `src/Modules/Power.asm`, `Timing.asm`, `Scheduler.asm`); SpeedyBee's BLS 60A page (speedybee.com/speedybee-f405-v4-bls-60a-30x30-fc-esc-stack); T-Motor's 3115 KV900 page (heavy-quad-propulsion.md [S6]: 42.71 mΩ, "Peak Current 64.37A", an 18 AWG lead of 250 mm); Indium's and AIM's SAC305 sheets (217 °C solidus, 220 °C liquidus); Elektrisola's enamelled-wire table (the 20,000 h index, IEC 60172); the heat law's correlations as `MotorHealth.cs` cites them; Prandtl's N_c.
- **Measured:** §1's runs on the line at 8316370d; `fc-profiles.md` §1.
- **Pilot:** P47; the saved setup (1.7 kg).

```
python tools/flightbench/handcalc/w27_grinding.py     # exit 0; key lines:
  7 pole pairs: Comm_Period4x_H = floor(44642.9 / rpm); run mode ends under 186 rpm (Comm_Period4x_H >= 0xF0)
  full duty from 4961 rpm (H <= 8)
  a start on a held rotor: startup 0.637 s (24 blind commutations), initial run 0.879 s (66), the first normal wait 0.021 s: 1.54 s an attempt
    Bluejay 0.21: start duty 2.0 %, a held rotor draws 5.1 A (0.055 N·m, 0.040 past Kt·I0); 3 failed starts, 0.10 s apart: stopped at 4.81 s, 4.91 s from the arm, 5.5 J in the winding
  the hover at 1.7 kg (5.687 kg): duty 44.91 %, mixer 41.71 %, 7768 rpm, 25.1 A a motor, bus 24.59 V
     0.405     7140 /  21.2         0.810               2030      79.0      40.5 %
        20      136.8       0.413 / 0.598               0.056 / 0.081           5.16 /    7.5
    20 mm: 0.5 J of crush and 70 J of fling a pass against the rotor's 26.5 J: it stops in the first pass
    dry_crust    20 mm 0.10 m/s  0.449   0.060    5315   52.7    44.9       125        43 % of the hover's
    the grind's most, command 0.405                79.0    2030      287      3.9      7.3 /    8.0 /    8.7     10.1 /    9.8 /    9.4      9.0      6.7
     0.0      72.1     21.30     15.0     100.0 %
    10.0      61.3     19.22     21.4      96.4 %

dotnet run --no-build -c Release --project tools/flightbench -- --grind-one dry_crust 0.4 1 10     # the line, model 124
    rl: 2 strikes (2 J), 1 jams ... 89.0 A mean; windings 281 °C peak ... bound 0.03 s, packed 0.03 s, short 3.97 s
      0.028 s  rl jammed: the pass's work 107.14 J against the rotor's 2.02 J

dotnet run --no-build -c Release --project tools/flightbench -- --aero-validation motor-prop
Full throttle (duty 1, a full pack): 14.16 kgf at 11912 rpm, 60.1 A a motor from the bus at 19.01 V; the punch margin at 3 kg 1.03 g. The 1.7 kg hover: mixer 42.85 %.
```
