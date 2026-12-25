# Tasks

Each task is its own branch off the w26 line (`unity/physics/physics-integration-2--w26-close`) and its own PR into it (D-131, D-152). One fresh agent a task (D-029). The design, the sources and the proposed decisions are in `design.md`; the scenarios in `specs/aero-validation/spec.md`; the prop's and the motor's numbers in `docs/reviews/aero-validation/prop.md` and `motor-prop.md`.

- **Order:** 1.1 first. Then 1.2, 1.3 and 1.7 at once (no shared files). Then 1.4 (after 1.2 and 1.3, and once `D-TBD-a` is decided). Then 1.5, then 1.6. 1.8 after 1.4 and 1.7. The research units 2.1–2.9 share no files with section 1 and with each other only this file and `design.md` (each edits its own section); at most four agents at once (D-036).
- **Numbers:** the model numbers and the decisions are `TBD`; the orchestrator assigns them as each task lands (D-152).
- **A task's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Nothing is tuned.** A case that fails is handed back with its rows; a tolerance moves only by a decision (design 3, decision 9).
- **Shared with the other w26 changes,** one change at a time on them: `assets-src/drone/drone.json` (here the `props` block only), `Runtime/Flight/DroneSpec.cs`, `tools/flightbench/Program.cs` (append only), and the goldens (design §9).
- **Hand numbers:** `tools/flightbench/handcalc/aero_prop.py` prints every "hand" number of the two notes. A test asserts the spec's and the notes' literals, never a value computed from the constant under test (TST-06).
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` (a new file there needs its `.meta`) · `fb/` = `tools/flightbench/` · `data/` = `tools/flightbench/data/aero-validation/`.

**P-sim**, the proof that no result moved (for a task marked bit-identical):
- `dotnet run -c Release --project tools/flightbench -- --golden`
- `dotnet test tools/simtests -c Release` (about 15 minutes; never Debug): the failures are `tools/simtests/known-red.txt`'s and no more
- `python -m pytest tools/flightbench/tests -q`

**P-move**, for a task that moves the model: the same three, with every golden re-recorded **and audited case by case** (TST-02: each moved case with its cause and the size the notes predict); every moved test literal listed with its hand-derived new value; `dotnet run -c Release --project tools/flightbench -- --bench` before and after on AC with the power mode printed (the step's cost, PLT-07); the Unity EditMode suite (`SessionTests`, `DroneSpecTests`) once Unity can run.

## 1. The frame, the prop and the motor

- [x] 1.0 [physics-engineer] **Research and design A1 and A2, and the frame.** Fable, Complex. Done on `unity/physics/physics-integration-2--w26-aero-prop`: the twelve data files (684 rows) and their format, `tools/flightbench/tests/test_aero_validation_data.py` (22 pass), `tools/flightbench/handcalc/aero_prop.py`, the two notes, this change (`openspec validate w26-aero-validation --strict`). No simulation code.
- [x] 1.1 [physics-engineer] **The bench mode and its reader** (design §3, §4). Opus, Standard. Bit-identical. **Done on the three-blade prop (D-174)** in `w27-pilot-flight` 1.3d: `--list` 11 modules, `--data` 16 files and 995 rows (the data grew since this task), `nope` exits 2, a row a field short refused naming its file.
  - **New:** `fb/AeroValidation.cs`: the module registry (the eleven names, each with its note's path and its state), the CSV reader (the README's format; it refuses what `test_aero_validation_data.py` refuses, and reads numbers with `DetJson.ParseNumber`), the check row (source, locator, condition, data, model, tolerance, role), the known-wrong's rows, the printer and the exit rule of decisions 5–7.
  - **`fb/Program.cs`:** one branch for `--aero-validation` (`<module>`, `--list`, `--data`, `all`), appended, and a line in the header comment.
  - **Proof:** `dotnet run -c Release --project tools/flightbench -- --aero-validation --list` (eleven modules; `prop` and `motor-prop` read "researched"); `-- --aero-validation --data` (12 files, 684 rows, a hash each; exit 0); `-- --aero-validation nope` (exit 2); a copy of a data file with a row a field short is refused naming the file; P-sim.
- [x] 1.2 [physics-engineer] **The `prop` case, judged on model 112** (`prop.md` 5–9). Opus, Standard. Bit-identical. **Done on the three-blade prop (D-174)** in `w27-pilot-flight` 1.3d, by `prop3.md` 9: it exits 1 on Hobbywing's 90 and 100 % rows (`prop3.md` 10), its known-wrongs failing.
  - **New:** `fb/AeroPropCase.cs`: the static rows (`Propulsion.Aero(ω, 0)` at each row's rpm on the spec `DroneSpec` builds; the model's C_T and κ at its own 1.225 kg/m³ against the maxon rows reduced at 1.138 kg/m³ and against UIUC's coefficients; the Scorpion and Flash Hobby rows reported), the advancing rows (`Propulsion.Aero(ω, J·n·D)` at the UIUC runs' points; the zero-thrust advance ratio), each with the role and tolerance of `prop.md` 6 and 9; the same checks on the known-wrong, model 112's table read from `apc-computed-*.csv`.
  - **Expected:** on model 112 the flown table is the known-wrong, so the case **exits 1** with the rows `prop.md` 7.1 and 7.2 name: the static band over by 4.4, 4.0, 4.2 and 3.2 % at 8,500–9,300 rpm and κ under by 6.5–7.9 % at all 15 rows. That is this task's result; 1.4 turns it green.
  - **Proof:** the case's rows equal `python tools/flightbench/handcalc/aero_prop.py`'s sections 1–5 within the last printed digit; the table read from the CSV and the table flown agree within 0.2 % at every row; `prop.md` section 10 holds the pasted output with the commit; P-sim.
- [ ] 1.3 [physics-engineer] **Read what is named and not read** (`prop.md` section 3; design §10). Opus, Standard. No code.
  - **The Ohio State curve of the APC 10×5E** (the figure on the UIUC site; McCrink and Gregory, AIAA Paper 2015-3296): digitised by eye into `data/prop/osu-apce-10x5-advance.csv` with the reading's uncertainty in its `resolution` line. It is the hold-out for the inflow table.
  - **Brandt's thesis** (UIUC 2005): the uncertainty of the tunnel's thrust and torque, and the line the geometry's pitch angle is taken to; into `prop.md` 3 and 6 and the geometry files' `conditions` lines.
  - **APC's geometry file of the 10×5E** (the PE0 archive, apcprop.com's downloads page; the orchestrator approves the download first, with its name and size): `data/prop/apc-10x5e-geometry.csv` (station, chord, pitch, thickness, section), and the 10×4.5MR's beside it.
  - **Published polars** of the Eppler E63 and the Clark-Y at Reynolds numbers of 40,000–150,000: α_L0, the lift slope, the drag at the lift the stations fly; `data/prop/sections.csv`, each row with its figure or table.
  - **Read again from the rendered pages:** the maxon rows (the row whose speed the text layer lost, the two power cells) and the Scorpion rows; the HQProp MacroQuad 10×5's listing.
  - **Proof:** `python -m pytest tools/flightbench/tests/test_aero_validation_data.py -q` with the new files; the two notes updated; nothing under `sim/` touched.
- [x] 1.4 [physics-engineer] **The tables from the measured rows** (`D-TBD-a`; design 6.1's build rule; LA-001). Opus, Complex. Moves the model: `TBD`. **Done on the three-blade prop (D-174)** in `w27-pilot-flight` 1.3d (model 121): the rule on T-MOTOR's V3115 rows of the HQ1050-3, rebased by D-161; the script's literals at 9,000 rpm 2.136e-5 and 0.01787.
  - **New:** `tools/flightbench/handcalc/prop_tables.py`: builds `k_t_n_per_rad2_s2`, `kappa_m`, `reference_rpm`, `pitch_m` and the six arrays from `data/prop/` by the rule and prints them as `drone.json`'s lines; `--check` compares them with the file. `tools/flightbench/tests/test_prop_tables.py`: the file equals the script's output digit for digit, and the script's literals at 9,000 rpm are 1.347e-5 and 0.0154 within the last digit.
  - **`assets-src/drone/drone.json`:** the `props` block's table values, labels and notes (each part labelled as the rule's table has it). `h_force_n_per_m_s` keeps its value and gains one sentence: derived on model 112's sheet, re-derived by A3.
  - **`openspec/changes/p6-flight-core/specs/propulsion/spec.md`:** the line naming κ 0.0144 m for the APC 10×4.5MR follows the file.
  - **`sim/`:** nothing, unless the parser's rules (a ratio of 1 at the reference rpm and at J 0) need the table shaped to them; then say so and keep the lookup's bits for model 112's file.
  - **Expected moves** (`motor-prop.md` 6.2, 6.3): the hover's duty +1.4 points and its current +9–10 % at every cargo; full thrust −5.5 %; the thrust at J 0.17 up 13 % at one rotor speed.
  - **Proof:** `dotnet run -c Release --project tools/flightbench -- --aero-validation prop` exits 0 on the static, torque and axial-flow rows and still fails its known-wrong; P-move; `python -m pytest tools/flightbench/tests -q`; A11's shake shares and D-087's pitch-back printed before and after (`-- --shake`, `-- --pitch-back`), since both ride on the tables.
- [ ] 1.5 [physics-engineer] **One blade sheet, from the measured geometry** (`prop.md` 8; LA-002, LA-059). Fable, Complex. Moves the model: `TBD`. After 1.3 and 1.4.
  - **`assets-src/drone/drone.json` `props.blade`:** the stations' chord and section angle from the named prop's measured geometry, the thickness from APC's file re-scaled to the prop's mass (`p7f-damage`'s scenario: the blades and the hub weigh the prop within 0.1 g), each value's label and source.
  - **`sim/Flight/DroneSpec.cs`:** `BuildFlapping` and `BuildInterference` read `props.blade`; the second chord law goes. **Done in `w27-pilot-flight` 1.3d** (model 126), with α_L0 and c_d0 read from the file (`zero_lift_angle_rad`, `profile_drag`: a fit, for this task's polars to replace) and one red to turn, `EdgewiseThrustTests.TheBladeElementsAxialRatioIsThePropsPublishedTable` (`prop3.md` 8).
  - **`sim/Flight/RotorFlapping.cs`, `DamagedRotor.cs`:** the lift slope, α_L0 and the sections' drag from 1.3's polars at the stations' Reynolds numbers, each labelled with its figure; if the uniform path needs it, an induced-power factor derived from the annular path, named.
  - **Not here:** a stall cap or a Reynolds-dependent section. If the static tolerance cannot be met without one, hand the rows back.
  - **Proof:** P-move (the edgewise ratios, the flapping moments, the interference's weights and the damaged rotor's ratios move: each golden's cause named); `EdgewiseThrustTests`, `FlappingTests` and `DamageTests`' literals re-derived by hand.
- [ ] 1.6 [physics-engineer] **The consistency test: one prop, one truth** (`prop.md` 8; spec "One blade sheet, consistent with the tables"). Opus, Standard. Bit-identical. After 1.5.
  - **New:** `simtests/BladeSheetConsistencyTests.cs`: the grid, both blade-element paths, the tolerances; the known-wrong as literals (model 112's sheet and table: 6.0 points of static thrust over at J 0.405, 15.9 points of torque, zero thrust at 0.644 against 0.588), which must fail; 40 against 160 stations within its printed error (LA-058).
  - **`sim/Flight/DamagedRotor.cs`:** a read-only accessor for the intact blade's C_T and C_Q, if none is public.
  - **`fb/AeroPropCase.cs`:** the same rows printed, with the rows below 6,700 rpm reported.
  - **Proof:** `dotnet test tools/simtests -c Release --filter BladeSheetConsistency`; `-- --aero-validation prop` exits 0; P-sim.
- [x] 1.7 [physics-engineer] **The `motor-prop` case: the motor against the bench** (`motor-prop.md` 4–6.1). Opus, Standard. Bit-identical. **Done on the three-blade prop (D-174)** in `w27-pilot-flight` 1.3d, on 0.096 Ω: the 80 % row 5.17 % under (`motor-prop.md` 7), its known-wrong failing.
  - **New:** `fb/AeroMotorPropCase.cs`: at each T-Motor row the motor's current, duty and supply current from the core's own constants (`Propulsion.TorqueConstant`, `Resistance`, `NoLoadTorque`), asserted at 20–80 % throttle within ±5 %; one row proving the steady law is the core's (the core's `SubStep` run to rest at a held duty gives the same speed and current within 1e-6); the known-wrong (0.046 Ω); the 10, 90 and 100 % rows reported with the winding and magnet temperatures that close them (`MotorHealth`'s own laws, read, not copied); the Flash Hobby rows reported: the resistance each implies and the model at the row's throttle (`motor-prop.md` 6.4).
  - **Proof:** the rows equal `aero_prop.py`'s sections 5, 9 and 10 within the last printed digit; `-- --aero-validation motor-prop` exits 0 with its known-wrong failing; `motor-prop.md` section 7 holds the output; P-sim.
- [x] 1.8 [physics-engineer] **The hover and the punch at each cargo** (`motor-prop.md` 6.2, 6.3; spec "The hover and the punch are printed"; D-149's printed margin). Opus, Standard. Bit-identical. After 1.4 and 1.7. **Done on the three-blade prop (D-174)** in `w27-pilot-flight` 1.3d: the hand's literals within 0.02 %; the 1.7 kg hover 42.11 % with the 23.3 g props, inside the w27 band 42.1–43.8 % (`motor-prop.md` 7).
  - **`fb/AeroMotorPropCase.cs`:** the core's motors and bus run to rest at a held duty on a full pack, the duty that hovers each take-off mass found by bisection; the table of design 6.2; each number asserted within 1 % of the note's "corrected" columns (the hand's literals), and the note's table replaced by the case's own print.
  - **With `w26-air-and-battery` landed:** the same table in each season and at 1500 m, reported, with the pack's state it was flown at.
  - **Proof:** `-- --aero-validation motor-prop` exits 0; the thrust-to-weight and the punch margin at 3 kg printed; P-sim.

## 2. A3 to A11: a research unit each

Each unit is Fable, Complex, no simulation code: it reads the sources (the inventory names the first ones; "research, don't ask"), digitises the rows into `data/<module>/` in the README's format, writes `docs/reviews/aero-validation/<module>.md` in the note's format with the hand arithmetic in `tools/flightbench/handcalc/`, fills its section of `design.md` (the model and its equations, the checks with their roles and tolerances, the known-wrong, the seeds if it flies), adds its scenarios to the spec and appends its build tasks below. It prefers small-rotor data (8–12 inches) and says where only helicopter data exists and how the scaling is tested.

- [ ] 2.1 [physics-engineer] **A3 `forward-flight`** (design 6.3): the inflow derate, the H-force re-derived on the corrected sheet, the body's drag, the top speed and the cruise attitude at 0.8, 1, 2 and 3 kg. After 1.4.
- [ ] 2.2 [physics-engineer] **A4 `flapping`** (design 6.4). After 1.5.
- [ ] 2.3 [physics-engineer] **A5 `vortex-ring`** (design 6.5).
- [ ] 2.4 [physics-engineer] **A6 `ground-effect`** (design 6.6).
- [ ] 2.5 [physics-engineer] **A7 `interference`** (design 6.7).
- [ ] 2.6 [physics-engineer] **A8 `wake-wander`** (design 6.8).
- [ ] 2.7 [physics-engineer] **A9 `hull-moment`** (design 6.9): the decision first, fly it or remove it.
- [ ] 2.8 [physics-engineer] **A10 `wind`** (design 6.10): every recalled source re-read and cited by page, figure or table.
- [ ] 2.9 [physics-engineer] **A11 `shake-attribution`** (design 6.11): the standing test, re-run by every later model change.

## 3. Close

- [ ] 3.1 [physics-engineer] **The inventory's and the ledger's aero rows** carry their resolution and its evidence (`docs/reviews/loose-ends/part-a.md`, `part-b.md`, `docs/reviews/physics-ledger.md`): no aero row without one, no "built, unproven" aero row, no `recalled`. Quick.
- [ ] 3.2 [qa-engineer] **Review against the spec's scenarios:** every case run and mutated once to see it fail, the data test, the golden audits of 1.4 and 1.5 read case by case, `dotnet run -c Release --project tools/flightbench -- --aero-validation all` exits 0.
