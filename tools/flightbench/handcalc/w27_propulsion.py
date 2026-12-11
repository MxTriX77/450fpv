"""Hand numbers for w27-pilot-flight 1.3, first half: the class's plant, designed (docs/reviews/w27-propulsion.md).

It prints every table of the note: the prop, the motor's apparent resistance on the two makers' benches, the pack, the hover
at 0, 1, 1.7, 2 and 3 kg of cargo (a full pack, 15 degC, sea level: 1.225 kg/m3) against model 116's, full throttle, the class's
band, the lift-off stick on the pilot's curves (dry and on the wet hold), the flight time, and what the plant changes for
grinding, the loop and 8S. It flies nothing and is no part of the sim: the static DC motor, the packs' bus and the rotor tables of
aero_prop.py (w26-aero-validation's hand numbers, imported, not copied), solved to rest. Labels: published (P), measured (M),
derived (D), assumed (A), pilot.

    python tools/flightbench/handcalc/w27_propulsion.py

Exit 1 if its model-116 column leaves fb --liftoff-yaw's hover by more than 0.5 point of mixer throttle.
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import aero_prop as ap  # noqa: E402  the data readers, model 116's flown table and D-158's measured line (prop.md 7.5)

G, RPM, IDLE = ap.G, ap.RPM, ap.IDLE         # P; rpm per rad/s; P: dshot_idle_value 550
CARGO = (0.0, 1.0, 1.7, 2.0, 3.0)            # kg: the brief's, and D-149's range
DRY = ap.DRY                                 # D: 3.958 kg, no cargo, the coil full (drone.json, model 116)
CELL_KG, PACK_EXTRA_KG = 0.0705, 0.03        # P: a Molicel P50B; D: a 21700 pack's strip, wrap and leads (drone.json's packs)
PACKS_116_KG = 2 * 0.88                      # drone.json: two 6S2P packs, 1.76 kg (D-069)
CUTOFF_SOC = 0.10                            # A: the flight time is counted to 10 % charge (3.40 V a cell at rest, the knee)

# M: fb --liftoff-yaw section 3a at 7fd686ac (model 116; Calm, the floor, legs on, a full 6S pack).
# cargo: (hover mixer %, hover duty %, hover rpm, pack V, lift-off mixer %, lift-off duty %)
BENCH = {0.0: (39.1, 42.5, 7924, 24.74, 39.0, 42.3), 1.0: (45.5, 48.5, 8857, 24.56, 45.3, 48.3),
         1.7: (49.8, 52.5, 9453, 24.42, 48.8, 51.7), 2.0: (51.6, 54.2, 9696, 24.35, 50.6, 53.3),
         3.0: (57.4, 59.7, 10462, 24.12, 56.5, 58.9)}
# P/D: docs/reference-notes/heavy-quad-propulsion.md section 4.1, mixer % at the take-off masses of CARGO: T-Motor 3115 900 KV on
# C10.5x5x3 at 22.2 V; T-Motor V3115 900 KV on HQ1050-3 at 24 V; V3115 640 KV on HQ1050-3 at 32 V (8S). Three-blade benches.
BAND = {0.0: (36.1, 34.2, 35.6), 1.0: (42.0, 39.3, 40.7), 1.7: (45.8, 42.6, 44.0), 2.0: (47.5, 44.0, 45.3), 3.0: (53.3, 48.7, 50.3)}
WET_HOLD_N = (8.0, 16.0)                     # M: the wet and saturated spawn's hold on the legs (w27-liftoff-yaw.md 3b, D-171)
CURVES = ((100, 48, "100/48, the player default"), (12, 12, "12/12, the pilot's save"), (12, 62, "12/62, FpvPrep's 4UMA"))
BUILDERS = ((100, 70, "4UMA O25"), (100, 25, "4UMA O20"), (100, 100, "BESHKET 10X4"), (100, 75, "BESHKET 10X8"), (50, 0, "OTU"))


# --- the plants ----------------------------------------------------------------------------------------------------------
class Plant:
    """Four rotors on four DC motors on one bus: kt, kq (N/(rad/s)^2 against rpm), the chain's resistance r, the no-load
    current i0 and the Kv; the packs as series x cells (in parallel groups) of 4.2 V full and r_cell each."""

    def __init__(self, name, kt, kq, r=ap.R_MOTOR, i0=ap.I0, kv=ap.KV, series=6, cells=24, r_cell=0.012, cell_ah=5.0,
                 packs_kg=PACKS_116_KG):
        self.name, self.kt, self.kq, self.r, self.i0 = name, kt, kq, r, i0
        self.ke = 60 / (2 * math.pi * kv)                   # D: Kt = Ke, V s/rad
        parallel = cells / series
        self.v_full, self.r_bus = 4.2 * series, series * r_cell / parallel
        self.capacity_as, self.series = parallel * cell_ah * 3600, series
        self.dry = DRY - PACKS_116_KG + packs_kg

    def motor_amps(self, w):
        return self.kq(w * RPM) * w * w / self.ke + self.i0

    def speed_for(self, thrust):
        w = math.sqrt(thrust / self.kt(9000))
        for _ in range(60):
            w = math.sqrt(thrust / self.kt(w * RPM))
        return w

    def hover(self, mass, v_oc=None, extra_n=0.0):
        """The static hover (or the thrust of mass's weight plus extra_n, out of ground effect): rpm, duty, mixer, motor amps,
        bus amps, bus volts, watts; None if the bus cannot give it."""
        v_oc = self.v_full if v_oc is None else v_oc
        w = self.speed_for((mass * G + extra_n) / 4)
        i = self.motor_amps(w)
        vm, a = self.ke * w + self.r * i, 4 * self.r_bus * i     # the bus: V = v_oc - a d, and d V = vm
        disc = v_oc * v_oc - 4 * a * vm
        if disc < 0:
            return None
        d = (v_oc - math.sqrt(disc)) / (2 * a)
        if d > 1:
            return None
        volts = v_oc - a * d
        return dict(rpm=w * RPM, duty=d, mixer=(d - IDLE) / (1 - IDLE), amps=i, bus=4 * d * i, volts=volts, watts=4 * d * i * volts)

    def at_duty(self, d):
        """The four rotors' static thrust at a held duty on a full pack (N), with the rotor speed (rad/s)."""
        lo, hi = 0.0, 4000.0
        for _ in range(80):
            w = (lo + hi) / 2
            i = self.motor_amps(w)
            if d * (self.v_full - 4 * self.r_bus * d * i) - self.ke * w - self.r * i > 0:
                lo = w
            else:
                hi = w
        return 4 * self.kt(w * RPM) * w * w, w

    def full(self):
        thrust, w = self.at_duty(1.0)
        return thrust, w * RPM, self.motor_amps(w)


def constant(k):
    return lambda rpm: k


def mixer_to_duty(m):
    return IDLE + (1 - IDLE) * m


# --- Betaflight 4.5's throttle curve (rc.c initRcProcessing, C's integer division) -----------------------------------------
def cdiv(a, b):
    q = abs(a) // abs(b)
    return q if (a >= 0) == (b > 0) else -q


def bf_table(mid, expo):
    out = []
    for i in range(11):
        tmp = 10 * i - mid
        y = mid if tmp < 0 else (100 - mid if tmp > 0 else 1)
        out.append(1000 + 10 * mid + cdiv(tmp * (100 - expo + cdiv(expo * tmp * tmp, y * y)), 10))
    return out


def stick_for(mid, expo, mixer):
    """The stick (% of 1000-2000 us) and the OSD's throttle number (Betaflight's, truncated) that command a mixer throttle."""
    tab, target = bf_table(mid, expo), 1000 + 1000 * mixer
    for k in range(10):
        if tab[k] <= target <= tab[k + 1]:
            t = 100 * k + 100 * (target - tab[k]) / (tab[k + 1] - tab[k])   # 0-1000 after min_check 1050
            return (50 + 0.95 * t) / 10, int(t / 10)
    return float("nan"), -1


# --- the motor's apparent resistance on the makers' benches (throttle taken as duty) ----------------------------------------
def r_app_rows():
    out = []
    for x in ap.rows("motor-prop/t-motor-3115-900kv.csv") + ap.rows("motor-prop/flash-hobby-a3115-900kv.csv"):
        d, volts, w = float(x["throttle_pct"]) / 100, float(x["supply_v"]), float(x["rpm"]) / RPM
        amps = float(x["supply_current_a"]) / d
        maker = "T-Motor 3115" if x["prop"].startswith("C10") else "Flash Hobby A3115"
        out.append((maker, x["prop"], int(x["throttle_pct"]), w, amps, (d * volts - ap.KT * w) / amps))
    return out


R_ROWS = r_app_rows()
PICK_ROWS = (50, 60)    # the throttles both tables share inside the hover's duties at 0-3 kg (42-61 %, model 116)
MAKER_R = {m: sum(r for mm, _, t, _, _, r in R_ROWS if mm == m and t in PICK_ROWS)
           / sum(1 for mm, _, t, _, _, _ in R_ROWS if mm == m and t in PICK_ROWS) for m in ("T-Motor 3115", "Flash Hobby A3115")}
R_PICK = round(sum(MAKER_R.values()) / len(MAKER_R), 3)     # D: 0.096 ohm

# --- the three-blade 10 x 5 of the class, two readings (for the comparison; no measured table with density and torque) ---------
FH_HQ50 = [x for x in ap.rows("motor-prop/flash-hobby-a3115-900kv.csv") if x["prop"] == "HQ1050" and x["throttle_pct"] == "50"][0]
KT_FH_HQ = float(FH_HQ50["thrust_g"]) * G / 1000 / (float(FH_HQ50["rpm"]) / RPM) ** 2   # M: the bench's air, density not stated
TM50 = [x for x in ap.rows("motor-prop/t-motor-3115-900kv.csv") if x["throttle_pct"] == "50"][0]
KAPPA_TM = (float(TM50["power_shaft_w"]) / (float(TM50["rpm"]) / RPM)) / (float(TM50["thrust_g"]) * G / 1000) * 10 / 10.5  # D
FH_FH50 = [x for x in ap.rows("motor-prop/flash-hobby-a3115-900kv.csv") if x["prop"] == "FH1050" and x["throttle_pct"] == "50"][0]
KT_FH_FH = float(FH_FH50["thrust_g"]) * G / 1000 / (float(FH_FH50["rpm"]) / RPM) ** 2   # M: blade count not published
TOP_ROWS = [r for _, _, t, _, _, r in R_ROWS if t == 100]
R_TOP = (TOP_ROWS[0] + sum(TOP_ROWS[1:]) / len(TOP_ROWS[1:])) / 2       # D: the two makers' 100 % rows, each maker's mean

PLANTS = {
    "116": Plant("model 116 (APC 10x4.5MR computed, 0.11 ohm)", ap.flown_kt, ap.flown_kq),
    "prop": Plant("D-158's measured 10x5E, 0.11 ohm", ap.corrected_kt, ap.corrected_kq),
    "pick": Plant(f"the pick: 10x5E, {R_PICK} ohm", ap.corrected_kt, ap.corrected_kq, r=R_PICK),
    "3a": Plant(f"3-blade (a) HQ1050-3: kT 2.07e-5, kappa 0.0178, {R_PICK} ohm", constant(2.07e-5), constant(2.07e-5 * 0.0178), r=R_PICK),
    "3b": Plant(f"3-blade (b) FH HQ1050: kT {KT_FH_HQ:.3e}, kappa {KAPPA_TM:.4f}, {R_PICK} ohm",
                constant(KT_FH_HQ), constant(KT_FH_HQ * KAPPA_TM), r=R_PICK),
    "fh": Plant(f"FH1050, blades not published: kT {KT_FH_FH:.3e}, the 10x5E's kappa, {R_PICK} ohm",
                constant(KT_FH_FH), constant(KT_FH_FH * ap.KAPPA_E[-1]), r=R_PICK),
    "single": Plant(f"the pick on one 6S3P 15 Ah pack ({18 * CELL_KG + PACK_EXTRA_KG:.3f} kg)", ap.corrected_kt, ap.corrected_kq,
                    r=R_PICK, cells=18, packs_kg=18 * CELL_KG + PACK_EXTRA_KG),
}


def ground_ratio(cargo):
    """D: the share of its out-of-ground-effect thrust the drone needs at its lift-off off the floor, from model 116's measured
    lift-off and hover duties: the cushion and the legs' unloading, which the rotors' height sets, not the prop."""
    p = PLANTS["116"]
    return p.at_duty(BENCH[cargo][5] / 100)[0] / p.at_duty(BENCH[cargo][1] / 100)[0]


def liftoff(p, cargo, hold=0.0):
    """The lift-off: the out-of-ground-effect thrust that lifts the weight and the ground's hold, by the ground's share."""
    return p.hover(0, extra_n=ground_ratio(cargo) * ((p.dry + cargo) * G + hold))


def flight_time_min(p, mass):
    """D: minutes of hover from a full pack to CUTOFF_SOC on drone.json's open-circuit table, the bus solved at each step."""
    ocv = ap.PACKS[0]["ocv_v"]["value"]
    soc, t, step = 1.0, 0.0, 0.002
    while soc > CUTOFF_SOC:
        h = p.hover(mass, v_oc=p.series * ap.interp([k / 20 for k in range(21)], ocv, soc - step / 2))
        if h is None:
            return float("nan")
        t += p.capacity_as * step / h["bus"]
        soc -= step
    return t / 60


def main():
    p = print
    bad = 0
    m116, pick = PLANTS["116"], PLANTS["pick"]
    p(f"drone.json (model 116): dry {DRY:.3f} kg with the coil full; Kv {ap.KV}, R {ap.R_MOTOR} ohm, I0 {ap.I0} A; "
      f"full pack {ap.V_FULL:.1f} V, bus {1e3 * ap.R_BUS:.0f} mohm; idle {100 * IDLE:.1f} %; air {ap.RHO} kg/m3 (15 degC, sea level)")

    # 1. The prop.
    p("\n1. The prop: thrust and torque per (rad/s)^2 at hover speeds")
    p("   rpm    model 116 kT / kappa       10x5E (D-158) kT / kappa      3-blade (a) / (b) kT")
    for n in (8000, 9000, 9500, 10000, 10500):
        p(f"   {n:5d}  {ap.flown_kt(n):.3e} / {ap.flown_kq(n) / ap.flown_kt(n):.4f}   "
          f"{ap.corrected_kt(n):.3e} / {ap.corrected_kq(n) / ap.corrected_kt(n):.4f} ({100 * (ap.corrected_kt(n) / ap.flown_kt(n) - 1):+.1f} %)   "
          f"2.07e-05 / {KT_FH_HQ:.3e} ({100 * (2.07e-5 / ap.corrected_kt(n) - 1):+.0f} / {100 * (KT_FH_HQ / ap.corrected_kt(n) - 1):+.0f} % on the 10x5E)")
    p(f"   3-blade kappa: (a) 0.0178 m (V3115 on HQ1050-3, heavy-quad 4.3); (b) {KAPPA_TM:.4f} m (T-Motor's C10.5x5x3 measured torque "
      f"over thrust at 50 %, {KAPPA_TM * 10.5 / 10:.4f} m, x 10/10.5); the 10x5E's {ap.KAPPA_E[-1]:.4f} m")

    # 2. The motor.
    p("\n2. The motor's apparent resistance, (d V - Ke w) / (I / d), each bench row with its throttle taken as the duty")
    p("   maker              prop        thr %   rad/s   motor A   R ohm")
    for maker, prop, thr, w, amps, r in R_ROWS:
        if thr >= 30:
            p(f"   {maker:18s} {prop:10s} {thr:5d}  {w:7.1f}  {amps:7.2f}   {r:.4f}" + ("  <- pick rows" if thr in PICK_ROWS else ""))
    p("   the rows at " + " and ".join(f"{t} %" for t in PICK_ROWS) + ": " + "; ".join(f"{m} {r:.4f}" for m, r in MAKER_R.items())
      + f"; their mean {sum(MAKER_R.values()) / 2:.4f}: R = {R_PICK} ohm (model 116: {ap.R_MOTOR}); the makers' half-spread "
      f"{abs(MAKER_R['T-Motor 3115'] - MAKER_R['Flash Hobby A3115']) / 2:.4f} ohm")
    p(f"   I0 {ap.I0} A is T-Motor's at 10 V: no load at 10 V turns {ap.KV * (10 - 0.046 * ap.I0):.0f} rpm, the 1.7 kg hover's "
      f"{pick.hover(pick.dry + 1.7)['rpm']:.0f} rpm")

    # 3. The pack.
    p("\n3. The packs (cells: Molicel P50B, 5 Ah, 70.5 g; 0.03 kg a pack's strip, wrap and leads)")
    for name, cells, n_packs in (("D-069: two 6S2P = 6S4P, 20 Ah (the pilot's 6S4P-6S5P, 20-35 Ah)", 24, 2), ("one 6S3P, 15 Ah (the class's published builds)", 18, 1)):
        kg = cells * CELL_KG + n_packs * PACK_EXTRA_KG
        p(f"   {name}: {kg:.3f} kg, {6 * 3.6 * cells / 6 * 5:.0f} Wh nominal; the drone without cargo {DRY - PACKS_116_KG + kg:.2f} kg "
          f"with the coil full, {DRY - PACKS_116_KG + kg - ap.SPEC['coil']['fiber_mass_kg']['value'] / 2:.2f} kg half paid out (D-149's label: about 3.8 kg)")

    # 4. The hover.
    p("\n4. The hover at each cargo: static, out of ground effect, a full pack, 1.225 kg/m3")
    p("   model 116, fb --liftoff-yaw (M) against this script's model 116 (D): mixer %")
    for c in CARGO:
        h = m116.hover(m116.dry + c)
        diff = 100 * h["mixer"] - BENCH[c][0]
        bad += abs(diff) > 0.5
        p(f"   {c:.1f} kg  {m116.dry + c:.3f} kg   bench {BENCH[c][0]:.1f} / hand {100 * h['mixer']:.2f}  ({diff:+.2f})   "
          f"rpm {BENCH[c][2]} / {h['rpm']:.0f}   pack V {BENCH[c][3]:.2f} / {h['volts']:.2f}" + ("   OFF BY MORE THAN 0.5" if abs(diff) > 0.5 else ""))
    for key in ("116", "prop", "pick", "3a", "3b", "fh", "single"):
        pl = PLANTS[key]
        p(f"   {pl.name}")
        p("     cargo  all-up    mixer %  duty %    rpm   motor A  bus A  bus V   watts")
        for c in CARGO:
            h = pl.hover(pl.dry + c)
            p(f"     {c:.1f} kg {pl.dry + c:6.3f}    {100 * h['mixer']:5.1f}   {100 * h['duty']:5.1f}  {h['rpm']:6.0f}   {h['amps']:5.1f}  {h['bus']:5.1f}  {h['volts']:5.2f}  {h['watts']:6.0f}")
    h0, h1, h2 = (PLANTS[k].hover(PLANTS[k].dry + 1.7) for k in ("116", "prop", "pick"))
    spread = abs(MAKER_R["T-Motor 3115"] - MAKER_R["Flash Hobby A3115"]) / 2
    p(f"   at 1.7 kg the shares: the measured prop {100 * (h1['mixer'] - h0['mixer']):+.2f} points, R {ap.R_MOTOR} -> {R_PICK} ohm "
      f"{100 * (h2['mixer'] - h1['mixer']):+.2f}, together {100 * (h2['mixer'] - h0['mixer']):+.2f}; the motor current "
      f"{100 * (h2['amps'] / h0['amps'] - 1):+.1f} %; R's half-spread ({spread:.4f} ohm) is +-{100 * spread * h2['amps'] / h2['volts'] / (1 - IDLE):.1f} points")

    # 5. Full throttle.
    p("\n5. Full throttle, static, a full pack: thrust, rpm, motor amps; thrust to weight at each cargo; the punch margin at 3 kg")
    top = Plant(f"the pick at the benches' 100 % rows' {R_TOP:.3f} ohm", ap.corrected_kt, ap.corrected_kq, r=R_TOP)
    for pl in [PLANTS[k] for k in ("116", "prop", "pick")] + [top] + [PLANTS[k] for k in ("3a", "3b", "single")]:
        thrust, n, amps = pl.full()
        p(f"   {pl.name}: {thrust / G:.2f} kgf, {n:.0f} rpm, {amps:.1f} A a motor; T/W "
          + ", ".join(f"{c:.1f} kg {thrust / ((pl.dry + c) * G):.2f}" for c in CARGO) + f"; punch at 3 kg {thrust / ((pl.dry + 3) * G) - 1:.2f} g")
    p(f"   the 10x5E's speed limit: 150,000 / 10 = 15,000 rpm (P, APC)")

    # 6. The class's band.
    p("\n6. The hover against the class's band (heavy-quad-propulsion.md 4.1: three-blade benches on a stiff supply), mixer %")
    p("   check of the note's method on T-Motor's rows (sqrt-thrust interpolation, throttle as duty): " + ", ".join(
        f"{c:.1f} kg {bench_mixer(m116.dry + c):.1f} (note {BAND[c][0]})" for c in CARGO))
    p("   cargo  all-up   band as written   at the pick's bus volts   model 116   the pick   FH1050   3-blade (a) / (b)   the pick over the band")
    for c in CARGO:
        pk = pick.hover(pick.dry + c)
        lo, hi = min(BAND[c]), max(BAND[c])
        at_bus = [100 * ((mixer_to_duty(BAND[c][k] / 100) * v / pk["volts"]) - IDLE) / (1 - IDLE) for k, v in ((0, 22.2), (1, 24.0))]
        p(f"   {c:.1f} kg {pick.dry + c:6.3f}   {lo:.1f}-{hi:.1f}         {min(at_bus):.1f}-{max(at_bus):.1f}                 "
          f"{100 * m116.hover(m116.dry + c)['mixer']:5.1f}      {100 * pk['mixer']:5.1f}    {100 * PLANTS['fh'].hover(pick.dry + c)['mixer']:5.1f}   "
          f"{100 * PLANTS['3a'].hover(pick.dry + c)['mixer']:5.1f} / {100 * PLANTS['3b'].hover(pick.dry + c)['mixer']:5.1f}       "
          f"{100 * pk['mixer'] - hi:+.1f} to {100 * pk['mixer'] - lo:+.1f}")
    p("   (the band at the pick's bus volts: each bench's duty x its volts (22.2, 24.0 V) over the pick's hover bus volts; the 8S row left out)")
    p("   (the pilot's FpvPrep record of a loaded heavy 10-inch on a 100/100 builder curve: lift-off at about 62 % power, fc-profiles 3)")

    # 7. The lift-off.
    p("\n7. The lift-off off dry ground and on the wet hold: mixer %, then stick % / OSD on each curve")
    p("   the ground's share (D, from fb --liftoff-yaw 3a): " + ", ".join(f"{c:.1f} kg {ground_ratio(c):.4f}" for c in CARGO))
    for key in ("116", "pick", "3a"):
        pl = PLANTS[key]
        p(f"   {pl.name}")
        p("     cargo  ground      mixer %  " + "   ".join(f"{n:>24s}" for _, _, n in CURVES))
        for c in CARGO:
            for hold in (0.0,) + WET_HOLD_N:
                lo = liftoff(pl, c, hold)
                cells = []
                for mid, expo, _ in CURVES:
                    s, osd = stick_for(mid, expo, lo["mixer"])
                    cells.append(f"{s:5.1f} / {osd:3d}" + (" in" if 20 <= osd <= 35 else "   "))
                p(f"     {c:.1f} kg {'dry' if hold == 0 else f'wet {hold:.0f} N':9s}  {100 * lo['mixer']:5.1f}     " + "     ".join(f"{x:>21s}" for x in cells))
    p("   'in': the OSD inside the pilot's 20-35")
    p("   the pick at 1.7 kg, dry, on the builders' curves of the pilot's drones (stick % / OSD): " + "; ".join(
        f"{n} {mid}/{expo} " + "{:.1f} / {}".format(*stick_for(mid, expo, liftoff(pick, 1.7)["mixer"])) for mid, expo, n in BUILDERS))
    p("   model 116 at 1.7 kg, dry, the same: " + "; ".join(
        f"{n} " + "{:.1f} / {}".format(*stick_for(mid, expo, liftoff(m116, 1.7)["mixer"])) for mid, expo, n in BUILDERS))

    # 8. The flight time.
    p(f"\n8. Hover time from a full pack to {100 * CUTOFF_SOC:.0f} % charge (A), the coil full, minutes")
    for key in ("116", "pick", "single", "3a"):
        pl = PLANTS[key]
        p(f"   {pl.name}: " + ", ".join(f"{c:.1f} kg {flight_time_min(pl, pl.dry + c):.1f}" for c in CARGO))

    # 9. Elsewhere: grinding and 8S.
    p("\n9a. Grinding: the hover's winding heat (I^2 x 0.046 ohm a motor at 20 degC) and a stalled rotor's current at the 1.7 kg hover's duty, unprotected (model 116; design E's known-wrong)")
    for key in ("116", "pick"):
        pl = PLANTS[key]
        h = pl.hover(pl.dry + 1.7)
        p(f"   {pl.name}: hover {h['amps']:.1f} A, winding {h['amps'] ** 2 * 0.046:.1f} W; a stall at duty {100 * h['duty']:.1f} %: "
          + ", ".join(f"R {r} ohm {h['duty'] * h['volts'] / r:.0f} A ({(h['duty'] * h['volts'] / r) ** 2 * 0.046:.0f} W in the winding)" for r in (pl.r, 0.046)))
    p("   with w27-prop-damage.md's design E (BLHeli_S's low-rpm limit; its hand inputs, D): the held rotor's start floor 0.098 x 25 V / R, "
      "and the turning grind at 2,000 rpm, stick 0.4, (9.3 - 2.2) V / R")
    for r in (0.11, R_PICK, 0.046):
        floor, grind = 0.098 * 25 / r, (9.3 - 2.2) / r
        p(f"   R {r} ohm: floor {floor:.1f} A ({floor ** 2 * 0.046:.0f} W in the winding); grind {grind:.0f} A ({grind ** 2 * 0.046:.0f} W in the winding)")
    p("\n9b. The loop's plant at the hover: thrust per unit duty a motor, the motor's time constant on the flown rotor inertia, "
      "and the yaw torque per newton")
    inertia = ap.MOTOR["rotor_inertia_kg_m2"]["value"]
    for key in ("116", "pick"):
        pl = PLANTS[key]
        for c in (1.0, 1.7):
            h = pl.hover(pl.dry + c)
            w = h["rpm"] / RPM
            dq = (pl.kq((w + 1) * RPM) * (w + 1) ** 2 - pl.kq((w - 1) * RPM) * (w - 1) ** 2) / 2
            dt = (pl.kt((w + 1) * RPM) * (w + 1) ** 2 - pl.kt((w - 1) * RPM) * (w - 1) ** 2) / 2
            p(f"   {pl.name}, {c:.1f} kg: {dt * h['volts'] / (pl.ke + pl.r * dq / pl.ke):.1f} N per unit duty, "
              f"tau {1e3 * inertia / (dq + pl.ke * pl.ke / pl.r):.1f} ms, kappa {pl.kq(h['rpm']) / pl.kt(h['rpm']):.4f} m")

    p("\n9c. 8S on the same 24 cells (8S3P, 15 Ah: the same mass and energy as the 6S4P), the 10x5E, at 1.7 kg")
    for name, kv, r, i0, series in (("6S, 900 KV (the pick)", 900, R_PICK, ap.I0, 6), ("8S, 900 KV", 900, R_PICK, ap.I0, 8),
                                    ("8S, 640 KV (R x (900/640)^2, the same no-load torque)", 640, R_PICK * (900 / 640) ** 2, ap.I0 * 640 / 900, 8)):
        pl = Plant(name, ap.corrected_kt, ap.corrected_kq, r=r, i0=i0, kv=kv, series=series)
        h = pl.hover(pl.dry + 1.7)
        thrust, n, amps = pl.full()
        p(f"   {name}: hover mixer {100 * h['mixer']:.1f} %, {h['amps']:.1f} A a motor; full throttle {thrust / G:.2f} kgf at {n:.0f} rpm, "
          f"{amps:.0f} A a motor; T/W at 1.7 kg {thrust / ((pl.dry + 1.7) * G):.2f}")

    if bad:
        print(f"\nFAIL: {bad} model-116 row(s) more than 0.5 point from fb --liftoff-yaw")
    return 1 if bad else 0


def bench_mixer(mass):
    """The note's method on T-Motor's rows: throttle interpolated on sqrt(thrust), taken as the duty; mixer with a 5.5 % idle."""
    need = mass * 1000 / 4
    tab = [(float(x["throttle_pct"]), math.sqrt(float(x["thrust_g"]))) for x in ap.rows("motor-prop/t-motor-3115-900kv.csv")]
    for (ta, sa), (tb, sb) in zip(tab, tab[1:]):
        if sa <= math.sqrt(need) <= sb:
            thr = ta + (tb - ta) * (math.sqrt(need) - sa) / (sb - sa)
            return (thr - 100 * IDLE) / (1 - IDLE)
    return float("nan")


if __name__ == "__main__":
    sys.exit(main())
