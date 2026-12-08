# Design: r0-safety-net

## Context

See proposal.md for why. Two sources:

- **The refactor's plan and its four audits** (physics, architecture, graphics, platform). They are the orchestrator's local planning files (`.claude/refactor/`, not in the repository), so they are cited by section name and not copied: the plan's "Proof sets", "Hub files" and risk 4 ("bit-identical proofs reach only what the goldens fly") and risk 5 ("byte for byte stills may not be byte-stable"); the physics audit's §1.2 "Where a step's time goes" and §1.6 "Determinism today"; the architecture audit's §1.5 "Tests and tooling as a cost"; the graphics audit's §1.2 "Where the frame time goes" and its units M1, M2, T1 to T3.
- **This change's own inventory,** read on the line at `7f45c107` (the build branch plus the w26 designs). Nothing was built or run for it: the orchestrator held the machine for the suites. Counts are of the sources.

Short paths: `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` · `app/` = `unity/Assets/_Project/Scripts/` · `editor/` = `unity/Assets/_Project/Editor/` · `edittests/` = `unity/Assets/_Project/Tests/EditMode/`.

### What exists, and whether it can fail

| Net | Covers | How it runs | Can it fail? (TST-06) |
|---|---|---|---|
| **The sim suite** (`simtests/`, run by `tools/simtests`) | every subsystem: scenarios, statistical targets, and structural scans (step purity, static state, layering, the allocation probe) | `dotnet test tools/simtests -c Release`, about 15 min, serial; a second time on Mono inside EditMode, where the run does not finish | Mostly yes: 96 of its 152 files name a known-wrong, and the scans carry planted cases. No category. 6 red by name in `known-red.txt`, whose header still says 7 and cites a baseline document that was never committed |
| **Golden flights** | 6 pinned flights (powered, rain, contact, tether, range, tumble), hashed over every encoded step record and event; 70 kept audits of older models; pins elsewhere in the suite (the storm's powered flight, six stem-wash flights, the wet contact, the map's wind, the chain) | `flightbench --golden`; `GoldenFlightTests` on .NET and on Mono | Yes, by one bit. **Reach unmeasured.** No pinned flight is on the track map; none of the six detaches a leg; the heavy case is flown and not pinned |
| **The header's pin** | the golden setups and one full pilot setup per map | `LogHeaderPinTests` | Yes: a planted one-byte change failed it (`r1-measurements` 1.02) |
| **World goldens** | 6 files: the floor, the test range, the wakes, the farmland's terrain, objects and stems, its wind rows, its shelter | `worldbench --golden` | Yes, by one bit. No file for the track map. `ShapeContact`, the line's most frequent query, is in none |
| **Benches** | flightbench's 14 cases, the heavy case, the flight's build; worldbench's batch and wakes; PLT-04's lines printed | on AC, the power state printed | Their times carry no verdict (the build's bench says so itself: "nothing here is a pass or a fail"). The heavy case fails on an allocation or when its two runs' hashes differ, and pins nothing. Text only |
| **feedtests** | the feed's core: the schedule (10 digests of the Godot original, 11 of its own), the OSD's ROM and grid cell by cell against Godot's, the link, the uniforms, the lens map, the rolling shutter | `dotnet test tools/feedtests`, and EditMode | Yes for what it covers. **The shader's pixels are not covered** |
| **inputtests** | the radio (calibration, timing, the latency on a synthetic stream with each part explained, rates, the restart switch, the stores), the session (arming, failsafe, pause, restart, the start built off the frame, the summary, one pinned flight on .NET and Mono), the OSD's model | `dotnet test tools/inputtests`, and EditMode | Mostly yes. No red list by name (the plan's notes counted 6 red at the old base). The pinned flight's pin is stale (owed since model 112) |
| **EditMode** (8 assemblies) | assets and materials, LOD parity, impostors, the importer, the scenes, the look setup, the wet look, the app's keys and quality preset, the player's files, "the log is the same with the plants or the lens drawn", the feed's rig | Unity batch mode | Mixed: 4 files name a known-wrong. No red list by name. The whole run does not finish while it holds the sim suite |
| **PlayMode** | nothing: no assembly | | |
| **The smoke test** | the player end to end: about 75 checks (menu, Play, setup, Calibrate, keyboard flights, pause, restart, summary, a crash, a flight over the hills with the drawn terrain against the sim's, a replay inside the player), about 40 named shots | `450fpv.exe -smoketest -windowed`; exit 1 on a failed check or any error line | Yes per check. Its lines are not frozen by name and its shots are not compared. Its key presses may still need the window's focus (the architecture audit's guess; `r2-app-seams` 2.34 confirms it first) |
| **Review sheets** (AST-12) | each asset at 1.5, 10, 50 and 200 m, the turntable, the collision overlay | `Fpv450.Review.Capture`, local, read by eye against the object sheet | By eye only |
| **The look proofs** ("P-look") | the feed's stills, the lens stills, the wet stills, the map stills, "before and after, byte for byte" | editor captures, local | **No tool, no stated measure, no committed baseline, no tier, editor only** |
| **The feed against Godot** | stills stage by stage on one identical input frame; the schedule's digests | by hand at `p4-feed`, the Godot build kept until G4; the digests automated | Digests yes. Pixels by hand, once |
| **Hygiene** | the OPSEC scan, the commit format, the scan's 2 s budget | the hooks; `precommit.py --tree HEAD` | Yes: its tests plant what it must catch |
| **Python tests** | the Blender generators, the asset tools, the map tools, the reference tools, the wind tools, the shader report | `python -m pytest tools` | Mostly yes. No red list by name |

### Facts

| Fact | Value | Label |
|---|---|---|
| The line as read | physics model 112, log format 73, step record 3,536 bytes, world query version 9 | measured (the code) |
| The sim suite | 152 files, 865 tests and 225 cases, 35 of the tests Explicit probes | measured (counted) |
| EditMode | 74 files, 352 tests and 133 cases, in 8 assemblies | measured (counted) |
| The Python tests | 68 files, 832 test functions | measured (counted) |
| The feed's stills on one fixed input frame, two builds | byte-identical (fields 500 to 502, seed 1) | measured (`w6-farmland-look`, design 7.5) |
| Two renders of one map still | 4.8 code values apart on average; the same still shifted one pixel, 13.0 | measured (`MapStills.cs`) |
| Two shots through the feed over moving grass | 3.4 to 4.6 levels apart on average | measured (`w6-farmland-look`, design 7.4) |
| What known changes move through the feed | SSAO off: luma 0.19 on average and 0.45 at worst. LDR grading: 3.07. The grass ended at 80 m: within 0.56. The scene read at 1280 samples across: 83 % of the fine horizontal structure; at 960: 73 %. SSAO at half size: 0.03 | measured (`w6-farmland-look`, design 3 and 7) |
| The one quiet benchmark | the farmland's noclip path, top preset: 111.5 fps and 76.5 fps at the 1 % low through the feed. On the same report's shared-machine runs: 1.06 GB of video memory, the first frame 1.4 s after the press | measured (`docs/reports/2026-11-12-farmland-frame-rate.md`) |
| A step's time between a loaded and a quiet machine | absolute microseconds moved threefold; the phases' shares held within about 2 points | measured (`r2-step-speed`, design 5; the shares from the physics audit's measurement conditions) |
| "Not worse" for a step-time A/B | at most 1.03 times the old mean | assumed (`r2-step-speed`, design 5) |
| The GPU at the quiet power mode | 20 W of 65 W in force; the feed's frame 15.9 ms against 9.0 ms at full power | measured (the same report) |
| One sim test on .NET and in the editor | 71 s and 264 s, about 3.7 times slower on Mono | measured, the ratio derived (`r1-test-loop`, design) |
| The requirement lines | PLT-02: 1 % low at or above 60 fps, 100 on average through the feed. PLT-04: p99 at most 300 µs, queries under 60 µs, no allocation. PLT-05: 4.5 GB of video memory, 8 GB of RAM. PLT-06: 20 s to flyable on the world. FEED-10: 1.0 ms | the requirements |
| Every budget and tolerance of this change | `TBD` | to be measured at the restart base (5.1 to 5.4) |

## Goals / Non-Goals

**Goals:** every claim of "the same as before" is a command with a committed baseline behind it; each net is shown to fail on a planted regression; the top tier's picture and every physics bit are held exactly, and time, memory and loading are held within a sized tolerance; each net is in place before the units it guards.

**Non-Goals:** see the proposal. In addition: this change adds no physics, so it states no model, equation or randomness of its own; the flights it pins are flown by the core as it is, at 1 kHz, on fixed seeds that each case names.

## Decisions

**1. One restart base, and three ways a baseline moves.** The restart base is the line's commit that holds the model-112 proofs still owed (the goldens' audited re-record, the session's pin) and the w26 changes' own audited re-records; the orchestrator names it. Every baseline here is captured at it, and carries the commit, the bench state and the instrument's version. After that a baseline moves only by:
- **a ratchet:** a unit makes a budget line better than its tolerance, and its PR freezes the better value, with before and after;
- **an audited re-record:** a feature change (a new model, a new look) moves a physics pin or a top-tier picture, case by case, each cause proved by experiment (TST-02);
- **an instrument change:** the measure itself changed, and the baseline is captured again at the same commit, so the difference is the instrument's alone.

Never because a refactor unit moved it a little. `docs/reviews/refactor-baseline.md` holds the ledger, one line per moved entry with its kind and evidence, and `tools/nets/ledger.py` fails a branch whose baseline files moved without one. A names baseline is a suite's whole roster, not only its red tests, so a test that stops running when sources move (`r1-test-loop` 1.15, `r2-app-seams` 2.35) is seen as gone.

**2. Two levels of proof.** A unit proves itself **before and after, in one session, on one bench state**, which cancels the machine's state and allows tight tolerances. At gates R1, R2 and R3, and in QA's review of each Complex unit, the same checks run **against the frozen baseline**. The second level exists because the plan has 87 units: each can pass "not worse within noise" while the sum walks away, and no before-and-after proof can see that.

**3. Three verdicts.** Every comparer answers **pass**, **fail** or **not comparable**. Not comparable covers battery power, another GPU or driver than the baseline's, another power limit, a busy machine, another window size, an option the run did not apply, and an instrument of another version. It is never a pass: the unit hands back "paused".

**4. Pin first, then change.** A pin recorded after an edit blesses the edit (as `r1-measurements`, decision 2, has it for the header). So the reach is measured at the base, and a unit that would change a line no pinned flight executes stops; the flight that executes it is recorded on the base in its own small PR, and the unit goes on from there.

**5. Reach is measured by line and published by method.** The pinned set is every fixture that asserts a hash. Its reach over `sim/**` is collected with the test SDK's own coverage collector. Its package (17.14.1) is already restored on this machine as the test SDK's dependency (**measured**); that it collects on this SDK is **assumed**, so the unit checks with a one-test run first, and no new tool is installed without the orchestrator's word. The page gives, per file, the share of lines reached, and for the hub files of the refactor's plan each method with its lines that no pinned flight runs, crossed with the fences of the `r2-*` units. The check a unit runs is on its own diff: **every line of the core it changes is executed by the pinned set, at its base and at its head.** At the base, so the old behaviour was held; at the head, so the new code is the code that was proven. Lines that hold no code (comments, attributes, declarations) are not counted. The tool measures both sides itself, because line numbers move with every merge and a committed table of lines would be stale by the next one. Its run time is `TBD` (two runs of the pinned set under the collector; measured by 2.1).

**6. The characterization flights.** Seeded, scripted, short, flown by the core as it is, each pinned as the goldens are (every encoded step record and event) and registered in `flightbench --golden`, so simbench inherits them. The list below is **assumed** until 2.1's table confirms each hole, and it grows by decision 4:

| Flight | What it reaches | From |
|---|---|---|
| the heavy case | the track map, the storm, a line of 50 to 60 nodes by the houses, the stems under the props | `r1-measurements` 1.09's script; its hash pinned |
| a leg bent, broken and detached | the legs' damage, the loose pieces, the logged value that is undefined for a detached leg | the suite's scenario sources, as `replay --record --legs` flies them |
| a blade chipped on a wall, the drone flying on | the strikes, the damaged rotor | the same, as `--graze` |
| a tip onto soil, dry and in rain | the props in soil, the wet rows | the same, as `--tip` |
| the line run out, and the line cut by a prop | the coil's end, the break, the cuts' pass | the same, as `--line --coil-left`; the cut scenarios' turn and reverse |
| a wire met on the test range | the wire's strike | the range scenarios |
| the stand, and both ends of the cargo | legs off; 0.8 and 3.0 kg | new, short |
| a storm start that is refused and settles | the rest solve's other branch | the start-rest scenarios |
| the wind turning in flight | the wake grid's rebuild taking over at its fixed step | the storm's own turn |
| a second flight on the same world | the world's runtime objects reset, the caches of the first flight | new, short |
| the lens's water through a storm flight | the drops' places and sizes a field: computed by the sim, read by the feed, and not in the step record, so no golden holds it | the lens bench's flights; a hash a field |
| **the seed sweep** | the per-flight draws: the legs' stiffness, the balance, the lens's coat, the wind's bearing, the blades' pitch | the pilot's setup on each play map, 16 seeds, 3 s from rest through the liftoff, one combined hash a map (both numbers **assumed**, sized by the run time) |

Once a setup option reaches the core (the season and the elevation of `w26-air-and-battery`), every value of it is flown by at least one pinned flight. The flights together add at most `TBD` s to the suite on .NET (an **assumed** target of 60 s, measured by 2.2). The sweep is a fixture of its own in the Scenario category of `r1-test-loop` 1.06, so the editor's subset leaves it out (Mono runs the core about 3.7 times slower, the facts table); flightbench and simbench fly it.

**7. The pilot's flight as the app builds it.** The architecture audit's §1.2 records a miss: the player's setup lacked a draw that only the replay's setup made. So the session's own pinned flight (one today: the test range, Windy) becomes a set: each play map in Sunny and in the Severe thunderstorm, plus legs off and both cargo ends on one map; the records' hash and the header's bytes, on .NET (`tools/inputtests`) and on Mono (EditMode). This is what holds `r2-law-switches` 2.25 (one builder for the pilot's flight) and every retired switch.

**8. The record's bytes.** A filler sets every field of the state, the stick, the trace, each event kind, the end block and the close block to a distinct bit pattern by reflection, and fails if a field has no value. The encoded bytes' hash is pinned and the decode must give the fields back. The goldens already hash the encoded bytes, but only for fields a golden moves; a block that stays zero in all six can be swapped unseen. A format step re-records the pin once, the difference being the new fields only.

**9. World goldens.** The track map gets the farmland file's kinds, 10,000 cases each. A second file holds the line's queries on each play map: `ShapeContact`, `Geometry`, `StemsNear`, `MicroDetailNear`, `WiresNear`, `SnagsNear`, asked one at a time, in batches and from four threads, with the same bits. These are new files, so no query version moves.

**10. One row per runtime.**

| Runtime | How the pinned set runs | Available |
|---|---|---|
| .NET, Release | `flightbench --golden`, `worldbench --golden`, the suite | now |
| .NET, Debug | the same two commands with `-c Debug` (its time `TBD`) | now |
| Mono, the editor | `tools/test.ps1 editmode` | after `r1-test-loop` 1.06 and 1.12 |
| IL2CPP, the player's compiler | simbench's golden mode; and every scripted player run's logs replayed on .NET | simbench after `r1-measurements` 1.11; the logs now |

`tools/nets/replay_logs.py` replays a folder of logs and prints each by index with its model, world, recording runtime and outcome, never a file name (the pilot's logs are private). Logs of an older model count as refused, not failed. **No log of the current model is no evidence, and it says so:** a model step leaves the pilot's folder without one, which is why each scripted player run (the smoke test, the benches) feeds its own.

**11. Step cost.**
- The benches print their results as data (`--json`): per case the steps, the mean, p50, p99 and p99.9, each phase's mean and p99 where the case times them, the bytes allocated a step, the queries' time, and the power state.
- `tools/nets/step_ab.py` builds flightbench at two commits side by side in scratch worktrees and runs them in turn for R rounds. Each metric's figure is the median of the per-round ratios.
- **The tolerance is sized, not chosen** (TST-03). One long run of the base against itself gives the rounds; resampled into trials of R rounds, the tolerance is the smallest value the median ratio exceeds in at most 1 trial of 20, counted over every metric together, since a tool that judges twenty lines at 1 in 20 each would fail most of the time. R is raised until one long run of the base against a planted slowdown of 5 % of the heavy case's step fails in at least 19 trials of 20 (the two rates and the 5 % are **assumed** as the bar; `r2-step-speed`'s own "not worse" is 1.03, assumed there too). If no R that fits a unit's proof (**assumed** 15 min) reaches 1.03, the tolerance that does is stated and that change's line is the orchestrator's to revisit.
- PLT-04's own lines are printed with their margin. They are missed today; that is recorded, not hidden.
- Simbench's heavy bench is held the same way once `r1-measurements` 1.11 gives it: two builds run in turn. That proof belongs to the units that change the player's compiler settings (the plan's 2.15 to 2.17); this change adds no task for it.

**12. The picture measure.** On two 8-bit pictures of one size, with luma Y = 0.299 R + 0.587 G + 0.114 B as the reference tools measure it:

| | Measure | Needs the baseline's picture |
|---|---|---|
| M1 | **exact:** the SHA-256 of the decoded pixels | no |
| M2 | **luma:** the difference of the mean Y, in code values | no |
| M3 | **tile luma:** the largest difference of mean Y over a 16 × 9 grid of tiles | no |
| M4 | **tile chroma:** the largest difference of mean R − Y or B − Y over the same tiles | no |
| M5, M6 | **fine structure, along and across the lines:** the mean absolute step of Y between neighbours over the picture's middle half, as a ratio to the baseline's (`w6-farmland-look`'s measure, with the vertical one added) | no |
| M7 | **mean difference:** the mean absolute difference of the pixels | yes |
| M8 | **tile difference:** the largest M7 over a 32 × 18 grid, so a small thing gone missing shows | yes |

A case's committed **fingerprint** is its size, its hash, its mean Y, its two structure figures and the tiles' means (432 numbers). So M1 to M6 run anywhere against committed numbers, and M7 and M8 run where the baseline's picture is at hand (decision 22). Across two GPUs only M2 to M6 apply: the feed's grain is a hash, and a last-bit difference between two vendors' arithmetic may redraw it whole. `tools/nets/look.py` is plain Pillow, as the reference tools are.

**13. Two pins without the GPU, and three capture classes.**
- **The render pin** (no GPU): the quality levels, the three pipeline assets and their renderers (features and their order), the global settings, the volume profile, the feed's settings, the sky model and the light presets, the levers that live as constants in code, and per play scene its counts, LOD distances, terrain and detail settings, lights and fog, as readable `key = value` lines in one committed file. A diff of the file says which setting moved.
- **L1, the feed card** (editor, GPU): the feed alone on a procedural card (bars, a ramp, line pairs along and across, a zone plate, a seeded texture patch). The card and its case table live in the feed's engine-free core, so the card's own pixels are pinned by a test that needs neither Unity nor a GPU. One case per stage and state: clean, each event kind, each loss stage, the OSD through the channel and off it, the stick overlay, the wet lens layer, a rolling-shutter track, the low-light end. A new event kind without a case fails a test.
- **L2, the scene through the feed** (editor, GPU): a committed case list. Each case is a map, a pose (a still pose, or one field of a seeded scripted flight drawn as the flight's field latch draws it), a time of day, a wind, a rain and a tier, at a pinned feed seed and field. The rule of cover: every play map under every light preset and every rain level; a belt at 200 m (VIS-04), an opening, a night; and each physics-driven layer at least once: the props (VIS-07), the legs, the line, the lens drops (FEED-13), the wet look (VIS-03), the rain in the air, the dust and pieces, a loss state; and one run of 25 consecutive fields a map, for what a still cannot show. **The capture pins every clock** (the feed's seed and field, the scene's time, the flight's seed). A case is **exact** if three captures at the base are byte-identical, else **noisy**, its floor being the three captures' largest spread.
- **L3, the built player** (GPU): the smoke test's shots and the flight bench's shots, taken on the net build (decision 15). They prove the picture the pilot's compiler, stripping and pipeline states produce, which no editor capture can.
- **The drawn side's own physics** (no GPU): the cut pieces, the dust and the bits, and the wash grids that move the plants, are computed from the flight and never logged, and no editor capture runs the plant field. Their state on a pinned flight is hashed at fixed ticks and pinned, as far as the existing tests already show it to be a function of the flight alone. The lens's water is the sim's and is pinned with the characterization flights (decision 6).

Two set sizes: **core** (about a dozen L2 cases and the whole card) for a unit's before and after; **full** at the gates and for any unit that edits a setting or a shader. Each top-tier case names the reference letter whose recreated view it stands nearest (REAL-02), where one exists, so a failure is read on that letter's local sheet (REAL-03), not by taste.

**14. The top tier does not move; a lower tier moves only by named drops.**
- **High:** an exact case stays exact on the same bench state; a noisy case stays within `TBD` times its floor. Three captures give the class and a first floor, not a rate: the factor is set from them and then checked against every later capture at an unchanged base (each unit's "before" is one), the bar being one false failure in 20 captures of the full set (**assumed**). A tolerance that fails falsely is widened as an instrument change, with its evidence. A drift below a noisy case's floor is the render pin's to catch, which is why the pin comes first.
- **A lower tier:** its own baseline once the pilot has accepted it (R3), a stated bound against High for each named drop (the plan's `r3-look-tiers`, not written yet, sets them), and the things that never scale: the feed card exact on every tier, the drawn terrain equal to the touched one near the drone, every physics-driven layer present.
- Until then Medium and Low are captured as they stand, for the record: the plan deletes and rebuilds them.

**15. The net build.** `Fpv450.Build.Windows` takes one more option that turns on strict shader variant matching for that build alone and puts the setting back. With it a missing variant draws the error shader and logs an error, which the smoke test's count of error lines should catch (**assumed**: the unit checks that the engine's message reaches that count). The pilot's build never passes it. The misses of the base's own build, if any, are frozen by name like a red list.

**16. Bench states.** A budget belongs to a state; a run in another state is not comparable.

| State | What | Sound as a stand-in for | Not sound for |
|---|---|---|---|
| **T** | the .NET tools, headless, AC, a quiet machine | shares and A/B ratios of the step | absolute microseconds |
| **S1** | the player on the RTX 4050 at its full power limit, AC, a quiet machine, a 1920 × 1080 window, vsync off | the dev machine itself: PLT-02, PLT-05, PLT-06 | |
| **S1c** | S1 with the player held to 4 logical processors (a per-process setting, nothing on the machine changes) | a four-thread CPU: whether the flight thread, the wind worker, the plants' helpers and the renderer still fit together | a slower core: each core is still this laptop's |
| **S2** ◇ | the player bound to the built-in Radeon 680M, on AC | a weak GPU: which tier holds 50 fields a second, memory shared with the system, a second vendor's driver and shader compiler | a weak CPU, slow storage, 8 GB of RAM, an older GPU's feature set, a thin laptop's heat |
| **S1q** | S1 at the quiet power mode's 20 W, only when the machine is already in it | a slower GPU with the same memory and features | anything asked of the pilot: the mode is never requested |
| **C** | a weak CPU, by projection: a measured time times the ratio of two published single-core scores | a first reading of whether the step fits 1 ms on the floor | evidence: every such line says "derived" |

- **On battery the built-in GPU takes over, and that is never S2:** the CPU is throttled with it, and battery numbers are never evidence (PLT-07).
- **S2 needs the pilot's yes** to one Windows per-app graphics setting for a copy of the player (the plan's question 4, not yet asked). The unit first checks whether a player argument selects the adapter with no setting at all. Either way the run prints the adapter's name.
- **The floor PC is assumed** until the pilot names one: PLT-03's class (a GTX 1660 Super or RX 6600 with a six-core CPU) for the middle, and a built-in GPU of the 680M's class for the bottom.

**17. The two benches.**
- **The flight bench** (the plan's 1.16, widened): the flight view on each play map, in Sunny and in the Severe thunderstorm, per tier and state, flown by the scripted pilots the plant bench and the smoke test already use, with held legs. Per run and per leg: frames and seconds; the average, the 1 % low, p99.9 and the worst frame; fields drawn a second and fields shown twice; the main and render threads' time and the wait to present; GPU time per pass on the scene camera and on the feed; draw calls and triangles; Unity's and the managed heap's size, the collections, the bytes allocated a frame where the build gives that counter (**assumed**; the unit checks); and, read from the flight's own log, the step's mean, p50, p99, p99.9 and worst, the share over 1 ms, the hitches by cause, the 21 phases, the flight thread's CPU time and the host block. The script adds what only the OS sees: the power state, the clocks, the adapter, the working set, the private bytes, the dedicated and shared video memory.
- **The load bench:** the process's start to the menu; the menu to flyable on each map, split into the scene, the flight's build and the first drawn field; 30 restarts in the storm on the track map (the pilot's own check of `w24-flight-fixes`), each with its build time, the longest frame at the hand-over and the time to flying; the memory after each, and its growth per restart; back to the menu and a second map; the frames over 40 ms in the first flight's first 10 s; and the player's own files, their count and bytes by kind, which a change to how assets are packed or compressed moves before anything else does. The second of two runs is the budget's (a warm file cache); the first is printed beside it.
- **Both echo every launch option as the player applied it** (the tier's name, vsync, the window, the feed's width, the plants, the map, the rain), and the comparer refuses a run whose echo differs from the baseline's. So a launch option that a later unit stops reading (`r2-app-seams` 2.38) cannot turn a bench into a faster one unseen. A default that changes is not an echo's matter: the render pin, the pictures and the budget fail on it.
- **Both leave the pilot's profile as it was,** byte for byte, as the existing bench does for its window settings.

**18. Budgets.** Each line of `tools/nets/baseline/budgets/<state>/` holds:
- **the requirement's limit** where one exists, printed with its margin (TST-06), met or not;
- **the regression line:** the base's median and a tolerance. The tolerance is sized from repeats at the base as in decision 11, pair by pair: at most 1 pairing of two base runs in 20 fails on any line of the set, and the planted regression of decision 19 fails in at least 19 pairings of 20. Each tolerance and each repeat count is `TBD` until 5.3;
- **its direction** (lower is better, higher is better, or equal) and its label.

A unit shows its own effect by interleaved runs of two players, base and head (decision 2). A line a unit improves past its tolerance is ratcheted in that unit's PR.

**19. Every net is shown to fail.** Each planted regression is made on a scratch worktree, never committed, and its failing output is pasted into the baseline's page. The picture's known-wrongs are options of the capture tool, so they outlive the code they guard.

| Net | Planted regression | Must fail |
|---|---|---|
| the names | one red test fixed and one other broken, the count unchanged | the comparer names both |
| the pinned flights | one operand order swapped in a sum of the line's loads | the heavy case and a golden |
| the reach rule | a line changed inside a branch that no pinned flight takes | the diff check, naming the file, the method and the line |
| the record's pin | two fields' offsets swapped; a new field with no filler value | the pin; the filler |
| the world goldens | one contact answer moved by one unit in the last place | the line-queries file |
| the session's pins | one per-flight draw left out of the app's setup | a session pin |
| the runtime rows | one polynomial step of `DetMath` evaluated in another order | every row |
| the step A/B | redundant work in the wind's phase, added until the bench reads 5 % of the heavy case's step | the wind's phase and the step |
| the allocation line | one object allocated a step | the heavy case's 0 B |
| the render pin | the top tier's shadow distance changed | the pin, naming the key |
| the drawn side's pins | one piece's eddy drawn from another tick; a drop's adhesion changed by one part in a thousand | the pieces' pin; the lens's pin |
| the feed card | the grain's amplitude times 1.1; the OSD shifted one cell; the chroma trap replaced by a low-pass | the card's hashes |
| the scene, top tier | SSAO off; the shadows ended at 50 m; soft shadows off; the grass ended at 80 m; the scene read at 1280 across; LDR grading; the texture mip limit at 1; the LOD bias halved; the wet look off in rain; the lens drops off in the storm; the props hidden | at least one core case each. One that passes is a recorded hole: the case list grows, or the miss is written down as below the instrument's floor and left to the render pin |
| the net build | one variant the storm draws stripped | an error line in the smoke test's log |
| the frame budget | the feed's settings changed so the scene is read at 2400 samples across (the setting, not the launch option, so the echo is the baseline's) | the frame time and the scene's passes |
| the load budget | a 1 s wait in the flight's build; an array kept from each restart | the time to flying; the growth per restart |

**20. The order: six gates.** A unit merges only after the gate its risk names, with that gate's baseline captured.

| Gate | Before | Needs |
|---|---|---|
| **N1 names** | any unit of the resumed refactor | 1.1, 1.2 |
| **N2 bits** | the first unit that edits `sim/**` (the `r2-*` sim, log and step changes, and phase 3's portable-determinism units) | 2.1 to 2.6, 2.9, 5.1; and 5.5, which needs `r1-test-loop` 1.06 and 1.12 and `r1-measurements` 1.11 |
| **N2s speed** | the first unit that claims a gain or "not worse" (`r2-flight-threads` 2.01 on) | N2, 2.7, 2.8, and 5.1's base-against-base run |
| **N3 picture** | the first unit that can move a drawn pixel: `r1-build-time` 1.08 and 1.13, `r2-render-seams`, `r2-app-seams` 2.36 and 2.37, phase 3's tier units | 3.1 to 3.6, 5.2 |
| **N4 time** | the first unit whose risk is frame time, pacing, loading or memory: `r1-build-time` 1.13, `r2-flight-threads` 2.01 and 2.18, `r2-map-catalog`, `r2-app-seams` 2.43, `r2-render-seams` 2.46 and 2.47, the plan's 3.15 | 4.1, 4.2, 5.3 |
| **N5 weak** | the plan's 3.01 to 3.07, the tiers rebuilt | 5.4 ◇, or the pilot's no on record |

**What can follow:** 5.4 (it waits on the pilot); the Debug row's time; the reach table's refresh at each gate; a second x64 machine (LOG-04, owed to the release). `r1-test-loop` 1.06 and 1.12, `r1-measurements` 1.11 and 1.14 and `r1-build-time` 1.03 change no product behaviour and run beside this change.

**21. Where these units sit on the plan's shared files.**
- `tools/flightbench/Program.cs` is held by one of 2.2 and 2.7 at a time, `tools/worldbench/Program.cs` by one of 2.4 and 2.7: each adds a line or an option, and the second to merge rebases.
- `editor/Build.cs`: 3.5 first, then the plan's order (1.11 → 1.14 → …).
- `app/App/AppFlow.cs`: 4.2's one line first, then the plan's order (2.34 → 2.35 → …). 2.35 carries the load bench out with the other scripted runs.
- `simtests/`: only new files (2.2, 2.3) and one edit of `StepPurityTests.cs` (2.6). If they merge before `r1-test-loop` 1.06, it gives them their categories; if after, each new fixture carries its own (the flights and the pins Golden, the sweep Scenario). They merge before 1.15, which moves the scenario sources, or move with it.
- `app/App/FarmlandBench.cs`, `AppFlow.PlantBench.cs`, `tools/bench_farmland.ps1`: 4.1 holds them, in place of 1.16.

**22. Where a baseline lives.** Committed: names, hashes, fingerprints and budgets, as text. **No picture is committed:** the hygiene scan refuses media outside the asset roots, the farmland's content may not be pushed (D-089), and captures are local by rule. Whether one set of baseline pictures a state is kept in a local store beside the vendor store (about 0.5 GB a state, **assumed**) is the orchestrator's decision against the disk rule (planned as D-TBD-d). Without it, a failed exact case is read by capturing again at the base.

## What a refactor or an optimization could break unseen

| Area | It could, with every existing check green | The net |
|---|---|---|
| **Physics** | reorder a sum, skip a re-ask that did matter, or keep a stale answer, on a path no golden flies: the long line by buildings, the stems, a lost leg, a cut, the storm's lulls, a restart | reach (2.1), the flights (2.2), the session's pins (2.9) |
| | give other bits on Mono or IL2CPP only: a cast out of range, a fused multiply-add, checks switched off in the player | the runtime rows (5.5), the player's logs (2.5) |
| | depend on which worker took what, or on the core count | the world's folder in the purity scan (2.6); the worker counts are the `r2-*` units' own proof; S1c (5.3) |
| | stay bit-identical and run slower: an inlining lost, an indirection gained, a tail grown | the step A/B (2.8), the phases in the bench (4.1) |
| **Log and replay** | swap or drop a field no golden sets; reorder a block | the record's pin (2.3), the header's pin |
| **World query** | break a tie between two equal contacts another way, on the track map or in the line's queries | the world goldens (2.4) |
| **Map and assets** | change an import setting, a LOD distance, a terrain or detail setting, a scene's content | the render pin's scene lines (3.2) |
| **Loading** | lengthen the way to flyable or a restart, add a hitch at the hand-over, hold two wake grids longer, leak a little each restart | the load bench (4.2, 5.3) |
| **Graphics and the feed** | flip a pipeline setting, a renderer feature's order, a quality level | the render pin (3.2) |
| | move the feed's pixels: a uniform, a keyword, a pass, a target's format | the feed card (3.3) |
| | move the scene: shadows, AO, grading, LODs, impostors, grass, the wet look, the drops, the time of day | the scene cases per tier (3.4, 5.2) |
| | strip a variant the player needs, which then falls back silently and only in the player | the net build and its shots (3.5, 5.2) |
| | change what the drawn side computes from the flight (the pieces, the dust, the plants' wash, the lens's water): none of it is in the log, and "the log is the same with it drawn" does not hold it | the drawn side's pins (3.6), the lens's pin (2.2) |
| | repeat or drop fields, or lengthen the wait to the display | the fields a second and the wait in the flight bench (4.1) |
| **The app** | lose a smoke check or a shot when the walk is cut up; stop reading a launch option | the smoke's names (1.2); the benches' echo (4.1, 4.2) |
| | lengthen the stick's way to the motors, or the picture's way to the display | the first is held today by the latency test on a recorded stream (INP-04); the second by the wait to present in the flight bench (4.1) |
| | drop or rename a saved choice, a calibration or a rate | held today by the stores' "today's file loads unchanged" tests; nothing is added |
| **Weaker PCs** | cost frame time, memory or load time only where the dev machine has room to spare | S1c and S2 ◇ (5.3, 5.4) |

## The coverage table

| Area | Exists | Gap | New test | Baseline | Tolerance |
|---|---|---|---|---|---|
| Suites by name | the sim suite's red list | four more suites, the smoke's lines and shots, the times, the evidence file | the comparer and the ledger (1.1); the freeze (1.2) | `tools/simtests/known-red.txt`, `tools/nets/baseline/names/` | by name |
| Physics results | 6 goldens, pins elsewhere in the suite | reach unmeasured, so nothing says whether a changed line is held; no pinned flight on the track map or of the heavy case; the damage, cut, run-out, stand, storm-start and restart paths unconfirmed; one seed each | the reach table (2.1); the flights and the sweep (2.2) | hashes in the test files, recorded at the restart base | exact |
| The pilot's flight as built | one pinned session flight | one map, one weather; pin stale | the session's pins (2.9) | hashes, on .NET and Mono | exact |
| Runtimes | .NET Release | Debug, Mono, IL2CPP have no standing row | the rows (5.5); the logs by index (2.5) | the same hashes on each | exact |
| Concurrency | the wind worker, the wake rows, four threads on the farmland | the world's folder outside the purity scan | the scan widened (2.6) | the allowed rows | exact |
| Step cost | benches as text; phases in the log | no A/B tool, no tolerance | results as data (2.7); the A/B and the budget (2.8) | `budgets/T/step.json` (5.1) | a ratio, `TBD` |
| Allocation | 0 B per subsystem; the heavy case | the player's frames | the flight bench's counters (4.1) | `budgets/S1/flight.json` (5.3) | 0 B a step exact; a frame's `TBD` |
| Log and replay | the header's pin; round trips; old formats read | the record's bytes beyond what a golden sets | the record's pin (2.3) | a hash in the test | exact |
| World query | 6 golden files | the track map; the line's queries | two files (2.4) | `tools/worldbench/golden/` | exact |
| Map and assets | the validator, the probes' golden, the world hash, the player's files, LOD parity | import, LOD, terrain and scene settings | the render pin's scene lines (3.2) | `render-pin.txt` | exact, by line |
| Loading | one line in the noclip bench; the build's bench as numbers; the session's tests | no budget for load, restart, memory or the hand-over | the load bench (4.2) | `budgets/<state>/load.json` (5.3, 5.4 ◇) | `TBD`; PLT-05 and PLT-06 with margin |
| Render settings | the preset's pick | no pin of any setting | the render pin (3.2) | `render-pin.txt` | exact, by line |
| The feed | digests and the OSD against Godot | the shader's pixels | the feed card (3.3) | hashes a state (5.2) | exact on one state; M2 to M6 across states, `TBD` |
| The scene | captures by hand | no measure, baseline, tier or player | the measure (3.1); the cases (3.4); the net build (3.5) | fingerprints a case, tier and state (5.2) | exact, or `TBD` times the floor; lower tiers by decision 14 |
| The drawn side's physics | the pieces are the same for the same flight; the bend against its CPU reference; the lens's behaviour tests | no pin: a change of what they compute shows only in a player's shots | the drawn side's pins (3.6); the lens's water (2.2) | hashes in the test files, on Mono; the lens's on every runtime | exact |
| The app | the app's, session's and radio's tests; the smoke test | the smoke's lines and shots by name; an option silently unread | the names (1.2); the echo (4.1, 4.2) | names; the echo in each budget | by name; equal |
| Frame time | one quiet noclip run | the flight view, three maps, weather, tiers, states, passes | the flight bench (4.1) | `budgets/<state>/flight.json` (5.3, 5.4 ◇) | `TBD`; PLT-02 and FEED-10 with margin |
| Hitches, threads, memory | the log's blocks; the bench's memory | no budget; four processors untried | the bench's fields; S1c | the same files | `TBD` |

## Risks / Trade-offs

- [The restart base keeps moving while w26 lands] → Tools are written now; every capture waits for the base. A feature change that moves a pin afterwards re-records under its own audit (decision 1).
- [Scene captures are not byte-stable] → The capture pins every clock; what still moves is classed noisy with its floor stated; the render pin holds what the floor hides.
- [A noisy tolerance cries wolf or lets a change through] → It is sized from repeats at the base with a stated false-failure rate, and the planted list must fail (decisions 11, 19).
- [The characterization flights lengthen the suite, most of all on Mono] → A time budget; the sweep outside the editor's subset.
- [A pin is recorded on a broken base] → The base's red list is frozen first (N1), and a pinned flight is flown twice and on two configurations before its hash is written.
- [The reach collector does not work on this SDK] → The unit checks with one test first and hands back before installing anything.
- [The GPU and Unity are single and shared with the pilot] → Every tool here that needs neither is written to run without them; the GPU units queue and hand back "paused on GPU".
- [A fresh worktree's first import is long, and the farmland needs the local store linked] → Captures run where a warm Library exists; `git lfs checkout` and the store's link come first.
- [The built-in GPU reads as "a weak PC" where it is not one] → The table of decision 16 says what it stands for, and every S2 line carries the state's name.
- [Strict matching shows misses the base already has] → They are frozen by name; only a new one fails.
- [Two changes claim one unit] → The proposal's table says which units move here; the orchestrator re-points them (9.1).

## Open Questions

- **The pilot's, at R3, and only about what they see:** what a weaker PC's picture may drop and in what order (logged for R2; far sharpness, then shadows, smoothness last is the working default); whether the lowest tier may soften the feed's own picture or must keep it and drop scene detail; whether a field shown twice now and then is acceptable on the weakest tier. Until then only the top tier is held.
- **The pilot's yes or no** to the per-app graphics setting S2 needs (the plan's question 4).
- **The orchestrator's:** the restart base's commit; the local picture store (decision 22); whether the third play map joins every bench matrix or the core set only.
