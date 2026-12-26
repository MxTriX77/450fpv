# W27: a hub on its shaft under a short blow (`w27-pilot-flight` 1.10c)

`MotorShaft.Strike` read a blade's pass as a load held on the hub: its mean force times the hub's lever, against the shaft's yield and its break. A pass lasts 5–500 µs. The hub rocks on its shaft in 700 µs. So 0.06 N·s in 10 µs, a stub's pass against a wall, broke a 5 mm steel shaft that it can only make ring.

- **The hand numbers:** `python tools/flightbench/handcalc/w27_shaft.py [--beam]` prints every number of sections 1–5 and every literal the tests hold. `python tools/flightbench/handcalc/w27_hub_give.py` prints section 6's. Standard library, no sim code.
- **Labels:** *measured*, *published*, *derived* (worked here), *assumed*.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| L | A pass as a held load | **wrong for every pass but a long one** | The hub's period is 697 µs. A 10 µs blow loads the shaft by its impulse: 144 N·m for each N·s, whatever its peak force. |
| Q | The review's hand | **right in size, by two errors that cancel** | It clamps the shaft at the upper bearing (1.75 times too stiff) and hangs the whole bell at the hub (1.8 times too heavy): 8,780 rad/s, for 9,011 here. 0.06 N·s puts 8.65 N·m on the shaft (the review 8.4), 0.59 of its yield. |
| Y | Past the yield | **a blow has only its work to give** | Bends from 0.102 N·s and breaks from 0.682 in 10 µs. The review's 0.13–0.22 N·s to the break is an elastic shaft's (0.217 here). The 6.6 J the hinge takes on the way were left out. |
| D | A rotor stopped dead over 0.45 ms | **judged about as before** | Breaks from 0.712 N·s, 0.81 of the held load's 0.879. A stop of 2.3 N·s breaks the shaft on both. |
| B | The bearings | **the same peak load** | 0.06 N·s in 10 µs: 1,261 and 721 N, dents of 3.32 and 1.08 µm. |
| C | A step's contact forces | **need nothing** | They rise over 1–5 ms and swing over 4–7: 5 to 10 periods, a response of 1.05 to 1.10. |
| W | The bar: no prop lost to a pass under the least breaking blow | **met** | Over 100 hard wall hits the least that loses one is 1.16 N·s. First losses to a pass that did not stop the rotor: 56 before, 3 after. |
| **S** | **Props lost on a hard wall hit** | **not fewer yet** | **114 in 85 flights of 100 before, 129 in 90 after. A stub now lives to be "stopped dead" by the wall at 2,000 rad/s, and that stop breaks the shaft. By hand such a stop is not real: the wall pushes the hub aside. Section 6 holds what the next unit needs.** |

**Until the unit "the hub gives way to a wall" lands, a hard wall hit can still show a broken shaft.**

## 1. The hub on its shaft (*derived*)

A side force at the hub bends the shaft over its two bearings, and the rotor rocks about the upper one. The shaft breaks there, so the moment there is what counts.

| | Value | From |
|---|---|---|
| Stiffness against rocking, k_θ = 3EI/(l + s) | 657 N·m/rad (2.57·10⁶ N/m at the hub) | the 5 mm shaft (*published*), the hub 16 mm over the upper bearing, the bearings 12 mm apart (*assumed*, `drone.json`) |
| What rocks: the bell about the upper bearing | 7.35·10⁻⁶ kg·m² | 35 g, a thin shell (*assumed*, `MotorShaft`'s own) |
| The prop's hub, 2.92 g at 16 mm | 0.75·10⁻⁶ | *published* sizes |
| In all, as a mass at the hub | 31.6 g | |
| ω_n, T, a quarter | 9,011 rad/s, 697.3 µs, 174 µs | |

**What the one spring leaves out**, from the shaft flown as a beam (`--beam`), as moment over P·l for a 10 µs blow, in 1/s:

| The beam | Moment | Upper bearing | Lower bearing |
|---|---|---|---|
| **The one spring, as built** | **9,011** | **21,026** | **12,015** |
| The bare shaft on stiff bearings | 11,099 | 38,421 | 17,761 |
| With the bearings' give (Harris, *published*, 3.5·10⁷ N/m) | 9,005 | 27,909 | 15,386 |
| And the blades: 14 g of the 20 follow in that time | 6,773 | 19,630 | 10,705 |
| And the motor's fixed 89 g free to recoil | 3,926 | 12,509 | 7,140 |
| The bell's boss sleeving the shaft to 4 mm, with the give | 12,199 | 36,633 | 26,481 |
| And the blades, and the recoil | 4,267 | 15,154 | 7,671 |

- **The mount is bounded, not derived.** The arm is far too soft to matter in 0.1 ms (its tip swings in 5 ms). What gives is the motor's own mass, between free and held by its four screws and the arm's plate. The build holds it still, which is the upper bound.
- **The blades are left out** for the same reason, and because the stubs that load a shaft hardest have none.
- So the shaft's moment errs toward the damage, by up to 2.3 times for a whole prop on a motor free to recoil. The boss is the one thing that errs the other way, by a third.
- The bearings are the rougher: the beam's quicker swings put 0.6 to 2.2 times the one spring's load on them, and a dent goes with the load's square. Their drag and hum are small either way.

## 2. The response to a pulse (*published* form, re-derived)

The pass's force rises and falls as the blade enters and leaves the face. A half sine of its impulse stands for it (*assumed*): π/2 of the mean force at its peak, and never over the pass's own peak force. A pass whose peak is lower lasts longer, so the impulse is kept.

An undamped spring's peak under a half sine of time τ, over the load's own peak, with x = 2τ/T:

- **x < 3:** π·x/(1 + x) · sin(u)/u, with u = π(1 − x)/2 to x = 1 (the peak comes after the pulse) and π(x − 1)/(x + 1) past it (within it);
- **x ≥ 3:** the larger of sin(n·2π/(x + 1)) and the next n's, n = ⌊(x + 1)/4⌋, times x/(x − 1).

| τ/T | 0.1 | 0.25 | 0.5 | 0.81 | 1 | 2.5 | 10 |
|---|---|---|---|---|---|---|---|
| Response | 0.396 | 0.943 | 1.571 | 1.768 (the most) | 1.732 | 1.083 | 1.050 |
| 4τ/T, a short blow's | 0.400 | 1.000 | 2.000 | | | | |

It is continuous at both seams, 4τ/T for a short pulse (the impulse alone) and 1 for a long one (the held load).

**The hub's damping (*assumed*): about 2 % of critical or more,** a rotor in greased bearings on a bolted mount. The law takes each pass alone, as if the ring of the last one had died. The response itself needs no damping, but this does: passes on one corner come a median 3 ms apart, 6 % of them within 1 ms.

- **It errs away from the damage,** as only the boss's sleeve does beside it (section 1). On the pass trains of 100 hard hits, with the phases drawn at random, these passes would go over the yield only with the ring's help (*derived*, 13,319 passes; the review's own count beside it):

| Damping | 0 | 1 % | 2 % | 5 % |
|---|---|---|---|---|
| Extra passes over the yield | 833 | 31 | 19 | 4 |
| The review's | 865 | 53 | 18 | 5 |

- **It touches bends only.** The same flights log 117 bends by a pass. No extra shaft breaks at any damping, because a break takes 6.6 J of the hinge.
- **Where it would show first:** three blades meet the ring in step at 1,502 and 1,001 rad/s, every second and third swing of the hub's 1,434 Hz.

## 3. Past the yield (*derived*)

`MotorShaft` already bends the shaft by a hinge that hardens, k_φ = 57.5 N·m/rad. For a held load the hinge turns until it carries the load. A blow has only its energy to give, so reading the elastic peak as a held load would repeat the first error: half way from the bend to the break (0.392 N·s in 10 µs) it turns the shaft 0.73 rad where the blow's work turns it 0.115.

The shaft's peak moment M, from the elastic peak M_e:

**M² = M_y² + (M_e² − M_y²) · (R(τ/T′)/R(τ/T))²,  T′ = T·√(1 + k_θ/k_φ) = 3.53·T**

- For a short blow this is the energy balance exactly. For a long one it is the held load exactly.
- Between them it is an interpolation. Against the yielding spring integrated step by step:
  - **To 0.65 T** the moment is 1.00 to 1.12 of the spring's.
  - **Past 0.65 T** it is 0.90 to 1.47: the most at 3 T with an elastic peak of 1.35 M_y, the least at 8.8 T and 3 M_y. A break needs less than the spring's (0.71 for 0.81 N·s over 0.45 ms, 0.88 for 1.13 over 1 ms), so losses err toward the damage.
- **Whether a shaft bends is exact.** Under the yield the law is the closed form of section 2.
- **How far it bends is overstated past 0.65 T.** Over 1.5–2.5 T the turn is 10 to 25 times the spring's just past the yield (1.05–1.1 M_y) and 1.5 to 2.2 times at 2 M_y. At 0.65 T it is already 2.1 and 1.6 times.
- **Few of the flown bends lie there.** Of the 117 bends by a pass in 100 hard hits, 17 have pulses over 0.65 T, by the time each pass hands the shaft, stretched to its peak force. The law's bends are a median 1.2 times the spring's, 25 of them over 1.5 times, and 2.9 rad for 1.7 in all. Of the 125 losses one lies past 0.65 T.
  - The review counts 112 there, from the pass records' `LoadTime`. That is how long the load bends the blade; the shaft is given the contact's own, shorter time. `LoadTime` gives 112 here too.
- The hinge from M_y to M_u turns 0.287 rad (16°) and takes 6.6 J. Over the 15 mm of shaft that yields, that strains its skin 9.7 %. A tempered steel of 1.5 GPa stretches about 10 % (*published*), so the hinge's assumed hardening and the steel agree.

## 4. The blows

| Blow on the hub | The law | Model 136, held |
|---|---|---|
| 0.06 N·s in 10 µs | 8.65 N·m: whole and straight | 96 N·m: broken |
| The least that bends, in 10 µs | 0.102 N·s | 0.0092 |
| The least that breaks, in 10 µs | 0.682 N·s | 0.0195 |
| The least that bends, over 0.45 ms | 0.153 N·s | 0.414 |
| The least that breaks, over 0.45 ms | 0.712 N·s | 0.879 |
| 2.3 N·s over 0.45 ms | broken | broken |

A stop of 0.45 ms bends the shaft sooner than it did, because it falls in the response's peak (τ/T 0.65, 1.71). That overshoot is real.

A push off the hub's plane adds the blade's own bending, as before, up to its root's strength. It gets the same response. Without it 61 corners of the 400 are first bent by a pass, for 77 with it, and the props lost are the same within 6.

## 5. What a step's contact forces do

- A can pressed on a wall swings on its 200 kN/m in 4–7 ms, which is 5–10 T. The response is 1.05–1.10. They stay the held loads they were.
- **A resting blade's load is another matter, and not this unit's.** On the pilot's own drone (`drone.json`) most props are lost to it and not to a pass (30 of 34 first losses before, 28 of 31 after). Of its 32 losses, 16 build up over 0.75–5 ms. The other 16 come at full force within one quarter of a step: the blade a pass has just stopped starts its resting contact already deep in the wall. Unit 1.9d's "a resting pair that begins in overlap begins with it as slack" is the rule for that.

## 6. For the next unit: the hub gives way to a wall

The wall's law (1.9c) crushes a stub back to the face at 12–15 kN and pays the friction of it, as if the hub stood still. It has 32 g on a 5 mm shaft. That force would throw it a millimetre in 70 µs.

`w27_hub_give.py` flies one stub past a face, its hub held and its hub free. A stub cut to 22.7 mm at 2,050 rad/s:

| Bite | Hub held: speed kept, push | Hub free: speed kept | Push along n | Crushed | The shaft |
|---|---|---|---|---|---|
| **The hard hits' bench drone** (18.1·10⁻⁶ kg·m²) | | | | | |
| 0.5 mm | 0, 2.74 N·s | 0.84 | 0.36 N·s | 0.05 mm | bends 0.12 rad |
| 1 mm | 0, 2.38 | 0.79 | 0.44 | 0.14 | bends 0.18 |
| 1.5 mm | 0, 2.19 | 0.75 | 0.49 | 0.23 | bends 0.21 |
| 2 mm | 0, 2.07 | 0.72 | 0.53 | 0.31 | bends 0.24 |
| 3 mm | 0, 1.90 | 0.66 | 0.59 | 0.46 | bends 0.28 |
| 4 mm | 0, 1.81 | 0.62 | 0.63 | 0.62 | **breaks** |
| 5 mm | 0, 1.74 | 0.59 | 0.66 | 0.78 | **breaks** |
| **The pilot's drone** (6.0·10⁻⁶ kg·m²) | | | | | |
| 0.5 mm | 0, 0.78 | 0.58 | 0.32 | 0.04 | bends 0.10 |
| 1 mm | 0, 0.70 | 0.47 | 0.36 | 0.10 | bends 0.13 |
| 1.5 mm | 0, 0.66 | 0.40 | 0.39 | 0.16 | bends 0.14 |
| 2 mm | 0, 0.62 | 0.28 | 0.48 | 0.21 | bends 0.15 |
| 3 mm | 0, 0.58 | 0 | 0.63 | 0.32 | bends 0.16 |
| 4 mm | 0, 0.55 | 0 | 0.58 | 0.40 | bends 0.16 |
| 5 mm | 0, 0.54 | 0 | 0.55 | 0.49 | bends 0.16 |

- **Where the shaft still breaks:** on the bench drone from a bite of 3.5–4 mm at 2,050 rad/s and 5.5–7.5 mm at 1,500, nowhere at 1,000, for tips from 17 to 28.4 mm. On the pilot's drone nowhere to the root.
- **What the law needs:** the hub's moving mass 31.6 g; the shaft's side stiffness 2.57·10⁶ N/m to its yield (920 N at 0.36 mm), then 0.225·10⁶, broken at 1,953 N and 5.4 mm. `MotorShaft` builds the first two from `drone.json` (as I_b and k_θ).
- **What sets the push:** the wall brings the hub to the tip's own speed into the face, u_n = ω·r·sin α (`PassRecord.SpeedIn`), so the push is near m·u_n. That is 0.9–1.4 times the bench drone's flown push over the bites, high for the deep ones. The crush force sets only how fast.
- **What the law should hand back to the pass, one set for all three:**
  - the push along n (and μ times it along the face), for the drone and for the hub's load;
  - the rotor's loss, which is that push's and its friction's own moment about the axis, not the friction of a full crush;
  - the stub's crush, a tenth to a third of what the held hub gives.
- **`MotorShaft` needs no change for it.** Given the free hub's push in 50 µs its law returns the flown moment within 1 % on the bench drone (21.9–34.0 for 21.9–33.7 N·m). On the pilot's drone it is within 1 % to 1.5 mm and up to 1.4 times over past 2 mm, where the rotor stops slowly.
- **Why it is not built here:** the drone, the rotor and the shaft must take the same push. Bounding the shaft's alone would leave the other two at 2.3 N·s.
- **Softest numbers (*assumed*):** the stub's end against the face, 2·10⁸ N/m. From 5·10⁷ to 10⁹ the push runs 0.50 to 0.32 N·s and the speed kept 0.24 to 0.50 (1.5 mm, the pilot's drone). Left out: the drone's own motion, the next blade meeting a hub not yet back, and the bell reaching the stator (0.3 mm of gap, about 0.04 rad), which would hold the deeper bends.

## 7. Before and after (*measured*, model 136 with the switch off and on)

| | Before | After |
|---|---|---|
| **100 hard hits, the bench drone:** props lost | 114 in 85 flights | 129 in 90 |
| Of those, to a pass; the least and the median pass | 106; 0.04 and 0.10 N·s | 125; 1.16 and 2.26 |
| First losses to a pass that did not stop the rotor, to one that did | 56, 29 | 3, 87 |
| Shafts first bent by a pass, corners of 400 | 165 | 77 |
| Bearings dented, of 800; the median deepest dent | 683; 11.4 µm | 700; 7.9 µm |
| Crashes, jams | 38, 12,064 | 38, 7,338 |
| **100 hard hits, the pilot's drone:** props lost | 40 in 34 flights | 36 in 31 |
| Of those, to a pass that did not stop the rotor | 3 | 0 |
| **`fb --strike-rates`, the pilot's drone:** props lost of 60 flights | 18 | 11 |
| The wall at 3, 6 and 10 m/s (5 flights each) | 0, 4, 9 | 0, 1, 9 |
| The steel pole at 3, 6 and 10 m/s | 0, 2, 3 | 0, 0, 1 |

The jams here count every stop a pass logs on any corner. The bench drone is `drone_skids.json`'s, whose rotor cut to its stubs has three times the pilot's drone's inertia, so its stops hit three times as hard.

## 8. As built

- `MotorShaft.Strike` takes the pass's time and peak force as it did, so nothing changed on the caller's side. `Response` is section 2, `Blow` section 3, the periods are built once from `drone.json`'s internals and the blade's sheet.
- **The known-wrong:** `ContactSpec.ShaftBlow` false flies model 136's held load bit for bit. In the header's entry 59. No record changes, no format step.
- **Goldens:** none moves. None holds a strike that loads a shaft past a rating.
- **An older fault met on the way.** A tree snag's crash left its last rotor winding down on a resting blade to 8·10⁻²²⁸ rad/s, where `RotorFlapping.Solve` squared the air over the tip's speed past what a double holds, and the flight aborted. It now takes a rotor under 10⁻¹⁵⁰ rad/s as stopped. No other flight moves.
- `ShaftScenarios.HubHit`, which gives the bent-shaft tests their exact moments, now holds its load for a step as a contact does; its numbers are unmoved. `HubBlow` is the blow.
