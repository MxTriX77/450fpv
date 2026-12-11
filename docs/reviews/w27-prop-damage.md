# w27 prop damage: grinding, a broken blade, strikes (model 116)

The pilot's words after flying model 113 at 1.7 kg (ledger P47, P48):

- P47: "when you grind props they get damanged, as well as motors overheat because it requires more power for rotating against what the props are grinding at, and eventually pretty soon the get our of order, or one buy one - semi random semi calculated realistically as always. or they break"
- P48: "also i think a prop blade break doesn't affect the flight realistically. or i am wrong - test. in general props breaking feels too forgiving at the moment."

Base `7918a16e` (model 116), branch `unity/physics/physics-integration-2--w27-prop-damage`. Every flight is headless, at the pilot's setup:

- drone.json at 1.7 kg, legs on (stiffness drawn)
- the session's airframe effects
- the pilot's rates (roll and pitch 5 / 22 / 45, yaw 8 / 24 / 20) and their 12 / 12 throttle curve (sticks 0.2 / 0.4 / 0.6 are 19 / 37 / 56 % of the range)

The pilot also flew Severe wind and a SevereThunderstorm. Wind is left out of every flight here so each effect is read alone. Rain is flown on three grind cells (below); it changes the numbers, not the verdicts. Labels: **measured** (these runs), **derived** (hand physics from published or drone.json numbers), **published**, **assumed**.

The benches that print every table below:

- `flightbench --grind [seeds]` and `--grind-one <surface> <stick> <seed> [seconds] [rain]` (GrindScenarios)
- `--blade-break [seeds] [--seconds s]` (BreakScenarios.Fly)
- `--strike-rates [seeds]` and `--strike-one <target> <speed> <seed>` (BreakScenarios.Strike)

The reference analyst's `docs/reference-notes/heavy-quad-propulsion.md` landed on the base during this work and is merged in. Its §7–§8 agree with the numbers here. A whole blade pulls 326 N at 9,500 rpm and the rotor keeps 59 % of its thrust, against 297 N at 9,100 rpm and 0.59–0.61 here. Where it differs, the text says so (E1).

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| G1 | A prop resting in soil | **missing law** | The disc settles 106 mm into dry crust, sod or weeds, because a resting blade bears nothing in soil. The first pass needs 92–124 J against the rotor's 1.3–2.4 J, so it jams at 0.03 s. |
| G2 | The groove a grinding blade cuts | **missing law** | Every pass would re-carve the full depth, because the groove is not stored. A jammed rotor in soil stays at 0 rpm to the end, at sticks 0.2 and 0.4, on every soil and seed. |
| G3 | Dirt packing the motor's gap | **too strong** (follows G1–G2) | The one 106 mm pass flings enough to pack the gap (1.16 g) at once (0.03–0.06 s). With the jam, that holds the motor for good. |
| E1 | ESC current on a stalled motor | **missing law** (researched, not flown) | Measured 70–132 A at 0 rpm (94.7 A mean over the held rotors at stick 0.4 on dry crust seed 1). BLHeli_S tries the start at its 25/255 floor (about 22 A) and stops the motor after the 4th failed start. |
| H1 | The motor's heat (I²R, two nodes, insulation) | **correct as is** | At 70–130 A a coil shorts at 3.4–12 s and the motor fails at 7.8–20 s (stick 0.4 on soil), as hand physics gives. The current feeding it is E1's. |
| A1 | Grinding on asphalt | **correct as is** | The blades wear 13–24 mm in 30 s at stick 0.2. At 0.4 one rotor is ground to nothing on 1 seed, and a motor fails on 2 of 3 seeds (7.0 s, 9.9 s). At 0.6 the drone flips onto its back on 2 of 3. |
| B1 | A root break's thrust, torque and pull | **correct as is** | Thrust 0.59–0.61, torque 0.46–0.48. 6.42 g lost at 51 mm, pulling 246–323 N at the cut, up to 436–685 N as the controller spins the rotor up. Hand physics gives 297 N at 9,100 rpm. |
| B2 | Holding attitude, height and yaw after a break | **correct as is** | All 72 flights held (3 seeds, 4 rotors, 3 cuts, hover and 15 m/s cruise): upset ≤ 2.7°, drop ≤ 0.34 m, yaw ≤ 143 °/s at the cut. The 24 flights of 60 s held too. The cut rotor's command was 0.55–0.67, never at full. |
| B3 | The vibration a break makes | **correct as is** (in the sim) | Camera 50–200 Hz band 0.5 → 122–126 m/s² RMS (root), 56–58 (half span), 2 (tip chip). Gyro peak ≤ 220 °/s. P and D terms 15 → 72–94 and 9 → 53–72. Arm twist 13–18° at the cut, ±5–7° after. Arm load ≤ 0.54. |
| B4 | The bearings under a break's pull | **missing coupling** | The upper bearing sees about 700 N (up to 1.6 kN) against C0r 276 N. 0 motor events in 60 s, because MotorShaft reads strikes and contacts, not the rotor's own unbalance. |
| B5 | Fatigue under the 1/rev pull (arm, bearings) | **missing law, negligible within a flight** | 9,000–12,000 load cycles a minute and no fatigue law anywhere, but the arm's steady stress needs hours to fatigue it and the bearings' L10 at hover's pull is 88 min (derived below). |
| S1 | A face nearly edge-on to the disc (a wall met by a level drone) | **too weak** (a limit missing from the bend branch) | The blade "bends over" a face it would have to flap 98 mm to 1.8 m to clear. Only 1.4–2.9 mm (one station) breaks off a pass: at 10 m/s into masonry the leading tips keep 119.9–125.6 mm. |
| S2 | How often a strike breaks a blade | **correct as is** | A blade broke on 45 of 45 wall, pole and branch strikes at 3–10 m/s, and on 10 of 10 ground strikes at 6–10 m/s. |
| S3 | Flying on after a 10 m/s masonry wall | **suspect**, outside the props | The frame bounces off at restitution about 0.6 (9.4 m/s in, 5.6 m/s out), the arms hold, and the drone flew on in 2 of 5. Owned by the frame and arm laws, not reviewed here. |

On P48 in short: the thrust, the torque and the controller's answer to a broken blade are right. A drone with drone.json's headroom (14.17 kgf at full) holds a root break while the throttle stays up, and the real pilot would too. Chopping the throttle after the break sweeps the rotor's 1/rev through the arm's twist mode, which breaks the arm in every such flight already (B2).

What is too forgiving:

- **S1:** a wall or slab met by a near-level disc chips the blades instead of cutting them back.
- **G1–G2:** a prop in soil stalls whole instead of grinding and wearing: at sticks 0.2 and 0.4 on soil, one blade in all the runs loses length (a break, dry crust 0.4 seed 3); every other stays at 127 mm.
- **E1:** the stall the soil causes kills the motor through a current the ESC would not allow. The real ESC would give up on a held motor instead. The motor kills that P47 describes come from a prop that still turns against what it grinds (G).

B4 and B5 are real gaps, but small ones within a flight.

## (a) Grinding

The pose: the drone is rolled 90° onto its left side, set down by its lowest shape (a disc by its rim), and left to settle 2 s disarmed. It is then armed 0.5 s at zero throttle and the stick is held 30 s. 3 seeds a cell. (log: `--grind 3`)

On soil it rests on the left legs' tips and the left motors, both left discs in the ground, at 79–81°. On dry crust seed 3 it settles past that onto its back (on the right motors and the payload, 151°) before it is armed. On asphalt the resting blades bear (asphalt is a rigid face), so it rolls back onto the coil and a left blade, at 43–51°.

Mean currents are over the 30 s, failed time included. Where a rotor is listed as held, the 10 ms tables show it at 0 rpm.

| Ground, stick | What grinds | Blades | Motor | Failures |
|---|---|---|---|---|
| dry crust 0.2 | rl, fl jam at 0.04–0.06 s, packed and bound at once (2 seeds; nothing grinds on seed 3, on its back) | whole | 46–52 A mean at 0 rpm, windings 120–175 °C | none in 30 s |
| dry crust 0.4 | rl, fl jam and pack at 0.03 s; the free right rotors roll the drone onto its back (tilt 150–160°). On seed 3, on its back from the start, rr and fr are held by their resting load and never turn | whole | 70–118 A while held (seed 3's table), 24–50 A mean | 2 motors on each of 3 seeds: short 3.4–10.9 s, fail 7.8–19.9 s |
| dry crust 0.6 | the left blades break at the root on 2 of 3 seeds (14–20 mm stubs); the drone ends on its back on all 3; the other rotors reach the ground | stubs on 0–3 rotors | 11–63 A mean | 2–3 motors on each of 3 seeds: 2.8–25.3 s |
| sod / weeds 0.2 | as dry crust 0.2, on all 3 seeds | whole | 35–48 A mean at 0 rpm, windings 64–133 °C | none |
| sod / weeds 0.4 | as dry crust 0.4: jam and pack at 0.03 s, the drone on its back (tilt 155–156°; by 0.7 s in sod seed 1's table), the left rotors held at 0 rpm (72–132 A there) | whole | 26–49 A mean | 2 motors on each of 3 seeds a ground: short 4.0–11.9 s, fail 8.5–19.6 s |
| sod / weeds 0.6 | root breaks on the left rotors on most seeds (14–20 mm stubs), the drone flips, the right rotors then grind | stubs on 2–4 rotors | 25–62 A mean | 2–4 motors on each of 3 seeds: 12.8–28.0 s |
| asphalt 0.2 | 721–1,874 passes a grinding rotor, nearly every one a jam the motor drives through (0.2–0.6 J a pass) | 13–24 mm worn off, 0–2 breaks | 18–47 A mean, windings 28–119 °C | none |
| asphalt 0.4 | the same, harder; on seed 1 one rotor is ground to nothing (3,648 passes, 3.9 kJ) | 103–127 mm on the others | 16–49 A mean | 1 motor on 2 of 3 seeds: 7.0 s, 9.9 s |
| asphalt 0.6 | the drone flips onto its back on 2 of 3 seeds; then every rotor strikes | stubs (0–17 mm) on 2–3 rotors of the flipped seeds | 6–24 A mean | 1 motor on 2 of 3 seeds: 1.5 s, 6.9 s |

A note on the counts: a jammed blade logs a strike every step it presses the soil, so the jammed rotors on sod and weeds at 0.4 show 8,000–14,500 "strikes" in 30 s at 0 rpm. The turns are read from the rotor's speed, not from those counts.

In the pilot's storm (`--grind-one <surface> <stick> 1 30 SevereThunderstorm`, one seed a cell):

- dry crust, stick 0.4: rl and fl held at 0 rpm from the start at 80–116 A; they fail at 11.6 s and 14.5 s
- meadow sod, stick 0.2: rl and fl held at 0 rpm from the start at 41–54 A; windings 145 °C at 30 s and still rising
- asphalt, stick 0.2: 135 passes in 30 s on the grinding rotor (1,730 dry), 25 A mean, windings 40 °C

### G1 and G2: soil (missing laws)

ContactModel's `YieldsToBlade` gives a blade at rest in soil no contact: "at rest a blade in soil bears nothing (open)" (p7f-damage 1.3b, w3-farmland-ground 2.7). PropStrikes then carves each pass over the circular segment past r_m, with nothing stored. Together they give a disc 106 mm deep at rest (measured: hub 21 mm over the floor, R 127 mm).

Hand physics:

- Its segment is 0.020 m². The blade's frontal height is about 12 mm (c·|sin α| + t·|cos α|), so it sweeps 2.4·10⁻⁴ m³ a pass.
- At dry crust's bearing pressure c·N_c = 20 kPa × 5.14 = 103 kPa (Prandtl, published; surfaces.json's cohesion) that is 25 J. The fling of 0.35 kg at about 11 m/s adds 42 J.
- So about 67 J against ½Jω² of 1.3–2.4 J and the motor's stall work of about 1 J over the 1.1 rad arc. The jam is right for that depth (measured 92–124 J). **The depth is the error.**

What a real blade does:

- A blade resting on soil carries its share of the side-lying drone (at most a third of its weight, assumed) at q = c·N_c: 103 kPa on dry crust, 31 kPa on sod and weeds (cohesion 6 kPa).
- 13 N on a 2–6 mm edge needs about 1.3 cm² on the crust and 4 cm² on sod, so it sinks a few centimetres at most (derived).
- At 20 mm the segment is 1.8·10⁻³ m² and a pass needs about 2.3 J of cut plus 3.9 J of fling. That is still a jam at the first pass, but one the motor's drive crawls through (PropStrikes' Pending law already does this).
- Then the groove is open and the rotor spins in it, cutting fresh soil only where the drone moves or sinks. That is the grinding P47 describes: the prop turns against the soil, wears on its sand by Archard, and the motor works hard while it turns.

**Design G (to spec):**

1. **A resting blade bears on soil as a plastic face.** It takes a contact like a rigid face's, its normal force held to q·A (q = c·N_c from surfaces.json at the flight's moisture; A the blade's bearing area at its depth), and sinks while the load passes q·A.
   - Sources: Prandtl's N_c = 2 + π, published; surfaces.json's cohesion and bulk density.
   - Files: `Contact/ContactModel.cs` (`YieldsToBlade`, `HoldBlades`, the blade's pair), `Contact/ContactSpec.cs` (switch and known-wrong).
2. **The groove's memory.** Per rotor, the soil a pass removed, kept in the world frame:
   - the groove's plane (the disc's), its centre, its depth along the radial line and its width (the blade's frontal height)
   - a pass meets only soil outside it
   - the groove is forgotten when the disc leaves it by more than its width (the drone moved) or tilts out of its plane by more than the width over R
   - Files: `Contact/PropStrikes.cs` (Pass's carve volume, Pending), the record's state (a new log format).
3. **Named seeded draws** ("semi random semi calculated"): the soil's local cohesion per groove, `soil.cohesion`, a bounded ±30 % about surfaces.json's value (assumed bound; field cohesion scatters by tens of percent, published in general terms), beside the existing `soil.stones` and `prop.blade_strength`.
4. **Expected after:**
   - On dry crust at stick 0.4: the first pass is 2–6 J at the jam, then a crawl of under 0.1 s.
   - Then the rotor runs in the groove at a speed set by the soil it still meets, estimated at 30–60 % of its free speed (an estimate, for the tests to pin), the drone pushed along by the blades' reaction.
   - The leading edge wears by the soil's sand (k·s/H_b, already in PropStrikes): 0.2–0.4 sand share at H_sand 11 GPa against PA66-GF30's 165 MPa (published).
   - The current comes from a turning, loaded motor, so the heat follows the grind's torque, as P47 says. At 2,000 rpm and stick 0.4 the low-rpm limit allows about 40 % duty (it rises with the speed to full at about 5,000 rpm), above the 37 % asked, and the back-EMF is 2.2 V of the 9.3 V applied: (9.3 − 2.2) V / 0.11 Ω ≈ 64 A, about 190 W in the winding (derived). That is about two-thirds of today's stall current, so a motor that keeps grinding still fails, later than the 8–20 s a stall takes today (derived, not flown).
   - The gap fills from each pass's fling share, over seconds rather than in one pass.
   - Known-wrong: model 116's open blade (`APropInTheGroundGrindsBeforeItStalls` red: 0.5 turns in 2 s, packed at 0.03 s).

### E1: the ESC on a stalled motor (missing law, researched)

Every stalled rotor above draws its full stall current, d·V/R less the pack's sag: 70–132 A at stick 0.4, as the controller's command on it climbs to 0.5–0.78 against the roll (measured; 94.7 A mean over 392 samples of 10 ms on dry crust seed 1, the test below).

BLHeli_S 16.7 never holds a stalled motor at full duty, though it senses no current (the BLHeli_S source, `SiLabs/BLHeli_S.asm`, published; read for this review):

- **Running slowly.** `set_pwm_limit_low_rpm` holds the duty to Low_Rpm_Pwr_Slope × (255 div Comm_Period4x_H), never below Pwm_Limit_Beg = 25/255 (researched in p7f-damage 1.5, `FlightCore.BlheliSLowRpmFloor`). Full power comes back only above about 5,000 rpm on these 7-pole-pair motors.
- **Stalled.** With no zero crossings, `comp_check_timeout` times out, and `evaluate_comparator_integrity` exits run mode to `run_to_wait_for_power_on_fail`, which increments `Stall_Cnt`.
- **Restarting.** Below 4 stalls it restarts from `wait_for_power_on`. The start runs at the startup limit, with the throttle raised by `Stall_Cnt` × 32 of 2,048 (1.6 % a failed start, `t1_int_startup_boost_stall`).
- **Giving up.** At the 4th stall it jumps to `init_no_signal`: the motor stays stopped until the ESC arms again. That needs a zero throttle, so with Betaflight's armed idle it means until the drone is disarmed (assumed from the arming path; to confirm in the source).

drone.json leaves all of this out: the protection "acts only in the spin-up from idle". That assumption is wrong for a rotor held in the ground. The reference analyst's note (heavy-quad-propulsion.md §7) has the same firmware facts without the low-rpm limit or the stop. Its "nothing on the ESC limits the current" holds for a rotor that still turns above the low-rpm range, which is G's grind.

Hand physics:

- At 0 rpm the floor gives 0.098 × 25 V / 0.11 Ω ≈ 22 A while a start is tried.
- That is 22² × 0.046 Ω ≈ 22 W in the winding, against about 410 W at 94.7 A.
- Through the winding's 3.2 W/K to the stator, 22 W holds the winding about 7 K over the stator. After the 4th failed start there is no current at all. No stall then fails a motor.

**Design E:**

- Fly the firmware in `Flight/Propulsion.cs`, all of it taken from the source:
  - the low-rpm duty limit min(d, max(25/255, 9·(255 div Comm_Period4x_H(ω))/255)), with Comm_Period4x_H from ω and the 7 pole pairs (FlightCore's existing derivation)
  - the zero-cross timeout that ends run mode
  - the restarts with the stall boost
  - the stop after the 4th stall, until the drone disarms
- MotorBound's C already logs the drive the limit would allow; a new event logs each failed start and the stop.
- Nothing is drawn: firmware is exact. The timeout and the start's length are read from the source, not assumed.
- Expected after:
  - a held rotor draws about 22 A during each start attempt, then nothing once its ESC gives up
  - the motors in soil fail by G's turning grind, not by a stall
  - the BLS 60A's 80 A for 10 s is no longer passed by a stall (an ESC thermal model stays a suggestion for the turning grind past 60 A)
- Known-wrong: model 116's unprotected stall (`AStalledMotorDrawsTheLowRpmLimit` red: 94.7 A).
- E and G land together. E alone would turn soil grinding into a dead motor that never heats, which P47 contradicts. G gives the turning, loaded rotor that heats the motor, at the current §7 of the analyst's note also derives (+47 A for 0.5 N·m).

### H1: the heat (correct as is)

At 90 A, I²R in the 0.046 Ω winding is 373 W into 12 g of copper (C_W 4.6 J/K, drone.json derived). With 3.2 W/K to the stator, the winding runs about 116 K over the stator with a 1.4 s time constant. It reaches its 220 °C rating once the stator passes about 100 °C, and breakdown at 300 °C some seconds later.

Measured at stick 0.4 on soil: short at 3.4–11.9 s, fail at 7.8–19.9 s. Two motors fail on each seed, at different times, because of different loads ("one by one"); at 0.6, two to four. The law is right. Its input (E1) and its loading (G1–G2) are what change.

### A1: asphalt (correct as is)

Asphalt is a hard face (6 GPa against the blade's 165 MPa, Rabinowicz, published). The blades slide and wear by Archard and chip by bend or crush.

Measured at stick 0.2:

- 721–1,874 passes in 30 s on a grinding rotor, 13–24 mm lost a blade, 0–2 breaks
- 18–47 A mean, windings 28–119 °C

At 0.4 one rotor is ground to nothing on seed 1 (3,648 passes, 3.9 kJ) and its motor survives at 61 °C. On the other two seeds a motor fails (7.0 s, 9.9 s): its rotor jams between passes and it then draws the stall current of E1 (seed 2's rl: 194 jams, 16.3 A mean over 30 s, so about 70 A until it fails at 7 s). This is the grind P47 describes, and the model does it. One wrinkle: nearly every pass is a jam the motor then drives through (0.2–0.6 J a pass on average, against the rotor's slowed energy). That is physical at the speeds a loaded rotor reaches here, and with E the jams between passes would draw the floor's 22 A.

## (b) A blade broken in flight

Blade 0 of each rotor is cut at the root (r/R = Stations[0]), at half span, or to a tip chip (0.95 R, 6.35 mm). This is done after a 3 s hover or a 12 s run-up to 15 m/s, then SimPilot flies on. 3 seeds × 4 rotors × 3 cuts × 2 flights = 72 flights. (log: `--blade-break 3`, and `--seconds 60` for the long runs)

| Cut | Thrust, torque shares | Mass off, centre | Pull at the cut (peak) | Upset, drop, yaw | Camera band (before → after) | Arm load, twist | Command | Held |
|---|---|---|---|---|---|---|---|---|
| root | 0.59–0.61, 0.46–0.48 | 6.42 g, 51 mm | 246–323 N (436–685 N) | ≤ 2.7°, ≤ 0.34 m, ≤ 143 °/s | 0.5 → 122–126 m/s² | 0.39–0.54, 13–18° at the cut | 0.55–0.67, 0 % full | 24 of 24, and 8 of 8 for 60 s (windings 35–42 °C) |
| half span | 0.69–0.70, 0.57–0.58 | 1.86 g, 85 mm | 119–156 N (181–252 N) | ≤ 1.9°, ≤ 0.24 m, ≤ 66 °/s | 0.5 → 56–58 m/s² | 0.18–0.25, 6–8° | 0.52–0.63 | 24 of 24 |
| tip chip | 0.96–0.97, 0.94–0.96 | 0.05 g, 124 mm | 5–7 N | ≤ 0.5°, ≤ 0.04 m, ≤ 3 °/s | 0.5 → 2.0–2.1 m/s² | ≤ 0.008, 0.2–0.3° | 0.46–0.55 | 24 of 24 |

Rotor rr's root break in the hover, every 50 ms (`--blade-break`):

- The rotor spins from 9,119 rpm before the cut to 12,300 rpm in 0.6 s, as the controller's command on it climbs from 0.46 to 0.68.
- Tilt peaks at 2.3° at 0.1 s and settles under 1°.
- Height is lost by 0.25 m.
- The I term walks from −7 to −31.

### B1 and B2 (correct as is)

The pull:

- 6.42 g × 0.051 m × (953 rad/s)² = 297 N (derived), against 287–323 N measured in the hover. At 12,100 rpm it is 538 N, against 528 N at 12,120 rpm in rr's table.
- The centre at 0.40 R suits a blade that tapers to its tip.

The shares:

- One blade of two keeps 0.60 of the thrust. With half the solidity the remaining blade sees less induced inflow, so it works harder per blade (BEMT, DamagedRotor). Published blade-count studies put T ∝ B^0.6–0.7, which is 0.62–0.66 at the same speed.

Holding:

- For the moments to balance, the cut rotor must still make its share of the weight. At 0.60 of its thrust coefficient it needs (1/0.60)^½ = 1.29 times its hover speed: about 11,900 rpm from 9,048–9,384, against 11,782–12,287 measured in the hover.
- drone.json's motors give 3.54 kgf each at full on a full pack (published benches 3.5–4.2), so the command needed, 0.55–0.67, is well inside the range.
- A real drone with this headroom holds a root break too. Its pilot sees the shake, not a fall.

The chop is a case the bench above does not fly, and the damage harness does (`flightbench --damage`, the losses' chop cells: 0, 1 and 2 kg, 4 seeds each, on the harness's own controller). There the throttle is held at 0.15 for 0.5 s after a lost blade. The rotor's 1/rev then crosses the arm's 88 Hz twist mode (5,280 rpm), and on 12 of 12 flights:

- the arm breaks at its clamp 51–198 ms after the chop
- the drone passes 45° at 0.93–1.40 s
- it loses 10.5–12.5 m

So a broken blade is flyable only while the throttle stays up. That is the physics of a resonance, not leniency, and P48's "too forgiving" is answered below by S1, G and E.

Not flown here: manoeuvres after a chip. The published account the analyst's note cites ([S18], IEEE T-RO 2025) crashed a 1.5 kg quad several times in manoeuvres with one blade 15 mm short, while it hovered. The chips here are flown only in hover and cruise (suggestion below).

### B3: the vibration (correct in the sim)

- The 1/rev shakes the camera at 12 g RMS in the 50–200 Hz band (root).
- The gyro sees ≤ 220 °/s, far under its 2,000 °/s range.
- The PID's P and D terms rise 5–8 times. The rate loop's RPM filter (FilterBank) notches each motor's rotation frequency, which is the broken prop's 1/rev, so the controller is not overwhelmed.
- Whether the goggles' feed shows the camera's band is the feed's question (see the suggestions). If it does not, the pilot cannot see the 12 g.

### B4: the bearings (missing coupling)

MotorShaft's design 9 loads the bearings from "a blade pass's face impulse" and "each step's contact forces on the rotor". The rotor's own unbalance pull ω²·U, which DamagedRotor computes and the body feels, never reaches them.

By design 9's own statics, with the hub at l = 32 − 16 = 16 mm over the upper bearing and s = 12 mm between the bearings (drone.json internals):

- the upper bearing carries F·(1 + l/s) = 2.33·F: 700 N at hover's 300 N, 1.6 kN at 685 N
- the lower carries 1.33·F: 400–910 N
- both are past the 685ZZ's C0r of 276 N (published)

**Design B:**

- Add the unbalance pull at the hub (and the bell's at its height) to MotorShaft's bearing loads each step, through the existing brinell law δ = 1e-4·D_w·(R/C0r)².
- For loads under C0r, add Lundberg–Palmgren fatigue: L10 = (C_r/P)³·10⁶ revolutions (ISO 281, published), its scatter a Weibull of slope 1.5 for ball bearings (published), drawn per bearing as a named stream `motor.bearing_life`.
- Files: `Contact/MotorShaft.cs`, `Flight/DamagedRotor.cs` (the pull's read), `Flight/FlightRandom` (the stream).
- Expected after:
  - a root break dents the upper bearing by 1.0–5.3 µm and the lower by 0.3–1.7 µm in the first turns (D_w 1.588 mm, the damage bench's 2·C0r check)
  - their drag by the existing dent law is 1.5·10⁻⁴ to 8·10⁻⁴ N·m, negligible against Kt·I of about 0.3 N·m
  - L10 (C_r 714 N) is 88 min at 700 N and 7 min at 1.6 kN, so a flight still holds
- Known-wrong: model 116 (`ARootBreakLoadsTheBearings` red: 299 N pulled, 0 motor events).

### B5: fatigue (missing law, effect over minutes)

Arm:

- The arm twists ±5–7° at the 1/rev after a root break (13–18° at the cut).
- ArmFlex's 88 Hz twist mode, with the motor's assumed 7·10⁻⁵ kg·m² about the arm, gives k_θ ≈ 21 N·m/rad: a cyclic 2.5 N·m, about 21 MPa of shear in an assumed 14 × 6 mm carbon arm (52 MPa at the cut).
- Carbon-epoxy's in-plane shear strength is 70–90 MPa (published, typical). At 21 MPa, a quarter of it, its fatigue life runs to 10⁶–10⁷ cycles or more: 1.5–15 hours at 11,000 cycles a minute. The 52 MPa at the cut lasts only a few cycles.

Bearings: see B4.

**Design F: none for now.** Negligible within a flight by these numbers. If the frame's real arm section in drone.json gives a steady stress past about half the shear strength, Miner's rule with a Basquin S–N curve for carbon-epoxy (published slope about 10 % of strength a decade), its scatter drawn as `arm.fatigue`, would go into `Contact/ArmFlex.cs`.

## (c) Strikes a pilot expects to break a blade

SimPilot flies level at 1.5 m into the target at 3, 6 or 10 m/s, holds that velocity until 0.2 s after the first touch, then backs off and climbs, and flies 3 s more. The ground is approached down a 20° slope. 5 seeds a cell. (log: `--strike-rates 5`)

| Target | 3 m/s | 6 m/s | 10 m/s |
|---|---|---|---|
| masonry wall | broke 5/5, flew on 0/5, 35 g lost | broke 5/5, flew 1/5, 24 g | broke 5/5, flew 2/5, 21 g, a prop lost 1/5 |
| steel pole 80 mm (on fl's hub line) | broke 5/5, flew 2/5, 18 g | broke 5/5, flew 0/5, 41 g, a prop lost 2/5 | broke 5/5, flew 0/5, 31 g, a prop lost 3/5 |
| timber branch 30 mm (60 mm off fl's hub) | broke 5/5, flew 1/5, 22 g | broke 5/5, flew 2/5, 26 g | broke 5/5, flew 2/5, 24 g, a prop lost 1/5 |
| dry crust, 20° descent | the legs land first: 0/5, flew 5/5 | broke 5/5, flew 0/5, 42 g | broke 5/5, flew 0/5, 40 g |

### S2: the rate (correct as is)

Every strike a pilot would expect to break a blade broke one. 18–42 g of the props' 52.5 g is lost on average, the most where the drone stays against the target for many passes (6 m/s into a pole or the ground).

### S1: the edge-on face (too weak)

At 10 m/s into the wall, the passes (`--strike-one wall 10 1`) meet the face at r_m:

- 119.6, 110.3, 91.4, 72.9, 54.8, 46.2, 28.8 and 12.7 mm on the first 8 of its 9 edge-on passes, at sin β 0.063–0.075 (a near-level disc, a vertical face)
- every pass takes PropStrikes' bend branch: F_bend = k_f·p·cot β, 134–2,450 N, under the crush σ_c·A(r_m) of 935–8,441 N
- it breaks only the outermost station by the slap's capped peak (842–1,096 N), so the tips end at 125.6 → 122.7 → 119.9 mm while the face stands 12.7 mm from the hub

To clear the face by flapping, the tip must deflect p/sin β out of the disc. On the first pass that is 7.4 mm / 0.075 = 98 mm, and on the eighth 112.9 mm / 0.063 = 1.8 m, against a 127 mm blade.

The branch's law is linear small-deflection with no limit. It also never checks the slide's pressing force k_f·p·cot β against the stations: the design checks only the slap. About the root station (14 mm), that force's moment is 134 N × 0.106 m = 14 N·m on the first pass and 994 N × 0.059 m = 59 N·m on the fourth. A 10-inch blade's root holds about 17 N·m flatwise (an assumed 20 × 5 mm section at PA66-GF30's 205 MPa), so from the third pass on the root would break several times over.

So model 116's walls and slabs met by a near-level drone chip the blades by millimetres where a real blade is cut back to the face. This is the clearest cause of P48's "props breaking feels too forgiving".

**Design S:**

1. The bend branch holds only while the flap it needs, p/sin β, stays within the blade's elastic flap at its root's flatwise strength, δ_max = M_f(root)/(k_f·R) (derived from the same k_f). The branch also never holds when that flap exceeds R − r_m (geometry).
2. Past either limit the pass takes the crush branch: crush back to r_m, the face's force breaking a station inward of r_m first where it can. This is the existing law, used as written.
3. The slide's pressing force k_f·p·cot β goes through `Breaks` as the slap's peak does.

Details:

- Sources: the existing laws (Rabinowicz; the rotating flap stiffness K_β = I_b·(ω₀² + (K_s − 1)·Ω²), Southwell, published).
- Draws: none new. `prop.blade_strength` already scatters the breaks.
- Files: `Contact/PropStrikes.cs` (Pass's hard branch), `Contact/ContactSpec.cs` (a switch for the known-wrong).
- Expected after: at 10 m/s into masonry the first pass cuts the leading blade to ≤ 119.6 mm and the next ones to ≤ 110, 91, 73 and 55 mm. The front rotors keep under a third of their thrust (derived: a blade's thrust goes about as r³, and 55/127 cubed is 0.08), so the drone goes down where it flew on in 2 of 5.
- Known-wrong: model 116's bend branch (`AWallCutsTheLeadingBladesBackToItsFace` red: 9 of 9 edge-on passes leave the tip past the face, tips 119.9–125.6 mm against faces at 12.7–119.6 mm).

### S3: the frame's bounce (suspect, outside this review)

At 10 m/s the motor bells meet the wall 13 ms after the first blade touch. The drone leaves it at 5.6 m/s (restitution about 0.6), with transient bell drags of 41–43 N·m (MotorBound) that release within 8 ms and no arm broken. It then flies on in 2 of 5.

The energy in is ½·v² = 44 J for each kilogram of the drone, about 200 J in all (derived). A real 10-inch frame spends that in arms, plates and mounts. This belongs to the frame and arm laws (ArmFlex, the contact's restitution) and is left as a suggestion.

## Tests (red on model 116, `tools/simtests/known-red.txt`)

All four are in `Tests/PropDamageTests.cs`.

| Test | Expectation | Model 116 |
|---|---|---|
| `APropInTheGroundGrindsBeforeItStalls` | ≥ 20 turns in 2 s, no pack inside 0.1 s (G) | 0.5 turns, packed at 0.03 s |
| `AStalledMotorDrawsTheLowRpmLimit` | ≤ 25 A while held under 300 rpm (E) | 94.7 A |
| `ARootBreakLoadsTheBearings` | a brinell within 1 s (B) | 299 N pulled, 0 events |
| `AWallCutsTheLeadingBladesBackToItsFace` | no edge-on pass leaves the tip past r_m + 2.86 mm (S) | 9 of 9 past, by up to 110 mm |

## A plain bug fixed

`RestScenarios.RackPose` looked up the part `skid_left`, which drone.json has not had since the four legs (44586371). It found no support and set the drone at −∞, and `flightbench --damage` crashed in its rack cell (`setup.StartPosition is not finite (-160.93, -Infinity, -44.50)`). It now takes the skid when the drone has one and the supports left of the centre when it does not. The skids drone takes the same branch as before, and the RestTests on it pass unchanged. The fix comes with `RestTests.TheRackPoseFindsTheFourLegsDronesLeftSupports`.

With the crash gone, `--damage` runs to its end. Three of its cells were written for the skids drone and fail on the four legs: tipped landings, a resting prop bears load, and arming with a prop on the rack (the last one hidden by the crash until now). They are left to a scenario update (below).

## Sources

- BLHeli_S 16.7 source, `BLHeli_S SiLabs/BLHeli_S.asm` (github.com/bitdump/BLHeli): set_pwm_limit_low_rpm, Pwm_Limit_Beg, comp_check_timeout, evaluate_comparator_integrity, run_to_wait_for_power_on_fail (Stall_Cnt, the stop at 4), t1_int_startup_boost_stall (published)
- The reference analyst's `docs/reference-notes/heavy-quad-propulsion.md` §7–§8 (the class's motors, heat, ESC firmware, the imbalance and grinding torques), and its [S18], the IEEE T-RO 2025 account of flying damaged props
- ISO 76 (static load rating, permanent deformation 1e-4·D_w at C0) and ISO 281 (L10 = (C/P)³·10⁶ revolutions), published
- 685ZZ: C0r 276 N, Cr 714 N (drone.json, published)
- Prandtl's bearing capacity N_c = 2 + π (published); surfaces.json's cohesion and bulk density
- Archard's wear law; Rabinowicz's hardness rule (published, as PropStrikes cites them)
- PA66-GF30: 205 MPa flexural, 112 MPa crush, 165 MPa hardness, G_c 13 kJ/m² (drone.json, published)
- Carbon-epoxy in-plane shear strength 70–90 MPa, fatigue life 10⁶–10⁷ cycles at a quarter of it (published, typical laminate values, to be pinned to the frame's material)
- The rotating blade's flap stiffness K_β = I_b·(ω₀² + (K_s − 1)·Ω²) (Southwell, published)

## Suggestions (outside this change)

- **The feed's shake.** A root break shakes the camera at 12 g RMS in the 50–200 Hz band. Whether the goggles' feed shows it is the feed's question (tech-artist).
- **The frame's bounce (S3).** A 10 m/s masonry wall returns the drone at restitution about 0.6 with no frame damage, so the frame and arm laws should be reviewed against it.
- **The skids-era damage cells.** `flightbench --damage`'s tipped landings, resting prop and rack cells need four-legs poses.
- **The strike tests' drone.** StrikeTests and LossTests' blade test fly SkidsDrone (model 105), not drone.json's four-legs drone. The benches here fly the current one; the tests should too.
- **Manoeuvres after a chip.** Fly flips and punch-outs after a 15 mm asymmetric chip, the case [S18] crashed, to check the sim's limit there.
- **An ESC thermal model.** It only matters for a turning grind past the BLS 60A's 60 A continuous, once E and G land.
