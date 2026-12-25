"""Hand numbers for w27-pilot-flight 1.12: D-048's low-voltage numbers and the lift-off stick, on the three-blade plant
(docs/reviews/w27-low-voltage-liftoff.md).

    python tools/flightbench/handcalc/w27_low_voltage_liftoff.py

It reads assets-src/drone/drone.json (the flown plant: the three-blade 10 x 5, R 0.096 ohm, the packs' cells) and
assets-src/drone/drone_skids.json (model 105's file: the two-blade plant and the packs' law D-048 was computed on) and prints
every number the note, BatteryTests and LiftoffTests quote:
  1. the plants, and D-048's own numbers again on its own plant (the audit: this hand gives them);
  2. full throttle on a held body, 2 s from the pairs at rest at 15 degC, from 50 % charge to empty: the loaded cell, where the
     3.00 V warning sets, the margin at the cut-off, for the 6.5 kg corner and each bottle
     (BatteryTests.TheLowVoltageSignalAndTheCutOffUnderFullThrottle);
  3. the 6.5 kg corner's first second of full throttle in free air, rotors from rest on the unprotected ESC
     (BatteryTests.TheHeavyCornerAtLowCharge), and the 60 % duty run from 10 % (ThePackReachesItsCutOffInALongFlight);
  4. a hover from a full pack to the cut-off at each bottle, warm and cold, the packs' temperature moving: where the OSD's
     warning sets in the hover and in a full-throttle punch (Betaflight's display filter and hysteresis), and the margin left
     (BatteryTests.TheHeaviestBottleSinksBeforeTheCutOff: the 2 and 3 kg rows in Mild);
  5. the lift-off: the hover and the lift-off throttle at each bottle as LiftoffTests flies them, the ground's cushion
     included, read as the stick and as the OSD's number on the pilot's curves; the class's band; what another default
     curve would give.
It flies nothing and is no part of the sim: a static DC motor on the rotor's tables, the packs' cells of cell_model.py (imported,
not copied), Betaflight's throttle table of w27_propulsion.py, each integrated here by its own scheme. Not in it: the motors'
winding heat, the rotors' own wakes and interference, the wind. Labels: published (P), measured (M), derived (D), assumed (A),
pilot.
"""
import copy
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import air as A  # noqa: E402  the air's state, drone.json
import cell_model as CM  # noqa: E402  the cells' circuit and the pack's temperature (w26-air-and-battery 1.2)
import w27_propulsion as WP  # noqa: E402  Betaflight 4.5's throttle table, the class's band

G, RPM, IDLE, RHO = A.G, A.RPM, A.IDLE, A.RHO0
SKIDS = json.loads((A.ROOT / "assets-src/drone/drone_skids.json").read_text(encoding="utf-8"))
CORNER = 6.5                                 # D: K 5.2's heavy corner, kg (PropulsionTests.Heavy)
BOTTLES = (0.8, 1.0, 1.7, 2.0, 3.0)          # pilot: D-149's cargo, and their saved 1.7 kg
WARNING, CUTOFF = 3.00, 2.5                  # pilot: the FC profile's vbat_warning_cell_voltage; P: the P50B's cut-off, V a cell
# Betaflight 4.5's battery path as FlightOsd flies it (P: its defaults; the warning's 3.00 V the pilot's).
OSD_HZ, OSD_LPF_HZ, HYSTERESIS_CV = 50, 10 / 30, 1   # the battery task; 10 / vbat_display_lpf_period; vbat_hysteresis, 0.01 V
# The ground's cushion (GroundEffectSpec: Cheeseman and Bennett's image model, less its value at the reach; P) and the wash
# the discs take back in near the ground (its sigma a share of the thrust at H/R 2, from 0 at 4; D, A).
REACH, RECIRC_ONSET, RECIRC_REFERENCE, RECIRC_SIGMA = 8.0, 4.0, 2.0, 0.033
# LiftoffTests' ramp (M: its constants): the stick to 6 points of mixer under the hover in 3 s, then 0.5 % of stick a second,
# on a straight curve; its hover is the mean of seconds 6 to 8.
LEAD_S, BELOW_HOVER, STICK_PER_S, MIN_CHECK = 3.0, 0.06, 0.005, 0.05


def val(block):
    return {k: v["value"] for k, v in block.items() if isinstance(v, dict) and "value" in v}


class Plant:
    """A drone file's rotor on its motor: Propulsion's static tables (thrust and torque per speed squared against rpm, and
    their ratios against the advance ratio J = V/(n D)) and a DC motor of Kt = Ke, the chain's R and the no-load current."""

    def __init__(self, name, spec):
        self.name, self.spec = name, spec
        p, m = val(spec["props"]), val(spec["motors"][0])
        self.p, self.diameter = p, p["diameter_m"]
        self.ke, self.r, self.i0, self.inertia = 60 / (2 * math.pi * m["kv_rpm_per_v"]), m["resistance_ohm"], m["no_load_current_a"], m["rotor_inertia_kg_m2"]
        self.dry = (sum(x["mass_kg"]["value"] for x in spec["parts"] if x["name"] not in ("payload", "coil"))
                    + spec["coil"]["spool_mass_kg"]["value"] + spec["coil"]["fiber_mass_kg"]["value"])
        aero = val(spec["aero"])
        self.drag_up = 0.5 * aero["drag_coefficient"] * aero["body_area_m2"][1]      # x rho v^2: the body's own drag, rising

    def kt(self, w, sigma=1.0, j=0.0):
        p = self.p
        return (p["k_t_n_per_rad2_s2"] * sigma * A.interp(p["static_rpm"], p["static_thrust_ratio"], w * RPM)
                * A.interp(p["inflow_advance_ratio"], p["inflow_thrust_ratio"], j))

    def kq(self, w, sigma=1.0, j=0.0):
        p = self.p
        return (p["kappa_m"] * p["k_t_n_per_rad2_s2"] * sigma * A.interp(p["static_rpm"], p["static_torque_ratio"], w * RPM)
                * A.interp(p["inflow_advance_ratio"], p["inflow_torque_ratio"], j))

    def amps(self, w, sigma=1.0):
        return self.kq(w, sigma) * w * w / self.ke + self.i0

    def at_duty(self, d, e, r, sigma=1.0, near=None):
        """Rest at a held duty on the bus e behind r (V, ohm): rad/s, a motor's amps, a rotor's thrust, the bus volts. `near` is
        a speed to start from (the step before's): the secant from it, or the bisection without it or if the secant strays."""
        def f(w):
            i = self.amps(w, sigma)
            return d * (e - 4 * r * d * i) - self.ke * w - self.r * i

        w = None
        if near:
            a, b = near, near * 1.0005
            fa, fb = f(a), f(b)
            for _ in range(12):
                if fb == fa:
                    break
                a, b, fa = b, b - fb * (b - a) / (fb - fa), fb
                fb = f(b)
                if abs(b - a) < 1e-10 * abs(b):
                    w = b
                    break
        if w is None or not 0 < w < 3000:
            lo, hi = 0.0, 3000.0
            for _ in range(50):
                w = (lo + hi) / 2
                if f(w) > 0:
                    lo = w
                else:
                    hi = w
        i = self.amps(w, sigma)
        return w, i, self.kt(w, sigma) * w * w, e - 4 * r * d * i

    def for_thrust(self, thrust, e, r, sigma=1.0):
        """The duty that holds a rotor's thrust: the duty, rad/s, a motor's amps, the bus volts; None past full duty."""
        w = math.sqrt(thrust / self.kt(1000, sigma))
        for _ in range(60):
            w = math.sqrt(thrust / self.kt(w, sigma))
        i = self.amps(w, sigma)
        vm, a = self.ke * w + self.r * i, 4 * r * i
        disc = e * e - 4 * a * vm
        if disc < 0:
            return None
        d = (e - math.sqrt(disc)) / (2 * a)
        return (d, w, i, e - a * d) if d <= 1 else None


def mixer_of(duty):
    return (duty - IDLE) / (1 - IDLE)


THREE = Plant("the three-blade plant (drone.json: 10 x 5 three-blade, R 0.096 ohm)", A.SPEC)
TWO = Plant("the two-blade plant (drone_skids.json, models 105-119: APC 10 x 4.5MR computed, R 0.11 ohm)", SKIDS)
PACK = A.SPEC["packs"][0]
SERIES, PARALLEL, Q_AH = PACK["series"]["value"], PACK["parallel"]["value"], PACK["cell_capacity_ah"]["value"]
CELL = CM.Cell(PACK["cell"], SERIES, PARALLEL)
# The setup's airs (w26-air-and-battery design 1.6, 2.7): the air's temperature, humidity, the packs' start.
AIRS = (("Mild, the packs at 15 degC", 15.0, 0.0, 15.0), ("Frost, the packs kept at 20 degC", -15.0, 0.8, 20.0),
        ("Frost, the packs cold-soaked", -15.0, 0.8, -15.0))


def cells(charge, pack_c=15.0, air_c=15.0, sigma=1.0):
    p = CM.Packs(CELL, SERIES, PARALLEL, Q_AH, pack_c, air_c, sigma)
    p.s = charge
    return p


def old_law(charge):
    """The packs without the cell block: n_s OCV(s) behind n_s R/(2 n_p), drone.json's r_cell_ohm (models up to 123)."""
    p = CM.Stiff(SKIDS["packs"][0], SERIES, PARALLEL, Q_AH)
    p.s = charge
    return p


class Osd:
    """Betaflight's battery warning on the displayed voltage (FlightOsd.Sample and Alarm): a PT1 at its 50 Hz task, rounded
    to 0.01 V; OK to WARNING at or under cells x 3.00 V - 0.01 V, back over cells x 3.00 V."""
    GAIN = (lambda w: w / (w + 1))(2 * math.pi * OSD_LPF_HZ / OSD_HZ)

    def __init__(self, volts):
        self.v, self.low = volts, False
        self.alarm()

    def sample(self, volts):
        self.v += self.GAIN * (volts - self.v)
        self.alarm()

    def alarm(self):
        cv, warning = round(self.v * 100), SERIES * round(WARNING * 100)
        if not self.low:
            self.low = cv <= warning - HYSTERESIS_CV
        elif cv > warning:
            self.low = False


def held(plant, pack, seconds, sigma=1.0, dt=0.01):
    """Full duty on a held body for seconds: the loaded cell, the four rotors' thrust (N), a motor's amps, at the end."""
    w = None
    for _ in range(int(round(seconds / dt))):
        e, r = pack.bus()
        w, i, f, _ = plant.at_duty(1.0, e, r, sigma, w)
        pack.step(4 * i, f, dt)
    e, r = pack.bus()
    _, i, f, v = plant.at_duty(1.0, e, r, sigma, w)
    return v / SERIES, 4 * f, i


def sweep(plant, make, seconds=2.0):
    """held() from a full pack and from each whole charge, 50 % to empty: rows of (%, V a cell, thrust N, A a motor)."""
    return [(pct,) + held(plant, make(pct / 100), seconds) for pct in [100] + list(range(50, -1, -1))]


def at(rows, pct):
    return next(x for x in rows if x[0] == pct)


def read(rows):
    """Where the warning sets, the row at which the loaded cell passes the cut-off voltage (linear between the whole charges
    either side), and the empty pack's row."""
    warn = next((x[0] for x in rows if x[1] < WARNING), None)
    k = next(n for n, x in enumerate(rows) if x[1] < CUTOFF)
    hi, lo = rows[k - 1], rows[k]
    f = (CUTOFF - lo[1]) / (hi[1] - lo[1])
    return warn, tuple(b + f * (a - b) for a, b in zip(hi, lo)), rows[-1]


def section(title):
    print()
    print(title)


# --- 1 and 2: full throttle on a held body ------------------------------------------------------------------------------
def held_rows():
    section("1. The plants (D), static, on a full pack at 15 degC, sea level")
    for plant, make in ((TWO, old_law), (THREE, old_law), (THREE, cells)):
        law = "the cells" if make is cells else "the packs' law without the cells (12 mohm a cell)"
        e, r = make(1.0).bus()
        w, i, f, v = plant.at_duty(1.0, e, r)
        hover = plant.for_thrust((plant.dry + 1.0) * G / 4, e, r)
        print(f"  {plant.name}, {law}:")
        print(f"    dry {plant.dry:.4f} kg with the coil full; full throttle at once {4 * f / G:.2f} kgf, {w * RPM:.0f} rpm, {i:.1f} A a motor, "
              f"bus {v:.2f} V; the 1 kg hover {100 * mixer_of(hover[0]):.2f} % of mixer, {hover[2]:.2f} A a motor")
    w0, i0, d0, x0 = A.hover(THREE.dry + 1.0, 1.0)
    e, r = old_law(1.0).bus()
    mine = THREE.for_thrust((THREE.dry + 1.0) * G / 4, e, r)
    print(f"  check against air.py's hover (the same plant and law): {100 * x0:.2f} % there, {100 * mixer_of(mine[0]):.2f} % here")

    section("1a. D-048's own numbers, on the two-blade plant and the packs' law without the cells (models 105-119; the tests' known-wrong), "
            "the 6.5 kg corner (D)")
    weight = CORNER * G
    rows = sweep(TWO, old_law)
    warn, cut, empty = read(rows)
    full, low = at(rows, 100), at(rows, 20)
    print("  full throttle held 2 s, loaded V a cell (T/W): " + "; ".join(f"{x[0]} % {x[1]:.3f} ({x[2] / weight:.2f})" for x in rows if x[0] % 10 == 0 or x[0] in (15, 5)))
    print(f"  the warning sets at {warn} % and below (D-048: 'about 13 %'; the test's band 10-14); at 20 % the cell holds {low[1]:.3f} V (D-048: over 3.00 V, not set)")
    print(f"  the margin: T/W {full[2] / weight:.3f} full, {low[2] / weight:.3f} at 20 %: {100 * (1 - (low[2] / weight - 1) / (full[2] / weight - 1)):.1f} % of it lost; "
          f"empty {empty[2] / weight:.3f} (D-048: 'no margin is left at the cut-off', 0.94)")
    print(f"  (D-048's 19.6 % lost, T/W 1.835 to 1.671, was model 12's plant, before D-066's power: 3.78 V a cell loaded on a full pack, "
          f"about {(4.2 - 3.78) * SERIES / (SERIES * 0.012 / 4) / 4:.0f} A a motor on the same 18 mohm bus; p7b-airframe 1.5)")

    section("2. The three-blade plant on the cells: full throttle held 2 s from the pairs at rest at 15 degC (D)")
    rows = sweep(THREE, cells)
    warn, cut, empty = read(rows)
    full, low = at(rows, 100), at(rows, 20)
    print("  loaded V a cell (A a motor): " + "; ".join(f"{x[0]} % {x[1]:.3f} ({x[3]:.1f})" for x in rows if x[0] % 5 == 0 and x[0] <= 50 or x[0] == 100))
    print(f"  the 3.00 V warning sets at {warn} % and below; the loaded cell passes the 2.5 V cut-off voltage at {cut[0]:.1f} %; empty it reads {empty[1]:.3f} V")
    print(f"  on the packs' law without the cells the warning sets at {read(sweep(THREE, old_law))[0]} %; held 1 s on the cells, at {read(sweep(THREE, cells, 1.0))[0]} %")
    print("  the margin, thrust over weight:")
    print(f"    {'load':<22} {'all up':>7} {'full':>6} {'50 %':>6} {'at the warning':>15} {'20 %':>6} {f'{cut[0]:.1f} % (2.5 V)':>12} {'empty':>6}   lost full to 20 %")
    loads = [("the 6.5 kg corner", CORNER)] + [(f"{b:.1f} kg bottle", THREE.dry + b) for b in BOTTLES]
    at_warn = at(rows, warn)
    for name, mass in loads:
        wgt = mass * G
        tw = lambda x: x[2] / wgt  # noqa: E731
        print(f"    {name:<22} {mass:>7.3f} {tw(full):>6.2f} {tw(at(rows, 50)):>6.2f} {tw(at_warn):>15.2f} {tw(low):>6.2f} {tw(cut):>12.2f} {tw(empty):>6.2f}   "
              f"{100 * (1 - (tw(low) - 1) / (tw(full) - 1)):.1f} %")
    two = sweep(TWO, cells)
    print(f"  the two-blade plant on these cells (the prop and the motor alone): the warning at {read(two)[0]} %, the corner's T/W {two[0][2] / weight:.2f} full, "
          f"{at(two, 20)[2] / weight:.2f} at 20 %, {two[-1][2] / weight:.2f} empty")


# --- 3: the corner's first second in free air, and the 60 % duty run -----------------------------------------------------
def punch_in_air(plant, pack, mass, seconds=1.0, sigma=1.0, dt=0.00025):
    """Full command from rest in free air on an ESC that limits nothing (the test's): the rotors' spin-up through the motor's
    own back-EMF, the body rising, the thrust and torque at the advance ratio. The bus over the last whole 20 ms field (V a
    cell), the climb then (m/s), the rotor speed (rpm), a motor's amps."""
    w, v, t, field = 1.0, 0.0, 0.0, []
    while t < seconds - 1e-9:
        e, r = pack.bus()
        bus = (e + 4 * r * plant.ke * w / plant.r) / (1 + 4 * r / plant.r)        # V = e - 4 r i, i = (V - Ke w)/R
        i = (bus - plant.ke * w) / plant.r
        j = max(v, 0.0) / (w / (2 * math.pi) * plant.diameter)
        thrust = plant.kt(w, sigma, j) * w * w
        w += dt * (plant.ke * (i - plant.i0) - plant.kq(w, sigma, j) * w * w) / plant.inertia
        v += dt * ((4 * thrust - plant.drag_up * RHO * sigma * v * abs(v)) / mass - G)
        pack.step(4 * i, thrust, dt)
        t += dt
        if seconds - 0.04 - 1e-9 < t <= seconds - 0.02 + 1e-9:
            field.append(bus)
    return sum(field) / len(field) / SERIES, v, w * RPM, i


def flights():
    section("3. The 6.5 kg corner, full command for 1 s from rest in free air on an ESC that limits nothing (D; TheHeavyCornerAtLowCharge)")
    for plant, make, name in ((THREE, cells, "the three-blade plant on the cells"), (TWO, old_law, "the two-blade plant, the packs' law without the cells (the known-wrong)")):
        out = []
        for pct in (50, 40, 30, 20):
            cell, v, rpm, i = punch_in_air(plant, make(pct / 100), CORNER)
            out.append(f"{pct} % {cell:.3f} V ({'set' if cell < WARNING else 'not set'}; {rpm:.0f} rpm, {i:.1f} A, rising {v:.1f} m/s)")
        print(f"  {name}, the field 0.96-0.98 s in: " + "; ".join(out))
    first = next(pct for pct in range(60, 0, -1) if punch_in_air(THREE, cells(pct / 100), CORNER)[0] < WARNING)
    print(f"  the three-blade plant: the signal is set 1 s in from {first} % down")

    section("3a. From 10 % at a held 60 % duty to the cut-off voltage (D; ThePackReachesItsCutOffInALongFlight)")
    pack, t, dt, low = cells(0.10), 0.0, 0.05, None
    while True:
        e, r = pack.bus()
        w, i, f, v = THREE.at_duty(0.6, e, r)
        if low is None and v / SERIES < WARNING:
            low = (t, pack.s)
        if v / SERIES < CUTOFF:
            break
        pack.step(4 * 0.6 * i, f, dt)
        t += dt
    print(f"  the warning at {low[0]:.1f} s (charge {low[1]:.4f}), the 2.5 V cut-off at {t:.1f} s (charge {pack.s:.4f}), {4 * 0.6 * i:.1f} A from the packs then, "
          f"the packs at {pack.t:.1f} degC")


# --- 4: a hover from a full pack to the cut-off ---------------------------------------------------------------------------
def spans(pcts):
    """Whole charges as ranges: [100, 99, 98, 31, 30] -> '100-98 %, 31-30 %'."""
    if not pcts:
        return "never"
    out, start, last = [], pcts[0], pcts[0]
    for x in pcts[1:] + [None]:
        if x is None or x != last - 1:
            out.append(f"{start} %" if start == last else f"{start}-{last} %")
            start = x
        last = x
    return ", ".join(out)


def punch(pack, level, weight, sigma, dt=0.02):
    """A full-throttle punch out of the hover (static rotors): the feed's raw signal 1 s in, the OSD's warning 1 s and 3 s in,
    T/W 2 s in."""
    q, osd, out, w = copy.copy(pack), Osd(level), {}, None
    for k in range(1, int(round(3 / dt)) + 1):
        e, r = q.bus()
        w, i, f, v = THREE.at_duty(1.0, e, r, sigma, w)
        q.step(4 * i, f, dt)
        osd.sample(v)
        if k == round(1 / dt):
            out["raw1"], out["osd1"] = v / SERIES < WARNING, osd.low
        if k == round(2 / dt):
            out["tw2"], out["v2"] = 4 * f / weight, v / SERIES
    out["osd3"] = osd.low
    return out


def discharge(mass, air_c, phi, pack_c, dt=0.5):
    """The static hover from a full pack until it cannot hold: the hover's own warning and cut-off, and a punch from each whole
    charge."""
    sigma = A.air(air_c, 0, phi)[1]
    pack, weight, t = cells(1.0, pack_c, air_c, sigma), mass * G, 0.0
    r_ = dict(hover_warn=None, hover_cut=None, punches={}, temp={})
    pct, osd = 100, None
    while True:
        e, r = pack.bus()
        h = THREE.for_thrust(weight / 4, e, r, sigma)
        if h is None:
            r_["falls"] = (pack.s, t)
            break
        d, w, i, v = h
        osd = Osd(v) if osd is None else osd
        for _ in range(int(round(dt * OSD_HZ))):
            osd.sample(v)
        if r_["hover_warn"] is None and osd.low:
            r_["hover_warn"] = (pack.s, t, pack.t)
        if r_["hover_cut"] is None and v / SERIES < CUTOFF:
            r_["hover_cut"] = (pack.s, t)
        while pct >= 0 and pack.s <= pct / 100 + 1e-12:
            if t >= 10 or pct < 100:
                r_["punches"][pct] = punch(pack, v, weight, sigma)
                r_["temp"][pct] = (pack.t, mixer_of(d), v / SERIES)
                pct -= 1
            else:
                break
        if pack.s <= 0:
            r_["empty"] = (t, v / SERIES, mixer_of(d))
            break
        pack.step(4 * d * i, weight / 4, dt)
        t += dt
    return r_


def hovers():
    section("4. A hover from a full pack to the cut-off (charge 0), the packs' temperature moving (D; static rotors, a punch of full "
            "throttle from each whole charge; the first punch 10 s into the flight)")
    print(f"   the OSD's filter: a PT1 at {OSD_LPF_HZ:.3f} Hz in {1000 / OSD_HZ:.0f} ms tasks (gain {Osd.GAIN:.5f}, time constant "
          f"{1 / (2 * math.pi * OSD_LPF_HZ):.2f} s); the warning at or under {SERIES * WARNING - HYSTERESIS_CV / 100:.2f} V, cleared over {SERIES * WARNING:.2f} V")
    for name, air_c, phi, pack_c in AIRS:
        print(f"  {name}:")
        for b in BOTTLES:
            mass = THREE.dry + b
            r = discharge(mass, air_c, phi, pack_c)
            p = r["punches"]
            hw, hc = r["hover_warn"], r["hover_cut"]
            raw1 = spans([k for k in sorted(p, reverse=True) if p[k]["raw1"]])
            osd1 = spans([k for k in sorted(p, reverse=True) if p[k]["osd1"]])
            osd3 = spans([k for k in sorted(p, reverse=True) if p[k]["osd3"]])
            end = r.get("empty")
            last = min(p)
            print(f"    {b:.1f} kg ({mass:.3f} kg): the hover's mixer {100 * r['temp'][100][1]:.1f} % at {r['temp'][100][2]:.2f} V a cell 10 s in, "
                  f"{100 * r['temp'][50][1]:.1f} % at half charge; its own warning at {100 * hw[0]:.1f} % ({hw[1] / 60:.1f} min, the packs {hw[2]:.0f} degC); "
                  f"its cell under 2.5 V at {100 * hc[0]:.1f} % ({hc[1] / 60:.1f} min)"
                  + (f"; empty at {end[0] / 60:.1f} min, {end[1]:.2f} V, mixer {100 * end[2]:.1f} %" if end else f"; it cannot hold from {100 * r['falls'][0]:.1f} %"))
            print(f"      a punch sets the feed's signal within 1 s at {raw1}; the OSD's warning within 1 s at {osd1}, within 3 s at {osd3}")
            print("      T/W 2 s into the punch: " + ", ".join(f"{k} % {p[k]['tw2']:.2f}" for k in (100, 50, 20, 10, 5, 2, 0) if k in p)
                  + (f" (the last flown {last} %)" if last > 0 else ""))


# --- 5: the lift-off ----------------------------------------------------------------------------------------------------
def standing_height():
    """The discs over the ground with the drone on its legs (drone.json: the hubs, the legs' lower ends), m."""
    hub = A.SPEC["motors"][0]["position_m"]["value"][1]
    leg = next(p for p in A.SPEC["parts"] if p["name"] == A.SPEC["legs"]["parts"][0])
    return hub - (leg["position_m"]["value"][1] - leg["length_m"]["value"] / 2)


def ground_gain(z_over_r):
    a, r = 1 / (4 * z_over_r), 1 / (4 * REACH)
    return 1 / (1 - (a * a - r * r))


def fly_liftoff(plant, make, mass, gain, deficit=0.0):
    """LiftoffTests' two flights by hand, static rotors: the hover out of the ground's reach (the mixer's mean over seconds
    6 to 8 from a rested full pack), then the ramp on the legs, until the thrust with the ground's gain is the weight less
    `deficit` of it. Mixer at the hover and at the lift-off, the seconds on the ramp, the hover's rpm and amps."""
    weight, dt = mass * G, 0.01
    pack, total, n = make(1.0), 0.0, 0
    for k in range(800):
        e, r = pack.bus()
        d, w, i, _ = plant.for_thrust(weight / 4, e, r)
        pack.step(4 * d * i, weight / 4, dt)
        if k >= 600:
            total, n = total + mixer_of(d), n + 1
    hover = total / n
    pack, t = make(1.0), 0.0
    start = hover - BELOW_HOVER
    while True:
        m = start * t / LEAD_S if t < LEAD_S else start + STICK_PER_S / (1 - MIN_CHECK) * (t - LEAD_S)
        e, r = pack.bus()
        _, i, f, _ = plant.at_duty(IDLE + (1 - IDLE) * max(m, 0.0), e, r)
        if 4 * f * gain >= weight * (1 - deficit):
            return hover, m, t, w * RPM, plant.amps(w)
        pack.step(4 * (IDLE + (1 - IDLE) * max(m, 0.0)) * i, f, dt)
        t += dt


def stick_and_osd(mid, expo, mixer):
    return WP.stick_for(mid, expo, mixer)


def slope(mid, expo, mixer):
    """Points of mixer a point of stick at this mixer throttle (over +-0.5 % of stick), on Betaflight's table."""
    tab = WP.bf_table(mid, expo)

    def at(stick):
        t = max(0.0, (10 * stick - 50) / 0.95)          # 0-1000 after min_check 1050
        k = min(int(t // 100), 9)
        return (tab[k] + (tab[k + 1] - tab[k]) * (t - 100 * k) / 100 - 1000) / 10

    s = stick_and_osd(mid, expo, mixer)[0]
    return (at(s + 0.5) - at(s - 0.5)) / 1.0


def liftoff():
    section("5. The lift-off (D): LiftoffTests' hover and ramp by hand, on a full pack at 15 degC, Calm, the floor")
    z, radius = standing_height(), THREE.diameter / 2
    gain = ground_gain(z / radius)
    sigma = RECIRC_SIGMA * (RECIRC_ONSET - z / radius) / (RECIRC_ONSET - RECIRC_REFERENCE)
    print(f"  on its legs the discs stand {1000 * z:.0f} mm up, {z / radius:.3f} R: the ground's gain {gain:.5f} at a held rotor speed "
          f"(Cheeseman and Bennett, less its value at 8 R); the wash taken back in shakes each rotor's thrust by {100 * sigma:.2f} % (1 sigma), "
          f"the four together by {100 * sigma / 2:.2f} % of the weight, about a zero mean")
    rows = {}
    print("  bottle  all up    hover: mixer / rpm / A a motor    lift-off: mixer (ramp s)   with a 2-sigma gust of its own wash   no cushion")
    for b in BOTTLES:
        mass = THREE.dry + b
        hover, lift, t, rpm, amps = fly_liftoff(THREE, cells, mass, gain)
        early = fly_liftoff(THREE, cells, mass, gain, deficit=sigma)[1]
        bare = fly_liftoff(THREE, cells, mass, 1.0)[1]
        rows[b] = (hover, lift, early)
        print(f"  {b:.1f} kg  {mass:.3f}    {100 * hover:.2f} / {rpm:.0f} / {amps:.1f}             {100 * lift:.2f} ({t - LEAD_S:.1f})              "
              f"{100 * early:.2f}                              {100 * bare:.2f}")
    print("  the same on the two-blade plant and the packs' law without the cells (model 119's, the test's known-wrong):")
    old = {}
    for b in (0.8, 1.0, 2.0, 3.0):
        hover, lift, _, _, _ = fly_liftoff(TWO, old_law, TWO.dry + b, gain)
        old[b] = lift
        print(f"  {b:.1f} kg  {TWO.dry + b:.3f}    hover {100 * hover:.2f}, lift-off {100 * lift:.2f} % of mixer; on 100 / 48 the stick "
              + "{:.1f} %, the OSD {}".format(*stick_and_osd(100, 48, lift)))

    section("5a. The lift-off on the curves: the stick, % of its whole travel / the OSD's throttle number (the stick from min_check, truncated)")
    curves = ((100, 48, "100/48 the player default"), (100, 36, "100/36 the pilot's most common"), (100, 25, "100/25 the latest 4UMA configs"),
              (12, 12, "12/12 the pilot's save"), (12, 62, "12/62 FpvPrep's 4UMA"), (50, 0, "50/0 OTU"))
    print("  bottle  mixer %   " + "   ".join(f"{n:>30s}" for _, _, n in curves))
    for b in BOTTLES:
        lift = rows[b][1]
        print(f"  {b:.1f} kg  {100 * lift:6.2f}   " + "   ".join("{:>24.1f} / {:3d}".format(*stick_and_osd(mid, expo, lift)) for mid, expo, _ in curves))
    print("  the band's two readings on 100/48: the OSD's 20-35 is {:.2f}-{:.2f} % of the stick's travel (stick = 5 + 0.95 x OSD); "
          "the stick's 20-35 % is the OSD's {:.1f}-{:.1f}".format(5 + 0.95 * 20, 5 + 0.95 * 35, (20 - 5) / 0.95, (35 - 5) / 0.95))
    tab = WP.bf_table(100, 48)
    for edge in (20, 35):
        for unit, t in (("of stick", (10 * edge - 50) / 0.95), ("on the OSD", 10.0 * edge)):
            k = int(t // 100)
            print(f"    {edge} {unit} on 100/48 is {(tab[k] + (tab[k + 1] - tab[k]) * (t - 100 * k) / 100 - 1000) / 10:.2f} % of mixer")

    section("5b. The hover against the class's band (heavy-quad-propulsion.md 4.1, w27_propulsion.py: three-blade benches at this "
            "plant's bus volts), mixer %")
    for c in (1.0, 1.7, 2.0, 3.0):
        mass = THREE.dry + c
        e, r = cells(1.0).bus()
        d, w, i, v = THREE.for_thrust(mass * G / 4, e, r)
        at_bus = [100 * mixer_of((IDLE + (1 - IDLE) * WP.BAND[c][k] / 100) * volts / v) for k, volts in ((0, 22.2), (1, 24.0))]
        print(f"  {c:.1f} kg ({mass:.3f} kg): the plant {100 * mixer_of(d):.1f} at once on a full pack; the benches as written "
              f"{min(WP.BAND[c]):.1f}-{max(WP.BAND[c]):.1f}, at this bus's {v:.2f} V {min(at_bus):.1f}-{max(at_bus):.1f}")

    section("5c. What another default would give (D): thr_mid 100, the expo by whole numbers; the stick % / the OSD at the lift-off, "
            "and the stick's gain at the 2 kg hover against 100/48's")
    base = slope(100, 48, rows[2.0][0])
    print("  expo   0.8 kg        1 kg          2 kg          3 kg          gain at the 2 kg hover (x 100/48's)")
    for expo in (36, 48, 49, 50, 51, 52, 55, 60):
        cells_ = "   ".join("{:5.1f} / {:3d}".format(*stick_and_osd(100, expo, rows[b][1])) for b in (0.8, 1.0, 2.0, 3.0))
        s = slope(100, expo, rows[2.0][0])
        print(f"  {expo:4d}   {cells_}   {s:.3f} ({s / base:.2f})")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    print("w27-pilot-flight 1.12: the low-voltage numbers and the lift-off stick on the three-blade plant, by hand")
    held_rows()
    flights()
    hovers()
    liftoff()


if __name__ == "__main__":
    main()
