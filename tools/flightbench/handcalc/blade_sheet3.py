"""w27-pilot-flight 1.3d, second part (D-174): the three-blade blade sheet's hand numbers.

drone.json's props.blade is the HQ1050-3 as letter T draws it (chord and thickness: w27 1.3c). This script gives the rest of the
sheet, and what one of its three blades is worth, written from the formulas and not from the C#:
- the sections: the prop's 5-inch helix (published: HQProp 10x5x3) at the file's stations, and the zero-lift angle and profile
  drag that make the flapping's elements (RotorFlappingSpec: uniform inflow, lift slope 5.7 A) give the props' static thrust and
  torque at 9,000 rpm: p7c-wind 1.6's rule, whose two-blade fit to APC's 10x4.5MR was -6.3 deg and 0.049 (D);
- the elements' axial ratio against the props' inflow table (EdgewiseThrustTests), and why linear lift cannot follow it;
- a rotor with a blade lost at its root and with all three trimmed (DamagedRotor's annular momentum with Sissingh's tip loss);
- the lost blade's mass, first moment and pull, and the bearings' loads (p7f-damage design 9, w27 1.7);
- a disc at full duty pressed 1 mm into concrete and timber (FloorTests, p7f-damage design 11): its steady speed, the motor
  against the air's torque and three blades' friction or carve a turn, on cell_model.py's packs.
drone.json is never edited by hand: --write puts the four lines in, --check fails unless the file holds them. Labels: published
(P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/blade_sheet3.py            # the numbers
    python tools/flightbench/handcalc/blade_sheet3.py --check    # exit 1 unless drone.json holds the lines
    python tools/flightbench/handcalc/blade_sheet3.py --write    # write them into drone.json
"""
import json
import math
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import cell_model as cm  # noqa: E402  the packs' cells, and by it air.py's motor and props (drone.json)

DRONE = Path(__file__).resolve().parents[3] / "assets-src/drone/drone.json"
PITCH = 0.127               # P: HQProp MacroQuad 10x5x3, 5 inches a revolution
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
X, C, T, FILL = (BLADE[k] for k in ("stations_r_over_r", "chord_m", "thickness_m", "fill"))
H = X[1] - X[0]
THRUST = PROPS["k_t_n_per_rad2_s2"]["value"] * W * W          # N, static at 9,000 rpm (M's fit, prop_tables.py)
TORQUE = PROPS["kappa_m"]["value"] * THRUST                   # N.m
Q = RHO * math.pi * R * R * (W * R) ** 2                      # N: C_T's scale; times R, C_Q's
MOTOR = SPEC["motors"][0]["internals"]
APC_9_10 = ((6000, 3.859, 5.473), (9000, 8.746, 12.431), (12000, 15.706, 22.391))   # P: PER3_9x45MR.dat, PER3_10x45MR.dat, static N


def helix(x, pitch=PITCH):
    return math.atan(pitch / (2 * math.pi * R * x))


# --- the flapping's elements (uniform inflow, 19 stations) ---------------------------------------------------------------
XF = [0.1 + 0.05 * k for k in range(19)]


def chord_at(x):
    k = max([0] + [i for i in range(len(X) - 1) if X[i] <= x])
    return C[k] + (x - X[k]) * (C[k + 1] - C[k]) / (X[k + 1] - X[k])


def integrals(angles):
    """I_n = integral of c x^n and J_n = integral of c theta x^n over the 19 stations, both linear between (Simpson on 64 cells)."""
    cs, i, j = [chord_at(x) for x in XF], [0.0] * 4, [0.0] * 4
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


def uniform(alpha0, cd0, lambda_c=0.0, n=N, pitch=PITCH):
    """C_T, C_Q: N a/(2 pi R) (J2 - l I1), N/(2 pi R) (a (l J2 - l^2 I1) + cd0 I3), 2 l (l - lambda_c) = C_T (Johnson)."""
    i, j = integrals([helix(x, pitch) - alpha0 for x in XF])
    k = n * LIFT_SLOPE / (2 * math.pi * R)
    # 2 l^2 - 2 l lambda_c = k (J2 - l I1): the quadratic's positive root
    b = k * i[1] - 2 * lambda_c
    lam = (-b + math.sqrt(b * b + 8 * k * j[2])) / 4
    return k * (j[2] - lam * i[1]), n / (2 * math.pi * R) * (LIFT_SLOPE * (lam * j[2] - lam * lam * i[1]) + cd0 * i[3])


def fit():
    """The zero-lift angle that gives the static thrust, then the profile drag that gives the static torque."""
    lo, hi = -0.4, 0.2
    for _ in range(60):
        mid = 0.5 * (lo + hi)
        lo, hi = (mid, hi) if uniform(mid, 0)[0] * Q > THRUST else (lo, mid)
    alpha0 = 0.5 * (lo + hi)
    i, _ = integrals([0.0] * 19)
    cd0 = (TORQUE / (Q * R) - uniform(alpha0, 0)[1]) / (N / (2 * math.pi * R) * i[3])
    return alpha0, cd0


# --- the damaged rotor's elements (annular inflow, the file's 40 stations) ------------------------------------------------
def annular(tips, alpha0, cd0, lambda_c=0.0):
    """C_T, C_Q and each blade's C_T: an annulus's momentum 4 l (l - lambda_c) x = its blades' lift, by bisection; each blade
    lifts to B of its tip, B = 1 - sqrt(2 C_T)/N (Sissingh), and drags to it."""
    ct = cq = 0.0
    for _ in range(PASSES):
        loss, blades, cq = 1 - math.sqrt(2 * max(ct, 0)) / N, [0.0] * N, 0.0
        for x, c in zip(X, C):
            th = helix(x) - alpha0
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
    height = C[k] * math.sin(helix(X[k])) + T[k] * math.cos(helix(X[k]))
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


def slap(lean, w, depth=0.001):
    """The slap of a tip meeting a hard face leaned lean (deg) at w (rad/s), as a share of its last station's flatwise strength:
    its flatwise speed u against the tip's flap stiffness and modal mass, u sqrt(k_f m_tip), m_tip = I_b/R^2, at most the tip's
    crush sigma_c c SLAP_WIDTH, on the arm from that station to the tip; over PROPORTIONAL it leaves a set, over 1 it breaks."""
    a = math.radians(lean)
    if a == 0:
        return 0.0
    arc = math.acos(1 - depth / (math.sin(a) * R))            # the tip's half-arc in the face
    u = w * R * math.sin(arc) * math.sin(a) / math.cos(a)     # the approach along the face's normal, over sin(beta) = cos a
    inertia = lost(0)[2]
    kf = inertia * ((2 * math.pi * FLAP_HZ) ** 2 + (SOUTHWELL - 1) * w * w) / R ** 2
    force = min(u * math.sqrt(kf * inertia / R ** 2), BLADE["crush_strength_pa"] * C[-1] * SLAP_WIDTH)
    return force * (1 - X[-1]) * R / (SECTION_FORM * BLADE["flexural_strength_pa"] * C[-1] * T[-1] ** 2 / 6)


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
def values():
    alpha0, cd0 = fit()
    return {"pitch_m": PITCH, "section_angle_rad": [round(helix(x), 6) for x in X], "zero_lift_angle_rad": round(alpha0, 4),
            "profile_drag": round(cd0, 3)}


def edited(text):
    for key, value in values().items():
        text, n = re.subn(rf'("{key}": {{"value": )(\[[^\]]*\]|[-\d.e]+)', lambda m, v=value: m.group(1) + json.dumps(v), text)
        assert n == 1, (key, n)
    return text


def check():
    held = {**{k: v["value"] for k, v in PROPS.items() if isinstance(v, dict) and "value" in v}, **BLADE}
    return [k for k, v in values().items() if held.get(k) != v]


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    p = print
    if "--write" in sys.argv:
        DRONE.write_text(edited(DRONE.read_text(encoding="utf-8")), encoding="utf-8", newline="\n")
        p("wrote drone.json's pitch, section angles, zero-lift angle and profile drag")
        return 0
    if "--check" in sys.argv:
        bad = check()
        p("drone.json's sheet: " + ("the script's" if not bad else "differs at " + ", ".join(bad)))
        return 1 if bad else 0

    alpha0, cd0 = fit()
    v = values()
    a0, cd = v["zero_lift_angle_rad"], v["profile_drag"]
    ct0, cq0 = uniform(a0, cd)
    p(f"1. The sections: the {PITCH / 0.0254:.0f}-inch helix, a {LIFT_SLOPE}/rad; the static point {THRUST:.2f} N, kappa {TORQUE / THRUST:.5f} m at {RPM} rpm")
    p(f"   fitted: alpha_L0 {math.degrees(alpha0):.3f} deg ({alpha0:.5f} rad), c_d0 {cd0:.4f}; flown {a0} rad, {cd}: "
      f"{ct0 * Q:.2f} N ({100 * (ct0 * Q / THRUST - 1):+.2f} %), kappa {cq0 * R / ct0:.5f} m ({100 * (cq0 * R / ct0 / (TORQUE / THRUST) - 1):+.2f} %)")

    p("\n2. The elements' axial ratio C_T(J)/C_T(0) against the props' table (EdgewiseThrustTests' band is 0.03)")
    for j, t in zip(PROPS["inflow_advance_ratio"]["value"], PROPS["inflow_thrust_ratio"]["value"]):
        if j > 0.3:
            break
        u, a = uniform(a0, cd, j / math.pi)[0] / ct0, annular([1] * N, a0, cd, j / math.pi)[0] / annular([1] * N, a0, cd)[0]
        p(f"   J {j:.3f}: table {t:.4f}; uniform inflow {u:.4f} ({u - t:+.4f}); annular with the tip loss {a:.4f} ({a - t:+.4f})")
    s = sum(c * x * x * H for x, c in zip(X, C)) * N / (math.pi * R)
    p(f"   the static thrust needs a mean lift coefficient of {2 * THRUST / Q / s:.2f}: the blade is near its stall at rest, where the measured curve is flat")

    whole = annular([1] * N, a0, cd)
    gone = annular([X[0]] + [1] * (N - 1), a0, cd)
    p(f"\n3. A blade lost at its root (its tip at the first station, {X[0] * R * 1e3:.1f} mm), static")
    p(f"   thrust x {gone[0] / whole[0]:.4f}, torque x {gone[1] / whole[1]:.4f} (the annular elements' own static {whole[0] * Q:.2f} N, {100 * (whole[0] * Q / THRUST - 1):+.1f} %)")
    for name, tips in (("5 mm off one blade", [1 - 0.005 / R, 1, 1]), ("12.7 mm off one", [0.9, 1, 1]), ("12.7 mm off all", [0.9] * 3)):
        cut = annular(tips, a0, cd)
        p(f"   {name}: thrust x {cut[0] / whole[0]:.4f}, torque x {cut[1] / whole[1]:.4f}")

    # A 9-inch prop of the 10-inch's pitch has the 10-inch's sections at 10/9 of it, so at one rpm T9/T10 = 0.9^4 x C_T(10/9)/C_T.
    rise = {b: uniform(a0, cd, 0, b, PITCH / 0.9)[0] / uniform(a0, cd, 0, b)[0] for b in (2, 3)}
    p("   the 9-inch prop of one pitch over the 10-inch, thrust at one rpm: APC's MR 4.5 (published, two blades) "
      + ", ".join(f"{n / t:.4f} at {rpm} rpm" for rpm, n, t in APC_9_10) + f"; on three blades x {rise[3] / rise[2]:.4f} (the elements' pitch effect "
      f"{rise[3]:.4f} against {rise[2]:.4f}); the affinity law {0.9 ** 4:.4f}")

    m, first, inertia = lost(X[0])
    full = lost(0)
    hub = BLADE["density_kg_m3"] * math.pi / 4 * (BLADE["hub_diameter_m"] ** 2 - BLADE["hub_bore_m"] ** 2) * BLADE["hub_thickness_m"]
    spin = N * full[2] + hub / 8 * (BLADE["hub_diameter_m"] ** 2 + BLADE["hub_bore_m"] ** 2)
    p(f"\n4. The blade: {full[0] * 1e3:.3f} g, three and the hub {1e3 * (N * full[0] + hub):.2f} g, {spin:.3e} kg.m2 about the shaft; "
      f"lost at the root {m * 1e3:.2f} g at {first / m * 1e3:.1f} mm, first moment {first * 1e3:.4f} g.m, inertia {inertia:.3e} kg.m2")
    p("   its pull and the bearings (C0r {:.0f} N):".format(MOTOR["bearing_static_rating_n"]["value"]))
    for name, w in (("766 rad/s, the 1 kg hover", 766), ("781 rad/s, the 1.7 kg hover (7,456 rpm)", 781), (f"{W:.0f} rad/s, 9,000 rpm", W)):
        pull = first * w * w
        loads, dents = bearings(pull)
        p(f"   {name}: {pull:.0f} N; upper {loads[0]:.0f} N, {dents[0] * 1e6:.2f} um; lower {loads[1]:.0f} N, {dents[1] * 1e6:.2f} um")

    p(f"\n5. The lead disc at full duty, its rim 1 mm in a face, {N} passes a turn (FloorTests); free it turns {pressed():.0f} rad/s")
    p(f"   the slap on the last station ({T[-1] * 1e3:.2f} mm thick), of its strength (a set over {BLADE['proportional_limit']}, a break over 1): "
      + ", ".join(f"{x} deg {slap(x, 1321):.3f}" for x in (1, 2, 5, 15)))
    for material, leans in (("concrete", (0, 1, 2, 5, 15)), ("timber", (10, 15, 20))):
        p(f"   {material}: " + "; ".join(f"{x} deg {pass_work(material, x, 1321):.3f} J a pass at 1321 rad/s, {pressed(material, x):.0f} rad/s" for x in leans))
    return 0


if __name__ == "__main__":
    sys.exit(main())
