# Design: r1-measurements

## Context

See proposal.md for why. The evidence, by audit and section name (the audits and the plan of works are the orchestrator's local planning files in `.claude/refactor/`, not in the repository, so they are cited and not copied):

- **Physics audit:** §1.1 "How the slow case was reproduced", §1.2 "Where a step's time goes", §1.4 "The player: the slow flights are one Severe-rain session, and the cause is beside the step", §1.5 "The threading model"; proposals P0 (the A/B), P1 (simbench), P3 (the floating-point contract), P8 (per-phase times), P9 (the heavy bench).
- **Architecture audit:** A0.2 "Pin the header's bytes", T6 (the header's sort lambda), T8 "lagprobe without text anchors".
- **Graphics audit:** §1.2 "Where the frame time goes", problem P4 "The frame's cost cannot be seen", proposal M1.
- **Mobile audit:** MOB-2 (the log names the pacing), MOB-5b (an in-player replay check, replaced here by simbench).

| Fact | Value | Label |
|---|---|---|
| The slow flight's step in the player | p50 787 µs, p99 1,463 µs, 16.5 % of 84,334 steps over 1 ms | measured (the flight's own log) |
| The same flight replayed headless on .NET, as shipped | mean 583 µs, p50 556 µs, p99 1,638 µs | measured |
| The fiber line's share of that step | 60 % (66 % on one thread) | measured |
| Prop strikes and stems | 17 % (13.5 % on one thread) | measured |
| Line nodes in the slow flight's low stretches | 57 to 61 | measured |
| Player time ÷ headless time, the fast flights | 0.6 to 0.9 | measured |
| The same ratio in the slow session | 1.6 to 2.0, so the session ran 2 to 3 times slower for the same work | measured; the factor derived |
| PLT-04's line | p99 ≤ 300 µs | the requirement |
| Cost of the phase timing | about 1.2 µs a step, 0.6 % of the slow flight's mean step on a quiet machine: 26 clock reads with the line and the strikes at 20 to 31 ns each, and the timer's end of step (21 histogram updates), 0.3 to 0.9 µs. With every logical processor held by other work it reads about 3 µs with a spread of 5: a clock read then takes 68 to 179 ns and the end of step 2.7 µs. The physics audit's P8 derived under 1 µs from the reads alone | measured (1.04: the slow flight replayed by two cores in lockstep, one timed and one not; on less off at the median step, four runs each: +1.6, +1.1, +1.5, +0.5 µs on a machine a third loaded, −3.1, +3.3, +7.2, +5.3 µs on a full one) |
| The hardware the physics must hold on | the iPhone 11 works fine, the iPhone 12 and up should work, the iPhone 14 and 15 and up are great; Android by the same classes of speed; the full physics on each; laptops weaker than this one too | pilot (D-130) |
| Single-core scores (Geekbench 6) | this laptop about 2,100 to 2,150; the iPhone 11's chip about 1,750; the iPhone 12's about 2,080; the iPhone 14 and 15 families 2,250 to 2,900 | published (the two oldest phones' scores to be checked again when a device is at hand) |
| A warm phone against its own peak | 68 to 83 % | published |
| A 1 ms step on the floor phone, as a time on this laptop | about 0.8 ms at the phone's peak, 0.55 to 0.66 ms once it is warm | derived (the step is single-thread work); assumed until a device runs simbench |
| Log format | 72 today, 73 after 1.07 | measured (the code) |
| Physics model | 109, unchanged | measured (the code) |

## Goals / Non-Goals

**Goals:** every new flight's log says where its time went and what the machine was doing; the slow session is explained or closed; phase 2 has a public heavy case and a bench in the player's compiler.

**Non-Goals:** see the proposal. In addition: this change adds no physics. The model and its equations, the 1 kHz step and the randomness are as they are. What is newly logged is timing and host state, and neither feeds the flight's state.

## Decisions

**1. A run-time switch, always compiled, on in the player.** Two proposals met here: a compile symbol with no cost when off (architecture audit T8) and a run-time switch whose histograms reach the log (physics audit P8). The run-time switch is taken, so every log explains itself and the lag tool reads the same marks. The phases are the rows of the physics audit's §1.2 table, and their means must sum to the step's mean within 1 % (**assumed** tolerance; **measured** in 1.04: beyond its phases the step holds two clock reads and the timer's end of step, on the slow flight 0.4 µs of a 193 µs step, 0.9 of 372 and 2.7 of 644 as other work fills the machine, 0.2 to 0.4 %). Proof that timing feeds nothing: the goldens with the switch on and off.

**2. Pin first, then change.** 1.02's pin of the header's bytes lands before any edit to the log. 1.07 re-records it once, and the difference must be the new entries and the format number only.

**3. One host block and one format step.** Four proposals asked for header fields (the power state, the phase times, the thread policy, the pacing). All land in one block and one step, 72 → 73, holding today's values: the pacing is today's spin and the worker counts are today's. Later units fill the block; none adds a format step before the header becomes a table in phase 2.

Where each value sits (1.07, for D-133; 2.21's tag table starts from these numbers):
- **Header entry 37, "host state"**, the last entry: the host block as the flight starts (`HostState`): the power source, plan and mode, the CPU's clock and its maximum, the process's priority, the machine's logical processors (the host's) and those the runtime gives the process (the core's `Environment.ProcessorCount`, which follows the affinity mask on .NET and sized the wake grid's helpers), the pacing, and the threads beside the flight thread (the wind's worker, the wake grid's worker and helpers, the app's plant helpers). The flight thread's CPU and wall time are −1 there, and so are the app's plant threads (1.10): the plants build a flight's field a frame after it starts, so only the close block holds their count. So a log cut by a crash still says what the machine was doing. No other header entry moves: 1.02's pin re-records as the format number and entry 37 only.
- **Block kind 5, "the close block"**, written once by `FlightRecorder.Close` just before the end block: the same host block read again as the log closes, now with the flight thread's own CPU time and its time alive, then each of the step's 21 phases (`StepPhase`) by name with its mean, p50, p99 and max. These are each phase's histogram summarised the way the end block summarises the whole step's; the bins themselves (21 × 448) would not fit a block's 64 KiB. The end block keeps format 72's layout, so the layouts entry does not move.
- **Defaults:** a host that reports nothing leaves every reading "unknown" or −1; the core fills its own values (the pacing, the threads it starts, the logical processors). A format-72 or 69 log has neither the entry nor the block, and a format-73 log cut before its close has no close block; the summary says which, and all of them replay.
- **LOG-05:** every text of the block passes `HostState.Clean`, which withholds one that holds a path separator, the machine's or the user's name, or runs past 64 characters. A host gives names from fixed lists (the OS's own plan names, "custom" for one the user named).
- **Not on a step's path:** the host is read when the header is made and when the log closes, never on the flight thread; the phase rows are read once the flight thread has stopped. The CPU's clock "once a second" (the physics audit's P8) is not logged: two readings, at the start and at the close, are what this step carries.

**4. The core stays engine-free.** It takes the host's readings through an interface in the sim's `Flight/` folder. The Windows host fills it (1.10) with the readings flightbench's `Power.cs` already takes. A host that reports nothing leaves stated defaults. The CPU's clock is read off the flight thread.

**5. The host block is machine state only** (LOG-05): no machine name, user name, path or serial.

**6. The header's sort lambda goes with 1.07.** A static comparer gives the same order and the same bytes, and `StaticInitTests` stops naming a compiler-generated ordinal that moved with every header entry.

**7. The A/B's matrix (1.05).** Sunny against Severe rain first, the one pair the audit could not separate; then plants on against `-plants 0`; then the laptop's Performance mode against its quiet one. Four to eight one-minute scripted runs back to back, with the power mode and the clocks printed (PLT-07). A cell reproduces the slowdown when its step p50 is at least 2 times its neighbour's (**derived**: the lower end of the measured 2 to 3 times). It runs on today's build, and again on the first build with 1.07 if it does not separate. Its finding names phase 2's follow-up: the rain's drawing, the plant helpers, the power mode, or nothing.

**8. The heavy case (1.09)** extends flightbench's farmland line case and `replay --record`: a start standing in grass, then a low pass through grass along buildings with 50 to 60 line nodes, in Severe wind and Severe rain at 1.5 kg with legs on (the slow flights' own setup, **measured**). It flies **hunter-09**, not the farmland: every slow flight is hunter-09 (the physics audit's §1.4), so §1.2's shares are that world's; it stands at the map's spawn in grass and passes 6.6 to 10 m from the three track houses at 2 m over the ground (the props' stems and wash on). One script, `tools/replay/HeavyFlight.cs`, serves both tools: flightbench links it for `--bench heavy-step`, and `replay --record <log> --heavy` logs it, so its log feeds `--replay-step` and simbench. It is seeded, prints the phase table, and prints three budget lines: the tools', the player's, and the floor phone's. The floor phone's line is the time on this laptop that equals a 1 ms step on the iPhone 11 (the table above), and it says that it is derived. Which share of the heavy case's steps must fit under it is QA's to set with the player's numbers, from simbench's first run (planned as D-136). Its shares must match §1.2's within 5 points (**assumed** tolerance for a scripted flight that is not the logged one; 1.04's replay of the logged flight itself is held to 3 points, also **assumed**).

**9. Simbench (1.11)** is a second player target with no scene content. It runs with `-batchmode -nographics`, is built with the game's own IL2CPP arguments, and prints them. It replaces the in-player replay check the mobile audit proposed, and it needs no GPU slot. It is built for Windows x64 now; the same target is meant to build for iPhone and Android when the port starts (D-130), where it becomes the on-device check of the goldens and of the step's time. The replay-step case moves to a folder both flightbench and simbench compile.

**10. The floating-point contract (1.14).** On clang targets the build passes contraction off through IL2CPP's additional arguments (**published** as the supported route). On MSVC the build asserts that neither `/arch` nor `/fp:fast` is set. The flags are printed. After the build a scan disassembles the sim's functions and fails on any fused multiply-add: `vfmadd*` on x64, and `fmadd`, `fmsub`, `fnmadd`, `fnmsub` on ARM64.

**11. GPU time per pass (1.16).** The development build's bench records GPU time per pass on the scene camera and on the feed, in the flight view, on both play maps, in Sunny and Severe rain, on a scripted flight. Two runs must agree within 5 % for the frame and 10 % for each pass above 0.5 ms (**assumed** tolerances; the report states the measured spread). It also pays the lens passes' cost that `w21-rain-on-camera` still owes on AC power. Phase 3 cuts the lower settings from these per-pass times, for the weaker laptops and the phones of D-130.

**12. The order on the shared files.** One unit at a time holds each: the flight core and the fiber line, 1.04 first; the log's format and header, 1.07 first; `FlightSession.cs`, 1.10 first; `Build.cs`, 1.11 then 1.14. Phase 2's units follow in the plan's order.

## Risks / Trade-offs

- [The A/B finds nothing] → It closes as that session's machine state, and the host block names the state in every later log.
- [The known Rain start fault spoils the rain runs] → 1.05 flies a heading that starts.
- [A format step strands saved flights or tools] → One step only; "a format-72 flight still replays" is part of 1.07's proof.
- [Timing in the hot loop costs time or allocates] → About 1.2 µs a step (measured in 1.04, the table above); the allocation probe must read 0 B; the goldens with the switch on and off.
- [Simbench's compiler settings drift from the game's] → Both builds print their IL2CPP arguments and the proof compares them.
- [The scripted heavy case does not match the flights that were slow] → Its phase shares are held to §1.2's.
- [Bit-identical proofs reach only what the goldens fly] → The newest local flight logs are replayed in every proof, and the heavy case becomes public with 1.09.
- [The Unity slot and the GPU slot are single and shared] → CPU units fill the wait. A GPU unit hands back "paused on GPU" when the pilot plays.

## Open Questions

- Where each host value sits: stated by 1.07 under decision 3 (the header's entry 37 and the close block, no once-a-second reading); the decision entry that records the log contract (planned as D-133) is the orchestrator's.
- Play now has three maps and the graphics audit's M1 names two. Whether the third joins 1.16's runs is the orchestrator's call; it adds runs, not tasks.
