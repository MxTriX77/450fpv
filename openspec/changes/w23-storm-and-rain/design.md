# Design: w23-storm-and-rain

## 1.6 Steep drops drawn (task 1.6, tech artist)

D-147: each flight draws its lens as bare glass or a water-repellent coating at a drawn wear (task 1.5). On a coating a drop stands as a steep bead, and the feed's drawing (`Feed/Core/LensMap`, the lens passes of `Shaders/Feed.shader`) could not hold one: the map took receding angles under 90° only and described every cap as a height over the glass. This section says how a cap at any angle is held and drawn, by Snell's and Fresnel's laws through the pass's pupil rays, and how a bare lens stays drawn exactly as before.

- **Labels:** published, derived, assumed, numerical, as in `docs/reference-notes/lens-drops.md`.
- **Hand numbers:** `tools/feedbench/handcalc/lens_drops_steep.py`, quoted as "hand". Its output is the source of every derived number below.
- **Read from 1.5:** `LensWater.Spec` is the flight's drawn lens (`RecedingAngle`, `AdvancingAngle`); `LensView` already builds the map from `Spec.RecedingAngle`, so it does not change. A drop is still `Radius` and `Height` with tan(θ/2) = Height/Radius, now up to the advancing angle, so Height can exceed Radius.

| Lens (1.5's numbers) | Receding | Advancing |
|---|---|---|
| Bare glass | 20° | 50° |
| Coating, worn out | 29° | 79° |
| Coating, fresh | 97° | 109° |

### 1. A cap at any angle (derived)

A drop's water is a segment of a sphere over its patch of radius r, at any contact angle θ, past a hemisphere as well:

> h = r·tan(θ/2), R = (r² + h²)/2h = r/sin θ, the sphere's centre at h − R = −R·cos θ over the glass, V = π·h·(3r² + h²)/6

Under 90° the centre lies under the glass and the cap is widest at its contact line. Past 90° the centre lies over the glass, the bead is widest at its equator (radius R, at the centre's height) and overhangs dry glass between r and R.

| θ | h / r | R / r | centre / R | V / r³ | r for 0.1 mm³ | r for 1 mm³ |
|---|---|---|---|---|---|---|
| 20° | 0.176 | 2.924 | −0.940 | 0.280 | 0.710 mm | 1.529 mm |
| 29° | 0.259 | 2.063 | −0.875 | 0.415 | 0.622 | 1.340 |
| 50° | 0.466 | 1.305 | −0.643 | 0.786 | 0.503 | 1.084 |
| 79° | 0.824 | 1.019 | −0.191 | 1.588 | 0.398 | 0.857 |
| 97° | 1.130 | 1.008 | +0.122 | 2.532 | 0.341 | 0.734 |
| 109° | 1.402 | 1.058 | +0.326 | 3.645 | 0.302 | 0.650 |

Hand: the water of a 109° cap summed by discs is 3.64494 r³ against the formula's 3.64494 r³.

### 2. Where a height over the glass stops describing a cap (derived)

Today's map holds, per texel, the distance to the contact line and the surface's slope and curvature, and the pass bends each ray at the slope found straight over the ray's point on the glass. Three things end that:

| | 20° | 29° | 50° | 79° | 89° | 97° | 109° |
|---|---|---|---|---|---|---|---|
| The rim's slope, tan θ | 0.36 | 0.55 | 1.19 | 5.14 | 57 | none | none |
| A ray's shift in the water before it meets the surface, at most | 0.07 r | 0.10 r | 0.18 r | 0.32 r | 0.38 r | 0.44 r | 0.54 r |
| A ray from dry glass meets the cap | no | no | no | yes | yes | yes | yes |

- **Past 90°** the surface has two sheets over the glass between r and R, and its slope is infinite at the equator. No height or slope exists there.
- **The shift:** the steepest ray of the picture meets the glass 28.74° from its normal (hand: the picture's border, the pupil's rim), 21.15° in the water. Over a cap of height h it lands up to h·tan 21.15° from where the height field looks for its slope. Lens-drops.md §8 leaves this out for the 20° caps; at 97° it is 0.44 r.
- **Rays from dry glass:** a cap steeper than 90° − 28.74° = 61.3° turns a part of its surface down toward a leaning ray, which leaves dry glass, enters the cap from the air and crosses it. Under a bead's overhang every ray does.

### 3. What replaces it: the cap itself (derived; the layout numerical)

A steep lens's map holds, per cell, the cap whose outline is nearest: its sphere. The pass then meets that sphere with each ray, so no height, slope or curvature is stored or interpolated.

- **A cell** is two texels side by side (94 × 47 µm, 96 × 192 cells over the clear square; numerical). The map stays `LensMap.Size` square RGBA floats, so its texture and upload do not change.
  - Texel A: the cap's centre from the cell's centre (X, Y, mm), the sphere's centre over the glass (mm), the patch's radius (mm; 0 for dry glass). The patch's radius is held and not the sphere's: a sheet an impact has just spread is a cap of a sphere metres across, and R² less the centre's height squared would lose the patch in single precision. The pass takes R as √(patch² + centre²) and the ray's quadratic from the contact line (numerical).
  - Texel B: the cap's stretch (three numbers, below), and the distance from the cell's centre to the cap's outline (mm, + inside), which decides between two caps reaching one cell.
- **A sliding drop's cap** is today's: the round cap's surface over an elliptical patch e times as long as wide, which is an ellipsoid with half-axes R·√e, R/√e and R. Under the stretch S = a·aᵀ/√e + (1 − a·aᵀ)·√e of the glass's two directions (a the long axis; S symmetric, det 1) it is the sphere of radius R again. The pass intersects in the stretched frame, where the ray stays a line, and takes the true surface's normal as S·(p − c). A round drop has S = 1.
- **The outline** is the cap's widest circle: the contact line under 90°, the equator past it.
- **The reach:** a ray leaning α toward a cap can meet it from up to (R + z_c·sin α)/cos α − outline past the outline (derived; z_c the centre's height). The map writes each cap that far out, at α = 30° (numerical: over the steepest 28.74°), plus a ray's share of the pupil (0.131 mm) and half a cell's diagonal (52 µm). It is none for a cap under 90° − α, whose surface nowhere faces the ray. Hand: none at 50°, 0.063 R at 79°, 0.225 R at 97°, 0.343 R at 109°.
- **Laid over the dome as today:** the cap's place along the glass and its centre's height are taken in the glass's own axes at each ray's point (its normal and its two directions along X and Y), so the contact angle is against the local glass, as the height field's slope was.
- **A trail's pearls** follow from the same laws at any angle: the rivulet's section (θ − sin θ·cos θ)/(4 sin²θ)·w² and the cap's V/r³ hold past 90°. Hand: a 4 µm film 2 mm wide gathers into 0.297 mm pearls 1.36 mm apart at 29°, and into 0.123 mm pearls 0.59 mm apart at 97°.

### 4. One ray through a cap (published laws, derived geometry)

All in the glass's own axes at the ray's point q, the cap's centre c from q, both in the stretched frame.

1. **From wet glass** (q inside the sphere). The ray enters the water through the glass (the glass keeps the dry ray's part along itself, so its index drops out, as today), runs to the sphere, and leaves by Snell's law with the Fresnel transmission, water to air, unpolarised.
2. **Past the critical angle** (48.61°) the ray is reflected and brings no scene. On a sphere this is exact, not a shortcut: a chord meets its sphere at the same angle at both ends, so a ray once reflected is reflected at every later meeting, until it meets the glass and goes back into the lens (derived). For a stretched cap it is assumed.
3. **From dry glass** (q outside the sphere, the ray meeting it ahead). The ray enters the cap from the air (Fresnel, air to water), crosses it along a chord and leaves through the far surface (Fresnel again). If the chord ends on the glass, the ray has gone back into the lens: no scene.
4. **Otherwise** the ray is dry, and the field pass reads it as before.

Left out, with reasons:
- **The reflected share of a transmitted ray** (1 − T: 2 % at the axis, 12 % at 0.70 R) leaves the bead after further meetings, spread over wide angles: a veil of at most a few per cent of the bead's light.
- **The glass's own reflection under water** (0.4 %) and **glare from outside the bundle**, as in lens-drops.md §8.
- **Light reflected off a bead's outside** into another ray's path, and a ray passing through two caps: one cap a ray.

### 5. What a bead does to the picture (derived; hand)

Seen along the glass's normal, in the sphere's radii R:

| | 50° | 79° | 97° | 109° |
|---|---|---|---|---|
| The middle, lit: out to the reflection's edge R/n = 0.750 R | to 0.750 | to 0.750 | to 0.750 | to 0.750 |
| The dark ring: from the edge to the contact line at R·sin θ | to 0.766 | to 0.982 | to 0.993 | to 0.946 |
| Its share of the outline's area | 4.1 % | 41.6 % | 42.2 % | 33.1 % |
| The ring over dry glass, contact line to equator | none | none | 1.5 %, passing 16 % | 10.6 %, passing 51 % |
| The light on the outline that the middle passes | 89.5 % | 54.5 % | 52.5 % | 52.5 % |

- **The dark ring** is the spec's dark rim: a cap whose edge is steeper than 48.61° to a ray reflects it. On a ray along the normal that is every cap past 48.61°; a 20° cap has none (lens-drops.md §8: 39.6° at most). The ring is not drawn: it is where step 2 above finds no scene.
- **The middle is a strong lens:** focal length R/(n − 1) = 3.0 R. Its rays leave turned toward the bead's axis, up to 90° − 48.61° = 41.4° at the edge, so the lit middle holds the scene from 41° either side of each ray's own direction. Fresnel, water to air: 0.980 at the axis, 0.961 at 0.60 R, 0.879 at 0.70 R, 0.632 at 0.74 R, 0 at the edge.
- **The ring over dry glass** is met at 83–90° (97°) or 71–90° (109°) and turns its light 70° or 52° and more across the bead: a thin, dim outer ring, brighter on a fresh coating's advancing beads.
- **Upside down and small, where the pupil lets it show.** Through a bead's middle the scene turns M = 1 − (D + h/n)·(n − 1)/R degrees per degree of picture, with D = 3.82 mm per radian the glass's scale (hand, traced on chief rays, thin lens in brackets):

| Bead | R | As a lens | M | The scene |
|---|---|---|---|---|
| 97°, r 0.33 mm | 0.332 mm | 1.00 mm | −2.97 (−3.10) | upside down at 0.34 of its size |
| 97°, r 0.71 mm | 0.715 mm | 2.15 mm | −0.92 (−1.06) | upside down at 1.08 |
| 109°, r 0.30 mm | 0.317 mm | 0.95 mm | −3.18 (−3.33) | upside down at 0.31 |
| 109°, r 0.65 mm | 0.687 mm | 2.06 mm | −1.02 (−1.18) | upside down at 0.98 |

- **The pupil is as large as the beads** (1.05 mm across; the glass's scale 15.0° per mm, the pupil's blur ±7.9°). A bead whose sphere lies inside the pupil's footprint (R under 0.525 mm: every drop under about 0.4 mm³) is crossed whole by each picture point's bundle, so the point takes the bead's light from all of its ±41° at once. Hand, the light's mean direction through a 97° bead: 0.1 mm³ follows the picture point (−4.0° gives −3.0°: no picture inside, the scene's light gathered); 1 mm³ is upside down (−4.0° gives +2.7°); 10 mm³ shows one direction over its whole middle (−4.0° gives +0.1°).
- **So a small bead is drawn** as a soft patch as wide as the pupil's blur plus its own ±5°, the scene behind it dimmed by the pupil's share it covers, and in its place the scene's light from a wide cone less the reflected part. Hand, a 97° bead of r 0.33 mm (0.09 mm³) at its centre: 40.6 % of the pupil meets it, 21.5 % of the light comes through it, 47 % of what meets it is lost; the picture there is at 0.807 of a white scene.

All of this falls out of step 1 to 4 per ray; none of it is a parameter.

### 6. The pass's sum over the pupil (numerical)

The pass keeps its 16 rays (a Vogel spiral), each standing for a disc of the pupil 0.131 mm in radius. For flat caps one feathered edge was enough. A bead has three edges inside one ray's share, so each ray takes its share of three circles about the cap, all exact for a sphere:

| Circle | The ray is inside when | Radius |
|---|---|---|
| The contact line | its point on the glass is within the patch | √(R² − z_c²) |
| The limb, for a cap ahead of the ray | the dry ray passes the centre closer than R | R |
| The reflection's edge | the ray in the water passes the centre closer than R/n | R/n |

- **A share** of a circle is the feather's ramp, ½ + s/(2 × 0.131 mm) for the edge s inside the ray, as today's contact line, and never more than the circle's own area over the share's (a bead smaller than a share).
- **Wet** is the share inside the cap: the limb's when the cap is ahead of the ray, else the contact line's. **Lit through the middle** is the smaller of the reflection edge's and the contact line's shares. **Lit through the ring over dry glass** is the limb's share less the contact line's. The rest of the wet share is dark.
- **Each lit part is traced once, at its middle:** the cap is slid along the glass toward the ray by half of the part that lies outside it, and steps 1 to 4 run there. One scene read for the middle, one more for the ring where it has a share.
- **The blur** is the mip of the spread the ray's share stands for, as today, with the surface's own turning rate in place of (n − 1)·curvature: (n/cos θ_t − 1/cos θ_i)/R at the leaving surface, which is (n − 1)/R at the axis, and 2·(1/cos θ_i − 1/(n·cos θ_t))/R across the ring.
- **A stretched cap** takes the same circles in its stretched frame (numerical: its reflection's edge is the stretched sphere's).

Hand, the pass against a plain trace of 1500 rays, a white scene, along a row of the layer across each cap:

| Cap | Darkest, traced / drawn | Off by, rms / at most | Largest step, drawn / traced |
|---|---|---|---|
| 97°, r 0.33 mm | 0.807 / 0.803 | 1.3 % / 3.5 % | 4.1 % / 3.3 % |
| 97°, r 0.15 mm | 0.958 / 0.951 | 0.5 % / 1.2 % | 1.8 % / 1.1 % |
| 109°, r 0.60 mm | 0.743 / 0.752 | 1.7 % / 3.8 % | 4.2 % / 4.4 % |
| 79°, r 1.00 mm | 0.671 / 0.666 | 1.5 % / 4.7 % | 7.7 % / 6.9 % |
| 29°, r 1.00 mm | 0.979 / 0.979 | 0.0 % / 0.1 % | 0.2 % / 0.2 % |
| 60°, r 0.60 mm, twice as long as wide | 0.733 / 0.790 | 2.9 % / 6.7 % | 6.0 % / 4.8 % |

Rows 0.03 half-widths lower give 1.5 %, 0.5 %, 2.2 %, 1.5 %, 0.0 % and 2.7 % rms. With only the cap's outer edge feathered, each of the 16 rays would print its own sharp copy of the dark ring into the picture; the three shares remove that, and the drawn steps are about the traced picture's (the table's last column). The error left is the 16 discs' fit to the pupil, the same as a flat cap's wet edge today.

### 7. Which lens is drawn which way, and bare glass exactly as before

- **Steep** is a lens whose resting caps can reflect a ray of the picture: a receding angle of 48.61° − 21.15° = 27.46° or more (derived; `LensMap.SteepFrom`). Bare glass (20°) is under it; every coating 1.5 draws (29° to 97°) is over it. The map decides from the receding angle it is built with, so a saved map loads as it was.
- **At the changeover the two descriptions agree** (hand, the new rule against today's on the same caps): the light within 0.01 % and its mean direction within 0.28° on 20° caps, 0.09 % and 0.60° on 27.46° caps, the worst of each toward the picture's edge.
- **A bare lens draws byte for byte as today, by construction:**
  1. `LensMap` with a receding angle under `SteepFrom` runs the lines it ran before: `Clear` and `Cap` branch away for a steep lens first and are otherwise untouched, so its texels are the same floats.
  2. The Lens pass gets a local keyword of its fragment stage, `FEED_LENS_STEEP` (`multi_compile_local_fragment`: `multi_compile`, since a keyword set from script must survive the player's stripping, and the fragment stage alone, as URP's own post-processing passes declare theirs). All new shader code sits inside that pass's own `HLSLPROGRAM` under `#if defined(FEED_LENS_STEEP)`. Without the keyword the pass's source is today's, token for token, and no other pass's source changes at all (the ported field pass, D-026, among them).
  3. `FeedFeature` sets the keyword only from `LensMap.Steep` (through `FpvCamera.ShowLens` and `FeedOutput.LensSteep`).
- **Shader variants:** 8 fragment programs before (Encode 1, Field 4, Output 1, LensScene 1, Lens 1), 9 after (Lens 2). The vertex stage's 8 do not change.
- **Not changed by this task:** a bare lens's own steeper caps. With 1.1's drops a bare lens holds caps up to its advancing 50°, still drawn by the height field. Hand: at 50° the height field is off the traced cap by up to 3.6 % of a point's light and 2.1°, the new rule by 3.6 % and 1.2°. There is little to gain, and moving bare glass to the new rule would change the picture the pilot flew.

### 8. Files, tests and the proofs owed

- **Files:** `Scripts/Feed/Core/LensMap.cs`; the Lens pass of `Shaders/Feed.shader`; `Tests/EditMode/Feed/LensMapTests.cs`; this hand calculation. Outside the task's first fence, with the orchestrator's yes: `Scripts/Feed/FeedOutput.cs` (one flag), `Scripts/Feed/FpvCamera.cs` (`ShowLens` passes it), `Scripts/Feed/FeedFeature.cs` (the keyword), `Editor/Stills/RainFields.cs` (its glass image reads either kind of map through `LensMap.Water`). `App/LensView.cs` needs no change.
- **Tests** (`LensMapTests`, engine-free): a lens being steep from the angle found again from the picture's steepest ray, and 97° and 109° accepted; a dry steep map; a bead's cells holding its sphere, under its overhang and out to its reach; a cap under 90° on a steep lens keeping its contact line as its outline; a stretched cap being the sphere in its own frame; the nearer of two caps keeping a cell; a steep trail's pearls holding its water; `Water` reading either kind of map; a steep map saved and loaded. The bare lens's tests stand as they were.
- **The pass itself** is proved by pictures and its cost, all owed: the PC was on battery and nothing was built or run but the hand calculation. The commands are in the task's row and the PR.

### 9. Limits

- **One cap a cell and a ray:** a ray leaning toward a second bead across a cell another cap holds does not meet it. Two beads whose spheres cross while their patches are apart are each drawn whole (the physics merges drops by their patches).
- **A stretched cap** is an ellipsoid by today's choice of shape; its reflection's edge and its feather are taken in the stretched frame (the table's last row).
- **A bead smaller than a ray's share** (R under 0.131 mm) is drawn by its area, its middle and ring as one node each.
- **The dome under a cap** is taken as flat at each ray's point, as today: 0.06 mm of sag under a 1 mm bead.
