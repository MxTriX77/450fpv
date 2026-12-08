# Proposal: r0-safety-net

**Owner:** qa-engineer. **Also building:** physics-engineer (the characterization flights, the record's pin, the benches as data), world-builder (the world goldens), tech-artist (the render pin, the feed card, the scene baselines, the drawn side's pins, the flight bench), game-developer (the session's pins, the net build, the load bench). **Reviewers:** a fresh qa-engineer that did not do the unit (D-034); physics-engineer signs off the world goldens (team.md); a code review and a plan-conformance review for each Complex unit. **Tier:** Complex (D-033).
**Motivated by:** the pilot, 2026-12-08: "carefully create whatever tests we need for the older and newer functionality because the next scope will be refactoring and optimizations of physics, loading, graphics, and performance for the weaker PCs WITHOUT losing physics or quality elsewhere"; D-130's hard constraints (no result changes, the look as it is, a flight replays bit for bit); VISION.md §3 (smooth on most computers and ultra smooth on this one, with the look as realistic as it is) and §4 (the physics log must tell a bug from the pilot's error). **Requirements:** TST-01 to TST-06, LOG-02, LOG-04, PLT-02 to PLT-07, REAL-01, REAL-03, REAL-05, FEED-00, FEED-10, FEED-12, VIS-01, VIS-03, VIS-04, VIS-07, OSD-01, OSD-04, INP-04.

## Why

The refactor's rule is "the same as before", and today most of "before" is not written down in a form a unit can be held to. The inventory (design.md, "What exists") found five holes:

- **Physics is pinned where six golden flights and a handful of other pinned flights fly, and nobody knows where that is.** How much of the core they reach has never been measured. What is known: no pinned flight is on the track map; none of the six goldens detaches a leg (the ARM64 golden run found it); and the heavy case, the storm with a line of 50 to 60 nodes beside buildings, which is where the step's time goes and what the speed lane rewrites, is flown by a bench that compares its two runs with each other and pins nothing. Whether a cut line, a run-out, the stand or the cargo's ends are reached is open.
- **Only one runtime of three has a standing check.** The goldens run on .NET in Release. On Mono they sit inside an EditMode run that does not finish. The IL2CPP player is checked by hand on the pilot's private logs, and every new physics model leaves none to check, since a replay refuses an older model's log. Debug is never flown (TST-05).
- **The look's proof is a sentence.** "The stills, before and after, byte for byte" has no tool, no stated measure, no committed baseline and no tier. Two renders of one map still already differ by 4.8 code values (measured). Every capture runs in the editor, which compiles any shader variant on demand, so a variant stripped from the player would not show; the refactor's first graphics unit strips variants.
- **Performance has requirement lines and no regression line.** The one quiet benchmark is the farmland's noclip path on the top preset, from before the plants, the track map, the lens drops and the wet look. Nothing measures the flight view, a lower preset, a weaker GPU, loading, restarts or memory, and no number carries a tolerance, so 87 small "not worse" steps can add up unseen.
- **"The same failures as before" exists for one suite of five.** The sim suite has its red list by name. The input, feed and EditMode suites, the Python tests and the smoke test's lines have none, and the list's own evidence file was never committed.

## What Changes

- **Names.** Every suite's failures, the smoke test's check lines and its shots are frozen by name at the restart base, with a comparer that reports a new failure even when the count is unchanged, and a ledger that says how a baseline may move.
- **Physics.** The pinned flights' reach is measured and published. Characterization flights pin what the refactor edits and no golden flies, the heavy case is pinned, and one seed sweep covers the per-flight draws. The pilot's flight as the app builds it is pinned per map and weather. The step record's bytes are pinned field by field, as the header's already are. Every play map gets a world-query golden, with the line's queries. The pinned set gets a row per runtime: .NET Release and Debug, Mono, IL2CPP. Every scripted player run's logs replay on .NET.
- **Step cost.** The benches print their results as data, and one tool runs base against head interleaved and holds each phase to a tolerance sized from a base-against-base run.
- **The look.** One stated measure compares two pictures. The feed alone is pinned on a fixed card for every event and loss state. The scene is pinned through the feed per map, light, weather and quality tier. The render settings are pinned line by line without the GPU. What the drawn side computes from a flight and never logs (the cut pieces, the dust, the plants' wash, the lens's water) is pinned on a pinned flight. A net build with strict variant matching makes a stripped variant loud, and its shots are compared.
- **Budgets.** The flight view is benched per map, weather, tier and bench state; loading, restarts and memory get a bench of their own. Each budget line holds the requirement's limit with its margin and a regression line with a tolerance sized by its false-failure rate. Runs answer pass, fail or not comparable.
- **Proof that the nets can fail.** Each new check is shown failing on a planted regression before it counts as a net (TST-06).
- **Order.** Six gates say which net must be in, with its baseline captured, before which kind of refactor unit merges.

## What it absorbs, extends and precedes

| Unit of the refactor's plan | Here |
|---|---|
| `r1-test-loop` 1.01, the part still owed (EditMode's, the input and feed suites', the per-test times, the baseline document) | **absorbed** by 1.1 and 1.2, widened to the Python tests and the smoke test |
| `r1-measurements` 1.16, GPU time per pass in the flight view | **absorbed** by 4.1, widened to three maps, the tiers, the bench states and the log's own step times |
| the plan's 3.05, the same bench on the built-in GPU | **moved forward** as 5.4 ◇, still waiting on the pilot's yes |
| the plan's 3.01, its test that the top tier equals the committed values | **moved forward** as the render pin, 3.2 |
| the plan's 3.04, strict variant matching in smoke builds | **moved forward** as a build option, 3.5; the keep-list stays with 3.04 |
| `r1-measurements` 1.02 (the header's pin), 1.09 (the heavy bench), 1.03 (the variant report) | **extended**: the record's pin, the heavy case's hash, nothing for the report |
| the proof sets P-sim, P-step, P-look and P-app of every `r1-*` and `r2-*` change | **given their tools and baselines**; three sets are added: P-names, P-time and P-load |
| `r1-test-loop` 1.06 and 1.12, `r1-measurements` 1.11 and 1.14 | **required**, not absorbed: the Mono row needs the categories and the editor's subset, the IL2CPP row needs simbench |
| `r1-measurements` 1.05, `r1-build-time` 1.08 and 1.13, `r1-test-loop` 1.15, every unit of phases 2 and 3 | **preceded**, by the gate its risk names (design.md, decision 18) |

## Non-goals

- No product behaviour changes: no physics result, no drawn pixel on any tier, no screen, no setting.
- No red test is fixed, skipped or loosened (D-130). A unit touches one only when it is in its own files.
- No tier is designed here. What a lower tier may drop, and its bound against the top tier, belong to the plan's phase 3 (its change `r3-look-tiers`, not written yet) and to the pilot at gate R3.
- No reference comparison is judged again: the baseline is the look that passed its side-by-side (REAL-03), and "unchanged" keeps that verdict.
- No number is invented. Every budget and tolerance is `TBD` until it is measured at the restart base, and says what measures it.
- No new test framework and no CI service: NUnit, pytest, the existing benches and capture tools.
- No phone and no ARM64 run (on hold), and no second x64 machine (LOG-04's other half stays owed to the release).
- Simbench, the test categories, the editor's subset and the floating-point scan stay in their `r1-*` changes.
- The feed's A/B against the Godot original is not repeated: today's output, which passed it, is what gets pinned.

## Capabilities

### New Capabilities

- `refactor-baseline`: what "the same as before" is held to: every suite and the smoke test frozen by name, the three ways a baseline may move, the three verdicts, the planted-regression proof, and the gates that order nets before units.
- `physics-nets`: the pinned flights' measured reach, the characterization flights and the session's pins, the record's bytes, a world golden per play map, one row per runtime, and step cost by interleaved A/B.
- `look-baselines`: the stated picture measure, the feed card, the scene through the feed per map, light, weather and tier, the render pin, the drawn side's pins, the net build's shots, and the rule that the top tier does not move.
- `performance-budgets`: the named bench states, the flight bench, the load and restart bench, and budgets with a requirement line, a regression line and a sized tolerance.

### Modified Capabilities

None. `test-loop` (the red baseline by name) is still an open change, so this change adds beside it and cites it.

## Impact

- **New:** `tools/nets/` (the comparers, their tests, the committed baselines and budgets), `docs/reviews/refactor-baseline.md` with its pages, the characterization flights and the record's pin in the sim package's tests, two world golden files, the session's pins, the render pin and its lines, the drawn side's pins, the feed card, the scene baseline capture and its case list, the load bench.
- **Changed:** flightbench and worldbench (golden registration, results as data), `tools/replay` (the heavy flight's script moves into the sim package's tests, linked back), the farmland and plant benches and their script (the flight bench), `FeedCapture` (the card), `Build.cs` (one option), `AppFlow.cs` (one line), `StepPurityTests` (the world's folder joins the scan), `tools/simtests/known-red.txt` (frozen again).
- **Decisions to record** (the orchestrator, planned as D-TBD-a to D-TBD-d): the gates as a rule for every refactor unit; how a baseline may move; the bench states and the built-in GPU as a stand-in; whether a local store keeps the baseline pictures.
- **Branches:** each unit is its own branch off the line (`unity/physics/physics-integration-2--w26-close` today) and its own PR into it (D-131, D-152). Baselines are captured at the restart base: the line's commit that holds the model-112 proofs still owed and the w26 changes' audited re-records.
