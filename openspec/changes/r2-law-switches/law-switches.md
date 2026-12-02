# Law switches and kept audits: what retires (refactor unit 1.17)

QA Engineer's list of 2026-12-02, filed in this change by the orchestrator. It is the list units 2.04, 2.05 and 2.06 work from, and it settles the list of the old-law decision (planned as D-132).

- **Base read:** the audited commit `cc81bb50` (model 109), read only. Its sim package and flightbench were the build branch's that day, and the commit has since been merged into the build branch. **Line numbers are that commit's:** `r1-measurements` 1.04 has since added lines to `FlightCore.cs`, `FiberLine.cs` and `PropStrikes.cs`, so match by name, not by number.
- **Paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/`, `simtests/` = `unity/Packages/com.fpv450.sim/Tests/`. File names without a folder are in `sim/` (runtime) or `simtests/` (`*Tests.cs`, `*Scenarios.cs`, `GoldenFlights.cs`).
- **Where this list and `tasks.md` differ, `tasks.md` holds:** the fence gaps of §7 are closed there, and lagprobe's text anchors went with `r1-measurements` 1.04.
- **The rule (D-132 as briefed):**
  - **stays:** a target's known-wrong (or a measurement configuration) that a live test or bench judge still needs, or a switch the pilot's build sets.
  - **goes:** a switch or audit whose only use is re-flying a superseded model.

## 0. Result

| Area | Unit | Switches | Stays | Goes |
|---|---|---|---|---|
| Tether: FlightSetup's 19 `Tether…` | 2.04 | 19 | 13 | 6 (2 take step code with them, 4 are fields only) |
| Contact and stems: ContactSpec's 17, `FlightSetup.StemWash`, `PartStems.PartPush`, `PropStems.StemLean`/`StemCritical` | 2.05 | 21 | 19 | 2 |
| Wind and the wake grid | 2.06 | 5 | 4 | 1 |
| Rotor, airframe, controller | no unit owns them (§7) | 10 | 9 | 1 |
| **All switches** | | **55** | **45** | **10** |
| Kept audits: `GoldenFlightTests` methods | 2.04–2.06 | 77 | 7 (the current pins and two properties) | 70 |
| Kept audits elsewhere | 2.04–2.06 | 4 whole tests, 3 partial, flightbench's mirror | 0 | all |
| Old drone fixtures | 2.04 | 5 | 3 | 2 |

**The pilot's build sets no switch.**
- `SessionTests.TheFlightFliesTheGoldensEffects` (EditMode, `SessionTests.cs:122-140`) checks the app's `FlightSetup` against `GoldenFlights.PoweredSetup`, field by field.
- `AppFlow.cs:1090` and `:1099` only read `TetherTwoWay` (must be false) and `BladeStrikes` (must be true).
- A grep of `unity/Assets/_Project/Scripts`, `Editor`, `tools/replay` and `tools/lagprobe` finds no other switch.

**No "goes" item changes a golden**, provided all three of these hold. Each one is a flag for 2.04–2.06:
1. **The header keeps writing each retired entry as its constant** (false, or wake version 2), and keeps reading it, so the header bytes stay 1.02's pin.
   - The goldens hash records and events, not the header. The pilot's logs and 1.02 do hash it.
   - `LogHeader.SetupFieldsLogged`/`ContactFieldsLogged` lose the name: `FlightLogTests.cs:919` checks FlightSetup's fields against them.
2. **`GoldenFlights.FlyContact` is rewritten with care.**
   - Today any tether flight defaults to the design 25/26 known-wrongs (`GoldenFlights.cs:2364-2369`, `beforeDesign25 ?? true`). Only `TheTetherGoldenFlightIsPinned` passes `beforeDesign25: false` (`GoldenFlightTests.cs:1685`).
   - Flipping the default must leave `TetherHash` and the other five current pins unchanged.
   - A side note: `TipTests.GoldenHashes` (Explicit, `TipTests.cs:428`) omits that argument, so it prints a tether hash that is not `TetherHash` today.
3. **The implied paths stay** (§1 note). If 2.04 deletes them, the result change lands on four kept known-wrongs rather than on a golden, and each must be shown to still fail its target.

**Never class these as old-law switches.** In each pair, "off" is the current law that every flight and every golden flies, and "on" is a forward option:
- `FlightSetup.StemWash`: off is 2.12's slipstream (D-111).
- `AeroSpec.HullOn`: off in every flight (D-107).

Deleting either one's off side would move every golden. Both stay.

**Where the retired proofs live.**
- No Unity gate tag exists. `git tag -l` and `git ls-remote --tags origin` list only `godot-final`, although `docs/repository.md:49` names `unity/g1-look-lock` and others.
- D-132's text ("the proofs stay in git at the gate tags") needs correcting.
- Proposed: tag the frozen base before 2.04 merges, as `unity/audit-horizon-m109`. That base is 1.01's baseline commit on the build branch, per D-131.
- Every "goes" row below has that tag as its proof home.
- Precondition: 1.01's red list is checked first. A kept audit that is already red at the base carries no proof and is named as such in the change.

## 1. Tether (unit 2.04)

| Switch (`Flight/FlightCore.cs`) | Class | Needed by / goes with | After 2.04 |
|---|---|---|---|
| `TetherTwoWay` :100 | stays | `TetherTests.AKnownWrongTwoWaySpoolFails` (`TetherTests.cs:61-88`); `FiberCutTests.ThePilotsCausesOnEightSeeds` (`FiberCutTests.cs:732`, assert `:760`); flightbench `--tether` judge (`TetherCase.cs:65`, `127-130`). The smoke test reads it (`AppFlow.cs:1090`) | as is |
| `TetherDesign4Air` :105 | stays | `TetherTests.ALineUnderAPunchIsLiftedAndDrawn` (`TetherTests.cs:179-180`, asserts `206-209`) | as is; implies four retiring paths (note) |
| `TetherWithoutContacts` :109 | stays | flightbench `--tether`: "without the fiber's contacts (it must fail)" (`TetherCase.cs:66`, `131-133`). In the suite, only a kept audit and Explicit probes use it | as is (bench-judged only) |
| `TetherWithoutCuts` :113 | stays | measurement configuration: every 1.5–1.7 tether scenario flies a line that never breaks (`TetherScenarios.cs:45`). It also drops the failsafe (`FlightCore.cs:481`) | as is |
| `TetherOneStrength` :117 | **goes** | no reference outside the runtime | step code goes: `FiberLine.cs:461` → `FiberCuts.cs:127`, `195-201` |
| `TetherFountainThroughBody` :122 | stays | `TetherTests.ALineUnderAPunchIsLiftedAndDrawn`'s law check, flown with the fountain through the body (`TetherTests.cs:215-219`, `TetherScenarios.cs:651`) | as is |
| `TetherZeroForceHold` :127 | stays | `FiberContactTests.TheLineLiesOnWhatIsUnderIt` on `drone-model63.json` (`FiberContactTests.cs:234-241`) | as is |
| `TetherLinearStep` :131 | stays | `FiberCutTests.AUTurnsSpanReadsWhatTheStepApplied` (`FiberCutTests.cs:624-628`, asserts `642-647`) | as is |
| `TetherSlidingTrail` :138 | **goes** | only `FlyContact` (`GoldenFlights.cs:2328`) → kept audit `WithTheSlidingTrailTheTetherGoldenIsModel79s` | step code goes: `FiberLine.cs:192`, `327`, `1086`, `1766`, `1790` |
| `TetherBeforeDesign18` :147 | stays | the same U-turn test, with the linear step (`FiberCutTests.cs:627`) | as is; implies the four retiring paths |
| `TetherWakeReach4R` :153 | **goes** | `FlyContact` (`GoldenFlights.cs:2337`); Explicit probe `FIBER_WAKE` (`FiberCutTests.cs:1102`). The wash's target keeps its own known-wrong at unit level: `RotorAirTests.TheMergedJetDecaysAsMeasured`, `TheOutwashLandsFromAnyHeight` (`RotorAir` `cutOff`, `RotorAirTests.cs:213`, `274-281`) | field only. The path stays, implied (`FiberLine.cs:438`, `FlightCore.cs:469`) |
| `TetherAirlessTrail` :160 | stays | `TetherTests.AFrozenLineInTheWashMovesWhereItsMarginSays` (`TetherTests.cs:397-398`, asserts `404-407`) | as is |
| `TetherBeforeDesign21` :169 | **goes** | `FlyContact` (`GoldenFlights.cs:2345`). Two timber tests fly it beside them but only print it, never assert it (`FiberCutTests.cs:536`, `554`). Explicit probe (`FiberCutTests.cs:498`). `CableChain.RunEndsOnly`'s known-wrong stays unit-tested (`CableChainTests.cs:405-432`) | field only. The path stays, implied (`FiberLine.cs:285-286`) |
| `TetherBeforeDesign23` :176 | stays | the U-turn test (`FiberCutTests.cs:617`, assert `648`) | as is |
| `TetherFullChainRefuses` :184 | stays | `FiberContactTests.ALineLaidOverBattensLiesOverThem` (`FiberContactTests.cs:155`, asserts `161-162`) | as is |
| `TetherFreeAirOnFaces` :191 | stays | `FiberContactTests.ALineOnAFaceReadsThatFacesWind`, `TheWashLandsOnTheFaceUnderIt` (`FiberContactTests.cs:176-184`, `197`) | as is |
| `TetherHoldWithoutPress` :198 | **goes** | only `FlyContact` (`GoldenFlights.cs:2362`). The corner's target keeps `CableChain.HoldNeedsPress`'s known-wrong (`CableChainTests.ALineInACrotchHoldsOnlyByItsPress`, `CableChainTests.cs:455`, `577-590`) | field only. The path stays, implied (`FiberLine.cs:303`) |
| `TetherEdgeIntact` :204 | **goes** | only `FlyContact` (`GoldenFlights.cs:2368`) → kept audit `…TheTetherGoldenIsModel107s` | field only. The path stays, implied (`FiberLine.cs:307` → `FiberCuts` `edgeLaw`) |
| `TetherLiftoffPhysical` :209 | stays | `LiftoffCutTests.TheSessionDronesVerySharpLiftoffsCutAndTheKnownWrongNever` (`LiftoffCutTests.cs:213-236`) | as is |

**CableChain's own flags** (`Tether/CableChain.cs:310-341`) all stay: `ZeroForceHold`, `LinearStep`, `KeepSlideStretch`, `RunEndsOnly`, `KeepUnconverged`, `HoldNeedsPress`.
- They are set from the kept switches (`FiberLine.cs:410-411`).
- Four of them are also unit-tested directly (`CableChainTests.cs:418`, `455`, `510`, `646`, `1029`).

**Note: the implication chain** (`FiberLine.cs:285-311`).
- `BeforeDesign21` = `TetherBeforeDesign21 || AirlessTrail || WakeReach4R || BeforeDesign18 || Design4Air`.
- `BeforeDesign23` = its own switch, or `BeforeDesign21`.
- FullChainRefuses, FreeAirOnFaces, HoldWithoutPress, EdgeIntact and LiftoffPhysical are each their own switch, or `BeforeDesign23`.
- `Design4Air`, `BeforeDesign18`, `AirlessTrail` and `BeforeDesign23` stay, so every branch of WakeReach4R, BeforeDesign21, HoldWithoutPress and EdgeIntact stays reachable.

2.04 therefore removes four fields, their `||` terms, their header mapping and `FlyContact`'s plumbing, not their branches. Only SlidingTrail's and OneStrength's branches leave the step. FiberLine's 23 uses of the switches and CableChain's 9 shrink little.

## 2. Contact and stems (unit 2.05)

| Switch | Class | Needed by / goes with |
|---|---|---|
| `ContactSpec.HangingGive` (`Contact/ContactSpec.cs:233`) | stays | `LegChangeTests.AHangingHalfStaysOutOfARigidShape` (`LegChangeTests.cs:223-237`) |
| `HangingDepth` :244 | stays | `HangingHalfTests.AHangingHalfPressedOnTheFloorReadsTheHandCalculation` (`HangingHalfTests.cs:99-112`) and `ASlideWithAHangingHalfKeepsItOutOfTheGround` (`:204-229`, on the one-scale air, §3). Also a premise of `LegReplayTests.cs:150` |
| `RollOff` :256 | stays | `RangeContactTests.OnTheWiresBandEachLawClosesItsTunnel` (`RangeContactTests.cs:655-665`); `CableTunnelTests.AnArmPressedPastAConductorRollsOffItsRootEnds` (`CableTunnelTests.cs:204-219`) |
| `SupportByDepth` :266 | stays | `OnTheWiresBandEachLawClosesItsTunnel` (`RangeContactTests.cs:660`) |
| `ClampedTube` :276 | stays | the same (`:661`); `CableTunnelTests.ATouchInALegsJawsMeetsTheClampsMount` (`CableTunnelTests.cs:277-289`) |
| `AnchorReach` :285 | stays | `AnchorReachTests.WithoutTheReach_TheWeedsLandingHasAMomentWithNoForceBehindIt` (`AnchorReachTests.cs:68-74`); `SweepTests.WithoutTheReach_TheSweepFailsTheLever` (`SweepTests.cs:36-52`), via `GoldenFlights.WithoutTheReach` (`GoldenFlights.cs:748`) |
| `LegTips` :296 | stays | `TipTests.TipsInTheSoilHoldAPushAcross`, `ALandingOnSodHasTheDronesWeight` (`tips: false`, `TipTests.cs:280-286`, `347-362`). It is also false for every flight of `drone_skids.json` (SkidsDrone), which about 40 test files fly. It is the skid airframe's ground law, not an old law |
| `BladeStrikes` :339 | stays | the twin in `StrikeTests.TheDamageFirstActsInTheNextStep` (`StrikeTests.cs:813`). The smoke test checks it is on (`AppFlow.cs:1099`) |
| `TipSlide` :348 | stays | `StrikeTests.ATippedLandingDigsItsPropsIn` (`StrikeTests.cs:655-694`); flightbench `--damage` (`DamageCase.cs:93`) |
| `BladeRoot` :353 | **goes** | only `GoldenFlights.WithoutTheBladeRoot` (`GoldenFlights.cs:698-701`) → `OnModel63sDroneEachGoldenIsModel66s`, and the kept audit at `RangeContactTests.cs:763`. Step code goes: `Contact/PropStrikes.cs:479`. FlatFaces' known-wrong keeps the root rule, so it is unaffected |
| `FlatFaces` :359 | stays | `FloorTests` model-108 rows (`FloorTests.cs:110`, `130`, `149`); header round trip (`:170-175`) |
| `Stems` :364 | stays | `StemTests` (`StemTests.cs:121`, `148`, `173`) |
| `PartStems` :373 | stays | `PartStemTests` (`PartStemTests.cs:180-195`, `396-402`); `LayerTests.cs:183` |
| `BladeRest` :406 | stays | `RestTests.ARestingPropBearsLoad`, `ArmingWithAPropOnTheRackMovesTheDrone` (`RestTests.cs:24-37`, `88-116`); flightbench `--damage` (`DamageCase.cs:290`, `301`) |
| `MotorBell` :420 | stays | `BellTests.AScrapedBellDrawsMoreCurrent` (`flat: true`, `BellTests.cs:27`, assert `45` → `BellScenarios.cs:162`) |
| `MotorShaft` :445 | stays | `ShaftTests.ABrinelledBearingDragsAndHums` (`ShaftTests.cs:296-297`) |
| `MotorHeat` :464 | stays | `HeatTests.AStalledMotorHeatsAndFails` and `UpsideDownOnTheGround…` (`HeatTests.cs:27`, `40`, `81`, `118-128`); `LossScenarios.cs:120` |
| `FlightSetup.StemWash` (`FlightCore.cs:221`) | stays | not an old law (§0 flag). Its on side is tested by `StemWashTests.TheStemsAndTheLineReadOneAir` (`StemWashTests.cs:86`) |
| `PartStems.PartPush` (`Contact/PartStems.cs:89`) | **goes** | no reference outside `PartStems.cs` (`:401`, `:839`). `ContactSpec.PartStems` off is the same known-wrong, and it stays |
| `PropStems.StemLean`, `StemCritical` (`Contact/PropStems.cs:126`) | stays | `StemTests.TheVerticalLandingFoldsMostStems` (`StemScenarios.cs:119-123` → `StemTests.cs:159-162`). `PartStemTests.cs:100` isolates the parts' law with `StemLean` |

Two known-wrong hooks that are not switches also stay:
- `ContactModel`'s stroke `+∞` (`ContactModel.cs:402-405`): `LayerTests.AHardLandingOnAMattressStopsAtItsStroke` (`LayerTests.cs:110`, `132`).
- `PresetLeg(move: false)` (`ContactModel.cs:627-633`): `LegChangeTests.TheNextLandingFeelsADamagedLeg` (`LegChangeTests.cs:330`, `394-395`).

## 3. Wind and the wake grid (unit 2.06)

| Switch | Class | Needed by / goes with |
|---|---|---|
| `WindSetup.OneScale` (`Wind/WindSetup.cs:50`) | stays | `WindFieldTests.TheVerticalGustsScaleWithHeight`: the one-scale field must fail below 35 m (`WindFieldTests.cs:277-293`). `HangingHalfTests.ASlideWithAHangingHalfKeepsItOutOfTheGround`: HangingDepth's known-wrong fails only on the one-scale air at farmland #329 (`HangingHalfTests.cs:123-133`, `196-229`). flightbench `--wind --field one-scale` (`WindHarnessCase.cs:62`, `86`) |
| `WindPreset.HeightScaled` (`Wind/WindField.cs:93`; `OneScale()` `:248`) | stays | the oracle of `WindFieldTests.TheScaledModesAreTheBandEnergyAtEachHeight` (`WindFieldTests.cs:371-395`), and OneScale's implementation |
| `GustFront.Uniform` (`Wind/WindSetup.cs:142`) | stays | flightbench `--scenarios`' known-wrong row (`ScenariosCase.cs:188-194`; `GustFrontScenario.cs:67`). Bench only |
| `WakeLayout.Version = 1` (`WindSetup.cs:93`; `World/WakeGridObstacles.cs:106-113`; `World/WakeGrid.cs:421`, `442`, `474`) | **goes** | set only by `GoldenFlights.Wakes` (`GoldenFlights.cs:2585-2588`) for kept audits, by the old pins in `MapWindTests` (`MapWindTests.cs:532-533`, `997-998`), and by flightbench's mirror (`PoweredFlightCase.cs:107`, `777`, `828`). The header keeps reading a version-1 log's value. The code is in `sim/World`, outside 2.06's fence (§7) |
| `WakeGrid.SampleNearest` (`World/WakeGrid.cs:639`) | stays | `WakeGridTests.ATallerObstaclesWakeGoesOnOverALowerOneBehindIt` (`WakeGridTests.cs:106-133`); worldbench (`FarmlandShelter.cs:308`). It reads version 2's own cells and does not depend on the version |

## 4. Rotor, airframe and controller (no unit owns these files)

| Switch | Class | Needed by / goes with |
|---|---|---|
| `RotorFlappingSpec.EdgewiseThrust` (`Flight/RotorFlapping.cs:82`) | stays | `EdgewiseThrustTests` (`EdgewiseThrustTests.cs:49-65`, `70-91`) |
| `VortexRingSpec.FixedInducedVelocity` (`Flight/VortexRing.cs:73`) | stays | `VortexRingTests.HeavyOnLowThrottleOnTwentySeeds` (`VortexRingTests.cs:66`); flightbench `--scenarios` (`ScenariosCase.cs:231-247`) |
| `Propulsion.HoverWakeLaw` (`Flight/Propulsion.cs:408`) | stays | `OwnWakeTests.ModelNinetysLawFailsTheCruise` (`OwnWakeTests.cs:88-96`) |
| `Propulsion.ClippedDescentBranch` (`Flight/Propulsion.cs:416`) | stays | `OwnWakeTests.TheHeldDescentPassesTheWakeBothWays` (`OwnWakeTests.cs:226-246`) |
| `AeroSpec.HullPotential` (`Flight/Aero.cs:46`) | stays | `HullTests.ThePotentialCoupleTurnsTheHullTheOtherWay` (`HullTests.cs:132-150`) |
| `AeroSpec.HullOn` (`Flight/Aero.cs:50`) | stays | not an old law (§0 flag; `HullTests.cs:26-34`) |
| `AirframeModesSpec.ArmInPlane` (`Flight/AirframeModes.cs:65`) | stays | `LossTests.ALostBladesChopBreaksItsArm`: the clean sensors' rigid arm must not break (`LossTests.cs:69-80`). Reached via `LossScenarios.cs:119` → `GoldenFlights.CleanSensors` (`GoldenFlights.cs:2675-2679`) |
| `AirframeModesSpec.StrikeLoad` (`Flight/AirframeModes.cs:79`) | **goes** | only `GoldenFlights.WithoutTheStems` (`GoldenFlights.cs:2665-2669`), which every kept audit flies through `Edgewise()`. Read at `FlightCore.cs:644`. It belongs with `Stems` (w9 2.2), so the proposal is to put it in 2.05 |
| `FlightSetup.GyroRange = 0` (`FlightCore.cs:226`) | stays (bundled) | the same `CleanSensors` known-wrong in `LossTests`. It can go only if a run shows that known-wrong still holds with the gyro clipped |
| `EscDisarm.Freewheel` (`Flight/DroneSpec.cs:13-17`) | stays | drone.json data, and `PropulsionTests.WithBrakeOnStopOffADisarmedMotorFreewheelsPastItsRunLoop` and `ADisarmedBlheliSBrakes…` (`PropulsionTests.cs:704-722`, `571`) |

## 5. Checked: these are not law switches (out of scope, all stay)

- **FlightSetup's nullable specs** (`FlightCore.cs:33-85`, `215`) are absent parts for benches and unit tests, not old laws: `Asymmetry`, `Placement`, `VortexRing`, `GroundEffect`, `RotorWake`, `Flapping`, `Interference`, `Modes`, `Aero`, `Contacts`, `Tether`, `StemAir`.
- **Data values whose zero is an older law:**
  - `LegSideStiffness`: `LandingScenarios.RigidAcross` (`LandingScenarios.cs:436-445`), used by LandingTests, SoilTests and StrikeScenarios.
  - `LegTube…`/`LegJaw…`/`LegSwayLoad`: zeroed for loose pieces in every flight (`Contact/LoosePieces.cs:108-109`).
  - `LegLeverLength`: flightbench `--legs` judges 1.3's linear softening (`LegsCase.cs:105-109`, `196-198`).
  - `LegFrame…`: `LegFrameTests.cs:100`, `126-127`.
  - `Legs.StubStiffness`: a data guard (`ContactModel.cs:1374`, `2793`).
- **Not physics:** `FiberContacts.NearLists` and `Certificates` (`FiberContacts.cs:430`, `435`) are the differential tests' references, which must give the same bits.
- **Data or pilot settings:** `MaterialRow.AreaLaw`/`HasWet`, `WindLevel.Still`/`Steady`, `FcSettings.airmode`, `DroneSpec`'s legs-off loadout.
- **Not a switch:** `MaterialRow.HasWet` is the 38th of the architecture audit's "38 booleans". It is data.
- **Tuning notes:** the known-wrong values documented in `WindField.cs:22`, `56` and `120` have no switch.

**Where the runtime's 112 "known-wrong" mentions fall.**
- They are the docs of the rows above: FlightCore 31, ContactSpec 15, FiberLine 9, CableChain 8, RotorAir 7, WindField 6, PropStems 3, ContactModel 3.
- The log's 17 (LogFormat 9, FlightLogReader 6, LogHeader 2) describe header entries whose read side stays.
- No mention names a path this list has not classed.

## 6. Kept audits

**They stay (7, `GoldenFlightTests.cs`):**
- `ThePoweredGoldenFlightIsPinned` :20
- `ThePoweredFlightTouchesNothing` :55: a current-model property with no old pin. Keep `ContactBytesAt`, `ContactBytes` and `LegAt`.
- `TheTumbleGoldenIsPinned` :312
- `TheContactGoldenFlightIsPinned` :328
- `TheRangeGoldenFlightIsPinned` :355
- `TheTetherGoldenFlightIsPinned` :1682
- `ThePoweredGoldenFindsNoSurface` :1808

**They go (70 in `GoldenFlightTests.cs`).** Each one re-flies a model before 109 against its stored pin. Here they are by the unit that owns their subject.

- **2.04 (tether, controller, airframe, rotor, record):**
  - controller and airframe: `WithAirmodeEachGoldenIsModel70s` :75, `WithAirmodeEachGoldenIsModel65s` :100, `WithTheCleanSensorsEachGoldenIsModel77s` :129
  - rotor: `WithoutTheEdgewiseFlowEachGoldenIsModel75s` :166, `WithoutTheEdgewiseThrustEachGoldenIsModel78s` :189
  - tether: `WithTheLinearStepAndTheOldExitEachGoldenIsModel76s` :215, `WithTheLinearStepAndTheOldExitTheTetherGoldenIsModel75s` :265
  - rotor wake: `WithModel90sOwnWakeEachGoldenIsModel90s` :385, `WithModel92sWakeLevelEachGoldenIsModel93s` :408, `WithTheClippedDescentBranchEachGoldenIsModel94s` :430
  - tether: `OnModel26sLegsEachGoldenIsModel44s` :562, `WithoutTheCutsEachGoldenIsModel55s` :679, `WithoutTheFiberContactsAndTheHangingGiveEachGoldenIsModel52s` :797, `WithoutTheCutsEachGoldenIsModel57s` :822, `OnTheOldCoilEachGoldenIsModel63s` :860, `WithoutTheBodysBlockingEachGoldenIsModel59s` :888
  - tether: `WithTheOldExitAndPeelEachGoldenIsModel70s` :1069, `WithTheLinearStepTheTetherGoldenIsTheMerges` :1099, `WithTheSlidingTrailTheTetherGoldenIsModel79s` :1118, `WithTheLineBeforeDesign18TheTetherGoldenIsModel92s` :1133, `WithTheWakeCutOffTheTetherGoldenIsModel96s` :1151, `WithTheAirlessTrailTheTetherGoldenIsModel97s` :1165, `WithTheLineBeforeDesign21TheTetherGoldenIsModel100s` :1177, `WithTheOldPeelBandTheTetherGoldenIsModel103s` :1189, `WithoutTheEdgesWeibullAndTheLiftoffLawTheTetherGoldenIsModel107s` :1204, `WithTheUnconvergedStepKeptTheTetherGoldenIsDesign22s` :1212
  - tether: `WithoutTheFrameAndTheCutsEachGoldenIsModel58s` :1279, `WithoutTheCoulombHoldEachGoldenIsModel59s` :1301, `WithoutTheCoulombHoldEachGoldenIsModel64s` :1337, `WithoutTheCutsTheRestAndTheFiberContactsEachGoldenIsModel54s` :1418, `WithoutTheLineEachGoldenIsModel41s` :1447
  - airframe and record: `OnModel22sDroneEachGoldenIsModel25s` :1475, `WithoutTheIntegrationTheGoldenFlightsAreThePowerBranchs` :1493, `OverMainsLayoutTheTumbleIsModel13sAnd14s` :1506, `WithoutEitherTheGoldenFlightsAreModel19s` :1530, `WithoutTheInterferenceTheGoldenFlightsAreTheMicroBranchs` :1546, `OverModel28sRecordEachGoldenIsModel28s` :1562, `OverModel28sRecordEachGoldenIsModel33s` :1588
  - controller and tether: `OnModel34sYawIEachGoldenIsModel34s` :1637, `WithoutTheFountainEachGoldenIsModel49s` :1660, `WithoutTheLineEachGoldenIsModel35s` :1785
- **2.05 (legs, contact, props, motors):**
  - legs: `OnTheSkidsEachGoldenIsModel105s` :36
  - motors: `WithAirmodeAndWithoutTheHeatEachGoldenIsModel72s` :229
  - contact: `WithoutTheSoilTheContactGoldenIsModel26s` :346, `WithoutTheAreaLawsTheRangeGoldenIsModel32s` :466
  - legs: `WithoutTheFootsGiveEachGoldenIsModel37s` :502, `OverModel39sRecordTheFlightsThatTouchNothingAreModel39s` :526, `OnModel26sLegsEachGoldenIsModel26s` :541, `OnModel26sLegsEachGoldenIsModel47s` :589, `WithoutTheLeverEachGoldenIsModel48s` :607, `WithoutTheHangingGiveEachGoldenIsModel50s` :638, `WithoutTheHangingGiveEachGoldenIsModel53s` :715
  - props: `WithoutARestingPropEachGoldenIsModel50s` :741, `WithoutARestingPropEachGoldenIsModel55s` :774, `WithoutARestingPropEachGoldenIsModel56s` :915
  - motors: `WithoutTheBellsEachGoldenIsModel57s` :948, `WithoutTheBellsEachGoldenIsModel60s` :978, `WithoutTheShaftsEachGoldenIsModel65s` :1011, `WithoutTheHeatEachGoldenIsModel68s` :1251
  - props: `OnModel63sDroneEachGoldenIsModel66s` :1043
  - legs: `WithoutTheFrameEachGoldenIsModel59s` :1387
  - contact: `WithoutTheGroundTheGoldenFlightsAreModel31s` :1607
  - props: `WithThePitchOffAndTheRodsInertiaEachGoldenIsModel26s` :1701, `OverModel29sLayoutEachGoldenIsModel29s` :1728, `WithoutTheBladeEachGoldenIsModel38s` :1760
- **2.06 (wind, wakes):** `WithVersion1WakesTheRangeGoldenIsModel76s` :454, `InStillAirTheGoldenFlightsAreModel15s` :486, `WithTheOneScaleFieldEachGoldenIsModel98s` :1224, `WithoutTheCutsTheRangeGoldenIsTheSame` :1622 (it pins `Model63RangeHash`).
- **Whichever unit goes last:** `TheRecordKeepsEachParentsBytesInPlace` :1817. It guards only the audits' layout offsets.

QA's preference is simpler: 2.04 deletes all 70 in one pass over the two hub files, and 2.05 and 2.06 then retire only their switches. The audits are tests, not switches, and three passes over `GoldenFlights.cs` triple the rebases.

**Outside `GoldenFlightTests`:**
- `FiberContactTests.WithoutTheFiberContactsEachGoldenIsModel50s` (`FiberContactTests.cs:275`): goes (2.04).
- `RangeContactTests.WithoutTheHangingGiveTheWindyCrownIsModel50s` (`RangeContactTests.cs:756-770`): goes (2.05). This is a judgement call.
  - It asserts a tunnel mechanism, not a hash. It flies model 50's whole stack: BladeRoot off, clean sensors, one-scale air, airmode, the old drone.
  - The hanging give keeps its known-wrong in `LegChangeTests`.
  - If QA wants a field-scale known-wrong too, re-fly this one on model 109 with `HangingGive` off alone. A run decides whether it still tunnels.
- `WetGroundTests.WithoutTheCohesivePullARainContactFlightIsModel27s` (`WetGroundTests.cs:309-313`): goes (2.05).
- `LegDamageTests.AuditTheGoldens` [Explicit] (`LegDamageTests.cs:434-470`): goes (2.05).
- `MapWindTests.TheMapsWindIsTheSameBitsOnEveryRuntime` and `TheCutsWindIsTheSameBitsOnEveryRuntime` (2.06):
  - the model-98 and version-1 asserts go (`MapWindTests.cs:532-533`, `997-998`, constants `:527`, `:992`)
  - the by-height pins stay (cross-runtime determinism)
- `FlightControllerTests.TheGainsCarryBetaflightsScaling`: the `Model34YawI` lines go (`FlightControllerTests.cs:92-96`, 2.04). `RateTrackingCase.cs:98` prints the same constant.
- `tools/flightbench/PoweredFlightCase.cs` `Golden()` (lines 90–840, every `Model…Hash` block): goes, with its suite twin's unit.
  - The current pins (`:300-303`) stay.
  - This file is in no unit's fence (§7), and `--golden` is in P-sim.

**Fixtures:**
- **They go (2.04):**
  - `Tests/Fixtures/drone-model70.json` (+ `.meta`), with TestDrones' `Model70Drone` and `GoldenFlights.Model70Tether`/`OnModel70sNozzle`
  - `Tests/Fixtures/drone-model13.json` (+ `.meta`), with `Model13Drone`
- **They stay:**
  - `drone-model63.json`, `Model63Drone`, `Model63Tether`: `FiberContactTests.TheLineLiesOnWhatIsUnderIt` (`FiberContactTests.cs:234-241`)
  - `drone_skids.json` (SkidsDrone, about 40 target test files)
  - `drone-bootstrap.json` (DroneSpecTests, MassBuildTests and others)

**`GoldenFlights.cs` helpers that live tests need.** Keep them through the cull:
- `TetherFor`, `Model63Tether`
- `Model103Peel` (`FiberCutTests.cs:628`)
- `Model88Tether` (the `FIBER_LIPLAW` probe in `TetherScenarios.cs`)
- `Model92WakeLevel` (OwnWakeTests and two Explicit probes)
- `CleanSensors`, `WithoutTheHeat` (`LossScenarios.cs:119-120`)
- `WithoutTheReach` (AnchorReachTests, SweepTests)
- `WithoutTheFrameContacts` (`LegFrameTests.cs:100`, `131`; `LegsCase.cs:209`)
- `WithoutTheCrowns` (CrownTests, ObjectContactTests)
- `WithTheHull`, `TunedHForce`
- `PoweredSetup`, `PoweredStick`, `PoweredSteps`, `Fly*`, `Fnv`, `RangeSteps`: many suite tests, and the app's SessionTests
- the current hashes

**`GoldenFlights.cs` helpers that go:**
- `WithModel11Packs`, `WithModel14Fit`, `WithModel22Drone`, `WithModel26Legs`, `WithModel37Legs`, `WithTheTrunksEscLag`, `WithRotorDrag`
- `WithoutTheBlade`, `WithoutThePitch`, `WithTheRodsInertia`, `WithoutTheAreaLaws`
- `WithoutTheBladeRoot`, `WithoutTheShafts`, `WithoutTheBells`, `WithoutTheRest`, `WithoutTheHangingGive`, `WithoutTheFrame`, `WithoutTheLever`, `WithoutTheStems`
- `Model11Ocv`, `Model34YawI`, the `Model…Layout`/`Skip` constants and every `Model…Hash`
- the old-law parameters of `FlyPowered`, `FlyContact` and `FlyRange` (`GoldenFlights.cs:2144-2148`, `2281-2289`, `2438-2442`), with the `Edgewise`, `WakeLevel`, `OwnWake`, `DescentBranch`, `Scales`, `Wakes` and `Heat` defaults that pick old laws for audits

## 7. Fence gaps and edits outside the listed files

- **flightbench's audit mirror.** `tools/flightbench/PoweredFlightCase.cs` and `flightbench.csproj`, which links the fixture sources, are in none of the 2.04–2.06 fences, and `flightbench --golden` is in P-sim.
- **2.04's fence** (`sim/Tether/{FiberLine,CableChain}.cs`) misses `sim/Tether/FiberCuts.cs`, where OneStrength's step code lives.
- **2.06's fence** (`sim/Wind/` only) misses `sim/World/WakeGrid.cs` and `WakeGridObstacles.cs`, which hold the version-1 rules and are the world builder's folder.
- **`StrikeLoad` has no unit:** `sim/Flight/AirframeModes.cs` and `FlightCore.cs:644`. Proposed: add both to 2.05.
- **The four rotor/airframe switches that stay** (`Propulsion.cs`, `RotorFlapping.cs`, `Aero.cs`, `VortexRing.cs`) need no unit, since nothing goes there.
- **LogHeader.cs** (in every fence): drop the names from `SetupFieldsLogged`/`ContactFieldsLogged` and from the setup mapping. Keep writing each retired entry's constant, and keep reading it.
- **lagprobe:** `tools/lagprobe/timed_sources.py` patched text anchors in `FiberLine.cs` at the audited commit (the architecture audit, §1.5). `r1-measurements` 1.04 has since removed it.
- **The app needs no edits.**
  - `FlightSession.cs` names no retiring switch, so 2.04's "ignored stub until 2.25" is not needed.
  - The app reads `TetherTwoWay` and `BladeStrikes` at `AppFlow.cs:1090` and `1099`. Both stay.

## 8. How this was checked

Every command ran read-only against the audited commit:
- `grep -rn "public bool …"` over `sim/`, and per-file counts of `known-wrong` (`grep -rci`, total 112).
- A reference map: for each switch, every file and enclosing method that names it in `simtests/`, `tools/` and `unity/Assets/_Project/`, with comment lines told apart. It is a Python walk over the `.cs` files.
- Every test method whose `Assert`/`Judge` line names a known-wrong (the same walk): 98 test methods, plus flightbench's tether judge.
- `GoldenFlightTests`' 77 methods, each with the pins, drones, old-law arguments and `GoldenFlights` helpers it uses.
- The callers of each scenario helper that takes a switch (`grep -rn "Helper(" … | grep false`), read to the assert.
- `git tag -l` and `git ls-remote --tags origin`: only `godot-final`.
- `git merge-base --is-ancestor 13c0ef3c unity/main`: the pilot's model-109 build commit is not on the trunk.
