# Design: r2-app-seams

## Context

See proposal.md for why. The evidence, by audit and section name (the audits and the plan of works are the orchestrator's local planning files in `.claude/refactor/`, not in the repository, so they are cited and not copied):

- **Architecture audit:** §1.1 "The module map" (where the engine-free core meets Unity; the sideways leak), §1.2 "Coupling hot spots", §1.3 "Extension points today", §1.5 (the smoke test and focus), problems P3, P6 and P8, proposals T7, U1 to U5, U10 and S5.
- **Mobile audit:** §1.4 rows W10 (the command line) and W14 (keyboard and mouse only), §1.6 "Build pipeline and smoke test", proposal MOB-4 (its launch options).

| Fact | Value | Label |
|---|---|---|
| The app's flow file | 1,500 lines; the smoke test is 1,150 of them, its walk one coroutine of 919 lines | measured |
| The flight scene | 805 lines: it wires each view by hand and holds the camera's field latch (about 120 lines), the keys, the pause and summary screens, the look and the wet look | measured |
| App commits that touched one of the two | 44 % of 142 in one month | measured |
| Recent look features that edited the flight scene | 4 of 4 | measured |
| Command-line reads | 38 in 24 files: 18 in 8 player files, 20 in 16 editor files | measured (recounted for this change on the build branch) |
| Files that read the keyboard | 11, with 16 reads; 4 of them are the smoke walk's queued key presses | measured |
| Reads of the live flight core from the app | 20: 16 in the smoke walk, 3 in the flight scene, 1 in the plants, which then takes the wind, the world's queries, the contacts' cover sets, the line and the rain | measured |
| The app's EditMode assembly | 46 tests in 126 s; 4 of them take 80 %: the proofs that the log is the same with a drawn part on, and the player-files check | measured |
| Scripted runs and focus | they already run in the background; the walk still presses keys by queued keyboard events, and the project has no Input System settings asset | measured |
| Why the presses fail unfocused | with the default background behaviour the keyboard device is disabled while the window is not focused | assumed (both audits' guess; 2.34 confirms it first) |
| Profile stores | four hand-written, with the same save code; one store since 2.44 | measured |

## Goals / Non-Goals

**Goals:** a new drawn part is one class and one line; a scripted check is not in the shipping flow; options and commands each have one source a phone can replace; the drawn side cannot reach the flight core.

**Non-Goals:** see the proposal. In addition, no screen's look or wording changes, and no stick or physics path is touched.

## Decisions

**1. One unit at a time on each of the two hub files.** The flow file: 2.34, 2.35, 2.38, 2.42. The flight scene: 2.36, 2.37, 2.38, then `r2-map-catalog` 2.40, then 2.42, 2.43. The smoke test moves out first, so every later unit edits a flow file a quarter of its size.

**2. Confirm the focus guess before changing anything** (2.34). One smoke run with its window behind another, on today's build, with the failing checks read. If the queued key presses are what fails, scripted runs set the Input System's background behaviour so the device stays live; if something else fails, the unit reports it and stops. The lasting fix is 2.42: the smoke script then gives commands and presses no key.

**3. The smoke test's own assembly** (2.35). It is a player assembly, since the smoke test runs in the built player. The flow exposes a small driver (play, choose, fly, back to the menu, the state), and the walk is cut into steps: the menu, the keyboard flight, the stand flight, the crash, the house, the hills, the leg shots. The checks are moved, not rewritten: the `[Smoke] ok` lines before and after are compared as text, with the figures that vary from run to run masked.

**4. The view interface** (2.36; written here, applied by Opus). A drawn part of the flight implements three calls:
- `Begin(flight)`: a new flight. It gets one context value: the flight's drawn model, the drone's spec, the setup, the seed and the flight's readout.
- `Draw(pose, frame)`: one drawn instant. `frame` says which instant it is, the display frame's or a field's latched one, and carries what the views already take today: the exposure, the field's start, the pose buffer, the feed's settings and signals, and whether the chase view is on.
- `End()`: the flight's drawn things go: at a restart, at the wait for the radio, at the scene's end.

The rules that keep the picture the same:
- **The scene keeps one list, in today's call order** (the line, the legs, the props, then the lens, the plants, the wet look and the map marker). Each call walks the list in that order.
- **A view takes the flight only through the context.** It holds no reference to the scene.
- **A view that needs nothing in a call does nothing there.** The props' per-row read at a field stays inside the props' `Draw` for a field's instant.
- A new drawn part is then one class and one line in the list.

If a view's need does not fit these three calls, the unit hands back with the case; it does not widen the interface on its own.

**5. The scene's split** (2.37): the camera's field latch and the HUD (the keys' hints, the pause and summary screens) become two classes. The scene keeps the pose and the list. This is a move: the frames must be the same.

**6. "Look-identical" is proven on frames.** The smoke run's shots at a fixed seed with the feed's noise off, before and after. They are captured twice at the base first: a shot that is byte-stable there must be byte for byte the same afterwards; one that is not must keep its luma and fine-structure measures within its own base-to-base noise. The three tests that prove the log is the same with a drawn part on must pass, and the app's EditMode tests.

**7. Launch options** (2.38) are parsed once into one typed value that features read. A file in the profile folder is a second source, read first and overridden by the command line, so a device with no command line can still be told to run the smoke test. All 24 files move to the one parser. Of those, 16 are editor files whose flags are the arguments of batch methods: they read the same parser, but only the player's 18 reads are launch options with a file source. `Build.cs` is among the editor files, so 2.38 takes it between `r2-step-speed` 2.15 and `r2-map-catalog` 2.40.

**8. App commands** (2.42; the interface written here, applied by Opus).
- **A command** is a named intent of the app: view, restart, map, noise, sticks overlay, pause, back, the menu's left, right and confirm, and the review scenes' keys.
- **A source** fills the frame's set of commands. The keyboard source is the only one today; touch buttons and the smoke script are sources later.
- **A feature asks the set**, never a device.
- **The keyboard is read in three places, and a test lists them:** the keyboard command source, the keyboard's stick device (the development fallback, which phase 3's stick-source seam takes), and the noclip camera's movement, which stays desktop tooling. Every other read of the keyboard fails the test.
- **A command never carries a stick.** The stick path stays on its own thread and its own clock (INP-04).

**9. The flight readout** (2.43) is one interface in the sim core that exposes exactly what the drawn side reads today: the wind's readers for the plants, the world's queries, the contacts' cover sets, the line's table, the rain's rate, the legs' damage spec. Each member states that it is safe to call from the render thread while the flight steps, and why. The views get it in the view interface's context. No step code changes.
- **The session's flight core becomes internal** to the session's assembly. That assembly names its friends in one place: the test assemblies and the smoke assembly, which check the core's state by design. The app's own assembly, where the drawn side lives, is not a friend, so a drawn part that reaches for the core does not compile.
- **Its proof** is the three long tests that the log is the same with a drawn part on, the goldens, and a build.

**10. Two follow-ups of 2.44** (merged). The calibration store's four callers still use its throwing load, and two rain mappings are left outside the one mapping. They are placed where a later unit already holds the file:
- 2.42 holds the flow file and the Play screen: there the flow's, the Play screen's and the Calibrate screen's calibration loads take the tolerant load, and the setup screen's rain names come from the one mapping.
- `r2-law-switches` 2.25 holds the session file: the session's calibration load and its rain mapping go there.

**11. The rain build is in.** The wet look, the lens view and the pieces' view came into the build branch with the rain build's merge, so 2.36 implements the interface for them from the start and nothing here waits for that merge.

**12. The proofs need a build.** The smoke test runs in the built player, so every unit whose proof is the smoke test queues for Unity and for a GPU slot, one at a time.

## Risks / Trade-offs

- [The interface moves a draw call and a frame changes] → The list keeps today's order; decision 6's shots and tests.
- [The smoke test's checks change while they move] → The `[Smoke] ok` lines compared as text, before and after.
- [A scripted run still depends on focus after 2.34] → It is confirmed by a run behind another window; 2.42 removes the keyboard from the script altogether.
- [The readout hides a race the old access had] → Each member states its thread rule; the three long tests fly with every drawn part on; no step code changes.
- [A friend assembly list grows into a second public door] → It names test and smoke assemblies only, in one place, and QA reads it.
- [Feature work lands in the two hub files meanwhile] → One unit at a time, small units, rebases; announced short pauses on those files are the working default (D-130).
- [The Unity and GPU slots are single and shared] → A unit hands back "paused on GPU" when the pilot plays; code is written in parallel and queues for its runs.

## Open Questions

- Whether the smoke test's verdict should also be written to a result file is left for the port. It does not change the tasks.
- The calibration callers could instead move with phase 3's paths unit, which rewrites the same three lines. They are placed in 2.42 so they are not left for a later phase; the orchestrator may move them.
