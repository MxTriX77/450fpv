# W27: a blade struck near its tip: the hit or the root, designed (`w27-pilot-flight` 1.9g)

`w27-strikes.md` §2.1 has a stone crush into a blade's leading edge at the full crush force for τ = m·u/F, as if the blade did not give, and concludes that an 11 mm stone breaks the blade where it hits and that stones break a root only by hitting it. The stones' builder (1.9b) flew a beam by hand and found the hit under its strength and the root over it. The ruling gave 1.9b two bounds to build, the lesser applied: **A**, M ≤ u·√(EI·ρA) at the struck section, and **B**, the bending reaches inboard only as far as ½·m·u² pays for. The root was left unbuilt.

This note checks that finding by a second method, checks A and B, and designs the rule that puts the break at the hit, at the root, or nowhere. **Design and hand arithmetic only: no sim code, no test code, no `drone.json` value changed.**

- **Branch:** `unity/physics/physics-integration-2--w27-root-design`, off the line at 4649474b (model 132). 1.9a's reach and 1.9b's stones are not on it; their laws are read from `w27-strikes.md` §1–§2 and from the builders' worktrees.
- **The hand numbers:** `python tools/flightbench/handcalc/w27_root.py [--beam]` prints every number here (§12 holds its key lines). `--beam` adds the beam's tables, about a minute on six cores.
- **The method:** a finite-element beam on the sheet's sections (§1.1), derived and flown before the builder's scripts were read. Their numbers are quoted as *handed*, not re-run.
- **Labels:** *pilot*, *measured*, *published*, *derived* (worked here), *assumed*, *handed*.

## Verdicts

| # | Item | Verdict | The numbers |
|---|---|---|---|
| F | The builder's finding, in their own beam (flat blade, the rest of the rotor rigid with the root) | **right** | This beam's root is 0.96 to 1.06 of theirs at eight hits: 0.79–1.07 of the strength at 5,315 rpm (theirs 0.79–1.06), 1.14–1.49 at 7,768 rpm (1.08–1.56). |
| T | The blade's pitch | **missing from every judgement** | A force in the disc makes a moment about the shaft. A pitched section carries sin θ of it flatwise. Static, a force at 124 mm breaks the root at 133 N, flatwise, where `Breaks` (the whole moment against M_e) says 320 N. |
| H | The clamp at the hub | **it is a turning inertia** | About the shaft the root is held only by the rotor's 8.0·10⁻⁵ kg·m²: 5.2 g at the rim, against the stone's 1.85 g. Clamped, the builder's beam reads 9–18 % higher. |
| F′ | The finding on the blade as built (pitched, on its hub, turning) | **right in kind, lower** | The root: 0.58–0.92 at 5,315 rpm, 0.81–1.37 at 7,768, 1.20–1.86 at 11,912. Near the hit: 0.45–1.06, 0.61–1.44, 0.75–1.87. Met at 124 mm the stations by the hit are loaded as much or more; at 110 mm the two are level; at 87 mm the root is the more loaded by a quarter to a half. |
| A | Bound A, the form and the constant | **right for a body that does not slow** | Boussinesq's velocity step: exactly u·√(EI·ρA) at an interior point of an Euler beam, constant in time; 0.49 of it at a free end. The Timoshenko beam has 0.86 of it by four own times and 0.91 by eight. One material speed at every station: 40.2 m/s at the static strength, 68–72 m/s at a strike's rate. |
| A′ | A on a stone | **a bound, loose mid-span** | A stone slows as the wave takes up its own mass. By the section's own time an 11 mm stone keeps 0.97 of the jump at 124 mm, 0.76 at 110 mm, 0.49 at 87 mm; a 3.5 mm stone 0.39 and under. The beam's near share is 0.44–1.25 of plain A. |
| B | Bound B | **not a bound on a section; one effect, against the beam** | The stone's energy bounds the blade's whole bending, not one section's moment: the root reaches its strength for 2.2–4.1 J. With A in, B changes 31 of 3,150 hits, all mid-span above 10,500 rpm, where it stops a root break the beam makes. |
| R | The root, a stone | **breaks from about the hover's speed** | A 3.5 mm stone never (0.25 at full throttle). An 11 mm stone from 66–74 m/s at the hit: 5,700–7,200 rpm for hits from 87 mm out. |
| R′ | The root, a body that holds | **breaks from 2,500–3,200 rpm; below, it stops the rotor** | At the idle the root carries 0.35 and the blade stops its rotor (0.52 J, 15 mm of bend). From 3,070 rpm the root goes for 2.2–4.1 J of the rotor's 4–62 J. |
| O | Which goes first | **the hit in time, the root in the end** | Where the hit breaks first, at 10–460 µs, the beam flown on loses more of the span 0.1–1.4 ms later in four runs of five, the root in three. |
| L | The law to build | **one spring** | The hit: A at the speed the stone has left. The root: the force F = u·√(k·m_r)·η the blade's whole spring raises, judged about each section's own axes at the swing's rate. §6. |
| P | The pilot's cases | **§9** | A grind at 3,070–5,315 rpm: the track's stones leave the blades whole (0.32–0.97). At the hover's speed and over: each stone met from 110 mm out takes a blade at its root. A tipped landing at the idle: nothing breaks. |
| U | The unit | **small; may follow the pilot's build** | One function and its station constants in `PropStrikes.cs`, a switch, `RootTests`. After 1.9b and 1.9c. §10. |

**In short.** The builder is right: a blade struck near its tip is loaded as hard at its root as at the hit, and by a stone that is heavy beside the blade's own tip the root goes. Three things were missing from both beams and move the numbers: the blade is pitched, so a load in the disc bends it flatwise; its root is clamped to a rotor that turns; and a stone slows. With them the 11 mm stones of a track leave a milling blade whole and take a hovering one at its root.

## 1. The blade as a load in the disc meets it

### 1.1 The beam (*derived*)

- **Elements.** One two-node Timoshenko element a station (2.86 mm), its section the sheet's: EI and M about both axes with `ContactSpec.SectionForm` 0.7, the area by the sheet's fill, the shear coefficient 5/6 (*published*, a solid section's), ν 0.35 (*assumed*, as 1.9a).
- **The pitch.** Each node moves in the disc and along the shaft. A section bends about its own two axes, turned by the sheet's section angle. This is the pretwisted blade's standard form (Houbolt and Brooks 1958, *published*, recalled).
- **The turning.** The tension's string stiffness on both motions, and the in-plane softening (the centrifugal pull is radial, not parallel).
- **The hub.** The root turns with the hub about the shaft and is clamped along it. The hub carries the bell and, as beams, the two other blades. The 5 mm steel shaft is taken as rigid (*assumed*: bent over 10 mm it is 1.8·10⁷ N/m, three orders over the tip's spring).
- **The contact.** The line's: a spring E·w crushed at σ_c·φ·t·w, a force in the disc only. Beside it a rough sphere: Coulomb's 0.55 (masonry's kinetic, *assumed* for a stone), free to roll, the edge off it once it has slid half a diameter across. A face is the same body with no mass to give.
- **The time.** Newmark's average acceleration, 0.25 µs for the first 60 µs, then 2 µs, to 3 ms. No damping.
- **What is read.** Each station's edgewise and flatwise moments over its static strengths, from the shear wave's crossing of its own chord on (1.9a's rule), at stations a half chord or more from the hit. A share of the strength is the larger of the two over φ(t), t since the touch.
- **Its check.** A uniform Euler cantilever's first three modes: 25.4, 159.3 and 179.3 Hz for the exact 25.4, 159.4 and 179.3 (*published* roots).

The late numbers are chaotic. A stone chatters on the edge, and rounding in the element sums moves a re-contact: a share read after one moves by about a tenth when the sums are written in another order. The crossings before a re-contact do not move. The same script prints the same numbers every run.

### 1.2 The pitch (*derived*)

A force F in the disc at an arm makes a moment F·arm about the shaft. A section pitched θ carries cos θ of it edgewise and sin θ flatwise. Its flatwise strength is t/c of its edgewise one.

| r | θ | c/t | M_e | M_f | The flatwise share over the edgewise |
|---|---|---|---|---|---|
| 14.1 mm (the root station) | 55.0° | 2.95 | 35.24 N·m | 11.96 N·m | 4.22 |
| 39.8 mm | 26.9° | 5.25 | 48.40 | 9.22 | 2.66 |
| 62.7 mm | 17.9° | 5.65 | 43.19 | 7.65 | 1.82 |
| 85.6 mm | 13.3° | 6.11 | 20.80 | 3.40 | 1.44 |
| 108.4 mm | 10.6° | 6.66 | 7.59 | 1.14 | 1.24 |
| 122.7 mm | 9.4° | 7.05 | 0.97 | 0.137 | 1.16 |

- **Every station of this blade is weaker flatwise against a moment about the shaft**, the root four times.
- **The force in the disc that breaks a station, static:** met at 124.1 mm, 133 N, at the root, flatwise. `Breaks` puts the whole moment against M_e: 320 N. Met at 109.9 mm, 152 N for 368; at 87.0 mm, 200 N for 484.
- **The sheet's root is what decides this** (*assumed* in the sheet): a 16.3 × 5.5 mm section at the helix's 55°, with no fillet into the hub.

### 1.3 The spring and the modes (*derived*)

| Rotor | First three modes, clamped | The tip's stiffness to a force in the disc | The tip along the shaft, a metre in the disc |
|---|---|---|---|
| at rest | 232, 615, 1,051 Hz | 4,386 N/m | 1.52 m |
| 5,315 rpm | 252, 628, 1,068 Hz | 4,909 N/m | 1.44 m |
| 7,768 rpm | 272, 642, 1,087 Hz | 5,435 N/m | 1.36 m |
| 11,912 rpm | 315, 675, 1,135 Hz | 6,537 N/m | 1.20 m |

- **The flat blade** (no pitch) has 19,895 N/m edgewise and 829 N/m flatwise at its tip, and first modes of 227 Hz flatwise and 899 Hz edgewise (932 without the shear's give). `w27-strikes.md` §1.1 gives 276 and 1,086 Hz: those are Rayleigh's quotient on the tip-load shape, an upper bound, 21 % high on this taper.
- **Pushed back in the disc, the pitched blade rides up its own pitch:** the tip moves 1.2–1.5 times as far along the shaft as in the disc. It is a quarter as stiff as its edgewise bending alone.
- **To stay on the edge the body must hold it along the shaft** with 0.36 of the push at 124 mm, 0.44 at 110 mm, 0.55 at 87 mm: friction's part. The two contacts of §1.1 bracket it.

### 1.4 The hub (*derived*; the rotor's inertia `drone.json`'s, ±30 %)

- One blade is 6.79 g and 2.48·10⁻⁵ kg·m² about the shaft. The rotor is 8.0·10⁻⁵, so what is beside one blade is 5.52·10⁻⁵ (the builder's hub).
- At the hit's radius the rotor is J/r²: 5.2 g at 124 mm, 6.6 g at 110 mm, 10.6 g at 87 mm. An 11 mm stone is 1.85 g. One stone taken at the rim at the hover's speed turns the hub 0.19 rad back in a millisecond.
- A rotor at the idle holds 0.52 J. The root's strength is reached for 2.2–4.1 J (§8).

### 1.5 The load already there (*derived*; the thrust's centre of lift and no relief *assumed*)

The tension over the root's section and the static thrust's flatwise bending, as a share of the root's strength: 0.1 % at the idle, 0.6 % at 3,070 rpm, 1.7 % at 5,315, 3.6 % at the hover's 7,768, 8.4 % at 11,912 (4.5 % tension, 3.9 % thrust). Both add to a strike's flatwise bending: the push bends the blade back and to the thrust's side.

## 2. The limits the bounds rest on

### 2.1 A: a jump of speed (*published* in kind, *derived* here, flown)

- **The source.** A transverse impulse on an infinite Euler–Bernoulli beam moves the struck point as √t (Chatterjee 2004, as Biswas and Chatterjee 2026 cite it; *published*, the second read). The constant-velocity impact on a long beam is Boussinesq's 1885 solution, the base of Duwez, Clark and Bohnenblust 1950 (*published*, known by their citations, not read).
- **The result.** With v(t) = ∫F(s)·ds/√(t − s) / (2·ρA·√(2πa)), a point held at u from rest needs F = 2·ρA·u·√(2a/(πt)), and the moment under it is **M = u·ρA·a = u·√(EI·ρA), constant in time** (Abel's inversion). So A's form and its constant, 1, are exact at an interior point.
- **At a free end** the same step gives M(x, t) = u·√(EI·ρA)·(C(z) − S(z)), z = x/√(2πat), Fresnel's integrals: at most 0.49, at √(π·a·t) inboard.
- **The speed.** M_e/√(EI·ρA) = σ_f·√(FORM/(3·FILL))/√(E·ρ) = 40.2 m/s, the same at every station. At a strike's rate, φ 1.69–1.80, a section breaks when its speed jumps by 68–72 m/s.
- **Flatwise** the jump is sin θ of it: 0.16 at the tip. It never governs.

| Flown on a uniform beam (the share of u·√(EI·ρA), the largest anywhere) | 5 µs | 10 µs | 20 µs | 40 µs | 60 µs |
|---|---|---|---|---|---|
| Euler, mid-span | 0.83 | 0.92 | 1.18 | 0.97 | 1.22 |
| Timoshenko, mid-span (own time 5.0 µs) | 0.51 | 0.80 | 0.86 | 0.91 | 0.97 |
| Timoshenko, 11 mm from the end | 0.51 | 0.83 | 0.97 | 0.64 | 0.69 |
| Timoshenko, the free end | 0.51 | 0.43 | 0.48 | 0.48 | 0.48 |

The Euler rows scatter about 1 (lumped masses). The Timoshenko beam comes up to it from below, and the last 60 µs figure at mid-span is the clamp's reflection arriving.

### 2.2 A stone slows (*derived*)

A body of mass m bonded to an interior point takes up the wave's mass. The moment under it is u·√(EI·ρA)·e^x·erfc(√x), x = t/T, **T = m²/(8·a·(ρA)²)**. For x large this is m·u·√(a/(8π·t)): a push's moment at an interior point.

A beam's section does not exist before its own shear time. So the jump a stone can make is A at x = (own time)/T. With z = √x, the published bound **2/(√π·(z + √(z² + 4/π)))** holds e^x·erfc(√x) within 6 % (1.000, 0.915, 0.758, 0.553, 0.450, 0.263 for the exact 1.000, 0.896, 0.724, 0.523, 0.428, 0.255 at x 0, 0.01, 0.1, 0.5, 1, 4) with one square root.

| What the jump keeps | 124.1 mm | 118.4 mm | 109.9 mm | 101.3 mm | 87.0 mm | 64.1 mm |
|---|---|---|---|---|---|---|
| a 3.5 mm stone (0.06 g) | 0.39 | 0.13 | 0.06 | 0.04 | 0.02 | 0.01 |
| an 11 mm stone (1.85 g) | 0.97 | 0.89 | 0.76 | 0.66 | 0.49 | 0.29 |
| a 35 mm stone (59 g) | 1.00 | 1.00 | 0.99 | 0.99 | 0.98 | 0.95 |

### 2.3 1.9a's reach is the free end's (*derived*; a finding beside this unit)

ℓ = √(2aτ/π) is the arm of a load on a blade's free end. The same push at an interior point, with blade beyond it, bends it a quarter as much: m·u·√(a/(8π·τ)) against m·u·√(2a/(π·τ)). An 11 mm stone's push at 87.0 mm at 5,315 rpm, 0.0894 N·s over the section's 13.1 µs, makes 16.4 N·m by the first and 65.6 by the second, of the section's 37.2. The stones do not need it once A is in. A rod or a branch met mid-span does (§11).

### 2.4 B: the energy (*derived*)

- **What it bounds.** In the rotor's frame the stone brings ½·m·u² and the hub's turning takes energy out. So the blade's whole bending energy is under ½·m·u² (the motor's torque left out, §11).
- **What it does not.** As built, B sums the reach law's own bending from the hit inward and lets nothing bend past where it is spent. That is a shape, not a bound: the root reaches its strength for 2.2–4.1 J in the blade's own spring (§8), against the 4.41 J an 11 mm stone brings at 5,315 rpm.
- **What it changes.** Over 3,150 hits (3.5 and 11 mm, 1,000–12,000 rpm, every station from 28 mm out) B changes what A alone breaks in 31: 11 mm stones met at 53–73 mm above 10,500 rpm, where A carried inboard by the taper reaches 1.00–1.03 at the root's stations, narrower than those outboard of them, and B stops it. The beam breaks the root there.

## 3. The builder's finding, checked (*derived* against *handed*)

Their case by this beam: the flat blade, the rest of the rotor rigid with its root, an 11 mm stone, 1 ms, each place's largest edgewise moment over its strength at the contact's rate.

| rpm | Hit at | Near: handed | this beam | The root: handed | this beam | The root clamped |
|---|---|---|---|---|---|---|
| 5,315 | 124.1 mm | 0.76 | 1.05 | 1.06 | 1.07 | 1.17 |
| 5,315 | 118.4 mm | 0.62 | 0.72 | 1.00 | 0.97 | 1.07 |
| 5,315 | 112.7 mm | 0.60 | 0.74 | 0.92 | 0.92 | 1.00 |
| 5,315 | 101.3 mm | 0.73 | 0.65 | 0.79 | 0.79 | 0.89 |
| 7,768 | 124.1 mm | 1.09 | 1.47 | 1.56 | 1.49 | 1.66 |
| 7,768 | 118.4 mm | 0.91 | 0.96 | 1.46 | 1.43 | 1.57 |
| 7,768 | 112.7 mm | 0.98 | 1.02 | 1.34 | 1.29 | 1.41 |
| 7,768 | 101.3 mm | 0.91 | 0.94 | 1.08 | 1.14 | 1.34 |

- **The root agrees to 0.96–1.06.** Two meshes, two integrators, two contacts (theirs spreads the stone over its 11 mm; this one is a point).
- **Near the hit this beam is 0.89–1.38 of theirs,** highest at the outermost hit, where a point's push matters.
- **The stone bounces:** it takes 1.19–1.41 m·u from the flat blade, not m·u.

## 4. The blade as built (*derived*)

Pitched, on its hub, turning; three hits, five speeds, two contacts each (120 runs; §12).

| An 11 mm stone | Near the hit | The root | The first station over 1 |
|---|---|---|---|
| 1,094 rpm | 0.10–0.22 | 0.12–0.17 | none |
| 3,070 rpm | 0.27–0.75 | 0.33–0.58 | none |
| 5,315 rpm | 0.45–1.06 | 0.58–0.92 | one run of six: 117 mm, at 2.5 ms, on a re-contact |
| 7,768 rpm | 0.61–1.44 | 0.81–1.37 | met at 124 mm: 114–117 mm at 140–460 µs. At 110 mm: the root at 2.6 ms in one run of two. At 87 mm: none |
| 11,912 rpm | 0.75–1.87 | 1.20–1.86 | at 124 mm: 117 mm at 10–76 µs. At 110 mm: the root at 156 µs, or 103 mm at 45 µs. At 87 mm: the root at 0.37 ms |

- **A 3.5 mm stone** loads the blade to 0.61 near the hit and 0.25 at the root at full throttle. It breaks no beam station at any speed.
- **A 35 mm stone and a face** are one body to within a fifth: the root at 0.30–0.44 at the idle, 0.84–1.21 at 3,070 rpm, 1.48–2.10 at 5,315, 2.04–2.87 at 7,768, 3.15–3.92 at 11,912.
- **The contact moves the stone's push more than the outcome.** At 5,315 rpm and over the rough sphere is off the edge after 0.26–1.9 ms with 0.62–0.91 m·u given; the line's contact gives 0.93–1.16 m·u. The root's shares differ by a third at most.
- **For a body that holds, A is a floor.** The wave comes back from the root while the body is still there. The beam's near share is 1.0–4.0 times the plain jump: 1.0–1.6 mid-span, 1.9–4.0 at 124 mm.

## 5. The root in time (*derived*)

An 11 mm stone met at 124.1 mm at 7,768 rpm (101 m/s), the line's contact. Shares of the root's static strengths.

| Since the touch | The stone's speed | Root, edgewise | Root, flatwise | φ |
|---|---|---|---|---|
| 60 µs | 15 m/s | 0.03 | 0.01 | 1.71 |
| 100 µs | 25 | 0.40 | 0.10 | 1.69 |
| 200 µs | 45 | 0.90 | 0.12 | 1.66 |
| 350 µs | 62 | 1.35 | 1.01 | 1.63 |
| 700 µs | 84 | 0.38 | 1.57 | 1.60 |
| 1.0 ms | 87 | 1.00 | 0.68 | 1.58 |

- **The arrival.** The shear wave crosses the 111 mm in 84 µs; the root's moment appears at 60–100 µs. The reach's τ = π·L²/2a, 1.9 ms on the root's section, is when a held load's steady arm is there, not when the root first feels it.
- **The clamp.** The edgewise moment swings up to 1.35 at 350 µs: the wave and its reflection, on the modes at 642 and 1,087 Hz. The flatwise one follows at 0.7 ms, 1.57: the whole blade's swing on its pitch.
- **The hub.** It turns 0.19 rad back by 1 ms. Clamped, the flat beam's root reads 9–18 % higher (§3).
- **The rate.** Both peaks come at φ 1.60–1.63: 0.83 and 0.98 of the strength at that rate. Re-contacts after 2 ms raise them to 1.67 and 1.90.
- **The load already there** takes 3.6 % of the root at this speed (§1.5).

## 6. The law to build (*derived*)

A pass that meets a body has its mass m (a body that holds: none), the edge's speed u, the struck station s and radius r_s, the rotor's speed ω and inertia J, the edge's crush force, the time a face stays in the way, and 1.9a's station constants (a, the shear time, Z, φ). The law adds four constants a station, built once with sums and no function beyond a square root.

**1. The hit** (1.9b's, one factor added). The moment at the struck station is the lesser of the reach law's and

**M_A = u·√(EI·ρA)_s · 2/(√π·(z + √(z² + 4/π))), z = ρA·√(8·a·τ_s)/m,**

τ_s the section's shear time; carried inboard by Z as built. For a body that holds, the hit stays the callers' own law (§4: A is a floor there).

**2. The root.** The whole blade is a spring to a force in the disc at s, of give C_s = Σ (r_s − x_k)²·(cos²θ_k/EI_e + sin²θ_k/EI_f)·Δx over the stations inboard, stiffened by the tension: k = 1/C_s + g_s·ω². Against it stand the body and the rotor:

**F = u·√(k·m_r)·η, m_r = m·M/(m + M), M = J/r_s²,**
**η = 2·√(m·m\*)/(m + m\*) for m under m\*, else 1.**

- m\* is the blade's own mass in that shape, at s: what one blow of a lighter body can hand it (*published*: two bodies' elastic exchange).
- A body that holds: m_r = M, η = 1. A pass shorter than the swing, t_c under τ_q, raises F·sin(π·t_c/2τ_q).
- F is not above the contact's crush force.
- **The time** is the swing's quarter period, τ_q = (π/2)·√(max(m_r, m\*)/k): 0.8–1.0 ms for an 11 mm stone, 1.0–1.6 ms for a body that holds. The strength is φ(τ_q), 1.56–1.59.
- **The judgement.** Station k carries F·(r_s − x_k), cos θ_k of it against M_e·χ² and sin θ_k against M_f·χ, each less the share the turning blade already uses, λ_k·ω² (§1.5). The station with the largest share breaks if it is over 1. Inboard of the apex that is the root station.

**3. The outcome.** The root's judgement stands whether or not the hit broke: a blade over both is lost at its root (§7). Else the hit, as built. Else nothing: the stone is batted and leaves 1.9b's nick.

**How it sits with what is built.**

- **A** stays, with what the jump keeps. Without it A cuts blades mid-span that the beam leaves whole (§7).
- **B** goes when this is in. The spring is the energy's statement: ½·m_r·u²·η² into the blade's own shape.
- **ℓ and φ** are untouched. The spring is the steady arm, reached by the blade's own swing and not by the load's time; φ is read at the swing's time.
- **`Breaks`** is untouched. The pitch is in the spring's judgement only (§11 has the rest).

| The spring's constants | k at rest | The beam's | g | m\* | J/r² |
|---|---|---|---|---|---|
| hit at 124.1 mm | 4,914 N/m | 4,865 | 2.07·10⁻³ N/m per rad²/s² | 1.90 g | 5.19 g |
| 109.9 mm | 7,539 | 7,474 | 3.13·10⁻³ | 3.01 g | 6.63 g |
| 87.0 mm | 16,076 | 15,904 | 5.80·10⁻³ | 6.07 g | 10.57 g |

The sums leave out the shear's give (1 %). The stiffening is Rayleigh's on the rest shape: 11 % over the beam's at 11,912 rpm (8,140 for 7,336 N/m at 124.1 mm).

## 7. The law against the beam (*derived*)

120 runs of §4, shares at the rate's strength, the load already there left out of both.

| Body | The root's spring over the beam's root | Over or under 1 alike | The hit over the beam's near | Alike |
|---|---|---|---|---|
| 3.5 mm | both under 0.3 | 30 of 30 | 0.96–1.30 | 30 of 30 |
| 11 mm | 0.87–1.75 | 27 of 30 | 0.69–1.09 | 29 of 30 |
| 35 mm | 0.81–1.63 | 24 of 30 | the callers' law | |
| a face | 0.79–1.66 | 25 of 30 | the callers' law | |

- **The spring is the bound's side.** At 5,315 and 7,768 rpm it is 0.98–1.13 of the beam for hits at 124 mm and 1.06–1.46 at 110 and 87 mm, where the blade's higher modes do not peak together. The three 11 mm misses are those: the root at 1.05–1.34 by the law for the beam's 0.81–0.98, at 7,768 rpm.
- **The misses for a body that holds are at the threshold:** 0.95–1.18 by the law for the beam's 0.84–1.21, at 3,070 rpm.
- **Plain A against the beam.** At 7,768 rpm plain A reads 1.49, 1.12 and 0.93 for hits at 124, 110 and 87 mm; the beam's near shares are 1.32–1.44, 0.98 and 0.61–0.65. With what the jump keeps: 1.43, 0.91, 0.48.

**After the hit breaks** (the beam flown on with the blade cut there and the stone gone):

| | The line's contact | The rough sphere |
|---|---|---|
| 7,768 rpm, hit at 124.1 mm | 114 mm at 460 µs, then 91, 77 and 14 mm by 2.7 ms | 117 mm at 140 µs, then the root at 234 µs |
| 11,912 rpm, 124.1 mm | 117 mm at 76 µs, then the root at 178 µs | 117 mm at 10 µs, and no more |
| 11,912 rpm, 109.9 mm | the root at 156 µs | 103 mm at 45 µs, then 91 mm at 1.5 ms |
| 11,912 rpm, 87.0 mm | the root at 368 µs | the root at 370 µs |

What the stone gave before the cut is already in the blade. Only a cut inside the first tens of microseconds saves the root.

## 8. Where each body breaks a blade, by the law (*derived*; the load already there counted)

The edge's speed at which each goes, m/s, and the rotor's speed there.

| Hit at | 3.5 mm: the hit | 11 mm: the hit | 11 mm: the root | 35 mm: the root | A face: the root |
|---|---|---|---|---|---|
| 124.1 mm | never | 71 (5,469 rpm) | 74 (5,713) | 42 (3,193) | 40 (3,065) |
| 118.4 mm | never | 88 (7,132) | 71 (5,753) | 39 (3,111) | 37 (2,974) |
| 109.9 mm | never | 98 (8,520) | 68 (5,953) | 35 (3,015) | 33 (2,862) |
| 101.3 mm | never | 118 (11,136) | 67 (6,296) | 31 (2,935) | 29 (2,762) |
| 87.0 mm | never | 157 (above full throttle) | 66 (7,235) | 26 (2,822) | 24 (2,601) |
| 75.6 mm | never | never | 67 (8,441) | 22 (2,744) | 20 (2,468) |
| 64.1 mm | never | never | never | never | never |

- **A 3.5 mm stone** chips the apex above 84 m/s (6,303 rpm) if it meets the last station, and reaches the root at no speed (over 290 m/s).
- **An 11 mm stone:** in the outermost 5 mm the hit goes first, at 71 m/s. From 118 mm inward the root goes first, at 66–71 m/s, and the hit only far above it.
- **A body that holds** takes the root from 2,500–3,200 rpm at any radius from 76 mm out. Under that the blade stops its rotor.

| A rotor whose blade a face stops at 124.1 mm | The rotor holds | The spring | The outcome |
|---|---|---|---|
| 1,094 rpm (the idle) | 0.52 J | takes it all at 72 N, the edge 14.6 mm back in 1.61 ms; the root at 0.35 | the blade holds and stops its rotor |
| 3,070 rpm | 4.13 J | the root's strength at 206 N, 40 mm back, for 4.12 J | at the threshold (1.00) |
| 5,315 rpm | 12.39 J | at 204 N, 37 mm, for 3.73 J | the blade is lost at its root |
| 7,768 rpm | 26.47 J | at 200 N, 32 mm, for 3.18 J | lost |
| 11,912 rpm | 62.24 J | at 191 N, 23 mm, for 2.23 J | lost |

## 9. What it changes for the pilot's cases (*derived*, by hand)

**A grind on the dirt track:** an 11 mm stone met in a 20 mm groove, the hit's place by the segment's area.

| Rotor | `w27-strikes` 2.1 | The ruling's A | This law | Each stone's shares, hit and root, at 124 / 110 / 87 mm |
|---|---|---|---|---|
| 1,094 rpm | every stone cuts the blade at the hit | none | none | 0.19, 0.18 / 0.13, 0.17 / 0.07, 0.13 |
| 3,070 rpm (milling at 0.3 m/s) | every stone | none | none | 0.55, 0.51 / 0.38, 0.48 / 0.19, 0.38 |
| 5,315 rpm (milling at 0.1 m/s) | every stone | 40 % of them cut the last 4 mm | the apex chipped by the 21 % that meet the last station; else whole | 0.97, 0.92 / 0.62, 0.88 / 0.32, 0.70 |
| 7,768 rpm (the hover's) | every stone | every stone, at the hit | 79 % take the blade at its root; 21 % chip the apex | 1.43, 1.46 / 0.91, 1.39 / 0.48, 1.09 |
| 11,912 rpm (full throttle) | every stone | every stone, at the hit | the same | 1.68, 2.66 / 1.12, 2.53 / 0.71, 1.97 |

- **Milling, the track's stones leave the blades on.** The note's "a blade cut every 0.1 s, the props spent in 0.6 s" goes: at 3,070–5,315 rpm a stone loads a whole blade to 0.32–0.97. A blade drawn weak (the strength's spread is ±12 %) or nicked goes at 5,315 rpm; a whole one does not. What ends such a grind is what ends it on a field soil.
- **Put on the track at the hover's speed or over, a rotor loses a blade at its root to each stone it meets from 110 mm out.** A blade lost at its root is 6.79 g at 54 mm: a pull of 244 N at 7,768 rpm and 573 N at 11,912, thrust 0.75, the upper bearing 2.33 times the pull (`w27-strikes.md` §3.5, §4). The beam has the root at 0.98–1.37 there and the law at 1.39–1.46: the law is the bound's side.
- **The 3.5 mm stones of the field soils** change nothing: 0.36 at the hit and 0.10 at the root at 5,315 rpm, 0.58 and 0.28 at full throttle. 1.9b's nicks stand.

**The upturned drone with the throttle held.** Its rotors meet the ground at whatever speed they have, then mill. On the track the first stones met above about 5,700 rpm take blades at the root; once the rotors are down to their milling speed the rest are batted. On a field soil no stone breaks a blade.

**A tipped landing at the idle** (1,094 rpm, 14.5 m/s at the tip). No stone loads a blade past 0.22. A blade that a body which holds stops carries 0.35–0.41 at its root, bends 15 mm back and stops its rotor in 1.6 ms. Blades whole; the ESC's catch rule (1.9e) has the rest.

## 10. The unit: 1.9g, the blade's spring

| Files (its fence) | Waits on | Runs beside | Model, tag, format |
|---|---|---|---|
| `Contact/PropStrikes.cs` (the spring's function and its station constants in the constructor; `Meet`: what the jump keeps, the spring after `Breaks`, B out; `Stone`: a break at the root; the spring in the hard shapes' passes), `Contact/ContactSpec.cs` (the switch), `Log/LogHeader.cs` (the contact entry's switch), `Log/LogFormat.cs` (the model line), `Tests/RootTests.cs` (new), `Tests/StoneTests.cs` (the track's cases), `known-red.txt` (its lines) | **1.9b** (`Meet`, A) and **1.9c** (the face that stops a blade) | 1.9d, 1.9e, 1.9f, 1.11b | model +1; **no header tag** (it names no new number: 58 stays free); no format step (a root break is the pass's record with its station, and `BladeLost`) |

- **The law:** §6. Constants a station: C_s, g_s, m\*_s and λ_k, with the sheet's cos θ and sin θ. Square roots and the four operations; nothing allocated in a pass.
- **Tests** (`RootTests`, literals from the hand's §10):
  - `TheSpringIsTheSheets`: at 124.1, 109.9 and 87.0 mm, 4,914, 7,539 and 16,076 N/m at rest; 2.0732·10⁻³, 3.1257·10⁻³ and 5.7985·10⁻³ N/m per rad²/s²; 1.902, 3.006 and 6.072 g; the rotor's 5.191, 6.629 and 10.571 g.
  - `APitchedSectionMeetsAMomentAboutTheShaftOnBothItsAxes`: a force in the disc at 124.1 mm breaks the root at 132.6 N, flatwise. The known-wrong, edgewise only: 320.4 N.
  - `WhatTheJumpKeeps`: 1.0000, 0.9153, 0.6507, 0.4500, 0.1818, 0.0562 at z 0, 0.1, 0.5, 1, 3, 10.
  - `ATrackStoneLeavesAMillingBladeWhole`: 11 mm at 5,315 rpm at 124.1, 109.9, 87.0 mm: the hit 0.971, 0.616, 0.322; the root 0.920, 0.877, 0.696; nothing breaks.
  - `ATrackStoneTakesAHoveringBladeAtItsRoot`: at 7,768 rpm the root 1.455, 1.386, 1.093 (the hit 1.435, 0.909, 0.475): lost at 14.1 mm. At 11,912 rpm 2.663, 2.532, 1.973.
  - `AFieldStoneNeverReachesTheRoot`: 3.5 mm at 11,912 rpm: 0.190, 0.145, 0.089.
  - `ABodyThatHoldsStopsASlowRotorAndTakesAFastOnesBlade`: at 124.1 mm at 1,094, 2,500 and 4,516 rpm the spring raises 72.0, 166.5 and 310.2 N in 1.610, 1.592 and 1.543 ms; the root at 0.349, 0.809 and 1.518.
  - `AShortPassRaisesLess`: at 5,315 rpm held 0.3 ms: 113.3 N, the root at 0.531.
- **The known-wrong** (the switch off): 1.9b's law, plain A and B and no spring. At 7,768 rpm it cuts the blade at the hit from 124.1 and 109.9 mm (1.487, 1.121) and leaves it whole from 87.0 mm (0.927); at 5,315 rpm it cuts from 124.1 mm (1.006).
- **`fb` proof:** `--grind tip-in` on the dirt track at the milling feeds and at the hover's duty, the stones counted by outcome; `--blade-break` unmoved; the upturned case's readings at 0.3, 0.45 and 0.6.
- **Goldens:** those whose discs meet a soil with 11 mm stones (the dirt track, yard litter, crater spoil) above about 5,300 rpm, and a hard shape inside the rim; by the audit.
- **Its size:** one function of about 40 lines, 60 of constants, eight tests.
- **Before the pilot's build or after: it may follow.**
  - At a grind's speeds both laws leave the blades on. 1.9b cuts the last 4 mm off at 5,315 rpm; this unit does not.
  - At the hover's speed and over both take the blade out at the first stone met. 1.9b cuts it at the hit; this unit loses it at the root. That is harsher, and it is P48's direction, but no case the pilot named turns on it.
  - It waits on two units still in review, and its spring reads 0.98–1.46 of the beam near 1.

### Proposed task row (for `tasks.md`; not edited here)

```
  - [ ] **1.9g [physics-engineer] The blade's spring: the hit or the root.** After 1.9b and 1.9c. Runs beside 1.9d, 1.9e and 1.9f. May follow the pilot's build.
    - A stone's jump at the speed it has left; the whole blade's spring to a force in the disc, F = u·√(k·m_r)·η, judged about each section's own axes at the swing's rate; a blade over its root's strength is lost there; a body that holds stops a slow rotor.
    - **Files:** `Contact/PropStrikes.cs` (the spring, `Meet`, `Stone`, the hard shapes' passes), `Contact/ContactSpec.cs`, `Log/LogHeader.cs` (the contact entry's switch), `Log/LogFormat.cs`, `Tests/RootTests.cs` (new), `Tests/StoneTests.cs`.
    - **Proof:** `RootTests` on the hand's literals (`w27_root.py` §10) and the known-wrong fails them; `fb --grind tip-in` on the dirt track at the milling feeds and the hover's duty; the goldens that meet 11 mm stones or a hard shape inside the rim audited.
```

### Proposed spec scenarios (for `specs/pilot-flight-w27/spec.md`; not edited here)

"A track's stone breaks the blade where it hits" is replaced by the first two.

```
#### Scenario: A track's stone leaves a milling blade whole
- **WHEN** an 11 mm stone is met at 5,315 rpm at 124.1, 109.9 and 87.0 mm
- **THEN** no station breaks: the hit loads the blade to 0.97, 0.62 and 0.32 of its strength and the root to 0.92, 0.88 and 0.70

#### Scenario: A track's stone takes a hovering blade at its root
- **WHEN** an 11 mm stone is met at 7,768 rpm at 124.1, 109.9 and 87.0 mm
- **THEN** the root carries 1.46, 1.39 and 1.09 of its strength and the blade is lost there. With the spring off the blade is cut at the hit from 124.1 and 109.9 mm and is whole from 87.0 mm, which is the known-wrong

#### Scenario: A field's stone never reaches the root
- **WHEN** a 3.5 mm stone is met at 11,912 rpm at 124.1, 109.9 and 87.0 mm
- **THEN** the root carries 0.19, 0.15 and 0.09 of its strength

#### Scenario: A body that holds stops a slow rotor and takes a fast one's blade
- **WHEN** a blade is stopped at 124.1 mm by a body that does not move, at 1,094, 2,500 and 4,516 rpm
- **THEN** its spring raises 72, 167 and 310 N within 1.6 ms and the root carries 0.35, 0.81 and 1.52 of its strength: the first two blades hold and stop their rotors, the third is lost at its root
```

## 11. Assumptions, and what is not built

**Assumed** (each named where it is used):

- **The stone is met squarely on the edge and stays** (the line's rule). Off-centre it is turned aside, and the pitched blade rides up off it (§1.3). The rough sphere of §1.1 is the one check: its push falls to 0.62–0.91 m·u and the root's share moves by a third at most.
- **The blade is elastic to its break and bends little.** At the root's strength the edge is 23–40 mm back on a 114 mm blade, and conditioned nylon sets before it breaks (`proportional_limit` 0.7). Both make the elastic line the early side.
- **No damping.** The shares after 2 ms (re-contacts) are upper figures.
- **The sheet's root:** 55° of pitch at 0.1 R, no fillet. And a station breaks by the larger of its two shares (the line's rule), not their sum.
- **The hub rigid, the shaft rigid, the motor's torque left out** (2.7 N·m at the most against 20–45 N·m at the root).
- **The rotor's 8.0·10⁻⁵ kg·m²** (±30 % in `drone.json`): the root's speed for a body that holds moves as its square root, 14 %.
- **The thrust at its static value, unrelieved,** in the load already there.
- **Friction 0.55** between a stone and the edge.

**Not built, with its size:**

- **The pitch in `Breaks`.** Every held load in the disc (a plough, a carve's drag, the wall's break step, a crush) is judged against M_e alone: 2.4 times too strong at the root (320 for 133 N), 1.2 at the tip. A unit of its own, with every strike golden to audit.
- **1.9a's reach at mid-span** (§2.3): four times too long for a short load on a whole blade away from its tip. A rod, a wire or a branch inside the rim.
- **The hit of a body that holds.** The beam's near share is 1.0–4.0 of the plain jump (§4). The callers' laws stay.
- **The spring's higher modes:** the law is 1.06–1.46 of the beam for hits at 110 and 87 mm near 1.
- **`ContactSpec.FlapFrequency`:** 150 Hz flown, 227 Hz by this beam at rest, where `w27-strikes.md` §11 says 276.
- **The stone that rides off,** and the blade's lower face over it afterwards: flatwise the jump is sin θ of the edgewise one, 0.16.

## 12. Sources and proof

- **Published:** Biswas and Chatterjee, "Transverse impulse response of finite and infinite Rayleigh beams", arXiv 2610.19986, 2026 (read: the infinite Euler–Bernoulli beam's struck point, and its sources); Chatterjee, J. Appl. Mech. 71(2):208–218, 2004, and Graff, Wave Motion in Elastic Solids, 1975 (by that citation); Boussinesq 1885 and Duwez, Clark and Bohnenblust, J. Appl. Mech. 17:27, 1950 (the constant-velocity impact on a long beam; by citation, not read); Houbolt and Brooks, NACA Report 1346, 1958 (recalled); the bound on e^x·erfc(√x) (Abramowitz and Stegun 7.1.13, recalled; the hand prints it against the function); Cox's and Timoshenko's energy method for a mass on a beam (recalled; the spring is that method on the pitched blade).
- **Handed:** the stones' builder's beam and its table (their `crit.py`, `conv.py`, `cap.py` and their printed table), read after this beam was flown.
- **Not found:** a published test of gravel on a small spinning propeller, as `w27-strikes.md` §12.

```
python tools/flightbench/handcalc/w27_root.py --beam     # exit 0; key lines:
  one blade 6.79 g, 2.483e-05 kg·m² about the shaft; ... the rotor 8.0e-05 (drone.json, ±30 %) ...; the rest of the rotor beside one blade 5.52e-05
   0.111   14.1  55.0  2.95    35.24   11.959                  4.22     0.8777      40.2     4.5%    3.9%
  the load already there at the root, tension + thrust: 1094 rpm 0.1 %, 3070 rpm 0.6 %, 5315 rpm 1.7 %, 7768 rpm 3.6 %, 11912 rpm 8.4 %
  the flat blade's first modes at rest: flatwise 227 Hz, edgewise 899 Hz (no shear give: 932); w27-strikes' Rayleigh quotient on the tip-load shape, an upper bound: 276 and 1086
     7768 rpm:  272,  642,  1087 Hz;  5435 N/m, the tip 1.36 m along the shaft a metre in the disc
     124.1 mm        4914    4865       2.073e-03         8140    7336   1.90    5.19      1.47           0   133        320   0.36
  the beam's own check, a uniform Euler cantilever's first modes ...: 25.4 Hz for 25.4, 159.3 Hz for 159.4, 179.3 Hz for 179.3
    Timoshenko mid-span          : 5 µs 0.51 (1 mm), 10 µs 0.80 (-1 mm), 20 µs 0.86 (1 mm), 40 µs 0.91 (-1 mm), 60 µs 0.97 (-47 mm)
    Timoshenko the free end      : 5 µs 0.51 (4 mm), 10 µs 0.43 (10 mm), 20 µs 0.48 (16 mm), 40 µs 0.48 (21 mm), 60 µs 0.48 (24 mm)
   0.0894 N·s over the section's 13.1 µs: 16.4 N·m at an interior point, 65.6 at a free end, of the section's 37.2 at that rate)
  11 mm      87.0 mm      17.7    13.1  0.49
   5315  124.1 mm   69.1 |         0.76       1.05     1.31 |             1.06       1.07     1.17 |          1.41
   7768  118.4 mm   96.3 |         0.91       0.96     1.14 |             1.46       1.43     1.57 |          1.40
  this beam's root over the builder's: ×0.96 to ×1.06
   5315 11 mm    124.1 mm   69.1 rough   |    0.68    426    0.30 |  0.89    228 |  0.92   2752  1.30   2270  1.42   2752 | holds
   7768 11 mm    124.1 mm  101.0 rough   |    0.65    370    0.38 |  1.32   2654 |  1.37   2746  1.93   2282  2.10   2746 | the hit, 117 mm at 140 µs
  11912 11 mm     87.0 mm  108.5 line    |    0.97      0    0.29 |  0.80   1170 |  1.23   2554  1.35    344  1.90    376 | the root, 14 mm at 368 µs
     350          62.4       1.35       1.01  1.63         28.8                     18.4                17.7
  11 mm  : the root's spring over the beam's root ×0.87 to ×1.75, over or under 1 alike in 27 of 30; the hit over the beam's near ×0.69 to ×1.09, alike in 29 of 30; the beam's near over the plain jump ×0.44 to ×1.25
  a face : the root's spring over the beam's root ×0.79 to ×1.66, over or under 1 alike in 25 of 30; the beam's near over the plain jump ×1.01 to ×3.96
   7768 rpm, hit at 124.1 mm, rough: 117 mm at 140 µs, then 14 mm at 234 µs
   109.9 mm |            never    326 ( 28353) |      98 (  8520)     68 (  5953) |      35 (  3015) |      33 (  2862)
     7768 rpm 11 mm  : 1.43 1.46 root (note 1.68, A 1.49) | 0.91 1.39 root (note 1.12, A 1.12) | 0.48 1.09 root (note 1.28, A 0.93)
  the ruling's two bounds: over 3150 hits ... B changes what A alone breaks in 31:
     1094 rpm (the idle): the rotor holds  0.52 J; the spring takes it all at  72 N, the edge 14.6 mm back in 1.61 ms, the root at 0.35: the blade holds and stops its rotor
   5315 milling at 0.1 m/s  |      -      -      -      -      -      -   apex    |                   100 % |                40 % |  21 %,   0 %,  79 %
   7768 the hover           |   ROOT   ROOT   ROOT   ROOT   ROOT   ROOT   apex    |                   100 % |               100 % |  21 %,  79 %,   0 %
  ATrackStoneTakesAHoveringBladeAtItsRoot, 7768 rpm: 124.1 mm hit 1.435 root 1.455 root at 14.1 mm; 109.9 mm hit 0.909 root 1.386 root at 14.1 mm; 87.0 mm hit 0.475 root 1.093 root at 14.1 mm
```
