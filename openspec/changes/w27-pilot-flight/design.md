# Design: w27-pilot-flight

Each item of this change has its own diagnosis or design note under `docs/reviews/`, which holds its equations, numbers and sources. This file records the decisions of the items designed after the proposal.

## Context
Task 1.6 (the pilot's P47): grinding props wear, load and heat their motors. `docs/reviews/w27-prop-damage.md` proposed designs G and E at model 116. `docs/reviews/w27-grinding.md` re-derives them on model 124 (three-blade tables, R 0.096 Ω, the cells, four contact passes) and cuts them into units 1.6a to 1.6d. Its hand numbers are `tools/flightbench/handcalc/w27_grinding.py`.

## Goals / Non-Goals
**Goals:** a turning rotor that mills what it is fed and slows under it; a held or overfed rotor that its ESC tries and stops; a winding that fails at its enamel's limit; each from a named law with its source.
**Non-Goals:** the ESC board's heat (the note's section 9); the blade sheet's three blades (1.3d part 2). For 1.9: the overshoot of a suddenly applied load, the ESC's period scatter and demag (`w27-strikes.md` section 11). For 1.11: dry soil under a bell's load, a grain wedged at rest, the wear on the magnets' face (`w27-dirt.md` section 11).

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
11. **The ESC's catch-or-lose** (the note's section 5; every constant *published*, read from Bluejay 0.21.0's and BLHeli_S 16.7's source): the run flies the firmware's period register. It is lost when a zero cross is later than 37.5° of the register's time plus H × 0.512 ms, or by the register's minimum speed at a revolution's end. Decision 2's "run mode ends when the rotor stops within a step" is superseded. A strike resolves at the end of a 1 ms step and holds the rotor back at the angle it met; the ESC's clock runs again along the way the rotor really went, so a pass it never made moves no register, and a rotor held each step gains no time.
12. **Randomness, 1.9's:** `soil.stones` gives a second draw, the stone's radius; `motor.pole_clocking`, uniform within one sector, once a motor. Nothing about a strike's or a jam's outcome is drawn.
13. **Logged, 1.9's:** header tag 52 (the reach's and the rate's constants), 53 (the fold's growth), 54 (the ESC's timing and the clocking's bound); one format step, the register's H and the wait a rotor (1.9e).
16. **Task 1.11, the dirt in a motor's gap, designed after the groove's review found it ending every grind in under a second** (`docs/reviews/w27-dirt.md`; its hand numbers are `tools/flightbench/handcalc/w27_dirt.py`). Loose grains in a turning gap are held by the bell's spin alone.
    - **The throw** (the note's section 3.1, *derived*): a blade's carved soil leaves along its motion and off its face, never toward the hub. `MotorHealth.Share`'s half space goes.
    - **The entry** (sections 3.2 to 3.4): of dry soil a prop carves or a bell scrapes, `DustShare` 0.20 (*published*, 0.14–0.27) × `VentPassage` 0.12512 (*assumed* and *derived*) × `MouthShare` 0.22425 (*derived*) × A_open over the disc's area: 4.762·10⁻⁵. Wet or saturated ground gives none (*published* threshold, Fécan et al. 1999): `ContactModel` hands `MotorHealth` the flight's `Moisture`.
    - **The fill and the drag** (section 4): the gap keeps at most its loose fill; filled, it drags μ·m·ω²·r̄·r_s (*derived*, an upper bound), its heat into the rest of the motor. The cohesion's bridge and the packing go. Nothing binds a turning rotor.
    - **A plastic soil pressed in by the bell's load** (section 5, unit 1.11b): it enters where F/A_top passes c·N_c and drags c·A_face·r_s, at most F × 4.05 mm; a stopped rotor keeps it against its ESC's start.
    - **Randomness:** none new. **Logged:** header tag 56 (the three shares, the switch); the record's dirt mass and drag stay; no format step.

## Risks / Trade-offs
- [E moves every powered flight: the start after arming, and each spin-up below 4,961 rpm] → every powered golden is audited case by case; the cause of each move is one of those two.
- [The firmware's version is not known from the pilot's kit] → D-183 flies Bluejay 0.21.0's defaults (*derived*, the version *assumed*); both families are built, and Bluejay 0.20's start is printed by the hand.
- [The motor's rest is one thermal node, so a grind's times to failure are upper bounds by up to 2.1 times] → stated in the note; no published path splits the stack from the bell.
- [1.6b makes a winding last 3–5 s longer at a stick-0.4 grind than the line does] → it is its own unit and can be held back.
- [G1 and G2 need the three-blade sheet] → they wait for 1.3d part 2; the hand numbers are re-printed on it.
- [1.11a's share of a carve's dust stands on two assumed numbers, with five orders between its least and its bound] → no outcome depends on it: the gap's drag cannot bind at any share, and the note's section 7.1 gives the first rub at both ends.

## Open Questions
- The D-entry amending D-183 that `docs/reviews/w27-strikes.md` section 6 recommends: the flown firmware stays Bluejay 0.21.0, and a motor its ESC has stopped until a disarm counts as failed beside one failed by heat. The orchestrator's.
- Whether 1.6b lands with this change.
- The D-entry amending D-083's dirt clause that `docs/reviews/w27-dirt.md` section 9 recommends: dirt reaches the gap as dust, rubs by the bell's spin and does not bind a turning rotor; a plastic soil pressed in can hold a stopped one. The orchestrator's.
