"""Hand numbers for w26-air-and-battery 1.2: the cell's circuit and the pack's temperature (design 2.3-2.7).

    python tools/flightbench/handcalc/cell_model.py           # from drone.json's cell block, as the file is
    python tools/flightbench/handcalc/cell_model.py --block   # the cell block design 2.4's provisional set makes (to paste)

--block builds each pack's cell block from design 2.4's provisional numbers and the file's own geometry: the tables on the
21-point grid of states of charge (U0 the pack's own ocv_v; R_j = R_j° · g_j(s), g_j linear between s 0.1, 0.5 and 0.9 and
held outside; D(s) S8's ΔS over Faraday's constant, linear between s 0.2 and 0.9 and held outside), the pack's surface and
width from its box, the share of its plan under the rotors' discs and the wash's speed there over v_h, 1 + z/√(z² + R²).

The default reads the file's cell block and prints:
  1. a(T) at the design's temperatures (TheTemperatureLawIsOneAtItsReference's literals);
  2. a 5 A step at 23 °C and half charge in still air: the resistance at the first sub-step, at 2 s and at 10 s
     (AStepSagsAtOnceThenWithALag's and TheRowsTheCellIsBuiltFrom's literals), and the same pulse at −5 and 25 °C;
  3. a 5 A discharge from −40 °C in still air: the lowest voltage in the first 100 mA·h (TheRowsTheCellIsBuiltFrom);
  4. design 2.7's table for the drone with 3 kg, flown as a static hover (no controller, no motor lag, no climb):
     the liftoff, the hover after 60 s, a 3 s full command and the recovery, in Mild, Frost kept warm and Frost
     cold-soaked; and the 5-minute cold hover (the throttle and the packs' temperature).
  5. the 6.5 kg heavy corner at full throttle, held at rest for 2 s from the pairs at rest at 15 °C, from 50 % charge to
     empty: the loaded cell, the thrust over the weight, where the 3.00 V warning sets and the margin at the 2.5 V cut-off
     (TheLowVoltageSignalAndTheCutOffUnderFullThrottle's and TheHeavyCornerAtLowCharge's literals), on the cells and on the
     packs' law without them (n_s·OCV behind n_s·R/n_p, r_cell_ohm: model 123's).
The cell is integrated here with exact exponentials for the pairs and explicit Euler for the charge and the temperature,
at 0.25 ms for a cell and 10 ms for the drone: a scheme of its own, not the core's. It flies nothing.
Labels: published (P), derived (D), assumed (A); "provisional, task 1.3" on every cell number.
"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import air as A  # noqa: E402  the drone's motor and props (drone.json), and the air's state

ROOT = A.ROOT
SPEC = A.SPEC
KELVIN = A.KELVIN
G = A.G
SIGMA_SB = 5.670374419e-8                 # P: CODATA 2018
K_AIR, NU_AIR, PR_AIR = 0.0253, 1.48e-5, 0.71   # P: Incropera at 15 °C (ContactSpec's)
FARADAY = 96485.33212                      # P
H = 0.00025                                # D: the core's sub-step, 1 ms / 4 loops

# --- design 2.4's provisional set (A until task 1.3 identifies each) ---------------------------------------------------
T_REF = 23.0                               # P: S1's sheet
R0_REF, R1_REF, R2_REF = 0.0073, 0.0055, 0.0072   # D: S1 x S4; 10 s at 12.8 mΩ; the long pulse at 20 mΩ
C1, C2 = 727.0, 16700.0                    # D: τ1 4.0 s, τ2 120 s
G_AT = (0.1, 0.5, 0.9)
G0, G1, G2 = (1.10, 1.0, 1.06), (1.66, 1.0, 1.38), (1.60, 1.0, 0.89)   # P (S5's P28A), assumed for this cell
LAW = [0.33, 0.64, 2000.0, 0.03, 7500.0]   # D: fitted by hand to S2's temperature chart
S8_SOC = (0.9, 0.8, 0.7, 0.6, 0.5, 0.4, 0.3, 0.2)
S8_DS = (9.60, 10.50, 5.10, 6.76, 19.42, 14.33, 6.76, -5.60)          # P: S8 Table 3, J/(mol·K)
CELL_MASS, C_P = 0.0705, 1000.0            # P (the pack's note), A (inside 950-1100)
EMISSIVITY, WRAP = 0.9, 0.01               # A: shrink wrap; the wrap's contact, band 0-0.04
CELL_D, CELL_L = 0.02145, 0.07005          # P: the P50B's Ø21.45 × 70.05 mm (the pack's note)


def lerp(xs, ys, x):
    """Linear between the points, held past the ends."""
    if x <= xs[0]:
        return ys[0]
    for a, b, ya, yb in zip(xs, xs[1:], ys, ys[1:]):
        if x <= b:
            return ya + (yb - ya) * (x - a) / (b - a)
    return ys[-1]


def rounded(x, step):
    return round(round(x / step) * step, 12)


def geometry(pack):
    """The pack's box: its surface, its width across the flow, its share under the discs and the wash's ratio there."""
    part = next(p for p in SPEC["parts"] if p["name"] == pack["part"])
    (px, py, pz), (sx, sy, sz) = part["position_m"]["value"], part["size_m"]["value"]
    surface = 2 * (sx * sy + sx * sz + sy * sz)
    width = (sx + sy) / 2
    radius = A.PROPS["diameter_m"] / 2
    hubs = [m["position_m"]["value"] for m in SPEC["motors"]]
    n, inside = 400, 0
    for a in range(n):
        x = px - sx / 2 + (a + 0.5) * sx / n
        for b in range(n):
            z = pz - sz / 2 + (b + 0.5) * sz / n
            if any((x - h[0]) ** 2 + (z - h[2]) ** 2 < radius * radius for h in hubs):
                inside += 1
    share = inside / (n * n)
    z = sum(h[1] for h in hubs) / 4 - py
    ratio = 1 + z / math.sqrt(z * z + radius * radius)
    return surface, width, share, ratio, z, radius


def block(pack):
    soc = [k / 20 for k in range(21)]
    ocv = pack["ocv_v"]["value"]
    surface, width, share, ratio, z, radius = geometry(pack)
    ds = [x / FARADAY for x in S8_DS]
    note = "provisional, task 1.3: "

    def table(r, g):
        return [rounded(r * lerp(G_AT, g, s), 1e-7) for s in soc]

    def v(value, label, text):
        return {"value": value, "label": label, "note": note + text}

    return {
        "reference_temperature_c": v(T_REF, "published", "the P50B sheet's 23 °C (S1), where a(T) is 1 and D(s) adds nothing"),
        "soc": v(soc, "derived", "the tables' grid, 0 to 1 by 0.05"),
        "ocv_v": v(ocv, "assumed", "U0(s) at 23 °C: the pack's own ocv_v, checked at one point (3.98 V at 0.8 against S2's 0.2C curve plus 1 A × 20 mΩ); 1.3 digitises S1's 0.2C curve"),
        "r0_ohm": v(table(R0_REF, G0), "derived", "R0°·g0(s): R0° 7.3 mΩ, S1's DC 12.8 mΩ × S4's 7.86/13.8 (the P45B's 0.2 s share), above S1's AC 6.5 mΩ; g0 1.10/1/1.06 at s 0.1/0.5/0.9 (S5's P28A, published for that cell), linear between, held outside"),
        "r1_ohm": v(table(R1_REF, G1), "derived", "R1°·g1(s): R1° 5.5 mΩ, so the 10 s resistance is S1's 12.8 mΩ (12.9 by this set) and the 2 s one 9.6 mΩ (S7's bench 9.3-9.5); g1 1.66/1/1.38 (S5's P28A)"),
        "r2_ohm": v(table(R2_REF, G2), "derived", "R2°·g2(s): R2° 7.2 mΩ, so the long pulse totals 20 mΩ (S2's rate chart, 17 ± 3 mΩ at 1000 mA·h from 1 to 10 A; S5's P30B scaled by capacity 18.9); g2 1.60/1/0.89 (S5's P28A)"),
        "c1_f": v(C1, "derived", "τ1 = R1°·C1 = 4.0 s, its pulse length assumed (S6's series to read)"),
        "c2_f": v(C2, "derived", "τ2 = R2°·C2 = 120 s (S5's P30B pairs at 20 s and 176 s)"),
        "temperature_law": v(LAW, "derived", "a(T) = f_e + f_i·exp(B_i(1/T − 1/T_r)) + f_c·exp(B_c(1/T − 1/T_r)): f_e, f_i, B_i K, f_c, B_c K, shaped by hand on S2's temperature chart (0, 10, 23, 45, 60 °C and the −40 °C dip) and S3's −5 °C ratio; a(−15 °C) 3.31; the activation energies 17 and 62 kJ/mol"),
        "entropy_v_per_k": v([rounded(lerp(S8_SOC[::-1], ds[::-1], s), 1e-9) for s in soc], "assumed", "D(s) = ΔS/F: S8's Table 3 for an NCA 18650 at s 0.9 … 0.2 (9.60, 10.50, 5.10, 6.76, 19.42, 14.33, 6.76, −5.60 J/(mol·K)) over Faraday's constant, linear between, held outside; published for that cell"),
        "cell_mass_kg": v(CELL_MASS, "published", "the P50B's 70.5 g (71 g maximum, S1)"),
        "specific_heat_j_per_kg_k": v(C_P, "assumed", "inside the published 950-1100 (S9 to read); S2's 50 and 60 A curves ending at 80 °C give about 1100 by an energy balance"),
        "surface_m2": v(round(surface, 5), "derived", "the pack part's box, 2(xy + xz + yz) of its size_m"),
        "width_m": v(round(width, 4), "derived", "the pack part's mean width across the flow, (x + y)/2 of its size_m: the correlations' length"),
        "wash_share": v(round(share, 3), "derived", "the share of the pack's plan within a prop's radius of a hub (cell_model.py, from the parts, the motors and the props)"),
        "wash_speed_ratio": v(round(ratio, 4), "derived", f"the actuator disc's wash at the pack, 1 + z/√(z² + R²), z {z:.3f} m below the hubs, R {radius:.3f} m (published law)"),
        "emissivity": v(EMISSIVITY, "assumed", "the shrink wrap's"),
        "wrap_resistance_m2_k_per_w": v(WRAP, "assumed", "the wrap touches each cell along a strip and bridges air pockets: band 0-0.04, the model's largest unknown (design 6)"),
    }


# --- the model, from a block ------------------------------------------------------------------------------------------
class Cell:
    def __init__(self, b, series=1, parallel=1):
        val = {k: x["value"] for k, x in b.items()}
        self.tr, self.soc, self.ocv = val["reference_temperature_c"], val["soc"], val["ocv_v"]
        self.r = (val["r0_ohm"], val["r1_ohm"], val["r2_ohm"])
        self.c1, self.c2, self.law, self.d = val["c1_f"], val["c2_f"], val["temperature_law"], val["entropy_v_per_k"]
        self.mass, self.cp = val["cell_mass_kg"], val["specific_heat_j_per_kg_k"]
        self.surface, self.width, self.share, self.ratio = val["surface_m2"], val["width_m"], val["wash_share"], val["wash_speed_ratio"]
        self.eps, self.wrap = val["emissivity"], val["wrap_resistance_m2_k_per_w"]
        self.n = series * parallel

    def a(self, t):
        fe, fi, bi, fc, bc = self.law
        x = 1 / (t + KELVIN) - 1 / (self.tr + KELVIN)
        return fe + fi * math.exp(bi * x) + fc * math.exp(bc * x)

    def coeffs(self, s, t):
        if s < self.soc[0]:
            u0 = max(0.0, self.ocv[0] + (s - self.soc[0]) / (self.soc[1] - self.soc[0]) * (self.ocv[1] - self.ocv[0]))
        else:
            u0 = lerp(self.soc, self.ocv, s)
        d = lerp(self.soc, self.d, s)
        a = self.a(t)
        r0, r1, r2 = (lerp(self.soc, r, s) * a for r in self.r)
        return u0 + (t - self.tr) * d, r0, r1, r2, r1 * self.c1, r2 * self.c2, d

    def conductance(self, t, ta, u, vh, air_k=K_AIR, air_nu=NU_AIR):
        tk, tak = t + KELVIN, ta + KELVIN
        d = self.width

        def forced(speed):
            if speed <= 0:
                return 0.0
            re = speed * d / air_nu
            nu = 0.3 + 0.62 * re ** 0.5 * PR_AIR ** (1 / 3) / (1 + (0.4 / PR_AIR) ** (2 / 3)) ** 0.25 * (1 + (re / 282000) ** 0.625) ** 0.8
            return nu * air_k / d

        uw = math.hypot(u, self.ratio * vh)
        hf = self.share * forced(uw) + (1 - self.share) * forced(u)
        rise = abs(t - ta)
        ra = G / ((tk + tak) / 2) * rise * d ** 3 * PR_AIR / air_nu ** 2
        nn = 0.60 + 0.387 * ra ** (1 / 6) / (1 + (0.559 / PR_AIR) ** (9 / 16)) ** (8 / 27)
        hn = nn * nn * air_k / d
        hc = (hf ** 3 + hn ** 3) ** (1 / 3)
        hr = self.eps * SIGMA_SB * (tk * tk + tak * tak) * (tk + tak)
        return 1 / (self.wrap / self.surface + 1 / (self.surface * (hc + hr)))


def bare(b):
    """The cell alone on a bench: its own surface and diameter, no wash, no pack wrap."""
    c = Cell(b)
    c.surface = math.pi * CELL_D * CELL_L + 2 * math.pi * (CELL_D / 2) ** 2
    c.width, c.share, c.wrap = CELL_D, 0.0, 0.0
    return c


def air_ratios(t):
    _, sigma, m, n = A.air(t)
    return K_AIR * m, NU_AIR * n


def pulse(c, t0, amps, seconds, q_ah, s0=0.5, ta=None, dt=H):
    """A constant-current pulse on a rested cell in still air: the terminal voltage over time (exact pairs, Euler s and T)."""
    ta = t0 if ta is None else ta
    k, nu = air_ratios(ta)
    s, t, v1, v2 = s0, t0, 0.0, 0.0
    u, r0, *_ = c.coeffs(s, t)
    rest = u
    out, time = [], 0.0
    steps = int(round(seconds / dt))
    for _ in range(steps):
        u, r0, r1, r2, t1, t2, d = c.coeffs(s, t)
        v1 = amps * r1 + (v1 - amps * r1) * math.exp(-dt / t1)
        v2 = amps * r2 + (v2 - amps * r2) * math.exp(-dt / t2)
        q = amps * amps * r0 + v1 * v1 / r1 + v2 * v2 / r2 - amps * (t + KELVIN) * d
        t += dt * (q - c.conductance(t, ta, 0, 0, k, nu) * (t - ta)) / (c.mass * c.cp)
        s -= amps * dt / (q_ah * 3600)
        time += dt
        out.append((time, u - amps * r0 - v1 - v2, s, t))
    return rest, out


def section(title):
    print()
    print(title)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    packs = SPEC["packs"]
    if "--block" in sys.argv:
        print(json.dumps(block(packs[0]), ensure_ascii=False, indent=2))
        return
    if "cell" not in packs[0]:
        print("drone.json's packs carry no cell block yet: run with --block")
        return
    b = packs[0]["cell"]
    q_ah = packs[0]["cell_capacity_ah"]["value"]
    series, parallel = packs[0]["series"]["value"], packs[0]["parallel"]["value"]
    c = Cell(b, series, parallel)
    surface, width, share, ratio, z, radius = geometry(packs[0])
    print("The cell's block (drone.json, provisional until task 1.3) and the pack's geometry (D)")
    print(f"  pack box: surface {surface:.5f} m², width {width:.4f} m, under the discs {share:.4f}, wash ratio {ratio:.4f} (z {z:.3f} m, R {radius:.3f} m)")
    print(f"  heat capacity {c.n * c.mass * c.cp:.1f} J/K a pack ({c.n} cells)")

    section("1. The temperature law a(T) (D): exactly 1 at T_r; TheTemperatureLawIsOneAtItsReference")
    temps = (-40, -15, -5, 0, 10, 15, 20, 23, 30, 45, 60)
    print("  " + "  ".join(f"{t:>4} °C {c.a(t):.4f}" for t in temps))

    section("2. A 5 A step at 23 °C and half charge, a bare cell in still air (D): AStepSagsAtOnceThenWithALag, TheRowsTheCellIsBuiltFrom")
    u, r0, r1, r2, t1, t2, d = c.coeffs(0.5, 23)
    first = r0 + H / (t1 + H) * r1 + H / (t2 + H) * r2
    print(f"  coefficients: U {u:.4f} V, R0 {1e3 * r0:.4f}, R1 {1e3 * r1:.4f}, R2 {1e3 * r2:.4f} mΩ, τ1 {t1:.3f} s, τ2 {t2:.2f} s")
    print(f"  the first sub-step's resistance (backward Euler at 0.25 ms, the core's): {1e3 * first:.5f} mΩ (rows: 6.5-8.2)")
    cell = bare(b)
    rest, run = pulse(cell, 23, 5.0, 10, q_ah)
    for at in (2.0, 10.0):
        v = next(x for x in run if x[0] >= at - 1e-9)
        circuit = r0 + r1 * (1 - math.exp(-at / t1)) + r2 * (1 - math.exp(-at / t2))
        print(f"  at {at:4.1f} s: the pulse's (rest − V)/I {1e3 * (rest - v[1]) / 5:.4f} mΩ (the circuit alone {1e3 * circuit:.4f}; "
              f"the charge's drift and the self-heating the rest), cell {v[3] - 23:+.4f} K")
    for t0 in (-5, 25):
        rest, run = pulse(bare(b), t0, 5.0, 10, q_ah)
        print(f"  the same pulse at {t0:>3} °C: 10 s resistance {1e3 * (rest - run[-1][1]) / 5:.4f} mΩ")
    r_m5 = (lambda r: (r[0] - r[1][-1][1]) / 5)(pulse(bare(b), -5, 5.0, 10, q_ah))
    r_25 = (lambda r: (r[0] - r[1][-1][1]) / 5)(pulse(bare(b), 25, 5.0, 10, q_ah))
    print(f"  −5 °C over 25 °C: {r_m5 / r_25:.4f} (S3: 1.98; held out, task 1.3)")

    section("3. 5 A from −40 °C, a bare full cell in still air at −40 °C (D): TheRowsTheCellIsBuiltFrom (S2: 2.63 V)")
    rest, run = pulse(bare(b), -40, 5.0, 100 / 5 * 3.6, q_ah, s0=1.0, dt=0.001)
    low = min(run, key=lambda x: x[1])
    print(f"  rest {rest:.4f} V; lowest {low[1]:.4f} V at {low[0]:.2f} s ({low[0] * 5 / 3.6:.1f} mA·h), the cell then {low[3]:.2f} °C; "
          f"at 100 mA·h {run[-1][1]:.4f} V, {run[-1][3]:.2f} °C")

    drone(c, b, q_ah, series, parallel)
    corner(c, packs[0], q_ah, series, parallel)


def motor_at(w, sigma):
    i = A.k_q(w, sigma) * w * w / A.KT + A.I0
    return i, A.KT * w + A.R_MOTOR * i


def hover_duty(mass, sigma, e, r):
    """A static hover: the ESCs' duty and the mixer, the motor's current, a rotor's thrust; the bus E behind r (V, Ω)."""
    thrust = mass * G / 4
    w = math.sqrt(thrust / A.k_t(1000, sigma))
    for _ in range(60):
        w = math.sqrt(thrust / A.k_t(w, sigma))
    i, vm = motor_at(w, sigma)
    a = 4 * r * i
    duty = (e - math.sqrt(e * e - 4 * a * vm)) / (2 * a)
    return duty, (duty - A.IDLE) / (1 - A.IDLE), i, thrust


def full_duty(sigma, e, r):
    lo, hi = 100.0, 3000.0
    for _ in range(100):
        w = (lo + hi) / 2
        i, vm = motor_at(w, sigma)
        if e - 4 * r * i - vm > 0:
            lo = w
        else:
            hi = w
    i, vm = motor_at(w, sigma)
    return 1.0, i, A.k_t(w, sigma) * w * w


class Packs:
    """Both packs alike, as one: the cells' state; the bus is n_s·(U − v1 − v2) behind n_s·R0/(2·n_p)."""

    def __init__(self, c, series, parallel, q_ah, t0, ta, sigma):
        self.c, self.ns, self.strings, self.q = c, series, 2 * parallel, q_ah
        self.s, self.t, self.v1, self.v2, self.ta = 1.0, t0, 0.0, 0.0, ta
        self.k, self.nu = air_ratios(ta)
        self.rho_area = 2 * 1.225 * sigma * math.pi * (A.PROPS["diameter_m"] / 2) ** 2

    def bus(self):
        u, r0, *_ = self.c.coeffs(self.s, self.t)
        return self.ns * (u - self.v1 - self.v2), self.ns * r0 / self.strings

    def step(self, bus_amps, rotor_thrust, dt):
        c = self.c
        u, r0, r1, r2, t1, t2, d = c.coeffs(self.s, self.t)
        i = bus_amps / self.strings
        self.v1 = i * r1 + (self.v1 - i * r1) * math.exp(-dt / t1)
        self.v2 = i * r2 + (self.v2 - i * r2) * math.exp(-dt / t2)
        q = i * i * r0 + self.v1 ** 2 / r1 + self.v2 ** 2 / r2 - i * (self.t + KELVIN) * d
        vh = math.sqrt(max(rotor_thrust, 0) / self.rho_area)
        g = c.conductance(self.t, self.ta, 0, vh, self.k, self.nu)
        self.t += dt * (c.n * q - g * (self.t - self.ta)) / (c.n * c.mass * c.cp)
        self.s -= i * dt / (self.q * 3600)


def drone(c, b, q_ah, series, parallel):
    mass = A.DRY + 3
    section(f"4. Design 2.7: the drone with 3 kg ({mass:.3f} kg) on full packs, a static hover (D; the core flies the real thing)")
    cases = (("Mild, pack 15 °C", 15, 15), ("Frost, pack kept at 20 °C", -15, 20), ("Frost, pack cold-soaked", -15, -15))
    dt = 0.01
    for name, ta, t0 in cases:
        sigma = A.air(ta, 0, 0.8 if ta < 0 else 0.0)[1]
        p = Packs(c, series, parallel, q_ah, t0, ta, sigma)
        u, r0, r1, r2, t1, t2, d = c.coeffs(1.0, t0)
        twin = Packs(c, series, parallel, q_ah, t0, ta, sigma)  # the same hover without the punch: the hover's own level
        e, r = p.bus()
        _, mixer0, *_ = hover_duty(mass, sigma, e, r)

        def hover(seconds, pk=p):
            for _ in range(int(round(seconds / dt))):
                e, r = pk.bus()
                duty, _, i, thrust = hover_duty(mass, sigma, e, r)
                pk.step(4 * duty * i, thrust, dt)
            e, r = pk.bus()
            duty, mixer, i, _ = hover_duty(mass, sigma, e, r)
            return e - r * 4 * duty * i, mixer

        lead = 10 if t0 < ta + 1e-9 and t0 < 0 else 60
        before, mixer_before = hover(lead)
        hover(lead + 3, twin)
        punch = []
        for k in range(int(round(3 / dt))):
            e, r = p.bus()
            _, i, f = full_duty(sigma, e, r)
            p.step(4 * i, f, dt)
            if k + 1 in (20, 300):
                e, r = p.bus()
                _, i, f = full_duty(sigma, e, r)
                punch.append((e - r * 4 * i, 4 * f / (mass * G)))
        after = [hover(0.5)[0], hover(4.5)[0], hover(25)[0]]
        level = [hover(0.5, twin)[0], hover(4.5, twin)[0], hover(25, twin)[0]]
        print(f"  {name}: cell R0/R1/R2 {1e3 * r0:.1f}/{1e3 * r1:.1f}/{1e3 * r2:.1f} mΩ, τ1/τ2 {t1:.1f}/{t2:.0f} s; liftoff mixer {100 * mixer0:.1f} %")
        print(f"    hover {lead} s: bus {before:.2f} V, mixer {100 * mixer_before:.1f} %; full command 0.2 s in {punch[0][0]:.2f} V, T/W {punch[0][1]:.2f}; "
              f"3 s in {punch[1][0]:.2f} V, T/W {punch[1][1]:.2f}; the drop 0.2 → 3 s {punch[0][0] - punch[1][0]:.2f} V")
        print(f"    after the punch, under the hover before it: 0.5 s {before - after[0]:.2f} V, 5 s {before - after[1]:.2f} V, 30 s {before - after[2]:.2f} V; "
              f"pack {p.t:.1f} °C")
        print(f"    under the twin's hover then (APunchOutSagsWithALagAndRecovers: ≥ 0.3 V at 0.5 s, within 0.1 V at 30 s): "
              f"0.5 s {level[0] - after[0]:.2f} V, 5 s {level[1] - after[1]:.2f} V, 30 s {level[2] - after[2]:.2f} V")

    section("   The cold hover, 5 minutes in Frost (design 2.7, AColdPackSagsHardAndWarms), and the isothermal pack")
    sigma = A.air(-15, 0, 0.8)[1]
    rows = {}
    for name, t0, iso in (("kept warm (20 °C)", 20, False), ("cold-soaked (−15 °C)", -15, False), ("cold-soaked, isothermal", -15, True)):
        p = Packs(c, series, parallel, q_ah, t0, -15, sigma)
        if iso:
            p.c = Cell(b, series, parallel)
            p.c.cp = float("inf")
        e, r = p.bus()
        _, start, *_ = hover_duty(mass, sigma, e, r)
        at = {}
        for k in range(1, int(round(300 / dt)) + 1):
            e, r = p.bus()
            duty, mixer, i, thrust = hover_duty(mass, sigma, e, r)
            p.step(4 * duty * i, thrust, dt)
            if k % 100 == 0:
                at[k // 100] = (mixer, p.t)
        rows[name] = (start, at)
        print(f"  {name}: liftoff mixer {100 * start:.1f} %; at 1 s {100 * at[1.0][0]:.1f} %, 2 min {100 * at[120.0][0]:.1f} %, "
              f"5 min {100 * at[300][0]:.1f} %; pack {at[120][1]:.1f} °C at 2 min, {at[300][1]:.1f} °C at 5 min")
    warm = rows["kept warm (20 °C)"]
    print(f"  kept warm: the pack within {max(abs(x[1] - 20) for x in warm[1].values()):.1f} K of 20 °C over the 5 minutes (AKeptWarmPackHolds: 5 K)")
    for name in ("cold-soaked (−15 °C)", "cold-soaked, isothermal"):
        cold = rows[name]
        gap = {t: cold[1][t][0] - warm[1][t][0] for t in warm[1]}
        worst = max(gap, key=gap.get)
        print(f"  {name}: over the warm at liftoff {100 * (cold[0] - warm[0]):+.2f} points (spec ≥ 3); warms {cold[1][300][1] + 15:.1f} K in 5 min (≥ 15); "
              f"its excess over the warm's throttle at its largest {100 * gap[worst]:.2f} points ({worst} s), at 5 min {100 * gap[300]:.2f}: "
              f"it comes back {100 * (gap[worst] - gap[300]):.2f} points (≥ 2)")


class Stiff:
    """The packs' law without the cell block (model 123's): n_s·OCV(s) behind n_s·R/(2·n_p), both packs as one."""

    def __init__(self, pack, series, parallel, q_ah):
        self.ocv, self.r = pack["ocv_v"]["value"], pack["r_cell_ohm"]["value"]
        self.ns, self.strings, self.q, self.s = series, 2 * parallel, q_ah, 1.0

    def bus(self):
        n = len(self.ocv) - 1
        x = min(max(self.s, 0.0), 1.0) * n
        k = min(int(x), n - 1)
        u = self.ocv[k] + (self.ocv[k + 1] - self.ocv[k]) * (x - k)
        return self.ns * u, self.ns * self.r / self.strings

    def step(self, bus_amps, rotor_thrust, dt):
        self.s -= bus_amps / self.strings * dt / (self.q * 3600)


CORNER = 6.5                               # D: K§5.2's heavy corner (PropulsionTests.Heavy), kg


def corner(c, pack, q_ah, series, parallel):
    section("5. The 6.5 kg heavy corner at full throttle, held 2 s from rest at 15 °C (D; BatteryTests, PHY-11, D-048)")
    weight = CORNER * G
    dt = 0.01
    for name, make in (("the cells", lambda: Packs(c, series, parallel, q_ah, 15.0, 15.0, 1.0)),
                       ("without the block (model 123's law)", lambda: Stiff(pack, series, parallel, q_ah))):
        rows = []
        for pct in range(50, -1, -1):
            p = make()
            p.s = pct / 100
            for _ in range(int(round(2 / dt))):
                e, r = p.bus()
                _, i, f = full_duty(1.0, e, r)
                p.step(4 * i, f, dt)
            e, r = p.bus()
            _, i, f = full_duty(1.0, e, r)
            rows.append((pct, (e - r * 4 * i) / series, 4 * f / weight, i))
        warn = next((x[0] for x in rows if x[1] < 3.0), None)
        cut = next((x for x in rows if x[1] < 2.5), None)
        above = [x for x in rows if x[1] >= 2.5]
        print(f"  {name}: loaded V a cell (T/W, A a motor): " + "; ".join(f"{x[0]} % {x[1]:.3f} ({x[2]:.2f}, {x[3]:.1f})" for x in rows if x[0] % 5 == 0))
        print(f"    the 3.00 V warning sets at {warn} % and below; the last charge at or over the 2.5 V cut-off {above[-1][0]} % "
              f"(T/W {above[-1][2]:.2f}), the first under it {cut[0] if cut else None} % (T/W {cut[2]:.2f}); empty: T/W {rows[-1][2]:.2f}")


if __name__ == "__main__":
    main()
