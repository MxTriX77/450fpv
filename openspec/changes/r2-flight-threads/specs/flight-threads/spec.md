# Spec Delta

## Purpose

How the sim's threads are paced, counted and fed with work, so that no thread holds a core it does not need, the thread counts fit the machine, and a flight gives the same bits on any number of workers (PLT-04, INP-04, TST-05).

## ADDED Requirements

### Requirement: Flight pacing is a host policy
The flight scheduler and the wind worker SHALL take how they wait from a policy the host passes in: **Spin**, the default, which waits as the build before this change did, or **Park**, which sleeps towards the next step's host time on a wait the host supplies beside its clock, and spins the rest: the policy's spin, tens of microseconds, and whatever is shorter than the host's wait can sleep (on Windows one clock interrupt, about 0.5 ms). Under Park the wind worker SHALL spin only while a batch runs. Pacing SHALL change when a step runs and never what it computes. The scheduler SHALL report how late each step started behind its host time, and the log's host block SHALL name the policy in force. A host that cannot wait precisely SHALL run Spin and say so.

#### Scenario: Spin is the build before
- **WHEN** `flightbench --golden`, `flightbench --floor` and `worldbench --golden` run under Spin, and the scheduler's virtual-clock tests run
- **THEN** every hash is the same as before the change, no golden is re-recorded, and the tests pass unchanged

#### Scenario: Park changes no result
- **WHEN** the same goldens run under Park, and a flight logged under Park is replayed headless under Spin
- **THEN** every hash is the same, and every step record of the replay matches bit for bit

#### Scenario: Park frees the cores
- **WHEN** a 60 s scripted hover runs on AC power under Spin and again under Park
- **THEN** under Spin the flight thread and the wind worker each use about one core (measured before the change: 99.6 % and 96.9 %), and under Park the two together use less than one core

#### Scenario: The start lag is reported
- **WHEN** a flight ends under either policy
- **THEN** its report gives the p50, the p99 and the max of each step's start behind its host time, in microseconds

#### Scenario: The log names the policy
- **WHEN** `tools/replay --summary` reads a flight flown on the Windows build
- **THEN** the host block says Spin or Park and gives the spin budget

#### Scenario: A parked worker sleeps, and misses no batch
- **WHEN** batches are posted to a parked wind worker, one of them after it found nothing to take and before it sleeps
- **THEN** it sleeps on its event after each batch without spinning first, and it takes the points of the one posted as it fell asleep

#### Scenario: One timer, one waiter
- **WHEN** two threads of one process wait on the Windows wait at the same time
- **THEN** the second is refused at once and spins, and the first's wait runs its length

#### Scenario: No precise wait, no Park
- **WHEN** Park is asked of a host that supplies no precise wait
- **THEN** the flight runs under Spin and the host block says Spin

### Requirement: Park is a default only by measurement
Park SHALL become a platform's default only when measurements on that platform, on AC power, show it no worse than Spin: the stick's latency on a recorded radio stream, and the hitches of a scripted flight. Until then the default SHALL stay Spin.

#### Scenario: The latency is no worse
- **WHEN** `radioprobe --latency --from <recording>` runs twice under Spin and twice under Park on the same machine
- **THEN** Park's arrival-to-first-step p50 and its arrival-to-motor-command p50 and p99 are each within 0.1 ms of the larger Spin figure (before the change: 0.48 ms, 6.45 ms and 8.5 ms)

#### Scenario: The hitches are no worse
- **WHEN** the scripted flight runs twice under each policy
- **THEN** Park's hitch count and its count of steps over 1 ms are no higher than the larger of the two Spin runs

#### Scenario: A failed bar keeps Spin
- **WHEN** either scenario above fails
- **THEN** the default stays Spin and the report names the figure that failed

### Requirement: One place decides the sim's threads
One host policy SHALL give every thread count the sim uses: the batch workers (0 to 3 on the batch runner, 0 or 1 before it), the wake grid's helpers, the plants' helpers and their priorities, and the spin budgets. A flight SHALL read the policy once, as it is built, and keep it for its threads, through its pauses, and for its log. It SHALL carry one hook that is called at the top of the flight thread, of each batch worker and of the wake grid's threads, with the thread's role, where the host sets the thread's priority or core. The sim core SHALL NOT read the machine's processor count anywhere outside the policy's default. The policy SHALL change no result, and the log's host block SHALL carry its counts.

#### Scenario: This laptop keeps its threads
- **WHEN** the Windows host fills the policy on the dev laptop with the batch runner not yet in
- **THEN** it gives 1 wind worker, 3 wake helpers and three plant helpers, one below normal priority and two at normal, as before the change

#### Scenario: A flight keeps the policy it was built under
- **WHEN** another policy is set after a flight is built, and the flight then starts, pauses, resumes and closes its log
- **THEN** its flight threads, its wind worker and its wake grid's threads run under the first policy, the second policy's hook is never called, and the log's host block names the first at the start and at the close

#### Scenario: The same bits under every policy
- **WHEN** the goldens, the floor run and the sim suite run under the policies for 2, 4, 8 and 16 cores
- **THEN** every hash is the same, and the suite fails only the frozen baseline's tests, by name

#### Scenario: The wake grid keeps its deadline
- **WHEN** `dotnet run -c Release --project tools/worldbench -- --wakes` runs under each of those policies
- **THEN** it passes with 0 stalls

#### Scenario: The core does not count cores
- **WHEN** a test scans the sim runtime's sources
- **THEN** the processor count is read only in the policy's default

#### Scenario: The hook is called once per thread
- **WHEN** a flight starts under a policy whose hook records its calls
- **THEN** the hook was called once for the flight thread, once for each batch worker and once for each of the wake grid's threads, each with its role, before that thread's first work

### Requirement: Pure work runs on one deterministic batch runner
The sim core SHALL hold one batch runner for work that is a pure function of the step's frame and the item: items are posted by index, claimed by 0 to 3 workers and by the flight thread itself, and their results stored by index. Any reduction over the results SHALL be done by the flight thread in a fixed order. Every worker count, zero included, and every order of claims SHALL give the same bits. The runner SHALL make no managed allocation in steady state. The wind at the step's points SHALL run on it.

#### Scenario: Any worker count, the same bits
- **WHEN** the goldens, the floor run and the newest local flight logs' replays run with 0, 1 and 3 workers
- **THEN** every hash is the same, and the step records of the three runs are byte-equal

#### Scenario: Any claim order, the same bits
- **WHEN** a seeded test seam scrambles which thread claims which item, over 20 seeds
- **THEN** the step records equal those of the unscrambled run, byte for byte

#### Scenario: The runner costs nothing in steady state
- **WHEN** the allocation probe flies 60 s with 3 workers
- **THEN** it allocates 0 B after the first step

#### Scenario: One worker is no slower than the wind worker was
- **WHEN** the heavy bench runs before and after the change with one worker, interleaved in one run
- **THEN** the step's mean time after is no more than 1.03 times the mean before, and the report states the spread of the repeated pairs
