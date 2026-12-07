"""Hand numbers for drone.json's aero.body_area_m2 and body_center_of_pressure_m when the canister moves
(w24-flight-fixes 1.2, D-148: photo W's hang). The body's silhouette is what the air sees of the airframe less the
canister's body, whose own cylinder carries the coil's drag (Aero): the closed and thin parts but the props and the coil
inside, and the canister's cone and nozzle, each projected along body x (side), y (top) and z (front), less what falls
inside the canister body's own projection. Only the canister moves, so the silhouette changes only inside a window
round its two hangs: the script rasters that window on 0.5 mm pixels for model 64's hang (the stored values' base:
15° at (0, -0.109, 0.023), the nozzle straight on) and for drone.json's, and adds the difference in area and first
moment to the stored values. Model 110's hang (the same canister, the nozzle bent 12.5°, never re-derived) is printed
for reference. Run: python tools/flightbench/handcalc/body_silhouette.py"""
import json
import math
import os

ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "..")
DRONE = json.load(open(os.path.join(ROOT, "assets-src", "drone", "drone.json"), encoding="utf-8"))
D01 = json.load(open(os.path.join(ROOT, "assets-src", "drone", "D01_bottle.json"), encoding="utf-8"))
PX = 0.0005  # the raster, m (model 64's)


def v(block, key):
    x = block[key]
    return x["value"] if isinstance(x, dict) else x


PARTS = {p["name"]: p for p in DRONE["parts"]}
CAN = D01["canister"]
CONE_L, COLLAR_R, NOZZLE_L, NOZZLE_R = CAN["cone_m"], CAN["collar_d_m"] / 2, CAN["nozzle_m"], CAN["nozzle_d_m"] / 2
BODY_R, BODY_L = v(PARTS["canister"], "diameter_m") / 2, v(PARTS["canister"], "length_m")


def unit(a):
    n = math.sqrt(sum(x * x for x in a))
    return tuple(x / n for x in a)


def add(a, b, s=1.0):
    return tuple(x + s * y for x, y in zip(a, b))


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


class Cyl:
    """A cylinder (a frustum as thin slices of them): centre c, unit axis a, half-length h, radius r."""

    def __init__(self, c, a, h, r):
        self.c, self.a, self.h, self.r = c, unit(a), h, r

    def bbox(self):
        lo, hi = [], []
        for i in range(3):
            ext = abs(self.a[i]) * self.h + self.r * math.sqrt(max(0.0, 1 - self.a[i] ** 2))
            lo.append(self.c[i] - ext)
            hi.append(self.c[i] + ext)
        return lo, hi

    def hit(self, p, d):
        """Whether the line p + t·d meets the solid."""
        w = add(p, self.c, -1)
        wa, da = dot(w, self.a), dot(d, self.a)
        wp, dp = add(w, self.a, -wa), add(d, self.a, -da)
        A, B, C = dot(dp, dp), 2 * dot(wp, dp), dot(wp, wp) - self.r * self.r
        if A < 1e-14:
            if C > 0:
                return False
            lo, hi = -1e9, 1e9
        else:
            disc = B * B - 4 * A * C
            if disc < 0:
                return False
            s = math.sqrt(disc)
            lo, hi = (-B - s) / (2 * A), (-B + s) / (2 * A)
        if abs(da) < 1e-14:
            return abs(wa) <= self.h and lo <= hi
        ta, tb = (-self.h - wa) / da, (self.h - wa) / da
        if ta > tb:
            ta, tb = tb, ta
        return max(lo, ta) <= min(hi, tb)


class Box:
    def __init__(self, c, size):
        self.c, self.s = c, size

    def bbox(self):
        return [self.c[i] - self.s[i] / 2 for i in range(3)], [self.c[i] + self.s[i] / 2 for i in range(3)]

    def hit(self, p, d):
        k = d.index(1.0)
        return all(abs(p[i] - self.c[i]) <= self.s[i] / 2 for i in range(3) if i != k)


def frustum(c0, axis, length, r0, r1, slices):
    """A frustum from c0 along axis, radius r0 to r1, as slices of cylinders at their mid radii."""
    a, out = unit(axis), []
    for i in range(slices):
        f = (i + 0.5) / slices
        out.append(Cyl(add(c0, a, f * length), a, 0.5 * length / slices, r0 + (r1 - r0) * f))
    return out


def canister(centre, tilt_deg, bend_deg):
    """The canister's body and its tail (the cone, then the nozzle bent at the collar) for a hang."""
    t = math.radians(tilt_deg)
    a = (0.0, math.sin(t), math.cos(t))
    aft = (0.0, -a[1], -a[2])
    rear = add(centre, a, -BODY_L / 2)
    collar = add(rear, aft, CONE_L)
    tb = math.radians(tilt_deg + bend_deg)
    n = (0.0, -math.sin(tb), -math.cos(tb))
    body = Cyl(centre, a, BODY_L / 2, BODY_R)
    tail = frustum(rear, aft, CONE_L, BODY_R, COLLAR_R, 94) + [Cyl(add(collar, n, NOZZLE_L / 2), n, NOZZLE_L / 2, NOZZLE_R)]
    return body, tail, add(collar, n, NOZZLE_L)


def others():
    out = []
    for p in DRONE["parts"]:
        if p["name"].startswith("prop_") or p["name"] in ("coil", "canister"):
            continue
        c = tuple(v(p, "position_m"))
        if p["kind"] == "box":
            out.append(Box(c, v(p, "size_m")))
        else:
            out.append(Cyl(c, v(p, "axis"), v(p, "length_m") / 2, v(p, "diameter_m") / 2))
    return out


HANGS = {
    "model 64 (15 deg, straight nozzle)": ((0.0, -0.109, 0.023), 15.0, 0.0),
    "model 110 (15 deg, 12.5 deg bend)": ((0.0, -0.109, 0.023), 15.0, 12.5),
    "W (drone.json)": (tuple(v(PARTS["canister"], "position_m")),
                       math.degrees(math.atan2(v(PARTS["canister"], "axis")[1], v(PARTS["canister"], "axis")[2])),
                       CAN["nozzle_bend_deg"]),
}
VIEWS = {"side": 0, "top": 1, "front": 2}  # the axis the air comes along


def window(k):
    """The raster window in the view plane: every hang's canister and tail, padded 2 mm."""
    lo, hi = [1e9] * 3, [-1e9] * 3
    for centre, tilt, bend in HANGS.values():
        body, tail, _ = canister(centre, tilt, bend)
        for s in [body] + tail:
            l, h = s.bbox()
            lo = [min(x, y) for x, y in zip(lo, l)]
            hi = [max(x, y) for x, y in zip(hi, h)]
    axes = [i for i in range(3) if i != k]
    return axes, [lo[i] - 0.002 for i in axes], [hi[i] + 0.002 for i in axes]


def raster(shapes, k, axes, lo, hi):
    """The pixels (i, j) of the window whose line along axis k meets any of the shapes."""
    d = tuple(1.0 if i == k else 0.0 for i in range(3))
    ni, nj = int(round((hi[0] - lo[0]) / PX)), int(round((hi[1] - lo[1]) / PX))
    hits = set()
    for s in shapes:
        sl, sh = s.bbox()
        i0, i1 = max(0, int((sl[axes[0]] - lo[0]) / PX) - 1), min(ni, int((sh[axes[0]] - lo[0]) / PX) + 2)
        j0, j1 = max(0, int((sl[axes[1]] - lo[1]) / PX) - 1), min(nj, int((sh[axes[1]] - lo[1]) / PX) + 2)
        for i in range(i0, i1):
            u = lo[0] + (i + 0.5) * PX
            for j in range(j0, j1):
                if (i, j) in hits:
                    continue
                p = [0.0, 0.0, 0.0]
                p[axes[0]], p[axes[1]] = u, lo[1] + (j + 0.5) * PX
                if s.hit(p, d):
                    hits.add((i, j))
    return hits


def moments(pix, axes, lo):
    """Area, m², and first moments about the body's origin along the plane's two axes, m³."""
    a = PX * PX
    m0 = sum(lo[0] + (i + 0.5) * PX for i, _ in pix) * a
    m1 = sum(lo[1] + (j + 0.5) * PX for _, j in pix) * a
    return len(pix) * a, m0, m1


def main():
    rest = others()
    res = {}
    for name, (centre, tilt, bend) in HANGS.items():
        body, tail, tip = canister(centre, tilt, bend)
        print(f"{name}: centre {tuple(round(x, 6) for x in centre)}, tilt {tilt:.3f} deg, bend {bend} deg, nozzle tip "
              f"{tuple(round(x, 6) for x in tip)}")
        for view, k in VIEWS.items():
            axes, lo, hi = window(k)
            o, b, t = raster(rest, k, axes, lo, hi), raster([body], k, axes, lo, hi), raster(tail, k, axes, lo, hi)
            sil = (o | t) - b
            res[(name, view)] = (axes, moments(sil, axes, lo))
            hid, tv = moments(o & b, axes, lo)[0], moments(t - b - o, axes, lo)[0]
            print(f"  {view:5s} (plane {'xyz'[axes[0]]}{'xyz'[axes[1]]}): canister body hides {hid:.4f} m2 of the other parts; "
                  f"its cone and nozzle show {tv:.4f} m2 beyond the body and the rest; the window's silhouette {res[(name, view)][1][0]:.4f} m2")
    base, new = "model 64 (15 deg, straight nozzle)", "W (drone.json)"
    area0 = v(DRONE["aero"], "body_area_m2")
    cop0 = v(DRONE["aero"], "body_center_of_pressure_m")
    # The stored centroids by view (drone.json's note, model 64): side-on y -0.018 and z -0.013, front-on y -0.031,
    # top-on z -0.008 (derived there); each view's centroid moves by its window's change in first moment.
    stored = {"side": {"y": -0.018, "z": -0.013}, "top": {"z": -0.008}, "front": {"y": -0.031}}
    print("\nthe change from model 64's hang to W's, added to drone.json's stored values:")
    area, cent = {}, {}
    for view, k in VIEWS.items():
        axes, (a0, m00, m01) = res[(base, view)]
        _, (a1, m10, m11) = res[(new, view)]
        a = area0[k] + (a1 - a0)
        area[view] = a
        cent[view] = {}
        for idx, (mb, mn) in zip(axes, ((m00, m10), (m01, m11))):
            ax = "xyz"[idx]
            if ax in stored[view]:
                cent[view][ax] = (area0[k] * stored[view][ax] + (mn - mb)) / a
        print(f"  {view:5s}: area {area0[k]:.4f} {a1 - a0:+.5f} = {a:.5f} m2; centroid "
              + ", ".join(f"{ax} {stored[view][ax]:+.4f} -> {c:+.5f} m" for ax, c in cent[view].items()))
    y = 0.5 * (cent["side"]["y"] + cent["front"]["y"])
    z = 0.5 * (cent["side"]["z"] + cent["top"]["z"])
    print(f"  body_area_m2 [{area['side']:.5f}, {area['top']:.5f}, {area['front']:.5f}] (stored {area0}); "
          f"body_center_of_pressure_m [0, {y:+.5f}, {z:+.5f}] (the side- and front-on y's mean, the side- and top-on z's; stored {cop0})")
    _, (b110, _, _) = res[("model 110 (15 deg, 12.5 deg bend)", "side")]
    _, (b64, _, _) = res[(base, "side")]
    print(f"  model 74's 12.5 deg bend alone moved the side silhouette {b110 - b64:+.5f} m2 (never re-derived)")


if __name__ == "__main__":
    main()
