# Proposal: w23-storm-and-rain

Tier: Complex (D-033). Requirements: FEED-13, VIS-03, D-021, D-126, D-144, D-145, D-146.

## Why

The pilot flew the rain build (w21) on 2026-12-02 and reported three things (D-144, D-145, D-146, quoted in full there):
- The drops on the lens work and their blur is wanted, but they are never washed off by the air at speed or by sharp yaws and rolls; the camera's lens is vertical (0° uptilt), so how often drops reach it and splatter on it must follow from that.
- The rain is not visible in the air in front of the camera.
- Then, on the lens: "it's okay that some drops are harder to wash out. because they are smaller maybe, or because of other physic related aspects. and obviously, on the new weather mode we have those drops more often, because the rain is more severe as well as the wind conditions." So drops that the physics holds (small ones, by their size against the shear, or any other computed cause) stay, and the storm wets the lens more often by its rate and its wind.
- Severe rain becomes the Severe thunderstorm: everything Severe rain has, plus a stronger, gustier wind that is realistic, within the pilot's bounds (mean +3 m/s, gusts up to 7 m/s, bursts, lulls, half-strength spells, shifts of direction).

The work lands on the build branch as it stands after the refactor's first merges (the log header pin, the phase timer, the layering, the settings store), and is checked there.

## What Changes

- **The lens's water at speed** (physics, engine-free, drawn only): the air's shear at a vertical lens and the force in the lens's frame against each drop's adhesion, found where the model holds drops that the physics would drive off; drop impacts on the glass (spreading, splashing into smaller drops, rebound) from published drop-impact physics; arrivals on a vertical lens at the camera's 0° uptilt. The lens still never feeds back into the flight.
- **Rain in the air** (look): the falling drops in front of the camera drawn from the flight's rain (rate, drop spectrum) and wind, each drop's look from its size, distance, speed relative to the camera, the exposure and the light, by a published rain-rendering method; through the feed.
- **The Severe thunderstorm** (physics): the third rain choice keeps Severe rain's rain and adds a storm's wind on top of the chosen wind, its gusts' strength, timing, lulls and turns from published thunderstorm wind records inside the pilot's bounds; seeded, logged and replayable; a new model number.
- **The setup** shows "Severe thunderstorm"; saved setups and logs that say "SevereRain" still read.

## Non-goals

- Lightning, thunder, hail, ground splashes and puddle ripples.
- Any change to a flight without the storm: its goldens byte for byte (the lens and the rain in the air are drawn only).

## Capabilities

### New Capabilities
- `storm-and-rain`: the lens's water at speed and its impacts, rain in the air, and the Severe thunderstorm's wind.

### Modified Capabilities
- None in the main specs (w21's `rain-on-camera` is not archived yet; this change builds on it).
