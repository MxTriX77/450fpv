# Proposal: w26-contact-step

**Owner:** physics-engineer · **Reviewers:** qa-engineer · **Requirements:** PHB-01, PHB-05, PHY-01, PHY-02, PHY-03, PHY-04, PHY-24, PHY-26, PLT-04, LOG-02, TST-02, TST-03, TST-06 · **VISION.md:** §2.1 (the liftoff's shake, a leg stuck for a moment), §2.2 (the ground at a landing), §2.6 (the legs bounce it back up), §4 (a crash is physics or the pilot) · **Decisions:** D-TBD (proposed here), with D-024, D-104, D-117, D-119, D-120, D-128, D-148, D-151 · **Tier:** Complex (D-033)

## Why

The pilot's scope "close the physics" puts the contact first (B1): penalty spring-dampers at the fixed 1 ms step, aluminium legs at 17.6 kN/m in printed sockets with play, Winkler soil, stick anchors at a tangential ratio of 0.5. It asks for a diagnosis from evidence (each pair's highest mode against the step and the integrator's limit), then one fix (a sub-step or an implicit update), friction in the sockets' play, and a list of faults closed by tests with known-wrongs.

The diagnosis, with its numbers in `design.md`:

- **No contact pair is unstable at 1 ms, and the legs, the soil and the sockets are resolved.** The limit of semi-implicit Euler with the dampers explicit is (ω·dt)² + 2c·dt/m_eff < 4. The stiffest mode of the drone on its legs (the empty drone rocking on four tips on a rigid face) is ω·dt 0.20: 8 % of the limit, 16 steps a half cycle, a make or break worth at most 1 % of an impact's energy. Soil in series only softens it (0.06–0.16). The coarse pairs are the frame's own shapes on rigid faces in a crash (0.40–0.68, 5–8 steps a contact, up to 11 % of an impact's energy either way), on stiffnesses that are themselves assumed.
- **So neither a sub-step nor an implicit update closes anything on B1's list.** An always-on 4 kHz contact step costs three more passes of the contact forces on every step that touches (about 45 µs at the audit's mean, 200 µs at its p99, against PLT-04's 300 µs). An implicit (backward) update takes a third of a leg bounce's energy at ω·dt 0.135, a fake damping that would eat the bounce the pilot describes (V§2.6).
- **What the listed faults come from instead:**
  - **The rattle at rest, the sod's 2 s settle, the 4 mm sway of a start, the range golden's 16 mm/s at rest:** the sockets' play is a frictionless dead band of ±1.3 mm in which nothing holds the body and nothing takes a sway's energy. The friction is missing physics, not a step artefact.
  - **The 1.7 N·m one-step jump:** no jump. It is the contact probe's own prescribed rocking times the leg's stiffness, k·θ̇·dt·(2z_e² + (z_e + z_j)·z_j) = 1.707 N·m at the skids' 52.3 kN/m, against a limit that does not scale with the stiffness; the probe cannot even build the four-legs drone today.
  - **P1, P7, P9 and the landings' mechanics:** unproven on the drone the pilot flies. The slope and landing tests, and the liftoff test in the suite, fly the skids' fixture, as about 40 test files do.
  - **Two red TipTests:** one is the frictionless play (rest after 2.0 s against 1 s); the other holds the drone at 0.92 of its weight in an 8 m/s side wind, which sits on the statics' tip-over line for today's stance.
  - **The handoff's flag** (a 1.0 m/s drop with 1.5 m/s sideways parts a leg in 40 of 40 seeds): the law working. The drift carries 5.6–6.7 J; four legs store 0.96 J before a printed socket cracks at its 4.7 N·m; with the impact's load still on the bent tubes that moment comes at 0.7–1.5 m/s sideways.
- **The inventory's contact rows** (parts A and B) add what the proofs stand on: a soil damper carried from the first attempt, 2 to 20 times what a tip's disc radiates; soil rows placed by a one-line description; a tangential ratio, a socket play and a jaws' friction that were assumed or argued for plastic tubes.

## What Changes

- **The step stays, by a rule and a proof (D-TBD).** The mode table is built from the files by a bench and held by a test: a pair past its limit fails the suite. The contact chain alone, flown at 1 ms and at 1/16 ms, must agree; a known-wrong leg 64 times stiffer must not. A sub-step at the controller's 4 kHz is named as the remedy if a later change puts a ground pair past the rule; none is flown now.
- **The sockets hold by friction.** Each tube's offset in its socket's play becomes a state held by Coulomb friction at the tube's seat, μ·|P|·g/L at the tip, with the published pair values for printed PETG on metal (static 0.27, kinetic 0.15). A socket holds at rest, goes loose as the leg unloads at liftoff, and takes μ_k·|P|·c of a sway's energy each time it crosses its clearance c. With no friction the flight is model 112's, bit for bit.
- **The soil under a tip gets its own, sourced rows.** Its damper is derived (the radiated wave of a small disc, from each set's own tip resistance and density); the tip's resistance, its line, the shaft's ratio, rain's factors and the tip's friction are read from their sources and pinned, or stay assumed with the reason and the effect written down. The half-skids' columns stay as the fixture's data.
- **The proofs fly the pilot's drone,** each with its known-wrong: a liftoff leaves one leg behind more often on soft and wet ground (legs alike, rigid ground, no grip); held sticks bounce and a cut stays, on each ground (legs that return nothing, rigid ground); a slope tips the drone only where its weight does (Coulomb alone, the anchors' reach off); no force appears between two steps without a cause (model 100's carry); a drifting landing parts legs where the numbers say (frictionless feet); the blades under a floor (the strikes off). The skids' drone stays only as the declared fixture of its own machinery, and a pilot's flight is proven to fly no known-wrong switch.
- **Inventory rows closed or routed:** LB-001, LB-017, LA-007, LA-009, LA-024 and part B's proof A closed; LA-006 closed across the tube and routed along it; LB-002, LB-003, LB-015, LB-016 and LB-018 closed where their sources yield; LB-004 kept assumed by the decision; LB-076 and LB-150 declared the fixture's; LA-025, LA-030, LA-031, LA-038, LB-023, LB-024 and LB-060 routed with their numbers.
- **The goldens** are re-recorded once and audited case by case: with the model-112 values (no socket friction, the ratio 0.5, the jaws' 0.30, model 112's soil table) each is its model-112 pin.

## Non-goals

- No sub-step and no implicit update in the flight: the diagnosis does not support either, and the rule says when that changes.
- No tuning: no row is fitted to the liftoff's rates or to a landing. A target the liftoff harness misses is reported as a missing mechanism, never met by a moved number.
- The leg's damper along the tube (ζ 0.2, LA-006) is not derived here: the leg's own parts give ζ 0.02, and the rest of a landing's loss sits in the strapped packs, bottle and canister, whose mounts are LA-034's.
- The tip law keeps its straight line (LB-002): a law with another exponent is not in this change.
- The jaws' slip and twist of letter T's wing-nut clamp, the edge's stress factor (LA-025) and the tube's side-touch spring (LA-030) keep their laws; only the jaws' friction value becomes the flown pair's.
- No new randomness: the sockets' friction rides on each leg's existing `clamp.friction` draw.
- The skid-flown tests that are neither the skids' machinery nor B1's evidence are listed, not ported.
- The gyro, the frame's vibration and the 4 kHz body (B4) are not touched.

## Capabilities

### New Capabilities
- `contact-step`: the contact's step held by a rule and a proof, the sockets' friction, the soil's rows under a tip, and the landing, liftoff and slope proofs on the pilot's drone.

### Modified Capabilities
- None in the main specs. `w25-pilot-asks` 1.1's owed floor test is finished here (task 1.5).

## Impact

- The sim core: `Runtime/Contact/ContactModel.Tips.cs`, `ContactModel.cs` (the play's call sites), `LegDamage.cs`, `SurfaceTable.cs`, `ContactSpec.cs`, `Runtime/Flight/DroneSpec.cs`, `Runtime/Log/LogHeader.cs`, `LogFormat.cs` (one header entry, one model number); `assets-src/drone/drone.json` (four labelled values and their notes), `assets-src/surfaces.json` (the tips' own fields), `assets-src/physics_materials.json` (one note).
- Tests and tools: new test files per unit under `unity/Packages/com.fpv450.sim/Tests/`, one extended EditMode test, `tools/flightbench/` (`--contact-modes`, the probe, the ground and slope cases), two hand-calculation scripts.
- Every golden whose drone stands on its legs moves; the skids' fixture (no play, its own columns) keeps every bit.
- Branch `unity/physics/physics-integration-2--w26-contact-step`, off the build branch; each unit its own branch and PR into the build branch (D-131).
