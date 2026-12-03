"""Hand numbers for w21-rain-on-camera design.md (task 1.1): the water on the FPV camera's lens. The rain's spectrum (Marshall-
Palmer's shape, its intercept set so the drops carry the flight's rate), the drops reaching the lens's dome by their velocity
relative to the camera (hover, into and away from a wind, forward flight), what an impact leaves and how far it spreads, a
drop's adhesion against gravity and the air's shear at the lens, its sliding speed and its trail, and a prop disk's share of
the drops crossing it. Then w23-storm-and-rain 1.1's (D-144): an impact's splash by Riboux and Gordillo's parameter and
Burzynski et al.'s ejected share, the lamella's share over the glass, the sheet gathering at the dewetting speed, the momentum
share of the water it meets, a drop's evaporation (still air and in the lens's shear), a trail film's, the frame forces of a
sharp yaw and the vibration a drop would need. Then w23-storm-and-rain 1.5's (D-147): a water-repellent coating by its wear,
what holds and what sheds a drop on it, its trails, its drying, and the per-flight draw. Then w24-flight-fixes 1.4's (D-148):
a gathering sheet running as a film, where a flood and a 1 mm raindrop leave their drop, and a sheet past the glass's edge.
Independent arithmetic: nothing here
is read from the C#; the drone's numbers are drone.json's, the lens's are lens-drops.md's."""
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
with open(os.path.join(ROOT, "assets-src", "drone", "drone.json"), encoding="utf-8") as f:
    DRONE = json.load(f)

G = 9.80665
RHO_W = 1000.0          # RainPreset.WaterDensity
GAMMA = 0.0735          # water's surface tension at 15 C, N/m (published)
MU_W = 1.138e-3         # water's viscosity at 15 C, Pa s (published)
RHO_A = DRONE["aero"]["air_density_kg_m3"]["value"]   # 1.225, ISA (published)
NU_A = 1.5e-5           # air's kinematic viscosity, m2/s (published, 15-20 C)

A_CLEAR = 4.5e-3        # the front glass's clear radius, m (assumed)
A_BARREL = 7.0e-3       # the barrel's front face radius, m (assumed)
R_CURV = 8.0e-3         # the front glass's radius of curvature, m (assumed)
TH_A = math.radians(50) # advancing angle (assumed)
TH_R = math.radians(20) # receding angle (assumed)
K_RET = 1.0             # retention factor (published, measured 0.98 +- 0.08)
CD = 1.0                # a drop's drag coefficient on its frontal area (assumed)
SLOPE = 0.006           # Ca = SLOPE * (F - Fc) / (gamma V^(1/3)) (derived from Le Grand et al. 2005)
ELL = 15.0              # ln(b/a), 1 mm over 0.3 nm (derived)
LLD = 0.94              # Landau-Levich-Derjaguin (published)
SPLASH_WE = 1.0e6       # Brown, Jepsen and Yoon 2008: splashed share We/(We + 1e6) (published)
LAAN_A = 1.24           # Laan et al. 2014 (published)
HOMANN = 1.312          # axisymmetric stagnation flow's f''(0) (published)
BLASIUS = 0.332         # flat plate (published)

EDGES = [0.1, 0.2, 0.3, 0.5, 0.7, 1.0, 1.3, 1.7, 2.2, 2.8, 3.5, 4.5, 6.0]   # mm

# w23-storm-and-rain 1.1 (lens-drops.md sections 9-12)
MEAN_FREE_PATH = 68e-9  # air's mean free path at 1 atm, m (published)
RG_ONSET = 0.14         # Riboux and Gordillo 2014: splash from this beta (published)
EJECT_ONSET = 0.19      # Burzynski et al. 2020: the ejected share's fit holds above this beta (published)
REBOUND = math.radians(100)   # Antonini et al. 2013: rebound only above this receding angle (published)
T_AIR = 15.0            # the sim's ISA air, C (published)
HUMIDITY = 0.90         # relative humidity in rain (assumed; measured 80-97 %)
D_V = 2.34e-5           # water vapour's diffusivity in air at 15 C, m2/s (published)
R_V = 461.5             # water vapour's gas constant, J/(kg K) (published)

# w23-storm-and-rain 1.5 (lens-drops.md section 13)
COATED_SHARE = 0.25     # the share of flights whose lens carries the coating (assumed)
WEAR_ADV = (109.0, 98.0, 86.0, 79.0)   # Teisala et al. 2020: silicone on glass after 0, 1, 2 and 3 months under water, deg (published)
WEAR_REC = (97.0, 59.0, 31.0, 29.0)
# w24-flight-fixes 1.6 (D-148): the share of Furmidge's retention that holds a coat's drops against body forces, by the
# same wear: 0.47 fresh and 0.21 at a month (derived from the source's tilt tests, coating() below), the month's after it
# (assumed: no sliding angle is given past a month). The air meets the whole retention (assumed).
WEAR_BODY = (0.47, 0.21, 0.21, 0.21)


def fall(d_mm):
    return 9.65 - 10.3 * math.exp(-0.6 * d_mm)


def spectrum(rate):
    """Per bin: the number density (m^-3), the geometric-mid diameter (mm), its fall speed and the bin's mean drop volume (m3);
    Marshall-Palmer's slope, the intercept set so the drops carry the rate; and the intercept against 8000."""
    lam = 4.1 * rate ** -0.21
    bins = []
    for d0, d1 in zip(EDGES[:-1], EDGES[1:]):
        n = (math.exp(-lam * d0) - math.exp(-lam * d1)) / lam        # per unit N0 (m^-3 mm^-1 * mm)
        def m3(d):
            return -math.exp(-lam * d) * (d ** 3 / lam + 3 * d * d / lam ** 2 + 6 * d / lam ** 3 + 6 / lam ** 4)
        mean_d3 = (m3(d1) - m3(d0)) / n                                 # mm3
        dm = math.sqrt(d0 * d1)
        bins.append([n, dm, fall(dm), math.pi / 6 * mean_d3 * 1e-9])
    carried = sum(n * v * vol for n, _, v, vol in bins)                 # m/s of water per unit N0
    n0 = rate / 3.6e6 / carried
    for b in bins:
        b[0] *= n0
    return bins, n0


def facets(rings=(1, 6, 12)):
    """The dome's facets: (x, y, normal, true area)."""
    out = []
    nr = len(rings)
    for ring, sectors in enumerate(rings):
        r0, r1 = A_CLEAR * ring / nr, A_CLEAR * (ring + 1) / nr
        for s in range(sectors):
            p0, p1 = 2 * math.pi * s / sectors, 2 * math.pi * (s + 1) / sectors
            rc = math.sqrt(0.5 * (r0 * r0 + r1 * r1)) if ring else 0.0
            pc = 0.5 * (p0 + p1)
            x, y = rc * math.cos(pc), rc * math.sin(pc)
            nz = math.sqrt(R_CURV ** 2 - rc * rc)
            n = (x / R_CURV, y / R_CURV, nz / R_CURV)
            proj = 0.5 * (r1 * r1 - r0 * r0) * (p1 - p0)
            out.append((x, y, n, proj / n[2]))
    return out


def rot_x(v, a):
    """v turned about +x by a (camera axes: +y up, +z forward; a > 0 pitches the nose down for the world-to-camera turn below)."""
    x, y, z = v
    c, s = math.cos(a), math.sin(a)
    return (x, c * y - s * z, s * y + c * z)


def arrivals(rate, air_cam, pitch_down):
    """Drops a second and water m3/s on the dome, no shelter: air_cam is the air relative to the camera in its axes; the fall
    is turned into the camera's axes for a body pitched nose-down by pitch_down."""
    bins, _ = spectrum(rate)
    fall_dir = rot_x((0.0, -1.0, 0.0), -pitch_down)
    count = water = 0.0
    for x, y, n, area in facets():
        for nb, dm, v, vol in bins:
            u = tuple(air_cam[i] + v * fall_dir[i] for i in range(3))
            onto = -(u[0] * n[0] + u[1] * n[1] + u[2] * n[2])
            if onto > 0:
                count += nb * onto * area
                water += nb * onto * area * vol
    return count, water


def cap(volume, theta=TH_R):
    t = math.tan(theta / 2)
    r = (6 * volume / (math.pi * t * (3 + t * t))) ** (1 / 3)
    return r, r * t


def frontal(r, theta=TH_R):
    rs = r / math.sin(theta)
    return rs * rs * (theta - math.sin(theta) * math.cos(theta))


def retention(r):
    return K_RET * GAMMA * 2 * r * (math.cos(TH_R) - math.cos(TH_A))


def bl_share(h, u_n, u_t):
    k = 2 / math.pi * max(u_n, 0) / A_BARREL
    d1 = math.sqrt(NU_A / k) / HOMANN if k > 0 else math.inf
    d2 = math.sqrt(NU_A * A_BARREL / abs(u_t)) / BLASIUS if u_t else math.inf
    d = min(d1, d2)
    x = h / d
    return x * x / 3 if x <= 1 else 1 - 2 / (3 * x)


def splash_beta(d, v):
    """Riboux and Gordillo 2014's splash parameter for a water drop of diameter d (m) at normal speed v (m/s) in air:
    the ejection time from sqrt(3)/2 / (Re sqrt(t)) + 1/We = 1.21 t^(3/2) (radius-based Re, We), the sheet's speed and
    thickness there, the lift's lubrication and suction terms."""
    r = d / 2
    re = RHO_W * v * r / MU_W
    we = RHO_W * v * v * r / GAMMA
    lo, hi = 1e-12, 1e3
    for _ in range(200):
        t = math.sqrt(lo * hi)
        if 1.21 * t ** 1.5 - math.sqrt(3) / 2 / (re * math.sqrt(t)) - 1 / we > 0:
            hi = t
        else:
            lo = t
    vt = math.sqrt(3) / 2 * v / math.sqrt(t)
    ht = math.sqrt(12) / math.pi * r * t ** 1.5
    kl = 6 / math.tan(math.radians(60)) ** 2 * math.log(1 + ht / (19.2 * MEAN_FREE_PATH))
    mu_g = NU_A * RHO_A
    return math.sqrt((kl * mu_g * vt + 0.3 * RHO_A * vt * vt * ht) / (2 * GAMMA))


def ejected(beta):
    """Burzynski, Roisman and Bansmer 2020, eq. 4.5: the share of the drop's volume ejected as secondary droplets."""
    return min(1.0, 3.5 * beta * beta - 0.7 * beta + 0.02) if beta > EJECT_ONSET else 0.0


def laan_radius(d, v):
    we = RHO_W * d * v * v / GAMMA
    re = RHO_W * v * d / MU_W
    root = math.sqrt(we * re ** -0.4)
    return 0.5 * d * re ** 0.2 * root / (LAAN_A + root)


def overlap(dist, radius):
    """The lamella's disc (radius, its centre dist from the glass's axis) over the clear glass: the area, and how far along
    the way from the axis to the impact the shared part's centroid lies (0-1)."""
    a = A_CLEAR
    if radius <= a - dist:
        return math.pi * radius * radius, 1.0
    if radius >= a + dist:
        return math.pi * a * a, 0.0
    xc = (dist * dist + a * a - radius * radius) / (2 * dist)
    ag, al = math.acos(xc / a), math.acos((dist - xc) / radius)
    seg_g = a * a * (ag - math.sin(ag) * math.cos(ag))
    seg_l = radius * radius * (al - math.sin(al) * math.cos(al))
    return seg_g + seg_l, seg_l / (seg_g + seg_l)


def cap_shape(theta):
    t = math.tan(theta / 2)
    return math.pi / 6 * t * (3 + t * t)


def slope(volume, radius):
    """tan(theta/2) of the cap holding volume over a patch of radius: t (3 + t^2) = 6 V / (pi r^3)."""
    q = 3 * volume / (math.pi * radius ** 3)
    s = math.sqrt(q * q + 1)
    return (s + q) ** (1 / 3) - (s - q) ** (1 / 3)


def saturation(t_c):
    """Bolton 1980: saturated vapour's density, kg/m3."""
    return 611.2 * math.exp(17.67 * t_c / (t_c + 243.5)) / (R_V * (t_c + 273.15))


def nusselt(peclet, theta):
    """A wet patch's mass transfer, Q = Nu D dc r: Hu and Larson's still-air cap, Stone 1989's patch in a shear above
    Pe 10, a straight bridge between."""
    still = math.pi * (1.30 + 0.27 * theta * theta)
    def stone(pe):
        return 2.157 * pe ** (1 / 3) + 3.55 * pe ** (-1 / 6)
    return stone(peclet) if peclet >= 10 else still + (stone(10) - still) * peclet / 10


def life(r0, shear, humidity=HUMIDITY, warmth=0.0, theta=TH_R):
    """Seconds for a drop resting at theta (then receding at the receding angle) to evaporate in a wall shear (1/s)."""
    dc = saturation(T_AIR + warmth) - humidity * saturation(T_AIR)
    v, r, t, dt = cap_shape(theta) * r0 ** 3, r0, 0.0, 0.02
    while v > cap_shape(TH_R) * 25e-6 ** 3:
        th = 2 * math.atan(slope(v, r))
        v -= nusselt(shear * r * r / D_V, th) * D_V * dc / RHO_W * r * dt
        if v <= 0:
            break
        r = min(r, (v / cap_shape(TH_R)) ** (1 / 3))
        t += dt
    return t


def storm():
    print("== w23 1.1: an impact's splash (Riboux and Gordillo's beta; Burzynski et al.'s ejected share)")
    print(f"  check: 1 mm at 75 m/s beta {splash_beta(1e-3, 75):.3f} (Burzynski et al. state 0.64)")
    for d_mm in (0.3, 1.0, 2.5):
        lo, hi = 0.5, 80.0
        for _ in range(60):
            mid = 0.5 * (lo + hi)
            if splash_beta(d_mm * 1e-3, mid) > RG_ONSET:
                hi = mid
            else:
                lo = mid
        row = "  ".join(f"{v:2d} m/s beta {splash_beta(d_mm * 1e-3, v):.3f} ejected {ejected(splash_beta(d_mm * 1e-3, v)) * 100:4.1f} %"
                        for v in (5, 10, 15, 20, 30))
        print(f"  D {d_mm} mm: splashes from {lo:4.1f} m/s;  {row}")

    print("== the lamella on the glass: spread radius, mean thickness (Roisman's 0.79 D Re^-0.4), time to spread (Lagubeau),")
    print("   the share over the glass for an impact on the axis and 3 mm off it, the water kept (less the ejected share)")
    for d_mm, v in ((0.3, 5), (0.3, 15), (0.7, 15), (1.0, 5), (1.0, 15), (1.5, 15), (2.5, 8), (2.5, 15), (2.5, 25), (4.0, 15)):
        d = d_mm * 1e-3
        vol = math.pi / 6 * d ** 3
        re = RHO_W * v * d / MU_W
        we = RHO_W * d * v * v / GAMMA
        rm = max(laan_radius(d, v), (vol / cap_shape(TH_A)) ** (1 / 3))
        tau = (0.42 * re ** 0.1 * we ** 0.25 - 0.25) * d / v
        kept = vol * (1 - ejected(splash_beta(d, v)))
        a0, _ = overlap(0.0, rm)
        a3, f3 = overlap(3e-3, rm)
        print(f"  D {d_mm} mm at {v:2d} m/s: R {rm * 1e3:5.2f} mm  film {vol / (math.pi * rm * rm) * 1e6:5.1f} um ({0.79 * d * re ** -0.4 * 1e6:5.1f})  "
              f"in {tau * 1e3:4.2f} ms  share {a0 / (math.pi * rm * rm):4.2f} / {a3 / (math.pi * rm * rm):4.2f}  "
              f"kept {kept * a0 / (math.pi * rm * rm) * 1e9:6.3f} / {kept * a3 / (math.pi * rm * rm) * 1e9:6.3f} of {vol * 1e9:6.3f} mm3  "
              f"(sheet radius {math.sqrt(a0 / math.pi) * 1e3:4.2f} / {math.sqrt(a3 / math.pi) * 1e3:4.2f} mm, centroid {f3 * 3:4.2f} mm out)")

    print("== the sheet gathering: the receding line's speed (Cox-Voinov), a sheet over the whole glass to its cap")
    ca_star = TH_R ** 3 / (9 * ELL)
    u_rec = ca_star * GAMMA / MU_W
    print(f"  the line recedes at up to {u_rec * 100:.2f} cm/s ({u_rec * 0.02 * 1e3:.2f} mm a field)")
    for vol_mm3 in (0.5, 2.0, 5.0):
        vol = vol_mm3 * 1e-9
        r, t, steps = A_CLEAR, 0.0, 0
        r_r = (vol / cap_shape(TH_R)) ** (1 / 3)
        while r > r_r and steps < 1000:
            x = slope(vol, r) / math.tan(TH_R / 2)
            r = max(r_r, r - u_rec * (1 - x ** 3) * 0.02)
            steps += 1
        print(f"  {vol_mm3} mm3 over the whole glass (film {vol / (math.pi * A_CLEAR ** 2) * 1e6:4.1f} um, {math.degrees(2 * math.atan(slope(vol, A_CLEAR))):4.2f} deg) "
              f"gathers to r {r_r * 1e3:4.2f} mm in {steps} fields ({steps * 0.02:.2f} s)")

    print("== the water a lamella meets: the share it carries with it (momentum of an inelastic merge)")
    for d_mm, met in ((0.3, 1.0), (1.0, 1.0), (2.5, 1.0), (2.5, 0.1), (4.0, 2.0)):
        vol = math.pi / 6 * d_mm ** 3
        print(f"  D {d_mm} mm ({vol:6.3f} mm3) meeting {met} mm3 at rest carries {vol / (vol + met) * 100:5.1f} % of it")

    print("== evaporation: the vapour's drive, a drop's life in still air (Hu and Larson; Picknett and Bexon's modes)")
    dc = saturation(T_AIR) * (1 - HUMIDITY)
    print(f"  saturated vapour at {T_AIR} C {saturation(T_AIR) * 1e3:.3f} g/m3; at {HUMIDITY * 100:.0f} % the drive is {dc * 1e3:.3f} g/m3; "
          f"D dc / rho_w {D_V * dc / RHO_W:.3e} m2/s")
    for r_mm in (0.05, 0.1, 0.3, 0.5, 1.0, 1.5):
        r0 = r_mm * 1e-3
        closed = 3 * cap_shape(TH_R) * RHO_W * r0 * r0 / (2 * math.pi * (1.30 + 0.27 * TH_R ** 2) * D_V * dc)
        print(f"  r {r_mm:4.2f} mm ({cap_shape(TH_R) * r0 ** 3 * 1e9:8.5f} mm3): closed form {closed:7.1f} s; stepped to the 25 um cap "
              f"{life(r0, 0):7.1f} s; landed at the advancing angle {life(r0, 0, theta=TH_A):7.1f} s; 85 % {life(r0, 0, 0.85):7.1f} s, "
              f"95 % {life(r0, 0, 0.95):7.1f} s, 97 % {life(r0, 0, 0.97):7.1f} s; glass 1 K warm {life(r0, 0, warmth=1.0):7.1f} s")

    print("== evaporation in the lens's shear (Stone's patch): the wall shear 2 mm off the axis, a drop's life there")
    for speed, pitch in ((5, 8), (10, 15), (15, 20), (20, 25), (25, 30)):
        un, ut = speed * math.cos(math.radians(pitch)), speed * math.sin(math.radians(pitch))
        k = 2 / math.pi * un / A_BARREL
        layer = min(math.sqrt(NU_A / k) / HOMANN, math.sqrt(NU_A * A_BARREL / ut) / BLASIUS)
        ue = math.hypot(ut, 2 / math.pi * un * 2e-3 / math.sqrt(A_BARREL ** 2 - 4e-6))
        shear = ue / layer
        h_wall = max(0.763 * (NU_A / D_V) ** 0.4 * D_V * math.sqrt(k / NU_A), BLASIUS * (NU_A / D_V) ** (1 / 3) * D_V * math.sqrt(ut / (NU_A * A_BARREL)))
        lives = "  ".join(f"r {r_mm} mm Pe {shear * (r_mm * 1e-3) ** 2 / D_V:7.1f} {life(r_mm * 1e-3, shear):6.1f} s" for r_mm in (0.1, 0.3, 1.0))
        print(f"  {speed:2d} m/s pitched {pitch:2d}: layer {layer * 1e6:5.1f} um, shear {shear:8.0f} 1/s;  {lives};  "
              f"wall {h_wall:.3f} m/s, a 4 um trail film {4e-6 * RHO_W / (h_wall * dc):5.1f} s")

    print("== a sharp yaw: the lens's acceleration at its arm, the force on a drop against its adhesion")
    arm = DRONE["camera"]["lens_m"]["value"][2]
    for rate_deg, ramp in ((600, 0.05), (math.degrees(3.0), 0.02), (400, 0.1)):
        alpha = math.radians(rate_deg) / ramp
        acc = alpha * arm
        for vol_mm3 in (0.5, 1.0, 5.0, 10.0):
            vol = vol_mm3 * 1e-9
            r, _ = cap(vol)
            side, down = RHO_W * vol * acc, RHO_W * vol * G
            print(f"  to {rate_deg:.0f} deg/s in {ramp} s ({alpha:5.1f} rad/s2, {acc:5.1f} m/s2 at the lens): {vol_mm3:4.1f} mm3 feels "
                  f"{side * 1e6:6.1f} uN across and {down * 1e6:5.1f} down = {math.hypot(side, down) * 1e6:6.1f} uN against {retention(r) * 1e6:6.1f}")

    print("== vibration, left out: the steady acceleration that alone would depin a drop")
    for vol_mm3 in (0.01, 0.1, 1.0, 5.0):
        vol = vol_mm3 * 1e-9
        r, _ = cap(vol)
        print(f"  {vol_mm3:5.2f} mm3: {retention(r) / (RHO_W * vol) / G:6.1f} g")

    print("== how often: drops a second onto the clear glass at 15 m/s onto it, by size (Marshall-Palmer carrying the rate)")
    for rate in (6.25, 30.0):
        lam = 4.1 * rate ** -0.21
        _, n0 = spectrum(rate)
        row = "  ".join(f"over {d} mm {n0 / lam * (math.exp(-lam * d) - math.exp(-lam * 6.0)) * 15 * math.pi * A_CLEAR ** 2:5.3f}/s"
                        for d in (0.1, 1.0, 1.5, 2.5))
        print(f"  R {rate:5.2f} mm/h: {row}")

    print("== the air on a drop at 25 m/s pitched 30 deg and in a level hover in 3 m/s (the spec's speed scenario)")
    for name, speed, pitch in (("25 m/s pitched 30", 25.0, 30.0), ("hover, 3 m/s headwind", 3.0, 0.0)):
        un, ut = speed * math.cos(math.radians(pitch)), speed * math.sin(math.radians(pitch))
        k = 2 / math.pi * un / A_BARREL
        layer = min(math.sqrt(NU_A / k) / HOMANN, math.sqrt(NU_A * A_BARREL / ut) / BLASIUS if ut > 0 else math.inf)
        grav = (0.0, -G * math.cos(math.radians(pitch)), G * math.sin(math.radians(pitch)))
        for vol_mm3, x, y in ((5.0, 0.0, -1.5e-3), (0.3, -2.2e-3, 2.2e-3), (0.05, 3.0e-3, 2.0e-3)):
            vol = vol_mm3 * 1e-9
            r, h = cap(vol)
            n = (x / R_CURV, y / R_CURV, math.sqrt(R_CURV ** 2 - x * x - y * y) / R_CURV)
            fn = sum(grav[i] * n[i] for i in range(3))
            ft = [grav[i] - n[i] * fn for i in range(3)]
            stag = 2 / math.pi * un / math.sqrt(A_BARREL ** 2 - x * x - y * y)
            ue = [stag * x, -ut + stag * y, 0.0]
            dot = sum(ue[i] * n[i] for i in range(3))
            ue = [ue[i] - n[i] * dot for i in range(3)]
            wind = math.sqrt(sum(c * c for c in ue))
            xi = h / layer
            share = xi * xi / 3 if xi <= 1 else 1 - 2 / (3 * xi)
            drag = 0.5 * RHO_A * CD * frontal(r) * share * wind
            push = [RHO_W * vol * ft[i] + drag * ue[i] for i in range(3)]
            print(f"  {name}: {vol_mm3:4.2f} mm3 at ({x * 1e3:4.1f}, {y * 1e3:4.1f}) mm: air {drag * wind * 1e6:6.1f} uN, weight "
                  f"{RHO_W * vol * math.sqrt(sum(c * c for c in ft)) * 1e6:5.1f}, together {math.sqrt(sum(c * c for c in push)) * 1e6:6.1f} against {retention(r) * 1e6:6.1f}")

    print("== C_D: the published thresholds against the model's 3 k dcos / (C_D share), and a flat cap's friction")
    for share in (0.7, 1.0):
        print(f"  White and Schmucker's surface (dcos 0.543), share {share}: model {3 * K_RET * 0.543 / (CD * share):.2f} against their 7.9 on a plate; "
              f"Zhang et al.'s impinging jets 2-4")
    for vol_mm3, u in ((1.0, 12.0), (5.0, 12.0), (5.0, 20.0)):
        r, h = cap(vol_mm3 * 1e-9)
        q = 0.5 * RHO_A * u * u
        friction = q * 1.328 / math.sqrt(u * 2 * r / NU_A) * math.pi * r * r
        print(f"  a {vol_mm3} mm3 cap at {u:.0f} m/s: Blasius friction over its patch {friction * 1e6:5.1f} uN; form drag at C_D 0.36 "
              f"{q * 0.36 * frontal(r) * 1e6:5.1f} uN, at C_D 1 {q * frontal(r) * 1e6:5.1f} uN")

    print("== a water-repellent lens, not the default: a bead at 100 deg (110 advancing, 90 receding) in an edge-on stream")
    th, dcos = math.radians(100), math.cos(math.radians(90)) - math.cos(math.radians(110))
    for vol_mm3 in (0.01, 0.1, 1.0):
        r = (vol_mm3 * 1e-9 / cap_shape(th)) ** (1 / 3)
        hold = K_RET * GAMMA * 2 * r * dcos
        speeds = "  ".join(f"C_D {cd}: {math.sqrt(hold / (0.5 * RHO_A * cd * frontal(r, th))):4.1f} m/s" for cd in (1.0, 0.36))
        print(f"  {vol_mm3:4.2f} mm3: r {r * 1e3:4.2f} mm, h {r * math.tan(th / 2) * 1e3:4.2f} mm, held by {hold * 1e6:5.1f} uN; goes at {speeds}")


def coating_angles(wear):
    """The coated glass's advancing and receding angles at a wear of 0 (fresh) to 1 (worn): the published series, read
    piecewise linearly."""
    at = wear * (len(WEAR_ADV) - 1)
    i = min(int(at), len(WEAR_ADV) - 2)
    f = at - i
    return (math.radians(WEAR_ADV[i] + f * (WEAR_ADV[i + 1] - WEAR_ADV[i])),
            math.radians(WEAR_REC[i] + f * (WEAR_REC[i + 1] - WEAR_REC[i])))


def popov(theta, n=20000, span=40.0):
    """Popov 2005: a still sessile drop's evaporation, -dm/dt = pi R D dc f(theta), exact for any angle."""
    dt = span / n
    total = 0.0
    for i in range(n):
        t = (i + 0.5) * dt
        total += (1 + math.cosh(2 * theta * t)) / math.sinh(2 * math.pi * t) * math.tanh((math.pi - theta) * t) * dt
    return math.sin(theta) / (1 + math.cos(theta)) + 4 * total


MASK = (1 << 64) - 1


def mix64(z):
    z &= MASK
    z = ((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9) & MASK
    z = ((z ^ (z >> 27)) * 0x94D049BB133111EB) & MASK
    return z ^ (z >> 31)


def glass_draw(seed):
    """The flight's glass: draws 0 and 1 of the stream "lens.glass" (FlightRandom's key and SplitMix64, written again)."""
    h = 0xCBF29CE484222325
    for c in "lens.glass":
        h = ((h ^ ord(c)) * 0x100000001B3) & MASK
    key = mix64(seed + mix64(h))
    unit = lambda i: (mix64(key + (i + 1) * 0x9E3779B97F4A7C15) >> 11) / 9007199254740992.0
    return unit(0), unit(1)


def coating_body(wear):
    """The coat's share of the retention against body forces at a wear, read piecewise linearly (w24 1.6)."""
    at = wear * (len(WEAR_BODY) - 1)
    i = min(int(at), len(WEAR_BODY) - 2)
    return WEAR_BODY[i] + (at - i) * (WEAR_BODY[i + 1] - WEAR_BODY[i])


def coating():
    glasses = [("bare glass", TH_A, TH_R, 1.0)] + [(f"coated, wear {w:4.2f}", *coating_angles(w), coating_body(w))
                                                   for w in (0, 0.1, 0.2, 1 / 3, 0.5, 2 / 3, 1)]

    def hold(r, tha, thr):
        return K_RET * GAMMA * 2 * r * (math.cos(thr) - math.cos(tha))

    def patch(vol, thr):
        r = (vol / cap_shape(thr)) ** (1 / 3)
        return r, r * math.tan(thr / 2)

    def edge_on(vol, tha, thr, cd=CD, layer=True):
        """The edge-on stream that depins a drop at rest at the receding angle (no gravity), by bisection."""
        r, h = patch(vol, thr)
        lo, hi = 0.01, 1000.0
        for _ in range(100):
            u = math.sqrt(lo * hi)
            x = h / (math.sqrt(NU_A * A_BARREL / u) / BLASIUS)
            share = (x * x / 3 if x <= 1 else 1 - 2 / (3 * x)) if layer else 1.0
            if 0.5 * RHO_A * cd * frontal(r, thr) * share * u * u > hold(r, tha, thr):
                hi = u
            else:
                lo = u
        return u

    print("== 1.5: a water-repellent coating by its wear: the angles, the hysteresis, a cap's water over its patch radius cubed")
    for name, tha, thr, _ in glasses:
        ca = thr ** 3 / (9 * ELL)
        print(f"  {name:18s} advancing {math.degrees(tha):5.1f} receding {math.degrees(thr):5.1f}  dcos {math.cos(thr) - math.cos(tha):.3f}  "
              f"cap {cap_shape(thr):.3f}  Ca* {ca:.2e}: the line recedes at {ca * GAMMA / MU_W * 100:6.1f} cm/s  "
              f"slide slope {SLOPE * (tha + thr) / (TH_A + TH_R):.4f}")

    print("== 1.5: a drop at rest on each glass: patch radius, height, adhesion; the edge-on stream that depins it in the rim's "
          "layer at C_D 1, in a uniform stream at C_D 1 and at 0.36; the steady g that depins it (the coat's share of the hold, w24 1.6)")
    for name, tha, thr, body in glasses:
        for vol_mm3 in (0.01, 0.1, 1.0, 5.0):
            vol = vol_mm3 * 1e-9
            r, h = patch(vol, thr)
            f = hold(r, tha, thr)
            print(f"  {name:18s} {vol_mm3:5.2f} mm3: r {r * 1e3:4.2f} h {h * 1e3:4.2f} mm, held by {f * 1e6:6.1f} uN; goes at "
                  f"{edge_on(vol, tha, thr):5.1f} / {edge_on(vol, tha, thr, layer=False):5.1f} / {edge_on(vol, tha, thr, cd=0.36, layer=False):5.1f} m/s; "
                  f"{body * f / (RHO_W * vol) / G:6.1f} g")
        v = (2 * K_RET * GAMMA * (math.cos(thr) - math.cos(tha)) / (RHO_W * G * cap_shape(thr) ** (1 / 3))) ** 1.5
        print(f"  {name:18s} gravity alone slides a drop over {v * body ** 1.5 * 1e9:5.1f} mm3 down a vertical glass "
              f"({v * 1e9:5.1f} on the whole retention)")

    print("== 1.5: the source's tilt test: the tilt at which the law (k 1) lets a 10 uL drop go, against the measured sliding angle")
    for months, static, measured in ((0, 106.0, "12 +- 2"), (1, 96.0, "19 +- 8")):
        tha, thr = coating_angles(months / 3)
        r_static = (10e-9 / cap_shape(math.radians(static))) ** (1 / 3)   # the drop as the source set it, at its static angle
        r_rest = patch(10e-9, thr)[0]                                     # as the model rests it, at the receding angle
        weight = RHO_W * 10e-9 * G
        tilt = lambda r: math.degrees(math.asin(min(1.0, hold(r, tha, thr) / weight)))
        k_fit = weight * math.sin(math.radians(float(measured.split()[0]))) / hold(r_static, tha, thr)
        body = coating_body(months / 3)
        share = lambda r: math.degrees(math.asin(min(1.0, body * hold(r, tha, thr) / weight)))
        print(f"  {months} months under water: the law {tilt(r_static):4.1f} deg (at its static angle) or {tilt(r_rest):4.1f} deg (at rest at the "
              f"receding angle), measured {measured} deg: a retention factor of {k_fit:.2f} would give the measured; "
              f"times the wind's 1.75 (White and Schmucker) {k_fit * 1.75:.2f}")
        print(f"    the model's share {body:.2f} (w24 1.6): {share(r_static):5.2f} deg at its static angle, {share(r_rest):5.2f} deg at rest at the "
              f"receding angle")

    # The source's other states with a sliding angle (tables 2 and 6): static, advancing, receding, sliding, deg.
    states = (("grafted 5 d", 107, 109, 99, 7), ("10 d", 108, 109, 97, 11), ("30 d", 107, 110, 92, 18), ("at 10 C", 106, 109, 93, 22),
              ("at 100 C", 105, 108, 95, 13), ("in dry air", 106, 109, 100, 11), ("at 90 % humidity", 106, 108, 94, 11),
              ("1 h in water", 107, 109, 99, 11), ("24 h in water", 105, 109, 97, 12), ("1 h in acid", 101, 104, 88, 40))
    fits = []
    for name, static, adv, rec, slid in states:
        r = (10e-9 / cap_shape(math.radians(static))) ** (1 / 3)
        fits.append((name, RHO_W * 10e-9 * G * math.sin(math.radians(slid)) / hold(r, math.radians(adv), math.radians(rec))))
    print("  the factor that would give each of the source's other sliding angles: " + ", ".join(f"{n} {k:.2f}" for n, k in fits))

    print("== 1.5: the spec's scenario: the forces on a drop against its adhesion, by glass (the model's law, written again)")
    drops = ((1.0, 1.2e-3, 1.2e-3), (0.3, -2.2e-3, 2.2e-3), (0.05, 3.0e-3, 2.0e-3))   # the test's two, and a smaller one
    for case, speed, pitch in (("hover, 3 m/s headwind", 3.0, 0.0), ("14 m/s pitched 20", 14.0, 20.0), ("25 m/s pitched 30", 25.0, 30.0)):
        un, ut = speed * math.cos(math.radians(pitch)), speed * math.sin(math.radians(pitch))
        k = 2 / math.pi * un / A_BARREL
        layer = min(math.sqrt(NU_A / k) / HOMANN, math.sqrt(NU_A * A_BARREL / ut) / BLASIUS if ut > 0 else math.inf)
        grav = (0.0, -G * math.cos(math.radians(pitch)), G * math.sin(math.radians(pitch)))
        for name, tha, thr, body in (glasses[0], glasses[1], glasses[3], glasses[4], glasses[7]):
            row = []
            for vol_mm3, x, y in drops:
                vol = vol_mm3 * 1e-9
                r, h = patch(vol, thr)
                n = (x / R_CURV, y / R_CURV, math.sqrt(R_CURV ** 2 - x * x - y * y) / R_CURV)
                fn = sum(grav[i] * n[i] for i in range(3))
                ft = [grav[i] - n[i] * fn for i in range(3)]
                stag = 2 / math.pi * un / math.sqrt(A_BARREL ** 2 - x * x - y * y)
                ue = [stag * x, -ut + stag * y, 0.0]
                dot = sum(ue[i] * n[i] for i in range(3))
                ue = [ue[i] - n[i] * dot for i in range(3)]
                wind = math.sqrt(sum(c * c for c in ue))
                xi = h / layer
                share = xi * xi / 3 if xi <= 1 else 1 - 2 / (3 * xi)
                drag = 0.5 * RHO_A * CD * frontal(r, thr) * share * wind
                push = math.sqrt(sum((RHO_W * vol * ft[i] + drag * ue[i]) ** 2 for i in range(3)))
                held = math.sqrt(sum((RHO_W * vol * ft[i] / body + drag * ue[i]) ** 2 for i in range(3)))   # each force over its own hold, summed as vectors (w24 1.6, assumed)
                row.append(f"{vol_mm3} mm3 {push * 1e6:6.1f} uN of {hold(r, tha, thr) * 1e6:6.1f} ({held / hold(r, tha, thr):4.2f})")
            print(f"  {case:22s} {name:18s} " + ";  ".join(row))

    print("== 1.5: drying in still air at 90 %: a drop's life from its patch radius, and from its water, by glass (Hu and Larson at the "
          "receding angle); Popov's exact form against Hu and Larson's fit")
    dc = saturation(T_AIR) * (1 - HUMIDITY)
    for name, tha, thr, _ in (glasses[0], glasses[1], glasses[4], glasses[7]):
        nu = math.pi * (1.30 + 0.27 * thr * thr)
        by_radius = "  ".join(f"r {r_mm} mm {3 * cap_shape(thr) * RHO_W * ((r_mm * 1e-3) ** 2 - 25e-6 ** 2) / (2 * nu * D_V * dc):7.1f} s" for r_mm in (0.1, 0.3))
        by_water = "  ".join(f"{v} mm3 {3 * cap_shape(thr) * RHO_W * ((v * 1e-9 / cap_shape(thr)) ** (2 / 3) - 25e-6 ** 2) / (2 * nu * D_V * dc):7.1f} s"
                             for v in (0.001, 0.01, 0.1))
        print(f"  {name:18s} {by_radius};  {by_water}")
    for deg in (20, 60, 90, 97, 109):
        th = math.radians(deg)
        print(f"  at {deg:3d} deg: Popov {popov(th):.4f}, Hu and Larson {1.30 + 0.27 * th * th:.4f} ({((1.30 + 0.27 * th * th) / popov(th) - 1) * 100:+.1f} %)")

    print("== 1.5, left out: a bead taller than the air's sublayer at 15 m/s (edge-on): Stone's wet disc against a sphere's cap in the stream")
    tha, thr = coating_angles(0)
    for vol_mm3 in (0.01, 0.1, 1.0):
        r, h = patch(vol_mm3 * 1e-9, thr)
        u = 15.0
        layer = math.sqrt(NU_A * A_BARREL / u) / BLASIUS
        stone = nusselt(u / layer * r * r / D_V, thr)
        d = 2 * r / math.sin(thr)
        sherwood = 2 + 0.552 * math.sqrt(u * d / NU_A) * (NU_A / D_V) ** (1 / 3)   # Frossling's sphere
        area = 2 * math.pi * (d / 2) * h                                       # the cap's surface
        sphere = sherwood / d * area / r                                       # as Q / (D dc r)
        print(f"  {vol_mm3:4.2f} mm3: h {h * 1e3:4.2f} mm over a layer of {layer * 1e3:4.2f} mm; Stone {stone:5.1f}, a sphere's cap {sphere:5.1f} "
              f"({sphere / stone:3.1f} times)")

    print("== 1.5: the draw: draws 0 and 1 of \"lens.glass\" (coated under the share; the wear), by seed")
    for seed in (0x450F, 3, 5):
        c, w = glass_draw(seed)
        print(f"  seed {seed:#x}: {c!r} {'coated, wear ' + repr(w) if c < COATED_SHARE else 'bare glass'}")
    drawn = [glass_draw(seed) for seed in range(1, 4001)]
    wears = [w for c, w in drawn if c < COATED_SHARE]
    print(f"  seeds 1-4000: {len(wears) / 4000:.4f} coated, their mean wear {sum(wears) / len(wears):.4f}; "
          f"receding over 90 deg in {sum(1 for w in wears if coating_angles(w)[1] > math.pi / 2) / 4000 * 100:.1f} % of all flights, "
          f"over 49 deg in {sum(1 for w in wears if math.degrees(coating_angles(w)[1]) > 49) / 4000 * 100:.1f} %")


def film():
    """w24-flight-fixes 1.4 (D-148): a gathering sheet's water runs as a film at its depth-mean speed rho f h^2 / (3 mu) plus
    tau h / (2 mu) under the air's shear, h the patch's mean thickness at the field's start (assumed: the slow end; a
    paraboloid of the same volume moves its water twice as fast, the "cap's flux" below), its downstream line holding: the
    centre moves by min(the film's run in the field, the radius the receding line gave up). A patch past the glass's edge
    after its run is cut by the lamella's two circles (overlap), the rest going to the barrel. The lens is vertical unless
    said (the film along its vertical meridian, g and an edge-on stream down the glass both at 1 - y^2/R_c^2 in the glass's
    plane), the air saturated (nothing dries) and still unless a shear is named: tau = mu_air u / delta over Blasius's
    sublayer delta = sqrt(nu R_barrel / u) / 0.332."""
    dt = 0.02
    u_rec = TH_R ** 3 / (9 * ELL) * GAMMA / MU_W

    def speed(h, g=G):
        return RHO_W * g * h * h / (3 * MU_W)

    def strike(d, v, off=0.0):
        """What an impact off m under the axis leaves: the sheet's centre (y, m), patch radius and water."""
        vol = math.pi / 6 * d ** 3
        rm = max(laan_radius(d, v), (vol / cap_shape(TH_A)) ** (1 / 3))
        kept = vol * (1 - ejected(splash_beta(d, v)))
        area, along = overlap(off, rm)
        return -off * along, math.sqrt(area / math.pi), kept * area / (math.pi * rm * rm)

    def settle(y, r, vol, g=G, most=100, tau=0.0, flux=1.0):
        """Field by field until the patch is its cap: the end (y, r, vol), the water shed, the first field whose downstream
        line held (0: none), and the film's speed in each gathering field (m/s). tau: an edge-on stream's shear down the
        glass, Pa; flux: the film's speed over the mean thickness's (2: a paraboloid's)."""
        shed, held, runs = 0.0, 0, []
        for k in range(1, most + 1):
            rest = (vol / cap_shape(TH_R)) ** (1 / 3)
            if not r > rest:
                break
            before = r
            x = slope(vol, before) / math.tan(TH_R / 2)
            r = max(rest, before - u_rec * (1 - x ** 3) * dt)
            h = vol / (math.pi * before * before)
            run = (flux * speed(h, g) + tau * h / (2 * MU_W)) * (1 - y * y / (R_CURV * R_CURV))
            runs.append(run)
            if run * dt >= before - r and held == 0:
                held = k
            y -= min(run * dt, before - r)
            if abs(y) + r > A_CLEAR + 1e-9:
                area, along = overlap(abs(y), r)
                kept = vol * area / (math.pi * r * r)
                shed += vol - kept
                vol, y, r = kept, y * along, math.sqrt(area / math.pi)
        return y, r, vol, shed, held, runs

    print(f"== w24 1.4: a gathering sheet runs as a film; the receding line at up to {u_rec * 1e3:.1f} mm/s "
          f"({u_rec * dt * 1e3:.3f} mm a field)")
    print("  the film on vertical glass: " + "  ".join(f"{h_um} um {speed(h_um * 1e-6) * 1e3:5.2f} mm/s" for h_um in (10, 20, 30, 50, 100)))
    r1, _ = cap(1e-9)
    print(f"  a 1 mm3 cap at rest: r {r1 * 1e3:.3f} mm, mean thickness {1e-9 / (math.pi * r1 * r1) * 1e6:.0f} um, "
          f"its film {speed(1e-9 / (math.pi * r1 * r1)) * 1e3:.1f} mm/s (a drying drop's lower line holds)")

    print("== a sheet over the whole glass on a vertical lens: where its low line ends and its drop rests (a lens facing up: on the axis)")
    for label, (y0, r0, vol) in (("0.50 mm3", (0.0, A_CLEAR, 0.5e-9)),
                                 ("2.5 mm at 15 m/s", strike(2.5e-3, 15)),
                                 ("2.5 mm at 8 m/s", strike(2.5e-3, 8)),
                                 ("4.06 mm3", (0.0, A_CLEAR, 4.06e-9)),
                                 ("5.00 mm3", (0.0, A_CLEAR, 5.0e-9))):
        y, r, v, shed, held, runs = settle(y0, r0, vol)
        yu, _, _, _, _, up = settle(y0, r0, vol, g=0.0)
        print(f"  {label:16s} {vol * 1e9:5.2f} mm3 over r {r0 * 1e3:4.2f} mm ({vol / (math.pi * r0 * r0) * 1e6:4.1f} um): "
              f"rests at y {y * 1e3:6.3f} mm, r {r * 1e3:5.3f} mm, low line {(y - r) * 1e3:6.3f} mm "
              f"(held from field {held} of {len(runs)}), shed {shed / vol * 100:4.1f} %; "
              f"facing up y {yu * 1e3:6.3f} mm in {len(up)} fields")
        print("    the film a field (mm/s): " + " ".join(f"{u * 1e3:.1f}" for u in runs))

    print("== the same floods in forward flight: a stream edge-on down the glass (the nose-down camera's air), and the cap's flux")
    mu_air = NU_A * RHO_A
    for tau in (0.5, 1.0):
        u = (tau * math.sqrt(NU_A * A_BARREL) / (BLASIUS * mu_air)) ** (2 / 3)
        print(f"  {tau} Pa: {u:5.2f} m/s along the glass over a sublayer of {math.sqrt(NU_A * A_BARREL / u) / BLASIUS * 1e6:4.0f} um")
    for label, (y0, r0, vol) in (("2.5 mm at 15 m/s", strike(2.5e-3, 15)),
                                 ("2.5 mm at 8 m/s", strike(2.5e-3, 8)),
                                 ("4.06 mm3", (0.0, A_CLEAR, 4.06e-9))):
        cases = [("still", 0.0, 1.0), ("0.25 Pa", 0.25, 1.0), ("0.5 Pa", 0.5, 1.0), ("1 Pa", 1.0, 1.0), ("cap's flux", 0.0, 2.0)]
        print(f"  {label:16s} {vol * 1e9:5.2f} mm3: " + "; ".join(
            f"{name} y {e[0] * 1e3:6.3f} low line {(e[0] - e[1]) * 1e3:6.3f} mm" + (f" shed {e[3] / vol * 100:.2f} %" if e[3] > 0 else "")
            for name, tau, flux in cases for e in [settle(y0, r0, vol, tau=tau, flux=flux)]))

    print("== a 1 mm raindrop on the axis of a vertical lens: how far its drop rests under where it landed")
    for v in (3, 5, 10, 15):
        y0, r0, vol = strike(1e-3, v)
        y, r, v_end, shed, held, runs = settle(y0, r0, vol)
        print(f"  at {v:2d} m/s: sheet r {r0 * 1e3:6.4f} mm ({vol / (math.pi * r0 * r0) * 1e6:4.1f} um, {vol * 1e9:5.3f} mm3), "
              f"drop r {r * 1e3:6.4f} mm at y {y * 1e3:6.3f} mm in {len(runs)} fields (held from field {held}); "
              f"the sheet's radius fell {(r0 - r) * 1e3:5.3f} mm")

    print("== 1 mm at 15 m/s, 3.5 mm under the axis of a vertical lens: the patch past the glass's edge gives its share to the barrel")
    y0, r0, vol = strike(1e-3, 15, 3.5e-3)
    print(f"  the sheet: y {y0 * 1e3:6.3f} mm, r {r0 * 1e3:5.3f} mm, reach {(abs(y0) + r0) * 1e3:5.3f} mm, {vol * 1e9:5.3f} mm3")
    y, r, v_end, shed, held, runs = settle(y0, r0, vol, most=1)
    print(f"  field 1: y {y * 1e3:6.3f} mm, r {r * 1e3:5.3f} mm, shed {shed / vol * 100:4.2f} %")
    y, r, v_end, shed, held, runs = settle(y0, r0, vol)
    print(f"  at rest: y {y * 1e3:6.3f} mm, r {r * 1e3:5.3f} mm, low line {(y - r) * 1e3:6.3f} mm, {v_end * 1e9:5.3f} mm3, "
          f"shed {shed / vol * 100:4.2f} % in {len(runs)} fields")


def main():
    print("== the spectrum: Marshall-Palmer's slope, the intercept that carries the rate (vs 8000 m^-3 mm^-1)")
    for rate in (2.5, 5, 10, 25, 50):
        bins, n0 = spectrum(rate)
        print(f"  R {rate:5.1f} mm/h: N0 {n0:7.0f}  drops/m3 {sum(b[0] for b in bins):6.0f}")

    print("== drops reaching the dome (no shelter), R 5 mm/h; drops/s, mm3/s")
    cases = {
        "hover, calm, level": ((0, 0, 0), 0.0),
        "hover, 5 m/s wind into the lens": ((0, 0, -5.0), 0.0),
        "hover, 5 m/s wind from behind": ((0, 0, 5.0), 0.0),
        "forward 20 m/s, pitched 25 deg": (rot_x((0, 0, -20.0), -math.radians(25)), math.radians(25)),
        "forward 20 m/s, level lens": ((0, 0, -20.0), 0.0),
    }
    for name, (air, pitch) in cases.items():
        c, w = arrivals(5, air, pitch)
        print(f"  {name:34s} {c:6.3f} /s  {w * 1e9:7.4f} mm3/s")
    # the flat-lens ratio the spec's first scenario names: hover in a 5 m/s headwind vs 20 m/s forward, same (level) lens
    bins, _ = spectrum(5)
    flat_h = sum(b[0] * 5.0 for b in bins)
    flat_f = sum(b[0] * 20.0 for b in bins)
    print(f"  flat lens, level: forward 20 / headwind 5 = {flat_f / flat_h:.3f} (the normal components' ratio)")

    print("== an impact: splashed share, deposit, spread radius")
    for d_mm, un in ((0.3, 5), (1.0, 5), (1.5, 18), (2.5, 18), (1.0, 2)):
        d = d_mm * 1e-3
        we = RHO_W * d * un * un / GAMMA
        re = RHO_W * un * d / MU_W
        p = we * re ** -0.4
        beta = re ** 0.2 * math.sqrt(p) / (LAAN_A + math.sqrt(p))
        vol = math.pi / 6 * d ** 3 * (1 - we / (we + SPLASH_WE))
        r, h = cap(vol)
        print(f"  D {d_mm} mm at {un} m/s: We {we:7.0f} splashed {we / (we + SPLASH_WE) * 100:5.2f} %  spread radius "
              f"{beta * d_mm / 2:5.2f} mm  rests r {r * 1e3:5.2f} mm h {h * 1e3:5.3f} mm")

    print("== a drop at the receding angle: retention against gravity (lens vertical) and the air at the lens's centre")
    for vol_mm3 in (0.01, 0.1, 1, 3, 10, 30):
        vol = vol_mm3 * 1e-9
        r, h = cap(vol)
        fr = retention(r)
        fg = RHO_W * vol * G
        a = frontal(r)
        # the air sweeping the lens's centre in forward flight: u_t 20 sin 25, u_n 20 cos 25
        un, ut = 20 * math.cos(math.radians(25)), 20 * math.sin(math.radians(25))
        fa = 0.5 * RHO_A * CD * a * ut * ut * bl_share(h, un, ut)
        # the edge-on speed that moves it alone (no gravity): F_ret = 1/2 rho Cd A u^2 share, share ~1 for h >> delta
        uc = math.sqrt(fr / (0.5 * RHO_A * CD * a))
        print(f"  V {vol_mm3:5.2f} mm3: r {r * 1e3:5.2f} mm  F_ret {fr * 1e6:6.1f} uN  weight {fg * 1e6:6.2f} uN  "
              f"air at 20 m/s {fa * 1e6:6.1f} uN  edge-on speed to move it {uc:5.1f} m/s")
    # the largest drop gravity alone holds on a vertical lens: rho V g = F_ret
    lo, hi = 1e-12, 1e-6
    for _ in range(200):
        mid = math.sqrt(lo * hi)
        if RHO_W * mid * G > retention(cap(mid)[0]):
            hi = mid
        else:
            lo = mid
    print(f"  gravity alone slides a drop over {lo * 1e9:.1f} mm3 (r {cap(lo)[0] * 1e3:.2f} mm) down a vertical lens")
    print(f"  We_h,crit check (drop inside a linear boundary layer): 9 k dcos = {9 * K_RET * (math.cos(TH_R) - math.cos(TH_A)):.2f}"
          f" here; anodised aluminium's dcos 0.8-0.9 gives {9 * 0.8:.1f}-{9 * 0.9:.1f} against the published 7.5 +- 0.5")

    print("== sliding: the speed for an excess force, the trail's onset and film")
    ca_star = TH_R ** 3 / (9 * ELL)
    print(f"  Ca* (Cox-Voinov's receding angle at 0) {ca_star:.2e}: {ca_star * GAMMA / MU_W * 100:.2f} cm/s")
    for vol_mm3, excess_un in ((3, 20), (3, 60), (10, 100)):
        vol = vol_mm3 * 1e-9
        r, h = cap(vol)
        u = SLOPE * excess_un * 1e-6 / (MU_W * vol ** (1 / 3))
        ca = MU_W * u / GAMMA
        film = LLD * h * ca ** (2 / 3) if ca > ca_star else 0
        print(f"  V {vol_mm3} mm3, excess {excess_un} uN: {u * 100:6.1f} cm/s  Ca {ca:.2e}  trail film {film * 1e6:5.2f} um "
              f"(lost {film * 2 * r * A_CLEAR / vol * 100:4.1f} % over the clear radius)")

    print("== evaporation, left out: a 10 um film's life at 95 % humidity (Sibulkin's stagnation mass transfer)")
    d_v, rho_sat, rh = 2.5e-5, 12.8e-3, 0.95     # vapour diffusivity m2/s, saturated vapour kg/m3 at 15 C (published); humidity (assumed)
    for un in (18.0, 5.0):
        k = 2 / math.pi * un / A_BARREL
        h_m = 0.763 * (NU_A / d_v) ** 0.4 * d_v * math.sqrt(k / NU_A)
        life = RHO_W * 10e-6 / (h_m * rho_sat * (1 - rh))
        print(f"  {un:4.1f} m/s onto the lens: h_m {h_m:.3f} m/s, life {life:5.0f} s")

    print("== a prop disk's share of the drops crossing it, at 0.75 R")
    props = DRONE["props"]
    blade = props["blade"]
    st = blade["stations_r_over_r"]["value"]
    i = min(range(len(st)), key=lambda j: abs(st[j] - 0.75))
    radius = props["diameter_m"]["value"] / 2
    c, t, beta = blade["chord_m"]["value"][i], blade["thickness_m"]["value"][i], blade["section_angle_rad"]["value"][i]
    nb = props["blades"]["value"]
    r = st[i] * radius
    kt = props["k_t_n_per_rad2_s2"]["value"]
    omega = math.sqrt(4.8 * G / 4 / kt)
    for w in (1, 5, 10, 20):
        p = min(1.0, nb / (2 * math.pi) * (c / r + omega * (c * math.sin(beta) + t) / w))
        print(f"  hover {omega * 60 / (2 * math.pi):5.0f} rpm, drops crossing at {w:2d} m/s: {p * 100:5.1f} % hit a blade")


if __name__ == "__main__":
    main()
    storm()
    coating()
    film()
