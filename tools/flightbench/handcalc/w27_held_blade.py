"""Hand numbers for w27-pilot-flight 1.9i: what a blade held in wood or soil can push the drone with (docs/reviews/w27-held-blade.md).

A stopped rotor's blade stands in what it was carving. The drone moves on, and the wood holds the blade back. Three ways to push:

  1. along the blade's own motion: the shaft is free, so the wood turns the rotor instead of stopping the drone. What is left is the motor's
     torque over the blade's radius, and once, what sets the rotor turning;
  2. along the shaft: nothing relieves it. The blade is a spring there, up to its flatwise strength or the face it bears on;
  3. along the span: it slides, against the friction of the other two. Pressed end-on it is a column (w27-strikes.md section 8, unit 1.9f).

Model 139 took all of (1) and (2) as a rigid stop of the drone's own mass, held only to the crush of the face. Its numbers stand beside.

It flies nothing and is no part of the sim. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_held_blade.py
"""
import math

import w27_strikes as W        # the blade's sections, from drone.json

N_C = 2 + math.pi              # P: Prandtl's bearing factor
J = W.J_ROTOR                  # drone.json's: the bell, the shaft and the prop
I_B = sum(W.MASS[k] * (W.XS[k] * W.RADIUS) ** 2 for k in range(W.N))                               # D: one blade
ROOT = (W.XS[0] - W.SPAN / 2) * W.RADIUS
BUS = 23.0                     # M: the flown pack, loaded (w27-strikes.md 5.3)
CORNER = 1.2                   # D: the drone's mass at a prop's rim, kg: 1/(1/M + lever^2/I), M 5.2 kg, 0.25 m and 0.09 kg m2 (0.9 to 2 by direction)
FACES = [("timber", W.MATS["materials"]["timber"] if "materials" in W.MATS else W.MATS["timber"])]
SOILS = ["dry_crust", "dirt_track", "meadow_sod", "tilled", "crater_spoil"]


def value(x):
    return x["value"] if isinstance(x, dict) else x


def stall(duty):
    """The stalled motor's torque at a duty, N·m: Kt·(d·V/R − I0)."""
    return W.KT * (duty * BUS / W.R_MOTOR - W.I0)


def spring(r):
    """The blade's flatwise stiffness at r with its rotor still, N/m: I_b·ω0²/r² (150 Hz, A)."""
    return I_B * (2 * math.pi * W.FLAP_HZ) ** 2 / r ** 2


def strength(moments, r):
    """The steady force at r that breaks a station, N."""
    return min(moments[k] / (r - W.XS[k] * W.RADIUS) for k in range(W.N) if W.XS[k] * W.RADIUS < r - 1e-4)


def section(r):
    """The blade across its motion (the frontal height) and along it (the plan width) at r, m."""
    k = W.station(r)
    a = W.BL["section_angle_rad"][k]
    return W.CHORD[k] * math.sin(a) + W.THICK[k] * math.cos(a), W.CHORD[k] * math.cos(a) + W.THICK[k] * math.sin(a)


def shaft():
    print(f"1. Along the blade's motion: J {J:.2e} kg·m²")
    for duty in (0.3, 0.6, 1.0):
        print(f"   duty {duty:.1f}: the stalled motor {stall(duty):.2f} N·m: "
              + ", ".join(f"{stall(duty) / r:.0f} N at {r * 1e3:.0f} mm" for r in (0.115, 0.09, 0.06)))
    for u in (3, 6, 10):
        print(f"   {u} m/s: the rotor turned to it once: " + ", ".join(
            f"{J * u / r ** 2:.3f} N·s ({u / r:.0f} rad/s, {0.5 * J * (u / r) ** 2:.2f} J) at {r * 1e3:.0f} mm" for r in (0.115, 0.09, 0.06))
            + f"; a rigid stop of the corner {CORNER * u:.1f} N·s")


def faces():
    print("2. What the face itself could hold, along the motion p·h·L (the front) and along the shaft p·b·L (its plan):")
    rows = [(n, value(m["crush_strength_pa"]), value(m["friction_kinetic"])) for n, m in FACES]
    for n in SOILS:
        s = W.SURF["surfaces"][n]["dry"]
        rows.append((n, value(s["cohesion_pa"]) * N_C, value(s["friction_kinetic"])))
    for name, p, mu in rows:
        cells = []
        for bite in (0.005, 0.01, 0.02):
            h, b = section(W.RADIUS - bite / 2)
            cells.append(f"{bite * 1e3:.0f} mm {p * h * bite:6.1f} / {p * b * bite:7.1f} N")
        print(f"   {name:12s} p {p / 1e3:6.0f} kPa, mu_k {mu:.2f}: " + "; ".join(cells))


def flat():
    print("3. Along the shaft: the blade's own spring K_β/r² and its flatwise strength:")
    for r in (0.12, 0.115, 0.10, 0.09, 0.08, 0.06):
        k, f = spring(r), strength(W.M_FLAT, r)
        print(f"   {r * 1e3:.0f} mm: {k / 1e3:.2f} N/mm, breaks at {f:.0f} N, bent {f / k * 1e3:.0f} mm, {0.5 * f * f / k:.1f} J; edgewise {strength(W.M_EDGE, r):.0f} N; "
              f"a rigid stop passes that strength at {f * 1e-3 / CORNER:.2f} m/s along the shaft")


def crossing():
    print("4. A 30 mm branch past the hub at 60 mm, the blade held in it all the way (D):")
    chord = 2 * math.sqrt(W.RADIUS ** 2 - 0.06 ** 2)
    mu = value(FACES[0][1]["friction_kinetic"])
    for u in (3, 6, 10):
        t = chord / u
        rows = []
        for duty in (0.0, 0.3, 1.0):
            push = max(0.0, stall(duty)) / 0.09
            rows.append(f"duty {duty:.1f} {push * t:.2f} + {mu * push * t:.2f}")
        print(f"   {u} m/s: {t * 1e3:.0f} ms; the shaft's push + the friction along the span, N·s: " + "; ".join(rows)
              + f"; the rotor's own turn {J * u / 0.09 ** 2:.2f}; the drone's momentum {5.2 * u:.0f}")


def soil():
    print("5. In soil: a slide's friction at most c·(b + h)·L (its crush is c·N_c, so φ = 0), 20 mm in; mu_k times the crush of both beside it:")
    for n in SOILS:
        s = W.SURF["surfaces"][n]["dry"]
        c, mu = value(s["cohesion_pa"]), value(s["friction_kinetic"])
        h, b = section(W.RADIUS - 0.01)
        print(f"   {n:12s} c {c / 1e3:4.0f} kPa: {c * (b + h) * 0.02:5.1f} N, not {mu * c * N_C * (b + h) * 0.02:5.1f}")
    middle = (ROOT + W.RADIUS) / 2
    print(f"   Flat in it from its root out, its load's middle at {middle * 1e3:.0f} mm: breaks at {strength(W.M_FLAT, middle):.0f} N")


if __name__ == "__main__":
    shaft()
    faces()
    flat()
    crossing()
    soil()
