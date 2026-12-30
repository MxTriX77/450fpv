"""Hand numbers for w27-pilot-flight 1.14: what a leg piece leaves with when it breaks off (LoosePieces, ContactModel.Snap).

A leg that breaks lets go of what it held: its tube, bent and pressed, and its touch, squeezed. The tube straightens against what it still
touches and pushes itself off. It prints, from drone.json and drone_skids.json as they are:

  1. the stock: each tube's stiffness and mass, the two times its straightening takes, the load that breaks it;
  2. what it holds at that load: the bent tube's energy, the pressed tube's, the touch's on concrete, brick, timber and soil: the bar;
  3. the release flown by hand: the tube as a beam and a rod (nodes, springs, no damping), let go at its clamp at once, pressing on the
     face by one contact with friction: the impulse it takes, the speed and the spin it leaves with, what stays in it as ringing;
  4. the law the sim flies (ContactModel.Snap) against that beam;
  5. a tube and a skid half off each face, by the law: speed, spin, energy;
  6. what the line handed a piece instead: 1/2 k d^2 of an overlap;
  7. how such a piece falls, rolls and stops: the sketch LoosePieceTests holds the flights to.

The clamp lets go at once, which gives the most a piece can leave with: a real tear takes time and work. A hand tool: no test and no sim
source reads it; LoosePieceTests pins the numbers it prints. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_loose_pieces.py          # about 20 s
"""
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
PI, G = math.pi, 9.80665


class Tube:
    """A leg's stock (the file's legs.tube), its free length, and what a break leaves of it."""

    def __init__(self, name, file):
        spec = json.loads((ROOT / "assets-src/drone" / file).read_text(encoding="utf-8"))
        t = spec["legs"]["tube"]
        v = {k: x["value"] for k, x in t.items() if isinstance(x, dict)}
        self.name, self.do, self.di = name, v["outer_diameter_m"], v["inner_diameter_m"]
        self.e, self.rho, self.length = v["modulus_pa"], v["density_kg_m3"], v["free_length_m"]
        self.yields, self.tears = v["yield_stress_bounds_pa"], v["elongation_at_break_bounds"]
        self.sigma, self.tear = v["yield_stress_pa"], v["elongation_at_break"]
        self.i = PI * (self.do ** 4 - self.di ** 4) / 64
        self.area = PI * (self.do ** 2 - self.di ** 2) / 4
        self.ei, self.ea, self.line = self.e * self.i, self.e * self.area, self.rho * self.area
        self.shape = (self.do ** 3 - self.di ** 3) / 6 * (self.do / 2) / self.i
        self.buckling = 20.190728556426624 * self.ei / self.length ** 2
        self.sound = math.sqrt(self.e / self.rho)
        part = next(p for p in spec["parts"] if p["name"] == "leg_rr")
        self.mass, self.whole = part["mass_kg"]["value"], part["length_m"]["value"]
        self.edge = spec["legs"]["clamp"].get("edge_stress_factor", {}).get("value", 1.5)
        shape = next(s for s in spec["contacts"]["shapes"] if s["name"] == "leg_rr")
        self.spring = shape["stiffness_n_per_m"]["value"]

    def across(self, a):
        """The time the tube's straightening pushes across it for, over the load it held, touched a from its root (section 4), s."""
        return STRAIGHTENS * a * a * math.sqrt(self.line / self.ei)

    def along(self, a):
        """The same along it: the wave down the pressed length, s."""
        return a / self.sound

    def parting(self, sigma=None, tear=None):
        """LegDamage's parting moment, N m: the section's own law up to its edge's tearing curvature or its kink."""
        sigma, tear = sigma or self.sigma, tear or self.tear
        first = sigma * self.i / (self.do / 2)
        g = tear / (self.edge * self.do / 2) / (first / self.ei)
        a = self.shape - 1
        torn = self.shape - (a / g ** 2 if a <= 0.5 else a * g ** (-1 / a))
        kink = 1 + 0.021 * self.e * (self.do - self.di) / 2 / (self.do * sigma)
        return min(torn, kink) * first


STRAIGHTENS = 0.21      # D: section 3's impulse across over F a^2 sqrt(rho A/EI), a tube whose foot is held till it lifts off
TIP = 8.0               # D: section 3's: the tube's foot moves across it this many times as easily as along it, while it straightens
YIELDS = 0.12           # D: the same impulse on a soil, which gives no more than it was giving

# A face a tube's end presses: its modulus, Pa, its friction, and whether it gives no more than it was giving (a soil at its bearing).
FACES = {
    "concrete": (25e9, 0.60, False),    # A: physics_materials.json's rationales, as each modulus here
    "brick": (5e9, 0.65, False),
    "timber": (0.6e9, 0.45, False),
    "dry crust": (7.5e6, 0.50, True),   # D: ContactSpec.TipModulusRatio on the soil's tip resistance, 2.5 x 3 MPa
}


def press(tube, face):
    """The touch's stiffness, N/m: a punch the tube's width on the face, E b/(1 - nu^2) (physics_materials.json's rule)."""
    return FACES[face][0] * tube.do / (1 - 0.3 ** 2)


# --- 3. the release, flown -----------------------------------------------------------------------------------------------
def release(tube, a, stub, along, across, tilt, mu, k, capped=False, nodes=20):
    """The tube, clamped at x = 0 with stub m of it in the clamp, held bent by a touch at x = a that pushes along N toward the clamp and
    across N across it; its clamp lets go at t = 0. The face's normal leans tilt from the tube's axis to the way it pushes across. capped: a
    soil, which gives no more than it was giving, along its normal and across it. Gives the free body it leaves."""
    length = max(tube.length, a) + stub
    dx = length / nodes
    x = [-stub + dx * i for i in range(nodes + 1)]
    at = min(range(nodes + 1), key=lambda i: abs(x[i] - a))
    a = x[at]
    m = [tube.line * dx * (0.5 if i in (0, nodes) else 1.0) for i in range(nodes + 1)]
    u = [-along * min(max(s, 0), a) / tube.ea for s in x]
    w = [across * min(max(s, 0), a) ** 2 * (3 * max(s, a) - min(max(s, 0), a)) / (6 * tube.ei) if s <= a
         else across * a * a * (3 * s - a) / (6 * tube.ei) for s in x]
    n, t = (-math.cos(tilt), math.sin(tilt)), (math.sin(tilt), math.cos(tilt))
    fn0, ft0 = -along * n[0] + across * n[1], -along * t[0] + across * t[1]
    kt = 0.8 * k
    held = (sum(tube.ei * ((w[i - 1] - 2 * w[i] + w[i + 1]) / dx ** 2) ** 2 for i in range(1, nodes)) * dx / 2
            + sum(tube.ea * ((u[i + 1] - u[i]) / dx) ** 2 for i in range(nodes)) * dx / 2 + fn0 ** 2 / (2 * k) + ft0 ** 2 / (2 * kt))
    n0, t0 = u[at] * n[0] + w[at] * n[1], u[at] * t[0] + w[at] * t[1]
    vu, vw = [0.0] * (nodes + 1), [0.0] * (nodes + 1)
    dt = 0.3 / max(2 * tube.sound / dx, 4 * math.sqrt(tube.ei / tube.line) / dx ** 2, math.sqrt(k / (tube.line * dx)))
    ju = jw = slid = now = last = 0.0
    while now < last + 6e-4:
        fu, fw = [0.0] * (nodes + 1), [0.0] * (nodes + 1)
        for i in range(nodes):
            q = tube.ea * (u[i + 1] - u[i]) / dx
            fu[i] += q
            fu[i + 1] -= q
        for i in range(1, nodes):
            b = tube.ei * (w[i - 1] - 2 * w[i] + w[i + 1]) / dx ** 3
            fw[i - 1] -= b
            fw[i] += 2 * b
            fw[i + 1] -= b
        move = u[at] * n[0] + w[at] * n[1] - n0
        fn = fn0 - k * move
        if capped and fn > fn0:
            n0 += move          # the soil flows at what it was giving, and does not come back
            fn = fn0
        if fn > 0:
            side = u[at] * t[0] + w[at] * t[1] - t0
            ft = ft0 - kt * (side - slid)
            hold = abs(ft0) if capped else mu * fn
            if abs(ft) > hold:
                slid += (math.copysign(hold, ft) - ft) / kt
                ft = math.copysign(hold, ft)
            fu[at] += fn * n[0] + ft * t[0]
            fw[at] += fn * n[1] + ft * t[1]
            ju += (fn * n[0] + ft * t[0]) * dt
            jw += (fn * n[1] + ft * t[1]) * dt
            last = now
        for i in range(nodes + 1):
            vu[i] += fu[i] / m[i] * dt
            vw[i] += fw[i] / m[i] * dt
            u[i] += vu[i] * dt
            w[i] += vw[i] * dt
        now += dt
    mass = sum(m)
    centre = sum(p * q for p, q in zip(m, x)) / mass
    inertia = sum(p * (q - centre) ** 2 for p, q in zip(m, x))
    return Left(-ju, jw, mass, inertia, a - centre, held, last)


class Left:
    """A free body and the impulse it left by at its touch: along N s toward its clamp, across N s, r m from its centre."""

    def __init__(self, along, across, mass, inertia, r, held=0.0, last=0.0):
        self.along, self.across, self.held, self.last = along, across, held, last
        self.speed = math.hypot(along, across) / mass
        self.spin = abs(across * r) / inertia
        self.energy = mass * self.speed ** 2 / 2 + inertia * self.spin ** 2 / 2


# --- 4. the law ----------------------------------------------------------------------------------------------------------
def snap(tube, a, along, across, tilt, mu, k, soil=False, mass=None, grip=0.0):
    """ContactModel.Snap: the impulse (along, across), N s. The load it held for the time a wave takes down the tube (or the touch's own
    spring to throw the piece, the two together), and what its straightening drives into the face: across it F tau where the face can take
    that, else along the friction cone's edge, as far as stops the foot from going into the face. A soil gives way instead (YIELDS), and throws
    the piece with what its elastic return leaves of grip, its hold's work on the shaft out of the hole (J), or keeps it."""
    n, t = (math.cos(tilt), math.sin(tilt)), (-math.sin(tilt), math.cos(tilt))      # (along, across)
    if soil:
        left = along ** 2 / (2 * k) - grip
        if grip > 0 and left <= 0:
            return 0.0, 0.0
        return math.sqrt(2 * (mass or tube.line * a) * left), across * tube.across(a) * YIELDS / STRAIGHTENS
    short = math.sqrt(tube.along(a) ** 2 + (mass or tube.line * a) / k)
    drive = abs(across) * tube.across(a)
    e = math.copysign(1.0, across)
    into, side = e * n[1], e * t[1]
    ju, jw = along * short, across * short
    if into > 0 and abs(side) <= mu * into:
        return ju, jw + e * drive
    if into <= 0:
        return ju, jw
    s = math.copysign(mu, side)
    d = [(n[i] + s * t[i]) / math.hypot(1, mu) for i in (0, 1)]
    j = drive * TIP * into / (n[0] * d[0] + TIP * n[1] * d[1])
    return ju + j * d[0], jw + j * d[1]


def tip(tube, resistance, z):
    """A tip z deep in a soil (ContactModel.Tips): its push at the bearing, N, the stiffness it unloads at, N/m, and the shaft grip's work out, J."""
    a, rate = tube.do / 2, resistance / 0.025
    push = rate * PI * a * a * z
    back = (1 - 0.3 ** 2) * PI * a * a / (2 * a * 2.5)          # the face's elastic return, whatever the depth
    return push, push / back, 0.01 * rate * PI * tube.do * z ** 3 / 6


def main():
    pilot, skids = Tube("the pilot's leg", "drone.json"), Tube("the skids' leg", "drone_skids.json")
    print("1. The stock (D, from the files) and the load that breaks it")
    for q in (pilot, skids):
        lo, mid, hi = q.parting(q.yields[0], q.tears[0]), q.parting(), q.parting(q.yields[1], q.tears[1])
        print(f"   {q.name}: {q.do * 1e3:.0f}/{q.di * 1e3:.0f} mm, EI {q.ei:.3f} N·m², {q.line * 1e3:.1f} g/m, {q.length * 1e3:.1f} mm free; straightens across in "
              f"{q.across(q.length) * 1e6:.0f} µs, along in {q.along(q.length) * 1e6:.0f} µs; parts at {mid:.2f} N·m ({lo:.2f} to {hi:.2f}), "
              f"{mid / q.length:.1f} N across its foot; buckles at {q.buckling:.0f} N")
    box, bore = 0.014, PI * pilot.do ** 4 / 64
    root = (box ** 4 / 12 - bore) / (box / 2) / ((pilot.length + 0.0165) / pilot.length)
    print(f"   the pilot's printed socket cracks at {14e6 * root:.2f} to {22e6 * root:.2f} N·m at the clamp's edge ({18e6 * root:.2f}), {1 / math.sqrt(2):.2f} of it on the box's diagonal")

    print("2. What the leg holds at that load (D): the bar, all of it and the piece's own motion")
    for q in (pilot, skids):
        top = q.parting(q.yields[1], q.tears[1])
        force = top / q.length
        print(f"   {q.name}: bent {top ** 2 * q.length / (6 * q.ei):.3f} J at {top:.2f} N·m; pressed along {100 ** 2 * q.length / (2 * q.ea) * 1e3:.1f} mJ at 100 N, "
              f"{q.buckling ** 2 * q.length / (2 * q.ea):.3f} J at its buckling; its touch at {force:.0f} N: "
              + ", ".join(f"{f} {force ** 2 / (2 * press(q, f)) * 1e3:.3g} mJ" for f in FACES))

    print("3-4. The release flown by hand, and the law beside it (the pilot's leg, 33 N across its foot; J in mN·s along and across)")
    print("     the mesh: ", end="")
    for nodes in (14, 20, 28):
        r = release(pilot, pilot.length, 0.0165, 0, 33, PI / 2, 0.6, 1e8, nodes=nodes)
        print(f"{nodes} nodes {r.across * 1e3:.1f} mN·s, {r.energy * 1e3:.0f} mJ of {r.held * 1e3:.0f}; ", end="")
    print()
    worst = 0.0
    for face, tilt, push, side in (("concrete", 90, 0, 33), ("timber", 90, 0, 33), ("concrete", 70, 0, 33), ("concrete", 40, 80, 33), ("concrete", 25, 80, 33), ("concrete", 25, 300, 33),
                                   ("concrete", 10, 80, 33), ("concrete", 5, 80, 33), ("concrete", 0, 80, 33), ("concrete", 0, 400, 33), ("concrete", 10, 300, -33), ("timber", 0, 400, 33),
                                   ("dry crust", 90, 0, 33), ("dry crust", 0, 85, 33)):
        _, mu, soil = FACES[face]
        k, tau = press(pilot, face), math.radians(tilt)
        r = release(pilot, pilot.length, 0.0165, push, side, tau, mu, k, soil)
        ju, jw = snap(pilot, pilot.length, push, side, tau, mu, k, soil, pilot.mass)
        law = Left(ju, jw, pilot.mass, pilot.mass * pilot.whole ** 2 / 12, pilot.whole / 2)
        worst = max(worst, law.speed / r.speed if r.speed > 1 else 0)
        print(f"     {face:9} its normal {tilt:2d}° off the tube, {push:3d} N along, {side:3d} across: J {r.along * 1e3:5.1f} {r.across * 1e3:5.1f}, {r.speed:.2f} m/s {r.spin:4.0f} rad/s "
              f"{r.energy * 1e3:5.1f} mJ, off after {r.last * 1e6:3.0f} µs | the law J {ju * 1e3:5.1f} {jw * 1e3:5.1f}, {law.speed:.2f} m/s {law.spin:4.0f} rad/s {law.energy * 1e3:5.1f} mJ")
    print("     touched up the tube, 7 N·m at its clamp (concrete, square on):")
    for share in (0.25, 0.5, 0.75):
        a = share * pilot.length
        r = release(pilot, a, 0.0165, 0, 7 / a, PI / 2, 0.6, 1e8)
        print(f"       {share:.2f} of its length: J {r.across * 1e3:.1f} mN·s, the law {7 / a * pilot.across(a) * 1e3:.1f}; {r.speed:.2f} m/s {r.spin:.0f} rad/s {r.energy * 1e3:.0f} mJ")

    print("     off a soil, its tip z deep (surfaces.json's tip resistance, ContactSpec's modulus and shaft friction): the push, what the soil returns, what its grip takes")
    for name, q in (("dry crust", 3.0e6), ("meadow sod", 1.5e6)):
        for z in (0.005, 0.015, 0.025, 0.04):
            push, k, grip = tip(pilot, q, z)
            ju, _ = snap(pilot, pilot.length, push, 0, 0, 0.5, k, True, pilot.mass, grip)
            print(f"       {name:10} {z * 1e3:3.0f} mm: {push:4.0f} N, {push ** 2 / (2 * k) * 1e3:5.1f} mJ, {grip * 1e3:6.1f} mJ: {'stays in its hole' if ju == 0 else f'leaves at {ju / pilot.mass:.2f} m/s'}")

    print("5. Off each face at the load that breaks it, by the law (square across the leg; and standing, 100 N along, in the crust 15 mm deep)")
    for q, label, mass, inertia, r in (
            (pilot, "the pilot's whole tube", pilot.mass, pilot.mass * pilot.whole ** 2 / 12, pilot.whole / 2),
            (skids, "the skids' tube", skids.mass, skids.mass * skids.whole ** 2 / 12, skids.whole / 2),
            (skids, "a skid, from one bore", 0.0183, 0.0183 * 0.45 ** 2 / 12, 0.225)):
        a = q.length if label != "a skid, from one bore" else 0.225 - 0.1025
        side = q.parting() / a
        for face in FACES:
            _, mu, soil = FACES[face]
            k = press(q, face)
            ju, jw = snap(q, a, 0, side, PI / 2, mu, k, soil, mass)
            off = Left(ju, jw, mass, inertia, r)
            push, k, grip = tip(q, 3.0e6, 0.015) if soil else (100, k, 0)
            ju, jw = snap(q, a, push, 0, 0, mu, k, soil, mass, grip)
            up = Left(ju, jw, mass, inertia, r)
            print(f"     {label:22} {face:9}: across {off.speed:.2f} m/s {off.spin:4.0f} rad/s {off.energy * 1e3:4.0f} mJ; "
                  + (f"standing {up.speed:.2f} m/s {up.energy * 1e3:4.0f} mJ" if not soil or q is pilot else "a skid lies on it, no tip in it"))

    print("6. What the line handed it")
    for d in (0.005, 0.02, 0.045, 0.1):
        e = pilot.spring * d * d / 2
        print(f"     {d * 1e3:3.0f} mm of overlap on one shape: {e:6.2f} J, {math.sqrt(2 * e / pilot.mass):5.1f} m/s")
    print("7. How it falls and stops (D)")
    drop = 1.0
    fall = math.sqrt(2 * G * drop)
    area = pilot.do * pilot.whole
    print(f"     from 1 m: {fall:.2f} m/s without air, {fall * fall / 2 * pilot.mass * 1e3:.0f} mJ; broadside its terminal speed is {math.sqrt(2 * pilot.mass * G / (1.225 * 1.2 * area)):.1f} m/s")
    print(f"     lying on a hard floor its centre is {pilot.do / 2 * 1e3:.0f} mm up and its spring gives {pilot.mass * G / pilot.spring * 1e6:.0f} µm; sliding along itself at 1 m/s on μ 0.5 it stops in "
          f"{1 / (2 * 0.5 * G) * 1e3:.0f} mm and {1 / (0.5 * G):.2f} s")
    print(f"   The law is at most {worst:.2f} times the beam's speed where that is over 1 m/s.")


if __name__ == "__main__":
    main()
