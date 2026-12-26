"""w27-pilot-flight 1.9h-1 (and 1.3d, D-174): the blade sheet, the flown prop's three blades as measured, and its hand numbers.

drone.json's props.blade is the HQProp MacroQuad 10x5x3's blade from hub to tip, off docs/reviews/prop-root-sheet.md's CSV block (chord
and pitch measured from photos, thickness estimated). This script writes it and gives what its three blades are worth, from the
formulas and not from the C#:
- the sheet: at the file's 40 stations the reference's chord, thickness and pitch, linear between its rows; the thickness past the
  root's rows (45 mm) by the one factor that brings the prop to its published mass, the blade between the hub's rim and the sheet's
  first span counted; and the zero-lift angle and profile drag that make the flapping's elements (RotorFlappingSpec: uniform inflow,
  lift slope 5.7 A, the sheet's own angles) give the props' static thrust and torque at 9,000 rpm (p7c-wind 1.6's rule); and where the
  leading and trailing edges run, for the drawn blade: no law reads them;
- the elements' axial ratio against the props' inflow table (EdgewiseThrustTests), and why linear lift cannot follow it;
- a rotor with a blade lost at its root and with all three trimmed (DamagedRotor's annular momentum with Sissingh's tip loss);
- the lost blade's mass, first moment and pull, and the bearings' loads (p7f-damage design 9, w27 1.7);
- a disc at full duty pressed 1 mm into concrete and timber (FloorTests, p7f-damage design 11): its steady speed, the motor
  against the air's torque and three blades' friction or carve a turn, on cell_model.py's packs.
drone.json's sheet is never edited by hand: --write puts its lines in, notes and all. --check judges the file against the reference by
its own clauses (faults), not against this script's lines alone, and exits 1 unless it passes and six known-wrong sheets fail: the
measured root joined to letter T's outer blade, an unclosed mass, a stale fit, a column shifted one station, the roots in nobody's mass, the
edges shifted one station. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/blade_sheet3.py            # the numbers
    python tools/flightbench/handcalc/blade_sheet3.py --check    # exit 1 unless drone.json holds the reference's blade
    python tools/flightbench/handcalc/blade_sheet3.py --write    # write it into drone.json
"""
import csv
import json
import math
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import cell_model as cm  # noqa: E402  the packs' cells, and by it air.py's motor and props (drone.json)

DRONE = Path(__file__).resolve().parents[3] / "assets-src/drone/drone.json"
REFERENCE = Path(__file__).resolve().parents[3] / "docs/reviews/prop-root-sheet.md"
PITCH = 0.127               # P: HQProp MacroQuad 10x5x3, 5 inches a revolution: model 126's helix, a known-wrong
ROOT_ROWS = 45.0            # mm: the reference's root rows, held; the mass closes on the stations past them
FILL_BOUND = 0.75           # A: a fuller section than the four-digit form's 0.685 (the reference: 0.70-0.78 for a root)
LIFT_SLOPE = 5.7            # A: RotorFlappingSpec.LiftSlope
RHO = 1.225                 # P: the tables' reference air
RPM = 9000                  # D: the tables' reference rpm
W = RPM * 2 * math.pi / 60
PASSES = 12                 # DamagedRotor.TipLossPasses

SPEC = json.loads(DRONE.read_text(encoding="utf-8"))
PROPS = SPEC["props"]
BLADE = {k: v["value"] for k, v in PROPS["blade"].items()}
R = PROPS["diameter_m"]["value"] / 2
N = PROPS["blades"]["value"]
X, C, T, ANGLE, FILL = (BLADE[k] for k in ("stations_r_over_r", "chord_m", "thickness_m", "section_angle_rad", "fill"))
H = X[1] - X[0]
THRUST = PROPS["k_t_n_per_rad2_s2"]["value"] * W * W          # N, static at 9,000 rpm (M's fit, prop_tables.py)
TORQUE = PROPS["kappa_m"]["value"] * THRUST                   # N.m
Q = RHO * math.pi * R * R * (W * R) ** 2                      # N: C_T's scale; times R, C_Q's
MOTOR = SPEC["motors"][0]["internals"]
PROP_MASS = next(p for p in SPEC["parts"] if p["name"] == "prop_rr")["mass_kg"]["value"]     # P: 23.3 g
HUB = BLADE["density_kg_m3"] * math.pi / 4 * (BLADE["hub_diameter_m"] ** 2 - BLADE["hub_bore_m"] ** 2) * BLADE["hub_thickness_m"]
APC_9_10 = ((6000, 3.859, 5.473), (9000, 8.746, 12.431), (12000, 15.706, 22.391))   # P: PER3_9x45MR.dat, PER3_10x45MR.dat, static N


def helix(x, pitch=PITCH):
    return math.atan(pitch / (2 * math.pi * R * x))


# --- the reference's blade at the file's stations ------------------------------------------------------------------------------
def reference():
    """The reference sheet's CSV block, a dict a row."""
    block = REFERENCE.read_text(encoding="utf-8").split("```csv", 1)[1].split("```", 1)[0]
    return [{k: float(v) for k, v in row.items()} for row in csv.DictReader(block.strip().splitlines())]


ROWS = reference()


def read(name, r):
    """The reference's column at r mm, linear between its rows (its first row's inside it)."""
    r = max(r, ROWS[0]["r_mm"])
    a, b = next((a, b) for a, b in zip(ROWS, ROWS[1:]) if a["r_mm"] <= r <= b["r_mm"])
    return a[name] + (r - a["r_mm"]) / (b["r_mm"] - a["r_mm"]) * (b[name] - a[name])


def thick(r, outer):
    """The thickness at r mm, m: the reference's, times outer past the root's rows."""
    return read("thickness_mm", r) * (outer if r > ROOT_ROWS else 1.0) * 1e-3


def root_mass(fill):
    """The blade between the hub's rim and the sheet's first span, kg: in no station's span and not in the hub."""
    rim, first, n = BLADE["hub_diameter_m"] / 2 * 1e3, (X[0] - H / 2) * R * 1e3, 1000
    dr = (first - rim) / n
    return sum(read("chord_mm", r) * read("thickness_mm", r) for r in (rim + dr * (k + 0.5) for k in range(n))) * dr * 1e-9 * fill * BLADE["density_kg_m3"]


def prop_mass(chord, thickness, fill, root):
    """Three blades and the hub, kg, the blades' roots counted."""
    return N * (sum(c * t for c, t in zip(chord, thickness)) * fill * H * R * BLADE["density_kg_m3"] + root) + HUB


def closed(fill):
    """The reference's blade at the published mass: chord and thickness (m) and angle (rad) at the stations, and the factor on the
    thickness past the root's rows. The mass is linear in it."""
    at = [x * R * 1e3 for x in X]
    chord = [read("chord_mm", r) * 1e-3 for r in at]
    columns = [[thick(r, outer) for r in at] for outer in (0.0, 1.0)]
    none, one = (prop_mass(chord, t, fill, root_mass(fill)) for t in columns)
    outer = (PROP_MASS - none) / (one - none)
    return chord, [a + outer * (b - a) for a, b in zip(*columns)], [math.radians(read("pitch_deg", r)) for r in at], outer


# --- the flapping's elements (uniform inflow, 19 stations) ---------------------------------------------------------------
XF = [0.1 + 0.05 * k for k in range(19)]


def column_at(column, x):
    """PropBlade's reading of a column: linear between the stations, and along the first and the last segment past them."""
    k = max([0] + [i for i in range(len(X) - 1) if X[i] <= x])
    return column[k] + (x - X[k]) * (column[k + 1] - column[k]) / (X[k + 1] - X[k])


def integrals(angles, chord=None):
    """I_n = integral of c x^n and J_n = integral of c theta x^n over the 19 stations, both linear between (Simpson on 64 cells)."""
    cs, i, j = [column_at(chord or C, x) for x in XF], [0.0] * 4, [0.0] * 4
    for k in range(len(XF) - 1):
        h = (XF[k + 1] - XF[k]) / 64
        for n in range(65):
            t = n / 64
            w = h / 3 * (1 if n in (0, 64) else 4 if n % 2 else 2)
            x, c, th = XF[k] + n * h, cs[k] + (cs[k + 1] - cs[k]) * t, angles[k] + (angles[k + 1] - angles[k]) * t
            for p in range(4):
                i[p] += w * c * x ** p
                j[p] += w * c * th * x ** p
    return i, j


def uniform(alpha0, cd0, lambda_c=0.0, n=N, steeper=1.0, chord=None, angle=None):
    """C_T, C_Q: N a/(2 pi R) (J2 - l I1), N/(2 pi R) (a (l J2 - l^2 I1) + cd0 I3), 2 l (l - lambda_c) = C_T (Johnson). The sections'
    tangents times steeper; chord and angle: a sheet's columns, the file's by default."""
    angles = [column_at(angle or ANGLE, x) for x in XF]
    if steeper != 1:
        angles = [math.atan(steeper * math.tan(a)) for a in angles]
    i, j = integrals([a - alpha0 for a in angles], chord)
    k = n * LIFT_SLOPE / (2 * math.pi * R)
    # 2 l^2 - 2 l lambda_c = k (J2 - l I1): the quadratic's positive root
    b = k * i[1] - 2 * lambda_c
    lam = (-b + math.sqrt(b * b + 8 * k * j[2])) / 4
    return k * (j[2] - lam * i[1]), n / (2 * math.pi * R) * (LIFT_SLOPE * (lam * j[2] - lam * lam * i[1]) + cd0 * i[3])


def fit(chord=None, angle=None):
    """The zero-lift angle that gives the static thrust, then the profile drag that gives the static torque, on a sheet's columns."""
    lo, hi = -0.4, 0.2
    for _ in range(60):
        mid = 0.5 * (lo + hi)
        lo, hi = (mid, hi) if uniform(mid, 0, chord=chord, angle=angle)[0] * Q > THRUST else (lo, mid)
    alpha0 = 0.5 * (lo + hi)
    i, _ = integrals([0.0] * 19, chord)
    cd0 = (TORQUE / (Q * R) - uniform(alpha0, 0, chord=chord, angle=angle)[1]) / (N / (2 * math.pi * R) * i[3])
    return alpha0, cd0


# --- the damaged rotor's elements (annular inflow, the file's 40 stations) ------------------------------------------------
def annular(tips, alpha0, cd0, lambda_c=0.0):
    """C_T, C_Q and each blade's C_T: an annulus's momentum 4 l (l - lambda_c) x = its blades' lift, by bisection; each blade
    lifts to B of its tip, B = 1 - sqrt(2 C_T)/N (Sissingh), and drags to it."""
    ct = cq = 0.0
    for _ in range(PASSES):
        loss, blades, cq = 1 - math.sqrt(2 * max(ct, 0)) / N, [0.0] * N, 0.0
        for x, c, angle in zip(X, C, ANGLE):
            th = angle - alpha0
            lift = [min(1, max(0, (loss * t - x + H / 2) / H)) for t in tips]
            drag = [min(1, max(0, (t - x + H / 2) / H)) for t in tips]
            s = sum(lift) * c / (math.pi * R)
            lo, hi = lambda_c, lambda_c + 1.0
            for _ in range(60):
                lam = 0.5 * (lo + hi)
                lo, hi = (lam, hi) if 4 * lam * (lam - lambda_c) * x < 0.5 * s * LIFT_SLOPE * (th * x - lam) * x else (lo, lam)
            for b in range(N):
                dct = lift[b] * c / (math.pi * R) * LIFT_SLOPE / 2 * (th * x - lam) * x * H
                blades[b] += dct
                cq += lam * dct + drag[b] * c / (math.pi * R) * cd0 / 2 * x ** 3 * H
        ct = sum(blades)
    return ct, cq, blades


# --- the blade as material -----------------------------------------------------------------------------------------------
def lost(tip):
    """The mass (kg), first moment (kg.m) and inertia (kg.m^2) of one blade beyond tip (r/R)."""
    m = s = i = 0.0
    for x, c, t, f in zip(X, C, T, FILL):
        a, b = max(x - H / 2, tip), x + H / 2
        if b <= a:
            continue
        line = BLADE["density_kg_m3"] * f * c * t               # kg/m
        m += line * (b - a) * R
        s += line * (b * b - a * a) / 2 * R * R
        i += line * (b ** 3 - a ** 3) / 3 * R ** 3
    return m, s, i


def bearings(pull):
    """Design 9's statics at the hub's lever l over the upper bearing, the bearings s apart: (1 + l/s) F and l/s F, N, and each
    dent 1e-4 D_w (F/C0r)^2, m (ISO 76), 0 under C0r."""
    lower, upper = MOTOR["bearing_heights_m"]["value"]
    ls = (MOTOR["hub_height_m"]["value"] - upper) / (upper - lower)
    rating, ball = MOTOR["bearing_static_rating_n"]["value"], MOTOR["bearing_ball_diameter_m"]["value"]
    loads = (1 + ls) * pull, ls * pull
    return loads, tuple(1e-4 * ball * (f / rating) ** 2 if f > rating else 0.0 for f in loads)


# --- a disc pressed into a face at full duty --------------------------------------------------------------------------------
FLAP_HZ, SOUTHWELL = 150.0, 1.193          # A: the blade's first flap mode; P: its Southwell coefficient (ContactSpec)
ROOT = 0.1                                 # r/R: the blade's root
SECTION_FORM, SLAP_WIDTH = 0.7, 0.001    # A: ContactSpec.SectionForm and SlapWidth (m)


def pass_work(material, lean, w, depth=0.001):
    """One blade's pass (J) at w (rad/s) with the face leaned lean (deg) on the disc and the rim's deepest edge depth in it."""
    row = json.loads((DRONE.parents[1] / "physics_materials.json").read_text(encoding="utf-8"))["materials"][material]
    a = math.radians(lean)
    near = R - depth / math.sin(a) if a > 0 else -R           # the chord where the slab meets the face
    if row["hardness_pa"]["value"] > BLADE["hardness_pa"]:
        # It bends over the hard face: k_f depth / cos a on the tip, sliding round its arc in the face.
        kf = lost(0)[2] * ((2 * math.pi * FLAP_HZ) ** 2 + (SOUTHWELL - 1) * w * w) / R ** 2
        return row["friction_kinetic"] * kf * depth / math.cos(a) * 2 * math.acos(max(near / R, -1)) * R
    # It carves the soft one: the crush pressure over the volume its frontal height sweeps in the face, and the mass flung.
    rc = 0.5 * (max(near, ROOT * R) + R)
    k = min(range(len(X)), key=lambda i: abs(X[i] - rc / R))
    height = C[k] * math.sin(ANGLE[k]) + T[k] * math.cos(ANGLE[k])
    volume = turned = 0.0
    n = 1200
    lo = max(near, -R)
    for i in range(n):
        x = lo + (R - lo) * (i + 0.5) / n
        half = math.sqrt(R * R - x * x)
        h = min(height, max(0.0, depth - (R - x) * math.sin(a)) / math.cos(a))
        inner = math.sqrt(max((ROOT * R) ** 2 - x * x, 0))    # no blade inside its root
        volume += h * 2 * (half - inner)
        turned += h * 2 * (x * x * (half - inner) + (half ** 3 - inner ** 3) / 3)
    dx = (R - lo) / n
    return row["crush_strength_pa"]["value"] * volume * dx + row["density_kg_m3"]["value"] * w * w * turned * dx


def slap_force(lean, w, depth=0.001):
    """The slap of a tip meeting a hard face leaned lean (deg) at w (rad/s), N: its flatwise speed u against the tip's flap stiffness and
    modal mass, u sqrt(k_f m_tip), m_tip = I_b/R^2, at most the tip's crush sigma_c c SLAP_WIDTH."""
    a = math.radians(lean)
    if a == 0:
        return 0.0
    arc = math.acos(1 - depth / (math.sin(a) * R))            # the tip's half-arc in the face
    u = w * R * math.sin(arc) * math.sin(a) / math.cos(a)     # the approach along the face's normal, over sin(beta) = cos a
    inertia = lost(0)[2]
    kf = inertia * ((2 * math.pi * FLAP_HZ) ** 2 + (SOUTHWELL - 1) * w * w) / R ** 2
    return min(u * math.sqrt(kf * inertia / R ** 2), BLADE["crush_strength_pa"] * C[-1] * SLAP_WIDTH)


def slap(lean, w):
    """That slap as a share of the flatwise strength of the station it loads most, held: over the proportional limit it leaves a set, over 1 it
    breaks (letter T's pointed tip took it on its last station; the blunt one takes it 27 mm inboard)."""
    return max(slap_force(lean, w) * (1 - x) * R / (SECTION_FORM * BLADE["flexural_strength_pa"] * c * t * t / 6) for x, c, t in zip(X, C, T))


def pressed(material=None, lean=0.0):
    """The lead rotor's mean speed over the last 0.5 s of a second in the face at full duty, after 0.3 s free (FloorScenarios.
    Pressed), rad/s: every 10 ms the four motors at rest on the packs' bus (from 90 % charge, the rig's), the lead one with N
    passes' work a turn over 2 pi; under a level face all four, since its slab lies over the whole drone."""
    a = cm.A
    b = SPEC["packs"][0]
    pack = cm.Packs(cm.Cell(b["cell"]), b["series"]["value"], b["parallel"]["value"], b["cell_capacity_ah"]["value"], 15.0, 15.0, 1.0)
    pack.s, inside = 0.9, 4 if lean == 0 else 1

    def speed(volts, extra):
        lo, hi = 0.0, 3000.0
        for _ in range(50):
            w = 0.5 * (lo + hi)
            i = (a.k_q(w, 1.0) * w * w + extra(w)) / a.KT + a.I0
            lo, hi = (w, hi) if volts - a.R_MOTOR * i > a.KT * w else (lo, w)
        return w, (a.k_q(w, 1.0) * w * w + extra(w)) / a.KT + a.I0

    still, grown = (0.0, 0.0) if material is None else (pass_work(material, lean, 0), pass_work(material, lean, 1000))
    total = 0.0
    for step in range(130):
        # A pass's work is a constant and a part that grows with the speed squared (k_f's and the fling's).
        load = (lambda w: N * (still + (grown - still) * w * w / 1e6) / (2 * math.pi)) if step >= 30 else (lambda w: 0.0)
        e, r = pack.bus()
        volts = e
        for _ in range(30):
            (w, i), (free, i0) = speed(volts, load), speed(volts, lambda w: 0.0)
            volts = 0.5 * (volts + e - r * (inside * i + (4 - inside) * i0))
        pack.step(inside * i + (4 - inside) * i0, a.k_t(free, 1.0) * free * free, 0.01)
        if step >= 80:
            total += w / 50
    return total


# --- drone.json's lines --------------------------------------------------------------------------------------------------
def bound(f):
    """f's value with the mass closed on FILL_BOUND instead of the file's fill: the open unknown the sheet carries."""
    global C, T, FILL
    held = C, T, FILL
    C, T, _, _ = closed(FILL_BOUND)
    FILL = [FILL_BOUND] * len(X)
    try:
        return f()
    finally:
        C, T, FILL = held


def edges():
    """Where the leading and the trailing edge run at the stations, m ahead of the blade's radial line, seen from above."""
    return [[read(k, x * R * 1e3) * 1e-3 for x in X] for k in ("le_mm", "te_mm")]


def values():
    """The sheet's lines: each key's value, label and note."""
    lead, trail = ([round(e, 7) for e in column] for column in edges())
    chord, thickness, angle, outer = closed(FILL[0])
    chord, thickness, angle = [round(c, 7) for c in chord], [round(t, 7) for t in thickness], [round(a, 6) for a in angle]
    alpha0, cd0 = fit(chord, angle)
    root, high = root_mass(FILL[0]), closed(FILL_BOUND)[3]
    mm = lambda column, r: f"{column_at(column, r / R / 1e3) * 1e3:.1f}"
    deg = lambda r: f"{math.degrees(column_at(angle, r / R / 1e3)):.1f}"
    sheet = "docs/reviews/prop-root-sheet.md"
    by = "tools/flightbench/handcalc/blade_sheet3.py writes it"
    return {
        "pitch_m": (PITCH, "published", "5 inches a revolution, the flown prop's published name: HQProp MacroQuad 10x5x3 (HQ1050-3). No element reads it: the "
                    f"sections' angles are the blade's own (props.blade's section_angle_rad, measured, {deg(75)}° at 75 mm where this helix has "
                    f"{math.degrees(helix(0.075 / R)):.1f}°), and the thrust and the torque come from the tables. The flapping's helix before w27-pilot-flight 1.9h-1 read "
                    "it, and its known-wrong does (DroneSpec.BuildFlapping)"),
        "chord_m": (chord, "measured", f"the flown prop's chord, edge to edge, from hub to tip ({sheet}: the maker's two photos from above and letter T, ±0.8 mm to 80 mm, "
                    f"±0.7 to 118, ±0.8 at the tip), linear between its rows at each station's middle ({by}): {chord[0] * 1e3:.1f} mm at the root station, widest 29.1 mm "
                    f"at 40 mm (0.315 R), {mm(chord, 75)} at 75 mm, {mm(chord, 100)} at 100, then the blunt tip, the chord closing from 120 mm to {chord[-1] * 1e3:.1f} mm in the last span. "
                    "The drawn blade has the same planform (test_drone holds them together). The flapping's and the interference's 19 stations read this table, linear "
                    "between (DroneSpec.BuildFlapping). Model 126's was letter T's edge-on reading, 23 mm at its widest with a pointed tip"),
        "thickness_m": (thickness, "derived", f"the section's greatest thickness: {sheet}'s estimate (no photo shows a section end-on; 4.6 mm at 12 mm inside 3.7–5.4, 2.25 at 75 inside "
                        f"1.7–3.0), its rows to 45 mm held and the rest times {outer:.4f}, the one factor that brings the prop to its published 23.3 g: three blades of "
                        f"{(prop_mass(chord, thickness, FILL[0], 0) - HUB) / N * 1e3:.3f} g and their roots inside the first span (root_mass_kg), and the hub's {HUB * 1e3:.3f} g (Ø18 × 9.1 mm less its 5 mm bore). "
                        f"{mm(thickness, 14.13)} mm at the root station, {mm(thickness, 40)} at 40 mm, {mm(thickness, 75)} at 75, {mm(thickness, 114)} at 114, {thickness[-1] * 1e3:.1f} in the last span. A value and a bound, no draw (it is "
                        f"one mould's): what the mass leaves open is the fill, and at {FILL_BOUND} the factor is {high:.3f}, {column_at(bound(lambda: T), 75 / R / 1e3) * 1e3:.2f} mm at 75 mm"),
        "section_angle_rad": (angle, "measured", f"the chord line's angle to the disc plane ({sheet}, ±3° at the root and past 60 mm, ±2–2.5° between), linear between its rows: washed out to {deg(14.13)}° at "
                              f"the root station, at most 26.0° at 28–35 mm, {deg(75)}° at 75 mm, {deg(125.57)}° in the last span. Past 60 mm it has a helix's shape, of about 6 inches; the "
                              "published 5 (15.1° at 75 mm) is the low edge of its band. The flapping's and the damaged rotor's elements read it; their zero-lift line lies α_L0 "
                              "below it (zero_lift_angle_rad), added where the lift is computed; a new blade has no set"),
        "leading_edge_m": (lead, "measured", f"where the leading edge runs, ahead of the blade's radial line (the hub's centre to the tip's outermost point) towards its motion, seen from above along the "
                           f"shaft ({sheet}'s le, the same photos as the chord), linear between its rows ({by}): {lead[0] * 1e3:.1f} mm at the root station, {max(lead) * 1e3:.1f} at the most, {lead[-1] * 1e3:.1f} in "
                           "the last span. With trailing_edge_m it places the drawn blade's chord along its span; no law reads either"),
        "trailing_edge_m": (trail, "measured", f"where the trailing edge runs, as leading_edge_m, behind the radial line below 0 ({sheet}'s te): {trail[0] * 1e3:.1f} mm at the root station, "
                            f"{min(trail) * 1e3:.1f} at the most, {trail[-1] * 1e3:.1f} in the last span"),
        "root_mass_kg": (round(root, 7), "derived", f"one blade between the hub's rim (9.0 mm) and the sheet's first span ({(X[0] - H / 2) * R * 1e3:.1f} mm), {sheet}'s sections there at this fill: "
                         f"{N * root * 1e3:.2f} g a prop that no station's span and not the hub holds. It counts in the prop's mass (PropBlade.BladeMass) and nowhere else: at 11 mm from "
                         "the shaft it adds 0.2 % to a blade's inertia, left out"),
        "zero_lift_angle_rad": (round(alpha0, 4), "derived", f"α_L0, {math.degrees(alpha0):.2f}°: with profile_drag, p7c-wind 1.6's rule on this sheet ({by}): the flapping's elements (three blades, "
                                "the chord and the section angles above, a = 5.7 per rad, assumed, uniform inflow) give the tables' static thrust at 9000 rpm, 18.97 N. "
                                "A fit, not a section's own angle, but at the edge of the −1 to −3° the same sum gives UIUC's ordinary 10-inch props, where the 5-inch helix "
                                f"on this chord would need {math.degrees(fit(chord, [helix(x) for x in X])[0]):.1f}°. Model 126's was −7.37° on letter T's narrower blade"),
        "profile_drag": (round(cd0, 4), "derived", "c_d0, fitted with zero_lift_angle_rad to the tables' κ 0.01787 m at 9000 rpm; under uniform inflow it also carries the wake's induced loss "
                         "(prop.md 8 finds 0.062 to 0.065 the same way on the measured two-blade props). Model 126's was 0.066"),
    }


def edited(text):
    for key, (value, label, note) in values().items():
        line = json.dumps({"value": value, "label": label, "note": note}, ensure_ascii=False)
        text, n = re.subn(rf'("{key}": )\{{"value": .*\}}(,?)\n', lambda m, v=line: m.group(1) + v + m.group(2) + "\n", text)
        if n == 0:                                            # a new line, after the sheet's one before it
            text, n = re.subn(rf'(\n *)("{last}": \{{"value": .*\}},)\n', lambda m, v=line: m.group(1) + m.group(2) + m.group(1) + f'"{key}": {v},\n', text)
        assert n == 1, (key, n)
        last = key
    return text


def faults(blade):
    """What a sheet (props.blade's values) gets wrong, clause by clause: against the reference's rows, the published mass and the tables."""
    out, at = [], [x * R * 1e3 for x in X]
    chord, thickness, angle = (blade[k] for k in ("chord_m", "thickness_m", "section_angle_rad"))
    outer = thickness[-1] * 1e3 / read("thickness_mm", at[-1])
    for name, column, want, within in (
            ("chord", chord, [read("chord_mm", r) * 1e-3 for r in at], 1e-7), ("thickness", thickness, [thick(r, outer) for r in at], 2e-7),
            ("angle", angle, [math.radians(read("pitch_deg", r)) for r in at], 1e-6),
            *((name, blade.get(key, [math.inf] * len(X)), want, 1e-7) for name, key, want in zip(("leading edge", "trailing edge"), ("leading_edge_m", "trailing_edge_m"), edges()))):
        off = [r for r, a, b in zip(at, column, want) if abs(a - b) > within]
        if off:
            out.append(f"the {name} is not the reference's at {len(off)} stations, {off[0]:.1f}-{off[-1]:.1f} mm")
    root = root_mass(FILL[0])                     # the reference's, whatever the sheet says of it
    if abs(blade["root_mass_kg"] - root) > 1e-7:
        out.append(f"its roots weigh {blade['root_mass_kg'] * 1e3:.3f} g a blade for the reference's {root * 1e3:.3f}")
    mass = prop_mass(chord, thickness, FILL[0], root)
    if abs(mass - PROP_MASS) > 1e-5:
        out.append(f"the prop weighs {mass * 1e3:.2f} g for the published {PROP_MASS * 1e3:.1f}")
    ct, cq = uniform(blade["zero_lift_angle_rad"], blade["profile_drag"], chord=chord, angle=angle)
    if abs(ct * Q / THRUST - 1) > 1e-3 or abs(cq * Q * R / TORQUE - 1) > 1e-3:
        out.append(f"its elements give {ct * Q:.2f} N and {cq * Q * R:.4f} N.m for the tables' {THRUST:.2f} and {TORQUE:.4f}")
    return out


def letter_t(x):
    """Model 126's blade at r/R: letter T's planform read edge-on, model 124's thickness law scaled to the prop's mass, the helix."""
    pts = ((0.10, 16.0), (0.35, 23.0), (0.45, 23.0), (0.55, 20.0), (0.72, 16.5), (0.85, 13.0), (0.94, 9.0))
    u = (x - 0.94) / 0.06
    c = 4.5 * (math.sqrt(1 - u * u) + 1 - u) if u > 0 else next(a[1] + (x - a[0]) / (b[0] - a[0]) * (b[1] - a[1]) for a, b in zip(pts, pts[1:]) if x <= b[0])
    share = 0.20 - 0.09 * (x - 0.1) / 0.2 if x < 0.3 else 0.11 - 0.03 * (x - 0.3) / 0.7
    return c * 1e-3, 1.7407 * share * c * 1e-3, helix(x)


def known_wrongs():
    """Six sheets --check must fail, each named for its mistake; each refitted but the stale one."""
    good = {k: v for k, (v, _, _) in values().items()}
    join = [[v if x * R * 1e3 <= ROOT_ROWS else old for v, old, x in zip(good[k], line, X)] for k, line in zip(("chord_m", "thickness_m", "section_angle_rad"), zip(*map(letter_t, X)))]
    written = [round(read("thickness_mm", x * R * 1e3) * 1e-3, 7) for x in X]
    shifted = good["chord_m"][1:] + good["chord_m"][-1:]
    bare = [[thick(x * R * 1e3, outer) for x in X] for outer in (0.0, 1.0)]     # the roots in nobody's mass, the outer blade scaled to make it up
    light, full = (prop_mass(good["chord_m"], t, FILL[0], 0) for t in bare)
    rootless = [round(a + (PROP_MASS - light) / (full - light) * (b - a), 7) for a, b in zip(*bare)]
    refitted = lambda chord, angle: dict(zip(("zero_lift_angle_rad", "profile_drag"), fit(chord, angle)))
    return {"the measured root joined to letter T's outer blade": {**good, "chord_m": join[0], "thickness_m": join[1], "section_angle_rad": join[2], **refitted(join[0], join[2])},
            "the reference's thickness as written, its mass not closed": {**good, "thickness_m": written},
            "model 126's fit on this sheet": {**good, "zero_lift_angle_rad": -0.1286, "profile_drag": 0.066},
            "the chord shifted one station": {**good, "chord_m": shifted, **refitted(shifted, good["section_angle_rad"])},
            "the roots in nobody's mass, the outer thickness scaled for them": {**good, "thickness_m": rootless, "root_mass_kg": 0.0},
            "the edges shifted one station": {**good, **{k: good[k][1:] + good[k][-1:] for k in ("leading_edge_m", "trailing_edge_m")}}}


def check():
    """drone.json's own faults, and whether it holds this script's lines."""
    held = {**{k: v["value"] for k, v in PROPS.items() if isinstance(v, dict) and "value" in v}, **BLADE}
    return faults(BLADE) + ["not this script's " + k for k, (v, _, _) in values().items() if held.get(k) != v]


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    p = print
    if "--write" in sys.argv:
        DRONE.write_text(edited(DRONE.read_text(encoding="utf-8")), encoding="utf-8", newline="\n")
        p("wrote drone.json's " + ", ".join(values()))
        return 0
    if "--check" in sys.argv:
        bad, passed = check(), []
        p("drone.json's sheet: " + ("the reference's, at the published mass, on the tables" if not bad else "; ".join(bad)))
        for name, sheet in known_wrongs().items():
            wrong = faults(sheet)
            passed += [] if wrong else [name]
            p(f"known-wrong, {name}: " + ("; ".join(wrong) or "PASSES"))
        return 1 if bad or passed else 0

    alpha0, cd0 = fit()
    a0, cd = BLADE["zero_lift_angle_rad"], BLADE["profile_drag"]
    ct0, cq0 = uniform(a0, cd)
    p(f"0. The sheet: {REFERENCE.name}'s {len(ROWS)} rows at the file's {len(X)} stations; [..] the mass closed at a fill of {FILL_BOUND} for {FILL[0]}: the bound the sheet carries")
    low, high = ([read(k, x * R * 1e3) for x in X] for k in ("thickness_lo_mm", "thickness_hi_mm"))
    thin = bound(lambda: T)
    for k in range(0, len(X), 3):
        p(f"   {X[k] * R * 1e3:6.2f} mm: chord {C[k] * 1e3:5.2f}, thickness {T[k] * 1e3:.3f} [{thin[k] * 1e3:.3f}] (the reference's {low[k]:.2f}-{high[k]:.2f}), "
          f"{math.degrees(ANGLE[k]):.2f} deg, {1e3 * (C[k] * math.sin(ANGLE[k]) + T[k] * math.cos(ANGLE[k])):.2f} mm tall")
    p(f"   the thickness past {ROOT_ROWS:.0f} mm x {closed(FILL[0])[3]:.4f} [{closed(FILL_BOUND)[3]:.4f}]; the roots inside the first span {N * root_mass(FILL[0]) * 1e3:.3f} g a prop [{N * root_mass(FILL_BOUND) * 1e3:.3f}], in the closure")
    p(f"\n1. The fit: the sheet's own angles, a {LIFT_SLOPE}/rad; the static point {THRUST:.2f} N, kappa {TORQUE / THRUST:.5f} m at {RPM} rpm")
    p(f"   fitted: alpha_L0 {math.degrees(alpha0):.3f} deg ({alpha0:.5f} rad), c_d0 {cd0:.4f}; flown {a0} rad, {cd}: "
      f"{ct0 * Q:.2f} N ({100 * (ct0 * Q / THRUST - 1):+.2f} %), kappa {cq0 * R / ct0:.5f} m ({100 * (cq0 * R / ct0 / (TORQUE / THRUST) - 1):+.2f} %)")
    for name, angle in ((f"the {PITCH / 0.0254:.0f}-inch helix on this chord", [helix(x) for x in X]),
                        ("the pitch's band, 15.1 deg at 75 mm (5 inches)", [math.atan(math.tan(t) * math.tan(math.radians(15.1)) / math.tan(math.radians(18.0))) for t in ANGLE]),
                        ("the pitch's band, 21 deg at 75 mm (7 inches)", [math.atan(math.tan(t) * math.tan(math.radians(21.0)) / math.tan(math.radians(18.0))) for t in ANGLE])):
        a, c = fit(angle=angle)
        p(f"   {name}: alpha_L0 {math.degrees(a):.2f} deg, c_d0 {c:.4f}")

    p("\n2. The elements' axial ratio C_T(J)/C_T(0) against the props' table (EdgewiseThrustTests' band is 0.03)")
    for j, t in zip(PROPS["inflow_advance_ratio"]["value"], PROPS["inflow_thrust_ratio"]["value"]):
        if j > 0.3:
            break
        u, a = uniform(a0, cd, j / math.pi)[0] / ct0, annular([1] * N, a0, cd, j / math.pi)[0] / annular([1] * N, a0, cd)[0]
        p(f"   J {j:.3f}: table {t:.4f}; uniform inflow {u:.4f} ({u - t:+.4f}); annular with the tip loss {a:.4f} ({a - t:+.4f})")
    s = sum(c * x * x * H for x, c in zip(X, C)) * N / (math.pi * R)
    p(f"   the static thrust needs a mean lift coefficient of {2 * THRUST / Q / s:.2f}, where the measured curve is flat")

    whole = annular([1] * N, a0, cd)
    gone = annular([X[0]] + [1] * (N - 1), a0, cd)
    p(f"\n3. A blade lost at its root (its tip at the first station, {X[0] * R * 1e3:.1f} mm), static")
    p(f"   thrust x {gone[0] / whole[0]:.4f}, torque x {gone[1] / whole[1]:.4f} (the annular elements' own static {whole[0] * Q:.2f} N, {100 * (whole[0] * Q / THRUST - 1):+.1f} %)")
    for name, tips in (("5 mm off one blade", [1 - 0.005 / R, 1, 1]), ("12.7 mm off one", [0.9, 1, 1]), ("12.7 mm off all", [0.9] * 3)):
        cut = annular(tips, a0, cd)
        p(f"   {name}: thrust x {cut[0] / whole[0]:.4f}, torque x {cut[1] / whole[1]:.4f}")

    # A 9-inch prop of the 10-inch's pitch has the 10-inch's sections at 10/9 of it, so at one rpm T9/T10 = 0.9^4 x C_T(10/9)/C_T.
    rise = {b: uniform(a0, cd, 0, b, 1 / 0.9)[0] / uniform(a0, cd, 0, b)[0] for b in (2, 3)}
    p("   the 9-inch prop of one pitch over the 10-inch, thrust at one rpm: APC's MR 4.5 (published, two blades) "
      + ", ".join(f"{n / t:.4f} at {rpm} rpm" for rpm, n, t in APC_9_10) + f"; on three blades x {rise[3] / rise[2]:.4f} (the elements' pitch effect "
      f"{rise[3]:.4f} against {rise[2]:.4f}); the affinity law {0.9 ** 4:.4f}")

    (m, first, inertia), full, thin = lost(X[0]), lost(0), bound(lambda: lost(X[0]))
    root = BLADE["root_mass_kg"]
    spin = N * full[2] + HUB / 8 * (BLADE["hub_diameter_m"] ** 2 + BLADE["hub_bore_m"] ** 2)
    p(f"\n4. The blade: {full[0] * 1e3:.3f} g and its root's {root * 1e3:.3f}, three and the hub {1e3 * (N * (full[0] + root) + HUB):.2f} g, {spin:.3e} kg.m2 about the shaft; "
      f"lost at the root {m * 1e3:.2f} g at {first / m * 1e3:.1f} mm, first moment {first * 1e3:.4f} g.m [{thin[1] * 1e3:.4f}], inertia {inertia:.3e} kg.m2 [{thin[2]:.3e}]")
    middles = BLADE["density_kg_m3"] * H * R ** 3 * sum(f * c * t * x * x for x, c, t, f in zip(X, C, T, FILL))
    p(f"   by its stations' middles (PropBlade.BladeInertia) {middles:.5e} kg.m2 a blade; with its root's mass at 11 mm, which it leaves out, {middles + root * 0.011 ** 2:.5e}")
    p("   its pull and the bearings (C0r {:.0f} N):".format(MOTOR["bearing_static_rating_n"]["value"]))
    for name, w in (("766 rad/s, the 1 kg hover", 766), ("781 rad/s, the 1.7 kg hover (7,456 rpm)", 781), (f"{W:.0f} rad/s, 9,000 rpm", W)):
        pull = first * w * w
        loads, dents = bearings(pull)
        p(f"   {name}: {pull:.0f} N [{thin[1] * w * w:.0f}]; upper {loads[0]:.0f} N, {dents[0] * 1e6:.2f} um; lower {loads[1]:.0f} N, {dents[1] * 1e6:.2f} um")

    p(f"\n5. The lead disc at full duty, its rim 1 mm in a face, {N} passes a turn (FloorTests); free it turns {pressed():.0f} rad/s")
    p(f"   the slap on the station it loads most, of its strength (a set over {BLADE['proportional_limit']}, a break over 1): "
      + ", ".join(f"{x} deg {slap(x, 1321):.3f} [{bound(lambda: slap(x, 1321)):.3f}]" for x in (1, 2, 5, 15)))
    for material, leans in (("concrete", (0, 1, 2, 5, 15)), ("timber", (10, 15, 20))):
        p(f"   {material}: " + "; ".join(f"{x} deg {pass_work(material, x, 1321):.3f} [{bound(lambda: pass_work(material, x, 1321)):.3f}] J a pass at 1321 rad/s, {pressed(material, x):.0f} rad/s" for x in leans))
    return 0


if __name__ == "__main__":
    sys.exit(main())
