"""w27-pilot-flight 1.3d, second part (D-174): the three-blade blade sheet's hand numbers.

drone.json's props.blade is the HQ1050-3 as letter T draws it (chord and thickness: w27 1.3c). This script gives the rest of the
sheet, and what one of its three blades is worth, written from the formulas and not from the C#:
- the sections: the prop's 5-inch helix (published: HQProp 10x5x3) at the file's stations, and the zero-lift angle and profile
  drag that make the flapping's elements (RotorFlappingSpec: uniform inflow, lift slope 5.7 A) give the props' static thrust and
  torque at 9,000 rpm: p7c-wind 1.6's rule, whose two-blade fit to APC's 10x4.5MR was -6.3 deg and 0.049 (D);
- the elements' axial ratio against the props' inflow table (EdgewiseThrustTests), and why linear lift cannot follow it;
- a rotor with a blade lost at its root and with all three trimmed (DamagedRotor's annular momentum with Sissingh's tip loss);
- the lost blade's mass, first moment and pull, and the bearings' loads (p7f-damage design 9, w27 1.7).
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


def uniform(alpha0, cd0, lambda_c=0.0):
    """C_T, C_Q: N a/(2 pi R) (J2 - l I1), N/(2 pi R) (a (l J2 - l^2 I1) + cd0 I3), 2 l (l - lambda_c) = C_T (Johnson)."""
    i, j = integrals([helix(x) - alpha0 for x in XF])
    k = N * LIFT_SLOPE / (2 * math.pi * R)
    # 2 l^2 - 2 l lambda_c = k (J2 - l I1): the quadratic's positive root
    b = k * i[1] - 2 * lambda_c
    lam = (-b + math.sqrt(b * b + 8 * k * j[2])) / 4
    return k * (j[2] - lam * i[1]), N / (2 * math.pi * R) * (LIFT_SLOPE * (lam * j[2] - lam * lam * i[1]) + cd0 * i[3])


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
    return 0


if __name__ == "__main__":
    sys.exit(main())
