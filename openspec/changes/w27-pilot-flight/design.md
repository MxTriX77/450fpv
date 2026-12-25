# Design: w27-pilot-flight

Each item of this change has its own diagnosis or design note under `docs/reviews/`, which holds its equations, numbers and sources. This file records the decisions of the items designed after the proposal.

## Context
Task 1.6 (the pilot's P47): grinding props wear, load and heat their motors. `docs/reviews/w27-prop-damage.md` proposed designs G and E at model 116. `docs/reviews/w27-grinding.md` re-derives them on model 124 (three-blade tables, R 0.096 Ω, the cells, four contact passes) and cuts them into units 1.6a to 1.6d. Its hand numbers are `tools/flightbench/handcalc/w27_grinding.py`.

## Goals / Non-Goals
**Goals:** a turning rotor that mills what it is fed and slows under it; a held or overfed rotor that its ESC tries and stops; a winding that fails at its enamel's limit; each from a named law with its source.
**Non-Goals:** the ESC board's heat (the note's section 9); the blade sheet's three blades (1.3d part 2). For 1.9: the overshoot of a suddenly applied load, the ESC's period scatter and demag (`w27-strikes.md` section 11).

## Decisions
1. **The model.** All four units act inside the 1 kHz step: E in the propulsion's sub-steps at the controller's 4 kHz, G1 in the contact's passes, G2 in the blades' passes after each Sense, the heat once a step. IEEE basic operations only; no allocation in a step.
2. **E, the ESC** (the note's section 3; every constant *published*, read from the firmware's source):
   - the duty is min(command, the mode's limit); in run mode the limit is 9 × (255 div H) of 255, held to 255 and to the start's limit, H = floor(44,642.9 / rpm) on 7 pole pairs (*derived*);
   - a start is 24 commutations and 11 electrical revolutions (the counter of 12 is counted down once as the startup ends) at no more than the start's limit (25 of 255 on BLHeli_S 16.7 and Bluejay 0.20, 5 of 255 on Bluejay 0.21);
   - run mode ends when the rotor stops within a step or turns under the firmware's minimum speed; the restart follows 0.21 s or 0.10 s of power off, and the first start 0.105 s or 0.10 s of it after the arm; the 4th (BLHeli_S) or 3rd (Bluejay) failed start stops the ESC until a disarm;
   - no current is limited (D-069 stands).
3. **The firmware flown** is Bluejay 0.21 by the note's section 3.1 (*derived*: the pilot's quads fly bidirectional DShot, which stock BLHeli_S lacks). `esc_disarm` is `bluejay` by D-183; both families are built behind it.
4. **G1, a blade at rest on soil** (the note's section 2.1): a pair's force is held to (q_t / z_ref) · ∫ z dA over the blade's plan in the soil (`surfaces.json`'s tip law, *assumed* values in *published* ranges), the excess kept as the pair's slack; across its motion the immersed part meets c·N_c on its frontal area (*assumed* to add to the friction).
5. **G2, the groove** (the note's section 2.2): a pass carves ΔV = d_n·Σh_k·Δx_k + d_t·Σh_k·Δr_k + |d_a|·A_seg, held to the whole segment's volume, d the hub's motion past the groove's envelope in the frame the groove opened in (*derived*, first order in the motion over R). Its work is design 5's on ΔV.
6. **The winding's failure** (the note's section 5.2): a coil shorts where the windings' mean plus the motor's hot-spot margin passes the cut-through (300 °C, *published*); the class rating (220 °C, *published*, a 20,000-hour index) shorts nothing.
7. **Randomness.** Two new named streams, each a bounded draw of a physical parameter, logged: `soil.cohesion`, × (1 + δ) within ±30 % once a groove (*assumed*); `motor.winding_hot_spot`, 5–25 K once a motor (*assumed* about a recalled 15 K). Nothing about a stall or a pass's outcome is drawn.
8. **Logged.** The ESC's mode a rotor each step and an event for each failed start and for the stop (format 77, header tag 49 for the firmware's constants); the groove's depth and strength a rotor (the next format, header tag 51); the hot-spot margin in the header (tag 50); a winding past its class rating, once, as an event.
9. **Known-wrongs.** Each unit keeps a switch that flies model 124's law, and its tests fail on it.

10. **Task 1.9 and the stones, designed after the groove and the ESC landed their units** (`docs/reviews/w27-strikes.md`; its hand numbers are `tools/flightbench/handcalc/w27_strikes.py`). One principle for every strike: a load bends the blade only as far as bending travels in the time it acts.
    - **The reach** (the note's section 1.2, *derived*): `Breaks` takes the load's time τ; a station's arm is min(x, ℓ), ℓ = √(2aτ/π)·Z/Z_s, a = √(EI/ρA), Z = EI^⅜·(ρA)^⅛, held under the section's shear time to the same impulse. Checked against a beam flown by hand.
    - **The rate** (section 1.3; *published* for PA6-GF30, *assumed* for this blade): the strengths × φ = 1 + 0.11·log₁₀(ε̇/1.67·10⁻⁴ /s), 1 to 2.
    - **The stones** (section 2): a stone's radius drawn by the swept segment's area; its time m·u/F; a chip or a nick by the reach; a station nicked through severs the blade.
    - **The wall** (section 3): the bend only within the flap's break force; past it the fold (pulse buckling, growth P·τ/(4·√(EI·ρA)) past `FoldGrowth` 4, *assumed*), the break by the face's force, or the crush with its friction on the section under crush.
    - **The entry rule** (section 7): a blade standing inside a face's region is met in the step the face comes past it.
    - **The column** (section 8): a resting blade's force along its span held to its Euler load; the fold breaks a station by its moment.
11. **The ESC's catch-or-lose** (the note's section 5; every constant *published*, read from Bluejay 0.21.0's and BLHeli_S 16.7's source): the run flies the firmware's period register. It is lost when a zero cross is later than 37.5° of the register's time plus H × 0.512 ms, or by the register's minimum speed. Decision 2's "run mode ends when the rotor stops within a step" is superseded.
12. **Randomness, 1.9's:** `soil.stones` gives a second draw, the stone's radius; `motor.pole_clocking`, uniform within one sector, once a motor. Nothing about a strike's or a jam's outcome is drawn.
13. **Logged, 1.9's:** header tag 52 (the reach's and the rate's constants), 53 (the fold's growth), 54 (the ESC's timing and the clocking's bound); one format step, the register's H and the wait a rotor (1.9e).

14. **A flight may begin flying** (task 1.10; `FlightSetup.StartFlying`, a scenario's start and a bench's, never the app's). The start is the stationary state of a drone that has held a throttle stick for long with its sticks centred, in its own motion through still air; each part of it is *derived* from the laws the flight then flies, none typed:
    - **the rotors:** each at the speed where its motor's torque at its duty (the bus under all four, its ESC's current limit kept) meets its prop's torque and its own drag, a root bracketed between rest and the duty's no-load speed;
    - **the packs:** as the setup has them, taken to their flight: their charge, their temperature and their pairs at rest, so the bus sags from the first step as at any take-off (10 mm of sink in the first second of an open-loop hover, by hand). Settling the pairs at the hover's current was tried and dropped: a cold pack's fast pair takes half a minute, and settled it puts the pack's hardest sag at the lift-off where the hand has it 32 s on. The bus is the root of Σ(E − V)·G = P(V)/V, bracketed (a fixed point of it diverges on a cold pack at full throttle);
    - **the ESCs:** each in its run, its start done and no start failed, its command filter at the mixer's duty. An ESC armed on a turning rotor without this does its whole start, as both firmwares do: the bench convention of 1.6a ("a rotor turning at the first sub-step is running") is gone;
    - **the controller:** armed, its throttle's whole path settled at the stick (the curve's command, the RC smoothing, throttle boost's low-pass, anti-gravity's last throttle), its I terms at the trim;
    - **the trim:** the I terms at which the rotors' own moments about the centre of mass vanish, each rotor as drawn, on each axis the controller integrates (none without a gain, and none with the throttle under `min_check` and no airmode, where Betaflight holds them at zero), and, when no stick is given, the stick at which their lift is the weight, by Newton on a difference quotient's Jacobian from the halving's stick (to 1e-6 N and N·m). With the I terms empty the drawn rotors tilt the drone 0.5° in its first second, which is a known-wrong, and is the asymmetry scenario's own start: the yank it measures is what the I terms integrate to find the trim;
    - **the frame:** its modes at rest under the rotors' thrust (q = f/ω²);
    - **as at any start:** the ring's, the wash's and the wake's processes at their means, the motors at the air's temperature, the arms unloaded in their plane, the rotors' angles zero, the filter bank at rest (its dynamic low-passes find the throttle 5 ms on);
    - **not in the trim** (*assumed* small, the pilot's from the first step): the wind at the start, and the ground's or a ceiling's effect on a start close to one;
    - **on the ground** the same start at no throttle is a drone armed with its rotors at the idle, where the pilot's ESC has them 0.75 s after the arm: a scenario's script timed from the arm keeps its clock, its wind and the steps its test reads (waiting out the start instead moves all three: the U-turn's known-wrong, found on its own gusts, no longer cut).
    The header records the stick and the I terms as found in an entry of its own (tag 55), written only for such a flight, and a replay builds the start from them and finds nothing. A flight begun at rest keeps its header's bytes and every bit: no law of a flight moves, so the model stays 127 and the format 77.
15. **P26 restated by D-186** (task 1.10): the upturned drone begins as a crash leaves it, with its rotors turning under the throttle, its lowest part 3 mm over the track, a disc by its rim (`GrindScenarios.PilotSetup`'s rule; the start to model 127 searched each blade's capsule where the spec has it, which is no rotor's pose, and buried the low blades 19 mm). Only the insulation's breakdown counts as a failed motor; an ESC's stop of a cold one is printed beside it. The start at rest is kept as its own case, with the throttle down: raised, the free rotors lift the held ones off the ground.

## Risks / Trade-offs
- [E moves every powered flight: the start after arming, and each spin-up below 4,961 rpm] → every powered golden is audited case by case; the cause of each move is one of those two.
- [The firmware's version is not known from the pilot's kit] → D-183 flies Bluejay 0.21.0's defaults (*derived*, the version *assumed*); both families are built, and Bluejay 0.20's start is printed by the hand.
- [The motor's rest is one thermal node, so a grind's times to failure are upper bounds by up to 2.1 times] → stated in the note; no published path splits the stack from the bell.
- [1.6b makes a winding last 3–5 s longer at a stick-0.4 grind than the line does] → it is its own unit and can be held back.
- [G1 and G2 need the three-blade sheet] → they wait for 1.3d part 2; the hand numbers are re-printed on it.

## Open Questions
- The D-entry amending D-183 that `docs/reviews/w27-strikes.md` section 6 recommends: the flown firmware stays Bluejay 0.21.0, and a motor its ESC has stopped until a disarm counts as failed beside one failed by heat. The orchestrator's.
- Whether 1.6b lands with this change.
