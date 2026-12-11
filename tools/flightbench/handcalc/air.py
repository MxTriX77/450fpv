"""Hand numbers for w26-air-and-battery 1.1: the air's state (design 1.2) and the moves it makes (design 1.7).

It reads assets-src/drone/drone.json as it is and prints the air's ratios for the setup's presets, the hover's rotor speed,
motor current and mixer throttle with 1 kg and 3 kg of cargo in each air (on the pack as it is, full), the full command's
thrust (on the pack as it is and on a stiff bench supply), the ring's v_h and a cold motor's start. AirTests asserts its
printed literals: the hover's moves on the pack as it is, full command on the stiff supply, so the pack's own change
(task 1.2) moves neither test's meaning. It flies nothing. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/air.py
"""
import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SPEC = json.loads((ROOT / "assets-src/drone/drone.json").read_text(encoding="utf-8"))

# --- the air (design 1.2; Fpv450.Sim.Flight.Air) ---------------------------------------------------------------------
KELVIN = 273.15                           # P
T0, P0, RHO0 = 15.0, 101325.0, 1.225      # P: ISO 2533 sea level, dry
LAPSE, EXPONENT = 0.0065, 5.25588         # P: the troposphere's Γ and g0·M/(R*·Γ)
BOLTON = (611.2, 17.67, 243.5)            # P: Bolton 1980
EPSILON = 0.62198                         # P: 18.01528 / 28.9644
SUTHERLAND = 110.4                        # P: U.S. Standard Atmosphere 1976


def air(t, h=0.0, phi=0.0):
    """The air's state as Air computes it: pressure (Pa), σ, the viscosity's ratio m, n_ν = m/σ."""
    t0, tk = T0 + KELVIN, t + KELVIN
    pi = (1 - LAPSE * h / t0) ** EXPONENT
    p = P0 * pi
    e = phi * BOLTON[0] * math.exp(BOLTON[1] * t / (t + BOLTON[2]))
    sigma = pi * (t0 / tk) * (1 - (1 - EPSILON) * e / p)
    r = tk / t0
    m = r * math.sqrt(r) * (t0 + SUTHERLAND) / (tk + SUTHERLAND)
    return p, sigma, m, m / sigma


# The setup's presets (design 1.6: φ 0.8, 0.8, 0 and 0.5, A) and the elevations of design 1.7's table.
AIRS = [
    ("Frost", -15, 0, 0.8),
    ("Cold", 0, 0, 0.8),
    ("Mild (reference)", 15, 0, 0.0),
    ("Hot", 30, 0, 0.5),
    ("Mild at 500 m", 15, 500, 0.0),
    ("Mild at 1000 m", 15, 1000, 0.0),
    ("Mild at 1500 m", 15, 1500, 0.0),
    ("Mild at 2000 m", 15, 2000, 0.0),
    ("Hot at 1500 m", 30, 1500, 0.5),
]

# --- the drone (drone.json) -------------------------------------------------------------------------------------------
G = 9.80665                                                                     # P
PROPS = {k: v["value"] for k, v in SPEC["props"].items() if isinstance(v, dict) and "value" in v}
MOTOR = SPEC["motors"][0]
KV = MOTOR["kv_rpm_per_v"]["value"]
KT = 60 / (2 * math.pi * KV)                                                    # D: N·m/A = V·s/rad
R_MOTOR = MOTOR["resistance_ohm"]["value"]                                      # M: the chain (winding, ESC, leads)
I0 = MOTOR["no_load_current_a"]["value"]
INSIDE = MOTOR["internals"]
R_WINDING = INSIDE["winding_resistance_ohm"]["value"]                           # M, at 20 °C
REMANENCE = INSIDE["magnet_remanence_coefficient_per_k"]["value"]               # P
COPPER = 0.00393                                                                # P: ContactSpec.CopperTemperatureCoefficient
PACKS = SPEC["packs"]
V_FULL = PACKS[0]["series"]["value"] * PACKS[0]["ocv_v"]["value"][-1]           # D: a full pack's open circuit
R_BUS = 1 / sum(p["parallel"]["value"] / (p["series"]["value"] * p["r_cell_ohm"]["value"]) for p in PACKS)   # D: both packs
IDLE = 0.055                                                                    # P: dshot_idle_value 550 (FcSettings)
DRY = (sum(p["mass_kg"]["value"] for p in SPEC["parts"] if p["name"] not in ("payload", "coil"))
       + SPEC["coil"]["spool_mass_kg"]["value"] + SPEC["coil"]["fiber_mass_kg"]["value"])   # D: no cargo, the coil full
RPM = 30 / math.pi
AREA = math.pi * (PROPS["diameter_m"] / 2) ** 2


def interp(xs, ys, x):
    """Linear between the points, held past the ends (Propulsion.Table)."""
    if x <= xs[0]:
        return ys[0]
    for a, b, ya, yb in zip(xs, xs[1:], ys, ys[1:]):
        if x <= b:
            return ya + (yb - ya) * (x - a) / (b - a)
    return ys[-1]


def k_t(w, sigma):
    return PROPS["k_t_n_per_rad2_s2"] * sigma * interp(PROPS["static_rpm"], PROPS["static_thrust_ratio"], w * RPM)


def k_q(w, sigma):
    return PROPS["kappa_m"] * PROPS["k_t_n_per_rad2_s2"] * sigma * interp(PROPS["static_rpm"], PROPS["static_torque_ratio"], w * RPM)


def hover(mass, sigma, r_bus=R_BUS):
    """A static hover on a full pack: rad/s, the motor's current (A), the ESC's duty and the mixer throttle."""
    thrust = mass * G / 4
    w = math.sqrt(thrust / k_t(1000, sigma))
    for _ in range(60):
        w = math.sqrt(thrust / k_t(w, sigma))
    i = k_q(w, sigma) * w * w / KT + I0
    v_motor = KT * w + R_MOTOR * i
    a = 4 * r_bus * i                     # the bus: V = V_full − a·d, and d·V = V_motor
    duty = v_motor / V_FULL if a == 0 else (V_FULL - math.sqrt(V_FULL * V_FULL - 4 * a * v_motor)) / (2 * a)
    return w, i, duty, (duty - IDLE) / (1 - IDLE)


def full_command(sigma, r_bus=R_BUS):
    """Duty 1 on a full pack: the root of c·ω² + (Kt·Ke/R_eff)·ω − (Kt·U/R_eff − Kt·I0) = 0 with the tables' trend, by
    bisection: rad/s, a rotor's thrust (N), the motor's current (A)."""
    lo, hi = 100.0, 3000.0
    for _ in range(100):
        w = (lo + hi) / 2
        i = k_q(w, sigma) * w * w / KT + I0
        if V_FULL - 4 * r_bus * i - KT * w - R_MOTOR * i > 0:
            lo = w
        else:
            hi = w
    i = k_q(w, sigma) * w * w / KT + I0
    return w, k_t(w, sigma) * w * w, i


def main():
    sys.stdout.reconfigure(encoding="utf-8")   # σ, φ and ν on a Windows console's code page
    print("The air (design 1.2): Air's law, ratios to 15 °C, 101 325 Pa, dry (D)")
    print(f"  {'air':<18} {'t °C':>5} {'h m':>5} {'φ':>4} {'p Pa':>8} {'ρ kg/m³':>8} {'σ':>7} {'m':>7} {'n_ν':>7} {'v_h ×':>7}")
    for name, t, h, phi in AIRS:
        p, s, m, n = air(t, h, phi)
        print(f"  {name:<18} {t:>5} {h:>5} {phi:>4.1f} {p:>8.0f} {RHO0 * s:>8.4f} {s:>7.4f} {m:>7.4f} {n:>7.4f} {s ** -0.5:>7.4f}")
    print(f"  the drops' fall speed × σ^-0.4 (P, Foote and du Toit's power): 1500 m {air(15, 1500)[1] ** -0.4:.4f}, Frost {air(-15, 0, 0.8)[1] ** -0.4:.4f}")
    print()

    print(f"The drone (drone.json, D): {DRY:.4f} kg without cargo, the coil full; Kt {KT:.6f}, R {R_MOTOR} Ω, I0 {I0} A; "
          f"full pack {V_FULL:.2f} V on {R_BUS * 1000:.1f} mΩ")
    for cargo in (1.0, 3.0):
        mass = DRY + cargo
        w0, i0, d0, x0 = hover(mass, 1.0)
        print(f"  hover with {cargo:.0f} kg ({mass:.3f} kg): reference {w0 * RPM:.0f} rpm, {i0:.2f} A a motor, duty {100 * d0:.1f} %, "
              f"mixer {100 * x0:.2f} %")
        print(f"    {'air':<18} {'rpm ×':>7} {'amps ×':>7} {'mixer':>7} {'points':>7}")
        for name, t, h, phi in AIRS:
            s = air(t, h, phi)[1]
            w, i, d, x = hover(mass, s)
            print(f"    {name:<18} {w / w0:>7.4f} {i / i0:>7.4f} {100 * x:>7.2f} {100 * (x - x0):>+7.2f}")
    print()

    print("Full command on a full pack (D): a rotor's thrust; the pack as it is, and a stiff bench supply (no pack resistance)")
    for label, r in (("the pack as it is", R_BUS), ("a stiff supply", 0.0)):
        w0, f0, i0 = full_command(1.0, r)
        print(f"  {label}: reference {w0 * RPM:.0f} rpm, {f0:.3f} N a rotor, {i0:.1f} A a motor")
        for name, t, h, phi in AIRS:
            s = air(t, h, phi)[1]
            w, f, i = full_command(s, r)
            print(f"    {name:<18} {f:>8.3f} N  × {f / f0:.4f}  (density × {s:.4f}), rpm × {w / w0:.4f}, thrust-to-weight at 3 kg "
                  f"{4 * f / ((DRY + 3) * G):.2f}")
    print()

    print("A cold motor at its start (design 1.4, D): the winding against 15 °C and Kt against the file's")
    for name, t, h, phi in AIRS:
        dr = R_WINDING * COPPER * (t - T0)
        print(f"  {name:<18} winding {1000 * dr:+.2f} mΩ, Kt {100 * REMANENCE * (t - T0) + 0.0:+.2f} %")


if __name__ == "__main__":
    main()
