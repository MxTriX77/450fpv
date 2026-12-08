# Proposal: w26-aero-validation

Tier: Complex (D-033). Owner: physics-engineer. Reviewers: qa-engineer (the scenarios, the data rows, the golden audits), asset-artist (the drawn blade, if the sheet's planform is taken into the model). Requirements: PHB-03, PHB-04, PHY-07, PHY-08, PHY-09, PHY-10, PHY-13, PHY-14, PHY-17a, PHY-26, DRN-03, TST-02, TST-03, TST-06. VISION §2 (points 1, 4 and 6: the liftoff, the motors, the wash) and §4.2 (the physics engine). Decisions: D-152 (the w26 scope's own line), D-024, D-028, D-066, D-069, D-087, D-089; proposed here as `D-TBD-a` to `D-TBD-c` (design §7).

The scope is the pilot's "close the physics" prompt, Area A: "aerodynamics, proven or gone". This change is the frame all of Area A uses, with its first two modules researched: A1 (which prop is flown) and A2 (the motor and prop as a system). A3 to A11 have their sections, filled by later research units. Research, data and design only: no simulation code was written or run.

## Why

- **Nothing in the repository holds the flight model to a published row.** `flightbench`'s modes print the model against itself, against its known-wrongs and against the footage's bands. The scope's rule is that every piece of deep physics in the code is proven against real data or removed; today there is no place where a measured number meets a model's.
- **The prop flown is a computation for a prop this drone cannot carry** (A1, `docs/reviews/aero-validation/prop.md`). The thrust and torque tables are APC's computed file for the 10×4.5MR. Its maker rates that prop to 10,500 rpm; the model hovers 3 kg of cargo at that speed and turns it at 14,840 rpm at full throttle.
  - Against a maker's bench of that very prop the table reads 4 % too much thrust at the hover, 11–24 % too much below 6,000 rpm and 7 % too little torque for its thrust.
  - Against the wind tunnel's two measured 10-inch props, the table loses thrust too fast in axial flow: zero thrust at an advance ratio of 0.588 where the measured props reach 0.66–0.68.
  - The inventory's "11–21 % more thrust" row is a different prop, of another blade count or an unpublished one.
- **The blade sheet agrees with its table only where it was fitted** (A1). The helix, the chord and the two fitted coefficients reproduce the static point and miss the table by 6 points of static thrust at an advance ratio of 0.41 and by 16 points of torque. Five models fly that sheet.
- **The motor is right through the hover and strong at the top** (A2, `motor-prop.md`). Against an independent maker's bench the DC motor gives the current within 3 % from 20 to 80 % throttle and 10 % too little at full throttle. With the corrected prop the punch margin at 3 kg is 0.93 g against today's 1.04 g.

## What Changes

- **One bench mode for all of Area A:** `flightbench --aero-validation <module>` reads a module's digitised rows and `drone.json`, evaluates the core's own functions at each row's conditions, prints the datum, the model's value, the difference, the tolerance and the margin, and passes only when every asserted row is inside its tolerance and every known-wrong fails (design §3).
- **A data folder with one format** (`tools/flightbench/data/aero-validation/`): every row carries its source and where in the source it was read. Twelve files and 684 rows come with this change; a test holds them to the format.
- **A note a module** (`docs/reviews/aero-validation/<module>.md`) in one format: the source, the data, the bench conditions, the tolerance, the expected result, the result and the resolution of each loose-end row.
- **A1, the prop:** the thrust and torque tables rebuilt from measured rows by a script (never hand-edited); the blade sheet rebuilt from the measured geometry and the sections' published data, its chord law written once; the consistency test "one prop, one truth". A physics change: a new model number, every powered golden re-recorded and audited case by case.
- **A2, the motor and prop:** the motor checked against a bench its resistance was not derived from; the hover's throttle and current at 0.8, 1, 2 and 3 kg, the thrust-to-weight and the punch margin printed.
- **A3 to A11:** a section each with what is known and what its research unit must bring (design §6).

## Non-goals

- New aerodynamic theory (the scope's rule). The one candidate named, a lift cap on the stalled inner blade, enters only if the consistency test shows it is needed, by its own decision.
- Tuning any constant to make a case pass. If a model and its data disagree, the unit hands back the rows.
- The research and the cases of A3 to A11: each is a later unit of this change.
- The air's temperature and density, the battery and rain on the props (`w26-air-and-battery`); the controller, the gyro and the motor and ESC loop (`w26-pid-wobble`); the contact (`w26-contact-step`). Where this change's numbers feed them, the notes say so.
- Measuring the pilot's own prop. It is one kit question at a gate, and nothing waits on it.
- The drawn prop's look.

## Capabilities

### New Capabilities
- `aero-validation`: the bench mode, its data and notes, and the validated claims of each aero module, starting with the prop and the motor.

### Modified Capabilities
- None in the main specs. The open change `p6-flight-core`'s propulsion delta names κ 0.0144 m for the APC 10×4.5MR; task 1.4 edits that line when the table moves.
