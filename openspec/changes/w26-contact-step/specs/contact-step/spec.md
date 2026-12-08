# Spec Delta

## Purpose

The contact as the pilot's scope asks it closed (B1, D-TBD): the step held by a rule and a proof, friction in the sockets' play, sourced soil rows under the tips, and the liftoff, landing and slope proofs on the drone the pilot flies, each against a known-wrong.

## ADDED Requirements

### Requirement: The contact's step is held by a rule
Every contact pair's mode SHALL be read from the files, with the test value S = (ω·dt)² + 2c·dt/m_eff at dt = 1 ms. A pair that can bear the drone at rest, at liftoff or in a landing (the legs, the soil, the sockets, the stand) SHALL keep ω·dt ≤ 0.316; every pair SHALL keep ω·dt ≤ 0.775 and S ≤ 1, a quarter of the step's limit of 4 (PHB-01, PHB-05, PLT-04). The 1 kHz step SHALL never be varied.

#### Scenario: Every pair is inside its bound
- **WHEN** the mode table is built from `drone.json`, `physics_materials.json` and `surfaces.json` at 0, 1, 2 and 3 kg of cargo, legs on and legs off
- **THEN** the drone on its legs reads ω·dt 0.10–0.21 on a rigid face and less on every soil, the worst pair reads at most 0.775 with S at most 1, and the table is printed by `flightbench --contact-modes`

#### Scenario: A stiffer leg fails the rule
- **WHEN** the same table is built with the legs' spring 64 times stiffer
- **THEN** the legs' rows pass ω·dt 1.0 and the test fails

### Requirement: The step is proven on the contact chain
The contact chain alone (the contact model and the rigid body under gravity) SHALL give the same landing at 1 ms as at 1/16 ms within a stated tolerance, on the pilot's drone with its legs alike (TST-03).

#### Scenario: A finer step changes nothing a pilot could feel
- **WHEN** level drops at 0.5 and 1.0 m/s on asphalt, dry crust, and dry and saturated meadow sod, a 0.5 m/s drop with 0.3 m/s along on asphalt and on dry sod, and a 0.5 m/s drop tilted 10° on asphalt are flown at 1 ms and at 1/16 ms
- **THEN** the peak leg load and the rebound's speed agree within 3 %, the deepest and resting sinks within 3 % or 0.1 mm, the slide within 10 % or 1 mm, and the time to rest (under 1 cm/s) within 10 % or 20 ms

#### Scenario: The proof can fail
- **WHEN** the same drops are flown with the legs' spring 64 times stiffer (ω·dt 1.2–1.6)
- **THEN** at least one level drop's rebound differs between the two steps by more than 10 %

### Requirement: The sockets hold by friction
Each leg's tube SHALL keep its offset in its socket's play as a state held by Coulomb friction at its seat: a hold of μ·|P|·g/L at the tip, with μ the leg's drawn static value (0.27 in 0.22–0.30, published), sliding at 0.15/0.27 of it, P the leg's axial load, g the socket's depth and L the tube's free length; inside the play the tube SHALL move only when the push across it passes the hold, and past the play it SHALL bear as before (PHY-02, PHY-03, PHY-24). No new random draw SHALL be added.

#### Scenario: At rest nothing rattles
- **WHEN** the range golden's flight ends, 12 s after its landing on the straw with the rotors idling
- **THEN** the drone's speed is under 10 mm/s (model 112: 16.3 mm/s), and with `friction_kinetic` 0 it is over 10 mm/s again

#### Scenario: A landing on sod comes to rest
- **WHEN** the drone lands level at 0.5 m/s with the throttle cut on dry meadow sod
- **THEN** it is under 1 cm/s within 1.0 s of the touch, and with `friction_kinetic` 0 it is not

#### Scenario: A sway's loss is the seat's work
- **WHEN** the contact chain at rest on asphalt is swayed ±3 mm at 2 Hz for five cycles
- **THEN** the work the contacts take from the sway equals the sum over the legs of μk·|P|·(g/L) times the path of each socket's offset within 5 %, no offset passes its stop, and a sway of ±0.15 mm moves no socket at all

#### Scenario: With no friction the flight is model 112's
- **WHEN** any golden is flown with `friction_kinetic` 0, the jaws' friction 0.30 in 0.20–0.40, the tangential ratio 0.5 and model 112's `surfaces.json`
- **THEN** its records and events are its model-112 pin, bit for bit

### Requirement: The soil under a tip is damped by what it radiates
The damper of the soil under a leg's tip SHALL be the radiated dashpot of a rigid disc on an elastic half-space, c_s = 3.4·√(G·ρ)/(π·(1 − ν)) per area with G from the tip law's own modulus at the reference depth and ρ the set's bulk density, in a field of its own that the loader checks against its formula; the half-skids' damping column SHALL stay as it is (PHY-01).

#### Scenario: The file's values are the formula's
- **WHEN** `surfaces.json` is loaded
- **THEN** each soil set's `tip_damping_ns_per_m3` is within 1 % of its formula (dry meadow sod 6.4e4, dry crust 1.0e5, the dry dirt track 1.2e5 N·s/m³), and a value off it is refused

#### Scenario: A touchdown's energy goes into the soil's own resistance
- **WHEN** the drone lands level at 1.0 m/s with the throttle cut on dry meadow sod
- **THEN** the soil's damper takes under 10 % of the touchdown's energy, the carried value's share is printed beside it, and the tips' deepest sink is within 10 % of the hand calculation's

### Requirement: The soil's rows name their sources
Each number the tips read from `surfaces.json` and `ContactSpec` (the tip resistance and its line, the shaft's friction ratio, rain's factors, the tip's friction) SHALL be labelled published or derived with its source's table or figure, or assumed with one sentence on why no data exists and one on what the number does. No row SHALL be set to meet a liftoff rate or a landing.

#### Scenario: A row is traced
- **WHEN** a tip row of a Village surface (the dirt track, meadow sod, weeds, tilled soil, dry crust) is read
- **THEN** its note names the source's table or figure and the value lies inside what that source gives, or the note says why none exists and what the row does to a tip's sink and hold

### Requirement: A liftoff can leave one leg behind
At a liftoff a leg SHALL be held by what holds its tip (the shaft's grip, wet adhesion and suction) and by nothing drawn on the pose, so that one corner can stay down after the other three and tip the horizon, more often on soft and wet ground (PHY-03, V§2.1).

#### Scenario: More often on soft and wet ground
- **WHEN** `flightbench --ground 20` flies its liftoffs (nine spots, Sunny, Rain and the Severe thunderstorm, seeds 1–20, a vertical and a glide touch) on the pilot's drone
- **THEN** a corner held alone (20 ms after the other three, the body turned 0.5° toward it) is seen at least once and on at most a third of the liftoffs from firm dry ground, more often on soft dry ground by the 95 % margin, on more than half from soft ground in Rain, and at least as often in the Severe thunderstorm

#### Scenario: The known-wrongs fail it
- **WHEN** the same liftoffs are flown with the legs alike, on rigid ground, with no grip (r_s 0), and with the dry rows in rain
- **THEN** with the legs alike no corner holds alone after a vertical touch; on rigid ground none is held in rain; with no grip none is held on dry ground; with the dry rows rain holds no more than dry

#### Scenario: A liftoff from mud in the suite
- **WHEN** 20 seeds lift off saturated meadow sod in the Severe thunderstorm
- **THEN** a corner is held alone in at least 10 of them, in none with the legs alike after a vertical touch, and in none on rigid ground

### Requirement: Held sticks bounce, a cut stays
A landing's rebound SHALL be the energy the legs and the soil give back and the thrust that is left, with nothing scripted (PHY-02, V§2.6).

#### Scenario: Hold or cut on each ground
- **WHEN** the drone descends steadily at 0.5 m/s onto asphalt, the dirt track, dry crust and dry meadow sod, once with the sticks frozen through the touch and once with the throttle cut at the touch
- **THEN** with the sticks frozen it is clear of the ground again within 1 s for at least 0.3 s and at least 20 mm up; with the throttle cut it stays, on dry sod with a rebound of at most 3 mm and at most 2 contacts lost

#### Scenario: The ground decides the bounce
- **WHEN** the cut landings are compared
- **THEN** the rebound is highest on asphalt, lower on dry crust, lowest on dry sod, and each is within 5 % of the 1/16 ms reference

#### Scenario: The known-wrongs fail it
- **WHEN** the same landings are flown with legs that return nothing (the leg's damper at its critical value) and on rigid ground
- **THEN** with such legs the frozen sticks do not leave the ground within 1 s, and on rigid ground the cut landing on "sod" rebounds as on asphalt

### Requirement: A slope tips the drone only where its weight does
On a slope the drone SHALL stand, slide or go over where the statics of its weight, its stance and its tips' holds put it, and the contacts' moment SHALL never exceed their forces times the drone's own reach (PHY-04).

#### Scenario: It stands where the statics say
- **WHEN** the pilot's drone (1 kg) rests disarmed on dry meadow sod at 10° and 20° across, along and on the diagonal, on wet meadow sod at 26° across, and on dry sod at 36° across
- **THEN** it stands on the first seven within 2° of the slope, moved under 10 mm, with no leg event; and at 36° it goes over (the rigid tip-over is 33.6°)

#### Scenario: A cut landing on a slope ends on its legs
- **WHEN** it lands at 0.5 m/s with the throttle cut on dry meadow sod at 10° and 20°, across and along
- **THEN** it ends on its legs within 2° of the slope with no leg event, and in every step the contacts' moment about the centre of mass is at most the sum of their forces times 0.5 m

#### Scenario: The known-wrongs fail it
- **WHEN** the 26° row is flown on rigid ground, and the landings with the anchors' reach off
- **THEN** rigid ground slides (tan 26° over its μs 0.44), and without the reach a step breaks the moment's bound

### Requirement: Tips in the soil hold a push across
With its tips in the soil the drone SHALL not slide under a push its soil can hold, and SHALL go over in a side wind only past the statics' balance (PHY-03).

#### Scenario: No sled in the storm
- **WHEN** the drone (2 kg) holds 0.85 of its weight in thrust on saturated meadow sod after a 0.5 m/s touchdown, in a steady 8 m/s side wind for 3 s
- **THEN** it moves less than 0.05 m, and on Coulomb friction alone it moves 0.05 m or more

#### Scenario: A side wind tips it where the balance says
- **WHEN** it holds 0.92 of its weight on dry meadow sod in a steady side wind of 5 m/s and of 14 m/s
- **THEN** it stands at 5 m/s and goes over or leaves the ground at 14 m/s, and the wind at which it first goes over pushes within 20 % of the hand balance of that run's loads

### Requirement: No force appears between two steps without a cause
On a prescribed, smooth path the contact's force and moment SHALL change in a step by no more than its springs and dampers allow for that path's rates, apart from a stick that slips and a first touch, each bounded (PHB-05).

#### Scenario: A slide with a rock is smooth
- **WHEN** the contact model of the pilot's drone is driven 1 s along a rigid floor and along dry meadow sod at (1, 0, 2) m/s, yawed 0.3 rad, rocking ±0.02 rad at 2 Hz, its lowest tip at the static sink
- **THEN** in every step each corner's force changes by at most 1.1 × (k·|δ̇| + c·|δ̈|)·dt and its moment by that times its lever, but for slips of at most (μs − μk)·Fn and first touches of at most c·v

#### Scenario: Model 100's carry fails it
- **WHEN** the same path is driven with `SupportByDepth` off across a capsule's touch
- **THEN** a step's force changes by more than the bound (51 N at a hair's touch)

#### Scenario: The probe's old number is its own kinematics
- **WHEN** k·θ̇·dt·(2z_e² + (z_e + z_j)·z_j) is evaluated for the skids' fixture (52.3 kN/m, z_e 0.22 m, z_j 0.1025 m, θ̇ 0.2513 rad/s)
- **THEN** it gives 1.707 N·m within 0.005

### Requirement: A drifting landing parts legs where the numbers say
A leg SHALL part in a landing only when its socket's or its tube's own strength is passed, by the loads the held foot puts on it (PHY-26, D-120).

#### Scenario: The share of lost legs rises with the drift
- **WHEN** 40 seeds drop at 1.0 m/s onto asphalt and onto dry meadow sod with 0.3, 0.6, 0.9, 1.2, 1.5 and 1.8 m/s sideways
- **THEN** no leg parts at 0.3 m/s, at least 36 of 40 flights lose a leg at 1.8 m/s, the speed at which half the flights lose one lies in 0.6–1.7 m/s, and every lost leg logs its socket's fracture or its tube's set first

#### Scenario: Frictionless feet lose none
- **WHEN** the 1.8 m/s row is flown with the ground's friction at 0
- **THEN** no leg parts

### Requirement: Every proof flies the pilot's drone
Every test and bench row that proves a requirement of this capability SHALL fly `drone.json` (its four tips with the legs on, the stand's posts with the legs off). `drone_skids.json` SHALL fly only the tests of the skids' own machinery, or stand as a named known-wrong. A pilot's flight SHALL fly no known-wrong switch.

#### Scenario: A pilot's flight flies no known-wrong
- **WHEN** the app builds a flight with the legs on and with the legs off, in Sunny, Rain and the Severe thunderstorm
- **THEN** every boolean and law-choosing value inside its contact spec, wind setup and rain setup equals what the builders give unasked, and its contact spec stands on four leg tips with no skid shape

#### Scenario: The fixture is declared
- **WHEN** the suite's files that fly `drone_skids.json` are listed
- **THEN** each is named as the skids' own machinery, as a named known-wrong, as re-flown on `drone.json` by a named test of this change, or as owed by its own area

### Requirement: The goldens move only by what changed
Every golden re-recorded for this change SHALL be audited case by case against its model-112 pin (TST-02, LOG-02).

#### Scenario: The audit by values
- **WHEN** each golden is flown with `friction_kinetic` 0, the jaws' friction 0.30 in 0.20–0.40, the tangential ratio 0.5 and model 112's `surfaces.json`
- **THEN** it is its model-112 pin bit for bit; and with the new values each case that moves prints its first differing step, the field and the cause, and no case moves where no socket and no soil bears
