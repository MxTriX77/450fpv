"""Hand numbers for openspec/changes/w26-contact-step/design.md (task 1.1): the contact's modes against the 1 ms step (§2, as task
1.1 measured and corrected it), the contact probe's one-step change (§3.5), the sockets' friction (§5.3) and the numbers §7.1-§7.5
close their items with. Each is the design's formula on drone.json's and surfaces.json's values, worked here without the sim core,
so a reviewer can set it beside `dotnet run -c Release --project tools/flightbench -- --contact-modes`, which builds the same table
from the code (a full six-degree-of-freedom modal analysis; here each rocking mode is the two-by-two of the rock and the sway it
drags). Run: python tools/flightbench/handcalc/contact_step.py. Each input is labelled measured, published, derived or assumed."""
import json
import math
import os

ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "..")
DRONE = json.load(open(os.path.join(ROOT, "assets-src", "drone", "drone.json"), encoding="utf-8"))
SURF = json.load(open(os.path.join(ROOT, "assets-src", "surfaces.json"), encoding="utf-8"))
G = 9.80665
DT = 0.001                                                  # the flight's step, s (PHB-01)
GROUND_BOUND, PAIR_BOUND, S_BOUND = 0.316, 0.775, 1.0       # assumed (D-153)


def v(block, key):
    return block[key]["value"]


def series(a, b):
    return a * b / (a + b) if a > 0 and b > 0 else 0.0


# ---------------------------------------------------------------------------------------------------------------------
# Inputs
# ---------------------------------------------------------------------------------------------------------------------
LEGS, TUBE, CLAMP, CONTACTS = DRONE["legs"], DRONE["legs"]["tube"], DRONE["legs"]["clamp"], DRONE["contacts"]
PARTS = {p["name"]: p for p in DRONE["parts"]}
SHAPES = {s["name"]: {k: (x["value"] if isinstance(x, dict) and "value" in x else x) for k, x in s.items()} for s in CONTACTS["shapes"]}
K_LEG = v(LEGS, "stiffness_n_per_m")                        # derived (drone.json)
C_LEG = v(LEGS, "damping_n_s_per_m")                        # assumed (drone.json, ζ 0.2)
RATIO = v(CONTACTS, "friction_stiffness_ratio")             # assumed 0.5 (drone.json; §5.5's derived 0.8235 is task 1.2's)
SHARE = v(CONTACTS, "damping_mass_share")                   # assumed (drone.json): a shape's damper 2ζ·sqrt(k·m·share)
D_O, D_I = v(TUBE, "outer_diameter_m"), v(TUBE, "inner_diameter_m")   # measured / published
E_TUBE, L = v(TUBE, "modulus_pa"), v(TUBE, "free_length_m")           # published / derived
I_TUBE = math.pi * (D_O ** 4 - D_I ** 4) / 64
K_SIDE = 3 * E_TUBE * I_TUBE / L ** 3                       # derived: the tube's 3EI/L^3 at its foot, 1069 N/m (LegGive)
C_SIDE_ZETA = v(TUBE, "loss_factor") / 2                    # derived: the tube's own η/2
GRIP, PLAY = v(CLAMP, "grip_length_m"), v(CLAMP, "play_rad")          # derived / assumed (LA-007)
TIP_R = v(LEGS, "foot_radius_m")                            # measured (photo W)
A_TIP = math.pi * TIP_R ** 2
# ContactSpec's tip constants (labelled there): z_ref 25 mm derived, α_E 2.5 published, ν 0.3 assumed, r_s 0.01 assumed, N_kt 15
# published, J 0.5 published.
Z_REF, ALPHA_E, NU, R_S, N_KT, J = 0.025, 2.5, 0.3, 0.01, 15.0, 0.5
RETURN = (1 - NU * NU) * A_TIP / (2 * TIP_R * ALPHA_E)     # derived: the face's elastic return δ_e, 1.715 mm (Sneddon's punch)
FIRM = SURF["constants"]["firm_layer_n_per_m3"]["value"] * A_TIP      # assumed (surfaces.json): past max_sink_m
SUPPORT = SHAPES["support_rr"]
X_TIP = abs(SUPPORT["a_m"][0])                              # derived: half the stance, both ways (0.1422 m)
Y_TIP = SUPPORT["a_m"][1] - SUPPORT["radius_m"]             # derived: the tips' lowest point under the arm plane (-0.234 m)
R_TIP = math.hypot(X_TIP, X_TIP)
CLAMP_EDGE = v(PARTS["clamp_rr"], "position_m")[1] - v(PARTS["clamp_rr"], "size_m")[1] / 2   # the jaws' bottom edge (derived)
POST = v(DRONE["stand"], "post_radius_m") * math.sqrt(0.5)  # derived (LaunchStand: a post under each motor diagonal)
BLADE_ZETA = 0.01                                           # assumed (DroneSpec.BladeDampingRatio)
# The mass build at each loadout with the spool full (derived: DroneSpec.BuildMass, as `flightbench --contact-modes` prints it): the
# mass (kg), the inertia about the centre of mass (pitch about x, yaw about y, roll about z, kg m^2; the frame's symmetry leaves no
# products) and the centre of mass's height from the arm plane (m). The design's §2 inputs before task 1.1 were 0.038 / 0.055 / 0.035
# at 0 kg and 0.060 / 0.070 / 0.053 at 2 kg (fore-aft-balance.md §5, w17-four-legs 1.5); the build moved them by up to 14 %.
MASS = {
    "0 kg": dict(m=3.9582, ixx=0.0370, iyy=0.0552, izz=0.0359, y=-0.0423, payload=0.0),
    "1 kg": dict(m=4.9582, ixx=0.0504, iyy=0.0590, izz=0.0464, y=-0.0200, payload=1.0),
    "2 kg": dict(m=5.9582, ixx=0.0682, iyy=0.0671, izz=0.0578, y=-0.0018, payload=2.0),
    "0 kg, legs off": dict(m=3.8990, ixx=0.0353, iyy=0.0528, izz=0.0343, y=-0.0417, payload=0.0),
}


def soil(name, wet="dry"):
    return {k: (x["value"] if isinstance(x, dict) and "value" in x else x) for k, x in SURF["surfaces"][name][wet].items()}


# ---------------------------------------------------------------------------------------------------------------------
# §2: the mode table by hand
# ---------------------------------------------------------------------------------------------------------------------
def m_eff(b, p, n):
    """1/(1/m + (r x n).I^-1.(r x n)) at the body point p (arm-plane axes), r from the centre of mass."""
    r = (p[0], p[1] - b["y"], p[2])
    rn = (r[1] * n[2] - r[2] * n[1], r[2] * n[0] - r[0] * n[2], r[0] * n[1] - r[1] * n[0])
    return 1 / (1 / b["m"] + rn[0] ** 2 / b["ixx"] + rn[1] ** 2 / b["iyy"] + rn[2] ** 2 / b["izz"])


def ways(way):
    """The normals a shape meets: a floor below, a floor above, or every other way (5 elevations x 24 azimuths)."""
    if way == "below":
        return [(0.0, 1.0, 0.0)]
    if way == "above":
        return [(0.0, -1.0, 0.0)]
    return [(math.cos(math.radians(el)) * math.cos(k * math.pi / 12), math.sin(math.radians(el)),
             math.cos(math.radians(el)) * math.sin(k * math.pi / 12)) for el in (-60, -30, 0, 30, 60) for k in range(24)]


def shape(b, ends, radius, k, k_up, zeta, way):
    """A shape's worst end met that way: its spring along the normal 1/(up/k_up + (1 - up)/k), its damper 2ζ·sqrt(k·m·share)."""
    best = None
    for n in ways(way):
        up = n[1] * n[1]
        kn = 1 / (up / k_up + (1 - up) / k)
        for a in ends:
            m = m_eff(b, (a[0] - n[0] * radius, a[1] - n[1] * radius, a[2] - n[2] * radius), n)
            w = math.sqrt(kn / m) * DT
            if best is None or w > best[2]:
                best = (kn, m, w, 2 * zeta * math.sqrt(kn * b["m"] * SHARE))
    kn, m, w, c = best
    return kn, m, w, w * w + 2 * c * DT / m


def rocking(b, kv, kh, cv, ch, x, y, inertia):
    """Four mounts at ±x in plan and height y (arm-plane axes): about the axis the vertical springs give 4·kv·x^2, and the mounts'
    springs across, at h = y - y_cm under the centre of mass, couple the rock with the sway it drags (derived). The 2x2's roots: the
    sway's (low) and the rock's (high) ω·dt, the rock's stiffness, and its test value on the uncoupled dampers."""
    h = y - b["y"]
    k11, k12, k22 = 4 * kh, -4 * kh * h, 4 * kv * x * x + 4 * kh * h * h
    p, q = k11 / b["m"] + k22 / inertia, (k11 * k22 - k12 * k12) / (b["m"] * inertia)
    lo, hi = (p - math.sqrt(p * p - 4 * q)) / 2, (p + math.sqrt(p * p - 4 * q)) / 2
    w = math.sqrt(hi) * DT
    return dict(sway=math.sqrt(lo) * DT, k=hi * inertia, w=w, S=w * w + 2 * (4 * cv * x * x + 4 * ch * h * h) * DT / inertia)


class Soil:
    """A tip's soil (ContactModel.Tips): the face's loading line K·z (K = q_t/z_ref·A_t), its unloading line K·z_m/δ_e from a deepest
    sink z_m (never below K), the firm layer past max_sink_m, and the shaft's grip g·z^2 + w·z (g = r_s·k_t·πD/2, w = c_a·πD)."""

    def __init__(self, name, wet):
        s = soil(name, wet)
        self.K = s["tip_resistance_pa"] / Z_REF * A_TIP
        self.grip = R_S * s["tip_resistance_pa"] / Z_REF * math.pi * D_O / 2
        self.wall = s["interface_adhesion_pa"] * math.pi * D_O
        self.max_sink = s["max_sink_m"]

    def load(self, z):
        return self.K * z + (FIRM * (z - self.max_sink) if z > self.max_sink else 0) + self.grip * z * z + self.wall * z

    def sink(self, f):
        return bisect(lambda z: self.load(z) - f, 0, 10)

    def unload(self, zmax):
        return self.K * zmax / RETURN if zmax > RETURN else self.K

    def state(self, zmax, share, loading):
        """At rest carrying share after a deepest sink zmax (or on the loading line): the springs along the tip (at rest the grip's
        stick, RATIO x the unloading line, in parallel), the unloading line the anchor across scales with, and the sink."""
        if loading or self.load(zmax) < share * (1 - 1e-9):
            z = self.sink(share)
            return self.K + 2 * self.grip * z + self.wall + (FIRM if z > self.max_sink else 0), self.unload(z), z
        ku = self.unload(zmax)
        z = zmax - (self.load(zmax) - share) / (ku + (FIRM if zmax > self.max_sink else 0))
        return ku * (1 + RATIO) + (FIRM if z > self.max_sink else 0), ku, z


def bisect(f, lo, hi):
    """The root of an increasing f between lo and hi."""
    for _ in range(200):
        mid = 0.5 * (lo + hi)
        if f(mid) > 0:
            hi = mid
        else:
            lo = mid
    return 0.5 * (lo + hi)


def payload_end(b):
    """The bottle's fore end at the build's payload, its point under a floor overhead: drone.json's 1 kg body scaled by the cube root
    of the mass ratio away from the arm plane (DroneSpec.ScaleAwayFromArmPlane, DRN-03)."""
    part, s_ = PARTS["payload"], (b["payload"] / v(PARTS["payload"], "mass_kg")) ** (1 / 3)
    pos, d = v(part, "position_m"), v(part, "diameter_m")
    centre = pos[1] + d / 2 * (s_ - 1)
    fore = SHAPES["payload_fore"]
    return [0.0, centre + (fore["a_m"][1] - pos[1]) * s_, (fore["a_m"][2] - pos[2]) * s_], fore["radius_m"] * s_


def table():
    print("== §2: the mode table by hand (the code's own: flightbench --contact-modes; tips at (±%.4f, %.3f, ±%.4f) m) ==" % (X_TIP, Y_TIP, X_TIP))
    print("  %-4s %-92s %9s %7s %6s %6s %5s %6s" % ("row", "pair", "k", "m_eff", "w*dt", "steps", "S", "E"))

    def row(ref, name, k, m, w, S=None):
        print("  %-4s %-92s %9.0f %7.4f %6.3f %6.1f %5s %5.1f%%" % (ref, name, k, m, w, math.pi / w, "-" if S is None else "%.2f" % S, w * w / 4 * 100))

    kh_rigid = series(K_SIDE, RATIO * K_LEG)
    for tag in ("0 kg", "2 kg"):
        b = MASS[tag]
        share = b["m"] * SHARE
        ch = series(2 * C_SIDE_ZETA * math.sqrt(K_SIDE * share), math.sqrt(RATIO) * C_LEG)
        m = m_eff(b, (X_TIP, Y_TIP, X_TIP), (0, 1, 0))
        w = math.sqrt(K_LEG / m) * DT
        row("1", "one tip on a rigid face, " + tag, K_LEG, m, w, w * w + 2 * C_LEG * DT / m)
        w = math.sqrt(4 * K_LEG / b["m"]) * DT
        row("2", "four tips, heave, " + tag, 4 * K_LEG, b["m"], w, w * w + 2 * 4 * C_LEG * DT / b["m"])
        for axis, inertia in (("roll", b["izz"]), ("pitch", b["ixx"])):
            r = rocking(b, K_LEG, kh_rigid, C_LEG, ch, X_TIP, Y_TIP, inertia)
            row("3" + axis[0], "four tips, %s, %s: the legs' %.0f N m/rad and the side chains' %.0f (h %.4f m), coupled" % (
                axis, tag, 4 * K_LEG * X_TIP ** 2, 4 * kh_rigid * (Y_TIP - b["y"]) ** 2, Y_TIP - b["y"]), r["k"], inertia, r["w"], r["S"])
        r = rocking(b, K_LEG, kh_rigid, C_LEG, ch, X_TIP, Y_TIP, b["izz"])
        row("7", "sway on four held feet past the play, %s (%.0f N/m a leg: 1069 in series with %.0f), coupled" % (
            tag, kh_rigid, RATIO * K_LEG), r["sway"] ** 2 / DT ** 2 * b["m"], b["m"], r["sway"])
    b = MASS["0 kg"]
    w4 = b["m"] * G / 4
    for ref, name, state in (("5", "meadow_sod", "loading"), ("4", "meadow_sod", 1.0), ("4", "meadow_sod", 1.5), ("6", "dry_crust", 0.015)):
        s = Soil(name, "dry")
        zmax = 0 if state == "loading" else s.sink(state * w4) if state != 0.015 else 0.015
        ks, ku, z = s.state(zmax, w4, state == "loading")
        kv, kh = series(K_LEG, ks), series(K_SIDE, RATIO * ku)
        r = rocking(b, kv, kh, 0, 0, X_TIP, Y_TIP, b["izz"])
        what = "loading" if state == "loading" else "at rest after a set-down of %.1f" % state if state != 0.015 else "after z_m 15 mm"
        row(ref, "four tips in %s dry, %s, roll: z %.1f mm, k_u %.0f, along %.0f N/m a leg, across %.0f" % (name, what, z * 1e3, ku, kv, kh),
            r["k"], b["izz"], r["w"])
    tube = SHAPES["leg_rr"]
    low, jaw, high = tube["b_m"], [tube["b_m"][0], CLAMP_EDGE, tube["b_m"][2]], tube["a_m"]
    row("9", "a leg's free tube (6 600 N/m, assumed, LA-030), the worst other way, at its foot",
        *shape(b, [low, jaw], tube["radius_m"], tube["stiffness_n_per_m"], tube["stiffness_n_per_m"], tube["damping_ratio"], "other"))
    hub, R = SHAPES["disc_rr"]["a_m"], SHAPES["disc_rr"]["radius_m"]
    out = math.hypot(hub[0], hub[2])
    motor = SHAPES["motor_rr"]
    tip = [hub[0] + R * hub[0] / out, hub[1], hub[2] + R * hub[2] / out]
    row("10", "a blade flat at its tip on a floor below (its mount's %.0f N/m at most)" % motor["stiffness_up_n_per_m"],
        *shape(b, [tip], 0, motor["stiffness_up_n_per_m"], motor["stiffness_up_n_per_m"], BLADE_ZETA, "below"))
    off, arm = MASS["0 kg, legs off"], SHAPES["arm_rr_a"]
    kv = arm["stiffness_up_n_per_m"]
    cv = 2 * arm["damping_ratio"] * math.sqrt(kv * off["m"] * SHARE)
    r = rocking(off, kv, RATIO * kv, cv, math.sqrt(RATIO) * cv, POST, -arm["radius_m"], off["izz"])
    row("11", "legs off: an arm on each of four posts (%.0f N/m), roll, coupled" % kv, r["k"], off["izz"], r["w"], r["S"])
    two = MASS["2 kg"]
    end, radius = payload_end(two)
    row("12", "the bottle against a floor overhead, 2 kg, at its end (100 kN/m, assumed)", *shape(two, [end], radius, 1e5, 1e5, 0.2, "above"))
    noz = SHAPES["coil_nozzle"]
    row("13", "the canister's nozzle on a floor below (100 kN/m, ζ 0.2, assumed)",
        *shape(b, [noz["a_m"], noz["b_m"]], noz["radius_m"], 1e5, 1e5, noz["damping_ratio"], "below"))
    row("14", "a motor's can, the worst other way (200 kN/m, 12 kN/m along its axis, ζ 0.1)",
        *shape(b, [motor["a_m"]], motor["radius_m"], motor["stiffness_n_per_m"], motor["stiffness_up_n_per_m"], motor["damping_ratio"], "other"))
    row("15", "a leg's tube in its jaws, the worst other way (308 kN/m across, 17.7 kN/m along, ζ 0.2)",
        *shape(b, [jaw, high], tube["radius_m"], v(CLAMP, "mount_side_stiffness_n_per_m"), v(CLAMP, "mount_stiffness_n_per_m"), tube["damping_ratio"], "other"))
    row("16", "an arm's edge, the worst other way (310 kN/m in its plane, 18 kN/m across, ζ 0.1)",
        *shape(b, [arm["a_m"], arm["b_m"]], arm["radius_m"], arm["stiffness_n_per_m"], arm["stiffness_up_n_per_m"], arm["damping_ratio"], "other"))
    st = SHAPES["stack_right"]
    for tag in ("0 kg", "2 kg", "0 kg, legs off"):
        row("17", "the stack at a capsule's end, the worst other way (1 MN/m, ζ 0.1, assumed), " + tag,
            *shape(MASS[tag], [st["a_m"], st["b_m"]], st["radius_m"], st["stiffness_n_per_m"], st["stiffness_n_per_m"], st["damping_ratio"], "other"))
    print("  the bounds (assumed, D-153): a ground pair w*dt <= %.3f, every pair <= %.3f and S <= %.0f; E is a make or break's ¼(w*dt)^2"
          % (GROUND_BOUND, PAIR_BOUND, S_BOUND))


# ---------------------------------------------------------------------------------------------------------------------
# §3.5, §5.3, §7.1-§7.5
# ---------------------------------------------------------------------------------------------------------------------
def probe():
    k, z_e, z_j = 52300, 0.22, 0.1025                       # the skids' fixture (drone_skids.json): k, the skid ends' and joints' z
    theta_dot = 0.02 * 2 * math.pi * 2                      # the probe's prescribed rock, ±0.02 rad at 2 Hz, through level
    jump = k * theta_dot * DT * (2 * z_e ** 2 + (z_e + z_j) * z_j)
    limit = 2.55 / 5                                        # the probe's own: a fifth of a skid end's W/4 x z_e (ledger §0)
    print("== §3.5: the probe's one-step change of a corner's support moment ==")
    print("  k*theta'*dt*(2 z_e^2 + (z_e + z_j) z_j) = %.0f x %.4e x %.5f = %.3f N m against its limit %.2f N m: past it for any k over %.1f kN/m" % (
        k, theta_dot * DT, 2 * z_e ** 2 + (z_e + z_j) * z_j, jump, limit, k * limit / jump / 1e3))


def sockets():
    b = MASS["1 kg"]
    p = b["m"] * G / 4
    mus, muk = 0.27, 0.15                                   # published (§5.1; task 1.2 writes them)
    gl, c = GRIP / L, PLAY * GRIP                           # derived: the lever g/L and the clearance the play is
    cross = muk * p * c
    print("== §5.3: the sockets' friction (1 kg: %.3f kg, %.2f N a leg) ==" % (b["m"], p))
    print("  g/L %.4f; the hold at the tip %.4f|P| static, %.4f|P| kinetic; at rest %.3f / %.3f N a leg, %.2f N four legs; at a touchdown's 48 N %.2f N" % (
        gl, mus * gl, muk * gl, mus * gl * p, muk * gl * p, 4 * mus * gl * p, mus * gl * 48))
    print("  one crossing of the clearance (c %.3f mm): %.2f mJ a leg, %.2f mJ four legs" % (c * 1e3, cross * 1e3, 4 * cross * 1e3))
    for speed in (0.024, 0.016, 0.050):
        e = 0.5 * b["m"] * speed ** 2
        print("  a sway of %.0f mm/s: %.2f mJ, %.2f crossings" % (speed * 1e3, e * 1e3, e / (4 * cross)))


def liftoff():
    b = MASS["1 kg"]
    w, w4 = b["m"] * G, b["m"] * G / 4
    inertia = (b["ixx"] + b["izz"]) / 2                     # about the diagonal through the held tip
    share = inertia / (inertia + b["m"] * R_TIP ** 2)
    lever = R_TIP / (inertia + b["m"] * R_TIP ** 2)

    def turn(t, e0, rate):                                  # the turn about the held corner under the thrust's excess e0 + rate·W·t
        return lever * (e0 * t * t / 2 + rate * w * t ** 3 / 6)

    print("== §7.1: a liftoff's last corner (1 kg; the last held corner carries I/(I + m r^2) = %.3f of the thrust's excess) ==" % share)
    for name, wet, rate in (("meadow_sod", "dry", 0.72), ("meadow_sod", "wet", 0.41), ("dirt_track", "dry", 0.72)):
        s = Soil(name, wet)
        sinks = []
        for lam in (1.0, 1.5):                              # the set-down's press on the face's loading line, back to the share
            zm = lam * w4 / s.K
            sinks.append(zm - (lam - 1) * w4 / s.unload(zm))
        holds = [s.grip * z * z + s.wall * z for z in sinks]
        alone = (holds[1] - holds[0]) / (share * rate * w)
        half = [bisect(lambda t: math.degrees(turn(t, h / share, rate)) - 0.5, 0, 2) for h in holds]
        turned = math.degrees(turn(alone, holds[0] / share, rate))
        print("  %-10s %-3s sink %.1f-%.1f mm, a leg's hold %.2f-%.2f N, the deepest over the next %.2f N, alone %.0f ms (rise %.2f/s): %s" % (
            name, wet, sinks[0] * 1e3, sinks[1] * 1e3, holds[0], holds[1], holds[1] - holds[0], alone * 1e3, rate,
            "a turn of %.2f deg in that time" % turned if turned < 0.5 else "0.5 deg within %.0f-%.0f ms" % (min(half) * 1e3, max(half) * 1e3)))
    s = Soil("dry_crust", "dry")
    hold = s.grip * 0.015 ** 2
    t = bisect(lambda t: math.degrees(turn(t, hold / share, 0.72)) - 0.5, 0, 2)
    print("  dry crust after a 15 mm landing: a hold of %.2f N, 0.5 deg in %.0f ms" % (hold, t * 1e3))


def bounce():
    """A cut landing on one leg (a quarter of the 1 kg drone): the leg's spring and damper in series with the ground. Rigid, the face
    force is max(0, k·x + c·x'). On soil a massless tip carries the leg's push into the face's law (the loading line and its grip,
    the unloading line from the deepest sink) and its damper c_s·A_t: (c + c_s·A_t)·z' = k·(d - z) + c·d' - F(z). Explicit at 10 us
    (derived; the grip's hold on the way out is §7.1's and is left out). The rebound is the speed at which the tip leaves."""
    b = MASS["1 kg"]
    m = b["m"] / 4
    print("== §7.2: a cut landing's rebound (1 kg, a quarter of the drone on one leg, gravity only) ==")
    for name, wet in (("asphalt", "dry"), ("dirt_track", "dry"), ("dry_crust", "dry"), ("meadow_sod", "dry"), ("meadow_sod", "wet")):
        rigid = name == "asphalt"
        s = None if rigid else Soil(name, wet)
        q = soil(name, wet)
        dampers = [(0.0, "")]
        if not rigid:                                       # §6.1: c_s = 3.4·sqrt(G·ρ)/(π(1 - ν)), G = α_E·q_t/(2(1 + ν))
            derived = 3.4 * math.sqrt(ALPHA_E * q["tip_resistance_pa"] / (2 * (1 + NU)) * q["bulk_density_kg_m3"]) / (math.pi * (1 - NU))
            dampers = [(q["damping_ns_per_m3"], "carried c_s %.1e" % q["damping_ns_per_m3"]), (derived, "derived c_s %.1e (§6.1)" % derived)]
        for cs, label in dampers:
            for v0 in (0.5, 1.0):
                d, dd, z, zmax, t, h, up = 0.0, v0, 0.0, 0.0, 0.0, 1e-5, None
                while t < 1.0:
                    if rigid:
                        f = K_LEG * d + C_LEG * dd
                    else:
                        fs = s.load(z) if z >= zmax else max(0.0, s.load(zmax) - s.unload(zmax) * (zmax - z))
                        zdot = (K_LEG * (d - z) + C_LEG * dd - fs) / (C_LEG + cs * A_TIP)
                        if fs <= 0 and zdot < 0:
                            zdot = 0.0
                        f = fs + cs * A_TIP * zdot
                        z += zdot * h
                        zmax = max(zmax, z)
                    if f <= 0 and dd < 0:
                        up = -dd
                        break
                    dd += (G - max(f, 0.0) / m) * h
                    d += dd * h
                    t += h
                e = 0.0 if up is None else up / v0
                print("  %-11s %-9s %-30s %.1f m/s: e %.2f, a rebound of %4.1f mm, the deepest sink %4.1f mm" % (
                    name, wet, label, v0, e, (0 if up is None else up * up / (2 * G)) * 1e3, zmax * 1e3))


def slope():
    b1, b2 = MASS["1 kg"], MASS["2 kg"]
    h1, h2 = b1["y"] - Y_TIP, b2["y"] - Y_TIP
    kh = series(K_SIDE, RATIO * K_LEG)
    w = b1["m"] * G
    across = w * math.sin(math.radians(30)) / 4
    shift = across / kh + PLAY * L / 2
    print("== §7.3: the slope (1 kg: the centre of mass %.3f m over the tips) ==" % h1)
    print("  over past %.1f deg (2 kg, %.3f m: %.1f deg), on a diagonal past %.1f deg" % (
        math.degrees(math.atan(X_TIP / h1)), h2, math.degrees(math.atan(X_TIP / h2)), math.degrees(math.atan(R_TIP / h1))))
    print("  at 30 deg a leg carries %.2f N across: %.1f mm over %.0f N/m and %.2f mm of play, %.1f mm; %.2f deg off the tip-over" % (
        across, across / kh * 1e3, kh, PLAY * L / 2 * 1e3, shift * 1e3,
        math.degrees(math.atan(X_TIP / h1)) - math.degrees(math.atan((X_TIP - shift) / h1))))
    q = soil("meadow_sod", "wet")
    z = 0.024
    lateral = q["tip_resistance_pa"] / Z_REF * D_O / N_KT * (1.5 * z * z + J * z ** 3 / (3 * D_O))   # Matlock's p_u over 0..z, c_u = q(z)/N_kt
    along, normal = w * math.sin(math.radians(26)), w * math.cos(math.radians(26))
    print("  wet meadow sod at 26 deg: %.1f N along against 4 x %.2f N of soil before the shafts (24 mm) and %.2f x %.1f N: %.1f N;"
          " tan 26 = %.3f against mu_s %.2f" % (along, lateral, q["friction_static"], normal, 4 * lateral + q["friction_static"] * normal,
                                                 math.tan(math.radians(26)), q["friction_static"]))


def wind():
    b = MASS["2 kg"]
    w, h = b["m"] * G, b["y"] - Y_TIP
    aero = DRONE["aero"]
    push = 0.5 * v(aero, "air_density_kg_m3") * v(aero, "drag_coefficient") * v(aero, "body_area_m2")[0] * 8 ** 2
    print("== §7.4: the side wind (2 kg: %.2f N; the centre of mass %.3f m over the tips) ==" % (w, h))
    for share, name, wet in ((0.92, "meadow_sod", "dry"), (0.85, "meadow_sod", "saturated")):
        ground, mu = (1 - share) * w, soil(name, wet)["friction_static"]
        print("  thrust %.2f of the weight on %s %s: %.2f N on the ground; Coulomb %.2f x %.2f = %.2f N; over its lee tips at %.2f N" % (
            share, name, wet, ground, mu, ground, mu * ground, X_TIP / h * ground))
    print("  8 m/s across: the body's drag %.2f N (½ rho C_d A v^2, the file's side area)" % push)


def drift():
    b1, b2 = MASS["1 kg"], MASS["2 kg"]
    # The socket as drawn (w26-contact-step 1.16, D-164): clamp_rr's box (x across its arm, y its height, z along it) less the
    # bore, on its diagonal (a drift along body x meets the box turned along the diagonal arm there), at its root (the box's top),
    # as the clamp edge's moment: S_face/sqrt(2) times L/(L + h).
    box = v(PARTS["clamp_rr"], "size_m")
    face = (box[0] * box[2] ** 3 / 12 - math.pi * D_O ** 4 / 64) / (box[2] / 2)
    zs = face / math.sqrt(2) * L / (L + box[1])
    lo, hi = (x * zs for x in v(CLAMP, "interlayer_strength_bounds_pa"))
    m_socket = v(CLAMP, "interlayer_strength_pa") * zs
    f = m_socket / L
    sy = v(TUBE, "yield_stress_pa")
    print("== §7.5: a drift landing ==")
    print("  the socket cracks (on its diagonal, at its root) at %.1f MPa x %.4e m^3 = %.3f N m at the clamp's edge (%.2f-%.2f): %.2f N across at the tip (%.1f-%.1f); the tube yields at %.3f N m,"
          " its plastic moment %.2f" % (v(CLAMP, "interlayer_strength_pa") / 1e6, zs, m_socket, lo, hi, f, lo / L, hi / L,
                                        sy * I_TUBE / (D_O / 2), sy * (D_O ** 3 - D_I ** 3) / 6))
    for ratio in (0.5, 0.8235):
        k = series(K_SIDE, ratio * K_LEG)
        print("  four chains at %.2f N (ratio %.4f, k %.0f N/m): %.3f J; the drift at 1.5 m/s carries %.2f J (1 kg) to %.2f J (2 kg)" % (
            f, ratio, k, 4 * 0.5 * f * f / k, 0.5 * b1["m"] * 1.5 ** 2, 0.5 * b2["m"] * 1.5 ** 2))
    print("  asphalt's feet (mu_s %.2f) slide only under %.1f N a leg" % (soil("asphalt")["friction_static"], f / soil("asphalt")["friction_static"]))
    k = series(K_SIDE, 0.8235 * K_LEG)
    h = b1["y"] - Y_TIP
    for axis, inertia in (("roll", b1["izz"]), ("pitch", b1["ixx"])):
        me = 1 / (1 / b1["m"] + h * h / inertia)
        root = math.sqrt(k * me)
        side = [2 * k * m_socket / (k * L + p) / root for p in (250, 100)]
        print("  over the feet in %s: m_eff %.3f kg, w %.0f rad/s; the sockets reached at %.2f m/s by the load across alone, %.2f-%.2f m/s"
              " with 250-100 N along the leg; at 0.3 m/s %.2f N m" % (axis, me, math.sqrt(4 * k / me), 2 * f / root, side[0], side[1],
                                                                     0.3 * root / (2 * k) * (k * L + 250)))
    rise = math.hypot(h, X_TIP) - h
    ip = b1["izz"] + b1["m"] * (h * h + X_TIP * X_TIP)
    print("  a rigid drone over held tips: its centre of mass rises %.1f mm; it goes over past %.2f m/s" % (
        rise * 1e3, math.sqrt(2 * b1["m"] * G * rise * ip) / (b1["m"] * h)))


if __name__ == "__main__":
    table()
    probe()
    sockets()
    liftoff()
    bounce()
    slope()
    wind()
    drift()
