# The root of the HQProp 10x5x3's blade, from photos and published data

The sim's blade sheet (`drone.json`, `props.blade`) gives the innermost station 16.3 × 5.5 mm pitched 55°, the pitch of a pure 5-inch helix. This note reads what the real blade does from the hub's face out to 0.35 R (45 mm).

- **Labels:** *published* (the maker's or a shop's words), *measured* (from a photo, with its scale and error), *estimated* (a fit or a sibling prop fills the gap).
- **Photos** are cited by letter only. Nothing from them is copied here.

## The answer

**The real root lies much flatter than the sheet has it.** The blade follows the 5-inch helix from the tip in to about 45 mm, levels off at about 26° between 28 and 35 mm, and comes back to about 20° at the hub. The helix there says 59–64°.

The three numbers at the root section, 12 mm from the axis, where any fillet has ended:

| What | Value | Range | Label | How sure |
|---|---|---|---|---|
| Chord (edge to edge) | **20.2 mm** | 19.4–21.0 | measured | good for the prop the maker sells now; an older mould is narrower (below) |
| Pitch | **20.5°** | 17.5–23.5 | measured | good: two methods give 20–22°; 55° is ruled out |
| Greatest thickness | **4.6 mm** | 3.7–5.4 | estimated | the weakest of the three: no photo shows this section end-on |

The strength goes with the thickness squared, so the thickness is what moves it most.

## The stations

`chord` runs edge to edge along the section. `le` and `te` are the edges' distances, seen from above, either side of the radial line through the tip's trailing corner. `helix` is the pure 5-inch helix, for comparison.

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
```

- **Chord, le, te, pitch:** *measured*. **Thickness:** *estimated*. The errors are the spread of the fits below, widened by judgement; they are not a statistical band.
- **Past 45 mm** the helix is right: the pitch reads 19.3° at 60 mm against its 18.6. At 75 and 90 mm the final fits are held to it (below).
- **The chord is wider than the sheet's** at every station: 29 mm at its widest against 23. The drone sheet read 22–24 mm from T by taking off an assumed thickness, and 29–31 mm with none taken off.
- **Mass check:** with the outer blade's fit, these sections weigh 22.4–25.4 g a prop (fill 0.685–0.75, 1,366 kg/m³), against 23.3 g published.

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
2. **The pitch from the same photos.** Neither was taken quite straight down, so the three blades show three different widths. A camera and one blade shape were fitted to both photos (0.05 mm rms on the edges). With no pitch given to it, the fit found 23–24° at 45 mm and 15–16° at 75 mm, against the helix's 24.2 and 15.1. It needs both photos: the clockwise one alone leaves the heights' scale open and gave twice the pitch. So the final fits also hold the pitch at 75 and 90 mm to the published 5 inches (±1.2°).
3. **From the side, T.** It sees two props from 4° above their plane. The blade as T sees it is 8.2 mm tall at 12 mm from the axis, 11.5 at 20, 14.9 at 35 and 14.2 at 45 (±0.5; 254 mm disc). The shape fitted from above, with an assumed thickness of 5.6 mm there falling to 3.5, predicted 10.4, 12.0, 14.6 and 13.3 before T was used. So T confirms the pitch outboard and lowers the root's by about 2°.
4. **All together,** twelve fits with the thickness, the hub's height, T's scale and the smoothing varied: the pitch at 12 mm stays within 19.2–22.2°, the thickness within 3.7–5.4 mm.
5. **The method checked on another prop.** V shows a different three-blade 10-inch, twelve blades from as many sides. The same method, from the hub out to 45 mm, gives it a widest chord of 22.2 mm; the Gemfan 1050-3, which it resembles, is published at 22 mm. Its root behaves the same way: 28 ± 2° at 12 mm, a peak of 30° at 15–25 mm, 4.7 ± 0.4 mm thick at 12 mm and 3.5 ± 0.5 at 30.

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

- **The thickness at the root,** beyond the range above. Calipers on one prop would settle it.
- **The lower face:** its fillet and its shape.
- **Which mould the drone carries.** Shop photos of older 10x5x3 props show a narrower root: 14 mm wide from above at 10 mm from the axis, against 18 on the maker's present photos, on a hub of 17–18.5 mm. Further out they differ from each other (24 and 27 mm at 45 mm, against 26). This sheet is the present one, whose photos carry the size on the blade. T's side view fits it, but does not rule the older ones out.
- **HQProp publishes** no chord, pitch, thickness or fillet, and no drawing or scan of this prop was found.

## Sources

- HQProp, MacroQuad 10X5X3, the specification table and both photos (*published*): https://www.hqprop.com/hq-macroquad-prop-10x5x32ccw2cw-black-glass-fiber-reinforced-nylon-p0299.html
- The hub, mass and material again: https://www.readymaderc.com/products/details/86878-hq-macroquad-prop-10x5x3-2ccw-2cw-black-glass-fiber-reinforced-nylon
- "9.5/5 mm" shaft, 9 mm hub: https://www.unmannedtechshop.co.uk/products/hq-macroquad-prop-10x5x3-1cw-1ccw-black-glass-fiber-reinforced-nylon
- Older mould, photos: https://shop.iflight.com/hqprop-macroquad-prop-10x5x3-cw-ccw-4pcs-2-pairs-pro859?tag=10inch (also "carbon reinforced") and https://anubisrc.com/product/hq-prop-macroquad-10x5x3r-tri-blade-10%E2%80%B3-glass-reinforced-prop-choose-rotation1pc/
- Gemfan 1050-3, 22 mm widest, 9 mm centre: https://rotorvillage.ca/gemfan-1050-3-10-glass-fiber-nylon-prop-1cw-1ccw/
- APC 10x5E geometry, APC's file as kept in an open-source project's tests: https://github.com/Setuav/PyThrust/blob/main/tests/data/10x5E-PERF.PE0 (APC's downloads: https://www.apcprop.com/technical-information/file-downloads/)
- APC 10x5E, measured by UIUC: https://m-selig.ae.illinois.edu/props/volume-1/data/apce_10x5_geom.txt
- Letters T and V (the pilot's photos), local only.
