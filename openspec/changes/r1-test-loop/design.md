# Design: r1-test-loop

## Context

See proposal.md for why. The evidence is the architecture audit: §1.5 "Tests and tooling as a cost", problem P5 "The test loop is slow, serial and run twice", and its proposals A0.1 and A0.3 (the baseline) and T1 to T5 (the loop). The audits and the plan of works are the orchestrator's local planning files (`.claude/refactor/`, not in the repository), so they are cited by section name and not copied.

What the audit found:

| Fact | Value | Label |
|---|---|---|
| The sim suite | 811 `[Test]` and 220 `[TestCase]` in 145 files, run serially in about 15 min in Release | measured |
| Categories or parallel runs, in either suite | none | measured |
| One sim test on .NET and in EditMode | 71 s and 264 s, so about 3.7 times slower in the editor | measured; the ratio derived |
| Red at the base | 17 tests: 7 in the sim suite, 5 in EditMode, 5 leg tests | measured (from the handover; 1.01 freezes the exact names) |
| Golden hashes held as C# constants | 384 | measured |
| Test files that read the live drone, and the frozen copy | 66 and 41, about 107 together | measured |
| Per-file source links the tools carry | about 55 | measured |

One constraint shapes the runner: the fixtures share static worlds, and each flight core resets its world's runtime objects, so fixtures cannot run in parallel inside one process as they are.

## Goals / Non-Goals

**Goals:** a proof a unit can run in minutes while it works; "the same as before" checked by name; one EditMode run that completes.

**Non-Goals:** see the proposal. In addition, no test is made parallel inside one process.

## Decisions

**1. The baseline is a list of names, frozen once.** Unit 1.01 runs each suite twice at the base commit (D-131) and records the failing tests by name, each suite's counts and each test's time. Every later proof compares the list, not a count, so a new failure cannot hide behind a fixed one. *Alternative:* fix the red tests first, rejected because that is feature work in the busiest files, which the refactor does not take on (D-130).

**2. Five categories, one per fixture:** Golden, Determinism, Statistical, Scenario, Unit. `fast` is what a unit runs while it works, `golden` is the bit-identity proof, `full` is everything. `fast` must finish in under 2 min (**assumed** reachable; the audit expects 3 to 4 times less wall time for the sharded suite, also **assumed**). 1.01's per-test times decide what `fast` holds.

**3. `full` runs in shards across processes.** Separate processes are safe with the shared static worlds; threads are not. Timing-sensitive tests share one serial shard. The shards' union must give 1.01's counts and red list.

**4. The editor's subset is chosen by category, not by splitting the assembly.** `tools/test.ps1 editmode` runs the project's own EditMode assemblies and the Golden and Determinism categories of the sim suite, which is what LOG-04 and TST-05 need on Mono. The `DetMath` fixture is in Determinism, since the existing scenario names it. *Alternative:* split the sim tests' assembly, rejected because more files move while other units hold the test sources.

**5. One scenario library.** The scenario, pilot and fixture sources move to `Tests/Scenarios/` in the sim package with their `.meta` files and their own assembly; `tools/simscenarios.csproj` compiles the same sources; flightbench, replay, feedbench, worldbench, inputtests and simtests reference it. It waits for `r1-measurements`' 1.09 and 1.11, which add a bench case and a player that fly those sources.

**6. Goldens as data.** The hashes go to `tools/flightbench/golden/*.txt`, as worldbench already keeps its own, and the audit notes to `docs/reviews/golden-audits.md`. No hash changes. TST-02's audit of any re-record stands.

**7. One accessor for test data.** The tests ask one place for the live drone, each frozen drone and the tether by name, so a change to the drone re-points one line.

**8. The order on the shared test sources.** The golden flights' file and the scenario sources are held by one unit at a time: 1.06 → 1.15 → `r2-law-switches`' units → 2.24 → that change's flight builder → 2.27. `StaticInitTests.cs` belongs to `r1-measurements`' 1.07, so 1.06 leaves it alone.

## Risks / Trade-offs

- [A real regression hides among the 17 known reds] → The ledger is by name, and every proof compares names.
- [A red test is unstable, so two runs disagree] → 1.01 runs twice; a test that differs is listed as unstable with both results, and is never counted as "the same".
- [Shards hide an order dependence] → The serial shard for timing-sensitive tests, and the union's counts must equal 1.01's.
- [The editor's subset leaves out a determinism test] → QA reads the categories against TST-05's list before 1.12 lands; a fixture with no category fails a test.
- [The existing requirement says the EditMode run passes, and 5 EditMode tests are red at the base] → Not this change's to fix (D-130). QA's review reports that scenario against the baseline's names.
- [Moving sources breaks Unity's references] → Each file moves together with its `.meta`; Unity compiles, and the counts equal 1.01's.

## Open Questions

- What exactly `fast` holds is decided from 1.01's per-test times. It does not change the tasks.
