# Proposal: r1-build-time

**Owner:** tech-artist. **Reviewer:** qa-engineer. **Tier:** Standard (D-033); 1.13 is Fable's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 2: later changes to the graphics must be easier), and its gate R1, a faster build; VISION.md §3 (the look stays as realistic as it is: nothing drawn changes here). **Requirements:** PLT-01, VIS-01.

## Why

A player build with the wet look took 88 minutes, 68 of them compiling shader variants: 10,514 variants after stripping and 65,327 CPU-seconds. Every change to the look and every fresh worktree pays this, and every later unit of the refactor that needs a build waits behind it. Most of the cost is what one lit variant costs to compile under Forward+ in a game with one light, and variant axes that nothing draws.

## What Changes

- **A variant report and a budget** (unit 1.03, Quick, beside this change): per shader, the variants after stripping, the variants compiled and the CPU-seconds, read from any build log; the build script prints it and warns over budget.
- **The axes nothing draws go** (1.08): light cookies, terrain holes if no terrain has one, unused post-processing variants, and the wet terrain's keyword sets that no terrain turns on.
- **The compile cost per variant** (1.13): one measured A/B of three routes, then the chosen one:
  - (a) lower URP's visible-light limit through an embedded copy of its config package, with Forward+ kept;
  - (b) the plain Forward path;
  - (c) no cluster light loop in the project's own lit shaders.
- **Gate R1:** the pilot runs the build script and gets the build sooner.

## Non-goals

- No drawn pixel changes. A stripped axis or a route merges only with the stills byte for byte.
- No variant keep-list read from the quality tiers, and no strict variant matching in the smoke test: both are phase 3, after the tier table.
- No single lit path for the rain: conditional, phase 3.
- No change to what the Low and Medium levels draw.
- No change to the feed's shader. It is 0.4 % of the build; the "746 s" once read for it was a reading error.
- No change of rendering path without its own decision entry.

## Capabilities

### New Capabilities

- `shader-build-time`: how the player build's shader stage is measured and kept short without changing a drawn pixel: the variant report and its budget, only the axes that something draws, and a compile cost per lit variant that fits a game with one light.

### Modified Capabilities

None now. If 1.13 chooses the plain Forward path, `unity-project`'s requirement "Pinned editor and pipeline" (Forward+ at every level) gets a MODIFIED delta in this change before that route merges.

## Impact

- **New:** `tools/shader_report.py` with its test and a budget file; under route (a), an embedded copy of URP's config package in `unity/Packages/`.
- **Changed:** the three URP assets and the URP global settings asset; `WetVariants.cs` and `WetLookTests.cs`; `tools/build_latest.ps1`; under route (b) the three renderer assets, under route (c) the lit shaders' pragma blocks.
- **Decisions:** the chosen route is recorded (planned as D-134). The plain Forward path would supersede "Forward+" in D-001, VIS-01 and PLT-01.
- **Branches:** the units branch from the build branch and open their PRs into it; this change's planning files are on the trunk (D-131).
