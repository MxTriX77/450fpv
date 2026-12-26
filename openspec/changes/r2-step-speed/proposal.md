# Proposal: r2-step-speed

**Owner:** physics-engineer. **Also building:** game-developer (the player's compiler configuration, 2.15), and for 2.19 ◇ whoever the rain-session A/B names. **Reviewers:** qa-engineer, and a fresh code review and plan-conformance review for each Complex unit (D-034). **Tier:** Complex (D-033); every unit is Fable's but 2.15 and 2.17, which are Opus's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 1: the physics as fast as each kind of hardware allows, without losing quality) and the hardware they named for it: phones from the iPhone 11 up and laptops weaker than this one, with the full physics on every one of them; its gate R2, a smoother flight; VISION.md §3 (it must run smoothly). **Requirements:** PLT-04, LOG-02.

## Why

The step is heavy where the line is long and lies near things, and where the drone sits or flies in grass. On a quiet machine the pilot's slow flight replays headless at a step mean of 193 µs and a p50 of 190 to 253 µs, but a p99 of 936 µs (measured, `r1-measurements` 1.04). The median is fine. The tail misses PLT-04's line of 300 µs three times over. It also misses the weakest phone the pilot named: that phone's core runs at about 0.8 of this laptop's, so the same p99 would be about 1.2 ms there, and 1.4 to 1.7 ms once the phone is warm, against a 1 ms step (derived).

The time is in work the step repeats. The line is 59 % of it: every step it asks the world again about shapes that did not move, and takes the wind one node at a time. The stems' cache rebuild is the one real spike. And the player's compiled code keeps every null and bounds check in the hot loops and inlines nothing across its files.

## What Changes

- **The line's contact pass in three stages** (unit 2.07): gather, ask, apply. Then **its asks in batches on the runner** (2.08), then **it stops asking what did not change** (2.09).
- **The line's node wind and drag as one batch over arrays** (2.10); **the cuts' pass only where its inputs changed** (2.11); **the wind's ground samples in one batch** (2.12).
- **The stems' rebuild off the step's path** (2.13), if the cache proves to be a pure acceleration structure. Otherwise it is dropped and the reason recorded.
- **Contact sweeps and the rotors' rays in batches** (2.14).
- **The player's compiled code, one step at a time:** the Master configuration (2.15), the world reached without interface dispatch (2.17), and null and bounds checks off with inlining on, in the measured loops only (2.16).
- **Act on the rain-session A/B's finding** (2.19 ◇, conditional).
- **A wrapped world answers its wires** (2.48, Quick, beside this change): a tools-only fix found by 1.04.
- **Gate R2:** the pilot flies the build with the speed lane in it.

## Non-goals

- No physics result changes: the model stays 109 and no golden is re-recorded. Every unit is bit-identical or it is not merged. One unit is the exception and says so: 2.56 is a model step that meets the stems the parts' cache could miss, so that the cache can be shown pure.
- None of the levers the physics audit held back is taken: the node wind sampled every fourth step and held, fewer wind modes, a cap on the line's nodes, a coarser stem pass, SIMD that reorders a sum, fused multiply-add, single precision. Each is a new model and the pilot's decision. The pilot asked for the full physics on every supported device, so they stay held for phones too.
- No restructuring for its own sake: the step's named phases and the line's remaining cut are `r2-step-phases`.
- No phone build. The bar is read on this laptop, from the two machines' single-core speeds.
- PLT-04's wording does not change here. How it is measured on the heavy case is QA's proposal (planned as D-136).
- No cure is promised for the slow Severe-rain session: its cause is beside the step. 2.19 ◇ acts on it only if the A/B finds it.

## Capabilities

### New Capabilities

- `step-speed`: how the step is made cheaper without changing a result: each speed-up proven bit for bit and shown by an interleaved A/B, the line's asks and the wind in batches, nothing asked twice that did not change, and the player's compiler settings measured one at a time.

### Modified Capabilities

- `step-budget`: adds the bar the heavy case's step is held to, read against the weakest supported phone's core. The delta only adds a requirement.

## Impact

- **Changed:** the fiber line's contacts, loads and cuts, the chain's call sites, the wind field, the flight core's wind frame and sweeps, the contact model's sensing, the stems and prop strikes, `FlightWorld.cs`, `Build.cs`, and attributes on the hot types of the sim core.
- **New:** `Il2CppSetOptionAttribute.cs` in the sim core (plain C#, ignored by .NET).
- **The tools keep every check.** Only the player's compiled code loses null and bounds checks, and only in the measured loops.
- **Decisions:** the Master configuration is recorded after 2.15 (planned as D-138); how PLT-04 is measured on the heavy case after simbench's first run (planned as D-136).
- **Branches:** the units branch from the build branch and open their PRs into it, and this change lives there too (D-131).
