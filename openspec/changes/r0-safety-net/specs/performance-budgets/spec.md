# Spec Delta

## Purpose

What holds frame time, step cost in the player, loading, restarts and memory while the code is optimized for weaker PCs: named bench states, a bench of the flight view and a bench of loading, and budgets that carry the requirement's limit with its margin and a regression line with a tolerance sized by its false-failure rate (PLT-02, PLT-03, PLT-04, PLT-05, PLT-06, PLT-07, FEED-10, INP-04, TST-03, TST-06). Every tolerance and repeat count is `TBD` until it is measured at the restart base.

## ADDED Requirements

### Requirement: A budget belongs to a named bench state
Every bench report SHALL print its state: the power source, the power plan and mode, the CPU's clock, the adapter's name and driver, the GPU's enforced power limit, the window's size, vsync, and the other heavy processes running. The states SHALL be: T (the .NET tools, headless), S1 (the player on the dev machine's discrete GPU at its full power limit), S1c (S1 with the player held to 4 logical processors), S2 (the player on the built-in GPU, on AC power), S1q (S1 at the quiet power mode's limit, taken only when the machine is already in it) and C (a projection by published single-core scores). A budget SHALL be compared only with a run of its own state, on AC power, on a quiet machine. Each stand-in SHALL be reported with what it stands for and what it does not.

#### Scenario: The state is in the report
- **WHEN** any bench of this change runs
- **THEN** its report holds every item of the state above, and "quiet" only if no other heavy process ran

#### Scenario: Battery is never a state
- **WHEN** a bench runs on battery power, where the built-in GPU takes over
- **THEN** its result is "not comparable" and is never recorded as S2

#### Scenario: The built-in GPU run says what it is
- **WHEN** an S2 run's report is read
- **THEN** it names the built-in adapter and AC power, and its lines are marked as standing for a weak GPU with shared memory and a second vendor's driver, and not for a weak CPU, slow storage or less RAM

#### Scenario: A projection is marked
- **WHEN** a line of state C is printed
- **THEN** it reads "derived", with the two published scores it was scaled by

#### Scenario: The quiet mode is never asked for
- **WHEN** a bench finds the GPU's enforced power limit below its maximum
- **THEN** it records the run as S1q or gives "not comparable" for S1, and asks nothing of the pilot

### Requirement: The flight view is benched per map, weather, tier and state
One bench SHALL fly the flight view on each play map, in Sunny and in the Severe thunderstorm, at each quality tier, on a scripted flight with held legs, each run measured for at least 30 s after a 2 s warm-up (PLT-07). Each run and each leg SHALL report: the frames and seconds; the average, the 1 % low, p99.9 and the worst frame; the fields drawn a second and the fields shown twice; the main and render threads' time and the wait to present; the GPU's time per pass on the scene camera and on the feed; draw calls and triangles; the heaps' sizes, the collections and the bytes allocated a frame; and, from the flight's own log, the step's mean, p50, p99, p99.9 and worst, the share of steps over 1 ms, the hitches by cause, the phases, the flight thread's CPU time and the host block. It SHALL echo every option as applied, keep its flights' logs for the replay check, take its shots for the picture check, and leave the pilot's profile byte for byte as it was.

#### Scenario: The matrix is whole
- **WHEN** the flight bench has run for a state
- **THEN** its results hold a run for each play map in each of the two weathers at each tier, each of at least 30 s

#### Scenario: Two runs agree
- **WHEN** the same run is made twice back to back on a quiet machine
- **THEN** the frame's average agrees within 5 % and each pass above 0.5 ms within 10 % (both assumed, from `r1-measurements`), and the report states the spread it measured

#### Scenario: Its flights replay
- **WHEN** `python tools/nets/replay_logs.py` reads the bench's logs
- **THEN** every flight matches on .NET

#### Scenario: An option that was not applied is seen
- **WHEN** the bench is started with an option that the player no longer reads
- **THEN** the echo differs from the baseline's and the comparer gives "not comparable", naming the option

#### Scenario: The profile is as it was
- **WHEN** the bench has run
- **THEN** the pilot's setup, quality, calibration and settings files and the window's saved state are byte for byte what they were

### Requirement: Loading, restarts and memory are benched
One bench SHALL measure: the process's start to the menu; the menu to flyable on each play map, split into the scene, the flight's build and the first drawn field; 30 restarts in the Severe thunderstorm on the track map, each with its build time, the longest frame at the hand-over and the time to flying; the memory after each restart and its growth per restart; the return to the menu and a second map; the frames over 40 ms in the first flight's first 10 s; and the player's own files, their count and bytes by kind. The second of two runs SHALL be the budget's, and the first printed beside it.

#### Scenario: Thirty restarts
- **WHEN** the load bench runs on the track map in the storm
- **THEN** all 30 restarts reach flying, none throws, each restart's three times are in the results, and the growth of memory per restart is at most `TBD` (sized at the restart base)

#### Scenario: The requirement's lines carry their margin
- **WHEN** the load bench's report is read
- **THEN** it prints each map's time to flyable against PLT-06's 20 s, and the peak video memory and RAM against PLT-05's 4.5 GB and 8 GB, each with its margin and "met" or "not met"

#### Scenario: The player's files are held
- **WHEN** a build packs or compresses its assets differently, or leaves a file out
- **THEN** the count or the bytes of that kind differ from the budget's line, whose direction is "equal", and the line fails until the change is recorded in the ledger

#### Scenario: A slower start is seen
- **WHEN** a wait of 1 s is planted in the flight's build
- **THEN** the time to flying fails its line on every map

#### Scenario: A leak is seen
- **WHEN** an array is kept from each restart
- **THEN** the growth per restart fails its line

### Requirement: A budget holds a requirement line and a regression line
Each budget line under `tools/nets/baseline/budgets/<state>/` SHALL hold the requirement's limit where one exists, the baseline's median, a tolerance, a direction (lower is better, higher is better, or equal) and a label. A comparison SHALL print each requirement's margin, met or not, and SHALL fail a line that is worse than its baseline by more than its tolerance. A line that a unit improves beyond its tolerance SHALL be ratcheted in that unit's PR. A requirement that is not met at the base SHALL be recorded as not met, never hidden.

#### Scenario: The margins are printed
- **WHEN** a flight bench run on S1 is compared
- **THEN** the output holds PLT-02's 1 % low and average, PLT-04's p99, PLT-05's memory and FEED-10's 1.0 ms, each with the measured value, its margin and "met" or "not met"

#### Scenario: A regression fails
- **WHEN** the feed's settings are changed so the scene is read at 2400 samples across in place of 1920, with the launch options as the baseline's
- **THEN** the frame's time and the scene's passes fail their lines on every map

#### Scenario: A gain is kept
- **WHEN** a unit lowers a line by more than its tolerance and ratchets it
- **THEN** the ledger holds the line with its old and new values, and a later run at the old value fails

#### Scenario: The top tier's cost is not traded for a lower tier's
- **WHEN** a change makes a lower tier faster and the top tier slower beyond its tolerance
- **THEN** the top tier's line fails

### Requirement: Tolerances are sized by their false-failure rate
Each regression line's tolerance and repeat count SHALL be set from repeats at the restart base, compared pair by pair, so that at most 1 pairing of two base runs in 20 fails on any line of the set and each planted regression fails its line in at least 19 pairings of 20 (both rates assumed as the bar). The page of the baseline SHALL hold the repeats, their spread, the tolerance chosen and both rates. Until a line is sized it SHALL give no verdict.

#### Scenario: The base against itself
- **WHEN** the base's repeats are compared with one another, pair by pair, by the sized rule
- **THEN** at most 1 pairing in 20 fails on any line

#### Scenario: A planted regression is caught
- **WHEN** runs with a planted regression are paired with the base's repeats
- **THEN** at least 19 pairings in 20 fail the line the regression is for

#### Scenario: The sizing is on the page
- **WHEN** the budgets' page is read
- **THEN** each line has its number of repeats, their spread, its tolerance and the two rates, and each number its label

#### Scenario: An unsized line is not a pass
- **WHEN** a line whose tolerance is `TBD` is compared
- **THEN** the comparer gives "not comparable: not sized"
