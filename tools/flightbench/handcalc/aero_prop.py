"""Hand numbers for w26-aero-validation: the prop (A1) and the motor and prop as a system (A2).

It reads the digitised rows under tools/flightbench/data/aero-validation/ and assets-src/drone/drone.json and prints what
docs/reviews/aero-validation/prop.md and motor-prop.md quote as "hand": the flown tables against the measured rows, the
computed files against the tunnel, model 112's blade sheet against its own table (the uniform-inflow blade elements of
RotorFlappingSpec.CombinedFlow, written out again here), the corrected static line, and the hover and the punch at each cargo.
It flies nothing and is no part of the sim: the bench case (flightbench --aero-validation) replaces every number here with
the core's own. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/aero_prop.py
"""
import csv
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
DATA = ROOT / "tools/flightbench/data/aero-validation"
DRONE = ROOT / "assets-src/drone/drone.json"

G, RHO = 9.80665, 1.225          # P: standard gravity; ISA sea-level air, the tables' reference
DIAMETER = 0.254                 # M, m (10-inch)
RADIUS = DIAMETER / 2
PI = math.pi
CT_PER_KT = 4 * PI * PI / (RHO * DIAMETER ** 4)   # C_T per unit k_T, N/(rad/s)^2, at the reference density
RPM = 30 / PI                    # rpm per rad/s


def rows(name):
    with open(DATA / name, newline="", encoding="utf-8") as f:
        return list(csv.DictReader(line for line in f if not line.startswith("#")))


def interp(xs, ys, x):
    """Linear between the points, held past the ends."""
    if x <= xs[0]:
        return ys[0]
    for a, b, ya, yb in zip(xs, xs[1:], ys, ys[1:]):
        if x <= b:
            return ya + (yb - ya) * (x - a) / (b - a)
    return ys[-1]


def ct_of(thrust_n, rpm, rho=RHO):
    return thrust_n / (rho * (rpm / 60) ** 2 * DIAMETER ** 4)


def cp_of_torque(torque_nm, rpm, rho=RHO):
    return 2 * PI * torque_nm / (rho * (rpm / 60) ** 2 * DIAMETER ** 5)


def kappa_of(ct, cp):
    return cp * DIAMETER / (2 * PI * ct)


def isa_density(height_m, kelvin):
    """The standard atmosphere's pressure at a height with a given air temperature there (P)."""
    return 101325 * (1 - 0.0065 * height_m / 288.15) ** 5.25588 / (287.053 * kelvin)


def crossing(js, cts):
    """The advance ratio where a run's thrust passes zero (linear between its two rows there), or None."""
    for (ja, ca), (jb, cb) in zip(zip(js, cts), zip(js[1:], cts[1:])):
        if ca > 0 >= cb:
            return ja + (jb - ja) * ca / (ca - cb)
    return None


# --- the data ------------------------------------------------------------------------------------------------------
APC_STATIC = rows("prop/apc-computed-static.csv")
APC_ADVANCE = rows("prop/apc-computed-advance.csv")


def apc_static(prop, column):
    r = [x for x in APC_STATIC if x["prop"] == prop]
    return [float(x["rpm"]) for x in r], [float(x[column]) for x in r]


def apc_block(prop, rpm):
    r = [x for x in APC_ADVANCE if x["prop"] == prop and int(x["rpm"]) == rpm and x["ct"]]   # a blank row: not given
    return [float(x["j"]) for x in r], [float(x["ct"]) for x in r], [float(x["cp"]) for x in r]


def uiuc_static(stem):
    r = rows(f"prop/uiuc-{stem}-static.csv")
    return [float(x["rpm"]) for x in r], [float(x["ct"]) for x in r], [float(x["cp"]) for x in r]


def uiuc_runs(stem, rpms):
    """The runs at the named nominal speeds, merged and sorted by advance ratio."""
    r = [x for x in rows(f"prop/uiuc-{stem}-advance.csv") if int(x["rpm"]) in rpms]
    r.sort(key=lambda x: float(x["j"]))
    return [float(x["j"]) for x in r], [float(x["ct"]) for x in r], [float(x["cp"]) for x in r]


# --- drone.json ----------------------------------------------------------------------------------------------------
SPEC = json.loads(DRONE.read_text(encoding="utf-8"))
# The flown plant here is model 116's (models 105-119 flew one: the APC 10x4.5MR's computed tables and 0.11 ohm), read from
# drone_skids.json (model 105's drone.json, a kept fixture), since w27-pilot-flight 1.3d (model 120) gave drone.json the
# three-blade tables and 0.096 ohm (prop_tables.py): the notes quote these numbers as model 116's.
PLANT_116 = json.loads((ROOT / "assets-src/drone/drone_skids.json").read_text(encoding="utf-8"))
PROPS = {k: v["value"] for k, v in PLANT_116["props"].items() if isinstance(v, dict) and "value" in v}
MOTOR = SPEC["motors"][0]
KV = MOTOR["kv_rpm_per_v"]["value"]
KT = 60 / (2 * PI * KV)                      # D, N m/A (= Ke, V s/rad)
R_MOTOR = PLANT_116["motors"][0]["resistance_ohm"]["value"]
I0 = MOTOR["no_load_current_a"]["value"]
PACKS = SPEC["packs"]
V_FULL = PACKS[0]["series"]["value"] * PACKS[0]["ocv_v"]["value"][-1]
R_BUS = 1 / sum(p["parallel"]["value"] / (p["series"]["value"] * p["r_cell_ohm"]["value"]) for p in PACKS)
IDLE = 0.055                                 # P: dshot_idle_value 5.5 % (FcSettings)
DRY = (sum(p["mass_kg"]["value"] for p in SPEC["parts"] if p["name"] not in ("payload", "coil"))
       + SPEC["coil"]["spool_mass_kg"]["value"] + SPEC["coil"]["fiber_mass_kg"]["value"])   # D, kg: no cargo, the coil full


def flown_kt(rpm):
    return PROPS["k_t_n_per_rad2_s2"] * interp(PROPS["static_rpm"], PROPS["static_thrust_ratio"], rpm)


def flown_kq(rpm):
    return (PROPS["kappa_m"] * PROPS["k_t_n_per_rad2_s2"]
            * interp(PROPS["static_rpm"], PROPS["static_torque_ratio"], rpm))


# --- the corrected static line (prop.md 7.5) ---------------------------------------------------------------------------
E_RPM, E_CT, E_CP = uiuc_static("apce-10x5")
SCORPION = [x for x in rows("prop/scorpion-apc-10x5e-static.csv") if x["prop"] == "apc-10x5e"]
SC = [(float(x["rpm"]), ct_of(float(x["thrust_g"]) * G / 1000, float(x["rpm"]))) for x in SCORPION]
REBASE = [interp(E_RPM, E_CT, n) / c for n, c in SC if n <= E_RPM[-1]]      # UIUC over Scorpion inside the tunnel's range
REBASE_MEAN = sum(REBASE) / len(REBASE)
HIGH = [(n, c * REBASE_MEAN) for n, c in SC if n > E_RPM[-1]]
PLATEAU = sum(c for _, c in HIGH) / len(HIGH)
PLATEAU_FROM, PLATEAU_TO = HIGH[0][0], HIGH[-1][0]
APC_E_RPM, APC_E_CT = apc_static("apc-10x5e", "ct")
KAPPA_E = [kappa_of(t, p) for t, p in zip(E_CT, E_CP)]


def corrected_ct(rpm):
    if rpm <= E_RPM[-1]:
        return interp(E_RPM, E_CT, rpm)                                     # M: the tunnel's static rows
    if rpm <= PLATEAU_FROM:
        return E_CT[-1] + (PLATEAU - E_CT[-1]) * (rpm - E_RPM[-1]) / (PLATEAU_FROM - E_RPM[-1])   # D: a straight line
    if rpm <= PLATEAU_TO:
        return PLATEAU                                                      # D: Scorpion's rows on the tunnel's level
    return PLATEAU * interp(APC_E_RPM, APC_E_CT, rpm) / interp(APC_E_RPM, APC_E_CT, PLATEAU_TO)   # A: the computed shape


def corrected_kt(rpm):
    return corrected_ct(rpm) / CT_PER_KT


def corrected_kq(rpm):
    return interp(E_RPM, KAPPA_E, rpm) * corrected_kt(rpm)                  # M to 6,708 rpm, held above (A)


# --- the motor, the pack and the hover ---------------------------------------------------------------------------------
def rotor_speed(thrust, kt):
    w = math.sqrt(thrust / kt(9000))
    for _ in range(50):
        w = math.sqrt(thrust / kt(w * RPM))
    return w


def hover(mass, kt, kq, r_motor=R_MOTOR):
    """A static hover on a full pack: rpm, duty, the four motors' supply current, bus volts, watts."""
    w = rotor_speed(mass * G / 4, kt)
    i_motor = kq(w * RPM) * w * w / KT + I0
    v_motor = KT * w + r_motor * i_motor
    a = 4 * R_BUS * i_motor                       # the bus: V = V_full - a d, d = v_motor / V
    duty = (V_FULL - math.sqrt(V_FULL * V_FULL - 4 * a * v_motor)) / (2 * a)
    volts = V_FULL - a * duty
    return w * RPM, duty, 4 * duty * i_motor, volts, 4 * duty * i_motor * volts


def full_throttle(kt, kq, r_motor=R_MOTOR):
    """Duty 1 on a full pack, static: rpm, motor amps, the four rotors' thrust, bus volts."""
    lo, hi = 100.0, 3000.0
    for _ in range(80):
        w = (lo + hi) / 2
        i_motor = kq(w * RPM) * w * w / KT + I0
        if V_FULL - 4 * R_BUS * i_motor - KT * w - r_motor * i_motor > 0:
            lo = w
        else:
            hi = w
    i_motor = kq(w * RPM) * w * w / KT + I0
    return w * RPM, i_motor, 4 * kt(w * RPM) * w * w, V_FULL - 4 * R_BUS * i_motor


# --- model 112's blade sheet, as RotorFlappingSpec flies it (uniform inflow) ----------------------------------------------
LIFT_SLOPE, ALPHA_L0, PROFILE_DRAG, BLADES = 5.7, -0.10995574287564276, 0.049, 2   # RotorFlappingSpec's (A, fitted, fitted, M)


def sheet_112():
    xs = [0.1 + 0.05 * k for k in range(19)]
    chords = [0.018 + (x - 0.1) / 0.2 * 0.008 if x < 0.3 else 0.026 - (x - 0.3) / 0.7 * 0.018 for x in xs]
    angles = [math.atan(PROPS["pitch_m"] / (2 * PI * RADIUS * x)) - ALPHA_L0 for x in xs]
    return xs, chords, angles


def moments(xs, chords, angles):
    """I1..I3 = integral of c x^n, J0..J2 = integral of c theta x^n (3-point Gauss on 16 cells a segment, as the core)."""
    g = math.sqrt(0.6) / 2
    i = [0.0] * 4
    j = [0.0] * 3
    for k in range(len(xs) - 1):
        dx = (xs[k + 1] - xs[k]) / 16
        for n in range(16):
            mid = xs[k] + (n + 0.5) * dx
            for x, w in ((mid - g * dx, 5 / 18 * dx), (mid, 8 / 18 * dx), (mid + g * dx, 5 / 18 * dx)):
                t = (x - xs[k]) / (xs[k + 1] - xs[k])
                c = chords[k] + (chords[k + 1] - chords[k]) * t
                th = angles[k] + (angles[k + 1] - angles[k]) * t
                for p in range(1, 4):
                    i[p] += c * x ** p * w
                for p in range(3):
                    j[p] += c * th * x ** p * w
    return i, j


def axial(i, j, lambda_c, blades=BLADES, slope=LIFT_SLOPE, drag=PROFILE_DRAG):
    """C_T and C_Q on rho A (Omega R)^2 (R) at a climb inflow, uniform induced inflow (CombinedFlow at mu 0)."""
    k = blades * slope / (2 * PI * RADIUS)
    lam = lambda_c + math.sqrt(max(k * j[2], 1e-9) / 2)
    for _ in range(40):
        c = k * (j[2] - lam * i[1])
        lam -= (lam - lambda_c - c / (2 * lam)) / (1 + k * i[1] / (2 * lam) + c / (2 * lam * lam))
    ct = k * (j[2] - lam * i[1])
    cq = blades / (2 * PI * RADIUS) * (slope * (lam * j[2] - lam * lam * i[1]) + drag * i[3])
    return ct, cq


CT_PROP, CQ_PROP = PI ** 3 / 4, PI ** 3 / 8          # the propeller's coefficients per unit of the rotor's


def main():
    p = print
    kt0, kappa0 = PROPS["k_t_n_per_rad2_s2"], PROPS["kappa_m"]
    p(f"drone.json: k_T {kt0:.3e} (C_T {kt0 * CT_PER_KT:.4f}), kappa {kappa0} m, Kv {KV}, R {R_MOTOR} ohm, I0 {I0} A, "
      f"full pack {V_FULL:.1f} V, bus {R_BUS * 1e3:.1f} mohm, dry with a full coil {DRY:.4f} kg")

    # 1. The flown table against the maxon bench of the same prop.
    rho_m = isa_density(475, 293.15)
    mr_rpm, mr_ct = apc_static("apc-10x4.5mr", "ct")
    _, mr_cp = apc_static("apc-10x4.5mr", "cp")
    p(f"\n1. maxon's APC 10x4.5MR rows at {rho_m:.4f} kg/m3 against APC's computed table (the flown one)")
    p("   rpm  thrust_g   C_T    table  table reads   kappa_m   C_P    table")
    for x in rows("prop/maxon-apc-10x4.5mr-static.csv"):
        n, thrust, torque = float(x["rpm"]), float(x["thrust_g"]) * G / 1000, float(x["torque_mnm"]) / 1000
        ct, cp, tab = ct_of(thrust, n, rho_m), cp_of_torque(torque, n, rho_m), interp(mr_rpm, mr_ct, n)
        p(f"  {n:5.0f}  {float(x['thrust_g']):6.0f}  {ct:.4f}  {tab:.4f}  {100 * (tab / ct - 1):+6.1f} %    "
          f"{torque / thrust:.5f}  {cp:.4f}  {interp(mr_rpm, mr_cp, n):.4f}")

    # 2. The computed files against the tunnel.
    p("\n2. UIUC's measured static rows against APC's computed file of the same prop")
    for stem, prop in (("apce-10x5", "apc-10x5e"), ("apcsf-10x4.7", "apc-10x4.7sf")):
        a_rpm, a_ct = apc_static(prop, "ct")
        _, a_cp = apc_static(prop, "cp")
        u_rpm, u_ct, u_cp = uiuc_static(stem)
        for n, t, c in zip(u_rpm, u_ct, u_cp):
            if n in (u_rpm[0], u_rpm[2], u_rpm[9], u_rpm[10], u_rpm[-1]):
                ft, fc = interp(a_rpm, a_ct, n), interp(a_rpm, a_cp, n)
                p(f"   {prop:13s} {n:5.0f} rpm  C_T {t:.4f} / {ft:.4f} ({100 * (ft / t - 1):+5.1f} %)  "
                  f"C_P {c:.4f} / {fc:.4f} ({100 * (fc / c - 1):+5.1f} %)  kappa {kappa_of(t, c):.5f} / {kappa_of(ft, fc):.5f}  "
                  f"FM {0.7979 * t ** 1.5 / c:.3f}")

    # 3. Thrust in axial flow.
    p("\n3. C_T at an advance ratio: measured near the tunnel's top speed, the computed file, and each over its own static")
    flown_j, flown_ratio = PROPS["inflow_advance_ratio"], PROPS["inflow_thrust_ratio"]
    for stem, prop, runs, rpm in (("apce-10x5", "apc-10x5e", (6707, 6710), 6708), ("apcsf-10x4.7", "apc-10x4.7sf", (6512, 6513), 6512)):
        js, cts, _ = uiuc_runs(stem, runs)
        u_rpm, u_ct, _ = uiuc_static(stem)
        static = interp(u_rpm, u_ct, rpm)
        j6, c6, _ = apc_block(prop, 6000)
        j7, c7, _ = apc_block(prop, 7000)
        share = (rpm - 6000) / 1000
        for j in (0.17, 0.2, 0.3, 0.4, 0.5):
            m = interp(js, cts, j)
            f = interp(j6, c6, j) * (1 - share) + interp(j7, c7, j) * share
            fs = c6[0] * (1 - share) + c7[0] * share
            p(f"   {prop:13s} J {j:.2f}  measured {m:.4f} ({m / static:.3f})  computed {f:.4f} ({f / fs:.3f}, reads {100 * (f / m - 1):+5.1f} %)  "
              f"flown table {interp(flown_j, flown_ratio, j):.3f}")
        p(f"   {prop:13s} zero thrust at J {crossing(js, cts):.3f} measured, "
          f"{crossing(j6, c6) * (1 - share) + crossing(j7, c7) * share:.3f} computed; the flown table {flown_j[-1]}")
    for rpm in (4005, 4993, 6018, 6710):
        js, cts, _ = uiuc_runs("apce-10x5", (rpm,))
        p(f"   10x5E zero thrust at {rpm} rpm: J {crossing(js, cts):.3f}")
    for rpm in (4005, 5000, 6005, 6707):
        js, cts, _ = uiuc_runs("apce-10x5", (rpm,))
        p(f"   10x5E C_T at J 0.26, {rpm} rpm: {interp(js, cts, 0.26):.4f}")
    js, cts, _ = uiuc_runs("apce-10x5", (6707,))
    j7, c7, _ = apc_block("apc-10x5e", 7000)
    p(f"   10x5E slope of C_T / static from J 0.09 to 0.2: measured {(interp(js, cts, 0.2) - interp(js, cts, 0.09)) / 0.11 / E_CT[-1]:+.2f}, "
      f"computed {(interp(j7, c7, 0.2) - interp(j7, c7, 0.09)) / 0.11 / c7[0]:+.2f} per unit J; "
      f"the flown table {(interp(flown_j, flown_ratio, 0.2) - interp(flown_j, flown_ratio, 0.09)) / 0.11:+.2f}")

    # 4. The 10x5E's static rows above the tunnel's range.
    p("\n4. Scorpion's APC 10x5-E rows at 1.225 kg/m3, and on UIUC's level")
    for n, c in SC:
        p(f"   {n:6.0f} rpm  C_T {c:.4f}" + (f"  UIUC there {interp(E_RPM, E_CT, n):.4f}, {interp(E_RPM, E_CT, n) / c:.3f} times it" if n <= E_RPM[-1] else f"  rebased {c * REBASE_MEAN:.4f}"))
    p(f"   rebase {REBASE_MEAN:.3f}; plateau {PLATEAU:.4f} from {PLATEAU_FROM:.0f} to {PLATEAU_TO:.0f} rpm "
      f"(its rows within {100 * max(abs(c / PLATEAU - 1) for _, c in HIGH):.1f} %)")
    p("   the corrected line against maxon's 10x4.5MR rows: " + ", ".join(
        f"{n} rpm {corrected_ct(n):.4f} / {ct_of(float(x['thrust_g']) * G / 1000, n, rho_m):.4f}"
        for x in rows("prop/maxon-apc-10x4.5mr-static.csv") for n in [int(x["rpm"])] if n >= 8500))
    p("   corrected C_T and k_T: " + ", ".join(f"{n} rpm {corrected_ct(n):.4f} ({corrected_kt(n):.3e}, {100 * (corrected_kt(n) / flown_kt(n) - 1):+.1f} %)"
                                                for n in (5000, 9000, 10000, 12000, 14500)))
    p(f"   kappa, UIUC 10x5E: " + ", ".join(f"{n:.0f} rpm {k:.5f}" for n, k in zip(E_RPM, KAPPA_E) if n in (4743, 5596, 6708))
      + f"; held above at {KAPPA_E[-1]:.5f} ({100 * (KAPPA_E[-1] / kappa0 - 1):+.1f} % on the flown)")

    # 5. The class's three 10 x 5 props on the motor maker's bench.
    p("\n5. Flash Hobby's rows: k_T and C_T at 1.225 kg/m3, the resistance and the torque per thrust the DC motor implies (throttle taken as duty)")
    for x in rows("motor-prop/flash-hobby-a3115-900kv.csv"):
        if x["throttle_pct"] in ("50", "100"):
            d, w = float(x["throttle_pct"]) / 100, float(x["rpm"]) / RPM
            thrust, amps = float(x["thrust_g"]) * G / 1000, float(x["supply_current_a"]) / d
            p(f"   {x['prop']} {x['throttle_pct']:>3s} %  k_T {thrust / w / w:.3e} ({100 * (thrust / w / w / flown_kt(w * RPM) - 1):+.0f} % on the flown)  "
              f"C_T {ct_of(thrust, w * RPM):.4f}  R {(d * float(x['supply_v']) - KT * w) / amps:.4f} ohm  kappa {KT * (amps - I0) / thrust:.4f} m")

    # 6. Model 112's sheet against its own table.
    i, j = moments(*sheet_112())
    ct0, cq0 = axial(i, j, 0)
    p(f"\n6. Model 112's sheet, uniform inflow: static C_T {ct0 * CT_PROP:.4f} (table {kt0 * CT_PER_KT:.4f}, {100 * (ct0 * CT_PROP / (kt0 * CT_PER_KT) - 1):+.1f} %), "
      f"kappa {cq0 * RADIUS / ct0:.5f} m (table {kappa0}), FM {ct0 ** 1.5 / math.sqrt(2) / cq0:.3f}")
    for jj, ft, fq in zip(flown_j, flown_ratio, PROPS["inflow_torque_ratio"]):
        ct, cq = axial(i, j, jj / PI)
        p(f"   J {jj:.4f}  C_T/static {ct / ct0:.3f} (table {ft:.3f}, {100 * (ct / ct0 - ft):+5.1f} points)  C_Q/static {cq / cq0:.3f} (table {fq:.3f}, {100 * (cq / cq0 / fq - 1):+5.1f} %)")
    p(f"   zero thrust at J {PI * j[2] / i[1]:.3f} (table {flown_j[-1]})")
    ct3, _ = axial(i, j, 0, blades=3)
    p(f"   three of the sheet's blades make {ct3 / ct0:.3f} times two blades' static thrust at one rpm")

    # 7. The measured geometry against the sheet.
    geo = rows("prop/uiuc-apce-10x5-geometry.csv")
    gx = [float(x["r_over_r"]) for x in geo]
    gc = [float(x["c_over_r"]) * RADIUS for x in geo]
    gb = [math.radians(float(x["beta_deg"])) for x in geo]
    gi, gj = moments(gx, gc, gb)
    sx, sc, sa = sheet_112()
    cut = [k for k, x in enumerate(sx) if x >= 0.15 - 1e-9]
    si, _ = moments([sx[k] for k in cut], [sc[k] for k in cut], [sa[k] for k in cut])
    p("\n7. The 10x5E's measured blade (UIUC) against model 112's sheet, both from 0.15 R to the tip")
    p("   chord, mm, at r/R " + ", ".join(f"{x:.2f}: {1e3 * interp(gx, gc, x):.1f} / {1e3 * interp(sx, sc, x):.1f}" for x in (0.15, 0.3, 0.4, 0.5, 0.75, 0.9, 1.0)))
    p("   pitch angle, deg, at r/R " + ", ".join(
        f"{x:.2f}: {math.degrees(interp(gx, gb, x)):.1f} (5-inch helix {math.degrees(math.atan(0.127 / (2 * PI * RADIUS * x))):.1f}, the sheet {math.degrees(math.atan(PROPS['pitch_m'] / (2 * PI * RADIUS * x))):.1f})"
        for x in (0.3, 0.5, 0.75, 0.9, 1.0)))
    p(f"   integral of c x: sheet {100 * (si[1] / gi[1] - 1):+.1f} %; of c x^3: {100 * (si[3] / gi[3] - 1):+.1f} %")
    # The profile drag that, with the ideal induced power of uniform inflow, makes a measured C_P on a chord's integral.
    lumped = lambda ct, cp, i3: (cp * 4 / PI ** 4 - (ct / CT_PROP) ** 1.5 / math.sqrt(2)) * 2 * PI * RADIUS / (BLADES * i3)
    p(f"   c_d0 lumped under uniform inflow: the 10x5E at 6,708 rpm {lumped(E_CT[-1], E_CP[-1], gi[3]):.3f} on its measured chord "
      f"({lumped(E_CT[-1], E_CP[-1], i[3]):.3f} on the sheet's); the 10x4.5MR at 9,000 rpm (maxon) "
      f"{lumped(ct_of(1.129 * G, 9000, rho_m), cp_of_torque(0.171, 9000, rho_m), i[3]):.3f} on the sheet's; the sheet flies {PROFILE_DRAG}")
    offsets = {}
    for rpm in (4005, 6710):
        js, cts, _ = uiuc_runs("apce-10x5", (rpm,))
        offsets[rpm] = (crossing(js, cts) / PI * gi[1] - gj[2]) / gi[2]
        p(f"   zero-lift line over the measured pitch angle, from the zero-thrust J at {rpm} rpm: {math.degrees(offsets[rpm]):.2f} deg")
    k = BLADES * LIFT_SLOPE / (2 * PI * RADIUS)
    target = E_CT[-1] / CT_PROP
    lam = math.sqrt(target / 2)
    p(f"   and from the static thrust at 6,708 rpm with slope {LIFT_SLOPE}, uniform inflow, no tip loss: "
      f"{math.degrees((target / k + lam * gi[1] - gj[2]) / gi[2]):.2f} deg")
    tip = 1 - math.sqrt(2 * target) / BLADES                       # Sissingh's B, as DamagedRotor's
    tx = [x for x in gx if x < tip] + [tip]
    ti, tj = moments(tx, [interp(gx, gc, x) for x in tx], [interp(gx, gb, x) for x in tx])
    offset = offsets[6710]
    lam = math.sqrt(target / 2) / tip
    over = k * (tj[2] + offset * ti[2] - lam * ti[1])
    for _ in range(40):                                            # the thrust with that offset, lifting to B only
        lam = math.sqrt(over / 2) / tip
        over = k * (tj[2] + offset * ti[2] - lam * ti[1])
    p(f"   with the zero-thrust offset, slope {LIFT_SLOPE} and a tip loss of {tip:.3f}: static C_T {over * CT_PROP:.4f}, {100 * (over / target - 1):+.1f} % on the measured")

    # 8. The hover and the punch.
    p(f"\n8. Hover and full throttle, static, full pack, {RHO} kg/m3 (take-off masses: {DRY:.3f} kg and the cargo)")
    p("   cargo  all-up   today: rpm  duty  mixer  amps  watts    corrected: rpm  duty  mixer  amps  watts")
    for cargo in (0.8, 1.0, 2.0, 3.0):
        a, b = hover(DRY + cargo, flown_kt, flown_kq), hover(DRY + cargo, corrected_kt, corrected_kq)
        p(f"   {cargo:.1f} kg  {DRY + cargo:.3f}   " + "    ".join(
            f"{x[0]:6.0f}  {100 * x[1]:4.1f}  {100 * (x[1] - IDLE) / (1 - IDLE):4.1f}  {x[2]:5.1f}  {x[4]:5.0f}" for x in (a, b)))
    top = {"today": full_throttle(flown_kt, flown_kq),
           "corrected prop": full_throttle(corrected_kt, corrected_kq),
           "corrected prop, R 0.125 ohm at full throttle": full_throttle(corrected_kt, corrected_kq, 0.125)}
    for name, (n, amps, thrust, volts) in top.items():
        p(f"   full throttle, {name}: {n:.0f} rpm, {amps:.1f} A a motor, bus {volts:.2f} V, {thrust:.1f} N ({thrust / G:.2f} kgf); thrust to weight "
          + ", ".join(f"{c} kg {thrust / ((DRY + c) * G):.2f}" for c in (0.8, 1.0, 2.0, 3.0))
          + f"; punch margin at 3 kg {thrust / ((DRY + 3) * G) - 1:.2f} g")
    half = DRY - SPEC["coil"]["fiber_mass_kg"]["value"] / 2 + 3
    b = hover(half, corrected_kt, corrected_kq)
    p(f"   3 kg with the coil half paid out, {half:.3f} kg, corrected: {b[0]:.0f} rpm, duty {100 * b[1]:.1f} %, {b[2]:.1f} A; "
      f"thrust to weight {top['today'][2] / (half * G):.2f} today, {top['corrected prop'][2] / (half * G):.2f} corrected")
    w = rotor_speed((DRY + 1) * G / 4, corrected_kt)
    for name, kt, kq in (("today", flown_kt, flown_kq), ("corrected", corrected_kt, corrected_kq)):
        w = rotor_speed((DRY + 1) * G / 4, kt)
        dq = (kq((w + 1) * RPM) * (w + 1) ** 2 - kq((w - 1) * RPM) * (w - 1) ** 2) / 2
        dt = (kt((w + 1) * RPM) * (w + 1) ** 2 - kt((w - 1) * RPM) * (w - 1) ** 2) / 2
        volts = hover(DRY + 1, kt, kq)[3]
        p(f"   at the 1 kg hover, {name}: thrust per unit duty {dt * volts / (KT + R_MOTOR * dq / KT):.1f} N a motor; "
          f"motor time constant {1e3 * MOTOR['rotor_inertia_kg_m2']['value'] / (dq + KT * KT / R_MOTOR):.1f} ms")

    def curve(stick, mid=100, expo=48):
        """Betaflight's throttle curve (rc.c: its lookup at every 10 % of the stick, linear between), 0 to 1."""
        def point(i):
            tmp = 10 * i - mid
            y = mid if tmp < 0 else 100 - mid if tmp > 0 else 1
            return (10 * mid + tmp * (100 - expo + expo * tmp * tmp / (y * y)) / 10) / 1000
        i = min(int(stick // 10), 9)
        return point(i) + (point(i + 1) - point(i)) * (stick - 10 * i) / 10

    p("   the pilot's 30-45 % stick on the saved curve (thr_mid 100, thr_expo 48): command "
      + " to ".join(f"{100 * curve(s):.1f} %" for s in (30, 45)) + ", duty "
      + " to ".join(f"{100 * (IDLE + (1 - IDLE) * curve(s)):.1f} %" for s in (30, 45)))

    # 9. The motor against T-Motor's bench: the row's speed and shaft power as the load.
    p("\n9. T-Motor's 3115 KV900 rows: the flown DC motor at the row's speed and shaft power")
    p("   throttle  volts    rpm  shaft_w  bench_a  model_a   reads   model duty")
    for x in rows("motor-prop/t-motor-3115-900kv.csv"):
        w, volts = float(x["rpm"]) / RPM, float(x["supply_v"])
        i_motor = float(x["power_shaft_w"]) / w / KT + I0
        duty = (KT * w + R_MOTOR * i_motor) / volts
        bench = float(x["supply_current_a"])
        p(f"   {x['throttle_pct']:>5s} %  {volts:5.2f}  {float(x['rpm']):5.0f}   {float(x['power_shaft_w']):5.0f}   {bench:6.2f}   {duty * i_motor:6.2f}  {100 * (duty * i_motor / bench - 1):+5.1f} %   {100 * duty:5.1f} %")

    # 10. The whole model at a bench's throttle and volts (the throttle taken as the duty).
    p()
    p("10. Flash Hobby's FH1050 rows: the model at the row's throttle and volts, with the flown and with the corrected prop")
    p("   throttle  volts   bench: rpm  thrust_g  amps    today: rpm  thrust_g  amps    corrected: rpm  thrust_g  amps")
    for x in rows("motor-prop/flash-hobby-a3115-900kv.csv"):
        if x["prop"] != "FH1050":
            continue
        d, volts = float(x["throttle_pct"]) / 100, float(x["supply_v"])
        out = []
        for kt, kq in ((flown_kt, flown_kq), (corrected_kt, corrected_kq)):
            lo, hi = 10.0, 3000.0
            for _ in range(80):
                w = (lo + hi) / 2
                if d * volts - KT * w - R_MOTOR * (kq(w * RPM) * w * w / KT + I0) > 0:
                    lo = w
                else:
                    hi = w
            out.append(f"{w * RPM:6.0f}   {kt(w * RPM) * w * w / G * 1000:6.0f}  {d * (kq(w * RPM) * w * w / KT + I0):5.1f}")
        p(f"   {x['throttle_pct']:>5s} %  {volts:5.2f}      {float(x['rpm']):6.0f}   {float(x['thrust_g']):6.0f}  {float(x['supply_current_a']):5.1f}        " + "        ".join(out))


if __name__ == "__main__":
    main()
