# Design: r2-render-seams

## Context

See proposal.md for why. The evidence is the graphics audit: §1.1 "The pipeline, as built", §1.3 "The 88-minute build, measured", §1.4 "How a look, an effect or a material is added today", problem P5 "Each look and effect installs itself", and its proposals S1 (one keyword block), S2 (one owner for the scene's extra passes) and S3 (one slot for optical layers ahead of the sensor). Its S4 (one registry for run-time material replacement) is conditional and in phase 3. The audits and the plan of works are the orchestrator's local planning files (`.claude/refactor/`, not in the repository), so they are cited by section name and not copied.

| Fact | Value | Label |
|---|---|---|
| Lit shaders that hand-copy URP's keyword block | 11 (8 of the project's, 3 of the pack's) and the 4 wet copies; 6 to 33 lines each | measured |
| Shaders the wet look gave the same lines | 9, by 3 to 6 lines each | measured (its merge) |
| Files that hold the wet look | 18 | measured |
| The wet law's include rule | it must come before URP's lighting include, and it redefines two URP functions by macro | measured (the code) |
| Scene effects that hook the camera's rendering themselves | 2: the rain's extinction, and the pieces with their dust | measured |
| Their order | both sit before post-processing; the order is whichever subscribed first | measured (the two subscription sites) |
| The feed's passes | encode, field (the ported chain at 1920 × 287), output; with water on the lens three more: the scene in linear light, the lens pass into a 480 × 270 layer, and the field pass's one lens mix | measured |
| What a feed layer adds today | a pass index, a keyword, fields on two classes, and lines in a method that sets about 45 uniforms by name each frame | measured |
| The field pass's compile cost | 94 CPU-s a variant | measured (the build's log) |
| Pragmas inside an include | supported by the include-with-pragmas directive | published (Unity's manual) |
| Lights in the game | 1 | measured |

## Goals / Non-Goals

**Goals:** a new surface look is one include; a new scene effect is one entry in an ordered list; a new optical layer is one pass into the pre-sensor layer. None of them touches the ported analog chain.

**Non-Goals:** see the proposal. In addition, no reference comparison is re-judged, because nothing drawn changes: each proof is the same picture before and after.

## Decisions

**1. The picture is proven, not judged.** The stills are captured twice at the base first. A still that is byte-stable there must be byte for byte the same afterwards. A still that is not must keep its luma and fine-structure measures within its own base-to-base noise, which the handoff states. The captures are the feed stills, the lens stills, the wet stills and the map stills; 2.46 adds one still with rain and dust in the same frame.

**2. One keyword block, each shader's set unchanged** (2.45). One include in the shaders folder holds URP's keyword lines as named blocks, pulled in with the include-with-pragmas directive. A shader pulls the blocks that make exactly the set it has today. Where a shader's set differs from the others', the difference becomes a named block or stays in the shader with its reason. The proof that no set changed is the shader report (`r1-build-time` 1.03): each shader's variants after stripping are the same in a build before and a build after.

**3. It waits for the rendering path** (`r1-build-time` 1.13), so the block is written once: one of that unit's routes edits the same pragma lines.

**4. The surface law is a second include.** The wet law is the one surface law today. Its rule, that it comes before URP's lighting include, is checked in one place: a test reads each lit shader and fails if the order is wrong. The pack's own three shaders are in the repository and get the same lines as the project's.

**5. Find today's order before owning it** (2.46). The two effects' order is an accident of which subscribed first. The unit first captures one frame of a rain flight with dust and writes the passes' order down in this change's folder. Then one renderer feature holds that order as a list and the rule for which cameras get the passes; the two static hooks go. The feature is added to the renderer assets and to the feed's setup script. A new scene effect is then one entry with its place in the order.

**6. One slot ahead of the sensor** (2.47). The lens layer is the one optical layer today: its passes write a pre-sensor layer, and the field pass mixes that layer in once. The unit makes the layer's passes a list, in order, scheduled in one place. The field pass keeps its one lens mix and gets no new keyword: a new optical layer adds a pass into the pre-sensor layer.

**7. What 2.47 may not touch.** The encode, field and output passes of `Feed.shader`, their constants and their schedule, and the OSD: the ported chain (D-026). Its diff of the shader holds lines of passes 3 and 4 only. The feed shader's variant count must be the same before and after.

**8. 2.47 waits for the frame's GPU time per pass** (`r1-measurements` 1.16), which also pays the lens passes' cost that `w21-rain-on-camera` still owes on AC power. The passes are measured as they are before they are rearranged, and 1.16's table before and after shows the rearrangement cost nothing.

**9. The rain build is in.** The wet copies, the wet look, the pieces' view and the lens passes came into the build branch with the rain build's merge, so nothing here waits for that merge.

**10. The order on the shared files.** The lit shaders: `r1-build-time` 1.13 (one of its routes only), then 2.45. `WetLook.cs`: `r2-app-seams` 2.36, then 2.46. The pieces' view: `r2-app-seams` 2.36, then 2.46, then `r2-app-seams` 2.43. The renderer assets: `r1-build-time` 1.08 and 1.13, then 2.46. The feed's feature and camera: 2.47, then phase 3. None of these files is shared with the sim's lanes, so the three units take any free slot and queue for the GPU.

## Risks / Trade-offs

- [The shared block adds a keyword to a shader and its variants grow] → The shader report's table, shader by shader, before and after; a difference stops the merge.
- [The include's order changes what the wet law redefines] → The order test; the wet stills byte for byte.
- [The owned order differs from the accidental one] → The order is captured first and written down; the rain-and-dust still before and after.
- [The feed's ported output moves] → 2.47's fence is passes 3 and 4; the feed stills and the lens stills byte for byte, dry and wet; the feed's own tests.
- [The stills are not byte-stable from run to run] → Captured twice at the base first; the luma and fine-structure measures stand in, with the noise floor stated.
- [A capture view misses a pixel that moved] → 2.46 adds the rain-and-dust view; the smoke test's shots run in every build.
- [The Unity and GPU slots are single and shared] → A unit hands back "paused on GPU" when the pilot plays.

## Open Questions

- Whether the scene-effects feature also takes the cameras' rule for the noclip view's feed is 2.46's to settle from what it finds. It does not change the tasks.
