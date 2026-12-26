# 450fpv

> **Two codebases, one repo.** This is the **Unity** codebase (branch `unity/main`). The first, Godot attempt is frozen on [`main`](https://github.com/MxTriX77/450fpv/tree/main) (tag `godot-final`). See [docs/repository.md](docs/repository.md).

A **heavy fiber-optic cargo FPV simulator** in Unity: one 10-inch drone ("Svinoriz 10 Opto"), flown in acro through an analog PAL goggles feed, over 1 × 1 km of fields, tree belts and a ruined village.

Its point is the physics. **Every force comes from a named law with a published source or a measurement, and nothing is tuned to feel right.** The manifesto is [VISION.md](VISION.md).

## The physics

A 1 kHz fixed step, engine-free and deterministic: any flight replays bit for bit from its log.

### The air at the rotors

| What | How it is modelled | Source |
|---|---|---|
| Thrust and torque | Bench tables of this prop on this motor, read on the advance ratio at equal Reynolds number. Not `k·ω²` | maker's bench rows; UIUC Propeller Database vol. 2 |
| Vortex ring state | A state of each rotor with entry and exit, scaled by its induced velocity at its present thrust, so a heavy drone on low throttle falls into it sooner. Inside, thrust drops and wanders, each rotor apart | Johnson 2005; Shetty & Selig 2011 |
| Rotor on rotor | Each rotor's skewed wake as a vortex cylinder: downwash on the rotors behind it, upwash on those beside and ahead | Coleman et al. 1945; Castles & De Leeuw 1954 |
| Ground and ceiling | Per rotor, from its own distance to the surface, fading with airspeed | Cheeseman & Bennett 1955; Hsiao & Chirarattananon 2019 |
| Blade flapping | The blade's first flap mode, driven by the inflow's gradient across the disc; its moments reach the hub | Pitt & Peters 1981; Bramwell |
| A hover that is never still | Each rotor's own wake wanders, and the inflow through its disc with it | Glauert's momentum theory; Leishman |
| A damaged prop | Blade-element momentum theory on what is left of each blade | Leishman 2006 |
| The airframe | Drag by silhouette, the spool's own drag where it hangs; the arms, the cargo and the spool as small elastic modes | Euler–Bernoulli; Rayleigh |

### The wind

| What | How | Source |
|---|---|---|
| The boundary layer | A log profile over the landscape's roughness; von Kármán turbulence whose scales grow with height | Davenport–Wieringa; MIL-HDBK-1797; Kaimal et al. 1972 |
| Gusts | Intermittent, by a lognormal cascade | Kolmogorov 1962 |
| Hills | Faster over the crests, sheltered in the lee | Jackson & Hunt 1975; Kaimal & Finnigan 1994 |
| Tree belts and crops | The flow inside and above a canopy; the drawn plants bend in the same air | Raupach 1994; Inoue 1963; Cionco 1965 |
| Rain | Drops by their measured sizes and fall speeds; water on the airframe and on the lens | Marshall & Palmer 1948; Atlas et al. 1973 |

### Power, damage, ground and fiber

- **Battery:** an equivalent circuit per cell with temperature, so the pack sags and warms as a real one.
- **ESC and controller:** the ESC behaves as its firmware does (a lost run, the restart tries, the current limits: Bluejay / BLHeli_S sources), under a Betaflight-4.5 loop with the pilot's rates and the gyro chip's own filters.
- **Props that break:** each blade is a beam with its chord, thickness and angle along the span. A stone, a wall, a branch or a stalk bends it, folds it, cuts it back or breaks it, and the rotor pays the work. A crash creates no energy.
- **Motors that fail:** windings heat, dirt gets into the gap, a blow bends the shaft (a mass on a spring with a plastic hinge: Harris & Piersol's shock spectrum), bearings dent and wear (their life by ISO 281).
- **Ground:** soil that takes a leg in (Bekker 1969), legs that set, buckle and break (Timoshenko & Gere), slopes, grass and straw with real stems.
- **The fiber:** paid out from the spool as a chain with its air drag and capstan friction; it lies over the ground, snags, and is cut by a blade, by tension, by a bend or by wear.

Every number in the code is labelled measured, published, derived or assumed. The [physics ledger](docs/reviews/physics-ledger.md) lists everything the pilot has said about how the drone behaves, each with its status and the test that proves it.

## Against other simulators

- **FPV games** (Liftoff, VelociDrone, DRL Simulator, Uncrashed, TRYP FPV) are built for 5-inch racing and freestyle. Liftoff documents its model best: thrust from a lab-test database, ground effect, drag by projected area, battery sag, a simulated flight controller and wind that flows over the terrain ([its own description](https://www.liftoff-game.com/liftoff-simulations)). The others publish no model.
- **Research simulators** (RotorS, AirSim, Flightmare) take a rotor's thrust as proportional to its speed squared, with a simple drag, in their papers. NeuroBEM (Bauersfeld et al. 2021) adds blade-element theory and a learned correction: the most accurate published model of a racing quad in free flight that we know of, and it stops at free flight.

What none of them describe in their public material, and this one has:

- vortex ring state as a state of each rotor, and each rotor's wake on the others
- blade flapping, and a hover that is never still
- an ESC that behaves as its firmware, with motors that heat, foul and bend their shafts
- props as beams that bend, fold and break on what they hit, and fly on with what is left
- wind built from published boundary-layer meteorology: a height profile, measured spectra, hills, canopy flow in tree belts
- soil, stems and legs with their own mechanics, and the fiber as a physical line
- bit-for-bit replay of every flight from its log

What they have and this does not: many drones, tracks, tuning and multiplayer. This is one drone, done deep.

## Where it stands (2026-12-26)

- **Playable:** Play opens two maps (House, a test range; Village, the 1 × 1 km world), then the setup (cargo weight, legs, time of day, wind, rain, start point), the flight through the feed with its OSD, and a summary of what happened.
- **The trunk lags the game.** `unity/main` holds what is reviewed and merged. The newest physics (model 137) is on an integration branch that [tools/build_latest.json](tools/build_latest.json) names.
- **In work:** the pilot's flight feedback on prop strikes. Stones, walls and the motor shaft are in; the blade as measured and a slow blade meeting a face are in review.
- **Known to be wrong today:** upside down under throttle no motor fails by heat; a hard wall hit breaks shafts too often; a part can slide off a box's edge and pass it.

## Build and fly

**You need** Windows 11, Unity 6000.3.26f1 (Unity Hub running, for the licence), the .NET 10 SDK, PowerShell 7 and Git LFS. Python 3.14 runs the tools' tests and Blender 5.2 rebuilds the assets. Details: [docs/environment.md](docs/environment.md).

```powershell
pwsh -File tools/build_latest.ps1
```

It builds the branch `tools/build_latest.json` names into `unity\Builds\Latest\`; run `450fpv.exe` there. **Village needs asset packs that are not in this repository** (their licences forbid redistribution, D-089); without them the build stops and says so.

## Controls

The drone is flown on the radio (RadioMaster TX12): calibrate it once from the menu. A keyboard fallback exists for development.

| Key | In flight |
|---|---|
| **V** | first-person feed or chase view |
| **M** | the map, with the drone's position live; nothing pauses |
| **R** | restart the flight |
| **C** | the feed's noise, on or off |
| **X** | the stick overlay on the OSD, on or off |
| **Esc** | pause |

## How the physics is kept honest

- **Engine-free:** the sim core (`unity/Packages/com.fpv450.sim`) has no Unity references, and the .NET tools compile the same sources.
- **Deterministic:** only IEEE basic operations, seeded named random streams with every draw logged, no allocation in steady state. Randomness only ever changes a named physical parameter within its bounds, never the pose.
- **Pinned:** recorded reference flights pin each physics model, and any re-record is audited case by case.
- **Worked by hand:** each law has a hand calculation beside it, and its tests hold the code to that calculation.

```powershell
dotnet test tools/simtests -c Release                              # the sim core's tests
dotnet run -c Release --project tools/flightbench -- --golden     # the reference flights, bit for bit
dotnet run -c Release --project tools/replay -- <flight log>      # replay one flight
python -m pytest tools                                             # assets, map tools, hygiene
```

## Where things are

| Path | What it holds |
|---|---|
| `unity/` | The Unity project (URP); the game's code and scenes under `Assets/_Project/` |
| `unity/Packages/com.fpv450.sim/` | The sim core: flight, contact, wind, the fiber, the world queries, the log |
| `tools/` | The headless tools on the same sources, the map compiler, the asset generators, the OPSEC scan |
| `assets-src/` | The parameters everything is built from, the drone's spec first (`drone/drone.json`) |
| `openspec/` | The spec and task list of every change |
| `docs/` | [Requirements](docs/requirements.md), [plan](docs/plan.md), [decisions](docs/decisions.md), reviews and reference notes |

## Assets and licences

Third-party files in this repository are CC0 or CC-BY, each pinned by its SHA-256 and listed in [CREDITS.md](CREDITS.md). Nothing whose licence forbids redistribution is pushed, and nothing comes from the pilot's references. Our own assets are rebuilt from a generator and its params, never hand-edited.

## Sources

Atlas, Srivastava & Sekhon, *Rev. Geophys.* 11, 1973 · Bauersfeld et al., "NeuroBEM", RSS 2021 · Bekker, *Introduction to Terrain-Vehicle Systems*, 1969 · Bramwell, *Helicopter Dynamics* · Castles & De Leeuw, NACA Report 1184, 1954 · Cheeseman & Bennett, ARC R&M 3021, 1955 · Cionco, *J. Appl. Meteorol.* 4, 1965 · Coleman, Feingold & Stempin, NACA ARR L5E10, 1945 · Harris & Piersol, *Shock and Vibration Handbook* · Hsiao & Chirarattananon, *IEEE/ASME Trans. Mechatronics* 24(5), 2019 · Inoue, *J. Meteorol. Soc. Japan* 41, 1963 · ISO 281:2007 · Jackson & Hunt, *Q. J. R. Meteorol. Soc.* 101, 1975 · Johnson, NASA/TP-2005-213477 · Kaimal et al., *Q. J. R. Meteorol. Soc.* 98, 1972 · Kaimal & Finnigan, *Atmospheric Boundary Layer Flows*, 1994 · Kolmogorov, *J. Fluid Mech.* 13, 1962 · Leishman, *Principles of Helicopter Aerodynamics*, 2nd ed., 2006 · Marshall & Palmer, *J. Meteorol.* 5, 1948 · MIL-HDBK-1797 · Pitt & Peters, *Vertica* 5, 1981 · Raupach, *Boundary-Layer Meteorol.* 71, 1994 · Shetty & Selig, AIAA 2011-1254 · Timoshenko & Gere, *Theory of Elastic Stability* · UIUC Propeller Database, vol. 2.
