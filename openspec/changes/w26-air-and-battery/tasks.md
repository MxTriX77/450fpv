# Tasks

Each task is its own branch off the w26 line (`unity/physics/physics-integration-2--w26-close`) and its own PR into it (D-131, D-152). Every design number, source and proposed decision is in `design.md`; the scenarios are in `specs/air-and-battery/spec.md`.

- **Order:** 1.1 and 1.5 at once (no shared files). Then 1.2 and 1.7 at once. Then 1.3, 1.4 and 1.6 at once. Then 2.1, then 2.2.
- **Numbers:** the model, the log format, the two header tags and the decisions are `TBD`; the orchestrator assigns them as each task lands (D-072).
- **Proofs:** while the CPU is busy nothing is built or run. Each task lists the commands it owes; it is ticked when they have run and their output is pasted in its PR.
- **Shared with the two other w26 designs** (`w26-pid-wobble`, `w26-contact-step`), so one change at a time on them:
  - `Runtime/Log/LogHeader.cs`, `LogFormat.cs`, `FlightLogReader.cs`, `FlightReplay.cs` (1.1, 1.2): a header entry each, and 1.2's 48 bytes of record;
  - `Runtime/Flight/FlightCore.cs` (1.1, 1.2): the setup's fields and the constructor only, not `Advance` or `Propel`'s gyro path;
  - `Runtime/Flight/Propulsion.cs` (1.1, 1.2): the constructor, and the bus's source lines 1051–1054 and 1172–1178 only, not the ESC or the motor loop;
  - `Runtime/Flight/FlightState.cs` (1.2) and `tools/flightbench/Program.cs` (1.4): append only;
  - `assets-src/drone/drone.json` (1.2, 1.3): the `packs` block only.
- **Every hand-calculation script** prints the literals its test asserts; a test never computes its expected value from the constant under test (TST-06).

## 1. Build

- [ ] 1.1 [physics-engineer] **The air's state and its reach** (B2; design 1; `D-TBD-a`, `D-TBD-b`). Opus, Complex.
  - **New:** `Runtime/Flight/Air.cs`: the air's spec (temperature °C, elevation m, humidity; the reference by default) and its state (the ratios of design 1.2, the temperature's difference from 15 °C, the pressure, the density at 1.225), every constant labelled with its source as design 1.2's table has it.
  - **`Runtime/Flight/FlightCore.cs`:** `FlightSetup.Air` (null: untouched); the constructor makes the state and applies it to its own copies before it builds anything: `AirDensity` × σ on the vortex ring's, the ground effect's, the wake's, the flapping's, the interference's and the aero's copies (`:364–369`, `:408–419`); a clone of the contact spec with the legs' `AirDensity` × σ, `AirTemperature` = t, `AirViscosity` × ν's ratio, `AirConductivity` × μ's ratio (`:452–455`); the derived tether table to the line and the stems (`:479`, `:501`); σ to the rain (`:384`) and to the propulsion (`:419`); the rain's guard below 0 °C; a public `Air`.
  - **`Runtime/Flight/Propulsion.cs`:** the constructor takes σ (1 by default): `_kT`, `_kQ`, `_hPerSpeed` × σ (`:317–320`); the static C_T at `:383` from the unscaled pair.
  - **`Runtime/Wind/Rain.cs`:** `RainField` takes σ; `FallSpeed` × Exp(−0.4·Log σ) (`:150`), the water content following.
  - **`Runtime/Tether/TetherTable.cs`:** `WithAir(densityRatio, kinematicRatio)`: a copy whose `fiber.air_density_kg_m3` and `fiber.air_kinematic_viscosity_m2_s` are the file's times the ratios, the hash the file's. Check that every reader gets it: `FiberLine`, `RotorAir`, `PropStems`, `PartStems`.
  - **`Runtime/Contact/MotorHealth.cs`:** the two zeros of design 1.4: `SetWinding` gets R_w(T_w) − R_w(15 °C) (`:123`, `:278`; `_rwa` stays the heat equation's), and the Kt factor counts from 15 °C (`:277`). Both today's bits at 15 °C.
  - **`Runtime/Log/LogHeader.cs`, `FlightLogReader.cs`, `FlightReplay.cs`:** the air's entry (tag `TBD`), written only when `Air` is set; `SetupFieldsLogged` gains `Air`; the dump's line of design 1.8.
  - **Tests, new:** `Tests/AirScenario.cs` (the hover and the full-command flights of design 1.7, for the tests and the bench), `Tests/AirTests.cs`: `TheReferenceAirIsExactlyOne`, `DensityFollowsTheGasLaw`, `ViscosityFollowsSutherland`, `AFlightAtTheReferenceAirKeepsItsBits`, `TheHoverFollowsTheDensity`, `TheHoverCommandMovesByTheComputedAmount`, `FullCommandGainsLessThanTheDensity`, `TheUnscaledTablesFail` (the known-wrong: the propulsion built with σ = 1 in a Frost flight), `TheRingFormsAtTheThinAirsRate`, `TheBodysDragFollowsTheDensity`, `TheLineReadsTheFlightsAir`, `TheDropsFallFasterInThinAir`, `RainNeedsLiquidWater`, `AColdMotorIsAColdMotor`, `TheHeaderCarriesTheAir`, `AnAirAllocatesNothing`. **Edited:** `Tests/FlightLogTests.cs` (the setup's fields list, `:919–920`).
  - **Hand calculation, new:** `tools/flightbench/handcalc/air.py`: design 1.2's and 1.7's tables from `drone.json`, for the pack as it is and for a stiff supply.
  - **Owed:** `dotnet test tools/simtests -c Release --filter "FullyQualifiedName~AirTests"`; `dotnet test tools/simtests -c Release` (no pin moves); `dotnet run -c Release --project tools/flightbench -- --golden` (identical); `dotnet run -c Release --project tools/worldbench -- --golden`; `python tools/flightbench/handcalc/air.py`; the replay of a Frost log; `python tools/hygiene/precommit.py --tree HEAD`.

- [ ] 1.2 [physics-engineer] **The cell's circuit and the pack's temperature** (B3; design 2.3, 2.5, 2.6, 2.9; `D-TBD-c`). Opus, Complex. After 1.1.
  - **New:** `Runtime/Flight/Battery.cs`: the cell's block (design 2.9's fields) and a pack's model: the coefficients from the charge and the temperature once a step, the source E and r for the bus, the two pairs and the charge each sub-step by backward Euler, the losses' sum, the conductance of design 2.5 (Churchill–Bernstein and Churchill–Chu as `MotorHealth` has them, the wash's share, the wrap, radiation) and the temperature once a step.
  - **`Runtime/Flight/DroneSpec.cs`:** `DronePack.Cell` (null without the block); the `cell` block's parse and checks beside the pack's (`:1506–1521`); the clone in `BuildPropulsion` (`:639–648`).
  - **`assets-src/drone/drone.json`:** each pack's `cell` block with design 2.4's provisional numbers, every value with its label and its note (the note says "provisional, task 1.3"); the `fields.packs` line.
  - **`Runtime/Flight/Propulsion.cs`:** the bus's sources from the pack's model (`:1051–1054`); the pairs, the charge and the losses after the bus (`:1172–1178`); the coefficients in `BeginStep`; the pack's step after the loops with the hubs' mean airspeed and the rotors' mean v_h. A pack without the block keeps today's lines, bit for bit.
  - **`Runtime/Flight/FlightState.cs`:** each pack's two pair voltages and its temperature. **`Runtime/Flight/FlightCore.cs`:** `FlightSetup.StartPackTemperature` (unset: the air's; `:245`), the start (`:441`), the pack's step in `Propel` beside `Field` (`:1225`).
  - **`Runtime/Log/LogFormat.cs`, `LogHeader.cs`, `FlightLogReader.cs`, `FlightReplay.cs`:** the record's 48 bytes (format `TBD`); the battery's entry (tag `TBD`) with the cell blocks and the start temperature; `SetupFieldsLogged`; the dump's and the crash report's lines of design 2.9.
  - **Tests, new:** `Tests/BatteryScenario.cs` (the punch, the cold liftoff and the long hover of design 2.7 and 2.8, with the two known-wrong packs), `Tests/CellModelTests.cs`: `AStepSagsAtOnceThenWithALag`, `TheRowsTheCellIsBuiltFrom`, `EnergyIsConserved`, `ChargeIsConserved`, `TheTemperatureLawIsOneAtItsReference`, `APackWithoutTheBlockFliesModel112`. **Edited:** `Tests/BatteryTests.cs` (its three re-derived on the new pack; `APunchOutSagsWithALagAndRecovers`, `APureResistorFailsTheRecovery`, `AColdPackSagsHardAndWarms`, `AnIsothermalPackFailsIt`, `AKeptWarmPackHolds`, `SagCompensationFollowsTheLaggedSag`, `TheOsdsVoltsAreTheBus`), `Tests/PropulsionTests.cs` (the sag tests at `:433–453`, which assert n_s·(OCV − I·R): flown on a pack without the block, or re-derived), `Tests/FlightLogTests.cs`.
  - **Hand calculation, new:** `tools/flightbench/handcalc/cell_model.py`: design 2.7's table and the tests' literals from the file's block.
  - **Owed:** `dotnet test tools/simtests -c Release --filter "FullyQualifiedName~CellModelTests|FullyQualifiedName~BatteryTests"`; `dotnet test tools/simtests -c Release` (the powered pins move: listed, not yet re-recorded; that is 2.1); `python tools/flightbench/handcalc/cell_model.py`; the phase timer's propulsion median with and without the block, on AC with the power mode printed; the replay of a Frost log.

- [ ] 1.3 [physics-engineer] **The cell's data: digitised, identified, validated, noted** (B3; design 2.2, 2.4, 2.10). Opus, Complex; the one task here that needs judgement on evidence. After 1.2.
  - **Read first, and cite by page, figure or table:** the data sheet's four charts themselves (S1); S5's Appendix A whole and its Figure 8; S6's pulse series; S7's method; S9's values; the sources design 1.2 and 2.4 mark *to read*. A source that cannot be read stays "to read" and its number stays labelled assumed.
  - **New:** `docs/reference-notes/battery-cell.md` (the sources, the digitised tables, the identification, the validation's table, what is assumed and why; the notes' date rule applies there: years only), `tools/flightbench/handcalc/cell_identify.py`, `tools/flightbench/handcalc/data/` (the digitised points as CSV, published data only).
  - **`assets-src/drone/drone.json`:** the `cell` block's values and notes, by design 2.4's identification set and nothing else.
  - **The validation set is held out.** If a row fails, find which input or which law is wrong and say so in the note; no identified number is moved to pass it.
  - **Design 2.10's check** on S6's 5 °C series is run and its result written in the note. If it fails, stop and hand back: the Butler–Volmer element is a decision of its own.
  - **Tests, edited:** `Tests/CellModelTests.cs` gains the held-out rows: `TheSheetsRateChart`, `TheSheetsHotEnd`, `TheColdCurveRecovers`, `AColdPulse`, `AnIsothermalCellFailsTheColdCurve`.
  - **Owed:** `python tools/flightbench/handcalc/cell_identify.py` (the identification and the validation table, pasted); `dotnet test tools/simtests -c Release --filter "FullyQualifiedName~CellModelTests"`; `python -m pytest tools`; `python tools/hygiene/precommit.py --tree HEAD`.

- [ ] 1.4 [physics-engineer] **The benches** (design 1.7, 2.8, 3.6). Opus, Standard. After 1.1, 1.2 and 1.5.
  - **New:** `tools/flightbench/AirCase.cs` (`--air`: design 1.7's table flown, beside the hand calculation), `CellCase.cs` (`--cell`: every validation row with its tolerance and PASS or FAIL, the impedance rows, the still-air sensitivity), `BatteryCase.cs` (`--battery`: design 2.8's flights, "cold against warm" and the 3 kg climb-out), `RainPropsCase.cs` (`--rain-props`: design 3.6's table). **Edited:** `tools/flightbench/Program.cs` (the four flags).
  - **Owed:** each of the four runs with its output pasted; `dotnet run -c Release --project tools/flightbench -- --bench` on AC, the power mode printed, for the step's cost.

- [ ] 1.5 [physics-engineer] **Rain on the props: the sums and the guard** (B5; design 3; `D-TBD-d`). Opus, Standard. Any time.
  - **New:** `tools/flightbench/handcalc/rain_props.py` (design 3.1–3.5's tables from `drone.json`'s blade table and `Rain.cs`'s levels, on the table's forty stations), `Tests/RainPropsScenario.cs` (the same sums in C#: the struck mass, the torque with and without the inner half's deposit by the splash law's share at each station, the thrust terms, the shot force and the film, and the storm-against-Sunny hover and cruise for the bench), `Tests/RainPropsTests.cs`: `TheDropsTorqueIsUnderOnePerCentAtEachLevelsMeanRate`, `TheDropsThrustIsUnderOnePerCent`, `TheUnevennessIsUnderATenthOfTheOwnWakes`, `NoFilmSurvivesTheBlade`, each with its literal threshold and a message that names the effect.
  - **Nothing in `Runtime/`:** the splash law's share is `LensWater`'s published formula restated in the scenario, with its citation.
  - **Owed:** `python tools/flightbench/handcalc/rain_props.py`; `dotnet test tools/simtests -c Release --filter "FullyQualifiedName~RainPropsTests"`.

- [ ] 1.6 [game-developer] **The setup's rows and the session's air** (design 1.6; `D-TBD-a`). Opus, Standard. After 1.1 for the air, 1.2 for the packs' row, 1.7 for the drawn air's two call sites.
  - **`unity/Assets/_Project/Scripts/UI/SetupScreen.cs`:** the Air row (four segments and its small line), the Elevation row (as Payload's), the Packs row (with Frost or Cold only), Frost's Rain row, exactly as design 1.6's table says.
  - **`unity/Assets/_Project/Scripts/App/Session/FlightChoices.cs`:** the three choices, `Check`, and `SetupStore`'s `air`, `elevation_m` and `packs_warm` (a file without them loads with the defaults and no error).
  - **`unity/Assets/_Project/Scripts/App/Session/FlightSession.cs`:** `SessionSetup.Build` sets `FlightSetup.Air` and `StartPackTemperature` from the choices (design 1.6's mapping).
  - **`unity/Assets/_Project/Scripts/App/LensView.cs`, `App/Plants/FarmlandPlants.cs`:** pass the flight's air (1.7's parameter; the flight's own tether table for the plants).
  - **Tests (EditMode):** the session's tests gain the three choices in their list of the flight's own choices; `TheDefaultSetupIsTheReferenceFlight`; the store's round trip and an old file; `FrostHasNoRain`; the row's line at Frost and at 1500 m.
  - **Owed:** `& $env:UNITY -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile - | Out-Host`; a capture of the setup screen at Mild, Frost and Hot at 1500 m.

- [ ] 1.7 [physics-engineer] **The drawn air: the lens and the plants** (design 1.4's last paragraph). Opus, Standard. After 1.1.
  - **`Runtime/Wind/LensWater.cs`:** an optional air (the reference by default): the density, the air's viscosity, the temperature, the vapour's diffusivity, water's viscosity and surface tension and the mean free path by design 1.4's ratios, each law read and cited, each exactly 1 at 15 °C. The humidity stays the lens's.
  - **`Runtime/Wind/PlantWash.cs`:** its two constants (`:40`, `:220`) by the same ratios.
  - **Tests, edited:** `Tests/LensWaterTests.cs` (the reference air keeps every number; a 5 °C rain's drop slides slower and a 30 °C rain's faster, by the hand calculation), `Tests/PlantWashTests.cs`. **Hand calculation:** `tools/flightbench/handcalc/lens_water.py` gains the two temperatures.
  - **Owed:** `dotnet test tools/simtests -c Release --filter "FullyQualifiedName~LensWaterTests|FullyQualifiedName~PlantWashTests"`; `dotnet run -c Release --project tools/flightbench -- --lens`; `dotnet run -c Release --project tools/flightbench -- --golden` (identical: the lens never reaches the flight).

## 2. Close

- [ ] 2.1 [physics-engineer] **The goldens, re-recorded and audited case by case** (TST-02). After 1.2 and 1.3; 1.1, 1.5 and 1.7 move none.
  - Every powered golden and header pin that 1.2 and 1.3 move is listed with its cause in `openspec/changes/w26-air-and-battery/golden-audit.md`: for each, the flight flown again on a pack without the cell block equals its model-112 pin bit for bit, so the pack is the only cause; the unpowered goldens (the free body, the contacts at rest) do not move.
  - **Owed:** `dotnet test tools/simtests -c Release`; `dotnet run -c Release --project tools/flightbench -- --golden`; `dotnet run -c Release --project tools/worldbench -- --golden`; `openspec validate w26-air-and-battery --strict`.

- [ ] 2.2 [qa-engineer] **Review** against the spec's scenarios: each scenario's test mutated to prove it can fail (TST-06), the three known-wrongs failing, the validation set untouched by the identification (the note's two lists against the script), the golden audit, the step's cost on AC, the hygiene scan, and the four benches' output read.
