# Spec Delta

## Purpose

What "the same as before" is held to while the code is refactored and optimized: every suite and the smoke test frozen by name, the ways a baseline may move, the verdicts a check may give, the proof that each net can fail, and the order of nets before the units they guard (TST-01, TST-02, TST-03, TST-06, PLT-07).

## ADDED Requirements

### Requirement: Every suite is frozen by name at the restart base
At the restart base (the line's commit that holds the model-112 proofs still owed and the w26 changes' audited re-records), the whole roster of test names and the failing names among them SHALL be recorded for the sim suite, the input suite, the feed suite, each EditMode assembly and the Python tests, with each suite's counts and each test's time. The smoke test's check lines and shot names SHALL be recorded the same way, with their numbers masked. A proof of "the same as before" SHALL compare names, never counts.

#### Scenario: The baseline reproduces
- **WHEN** each suite and the smoke test run twice at the restart base
- **THEN** both runs of each give the recorded roster and fail exactly the recorded names, and a test whose two results differ is listed as unstable with both results

#### Scenario: A new failure cannot hide
- **WHEN** `python tools/nets/names.py` compares a run in which one recorded failure passes and one other test fails, the count of failures unchanged
- **THEN** it reports both by name and exits 1

#### Scenario: A test that stops running is seen
- **WHEN** a test of the roster is renamed, deleted or filtered out of a run
- **THEN** the comparer reports it as gone by name and exits 1, and a test the roster does not hold is reported as added, which is not a failure

#### Scenario: The smoke test's checks are held by name
- **WHEN** the smoke test's walk is moved or cut into steps by a later unit and run again
- **THEN** its masked check lines and its shot names equal the recorded lists, each compared by name

### Requirement: A baseline moves in three ways only
A committed baseline (a name list, a world golden file, the render pin, a picture's fingerprint, a budget line) SHALL move only by a ratchet (a unit made a budget line better than its tolerance), by an audited re-record (a feature change moved a physics pin or a top-tier picture, each case's cause proved by experiment, TST-02) or by an instrument change (the measure changed, and the baseline is captured again at the same commit). Each moved entry SHALL have one line in the ledger of `docs/reviews/refactor-baseline.md` with its kind and its evidence. A refactor unit SHALL NOT re-record a physics pin or a top-tier picture.

#### Scenario: A move without a ledger line fails
- **WHEN** a branch changes an entry under `tools/nets/baseline/`, `tools/simtests/known-red.txt`, `tools/worldbench/golden/` or the render pin's file, and the ledger holds no line for it
- **THEN** `python tools/nets/ledger.py <base>..<head>` exits 1 and names the entry

#### Scenario: A ratchet goes one way
- **WHEN** a budget line's baseline is changed to a worse value under the kind "ratchet"
- **THEN** the ledger check exits 1

#### Scenario: A refactor unit's re-record is refused
- **WHEN** a unit whose stated risk is "bit-identical" or "the look bit-identical" changes a pinned hash or a top-tier fingerprint
- **THEN** QA's review requests changes, whatever the unit's own proof says

### Requirement: A check answers pass, fail or not comparable
Every comparer of this change SHALL give one of three verdicts. "Not comparable" SHALL be given on battery power, on another GPU, driver, power limit or window size than the baseline's, on a machine with other heavy processes running, on a run whose applied options differ from the baseline's, and on an instrument of another version. It SHALL never count as a pass, and a line whose tolerance is still `TBD` SHALL give it too.

#### Scenario: Battery gives no verdict
- **WHEN** a bench or a capture runs on battery power and its result is compared
- **THEN** the comparer prints "not comparable: battery", exits with a code that is neither success nor failure, and reports no line as met

#### Scenario: A difference of state is named
- **WHEN** a run's adapter, driver, enforced power limit, window size or echoed options differ from the baseline's
- **THEN** the comparer prints which one differs and gives no verdict

#### Scenario: An unsized line gives no verdict
- **WHEN** a budget line or a picture case whose tolerance is `TBD` is compared
- **THEN** the comparer gives "not comparable: not sized", never a pass

### Requirement: Every net is shown to fail
Each check this change adds SHALL be run against its planted regression (the design's decision 19) on a scratch worktree before its baseline counts, and the failing command and output SHALL be kept in the baseline's page. No planted regression SHALL be committed to the line. A planted regression that passes SHALL be recorded as a hole, with the case added for it or the net that covers it instead.

#### Scenario: The planted list fails
- **WHEN** each planted regression of the design's table is applied in turn at the restart base
- **THEN** the check named beside it fails each time, and the baseline's page holds each command with its output

#### Scenario: Nothing planted is left behind
- **WHEN** the line's diff against the restart base is read after the captures
- **THEN** it holds none of the planted regressions

#### Scenario: A hole is written down
- **WHEN** a planted picture change passes every core case
- **THEN** the page lists it, with the case that was added for it or the reason it is left to the render pin

### Requirement: A unit proves itself twice over
A refactor unit SHALL prove "the same" before and after its change in one session on one bench state. QA SHALL run the same checks against the frozen baseline at gates R1, R2 and R3 and in the review of each Complex unit, so that small steps cannot add up unseen.

#### Scenario: Creep is caught at the gate
- **WHEN** `python tools/nets/budget.py` is given three successive runs, each within the unit tolerance of the one before, the last beyond the baseline's tolerance
- **THEN** it passes each against its predecessor and fails the last against the baseline

#### Scenario: A handoff names what it compared against
- **WHEN** a refactor unit's handoff is read
- **THEN** it names its gate and the commit of each baseline its proof compared against, with the commands and their output

### Requirement: Nets come before the units they guard
A refactor unit SHALL merge only after the gate its risk names, with that gate's tasks done and their baselines committed: N1 (names) before any unit; N2 (bits) before the first unit that edits the sim core; N2s (speed) before the first unit that claims a gain or "not worse"; N3 (picture) before the first unit that can move a drawn pixel; N4 (time) before the first unit whose risk is frame time, pacing, loading or memory; N5 (weak) before the tiers are rebuilt.

#### Scenario: A gate holds a unit back
- **WHEN** a unit that edits a shader or a pipeline asset is ready and the scene's baseline (N3) is not committed
- **THEN** it does not merge, and its handoff says which gate it waits on

#### Scenario: The first names are in before anything
- **WHEN** the first unit of the resumed refactor is assigned
- **THEN** every suite's roster and red list and the smoke test's lines are committed at the restart base
