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

#### Scenario: The lift-off at each cargo
- **WHEN** the drone lifts off from dry ground on a slow ramp of the stick, on a full pack in calm air, with 0.8, 1, 2 and 3 kg of cargo
- **THEN** the mixer throttle at lift-off is 37.50, 38.60, 44.07 and 49.58 % within 0.75 point, the hand's numbers of `tools/flightbench/handcalc/w27_low_voltage_liftoff.py` (the static hover on the cells, the ground's gain 1.0131 with the discs 269 mm up), and on the default curve the OSD's throttle number is inside the pilot's 20–35 at every cargo (22, 23, 27 and 32; 26.5–35.6 % of the stick's whole travel, which reads 5 + 0.95 × the OSD). Model 119's two-blade plant (44.45, 45.68, 51.64 and 57.43 % by the same hand) is the known-wrong

### Requirement: The low-voltage signal and the margin are the three-blade plant's
The OSD's low-voltage signal SHALL stay the pilot's FC profile's 3.00 V a cell on the loaded voltage (D-048), and the charges at which it sets and the thrust margin left SHALL be the ones the three-blade plant and the packs' cells compute, pinned to the hand numbers of `tools/flightbench/handcalc/w27_low_voltage_liftoff.py` (`docs/reviews/w27-low-voltage-liftoff.md`). This restates the numbers of `airframe-effects` "The heavy corner at low charge" (PHY-11), which were the two-blade plant's.

#### Scenario: Full throttle from half charge to the cut-off
- **WHEN** the 6.5 kg loadout holds full throttle for 2 s on a held body, its rotors at the idle for 1.5 s before it, from a full pack and from each charge from 50 % to empty, the pairs at rest and the packs at 15 °C
- **THEN** the thrust over weight is 2.45 on the full pack and 1.90 at 20 %, each within 0.03; the signal sets at 33 % and below within 1 %; the loaded cell passes the 2.5 V cut-off voltage at 4.0 % within 0.5 %, the thrust over weight 1.48 there within 0.03; and at the cut-off, the empty pack, it is 1.09 within 0.04: the loadout still holds its weight. The two-blade plant on the packs without their cells (the signal at 10–14 %, the thrust over weight under 1 at the cut-off) is the known-wrong

#### Scenario: The heaviest bottle at the cut-off
- **WHEN** the drone with the 3 kg bottle, and with the 2 kg bottle, is held in a hover from a full pack at 15 °C until the pack is empty
- **THEN** with 3 kg the loaded voltage passes the warning at 9.5 % of charge within 0.5 % and the hover asks for more than full duty from 0.4 % within 0.3 %, so the drone sinks before the cut-off; with 2 kg the warning comes at 8.3 % within 0.5 % and the hover holds to the empty pack at 91.1 % of mixer within 2 points

#### Scenario: A second into full throttle at 20 % and at 40 %
- **WHEN** the 6.5 kg loadout flies full throttle for 1 s from rest in free air at 20 % and at 40 % charge
- **THEN** the loaded cell reads 2.956 V and 3.075 V within 0.04 V: the signal is set at 20 % and not at 40 %. The two-blade plant, whose cell holds over 3.00 V at 20 %, is the known-wrong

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
A blade at rest SHALL bear on soil by the table's tip law, and a turning rotor SHALL carve only the soil its motion brought in since its last pass: the part of its blade's swept solid that lies in the soil and that no pass of that rotor has cut, each bit of it flung from the radius it is cut at (`docs/reviews/w27-grinding.md` designs G1 and G2). What a rotor has cut SHALL be remembered so that no motion cuts soil for free or pays for it twice, but for the limits the note names with their numbers. The ESC SHALL fly its firmware's start, low-rpm duty limit, stall restarts and stop, as its source sets them (design E). A winding SHALL fail at its enamel's cut-through, not at its class rating (the note's section 5.2). Each literal below is printed by `tools/flightbench/handcalc/w27_grinding.py` on the measured blade sheet (model 138); the note's tables are on the sheet before it.

#### Scenario: A turning rotor mills its groove
- **WHEN** a rotor at the hover's command sinks its disc's rim into dry crust at 0.1 m/s, 20 mm deep, with 1.7 kg of cargo
- **THEN** its passes carve 0.578 cm³ a millimetre of sink within 5 %, with 8.56 J of fling a millimetre at the hover's speed, and the rotor keeps turning: by hand at 4,476 rpm and 62.1 A as it passes 20 mm, its soil taken pass by pass (and along each blade's way under 4,000 rpm), within 10 %, its motor the table's (as seed 1 draws it the front-left one winds 106–108 mΩ for 96, and turns slower). A first pass in uncut soil 20 mm deep carves its blade's solid there, 6.70 cm³. Without the groove's memory every pass 20 mm deep carves 7.42 cm³ and stops the rotor, which is the known-wrong (model 130)

#### Scenario: A disc that tilts pays for its wedge once
- **WHEN** a rotor held at 7,768 rpm 20 mm deep in dry crust is rolled over the face, or turned about the meeting direction, by 0.1 rad at 1 rad/s, and another is rocked ±0.05 rad in its slot
- **THEN** the turn carves 21.4 cm³ rolled and 4.83 cm³ turned, within 5 %, without a jam; the rocked one carves its wedges in the first cycle and at most 0.3 cm³ a swing after it. A groove opened anew past a tilt of h_c/R charges 34 cm³ either way and jams, and a memory that moves on without its slot's walls charges 20 cm³ a swing for good, which are the known-wrongs

#### Scenario: What a rotor has cut stays cut, and nothing else
- **WHEN** the blade's solid is moved through soil by a script and each pose is also cut out of a voxel soil of 0.4 mm: rocked in place; rocked, sunk and rocked again; rocking ±0.05 rad while it sinks from 5 to 25 mm; slid 50 mm, stepped 1, 4 and 20 mm along its axis and slid back; slid at 10 mm, sunk to 20 mm and slid again; rolled until its rim is out of the soil and back; rolled and turned in place to 0.5 rad; circles of its hub; a creep; four seeded sequences of mixed moves
- **THEN** every phase's soil and its ∫r²dV are the voxels' within 2 % and the rim's lump, 3·√(arc/Δ)·Δ²/√12 of area (arc the rim's in the soil, Δ the lattice's 2.5 mm) times the run cut at the rim (0.08 cm³ for a sink 20 mm deep, 0.52 cm³ for a roll of 0.1 rad), and a phase the voxels cut nothing in cuts nothing. On the rig the law's passes pay that soil and q·V + ρ·ω²·∫r²dV of work within 3 % and the lump. A slot remembered as one box at one depth paid 17–28 % of the soil while rocking and sinking, nothing back beside its slot, and the whole wedge again each time the rim left the soil, which is the known-wrong

#### Scenario: What the memory forgets is named
- **WHEN** a disc slides 0.25 m and back; rolls past 60° from where its frame opened, back and out again; is set down a third time between two slots 10 mm apart, or 3 mm from one and 9 mm from the other; and is stood up 55° in a frame it opened 20° from flat
- **THEN** it pays again only what left its 0.32 m window (the slide's own kerf at most) and, on each swing past 60°, what lay behind its new frame (the wedge and its first slot at most). The third slot joins the nearer of the two and reads the soil toward it as cut (5.6 of its 6.7 cm³ paid half way between them; 15.1 of 15.6 cm³ over the slot and both ways through at 3 and 9 mm). Two slots side by side are both held, and are one once the soil between them is cut or a pass reaches both. In a frame the disc leans 0.8 rad from after a roll, a move of 3 mm along the frame's axis is within 10 % and the lump (7.26 cm³ against the voxels' 7.75), and 1 mm along the disc's own axis pays its leading face's area in the soil within 5 %. A disc stood up on the 5 mm cells its frame was opened with reads a 3 mm sink 10 to 27 % rms off over its placements on the lattice, and its phases' sum over by no more than 2 % and the skin its rolls cut past the rim there, h/2·tan of the lean with h the tip's 2.5 mm (12 to 14 %). A disc rolled 0.65 rad out of the soil pays 3 % over by the same skin

#### Scenario: A stopped pass's soil stays owed
- **WHEN** a pass asks more than its rotor holds 20 mm into uncut dry crust
- **THEN** it cuts the share its energy paid. On an ESC that drives the rotor on, the crush left is paid and then the rest is cut; on the pilot's the start cannot pay it, the rotor stays held, and set back turning after a lift its first pass pays the soil the jam left, between half and 95 % of the 6.70 cm³

#### Scenario: A feed past the hump stops the rotor
- **WHEN** a held load on one rotor's shaft at a command of 0.405 passes 0.810 N·m
- **THEN** the rotor falls through the low-rpm limit to a stop and its ESC stops after its failed starts. Under it the rotor holds a speed above 2,030 rpm, drawing at most 79.0 A

#### Scenario: A blade at rest bears on soil
- **WHEN** a three-blade prop stands on edge on dry crust, and on saturated meadow sod, under 5 to 15 N a tip
- **THEN** its tips' lowest points sink 5.8–8.8 mm, and 15.5–23.7 mm, within 3 %. On model 127 the blades bear nothing and the disc lies 106 mm in, which is the known-wrong

#### Scenario: A held rotor draws the start's limit and is stopped
- **WHEN** a rotor is held from the arm at 0.4 of stick on Bluejay 0.21's constants
- **THEN** it draws at most 5.1 A through 3 failed starts of 1.54 s, is stopped 4.91 s from the arm and stays stopped until 0.304 s of zero throttle, so a disarm of 0.300 s leaves it stopped (25.7 A, 4 starts and 6.88 s on BLHeli_S 16.7's). Model 124 draws 89.0 A and shorts a coil at 3.97 s, which is the known-wrong

#### Scenario: A held rotor on the start from before Bluejay 0.21
- **WHEN** a rotor is held from the arm at 0.4 of stick, and at the idle's command, on Bluejay 0.19.2's constants, which the drone flies (`esc_disarm: bluejay_0_19`, D-195)
- **THEN** at 0.4 of stick it draws 25.7 A through each startup and its command's current for the 26.6 ms after it (103.9, 108.7, 113.4 and 118.1 A), through 4 failed starts of 1.54 s, 0.101 s apart, and is stopped 6.55 s from the arm with 239 J in its winding; at the idle's command the four are tried at 14.4, 19.5, 24.7 and 25.7 A. Bluejay 0.21 lifts no limit and stops after 3

#### Scenario: A given-up ESC comes back only by a disarm
- **WHEN** an ESC has given its held rotor up after its failed starts, the rotor is let go, and the stick is held at zero, armed, for 5 s; then the drone is disarmed for 0.300 s, and for 0.306 s, and armed again
- **THEN** armed, the idle's command brings nothing back and no current flows; a disarm of 0.300 s leaves it stopped and one of 0.304 s clears it, on every rule set; armed again, the rotor is at 95 % of its idle 0.296 s (Bluejay 0.19.2), 0.763 s (Bluejay 0.21) and 0.300 s (BLHeli_S 16.7) after the arm

#### Scenario: A free rotor's start by its firmware's release
- **WHEN** a free rotor is armed at the idle's command on Bluejay 0.19.2, on Bluejay 0.21 and on BLHeli_S 16.7
- **THEN** it turns 95 % of the idle's 1,094 rpm 0.296 s, 0.763 s and 0.300 s after the arm, its start over at 0.280 s, 0.568 s and 0.284 s. Model 124 has no start and takes 0.195 s, which is the known-wrong

#### Scenario: The low-rpm limit by speed
- **WHEN** a rotor in run mode turns 1,000, 2,000, 3,000 and 4,961 rpm
- **THEN** its ESC allows at most 17.6 %, 38.8 %, 63.5 % and 100 % of duty, and a full command from the idle reaches the hover's speed in 55 ms, the limit read from its register once a revolution (47 ms read from the speed itself, model 127's). Model 124 limits nothing and takes 31 ms, which is the known-wrong

#### Scenario: A grind's heat fails a winding at its cut-through
- **WHEN** a motor draws 79.0 A at 2,030 rpm from the air's 15 °C
- **THEN** a coil shorts at 14.3–15.7 s across the hot-spot margin's 25 to 5 K, the motor fails at 17.2–16.5 s across the same margins (16.1 s is when the windings' mean passes the cut-through with no coil shorted), and nothing fails at 220 °C. Model 124 shorts a coil there at 10.2 s, which is the known-wrong

### Requirement: A broken blade loads its bearings
The rotor's unbalance pull SHALL load its motor's bearings through the brinell law and their fatigue life (design B).

#### Scenario: A root break dents a bearing
- **WHEN** a blade breaks at its root in a hover
- **THEN** a bearing brinells within 1 s. Model 116 pulls 299 N with no motor event, which is the known-wrong

### Requirement: A pass loads its motor's shaft and bearings as a blow
A blade's pass SHALL load the shaft and the bearings by the hub's response, on its shaft over the two bearings, to a half-sine pulse of the pass's impulse over its time, held to the pass's own peak force by lasting longer (`docs/reviews/w27-shaft.md` sections 1 and 2). Past the shaft's yield the hinge SHALL take the blow's work (section 3). A step's contact forces SHALL stay held loads. Each literal below is printed by `tools/flightbench/handcalc/w27_shaft.py`.

A shaft MAY still break on a hard wall hit until the wall's own law lets the hub give way: a stub the wall stops dead gives it about 2.3 N·s, where by hand the hub steps aside for 0.4 to 0.7 (section 6).

#### Scenario: A short blow on the hub
- **WHEN** the hub takes 0.06 N·s in 10 µs
- **THEN** the shaft takes 8.65 N·m, 0.59 of its yield, and stays whole and straight, and the bearings take 1,261 and 721 N. On model 136 its mean force is held on the hub, 96 N·m, and breaks it, which is the known-wrong

#### Scenario: The least blow that bends and that breaks
- **WHEN** blows of 10 µs and of 0.45 ms are put on the hub
- **THEN** the first bends the shaft from 0.102 N·s and breaks it from 0.682, and the second from 0.153 and 0.712. On model 136 the short one breaks it from 0.020 N·s, which is the known-wrong

#### Scenario: A pulse answered by its time
- **WHEN** a pulse lasts 0.1, 0.25, 0.5, 1, 2.5 and 10 of the hub's periods
- **THEN** the hub's peak response is 0.396, 0.943, 1.571, 1.732, 1.083 and 1.050 of its peak force's own, 4 times the ratio for a shorter pulse and 1 for a longer one

#### Scenario: A hard wall hit
- **WHEN** the hard hit on masonry is flown on 12 seeds
- **THEN** no prop is lost to a pass of under 0.68 N·s, the least blow that breaks the shaft. On model 136 stubs' passes of 0.04 to 0.07 N·s lose them, which is the known-wrong

### Requirement: The blade sheet is the prop as measured
`drone.json`'s blade sheet SHALL be the flown prop's blade as `docs/reviews/prop-root-sheet.md` measures it, hub to tip: at each of its stations the reference's chord and pitch, and its thickness closed by the published 23.3 g with the blades' roots between the hub's rim and the first span counted. The fill the mass leaves open SHALL be carried as a value and a bound, and no draw. The flapping's and the damaged rotor's elements SHALL read the sheet's own angles, their zero-lift angle and profile drag fitted to the tabled static thrust and torque, which do not move. The published pitch SHALL name the prop and set no section (`tools/flightbench/handcalc/blade_sheet3.py`; `docs/reviews/w27-pitch.md` sections 1 to 3).

#### Scenario: The sheet is held to its measurement
- **WHEN** `blade_sheet3.py --check` reads `drone.json`
- **THEN** its chord and angle are the reference's at all 40 stations, its three blades, their roots and its hub weigh 23.30 g, and its elements give 18.97 N and κ 0.01787 m at 9,000 rpm. The measured root joined to the old outer blade, a mass not closed, the old fit, and a chord shifted one station each fail, which are the known-wrongs

#### Scenario: The flapping reads the sheet's angles
- **WHEN** the flapping is built from `drone.json`
- **THEN** its 19 stations carry the sheet's chord and its angles less −3.16° of zero lift. The published 5 inches' helix, which every model before flew, stands 34° steeper at the root station and 2.9° flatter at 75 mm, which is the known-wrong; the log's header says which flew

#### Scenario: The sheet alone moves the goldens
- **WHEN** each golden is flown with model 126's blade and the flapping on its helix, and with `drone.json`'s
- **THEN** the first is the line's own run before the sheet, bit for bit, and the second parts from it where the rotors first turn

#### Scenario: The hover and the lift-off stay the pilot's
- **WHEN** the lift-off is flown at 1, 2 and 3 kg of cargo on the player default's curve
- **THEN** the OSD reads 23, 27 and 32, as before the sheet

### Requirement: A strike bends a blade only as far as its load reaches
A load of τ seconds SHALL bend a station over the arm min(x, ℓ), ℓ = √(2aτ/π) widened by the sections' taper and held to the section's own shear time, against the blade's strengths at the load's rate, φ = 1 + 0.11 a decade of strain rate, 1 to 2 (`docs/reviews/w27-strikes.md` sections 1.2 and 1.3). A held load SHALL keep the steady arm and φ 1. Each kind of strike SHALL act for its own time (section 1.4), and a break's fracture energy SHALL keep the sheet's value. Each literal below and in the requirements after it is the note's hand number, printed by `tools/flightbench/handcalc/w27_strikes.py`.

#### Scenario: A short load bends only its reach
- **WHEN** 100 N acts edgewise at 0.90 R for 30 µs, and for 1 ms
- **THEN** the stations 31, 51 and 100 mm inboard are bent with 2.75, 3.87 and 3.81 N·m, and with the steady 3.1, 5.1 and 10.0 N·m. On every model to 132 each load is steady, which is the known-wrong

#### Scenario: The strength at the strike's rate
- **WHEN** a load lasts 5 µs, 30 µs, 1 ms, and is held
- **THEN** the blade's strengths are 1.83, 1.75, 1.58 and 1.00 times the sheet's

### Requirement: A soil's stones nick, chip or break a blade by their size
A stone met by a pass SHALL sit at a radius drawn from `soil.stones` by the swept segment's area and bend the blade through the reach's law, held to the moment its speed imposes on the section it strikes, u·√(EI·ρA), carried inboard by the taper. It SHALL nick the edge only until the edge, giving way, and the stone share a speed. A station nicked or worn through SHALL sever the blade there (the note's section 2).

#### Scenario: A field's stone nicks the edge
- **WHEN** a 3.5 mm stone is met at 5,315 rpm at 0.989, 0.966, 0.921 and 0.876 R
- **THEN** the blade is whole, its tip at 0.54 of its mean strength, with nicks of 0.098, 0.105, 0.091 and 0.081 mm; at 7,768 rpm it is whole still, its tip at 0.71. On the groove's model the last three break the blade at 17.0, 17.0 and 19.8 mm, and on model 133 the nicks are 0.21, 0.16, 0.13 and 0.11 mm, which are the known-wrongs. (To model 137 the first chipped a pointed apex the prop does not have.)

#### Scenario: A track's stone nicks a grinding blade and breaks a fast one where it hits
- **WHEN** an 11 mm stone is met at 0.944, 0.921 and 0.876 R, at 5,315 rpm and at 7,768 rpm
- **THEN** at 5,315 rpm the blade holds at 0.89, 0.89 and 0.82 of its mean strength with nicks of 0.12 to 0.14 mm, and at 7,768 rpm it breaks at 117.0, 114.1 and 105.6 mm. The least speed that breaks it at 118 mm is 74.0 m/s, and to 7,768 rpm no hit breaks it more than 12.7 mm inboard. On model 133 it breaks at both speeds, at half of the least speed, and up to 58.5 mm inboard, which is the known-wrong

#### Scenario: A slow stone breaks nothing
- **WHEN** an 11 mm stone is met by a mid-span section, 45 to 65 mm from the hub, at 21.6 m/s
- **THEN** it bends the blade to 0.27–0.29 of its mean strength. On model 133 it bends it to as much as 0.36, and it broke the blade of the sheet before 11 to 15 mm inboard, which is the known-wrong

#### Scenario: A grind outlives a field's stones
- **WHEN** a rotor at the hover's duty mills dry crust, and meadow sod, 20 mm deep at 0.1 m/s with the table's stones in
- **THEN** it turns 4,476 rpm on 62.1 A, and 4,919 rpm on 57.1 A, within 10 %, and no blade is shorter than 101.6 mm at 20 mm of sink. On the groove's model the first blade breaks 7 to 96 ms in, which is the known-wrong

### Requirement: A wall met edge-on cuts the blades back
A blade SHALL bend over a face only while the tip force its flap needs, k_f·p/sin β, is under the force that breaks a station flatwise. Past that the face SHALL stop it: its push along the span folds the blade once its growth passes `ContactSpec.FoldGrowth`, and the blade breaks where the face's force passes a station's strength or half a wave inside the face; a blade that does not fold is crushed back to the face, its friction paid on the section under crush. A blade whose bite is within its own shortening under the face's force, or whose fold the push has not the work to snap, SHALL ride over the face whole for the push's friction. A fold and a break SHALL cost the rotor the fracture's work and the rub of the face's push until the blade lets go, at most the bending energy that winds the blade up to its strength (the note's section 3).

The drone SHALL get from such a pass only what it took from the rotor: its drag the rotor's lost momentum over the radius the face's force acts at, never inside the blade's root, its push one whose friction there is at most that momentum, and no moment about the rotor's axis.

#### Scenario: A near-level drone into masonry at 10 m/s
- **WHEN** the edge-on passes of `--strike-one wall 10 1` are flown
- **THEN** no pass leaves a tip more than 2.86 mm past the face, and by hand the faces at 119.9, 91.7, 64.3 and 38.6 mm leave tips at 102.7, 14.1, 14.1 and 14.1 mm for 5.68, 4.42, 3.19 and 2.26 J. On model 126 the tips stay at 122.7–125.6 mm, which is the known-wrong

#### Scenario: A blade bends over a face only within its flap
- **WHEN** a face stands 0.05, 0.07, 0.20, 0.50 and 1 of sin β to the disc at 7,768 rpm
- **THEN** the blade bends over it to 1.7, 2.3, 6.7, 16.6 and 33.3 mm of bite and no further

#### Scenario: A graze folds the tips and the rotor turns on
- **WHEN** the rim is 3, 5, 8 and 13 mm into masonry at 4,516 rpm
- **THEN** the pass leaves the tip at 108.4, 105.6, 99.9 and 91.3 mm and the rotor at 83, 83, 77 and 68 % of its speed. On model 126 the same graze asks up to 35.1 J of a rotor holding 6.9 J, which is the known-wrong

#### Scenario: A shallow bite is ridden over
- **WHEN** a whole blade is 0.4, 0.5 and 0.6 mm into masonry at sin β 0.01 and 4,516 rpm, and one cut at 115.6 mm is 0.3 mm in
- **THEN** each passes whole, for 3.38, 4.45, 5.48 and 3.09 J, and the rotor keeps 79, 71, 62 and 81 % of its speed; 1 mm in, the whole blade folds to 114.1 mm. On model 135 each is chipped, which is the known-wrong

#### Scenario: A face inside the blade's root pushes by the root's lever
- **WHEN** a blade meets a hard face 0.09 mm from the rotor's axis, and one the hub is 4 mm in
- **THEN** the drag times 12.7 mm, and the push's friction times 12.7 mm, are at most what the rotor lost, and the drone turns about the rotor's axis by nothing. On model 135 the first gives the drone tens to hundreds of N·s, which is the known-wrong

#### Scenario: A hard hit cuts the leading rotor back to the wall
- **WHEN** a drone falls side-on into a masonry wall at about 1.2 m/s along its normal, on 23 seeds
- **THEN** no pass leaves a front-left blade past the face by more than 2.86 mm or takes over 7 J, and the wall does not stop that rotor while a blade is longer than 26 mm. On model 135 it stops on its second pass, its blades whole, which is the known-wrong

### Requirement: A stopped rotor is caught or lost by its ESC's zero-cross wait
In run mode the ESC SHALL fly its firmware's period register: updated at each commutation by the firmware's averaging, read once a revolution for the limit by speed, and the run lost when a zero cross is later than 37.5° of the register's time plus Comm_Period4x_H × 0.512 ms, or when the register passes the minimum speed. The zero crosses SHALL sit at fixed angles of the rotor, placed by `motor.pole_clocking`, drawn once a motor within one sector (the note's section 5).

#### Scenario: A rotor only slowed keeps its run
- **WHEN** a rotor at 4,516, 5,580, 7,768 and 11,912 rpm slows so that one sector takes 15, 16, 14 and 13 times its last, and one time more
- **THEN** the run is kept, and is lost: the wait is 15.19, 16.62, 14.55 and 13.43 sectors there, by the register's high byte

#### Scenario: A stopped rotor is caught by where it stopped
- **WHEN** a rotor is stopped dead and freed at once, over the clocking's range, at 4,516 rpm and duty 0.45, at 4,516 rpm and 0.25, at the hover's 7,768 rpm, and at 11,912 rpm and full duty
- **THEN** it keeps its run from 100 %, 55 %, 28.5 % and 20 % of positions, the timeout 4.61, 4.61, 2.56 and 1.54 ms, drawing the commanded stall current until then. On model 127 every stop is lost at once, which is the known-wrong

#### Scenario: A rotor held on a face is lost
- **WHEN** a rotor stopped at 4,516 rpm and duty 0.45 is held 5 ms before it is freed
- **THEN** its run is lost from every position, its power is off for the firmware's pause, and it starts again

#### Scenario: A strike within a step
- **WHEN** a strike stops a rotor inside a 1 ms step and holds it back at the angle where its blade met what stopped it, once, and again each step
- **THEN** stopped once it is caught from the same share of positions as above; held back each step it is lost within its wait, and no zero cross it never reached moves its register

#### Scenario: A hard hit on a wall
- **WHEN** a drone falls side-on into a masonry wall at about 1.2 m/s along its normal and its rotors jam on their stubs and on what they fall on, on 100 seeds
- **THEN** on the ESC's clock over 5 % of the jams of a running motor keep its run 20 ms on, at least three times the share on model 128's rules, which is the known-wrong, and a flight whose jam is caught replays bit for bit

#### Scenario: The clocking is drawn once and logged
- **WHEN** a flight starts
- **THEN** each motor's clocking is one draw from the stream `motor.pole_clocking`, uniform from 0 to 8.57°, in the header with its bound; a replay flies the same ones and matches bit for bit

### Requirement: A blade meets a face that comes to it
Above the rest speed a blade SHALL meet a face that comes to it, not only one it turns into (the note's section 7). On a rotor whose blades come 5 ms apart or more (under 4,000 rpm on three; numerical, a height of 10 mm at 2 m/s), a blade in soil SHALL pay its pass step by step, for the soil it moves into that no pass, blade or dent of that rotor has cut; and a blade a hard face, or a softer one that is no soil, has come past by a station's span more than its passes there have met SHALL take its pass where it stands; how deep they have met it SHALL fall as its tip comes out, by its turn, by what a pass cut off it, or by being set down on the face as the rotor is stopped. A passage over such a face SHALL be paid once: its deepest pass decides what becomes of the blade, and owes only what the passage's earlier ones have not paid. A rotor a face holds under its rest speed, soil or not, SHALL be logged as jammed once, until it has turned a blade's interval without falling under it. A rotor a pass has stopped on a hard face SHALL stand on it: turned out on the side its deepest blade stands on, until that blade's corner is at the face or another blade's tip would lie as deep. What a blade at rest presses in SHALL be cut out of the same groove. A resting pair that begins in overlap SHALL begin with that overlap as its slack, unless the blade lies over the place it last rested. A faster rotor's passes SHALL be unchanged.

#### Scenario: A slow blade lowered into the ground
- **WHEN** a rotor braking from 50 rad/s to rest, through the rest speed of 8.53, is lowered into dry crust at 2 m/s, from 16 phases of its blades
- **THEN** no blade is deeper in uncarved soil than its frontal height at any step; the soil cut is what the blades' outlines swept, within 5 %; the rotor and the body pay for it; and the blades come to rest with no force stored. Without the rule a blade is carried up to 79 mm in unmet, which is the known-wrong

#### Scenario: A slow blade lowered onto asphalt
- **WHEN** a rotor braking to rest from 400, 200, 100 or 50 rad/s is lowered onto asphalt at 2 m/s, from 16 phases of its blades
- **THEN** no blade's own tip, as its passes have left it, is deeper than a station's span, 2.86 mm, past what they have met there, at any step it turns, and the blades come to rest on no more than what that step's own way presses by hand. Without the rule a tip is carried 66 mm in and comes to rest on 20 kN, which is the known-wrong

#### Scenario: A passage over a face
- **WHEN** a rotor is held at 150 to 380 rad/s with its rim 0.2 to 4 mm past asphalt or timber, a bite whose pass does not stop it
- **THEN** under a station's span of bite each blade's passage takes one pass, for the line's work within 0.1 %; at 4 mm timber's work is the line's within 2 %, and asphalt cuts back every blade it cuts on the line. A standing pass and a crossing both paid in full take 87 passes for 48 passages, which is the known-wrong

#### Scenario: A driven rotor in the soil
- **WHEN** a drone lies on dry ground with its throttle on, a rotor creeping through the soil as it is stopped and driven on every millisecond
- **THEN** no rotor is logged jammed twice in the soil without having turned a blade's interval over the rest speed between. A jam a step is the known-wrong

#### Scenario: A driven rotor against a hard face
- **WHEN** a rotor driven on at 40 rad/s is stopped by asphalt blow by blow, is lifted out, runs, and is let down again
- **THEN** it is logged jammed twice, once a stay; each blow owes the rub less what the ones before it in the stay have paid; and the blows and what they pay are the same as when each was logged

#### Scenario: A rotor thrown loose from its dent
- **WHEN** a stopped blade is pressed 40 mm into dry crust and its rotor is then turned at 40 rad/s for 5 steps
- **THEN** it carves the soil it turns into, 4.2 cm³ by hand within 10 %, and not the 3.3 cm³ it lay in. Without the dent in the groove its next pass takes a whole first pass's 23.2 cm³, which is the known-wrong

#### Scenario: A touch and a held break
- **WHEN** a hover-speed rotor's tip is slid along dry crust 1 pm to 2 mm deep, and one 20 mm deep has a station worn to a fifth of its chord
- **THEN** no touch carves more than its blade's own solid under the face, and its push is under (p + ρ·u²)·h·d; and the pass that stops the rotor short of breaking the thin blade leaves the rest of its crush owed, as a sound blade's does. A cell counted whole asks 5 kN of a tip 1 nm deep, and a held break that owes nothing lets the blade go, which are the known-wrongs

### Requirement: A latched pair holds a face, not a plane
A pair latched on a rigid box SHALL be pressed by the face it is latched on only where that face is (`docs/reviews/w27-contacts.md` section 1): under the part along the latched normal, by the plane; past the face's edge, by the box's edges and corners along that normal, the box grown by the part's radius; beside the box, not at all, its latch let go as an ordinary break. How thick the box is SHALL play no part. A pair lost while its part lies under the face it presses SHALL be logged as a Tunnel, and one lost beside its box SHALL log none.

A cylinder's cap and rim and a box that carries a soil surface MAY keep the plane. A broken leg's loose piece SHALL keep it: it has no body beside it to take a face from.

A capsule's latched depth SHALL still be read over the place its plane was taken at; its way out along the normal is task 1.13b's.

#### Scenario: A part carried off a box's edge
- **WHEN** a motor's can (18.6 mm, 12 kN/m out of its arm's plane) pressed 23 mm onto a steel box is carried past the box's edge
- **THEN** it bears 276.0 N over the face, 275.7 N 1 mm past the edge, 109.0 N at 18 mm and nothing from 19 mm on, with one break and no Tunnel. On model 138 the plane presses 276 N beside the box until the box leaves the margin and a Tunnel is logged, which is the known-wrong

#### Scenario: A thin box
- **WHEN** the same can is pressed 23 mm onto a 2 mm plate and carried off its edge
- **THEN** it bears at every step what it bears on a 0.2 m block

#### Scenario: A part on an edge that rises
- **WHEN** the can, 10 mm past the edge, is raised until it is clear
- **THEN** it bears 241.0 N at the start and 181.0 N 5 mm up, along the normal it was pressed by, and nothing from 21 mm up. On model 138 the corner takes it 1,622 N sideways as its core crosses the face's plane, which is the known-wrong

#### Scenario: Beside the box and back
- **WHEN** the can has slid 25 mm past the edge and is brought back 3 mm into the box's side
- **THEN** the side bears it 600 N and nothing presses it along the top's normal. On model 138 the plane presses it up all the way, which is the known-wrong

#### Scenario: A hard wall hit
- **WHEN** the hard hit on masonry is flown on 100 seeds, on the skids' drone and on the pilot's
- **THEN** no flight logs a Tunnel. On model 138 4 and 6 flights log one, which is the known-wrong

### Requirement: A held blade pushes no harder than its free shaft can carry
A blade that stands in the face that stopped its rotor SHALL keep its place there as the drone moves on, the rotor turning with it on its free shaft (`docs/reviews/w27-held-blade.md`). Along the blade's motion it SHALL push the drone only with what the rotor's momentum takes: its motor's drive, and what turns the rotor to the drone's speed there, within the face's crush. Along the shaft it SHALL push as the blade's own spring, wound by the drone's way and its climb up its pitch, until the face yields or the blade breaks at its flatwise strength; from a groove open to the face's side it SHALL only push out. Along its span it SHALL push by the friction of the two, in soil at most the soil's shear strength over what presses it, and the bent blade's lean. No moment about the shaft SHALL reach the drone. A rotor let go SHALL go on at what the face turned it at.

#### Scenario: A drone past a branch that holds a blade
- **WHEN** a drone flies past a 30 mm timber branch 60 mm to either side of a hub at 3 and 10 m/s, the branch holding a blade, its motor cut or at the hover's duty
- **THEN** the moment about the shaft is nothing, the push along the blade's motion is the rotor's lost momentum over the blade's radius, and what the drone and the rotor lose in energy is what the wood, the slide and the spring took, within 7 %. A push of 0.5 N·s in a step that no rotor paid for is the known-wrong

#### Scenario: A branch met in flight
- **WHEN** the pilot's drone meets a 30 mm branch at 3, 6 and 10 m/s, on 8 seeds each
- **THEN** a tenth of a second on, the middle seed keeps over 0.93 of its speed at each and at most one flight's motor has met the branch. Under 0.6 of the speed kept at 3 m/s, a motor in the branch on over 5 of 8, is the known-wrong

#### Scenario: A held blade lifted across its face
- **WHEN** the hub of a rotor held by a branch is lifted along its shaft at 1 m/s
- **THEN** the blade pulls it back by 1.4 N a millimetre, and breaks at its flatwise strength, 56 N by hand within 4 %, 41 mm up. A blade broken in the first step by over 200 N is the known-wrong

#### Scenario: A held blade in soil
- **WHEN** a rotor a soil has stopped 20 mm deep is drawn along it at 3 m/s and across it at 0.5 m/s
- **THEN** its blade pushes no harder along its motion than its motor or the soil's crush on its front, along its shaft than the soil's crush under its plan, and along its span than the soil's shear strength over both and the bent blade's lean

#### Scenario: A held blade pressed flat into soil
- **WHEN** a rotor stopped with its disc flat on dry crust is pressed down at 1 m/s
- **THEN** its blade breaks at its root, at its flatwise strength at the middle of its load, 189 N by hand within 5 %. A blade that never breaks there is the known-wrong

### Requirement: A stopped blade bears along its span as a column
The force along a resting blade's span SHALL be held to its column's load, the Euler load of the blade as it is from its root to the load (8.2 times it while a soil holds the tip), and the fold past it SHALL break the first station whose moment passes its flatwise strength (the note's section 8).

#### Scenario: A whole blade pressed end-on on a rigid face
- **WHEN** a stopped, whole blade is pressed end-on on asphalt
- **THEN** it carries 30.2 N on its tip, and breaks at 94.1 mm once driven 68.7 mm further. On model 126 the span is rigid, which is the known-wrong

#### Scenario: A blade end-on into dry soil
- **WHEN** a stopped blade is driven end-on into dry crust at 2.5 m/s with 1 kg behind it
- **THEN** it stops inside 74.5 mm, whole

### Requirement: A flight may begin with its rotors turning
A flight's setup MAY say that it begins flying (`FlightSetup.StartFlying`): the stationary state of a drone that has held a throttle stick for long (design 14). The controller SHALL be armed with its throttle's path settled at the stick and its I terms at the trim, each ESC SHALL be in its run at the mixer's duty, each rotor SHALL turn at the speed its duty holds, and the frame's modes SHALL rest under the thrust. With no stick given it SHALL be the hover's, found so that the rotors as drawn carry the weight with no moment about the centre of mass. The start SHALL be a function of the setup alone, never of how it was found, and the header SHALL record it in an entry of its own, so that the flight replays bit for bit whatever its start velocity and body rate; a flight begun at rest SHALL keep its header's bytes and every bit of its run, and the start SHALL take a model number of its own so that a build without it refuses such a log. What the start leaves out SHALL be named with its size (design 14): the wind, the loads of the start's own velocity but the thrusts' moments, a tilt, a surface within 0.6 m, the packs' settling and the motors' heat. An ESC armed on a turning rotor without the start's word SHALL do its whole start.

#### Scenario: A flight begun at its hover holds
- **WHEN** the repository's drone at its nominal loadout begins flying 300 m up in still air, each rotor as drawn, and the stick the core found is held
- **THEN** without the hover's own motion (each rotor's wake, the gyro's noise) its first step moves it by under a millionth of g and in its first second it sinks under 15 mm (the packs' sag from rest, as at a take-off: 10 mm by hand), never rises, tilts under 0.01° and keeps every ESC in its run; as flown its first second is no rougher than 1.5 times the roughest of its next four. Begun at rest and armed at once it is 2.7 m lower when its rotors idle, and with its I terms empty it tilts 0.5° in its first second, which are the known-wrongs

#### Scenario: The frame begins at rest under the thrust
- **WHEN** the same drone begins at its hover and the stick is held for 0.2 s
- **THEN** each hub stands up its arm by its thrust over the arm's stiffness (0.89 mm, within 20 %), a step under the start's loads leaves the modes' rates within 1e-6 of what it gives modes begun at no deflection, and the hubs move under a twentieth of what those ring. Modes left empty ring in full, which is the known-wrong

#### Scenario: Begun at its hover with sag compensation
- **WHEN** the same drone begins at its hover with `vbat_sag_compensation` 100 and the pack's six cells forced
- **THEN** the controller has found the pack, its sag filter is at the bus under the hover within 5 mV, the first loop commands what the start holds, the first step moves it by under a millionth of g, and in its first second the height stays within one step of the compensation's staircase (21 mm)

#### Scenario: The trim is found, not typed
- **WHEN** the same drone begins at its hover, and then with the found stick and I terms given back, with a stick of 0.6, with empty I terms, and under `min_check` with airmode on
- **THEN** the rotors as drawn lift the weight and make no moment about the centre of mass on any of the three axes, to 1e-6 N and N·m (with the I terms empty each axis keeps over 1e-4 N·m, which is the known-wrong); the first loop commands the start's duties; the found trim given back is the same start bit for bit; a typed stick is taken and given terms are kept; under `min_check` with airmode not past its start no I term is found; and a start at 5 or 20 m/s forward in still air leaves each rotor within 1e-7 of its speed in the first step, as the hover does (2e-5 and 3.5e-4 when found without the rotors' share of each other's air, which is the known-wrong)

#### Scenario: A loaded hover finds its trim
- **WHEN** 80 hovers begin flying with 2.3 to 2.9 kg added off the centre, at charges from 0.1 to 1 and −10 to 35 °C, and one with 2.43 kg added descends at 5.5 m/s while moving across
- **THEN** each finds its stick and its I terms and its rotors lift the weight within 1e-7 N, a tenth of the trim's tolerance; the descending one, whose I terms pass a hundred, finds its trim in a seventh round. A rotor solve that returns its bracket's older end leaves 9.9e-7 N, and a trim of six rounds and no more refuses the descending one, which are the known-wrongs

#### Scenario: A start that cannot be is refused
- **WHEN** a setup begins flying without the propulsion, with a part of 40 kg, or at a stick of 1.2
- **THEN** each is refused with its reason

#### Scenario: A flight begun flying replays
- **WHEN** such a flight in a Windy field flies the powered golden's manoeuvres for 8 s into a log, and four more hold the found stick for 2 s each: begun at 5 m/s forward in still air, at 8 m/s across and 2 m/s down in the Windy field, turning at 60°/s about each axis, and at 3 m/s with the hubs half a metre over the floor
- **THEN** each headless replay matches every record, a step allocates nothing after the first, the header's entry holds the stick and the I terms the core found, the found trim given back builds the same rotors bit for bit, and a flight begun at rest writes no entry. A stationary state that keeps the thrusts of the evaluation before it diverges at the first step on all four moving starts, which is the known-wrong

#### Scenario: The goldens that armed in free fall begin flying
- **WHEN** the powered, rain and storm goldens fly from rest over model 129's record, and then begun flying
- **THEN** from rest each is model 129's run bit for bit; begun flying each stays at its 300 m or above through its first 2 s (290.4, 289.6 and 289.0 m from rest) and tilts 3.4°, 1.2° and 4.5° at most (25.1°, 3.8° and 62.8°)

#### Scenario: The ESC's clock under a flight begun flying
- **WHEN** the same three goldens begin flying on model 127's ESC over its record, and then on the ESC's clock
- **THEN** on model 127's ESC each is the run the start had before the clock, bit for bit; on the clock the rotors keep those bits until the script first takes them under the limit by speed, 6 s in, and the flights then part by 0.12, 0.10 and 0.04 m at most

#### Scenario: The clock begun at any angle of the rotor
- **WHEN** a rotor turns at the stationary speed of a duty of 0.43, and of 0.08 where the limit by speed is under full, at 0, 0.05, 1.0 and 2.5 rad, and its ESC is said to run
- **THEN** it is in its run 50 ms on, a sub-step moves its speed by under 1e-9 of it and 50 ms by the packs' sag alone

#### Scenario: An ESC armed on a turning rotor
- **WHEN** a rotor turns at the stationary speed of a duty of 0.43 and its ESC is armed at that duty
- **THEN** with the start's word it is in its run at the first sub-step, which moves its speed by under 1e-9 of it; without the word the ESC begins its start, every FET off for 0.1 s, and the rotor has coasted under 0.9 of its speed 50 ms on

### Requirement: The upturned drone's motors fail by heat only at high throttle
A drone that a crash leaves on its back with its rotors turning under a held throttle SHALL fail no motor by heat at 0.6 of stick and below, and SHALL fail motors by heat at 0.8 of stick and at full throttle, sooner with more throttle (D-083's account as D-195 restates it, P26). Flat on its payload, its props clear, the ESC's rule set SHALL make no difference before a motor has failed, and the failure SHALL come inside the hand's window. Tipped on its props, the bars SHALL hold as counts over seeds on the rule set `drone.json` names, Bluejay's start from before 0.21. A motor that its ESC has given up cold SHALL NOT count as failed. A drone armed from rest on its back SHALL NOT start the rotors the ground blocks.

#### Scenario: Upside down, flat on its payload
- **WHEN** the drone lies on its back on the dirt track 6° off flat, on its payload, its rotors turning under a throttle of 0.3, 0.45 and 0.6 held for 120 s, of 0.8 for 120 s and of 1.0 for 60 s, on 3 seeds each
- **THEN** at 0.3 to 0.6 no coil shorts, no rotor leaves its run, and the hottest winding ends within 4 K of 38, 66 and 113 °C; at 0.8 a motor fails by heat between 106.9 and 113.4 s and at full throttle between 45.3 and 48.2 s; and on Bluejay 0.21 the first failure comes at the same step

#### Scenario: Upside down, tipped on its props
- **WHEN** the same drone lies tipped 24° onto its low props, its rotors turning under a throttle of 0.3, 0.45 and 0.6 held for 120 s and of 0.8 and 1.0 held for 240 s, on 8 seeds each and on 24 at 0.8, on Bluejay 0.19.2's start
- **THEN** at 0.3 to 0.6 no motor fails in the first minute and one fails in at most one flight of eight after it; at 0.8 a motor fails by heat in 19 flights of 24 or more, the least count that a rate of one in two gives in under one set of a hundred, and at full throttle in three of four or more, none sooner than 21.5 s, the middle first failure at full throttle before the one at 0.8; and each rotor's time out of its run is printed. Bluejay 0.21 rocks the drone until its blades are cut back and fails a motor at 0.8 in fewer than half of the same 24 flights, and the three laws the case was first written on (the ESC without its firmware's rules, the dirt that bound a turning rotor, the soil without a groove), with the held blade they flew, fail two motors or more at 0.6 inside 30 s: each is a known-wrong

#### Scenario: Armed from rest on its back
- **WHEN** the same drone lies fallen on its back at rest and is armed with the throttle left down for 30 s
- **THEN** each rotor the ground holds is tried four times and given up by its ESC within 6.55 s of the arm, or of the run it lost as the drone settled onto it, its windings stay under 24.8 °C from the air's 15 °C, no coil shorts and no motor fails. Model 124's ESC stops nothing and drives the held rotors at the idle's 14.4 A for good, over three times their mean current, which is the known-wrong

### Requirement: The dirt in a motor's gap rubs by the bell's spin and does not bind a turning rotor
Soil SHALL reach a motor's gap only as the dust of dry soil that its prop carves or its bell scrapes, by the note's share, and a wet or saturated soil SHALL give none (`docs/reviews/w27-dirt.md` section 3). The gap SHALL keep at most its loose fill. A full gap SHALL drag μ·m·ω²·r̄·r_s, its heat going into the motor, and SHALL NOT bind a turning rotor (section 4). A plastic soil that a bell's own load presses into the gap SHALL drag by its cohesion while the bell bears, and a stopped rotor SHALL keep it against its ESC's start (section 5). Each literal below is printed by `tools/flightbench/handcalc/w27_dirt.py`.

#### Scenario: A carve's dust reaches the gap
- **WHEN** a rotor carves 10 g of dry crust; and a prop carves the dirt track, and a bell scrapes it, dry, in Rain and in Severe rain
- **THEN** 476.2 µg enters its gap from the dry crust, and the track's dust enters when it is dry and none in Rain or Severe rain. On model 128 70.7 mg enters from the crust at 20 mm deep, and the track's soil in every weather, which is the known-wrong

#### Scenario: A full gap rubs by the square of the speed
- **WHEN** a gap full of dry crust's dust (635.5 mg) turns at 2,030, 5,140, 7,768 and 11,912 rpm, and stands still
- **THEN** it drags 0.0042, 0.0268, 0.0612 and 0.1439 N·m and nothing at rest, and ten more fills leave its mass the same. On model 128 it drags 0.453 N·m at every speed and packs on to 1.850 N·m, which is the known-wrong

#### Scenario: A grind outlasts its dirt
- **WHEN** a rotor at the hover's command mills dry crust 20 mm deep for 10 s, cutting what a sink of 0.1 m/s cuts there, with its gap full and with it clean
- **THEN** the full gap takes 86 rpm of its speed after 1 s, the rub's own part, and 96 rpm after 10 s, with the rub's heat in the motor too, each within 10 %, and the rotor is never bound. With model 128's dirt the gap packs within 2 s and the rotor stops, which is the known-wrong

#### Scenario: A plastic soil holds a stopped rotor
- **WHEN** a bell bearing 22 N presses its opening on saturated meadow sod, and on the saturated dirt track
- **THEN** the sod enters and drags 0.041 N·m while the bell bears, and the track does not enter. A stopped rotor whose gap is full of saturated burnt-field soil (0.068 N·m) is not turned by Bluejay 0.21's start and is turned by BLHeli_S 16.7's and Bluejay 0.19.2's

### Requirement: A leg piece leaves with the energy its leg held
A leg piece that breaks off SHALL leave with the drone's motion at its parts and with what its leg held at the load that broke it: its bent and pressed tube's energy, given to it as the impulse of the tube straightening against what it touched (`tools/flightbench/handcalc/w27_loose_pieces.py`, which prints each literal below). It SHALL be handed nothing for the overlap its leg's give had it drawn into. After that a piece SHALL gain energy from nothing but its fall and the air, SHALL come to rest on what it lies on, and SHALL NOT move the drone. A leg that slides out of its clamp lets its load down over its grip and leaves without that impulse.

#### Scenario: A tube breaks square on a hard face
- **WHEN** the pilot's leg lets go of 33 N across its foot (7 N·m at its clamp) on a hard face square to that force, its foot drawn 31 mm into the face
- **THEN** its piece leaves at 3.7 m/s and 97 rad/s with 0.27 J, within 0.03 J, of the 0.49 J the tube held. Model 142 hands it over ten times that by its overlap, which is the known-wrong

#### Scenario: A tube breaks standing on a face
- **WHEN** the same leg lets go of 33 N across its foot and 80 N along it, on a face 0° to 90° off square to the tube
- **THEN** the impulse is the hand's flown beam's within 8 % and 1 mN·s: 0.4 m/s off a face square under it, where the friction ends with the push, up to 4.0 m/s off one that leans 25° to 40°

#### Scenario: A piece keeps to its energy
- **WHEN** the review's flights are flown: the skids' slide #61 seed 1 into the straw, the pilot's slide #413 seed 1 and the hard hit of seed 95
- **THEN** no piece passes 1.04 J or gains over 0.1 mJ, none is stopped by the last guard, and the drone's step records are model 142's bit for bit. Model 142 throws them with no bound, 23 J and 1.4 kJ, which is the known-wrong

#### Scenario: A piece falls and lies
- **WHEN** a leg's tube falls 1 m onto a steel floor
- **THEN** it reaches the floor at 4.4 m/s, never has more energy than it fell with, and comes to rest on its side with its centre 3 mm up, at 0 B a step
