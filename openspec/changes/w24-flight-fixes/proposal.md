# Proposal: w24-flight-fixes

Tier: Complex (D-033). Requirements: PHY-03, PHY-24, DRN-03, APP-04, INP-02, INP-04, FEED-13, LOG-01, LOG-02. Decisions: D-148 (D-086, D-117, D-144, D-147).

## Why

The pilot flew the w23 build (model 110) on 2026-12-03 and reported five faults (quoted in D-148). Four analyses (local, `.claude/w24/analysis-*.md`) found the causes in the 20 flights' logs, replayed bit for bit:
- **Falling right after R (item 1) and the forward tilt (item 2), one root:** the start's set-down (`ContactModel.SetDown`, model 106) balances the drone on its four tips only, with an unguarded Newton solve. In the storm's saturated sod the tips sink 43–66 mm while the canister's nozzle hangs 42.7 mm over them: the nozzle starts inside the ground and kicks the drone nose-down (14 of 22 starts broke legs, crashed, started wild or threw; 64 % again over 450 fresh seeds; Sunny 0 of 150).
- **The forward tilt's two other causes:** the model's canister hangs 38 mm over the tips where photo W shows 65 ± 14 mm, so even a right start rests on the nozzle; and the nominal centre of mass sits 6.6 mm ahead of the rotors' centre (D-086's balance never built), so the per-flight draw is nose-heavy in 99.65 % of flights.
- **The huge drop (item 3):** a flooding raindrop's sheet is held and gathered on the lens's axis like a pinned drop; a sheet is a film and on a vertical lens runs to its lower line. The drawing's size is right.
- **Restart from the radio (items 4 and 5):** no switch was ever bound (the pilot's calibration predates the feature, and the bind is a hidden, tap-proof button); the "ended by the pilot" screens were two restarts that threw in the fiber's launch from a runaway start pose.

## What Changes
- The start is a rest state (model 111); the fiber's launch never throws.
- The canister as photo W shows it; the nominal centre of mass on the rotors' centre; the per-flight balance draw going any way.
- The lens's sheet runs as a film; the coat's measured hold factors; the optics' wording.
- Restart: a visible binding row in Calibrate, the switch read on every radio report, Restart on the summary, a failed start shown and survivable.

## Non-goals
- Any soil, hold, stiffness or drying number tuned.
- New randomness beyond D-086's (the pilot judges whether the tilt is tangible enough at the build).

## Capabilities
### New Capabilities
- `flight-fixes`: the start at rest, the build's balance, the lens's sheets, restart from anywhere.
### Modified Capabilities
- None in the main specs.
