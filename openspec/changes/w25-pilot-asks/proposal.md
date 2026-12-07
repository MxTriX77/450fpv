# Proposal: w25-pilot-asks

Tier: 1.1 Complex, 1.2 and 1.3 Standard (D-033). Requirements: APP-03, INP-03, PHY-05, DRN-03, LOG-01. Decisions: D-149, D-150, D-151 (D-076, D-125, D-128).

## Why

The pilot, 2026-12-07, before the next build: the cargo they fly is 0.8–3 kg, with the drone's own weight (about 3.8 kg) shown apart from it (D-149); the default rates a tad swifter and the throttle lifting off at about 35 % stick (D-150); and under a house's floor, with the bottle against it, rolling a side's props up to the floor does nothing: no grind, shake, crash or blade damage (D-151).

## What Changes
- A blade that reaches a floor overhead strikes it, as on a wall; the cause found in the pilot's flights first.
- The setup's cargo 0.8–3.0 kg, a label with the drone's own weight; the margin at 3 kg computed.
- Default rates roll and pitch 50 / 250 °/s, yaw 90 / 300 °/s; the throttle curve set so liftoff comes at about 35 % stick with 2 kg; a saved file holding past defaults follows.

## Non-goals
- Any change to the drone's mass, thrust or the bottle (D-128).
- Rates or throttle the pilot changed in the app.

## Capabilities
### New Capabilities
- `pilot-asks`: blades strike overhead, the cargo range and the drone's weight, swifter rates and an earlier liftoff.
### Modified Capabilities
- None in the main specs.
