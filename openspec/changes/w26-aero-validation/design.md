# Design: w26-aero-validation

The frame for the scope's Area A, and its first two modules. **Sections 1–5, 6.1, 6.2 and 7–10 are written; 6.3–6.11 are stubs, each filled by its own research unit** (tasks 2.1–2.9).

**How this was made.** Reading the code and the inventory (`docs/reviews/loose-ends/part-a.md`, `part-b.md`), web research (section 10 lists each source and what was read of it), and hand arithmetic by `tools/flightbench/handcalc/aero_prop.py` on the digitised rows. No simulation code was written or run. Every number carries one of the labels **pilot / measured / published / derived / assumed**; *hand* marks a number that script prints; *to read* marks a source that is named and not yet read.

## 1. Context

| Fact | Value | Label |
|---|---|---|
| Aero modules the scope names | eleven, A1 to A11 | the scope |
| Benches that hold the model to a published row today | none: `flightbench`'s modes print the model against itself, its known-wrongs and the footage's bands | measured (the code) |
| Digitised rows in the repository before this change | none | measured |
| With this change | 12 files, 684 rows (`tools/flightbench/data/aero-validation/`) | measured |
| The flown thrust and torque tables | APC's computed file for the 10×4.5MR | published (a computation) |
| That prop's speed limit; the model's full-throttle speed | 10,500 rpm; 14,840 rpm | published; derived (*hand*) |
| The flown table against a bench of that prop, static thrust per rpm² | +4.2 % at 9,000 rpm, +12 % at 5,900, +22 % at 3,100 | derived (*hand*, `prop.md` 7.1) |
| Torque per thrust: flown; measured on two props by two benches | 0.0144 m; 0.0154–0.0156 m | derived; measured |
| Zero-thrust advance ratio: flown table; two measured 10-inch props | 0.588; 0.661 and 0.678 | published; measured |
| The blade sheet against its own table at J 0.41 | +6.0 points of static thrust, +16 points of static torque | derived (*hand*) |
| The flown motor against an independent bench, supply current | within 3 % from 20 to 80 % throttle; −5 % at 90 %, −10 % at 100 % | derived (*hand*, `motor-prop.md` 6.1) |
| Punch margin at 3 kg, a full pack: today; with the corrected prop | 1.04 g; 0.93 g | derived (*hand*) |

## 2. Goals / Non-goals

**Goals:** one place where a published or measured row meets the model's own value, with its tolerance and margin printed; every aero row of the inventory ended in one of the scope's five resolutions; the prop and the motor first, because every other module hangs on them.

**Non-goals:** see the proposal. In addition: the mode adds no code to a flight. What changes a flight is a module's own correction (for A1 the tables and the sheet), each with its own model number, golden audit and step-cost measurement.

## 3. The bench mode

**1. One mode, one registry.**
```
dotnet run -c Release --project tools/flightbench -- --aero-validation <module>
dotnet run -c Release --project tools/flightbench -- --aero-validation --list
dotnet run -c Release --project tools/flightbench -- --aero-validation --data
dotnet run -c Release --project tools/flightbench -- --aero-validation all
```
`<module>` is one of `prop`, `motor-prop`, `forward-flight`, `flapping`, `vortex-ring`, `ground-effect`, `interference`, `wake-wander`, `hull-moment`, `wind`, `shake-attribution`. `--list` prints each module, its note and its state. `--data` reads every data file and prints its rows and its hash. `all` runs every registered case. An unknown module exits 2 and prints the list.

**2. What a case reads.** Its own folder `tools/flightbench/data/aero-validation/<module>/` (and a file of another module's folder only where its note names it), and `assets-src/drone/drone.json` through `DroneSpec`, with `tether.json`, `surfaces.json` or a map package where the module's claim lives there. Nothing else: no network, no flight log, nothing under `reference/`.

**3. What a case evaluates: the core's own functions,** the code a flight runs, at the row's conditions. For the prop that is `Propulsion.Aero(ω, V_axial)` on the spec `DroneSpec` builds, `RotorFlappingSpec.CombinedFlow` and `DamagedRotor`'s intact blade. A case does not re-type a law: where the core's law is private, the unit gives it a read-only accessor (bit-identical, proved by the goldens) or drives the core to a steady state. Where a three-line steady law is written in a case (the DC motor's), one row proves it is the core's: the core run to rest gives the same number within 1e-6.

**4. A case that must fly** (A8, A11, parts of A3, A5 and A10) flies headless on a named seed set, prints the seeds and sizes the set by its false-failure rate (TST-03, D-053's rule). The cases of this unit (A1, A2) fly nothing and draw nothing.

**5. What a case prints.**
- A header: the module, its note's path, `drone.json`'s content hash, the physics model number, each data file with its row count and hash, the air it reduced with.
- A row a check: the source's id, the locator, the condition (rpm, advance ratio, throttle, height over radius, …), the data's value, the model's value, the difference, the tolerance, the **margin** (the tolerance less the difference's size, in the tolerance's unit) and `PASS`, `FAIL` or `REPORT`.
- The same rows for each known-wrong, with `FAILS (as it must)` or `PASSES (bad)`.
- One summary line: `aero-validation <module>: N asserted, P pass, F fail; K known-wrong, k fail as they must; R reported; worst margin M at <row>`.

**6. What a case passes on.** Exit 0 only when every asserted row is inside its tolerance, every known-wrong fails the rows its note names, and its data files read. Exit 1 otherwise. A reported row never moves the exit code. The text is the same on Debug and Release and on a second run.

**7. A row's role is written in the note before the case runs.**

| Role | Meaning | Moves the exit code |
|---|---|---|
| hold-out | a row from a source the model's value was not built from | yes |
| consistency | two of the model's own paths against each other, with a tolerance from what they feed | yes |
| identity | a table against the very rows it was built from: it guards a hand edit and validates nothing | yes |
| reported | a row whose source lacks a condition the reduction needs (its air density, its dwell, its blade count), or one outside the claim: printed with its difference | no |

**A table read from a source is not validated by that source.** Every module has at least one hold-out, or its note says no second source exists and its resolution is not "validated".

**8. Every case can fail (TST-03, TST-06).** Each note names a known-wrong the case must fail: data (model 112's table is a data file) or a switch the code already has. No new switch a pilot's flight could reach is added (the inventory's proof P-app). QA mutates each case once to see it fail.

**9. Tolerances** come from the source's own resolution and repeatability, are written in the note with their arithmetic, and are never loosened to pass. A consistency tolerance comes from what the two paths feed. A change is a D-entry with its reason. A case that fails is handed back with its rows; nothing is tuned.

**10. Determinism, allocations, cost.** A case is arithmetic on files: no clock, no thread, no randomness outside decision 4. It adds nothing to the step. A module's correction to the model measures the step before and after (`flightbench --bench`, on AC, the power mode printed: PLT-07) and reports the difference; A1's keeps the tables' sizes (20 static rows; the inflow table may grow from 16 rows to the tunnel's 34, a longer scan of one small table a rotor a sub-step).

## 4. The data files and the note

**The data's format** is in `tools/flightbench/data/aero-validation/README.md`: CSV, comment lines first (`source`, `url`, `what`, `conditions`, `label`, `read`), one header row with units as suffixes, every row ending in its `source` id and its `locator`; a row is the source's own number in the source's own unit; an empty cell is a value the source does not give. `tools/flightbench/tests/test_aero_validation_data.py` holds every file to it and each source to its own cross-checks (an efficiency is its thrust over its power). The C# reader of task 1.1 refuses what that test refuses.

**The note's format** (`docs/reviews/aero-validation/<module>.md`; `prop.md` and `motor-prop.md` are the pattern):

| Section | Holds |
|---|---|
| Head | the module, the bench command, the loose-end rows, the status, the base model |
| What is validated | the claim, with the file and lines that fly it |
| Sources | an id a source, what was read of it (figure, table, file), how it was measured, its label; what is named and not yet read |
| Data | each file, its rows, its use |
| Bench conditions | what the case sets and holds: the air, the speeds, the loads; how a row is reduced |
| Tolerances | a line a check, with where the number comes from; each row's role |
| Expected result | hand arithmetic against the current model, from a script in `tools/flightbench/handcalc/` |
| Result | the case's output, pasted with its commit and model; `TBD` until it has run |
| Verdict | a line a loose-end row: validated, derived, negligible by numbers, wired and flown, or declared known-wrong |
| What has no data | each gap and what it costs the feel |
| What it feeds | the other modules and changes that take its numbers |

Clips and photos are cited by letter only; a note holds no place, date or detail of a sortie.

## 5. The module map

| Scope | Module | The claim in the sim | Loose ends | Requirements | State |
|---|---|---|---|---|---|
| A1 | `prop` | `drone.json` `props` (the tables, `pitch_m`), `props.blade`, `RotorFlappingSpec`, `DamagedRotorSpec` | LA-001, LA-002, LA-058, LA-059 | PHB-03, DRN-03, PHY-26 | researched (6.1) |
| A2 | `motor-prop` | `Propulsion`'s motor and bus; `drone.json` `motors` | the labels of `resistance_ohm` and `no_load_current_a`; feeds LA-020, LA-028, LA-038, LA-041 | PHB-03, PHY-11 | researched (6.2) |
| A3 | `forward-flight` | the inflow table, `h_force_n_per_m_s` 0.044, `aero.drag_coefficient` 0.9, the silhouettes | LA-003, LA-008, LA-017, LA-027, LA-028 | PHB-04, PHY-17a | to research |
| A4 | `flapping` | `RotorFlapping` (hub moments, back-flapping) | LA-044, LA-045, LA-118, LB-028 | PHY-13, PHY-16 | to research |
| A5 | `vortex-ring` | `VortexRing`, the descent branch of the inflow table | LA-016, LA-043, LA-051, LA-123 | PHY-09, PHY-10 | to research |
| A6 | `ground-effect` | `GroundEffect` (ground, ceiling, recirculation) | LA-013, LA-014, LA-040, LA-110, LA-111 | PHY-08 | to research |
| A7 | `interference` | `RotorInterference` | LA-046, LA-047, LA-048, LA-120 | PHB-04, PHY-17a | to research |
| A8 | `wake-wander` | `RotorWake` | LA-015, LA-049, LA-121 | PHY-07 | to research |
| A9 | `hull-moment` | `Aero`'s hull moment, off since D-107 | LA-011, LA-074 | PHY-13, PHY-16 | to decide |
| A10 | `wind` | `Wind/` (the spectra, the roughness, the canopy and belt, the hills) | part B's wind rows: LB-008 to LB-013, LB-039, LB-043 to LB-045, LB-049, LB-051, LB-136 to LB-139 (the unit confirms the list) | PHY-13, PHY-14, PHY-15 | to research |
| A11 | `shake-attribution` | D-069, D-070: the wash's and the motors' shares of the punch shake | LA-085 | PHY-10 | a standing test: every model change in Areas A and B re-runs it |

## 6. The modules

### 6.1 A1: `prop`

The note is `docs/reviews/aero-validation/prop.md`; this section is its design.

**The model, as flown** (`Propulsion.cs:69–75`, `RotorAero`): T = k_T·s_T(rpm)·f_T(J)·ω² and Q = κ·k_T·s_Q(rpm)·f_Q(J)·ω², with J = V_axial/(n·D), the four ratios linear between `drone.json`'s points and held at the ends, and the edgewise ratio η(J, μ) and the damaged rotor's ratios multiplying them, both from the blade sheet. Fixed 1 kHz step, four sub-steps for the rotors; no randomness in the tables; nothing logged but `drone.json`'s hash in the header.

**The coefficients:** C_T = T/(ρn²D⁴), C_P = P/(ρn³D⁵), n in rev/s; k_T = C_T·ρD⁴/4π²; κ = C_P·D/(2π·C_T). The sheet's two blade-element paths are `RotorFlappingSpec.CombinedFlow` (uniform induced inflow: C_T = (N_b·a/2πR)(J₂ − λI₁), C_Q = (N_b/2πR)(a(λJ₂ − λ²I₁) + c_d0·I₃), λ − λ_c = C_T/2λ) and `DamagedRotor` (annular inflow, Sissingh's tip loss).

**Which prop (`D-TBD-a`).** The class is a 10 × 5, two-blade, glass-fibre nylon prop rated for the motor's speed. For its FPV member (HQProp MacroQuad 10×5, 16 g) no published measurement of any kind was found. Its measured member is the APC Thin Electric 10×5: wind-tunnel static rows, seven advancing runs and a measured geometry (uiuc-v1), static rows to 12,900 rpm on another bench (scorpion-charts), and a 15,000 rpm limit that fits the model's 14,600 rpm. The 10×4.5MR is excluded by its maker's limit; its bench (maxon-ecx32) stays as the hold-out from a second prop.

**The tables' build rule** (a script writes them; `drone.json` is never edited by hand):

| Part | From | Label |
|---|---|---|
| Static C_T and C_P, 2,508–6,708 rpm | uiuc-v1, the 10×5E's 16 static rows, linear between | measured |
| Static C_T, 10,680–12,878 rpm | the six Scorpion rows there, put on the tunnel's level by the mean of UIUC's value over Scorpion's at its two rows inside the tunnel's range (1.070, *hand*); their mean, 0.1079, held across the six | derived, on an assumed common air density of Scorpion's charts |
| Static C_T between 6,708 and 10,680 rpm | a straight line between the two | derived; checked by the maxon rows (hold-out) |
| Static C_T above 12,878 rpm | the plateau times APC's computed ratio C_T(rpm)/C_T(12,878) for the 10×5E | assumed (no measurement) |
| Static C_T below 2,508 rpm | the lowest measured row's value, held | assumed; under 0.9 N a rotor |
| κ | uiuc-v1's rows to 6,708 rpm; the last row's 0.01541 m held above | measured; assumed above, and measured on the MR to 9,900 rpm |
| The inflow ratios | the 10×5E's two runs near 6,710 rpm over the static row at 6,708 rpm, J 0.087 to the zero crossing at 0.678; the torque's ratio to the same J | measured at 6,710 rpm; assumed above it (the curve is still filling out with rpm) |
| `reference_rpm`, `k_t`, `kappa_m` | the table's values at 9,000 rpm: 1.347e-5 and 0.0154 (*hand*) | derived |
| `pitch_m` | 0.127 | published |

**The blade sheet's build** (`prop.md` section 8): the chord and the pitch angle by station from the measured geometry, the thickness from APC's geometry file, α_L0 and the sections' drag from published polars of the prop's sections at the stations' Reynolds numbers; `BuildFlapping` and `BuildInterference` read `props.blade`. The induced loss stays in the inflow model: the uniform path takes an induced-power factor derived from the annular path if a section's true drag cannot meet the torque tolerance. The thickness law is re-scaled to the prop's mass, as today (`p7f-damage`'s scenario holds).

**The checks, their roles and tolerances:** `prop.md` sections 6 and 9. **The known-wrong:** model 112's table, as `apc-computed-*.csv`; and for the consistency test model 112's sheet against that table.

**Expected moves when the tables land** (*hand*, `motor-prop.md` 6.2 and 6.3): the hover's command +1.4 points and its current +9–10 % at every cargo; full thrust −5.5 %; the cruise's thrust at an advance ratio of 0.17 up 13 % for the same rotor speed; the rotors' heave damping near the hover about 0.6 of today's. Every powered golden moves; the audit names these as the causes.

**If the consistency test fails on the corrected sheet,** the order of suspects is: the line the geometry's angle is taken to (Brandt's thesis), the sections' α_L0 at the outer stations, the stalled inner blade at rest (a 6.7 % static overshoot is expected of linear lift, *hand*), the tip loss. The unit hands the rows back; it does not move a number to pass.

### 6.2 A2: `motor-prop`

The note is `docs/reviews/aero-validation/motor-prop.md`.

**The model, as flown** (`Propulsion.cs:57–59`, `SubStep`): d·V = K_e·ω + R·I, Q = K_t·(I − I₀), K_t = K_e = 60/(2π·K_v); the supply current is d·I; the bus is the packs' source less the four supply currents through the packs' resistance. No randomness at the nominal motor (the per-flight draws are `MotorAsymmetry`'s, off in the case).

**The motor's leg.** At each T-Motor row the load is the row's own speed and shaft power: I = P/(ω·K_t) + I₀, d = (K_e·ω + R·I)/V, I_supply = d·I. Asserted from 20 to 80 % throttle at ±5 %; the 10, 90 and 100 % rows are reported with the winding and magnet temperatures that would close them. The known-wrong is the winding's own 0.046 Ω as the whole resistance (−13 % at the 50 % row, *hand*).

**The system's leg.** The core's motors and bus run to rest at a held duty on a full pack; the duty that hovers each take-off mass is found by bisection; full throttle is duty 1. The case prints, at 0.8, 1, 2 and 3 kg of cargo: the rotor speed, the duty, the mixer's throttle, the stick on the session's curve and on the pilot's saved one, the bus's volts and amps, the power; then the full thrust, the thrust-to-weight at each cargo and the punch margin at 3 kg. It asserts each against `motor-prop.md`'s table within 1 %: that guards the arithmetic and validates nothing, and the note says so.

**Why no hover row is asserted against a measurement:** none was found for the class. The pilot's "30-45" % of stick is a band on their own curve, 50–65 % of duty on the saved profile's (*hand*); the case prints the hover against it as the plant check D-066 asks for, never as a target.

### 6.3 A3: `forward-flight` (to be filled by task 2.1)

- **The scope:** validate the advance-ratio derate, the H-force (0.044 N per m/s, derived) and the body drag (C_d assumed) against wind-tunnel data: per-prop incidence data and whole-vehicle multicopter tests; the top speed and the cruise attitude at each cargo.
- **Handed over by A1 and A2:** the measured inflow table (thrust at J 0.17 up 13 %); the H-force to re-derive on the corrected sheet; the measured chord by station; T-Motor's flight datum of the class (6 kg, 80 km/h, 20 minutes on 30 Ah of 6S, with a 10.5-inch three-blade prop).
- **Sources the inventory names (*to read*):** Theys et al. 2017, Journal of Aircraft 54(3); NASA/TM-2018-219758 (the Ames multicopter tests); Hoerner's bluff-body tables.
- **To bring:** the note, the data files, the checks with their roles and tolerances, the known-wrong, the build tasks.

### 6.4 A4: `flapping` (task 2.2)

- **The scope:** hub moments and back-flapping against measured small-rotor data; if none exists at this scale, the gust response the pilot feels against flight data, said so.
- **Handed over:** the corrected sheet; the blade's first flap mode derived from it and the published modulus (LA-045, LB-028).
- **To bring:** as 6.3.

### 6.5 A5: `vortex-ring` (task 2.3)

- **The scope:** onset, depth, lag and fluctuation against small-rotor measurements in descent, or the parts with no data flagged.
- **Handed over:** the static line and its slope near J 0 (the descent branch runs on it, LA-043); the punch margin at each cargo.
- **Sources the inventory names (*to read*):** Shetty and Selig, AIAA 2011-1254; Stack, Caradonna and Savaş 2004.
- **To bring:** as 6.3.

### 6.6 A6: `ground-effect` (task 2.4)

- **The scope:** the ground's and the ceiling's gains and the recirculation against measured multirotor data, the fountain between rotors included.
- **Sources the inventory names (*to read*):** Sanchez-Cuevas, Heredia and Ollero 2017; Conyers, Rutherford and Valavanis 2018; Healy et al. 2021; Dekker et al. 2023.
- **To bring:** as 6.3.

### 6.7 A7: `interference` (task 2.5)

- **The scope:** the rear rotors' thrust loss in forward flight against multirotor measurements; then the curved wake added or written off with numbers.
- **To bring:** as 6.3.

### 6.8 A8: `wake-wander` (task 2.6)

- **The scope:** the hover's thrust-fluctuation spectrum against measured small-rotor load-cell data; the camera's micro-motion against the reference clips is Area C's.
- **To bring:** as 6.3; a flown, seeded case (decision 4).

### 6.9 A9: `hull-moment` (task 2.7)

- **The scope:** fly the measured hull moment with the harness pilot and prove it, or remove it with its data and its header fields.
- **To bring:** the decision with its numbers, then as 6.3 or a removal task.

### 6.10 A10: `wind` (task 2.8)

- **The scope:** the hill speed-up against Askervein-type field data; every recalled source re-read and cited by page, figure or table; the gust statistics near the ground against the pilot's wind levels.
- **To bring:** as 6.3, a row for each of part B's wind rows.

### 6.11 A11: `shake-attribution` (task 2.9)

- **The scope:** D-069 and D-070's shares (the re-ingested wash about 3/5 of the punch shake, the motors' spreads about 1/6) as a standing test that every change in Areas A and B re-runs.
- **Handed over:** the punch margin moves with the prop (1.04 g to 0.93 g at 3 kg), so the shares are re-measured after task 1.4.
- **To bring:** the flown case, its seed sets and its bands.

## 7. Proposed decisions

**D-TBD-a · The prop flown is the class's measured two-blade 10 × 5.** The thrust and torque tables are rebuilt from measured rows of the APC Thin Electric 10×5 (the UIUC wind tunnel's static rows, advancing runs and geometry; another bench's static rows to 12,900 rpm) by the rule of design 6.1, written by a script. APC's computed file for the 10×4.5MR is retired: its prop is rated to 10,500 rpm against the model's 14,840, and a bench of it reads 4 % less thrust at the hover and 7 % more torque for the thrust than the file. It stays as the known-wrong the prop's case must fail. Assumed, and said so: that the pilot's FPV prop has the measured member's coefficients (about 2 points of hover throttle for each 10 % of thrust; one kit question closes it); the static line above 12,900 rpm; the advancing curve above 6,710 rpm; κ above 6,708 rpm. The prop's mass stays the class's 16 g until the kit question is answered (the 10×5E's own is 20.1 g, which would add a fifth to the rotor's inertia). A physics change: a new model number, every powered golden audited case by case.

**D-TBD-b · A validation asserts only on rows its model was not built from.** A table against its own source is an identity check. Each module's note names a hold-out source, or says none exists and does not call its row validated. A row whose source lacks its air density, its dwell or its blade count is reported and never asserted on. Tolerances come from the source's resolution, are written before the case runs and move only by a decision.

**D-TBD-c · The blade elements carry no Reynolds number.** The sheet's sections have one lift slope and one drag at every rotor speed; the measured static coefficient falls 8 % from 9,000 to 5,000 rpm. The blade-element loads (the H-force, the hub moments, the damaged rotor's ratios) are overstated by that share below 6,700 rpm, on loads that go with the speed squared: at most 2.6 % of a hover load (*hand*). The consistency test asserts from 6,700 rpm up and prints the rest. Threshold: 5 % of a hover load.

**For the orchestrator's list, not decided here:**
- **A kit question for a gate:** "Which props are on your heavy quads: the name and numbers on a blade, and two blades or three? A photo of one is enough."
- **D-155's first line** (the rotor tables' rpm axis is not re-read at an equal Reynolds number: C_T +0.8 % in Frost at most) was computed on the computed table's flat trend. On the measured line the same sum is +1.2 to +3.9 % of C_T in Frost, −0.3 to −0.7 point of command and −0.5 to −1.4 % of current at the 3 kg and the 1 kg hover; −1.6 % of C_T in Hot; −1.2 to −2.2 % at 1500 m (*hand*). It is at that decision's own threshold once the measured table lands, and the measured rise can be told from the Mach number's: it ends by 10,700 rpm, and the six rows from there to 12,900 rpm are flat while the tip's Mach number goes on rising.
- **The motor's top end** (5–10 % less current than both makers' benches at their 90–100 % rows) is `w26-pid-wobble`'s motor and ESC to weigh: `motor-prop.md` 6.1 and 6.3.

## 8. What has no data, and what it costs

| Gap | What stands in | Cost to the feel |
|---|---|---|
| Any measurement of an FPV two-blade 10 × 5 | the class's measured member, the APC 10×5E | about ±2 points of hover throttle (±2.5 at 3 kg) and ±0.09 of thrust-to-weight for each ±10 % of thrust |
| A two-blade prop's static thrust above 12,900 rpm | APC's computed shape from the last measured row | full-throttle thrust ±2 % |
| The 10×5E's torque above 6,708 rpm | κ held; the MR's bench gives the same value to 9,900 rpm | the hover's current ±2 % |
| Advancing runs above 6,710 rpm | the runs near 6,710 rpm | the cruise's thrust at J 0.2–0.3 is at least the table's, perhaps 3–8 % more |
| The air density of the Scorpion and Flash Hobby benches | none: their rows are reported | none: nothing rests on their level |
| A logged hover of the class (current, throttle) | the pilot's band on their own curve | the hover's throttle is checked against a band 15 points wide |
| The benches' dwell at full throttle | the cold winding | full thrust in a punch: 0 to −4 % |

## 9. Files, and where the other w26 designs meet them

| File | This change | Shared with |
|---|---|---|
| `tools/flightbench/AeroValidation.cs`, `Aero*Case.cs` (new) | the mode and its cases | none |
| `tools/flightbench/Program.cs` | one branch, appended | `w26-air-and-battery` 1.4 (append only) |
| `tools/flightbench/data/aero-validation/`, `tools/flightbench/tests/`, `tools/flightbench/handcalc/` | data, its test, the hand numbers, the tables' build script | none |
| `assets-src/drone/drone.json` | the `props` block only (tasks 1.4, 1.5) | `w26-air-and-battery` (the `packs` block) |
| `Runtime/Flight/DroneSpec.cs` | `BuildFlapping`, `BuildInterference` (task 1.5) | check the line's state when 1.5 starts |
| `Runtime/Flight/RotorFlapping.cs`, `DamagedRotor.cs` | the sections' constants and labels; a read-only accessor (tasks 1.5, 1.6) | none known |
| `Runtime/Flight/Propulsion.cs` | not edited: `Aero` is public already | `w26-air-and-battery` 1.1 (the constructor scales k_T and k_Q by the density ratio: the tables stay coefficients, as here) |
| The goldens | re-recorded by 1.4 and by 1.5, each audited alone | every w26 change that moves a flight: one at a time on the line (D-152) |
| `openspec/changes/p6-flight-core/specs/propulsion/spec.md` | the line naming κ 0.0144 m for the APC 10×4.5MR (task 1.4) | none |

## 10. Sources

Read, with what was read:
- **UIUC Propeller Data Site, volume 1** (m-selig.ae.illinois.edu/props): the APC 10×5E's and 10×4.7SF's static, advancing and geometry files, each row; the site's page on its Ohio State comparison. **Brandt, J. B. and Selig, M. S., "Propeller Performance Data at Low Reynolds Numbers", AIAA Paper 2011-1255:** sections II (the tunnel, the thrust and torque rig, the 7,500 rpm motor), III (data reduction: eq. 2, the density from pressure and temperature; the velocity corrections) and IV (thrust coefficients rise with propeller speed, seen best in the static plots).
- **APC Propellers** (apcprop.com): the performance files PER3_10x45MR, PER3_10x5E and PER3_10x47SF, v2022-0915 (every static row; the named advancing blocks); "RPM Limits" (the formulas by family); "Engineering" (vortex theory with airfoil polars; the E63 blending to a Clark-Y-like section; "most useful when utilized on a comparative basis"); the 10×5E's product page (0.71 oz, the hub).
- **maxon, "ECX 32 flat UAV" data sheets:** the page "Propeller 10x4.5MR" (the propeller's specifications; the propulsion system performance table and its conditions), from the PDF's text layer.
- **Scorpion Power System, "Motor Propeller Data" charts** of the SII-2205-1490, 2208-1280, 3014-1220, 3020-780, 3020-1110, 3026-710 and 3026-890: the APC 10×5-E rows and the charts' note, from the PDFs' text layers.
- **T-MOTOR, "3115 900KV Unmarked Custom Brushless for Long-Range FPV"** (uav-en.tmotor.com): the specification, the test table and the flight test line, from the page's HTML.
- **Flash Hobby Arthur A3115 900 KV** (a reseller's page, flyingtech.co.uk): the specification, the test table and its note, from the page's HTML.
- **Hobbywing XRotor 3115 900 KV** (hobbywing.com): the specification (41 mΩ, 2.0 A at 24 V); its test PDF is images and was not read.

Named and not read (*to read*): the Ohio State curve of the APC 10×5E (McCrink and Gregory, AIAA Paper 2015-3296; the figure on the UIUC site); Brandt's M.S. thesis (UIUC 2005); APC's geometry archive (the PE0 files); published polars of the Eppler E63 and the Clark-Y at Reynolds numbers of 40,000–150,000; the HQProp MacroQuad 10×5's own listing (two resellers' pages refused the read); each A3–A11 source the inventory names.
