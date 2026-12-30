# W27: the contacts' faults that reach a flight (`w27-pilot-flight` 1.13)

Several reviews of the strike units parked faults on the contact law (`Contact/ContactModel.cs`): tunnels through boxes that nothing had passed, and force spikes of tens of kilonewtons in one step. This note gives each one's cause by the step where it goes wrong, the rule that was built, and what is left.

- **What flies: the edge release,** `ContactSpec.FaceLatch`. A latched face ends at its box's edges (section 1). `ContactModel.Member` and `PastItsEdge`, `RoundMember.Box`. It closes the tunnels. Off, the build is the line bit for bit.
- **What was built and does not fly: the way out,** `ContactSpec.ExitDepth`, off. A capsule's latched depth is how far it must go along its normal to leave the shape (section 2). `ContactModel.Hold` and `WayOut`, `RoundMember.Exit`. It is task 1.13b's.
- **Why it is off** (*measured*, the review of 1.13, model 140, one flight at a time). It reads a resting blade at its deep end, and the blade throws its load on the shaft:

| 100 hard hits on `drone.json` | the line | the release | the release and the way out |
|---|---|---|---|
| Flights that log a Tunnel | 2 | 0 | 0 |
| Props lost with their shaft (flights) | 18 (16) | 19 (19) | 45 (44) |
| Flights that crash | 22 | 22 | 27 |
| Flights with a blade's pair over 1 kN | 0 | 1 | 41 |

  With the blades left on the line's reading it lost 21. And `WayOut` takes a far face when the soonest one is covered: slide #443 (seed 3) gives a tube 1.1 mm in a soil box's side the box's top, 173 mm.
- **The tests:** `FaceLatchTests`, every literal worked by hand in the comment above its test.
- **Labels:** *measured* (flown here), *derived* (worked here), *assumed*.

## Verdicts

On what flies, the release alone.

| # | Item | Verdict | The numbers |
|---|---|---|---|
| 1 | A part pressed into a box slides off its side and "tunnels" | **closed** | A latched plane went on past its box's edge. In 200 hard hits on model 140 8 flights log a tunnel on the line and none with the release. |
| 2 | A blade's resting segments returned deep, 34 kN in a step | **the 34 kN closed by the entry rule (model 139); a smaller rest of it is open** | A blade back at rest near where it last rested still reads its rotor's turn as pressed, up to 2.5 kN on model 140 (section 3). |
| 3 | An arm's capsule read 1.0–2.7 m deep | **cause found, open: 1.13b** | A capsule's pair is read over the place its plane was taken at, not where the capsule is in. Range #61 Slide (seed 2) pushes 30.9 kN; with the way out 163 N. |
| 4a | A wall stops a drone the same however thin | **two causes found, stays red** | The capsule's reading (1.13b) and `Slot`, which reads a resting blade past a thin box's middle as lying in a slot it cut. With both mended on trial every speed from 8.5 to 9.0 m/s agrees. |
| 4b | A frame part at its force | **cause found, stays red: 1.13b** | Its arm lies 20.5 mm in a soil box while its pair reads 3.2 mm clear: item 3's fault, not a margin. |
| 5 | Lodged in the window frame | **not this rule's** | A fixture that hangs on how the drone flew there. |
| 5 | The wires band's rare tunnel | **stays red** | A tube on a thin round member, which the release does not reach (section 4.3). |

## 1. A latched face ends at its box's edges

### 1.1 The step where it goes wrong (*measured*, model 138)

Hard hit 19 on H01_D's wall, the skids' drone. `skid_left`'s end support, a 5 mm sphere, is wedged between two rubble blocks.

| Step | The support's pair on block #3119 (201 × 32 × 220 mm) |
|---|---|
| 7054 | touches its under face, 0.20 mm, an ordinary contact |
| 7055 | a leg's set moves the shape 10 mm in one step: 10.19 mm deep, latched (its core 5.2 mm in the block) |
| 7056 | its core has left the block by its side. The query's normal is the side's, square to the latched one, so the latch is kept: 10.20 mm, "flipped" |
| 7056–7100 | the plane presses it 10.2–10.3 mm for 45 steps while it travels beside the block |
| 7101 | the block leaves the 0.1 m margin: the pair is lost while latched and pressed, and is logged as a Tunnel |

In the same steps `skid_left`'s capsule reads 30.8 mm on the top of the same block from beside it, and the contacts push 877 N.

Over the surveys, pairs latched on a box, out of it and no longer under the face they are latched on (*measured*, model 138):

| | Such pair-steps | Of them pressed | Deepest |
|---|---|---|---|
| 100 hard hits, the skids' drone | 4,223 | 4,137 | 70.3 mm |
| 100 hard hits, `drone.json` | 13,695 | 11,801 | 46.4 mm |
| 360 grazes | 8,001 | 7,782 | 44.4 mm |

**On the pilot's drone it broke legs** (*measured*, model 139). `SessionTests.TheSummaryNamesTheDamage` drops the drone at 1.0 m/s, carried 1.5 m/s sideways, with a steel kerb 8 mm tall and 30 mm deep under the rear-left foot, a sphere of 3 mm. The foot leaves the kerb's edge 12 ms after it touches. The plane then goes on pressing it, 7 mm deep, until it is 14 mm beside the kerb, and over seeds 1 to 20 the leg is pulled out of its clamp on 12. With the release the foot is let go 3 mm past the edge and the leg cracks at most: 0 of 20. On a kerb 120 mm deep, which the foot does not leave, line and release agree on every seed (19 of 30 legs off, by the same loads); the test now stands on that kerb.

### 1.2 The cause in the code

Three lines carried it:

- **The latch** (`Update`): a latched pair whose core is out of the shape keeps its plane unless the query's normal has a positive part along it. A side face's normal has none.
- **The plane** (`Depth`): r − n·(c − P), a whole plane, wherever the core is.
- **The tunnel test:** a latched, pressed, flipped pair that the query no longer sees.

`ContactSpec.RollOff` (w9-village-physics 2.6d) had mended the same on round shapes: `RoundMember.Read` answered `Face` for a box.

### 1.3 The rule (*derived*)

**A latched plane is the face it was taken on, and a face presses a part only where the face is.**

- **Under the face** (the line through the part's core point along the latched normal n meets the box): the plane, untouched. To the bit, so a pair that never leaves its face flies as before.
- **Past the edge:** the box meets the part by its edges and corners, round members of no radius. The depth is what the core must go along n to leave the box grown by the part's radius r: its three slabs, each r thicker along one axis, and its twelve edges' capsules. For a core e past an edge and h over the face's plane that is **√(r² − e²) − h**: the plane's r − h at the edge, less from there, and −h, the give still under the plane, where the part drops off at e = r.
- **Beside the box** (the line misses the grown box): the part is clear of the box. Its latch lets go, an ordinary break, and the next query meets it afresh. Until then no pass of the step reads it (`Redepth`). Its old plane, read there with no latch to end it, pressed a blade that lay slack 7 mm deep with 1.3 kN for the step it was let go in, in 6 of 8 hits looked at on model 142 (`LetGoBesideTheBoxNoPassReadsItsPlaneAgain`).

A capsule is under the face while any of its core is (`WhileAnyOfItsCoreLiesUnderTheFaceAPartIsBorne`: an arm carried out over a box's corner bears its 89.5 N to the last millimetre, though the place it was latched at was left 40 mm before).

This is `RoundMember`'s own law, carried to the one shape it left out.

**How thick the box is plays no part.** The depth is the part's give, a rigid box's face does not move, and a part pressed 23 mm onto a 2 mm plate is held and let go as on a 0.2 m block (`HowThickTheBoxIsPlaysNoPart`: the two force traces agree to 2·10⁻¹² N).

**Rising on the edge.** A pair that left its box by its side and then rises over the face's plane, still past the edge, keeps its latch (`PastItsEdge`). Model 138 handed it to the query's nearest point, the edge, as its core crossed the plane: an overlap its give along n had made, read on the part's stiffness square to n. For a motor's can 10 mm past an edge that is 1,622 N sideways in one step (the arm's 200 kN/m in its plane on 8.6 mm), where the edge bears 181 N along n.

### 1.4 What a Tunnel still is

A pair lost while its part lies under the face it presses: with the rule and without (`APairLostUnderItsFaceIsATunnelAndBesideItNone`). A pair lost beside its box logs none.

### 1.5 Limits (*assumed*, each named)

- **The edge holds along n to the last of the radius, and pushes nothing outward.** A real sphere on an edge is pushed off it once its centre is past the edge by r·sin(atan μ), about half its radius at μ 0.55–0.65. The rule holds it up to 0.5 r longer: 1.5 mm for an arm, 2.5 mm for a skid, 9 mm for a motor's can.
- **A part let go at an edge drops what is left of its load in one step** (*measured*, the review's made paths): its give under the plane past its radius, k·(depth − r), 126 N for an arm 10 mm in. The line dropped the whole of k·depth 0.1 m later, as a Tunnel. A capsule read at its plane's place can also jump to the edge's reading there, up to 2.6 kN on 18 of 300 paths; that reading is 1.13b's.
- **A flush seam is an edge too.** A part that slides past the seam of two flush boxes is let go its radius past it and met afresh by the next, where the line held it 0.1 m more and then logged a Tunnel. No part of the pilot's drone latched on a buried face in its 100 hits (the review).
- **A cylinder's cap and rim keep the plane.** No pair was flipped on a cylinder in any survey here (0 pair-steps).
- **A box that carries a soil surface keeps its own rule** (E01's soil boxes, design 5). The same fault is flown there: section 5.

## 2. The way out: built, off (task 1.13b)

*Nothing of this section flies.* It is the cause of items 3 and 4b, and the rule that waits in `ContactSpec.ExitDepth`. "The way out" and "both" below are flights with it on.

### 2.1 The step where it goes wrong (*measured*, model 138 and the entry rule's head alike)

Range #61 Slide, seed 2. The drone lies on its side on S04's straw mat, `arm_fl` 65° to the mat, its lower end going on at 1.3 mm a step.

| Step | `arm_fl_b`'s capsule (3 mm) |
|---|---|
| about 7140 | its lower end comes into tile #8's top: a pair, latched there |
| 7175 | the end is 21.5 mm under the top of #8. The pair's plane point lies 12 mm back, where the end came in, and the pair reads the stretch over that point: **8 mm clear**. Nothing bears the end |
| 7176–7177 | the capsule's middle rests on the edge of tile #77, an ordinary contact, 2.6–2.9 mm |
| 7178 | inside the mat the end crosses into tile #101 by a buried face. `LayerFace` takes for it the face toward the plane the arm presses the layer on. The only pressing pair is #77's edge, its normal mostly level, so that face is #101's far end: **2,700 mm deep** |
| 7179 | the contacts push **30,887 N**; the body gains 5.2 m/s |

### 2.2 The cause in the code

`Depth` read every pair at `Closest(A, B, P)`, the core point nearest the plane's own point P.

- For a sphere that is its centre, wherever P lies.
- For a capsule outside a shape it is the query's own nearest point.
- For a capsule with its core **in** the shape, P is where the plane was taken, and the core point nearest it is neither the query's nor the deepest. Standing steep on its end it reads cos² θ of the end's depth under the plane (the point nearest P lies up the slope). Going on along its own length it leaves P behind.

`LayerFace` is not at fault: its "deepest pair the part presses the layer on" guards itself once that pair reads right, since a part inside the mass has a pair deeper than its radius and an edge it rests on from outside has not.

### 2.3 The depth, by hand (*derived*)

**What a latched pair's depth is.** The part's give along the latched normal n: how far the part must go along n to leave the shape. For a part with core segment x(t) and radius r on a box B it is the greatest s at which some core point x(t) + s·n still lies in B grown by r. The contact is where that core point leaves the box. The box's thickness and the place the plane was taken at are not in it.

- **On a face** (n the face's normal) every core point under the face leaves it at r minus its height, so the lowest one decides: r − min h.
- **On an edge** (n between two faces' normals) a core point off the edge leaves by one of the two faces, and sooner the farther off it lies: by cot φ or tan φ of its distance, φ the normal's angle from one face's normal. So the point over the edge decides, until the part is turned flat onto a face.

The two are one reading, the greatest exit along n. The lowest point along n (this unit's first build) is that reading on a face only.

Each case worked by hand, and checked by brute force over the core and s (a script that shares nothing with the sim):

| Case | Part | By hand | Contact | Model 138 reads | The lowest point reads |
|---|---|---|---|---|---|
| Flat face | an arm's edge (r 3 mm) sloping 30°, its end 7 mm in | 7.00 mm | over the end | 6.00 mm, less as it goes on | 7.00 mm |
| Box edge | the arm level across an edge that points up, pressed 4.97 mm | 4.97 mm, 89.5 N | the edge | 4.97 mm, the edge | 4.97 mm, at the arm's end, 87 mm off: a moment of 7.8 N·m that is not there |
| Box edge, rocked 10° | the same arm turned about its point over the edge | 4.97 mm, 92.1 N (5.02 mm with the tube's slant, below) | the edge | 4.91 mm, 91.0 N | 20.08 mm, 372 N |
| Tile seam | a skid (r 5 mm) lying 12.6 mm under a tile's top, 181 mm of it in the tile, the rest over the next one | up: 17.6 mm. Along the skid: 186.2 mm | up: the top | 5.00 mm, along the skid | 186.2 mm, along the skid |
| Soft mat | a leg's tube (r 5 mm) at 60° in straw, its end 40 mm in | 40.0 mm | over the end | 13.75 mm | 40.0 mm |
| Thin sheet | the flat face's arm through a 2 mm plate | 7.00 mm | over the end | 6.00 mm | 7.00 mm |
| Upright tube | a leg's tube, its end 95 mm in straw | 95.0 mm | over the end | **5.00 mm, for ever** | 95.0 mm |
| Box corner | an arm's end past both edges by 2 mm, 4 mm under the top, the arm leading away | 5.00 mm; clear from 2.12 mm (r/√2) on | the corner | 7.00 mm | the edge law's: 5.00 mm |

- **Model 138's column.** Its plane point P is taken as the core goes in, at depth r, and the core point nearest P is read from then on. Pushed on by z, a core at θ to the face reads r + z·cos²θ: 3 + 4·0.75 = 6.00 mm, 5 + 35·0.25 = 13.75 mm, and r for an upright one, whatever z is.
- **The tile seam is not the depth's to mend.** 186.2 mm is how far the skid must go along itself to leave that tile, so the reading is right for that normal and the normal is wrong: the skid never came in by that side. The query names the face nearest the core's deepest point, and across a box's edge that point lies where two faces are equally near (`ShapeMath.MinimizeAlong` says so): which it names turns on the search's last step. So a second rule is needed, for the normal of a part found inside a box with no first touch: **the face it leaves soonest**, the least of the faces' depths by the same reading. Here up, 17.6 mm. The faces are those the drone's side sees (`BodySide`'s premise: the drone is never inside a shape, so a thin wall's far face is no way out), and none that leads into another shape: a part with 1.3 mm of it in the next tile does not leave that tile by the seam. It is chosen before the sphere that carries the skid's touch is judged (`SameSupport`): judged on the tile's end, the skid flickered on and off its own support, 12 events a second at rest.
- **Against brute force.** On 442 made pairs the law's reading never passes the part's way out found by a search that shares nothing with it, and never falls short of its core's way out and its radius, both to 10⁻¹⁵ m (`TheWayOutAgainstBruteForce`).
- **The tube's slant.** Where a slanting tube crosses an edge the surfaces overlap along n by r/cos δ, δ the core's angle to the plane square to n. The reading takes r there, as every pair of model 138 does: r·(1/cos δ − 1) short, 0.05 mm for the rocked arm.

### 2.4 What it makes true, switched on

- `ACapsulesLatchedPairIsReadAtItsEndUnderAFace`: an arm's edge 30° down, its end 7 mm in a block and carried 40 mm on, carries k·7 mm = 164.8 N at every step (k = 1/(cos² 30°/18,000 + sin² 30°/310,000) = 23,544 N/m). The same through a 2 mm plate and set down with no first touch. Model 138 reads 141.3 N at once, 80.1 N after 6 mm and nothing from 14 mm.
- `AnArmRockedOverABoxesEdgeKeepsItsOverlapThere`: 89.5 N level, 92.1 N rocked 10°, at the edge, with no moment about it.
- `APartAcrossTwoTilesSeamIsBorneByTheirTops`: up by both tops on 20 dips, on lawless straw and on steel, with 181 mm of the part in the outer tile and with 1.3. Model 138 presses it along itself.
- `AnUprightTubeIsReadAtItsEndHoweverDeep`: 10.5, 23.6 and 49.9 N at 20, 45 and 95 mm; model 138 2.63 N at each.
- Range #61 Slide (seed 2): 163 N at most, 30,887 N without.
- **Item 4b, for its own reason.** E01's drop #438: `arm_fr_b` lay 20.5 mm in a soil box at step 5743 while its latched pair read 3.2 mm clear, so "its spring's overlap at its force" was 0 and the 20 mm allowance alone was passed by 0.3 mm. With the way out no frame part of that drop lies deeper than its pair reads (21.9 mm by both at the most, a motor). On 139 the drop flies another path and lays none past 20 mm.

### 2.5 The upright tube that reads its radius for ever (*measured*, *derived*)

`LayerTests.AHardLandingOnAMattressStopsAtItsStroke` presses the skids' drone level into S04's 125 mm of straw to 20 times its weight. Its own model stops at the stroke, 100 mm, with the way out and without. Its known-wrong, with no stroke limit, compressed the straw 126 mm as flown and 107 mm with the way out.

**It is an older fault of the line's.** A leg's tube stands upright, its end 15 mm over the skid's bottom. From 20 mm of press on, model 138 reads it at 5.00 mm:

| Pressed | The four half-skids | The tubes' ends, model 138 | The tubes' ends by hand, 525.4 N/m each |
|---|---|---|---|
| 20 mm | 115.3 N | 10.51 N | 10.51 N (5 mm) |
| 60 mm | 346.0 N | 10.51 N | 94.6 N (45 mm) |
| 110 mm | 634.3 N | 10.51 N | 199.7 N (95 mm) |

525.4 N/m is the straw under a tube's end cap by the mat's law, 570.9 N/m, in series with the tube's own 6,600 N/m. With the way out the model carries the hand's loads to the printed digit (94.58 N at 60 mm). So the 20 g are reached at 110.2 mm of press instead of 130.0 mm, the leg gives 3.0 mm of it, and the straw 107.1 mm.

**Which stop is right.** The stroke's, 100 mm, in both. Of the known-wrong's two, 107 mm is what its own laws give; 126 mm rested on the frozen reading.

**A second fault the freeze hid** (the skids' drone only, not mended here): the tube stands on its own skid, so its end presses straw the skid has already pressed, and the two are counted side by side. On the pilot's drone each leg ends in its tip's sphere, which carries the tube's touch whole (`SameSupport`): its rest on straw is the same to the printed digit with the way out and without.

### 2.6 The four tests this section's readings turned red, each by its cause

- **The mattress** (`LayerTests.AHardLandingOnAMattressStopsAtItsStroke`): the line's own fault, 2.5. Its model passes with either reading. As flown its known-wrong compresses the straw 126 mm, past the mat's own 125, and the test stands as it was; with the way out it is 107 mm, and 1.13b restates it.
- **The straw** (`RangeContactTests.OnS04sStrawItSinksIntoTheMat`): the first build's fault, the seam of 2.3. Its known-wrong flies the straw without its layer's law, so `LayerFace` gives no face; in 1 step of about 260 the query named the tile's end, the reading took the skid's length for it (169 mm), the leg broke and the drone tipped. With the face a found part leaves soonest it rests as on model 138: 18.030 mm, no event in the last second. Nothing is restated.
- **The braking rotor** (`EntryTests.ABrakingRotorIsStoppedByAHardFace`, on 139): a bound by hand that left out how the blade is drawn. Its blades come to rest on what one step's 2 mm press puts in, and the test held that to the square tip's two corners, 0.76 and 2.00 mm in at phase 7, 338 N. The contacts hold each edge as a capsule to the tip with its round end 0.9 mm past it: 1.78 and 2.72 mm in, 550 N by the same hand. Read up the edge from its end (138) it carried 244 N, at its end 363 N. As flown, on the line's reading, the test stands as it was; 1.13b takes the edges as they are drawn. That a blade reaches 0.9 mm past its tip is the blade sheet's.
- **The held load** (`StrikeReachTests.AHeldLoadBendsTheWholeArmAtTheSheetsStrength`): the first build's fault, the edge of 2.3. The blade the drone is dropped on lies across the steel block's edge (normal (0.08, 1, 0)); the lowest point put its load 8.5 mm past the block, where nothing is, its peak went from 172 to 260 N and the blade broke. The broken blade's rotor then turned and struck the block, and a strike is what the test's switch, the reach, rightly changes. As flown and at its way out the blade bears at the edge, 172 and 175 N at most, holds, and both flights agree. Nothing is restated.

## 3. The returned blade (item 2)

On model 138 the fault is flown: hard hit 97, step 6404, `rr` stops (82 rad/s to 0) with the drone falling at 3.9 m/s, its blades come back 3.5–74 mm deep in the floor's masonry with 0–26 mm of it slack, and step 6405 pushes 33,151 N up.

The entry rule (model 139) closes it: a blade back at rest inside a rigid face where it did not last rest lies unloaded (`ContactModel.Returned`). On its head the largest push over 100 hard hits is 9.0 kN (the skids' drone) and 9.8 kN (`drone.json`), each a fall onto rubble ramped over four or five steps. With both rules on that head: 9.6 kN on `drone.json`, the same kind of step, and on the skids' drone 9.0 kN but for one hit, 13.9 kN, section 4.3's.

On model 138 the same fault still leads with either rule or both (hit 97's step 6405 again, 49.6 kN on its new path; hits 3 and 5 on `drone.json`, 23.1 and 11.2 kN, traced pair by pair: a rotor stops, its blades return 4 to 82 mm deep with little or no slack, and 8 to 10 of their pairs push 0.3 to 5 kN each).

**What is left of it** (*measured*, an older fault, here a little more often). A blade that comes back to rest within a chord of where it last rested reads as pressed whatever its rotor's turn brought it in since, and that is not a spring's. Counted in 100 hard hits on `drone.json`, a resting blade pressed under 3 mm in one step and over 10 in the next, which no fall under 7 m/s makes:

| | 139 | release | both |
|---|---|---|---|
| Such steps (flights) | 35 (22) | 49 (30) | 66 (38) |
| The largest push in the step after, N | 4,411 | 9,888 | 5,894 |

The rules did not make it. They read the blade where it is (10.4 mm for the 6 or 7 a point up its core gave), and the flights part. By energy the turn cannot do it: a rotor under the rest speed holds ½·6·10⁻⁵·7.3² = 1.6 mJ (*derived*), which presses a blade's 25 to 120 kN/m by 0.2 to 0.4 mm. **Plan** (the entry rule's unit or the hub's give): on a rigid face a returned blade keeps what it had pressed, and its rotor's turn adds no more than that energy and the motor's torque pay for. Forgiving the turn whole was tried in `w26-contact-step` 1.15 and let the rack's motor work a blade into the rail a step at a time, so the torque has to be in it.

With the way out one reading of it is mended too: `Returned` compares the blade's depth now with its depth where it last rested, and read the second at the core point the first is deepest at. With the switch each is read at its own.

The blades the entry rule leaves unloaded tens of millimetres in masonry are the hub's give's (1.10d); with the edge release they no longer end as tunnels.

## 4. What was looked at and left

### 4.1 `AWallStopsADroneTheSameHoweverThinItsCollision` (item 4a): stays red

Its known-red note blamed a leg's give in a thin box. Flown step by step (8.7 m/s, a slab against a 1 cm skin), the first difference is in the **blades**: the disarmed rotors' resting segments.

1. **Step 27, the capsule reading** (1.13b's): on the skin a segment through it reported "through during the step" and kept a stale reading point; on the slab the query's point was read.
2. **Step 37, `Slot`** (left): a resting blade's segment found past a thin box's middle has the box's far face as the query's nearest, and the hub's line enters by the near one. `Slot` reads "another face than the contact's" as the blade lying in a slot its passes cut, and gives it no load. On the slab the same segment is pressed.

With the way out and, on trial, `Slot` not counting the face opposite the hub's as a slot, the slab and both skins agree to the printed digit at 8.5, 8.7, 8.8, 8.9 and 9.0 m/s and within 0.4 % at 8.6 (the test asks 0.5 %; flown again on model 139). With the way out alone the test's 2 cm skin is 6 % over the slab's impulse at 8.7 m/s.

**Plan:** decide a slot by the rotor's passes (`_appeared`, which already gives such a blade its overlap as slack), not by which face the query names; in a thin box take the face the hub's line enters by, as `BodySide` does for every other part. It changes what a resting blade bears on thin rubble (H01_D's 16–32 mm plates), so it belongs with the resting blade's units, on its own switch.

### 4.2 Lodged in the window frame (item 5): stays red

`RuinContactTests`' three names fly the drone into R01's window frame and count on it lodging there. Since the reach (model 133) the flight strikes the ruin's timber first and comes off the frame. Nothing in the frame's contacts is shown wrong by them.

**Plan:** a made pose (the skids set down in the frame, as `FaceLatchTests`' bench sets a part), so the carry's capacity and the buffer are judged without a flight to get there.

### 4.3 The wires band's draw 4 at 5.61 m: stays red, and the clamp's jaws

On model 138, and with the edge release alone, `leg_fr`'s tube, latched on L03's cable and past its axis, is lost at step 11651, 124 mm deep: a Tunnel. With the way out the flight is the same to step 11648 and parts there by 0.01 m/s; the tube's pair lives one step longer and its contact point slides into the clamp's jaws. `ClampedTube` then reads the pair's whole depth, 118.5 mm, on the clamp's mount, 308 kN/m: **37.5 kN in one step** (the pair's peak 146 kN), and the leg comes off by clamp slip.

The same step is flown once in 200 hard hits with the way out (the skids' drone, hit 76): `leg_fr`'s touch on a block's edge, 12 mm deep, slides along the tube into the jaws, and the contacts push 13.9 kN. The way out does not make the fault, it follows the touch along the tube, which model 138 lost.

**The jaws' fault is the line's, the same on every latch** (*measured*, the review's made case): `leg_fr`'s tube of `drone.json`, pressed 12 mm (79 N) 8 mm under its clamp's edge and the touch then carried into the jaws, pushes 3,696 N in one step and logs a Crash, on the line, with the release and with both. In 100 hard hits, 360 grazes and 240 slides the pilot's drone never met them loaded.

Neither is mended. The tunnel is a tube on a round member, 6.6 kN/m against a 4.7 kg drone at 6 m/s. The step is the jaws' stiffness put at once on a depth made on the tube's own.

**Plan** (1.13b for the jaws, the legs' unit for the tube on a thin member): the mount bears from where the touch came into the jaws (that depth as the pair's slack there), and a tube pressed past a member's axis loads its leg to the break before it passes.

### 4.4 Smaller findings

- **E01's soil boxes log the same slide-off as a Tunnel** (a skid latched on a soil box's face, 10–13 mm, travelling 95 mm beside it): 3 flights of 2,240 slides on model 138 and on 139. The rule leaves boxes that carry a surface to design 5's own law, as `RollOff` does. With the release the same 3; with the way out too, 4. The sweep judges them by the soil's depth.
- **`MotorDamaged` twice in a step** (the sweep's EventsOnce): a bell's dent that grows in two of a step's four passes logs each. E01's drop #438 meets it with the rule; hard hits meet it on every model.
- **A loose piece is born pressed** (an older fault; the piece is seen, it pushes nothing on the drone). A leg that breaks off starts its own contacts at the drone's pose, and what the leg stood in becomes its springs' overlap at once. Its flights are unit 1.14's. Here a piece only keeps the latch before this unit (`LoosePieces`): its "body's side" is the drone's origin at the break, whirled round with its spin, and a pair let go at an edge and met afresh takes a face by it. With the release 2 pieces in 100 hits passed 10 J by that (105 J and 7.6 kJ), none on the line (*measured*, the review).
- **A pair through a block by more than any give** (a leg's set moves a skid 80–115 mm through an 87 mm rubble block, hard hit 90) was logged as a Tunnel only if it stayed latched until the block left the margin. With the rule it is let go at the block's edge and logs none. In 100 hard hits on `drone.json` 192 such pair-steps are one start pose: `support_rr` set down 33 mm through a 16 mm plate, in every flight, logged by neither.

## 5. Before and after (*measured*)

### 5.1 What flies: the release on the line at a16c2be4 (model 140)

Several flights at once, each thread on its own view of the map (`MapWorld.View`). "Off" is both switches off.

| | off | the release |
|---|---|---|
| Flights that log a Tunnel (events), 100 hard hits on `drone.json` | 2 (2) | 0 |
| the same, 100 hard hits on the skids' drone | 6 (11) | 0 |
| the same, 360 grazes (9 cells × 20 seeds, strikes on and off) | 0 | 0 |
| the same, 2,240 slides (448 points × 5 seeds, the skids' drone), all on E01's soil boxes | 3 | 3 |
| the same, 448 slides on `drone.json` | 0 | 0 |
| Props lost with their shaft (flights), 100 hard hits on `drone.json` | 18 (16) | 19 (19) |
| the same, 100 hard hits on the skids' drone | 120 (88) | 122 (88) |
| the same, 360 grazes | 3 (3) | 3 (3) |
| Flights that crash: hits on `drone.json`, on the skids' drone, grazes | 22, 37, 20 | 22, 36, 20 |
| Largest push in a step, N: the same three | 2,995, 9,009, 4,074 | 2,995, 9,009, 4,074 |
| Largest push, slides, N | 30,887, and 3,432 on `drone.json` | the same |
| A blade back pressed (section 3), hits on `drone.json`: steps (flights), the next push at most | 186 (45), 2,467 N | 190 (46), 2,467 N |

- The slides' 30.9 kN is #61 (seed 2), the arm of section 2, which the release does not reach: 1.13b's.
- The slides' tunnels are section 4.4's soil boxes, older and left.
- The earlier surveys of this note flew several flights at once over one shared map. Those hashed flights are the same bits flown apart: 176 of 176.

### 5.2 Model 142: more Crash events in the one landing the hard hit makes

100 hard hits on `drone.json`, once each, on the line at 1651d864 (model 141, both switches off) and with the release.

| | the line | the release |
|---|---|---|
| Flights that log a Tunnel | 1 | 0 |
| Props lost with their shaft (flights) | 21 (21) | 10 (8) |
| **Flights that log a Crash** (50 g) | **33** | **73** |
| Each flight's hardest touch, g: a quarter, the median, three quarters | 37, 41, 54 | 47, 55, 66 |
| Flights that end upright | 30 | 55 |
| Largest push in a step, N | 4,640 | 6,000 |

- **Where the flights part** (hit 5, traced pair by pair; hits 10 and 16 part within 3 steps of it). From step 3185 the line pushes the drone up to 41 N through a blade's tip that has left its box: read 3.1 mm deep on the box's side, carried on past its edge, where the blade is 6.3 mm clear of the box. The release pushes nothing there. That push is the fault of section 1. It ends 0.04 m/s apart, a second before the drone meets the floor.
- **What the crashes are.** All 106, on both sides, are on `support_fr`, at 3.1 to 3.2 m/s in the mean, 96 of them within a tenth of a second (steps 4,200 to 4,310). Half are within 2 g of the limit (medians 503 and 507 m/s² for 490). The hundred hits are near copies of one fall, not a hundred separate landings, so one small push before the fall moves many of them over or under the limit together. On model 140 the same count was 22 and 22.
- **What is not shown:** that hard landings in general log no more crashes. No other fall was flown on 142. The deep tests owe it: falls of many attitudes and speeds onto one floor, with the switch on and off.

### 5.3 The way out, on trial (off)

Flown with the unit's build before the review, on models 138 to 140 over one shared map. "Both" is the release and the way out.

| | 139, off | the release | both | 140, both |
|---|---|---|---|---|
| Tunnel flights, 100 hard hits, the skids' drone | 6 | 0 | 0 | 0 |
| Tunnel flights, 100 hard hits, `drone.json` | 7 | 0 | 0 | 0 |
| Tunnel flights, 360 grazes | 0 | 0 | 0 | 0 |
| Tunnel flights, 2,240 slides | 3 | 3 | 4 | – |
| Largest push, hits, the skids' drone, N | 9,009 | 9,009 | 13,927 (4.3) | 13,927 (4.3) |
| Largest push, hits, `drone.json`, N | 9,829 | 10,907 | 9,573 | 3,046 |
| Largest push, grazes, N | 5,961 | 5,961 | 6,834 | 5,819 |
| Largest push, slides, N | 30,887 | 30,887 | 11,906 (#430, a crash) | – |

These counts did not show what the way out costs: the props lost with their shafts, 45 for 18, are the review's.

## 6. The goldens

With both switches off the build is the line at a16c2be4 bit for bit: 276 flights hashed step by step with their events, 1,903,984 steps (100 hard hits on each drone, 60 strikes, 16 tip-ins). On model 140 every line of `fb --golden` too, by the review.

On model 142 with both off every line of `fb --golden` is model 141's again (71 of 71). The release moves no golden. The way out moves one, the range flight: the canister's nozzle, a slanting capsule with its core in S04's straw, read at its end (13.79 mm for 13.47 at step 10541 on model 139), at most 1.0 mm and 6.5 N apart and 0.7 mm at rest.

## 7. The mutants

Each a change of one line of the rules, built and run against `FaceLatchTests`, `CableTunnelTests` and the straw's rest; all 27 die. They were flown with both switches on, before the way out was put off.

| Rule | Mutants |
|---|---|
| The edge release | a box keeps its plane; no edges along x, or along y; the grown block twice the radius; a radius on the box's edge beside it; under the face always; never past its edge; past its edge without the flip; the release by the read point and not the core; the latch kept beside the box |
| The way out | an edge's plane kept under the box; the query's point; the held point ignored; a new pair not held; the core's lowest point (the first build); a tie to the far end; two axes' spans not met |
| A found part's face | none; one the body does not see; the first seen and not the soonest; one into the next shape; chosen after the carry is read |
| The rest | a returned blade's two placements read at one core point; off the box its last by the higher end; a loose piece at its way out; the header not writing the second switch, or not reading it |

Three lived until their tests were written: the first face seen, which every seam's part also leaves by (`APartAtALoneTilesEndLeavesByTheEnd`), and the returned blade's two (`AReturnedBladesLastRestIsReadAtItsOwnWayOut`). The last change, the pair let go that no pass reads, came after them: its test reads 205 N without it and none with it.

## 8. The cost (rough, on a busy machine)

`fb --contact-cost`, the contact phase of a step in its passes: the heavy case's start 60.6 µs on the line and 59.7 with both switches on; the floor 101 and 114 in one run, 61 and 73 in another, on flights that are the same bits, so the difference is the machine's. The verdict is a quiet machine's.
