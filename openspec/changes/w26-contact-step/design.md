# Design: w26-contact-step

Diagnosis, calculation and design for B1 of the pilot's scope; no code. Every number is labelled **pilot**, **measured** (a run or a log already in the records, named), **published**, **derived** or **assumed**. Nothing was built or run for this design (no dotnet, Unity or Python): every derived number is hand arithmetic from the files at model 112, and task 1.1's `tools/flightbench/handcalc/contact_step.py` and `flightbench --contact-modes` print them again from the files. Where a number rests on the mass build's recorded inertias it says so.

## 1. What flies at model 112

- **The integrator.** One rigid body at 1 kHz. `FlightCore.Advance` takes every force from the step's starting state (the contacts' from the planes and ground samples the last sweep left at that pose), then `RigidBody.Step`: the velocities first, then the positions with the new velocities (semi-implicit Euler; the rotation by the implicit midpoint). The controller and the ESCs, motors and packs run four loops of 250 µs inside the step, and the body moves once with the rotors' mean thrust. The contact's dampers read the starting velocity, so they are explicit.
- **The contact's laws** (`Runtime/Contact/`): every pair is a penalty spring and damper along its latched normal, with a stick anchor across it of 0.5 of the normal stiffness (`friction_stiffness_ratio`, assumed) that holds to μs·Fn and slides at μk·Fn.
  - **A leg** is massless. Along its tube: 17.6 kN/m (derived: the plate arm bending out of its plane, 17.7 kN/m, in series with the tube's EA/L, 5.05 MN/m) and 59 N·s/m (ζ 0.2 on a quarter of the file's mass, assumed). Across it: the tube's 3EI/L³ = 1 069 N/m (derived, 6 × 1 mm 6061-T6, L 0.2145 m) on its lever (γL 0.176 m, sway load 189 N), in series with the anchor.
  - **Its socket's play:** inside ±½·play·L at the tip (1.29 mm at the nominal 0.012 rad; each leg's is drawn in 0.006–0.024) the tube lies where the push puts it, with no force and no friction (`Played`).
  - **Its tip in soil** (`ContactModel.Tips.cs`): the leg in series with the soil by a safeguarded Newton solve each step. The face loads on K = k_t·A_t (1 697 N/m on dry meadow sod) and unloads on k_u = K·z_m/δ_e (δ_e 1.715 mm); the shaft's grip and the wet face's suction hold it on the way out; the soil's damping c_s over the face and the gripped shaft is in series with the leg's.
  - **A body shape** (the stack, the arms, the motors, the packs, the bottle, the canister) has its own spring in series with the material's, c = 2ζ·√(k·m/4).
- **What the model leaves out on purpose:** the arm's tip and its motor (0.18 kg) on the tube's own EA/L would ring at 850 Hz (ω·dt 5.4 at 1 kHz, 1.3 at 4 kHz). The leg is massless, its spring the arm's bending in series; the arm's modes (`AirframeModes`) carry the ringing to the gyro and the camera, and the spike's impulse (0.18 N·s a corner at 1 m/s) goes into the ground.

## 2. The mode table

For a pair at the body's point r from the centre of mass with the normal n: m_eff = 1/(1/m + (r × n)·I⁻¹·(r × n)), ω = √(k/m_eff), and the step's test value **S = (ω·dt)² + 2c·dt/m_eff**.

- **The stability limit (derived).** The step maps (x, v) to v' = v − dt·(k·x + c·v)/m, x' = x + dt·v'. Its characteristic polynomial is λ² − (2 − c·dt/m − k·dt²/m)·λ + (1 − c·dt/m); both roots stay inside the unit circle while **S < 4** (with no damper the familiar ω·dt < 2; an explicit damper lowers it to ω·dt < 2(√(1 + ζ²) − ζ)).
- **What a make or a break costs (derived).** Inside a contact the step keeps H̃ = ½mv² + ½kx² − ½k·dt·x·v exactly. A touch that begins δ₀ ∈ (0, v·dt] into the step enters with H̃ − ½mv² = ½k·δ₀·(δ₀ − v·dt), a loss of up to ⅛k·v²·dt²; the leaving step gains up to the same. So one bounce changes its impact's energy by at most **±¼(ω·dt)²**, either sign.
- **Inputs.** `drone.json` at model 112: the legs, the shapes' springs and damping ratios, the tips at (±0.1422, −0.234, ±0.1422) m; the masses 3.958 kg with no cargo and a full spool, 5.958 kg at 2 kg (derived, the mass build as D-149 and `w17-four-legs` record it); the inertias about the centre of mass, pitch / roll / yaw 0.0370 / 0.0359 / 0.0552 kg·m² with no cargo and 0.0682 / 0.0578 / 0.0671 at 2 kg, the centre of mass 42.3 mm and 1.8 mm under the arm plane (derived: `DroneSpec.BuildMass` as `flightbench --contact-modes` prints it; before task 1.1 this line carried the records' 0.038 / 0.035 / 0.055 and 0.060 / 0.053 / 0.070); `surfaces.json`'s tip resistances; dt 1 ms.

The lightest drone is the worst case (0 kg of cargo; the 2 kg values in brackets). "Steps" is steps in half a cycle, π/(ω·dt). **The table is task 1.1's measurement** (`flightbench --contact-modes` from the files and the mass build: a six-degree-of-freedom modal analysis of the drone on its mounts, and every shape's worst end against a floor below, a floor above and 120 other normals; `contact_step.py` gives every row by hand within 0.5 %). Where it moved from the hand sums it replaced, the cause is under the table.

| # | Pair | k, N/m | m_eff, kg | ω, rad/s | **ω·dt** | Steps | S | S / 4 | ¼(ω·dt)² |
|---|---|---|---|---|---|---|---|---|---|
| 1 | One tip on a rigid face (asphalt, a slab, an object) | 17 600 | 0.73 (1.23) | 155 (120) | **0.155** (0.120) | 20 | 0.18 | 5 % | 0.6 % |
| 2 | Four tips, heave | 70 400 | 3.96 (5.96) | 133 (109) | **0.133** (0.109) | 24 | 0.14 | 3 % | 0.4 % |
| 3 | Four tips, rocking in roll (in pitch 0.206): the legs' 1 424 N·m/rad and the side chains' 140, coupled with the sway | 1 567 N·m/rad | 0.0359 kg·m² | 209 (168) | **0.209** (0.168) | 15 | 0.31 | 8 % | 1.1 % |
| 4 | Tips in dry meadow sod at rest after a set-down of 1–1.5 (the unloading line, k_u 5.6–8.3 kN/m, and the grip's stick 0.5·k_u beside it, in series with the leg), rocking | 5 650–7 270 a leg along, 770–850 across | | 127–142 | **0.127–0.142** | 22–25 | 0.14–0.16 | 4 % | 0.4–0.5 % |
| 5 | The same on the virgin loading line (K 1 696 N/m and the grip's rate, in series) | 1 600 a leg along, 770 across | | 85 | **0.085** | 37 | 0.05 | 1 % | 0.2 % |
| 6 | Tips in dry crust after a hard landing (z_m 15 mm, k_u 29.7 kN/m), rocking | 12 830 a leg along, 1 000 across | | 182 | **0.182** | 17 | 0.18 | 4 % | 0.8 % |
| 7 | Sway on four held feet, past the play (1 069 N/m in series with the anchor's 8 800, coupled with the rock) | 866 a leg | 3.96 | 30 | **0.030** | 106 | | | |
| 8 | The same inside the play | 0 | | 0 | a mechanism: ±1.29 mm, ±0.37° of yaw | | | | |
| 9 | A touch on a leg's tube (6 600 N/m, assumed, LA-030), pushed across at its foot | 6 600 | 0.45 (0.58) | 121 (106) | **0.121** (0.106) | 26 | 0.16 | 4 % | 0.4 % |
| 10 | A resting blade flat on the ground or a floor (its mount's 12 kN/m at most) | ≤ 12 000 | 0.27 | ≤ 210 | **≤ 0.21** | ≥ 15 | 0.06 | 2 % | ≤ 1.1 % |
| 11 | Legs off: an arm on a stand's post, rocking (18 kN/m a post, ζ 0.1; the anchors across coupled) | 1 509 N·m/rad | 0.0343 kg·m² | 210 | **0.210** | 15 | 0.18 | 4 % | 1.1 % |
| 12 | The bottle against a floor overhead, 2 kg, at its end (100 kN/m, assumed) | 100 000 | 2.81 | 189 | **0.189** | 17 | 0.15 | 4 % | 0.9 % |
| 13 | The canister's nozzle on the ground (100 kN/m, ζ 0.2, assumed; the worst other way 0.44, S 0.68) | 100 000 | 0.61 | 404 | **0.40** | 7.8 | 0.57 | 14 % | 4.1 % |
| 14 | A motor's can, the worst way (200 kN/m across its axis, 12 kN/m along it, ζ 0.1) | 200 000 | 0.78 | 507 | **0.51** | 6.2 | 0.49 | 12 % | 6.4 % |
| 15 | A leg's stub in its jaws, the worst way (308 kN/m across, ζ 0.2) | 308 000 | 0.98 | 562 | **0.56** | 5.6 | 0.77 | 19 % | 7.9 % |
| 16 | An arm's edge, the worst way (310 kN/m in its plane, ζ 0.1) | 310 000 | 0.83 | 610 | **0.61** | 5.2 | 0.64 | 16 % | 9.3 % |
| 17 | The stack or the electronics at a capsule's end, the worst way (1 MN/m, ζ 0.1, assumed; legs off 0.744, S 0.77) | 1 000 000 | 1.86 (3.49) | 733 (535) | **0.73** (0.54) | 4.3 | 0.75 | 19 % | 13.4 % |

**What task 1.1 moved, and why** (measured against the hand sums this table carried before):

- **Rows 3, 7, 11: the side chains are coupled with the rock.** The four anchors across the tips, 4·k_h·h² = 140 N·m/rad at h 0.192 m under the centre of mass (206 at 2 kg), add to the legs' 1 424, and the rock drags the sway with it: roll 0.209 and pitch 0.206 against 0.202 and 0.19; the posts' anchors (9 kN/m at 39 mm) add 54 N·m/rad to row 11 (0.210 against 0.20).
- **Rows 4–6: the grip's stick and the across chain.** At rest the shaft's grip sticks, 0.5·k_u in parallel with the unloading line, and the across chain at the tips' depth carries about as much rock as the vertical (114 against 129 N·m/rad on the loading line): 0.127–0.142 against 0.11–0.12, 0.085 against 0.06, 0.182 against 0.16. Every soil state still sits under the rigid face's 0.209 (the stiffest, 0.191, at `max_sink_m` in dry sod and rubble).
- **Row 9: a tube pushed across at its foot** carries the body's rotation as well: m_eff 0.45 kg, not 0.75–1.0; 0.121 against ≤ 0.09.
- **Row 12: the bottle's end overhead,** 113 mm fore of the centre: m_eff 2.81 kg, not 3.3–5.96; 0.189 against 0.13–0.17.
- **Rows 14–17: the worst way** (120 normals at each end) finds a smaller m_eff than the one direction of the hand sums, and the build's inertias differ from the records by up to 3 %: 0.51 / 0.56 / 0.61 / 0.73 against 0.49 / 0.55 / 0.60 / 0.68; the worst S is 0.77, the jaws' and the stack's with the legs off, against 0.74.
- **The bounds hold everywhere:** 0–3 kg, legs on and off (435–444 pairs and modes a build with the legs, 81–90 without); the worst ground pair is 0.210 (the posts' roll, legs off), the worst pair 0.744 and the worst S 0.771 (the stack, legs off). The legs 64 times stiffer put the bearing rows at 1.15–1.60 and 4–13 pairs past their bounds.

Soil in series can only soften a leg: its stiffest state is the unloading line after a deep sink, and the series never passes the leg's own 17.6 kN/m (rows 4–6). The firm layer past `max_sink_m` adds 1e8 N/m³ × A_t = 2 827 N/m, soft.

## 3. The diagnosis

**3.1 Nothing is unstable.** The worst pair sits at 19 % of the limit (rows 15 and 17), the legs at 3–8 %.

**3.2 The legs, the soil and the sockets are resolved.** The drone on its legs has ω·dt 0.085–0.21: 15–37 steps a half cycle, and a touch or a release that moves an impact's energy by at most 1.1 %. The lateral chain is softer still (row 7), and the play adds no stiffness (row 8). The massless tube in its socket carries no mode of its own.

**3.3 The frame's own shapes on rigid faces are coarse** (rows 13–17): 4–8 steps a contact, and 4–14 % of an impact's energy lost or gained at its make and break. They meet the ground only in a crash or a tip-over, and their stiffnesses are assumed (LA-031: 1 MN/m "the frame's own", 100 kN/m "straps, which give"), with a band far wider than 11 %. This is the only energy the step can make; no run in the records shows a gain on the legs.

**3.4 The faults on B1's list, each from its evidence:**

| Fault | Evidence | Cause | Closed by |
|---|---|---|---|
| The rattle at rest | The range golden ends at 15.5–16.3 mm/s after 12 s against its 10 mm/s (measured: `w17-four-legs` 1.3, the w25 triage); a four-tip start swayed 4.0 mm and 0.55° in two unarmed seconds (measured, w24 1.1) | Row 8: inside the play nothing holds the body and nothing dissipates (LB-001). A sway of 16 mm/s is 0.6 mJ, which a frictionless clearance keeps; the tube's own damping is η/2 = 0.0005 | §5 |
| The sod's settling time | At rest after 2.0 s against the target's 1 s (measured, `w17-four-legs` 1.3: "the play rocks the body") | The same | §5 |
| The 1.7 N·m one-step jump | `flightbench --probe`, ledger §0: 1.707 N·m against 0.51 | No jump (§3.5) | §7.6 |
| P1, P2 | Contradicted at model 85 on the skids (W9 audit); never measured on the tips (`w17-four-legs` 1.3: "PHY-03's rates … were not run") | Unproven. `LiftoffTests.AHeldLegTipsTheHorizonAndLetsGo` flies the skids' fixture | §7.1 |
| P7, the crust's bounce | The contact golden's one held bounce; "hold or cut on each ground" never built (ledger gap 9) | Unproven per ground | §7.2 |
| P9 | G1's runaway lever was cured by the anchors' reach (model 86); G2 was measured on PVC-U legs (4.4 N at the tip against aluminium's 21.9 N) | Unproven on four legs: `SlopeTests` and `LandingTests` fly the skids' fixture (LB-076) | §7.3 |
| The side-wind tip-over, `TipsInTheSoilHoldAPushAcross` | Red since the refactor's base | The test holds 0.92 of the weight in an 8 m/s side wind: 4.7 N on the ground against a push of 4 N at 0.21–0.27 m. By statics that is the tip-over line of today's 0.284 m stance (§7.4) | §7.4 |
| `ALandingOnSodHasTheDronesWeight` | Red since `w17-four-legs` 1.3 | The settle (above) | §5, §7.2 |
| `TwoSeedsStartDifferentlyAndOneReplays` | Green since model 111 (it left `known-red.txt`) | The start at rest (D-148) | stays green |
| D-151 | Found no bug (the only lean past 16.8° struck and broke both raised blades); the test's press loop is unfinished | A test owed | §7.7 |

**3.5 The "1.7 N·m jump" is the probe's own kinematics.** The probe (`ContactProbeCase.Sliding`) does not fly: it prescribes a slide with a rock of ±0.02 rad at 2 Hz and holds the lowest sphere at the static sink. As the rock passes level at θ̇ = 0.02 × 2π × 2 = 0.2513 rad/s, the far end's sphere of a rear corner loses depth at 2·z_e·θ̇ and its joint's sphere at (z_e + z_j)·θ̇, so that corner's Σk·δ·z changes per step by

k·θ̇·dt·(2z_e² + (z_e + z_j)·z_j) = 52 300 × 2.513e-4 × (2 × 0.22² + 0.3225 × 0.1025) = **1.707 N·m** (derived)

with the skids' 52.3 kN/m, their ends at z 0.22 m and their joints at 0.1025 m. That is the measured number to four figures. The limit, a fifth of LegK·sink·z_e = W/4 × 0.22 = 2.55 N·m, does not scale with the stiffness, so the check fails for any leg stiffer than 15.6 kN/m whatever the law does. The probe reads `skid_right` and cannot build the four-legs drone at all. What it was meant to guard (PHB-05's first lesson: a support moment that changes smoothly) is restated on the real law in §7.6.

**3.6 The real discontinuities of the law, by size:**

| What | Size in one step | Kept or closed |
|---|---|---|
| A capsule's touch handed whole to its sphere (model 100's `SameSupport`) | 51.3 N at a hair's touch (measured, w25) | closed at model 112 (by depth); §7.6 keeps it as the known-wrong |
| The damper at first touch, c·v | 59 N a leg per m/s on a rigid face; 9 N on sod, where the soil's damper is in series | kept: physical for the massless leg (the arm's tip stops within 0.6 ms on the tube's EA/L, so the arm's deflection rate is the body's speed within a step) |
| Stick to slip, (μs − μk)·Fn | 0.1·Fn on the ground's pairs | kept: Coulomb's own |
| A held foot let go at its reach γL | at most the socket's 21.8 N across | kept: the foot tearing out; rare |
| A touch that begins inside a step | k·v·dt: 17.6 N a leg per m/s | the step's resolution (§3.2) |

## 4. The decision

### 4.1 The two fixes offered, by the numbers

- **A sub-step of the contact** (forces, the rigid body and the depths against the latched planes, four times a step with the controller's loops, one world sweep a step). It would take ω·dt to 0.05 on the legs and 0.17 on the worst frame pair. It closes nothing in §3.4: the rattle and the settle need friction, the jump is the probe's, the rest is unproven, not wrong. Its cost is three more passes of `ContactModel.Forces` on every step that touches: 42–51 µs at the pass's mean and 190–215 µs at its p99 (measured: the refactor's audit of a pilot flight, 14–17 µs mean and 64–72 µs p99 a pass), against PLT-04's 300 µs p99 for the whole step, at liftoff and landing, where the line and the stems cost most.
- **An implicit update of the stiff pairs.** A backward step multiplies an undamped mode's amplitude by 1/√(1 + (ω·dt)²) each step: over a leg's half cycle at ω·dt 0.135 the bounce keeps 0.65 of its energy (derived: e^(−π·ω·dt/2) in amplitude). That is a damper nobody built, in the one place the pilot's own account needs the stored energy back (V§2.6). A non-dissipative implicit rule needs a Newton solve across the play, the anchors and the soil's two lines for six degrees of freedom, and buys what the sub-step buys.

### 4.2 Proposed decision (the text for `docs/decisions.md`)

> ## D-TBD The contact keeps its 1 ms step, by a rule and a proof; the sockets get their friction and the soil its own damper · Proposed
> The pilot's scope (B1) asked for the contact's modes against the step, then one fix: a sub-step or an implicit update.
> - **Found:** no contact pair is unstable. The step's limit is (ω·dt)² + 2c·dt/m_eff < 4; the drone on its legs is at 0.08–0.31 (ω·dt 0.10–0.20, 16–31 steps a half cycle), on soil lower; the worst pair, a broken leg's stub in its jaws, is at 0.74. A make or a break moves an impact's energy by at most ¼(ω·dt)²: 1 % on the legs, 4–11 % on the frame's own shapes in a crash.
> - **The step stays.** Neither fix is flown. An implicit update would take a third of every leg bounce; an always-on sub-step would cost 45–200 µs on every step that touches and close nothing.
> - **The rule:** a pair that can bear the drone at rest, at liftoff or in a landing (the legs, the soil, the sockets, the stand) keeps ω·dt ≤ 0.316, so a touch or a release costs at most 2.5 % of its energy; every pair keeps ω·dt ≤ 0.775 (15 %) and its test value under 1, a quarter of the limit. A test builds the table from the files and fails on a pair past its bound (both bounds assumed, named).
> - **The proof:** the contact chain alone, flown at 1 ms and at 1/16 ms, agrees within 3 % on the peak load, the rebound, the sinks and the rest; a leg 64 times stiffer does not.
> - **The remedy, if a later change trips the rule:** four fixed sub-steps of the contact forces and the rigid body with the controller's loops, the depths read against the latched planes, one world sweep a step, by its own decision with its measured cost. The step itself is never varied (PHB-01).
> - **What was wrong was in the laws and in the evidence.** The sockets' play had no friction: each tube's offset is now held by Coulomb friction at its seat, μ·|P|·g/L at the tip, with the published values for printed PETG on metal (0.27 static, 0.15 kinetic). The soil's damper under a tip was a carried number 2 to 20 times what a small disc radiates into its soil; it is derived now. The "1.7 N·m jump" was the contact probe's own rocking times the leg's stiffness. P1, P7 and P9 are proven on the drone the pilot flies, each against a known-wrong; the skids' drone stays only as the fixture of its own machinery.
> - **Stays assumed, and why:** each tip's set-down load of 1 to 1.5 times its share (`leg.setdown`): no measurement of a hand setting a drone down exists; the liftoff harness prints the rates at 1–1.25, 1–1.5 and 1–2. The leg's damper along its tube (ζ 0.2): its own parts give 0.02, and the rest of a landing's loss sits in the strapped cargo, whose mounts are not validated yet.
> - **Written off by numbers:** the frame's own shapes in a crash (up to 11 % of an impact's energy, on stiffnesses assumed within a far wider band, LA-031); the arm tip's 850 Hz on the tube, which no step under 20 kHz carries and the arm's modes stand for; the tangential ratio's uses outside the tip's face (under 5 % of a 4 Hz sway, under 0.1 mm of stick).
> - **Numbers taken:** D-TBD; physics model TBD; header tag TBD.

### 4.3 If the proof fails

If task 1.1's refined-step runs disagree with the 1 ms runs beyond the tolerance on a ground pair, the rule's remedy is built instead of argued: `FlightCore.Advance` runs N = 4 fixed passes of [`ContactModel.Forces` at h = 250 µs → `RigidBody.Step(h)` with the step's other forces held → the pairs' depths against their latched planes and held ground samples at the new pose], then `Sense` once from the step's start pose. `ContactModel` already takes its step as a constructor value (`LoosePieces` flies it at 250 µs for the same reason: an 18 g tube at ω·dt 1.4). That would be a new unit with its own golden audit; it is not in `tasks.md`.

**Measured by task 1.1: the proof fails on rigid ground, so this remedy is owed.** The chain alone (`ContactStepTests`, the legs alike, gravity only) at 1 ms against 1/16 ms: dry crust and dry meadow sod agree within the spec's tolerances; asphalt does not. The peak leg load is 3.5 % high at 0.5 m/s (68.9 against 66.6 N) and 3.9 % at 1.0 m/s (129.6 against 124.7 N), the rebound 2.3–2.5 % high; the 10° tilted touch 6.4 % on the load and 3.5 % on the rebound, with 7.1 against 5.3 mm of slide; a 0.3 m/s slide along 30.9 against 26.3 mm; saturated sod at 1.0 m/s rebounds 9.9 % high (4.8 mm/s, and never at rest in 2.5 s either way). Cause (derived, the size checked by the convergence): the leg's explicit damper reads the speed half a step behind the spring, about c·a·dt/2 = 1.3 N of the 2.3 N at 0.5 m/s, plus where in the step the touch falls; both first order in ζ·ω·dt. At N = 4 every drop is within 0.2–0.5 % of N = 16 on the loads and the rebound and the slides settle by N = 8, so N = 4 meets the tolerances. The leg 64 times stiffer moves the level drops' rebound only 0.5–4.6 % (10.9 % on saturated sod, where the nominal leg already moves 9.9 %), so the spec's known-wrong passes for the wrong reason; its peak load does fail (1 296 against 1 109 N at 1.0 m/s on asphalt, 17 %) and is the criterion to keep.

## 5. The sockets' friction (LB-001, LA-006 across the tube, LA-007, LA-024)

### 5.1 The joint

Photo W (D-119, D-120): a 6 mm aluminium tube pushed into a printed socket under its arm, 16.5 mm deep (g, derived from the socket's part), free below it for L = 0.2145 m (derived); "the clamps tend to play" (pilot). The class prints such parts in PETG (published: two listings of printed PETG legs for 10-inch frames, `class-legs.md` [3], [4]; `drone.json` already holds Prusament PETG's sheet for the socket's modulus and interlayer strength).

- **The clearance (LA-007).** A bore with a diametral clearance c lets the tube turn c/g: the file's play 0.012 rad (0.006–0.024) is c = 0.2 mm (0.1–0.4) over g. Published hole accuracy supports the band: on an industrial FDM machine, holes up to 18 mm print undersized within 0.2 mm and round within about 0.1 mm flat and up to 0.28 mm upright (Knoop and Schoeppner 2017, Figures 6a and 7a), and an earlier study found deviations often outside the maker's ±0.127 mm (Sudin et al., as cited there). A bore drawn 0.2–0.3 mm over the tube then leaves 0.1–0.4 mm (derived; a desktop printer in PETG assumed no better).
- **Where it rubs.** A push along the tube bears on the tube's top end at its seat with the leg's axial load P (the legs' law already holds that "a push never loads the grip: the tube's top bears"). When the tip is pushed across, the tube pivots on the socket's mouth and its top end slides across the seat against μ·|P|. Moments about the mouth: F_tip·L = μ·|P|·g. Past its clearance the tube bears on the bore's walls and bends, as now.
- **The friction pair (LA-024).** No measurement of printed PETG on aluminium was found. Published for the pair's kind, dry:
  - static, printed PETG on steel: a friction force of 8 N at 30 N, 150 % more at 70 N: **0.27 and 0.29** (Stoimenov et al. 2024, §3.1; a pin's flat ground to Ra 0.12 µm, 120 s of dwell);
  - static, PET on a smooth aluminium plate at 1.6 kPa: **0.22–0.30** at 24.6–33.4 °C, mean 0.27 (Aduli 2023, Appendix B, Table 1; PET is PETG's base polymer);
  - kinetic, printed PETG flat on C45 steel: **0.127–0.171** at 50 and 150 N, 0.1 and 1 mm/s (Brăileanu et al. 2023, Table 4);
  - if the tube's end seats on the carbon arm instead of the socket's floor: carbon/epoxy on aluminium starts at about 0.23 (the abstract's record of a 2004 Tribology International paper; full text not read), inside the same band.
  - **Taken:** μs **0.27** in [0.22, 0.30] and μk **0.15** in [0.13, 0.17] (published; that a drawn aluminium tube rubs as the steel counterfaces did is assumed: in both pairs the printed polymer, 37 HV in Stoimenov et al., is the softer body).

### 5.2 The law

Each leg c keeps its tube's offset in its socket, **u_c**, a vector across the tube in body axes with |u_c| ≤ ρ_c = ½·play_c·L (the stop, as now). Each step, with lat the foot's push across the tube before the play (what `Played` takes today), k the leg's give across with its anchor in series as the last step left it (`_side[c]`), and P the leg's axial load of the last step (`_lastAxial[c]`, as the lever's softening reads it):

- the holds: F_s = μ_c·|P|·g/L and F_k = (μk/μs)·F_s, μ_c the leg's own drawn `clamp.friction` (its existing draw in `leg.strength.<leg>`);
- e = lat − u_c, f = k·|e|;
- stuck, if f ≤ F_s (or f ≤ F_k while it was sliding): u_c stays;
- else it slides to u_c = lat − e·(F_k/f), so the chain carries F_k;
- the stop: if |u_c| > ρ_c, u_c = u_c·(ρ_c/|u_c|) (the wall bears; the rest of the push bends the tube);
- the push across the tube that the lever and the anchor see is lat − u_c.

With F_s = 0 (no axial load, or a file with no kinetic value) the tube lies where the push puts it: the code takes today's `Played` branch, the same operations and bits, and keeps u_c = lat − Played(lat). So the first step of a flight (no last load yet) leaves each tube unloaded where the start's rest put it, the start's own solve does not change, and a leg in the air is free in its play.

- **One explicit pass a step** on the last step's k and P. The lag is one step of a chain at ω·dt 0.03 (row 7); the hold lags a landing's axial load by at most μs·(g/L)·k_leg·v·dt = 0.37 N per m/s.
- **A leg with several touching points** moves its one offset by its deepest point's push; the others read it.
- **No new stiffness:** stuck, the chain is the chain row 7 has. The slider is quasi-static, as the massless tube is.
- **Left out, with its size:** the walls' friction round the bore at a stop (it would hold the offset's direction within about 0.13 mm at the tip, derived: μ·27·(D/2)/L of the radial push); the tube's square end rocking on its seat (a conservative P·r_o/L = 0.014·P across at the tip, 0.17 N at rest, if the end seats flat, which photo W cannot show); the pinch of the socket's screw (taken as nil: a screw that pinches leaves no play).

### 5.3 What it does, by hand (1 kg of cargo: 4.958 kg, 12.16 N a leg at rest)

| | Value | |
|---|---|---|
| g/L | 0.0769 | derived |
| The hold at the tip, static and kinetic | 0.0208·|P| and 0.0115·|P| | derived |
| At rest, a leg | 0.253 N static, 0.140 N kinetic | derived |
| At rest, four legs | 1.01 N: the body stays put under any push across below it | derived |
| At a touchdown's 48 N a leg (`w17-four-legs` design §3, dry sod at 0.5 m/s) | 1.0 N a leg | derived |
| As a leg unloads at liftoff | to nothing with P: the sockets go loose as the drone gets light | derived |
| The work of one crossing of the clearance, a leg | μk·|P|·c = 0.15 × 12.16 N × 0.198 mm = 0.36 mJ (the same as F_k over 2ρ) | derived |
| Four legs | 1.44 mJ a crossing: a sway of 24 mm/s stops within one | derived |
| The range golden's 16 mm/s (0.63 mJ) | gone within half a crossing | derived |
| A sway of 50 mm/s after a landing (6.2 mJ) | about 4 crossings, under 0.5 s | derived |

- **Randomness:** none new. `clamp.friction` is already drawn per leg within its bounds and logged; its bounds become the pair's (§5.4). `leg.play` is unchanged.
- **Logged:** the header's legs entry gains the kinetic value in an entry of its own (tag TBD); a log without it reads no friction in the play. The step record does not change; `ContactModel.SocketOf(corner)` gives a test the offset, the hold, and whether it slides or stands at its stop.
- **Determinism:** + − × ÷ √ only; two `Double3` and a flag a leg; 0 B.
- **Cost:** one square root and about 40 basic operations a leg on a step that touches: under 0.2 µs against the pass's 14–17 µs (derived; measured by `flightbench --replay-step --phases` on a ground flight, before and after).

### 5.4 The file (`assets-src/drone/drone.json`)

| Field | Today | Becomes | Row |
|---|---|---|---|
| `legs.clamp.friction` | 0.30 assumed, [0.20, 0.40], argued for a PVC-U tube | **0.27 published**, [0.22, 0.30], the note for aluminium on printed PETG with §5.1's sources | LA-024 |
| `legs.clamp.friction_kinetic` (+ `_bounds`) | none | **0.15 published**, [0.13, 0.17] | LA-024, LB-001 |
| `legs.clamp.play_rad` (+ bounds) | assumed | the same values, **derived** from the clearance c 0.2 mm [0.1, 0.4] over `grip_length_m`, with Knoop and Schoeppner 2017 | LA-007 |
| `contacts.friction_stiffness_ratio` | 0.5 assumed | **0.8235 derived**: 2(1 − ν)/(2 − ν) at the tip's ν 0.3 | LA-009 |

- The jaws' own law (letter T's wing-nut clamp: slip at 2μP, twist at μ·P·D, the bed's friction at the foot) reads the same `friction`, so its holds fall by a tenth (the bed's 8.1 N at the foot to 7.3 N) and its per-leg spread narrows. That law still stands for a clamp photo W does not show; it is listed in §11.
- `drone_skids.json` is not touched: it has no play, so no socket friction, and it keeps its 0.5 and its 0.30.
- Stale wording goes with it: `LegDamage.cs`'s two notes that still say PVC-U (the stiffness spread's, the kink's), and `physics_materials.json`'s steel row, which quotes "a leg's own spring (2e4 N/m in the first attempt's probe)" where the file's leg is 17.6 kN/m.

### 5.5 The tangential ratio (LA-009)

For a rigid punch on an elastic half-space the normal stiffness is 4Ga/(1 − ν) and the tangential 8Ga/(2 − ν) (Mindlin 1949; the tip's unloading stiffness is already Sneddon's normal one): their ratio is 2(1 − ν)/(2 − ν), between 0.667 and 1. Measured on rough metal interfaces, the ratio at the start of tangential loading is about Mindlin's (Parel, Paynter and Nowell 2020, abstract). At the tip's ν 0.3 (assumed, a loam's drained 0.25–0.35): **0.8235** (0.79–0.86 over that band).

What moves (derived), and what does not:
- the hold limits (μ·Fn + c_a·A + P(z)) do not depend on it;
- a leg's give across on a rigid face: 953 → 996 N/m, the sway on four feet 4.41 → 4.51 Hz at 1 kg;
- on dry meadow sod at rest: 821 → 904 N/m, 4.10 → 4.30 Hz; a held foot travels 1.1 mm less before a 10 N hold slips;
- the shaft's grip stick and the body shapes' anchors: their elastic travel at the hold is under 0.1 mm at either value.

One constant serves four uses. It is derived for the first (the tip's face in soil). For the others it is a stand-in whose effect is under 5 % of a 4 Hz sway (legs on a rigid face, where the foot's own compliance is nil against the tube's) or under 0.1 mm (the shaft, the body shapes): written off by those numbers in the D-entry.

## 6. The soil under a tip

### 6.1 Its damper, derived (LB-017)

`damping_ns_per_m3` is "carried" from the first attempt (1.8e5–4.4e5 N·s/m³), and its own note expects it to fall where it overlaps the plastic loss. What a small rigid disc on an elastic half-space really gives off is its radiated wave: the vertical dashpot of a footing of area A is

c·A = 3.4·a²·√(G·ρ)/(1 − ν), so per area **c_s = 3.4·√(G·ρ)/(π·(1 − ν))**

(Lysmer's analog, as Gazetas 1991 tabulates it; to be read by task 1.6), with G = E/(2(1 + ν)) and E = α_E·q_t, the modulus the tip's unloading already uses (α_E 2.5 published, ν 0.3 assumed), and ρ the set's own bulk density. At the tip's low frequencies (ω·a/V_s about 0.01) the dashpot does not depend on frequency.

| Set | q_t, MPa | ρ, kg/m³ | c_s derived, N·s/m³ | carried | ratio |
|---|---|---|---|---|---|
| meadow sod, dry / wet / saturated | 1.5 / 0.45 / 0.225 | 1 200 / 1 450 / 1 747 | 6.4e4 / 3.9e4 / 3.0e4 | 3.7e5 | 0.17 / 0.10 / 0.08 |
| dry crust, dry / wet / saturated | 3.0 / 0.9 / 0.45 | 1 450 / 1 700 / 1 903 | 1.0e5 / 5.9e4 / 4.4e4 | 2.5e5 | 0.40 / 0.24 / 0.18 |
| dirt track, dry | 4.0 | 1 600 | 1.2e5 | 2.5e5 | 0.49 |
| tilled, dry / saturated | 0.4 / 0.06 | 1 050 / 1 654 | 3.1e4 / 1.5e4 | 3.3e5 | 0.09 / 0.05 |
| rubble, dry | 5.0 | 1 400 | 1.3e5 | 2.4e5 | 0.53 |

(derived: c_s = 1.546 × √(0.9615·q_t·ρ) with the file's values.)

- **What it changes, by hand.** At a 1 m/s touchdown on dry sod the damper's push on the face falls from 10.5 N to 1.8 N, beside a static 17 N at 10 mm: the carried number had the soil take 35–70 % of a touchdown's energy as a viscous push on `w17-four-legs`' 10 mm tips (its design, risks), which a soil does not do; the tips now sink to where the soil's own resistance and the weight's work balance. At rest on dry sod the tips' damper (the face and 7.2 mm of gripped shaft, 1.64e-4 m²) falls from 61 to 10.6 N·s/m, in series with the leg's 59: 29.9 → 9.0 N·s/m a leg, and the rocking's ζ from about 0.3 to 0.09 (its time constant 0.03 s → 0.10 s).
- **The bounce on soft soil stays small.** With no soil damper at all a 0.5 m/s touchdown on dry sod (1 kg) sinks 22 mm on 0.43 J a leg; the face gives back ½·K·z_m·δ_e = 0.033 J and the leg's own spring 0.042 J, and the weight's work on the way up takes 0.047 J: a rebound of at most 2.2 mm, about 1 mm with the leg's damper (derived). On crust and the track the bounce grows. `w17-four-legs`' target of 2 mm on sod was derived on its 10 mm tips with the carried damper; task 1.8 re-derives it.
- **The file.** A new derived field a set, `tip_damping_ns_per_m3`, read by the tips; the loader refuses a value off its formula. `damping_ns_per_m3` stays as the half-skids' (the fixture's) column, untouched. Evaluated at the reference depth z_ref; at the start's shallower sinks the radiated value is 0.5–0.65 of it (assumed constant with depth; stated in the note). The gripped shaft's own radiation, ρ·V_s per area, is 0.65 of the face's; the law's one value over both is kept (within ν's and ρ's own bands).

### 6.2 Its other rows (LB-002, LB-003, LB-015, LB-016, LB-018)

Each is an assumed number with a source named in part B from memory. Task 1.7 reads each source, pins the table or figure, and either sets the row from it (labelled published or derived) or leaves it assumed with the scope's two sentences (why no data exists, what the number does). Nothing is fitted to the liftoff's rates or to a landing.

| Row | What | To read (as part B names it) | Output | Known-wrong or check |
|---|---|---|---|---|
| LB-016 | Each soil's `tip_resistance_pa` at 25 mm (0.4–5 MPa) | Cone-index values by soil state (Ayers and Perumpral 1982; ASABE S313.3 and EP542; Bengough et al. 2011), and a published factor from the 30° cone to a flat 6 mm end | A table a Village class naming the source's row; the file's value inside it or moved to it | `TipTests`' sinks follow by the law's own formula |
| LB-002 | The straight line q(z) = q_t·z/z_ref | The sinkage exponents of loams (Wong 2008, Table 2.3) and cone-index profiles over 0–50 mm | The band of n; the sink at the static share and at a 1 m/s touchdown for n at the band's ends against n = 1 | If the band holds 1, validated with that difference stated; a law with n ≠ 1 is not in this change |
| LB-003 | The shaft's friction ratio r_s 0.01 (0–0.04) | Friction ratios by soil type (Robertson 1990; Lunne, Robertson and Powell 1997) and shallow pull-out tests for the halving | r_s pinned with its band | The harness's no-grip known-wrong (§7.1) |
| LB-015 | Rain's factors: resistance ×0.3 and ×0.15, suction 3 and 5 kPa, adhesion 2 and 1 kPa, release 2 and 3 mm | Cone index against moisture (Ayers and Perumpral 1982); soil-to-metal adhesion against moisture (Fountaine 1954; Gill and Vanden Berg 1968); breakout suction (Vesic 1971) | Each factor from its curve | The harness's dry-rows-in-rain known-wrong (its number 2) |
| LB-018 | μs and μk on each soil, two rows above the published band because they "held the foot's ploughing too" | Interface friction over the soil's own for smooth and rough metal (Potyondy 1961); the wet phases (Nichols 1931) | New fields `tip_friction_static` and `tip_friction_kinetic` for the aluminium tip's face, without the ploughing the shaft's own soil (Matlock) now carries; the polymer parts' columns stay | §7.3's slope rows and §7.4's push print the hold with and without the overlap |

- The tips' new fields leave the fixture's columns alone, so every kept audit on the skids keeps its table (LB-150): `bearing_n_per_m3`, `cohesive_share`, `unload_ratio`, `damping_ns_per_m3` and their wet factors are declared the half-skids' data in the file's "about".
- **LB-004** (each tip set down under 1–1.5 times its share) has no data anywhere: the pilot's account is the only check. It stays assumed by the D-entry, and §7.1's harness prints what the band does.

## 7. How each item closes

**Every proof flies the pilot's drone** (the orchestrator's call on LB-076): `drone.json` on its four tips with the legs on, on the stand's posts with the legs off. The skids' drone (`drone_skids.json`) is a declared fixture: it flies only the tests of the skids' own machinery and stands as a known-wrong where a test names it.

Two known-wrongs recur. **Legs alike:** every per-leg draw at its nominal (`leg.setdown` 1.25 each, `leg.play`, `leg.stiffness`, the strengths), the balance centred and the motors alike, set on the flight's own spec, so only the ground and the touch differ between corners. **Rigid ground:** the same flight without `surfaces.json`, on the ground's plain Coulomb pair (the liftoff harness's known-wrong 4, `TipScenarios`' `tips: false`).

### 7.1 P1, P2: a liftoff leaves one leg behind, more often on soft and wet ground

- **The mechanism that is built:** each tip's hold on the way out is the shaft's grip r_s·k_t·πD·z²/2, wet its adhesion c_a·πD·z and its face's suction; the depths differ by the start's `leg.setdown` draws, the balance and the landing before. With the sockets' friction the legs also go loose one by one as they unload.
- **By hand, on today's 6 mm tips at 1 kg** (derived; `w17-four-legs` design 2's formulas with the file's rows as they stand; the last held corner carries I/(I + m·r²) = 0.19 of the thrust's excess on today's stance; the thrust's rise is the pilot's own, 0.72 /s Sunny and 0.41 /s in rain, measured in `w17-four-legs` design §1.1):

| Ground | Sink at the start (1–1.5× the share) | A leg's hold | The deepest leg over the next | Alone for | Turn in that time |
|---|---|---|---|---|---|
| dry meadow sod | 7.2–10.2 mm | 0.29–0.59 N | up to 0.30 N | about 45 ms | about 0.1° |
| wet meadow sod | 24–35 mm | 1.9–3.4 N | up to 1.6 N | about 400 ms | 0.5° within 35–47 ms |
| dry dirt track | 2.7–3.5 mm | 0.11–0.18 N | up to 0.07 N | about 10 ms | none to see |

  So the pilot's order (sometimes, more often on soft ground, most of the time in rain) follows from depth and wetness; rain meets design 13's 20 ms and 0.5°; dry ground meets it only after a rougher landing (a 1.5 m/s touchdown on dry crust leaves 15 mm and a hold of about 2.5 N: 0.5° in about 40 ms). §6's rows move these numbers with them (a deeper sink under the derived damper, a pinned r_s).
- **The test:** `flightbench --ground 20` (the liftoff harness as built: nine spots, three weathers, a vertical and a glide touch) on the new model: design 13's targets on the lone corner and on "one or many", and its known-wrongs 1–4, with three more:
  - **legs alike:** on the vertical touches no corner holds alone (four equal tips let go within 3 ms, a turn under 0.1°), and the lone rate on soft ground in rain falls below the model's by the 95 % margin;
  - **no grip** (r_s 0, LB-003): no leg is held on dry ground at all, so "sometimes on firm dry ground" fails;
  - **the set-down's band** (LB-004), printed, not judged: the rates at 1–1.25, 1–1.5 and 1–2.
- In the suite, `LiftoffLegsTests` on the repository's drone: 20 seeds on saturated meadow sod in the Severe thunderstorm, with the legs-alike and rigid-ground known-wrongs.
- **If a target misses,** it is reported with the hold it lacked and r_s's band (`--ground N --shaft r`), as `w17-four-legs` design §4 rules: a missing mechanism, never a moved number.

### 7.2 P7, the crust's bounce, the sod's settle: held sticks bounce, a cut stays

- **The mechanism:** the rebound is the leg's and the soil's returned energy. With the sticks where a steady 0.5 m/s descent had them the thrust is the weight (and 1.4 % more in ground effect at the hub's 0.27 m, Cheeseman–Bennett), so a rebound of e·v keeps rising; with the throttle cut it comes back under g.
- **By hand** (derived; `contact_step.py`: a quarter of the 1 kg drone on one leg, the 6 mm tip's face in series with its damper c_s·A_t, the carried and §6.1's derived damper): asphalt e 0.51–0.55, a cut 0.5 m/s landing rebounds 3.4 mm and a 1.0 m/s one 15.4 mm (the chain at 1/16 ms: 3.6 and 15.2 mm); the dirt track e 0.52–0.60; dry crust e 0.45–0.49; dry meadow sod 1.5 mm at 0.5 m/s on the derived damper (0.8 mm on the carried); wet sod e about 0.2 to the face, under 1 mm at 0.5 m/s before the grip, and the wet tips hold 1.9–3.4 N a leg against a ground-effect excess of 0.7 N: held sticks stay down in mud.
- **The tests** (`HoldOrCutTests`, the repository's drone, seeds as written in the test):
  - on asphalt, the dirt track, dry crust and dry meadow sod, a steady 0.5 m/s descent with the sticks frozen through the touch leaves the ground again within 1 s, clear for at least 0.3 s and at least 20 mm up; with the throttle cut at the touch it stays (on dry sod a rebound of at most 3 mm and at most 2 contacts lost: target 6 on today's tips, hand 1–2.2 mm, §6.1);
  - a cut landing's rebound is highest on asphalt, lower on crust, lowest on sod, and each is within 5 % of the refined-step reference of the same law (task 1.1);
  - at rest under 1 cm/s within 1.0 s of a level 0.5 m/s cut landing on dry sod (`TipTests.ALandingOnSodHasTheDronesWeight`).
- **Known-wrongs:** legs that return nothing (the leg's damper at its critical value) fail "held sticks leave"; rigid ground fails "a cut stays on sod" and the grounds' order; no socket friction (`friction_kinetic` 0) fails the 1.0 s rest.
- The rebound's height on a hard face rides on the leg's assumed ζ 0.2 (§9, LA-006): the tests assert the mechanics and the order, and print the heights over ζ 0.04–0.3.

### 7.3 P9: a slope tips the drone only where its weight does

- **Statics** (derived; 1 kg of cargo, the centre of mass 0.214 m over the tips, half the stance 0.1422 m): across or along a slope the rigid drone goes over past atan(0.1422/0.214) = 33.6° (31.5° at 2 kg, 0.232 m), on a diagonal past 43°. The legs' bend and play move the body about 7.7 mm downhill at 30° (6.1 N a leg over 953 N/m, and 1.3 mm), which takes 1.4° off. A leg carries 6.1 N across at 30° against its socket's 21.8 N: no leg parts on any slope the drone can stand on (G2 was PVC-U's 4.4 N).
- **The hold:** on wet meadow sod at 26° the weight's 21.3 N along the slope meets about 4 × 8.9 N of soil before the shafts (Matlock at a 24 mm sink) and 0.44 × 43.7 N of friction: 55 N, so it stands, with 7° to its tip-over. On Coulomb alone tan 26° = 0.49 is over μs 0.44: it slides.
- **The tests** (`SlopeLegsTests`, the repository's drone on the slope packages):
  - at rest, disarmed, on dry meadow sod at 10° and 20° across, along and on the diagonal: it stands, moved under 10 mm, tilted within 2° of the slope, no leg event; on wet meadow sod at 26° across it stands; on dry sod at 36° across it goes over;
  - a 0.5 m/s cut landing at 10° and 20° across and along ends on its legs within 2° of the slope with no leg event;
  - in every step of every row, the contacts' moment about the centre of mass is at most Σ|F| × 0.5 m.
- **Known-wrongs:** rigid ground slides at 26° in rain where the soil holds; the anchors' reach off (`AnchorReach`, model 85's) breaks the moment's bound.
- `flightbench --slopes` prints the same rows and, for a 10 m/s crash into a slope, how far any shape lies past the ground against its own compression (the ledger's gap 14).

### 7.4 The side wind: no sled, and a tip-over where the statics put it

- **Statics** (derived; 2 kg of cargo, 58.4 N): at a thrust of 0.92 of the weight 4.67 N rest on the ground. Coulomb alone slides at 0.55 × 4.67 = 2.6 N; the drone goes over its lee tips at (0.1422/0.232) × 4.67 = 2.9 N plus what the windward tips' holds add: about 4–5 N. An 8 m/s side wind pushes 1.8 N on the body (½ρ·C_d·A·v², the file's side area) and more on the rotors, 4 N and over at 0.21–0.27 m: on the line.
- **First the cause, from the failing run:** task 1.8 prints the push and its height, the weight on the ground, the four holds and the controller's moment at the step the drone leaves its place, and names it a tip-over by the statics or a fault of the law.
- **The tests, restated in a window the statics leave open:** on saturated meadow sod (μs 0.33) at a thrust of 0.85 of the weight (8.8 N on the ground) an 8 m/s side wind is above Coulomb's 2.9 N and below the tip-over's 5.4 N before the wet tips' holds: the tips hold it within 0.05 m, and the known-wrong (Coulomb on the tips' faces alone) slides, the pilot's own case (F23, D-117). And the tip-over: at 0.92 of the weight on dry sod it stands in a 5 m/s side wind and goes over or leaves the ground in 14 m/s; the wind at which it first goes over, found by halving between them, pushes within 20 % of the hand balance of that run's own loads.

### 7.5 The handoff's flag: a 1.0 m/s drop with 1.5 m/s sideways parts a leg in 40 of 40 seeds

Realistic for the kit as modelled, not a bug.

- **What a socket takes** (derived): the print cracks across its layers at σ_i·π(D_s⁴ − D⁴)/(32·D_s) = 18 MPa × 2.603e-7 m³ = 4.69 N·m (3.64–5.73 over the published 14–22 MPa): **21.8 N** across at the tip (17.0–26.7). The tube's own first yield is 4.70 N·m and its plastic moment 7.0 N·m, so in an overload the socket goes at or before the tube's yield and always before its hinge.
- **Energy:** the drift carries ½·m·v² = 5.6 J (1 kg) to 6.7 J (2 kg). The four legs' chains store 4 × ½F²/k = 0.96 J at 21.8 N. The rest must go into sliding feet or into turning the drone over its feet.
- **The feet hold:** a foot slides only while μ·Fn is under the push; on asphalt that needs Fn < 44 N a leg, and a 1 m/s drop presses about 250 N at its peak. On soil the shaft's soil holds besides.
- **Tripping:** with the feet held the body turns over them at ω = √(4k/m_eff), m_eff = 1/(1/m + h²/I) = 0.84–0.90 kg (the build's roll and pitch inertias at 1 kg, 0.0464 and 0.0504 kg·m²): 67–69 rad/s. By the load across alone the chains reach the socket's moment at 1.46–1.51 m/s for four equal legs (1.1–1.8 over the print's strength). The axial load on the bent tube adds P·δ to the socket's moment, M = δ·(k·L + P): with the impact's 100–250 N still on the leg the same moment comes at a sideways speed of 0.7–1.0 m/s.
- So at 1.5 m/s sideways at least one socket cracks in every flight, and at 0.3 m/s none does (2.0 N·m at the worst timing, under the weakest print's 3.6). A rigid drone would need 1.18 m/s to go over held tips at all (derived: its centre of mass rises 43 mm over the tips' line), so on this stance a caught landing folds legs before it flips. The pilot's own model-103 landings touched at 0.45–2 m/s along: that is the flag for the gate, not a question about physics.
- **The test** (`DriftLandingTests`, 40 seeds a cell, a 1.0 m/s drop on asphalt and on dry meadow sod): no leg parts at 0.3 m/s sideways; at least one parts in 36 of 40 at 1.8 m/s; the speed where half the flights lose a leg lies in 0.6–1.7 m/s; every parted leg logs `SocketFracture` or a set before it. Known-wrong: frictionless feet (the ground's μ at 0) part none at 1.8 m/s.
- **What rides on assumed numbers:** the tube's 1 mm wall; that a cracked socket lets the tube go; the socket's section modulus as a plain ring.

### 7.6 No force appears between two steps without a cause

- **The test** (`ContinuityTests`): the real `ContactModel` of the repository's drone is driven through the probe's path (1 s along a floor at (1, 0, 2) m/s, yawed 0.3 rad, rocking ±0.02 rad at 2 Hz, the lowest tip at its static sink), on a rigid floor and on dry meadow sod. In every step each corner's force changes by at most k·|δ̇|·dt + c·|δ̈|·dt and its moment about the arm plane by that times its lever, with 10 % over, apart from the named jumps of §3.6 (a stick that slips: at most (μs − μk)·Fn; a first touch: c·v), each counted and bounded.
- **Known-wrong:** `SupportByDepth` off (model 100's whole carry) breaks the bound by its 51 N.
- **The explanation as a test:** the hand formula of §3.5 gives 1.707 N·m ± 0.005 for the skids' fixture's numbers.
- **The probe** (`ContactProbeCase`): built on the four-legs drone (its supports the four tips); its "sliding" verdict is the bound above; its stand row reads the canister's clearance from the shapes as the file has them.

### 7.7 D-151: a blade that reaches a floor overhead strikes it

No law changes (D-151 found no bug). The owed test is finished: `FloorTests.UnderAFloorLeanedEitherWayTheRaisedBladesStrike` and `FloorScenarios.RolledUnderTheFloor` from the pushed branch `unity/physics/physics-integration-2--w25-blades-overhead` (d3489534), its press loop completed (a climb at 0.3 m/s until the bottle bears, then the bottle's press held at 30 N, measured in the pilot's flight at 27–35 N), the leans of 20° each way at the measured 15–25 °/s. Known-wrong: the strikes off put the blades through the floor and log no pass. The pilot's floor flights replay bit for bit on model 110 (their own commit), and the lean, the strike and the kick are read from the logs.

By the table (row 12) the bottle on a floor is at ω·dt 0.13–0.17; a turning blade's strike is PropStrikes' impulse law, outside the penalty step. When the ESC's low-rpm protection is flown (LA-038), the floor's pinned-rotor rows are re-derived; the leans here strike at flying rpm and do not wait on it.

### 7.8 The three known-red TipTests

`TwoSeedsStartDifferentlyAndOneReplays` has been green since model 111 and stays so. `ALandingOnSodHasTheDronesWeight` goes green by §5 (the rest inside 1.0 s). `TipsInTheSoilHoldAPushAcross` is restated by §7.4. The two leave `tools/simtests/known-red.txt` in the goldens' task, with the range golden.

### 7.9 A pilot's flight flies no known-wrong (part B's proof A)

`SessionTests.TheFlightFliesTheGoldensEffects` compares the app's `FlightSetup` with the powered golden's field by field, but lists `Contacts`, `Wind` and `Rain` as the flight's own choices and does not look inside them. So that no `ContactSpec` switch (`HangingGive`, `HangingDepth`, `RollOff`, `SupportByDepth`, `ClampedTube`, `AnchorReach`, `BladeStrikes`, `TipSlide`, `BladeRoot`, `FlatFaces`, `Stems`, `PartStems`, `BladeRest`, `MotorBell`, `MotorShaft`, `MotorHeat`), nor `WindSetup.OneScale` or `Front`, nor a rain switch, is off in a pilot's flight rests on reading the code. The test is extended: for legs on and off, in Sunny, Rain and the Severe thunderstorm, every boolean and every law-choosing value inside the session's contact spec, wind setup and rain setup equals what the builders give unasked (`DroneSpec.BuildContacts`, `WindSetup.ForMap`, the rain's default), and the session's contact spec has `LegTips` on with four tip supports and no skid shape. A new switch is compared without being listed.

## 8. The goldens

The model-112 re-record owed by w24 and w25 (the canister, the contact fixes) comes first, so that each case here moves by this change alone.

- **The audit, by values:** with `legs.clamp.friction_kinetic` 0, `legs.clamp.friction` 0.30 in [0.20, 0.40], `contacts.friction_stiffness_ratio` 0.5 and model 112's `surfaces.json` (all four in the header: three values and the table's hash), every golden is its model-112 pin, every record and event, bit for bit. Nothing else changes.
- **Case by case:**

| Golden | Moves? | Why, and what the audit shows |
|---|---|---|
| contact | yes | A legs-on landing: from the first step a tip pushes across its tube under its socket's hold; on soil the sink under the derived damper. The bounce's count and height within the leg's ¼(ω·dt)²; the rest reached sooner; the end's sway under 1 mm/s |
| range | yes | The straw landing: the same; its end speed falls from 16.3 mm/s to under the test's 10 mm/s, so `TheRangeGoldenFlightIsPinned` leaves the red list |
| tether | yes, if it stands on its legs at the start | The start's sway under the line's pull; the line's break at the same mechanism, its step printed against model 112's |
| powered, rain, the storm's, the micro and power variants | only if the flight touches the ground on its legs | Each audited for its first differing step; a flight that never loads a socket or a soil keeps its pin |
| tumble | no | No contact |
| the model-107 tether and the other kept audits on `drone.json` | as tether | Each still equals its pin under its own switches with the four values above |
| every audit and test on `drone_skids.json` | no | No play in the fixture: no socket friction; its ratio and its jaws' value are its own file's; the half-skids' columns of `surfaces.json` are not touched |
| the nine header pins | yes | The legs' new entry, the three values and the three files' hashes; the audit shows only those bytes |
| `SessionFlightRecords` | yes | The player's flight starts on its legs |
| worldbench's version lines | the model number only | |

- For each case that moves the audit prints the first step whose record differs, the field, and the cause in words; a case that moves where no socket and no soil bears is a bug.

## 9. The inventory's rows

| Row | What | Here |
|---|---|---|
| LB-001 (H) | The play frictionless and quasi-static | **Closed, wired and flown** (§5); the frictionless play is the known-wrong of the rest and the settle |
| LA-006 (H) | The leg's damper ζ 0.2 on an arm the modes damp at 0.02 | **Across the tube: closed** by §5 (the tube's η/2 = 0.0005 plus the socket's friction, published). **Along the tube: routed,** with the derivation below |
| LA-007 (H) | The socket's play 0.012 rad | **Closed, derived** (§5.1): the values stay, from a 0.2 mm clearance [0.1, 0.4] over the 16.5 mm grip, on published hole accuracy; a test holds the two fields to the clearance |
| LA-009 (H) | The tangential ratio 0.5 | **Closed, derived** (§5.5): Mindlin's 0.8235 for the tip's face; written off by numbers for its other uses |
| LB-017 (H) | The soil's damper "carried" | **Closed, derived** (§6.1): the radiated wave of the tip's disc, from each set's own q_t and ρ |
| LB-004 (H) | The set-down's 1–1.5 | **Stays assumed, by the D-entry** (no data exists; §7.1 prints what the band does and keeps the identical set-down inside "legs alike") |
| LB-002, LB-003, LB-015, LB-016, LB-018 (H) | The tip law's line, the shaft's ratio, rain's factors, each soil's resistance, the soils' friction | **Closed by task 1.7 where its source yields** (§6.2); a row whose source cannot be read stays assumed with its two sentences |
| LA-024 (M) | The jaws' friction argued for PVC-U | **Closed, validated** (§5.1, §5.4) |
| LB-076, LB-150 (L) | The skids' law and its table columns, flown by about 40 test files | **Declared the fixture's** (§7, task 1.3): every B1 proof flies `drone.json`; a table names each skid-flown file as the skids' own machinery, as re-flown here, or as owed by its own area |
| Part B's proof A | `ContactSpec`'s switches unproven unreachable | **Closed** (§7.9) |
| LA-025 (M) | The edge's stress factor 1.5 | **Routed.** It sets only the `LegCracked` event's moment (the cracked factor is 1): the print breaks at 3.6–5.7 N·m, at or before the tube's first yield of 4.1–4.9 N·m. A hub 46 times softer than its shaft (1.5 against 68.9 GPa) leaves it near 1; to derive from the charts the note names |
| LA-030 (M) | The tube's side-touch spring 6 600 N/m | **Routed.** The tube's own bending at the touch's height is 3EI/a³: 1 069 N/m at the tip, 8 600 N/m at mid-length, the mount's 308 kN/m in the jaws; 6 600 is its value at a = 0.117 m. It needs the shapes to move with the bend and the wire band's tunnel tests; row 9 shows nothing of it nears the step's rule |
| LA-031 (M) | The body shapes' springs | **Routed,** with the rule of §4.2: a derived value that takes a pair past ω·dt 0.775 or S 1 fails `ContactModesTests` and needs the remedy first. Today's worst is 0.68 |
| LA-038 (M) | The ESC's low-rpm protection, logged and never applied | **Routed** to the motor and prop unit (A2). It is no contact law; §7.7 says what waits on it |
| LB-023 (M) | The start's rest, "the one farthest from every foot's slip" | **Routed** to the start's own tests (w24 1.1's owed rows: its uniqueness, a 10° start). This change leaves the start's solve as it is: the sockets begin unloaded where that rest puts them (§5.2), and `StartRestTests` must hold with the friction on |
| LB-024 (M) | Every ground is a rigid face for every part but the tips | **Routed.** A belly or canister landing on soft ground is no B1 proof; rows 12–17 of §2 are those shapes on rigid faces, and a soil law under them can only soften them |
| LB-060 (M) | The soft layer's depth and the firm layer's 1e8 N/m³ | **Routed** to the next soil pass. Under a tip the firm layer is 2.8 kN/m (§2), far under the leg's own spring; no B1 proof stands on it |

**LA-006 along the tube, the derivation for the unit that takes it.**
- The leg's own parts: the arm's ζ 0.02 (LA-012), the tube's η 0.001, a seat that stores nothing. As a damper on 17.6 kN/m that is 5.9 N·s/m against today's 59, and a rigid drone on it would return e = 0.94 of a touch on a hard face.
- The drone is not one rigid body: 1.2 kg of frame carries 2.76 kg (no cargo) to 5.76 kg (3 kg) on straps and hangers: the packs, the canister, the bottle, 70–83 % of the mass, on mounts of 30 kN/m (10–100) at ζ 0.1 (LA-034, assumed).
- Two masses in contact (the frame on the legs' 70.4 kN/m, the rest on the mounts), 1 kg of cargo, derived: with four mounts of 30 kN/m the bounce mode is at 102 rad/s (the rigid 119), the mounts hold 28 % of its strain energy, and its damping is 0.72 × 0.02 + 0.28 × 0.1 × (102/173) = 0.031, with 2 % of the touch's energy left in the cargo's own mode: e about 0.9. With mounts of 10 kN/m: 81 rad/s, 58 %, ζ 0.055, 9 % left in the cargo's mode: e about 0.8.
- So the equivalent damper for the rigid body is ζ 0.03–0.07 on LA-034's and LA-012's assumed inputs, against the sheet's 0.2, and it grows with the cargo. It cannot be closed before those two rows are validated; the bottle's contents add to it. Until then the 0.2 stays, and its effect is bounded: on soil the leg's damper takes about 3 % of a touchdown's energy (`w17-four-legs` design §3); on a hard face the rebound's height changes about twofold between ζ 0.2 and 0.05.

## 10. The skids' fixture (LB-076)

About 40 test files fly `drone_skids.json`. A first reading by their names, which task 1.3 confirms file by file:

- **The skids' own machinery (stays on the fixture):** `HangingHalfTests`, `LegFrameTests`, `LegChangeTests`, `LegBuildTests`, `LegKinkTests`, `LegReplayTests`, `LegDamageTests`' fixture rows, `SoilTests` and `WetGroundTests` (the half-skid's law), `LayerTests` (the half-skid's footprint), `AnchorReachTests`, `MassBuildTests`' fixture rows, the kept audits in `GoldenFlightTests` and `GoldenFlights`, `LiftoffTests` (the draws and the header on the fixture), and `TipTests` and `TipScenarios` where the skids are the tips' known-wrong.
- **B1's evidence, re-flown here on `drone.json`:** `LandingTests`' claims (the static tip-over by §7.3; a caught foot by §7.5, where the sockets go before the rigid trip's 1.2 m/s; the side wind by §7.4), `SlopeTests`' (§7.3), `LiftoffTests.AHeldLegTipsTheHorizonAndLetsGo` (§7.1), the reach's known-wrong (§7.3), and the soil's pilot-facing claims (a rougher landing digs deeper, rain softens and holds: `TipTests`, already on the pilot's drone).
- **Not the skids' machinery and not B1's:** the latch, the sweeps, the objects and the range (`ContactTests`, `ObjectContactTests`, `RangeContactTests`, `RuinContactTests`, `SenseGateTests`, `SweepTests`), the props and motors (`RestTests`, `StrikeTests`, `BellTests`, `LossTests`), the air (`ShakeTests`, `GroundEffectTests`, `PropulsionTests`), the line (`FiberContactTests`, `FiberCutTests`, `TetherTests`) and the stems (`StemTests`, `StemWashTests`, `StemScenarios`, `PartStemTests`): each is listed as owed by its own area, to re-fly on the pilot's drone or to say why the fixture is the right body.

## 11. What has no data

- **Printed PETG on aluminium, measured:** none found. The static value rests on PETG on steel and PET on aluminium, the kinetic on PETG on steel; a wet or a cold socket has no value (PET on aluminium was measured from 24.6 °C up only).
- **The kinetic and static values from one rig:** Stoimenov et al. give both, but the kinetic and the jump are in their Figures 10–11, not read here (no page render); task 1.2 reads them and takes their ratio if it differs from 0.15/0.27.
- **The socket's inside:** whether the tube's end seats on a printed floor or on the arm, and what its screw does, photo W cannot show. The friction's lever g/L assumes the seat at the socket's top.
- **The jaws' law beyond the play** still stands for letter T's wing-nut clamp at a hand's 960 N preload (slip 2μP, twist μ·P·D, the bed's friction 7.3 N at the foot). A socket that plays has no such preload. Its effect is low (a round tube turning about its axis shows nothing; the slip needs a pull the ground never gives; the bed adds about 1 mm of give before the print breaks), and photo W's socket needs its own retention law in a later unit.
- **A hand's set-down** (LB-004): no measurement exists.
- **The soil rows' sources** (§6.2) were named from memory in part B and not read here; the radiated dashpot's formula (§6.1) likewise. Task 1.6 and 1.7 read them before any note cites them.
- **The leg's damper along the tube** (§9, LA-006) and the frame's own shapes' springs (LA-031).
- **The inertias in §2** are the mass build's recorded values, not a fresh build; task 1.1 prints the table from the files.
- **Mindlin's ratio and the carbon-on-aluminium value** were read through a paper's abstract and an index record; task 1.2 reads the pages before the notes cite them.

## 12. Sources

- Aduli, C. (2023) Temperature dependence of the static friction coefficient of common recyclable polymers. *Journal of Undergraduate Reports in Physics* 32(1). doi:10.1063/10.0022468. Read: Appendix B, Table 1.
- Brăileanu, P.I., Călin, A., Dobrescu, T.G., Pascu, N.-E. (2023) Comparative examination of friction between additive manufactured plastics and steel surface. *Materiale Plastice* 60(3), 48–57. doi:10.37358/MP.23.3.5675. Read: Table 4.
- Knoop, F., Schoeppner, V. (2017) Geometrical accuracy of holes and cylinders manufactured with fused deposition modeling. *Proc. 28th Solid Freeform Fabrication Symposium*, 2757 ff. Read: Figures 6a and 7a as its text describes them.
- Mindlin, R.D. (1949) Compliance of elastic bodies in contact. *Journal of Applied Mechanics* 16, 259–268. Not read: the ratio as later sources state it.
- Parel, K.S., Paynter, R.J., Nowell, D. (2020) Linear relationship of normal and tangential contact stiffness with load. *Proc. R. Soc. A* 476: 20200329. doi:10.1098/rspa.2020.0329. Read: the abstract.
- Stoimenov, N., Kandeva, M., Zagorski, M., Panev, P. (2024) Static and kinetic friction of 3D printed polymers and composites. *Tribology in Industry* 46(1), 97–106. doi:10.24874/ti.1546.08.23.10. Read: §2, §3.1 and the conclusions; Figures 9–11 not read.
- Not read, named for tasks 1.6 and 1.7: Gazetas, G. (1991) *J. Geotech. Eng.* 117, 1363 (the dashpot table); and part B's soil sources as §6.2 lists them.
- The repository's own: `docs/reference-notes/class-legs.md` (the class's printed PETG legs), `openspec/changes/w17-four-legs/design.md` (the tips' law and its hand tables), `docs/reviews/loose-ends/part-a.md` and `part-b.md` (the LA and LB rows), `docs/reviews/physics-ledger.md` (P1–P15, §0's probe row).
