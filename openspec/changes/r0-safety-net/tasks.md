# Tasks

Task ids are this change's own; the closing tasks are 9.x. One fresh agent per task (D-029). ◇ marks a conditional task: it runs only if its trigger holds.

- **Who:** owner role · model (**F** Fable 5.2, **O** Opus 5.5, D-129) · tier (D-033) · size (**S** half a day or less, **M** two days or less).
- **Branches (D-131, D-152):** each task branches `unity/<its role's prefix>/r0-safety-net--<task>` from the line (`unity/physics/physics-integration-2--w26-close` today) and opens its PR into it.
- **The restart base** is the line's commit that holds the model-112 proofs still owed and the w26 changes' audited re-records; the orchestrator names it. Every baseline is captured there.
- **Write now, record at the base.** A task's code is written and pushed at once, with nothing run but its own narrow check where the machine allows. A task that pins a hash of a flight (2.2, 2.3, 2.9, 3.6) records it and merges at the restart base: a pin recorded sooner would be recorded again by every w26 change that lands after it.
- **A task's file list is its fence.** If it must edit outside it, it stops and hands back.
- **Reviews:** each Complex task gets a code review and a plan-conformance review by fresh agents (D-034), each Standard task one QA pass, each Quick task the orchestrator's read of its diff. Every handoff pastes its commands and their output.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` · `app/` = `unity/Assets/_Project/Scripts/` · `editor/` = `unity/Assets/_Project/Editor/` · `edittests/` = `unity/Assets/_Project/Tests/EditMode/`.
- **Marks:** ⛓ a shared file, held by one unit at a time (design, decision 21) · **U** needs Unity batch runs, one Unity at a time, Unity Hub running, the output piped (`| Out-Host`); in a fresh worktree `git lfs checkout` and the vendor store's link come first · **GPU** needs a GPU slot: the pilot away, AC power, the power mode printed (PLT-07). When the pilot plays, the task hands back "paused on GPU".
- **Gates** (design, decision 20): N1 needs 1.1 and 1.2 · N2 needs 2.1 to 2.6, 2.9, 5.1 and 5.5 · N2s adds 2.7 and 2.8 · N3 needs 3.1 to 3.6 and 5.2 · N4 needs 4.1, 4.2 and 5.3 · N5 needs 5.4 ◇ or the pilot's no.

**Groups** (at most four agents at once, D-036; no more than two of them in Unity):

| Group | Tasks | Note |
|---|---|---|
| **A** | 1.1 · 2.3 · 2.4 · 3.1 | none needs Unity; 2.4 merges as soon as its goldens have run |
| **B** | 2.1 · 2.5 · 3.2 · 3.3 | 2.1's tool only: its table waits for the base. Two in Unity |
| **C** | 2.6 · 2.7 · 3.4 · 3.5 | 2.7 after 2.4 on worldbench's entry file; 3.4 after 3.1. Two in Unity |
| **D** | 2.8 · 2.9 · 4.1 · 4.2 | 2.8 runs for real once 2.7 is in; 2.9 needs Unity only to record. Two in Unity |
| **E** | 3.6 | takes the first slot a short task frees |
| **at the base** | 1.2 → 2.1's table → 2.2 → 5.1 → 5.5 | 5.5 also waits on `r1-test-loop` 1.06 and 1.12 and `r1-measurements` 1.11 |
| **at a GPU slot** | 5.2 → 5.3 → 5.4 ◇ | one machine, one GPU: in series. The two series both add lines to the ledger; the second to merge rebases |

**The proof sets after this change** (the orchestrator copies them into the `r1-*` and `r2-*` changes, task 9.1):
- **P-names:** each suite's results through `python tools/nets/names.py compare`: no name new, none gone.
- **P-sim** gains: the characterization flights and the sweep inside `flightbench --golden`; the two new files inside `worldbench --golden`; `python tools/nets/reach.py --diff <base>..<head>` (every changed line of the core is executed by the pinned set, before and after); `python tools/nets/replay_logs.py` on the newest local logs and on the last scripted player run's.
- **P-step:** `python tools/nets/step_ab.py --base <base> --head <head>`.
- **P-look:** the render pin's test; the feed card and the scene's core set (the full set for a unit that edits a setting or a shader), captured before and after and compared by `python tools/nets/look.py`, then against the committed fingerprints.
- **P-time** and **P-load** (new): the flight bench and the load bench on the base's and the head's players in turn, through `python tools/nets/budget.py compare`.

## 1. Names (gate N1)

- [x] 1.1 [qa-engineer] Write the names comparer and the ledger check. The comparer reads a `dotnet test` results file, a Unity test results file, a pytest results file or a smoke test's log (its numbers masked) against a roster and a red list, and prints by name what is new, fixed, gone and added. The ledger check reads the baseline files of two commits and fails on a moved entry with no ledger line, and on a ratchet that goes the wrong way. Verify: its tests pass, among them one failure fixed and one other broken with the count unchanged (both named, exit 1) and a test that stops running (named as gone).
  - **Done:** written and merged (PR #367); freezes the suites at the restart base with 1.2.
  - **Who:** O · Quick · S
  - **Files:** `tools/nets/names.py`, `tools/nets/ledger.py`, `tools/nets/tests/test_names.py`, `tools/nets/tests/test_ledger.py`
  - **Commands:** `python -m pytest tools/nets`
  - **Baseline:** none: it is the instrument
  - **Waits:** nothing
- [ ] 1.2 [qa-engineer] Freeze every suite by name at the restart base: the roster, the red names, each suite's counts and each test's time, for the sim suite, the input suite, the feed suite, each of the project's 8 EditMode assemblies, the sim package's own assembly in the editor (by its hash-asserting and determinism fixtures, until `r1-test-loop` 1.12 gives the subset), the Python tests, and the smoke test's check lines and shot names. Each twice. Fix `known-red.txt`'s header, which says 7 and lists 6, and write the document it cites. Verify: both runs of each give the same names, an unstable test is listed with both results, and `names.py compare` exits 0 on each second run. This absorbs what `r1-test-loop` 1.01 still owes.
  - **Who:** O · Standard · M · U · GPU (the smoke test)
  - **Files:** `tools/simtests/known-red.txt`, `tools/nets/baseline/names/` (a roster and a red list a suite; `smoke-lines.txt`, `smoke-shots.txt`), `docs/reviews/refactor-baseline.md` (the index and the ledger), `docs/reviews/refactor-baseline/names.md` (the counts, the slowest 50 tests a suite, each suite's total)
  - **Commands:** `dotnet test tools/simtests -c Release --logger "trx;LogFileName=sim-1.trx"`, and the same for `tools/inputtests` and `tools/feedtests` · `& $env:UNITY -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -assemblyNames <assembly> -testResults Logs/editmode-<assembly>-1.xml -logFile - | Out-Host` for each assembly · `python -m pytest tools --junitxml <file>` · `pwsh tools/build_latest.ps1 -NoSmoke -KeepWorktree -PlanFile <a plan of the restart base> -Out <folder>`, then `<folder>\450fpv.exe -smoketest -windowed -smokeshots <shots> -logFile <log>` · `python tools/nets/names.py freeze` and `compare` on each
  - **Baseline:** every suite's roster and red list; the smoke test's lines and shot names; the times
  - **Waits:** 1.1; the restart base

## 2. Physics, the log and the world (gates N2 and N2s)

- [x] 2.1 [qa-engineer] Measure the pinned set's reach. The tool runs the hash-asserting fixtures under the test SDK's own coverage collector and writes, for each file of `sim/**`, the share of lines executed, and for the refactor plan's hub files each method with its lines that no pinned flight runs, crossed with the fences of the `r2-*` units. With `--diff` it measures a branch's base and its head and fails on a changed line of the core that the pinned set does not execute on either side, naming the file, the method and the line. Check the collector with a one-test run first, on a method whose branches are known; if it does not work as installed, hand back before installing anything. Verify: two runs at the restart base list the same lines; a line changed inside a branch no pinned flight takes fails the diff check; and both run times are printed.
  - **Done:** written and merged (PR #373): core reach 76.4 % (21,882 of 28,625 lines), twice identical. Open: the selection is by fixture, so it over-counts; flightbench and worldbench goldens are not under the collector (dotnet-coverage not installed); r2-log-contract 2.21/2.22 name lists run only outside the pinned set.
  - **Who:** O · Standard · S–M
  - **Files:** `tools/nets/reach.py`, `tools/nets/tests/test_reach.py`, `docs/reviews/refactor-baseline/reach.md`
  - **Commands:** `python tools/nets/reach.py --out <folder>` (it runs `dotnet test tools/simtests -c Release --filter <the hash-asserting fixtures> --collect "Code Coverage;Format=cobertura"`) · `python tools/nets/reach.py --diff <base>..<head>` · `python -m pytest tools/nets`
  - **Baseline:** the reach page, and the list "in a phase 2 unit's fence, executed by no pinned flight", which is 2.2's input
  - **Waits:** nothing for the tool; the restart base for the table
- [ ] 2.2 [physics-engineer] Write the characterization flights and pin them: the heavy case's hash; a leg bent, broken and detached; a blade chipped with the drone flying on; a tip onto soil, dry and in rain; the line run out, and the line cut by a prop; a wire met; the stand; the cargo at 0.8 and at 3.0 kg; a storm start that is refused and settles; the wind turning until the wake grid's rebuild takes over; a second flight on the same world; the lens's water through a storm flight, hashed a field, since it is not in the step record; and whatever 2.1's list adds. Add the seed sweep, a fixture of its own: the pilot's setup on each play map, 16 seeds, 3 s from rest through the liftoff, one combined hash a map. Register all of it in `flightbench --golden`. Each flight is built from the scenario sources the suite already has (the ones `tools/replay`'s recording scripts fly); only the heavy flight's script moves, from `tools/replay` into the sim package's tests, linked back, so the suite, flightbench, replay and later simbench fly one source of it. Verify: every hash is the same on two Release runs and one Debug run, each flight's events hold the event that names its path, `replay --record <log> --heavy` still replays, and the added run time is printed against its budget.
  - **Who:** O (the list read by F against 2.1's table) · Complex · M
  - **Files:** new `simtests/CharacterFlights.cs`, `simtests/CharacterFlightTests.cs`, `simtests/SeedSweepTests.cs`; `simtests/HeavyFlight.cs` (moved from `tools/replay/`, its namespace kept so no caller changes, given a `.meta`); `tools/replay/replay.csproj` and `tools/flightbench/flightbench.csproj` (the links); new `tools/flightbench/CharacterCase.cs`; `tools/flightbench/Program.cs` ⛓ (the golden mode's call and its count)
  - **Commands:** `dotnet run -c Release --project tools/flightbench -- --golden` twice, and once with `-c Debug` · `dotnet test tools/simtests -c Release --filter "FullyQualifiedName~CharacterFlight|FullyQualifiedName~SeedSweep"` · `dotnet run -c Release --project tools/replay -- --record <log> --heavy`, then `-- <log>`
  - **Baseline:** each flight's hash and each map's sweep hash, recorded at the restart base
  - **Waits:** 2.1's table; the restart base
- [x] 2.3 [physics-engineer] Pin the record's bytes: one test sets every field of the state, the stick, the trace, each event kind, the end block and the close block to a distinct bit pattern by reflection, fails on a field it gave no value, pins the hash of the encoded bytes for the log's format and decodes them back. Verify: it passes at the base; two fields no golden moves, swapped in the encoder and the decoder alike, fail the pin while the round trip passes; a field added without a value fails by name.
  - **Done:** written, recorded at format 74 and merged early (PR #374): it pins the record's layout, not a flight, and no w26 change moves the record. Re-record at the base only if the format moves; the Mono half is owed at the base. `LooseBlock` (120 B) is not pinned.
  - **Who:** O · Quick · S
  - **Files:** new `simtests/LogRecordPinTests.cs`
  - **Commands:** `dotnet test tools/simtests -c Release --filter FullyQualifiedName~LogRecordPin`
  - **Baseline:** the bytes' hashes of the step record, each event kind, the end block and the close block, recorded at the restart base
  - **Waits:** nothing to write; the restart base to record
- [x] 2.4 [world-builder] Add the track map's world golden, with the farmland file's kinds of case, and a file of the fiber line's queries on each play map: `ShapeContact`, `Geometry`, `StemsNear`, `MicroDetailNear`, `WiresNear`, `SnagsNear`, 10,000 cases a kind, each asked singly, in a batch and from four threads with the same bits. No existing golden and no query version moves. The physics engineer signs off (team.md). Verify: `worldbench --golden` passes twice in Release and once in Debug, and one answer of `ShapeContact` moved by one unit in the last place fails the line's file.
  - **Done:** written and merged (PR #370). Owed: the physics engineer's sign-off on the line queries' inputs (radius, margins, skin, cache radii, buffers, kind masks) and the `ShapeContact`/`StaticContacts` contract.
  - **Who:** O · Standard · S–M
  - **Files:** new `tools/worldbench/HunterTrack.cs`, `tools/worldbench/LineQueries.cs`, `tools/worldbench/golden/hunter-09.txt`, `tools/worldbench/golden/line-queries.txt`; `tools/worldbench/Program.cs` ⛓ (the registration)
  - **Commands:** `dotnet run -c Release --project tools/worldbench -- --golden` twice · the same with `-c Debug`
  - **Baseline:** the two golden files
  - **Waits:** nothing
- [x] 2.5 [qa-engineer] Write the tool that replays a folder of flight logs on .NET and prints each by index with its model, its world, the runtime that recorded it and the outcome, and never a log's file name or path. Logs of an older model count as refused, not failed; no log of the current model is "no evidence" and not exit 0. Verify: its tests pass with a stubbed replay (a match, a divergence, an older model, an empty folder), and its output on a real folder holds no file name.
  - **Done:** written and merged (PR #381): 12 tests, 10 of 10 mutants killed. On this machine's 213 logs (models 5 to 110) it reports no evidence until a model-113 player log exists. `MatchCut` counts as a pass (decide when the smoke test's logs land); the replay tool's exit 3 lumps every refusal and opens the world before checking the model.
  - **Who:** O · Quick · S
  - **Files:** `tools/nets/replay_logs.py`, `tools/nets/tests/test_replay_logs.py`
  - **Commands:** `python -m pytest tools/nets` · `python tools/nets/replay_logs.py <folder>`
  - **Baseline:** none: it is the instrument
  - **Waits:** nothing
- [x] 2.6 [physics-engineer] Add the sim core's world folder to the step-purity scan, each of today's exceptions as an allowed row with its file, its rule and why it cannot reach a step's result (the wake grid's worker and its helper count, the map's region cache, the loader's collections and integer `Math` calls). A raw count finds at most 16 file-and-rule pairs in the folder's 17 files, comments included (measured). A use that can reach a query's answer is not allowed a row: hand it back as a finding. Verify: the scan passes at the base, and a planted read of the processor count in another file of the folder fails by name.
  - **Done:** written and merged (PR #382): 12 allowed rows; the two findings (`MapWorldStems`, `WakeGridMath`) now call new exact `DetMath.Floor`, `Ceiling` and `Round`, bit for bit; a stale row and a missing folder fail by name. Later: rows narrowed per member.
  - **Who:** O · Quick · S
  - **Files:** `simtests/StepPurityTests.cs`
  - **Commands:** `dotnet test tools/simtests -c Release --filter FullyQualifiedName~StepPurity`
  - **Baseline:** the allowed rows
  - **Waits:** nothing
- [ ] 2.7 [physics-engineer] Make the benches print their results as data: `--json <file>` on flightbench's and worldbench's bench modes, with per case the steps, the mean, p50, p99 and p99.9, each timed phase's mean and p99, the bytes allocated a step, the queries' time and the power state. The printed text stays as it is. Verify: each mode writes a file that holds every case the text names with the same figures, and the heavy case's file holds its 21 phases.
  - **Status:** in progress (second agent): the fence widened to `tools/flightbench/TimedQuery.cs`, the bench rows of `tools/worldbench/TestRange.cs` and `Farmland.cs`, `tools/worldbench/worldbench.csproj` (the shared writer's link) and `--wakes`; the format and its self-check as the first agent proposed.
  - **Who:** O · Standard · S–M
  - **Files:** new `tools/flightbench/BenchJson.cs`; the bench rows of `tools/flightbench/*Case.cs`; `tools/flightbench/Program.cs` ⛓ and `tools/worldbench/Program.cs` ⛓ (the option); `tools/worldbench/WakeBench.cs`
  - **Commands:** `dotnet run -c Release --project tools/flightbench -- --bench --json <file>` · `-- --bench heavy-step --json <file>` · `dotnet run -c Release --project tools/worldbench -- --bench --json <file>`
  - **Baseline:** none: 5.1 captures with it
  - **Waits:** nothing to write; `Program.cs` is held by one of 2.2, 2.4 and 2.7 at a time
- [ ] 2.8 [qa-engineer] Write the budget comparer and the step A/B. The comparer reads a bench's data against a budget file and gives pass, fail or not comparable, prints each requirement's margin, sizes a tolerance from repeats (design, decisions 11 and 18), ratchets a line that got better, and refuses an unsized line. The A/B builds flightbench at two commits in scratch worktrees, runs them in turn for the sized number of rounds and judges each metric by the median of the per-round ratios. Verify: its tests pass on made-up data (creep caught against the baseline though each step passes against its predecessor; battery and another state give no verdict; an unsized line gives none; a ratchet the wrong way fails), and one real base-against-base run prints a ratio for every phase.
  - **Who:** O (the sizing rule is this design's) · Standard · M
  - **Files:** `tools/nets/budget.py`, `tools/nets/step_ab.py`, `tools/nets/tests/test_budget.py`, `tools/nets/tests/test_step_ab.py`
  - **Commands:** `python -m pytest tools/nets` · `python tools/nets/step_ab.py --base <ref> --head <ref> --rounds <R>` · `python tools/nets/budget.py compare --run <file> --budget <file>`, `size --runs <files>`, `ratchet --run <file> --budget <file>`
  - **Baseline:** none: 5.1 and 5.3 capture with it
  - **Waits:** nothing to write (2.7's field names are in its task); 2.7 to run for real
- [ ] 2.9 [game-developer] Pin the pilot's flight as the app's session builds it: each play map in Sunny and in the Severe thunderstorm, and legs off and the cargo's two ends on one map, on fixed seeds and scripted sticks; the hash of the records and the hash of the header's bytes, on .NET and on Mono, each log replayed. Verify: each pin holds in `tools/inputtests` and in EditMode, and the session's setup made to leave out one per-flight draw fails at least one pin.
  - **Who:** O · Standard · S–M · U
  - **Files:** new `edittests/Session/SessionPinTests.cs`
  - **Commands:** `dotnet test tools/inputtests --filter FullyQualifiedName~SessionPin` · `& $env:UNITY -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -assemblyNames Fpv450.Tests.Session -testResults Logs/editmode-session.xml -logFile - | Out-Host`
  - **Baseline:** each flight's two hashes, recorded at the restart base
  - **Waits:** nothing to write; the restart base to record

## 3. The picture (gate N3)

- [x] 3.1 [qa-engineer] Write the picture measure: M1 to M8 of the design's decision 12 in plain Pillow, the fingerprint of a capture's folder, the class of each case from three captures (exact, or noisy with its floor), and the comparison of a capture against committed fingerprints and, where they are at hand, the baseline's pictures; pass, fail or not comparable. Luma as `tools/reference/frame_metrics.py` has it. Verify: its tests pass on made pictures: a copy (equal), one code value everywhere (M2 reads 1.00), a 3 × 3 blur (M5 and M6 under 0.9), a 60 × 60 patch flattened (found by M8 in its tile), a fingerprint alone (M1 to M6 given, M7 and M8 not measured), two adapters (M2 to M6 only).
  - **Done:** written and merged (PR #368).
  - **Who:** O · Standard · M
  - **Files:** `tools/nets/look.py`, `tools/nets/tests/test_look.py`
  - **Commands:** `python -m pytest tools/nets` · `python tools/nets/look.py fingerprint <folder> --out <file>` · `classify <folder> <folder> <folder>` · `compare <folder> --baseline <file> [--pictures <folder>]`
  - **Baseline:** none: it is the instrument
  - **Waits:** nothing
- [x] 3.2 [tech-artist] Pin the render settings line by line: every quality level; the three pipeline assets and their renderers, with each renderer feature and its order; the pipeline's global settings; the volume profile; the feed's settings; the sky model and the light presets; the levers kept as constants in code; and for each play scene its counts, LOD distances, terrain and detail settings, lights and fog. One method writes the `key = value` lines, one EditMode test compares them with the committed file and needs no GPU. The farmland's lines are "not checked" when its local content is not linked. Verify: the test passes at the base with `-nographics`, and the top tier's shadow distance changed fails it with the key and both values. This is the plan's 3.01 test, moved forward.
  - **Done:** written, recorded at f10194da and merged (PR #376): 4,523 lines, 3 of 3 in Unity. Re-record at the restart base. Left out: the review stage's light profiles and materials (3.4's captures).
  - **Who:** O · Standard · S–M · U
  - **Files:** new `editor/Look/RenderPin.cs`, `edittests/RenderPinTests.cs`, `edittests/Fixtures/render-pin.txt`
  - **Commands:** `& $env:UNITY -batchmode -nographics -quit -projectPath unity -executeMethod Fpv450.RenderPin.Record -logFile - | Out-Host` · `& $env:UNITY -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -assemblyNames Fpv450.Tests.EditMode -testFilter RenderPinTests -testResults Logs/editmode-renderpin.xml -logFile - | Out-Host`
  - **Baseline:** `render-pin.txt`
  - **Waits:** nothing
- [ ] 3.3 [tech-artist] Build the feed card: a procedural card (bars, a ramp, line pairs along and across, a zone plate, a seeded texture patch) as `FeedCapture`'s input, and a case list at a fixed seed and fixed fields with one case per stage and state: clean, each event kind, each loss stage, the OSD through the channel and off it, the stick overlay, the wet lens layer, a rolling-shutter track, the low-light end. The card and its case table live in the feed's engine-free core, so one test that needs neither Unity nor a GPU pins the card's own pixels and fails on an event kind or loss stage with no case. Verify: three captures on one bench state are byte-identical case by case, and a capture at each quality tier gives the top tier's hashes.
  - **Who:** O · Standard · M · U · GPU
  - **Files:** new `app/Feed/Core/FeedCard.cs` (the card and the case table); `app/Feed/Editor/FeedCapture.cs` (the card as an input, the table as a run); new `edittests/Feed/FeedCardTests.cs`
  - **Commands:** `dotnet test tools/feedtests --filter FullyQualifiedName~FeedCard` · `& $env:UNITY -batchmode -quit -projectPath unity -executeMethod Fpv450.Feed.FeedCapture.Card -feedOut <folder> -logFile - | Out-Host` three times · `python tools/nets/look.py classify <folder> <folder> <folder>`
  - **Baseline:** none yet: 5.2 captures and commits the hashes
  - **Waits:** nothing to write; a GPU slot to prove
- [ ] 3.4 [tech-artist] Build the scene's baseline capture: a committed case list (a map, a still pose or one field of a seeded scripted flight drawn as the flight's field latch draws it, a time of day, a wind, a rain, a tier, the feed's seed and field) that meets the rule of cover of the design's decision 13 and names each top-tier case's reference letter; one run that captures a named set (`core` or `full`) at a named tier into a folder, with a file that says what drew it; and one option that applies a named known-wrong of the design's decision 19. It uses the rigs the map stills, the prop fields, the rain fields and the wet stills already have. Pin every clock the capture can: the feed's seed and field, the scene's time, the flight's seed. Verify: the case list's own test passes; three captures of the core set are classed, with the reason beside each case that is not exact; every known-wrong fails at least one core case or is handed back as a hole.
  - **Who:** F · Complex · M · U · GPU
  - **Files:** new `editor/Look/LookBaseline.cs`, `editor/Look/LookBaseline.json`, `editor/Look/LookMutations.cs`, `edittests/LookBaselineTests.cs`; a member made visible, and nothing else, in `editor/Stills/{MapStills,PropFields,RainFields,PieceFields}.cs` and `editor/Look/WetStills.cs`
  - **Commands:** `& $env:UNITY -batchmode -quit -projectPath unity -executeMethod Fpv450.LookBaseline.Run -set core -tier High -out <folder> [-mutate <name>] -logFile - | Out-Host` three times, then once for each known-wrong · `python tools/nets/look.py classify …` and `compare …`
  - **Baseline:** none yet: 5.2 captures and commits the fingerprints
  - **Waits:** 3.1; a GPU slot
- [ ] 3.5 [game-developer] Give the player build one option that turns on strict shader variant matching for that build alone and puts the project's setting back; the build's log prints it; the build pointer of the pilot's build never passes it. Verify: a build with the option prints the line, the project's setting afterwards is what it was, and the smoke test on that build passes or fails only on lines that name a missing variant, which go to 5.2's list. This is the plan's 3.04 check, moved forward as an option.
  - **Who:** O · Quick · S · U
  - **Files:** `editor/Build.cs` ⛓
  - **Commands:** `& $env:UNITY -batchmode -quit -projectPath unity -executeMethod Fpv450.Build.Windows -review -il2cpp -strictvariants -logFile - | Out-Host` · the built player with `-smoketest -windowed -logFile <log>`
  - **Baseline:** none yet: 5.2 freezes the base's misses by name
  - **Waits:** nothing
- [ ] 3.6 [tech-artist] Pin the drawn side's own physics on a pinned flight: the state of the cut pieces, the dust and the bits, and the wash grids' values, hashed at fixed ticks, as far as `TheSameFlightDrawsTheSamePieces` and `EachWashGridsLineIsTheSame` already show them to be functions of the flight alone; ticked from the flight's poses on one thread, without the GPU. The pin holds on Mono; the player's side of it stays with the shots. Verify: two runs give the same hashes; one piece's eddy drawn from another tick fails the pin; and "the flight's log is the same with the plants drawn" still passes.
  - **Who:** O · Standard · S–M · U
  - **Files:** new `edittests/App/PlantPinTests.cs`
  - **Commands:** `& $env:UNITY -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -assemblyNames Fpv450.Tests.App -testFilter PlantPinTests -testResults Logs/editmode-plantpin.xml -logFile - | Out-Host`
  - **Baseline:** the hashes, recorded at the restart base
  - **Waits:** nothing to write; the restart base to record

## 4. Time and loading (gate N4)

- [ ] 4.1 [tech-artist] Widen the benches into the flight bench: the flight view on each play map, in Sunny and in the Severe thunderstorm, at each quality tier, flown by the scripted pilots the plant bench and the smoke test already use, with held legs, each run at least 30 s after a 2 s warm-up. Per run and per leg the fields of the design's decision 17: the frame's figures, the fields a second and the fields shown twice, the threads' time and the wait to present, the GPU's time per pass on the scene camera and on the feed, the counts, the heaps and collections, and the step's figures read from the flight's own log. It echoes every option as applied, keeps its flights' logs in its own folder, takes a shot at rest and at each held leg, and leaves the pilot's profile as it was. The script adds the state: power, clocks, the adapter, the memory the OS sees, and an option to hold the player to 4 logical processors. Verify: two back-to-back runs agree within 5 % for the frame and 10 % for each pass above 0.5 ms, with the spread stated; its logs replay (2.5); and it holds the lens passes' cost that `w21-rain-on-camera` 1.2 owes. This absorbs `r1-measurements` 1.16.
  - **Who:** O · Standard · M · U · GPU
  - **Files:** `app/App/FarmlandBench.cs`, `app/App/AppFlow.PlantBench.cs`, `app/App/Plants/PlantPilot.cs` (the routes), `tools/bench_farmland.ps1`, `edittests/App/FarmlandBenchTests.cs`
  - **Commands:** `pwsh tools/bench_farmland.ps1 -Exe <player> -Runs flight -Out <folder>` twice · `python tools/nets/replay_logs.py <folder>\flights`
  - **Baseline:** none yet: 5.3 captures
  - **Waits:** nothing to write; a GPU slot to prove
- [ ] 4.2 [game-developer] Write the load bench: the process's start to the menu; the menu to flyable on each play map, split into the scene, the flight's build and the first drawn field; 30 restarts in the Severe thunderstorm on the track map, each with its build time, the longest frame at the hand-over and the time to flying; the memory after each and its growth per restart; the return to the menu and a second map; the frames over 40 ms in the first flight's first 10 s. Its script adds the player's own files, their count and bytes by kind, runs the bench twice, prints the state and the memory the OS sees, takes the second run as the budget's, and leaves the pilot's profile as it was. Verify: all 30 restarts reach flying with none thrown, its logs replay (2.5), and its steps run in an EditMode test without a player.
  - **Who:** O · Standard · M · U · GPU
  - **Files:** new `app/App/AppFlow.LoadBench.cs`, `tools/bench_load.ps1`, `edittests/App/LoadBenchTests.cs`; `app/App/AppFlow.cs` ⛓ (the lines that start it and let it run with another window in front, as the other scripted runs have)
  - **Commands:** `pwsh tools/bench_load.ps1 -Exe <player> -Out <folder>` · `python tools/nets/replay_logs.py <folder>\flights` · the app's EditMode assembly
  - **Baseline:** none yet: 5.3 captures
  - **Waits:** nothing to write; a GPU slot to prove

## 5. Captures at the restart base

- [ ] 5.1 [qa-engineer] Capture the physics baselines and prove each net can fail. Run the pinned set in Release and in Debug; make one long run of the step A/B of the base against itself and one against the planted 5 %, and size each tolerance and the round count by resampling their rounds (at most 1 trial in 20 failing falsely on any metric; the planted 5 % failing in at least 19 trials of 20); write the tools' budget. Then apply each planted regression of the design's decision 19 for the names, the pinned flights, the reach rule, the record's pin, the session's pins, the world goldens, the runtime rows, the step A/B and the allocation line, each on a scratch worktree, never committed. Verify: every one fails its check, and the page holds each command and its output, the repeats, the spread, the tolerance and both rates.
  - **Who:** O · Standard · S–M
  - **Files:** `tools/nets/baseline/budgets/T/step.json`, `docs/reviews/refactor-baseline/physics.md`, the ledger of `docs/reviews/refactor-baseline.md`
  - **Commands:** the proof sets P-sim and P-step of this file's head, on AC power on a quiet machine
  - **Baseline:** the tools' step budget; the Debug row; the first reach table as committed by 2.1
  - **Waits:** 2.1 to 2.9; the restart base
- [ ] 5.2 [qa-engineer] Capture the picture's baselines on state S1. Three captures of the feed card and of the scene's full set at the top tier, and one of Medium and Low as they stand; class every case and set the noisy ones' tolerance from the three captures (the bar, one false failure in 20 captures of the full set, is checked on every later capture at an unchanged base); commit the fingerprints and the tolerances. Build the net build of the restart base, run the smoke test on it, freeze its missing variants by name and its shots' fingerprints. Then apply each known-wrong of the design's decision 19 for the render pin, the drawn side's pins, the feed card, the scene and the net build. Verify: every one fails or is written down as a hole with what covers it, and no picture is committed.
  - **Who:** O · Standard · M · U · GPU
  - **Files:** `tools/nets/baseline/look/S1/` (the card's hashes, the scene's fingerprints a tier, the shots' fingerprints, the tolerances), `tools/nets/baseline/names/strict-variants.txt`, `docs/reviews/refactor-baseline/look.md`, the ledger
  - **Commands:** the proof set P-look of this file's head · `& $env:UNITY -batchmode -quit -projectPath unity -executeMethod Fpv450.LookBaseline.Run -set full -tier <tier> -out <folder> -logFile - | Out-Host` · `python tools/nets/look.py fingerprint …`, `classify …`
  - **Baseline:** the feed card's hashes; the scene's fingerprints for the top tier, and for Medium and Low for the record; the net build's shots and misses
  - **Waits:** 3.1 to 3.6; the restart base; a GPU slot
- [ ] 5.3 [qa-engineer] Capture the budgets on S1 and S1c. Run the flight bench's matrix and the load bench as many times as the sizing needs (`TBD`: start from 5), size every line's tolerance, write the budgets, print each requirement's margin (PLT-02, PLT-04, PLT-05, PLT-06, FEED-10), met or not. Replay every run's logs. Then apply the planted regressions for the frame and the load budgets. Record an S1q run only if the machine is already in the quiet mode. Verify: the base's repeats, paired with one another, fail on any line in at most 1 pairing of 20; each planted regression fails its line in at least 19 pairings of 20; and the page holds the repeats, the spread, the tolerance, both rates and each number's label.
  - **Who:** O · Standard · M · U · GPU
  - **Files:** `tools/nets/baseline/budgets/S1/{flight,load}.json`, `tools/nets/baseline/budgets/S1c/flight.json`, `docs/reviews/refactor-baseline/budgets.md`, the ledger
  - **Commands:** the proof sets P-time and P-load of this file's head · `python tools/nets/budget.py size --runs <files>` · `python tools/nets/replay_logs.py <each run's logs>`
  - **Baseline:** the flight and load budgets for S1 and S1c
  - **Waits:** 2.5, 2.8, 4.1, 4.2; the restart base; a GPU slot
- [ ] 5.4 ◇ [qa-engineer] Capture the budgets and the net build's shots on S2, the built-in GPU on AC power. Runs only with the pilot's yes to one Windows per-app graphics setting for a copy of the player; first check whether a player argument selects the adapter with no setting at all. Put the setting back afterwards. Every line carries the state's name and what it stands for (design, decision 16). Verify: each report names the built-in adapter and AC power, and the page says which tier holds 50 fields a second there. This is the plan's 3.05, moved forward.
  - **Who:** O · Quick · S · GPU
  - **Files:** `tools/nets/baseline/budgets/S2/{flight,load}.json`, `tools/nets/baseline/look/S2/`, a section of `docs/reviews/refactor-baseline/budgets.md`, the ledger
  - **Commands:** as 5.3, on the copy bound to the built-in adapter
  - **Baseline:** the flight and load budgets and the shots' fingerprints for S2
  - **Waits:** 5.3; the pilot's yes
- [ ] 5.5 [qa-engineer] Put the Mono and IL2CPP rows on record: the pinned set in the editor's subset and in simbench's golden mode, every hash equal to .NET's; then one changed operation in `DetMath`, on a scratch worktree, failing each of the four rows. Verify: the page holds the four rows with their commands, their hashes and the planted failure.
  - **Who:** O · Quick · S · U
  - **Files:** `docs/reviews/refactor-baseline/runtimes.md`, the ledger
  - **Commands:** `tools/test.ps1 editmode` · simbench's golden mode with `-batchmode -nographics` · the two golden commands in Release and in Debug
  - **Baseline:** the four rows
  - **Waits:** 5.1; `r1-test-loop` 1.06 and 1.12; `r1-measurements` 1.11

## 9. Close

- [ ] 9.1 [orchestrator] The records. The decisions on the trunk: the gates as a rule for every refactor unit; how a baseline may move; the bench states and what the built-in GPU stands for; the local picture store, yes or no. `CLAUDE.md`'s commands and `docs/team.md` (the QA engineer owns `tools/nets/`). Re-point the units this change absorbs or moves forward (`r1-test-loop` 1.01, `r1-measurements` 1.16, the plan's 3.01 test, 3.04's strict matching, 3.05) and copy the proof sets above into the `r1-*` and `r2-*` changes' task files. Log the per-app graphics question for the pilot when 5.4 is next, and correct two stale lines found on the way: `docs/environment.md` (it says the IL2CPP module is not installed) and LOG-04's "the Mono player ... the runtime the game ships with" (D-116 made it IL2CPP).
- [ ] 9.2 [qa-engineer] Review against spec scenarios: `refactor-baseline`, `physics-nets`, `look-baselines` and `performance-budgets`, each scenario passed, failed or not testable with its evidence, by a fresh agent that did none of the tasks. Verify: the review file's verdict is green, every baseline's page holds its planted failures, the ledger check passes on the line, and `python -m pytest tools`, `python tools/hygiene/precommit.py --tree HEAD` and `openspec validate --all --strict` pass.
