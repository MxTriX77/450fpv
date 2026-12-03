# Lens drops: the rain on the FPV camera's lens

New for w21-rain-on-camera 1.1 (D-126, FEED-13). The numbers behind `LensWater` (`Runtime/Wind/LensWater.cs`): what reaches the lens, what an impact leaves, what holds a drop, what moves it, and how it merges, trails and sheds. Every number is labelled **published** (a source's value), **measured** (a source's measurement), **derived** (computed here from labelled inputs), **assumed** (a named, tunable parameter in `LensSpec`) or **numerical** (a discretisation). The hand numbers are `tools/flightbench/handcalc/lens_water.py`; its output is quoted below as "hand".

§9–§12 are w23-storm-and-rain 1.1's (D-144): what the published physics says about a drop the air should drive off, what an impact leaves, and how the drops that stay fade. Where they supersede a line of §3, §5 or §7, that line says so. §13 is w23 1.5's (D-147): a water-repellent coating on the glass, its angles by its wear, and how often a lens carries one.

## 1. The lens and the airframe around it

| Number | Value | Label | Source / reasoning |
|---|---|---|---|
| Lens apex, body m | (0, 0.015, 0.115), facing +z at 0° uptilt | assumed (drone.json) | drone.json `camera.lens_m`: a 19 mm micro camera between the plates, its lens 15 mm proud of their front edge |
| Lens type | M12 × 0.5, 2.1 mm, 165° | published | the class's micro cameras' 2.1 mm lens (RunCam RC21 listing, getfpv.com; Caddx Ratel 2 listings: 2.1 mm, 165°) |
| Front glass clear radius | 4.5 mm | assumed | an M12 wide-angle front element 8–10 mm across; no drawing found |
| Barrel front face radius | 7 mm | assumed | the M12 thread (12 mm) plus its front ring |
| Front glass radius of curvature | 8 mm | assumed | a convex meniscus front element: its rim tilts asin(4.5/8) = 34° (derived) |
| Airframe shelter | drone.json's parts as built, the props' swept disks | published / derived | the boxes and solid cylinders of `parts` (a prop part is a mass shape; its disk is `props.diameter_m`) |

The lens sits ahead of every plate, the payload and the electronics, so for drops arriving from ahead nothing shades it. What can shade it: the payload's front end (above and behind the lens) for drops arriving steeply from above and behind onto the dome's upper rim, the front prop disks for drops arriving low from ahead and the side, and the coil and canister's front ends (below) for drops from below.

**A prop disk's shelter (derived).** A drop crossing a disk at speed w along the rotor's axis spends (c·sin β + t)/w within a blade's axial depth; it is hit if a blade's planform passes over it then: P = min(1, N_b/(2π)·(c/r + Ω·(c·sin β + t)/w)), at r = 0.75 R from drone.json's blade table (c, t, β there). Hand, at the hover's 8 755 rpm: 33 % of the drops crossing at 5 m/s, 19 % at 10, 12 % at 20.

## 2. The rain's drops

| Number | Value | Label | Source |
|---|---|---|---|
| Spectrum | N(D) = N₀·e^(−ΛD), Λ = 4.1·R^(−0.21) mm⁻¹ | published | Marshall and Palmer 1948 ([J. Meteor. 5, 165](https://www.radartutorial.eu/15.weather/pubs/marshall-palmer-1948.pdf)); N₀ = 8000 m⁻³ mm⁻¹ there |
| N₀ used | set so the drops carry the flight's rate exactly: 6 800 (5 mm/h) to 7 400 (50 mm/h) | derived | hand; within 15 % of the published 8 000, which was fitted with Gunn and Kinzer's speeds rather than Atlas's |
| Fall speed | V = 9.65 − 10.3·e^(−0.6 D) m/s | published | Atlas, Srivastava and Sekhon 1973 (`RainPreset`) |
| Diameter range | 0.1–6 mm in 12 bins | assumed / numerical | MP misrepresents drops under ~0.5 mm (published caveat); drops over ~6 mm break up |
| Drops move with the air | across at the air's velocity, down at V through it | assumed | `RainPreset`'s: a 1–2 mm drop's relaxation time V/g ≈ 0.5 s |
| Collection efficiency | 1 | derived | a drop's Stokes number on the 7 mm barrel, ρ_w·D²·u/(18·μ_air·a), is 25 or more for D ≥ 0.1 mm at u ≥ 2 m/s: raindrops do not follow the air around the lens |

**The water arriving** on a patch of the lens of outward normal n and area A, from drops of diameter D in a bin of number density n_D, is n_D·max(0, −u_D·n)·A drops a second, with u_D the drops' velocity relative to the camera: the air relative to the camera (`AirVelocityAtCamera`) plus the fall V(D) downward, in the camera's axes. Hand, for 5 mm/h on the dome, no shelter:

| Case | drops/s | water mm³/s |
|---|---|---|
| Hover, calm, level | 0.023 | 0.012 (only the dome's upper rim faces the fall) |
| Hover, 5 m/s into the lens | 0.55 | 0.093 |
| Hover, 5 m/s from behind | 0 | 0 (the rim's 28° tilt is under the large drops' 29° from the vertical) |
| Forward 20 m/s, pitched 25° | 1.93 | 0.30 |

On a flat lens the forward flight's rate over a headwind hover's is the ratio of the normal components exactly (hand: 20 over 5, 4.000).

## 3. An impact

| Number | Value | Label | Source |
|---|---|---|---|
| Splashed share (water) | superseded by §10 (w21 used We/(We + 10⁶), We on the normal speed) | published | Brown, Jepsen and Yoon 2008, ILASS Americas ([Sandia SAND2008-2023C](https://www.osti.gov/servlets/purl/1146266)): "only minor amounts" separate below We 10⁴; a fit in We alone, to large drops and slugs |
| Spread | D_max/D = Re^(1/5)·√P/(A + √P), P = We·Re^(−2/5), A = 1.24 ± 0.01 | published | Laan et al. 2014, Phys. Rev. Applied 2, 044018 ([pdf](https://yakari.polytechnique.fr/people/josserand/papier/Radius.pdf)); valid for 10 < We < 1700 and 70 < Re < 17 000 (glass at 20° among its surfaces), extrapolated above that here; an inclined impact takes the speed's normal part |
| Resting angle of a deposit | between the receding and the advancing angle | derived | a lamella spread flatter than θ_R recedes until the angle reaches θ_R (§10); a gentle impact's stops steeper, within the hysteresis |

Hand: a 1 mm drop at 5 m/s spreads to 2 mm. What the lamella leaves, and what becomes of the drops it runs over, is §10.

## 4. What holds a drop

| Number | Value | Label | Source |
|---|---|---|---|
| Retention | F = k·γ·w·(cos θ_R − cos θ_A), w the width across the push | published | Furmidge 1962; the form every source uses |
| k | 1.0 (a coated glass against body forces: its tilt tests' share, §13) | published (measured) | 0.98 ± 0.08 for sessile water drops ([arXiv 1902.06721](https://ar5iv.labs.arxiv.org/html/1902.06721)); the models give 24/π³ = 0.77 (ElSherbini and Jacobi 2006) and 2/π (Extrand and Gent) |
| θ_A, θ_R on the lens | 50°, 20° | assumed | clean glass wets at under 5–15° (published: glass-treatment patents' controls); glass and silica in open air pick up hydrocarbons and rise to 25–40° within days to weeks (published: patents and silica papers, search record); conventional MgF₂ antireflection coatings are hydrophilic (published, sol–gel AR film literature). A field camera's lens is taken as weathered glass, static near 35° with 30° of hysteresis |
| Water | γ 0.0735 N/m, μ 1.138 mPa·s, ρ 1000 kg/m³ | published | 15 °C, the sim's ISA air (recalled standard tables) |
| Normal pull-off | 2π·r·γ | assumed | the most the contact line's tension can hold against a pull straight off the glass |

A drop at rest is a spherical cap at θ_R. Hand: 0.1 mm³ is a 0.71 mm patch radius held by 31 µN against its 1 µN weight; 1 mm³, 1.53 mm, 67 µN against 10; gravity alone slides a drop over 18 mm³ (4 mm radius) down a vertical lens, a drop nearly the whole glass.

## 5. What moves a drop

**The force in the lens's frame (derived).** A drop at offset ρ from the lens's centre, moving at v over the glass, feels per kg: f = g − a_L − ω̇×ρ − ω×(ω×ρ) − 2ω×v, with g gravity in the camera's axes (the drone's tilt), a_L the lens's own acceleration (the body's, plus ω̇×r and ω×(ω×r) at the lens's arm r), ω the camera's rate. Its part along the glass pushes; its part off the glass pulls (shed past the pull-off).

**The air at the lens.** The barrel's end is a bluff disc of radius a facing the camera's +z.

| Number | Value | Label | Source |
|---|---|---|---|
| Surface speed, stream onto the face | (2/π)·u_n·s/√(a² − s²), outward from the centre | published | potential flow onto a disc broadside (Lamb, Hydrodynamics; recalled) |
| Edge-on part | u_t, as it is | assumed | a thin disc leaves the edge-on stream undisturbed in potential flow; the barrel's rim separation is left out |
| Lee side | the onto-face part 0 | assumed | a face in its own wake sees little of the stream; the edge-on part kept |
| Boundary layer | linear to δ = min(√(ν/k)/1.312, √(ν·a/u_t)/0.332), k = (2/π)·u_n/a | published / derived | Homann's axisymmetric stagnation flow f″(0) = 1.312; Blasius's 0.332 from the windward rim |
| Drag | ½·ρ_air·C_D·A_f·⟨u²⟩ over the drop's height, A_f the cap's side silhouette | derived | ⟨u²⟩ = U²(h/δ)²/3 under δ, U²(1 − 2δ/3h) over it |
| C_D | 1.0 | assumed | see the check below; sessile drops drag more than like-shaped solids (Milne and Amirfazli, published in kind) |

**The check on C_D (derived; revised in §9).** With A_f ≈ ⅔·w·h, the balance ½ρC_D A_f U² = kγw·Δcos gives a depinning Weber number We_h = ρU²h/γ = 3kΔcos/C_D for a drop in a uniform stream and 9kΔcos/C_D inside a linear boundary layer. The published thresholds are 7.5 ± 0.5 in a flat plate's boundary layer and 2–4 in impinging jets (anodised aluminium, [Phys. Rev. Fluids 9, 034004](https://journals.aps.org/prfluids/abstract/10.1103/PhysRevFluids.9.034004)). w21 read C_D = 1 as giving both, by taking the plate's drops as deep in a linear layer on a surface of Δcos ≈ 0.83 (assumed). §9's second source measured the hysteresis and found the plate's drops taller than the layer, so C_D = 1 gives the jets' threshold and under a third of the plate's.

Hand, forward flight at 20 m/s pitched 25° (u_t 8.5 m/s down the glass, u_n 18 m/s onto it, δ ≈ 0.07 mm at the centre): the air pushes a 1 mm³ drop at the centre with 20 µN and gravity with 9, against 67: it stays. A 10 mm³ drop takes 103 + 89 against 144: it slides down and off. The edge-on air alone moves 0.1 mm³ at 21 m/s, 1 mm³ at 14, 10 mm³ at 9.6. So small drops stay in fast flight and the large ones, mostly merged, travel with the air, as FEED-13 asks.

## 6. Sliding, elongation and trails

| Number | Value | Label | Source |
|---|---|---|---|
| Sliding speed | Ca = s·(F − F_ret)/(γ·V^(1/3)), Ca = μU/γ | published | Le Grand, Daerr and Limat 2005, J. Fluid Mech. 541, 293 ([pdf](https://labo.msc.u-paris.fr/~daerr/reprints/Le-Grand-et-al_Shape-of-drops_JFM2005.pdf)), eq. 4.1 |
| s | 0.006 | derived | their fitted slopes 0.0067–0.0113 (three silicone oils on a fluoropolymer, θ 43–58°, ln(b/a) ≈ 13), scaled by the contact line's dissipation θ/ln(b/a) to water at θ̄ 35° and ln(b/a) 15 |
| ln(b/a) | 15 | derived | 1 mm over a water molecule's 0.3 nm |
| Trail onset | Ca* = θ_R³/(9·ln(b/a)) = 3.2·10⁻⁴, 2.0 cm/s | published / derived | Cox–Voinov θ³ = θ_s³ − 9 ln(b/a)·Ca at the rear (Le Grand et al. eq. 5.2, A = 1/[9 ln(b/a)]); their corner forms at θ_r = 0.46–0.56·θ_s,r, pearls follow |
| Trail film | 0.94·h·Ca^(2/3) | published / assumed | Landau–Levich–Derjaguin's film with the drop's height h as the meniscus's scale (assumed) |
| Elongation | L/W = 1 + Ca/Ca* while sliding, at most 3; 1 pinned | assumed | Le Grand et al.: sliding drops grow longer and thinner at constant height, to about 2 at the corner (their figure 8) |
| Merging | patches that touch coalesce at once | derived | coalescence takes milliseconds, under a field |
| Shedding | the drop's centre passes the clear radius, or its pull exceeds the pull-off | assumed | past the glass it is on the barrel, out of the picture |

Hand: a 3 mm³ drop with 20 µN of excess force slides at 7 cm/s (Ca 1.1·10⁻³) and lays a 4 µm film, losing 2.6 % of itself across the clear radius; with 60 µN, 22 cm/s and 5.5 %. A drop the glass's width crosses it in 20–60 ms in fast flight.

## 7. Left out, with reasons

- **Evaporation:** left out in w21 (a 10 µm trail film was put at about 100 s at 95 % humidity, and a drop far longer). Modelled since w23: §11.
- **The rotors' own air at the lens:** `AirVelocityAtCamera` is the field's air relative to the camera; the props' induced flow at the nose (between the front slipstreams) is not in it. Drops passing through the disks are taken by the shelter (§1), not deflected.
- **The camera's vibration:** a shaking mount lowers a drop's effective hysteresis; the model uses the field's mean force, not `CameraVibration`'s bands. §12 has the published thresholds: too high for the lens's drops.
- **Oblique impacts:** the spread is taken round about the impact point; an oblique lamella runs further downstream.
- **Water on the barrel's rim, drops sliding back onto the glass, a drop crossing an old trail:** none tracked.
- **Rain hitting the props and flung off them:** flung in the disk's plane, above the lens.

## 8. The drops drawn (task 1.2)

What the feed draws from `LensWater`'s drops and trails (`Scripts/Feed/Core/LensMap.cs`, the lens passes in `Shaders/Feed.shader`). Hand numbers here are `tools/feedbench/handcalc/lens_drops_drawn.py`.

**How a drop on the front glass images.** The lens is focused far away, so its front glass is deep out of focus. A picture point is the bundle of parallel rays that fills the entrance pupil, and that bundle crosses the glass over a footprint the pupil's size (published optics: the stop's image in object space; adherent drops on a lens are out-of-focus blurs that contract the scene like a fish-eye lens, You, Tan, Kawakami, Mukaigawa and Ikeuchi, "Adherent Raindrop Modeling, Detection and Removal in Video", TPAMI 2016). Where the footprint is dry, the point is the scene as before. Under water, each ray leaves the glass into the water and the water's surface into the air by Snell's law. The glass keeps the dry ray's tangential part, so its own index drops out. The ray takes that direction's scene times the water surface's Fresnel transmission, and a ray past the critical angle is reflected back into the lens and brings no scene. So a drop shows the scene shifted, magnified and blurred, with an edge as soft as the footprint is wide. The cap is a positive lens of focal length R/(n−1) ahead of the pupil (R its surface's radius): it turns each ray back by its offset over that focal length, and a ray's offset on the glass is about its angle times the pupil's depth, so a degree of the picture shows 1 − depth/f of a degree of the scene. While the focal length is over the pupil's depth, as for the caps below, the scene is upright and magnified; under it, inverted; and only under half of it (steep small beads) inverted and minified, the fish-eye contraction.

| Number | Value | Label | Source / reasoning |
|---|---|---|---|
| Water's index | 1.333 | published | 589 nm, 20 °C |
| Focal length, f-number | 2.1 mm, f/2.0 | published | the class's M12 lens (RunCam RC21's listing, getfpv.com; Edmund Optics' 2.1 mm f/2 micro video lens) |
| Entrance pupil | 1.05 mm across | derived | f/N |
| Its depth behind the dome's apex | 3.81 mm | derived / assumed | every chief ray points at the pupil's centre (pupil aberration left out, assumed); the front element is just large enough to pass the picture's corner bundle unvignetted (assumed: no drawing found), so that bundle meets the dome at most at the clear radius. Hand: it reaches 4.500 mm |
| The picture on the glass | centre 0 mm; the edge's middle (52.9°) 3.79 mm; the top's middle (31.7°) 2.17 mm; the corner (58.6°) 4.25 mm | derived | the feed's picture (k1 0.33, f 1.005 half-widths, 16:9) through that pupil onto the 8 mm dome; the chief rays meet the glass at most 26.5° from its normal |
| Scale at the centre | 15.0° of the picture per mm of glass | derived | hand |
| A contact line's softness | ±7.9° at the centre | derived | the pupil's radius times the scale |
| A cap as a lens | surface radius 2.92 r, focal length 8.8 r: 6.1 mm at r 0.7 mm, 13.2 at 1.5, 17.6 at 2.0 | derived | a spherical cap at the receding angle (§4) |
| Its blur across the pupil | ±4.9° at r 0.7 mm, ±2.3° at 1.5, ±1.7° at 2.0 | derived | the pupil's radius over the cap's focal length |
| Its magnification | the scene shown 2.6 times larger inside a 0.7 mm drop at the centre, 1.4 times at 1.5 mm, 1.3 at 2.0 (0.38, 0.71 and 0.78 of a degree of the scene per degree of the picture) | derived | the cap, a positive lens ahead of the pupil, turns the rays back by their offset over its focal length, against the glass's 15°/mm; upright while the focal length is over the pupil's depth, inverted under it, minified as well only under half of it |
| Its size in the picture | about ±11° at r 0.7 mm, ±23° at 1.5, ±30° at 2.0, at the centre | derived | the scale |
| The rim's deviation | 7.1° | derived | Snell at the receding angle, along the glass's normal |
| Critical angle, water to air | 48.6° | derived | asin(1/1.333) |
| The steepest ray in the water | 39.6° at the corner's rim | derived | 26.5° at the glass is 19.6° in the water, plus the cap's 20° |
| Fresnel transmission | 0.980 at normal, 0.948 at 39.6° | derived | unpolarised, water to air |

**The dark rim.** A dark band at an adherent drop's boundary comes from total internal reflection there (published: S. You's doctoral thesis on adherent raindrops). For these caps, at the receding angle 20°, no ray of the picture reaches the critical angle (39.6° against 48.6°), so the computed drops have no reflected band. Their rims darken only by the Fresnel loss, up to 5 %, and by what their 7° deviation brings in. A drop steeper than 49° at its edge, on a more hydrophobic lens than §4 assumes, would reflect: the band follows from `LensSpec`'s angles, never from the drawing.

**Trails.** A film this thin on partially wetting glass does not stay a film. Films under the critical thickness, about a capillary length times sin(θ/2) (0.5–1 mm here), dewet (published: de Gennes, Brochard-Wyart and Quéré, *Capillarity and Wetting Phenomena*). Each trail stretch's water is drawn as the pearls it gathers into, and they image as small drops do, so a trail is a row of soft, smeared spots.

| Number | Value | Label | Source / reasoning |
|---|---|---|---|
| The rivulet the water makes | its section 0.0591 w², at the receding angle | derived | a circular segment of chord w at 20° |
| Pearl spacing | 4.51 rivulet widths | published / assumed | Plateau–Rayleigh's fastest wavelength for a jet, its diameter taken as the rivulet's width |
| A pearl | a cap at the receding angle holding its spacing's water, evenly along the stretch | derived | hand: a 4 µm film 2 mm wide makes a 0.37 mm rivulet, pearls of 0.36 mm radius 1.7 mm apart, 12 % of the track |

**The passes** (numerical): 16 rays over the pupil (a Vogel spiral); each ray's share of the pupil, a disc of 0.131 mm, feathers the contact line and sets the mip it reads, the spread its share of the cap turns the light over. The map is 192 texels a side over the clear square (47 µm), its signed distance to the nearest contact line, the water's slope and curvature. The lens scene is the render at half size in linear light, with its mips. The layer is 480 × 270 over the picture. The field pass mixes the layer into each sensor read, in linear light, so the drops take the channel's softness, noise and colour with the picture. The layer's scene turns with the camera's read at its row's middle tap (the drops ride the camera; the exposure's blur inside a drop is far under its defocus).

**Left out, with reasons:**
- **The ray's shift inside the water:** at most 0.6 mm × tan 7° = 0.07 mm, under a ray's 0.13 mm share of the pupil.
- **The water–glass interface's reflection:** 0.4 %.
- **The dry glass's coating:** taken as lossless. A single MgF₂ layer reflects about 1.3 % on crown glass, so the wet glass is drawn up to 1 % too dark.
- **Light the drop scatters in from outside the bundle (glare):** not modelled.
- **The film's dewetting time:** about 0.1 s for a 2 mm track (a rim speed of about 1 cm/s at θ 20°). The pearls are drawn as the film is laid.
- **Trails' lifetimes:** a trail goes when its drop is shed or merges into a larger one (1.1's books). It is drawn as the physics publishes it.

## 9. The air on a pinned drop: the published thresholds (w23)

| Number | Value | Label | Source |
|---|---|---|---|
| Critical Weber number on the drop's height, plate | We_crit = ρ_a·U²·h/γ = 7.9, U the free stream, the drops taller than the boundary layer | measured | White and Schmucker 2021, Phys. Rev. Fluids 6, 023601 ([arXiv 2009.04059](https://arxiv.org/abs/2009.04059)), read in the source: roughened aluminium, θ_A 63.5°, θ_R 8.2° (Δcos 0.543), 15–425 µL |
| The same, another plate; impinging jets at 30–90° | 7.5 ± 0.5; 2–4 | measured | Zhang, Newton, Yarusevych and Peterson 2024, Phys. Rev. Fluids 9, 034004 (abstract): anodised aluminium, 75–120 µL; a drop model's drag coefficient about 0.36 |
| Against wind the pinning is | 1.75 times gravity's Δcos·γ·w | measured | White and Schmucker's fitted coefficients (2.338 against 1.323); on the drop's shape before the wind |
| Size law | U_crit ∝ V^(−1/6) for a drop taller than the layer, V^(−1/3) inside it | published | Hooshanginejad and Lee 2022, Phys. Rev. Fluids 7, 033601 (abstract); Roisman et al. 2015, Phys. Rev. E 92, 023007 (as quoted by White and Schmucker) |
| A drop centred under a face-on stream | does not depin; it hangs, or splits above a threshold (a 200 µL drop at 13 m/s) | measured | Chen et al. 2022, J. Fluid Mech. 943, A32 (read in the source) |
| The stagnation flow's gradient on a disc | about 0.89 of potential flow's 2U/(πa) | derived | Sparrow and Geiger 1985, J. Heat Transfer 107, 321 (abstract): the theory's heat transfer 6 % over the measured, which goes as the gradient's root |

**What they say about this lens (derived; hand).** Scaled by the hysteresis to this glass's Δcos 0.297, the plate's threshold is a Weber number of about 4.3: an edge-on stream of 26–35 m/s for a 1 mm³ drop and 20–27 m/s for 5 mm³ (17 m/s with gravity along it), and far more for smaller drops. So at a drone's speeds the air drives off only drops of several mm³, and a drop near the axis of a face-on stream never goes. The model's law, 3k·Δcos/(C_D·Φ) with C_D = 1, gives 1.6–2.3 for White and Schmucker's surface against their 7.9, and lies in Zhang et al.'s 2–4 for impinging jets, the lens's kind of flow.

**C_D stays 1 (assumed).** The measured drops stood at 60° and more, where form drag is all. A 20° cap lies flat: Blasius friction over its patch is 0.6–1 of a form drag at C_D 0.36 (hand: 17 against 18 µN for 1 mm³ at 12 m/s, 39 against 51 for 5 mm³), an effective C_D of 0.6–0.7 on the silhouette. So C_D = 1 is at the mobile end of what the sources support: the model does not hold a drop the published thresholds would drive off, and lowering C_D would hold more.

## 10. An impact, by its numbers (w23)

| Number | Value | Label | Source |
|---|---|---|---|
| Splash on smooth dry glass | β = [(K_l·μ_g·V_t + K_u·ρ_g·V_t²·H_t)/(2γ)]^(1/2) ≥ 0.14; the ejection time from (√3/2)/(Re·√t_e) + 1/We = 1.21·t_e^(3/2) (Re, We on the drop's radius); V_t = (√3/2)·V/√t_e; H_t = (√12/π)·R·t_e^(3/2); K_l = −(6/tan² α)·[ln(19.2λ/H_t) − ln(1 + 19.2λ/H_t)], α 60°; K_u 0.3 | published | Riboux and Gordillo 2014, Phys. Rev. Lett. 113, 024507 ([arXiv 1401.6943](https://arxiv.org/abs/1401.6943)), read in the preprint and in de Goede et al. ([arXiv 1701.02504](https://arxiv.org/abs/1701.02504)); 8 liquids on glass at 1 atm |
| Air's mean free path λ | 68 nm | published | 1 atm, 20 °C |
| Ejected share of the drop's volume | 3.5β² − 0.7β + 0.02 for β over 0.19 | published (measured) | Burzynski, Roisman and Bansmer 2020, J. Fluid Mech. 892, A2 ([doi](https://doi.org/10.1017/jfm.2020.168)), eq. 4.5, read in the source: smooth dry glass, water of 3–4 mm at 8–26 m/s |
| Under β 0.19 | none | assumed | between Riboux and Gordillo's 0.14 and Burzynski's 0.19 the splash is seen but its volume is not fitted (1.3 % at 0.19) |
| The secondary droplets | about 1.5·D·Re^(−1/2) across (10–30 µm), rarely over 2 % of D; ejected at 28° (prompt) to 47° (corona), at the impact's speed or more | published | Burzynski et al. 2020; so they leave the glass |
| Rebound | only above a receding angle of 100° | published | Antonini et al. 2013, Langmuir 29, 16045 ([doi](https://doi.org/10.1021/la4012372)), abstract: surfaces of θ_R 89–161° |
| Time to the largest spread | (0.42·Re^(1/10)·We^(1/4) − 0.25)·D/V | published | Lagubeau et al. 2012, J. Fluid Mech. 713, 50 (read in the source) |
| The lamella's residual film | 0.79·D·Re^(−2/5) | published | Roisman 2009, Phys. Fluids 21, 052104 (as quoted in [arXiv 2210.04501](https://arxiv.org/abs/2210.04501)) |
| The lamella's thickness used | the deposit over π·R_m² | derived | volume kept; hand: within 20 % of Roisman's film above 8 m/s |
| Fingers at the rim | N = 1.14·We^(1/2) | published | Mehdizadeh, Chandra and Mostaghimi 2004, J. Fluid Mech. 510, 353 (as quoted by Brown et al. 2008); not used: the water they leave is not published |
| The contact line's receding speed | Ca = (θ_R³ − θ³)/(9·ln(b/a)), at most Ca* = θ_R³/(9·ln(b/a)): 2.03 cm/s | published | Cox–Voinov (§6); a dewetting film's rim runs at the same law, constant and independent of its thickness (Redon, Brochard-Wyart and Rondelez 1991, Phys. Rev. Lett. 66, 715; Snoeijer and Eggers 2010, Phys. Rev. E 82, 056314, eq. 46) |
| A thin film on this glass | cannot stay: the rain's supply is some 300 times under the least wetting rate, and a film under 0.95 mm dewets | derived / published | the critical thickness 2κ⁻¹·sin(θ/2) (de Gennes, Brochard-Wyart and Quéré); Hartley and Murgatroyd's balance at a dry patch |

**Compared and not used (published).** Mundo, Sommerfeld and Tropea's K = Oh·Re^1.25 = 57.7 (rough and wetted walls) puts the threshold 3.5 times lower than Riboux and Gordillo's on glass; Cossali, Coghe and Marengo's We·Oh^(−0.4) = 2100 + 5880·δ^1.44 is a wetted wall's. The spray-wall models (O'Rourke and Amsden; Bai and Gosman) eject 20–80 % of the drop: fits to sprays on wetted walls with the film entrained, two orders over a single drop on glass.

Hand (15 °C water; β 0.659 for 1 mm at 75 m/s against Burzynski et al.'s stated 0.64):

| Drop | splashes from | ejected at 10 / 15 / 20 / 30 m/s |
|---|---|---|
| 0.3 mm | 15.0 m/s | 0 / 0 / 0 / 3.1 % |
| 1.0 mm | 7.9 m/s | 0 / 2.1 / 5.6 / 15.7 % |
| 2.5 mm | 5.0 m/s | 2.5 / 8.4 / 16.6 / 39.3 % |

**The lamella over a 4.5 mm glass (derived).** A lamella wider than the glass leaves it only its share: the two discs' shared area over π·R_m², the water taken as a uniform disc. The shared part's centroid lies the lamella's segment's share of the way from the axis to the impact (the two circular segments share their chord, so their moments about it cancel). The rest lands on the barrel's face, past the joint (assumed, as §6's shedding).

| Drop, on the axis | spread radius (in) | the glass's share | kept |
|---|---|---|---|
| 0.3 mm at 15 m/s | 0.65 mm (0.10 ms) | 1 | 0.014 of 0.014 mm³ |
| 1.0 mm at 15 m/s | 2.90 mm (0.52 ms) | 1 | 0.51 of 0.52 |
| 1.5 mm at 15 m/s | 4.79 mm (0.90 ms) | 0.88 | 1.49 of 1.77 |
| 2.5 mm at 8 m/s | 7.43 mm (2.3 ms) | 0.37 | 3.00 of 8.18 |
| 2.5 mm at 15 m/s | 8.99 mm (1.8 ms) | 0.25 | 1.88 of 8.18 |
| 2.5 mm at 25 m/s | 10.3 mm (1.5 ms) | 0.19 | 1.14 of 8.18 |
| 4.0 mm at 15 m/s | 16.0 mm (3.4 ms) | 0.08 | 2.27 of 33.5 |

**The water the lamella meets (derived; assumed uniform).** No published law for a lamella running over sessile drops was found; on a wetted wall the film's liquid is swept outward into the crown (published in kind: Yarin and Weiss 1995, as described by Burzynski et al.). The model takes the momentum of an inelastic merge: water of volume V_met at rest, met by a lamella of volume V_dep, moves with it in the share V_dep/(V_dep + V_met), and the rest stays. Hand: a 2.5 mm drop carries 89 % of 1 mm³ and a 1 mm drop 34 %; a 0.3 mm drop 1.4 %, so a small drop into a large one only merges.

**How often (derived).** Drops a second onto the clear glass at 15 m/s onto it, hand: in 6.25 mm/h 1.8 of all sizes, 0.14 over 1 mm, 0.035 over 1.5 mm; in 30 mm/h 2.8, 0.46 and 0.17. So in the Severe class a lamella of 3 mm and more sweeps the glass every 2 s at that speed, and one wider than the glass every 6 s; in Rain every 7 s and 28 s.

**The sheet gathering (derived).** What stays is a sheet far flatter than its cap (2 mm³ over the whole glass is 31 µm thick, 1.6°). Its line recedes at up to 0.41 mm a field: hand, it gathers into its drop in 6–9 fields (0.12–0.18 s).

**The sheet runs as a film while it gathers (w24 1.4, D-148).** w23 gathered every sheet on its centroid, so a flood on a vertical lens left its drop on the axis, in the middle of the picture. A sheet tens of µm thick is a film, and a film under a body force and the air's shear runs.
- **The speed (published: lubrication theory, textbook).** The film's depth-mean speed is ρ·f·h²/(3μ) + τ·h/(2μ): Nusselt's film under f, the in-plane force per mass the drop's sliding already reads (gravity and the frame's acceleration), plus a Couette film under τ = μ_air·u_e/δ, the air along the glass over §9's sublayer.
- **The thickness (assumed; the slow end).** h is the patch's mean thickness V/(π·R²) at the field's start. A paraboloid of the same volume moves its water twice as fast (its ∫h³ over its ∫h is 2·h_mean²), so the sheet's run is the least the law allows.
- **The downstream line holds (derived).** Moving a line forward needs the advancing angle (50°) and a gathering sheet is under its receding angle (20°), so its water goes only where the patch already is: the centre moves the film's way by min(the film's run in the field, the radius the receding line gave up). While the film is slower than the line (thin sheets) both lines recede; once it is faster, the downstream line stands and the drop forms against it. The drop is pinned throughout: its Velocity stays 0, it does not slide and draws no trail.
- **Past the joint (assumed, as §6's shedding and the lamella above).** A patch that ends past the glass's edge after its run is cut by the lamella's two-circle law: the water over the barrel leaves the glass (shed to the barrel), the centre moves to the kept part's centroid and the radius to the kept area's. A patch past the edge by under 1 nm is taken as at it (numerical: rounding).
- **Evaporating drops (derived).** A drop drying below its receding angle gathers too, so on a tilted lens it creeps downstream by what its radius loses: a cap's mean thickness runs far faster than the line (1 mm³: 136 µm, 53 mm/s on vertical glass), so its lower line holds, as on a drying drop on a slope.

Hand (lens_water.py, film(); still saturated air, a vertical lens, the film along the glass's vertical meridian at 1 − y²/R_c² of g):

| A thickness (µm) | 10 | 20 | 30 | 50 | 100 |
|---|---|---|---|---|---|
| the film runs (mm/s), against the line's 20.3 | 0.29 | 1.15 | 2.6 | 7.2 | 28.7 |

| A sheet over the whole glass | its cap's radius | the low line ends | the drop's centre |
|---|---|---|---|
| 1.88 mm³ (2.5 mm at 15 m/s; 30 µm, the film at 2.5 → 3.7 → 5.5 → 8.8 → 15 → 27 → 51 mm/s a field) | 1.89 mm | −3.19 mm, holding from the sixth field | −1.30 mm |
| 3.00 mm³ (2.5 mm at 8 m/s) | 2.20 mm | −3.88 mm | −1.68 mm |
| 4.06 mm³ (about w24 flight 18's drop as it formed) | 2.44 mm | −4.27 mm | −1.83 mm |

| A 1 mm raindrop on the axis | its sheet | its drop | the drop's centre |
|---|---|---|---|
| at 3 m/s | 1.57 mm, 68 µm | 1.23 mm | −0.26 mm |
| at 5 m/s | 1.97 mm, 43 µm | 1.23 mm | −0.37 mm |
| at 10 m/s | 2.55 mm, 26 µm | 1.23 mm | −0.41 mm |
| at 15 m/s | 2.90 mm, 19 µm (0.51 mm³ kept) | 1.22 mm | −0.41 mm |

On a lens facing up the film's pull is radial, so a sheet on the axis gathers on its centroid as before. A 1 mm drop at 15 m/s 3.5 mm under the axis leaves 0.646 of its lamella, centred 2.64 mm under the axis with a patch of 2.33 mm: past the glass's edge from the start, so its first field sends 0.69 % to the barrel; its drop rests 2.86 mm under the axis, its low line 0.59 mm inside the edge. So a single flood rests some 1.3–1.8 mm under the axis with its low line 0.2–1.3 mm over the rim, not on the rim: the film starts too slow for the line, and the line has climbed by the time the film outruns it. In forward flight the camera's nose-down tilt sweeps the air down across the glass, and its shear adds its own run: hand, a shear of 0.5–1 Pa (the air along the glass at 13 m/s over its sublayer) takes a 3 mm³ flood's low line to −4.43 to −4.50 mm, and 4 mm³ to the rim (at 1 Pa, 14 m/s along the glass, the forming 3 mm³ drop's drag and weight pass its hold and it slides on, §9); the cap's flux (twice the mean thickness's) takes 3 mm³ to −4.32 mm. Replayed, w24's flight 18 (bare glass, 13–14 m/s) left its drop (most of the 3.3–3.7 mm³ on the glass) at y −2.15 mm with a patch of 2.36 mm, its low line on the rim, covering 26–29 % of the picture; a drop with a patch of 2.54 mm gathered in its hover rested above it, at (−1.40, −1.64) mm, covering 38–39 %.

**Merging (assumed).** A merged drop's patch keeps both patches' area; a merged footprint relaxes slowly, the line pinned where it was (published in kind: Andrieu, Beysens, Nikolayev and Pomeau 2002, J. Fluid Mech. 453, recalled, not re-read). It then recedes to its cap.

## 11. Evaporation (w23)

| Number | Value | Label | Source |
|---|---|---|---|
| Relative humidity in rain, near the ground | 0.90 | assumed | measured: 85–90 % during and after a front's rain of 3–10 mm/h (Graf et al. 2019, Atmos. Chem. Phys. 19, 747, [doi](https://doi.org/10.5194/acp-19-747-2019)); 80–90 % in short rain and about 93 % in long rain (Sun, Wan and Zhou 2022, Front. Environ. Sci. 10, 948318); a thunderstorm's outflow is drier, a downdraught "almost always unsaturated", 3 K colder (Kirsch, Ament and Hohenegger 2021, Mon. Wea. Rev.): 65–97 %. No climatology by rain rate was found |
| Air temperature | 15 °C | published | the sim's ISA air |
| Saturated vapour | e_s = 611.2·e^(17.67·T/(T + 243.5)) Pa, ρ_v = e_s/(461.5·T_K): 12.81 g/m³ at 15 °C | published | Bolton 1980, Mon. Wea. Rev. 108, 1046 |
| Vapour's diffusivity in air | 2.34·10⁻⁵ m²/s at 15 °C | published | 0.211·10⁻⁴·(T/273)^1.94 m²/s (Seinfeld and Pandis 2006, as quoted) |
| A still drop | −dm/dt = π·R·D_v·Δc·(0.27θ² + 1.30) | published | Hu and Larson 2002, J. Phys. Chem. B 106, 1334; within 1.6 % of Popov 2005's exact form at 20° (Phys. Rev. E 71, 036313) |
| A wet disc under a wall shear γ̇ | Q/(D_v·Δc·a) = 2.157·Pe^(1/3) + 3.55·Pe^(−1/6), Pe = γ̇·a²/D_v over 10 | published | Stone 1989, Phys. Fluids A 1, 1112, as quoted by Landel et al. 2016 ([arXiv 1511.09248](https://arxiv.org/abs/1511.09248)). Its leading term is Lévêque's 0.8075·Pe_L^(1/3) over the disc's chords, 0.8075·2^(2/3)·B(½, 4/3) = 2.157 (derived here) |
| Under Pe 10 | a straight bridge in Pe from the still drop to Stone's value at 10 | numerical | Stone's fit does not reach the still limit (its least is 5.7; the still disc is 4) |
| The wall shear under a drop | the air outside the sublayer over the sublayer's thickness, γ̇ = √(U_e² + k_s²·r²/2)/δ | derived | §5's sublayers; the second term is the stagnation flow's mean square over the patch |
| The modes | the patch stays while the angle is over θ_R, then recedes at θ_R | published | Picknett and Bexon 1977; here from §10's receding law |
| The drop's temperature | the glass's | published | Dunn et al. 2009, J. Fluid Mech. 623, 329 (a glass-ceramic within 6 % of aluminium); Schofield et al. 2021, Fluids 6, 141 (weak at small angles) |
| The glass over the air | 0 K | assumed | an analog FPV camera draws 0.7–1.4 W (the class's listings: 140–270 mA at 5 V); no measured lens temperature was found. Hand: 1 K takes 40 % off a drop's life |
| A wetted wall (a trail's film) | h_w the larger of 0.763·Sc^0.4·D_v·√(k/ν) and 0.332·Sc^(1/3)·D_v·√(u_t/(ν·a_b)) | published | Sibulkin 1952, J. Aeronaut. Sci. 19, 570 (as quoted); the laminar plate's local law at the barrel's radius |

Hand, a drop at the receding angle, 90 % and 15 °C (the drive 1.28 g/m³):

| Patch radius | still air | 5 m/s | 15 m/s | 25 m/s |
|---|---|---|---|---|
| 0.05 mm | 6 s | | | |
| 0.1 mm | 31 s | 28 s | 18 s | 14 s |
| 0.3 mm | 299 s | 177 s | 108 s | 82 s |
| 0.5 mm | 14 min | | | |
| 1.0 mm | 56 min | 19 min | 10 min | 7.5 min |

- The flight's columns are 2 mm off the axis at the cruise's pitch (8°, 20°, 30°).
- A drop that landed gently and rests at the advancing angle holds 2.8 times the water over the same patch and lasts about 2.1 times as long.
- At 85 % every time is two thirds of the table's, at 95 % twice, at 97 % 3.3 times.
- A 4 µm trail film lasts 38 s at 5 m/s, 23 s at 15 m/s and 18 s at 25 m/s.

## 12. Weighed and left out (w23)

| Mechanism | Numbers | Label | Source |
|---|---|---|---|
| Vibration depinning a drop | a steady 147 g for 0.01 mm³, 32 g for 0.1, 6.8 g for 1, 2.3 g for 5 (hand: the adhesion over the mass). Measured: sliding starts at 0.2·(2πf₀)²·V^(1/3), about 5 g for 2 µL at its 70 Hz mode, and only below 1.5·f₀; a drop's rocking mode goes as V^(−1/2), near 90 Hz at 1 mm³ and 280 Hz at 0.1 mm³ | published / derived | Sartori et al. 2015, New J. Phys. 17, 113017; Brunet, Eggers and Deegan 2007, Phys. Rev. Lett. 99, 144501; Costalonga and Brunet 2020, Phys. Rev. Fluids 5, 023601. A camera mount's 1–5 g at 150–300 Hz (assumed) is above a large drop's mode and far under a small drop's threshold |
| Creep under a sub-critical force | none: the sliding and dewetting laws start at the threshold | published | Le Grand et al. 2005; Cox–Voinov |
| Receding break-up's satellites | an outcome on wettable surfaces; no size or count law found | published in kind | Rioboo, Tropea and Marengo 2001, Atomization and Sprays 11, 155 (as described by Burzynski et al.) |
| A water-repellent lens | drops bead (θ over 90°) and run off: hand, a 1 mm³ bead at 100° goes at 8 m/s edge-on at C_D 1 and 13 m/s at 0.36, a 0.1 mm³ bead at 11 and 19 m/s, a 0.01 mm³ bead at 16 and 27 m/s | derived | the default glass is untreated (§4). No maker states a hydrophobic coating on these cameras' lenses; pilots apply sprays. The feed's `LensMap` draws only receding angles under 90°. Drawn per flight since w23 1.5: §13 |

## 13. A water-repellent coating, drawn per flight (w23 1.5)

D-147: the pilot does not know whether their lenses are treated; some drones are, some are not. So each flight draws its glass: bare (§4) or coated, at a drawn wear. Hand numbers: `lens_water.py` (`coating()`).

**What the coatings are (published).** The wipe-on glass repellents of the Rain-X kind are silicones: polydimethylsiloxane chains that bond to the glass's silica (Krumpfer and McCarthy 2011, Langmuir 27, 11514, by its abstract; Teisala et al. 2020). Factory water-repellent and anti-fingerprint coatings on cover glass are fluorinated silanes or perfluoropolyethers.

| Coating on glass | Advancing / receding (hysteresis) | Sliding angle | Label | Source |
|---|---|---|---|---|
| Silicone (PDMS) grafted 24 h, fresh | 109 ± 1° / 97 ± 1° (12°); static 106° | 12 ± 2° for 10 µL | measured | Teisala, Baumli, Weber, Vollmer and Butt 2020, Langmuir 36, 4416 ([doi](https://doi.org/10.1021/acs.langmuir.9b03223)), tables 2, 4 and 7, read in the source |
| The same, grafted 2 h; 15 min; 5 min | 106° / 80° (26°); 97° / 65° (32°); 73° / 41° (32°) | none given | measured | the same, table 2: a thin, briefly applied coat reads as a worn one |
| The same after 6 months in the dark; after 5 days of UV-A | 108° / 98°; 109° / 97° | 11 ± 1°; 12 ± 1° | measured | the same, table 4: storage and sunlight leave it as it was |
| The same under water for 1, 2 and 3 months | 98 ± 2° / 59 ± 2° (39°); 86 ± 3° / 31 ± 3° (55°); 79 ± 1° / 29 ± 4° (50°) | 19 ± 8°; none given; none given | measured | the same, table 7: "prolonged direct contact even with water slowly degrades" the film, over "several months" |
| The same, rubbed | withstands a tissue, a rubber glove and a razor blade; hysteresis 7 ± 1° after a tissue's polish | | measured | the same |
| Rain-X on glass slides | 92°, 108°, 106° (three readings of a dynamic angle) | | measured | Ashland's US patent 6,461,537 (1998), example 10 |
| Rain-X, static, washed | 92° falling to 68° after 5 cycles and 45° after 10 | | published | the same patent's account of earlier art; the cycle is not defined in the text read |
| A fluorinated coating on borosilicate glass, static | 115 ± 1°; unchanged to 1000 h of xenon arc (ASTM D7869), falling from 1500 h, under 90° at 2000 h, under 50° at 2500 h. Uncoated glass 40 ± 10° | | measured | Lu, Zhao and Hellerman 2024, Sci. Rep. 14, 8066 ([doi](https://doi.org/10.1038/s41598-024-58549-y)) |
| A perfluoroalkylsilane, static, rubbed | 111° falling 8° within 1000 rubs of a cotton cloth at 500 g, then steady at 103° to 5000; a perfluoropolyether changes by 1° | | measured | a trade article's own tests (PCI Magazine, "Banishing fingerprints"), read in the source |
| Fluorosilanes and PTFE | hysteresis "typically" 20–30° | | published | Teisala et al. 2020, introduction |
| Fluoroalkylsilane monolayers | 111° / 99° on glass; 112° / 109° on a silicon wafer; 123° / 96° | | published | Ang et al. 1997; Lessel et al. (arXiv 1212.0998); Ohnishi et al. 2000: as quoted in search abstracts, not read in the sources |

**How common (searched; nothing published).**
- No maker of an analog FPV camera states a water-repellent coating on its lens (the retailers' listings of the class's cameras, searched: none).
- Action cameras do: "hydrophobic cover glass sheds water quickly" (GoPro's replacement lens cover for its recent cameras, the maker's page).
- Pilots apply a wipe-on repellent themselves: forum posts and one waterproofing guide recommend Rain-X or a lens repellent on the FPV camera's lens (anecdotal).
- **The share of flights with a coated lens: 0.25 (assumed).** No count of treated lenses was found; the pilot's "from time to time" is the only evidence.

**The modelled coating (derived from the table).** A wipe-on silicone, the kind a pilot can apply; its state is one number, the wear, from 0 (fresh) to 1 (worn). The angles are Teisala et al.'s water series at 0, 1, 2 and 3 months, read piecewise linearly:

| Wear | Advancing | Receding | cos θ_R − cos θ_A | Label |
|---|---|---|---|---|
| 0 | 109° | 97° | 0.204 | measured |
| ⅓ | 98° | 59° | 0.654 | measured |
| ⅔ | 86° | 31° | 0.787 | measured |
| 1 | 79° | 29° | 0.684 | measured |

- **The wear's draw is uniform over 0–1 (assumed).** The series is time under water, not time in use: a lens meets water in rain and in wet storage, and no record of a field lens's coating was found. Rain-X's own static angle falls over the same range with washing (92° to 45°), and the grafting-time series runs through the same pairs (106° / 80°, 97° / 65°), so a thin coat and a worn one read alike.
- **Past the worn end** the surface nears weathered glass (§4), which the other branch of the draw is.
- **A fluorinated factory coating is not drawn** (assumed: none is stated for these cameras). Its fresh angles are near the silicone's (111–123° / 96–109°).

**What the lens's laws give on these angles (derived; hand).** Every law is §4–§11's, reading the drawn angles.

| Glass | 0.01 mm³ | 0.1 mm³ | 1 mm³ | 5 mm³ | Gravity alone slides |
|---|---|---|---|---|---|
| Bare (50° / 20°): patch radius; adhesion; the edge-on stream that moves it | 0.33 mm; 14 µN; 92 m/s | 0.71 mm; 31 µN; 43 m/s | 1.53 mm; 67 µN; 21 m/s | 2.61 mm; 114 µN; 14 m/s | over 17.7 mm³ |
| Coated, wear 0 | 0.16 mm; 4.7 µN; 25 m/s | 0.34 mm; 10 µN; 12 m/s | 0.73 mm; 22 µN; 7.2 m/s | 1.25 mm; 38 µN; 5.2 m/s | over 1.1 mm³ (3.4) |
| Coated, wear 0.1 | 0.17 mm; 8.9 µN; 33 m/s | 0.38 mm; 19 µN; 17 m/s | 0.81 mm; 41 µN; 10 m/s | 1.39 mm; 71 µN; 7.2 m/s | over 2.1 mm³ (8.7) |
| Coated, wear 0.2 | 0.19 mm; 14 µN; 42 m/s | 0.41 mm; 30 µN; 21 m/s | 0.89 mm; 64 µN; 13 m/s | 1.52 mm; 109 µN; 9.2 m/s | over 2.9 mm³ (16.6) |
| Coated, wear ⅓ | 0.22 mm; 21 µN; 56 m/s | 0.47 mm; 45 µN; 28 m/s | 1.01 mm; 97 µN; 16 m/s | 1.72 mm; 165 µN; 12 m/s | over 3.0 mm³ (31) |
| Coated, wear ⅔ | 0.28 mm; 33 µN; 94 m/s | 0.61 mm; 70 µN; 44 m/s | 1.31 mm; 151 µN; 25 m/s | 2.24 mm; 259 µN; 17 m/s | over 5.8 mm³ (61) |
| Coated, wear 1 | 0.29 mm; 29 µN; 94 m/s | 0.62 mm; 63 µN; 44 m/s | 1.34 mm; 135 µN; 24 m/s | 2.29 mm; 230 µN; 17 m/s | over 4.9 mm³ (51) |

- The stream is edge-on, in the rim's boundary layer, at C_D 1 and k 1, without gravity. Gravity's column is on the coat's tilt-test share of the retention (w24 1.6, below), the whole retention's in brackets. In a uniform stream the fresh coat's drops go at 13, 8.8, 6.0 and 4.6 m/s, and at C_D 0.36 at 22, 15, 10 and 7.7 m/s: §12's 8–27 m/s.
- **A fresh coat sheds; against the air a worn one holds as bare glass does, or harder.** The hysteresis grows faster than the drop stands up: past a wear of 0.2 the coated lens's adhesion passes bare glass's, though its drops stay narrower and steeper. Against its weight a coat's drop holds less at every wear: gravity runs drops of 1–6 mm³ off a coat, 17.7 off bare glass.
- **A bead covers less glass:** 1 mm³ is a 0.73 mm patch on the fresh coat against 1.53 mm on bare glass, a quarter of the area, standing 0.83 mm high against 0.27.
- **Trails:** the line recedes at up to 2.3 m/s on the fresh coat (Cox–Voinov, §6; bare glass 2 cm/s), so a sheet gathers within a field and a sliding bead lays no film. At the worn end, 6 cm/s.
- **Sliding:** s follows the contact line's θ as in §6, 0.006·(θ_A + θ_R)/70°: 0.018 fresh, 0.009 worn (derived; past the small angles the scaling was fitted at). A shedding bead crosses the glass in one to three fields either way.
- **Rebound:** never; it needs a receding angle over 100° (§10), and the coat's is 97° at most.
- **Drying, still air at 90 %:** from the same water a bead lasts 1.2–1.3 times as long as a flat cap (0.01 mm³: 474 s against 361 s); from the same patch radius, 5.8 times (0.1 mm: 182 s against 31 s).

**The hold against body forces, from the source's tilt test (w24-flight-fixes 1.6, D-148; derived; hand).**
- Furmidge's law with k = 1 holds a 10 µL drop, set down at its static angle of 106°, on the fresh coat to a tilt of 26.2°; the source measured 12 ± 2°. A share of 0.47 of the retention gives the measured angle (0.39–0.55 across the spread; the source's other intact states give 0.34–0.63, an acid-etched one 1.02).
- A month under water the source's drops (static 96°) still slid at 19 ± 8°, where the law with that state's angles holds them at any tilt. A share of 0.21 gives the measured (0.12–0.29 across the spread).
- **The model takes those shares against the body forces** (a drop's weight and the frame's): 0.47 on the fresh coat and 0.21 at a month (derived), read linearly between as the angles are, and the month's 0.21 past it (**assumed**: the source gives no sliding angle after a month; its angles there, 86°/31° and 79°/29°, keep cos θ_R − cos θ_A at 0.79 and 0.68 against the month's 0.65, so the retention per width stays within 1.20 times the one measured). Bare glass keeps the whole retention (White and Schmucker's tilt tests give 1.02). The model's drop set as the source set it goes at 12.0° and 19.2° (`LensWaterTests`); its own drops rest at the receding angle, wider, and so hold to 13.1° and 26.5°.
- **The air meets the whole retention (k = 1, assumed, §4 and §9).** Against wind the pinning is 1.75 times gravity's (§9, measured): 0.47 × 1.75 = 0.82 on the fresh coat, within 18 % of 1; at a month 0.21 × 1.75 = 0.37, so there k = 1 can hold the air's push up to 2.7 times too firm. C_D stays 1. The sources span a retention factor of 0.47–1 and a bead's drag coefficient of 0.36–1; together they move a shedding speed by 0.69–1.67 times, and the two low ends together by 1.14.
- **Both at once (assumed):** each force over its own hold, the drop goes when their sum, as vectors, passes 1; Le Grand et al.'s speed (§6) reads the hold along the push.
- **Replayed, w24's flight 13** (coated, wear 0.61: past the month, on the assumed 0.21; there gravity alone runs off drops over 5.3 mm³, 55 on the whole retention): its 4.9 mm³ drop over the picture's middle slides to 3.4 mm under the axis at 19 s in the slow hover, 2.1 mm³ of it left there, covering 2 % of the picture, where w23's hold kept a 7 mm³ drop at 38–44 % until 46 s. Drops of 2.4–3.1 mm³ gathered later in the hover stay, under that threshold, at 26–30 %. A drop covered 30 % of the picture or more for 11.6 s (25.3 s on w23's hold) and 50 % for 0.02 s (0.06 s). The assumption decides it: across the month's measured spread (0.12–0.29) the same replay gives 0.1–5.3 s, and a share rising to bare glass's 1 at wear 1 (0.54 at 0.61) keeps the 25.3 s.

**Weighed and left out.**

| Mechanism | Numbers | Label | Source |
|---|---|---|---|
| A splash's threshold on a repellent | hydrophobic surfaces splash at a lower speed; the threshold is set by β and the largest dynamic advancing angle | published in kind | Quetzeri-Santiago, Yokoi, Castrejón-Pita and Castrejón-Pita 2019, Phys. Rev. Lett. 122, 228001 (abstract). §10's ejected share was measured on bare glass only, so the coated lens takes the same share (assumed) |
| A lamella breaking up as it recedes, or part of the drop bouncing | outcomes on repellent surfaces under the full rebound's 100° | published in kind | §12's row: no law for the water left |
| A bead's drying in the stream | a bead stands above the air's sublayer (0.38 mm over 0.25 mm for 0.1 mm³ at 15 m/s). Stone's wet disc (§11) gives a transfer of 16 there; a sphere's cap by Frössling's law, 51: so the model's bead may dry about 3 times too slowly at speed | derived | no law for a sessile bead in a wall's shear was found; the humidity's assumed value moves a life as far (§11) |
| Hu and Larson's fit past 90° | under Popov's exact form by 2.8 % at 97° and 6.3 % at 109° (1.6 % at 20°) | derived | Popov 2005 (§11), integrated by hand |
| Shedding measured on repellent surfaces | the airspeed that sheds a drop falls as the surface repels more, set by the drop's base length times (cos θ_R − cos θ_A) over its frontal area | published | Milne and Amirfazli 2009, Langmuir 25, 14155 (abstract): the model's own balance; its numbers were not reached |
| Dust and oil on the coat | none | | a worn coat's angles stand for them |
