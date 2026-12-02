# Proposal: r2-render-seams

**Owner:** tech-artist. **Reviewers:** qa-engineer, and a fresh code review and plan-conformance review for 2.47 (D-034). **Tier:** Complex for the feed's unit, 2.47; Standard for 2.45 and 2.46 (D-033). 2.46 and 2.47 are Fable's, 2.45 is Opus's (D-129).
**Motivated by:** D-130, the pilot's request of 2026-12-02 (goal 2: later changes to the graphics must be easier); D-026 (the feed stays a faithful port); VISION.md §3 (the analog feel and the realistic look stay exactly as they are: nothing drawn changes here). **Requirements:** VIS-01, REAL-01 to REAL-05 (the look that copies the references does not move).

## Why

Each look and each effect installs itself. A lit shader hand-copies URP's keyword block: 6 to 33 lines in each of 11 lit shaders and the 4 wet copies, and the wet look gave nine shaders the same few lines one by one. The two scene effects, the rain's extinction and the pieces with their dust, each hook the camera's rendering on their own and decide which cameras they draw on; their order is whichever subscribed first. And a new layer in the feed adds a pass index, a keyword, fields on two classes and lines in a method that sets about 45 uniforms by name, with the risk of a new keyword on the ported field pass, the one shader that must stay token for token and costs 94 CPU-seconds a variant to compile.

## What Changes

- **One keyword block for every lit shader** (unit 2.45): the lit shaders and the wet copies pull one include in place of their hand-copied lines, each shader's keyword set unchanged; the surface law's include-order rule is checked in one place.
- **One owner for the scene's extra passes** (2.46): one renderer feature holds the ordered list (the pieces, the dust, the rain's extinction) and the rule for which cameras get them. Today's order is found and written down first.
- **One slot for optical layers ahead of the sensor** (2.47): the lens layer generalised, so a new optical layer adds a pass into the pre-sensor layer and never a keyword on the field pass. The ported chain is not touched.

## Non-goals

- No drawn pixel changes, dry or wet, in the flight view or in noclip. Each unit merges only with the stills byte for byte.
- The ported analog chain does not change: the encode, field and output passes, their constants, their schedule and the OSD (D-026).
- No new look, effect or optical layer is added. These units make the place the next one goes.
- No variant is added or removed: the shader report's table is the same before and after. The keep-list read from the quality tiers is phase 3.
- No single lit path for the rain, and no registry for run-time material replacement: both are conditional, phase 3.
- No quality tier changes: the tier table is phase 3.
- The rendering path is whatever `r1-build-time` 1.13 chose. It is not reopened here.

## Capabilities

### New Capabilities

- `render-seams`: where a look, a scene effect and an optical layer plug in: one keyword block for lit shaders, one ordered owner for the scene's extra passes, and one slot for optical layers ahead of the feed's sensor.

### Modified Capabilities

None. `analog-feed`, `farmland-look` and `rain-on-camera` are still deltas of open changes; nothing they require changes, and the feed's ported output is untouched.

## Impact

- **New:** a keyword include and a surface-law include in the shaders folder; a scene-effects renderer feature; the written order of today's extra passes, in this change's folder.
- **Changed:** the project's lit shaders, the four wet copies and the pack's own three shaders (their keyword lines only); `WetLook.cs` and the pieces' view (their camera hooks go); the renderer assets and the feed's setup script (the feature is added); `FeedFeature.cs`, `FeedOutput.cs`, `FpvCamera.cs` and passes 3 and 4 of `Feed.shader`.
- **Branches:** the units branch from the build branch and open their PRs into it, and this change lives there too (D-131).
