# Proposal: w26-air-and-battery

Tier: Complex (D-033). Owner: physics-engineer. Reviewers: qa-engineer (the scenarios, the golden audits), game-developer (the setup's rows). Requirements: PHB-03, PHY-11, PHY-17, PHY-24, PRD-04, APP-03, APP-05, OSD-03, LOG-01, LOG-02, LOG-03, PLT-04, TST-02, TST-03, TST-06. VISION §2 (the physics is the product) and §3 (the settings stay few). Decisions: D-152 (the w26 scope's own line), D-024, D-066, D-072, D-149; proposed here as `D-175`, `D-176`, `D-TBD-c` and `D-TBD-d` (design §5).

The scope is the pilot's "close the physics" prompt, areas B2 (temperature and altitude), B3 (battery) and B5 (rain on the props). Design only: nothing was built or run.

## Why

- **The air is one number.** Its density, viscosity and temperature are fixed in two data files and a dozen constants (design 1.1's twelve rows), and the rotors' thrust and torque are not scaled by the density at all, so a flight at −15 °C or at 1500 m is the same flight. The inventory's row for the prop (LA-001) and the six `AirDensity` fields name it.
- **The pack is a resistor.** Each pack is OCV(SoC) − I·R with an assumed 12 mΩ and an assumed curve (LA-004, LA-117). A punch-out sags at once and recovers at once, a cold pack is a warm pack, and the 3 kg climb-out margin is the same in frost as in summer.
- **Rain stops at the body.** Nothing of the rain acts on the rotors, and nobody has computed whether anything should.

## What Changes

- **The air is the flight's** (B2). Air temperature, field elevation and humidity are in the setup and the log header. Density follows the ideal-gas law with humidity, viscosity Sutherland's law, both as ratios to the reference air (15 °C, sea level, dry), so the reference flight keeps every bit. The ratio reaches the rotors' tables, v_h in the ring, the ground effect, the wake and the interference, the H-force, the flapping, the body's and the loose pieces' drag, the line's drag and wash, the drops' fall speed and the motors' convection and cold resistance and flux. The setup gains two rows, the season (four presets, no places) and the elevation, and in the cold a third: whether the packs were kept warm.
- **The pack is an equivalent circuit with a temperature** (B3). Per cell an open-circuit voltage, a series resistance and two RC pairs, each by state of charge and temperature, built from the Molicel P50B's data sheet and same-class published pulse data; a cell temperature per pack, heated by the circuit's losses and the entropic heat and cooled by the air at the drone's airspeed and the rotors' wash, starting at the air's temperature or kept warm. The controller's sag compensation and the OSD read the same bus voltage as today, now with its lag. Every powered golden moves and is audited.
- **Rain on the props is computed and written off** (B5). The drops' momentum torque is 0.5–0.75 % of a rotor's torque at the Severe thunderstorm's mean rate (the one close call: about 1 % at its top rate), no water film survives the blade's 8400 g, and the published heavy-rain airfoil losses are at 8–22 times the sim's heaviest water content. A guard test keeps the numbers under their thresholds and a bench prints the storm's throttle and current difference with the props' share beside it.

## Non-goals

- Snow, icing, frozen ground, cold blades or a cold fiber: the cold reaches the air, the motors and the packs only (design §6 lists what is left).
- The prop itself (LA-001, LA-002: area A1 and A2 of the scope) and the body's drag coefficient (LA-008).
- A battery management system, cell-to-cell spread or ageing.
- Any wind statistic: the levels stay the pilot's categories at every air.
- Fitting anything to the pilot's footage.

## Capabilities

### New Capabilities
- `air-and-battery`: the flight's air and its reach, the pack's circuit and temperature, and the rain on the props' verdict.

### Modified Capabilities
- None in the main specs. `docs/requirements.md` PRD-04 and APP-03 gain the air's rows with `D-175` (the orchestrator's edit, at the merge).
