# Proposal: r2-app-seams

**Owner:** game-developer. **Also building:** physics-engineer (the flight readout, 2.43). **Reviewers:** qa-engineer; a fresh code review and plan-conformance review for 2.43 (D-034). **Tier:** Standard (D-033), 2.43 Complex. The view seam's and the commands' interfaces are written here on Fable and Opus applies them; 2.43 is Fable's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 2: later changes must be easier; goal 3: a starting ground for phones, with on-screen controls first); VISION.md §3 (the app stays simple: nothing the pilot sees changes here) and §4 (the game app is its own module, beside the map and the physics). **Requirements:** TST-01, INP-04.

## Why

Two files are edited by almost every app change: the app's flow and the flight scene. In one month 44 % of the app's commits touched one of them. The flow file is also the whole smoke test, a 919-line coroutine inside the shipping assembly that reaches into the flow's private state. The flight scene wires every drawn part by hand and also holds the camera's field latch, the keys, the pause and summary screens and the look. Every recent look feature edited it.

There is no seam for the things a phone changes first. Options come only from the command line, read in 24 files; a phone has none. The app's keys are read from the keyboard in 11 files; a phone has touch. And the drawn side takes live objects out of the flight core from the render thread, which is safe today only because long tests say so.

## What Changes

- **Scripted runs ignore window focus** (unit 2.34, Quick, beside this change): the guess about why they do not is confirmed first.
- **The smoke test out of the app's flow** (2.35): its own assembly, the walk cut into steps, and a small driver on the flow.
- **A view seam in the flight scene** (2.36): a drawn part of the flight is one class behind one interface, and the scene keeps a list.
- **The flight scene split** (2.37): the camera's field latch and the HUD become classes of their own.
- **Launch options parsed once** (2.38), with a file in the profile folder as a second source.
- **App commands** (2.42): one place turns input into commands. The keyboard is the first source; touch buttons and the smoke script can be others.
- **A read-only flight readout for the drawn side** (2.43): the plants, the pieces, the lens and the line's view read the flight through it, and the session's flight core stops being public.
- **One JSON store with a tolerant load** (2.44, Quick, merged): its two follow-ups are placed in later units.

## Non-goals

- Nothing drawn changes, and no physics result changes: the flight's log is the same with every drawn part on.
- No touch control, no on-screen stick and no phone screen is made. These units make the places they will plug into.
- The stick path is not touched: app commands never carry a stick (INP-04). The one stick-source seam is phase 3.
- No screen is redesigned and the menus stay IMGUI.
- The app's paths in one place, and the lifecycle component, are phase 3.
- The smoke test's verdict as a result file is left for the port: nothing on Windows needs it.
- Folders are not moved to match owners here: that is phase 3, last and alone.

## Capabilities

### New Capabilities

- `app-seams`: the app's extension points: the smoke test as its own assembly driving the app, the flight view interface, launch options, app commands, the read-only flight readout, and one tolerant store for the profile's files.

### Modified Capabilities

None. `app-flow` and `play-maps` are still deltas of open changes; nothing they require changes.

## Impact

- **New:** a smoke assembly, the view interface, two classes cut from the flight scene, the launch options and their file source, the app commands and their keyboard source, the flight readout interface in the sim core.
- **Changed:** `AppFlow.cs` and `FlightScene.cs` (each by one unit at a time), the views, the 24 files that read the command line, the 11 that read the keyboard, the plants, the lens view and `FlightSession.cs`.
- **Branches:** the units branch from the build branch and open their PRs into it, and this change lives there too (D-131).
