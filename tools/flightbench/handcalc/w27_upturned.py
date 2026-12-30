"""Hand numbers for w27-pilot-flight 1.10f: the upturned drone with the throttle held, and the ESC's start from before
Bluejay 0.21 (docs/reviews/w27-upturned.md, D-195).

It prints every number the note states and every literal the unit's tests assert, on w27_grinding.py's own functions
(MotorHealth's two nodes by hand, the firmwares' limits, the cells' bus), w27_strikes.py's start by the register and
drone.json as it is:

  1. the copper's heat in each state a rotor of the upturned drone can be in, and how much of a window a rotor would have
     to mill to fail in it;
  2. the ESC's start by its firmware's generation: the arm to the idle, a rotor the ground holds from the arm, and a lost
     rotor back in its run;
  3. the soil: how long a mill lasts on a rotor's way down, what a low disc can reach with the drone on its bottle, and a
     published cutting model's share of the fling;
  4. the dirt a gap can take;
  5. the throttle held, with the heat's own feedback on the current: flat on its payload the windings after 120 s at 0.30,
     0.45 and 0.60 of stick and the window in which a motor fails at 0.80 and at full throttle, the soonest any motor can
     fail, how much of its time a rotor must be in its run to fail inside the tipped lie's 240 s, and the least count of 24
     flights that says "most" (HeatTests' literals).

It flies nothing and is no part of the sim. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_upturned.py
"""
import contextlib
import io
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import cell_model as CM      # noqa: E402  the cells' circuit
import w27_grinding as G     # noqa: E402  the firmwares, the hump, the two nodes, the groove's sums
import w27_propulsion as WP  # noqa: E402  Betaflight's throttle curve
import w27_strikes as S      # noqa: E402  a start by the period register

A = G.A
RPM = G.RPM
KT, R, I0, RW20 = G.KT, G.R, G.I0, G.RW20
T = G.T_AIR
CUT, TMAX = G.IN["insulation_breakdown_c"], G.IN["magnet_max_temperature_c"]
MARGINS = (5, 25)        # P: motor.winding_hot_spot, K, the bounds of the draw (D-184)
STICKS = (0.30, 0.45, 0.60, 0.80, 1.00)
FLIGHTS, WINDOW = 24, 240.0   # HeatTests' tipped lie at 0.80: its seeds, and the throttle held, s
THR_MID, THR_EXPO = 50, 10   # P: FcSettings.Default's thr_mid and thr_expo (Betaflight's own defaults)
OLD, NEW = "Bluejay 0.19", "Bluejay 0.21"
REMANENCE = G.IN["magnet_remanence_coefficient_per_k"]   # P: -0.12 %/K
CHARGE = 0.9             # M: HeatScenarios.UpsideSetup's packs (SoilScenarios.Setup's StartPackCharge)


def quiet(f, *a):
    with contextlib.redirect_stdout(io.StringIO()):
        return f(*a)


def duty_of(stick):
    """The duty the controller asks of every motor at a throttle stick, the sticks centred and no rate to answer: Betaflight's curve
    after min_check (rc.c), then the motors' range from the idle (mixer.c)."""
    tab = WP.bf_table(THR_MID, THR_EXPO)
    t = max(0.0, (1000 * stick - 50) / 0.95)
    k = min(int(t // 100), 9)
    mixer = (tab[k] + (tab[k + 1] - tab[k]) * (t - 100 * k) / 100 - 1000) / 1000
    return A.IDLE + (1 - A.IDLE) * min(1.0, mixer)


def at_duty(duty, e, r, running=4, flux=1.0, more=0.0, load=1.0):
    """A free rotor's speed (rad/s), current and thrust at a duty, with `running` rotors alike on the bus e behind r. flux: the
    magnets' share of their cold flux, which Kt and Ke follow; more: the winding's resistance over its value at 15 °C, Ω; load: the share of
    a whole prop's torque and thrust its blades still ask."""
    lo, hi = 10.0, 3000.0
    for _ in range(80):
        w = (lo + hi) / 2
        i = (load * A.k_q(w, 1.0) * w * w + KT * I0) / (KT * flux)
        if duty * (e - running * r * duty * i) - (KT * flux * w + (R + more) * i) > 0:
            lo = w
        else:
            hi = w
    i = (load * A.k_q(w, 1.0) * w * w + KT * I0) / (KT * flux)
    return w, i, load * A.k_t(w, 1.0) * w * w


def held(duty, seconds, share=1.0, running=4, marks=(), short=None, period=1.0, charge=CHARGE, feedback=True, log=None, load=1.0):
    """A rotor in its run at a duty, with `running` alike on the cells' bus as it polarises, warms and empties (the scenario's packs,
    0.9 of their charge, at the air's 15 °C), its two nodes from the air's temperature. feedback: the heat's own, MotorHealth's: the
    magnets lose 0.12 % of their flux a kelvin of the rest's rise, and as much again past their 120 °C (the peak's), so Kt and Ke fall
    and the same duty draws more; the winding's resistance rises with its copper. share: the part of each period it is in its run; for
    the rest it is out of it with no current, turning at half its speed (A). Returns the windings and the rest at the end, °C, the
    time each mark is passed, s, and the current at the start and the end, A. log: a list each period adds (t, A, rpm, windings) to."""
    c, p = G.cells()
    k = CM.Packs(c, p["series"]["value"], p["parallel"]["value"], p["cell_capacity_ah"]["value"], T, T, 1.0)
    k.s = charge
    tw = ts = peak = T
    hit, t, first, amps, shorted = {}, 0.0, None, 0.0, False
    while t < seconds - 1e-9 and not (marks and all(m in hit for m in marks)):
        e, r = k.bus()
        keep = 1 - 1 / G.SLOTS if shorted else 1.0      # a shorted coil's share of the flux and of the copper is gone (MotorHealth)
        flux = keep * (1 + REMANENCE * (ts - T + max(0.0, peak - TMAX))) if feedback else 1.0
        more = RW20 * (keep * (1 + G.ALPHA * (tw - 20)) - (1 + G.ALPHA * (T - 20))) if feedback else 0.0
        w, amps, thrust = at_duty(duty, e, r, running, flux, more, load)
        first = amps if first is None else first
        if log is not None:
            log.append((t, amps, w * RPM, tw))
        for on, span in ((True, share * period), (False, (1 - share) * period)):
            if span <= 0:
                continue
            # once its coil has shorted the winding stays so, whatever its mean does while it is out of its run
            tw, ts, got = G.heat_run(amps if on else 0.0, w if on else w / 2, span, tw, ts, dt=0.005, marks=marks, short=(-1e9 if shorted else short))
            shorted = shorted or (short is not None and tw >= short)
            peak = max(peak, ts)
            for m, at in got.items():
                if m != "loop" and m not in hit:
                    hit[m] = t + at
            t += span
        k.step(running * duty * amps * share, thrust, period)
    return tw, ts, hit, first, amps


def fails(duty, share=1.0, running=4, margin=15, seconds=900):
    """When a coil shorts at its hot spot's margin and when the motor then fails (its mean at the cut-through), s; None for never."""
    _, _, hit, _, _ = held(duty, seconds, share, running, marks=(CUT - margin,))
    short = hit.get(CUT - margin)
    if short is None:
        return None, None
    _, _, hit, _, _ = held(duty, seconds, share, running, marks=(CUT,), short=CUT - margin)
    return short, hit.get(CUT)


def account():
    G.section("1. The copper's heat, state by state (D: w27_grinding's two nodes; one rotor in the state, the other three at the hover)")
    print(f"  the nodes: windings {G.CW:.2f} J/K, the rest {G.CS:.1f} J/K, {G.GWS} W/K between them ({G.CW / G.GWS:.2f} s); "
          f"to {CUT:.0f} °C the copper alone takes {G.CW * (CUT - T):.0f} J, the whole motor {(G.CW + G.CS) * (CUT - T) / 1e3:.1f} kJ")
    print("  the rest to the air at a 60 K rise: " + ", ".join(f"{G.ambient(60, rpm / RPM, 0)[0]:.2f} W/K at {rpm} rpm" for rpm in (0, 2000, 9000, 12000)))
    e, r = G.bus_at_rest()
    duty, _, amps_h, w_h, _ = quiet(G.hover)
    others = 3 * duty * amps_h
    print(f"  the bus at rest {e:.2f} V behind {r * 1e3:.1f} mΩ; the hover at {G.PAYLOAD} kg: duty {duty:.3f}, {amps_h:.1f} A, {w_h * RPM:.0f} rpm")

    def free(command):
        x = next(x for x in range(20000, 100, -10) if G.motor(x / RPM, command, G.FLOWN, others, e, r)[3] >= 0)
        return x, G.motor(x / RPM, command, G.FLOWN, others, e, r)[1]

    def hump(command):
        top, _ = free(command)
        best = max(range(200, top, 10), key=lambda x: G.motor(x / RPM, command, G.FLOWN, others, e, r)[3])
        _, a, _, t = G.motor(best / RPM, command, G.FLOWN, others, e, r)
        return best, a, t

    marks = (CUT - 15, CUT, ("s", TMAX))

    def row(name, a, rpm):
        tw, ts, hit = G.heat_run(a, rpm / RPM, 600, marks=marks)
        f = lambda m: f"{hit[m]:7.1f}" if m in hit else "  never"
        print(f"    {name:62s} {a:6.1f} {rpm:6.0f} {a * a * RW20:7.0f}   {f(CUT - 15)} {f(CUT)} {f(('s', TMAX))}   {tw:4.0f} / {ts:4.0f}")

    print("  held without end from 15 °C: s to a coil's short (a 15 K margin), to the motor's failure and to the magnets' 120 °C; \"never\": not in")
    print("  600 s, and then the temperatures it ends at:")
    print(f"    {'state':62s} {'A':>6s} {'rpm':>6s} {'Cu W':>7s}     short    fail magnets   end W / rest °C")
    for c in (0.30, 0.45, 0.60, 1.00):
        x, a = free(c)
        row(f"running free in its slot, command {c:.2f}", a, x)
    for c in (0.30, 0.45, 0.60, 1.00):
        b, a, t = hump(c)
        row(f"milling at the most the motor gives, command {c:.2f} ({t:.2f} N·m)", a, b)
    for c in (0.45, 0.60):
        x, _ = free(c)
        b, _, _ = hump(c)
        mid = (x + b) // 2
        _, a, _, tq = G.motor(mid / RPM, c, G.FLOWN, others, e, r)
        row(f"milling half way to the hump, command {c:.2f} ({tq:.2f} N·m)", a, mid)
    for name in (NEW, "BLHeli_S 16.7", OLD):
        f = G.FIRMWARES[name]
        row(f"a start try on a held blade, {name} ({f['beg']} of 255)", f["beg"] / 255 * e / R, 0)
    for c in (0.30, 0.45, 0.60, 1.00):
        row(f"stalled at the commanded duty {c:.2f} (no firmware does this for long)", c * e / (R + c * c * r), 0)

    def need(c, window):
        x, af = free(c)
        b, am, _ = hump(c)
        lo, hi = 0.0, window
        for _ in range(20):
            t = 0.5 * (lo + hi)
            tw, ts, _ = G.heat_run(af, x / RPM, window - t)
            _, _, hit = G.heat_run(am, b / RPM, t, tw, ts, marks=(CUT,))
            lo, hi = (lo, t) if CUT in hit else (t, hi)
        return hi

    print("  how long a rotor must mill at the hump to fail in a window, the rest of it running free (in one piece at the window's end):")
    for c in (0.30, 0.45, 0.60):
        b, a, _ = hump(c)
        n30, n60 = need(c, 30.0), need(c, 60.0)
        print(f"    command {c:.2f}: {a:.0f} A for {n30:.1f} s of 30 s ({'not possible' if n30 > 29.9 else f'{n30 / 30 * 100:.0f} %'}), {n60:.1f} s of 60 s ({n60 / 60 * 100:.0f} %)")
    return free


def starts():
    G.section("2. The ESC's start by its firmware's generation (P: the sources; D: on this motor)")
    e, r = G.bus_at_rest()
    idle = A.IDLE
    w_idle = next(x for x in range(20000, 0, -1) if (idle * e - KT * x / RPM) / R >= A.k_q(x / RPM, 1.0) * (x / RPM) ** 2 / KT + I0) / RPM
    print("  from the arm to the idle, by the register (w27_strikes.fly):")
    for name in (OLD, NEW, "BLHeli_S 16.7"):
        done, at, first = S.fly(idle, 0.95 * w_idle * RPM, (e, r), name)
        print(f"    {name:14s} its start over at {done:.3f} s, 95 % of the idle's {w_idle * RPM:.0f} rpm at {at:.3f} s")
    startup, initial, normal = G.held_attempt()
    attempt = startup + initial + normal
    print(f"  a rotor the ground holds from the arm, the throttle left down (the idle's command, {idle * 2047:.0f} of 2,047), an attempt {attempt:.2f} s:")
    for name in (OLD, NEW):
        f = G.FIRMWARES[name]
        tries = [min(f["beg"] / 255, idle + k * f.get("boost", 0) / 2047) for k in range(f["stalls"])]
        amps = [d * (e - r * d * (d * e / R)) / R for d in tries]
        tw = ts = T
        peak, t = T, f["arm"]
        for k, a in enumerate(amps):
            tw, ts, _ = G.heat_run(a, 0.0, attempt, tw, ts)
            peak, t = max(peak, tw), t + attempt
            if k < len(amps) - 1:
                tw, ts, _ = G.heat_run(0.0, 0.0, f["pause"], tw, ts)
                t += f["pause"]
        mean = sum(a * attempt for a in amps) / 30
        print(f"    {name:14s} {f['stalls']} starts at " + ", ".join(f"{a:.1f}" for a in amps) + f" A, stopped {t:.2f} s from the arm, its windings at {peak:.1f} °C "
              f"at the most (the air {T:.0f} °C), {mean:.2f} A in the mean of 30 s; the idle's duty for good, the known-wrong: {idle * e / R:.1f} A, "
              f"{G.heat_run(idle * e / R, 0.0, 30)[0]:.0f} °C after 30 s")
    print("  a running rotor lost and free at once (stopped), the throttle held: the power off, the start, and 95 % of the speed its command")
    print("  gives it with all four turning, s after the loss:")
    print("    stick   duty    free rpm     " + "   ".join(f"{n:>24s}" for n in (OLD, NEW)))
    out = {}
    for stick in STICKS:
        d = duty_of(stick)
        w, _, _ = at_duty(d, e, r)
        cells = []
        for name in (OLD, NEW):
            done, at, _ = S.fly(d, 0.95 * w * RPM, (e, r), name)
            cells.append(f"start over {done:.3f}, back {at:.3f}")
            out[(stick, name)] = at
        print(f"    {stick:4.2f}   {d:5.3f}   {w * RPM:7.0f}       " + "   ".join(f"{c:>24s}" for c in cells))
    return out


def soil():
    G.section("3. The soil: a mill's length, a low disc's reach, and a published cutting model beside the fling (D; the model P)")
    duty, _, amps_h, _, _ = quiet(G.hover)
    e, r = G.bus_at_rest()
    others = 3 * duty * amps_h

    def plunge(name, rpm0, command, sink, stop_depth=0.067, dt=1e-4):
        """A rotor's way down into a soil at a steady sink, its soil taken evenly (groove_sums), the motor under its limit by speed."""
        s = G.soil(name)
        q, rho = s["cohesion_pa"] * G.N_C, s["bulk_density_kg_m3"]
        w, t, heat, peak, sums = rpm0 / RPM, 0.0, 0.0, 0.0, {}
        while True:
            z = sink * t
            if z >= stop_depth:
                return "turns on to the bell", z, t, peak, heat
            _, a, _, torque = G.motor(w, command, G.FLOWN, others, e, r)
            if z > 1e-5:
                key = round(z * 1e5)
                sx, sxr, _, _ = sums.setdefault(key, G.groove_sums(key * 1e-5))
                torque -= (q * sx / w + rho * w * sxr) * sink
            w += dt * torque / G.J_ROTOR
            peak = max(peak, a)
            heat += max(a, 0.0) ** 2 * RW20 * dt
            t += dt
            if w * RPM < 190:
                return "stops", z, t, peak, heat

    print("  a rotor's way down into the dirt track, the soil taken evenly:")
    print("    entry                                    outcome                 depth mm   time ms   peak A   copper J")
    for rpm0, command, sink in ((2700, 0.06, 1.24), (9750, 0.60, 1.24), (9750, 0.60, 0.3), (9750, 0.60, 0.1)):
        o = plunge("dirt_track", rpm0, command, sink)
        print(f"    {rpm0:5d} rpm, command {command:.2f}, {sink:.2f} m/s    {o[0]:22s} {o[1] * 1e3:7.1f} {o[2] * 1e3:9.1f} {o[3]:8.0f} {o[4]:9.0f}")

    # The pose: the bottle on top, Ø80 mm, lying fore and aft, its axis 68 mm over the arms' plane (D-050); the props' plane 35 mm
    # over it; a hub 159.8 mm out; the bell's edge 18.6 mm from the hub (drone.json's parts).
    rad = G.RADIUS
    rb, yb, yp, xh, rbell = 0.040, 0.068, 0.035, 0.15981, 0.0186

    def height(x, phi):
        return rb + (yb - yp) * math.cos(phi) - x * math.sin(phi)

    def tilt(x):
        lo, hi = 0.0, 1.0
        for _ in range(60):
            m = 0.5 * (lo + hi)
            lo, hi = (m, hi) if height(x, m) > 0 else (lo, m)
        return hi

    t_rim, t_bell = tilt(xh + rad), tilt(xh + rbell)
    n, vol = 400, 0.0
    for i in range(n):
        for j in range(n):
            u, v = (i + 0.5) / n * 2 * rad - rad, (j + 0.5) / n * 2 * rad - rad
            d = -height(xh + u, t_bell)
            if u * u + v * v <= rad * rad and d > 0:
                vol += d / math.cos(t_bell) * (2 * rad / n) ** 2
    print(f"  on its back on the bottle a low disc's rim touches at {math.degrees(t_rim):.1f}° of roll and its bell bears at {math.degrees(t_bell):.1f}°, "
          f"the rim then {-height(xh + rad, t_bell) * 1e3:.0f} mm deep; the soil on the way is {vol * 1e6:.0f} cm³: "
          f"{vol * G.soil('dirt_track')['bulk_density_kg_m3']:.2f} kg of the track, {vol * G.soil('meadow_sod')['bulk_density_kg_m3']:.2f} kg of sod")
    feeds = ", ".join(f"{v} m/s is {v * 30:.0f} m" for v in (0.1, 0.3))
    print(f"    a steady feed for 30 s would need {feeds} of sink; the drone has that {-height(xh + rad, t_bell) * 1e3:.0f} mm once")

    def lam(alpha, delta=math.atan(0.5), phi=math.radians(32)):
        beta = math.pi / 2 - (2 * alpha + delta + phi) / 2
        return math.sin(alpha) / math.sin(alpha + beta) * math.cos(phi) / math.sin(alpha + beta + delta + phi) * math.sin(alpha + delta)

    print("  Miedema, The Delft Sand, Clay and Rock Cutting Model, eq. 5-21 and 5-23 (P): F = ρ·v²·h·w·λ, soil on the blade μ 0.5, φ 32°;")
    print("    λ by the blade's angle to its motion: " + ", ".join(f"{a}° {lam(math.radians(a)):.3f}" for a in (10, 20, 45, 60))
          + "; the sim's fling takes the whole frontal height, λ 1")


def dirt():
    G.section("4. The dirt a gap can take (D: ContactSpec's shares, D-189)")
    share, fill = 0.20 * 0.4 * 0.25 * 0.00238, 0.70e-3   # D: DustShare × VentPassage × MouthShare × the openings over the disc (w27_dirt.py); the gap's loose fill, kg
    print(f"  of the dry soil a prop carves {share:.2e} reaches the gap; its loose fill is {fill * 1e3:.2f} g, so a fill needs {fill / share:.1f} kg carved,")
    print(f"    and at the adverse bound (1.2e-3) {fill / 1.2e-3:.2f} kg; a low disc's whole reach on the bottle is under 0.7 kg, once")


def throttle(back, free):
    G.section("5. The throttle held (D): the flat lie's windings and failures, and the soonest a motor can fail (HeatTests' literals)")
    e, r = G.bus_at_rest()
    print(f"  the stick through Betaflight's curve ({THR_MID} / {THR_EXPO}) and the motors' range from the idle; all four in their runs (the drone flat on")
    print(f"  its payload, every prop clear), on the cells' bus as it polarises, warms and empties (the scenario's packs at {CHARGE} of their charge),")
    print("  from the air's 15 °C, with the heat's own feedback: the magnets lose 0.12 % of flux a kelvin, and as much again past 120 °C, so the")
    print("  same duty draws more; the copper's resistance rises:")
    print("    stick   duty    A at once   rpm at once    after 120 s: A, windings / the rest, °C (windings without the feedback)")
    for stick in STICKS[:3]:
        d = duty_of(stick)
        w, _, _ = at_duty(d, e, r)
        tw, ts, _, a0, a1 = held(d, 120.0)
        cold, _, _, _, _ = held(d, 120.0, feedback=False)
        print(f"    {stick:4.2f}   {d:5.3f}   {a0:7.1f}     {w * RPM:8.0f}        {a1:5.1f} A, {tw:4.0f} / {ts:4.0f}   ({cold:.0f})")
    print(f"  so at 0.30, 0.45 and 0.60 no coil's hot spot (the mean and 5 to 25 K) nears the cut-through's {CUT:.0f} °C in 120 s")
    print("  at 0.80 and at full the heat runs away: the hotter magnets, the more current. A coil shorts where the mean and its margin (5 to 25 K,")
    print("  drawn a motor) pass 300 °C; the motor fails where the mean does, the shorted coil's twelfth of flux and copper gone:")
    print("    stick   rotors on the bus   A at 1 s / 30 s / at the short   a coil shorts, s (margin 25 / 5 K)   the motor fails, s (margin 25 / 5 K)")
    f = lambda x: " never" if x is None else f"{x:6.1f}"
    out = {}
    for stick in (0.80, 1.00):
        d = duty_of(stick)
        for running in (4, 2, 1):
            a, b = fails(d, 1.0, running, MARGINS[1]), fails(d, 1.0, running, MARGINS[0])
            log = []
            held(d, (a[0] or 300.0), running=running, log=log)
            amps = lambda at: next((x[1] for x in log if x[0] >= at), log[-1][1])
            out[(stick, running)] = (a, b)
            print(f"    {stick:4.2f}   {running:9d}            {amps(1):5.1f} / {amps(30):5.1f} / {log[-1][1]:5.1f}             {f(a[0])} / {f(b[0])}                       {f(a[1])} / {f(b[1])}")
    print("  the window of a flight's first failure (HeatTests): flat on its payload, all four turning, a motor fails between the soonest short")
    for stick in (0.80, 1.00):
        a, b = out[(stick, 4)]
        print(f"    and the latest failure, at {stick:.2f} from {a[0]:.1f} to {max(a[1], b[1]):.1f} s;")
    alone = out[(1.00, 1)]
    print(f"  tipped on its props no motor fails sooner than one at full duty alone on the bus, in its run all the time: {min(alone[0][1], alone[1][1]):.1f} s (its coil")
    print(f"    shorts from {alone[0][0]:.1f} s), at any stick, since the rate loop may give one motor its full duty; how much later is the flight's")
    shares = {stick: [(k / 20, fails(duty_of(stick), k / 20, seconds=WINDOW)[1]) for k in range(20, 9, -1)] for stick in (0.80, 1.00)}
    print(f"  the share of its time a rotor must be in its run at the stick's duty for its motor to fail inside {WINDOW:.0f} s (all four alike, a 15 K margin):")
    for stick, row in shares.items():
        print(f"    {stick:4.2f}: " + ", ".join(f"{sh * 100:.0f} % {'never' if at is None else f'{at:.0f} s'}" for sh, at in row))
    above = lambda k: sum(math.comb(FLIGHTS, j) for j in range(k, FLIGHTS + 1)) / 2 ** FLIGHTS
    most = next(k for k in range(FLIGHTS + 1) if above(k) < 0.01)
    lo, hi, _ = G.sections()
    left = lambda tip: sum(min(b, tip) ** 4 - min(a, tip) ** 4 for a, b in zip(lo, hi)) / sum(b ** 4 - a ** 4 for a, b in zip(lo, hi))
    for tip in (0.100, 0.077):
        tw, _, _, a0, _ = held(duty_of(0.80), WINDOW, load=left(tip))
        print(f"  a prop cut to {tip * 1e3:.0f} mm asks {left(tip) * 100:.0f} % of its torque (by its blades' ∫r³dr, the chord even: A): {a0:.1f} A at 0.80, its windings at {tw:.0f} °C after {WINDOW:.0f} s")
    print(f"  so a drone whose rotors stay in their runs with their blades on fails a motor in every flight at 0.80, and one that has cut them back in none;")
    print(f"    what is asked is most flights (D-195). A rate of one flight in two gives {most} or more of {FLIGHTS} in {above(most) * 100:.2f} % of sets ({most - 1} in {above(most - 1) * 100:.2f} %): {most} is the least")
    print("    count that says \"most\" at one in a hundred")
    print("  a lost rotor is back in its run (section 2) in " + ", ".join(f"{back[(s, OLD)]:.2f} s at {s:.2f}" for s in (0.80, 1.00))
          + f" on {OLD}; on {NEW} in " + ", ".join(f"{back[(s, NEW)]:.2f} s" for s in (0.80, 1.00)) + ", if the ground lets it turn at 2 % of duty")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    print("w27 upturned by hand: drone.json, surfaces.json, the firmwares' source (w27_grinding.py's and w27_strikes.py's functions)")
    free = account()
    back = starts()
    soil()
    dirt()
    throttle(back, free)


if __name__ == "__main__":
    main()
