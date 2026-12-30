"""Hand numbers for w27-pilot-flight 1.9 and its stones: what breaks a blade (docs/reviews/w27-strikes.md).

It prints every number the note states and every literal the units' tests assert, from drone.json, surfaces.json and
physics_materials.json as they are, and from Bluejay 0.21.0's timing (the note's section 6 gives each source line):

  1. the blade's sections: strengths, bending diffusivities, its first modes;
  2. the reach law, M(x) = F * min(x, l(tau)), against a beam flown by hand (explicit finite differences);
  3. the strength at a strike's rate;
  4. each strike kind's contact time, reach and regime, and the moment the line's steady law puts on the root;
  5. the stones: what one does at each station and speed, held to what its speed imposes (w27_stone_beam.py flies the
     same stones against a beam), how often a grind meets one, what ten seconds leave of a blade;
  6. the wall: the elastic flap's limit, the passes at 10 m/s and the graze, what each takes from the rotor and gives the drone,
     against a blade flown into the wall by hand (--beam), the thrust left;
  7. a jam against the firmware's zero-cross timeout: the register, the wait, the rotor's turn from rest.

It flies nothing and is no part of the sim. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_strikes.py [--beam]     # --beam adds the long beam runs and the flown blade (about 2 min)
"""
import functools
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import air as A          # noqa: E402  drone.json's motor and props

SPEC = A.SPEC
SURF = json.loads((A.ROOT / "assets-src/surfaces.json").read_text(encoding="utf-8"))
MATS = json.loads((A.ROOT / "assets-src/physics_materials.json").read_text(encoding="utf-8"))
RPM = A.RPM
BL = {k: v["value"] for k, v in SPEC["props"]["blade"].items() if isinstance(v, dict) and "value" in v}
RADIUS = A.PROPS["diameter_m"] / 2
BLADES = A.PROPS["blades"]
XS, CHORD, THICK, FILL = BL["stations_r_over_r"], BL["chord_m"], BL["thickness_m"], BL["fill"]
N = len(XS)
SPAN = XS[1] - XS[0]                    # r/R a station
DX = SPAN * RADIUS                      # m a station
E, SIGMA_F, SIGMA_C, RHO, GC = (BL["flexural_modulus_pa"], BL["flexural_strength_pa"], BL["crush_strength_pa"],
                                BL["density_kg_m3"], BL["fracture_energy_j_per_m2"])
LIMIT = BL["proportional_limit"]
FORM = 0.7                              # A: ContactSpec.SectionForm
FLAP_HZ, SOUTHWELL = 150.0, 1.193       # A, P: ContactSpec.FlapFrequency, FlapSouthwell
POISSON = 0.35                          # A: glass-filled PA66's, inside the makers' 0.35-0.40 (new: ContactSpec.BladePoisson)
RATE_SLOPE = 0.11                       # P for PA6-GF30 conditioned (Pascu and Stefanoaea 2025), A for this blade: strength a decade
RATE_REFERENCE = 0.01 / 60              # P: ISO 178's 1 % a minute, the rate of the sheet's 205 MPa
FOLD_GROWTH = 4.0                       # A: the e-folds of a pulse buckle that fold a blade (new: ContactSpec.FoldGrowth)
RATE_CAP = 2.0                          # A: the fastest rate read, +97 % at 150 /s (Khapra et al. 2024)
KT, R_MOTOR, I0 = A.KT, A.R_MOTOR, A.I0
J_ROTOR = A.MOTOR["rotor_inertia_kg_m2"]["value"]
POLE_PAIRS = A.MOTOR["magnet_poles"]["value"] // 2
PARTICLE = SURF["constants"]["particle_density_kg_m3"]["value"]
MASONRY = MATS["materials"]["masonry"] if "materials" in MATS else MATS["masonry"]

AREA = [FILL[k] * CHORD[k] * THICK[k] for k in range(N)]
M_EDGE = [FORM * SIGMA_F * THICK[k] * CHORD[k] ** 2 / 6 for k in range(N)]
M_FLAT = [FORM * SIGMA_F * CHORD[k] * THICK[k] ** 2 / 6 for k in range(N)]
EI_EDGE = [FORM * E * THICK[k] * CHORD[k] ** 3 / 12 for k in range(N)]
EI_FLAT = [FORM * E * CHORD[k] * THICK[k] ** 3 / 12 for k in range(N)]
DIFF_EDGE = [math.sqrt(EI_EDGE[k] / (RHO * AREA[k])) for k in range(N)]     # a = sqrt(EI / rho A), m2/s
DIFF_FLAT = [math.sqrt(EI_FLAT[k] / (RHO * AREA[k])) for k in range(N)]
MASS = [RHO * AREA[k] * DX for k in range(N)]
COS, SIN = ([f(a) for a in BL["section_angle_rad"]] for f in (math.cos, math.sin))   # the sections' pitch: the chord line's from the disc
C_BAR = math.sqrt(E / RHO)
C_SHEAR = math.sqrt(E / (2 * (1 + POISSON)) / RHO)
STRAIN = SIGMA_F / E                    # the elastic line's strain at the break


def station(r):
    k = int((r / RADIUS - (XS[0] - SPAN / 2)) / SPAN)
    return max(0, min(N - 1, k))


WAVE_EDGE = [EI_EDGE[k] ** 0.375 * (RHO * AREA[k]) ** 0.125 for k in range(N)]   # a bending wave's moment grows as EI^3/8 (rho A)^1/8
WAVE_FLAT = [EI_FLAT[k] ** 0.375 * (RHO * AREA[k]) ** 0.125 for k in range(N)]


def reach(k, tau, edge, ks=None):
    """The arm a load of tau seconds at station ks can bend station k over, m: at the struck section sqrt(2 a tau / pi)
    (under the section's own shear crossing time, its depth over the shear wave's speed, the same impulse spread over that
    time), and inboard that times the sections' wave ratio (the taper: a bending wave's moment into a stiffer section)."""
    ks = k if ks is None else ks
    a = DIFF_EDGE[ks] if edge else DIFF_FLAT[ks]
    floor = (CHORD[ks] if edge else THICK[ks]) / C_SHEAR
    wave = WAVE_EDGE if edge else WAVE_FLAT
    return math.sqrt(2 * a / math.pi) * tau / math.sqrt(max(tau, floor)) * wave[k] / wave[ks]


def rate(tau):
    """The strengths' factor at a load of tau seconds: 1 + 0.11 a decade of strain rate over ISO 178's, 1 to 2."""
    if not tau < float("inf"):
        return 1.0
    return max(1.0, min(RATE_CAP, 1 + RATE_SLOPE * math.log10(STRAIN / tau / RATE_REFERENCE)))


def on_axes(k, ft, fa, rule="axes"):
    """A force's sizes along station k's chord and across it: ft along the blade's motion (a drag is negative), fa along the shaft (to the
    thrust's side positive), the chord line pitched with its leading edge to the thrust's side. line: model 140's, a section of no pitch."""
    return (abs(ft * COS[k] + fa * SIN[k]), abs(fa * COS[k] - ft * SIN[k])) if rule == "axes" else (abs(ft), abs(fa))


def joined(e, f, rule="axes"):
    """Two shares of a section's strength, edgewise and flatwise: the root of their squares (w27_pitch.py 4.1); model 140's larger."""
    return math.hypot(e, f) if rule == "axes" else max(e, f)


def breaks(tip, r_strike, ft, fa, tau, share=None, steady=False, rule="axes"):
    """PropStrikes.Breaks with the reach and the rate on the sections' own axes (w27-pitch 4.2): the first station inward of r_strike that the
    force ft along the motion and fa along the shaft bends past its strength; (station or -1, the largest share met). steady: model 132's
    law (the whole arm, the static strength)."""
    phi = 1.0 if steady else rate(tau)
    worst = 0.0
    ks = station(r_strike)
    for k in range(N - 1, -1, -1):
        x = XS[k] * RADIUS
        if not x < r_strike or not XS[k] < tip:
            continue
        chi = 1.0 if share is None else share[k]
        arm = r_strike - x
        arm_e = arm if steady else min(arm, reach(k, tau, True, ks))
        arm_f = arm if steady else min(arm, reach(k, tau, False, ks))
        fe, ff = on_axes(k, ft, fa, rule)
        s = joined(fe * arm_e / (M_EDGE[k] * phi * chi * chi), ff * arm_f / (M_FLAT[k] * phi * chi), rule) if chi > 0 else 0
        if s > 1:
            return k, s
        worst = max(worst, s)
    return -1, worst


def first_mode(ei, load_at=None):
    """Rayleigh's quotient on the static shape under a tip force: the cantilever's first frequency, Hz (non-rotating)."""
    root = (XS[0] - SPAN / 2) * RADIUS
    xs = [XS[k] * RADIUS for k in range(N)]
    tip = RADIUS
    slope, w, ws, prev = 0.0, 0.0, [], root
    for k in range(N):
        curv = (tip - xs[k]) / ei[k]
        step = xs[k] - prev
        w += slope * step + 0.5 * curv * step * step
        slope += curv * step
        ws.append(w)
        prev = xs[k]
    w_tip = w + slope * (tip - prev)
    return math.sqrt(w_tip / sum(MASS[k] * ws[k] ** 2 for k in range(N))) / (2 * math.pi), 1 / w_tip


def beam(ei, k_load, force, tau, seconds, dt):
    """The blade as 40 lumped masses on bending springs, clamped at its root, a force at station k_load for tau seconds:
    each station's peak bending moment over the run (explicit central differences)."""
    n = N
    w = [0.0] * (n + 2)          # w[0] the clamp, w[i + 1] station i
    v = [0.0] * (n + 2)
    peak = [0.0] * n
    inv = [0.0] + [1 / (MASS[k] * (0.5 if k == n - 1 else 1)) for k in range(n)]
    eis = [ei[0]] + list(ei)     # the clamp's spring is the root station's
    m = [0.0] * (n + 2)
    steps = int(seconds / dt)
    load = int(tau / dt)
    d2 = DX * DX
    for s in range(steps):
        m[0] = eis[0] * 2 * w[1] / d2
        for i in range(1, n):
            m[i] = eis[i] * (w[i - 1] - 2 * w[i] + w[i + 1]) / d2
        m[n] = 0.0
        m[n + 1] = 0.0
        for i in range(1, n + 1):
            f = -(m[i - 1] - 2 * m[i] + m[i + 1]) / DX
            if i == k_load + 1 and s < load:
                f += force
            v[i] += f * inv[i] * dt
        for i in range(1, n + 1):
            w[i] += v[i] * dt
        for k in range(n):
            a = abs(m[k + 1])
            if a > peak[k]:
                peak[k] = a
    return peak


def flown(rm, rpm, tip, tilt, mu, phi=1.65, dt=1e-7):
    """One blade flown into a wall: its stations as lumped masses in three dimensions on axial and bending springs, each section on
    its own pitch, clamped to a hub of the rest of the rotor's inertia that turns as the blade's root lets it. The wall (rm from the
    hub, sin β tilt to the disc) crushes the end's section at σ_c·φ at most, with friction μ; a section whose bending and thrust pass
    its strength × φ breaks there, and what is left flies on until the blade is past the wall. Returns the tip left (m), the push along
    the wall's normal and the friction's work (N·s, J), and the hub's speed over what it was."""
    pitch = BL["section_angle_rad"]
    n = sum(1 for x in XS if x * RADIUS < tip)
    m = [1.0, 1.0] + MASS[:n]
    x0 = [XS[0] * RADIUS - 2 * DX, XS[0] * RADIUS - DX] + [x * RADIUS for x in XS[:n]]
    hub = J_ROTOR - sum(m[i] * x0[i] ** 2 for i in range(2, n + 2))
    ea = [E * (AREA[0] if j < 2 else 0.5 * (AREA[j - 2] + AREA[j - 1])) for j in range(n + 1)]
    cs = [(math.cos(pitch[max(0, i - 2)]), math.sin(pitch[max(0, i - 2)])) for i in range(n + 2)]
    w0 = w = rpm / RPM
    half = math.acos(rm / tip)
    th, last, t, push, rub, crushed = -half, n + 1, 0.0, 0.0, 0.0, 0.0
    cb = math.sqrt(1 - tilt * tilt)                    # the wall's normal: (-cb, 0, tilt), through (rm, 0, 0); the axis is z
    p = [[x * math.cos(th), x * math.sin(th), 0.0] for x in x0]
    v = [[-x * w * math.sin(th), x * w * math.cos(th), 0.0] for x in x0]
    broke = ""
    while t < 2 * half / w0:
        f = [[0.0, 0.0, 0.0] for _ in range(last + 1)]
        c, s = math.cos(th), math.sin(th)
        dirs, lens, pull = [], [], []
        for j in range(last):                          # the segments' pull, lightly damped
            a, b = p[j], p[j + 1]
            d = (b[0] - a[0], b[1] - a[1], b[2] - a[2])
            ln = math.sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2])
            d = (d[0] / ln, d[1] / ln, d[2] / ln)
            va, vb = v[j], v[j + 1]
            rate_ = (vb[0] - va[0]) * d[0] + (vb[1] - va[1]) * d[1] + (vb[2] - va[2]) * d[2]
            g = ea[j] * (ln - DX) / DX + 0.02 * math.sqrt(ea[j] / DX * (m[j + 1] if j else 1e-4)) * rate_
            for q in range(3):
                f[j][q] += g * d[q]
                f[j + 1][q] -= g * d[q]
            dirs.append(d)
            lens.append(ln)
            pull.append(g)
        bend = [(0.0, 0.0, 0.0)] * (last + 1)
        worst, at = 0.0, -1
        for i in range(1, last):                       # each node's moment, on its section's own axes: e its chord, h across it
            a, b = dirs[i - 1], dirs[i]
            z = 2 / (1 + a[0] * b[0] + a[1] * b[1] + a[2] * b[2]) / DX
            k = ((a[1] * b[2] - a[2] * b[1]) * z, (a[2] * b[0] - a[0] * b[2]) * z, (a[0] * b[1] - a[1] * b[0]) * z)
            r = (a[0] + b[0], a[1] + b[1], a[2] + b[2])
            z = math.sqrt(r[0] * r[0] + r[1] * r[1] + r[2] * r[2])
            r = (r[0] / z, r[1] / z, r[2] / z)
            e = (-s * cs[i][0], c * cs[i][0], cs[i][1])
            z = e[0] * r[0] + e[1] * r[1] + e[2] * r[2]
            e = (e[0] - z * r[0], e[1] - z * r[1], e[2] - z * r[2])
            z = math.sqrt(e[0] * e[0] + e[1] * e[1] + e[2] * e[2])
            e = (e[0] / z, e[1] / z, e[2] / z)
            h = (r[1] * e[2] - r[2] * e[1], r[2] * e[0] - r[0] * e[2], r[0] * e[1] - r[1] * e[0])
            q = max(0, i - 2)
            mf = EI_FLAT[q] * (k[0] * e[0] + k[1] * e[1] + k[2] * e[2])
            me = EI_EDGE[q] * (k[0] * h[0] + k[1] * h[1] + k[2] * h[2])
            bend[i] = (e[0] * mf + h[0] * me, e[1] * mf + h[1] * me, e[2] * mf + h[2] * me)
            if i >= 2:
                share = joined(abs(me) / M_EDGE[q], abs(mf) / M_FLAT[q]) / phi + max(0.0, -pull[i]) / (AREA[q] * SIGMA_F * phi)
                if share > worst:
                    worst, at = share, q
        for j in range(last):                          # a segment's moments are held by a couple of forces at its ends
            a, b, d = bend[j], bend[j + 1], dirs[j]
            k = (b[0] - a[0], b[1] - a[1], b[2] - a[2])
            g = ((d[1] * k[2] - d[2] * k[1]) / lens[j], (d[2] * k[0] - d[0] * k[2]) / lens[j], (d[0] * k[1] - d[1] * k[0]) / lens[j])
            for q in range(3):
                f[j + 1][q] -= g[q]
                f[j][q] += g[q]
        for i in range(2, last + 1):                   # the wall: the end's section, and any station past it, on its side
            end = i == last
            x, z = p[i][0] + (dirs[-1][0] * DX / 2 if end else 0), p[i][2] + (dirs[-1][2] * DX / 2 if end else 0)
            deep = cb * (x - rm) - tilt * z - (crushed if end else 0)
            if deep <= 0:
                continue
            q = i - 2
            stiff, most = (2 * ea[last - 1] / DX, SIGMA_C * phi * AREA[q]) if end else (2e6, SIGMA_C * phi * CHORD[q] * 0.002)
            force = stiff * deep
            if force > most:
                if end:
                    crushed += deep - most / stiff
                force = most
            u = v[i]
            un = -cb * u[0] + tilt * u[2]
            slide = (u[0] + cb * un, u[1], u[2] - tilt * un)
            z = math.sqrt(slide[0] ** 2 + slide[1] ** 2 + slide[2] ** 2) or 1.0
            f[i][0] -= cb * force + slide[0] / z * mu * force
            f[i][1] -= slide[1] / z * mu * force
            f[i][2] += tilt * force - slide[2] / z * mu * force
            push += force * dt
            rub += mu * force * z * dt
        turn = p[0][0] * f[0][1] - p[0][1] * f[0][0] + p[1][0] * f[1][1] - p[1][1] * f[1][0]
        for i in range(2, last + 1):
            for q in range(3):
                v[i][q] += f[i][q] / m[i] * dt
                p[i][q] += v[i][q] * dt
        w += turn / hub * dt
        th += w * dt
        for i in range(2):
            p[i] = [x0[i] * math.cos(th), x0[i] * math.sin(th), 0.0]
            v[i] = [-x0[i] * w * math.sin(th), x0[i] * w * math.cos(th), 0.0]
        t += dt
        if worst > 1:
            broke += f" {XS[at] * RADIUS * 1e3:.0f} mm at {t * 1e6:.0f} µs"
            last, crushed = at + 1, 0.0
            if last < 3:
                return XS[at] * RADIUS, push, rub, w / w0, broke
        elif crushed > DX:
            last, crushed = last - 1, 0.0
    return x0[last] + DX / 2 - crushed, push, rub, w / w0, broke or " whole"


def sections():
    print("1. The blade's sections (drone.json's props.blade; D unless marked)")
    print(f"  {BLADES} blades, R {RADIUS * 1e3:.1f} mm, {N} stations of {DX * 1e3:.3f} mm; E {E / 1e9:.1f} GPa, σ_f {SIGMA_F / 1e6:.0f} MPa, "
          f"σ_c {SIGMA_C / 1e6:.0f} MPa, ρ {RHO:.0f} kg/m³ (P: BASF Ultramid A3WG6, conditioned); the section's form {FORM} (A)")
    print(f"  the bar wave √(E/ρ) {C_BAR:.0f} m/s; the shear wave √(G/ρ) {C_SHEAR:.0f} m/s at ν {POISSON} (A); the strain at the break σ_f/E {STRAIN * 100:.2f} %")
    print(f"  {'r/R':>6} {'r mm':>6} {'c mm':>6} {'t mm':>5} {'A mm²':>6} {'M_e N·m':>8} {'M_f N·m':>8} {'a_e m²/s':>9} {'a_f m²/s':>9} {'c/c_s µs':>9}")
    for k in (0, 5, 12, 17, 22, 26, 30, 32, 34, 35, 36, 37, 38, 39):
        print(f"  {XS[k]:6.3f} {XS[k] * RADIUS * 1e3:6.1f} {CHORD[k] * 1e3:6.2f} {THICK[k] * 1e3:5.2f} {AREA[k] * 1e6:6.2f} {M_EDGE[k]:8.2f} "
              f"{M_FLAT[k]:8.3f} {DIFF_EDGE[k]:9.2f} {DIFF_FLAT[k]:9.3f} {CHORD[k] / C_SHEAR * 1e6:9.1f}")
    fe, ke = first_mode(EI_EDGE)
    ff, kf = first_mode(EI_FLAT)
    print(f"  one blade {sum(MASS) * 1e3:.2f} g; first modes at rest (Rayleigh on the tip-load shape): flatwise {ff:.0f} Hz "
          f"(ContactSpec.FlapFrequency {FLAP_HZ:.0f}, A), edgewise {fe:.0f} Hz; periods {1e3 / ff:.1f} and {1e3 / fe:.2f} ms")
    print(f"  the tip's static stiffness: flatwise {kf:.0f} N/m, edgewise {ke:.0f} N/m")
    return fe, ff


def reach_law(long_runs):
    print("\n2. The reach: a load of τ seconds bends a section over the arm min(x, ℓ), ℓ = √(2aτ/π)·Z/Z_s (D: the free end's impulse,")
    print("   M = P·√(2a/(πt))·sin(x²/4at) on a uniform beam; Z = EI^⅜·(ρA)^⅛, a bending wave's moment into a stiffer section, s the")
    print("   struck one); under the section's shear crossing time c/c_s, ℓ = √(2a/π)·τ/√(c/c_s)·Z/Z_s")
    print(f"  {'τ':>9} {'ℓ_e at 0.90 R':>14} {'ℓ_e at 0.50 R':>14} {'ℓ_f at 0.90 R':>14} {'ℓ_f at 0.50 R':>14} {'rate φ':>7}")
    for tau in (5e-6, 10e-6, 30e-6, 100e-6, 300e-6, 1e-3, 3e-3, 10e-3):
        print(f"  {tau * 1e6:7.0f} µs {reach(35, tau, True) * 1e3:11.1f} mm {reach(17, tau, True) * 1e3:11.1f} mm "
              f"{reach(35, tau, False) * 1e3:11.1f} mm {reach(17, tau, False) * 1e3:11.1f} mm {rate(tau):7.2f}")
    arm = (XS[35] - XS[0]) * RADIUS
    print(f"  the reach meets the root from 0.90 R ({arm * 1e3:.0f} mm) at τ = πL²/2a: edgewise {math.pi * arm * arm / (2 * DIFF_EDGE[10]) * 1e3:.2f} ms, "
          f"flatwise {math.pi * arm * arm / (2 * DIFF_FLAT[10]) * 1e3:.1f} ms (a at 0.34 R)")
    print(f"  the law alone for 5 µs, under the section's {CHORD[35] / C_SHEAR * 1e6:.1f} µs crossing, 100 N edgewise at 0.90 R, N·m: "
          + ", ".join(f"{(XS[35] - XS[k]) * RADIUS * 1e3:.0f} mm {100.0 * min((XS[35] - XS[k]) * RADIUS, reach(k, 5e-6, True, 35)):.2f}" for k in (33, 31, 28, 24, 17, 10, 0)))
    print("  the beam by hand (40 masses, clamped root, 100 N at 0.90 R): each station's peak moment, the beam's over the law's, N·m")
    runs = [(True, 30e-6, 0.4e-3, 0.05e-6), (True, 100e-6, 0.8e-3, 0.05e-6), (False, 100e-6, 1.5e-3, 0.2e-6)]
    if long_runs:
        runs += [(True, 300e-6, 2.0e-3, 0.05e-6), (True, 1e-3, 3.0e-3, 0.05e-6), (False, 1e-3, 8.0e-3, 0.2e-6)]
    for edge, tau, seconds, dt in runs:
        peak = beam(EI_EDGE if edge else EI_FLAT, 35, 100.0, tau, seconds, dt)
        cells = []
        worst = least = 1.0
        for k in (33, 31, 28, 24, 17, 10, 0):
            x = (XS[35] - XS[k]) * RADIUS
            law = 100.0 * min(x, reach(k, tau, edge, 35))
            cells.append(f"{x * 1e3:.0f} mm {peak[k]:.2f}/{law:.2f}")
            worst, least = max(worst, peak[k] / law), min(least, peak[k] / law)
        print(f"    {'edgewise' if edge else 'flatwise'}, τ {tau * 1e6:5.0f} µs: " + ", ".join(cells) + f"; the beam over the law ×{least:.2f} to ×{worst:.2f}")


def kinds():
    print("\n4. Each strike kind's time, reach and regime at the hover's 7,768 rpm (the line's steady law beside it)")
    w = 7768 / RPM
    rows = []
    k = 35
    u = w * XS[k] * RADIUS
    # a stone's crush at the sheet's strength, for its push on a blade that does not give (section 5 holds its bending to less)
    rows.append(("a 3.5 mm stone (0.06 g)", SIGMA_C * THICK[k] * 0.0035, stone_push(k, 0.0035, u)[2], True))
    rows.append(("an 11 mm stone (1.85 g)", SIGMA_C * THICK[k] * 0.011, stone_push(k, 0.011, u)[2], True))
    rows.append(("a crown twig, 7.5 mm", None, 0.0075 / u, True))
    rows.append(("a stalk or stem, 4 mm", None, 0.004 / u, True))
    rows.append(("a rod or wire inside the rim, 6 mm", SIGMA_C * THICK[k] * 0.006, CHORD[k] / u, True))
    rows.append(("a branch or pole inside the rim, 30 mm", SIGMA_C * THICK[k] * 0.030, CHORD[k] / u, True))
    alpha = math.acos(120.0 / 127.0)
    rows.append(("a wall or slab past the tip, 7 mm in", SIGMA_C * AREA[station(0.120)], alpha / w, True))
    rows.append(("soil carved, 20 mm deep", None, 2 * math.acos(107.0 / 127.0) / w, True))
    quarter = lambda rpm: math.pi / (2 * math.sqrt((2 * math.pi * FLAP_HZ) ** 2 + (SOUTHWELL - 1) * (rpm / RPM) ** 2))   # π/(2·√(k_f/m_tip))
    rows.append(("the slap over a pitched face", None, quarter(7768), False))
    rows.append(("a blade at rest, a held blade's plough", None, float("inf"), True))
    arm = (XS[k] - XS[0]) * RADIUS
    print(f"  {'kind':<40} {'τ':>9} {'ℓ mm':>7} {'φ':>5} {'regime':<34} {'the root: steady, with the reach':>32}")
    for name, force, tau, edge in rows:
        l = reach(k, tau, edge) if tau < 1 else float("inf")
        lroot = reach(0, tau, edge, k) if tau < 1 else float("inf")
        depth = CHORD[k] if edge else THICK[k]
        regime = "local: a nick or a chip at the edge" if l < depth else "partial: the moment peaks ℓ inboard" if l < arm else "steady: the whole arm"
        root = "" if force is None else f"{force * arm:6.1f}, {force * rate(tau) * min(arm, lroot):6.1f} of {M_EDGE[0] * rate(tau):5.1f} N·m"
        ts = "held" if tau > 1 else f"{tau * 1e6:6.{0 if tau >= 10e-6 else 1}f} µs" if tau < 1e-3 else f"{tau * 1e3:6.2f} ms"
        ls = "all" if l > 1 else f"{l * 1e3:7.1f}"
        print(f"  {name:<40} {ts:>9} {ls:>7} {rate(tau):5.2f} {regime:<34} {root:>32}")
    # The slap acts at the tip, from which the taper widens every reach: the least reach over the arm, from any tip a break leaves.
    least = min(reach(j, quarter(14000), False, s) / ((XS[s] - XS[j]) * RADIUS) for s in range(1, N) for j in range(s))
    print(f"  the slap's quarter flap period, {quarter(7768) * 1e6:.0f} µs at 7,768 rpm and {quarter(14000) * 1e6:.0f} at 14,000, reaches the root from any tip: ×{least:.2f} of the arm at the least, so only φ acts on it")
    import blade_sheet3 as B   # its section 5: the lead disc at full duty, its rim 1 mm in a hard face (FloorTests)
    full = 1321.0              # rad/s, that section's full duty
    print(f"  that slap at 1,321 rad/s (φ {rate(quarter(full * RPM)):.3f}), over the most loaded station's strength at its rate (held at the sheet's in brackets): "
          + ", ".join(f"{x}° {breaks(1.0, RADIUS, 0, B.slap_force(x, full), quarter(full * RPM))[1]:.3f} ({B.slap(x, full):.3f})" for x in (1, 2, 5, 15)))


GIVE = [math.sqrt(EI_EDGE[k] * RHO * AREA[k]) for k in range(N)]                 # a section struck at u is bent by u*sqrt(EI rho A) at most
GIVE_FLAT = [math.sqrt(EI_FLAT[k] * RHO * AREA[k]) for k in range(N)]           # and across its chord by its own
RECOIL = [RHO * AREA[k] * math.sqrt(2 * math.pi * DIFF_EDGE[k]) for k in range(N)]   # and gives at v = F*sqrt(t)/(rho A*sqrt(2 pi a))
GRADES = ((0.88, "the weakest"), (0.95, "1 sigma weak"), (1.0, "the mean"), (1.05, "1 sigma strong"))   # A: ContactSpec.StrengthSigma, StrengthBound


def stone_push(k, w_stone, u, f=1.0):
    """The rigid blade's push by station k's leading edge at u: mass, force, time, bounce or crush, the crush force."""
    ms = PARTICLE * math.pi * w_stone ** 3 / 6
    crush0 = SIGMA_C * f * THICK[k] * w_stone
    crush = crush0 * rate(max(ms * u / crush0, CHORD[k] / C_SHEAR))
    elastic = u * math.sqrt(E * w_stone * ms)
    if elastic < crush:
        return ms, elastic, math.pi * math.sqrt(ms / (E * w_stone)), True, crush, crush0
    return ms, crush, ms * u / crush, False, crush, crush0


def stone_bends(r, u, ms, force, tau, f=1.0, tip=1.0, chi=1.0):
    """The stone's bending on a whole blade, inward of a hit at r: PropStrikes.Breaks held to what the stone's speed imposes on each of a
    station's axes, u·cos θ along its chord and u·sin θ across it (w27-pitch 4.4), on a blade worn to chi of its chord all along (edgewise its
    EI falls as chi cubed and its strength as chi squared, flatwise both as chi, its ρA as chi). (the first station past its
    strength or -1, its share, or the largest met; that bound's name, the edgewise one's)."""
    ks = station(r)
    phi = rate(tau) * f
    worst, by = 0.0, "force"
    for k in range(ks, -1, -1):
        x = XS[k] * RADIUS
        if not x < r or not XS[k] < tip:
            continue
        push, speed = force * COS[k] * min(r - x, reach(k, tau, True, ks)), u * COS[k] * GIVE[ks] * chi ** 2 * WAVE_EDGE[k] / WAVE_EDGE[ks]
        across = min(force * SIN[k] * min(r - x, reach(k, tau, False, ks)), u * SIN[k] * GIVE_FLAT[ks] * chi * WAVE_FLAT[k] / WAVE_FLAT[ks])
        share = math.hypot(min(push, speed) / (M_EDGE[k] * phi * chi ** 2), across / (M_FLAT[k] * phi * chi))
        if share > 1:
            return k, share, "speed" if speed < push else "force"
        if share > worst:
            worst, by = share, "speed" if speed < push else "force"
    return -1, worst, by


def nick(k, ms, u, crush, bounce, chi=1.0):
    """The crush's depth until the edge, giving way, and the stone share a speed; and a rigid blade's, m."""
    if bounce:
        return 0.0, 0.0
    recoil = RECOIL[k] * chi ** 1.5
    half = 0.5 * ms / recoil
    root = math.sqrt(half * half + ms * u / crush) - half
    t = root * root
    return crush * t * (0.5 * t / ms + root / (3 * recoil)), 0.5 * ms * u * u / crush


def meet(r, u, w_stone, f=1.0, chi=1.0):
    """PropStrikes.Meet on a whole blade of strength f: (station broken or -1, share, bound, nick, rigid nick, force, time, bounce)."""
    k = station(r)
    ms, force, tau, bounce, crush, _ = stone_push(k, w_stone, u, f)
    broke, share, by = stone_bends(r, u, ms, force, tau, f, chi=chi)
    deep, rigid = nick(k, ms, u, crush, bounce, chi)
    return broke, share, by, deep, rigid, force, tau, bounce


def segment(r, x):
    """The part of a circle r past a chord x from its centre, m2 (PropStrikes.Segment)."""
    return 0.0 if r <= x else r * r * math.acos(x / r) - x * math.sqrt(r * r - x * x)


@functools.cache
def grind(rm, w_stone, rpm, f):
    """Over every place a hit can sit in a disc whose face is rm from the hub, by the segment's area each 0.05 mm: the share that break a whole
    blade of strength f, and the mean nick of the rest (m, and over the chord)."""
    cut = deep = lost = 0.0
    steps = round((RADIUS - rm) / 5e-5)
    for i in range(steps):
        inner, outer = rm + (RADIUS - rm) * i / steps, rm + (RADIUS - rm) * (i + 1) / steps
        r, weight = 0.5 * (inner + outer), segment(outer, rm) - segment(inner, rm)
        hit = meet(r, rpm / RPM * r, w_stone, f)
        if hit[0] >= 0:
            cut += weight
        else:
            deep += weight * hit[3]
            lost += weight * hit[3] / CHORD[station(r)]
    total = segment(RADIUS, rm)
    held = total - cut or math.nan      # every hit breaks a weak blade at the hover's speed on some soils
    return cut / total, deep / held, lost / held


def stones():
    print("\n5. The stones (surfaces.json: stone_fraction, stone_diameter_m; quartz 2,650 kg/m³)")
    speeds = [(3070, "milling at 0.3 m/s"), (5315, "milling at 0.1 m/s"), (7768, "the hover"), (11912, "full throttle")]
    unit = [GIVE[k] / (M_EDGE[k] * rate(50e-6)) for k in range(N)]
    print("  the most its speed imposes: the moment u·√(EI·ρA) at the struck section, carried inboard by the taper's Z")
    print(f"  it reaches the blade's mean strength (φ at 50 µs) at {1 / max(unit):.1f}–{1 / min(unit):.1f} m/s, whatever the section")
    for w_stone in (0.0035, 0.011):
        ms = PARTICLE * math.pi * w_stone ** 3 / 6
        print(f"  a {w_stone * 1e3:.1f} mm stone, {ms * 1e3:.3f} g, met 1 mm outboard of a station's middle, on a blade of mean strength:")
        print(f"    {'rpm':>6} {'r/R':>6} {'r mm':>6} {'u m/s':>6} {'F N':>6} {'τ µs':>6} {'model 132: steady':>20} {'model 133: the reach':>22} "
              f"{'as built: its speed too':>34} {'nick mm':>8} {'rigid mm':>9}")
        for rpm, label in speeds:
            omega = rpm / RPM
            for k in (39, 38, 37, 36, 34, 30, 22):
                r = XS[k] * RADIUS + 0.001
                u = omega * r
                broke, share, by, deep, rigid, force, tau, bounce = meet(r, u, w_stone)
                crush0 = stone_push(k, w_stone, u)[5]
                old, old_share = breaks(1.0, r, -(force if bounce else crush0), 0, tau, steady=True)
                mid, mid_share = breaks(1.0, r, -force, 0, tau)
                say = lambda j, sh: f"breaks at {XS[j] * RADIUS * 1e3:5.1f}" if j >= 0 else f"holds, {sh:4.2f}"
                print(f"    {rpm:6d} {XS[k]:6.3f} {r * 1e3:6.1f} {u:6.1f} {force:6.0f} {tau * 1e6:6.1f} {say(old, old_share):>20} {say(mid, mid_share):>22} "
                      f"{say(broke, share) + f' ({share:4.2f}, the ' + by + chr(39) + 's)':>34} {deep * 1e3:8.3f} {rigid * 1e3:9.3f}")
    print("  the slow hit of 1.9a's review (it bounced off model 126's blade), an 11 mm stone at 21.6 m/s: " + "; ".join(
        f"at {r * 1e3:.0f} mm model 133 " + (f"breaks at {XS[j] * RADIUS * 1e3:.1f}" if j >= 0 else f"holds, {sh:.2f}") + f", as built {meet(r, 21.6, 0.011)[1]:.2f} of the strength, {'bouncing off' if meet(r, 21.6, 0.011)[7] else 'crushing'} the edge"
        for r in (0.045, 0.055, 0.065) for j, sh in [breaks(1.0, r, *(lambda p: (-p[1], 0, p[2]))(stone_push(station(r), 0.011, 21.6)))]))
    print("  the speed a blade breaks at where the stone hits it (m/s, the least u that breaks a station within 10 mm), and the rotor's there (rpm):")
    for w_stone in (0.0035, 0.011):
        for f, label in GRADES:
            cells = []
            for k in (39, 38, 36, 34, 30, 22):
                r = XS[k] * RADIUS + 0.001
                least = next((u for u in (0.5 * i for i in range(20, 401)) if (lambda j: j >= 0 and r - XS[j] * RADIUS < 0.010)(meet(r, u, w_stone, f)[0])), None)
                cells.append(f"{r * 1e3:.0f} mm " + ("none under 200" if least is None else f"{least:.1f} ({least / r * RPM:.0f})"))
            print(f"    {w_stone * 1e3:4.1f} mm, strength {f:.2f} ({label}): " + ", ".join(cells))

    print("  that speed for an 11 mm stone across a station, 1.3 mm inboard of its middle to 1.3 mm outboard (the struck station is judged on the force's short")
    print("  arm, F·(r − x), so the speed's limit first acts one station inboard): " + "; ".join(
        f"station {k}, {XS[k] * RADIUS * 1e3:.1f} mm: {min(across):.1f}–{max(across):.1f} m/s" for k in (38, 36, 34, 30) for across in [[
            next(u for u in (0.5 * i for i in range(20, 801)) if meet(XS[k] * RADIUS + off / 1e3, u, 0.011)[0] >= 0) for off in (-1.3, -1.0, -0.5, -0.1, 0.1, 0.5, 1.0, 1.3)]]))

    print("  how far inboard of a hit a stone can break the blade, every millimetre from 14.6 to 126.6 mm, every 250 rpm, strengths 0.88, 1 and 1.12:")
    for w_stone in (0.0035, 0.011):
        for top, label in ((7768, "to the hover's speed"), (11912, "to full throttle's")):
            far = [(0.0, 0.0, 0, 0.0, 0.0)] * 2
            for f in (0.88, 1.0, 1.12):
                for mm in range(14, 127):
                    r = (mm + 0.6) / 1e3
                    for rpm in range(500, top + 1, 250):
                        hit = meet(r, rpm / RPM * r, w_stone, f)
                        old = breaks(1.0, r, -hit[5] / f, 0, hit[6])
                        for i, (j, sh) in enumerate((hit[:2], old)):
                            if j >= 0 and r - XS[j] * RADIUS > far[i][0]:
                                far[i] = (r - XS[j] * RADIUS, r, rpm, f, sh)
            print(f"    {w_stone * 1e3:4.1f} mm {label:<22}" + "; ".join(
                f"{name} {d * 1e3:.1f} mm (at {r * 1e3:.1f} mm, {rpm} rpm, strength {f:.2f}, {sh:.2f} of it)" for name, (d, r, rpm, f, sh) in zip(("as built", "model 133"), far)))

    print("  a blade worn to 0.9 of its chord all along, an 11 mm stone (its limit and its strength fall alike, so its share does not; the edge gives sooner): " + "; ".join(
        f"at {r * 1e3:.1f} mm, {rpm} rpm, strength {f:.2f}, " + (lambda a: f"{'breaks at ' + format(XS[a[0]] * RADIUS * 1e3, '.1f') + ' mm' if a[0] >= 0 else 'holds'}, {a[1]:.2f}, nick {a[3] * 1e3:.3f} mm")(
            meet(r, rpm / RPM * r, 0.011, f, 0.9))
        for r, rpm, f in ((XS[36] * RADIUS + 0.001, 5315, 1.0), (XS[36] * RADIUS + 0.001, 7768, 1.0), (0.0726, 9250, 0.88))))

    # How often: the soil the disc's sink brings in a second, grown by a stone, over a stone's volume.
    depth, sink = 0.020, 0.10
    rm = RADIUS - depth
    print(f"  a rotor milling {depth * 1e3:.0f} mm deep, fed at {sink:.2f} and 0.30 m/s (the groove's sink, w27-grinding 2.2), a hit's place by the segment's area, every 0.05 mm:")
    print(f"    {'soil':<13} {'stones':>14} {'met a second':>13} {'a blade':>8} {'first met':>10} {'hits that break a blade at 5,315 rpm: weakest / mean / +1σ':>60} "
          f"{'at 7,768':>24} {'mean nick mm':>13} {'chord gone in 10 s':>19} {'half of it at 0.10, 0.30 m/s':>30}")
    for name in ("dry_crust", "meadow_sod", "tilled", "burnt_field", "weeds", "belt_bare", "belt_straw", "dirt_track", "yard_litter", "crater_spoil", "rubble"):
        row = SURF["surfaces"][name]
        row = row.get("dry", row)
        frac, w_stone = row["stone_fraction"]["value"], row["stone_diameter_m"]["value"]
        swept = 0.0
        for k in range(N):
            hi, lo = (XS[k] + SPAN / 2) * RADIUS, (XS[k] - SPAN / 2) * RADIUS
            if hi <= rm:
                continue
            dxk = 2 * (math.sqrt(hi * hi - rm * rm) - math.sqrt(max(lo * lo - rm * rm, 0)))
            theta = BL["section_angle_rad"][k]
            swept += (CHORD[k] * math.sin(theta) + THICK[k] * math.cos(theta) + w_stone) * dxk
        per_s = frac * swept * sink / (math.pi * w_stone ** 3 / 6)
        if w_stone >= 0.03:
            print(f"    {name:<13} {frac * 100:4.1f} % {w_stone * 1e3:4.1f} mm {per_s:13.1f} {per_s / BLADES:8.1f} {1e3 / per_s:7.0f} ms   the first pass: a hard face")
            continue
        slow, fast = [grind(rm, w_stone, 5315, f)[0] for f in (0.88, 1.0, 1.05)], [grind(rm, w_stone, 7768, f)[0] for f in (0.88, 1.0, 1.05)]
        _, deep, lost = grind(rm, w_stone, 5315, 1.0)
        wear = per_s / BLADES * (w_stone / depth) * lost      # the immersed span's chord share gone a second
        print(f"    {name:<13} {frac * 100:4.1f} % {w_stone * 1e3:4.1f} mm {per_s:13.1f} {per_s / BLADES:8.1f} {1e3 / per_s:7.0f} ms "
              f"{' / '.join(f'{x * 100:.1f} %' for x in slow):>60} {' / '.join(f'{x * 100:.1f} %' for x in fast):>24} {deep * 1e3:13.3f} {wear * 1000:17.1f} % "
              f"{0.5 / wear:14.0f} s, {0.5 / wear / 3:8.0f} s")
    print("    the motor's limits beside it (w27-grinding 5.2, D): at 0.1 m/s a coil shorts at 77–85 s, at 0.3 m/s at 16–17 s,")
    print("    at 0.1 m/s under full command at 2.0–2.2 s; the sand wears a tip station off in 36–103 s (its 2.3)")


SIDES = ((1.0, "the thrust's side"), (-1.0, "the other"))    # where a hard face's normal leans


def flap_break():
    """The least force along the shaft at the tip, held, that breaks a station, N."""
    return min(1 / ((RADIUS - XS[k] * RADIUS) * joined(SIN[k] / M_EDGE[k], COS[k] / M_FLAT[k])) for k in range(N - 1))


def wall(ff1, long_runs):
    print("\n6. The wall (physics_materials.json's masonry, μ_k {:.2f}; a level disc, the face nearly edge-on)".format(MASONRY["friction_kinetic"]))
    mu = MASONRY["friction_kinetic"]
    blade_inertia = sum(MASS[k] * (XS[k] * RADIUS) ** 2 for k in range(N))
    print(f"  one blade's flap inertia {blade_inertia:.3e} kg·m² (drone.json's note: 2.48e-5)")
    print(f"  {'rpm':>6} {'k_f N/m':>8} {'F at the limit N':>17} {'F at the break N':>17} {'flap at the limit mm':>21} {'at the break mm':>16}")
    for rpm in (4516, 7300, 7768, 11912):
        w = rpm / RPM
        kb = blade_inertia * ((2 * math.pi * FLAP_HZ) ** 2 + (SOUTHWELL - 1) * w * w)
        kf = kb / RADIUS ** 2
        f_break = flap_break()
        f_limit = LIMIT * f_break
        print(f"  {rpm:6d} {kf:8.0f} {f_limit:17.1f} {f_break:17.1f} {f_limit / kf * 1e3:21.1f} {f_break / kf * 1e3:16.1f}")
    w = 7768 / RPM
    kf = blade_inertia * ((2 * math.pi * FLAP_HZ) ** 2 + (SOUTHWELL - 1) * w * w) / RADIUS ** 2
    f_break = flap_break()
    print("  so the blade bends over a face only while k_f·p/sin β stays under the break's force: the deepest bite p it can clear, mm:")
    print("    sin β " + "  ".join(f"{s:5.2f}" for s in (0.05, 0.07, 0.2, 0.5, 1.0)))
    print("    p mm  " + "  ".join(f"{f_break / kf * s * 1e3:5.1f}" for s in (0.05, 0.07, 0.2, 0.5, 1.0)))

    def wound(rm, phi):
        """The most bending energy a blade holds under a drag at rm: ½·F²·Σ x²·dx·(cos²θ/EI_e + sin²θ/EI_f) at the F that breaks its first station, J."""
        inner = [k for k in range(N) if XS[k] * RADIUS < rm]
        most = min((phi / ((rm - XS[k] * RADIUS) * joined(COS[k] / M_EDGE[k], SIN[k] / M_FLAT[k])) for k in inner), default=0.0)
        return 0.5 * most ** 2 * sum((rm - XS[k] * RADIUS) ** 2 * DX * (COS[k] ** 2 / EI_EDGE[k] + SIN[k] ** 2 / EI_FLAT[k]) for k in inner)

    def shortening(rm):
        """A blade's shortening under 1 N along its span at rm: Σ dx/EA from its root out, m/N."""
        return sum(max(0.0, min((XS[k] + SPAN / 2) * RADIUS, rm) - (XS[k] - SPAN / 2) * RADIUS) / (E * AREA[k]) for k in range(N))

    def crush_pass(tip, rm, omega, tilt, energy, side=1.0):
        """One blade's pass at a face rm from the hub: the crush back to it, its friction on the section under crush, the
        break the face's force makes first, its normal leaning to the thrust's side (side 1) or the other (-1); (new tip r/R, work J, mode,
        the force N, the face's push N·s, ..., the break step's share of the strength, the bow's growth G)."""
        rtip = tip * RADIUS
        alpha = math.acos(rm / rtip)
        tau = alpha / omega
        phi = rate(tau)
        km = station(rm)
        force = SIGMA_C * phi * AREA[km]
        # A shallow bite: the blade shortens by it, F·Σ dx/EA, under less than its section's crush, and rides over the face whole.
        slope = math.sqrt(1 - tilt * tilt)
        bite = rtip - rm
        rides = bite / shortening(rm) / slope < force
        force = min(force, bite / shortening(rm) / slope)
        # The fold: the face's push along the span, less the blade's own tension past the face, buckles it flatwise within the
        # pass once its impulse (the force rising from the tip: half) passes FOLD_GROWTH e-folds, P·τ/2 over 2·√(EI·ρA); the
        # force and the time then stop where the fold comes, at √(FOLD_GROWTH / growth) of the pass.
        tension = omega * omega * sum(MASS[k] * XS[k] * RADIUS for k in range(km, N) if XS[k] < tip)
        push = force * slope - tension
        growth = push * tau / (4 * math.sqrt(EI_FLAT[km] * RHO * AREA[km])) if push > 0 else 0.0
        part = math.sqrt(FOLD_GROWTH / growth) if growth > FOLD_GROWTH else 1.0
        k_brk, share = breaks(tip, rm, -mu * force * part, side * force * part * tilt, tau * part)
        crush = fric = 0.0
        for k in range(km, N):
            lo, hi = max((XS[k] - SPAN / 2) * RADIUS, rm), min((XS[k] + SPAN / 2) * RADIUS, rtip)
            if hi <= lo:
                continue
            crush += SIGMA_C * phi * AREA[k] * (hi - lo)
            fric += mu * SIGMA_C * phi * AREA[k] * 0.5 * (lo + hi) * (math.acos(rm / hi) - math.acos(rm / lo))
        fric_line = mu * force * rtip * alpha
        turned = sum(SIGMA_C * phi * AREA[k] * (math.acos(rm / min((XS[k] + SPAN / 2) * RADIUS, rtip)) - math.acos(rm / max((XS[k] - SPAN / 2) * RADIUS, rm)))
                     for k in range(km, N) if min((XS[k] + SPAN / 2) * RADIUS, rtip) > max((XS[k] - SPAN / 2) * RADIUS, rm))
        kb, mode = k_brk, "break"
        if k_brk < 0 and part < 1:
            half = math.pi * math.sqrt(2 * EI_FLAT[km] / (push * part))
            kb, mode = km, "fold"
            while XS[kb] * RADIUS >= rm - half and kb > 0:
                kb -= 1
            # Folded it holds no more than the force it reached: a push whose whole work over the bite falls short of the fracture's bows it.
            rides = force * slope * bite * (1 - (1 - part) ** 3) / 3 < GC * AREA[kb]
        if k_brk < 0 and rides:
            given = min(force * part * (2 - part) * tau, wound(rm, rate(tau * part)) / (mu * omega * rm))
            work, new, mode = mu * given * omega * rm, tip, "ride"
        elif kb < 0:
            given, work, new, mode = turned / omega, crush + fric, rm / RADIUS, "crush"
        else:
            # Until it lets go the blade's end rubs along the face: the push of a force that rises in time (½·F·t; a section that fails
            # at a share of its force had it that much sooner), its friction paid by the rotor, up to what winds the blade up to its strength.
            until = part / (share if k_brk >= 0 else 1.0)
            given = 0.5 * force * until * until * tau
            given = min(given, wound(rm, rate(tau * part)) / (mu * omega * rm))
            work, new = GC * AREA[kb] + mu * given * omega * rm, XS[kb]
        if work > energy:
            return tip if mode == "ride" else tip - energy / (crush + fric) * (tip - rm / RADIUS), energy, "jam", force * part, given * energy / work, tau, fric_line, crush + fric, share, growth
        return new, work, mode, force * part, given, tau, fric_line, crush + fric, share, growth

    def thrust(tips):
        whole = sum(CHORD[k] * XS[k] ** 2 for k in range(N))
        return sum(sum(CHORD[k] * XS[k] ** 2 for k in range(N) if XS[k] < t) for t in tips) / (len(tips) * whole)

    print("  10 m/s into masonry at 7,300 rpm, sin β 0.07, the faces fb --strike-one wall 10 1 logs on the line (M), blade after blade:")
    omega = 7300 / RPM
    for side, label in SIDES:
        tips = [1.0] * BLADES
        energy = 0.5 * J_ROTOR * omega * omega
        print(f"    the face's normal to {label}; the rotor holds {energy:.1f} J; {'pass':>4} {'face mm':>8} {'from mm':>8} {'τ ms':>6} {'G':>6} {'F N':>6} {'':>6} {'tip after mm':>13} {'work J':>7} {'push N·s':>9} {'of its strength':>16} {'the crush alone J':>18} {'thrust left':>12}   model 135's tip (M)")
        line = (125.6, 125.6, 125.6, 122.7, 122.7)
        for i, rm in enumerate((0.1199, 0.0917, 0.0643, 0.0386, 0.0154)):
            b = i % BLADES
            if rm >= tips[b] * RADIUS:
                print(f"    {'':>20} {i + 1:4d} {rm * 1e3:8.1f} {tips[b] * RADIUS * 1e3:8.1f}   clears it")
                continue
            was = tips[b]
            new, work, mode, force, given, tau, fric_line, whole, share, growth = crush_pass(was, max(rm, (XS[0] - SPAN / 2) * RADIUS + 1e-6), omega, 0.07, energy, side)
            tips[b] = new
            energy = max(energy - work, 0.0)
            print(f"    {'':>20} {i + 1:4d} {rm * 1e3:8.1f} {was * RADIUS * 1e3:8.1f} {tau * 1e3:6.2f} {growth:6.2f} {force:6.0f} {mode:>6} {new * RADIUS * 1e3:13.1f} {work:7.2f} {given:9.3f} {share:16.2f} {whole:18.1f} {thrust(tips):12.2f}   {line[i]:.1f}")
    print("    each of those faces met by a whole blade of the rotor at that speed, and the second one by the blade the first pass leaves, the normal to the thrust's side:")
    full = 0.5 * J_ROTOR * omega * omega
    first = crush_pass(1.0, 0.1199, omega, 0.07, full)[0]
    for rm, tip in ((0.1199, 1.0), (0.0917, 1.0), (0.0643, 1.0), (0.0386, 1.0), (0.0386, first)):
        for side, label in SIDES:
            new, work, mode, force, given, *_, share, growth = crush_pass(tip, rm, omega, 0.07, full, side)
            print(f"      {rm * 1e3:6.1f} mm from {tip * RADIUS * 1e3:.1f}, {label}: G {growth:5.2f}, {mode} to {new * RADIUS * 1e3:.1f} mm, {work:.2f} J, push {given:.4f} N·s, {share:.3f} of the strength")
    print("  the graze: the rim p into masonry, one blade's pass (the tips 127 mm; the friction on the section under crush, the line's")
    print("  on the face's whole force beside it):")
    print(f"    {'rpm':>6} {'p mm':>5} {'rotor J':>8} {'crush J':>8} {'friction J':>11} {'the line J':>11} {'G':>6} {'F N':>6} {'':>8} {'tip after mm':>13} {'work J':>7} {'push N·s':>9} {'speed after':>12} {'of its strength':>16}   the normal to")
    for rpm, p, side, label in ((rpm, p, *z) for rpm in (4516, 7768) for z in SIDES for p in (0.003, 0.005, 0.008, 0.013, 0.020)):
            omega = rpm / RPM
            energy = 0.5 * J_ROTOR * omega * omega
            rm = RADIUS - p
            new, work, mode, force, given, tau, fric_line, whole, share, growth = crush_pass(1.0, rm, omega, 0.05, energy, side)
            crush = sum(SIGMA_C * rate(tau) * AREA[k] * (min((XS[k] + SPAN / 2) * RADIUS, RADIUS) - max((XS[k] - SPAN / 2) * RADIUS, rm))
                        for k in range(station(rm), N) if (XS[k] + SPAN / 2) * RADIUS > rm)
            after = math.sqrt(max(0.0, 1 - work / energy))
            print(f"    {rpm:6d} {p * 1e3:5.0f} {energy:8.1f} {crush:8.2f} {whole - crush:11.2f} {fric_line:11.1f} {growth:6.2f} {force:6.0f} {mode:>8} {new * RADIUS * 1e3:13.1f} {work:7.2f} {given:9.3f} {after * 100:10.0f} % {share:16.3f}   {label}")
    print("  a 3 mm bite at 7,768 rpm with no fold: the face's drag on the blade, edgewise, and the crush back to the face where the blade holds it:")
    omega, rm = 7768 / RPM, RADIUS - 0.003
    tau = math.acos(rm / RADIUS) / omega
    force = SIGMA_C * rate(tau) * AREA[station(rm)]
    *_, fric_line, whole, _, _ = crush_pass(1.0, rm, omega, 0.05, 1e9)
    crush = sum(SIGMA_C * rate(tau) * AREA[j] * (min((XS[j] + SPAN / 2) * RADIUS, RADIUS) - max((XS[j] - SPAN / 2) * RADIUS, rm)) for j in range(station(rm), N))
    for name, slip in (("masonry", mu), ("steel", 0.28)):   # physics_materials.json's friction_kinetic
        both = [breaks(1.0, rm, -slip * force, side * 0.05 * force, tau) for side, _ in SIDES]
        print(f"    {name:8s} μ {slip:.2f}: {force:.0f} N, " + ", ".join(f"{share:.3f} of the strength with the normal to {label}{f': it breaks at {XS[k] * RADIUS * 1e3:.1f} mm' if k >= 0 else ''}" for (k, share), (_, label) in zip(both, SIDES)) + "; "
              f"crush {crush:.2f} J, friction {(whole - crush) * slip / mu:.2f} J (the line's {fric_line * slip / mu:.1f})")
    print("  a shallow bite past the flap ({:.2f} mm at sin β 0.01 and 4,516 rpm; the cut blade at 0.002): the blade gives by its own length, or bows, and rides over the face whole:".format(
        0.01 * f_break * RADIUS ** 2 / (blade_inertia * ((2 * math.pi * FLAP_HZ) ** 2 + (SOUTHWELL - 1) * (4516 / RPM) ** 2)) * 1e3))
    cut = XS[35] + SPAN / 2                             # a blade cut at 114 mm by an earlier pass
    for rpm, p, tip in ((4516, 0.0004, 1.0), (4516, 0.0005, 1.0), (4516, 0.0006, 1.0), (7768, 0.0005, 1.0), (4516, 0.001, 1.0), (4516, 0.0003, cut), (7768, 0.0003, cut), (7768, 0.0005, cut)):
        omega = rpm / RPM
        energy = 0.5 * J_ROTOR * omega * omega
        new, work, mode, force, given, *_, share, growth = crush_pass(tip, tip * RADIUS - p, omega, 0.01 if tip == 1 else 0.002, energy)
        print(f"    {rpm:6d} rpm, {p * 1e3:.1f} mm off a tip at {tip * RADIUS * 1e3:.1f} mm: G {growth:5.2f}, {force:4.0f} N, {mode} at {new * RADIUS * 1e3:.1f} mm, "
              f"{work:.2f} J, push {given:.4f} N·s, {100 * math.sqrt(1 - work / energy):.0f} % of the speed left, {share:.3f} of the strength")
    print("  the deepest bite a blade rides over whole, and what the next hundredth of a millimetre does (sin β as above, where its flap clears less):")
    for tip, tilt in ((1.0, 0.01), (cut, 0.002)):
        cells = []
        for rpm in (4516, 7768):
            omega = rpm / RPM
            for side, label in SIDES:
                p = 1
                while (z := crush_pass(tip, tip * RADIUS - p * 1e-5, omega, tilt, 1e9, side))[2] == "ride":
                    p += 1
                cells.append(f"{rpm} rpm, to {label} {(p - 1) / 100:.2f} mm, then {z[2]} at {z[0] * RADIUS * 1e3:.1f} mm ({z[-2]:.2f} of the strength)")
        print(f"    a tip at {tip * RADIUS * 1e3:.1f} mm, sin β {tilt}: " + "; ".join(cells))
    print("  a steeper face, past the flap, at 7,768 rpm: the face's force bends the blade flatwise too, and breaks it sooner:")
    omega = 7768 / RPM
    for rm, tilt in ((0.118, 0.3), (0.115, 0.3), (0.1, 0.6)):
        for side, label in SIDES:
            new, work, mode, force, given, *_, share, growth = crush_pass(1.0, rm, omega, tilt, 0.5 * J_ROTOR * omega * omega, side)
            print(f"    {rm * 1e3:.0f} mm from the hub, sin β {tilt:.1f}, the normal to {label}: G {growth:5.2f}, {mode} to {new * RADIUS * 1e3:.1f} mm, {work:.2f} J, push {given:.4f} N·s, {share:.2f} of the strength")
    if long_runs:
        print("  a blade flown by hand into the same faces (each section on its pitch, the hub as free as the rotor), beside the law:")
        print(f"    {'rpm':>6} {'face mm':>8} {'from mm':>8}   {'tip left mm':>12} {'push N·s':>9} {'the hub speed':>14}   the law's tip, push and speed; where it broke")
        for rpm, rm, tip, tilt in ((4516, 0.1267, 1.0, 0.05), (4516, 0.126, 1.0, 0.05), (7768, 0.126, 1.0, 0.05), (4516, 0.1255, 1.0, 0.05), (7768, 0.1255, 1.0, 0.05), (4516, 0.125, 1.0, 0.05), (7768, 0.125, 1.0, 0.05), (4516, cut * RADIUS - 0.0003, cut, 0.05), (7768, cut * RADIUS - 0.0003, cut, 0.05),
                                   (4516, cut * RADIUS - 0.001, cut, 0.05), (4516, 0.124, 1.0, 0.05), (4516, 0.119, 1.0, 0.05), (4516, 0.114, 1.0, 0.05), (7768, 0.124, 1.0, 0.05), (7768, 0.107, 1.0, 0.05),
                                   (7300, 0.1199, 1.0, 0.07), (7300, 0.0917, 1.0, 0.07), (7300, 0.0643, 1.0, 0.07), (7300, 0.0386, 0.1056 / RADIUS, 0.07)):
            left, given, rub, speed, broke = flown(rm, rpm, tip * RADIUS, tilt, mu)
            omega = rpm / RPM
            energy = 0.5 * J_ROTOR * omega * omega
            new, work, mode, force, push, *_ = crush_pass(tip, rm, omega, tilt, energy)
            left = tip * RADIUS if broke == " whole" else left
            print(f"    {rpm:6d} {rm * 1e3:8.1f} {tip * RADIUS * 1e3:8.1f}   {left * 1e3:12.1f} {given:9.3f} {speed * 100:12.0f} %   {new * RADIUS * 1e3:.1f} mm, {push:.3f} N·s, "
                  f"{100 * math.sqrt(max(0.0, 1 - work / energy)):.0f} %;{broke}")
    print("  after: three blades cut to one length are balanced; the thrust a rotor keeps with all three at r (blade elements, c·r²):")
    print("    " + ", ".join(f"{r * RADIUS * 1e3:.0f} mm {thrust([r] * 3) * 100:.0f} %" for r in (0.95, 0.9, 0.8, 0.7, 0.6, 0.5)))
    for label, tipset in (("one blade lost at its root", [XS[0], 1, 1]), ("one blade cut to 0.74 R (94 mm)", [0.74, 1, 1]), ("one tip chip, 7 mm", [0.945, 1, 1])):
        lost_m = sum(MASS[k] for k in range(N) if XS[k] >= tipset[0])
        lost_mr = sum(MASS[k] * XS[k] * RADIUS for k in range(N) if XS[k] >= tipset[0])
        pulls = ", ".join(f"{lost_mr * (rpm / RPM) ** 2:.0f} N at {rpm}" for rpm in (5280, 7768, 8700, 11912))
        print(f"    {label}: {lost_m * 1e3:.2f} g at {lost_mr / max(lost_m, 1e-12) * 1e3:.0f} mm, elements' thrust {thrust(tipset) * 100:.0f} %; pull {pulls} rpm")
    print("    (fb --blade-break on the line, M: a root break keeps 0.746–0.761 of the thrust, pulls 219–392 N, loads the arm to 0.39–0.52)")


TIMEOUT_MOST = 0xFF * 64e-6              # P: the timeout's high byte, held at 0xFF (Timing.asm 708-734)
STOP_CLEAR = (10 - 0.5) * 0.032         # P: arming_wait, Rcp_Stop_Cnt >= 10 (Bluejay.asm 647-651) of timer 2's 32 ms ticks before arming
                                        # (Isrs.asm); A: the zero throttle falls in a tick's middle


def averaged(reg, ticks, phase="run", shift=2, last=0):
    """calc_next_comm_period (Timing.asm 141-217), in its integers: Comm_Period4x after a commutation ticks (0.5 µs) after the last.
    The startup reads its last two commutations together (last: the one before, 0 for the first), in 16 bits, over the register less its
    1/2^shift (Timing.asm 94-139, Bluejay 2; BLHeli_S 1: 1964-2012); one alone past 16 bits reads 0xFFFF."""
    if phase == "startup":
        if ticks > 0xFFFF:
            return 0xFFFF
        new = reg - (reg >> shift) + ((ticks + last) & 0xFFFF)
    else:
        ticks &= 0x7FFF                 # P: the 48 MHz MCU's timestamps are halved, 15 bits
        if reg >> 8 >= 8 and phase == "run":
            new = reg - (reg >> 2) + ticks
        elif reg >> 8 >= 4:
            new = reg - (reg >> 3) + (ticks >> 1)
        else:
            new = reg - (reg >> 4) + (ticks >> 2)
    return min(new, 0xFFFF)


def steady(rpm):
    """The register of a rotor that has turned at rpm for long."""
    reg, ticks = 0xFFFF, int(60 / (6 * POLE_PAIRS) / rpm / 0.5e-6)
    for _ in range(400):
        reg = averaged(reg, ticks)
    return reg


def wait_for(before, after):
    """The time a run waits for its next zero cross, s: 37.5 degrees of the register as it was before its last commutation (the timers'
    reloads, Timing.asm 745-866), then the timeout by the high byte after it."""
    return before * 0.5e-6 * 37.5 / 240 + min((after >> 8) * 0.512e-3, TIMEOUT_MOST)


def run_limit(h, num=255, slope=9, beg=5):
    """Pwm_Limit_By_Rpm of 255 from the register's high byte (set_pwm_limit)."""
    return 255 if h == 0 else max(beg, min(255, slope * (num // h)))


# lift: the startup's end sets Pwm_Limit and Pwm_Limit_By_Rpm to 255 (Bluejay 0.17.0 to 0.19.2, startup_phase_done, 0.19.2's
# Bluejay.asm 4471-4476), so two commutations run at the command until run 2 sets the limit by speed, and no Pwm_Limit holds the initial run
FAMILIES = {"Bluejay 0.21": dict(beg=5, init=(127, 9), ramp=0, shift=2, arm=0.100),
            "BLHeli_S 16.7": dict(beg=25, init=(255, 5), ramp=16, shift=1, arm=0.105),
            "Bluejay 0.19": dict(beg=25, init=(127, 9), ramp=0, shift=2, arm=0.101, lift=True)}


def fly(command, to_rpm, bus, family=None, w0=0.0, phase=0.0, run=0, early=None, trace=None):
    """A free rotor on a command from w0 (rad/s; 0: from rest, by its whole start) to to_rpm under the limit its register sets once an
    electrical revolution (explicit Euler at 5 µs, as w27_grinding's free_start has it by the speed itself; its bus and air torque).
    phase: how far the rotor stands into a sector; run: the run's commutations since its last limit's revolution began; early: a list to
    which each zero cross adds its phase, its number and its time over the register's sector; trace: one to which each adds its ticks and the
    register after it. Returns the start's end and the time there, s,
    and the power limits of 255 through the run's first commutations and from its second zero cross."""
    f = FAMILIES[family or "Bluejay 0.21"]
    e, r = bus
    tick, dt, sector = 0.5e-6, 5e-6, 2 * math.pi / (6 * POLE_PAIRS)
    w, turned, t = w0, phase, 0.0 if w0 else f["arm"]
    n, reg = (90 + run, steady(w0 * RPM)) if w0 else (0, 0xF000)
    limit, since, done, first = (run_limit(reg >> 8) if w0 else f["beg"]), (phase * sector / w0 if w0 else 0.0), None, None
    last, scan = 0, reg                       # the startup's commutation before, ticks; the register the scan's delay comes from
    while t < 5 and w * RPM < to_rpm:
        ramp = f["beg"] + f["ramp"] * max(0, (n - 24) // 6) if n < 90 and not (f.get("lift") and n >= 24) else 255
        d = min(command, min(limit, ramp) / 255)
        amps = (d * e - KT * w) / R_MOTOR
        amps = (d * (e - r * d * max(amps, 0)) - KT * w) / R_MOTOR
        torque = KT * amps - (KT * I0 if w > 0 or KT * amps > KT * I0 else KT * amps) - A.k_q(w, 1.0) * w * w
        w = max(0.0, w + dt * torque / J_ROTOR)
        turned += w * dt / sector
        t += dt
        since += dt
        if turned < 1:
            continue
        turned -= 1
        over = turned * sector / w
        n += 1
        if n > 24 and n % 6 == 2:
            limit = run_limit(reg >> 8, *(f["init"] if n <= 90 else (255, 9)), f["beg"])
            if n == 92 and first is not None:
                first = (first, limit)
        elif n == 24 and f.get("lift"):
            limit = 255
        took = int((since - over) / tick)
        if early is not None and n > 26:          # the scan's delay is the startup's own to the 26th (the timers are one wait ahead)
            early.append(("initial" if n <= 90 else "run", n, took / (scan / 4)))
        scan = reg
        reg = averaged(reg, took, "startup" if n <= 24 else "initial" if n <= 90 else "run", f["shift"], last)
        last = took
        if trace is not None:
            trace.append((took, reg))
        since = over
        if n == 90:
            done, first = t, limit
    return done, t, first


def register_in_a_start():
    """The register through a start: a rotor held at 1,500 rpm all through it, and a free one's first commutations at the idle's command."""
    import w27_grinding as G
    marks = (24, 30, 48, 90)
    print("  the register through a start, a rotor held at 1,500 rpm (four sectors are 7,619 ticks), after " + ", ".join(map(str, marks)) + " commutations:")
    for name, f in FAMILIES.items():
        ticks, reg, last, seen = int(60 / (6 * POLE_PAIRS) / 1500 / 0.5e-6), 0xF000, 0, []
        for n in range(1, 91):
            reg, last = averaged(reg, ticks, "startup" if n <= 24 else "initial", f["shift"], last), ticks
            if n in marks:
                seen.append(reg)
        print(f"    {name:14s} " + ", ".join(map(str, seen)))
    trace = []
    fly(A.IDLE, 300, G.bus_at_rest(), trace=trace)
    print("    a free rotor's first commutations on Bluejay, ms each: " + ", ".join(f"{t * 0.5e-3:.2f}" for t, _ in trace[:6])
          + "; the register after each: " + ", ".join(str(r) for _, r in trace[:6]))


def braked():
    """A disarm at the hover's speed: the rotor braked by its shorted phases, its run loop left by the register. How long after 186 rpm the
    loop ends, over where the disarm finds the sector and the revolution."""
    tick, dt, sector = 0.5e-6, 1e-5, 2 * math.pi / (6 * POLE_PAIRS)
    exit_w = 60 / (0xF000 * tick * 6 / 4) / POLE_PAIRS / RPM
    ends = []
    for place in range(6):
        for k in range(6):
            w, turned, reg, n = 7768 / RPM, (k + 0.5) / 6, steady(7768), place
            since, wait, t, under = turned * sector / w, wait_for(reg, reg), 0.0, None
            while True:
                w = max(0.0, w - dt * (KT * KT * w / R_MOTOR + KT * I0 + A.k_q(w, 1.0) * w * w) / J_ROTOR)
                turned += w * dt / sector
                t += dt
                since += dt
                if under is None and w < exit_w:
                    under = t
                if since > wait:
                    break
                if turned < 1:
                    continue
                turned -= 1
                over, n, before = turned * sector / w if w else 0.0, n + 1, reg
                reg = averaged(reg, int((since - over) / tick))
                wait, since = wait_for(before, reg), over
                if n % 6 == 0 and reg >> 8 >= 0xF0:
                    break
            ends.append((t - (under or t), w * RPM))
    print(f"  a disarm at the hover: the run loop ends {min(e[0] for e in ends) * 1e3:.0f} to {max(e[0] for e in ends) * 1e3:.0f} ms after the braked rotor "
          f"passes 186 rpm, at {min(e[1] for e in ends):.0f} to {max(e[1] for e in ends):.0f} rpm, by where it finds the revolution")


def early():
    """How soon a zero cross comes, over the register's sector: the scan opens at 37.5 of its 60 degrees, 0.625 of it."""
    import w27_grinding as G
    tick, dt, sector, volts = 0.5e-6, 1e-5, 2 * math.pi / (6 * POLE_PAIRS), 25.2

    def least(rpm, inertia, stopped):
        """At full command under the register's limit, no air on the prop: a rotor caught from a dead stop, or one turning steadily."""
        lows = []
        for place in range(6):
            for k in range(8):
                reg = scan = steady(rpm)
                w, th, n, limit, low = 0.0 if stopped else rpm / RPM, (k + 0.5) / 8 * sector, place, run_limit(reg >> 8), 9.0
                since, wait, t = (k + 0.5) / 8 * 60 / (6 * POLE_PAIRS) / rpm, wait_for(reg, reg), 0.0
                while t < 0.03 and since <= wait:
                    w += KT * ((limit / 255 * volts - KT * w) / R_MOTOR - I0) / inertia * dt
                    th += w * dt
                    t += dt
                    since += dt
                    if th < sector:
                        continue
                    th -= sector
                    n += 1
                    if n % 6 == 2:
                        limit = run_limit(reg >> 8)
                    took = since - th / w
                    low = min(low, took / (scan * tick / 4))
                    scan, reg = reg, averaged(reg, int(took / tick))
                    wait, since = wait_for(scan, reg), th / w
                if since <= wait:
                    lows.append(low)
        return min(lows) if lows else float("nan")

    speeds = (600, 1094, 4516, 7768)
    print("  how soon a zero cross comes, over the register's sector (the scan opens at 0.625; 25.2 V, full command, no air on the prop, so the least):")
    print("    caught from a dead stop, before it at     " + "".join(f"{r:>8} rpm" for r in speeds) + "    speeding up from the idle")
    for label, inertia in (("sound, 8.0e-5 kg·m²", J_ROTOR), ("its least draw, -3 %", 0.97 * J_ROTOR), ("4e-5", 4e-5), ("3e-5", 3e-5), ("2e-5", 2e-5)):
        print(f"      {label:36s}" + "".join(f"{least(r, inertia, True):12.3f}" for r in speeds) + f"{least(1094, inertia, False):18.3f}")
    crosses = []
    for command in (A.IDLE, 1.0):
        for k in range(4):
            fly(command, 900 if command < 1 else 7768, G.bus_at_rest(), phase=k / 4, early=crosses)
    print("    a start from rest: " + ", ".join(
        f"{what} {min(c)[0]:.3f} at commutation {min(c)[1]}" for what, c in
        (("the initial run", [(r, n) for ph, n, r in crosses if ph == "initial"]), ("the run", [(r, n) for ph, n, r in crosses if ph == "run"]))))


def by_register():
    """The limit read from the register once an electrical revolution, against 1.6a's from the speed itself."""
    import w27_grinding as G
    bus = G.bus_at_rest()
    _, _, _, w_h, _ = G.hover()
    idle = A.IDLE
    w_idle = next(x for x in range(20000, 0, -1) if (idle * bus[0] - KT * x / RPM) / R_MOTOR >= A.k_q(x / RPM, 1.0) * (x / RPM) ** 2 / KT + I0) / RPM
    print("  the start and the punch by the register (from rest on a zero cross's place; the idle, then a full command from it to the hover's speed):")
    for name in FAMILIES:
        done, at, first = fly(idle, 0.95 * w_idle * RPM, bus, name)
        punches = [fly(1.0, w_h * RPM, bus, name, w_idle, (k + 0.5) / 7, run)[1] for run in range(6) for k in range(7)]
        _, by_speed = G.free_start(name, 1.0, w_h * RPM, *bus, w_idle)
        print(f"    {name:14s} start over {done:.3f} s, 95 % of the idle {at:.3f} s, the run's first limit {first[0]} of 255 ({first[0] / 2.55:.1f} %, till its second "
              f"zero cross, then {first[1]}); the punch {sum(punches) / len(punches) * 1e3:.1f} ms ({min(punches) * 1e3:.1f} to {max(punches) * 1e3:.1f} by where the command finds the "
              f"revolution), {by_speed * 1e3:.1f} ms by the speed itself")
    print("  the run's minimum speed by the register (0xF0): " + ", ".join(
        f"{rpm} rpm H {steady(rpm) >> 8} {'lost' if steady(rpm) >> 8 >= 0xF0 else 'runs on'}" for rpm in (185, 187)))
    register_in_a_start()
    early()
    braked()
    print(f"  a stopped ESC starts again after {STOP_CLEAR:.3f} s of zero throttle (ten ticks of 32 ms, less the half tick)")


def jam():
    print("\n7. A jam against Bluejay 0.21.0's zero-cross timeout (Timing.asm, Bluejay.asm; BB2, 48 MHz; commutation timing 4)")
    tick = 0.5e-6
    per_rpm = 4 * 60 / (6 * POLE_PAIRS) / tick      # Comm_Period4x's ticks × rpm
    sector = 2 * math.pi / (6 * POLE_PAIRS)
    print(f"  Comm_Period4x = {per_rpm:.0f} / rpm ticks of 0.5 µs (four commutations); a sector is {math.degrees(sector):.2f}° of the rotor")
    print("  from a zero cross: 7.5° to the commutation, 22.5° more, 7.5° more to the scan (37.5° of the register's speed), then the")
    print("  first wrong read loads the timeout: Comm_Period4x_H × 8 × 256 ticks of 0.25 µs = H × 0.512 ms (16.32 ms at most)")
    print(f"  {'rpm':>6} {'register':>9} {'H':>3} {'scan after':>11} {'timeout':>9} {'limit by speed':>15} {'update':>22} {'a sector may take':>18}")
    for rpm in (2000, 3000, 4516, 5000, 5580, 7768, 11912):
        p4 = per_rpm / rpm
        h = int(p4) >> 8
        upd = "¾ old + new" if h >= 8 else "⅞ old + ½ new" if h >= 4 else "15/16 old + ¼ new"
        lim = 255 if h == 0 else min(255, 9 * (255 // h))
        wait = p4 * tick * 37.5 / 240 + min(h * 0.512e-3, TIMEOUT_MOST)
        print(f"  {rpm:6d} {p4 * tick * 1e3:6.3f} ms {h:3d} {p4 * tick * 37.5 / 240 * 1e3:8.3f} ms {h * 0.512:6.2f} ms {lim / 255 * 100:13.0f} % {upd:>22} "
              f"{wait / (p4 * tick / 4):6.2f} × its last")

    def from_rest(rpm, duty, volts, hold=0.0, inertia=J_ROTOR):
        """A rotor stopped at sector phase x (0 at a zero cross's place, 1 at the next): the share of x from which the
        next zero cross comes inside the firmware's wait; the share from which every one after it does too, each wait
        by the register as the zero crosses before it left it (30 ms, by when it turns); and the time to turn a whole sector."""
        reg0 = steady(rpm)
        per = 60 / (6 * POLE_PAIRS) / rpm
        first, kept, cases = 0, 0, 200
        for n in range(cases):
            x = (n + 0.5) / cases
            reg, since, met = reg0, x * per, 0        # since: the time since the last zero cross, at the speed before
            wait = wait_for(reg, reg)
            t, w, th, dt, lost = 0.0, 0.0, x * sector, 5e-6, False
            while t < hold + 0.03:
                if t >= hold:
                    i = (min(duty, 1.0) * volts - KT * w) / R_MOTOR
                    w += (KT * (i - I0)) / inertia * dt
                    th += w * dt
                t += dt
                since += dt
                if since > wait:
                    lost = True
                    break
                if th >= sector:
                    th -= sector
                    met += 1
                    before, reg = reg, averaged(reg, int(since / tick))
                    wait, since = wait_for(before, reg), 0.0
            first += met > 0
            kept += not lost
        t, w, th = 0.0, 0.0, 0.0
        while th < sector:
            i = (duty * volts - KT * w) / R_MOTOR
            w += (KT * (i - I0)) / inertia * 5e-6
            th += w * 5e-6
            t += 5e-6
        return first / cases, t, (reg0 >> 8) * 0.512e-3, duty * volts / R_MOTOR, kept / cases

    print("  a rotor stopped dead and free at once (drone.json's rotor, 8.0e-5 kg·m², 0.096 Ω; the bus 23 V): the positions it is caught from")
    print("  (its next zero cross in time), and those it then keeps its run from (each one after it too, at the full command)")
    print(f"    {'rpm before':>10} {'duty':>5} {'stall A':>8} {'a sector from rest':>19} {'timeout':>8} {'caught from':>12} {'and runs on':>12}")
    for rpm, duty in ((4516, 0.25), (4516, 0.45), (4516, 0.80), (7768, 0.449), (7768, 0.80), (11912, 1.0), (3000, 0.20)):
        share, t60, timeout, amps, kept = from_rest(rpm, duty, 23.0)
        print(f"    {rpm:10d} {duty:5.2f} {amps:8.0f} {t60 * 1e3:16.2f} ms {timeout * 1e3:5.2f} ms {share * 100:10.0f} % {kept * 100:10.1f} %")
    print("  held on the face for a time first (the blade against the wall), 4,516 rpm at duty 0.45:")
    held = [from_rest(4516, 0.45, 23.0, hold) for hold in (0.0, 0.001, 0.002, 0.003, 0.004, 0.005)]
    print("    caught:      " + ", ".join(f"{ms} ms {h[0] * 100:.0f} %" for ms, h in enumerate(held)))
    print("    and runs on: " + ", ".join(f"{ms} ms {h[4] * 100:.1f} %" for ms, h in enumerate(held)))
    print("  the builder's two hands (a sector from rest in 5.6 ms against 4.6 ms, 8.2 ms against 4.1 ms), as the square of the ratio:")
    print(f"    {(4.6 / 5.6) ** 2 * 100:.0f} % and {(4.1 / 8.2) ** 2 * 100:.0f} % of positions caught")
    print("  the register after a late zero cross (integers, as the firmware divides; the timeout's high byte is held at 0xFF, 16.32 ms):")
    for rpm, late in ((4516, 4.0e-3), (7768, 2.0e-3), (11912, 1.0e-3), (1000, 16.8e-3)):
        reg = steady(rpm)
        after = averaged(reg, int(late / tick))
        print(f"    {rpm:6d} rpm, register {reg}, the sector taken in {late * 1e3:.1f} ms: {after} ticks, H {after >> 8}, the limit "
              f"{run_limit(after >> 8) / 255 * 100:.1f} %, the next timeout {min((after >> 8) * 0.512, TIMEOUT_MOST * 1e3):.2f} ms, "
              f"the whole wait {wait_for(reg, after) * 1e3:.2f} ms")
    print("  a rotor only slowed keeps its run: the wait is 37.5° and 16 commutations of the register's speed where H is whole, so one sector")
    print(f"    may take {(37.5 / 60 + 16):.1f} times its last at most (the table's last column has each speed's, by H's own rounding); the speed "
          f"must fall under {100 / (37.5 / 60 + 16):.0f} to 9 % within one sector to lose it")
    by_register()
    lost = 14.0 * 0.19
    print(f"  lost: 0.1 s off (wait100ms), then a start: about 0.43 s without the corner's 14 N; on a 0.19 m lever that is {lost:.1f} N·m unanswered")


def elastica(alpha, load, kt=None):
    """The blade as a column clamped at its root, its tip (station kt's outer edge) free to sway, a load along the root's line:
    from the tip (slope alpha, rad) inward; (the root's slope, the span along the line, the worst station's bending share of its
    strength, that station, the tip's offset)."""
    kt = N - 1 if kt is None else kt
    theta, y, x, worst, at = alpha, 0.0, 0.0, 0.0, -1
    sub = 20
    ds = DX / sub
    for k in range(kt, -1, -1):
        for _ in range(sub):
            theta -= load * y / EI_FLAT[k] * ds
            y += math.sin(theta) * ds
            x += math.cos(theta) * ds
        share = load * y / M_FLAT[k]
        if share > worst:
            worst, at = share, k
    return theta, x, worst, at, y


def column_load(alpha, kt=None):
    lo, hi = 0.0, 1.0
    while elastica(alpha, hi, kt)[0] > 0:
        hi *= 2
    for _ in range(60):
        mid = 0.5 * (lo + hi)
        if elastica(alpha, mid, kt)[0] > 0:
            lo = mid
        else:
            hi = mid
    return 0.5 * (lo + hi)


def column():
    print("\n8. A stopped blade driven end-on (the column: clamped at the hub, flatwise, the tip free to sway; the elastica on the sheet)")
    phi = rate(0.03)
    least = math.pi ** 2 * min(EI_FLAT) / (4 * (N * DX) ** 2)
    print(f"  MotorShaft.ColumnLoad's least-EI bound for the whole blade: {least:.2f} N; the strength at the fold's 30 ms ×{phi:.2f}")
    print("  the tip cut back to r: the column's Euler load, and the fold the hub's travel along the blade then makes until a station breaks")
    print(f"    {'tip at mm':>9} {'Euler N':>8} {'tip slope':>10} {'shortening mm':>14} {'tip offset mm':>14} {'breaks at mm':>13} {'work J':>7} {'σ at the end MPa':>17}")
    first = None
    for kt in (39, 38, 37, 36, 35, 34, 32, 30, 26, 22):
        length = (kt + 1) * DX
        euler = column_load(math.radians(0.5), kt)
        lo, hi = math.radians(0.5), math.radians(150)
        for _ in range(40):
            mid = 0.5 * (lo + hi)
            load = column_load(mid, kt)
            if elastica(mid, load, kt)[2] / phi < 1:
                lo = mid
            else:
                hi = mid
        a = 0.5 * (lo + hi)
        load = column_load(a, kt)
        _, x, worst, at, y = elastica(a, load, kt)
        short = length - x
        work = 0.5 * (euler + load) * short
        if first is None:
            first = euler
        print(f"    {(XS[kt] + SPAN / 2) * RADIUS * 1e3:9.1f} {euler:8.1f} {math.degrees(a):9.0f}° {short * 1e3:14.1f} {y * 1e3:14.1f} "
              f"{XS[at] * RADIUS * 1e3:13.1f} {work:7.3f} {euler / AREA[kt] / 1e6:17.1f}")
    print("  held at the tip without sway (buried in soil) a uniform column carries 8.2 times more (2.05π² over π²/4; A for the taper)")
    print("  the soil under a blade's tip pushed in end-on (the table's tip law, q_t·z/z_ref on the sections' plan): the sink and the soil's work")
    print(f"    {'soil':<11} {'q_t MPa':>8} {'at the whole blade' + chr(39) + 's Euler load':>32} {'at 8.2 times it':>26}")
    for name in ("dry_crust", "dirt_track", "belt_bare", "meadow_sod", "tilled"):
        row = SURF["surfaces"][name]
        qt = row.get("dry", row)["tip_resistance_pa"]["value"]
        cells = []
        for target in (first, 8.2 * first):
            depth, force, work = 0.0, 0.0, 0.0
            while force < target and depth < 0.114:
                depth += 0.0005
                last = force
                force, prev = 0.0, 0.0
                for k in range(N - 1, -1, -1):
                    u = (N - 1 - k + 0.5) * DX
                    if u >= depth:
                        break
                    force += qt / 0.025 * (depth - u) * (AREA[k] - prev)
                    prev = AREA[k]
                work += 0.5 * (force + last) * 0.0005
            cells.append(f"{target:5.0f} N at {depth * 1e3:5.1f} mm, {work:5.2f} J")
        print(f"    {name:<11} {qt / 1e6:8.2f} {cells[0]:>32} {cells[1]:>26}")
    print(f"  on a rigid face the apex bears: {first:.0f} N crushes the tip back to a section of {first / SIGMA_C * 1e6:.2f} mm² "
          f"(the last station's is {AREA[N - 1] * 1e6:.2f} mm²): under {DX * 1e3 / 2:.1f} mm")
    print(f"  the tumble: 2.5 m/s is {0.5 * 2.5 ** 2:.1f} J a kilogram behind the blade; the rotor on its free shaft turns 60° under {first:.0f} N at a 5 mm offset in "
          f"{math.sqrt(2 * math.radians(60) / (first * 0.005 / J_ROTOR)) * 1e3:.0f} ms (no brake), the hub then {2.5 * math.sqrt(2 * math.radians(60) / (first * 0.005 / J_ROTOR)) * 1e3:.0f} mm on")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    fe1, ff1 = sections()
    reach_law("--beam" in sys.argv)
    print("\n3. The strength at a strike's rate: φ = 1 + 0.11·log10(ε̇ / 1.67e-4 /s), ε̇ = (σ_f/E)/τ, held to 1–2")
    print("   (P for PA6-GF30, conditioned: 131.1, 144.8, 157.1, 174.3 MPa at 2.1e-4 to 0.21 /s; A for this blade's nylon)")
    print("   " + ", ".join(f"{t * 1e6:.0f} µs ×{rate(t):.2f}" for t in (5e-6, 30e-6, 300e-6)) + ", "
          + ", ".join(f"{t * 1e3:.0f} ms ×{rate(t):.2f}" for t in (1e-3, 10e-3, 100e-3)) + ", 1 s ×{:.2f}, held ×1.00".format(rate(1.0)))
    kinds()
    stones()
    wall(ff1, "--beam" in sys.argv)
    jam()
    column()


if __name__ == "__main__":
    main()
