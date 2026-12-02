# Design: r2-law-switches

## Context

See proposal.md for why. The evidence:

- **QA's list** (unit 1.17), filed in this change as `law-switches.md`: every switch and kept audit classed, with the test that needs each one that stays. It is the working list for 2.04, 2.05 and 2.06.
- **Architecture audit:** §1.2 "Coupling hot spots" (the setup's loose booleans; the pilot's flight assembled in several places), §1.5 "Tests and tooling as a cost", problems P2 "Every past physics law stays switchable in the shipped core" and P7 "One pilot's flight is assembled in four places", proposals S2 (one builder), S3 (group the switches) and S4 (an audit horizon).
- **Physics audit:** §1.7 "How a new effect plugs in today", proposal P12b.

The audits and the plan of works are the orchestrator's local planning files (`.claude/refactor/`, not in the repository), so they are cited by section name and not copied. QA's list is in the repository with this change.

| Fact | Value | Label |
|---|---|---|
| Law switches in the core | 55: the tether's 19, contact and stems 21, wind and the wake grid 5, rotor, airframe and controller 10 | measured (QA's list) |
| They stay | 45: 13, 19, 4 and 9 | measured |
| They go | 10: 6, 2, 1 and 1 | measured |
| Kept audits in the golden tests | 77; 70 go, 7 stay (the current pins and two properties) | measured |
| Kept audits elsewhere | 4 whole tests and parts of 3 more, and flightbench's mirror; all go | measured |
| Old drone fixtures | 5; 2 go, 3 stay | measured |
| Test methods that assert a known-wrong | 98, and flightbench's tether judge | measured |
| Switches the pilot's build sets | none: a test checks the app's setup against the powered golden's, field by field | measured |
| Uses of the tether's switches in the line's step | 23 in the fiber line, 9 in the chain; they shrink little | measured |
| Sites that build a flight's setup | 40, in four families: the app, the replay tool, the goldens, the benches | measured (architecture audit) |
| Red tests of the sim suite at the base | 7 of 1,030 | measured (the header pin's run; `r1-test-loop` 1.01 freezes the list) |
| Of those 7, kept audits that go | none, by name | derived (the two lists compared) |
| Unity gate tags in the repository | none | measured (`git tag -l`, `git ls-remote --tags`) |
| Physics model | 109, unchanged | measured (the code) |

## Goals / Non-Goals

**Goals:** the core carries only the switches a live target needs; the superseded audits leave the test loop; a new effect is switched on for the pilot's flight in one place.

**Non-Goals:** see the proposal. In addition, this change adds no physics. The model and its equations, the 1 kHz step, the randomness and what is logged are as they are. Nothing the pilot can fly or see changes.

## Decisions

**1. Retire first, group later.** Two proposals met here: group the switches and then retire some on the pilot's word (architecture audit S3, S4), and let QA name what retires (physics audit P12b). No build replays an older model's flight, so nothing the pilot can fly or see is at stake: it is QA's call (planned as D-132). Retiring comes first, so the units after it prove fewer paths; grouping what is left is conditional (decision 9).

**2. The rule.** A switch stays if a live test or a bench judge still needs it as a target's known-wrong or as a measurement configuration, or if the pilot's build sets it. A switch or audit goes if its only use is re-flying a superseded model. QA's list applies the rule to all 55 switches and to every kept audit, and names the test for each switch that stays.

**3. Three conditions keep every golden and the header where they are.** Each is a check in the unit that touches it:
- **The header keeps writing each retired entry as its constant** (false, or wake version 2) and keeps reading it, so the header's bytes stay those of the pin (`r1-measurements` 1.02). The names leave the header's name lists; the suite checks those lists against the setup's fields.
- **The contact golden's flight builder is rewritten with care.** Today any tether flight in it defaults to the known-wrongs of two earlier designs, and only the tether golden turns them off. Flipping that default must leave the tether golden's hash and the other five current pins unchanged.
- **The four implied tether paths stay.** The wake reach, the line before design 21, the hold without press and the intact edge are each reached through a kept switch (the line's implication chain, in QA's list §1). 2.04 removes those four fields, their terms in the chain, their header mapping and the builder's plumbing, not their branches. Only the sliding trail's and the one strength's branches leave the step.

**4. Two switches are never classed as old laws:** `FlightSetup.StemWash` and `AeroSpec.HullOn`. In each, "off" is the law every flight and every golden flies, and "on" is a forward option. Deleting either off side would move every golden.

**5. The 70 superseded audits go in one pass, in 2.04.** The audits are tests, not switches, and they live in the two busiest test files. Three passes over those files, one per area, would triple the rebases (QA's own preference). So 2.04 deletes all 70, the mirror in flightbench's powered-flight case, the two fixtures and the helpers only audits used; 2.05 and 2.06 then retire their switches and the few audits outside the golden tests. The helpers live tests need are listed in QA's list §6 and are kept through the cull.

**6. Where the retired proofs live.** The plan said "at the gate tags", but the repository has no Unity gate tag. The orchestrator tags the frozen base (`r1-test-loop` 1.01's commit) as `unity/audit-horizon-m109` and pushes the tag before 2.04 merges. Every retired audit has that tag as its home. First 1.01's red list is crossed with the audits: an audit already red at the base carries no proof and is named as such in 2.04's handoff. By the list of the header pin's run, none of the 7 red tests is one of the audits that go (**derived**; 1.01's frozen list confirms it).

**7. A flag for QA: two of the red tests are a kept switch's own judges.** `TipsInTheSoilHoldAPushAcross` and `ALandingOnSodHasTheDronesWeight` are among the 7 red tests, and they are the tests QA's list names for the leg tips' known-wrong. That switch stays regardless: it is the skid airframe's ground law, flown by about 40 test files. But "every remaining known-wrong still fails its target" cannot be read from those two tests while they are red, and 2.05's handoff says so.

**8. The fences, as corrected by QA's list §7.**
- 2.04 also holds `FiberCuts.cs` (the one strength's step code), flightbench's powered-flight case and its project file (the audit mirror), and flightbench's rate-tracking case (it prints a constant that goes with an audit).
- 2.05 also holds `AirframeModes.cs` and one read in `FlightCore.cs` (the strike load belongs with the stems).
- 2.06 also holds the wake grid's layout rules in the world folder: `WakeGrid.cs` and `WakeGridObstacles.cs`, not `WakeGridWorker.cs`, which `r2-flight-threads` 2.02 holds. The world builder reads that diff.
- The app needs no edit: it names no retiring switch, so the ignored stub the plan had for the session file is not needed.
- The lag tool no longer patches the line's source (`r1-measurements` 1.04), so an edit there cannot break its build.

**9. Grouping what remains** (2.26 ◇; architecture audit S3). One value per area in place of loose booleans, the same header bytes, mechanical across the setup sites. Its trigger was "more than a handful remain". By QA's list 13 tether booleans and 16 contact booleans stay (**measured**), so on count the trigger holds. It stays conditional on one judgement: whether the grouping still pays once one builder sets the pilot's flight. The orchestrator decides after 2.25.

**10. One builder for the pilot's flight** (2.25; architecture audit S2). One function in the sim core takes the drone's spec, the pilot's options, the world and the data tables and returns the pilot's setup. The app's session, the replay tool's scripted flight, the powered golden and the benches that mean "the pilot's flight" call it. A new effect is then switched on in one place. A bench or test that means a different flight keeps building its own. The proof is the goldens, the session tests and the smoke test's own replay.

**11. Two follow-ups of `r2-app-seams` 2.44 land in 2.25,** because they are in the session file it holds: the session's own mapping from the pilot's rain choice to the sim's rain level moves beside the one mapping 2.44 made, and the session's profile load takes the calibration store's tolerant load in place of the throwing one inside a catch.

**12. The order on the shared files.** `LogHeader.cs`: `r1-measurements` 1.07, then 2.04, 2.05, 2.06, then `r2-log-contract` 2.21 and 2.22, then 2.26 ◇. `FlightCore.cs`: 2.04 (the setup moves out), 2.05 (one read), then `r2-flight-threads` 2.03. `FiberLine.cs`: 2.04, then `r2-step-speed` 2.07. The contact model and the stems: 2.05, then `r2-step-speed` 2.13 and 2.14. `WindField.cs`: 2.06, then `r2-step-speed` 2.10. The golden flights' file and the scenario sources: `r1-test-loop` 1.15, then 2.04, 2.05, 2.06, then `r1-test-loop` 2.24, then 2.25, then `r1-test-loop` 2.27. `FlightSession.cs`: `r2-flight-threads` 2.18, then 2.25, then `r2-app-seams` 2.43.

## Risks / Trade-offs

- [A retired audit was the only proof of something live] → QA's list names a live test for every switch that stays; the 98 known-wrong tests and the bench judges must pass before and after; the tag keeps every retired proof.
- [The contact golden's default flip moves a hash] → The six current pins are compared before and after, and 2.04 does that step in a commit of its own.
- [The header's bytes move] → The header pin, in every unit that touches the header.
- [A real regression hides among the red tests] → Every proof compares the failing tests by name against 1.01's list.
- [2.04 is at the top of its size] → It commits after each piece (the cull, the flip, the six switches, the file move), so a stopped agent loses nothing. If it runs long, the file move becomes a unit of its own.
- [The builder changes the app's setup] → The test that compares the app's setup with the powered golden's, field by field; the smoke test's replay.
- [Feature work adds a switch meanwhile] → The rule of decision 2 classes it when it lands; the units rebase.

## Open Questions

- QA's list leaves one judgement call: the range test that flies model 50's whole stack to show a tunnel. It goes with 2.05; if QA wants a field-scale known-wrong for the hanging give, a run on model 109 with that switch alone decides whether it still tunnels. It does not change the tasks.
- The controller's gyro range stays, bundled with the clean sensors' known-wrong. It can go only if a run shows that known-wrong still holds with the gyro clipped.
