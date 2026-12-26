"""A stone against a blade that gives, flown by hand: the cross-check of w27_strikes.py's section 5 (docs/reviews/w27-strikes.md 2.1).

The blade is a Timoshenko beam on the sheet's sections (drone.json's props.blade), edgewise, its root fixed in the rest of the rotor (the
bell and the other two blades, a rigid inertia that turns freely), its tip free. The stone is a free mass that meets the edge over its own
width at the blade's speed; the contact is the edge's stiffness, E*w, crushed at the law's own crush force. Nothing of the law's
bending is in it: no reach, no bound, no reflection left out.

It prints, for the stones the law pins, the beam's largest share of the edgewise strength near the hit (within 35 mm inboard), at the root (inside 30 mm)
and outboard of the hit, beside the law's; the nick beside the law's; and how the numbers stand to the mesh, the clamp and the crush.
A hand tool: no test and no sim source reads it. Edgewise only: the section's pitch, the pull of the spin, damping and the
hub's own give are not in it.

    python tools/flightbench/handcalc/w27_stone_beam.py
"""
import math

import w27_strikes as W

XM = [x * W.RADIUS for x in W.XS]
ROOT = XM[0] - W.DX / 2
HUB = W.J_ROTOR - sum(m * x * x for m, x in zip(W.MASS, XM))     # the rotor's inertia but the struck blade's, kg m2


def at(x, ys):
    """A section's value at radius x, between the stations' middles."""
    i = max(0, min(W.N - 2, int((x - XM[0]) / W.DX)))
    g = max(0.0, min(1.0, (x - XM[i]) / W.DX))
    return ys[i] * (1 - g) + ys[i + 1] * g


def fly(r, u, w_stone, dx=1.4e-3, seconds=1.0e-3, crush=1.0, clamped=False):
    """A stone of w_stone met at radius r and speed u: each section's peak moment over its strength, the nick, the impulse over m*u."""
    n = round((W.RADIUS - ROOT) / dx)
    dx = (W.RADIUS - ROOT) / n
    xn = [ROOT + dx * i for i in range(n + 1)]
    xm = [ROOT + dx * (i + 0.5) for i in range(n)]
    ms, force, tau, _, f_crush, _ = W.stone_push(W.station(r), w_stone, u)
    phi, f_crush, spring = W.rate(tau), f_crush * crush, W.E * w_stone
    shear_modulus = W.E / (2 * (1 + W.POISSON))
    mass, turn, ks, kb, strength = [], [], [], [], []
    for i, x in enumerate(xn):
        c, t, fill = at(x, W.CHORD), at(x, W.THICK), at(x, W.FILL)
        half = 0.5 if i in (0, n) else 1.0
        mass.append(W.RHO * fill * c * t * dx * half)
        turn.append(W.RHO * W.FORM * t * c ** 3 / 12 * dx * half)
    for x in xm:
        c, t, fill = at(x, W.CHORD), at(x, W.THICK), at(x, W.FILL)
        ks.append(5 / 6 * shear_modulus * fill * c * t / dx)
        kb.append(W.E * W.FORM * t * c ** 3 / 12 / dx)
        strength.append(W.FORM * W.SIGMA_F * t * c * c / 6 * phi)
    # The stone's width on the nodes, inside the tip.
    lo, hi = r - w_stone / 2, min(r + w_stone / 2, W.RADIUS)
    on = [(i, min(x + dx / 2, hi) - max(x - dx / 2, lo)) for i, x in enumerate(xn)]
    on = [(i, a) for i, a in on if a > 0]
    total = sum(a for _, a in on)
    on = [(i, a / total) for i, a in on]
    dt = 0.5 * dx / W.C_BAR
    w, v, th, q = ([0.0] * (n + 1) for _ in range(4))            # each node's deflection, speed, rotation and its rate
    stone, speed, crushed, impulse = 0.0, -u, 0.0, 0.0           # in the turning blade's frame the stone comes at the edge at u
    peak = [0.0] * n
    for _ in range(int(seconds / dt)):
        pressed = sum(a * w[i] for i, a in on) - stone - crushed
        push = spring * pressed if pressed > 0 else 0.0
        if push > f_crush:
            crushed += (push - f_crush) / spring
            push = f_crush
        impulse += push * dt
        fw, ft = [0.0] * (n + 1), [0.0] * (n + 1)
        for i in range(n):
            shear = ks[i] * (w[i + 1] - w[i] - 0.5 * dx * (th[i] + th[i + 1]))
            moment = kb[i] * (th[i + 1] - th[i])
            fw[i] += shear
            fw[i + 1] -= shear
            ft[i] += moment + 0.5 * dx * shear
            ft[i + 1] += 0.5 * dx * shear - moment
            if abs(moment) > peak[i]:
                peak[i] = abs(moment)
        for i, a in on:
            fw[i] -= push * a
        if not clamped:
            q[0] += (ft[0] + fw[0] * ROOT) / (HUB + turn[0] + mass[0] * ROOT ** 2) * dt
            th[0] += q[0] * dt
            v[0], w[0] = ROOT * q[0], ROOT * th[0]
        for i in range(1, n + 1):
            v[i] += fw[i] / mass[i] * dt
            q[i] += ft[i] / turn[i] * dt
            w[i] += v[i] * dt
            th[i] += q[i] * dt
        speed += push / ms * dt
        stone += speed * dt
    share = [(xm[i], peak[i] / strength[i]) for i in range(n)]
    near = max(s for x, s in share if r - 0.035 <= x < r)
    out = max((s for x, s in share if x >= r), default=0.0)
    return near, max(s for x, s in share if x < 0.030), out, crushed, impulse / (ms * u)


def rigid_bends(r, force, tau):
    """Model 133's stone, on a blade that does not give: its largest share of the strength within 35 mm inboard of the hit."""
    k = W.station(r)
    return max(force * min(r - x, W.reach(j, tau, True, k)) / (W.M_EDGE[j] * W.rate(tau)) for j, x in enumerate(XM) if r - 0.035 <= x < r)


def main():
    print("A stone against a Timoshenko blade by hand: each place's largest moment over its strength at the law's rate, beside the law's (w27_strikes.py, section 5)")
    print(f"  the rest of the rotor {HUB:.2e} kg·m²; 1.4 mm mesh, 1 ms; model 133's share and the beam's are the largest near the hit, the built law's its first station past 1, else its largest")
    print(f"    {'stone':>8} {'rpm':>6} {'r mm':>6} {'u m/s':>6} | {'model 133':>9} {'as built':>9} {'the beam near':>14} {'at the root':>12} {'outboard':>9} | "
          f"{'nick mm':>8} {'the beam':>9} {'rigid':>7} | {'impulse/(m·u)':>13}")
    for w_stone in (0.0035, 0.011):
        for rpm in (5315, 7768):
            for k in (39, 38, 37, 36, 34, 30, 22):
                r = W.XS[k] * W.RADIUS + 0.001
                u = rpm / W.RPM * r
                _, share, _, deep, rigid, force, tau, _ = W.meet(r, u, w_stone)
                near, root, out, crushed, thrown = fly(r, u, w_stone)
                print(f"    {w_stone * 1e3:5.1f} mm {rpm:6d} {r * 1e3:6.1f} {u:6.1f} | {rigid_bends(r, force, tau):9.2f} {share:9.2f} {near:14.2f} {root:12.2f} {out:9.2f} | "
                      f"{deep * 1e3:8.3f} {crushed * 1e3:9.3f} {rigid * 1e3:7.3f} | {thrown:13.2f}")
    print("  how they stand, an 11 mm stone at 118.0 mm (near / root / outboard, the nick):")
    r = W.XS[36] * W.RADIUS + 0.001
    for rpm in (5315, 7768):
        u = rpm / W.RPM * r
        for label, kw in (("as above", {}), ("a 0.7 mm mesh", {"dx": 0.7e-3}), ("the root clamped", {"clamped": True}), ("half the crush force", {"crush": 0.5}),
                          ("a tenth of it", {"crush": 0.1})):
            near, root, out, crushed, _ = fly(r, u, 0.011, **kw)
            print(f"    {rpm:6d} rpm, {label:<22} {near:.2f} / {root:.2f} / {out:.2f}, {crushed * 1e3:.2f} mm")


if __name__ == "__main__":
    main()
