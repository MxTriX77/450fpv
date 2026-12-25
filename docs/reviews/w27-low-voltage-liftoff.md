# W27: the low-voltage numbers and the lift-off stick on the three-blade plant (`w27-pilot-flight` 1.12)

Three tests stood red since the drone took three-blade props (model 121) and the packs their cells (model 124): two battery tests that hold D-048's numbers, and the lift-off test that holds D-171's band. A fourth, the crash into the range's car, went red at model 127. This note works each by hand, sets the hand beside what the sim flies, and says which were an old plant's number and which a wrong scenario. **No runtime file, `drone.json` value or FC setting changed:** the tests, their scenarios and `known-red.txt` only.

- **Branch:** `unity/physics/physics-integration-2--w27-restate-d048`, off the line at 200b58cc (model 128).
- **The hand numbers:** `python tools/flightbench/handcalc/w27_low_voltage_liftoff.py` prints every number below (about 40 s). It is a static DC motor on the rotor's tables, the cells of `cell_model.py` and Betaflight's throttle table, integrated by its own scheme. Not in it: the windings' heat, the rotors' wakes at one another's discs, the build's spread.
- **Labels:** *pilot*, *measured* (the sim, flown here), *published*, *derived* (the hand), *assumed*.

## Verdicts

| Test | Verdict | The hand beside the sim |
|---|---|---|
| `BatteryTests.TheLowVoltageSignalAndTheCutOffUnderFullThrottle` | **an old plant's number, and a fixture that had drifted** | The warning under full throttle: 33 % by hand, 33 % flown (D-048: about 13 %). The empty pack's thrust over weight at 6.5 kg: 1.09 by hand, 1.09 flown (D-048: under 1). Since model 127 the test's 2 s began with the ESC's start, so it read 27 % and 1.15. |
| `BatteryTests.TheHeavyCornerAtLowCharge` | **an old plant's number** | A second into full throttle at 20 %: 2.956 V a cell by hand, 2.979 V flown, the signal set (D-048: above 3.00 V, not set; the two-blade plant 3.085 by hand, 3.104 flown). |
| `LiftoffTests.TheLiftoffHoverAndClimbByStick` | **the plant is right; the test judged the wrong unit** | The 3 kg lift-off: 49.58 % of mixer by hand, 50.0 % flown. On the default curve that is 35.6 % of the stick's whole travel and 32 on the OSD. The pilot's 20–35 is the OSD's number in the spec and in D-174. |
| `SessionTests.ACrashIntoTheRangesCarNamesIt` | **a scenario the ESC's start broke** | Its sticks were timed from the arm. Since model 127 the lift fell inside the ESC's 0.75 s start: the drone never rose and slid to the car on its legs. |

**Nothing found wrong in the sim.** The hand and the flight differ in two places. In a punch the flight reads 23 mV over the hand: its controller holds the drone level with its rotors unequal (*measured*: their speeds and the current). In the hover and at the lift-off it reads 0.3–0.45 point of mixer over: the sim's own held hover reads the hand's within 0.1 point, so the difference is the flight's, and its parts (the rotors' wakes, the windings' heat, the build's spread) are *assumed*, not separated here.

## 1. The low-voltage signal (D-048, PHY-11)

D-048's rule stands: the signal is the pilot's FC profile's 3.00 V a cell on the loaded voltage (*pilot*), raw in the feed (`FeedSignals.PackLow`), and on the OSD through Betaflight's display filter and hysteresis (*published*: a PT1 of 0.48 s, the warning at or under 17.99 V on 6S, cleared over 18.00 V). Its numbers do not.

### 1.1 Whose numbers D-048 holds

| | D-048 (model 12's plant, before D-066's power) | The two-blade plant, models 105–119, by hand | The three-blade plant on the cells, by hand |
|---|---|---|---|
| Full throttle, a full pack: a motor's current | about 35 A | 47.8 A | 72.1 A at once, 67.9 A after 2 s |
| The 6.5 kg corner's thrust over weight, full | 1.835 | 2.18 | 2.45 |
| At 20 % | 1.671 (3.09 V) | 1.66 (3.084 V) | 1.90 (2.915 V) |
| The margin lost, full to 20 % | 19.6 % | 43.9 % | 37.7 % |
| The warning sets, under full throttle | at 13 % and below | 11 % | **33 %** |
| The empty pack (the cut-off) | 0.94 | 0.95 | **1.09** |

The same hand that gives the new numbers gives D-048's on its own plant (11 % against "about 13", 3.08 V against 3.09, 0.95 against 0.94), so the move is the plant's. The three-blade prop takes 1.5 times the current for 1.2 times the thrust at full throttle, so the bus sags further at every charge, and its thrust at a low voltage is higher.

### 1.2 Full throttle on a held body, the tests' fixture

Two seconds of full duty from the pairs at rest, the packs at 15 °C, the 6.5 kg corner (*derived* against *measured* on the line at model 129: the flown ESC, its rotors at the idle for 1.5 s first).

| Charge | 100 % | 50 % | 35 % | 30 % | 20 % | 10 % | 5 % | 0 % |
|---|---|---|---|---|---|---|---|---|
| Loaded V a cell, hand | 3.419 | 3.091 | 3.006 | 2.978 | 2.915 | 2.795 | 2.605 | 2.086 |
| Loaded V a cell, flown | 3.419 | 3.091 | 3.006 | 2.978 | 2.915 | 2.795 | 2.605 | 2.088 |
| Thrust over weight, hand | 2.45 | 2.09 | | | 1.90 | | 1.58 | 1.09 |
| Thrust over weight, flown | 2.45 | 2.09 | | | 1.91 | | 1.58 | 1.09 |

- **The warning sets at 33 % and below,** by hand and flown (model 128's line read 34 %: at 34 % the loaded cell is within a millivolt of 3.00 V).
- **The loaded cell passes the 2.5 V cut-off voltage at 4.0 %**, the corner's thrust over weight 1.48 there (flown 1.48).
- **At the cut-off, the empty pack, the corner still holds its weight:** 1.09, by hand and flown. This is a rested pack at 15 °C, 2 s into full throttle. On the same rested pack the bottles' weights give 1.48 with 0.8 kg, 1.42 with 1 kg, 1.24 with 1.7 kg, 1.18 with 2 kg and 1.01 with 3 kg (*derived*; no test holds them). A pack flown down in a hover is another case, in §1.4.
- **The fixture had drifted.** `PropulsionTests.FullDuty` gives full duty to rotors at rest. On the ESC that starts at once (model 124) that was 2 s of full draw: 34 %, 1.08 empty. Since model 127 the flown ESC takes its start first (no rotor turns for 0.7 s), so the same 2 s held 1.2 s of full draw: **27 % and 1.15**, between the hand's 1 s (25 %) and 2 s (33 %). The test's own fixture now turns the rotors at the idle for 1.5 s, then holds the 2 s. A second was too short on an empty pack: on its low bus the start runs longer, the rotors stood at 143 rpm when the full duty came and the full draw began 0.5 s late, which read 2.105 V and 1.11 where the hand has 2.086 V and 1.09 (the review's finding).

### 1.3 A second into full throttle in free air

`TheHeavyCornerAtLowCharge` flies the 6.5 kg corner from rest on an ESC that starts at once, and reads the field's mean bus a second in. By hand: the rotors' spin-up through the motor's own back-EMF, the body rising, the thrust and torque at the advance ratio.

| Charge | Hand: V a cell, a motor's amps, the climb | Flown | Signal |
|---|---|---|---|
| 40 % | 3.075 V, 58.1 A, 8.2 m/s | 3.098 V | not set |
| 30 % | 3.019 V | 3.042 V | not set |
| 20 % | 2.956 V, 54.6 A, 7.2 m/s | 2.979 V, 52.4 A, 6.8 m/s | **set** |
| 20 %, the two-blade plant | 3.085 V, 36.9 A | 3.104 V, 35.4 A | not set |

The flight reads 23 mV over the hand at every charge. Its controller keeps the drone level with its rotors unequal (10,956 and 11,310 rpm at 20 %), which draws 210 A where four rotors at full duty draw 218. The hand's signal sets from 26 % down, the flight's between 20 and 25 %.

### 1.4 A flight's view: the hover from a full pack to the cut-off

What the tests do not fly, by hand (*derived*): a static hover from a full pack until the pack is empty (the session's cut-off, charge 0), the packs' temperature moving, with a punch of full throttle from each whole charge. Checked against the sim's own held hover at 1 kg and 3 kg in Mild (a temporary probe, *measured*): the mixer 10 s in and at half charge, the warning's charge and minute and the cell under 2.5 V agree within 0.1 point, 0.1 % and 0.1 min, the end within 0.2 %.

**Mild, the packs at 15 °C (what the game flies today):**

| Bottle | The hover's mixer, 10 s in / half charge | The OSD's warning in the hover | The cell under 2.5 V | Empty | A punch sets the feed's signal in 1 s | the OSD's warning in 1 s / in 3 s | T/W in a punch: full / 20 % / 5 % / empty |
|---|---|---|---|---|---|---|---|
| 0.8 kg | 37.9 / 44.2 % | at 6.8 %, 27.9 min | 2.2 % | 29.4 min | from 28 % | from 20 % / 37 % | 3.27 / 2.56 / 2.10 / 1.37 |
| 1 kg | 39.0 / 45.5 % | 7.0 %, 26.1 min | 2.3 % | 27.5 min | 28 % | 20 % / 37 % | 3.14 / 2.46 / 2.02 / 1.32 |
| 1.7 kg | 42.9 / 49.9 % | 7.9 %, 21.0 min | 2.6 % | 22.4 min | 27 % | 20 % / 35 % | 2.74 / 2.17 / 1.77 / 1.15 |
| 2 kg | 44.5 / 51.8 % | 8.3 %, 19.3 min | 2.6 % | 20.6 min | 27 % | 20 % / 35 % | 2.60 / 2.06 / 1.68 / 1.09 |
| 3 kg | 50.1 / 58.0 % | 9.5 %, 14.9 min | 3.0 % | cannot hold from 0.4 % | 26 % | 21 % / 33 % | 2.21 / 1.77 / 1.44 / 1.12 at 2 % |

- **In a hover the warning comes in the last tenth of the pack,** about a minute before the loaded cell passes 2.5 V and a minute and a half before the pack is empty.
- **A punch shows it from about a third of the pack:** the feed's raw signal within a second from 26–28 % down; the OSD's filtered warning within a second from about 20 %, within three from 33–37 %.
- **The margin falls with the sag at every bottle,** and at the cut-off only the 3 kg bottle has none: its hover asks for more than full duty from 0.4 % of charge, so it sinks before the pack is empty. A punch out of the hover on the empty pack still gives 1.37 with 0.8 kg and 1.09 with 2 kg.
- **Flown** (`BatteryTests.TheHeaviestBottleSinksBeforeTheCutOff`, the propulsion held in a hover from a full pack, *measured*): with 3 kg the warning at 9.5 % and more than full duty asked from 0.33 %; with 2 kg the warning at 8.3 % and the hover held to the empty pack at 90.4 % of mixer (the hand's 9.5 %, 0.4 %, 8.3 % and 91.1 %).

**Frost, −15 °C** (the setup's row arrives with `w26-air-and-battery` 1.6; the cells are the provisional set, and its −40 °C row says the law's cold end is too conductive, so these sags are lower bounds until 1.3):

| Packs | A punch sets the feed's signal in 1 s | The OSD's warning in the hover | T/W in a punch on a full pack, 0.8 / 3 kg |
|---|---|---|---|
| Kept at 20 °C | from 56 % (0.8 kg) to 41 % (3 kg) down | at 8.9–12.0 % | 3.48 / 2.35 |
| Cold-soaked | **at every charge with 0.8–1.7 kg**; with 2–3 kg at 100–74 % and again from 57–47 % down | at 9.0–12.5 % | 2.53 / 1.71 |

On cold-soaked packs every punch of the first minutes sets the signal, on a full pack too; the pack warms (to 16–37 °C by the warning) and from about half charge it reads as the kept-warm pack does.

### 1.5 The tests

- **`TheLowVoltageSignalAndTheCutOffUnderFullThrottle`.** Its "32–34 %" was already the hand's; its "no margin left at the cut-off" (under 1) was the two-blade plant's. Restated: the warning at 33 % within 1; the loaded cell passes 2.5 V at 4.0 % within 0.5, with T/W 1.48 within 0.03; the empty pack leaves 1.09 within 0.04. **Known-wrong:** the skids' file (the two-blade prop, R 0.11 Ω, the packs without their cells), flown beside it: the warning inside D-048's 10–14 % and T/W under 1 at the cut-off.
- **`TheHeaviestBottleSinksBeforeTheCutOff`** (new). PHY-11's "gone at the cut-off", flown where it is true: the 3 kg bottle held in a hover from a full pack sinks before the pack is empty (more than full duty from 0.4 % within 0.3), and the 2 kg bottle holds to the empty pack (91.1 % of mixer within 2). The hover's own warning at 9.5 % and 8.3 % within 0.5.
- **`TheHeavyCornerAtLowCharge`.** Its "not set at 20 %" was the two-blade plant's. Restated: 2.956 V at 20 % and 3.075 V at 40 % within 0.04 V, the signal set at 20 % and not at 40 %; T/W 2.45 full and 1.90 at 20 % within 0.03. **Known-wrong:** the two-blade plant at 20 %, not set.
- **`ThePackReachesItsCutOffInALongFlight`** (green, unchanged). By hand the 2.5 V cut-off comes at 108.0 s (charge 0.0188, 42.8 A, the packs 20.3 °C); flown 108.8 s, 0.0188, 42.8 A, 20.3 °C. Its printed "signal at 0.8 s" is the rotors' spin-up at 60 % duty dipping the raw bus under 3.00 V; the steady crossing is the hand's 28.3 s (charge 0.076). The test asserts only the order.

### 1.6 The decision's text, drafted (the orchestrator's to record as D-191; it restates D-048)

> **D-191 The low-voltage warning and the margin, restated on the three-blade plant · Accepted**
> From `w27-pilot-flight` 1.12 (`docs/reviews/w27-low-voltage-liftoff.md`; hand numbers in `tools/flightbench/handcalc/w27_low_voltage_liftoff.py`), computed, never asked (D-024). **D-048's rule stands:** the signal is the pilot's FC profile's 3.00 V a cell on the loaded voltage, through Betaflight's display filter and hysteresis on the OSD. Its numbers are restated.
> - **D-048's numbers were its plant's:** "about 13 %", "not at 20 %" and "no margin at the cut-off" were computed on model 12's plant (about 35 A a motor at full throttle) and still held on the two-blade plant (11 %, 3.08 V at 20 %, thrust over weight 0.95 empty, by the same hand). The three-blade plant (D-174) draws 68–72 A a motor at full throttle against 48, and the packs are their cells.
> - **Under full throttle on a rested pack** (the 6.5 kg corner, 15 °C, held 2 s): the warning sets at 33 % of charge and below; at 20 % the signal is set (2.92 V a cell). The margin falls with the sag: thrust over weight 2.45 on a full pack, 1.90 at 20 % (37.7 % of the margin lost), 1.48 where the loaded cell passes 2.5 V (4 %), and 1.09 on the empty pack, the cut-off: the corner still holds its weight. On the same rested, empty pack the bottles' weights give 1.48 with 0.8 kg, 1.18 with 2 kg and 1.01 with 3 kg.
> - **At the cut-off of a pack flown down in a hover** (its pairs charged, the pack warm): a punch gives thrust over weight 1.37 with the 0.8 kg bottle and 1.09 with 2 kg. With 3 kg the hover itself asks for more than full duty from 0.4 % of charge, so the drone sinks before the pack is empty. PHY-11's "gone at the cut-off" is the 3 kg bottle's.
> - **In a hover** the OSD's warning comes at 7–10 % of charge (0.8–3 kg): 28 minutes into a hover with 0.8 kg, 15 with 3 kg, about a minute before the loaded cell passes 2.5 V.
> - **In a punch out of a hover** it shows from about a third of the pack: the raw signal within a second from 26–28 % down, the OSD's warning within a second from about 20 %, within three from 33–37 %.
> - **Cold** (Frost, −15 °C): on packs kept warm a punch shows it from 41–56 % down; on cold-soaked packs every punch of the first minutes does, on a full pack too. These wait for the cells' identified set (`w26-air-and-battery` 1.3).
> - **The pilot's 20–35 is read as the OSD's throttle number** (D-171's "of stick"; the spec's scenario and D-174 already read it so). On the default 100 / 48, dry, calm, on a full pack, the lift-off reads 22, 23, 27 and 32 on the OSD with 0.8, 1, 2 and 3 kg (26 with 1.7 kg, by hand); that is 26.5–35.6 % of the stick's whole travel, which reads 5 + 0.95 × the OSD.
> - **PHY-11 reads:** "State of charge and sag over the flight. The margin falls with the sag at every load; at the cut-off the heaviest drone (the 3 kg bottle) cannot hold its hover, and the lighter ones keep a margin. Low-voltage warnings go to the OSD (D-048, D-191)."
> - **`airframe-effects` "The heavy corner at low charge" reads:** "… the low-voltage signal sets under full throttle from about a third of the charge down, and is set at 20 %; at the cut-off, on a rested pack, the 6.5 kg loadout holds its weight with under a tenth to spare (thrust over weight 1.09)."

## 2. The lift-off stick (D-171)

### 2.1 The pilot's words, and what they were said about

The pilot, 2026-12-11, after flying model 113 (*pilot*, verbatim): "throttle lifts the drone off at 60+ throttle when in real life it lifts off at 20-35 (based on the drones and cargo weight). just look into my profike and curves".

- **"60+" is the OSD's throttle number** in their own flights: 62–77 at the lift-off on their saved 12 / 12 (the median 65.5), with 1.7 kg off the saturated spawn in the storm (`w27-liftoff-yaw.md` §3c, *measured*).
- **"20–35" names no unit, no drone, no curve and no cargo.** "Based on the drones and cargo weight" makes it a range over their real quads: 10–13-inch builds on Li-ion 6S4P–6S5P or 8S, on builders' `thr_mid` 100 curves softened to an expo of 25–82 (the OTU builds on 50 / x), with 0.8–3 kg (D-149). The props and packs are theirs, not the Svinoriz's.
- **The one throttle number a pilot reads in flight is the OSD's:** Betaflight's `calculateThrottlePercent`, the stick from `min_check`. FpvPrep, their own tool, records the same number: its 4UMA "liftoff: 26" at "stick 42" is 25.6 % of power at the OSD's 42 on 12 / 62 (`w27-liftoff-yaw.md` §2).
- **How the project reads it:** D-171 judges the lift-off "against the class's thrust tables at each cargo and the pilot's 20–35 % of stick on the curves their drones fly". The spec's scenario ("The lift-off on the pilot's curves"), D-174's expectation and task 1.3d's proof all read it as the OSD's number, at 1.7 kg on the default curve; `w27-propulsion.md` §4.4 asked for that wording, "the stick reads 3.5 points higher".
- **`LiftoffTests` judged another unit and more cargo:** the stick's whole travel (1000–2000 µs), at 0.8, 1, 2 and 3 kg. The stick's travel reads 5 + 0.95 × the OSD, so the OSD's 20–35 is 24.0–38.25 % of the travel.

### 2.2 The hover and the lift-off by hand, at each bottle

`LiftoffTests`' two flights (*derived*): the hover out of the ground's reach, the mixer's mean over seconds 6 to 8 from a rested full pack; then the ramp on the legs (3 s to 6 points under the hover, then 0.5 % of stick a second), the pairs charging through its 11 s, until the thrust with the ground's gain is the weight.

- **The cushion:** on its legs the discs stand 269 mm up, 2.118 R. Cheeseman and Bennett's gain there, less its value at the 8 R reach, is **1.0131** at a held rotor speed (*published* law, the sim's). It takes 0.36–0.57 point of mixer off the lift-off; the ramp's longer stand on the pairs gives 0.13–0.43 back.
- **The wash taken back in** near the ground shakes the four rotors' thrust by 1.55 % of the weight (1 σ, zero mean): a lift-off 0.9–1.4 point early on a 2 σ gust of it.

| Bottle | All up | Hover, mixer: hand / flown | Lift-off, mixer: hand / flown | On 100 / 48: the stick's travel, flown | the OSD, flown | Model 119's plant, lift-off by hand |
|---|---|---|---|---|---|---|
| 0.8 kg | 4.787 kg | 37.73 / 38.0 % | 37.50 / 37.8 % | 26.5 % | **22** | 44.45 % |
| 1 kg | 4.987 kg | 38.83 / 39.1 % | 38.60 / 38.9 % | 27.3 % | **23** | 45.68 % |
| 1.7 kg | 5.687 kg | 42.64 % | 42.43 % | 29.8 % (hand) | **26** (hand) | |
| 2 kg | 5.987 kg | 44.27 / 44.6 % | 44.07 / 44.5 % | 31.3 % | **27** | 51.64 % |
| 3 kg | 6.987 kg | 49.72 / 50.2 % | 49.58 / 50.0 % | **35.6 %** | **32** | 57.43 % |

The flight reads 0.3–0.45 point of mixer over the hand at every bottle, in the hover and at the lift-off alike (`w27-propulsion.md` found 0.3 on model 116). The sim's own held hover, with no wakes, no controller and no winding heat, reads the hand's within 0.1 point (§1.4), so the difference is the flight's: the rotors' wakes at one another's discs, the windings' heat, the build's spread, and the drop the pilot arrests at the start.

### 2.3 Is the plant weak for its power?

No. At this bus's own voltage the class's three-blade benches (`heavy-quad-propulsion.md` §4.1, T-Motor's and the V3115's rows) hover at 37.2–38.0, 40.8–41.4, 42.4–42.9 and 47.9–48.1 % of mixer at 1, 1.7, 2 and 3 kg; the plant needs 38.1, 41.7, 43.2 and 48.2 % at once on a full pack (*derived*): 0.1–0.3 point over the benches' top, under 1 % of its hover and inside the benches' own spread of 0.2–0.8. No law and no `drone.json` value is off.

### 2.4 The verdict

**The plant is right, and on the default curve every bottle lifts off inside the pilot's 20–35 as the spec reads it: 22, 23, 27 and 32 on the OSD.** The red was the test's unit. On the stick's whole travel the 3 kg bottle reads 35.6 %, 0.6 past "35"; the same lift-off is 32 on the OSD.

`LiftoffTests` now asserts, per bottle: the lift-off under the hover; the lift-off's mixer within 0.75 point of the hand's (model 119's plant fails it by 6); the OSD's number inside 20–35. The band is not widened, and the curve and the plant are untouched.

What stays outside the band, as D-171 and `w27-propulsion.md` already record: the wet and saturated hold (+5 to +8 on the OSD), a pack at half charge (+6 points of mixer), and the pilot's own 12 / 12, a near-linear curve where no 10-inch lifts 1.7 kg under 45.

### 2.5 If the orchestrator reads the band on the stick's whole travel, or wants more room at 3 kg

The default curve is the player's preference (D-125, D-150) and not this unit's. By hand, on `thr_mid` 100 (the flight reads about 0.4 % of stick over each):

| Curve | Lift-off, stick % / OSD: 0.8 kg | 2 kg | 3 kg | The stick's gain at the 2 kg hover |
|---|---|---|---|---|
| 100 / 36, the pilot's most common | 29.2 / 25 | 34.2 / 30 | 38.9 / 35 | 0.85 × |
| **100 / 48, the default** | 26.2 / 22 | 31.0 / 27 | 35.3 / 31 | 1 |
| 100 / 52 | 25.6 / 21 | 30.1 / 26 | 34.1 / 30 | 1.05 × |
| 100 / 55, one of the pilot's quads | 25.0 / 21 | 29.4 / 25 | 33.0 / 29 | 1.09 × |

1. **Keep 100 / 48 and the OSD's reading** (what this unit did). Costs nothing. The 3 kg bottle lifts off 3 points inside the band on dry ground.
2. **Move the default to 100 / 52.** The 3 kg bottle then lifts off at about 34.5 % of the stick's travel, inside either reading. Costs a hover 5 % twitchier, against the pilot's own complaint (D-125), on a curve none of their quads holds; every `PlayerDefault` record is re-pinned.
3. **Move it to 100 / 36.** D-150 asked for "around 35" with the usual 2 kg; the three-blade plant now lifts 2 kg at 31.3 %, earlier than asked. 100 / 36 brings it back to 34.2 % and calms the hover by 15 %, but the 3 kg bottle sits on the band's edge (35 on the OSD).
4. **State the band per cargo:** 0.8–2 kg inside in either unit, the 3 kg bottle "about 36 % of the stick". Costs the band's plain meaning.

Recommended: 1. The pilot's reaction to the built curve is the judge (D-150).

## 3. The crash into the range's car

`SessionTests.ACrashIntoTheRangesCarNamesIt` flies the 1 kg drone from the track start into R01_A's end and expects the summary to name the car's steel bumper.

- **What tipped it:** the ESC's own start (model 127, `w27-pilot-flight` 1.6a: 0.75 s from the arm to the idle, the throttle capped at 2 % meanwhile). The unit gave five of the session's scripts the wait for the idle; this one kept its sticks timed from the arm. Its 0.35 s of lift at 0.53 fell inside the start, so the drone never rose (0.05 m at most), slid 17 m on its legs under the forward pitch and met the body's sheet metal with its payload at ground level (*measured*). On the ESC that starts at once (a temporary switch) the same sticks still meet the bumper, with the canister, 0.31 m up. The contact is right; the scenario was not flying.
- **Why it tipped so easily, nine times in its history:** its height was open-loop. With the wait restored, a level throttle of 0.42 meets the bumper, 0.415 skims the ground into the sheet metal and 0.425 flies into the glass: 0.005 of stick, about 1.7 % of thrust, is 0.3–0.6 m of height at the car.
- **The scenario now:** it waits for the idle as a pilot does (`ArmToIdle`), lifts as before, then holds 0.22 m over the start through the throttle, by the drone's own height and climb (0.5 of stick a metre, 0.17 a m/s, about the level 0.42; *assumed*: a pilot's eye and thumb low over a track), turned to 106.5°.
- **Its margin** (*measured* on the line at model 129, one value moved at a time): the bumper is met at **103.5–109°** of heading (103° and under pass the car, 109.5° and over reach the fence), so it flies 106.5°, the middle. There it is met held **0.12–0.32 m** up (0.07 m meets the sheet metal low, 0.37 m high), and about a level throttle anywhere in **0.36–0.46** (0.34 and 0.48 meet the sheet metal). As flown the payload meets the bumper at 9.3 m/s, 3.5 s after the idle. On model 128's line the window was 103–108°.

## 4. Handed back, not done here

- **Other callers of `PropulsionTests.FullDuty` on `drone.json`'s ESC** (`AirScenario`) also begin their 2 s with the ESC's start. They read a steady thrust on a stiff supply, so the 1.2 s moves them little; the fixture is `PropulsionTests`' own.
- **`ThePackReachesItsCutOffInALongFlight` prints the spin-up's dip as its warning time** (§1.5). A test that wants the steady crossing should skip the start.
- **The cold numbers of §1.4 wait for the cells' identified set** (`w26-air-and-battery` 1.3).
- **The pilot's profile also holds a 2.80 V minimum** (`vbat_min_cell_voltage`, Betaflight's critical state). The sim publishes no critical level; nothing here needs it.
- **`docs/requirements.md` PHY-11, `airframe-effects`' scenario and D-048's entry** keep their old wording until D-191 is recorded (§1.6).
