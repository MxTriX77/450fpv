# Design: r2-step-phases

## Context

See proposal.md for why. The evidence, by audit and section name (the audits and the plan of works are the orchestrator's local planning files in `.claude/refactor/`, not in the repository, so they are cited and not copied):

- **Physics audit:** §1.5 "The threading model" (what a step is), §1.7 "How a new effect plugs in today", proposal P12 (its parts P12c, P12d and P12e).
- **Architecture audit:** §1.1 "The module map" (inside the sim assembly the folders are not layers), §1.2 "Coupling hot spots" (the biggest files and methods), §1.6 "What is already good (do not touch)", problem P9, proposal S6, and its hazards for whoever implements.

| Fact | Value | Label |
|---|---|---|
| `FlightCore.cs` | 1,304 lines before the phase timer; `Advance` 92 lines of direct calls with null-guarded optional parts | measured |
| The step's order | wind frame, propulsion and controller, drag, contact forces, the line's force, rigid body, loose pieces, contact sweeps, prop strikes and stems, the line's step, rain film | measured (the code) |
| Where the order's rules are written | in comments: which phase may read what another wrote this step | measured |
| The phase timer's names | 8 phases of the step and the line's and the stems' parts under them | measured (`r1-measurements` 1.04) |
| `FiberLine.cs` / `CableChain.cs` / `FiberContacts.cs` | 2,130 / 2,163 / 2,082 lines; their longest methods 185, 171 and 124 lines | measured |
| `ContactModel.cs` | 4,810 lines, 96 methods, the longest 235, 153 and 149 lines; one partial file of 861 lines beside it | measured |
| What one new effect touched | 11 files, 342 lines | measured (model 72's commit) |
| Folder edges inside the sim | flight with contact, tether and wind, both ways; contact with tether and with wind, both ways; world to flight; wind to log | measured (from `using`s and type uses) |
| Of those, accidents of file placement | 2: the world uses the flight folder only for the JSON reader; the wind uses the log's only for one small type | measured |
| Physics model | 109, unchanged | measured |

## Goals / Non-Goals

**Goals:** what a phase reads and writes is in its signature; a phase of the line or of the contact model sits in a file a person can hold in their head; the folders' allowed edges are fixed by a test.

**Non-Goals:** see the proposal. In addition, this change adds no physics. The model and its equations, the 1 kHz step, the randomness and what is logged are as they are.

## Decisions

**1. The step stays statically composed.** Two proposals met: `Advance` as an explicit list of phases (physics audit P12c), and keep `Advance` as it is (architecture audit §1.6). They are compatible: the same order, direct calls, no list object, no delegate, no virtual call. Only what each phase reads and writes becomes explicit.

**2. A phase is one method whose signature states its inputs and outputs** (2.29). What it reads comes in as arguments; what it writes goes out by reference or as its result. A phase reads nothing that another phase writes in the same step except through an argument, so the order's rules move from comments into the calls of `Advance`. Optional parts stay null-guarded where they are. The phases are the ones the phase timer already names, so the timer's marks sit on the phase boundaries.

**3. The order is written once and checked.** A step-order test reads `Advance`'s source, as the step-purity test reads sources today, and finds each phase called once in the stated order. The same list is the recipe for adding an effect: one class, one phase call, one section in the log (`r2-log-contract`).

**4. The line's step in four phases** (2.30): its air, its solve, its cuts and its trail, each a method with stated inputs and outputs across `FiberLine.cs` and `CableChain.cs`. The contact pass is already three stages (`r2-step-speed` 2.07). No test file changes: the line's tests fly the same public step.

**5. The contact model, only in a quiet window** (2.31, 2.32, 2.33 ◇). The 4,810-line file is cut into partial files along its phases, one unit each, in series because they share the file: the sweeps; then the legs and the soil; then the body pairs and the blades. Each move is a move: methods go to a partial file with their bodies unchanged, then their inputs and outputs are stated. The condition is that no open change holds an unticked task on the contact model's files; the orchestrator checks it when the first unit is due. A Fable review reads each unit's diff, since a moved line in this file can change a contact.

**6. Each unit must be not slower.** A stated input can cost a copy. The heavy bench and a logged flight's replay run old and new interleaved, and the new mean must be no more than 1.03 times the old (**assumed** tolerance, as in `r2-step-speed`). The allocation probe must read 0 B.

**7. Layers by test, not by assembly** (2.28, Quick). The sim stays one assembly: splitting it could cost inlining across the hot path (**assumed**, architecture audit §1.6), and a test buys the same discipline.
- The JSON reader moves from the flight folder to a new low folder, `Data/`, with its `.meta`. Its namespace stays, so no `using` changes and the static-state test's type names stay.
- A layering test, in the style of the step-purity test, fixes the allowed edges. From the bottom: the math and the data folder; the world; the areas (wind, contact, tether, flight and the controller), which may use each other; the log's composition on top.
- The wind's use of one small type in the log's folder is allowed with its reason until `r2-log-contract` 2.21 moves that type down, and 2.21 removes the row.
- The step-purity test's folder list gains the new folder.
- The same low folder later takes the log's writer, reader and layout builder (`r2-log-contract` 2.20), so the areas' log sections can use them without reaching up.

**8. The order on the shared files.** `FlightCore.cs`: `r2-step-speed` 2.14 and 2.12, then 2.29. `FiberLine.cs` and `CableChain.cs`: `r2-step-speed` 2.11 and 2.16, then 2.30. The contact model's files: `r2-step-speed` 2.14 and 2.16, then `r2-law-switches` 2.26 ◇ if it runs, then 2.31, 2.32, 2.33 ◇.

## Risks / Trade-offs

- [A moved line changes a result] → The goldens, the floor run, the sim suite by name and the local logs' replays, after every unit.
- [A stated input costs time on the flight thread] → Decision 6; a unit that is slower is not merged.
- [A feature lands in the contact model while it is being cut] → The condition of decision 5; the three units are in series and small in what they change.
- [The layering test freezes an edge that should go] → Each allowed edge carries its reason, and the one known accident left has the unit that removes it.
- [A moved file breaks Unity's references] → It moves with its `.meta`; the namespace stays; the project compiles in Unity and in .NET.
- [Feature work lands in the same files] → The order above; units on shared files rebase as features land.

## Open Questions

- Whether a phase is a method of the core or a static method that takes the core's parts is 2.29's to settle; either states its inputs and outputs. It does not change the tasks.
