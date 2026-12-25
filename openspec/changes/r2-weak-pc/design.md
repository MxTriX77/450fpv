# Design: r2-weak-pc

The full plan, with its sources and file:line evidence, is the orchestrator's local plan of 2026-12-25 (stage 3 of the refactor's plan of works). This page holds what the units need.

## 1. The profiles (D-180)

| Profile | Set by | Stands for | Does not stand for |
|---|---|---|---|
| **S1** | the RTX on AC, all 16 threads (D-162) | the dev machine | |
| **W1** four threads | the player's affinity 0x55 (4 logical processors on 4 cores); one extra row at 0x0F | CPU crowding: two sim threads that never sleep, the plant helpers, Unity's main and render threads | a slower core |
| **W2** built-in GPU | `-force-device-index <n>` on the player; the run prints the adapter | the GPU alone: the 680M is just under a GTX 1650 (published) | Iris Xe 80EU or Vega 7 (derived: ×0.5–0.75 of it), a 15 W budget |
| **W3** weak laptop, the gate | affinity 0xFF + the 680M + the step read at r = 0.70 | an older gaming laptop and the best office laptops | 8 GB of RAM, a slow disk, a thin chassis's heat |

- **r = 0.70** is derived: Geekbench 6 single-core 1,467 (i5-10300H, published) against 2,107 (this laptop's CPU, published). A step of t µs here is read as t / 0.70 on the floor core. It is a projection and every figure from it says so.
- **Two gaps of W1 and W3**, measured facts of the code: Unity sizes its job workers from the machine's 16 processors, not the mask (the profile runs a copy of the player whose `boot.config` sets `job-worker-count`); the sim reads the processor count itself in two places (closed by `r2-flight-threads` 2.02).
- **The fallback** for W2 is D-162's per-app graphics setting, with the pilot's yes, asked only if the argument does not select the adapter.

## 2. The bars

| Bar | W1 | W2 | W3 |
|---|---|---|---|
| Frame, flight view | S1's within tolerance | ≥ 99 % of 50 fields a second drawn; display average ≥ 60 fps (D-182) | as W2 |
| Step, from the flight's log | no dropped step; steps over 1 ms ≤ 1 % | as S1 | p99 ≤ 700 µs on this laptop's clock (derived: 1 ms × 0.70); no dropped step |
| Step, tools | PLT-04: p99 ≤ 300 µs on the heavy bench, the grass start included (measured 2026-12-25: 490.0 µs) | | |
| Memory | | GPU memory ≤ 3.5 GB (assumed: a 4 GB card) | private bytes ≤ 5 GB (assumed: an 8 GB machine) |
| Load | | | menu to flyable ≤ 30 s (derived: PLT-06's 20 s / 0.70) |

## 3. The lane

One step at a time, on a machine that runs nothing else, on AC with the power line printed. L2 to L6 need the pilot away.

| Step | Unit | What | Time |
|---|---|---|---|
| L0 | 1.19 | the profile switches; a dry run only | code |
| L1 | 1.20 | the step on model 124: the heavy bench with and without the cells, the bench cases, the world queries, one player log's phases | 20 min, CPU |
| L2–L5 | 1.21 | the existing model-124 player on S1, W1, W2, W3: fps, fields drawn, the log's step block, hitches, the sim threads' CPU, memory, load | 25–30 min each, GPU |
| L6 | 1.21 | on W3, one lever off at a time (plants, cut pieces, rain in the air, the lens layer, the feed, the feed's width, the quality level) | 40 min, GPU |

Measured before the lane (2026-12-25, AC, Balanced, a quiet machine): the four contact passes cost the heavy start's step ×1.19 mean and ×1.30 p99 (200.9 / 490.0 µs against 168.7 / 378.3).

## 4. How a unit merges (D-181)

Base against head in one session: equal hashes for a sim unit, an alternated comparison for a gain, the render pin and stills for a picture. The frozen baselines are captured once, after the golden re-record.

## 5. Risks

| Risk | Guard |
|---|---|
| the start argument may not select the built-in GPU on a hybrid laptop | L0 prints the adapter first; the fallback needs the pilot's yes |
| the mask does not make Unity or the sim see 4 processors | 1.19 sets the job workers and prints both counts |
| depth priming opens holes where a depth pass and a forward pass disagree (bent grass) | a grass close-up and a storm view in the stills; not merged on any exact case that moves |
| the identical cuts may not bring the top setting to 50 fields a second on the 680M | stated; then `r3-look-tiers` and a look gate, never a silent drop |
