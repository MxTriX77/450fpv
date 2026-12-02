# Architecture: the module map, the hub files, the extension recipes

A reference for implementers of this FPV flight simulator: where each part lives, which files most changes meet, and what to touch to add a physics effect, a map, a look, an input device, a setup option or a platform.

**How to read it**
- **Two states on one page.** Unmarked text is the code as it is. **target (unit x.yy)** marks a part that does not exist yet: the id is the unit of the refactor plan that makes it, and ◇ marks a unit that runs only if its condition holds. The PR that lands a unit moves its rows from target to today.
- **Checked against** the build line at commit `cc81bb50`. The trunk holds an older part of the code, so a code link can be dead there until the build line lands.
- **Short paths:** `sim/` = `unity/Packages/com.fpv450.sim/Runtime/` · `simtests/` = `unity/Packages/com.fpv450.sim/Tests/` · `app/` = `unity/Assets/_Project/Scripts/` · `editor/` = `unity/Assets/_Project/Editor/` · `shaders/`, `settings/` = the same under `unity/Assets/_Project/`.
- The rules the code obeys (determinism, the 1 kHz step, assets rebuilt by generators) are in [CLAUDE.md](../CLAUDE.md), "Engineering rules that bite". Who owns which folder is in [team.md](team.md).

## 1. The module map

```
 .NET tools (tools/)                     Unity assemblies                                engine-free
 ───────────────────                     ────────────────                                ───────────
 simcore   ═ same sources ══════════════ Fpv450.Sim           sim/                        yes
 feedcore  ═ same sources ══════════════ Fpv450.Feed.Core     app/Feed/Core/              yes
 inputcore ═ same sources ══════════════ Fpv450.Input.Radio   app/Input/Radio/            yes
                                         Fpv450.App.Session   app/App/Session/            yes
                                         Fpv450.UI.Osd        app/UI/Osd/                 yes
    ▲                                       ▲
 simtests · inputtests · feedtests       Fpv450.Feed · Fiber · Input · UI · World        Unity
 flightbench · worldbench · replay          ▲
 radioprobe · feedbench · lagprobe       Fpv450.App      the flow, the flight scene, the views
                                            ▲
                                         Fpv450.Editor   the build, the importers, the scene builders
```

- **References point one way.** An engine-free assembly (`noEngineReferences: true`) never references Unity. Unity code reads the core through the adapters of §1.4, never the other way round.
- **The tools compile the same sources,** so the replay, the benches and the test suites run without Unity.

### 1.1 Assemblies

| Assembly | Folder | References (project) | Holds |
|---|---|---|---|
| `Fpv450.Sim` · engine-free | [`sim/`] | none | the flight core, §1.2 |
| `Fpv450.Feed.Core` · engine-free | [`app/Feed/Core/`] | none | the feed's schedule, loss, OSD font, uniforms and lens map; [`IFeedSignals.cs`] |
| `Fpv450.Input.Radio` · engine-free | [`app/Input/Radio/`] | Sim | `IRadioDevice` ([`RadioDevice.cs`]), [`IStickMap.cs`], [`RadioReader.cs`], calibration, the flight-controller settings store, the Windows HID device ([`WinHid.cs`]) |
| `Fpv450.App.Session` · engine-free | [`app/App/Session/`] | Sim, Input.Radio | [`FlightSession.cs`] (with `SessionInputs` and `SessionSetup`), [`FlightChoices.cs`] (with `SetupStore`), [`FlightWorlds.cs`], [`PostFlight.cs`] |
| `Fpv450.UI.Osd` · engine-free | [`app/UI/Osd/`] | Sim, Feed.Core | the OSD's content model |
| `Fpv450.Feed` | [`app/Feed/`] | Feed.Core | the feed's URP renderer feature, the FPV camera, the look and the wet look, §1.6 |
| `Fpv450.Fiber` | [`app/Fiber/`] | Sim | the drawn line and the coil's pack |
| `Fpv450.Input` | [`app/Input/`] | Sim, Input.Radio | the development keyboard, the noclip camera |
| `Fpv450.UI` | [`app/UI/`] | Sim, Input.Radio, App.Session | the IMGUI screens: menu, map carousel, setup, calibrate, rates, the flight's overlays |
| `Fpv450.World` | [`app/World/`] | Feed, Input | the gallery's and the test range's noclip rig, `AssetPhysicsMeta` (the name misleads: no world code) |
| `Fpv450.App` | [`app/App/`] | all of the above | the flow, the session's host, the flight scene and its views, the plants, the benches, §1.5 |
| `Fpv450.Editor` | [`editor/`] | App, App.Session, Feed, Feed.Editor, Feed.Core, Input, World, Sim | [`Build.cs`], [`ProjectSetup.cs`], the catalog importer, the scene builders, the stills |
| `Fpv450.Feed.Editor` | [`app/Feed/Editor/`] | Feed, Feed.Core | feed captures, the feed's setup, the wet variants' collection |

**Test assemblies** (all Editor-platform): `Fpv450.Sim.Tests` in [`simtests/`], and `Fpv450.Tests.{EditMode,App,Fiber,Osd,Radio,Session}`, `Fpv450.Feed.Tests` and `Fpv450.Feed.RigTests` under `unity/Assets/_Project/Tests/EditMode/`. `InternalsVisibleTo` names two of them: `Fpv450.Tests.EditMode` (from the editor assembly) and `Fpv450.Tests.Fiber` (from the fiber assembly).
- Today an EditMode run executes the whole sim suite again on Mono. Target (unit 1.12): EditMode runs only its Golden and Determinism categories.
- Target (unit 3.22 ◇): the flight's drawn side (the plants, the views) moves into an assembly its authors own, and `Fpv450.World` is renamed for what it holds.

### 1.2 The sim core

One assembly, eight folders. It stays one assembly: the step is composed of direct calls.

| Folder | Holds |
|---|---|
| [`Math/`] | [`DetMath.cs`] (the only transcendental functions the core may call), vectors, quaternions |
| [`Control/`] | the flight controller, its filters and failsafe, [`StickInbox.cs`], `StickSample`, `InputSource` |
| [`Flight/`] | [`FlightCore.cs`] (with `FlightSetup`), [`FlightScheduler.cs`], `FlightState`, [`StepTrace.cs`], [`DroneSpec.cs`] (the reader of `drone.json`), propulsion, aerodynamics, the rigid body, [`PoseBuffer.cs`], [`PoseFrame.cs`], [`FeedSignals.cs`], [`HostClock.cs`], `StepTimes`, [`DetJson.cs`] |
| [`Contact/`] | [`ContactModel.cs`] (a partial with `.Tips`), [`ContactSpec.cs`], legs, soil, stems, prop strikes, loose pieces, the surface and material tables |
| [`Wind/`] | [`WindField.cs`], [`WindBatch.cs`], the wind's setup levels, canopy and hill flow, rain, lens water, the air the plants read |
| [`Tether/`] | [`FiberLine.cs`], [`CableChain.cs`], [`FiberContacts.cs`], the line's cuts, the tether table |
| [`World/`] | [`IWorldQuery.cs`], `MapWorld` (partials; the loader is [`MapWorldLoad.cs`]), [`Terrain.cs`], the wake grid, the world's hash |
| [`Log/`] | [`LogFormat.cs`], [`LogHeader.cs`], [`FlightRecorder.cs`], [`FlightLogReader.cs`], [`FlightReplay.cs`], [`LogStore.cs`] |

- **The step** is `FlightCore.Advance`: one thread, a fixed order of direct calls with null-guarded optional parts. Wind frame → propulsion and controller → aerodynamics → contact forces → tether force → airframe modes and rigid body → loose pieces → contact sweeps → prop strikes → the line's step → the rain's film. Target (unit 2.29): the same order as named phases with stated inputs and outputs. Target (units 1.04, 1.07): each phase timed, the times in the log.
- **The folders are not layers** today: Flight, Contact, Tether and Wind use each other, and World reaches into `Flight/` only for the JSON reader. Target (unit 2.28): `DetJson` leaves `Flight/` and a `LayeringTests` fixes the allowed folder edges. Target (unit 2.21): `NamedValue` leaves `LogHeader.cs`.
- **Guards:** [`StepPurityTests.cs`] (its `StepFolders` list must gain any new runtime folder), [`StaticInitTests.cs`] (lists sim types by full name), `AllocProbe` (0 B in steady state), the goldens ([`GoldenFlights.cs`]).

**Threads in a flight**

| Thread | Started in | Does |
|---|---|---|
| `fpv450 flight` | [`FlightScheduler.cs`] | the 1 kHz step; the only reader of the host clock |
| `fpv450 wind batch` | [`WindBatch.cs`] | the wind at the points the step posts |
| `fpv450 log` | [`FlightRecorder.cs`] | writes the record ring to disk |
| `wake grid` and its helpers | [`WakeGridWorker.cs`] | rebuilds the wake grid when the wind turns |
| `fpv450 input` | [`RadioReader.cs`] | blocks on the device's read, stamps the report, fills the inbox |
| three plant helpers | [`PlantField.cs`] | the drawn plants' motion; read the wind, never write to the flight |

Today the flight and wind threads spin, and each place picks its own thread count and priority. Target (unit 2.01): pacing is a policy the host chooses (Spin, Park). Target (unit 2.02): one place decides the threads, `sim/Flight/HostThreads.cs`. Target (unit 2.03): one deterministic batch runner with 0 to 3 workers, the wind on it.

### 1.3 The .NET tools

Every tool takes [`tools/Directory.Build.props`]: C# 9 and warnings as errors, so code that builds there builds in Unity.

| Project | Built from | For |
|---|---|---|
| [`tools/simcore`] | `sim/**` as netstandard2.1 | the core without Unity |
| [`tools/feedcore`] | `app/Feed/Core/**` | the feed's core without Unity |
| [`tools/inputcore`] | `app/Input/Radio/**`, `app/App/Session/**`, `app/UI/Osd/**`; references simcore and feedcore | input, session and OSD model without Unity |
| [`tools/simtests`] | `simtests/**`; references simcore | the sim suite (`dotnet test`) |
| [`tools/inputtests`] | the EditMode `Radio/`, `Session/` and `Osd/` tests; references simcore, inputcore, simtests | the input and session suites |
| [`tools/feedtests`] | the EditMode `Feed/` tests; references feedcore | the feed's suite |
| [`tools/flightbench`] | simcore, with scenario sources linked file by file from `simtests/` | the flight goldens, floors and benches |
| [`tools/worldbench`] | simcore | the world-query goldens and benches |
| [`tools/replay`] | simcore, with linked scenario sources | the bit-exact replay of a flight log, its summary, scripted flights |
| [`tools/radioprobe`] | simcore, inputcore | the radio on the bench: list, measure, record, latency |
| [`tools/feedbench`] | feedcore, simcore | the feed's headless tools |
| [`tools/lagprobe`] | the sim sources themselves, three of them replaced by generated timed copies | what a log says about falling behind real time |
| [`tools/hullmass`] | stand-alone | the hull's added mass, a derived value in `drone.json` |

- Target (unit 1.06): test categories and `tools/test.ps1` with the modes `fast`, `golden` and `full` (in shards).
- Target (unit 1.15): the scenario sources as one library, `tools/simscenarios.csproj`, referenced by the tools in place of the per-file links.
- Target (unit 1.11): simbench, a headless player built by `Fpv450.Build.SimBench` that runs the goldens, replays logs and runs the heavy bench in the player's own compiler.
- Target (unit 1.04): lagprobe reads the core's own phase times; the generated copies go.

### 1.4 The adapters: where the core meets Unity

| Direction | What crosses | Where |
|---|---|---|
| Down: a flight's setup | the data files and the user's choices fill `SessionInputs`; `SessionSetup.Build` turns the choices into a `FlightSetup`; `FlightCore` flies it on the scheduler's thread | [`FlightSessionHost.cs`], [`FlightSession.cs`] |
| Up: the published pose | `PoseBuffer` gives `PosePair`, `PoseFrame` and `FeedSignals`; the scene reads them once a frame in `LateUpdate` and hands them to the views (`LegView`, `PropView`, `LensView`, `FiberView`) | [`PoseBuffer.cs`], [`FlightScene.cs`] |
| Up: the feed | [`FlightFeedSignals.cs`] adapts `FeedSignals` to the feed's `IFeedSignals`; the feed has no reference to the sim | [`IFeedSignals.cs`] |
| Up: the log | the post-flight summary is built from the flight's log alone | [`PostFlight.cs`] |
| In: the sticks | device → `RadioReader` on its own thread → `IStickMap` → `StickSample` → `StickInbox`; a step takes the latest sample stamped at or before its own host time | [`RadioReader.cs`], [`StickInbox.cs`] |
| In: the world | `FlightWorlds` opens a package with `MapWorld.Load(root, mapId)`; the step asks `IWorldQuery` through `FlightWorld` | [`FlightWorlds.cs`], [`IWorldQuery.cs`] |
| Sideways: a leak | some views take live objects from the core (`session.Core.Wind`, `.World.Query`, `.Contacts`, `.Tether`, `.Rain`); `FlightSession.Core` is public | [`FlightScene.cs`], [`FarmlandPlants.cs`] |

Target (unit 2.43): the drawn side reads a read-only flight readout, an interface in `sim/Flight/` that names exactly what it may read and is stated thread-safe; `FlightSession.Core` becomes internal.

### 1.5 The app

| Part | Where | Today | Target |
|---|---|---|---|
| The flow | [`AppFlow.cs`] | the app's state machine (menu, Play, setup, flight, summary), and the whole smoke test (`-smoketest`) in the same file | the smoke test in its own assembly, cut into steps: target (unit 2.35). App commands, one place that turns input into commands: target (unit 2.42) |
| The flight scene | [`FlightScene.cs`] | wires each view by hand; also holds the camera's field latch, the keys, the pause and summary overlays, the look and the wet look; branches on scene names for map features | a list of `IFlightView`: target (unit 2.36). The field latch and the HUD in their own classes: target (unit 2.37) |
| The session | [`app/App/Session/`] | engine-free: the flight's session, its setup from the user's choices, the maps' worlds, the post-flight summary | one builder for the user's flight: target (unit 2.25) |
| The screens | [`app/UI/`] | IMGUI; each is an object whose `Draw` returns a choice | the same shape |
| The plants | [`app/App/Plants/`] | the plant field (a compute shader fed by three helper threads), cut pieces and dust, the farmland pack's plant materials replaced at load | reads through the flight readout: target (unit 2.43) |
| The map list | [`PlayMaps.cs`], [`FlightWorlds.cs`], [`AppData.cs`] | code: one entry, one factory and one file list per map | `maps/catalog.json`: target (unit 2.40) |
| The stores | `setup.json` (`SetupStore` in [`FlightChoices.cs`]), `quality.json` ([`QualityPreset.cs`]), `calibration.json`, `fc-settings.json` (both in [`app/Input/Radio/`]) | four hand-written stores in the profile folder | one JSON store with a tolerant load: target (unit 2.44) |
| Launch options | 24 files | each reads the command line itself | parsed once, with a file as a second source: target (unit 2.38) |

### 1.6 The feed and the look

The FPV camera ([`FpvCamera.cs`]) renders the scene into its own target; [`FeedFeature.cs`] on a second, empty output camera runs the passes of [`Feed.shader`]: `Encode` → `Field` (the ported analog chain) → `Output`, and `LensScene` and `Lens` when there is water on the lens. In a flight the scene is drawn once per PAL field (the field latch in [`FlightScene.cs`]).

| Part | Where | Target |
|---|---|---|
| The engine-free core | [`app/Feed/Core/`]: schedule, loss, OSD font, uniforms, lens map, rolling shutter | a "never scales" list as tests: target (unit 3.03) |
| The renderer feature | [`FeedFeature.cs`], [`FeedOutput.cs`], [`FpvCamera.cs`], [`FeedSettings.cs`] | one slot for optical layers ahead of the sensor, the ported chain untouched: target (unit 2.47) |
| The OSD | the content model in [`app/UI/Osd/`]; drawn by the feed in its text grid | |
| The look | `LookSetup` and `LookModel` in [`app/Feed/`], from `settings/Sky/sky_model.json` and the presets in `settings/Light/` | |
| The wet look | [`WetLook.cs`], `WetShaders`, `app/App/WetSurfaces.cs`, `shaders/WetLit.hlsl`, the four copies in `shaders/Wet/` | §3.3 |
| The extra scene passes | the rain's extinction ([`WetLook.cs`]) and the pieces and dust ([`PlantPiecesView.cs`]), each hooked on `beginCameraRendering` by itself | one owner with an ordered list: target (unit 2.46) |
| The lit shaders | the project's in [`shaders/`], the farmland pack's three in `unity/Assets/Farm_land/Shaders/`, each with its own hand-copied keyword block | one shared keyword block: target (unit 2.45) |
| The quality presets | `settings/URP-{High,Medium,Low}.asset` and their renderers; chosen by [`QualityPreset.cs`] | one tier table: target (unit 3.01) |

### 1.7 The map pipeline

```
 source ──► maps/<id>/  (the package) ──► tools/map/validate.py
                │
                ├─► sim     MapWorld.Load(root, id) ──► IWorldQuery       any package, no code per map
                ├─► Unity   a scene builder per map ──► the scene         terrain, placements → prefabs, grass
                └─► player  Build copies AppData.PlayerFiles into StreamingAssets
```

| Map | Source → package | Scene |
|---|---|---|
| `maps/farmland` | the farmland pack's scene, exported by [`FarmlandExport.cs`] | the pack's scene itself |
| `maps/hunter-09` | [`import_track.py`] → `layout.json` → [`compile_track.py`] | built by [`HunterScene.cs`] |
| `maps/test-range` | [`make_test_range.py`] → `placements.json` | built by [`TestRangeScene.cs`] |

The package format is written down in `maps/farmland/README.md`; [`validate.py`] checks a package against it. The goldens are in `tools/map/golden/` and `tools/worldbench/golden/`.

### 1.8 The data files

| File | Read by | In the log header's hashes |
|---|---|---|
| `assets-src/drone/drone.json` | [`DroneSpec.cs`] | yes |
| `assets-src/tether.json`, `assets-src/surfaces.json`, `assets-src/physics_materials.json` | the tables in [`Tether/`] and [`Contact/`] | yes |
| `maps/<id>/map.json` and the files it lists | [`MapWorldLoad.cs`] | yes, as the world's hash |
| `assets-src/catalog.json`, `tools/assets/manifest.json` | the asset importer, the credits | no |
| `settings/Sky/sky_model.json`, `settings/Light/*.json` | the look | no |

A replay refuses a log whose hashes differ from the files it holds ([`FlightReplay.cs`]). So **a hashed file never gains a field for the app's sake**: app-side data goes into a file of its own.

## 2. The hub files and their unit order

These files are edited by most changes. No two units hold the same hub at once: on each, the units run in the order below, and a unit's file list is its fence. Feature work that needs a hub goes between two units or rebases on the one that is open.

| Hub | Unit order | What each unit does there |
|---|---|---|
| [`LogHeader.cs`] | 1.07 → 2.04 → 2.05 → 2.06 → 2.21 → 2.22 → 2.26 ◇ → 3.16 | 1.07 one host block, the sort lambda goes · 2.04–2.06 the retired switches' entries (read defaults stay) · 2.21 entries as a table, one tag registry · 2.22 one reflective coverage check · 2.26 the remaining switches grouped · 3.16 the self-test's entry |
| [`LogFormat.cs`] | 1.07 → 2.20 → 2.23 → 2.22 → 3.20 | 1.07 the phase histograms, format 72 → 73 · 2.20 step-record sections, one per subsystem · 2.23 the model history out, the model and format numbers in a file of their own · 3.20 a compact log |
| [`FlightCore.cs`] | 1.04 → 2.04 → 2.03 → 2.14 → 2.12 → 2.29 | 1.04 phase timing · 2.04 `FlightSetup` to its own file · 2.03 the batch runner · 2.14 contact sweeps and rotor rays in batches · 2.12 the wind's ground samples in one batch · 2.29 `Advance` as named phases |
| [`FiberLine.cs`] | 1.04 → 2.04 → 2.07 → 2.08 → 2.10 → 2.11 → 2.30 | 2.07 the contact pass as gather → ask → apply · 2.08 shape re-asks in batches · 2.10 node wind and drag as one batch · 2.11 the cuts' pass only where its inputs changed · 2.30 `Step` cut along its phases |
| [`FiberContacts.cs`] | 2.07 → 2.08 → 2.09 | 2.09 no re-ask of what did not change |
| [`WindBatch.cs`] | 2.01 → 2.02 → 2.03 | pacing policy · thread policy · the batch runner |
| [`WindField.cs`] | 2.06 → 2.10 → 2.12 | 2.06 the wind's retired switches |
| [`ContactModel.cs`] and its partial | 2.05 → 2.14 → 2.26 ◇ → 2.31–2.33 ◇ | 2.05 the contact's retired switches · 2.31–2.33 the file cut along its phases, in series |
| the stems and strikes in [`Contact/`] | 1.04 → 2.05 → 2.13 | 2.13 the stems' rebuild off the step's path |
| every hot file of the step, for its attributes | 2.16, then 2.30 and 3.17 | 2.16 checks off and inlining on in the measured loops · 3.17 the cast sweep |
| [`GoldenFlights.cs`] and the scenario sources | 1.06 → 1.15 → 2.04 → 2.05 → 2.06 → 2.24 → 2.25 → 2.27 | 1.06 categories · 1.15 the scenario library · 2.24 goldens as data · 2.25 one builder for the user's flight · 2.27 one accessor for test data |
| [`FlightSession.cs`] | 1.10 → 2.01 → 2.02 → 2.18 → 2.25 → 2.43 → 3.09 → 3.10 | 1.10 the host block filled · 2.18 Park as the default, if measured no worse · 2.43 the flight readout · 3.09 the stick-source seam · 3.10 Windows-only code out |
| [`AppFlow.cs`], and the smoke assembly after 2.35 | 2.34 → 2.35 → 2.38 → 2.42 → 3.11 → 3.12 · smoke: 3.09 → 3.04 → 3.15 | 2.34 scripted runs ignore focus · 2.35 the smoke test out · 2.38 launch options · 2.42 app commands · 3.11 app paths · 3.12 lifecycle |
| [`FlightScene.cs`] | 2.36 → 2.37 → 2.38 → 2.40 → 2.42 → 2.43 → 3.09 | 2.36 the view seam · 2.37 the field latch and the HUD split off · 2.40 map features from the catalog |
| [`Build.cs`] | 1.11 → 1.14 → 2.15 → 2.40 → 3.04 → 3.13 → 3.15 | 1.11 the simbench entry · 1.14 the floating-point contract set and scanned · 2.15 the C++ configuration · 3.04 the variant keep-list · 3.13 an entry per target · 3.15 pipeline-state warm-up |
| `settings/URP-*.asset` and the renderer assets | 1.08 → 1.13 → 2.46 → 3.01 | 1.08 variant axes nothing draws · 1.13 compile cost per variant · 2.46 the scene-effects feature · 3.01 the tier table |
| the lit shaders | 1.13 (only if its chosen route edits their pragma blocks) → 2.45 → 3.08 ◇ | 2.45 one keyword block · 3.08 one lit path for the rain |
| [`WetLook.cs`] | 2.36 → 2.46 → 3.08 ◇ | |
| [`FeedFeature.cs`], [`FpvCamera.cs`] | 2.47 → 3.01 → 3.14 | 2.47 the optical slot · 3.14 the capability gate |
| [`PlantField.cs`] | 2.02 → 2.43 → 3.14 | |

## 3. The extension recipes

Each table is one recipe twice: what a change touches today, and what it will touch.

### 3.1 A new physics effect in the step

| Step | Today | Target |
|---|---|---|
| The effect | a new class under `sim/<area>/` | the same |
| Its numbers | a section of `drone.json` with its reader and `Build…()` in [`DroneSpec.cs`], or rows in `tether.json` or `surfaces.json` | the same |
| Switching it on | a field on `FlightSetup` (in [`FlightCore.cs`]), plus a boolean that keeps the previous law flyable; then each place that assembles a flight: `SessionSetup.Build` ([`FlightSession.cs`]), [`ScriptedFlight.cs`], `GoldenFlights.PoweredSetup`, flightbench's cases | one line in the one builder for the user's flight: target (unit 2.25). `FlightSetup` in its own file, and a switch only where a test needs the known-wrong law: target (units 2.04–2.06) |
| In the step | a nullable field, a constructor block, one call at the right place in `Advance`, a `Guard` | one call in its named phase, its inputs and outputs stated: target (unit 2.29). Its time shows per phase in every log: target (units 1.04, 1.07) |
| State and trace | `FlightState`, [`StepTrace.cs`] | the same |
| The step record | [`LogFormat.cs`]: `BuildStepFields`, `EncodeStep`, `DecodeStep`, the size constants, a `…FieldsLogged` name list, `Version`, `ModelVersion` and its history note | its own section (fields, encode, decode) in a `…Log.cs` beside the subsystem: target (unit 2.20). Coverage by one reflective check, no name list: target (unit 2.22). The numbers in a file of their own, the history in `docs/physics/model-history.md`: target (unit 2.23) |
| The header | [`LogHeader.cs`]: `SetupFieldsLogged`, a `Tag…` constant, the write entry in `Encode`, the case and the default-when-absent in `Read`, `ToSetup` | one entry in the header's table beside its spec, its tag from the one registry, so a duplicate fails a test: target (unit 2.21) |
| Readers | [`FlightLogReader.cs`] (the dump); [`PoseFrame.cs`] or [`FeedSignals.cs`] if anything is drawn | the same |
| Tests | a scenarios file and a tests file in [`simtests/`]; the scenario file linked into `flightbench.csproj` and `replay.csproj`; a flightbench case and its mode; the list in [`StaticInitTests.cs`]; a golden re-record, its audit kept in [`GoldenFlights.cs`] | scenarios in the library, no link lines: target (unit 1.15). Test data through one accessor: target (unit 2.27). Golden hashes in `tools/flightbench/golden/*.txt`, the audit in `docs/reviews/golden-audits.md`: target (unit 2.24). `tools/test.ps1 fast` while working, `full` before the handoff: target (unit 1.06) |

Unchanged by the refactor: every golden re-record is audited case by case, and a new law is a new model number.

### 3.2 A new map

| Step | Today | Target |
|---|---|---|
| The package | `maps/<id>/` from a compiler written for that map (§1.7) | the same package format |
| Validation | [`validate.py`], edited where the map differs | the same |
| The scene | an editor script per map ([`HunterScene.cs`], [`TestRangeScene.cs`]), the scene, the build settings | `MapScene.Build(mapId)` for any package map; a pack's own scene stays a flagged case: target (unit 2.41 ◇) |
| Listing it | an entry in [`PlayMaps.cs`]; a constant, a factory and a file list in [`FlightWorlds.cs`]; the loop in `AppData.PlayerFiles`; the scene list in [`Build.cs`]; [`ProjectSetup.cs`]; [`MapStills.cs`] | one row in `maps/catalog.json` (id, card name, scene, start points, features); all of those loop over it: target (unit 2.40) |
| Its features | scene-name branches for grass and plants in `FlightScene.Attach` and [`FarmlandPlantDrawing.cs`] | features read from the catalog row: target (unit 2.40) |
| Its files in a player | `System.IO.File` on StreamingAssets ([`AppData.cs`], [`FlightSessionHost.cs`], [`MapWorldLoad.cs`], [`Terrain.cs`]) | one reader for packaged data, which the map loader takes: target (unit 2.39) |
| The sim | nothing per map; loader edits only for a new kind of content | the same |
| Tests | a world test file, a worldbench golden, the map's stills | the same |

The catalog is a file of its own, never a block in a `map.json`: map files are hashed into every log (§1.8).

### 3.3 A new look, drawn effect or shader tier

| Kind | Today | Target |
|---|---|---|
| A drawn effect in the flight (a view) | a class, wired by hand in [`FlightScene.cs`]: a field, its start, its per-frame call, its end. It reads the published pose, or takes objects from the core | one `IFlightView` and one line in the scene's list: target (unit 2.36). It reads the flight readout, never the core: target (unit 2.43) |
| A surface law (the wet look is the one today) | a `multi_compile` line and an include, in the right order, in each lit shader that should react (nine today); four wet copies of URP's Lit and Terrain Lit in `shaders/Wet/`; a generated variant collection ([`WetVariants.cs`]) and a `Resources` asset so a player carries them | one include in the shared keyword block: target (unit 2.45). One lit path and one registry for run-time material replacement: target (unit 3.08 ◇) |
| An extra pass over the scene | its own `beginCameraRendering` hook, choosing its cameras itself; the order between two effects is whichever subscribed first | one entry in the scene-effects feature's ordered list: target (unit 2.46) |
| A layer in the feed | a pass index, a keyword, fields on [`FeedOutput.cs`] and [`FpvCamera.cs`], lines in [`FeedFeature.cs`]; a keyword on the field pass multiplies its variants | one pass into the pre-sensor slot; the field pass keeps its one mix: target (unit 2.47) |
| A quality lever | a constant inside the feature that uses it (`FarmlandFeedDetail.FeedGrassDistance`, `FlightScene.NearPixelError`, `PlantPiecesView.DustDivisor`, `FeedFeature.LensLayerWidth`, `FeedSettings.sceneWidth`) | one line in the tier table, with what it changes on screen and the measurement that shows it: target (units 3.01, 3.02) |
| A tier | a URP asset and its renderer, an entry in `QualitySettings`, then hand edits in each feature that should react. Chosen by `-quality` and saved in `quality.json` ([`QualityPreset.cs`]); no screen sets it | a row in the tier table (`app/Feed/RenderTier.cs` and its asset) made of proven levers, each drop named; High is today's settings exactly: target (unit 3.01). The shader variants a build keeps are read from the tiers: target (unit 3.04) |
| What a tier may never drop | by convention: the feed's field size, constants and schedule, the OSD, whatever keeps the drawn ground equal to the touched ground, anything the physics drives | the list as tests: target (unit 3.03) |

### 3.4 A new input device

| Step | Today | Target |
|---|---|---|
| The device | a class that implements `IRadioDevice` ([`RadioDevice.cs`]: a blocking `Read` that stamps the report on arrival); `RecordedRadio` is the test double | a class that implements the one stick-source seam, `IStickSource`, tested headless with a recorded stream: target (unit 3.09) |
| Opening it | [`AppRadio.cs`] and [`CalibrateScreen.cs`] each construct the reader on `WinHid.OpenFirst` | registered in `AppRadio`, the app's input registry; the first connected source by priority flies: target (unit 3.09) |
| Mapping | [`IStickMap.cs`]: raw or calibrated axes to a `StickSample` | the same |
| Into the flight | the radio through `StickInbox`; the keyboard is a second, separate path through `FlightSession.Tick(keys)` ([`KeyboardSticks.cs`]) | the session takes a source and knows only the inbox; the keyboard and the smoke test's script are sources too: target (unit 3.09) |
| In the log | `InputSource` ([`ReportIntervals.cs`]), the device's name and its report intervals in the header | the same; a new `InputSource` value is a log-format note |
| Hints and keys | the hints are literals in the flight scene's `OnGUI`; the app's own keys are read from `Keyboard.current` in 11 files | each source brings its name and arm hint: target (unit 3.09). App commands in one place: target (unit 2.42) |
| OS code | the Windows HID calls ([`WinHid.cs`]) sit in an engine-free assembly that every target compiles | a Windows-only folder and assembly: target (unit 3.10) |

Rates, the throttle curve, smoothing and the failsafe belong to the core's flight controller: an input device never changes them.

### 3.5 A new setup option

| Step | Today | Target |
|---|---|---|
| The choice | a field on `FlightChoices` and its line in `Check` ([`FlightChoices.cs`]) | the same |
| Saving it | hand-written `SetupStore.ToJson` and `FromJson` | the one JSON store; a missing key takes its default, so older files load: target (unit 2.44) |
| The screen | a `Row` in `SetupScreen.Draw` ([`SetupScreen.cs`]) | the same: no table-driven screen is planned |
| Into the flight | the mapping in `SessionSetup.Build` ([`FlightSession.cs`]), and the host's log line | the mapping in the one builder for the user's flight: target (unit 2.25) |
| The look, if it shows | `FlightScene.Look` | the view that draws it: target (unit 2.36) |
| Checks | the smoke walk in [`AppFlow.cs`]; the session tests | a step of the smoke assembly: target (unit 2.35); the session tests |

If the option changes the physics it is also a physics effect (§3.1): it reaches the log's header through `FlightSetup`.

### 3.6 A new platform

| Concern | Today | Target |
|---|---|---|
| The build | one entry, `Fpv450.Build.Windows` in [`Build.cs`]; the data files are copied in after the build | an entry per target; data staged before the build where the target packages it: target (unit 3.13) |
| OS-only code | Windows calls inside engine-free assemblies, guarded at run time: [`WinHid.cs`], the timer period in [`FlightSession.cs`], [`HostIsa.cs`], [`LatencyTest.cs`] | a per-OS folder and assembly; the engine-free assemblies keep interfaces only: target (unit 3.10) |
| Pacing and threads | the flight and wind threads spin inside the core ([`FlightScheduler.cs`], [`WindBatch.cs`]); thread counts and priorities are set where each thread starts | the host picks the pacing policy: target (unit 2.01). One place decides the threads and offers a per-thread setup hook: target (unit 2.02). The worker count per device, 0 to 3, with the same results: target (unit 2.03) |
| Paths | `Application.persistentDataPath` read in six files; the log folder's default inside the core ([`LogStore.cs`]) | `AppPaths`; the log folder always comes from the host: target (unit 3.11) |
| Packaged data | read as files from StreamingAssets ([`AppData.cs`]) | one reader, so a host can serve them from an archive: target (unit 2.39) |
| Launch options | the command line, read in 24 files | parsed once, with a file as a second source: target (unit 2.38) |
| Lifecycle and display | no pause or focus handler; the window and vsync are set in [`AppFlow.cs`] | one `AppLifecycle` component, Windows as today: target (unit 3.12) |
| Input | Windows HID only | §3.4 |
| Rendering | D3D12 assumed in [`PsoLibrary.cs`]; float formats used without a check; no texture rule per platform | a capability gate with named fallbacks: target (unit 3.14). Pipeline-state warm-up on every API: target (unit 3.15). Texture rules per platform: target (unit 3.06). A tier for the device: §3.3 |
| Determinism | bit-exact between .NET and the Windows player; the floating-point contract rests on the compiler's defaults | the contract set and scanned in every build: target (unit 1.14). Checked casts and a self-test at each flight's start: target (units 3.16, 3.17). The goldens run in the player's compiler by simbench: target (unit 1.11) |
| Log size | the full step record, never pruned | a pruning policy, off by default on Windows: target (unit 3.19). A compact log that a PC expands: target (unit 3.20) |

A port then is one host folder, one build entry and one tier. The sim core and the session are not edited for it.

## 4. What holds through every recipe

**Keep as it is**
- `FlightCore.Advance`: a fixed order of direct calls. No plugin list, no virtual dispatch in the step.
- One sim assembly; the engine-free split and its tool mirrors.
- `IWorldQuery` and `FlightWorld`; `PoseBuffer`, `PoseFrame` and `FeedSignals` as the published read path; `IFeedSignals` on the feed's side; `IRadioDevice`, `IStickMap` and `StickInbox`.
- The data files and `DroneSpec`'s builders. Constants of the sim stay in code: moving one into JSON changes a hashed file and buys nothing.
- The asset pipeline (params → generator → importer → review sheet) and the third-party manifest.
- The screens' shape: a screen object whose `Draw` returns a choice.

**Hazards**
- **Hashed files** (`drone.json`, `tether.json`, `surfaces.json`, `physics_materials.json`, every `map.json` and the files it lists) gain no field in a refactor unit: the hash is in every log's header and a replay refuses a mismatch.
- **[`StaticInitTests.cs`] lists sim types by full name:** renaming a type or moving its namespace needs the list edited. A new runtime folder goes into `StepPurityTests.StepFolders`.
- **A Unity file moves with its `.meta`,** or scenes and prefabs lose their script references. `InternalsVisibleTo` names two test assemblies (§1.1).
- **The sim compiles as C# 9** for netstandard2.1 and under Unity: no newer language features.
- **lagprobe breaks on edits** at its text anchors in `FlightCore.cs`, `FiberLine.cs` and `FlightWorld.cs`, until unit 1.04.
- **"The tests pass" means "the same tests fail"** while known-red tests remain. Target (unit 1.01): the list is frozen in `docs/reviews/refactor-baseline.md`.

[`sim/`]: ../unity/Packages/com.fpv450.sim/Runtime/
[`simtests/`]: ../unity/Packages/com.fpv450.sim/Tests/
[`app/App/`]: ../unity/Assets/_Project/Scripts/App/
[`app/App/Session/`]: ../unity/Assets/_Project/Scripts/App/Session/
[`app/App/Plants/`]: ../unity/Assets/_Project/Scripts/App/Plants/
[`app/Feed/`]: ../unity/Assets/_Project/Scripts/Feed/
[`app/Feed/Core/`]: ../unity/Assets/_Project/Scripts/Feed/Core/
[`app/Feed/Editor/`]: ../unity/Assets/_Project/Scripts/Feed/Editor/
[`app/Fiber/`]: ../unity/Assets/_Project/Scripts/Fiber/
[`app/Input/`]: ../unity/Assets/_Project/Scripts/Input/
[`app/Input/Radio/`]: ../unity/Assets/_Project/Scripts/Input/Radio/
[`app/UI/`]: ../unity/Assets/_Project/Scripts/UI/
[`app/UI/Osd/`]: ../unity/Assets/_Project/Scripts/UI/Osd/
[`app/World/`]: ../unity/Assets/_Project/Scripts/World/
[`editor/`]: ../unity/Assets/_Project/Editor/
[`shaders/`]: ../unity/Assets/_Project/Shaders/

[`Math/`]: ../unity/Packages/com.fpv450.sim/Runtime/Math/
[`Control/`]: ../unity/Packages/com.fpv450.sim/Runtime/Control/
[`Flight/`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/
[`Contact/`]: ../unity/Packages/com.fpv450.sim/Runtime/Contact/
[`Wind/`]: ../unity/Packages/com.fpv450.sim/Runtime/Wind/
[`Tether/`]: ../unity/Packages/com.fpv450.sim/Runtime/Tether/
[`World/`]: ../unity/Packages/com.fpv450.sim/Runtime/World/
[`Log/`]: ../unity/Packages/com.fpv450.sim/Runtime/Log/

[`DetMath.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Math/DetMath.cs
[`StickInbox.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Control/StickInbox.cs
[`ReportIntervals.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Control/ReportIntervals.cs
[`FlightCore.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/FlightCore.cs
[`FlightScheduler.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/FlightScheduler.cs
[`StepTrace.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/StepTrace.cs
[`DroneSpec.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/DroneSpec.cs
[`PoseBuffer.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/PoseBuffer.cs
[`PoseFrame.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/PoseFrame.cs
[`FeedSignals.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/FeedSignals.cs
[`HostClock.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/HostClock.cs
[`DetJson.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Flight/DetJson.cs
[`ContactModel.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Contact/ContactModel.cs
[`ContactSpec.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Contact/ContactSpec.cs
[`WindField.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Wind/WindField.cs
[`WindBatch.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Wind/WindBatch.cs
[`FiberLine.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Tether/FiberLine.cs
[`CableChain.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Tether/CableChain.cs
[`FiberContacts.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Tether/FiberContacts.cs
[`IWorldQuery.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/World/IWorldQuery.cs
[`MapWorldLoad.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/World/MapWorldLoad.cs
[`Terrain.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/World/Terrain.cs
[`WakeGridWorker.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/World/WakeGridWorker.cs
[`LogFormat.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Log/LogFormat.cs
[`LogHeader.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Log/LogHeader.cs
[`FlightRecorder.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Log/FlightRecorder.cs
[`FlightLogReader.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Log/FlightLogReader.cs
[`FlightReplay.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Log/FlightReplay.cs
[`LogStore.cs`]: ../unity/Packages/com.fpv450.sim/Runtime/Log/LogStore.cs
[`GoldenFlights.cs`]: ../unity/Packages/com.fpv450.sim/Tests/GoldenFlights.cs
[`StaticInitTests.cs`]: ../unity/Packages/com.fpv450.sim/Tests/StaticInitTests.cs
[`StepPurityTests.cs`]: ../unity/Packages/com.fpv450.sim/Tests/StepPurityTests.cs

[`AppFlow.cs`]: ../unity/Assets/_Project/Scripts/App/AppFlow.cs
[`AppData.cs`]: ../unity/Assets/_Project/Scripts/App/AppData.cs
[`AppRadio.cs`]: ../unity/Assets/_Project/Scripts/App/AppRadio.cs
[`FlightScene.cs`]: ../unity/Assets/_Project/Scripts/App/FlightScene.cs
[`FlightSessionHost.cs`]: ../unity/Assets/_Project/Scripts/App/FlightSessionHost.cs
[`FlightFeedSignals.cs`]: ../unity/Assets/_Project/Scripts/App/FlightFeedSignals.cs
[`PlayMaps.cs`]: ../unity/Assets/_Project/Scripts/App/PlayMaps.cs
[`QualityPreset.cs`]: ../unity/Assets/_Project/Scripts/App/QualityPreset.cs
[`FarmlandPlants.cs`]: ../unity/Assets/_Project/Scripts/App/Plants/FarmlandPlants.cs
[`FarmlandPlantDrawing.cs`]: ../unity/Assets/_Project/Scripts/App/Plants/FarmlandPlantDrawing.cs
[`PlantField.cs`]: ../unity/Assets/_Project/Scripts/App/Plants/PlantField.cs
[`PlantPiecesView.cs`]: ../unity/Assets/_Project/Scripts/App/Plants/PlantPiecesView.cs
[`FlightSession.cs`]: ../unity/Assets/_Project/Scripts/App/Session/FlightSession.cs
[`FlightChoices.cs`]: ../unity/Assets/_Project/Scripts/App/Session/FlightChoices.cs
[`FlightWorlds.cs`]: ../unity/Assets/_Project/Scripts/App/Session/FlightWorlds.cs
[`PostFlight.cs`]: ../unity/Assets/_Project/Scripts/App/Session/PostFlight.cs
[`HostIsa.cs`]: ../unity/Assets/_Project/Scripts/App/Session/HostIsa.cs
[`IFeedSignals.cs`]: ../unity/Assets/_Project/Scripts/Feed/Core/IFeedSignals.cs
[`FeedFeature.cs`]: ../unity/Assets/_Project/Scripts/Feed/FeedFeature.cs
[`FeedOutput.cs`]: ../unity/Assets/_Project/Scripts/Feed/FeedOutput.cs
[`FeedSettings.cs`]: ../unity/Assets/_Project/Scripts/Feed/FeedSettings.cs
[`FpvCamera.cs`]: ../unity/Assets/_Project/Scripts/Feed/FpvCamera.cs
[`WetLook.cs`]: ../unity/Assets/_Project/Scripts/Feed/WetLook.cs
[`PsoLibrary.cs`]: ../unity/Assets/_Project/Scripts/Feed/PsoLibrary.cs
[`WetVariants.cs`]: ../unity/Assets/_Project/Scripts/Feed/Editor/WetVariants.cs
[`RadioDevice.cs`]: ../unity/Assets/_Project/Scripts/Input/Radio/RadioDevice.cs
[`IStickMap.cs`]: ../unity/Assets/_Project/Scripts/Input/Radio/IStickMap.cs
[`RadioReader.cs`]: ../unity/Assets/_Project/Scripts/Input/Radio/RadioReader.cs
[`KeyboardSticks.cs`]: ../unity/Assets/_Project/Scripts/Input/Radio/KeyboardSticks.cs
[`WinHid.cs`]: ../unity/Assets/_Project/Scripts/Input/Radio/WinHid.cs
[`LatencyTest.cs`]: ../unity/Assets/_Project/Scripts/Input/Radio/LatencyTest.cs
[`CalibrateScreen.cs`]: ../unity/Assets/_Project/Scripts/UI/CalibrateScreen.cs
[`SetupScreen.cs`]: ../unity/Assets/_Project/Scripts/UI/SetupScreen.cs
[`Feed.shader`]: ../unity/Assets/_Project/Shaders/Feed.shader

[`Build.cs`]: ../unity/Assets/_Project/Editor/Build.cs
[`ProjectSetup.cs`]: ../unity/Assets/_Project/Editor/ProjectSetup.cs
[`FarmlandExport.cs`]: ../unity/Assets/_Project/Editor/Farmland/FarmlandExport.cs
[`HunterScene.cs`]: ../unity/Assets/_Project/Editor/TestRange/HunterScene.cs
[`TestRangeScene.cs`]: ../unity/Assets/_Project/Editor/TestRange/TestRangeScene.cs
[`MapStills.cs`]: ../unity/Assets/_Project/Editor/Stills/MapStills.cs

[`tools/Directory.Build.props`]: ../tools/Directory.Build.props
[`tools/simcore`]: ../tools/simcore/
[`tools/feedcore`]: ../tools/feedcore/
[`tools/inputcore`]: ../tools/inputcore/
[`tools/simtests`]: ../tools/simtests/
[`tools/inputtests`]: ../tools/inputtests/
[`tools/feedtests`]: ../tools/feedtests/
[`tools/flightbench`]: ../tools/flightbench/
[`tools/worldbench`]: ../tools/worldbench/
[`tools/replay`]: ../tools/replay/
[`tools/radioprobe`]: ../tools/radioprobe/
[`tools/feedbench`]: ../tools/feedbench/
[`tools/lagprobe`]: ../tools/lagprobe/
[`tools/hullmass`]: ../tools/hullmass/
[`ScriptedFlight.cs`]: ../tools/replay/ScriptedFlight.cs
[`validate.py`]: ../tools/map/validate.py
[`compile_track.py`]: ../tools/map/compile_track.py
[`import_track.py`]: ../tools/map/import_track.py
[`make_test_range.py`]: ../tools/map/make_test_range.py
