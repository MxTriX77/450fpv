# Design: r2-flight-threads

## Context

See proposal.md for why. The evidence, by audit and section name (the audits and the plan of works are the orchestrator's local planning files in `.claude/refactor/`, not in the repository, so they are cited and not copied):

- **Physics audit:** §1.5 "The threading model", problems 3 and 5, proposals P5 (precise waiting in place of spinning), P6 (one deterministic batch runner; its first part, P6a, is here) and P7 (one place that decides the sim's threads).
- **Mobile audit:** §1.3 "Threads and waiting", §1.4 rows W3 (the 1 ms timer period), W5 (thread priorities) and W6 (the wait strategy), proposal MOB-2 (flight pacing as a host policy).
- **Graphics audit:** problem P7 "Cross-audit note" (the plants' helper threads).

| Fact | Value | Label |
|---|---|---|
| The flight thread's wait | it sleeps only while more than 2 ms remain, else it yields; at 1 kHz less than 1 ms ever remains, so it never sleeps | measured (the code) |
| The wind worker's wait | it spins between batches and sleeps only after 3 ms idle; a flight posts every 1 ms | measured (the code) |
| The two threads in the running game | 99.6 % and 96.9 % of a core each | measured (a 4 s sample) |
| The whole game | about 3.6 cores over 135 threads | measured (the same sample) |
| The wake grid's helpers | min(3, processors ÷ 4), below normal priority | measured (the code) |
| The plants' helpers | three: one below normal, two at normal priority | measured (the code) |
| Places where the core reads the machine's core count | 2: the wake grid's helper count and the map's region cache | measured (the code) |
| Pure work in the single-thread step that could be shared | about 40 %: the wind at points 25 %, the world queries that can be batched about 15 % | derived (physics audit §1.5) |
| The step with today's wind worker, against one thread | × 0.87 expected, × 0.78 to 0.91 measured | derived and measured |
| The step with the runner | × 0.80 with one worker, × 0.70 with three, × 0.60 at best | derived (the same shares) |
| Stick arrival to the first step that reads it | p50 0.48 ms | measured (a recorded TX12 stream) |
| Stick arrival to the motor command | p50 6.45 ms, p99 8.5 ms | measured (the same stream) |
| The wake grid's rebuild on the bench's grid | 49 ms on the worker, 0 stalls | measured (`worldbench --wakes`) |
| The hardware the physics must hold on | the iPhone 11 works fine, the iPhone 14 and 15 and up are great, Android by the same classes of speed, laptops weaker than this one; the full physics on each | pilot (D-130) |
| The floor phone's cores | 2 fast and 4 slow | published (the iPhone 11's chip) |
| Physics model | 109, unchanged | measured (the code) |

## Goals / Non-Goals

**Goals:** no sim thread holds a core it does not need; the thread counts fit the machine, set in one place; pure work can be spread over workers with the same bits on any count.

**Non-Goals:** see the proposal. In addition, this change adds no physics. The model and its equations, the 1 kHz step, the randomness and what is logged per step are as they are. Pacing and thread counts are host state: they are logged in the host block and never feed the flight's state.

## Decisions

**1. One unit for pacing, with Spin as the default.** Two proposals met in the same two files: replace the spin (physics audit P5), and Spin, Park and Batch as a host policy (mobile audit MOB-2). They are one unit, 2.01. Spin is today's bits and today's timing. Park sleeps until shortly before the step's host time with a precise wait the host supplies beside its clock, then spins only the last tens of microseconds; the wind worker spins while a batch runs and waits on its event between batches, with the spin budget a policy value. Batch is left to the port. *Why Spin stays the default:* Park changes when a step starts, and that is measured before it is trusted (decision 3).

**2. Why pacing cannot change a result.** A step's inputs are the state and the stick in force at its host time (the scheduler's own contract). When the step runs changes nothing it computes. A flight logged under Park therefore replays bit for bit under Spin, and the goldens are the proof under both. What Park can change is timing: a step may start later by the wait's error. The scheduler's step timer already runs on the host clock; 2.01 adds the start lag (the step's start minus its host time) to what it reports, under both policies.

**3. Park becomes the Windows default only by measurement** (2.18; QA's call, planned as D-137). The bars, each against two runs under Spin on the same machine and AC power:
- the latency test on a recorded radio stream: arrival to first step p50, and arrival to motor command p50 and p99, each within 0.1 ms of the larger Spin figure (**assumed** tolerance: a tenth of a step; the report states the Spin-to-Spin spread);
- a scripted flight's hitch count and steps over 1 ms: no higher than the larger Spin run;
- the two threads' CPU on a 60 s scripted hover: less than one core together, against about two under Spin (**derived**: a hover's step is a fraction of its millisecond).
If any bar fails, Spin stays and the report names the figure. The pilot's device floor makes Park more than a saving: on a phone with two fast cores the two spinning threads take both (physics audit, "Phones, in numbers").

**4. Where the host cannot wait precisely, it says so.** The Windows wait is a high-resolution waitable timer (**published**: Windows 10 version 1803 and later). If a host cannot supply a precise wait, a request for Park runs as Spin, and the host block names the policy in force. The session's 1 ms timer period stays as it is for Spin; its second copy in the latency test follows whatever 2.01 does to the first.

*As built (2.01), the Windows wait is one clock interrupt, not microseconds.* **Published:** a high-resolution timer is as accurate as the system clock's maximum rate allows, and a relative one expires up to about 1 ms late and never early (Microsoft's driver documentation, "High-Resolution Timers"); the Go team gives the same timer about 0.5 ms. **Measured** on the dev laptop (Windows 11, a Ryzen 7 7735HS on AC, 3000 waits a row, other agents on 16 to 36 % of the machine): the finest timer resolution reads 500 µs; a wait asked for 50 to 200 µs took 522 to 543 µs at the median, 547 to 619 µs at the 90th percentile, 856 to 1242 µs at the 99th and 1.2 to 1.9 ms at the 99.9th, counted from the call whatever the clock's phase and with the 1 ms period held or not; a periodic 1 ms timer fired every 1.5 ms. So the wait's interface says how short it can wait (`IHostWait.LeastUs`, 560 µs on Windows) and returns early rather than late; the flight thread sleeps one interrupt a step while that fits before the policy's spin (**assumed** 50 µs, tunable), and spins what is left, up to about 0.45 ms. A step of more than about 0.4 ms leaves no room, and its thread spins to the step's time without yielding (Spin yields between its checks; Park at the highest priority does not, which 2.18 measures on a slow profile). Park on Windows therefore gives back about half of the flight thread's core on a light step, and the wind worker's whole core; "the last tens of microseconds" holds only where a host's wait is that fine. **Not measured:** a hybrid processor's efficiency cores, battery power and the power-saving modes (**published:** Windows may run a process it rates as background at a lower clock and on efficiency cores, and since Windows 11 need not honour the timer period of a process whose window is hidden); 2.18 measures the player.

*One timer, one waiter (2.02).* The process holds one timer, whose set would move any wait under way. While a thread waits on it another is refused at once and spins, so a second flight in the process is safe and only loses its sleep.

*The host's switch.* `FPV450_PACING=park` (or `park:N` for a spin of N µs) asks a host for Park: the session, `tools/replay`, `tools/radioprobe` and `tools/flightbench` read it before they make a flight (`HostPacing.Use`). The default is one constant, which 2.18 changes if its bars are met.

**5. One policy object decides every thread the sim makes** (2.02). The host fills it before a flight from the machine's fast and slow core counts: the batch workers (0 to 3), the wake grid's helpers, the plants' helpers and their priorities, the spin budgets, and one hook. It is set by the host before the flight and read where each thread is made, as the host clock is today, so the flight core's constructor is not in 2.02's fence. The core stops reading the machine's core count: the two places that do take the policy's numbers.

*As built (2.02): read once, and carried.* The policy is `HostThreads` (`sim/Flight/HostThreads.cs`), with the pacing in it. The flight's `WindField` reads `HostThreads.Current` once, as the flight is built, and keeps it (`WindField.Threads`). The wake grid's worker and the batch are made with that object; the flight thread (a resumed flight's too), the plants and the log's host block read it from there. So a policy set after a flight is built reaches neither its threads nor its log, and the log cannot name a policy the threads did not fly. The core read the processor count in a third place, the host block's usable processors: it now logs the processors the policy is for, which by default are the same number. The region caches are the map's, not a flight's: a map sizes them from the policy in force as it loads. `World/` may not name a type of `Flight/` (`LayeringTests`), so it is handed plain numbers: `HostThreads.WakeWorker` starts the wake grid's worker with the policy's helpers, priority and hook, and setting `HostThreads.Current` sets `MapWorld.RegionCaches`.

*The host's switch.* `FPV450_THREADS=N` takes the policy for N logical processors (`HostPacing.Use`, beside `FPV450_PACING`), in the session and in `flightbench`, `worldbench`, `replay` and `radioprobe`. It sizes the sim's own threads only: the first wake grid's build before a flight still spreads over the cores the runtime sees (`WakeGrid.Build`'s `Parallel.For`), as Unity's job workers do, so a weak-PC profile needs the affinity mask too.

**6. The policy holds today's values on this laptop.** One wind worker, three wake helpers, three plant helpers at today's priorities. More than one worker comes with 2.03, once the runner's proof is in. The starting table for other machines (**assumed**, to be measured; physics audit P7): 2 cores unsupported; 4 cores: no worker and 1 wake helper; 6 to 8: 1 worker and 2 wake helpers; 12 and up: 2 to 3 workers and 3 wake helpers. The table counts fast cores where the machine tells them apart.

*As built (2.02), by logical processors* (`HostThreads.For`; nothing tells fast cores from slow ones yet). Before, every machine had 1 wind worker, min(3, processors ÷ 4) wake helpers and max(8, 2 × processors) region caches.

| Logical processors | Batch workers | Wake helpers (before) | Region caches (as before) |
|---|---|---|---|
| under 4, unsupported | 0 | 0 (0) | 8 |
| 4 and 5 | 0 | 1 (1) | 8, 10 |
| 6 and 7 | 1 | 2 (1) | 12, 14 |
| 8 to 11 | 1 | 2 (2) | 16 to 22 |
| 12 and up; the dev laptop's 16 | 1 | 3 (3) | 24 and up; 32 |

With no batch worker the flight thread evaluates every point itself, in order: the same bits, and a longer step, which the four-thread profile (W1) measures.

**7. The floor phone's row.** The iPhone 11 has two fast cores (**published**), so its row is the flight thread and at most one worker; whether it is one or none is decided on a device. This is why every proof here also runs with no worker, and why `r2-step-speed` reads its bar at 0 and at 1 workers.

**8. The hook.** One call at the top of a sim thread, with the thread's role, where the host sets its priority or core. 2.02 calls it on the flight thread, the batch workers and the wake grid's threads; on Windows it sets today's priorities and pins nothing. The log's and the input's threads join it in phase 3, with the Windows-only folder. *As built (2.02):* `HostThreads.Started(role)`, called on the thread itself before its first work; the priorities are the policy's (`PriorityOf`), set as each thread is made, so on Windows the hook is empty. *Fence note:* the flight thread is made in `FlightScheduler.cs`, which 2.01 holds first, so that file's thread start is added to 2.02's files.

**9. The plants' helpers.** Their count and priorities move into the policy with today's values (the graphics audit's P7: an A/B on AC is still owed). Changing them is 2.19 ◇ in `r2-step-speed`, and only if the rain-session A/B (`r1-measurements` 1.05) reproduces the slowdown with the plants on. *As built (2.02):* the count is a constant of the policy, not a per-machine number, since each helper is one loop of its own (the wind's mean, and one a wash grid); fewer of them needs loops that share a thread, which is 2.19's if the finding asks for it.

**10. The batch runner** (2.03) is the wind worker's claim protocol made general. Items are posted by index. Workers and the flight thread itself claim them by compare-and-swap. Results are stored by index. Any reduction is done by the flight thread in the fixed order. An item must be a pure function of the step's frame and the item, so whichever thread claims it gives the same bits. Steady state allocates nothing. The wind moves onto it first; the line's shape re-asks and the contact sweeps follow in `r2-step-speed`.

**11. The runner's proof** (TST-05: concurrency, and batched against single results). The goldens, the floor run and the local logs' replays with 0, 1 and 3 workers; a test seam that scrambles which thread claims which item, seeded; the step records byte-equal across all of them.

**12. The log names the policy.** The host block of log format 73 already has the pacing and the worker counts, holding today's values. 2.01 and 2.02 fill them through the host's readings. No format step. *As built (2.01):* the pacing is one of the core's own values, as it was, so the block takes the policy in force as the flight is made (`HostState.Of`) and no host's readings change: "spin" as before, byte for byte, or "park, waits from 560 us, spin 50 us". The start lags are the scheduler's (`FlightScheduler.Lags`) and the hosts print them; the log's end block has no field for them, and none is added.

**13. Two loose comments** in `HostClock.cs` and `FlightScheduler.cs` still say that only the scheduler reads the clock; since `r1-measurements` 1.04 the step's phase timer reads it too. 2.01 holds both files and corrects them.

**14. The order on the shared files.** `WindBatch.cs`: 2.01, 2.02, 2.03. `FlightSession.cs`: `r1-measurements` 1.10, then 2.01, 2.02, 2.18, then `r2-law-switches` 2.25. `FlightScheduler.cs`: 2.01, then 2.02 (the thread's start only). `FlightCore.cs`: `r2-law-switches` 2.04 and 2.05, then 2.03. `PlantField.cs`: 2.02, then `r2-app-seams` 2.43.

## Risks / Trade-offs

- [Park starts a step late and the pilot feels it] → Spin stays the default until 2.18's bars are met; the start lag is reported under both policies.
- [A race in the runner changes a result once in many runs] → The scramble seam, three worker counts, byte-equal logs, the floor run.
- [More workers at high priority crowd a small machine] → The policy sets the count per machine, and under Park a worker waits between batches.
- [Fewer wake helpers make the wake grid's rebuild late, and a late rebuild stalls the flight] → `worldbench --wakes` must pass with 0 stalls under each policy. The fixed deadline itself is not changed here.
- [2.02 turns out to need the flight core's constructor] → It stops and hands back, and takes the file once `r2-law-switches` 2.05 has released it, before 2.03 starts.
- [Feature work lands in the same files] → The order above; units on shared files rebase as features land.
- [Bit-identical proofs reach only what the goldens fly] → The newest local flight logs are replayed in every proof, and the scripted heavy case (`r1-measurements` 1.09) is public.

## Open Questions

- Whether a phone honours a thread's priority under IL2CPP (mobile audit W5) is settled on a device, with the port. It does not change the tasks: the hook is the place either answer lands.
- The worker count on the floor phone (decision 7) is settled on a device.
