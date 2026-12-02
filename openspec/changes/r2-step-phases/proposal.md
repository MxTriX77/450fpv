# Proposal: r2-step-phases

**Owner:** physics-engineer. **Reviewers:** qa-engineer, and a fresh code review and plan-conformance review for each Complex unit (D-034); each contact unit gets a Fable review. **Tier:** Complex (D-033); 2.29 and 2.30 are Fable's, 2.31 to 2.33 ◇ are Opus's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 2: later changes to the physics must be easier); VISION.md §4 (the physics must be provable). **Requirements:** PLT-04.

## Why

The step's order is fixed and readable, and it should stay so: one `Advance`, direct calls, no plugin list. But which phase may read what another wrote in the same step is written in comments, not in types. Three files hold most of the step, and one of them is 4,810 lines: a phase inside them cannot be timed, benched or handed to a worker without first being cut out. And the sim's folders are not layers: the world reaches into the flight folder for the JSON reader, which is an accident of where a file was put.

After the speed lane, these files are quiet. That is the time to make the next effect easy to add: one phase with stated inputs and outputs, in a file of its own size.

## What Changes

- **`Advance` as named phases with stated inputs and outputs** (unit 2.29): the same order, the same direct calls, no list object. Each phase is one method whose signature says what it reads and what it writes.
- **The line's step cut along its phases** (2.30): air, solve, cuts, trail. Its contact pass was cut by `r2-step-speed` 2.07.
- **The contact model cut the same way, in series** (2.31, 2.32, 2.33 ◇, conditional): the sweeps; the legs and the soil; the body pairs and the blades. Only when no contact feature is open.
- **Layering inside the sim** (2.28, Quick, beside this change): the JSON reader leaves the flight folder for a low folder of its own, and a test fixes which folder may use which.

## Non-goals

- No physics result changes: the model stays 109, no golden is re-recorded, and the step's order does not change.
- No plugin list, no virtual dispatch, no phase objects: the step stays statically composed.
- The sim stays one assembly. The layers are checked by a test, not by splitting it.
- No speed-up is claimed: each unit must be not slower. The speed-ups are `r2-step-speed`.
- No test file changes in 2.30: the line's tests fly it as they are.
- Sim constants do not move into data files: each such move changes a hashed file.

## Capabilities

### New Capabilities

- `step-structure`: how the step's code is laid out: a fixed order of named phases with stated inputs and outputs, the line's and the contact model's steps cut along their phases, and the sim's folders as layers checked by a test.

### Modified Capabilities

None. `sim-core-build`'s requirements (the engine-free package, the same sources outside Unity) hold as written.

## Impact

- **Changed:** `FlightCore.cs` (the phases' signatures), `FiberLine.cs` and `CableChain.cs` (the line's phases), and under the condition `ContactModel.cs` and its partial files.
- **Moved:** `DetJson.cs` to a new low folder, with its `.meta`; its namespace stays.
- **New:** a layering test and a step-order test in the sim suite; one row in the step-purity test's folder list.
- **Branches:** the units branch from the build branch and open their PRs into it, and this change lives there too (D-131).
