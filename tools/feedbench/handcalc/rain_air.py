"""Hand numbers for w23-storm-and-rain design.md section 3 (task 1.3): rain in the air. A drop's mean radiance from the
light it refracts and reflects (Garg and Nayar 2007, eq. 5-14, averaged over its disc), the camera's exposure under a rain
cloud by the sun's height (Janiczek and DeYoung 1987; Kasten and Czeplak 1980; ISO 2720), the rain's spectrum in the lens's
bins, how far a drop of each size shows over the feed's grain, how many are drawn, and what the cut leaves out. Independent
arithmetic: nothing here is read from the C#."""
import math

N_W = 4.0 / 3.0            # water's index (WetOptics.WaterIndex, published)
GRAIN = 0.011              # the feed's grain sigma, code values 0-1 (Shaders/Feed.shader GRAIN, gd:76)
F_HALF = 1.005             # the pinhole's focal length, half-widths (FeedSettings.focalHalfWidths)
ASPECT = 16.0 / 9.0
LINES = 286.0              # the feed's field lines (FiberCoverage.FeedLines)
K1 = 0.33                  # the lens's k1 (FeedSettings.k1)
SHUTTER_MARGIN_DEG = 4.0   # FeedSettings.shutterMarginDeg
PUPIL = 2.1e-3 / 2.0       # the entrance pupil's diameter, m: f / N (LensMap.FocalLengthM / FNumber)
LINE_S = 64e-6             # PAL's line (RollingShutter.LineUs)
FIELD_ROWS = 287
BLANKING = 25

# The lens's bins (LensWater._edges, mm) and RainPreset's fall speed (Atlas et al. 1973).
EDGES = [0.1, 0.2, 0.3, 0.5, 0.7, 1.0, 1.3, 1.7, 2.2, 2.8, 3.5, 4.5, 6.0]
FALL_A, FALL_B, FALL_C = 9.65, 10.3, 0.6
DROP_SCALE, DROP_EXPONENT = 0.895, 0.21


def fresnel(x, n):
    """Unpolarised reflectance at sin^2(incidence) = x into relative index n (WetOptics.Reflectance)."""
    if x >= n * n:
        return 1.0
    ci, ct = math.sqrt(1.0 - x), math.sqrt(1.0 - x / (n * n))
    rs, rp = (ci - n * ct) / (ci + n * ct), (n * ci - ct) / (n * ci + ct)
    return 0.5 * (rs * rs + rp * rp)


def drop_optics(steps=20000, orders=60):
    """The disc-mean of Garg and Nayar's eq. 14 as a zonal kernel about the line of sight: its Legendre factors k0, k1, k2
    (k0 = 1: a drop in a uniform sky is as bright as the sky), and the refracted share alone by area and by radius."""
    k = [0.0, 0.0, 0.0]
    refr_area = refr_radius = refl = 0.0
    for i in range(steps):
        x = (i + 0.5) / steps                       # sin^2(theta_i), uniform over the disc's area
        ti, tt = math.asin(math.sqrt(x)), math.asin(math.sqrt(x) / N_W)
        r = fresnel(x, N_W)
        terms = [((1 - r) ** 2, 2 * (ti - tt)), (r, math.pi - 2 * ti)]
        for n in range(1, orders + 1):
            terms.append((r ** n * (1 - r) ** 2, 2 * (ti - tt) + n * (math.pi - 2 * tt)))
        for w, dev in terms:
            c = math.cos(dev)
            k[0] += w / steps
            k[1] += w * c / steps
            k[2] += w * (1.5 * c * c - 0.5) / steps
        refr_area += (1 - r) ** 2 / steps
        refl += r / steps
        rho = (i + 0.5) / steps                     # the radius, uniform (the profile across the drop's image)
        refr_radius += (1 - fresnel(rho * rho, N_W)) ** 2 / steps
    fov = 2 * 2 * (math.pi / 2 - math.asin(1.0 / N_W))
    return k, refr_area, refr_radius, refl, math.degrees(fov)


def sun_and_sky_lux(altitude_deg):
    """Janiczek and DeYoung 1987 (USNO Circular 171), the sun's and the clear sky's illuminance on the ground, lux."""
    x = 753.66156
    h = math.radians(altitude_deg)
    u = math.sin(h)
    s = math.asin(x * math.cos(h) / (x + 1.0))
    m = x * (math.cos(s) - u) + math.cos(s)
    return 133775.0 * (math.exp(-0.21 * m) * u + 0.0289 * math.exp(-0.042 * m) * (1.0 + (altitude_deg + 90.0) * u / 57.29577951))


RAIN_CLOUD = 0.16          # Kasten and Czeplak 1980: nimbostratus overcast over clear, global irradiance
METER_K, METER_C = 12.5, 250.0   # ISO 2720: reflected- and incident-light meter constants
F_NUMBER, ISO = 2.0, 100.0       # RollingShutter.FNumber, Sensitivity


def exposure_s(altitude_deg):
    lum = RAIN_CLOUD * sun_and_sky_lux(altitude_deg) * METER_K / METER_C
    t = METER_K * F_NUMBER ** 2 / (lum * ISO)
    return lum, min(0.02, max(1e-5, t))


def fall(d_mm):
    return FALL_A - FALL_B * math.exp(-FALL_C * d_mm)


def bins(rate):
    """The lens's bins at a rate (LensWater's constructor): number density per m3, fall speed of the geometric mid, and the
    means of D^2 and D^4 (mm) over the bin's truncated exponential."""
    lam = 3.67 / (DROP_SCALE * rate ** DROP_EXPONENT)
    out, carried = [], 0.0
    for b in range(len(EDGES) - 1):
        d0, d1 = EDGES[b], EDGES[b + 1]
        n = (math.exp(-lam * d0) - math.exp(-lam * d1)) / lam
        m2 = m3 = m4 = 0.0
        steps = 400
        for i in range(steps):
            d = d0 + (d1 - d0) * (i + 0.5) / steps
            w = math.exp(-lam * d) * (d1 - d0) / steps
            m2 += w * d * d
            m3 += w * d ** 3
            m4 += w * d ** 4
        v = fall(math.sqrt(d0 * d1))
        carried += n * v * math.pi / 6 * (m3 / n) * 1e-9
        out.append([d0, d1, n, v, m2 / n, m4 / n])
    n0 = rate / 3.6e6 / carried
    for row in out:
        row[2] *= n0
    return lam, n0, out


LINE_RAD = 2.0 / (ASPECT * LINES) / F_HALF   # a field line's angle at the picture's centre
SIGMA_FEED = LINE_RAD / math.sqrt(6.0)       # a tent of that radius, its standard deviation per axis


def sigma2(d_mm, z):
    a = 0.5e-3 * d_mm
    return a * a / 4 + (PUPIL / 4) ** 2 + (SIGMA_FEED * z) ** 2


def peak(d_mm, z, w, t):
    """The greatest share of a feed sample a drop takes: its Gaussian's peak a^2 / (2 sigma^2) times the share of the
    exposure it spends there, (sqrt(pi)/2) erf(X) / X with X = w T / (2 sqrt(2) sigma)."""
    a = 0.5e-3 * d_mm
    s2 = sigma2(d_mm, z)
    x = w * t / (2 * math.sqrt(2 * s2))
    time = 1.0 if x < 1e-6 else math.sqrt(math.pi) / 2 * math.erf(x) / x
    return a * a / (2 * s2) * time


def reach(d_mm, w, t, eps=GRAIN):
    """The distance at which the peak falls to eps, m (0 when it never reaches it)."""
    lo, hi = 0.0, 200.0
    if peak(d_mm, 1e-3, w, t) < eps:
        return 0.0
    for _ in range(80):
        mid = 0.5 * (lo + hi)
        if peak(d_mm, mid, w, t) >= eps:
            lo = mid
        else:
            hi = mid
    return lo


def main():
    k, refr_area, refr_radius, refl, fov = drop_optics()
    print("1. A drop's light (Garg and Nayar 2007, eq. 5-14, n = 4/3)")
    print(f"   field of view of the refracted light {fov:.1f} deg (they print 165)")
    print(f"   refracted share (1-k)^2: {refr_area:.4f} by area, {refr_radius:.4f} across the radius (they print 94 %); reflected {refl:.4f}")
    print(f"   zonal factors about the line of sight: k0 {k[0]:.5f}, k1 {k[1]:.4f}, k2 {k[2]:.4f}")
    print(f"   on Unity's ambient probe (irradiance over pi: bands 1, 2/3, 1/4): gains {k[0]:.4f}, {1.5 * k[1]:.4f}, {4 * k[2]:.4f}")

    print("\n2. The exposure under a rain cloud (0.16 of the clear sky; L = E K/C; t = K N^2 / (L S), 1/100000 to 1/50 s)")
    print("   sun    clear lux   rain lux   cd/m2    exposure")
    for alt in (60, 45, 30, 20, 10, 5.3, 3, 0, -3, -6):
        lum, t = exposure_s(alt)
        print(f"   {alt:5.1f}  {sun_and_sky_lux(alt):9.0f}  {RAIN_CLOUD * sun_and_sky_lux(alt):9.0f}  {lum:7.1f}  {t * 1e3:7.3f} ms")
    lo, hi = 0.0, 20.0
    for _ in range(60):
        mid = 0.5 * (lo + hi)
        if exposure_s(mid)[1] >= 0.02:
            lo = mid
        else:
            hi = mid
    print(f"   the shutter reaches 1/50 s with the sun {lo:.2f} deg up")

    print(f"\n3. The feed's sample: a field line {LINE_RAD * 1e3:.3f} mrad at the centre, sigma {SIGMA_FEED * 1e3:.3f} mrad; pupil {PUPIL * 1e3:.2f} mm")
    scan = LINE_RAD / LINE_S
    print(f"   the read sweeps {scan:.1f} rad/s down the picture; a drop falling 6.5 m/s at 0.3 m moves {6.5 / 0.3:.1f} rad/s: "
          f"its streak is 1/(1 - {6.5 / 0.3 / scan:.3f}) = {1 / (1 - 6.5 / 0.3 / scan):.2f} times as long")
    for d in (0.5, 1.0, 2.0, 3.0, 6.0):
        print(f"   D {d:.1f} mm, still against the camera: shows to {reach(d, 0.0, 0.0):6.2f} m (the far law D / (2 sigma sqrt(2 eps)) = {0.5e-3 * d / (SIGMA_FEED * math.sqrt(2 * GRAIN)):6.2f} m)")

    t_day = exposure_s(45)[1]
    t_low = exposure_s(10)[1]
    t_dusk = exposure_s(0)[1]
    print(f"\n4. Streaks: a 2 mm drop (fall {fall(2.0):.2f} m/s), across the line of sight")
    for name, t in (("day, sun 45", t_day), ("sun 10", t_low), ("dusk, sun 0", t_dusk)):
        for speed in (0.0, 10.0, 20.0):
            # 45 degrees off the nose: the flight's speed adds its sine across the line of sight.
            w = math.sqrt(fall(2.0) ** 2 + (speed * math.sin(math.radians(45))) ** 2)
            print(f"   {name:12s} {speed:4.0f} m/s: {w:5.1f} m/s across, path {w * t * 1e3:7.1f} mm in {t * 1e3:6.3f} ms; "
                  f"peak at 1 m {peak(2.0, 1.0, w, t):.4f}, at 0.3 m {peak(2.0, 0.3, w, t):.4f}; shows to {reach(2.0, w, t):5.2f} m")

    hfov = (1.0 + K1 * (1.0 + 1.0 / ASPECT ** 2) + F_HALF * math.tan(math.radians(SHUTTER_MARGIN_DEG))) / F_HALF
    frustum = 4.0 * hfov * (hfov / ASPECT) / 3.0     # the render's volume per z^3
    print(f"\n5. The drops drawn (the render's frustum {frustum:.3f} z^3 m3; the window's half side 0.864 z + 0.5 m)")
    for rate in (2.5, 6.25, 10.0, 30.0, 50.0):
        lam, n0, table = bins(rate)
        beta = sum(n * math.pi / 4 * m2 * 1e-6 for _, _, n, _, m2, _ in table)
        drawn = seen = seen_low = 0.0
        left = double = 0.0
        for d0, d1, n, v, m2, m4 in table:
            z = reach(d1, 0.0, 0.0)
            side = 2 * (0.864 * z + 0.5)
            drawn += n * side ** 3
            mid = math.sqrt(d0 * d1)
            zm = reach(mid, v, t_day)
            seen += n * frustum * zm ** 3
            seen_low += n * frustum * reach(mid, v, t_dusk) ** 3
            # The drops past the cut, still against the camera: n pi a^4 / (4 sigma_feed^2 z) of variance at full contrast.
            zc = reach(mid, 0.0, 0.0)
            left += n * math.pi * (m4 / 16.0 * 1e-12) / (4 * SIGMA_FEED ** 2 * zc)
            double += n * math.pi / 4 * m2 * 1e-6 * z
        print(f"   {rate:5.2f} mm/h: slope {lam:.3f}/mm, N0 {n0:.0f}, beta {beta * 1e3:.3f}/km; {drawn:8.0f} drops in the windows, "
              f"{seen:7.0f} over the grain in the render by day (hover), {seen_low:6.0f} at dusk; "
              f"left out: sigma {math.sqrt(left):.4f} (grain {GRAIN}); the extinction counted twice: {double:.4f} of optical depth")
    lam, n0, table = bins(30.0)
    print("   30 mm/h by bin: D mm, drops/m3, fall m/s, reach of the upper edge m, window side m, drops")
    for d0, d1, n, v, m2, m4 in table:
        z = reach(d1, 0.0, 0.0)
        side = 2 * (0.864 * z + 0.5)
        print(f"   {d0:.1f}-{d1:.1f}  {n:8.2f}  {v:5.2f}  {z:6.2f}  {side:6.2f}  {n * side ** 3:8.0f}")


if __name__ == "__main__":
    main()
