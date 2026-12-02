# Proposal: r2-law-switches

**Owner:** physics-engineer. **Also building:** qa-engineer (the list of what retires, 1.17). **Reviewers:** qa-engineer; world-builder reads 2.06's edits in the world folder. **Tier:** Standard (D-033); 2.04 is Fable's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 2: later changes to the physics must be easier); VISION.md §4 (the physics must be provable, so a crash can be told from a bug). **Requirements:** LOG-02, TST-05.

## Why

Every past physics law stays switchable in the shipped core, and the list only grows: 55 switches, 77 kept audits that re-fly older models through them, a mirror of those audits in flightbench, and old drone fixtures. Each new law threads one more flag through the setup, the core, its subsystem, the log header and the tests. Yet no build replays an older model's flight: a replay refuses a log of another model. So the switches serve the test suite, not old flights.

QA has classed every switch and audit (unit 1.17, filed here as `law-switches.md`): a switch stays while a live test or bench judge needs it as a target's known-wrong; a switch or audit whose only use is re-flying a superseded model goes. 45 switches stay and 10 go, with 70 of the 77 kept audits, flightbench's mirror and two fixtures. The pilot's build sets no switch.

One pilot's flight is also assembled in four places: the app, the replay tool, the goldens and the benches. A model once missed the player's flights that way, until someone noticed.

## What Changes

- **The tether's six superseded switches retire, and all 70 superseded audits go in one pass** (unit 2.04), with flightbench's mirror and two old drone fixtures. `FlightSetup` moves to its own file.
- **The contact, stem and airframe switches that only audits used retire** (2.05): the blade root, the part push and the strike load.
- **The version-1 wake layout retires** (2.06).
- **One builder for the pilot's flight** (2.25), used by the app's session, the replay tool's scripted flight, the powered golden and the benches that mean "the pilot's flight".
- **The switches that remain grouped into one value per area** (2.26 ◇, conditional), with the same header bytes.

## Non-goals

- No physics result changes for model 109: no golden is re-recorded and the header's pinned bytes do not move.
- No live known-wrong is removed: every target keeps the test that its known-wrong must fail.
- `FlightSetup.StemWash` and `AeroSpec.HullOn` are not old-law switches and are not touched: their "off" is the law every flight and every golden flies.
- The four tether paths that the retiring fields only implied stay in the step: a kept switch still reaches each.
- The log's header keeps every retired entry: written as its constant, and still read.
- No test that is red at the base is fixed here: "the same as the baseline" is the bar (D-130).
- **What is given up, by design:** the ability to re-fly the retired models on today's code. Their proofs stay in git at a tag on the frozen base.

## Capabilities

### New Capabilities

- `flight-setup`: how a flight's setup is assembled: which law switches the core carries and when one retires, and the one builder for the pilot's flight.

### Modified Capabilities

None. The `physics-log` requirements about the header hold as written: its bytes do not change.

## Impact

- **Gone:** 10 switches (of the tether's six, two take step code with them and four are fields only; the other four each take their own branch), 70 kept audits in the golden tests, 4 whole tests and parts of 3 more outside them, flightbench's audit mirror, `drone-model70.json` and `drone-model13.json`, and the helpers only audits used.
- **Changed:** `FlightCore.cs` (the setup moves out; one read goes), the fiber line and cuts, `ContactSpec.cs` and its readers, the stems and prop strikes, `AirframeModes.cs`, the wind setup and the wake grid's layout rules, `LogHeader.cs` (the name lists and the setup mapping; the bytes stay), the golden flights' file and tests, flightbench's powered-flight and rate-tracking cases.
- **New:** `FlightSetup.cs`; the pilot's flight builder in the sim core; `law-switches.md` in this change.
- **The speed lane gains little code from this:** in the line's files only two branches leave the step. Most of the gain is test-loop time and fewer paths to prove.
- **Decisions:** the old-law decision is QA's call, not the pilot's: nothing the pilot can fly or see changes (planned as D-132, with its text corrected: no Unity gate tag exists, so the proofs' home is a new tag).
- **Branches:** the units branch from the build branch and open their PRs into it, and this change lives there too (D-131).
