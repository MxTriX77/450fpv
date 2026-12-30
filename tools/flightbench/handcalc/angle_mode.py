"""Hand numbers for the angle-mode change's design (openspec/changes/angle-mode/design.md): the stick's angle, the climb at the
switch by three routes, the tilt a speed or a sideways push needs against the throttle and the load, the loop's authority against
the hover throttle, the estimator's lean under a held acceleration, the off-centre load's lean at liftoff, and the level error's
pull. Run: python tools/flightbench/handcalc/angle_mode.py [path to drone.json]. Under a minute; no dependencies.
Labels: pilot, published, derived, assumed. Every model here is the design's hand model, not the sim's: the sim's own numbers are
the acceptance tests' business."""
import json
import math
import os
import sys

G = 9.80665
RHO = 1.225

# ---- Betaflight 4.5.0 (published: flight/pid.c, pid_init.c, imu.c, fc/rc.c; read 2026-12-30) ----
PTERM_SCALE, ITERM_SCALE = 0.032029, 0.244381
ATTITUDE_CUTOFF_HZ = 50.0          # pid_init.c
ITERM_RELAX_THRESHOLD = 40.0       # pid.c, times 0.2 in ANGLE
DCM_KP = 0.25                      # imu.c: imu_dcm_kp 2500 / 10000, armed
ACC_GATE = (0.9, 1.1)              # imu.c imuIsAccelerometerHealthy: 0.81 < |a|^2 < 1.21 g^2
# ---- the pilot's saved profiles (pilot: the commonest values of the saved diffs) and the player's rates (D-150) ----
ANGLE_LIMIT, ANGLE_P_GAIN, ANGLE_FF = 45.0, 30.0, 50.0
CENTRE, MAX_RATE, EXPO, DEADBAND = 50.0, 250.0, 0.45, 4.0
P_ROLL, I_ROLL = 65.0, 20.0        # the builder's (fc-profiles 1)
ANGLE_GAIN = ANGLE_P_GAIN / 10     # deg/s per deg
# The review's independent model of the climb (derived, its own script on drone.json; rotor speed held with the axial table, and
# its own edgewise gain): the height gained 3 s after the switch, m, lowest and highest, by the tilt before it.
REVIEW_HEIGHT_3S = {10: (1.4, 1.4), 22.7: (7.9, 12.1), 30: (5.9, 6.9), 45: (13.9, 14.6)}


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def val(x):
    return x["value"] if isinstance(x, dict) else x


class Drone:
    def __init__(self, d):
        self.parts = [(p["name"], val(p["mass_kg"]), val(p["position_m"])) for p in d["parts"]]
        pr = d["props"]
        self.kt = val(pr["k_t_n_per_rad2_s2"])
        self.kappa = val(pr["kappa_m"])
        self.diameter = val(pr["diameter_m"])
        self.rpm = val(pr["static_rpm"])
        self.rpm_thrust = val(pr["static_thrust_ratio"])
        self.j = val(pr["inflow_advance_ratio"])
        self.j_thrust = val(pr["inflow_thrust_ratio"])
        self.rpm_torque = val(pr["static_torque_ratio"])
        self.j_torque = val(pr["inflow_torque_ratio"])
        self.h = val(pr["h_force_n_per_m_s"])
        self.ref_w = val(pr["reference_rpm"]) * math.pi / 30
        a = d["aero"]
        self.area = val(a["body_area_m2"])
        self.cd = val(a["drag_coefficient"])
        m = d["motors"][0]
        self.hub = val(m["position_m"])
        self.ke = 60 / (2 * math.pi * val(m["kv_rpm_per_v"]))
        self.res = val(m["resistance_ohm"])
        self.i0 = val(m["no_load_current_a"])
        coil = [p for p in d["parts"] if p["name"] == "canister"][0]
        self.coil_d, self.coil_l = val(coil["diameter_m"]), val(coil["length_m"])
        self.fiber = val(d["coil"]["fiber_mass_kg"])

    def mass(self, payload, full_spool=True):
        m = sum(x[1] for x in self.parts if x[0] != "payload") + payload
        return m + (0.5 * self.fiber if full_spool else 0)

    def inertia_roll(self, payload):
        """About the fore-aft axis through the CoM, point masses plus the big parts' own (packs and bottle as rods across
        0.05 m, assumed): a hand figure, within 10 % of the mass build's."""
        ps = [(n, (payload if n == "payload" else m), p) for n, m, p in self.parts]
        mt = sum(m for _, m, _ in ps)
        cx = sum(m * p[0] for _, m, p in ps) / mt
        cy = sum(m * p[1] for _, m, p in ps) / mt
        i = sum(m * ((p[0] - cx) ** 2 + (p[1] - cy) ** 2) for _, m, p in ps)
        own = sum(m * (0.05 ** 2 + 0.06 ** 2) / 12 * 4 for n, m, _ in ps if n.startswith("pack") or n in ("payload", "coil", "canister"))
        return i + own


def table(xs, ys, x):
    if x <= xs[0]:
        return ys[0]
    if x >= xs[-1]:
        return ys[-1]
    i = 0
    while x > xs[i + 1]:
        i += 1
    return ys[i] + (x - xs[i]) / (xs[i + 1] - xs[i]) * (ys[i + 1] - ys[i])


# ---------------------------------------------------------------- the stick's angle (rc.c applyActualRates, pid.c pidLevel)
def actual_rate(f):
    a = abs(f)
    return f * CENTRE + (MAX_RATE - CENTRE) * a * (f ** 5 * EXPO + f * (1 - EXPO))


def stick_to_f(stick):
    c = min(abs(500 * stick), 500)
    c = c - DEADBAND if c > DEADBAND else 0
    return math.copysign(c / (500 - DEADBAND), stick)


def angle_of(stick):
    return ANGLE_LIMIT * actual_rate(stick_to_f(stick)) / MAX_RATE


def stick_for(angle):
    lo, hi = 0.0, 1.0
    for _ in range(60):
        mid = 0.5 * (lo + hi)
        if angle_of(mid) < angle:
            lo = mid
        else:
            hi = mid
    return hi


def stick_for_rate(rate):
    lo, hi = 0.0, 1.0
    for _ in range(60):
        mid = 0.5 * (lo + hi)
        if actual_rate(stick_to_f(mid)) < rate:
            lo = mid
        else:
            hi = mid
    return hi


# ---------------------------------------------------------------- the rotors: two routes
class Rotors:
    """Route T (the tables): thrust k_T w^2 s(rpm) c(J), J the flow along the axis only, as drone.json's axial tables give it.
    Route G (Glauert): a fixed-pitch rotor's blade-element thrust C_T = K (th3 (1 + 1.5 mu^2) - lam / 2) with momentum inflow
    lam_i = C_T / (2 sqrt(mu^2 + lam^2)), K and th3 set by the same tables' static thrust and zero-thrust advance ratio: it adds
    what a levelled disc gains from the flow across it (Johnson, Helicopter Theory, 5-3; published)."""

    def __init__(self, d, glauert):
        self.d, self.glauert = d, glauert
        self.r = d.diameter / 2
        self.area = math.pi * self.r ** 2
        self.ct0 = d.kt / (RHO * self.area * self.r ** 2)
        self.lam_h = math.sqrt(self.ct0 / 2)
        self.th3 = d.j[-1] / math.pi / 2                  # zero thrust at lam = J0 / pi: th3 = lam0 / 2
        self.k = self.ct0 / (self.th3 - self.lam_h / 2)

    def thrust(self, w, axial, inplane):
        """One rotor's thrust, N, at w rad/s with axial m/s through the disc from above and inplane m/s across it."""
        d = self.d
        s = table(d.rpm, d.rpm_thrust, w * 30 / math.pi)
        if not self.glauert:
            j = max(axial, 0) / (w / (2 * math.pi) * d.diameter)
            return d.kt * w * w * s * table(d.j, d.j_thrust, j)
        tip = w * self.r
        mu, lam_c = inplane / tip, axial / tip
        ct = self.ct0
        for _ in range(30):
            lam = lam_c + ct / (2 * math.sqrt(mu * mu + (lam_c + ct / (2 * math.sqrt(mu * mu + self.lam_h ** 2 + 1e-9))) ** 2 + 1e-9))
            new = self.k * (self.th3 * (1 + 1.5 * mu * mu) - lam / 2)
            ct = 0.5 * ct + 0.5 * max(new, 0)
        self.lam, self.ct = lam, ct
        return ct * s * RHO * self.area * tip * tip

    def torque(self, w, axial, inplane, thrust):
        """Shaft torque, N m. Route T: the props' own torque tables, kappa k_T w^2 q(rpm) c_q(J). Route G: the induced and
        climb power T v over w plus a profile share, set to kappa at the hover (a hand law: the tables hold no edgewise flow)."""
        d = self.d
        if not self.glauert:
            j = max(axial, 0) / (w / (2 * math.pi) * d.diameter)
            return d.kappa * d.kt * w * w * table(d.rpm, d.rpm_torque, w * 30 / math.pi) * table(d.j, d.j_torque, j)
        induced = thrust * self.lam * self.r
        profile = (d.kappa - self.lam_h * self.r) * d.kt * w * w
        return induced + profile


class Flight:
    """The drone in a vertical plane (x forward, z up), tilt phi nose down, four equal rotors. Drag: the body's box and the
    coil's cylinder (Aero's law) on the body-frame velocity, the rotors' H-force on the in-plane speed."""

    def __init__(self, d, payload, glauert, volts=21.0):
        self.d, self.m = d, d.mass(payload)
        self.rot = Rotors(d, glauert)
        self.volts = volts                          # the bus under the hover's load (derived from the sim's hover duty, assumed held)

    def forces(self, w, vx, vz, phi):
        d = self.d
        s, c = math.sin(phi), math.cos(phi)
        # body axes: forward f = (c, -s), up u = (s, c) in (x, z)
        vf, vu = vx * c - vz * s, vx * s + vz * c
        t = 4 * self.rot.thrust(w, vu, abs(vf))
        q = 0.5 * RHO * d.cd
        coil_f = math.pi / 4 * d.coil_d ** 2
        coil_u = d.coil_l * d.coil_d
        flux = (d.area[2] + coil_f) * abs(vf) + (d.area[1] + coil_u) * abs(vu)
        df, du = -q * flux * vf, -q * flux * vu
        df -= 4 * d.h * (w / d.ref_w) * vf
        fx = t * s + df * c + du * s
        fz = t * c - df * s + du * c - self.m * G
        return fx, fz, t

    def duty(self, w, vx, vz, phi):
        _, _, t = self.forces(w, vx, vz, phi)
        s, c = math.sin(phi), math.cos(phi)
        q = self.rot.torque(w, vx * s + vz * c, abs(vx * c - vz * s), t / 4)
        return (w * self.d.ke + (q / self.d.ke + self.d.i0) * self.d.res) / self.volts

    def speed_at(self, duty, vx, vz, phi, w0):
        """The rotors' speed at a held duty (the motor's torque balance, quasi-static: its lag is 50 ms)."""
        lo, hi = 0.8 * w0, 1.25 * w0
        for _ in range(22):
            mid = 0.5 * (lo + hi)
            if self.duty(mid, vx, vz, phi) < duty:
                lo = mid
            else:
                hi = mid
        return 0.5 * (lo + hi)

    def trim(self, phi):
        """Level flight at tilt phi: the speed and the rotors' speed with no net force."""
        v, w = 5.0, 800.0
        for _ in range(200):
            fx, fz, _ = self.forces(w, v, 0, phi)
            w *= (1 - 0.3 * fz / (self.m * G))
            v = max(v + 0.3 * fx / self.m * 3, 0)
        return v, w

    def hover(self):
        w = 800.0
        for _ in range(100):
            _, fz, _ = self.forces(w, 0, 0, 0)
            w *= (1 - 0.3 * fz / (self.m * G))
        return w

    def tilt_for_speed(self, v):
        lo, hi = 0.0, math.radians(60)
        for _ in range(50):
            mid = 0.5 * (lo + hi)
            vt, _ = self.trim(mid)
            if vt < v:
                lo = mid
            else:
                hi = mid
        return 0.5 * (lo + hi)


def switch_climb(f, phi0, estimator, t_end=5.0, vx0=None, hold_w=False):
    """ANGLE switched on at t = 0 from level flight at tilt phi0 with the stick centred and the throttle held. The angle loop:
    rate = ANGLE_GAIN x (0 - est), through a 60 ms first-order rate loop (assumed; the PT3 at 50 Hz and the rate loop's own
    lag). The estimator (imu.c's Mahony in the plane): the estimate's error follows the specific force's lean at DCM_KP while
    |f| is inside the gate. Returns rows (t, height, climb rate, true tilt deg, thrust over weight)."""
    if vx0 is None:
        vx, w = f.trim(phi0)
    else:
        vx = vx0
        w = f.hover()
        for _ in range(100):
            _, fz, _ = f.forces(w, vx, 0, phi0)
            w *= (1 - 0.3 * fz / (f.m * G))
    duty = f.duty(w, vx, 0, phi0)
    dt, t = 0.001, 0.0
    x = z = vz = 0.0
    phi, rate, err = phi0, 0.0, 0.0     # err: true tilt less the estimate
    rows, nxt = [], 0.0
    while t <= t_end + 1e-9:
        if not hold_w:
            w = f.speed_at(duty, vx, vz, phi, w) if int(round(t / dt)) % 10 == 0 else w
        fx, fz, thrust = f.forces(w, vx, vz, phi)
        if t >= nxt - 1e-9:
            rows.append((t, z, vz, math.degrees(phi), thrust / (f.m * G), vx))
            nxt += 0.5
        ax, az = fx / f.m, fz / f.m
        if estimator:
            # specific force in the world (x forward, z up): (ax, az + g); its lean forward of the vertical
            mag = math.hypot(ax, az + G) / G
            lean = math.atan2(ax, az + G)
            if ACC_GATE[0] < mag < ACC_GATE[1]:
                # the measured up, in the body, sits (phi - lean) aft of the body's axis; the estimate puts it (phi - err) aft
                err += DCM_KP * math.sin(lean - err) * dt
        est = phi - err
        want = math.radians(ANGLE_GAIN * (0 - math.degrees(est)))
        rate += (want - rate) * dt / 0.06
        phi += rate * dt
        vx += ax * dt
        vz += az * dt
        x += vx * dt
        z += vz * dt
        t += dt
    return rows, duty, vx


def angle_hold(f, target_deg, level_error_deg, t_end, thrust=None, wind=0.0, height_held=False, truth=False):
    """ANGLE from the hover with the stick asking target_deg (forward +), the board's level off by level_error_deg (it calls
    the drone level when it truly leans that far forward), in a wind (m/s, + from behind). The throttle is held at the hover's
    duty; or the rotors at the speed that makes thrust x the weight; or the height is held (the pilot's throttle: the rotors'
    speed that leaves no vertical acceleration). The estimator as in switch_climb: the true tilt less the estimate follows the
    specific force's lean plus the level error at DCM_KP inside the gate; truth levels to the true attitude (the known-wrong).
    Returns {step: (x, vx, z, true tilt deg, vz, mean sideways acceleration since the start, sideways acceleration now, |f| in
    g, estimated tilt deg)} each millisecond."""
    wh = f.hover()
    w = wh if thrust is None else wh * math.sqrt(thrust)
    duty = f.duty(wh, 0, 0, 0)
    eps = math.radians(level_error_deg)
    phi, err, rate = eps, eps, 0.0
    x = z = vx = vz = 0.0
    out = {}
    dt = 0.001
    for i in range(1, int(round(t_end / dt)) + 1):
        if height_held:
            if i % 5 == 1:
                lo, hi = 0.7 * w, 1.4 * w
                for _ in range(22):
                    mid = 0.5 * (lo + hi)
                    if f.forces(mid, vx - wind, vz, phi)[1] < 0:
                        lo = mid
                    else:
                        hi = mid
                w = 0.5 * (lo + hi)
        elif thrust is None and i % 10 == 1:
            w = f.speed_at(duty, vx - wind, vz, phi, w)
        fx, fz, _ = f.forces(w, vx - wind, vz, phi)
        ax, az = fx / f.m, fz / f.m
        mag = math.hypot(ax, az + G) / G
        lean = math.atan2(ax, az + G)
        if ACC_GATE[0] < mag < ACC_GATE[1]:
            err += DCM_KP * math.sin(lean + eps - err) * dt
        est = phi - (eps if truth else err)
        want = math.radians(ANGLE_GAIN * (target_deg - math.degrees(est)))
        rate += (want - rate) * dt / 0.06
        phi += rate * dt
        vx += ax * dt
        vz += az * dt
        x += vx * dt
        z += vz * dt
        out[i] = (x, vx, z, math.degrees(phi), vz, vx / (i * dt), ax, mag, math.degrees(est))
    return out


def load_lean(moment, per_unit, inertia, kp, ki, angle, wound=0.0):
    """An off-centre load's moment (N m) stepped onto the hovering drone at liftoff, the I term at zero: the rate loop's P and
    I (PID units per deg/s and per deg) on the roll rate, under the level loop's ANGLE_GAIN when angle, the stick centred. No D
    term, no motor lag (their corner is far above the 0.2 Hz of this). Returns (peak lean deg, lean at 3 s, the lean's
    integral deg s over 5 s, the time the lean falls to 1/e of its peak after it). wound: the I term at the start, PID units
    (what an armed idle wound into it)."""
    th = w = 0.0
    i_term = wound
    dt, t = 0.00025, 0.0
    peak = t_peak = area = 0.0
    t_e = None
    at3 = 0.0
    while t < 5.0:
        setpoint = ANGLE_GAIN * (0 - th) if angle else 0.0
        e = setpoint - w
        i_term += ki * e * dt
        u = kp * e + i_term
        w += math.degrees((u * per_unit + moment) / inertia) * dt
        th += w * dt
        t += dt
        area += th * dt
        if th > peak:
            peak, t_peak = th, t
        elif t_e is None and th < peak / math.e:
            t_e = t - t_peak
        if abs(t - 3.0) < dt / 2:
            at3 = th
    return peak, at3, area, t_e


def switch_after_push(f, tilt_deg, seconds):
    """Acro: tilt_deg held for seconds from the hover with the height held, the estimate running at its acro rate with the
    same gain; then ANGLE with the stick centred and the throttle as it was. Returns (the estimate's tilt at the switch, the
    true tilt 1 s and 3 s after it)."""
    phi = math.radians(tilt_deg)
    w = f.hover()
    vx = vz = err = 0.0
    dt = 0.001
    for i in range(int(round(seconds / dt))):
        if i % 5 == 0:
            lo, hi = 0.7 * w, 1.4 * w
            for _ in range(22):
                mid = 0.5 * (lo + hi)
                if f.forces(mid, vx, 0, phi)[1] < 0:
                    lo = mid
                else:
                    hi = mid
            w = 0.5 * (lo + hi)
        fx, _, _ = f.forces(w, vx, 0, phi)
        ax = fx / f.m
        mag = math.hypot(ax, G) / G
        if ACC_GATE[0] < mag < ACC_GATE[1]:
            err += DCM_KP * math.sin(math.atan2(ax, G) - err) * dt
        vx += ax * dt
    est_at = math.degrees(phi - err)
    rate = 0.0
    out = {}
    for i in range(1, 3001):
        fx, fz, _ = f.forces(w, vx, vz, phi)
        ax, az = fx / f.m, fz / f.m
        mag = math.hypot(ax, az + G) / G
        if ACC_GATE[0] < mag < ACC_GATE[1]:
            err += DCM_KP * math.sin(math.atan2(ax, az + G) - err) * dt
        want = math.radians(ANGLE_GAIN * (0 - math.degrees(phi - err)))
        rate += (want - rate) * dt / 0.06
        phi += rate * dt
        vx += ax * dt
        vz += az * dt
        out[i] = math.degrees(phi)
    return est_at, out[1000], out[3000]


def main():
    path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "..", "assets-src", "drone", "drone.json")
    d = Drone(load(path))
    kp, ki = PTERM_SCALE * P_ROLL, ITERM_SCALE * I_ROLL

    print("== 1. the stick's angle in ANGLE (rates 50 / 250 deg/s, expo 0.45, deadband 4; angle_limit 45) ==")
    print(f"slope at the centre: {ANGLE_LIMIT * CENTRE / MAX_RATE:.1f} deg a full stick's worth; angle loop {ANGLE_GAIN:.1f} deg/s per deg, time constant {1 / ANGLE_GAIN:.2f} s")
    for a in (0.4, 1.2, 2.5, 5.9, 10, 20, 30, 45):
        print(f"  {a:5.1f} deg  <- stick {100 * stick_for(a):5.1f} %")
    for s in (0.25, 0.5, 0.75, 1.0):
        print(f"  stick {100 * s:3.0f} % -> {angle_of(s):5.1f} deg")

    print("\n== 2. the mass, the hover and the tilt a speed needs, by the load (full spool) ==")
    hovers = {}
    for p in (0.0, 0.8, 2.0, 3.0):
        f = Flight(d, p, True)
        w = f.hover()
        duty = f.duty(w, 0, 0, 0)
        mixer = (duty - 0.055) / 0.945
        hovers[p] = (f.m, w, mixer)
        line = f"  load {p:.1f} kg: {f.m:.2f} kg, hover {w * 30 / math.pi:5.0f} rpm, mixer throttle {100 * mixer:4.1f} % (hand; the sim's LiftoffTests 39.1 / 51.5 % at 0 / 2 kg)"
        tilts = []
        for v in (5, 10, 15, 20):
            th = f.tilt_for_speed(v)
            tilts.append(f"{v} m/s {math.degrees(th):4.1f} deg (stick {100 * stick_for(math.degrees(th)):3.0f} %)")
        print(line)
        print("      level speed needs: " + "; ".join(tilts))
    f48 = Flight(d, 4.8 - d.mass(0), True)
    v, _ = f48.trim(math.radians(22.7))
    print(f"  check: 4.8 kg at 22.7 deg trims at {v:.1f} m/s (the sim flies 20.6, D-058)")

    print("\n== 3. less throttle, more stick: the tilt for 1 m/s2 sideways, by the thrust held ==")
    print("  thrust over weight | tilt | ANGLE stick | acro: stick for that tilt in 0.5 s")
    for k in (1.2, 1.0, 0.8, 0.6, 0.4, 0.25):
        s = 1.0 / (k * G)
        if s >= 1:
            print(f"  {k:4.2f}  not reachable")
            continue
        th = math.degrees(math.asin(s))
        note = "" if th <= ANGLE_LIMIT else "  (past angle_limit)"
        print(f"  {k:4.2f} | {th:5.1f} deg | {100 * stick_for(min(th, ANGLE_LIMIT)):5.1f} %{note} | {100 * stick_for_rate(th / 0.5):5.1f} %")

    print("\n== 4. the loop's authority against the hover throttle (airmode off: mix x (0.5 + throttle) below 0.5) ==")
    lever = abs(d.hub[0])
    for p in (0.0, 0.8, 2.0, 3.0):
        m, w, mixer = hovers[p]
        f = Flight(d, p, True)
        dw = 1.0
        dduty = (f.duty(w + dw, 0, 0, 0) - f.duty(w - dw, 0, 0, 0)) / (2 * dw)
        dthrust = (f.rot.thrust(w + dw, 0, 0) - f.rot.thrust(w - dw, 0, 0)) / (2 * dw)
        slope = dthrust / dduty                      # N per unit duty, one rotor
        transition = 0.5 + mixer if mixer < 0.5 else 1.0
        moment = 4 * lever * slope * 0.945 / 1000 * transition      # N m per PID unit, roll
        inertia = d.inertia_roll(p)
        tpa = 1 - 0.65 / 0.65 * max(mixer - 0.35, 0)
        print(f"  load {p:.1f} kg: throttle {100 * mixer:4.1f} %, {slope:5.1f} N per duty a rotor, transition x{transition:.2f}, "
              f"{1000 * moment:5.2f} mN.m per PID unit, I_roll {inertia:.4f} -> {math.degrees(moment / inertia):5.2f} deg/s2 per unit; TPA on D x{tpa:.2f}")


    print("  the throttle eased in flight (2 kg load): the same loop on slower rotors")
    m, w, mixer = hovers[2.0]
    f = Flight(d, 2.0, True)
    base = None
    for k in (1.0, 0.8, 0.6, 0.4, 0.25):
        wk = w * math.sqrt(k)
        dduty = (f.duty(wk + 1, 0, 0, 0) - f.duty(wk - 1, 0, 0, 0)) / 2
        dthrust = (f.rot.thrust(wk + 1, 0, 0) - f.rot.thrust(wk - 1, 0, 0)) / 2
        mix = (f.duty(wk, 0, 0, 0) - 0.055) / 0.945
        transition = 0.5 + mix if mix < 0.5 else 1.0
        moment = 4 * lever * dthrust / dduty * 0.945 / 1000 * transition
        base = base or moment
        print(f"    thrust {k:4.2f} of the weight: throttle {100 * mix:4.1f} %, transition x{transition:.2f}, {1000 * moment:5.2f} mN.m per PID unit, x{moment / base:.2f} of the hover's")

    print("\n== 5. the climb at the switch (2 kg load, stick centred, throttle held), three routes ==")
    routes = (("T: the props' axial tables (thrust and torque), the motor's balance", False, False),
              ("R: the same tables, the rotors' speed held", False, True),
              ("G: Glauert, the levelled disc's gain, the motor's balance", True, False))
    span = {}
    for label, glauert, hold in routes:
        f = Flight(d, 2.0, glauert)
        print(f"  route {label}")
        for deg, vx0 in ((10, None), (22.7, None), (30, 5.0), (45, 5.0)):
            rows, duty, v0 = switch_climb(f, math.radians(deg), True, vx0=vx0, hold_w=hold)
            geo = 1 / math.cos(math.radians(deg)) - 1
            start = f.trim(math.radians(deg))[0] if vx0 is None else vx0
            tw = rows[1][4]
            s = f"    from {deg:4.1f} deg at {start:4.1f} m/s (geometric {G * geo:4.2f} m/s2): "
            s += "; ".join(f"{r[0]:.0f} s {r[1]:5.1f} m {r[2]:4.1f} m/s" for r in rows if abs(r[0] - round(r[0])) < 1e-6 and r[0] > 0)
            print(s)
            print("       thrust over weight at 0.5 s %.2f (the geometric part is %.0f %% of the excess), tilt at 1 / 2 / 3 s %.1f / %.1f / %.1f deg (the estimator's lean back)" %
                  (tw, 100 * geo / (tw - 1), rows[2][3], rows[4][3], rows[6][3]))
            lo = span.setdefault(deg, [9e9, -9e9, 9e9, -9e9, 9e9, -9e9])
            for k, v in ((0, tw), (2, rows[6][1]), (4, 100 * geo / (tw - 1))):
                lo[k], lo[k + 1] = min(lo[k], v), max(lo[k + 1], v)
    for deg, v in span.items():
        lo, hi = min(v[2], REVIEW_HEIGHT_3S[deg][0]), max(v[3], REVIEW_HEIGHT_3S[deg][1])
        print(f"  span from {deg:4.1f} deg: thrust over weight {v[0]:.2f}-{v[1]:.2f}, height at 3 s {v[2]:.1f}-{v[3]:.1f} m (with the review's own model {lo:.1f}-{hi:.1f}), "
              f"geometric share {v[4]:.0f}-{v[5]:.0f} %; bands a third wider each side: {lo / 1.5:.1f}-{hi * 4 / 3:.1f} m, thrust over weight {1 + (v[0] - 1) / 1.5:.2f}-{1 + (v[1] - 1) * 4 / 3:.2f}")

    print("\n== 6. the estimator under a held acceleration (imu.c: Kp 0.25, gate 0.9-1.1 g) ==")
    for c in (10, 20, 24, 30):
        mag = 1 / math.cos(math.radians(c))
        inside = ACC_GATE[0] < mag < ACC_GATE[1]
        creep = math.degrees(DCM_KP * math.sin(math.radians(c))) if inside else 0
        print(f"  holding {c} deg level from rest: |f| {mag:.3f} g, {'trusted' if inside else 'ignored'}; the true tilt creeps {creep:.1f} deg/s past the stick's at first")
    print(f"  the gate's edge at rest: acos(1 / 1.1) = {math.degrees(math.acos(1 / 1.1)):.1f} deg of tilt; moving, |f| = g sqrt(1 + (tan(tilt) - drag / weight)^2), so the edge moves out with the speed")
    fg = Flight(d, 2.0, False)
    for deg in (20.6, 30.0):
        r = angle_hold(fg, deg, 0.0, 6.0, height_held=True)
        print(f"  the stick at {deg:.1f} deg from the hover, the height held: true tilt at 1 / 2 / 3 / 6 s {r[1000][3]:.1f} / {r[2000][3]:.1f} / {r[3000][3]:.1f} / {r[6000][3]:.1f} deg, "
              f"|f| {r[1000][7]:.3f} / {r[2000][7]:.3f} / {r[3000][7]:.3f} / {r[6000][7]:.3f} g, {r[3000][1]:.1f} m/s at 3 s")
    r = angle_hold(fg, 20.6, 0.0, 6.0)
    print(f"  the stick at 20.6 deg, the throttle held: true tilt at 1 / 2 / 3 / 6 s {r[1000][3]:.1f} / {r[2000][3]:.1f} / {r[3000][3]:.1f} / {r[6000][3]:.1f} deg, |f| {r[3000][7]:.3f} g at 3 s")
    r = angle_hold(fg, 20.6, 0.0, 3.0, truth=True)
    print(f"  the known-wrong, levelling to the truth: {r[3000][3]:.1f} deg at 3 s, {-r[3000][2]:.1f} m lost, sinking {-r[3000][4]:.1f} m/s")
    print(f"  a gyro offset of 0.1 deg/s (0.005 deg/s/K x 20 K, published tempco) leans the estimate {0.1 / DCM_KP:.2f} deg")
    for tilt, secs in ((20.0, 1.0), (20.0, 2.0), (10.0, 3.0)):
        est, t1, t3 = switch_after_push(fg, tilt, secs)
        print(f"  acro, {tilt:.0f} deg held {secs:.0f} s with the height held, then ANGLE with the stick centred: the estimate reads {est:.1f} deg at the switch; "
              f"the true tilt is {t1:.1f} deg 1 s after it and {t3:.1f} deg 3 s after")

    print("\n== 7. the off-centre load alone (2 kg load, hover): a lean and a kick at liftoff, not a pull ==")
    m, w, mixer = hovers[2.0]
    f = Flight(d, 2.0, True)
    dw = 1.0
    slope = ((f.rot.thrust(w + dw, 0, 0) - f.rot.thrust(w - dw, 0, 0)) / (f.duty(w + dw, 0, 0, 0) - f.duty(w - dw, 0, 0, 0)))
    per_unit = 4 * lever * slope * 0.945 / 1000
    inertia = d.inertia_roll(2.0)
    print(f"  the cascade is a PID on the angle: P = {ANGLE_GAIN:.0f} kp + ki = {ANGLE_GAIN * kp + ki:.2f} units/deg, I = {ANGLE_GAIN:.0f} ki = {ANGLE_GAIN * ki:.2f} units/deg/s, "
          f"time constant kp / ki + 1 / {ANGLE_GAIN:.0f} = {kp / ki + 1 / ANGLE_GAIN:.2f} s")
    for off in (0.002, 0.005, 0.010, 0.020):
        moment = m * G * off
        u = moment / per_unit
        peak, at3, area, t_e = load_lean(moment, per_unit, inertia, kp, ki, True)
        apeak, a3, _, _ = load_lean(moment, per_unit, inertia, kp, ki, False)
        print(f"  CoM {1000 * off:4.0f} mm off: {moment:.2f} N.m, {u:5.1f} PID units for the I term; ANGLE leans {peak:.2f} deg at most (quasi-static {u / (ANGLE_GAIN * kp + ki):.2f}), "
              f"{at3:.3f} deg at 3 s, leaving {G * math.radians(area):.2f} m/s; acro leans {a3:.2f} deg and keeps it ({G * math.tan(math.radians(a3)):.2f} m/s2) until the stick takes it out")
    bottle = 2.0 / m
    print(f"  build.placement's bottle bound (5 mm across, 15 mm along) moves the CoM {1000 * 0.005 * bottle:.1f} and {1000 * 0.015 * bottle:.1f} mm")
    print("  the same lean and kick return after each throttle chop below min_check: airmode off holds the I term at zero there")
    # the arms' bend tilts each rotor's thrust inward; unequal thrusts leave a net tilt, away from the heavy side
    ei = 55e9 * 0.025 * 0.006 ** 3 / 12
    slope_per_n = 0.18 ** 2 / (2 * ei)
    for off in (0.005, 0.020):
        dthr = m * G * off / (4 * lever)
        thrust = m * G / 4
        net = 0.7071 * 8 * slope_per_n * thrust * dthr
        print(f"  the arms' bend ({math.degrees(slope_per_n * thrust):.2f} deg at the hover) under a {1000 * off:.0f} mm offset tilts the net thrust {math.degrees(net / (m * G)):.3f} deg")
    for sink in (1, 3, 5):
        print(f"  a level taken with the load on, one side {sink} mm lower across the 284 mm leg track: {math.degrees(math.atan(sink / 284.4)):.2f} deg toward the heavy side")

    print("\n== 8. the level error's pull (ANGLE, stick centred, throttle at the hover's) and the stick that holds it ==")
    f = Flight(d, 2.0, False)
    for name, eps, secs in (("balanced, up to", 0.4, 36.0), ("light, up to", 1.2, 30.0), ("tangible, up to", 2.5, 26.0), ("the median balanced flight", 0.2, 38.0)):
        a = G * math.tan(math.radians(eps))
        r = angle_hold(f, 0.0, eps, secs)
        peak = max(r, key=lambda i: r[i][3])
        vmax = max(r, key=lambda i: r[i][1])
        end = f.trim(math.radians(eps))[0]
        print(f"  {name} {eps:.1f} deg: g tan = {a:.3f} m/s2; flown mean over the first 1 / 2 s {r[1000][5]:.3f} / {r[2000][5]:.3f} m/s2; the lean "
              f"x{r[1000][3] / eps:.2f} / x{r[3000][3] / eps:.2f} / x{r[5000][3] / eps:.2f} / x{r[10000][3] / eps:.2f} at 1 / 3 / 5 / 10 s, "
              f"at most x{r[peak][3] / eps:.1f} after {peak / 1000:.0f} s")
        print(f"      left alone 3 / 5 / 10 s: {r[3000][0]:.1f} / {r[5000][0]:.1f} / {r[10000][0]:.1f} m and {r[3000][1]:.2f} / {r[5000][1]:.2f} / {r[10000][1]:.2f} m/s; "
              f"the speed tops at {r[vmax][1]:.1f} m/s after {vmax / 1000:.0f} s and ends at {end:.1f} m/s, where the drag is the pull; held by {100 * stick_for(eps):.1f} % of right stick")
    r = angle_hold(f, -1.2, 1.2, 5.0)
    print(f"  the stick holding 1.2 deg against a 1.2 deg error: {r[5000][1] - r[1000][1]:.3f} m/s gained from 1 s to 5 s")
    for v in (1.0, 2.0, 3.0):
        r = angle_hold(f, 0.0, 0.0, 3.0, wind=-v)
        fx, _, _ = f.forces(f.hover(), v, 0, 0)
        print(f"  a level drone in a {v:.0f} m/s breeze: pushed {-fx / f.m:.3f} m/s2 at first, as a lean of {math.degrees(math.atan(-fx / f.m / G)):.2f} deg would; "
              f"flown mean over the first second {-r[1000][5]:.3f} m/s2, leaning {-r[3000][3]:.2f} deg downwind at 3 s")
    for eps in (0.4, 1.2, 2.5):
        rate_i = ki * ANGLE_GAIN * eps
        kicks = [load_lean(0.0, per_unit, inertia, kp, ki, True, wound=rate_i * secs)[0] for secs in (1.0, 3.0)]
        print(f"  armed and idling above min_check on level ground with a {eps:.1f} deg level error: {ANGLE_GAIN * eps:.1f} deg/s asked, the I term winding {rate_i:.0f} units/s; "
              f"lifting off after 1 / 3 s of it ({rate_i:.0f} / {rate_i * 3:.0f} units) leans the drone a further {kicks[0]:.1f} / {kicks[1]:.1f} deg into the pull for {kp / ki + 1 / ANGLE_GAIN:.2f} s")

    print("\n== 9. the switch's own demand (pid.c pidLevel through the 50 Hz PT3) ==")
    for err in (5, 22.7, 45, 90, 180):
        rate = ANGLE_GAIN * err
        p = kp * rate
        print(f"  {err:5.1f} deg from level: {rate:5.0f} deg/s asked, P {p:6.0f} PID units{' (the PID sum is held to 500)' if p > 500 else ''}")
    k = 1.961459177 * 2 * math.pi * ATTITUDE_CUTOFF_HZ / 4000
    k = k / (k + 1)
    y = [0.0, 0.0, 0.0]
    n = 0
    while y[2] < 0.9:
        y[0] += k * (1 - y[0]); y[1] += k * (y[0] - y[1]); y[2] += k * (y[1] - y[2]); n += 1
    print(f"  the PT3 at {ATTITUDE_CUTOFF_HZ:.0f} Hz reaches 90 % of a step in {n / 4:.1f} ms ({n} loops)")
    print(f"  I-term relax in ANGLE holds the I term while the setpoint's high-pass is over {0.2 * ITERM_RELAX_THRESHOLD:.0f} deg/s")

    print("\n== 10. the rest of the mode (2 kg load unless said) ==")
    f = Flight(d, 2.0, True)
    for deg in (10, 20.6, 45):
        r = angle_hold(f, deg, 0.0, 3.0)
        phi = math.radians(deg)
        print(f"  the stick held at {deg:4.1f} deg from the hover, throttle held (geometric {-G * (1 - math.cos(phi)):5.2f} m/s2 at that tilt): after 1 / 2 / 3 s "
              f"{r[1000][2]:5.1f} / {r[2000][2]:5.1f} / {r[3000][2]:5.1f} m, sinking {-r[3000][4]:4.1f} m/s, moving {r[3000][1]:4.1f} m/s, "
              f"the true tilt {r[1000][3]:4.1f} / {r[2000][3]:4.1f} / {r[3000][3]:4.1f} deg")
    for k, deg in ((1.0, 5.9), (0.6, 9.8), (0.4, 14.8)):
        r = angle_hold(f, deg, 0.0, 2.0, thrust=k)
        hit = min(i for i in r if r[i][3] >= deg - 0.05) if any(r[i][3] >= deg - 0.05 for i in r) else None
        inside = ACC_GATE[0] < k < ACC_GATE[1]
        print(f"  thrust {k:.1f} of the weight, the stick at {deg:.1f} deg: |f| {k:.1f} g, the accelerometer {'trusted' if inside else 'ignored'}; "
              f"the true tilt at 1 / 2 s {r[1000][3]:.1f} / {r[2000][3]:.1f} deg, sideways {r[1000][6]:.2f} / {r[2000][6]:.2f} m/s2 then")
    for p in (0.0, 2.0, 3.0):
        fl = Flight(d, p, True)
        v45, w45 = fl.trim(math.radians(ANGLE_LIMIT))
        print(f"  load {p:.1f} kg: the level speed at angle_limit {ANGLE_LIMIT:.0f} deg is {v45:4.1f} m/s, the rotors at {w45 * 30 / math.pi:5.0f} rpm, mixer throttle {100 * (fl.duty(w45, v45, 0, math.radians(ANGLE_LIMIT)) - 0.055) / 0.945:4.1f} %")
        leans = []
        for wind in (5, 8, 12):
            th = fl.tilt_for_speed(wind)
            leans.append(f"{wind} m/s {math.degrees(th):4.1f} deg ({100 * stick_for(math.degrees(th)):3.0f} % stick)")
        print(f"      standing still in a wind needs: " + "; ".join(leans))
    m = f.m
    for pull in (0.2, 0.5, 1.0):
        print(f"  a line's pull of {pull:.1f} N on the level drone: {pull / m:.3f} m/s2, as a lean of {math.degrees(math.atan(pull / (m * G))):.2f} deg")
    slope = 5.0
    print(f"  armed on a {slope:.0f} deg slope with the throttle above min_check: {ANGLE_GAIN * slope:.0f} deg/s asked, P {kp * ANGLE_GAIN * slope:.0f} units, "
          f"the I term growing {ki * ANGLE_GAIN * slope:.0f} units/s, at its 400 limit in {400 / (ki * ANGLE_GAIN * slope):.1f} s")


    print("\n== 11. small sums the design and the specs quote ==")
    for name, on, rest in (("a two-position switch", 1811, 172), ("a three-position switch's middle", 992, 172), ("its end, through the middle", 1811, 172), ("its end, from the middle", 1811, 992)):
        half = abs(on - rest) / 4
        lo, hi = on - half, on + half
        outer = on > 172 + 0.75 * (1811 - 172) or on < 172 + 0.25 * (1811 - 172)
        print(f"  {name}: on at {on}, rest {rest}: the window is {lo:.0f} to {'the end' if outer and on > rest else f'{hi:.0f}'}; "
              f"172 {'on' if lo <= 172 <= hi else 'off'}, 992 {'on' if lo <= 992 <= hi else 'off'}, 1811 {'on' if lo <= 1811 else 'off'}")
    print(f"  the failsafe's landing from a 20 deg bank: {20 * math.exp(-(1.0 - 0.07) / (1 / ANGLE_GAIN)):.1f} deg left when failsafe_off_delay's 1.0 s ends "
          f"(0.07 s of lag, then the level loop's {1 / ANGLE_GAIN:.2f} s), {20 * math.exp(-(2.0 - 0.07) / (1 / ANGLE_GAIN)):.2f} deg after 2 s")
    for share, tol in ((0.70, 1.5), (0.25, 1.5), (0.05, 0.7), (0.125, 1.5)):
        sigma = 100 * math.sqrt(share * (1 - share) / 10000)
        print(f"  a share of {100 * share:.1f} % over 10 000 seeds: sigma {sigma:.2f} points, the tolerance {tol} is {tol / sigma:.1f} sigma")
    for name, v in (("the level's sources, root-sum-square", math.sqrt(1 + 0.4 ** 2 + 0.17 ** 2 + 0.5 ** 2 + 0.3 ** 2 + 0.1 ** 2)), ("their plain sum", 1 + 0.4 + 0.17 + 0.5 + 0.3 + 0.1)):
        print(f"  {name}: {v:.2f} deg")
    print(f"  yaw at a 20 deg target: x cos = {math.cos(math.radians(20)):.2f}, the other axis takes sin = {math.sin(math.radians(20)):.2f}; without the earth reference the level loop lags it by {100 * math.sin(math.radians(20)) / ANGLE_GAIN:.1f} deg at 100 deg/s")


if __name__ == "__main__":
    main()
