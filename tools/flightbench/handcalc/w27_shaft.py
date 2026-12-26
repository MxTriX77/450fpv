"""Hand numbers for w27-pilot-flight 1.10c: a hub on its shaft under a short blow (docs/reviews/w27-shaft.md).

It prints every number the note states and every literal ShaftTests asserts for the blow, from drone.json as it is:

  1. the hub on its shaft: the stiffness over the two bearings, what rocks, its period, the hinge's softer swing;
  2. the response to a half-sine pulse, the closed form against the integrated spring;
  3. the law past the yield against the integrated yielding spring, its moment and its bend;
  4. the blows: 0.06 N·s in 10 µs, the least that bends and that breaks, a rotor stopped dead over 0.45 ms, the bearings;
  5. what the hinge's law asks of the steel; how long a contact's load lasts against the period;
  6. with --beam, what the one spring leaves out: the shaft as a beam on its two bearings, with the bell where it is, the
     blades, the bearings' give and a motor free to recoil.

It flies nothing and is no part of the sim. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_shaft.py [--beam]     # about 10 s; --beam adds about 20 s
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import air as A          # noqa: E402  drone.json's motor and props

PI = math.pi
V = {k: v["value"] for k, v in A.MOTOR["internals"].items()}
B = {k: v["value"] for k, v in A.SPEC["props"]["blade"].items() if isinstance(v, dict) and "value" in v}
D = V["shaft_diameter_m"]                                               # P
S = V["bearing_heights_m"][1] - V["bearing_heights_m"][0]               # A: the bearings' spacing
L = V["hub_height_m"] - V["bearing_heights_m"][1]                       # A: the hub over the upper bearing
E = V["shaft_modulus_pa"]                                               # P
INERTIA, SECTION = PI * D ** 4 / 64, PI * D ** 3 / 32
M_Y, M_U = V["shaft_yield_pa"] * SECTION, 16 / (3 * PI) * V["shaft_ultimate_pa"] * SECTION   # D: MotorShaft's
K_PHI = 0.05 * 3 * E * INERTIA / L                                      # A: ContactSpec.ShaftHingeShare
C0R, BALL = V["bearing_static_rating_n"], V["bearing_ball_diameter_m"]  # P
CAN = A.SPEC["parts"][[p["name"] for p in A.SPEC["parts"]].index("motor_rr")]
SHELL = CAN["diameter_m"]["value"] / 2 - V["can_thickness_m"] - V["back_iron_thickness_m"]      # the back iron's inner face
BAND = V["bell_band_m"][1] - V["bell_band_m"][0]
ARM = V["bell_centre_height_m"] - V["bearing_heights_m"][1]
BELL = V["bell_mass_kg"]                                                # A
HUB = B["density_kg_m3"] * PI / 4 * (B["hub_diameter_m"] ** 2 - B["hub_bore_m"] ** 2) * B["hub_thickness_m"]
RADIUS = A.PROPS["diameter_m"] / 2
SPAN = (B["stations_r_over_r"][1] - B["stations_r_over_r"][0]) * RADIUS
BLADE = sum(B["density_kg_m3"] * f * c * t * SPAN for f, c, t in zip(B["fill"], B["chord_m"], B["thickness_m"]))

# --- 1. the hub on its shaft (D) ---------------------------------------------------------------------------------------
K_THETA = 3 * E * INERTIA / (L + S)                                     # a side force at the hub over two simple supports
SHELL_ACROSS = BELL * (SHELL ** 2 / 2 + BAND ** 2 / 12)                 # the bell as a thin shell across its axis (A: MotorShaft's)
ROCKING = SHELL_ACROSS + BELL * ARM ** 2 + HUB * L ** 2
OMEGA = math.sqrt(K_THETA / ROCKING)
PERIOD = 2 * PI / OMEGA
KAPPA = K_THETA / K_PHI
SWING = 1 / math.sqrt(1 + KAPPA)


# --- 2. the response (P: the half-sine shock spectrum; D here) -----------------------------------------------------------
def response(ratio):
    """MotorShaft.Response: the undamped spring's peak under a half-sine pulse over its peak load's own."""
    x = 2 * ratio
    if x < 3:
        u = PI / 2 * (1 - x) if x < 1 else PI * (x - 1) / (x + 1)
        return PI * x / (1 + x) * (math.sin(u) / u if u > 1e-4 else 1 - u * u / 6)
    turn, n = 2 * PI / (x + 1), math.floor((x + 1) / 4)
    return max(math.sin(n * turn), math.sin((n + 1) * turn)) * x / (x - 1)


# --- 3. the yielding spring ----------------------------------------------------------------------------------------------
def fly(load, ratio, held, steps=800):
    """The hub's one spring flown (D): a half sine of peak moment load (N·m) for ratio of a period, the hinge yielding at held and
    hardening by k_φ. The shaft's peak moment and the hinge's turn."""
    tau = ratio * PERIOD
    dt = min(tau / 200, PERIOD / steps)
    turn = rate = plastic = t = best = 0.0
    m, h = 0.0, held
    end = tau + 1.2 * PERIOD / (SWING if held < 1e6 else 1)
    while t < end:
        f = load * math.sin(PI * (t + dt / 2) / tau) if t + dt / 2 < tau else 0.0
        rate += dt * (f - m) / ROCKING
        turn += dt * rate
        t += dt
        m = K_THETA * (turn - plastic)
        if abs(m) > h:
            step = (abs(m) - h) / (K_THETA + K_PHI)
            plastic += math.copysign(step, m)
            h += K_PHI * step
            m = math.copysign(h, m)
        best = max(best, abs(m))
        if t > tau:
            dt = PERIOD / steps
    return best, abs(plastic)


def shaft(load, ratio, held=M_Y):
    """MotorShaft's law: the shaft's peak moment for a blow whose peak force makes load at the bearing."""
    gain = response(ratio)
    peak = gain * load
    if peak <= held:
        return peak
    soft = response(ratio * SWING) / gain
    return math.sqrt(held ** 2 + (peak ** 2 - held ** 2) * soft ** 2)


def blow(impulse, time, held=M_Y):
    """The shaft's peak moment for an impulse on the hub (N·s) as a half sine of a time (s)."""
    return shaft(PI / 2 * impulse / time * L, time / PERIOD, held)


def least(target, time, held=M_Y):
    """The least impulse of a time whose peak moment reaches target."""
    lo, hi = 0.0, 100.0
    for _ in range(200):
        mid = (lo + hi) / 2
        lo, hi = (mid, hi) if blow(mid, time, held) < target else (lo, mid)
    return hi


# --- 6. the beam ---------------------------------------------------------------------------------------------------------
def factor(a):
    a = [r[:] for r in a]
    for k in range(len(a)):
        for i in range(k + 1, len(a)):
            if a[i][k]:
                f = a[i][k] = a[i][k] / a[k][k]
                for j in range(k + 1, len(a)):
                    a[i][j] -= f * a[k][j]
    return a


def solve(a, b):
    n, x = len(a), b[:]
    for i in range(n):
        x[i] -= sum(a[i][j] * x[j] for j in range(i))
    for i in range(n - 1, -1, -1):
        x[i] = (x[i] - sum(a[i][j] * x[j] for j in range(i + 1, n))) / a[i][i]
    return x


def beam(tau, clamp, give, extra, recoil, h=0.004):
    """The shaft as an Euler beam on two bearing springs (give, N/m), the bell clamped at a height over the upper bearing and rigid
    above it, extra kg of blades at the hub, the motor's fixed part held or free to recoil. A half-sine blow of 1 N·s at the hub: the
    peak moment at the upper bearing over L, and the two bearings' peak loads, each per N·s."""
    ei, mass = E * INERTIA, 7850 * PI * D * D / 4
    n = round((S + L) / h) + 1
    nd = 2 * n + (2 if recoil else 0)
    k, m = [[0.0] * nd for _ in range(nd)], [[0.0] * nd for _ in range(nd)]
    ke = [[12, 6 * h, -12, 6 * h], [6 * h, 4 * h * h, -6 * h, 2 * h * h], [-12, -6 * h, 12, -6 * h], [6 * h, 2 * h * h, -6 * h, 4 * h * h]]
    me = [[156, 22 * h, 54, -13 * h], [22 * h, 4 * h * h, 13 * h, -3 * h * h], [54, 13 * h, 156, -22 * h], [-13 * h, -3 * h * h, -22 * h, 4 * h * h]]
    for e in range(n - 1):
        stiff = ei * (100 if -S + e * h >= clamp - 1e-9 else 1)
        for a in range(4):
            for b in range(4):
                k[2 * e + a][2 * e + b] += stiff / h ** 3 * ke[a][b]
                m[2 * e + a][2 * e + b] += mass * h / 420 * me[a][b]
    up, hub, at = round(S / h), n - 1, round((S + clamp) / h)
    own, off = BELL - mass * L, ARM - clamp                              # the bell's mass has its share of the shaft (drone.json)
    m[2 * at][2 * at] += own
    m[2 * at][2 * at + 1] += own * off
    m[2 * at + 1][2 * at] += own * off
    m[2 * at + 1][2 * at + 1] += own * off * off + SHELL_ACROSS
    m[2 * hub][2 * hub] += HUB + extra
    # The fixed part (A): the stator and base, the motor's 113 g less the bell, a Ø31 × 20 mm cylinder 4 mm under the upper bearing, and
    # Rayleigh's share of the arm at its mid-plane, 19 mm under it.
    stator, arm = CAN["mass_kg"]["value"] - BELL, 0.2357 * 0.047
    total = stator + arm
    centre = -(stator * 0.004 + arm * 0.019) / total
    turn = stator * (0.0155 ** 2 / 4 + 0.02 ** 2 / 12 + (0.004 + centre) ** 2) + arm * (0.019 + centre) ** 2
    if recoil:
        m[2 * n][2 * n], m[2 * n + 1][2 * n + 1] = total, turn

    def links(node, z):
        return [(2 * node, 1.0)] + ([(2 * n, -1.0), (2 * n + 1, -(z - centre))] if recoil else [])
    ends = [links(0, -S), links(up, 0.0)]
    for link in ends:
        for a, ca in link:
            for b, cb in link:
                k[a][b] += give * ca * cb
    dt = min(1e-6, tau / 20)
    c = 4 / dt ** 2
    f = factor([[k[i][j] + c * m[i][j] for j in range(nd)] for i in range(nd)])
    u, v, acc, t, best = [0.0] * nd, [0.0] * nd, [0.0] * nd, 0.0, [0.0, 0.0, 0.0]
    peak = PI / 2 / tau
    while t < tau + 1.2e-3:                                              # Newmark's average acceleration
        t += dt
        w = [c * u[i] + 4 / dt * v[i] + acc[i] for i in range(nd)]
        b = [sum(m[i][j] * w[j] for j in range(nd) if m[i][j]) for i in range(nd)]
        b[2 * hub] += peak * math.sin(PI * t / tau) if t < tau else 0.0
        new = solve(f, b)
        an = [c * (new[i] - u[i]) - 4 / dt * v[i] - acc[i] for i in range(nd)]
        v = [v[i] + dt / 2 * (acc[i] + an[i]) for i in range(nd)]
        u, acc = new, an
        p = 2 * (up - 1)
        moment = ei * (6 * u[p] / h ** 2 + 2 * u[p + 1] / h - 6 * u[p + 2] / h ** 2 + 4 * u[p + 3] / h)
        now = [moment / L] + [give * sum(ca * u[a] for a, ca in link) for link in (ends[1], ends[0])]
        best = [max(x, abs(y)) for x, y in zip(best, now)]
    return best


def main():
    print(__doc__.split("\n")[0])
    print("\n1. the hub on its shaft")
    print(f"  M_y {M_Y:.4f} N·m, M_u {M_U:.4f}; the hub {L * 1e3:.0f} mm over the upper bearing, the bearings {S * 1e3:.0f} mm apart")
    print(f"  k_θ = 3EI/(l + s) {K_THETA:.1f} N·m/rad, {K_THETA / L ** 2 / 1e6:.3f}e6 N/m at the hub (clamped at the upper bearing, the review's 3EI/l³: {3 * E * INERTIA / L ** 3 / 1e6:.3f}e6)")
    print(f"  what rocks: the bell {(SHELL_ACROSS + BELL * ARM ** 2) * 1e6:.3f} and the prop's hub {HUB * L ** 2 * 1e6:.3f}, {ROCKING * 1e6:.3f}e-6 kg·m² in all, as {ROCKING / L ** 2 * 1e3:.1f} g at the hub "
          f"(the review's 20–58 g); the hub weighs {HUB * 1e3:.2f} g, a blade {BLADE * 1e3:.2f}")
    print(f"  ω_n {OMEGA:.1f} rad/s, T {PERIOD * 1e6:.2f} µs, a quarter {PERIOD * 1e6 / 4:.1f} µs (the review: 8,780 rad/s, 105–179 µs)")
    print(f"  past the yield k_φ {K_PHI:.2f} N·m/rad, k_θ/k_φ {KAPPA:.3f}: the swing's period {PERIOD / SWING * 1e3:.3f} ms, T × {1 / SWING:.4f}")

    print("\n2. the response to a half sine, τ over T: the closed form, the integrated spring, the short blow's 4τ/T")
    for r in (0.1, 0.25, 0.5, 1.0, 2.5, 10.0):
        print(f"  {r:5.2f}: {response(r):.6f}  {fly(1.0, r, 1e9, 4000)[0]:.5f}  {4 * r:.3f}")
    top = max((response(i / 1e4), i / 1e4) for i in range(1, 30000))
    print(f"  the most {top[0]:.4f} at {top[1]:.3f}; at 0.001 {response(0.001) / 0.004:.6f} of the short blow's; at 1000 {response(1000.0):.6f}; "
          f"across ½ {response(0.5 - 1e-9):.9f} {response(0.5):.9f} {response(0.5 + 1e-9):.9f}, across 1.5 {response(1.5 - 1e-9):.9f} {response(1.5):.9f}")

    print("\n3. past the yield: the law's peak moment over the integrated spring's, by τ/T and the elastic peak over M_y")
    times = (0.0143, 0.1, 0.25, 0.5, 0.65, 1.0, 1.5, 2.0, 2.5, 3.0, 4.0, 6.0, 8.8, 10.0)
    over = (1.1, 1.35, 1.5, 2.0, 3.0, 5.0)

    def beside(r, o, steps=800):
        load = o * M_Y / response(r)
        peak, turn = fly(load, r, M_Y, steps)
        return shaft(load, r) / peak, (shaft(load, r) - M_Y) / K_PHI / turn if turn > 0 else math.inf
    rows = [(r, [beside(r, o) for o in over]) for r in times]
    print("          " + "".join(f"{o:8.2f}" for o in over))
    for r, row in rows:
        print(f"  {r:7.4f} " + "".join(f"{x[0]:8.3f}" for x in row))
    print("  the hinge's turn, the law's over the spring's")
    for r, row in rows:
        print(f"  {r:7.4f} " + "".join(f"{x[1]:8.2f}" for x in row))
    scan = [(beside(r / 20, o, 400)[0], r / 20, o) for r in range(1, 241) for o in (1.1, 1.35, 1.5, 2.0, 2.5, 3.0, 4.0)]
    short = [x for x in scan if x[1] <= 0.65]
    most, least_ = max(scan), min(scan)
    print(f"  to 0.65 T from {min(short)[0]:.3f} to {max(short)[0]:.3f}; to 12 T the most {most[0]:.3f} at {most[1]:.2f} T and {most[2]:.2f} M_y, the least {least_[0]:.3f} at {least_[1]:.2f} T and {least_[2]:.2f} M_y")
    print("  three blades meet a ring in step every 1, 2 and 3 swings of the hub at " + ", ".join(f"{OMEGA / 3 / k:.0f}" for k in (1, 2, 3)) + " rad/s")

    print("\n4. the blows on the hub")
    short, stop = 10e-6, 450e-6
    m = blow(0.06, short)
    print(f"  0.06 N·s in 10 µs: a peak force of {PI / 2 * 0.06 / short:.0f} N, the shaft {m:.4f} N·m ({m / M_Y:.3f} M_y; the line's held mean {0.06 / short * L:.1f} N·m breaks it, M_u {M_U:.2f}); "
          f"the bearings {m / S + m / L:.1f} and {m / S:.1f} N; the hub takes {0.06 ** 2 / 2 / (ROCKING / L ** 2):.4f} J where the shaft stores {M_U ** 2 / 2 / K_THETA:.3f} to M_u")
    for name, f in (("upper", 1 / S + 1 / L), ("lower", 1 / S)):
        print(f"    the {name}'s dent {1e-4 * BALL * (m * f / C0R) ** 2 * 1e6:.4f} µm")
    for name, t in (("10 µs", short), ("0.45 ms", stop)):
        y, b = least(M_Y, t), least(M_U, t)
        elastic = M_U / (blow(1e-6, t) / 1e-6)
        print(f"  over {name}: bends from {y:.5f} N·s, breaks from {b:.5f} (an elastic shaft would reach M_u at {elastic:.4f}); the held mean bends from {M_Y / L * t:.5f}, breaks from {M_U / L * t:.5f}: "
              f"the law's over it {y / (M_Y / L * t):.3f} and {b / (M_U / L * t):.3f}")
    middle = (least(M_Y, short) + least(M_U, short)) / 2
    once = blow(middle, short)
    print(f"  a blow half way from bending to breaking in 10 µs, {middle:.5f} N·s: the hinge turns {(once - M_Y) / K_PHI:.6f} rad, the same again to "
          f"{(blow(middle, short, once) - M_Y) / K_PHI:.6f}; its elastic peak read as a held load would turn it {(PI / 2 * middle / short * L * response(short / PERIOD) - M_Y) / K_PHI:.3f}")
    print(f"  a stop of 2.3 N·s in 0.45 ms (the review's median): the shaft {blow(2.3, stop):.1f} N·m, the held mean {2.3 / stop * L:.1f}: broken by both")
    longer = PI / 2 * 0.3 / 3000
    print(f"  0.3 N·s in 0.1 ms whose pass pushes at most 3 kN: it lasts {longer * 1e6:.1f} µs, the shaft {blow(0.3, longer):.4f} N·m; unheld, at {PI / 2 * 0.3 / 1e-4:.0f} N, {blow(0.3, 1e-4):.4f}; "
          f"held to 3 kN and to its time, {shaft(3000 * L, 1e-4 / PERIOD):.4f}")
    full = (M_U - M_Y) / K_PHI
    work = (M_U ** 2 - M_Y ** 2) / 2 / K_PHI
    print(f"  the hinge turns {full:.4f} rad ({math.degrees(full):.1f}°) from M_y to M_u and takes {work:.2f} J, beside the spring's {M_U ** 2 / 2 / K_THETA:.2f}")

    print("\n5. the steel and the contacts")
    zone = (L + S) * (1 - M_Y / M_U)
    print(f"  the length past M_y at M_u {zone * 1e3:.1f} mm; the turn as a triangle of curvature over it strains the skin {2 * full / zone * D / 2 * 100:.1f} % at the bearing "
          "(a tempered alloy steel of 1.5 GPa stretches about 10 % before it breaks, P)")
    for name, k, mass in (("a can on a wall, 200 kN/m under 1 kg", 2e5, 1.0), ("the same under 0.3 kg", 2e5, 0.3)):
        half = PI * math.sqrt(mass / k)
        print(f"  {name}: half a swing {half * 1e3:.1f} ms, {half / PERIOD:.1f} T, response {response(half / PERIOD):.3f}")
    print(f"  one step held, 1 ms: {1e-3 / PERIOD:.2f} T; a pass of four, 0.25 ms: {0.25e-3 / PERIOD:.2f} T")

    if "--beam" not in sys.argv:
        return
    print("\n6. the beam: the moment over P·l, and the bearings' loads over P, 1/s (the one spring: "
          f"{OMEGA:.0f}, {OMEGA * (1 + L / S):.0f}, {OMEGA * L / S:.0f} for a short blow)")
    hertz = 3.5e7                                                       # D: Harris's δ = 4.36e-4·Q^(2/3)/D_w^(1/3) mm at 1 kN on eight balls
    shift = 1.5 * (BLADE + 0.0027)                                      # D: three blades, whole along their span, 2.7 g each across it (ρA over the bending wave's number)
    for name, clamp, give, extra, recoil in (
            ("the bare shaft, stiff bearings", L, 1e9, 0.0, False),
            ("the bearings' give", L, hertz, 0.0, False),
            ("and the blades", L, hertz, shift, False),
            ("and the motor free to recoil", L, hertz, shift, True),
            ("the bell's boss down to 4 mm, the give", 0.004, hertz, 0.0, False),
            ("and the blades", 0.004, hertz, shift, False),
            ("and the motor free to recoil", 0.004, hertz, shift, True)):
        rows = [beam(t, clamp, give, extra, recoil) for t in (10e-6, 100e-6)]
        print(f"  {name:40s} " + "   ".join(f"{round(t * 1e6)} µs: " + " ".join(f"{x:6.0f}" for x in r) for t, r in zip((10e-6, 100e-6), rows)))
    print("  the one spring over 100 µs:              " + f"{response(1e-4 / PERIOD) * PI / 2 / 1e-4:.0f} {response(1e-4 / PERIOD) * PI / 2 / 1e-4 * (1 + L / S):.0f} "
          f"{response(1e-4 / PERIOD) * PI / 2 / 1e-4 * L / S:.0f}")


if __name__ == "__main__":
    main()
