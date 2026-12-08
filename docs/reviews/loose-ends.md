# Loose-end inventory (w26, close the physics)

Step 0 of the close-the-physics scope: every loose end in the sim core and its physics tables, one row an item, each to end in exactly one resolution (validated, derived, negligible by numbers, wired and flown, declared known-wrong). The rows are in two parts:

- [part A](loose-ends/part-a.md): `Runtime/{Flight,Control,Log,Math,Data}` and `drone.json` (rows LA-001…LA-123).
- [part B](loose-ends/part-b.md): `Runtime/{Contact,Wind,World,Tether}`, `tether.json`, `surfaces.json`, `physics_materials.json` (rows LB-001…LB-162).

Base `8d12d47e`, physics model 112. Nothing was built or run for the sweep (D-152: the CPU was busy), so every "negligible" figure is a hand estimate its D-entry must confirm, and every test was found by name. A claim repeated on several lines is one row.

## Counts (before any resolution)

| Marker | A | B | Total |
|---|---|---|---|
| assumed | 66 | 83 | 149 |
| known-wrong switch (or a kept older law) | 32 | 39 | 71 |
| never acts (computed, read or logged only) | 9 | 17 | 26 |
| left out | 6 | 5 | 11 |
| recalled | 1 | 10 | 11 |
| not modelled | 4 | 4 | 8 |
| off by default | 2 | 1 | 3 |
| unmarked (found by tracing) | 0 | 3 | 3 |
| owed | 2 | 0 | 2 |
| not flown | 1 | 0 | 1 |
| **rows** | **123** | **162** | **285** |

| Feel impact | A | B | Total |
|---|---|---|---|
| H | 16 | 22 | 38 |
| M | 35 | 50 | 85 |
| L | 72 | 90 | 162 |

| Proposed resolution | A | B | Total |
|---|---|---|---|
| validated | 36 | 55 | 91 |
| negligible by numbers | 28 | 43 | 71 |
| declared known-wrong | 34 | 41 | 75 |
| derived | 16 | 13 | 29 |
| wired and flown | 9 | 10 | 19 |

Resolved so far: **0 of 285.**

## Where the H rows are worked

| Change | H rows |
|---|---|
| `w26-pid-wobble` (the PID wobble and the gyro, B4) | LA-010 (the gyro has no sensor), LA-005 (one arm plate assumed twice; the arm's mode about 48 Hz), LA-012 (the arm's damping) |
| `w26-contact-step` (B1) | LA-006, LA-007, LA-009, LB-001, LB-002, LB-003, LB-004, LB-015, LB-016, LB-017, LB-018 |
| `w26-air-and-battery` (B2, B3, B5) | LA-004 (the packs' OCV − I·R) |
| `w26-aero-validation` (Area A) | A1/A2: LA-001, LA-002 · A3: LA-008 · A5: LA-016 · A6: LA-013, LA-014 · A8: LA-015 · A9: LA-011 · A10: LB-008, LB-009, LB-010, LB-011, LB-012, LB-013, LB-014 |
| not yet assigned | grass stems: LB-005, LB-006, LB-019 · the fiber: LB-007, LB-020, LB-021, LB-022 |

## Calls made from the sweep

- **Proofs fly the pilot's drone.** About 40 test files fly the skid drone (`drone_skids.json`, LB-076, LB-150). Every B1 proof flies the pilot's drone (its four tips, and the rails with the legs off); the skid drone stays only as a declared fixture for the skid machinery's own tests.
- **The reach proof gets its hole closed.** `SessionTests.TheFlightFliesTheGoldensEffects` skips the contacts, the wind and the rain, so ContactSpec's switches are unreachable only by reading; the test is extended (`w26-contact-step`).
- **Cut across the rows** (part A's and part B's notes): a random term with no statistical test (LA-048); switches outside the log header (LA-107, LA-115, LA-116); signals computed for the feed that nothing reads (LA-036, LA-050); the ESC's low-rpm protection logged, never applied (LA-038); stale wording for plastic legs (LA-024, LA-025, LA-030, `LegDamage.cs`, `physics_materials.json`); two retiring tether switches that never failed a target (QA units 2.04–2.06); the ledger stale in at least five places.
