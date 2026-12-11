# Proposal: w27-pilot-flight

Tier: Complex (D-033). Owners: physics-engineer, game-developer. Reviewer: qa-engineer. Requirements: PHB-03, PHY-13a, PHY-14, PHY-19, PHY-26, INP-03, DRN-03. Decisions: D-171, D-172, D-173.

The pilot flew the model-113 build on 2026-12-11 and reported seven things (ledger P47–P54, `docs/reviews/physics-ledger.md` §1.7). Each was measured first, by its own diagnosis:
- `docs/reviews/w27-liftoff-yaw.md`
- `docs/reviews/w27-gusts.md`
- `docs/reviews/w27-prop-damage.md`
- `docs/reviews/w27-tether-abrasion.md`
- `docs/reference-notes/heavy-quad-propulsion.md`

## Why

- **Lift-off at 60+ % of stick.** The sim's plant hovers at 49.8 % of mixer at 1.7 kg. The heavy 10-inch class hovers at 43–46 %, and at 32–36 % at the pilot's usual load (D-171).
- **Yaw is slow.** The player flies the builder's yaw P45 / I30; the pilot flies P120 / I80. Calibrate sets 11 of the profile's settings (D-173).
- **A thunderstorm can start calm.** About one start in ten begins in a lull (D-172).
- **Gusts lack their jolts and pass too fast near the ground.** Two laws are missing from the wind field (`w27-gusts.md` designs 1 and 2).
- **Grinding props and broken blades are too forgiving.** Grinding and blade-loss laws are added from the prop-damage diagnosis's designs, once that diagnosis lands.
- **The fiber wears through when the drone stands near hover at a dry spawn.** The abrasion law is judged against its sources by the tether diagnosis.

## What Changes

- **The plant:** re-pinned on the heavy class's measured benches, reusing `w26-aero-validation` 1.1–1.4, 1.7 and 1.8. The hover is judged against the class's tables at each cargo, and the lift-off against the pilot's 20–35 % of stick.
- **The storm chain's read** starts where a burst holds.
- **The player's default yaw** is the 4UMA's PIDs. Calibrate gains the PIDs, the idle, TPA, feedforward, the deadbands and RC smoothing. The settings file moves to format 4.
- **The wind field:**
  - advects each height's eddies at that height's own mean wind;
  - gains an intermittency cascade that keeps the variance.
- **Grinding, blade loss and the standing line's abrasion:** follow their diagnoses' designs (tasks 1.6–1.8, written when each lands).

Every physics change takes a new model number, and every golden it moves is audited case by case.

## Non-goals

- A bigger airframe (the pilot: "keep 10").
- Roll and pitch PIDs (D-165, D-166 stand).
- Any gain raised to taste.

## Capabilities

### New Capabilities
- `pilot-flight-w27`: the class's lift-off, the storm's start, the player's yaw and Calibrate's profile, and the gusts' two laws.
