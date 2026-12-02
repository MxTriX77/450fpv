"""Hand numbers for w23-storm-and-rain task 1.6 (design.md section 1.6): steep drops on the FPV camera's front glass, drawn.
A cap at any angle as a segment of a sphere; the steepest ray of the picture in the water and the receding angle from which a
resting cap's rim reflects; where a height field over the glass stops describing a cap; a bead seen along the glass's normal
(the reflection's dark ring, the ring over dry glass, the middle as a lens); the lens pass's rule of 16 rays against a dense
trace of the same bead; today's height-field rule against the new one where both hold; how far a leaning ray reaches past a
cap's outline, and a trail's pearls at a steep angle.

Independent arithmetic: nothing here is read from the C# or the shader. The glass and the picture are lens_drops_drawn.py's
(lens-drops.md sections 1 and 8, FeedSettings' k1 0.33 and f 1.005 half-widths, 16:9). Two rules are written out again here on
purpose, so the code can be read against them: `drawn`, the new lens pass's arithmetic for one picture point (the shader's
lens_layer_steep), and `today`, the bare lens's (lens_layer) on a round cap."""
import math

A_CLEAR, R_DOME = 4.5, 8.0      # the front glass's clear radius and radius of curvature, mm (assumed, lens-drops.md section 1)
N_W = 1.333                     # water's refractive index (published)
EP_R = 2.1 / 2.0 / 2            # the entrance pupil's radius, mm: 2.1 mm at f/2.0 (published lens, derived)
K1, FOCAL = 0.33, 1.005         # the feed's lens (K section 11.4, FEED-02)
RAYS = 16                       # the lens pass's rays over the pupil (LensMap.PupilSamples)
FEATHER = EP_R / math.sqrt(RAYS)  # a ray's share of the pupil as a disc's radius, mm (LensMap.SampleRadiusM)
GOLDEN = 2.39996323             # the Vogel spiral's turn, rad
MAP = 192                       # the map's texels a side (LensMap.Size)
# The angles 1.5 draws (its design): bare glass recedes at 20 and advances at 50; a coating 29/79 worn out, 97/109 fresh.
ANGLES = (20, 29, 50, 79, 97, 109)


def dot(a, b): return sum(x * y for x, y in zip(a, b))
def add(a, b): return tuple(x + y for x, y in zip(a, b))
def sub(a, b): return tuple(x - y for x, y in zip(a, b))
def mul(a, k): return tuple(x * k for x in a)
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def unit(a):
    n = math.sqrt(dot(a, a))
    return mul(a, 1 / n) if n > 1e-9 else (0.0, 0.0, 0.0)


def ray(px, py):
    """The picture point (half-widths, y down) to its pinhole ray, camera axes (x right, y up, z out), unit."""
    s = 1 + K1 * (px * px + py * py)
    return unit((px * s, -py * s, FOCAL))


def glass(e, d):
    """Where the line from e along d leaves the dome (apex at the origin, centre at (0, 0, -R)), the glass's outward normal
    there and its two directions along X and Y: the lens pass's own frame."""
    o = (e[0], e[1], e[2] + R_DOME)
    b, c = dot(o, d), dot(o, o) - R_DOME * R_DOME
    q = add(e, mul(d, -b + math.sqrt(max(b * b - c, 0.0))))
    ng = (q[0] / R_DOME, q[1] / R_DOME, (q[2] + R_DOME) / R_DOME)
    tx = unit((ng[2], 0.0, -ng[0]))
    return q, ng, tx, cross(ng, tx)


def pupil(n, depth):
    for k in range(n):
        rr, a = EP_R * math.sqrt((k + 0.5) / n), k * GOLDEN
        yield (rr * math.cos(a), rr * math.sin(a), -depth)


def reach(depth, d):
    return max(math.hypot(*glass((EP_R * math.cos(a), EP_R * math.sin(a), -depth), d)[0][:2])
               for a in (2 * math.pi * k / 360 for k in range(360)))


def fresnel(n1, c1, n2, c2):
    """Unpolarised transmission from index n1 at cos c1 into n2 at cos c2."""
    rs = (n1 * c1 - n2 * c2) / (n1 * c1 + n2 * c2)
    rp = (n2 * c1 - n1 * c2) / (n2 * c1 + n1 * c2)
    return 1 - 0.5 * (rs * rs + rp * rp)


# --- a cap as a segment of a sphere -------------------------------------------------------------------------------------
# Patch radius r and apex height h (the physics' LensDrop): tan(theta/2) = h/r at any angle; the sphere's radius
# R = (r^2 + h^2)/2h = r/sin(theta); its centre h - R = -R cos(theta) over the glass (above it past a hemisphere);
# the water V = pi h (3 r^2 + h^2)/6.
def cap(theta_deg, r, cx=0.0, cy=0.0, e=1.0, axis_deg=0.0):
    """(centre x, y on the glass, sphere radius R, centre's height zc, stretch S): S maps the glass's two directions into the
    frame where a cap e times as long along its axis as it is wide is a sphere (det 1): S = a a^T/sqrt(e) + (1 - a a^T) sqrt(e)."""
    th = math.radians(theta_deg)
    R = r / math.sin(th)
    a, se = math.radians(axis_deg), math.sqrt(e)
    ax, ay = math.cos(a), math.sin(a)
    return cx, cy, R, -R * math.cos(th), (ax * ax / se + ay * ay * se, ax * ay * (1 / se - se), ay * ay / se + ax * ax * se)


def stretch(S, v):
    return (S[0] * v[0] + S[1] * v[1], S[1] * v[0] + S[2] * v[1], v[2])


# --- one ray through a cap, exactly (Snell and Fresnel at the sphere itself) ---------------------------------------------
# All in the glass's own axes at the ray's point on it (x, y along the glass, z out), the cap's centre cs from that point,
# in the cap's stretched frame. dl is the dry ray in the air.
def leave(dw, p, S, R):
    """Out of the water at the surface point p (from the centre, stretched frame): the ray in the air, its transmission and
    the rate the surface turns it across itself, rad/mm; None past the critical angle."""
    n = unit(stretch(S, p))
    ci = dot(dw, n)
    ta = mul(sub(dw, mul(n, ci)), N_W)
    s2 = dot(ta, ta)
    if ci <= 0 or s2 >= 1:
        return None
    ct = math.sqrt(1 - s2)
    return add(ta, mul(n, ct)), fresnel(N_W, ci, 1.0, ct), (N_W / ct - 1 / ci) / R


def through(dl, cs, S, R):
    """From wet glass: into the water through the glass (the glass keeps the dry ray's part along it), out of the cap. The
    quadratic's last term is taken from the contact line, x^2 + y^2 - contact^2, and its root in the form that loses nothing
    when the sphere is large against the cap (a flat sheet), as the shader takes them."""
    c = cs[0] * cs[0] + cs[1] * cs[1] - (R * R - cs[2] * cs[2])
    if c >= 0:
        return None
    tw = (dl[0] / N_W, dl[1] / N_W)
    dw = (tw[0], tw[1], math.sqrt(max(1 - tw[0] ** 2 - tw[1] ** 2, 0.0)))
    u = stretch(S, dw)
    a, b = dot(u, u), dot(u, cs)
    root = math.sqrt(b * b - a * c)
    return leave(dw, sub(mul(u, (b + root) / a if b > 0 else -c / (root - b)), cs), S, R)


def across(dl, cs, S, R):
    """From dry glass: the ray meets the cap's surface from the air, crosses the water and leaves it again."""
    u = stretch(S, dl)
    a, b, c = dot(u, u), dot(u, cs), cs[0] * cs[0] + cs[1] * cs[1] - (R * R - cs[2] * cs[2])
    disc = b * b - a * c
    if c < 0 or b <= 0 or disc <= 0:
        return None
    p1 = sub(mul(u, c / (b + math.sqrt(disc))), cs)
    n1 = unit(stretch(S, p1))
    ci = -dot(dl, n1)
    if ci <= 0:
        return None
    tin = mul(add(dl, mul(n1, ci)), 1 / N_W)
    cw = math.sqrt(max(1 - dot(tin, tin), 0.0))
    dw = sub(tin, mul(n1, cw))
    u2 = stretch(S, dw)
    k = -2 * dot(u2, p1) / dot(u2, u2)
    p2 = add(p1, mul(u2, k))
    if k <= 0 or p2[2] + cs[2] <= 0:
        return None     # back into the glass: into the lens, no scene
    out = leave(dw, p2, S, R)
    if out is None:
        return None
    return out[0], fresnel(1.0, ci, N_W, cw) * out[1], 2 * (1 / ci - 1 / (N_W * cw)) / R


def traced(px, py, c, depth, n):
    """A dense, plain trace of one picture point: n rays over the pupil, each in the water or not, no feather. Returns the
    pupil's wetted share, the light through the water for a scene of 1 everywhere, and that light's mean direction."""
    d = ray(px, py)
    cx, cy, R, zc, S = c
    wet = lit = 0.0
    mean = (0.0, 0.0, 0.0)
    for e in pupil(n, depth):
        q, ng, tx, ty = glass(e, d)
        dl = (dot(d, tx), dot(d, ty), dot(d, ng))
        o = stretch(S, (cx - q[0], cy - q[1], 0.0))
        cs = (o[0], o[1], zc)
        if dot(cs, cs) < R * R:
            out = through(dl, cs, S, R)
        else:
            u = stretch(S, dl)
            b = dot(u, cs)
            if b <= 0 or b * b - dot(u, u) * (dot(cs, cs) - R * R) <= 0:
                continue    # the ray misses the cap: dry
            out = across(dl, cs, S, R)
        wet += 1
        if out is not None:
            lit += out[1]
            mean = add(mean, mul(add(add(mul(tx, out[0][0]), mul(ty, out[0][1])), mul(ng, out[0][2])), out[1]))
    return wet / n, lit / n, mean


# --- the lens pass's rule, written again (the shader's lens_layer_steep) -------------------------------------------------
def share(s, a):
    """A ray's share of the pupil inside a circle of radius a whose edge lies s inside the ray: the feather's ramp, and no
    more than the circle's own area over the share's."""
    return min(min(max(0.5 + s / (2 * FEATHER), 0.0), 1.0), (a / FEATHER) ** 2)


def away(cs, u):
    """From the line through the ray's point along u to the cap's centre, across the line; and whether the centre is ahead."""
    k = dot(u, cs) / dot(u, u)
    return sub(cs, mul(u, k)), k > 0


def drawn(px, py, c, depth):
    d = ray(px, py)
    cx, cy, R, zc, S = c
    contact = math.sqrt(max(R * R - zc * zc, 0.0))
    wet = lit = 0.0
    mean = (0.0, 0.0, 0.0)
    for e in pupil(RAYS, depth):
        q, ng, tx, ty = glass(e, d)
        dl = (dot(d, tx), dot(d, ty), dot(d, ng))
        o = stretch(S, (cx - q[0], cy - q[1], 0.0))
        cs = (o[0], o[1], zc)
        # Three circles about the cap: the contact line on the glass, the limb the dry ray sees ahead of it, and the
        # reflection's edge, where the ray in the water passes the centre at R/n.
        s_con = contact - math.hypot(cs[0], cs[1])
        pa, ahead = away(cs, stretch(S, dl))
        s_cap = max(R - math.sqrt(dot(pa, pa)), s_con) if ahead else s_con
        p_cap = share(s_cap, R if ahead else contact)
        if p_cap <= 0:
            continue
        wet += p_cap
        p_con = share(s_con, contact)
        tw = (dl[0] / N_W, dl[1] / N_W)
        pw, _ = away(cs, stretch(S, (tw[0], tw[1], math.sqrt(max(1 - tw[0] ** 2 - tw[1] ** 2, 0.0)))))
        s_core = R / N_W - math.sqrt(dot(pw, pw))
        p_core = min(share(s_core, R / N_W), p_con)
        outs = []
        if p_core > 0:
            # The middle of the lit part of the share: the cap slid along the glass toward the ray by half of what lies outside.
            if s_core < s_con:
                node = sub(cs, mul(unit((pw[0], pw[1], 0.0)), max(0.5 * (FEATHER - s_core), 0.0)))
            else:
                node = sub(cs, mul(unit((cs[0], cs[1], 0.0)), max(0.5 * (FEATHER - s_con), 0.0)))
            outs.append((p_core, through(dl, node, S, R)))
        p_ring = p_cap - p_con
        if p_ring > 1e-4:
            # The part of the share between the contact line and the limb, at its middle.
            mid = 0.5 * (max(-s_cap, -FEATHER) + min(-s_con, FEATHER))
            outs.append((p_ring, across(dl, sub(cs, mul(unit((pa[0], pa[1], 0.0)), mid)), S, R)))
        for p, out in outs:
            if out is not None:
                lit += p * out[1]
                mean = add(mean, mul(add(add(mul(tx, out[0][0]), mul(ty, out[0][1])), mul(ng, out[0][2])), p * out[1]))
    return wet / RAYS, lit / RAYS, mean


def today(px, py, c, depth):
    """The bare lens's rule on a round cap (the shader's lens_layer on LensMap's height field): the cap's slope straight over
    the ray's point on the glass, the rim's slope past the line."""
    d = ray(px, py)
    cx, cy, R, zc, _ = c
    r = math.sqrt(R * R - zc * zc)
    wet = lit = 0.0
    mean = (0.0, 0.0, 0.0)
    for e in pupil(RAYS, depth):
        q, ng, tx, ty = glass(e, d)
        ox, oy = cx - q[0], cy - q[1]
        rho = math.hypot(ox, oy)
        w = min(max(0.5 + (r - rho) / (2 * FEATHER), 0.0), 1.0)
        if w <= 0:
            continue
        wet += w
        on = min(rho, r)
        k = on / math.sqrt(R * R - on * on) / max(rho, 1e-12)
        nc = unit(sub(sub(ng, mul(tx, ox * k)), mul(ty, oy * k)))     # dh/dX = (cx - x)/sqrt(R^2 - rho^2): up toward the centre
        tw = mul(sub(d, mul(ng, dot(d, ng))), 1 / N_W)
        dw = add(tw, mul(ng, math.sqrt(max(1 - dot(tw, tw), 0.0))))
        ci = dot(dw, nc)
        ta = mul(sub(dw, mul(nc, ci)), N_W)
        s2 = dot(ta, ta)
        if s2 >= 1:
            continue
        ct = math.sqrt(1 - s2)
        t = fresnel(N_W, ci, 1.0, ct)
        lit += w * t
        mean = add(mean, mul(add(ta, mul(nc, ct)), w * t))
    return wet / RAYS, lit / RAYS, mean


def angle(a, b):
    return math.degrees(math.acos(min(1.0, dot(unit(a), unit(b)))))


def main():
    # The entrance pupil's depth, as lens_drops_drawn.py finds it: the picture's corner bundle at the clear radius.
    corner = ray(1, 9 / 16)
    lo, hi = 0.01, 2 * R_DOME - 0.01
    for _ in range(80):
        mid = 0.5 * (lo + hi)
        lo, hi = (lo, mid) if reach(mid, corner) > A_CLEAR else (mid, hi)
    depth = 0.5 * (lo + hi)
    deg_per_mm = math.degrees(math.acos(ray(0.01, 0)[2])) / glass((0, 0, -depth), ray(0.01, 0))[0][0]
    critical = math.degrees(math.asin(1 / N_W))

    print("1. a cap of patch radius r at angle theta: its height, its sphere's radius, the centre over the glass, its water")
    for th in ANGLES:
        t = math.tan(math.radians(th) / 2)
        print(f"   {th:3d} deg: h {t:.3f} r, R {1 / math.sin(math.radians(th)):.3f} r, centre {-math.cos(math.radians(th)):+.3f} R, "
              f"V {math.pi / 6 * t * (3 + t * t):.3f} r^3; 0.1 mm^3 is r {(0.1 / (math.pi / 6 * t * (3 + t * t))) ** (1 / 3):.3f} mm, "
              f"1 mm^3 is r {(1 / (math.pi / 6 * t * (3 + t * t))) ** (1 / 3):.3f} mm")
    th, steps = math.radians(109), 200000   # the water of a cap past a hemisphere, by discs from the glass to the apex
    R, zc = 1 / math.sin(th), -math.cos(th) / math.sin(th)
    h = R + zc
    numeric = sum(math.pi * (R * R - ((i + 0.5) / steps * h - zc) ** 2) * h / steps for i in range(steps))
    t = math.tan(th / 2)
    print(f"   the water at 109 deg by discs: {numeric:.5f} r^3 against pi/6 t (3 + t^2) = {math.pi / 6 * t * (3 + t * t):.5f} r^3")

    print("2. the steepest ray of the picture on the glass (the border's points, the pupil's rim)")
    steepest = 0.0
    for i in range(400):
        s = i / 100.0
        px, py = ((-1 + 2 * s, -9 / 16) if s < 1 else (1, -9 / 16 + (s - 1) * 9 / 8) if s < 2
                  else (1 - 2 * (s - 2), 9 / 16) if s < 3 else (-1, 9 / 16 - (s - 3) * 9 / 8))
        d = ray(px, py)
        for k in range(72):
            a = 2 * math.pi * k / 72
            _, ng, _, _ = glass((EP_R * math.cos(a), EP_R * math.sin(a), -depth), d)
            steepest = max(steepest, math.degrees(math.acos(dot(ng, d))))
    in_water = math.degrees(math.asin(math.sin(math.radians(steepest)) / N_W))
    print(f"   {steepest:.2f} deg from the glass's normal in the air, {in_water:.2f} deg in the water; the critical angle {critical:.2f} deg; "
          f"a resting cap's rim reflects from a receding angle of {critical - in_water:.2f} deg")

    print("3. where a height field over the glass stops: the rim's slope, the ray's shift in the water, rays from dry glass")
    for th in (20, 29, 50, 79, 89, 97, 109):
        t = math.tan(math.radians(th) / 2)
        slope = f"{math.tan(math.radians(th)):.2f}" if th < 90 else "none (two sheets)"
        print(f"   {th:3d} deg: rim slope {slope}; a ray at {in_water:.1f} deg in the water lands up to {t * math.tan(math.radians(in_water)):.2f} r "
              f"from over its point on the glass; a ray leaning {steepest:.1f} deg meets the cap from dry glass: {'yes' if th > 90 - steepest else 'no'}")
    print(f"   rays from dry glass meet a cap from {90 - steepest:.1f} deg")

    print("4. a bead seen along the glass's normal, in its sphere's radii R")
    print(f"   the reflection's edge at R/n = {1 / N_W:.3f} R: past it the ray meets the surface beyond {critical:.1f} deg and is reflected at every "
          f"meeting after (a chord meets its sphere at one angle)")
    for th in (50, 79, 97, 109):
        s = math.sin(math.radians(th))
        outline = 1.0 if th >= 90 else s
        dark = max(s * s - 1 / N_W ** 2, 0.0) / outline ** 2
        line = f"   {th:3d} deg: the dark ring from {min(1 / N_W, s):.3f} R to the contact line at {s:.3f} R, {dark * 100:.1f} % of the outline's area"
        if th >= 90:
            # The ring over dry glass, from the contact line to the limb: incidence asin(b/R), through two surfaces.
            n, lit = 4000, 0.0
            for i in range(n):
                b = math.sqrt(s * s + (i + 0.5) / n * (1 - s * s))    # equal areas
                ci = math.sqrt(1 - b * b)
                cw = math.sqrt(1 - (b / N_W) ** 2)
                lit += fresnel(1.0, ci, N_W, cw) ** 2 / n
            inner = math.degrees(math.asin(s))
            turned = 2 * (inner - math.degrees(math.asin(s / N_W)))
            line += (f"; the ring over dry glass {(1 - s * s) * 100:.1f} % of it, met at {inner:.0f}-90 deg, passing {lit * 100:.0f} % of its light, "
                     f"turned {turned:.0f} deg and more across the bead")
        # The middle: the light through the outline for a scene of 1, by equal-area rings.
        n, lit = 4000, 0.0
        for i in range(n):
            b = math.sqrt((i + 0.5) / n) * min(1 / N_W, s)
            ci = math.sqrt(1 - b * b)
            ct = math.sqrt(1 - (N_W * b) ** 2)
            lit += fresnel(N_W, ci, 1.0, ct) / n
        middle = lit * min(1 / N_W, s) ** 2 / outline ** 2
        print(line + f"; the middle passes {middle * 100:.1f} % of the light on the outline")
    print(f"   the middle's rays leave turned toward the bead's axis by up to 90 - {critical:.1f} = {90 - critical:.1f} deg (at the edge)")
    print(f"   Fresnel, water to air: {fresnel(N_W, 1.0, 1.0, 1.0):.3f} at the axis, "
          + ", ".join(f"{fresnel(N_W, math.sqrt(1 - b * b), 1.0, math.sqrt(1 - (N_W * b) ** 2)):.3f} at {b:.2f} R" for b in (0.375, 0.6, 0.7, 0.74)))
    print(f"   the glass's scale at the centre: {deg_per_mm:.1f} deg of the picture per mm, the pupil's blur +-{EP_R * deg_per_mm:.1f} deg")
    for th, r in ((97, 0.33), (97, 0.71), (109, 0.30), (109, 0.65)):
        c = cap(th, r)
        R, h = c[2], c[2] + c[3]
        focal = R / (N_W - 1)
        # The scene's turn per degree of picture through the bead's middle, traced on chief rays either side of the axis.
        eps = 0.02 * R / (math.degrees(1) / deg_per_mm) / math.radians(52.9)   # a small step in half-widths
        outs = []
        for px in (-eps, eps):
            d = ray(px, 0)
            q, ng, tx, ty = glass((0, 0, -depth), d)
            out = through((dot(d, tx), dot(d, ty), dot(d, ng)), (-q[0], 0.0, c[3]), c[4], R)
            w = add(add(mul(tx, out[0][0]), mul(ty, out[0][1])), mul(ng, out[0][2]))
            outs.append((math.degrees(math.atan2(d[0], d[2])), math.degrees(math.atan2(w[0], w[2]))))
        rate = (outs[1][1] - outs[0][1]) / (outs[1][0] - outs[0][0])
        paraxial = 1 - (math.degrees(1) / deg_per_mm + h / N_W) / focal
        print(f"   a bead of patch radius {r} mm at {th} deg: R {R:.3f} mm, {h:.2f} mm high, a {focal:.2f} mm lens; the scene turns {rate:.2f} deg per "
              f"degree of picture at its middle (thin lens: {paraxial:.2f}): upside down, at {abs(1 / rate):.2f} of its size; its outline "
              f"+-{R * deg_per_mm:.1f} deg of picture, its lit middle +-{R / N_W * deg_per_mm:.1f} deg, holding the scene to +-{90 - critical:.0f} deg")

    print("5. the lens pass's 16 rays against a dense trace (1500 rays), the bead on the axis, a scene of 1 everywhere:")
    print("   the picture's light 1 - wet + lit along a row of the 480-wide layer, every 4th of 129 pixels across the bead")
    xs = [i / 240.0 for i in range(-64, 65, 4)]
    for name, c in (("97 deg, r 0.33 mm", cap(97, 0.33)), ("97 deg, r 0.15 mm", cap(97, 0.15)), ("109 deg, r 0.60 mm", cap(109, 0.60)),
                    ("79 deg, r 1.00 mm", cap(79, 1.0)), ("29 deg, r 1.00 mm", cap(29, 1.0)),
                    ("60 deg, r 0.60 mm, twice as long as wide", cap(60, 0.6, e=2.0, axis_deg=90))):
        for py in (0.0, 0.03):
            ref = [traced(px, py, c, depth, 1500) for px in xs]
            est = [drawn(px, py, c, depth) for px in xs]
            rb, eb = [1 - a[0] + a[1] for a in ref], [1 - a[0] + a[1] for a in est]
            err = [x - y for x, y in zip(eb, rb)]
            step = lambda v: max(abs(v[i + 1] - v[i]) for i in range(len(v) - 1))
            print(f"   {name}, row {py:.2f}: darkest {min(rb):.3f} traced, {min(eb):.3f} drawn; the pass is off by {math.sqrt(sum(x * x for x in err) / len(err)) * 100:.1f} % "
                  f"rms, {max(abs(x) for x in err) * 100:.1f} % at most; largest step {step(eb) * 100:.1f} % drawn, {step(rb) * 100:.1f} % traced")
    c = cap(97, 0.33)
    ref, est = traced(0, 0, c, depth, 6000), drawn(0, 0, c, depth)
    print(f"   at the bead's centre (97 deg, r 0.33 mm): traced, {ref[0] * 100:.1f} % of the pupil meets the bead and {ref[1] * 100:.1f} % of the light comes "
          f"through it ({(1 - ref[1] / ref[0]) * 100:.0f} % of what meets it lost); drawn, {est[0] * 100:.1f} % and {est[1] * 100:.1f} %")
    for name, c in (("0.1 mm^3 (r 0.341 mm, its sphere inside the pupil's 0.525 mm)", cap(97, 0.341)), ("1 mm^3 (r 0.734 mm)", cap(97, 0.734)),
                    ("10 mm^3 (r 1.581 mm)", cap(97, 1.581))):
        line = []
        for py in (-0.07, -0.035, 0.035, 0.07):
            m = traced(0, py, c, depth, 6000)[2]
            line.append(f"{math.degrees(math.atan2(py * (1 + K1 * py * py), FOCAL)):+.1f} -> {math.degrees(math.atan2(-m[1], m[2])):+.1f}")
        print(f"   a bead of {name} at 97 deg: picture points this many degrees below its centre take its light from this far below it in the scene "
              f"(the light's mean direction): " + ", ".join(line))

    print("6. today's height-field rule against the new one on flat caps, and both against the dense trace (worst over 33 points a cap)")
    for th, r, cx, cy in ((20, 0.7, 0, 0), (20, 1.5, 0.5, -0.3), (20, 2.0, 2.0, 1.0), (27.46, 1.0, 0, 0), (27.46, 1.0, 2.5, 1.5), (50, 0.8, 1.0, 0.5)):
        c = cap(th, r, cx, cy)
        px0, py0 = cx * deg_per_mm / 52.9, -cy * deg_per_mm / 52.9
        worst = [0.0] * 6
        for i in range(-10, 11, 2):
            for j in (-6, 0, 6):
                px, py = px0 + i / 60.0, py0 + j / 60.0
                a, z, f = today(px, py, c, depth), drawn(px, py, c, depth), traced(px, py, c, depth, 1200)
                if min(a[1], z[1], f[1]) > 0.05:
                    pairs = ((a, z), (a, f), (z, f))
                    worst = [max(w, v) for w, v in zip(worst, [x for u, v in pairs for x in (abs(u[1] - u[0] - v[1] + v[0]), angle(u[2], v[2]))])]
        print(f"   {th} deg, r {r} mm at ({cx}, {cy}) mm: today's against the new, the light within {worst[0] * 100:.2f} % and its mean direction within "
              f"{worst[1]:.2f} deg; today's against the trace, {worst[2] * 100:.2f} % and {worst[3]:.2f} deg; the new against the trace, "
              f"{worst[4] * 100:.2f} % and {worst[5]:.2f} deg")

    print("7. the map: how far past its outline a cap is written, its cells, a trail's pearls on a coating")
    lean = math.radians(30)     # numerical: over the steepest ray's lean
    for th in (50, 79, 97, 109):
        t = math.radians(th)
        outline = 1.0 if th >= 90 else math.sin(t)
        # The line passes the centre at R from (R + zc sin a)/cos a out; that point of the line is ahead of the glass only
        # for a cap steeper than 90 deg less the lean.
        past = max(0.0, (1 - math.cos(t) * math.sin(lean)) / math.cos(lean) - outline) if math.sin(lean) - math.cos(t) > 0 else 0.0
        print(f"   {th:3d} deg: a ray leaning 30 deg meets the cap from up to {past:.3f} R past its outline")
    texel = 2 * A_CLEAR / MAP
    print(f"   a cell is two texels, {2 * texel * 1e3:.0f} x {texel * 1e3:.0f} um; its centre lies at most {math.hypot(texel, texel / 2) * 1e3:.0f} um from a ray in it")
    for th in (29, 97):
        t = math.radians(th)
        section = (t - math.sin(t) * math.cos(t)) / (4 * math.sin(t) ** 2)
        tan_half = math.tan(t / 2)
        shape = math.pi / 6 * tan_half * (3 + tan_half * tan_half)
        water = 2.0 * 4e-3      # a 4 um film 2 mm wide, mm^3 per mm
        w = math.sqrt(water / section)
        spacing = 4.51 * w
        rp = (water * spacing / shape) ** (1 / 3)
        print(f"   pearls at {th} deg from a 4 um film 2 mm wide: a {w:.3f} mm rivulet (section {section:.4f} w^2), pearls of {rp:.3f} mm patch radius "
              f"({rp / math.sin(t):.3f} mm spheres) {spacing:.2f} mm apart")


if __name__ == "__main__":
    main()
