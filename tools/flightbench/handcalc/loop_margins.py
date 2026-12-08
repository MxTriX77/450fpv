"""The rate loop's map by hand (w26-pid-wobble design 2-6), apart from the C# (LoopScenario, `flightbench --loop`).

The design's own sums as a script: drone.json's motors, props and packs; the design's hand-summed loadouts (design 2's
table: all-up mass and inertia); each state's steady rotor speed, bus and duty from the DC motor model; the plant
linearised about it (design 2: k_alpha / s / (tau_m s + 1) / (tau_esc s + 1) with the loop's 0.63 ms delay); Betaflight
4.5's controller at 4 kHz with the builder's filters and gains (design 1, 3); the crossovers, margins and peak of
1 / (1 + L) by a scan over 0.5-40 Hz. It prints the map beside design 4's numbers.

What it leaves out against the C#: the props' static tables' slopes in dT/dw and dQ/dw, the airmode-off mixer's
throttle being the smoothed one, the I-term windup gate (1 at a held stick), the cruise (design 2's 12 m/s through the
discs is not modelled here) and the sub-step timing (a pure 0.63 ms delay). Run: python tools/flightbench/handcalc/loop_margins.py
"""
import cmath
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
DRONE = os.path.join(HERE, "..", "..", "..", "assets-src", "drone", "drone.json")
G = 9.80665
LOOP_HZ = 4000.0
T4 = 1.0 / LOOP_HZ
DELAY = 0.000625  # derived (design 1): the ramp's 0.75 ms lag less the sub-steps' 0.125 ms lead

# Design 2's take-off loadouts (the coil full; hand sums of drone.json's parts): cargo kg -> (all-up kg, I roll, pitch, yaw kg m^2).
LOADOUTS = {0.8: (4.758, 0.0441, 0.0472, 0.0578), 1.0: (4.958, 0.0464, 0.0504, 0.0590),
            2.0: (5.958, 0.0578, 0.0682, 0.0671), 3.0: (6.958, 0.0688, 0.0882, 0.0785)}

# Design 4's roll gain margins, dB (the builder's numbers, 6S, a full pack).
DESIGN = {("descent", 0.8): 9.3, ("hover", 3.0): 8.3, ("hover", 2.0): 6.9, ("hover", 1.0): 5.8, ("hover", 0.8): 5.6,
          ("static75", 0.8): 4.0, ("full", 0.8): 3.3, ("full", 1.0): 3.7, ("full", 2.0): 5.6, ("full", 3.0): 7.1}

# The builder's Betaflight 4.5 set (pilot, fc-profiles 1; FcSettings.Default) and Betaflight's scaling (published, pid_init.c).
PID = {"roll": (65, 20, 70, 60), "pitch": (60, 20, 65, 60), "yaw": (45, 30, 0, 0)}
P_SCALE, I_SCALE, D_SCALE = 0.032029, 0.244381, 0.000529
IDLE = 0.055  # dshot_idle_value 550
OUT_LOW = 48 + IDLE * 1999
SLOPE = (2047 - OUT_LOW) / 1999  # duty per unit of mixer output


def value(x):
    return x["value"] if isinstance(x, dict) and "value" in x else x


def interp(xs, ys, x):
    if x <= xs[0]:
        return ys[0]
    if x >= xs[-1]:
        return ys[-1]
    for k in range(len(xs) - 1):
        if xs[k] <= x <= xs[k + 1]:
            return ys[k] + (ys[k + 1] - ys[k]) * (x - xs[k]) / (xs[k + 1] - xs[k])
    return ys[-1]


class Drive:
    """drone.json's motor, prop and packs; eight=True is design 6's 8S fixture (800 KV, the winding's share scaled)."""

    def __init__(self, drone, eight=False):
        m = drone["motors"][0]
        p = drone["props"]
        pk = drone["packs"][0]
        self.kv = 800.0 if eight else value(m["kv_rpm_per_v"])
        r = value(m["resistance_ohm"])
        if eight:
            rw = value(m["internals"]["winding_resistance_ohm"])
            r = r - rw + rw * (value(m["kv_rpm_per_v"]) / 800.0) ** 2
        self.r = r
        self.ke = 60.0 / (2 * math.pi * self.kv)
        self.i0 = value(m["no_load_current_a"])
        self.j = value(m["rotor_inertia_kg_m2"])
        self.esc_tau = value(m["esc_tau_s"])
        pos = value(m["position_m"])
        self.lever = abs(pos[0])
        self.kt = value(p["k_t_n_per_rad2_s2"])
        self.kappa = value(p["kappa_m"])
        self.rpm = value(p["static_rpm"])
        self.thrust_ratio = value(p["static_thrust_ratio"])
        self.torque_ratio = value(p["static_torque_ratio"])
        self.series = 8 if eight else value(pk["series"])
        self.parallel = value(pk["parallel"])
        self.packs = len(drone["packs"])
        self.r_cell = value(pk["r_cell_ohm"])
        self.ocv = value(pk["ocv_v"])

    def thrust(self, w):
        return self.kt * interp(self.rpm, self.thrust_ratio, w * 60 / (2 * math.pi)) * w * w

    def torque(self, w):
        return self.kappa * self.kt * interp(self.rpm, self.torque_ratio, w * 60 / (2 * math.pi)) * w * w

    def open_circuit(self, charge):
        n = len(self.ocv) - 1
        return self.series * interp([k / n for k in range(n + 1)], self.ocv, charge)

    def bus_resistance(self):
        return self.series * self.r_cell / self.parallel / self.packs

    def steady(self, w, charge):
        """The bus and the duty that hold the rotors at w (rad/s)."""
        amps = self.torque(w) / self.ke + self.i0
        volts = self.open_circuit(charge)
        duty = 0.5
        for _ in range(60):
            duty = (self.ke * w + amps * self.r) / volts
            volts = self.open_circuit(charge) - self.bus_resistance() * 4 * duty * amps
        return volts, duty

    def speed_at_duty(self, duty, charge):
        lo, hi = 1.0, 3000.0
        for _ in range(80):
            mid = 0.5 * (lo + hi)
            if self.steady(mid, charge)[1] < duty:
                lo = mid
            else:
                hi = mid
        return 0.5 * (lo + hi)

    def hover_speed(self, mass):
        lo, hi = 1.0, 3000.0
        for _ in range(80):
            mid = 0.5 * (lo + hi)
            if 4 * self.thrust(mid) < mass * G:
                lo = mid
            else:
                hi = mid
        return 0.5 * (lo + hi)


def duty_of(throttle):
    return (OUT_LOW + (2047 - OUT_LOW) * throttle - 48) / 1999


def throttle_of(duty):
    return (duty * 1999 + 48 - OUT_LOW) / (2047 - OUT_LOW)


# ---- Betaflight's sections (common/filter.c), their responses at a frequency

def lowpass(hz, us):
    w = 2 * math.pi * hz * us * 1e-6
    sn, cs = math.sin(w), math.cos(w)
    alpha = sn / (2 / math.sqrt(2))
    a0 = 1 + alpha
    b1 = 1 - cs
    return (b1 / 2 / a0, b1 / a0, b1 / 2 / a0, -2 * cs / a0, (1 - alpha) / a0)


def notch(hz, cutoff, us, q=None):
    if q is None:
        q = hz * cutoff / (hz * hz - cutoff * cutoff)
    w = 2 * math.pi * hz * us * 1e-6
    sn, cs = math.sin(w), math.cos(w)
    alpha = sn / (2 * q)
    a0 = 1 + alpha
    return (1 / a0, -2 * cs / a0, 1 / a0, -2 * cs / a0, (1 - alpha) / a0)


def response(c, hz, us):
    z1 = cmath.exp(-2j * math.pi * hz * us * 1e-6)
    return (c[0] + c[1] * z1 + c[2] * z1 * z1) / (1 + c[3] * z1 + c[4] * z1 * z1)


def dyn_cutoff(throttle, low, high, expo=5):
    curve = throttle * (1 - throttle) * (expo / 10) + throttle
    return (high - low) * curve + low


class Controller:
    """The builder's loop at a mixer throttle and rotor speed (design 1, 3), at D min's rest, the dynamic notches at their
    start positions; scale multiplies P, I, D and D min (design 6's tunes)."""

    def __init__(self, throttle, rotor_hz, scale=1.0, filters=True, airmode=False):
        self.t = throttle
        self.rotor_hz = rotor_hz
        self.scale = scale
        self.filters = filters
        self.quantum = round(throttle * 100) / 100
        self.tpa = 1 - max(throttle - 0.35, 0) * (0.65 / 0.65)
        self.transition = 0.5 + throttle if (not airmode and throttle < 0.5) else 1.0
        self.mixer = SLOPE * self.transition / 1000

    def gyro_chain(self, hz):
        if not self.filters:
            return 0.75 + 0.25 * cmath.exp(-2j * math.pi * hz * T4)
        c = math.cos(math.pi * hz * T4)
        lpf2 = lowpass(90, 125)
        h = response(lpf2, hz, 125) * (1 + c) / 2 + response(lpf2, hz + 4000, 125) * (1 - c) / 2
        for k in range(1, 4):
            at = max(k * self.rotor_hz, 50.0)
            weight = min(1.0, (at - 50.0) / 50.0)
            one = weight * response(notch(at, 0, 250, q=5.0), hz, 250) + (1 - weight)
            h *= one ** 4
        h *= response(notch(50, 35, 250), hz, 250)
        h *= response(lowpass(dyn_cutoff(self.quantum, 35, 90), 250), hz, 250)
        for centre in (60 + 140 * (p + 0.5) / 3 for p in range(3)):
            h *= response(notch(centre, 0, 250, q=5.0), hz, 250)
        return h

    def dterm_chain(self, hz):
        if not self.filters:
            return 1.0
        return (response(notch(60, 45, 250), hz, 250) * response(lowpass(dyn_cutoff(self.quantum, 35, 80), 250), hz, 250)
                * response(lowpass(80, 250), hz, 250))

    def at(self, axis, hz):
        """Duty differential per deg/s of gyro reading."""
        p, i, d, dmin = (x * self.scale for x in PID[axis])
        kp, ki, kd = P_SCALE * p, I_SCALE * i * (2.5 if axis == "yaw" else 1), D_SCALE * d
        back = cmath.exp(-2j * math.pi * hz * T4)
        pterm = kp
        if axis == "yaw":
            w = 2 * math.pi * 100 * T4
            k = w / (w + 1)
            pterm *= k / (1 - (1 - k) * back)
        iterm = ki * T4 / (1 - back)
        dterm = 0
        if kd > 0:
            share = dmin / d if 0 < dmin < d else 1
            dterm = kd * LOOP_HZ * (1 - back) * share * self.tpa * self.dterm_chain(hz)
        return (pterm + iterm + dterm) * self.gyro_chain(hz) * self.mixer


class Plant:
    """Design 2: deg/s per unit of duty differential, linearised about the rotors' speed w0 on a bus of volts."""

    def __init__(self, drive, w0, volts, inertia):
        self.drive = drive
        self.dtdw = 2 * drive.kt * w0
        self.dqdw = 2 * drive.kappa * drive.kt * w0
        a = drive.ke ** 2 / drive.r + self.dqdw
        self.tau_m = drive.j / a
        self.km = drive.ke * volts / (drive.r * a)
        self.inertia = inertia

    def k_alpha(self, axis):
        """rad/s^2 a unit of duty differential (well below the motor's corner: times the motor's gain)."""
        if axis == "yaw":
            return 4 * self.dqdw * self.km / self.inertia["yaw"]
        return 4 * self.drive.lever * self.dtdw * self.km / self.inertia[axis]

    def at(self, axis, hz):
        s = 2j * math.pi * hz
        motor = self.km / (self.tau_m * s + 1) / (self.drive.esc_tau * s + 1) * cmath.exp(-s * DELAY)
        if axis == "yaw":
            moment = 4 * (self.dqdw + self.drive.j * s) * motor
            return moment / self.inertia["yaw"] / s * 180 / math.pi
        return 4 * self.drive.lever * self.dtdw * motor / self.inertia[axis] / s * 180 / math.pi


def margins(loop, low=0.5, high=40.0, step=0.01):
    """Gain crossover, phase margin, phase crossover, gain margin, peak of |1/(1+L)| and its frequency."""
    n = int(round((high - low) / step))
    l0 = loop(low)
    phase = math.degrees(cmath.phase(l0))
    if phase > 0:
        phase -= 360
    prev_f, prev_mag, prev_phase = low, abs(l0), phase
    fc = pm = f180 = gm = float("nan")
    peak, peak_hz = 1 / abs(1 + l0), low
    for k in range(1, n + 1):
        f = low + k * step
        l = loop(f)
        p = math.degrees(cmath.phase(l))
        p += 360 * round((prev_phase - p) / 360)
        mag = abs(l)
        if math.isnan(fc) and prev_mag >= 1 > mag:
            x = (math.log(prev_mag)) / (math.log(prev_mag) - math.log(mag))
            fc = prev_f + x * step
            pm = 180 + prev_phase + x * (p - prev_phase)
        if math.isnan(f180) and prev_phase >= -180 > p:
            x = (-180 - prev_phase) / (p - prev_phase)
            f180 = prev_f + x * step
            gm = -20 * math.log10(prev_mag + x * (mag - prev_mag))
        s = 1 / abs(1 + l)
        if s > peak:
            peak, peak_hz = s, f
        prev_f, prev_mag, prev_phase = f, mag, p
    return fc, pm, f180, gm, peak, peak_hz


def state(drive, cargo, name, charge=1.0):
    """(rotor speed rad/s, bus V, duty, mixer throttle) of a named state."""
    mass = LOADOUTS[cargo][0]
    if name == "hover":
        w = drive.hover_speed(mass)
        volts, duty = drive.steady(w, charge)
        return w, volts, duty, throttle_of(duty)
    throttle = {"descent": 0.25, "static75": 0.75, "full": 1.0}[name]
    duty = duty_of(throttle)
    w = drive.speed_at_duty(duty, charge)
    volts, _ = drive.steady(w, charge)
    return w, volts, duty, throttle


def row(drive, cargo, name, charge=1.0, scale=1.0, filters=True, airmode=False):
    w, volts, duty, throttle = state(drive, cargo, name, charge)
    mass, i_roll, i_pitch, i_yaw = LOADOUTS[cargo]
    plant = Plant(drive, w, volts, {"roll": i_roll, "pitch": i_pitch, "yaw": i_yaw})
    ctl = Controller(throttle, w / (2 * math.pi), scale, filters, airmode)
    result = {axis: margins(lambda f, a=axis: ctl.at(a, f) * plant.at(a, f)) for axis in ("roll", "pitch", "yaw")}
    return w, volts, duty, throttle, plant, ctl, result


def fmt(m):
    fc, pm, f180, gm, peak, peak_hz = m
    return f"{fc:5.2f} Hz {pm:5.1f} deg | {f180:5.2f} Hz {gm:5.2f} dB | {peak:4.2f} @ {peak_hz:4.1f} Hz"


def main():
    with open(DRONE, encoding="utf-8") as f:
        drone = json.load(f)
    six, eight = Drive(drone), Drive(drone, eight=True)
    print("The rate loop's map by hand (design 2-6): roll's gain crossover, phase margin, phase crossover, gain margin and")
    print("the peak of 1/(1 + L); pitch's and yaw's gain margins; the state. [design 4's roll gain margin]")
    for title, drive, scale in (("the builder's numbers, 6S", six, 1.0), ("the builder's numbers x 1.34, 6S", six, 1.34),
                                ("the builder's numbers, 8S 800 KV fixture", eight, 1.0)):
        print()
        print("== " + title + " ==")
        for cargo in (0.8, 1.0, 2.0, 3.0):
            for name in ("descent", "hover", "static75", "full"):
                for charge in (1.0, 0.5, 0.2):
                    w, volts, duty, throttle, plant, ctl, res = row(drive, cargo, name, charge, scale)
                    design = DESIGN.get((name, cargo)) if drive is six and scale == 1.0 and charge == 1.0 else None
                    print(f"  {cargo:3.1f} kg {name:8s} {charge * 100:3.0f} %  roll {fmt(res['roll'])}  pitch {res['pitch'][3]:5.2f} dB"
                          f"  yaw {res['yaw'][3]:5.2f} dB" + (f"  [design {design:.1f} dB]" if design is not None else "")
                          + f"  ({w:6.1f} rad/s, {volts:5.2f} V, duty {duty:.4f}, mixer {throttle * 100:4.1f} %, tau_m {plant.tau_m * 1000:4.1f} ms,"
                            f" k_alpha roll {math.degrees(plant.k_alpha('roll')):7.0f} deg/s^2 a unit of duty,"
                            f" {math.degrees(plant.k_alpha('roll')) * ctl.mixer:5.1f} a PID unit)")
    print()
    print("== the light hover's details (1 kg, full pack, 6S) ==")
    w, volts, duty, throttle, plant, ctl, res = row(six, 1.0, "hover")
    for axis in ("roll", "pitch", "yaw"):
        print(f"  {axis:5s} " + fmt(res[axis]))
    c = ctl.at("roll", 10) / ctl.mixer
    p = plant.at("roll", 10)
    print(f"  at 10 Hz: C {abs(c):.3f} at {math.degrees(cmath.phase(c)):.1f} deg, P {abs(p) * ctl.mixer:.4f} deg/s a PID unit at"
          f" {math.degrees(cmath.phase(p)):.1f} deg, L {abs(c * p * ctl.mixer):.3f} at {math.degrees(cmath.phase(c * p)):.1f} deg")
    none = row(six, 1.0, "hover", filters=False)[6]["roll"]
    print("  without the filter chain: " + fmt(none))
    air = row(six, 1.0, "hover", airmode=True)[6]["roll"]
    print("  airmode on: " + fmt(air))
    w8 = row(eight, 1.0, "hover")
    p8 = w8[4]
    print(f"  the 8S fixture's thrust a unit of duty at 10 Hz x {abs(p8.at('roll', 10)) / abs(plant.at('roll', 10)):.3f}"
          f" the drone's (bus {w8[1]:.2f} V against {volts:.2f} V, tau_m {p8.tau_m * 1000:.1f} ms against {plant.tau_m * 1000:.1f} ms)")


if __name__ == "__main__":
    main()
