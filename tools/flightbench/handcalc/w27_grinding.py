"""Hand numbers for w27-pilot-flight 1.6: grinding props wear, load and heat their motors (docs/reviews/w27-grinding.md).

It prints every number the note states and every literal the units' tests assert, from drone.json and surfaces.json as they
are (so it is re-run when 1.3d part 2 puts three blades in the blade sheet: BLADES below reads props.blades) and from the
ESC firmwares' published constants, read from their source (the note's section 3 gives each line):

  1. the firmwares' power limits against the rotor's speed, the start and what a held rotor draws until its ESC stops;
  2. the motor's torque against speed under those limits (the hump), on the cells' bus;
  3. a blade at rest on soil: the depth it sinks to under a load, and the torque a start needs to turn the prop on its tips;
  4. a turning rotor milling its groove: the volume a sink or a slide brings in, its work, the speed and current it settles
     at or the collapse, beside a pass without the groove's memory (the known-wrong); then the works and volumes of its unit's
     tests (1.6d), and the rotor on its way down, its own inertia in it, its soil taken evenly and pass by pass;
  5. the motor's heat, MotorHealth's two nodes by hand: the hover, full throttle, the start and the grind's points, the time
     to each limit;
  6. full throttle against the ESC's 60 A: the current as the cells polarise, and the board's heat (its FETs assumed);
  7. the sand's wear at the grind's points.

It flies nothing and is no part of the sim. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_grinding.py
"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import air as A          # noqa: E402  drone.json's motor and props, the tables' readers
import cell_model as CM  # noqa: E402  the cells' circuit (w26-air-and-battery 1.2)

SPEC = A.SPEC
SURF = json.loads((A.ROOT / "assets-src/surfaces.json").read_text(encoding="utf-8"))
RPM = A.RPM
KT, R, I0, RW20 = A.KT, A.R_MOTOR, A.I0, A.R_WINDING
ALPHA = A.COPPER
MOTOR, INSIDE = A.MOTOR, A.INSIDE
POLE_PAIRS = MOTOR["magnet_poles"]["value"] // 2
J_ROTOR = MOTOR["rotor_inertia_kg_m2"]["value"]
RADIUS = A.PROPS["diameter_m"] / 2
BLADES = A.PROPS["blades"]
BL = {k: v["value"] for k, v in SPEC["props"]["blade"].items() if isinstance(v, dict) and "value" in v}
PAYLOAD = 1.7                                      # pilot: the saved setup's cargo, kg
MASS = A.DRY + PAYLOAD
T_AIR = 15.0                                       # P: the reference air (ContactSpec.AirTemperature)


def section(title):
    print("\n" + title)
    print("-" * len(title))


# --- 1. the firmwares (BLHeli_S 16.7, bitdump/BLHeli; Bluejay 0.20 and 0.21, bird-sanctuary/bluejay) -------------------------
TICK = 0.5e-6          # P: Comm_Period4x counts timer 2 in 0.5 µs (halved on the 48 MHz MCU: calc_next_comm_period)
T3_HI = 64e-6          # P: timer 3's high byte on the 48 MHz MCU, 256 × 0.25 µs ("TMR3H, #-(8 SHL IS_MCU_48MHZ): ~1 ms")
STARTUP_COMMS = 24     # P: "subb A, #24": the startup phase's commutations
# P: Initial_Run_Rot_Cntd is set to 12 and counted down once an electrical revolution (one run loop each), the first time by the
# startup's own last revolution, in the pass of run6 that ends the startup: Bluejay.asm 0.21.0, startup_phase_done (921) falls into
# initial_run_phase (925-935); BLHeli_S.asm 16.7, run6's direct startup (4433-4438) jumps to normal_run_checks (4451-4467). So 11 more.
INITIAL_REVS = 12 - 1
EXIT_H = 0xF0          # P: run6_check_speed, "Default minimum speed"

FIRMWARES = {
    # beg: Pwm_Limit_Beg of 255; slope: Low_Rpm_Pwr_Slope; init: the initial run's (numerator, slope); stalls: the failed
    # starts that stop the ESC; pause: power off between a stall and the next start, s; ramp: Pwm_Limit's steps of 16 an
    # electrical revolution in the initial run (BLHeli_S's check_voltage_start; Bluejay holds Pwm_Limit at beg until the end);
    # arm: power off between the arm and the first start, s. Bluejay.asm 0.21.0, wait_for_start_nonzero (726-727): 100 ms. BLHeli_S.asm
    # 16.7, wait_for_power_on_nonzero (4000-4001): 100 ms, after wait_for_power_on_no_beep's poll sees the throttle, once every 10 ms
    # (3980-3981), which the arm meets at no known moment: its middle, 5 ms (A). A stall's restart passes neither on Bluejay (1084-1086)
    "BLHeli_S 16.7": dict(beg=25, slope=9, init=(255, 5), stalls=4, pause=0.100 + 0.010 + 0.100, arm=0.005 + 0.100, ramp=True),
    "Bluejay 0.20": dict(beg=25, slope=9, init=(127, 9), stalls=3, pause=0.100, arm=0.100, ramp=False),
    "Bluejay 0.21": dict(beg=5, slope=9, init=(127, 9), stalls=3, pause=0.100, arm=0.100, ramp=False),
    # Bluejay 0.19.2 (0.17.0 to 0.19.2 alike; bird-sanctuary/bluejay at v0.19.2, its one Bluejay.asm): startup power 25 (163), 4 stalls
    # (4617-4620), wait100ms (4622, 4290) and motor_start's own wait1ms (4312); lift: the startup's end sets Pwm_Limit and
    # Pwm_Limit_By_Rpm to 255 (4471-4476) until run 2 next sets the limit by speed (4396), two commutations at the command; boost: 40 of
    # 2,047 on the command a failed start in a row (932-945). drone.json's rule set since w27-pilot-flight 1.10f (D-195).
    "Bluejay 0.19": dict(beg=25, slope=9, init=(127, 9), stalls=4, pause=0.100 + 0.001, arm=0.100 + 0.001, ramp=False, lift=True, boost=40),
}
FLOWN = "Bluejay 0.21"   # the run's limit by speed, the same on every rule set above its floor; drone.json flies "Bluejay 0.19" since D-195


def period4x(rpm):
    """Comm_Period4x, ticks: four commutations of 6·p a revolution, held at 0xFFFF."""
    if rpm <= 0:
        return 0xFFFF
    return min(0xFFFF, 4 / (6 * POLE_PAIRS * rpm / 60) / TICK)


def high(rpm):
    return int(period4x(rpm)) >> 8


def run_limit(fw, rpm, initial=False):
    """Pwm_Limit_By_Rpm of 255 (set_pwm_limit_low_rpm): slope × (255 div Comm_Period4x_H), held to 255 and to Pwm_Limit_Beg."""
    f = FIRMWARES[fw]
    h = high(rpm)
    if h == 0:
        return 255
    num, slope = f["init"] if initial else (255, f["slope"])
    return max(f["beg"], min(255, slope * (num // h)))


def exit_rpm():
    return 4 / (6 * POLE_PAIRS / 60) / TICK / (EXIT_H << 8)


def held_attempt():
    """A start on a held rotor, s: every zero cross times out (Timing.asm: wait_before_zc_scan, comp_check_timeout)."""
    p0 = 0xF000 * TICK                 # initialize_timing
    p = 0xFFFF * TICK                  # two blind commutations pass 0xFFFF: calc_next_comm_startup's extended byte
    blind = lambda q: 2 * (q / 4 + 0x40 * T3_HI) + q / 16     # the startup's timeout, extended once, after the 15° advance
    startup = 2 * blind(p0) + (STARTUP_COMMS - 2) * blind(p)
    one = p / 4 + p / 16 + p / 32 + p / 16                     # timeout, advance, scan delay, commutation wait
    initial = INITIAL_REVS * 6 * one
    normal = p / 16 + p / 32 + p / 16 + 0xFF * T3_HI           # the first normal wait: 15° then the extension's cap
    return startup, initial, normal


def firmware():
    section("1. The ESC's power limits and its start (P: the firmwares' source; D: the numbers on this motor)")
    print(f"  {POLE_PAIRS} pole pairs: Comm_Period4x_H = floor({4 / (6 * POLE_PAIRS / 60) / TICK / 256:.1f} / rpm); "
          f"run mode ends under {exit_rpm():.0f} rpm (Comm_Period4x_H >= 0x{EXIT_H:X})")
    names = list(FIRMWARES)
    print(f"  Pwm_Limit_By_Rpm, % of duty (run / the initial run's {INITIAL_REVS} electrical revolutions; Bluejay's Pwm_Limit also holds its whole "
          "start at the start's limit):")
    print("    rpm      H   " + "   ".join(f"{n:>20s}" for n in names))
    for rpm in (200, 300, 500, 750, 1000, 1500, 2000, 2500, 3000, 3500, 4000, 4500, 4960, 5000, 6000):
        cells = "   ".join(f"{run_limit(n, rpm) / 2.55:9.1f} /{run_limit(n, rpm, True) / 2.55:8.1f}" for n in names)
        print(f"   {rpm:5d}  {high(rpm):4d}   {cells}")
    full = next(r for r in range(100, 9000) if run_limit("BLHeli_S 16.7", r) == 255)
    print(f"  full duty from {full} rpm (H <= 8)")
    s, i, n = held_attempt()
    print(f"  a start on a held rotor: startup {s:.3f} s (24 blind commutations), initial run {i:.3f} s ({INITIAL_REVS * 6}), the first normal "
          f"wait {n:.3f} s: {s + i + n:.2f} s an attempt")
    e, r = bus_at_rest()
    for name, f in FIRMWARES.items():
        d = f["beg"] / 255
        amps = d * e / (R + 0 * r)
        v = e - r * d * amps
        amps = d * v / R
        t = f["stalls"] * (s + i + n) + (f["stalls"] - 1) * f["pause"]
        heat = amps * amps * RW20 * (1 + ALPHA * (T_AIR - 20)) * f["stalls"] * (s + i + n)
        print(f"    {name}: start duty {d * 100:.1f} %, a held rotor draws {amps:.1f} A ({KT * amps:.3f} N·m, {KT * (amps - I0):.3f} past Kt·I0); "
              f"{f['stalls']} failed starts, {f['pause']:.2f} s apart: stopped at {t:.2f} s, {f['arm'] + t:.2f} s from the arm, {heat:.1f} J in the winding "
              f"(+{heat / CW:.1f} K with no path out)")
        if f.get("lift"):
            held_lifted(name, s + i + n, heat / f["stalls"])
    starts()


def held_lifted(name, attempt, start_heat):
    """A held rotor on a firmware that lifts its start's limit at the startup's end: the two blind commutations to run 2 (the initial
    run's timeout each) are driven at the command; and at the idle's command, under the start's limit, each failed start adds its boost."""
    f = FIRMWARES[name]
    e, r = bus_at_rest()
    p = 0xFFFF * TICK
    lifted = 2 * (p / 4 + p / 16 + p / 32 + p / 16)
    rw = RW20 * (1 + ALPHA * (T_AIR - 20))
    print(f"      the startup's end lifts the limit for two commutations, {lifted * 1e3:.1f} ms of each attempt at the command; a held rotor then:")
    for command in (0.405, 0.60, 0.80, 1.00):
        each = []
        for k in range(f["stalls"]):               # each failed start adds its boost to the command, lifted or not
            d = min(1.0, command + k * f["boost"] / 2047)
            amps = d * e / R
            for _ in range(30):
                amps = d * (e - r * d * amps) / R
            each.append(amps)
        joules = [a * a * rw * lifted for a in each]
        total = f["stalls"] * (start_heat - (f["beg"] / 255 * e / R) ** 2 * rw * lifted) + sum(joules)
        print(f"        command {command:5.3f}: " + ", ".join(f"{a:.1f}" for a in each) + f" A ({KT * (each[0] - I0):.2f} N·m past Kt·I0 the first), "
              + ", ".join(f"{j:.1f}" for j in joules) + f" J; {f['stalls']} attempts {total:6.1f} J in the winding (+{total / CW:.0f} K with no path out)")
    tries = [min(f["beg"] / 255, A.IDLE + k * f["boost"] / 2047) for k in range(f["stalls"])]
    amps = [d * e / R for d in tries]
    amps = [d * (e - r * d * a) / R for d, a in zip(tries, amps)]
    print(f"      at the idle's command ({A.IDLE * 2047:.0f} of 2,047) each failed start adds {f['boost']} of 2,047: the starts are tried at "
          + ", ".join(f"{d * 100:.2f} %" for d in tries) + " of duty, " + ", ".join(f"{a:.1f}" for a in amps) + " A, "
          + ", ".join(f"{KT * (a - I0):.3f}" for a in amps) + " N·m past Kt·I0")


def free_start(fw, command, to_rpm, e, r, w0=0.0):
    """A free rotor from w0 (rad/s) on a command: from the arm (0 from a turning rotor), the time its start is over and the time to
    to_rpm, by the firmware's limits (explicit Euler at 0.1 ms; the prop's air torque, Kt·I0 and the bus's first second)."""
    f = FIRMWARES[fw]
    w, angle, t, dt = w0, 0.0, f["arm"] if w0 == 0 else 0.0, 1e-4
    rev = 2 * math.pi
    startup, initial = STARTUP_COMMS / (6 * POLE_PAIRS) * rev, INITIAL_REVS / POLE_PAIRS * rev
    done = None if w0 == 0 else 0.0
    # P: the run's limit is first set in run 2, after its zero cross (set_pwm_limit, Bluejay.asm 845; BLHeli_S.asm 4356), so the start's
    # holds through the run's first commutation (as on a held rotor, whose first normal wait draws the start's current)
    first = rev / (6 * POLE_PAIRS)
    while t < 5 and w * RPM < to_rpm:
        if done is None and angle < startup:
            limit = f["beg"]
        elif w0 == 0 and angle < startup + initial + first:
            if done is None and angle >= startup + initial:
                done = t
            ramp = f["beg"] + 16 * int((angle - startup) / (rev / POLE_PAIRS)) if f["ramp"] else f["beg"]
            limit = min(ramp, run_limit(fw, w * RPM, True))
            if f.get("lift"):   # no Pwm_Limit after the startup, and full for the two commutations before run 2 sets the limit by speed
                limit = 255 if angle < startup + 2 * first else run_limit(fw, w * RPM, True)
        else:
            limit = run_limit(fw, w * RPM)
        d = min(command, limit / 255)
        amps = (d * e - KT * w) / R
        amps = (d * (e - r * d * max(amps, 0)) - KT * w) / R
        torque = KT * amps - (KT * I0 if w > 0 or KT * amps > KT * I0 else KT * amps) - A.k_q(w, 1.0) * w * w
        w = max(0.0, w + dt * torque / J_ROTOR)
        angle += w * dt
        t += dt
    return done, t if w * RPM >= to_rpm else None


def starts():
    e, r = bus_at_rest()
    duty, mixer, amps, w_h, v = hover()
    idle = A.IDLE
    w_idle = next(x for x in range(20000, 0, -1) if (idle * e - KT * x / RPM) / R >= A.k_q(x / RPM, 1.0) * (x / RPM) ** 2 / KT + I0) / RPM
    print(f"  a free rotor (the idle {idle * 100:.1f} % turns it {w_idle * RPM:.0f} rpm; no limit: model 124):")
    print("    firmware           arm to the idle: start over        / 95 % of the idle's speed, s     a full command from the idle to the hover's speed, s")
    for name in list(FIRMWARES) + [None]:
        if name is None:
            FIRMWARES["none"] = dict(beg=255, slope=255, init=(255, 255), stalls=0, pause=0, arm=0, ramp=False)
            name = "none"
        done, at = free_start(name, idle, 0.95 * w_idle * RPM, e, r)
        _, punch = free_start(name, 1.0, w_h * RPM, e, r, w_idle)
        print(f"    {name:16s}       {done if done is not None else float('nan'):5.3f} / {at if at else float('nan'):5.3f}"
              f"                                                    {punch if punch else float('nan'):5.3f}")
    del FIRMWARES["none"]


# --- the bus (the cells, a full pack at the air's temperature, their pairs at rest: the first second) ---------------------
def cells():
    p = SPEC["packs"][0]
    c = CM.Cell(p["cell"], p["series"]["value"], p["parallel"]["value"])
    return c, p


def bus_at_rest(t=T_AIR):
    c, p = cells()
    k = CM.Packs(c, p["series"]["value"], p["parallel"]["value"], p["cell_capacity_ah"]["value"], t, t, 1.0)
    return k.bus()


def hover():
    e, r = bus_at_rest()
    duty, mixer, amps, thrust = CM.hover_duty(MASS, 1.0, e, r)
    w = math.sqrt(thrust / A.k_t(1000, 1.0))
    for _ in range(60):
        w = math.sqrt(thrust / A.k_t(w, 1.0))
    return duty, mixer, amps, w, e - r * 4 * duty * amps


def motor(w, command, fw, others_amps, e, r, r_motor=R, limit=None):
    """The rotor at w (rad/s) with its ESC commanded command (duty 0-1): the duty the firmware allows, the motor's current,
    the bus voltage with the other three rotors' supply current, and its torque past Kt·I0 and its prop's air torque. limit: the
    limit by speed its register last set, of 255 (None: the speed's own)."""
    d = min(command, (run_limit(fw, w * RPM) if limit is None else limit) / 255)
    v = e - r * others_amps
    for _ in range(30):
        amps = (d * v - KT * w) / r_motor
        v = e - r * (others_amps + d * max(amps, 0))
    return d, amps, v, KT * (amps - I0) - A.k_q(w, 1.0) * w * w


def hump():
    section("2. The motor under the low-rpm limit: the torque left for a grind (D)")
    duty, mixer, amps, w, v = hover()
    print(f"  the hover at {PAYLOAD} kg ({MASS:.3f} kg): duty {duty * 100:.2f} %, mixer {mixer * 100:.2f} %, {w * RPM:.0f} rpm, "
          f"{amps:.1f} A a motor, bus {v:.2f} V (fb --aero-validation motor-prop: 46.00 %, 42.85 %, 7768 rpm, 24.00 V)")
    e, r = bus_at_rest()
    others = 3 * duty * amps
    print(f"  one rotor loaded, the other three at the hover ({others:.1f} A from the bus); firmware {FLOWN} "
          "(BLHeli_S's run limit is the same above its 9.8 % floor):")
    print("    command   free rpm / A     the most torque left, N·m   at rpm    A there   duty there   lost below")
    out = {}
    for command in (0.25, 0.405, duty, 0.60, 0.80, 1.00):
        free = next(x for x in range(20000, 100, -10) if motor(x / RPM, command, FLOWN, others, e, r)[3] >= 0)
        best = max(range(200, free, 10), key=lambda x: motor(x / RPM, command, FLOWN, others, e, r)[3])
        d, a, vb, t = motor(best / RPM, command, FLOWN, others, e, r)
        _, af, _, _ = motor(free / RPM, command, FLOWN, others, e, r)
        out[command] = (free, af, t, best, a)
        print(f"     {command:5.3f}   {free:6d} / {af:5.1f}        {t:6.3f}              {best:5d}    {a:6.1f}     {d * 100:5.1f} %     {best:5d} rpm")
    return out


# --- 3. a blade at rest on soil (design G1) ---------------------------------------------------------------------------------
Z_REF = 0.025           # D: ContactSpec.TipReferenceDepth (w17-four-legs design 1)


def soil(name, moisture="dry"):
    d = SURF["surfaces"][name][moisture]
    return {k: v["value"] for k, v in d.items() if isinstance(v, dict) and "value" in v}


def station_height(k):
    """A section's frontal height across its own motion in the disc: c·sin θ + t·cos θ (PropStrikes.Section at no body speed)."""
    c, t, th = BL["chord_m"][k], BL["thickness_m"][k], BL["section_angle_rad"][k]
    return c * math.sin(th) + t * math.cos(th)


def lowest(k, beta):
    """How far a section's lowest corner hangs under the blade's middle line, the blade at beta (rad) to the ground in a plane
    normal to it, m: half its height there, (c·cos θ + t·sin θ)·cos β."""
    c, t, th = BL["chord_m"][k], BL["thickness_m"][k], BL["section_angle_rad"][k]
    return (c * math.cos(th) + t * math.sin(th)) * math.cos(beta) / 2


def plate(k):
    """A section's underside as the law takes it: (height over its lowest point, width) of 40 strips of its plan, per cos β: the
    frontal height c·sin θ + t·cos θ, rising evenly with the chord's c·cos θ."""
    rise = BL["chord_m"][k] * math.cos(BL["section_angle_rad"][k])
    return [(rise * (i + 0.5) / 40, station_height(k) / 40) for i in range(40)]


def outline(k, leading):
    """The same of the sheet's real section, the NACA four-digit form its fill is integrated from (no camber: assumed), seen from
    below with its leading or its trailing edge down."""
    c, t, th = BL["chord_m"][k], BL["thickness_m"][k], BL["section_angle_rad"][k]
    xs = [(1 - math.cos(math.pi * i / 40)) / 2 for i in range(41)]
    ys = [5 * t * (0.2969 * math.sqrt(x) - 0.126 * x - 0.3516 * x ** 2 + 0.2843 * x ** 3 - 0.1036 * x ** 4) for x in xs]
    loop = [((x if leading else 1 - x) * c, y) for x, y in zip(xs, ys)]
    loop += [(x, -y) for x, y in reversed(loop)]
    loop = [(x * math.sin(th) + y * math.cos(th), x * math.cos(th) - y * math.sin(th)) for x, y in loop]
    left, right, bottom = min(p[0] for p in loop), max(p[0] for p in loop), min(p[1] for p in loop)
    out = []
    for i in range(80):
        at = left + (right - left) * (i + 0.5) / 80
        under = min(a[1] + (b[1] - a[1]) * (at - a[0]) / (b[0] - a[0]) for a, b in zip(loop, loop[1:] + loop[:1]) if a[0] != b[0] and (a[0] - at) * (b[0] - at) <= 0)
        out.append((under - bottom, (right - left) / 80))
    return out


def tip_bearing(depth, beta, q_per_m, sections):
    """The load a blade's tip carries with its lowest point depth (m) under the surface of a soil whose resistance grows q_per_m
    (Pa/m) with depth, the blade lying in a plane normal to the ground at beta (rad) to it: ∫ z dA over the plan of its underside
    (sections: each station's), every bit at its own depth, and its end face at the middle line's. (Until the review of 1.6c the
    whole section was taken at the middle line's depth, and the sink read there: 5.2 / 6.9 / 8.1 mm on dry crust.)"""
    stations, span = BL["stations_r_over_r"], BL["stations_r_over_r"][1] - BL["stations_r_over_r"][0]
    n, parts, sb, cb = len(stations), 10, math.sin(beta), math.cos(beta)
    middle, total = depth - lowest(n - 1, beta), 0.0           # the middle line's depth at the tip
    for k in range(n):
        for i in range(parts):
            z = middle - (1 - (stations[k] - span / 2 + span * (i + 0.5) / parts)) * RADIUS * sb + lowest(k, beta)
            if z > 0:
                total += span * RADIUS / parts * cb * sum(w * (z - h * cb) for h, w in sections[k] if h * cb < z)
    end = BL["fill"][-1] * BL["chord_m"][-1] * BL["thickness_m"][-1] * sb
    return q_per_m * (total + max(middle, 0) * end)


def rest_depth(load, beta, q_per_m, sections):
    lo, hi = 0.0, 0.2
    for _ in range(40):
        mid = (lo + hi) / 2
        if tip_bearing(mid, beta, q_per_m, sections) < load:
            lo = mid
        else:
            hi = mid
    return hi


def rest():
    section("3. A blade at rest on soil: the table's tip law q(z) = q_t·z/z_ref on its plan (D; q_t A, surfaces.json)")
    if BLADES == 3:
        beta = math.radians(30)
        print("  three blades, the disc on edge: the prop rests on two tips 60° either side of straight down, each blade 30° to the "
              f"ground; the tip's lowest corner hangs {lowest(len(BL['chord_m']) - 1, beta) * 1000:.1f} mm under the blade's middle line, so the hub is "
              f"{(RADIUS * 0.5 + lowest(len(BL['chord_m']) - 1, beta)) * 1000:.1f} mm up less the sink of that corner")
    else:
        beta = math.radians(30)
        print(f"  the sheet has {BLADES} blades: a two-blade prop on edge turns level and its blades bear on nothing (the bell rests, the "
              "hub 21 mm up); the three-blade numbers below are what 1.3d part 2's sheet makes of this sheet's sections")
    print("    soil, moisture        q_t MPa    sink at 5 N / 10 N / 15 N a tip, mm      the known-wrong: bears nothing, the disc 106 mm in")
    count = len(BL["chord_m"])
    law = [plate(k) for k in range(count)]
    for name in ("dry_crust", "meadow_sod", "weeds", "tilled"):
        for moisture in ("dry", "wet", "saturated"):
            q = soil(name, moisture)["tip_resistance_pa"]
            sinks = " / ".join(f"{rest_depth(f, beta, q / Z_REF, law) * 1000:5.1f}" for f in (5, 10, 15))
            print(f"    {name:11s} {moisture:9s}   {q / 1e6:5.2f}      {sinks}")
    print("    the same on the sheet's real section, the NACA four-digit outline, its leading edge down / its trailing edge down (a prop on two tips has one of each):")
    for name, moisture in (("dry_crust", "dry"), ("meadow_sod", "saturated")):
        q = soil(name, moisture)["tip_resistance_pa"]
        real = [[outline(k, lead) for k in range(count)] for lead in (True, False)]
        sinks = " / ".join(", ".join(f"{rest_depth(f, beta, q / Z_REF, form) * 1000:.1f}" for form in real) for f in (5, 10, 15))
        print(f"    {name:11s} {moisture:9s}              {sinks}")
    share, lever = 13.0, RADIUS * math.sin(math.radians(60))
    e, r = bus_at_rest()
    most = " and ".join(f"{KT * (f['beg'] / 255 * e / R - I0) / lever:.1f} N ({n})" for n, f in FIRMWARES.items() if n != "Bluejay 0.20")
    print(f"  to turn a three-blade prop standing on two tips the drive lifts its share of the drone over a tip: W·R·sin 60° = "
          f"{share * lever:.2f} N·m at {share:.0f} N a prop (A: about a quarter of the side-lying drone's {MASS * A.G:.0f} N on each low "
          f"prop, the legs' tips the rest); the start turns it only under {most}")


# --- 4. a turning rotor mills its groove (design G2) -------------------------------------------------------------------------
N_C = 2 + math.pi


def sections():
    """The blade's stations: each one's inner and outer radius (m) and its frontal height (m)."""
    stations, span = BL["stations_r_over_r"], BL["stations_r_over_r"][1] - BL["stations_r_over_r"][0]
    lo = [(x - span / 2) * RADIUS for x in stations]
    return lo, [min(a + span * RADIUS, RADIUS) for a in lo], [station_height(k) for k in range(len(stations))]


def across(r, x):
    """The chord of the circle r at x from its centre."""
    return 2 * math.sqrt((r - x) * (r + x)) if r > x else 0.0


def past(r, x):
    """The circle r's part past the chord at x: its area, its first moment along the chord's normal and its ∫r² dA, about the centre
    (PropStrikes.Segment and Polar)."""
    if x >= r:
        return 0.0, 0.0, 0.0
    w = math.sqrt((r - x) * (r + x))
    a = math.acos(max(-1.0, x / r))
    return r * r * a - x * w, 2 * w ** 3 / 3, 0.5 * r ** 4 * a - 0.5 * x ** 3 * w - x * w ** 3 / 6


def groove_sums(depth):
    """The kerf a disc depth (m) into a face cuts as it moves, the soil where it is cut. A soil point under the face sees the blade's
    radius fall as the disc sinks, so it is cut wider only where a station is thicker than every station outboard of it: on that
    station's outer circle r = hi_k, by the step of the running height there, over the circle's width in the soil (the tip's own
    height on the rim). Per metre of sink Σ step·Δx(hi) (m²) and Σ step·Δx(hi)·hi² (m⁴); per metre of slide the same steps over the
    depth each circle covers on the leading side, Σ step·(hi − r_m) and Σ step·(hi − r_m)·hi²."""
    lo, hi, h = sections()
    rm = RADIUS - depth
    sx = sxr = sr = srr = run = 0.0
    for k in range(len(h) - 1, -1, -1):
        step = max(h[k] - run, 0.0)
        run = max(run, h[k])
        if hi[k] > rm:
            sx += step * across(hi[k], rm)
            sxr += step * across(hi[k], rm) * hi[k] ** 2
            sr += step * (hi[k] - rm)
            srr += step * (hi[k] - rm) * hi[k] ** 2
    return sx, sxr, sr, srr


def cut(depth):
    """A disc put depth (m) into uncut soil: the blade's whole solid past the chord by its stations, Σ h_k·A_k (m³), and its ∫r²dV
    (m⁵). What a first pass pays, and what a sink has cut in all (the heights grow inward, so every point keeps its last)."""
    lo, hi, h = sections()
    rm = RADIUS - depth
    v = m = 0.0
    for k in range(len(h)):
        a1, _, p1 = past(hi[k], rm)
        a0, _, p0 = past(lo[k], rm)
        v += h[k] * (a1 - a0)
        m += h[k] * (p1 - p0)
    return v, m


def bite(z0, z1):
    """A pass that finds the disc sunk from z0 to z1 (m) since the last: the soil it cuts (m³) and that soil's ∫r²dV about the hub
    where it now is (m⁵). A point at r now was at r' before, r² = r'² − 2·ξ'·Δ + Δ² (ξ' its place along the sink from the old hub),
    and gains h(r) − h(r'), so the moment is the new solid's less the old one's read from the new hub."""
    lo, hi, h = sections()
    d = z1 - z0
    v1, m1 = cut(z1)
    v0 = m0 = 0.0
    rm = RADIUS - z0
    for k in range(len(h)):
        a1, x1, p1 = past(hi[k], rm)
        a0, x0, p0 = past(lo[k], rm)
        v0 += h[k] * (a1 - a0)
        m0 += h[k] * (p1 - p0 - 2 * d * (x1 - x0) + d * d * (a1 - a0))
    return v1 - v0, m1 - m0


def segment(depth):
    """The disc's segment past the chord: its area and ∫r² dA (PropStrikes' area and second), and the centroid station's height."""
    rm = RADIUS - depth
    a = math.acos(rm / RADIUS)
    sa, ca = math.sin(a), math.cos(a)
    ta = sa / ca
    area = RADIUS ** 2 * (a - sa * ca)
    second = RADIUS ** 4 * a / 2 - rm ** 4 * (ta + ta ** 3 / 3) / 2
    stations, span = BL["stations_r_over_r"], BL["stations_r_over_r"][1] - BL["stations_r_over_r"][0]
    rc = (rm + RADIUS) / 2
    k = min(len(stations) - 1, max(0, int((rc / RADIUS - (stations[0] - span / 2)) / span)))
    return area, second, station_height(k), a


def grind():
    section("4. A turning rotor mills its groove: only the soil its motion brings in (D)")
    duty, mixer, amps, w_h, v = hover()
    e, r = bus_at_rest()
    others = 3 * duty * amps
    print("  the kerf, per millimetre of sink and of slide along the face (the blade sheet's sections):")
    print("    depth mm   chord mm   sink: cm³ / g of dry crust   slide: cm³ / g   the whole segment a pass (no memory): cm³ / g")
    rho_c = soil("dry_crust")["bulk_density_kg_m3"]
    for z in (0.005, 0.010, 0.020, 0.040, 0.106):
        sx, sxr, sr, srr = groove_sums(z)
        area, second, hc, a = segment(z)
        print(f"     {z * 1000:5.0f}     {2 * RADIUS * math.sin(a) * 1000:6.1f}      {sx * 1e3:6.3f} / {sx * rho_c:5.3f}              "
              f"{sr * 1e3:6.3f} / {sr * rho_c:5.3f}        {hc * area * 1e6:7.2f} / {hc * area * rho_c * 1e3:6.1f}")
    print("  the known-wrong (the line: the groove is not stored), every pass at 20 mm and 106 mm in dry crust, at the hover's speed:")
    q = soil("dry_crust")["cohesion_pa"] * N_C
    for z in (0.020, 0.106):
        area, second, hc, a = segment(z)
        work = q * hc * area + rho_c * hc * w_h ** 2 * second
        print(f"    {z * 1000:.0f} mm: {q * hc * area:.1f} J of crush and {rho_c * hc * w_h ** 2 * second:.0f} J of fling a pass against the rotor's "
              f"{0.5 * J_ROTOR * w_h ** 2:.1f} J: it stops in the first pass ({work / (0.5 * J_ROTOR * w_h ** 2):.0f} times its energy)")
    print(f"  with the groove, the rotor's speed and current where its drive meets the mill (firmware {FLOWN}; the bus's first second):")
    print("    soil        depth  sink     command   kg/s    rpm     A     duty %  winding W  thrust left  or")
    points = []
    for name in ("dry_crust", "meadow_sod"):
        s = soil(name)
        qq, rho = s["cohesion_pa"] * N_C, s["bulk_density_kg_m3"]
        for z in (0.010, 0.020, 0.040):
            sx, sxr, sr, srr = groove_sums(z)
            for sink in (0.02, 0.05, 0.10, 0.30, 1.00):
                for command in (duty, 1.0):
                    load = lambda w: qq * sx * sink / w + rho * w * sxr * sink
                    free = next(x for x in range(20000, 100, -10) if motor(x / RPM, command, FLOWN, others, e, r)[3] >= 0)
                    at = None
                    for x in range(free, 180, -5):
                        d, a, vb, t = motor(x / RPM, command, FLOWN, others, e, r)
                        if t >= load(x / RPM):
                            at = (x, d, a)
                            break
                    tag = f"{name:11s} {z * 1000:3.0f} mm {sink:4.2f} m/s  {command:5.3f}   {rho * sx * sink:5.3f}"
                    if at is None:
                        print(f"    {tag}   no speed holds it: the rotor collapses under the limit and stops")
                        continue
                    x, d, a = at
                    heat = a * a * RW20 * (1 + ALPHA * (T_AIR - 20))
                    left = A.k_t(x / RPM, 1.0) * (x / RPM) ** 2 / (A.k_t(w_h, 1.0) * w_h ** 2)
                    print(f"    {tag}   {x:5d}  {a:5.1f}   {d * 100:5.1f}    {heat:6.0f}     {left * 100:5.0f} % of the hover's")
                    points.append((name, z, sink, command, x, a))
    return points


# --- 4b. the groove's own tests (GrooveTests, PropDamageTests: every literal they assert) ------------------------------------
PASS = 2 * math.pi / BLADES                        # rad between two blades


SLOW = 2 * math.pi / (BLADES * 5e-3)               # D: PropStrikes.StandTime, a blade every 5 ms: 4,000 rpm on three (w27 1.9d)
RAYS = 180                                        # the numbers' own: the half turn past the nearest point, in degrees


def ray(depth, theta):
    """The soil on the blade's line at theta from the face's nearest point, its solid depth (m) in: ∫h·r dr from the face to the tip
    (m³ a radian; over all lines it is cut's volume)."""
    lo, hi, h = sections()
    rm = (RADIUS - depth) / max(math.cos(theta), 1e-9)
    return sum(h[k] * (hi[k] ** 2 - max(lo[k], rm) ** 2) / 2 for k in range(len(h)) if hi[k] > rm)


def fed(name, sink, command, marks, phase=None, seconds=None, dt=1e-4, slow=0.0):
    """A rotor fed into a soil at sink (m/s) from its free speed: J·dω/dt = the motor's torque less its prop's and the mill's, the
    other three at the hover. phase None: the mill's power spread evenly, (q·Σstep·Δx + ρ·ω²·Σstep·Δx·r²)·sink/ω (groove_sums). Else a
    pass a third of a turn, the first phase of one in: it cuts what the disc sank since the last (bite), and pays its fling at the
    speed it enters with (p7f-damage design 6, the sim's rule for every carve). Its ESC runs on its own clock (w27_strikes.py section
    7, the firmware's integers): each zero cross averages the register, the limit by speed is read from it once an electrical
    revolution, and a zero cross later than the register's wait, or the register past the run's minimum speed, loses the rotor: its
    power is off from there. The means over 13 ms about each mark (m), the stop's depth (m) or None, the carve's work (J).
    slow: under this speed (rad/s) a blade pays along its way instead (w27-pilot-flight 1.9d, PropStrikes.Wade): on each line it comes to,
    what the disc sank since a blade was last there (ray), its fling at the speed it then has."""
    import w27_strikes as S
    duty, _, amps_h, _, _ = hover()
    e, r = bus_at_rest()
    others = 3 * duty * amps_h
    s = soil(name)
    q, rho = s["cohesion_pa"] * N_C, s["bulk_density_kg_m3"]
    w = next(x for x in range(20000, 100, -10) if motor(x / RPM, command, FLOWN, others, e, r)[3] >= 0) / RPM
    sums = {}
    t = last = work = 0.0
    angle = (phase or 0) * PASS
    sector = 2 * math.pi / (6 * POLE_PAIRS)       # a third of a turn is 14 of them: one phase places both the pass and the clock
    register = S.steady(w * RPM)
    wait, limit, n, lost = S.wait_for(register, register), S.run_limit(register >> 8), 0, False
    turned = angle / sector % 1
    since = turned * sector / w                   # since its last zero cross, s
    read = {m: [0.0, 0.0, 0] for m in marks}
    cut_to = [0.0] * (2 * RAYS)                   # by the line, degrees from −90 past the nearest point: how deep the disc was when last cut
    width = math.pi / len(cut_to)
    end = seconds or max(marks) / sink + 0.0066
    while t < end:
        _, a, _, torque = motor(w, command, FLOWN, others, e, r, limit=limit)
        if lost:
            a, torque = 0.0, -KT * I0 - A.k_q(w, 1.0) * w * w
        turned += w * dt / sector
        since += dt
        while turned >= 1:
            turned -= 1
            over = turned * sector / w
            lost |= since - over > wait
            n += 1
            if n % 6 == 2:
                limit = S.run_limit(register >> 8)
            before, register = register, S.averaged(register, int((since - over) / TICK))
            wait, since = S.wait_for(before, register), over
            lost |= n % 6 == 0 and register >> 8 >= EXIT_H
        lost |= since > wait
        if phase is None:
            z = sink * t
            if z > 1e-5:
                key = round(z * 1e5)
                sx, sxr, _, _ = sums.setdefault(key, groove_sums(key * 1e-5))
                load = (q * sx / w + rho * w * sxr) * sink
                torque -= load
                work += load * w * dt
            w += dt * torque / J_ROTOR
        else:
            w += dt * torque / J_ROTOR
            angle += w * dt
            if w < slow:
                z = sink * (t + dt)
                for b in range(BLADES):           # each blade's lines this instant, from the nearest point (angle is what the next has gone to it)
                    now = (angle - (b + 1) * PASS + math.pi) % (2 * math.pi) - math.pi
                    for i in range(math.floor((now - w * dt + math.pi / 2) / width) + 1, math.floor((now + math.pi / 2) / width) + 1):
                        if not 0 <= i < len(cut_to) or z <= cut_to[i]:
                            continue
                        theta = -math.pi / 2 + i * width
                        carved = (ray(z, theta) - ray(cut_to[i], theta)) * width
                        if carved <= 0:
                            continue
                        v, m = bite(cut_to[i], z)
                        pays = (q + rho * w * w * m / v) * carved
                        cut_to[i] = z
                        work += pays
                        w = math.sqrt(max(0.0, w * w - 2 * pays / J_ROTOR))
                angle %= PASS
                last = None
            elif angle >= PASS:
                angle -= PASS
                z = sink * (t + dt)
                carved, moment = bite(last if last is not None else sum(cut_to) / len(cut_to), z)
                pays = q * carved + rho * w * w * moment
                last = z
                cut_to = [z] * len(cut_to)
                work += pays
                w = math.sqrt(max(0.0, w * w - 2 * pays / J_ROTOR))
        t += dt
        if w < 5:
            return {m: (x[0] / x[2], x[1] / x[2]) if m < sink * t else None for m, x in read.items()}, sink * t, work
        for m in marks:
            if abs(t - m / sink) <= 0.0065:
                read[m][0] += w * RPM
                read[m][1] += a
                read[m][2] += 1
    return {m: (x[0] / x[2], x[1] / x[2]) for m, x in read.items()}, None, work


def handover(name, depth, rpm, slices=300, lines=400):
    """The drone's push along the face for a unit of the momentum the soil takes from a rotor held at rpm as its disc sinks from the face to
    depth (m), N·s a N·m·s: (each blade along its way, by whole passes). A soil point gains its blade's height where its station steps up
    (groove_sums), so on the line at θ from the nearest point a sink dz brings in Σ step·hi·cos θ of volume and Σ step·hi³·cos θ of ∫r²dV on the
    circles in the soil there. Along its way a blade loses that line's work over ω, at its soil's centroid √(∫r²dV/V) and square to the line (cos θ
    of it along the face); a pass its whole work over ω at the middle of the blade in the soil, by the mean of its directions, sin α/α."""
    s = soil(name)
    q, rho, w = s["cohesion_pa"] * N_C, s["bulk_density_kg_m3"], rpm / RPM
    lo, hi, h = sections()
    way = whole = lost = 0.0
    for i in range(slices):
        z = (i + 0.5) * depth / slices
        rm, run, steps = RADIUS - z, 0.0, []
        for k in range(len(h) - 1, -1, -1):
            step = max(h[k] - run, 0.0)
            run = max(run, h[k])
            if hi[k] > rm and step > 0:
                steps.append((step, hi[k]))
        sx, sxr, _, _ = groove_sums(z)
        taken, a = (q * sx + rho * w * w * sxr) / w, math.acos(rm / RADIUS)
        lost += taken
        whole += taken * math.sin(a) / a / (0.5 * (rm + RADIUS))
        for j in range(lines):
            c = math.cos((j + 0.5) * a / lines)
            v = sum(step * r * c for step, r in steps if r * c > rm)
            m = sum(step * r ** 3 * c for step, r in steps if r * c > rm)
            if v > 0:
                way += 2 * (q * v + rho * w * w * m) / w * c / math.sqrt(m / v) * a / lines
    return way / lost, whole / lost


CELL = 0.0025                                      # D: GrooveMemory.Cell, the lattice's pitch, m


def lattice(depth, hub_u, face_v):
    """GrooveMemory's quadrature by hand, for a disc on edge depth (m) into the ground: the cells whose middle the blade covers, laid
    like bricks (column i set off by ((5·i) mod 8)/8 of a cell along the meeting direction), each with the height of the station its
    middle lies in and the soil's share of its footprint under the face at face_v.
    {cell: (share, height, u − hub, v − hub, r²)}; hub_u and face_v place the disc on the lattice."""
    lo, hi, h = sections()
    root, tip, span = lo[0], hi[-1], lo[1] - lo[0]
    hub_v = face_v - (RADIUS - depth)
    cells = {}
    for i in range(int((hub_u - tip) / CELL) - 1, int((hub_u + tip) / CELL) + 2):
        u = (i + 0.5) * CELL
        for j in range(int(face_v / CELL) - 2, int((hub_v + tip) / CELL) + 2):
            v = (j + 0.5 + ((5 * i) & 7) / 8) * CELL
            du, dv = u - hub_u, v - hub_v
            r = math.hypot(du, dv)
            if not root < r < tip:
                continue
            share = min(1.0, max(0.0, (v - face_v + CELL / 2) / CELL))
            if share <= 0:
                continue
            cells[(i, j)] = (share, h[min(len(h) - 1, int((r - root) / span))], du, dv, r * r)
    return cells


def lattice_errors(depth, n=200, seed=1):
    """The quadrature's error over n placements of the disc on the lattice, against the solid itself: a first cut's soil and moment,
    a millimetre of sink after it, and what a move along the axis, a roll over the face and a turn about the meeting direction read
    there (the cut's area, ∫y dA and ∫|x| dA). Each (rms, most), as shares."""
    import random
    rnd = random.Random(seed)
    names = ("first cut", "its moment", "1 mm of sink", "the area", "∫y dA", "∫|x| dA")
    errs = {k: [] for k in names}
    for _ in range(n):
        z = depth + (rnd.random() - 0.5) * 2 * CELL
        hub_u, face_v = rnd.random() * 8 * CELL, 1.0 + rnd.random() * CELL
        rm = RADIUS - z
        a = lattice(z, hub_u, face_v)
        b = lattice(z + 0.001, hub_u, face_v)
        vol, mom = cut(z)
        errs["first cut"].append(sum(c[0] * c[1] for c in a.values()) * CELL ** 2 / vol - 1)
        errs["its moment"].append(sum(c[0] * c[1] * c[4] for c in a.values()) * CELL ** 2 / mom - 1)
        more = sum(c[0] * max(0.0, c[1] - (a[k][1] if k in a else 0.0)) for k, c in b.items()) * CELL ** 2
        errs["1 mm of sink"].append(more / (cut(z + 0.001)[0] - vol) - 1)
        area, first, _ = past(RADIUS, rm)
        errs["the area"].append(sum(c[0] for c in a.values()) * CELL ** 2 / area - 1)
        errs["∫y dA"].append(sum(c[0] * c[3] for c in a.values()) * CELL ** 2 / first - 1)
        errs["∫|x| dA"].append(sum(c[0] * abs(c[2]) for c in a.values()) * CELL ** 2 / (RADIUS ** 2 * z - (RADIUS ** 3 - rm ** 3) / 3) - 1)
    return {k: (math.sqrt(sum(e * e for e in v) / n), max(abs(e) for e in v)) for k, v in errs.items()}


def lump(depth, run):
    """What a phase's soil can be off by for the cells coming in whole at the rim (m³). A cell is cut whole or not at all, so each of
    the cells the rim crosses, its arc in the soil over Δ of them, puts the cut's edge within half a cell, uniformly: Δ²/√12 of area
    each (rms), √(arc/Δ) of that for them all (the table's own rms of the area, 0.69 % of 18.6 cm² at 20 mm), and three times it over
    the run (m) the phase cuts at the rim."""
    arc = 2 * RADIUS * math.acos(max(-1.0, 1 - depth / RADIUS))
    return 3 * math.sqrt(arc / CELL) * CELL ** 2 / math.sqrt(12) * run


def groove():
    section("4b. The groove's tests: a held rotor's volumes and works, a fed one on its way down (D)")
    s = soil("dry_crust")
    q, rho, z, w = s["cohesion_pa"] * N_C, s["bulk_density_kg_m3"], 0.020, 7768 / RPM
    sx, sxr, sr, srr = groove_sums(z)
    area, second, hc, _ = segment(z)
    crush, fling = q * sx * 1e-3, rho * w * w * sxr * 1e-3
    wear_j = 3e-3 * s["sand_share"] / BL["hardness_pa"]
    print(f"  held at the hover's 7,768 rpm 20 mm into dry crust (q {q / 1e3:.1f} kPa, {rho:.0f} kg/m³), the soil where it is cut:")
    print(f"    a millimetre of sink:  {sx * 1e3:.3f} cm³, {crush:.4f} J of crush, {fling:.2f} J of fling; the blades' wear {wear_j * 1e9:.2e} mm³ a joule, "
          f"{wear_j * (crush + fling) * 1e9:.4f} mm³")
    print(f"    a millimetre of slide: {sr * 1e3:.4f} cm³, {q * sr * 1e-3:.5f} J of crush, {rho * w * w * srr * 1e-3:.3f} J of fling")
    first, moment = cut(z)
    print(f"    a first pass in uncut soil, the blade's solid past the chord by its stations: {first * 1e6:.2f} cm³, {q * first:.3f} J of crush, "
          f"{rho * w * w * moment:.1f} J of fling")
    print(f"    the older carve's pass, the centroid station's height over the segment:       {hc * area * 1e6:.2f} cm³, {q * hc * area:.3f} J of crush, "
          f"{rho * hc * w * w * second:.1f} J of fling")
    for depth, d in ((0.020, 0.001), (0.005, 0.001), (0.040, 0.001)):
        ev, em = cut(depth)
        print(f"      {depth * 1e3:.0f} mm deep: the first pass {ev * 1e6:.3f} cm³ and {rho * w * w * em:.2f} J of fling; the fling of a millimetre of sink "
              f"{rho * w * w * groove_sums(depth)[1] * 1e-3:.2f} J, of slide {rho * w * w * groove_sums(depth)[3] * 1e-3:.3f} J")
    rm = RADIUS - z
    lo, hi, h = sections()
    inside = run = 0.0
    for k in range(len(h) - 1, -1, -1):
        if rm < hi[k] <= 0.92 * RADIUS:
            inside += max(h[k] - run, 0.0) * across(hi[k], rm)
        run = max(run, h[k])
    print(f"    of that millimetre of sink, on the circles inside 0.92 R (a blade cut back to there cuts a third of it, its turn among three): {inside * 1e3:.4f} cm³")
    print("    turned 0.1 rad in its slot, tan 0.1·∫|arm| dA over the segment past the chord: rolled over the face, ·(2/3)·(R² − r_m²)^1.5 = "
          f"{math.tan(0.1) * 2 / 3 * (RADIUS ** 2 - rm ** 2) ** 1.5 * 1e6:.1f} cm³; about")
    print(f"      the meeting direction, ·(R²·(R − r_m) − (R³ − r_m³)/3) = {math.tan(0.1) * (RADIUS ** 2 * z - (RADIUS ** 3 - rm ** 3) / 3) * 1e6:.2f} cm³; "
          f"a millimetre along the axis, the segment's area, {past(RADIUS, rm)[0] * 1e3:.3f} cm³")
    print(f"  the memory's lattice (a cell {CELL * 1e3:.1f} mm, laid like bricks): its quadrature against the solid, rms / most over 200 placements, %:")
    print("    depth      " + "   ".join(f"{k:>13s}" for k in ("first cut", "its moment", "1 mm of sink", "the area", "∫y dA", "∫|x| dA")))
    for depth in (0.005, 0.020, 0.040):
        e = lattice_errors(depth)
        print(f"    {depth * 1e3:3.0f} mm     " + "   ".join(f"{e[k][0] * 100:5.2f} / {e[k][1] * 100:5.2f}" for k in e))
    print("    the cells that come in whole at the rim, 3·√(arc/Δ)·Δ²/√12 of area (the rim's arc in the soil, 2·R·acos(1 − depth/R)) over the run a phase cuts there:")
    for depth, run, what in ((0.020, 0.002, "a sink or a slide, the rim cells' 2 mm of height"), (0.020, RADIUS * math.tan(0.1), "a roll of 0.1 rad, R·tan 0.1"),
                             (0.020, math.sqrt(RADIUS ** 2 - rm ** 2) * math.tan(0.1), "a turn of 0.1 rad, the half chord's"),
                             (0.020, 0.005, "5 mm along the axis")):
        print(f"      {depth * 1e3:.0f} mm deep, {what}: {lump(depth, run) * 1e6:.3f} cm³")
    print(f"      a cm³ of soil at the rim asks q + ρ·ω²·R² = {(q + rho * w * w * RADIUS ** 2) * 1e-6:.1f} J at the hover's speed")
    way, whole = handover("dry_crust", 0.030, 3950)
    print(f"  held at 3,950 rpm and let 30 mm into dry crust, the push along the face for the momentum taken, N·s a N·m·s: each blade along its way {way:.2f}, by whole passes {whole:.2f}")
    duty = hover()[0]
    e, r = bus_at_rest()
    others = 3 * duty * hover()[2]
    free = next(x for x in range(20000, 100, -10) if motor(x / RPM, duty, FLOWN, others, e, r)[3] >= 0)
    print(f"  fed from its free speed ({free} rpm, {motor(free / RPM, duty, FLOWN, others, e, r)[1]:.1f} A) at the hover's duty, firmware {FLOWN}; rpm / A as it passes each depth:")
    under = lambda command: next(x for x in range(200, 20000, 10) if run_limit(FLOWN, x) / 255 >= command)
    print(f"    (each on its ESC's own clock; the limit by speed cuts a duty of {duty:.3f} only under {under(duty)} rpm, and 0.405 under {under(0.405)})")
    print(f"    (as built since 1.9d: by pass, and under {SLOW * RPM:.0f} rpm each blade along its way, the soil on each line it comes to)")
    print("    soil        sink       the soil taken   10 mm          20 mm          40 mm          it stops by 40 mm at")
    row = lambda m: "   ".join(f"{x[0]:5.0f} / {x[1]:4.1f}" if x else "      -     " for x in m.values())
    for name, sink in (("dry_crust", 0.10), ("meadow_sod", 0.10), ("dry_crust", 0.30)):
        for how, phase, slow in (("evenly", None, 0.0), ("by pass", 0.0, 0.0), ("as built", 0.0, SLOW)):
            at, stop, _ = fed(name, sink, duty, (0.010, 0.020, 0.040), phase, slow=slow)
            print(f"    {name:11s} {sink:4.2f} m/s  {how:14s}  {row(at)}   {'-' if stop is None else f'{stop * 1e3:.0f} mm'}")
    even = fed("dry_crust", 1.0, duty, (0.080,))[1]
    print(f"    dry_crust   1.00 m/s  no speed holds it: evenly it stops {even * 1e3:.1f} mm deep; over 200 phases of the first pass (a pass bites "
          f"{1e3 * PASS / (free / RPM):.1f} mm at the free speed)")
    for how, slow in (("by pass", 0.0), ("as built", SLOW)):
        stops = sorted(fed("dry_crust", 1.0, duty, (0.110,), k / 200, slow=slow)[1] for k in range(200))
        print(f"      {how:9s} at {stops[0] * 1e3:.1f} to {stops[-1] * 1e3:.1f} mm (5 % {stops[10] * 1e3:.1f}, median {stops[100] * 1e3:.1f}, 95 % {stops[190] * 1e3:.1f})")
    for a, b in ((0.003, 0.006), (0.009, 0.013), (0.013, 0.018)):
        v, m = bite(a, b)
        end = groove_sums(b)[0] * (b - a)
        print(f"      a bite from {a * 1e3:.0f} to {b * 1e3:.0f} mm: {v * 1e6:.3f} cm³ (the kerf at its end times it, {end * 1e6:.3f}: {(end / v - 1) * 100:.0f} % over)")
    for how, phase in (("evenly", None), ("by pass, 0", 0.0)):
        at, stop, work = fed("dry_crust", 0.025, 0.405, (0.050,), phase, seconds=2.0)   # never under 4,000 rpm: by pass is as built
        print(f"  on stick 0.4 (0.405 of duty) at 25 mm/s for 2 s, dry crust, {how}: {row(at)} 50 mm deep; the carve's work {work:.1f} J")


# --- 5. the motor's heat (Contact.MotorHealth's two nodes, by hand) ----------------------------------------------------------
C_CU, C_FE = 385.0, 450.0                       # P: ContactSpec.CopperSpecificHeat, IronSpecificHeat
K_AIR, NU_AIR, PR_AIR = 0.0253, 1.48e-5, 0.71   # P: ContactSpec's air at 15 °C
ARM_G = 0.022                                   # D: ContactSpec.ArmConductance, W/K
MOTOR_MASS = next(p["mass_kg"]["value"] for p in SPEC["parts"] if p["name"] == "motor_rr")
MOTOR_D = next(p["diameter_m"]["value"] for p in SPEC["parts"] if p["name"] == "motor_rr")
IN = {k: v["value"] for k, v in INSIDE.items()}
CW = IN["winding_copper_mass_kg"] * C_CU
CS = (MOTOR_MASS - IN["winding_copper_mass_kg"]) * C_FE
GWS = IN["winding_to_stator_w_per_k"]
SIGMA_SB = 5.670374419e-8


def bernstein(re):
    if re <= 0:
        return 0.3
    return 0.3 + 0.62 * math.sqrt(re) * PR_AIR ** (1 / 3) / (1 + (0.4 / PR_AIR) ** (2 / 3)) ** 0.25 * (1 + (re / 282000) ** 0.625) ** 0.8


def ambient(th_s, w, airspeed):
    """MotorHealth.Ambient: the rest's conductance to the air and the arm, W/K."""
    d, rad, length = MOTOR_D, MOTOR_D / 2, IN["bell_band_m"][1]
    band = IN["bell_band_m"][1] - IN["bell_band_m"][0]
    spin, still, top = math.pi * d * band, math.pi * d * IN["bell_band_m"][0], math.pi * rad * rad
    ta = T_AIR + 273.15
    ts = ta + th_s
    ra = 9.80665 / (ta + 0.5 * th_s) * th_s * length ** 3 * PR_AIR / NU_AIR ** 2 if th_s > 0 else 0.0
    chu = (1 + (0.492 / PR_AIR) ** (9 / 16)) ** (8 / 27)
    nn = 0.825 + 0.387 * ra ** (1 / 6) / chu
    hn = nn * nn * K_AIR / length
    hc = 0.133 * (w * d * d / NU_AIR) ** (2 / 3) * PR_AIR ** (1 / 3) * K_AIR / d
    hd = 0.36 * math.sqrt(w * rad * rad / NU_AIR) * K_AIR / rad
    hx = bernstein(airspeed * d / NU_AIR) * K_AIR / d if airspeed > 0 else 0.0
    side = (hc ** 3 + hx ** 3 + hn ** 3) ** (1 / 3)
    stl = (hx ** 3 + hn ** 3) ** (1 / 3)
    tp = (hd ** 3 + hn ** 3) ** (1 / 3)
    hr = IN["bell_emissivity"] * SIGMA_SB * (ts * ts + ta * ta) * (ts + ta)
    return spin * side + still * stl + top * tp + (spin + still + top) * hr + ARM_G, (hc, hd, hn, hr)


def end_turns(w):
    v = w * IN["stator_diameter_m"] / 2 / 2
    d = IN["end_turn_diameter_m"]
    return bernstein(v * d / NU_AIR) * K_AIR / d * IN["end_turn_area_m2"]


SLOTS = IN["stator_slots"]
LINE = 2 * SLOTS / 3                            # D: the coils in the line, two phases of slots/3
TAU_W = 3e-4                                    # A: ContactSpec.WindingTimeConstant, the winding's L/R, s


def loop_heat(w, tw, ts, peak):
    """A shorted coil's loop, W: its EMF Ke·w/n (its own whole flux, at the magnets' heat) over its R_W/n and its reactance
    p·w·L/n, L = TAU_W·R: (Ke·w)²·R_W/(n·(R_W² + X²))."""
    flux = 1 + IN["magnet_remanence_coefficient_per_k"] * (ts - T_AIR + max(0.0, peak - IN["magnet_max_temperature_c"]))
    e, rw, x = KT * flux * w, RW20 * (1 + ALPHA * (tw - 20)), POLE_PAIRS * w * TAU_W * R
    return e * e * rw / (LINE * (rw * rw + x * x))


def heat_run(amps, w, seconds, tw=T_AIR, ts=T_AIR, dt=0.005, marks=(), short=None):
    """The two nodes at a held current and speed, backward Euler at 5 ms (the core steps 1 ms; the magnets' and the copper's
    feedback on the current left out): the temperatures at the end, and the time each mark (°C of the winding, or ("s", °C) of the rest) is passed.
    short: the winding's mean a coil shorts at, °C (None: no coil shorts). From then on the copper is without that coil's share,
    one slot's of its heat, and the coil's loop heats the winding; hit["loop"] is the loop's heat at the end, W."""
    hit = {}
    t = 0.0
    keep, peak, loop = 1.0, ts, 0.0
    while t < seconds:
        th_w, th_s = tw - T_AIR, ts - T_AIR
        g, _ = ambient(th_s, w, 0.0)
        air = end_turns(w)
        if short is not None and tw >= short:
            keep = 1 - 1 / SLOTS
        loop = loop_heat(w, tw, ts, peak) if keep < 1 else 0.0
        q = keep * amps * amps * dt
        rwa = RW20 * (1 + ALPHA * (T_AIR - 20))
        rise = q * RW20 * ALPHA
        a11, a12, b1 = CW + dt * (GWS + air) - rise, -dt * GWS, CW * th_w + q * rwa + loop * dt
        a21, a22, b2 = -dt * GWS, CS + dt * (GWS + g), CS * th_s + KT * I0 * w * dt
        det = a11 * a22 - a12 * a21
        tw, ts = T_AIR + (b1 * a22 - a12 * b2) / det, T_AIR + (a11 * b2 - a21 * b1) / det
        peak = max(peak, ts)
        t += dt
        for m in marks:
            if m not in hit and (ts if isinstance(m, tuple) else tw) >= (m[1] if isinstance(m, tuple) else m):
                hit[m] = t
        if marks and len(hit) == len(marks):
            break
    hit["loop"] = loop
    return tw, ts, hit


def heat(humps, points):
    section("5. The motor's heat: MotorHealth's two nodes at a held current and speed (D; the limits P)")
    rating, cut, tmax = IN["insulation_rating_c"], IN["insulation_breakdown_c"], IN["magnet_max_temperature_c"]
    print(f"  the nodes: windings {CW:.2f} J/K, the rest {CS:.1f} J/K, {GWS} W/K between them; the limits: the wire's class {rating:.0f} °C "
          f"(a 20,000 h index), its cut-through {cut:.0f} °C, the magnets' {tmax:.0f} °C, SAC305 solder 217-220 °C")
    duty, mixer, amps, w_h, v = hover()
    g, (hc, hd, hn, hr) = ambient(60, w_h, 0)
    wash = math.sqrt(MASS * A.G / 4 / (2 * 1.225 * A.AREA))
    plate = 0.664 * math.sqrt(wash * 0.026 / NU_AIR) * PR_AIR ** (1 / 3) * K_AIR / 0.026
    print(f"  the bell's side at the hover: its own spin gives {hc:.0f} W/(m²·K) (Kays and Bjorklund), its top {hd:.0f}; the wash along it at "
          f"v_h {wash:.1f} m/s would give {plate:.0f} (a plate 26 mm long), {((hc ** 3 + plate ** 3) ** (1 / 3) / hc - 1) * 100:.1f} % more by the cubic "
          f"blend; the rest to the air {g:.2f} W/K at a 60 K rise")
    tw, ts, _ = heat_run(amps, w_h, 1800, dt=0.05)
    print(f"  the hover held 30 min: windings {tw:.0f} °C, the rest {ts:.0f} °C ({amps:.1f} A, {amps * amps * RW20:.0f} W of copper at 20 °C, "
          f"{KT * I0 * w_h:.0f} W of no-load loss)")
    marks = (rating, cut - 25, cut - 15, cut - 5, cut, ("s", tmax))

    def row(name, a, w, start=None):
        tw0, ts0 = start if start else (T_AIR, T_AIR)
        _, _, hit = heat_run(a, w, 240, tw0, ts0, marks=marks)
        f = lambda m: f"{hit[m]:6.1f}" if m in hit else "   never"
        fails = []
        for k in (25, 15, 5):
            _, _, late = heat_run(a, w, 240, tw0, ts0, marks=(cut,), short=cut - k)
            fails.append(f"{late[cut]:6.1f}" if cut in late else "   never")
        print(f"    {name:44s} {a:6.1f}  {w * RPM:6.0f}   {a * a * RW20:6.0f}   {f(rating)}   {f(cut - 25)} / {f(cut - 15)} / {f(cut - 5)}   {' / '.join(fails)}   {f(cut)}   {f(('s', tmax))}")

    print("  from the air's 15 °C, s to each limit (\"never\": not in 240 s); a motor fails where its mean passes the cut-through, after its")
    print("  coil shorted at the margin (the copper less that coil's twelfth, its loop's heat back); \"mean at it\": with no coil shorted:")
    print("    case                                             A     rpm    Cu W    class    hot spot at the cut-through   the motor fails               mean at   magnets")
    print("                                                                   20 °C    rating   (margin 25 / 15 / 5 K)        (margin 25 / 15 / 5 K)        it        120 °C")
    for name, f in FIRMWARES.items():
        e, r = bus_at_rest()
        row(f"a held start, {name}", f["beg"] / 255 * e / R, 0.0)
    for command, (free, af, t, best, a) in humps.items():
        row(f"the grind's most, command {command:.3f}", a, best / RPM)
    seen = set()
    for name, z, sink, command, x, a in points:
        if z != 0.020:
            continue
        row(f"milling {name} {z * 1000:.0f} mm at {sink} m/s, cmd {command:.2f}", a, x / RPM)
    row("full throttle, static (60.1 A, 11912 rpm)", 60.1, 11912 / RPM)
    tw, ts, _ = heat_run(amps, w_h, 1800, dt=0.05)
    print(f"  from the hover's temperatures ({tw:.0f} / {ts:.0f} °C):")
    for command, (free, af, t, best, a) in humps.items():
        row(f"the grind's most, command {command:.3f}", a, best / RPM, (tw, ts))
    row("full throttle, static (60.1 A, 11912 rpm)", 60.1, 11912 / RPM, (tw, ts))
    print("  HeatTests' two rows, from the air's 15 °C at 1 ms (margin 25 / 15 / 5 K):")
    for a, rpm in ((79.0, 2030), (60.1, 11912)):
        _, _, hit = heat_run(a, rpm / RPM, 240, dt=0.001, marks=marks[:-1])
        runs = [heat_run(a, rpm / RPM, 240, dt=0.001, marks=(cut,), short=cut - k)[2] for k in (25, 15, 5)]
        three = lambda values: " / ".join(f"{v:.2f}" for v in values)
        print(f"    {a} A, {rpm} rpm: the class {hit[rating]:.2f} s; a coil shorts {three(hit[cut - k] for k in (25, 15, 5))} s; the motor fails "
              f"{three(r[cut] for r in runs)} s, its loop then {three(r['loop'] for r in runs)} W; the mean at the cut-through with no coil "
              f"shorted {hit[cut]:.2f} s")
    stack = 0.049 * C_FE
    print(f"  the lump's limit: the rest is one node of {CS:.1f} J/K; the stack alone is {stack:.1f} J/K (49 g, drone.json's copper note), so in a "
          f"grind of seconds its iron may heat up to {CS / stack:.1f} times faster than the lump (no published path splits them): the times "
          "above are upper bounds")


# --- 6. full throttle against the ESC's 60 A ---------------------------------------------------------------------------------
def throttle():
    section("6. Full throttle, static, on a full pack: the current as the cells polarise (D), against the ESC's 60 A (P)")
    c, p = cells()
    k = CM.Packs(c, p["series"]["value"], p["parallel"]["value"], p["cell_capacity_ah"]["value"], T_AIR, T_AIR, 1.0)
    t, dt, out = 0.0, 0.01, {}
    for want in (0.0, 0.5, 1, 2, 5, 10, 20, 30, 60):
        while t < want - 1e-9:
            e, r = k.bus()
            _, amps, thrust = CM.full_duty(1.0, e, r)
            k.step(4 * amps, thrust, dt)
            t += dt
        e, r = k.bus()
        _, amps, thrust = CM.full_duty(1.0, e, r)
        out[want] = (amps, e - 4 * r * amps, k.t, k.s)
    print("    s      A a motor   bus V    pack °C   charge")
    for want, (amps, v, tp, s) in out.items():
        print(f"   {want:5.1f}    {amps:6.1f}     {v:5.2f}    {tp:5.1f}     {s * 100:5.1f} %")
    print("  (the winding's own heat, which raises R and lowers the current further, is left out; fb's run to rest reads 60.1 A at 19.01 V)")

    print("  the board's heat at 60 A on all four channels (A: its FETs are not published; a 30-40 V power FET's class):")
    mass, area = 0.0235, 2 * 0.0456 * 0.044                      # P: SpeedyBee BLS 60A, 23.5 g, 45.6 x 44 mm
    wash = math.sqrt(MASS * 2.49 * A.G / 4 / (2 * 1.225 * A.AREA))
    h = 0.664 * math.sqrt(wash * 0.0456 / NU_AIR) * PR_AIR ** (1 / 3) * K_AIR / 0.0456
    leads = 0.08                                                   # A: W/K down the motor and battery leads
    print(f"    {mass * 1000:.1f} g, {area * 1e4:.0f} cm² of faces; in the full-throttle wash ({wash:.0f} m/s, a plate: {h:.0f} W/(m²·K)) "
          f"{h * area:.2f} W/K, the leads {leads} W/K (A)")
    print("    R_ds(on) mΩ   c J/(g·K)   W a channel at 25 / 125 °C   s from 40 °C to 140 °C (the firmware's default limit) and to 150 °C (T_j)")
    for rds in (0.001, 0.0015, 0.0025):
        for cp in (0.5, 0.7, 0.9):
            cap = mass * 1000 * cp
            g = h * area + leads

            def loss(temp, amps=60.0):
                cond = amps * amps * 2 * rds * (1 + 0.004 * (temp - 25))
                switch = 24 * amps * 50e-9 * 24000 + amps * 0.7 * 2 * 1e-6 * 24000
                return cond + switch

            temp, t, hit = 40.0, 0.0, {}
            while t < 600 and len(hit) < 2:
                temp += 0.01 * (4 * loss(temp) - g * (temp - T_AIR)) / cap
                t += 0.01
                for m in (140, 150):
                    if m not in hit and temp >= m:
                        hit[m] = t
            f = lambda m: f"{hit[m]:5.0f}" if m in hit else "never"
            print(f"       {rds * 1000:4.1f}         {cp:3.1f}        {loss(25):5.1f} / {loss(125):5.1f}             {f(140)}  /  {f(150)}")


# --- 7. the sand's wear -----------------------------------------------------------------------------------------------------
def wear(points):
    section("7. The sand's wear at the grind's points (Archard, k·s/H_b a joule of the carve's work: P the law, A the coefficient)")
    k_wear, hb = 3e-3, BL["hardness_pa"]                # D: ContactSpec.WearCoefficient; P
    n = len(BL["stations_r_over_r"]) - 1
    span = (BL["stations_r_over_r"][1] - BL["stations_r_over_r"][0]) * RADIUS
    tip = BL["fill"][n] * BL["chord_m"][n] * BL["thickness_m"][n] * span
    print(f"    the tip station is {tip * 1e9:.1f} mm³ ({span * 1000:.2f} mm of span)")
    print("    soil        depth  sink     command    W of carve   mm³/s    mg/s    s a tip station, each of the blades")
    for name, z, sink, command, x, a in points:
        if z != 0.020:
            continue
        s = soil(name)
        q, rho = s["cohesion_pa"] * N_C, s["bulk_density_kg_m3"]
        sx, sxr, _, _ = groove_sums(z)
        w = x / RPM
        power = q * sx * sink + rho * w * w * sxr * sink
        rate = k_wear * s["sand_share"] / hb * power
        print(f"    {name:11s} {z * 1000:3.0f} mm {sink:4.2f} m/s  {command:5.3f}     {power:7.0f}     {rate * 1e9:6.2f}   {rate * BL['density_kg_m3'] * 1e6:5.2f}   "
              f"{tip * BLADES / rate:6.1f}")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    print(f"w27 grinding by hand: drone.json ({BLADES} blades in the blade sheet, R {R} Ω, the winding {RW20} Ω, Kt {KT:.5f} N·m/A, "
          f"J {J_ROTOR} kg·m²), surfaces.json, the firmwares' source")
    firmware()
    humps = hump()
    rest()
    points = grind()
    groove()
    heat(humps, points)
    throttle()
    wear(points)


if __name__ == "__main__":
    main()
