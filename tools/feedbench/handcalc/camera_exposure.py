"""Hand numbers for w23-storm-and-rain design.md section 3b (task 1.3b): the FPV camera's exposure and what it shows of
the rain. The Starlight sensor class's sensitivity on a reflected-light meter at unity gain, from Sony's published
sensitivity and saturation figures and the level the camera's AE holds; the shutter's end and the gain past it; the light
a rain's cloud passes by its rate (the liquid water over a rain, its optical depth, a two-stream transmittance); the
exposure by the light as drawn; what the props and the camera's turn make of it; the overcast sky in the frame the AE
meters; and the drops a field shows, by the share of a feed sample each takes. Independent arithmetic: nothing here is
read from the C# (the rain's spectrum and a drop's share of a sample are rain_air.py's, section 3's hand numbers).
Run: python tools/feedbench/handcalc/camera_exposure.py (prints every number the design quotes)."""
import math

import rain_air

METER_K, METER_C = 12.5, 250.0     # ISO 2720: the reflected- and incident-light meters' constants
METER_Q = 0.65                     # ISO 2720: the lens factor between the scene's luminance and the image's illuminance
SATURATION_SPEED = 78.0            # ISO 12232: S_sat = 78 / H_sat (lux seconds)
F_NUMBER, SENSITIVITY = 2.0, 100.0  # RollingShutter.FNumber, Sensitivity
T_MIN, T_MAX = 1e-5, 0.02          # the Ratel 2's PAL shutter, 1/100 000 to 1/50 s (published)
OLD_CLOUD = 0.16                   # task 1.3's cloud: Kasten and Czeplak 1980's nimbostratus, for every rain
PIXELS_PER_RAD = 960 * 1.005       # the feed's render at the centre (p7e-camera-feel design 5)
HOVER_RPM = 8755.0                 # the hover's rotor speed (lens-drops.md section 1)
NEAR_PLANE = 0.05 * 1.02           # task 1.3 drew no drop nearer than the render's near plane (FlightScene: 5 cm)
NEAREST = 0.01                     # RainStreaks.NearestM: nearer, a drop is the lens's own water (design 3b.8)
HALF_HEIGHT_DEG = 31.7             # the picture's half height at its middle (lens-drops.md section 8)
CRUISE_PITCH_DEG = -17.0           # the nose at 20 m/s, for the tables (assumed: 0.06 m2 of drag area on the 4.8 kg build)

# The rain's cloud (design 3b.6).
CLOUD_WATER = 180.0                # Wentz and Spencer 1998: L = 180 (1 + sqrt(H R)) g/m2, R in mm/h, H in km
RAIN_COLUMN_KM = 2.3               # the standard atmosphere's freezing level: 15 C over 6.5 K/km
DROP_RADIUS = 16e-6                # raining water clouds: an effective radius over 16 um (Roebeling and Holleman 2008)
ASYMMETRY = 0.86                   # water cloud drops in the visible
GROUND_ALBEDO = 0.13               # the look's ground (sky_model.json's ground_albedo_linear as a luminance)

# Sony's published sensitivity (mV at F5.6 over 1/30 s under a 706 cd/m2 box) and saturation (mV), with the pixel (um).
SENSORS = (("IMX385 (type 1/2, 3.75 um)", 2350.0, 1210.0, 3.75), ("IMX290/291 (type 1/2.8, 2.9 um)", 1300.0, 914.0, 2.9))


def clear_sky_lux(altitude_deg):
    """Janiczek and DeYoung 1987 (USNO Circular 171), the sun's and the clear sky's illuminance on the ground, lux."""
    x = 753.66156
    h = math.radians(altitude_deg)
    u = math.sin(h)
    s = math.asin(x * math.cos(h) / (x + 1.0))
    m = x * (math.cos(s) - u) + math.cos(s)
    return 133775.0 * (math.exp(-0.21 * m) * u + 0.0289 * math.exp(-0.042 * m) * (1.0 + (altitude_deg + 90.0) * u / 57.29577951))


def cloud(rate, altitude_deg, radius=DROP_RADIUS):
    """The liquid water over a rain (g/m2), its optical depth, and the share of the clear sky's light it passes."""
    water = CLOUD_WATER * (1.0 + math.sqrt(RAIN_COLUMN_KM * rate))
    depth = 1.5 * water * 1e-3 / (1000.0 * radius)
    loss = 4.0 + 3.0 * (1.0 - ASYMMETRY) * depth
    sun = max(0.0, math.sin(math.radians(altitude_deg)))
    through, diffuse = (2.0 + 3.0 * sun) / loss, 4.0 / loss
    return water, depth, through / (1.0 - GROUND_ALBEDO * (1.0 - diffuse))


def overcast_frame(pitch_up_deg):
    """The frame's mean luminance over the meter's surface's under the CIE overcast sky, L = Lz (1 + 2 sin e) / 3 with
    E = 7 pi Lz / 9: the sky's share of the picture at the sky's mean over its band there, the rest at the meter's surface."""
    share = min(1.0, max(0.0, 0.5 + pitch_up_deg / (2.0 * HALF_HEIGHT_DEG)))
    low, high = max(0.0, pitch_up_deg - HALF_HEIGHT_DEG), min(90.0, pitch_up_deg + HALF_HEIGHT_DEG)
    if share <= 0.0 or high <= low:
        return 1.0
    e0, e1 = math.radians(low), math.radians(high)
    sky = METER_C / METER_K * 9.0 / (7.0 * math.pi) / 3.0 * (1.0 + 2.0 * (math.cos(e0) - math.cos(e1)) / (e1 - e0))
    return 1.0 + share * (sky - 1.0)


def luminance(altitude_deg, share):
    """The scene's luminance on the meter: the cloud's share of the clear sky's light on the meter's surface, E K / C."""
    return share * clear_sky_lux(altitude_deg) * METER_K / METER_C


def exposure_s(lum, sensitivity=SENSITIVITY):
    return min(T_MAX, max(T_MIN, METER_K * F_NUMBER ** 2 / (max(lum, 1e-9) * sensitivity)))


def rain_exposure_s(rate, altitude_deg, pitch_up_deg=None):
    """Under the rain's own cloud: on the meter's surface, or in the frame of a camera at this pitch."""
    frame = 1.0 if pitch_up_deg is None else overcast_frame(pitch_up_deg)
    return exposure_s(frame * luminance(altitude_deg, cloud(rate, altitude_deg)[2]))


def rec601_linear(v):
    """The scene's linear share of white for an output level (ITU-R BT.601's transfer function, inverted)."""
    return ((v + 0.099) / 1.099) ** (1.0 / 0.45)


def bisect(test, lo, hi):
    for _ in range(80):
        mid = 0.5 * (lo + hi)
        if test(mid):
            lo = mid
        else:
            hi = mid
    return lo


def picture_rays(n=400, every=20):
    """The feed's picture as rays: p_u = p_d (1 + k1 r_d^2) over [-1, 1] x [-1/aspect, 1/aspect] half-widths, tangent =
    p_u / f. Returns the picture's area in tangent space (its frustum holds area z^3 / 3 m3 to the depth z) and sample
    rays (tangent x, tangent y, their share of that area)."""
    area, rays = 0.0, []
    for i in range(n):
        for j in range(n):
            xd = -1.0 + 2.0 * (i + 0.5) / n
            yd = (-1.0 + 2.0 * (j + 0.5) / n) / rain_air.ASPECT
            r2 = xd * xd + yd * yd
            scale = 1.0 + rain_air.K1 * r2
            cell = scale * (1.0 + 3.0 * rain_air.K1 * r2) * (2.0 / n) * (2.0 / rain_air.ASPECT / n) / rain_air.F_HALF ** 2
            area += cell
            if i % every == every // 2 and j % every == every // 2:
                rays.append((xd * scale / rain_air.F_HALF, yd * scale / rain_air.F_HALF, cell * every * every))
    return area, rays


def field(rate, exposure, speed, rays, nearest, farthest=12.0):
    """The drops a field shows from a level camera flying along its nose, between two depths: how many take at least the
    grain, 0.05 and 0.2 of a feed sample at their peak, the mean length and width (the footprint's width at half its
    height) of each group's streaks in field lines, and the drops over 1 mm within 0.1, 0.3 and 1 m."""
    _, _, table = rain_air.bins(rate)
    levels = (rain_air.GRAIN, 0.05, 0.2)
    count, length, width = [0.0] * 3, [0.0] * 3, [0.0] * 3
    near = [0.0, 0.0, 0.0]
    steps = int(math.ceil(math.log(farthest / nearest) / math.log(1.06)))
    depths = [nearest * (farthest / nearest) ** (k / steps) for k in range(steps + 1)]
    for d0, d1, density, fall, _, _ in table:
        d = math.sqrt(d0 * d1)
        for k in range(len(depths) - 1):
            z = math.sqrt(depths[k] * depths[k + 1])
            shell = (depths[k + 1] ** 3 - depths[k] ** 3) / 3.0
            for tx, ty, share in rays:
                scale = math.sqrt(1.0 + tx * tx + ty * ty)
                reach = z * scale
                # The drop against the camera, (0, -fall, -speed): its part across the ray.
                along = (-fall * ty - speed) / scale
                across = math.sqrt(max(0.0, fall * fall + speed * speed - along * along))
                peak = min(1.0, rain_air.peak(d, reach, across, exposure))
                drops = density * shell * share
                wide = 2.355 * math.sqrt(rain_air.sigma2(d, reach)) / reach / rain_air.LINE_RAD
                lines = across * exposure / reach / rain_air.LINE_RAD + wide
                for i, level in enumerate(levels):
                    if peak >= level:
                        count[i] += drops
                        length[i] += drops * lines
                        width[i] += drops * wide
                if d >= 1.0:
                    for i, limit in enumerate((0.1, 0.3, 1.0)):
                        if z <= limit:
                            near[i] += drops
    mean = lambda total: [total[i] / count[i] if count[i] > 0 else 0.0 for i in range(3)]
    return count, mean(length), near, mean(width)


def main():
    print("1. The sensor class on the meter (design 3b.3)")
    e_test = math.pi * 706.0 / (4.0 * 5.6 ** 2)
    print(f"   Sony's test: a 706 cd/m2 box through F5.6 lights the sensor with pi L / (4 N^2) = {e_test:.2f} lux; over 1/30 s {e_test / 30:.4f} lux s")
    print(f"   a K = 12.5 meter puts the frame's mean at q K / 78 = {METER_Q * METER_K / SATURATION_SPEED:.4f} of saturation")
    lo, hi = rec601_linear(0.47), rec601_linear(0.55)
    print(f"   the AE holds the output's mean at 0.47-0.55: {lo:.3f}-{hi:.3f} of white by BT.601's curve, {0.47 ** 2.2:.3f}-{0.55 ** 2.2:.3f} by a 2.2 gamma")
    cases = []
    for name, sens, sat, pixel in SENSORS:
        print(f"   {name}: {sens:.0f} mV, saturation {sat:.0f} mV; {sens * 30 / pixel ** 2:.0f} mV per um2 over 1 s (STARVIS: 2000 or more)")
        for through in (1.0, 0.8):
            h_sat = e_test * through / 30.0 * sat / sens
            s_sat = SATURATION_SPEED / h_sat
            row = []
            for mean in (0.19, 0.25, 0.31):
                s_meter = METER_Q * METER_K * s_sat / (SATURATION_SPEED * mean)
                cases.append(s_meter)
                row.append(f"{s_meter:.0f}")
            print(f"      the test lens and filter passing {through:.1f}: saturation at {h_sat:.3f} lux s, speed {s_sat:.0f}; "
                  f"on the meter with the AE's mean at 0.19, 0.25, 0.31 of saturation: {', '.join(row)}")
    cases.sort()
    print(f"   the {len(cases)} cases: {cases[0]:.0f} to {cases[-1]:.0f}, median {0.5 * (cases[len(cases) // 2 - 1] + cases[len(cases) // 2]):.0f}; the code's {SENSITIVITY:.0f}")
    # The flyer's own samples as a check: 400 lux at F1.4 and 60 frames/s at 0 dB; 0.08 lux at F1.4 and 30 frames/s with gain.
    need = METER_K * 1.4 ** 2 / (400.0 * METER_K / METER_C * SENSITIVITY)
    print(f"   check, the IMX290 flyer's samples at S = 100: 400 lux at F1.4 needs {need * 1e3:.1f} ms (a 60 frames/s frame is 16.7 ms: 0 dB); "
          f"0.08 lux at F1.4 and 1/30 s needs {20 * math.log10(METER_K * 1.4 ** 2 / (0.08 * METER_K / METER_C * SENSITIVITY) * 30):.0f} dB (its captions: 48 and 63 dB)")

    print()
    print("2. The shutter's end and the gain past it (design 3b.4)")
    l_end = METER_K * F_NUMBER ** 2 / (SENSITIVITY * T_MAX)
    print(f"   1/50 s under {l_end:.1f} cd/m2 ({l_end * METER_C / METER_K:.0f} lux on the meter's surface); 1/100 000 s over {METER_K * F_NUMBER ** 2 / (SENSITIVITY * T_MIN):.0f} cd/m2")
    print(f"   under a clear sky the shutter is at its end with the sun {bisect(lambda a: luminance(a, 1.0) < l_end, -20.0, 60.0):.2f} deg up")
    for rate in (6.25, 30.0):
        print(f"   under the cloud of {rate} mm/h, on the meter's surface with the sun {bisect(lambda a: luminance(a, cloud(rate, a)[2]) < l_end, -20.0, 60.0):.2f} deg up, "
              f"in a level frame {bisect(lambda a: overcast_frame(0.0) * luminance(a, cloud(rate, a)[2]) < l_end, -20.0, 60.0):.2f}")
    for lux in (0.08, 0.0001):
        lum = lux * METER_K / METER_C
        print(f"   {lux} lux on the meter's surface at 1/50 s: {20 * math.log10(l_end / lum):.0f} dB of gain at f/2, {20 * math.log10(l_end / lum * (1.2 / 2.0) ** 2):.0f} dB at f/1.2")

    print()
    print("3. The rain's cloud by its rate (design 3b.6): the water over it, its optical depth, the share of the clear sky's light with the sun 60, 45, 30, 20, 10, 0 deg up")
    for rate in (1.0, 2.5, 3.0, 6.25, 10.0, 30.0, 50.0):
        water, depth, _ = cloud(rate, 45)
        print(f"   {rate:5.2f} mm/h: {water:5.0f} g/m2, depth {depth:5.1f}: " + ", ".join(f"{cloud(rate, a)[2]:.3f}" for a in (60, 45, 30, 20, 10, 0)))
    for radius in (12e-6, 16e-6, 20e-6, 24e-6):
        print(f"   drops of {radius * 1e6:.0f} um: {cloud(6.25, 45, radius)[2]:.3f} at 6.25 mm/h and {cloud(30.0, 45, radius)[2]:.3f} at 30, the sun 45 deg up")
    print(f"   the published overcasts: nimbostratus 0.16 (Kasten and Czeplak) is this law's {bisect(lambda r: cloud(r, 45)[2] > 0.16, 0.1, 50.0):.1f} mm/h, "
          f"dark stratus 0.10 (Janiczek and DeYoung) its {bisect(lambda r: cloud(r, 45)[2] > 0.10, 0.1, 50.0):.1f} mm/h, the sun 45 deg up")
    for rate, alt in ((2.8, 45), (11.0, 45), (6.25, 20), (30.0, 20), (6.25, 7.3), (6.25, 7.5)):
        print(f"   {rate} mm/h, the sun {alt} deg up: share {cloud(rate, alt)[2]:.4f}, {luminance(alt, cloud(rate, alt)[2]):.2f} cd/m2, {rain_exposure_s(rate, alt) * 1e3:.4f} ms")

    print()
    print("4. The exposure by the light as drawn, on the meter's surface (design 3b.5): lux, cd/m2 and ms under a clear sky, the cloud of 6.25 mm/h and of 30 mm/h (with its gain), and task 1.3's 0.16")
    for alt in (60, 45, 30, 20, 10, 5.3, 0, -3, -6):
        row = [f"   {alt:5.1f}"]
        for share in (1.0, cloud(6.25, alt)[2], cloud(30.0, alt)[2], OLD_CLOUD):
            lum = luminance(alt, share)
            row.append(f"{share * clear_sky_lux(alt):8.0f} {lum:7.1f} {exposure_s(lum) * 1e3:7.3f}")
        gain = 20 * math.log10(max(1.0, l_end / luminance(alt, cloud(30.0, alt)[2])))
        print(" | ".join(row) + f" | {gain:4.1f} dB at 30 mm/h")
    print(f"   the stand-in (sunny-16, 4096 cd/m2): {exposure_s(4096.0) * 1e6:.1f} us; a clear sky with the sun 45 deg up: {exposure_s(luminance(45, 1.0)) * 1e6:.1f} us "
          f"({(exposure_s(luminance(45, 1.0)) / exposure_s(4096.0) - 1) * 100:.1f} % longer)")
    for rate in (2.5, 6.25, 10.0, 30.0, 50.0):
        share = cloud(rate, 45)[2]
        print(f"   {rate:5.2f} mm/h, the sun 45 deg up: share {share:.4f}, {luminance(45, share):6.1f} cd/m2, "
              + ", ".join(f"{exposure_s(luminance(45, share), s) * 1e3:.3f} ms at S = {s:.0f}" for s in (63.0, 100.0, 176.0)))

    print()
    print("5. The sky in the frame (design 3b.9): the CIE overcast sky, L = Lz (1 + 2 sin e) / 3, E = 7 pi Lz / 9")
    lz = 9.0 / (7.0 * math.pi)
    top, steps = math.radians(HALF_HEIGHT_DEG), 1000
    sky = sum(lz * (1 + 2 * math.sin(top * (i + 0.5) / steps)) / 3 for i in range(steps)) / steps
    print(f"   the zenith {lz:.3f} E, the sky from the horizon to {HALF_HEIGHT_DEG} deg {sky:.3f} E, the meter's surface {METER_K / METER_C:.3f} E: the sky {sky * METER_C / METER_K:.2f} times the surface")
    for rho in (0.10, 0.157, 0.20):
        print(f"   over ground of albedo {rho:.3f} ({rho / math.pi:.4f} E): a level frame's mean {0.5 * (sky + rho / math.pi):.3f} E; "
              f"a drop there (half sky, half ground) {0.5 * (sky + rho / math.pi) / (rho / math.pi):.1f} times the ground")
    print("   the frame over the meter's surface by the camera's pitch: " + ", ".join(f"{p:+.1f} deg {overcast_frame(p):.3f}" for p in (-31.7, -17.0, -9.0, 0.0, 10.0, 31.7, 90.0)))
    for rate in (6.25, 30.0):
        print(f"   {rate} mm/h: " + "; ".join(f"sun {a} deg: level {rain_exposure_s(rate, a, 0.0) * 1e3:.3f} ms, the nose {-CRUISE_PITCH_DEG:.0f} deg down "
                                             f"{rain_exposure_s(rate, a, CRUISE_PITCH_DEG) * 1e3:.3f} ms, at the ground {rain_exposure_s(rate, a) * 1e3:.3f} ms" for a in (45, 20, 0)))
    print(f"   the nose at 20 m/s: atan(0.5 x 1.225 x 20^2 x 0.06 / (4.8 x 9.81)) = {math.degrees(math.atan(0.5 * 1.225 * 400 * 0.06 / (4.8 * 9.81))):.1f} deg down")

    print()
    print("6. What reads the exposure (design 3b.7): a blade's turn at the hover's speed; a yaw's sweep in render pixels and its taps (1 to 8)")
    rows = [("the stand-in", exposure_s(4096.0))]
    rows += [(f"clear, {a} deg", exposure_s(luminance(a, 1.0))) for a in (45, 30, 20, 10, 5.3)]
    rows += [(f"{r} mm/h, {a} deg, level", rain_exposure_s(r, a, 0.0)) for r in (6.25, 30.0) for a in (60, 45, 30, 20, 10)]
    rows += [(f"{r} mm/h, {a} deg, ground", rain_exposure_s(r, a)) for r in (6.25, 30.0) for a in (45, 20)]
    rows += [("1/50 s", T_MAX)]
    for name, t in rows:
        out = [f"   {name:26s} {t * 1e3:7.3f} ms: a blade turns {HOVER_RPM / 60.0 * 360.0 * t:7.1f} deg"]
        for rate in (100.0, 300.0):
            sweep = math.radians(rate) * t * PIXELS_PER_RAD
            out.append(f"{rate:.0f} deg/s sweeps {sweep:6.1f} px in {min(8, max(1, math.ceil(sweep)))} taps")
        print("; ".join(out))

    print()
    print("7. What a field shows (design 3b.8): a level camera's picture, its drops by the share of a feed sample each takes at its peak")
    area, rays = picture_rays()
    print(f"   the picture's frustum holds {area / 3:.3f} z^3 m3; a drop is a field line wide at D / {rain_air.LINE_RAD * 1e3:.2f} mrad: {1e-3 / rain_air.LINE_RAD:.2f} m per mm")
    print(f"   the lens's blur in a drop's plane is the pupil, {rain_air.PUPIL * 1e3:.2f} mm, at every distance (focused far)")
    s2 = rain_air.sigma2(0.5, 0.03)
    print(f"   a 0.5 mm drop 3 cm off: its footprint {math.sqrt(s2) * 1e3:.3f} mm (the pupil's blur {rain_air.PUPIL / 4 * 1e3:.3f}), "
          f"{2.355 * math.sqrt(s2) / 0.03 / rain_air.LINE_RAD:.1f} lines wide at half its height; still, it takes {0.25e-3 ** 2 / (2 * s2):.3f} of a sample")
    print("   the drops near the lens at any instant: over 1 mm within 0.1 / 0.3 / 1 m; all between 1 cm and the near plane; all from there to 0.3 m")
    for rate in (6.25, 30.0, 50.0):
        _, _, near, _ = field(rate, 1e-3, 0.0, rays, NEAREST)
        inner, _, _, _ = field(rate, 1e-9, 0.0, rays, NEAREST, NEAR_PLANE)
        outer, _, _, _ = field(rate, 1e-9, 0.0, rays, NEAR_PLANE, 0.3)
        print(f"   {rate:5.2f} mm/h: {near[0]:.2f} / {near[1]:.1f} / {near[2]:.0f}; {inner[0]:.2f}; {outer[0]:.0f}")
    print("   before: task 1.3's cloud (0.16) on the meter's surface, no drop nearer than the near plane")
    print("   cloud: the rain's own cloud with the camera looking at the ground (the frame's sky left out), the drops from 1 cm")
    print("   after: the rain's own cloud in the camera's frame (level in a hover, the nose 17 deg down at 20 m/s), the drops from 1 cm")
    print("   rain, light, speed, exposure: over the grain; 0.05 and over (mean lines long); 0.2 and over (mean lines long)")
    for rate, name in ((6.25, "Rain 6.25 mm/h"), (30.0, "Severe 30 mm/h")):
        for alt, light in ((45, "day"), (20, "low sun"), (0, "dusk")):
            for speed, pitch in ((0.0, 0.0), (20.0, CRUISE_PITCH_DEG)):
                for when, t, nearest in (("before", exposure_s(luminance(alt, OLD_CLOUD)), NEAR_PLANE), ("cloud", rain_exposure_s(rate, alt), NEAREST),
                                         ("after", rain_exposure_s(rate, alt, pitch), NEAREST)):
                    count, length, _, _ = field(rate, t, speed, rays, nearest)
                    print(f"   {name}, {light:7s}, {speed:2.0f} m/s, {when:6s} {t * 1e3:6.2f} ms: {count[0]:6.0f}; {count[1]:5.0f} ({length[1]:4.1f}); "
                          f"{count[2]:5.1f} ({length[2]:4.1f})")
    print("   between 1 cm and the near plane (the drops task 1.3 left out), after, by day: 0.05 and over a field, their mean width and length in lines; 0.2 and over")
    for rate, name in ((6.25, "Rain 6.25 mm/h"), (30.0, "Severe 30 mm/h"), (50.0, "Severe 50 mm/h")):
        for speed, pitch in ((0.0, 0.0), (20.0, CRUISE_PITCH_DEG)):
            t = rain_exposure_s(rate, 45, pitch)
            count, length, _, width = field(rate, t, speed, rays, NEAREST, NEAR_PLANE)
            print(f"   {name}, {speed:2.0f} m/s, {t * 1e3:.2f} ms: {count[1]:.3f} a field ({count[1] * 50:.1f} a second), {width[1]:.1f} wide, {length[1]:.0f} long; {count[2]:.3f}")


if __name__ == "__main__":
    main()
