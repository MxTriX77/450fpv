"""w27-pilot-flight 1.9h: the blade's pitch in the break test, on the prop as measured (built, 1.9h-2). Hand numbers only.

docs/reviews/w27-pitch.md states nothing this script does not print. It reads drone.json (props.blade: the measured blade, hub to tip,
since 1.9h-1), docs/reviews/prop-root-sheet.md's CSV block and blade_sheet3.py (how the sheet closes its mass, and model 126's blade, "the
old sheet"), surfaces.json and physics_materials.json, and is written from the formulas, not from the C#:
- 1: the sheet's stations against model 126's, and the blade inboard of the first one;
- 2: what reads them: the flapping's elements and the static fit, the damaged rotor's elements, the blade's mass, first
  moment and pull, the bearings, the shaft's caps, 1.9a's section constants, the first modes, the frontal heights;
- 3: what the sheet does not know: the fill the mass leaves open (a value and a bound), the root's thickness, the pitch's and the
  chord's errors, the corner at the hub;
- 4: the break test on the section's axes: the interaction rule by the stress on the section's outline, the static
  thresholds, each caller's load;
- 5: the carve's axial push: a carving blade rides its own pitch where its whole flatwise load passes what the ride takes, its drag then
  along its chord; against a blade flown by hand in wood and in soil, the thrown soil's push on it; the design's rule, which let the
  push alone decide, beside it as the known-wrong;
- 6: what moves: the stones, the wall's passes and grazes, the stubs and the shaft, tip-in grinds, a tipped landing at
  the idle, a blade at rest;
- 7: PitchTests' literals.
Numbers in [..] are the bound's: the mass closed at a fill of 0.75. Mirrors of laws in PropStrikes (1.9b's Meet, 1.9c's wall pass) are
ported from their hands and print their own check against them. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_pitch.py            # about 15 s
    python tools/flightbench/handcalc/w27_pitch.py --quick    # without the blade flown by hand (section 5.2)
"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import blade_sheet3 as B  # noqa: E402  the sheet: the reference's rows, the mass closed, model 126's blade

ROOT = Path(__file__).resolve().parents[3]
SPEC = json.loads((ROOT / "assets-src/drone/drone.json").read_text(encoding="utf-8"))
SURF = json.loads((ROOT / "assets-src/surfaces.json").read_text(encoding="utf-8"))
MATS = json.loads((ROOT / "assets-src/physics_materials.json").read_text(encoding="utf-8"))
MATS = MATS.get("materials", MATS)


def mat(name, key):
    v = MATS[name][key]
    return v["value"] if isinstance(v, dict) else v


PROPS = {k: v["value"] for k, v in SPEC["props"].items() if isinstance(v, dict) and "value" in v}
BL = {k: v["value"] for k, v in SPEC["props"]["blade"].items() if isinstance(v, dict) and "value" in v}
MOTOR = SPEC["motors"][0]
INT = {k: v["value"] for k, v in MOTOR["internals"].items() if isinstance(v, dict) and "value" in v}
RADIUS = PROPS["diameter_m"] / 2
BLADES = PROPS["blades"]
XS, FILL = BL["stations_r_over_r"], BL["fill"]
N = len(XS)
SPAN = XS[1] - XS[0]
DX = SPAN * RADIUS
ROOT_R = (XS[0] - SPAN / 2) * RADIUS            # the sheet's root, 0.1 R
E, SIGMA_F, SIGMA_C, RHO, GC = (BL["flexural_modulus_pa"], BL["flexural_strength_pa"], BL["crush_strength_pa"],
                                BL["density_kg_m3"], BL["fracture_energy_j_per_m2"])
LIMIT = BL["proportional_limit"]
J_ROTOR = MOTOR["rotor_inertia_kg_m2"]["value"]
RPM = 60 / (2 * math.pi)
PARTICLE = SURF["constants"]["particle_density_kg_m3"]["value"]
N_C = 2 + math.pi                               # P: Prandtl's bearing factor (PropStrikes.BearingFactor)

FORM = 0.7                                      # A: ContactSpec.SectionForm
POISSON = 0.35                                  # A: ContactSpec.BladePoisson
RATE_SLOPE, RATE_CAP = 0.11, 2.0                # P for PA6-GF30, A for this blade: ContactSpec.RateSlope, RateCap
RATE_REFERENCE = 0.01 / 60                      # P: ISO 178's rate
FOLD_GROWTH = 4.0                               # A: ContactSpec.FoldGrowth (1.9c)
FLAP_HZ, SOUTHWELL = 150.0, 1.193               # A, P: ContactSpec.FlapFrequency, FlapSouthwell
STRENGTH_SIGMA, STRENGTH_BOUND = 0.05, 0.12     # A: ContactSpec.StrengthSigma, StrengthBound ("prop.blade_strength")
LIFT_SLOPE, RHO_AIR, REF_RPM = 5.7, 1.225, 9000  # A, P, D: the flapping's elements (blade_sheet3.py)
C_SHEAR = math.sqrt(E / (2 * (1 + POISSON)) / RHO)
STRAIN = SIGMA_F / E
ROOT_ROWS = B.ROOT_ROWS / 1e3                   # M: the reference's root rows end here, m; the mass closes on the stations past it


def at(r_mm, column):
    """The reference's column at r (mm), linear between its rows."""
    return B.read(column, r_mm)


class Sheet:
    """A blade sheet's sections: chord, thickness and chord-line angle a station, and what the strikes build of them."""

    def __init__(self, name, chord, thick, angle, fill=FILL[0], root=BL["root_mass_kg"]):
        self.name, self.c, self.t, self.th, self.root = name, list(chord), list(thick), list(angle), root
        n = range(N)
        self.area = [fill * self.c[k] * self.t[k] for k in n]
        self.me = [FORM * SIGMA_F * self.t[k] * self.c[k] ** 2 / 6 for k in n]
        self.mf = [FORM * SIGMA_F * self.c[k] * self.t[k] ** 2 / 6 for k in n]
        self.eie = [FORM * E * self.t[k] * self.c[k] ** 3 / 12 for k in n]
        self.eif = [FORM * E * self.c[k] * self.t[k] ** 3 / 12 for k in n]
        self.line = [RHO * self.area[k] for k in n]
        self.de = [math.sqrt(self.eie[k] / self.line[k]) for k in n]
        self.df = [math.sqrt(self.eif[k] / self.line[k]) for k in n]
        self.ze = [self.eie[k] ** 0.375 * self.line[k] ** 0.125 for k in n]
        self.zf = [self.eif[k] ** 0.375 * self.line[k] ** 0.125 for k in n]
        self.ge = [math.sqrt(self.eie[k] * self.line[k]) for k in n]     # a section struck at u is bent by u·√(EI·ρA) at most
        self.gf = [math.sqrt(self.eif[k] * self.line[k]) for k in n]
        self.mass = [self.line[k] * DX for k in n]
        self.cs = [math.cos(a) for a in self.th]
        self.sn = [math.sin(a) for a in self.th]


def blade(name, column="thickness_mm", chord=0.0, pitch=0.0, mould=1.0, fill=FILL[0]):
    """The reference's blade with one of its unknowns moved, the mass closed again on the thickness past the root's rows: the root's
    thickness from the named column; the chord and the pitch moved by chord and pitch of their own error; the chord at 10 mm narrowed by
    mould, fading to none at 45 mm (the older mould); the section's fill."""
    rs = [x * RADIUS * 1e3 for x in XS]
    c = [(at(r, "chord_mm") + chord * at(r, "chord_err_mm")) * (mould + (1 - mould) * min(1, (r - 10) / 35)) * 1e-3 for r in rs]
    a = [math.radians(at(r, "pitch_deg") + pitch * at(r, "pitch_err_deg")) for r in rs]
    held = [at(r, column if r <= B.ROOT_ROWS else "thickness_mm") * 1e-3 for r in rs]
    inner = [t if r <= B.ROOT_ROWS else 0.0 for r, t in zip(rs, held)]
    root = B.root_mass(fill)
    none, one = B.prop_mass(c, inner, fill, root), B.prop_mass(c, held, fill, root)
    outer = (B.PROP_MASS - none) / (one - none)
    s = Sheet(name, c, [t if r <= B.ROOT_ROWS else t * outer for r, t in zip(rs, held)], a, fill, root)
    s.outer = outer
    return s


OLD = Sheet("the old sheet", *zip(*[B.letter_t(x) for x in XS]), root=0.0)      # models 126 to 137's: letter T's edge-on blade on the helix
NEW = Sheet("the measured blade", BL["chord_m"], BL["thickness_m"], BL["section_angle_rad"])
BOUND = blade("the bound, a fill of 0.75", fill=B.FILL_BOUND)
THIN, THICK = blade("the root at its thinnest", "thickness_lo_mm"), blade("the root at its thickest", "thickness_hi_mm")
SHOWN = (0, 3, 5, 8, 11, 14, 17, 20, 23, 26, 29, 32, 35, 37, 38, 39)


def station(r):
    return max(0, min(N - 1, int((r / RADIUS - (XS[0] - SPAN / 2)) / SPAN)))


def rate(tau):
    """φ: the strengths' factor under a load of tau seconds (1.9a)."""
    if not tau < float("inf"):
        return 1.0
    return max(1.0, min(RATE_CAP, 1 + RATE_SLOPE * math.log10(STRAIN / tau / RATE_REFERENCE)))


def reach(s, k, tau, edge, ks):
    """The arm a load of tau seconds at station ks bends station k over (1.9a)."""
    a = s.de[ks] if edge else s.df[ks]
    floor = (s.c[ks] if edge else s.t[ks]) / C_SHEAR
    wave = s.ze if edge else s.zf
    return math.sqrt(2 * a / math.pi) * tau / math.sqrt(max(tau, floor)) * wave[k] / wave[ks]


def share(s, k, ft, fa, arm_e, arm_f, rule, cap=None):
    """Station k's share of its strength under a force ft along the blade's motion and fa along the shaft (N; a drag is
    ft < 0, a push to the thrust's side fa > 0) over the arms given. line: PropStrikes.Breaks as built, ft against M_e and
    fa against M_f, the larger. axes: on the section's own axes, the chord line pitched θ with its leading edge to the
    thrust's side: edgewise ft·cos θ + fa·sin θ, flatwise fa·cos θ − ft·sin θ, joined as the root of their squares
    (max and sum for the comparison). cap: the most each moment can be (a stone's speed), (edgewise, flatwise)."""
    if rule == "line":
        be, bf = abs(ft) * arm_e, abs(fa) * arm_f
    else:
        be, bf = abs(ft * s.cs[k] + fa * s.sn[k]) * arm_e, abs(fa * s.cs[k] - ft * s.sn[k]) * arm_f
    if cap is not None:
        be, bf = min(be, cap[0]), min(bf, cap[1])
    e, f = be / s.me[k], bf / s.mf[k]
    if rule in ("line", "max"):
        return max(e, f)
    return e + f if rule == "sum" else math.hypot(e, f)


def breaks(s, tip, r, ft, fa, tau, rule, f=1.0):
    """PropStrikes.Breaks: the first station inward of r, short of the tip, past its strength; (station or -1, the share)."""
    steady = not tau < float("inf")
    phi, ks, worst = rate(tau) * f, station(r), 0.0
    for k in range(N - 1, -1, -1):
        x = XS[k] * RADIUS
        if not x < r or not XS[k] < tip:
            continue
        arm = r - x
        sh = share(s, k, ft, fa, arm if steady else min(arm, reach(s, k, tau, True, ks)),
                   arm if steady else min(arm, reach(s, k, tau, False, ks)), rule) / phi
        if sh > 1:
            return k, sh
        worst = max(worst, sh)
    return -1, worst


def least(s, r, ft, fa, tau, rule, tip=1.0, corner=1.0):
    """The least size of the force (ft, fa) at r for tau that breaks a station, and that station; corner: a stress concentration K on
    the first station, at the hub."""
    steady = not tau < float("inf")
    size, ks, best = math.hypot(ft, fa), station(r), (0.0, -1)
    for k in range(N):
        x = XS[k] * RADIUS
        if not x < r or not XS[k] < tip:
            continue
        arm = r - x
        sh = share(s, k, ft / size, fa / size, arm if steady else min(arm, reach(s, k, tau, True, ks)),
                   arm if steady else min(arm, reach(s, k, tau, False, ks)), rule) / rate(tau) * (corner if k == 0 else 1.0)
        best = max(best, (sh, k))
    return 1 / best[0], best[1]


def mm(k):
    return f"{XS[k] * RADIUS * 1e3:.1f} mm" if k >= 0 else "none"


# --- 1. the sheet ------------------------------------------------------------------------------------------------------------
def sheet():
    print("1. The sheet (M: chord and pitch; estimated: thickness; docs/reviews/prop-root-sheet.md), against model 126's")
    print(f"   {N} stations, {DX * 1e3:.3f} mm apart from {ROOT_R * 1e3:.1f} mm; the thickness past {ROOT_ROWS * 1e3:.0f} mm times {blade('').outer:.4f} [{BOUND.outer:.4f}] to the prop's {B.PROP_MASS * 1e3:.1f} g, "
          f"the blades' roots inside the first span counted ({BLADES * NEW.root * 1e3:.2f} g a prop)")
    print("     r mm | chord mm: old, measured (±) | thickness mm: old, measured [bound] (lo–hi) | pitch °: old, measured (±) | t/c old, measured | height mm old, measured | M_e N·m old, measured | M_f N·m old, measured [bound]")
    for k in SHOWN:
        r = XS[k] * RADIUS * 1e3
        h = [s.c[k] * s.sn[k] + s.t[k] * s.cs[k] for s in (OLD, NEW)]
        print(f"   {r:6.2f} | {OLD.c[k] * 1e3:6.2f} {NEW.c[k] * 1e3:6.2f} (±{at(r, 'chord_err_mm'):.1f}) | {OLD.t[k] * 1e3:5.2f} {NEW.t[k] * 1e3:5.2f} [{BOUND.t[k] * 1e3:.2f}] ({at(r, 'thickness_lo_mm'):.2f}–{at(r, 'thickness_hi_mm'):.2f}) | "
              f"{math.degrees(OLD.th[k]):5.1f} {math.degrees(NEW.th[k]):5.1f} (±{at(r, 'pitch_err_deg'):.1f}) | {OLD.t[k] / OLD.c[k]:.3f} {NEW.t[k] / NEW.c[k]:.3f} | {h[0] * 1e3:5.1f} {h[1] * 1e3:5.1f} | "
              f"{OLD.me[k]:6.2f} {NEW.me[k]:6.2f} | {OLD.mf[k]:6.3f} {NEW.mf[k]:6.3f} [{BOUND.mf[k]:.3f}]")
    c12, t12, th12 = at(12, "chord_mm"), at(12, "thickness_mm"), math.radians(at(12, "pitch_deg"))
    print(f"   the height at 12 mm: T sees 8.2 ± 0.5 mm (M); the section as an ellipse stands {math.hypot(c12 * math.sin(th12), t12 * math.cos(th12)):.1f} mm, as the frontal height PropStrikes carves by "
          f"(c·sin θ + t·cos θ, a rectangle's) {c12 * math.sin(th12) + t12 * math.cos(th12):.1f} mm; the old sheet's root station, {OLD.c[0] * OLD.sn[0] * 1e3 + OLD.t[0] * OLD.cs[0] * 1e3:.1f} mm, against the hub's 9.1 (P)")
    # The blade between the hub and the first station: the sheet's root is 0.1 R, the blade's free length starts at 9.0-10.5 mm.
    print("   the blade inboard of the first station (the sheet starts at 12.7 mm; the blade leaves the hub at 9.0–10.5 mm, M): a force at 124.1 mm, N to break by section alone")
    for r in (10.0, 12.0, XS[0] * RADIUS * 1e3):
        c, t, th = at(r, "chord_mm") * 1e-3, at(r, "thickness_mm") * 1e-3, math.radians(at(r, "pitch_deg"))
        me, mf, arm = FORM * SIGMA_F * t * c * c / 6, FORM * SIGMA_F * c * t * t / 6, 0.1241 - r * 1e-3
        disc = 1 / (arm * math.hypot(math.cos(th) / me, math.sin(th) / mf))
        shaft = 1 / (arm * math.hypot(math.sin(th) / me, math.cos(th) / mf))
        print(f"     {r:5.1f} mm: {c * 1e3:.1f} × {t * 1e3:.2f} mm at {math.degrees(th):.1f}°, M_e {me:.1f}, M_f {mf:.2f} N·m: in the disc {disc:.0f} N, along the shaft {shaft:.0f} N")


# --- 2. what reads the stations ----------------------------------------------------------------------------------------------
XF = [0.1 + 0.05 * k for k in range(19)]        # the flapping's stations (DroneSpec.BuildFlapping)
W_REF = REF_RPM / RPM
THRUST = PROPS["k_t_n_per_rad2_s2"] * W_REF ** 2
TORQUE = PROPS["kappa_m"] * THRUST
Q_SCALE = RHO_AIR * math.pi * RADIUS ** 2 * (W_REF * RADIUS) ** 2


def helix(x):
    return math.atan(PROPS["pitch_m"] / (2 * math.pi * RADIUS * x))


def column_at(col, x):
    """PropBlade.ChordAt's rule on any column: linear between the sheet's stations, the end spans' lines carried on."""
    k = max([0] + [i for i in range(N - 1) if XS[i] <= x])
    return col[k] + (x - XS[k]) * (col[k + 1] - col[k]) / (XS[k + 1] - XS[k])


def integrals(s, angles, cells=range(18)):
    """I_n = ∫ c·x^n and J_n = ∫ c·θ·x^n over the flapping's stations, both linear between (Simpson on 64 a cell)."""
    cs, i, j = [column_at(s.c, x) for x in XF], [0.0] * 4, [0.0] * 4
    for k in cells:
        h = (XF[k + 1] - XF[k]) / 64
        for n in range(65):
            u = n / 64
            w = h / 3 * (1 if n in (0, 64) else 4 if n % 2 else 2)
            x, c, th = XF[k] + n * h, cs[k] + (cs[k + 1] - cs[k]) * u, angles[k] + (angles[k + 1] - angles[k]) * u
            for p in range(4):
                i[p] += w * c * x ** p
                j[p] += w * c * th * x ** p
    return i, j


def uniform(s, alpha0, cd0, pitch, cells=range(18), lam=None, climb=0.0):
    """The flapping's elements (blade_sheet3.uniform): C_T, C_Q, λ at the climb inflow given (0: at rest); cells and lam give a
    part of the span at the whole's inflow."""
    i, j = integrals(s, [a - alpha0 for a in pitch], cells)
    k = BLADES * LIFT_SLOPE / (2 * math.pi * RADIUS)
    if lam is None:
        b = k * i[1] - 2 * climb
        lam = (-b + math.sqrt(b * b + 8 * k * j[2])) / 4
    return k * (j[2] - lam * i[1]), BLADES / (2 * math.pi * RADIUS) * (LIFT_SLOPE * (lam * j[2] - lam * lam * i[1]) + cd0 * i[3]), lam


def fit(s, pitch):
    lo, hi = -0.4, 0.2
    for _ in range(60):
        mid = 0.5 * (lo + hi)
        lo, hi = (mid, hi) if uniform(s, mid, 0, pitch)[0] * Q_SCALE > THRUST else (lo, mid)
    alpha0 = 0.5 * (lo + hi)
    i, _ = integrals(s, [0.0] * 19)
    return alpha0, (TORQUE / (Q_SCALE * RADIUS) - uniform(s, alpha0, 0, pitch)[1]) / (BLADES / (2 * math.pi * RADIUS) * i[3])


def annular(s, tips, alpha0, cd0):
    """DamagedRotor's elements at rest (blade_sheet3.annular) on the sheet's own section angles: C_T, C_Q."""
    ct = cq = 0.0
    for _ in range(12):
        loss, blades, cq = 1 - math.sqrt(2 * max(ct, 0)) / BLADES, [0.0] * BLADES, 0.0
        for k in range(N):
            x, c, th = XS[k], s.c[k], s.th[k] - alpha0
            lift = [min(1, max(0, (loss * t - x + SPAN / 2) / SPAN)) for t in tips]
            drag = [min(1, max(0, (t - x + SPAN / 2) / SPAN)) for t in tips]
            sol = sum(lift) * c / (math.pi * RADIUS)
            lo, hi = 0.0, 1.0
            for _ in range(60):
                lam = 0.5 * (lo + hi)
                lo, hi = (lam, hi) if 4 * lam * lam * x < 0.5 * sol * LIFT_SLOPE * (th * x - lam) * x else (lo, lam)
            for b in range(BLADES):
                dct = lift[b] * c / (math.pi * RADIUS) * LIFT_SLOPE / 2 * (th * x - lam) * x * SPAN
                blades[b] += dct
                cq += lam * dct + drag[b] * c / (math.pi * RADIUS) * cd0 / 2 * x ** 3 * SPAN
        ct = sum(blades)
    return ct, cq


def lost(s, tip=0.0):
    """One blade beyond tip (r/R): mass, first moment and inertia about the shaft (blade_sheet3.lost)."""
    m = first = inertia = 0.0
    for k in range(N):
        a, b = max(XS[k] - SPAN / 2, tip), XS[k] + SPAN / 2
        if b <= a:
            continue
        m += s.line[k] * (b - a) * RADIUS
        first += s.line[k] * (b * b - a * a) / 2 * RADIUS ** 2
        inertia += s.line[k] * (b ** 3 - a ** 3) / 3 * RADIUS ** 3
    return m, first, inertia


def flexibility(s, pitched):
    """The clamped blade's flexibility at its stations (m/N), Euler: ∫ (x_i − ξ)(x_j − ξ)·K(ξ) dξ from the root, K the section's
    compliance: flat, 1/EI_f and 1/EI_e apart; pitched, on (in the disc, along the shaft), K = ĉĉ/EI_e + n̂n̂/EI_f."""
    xs = [XS[k] * RADIUS for k in range(N)]

    def comp(k):
        e, f, c, n = 1 / s.eie[k], 1 / s.eif[k], s.cs[k], s.sn[k]
        return (c * c * e + n * n * f, n * n * e + c * c * f, n * c * (e - f)) if pitched else (e, f, 0.0)

    ks = [comp(k) for k in range(N)]
    size = 2 * N
    out = [[0.0] * size for _ in range(size)]
    for i in range(N):
        for j in range(i, N):
            tt = aa = ta = 0.0
            for k in range(i + 1):
                lo, hi = xs[k] - DX / 2, min(xs[k] + DX / 2, xs[i])
                if hi <= lo:
                    continue
                # ∫ (xi − ξ)(xj − ξ) dξ over the span, exactly
                g = lambda z: xs[i] * xs[j] * z - (xs[i] + xs[j]) * z * z / 2 + z ** 3 / 3
                w = g(hi) - g(lo)
                tt += w * ks[k][0]
                aa += w * ks[k][1]
                ta += w * ks[k][2]
            for (p, q, v) in ((0, 0, tt), (1, 1, aa), (0, 1, ta), (1, 0, ta)):
                out[2 * i + p][2 * j + q] = out[2 * j + q][2 * i + p] = v
    return out


def first_mode(s, pitched, which=None):
    """The clamped blade's first mode at rest, Hz, by power iteration on flexibility × mass. which 0 or 1: the flat blade's
    edgewise or flatwise alone."""
    fl = flexibility(s, pitched)
    idx = list(range(2 * N)) if which is None else [2 * i + which for i in range(N)]
    m = [s.mass[i // 2] for i in idx]
    v = [1.0] * len(idx)
    lam = 0.0
    for _ in range(200):
        w = [sum(fl[a][b] * m[jb] * v[jb] for jb, b in enumerate(idx)) for a in idx]
        lam = max(abs(z) for z in w)
        v = [z / lam for z in w]
    return 1 / (2 * math.pi * math.sqrt(lam)), fl


def spring(s, r, axial, omega=0.0):
    """The pitched blade's stiffness at r (m) to a force along the shaft (axial) or in the disc, N/m: 1/Σ arm²·K·Δx over the
    stations inboard, the other direction free, plus the turning blade's tension on that shape, g·ω² (Rayleigh's)."""
    give, slope, defl, prev, shape = 0.0, 0.0, 0.0, ROOT_R, []
    for k in range(N):
        x = XS[k] * RADIUS
        if not x < r:
            break
        e, f, c, n = 1 / s.eie[k], 1 / s.eif[k], s.cs[k], s.sn[k]
        comp = n * n * e + c * c * f if axial else c * c * e + n * n * f
        give += (r - x) ** 2 * comp * DX
        step = x - prev
        curv = (r - x) * comp
        defl += slope * step + 0.5 * curv * step * step
        slope += curv * step
        shape.append((k, slope))
        prev = x
    if not give > 0:
        return float("inf")
    tension = [sum(s.mass[j] * XS[j] * RADIUS for j in range(k, N)) for k in range(N)]
    g = sum(tension[k] * (sl / give) ** 2 * DX for k, sl in shape)
    return 1 / give + g * omega * omega


def readers():
    print("\n2. What reads those stations")
    # 2.1 the flapping's elements and the static fit
    hx = [helix(x) for x in XF]
    a0, cd = -0.1286, 0.066                      # model 126's fit
    sheet_angles = [column_at(NEW.th, x) for x in XF]
    print(f"2.1 The flapping's elements (19 stations, the chord by ChordAt, the angle by AngleAt, a {LIFT_SLOPE}/rad) and the static fit "
          f"({THRUST:.2f} N, κ {TORQUE / THRUST:.5f} m at {REF_RPM} rpm)")
    in_cells = range(5)                         # 0.10 to 0.35 R
    for label, s, pitch in ((f"the old sheet on the {PROPS['pitch_m'] / 0.0254:.0f}-inch helix (models 126 to 137)", OLD, hx), ("the measured chord, the helix kept", NEW, hx),
                            ("the measured chord and pitch (flown since 1.9h-1)", NEW, sheet_angles)):
        f0, fd = fit(s, pitch)
        ct, cq, lam = uniform(s, f0, fd, pitch)
        cti, cqi, _ = uniform(s, f0, fd, pitch, in_cells, lam)
        i, j = integrals(s, [a - f0 for a in pitch])
        ii, ji = integrals(s, [a - f0 for a in pitch], in_cells)
        axial_ = ", ".join(f"J {jj} {uniform(s, f0, fd, pitch, climb=jj / math.pi)[0] / ct:.4f}" for jj in (0.1, 0.2, 0.3))
        flap = sum(w * column_at(s.c, x) * x ** 3 * (th - f0) for w, x, th in zip([0.025] + [0.05] * 17 + [0.025], XF, pitch))
        print(f"   {label}:")
        print(f"     the elements' thrust in a climb over its own at rest: {axial_}; ∫c·(θ − α_L0)·x³, the pitch's flap moment: {flap * 1e3:.4f} mm")
        print(f"     fitted α_L0 {math.degrees(f0):.3f}° ({f0:.5f} rad), c_d0 {fd:.4f}; the inner 35 % of the radius carries {100 * cti / ct:.1f} % of the thrust and "
              f"{100 * cqi / cq:.1f} % of the torque; of ∫c·θ·x² {100 * ji[2] / j[2]:.1f} %, of ∫c·x {100 * ii[1] / i[1]:.1f} %, of ∫c·x³ {100 * ii[3] / i[3]:.2f} %")
        if pitch is sheet_angles:
            keep, held = uniform(s, a0, cd, pitch), uniform(s, BL["zero_lift_angle_rad"], BL["profile_drag"], pitch)
            print(f"     with model 126's α_L0 {a0} and c_d0 {cd}: {keep[0] * Q_SCALE:.2f} N ({100 * (keep[0] * Q_SCALE / THRUST - 1):+.2f} %); with drone.json's {BL['zero_lift_angle_rad']} and {BL['profile_drag']}: "
                  f"{held[0] * Q_SCALE:.2f} N ({100 * (held[0] * Q_SCALE / THRUST - 1):+.2f} %), κ {held[1] * RADIUS / held[0]:.5f} m ({100 * (held[1] * RADIUS / held[0] / (TORQUE / THRUST) - 1):+.2f} %)")
            io, jo = integrals(OLD, [h - a0 for h in hx])
            print("     over the old sheet's: " + ", ".join(f"∫c·x^{p} ×{i[p] / io[p]:.3f}" for p in range(4)) + f", ∫c·(θ − α_L0)·x³ ×{j[3] / jo[3]:.3f}; the Lock number ×{i[3] / io[3] * lost(OLD)[2] / lost(NEW)[2]:.2f}")
            print("     the chords it reads at 0.10–0.95 R, mm: " + ", ".join(f"{column_at(OLD.c, x) * 1e3:.1f}→{column_at(NEW.c, x) * 1e3:.1f}" for x in XF[:18:2] + XF[17:18]))
    # 2.2 the damaged rotor's elements read section_angle_rad itself
    for label, s, z0, zd in (("the old sheet and fit", OLD, a0, cd), ("the measured blade and its fit", NEW, BL["zero_lift_angle_rad"], BL["profile_drag"])):
        whole, gone, chip = annular(s, [1] * BLADES, z0, zd), annular(s, [XS[0]] + [1] * (BLADES - 1), z0, zd), annular(s, [0.9] * BLADES, z0, zd)
        print(f"2.2 The damaged rotor's elements (annular inflow, the sheet's own angles), {label}: a whole rotor {whole[0] * Q_SCALE:.2f} N; "
              f"a blade lost at its root, thrust ×{gone[0] / whole[0]:.4f}, torque ×{gone[1] / whole[1]:.4f}; 12.7 mm off all three, thrust ×{chip[0] / whole[0]:.4f}")
    # 2.3 mass, first moment, pull, bearings
    hub = RHO * math.pi / 4 * (BL["hub_diameter_m"] ** 2 - BL["hub_bore_m"] ** 2) * BL["hub_thickness_m"]
    lower, upper = INT["bearing_heights_m"]
    ls = (INT["hub_height_m"] - upper) / (upper - lower)
    print(f"2.3 The blade as material (ρ {RHO} kg/m³, fill {FILL[0]}; the hub {hub * 1e3:.3f} g; P: 23.3 g a prop)")
    for s in (OLD, NEW, BOUND, THIN, THICK):
        m, first, inertia = lost(s)
        ml, fl_, il = lost(s, XS[0])
        pulls = ", ".join(f"{fl_ * (rpm / RPM) ** 2:.0f} N at {rpm} rpm (upper bearing {(1 + ls) * fl_ * (rpm / RPM) ** 2:.0f} N, lower {ls * fl_ * (rpm / RPM) ** 2:.0f} N)" for rpm in (7768, 11912))
        print(f"   {s.name}: one blade {m * 1e3:.3f} g and its root's {s.root * 1e3:.3f}, three and the hub {1e3 * (BLADES * (m + s.root) + hub):.2f} g; about the shaft "
              f"{inertia:.3e} kg·m² a blade; lost at its root {ml * 1e3:.2f} g at {fl_ / ml * 1e3:.1f} mm, first moment {fl_ * 1e3:.4f} g·m: pull {pulls}")
    for z in (OLD, NEW):
        spin = BLADES * lost(z)[2] + hub / 8 * (BL["hub_diameter_m"] ** 2 + BL["hub_bore_m"] ** 2)
        print(f"   {z.name}: three blades and the hub turn {spin:.3e} kg·m² about the shaft (drone.json flies rotor_inertia_kg_m2 {J_ROTOR:.1e} ±30 %, its own line)")
    print(f"   the bearings' C0r {INT['bearing_static_rating_n']} N; the hub's lever over the upper bearing {(INT['hub_height_m'] - upper) * 1e3:.0f} mm, the bearings {(upper - lower) * 1e3:.0f} mm apart")
    # 2.4 the shaft's caps
    d = INT["shaft_diameter_m"]
    z = math.pi * d ** 3 / 32
    my, mu_ = INT["shaft_yield_pa"] * z, 16 / (3 * math.pi) * INT["shaft_ultimate_pa"] * z
    lever = INT["hub_height_m"] - upper
    print(f"2.4 The shaft (MotorShaft): yield {my:.1f} N·m, ultimate {mu_:.1f} N·m at the upper bearing: a side force at the hub of {my / lever:.0f} N bends it, {mu_ / lever:.0f} N breaks it")
    print(f"   the blade's bending it passes the hub is capped at the first station's M_f: {OLD.mf[0]:.2f} N·m on the old sheet, {NEW.mf[0]:.2f} on the measured blade ({THIN.mf[0]:.2f}–{THICK.mf[0]:.2f} over the root's band)")
    for s in (OLD, NEW, BOUND):
        cols = []
        for r in (0.020, 0.030, 0.045, 0.090):
            leastf = min(s.eif[k] for k in range(N) if k == 0 or XS[k] * RADIUS <= r)
            cols.append(f"{r * 1e3:.0f} mm {math.pi ** 2 * leastf / (4 * r * r):.0f} N")
        print(f"   the column a blade passes along its span at rest (ColumnLoad, π²·EI_f/4r² on the least EI_f to r), {s.name}: " + ", ".join(cols))
    for z in (OLD, NEW, BOUND, THIN, THICK):
        r = 0.015
        while math.pi ** 2 * min(z.eif[k] for k in range(N) if k == 0 or XS[k] * RADIUS <= r) / (4 * r * r) > mu_ / lever and r < RADIUS:
            r += 0.0001
        print(f"   {z.name}: the column at rest falls under the force that breaks the shaft from {r * 1e3:.1f} mm out")
    # 2.5 1.9a's constants
    print("2.5 1.9a's section constants (a = √(EI/ρA) m²/s, Z = EI^⅜·(ρA)^⅛, the shear wave's crossing µs), the old sheet's → the measured blade's")
    for k in (0, 3, 6, 10, 17, 25, 35, 38):
        print(f"   {mm(k):>8}: a edgewise {OLD.de[k]:.2f}→{NEW.de[k]:.2f}, flatwise {OLD.df[k]:.2f}→{NEW.df[k]:.2f}; Z edgewise {OLD.ze[k]:.3f}→{NEW.ze[k]:.3f}, flatwise {OLD.zf[k]:.3f}→{NEW.zf[k]:.3f}; "
              f"crossing the chord {OLD.c[k] / C_SHEAR * 1e6:.1f}→{NEW.c[k] / C_SHEAR * 1e6:.1f}, the thickness {OLD.t[k] / C_SHEAR * 1e6:.1f}→{NEW.t[k] / C_SHEAR * 1e6:.1f}; "
              f"M_e {OLD.me[k]:.1f}→{NEW.me[k]:.1f}, M_f {OLD.mf[k]:.2f}→{NEW.mf[k]:.2f} N·m")
    for ko in (11, 36):
        print(f"   the taper a wave meets coming in from {mm(ko)} to the root station, Z_root/Z there: edgewise {OLD.ze[0] / OLD.ze[ko]:.3f}→{NEW.ze[0] / NEW.ze[ko]:.3f}, "
              f"flatwise {OLD.zf[0] / OLD.zf[ko]:.3f}→{NEW.zf[0] / NEW.zf[ko]:.3f}; the reach's own time from a tip strike at 124.1 mm, π·L²/2a on the root's a: edgewise "
              f"{math.pi * (0.1241 - XS[0] * RADIUS) ** 2 / (2 * OLD.de[0]) * 1e3:.2f}→{math.pi * (0.1241 - XS[0] * RADIUS) ** 2 / (2 * NEW.de[0]) * 1e3:.2f} ms, flatwise "
              f"{math.pi * (0.1241 - XS[0] * RADIUS) ** 2 / (2 * OLD.df[0]) * 1e3:.2f}→{math.pi * (0.1241 - XS[0] * RADIUS) ** 2 / (2 * NEW.df[0]) * 1e3:.2f} ms")
    # 2.6 the modes and the tip's springs
    print("2.6 The clamped blade's first modes at rest (Euler, the stations' flexibility by sums, power iteration; no shear give)")
    for s in (OLD, NEW, BOUND, THIN, THICK):
        flat = first_mode(s, False, 1)[0]
        edge = first_mode(s, False, 0)[0]
        pitched = first_mode(s, True)[0]
        tip_inertia = lost(s)[2]
        print(f"   {s.name}: flat blade flatwise {flat:.0f} Hz, edgewise {edge:.0f} Hz; pitched {pitched:.0f} Hz; at 124.1 mm the pitched blade's spring in the disc "
              f"{spring(s, 0.1241, False):.0f} N/m, along the shaft {spring(s, 0.1241, True):.0f} N/m (at 7,768 rpm {spring(s, 0.1241, True, 7768 / RPM):.0f}); "
              f"ContactSpec's 150 Hz makes k_f {tip_inertia * (2 * math.pi * FLAP_HZ) ** 2 / RADIUS ** 2:.0f} N/m at the tip")


# --- 3. what the sheet does not know -----------------------------------------------------------------------------------------
def unknowns():
    print("\n3. What the sheet does not know: each moved alone, the mass closed again on the thickness past the root's rows; the least held force that breaks a station on the section's axes, N (where)")
    print("                                        | the outer factor | in the disc at 124.1 mm | along the shaft at 124.1 mm | a drag with a third of it to the thrust's side | the height at 114 mm")
    nine = station(0.9 * RADIUS)
    rows = [NEW, BOUND, THIN, THICK, blade("the pitch at its least (5 inches at 75 mm)", pitch=-1.0), blade("the pitch at its most (7 inches)", pitch=1.0), blade("the chord at its least", chord=-1.0),
            blade("the chord at its most", chord=1.0), blade("the older mould (the root 14 mm wide for 18)", mould=14 / 18)]
    for z in rows:
        cells = [least(z, 0.1241, ft, fa, float("inf"), "axes") for ft, fa in ((-1, 0), (0, 1), (-1, 1 / 3))]
        print(f"   {z.name:44s} | {getattr(z, 'outer', blade('').outer):.3f} | " + " | ".join(f"{f:5.0f} ({mm(k)})" for f, k in cells) + f" | {(z.c[nine] * z.sn[nine] + z.t[nine] * z.cs[nine]) * 1e3:.2f} mm")
    print("   the corner at the hub, a stress concentration K on the first station (assumed: the law takes none, 1; the bound 1.0 to 1.5): the measured blade [the fill's bound]")
    for corner in (1.0, 1.2, 1.5):
        cells = [f"{f:.0f} N ({mm(k)}) [{g:.0f} ({mm(j)})]" for r, ft, fa in ((0.1241, -1, 0), (0.1241, 0, 1), (0.0870, 0, 1))
                 for (f, k), (g, j) in [[least(z, r, ft, fa, float("inf"), "axes", corner=corner) for z in (NEW, BOUND)]]]
        print(f"     K {corner:.1f}: in the disc at 124.1 mm {cells[0]}; along the shaft at 124.1 mm {cells[1]}, at 87 mm {cells[2]}")
    k = 0
    print(f"   the per-blade strength draw (prop.blade_strength): σ {STRENGTH_SIGMA}, held to ±{STRENGTH_BOUND}: ×{1 - STRENGTH_BOUND:.2f} to ×{1 + STRENGTH_BOUND:.2f}; "
          f"as a thickness at one strength that is ±{100 * (math.sqrt(1 + STRENGTH_BOUND) - 1):.1f} % flatwise, ±{0.5 * (math.sqrt(1 + STRENGTH_BOUND) - math.sqrt(1 - STRENGTH_BOUND)) * NEW.t[k] * 1e3:.2f} mm of {NEW.t[k] * 1e3:.2f}")
    tol = 0.1e-3    # A: a moulded 3–6 mm wall's general tolerance, about ±0.1 mm (ISO 20457's middle grades, recalled)
    print(f"   one mould's props differ by the moulding's tolerance, about ±{tol * 1e3:.1f} mm on {NEW.t[k] * 1e3:.2f} (A): M_f ±{100 * ((1 + tol / NEW.t[k]) ** 2 - 1):.1f} %, inside the draw's σ")


# --- 4. the rule -------------------------------------------------------------------------------------------------------------
def section(t, camber):
    """A NACA four-digit section's outline (P: Abbott and von Doenhoff), chord 1, t thick, its camber's crest at 0.4: points, upper then lower."""
    up, lo = [], []
    for i in range(401):
        x = 0.5 * (1 - math.cos(math.pi * i / 400))
        yt = 5 * t * (0.2969 * math.sqrt(x) - 0.126 * x - 0.3516 * x * x + 0.2843 * x ** 3 - 0.1015 * x ** 4)
        yc, dy = (camber / 0.16 * (0.8 * x - x * x), camber / 0.08 * (0.4 - x)) if x < 0.4 else (camber / 0.36 * (0.2 + 0.8 * x - x * x), camber / 0.18 * (0.4 - x))
        c, n = 1 / math.hypot(1, dy), dy / math.hypot(1, dy)
        up.append((x - yt * n, yc + yt * c))
        lo.append((x + yt * n, yc - yt * c))
    return up + lo[-2:0:-1]


def fibre(pts):
    """The largest tension on an outline under the moments (∫σ·x dA, ∫σ·y dA) about its centroid, as a function; and its fill per chord."""
    a = cx = cy = xx = yy = xy = 0.0
    for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
        w = x0 * y1 - x1 * y0
        a, cx, cy = a + w / 2, cx + (x0 + x1) * w / 6, cy + (y0 + y1) * w / 6
        xx, yy, xy = xx + (x0 * x0 + x0 * x1 + x1 * x1) * w / 12, yy + (y0 * y0 + y0 * y1 + y1 * y1) * w / 12, xy + (x0 * y1 + 2 * x0 * y0 + 2 * x1 * y1 + x1 * y0) * w / 24
    cx, cy = cx / a, cy / a
    xx, yy, xy = xx - a * cx * cx, yy - a * cy * cy, xy - a * cx * cy
    det = xx * yy - xy * xy
    return lambda mx, my: max(((mx * yy - my * xy) * (x - cx) + (my * xx - mx * xy) * (y - cy)) / det * (1 if a > 0 else -1) for x, y in pts), abs(a), cx


def rule():
    print("\n4. The break test on the section's axes")
    print("4.1 Two moments on one section: the first fibre's tension under a drag (it pulls the nose and the lower face), each moment given as the share of its own first fibre's limit for that sign, over the larger share")
    forms = [("NACA 0010, no camber", 0.10, 0.0), ("NACA 4410", 0.10, 0.04), ("NACA 6410", 0.10, 0.06), ("NACA 4421, the root's thickness", 0.21, 0.04)]
    fibres = [(name, *fibre(section(t, m)), t) for name, t, m in forms]
    print("    the forms' fills: " + ", ".join(f"{name} {area / t:.3f}" for name, _, area, _, t in fibres) + f" (the sheet's {FILL[0]})")
    print("    flatwise share over edgewise | " + " | ".join(name for name, *_ in fibres) + " | the larger | the root of the squares (exact for an ellipse) | the sum (a rectangle)")
    worst = {}
    for ratio in (0.25, 0.5, 1.0, 1.64, 2.66, 4.3):
        m_e, m_f = (1.0, ratio) if ratio <= 1 else (1 / ratio, 1.0)
        cells = []
        for name, f, _, _, _ in fibres:
            cells.append(f(-m_e / f(-1, 0), -m_f / f(0, -1)))
            lo, hi = worst.get(name, (9, 0))
            worst[name] = min(lo, cells[-1] / math.hypot(m_e, m_f)), max(hi, cells[-1] / math.hypot(m_e, m_f))
        print(f"      {ratio:5.2f}                      | " + " | ".join(f"{c:.3f}" for c in cells) + f" | 1.000 | {math.hypot(m_e, m_f):.3f} | {m_e + m_f:.3f}")
    print("    the first fibre over the root of the squares: " + "; ".join(f"{name} {lo:.2f}–{hi:.2f}" for name, (lo, hi) in worst.items()))
    print("4.2 A force in the disc at an arm: the flatwise share over the edgewise one, tan θ·c/t, and both strengths")
    print("      r mm   | the old sheet's: θ°, c/t, M_e, M_f N·m, flat/edge | the measured blade's: θ°, c/t, M_e, M_f, flat/edge")
    for k in (0, 3, 6, 10, 11, 17, 25, 33, 39):
        row = []
        for s in (OLD, NEW):
            row.append(f"{math.degrees(s.th[k]):5.1f} {s.c[k] / s.t[k]:5.2f} {s.me[k]:6.2f} {s.mf[k]:6.3f} {s.sn[k] / s.cs[k] * s.c[k] / s.t[k]:5.2f}")
        print(f"     {XS[k] * RADIUS * 1e3:6.1f}  | {row[0]}            | {row[1]}")
    print("4.3 The least static force that breaks a station, N (the station), a force at r held:")
    print("      the force                         r mm  | the old sheet: as built | axes, larger | axes, squares | the measured blade: as built | axes, larger | axes, squares [the fill's bound] | axes, sum")
    for label, r, ft, fa in (("in the disc (a drag)", 0.1241, -1, 0), ("in the disc", 0.1099, -1, 0), ("in the disc", 0.0870, -1, 0), ("along the shaft", 0.1241, 0, 1),
                             ("along the shaft", 0.0870, 0, 1), ("a drag and a third of it to the thrust's side", 0.1241, -1, 1 / 3), ("a drag and a third of it to the other side", 0.1241, -1, -1 / 3),
                             ("the lower face's push, normal to the chord at r", 0.1170, None, None)):
        cells = []
        for s in (OLD, NEW):
            f_t, f_a = (ft, fa) if ft is not None else (-s.sn[station(r)], s.cs[station(r)])
            for rl in ("line", "max", "axes"):
                f, k = least(s, r, f_t, f_a, float("inf"), rl)
                cells.append(f"{f:5.0f} ({mm(k)})")
        f_t, f_a = (ft, fa) if ft is not None else (-NEW.sn[station(r)], NEW.cs[station(r)])
        f_b, k_b = least(BOUND, r, f_t, f_a, float("inf"), "axes")
        print(f"      {label:47s} {r * 1e3:5.1f} | " + " | ".join(cells) + f" [{f_b:.0f} ({mm(k_b)})] | {least(NEW, r, f_t, f_a, float('inf'), 'sum')[0]:.0f}")
    print("4.4 The same, each caller's load and time (a force in the disc unless said): the least force that breaks a station, N (the station)")
    print("      the load                                   r mm    τ      | the old sheet, as built | the old sheet on its axes | the measured blade on its axes | [the fill's bound] | the measured blade, as built (1.9h-1 alone)")
    for label, r, taus, ft, fa in (("held: a plough's drag, a jam", 0.1241, (float("inf"),), -1, 0), ("a carve 20 mm deep, its drag", 0.117, (3.6e-3, 0.9e-3), -1, 0),
                                   ("a rod or a branch at 0.9 R", 0.1143, (117e-6,), -1, 0), ("at 0.7 R", 0.0889, (190e-6,), -1, 0), ("at 0.5 R", 0.0635, (290e-6,), -1, 0),
                                   ("a twig at 0.9 R", 0.1143, (81e-6,), -1, 0), ("a stem at 0.5 R (4 mm at 40 m/s)", 0.0635, (100e-6,), -1, 0),
                                   ("the slap at the tip, along the shaft", 0.127, (1.56e-3,), 0, 1), ("a wall's rub at its radius", 0.0917, (1.0e-3,), -1, 0.07 / 0.55),
                                   ("", 0.0386, (1.57e-3,), -1, 0.07 / 0.55)):
        for tau in taus:
            cells = [least(s, r, ft, fa, tau, rl) for s, rl in ((OLD, "line"), (OLD, "axes"), (NEW, "axes"), (BOUND, "axes"), (NEW, "line"))]
            t = "held" if not tau < float("inf") else f"{tau * 1e6:.0f} µs"
            print(f"      {label:42s} {r * 1e3:6.1f} {t:>8s} | " + " | ".join(f"{f:7.0f} ({mm(k)})" for f, k in cells) + f"   as built over the axes, the measured blade ×{cells[4][0] / cells[2][0]:.2f}; the old line over the unit ×{cells[0][0] / cells[2][0]:.2f}")


# --- 5. the carve's axial push -----------------------------------------------------------------------------------------------
def segment(rm, rtip):
    """The disc's part past a chord rm from its hub: its area, its half-arc, and its polar moment over its area, the mean r²."""
    a = math.acos(rm / rtip)
    area, t = rtip * rtip * (a - math.sin(a) * math.cos(a)), math.tan(a)
    return area, a, (rtip ** 4 * a - rm ** 4 * (t + t ** 3 / 3)) / 2 / area


def carve(s, row_p, rho, rm, omega, full=True, feed=0.0, tip=1.0):
    """A blade's pass through a soft face rm from the hub, the body at rest: PropStrikes' carve at its centroid. full: the whole
    frontal band (a face that keeps no groove, a first pass); else the soil a sink of feed (m/s) brought in since the last
    pass, an upper figure: the band's height over the chord across the rim. A dict: r_c, its station, the path, τ, the drag
    (N), the bare axial push (N, at r_c), the held push (N, at the tip: the blade rides on its tip), the tip's spring (N/m) and
    rise (m), the flatwise jump (m/s, at r_c)."""
    rtip = tip * RADIUS
    area, alpha, square = segment(rm, rtip)
    rc = 0.5 * (rm + rtip)
    k, kt = station(rc), station(rtip - 1e-9)
    h = s.c[k] * s.sn[k] + s.t[k] * s.cs[k]
    path = rc * 2 * alpha
    volume = h * area if full else min(h * area, feed / (BLADES * omega / (2 * math.pi)) * h * 2 * math.sqrt(rtip * rtip - rm * rm))
    crushing, fling = row_p * volume, rho * volume * omega ** 2 * square      # each bit of soil flung at the speed it is met at
    # The ride: to pass with its face cutting nothing a section must rise along its own pitch. The tip is longest in the face,
    # 2α of its turn, and rises r_tip·2α·tan θ; the blade's spring along the shaft there is wound by that much at the most.
    stiff, rise = spring(s, rtip, True, omega), rtip * 2 * alpha * s.sn[kt] / s.cs[kt]
    return {"rm": rm, "rc": rc, "k": k, "rtip": rtip, "kt": kt, "path": path, "tau": 2 * alpha / omega, "drag": (crushing + fling) / path,
            "bare": crushing * (s.c[k] * s.cs[k] / h) / path, "held": stiff * rise, "spring": stiff, "rise": rise, "un": omega * rc * s.sn[k]}


def judged(s, c, rule_, push="ride"):
    """A carve's judgement inward of its face. line: model 140's, the drag against M_e. axes: the drag and the face's push along the shaft, at
    r_c, on each station's axes. push "ride" (built): where their whole flatwise moment passes what the ride takes the blade rides its own
    pitch: it carries that alone, the larger of the tip's spring wound by its rise (at the tip) and the flatwise jump's moment (carried
    inboard by Z_f), and its drag lies along its chord, D/cos θ, edgewise. "note": the design's rule, the known-wrong: it rides only where the
    push alone passes that. "bare": it never rides; "none": the drag alone. (station or -1, the share, the flatwise share there)."""
    phi, worst = rate(c["tau"]), (0.0, 0.0)
    for k in range(N - 1, -1, -1):
        x = XS[k] * RADIUS
        if not x < c["rm"]:
            continue
        arm = c["rc"] - x
        ae, af = min(arm, reach(s, k, c["tau"], True, c["k"])), min(arm, reach(s, k, c["tau"], False, c["k"]))
        fa = 0.0 if push == "none" else c["bare"]
        if rule_ == "line":
            edge, flat = c["drag"] * ae, 0.0
        else:
            edge, flat = abs(fa * s.sn[k] - c["drag"] * s.cs[k]) * ae, (fa * s.cs[k] + c["drag"] * s.sn[k]) * af
            ride = max(c["held"] * s.cs[k] * min(c["rtip"] - x, reach(s, k, c["tau"], False, c["kt"])), c["un"] * s.gf[c["k"]] * s.zf[k] / s.zf[c["k"]])
            if push in ("ride", "note") and ride < (flat if push == "ride" else fa * s.cs[k] * af):
                edge, flat = c["drag"] / s.cs[k] * ae, ride
        sh = math.hypot(edge / s.me[k], flat / s.mf[k]) / phi
        if sh > 1:
            return k, sh, flat / s.mf[k] / phi
        worst = max(worst, (sh, flat / s.mf[k] / phi))
    return -1, *worst


def flatwise(s, c, push):
    """The largest flatwise share a rule puts on the blade inboard of the face, whether or not a station breaks, and its station."""
    phi, worst = rate(c["tau"]), (0.0, -1)
    for k in range(N):
        x = XS[k] * RADIUS
        if not x < c["rm"]:
            break
        af = min(c["rc"] - x, reach(s, k, c["tau"], False, c["k"]))
        flat = (c["bare"] * s.cs[k] + c["drag"] * s.sn[k]) * af
        ride = max(c["held"] * s.cs[k] * min(c["rtip"] - x, reach(s, k, c["tau"], False, c["kt"])), c["un"] * s.gf[c["k"]] * s.zf[k] / s.zf[c["k"]])
        if ride < (flat if push == "ride" else c["bare"] * s.cs[k] * af):
            flat = ride
        worst = max(worst, (flat / s.mf[k] / phi, k))
    return worst


def ridden(s, row_p, rho, rm, omega, tip=1.0, dt=2e-7):
    """A blade flown by hand through a face that yields at row_p and does not follow: the flat blade's flatwise bending (40 lumped masses,
    clamped root, explicit). Each station past rm, for as long as its own flatwise speed v is under the one the face comes at it with,
    u_n = ω·x·sin θ, is pressed along its normal by the face's strength and by the soil it throws, (row_p + ρ·(u_n − v)²)·c·Δx, and its
    edge's force, (row_p + ρ·(ω·x)²)·t·Δx against its motion through the face, has (u_n − v)/(ω·x) of itself across the chord. (the largest
    flatwise share inboard of the face at the pass's rate and its station, the mean push N, the tip's rise mm)."""
    rtip = tip * RADIUS
    alpha = math.acos(rm / rtip)
    tau = 2 * alpha / omega
    n = max(k for k in range(N) if XS[k] < tip) + 1
    w, v, m = [0.0] * (n + 2), [0.0] * (n + 2), [0.0] * (n + 2)
    eis = [s.eif[0]] + s.eif[:n]
    masses = [0.0] + [s.mass[k] * (0.5 if k == n - 1 else 1) for k in range(n)]
    past = [False] + [XS[k] * RADIUS > rm for k in range(n)]
    u = [1.0] + [omega * XS[k] * RADIUS for k in range(n)]
    un = [0.0] + [u[k + 1] * s.sn[k] for k in range(n)]
    # A station is in the face only over its own half-arc about the pass's middle, acos(r_m/x)/ω either side.
    half = [0.0] + [math.acos(min(1.0, rm / (XS[k] * RADIUS))) / omega for k in range(n)]
    peak = [0.0] * n
    d2, impulse = DX * DX, 0.0
    for step in range(int(tau / dt)):
        now = step * dt - tau / 2
        m[0] = eis[0] * 2 * w[1] / d2
        for i in range(1, n):
            m[i] = eis[i] * (w[i - 1] - 2 * w[i] + w[i + 1]) / d2
        m[n] = m[n + 1] = 0.0
        for i in range(1, n + 1):
            f = -(m[i - 1] - 2 * m[i] + m[i + 1]) / DX
            left = un[i] - v[i]
            if past[i] and left > 0 and abs(now) < half[i]:
                k = i - 1
                most = ((row_p + rho * left * left) * s.c[k] + (row_p + rho * u[i] ** 2) * s.t[k] * left / u[i]) * DX
                push = min(most, max(0.0, masses[i] * left / dt - f))
                f += push
                impulse += push * dt
            v[i] += f / masses[i] * dt
        for i in range(1, n + 1):
            w[i] += v[i] * dt
        for k in range(n):
            if XS[k] * RADIUS < rm and abs(m[k + 1]) > peak[k]:
                peak[k] = abs(m[k + 1])
    phi = rate(tau)
    worst = max((peak[k] / (s.mf[k] * phi), k) for k in range(n) if XS[k] * RADIUS < rm)
    return worst[0], worst[1], impulse / tau, w[n] * 1e3


def soil(name, moisture="dry"):
    return {k: v["value"] for k, v in SURF["surfaces"][name][moisture].items() if isinstance(v, dict) and "value" in v}


def axial(long_runs):
    print("\n5. The carve's axial push (the lower face pressed along its normal: c·cos θ/h of the drag along the shaft, as PropStrikes gives it to the body)")
    k = station(0.9 * RADIUS)
    h = NEW.c[k] * NEW.sn[k] + NEW.t[k] * NEW.cs[k]
    print(f"   at 0.9 R: chord {NEW.c[k] * 1e3:.2f} mm, θ {math.degrees(NEW.th[k]):.2f}°, frontal height {h * 1e3:.2f} mm: the axial push is {NEW.c[k] * NEW.cs[k] / h:.2f} times the face's and the edge's drag, "
          f"the face's whole push {NEW.c[k] / h:.2f} times, flatwise; M_e over M_f there {NEW.me[k] / NEW.mf[k]:.2f}")
    print(f"   the flatwise speed that bends a section to its strength, M_f/√(EI_f·ρA): {NEW.mf[k] / NEW.gf[k]:.1f} m/s at the sheet's strength, the same at every station and on both axes")
    faces = [(name, mat(name, "crush_strength_pa"), mat(name, "density_kg_m3")) for name in ("timber", "bark", "deadwood")]
    faces += [(name.replace("_", " "), soil(name)["cohesion_pa"] * N_C, soil(name)["bulk_density_kg_m3"]) for name in ("dirt_track", "dry_crust", "meadow_sod")]
    print("5.1 A whole frontal band carved in one pass (a face that keeps no groove, or a first pass), the measured blade; shares of the strength at the pass's rate, and the station that breaks:")
    print("      the face          rpm   bite mm | τ ms  drag N | bare push N | the tip's spring N/m, rise mm, held push N | jump m/s | as built to model 140 | with the bare push | the design's rule: the push alone decides (the known-wrong) | built: the whole flatwise load decides [the fill's bound]")
    cell = lambda z: f"{z[1]:5.2f} {mm(z[0]) if z[0] >= 0 else '':>8s}"
    for name, p, rho in faces:
        for rpm, bite in ((7768, 0.003), (7768, 0.010), (7768, 0.020), (4516, 0.020), (1094, 0.020), (1094, 0.040)):
            omega, rm = rpm / RPM, RADIUS - bite
            c = carve(NEW, p, rho, rm, omega)
            print(f"      {name:11s} {rpm:6d} {bite * 1e3:6.0f}    | {c['tau'] * 1e3:5.2f} {c['drag']:6.1f} | {c['bare']:9.1f}   | {c['spring']:6.0f} {c['rise'] * 1e3:6.1f} {c['held']:8.1f}"
                  f"                   | {c['un']:6.1f}   | {cell(judged(NEW, c, 'line'))} | {cell(judged(NEW, c, 'axes', 'bare'))}     | {cell(judged(NEW, c, 'axes', 'note'))}"
                  f"     | {cell(judged(NEW, c, 'axes'))} [{cell(judged(BOUND, carve(BOUND, p, rho, rm, omega), 'axes')).strip()}]")
    if long_runs:
        print("5.2 The same passes flown by hand: the flat blade's flatwise bending against a face that yields and does not follow, the soil it throws and its edge's force by its own motion through the face")
        print("      the face          rpm   bite mm | the beam: worst flatwise share, where, the mean push N, the tip's rise mm | the largest flatwise share: built, where | the design's rule, where | the beam over the built law, over the design's")
        ratios = []
        for name, p, rho in faces:
            for rpm, bite in ((7768, 0.003), (7768, 0.010), (7768, 0.020), (4516, 0.010), (4516, 0.020), (4516, 0.040), (1094, 0.020), (1094, 0.040)):
                if name in ("bark", "deadwood") and (rpm, bite) != (7768, 0.010):
                    continue
                omega, rm = rpm / RPM, RADIUS - bite
                c = carve(NEW, p, rho, rm, omega)
                sh, kk, push, rise = ridden(NEW, p, rho, rm, omega)
                (built, kb), (note, kn) = flatwise(NEW, c, "ride"), flatwise(NEW, c, "note")
                ratios.append((name in ("timber", "bark", "deadwood"), sh / built, sh / note))
                print(f"      {name:11s} {rpm:6d} {bite * 1e3:6.0f}    | {sh:.2f} at {mm(kk):>8s}, {push:6.1f} N, {rise:5.1f} mm | {built:.2f} at {mm(kb):>8s} | {note:.2f} at {mm(kn):>8s} | ×{sh / built:.2f}, ×{sh / note:.2f}")
        for wood, label in ((True, "wood"), (False, "soil")):
            rows = [z for z in ratios if z[0] == wood]
            print(f"      in {label} the beam over the built law: ×{min(z[1] for z in rows):.2f} to ×{max(z[1] for z in rows):.2f}; over the design's rule ×{min(z[2] for z in rows):.2f} to ×{max(z[2] for z in rows):.2f}")
    print("5.3 A milling rotor in its groove (only the soil the sink brought in since the last pass; the band's height over the rim's chord: an upper figure)")
    print("      soil         rpm   depth mm  sink m/s | drag N | bare push N | held push N | the old sheet as built: share | the unit: share")
    worst = {}
    for name in ("dry_crust", "meadow_sod", "dirt_track", "yard_litter", "crater_spoil"):
        sl = soil(name)
        p, rho = sl["cohesion_pa"] * N_C, sl["bulk_density_kg_m3"]
        for rpm in (3070, 5315, 7768):
            for depth in (0.010, 0.020, 0.040):
                for feed in (0.025, 0.1, 0.3, 1.0):
                    omega, rm = rpm / RPM, RADIUS - depth
                    c = carve(NEW, p, rho, rm, omega, False, feed)
                    line, unit = judged(OLD, carve(OLD, p, rho, rm, omega, False, feed), "line"), judged(NEW, c, "axes")
                    w = worst.setdefault(name, [0.0, 0.0, 0, 0])
                    w[0], w[1] = max(w[0], line[1]), max(w[1], unit[1])
                    w[2] += line[0] < 0 <= unit[0]
                    w[3] += 1
                    if (rpm, depth) == (5315, 0.020):
                        print(f"      {name:12s} {rpm:5d} {depth * 1e3:6.0f} {feed:9.3f}    | {c['drag']:6.2f} | {c['bare']:8.2f}    | {c['held']:8.2f}    | {line[1]:.4f}          | {unit[1]:.4f}")
    for name, w in worst.items():
        print(f"      {name:12s} over {w[3]} cells (3,070, 5,315 and 7,768 rpm; 10, 20 and 40 mm; 0.025 to 1 m/s): the largest share as built {w[0]:.3f}, by the unit {w[1]:.3f}; "
              f"carves that hold as built and break by the unit: {w[2]}")
    print("5.4 A first pass into uncut soil (the whole band, the body at rest): the rotor's speed from which it breaks a blade, rpm: the old sheet as built | the measured blade: as built (138 to 140), the design's rule, built [the fill's bound] (its drag there, N)")
    print("      upper figures: the drag is the whole frontal band's, and a blade that rides slits its edge's kerf alone (5.6)")
    for name in ("dry_crust", "meadow_sod", "dirt_track", "crater_spoil"):
        sl = soil(name)
        p, rho = sl["cohesion_pa"] * N_C, sl["bulk_density_kg_m3"]
        cols = []
        for depth in (0.005, 0.010, 0.020, 0.040):
            out = []
            for z, rl, push in ((OLD, "line", ""), (NEW, "line", ""), (NEW, "axes", "note"), (NEW, "axes", "ride"), (BOUND, "axes", "ride")):
                lo, hi = 500.0, 30000.0
                for _ in range(40):
                    mid = 0.5 * (lo + hi)
                    lo, hi = (lo, mid) if judged(z, carve(z, p, rho, RADIUS - depth, mid / RPM), rl, push)[0] >= 0 else (mid, hi)
                out.append((hi, carve(z, p, rho, RADIUS - depth, hi / RPM)["drag"]))
            cols.append(f"{depth * 1e3:.0f} mm {out[0][0]:.0f} | {out[1][0]:.0f}, {out[2][0]:.0f}, {out[3][0]:.0f} [{out[4][0]:.0f}] ({out[3][1]:.0f} N)")
        print(f"      {name:12s}: " + "; ".join(cols))
    print("5.5 The soil's inertia on the lower face, ρ·(u·sin θ)², against its bearing c·N_c, and what the drag, resolved on the pitch, puts flatwise at r_c against the bare push and the held push (20 mm deep)")
    for name in ("dry_crust", "meadow_sod", "dirt_track", "crater_spoil"):
        sl = soil(name)
        p, rho, cols = sl["cohesion_pa"] * N_C, sl["bulk_density_kg_m3"], []
        for rpm in (1094, 4516, 7768):
            c = carve(NEW, p, rho, RADIUS - 0.020, rpm / RPM)
            cols.append(f"{rpm} rpm {rho * c['un'] ** 2 / 1e3:.0f} kPa, {c['drag'] * NEW.sn[c['k']]:.0f} N against {c['bare']:.0f} and {c['held']:.0f}")
        print(f"      {name:12s} ({p / 1e3:.0f} kPa): " + "; ".join(cols))
    print("5.6 What the carve's energy unit would move: a riding blade slits its edge's kerf, t·cos θ of the band's height, where the pass charges the whole band's drag. With the drag at that share, the rotor's speed from which a first pass 20 mm deep breaks a blade, rpm:")
    k = station(RADIUS - 0.010)
    kerf = NEW.t[k] * NEW.cs[k] / (NEW.c[k] * NEW.sn[k] + NEW.t[k] * NEW.cs[k])
    cols = []
    for name in ("dry_crust", "meadow_sod", "dirt_track", "crater_spoil"):
        sl = soil(name)
        lo, hi = 500.0, 60000.0
        for _ in range(40):
            mid = 0.5 * (lo + hi)
            c = carve(NEW, sl["cohesion_pa"] * N_C, sl["bulk_density_kg_m3"], RADIUS - 0.020, mid / RPM)
            whole = flatwise(NEW, c, "ride")            # it rides by its whole load; riding, its edge's kerf is all it cuts
            c["drag"] *= kerf
            phi = rate(c["tau"])
            share_ = max(math.hypot(c["drag"] / NEW.cs[j] * min(c["rc"] - XS[j] * RADIUS, reach(NEW, j, c["tau"], True, c["k"])) / NEW.me[j] / phi, whole[0] if j == whole[1] else 0.0)
                         for j in range(N) if XS[j] * RADIUS < c["rm"])
            lo, hi = (lo, mid) if share_ > 1 else (mid, hi)
        cols.append(f"{name} {hi:.0f}")
    print(f"      at {XS[k] * RADIUS * 1e3:.1f} mm the kerf is {100 * kerf:.0f} % of the band: " + ", ".join(cols))


# --- 6. what moves -----------------------------------------------------------------------------------------------------------
def stone_push(s, k, w_stone, u, f=1.0):
    """1.9b's stone on a blade that does not give: mass, force, time, bounce, the crush force."""
    ms = PARTICLE * math.pi * w_stone ** 3 / 6
    crush0 = SIGMA_C * f * s.t[k] * w_stone
    crush = crush0 * rate(max(ms * u / crush0, s.c[k] / C_SHEAR))
    elastic = u * math.sqrt(E * w_stone * ms)
    if elastic < crush:
        return ms, elastic, math.pi * math.sqrt(ms / (E * w_stone)), True
    return ms, crush, ms * u / crush, False


def meet(s, r, u, w_stone, rule_, f=1.0, tip=1.0):
    """1.9b's Meet: the stone's push through Breaks, held to what its speed imposes. line: as built (edgewise alone). axes: the
    push and the speed both in the disc, resolved on each station's axes, the edgewise jump carried inboard by Z_e and the
    flatwise one by Z_f. (station or -1, share)."""
    ks = station(r)
    ms, force, tau, bounce = stone_push(s, ks, w_stone, u, f)
    phi, worst = rate(tau) * f, 0.0
    for k in range(ks, -1, -1):
        x = XS[k] * RADIUS
        if not x < r or not XS[k] < tip:
            continue
        arm = r - x
        if rule_ == "line":
            sh = min(force * min(arm, reach(s, k, tau, True, ks)), u * s.ge[ks] * s.ze[k] / s.ze[ks]) / (s.me[k] * phi)
        else:
            cap = (u * s.cs[k] * s.ge[ks] * s.ze[k] / s.ze[ks], u * s.sn[k] * s.gf[ks] * s.zf[k] / s.zf[ks])
            sh = share(s, k, -force, 0.0, min(arm, reach(s, k, tau, True, ks)), min(arm, reach(s, k, tau, False, ks)), "axes", cap) / phi
        if sh > 1:
            return k, sh
        worst = max(worst, sh)
    return -1, worst


def stones():
    print("\n6.1 The stones (1.9b's law, ported from its branch's hand; its literals are StoneTests')")
    hits = [XS[k] * RADIUS + 0.001 for k in (37, 36, 34, 30, 22)]
    speed = OLD.me[30] * rate(50e-6) / OLD.ge[30]
    print(f"   the speed that bends any section to its mean strength edgewise, M_e·φ(50 µs)/√(EI·ρA): {speed:.1f} m/s (1.9b's 69.2); flatwise the same, {OLD.mf[30] * rate(50e-6) / OLD.gf[30]:.1f} m/s: "
          f"on the axes with the squares' rule a jump of u in the disc is u/{speed:.1f} of the strength at the hit whatever the pitch (cos² + sin²)")
    print("   an 11 mm stone met 1 mm outboard of a station's middle: the share, or where it breaks | 1.9b as built (the old sheet) | on the axes, the old sheet | the measured blade")
    for rpm in (5315, 7768):
        for r in hits:
            u = rpm / RPM * r
            cells = [meet(s, r, u, 0.011, rl) for s, rl in ((OLD, "line"), (OLD, "axes"), (NEW, "axes"))]
            print(f"     {rpm:5d} rpm {r * 1e3:6.1f} mm {u:6.1f} m/s | " + " | ".join(f"{'breaks at ' + mm(k) if k >= 0 else 'holds'}, {sh:.2f}" for k, sh in cells))
    print("   the least speed at which an 11 mm stone breaks a whole blade of mean strength, m/s (to 0.5), and on the weakest blade (0.88):")
    for r in (0.124, 0.118, 0.101):
        row = []
        for s, rl in ((OLD, "line"), (OLD, "axes"), (NEW, "axes")):
            for f in (1.0, 1 - STRENGTH_BOUND):
                u = 20.0
                while meet(s, r, u, 0.011, rl, f)[0] < 0 and u < 300:
                    u += 0.5
                row.append(f"{u:.1f}")
        print(f"     {r * 1e3:.0f} mm: as built {row[0]} ({row[1]}); on the axes, the old sheet {row[2]} ({row[3]}); the measured blade {row[4]} ({row[5]})")
    print("   a 3.5 mm stone at 5,315 and 7,768 rpm, the same stations:")
    for rpm in (5315, 7768):
        print(f"     {rpm} rpm: " + "; ".join(f"{r * 1e3:.1f} mm " + " / ".join(f"{sh:.2f}{'*' if k >= 0 else ''}" for k, sh in (meet(s, r, rpm / RPM * r, 0.0035, rl) for s, rl in ((OLD, "line"), (NEW, "axes"))))
                                           for r in [XS[39] * RADIUS + 0.001, XS[38] * RADIUS + 0.001] + hits[:3]) + "   (* breaks)")
    # where a mid-span hit's moment, carried inboard by the taper, meets the root's stations
    print("   a mid-span hit carried inboard to the root's stations (the speed's limit by Z): the largest share inboard of 45 mm for an 11 mm stone at 11,912 rpm, as built / the unit:")
    row, inner = [], [k for k in range(N) if XS[k] * RADIUS <= ROOT_ROWS]
    for r in (0.0535, 0.0635, 0.0735, 0.0870):
        u = 11912 / RPM * r
        out = []
        for s, rl in ((OLD, "line"), (NEW, "axes")):
            ks = station(r)
            ms, force, tau, bounce = stone_push(s, ks, 0.011, u)
            phi, best = rate(tau), 0.0
            for k in inner:
                arm = r - XS[k] * RADIUS
                if rl == "line":
                    sh = min(force * min(arm, reach(s, k, tau, True, ks)), u * s.ge[ks] * s.ze[k] / s.ze[ks]) / (s.me[k] * phi)
                else:
                    cap = (u * s.cs[k] * s.ge[ks] * s.ze[k] / s.ze[ks], u * s.sn[k] * s.gf[ks] * s.zf[k] / s.zf[ks])
                    sh = share(s, k, -force, 0.0, min(arm, reach(s, k, tau, True, ks)), min(arm, reach(s, k, tau, False, ks)), "axes", cap) / phi
                best = max(best, sh)
            out.append(f"{best:.2f}")
        row.append(f"{r * 1e3:.1f} mm {out[0]} / {out[1]}")
    print("     " + "; ".join(row))


def wound(s, rm, phi, rule_):
    """1.9c's Wound: the most bending energy a blade holds under a drag at rm, ½·F²·Σ arm²·Δx/EI at the drag that breaks its
    first station; on the axes the give is the pitched section's and the drag the rule's."""
    inner_ = [k for k in range(N) if XS[k] * RADIUS < rm]
    if not inner_:
        return 0.0
    if rule_ == "line":
        most = min(s.me[k] * phi / (rm - XS[k] * RADIUS) for k in inner_)
        return 0.5 * most ** 2 * sum((rm - XS[k] * RADIUS) ** 2 * DX / s.eie[k] for k in inner_)
    most = min(phi / share(s, k, -1.0, 0.0, rm - XS[k] * RADIUS, rm - XS[k] * RADIUS, "axes") for k in inner_)
    return 0.5 * most ** 2 * sum((rm - XS[k] * RADIUS) ** 2 * DX * (s.cs[k] ** 2 / s.eie[k] + s.sn[k] ** 2 / s.eif[k]) for k in inner_)


def crush_pass(s, tip, rm, omega, tilt, energy, rule_, sign=1.0):
    """1.9c's pass at a hard face rm from the hub (ported from its branch's hand, w27_strikes.py crush_pass): the ride, the fold,
    the break by Breaks, the crush. The break step takes the face's friction against the blade's motion and its normal's
    part along the shaft (sign: to the thrust's side or the other). (new tip r/R, work J, mode, force N, G, the share)."""
    mu = mat("masonry", "friction_kinetic")
    rtip = tip * RADIUS
    alpha = math.acos(rm / rtip)
    tau = alpha / omega
    phi = rate(tau)
    km = station(rm)
    force = SIGMA_C * phi * s.area[km]
    slope = math.sqrt(1 - tilt * tilt)
    bite = rtip - rm
    short = sum(max(0.0, min((XS[k] + SPAN / 2) * RADIUS, rm) - (XS[k] - SPAN / 2) * RADIUS) / (E * s.area[k]) for k in range(N))
    rides = bite / short / slope < force
    force = min(force, bite / short / slope)
    tension = omega * omega * sum(s.mass[k] * XS[k] * RADIUS for k in range(km, N) if XS[k] < tip)
    push = force * slope - tension
    growth = push * tau / (4 * math.sqrt(s.eif[km] * s.line[km])) if push > 0 else 0.0
    part = math.sqrt(FOLD_GROWTH / growth) if growth > FOLD_GROWTH else 1.0
    k_brk, sh = breaks(s, tip, rm, -mu * force * part, sign * force * part * tilt, tau * part, rule_)
    crush = fric = 0.0
    for k in range(km, N):
        lo, hi = max((XS[k] - SPAN / 2) * RADIUS, rm), min((XS[k] + SPAN / 2) * RADIUS, rtip)
        if hi <= lo:
            continue
        crush += SIGMA_C * phi * s.area[k] * (hi - lo)
        fric += mu * SIGMA_C * phi * s.area[k] * 0.5 * (lo + hi) * (math.acos(rm / hi) - math.acos(rm / lo))
    kb, mode = k_brk, "break"
    if k_brk < 0 and part < 1:
        half = math.pi * math.sqrt(2 * s.eif[km] / (push * part))
        kb, mode = km, "fold"
        while XS[kb] * RADIUS >= rm - half and kb > 0:
            kb -= 1
        rides = force * slope * bite * (1 - (1 - part) ** 3) / 3 < GC * s.area[kb]
    most = wound(s, rm, rate(tau * part), rule_) / (mu * omega * rm)
    if k_brk < 0 and rides:
        given = min(force * part * (2 - part) * tau, most)
        work, new, mode = mu * given * omega * rm, tip, "ride"
    elif kb < 0:
        work, new, mode = crush + fric, rm / RADIUS, "crush"
    else:
        until = part / (sh if k_brk >= 0 else 1.0)
        given = min(0.5 * force * until * until * tau, most)
        work, new = GC * s.area[kb] + mu * given * omega * rm, XS[kb]
    if work > energy:
        return tip, energy, "jam", force * part, growth, sh
    return new, work, mode, force * part, growth, sh


def wall():
    print("\n6.2 The wall (1.9c's pass, ported from its branch's hand; masonry, μ_k {:.2f}): the tip after, mm, and the pass's work".format(mat("masonry", "friction_kinetic")))
    print("   the graze, the rim p into the face, sin β 0.05, a whole blade | 1.9c as built on the old sheet | as built on the measured blade | on the axes, the old sheet: its normal's part to the thrust's side / the other | the measured blade: the same two")
    flips = {"old": [], "new": []}
    for rpm in (4516, 7768):
        omega = rpm / RPM
        energy = 0.5 * J_ROTOR * omega * omega
        for p in (0.001, 0.003, 0.005, 0.008, 0.013, 0.020):
            rm = RADIUS - p
            cells = [crush_pass(z, 1.0, rm, omega, 0.05, energy, "line") for z in (OLD, NEW)]
            for s, key in ((OLD, "old"), (NEW, "new")):
                for sg in (1.0, -1.0):
                    c = crush_pass(s, 1.0, rm, omega, 0.05, energy, "axes", sg)
                    cells.append(c)
                    if c[2] == "break" and cells[key == "new"][2] != "break":
                        flips[key].append((p, XS[station(c[0] * RADIUS)] * RADIUS))
            print(f"     {rpm:5d} rpm {p * 1e3:4.0f} mm, {cells[0][3]:5.0f} N | " + " | ".join(f"{c[2]:>5s} {c[0] * RADIUS * 1e3:6.1f} {c[1]:5.2f} J ({c[5]:.2f})" for c in cells))
    for key, label in (("old", "the old sheet"), ("new", "the measured blade")):
        f = flips[key]
        print(f"   grazes that fold or ride as built and break on the axes, {label}: " + (f"{len(f)} of 24, from {min(p for p, _ in f) * 1e3:.0f} mm of bite, breaking "
              f"{min(x for _, x in f) * 1e3:.1f}–{max(x for _, x in f) * 1e3:.1f} mm from the hub" if f else "none"))
    for z in (BOUND,):
        n = [(p, sg) for rpm in (4516, 7768) for p in (0.001, 0.003, 0.005, 0.008, 0.013, 0.020) for sg in (1.0, -1.0)
             if crush_pass(z, 1.0, RADIUS - p, rpm / RPM, 0.05, 0.5 * J_ROTOR * (rpm / RPM) ** 2, "axes", sg)[2] == "break"
             and crush_pass(z, 1.0, RADIUS - p, rpm / RPM, 0.05, 0.5 * J_ROTOR * (rpm / RPM) ** 2, "line")[2] != "break"]
        print(f"   the same count on {z.name}: {len(n)} of 24" + (f", from {min(p for p, _ in n) * 1e3:.0f} mm of bite" if n else ""))
    print("   10 m/s into masonry at 7,300 rpm, sin β 0.07, the faces of fb --strike-one wall 10 1, blade after blade (the tips carried on):")
    for label, s, rl, sg in (("1.9c as built, the old sheet", OLD, "line", 1.0), ("as built, the measured blade", NEW, "line", 1.0), ("the old sheet on its axes", OLD, "axes", 1.0), ("the measured blade on its axes", NEW, "axes", 1.0), ("the measured blade, the other side", NEW, "axes", -1.0)):
        omega = 7300 / RPM
        tips, energy, out = [1.0] * BLADES, 0.5 * J_ROTOR * omega * omega, []
        for i, rm in enumerate((0.1199, 0.0917, 0.0643, 0.0386, 0.0154)):
            b = i % BLADES
            if rm >= tips[b] * RADIUS:
                out.append("clear")
                continue
            new, work, mode, force, growth, sh = crush_pass(s, tips[b], max(rm, ROOT_R + 1e-6), omega, 0.07, energy, rl, sg)
            tips[b] = new
            energy = max(energy - work, 0.0)
            out.append(f"{mode} {new * RADIUS * 1e3:.1f} mm {work:.2f} J")
        whole = sum(s.c[k] * XS[k] ** 2 for k in range(N))
        left = sum(sum(s.c[k] * XS[k] ** 2 for k in range(N) if XS[k] < t) for t in tips) / (BLADES * whole)
        print(f"     {label:30s}: " + "; ".join(out) + f"; the elements' thrust left {left:.2f}")


def touch():
    """A rim that comes to a masonry face at a speed and stays with it, blade after blade: what each pass takes from the rotor and, by its push over
    the pass, from the drone's way in. No motor, no pilot: the rotor lives on what it held."""
    mu, mass, omega0 = mat("masonry", "friction_kinetic"), 4.83, 7080 / RPM    # drone.json's nominal loadout; the grazes' rotor as it touches
    held = 0.5 * J_ROTOR * omega0 * omega0
    print(f"\n6.2b A touch and an edge: the {mass} kg drone's rim into masonry at a speed, sin β 0.012, the rotor at 7,080 rpm with its {held:.1f} J and no motor, over 0.2 s")
    for speed, label in ((0.08, "the touch the graze's pilot asks"), (2.2, "the graze's own speed, into a wall's edge across its way")):
        for rule_, sign, side in (("line", 1.0, "as built to model 140"), ("axes", 1.0, "on the axes, the face leaning to the thrust's side"), ("axes", -1.0, "on the axes, the other side")):
            omega, energy, v, t, bite, tips, passes, state = omega0, held, speed, 0.0, 0.0003, [1.0] * BLADES, 0, "still turning"
            for i in range(200):
                b, rm = i % BLADES, RADIUS - bite
                if rm < tips[b] * RADIUS:
                    new, work, mode, _, _, _ = crush_pass(NEW, tips[b], rm, omega, 0.012, energy, rule_, sign)
                    snapped = GC * NEW.area[station(new * RADIUS)] if mode in ("break", "fold") else 0.0
                    v -= (work - snapped) / (mu * omega * rm) / mass    # the push whose friction the rotor paid
                    tips[b], energy, passes = new, energy - work, passes + 1
                    if mode == "jam":
                        state = "stopped"
                        break
                    omega = math.sqrt(2 * energy / J_ROTOR)
                step = 2 * math.pi / BLADES / omega
                if t + step > 0.2:
                    break
                t, bite = t + step, bite + v * step
            print(f"     {speed:4.2f} m/s, {label}, {side}: {passes} passes in {t * 1e3:.0f} ms, the rotor {state} with {energy if state != 'stopped' else 0:.1f} J, the drone still closing at {v:.2f} m/s; "
                  f"blades {', '.join(f'{x * RADIUS * 1e3:.0f}' for x in tips)} mm")


def stubs():
    print("\n6.3 A stub at the hub and the shaft")
    d = INT["shaft_diameter_m"]
    lower, upper = INT["bearing_heights_m"]
    lever = INT["hub_height_m"] - upper
    brk = 16 / (3 * math.pi) * INT["shaft_ultimate_pa"] * math.pi * d ** 3 / 32 / lever
    mu = mat("masonry", "friction_kinetic")
    print(f"   the shaft breaks under a side force at the hub of {brk:.0f} N (2.4). A stub's end pressed on a face: its section's crush σ_c·φ·A, the column it passes its hub, and the push at which")
    print("   the face's rub (μ times it, in the disc) breaks the stub at its root station, at 7,300 rpm (φ at a 1 ms pass)")
    print("      stub's tip mm, face at mm | the old sheet: crush N, column N, the rub breaks the root at a push of N: as built / on its axes | the measured blade: the same [the fill's bound's crush]")
    phi = rate(1e-3)
    for kt in (2, 3, 4, 6, 8):
        tip = XS[kt] + SPAN / 2
        rm = tip * RADIUS - 0.002
        km = station(rm)
        row = []
        for s in (OLD, NEW):
            crush = SIGMA_C * phi * s.area[km]
            col = math.pi ** 2 * min(s.eif[k] for k in range(km + 1)) / (4 * rm * rm) + (7300 / RPM) ** 2 * lost(s)[1]
            arm = rm - XS[0] * RADIUS
            a = s.me[0] * phi / (arm * mu)
            b = phi / (share(s, 0, -mu, 0.0, arm, arm, "axes"))
            row.append(f"{crush:6.0f} {col:6.0f} {a:6.0f} / {b:6.0f}")
        print(f"      {tip * RADIUS * 1e3:5.1f}  {rm * 1e3:5.1f}             | {row[0]}                         | {row[1]} [{SIGMA_C * phi * BOUND.area[km]:.0f}]")
    tau_s = 0.55 * 127e6     # A: a short stub's shear strength, 0.55 of BASF's conditioned stress at break in tension (127 MPa, P)
    print(f"   not in the law: a stub shorter than its chord shears before it bends, at about {tau_s / 1e6:.0f} MPa (A) over its section: {tau_s * OLD.area[2]:.0f} N on the old sheet, {tau_s * NEW.area[2]:.0f} N on the measured blade")


def landing():
    print("\n6.4 A tipped landing at the idle (1,094 rpm, the tip at {:.1f} m/s): a blade's pass through uncut soil, the whole frontal band (55 passes a second: 18 mm of sink a pass at 1 m/s)".format(1094 / RPM * RADIUS))
    print("      soil         depth mm | τ ms  drag N  bare push N  held push N | as built (the old sheet): share | the unit, the measured blade: share, where [the fill's bound]")
    omega = 1094 / RPM
    for name in ("meadow_sod", "dry_crust", "dirt_track"):
        sl = soil(name)
        p, rho = sl["cohesion_pa"] * N_C, sl["bulk_density_kg_m3"]
        for depth in (0.010, 0.020, 0.040, 0.060):
            rm = RADIUS - depth
            c = carve(NEW, p, rho, rm, omega)
            line, unit = judged(OLD, carve(OLD, p, rho, rm, omega), "line"), judged(NEW, c, "axes")
            band = [f"{judged(z, carve(z, p, rho, rm, omega), 'axes')[1]:.2f}" for z in (BOUND,)]
            print(f"      {name:12s} {depth * 1e3:5.0f}    | {c['tau'] * 1e3:5.1f} {c['drag']:6.1f} {c['bare']:9.1f} {c['held']:11.1f}     | {line[1]:.3f}                             | {unit[1]:.3f} {mm(unit[0]) if unit[0] >= 0 else '(holds)'} [{'–'.join(band)}]")
    # the slap on a hard face (asphalt): the tip's flap spring and modal mass (the line's law), judged along the shaft
    print("   the slap of a tip over asphalt at the idle (PropStrikes' bend branch: u·√(k_f·m_tip), u the tip's speed along the shaft's side of the face), share of the strength:")
    for u in (1.0, 3.0, 6.0):
        cells = []
        for z, rl in ((OLD, "line"), (NEW, "line"), (NEW, "axes"), (BOUND, "axes")):
            inertia = lost(z)[2]
            kf, mtip = inertia * ((2 * math.pi * FLAP_HZ) ** 2 + (SOUTHWELL - 1) * omega * omega) / RADIUS ** 2, inertia / RADIUS ** 2
            cells.append((u * math.sqrt(kf * mtip), breaks(z, 1.0, RADIUS, 0.0, u * math.sqrt(kf * mtip), math.pi / (2 * math.sqrt(kf / mtip)), rl)[1]))
        print(f"      a flatwise approach of {u:.0f} m/s: the old sheet as built {cells[0][0]:.1f} N, {cells[0][1]:.2f}; the measured blade {cells[1][0]:.1f} N, {cells[1][1]:.2f} as built, {cells[2][1]:.2f} on its axes [{cells[3][1]:.2f}]")


def rest():
    print("\n6.5 A blade at rest pressed into soil (RestDamage: held, the pair's force on the section's axes at the loaded station)")
    print("   the ground's push along the shaft with its friction against a slide in the disc (μ 0.5), at r: the least push that breaks a station, N (the station)")
    print("      r mm  | as built (the loaded station's axes carried to every station, the larger) | the unit (each station's own axes, the squares), the old sheet | the measured blade [the fill's bound]")
    for r in (0.1241, 0.117, 0.100, 0.075, 0.050):
        row = []
        ks = station(r)
        for s, rl in ((OLD, "line"), (OLD, "axes"), (NEW, "axes")):
            if rl == "line":
                # RestLoad's Flat and Edge are the force on the loaded station's axes; Breaks takes their sizes to every station.
                ft, fa = -0.5, 1.0
                e, f = abs(ft * s.cs[ks] + fa * s.sn[ks]), abs(fa * s.cs[ks] - ft * s.sn[ks])
                best = max((max(e * (r - XS[k] * RADIUS) / s.me[k], f * (r - XS[k] * RADIUS) / s.mf[k]), k) for k in range(N) if XS[k] * RADIUS < r)
                row.append(f"{1 / best[0]:6.1f} ({mm(best[1])})")
            else:
                f, k = least(s, r, -0.5, 1.0, float("inf"), "axes")
                row.append(f"{f / math.hypot(0.5, 1.0):6.1f} ({mm(k)})")
        band = f"{least(BOUND, r, -0.5, 1.0, float('inf'), 'axes')[0] / math.hypot(0.5, 1.0):.1f}"
        print(f"      {r * 1e3:5.1f} | {row[0]}                                                        | {row[1]}                                        | {row[2]} [{band}]")
    print("   what a soil can press on a blade lying in it: c·N_c over the blade's lower face from r_in to the tip, at the middle of that span, N, and its share by the unit on the measured blade:")
    for name in ("meadow_sod", "dry_crust", "dirt_track"):
        p = soil(name)["cohesion_pa"] * N_C
        cols = []
        for rin in (0.107, 0.087, 0.060):
            ks = [k for k in range(N) if XS[k] * RADIUS > rin]
            push = sum(p * NEW.c[k] * DX for k in ks)
            rc = 0.5 * (rin + RADIUS)
            f, k = least(NEW, rc, 0.0, 1.0, float("inf"), "axes")
            ks_ = station(rc)
            built = max(push * abs(OLD.cs[ks_]) * (rc - XS[j] * RADIUS) / OLD.mf[j] for j in range(N) if XS[j] * RADIUS < rc)
            cols.append(f"from {rin * 1e3:.0f} mm {push:.0f} N, {push / f:.2f} (as built {built:.2f})")
        print(f"      {name:12s} ({p / 1e3:.0f} kPa): " + "; ".join(cols))


# --- 7. the unit's literals ---------------------------------------------------------------------------------------------------
def literals():
    print("\n7. 1.9h-2's test literals (PitchTests, on the sheet as it flies; the known-wrong is the law as built on the same sheet)")
    for label, r, ft, fa in (("a drag at 124.1 mm", 0.1241, -1, 0), ("a push along the shaft at 124.1 mm", 0.1241, 0, 1), ("a drag at 87.0 mm", 0.0870, -1, 0)):
        a, b = least(NEW, r, ft, fa, float("inf"), "axes"), least(NEW, r, ft, fa, float("inf"), "line")
        print(f"   AForceIsJudgedOnTheSectionsAxes, {label}: breaks at {a[0]:.1f} N at {mm(a[1])}; the known-wrong {b[0]:.1f} N at {mm(b[1])}")
    k = 0
    arm = 0.1241 - XS[k] * RADIUS
    e, f = 100 * NEW.cs[k] * arm / NEW.me[k], 100 * NEW.sn[k] * arm / NEW.mf[k]
    print(f"   TwoMomentsJoinAsTheRootOfTheirSquares: 100 N in the disc at 124.1 mm loads the root station {e:.4f} edgewise and {f:.4f} flatwise: {math.hypot(e, f):.4f} of its strength")
    for sg, label in ((1, "to the thrust's side"), (-1, "to the other side")):
        e, f = abs(-100 * NEW.cs[k] + sg * 50 * NEW.sn[k]) * arm / NEW.me[k], abs(sg * 50 * NEW.cs[k] + 100 * NEW.sn[k]) * arm / NEW.mf[k]
        print(f"   TheSignsCount, a 100 N drag with 50 N along the shaft {label}: edgewise {e:.4f}, flatwise {f:.4f}: {math.hypot(e, f):.4f}")
    for name, key, rpm, bite in (("timber", None, 7768, 0.003), ("timber", None, 7768, 0.010), ("bark", None, 7768, 0.010), ("dirt track", "dirt_track", 1094, 0.040), ("dirt track", "dirt_track", 4516, 0.020),
                                 ("dirt track", "dirt_track", 7768, 0.010), ("dry crust", "dry_crust", 7768, 0.010), ("sod", "meadow_sod", 1094, 0.020)):
        p, rho = (soil(key)["cohesion_pa"] * N_C, soil(key)["bulk_density_kg_m3"]) if key else (mat(name, "crush_strength_pa"), mat(name, "density_kg_m3"))
        c = carve(NEW, p, rho, RADIUS - bite, rpm / RPM)
        rd, br, al, nt = (judged(NEW, c, "axes", z) for z in ("ride", "bare", "none", "note"))
        tail = lambda z: f"{z[1]:.4f}" + (" breaks at " + mm(z[0]) if z[0] >= 0 else "")
        print(f"   ACarvesPushIsHeldByTheBladesFlap, {name} {bite * 1e3:.0f} mm at {rpm} rpm: drag {c['drag']:.2f} N at {c['rc'] * 1e3:.1f} mm, bare push {c['bare']:.2f} N, the tip's spring {c['spring']:.1f} N/m, "
              f"its rise {c['rise'] * 1e3:.3f} mm, held {c['held']:.3f} N, jump {c['un']:.3f} m/s: share {tail(rd)}; the known-wrongs: model 140's {tail(judged(NEW, c, 'line'))}, the design's rule {tail(nt)}, the drag alone {tail(al)}, with the bare push {tail(br)}")
    for rpm, r in ((5315, XS[36] * RADIUS + 0.001), (7768, XS[36] * RADIUS + 0.001), (7768, XS[22] * RADIUS + 0.001)):
        a, b = meet(NEW, r, rpm / RPM * r, 0.011, "axes"), meet(NEW, r, rpm / RPM * r, 0.011, "line")
        print(f"   AStonesSpeedIsItsWholeJump, 11 mm at {rpm} rpm at {r * 1e3:.1f} mm: {a[1]:.4f}{' breaks at ' + mm(a[0]) if a[0] >= 0 else ''}; the known-wrong {b[1]:.4f}{' breaks at ' + mm(b[0]) if b[0] >= 0 else ''}")
    omega = 4516 / RPM
    for p in (0.003, 0.008, 0.013):
        a = crush_pass(NEW, 1.0, RADIUS - p, omega, 0.05, 0.5 * J_ROTOR * omega * omega, "axes")
        b = crush_pass(NEW, 1.0, RADIUS - p, omega, 0.05, 0.5 * J_ROTOR * omega * omega, "line")
        print(f"   AGrazeOnTheSectionsAxes, {p * 1e3:.0f} mm at 4,516 rpm: {a[2]} to {a[0] * RADIUS * 1e3:.1f} mm, {a[1]:.3f} J (the break step's share {a[5]:.4f}); the known-wrong {b[2]} to {b[0] * RADIUS * 1e3:.1f} mm, {b[1]:.3f} J ({b[5]:.4f})")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    long_runs = "--quick" not in sys.argv
    print(f"w27 pitch by hand: drone.json's props.blade ({N} stations, R {RADIUS * 1e3:.0f} mm, {BLADES} blades), docs/reviews/prop-root-sheet.md's blade; model 126's beside it; "
          f"form {FORM}, σ_f {SIGMA_F / 1e6:.0f} MPa, E {E / 1e9:.1f} GPa")
    sheet()
    readers()
    unknowns()
    rule()
    axial(long_runs)
    stones()
    wall()
    touch()
    stubs()
    landing()
    rest()
    literals()
    return 0


if __name__ == "__main__":
    sys.exit(main())
