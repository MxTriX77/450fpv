# Design: r2-step-speed

## Context

See proposal.md for why. The evidence, by audit and section name (the audits and the plan of works are the orchestrator's local planning files in `.claude/refactor/`, not in the repository, so they are cited and not copied):

- **Physics audit:** §1.2 "Where a step's time goes", §1.3 "Steady or spiky", §1.4 (its last part: the generated code), §1.5 "The threading model"; problems 2 and 8; proposals P2 (the IL2CPP code-quality pass), P6 (its parts P6b and P6c), P10 (the line's hot paths), P11 (the stems' rebuild) and P12d (the line cut along its phases; its first part is here); "Held back: these change results"; "Phones, in numbers".
- **Progress notes of the plan:** the quiet-machine replay of `r1-measurements` 1.04, and its follow-up on `FlightWorld.WirePoints`.

| Fact | Value | Label |
|---|---|---|
| The slow flight replayed headless on a quiet machine, .NET as shipped | step mean 193 µs, p50 190 to 253 µs, p99 936 µs | measured (1.04) |
| The same replay on a loaded machine | mean 583 µs, p50 556 µs, p99 1,638 µs | measured (the audit's run) |
| The step's shares | the line 59 %, prop strikes and stems 17 %, propulsion 10 %, contact sweeps 7 % | measured (1.04; the audit's shares hold) |
| The biggest phases | the line's prepare 17 %, the line's loads 11 %, the stems' begin 10 %, the line's solve 9.5 % | measured (1.04) |
| The stems on the parts | p50 2.5 µs, p99 112 µs on the quiet machine; p99.9 above 1 ms on the loaded one | measured (1.04; the audit) |
| World queries a step in the slow flight | 160 shape contacts, 41 static contacts, 13 ground samples, 2 rays, 116 geometry reads | measured (the audit) |
| The wind at points | 60 points a step at 2.6 µs each, up to 233 cosines a point; about 52 of the points are line nodes | measured (the audit) |
| The player's IL2CPP flags | null checks and array bounds checks on: 5 of each per wind mode in the inner loop | measured (the build's own files) |
| The player's C++ configuration | Release, without link-time code generation: nothing inlines across the sim's 17 generated files | measured (the same files) |
| Methods marked for inlining | 18 | measured (the code) |
| Interface calls to the world a step | about 350 | measured (the audit) |
| PLT-04's line | p99 ≤ 300 µs; today's 936 µs misses it 3.1 times | the requirement; the ratio derived |
| The floor phone's core against this laptop's | about 0.8; a warm phone holds 68 to 83 % of its peak | published scores, the ratio derived (D-130) |
| A 1 ms step on the floor phone, as a time on this laptop | 0.80 ms at the phone's peak, 0.55 to 0.66 ms once it is warm | derived (D-130) |
| Today's p50 against those lines | 0.19 to 0.25 ms: under both | derived |
| Today's p99 against those lines | 0.94 ms: over both. × 0.85 reaches the peak line, × 0.59 the warm line's low end | derived |
| The batch runner's gain | the step at × 0.80 of one thread with one worker and × 0.70 with three, against × 0.87 today: × 0.92 and × 0.80 of today's step | derived (the audit's shares) |
| The line's hot paths | 10 to 25 % of the line's time: 6 to 15 % of the step | assumed (the physics audit's guess); the second figure derived |
| The player's generated code | 1.1 to 1.3 times | assumed (the physics audit's guess); the player only |
| The three together | × 0.60 to × 0.79 of today's step with one worker; × 0.52 at best with three | derived from the two assumed gains above |
| The floor phone's fast cores | 2, so at most one worker beside the flight thread | published; the limit derived |
| Physics model | 109, unchanged | measured (the code) |

## Goals / Non-Goals

**Goals:** the heavy case's tail comes down far enough that the weakest phone the pilot named can hold its 1 ms step, with not one result changed; the pilot gets a smoother flight at gate R2.

**Non-Goals:** see the proposal. In addition, this change adds no physics. The model and its equations, the 1 kHz step, the randomness with its seeded streams and logged draws, and what is logged per step are as they are.

## Decisions

**1. R2's bar is the floor phone's core.** The pilot named the iPhone 11 as the phone the game must work fine on, with the full physics (D-130). The step is single-thread work, so that phone runs it at its single-core ratio to this laptop. The bar is therefore read here, on this laptop:

- **Where:** the scripted heavy bench (`r1-measurements` 1.09) in simbench, the player's compiler (1.11), on a quiet machine with its load printed, with one worker; the figure with no worker is printed beside it, because the floor phone has two fast cores.
- **The bar:** p99 ≤ 0.80 ms and p50 ≤ 0.30 ms. Then the floor phone at its peak holds its 1 ms step at p99.
- **The warm line:** p99 ≤ 0.55 ms. Then the floor phone still holds it once it is warm. The gate reports the distance to this line; it is the target, and missing it is named, not hidden.
- **Labels:** the two lines are **derived** from D-130's ratios. Today's distance to them is **derived** from 1.04's quiet-machine figures, which are .NET's: the player's own figures come from simbench's first run. The whole bar is **assumed** until then, and until a device is measured. Which share of the steps must fit, and the final figures, are QA's to set (planned as D-136).
- **PLT-04's own line** (p99 ≤ 300 µs on the dev machine) stays as written. The gate reports the distance to it too.

**2. What the lane can promise against that bar.** By the derived and assumed gains in the table, the step with one worker comes to × 0.60 to × 0.79 of today's. The peak line needs × 0.85: inside that range. The warm line needs × 0.59: at the range's hopeful end, or just past it. The tail is also where these units act most: in the audit's start in grass the stems were half the step, and in its low stretch the line was 60 % (**measured**, on the loaded machine).

**3. If the warm line is missed.** Nothing here changes a result to reach it. A phone that is too slow in the heavy stretches flies them with hitches, and past the scheduler's cap in slow motion with exact physics, never with wrong physics. The held-back levers stay the pilot's decision, as a new model.

**4. Bit-identical or not merged.** Every unit proves the goldens, the floor run, the sim suite against the frozen baseline by name, and the replays of the newest local flight logs. A unit that uses the runner proves them with 0, 1 and 3 workers.

**5. A gain is shown by an interleaved A/B.** Old and new run alternately in one process run, on the replay of a logged flight and on the heavy bench, and from 1.11 on in simbench too. Shares and ratios are compared: absolute microseconds moved threefold between the audit's loaded machine and 1.04's quiet one. "Not worse" means the new mean is no more than 1.03 times the old (**assumed** tolerance; each handoff states the spread of its repeated pairs). Three of these A/Bs can share the machine in one group, which is why a run before and a run after are never taken at different times.

**6. The line's contact pass in three stages** (2.07, 2.08, 2.09), all in `FiberContacts.cs`, one unit at a time:
- **2.07 cuts it:** gather which segment and shape pairs need asking; ask the world; apply the answers in the fixed order. No speed is expected: the bar is "not worse".
- **2.08 batches the asks** on the runner of `r2-flight-threads` 2.03. An ask is a pure world query, and the world's own rules already make a query reentrant, with the same bits from any thread (**measured**: the query interface's rules and the map's region caches). The answers are stored by index and applied by the flight thread in the fixed order.
- **2.09 stops asking twice:** a shape's geometry is kept with the near list, since it never changes; and a segment and a shape that are both bit for bit where they were last step keep last step's answer. Each of these is a memo keyed on the exact bits of the inputs: a hit returns what the call would return. Each has a switch for a differential test that must give the same bits with the memo on and off, as the near lists and the certificates already have. Each item is A/B'd alone.

**7. Node wind and drag as one batch over arrays** (2.10). Today the line takes the wind a node at a time. The batch keeps, for each point, the same operations in the same order; only the loop around them changes. Reordering a point's sum, or SIMD that does, is held back.

**8. The cuts' pass only where its inputs changed** (2.11). The pass runs every step for every section today. A skipped section must make the same draws from the same streams in the same order as before: every draw is logged, so the goldens and `flightbench --cuts` catch a slip.

**9. The wind's ground samples in one batch** (2.12): one ask for the step's points in place of one call a point.

**10. The stems' rebuild, only on a proof** (2.13). First the unit establishes whether the stems' cache is a pure acceleration structure, whose contents never change a result. If it is, the cache is built ahead on a worker and swapped in at a fixed step, the protocol the line's caches and the wake grid already use, so the result does not depend on when the worker finishes. If it is not, the unit ends there and its report says why. The bar: the stems on the parts at p99.9 under 200 µs in the heavy bench's grass stretch (**assumed** bar, the physics audit's). Earlier in-place attempts are recorded in `w16-plants-in-the-air`'s design and did not pay.

**11. Contact sweeps and the rotors' rays in batches** (2.14), on the same runner, applied in the fixed order.

**12. The player's compiled code, one step at a time,** each measured alone in simbench:
- **2.15, the Master configuration:** link-time code generation, so calls inline across the generated files. It is still precise floating point with no wider instruction set, and the scan of `r1-measurements` 1.14 must pass. Its build time is measured beside its step time, because gate R1 just shortened the build (planned as D-138).
- **2.17, the world without interface dispatch:** in a flight `FlightWorld` holds the sealed map or floor world directly. A wrapped world, as the tools use to time queries, keeps the interface path, and both paths give the same bits.
- **2.16, checks off and inlining on, in the measured loops only:** the wind, `DetMath`, the chain, the world's queries, the shape math and the stems. The attribute is a plain C# file the engine-free core carries; .NET ignores it, so the tools and the whole suite keep every check. It runs last, when the lane's files are idle.
- Their gain is unknown until simbench measures it (**assumed**, from the audit's guess: 1.1 to 1.3 times). They are an efficiency item, not the cure for the slow session.

**13. 2.19 ◇ follows the rain-session A/B** (`r1-measurements` 1.05, with 1.16's per-pass times):

| The A/B reproduces the slowdown with | Owner | The unit becomes |
|---|---|---|
| Severe rain alone | tech-artist | cut or defer what the rain's drawing costs beside the step; the look unchanged, or the change named |
| the plants on | physics-engineer | the plants' helpers' count and priority, in the thread policy of `r2-flight-threads` 2.02 |
| the quiet power mode | none in code | closed: the host block says so in every log |
| nothing | none | closed as that session's machine state; the next one is caught by the log |

**14. A wrapped world answers its wires** (2.48, Quick). `FlightWorld.WirePoints` asks whether its query is the map itself, so a world wrapped by flightbench's query pass or by the lag tool's timer answers no wire. It reads the terrain's map it already holds. The player never wraps its world, so only the tools change, and a wrapped run then equals the bare one. It lands before 2.17, which holds the same file.

**15. The order on the shared files.** `FiberContacts.cs`: 2.07, 2.08, 2.09. `FiberLine.cs`: `r2-law-switches` 2.04, then 2.07, 2.08, 2.10, 2.11, then `r2-step-phases` 2.30. `FiberCuts.cs`: `r2-law-switches` 2.04, then 2.11. `WindField.cs`: `r2-law-switches` 2.06, then 2.10, 2.12. `FlightCore.cs`: `r2-flight-threads` 2.03, then 2.14, 2.12, then `r2-step-phases` 2.29. The contact model: `r2-law-switches` 2.05, then 2.14; the stems and strikes: 2.05, then 2.13. `FlightWorld.cs`: 2.48, then 2.17. `Build.cs`: `r1-measurements` 1.14, then 2.15, then `r2-app-seams` 2.38. The hot files' attributes: 2.16 after every unit above.

**16. The stems the parts push: what each stem asks of the parts** (2.50, D-179).
- **The probe** (a throwaway build, never committed; the heavy case's start, standing in grass; counts are exact, times are shares on a shared machine). **Measured**, a step: 411 stems cached; 234 pass the first tests (124 of them under a disc) and 183 the masses' bounds; 144 are linked and tested and none meets a part; 39 are active, every one touched, in 116 projection passes. That is 9,290 box tests a step (2,015 in the scan, 3,521 in `Meets`, 3,754 in the projection) against 639 segment tests and 142 moves. The phase's time: the shape pass 1.5 %, the rebuild 0 (none while standing), the scan 49 %, the bend loop 49 %. On the heavy flight's moving stretches (2 m up, 6 m/s) the phase is 7 µs a step, 5 of them the rebuild: one every 17 steps at about 90 µs, keeping no stem. That is 2.13's.
- **Why this differs from `w16-plants-in-the-air`'s attempts.** They went at which stems are visited (a grid over the cache) and at the rebuild (stems kept across it). The cost is in what each stem that survives asks of the parts: 23 mass bounds an ask, each copying four vectors and taking the link's least and most again.
- **Built, each the same arithmetic on the same values:**
  - A link's least and most are taken once a link, and the bounds test is inlined with nothing copied (`Reaches`: `Overlaps`' own comparisons).
  - **The parts' cells:** a grid of 8 × 8 over the parts' bounds, each cell a bit mask of the masses whose bounds enter it, in two growths (a link as it leans now, 10 mm; the scan's natural links, the scan's reach). A link asks the masses of its own cells, in the masses' order, and asks again whenever a part moves it. The answer is whole because rounding and the cell's index keep order: a mass the bounds test can pass shares a cell with the link. More than 64 masses, a thicker link or bounds with no size ask every mass, as before.
  - A turn takes the sine, the cosine and the way of the link it turns, which `Link` had just taken at the same lean.
  - After it, **measured**: 2,905 box tests and 512 cell asks a step; the segment tests and the moves as before.
- **The proof beside the goldens:** `PropStrikes.PartCells` off asks every mass and counts each mass a link's bounds met that the cells' answer left out (`PartCellMisses`). `PartStemCellTests` flies ploughing, skimming and a landing both ways: the same bits at every step, and no mass left out. Deliberate breaks (the cells not asked again after a move, the growth dropped, a row dropped, the guards dropped) each fail it.
- **The gain, measured** 2026-12-25 on a shared machine (AC, Balanced; 43 to 82 % of its 16 logical processors busy): `flightbench --contact-cost 10 5`, the heavy start, base and head flown side by side in the same seconds, six pairs, the median of the per-pair ratios. The phase's mean × 0.83 (0.78 to 0.90) and its p99 × 0.90; the whole step's mean × 0.91 and its p99 × 0.90 in the passes. The same hashes and 0 B in every run. The microseconds and the p99 want a quiet machine.
- **Not built** (each under a tenth of the phase): a link kept while its lean's bits stand (80 of the 144 links a step repeat the step before); the scan's first tests with the hubs in locals; a compact array for the scan. The bend loop that is left is the law's own arithmetic.

**17. The stems' cache is not shown to be pure, so its rebuild stays in the step** (2.13, decision 10's proof; D-179). No code changed.
- **What a rebuild reads** (`PartStems.PartCache`): the body origin and the parts' lowest point at the step that triggers it, whether the world has a ground there, the world (`SampleGround`, `StemsNear`, `MicroDetailNear`) and the placing memo (the squares, the layers' tables, the placed pool). It reads no stem's state, no wash, no rotor and no step number. It writes the cache and that memo, nothing else.
- **The memo is pure.** A square's values are the world's at (ix, iz); an entry is its square's, its layer's table's and its index's; a placed stalk is its entry's, its square's ground's and its cover row's. Which slot holds what, and when the pool empties, changes no value. The layers' tables are fixed by the first square that meets the layer: **measured**, of 400,000 squares drawn on each map (153,435 and 26,834 with stems) none gives a table other than the first one met, from h_ref or from the ground. That is measured on two maps, not proven: the tables are rounded to 1e-9 for it.
- **What the step reads from it:** every cached stalk, in the cache's order, which is the field's own (squares by z then x, the layer, the tall run then the short one, each tallest first; the drawn stems after). A stem the scan does not make active writes nothing. So the cache can change a result in one way only: by not holding a stem that the parts meet.
- **It does not hold every such stem, by reading.** It is the neighbourhood of the pose at its last rebuild, sized for a stem standing at its natural lean:
  1. **Down** (`PartStems.cs` 314, 344, 482). A stem is left out when its length is under the lowest point less 0.1 m, and the cache is rebuilt when the lowest point has come down 0.1 m: the same 0.1 m, with nothing for the stem's own thickness. The scan meets a link at the part's radius plus half the stem's diameter (526). A top within half a diameter (up to 3.3 mm on the tallest culm, **derived** from the cover rows) under the lowest part, while the lowest point is that near the rebuild's line, is met by the parts and not held.
  2. **Across, for a stem its state leans** (403 against 515 to 526). The cache takes a stem by its natural lean's reach (the drone's reach + 0.1 m + L·sin 15°); the scan tests it where its state leans it (folded by a jet, or lodged), up to its whole length. The scan rules a stem in by its natural link's bounds within 0.0605 m of a mass's bounds. **Measured** on `drone.json`, level, every heading: the farthest corner of a mass's bounds is 0.2523 m from the origin, so such a stem's base is within 0.338 m plus its natural lean's reach, inside the cache's 0.3557 m by 5 mm (the tall run's layer top takes up to 13 mm of a stem's own reach). With a blade resting the corner is 0.3388 m and it is not held; tilted it is not shown. A stem at its natural lean is held at every attitude (the parts reach 0.3093 m, a resting blade 0.3313 m, against 0.3557 m).
  3. **Its 4,096 slots** fill in the field's order about its own centre (338, 354): full, which stems are dropped depends on where it was rebuilt. **Measured:** 2,073 held at most.
- **By test it behaves as pure** (a probe, never committed; every step's record, the five groups' pushes and the active stems hashed):
  - 12 flights through stems (ploughing at 2 and 5 m/s in two cells, a skim, 2 m over the dense cell at 6 m/s, two landings, an approach, a creep, two out-and-back shuffles with the skids low; 76,795 steps), each with the rebuild moved five ways (every step; at half the refresh; installed 1, 4 and 16 steps late) and with the cache 0.05 and 0.3 m wider and lower: the same bits at every step.
  - 30 landings rebuilt every step and 0.3 m wider, 240 level descents and 700 unpowered drops 0.3 m wider: the same bits in every one.
  - The margin on every stem that became active in 300 drops and 80 descents (185,334 stems): the lowest-point rule held each by at least 5.6 mm (15 under 10 mm, 168 under 20 mm, 1,633 under 50 mm), and each base lay at least 78 mm inside the cache's reach. The tail thins about as the cube of the margin, so a stem missed is of the order of one in millions that become active (**derived** from that tail, its shape **assumed** to hold to zero): rare, and not never.
- **So the requirement's second scenario holds.** A cache built about another pose, or installed at another step, is the same in every flight flown and cannot be shown the same in all. Nothing is merged.
- **Where a rebuild's time goes now** (**measured** 2026-12-25 on a shared machine: AC, Balanced, other suites running; medians over a flight's rebuilds, so only the order counts): 100 to 150 µs where it keeps almost nothing (the skim; 2 m up), 220 to 350 µs ploughing, 430 µs creeping in the dense cell with 1,395 stems kept. A rebuild visits 370 squares, asks the world for 21 to 83 of them, visits 800 to 2,700 candidates, fills 90 to 310 entries, places up to 220 stalks and copies up to 1,578; the pool never emptied. Ploughing at 2 m/s (352 µs on the mean): the squares 71 µs (the world's asks 18), placing and copying 93 µs, the candidates' and layers' loops the rest. The new work (the world's asks, the entries and the stalks placed for the first time: about 160 and 94 there, not timed apart) is a third of it at most (**assumed**, from those counts); the rest walks and copies what is already known, so a worker that only warmed the memo would leave most of the spike. Ending a run at its first stem too short (2.50's lead) saves nothing: a run's walk already ends within a stem or two of it.
- **What would be exact, not built** (the orchestrator's to plan):
  - **The same cache at the same step, prepared ahead.** A builder prepares the list for a predicted pose, in the field's order, each stem marked held, or to be decided (its tests could go either way within a stated box about that pose). At the trigger's own step the flight thread checks the box, decides the marked stems by today's expressions and takes the list; outside the box, or not ready, it rebuilds as now. It needs no purity of the cache. It needs the memo's purity above, a build voided by a layer not yet met (so the first square to meet a layer stays the flight thread's), lengths that never rise along a run (so today's `break` is a filter; true where a layer's table never rises, checked when it is filled), and a thread begun and ended with the flight: `FlightCore.cs` and `PropStrikes.cs`, outside this unit's fence. A machine of 4 or 5 processors has no thread for it; there the same preparation could be spread over the flight thread's own steps, a fixed count a step.
  - **Or close the three gaps**, a model step: the stem's half thickness in the lowest-point rule, the scan's own reach in the cache's, and the slots' limit named in the log. It changes a result only where a contact is missed today, and after it decision 10's protocol could be shown.

**18. The stems' cache holds every stem its parts can meet** (2.56, D-179; model 134). Decision 17's three gaps closed as a model step, `ContactSpec.StemsHeld`, header entry 57; off flies model 133's cache, the known-wrong. A result moves only where a contact was missed.
- **What the scan can make active, by its own rule** (**derived**; each bound is of the pose at a step, so it holds at any attitude, with a blade at rest, a bent leg or a hanging skid half):
  1. **Across, clear of the discs.** A stem is ruled in by its natural link's bounds within `reach` (the parts' largest radius, 50.5 mm in `drone.json`, and the scan's 10 mm for a thick stem's half: 60.5 mm) of a mass's bounds, in x, in y and in z. Its base and its tip are opposite corners of those bounds. So its base lies no further across from the body origin than the mass's farthest corner grown by `reach` in x and in z, and its natural lean's own reach again (L·sin φ₀, at most L·sin 15°). Where its state leans it enters nowhere: that is what gap 2 missed.
  2. **Across, under a disc.** It is ruled in at its whole length, and its base lies within the disc's radius of the hub.
  3. **Down.** A link meets a part where a point of it is within the part's radius and half the stem's thickness of the part's core. So its top, at most its length over its base, is no further under the parts' lowest point than that half.
- **What the cache holds:** the largest of 1 and 2 at the pose it is built for (`ScanReach`), and for every margin the refresh's 0.1 m over it.

  | Margin | Was | Is | From |
  |---|---|---|---|
  | across, the props turning, level | 0.3557 m, the disc's rim taken in space | 0.3530 m, the same rim seen from above | `drone.json`: the hub's place and the props' radius |
  | across, the props at rest, level | 0.3557 m | 0.4810 m | a resting prop's farthest corner and the scan's 60.5 mm both ways |
  | across, at any attitude | not shown | at most 0.4357 m with the props turning (a leg's), 0.4973 m with them at rest | the most of (u·p)² + (w·q)² over every right-angled u and w is (S + √(S² − 4(p·q)²))/2, S = p² + q², for a mass's points p and q (**derived**) |
  | a stem's natural lean | L·sin 15° | the same | the stem's placing |
  | a layer's square is looked at | to its tallest top | 50 mm of length more (13 mm across) | a drawn length is read between the table's 0.05 m steps |
  | down | 0.1 m | 0.1 m and 3.8 mm | half the thickest cover row's stem (4.49 mm at 1 m) at the longest the table holds, 2.2 m |
  | a drawn stem (S04's) | a sphere of 1.03 m | its base by the same two rules, from a sphere of √2 times the reach and 2.2 m | the parts lie within the reach up and down too; a stem's base is within its own length of its bounds |
  | rounding | none | 1 µm | numerical: a world coordinate's is under 1 pm |
- **When it is rebuilt.** As before at 0.1 m down; and when the travel and what the scan's reach has grown by since come to 0.1 m together. So a drone that turns, a rotor that comes to rest and a leg that bends between two rebuilds are inside it. Also when the ground under every hub is lost or found (a map's edge), which decision 17 did not name: the field was in the cache or not by the last rebuild.
- **The slots: a fill is made impossible.** 16,384, was 4,096. At the widest reach (0.4973 m and the refresh) the densest cells of the maps we ship hold at most 13,115 stems on the mean (farmland; 12,275 hunter-09), taking for each layer the densest of every cell the reach touches (**derived** from the maps' counts; `StemsHeldTests.TheSlotsHoldTheDensestCells` holds each map to it with six times the root of the count, 690, to spare). The drawn stems have a list of 4,096 of their own, and the range's patches put 1,612 at most in a rebuild's sphere (**measured**, every 0.5 m along them; the longest stem 1.20 m, of the 2.2 m the sphere allows). An event would name a missed contact after it was missed; the bound has none. The 4,096 were not enough in the game as it is: of farmland's 790,408 cells with stems, 5,549 are dense enough to fill them for a drone down in them (**derived**), and a drone let go into the densest one filled them and met only the stems from the south (**measured**).
- **So it is pure by construction.** Between two rebuilds the scan finds every stem it could find from a rebuild at that step, in the field's own order, and one it does not make active writes nothing. What stays **measured, not proven**, as in decision 17: that a layer's tables are the same whichever square meets the layer first.
- **The proof kept** (`StemsHeldTests`; every step's record, the groups' pushes and the active stems hashed): each flight as built, rebuilt every step, at half the refresh, taken 1, 4 and 16 steps after the pose it was built for, and 0.05 and 0.3 m wider and lower. A late one is built from half the refresh on, and the cache before it is used only while it holds: past that the step rebuilds, as an off-thread builder's step must.
  - 2.13's twelve flights: the same bits in every one, and the same as model 133's cache.
  - Constructed misses, each the same bits however the cache is moved, and each different with the switch off: a drawn stem's and a field stem's top within their half thickness under the lowest leg; a stem lodged toward a far corner of the parts with the drone level, rolled 35°, pitched 50° and yawing into it; the densest cell; and ground met from where there is none. With the switch off fewer stems are on the parts in 1 and 2 steps (the tops under the leg), in 8 to 61 of 120 (the lodged ones), in 243 of 500 (the densest cell) and in 114 of 120 (the ground's edge).
  - Six drones thrown tumbling into a lodged field and six into the range's drawn stems: the same bits. A miss is rare: of 480 thrown into lodged fields, model 133's cache missed a stem in none (**measured**).
  - The cache against the rules themselves: at 150 random poses on each of farmland and the test range, every stem of a cache 0.3 m wider that the rules allow is in it (37,618 and 11,502 stems).
  - Deliberate breaks, each failing one or more of these: no half thickness (the field's; a drawn stem's), model 133's reach, the reach's growth not read, the corner without the scan's reach, 4,096 slots, the drop at twice the refresh, the ground not read, the drawn stems' old sphere. A layer looked at to its tallest top only is caught by one stem set for it: farmland's at (747.168, 938.670), 0.6933 m long over its layer's top of 0.6705 m, leaning 175.4 mm across where that top's reach is 173.5 mm. No pose flown at random had one.
- **The cost** (**measured** 2026-12-25 on a shared machine, AC, Balanced, 21 % of its 16 logical processors busy, two other suites running; six alternating pairs a flight, the median of the per-pair ratios and their range: ratios, no verdict). In flight the reach is the disc's rim as before, so the cache holds the same stems:

  | Flight | Stems kept a rebuild | A rebuild's time | Stems scanned a step | The scan's time |
  |---|---|---|---|---|
  | plough in the dense cell, 2 m/s | 1,038 to 1,041 | × 1.00 (0.78 to 1.34), about 220 µs | 1,045 to 1,049 | × 1.02 (0.75 to 1.29), about 45 µs |
  | the same, 5 m/s | 871 to 872 | × 1.05 (0.63 to 4.77) | 880 to 881 | × 1.03 (0.97 to 1.77) |
  | creep in it | 1,395 to 1,384 | × 1.00 (0.76 to 1.49), about 440 µs | 1,251 to 1,239 | × 1.07 (0.82 to 1.47), about 95 µs |
  | landing in it, the props stopping | 813 to 860 | × 1.04 (0.77 to 1.17) | 646 to 708 | × 1.05 (0.88 to 1.30) |
  | 2 m over it at 6 m/s | 1 | × 0.98 (0.81 to 1.10) | 2 | × 0.99 (0.84 to 1.05) |

  The rebuilds are as many as before in each. The scan's reach costs 0.1 to 0.3 µs a step near the ground. On the heavy case's start (`flightbench --contact-cost 2 1`, base and head in turn, three pairs) the stems' phase is × 0.88, 0.94 and 0.98, with the same record hashes and 0 B. With the props at rest the reach is 12.5 cm more, and a drone lying level in the dense cell holds 2,260 stems where it held 1,614 (× 1.40); in the farmland's densest cell 5,467 where the 4,096 slots were full. The slots add 2.5 MB a flight, and the drawn stems' list 0.5 MB.
- **What is left to 2.13's rebuild off the step's path:** its own unit. It may now build for a predicted pose and take it at a fixed step, and `Holds` is its check.

## Risks / Trade-offs

- [The gains are guesses, and the warm line may be missed] → The gate reports the measured distance to both lines. Decision 3 says what a phone does then; no result is changed to reach it.
- [.NET's figures are not the player's] → The bar is read in simbench, and QA sets its final figures from the first run.
- [A memo returns a stale answer] → Its key is the exact bits of its inputs; a differential test flies it on and off; the local logs replay.
- [With checks off, a bug in the hot loops corrupts memory in the player] → 2.16 touches the measured loops only; the tools keep every check; the goldens run in simbench.
- [Master lengthens the build that gate R1 just shortened] → 2.15 measures both, and the decision weighs them.
- [Three step-time A/Bs at once disturb each other] → Interleaved runs only, with the machine's load printed.
- [Bit-identical proofs reach only what the goldens fly] → The heavy bench is public, and the newest local flight logs are replayed in every proof.
- [The rain-session A/B finds nothing] → Gate R2 then promises margin, not a cure; the host block names the machine's state in every later log.
- [Feature work lands in the same files] → The order above; units on shared files rebase as features land.

## Open Questions

- The bar's final figures and the share of steps it covers: QA's, from simbench's first run. It does not change the tasks.
- 2.13 did not go past its first step (decision 17). The cache's gaps are closed (decision 18, 2.56), so the rebuild off the step's path, by decision 10's protocol, can be its own unit.
