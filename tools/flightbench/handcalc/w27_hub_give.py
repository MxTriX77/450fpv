"""Hand numbers for the unit after w27-pilot-flight 1.10c, "the hub gives way to a wall" (docs/reviews/w27-shaft.md section 6).

The wall's law (1.9c) crushes a cut blade back to a hard face as if its hub stood still. Its hub is 32 g on a 5 mm shaft. This
flies one stub past a face, its hub held and its hub free on its shaft, and prints for each bite what the pass takes and gives:
the rotor's speed kept, the push along the face's normal, the length crushed, the shaft's peak moment and its bend.

  - the rotor: its inertia about the shaft, its stub a point at the tip's radius that turns into the face and out of it;
  - the face: hard, a contact spring up to the section's crush force (the sheet's strength at the pass's rate over the section at
    the face), the stub shortening past it, Coulomb's friction along the face;
  - the hub: w27_shaft.py's mass and stiffness, both ways in the disc, the shaft yielding and hardening as MotorShaft has it.

Left out (A): the drone's own motion (1.2 m/s at a hard hit), the blade's bending (a stub is 5 to 15 mm of root), the next blade,
which meets a hub still away from its place, the bell reaching the stator, and a stopped blade still pressed (it lets go here).

It flies nothing and is no part of the sim. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_hub_give.py            # about 30 s
"""
import math

import w27_shaft as H     # the hub on its shaft (its section 1)

MASS = H.ROCKING / H.L ** 2                      # D: what moves with the hub, at the hub
SIDE, HARDEN = H.K_THETA / H.L ** 2, H.K_PHI / H.L ** 2     # D, A: the shaft's side stiffness there, and past its yield
MU = 0.55                                        # P: physics_materials.json's masonry, kinetic
TOUCH = 2e8                                      # A: the stub's end against the face, N/m (E·A over a few mm); 5e7 to 1e9 below
BLADES = 3
INERTIA = H.A.MOTOR["rotor_inertia_kg_m2"]["value"] \
    - BLADES * sum(H.B["density_kg_m3"] * f * c * t * H.SPAN * (x * H.RADIUS) ** 2
                   for f, c, t, x in zip(H.B["fill"], H.B["chord_m"], H.B["thickness_m"], H.B["stations_r_over_r"])) \
    - H.HUB / 2 * ((H.B["hub_diameter_m"] / 2) ** 2 + (H.B["hub_bore_m"] / 2) ** 2)      # D: the bell's, the prop gone (Propulsion.LoseProp)
BENCH = 1.81e-5                                  # M: the hard hits' stub rotor (drone_skids.json's two-blade prop), from their pass records


def stubs(tip):
    """The stubs' own inertia to a tip radius (m), kg·m²."""
    return BLADES * sum(H.B["density_kg_m3"] * f * c * t * H.SPAN * (x * H.RADIUS) ** 2
                        for f, c, t, x in zip(H.B["fill"], H.B["chord_m"], H.B["thickness_m"], H.B["stations_r_over_r"]) if x * H.RADIUS < tip)


def crush(face, time):
    """The force that crushes the section at a face's radius back, N: the sheet's strength at the pass's rate (1.9a's φ)."""
    k = min(range(len(H.B["chord_m"])), key=lambda i: abs(H.B["stations_r_over_r"][i] * H.RADIUS - face))
    decades = math.log10(H.B["flexural_strength_pa"] / H.B["flexural_modulus_pa"] / time / (0.01 / 60))
    rate = max(1.0, min(2.0, 1 + 0.11 * decades))
    return H.B["crush_strength_pa"] * rate * H.B["fill"][k] * H.B["chord_m"][k] * H.B["thickness_m"][k]


def fly(tip, bite, omega, inertia, gives=True, touch=TOUCH):
    """One pass of a stub of a tip radius over a face a bite inside it (m), at a speed (rad/s). The share of the speed kept, the push
    along the normal (N·s), the shaft's peak moment (N·m) and bend (rad), the length crushed (m), the push's peak (N)."""
    face, r, dt = tip - bite, tip, 1e-7
    half = math.acos(face / tip)
    most = crush(face, half / omega)
    phi, w = -half - 0.02, omega
    x = y = vx = vy = px = py = t = push = top = bend = moment = 0.0
    held = H.M_Y / H.L
    while t < 6e-3:
        n = 0.0
        if phi < half + 0.6 and w > 0:
            deep = x + r * math.cos(phi) - face
            if deep > 0:
                n = touch * deep
                if n > most:
                    r -= (n - most) / touch / max(0.2, math.cos(phi))
                    n = most
            w += (-MU * n * r * math.cos(phi) + n * r * math.sin(phi)) / inertia * dt
            phi += w * dt
        elif not gives or t > 5e-3:
            break
        push += n * dt
        top = max(top, n)
        t += dt
        if not gives:
            continue
        fx, fy = SIDE * (x - px), SIDE * (y - py)
        f = math.hypot(fx, fy)
        if f > held:
            step = (f - held) / (SIDE + HARDEN)
            px, py = px + step * fx / f, py + step * fy / f
            held += HARDEN * step
            bend += step / H.L
            fx, fy, f = fx * held / f, fy * held / f, held
        moment = max(moment, f * H.L)
        vx += (-n - fx) / MASS * dt
        vy += (-MU * n - fy) / MASS * dt
        x, y = x + vx * dt, y + vy * dt
    return max(w, 0.0) / omega, push, moment, bend, tip - r, top


def state(moment):
    return "breaks" if moment > H.M_U else "bends" if moment > H.M_Y else "holds"


def main():
    print(__doc__.split("\n")[0])
    print("\n1. what the unit takes from 1.10c")
    print(f"  the hub's moving mass {MASS * 1e3:.1f} g; the shaft's side stiffness {SIDE / 1e6:.3f}e6 N/m to its yield, {H.M_Y / H.L:.0f} N at {H.M_Y / H.L / SIDE * 1e3:.2f} mm, "
          f"then {HARDEN / 1e6:.3f}e6; it breaks at {H.M_U / H.L:.0f} N, {(H.M_U / H.L / SIDE + (H.M_U - H.M_Y) / H.K_PHI * H.L) * 1e3:.1f} mm")
    print(f"  the rotor's inertia with its blades cut to 22.7 mm: {(INERTIA + stubs(0.0227)) * 1e6:.2f}e-6 kg·m² on drone.json, {BENCH * 1e6:.1f}e-6 on the hard hits' bench drone")
    print(f"  the section at 21 mm crushes at {crush(0.021, 150e-6) / 1e3:.1f} kN over 150 µs")

    for name, inertia in (("the pilot's drone (drone.json)", None), ("the hard hits' bench drone", BENCH)):
        print(f"\n2. a stub cut to 22.7 mm at 2,050 rad/s, by its bite: {name}")
        print("   bite  u_n m/s |  hub held: speed  push  crushed |  hub free: speed  push  crushed  shaft N·m   bend rad           m·u_n   the shaft by 1.10c's law on that push")
        for bite in (0.5, 1.0, 1.5, 2.0, 3.0, 4.0, 5.0):
            tip = 0.0227
            j = inertia or INERTIA + stubs(tip)
            u = 2050 * tip * math.sqrt(1 - ((tip - bite / 1e3) / tip) ** 2)
            a, b = fly(tip, bite / 1e3, 2050, j, False), fly(tip, bite / 1e3, 2050, j)
            law = H.blow(b[1] * math.sqrt(1 + MU ** 2), 50e-6)
            print(f"  {bite:4.1f}   {u:5.1f}   |          {a[0]:6.3f} {a[1]:5.2f}   {a[4] * 1e3:5.2f}  |          {b[0]:6.3f} {b[1]:5.2f}   {b[4] * 1e3:5.2f}     {b[2]:5.1f}     {b[3]:.3f} {state(b[2]):6s}   "
                  f"{MASS * u:5.2f}   {law:5.1f} {state(law)}")

    print("\n3. the least bite that breaks the shaft, mm, the hub free, from each tip to its root (12.7 mm), at 1,000, 1,500 and 2,050 rad/s")
    for tip in (17.0, 19.8, 22.7, 25.6, 28.4):
        row = []
        for inertia in (INERTIA + stubs(tip / 1e3), BENCH):
            for omega in (1000, 1500, 2050):
                least = next((b / 10 for b in range(5, int((tip - 12.7) * 10) + 1, 5) if fly(tip / 1e3, b / 1e4, omega, inertia)[2] > H.M_U), None)
                row.append("none" if least is None else f"{least:.1f}")
        print(f"  {tip:5.1f}: drone.json " + " ".join(f"{x:>5s}" for x in row[:3]) + "    the bench drone " + " ".join(f"{x:>5s}" for x in row[3:]))

    print("\n4. the contact's stiffness (A), a 22.7 mm stub 1.5 mm in at 2,050 rad/s, drone.json's rotor: speed kept, push, shaft")
    for touch in (5e7, 2e8, 1e9):
        o = fly(0.0227, 0.0015, 2050, INERTIA + stubs(0.0227), True, touch)
        print(f"  {touch:.0e} N/m: {o[0]:.3f}  {o[1]:.2f} N·s  {o[2]:.1f} N·m")


if __name__ == "__main__":
    main()
