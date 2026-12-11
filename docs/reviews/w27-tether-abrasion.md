# W27: the line worn through at the spawn

w27's lift-off bench found a cut nobody flew for (`docs/reviews/w27-liftoff-yaw.md` §7). On the slow ramp at the hunter-09 spawn, dry, seed 0, the fiber parted by abrasion 9.0 s into the flight, the drone still on its legs at 44–47 % mixer. This note traces what wore the line, judges the abrasion law against published data, sweeps the standing case over grounds, throttles and seeds, and gives a verdict. **Nothing in the sim core changed.**

- **Branch:** `unity/physics/physics-integration-2--w27-tether-abrasion`, from the line at model 116.
- **The bench:** `dotnet run -c Release --project tools/flightbench -- --abrasion [seeds]` prints §4's table and one verdict line per ground; `--abrasion trace [csv]` prints §1's trace (`tools/flightbench/AbrasionCase.cs`).
- **Labels:** *pilot* (their words, ledger P35–P37), *measured* (this bench), *published* (cited), *derived* (worked here from those), *assumed*.

## Verdicts

| Item | Verdict | Cause |
|---|---|---|
| 1. What cut the line | **Launch artifact**, made fatal by item 3 | The session's launch lays the line straight from its anchor 3 m behind the spawn, through the half-buried concrete barrier beside it: 0.76 m of line starts 50–77 mm inside the block. Design 21 lets that overlap out at 10 mm/s; at the cut, 9 s later, the line is still 9 mm inside. Pushed out by two faces at the block's corner, the line's path lengthens while the ground holds it on both sides, and the corner's short segments stretch to 1.5 N. The coating wears through on the barrier's 3 mm arris in 8 mm of creep. The bend over the arris then gives 1.6 GPa against the abraded band's 0.3–0.69 GPa. How often: 383 of 402 standing flights at the spawn as laid, from idle to 55 %, dry to saturated, 20 seeds each (§4). |
| 2. The wash on the ground | **Correct as is** | The ground and a layer never wear the line (`FiberCuts.Wear`). Under its own weight a real line on hard grit wears through only after about 45 km of slide (*derived*): at the 5–100 mm/s the wash moves it under a standing drone, 5 days to months of continuous standing. |
| 3. The law on an edge | **Off against its source** where a light press is held in place | The depth law keeps the unworn Hertz pressure for the whole depth. Archard's law conserves volume: the scar widens as it deepens and the pressure falls (Põdra and Andersson 1999 update it so). The code wears through 7 times faster than the volume law at 1 N, 34 times at 0.1 N, 156 times at 10 mN and 720 times at 1 mN (*derived*, §3.3). Proposed, not changed. |
| 4. The coefficient and the coating | **Inside the published band** | k/H = 0.32 mm³/N·m against PMMA's 0.39 on coarse SiC paper and 0.010–0.021 on glazed tile (*published*). The coating's hardness and modulus are *assumed* at 70.7 MPa and 1 GPa against a dual acrylate's measured 123 MPa and 2.08 GPa; with those the law's depth per millimetre changes by under 5 %. |
| 5. Standing anywhere else | **Correct as is** | On the floors (dry soil, sod, asphalt, wet and saturated sod) no line wore through in 619 standing flights from idle to 55 %, nor at the spawn with the line laid clear of the barrier in 118 (§4). |
| 6. Side finding: props at the lift-off throttle | **Not judged here** | Within a point of the lift-off throttle (48 % at 1.7 kg, 55 % at 3 kg) the wash whips the line at up to 0.6 m/s; on the floors and the clear spawn a prop (4) or the lip's bend (1) cut it in 5 of 137 such flights that did not lift off (§4). |

## 1. The cut, traced (*measured*)

`--abrasion trace` flies §3b's ramp of the lift-off note with the cuts on: the pilot's settings file, 1.7 kg, Calm, dry, seed 0, the stick from 0 to the hover's mixer less 6 points over 3 s, then +0.5 % a second.

```
BREAK Abrasion at Shape 245:0 node 12 s 2.411 T 1.556 N R 3.063 mm turn 0.773 rad stress 1.617 GPa strength 0.689 GPa (Abraded) section 24
```

At the break the drone stood on all four legs at 46.7 % mixer, the legs still carrying 3.9 N. The exit's tension was 1 mN all flight. §7 quoted 1.29 N; the break record holds 1.56 N.

**What rubs on what.** Every contact of the line, every step:

| Member | Press, N | Wear | Note |
|---|---|---|---|
| the ground (soil) | its own weight, 0.7 mN/m | never (`FiberCuts.Wear` skips the ground and a layer) | slips about 9 mm/s on average under the wash at 30–50 %, the air at its nodes 12–17 m/s (§4) |
| the legs, skids and other drone parts | none | 0 | the line never touched them while standing |
| the nozzle's lip | none | 0 | the exit's 1 mN never pressed the hole's edge |
| **the concrete barrier** (map object 245, a `concrete_block` 0.76 × 0.76 × 1.52 m, half-buried) | 0.001–0.02 before 4 s, 0.06–1.07 after | **74 % at 8.5 s, through by 9.0 s** | abrasive (concrete, a rough row), the arris 3 mm |

**How the line came to press.**

1. **The launch.** `FiberLine.Launch` lays the line straight on the terrain from the anchor (design 1: "laid straight on the ground to beneath the exit"). It never looks at world shapes. At the spawn that straight line crosses the barrier, so at the first step the barrier's slots find the line 50–77 mm inside the block over s 1.68–2.44 m (`Sunk`, faces of normal (−0.48, 0, 0.88) and (0.88, 0, 0.48)).
2. **The let-out.** Design 21 keeps an overlap a fresh slot finds and lets the node out at 10 mm/s (`SinkRelax`), "so no overlap lasts past a second". That holds for the 0.24–9 mm overlaps design 21 measured. Here the deepest pressing point comes out at 10 mm/s to 6.5 s, then slower: 77 mm at the start, 42 mm at 4 s, 19 mm at 6.5 s, 11 mm at 8 s, 9 mm at the cut.
3. **The stretch.** At the block's corner two perpendicular faces push the line out. Its path round the block grows, while the ground's friction holds the line on both sides and the exit's 1 mN cannot feed it. The short segments at the corner (6–40 mm, up to 128 kN/m) stretch. The most tension at the corner, by second: 0.05, 0.06, 0.06, 0.04, 0.10, 0.20, 0.21, 0.34, **1.48** (8 s), 1.54 N.
4. **The wear.** The corner node creeps out 5–14 µm a step, monotonic, not jitter. Its slip across the line counts as Archard slide (design 21: "counted as sliding, since it is the hold slipping by Coulomb"). On the severe band (concrete is a rough row) the point at s 2.450 wore 105 % of the coating from 8.4 mm of counted slide: 4.4 mm while letting out the overlap, 2.8 mm with the hold slipping, the rest held and creeping. The mean press was 0.11 N, the most 0.78 N.
5. **The break.** Worn through, the section's strength is redrawn from the abraded band (0.3–0.69 GPa). Bent over the 3 mm arris at 1.56 N it carries 1.62 GPa.

**Not the wash.** With the stick at zero (armed idle: 2.3 m/s of air at the line), the line still wears through at 8.6 s and parts in all 20 seeds, as at 30–50 % (§4): the clock is the let-out's, not the throttle's. The press at the corner reaches 1.3 N at idle too.

## 2. The pilot's account (*pilot*)

What cuts the line, in the pilot's words: "overly sharp reverse, snagging on tress, very sharp lift off, or sudden momentum backwards after lift off" (P36), "you can' go backwards sharply" (P35), and the canister hole's edge (P37). None is standing at the spawn, and none is abrasion on the ground. Their account does not name this cut; the physics of §3.4 rules it out: a real line lying across a concrete edge under a standing drone keeps its coating for hours.

## 3. The law against published data

### 3.1 The coating

| Quantity | `tether.json` | Published |
|---|---|---|
| Glass, coating | Ø125 µm, dual acrylate to Ø250 µm, no jacket (*published*, ITU-T G.657 class): 62.5 µm to wear (*derived*) | G.657.A2 drone fiber, a 200–250 µm coating, bare (vendor listings) |
| Hardness H | 70.7 MPa (*assumed*, the geometric mean of 0.05–0.1 GPa) | 123 ± 5 MPa, dual-coated acrylate, nanoindentation (Padilla Michel et al. 2015, Table 3) |
| Modulus E | 1 GPa (*assumed*) | 2.08 GPa, the same fiber (ibid.); a secondary coating over 0.9 GPa, preferably 1.4 GPa or more (US 7,715,675) |

The law's depth per millimetre in place, k·p/H, moves by under 5 % with the published pair: p rises with E^(2/3) about as H rises (*derived*, §3.3's table).

### 3.2 The coefficient

- `tether.json`: k = 0.0224 on an abrasive member (*assumed*, the two-body band 0.01–0.05), so k/H = 0.32 mm³/N·m; 0.18 with the published H.
- PMMA, a glassy acrylic, on P100 SiC paper: 0.39 mm³/N·m; on glazed tile: 0.010–0.021 (*published*, arXiv 2412.13129; design 21 cites them).
- Loose grains between the faces (three-body) wear about ten times slower than fixed ones, as they roll more than they cut (*published*, Rabinowicz, Dunn and Russell 1961).

The severe band sits at the coarse-paper end, a fair bound for a sharp barb or a broken arris. A cast concrete arris, its paste worn round, may be nearer the tile. That is a refinement, not this cut's cause.

### 3.3 The law's form

`FiberCuts.Wear` adds h += k·p·Δx/H at a point, p the mean Hertz pressure of the line (r₁ 125 µm) crossed on the member's arris (r₂), from the unworn radii, capped at H. Design 21 states it so: "the 62.5 µm coating gone in 13, 6 and 3 mm" rubbed in place at 10 mN, 0.1 N and 1 N. The code follows its design; the design departs from Archard.

Archard's law is a volume law, V = k·F·L/H (Archard 1953). A point held on an arris wears a scar, and the scar widens as it deepens, so the pressure falls. A depth law must update it (Põdra and Andersson 1999, Tribology International 32, 71–81). The scar on crossed cylinders to depth h holds V = π·√(r₁r₂)·h² (*derived*: the cap of the paraboloid the two profiles make, and equally the groove one profile sweeps through the other, for parabolic profiles). So the slide that wears through the 62.5 µm coating in place, on a 3 mm arris (*derived*):

| Press | Hertz p, MPa | The code (`tether.json`) | The code, published H and E | Volume Archard (`tether.json`) | Volume Archard, published H |
|---|---|---|---|---|---|
| 1 mN | 6.0 | 33 mm | 34 mm | 24 m | 41 m |
| 10 mN | 12.9 | 15 mm | 16 mm | 2.4 m | 4.1 m |
| 0.1 N | 27.9 | 7.1 mm | 7.4 mm | 0.24 m | 0.41 m |
| 1 N | 60.1 | 3.3 mm | 3.4 mm | 24 mm | 41 mm |

The ratio is 7 at 1 N and 720 at 1 mN. Light presses held in place are exactly where the code is furthest off, and a line resting on an edge presses lightly: its weight on a few centimetres and its tension's turn, 1–100 mN (design 21). Applied to the traced rub (§1's per-step record at s 2.450, its press and slide each step), the volume law wears 20 % of the coating where the code wore 105 % (*derived*).

The passes term (material dragged through the touch, k·p·2a·|Δs|/range) wears fresh coating each pass, as Archard does, and is volume-consistent within about 2 times (*derived*). It is not the term at fault.

### 3.4 How long a real line survives standing (*derived*)

No published field data was found for a bare fiber lying under a hovering drone; vendor listings give none. From the laws above:

- **On soil, sod, asphalt.** Under its own weight (0.68 mN/m) dragged sideways over sharp grit at k 0.0224, the line wears through its coating after the circular segment 62.5 µm deep (9.6e-9 m²) is gone: 45 km of slide (78 km with the published H). The wash drags it 5–20 mm/s on average under a drone standing on the floors, about 0.1 m/s where it lies clear of the barrier at the spawn, and up to 0.6 m/s at the lift-off throttle (§4): 52–104 days at 5–10 mm/s, 124 hours at 0.1 m/s, 21 hours at 0.6 m/s. Loose soil grains (three-body) give ten times more. The ground's exclusion from wear is right.
- **Across a hard arris.** At a line's 1 mN on a 3 mm arris, volume Archard needs 24 m of slide: 6.6 h of creep at 1 mm/s, 40 min at 10 mm/s. The code needs 33 mm: 33 s and 3 s.
- **Once worn through.** A worn section bent 44° over the arris breaks in the abraded band from 30 mN (0.3 GPa) to 0.15 N (0.69 GPa) of tension (*derived*, E 73 GPa). A lift-off pulls more. So under the code's law any line resting across a concrete or masonry arris while it creeps would lose its coating in seconds and part at the next lift-off.

## 4. The sweep (*measured*)

`--abrasion 20`: the session's drone on its legs, the stick brought to a held mixer throttle over 1 s and held to 30 s, the cuts on, the line laid by the session's launch; Calm, the rain's soil without its wind; seeds 0x450F + 0..19 each cell. Each cut is named by its mechanism and whether the legs touched at the cut. Holds: armed idle (the control, no wash), 30, 40, 45 and 48 % at 1.7 kg, which lifts off the floor at 48.8 % (lift-off note §3a), and 50 and 55 % at 3 kg, which stands to 56.5 %. A lift-off ends the flight. The ninth ground anchors the line 3 m from the spawn on the side away from the barrier, so the launch's straight lay crosses no shape: what a launch that minds the shapes would give.

| Ground | Mixer % / cargo kg | Lifted off | Cuts by 10 / 20 / 30 s | Cuts by mechanism | First cut, s | Worn through, s | Wear: Shape | Part | element | Lip | Press, N | Launch, mm | Ground: slip, mm/s; air, m/s |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| floor, dry_crust (dry soil) | 0 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 0.5; 2.3 |
| floor, dry_crust (dry soil) | 30 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.9; 9.3 |
| floor, dry_crust (dry soil) | 40 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.4; 10.6 |
| floor, dry_crust (dry soil) | 45 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 6.1; 11.5 |
| floor, dry_crust (dry soil) | 48 / 1.7 | 15/20 | 0 / 0 / 0 of 5 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 23.5; 17.4 |
| floor, dry_crust (dry soil) | 50 / 3.0 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.9; 11.6 |
| floor, dry_crust (dry soil) | 55 / 3.0 | 15/20 | 0 / 0 / 0 of 5 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 22.8; 20.6 |
| floor, meadow_sod (sod) | 0 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 0.2; 2.3 |
| floor, meadow_sod (sod) | 30 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.8; 9.3 |
| floor, meadow_sod (sod) | 40 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.2; 11.2 |
| floor, meadow_sod (sod) | 45 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.9; 11.4 |
| floor, meadow_sod (sod) | 48 / 1.7 | 14/20 | 0 / 0 / 0 of 6 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 31.8; 18.5 |
| floor, meadow_sod (sod) | 50 / 3.0 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.8; 12.0 |
| floor, meadow_sod (sod) | 55 / 3.0 | 10/20 | 1 / 1 / 2 of 10 | Bend at Lip 1; Prop at Disc 1 | 4.7 | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.573 | 0.0 | 66.7; 25.1 |
| floor, asphalt | 0 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 0.5; 2.3 |
| floor, asphalt | 30 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.9; 9.2 |
| floor, asphalt | 40 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.0; 10.4 |
| floor, asphalt | 45 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.0; 10.8 |
| floor, asphalt | 48 / 1.7 | 16/20 | 0 / 0 / 0 of 4 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 23.3; 14.7 |
| floor, asphalt | 50 / 3.0 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.0; 11.5 |
| floor, asphalt | 55 / 3.0 | 11/20 | 0 / 0 / 0 of 9 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 30.3; 15.5 |
| floor, meadow_sod wet (Rain) | 0 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 0.1; 2.3 |
| floor, meadow_sod wet (Rain) | 30 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 6.6; 10.7 |
| floor, meadow_sod wet (Rain) | 40 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 5.4; 12.2 |
| floor, meadow_sod wet (Rain) | 45 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 6.0; 13.3 |
| floor, meadow_sod wet (Rain) | 48 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 6.4; 13.6 |
| floor, meadow_sod wet (Rain) | 50 / 3.0 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 6.3; 14.4 |
| floor, meadow_sod wet (Rain) | 55 / 3.0 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 6.8; 15.1 |
| floor, meadow_sod saturated (Severe) | 0 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 0.0; 2.2 |
| floor, meadow_sod saturated (Severe) | 30 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 9.1; 13.9 |
| floor, meadow_sod saturated (Severe) | 40 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 13.1; 17.3 |
| floor, meadow_sod saturated (Severe) | 45 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 13.9; 18.9 |
| floor, meadow_sod saturated (Severe) | 48 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 15.6; 19.8 |
| floor, meadow_sod saturated (Severe) | 50 / 3.0 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 11.1; 20.4 |
| floor, meadow_sod saturated (Severe) | 55 / 3.0 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 20.3; 21.7 |
| hunter-09 spawn, dry, as laid | 0 / 1.7 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 6.9 | 8.6 (20/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.290 | 77.1 | 7.1; 2.3 |
| hunter-09 spawn, dry, as laid | 30 / 1.7 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 8.2 | 8.7 (20/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.253 | 77.1 | 9.2; 11.5 |
| hunter-09 spawn, dry, as laid | 40 / 1.7 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 8.3 | 8.8 (19/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.278 | 77.1 | 9.3; 14.0 |
| hunter-09 spawn, dry, as laid | 45 / 1.7 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 8.5 | 8.9 (18/20) | 100 / 101 | 0 / 0 | 0 / 0 | 0 / 0 | 1.328 | 77.1 | 9.4; 14.5 |
| hunter-09 spawn, dry, as laid | 48 / 1.7 | 10/20 | 10 / 10 / 10 of 10 | Abrasion at Shape 8; Prop at Disc 2 (1 off the legs) | 5.6 | 8.9 (8/20) | 54 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.218 | 77.1 | 15.4; 18.6 |
| hunter-09 spawn, dry, as laid | 50 / 3.0 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 8.1 | 8.9 (20/20) | 100 / 101 | 0 / 0 | 0 / 0 | 0 / 0 | 1.255 | 77.1 | 9.2; 16.9 |
| hunter-09 spawn, dry, as laid | 55 / 3.0 | 8/20 | 12 / 12 / 12 of 12 | Abrasion at Shape 9; Prop at Disc 3 | 4.6 | 8.9 (9/20) | 59 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.177 | 77.1 | 26.9; 19.9 |
| hunter-09 spawn, wet (Rain), as laid | 0 / 1.7 | 0/20 | 17 / 20 / 20 of 20 | Abrasion at Shape 20 | 7.7 | 8.7 (19/20) | 100 / 102 | 0 / 0 | 0 / 0 | 0 / 0 | 1.564 | 77.5 | 6.8; 2.3 |
| hunter-09 spawn, wet (Rain), as laid | 30 / 1.7 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 6.9 | 8.1 (20/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 0.946 | 77.5 | 9.5; 13.8 |
| hunter-09 spawn, wet (Rain), as laid | 40 / 1.7 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 7.1 | 8.3 (20/20) | 100 / 101 | 0 / 0 | 0 / 0 | 0 / 0 | 1.368 | 77.5 | 9.3; 17.2 |
| hunter-09 spawn, wet (Rain), as laid | 45 / 1.7 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 7.9 | 8.4 (20/20) | 100 / 101 | 0 / 0 | 0 / 0 | 0 / 0 | 1.411 | 77.5 | 9.3; 18.7 |
| hunter-09 spawn, wet (Rain), as laid | 48 / 1.7 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 6.8 | 8.6 (20/20) | 100 / 101 | 0 / 0 | 0 / 0 | 0 / 0 | 1.294 | 77.5 | 9.3; 19.6 |
| hunter-09 spawn, wet (Rain), as laid | 50 / 3.0 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 7.5 | 8.6 (20/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.164 | 77.8 | 9.3; 20.3 |
| hunter-09 spawn, wet (Rain), as laid | 55 / 3.0 | 0/20 | 20 / 20 / 20 of 20 | Abrasion at Shape 20 | 7.5 | 8.7 (19/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.236 | 77.8 | 9.4; 21.6 |
| hunter-09 spawn, saturated (Severe), as laid | 0 / 1.7 | 0/20 | 14 / 16 / 16 of 20 | Abrasion at Shape 16 | 6.3 | 9.6 (17/20) | 100 / 102 | 0 / 0 | 0 / 0 | 0 / 0 | 1.802 | 78.3 | 5.8; 2.2 |
| hunter-09 spawn, saturated (Severe), as laid | 30 / 1.7 | 0/20 | 12 / 15 / 16 of 20 | Abrasion at Shape 16 | 6.8 | 8.8 (15/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.542 | 78.3 | 8.7; 13.9 |
| hunter-09 spawn, saturated (Severe), as laid | 40 / 1.7 | 0/20 | 17 / 20 / 20 of 20 | Abrasion at Shape 20 | 7.0 | 9.1 (20/20) | 100 / 101 | 0 / 0 | 0 / 0 | 0 / 20 | 1.325 | 78.3 | 12.8; 17.2 |
| hunter-09 spawn, saturated (Severe), as laid | 45 / 1.7 | 0/20 | 16 / 19 / 19 of 20 | Abrasion at Shape 19 | 7.0 | 9.0 (18/20) | 100 / 101 | 0 / 0 | 0 / 0 | 0 / 0 | 1.476 | 78.3 | 13.7; 18.8 |
| hunter-09 spawn, saturated (Severe), as laid | 48 / 1.7 | 0/20 | 14 / 18 / 18 of 20 | Abrasion at Shape 18 | 7.3 | 8.7 (17/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.394 | 78.3 | 14.1; 19.7 |
| hunter-09 spawn, saturated (Severe), as laid | 50 / 3.0 | 0/20 | 15 / 18 / 18 of 20 | Abrasion at Shape 18 | 6.8 | 9.1 (18/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 1.565 | 79.3 | 10.4; 20.2 |
| hunter-09 spawn, saturated (Severe), as laid | 55 / 3.0 | 0/20 | 16 / 18 / 19 of 20 | Abrasion at Shape 19 | 7.3 | 9.0 (19/20) | 100 / 100 | 0 / 0 | 0 / 0 | 0 / 0 | 2.303 | 79.3 | 12.1; 21.6 |
| hunter-09 spawn, dry, laid clear of the barrier | 0 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0.000 | 0.0 | 2.7; 3.0 |
| hunter-09 spawn, dry, laid clear of the barrier | 30 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 1 | 0.009 | 0.0 | 58.1; 23.1 |
| hunter-09 spawn, dry, laid clear of the barrier | 40 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 5 | 0 / 0 | 0 / 0 | 0 / 16 | 0.045 | 0.0 | 103.6; 28.8 |
| hunter-09 spawn, dry, laid clear of the barrier | 45 / 1.7 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 1 | 0 / 0 | 0 / 0 | 0 / 1 | 0.017 | 0.0 | 85.5; 31.2 |
| hunter-09 spawn, dry, laid clear of the barrier | 48 / 1.7 | 13/20 | 1 / 1 / 1 of 7 | Prop at Disc 1 | 6.3 | - | 0 / 9 | 0 / 0 | 0 / 0 | 0 / 0 | 1.459 | 0.0 | 430.9; 33.9 |
| hunter-09 spawn, dry, laid clear of the barrier | 50 / 3.0 | 0/20 | 0 / 0 / 0 of 20 | - | - | - | 0 / 1 | 0 / 0 | 0 / 0 | 0 / 1 | 0.025 | 0.0 | 96.7; 33.7 |
| hunter-09 spawn, dry, laid clear of the barrier | 55 / 3.0 | 9/20 | 1 / 2 / 2 of 11 | Prop at Disc 2 | 9.9 | - | 0 / 11 | 0 / 0 | 0 / 0 | 0 / 1 | 0.086 | 0.0 | 577.6; 38.7 |

The verdict lines it prints (the bench exits 1 while any fails):

```
PASS [standing] floor, dry_crust (dry soil): 0 of 110 standing flights cut by abrasion within 30 s (target: none); other cuts: none
PASS [standing] floor, meadow_sod (sod): 0 of 116 standing flights cut by abrasion within 30 s (target: none); other cuts: Bend at Lip 1, Prop at Disc 1
PASS [standing] floor, asphalt: 0 of 113 standing flights cut by abrasion within 30 s (target: none); other cuts: none
PASS [standing] floor, meadow_sod wet (Rain): 0 of 140 standing flights cut by abrasion within 30 s (target: none); other cuts: none
PASS [standing] floor, meadow_sod saturated (Severe): 0 of 140 standing flights cut by abrasion within 30 s (target: none); other cuts: none
FAIL [standing] hunter-09 spawn, dry, as laid: 117 of 122 standing flights cut by abrasion within 30 s (target: none); other cuts: Prop at Disc 5
FAIL [standing] hunter-09 spawn, wet (Rain), as laid: 140 of 140 standing flights cut by abrasion within 30 s (target: none); other cuts: none
FAIL [standing] hunter-09 spawn, saturated (Severe), as laid: 126 of 140 standing flights cut by abrasion within 30 s (target: none); other cuts: none
PASS [standing] hunter-09 spawn, dry, laid clear of the barrier: 0 of 118 standing flights cut by abrasion within 30 s (target: none); other cuts: Prop at Disc 3
```

What the sweep shows:

- **The spawn as laid cuts by abrasion in 383 of 402 standing flights**, dry, wet and saturated, from idle to 55 %, the coating worn through at 8.1–9.6 s (the medians), the press on the barrier 0.95–2.3 N. Its launch overlap is 77–79 mm in every flight. The saturated soil spares 14 of 140 within 30 s.
- **Idle cuts as 55 % does.** At the stick's zero the air at the line is 2.3 m/s and the line still parts in every seed, dry and wet.
- **Laid clear of the barrier, nothing wears.** The same spawn, the anchor 3 m on the barrier's far side: no abrasion cut in 118 standing flights, the deepest wear on any shape 11 % of the coating, the press under 0.09 N but for one whipped line at 48 %.
- **The floors never wear the line:** 619 standing flights with no shape to rub. The line slips 5–7 mm/s on average under the wash at 30–50 % (9–20 mm/s on saturated sod), 0.0–0.5 mm/s at idle.
- **Side finding, not judged here.** Ten cuts were not abrasion, all at the holds within a point of the lift-off (48 % at 1.7 kg, 55 % at 3 kg): nine by a prop at its disc, one by the bend at the lip, one of the ten with the legs already off. On the floors and the clear spawn that is 5 of the 137 threshold flights that did not lift off. At those holds the wash drags the line 23–67 mm/s on average on the floors, and whips it at 0.4–0.6 m/s with 34–39 m/s of air at it at the clear spawn. Whether a line under a drone at the lift-off threshold reaches its props as often is a question for the lift-off cuts (the pilot's "very sharp lift off", P36), not for abrasion.

## 5. Proposed changes (not made)

None of these is a plain bug: the code does what designs 1 and 21 say. Each changes the line's behaviour at the hunter-09 spawn, where every flight log the pilot sent starts, so each needs a known-wrong switch, a model bump and a case-by-case golden audit.

1. **The launch lays the line clear of world shapes** (design 1's gap). Lay the anchor-to-exit line on the terrain and lift any node inside a world shape onto its top, or route round it, before the first step. Expected: the spawn as laid behaves as the "laid clear" row, 0 cuts in 30 s at every hold. Known-wrong: `TetherLaunchThroughShapes`, the straight lay through the barrier, must cut on the spawn's dry 45 % hold.
2. **Archard by volume where the line rubs in place.** Keep each contact point's worn volume, V += k·F·Δx/H, and read the depth from the scar, h = √(V/(π·√(r₁r₂))) on an arris; or update the Hertz pressure for the worn radius as Põdra and Andersson do. Expected: the slides in §3.3's volume columns; the traced rub at 20 % of the coating. Known-wrong: the unworn-pressure depth law (today's) must wear a 10 mN line through on a 3 mm concrete arris in under 20 mm. Risk: the tree snag's abrasion cuts in `FiberCutTests.ThePilotsCausesOverSeeds` (P36) may fall; re-run that grid with the change. Re-run too the known-red `FiberCutTests.ALineOnABattenInSevereWindKeepsItsCoating`, which wears a line through on a timber batten at its own press: possibly the same law, not traced here.
3. **Design 21's let-out bound.** Its 10 mm/s assumes overlaps under 10 mm. With change 1 no launch overlap is left. If any other path can still start a node centimetres inside a shape, let the overlap out faster than the line's creep, or count no rub while a slot lets one out. Expected: no measurable change on the floors.
4. **The coating's labels.** H 123 MPa and E 2.08 GPa as *published* (Padilla Michel et al. 2015), with change 2. Expected: the depth per millimetre within 5 %, the volume law's slides 1.7 times longer.

## Sources

- Archard, J. F. (1953). Contact and rubbing of flat surfaces. *Journal of Applied Physics* 24, 981–988.
- Põdra, P., Andersson, S. (1999). Simulating sliding wear with finite element method. *Tribology International* 32, 71–81.
- Rabinowicz, E., Dunn, L. A., Russell, P. G. (1961). A study of abrasive wear under three-body conditions. *Wear* 4, 345–355.
- Padilla Michel, Y., Lucci, M., Casalboni, M., Steglich, P., Schrader, S. (2015). Mechanical characterisation of the four most used coating materials for optical fibres. *PHOTOPTICS 2015* (SciTePress), Table 3.
- US 7,715,675 B2, Optical fiber coating system and coated optical fiber (the secondary coating's modulus).
- arXiv 2412.13129: PMMA's specific wear rate on SiC paper and glazed tile (as cited by p7d-tether design 21).
