# Proposal: w22-slim-bottle

**Owners:** physics-engineer (the mass build and the contacts), asset-artist (the drawn bottle), game-developer (its scale in the flight) · **Reviewers:** qa-engineer · **Requirements:** DRN-01, APP-03, REAL-03, PHY-25 · **Decisions:** D-050, D-127 · **Tier:** Standard

## Why
The pilot, 2026-12-01: with the bottle on, "props must hit", and "just make the bottle of a smaller diameter so its height is less". Under a house's floor the bottle touches first and the blades never do: D-050's bottle stands 7.8 cm over the blades at 1.5 kg (16° of lean before a blade reaches the floor).

## What Changes
- **The bottle's size:** a slim bottle of a dense filling, the same filled mass, in D-050's place (strapped rigidly, fore-aft on the upper plate's top, centred). Its length is about the same at every mass and its diameter follows the mass.
- **The mass build, the contact shapes and the body's silhouette** follow the new size: centre of mass, inertia, drag, contacts. Every golden with a payload is re-recorded and audited case by case.
- **The drawn bottle** follows the same size.

## Non-goals
- The bottle's place, the plates, the motors and the props do not move. An empty drone is unchanged, bit for bit.
- No law changes: the blades' contact laws (model 109) stand.
- A bottle lower than the blades: not possible on the upper plate, 7 mm under the prop discs.

## Impact
- `assets-src/drone/drone.json` (`payload`), the mass build's payload scaling, its contact shapes, its tests and goldens.
- `D01_bottle` (params, generator), `DroneModels.BottleScale`, the smoke test's bottle check, `docs/object-sheets/drone.md`.
