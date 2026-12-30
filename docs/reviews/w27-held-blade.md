# W27: a held blade pushes no harder than its free shaft can carry (`w27-pilot-flight` 1.9i)

A blade that stops its rotor in wood or soil stays standing in what it carved. The drone flies on. The line (`PropStrikes.Grind`, its plough) held that blade still **on the drone**: each step the face pushed the drone's own mass along the blade's motion and along the shaft, up to what stops it, and only the face's crush was a limit. But the rotor turns freely on its shaft. Along its motion the face cannot stop the drone, only turn the rotor.

- **The hand numbers:** `python tools/flightbench/handcalc/w27_held_blade.py`. Standard library, no sim code.
- **The switch:** `ContactSpec.FreeShaft`, in the header's entry 62. Off, model 140's bit for bit.
- **Labels:** *measured*, *published*, *derived* (worked here), *assumed*.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| F | The fault, as the entry rule's review found it | **right, and larger** | One branch flight at 3 m/s traced on model 139 (seed 1): up to 521 N in the disc's plane while the motor gave 0 N, and the drone went from 2.7 to 1.07 m/s in 15 ms. Over 120 branch flights the most in a step is 1,207 N. |
| M | Along the blade's motion | **the motor's torque over the radius, no more** | 7–28 N at 115–90 mm. Once, the rotor's own inertia as the face turns it: 0.02–0.10 N·s. The rigid stop had 3.6–12. |
| A | Along the shaft | **real, and it stays, but as a spring** | No free shaft relieves it. The blade bends: 1.5–2.6 N/mm, and breaks at 64–132 N after 44–55 mm. Rigid, it flipped its sign every step (+58, −101, +14, −37, +59 N in the trace) and snapped the blade at 0.05–0.11 m/s. |
| S | Along the span | **the friction of the two, new** | μ_k × (the motor's push + the spring's), and the bent blade's lean. The end-on column is 1.9f's: 31 N free, 255 held. |
| P | Where the blade is held | **wrong for a round branch, mended** | The stop set it back by a flat wall's arc: 0.59 rad for a 30 mm branch across the rim that reaches 0.12. The blade was held 31–39 mm off the branch's axis, in the air. |
| G | In soil, never measured before | **wrong too, along the shaft** | 39–56 N in every one of 11 soils, 41 in tilled soil that bears under 3. Not the plough, which the soil's crush held, but the motor's spin-up: its push on the pitched face was taken whole, 3.3 times the one along the motion, on a blade that had not yet bent. Now 0.5–10 N. |

## 1. What a face can put on the hub (*derived*)

J = 8.0·10⁻⁵ kg·m² (`drone.json`, the prop in it), a 23 V bus, the motor's R 96 mΩ.

**Along the motion.** A force F at radius r turns the rotor at F·r/J. The hub gets F through its bearing, but only while the rotor resists it:

| | 115 mm | 90 mm | 60 mm |
|---|---|---|---|
| The stalled motor, K_t·(d·V/R − I₀)/r, duty 0.3 / 0.6 / 1.0 | 7 / 13 / 22 N | 8 / 17 / 28 N | 12 / 25 / 42 N |
| The rotor turned to the drone's speed, once, J·u/r², at 3 / 6 / 10 m/s | 0.018 / 0.036 / 0.060 N·s | 0.030 / 0.059 / 0.099 | 0.067 / 0.133 / 0.222 |

The blade takes 449–627 N edgewise there: this never breaks it.

**Along the shaft.** The blade is a cantilever on its flap's spring, K_β/r² (150 Hz, *assumed*: the resting and the wading blade's), up to the station that breaks:

| At | Stiffness | Breaks at | Bent | Its energy |
|---|---|---|---|---|
| 120 mm | 1.46 N/mm | 64 N | 44 mm | 1.4 J |
| 115 mm | 1.59 | 75 N | 47 mm | 1.7 J |
| 90 mm | 2.60 | 132 N | 51 mm | 3.4 J |
| 60 mm | 5.85 | 219 N | 37 mm | 4.1 J |

**What the face itself bears** (p the crush, h the blade's frontal height, b its plan width, L its span in the face), 10 mm in, along the motion / along the shaft: timber 135 / 444 N, the dirt track 5.1 / 16.7, dry crust 3.4 / 11.1, meadow sod 1.0 / 3.3, tilled 0.3 / 1.1, crater spoil 0.2 / 0.6.

**A branch, by hand.** A 30 mm branch passes 60 mm outboard of the hub in 75 ms at 3 m/s. The held blade takes 0.6–2.1 N·s by the motor at duty 0.3–1 if it drives all the way, and a third of that in friction, of the drone's 16. An ESC stops driving a stalled motor within some 5 ms, so what is left is mostly the bent blade's friction: a few per cent of the speed.

## 2. The law as built (`Grind`, `Grips`, `Gripped`, `Finish`)

- **The blade keeps its place in the face.** The stop marks the point of wood under the blade's line, and each step the rotor's angle is that point's azimuth from where the hub now is. It goes on only by what its motor pays. A stop is put at the face's real near side (`Arc`).
- **Along the motion.** The blade meets the face at the motor's spin-up plus what the rotor lacks of the turn the drone's way asks. The face stops that in the step, within its crush p·h·L (or what the motor gave, the line's rule). The drone gets J times it over r; the wood gets its energy, which is what carves.
- **Along the shaft.** The hub's way winds the blade by β, its climb up its own pitch too; the push is K_β·β/r. The face yields at p·b·L. A blade skimming a face laid flat on its disc is in an open groove, which only pushes out.
- **Along the span.** Friction, in soil at most the soil's shear strength c over what presses it, (b + h)·L (*derived*: its crush is c·N_c, φ = 0), and β of the shaft's push, since the face stands square to a bent blade. With that lean the spring gives back what the drone wound into it.
- **No moment about the shaft** reaches the drone. The load is held, so the blade is judged on its whole arm at the static strength, from its load's middle in the face inward: one that lies in soil from its root out breaks at the root (190 N flat on dry crust, 189 by hand with that blade's own strength, 180 nominal). Judged from where the face begins, it never broke.
- **Let go** when neither its line nor an edge of it touches the face any more, or it is through, or it breaks: the rotor goes on at what it turned at.
- **One jam a stay** on any face, as in soil since 1.9d. A log matter: the events and speeds of the blows do not change (`ADrivenRotorAFaceStopsIsJammedOnce`). The count of what is a run had two slips since 1.9d, found on model 140: it went on through a rest, and through a hold, so a rotor could be logged jammed twice in one stay (`WhatARotorTurnedBeforeARestIsNoRun`, `AHeldRotorHasNotRun`).

**The kill test** (`TheDroneGetsWhatTheRotorAndTheWoodExchange`): a free drone past a branch, either side of its hub, at 3 and 10 m/s, its motor cut and at the hover's duty. The moment about the shaft is under 10⁻¹², the push along the motion is the rotor's lost momentum over r to 10⁻¹² N·s, and what drone and rotor lose is what the wood, the slide and the spring took, within 7 % (the step's own ½·K_β·Δβ², largest at 10 m/s). The known-wrong leaves 0.5 N·s a step that no rotor paid.

| Against the hand | Sim | Hand |
|---|---|---|
| The motor's push at the hover's duty, 122 mm | 11.6 N | 11.6 |
| Lifted at 1 m/s, the blade breaks | 41 mm up, 57.6 N | 56.2 N |
| Along the span, the blade wound 8 mm | −4.80 / +3.20 N | −4.80 / +3.20 |

## 3. Before and after

Model 140 against this law: the same build with the switch off, which is model 140's bit for bit, or model 140's own.

| | Before | After | Why |
|---|---|---|---|
| **A 30 mm branch**, flights flying on of 40 at 3 / 6 / 10 m/s (`fb --strike-rates 40`) | 30 / 15 / 9 | 37 / 17 / 7 | it goes by the branch, below. The branch still stops both left rotors |
| its speed 0.1 s after the touch, m/s | 0.96 / 3.22 / 8.54 | 2.76 / 5.70 / 9.37 | nothing but motor and friction holds it |
| flights whose motor meets the branch | 36 / 25 / 26 | 0 / 1 / 0 | the false push swung the drone into it |
| flights with a blade broken | 40 / 40 / 40 | 3 / 21 / 33 | the held blade bends |
| the most one held blade pushed in a step, in the disc's plane | 1,207 N | 254 N | none of it along the motion: a blade bent near its break leans and rubs |
| **Dry crust, a 20° descent**, flying on | 36 / 28 / 20 | **36 / 15 / 15** | **worse.** Most of the difference is the false push along the shaft: model 140 without it gives 36 / 19 / 19. How it kept the drone flying was not traced |
| flights with a blade broken there | 1 / 20 / 19 | 1 / 30 / 30 | |
| **Masonry wall, steel pole**, flying on | 0 / 0 / 0, 31 / 0 / 0 | the same | no blade is held in either |
| **100 hard hits:** crash events, tunnels | 22, 2 | **33, 1** | **more, and it holds over 400 seeds** (78 and 125, on this law before its last two terms). Not fewer survivors: one drone in 100 ends upright without a crash under both. The first blade in the timber is held 7 ms and stays whole where it snapped, so the drone tumbles on another way: 20 of the 33 by the canister on the masonry, 18 of the 22 by a motor |
| jams logged in soil, on a face; blades broken | 0, 7,603; 936 | 140, 556; 851 | one a stay |
| ESCs: runs lost, failed starts, stopped until a disarm | 522, 311, 0 | 605, 260, 0 | |
| the most a held blade pushed | 226 N | 57 N | |
| **360 grazes:** crash events, tunnels | 43, 0 | 43, 0 | |
| jams logged in soil, on a face; blades broken | 855, 4,097; 3,213 | 1,214, 305; 3,258 | |
| ESCs: runs lost, failed starts, stopped until a disarm | 632, 337, 61 | 706, 332, 65 | |
| the most a held blade pushed | 689 N | 65 N | |
| **A prop dug 20 mm into a soil**, its hub drawn on at 3 m/s: N·s a dig, dirt track / dry crust / meadow sod / tilled / crater spoil | 0.80 / 0.69 / 0.38 / 0.14 / 0.06 | 0.07 / 0.07 / 0.04 / 0.01 / 0.01 | no spin-up push on an unbent face; the blade goes out of the soil with it |
| the most it pushed there, 11 soils | 41–59 N | 5–16 N | |
| `fb --damage 40`, `--blade-break` | | the same verdicts; the same bits | |
| `fb --grind`, `--grind tip-in` | | the same counts in all 12 cells, 14 of 36 flights moving, all in soil; 2 fed runs of 24 move by 0.1 and 4 A | jams logged 6,645 and 273. The bench counts from the end of its arming, so a rotor stopped before that shows none |
| `fb --golden` | | the same bits | no golden holds a blade |

The jam logging alone moves nothing but the log: on model 139, this law with the old logging kept every crash, tunnel, break, held step and ESC count of the 460 flights, and logged 1,319 and 2,046 jams on a face for 277 and 580.

Three tests leave `known-red.txt`, each red again on model 139 with only the switch off: the two of the window frame the drone lodges in (a strike on timber threw it off) and `SweepTests`' frame parts on E01's drops.

Of the 116 flights hashed step by step, 69 move: 51 of 60 strikes, 12 of 12 hits, 5 of 8 grinds, one of 4 upturned drones, no fed prop, no tipped landing.

## 4. The entry rule's four debts

- **Jams on a hard face** are one a stay (above).
- **`ARideMetTwiceRubsOnce`** is in (`EntryGuardTests`): over a sinking hub a passage's passes together ask at most 1.026 of one pass on asphalt, 1.000 on timber.
- **The six live guards** each have a test: a driven rotor's next rub is less by what the last paid (0.0634 J: q04, n07); behind the bottom a blade owes 3.962 J, 4.370 less its crossing's 0.409 (n05); a crossing met as deep is spared (n03), and one nothing paid for is not (q01); a face's stops are one jam (j03).
- **The 1 m/s mill** is judged by the middle of 21 feeds: 40.8 mm, the hand's 41.7, 17.0 with the rule off.

## 5. Tests the law moved

- **Under the timber floor** (`FloorTests`) the props no longer break as they jam. By hand they cannot: the motor presses with 22 N and the drone's press bends them a millimetre or two. The stalled motor gives instead, a coil shorted 1.1–1.8 s after its jam (a motor stalled at full throttle alone on the packs takes 0.77 s, `HeatTests`). Restated so, with the known-wrong's broken blades beside it.
- **`PropsThatTouchSoilBogDown` and `...TheGround...`:** the fling is asked to dominate only above √(p/ρ), where it does. A rotor let go by its grind comes back slower.
- **`HeatTests`' tipped lie:** its known-wrong of three old laws flies the old held blade too. With it 4 motors fail at 0.60 inside 30 s, on this law none. The other, Bluejay 0.21, stands as it was: a motor fails in 2 of the 24 flights, 4 with the switch off.
- **`ASlowBladeStoppedInTimberGoesOnFromWhereItStands`:** it may go back by the hub's own way, 0.004 rad a step.

## 6. Assumptions, and what is not built

| Left out or assumed | Its size |
|---|---|
| The spring is the flown 150 Hz flap's, not the sheet's own beam (0.46 N/mm at the tip) | the push up to three times too stiff on the way to the same strength; 1.9h-2's `Spring` is the better one |
| The spring and its lean are linear, though a blade near its break is turned 0.4–0.8 rad | the lean up to a quarter too small there |
| The blade's end pressed into the face (1.9f's column) | 31 N free, 255 N held; under 3 N in soil |
| A rotor let go while turned backward starts from rest | at most 0.5 J at 10 m/s, 90 mm out |
| The ESC reads the held rotor as stopped while the face turns it | up to 111 rad/s, 1.2 V of the bus's 23 |
| In soil the motor's push is the line's, though the soil bears less | 7–22 N where it bears 1–12, for the few ms of a grind |
| The wading blade's own rub (`Wade`, 1.9d) is still μ_k on its face's push, not held to c | up to 3 times too much; a suggestion, not this unit's |
| A shape that leaves the disc's slab, ±4 mm along the shaft, lets the blade go, however bent | a level 30 mm branch after at most 34 mm, under 55 N of the 64 the blade takes |
| A held rotor's other blades meet nothing | as 1.9d left it |
| The held push does not load the shaft (`MotorShaft`) | at most 13 N·m at the hub, under the 14.7 it yields at |
| At the blade's root the wood's crush is the only limit, nothing of the blade bending there | 740 N in one of model 139's 100 hard hits, 57 at most in model 140's; the hub and the bell are what the wood meets (1.10d) |
