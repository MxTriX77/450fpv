# The HQProp 10x5x3's blade, hub to tip, from photos and published data

The sim's blade sheet (`drone.json`, `props.blade`) gives the innermost station 16.3 × 5.5 mm pitched 55°, the pitch of a pure 5-inch helix, and a blade 23 mm at its widest with a pointed tip. This note reads what the real blade does.

- **It now covers the whole blade.** The first part measured the root, 10 to 45 mm (0.35 R). The second carries the same table to the tip at 127 mm, and **corrects two things the first part said**: that the blade follows the 5-inch helix past 45 mm, and where the line `le` and `te` are measured from runs. Both are marked below.
- **Labels:** *published* (the maker's or a shop's words), *measured* (from a photo, with its scale and error), *estimated* (a fit or a sibling prop fills the gap).
- **Photos** are cited by letter only. Nothing from them is copied here.

## The answer: the outer blade

| What | Value | Range | Label | How sure |
|---|---|---|---|---|
| Widest chord | **29.1 mm at 40 mm** (0.315 R) | ±0.8 | measured | good; the sim has 23 |
| Tip | **a blunt, nearly square end**, 12.6 mm wide at 118 mm, not a point | ±0.7 | measured | good |
| Reach | the end's outermost point is **the 127 mm** | 123–127 | published (10 inches); T's motor cans give the range | fair |
| Pitch, 60 mm to the tip | **the shape of a helix, but of about 6 inches:** 21° at 60 mm, 18° at 75, 15.4° at 90 | ±3° (5 to 7 inches at 75 mm) | measured (T) | fair: the published 5 inches lies at the band's low edge |
| Thickness at 75 mm | **2.25 mm**, about 10 % of the chord from 45 to 118 mm | 1.7–3.0 | estimated | weak |

## The answer: the root

**The real root lies much flatter than the sheet has it.** The pitch levels off at about 26° between 28 and 35 mm and comes back to about 20° at the hub. The helix there says 59–64°.

The three numbers at the root section, 12 mm from the axis, where any fillet has ended:

| What | Value | Range | Label | How sure |
|---|---|---|---|---|
| Chord (edge to edge) | **20.2 mm** | 19.4–21.0 | measured | good for the prop the maker sells now; an older mould is narrower (below) |
| Pitch | **20.5°** | 17.5–23.5 | measured | good: two methods give 20–22°; 55° is ruled out |
| Greatest thickness | **4.6 mm** | 3.7–5.4 | estimated | the weakest of the three: no photo shows this section end-on |

The strength goes with the thickness squared, so the thickness is what moves it most.

## The stations

`chord` runs edge to edge along the section. `le` and `te` are the edges' distances, seen from above, either side of a radial line. `r_mm` runs along that line, and each section is cut square to it. `helix` is the pure 5-inch helix, for comparison. The rows to 45 mm are the first part's, unchanged; from 50 mm out they are the second's.

**Corrected:** the radial line runs through the tip's **outermost point**, not through its trailing corner. The corner lies 2.7 mm behind the line. The root's `le` and `te` were measured from the same line and stand as they are.

```csv
r_mm,r_over_R,chord_mm,chord_err_mm,thickness_mm,thickness_lo_mm,thickness_hi_mm,pitch_deg,pitch_err_deg,helix_deg,le_mm,te_mm
10,0.079,19.6,0.8,4.7,3.7,5.6,20.5,3.0,63.7,9.8,-8.5
12,0.094,20.2,0.8,4.6,3.7,5.4,20.5,3.0,59.3,10.3,-8.7
15,0.118,21.5,0.8,4.4,3.7,5.1,21.0,2.5,53.4,11.1,-9.0
18,0.142,23.0,0.8,4.2,3.7,4.8,22.0,2.5,48.3,11.8,-9.5
20,0.157,24.0,0.8,4.1,3.6,4.6,23.0,2.0,45.3,12.3,-9.7
22,0.173,25.0,0.8,4.0,3.6,4.4,24.0,2.0,42.6,12.8,-10.0
25,0.197,26.3,0.8,3.85,3.5,4.2,25.0,2.0,39.0,13.4,-10.4
28,0.220,27.3,0.8,3.7,3.4,4.1,26.0,2.0,35.8,13.9,-10.7
30,0.236,28.0,0.8,3.6,3.3,4.0,26.0,2.0,34.0,14.3,-10.8
35,0.276,28.9,0.8,3.4,3.1,3.6,26.0,2.0,30.0,14.9,-11.0
40,0.315,29.1,0.8,3.2,3.0,3.4,25.5,2.0,26.8,15.3,-11.0
45,0.354,29.0,0.8,3.0,2.8,3.2,24.0,2.0,24.2,15.6,-10.8
50,0.394,28.7,0.8,2.85,2.6,3.2,23.3,2.5,22.0,15.9,-10.5
55,0.433,28.0,0.8,2.75,2.3,3.2,22.4,2.5,20.2,15.9,-10.0
60,0.472,27.1,0.8,2.60,2.1,3.2,21.3,3.0,18.6,15.7,-9.5
65,0.512,26.0,0.8,2.50,2.0,3.1,20.1,3.0,17.3,15.5,-9.0
70,0.551,24.9,0.8,2.35,1.8,3.1,19.0,3.0,16.1,15.1,-8.4
75,0.591,23.7,0.8,2.25,1.7,3.0,18.0,3.0,15.1,14.7,-7.8
80,0.630,22.5,0.8,2.15,1.6,2.9,17.0,3.0,14.2,14.2,-7.2
85,0.669,21.2,0.7,2.05,1.5,2.8,16.2,3.0,13.4,13.7,-6.7
90,0.709,20.0,0.7,1.95,1.4,2.7,15.4,3.0,12.7,13.1,-6.1
95,0.748,18.7,0.7,1.85,1.3,2.6,14.6,3.0,12.0,12.5,-5.6
100,0.787,17.4,0.7,1.75,1.3,2.4,13.8,3.0,11.4,11.9,-5.1
105,0.827,16.1,0.7,1.65,1.2,2.3,13.0,3.0,10.9,11.1,-4.6
110,0.866,14.8,0.7,1.55,1.1,2.1,12.3,3.0,10.4,10.3,-4.1
112,0.882,14.2,0.7,1.51,1.1,2.1,12.1,3.0,10.2,10.0,-3.9
114,0.898,13.7,0.7,1.48,1.1,2.0,11.8,3.0,10.1,9.7,-3.8
116,0.913,13.2,0.7,1.44,1.0,2.0,11.6,3.0,9.9,9.3,-3.6
118,0.929,12.6,0.7,1.40,1.0,1.9,11.4,3.0,9.7,9.0,-3.4
120,0.945,12.1,0.8,1.32,0.9,1.8,11.2,3.0,9.6,8.6,-3.3
122,0.961,11.3,0.8,1.25,0.8,1.7,11.1,3.0,9.4,7.9,-3.2
124,0.976,9.9,0.8,1.12,0.7,1.6,11.0,3.0,9.3,6.7,-3.0
125,0.984,8.7,0.8,1.05,0.6,1.5,10.9,3.0,9.2,5.7,-2.9
126,0.992,7.0,0.8,0.93,0.6,1.5,10.9,3.0,9.1,4.1,-2.8
126.5,0.996,5.6,0.8,0.86,0.5,1.4,10.8,3.0,9.1,2.8,-2.7
127,1.000,0.0,0.8,0.80,0.5,1.4,10.8,3.0,9.0,-1.0,-1.0
```

- **Chord, le, te, pitch:** *measured*. **Thickness:** *estimated*. The errors are the spread of the fits below, widened by judgement; they are not a statistical band.
- **The 127 mm row** closes the outline at its outermost point. Its chord is 0 there; its thickness and pitch only carry the last sections on.
- **The chord is wider than the sheet's** at every station: 29 mm at its widest against 23. The drone sheet read 22–24 mm from T by taking off an assumed thickness, and 29–31 mm with none taken off.
- **Mass check:** the whole table weighs 23.0 g a prop at a fill of 0.685, 23.4 at 0.70 and 24.9 at 0.75 (1,366 kg/m³, the 18 mm hub), against 23.3 g published.

## The outer blade

**The tip** (*measured*: one outline fits all six blades of the maker's two photos within 0.1 mm)
- The trailing edge runs nearly straight to a sharp corner 2.7 mm behind the radial line, 126.7 mm out. The corner's own radius is about 0.7 mm.
- The end is nearly flat and square to the blade for about 4 mm, from that corner to 1.5 mm ahead of the line.
- The leading edge keeps its straight taper to **120 mm**, where the chord starts to close, and then turns into the end on an arc of **8 mm radius**, centred 118.9 mm out and 0.5 mm ahead of the line.
- T's blades close the same way. Edge-on, this end looks like the narrow point the drone sheet reads off T.
- **The outline** at the end, distance out and distance ahead of the line (mm): 118, 9.0 · 120, 8.6 · 122, 7.9 · 124, 6.7 · 125, 5.7 · 126, 4.1 · 126.5, 2.8 · 127, −1 · 126.7, −2.7 (the corner) · 124, −3.0 · 120, −3.3.

**The reach.** The 127 mm is the maker's 10 inches put on the outermost point; the photos carry no ruler. T's motor cans give 123–127 mm (the drone sheet). In the maker's photos the 5 mm bore reads 5.0–5.3 mm on this scale, too coarse to say more.

**Sweep and rake** (*measured*)
- The middle of the chord runs 2.5 mm ahead of the line at 45 mm, 3.5 at 75–90 and 2.8 at 118: straight within 1 mm.
- The taper is nearly all on the leading edge, so the quarter-chord line falls back from 9.1 mm ahead at 75 mm to 5.9 at 118, about 4° of sweep.
- T reads the middle of the chord within about 2 mm of a flat disc from 20 mm out: no rake to speak of. The maker's photos cannot check it.

**The pitch past 45 mm** (*measured*, corrected)
- **The shape along the span is well known.** In the maker's photos the tangent of the pitch falls as 1/r from 60 mm to the tip within 5 %. That is a helix: one pitch all the way. Further in, the blade is flatter than that helix: 11 % less pitch at 45 mm. This holds whatever the helix's size.
- **Its size is not known from those photos.** Any pitch from 3 to 8 inches fits them equally well (0.02–0.03 mm rms on the edges), by trading the pitch against the camera's tilt and distance. The best fit is about 3 inches, which nothing else supports. The first part's "15–16° at 75 mm with no pitch given" was where that fit stopped, not a measurement.
- **T gives the size.** On both its side props the outer blade stands taller than a 5-inch helix allows: at 75 mm from the axis one prop's long and far blades are 10.2 and 7.9 mm tall, against 8.1 and 5.3 for this chord at 5 inches, and 9.1 and 6.4 at 6 (2.25 mm thick, 5 % camber). With the maker's shape held and the size left free, T reads **17.8–18.8° at 75 mm** (6.0–6.3 inches). Left its own shape it reads 19–21°, and other section shapes go down to 17°.
- **The table takes 18°,** the low side of T, because the published pitch pulls that way. That choice is a judgement.
- **5 inches is at the edge, not ruled out.** Held to it, the fit to T's edges is up to three times worse (0.8 px against 0.2–0.4), and it wants a section cambered by 17 % of its chord.
- **T may show another maker's prop.** It was named by its size and blade count. The planform above fits all three blades of both side props, so the shape is right for it.
- **The thrust does not decide it** (*derived*). A blade-element sum on this chord gives the published static thrust with a zero-lift angle of −3° at 6 inches, or −5.5° at 5 inches. The same sum on seven 10-inch props measured by UIUC needs −1 to −3° for ordinary sections and −7° for the thin, cambered slow-fly ones.

**What to fly.** The table's pitch is the best reading of the real chord line. The published helix stays inside its band. Whichever is taken, the zero-lift angle has to be fitted again with it.

**Thickness past 45 mm** (*estimated*)
- **The shape of its fall:** near 10 % of the chord from 45 to 118 mm (3.0, 2.6, 2.25, 1.95, 1.65 and 1.4 mm at 45, 60, 75, 90, 105 and 118 mm), then faster to about 0.8 mm at the end. APC publishes the same 10 % for its 10x5E from 60 mm out.
- **To fit the 23.3 g:** hold the root's rows and scale the rest by one factor: 1.03 at a fill of 0.685, 0.99 at 0.70, 0.86 at 0.75. The low and high columns are for one station at a time: taken all along, they weigh 20 and 27 g.
- **T does not fix it.** In T the thickness trades against the pitch and the camber, and the high column carries that. Thickness alone cannot make T's height: it would take 6 mm at mid-blade and a 38 g prop.

## Against the sim's sheet

`props.blade` at some of its own stations, against this table:

| r, mm | Chord: sim, real | Thickness: sim, real | Pitch: sim, real |
|---|---|---|---|
| 14 | 16.3, 21.1 (−23 %) | 5.5, 4.5 (+24 %) | 55.0, 20.9° |
| 26 | 18.8, 26.5 (−29 %) | 5.1, 3.8 (+32 %) | 38.3, 25.2° |
| 34 | 20.7, 28.7 (−28 %) | 4.5, 3.4 (+30 %) | 30.6, 26.0° |
| 46 | 23.0, 29.0 (−21 %) | 4.3, 3.0 (+44 %) | 23.9, 23.9° |
| 60 | 22.4, 27.1 (−18 %) | 4.0, 2.6 (+53 %) | 18.7, 21.3° |
| 74 | 19.3, 23.9 (−19 %) | 3.3, 2.3 (+45 %) | 15.3, 18.2° |
| 91 | 16.5, 19.7 (−16 %) | 2.6, 1.9 (+38 %) | 12.5, 15.2° |
| 106 | 13.5, 16.0 (−15 %) | 2.0, 1.6 (+25 %) | 10.8, 12.9° |
| 117 | 9.8, 12.9 (−24 %) | 1.4, 1.4 (0) | 9.8, 11.5° |
| 126 | 3.5, 7.7 (−55 %) | 0.5, 1.0 (−51 %) | 9.1, 10.9° |

The sim's blade is too narrow and too thick, and it weighs the same.

## The fillet

- **Seen from above** (*measured*): both edges meet the hub at a corner, with no flare. A radius over about 1 mm would show, on either side, and none does. The chord goes on narrowing right up to the hub.
- **On the upper face** (*measured*): the blade runs nearly flush into the hub's top, with a groove or step about 0.6 mm wide at the rim.
- **On the lower face:** *unknown*. No photo shows it.
- **How far it runs:** at most 1 mm past the hub's outline, so it has ended by 11.5 mm from the axis.

## The hub

| What | Value | Label |
|---|---|---|
| Outer diameter | **18 mm** | published (maker) |
| The same, in the maker's own photos | 21 ± 0.7 mm at the top rim, on the 254 mm disc; the 5 mm bore reads 5.0 on that scale | measured; it disagrees with the 18 |
| The hub's side in T | 17 ± 1.5 mm | measured |
| Height | **9.1 mm** (some shops: 9) | published (maker) |
| Bore | **5 mm**, with a recess round it Ø10.4 ± 0.4 mm; shops that write "9.5/5 mm" probably mean this | published; measured |
| The blade's root against the hub | **a little lower:** 7–8.3 mm tall of the hub's 9.1, its top near the hub's top | measured (T, at 12 mm) |

A barrel of 18 mm under a 21 mm rim would fit all three diameters, but that is a guess. The blade's free length starts between 9.0 and 10.5 mm.

## The section's shape

- **Read by eye:** a cambered blade section with a blunt, rounded leading edge and a smooth upper face. It has no rib and is not a flat plate. The lower face is not seen.
- **In the fits** it is an ellipse. The sheet's fill of 0.685 is a fair low value; a fuller root (0.70–0.78) is *assumed*, as the sheet's own note says.

## Material and mass (*published*)

- **Maker's words:** "Glass fiber Reinforced Nylon", **23.3 g** a prop.
- One shop calls it "carbon reinforced nylon", and the maker's own item code ends in CRN where another shop's ends in GRN. The maker's text is taken. No one gives a glass content or a grade.

## How the numbers were found

1. **From above, the maker's two photos** (the clockwise and the counter-clockwise prop, 2,000 px, about 6.8 px/mm). Scale: the tips on a 254 mm disc. The two agree on the blade's width within 0.5 %.
2. **The pitch from the same photos.** Neither was taken quite straight down, so the three blades show three different widths. A camera and one blade shape were fitted to both photos (0.05 mm rms on the edges), with the pitch at 75 and 90 mm held to the published 5 inches (±1.2°). **Corrected:** the first part took the pitch the fit found on its own as a check of that. It is not one: the heights' scale stays open even with both photos (step 6).
3. **From the side, T.** It sees two props from 4° above their plane. The blade as T sees it is 8.2 mm tall at 12 mm from the axis, 11.5 at 20, 14.9 at 35 and 14.2 at 45 (±0.5; 254 mm disc). The shape fitted from above, with an assumed thickness of 5.6 mm there falling to 3.5, predicted 10.4, 12.0, 14.6 and 13.3 before T was used. So T confirms the pitch from 20 to 45 mm and lowers the root's by about 2°.
4. **All together,** twelve fits with the thickness, the hub's height, T's scale and the smoothing varied: the pitch at 12 mm stays within 19.2–22.2°, the thickness within 3.7–5.4 mm.
5. **The method checked on another prop.** V shows a different three-blade 10-inch, twelve blades from as many sides. The same method, from the hub out to 45 mm, gives it a widest chord of 22.2 mm; the Gemfan 1050-3, which it resembles, is published at 22 mm. Its root behaves the same way: 28 ± 2° at 12 mm, a peak of 30° at 15–25 mm, 4.7 ± 0.4 mm thick at 12 mm and 3.5 ± 0.5 at 30.
6. **The outer blade** (the second part). The edges were read again from the same two photos, half-way between the background and the blade, with the whole tip outline as the feature the cameras share; the first part's readings came back within 0.1 mm (0.25 at the worst). The root's chord came back within 0.6 mm (28.4 against 28.0 at 30 mm, 29.7 against 29.1 at 40). The pitch was then held at sizes from 3.5 to 8 inches in turn, which showed what the photos do and do not fix. The blade's width moves by at most 0.8 mm over all of them, at 45 mm, and by 0.1 mm at 118.
7. **T again,** all three blades of both side props: 312 edge heights, the tips and the near blades' outlines, against the planform from above, with a cambered section and T's camera free (0.2–0.4 px rms on the edges, about 0.2 mm). At 20, 30, 40 and 45 mm it reads 21, 26, 26 and 25°, inside the root rows' bands.
8. **Other moulds.** From 40 mm to the tip the older props' planforms, from two shops' photos, lie within 1 mm of the present one's.

**Thickness, the evidence:**

| Source | 12 mm | 20 mm | 30 mm | 45 mm |
|---|---|---|---|---|
| The fits of this prop | 3.7–5.4 | 3.6–4.6 | 3.3–3.7 | 2.8–3.1 |
| V's prop (measured) | 4.7 | 4.2 | 3.5 | 2.5 ± 0.9 |
| APC 10x5E, two blades (published) | 5.4 | 4.4 | 4.0 | 3.1 |

**The same washout is published for a sibling size.** APC's own geometry for its 10x5E has the edge-to-edge twist peaking at 37.5° at 22 mm and falling to 19.5° at 12 mm. UIUC measured the same prop at 37.2° at 25 mm and 32.8° at 19 mm.

## What it does to the root's strength (*derived*, for the physics to redo)

By the rule that gives the sheet's 133 N (0.7·c·t²/6, 205 MPa, a force at 124 mm, flatwise share only):

| Force | The sheet's root | This root, 12 mm | Range |
|---|---|---|---|
| In the disc (a strike) | 133 N | **about 260 N** | 150–420 N |
| Along the shaft (a slap, thrust) | 190 N | **about 100 N** | 60–140 N |

- The flatter root is about twice as strong against a strike in the disc, and about half as strong against a push along the shaft.
- **No station stands out as the weak one.** In the disc the same sum falls slowly, from 260 N at 12 mm to 190 N at 45 mm. Along the shaft it stays within 86–104 N. Where the blade breaks is then set by the load and by the corner at the hub, not by the section alone.
- That corner has no visible fillet, so it concentrates stress. How much is not known.

## What is not known

- **The thickness,** at the root and along the blade, beyond the ranges above. Calipers on one prop would settle it.
- **The size of the outer pitch,** between 5 and 7 inches. A blade's leading and trailing edge heights over a flat table at 75 mm would settle it: 5 inches puts them 6.1 mm apart, 6 inches 7.3.
- **The lower face:** its fillet and its shape.
- **Which mould the drone carries.** Shop photos of older 10x5x3 props show a narrower root: 14 mm wide from above at 10 mm from the axis, against 18 on the maker's present photos, on a hub of 17–18.5 mm. Further out they differ from each other (24 and 27 mm at 45 mm, against 26). The two read again for the outer blade (iFlight's and RaceDayQuads') lie within 1 mm of the present one from 40 mm to the tip. This sheet is the present one, whose photos carry the size on the blade. T's side view fits it, but does not rule the older ones out.
- **HQProp publishes** no chord, pitch, thickness or fillet, and no drawing or scan of this prop was found.

## Sources

- HQProp, MacroQuad 10X5X3, the specification table and both photos (*published*): https://www.hqprop.com/hq-macroquad-prop-10x5x32ccw2cw-black-glass-fiber-reinforced-nylon-p0299.html
- The hub, mass and material again: https://www.readymaderc.com/products/details/86878-hq-macroquad-prop-10x5x3-2ccw-2cw-black-glass-fiber-reinforced-nylon
- "9.5/5 mm" shaft, 9 mm hub: https://www.unmannedtechshop.co.uk/products/hq-macroquad-prop-10x5x3-1cw-1ccw-black-glass-fiber-reinforced-nylon
- Older mould, photos: https://shop.iflight.com/hqprop-macroquad-prop-10x5x3-cw-ccw-4pcs-2-pairs-pro859?tag=10inch (also "carbon reinforced") and https://anubisrc.com/product/hq-prop-macroquad-10x5x3r-tri-blade-10%E2%80%B3-glass-reinforced-prop-choose-rotation1pc/
- Gemfan 1050-3, 22 mm widest, 9 mm centre: https://rotorvillage.ca/gemfan-1050-3-10-glass-fiber-nylon-prop-1cw-1ccw/
- APC 10x5E geometry, APC's file as kept in an open-source project's tests: https://github.com/Setuav/PyThrust/blob/main/tests/data/10x5E-PERF.PE0 (APC's downloads: https://www.apcprop.com/technical-information/file-downloads/)
- Older mould again, photo: https://www.racedayquads.com/products/hq-prop-macroquad-10x5x3-tri-blade-10-glass-reinforced-prop-ccw
- Seven 10-inch props' geometry and static thrust, UIUC volume 1 (APC E 10x5 and 10x7, Graupner 10x6 and 10x7, APC SF 10x4.7 and 10x7): https://m-selig.ae.illinois.edu/props/volume-1/propDB-volume-1.html
- APC 10x5E, measured by UIUC: https://m-selig.ae.illinois.edu/props/volume-1/data/apce_10x5_geom.txt
- Letters T and V (the pilot's photos), local only.
