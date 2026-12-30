# W27: the upturned drone with the throttle held, and the ESC's start from before Bluejay 0.21 (`w27-pilot-flight` 1.10f, D-195)

The pilot's case (P26, D-083): a drone on its back with the throttle held, whose motors "begin to fail one after another", how quickly "depending on the physics, as well as the duration and intensity of the throttle while scraping". Its test asked for two failed motors inside 30 s at 0.3 to 0.6 of stick, and no motor failed. This note says why, reads the ESC's start from the firmware's sources release by release, and gives what each rule set flies on the measured blade.

- **The hand numbers:** `python tools/flightbench/handcalc/w27_upturned.py` prints every number of sections 1 to 5 and every literal the tests hold. It stands on `w27_grinding.py` (the firmwares' limits, the motor's two nodes, the cells' bus) and `w27_strikes.py` (a start by the period register), which carry the third rule set.
- **Labels:** *published*, *derived* (worked by hand), *flown* (the sim at 1 kHz), *assumed*.
- **Decided (D-195):** `drone.json` flies `bluejay_0_19`. `bluejay` (0.21) and `blheli_s` stay built behind the same value.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| T | The old test (30 s at 0.3 to 0.6, two motors) | **the signature of three laws since corrected** | The unprotected ESC, the dirt that bound a turning rotor and the soil without a groove, set back, fail two motors or more at 0.60 inside 30 s. |
| E | Where the heat is | **a rotor that keeps turning at a high command, with its blades on** | A winding takes 1,317 J to its cut-through. Flat on its payload at 0.60 the windings end at 113 °C. At 0.80 the heat runs away and a motor fails at 107 to 113 s; at full at 45 to 48 s. |
| S | Which start is flown | **Bluejay 0.19.2's** (0.17.0 to 0.19.2 are alike) | Not the built `blheli_s` set: a third value, `bluejay_0_19`. Section 2 has the sources. |
| A | Arming to idle | **0.296 s** (0.763 s on 0.21) | By the register, on this motor. |
| L | A rotor lost and free | **back in its run in 0.28 to 0.33 s** (0.75 to 0.79 s) | 0.101 s of power off, a start of 0.10 s, the spin-up. |
| H | A held rotor | **25.7 A, and its command's current for 26.6 ms of each try** | Four tries of 1.54 s, given up 6.55 s from the arm. Only a disarm of 0.304 s brings it back. |
| F | The flat lie | **the rule set makes no difference** | No rotor is lost before a motor fails. Two motors go within seconds of each other. |
| **P** | **The tipped lie** | **the start from before 0.21 answers the pilot's words** | **On it a motor fails at 0.80 in 24 flights of 24 and at full in 8 of 8, sooner at full on both grounds, and in none of 48 at 0.60 and below. On 0.21 the drone rocks its blades short and then runs light: 4 of 24 at 0.80, 2 of 8 at full.** |
| O | "One after another" | **flat, two motors in seconds; tipped, when the throttle is cycled** | Tipped and held, a second motor fails in 1 flight of 32: the ESCs give the others up. Cycled 4 s on and 1 s off on spoil, one to four motors fail in every flight, two or more in 23 of 32. |

## 1. The energy account (*derived*)

One rotor in the state, the other three at the hover, the bus 25.2 V open behind 13.5 mΩ.

- **Nodes:** windings 4.62 J/K, the rest 45.5 J/K, 3.2 W/K between them (1.44 s).
- **To the air:** 0.09 W/K at rest, 0.27 at 2,000 rpm, 0.62 at 9,000, 0.74 at 12,000.
- **Energy to 300 °C:** 1,317 J for the copper alone, 14.3 kJ for the whole motor.

| State | Command | A, rpm | Copper W (20 °C) | A coil shorts / the motor fails | Held without end |
|---|---|---|---|---|---|
| Running free in its slot | 0.30 | 12.8, 5,560 | 8 | never | 41 / 40 °C |
| | 0.45 | 25.2, 7,780 | 29 | never | 80 / 73 °C |
| | 0.60 | 39.8, 9,750 | 73 | never | 175 / 152 °C; the magnets pass 120 °C at 114 s |
| | 1.00 | 84.1, 13,980 | 325 | 13.3 / 14.4 s | |
| Milling at the most the motor gives (the hump) | 0.30 | 58.7, 1,540 (0.60 N·m) | 159 | 45.1 / 47.7 s | |
| | 0.45 | 87.5, 2,240 (0.90) | 353 | 9.3 / 10.0 s | |
| | 0.60 | 116.3, 2,800 (1.19) | 622 | 2.4 / 2.6 s | |
| | 1.00 | 178.4, 4,470 (1.81) | 1,465 | 0.7 / 0.8 s | |
| Milling half way to the hump | 0.45 / 0.60 | 56.4 / 78.0 | 146 / 280 | 61 / 65 s; 17.3 / 18.5 s | |
| A start try on a held blade | Bluejay 0.21 (5 of 255) | 5.1, 0 | 1.2 | never | 25 °C |
| | Bluejay 0.19.2, BLHeli_S (25) | 25.7, 0 | 30 | 416 / 446 s | the ESC stops it at 6.6 / 6.9 s |
| Stalled at the commanded duty | 0.30 / 0.45 / 0.60 / 1.00 | 78 / 115 / 150 / 230 | 278 to 2,436 | 14.6 / 2.5 / 1.1 / 0.4 s | 0.19.2 does this for 26.6 ms of an attempt |

**How much of a window must be milling at the hump** (the rest running free, in one piece at the window's end):

| Command | Of 30 s | Of 60 s |
|---|---|---|
| 0.30 | not possible: the hump alone takes 47.7 s | 46.6 s (78 %) |
| 0.45 | 8.6 s (29 %) | 7.2 s (12 %) |
| 0.60 | 1.7 s (6 %) | 1.3 s (2 %) |

## 2. The ESC's start, release by release (*published*: the sources)

Read from `bird-sanctuary/bluejay` at each tag and `bitdump/BLHeli`'s BLHeli_S 16.7. Lines are each file's own; 0.19.2 and older are one `Bluejay.asm`. Releases 0.19.2 and 0.21.0 were compared routine by routine as instruction streams.

**Four generations, by what holds the start's power:**

| Releases | Current | The startup's 24 commutations | The startup's end | The initial run's 11 revolutions |
|---|---|---|---|---|
| Bluejay 0.10 to 0.16.3 | to October 2022 | `Pwm_Limit` 25 of 255, raised 16 between its resets, as BLHeli_S 16.7 | both limits set to 25 (0.16.3, 4131 to 4134) | `Pwm_Limit` climbs 16 a step; by speed 9 × (127 div H) |
| **Bluejay 0.17.0 to 0.19.2** | October 2022 to July 2023 | `Pwm_Limit` held at 25 (4462; nothing raises it with the temperature limit off, 1806 to 1808) | **"remove pwm limits": both set to 255** (4471 to 4476) | by speed alone, 9 × (127 div H), never under 25 (1651 to 1669), first set in run 2 (4396) |
| Bluejay 0.20.0 | July 2023 to July 2024 | `Pwm_Limit` 255 from the start (its 776); four commutations in six at the command | 255 | by speed |
| Bluejay 0.21.0 | from July 2024 | 5 of 255, in both limits (`Power.asm` 57 to 60) | nothing lifted | held at 5 until the start is over (951 to 952) |

- **The start's limit held at 25 was current for all of 0.10 to 0.19.2;** 0.20.0, which left it unenforced, for twelve months. Of it the last release is built and flown (D-195), 0.19.2, whose start 0.17.0 and 0.18.2 share line for line.
- **It is not the built `blheli_s` set.** They differ in what the sim flies:

| What | BLHeli_S 16.7 (`blheli_s`) | Bluejay 0.19.2 (`bluejay_0_19`) | Bluejay 0.21.0 (`bluejay`) |
|---|---|---|---|
| Start's limit, of 255 | 25 | 25 (163) | 5 |
| After the startup | `Pwm_Limit` climbs 16 a revolution from 25 | both limits 255 until run 2: **two commutations at the command** | held at 5 |
| Initial run's limit by speed | 5 × (255 div H) | 9 × (127 div H), floor 25 | the same, never over the 5 |
| Power off before a start | 0.105 s; 0.21 s after a loss | 0.101 s both (`wait100ms`, 4290 and 4622, and `motor_start`'s `wait1ms`, 4312) | 0.100 s |
| Failed starts that stop it | 4 | 4 ("Maximum consecutive stalls", 4617 to 4620) | 3 |
| A lost run counts as one | yes | no: only a motor that never ran (4577 to 4579) | no |
| After each failed start | its own boost, not built | 40 of 2,047 more on the command (932 to 945) | the same; never shows under its limit |
| The register's startup averaging | by a half | by a quarter (as 0.21) | by a quarter |
| On a disarm | 32 ms ticks, 8 s counter | Bluejay's: no counter | Bluejay's |

- **What is 0.21's line for line:** the throttle's path to the limit (`t1_int`), the ticks (`t2_int`), the whole timing module from `initialize_timing` to `wait_for_comm` (the period register, the zero cross's waits and timeouts, the loss of a run), the arming's 300 ms of zero throttle, and the run loop but for the lines above. So D-190's catch shares stand on both.
- **Bidirectional DShot** changes nothing in the start: the telemetry is sent between frames and no start rule reads it.
- **Built:** `EscDisarm.Bluejay019` and `EscFirmware.Of`'s third family, with two new values, `StartLifted` and `StallBoost`, in the header's entry 61 (written only for a firmware that has either).
- **The setup guide** (*published*, by the analysis's reading) lists startup power 1010 and 1020 for "4S and above". Those are 0.21's defaults (21 of 2,047 and 5 of 255). 0.19.2's are 1025 and 1100 (51 and 25), and a builder on it would have had to lower them by hand (*assumed*: left as released).

**On this motor** (*derived*; `w27_strikes.py`'s start by the register, `w27_grinding.py` section 1):

| | Bluejay 0.19.2 | Bluejay 0.21.0 | BLHeli_S 16.7 |
|---|---|---|---|
| The arm to 95 % of the idle's 1,094 rpm | **0.296 s** (start over at 0.280 s) | 0.763 s (0.568 s) | 0.300 s (0.284 s) |
| A full command from the idle to the hover's speed | 55 ms | 55 ms | 55 ms |
| A held rotor at 0.405 of duty | 25.7 A; 103.9, 108.7, 113.4 and 118.1 A for 26.6 ms of its four attempts; stopped 6.55 s from the arm; 239 J in the winding | 5.1 A; stopped at 4.91 s; 5.5 J | 25.7 A; 6.88 s; 183 J |
| The same at the idle's command | tried at 14.4, 19.5, 24.7 and 25.7 A; windings at 24.8 °C at the most | 5.1 A three times; 15.4 °C | |
| A rotor lost and free, back at 95 % of its speed (0.30 / 0.60 / 1.00 of stick) | 0.33 / 0.31 / 0.28 s | 0.79 / 0.77 / 0.75 s | |

## 3. The soil (*derived*; the cutting model *published*)

- **A restart is held hard, and that is right.** A blade that bears must be ploughed round: 1.43 N·m by the rest design's hand (`w27-grinding.md` §2.1), against the start's 0.258 N·m at 25 of 255 (0.040 at 5). The lifted two commutations give 1.1 to 2.4 N·m for 26.6 ms, which frees a rotor only where its blade bears lightly. A prop on edge holds 0.28 N·m at the most on the measured blade (`BladeRestSoilTests`), 8 % over the start's 0.258: at the idle's command, where nothing is lifted over the start's limit, the fourth try does not turn it.
- **How long a mill lasts** (soil taken evenly, dirt track):

| Entry | Outcome | Depth, time | Peak A, copper J |
|---|---|---|---|
| 2,700 rpm, command 0.06, 1.24 m/s | stops | 15 mm, 12 ms | 11 A, 0 J |
| 9,750 rpm, command 0.60, 1.24 m/s | stops | 24 mm, 20 ms | 116 A, 5 J |
| the same, 0.3 m/s | stops | 34 mm, 114 ms | 116 A, 35 J |
| the same, 0.1 m/s | turns on to the bell | under 0.7 s | 114 A, 272 J |

- **There is no steady milling state.** On the bottle a low disc's rim touches at 14.5° of roll and its bell bears at 23.2°, the rim then 43 mm deep. The soil on the way is 402 cm³: 0.64 kg of track, 0.48 kg of sod. A steady feed of 0.1 to 0.3 m/s for 30 s would be 3 to 9 m of sink.
- **The fling is on the hard side, and it does not decide this case.** It takes the whole frontal height at full pickup. Miedema, The Delft Sand, Clay and Rock Cutting Model, eq. 5-21 and 5-23: F = ρ·v²·h·w·λ, with λ 0.115 at 10° of blade angle, 0.28 at 20°, 0.75 at 45°, 0.96 at 60° (μ 0.5, φ 32°). It gets its own unit.

## 4. Dirt (*derived*)

- A gap's loose fill is 0.70 g. Of the dry soil a prop carves 4.76·10⁻⁵ reaches it, so a fill needs 14.7 kg carved; 0.58 kg at the adverse bound. A low disc's whole reach on the bottle is under 0.7 kg, once. Wet ground gives none.
- So dirt is not the path inside a minute.

## 5. The throttle held: the hand with the heat's own feedback (*derived*)

The first hand held the current by the duty alone, and it was wrong at 0.80: it said four motors at the stick's duty never fail. `MotorHealth` feeds the heat back, and the hand now does too:

- the magnets lose 0.12 % of their flux a kelvin of the rest's rise, and as much again past their 120 °C (*published*), so Kt and Ke fall and the same duty draws more;
- the copper's resistance rises with its temperature;
- a shorted coil's twelfth of the flux and of the copper is gone.

All four in their runs at the stick's duty (Betaflight's curve 50 / 10, the motors' range from the idle), on the cells' bus as it polarises, warms and empties, the packs at 0.9 of their charge, from 15 °C:

| Stick | Duty | A at once | After 120 s: A, windings | Without the feedback |
|---|---|---|---|---|
| 0.30 | 0.322 | 13.8 | 13.9 A, 38 °C | 37 °C |
| 0.45 | 0.460 | 24.8 | 24.3 A, 66 °C | 62 °C |
| 0.60 | 0.595 | 36.0 | 34.8 A, 113 °C | 99 °C |

**At 0.80 and at full the heat runs away** (a coil shorts where the mean and its drawn margin of 5 to 25 K pass 300 °C; the motor fails where the mean does):

| Stick | Rotors on the bus | A at 1 s / 30 s / at the short | A coil shorts (margin 25 / 5 K) | The motor fails |
|---|---|---|---|---|
| 0.80 | 4 | 50.5 / 47.3 / 56.8 | 106.9 / 112.8 s | 110.1 / 113.4 s |
| | 2 | 54.4 / 53.4 / 61.5 | 69.7 / 73.6 s | 71.9 / 74.2 s |
| | 1 | 56.7 / 57.6 / 65.1 | 54.3 / 57.3 s | 56.2 / 58.1 s |
| 1.00 | 4 | 65.2 / 60.9 / 67.1 | 45.3 / 47.9 s | 47.2 / 48.2 s |
| | 2 | 73.5 / 72.8 / 72.8 | 28.2 / 30.1 s | 29.7 / 30.9 s |
| | 1 | 78.3 / 77.7 / 77.7 | 20.2 / 21.7 s | 21.5 / 22.1 s |

- **The flat lie's window** is the four-rotor rows: 106.9 to 113.4 s at 0.80, 45.3 to 48.2 s at full.
- **The soonest any motor can fail is 21.5 s:** one at full duty, alone on the bus, in its run all the time. That holds at any stick, because the rate loop may give one motor its full duty. It is the tipped lie's lower bound. Its upper bound is the flight's: how long its rotors are out of their runs.
- **How much of its time a rotor must be in its run** for its motor to fail inside 240 s, all four alike at the stick's duty:

| In its run | 100 % | 90 % | 80 % | 70 % | 65 % |
|---|---|---|---|---|---|
| 0.80 | 111 s | 132 s | 162 s | 218 s | never |
| 1.00 | 48 s | 54 s | 63 s | 75 s | 83 s |

- **A cut prop asks little.** At 100 mm of its 127 it takes 38 % of its torque, 31 A at 0.80, and ends the 240 s at 87 °C; at 77 mm 14 %, 15 A and 44 °C (by the blades' ∫r³dr with an even chord, *assumed*).
- **So the tipped lie at 0.80 turns on whether the rotors keep their runs and their blades,** and the count that says "most flights" (D-195) is the spread's: a drone that keeps them in one flight of two gives 19 or more of 24 in 0.33 % of sets of seeds, 18 or more in 1.13 %. **The bar is 19 of 24.**
- **Against the flight** (*flown*, the flat lie at 0.80, one trace): at 100 s the hand has 55.6 A, 9,678 rpm and 254 °C; the flight 55.5 A, 9,681 rpm and 253 °C.

## 6. Flown, on the measured blade and the entry rule (model 140 on 139; 8 seeds a cell from 0x450F on, 24 where it says so)

Held for 120 s at 0.30 to 0.60 and 240 s at 0.80 and full. "Gave up" counts ESCs stopped after their failed starts, of 32 (of 96 on 24 seeds).

### 6.1 The flat lie: 6° off flat on its payload, every prop clear

The same on both rule sets, on the dirt track and on spoil, until a motor has failed. The entry rule moves nothing of it before that either: no blade meets the ground.

| Stick | Flights with a heat failure | First motor | Second | What it does |
|---|---|---|---|---|
| 0.30 / 0.45 / 0.60 | 0 of 8 | hottest winding 41 / 68 / 115 °C | | lies still; no run lost, no ESC gives up |
| 0.80 | 8 of 8 | 109 to 110 s | 109 to 111 s, in 8 | lies still, then tips onto the failed pair; every ESC gives up the rest by 118 s |
| 1.00 | 8 of 8 | 46 to 47 s | 46 to 47 s, in 7 | the same, 30 of the 32 by 62 s |

### 6.2 The tipped lie: 24° over, on its low props

| Ground | Stick | Bluejay 0.19.2, flown | Gave up | Bluejay 0.21 | Gave up |
|---|---|---|---|---|---|
| dirt track | 0.30 | 0 of 8 (hottest 111 °C) | 0 | 0 of 8 (87 °C) | 11 |
| | 0.45 | 0 of 8 (116 °C) | 0 | 0 of 8 (125 °C) | 9 |
| | 0.60 | 0 of 8 (221 °C) | 0 | 1 of 8, at 113 s | 2 |
| | 0.80 | **24 of 24, 53 to 129 s, the middle one 82 s** | 63 of 96 | 4 of 24, 64 to 227 s (the others' hottest 205 °C) | 17 of 96 |
| | 1.00 | **8 of 8, 39 to 57 s, the middle one 41 s** | 19 | 2 of 8, at 76 and 232 s | 3 |
| crater spoil | 0.30 | 0 of 8 (43 °C) | 0 | 0 of 8 (74 °C) | 2 |
| | 0.45 | 0 of 8 (87 °C) | 0 | 0 of 8 (99 °C) | 1 |
| | 0.60 | 0 of 8 (158 °C) | 0 | 0 of 8 (157 °C) | 0 |
| | 0.80 | **8 of 8, 45 to 113 s, the middle one 73 s** | 16 | 2 of 8, at 99 and 190 s | 4 |
| | 1.00 | **8 of 8, 37 to 45 s, the middle one 42 s** | 16 | 7 of 8, 40 to 178 s, the middle one 79 s | 21 |

- **The entry rule made this clearer** (model 139: a slow blade carves on through the soil as its motor turns it, where on 138 the soil held it). On model 138, with the same start, 5 flights of 8 failed a motor at 0.80 on the track, at 33 to 118 s. With `BladeEntry` and `GrooveEnds` off this build flies those 8 again to the tenth of a second, so the rule is the whole of the move.
- **What it visibly does.** On 0.19.2 a rotor the ground stops is back in 0.3 s. The drone tosses from side to side for its first seconds (the last run is lost at 1 s in the middle flight at 0.80, at 7 s at the latest) and then lies and screams, all four rotors in their runs, until a motor fails. No ESC gives a rotor up before that. After it the drone tips onto the failed side, and the ESCs give up those the ground then holds.
- **Why 0.21 does not.** Its lost rotors take 0.76 s to come back. The drone rocks for its first 50 s in the middle flight at 0.80 (over 150 runs lost), and on the track that cuts the rotors' shortest blades to 71 mm in the middle. What then lies there runs light, its windings at 40 to 205 °C. On 0.19.2 the motor that fails still has 100 mm of blade or more at the flight's end in 22 of 24. **Since model 141** (`w27-held-blade.md`) this contrast is gone: the rocking came from held blades that pushed the drone through a free shaft. Without that push 0.21 too fails a motor at 0.80, in 20 of the same 24. The flown start's own answers stand, and the test flies 0.21 as model 139 did.
- **Against the pilot's words** (D-083). On 0.19.2 a held throttle fails a motor in every flight at 0.80 and at full, sooner at full on both grounds, and in none of 48 at 0.60 and below. On 0.21 the track has little order with the throttle (1 of 8 at 0.60, 4 of 24 at 0.80, 2 of 8 at full); spoil has it at full.
- **No tunnel, and no flight rolls upright.**
- **The first failure is never sooner than the hand's 21.5 s** (37 s at the soonest).

**The first 30 s, lost runs, failed starts and ESCs stopped** (the dirt track):

| | 0.30 | 0.45 | 0.60 | 0.80 (24 seeds) | 1.00 |
|---|---|---|---|---|---|
| Model 140, tipped | 155, 0, 0 | 27, 0, 0 | 41, 0, 0 | 334, 0, 0 | 222, 0, 0 |
| Model 139 (0.21), tipped | 331, 32, 10 | 507, 20, 3 | 722, 1, 0 | 2,306, 20, 4 | 787, 2, 0 |
| Model 140, flat | 0, 0, 0 | 0, 0, 0 | 0, 0, 0 | 0, 0, 0 (8 seeds) | 0, 0, 0 |

The first seed alone, the three sticks the old test flew: on 0.21 each rotor loses its run 20 to 25 times and no ESC of the twelve stops one, as the entry rule's review found; on 0.19.2 the four lose 14, 4 and 2 between them, and none is stopped.

### 6.3 One after another, and what brings a given-up ESC back

- **Held, a second motor fails in 1 tipped flight of 32** on the track, and in 1 of 16 on spoil. After the first, the drone lies on the failed side and the ESCs give the others up. **Flat, two go within seconds of each other** (15 of 16 flights on the track).
- **What brings one back** (*published*, the sources): past its failed starts the firmware beeps and returns to its arming (`exit_run_mode_stall_done`, 0.19.2's 4625 to 4631), which waits for ten ticks of zero throttle (`arming_wait`, 4212 to 4216). Only a command whose every bit is zero counts (`t1_int`, 956 to 966). Armed, Betaflight never sends one: its least is the idle, 113 of 2,047. **So the stick at zero brings nothing back. A disarm of 0.304 s does,** and the rotor is at its idle 0.296 s after the next arm. `EscProtectionTests.AGivenUpEscComesBackOnlyByADisarm` holds it on all three rule sets.
- **The throttle cycled as a pilot trying to get free does** (*flown* only: 4 s on, 1 s off, 240 s, tipped; "zero" is the stick down, armed; "re-arm" is 0.6 s disarmed, then armed at zero). Motors failed in each of the 8 flights, and when each goes:

| Ground, stick | Off by | Motors failed a flight | First | Second | Third | Fourth |
|---|---|---|---|---|---|---|
| spoil, 1.00 | zero | 1, 2, 2, 2, 2, 2, 3, 3 | 58 to 111 s | in 7, 74 to 177 s | in 2, 132 to 138 s | |
| | re-arm | 1, 2, 2, 2, 3, 3, 3, 3 | 82 to 147 s | in 7, 83 to 152 s | in 4, 131 to 227 s | |
| spoil, 0.80 | zero | 1, 1, 1, 1, 1, 2, 2, 3 | 128 to 182 s | in 3, 149 to 187 s | in 1, 159 s | |
| | re-arm | 1, 1, 2, 2, 2, 2, 3, 4 | 123 to 191 s | in 6, 137 to 192 s | in 2, 198 to 214 s | in 1, 227 s |
| track, 1.00 | zero | 0, 0, 0, 1, 1, 1, 1, 2 | in 5, 49 to 136 s | in 1, 137 s | | |
| | re-arm | 0, 0, 1, 1, 1, 1, 1, 1 | in 6, 44 to 177 s | | | |
| track, 0.80 | zero | 0, 0, 0, 0, 0, 1, 1, 1 | in 3, 119 to 144 s | | | |
| | re-arm | 0, 1, 1, 1, 1, 1, 1, 1 | in 7, 68 to 212 s | | | |

On spoil the motors go one after another: a motor fails in every flight and two or more in 23 of the 32, the next one 0.2 s to 2 min after the last (9 s in the middle). On the track one fails in 21 of 32 and a second in one. On 0.21 the same cycles fail a motor in 3 flights of 64.

### 6.4 The three old laws set back, and how the picture moved

- **The known-wrong** (model 124's ESC, model 128's dirt, no groove): gaps packed, rotors bound, driven at the commanded duty for good. Two motors or more fail at 0.60 inside 30 s.
- **D-194's figures were two steps stale.** Its Bluejay 0.21 row was flown on model 136, before a blade's pass became a blow on the hub (model 137). Its "before 0.21" row was a scratch variant, 0.21 with a start of 25 and nothing lifted, which no release has: on it the drone lies still with all four turning. The true 0.17.0 to 0.19.2 start lifts its limits after the startup, a restarted rotor meets the soil at speed inside its run's first revolution, and that counts as a failed start. D-195 replaces the table.
- **Not flown: the cargo-off drone.** Its lie differs (flat on its props) and its setup is not built here.

## 7. What the start's generation moves elsewhere

Before is the line at b657f7c9 (model 139, the entry rule on the measured blade, Bluejay 0.21); after is this unit (model 140). With `esc_disarm` set back to `bluejay` the flights below are the line's: every line of `fb --golden`, and the 360 grazes and 200 hard hits (100 on the pilot's drone, 100 on the skids' on BLHeli_S) hashed over every step.

**The start** (*derived*, and flown within 1 ms by `EscProtectionTests`):

| | Before | After |
|---|---|---|
| The arm to the idle | 0.763 s | 0.296 s |
| A lost rotor back in its run | 0.75 to 0.79 s | 0.28 to 0.33 s |
| A held prop | 5.1 A, three tries, given up at 4.91 s | 25.7 A and 26.6 ms at its command each try, four tries, given up at 6.55 s |
| A held prop at the idle's command | 5.1 A | 14.4, 19.5, 24.7 and 25.7 A |

**Strikes a pilot expects to break a blade** (`fb --strike-rates 40`: 40 seeds a cell at 3, 6 and 10 m/s):

| Target | A blade broke, before | After | A prop lost, before | After | Flew on, before | After |
|---|---|---|---|---|---|---|
| masonry wall | 40, 40, 40 | the same | 3, 0, 40 | the same | 0, 0, 0 | the same |
| steel pole, 80 mm | 40, 40, 40 | the same | 1, 1, 14 | 1, 1, 12 | 30, 0, 0 | 31, 0, 0 |
| timber branch, 30 mm | 40, 40, 40 | the same | 3, 0, 4 | 1, 0, 3 | 1, 14, 8 | **30**, 15, 9 |
| dry crust, a 20° descent | 2, 35, 40 | 1, **20**, **19** | 0, 2, 5 | 0, 0, 2 | 35, 6, 2 | 36, **28**, **20** |

- A rotor the branch or the ground stops is back in 0.3 s for 0.76, and what follows the first stop moves: far more drones fly on after a branch at 3 m/s and after the ground at 6 and 10. On the wall, the pole and the branch every flight breaks a blade, before and after; on dry crust about half as many do (*flown* only).

**The grazes along the wall** (the 360 of `fb --damage 40`, begun flying: 1, 2 and 4 m/s at 1, 3 and 5 mm, 40 seeds each):

| | Before | After |
|---|---|---|
| Runs lost, starts failed, ESCs stopped | 594, 470, 141 | 632, 337, 61 |
| Jams in soil, on a face | 475, 1,334 | 855, 4,097 |
| Flights that crash | 57 | 43 |
| Props lost | 10 | 15 |
| Tunnels | 0 | 0 |

- **The 130 flights that lose a run move, and no other:** 230 of the 360 are the line's bit for bit.
- A jam on a face is mostly a stopped rotor whose motor tries it again (`w27-strikes.md` section 7). The start now has six times the moment, so it tries the wall sooner and oftener, and the jams triple. Fewer ESCs give up and fewer drones come down.

- **The tipped landings** (the throttle cut or disarmed at the touch): none of their 34 lines moves. No start is in them.
- **A prop on the roof rack, armed at the idle** (D-082's case): it strikes on 2 seeds of 20, before and after. No count moves.
- **The scripted landings** (`fb --landing`): the powered ones arm from rest, so their approach moves with the start (the touch on the coil at 0.198 m/s down for 0.201) and 36 of its 85 lines move with it. The entry rule moves none of them: 139 reads as 138 did. Disarmed at the touch on the coil the drone reaches 20° in 0.690 s for 0.782 s; the disarmed column's lateral thresholds shift (5°: 2.127 m/s for 2.120; 15°: none inside the grid for 1.243). Its failing rows, the line's own, are 4 for 7.

**A hard wall hit** (100 seeds, armed in the air beside the wall), with the motors drawn and as the entry rule's review flew it, none drawn:

| | Drawn, before | After | None drawn, before | After |
|---|---|---|---|---|
| Runs lost, starts failed, ESCs stopped | 484, 162, 2 | 618, 140, 0 | 563, 157, 1 | 522, 311, 0 |
| Jams in soil, on a face | 165, 2,155 | 30, 7,680 | 141, 2,328 | 0, 7,603 |
| Flights with a crash event (over 50 g) | 60 | 56 | 74 | 22 |
| Flights still flying at the end | | | 15 | 0 |
| Props lost | 19 in 18 flights | 42 in 36 | 22 in 21 | 18 in 16 |
| Flights with a tunnel (the line's known fault, not the strikes') | 2 | 1 | 7 | 2 |

**Fewer crash events are not more survivals** (the unit's review, none drawn). On 0.21 all 100 fall for 0.48 s and hit the ground at 4.64 m/s before their motors start; on this start they first touch the wall at 0.42 m/s, 2.2 m up. So the two columns are not the same hit. After it none of the 100 ends flying (15 before): 78 come down under the event's 50 g, and all 100 end with the leading motor bound by strike damage. On the same approach, with the rules switched just before the wall, the crash events are 22 on this start, 15 on 0.21 and 21 on BLHeli_S.

The same 100 on the skids' drone, which flies BLHeli_S, do not move a bit: 2,718 jams, 32 crashes, 97 props lost.

**The reference flights** (`fb --golden`; the current pins are held for their re-record, `w26-contact-step` 1.12):

| Flight | Arms from rest, or loses a run? | Before (139's are 138's) | After |
|---|---|---|---|
| powered, rain | no: begun flying, no run lost | 0x059A54E2D489C89A, 0x5DA3FC002109013E | the same |
| tumble, free body | no rotor | 0xAB0D6A6C3F80F064, 0x50ED4B05A5D02F20 | the same |
| contact | arms on the ground | 0x205D002A75B18139 | 0x9AFF9E965D4339DD; 2 impacts and its end 0.1996 m up, both ways |
| range | arms on the ground | 0x033025A2D7FCF2C0 | 0xDC0D1AB5B7D94D35; 5 impacts and its end 0.2074 m up, both ways |
| tether | arms on the ground | 0xE6C778E4F819BBDE | 0x083DA2AB117132CE; 7.196 m paid out for 6.464, 18 nodes for 11; one step past its solves' budget both ways |
| the 62 other lines (the kept audits, each over an older record on the firmware its model flew) | | | the same, every hash |

**The session's flight** (`SessionTests.AFlightIsTheSameInUnityAndHeadless`, the headless twin in `tools/inputtests`): 0x6E135FE91FDE2F35 to 0x60BC9DDE85660295. With `esc_disarm` set back it is the line's own flight. The stick is up at the arm and the motors are at their idle 0.3 s after it, where the line's took 0.76 s, so the drone leaves the straw sooner. Unity's Mono run is owed.

**The header pins:** all nine move at the model number (the flight entry) and at `drone.json`'s hash (the drone's entry and the internals'); the eight with rotors also at the propulsion and ESC entries, and they gain entry 61, 5 bytes. The contacts entry, two bytes longer, is model 139's. `EntryTests.AnOlderHeaderReadsBothOff` cuts entry 61 for the older logs it builds, and holds model 138's header to the byte but for the four entries this start rewrote.

**Tests restated with the start.** Each was pinned to Bluejay 0.21's 5 of 255:

| Test | Before | After |
|---|---|---|
| `BladeRestSoilTests.AStartCannotTurnAPropOnItsTips` | held by 0.040 N·m, three tries, under 20 °C | 0.138 N·m in the first try by hand (flown 0.146 and 0.132), four tries, 22.1 and 20.8 °C under the hand's 24.8; not a degree turned |
| `PropDamageTests.AStalledMotorDrawsTheLowRpmLimit` | 5.1 A at the most | 23.5 A in the mean and 24.8 at the most (the start's 25.7 A on the loaded bus), no sample of 109 in a kick; 0.21's 5.1 A kept as a row; the unprotected stall 99.7 A |
| `FlyingStartTests`, the known-wrong armed at rest | 2.76 m lower at 0.75 s | 0.43 m lower at 0.3 s (g·t²/2 = 0.44 m) |
| `GrooveTests.OnThePilotsEscAJammedPassStaysOwed` | the start pays 0.041 J of the 0.492 J left | it pays 0.147 J of it, under its moment's share (0.258 of 0.4 N·m); the pass set back meets 3.348 cm³ = 6.711 × (1 − 9.05 / 31.44) × (1 − 0.147 / 0.492) |
| `HeatTests.ADustyFlightReplaysBitForBitAndAllocatesNothing` | four gaps fill | the two low rotors' gaps fill and the high two take no dust; every full gap is logged once |
| `HeatTests.ArmedFromRestOnItsBackTheBlockedRotorsAreTriedStoppedAndStayCold` | given up 4.2 s from the arm after three tries, within 1 K of the air | four tries, 24 °C, and at the hand's 6.55 s at the latest from the arm or from the run it lost: the low rotors run free for 0.4 s, lose it 0.52 s from the arm as the drone settles onto them, and are given up at 7.0 and 7.1 s |
| `FlightLogTests.AFormat77LogStillReads`, `AFormat78LogStillReads` | | both logs fly 0.21's start, as every log of those formats did: with the file's they would carry entry 61, which none had |
| `EntryTests.ADrivenRotorTheSoilHoldsIsJammedOnce` | | the test takes a rotor that has run as free, as the requirement has it. On this start one of its 16 grazes runs, is stopped blow by blow on a hard face and then by the soil: a new stay, one jam, which the test read as a second of the old one. The sim's law does not move; logging every stop still fails it, by 227 |
| `GoldenFlightTests.WithoutTheGrooveEachGoldenIsModel130s`, `WithModel126sBladeEachGoldenIsTheLines` | | both of each pair fly 0.21's start, which their models flew |

**The pilot's rows:**

- **P27** ("the props don't break") and **the wall touch:** the breaks are the strike laws', and their counts on the wall and the pole do not move. What moves is after the break: a stopped rotor is back sooner, so a light touch is flown out more often (the branch, the dry crust at 6 m/s) and a rotor on a wall jams more and loses more props on a hard hit.
- **P47** ("motors overheat … pretty soon they get out of order, or one by one"): section 6.
- **P48** ("a blade break feels too forgiving"): the thrust a broken blade leaves is `DamagedRotor`'s and does not move. But more flights survive a branch or dry ground than on 0.21, which goes the other way from the pilot's words. That is this start's own, on the assumed release, and is for the gate to see.

## 8. Assumptions, and what is not built

- **Assumed: the firmware's release.** It is the one value that decides the tipped lie (D-195). The pilot's answer stands: unknown to them.
- **Assumed: the release's default startup power** (1025 and 1100 in the configurator's terms), the bottle on top (Ø80 mm, D-050).
- **Flown only, no hand:** how long a tipped drone's rotors are out of their runs, and so when its motors fail after the soonest 21.5 s; the cycled throttle.
- **Not flown: the cargo-off drone.**
- **Not built: Bluejay 0.10 to 0.16.3's initial run** (`Pwm_Limit` climbing from 25, and no lift) **and 0.20.0's start.** A rotor stuck at full command burns a coil in about half a second on 0.20.0 (`w27-strikes.md` §6).
- **Not built: the start's minimum command** (51 of 2,047, under the controller's idle of 113), and BLHeli_S's own boost.
- **Not built: the ESC board's heat.** At full throttle it is due at about 41 s (D-183, assumed FETs), about when the first motor goes. On the real kit the board may go first.
- **Not built: a held blade's give** (about 2.4° a N·m at the hub), which could carry a held rotor across a zero cross under the lifted commutations' 1 to 2 N·m, and the firmware's demag path.
- **The motor's rest is one node,** so the times are upper bounds, by up to 2 times (D-184).
- **The rate loop decides which motor heats.** With the sticks centred and the drone held by the ground, its I terms wind up and one side is driven to 0.9 and more of duty at stick 0.80. That is Betaflight's law as built; airmode is off (D-086).

## 9. Sources and proof

- **Sources:** `bird-sanctuary/bluejay` at v0.14, v0.15, v0.16.3, v0.17.0, v0.18.2, v0.19.0, v0.19.2, v0.20.0 and v0.21.0; `bitdump/BLHeli`, `BLHeli_S SiLabs/BLHeli_S.asm` 16.7; Bluejay's release notes for 0.21.0 ("max startup power has been ignored"; "prevent damage to motors/ESCs in cases where the motors are stuck") and its setup guide; Miedema, The Delft Sand, Clay and Rock Cutting Model.
- **Tests:** `EscProtectionTests` (the third rule set's staircase, its held rotor, its counts, its free start, what brings a given-up ESC back), `EscCatchTests` (the bench on the file's firmware; the run's first limit by rule set), `HeatTests.UpsideDownFlatOnItsPayloadTheMotorsFailByHeatOnlyAtHighThrottle`, `UpsideDownTippedOnItsPropsAMotorFailsByHeatOnlyAtHighThrottle`, `ArmedFromRestOnItsBackTheBlockedRotorsAreTriedStoppedAndStayCold`, `TheUpturnedMotorsReplayBitForBitAndAllocateNothing`, `FlightLogTests.TheHeaderCarriesTheEscsFirmware`, `GoldenFlightTests.WithBluejay021sStartEachGoldenIsTheLines` (the reference flights' audit), `LogHeaderPinTests`, and those restated in section 7.
- **Known-wrong:** `esc_disarm: bluejay` (`GoldenFlights.WithBluejay021`) flies the line bit for bit and fails the tipped lie's count at 0.80 (4 of 24); the three old laws by `edit:` in the same test.
