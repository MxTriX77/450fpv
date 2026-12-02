# Design: r1-build-time

## Context

See proposal.md for why. The evidence is the graphics audit: §1.3 "The 88-minute build, measured", problem P2 "A shader change costs an hour or more of build", and its proposals B1 (the axes nothing draws), B2 (the wet terrain's real keyword sets), B3 (the compile cost per variant) and B5 (the variant report and budget). Its B4 (a keep-list from the tiers) and B6 (one lit path for the rain) are phase 3. The audits and the plan of works are the orchestrator's local planning files (`.claude/refactor/`, not in the repository), so they are cited by section name and not copied.

| Fact | Value | Label |
|---|---|---|
| The wet-look build | 88 min, 68 of them shader compiling on 16 compiler processes | measured |
| Shaders, and variants after stripping | 123 and 10,514 | measured |
| Variants compiled, and taken from the local cache | 4,850 and about 5,700 | measured |
| Shader compiling | 65,327 CPU-s | measured |
| The four wet copies of URP's lit and terrain shaders | 2,796 variants compiled, 51,208 CPU-s, 78.4 % | measured |
| CPU-s per fragment variant, shaders that declare the cluster light loop | 11 to 26 | measured |
| The same, lit shaders that do not declare it | 0.5 to 2.2 | measured |
| `Fpv450/Impostor` | 426 variants, 5,118 CPU-s, 12.0 CPU-s per variant | measured |
| URP's visible-light limit | 256 on desktop, 32 on mobile, 16 on low-end mobile | published (Unity's config package and manual) |
| Lights in the game | 1 | measured |
| Shadow × soft × SSAO corners the presets can reach | 2 of 8 | measured |
| A build from an empty `Library` | about 100,000 CPU-s, 1.7 to 1.8 h of shader compiling | derived |
| After 1.08 and 1.13 | about half the variants at about a tenth of the cost each: a shader stage of about 5 min | derived; assumed until 1.03's report measures it |

## Goals / Non-Goals

**Goals:** the shader stage's cost is printed by every build; it falls without one drawn pixel changing; the pilot gets builds sooner (gate R1).

**Non-Goals:** see the proposal. In addition, no hand-kept list of variants: what is stripped follows from a scan or from a measured route.

## Decisions

**1. The report comes first (1.03).** Every later claim is its table before and after. Variants after stripping do not depend on the cache, so they are the count to compare. CPU-seconds per variant are the cost to compare. Wall time is printed, but it depends on what the cache already held.

**2. An axis goes only when a scan proves nothing draws it (1.08).** Light cookies go off on the three URP assets only if no light in any scene or prefab has a cookie. Terrain holes go off only if no terrain has a hole; if one has, that axis stays and the report says where. "Strip unused post-processing variants" goes on. `WetVariants` lists only the keyword sets the project's terrains turn on. URP strips the holes axis from its own three terrain shaders only, so the wet copies keep theirs until phase 3's keep-list.

**3. Three routes, measured, one chosen (1.13).** Measured on `Fpv450/Impostor` with 1.03's report, on the same machine: (a) first; (b) if (a) does not bring a variant to 2 CPU-s or less (**assumed** bar: lit shaders without the cluster loop cost 0.5 to 2.2, measured); (c) only if the stills prove it, since it may move the sky's reflection. *Why (a) first:* Forward+ stays, so nothing in D-001, VIS-01 or PLT-01 moves. *Its cost:* the embedded package is re-applied at each Unity upgrade.

**4. A change of rendering path is recorded before it merges.** The chosen route gets a decision entry (planned as D-134). The plain Forward path supersedes "Forward+" in D-001, VIS-01 and PLT-01 and needs a MODIFIED delta on `unity-project`'s "Pinned editor and pipeline", written in this change first.

**5. The look is proven, not judged.** The stills are captured twice at the base commit first. A still that is byte-stable there must be byte for byte the same afterwards. A still that is not must keep its luma and fine-structure measures within its own base-to-base noise, which the report states. No reference comparison is re-judged, because nothing drawn changes. The captures are `FeedCapture.Stills`, `FeedCapture.Lens`, `WetStills` and the map stills; for 1.13 the test range, the farmland's 10 views and a rain view.

**6. The embedded package and the licence rule (D-089).** Route (a) puts a copy of a Unity package into `unity/Packages/`. Before it is pushed, 1.13 checks its licence against D-089 and pins it as that rule asks. If it may not be pushed, it stays in the local store and is linked into each checkout, or route (b) is taken.

**7. The budget** is a file the report reads. It is set from the report after 1.13, and the build script warns over it without failing the build. Whether the build worktree keeps its `Library`, whose shader cache is worth about 1.7 h of compiling (**derived**), is the orchestrator's decision with 1.03 (planned as D-139).

**8. The order on the shared files.** The URP assets and the renderer assets: 1.08, then 1.13, then phase 2 and phase 3 in the plan's order. The lit shaders: 1.13 only under route (c).

## Risks / Trade-offs

- [A change of rendering path moves the sky's reflection or the ambient light] → It merges only with the stills byte for byte, and with its decision entry.
- [The stills are not byte-stable from run to run] → Captured twice at the base first; the luma and fine-structure measures stand in, with the noise floor stated.
- [A stripped variant is drawn after all, in a view no still covers] → The scan decides, not a guess; a missing variant draws as the error shader, which the stills and the smoke test show. The strict check that makes a miss fail is phase 3's.
- [The embedded package is forgotten at a Unity upgrade] → The decision entry names the step, and the report's cost per variant shows the loss at the next build.
- [1.13's builds are long, and the Unity and GPU slots are single and shared] → Its builds queue; a GPU unit hands back "paused on GPU" when the pilot plays.
- [The gain is smaller than derived] → Gate R1 shows the measured figures, whatever they are; phase 3's keep-list is the next lever.

## Open Questions

- Whether the build worktree keeps its `Library` (see decision 7). It does not change the tasks.
