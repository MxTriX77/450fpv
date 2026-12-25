# Spec Delta

## Purpose

The pilot's model-113 flight of 2026-12-11 (D-171 to D-173; ledger P47–P54). Each band below comes from its diagnosis or reference note, and the unit that builds it pins the literal.

## ADDED Requirements

### Requirement: The drone hovers and lifts off where the heavy class does
The plant SHALL be the heavy 10-inch class's on its published and measured benches (D-171). The motor, the prop's tables, the winding and the pack SHALL each be labelled with their source. The hover's mixer at each take-off mass SHALL fall inside the class's band in `docs/reference-notes/heavy-quad-propulsion.md` §4, and never be tuned to it.

#### Scenario: The hover at each cargo
- **WHEN** the hover is solved on a full pack, in calm air on dry ground, at 0, 1, 1.7, 2 and 3 kg of cargo, on the three-blade prop's tables (D-174)
- **THEN** at 1.7 kg (5.66 kg take-off mass) the mixer is within the class's three-blade band in `docs/reviews/w27-propulsion.md` §2.1 (42.1–43.8 %, with the band's own spread as its tolerance), and each cargo's row is printed beside the note's. Model 117's two-blade plant (49.6 %) is the known-wrong

#### Scenario: The lift-off on the pilot's curves
- **WHEN** the drone lifts off from dry ground at 1.7 kg on the player's default curve (thr_mid 100, thr_expo 48), and on the pilot's saved 12 / 12 and FpvPrep's 4UMA 12 / 62
- **THEN** the stick at lift-off on the default curve is inside the pilot's 20–35 % of the OSD. The other two curves are printed with their OSD numbers, and the wet holds of `w27-liftoff-yaw.md` beside them

### Requirement: A thunderstorm flight starts in a burst
A Severe thunderstorm flight SHALL start its storm chain at a point where a burst holds, chosen by the flight's seed. Lulls, half spells and shifts SHALL follow at D-146's timings (D-172).

#### Scenario: Every start is windy
- **WHEN** 1,000 thunderstorm flights start on different seeds
- **THEN** on every one the storm's slow speed at t = 0 is a burst's. Over each flight's first 600 s, the share of time in bursts, lulls and half spells is within 2 points of the chain's own

### Requirement: The player's yaw is the pilot's, and Calibrate sets the profile
A profile with no saved yaw PIDs SHALL fly the pilot's 4UMA yaw PIDs. Roll and pitch SHALL stay the builder's. Calibrate SHALL edit the profile's PIDs, the motor idle, TPA, feedforward, the deadbands and RC smoothing, in Betaflight 4.5's units and ranges. A saved file SHALL keep every value its pilot changed across the format change (D-173).

#### Scenario: Yaw responds as the pilot's drone
- **WHEN** a fresh profile flies a half-stick yaw step at hover with 1.7 kg
- **THEN** the rate reaches 63 % of its setpoint within 40 ms, against 87 ms on the builder's yaw, which is the known-wrong

#### Scenario: A saved file keeps the pilot's values
- **WHEN** the pilot's format-3 file (the 4UMA rates and a 12 / 12 throttle) is read
- **THEN** its 11 values fly as saved, every setting it leaves out takes today's default, and the first save writes format 4

### Requirement: Gusts near the ground pass at that height's mean
The wind field SHALL advect each height's eddies at that height's own mean wind (`w27-gusts.md` design 1).

#### Scenario: The integral time at 3 m
- **WHEN** plain Severe is sampled at 3 m over 4 seeds of 600 s
- **THEN** the along-wind integral time is 0.75–1.25 of L(z)/U(z). Model 116 reads 0.453, which is the known-wrong

### Requirement: Gusts are intermittent
The wind field's small scales SHALL be intermittent, keeping the field's variance (`w27-gusts.md` design 2; its exponent labelled with its source).

#### Scenario: The jolts at the arms' spacing
- **WHEN** the vertical air's increment over 0.32 m is sampled at 3 m in plain Severe
- **THEN** its kurtosis is at least 3.3 (model 116: 2.819, the known-wrong), and the variance is within 5 % of model 116's

### Requirement: A prop in the ground grinds, and its ESC protects a stall
A blade at rest SHALL bear on soil by the table's tip law, and a turning rotor SHALL carve only the soil its motion brought in since its last pass: the part of its blade's swept solid that lies in the soil and that no pass of that rotor has cut, each bit of it flung from the radius it is cut at (`docs/reviews/w27-grinding.md` designs G1 and G2). What a rotor has cut SHALL be remembered so that no motion cuts soil for free or pays for it twice, but for the limits the note names with their numbers. The ESC SHALL fly its firmware's start, low-rpm duty limit, stall restarts and stop, as its source sets them (design E). A winding SHALL fail at its enamel's cut-through, not at its class rating (the note's section 5.2). Each literal below is the note's hand number on model 124's blade sheet, re-printed by `tools/flightbench/handcalc/w27_grinding.py` when the sheet takes three blades.

#### Scenario: A turning rotor mills its groove
- **WHEN** a rotor at the hover's command sinks its disc's rim into dry crust at 0.1 m/s, 20 mm deep, with 1.7 kg of cargo
- **THEN** its passes carve 0.462 cm³ a millimetre of sink within 5 % (the three-blade sheet), with 6.61 J of fling a millimetre at the hover's speed, and the rotor keeps turning: by hand at 5,116 rpm and 55.0 A as it passes 20 mm, its soil taken pass by pass, within 10 %. The 10 % is a motor's drawn spread: seed 1's front-left motor winds 106–108 mΩ against the table's 96. A first pass in uncut soil 20 mm deep carves its blade's solid there, 4.72 cm³. Without the groove's memory every pass 20 mm deep carves 5.71 cm³ and stops the rotor, which is the known-wrong (model 128)

#### Scenario: A disc that tilts pays for its wedge once
- **WHEN** a rotor held at 7,768 rpm 20 mm deep in dry crust is rolled over the face, or turned about the meeting direction, by 0.1 rad at 1 rad/s, and another is rocked ±0.05 rad in its slot
- **THEN** the turn carves 21.4 cm³ rolled and 4.83 cm³ turned, within 5 %, without a jam; the rocked one carves its wedges in the first cycle and at most 0.3 cm³ a swing after it. A groove opened anew past a tilt of h_c/R charges 34 cm³ either way and jams, and a memory that moves on without its slot's walls charges 20 cm³ a swing for good, which are the known-wrongs

#### Scenario: What a rotor has cut stays cut, and nothing else
- **WHEN** the blade's solid is moved through soil by a script and each pose is also cut out of a voxel soil of 0.4 mm: rocked in place; rocked, sunk and rocked again; rocking ±0.05 rad while it sinks from 5 to 25 mm; slid 50 mm, stepped 1, 4 and 20 mm along its axis and slid back; slid at 10 mm, sunk to 20 mm and slid again; rolled until its rim is out of the soil and back; rolled and turned in place to 0.5 rad; circles of its hub; a creep; four seeded sequences of mixed moves
- **THEN** every phase's soil and its ∫r²dV are the voxels' within 2 % and the rim's lump, 3·√(arc/Δ)·Δ²/√12 of area (arc the rim's in the soil, Δ the lattice's 2.5 mm) times the run cut at the rim (0.08 cm³ for a sink 20 mm deep, 0.52 cm³ for a roll of 0.1 rad), and a phase the voxels cut nothing in cuts nothing. On the rig the law's passes pay that soil and q·V + ρ·ω²·∫r²dV of work within 3 % and the lump. A slot remembered as one box at one depth paid 17–28 % of the soil while rocking and sinking, nothing back beside its slot, and the whole wedge again each time the rim left the soil, which is the known-wrong

#### Scenario: What the memory forgets is named
- **WHEN** a disc slides 0.25 m and back; rolls past 60° from where its frame opened, back and out again; is set down a third time between two slots 10 mm apart, or 3 mm from one and 9 mm from the other; and is stood up 55° in a frame it opened 20° from flat
- **THEN** it pays again only what left its 0.32 m window (the slide's own kerf at most) and, on each swing past 60°, what lay behind its new frame (the wedge and its first slot at most). The third slot joins the nearer of the two and reads the soil toward it as cut (3.3 of its 4.7 cm³ paid half way between them; 15.1 of 17.5 cm³ over the slot and both ways through at 3 and 9 mm). Two slots side by side are both held, and are one once the soil between them is cut or a pass reaches both. In a frame the disc leans 0.8 rad from after a roll, a move of 3 mm along the frame's axis is within 10 % and the lump (7.25 cm³ against the voxels' 7.50), and 1 mm along the disc's own axis pays its leading face's area in the soil within 5 %. A disc stood up on the 5 mm cells its frame was opened with reads a 3 mm sink 21 to 27 % rms off over its placements on the lattice, and its phases' sum within 8 % at each

#### Scenario: A stopped pass's soil stays owed
- **WHEN** a pass asks more than its rotor holds 20 mm into uncut dry crust
- **THEN** it cuts the share its energy paid. On an ESC that drives the rotor on, the crush left is paid and then the rest is cut; on the pilot's the start cannot pay it, the rotor stays held, and set back turning after a lift its first pass pays the soil the jam left, between half and 95 % of the 4.72 cm³

#### Scenario: A feed past the hump stops the rotor
- **WHEN** a held load on one rotor's shaft at a command of 0.405 passes 0.810 N·m
- **THEN** the rotor falls through the low-rpm limit to a stop and its ESC stops after its failed starts. Under it the rotor holds a speed above 2,030 rpm, drawing at most 79.0 A

#### Scenario: A blade at rest bears on soil
- **WHEN** a three-blade prop stands on edge on dry crust, and on saturated meadow sod, under 5 to 15 N a tip
- **THEN** its tips' lowest points sink 5.8–8.8 mm, and 15.5–23.7 mm, within 3 %. On model 127 the blades bear nothing and the disc lies 106 mm in, which is the known-wrong

#### Scenario: A held rotor draws the start's limit and is stopped
- **WHEN** a rotor is held from the arm at 0.4 of stick on Bluejay 0.21's constants
- **THEN** it draws at most 5.1 A through 3 failed starts of 1.54 s, is stopped 4.91 s from the arm and stays stopped until a disarm (25.7 A, 4 starts and 6.88 s on BLHeli_S 16.7's). Model 124 draws 89.0 A and shorts a coil at 3.97 s, which is the known-wrong

#### Scenario: The low-rpm limit by speed
- **WHEN** a rotor in run mode turns 1,000, 2,000, 3,000 and 4,961 rpm
- **THEN** its ESC allows at most 17.6 %, 38.8 %, 63.5 % and 100 % of duty, and a full command from the idle reaches the hover's speed in 47 ms. Model 124 limits nothing and takes 31 ms, which is the known-wrong

#### Scenario: A grind's heat fails a winding at its cut-through
- **WHEN** a motor draws 79.0 A at 2,030 rpm from the air's 15 °C
- **THEN** a coil shorts at 14.3–15.7 s across the hot-spot margin's 25 to 5 K, the motor fails at 17.2–16.5 s across the same margins (16.1 s is when the windings' mean passes the cut-through with no coil shorted), and nothing fails at 220 °C. Model 124 shorts a coil there at 10.2 s, which is the known-wrong

### Requirement: A broken blade loads its bearings
The rotor's unbalance pull SHALL load its motor's bearings through the brinell law and their fatigue life (design B).

#### Scenario: A root break dents a bearing
- **WHEN** a blade breaks at its root in a hover
- **THEN** a bearing brinells within 1 s. Model 116 pulls 299 N with no motor event, which is the known-wrong

### Requirement: A strike bends a blade only as far as its load reaches
A load of τ seconds SHALL bend a station over the arm min(x, ℓ), ℓ = √(2aτ/π) widened by the sections' taper and held to the section's own shear time, against the blade's strengths at the load's rate, φ = 1 + 0.11 a decade of strain rate, 1 to 2 (`docs/reviews/w27-strikes.md` sections 1.2 and 1.3). A held load SHALL keep the steady arm and φ 1. Each literal below and in the requirements after it is the note's hand number, printed by `tools/flightbench/handcalc/w27_strikes.py`.

#### Scenario: A short load bends only its reach
- **WHEN** 100 N acts edgewise at 0.90 R for 30 µs, and for 1 ms
- **THEN** the stations 31, 51 and 100 mm inboard are bent with 2.94, 4.25 and 3.57 N·m, and with the steady 3.1, 5.1 and 10.0 N·m. On model 126 every load is steady, which is the known-wrong

#### Scenario: The strength at the strike's rate
- **WHEN** a load lasts 5 µs, 30 µs, 1 ms, and is held
- **THEN** the blade's strengths are 1.83, 1.75, 1.58 and 1.00 times the sheet's

### Requirement: A soil's stones nick, chip or break a blade by their size
A stone met by a pass SHALL sit at a radius drawn from `soil.stones` by the swept segment's area, act for its own time m·u/F, and chip or nick the blade through the reach's law. A station nicked or worn through SHALL sever the blade there (the note's section 2).

#### Scenario: A field's stone nicks the edge
- **WHEN** a 3.5 mm stone is met at 5,315 rpm at 0.989, 0.966, 0.921 and 0.876 R
- **THEN** it chips the apex at 125.6 mm from the first, and from the others leaves nicks of 0.21, 0.12 and 0.09 mm with the blade whole. On the groove's model the same stones break the blade at 17.0, 34.1 and 39.8 mm, which is the known-wrong

#### Scenario: A track's stone breaks the blade where it hits
- **WHEN** an 11 mm stone is met at 5,315 rpm at 0.966, 0.944, 0.921 and 0.876 R
- **THEN** the blade breaks at 122.7, 117.0, 114.1 and 108.4 mm

#### Scenario: A grind outlives a field's stones
- **WHEN** a rotor at the hover's duty mills dry crust, and meadow sod, 20 mm deep at 0.1 m/s with the table's stones in
- **THEN** it turns 5,116 rpm on 55.0 A, and 5,497 rpm on 50.7 A, within 10 %, and no blade is shorter than 101.6 mm at 20 mm of sink. On the groove's model the first blade breaks 7 to 96 ms in, which is the known-wrong

### Requirement: A wall met edge-on cuts the blades back
A blade SHALL bend over a face only while the tip force its flap needs, k_f·p/sin β, is under the force that breaks a station flatwise. Past that the face SHALL stop it: its push along the span folds the blade once its growth passes `ContactSpec.FoldGrowth`, and the blade breaks where the face's force passes a station's strength or half a wave inside the face; a blade that does not fold is crushed back to the face, its friction paid on the section under crush (the note's section 3).

#### Scenario: A near-level drone into masonry at 10 m/s
- **WHEN** the edge-on passes of `--strike-one wall 10 1` are flown
- **THEN** no pass leaves a tip more than 2.86 mm past the face, and by hand the faces at 119.9, 91.7, 64.3 and 38.6 mm leave tips at 105.6, 34.1, 31.3 and 17.0 mm for under 1 J a pass. On model 126 the tips stay at 122.7–125.6 mm, which is the known-wrong

#### Scenario: A blade bends over a face only within its flap
- **WHEN** a face stands 0.05, 0.07, 0.20, 0.50 and 1 of sin β to the disc at 7,768 rpm
- **THEN** the blade bends over it to 1.0, 1.4, 4.1, 10.2 and 20.4 mm of bite and no further

#### Scenario: A graze folds the tips and the rotor turns on
- **WHEN** the rim is 3, 5, 8 and 13 mm into masonry at 4,516 rpm
- **THEN** the pass leaves the tip at 111.3, 108.4, 99.9 and 91.3 mm and the rotor at 97 % of its speed or more. On model 126 the same graze asks up to 35.1 J of a rotor holding 6.9 J, which is the known-wrong

### Requirement: A stopped rotor is caught or lost by its ESC's zero-cross wait
In run mode the ESC SHALL fly its firmware's period register: updated at each commutation by the firmware's averaging, read once a revolution for the limit by speed, and the run lost when a zero cross is later than 37.5° of the register's time plus Comm_Period4x_H × 0.512 ms, or when the register passes the minimum speed. The zero crosses SHALL sit at fixed angles of the rotor, placed by `motor.pole_clocking`, drawn once a motor within one sector (the note's section 5).

#### Scenario: A rotor only slowed keeps its run
- **WHEN** a strike slows a rotor so that one sector takes 16 times its last, and 17 times
- **THEN** the run is kept, and is lost

#### Scenario: A stopped rotor is caught by where it stopped
- **WHEN** a rotor is stopped dead and freed at once, over the clocking's range, at 4,516 rpm and duty 0.45, at 4,516 rpm and 0.25, and at the hover's 7,768 rpm
- **THEN** it is caught from 100 %, 55 % and 30 % of positions, the timeout 4.61, 4.61 and 2.56 ms, drawing the commanded stall current until then. On model 127 every stop is lost at once, which is the known-wrong

#### Scenario: A rotor held on a face is lost
- **WHEN** a rotor stopped at 4,516 rpm and duty 0.45 is held 5 ms before it is freed
- **THEN** its run is lost from every position, its power is off for the firmware's pause, and it starts again

### Requirement: A blade meets a face that comes to it
Above the rest speed a blade that stands inside a face's region SHALL take its pass in the step the face comes past it by more than its frontal height (a station's span on a hard face), and a resting pair that begins in overlap SHALL begin with that overlap as its slack (the note's section 7).

#### Scenario: A slow blade lowered into the ground
- **WHEN** a rotor braking from 50 to 7 rad/s is lowered into dry crust at 2 m/s
- **THEN** no blade is deeper in uncarved soil than its frontal height at any step, and the first step under the rest speed raises no force over the step before's. On the groove's model a blade is carried 34 to 73 mm in unmet, which is the known-wrong

### Requirement: A stopped blade bears along its span as a column
The force along a resting blade's span SHALL be held to its column's load, the Euler load of the blade as it is from its root to the load (8.2 times it while a soil holds the tip), and the fold past it SHALL break the first station whose moment passes its flatwise strength (the note's section 8).

#### Scenario: A whole blade pressed end-on on a rigid face
- **WHEN** a stopped, whole blade is pressed end-on on asphalt
- **THEN** it carries 31.2 N, loses its apex to 124.1 mm, then carries 60.6 N, and breaks at 122.7 mm once driven 10.9 mm further. On model 126 the span is rigid, which is the known-wrong

#### Scenario: A blade end-on into dry soil
- **WHEN** a stopped blade is driven end-on into dry crust at 2.5 m/s with 1 kg behind it
- **THEN** it stops inside 72 mm, whole

### Requirement: The dirt in a motor's gap rubs by the bell's spin and does not bind a turning rotor
Soil SHALL reach a motor's gap only as the dust of dry soil that its prop carves or its bell scrapes, by the note's share, and a wet or saturated soil SHALL give none (`docs/reviews/w27-dirt.md` section 3). The gap SHALL keep at most its loose fill. A full gap SHALL drag μ·m·ω²·r̄·r_s, its heat going into the motor, and SHALL NOT bind a turning rotor (section 4). A plastic soil that a bell's own load presses into the gap SHALL drag by its cohesion while the bell bears, and a stopped rotor SHALL keep it against its ESC's start (section 5). Each literal below is printed by `tools/flightbench/handcalc/w27_dirt.py`.

#### Scenario: A carve's dust reaches the gap
- **WHEN** a rotor carves 10 g of dry crust, and 10 g of saturated crust
- **THEN** 476.2 µg enters its gap from the dry crust and nothing from the saturated. On model 128 70.7 mg enters from either at 20 mm deep, which is the known-wrong

#### Scenario: A full gap rubs by the square of the speed
- **WHEN** a gap full of dry crust's dust (635.5 mg) turns at 2,030, 5,140, 7,768 and 11,912 rpm, and stands still
- **THEN** it drags 0.0042, 0.0268, 0.0612 and 0.1439 N·m and nothing at rest, and ten more fills leave its mass the same. On model 128 it drags 0.453 N·m at every speed and packs on to 1.850 N·m, which is the known-wrong

#### Scenario: A grind outlasts its dirt
- **WHEN** a rotor at the hover's command mills dry crust 20 mm deep at 0.1 m/s of feed for 10 s with its gap full
- **THEN** it turns within 110 rpm of its clean speed and is never bound. On model 128 the gap packs 0.64 to 1.34 s into the grind and the rotor stops, which is the known-wrong

#### Scenario: A plastic soil holds a stopped rotor
- **WHEN** a bell bearing 22 N presses its opening on saturated meadow sod, and on the saturated dirt track
- **THEN** the sod enters and drags 0.041 N·m while the bell bears, and the track does not enter. A stopped rotor whose gap is full of saturated burnt-field soil (0.068 N·m) is not turned by Bluejay 0.21's start and is turned by BLHeli_S 16.7's
