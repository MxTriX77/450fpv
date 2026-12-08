# Design: w26-pid-wobble

Numbers are labelled **pilot / measured / published / derived / assumed**. Every "derived" here is a hand calculation from the sim's own parameters, made with no tool running (the CPU was held for other work). They are good to about ±1 dB and ±3°. Task 1.1 computes them from the code; where the two disagree, the hand sum is corrected in this file with the cause named, and nothing is tuned.

Model, header-tag and decision numbers are `TBD` (the orchestrator assigns them, D-072).

## 0. The answer

- **The mechanism.** The PID wobble is the roll rate loop ringing at its own phase crossover. On the builder's PIDs and heavy filters the loop is stable but lightly damped: in a 1 kg hover it crosses unity gain at 6.5 Hz with 24° of phase margin, reaches −180° at 10.8 Hz with 5.8 dB of gain margin, and amplifies a disturbance 2.9 times at 7.9 Hz (derived; the bench, task 1.1: 6.6 Hz, 23°, 10.7 Hz, 5.5 dB, 3.1 at 7.8 Hz, and a flown ring-down at 7.3 Hz losing four fifths of each swing a cycle, a damping ratio of 0.25). Nothing structural, no limit cycle of the ESC and no sensor noise is needed to explain it.
- **Why "sometimes".** The margin is not fixed. It falls with lighter cargo, a fuller pack and high static thrust, and Betaflight's own anti-gravity cuts it for about 0.1 s after a brisk throttle move. It rises with cargo, a used pack and low throttle. As flown: 3.3 dB at full throttle with 0.8 kg, 8.3 dB in a 3 kg hover, 9.3 dB in a descent (derived, §4).
- **Frequency and size.** 9–11 Hz, roll first. As built the hover's wobble is 0.036° RMS at 7.9 Hz (derived; the sim measures 0.042° above 4 Hz, D-106), under the visible line of 0.088°. In a full punch with 0.8 kg and a full pack it reaches about 0.10° RMS, at the line. *Corrected* (flown, tasks 1.4 and 1.6a; causes in §8): the punch is 0.078° on the median seed and 0.108° on the builder's loop, with roll leading pitch by about 1.4, not 1.5. The light hover is 0.046° in 6–14 Hz at 0.8 kg, and 0.056° on the builder's loop.
- **What the sim lacks.** Not a mechanism: the loop is built, Betaflight line for line. It lacks the loop gain of the aircraft the tune was made on. The builder's batch ran on 8S; the same numbers on the sim's 6S 900 KV drive give 2.6 dB less gain at the same mixer throttle (derived, §6; 1.9 dB of margin in a hover, where the 8S drive sits at a lower throttle, measured). On its own bus the builder's loop has 3.4–3.7 dB of margin in a light hover and under 1 dB in a hard punch-out (the bench), where anti-gravity takes the rest: bursts of 0.1–0.5° at 9–10 Hz. It also lacks the sensor (1.2° of phase at 10 Hz), the loop's margins as a measured, tested quantity, and the PID terms in the log.
- **Why it reads differently from propwash.** It is one axis, regular, and it turns the picture about its centre: through the line-by-line read a 10 Hz roll of amplitude A twists a field's first row against its last by 1.09 A while the centre stays put. The propwash in a descent is 4–6 Hz, irregular and on every axis, so the whole picture bobs. The punch-out shake is the same loop mode as the wobble, driven by the wash: "a little bit like propwash … but somehow different" (§8).

## 1. The loop as built

Read on `physics-integration-2--w26-close` at `8d12d47e` (model 112).

| Piece | What it is | Label |
|---|---|---|
| Gyro | the rigid body's rate plus the frame's elastic turn, ramped from the last step's value over the four loops, clipped at ±2000 °/s (`FlightCore.Propel`) | derived: the ramp is a 0.75 ms lag; the sub-steps' thrust is taken at their ends, a 0.125 ms lead; 0.63 ms net |
| Gyro filters, 4 kHz | LPF2 biquad 90 Hz on the two 8 kHz samples; RPM notches, 3 harmonics × 4 motors, Q 5, from 50 Hz with a 50 Hz fade; notch 50 Hz (cutoff 35, Q 1.37); LPF1 biquad 35–90 Hz with the throttle; 3 dynamic notches, Q 5, 60–200 Hz | pilot (fc-profiles §1), published (Betaflight 4.5 defaults) |
| D-term filters | notch 60 Hz (cutoff 45, Q 1.71); LPF1 biquad 35–80 Hz with the throttle; LPF2 biquad 80 Hz | pilot |
| PID, Betaflight's scaling | roll P 65, I 20, D 70, D min 60; pitch 60, 20, 65, 60; yaw 45, 30 × 2.5, 0. So K_p 2.082 / 1.922 / 1.441 units per °/s, K_i 4.89 / 4.89 / 18.33 per °, K_d 0.0370 / 0.0344 per °/s², 0.0317 for both at D min | pilot, published |
| TPA | on D only: D × (1 − (throttle − 0.35)) above 35 % throttle; 0.90 at a 45 % hover, 0.35 at full | published |
| D min | gyro gain 0.00008 × 37 / 35 per °/s²: full D needs 11 800 °/s² of D-term input. A 10 Hz wobble of 10 °/s raises D by 0.4 % | published; derived |
| Anti-gravity | the throttle's filtered rate D_f (PT2 at 5 Hz; × (1 − throttle)², and × (1 − throttle)/2 when rising); P × (1 + 0.272 D_f), K_i + 27.2 D_f | published (`pid.c` `pidUpdateAntiGravityThrottleFilter`, `pid.h` 0.34 and 0.0034, gain 80) |
| Mixer | PID sum / 1000 onto the DShot range from the 5.5 % idle: 0.945e-3 of duty a unit. Airmode off: below half throttle the mix is scaled by 0.5 + throttle | published; pilot (D-086) |
| ESC | a first-order lag of 0.4 ms, no slew, no current limit | derived, published (drone.json) |
| Motor and prop | K_e 0.010610 V·s/rad (900 KV), R 0.11 Ω, I_0 1.4 A, J 6.0e-5 kg·m², k_T 1.40e-5, κ 0.0144 m; hub lever 0.1598 m | published, derived (drone.json) |
| Packs | two 6S2P in parallel, 12 mΩ a cell: 18 mΩ at the bus | assumed (B3 replaces it) |
| Body | 1 kHz semi-implicit step with the sub-steps' mean thrust | — |
| Airframe modes | arms as cantilevers, E 55 GPa, k 12.7 kN/m, tip 0.140 kg, ζ 0.02; payload and coil mounts 30 kN/m, ζ 0.1 | assumed (LA-005, LA-012, LA-033) |
| Camera | rides the frame: the body's attitude times the frame's elastic turn, read from the 1 kHz pose history one PAL line at a time (`RollingShutter`) | derived (p7e-camera-feel) |

## 2. The plant, linearised

Per rotor about a trim speed ω₀ on a bus at V (a roll or pitch command moves two rotors up and two down, so the bus does not move):

- motor: J·δω̇ = (K_e·V/R)·δd − a·δω, a = K_e²/R + ∂Q/∂ω, so δω/δd = K_m/(τ_m s + 1), τ_m = J/a, K_m = K_e·V/(R·a)
- static: ∂Q/∂ω = 2κk_Tω₀, ∂T/∂ω = 2k_Tω₀; in a cruise at inflow ratio J: ∂T/∂ω = k_Tω₀(2f_T − J·f_T′), ∂Q/∂ω = κk_Tω₀(2f_Q − J·f_Q′) from the props' table
- roll acceleration per PID unit: k_α = 4·L·(∂T/∂ω)·K_m·g_d / I_roll, g_d = 0.945e-3 × (0.5 + throttle below half throttle, else 1)
- G(s) = k_α/s · 1/(τ_m s + 1) · 1/(τ_esc s + 1) · e^(−s·T_d), T_d = 0.63 ms today

Well above the motor's corner (3.7 Hz) the gain is k_α/(τ_m s²) and K_m/τ_m = K_e·V/(R·J): **at the crossover the loop gain goes as the bus voltage over the rotor's inertia, and with the rotor speed through ∂T/∂ω.**

Take-off loadouts (the coil full; hand sums of drone.json's parts; derived):

| Cargo | All up | I roll / pitch / yaw, kg·m² | Hover, rad/s (rpm) | Bus, V | Mixer throttle, hand (sim) | τ_m | k_α roll / pitch, °/s² a unit |
|---|---|---|---|---|---|---|---|
| 0.8 kg | 4.758 kg | 0.0441 / 0.0472 / 0.0578 | 913 (8720) | 24.62 | 44.0 % (44.2) | 43.1 ms | 32.2 / 30.1 |
| 1 kg | 4.958 kg | 0.0464 / 0.0504 / 0.0590 | 932 (8900) | 24.58 | 45.2 % (45.5) | 42.9 ms | 31.4 / 28.9 |
| 2 kg | 5.958 kg | 0.0578 / 0.0682 / 0.0671 | 1020 (9740) | 24.38 | 51.3 % (51.5) | 41.9 ms | 28.1 / 23.8 |
| 3 kg | 6.958 kg | 0.0688 / 0.0882 / 0.0785 | 1101 (10 510) | 24.16 | 57.1 % (57.4) | 40.9 ms | 24.8 / 19.3 |

The mixer throttles agree with `LiftoffTests`' (fc-profiles §2d) within 0.3 point, and τ_m with rate-tracking.md's 42.7 ms.

Other states, 0.8 kg (derived):

| State | Throttle | ω₀ | Bus | τ_m | Thrust per unit duty | Against the hover |
|---|---|---|---|---|---|---|
| Descent | 25 % | 599 rad/s | 25.0 V | 47.3 ms | 31.5 N, and × 0.75 in the mixer | × 0.58 |
| Hover | 44 % | 913 rad/s | 24.6 V | 43.1 ms | 43.6 N, × 0.94 in the mixer | 1 |
| Cruise, 20 m/s, flown: tilted 22°, 7.6 m/s through the discs | 47 % | 956 rad/s (925–987) | 24.4 V | | | the gain margin 0.4 dB under the hover's |
| Static, 75 % (a climb, an acceleration) | 75 % | 1319 rad/s | 23.3 V | 38.6 ms | 54.2 N | × 1.32 |
| Static, full | 100 % | 1549 rad/s | 21.8 V | 36.0 ms | 56.3 N | × 1.37 |

The cruise row is the bench's flown trim (task 1.1, measured: SimPilot holds 20 m/s for 40 s, the last 5 s averaged). *Corrected:* the first hand row took 12 m/s through the discs, a 37° tilt. The sim's airframe holds 20 m/s at 22°, as clip P's flight state does (22.7°, `wind.md`), so the rotors turn slower and the mixer sits at 47 %, not 67 %. The margin lands where §4 put it.

## 3. The controller at a frequency

C(jω) on the gyro: K_p·F_g + K_i·F_g/(jω) + K_d·tpa·dmin·jω·F_g·F_d. Phase lags at 10 Hz in the 1 kg hover (LPF1 at 66.7 Hz, the D term's at 60.9 Hz; derived):

| Path | Lags | Sum |
|---|---|---|
| Gyro, F_g | LPF2 9.0°, notch 8.6°, LPF1 12.2°, RPM notches 5.7°, dynamic notches 2.9° (at their start positions, 83 / 130 / 177 Hz) | 38.5° |
| D term on top, F_d | notch 5.7°, LPF1 13.4°, LPF2 10.2° | 29.3° |
| Plant | body 90°, motor 69.6°, ESC 1.4°, the ramp 2.3° | 163.3° |

So at 10 Hz the D term leads the rate by 22°, not 90°: the builder's filters spend three quarters of its lead. C = 3.26 units per °/s at −11.9°, G = 0.174 °/s a unit at −163.3°, L = 0.57 at −175.3°.

## 4. The map

Roll, the builder's numbers on the 6S drive, a full pack, D min at rest, dynamic notches at their start positions (derived; ±1 dB, ±3°):

| State | Cargo | Gain crossover | Phase margin | Phase crossover | Gain margin | Peak of 1/(1 + L) |
|---|---|---|---|---|---|---|
| Descent, 25 % throttle | 0.8 kg | 4.3 Hz | 33° | 9.7 Hz | 9.3 dB | 2.1 at 5.5 Hz |
| Hover | 3 kg | 5.5 Hz | 30° | 11.0 Hz | 8.3 dB | 2.4 at 7 Hz |
| Hover | 2 kg | 6.0 Hz | 27° | 10.9 Hz | 6.9 dB | 2.6 |
| Hover | 1 kg | 6.5 Hz | 24° | 10.8 Hz | 5.8 dB | 2.9 at 7.9 Hz |
| Hover | 0.8 kg | 6.6 Hz | 24° | 10.8 Hz | 5.6 dB | 3.0 |
| Cruise, 20 m/s | 0.8 kg | 7.0 Hz | 22° | 11.2 Hz | 5.3 dB | 3.3 |
| Static, 75 % | 0.8 kg | 7.9 Hz | 15° | 10.9 Hz | 4.0 dB | 4.5 at 9 Hz |
| Static, full | 0.8 kg | 7.9 Hz | 10° | 10.0 Hz | 3.3 dB | 5.3 at 8.6 Hz |
| Static, full | 1 / 2 / 3 kg | | | | 3.7 / 5.6 / 7.1 dB | |

- **Pitch** is the same loop with less: 5.9 Hz, 29°, 11.0 Hz and 7.1 dB in the 1 kg hover; 11 dB at 3 kg. Its inertia grows faster with cargo and its P is lower.
- **Yaw** (no D, I × 2.5, the rotors' spin-up reaction a lead from 1.0 Hz): 1.5 Hz, 63°, 19 Hz, 21 dB. Not a candidate.
- **No state is unstable.** The loop also has no lower gain margin to lose: with the gain cut to a third (3 kg, a used pack, a descent) the crossover falls to 2.3 Hz with 49° of margin.
- **Checks against the sim** (four measurements the hand map was not fitted to):
  - the roll step overshoots 34 % (*corrected* by 1.6a: 31.3 % on model 113; the 34 % is the test's comment, an older model's) and swings back 40–55 % (measured, `PropulsionTests`, rate-tracking §2.1): read as a half cycle's decay, a damping ratio of 0.19–0.28. The closed loop's pole, continued off the axis from the map (`LoopScenario.Pole`), is −11.8 ± j45.7 /s: 7.3 Hz at a damping ratio of 0.25, each swing 0.20 of the one a cycle before. The flown ring-down gives 7.34 Hz and 0.19–0.20 (task 1.1, measured). *Corrected:* this line first read the damping ratio as one over twice the peak of 1/(1 + L), 0.13–0.17. That rule is the closed-loop peak of a second-order loop, not the sensitivity peak of a loop with lag: it has a third of each swing surviving a cycle (0.36) where a fifth does. The peak of 1/(1 + L) stays what it is, the disturbance's gain
  - after the stick is centred the rate is inside 10 % in about 0.2–0.3 s (measured, rate-tracking §2.1): a swing of 55 % dying at the pole's 11.8 /s is under 10 % 0.15 s later, with the first swing's rise and the setpoint's smoothing before it
  - without the filters the step overshoots 10 % (measured, rate-tracking §3): the map gives 54° of phase margin there
  - the hover's roll above 4 Hz is 0.042° (measured, D-106) against 0.036° from §8's sum
- **The bench** (task 1.1, `flightbench --loop`, measured; the print in `docs/reference-notes/loop-margins.md`), roll's gain margin: descent 9.07 dB; hover 3 / 2 / 1 / 0.8 kg 8.02 / 6.74 / 5.54 / 5.30 dB; cruise 4.88 dB; static 75 % 3.62 dB; full 2.79 dB, and 3.23 / 5.13 / 6.65 dB at 1 / 2 / 3 kg. The 1 kg hover: 6.60 Hz, 23.1°, 10.69 Hz, 5.54 dB, a peak of 3.08 at 7.80 Hz; pitch 6.85 dB, yaw 20.35 dB. Every number is inside its band, and each is 0.2–0.5 dB under the hand's. At 10 Hz the bench's plant has 1.4 % more gain and 0.6° more lag than the hand's (L 0.576 at −176.0° against 0.568 at −175.4°), which moves the phase crossover 0.1 Hz lower, where |L| is higher. The hand leaves out the props' table slopes, the sub-steps' exact timing and the full inertia tensor (not decomposed). `tools/flightbench/handcalc/loop_margins.py`, these sums as a script, reproduces the hand's table within 0.2 dB

## 5. What moves the margin

| Factor | Its size | Gain margin, dB | Label |
|---|---|---|---|
| Cargo 3 → 2 → 1 → 0.8 kg, hover | roll inertia 0.0688 → 0.0441 against a slower rotor | 8.3 → 6.9 → 5.8 → 5.6 | derived |
| Static thrust, hover → 75 % → full | ∂T/∂ω with ω₀, less the sag; TPA takes D to 0.60 and 0.35 | 5.6 → 4.0 → 3.3 | derived |
| A fast cruise | flown at 22° of tilt, 7.6 m/s through the discs (§2) | 5.3; the bench 4.9 | derived; measured |
| A descent | 0.58 of the hover's gain, the airmode-off mixer included | 9.3 | derived |
| The pack, full → 50 % → 20 % | the bus 24.6 → 21.7 → 20.5 V | +1.1, +1.6 | derived (the assumed OCV; B3) |
| Cold air, −15 °C | ρ +11.6 %, the rotor 5 % slower, the cold winding and magnets: +3.7 % on a warm pack, 0 on a cold one | −0.3 to 0 | derived (B2 flies it) |
| Anti-gravity, a punch 0.2 → 0.9 in 80 ms | D_f peaks near 0.7: P × 1.19, K_i × 4.9 for about 0.1 s | about −2.5 while it lasts (1.1 of gain, 8° of phase); the bench −2.2 (3.3 dB, 10° of phase margin at the peak) | derived; measured |
| Anti-gravity, a chop 0.7 → 0.3 in 60 ms | D_f near 1.5: P × 1.42, K_i × 9.5 for about 0.15 s | **−6.7 at the boost's peak: −1.2 dB and −2° of phase margin, past the boundary** for that tenth of a second. *Corrected* from −4 to −5: the I boost's lag pulls the phase crossover from 10.7 Hz down to 7.0 Hz, beside the gain crossover, where the hand kept it near 10 Hz | measured (task 1.1) |
| D min | 0.4 % at a 10 °/s wobble | 0 | derived |
| Dynamic notches at 60 Hz, not at their start | 2.8° more lag at 10 Hz | −0.45; where a full build's 8 s hover leaves them (67 / 84 / 91 Hz), −0.27 | derived; measured |
| The sensor's chain in place of the ramp | 0.35 ms more: 1.2° at 10 Hz | −0.2 | derived (§10) |
| The rotor inertia, ±30 % | the gain at the crossover as 1/J (∓2.3 to 3.1 dB) against the motor's lag (±5–8° at 10 Hz) | −1.6 / +1.2: a lighter rotor has less. *Corrected* from about ∓1, the hand's net of the two by eye | measured (task 1.1; drone.json's own band) |
| The winding at 0.085 Ω (the other published bench) | the gain at the crossover as 1/R, × 1.29; τ_m 35 ms, 4° less lag | about −1.2; the bench −1.35 | derived; measured |
| The prop at k_T 1.55–1.69e-5 (the bench's own, LA-001) | ∂T/∂ω at the hover as √k_T: +5 to +10 % | −0.4 to −0.8 | derived |
| The builder's bus, 8S, for the same numbers | × 1.34 in the thrust a unit of duty; in a hover the 8S drive sits at a 36 % mixer throttle against 45 %, where the airmode-off mixer takes × 0.91 back and TPA leaves D at 0.99 against 0.90 | **−1.9 to −2.4 in a hover** (0.8–3 kg), −3.1 at 75 % (the 8S rotor turns 1532 rad/s against 1319), −2.6 at full. *Corrected* from −2.6 everywhere | measured (task 1.1); the hand script agrees |
| Airmode on, as the builder's configs have it, at a 45 % hover | × 1.05 | −0.4 | derived |

**The plant's own bands are as large as the bus.** R (0.085–0.127 Ω over the two published benches), J (±30 %) and k_T (1.40–1.69e-5) together move every margin of §4 by about ±2 dB. So "no state is unstable" holds at the nominal drone.json and is within one band of not holding in a full punch. A2's bench rows (rpm, thrust and current by throttle) pin R and k_T; no inertia is published for the class's prop.

Anti-gravity's wobble is known to its authors: the 4.3 tuning notes warn of "significant P and I wobble during throttle chops" at high gains (published). Here its I boost is the same absolute 27.2·D_f on a K_i of 4.89, where Betaflight's default I of 80 makes 19.6, so it is four times as large in proportion. The bench agrees: a hard chop is the one boost that takes the light hover past the boundary as flown on 6S, for its tenth of a second.

## 6. The builder's bus

fc-profiles §1: the PIDs come from an OTU batch on **8S** (33.6–33.8 V full). The sim's drone is 6S with 900 KV motors (D-066).

- **The batch's motors.** Its idle test turned 1186–1214 rpm at a 5 % command. The back-EMF cannot pass the 1.69 V applied, so K_v ≥ 712 rpm/V; with the DC model's own losses (1.2–1.4 A, 0.12 Ω) it is about 800 (derived). These are not 8S-matched 675 KV motors.
- **The gain.** At the crossover the loop gain goes as K_e·V/(R·J). The winding's share of R goes as K_e², the ESC's and the leads' share does not, so the ratio barely depends on K_v: 1.34 at 900 KV, 1.36 at 800 and at 750, 1.35 at 675, on a hover-loaded bus of 33.0 V against 24.6 V (derived). **The same numbers make 2.6 dB more loop gain on the builder's aircraft than on the sim's, at the same mixer throttle.** The motor is also a little faster there (39 ms at 800 KV). *Corrected* (the bench, measured): in a hover the 8S drive sits at a lower throttle (36 % against 45 % at 1 kg), where the airmode-off mixer takes × 0.91 back and TPA leaves more D, so the hover's margin is 1.9 dB lower, not 2.6; at 75 % the 8S rotor turns faster and it is 3.1 dB lower.
- **The builder's loop on its own bus** (the bench, measured: the 8S fixture flying the builder's numbers, and the 6S drive flying them × 1.34. *Corrected* from the map less 2.6 dB, which is the × 1.34 column alone):

| State | Cargo | As flown on 6S | × 1.34 on 6S | On the 8S fixture | Peak on the fixture |
|---|---|---|---|---|---|
| Hover | 3 / 2 / 1 / 0.8 kg | 8.0 / 6.7 / 5.5 / 5.3 dB | 5.5 / 4.2 / 3.0 / 2.8 dB | 5.6 / 4.8 / 3.7 / 3.4 dB | 2.9 to 4.2 |
| Cruise, 20 m/s | 0.8 kg | 4.9 dB | 2.3 dB | 3.0 dB | 4.7 |
| Static, 75 % | 0.8 kg | 3.6 dB | 1.1 dB | 0.6 dB | 26 |
| Static, full | 0.8 / 1 / 2 / 3 kg | 2.8 / 3.2 / 5.1 / 6.7 dB | 0.3 / 0.7 / 2.6 / 4.1 dB | 0.2 / 0.6 / 2.5 / 4.0 dB | 109 at 0.8 kg |

With anti-gravity's 2.5 dB in the first tenth of a second of a punch, the light, fresh drone is past the boundary there. That window is about one cycle of the mode: a push that starts the ringing, after which the thin margin keeps it going. That is a wobble that comes "sometimes": on a light load and a fresh pack when the throttle goes up hard, and not with 2–3 kg or in gentle flight. A hard chop does it even as flown on 6S (§5).

- **Is the tune as flown on 6S the right input? No.** A set of PID numbers means nothing apart from its plant. PHB-03's check ("the builder's PIDs give a stable, well-damped loop": a check that the plant is realistic) passes today partly because the plant has a quarter less gain than the one the numbers were set on. The right input is the builder's loop: the numbers times the loaded bus ratio, 33.0 / 24.6 = 1.34. The bench refines it: × 1.34 matches the fixture at full throttle within 0.1 dB, is 0.65 dB hotter in a hover and 0.5 dB cooler at 75 %; the hover alone would take × 1.24. FpvPrep's own step is 10 %, three steps are 1.33, and the pilot's fleet already holds the set at × 1.2 (rate-tracking §4b, "OTU10": roll 45 ms to 90 % and 38 % overshoot, measured). D-TBD-2 puts the choice.
- **What speaks against it, stated plainly.** D-068 and D-106: in cruise the sim's camera is already livelier than clip P above 4 Hz, and a hotter loop raises that band by about a third. *Corrected* (1.6a, measured): by a quarter in 6–14 Hz, 1.26 times at 0.8 kg and 1.29 at 3 kg seed by seed. The band rises by the loop's sensitivity over it under the wake, which is 1.21 and 1.19 on the cruise's maps (1.4b), less than the gain's 1.34. The cause named there is the excitation's spectrum (A8), not the loop, but the two cannot be told apart until A8 is validated. So the choice lands with the clips' band (task 1.5), not before.
- **Not known:** the batch's motor, prop and rotor inertia. The ratio above assumes the sim's. Which pack the pilot flies on which build is a question about their kit, not about physics (the handback lists it).

## 7. The candidate mechanisms, each with its number

| Candidate | What the numbers say | Verdict |
|---|---|---|
| **The loop's own margin with rotor speed, voltage and cargo** | §4–§6: 9.3 to 3.3 dB as flown, to 0.7 dB on the builder's bus | **the mechanism** |
| **Betaflight's boosts** | anti-gravity: P × 1.2–1.4 and K_i × 5–9 for 0.1–0.15 s; TPA takes the D term's lead at high throttle (15° of margin at 75 % against 24° at the hover) | **its trigger** at throttle moves |
| Filter lag with the throttle | the dynamic low-passes at 43–54 Hz in a descent cost 5–9° at 7 Hz, but the loop's gain is 0.58 there: 9.3 dB | part of the map; stabilising on balance |
| D min | 0.4 % of D at a 10 °/s wobble | none |
| Mixer and motor saturation | a 10 Hz wobble reaches the idle floor or the PID-sum limit at 146–208 °/s, 2.3–3.4° of roll. It bounds an unstable loop; it adds no phase, so it cannot start one | the wobble's ceiling |
| ESC slew or current limit | the class's ESC has neither (D-069). Its low-rpm protection (LA-038, logged, not flown) caps the duty only under 5000 rpm: 21 % at 1200, 53 % at 2500, 81 % at 4000. Every trimmed state turns faster (the 25 % descent is at 5720 rpm), and at 4000 rpm the loop would need ±0.6 of duty to meet the cap, past the idle floor | none on the wobble. It delays a punch from idle by about 14 ms and so shapes PHY-10's kick: its own unit |
| Gyro noise into the D term | the sensor's 0.047 °/s RMS makes 0.09 PID unit of D, 8e-5 of duty | none |
| **Arm resonance** (LA-005, LA-012) | the cantilever's own 48 Hz (the inventory's estimate) is the mode with the diagonal pairs opposed, which turns nothing at the centre. The gyro sees the two antisymmetric bending modes, raised by the body's own counter-turn. **As built** (the bench, measured) the cargo, the coil and the pack ride on their 30 kN/m mounts (assumed), whose own modes are at 20–37 Hz, so above those only the plates counter-turn: roll's mode is at 64.4–67.9 Hz and pitch's at 56.7–65.1 Hz over 3–0.8 kg, the heave at 55 Hz. *Corrected:* the hand took the mounted masses as turning with the plates; with the mounts made rigid the bench gives the hand's 53.9–58.4 and 52.4–57.5 Hz (and 51 Hz) exactly. So as built the modes sit above the builder's 50 Hz gyro notch and 60 Hz D-term notch, not inside them; the notches sit on them only if the mounts are much stiffer than assumed. The loop gain at the modes with the notches: at most 0.11 at ζ 0.02 and 0.14 at the sourced 0.007, on either bus. **Without the two notches: 0.19–0.48 and 0.27–0.77 on the 6S drive, 0.21–0.62 and 0.29–0.98 on the builder's bus** (pitch with 3 kg at 56.7 Hz the highest). *Corrected* from 0.62 and 1.35: higher up the loop's low-passes take more, and the props' damping of the hubs' motion (∂T/∂v, flown) adds about 0.015–0.025 to the mode's ζ by the two dampings' ratio, where the hand took 0.004 (derived). So without the notches the arms stay stable at either damping on 6S and reach the boundary only for pitch with 3 kg on the builder's bus at the sourced damping: the notches no longer tell the two dampings apart. With them the mode is 17 dB or more from oscillating | not the wobble |
| Flight-controller mount | the class's stack rides on four silicone grommets. Derived from their size and hardness: 1.0–1.2 kHz when snug, about 0.45 kHz when loose. 0.1° at 10 Hz | none (D-TBD-4) |
| Cargo and coil mounts | collocated modes at 16–37 Hz (30 kN/m, assumed): at 10 Hz the 3 kg bottle's takes 12 % off the gain and adds 2.8° | stabilising as modelled; a mount softer than about 5 kN/m would not be (LA-033, LA-034) |
| Prop damage | one rotor's gain falls: stabilising. Its 1/rev is the gyro's, §11 | none |
| Vibration rectified in the sensor | the beat of two rotors' lines falls in the loop's band, but the part's sensitivity to it is not published and its sense resonance (25–29 kHz) is far from any rotor harmonic | no data; not modelled |
| Dynamic inflow | the thrust leads a speed change: about +5° and +3.5 % at 10 Hz | stabilising; not in the props' static table; named, not added |

## 8. The wobble: frequency, size, where, and how the feed reads it

**The response to the rotors' own wake** (D-064: 1.7 % of each rotor's thrust, first order, corner 0.2·v_h/R). The roll torque's spectrum at the loop's peak, through 1/(1 + L) and the body, over the peak's noise bandwidth (π/2)·f₀/M:

| State (0.8–1 kg, a full pack) | Peak, at | Roll, RMS | A field's twist |
|---|---|---|---|
| Hover, as flown | 2.9 at 7.9 Hz | 0.036°, 1.8 °/s | 0.03° |
| Climb at 75 %, as flown | 4.5 at 9 Hz | 0.05° | 0.05° |
| Full punch, as flown | 5.3 at 8.6 Hz | 0.10°, rung up in about 0.2 s | 0.10° |
| Hover, the builder's loop | 4.7 at 9 Hz | 0.036° | 0.04° |
| Climb at 75 %, the builder's loop | 11 at 10 Hz | 0.05–0.07° | 0.06° |
| Full punch, the builder's loop | 26 at 9.6 Hz, past the boundary with anti-gravity | 0.1–0.5° over 0.5–1 s; bounded near 3° by the PID-sum limit were it to last | 0.1–0.5° |

All derived. The visible line is one luma sample, 0.088° (D-106). The wash re-ingested in a punch out of a descent (σ up to 10 %) is five times the wake's: that is PHY-10's shake, on the same mode.

*Corrected* (flown on model 113, tasks 1.4 and 1.4b; `docs/reference-notes/loop-margins.md` §5, §6; measured unless labelled):
- **The punch on the numbers.** The map at the punch's state peaks at 7.46 at 8.5 Hz on the board's gyro, not 5.3 (§12 gives the two causes). The punch flies 0.078° on the median seed (0.034–0.137°), near the hand's 0.10°.
- **The punch on the builder's loop: 0.108° on the median seed** (0.038–0.255°; 0.10° or more on 65 % of seeds), at the bottom of the hand's 0.1–0.5°. The cause: the hand took the punch state's margin at no inflow (0.05 dB, roll ζ 0.0015) for the whole hold. The punch climbs, and the climb's own inflow takes loop gain from both axes within half a second. The map frozen at the flown climb (seed 2) gives roll ζ 0.010 at 0.25 s (3.5 m/s), 0.018 at 0.5 s and 0.031 at 1 s (13.6 m/s; 1.0 dB at 9.3 Hz). A ring under a broadband torque goes as 1/√ζ, so twenty times the damping is a fifth of the RMS.
- **So the numbers' share is 0.71, not at most 0.7.** The numbers' damping moves far less over the same second: 0.079 at no inflow to 0.113 at 1 s on the same frozen maps. Their punch therefore shrinks less than the loop's, and the ratio rises to 0.71 (seeds 1–1000 pooled; 0.665–0.724 on five sets of 200).
- **Roll leads pitch by about 1.4, not 1.5.** Pitch's loop is thin at the punch's state too: 1.45 dB, ζ 0.046 at no inflow and 0.076 at 1 s. Roll's lead is the two damped modes' ratio at the flown climb, √(0.076/0.031)·(8.74/9.34)^1.5 = 1.40 by the 1/√(ζ·f³) law. Flown, 1.37 on the median seed of 1000; for holds of 0.5, 1, 1.5, 2 and 3 s it is 1.26–1.41, never 1.5.
  - *Not still building* (1.4's guess, refuted). Roll's RMS per half second, pooled over 1000 seeds, is 0.126, 0.126, 0.084, 0.054, 0.041 and 0.035° over 3 s: the climb damps it.
  - *The loop's, not the body's.* With pitch flying roll's loop (its gains scaled by the inertias' ratio, so the two maps agree within 0.01 dB) the ratio is 0.99.
- **The 3 kg hover: under 0.05° on every seed holds; "no field passes D-108's measure" does not** (0.026–0.032° on seeds 1–40, median 0.029°). On fresh seeds a field shows on 14 of 1000 of the 60 s hovers (seeds 41–1040; the closest peak 1.13 of its threshold).
  - *The cause is mostly the window's length.* D-108's margin is the largest peak of 10 000 null 3 s windows (about 150 fields each, 0–2 kg). A 60 s hover reads twenty such windows (3000 fields) against the same threshold, which alone gives about 0.2 %. The rest, about seven times that, is the 3 kg hover's own statistics, which D-108's calibration did not include; it is not separated here.
  - *Restated* as at most 4 of 40 seeds: a fresh 40 fails that 0.02 % of the time at the flown 1.4 %, and 0.17 % at its upper 95 % bound of 2.2 %.
  - *What catches a wobbling heavy hover is the roll clause, not the field clause.* With the loop gain × 2.36, which leaves 0.4 dB of margin, the hover rolls 0.052–0.064° on 40 of 40 seeds. It shows a field on only 3 of them, because D-108 measures an excess over the flight's own floor.
- **The descent's size.** 3–8 Hz: 0.14° on roll and on pitch (seeds 1–400), half the hand's 0.3°. Not separated here; no scenario pins the size beyond the two axes moving alike.

*Corrected* (1.6a's bench, `docs/reference-notes/loop-choice.md` §2, medians; the causes measured in 1.4b):
- **The light hover: 0.046° on the numbers and 0.056° on the loop, not 0.036° on either** (0.8 kg, Calm, 20 m up, 60 s, seeds 1–40). The loop adds 21 % seed by seed.
  - *The excitation is the rotors' own wake alone.* With the wake off the hover holds 0.0003° and 0.0005°, and still air in place of Calm moves neither cell by 1 %.
  - *Both loops are thinner at this state than the hand's.* The map's peaks on the board's gyro are 3.25 at 7.9 Hz (ζ 0.23) and 5.77 at 9.1 Hz (ζ 0.12), not 2.9 and 4.7.
  - *The hand compared the peaks' noise bandwidths, not the band.* Integrated over 6–14 Hz under the wake (its first-order corner at 0.2·v_h/R, 15 Hz), the map puts the loop at 1.16 times the numbers, against the flown 1.21. The level's 1.27 over the hand's is not separated further here.
- **The 75 % climb: 0.038° on the numbers and 0.057° on the loop, not 0.05° and 0.05–0.07°** (0.8 kg, a full pack, 1–4 s after the step, seeds 1–200). The loop's sits inside the hand's band; the numbers' falls under it.
  - *The cause is the punch's.* The hand took the static 75 % state, with no inflow, but the drone climbs at 8–17 m/s through the window. The map frozen at the flown climb (seed 1) shows the inflow thickening both loops.
  - *The numbers.* Their peak falls from 5.1 at 8.8 Hz (3.45 dB, ζ 0.13) to 3.9–4.3 (4.2–4.7 dB, ζ 0.15–0.17).
  - *The loop.* Its peak falls from 17.6 at 10.2 Hz (0.91 dB, ζ 0.034) to 7.8–10.2 (1.6–2.1 dB, ζ 0.06–0.08), near the hand's 11.

**Where it appears:** a light cargo, a full pack, the throttle going up hard, most of all in the first second of a full punch or a hard climb; a little in a fast cruise. **Where it does not:** 2–3 kg in a hover or a cruise (5.6–8.3 dB as flown), a pack under half, a descent, gentle throttle.

**Through the feed.** A field's 287 rows are read over 18.4 ms (published line timing; `RollingShutter`). For a roll A·sin(2πft):

| f | First row against last, within one field | One field to the next |
|---|---|---|
| 5 Hz | 0.57 A | 0.62 A |
| 10 Hz | 1.09 A | 1.18 A |
| 11 Hz | 1.19 A | 1.27 A |
| 27 Hz | 2 A, half a cycle in the read | — |
| 50 Hz | a whole cycle in each field: an S across the rows | — |

- A roll turns the picture about its centre. At the picture's left and right edges (one focal length out) a twist of 0.088° is one luma sample; at the centre it is nothing. So the wobble shows from an amplitude of about 0.08° at 10 Hz as the picture's sides moving against each other and its verticals leaning by rows, with the crosshair's surroundings still.
- **Propwash in a descent** is the loop at low throttle: its peak is 2.1 at 5.5 Hz, broad, and the ring's fluctuation (σ to 10 % at 8–13 Hz) drives roll and pitch alike: about 0.3° RMS on both (derived), so the picture's centre moves. Slower, irregular, every axis.
- **The punch-out shake** (PHY-10) is the same 8.6–10 Hz mode as the wobble, driven by the wash for 0.3–0.7 s, with pitch in it.
- **The wobble** is that mode with no fall before it: regular, roll alone, a twist.

## 9. What the sim lacks today

1. **The builder's loop gain** (§6): the tune's numbers fly on a drive with 2.6 dB less gain than the one they were set on (1.9–2.4 dB of margin in a hover, 2.6–3.1 under thrust; the bench). A decision, D-TBD-2.
2. **The loop as a measured quantity.** Nothing computes or asserts a margin; the only pin is the step's overshoot band (20–40 %). QA cannot say where the wobble should be.
3. **The sensor** (LA-010): the gyro is a ramp of the body's rate. The real chain is 0.35 ms longer in all, has a noise floor and codes, and reads the board at 8 kHz. Small for the wobble (1.2° at 10 Hz), needed for the propwash's size, the damaged prop and the notches' behaviour.
4. **The PID terms in the log.** The record holds the I term and the filters' outputs; P, D and F are not there, and D cannot be rebuilt from 1 kHz. Forensics cannot say "the loop did this".
5. **The pack and the air** (B3, B2): the margin's 1.6 dB with charge and its change with cold fly only as far as OCV − I·R and 1.225 kg/m³ go.
6. **Nothing in the feed.** The line-by-line read and the 1 kHz pose history already carry a 10 Hz twist (task 1.3 proves it).

## 10. The gyro as a sensor (B4)

**The class's board:** a SpeedyBee F405 V4 with an ICM-42688-P on silicone grommets (published: the build's stack, D-066; the board's listings), gyro at 8 kHz, PID at 4 kHz (pilot, fc-profiles §1).

**The chain, as Betaflight 4.5 sets the chip** (`accgyro_spi_icm426xx.c`, published; TDK DS-000347 §3.1, §5, §14.39, published):

| Stage | Value | Label |
|---|---|---|
| Sense element | resonance 25–29 kHz; its own notch (1–3 kHz, factory-trimmed) | published; not modelled |
| Anti-alias filter | second order, 258 Hz (`aafLUT42688`: delt 6, deltSqr 36, bitshift 10; the gyro_hardware_lpf default) | published; a Butterworth section assumed (the data sheet gives the order and the −3 dB point). Delay 0.87 ms; 0.79 ms if it were two equal real poles: 0.3° at 10 Hz |
| Output filter | second order (the register's reset value 0x16), "low latency": −3 dB at 2096 Hz and a group delay of 0.2 ms at the 8 kHz rate (§5.5's tables) | published. Flown as the section, 0.11 ms; the decimation's 0.09 ms is left out (0.3° at 10 Hz) |
| Output | 8 kHz; ±2000 °/s; 16 bits, 16.4 LSB per °/s, so 0.061 °/s a code and a clip at ±1998 °/s | published |
| Rate noise | 0.0028 °/s/√Hz at 10 Hz; 0.028 °/s RMS in 100 Hz | published. Through the 258 Hz filter 0.047 °/s; with the codes 0.050 °/s |
| Zero-rate output | ±0.5 °/s at first, ±0.005 °/s per °C | published. Betaflight's calibration removes the first; the drift is written off (D-TBD-3) |
| Scale, cross-axis, nonlinearity | ±0.5 %, ±1.25 %, ±0.1 % | published; written off (D-TBD-3) |

**The board's rate inside the step.** Today loop j reads the body's rate of 0.75 ms earlier. From this change it reads the rate at its own instant:

- ω_b(0) = the state's body rate; ω_b(j+1) = ω_b(j) + h·I⁻¹·(M_rot(j) + M_held − ω × Iω), h = 250 µs
- M_rot(j) is the rotors' moment in sub-step j about the centre of mass: each thrust at its hub, the reaction about the axis, the 1/rev loads through the arms. Propulsion already makes it per sub-step.
- M_held is the last step's moment from everything else (aerodynamics, contacts, the line), which this step computes only after its loops. It is one step old: a contact's blow reaches the gyro 1 ms late.
- the frame's elastic turn rate is the modes' rate plus their last acceleration times the time into the step
- the two 8 kHz samples a loop takes are ω_b at the loop and at the half loop before it
- the next step starts again from the true state, so the predictor never drifts: it differs from the body's own step only by M_held's age
- so the frame's vibration reaches the gyro at 4 kHz, not through the 1 kHz state: the props' unbalance, a chipped blade's and a bent shaft's 1/rev loads (`DamagedRotor`, `MotorShaft`), and the arms' in-plane bend (88 Hz) and twist (318 Hz, `ArmFlex`) are already made per sub-step; the arms' bending along the rotor's axis (57–68 Hz at the gyro as built, §7) comes with the modes

**The sensor on each sample, per axis:** the rate plus the noise; the anti-alias section; the output section; rounding to a code; the clip. Then Betaflight's own chain as today (LPF2 on the two samples is its 8 kHz to 4 kHz filter). The sections are `Biquad`s at 125 µs, their coefficients from `DetMath` at the flight's start.

**Randomness.** One evolving stream, `imu.noise`: per sample and axis one 64-bit draw at a counter made of the step, the sample and the axis, its four 16-bit fields summed (Irwin–Hall, bounded at ±3.46σ), σ = 0.0028·√4000 = 0.177 °/s a sample before the filters. It perturbs one named physical quantity, the sensor's rate noise. Never the pose. The header records the sensor's values and the stream; the record carries the reading (`fc.gyro_prev`).

**Aliasing as the board's.** The stages are the board's in the board's order: the sensor's filters at 8 kHz, then Betaflight's LPF2 before the 4 kHz loop. No modelled source lies above 2 kHz (the rotors' loads are made at 4 kHz; the commutation ripple at 42 per rev is 6–11 kHz and reaches the reading at 1e-6 °/s), so nothing folds into the loop's band. The path is tested with a tone.

**The delay budget** (derived):

| Stage | The board | The sim today | After 1.2 |
|---|---|---|---|
| Sensor chain | 1.07 ms | none | 0.98 ms |
| The plant's ramp | none | 0.63 ms | none |
| The controller's own time (sample to DShot frame) | 0.1–0.2 ms (assumed) | none | none: 0.5° at 10 Hz, left out |
| ESC and winding | 0.4 ms | 0.4 ms | 0.4 ms |
| Sum; phase at 10 Hz | 1.6–1.7 ms; 5.9° | 1.03 ms; 3.7° | 1.38 ms; 5.0° |

*Corrected* (task 1.4b, measured on the maps): against the board's own-instant reading, the ramp reads 0.750 ms late, not 0.63 ms. The sub-steps' 0.125 ms lead is in the predictor the board reads as much as in the ramp, so it does not shorten the ramp's lag. The chain flies at 0.952 ms (1.2), so the board reads 0.20 ms after the ramp, not 0.35 ms (§12).

**Written off by numbers** (D-TBD-3, D-TBD-4):
- **Zero-rate drift:** ±0.005 °/s/°C over a board that warms at most about 20 °C after Betaflight's calibration (assumed) is ±0.1 °/s, under two codes and a twentieth of the hover's own rate wander. No published bias instability for the part; the class's 3–10 °/h is 0.001–0.003 °/s.
- **Scale and cross-axis:** 0.5 % of loop gain; 1.25 % of a 250 °/s roll is 3 °/s on another axis, under the body's own inertia coupling.
- **The mount:** silicone at 40–60 Shore A (E 1.7–3.6 MPa, published relation), a 7 mm flange on a 4 mm hole, 1.8 mm a side, 10.5 g on four of them: 1.0–1.2 kHz in every direction when snug (derived; the geometry assumed). A fifth of that stiffness (loose nuts) is 0.45–0.55 kHz. Under 250 Hz, every rotor's 1/rev, it passes the frame's motion within 5 % snug and 45 % loose, and the lines it would raise are the ones the RPM filter removes.
- **The blade passing over the arm** (LA-044's third part): the arm 33 mm under the blade slows the inflow by about 14 %, a lift pulse of 9 % over 40° of turn: 0.2 N a rotor at 2/rev, 0.045 °/s at the gyro at 296 Hz (derived). Under the sensor's floor.
- **The 2-blade rotor's 2/rev hub moment in forward flight** (LA-044's first part): about 0.2 N·m a rotor at the cruise, 0.2 °/s at 330–400 Hz, 0.08 °/s past the anti-alias filter, taken by the RPM filter's second harmonic (derived). Not the gyro's problem. It is about 1 m/s² at the camera's mount, twenty times today's band above 200 Hz, so it belongs to the flapping's unit (A4) for the feed's sake.
- **The props' balance** (LA-042): ISO 21940-11's G 6.3 is the balanced grade (published). At it the 1/rev line is 0.007–0.02 °/s, under the sensor's floor. A blade 1 % heavier than its twin (assumed; no published as-moulded grade was found) would be G 200 and 0.2–0.7 °/s. Neither reaches the PID sum past the notches. Kept at G 6.3, with this effect on record.

## 11. A damaged prop

The scope's line: a damaged prop measurably raises gyro noise, D-term activity and motor temperature. Computed for `DamageScenario.Trim(0, 0.0127)`: one blade of the rear-right prop loses its outer 12.7 mm, 0.12 g at 0.121 m, 1.46e-5 kg·m (derived from the blade sheet), 137 times the balance grade's bound.

| Reading | Sound | Damaged | Label |
|---|---|---|---|
| Unbalance pull at the hover | 0.09 N | 13.6 N at 154 Hz (its rotor turns 3.7 % faster for the thrust it lost) | derived |
| Raw gyro, 100–250 Hz RMS | 0.036 °/s, the sensor's own | roll 0.46 °/s (× 13), yaw 1.5 °/s (× 40) | derived: the arm in its plane (88 Hz) passes 0.7 of the pull at 154 Hz; the anti-alias filter 0.94 |
| Roll D term at that rotor's line, hover | 0 | under 0.01 PID unit: the four RPM notches (Q 5, 30 Hz wide) and the low-passes take it | derived |
| Roll D term at that line, a 15 % descent (66 Hz, the notches faded to a third) | 0.0006 unit | 0.08 unit (× 137) | derived |
| Its motor's winding | the others' mean | +1.5 to +2.4 °C after 120 s: 2–4 % more current for the lost 8 % of thrust | derived, on a rise taken as about 30 °C; `MotorHealth` gives the number |

*Corrected* (flown on model 113, tasks 1.4 and 1.4b: pairs 1–40, each damaged drone against the same seed with sound props; `docs/reference-notes/loop-margins.md` §5, §6; measured unless labelled):
- **Raw gyro, roll: × 16.6–50.1.** The hand's × 13 holds as a floor.
- **Raw gyro, yaw: × 1.6–9.1 a pair (median 3.3), × 3.1–3.2 on four pairs' pooled bands, not × 40.** Two causes:
  - *The sound floor is the frame's own vibration, not the sensor's noise.* The sound drone's yaw band is 0.04–0.17 °/s, not the sensor's 0.036 °/s the hand divided by. With the airframe's modes off it is 0.02–0.03 °/s, and turning the sensor's noise off barely moves it. It varies four times between seeds, so a ratio of two bands is read on the pooled cell.
  - *The arms' in-plane bend passes less of the pull.* The damaged rotor's pull reaches the body's yaw through the arms' in-plane bend (`ArmFlex`, 88 Hz) at about 0.15 of it, not 0.7: 0.27–0.46 °/s flown, 2.2 °/s with the arms rigid in-plane.
- **The roll D term at the line, a 15 % descent: × 2.6–186 a pair, × 6.5–8.7 on four pairs pooled, not × 137.** The damaged line is 0.016–0.042 unit, not 0.08. The sound drone's is 0.0002–0.013, not 0.0006. The cause: at 15 % the drone falls through its ring into the windmill state (18 m/s; in the ring 5 % of the window). Its broadband buffeting is the sound drone's floor at the rotor's 64–67 Hz, and it spreads sixty-fold between seeds. In the hover the line stays under 0.0004 unit, as the hand said.
- **Its motor turns faster and runs cooler: the hand's sign is reversed.** Against its own sound self it turns +4.0 to +4.15 % faster, draws 2.05–2.11 % less current and its winding is 0.58–0.80 °C cooler after 120 s.
  - *The cause is the blades' own law* (`DamagedRotor`'s blade-element sum, derived). The trimmed rotor keeps 0.932 of its thrust and 0.907 of its torque: the lost tip carried more of the torque (its drag at the largest radius) than of the thrust. At the thrust it must make up it turns 3.6 % faster at 2.7 % less torque. The yaw loop's trim of that lost torque turns it a little faster still.
  - *The hand's "2–4 % more current for the lost thrust" took the torque to fall with the thrust.* The mutation that sets the torque ratio to the thrust ratio gives +3.6 to +3.8 % speed, −0.08 to −0.20 % current and −0.01 to +0.03 °C.
  - *The others' mean is a weak reference.* On sound props the rear-right motor already sits −4.3 to +3.7 % from it, by the seed's spreads; the damaged one sits −7.7 to +2.5 % from it.

**Finding:** the gyro shows the damage plainly. The motor shows it too, by turning faster and running cooler: the blades' own law reverses the scope's "raises motor temperature", and the sim keeps the physics. The D term shows it as a line, not as work: the builder's filters do what they were set for, and no heat comes through the D term (0.16 A of ripple, 0.0006 W). The scenario asserts the line ratio and says so (D-TBD-5).

Published anchor: a 40 mg tip loss on a 100 mm-radius prop of a 690 g quadcopter is found from the accelerometer's vibration alone (Ghalamchi, Jia and Mueller 2020, Table I, Fig. 3 and its results).

## 12. Propwash

- **How it emerges.** The ring's and the wash's thrust fluctuation (built: `VortexRing`, `GroundEffect`, D-069) is a torque on the loop of §4. In a descent the loop's peak is low and broad (2.1 at 5.5 Hz), so the drone wallows at 4–6 Hz (flown: 4.7–4.8 Hz, below). At the arrest the throttle steps up: the gain rises with the rotors, TPA takes D, anti-gravity adds P and I, and the peak becomes 5–6 at 8.6–10 Hz for the half second the wash lasts. That is PR-1's 0.3–0.7 s.
- **What the sensor adds.** Its 0.98 ms against no sensor at all is 3.4° at 9.5 Hz: the punch's peak is 6.0 with it and 4.4 without (derived; 5.3 on today's ramp). The arrest's roll in 6–12 Hz is 1.17 times larger with it.
- **The known-wrong.** `FlightSetup.Gyro` with no chain (the true rate at the loop's instant) is the ideal gyro. The propwash test asserts the punch state's peak within its band and the ideal gyro's at least 20 % under it; the ideal gyro fails.
- *Corrected* (flown on model 113, tasks 1.4 and 1.4b; `docs/reference-notes/loop-margins.md` §5, §6; measured):
  - **The punch's peak is 7.46 at 8.5 Hz with the sensor, 5.66 without and 6.99 on model 112's ramp, not 6.0, 4.4 and 5.3.** The ideal gyro reads 0.759 of the sensor, where the hand said 0.73. Two causes:
    - *The base.* 1.1's map reads 6.99 at this state on the ramp, not 5.3: the map's 0.2–0.5 dB offset from the hand, made large by a margin of 2.8 dB.
    - *The sensor's share is +6.7 % on the ramp, not +13 %.* The chain is 0.952 ms (1.2). The ramp it replaces reads 0.750 ms after the board's own-instant rate, not the hand's net 0.63 ms, because the sub-steps' 0.125 ms lead is the board's predictor's as much as the ramp's. So the board reads 0.20 ms after the ramp, not 0.35 ms: 0.6° at the 8.1 Hz crossover.
    - *Restated:* 7.5 ± 1.0 at 8–10.5 Hz, the ideal gyro 0.76 ± 0.05 of it and under 6.5. These are maps, with no seeds.
  - **The descent's rate peaks at 4.7–4.8 Hz on many seeds, not on the loop's own 5.5 Hz.** The cause: the body integrates the ring's torque, so the rate's peak is that of |1/(1 + L)|/f. On the descent's map that is 4.6–4.8 Hz for the ring's first-order corner anywhere from 8 Hz up, and 4.35 Hz were the corner at 4 Hz (|1/(1 + L)| itself peaks at 5.55 Hz). Flown, the mean spectrum peaks at 4.8 Hz over seeds 1–400; each seed's own peak is 2.7–6.6 Hz (5 % and 95 %, median 4.6), and a 40-seed cell's is 3.5–5.8 Hz.
    - Seeds 1–40 read 3.8 Hz, at the 1 % of a 40-seed cell: 1.4's band of 4–7 Hz missed them.
    - *Restated* as 3–6 Hz, which a fresh 40 missed in none of 5000 draws.
    - *Two known-wrongs fail it.* The descent flown at the arrest's loop gain (× 2.36) peaks at 8.6 Hz. With no ring, roll and pitch fall to 0.045° and 0.044°, under the visible line.
  - **The arrest held:** a mean peak at 8.4 Hz, 6–12 Hz 1.166 of the ideal gyro's.
- **Against published blackbox data.** None was found for a 4–7 kg 10-inch (searched: Betaflight's wiki and tuning notes, Oscar Liang's blackbox guides, ArduPilot's and IntoFPV's forums; rate-tracking.md §5 found the same). What exists:
  - a 5-inch's band for propwash and PID oscillation is 20–100 Hz (published, Oscar Liang's guide). The class's motor is 2–3 times slower and its filters 2–4 times lower, which puts this drone's at 5–15 Hz (derived)
  - a 7-inch long-range build: roll oscillation at 10–20 Hz during 5 % to 80 % of a flight, differing from flight to flight, gone with the roll gains halved, worse with the filters lowered (ArduPilot forum, reported)
  - a low-authority 5-inch: a 10–15 Hz wobble, gone with 750 g more on board (ArduPilot forum, reported)
  
  These agree with the map in kind: roll, 10–20 Hz, coming and going, worse light and with more filter lag. The judge is the pilot's clips (task 1.5).

## 13. Determinism, allocations, cost

- IEEE basic operations only in the step: the predictor is sums and products, the sections are `Biquad.ApplyDF1`, the noise is integer mixing and one product, the code is a cast and a compare. `DetMath.SinCos` only when the sections are built.
- No allocation: the sensor holds 6 sections and 3 past samples, sized at construction.
- The 1 kHz step and the 4 kHz loops stand. The 8 kHz samples are two a loop, as today.
- Replay: the sensor's delay lines are outside the record, like the filter bank's (D-045); a replay rebuilds them from the start. The reading is in the record and is compared bit for bit.
- **Cost (derived):** the predictor 4 × about 40 operations, the sensor 24 samples × about 35, the modes' extrapolation about 240: 1300 simple operations, 0.5–1.0 µs a step. That is 0.3–0.5 % of the heavy flight's 193 µs mean step and 3–5 % of its propulsion phase (measured, r2-step-speed). Task 1.2 measures it on AC power.

## 14. The log and forensics

- Header: the sensor's entry (rate, both filters, noise density, codes per °/s), absent for a flight on model 112's reading; the stream `imu.noise` among the opened ones.
- Record: `fc.pterm`, `fc.dterm`, `fc.fterm` (the last loop's, PID units, per axis): 72 bytes on 3536. With `fc.iterm` and `fc.gyro_prev` they are a blackbox's traces at 1 kHz.
- So a wobble in a log reads as: the roll P and D terms at 9–11 Hz in step with the gyro, the throttle and the pack at that moment, and the margin the bench gives for that state. A pilot's oscillation is the setpoint moving; a physics bug is neither.

## 15. Proposed decisions

**D-TBD-1 The PID wobble is the roll loop at its phase crossover; it is flown, never drawn.**
The pilot, 2026-12-08: video wobbling "because of PID", sometimes there and sometimes not, "a little bit like propwash … but still looks somehow different".
- **The cause** is the builder's own loop: 6.5 Hz and 24° at the crossover, −180° at 10.8 Hz with 5.8 dB in hand in a 1 kg hover, and it rings at 8–10 Hz. The filters spend three quarters of the D term's lead.
- **"Sometimes"** is the margin moving with cargo, pack, thrust and anti-gravity: 9.3 dB in a descent, 8.3 dB with 3 kg, 3.3 dB at full throttle with 0.8 kg.
- **Ruled out, each with its number:** arm resonance (0.06–0.14 of loop gain with the builder's notches, the bench), an ESC limit cycle (no slew, no current limit; the low-rpm cap acts under 5000 rpm), gyro noise in D (0.09 unit), D min (0.4 %), the controller's mount (0.1°).
- **It emerges from the loop.** Nothing in the renderer, the feed or the pose adds it, and no constant is tuned to make it show.
- **The feed** reads it as a twist about the picture's centre, visible from about 0.08° at 10 Hz.

**D-TBD-2 The builder's PIDs are a loop, and its plant ran on 8S.**
- **Found:** the same numbers make 1.35 times the loop gain on the builder's 8S aircraft that they make on the sim's 6S 900 KV drive (2.6 dB) at the same mixer throttle, whatever its motor between 675 and 900 KV; in a hover, where the 8S drive sits at a lower throttle, 1.9 dB of margin (the bench). The batch's idle test puts its motors near 800 KV.
- **So the sim flies a loop the builder never flew:** 5.5 dB in a light hover where the builder's own had 3.7, and 2.8 dB in a full punch where it had 0.2 (the bench).
- **The choice:**
  - **Keep the numbers** (65 / 20 / 70 on 6S). + nothing moves, the roll step keeps its 31.3 % (*corrected* by 1.6a from 34 %: the test prints 31.3 % on model 113; the 34 % quoted its comment, an older model's). − the wobble stays at the visible line and under; the batch's behaviour is under-flown. Risk: none new.
  - **Fly the builder's loop:** the player's default PIDs × 1.34, the loaded bus ratio (roll 87 / 27 / 94, D min 80; pitch 80 / 27 / 87; yaw 60 / 40), or FpvPrep's three steps, 1.33. + the margins the builder accepted; the wobble where the pilot describes it. − the roll step overshoots more, 38.3 %, but inside D-045's 20–40 % band; the punch-out shake comes more often than D-108's 21.5 %; and the cruise's 6–14 Hz band rises by a quarter where the sim is already livelier than clip P. *Corrected* by 1.6a (§4, §2, measured) from "overshoots more than D-045's band" and "4–15 Hz by about a third". The first started from the comment's 34 %, and on model 113 the × 1.34 adds 7 points to 31.3 %. The second rises by the loop's sensitivity over the band, 1.26 and 1.29 flown at 0.8 and 3 kg, not by the gain. Risk: medium; the excitation's spectrum (A8) and the loop cannot be told apart until the clips are compared.
  - **The fleet's × 1.2** (the pilot's "OTU10" set: 78 / 24 / 84). + a set that exists; halfway. − neither the numbers nor the loop.
- **Proposed:** fly the builder's loop, once task 1.1's bench has confirmed the map and task 1.5 has the clips' band. A tune's numbers have no meaning apart from their plant. The sim core's `FcSettings.Default` stays the fixed controller of its tests and goldens; the change is the player's default and its settings format.
- **PHB-03's check is restated:** not "the builder's PIDs give a well-damped loop" but "the builder's loop, at its own gain, has the margins of the map".

**D-TBD-3 The gyro is the board's ICM-42688-P as Betaflight 4.5 sets it.**
- **Flown:** samples at 8 kHz of the board's rate at their own instants; a second-order 258 Hz anti-alias section and the output section (2096 Hz); the published rate noise from the stream `imu.noise`; 16-bit codes of 1/16.4 °/s, clipped at the code range. The plant's ramp and its 0.63 ms go.
- **Written off with numbers:** the zero-rate drift (±0.1 °/s over a 20 °C warm-up), the bias instability (0.001–0.003 °/s, the class's; none published for the part), the scale's ±0.5 %, the cross-axis ±1.25 %, the controller's own 0.1–0.2 ms, the decimation's 0.09 ms.
- **No data:** the part's response to vibration (rectification, g-sensitivity). Not modelled.
- **The ideal gyro** (no chain) and model 112's ramp are kept as known-wrongs, out of a pilot's reach.

**D-TBD-4 The stack's grommets, the blade passage and the commutation ripple are written off by numbers.**
- The controller rides the frame: its mount's modes are at 0.45–1.2 kHz (derived from an assumed grommet), 0.1° at 10 Hz.
- A blade passing its arm makes 0.045 °/s at 2/rev; the commutation 1e-6 °/s. Both under the sensor's 0.05 °/s.
- The 2-blade rotor's 2/rev hub moment is 0.2 °/s at the gyro and is the RPM filter's; its 1 m/s² at the camera is the flapping unit's (A4).

**D-TBD-5 A damaged prop: the gyro and its motor show it, the D term carries a line.**
- A 12.7 mm tip lost: the gyro's 100–250 Hz rises 17–50 times on roll and 1.6–9 times on yaw (about 3 on four pairs pooled; the sound floor is the frame's own vibration). *Corrected* (flown, §11) from 13 and 40.
- Its motor turns 4 % faster and runs 0.6–0.8 °C cooler on 2.1 % less current: by the blades' own law the lost tip takes more torque (0.907) than thrust (0.932). *Corrected* (flown, §11) from "1.5–2.4 °C hotter for the thrust it must make up". The scope's "raises motor temperature" is the physics reversed, and the scenario says so.
- The D term carries its line at under 0.01 unit in a hover and 0.016–0.042 unit in a slow descent: 2.6–186 times a sound prop's, 6.5–8.7 on four pairs pooled, and no work. *Corrected* (flown, §11) from 0.08 and × 137: the descent at 15 % falls through its ring into the windmill state, whose buffeting is the sound drone's floor. The builder's RPM filter and low-passes are why it is a line. "D-term activity" is asserted as that line's ratio on the pooled cell.

**D-TBD-6 The builder's notches are the measure of the arms.**
- The gyro-visible arm modes (the antisymmetric pairs) are 52–58 Hz over the cargo range at 55 GPa with the cargo, the coil and the pack turning with the plates: inside the builder's 50 Hz and 60 Hz notches. At 50 GPa they are 50–56 Hz, also inside. *Corrected* (the bench): as built, on their assumed 30 kN/m mounts, the mounted masses do not turn with the plates at these frequencies and the modes are 57–68 Hz, above the notches. Either the mounts are much stiffer than assumed, or the notches are not the measure of the arms. One modulus should fly (LA-005), and the mounts' stiffness is a third parameter for the gyro's spectrum to settle (task 1.2's sensor).
- Without the notches the modes' loop gain is 0.27–0.77 on the 6S drive and up to 0.98 on the builder's bus at the sourced ζ 0.007, 0.19–0.62 at the flown 0.02 (the bench; the props' own damping of the hubs adds about 0.015–0.025). *Corrected* from 0.015/ζ and 0.020/ζ: the loop does not need the notches for stability at either damping on 6S, so they no longer favour the sourced damping (LA-012). A builder notches a peak that is merely loud.
- With them the mode is 17 dB or more from oscillating at any sourced damping (the bench): the arms shape the punch-out shake's ring, not the PID wobble.

## 16. What this change waits on, and what waits on it

- **LA-005, LA-012** (the arm's modulus and damping): task 1.1 prints the arm modes' loop gain at the flown and the sourced values. Their landing moves no scenario here.
- **LA-038** (the low-rpm protection): changes the first 15–25 ms of a punch from idle. Task 1.4's punch numbers are re-read after it lands.
- **B2, B3** (air, battery): the map takes the bus voltage and the density as inputs; its pack and cold rows are re-printed when they land.
- **LA-001** (the prop): the bench's k_T of 1.55–1.69e-5 against the table's 1.40e-5 is 5–10 % of loop gain.
- **A8** (the wake's spectrum): decides D-TBD-2 together with task 1.5.
- **Hub files:** `FlightCore.cs`, `LogFormat.cs`, `LogHeader.cs` and `GoldenFlights.cs` are held by task 1.2 alone; `tools/flightbench/Program.cs` and `flightbench.csproj` by 1.1, then 1.4.
- **D-108:** task 1.2 moves the hover's floor by a few per cent, so it re-runs `ShakeAttributionProbe.TheHoldsMargin`.

## 17. Sources

- Betaflight 4.5.0 (GPL; read, never copied): `flight/pid.c` (`pidUpdateAntiGravityThrottleFilter`, `pidUpdateTpaFactor`, the D-min block), `flight/pid.h` (ANTIGRAVITY_KI 0.34, ANTIGRAVITY_KP 0.0034), `flight/pid_init.c` (the anti-gravity, D-min and TPA gains), `drivers/accgyro/accgyro_spi_icm426xx.c` (the anti-alias table, the output filter's setting, the range and rate).
- TDK InvenSense, ICM-42688-P data sheet DS-000347 (rev 1.2, read from a mirror): §3.1 Table 1, §5.1, §5.3, §5.5's bandwidth and group-delay tables, §14.39.
- Betaflight 4.3 tuning notes (anti-gravity's P and I wobble on throttle chops); Betaflight's PID tuning page (TPA).
- Oscar Liang, the blackbox filter and PID guide (a 5-inch's bands).
- ArduPilot forum: a 7-inch's roll oscillation at 10–20 Hz; a 5-inch's 10–15 Hz wobble. IntoFPV: a 6-inch at about 13 Hz. Reported, not measured here.
- Ghalamchi, Jia, Mueller (2020), "Real-time vibration-based propeller fault diagnosis for multicopters", IEEE/ASME Trans. Mechatronics.
- Tyto Robotics, drone propeller balancing standards (ISO 21940-11, G 6.3).
- In the repository: `docs/reference-notes/fc-profiles.md` §1, `rate-tracking.md`, `rotor-thrust-spectrum.md`; D-045, D-064, D-069, D-086, D-106, D-108; `docs/reviews/loose-ends/part-a.md`; the unmerged arm note `docs/research/arm-plates-and-blade-loss.md` on `physics-integration-2--arm-break` (the sourced ζ, its [RAFT] rows).
