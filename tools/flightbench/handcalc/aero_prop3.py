"""Hand numbers for w27-pilot-flight 1.3b: a measured three-blade 10 x 5 (docs/reviews/aero-validation/prop3.md).

It reads the HQProp 10x5x3's rows on T-MOTOR's V3115 bench (prop/t-motor-hq-10x5x3-static.csv), the blade-count pairs of
UIUC's volume 2 (prop/uiuc-v2-blades-*.csv), Flash Hobby's rows of the class's three-blade props and the 10x5E's measured runs,
and prints every table of the note: the rows reduced, the static table by design 6.1's rule written for three blades, k_T and
kappa at 9,000 rpm, the other bench of the same prop, the blade count's effect on the advancing curve, and the hover, full
throttle and the lift-off at each cargo on w27-propulsion's pick (0.096 ohm, D-069's packs) against that note's section 2.1.
It flies nothing and is no part of the sim; task 1.3d builds the tables into drone.json. Labels: published (P), measured (M),
derived (D), assumed (A).

    python tools/flightbench/handcalc/aero_prop3.py
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import aero_prop as ap        # noqa: E402  the data readers and the 10x5E's measured line (prop.md 7.5)
import w27_propulsion as wp   # noqa: E402  the static plant, the pick's 0.096 ohm, the lift-off and the throttle curves

G, D, RPM = ap.G, ap.DIAMETER, ap.RPM
RHO_REF = ap.RHO                     # P: 1.225 kg/m3, the tables' reference air (drone.json)
RHO_BENCH = 101325 / (287.053 * 298.15)   # A: T-MOTOR's bench air, 25 degC at 101.325 kPa, dry: 1.184 kg/m3 (prop3.md 5)
BENCH_RANGE_C = (15, 35)             # A: an indoor bench's air temperature, for the density's band
THRUST_FROM, TORQUE_FROM = 20, 40    # %: the rule's first throttle step for C_T (thrust 254-282 g) and for kappa (0.18 N.m)
PROP_KG_3, PROP_KG_2 = 0.0233, 0.016  # P: the MacroQuad 10X5X3 (a reseller's listing); drone.json's prop today
PROPS_DELTA = 4 * (PROP_KG_3 - PROP_KG_2)  # D: kg the four three-blade props add
FH_RHO = 101325 / (287.053 * 299.15)  # A: Flash Hobby's stated 26 degC at 101.325 kPa (no pressure printed)
MOTORS = ("v3115-kv400", "v3115-kv640", "v3115-kv900")
J_GRID = (0.1, 0.2, 0.3, 0.4, 0.5, 0.6)
# P: w27-propulsion.md 2.1's hover, mixer %: the pick (two-blade 10x5E), 3-blade (a) and (b), at the cargos of wp.CARGO.
NOTE_21 = {0.0: (39.4, 32.5, 33.9), 1.0: (45.5, 38.3, 39.8), 1.7: (49.6, 42.1, 43.8), 2.0: (51.3, 43.8, 45.5), 3.0: (56.9, 49.2, 51.0)}


def sutherland(kelvin):
    return 1.458e-6 * kelvin ** 1.5 / (kelvin + 110.4)


# --- the HQProp 10x5x3 on T-MOTOR's V3115 bench --------------------------------------------------------------------
def tm_rows(rho=RHO_BENCH):
    out = []
    for x in ap.rows("prop/t-motor-hq-10x5x3-static.csv"):
        rpm, thrust, torque = float(x["rpm"]), float(x["thrust_g"]) * G / 1000, float(x["torque_nm"])
        ct, cp = ap.ct_of(thrust, rpm, rho), ap.cp_of_torque(torque, rpm, rho)
        out.append(dict(motor=x["motor"], thr=int(x["throttle_pct"]), rpm=rpm, grams=float(x["thrust_g"]), torque=torque,
                        ct=ct, cp=cp, kappa=torque / thrust, fm=ct ** 1.5 / (math.sqrt(2) * cp)))
    return out


def steps(rho=RHO_BENCH):
    """The rule: at each throttle step the three motors' rows averaged, C_T from THRUST_FROM and kappa from TORQUE_FROM."""
    rows = tm_rows(rho)
    out = []
    for thr in range(THRUST_FROM, 101, 10):
        at = [r for r in rows if r["thr"] == thr]
        cts, kaps = [r["ct"] for r in at], [r["kappa"] for r in at]
        out.append(dict(thr=thr, rpm=sum(r["rpm"] for r in at) / 3, ct=sum(cts) / 3, ct_spread=(max(cts) - min(cts)) / 2 / (sum(cts) / 3),
                        kappa=sum(kaps) / 3 if thr >= TORQUE_FROM else None, kappa_spread=(max(kaps) - min(kaps)) / 2 / (sum(kaps) / 3)))
    return out


class Table:
    """The static C_T and kappa against rpm, linear between the steps and held past them; k_T at the reference air."""

    def __init__(self, rho_bench=RHO_BENCH):
        s = steps(rho_bench)
        self.rpm, self.ct = [x["rpm"] for x in s], [x["ct"] for x in s]
        self.k_rpm, self.kap = [x["rpm"] for x in s if x["kappa"]], [x["kappa"] for x in s if x["kappa"]]

    def c_t(self, rpm):
        return ap.interp(self.rpm, self.ct, rpm)

    def kappa(self, rpm):
        return ap.interp(self.k_rpm, self.kap, rpm)

    def kt(self, rpm):
        return self.c_t(rpm) / ap.CT_PER_KT

    def kq(self, rpm):
        return self.kappa(rpm) * self.kt(rpm)


TABLE = Table()


# --- the blade count, UIUC volume 2 --------------------------------------------------------------------------------
def v2_static(prop, blades):
    r = [x for x in ap.rows("prop/uiuc-v2-blades-static.csv") if x["prop"] == prop and x["blades"] == blades]
    return [float(x["rpm"]) for x in r], [float(x["ct"]) for x in r], [float(x["cp"]) for x in r]


def v2_runs(prop, blades):
    r = sorted((x for x in ap.rows("prop/uiuc-v2-blades-advance.csv") if x["prop"] == prop and x["blades"] == blades),
               key=lambda x: float(x["j"]))
    speeds = sorted({int(x["rpm"]) for x in r})
    return speeds, [float(x["j"]) for x in r], [float(x["ct"]) for x in r], [float(x["cp"]) for x in r]


def normalised(js, values, static):
    """A run's coefficient over its static value at the grid's advance ratios (linear between its rows), or None past it."""
    return [ap.interp(js, values, j) / static if js[0] <= j <= js[-1] else None for j in J_GRID]


def zero_j(js, cts):
    """The zero-thrust advance ratio and whether it is extrapolated: the run's crossing, or past its last row the straight
    line through its last two rows (D; the DA4052's 2-blade runs stop at J 0.757 with C_T 0.002 left)."""
    j0 = ap.crossing(js, cts)
    if j0 is not None:
        return j0, False
    (ja, ca), (jb, cb) = (js[-2], cts[-2]), (js[-1], cts[-1])
    return jb + (jb - ja) * cb / (ca - cb), True


def family(prop):
    out = {}
    for blades in ("2", "3"):
        speeds, js, cts, cps = v2_runs(prop, blades)
        s_rpm, s_ct, s_cp = v2_static(prop, blades)
        n = sum(speeds) / 2
        ct0, cp0 = ap.interp(s_rpm, s_ct, n), ap.interp(s_rpm, s_cp, n)
        j0, extrapolated = zero_j(js, cts)
        out[blades] = dict(rpm=n, ct0=ct0, cp0=cp0, t=normalised(js, cts, ct0), q=normalised(js, cps, cp0), j0=j0, j0_x=extrapolated)
    return out


FAMILIES = {p: family(p) for p in ("da4022-9x6.75", "da4052-9x6.75", "nr640-9-15deg")}


def e_ratios():
    """The 10x5E's measured ratios near 6,710 rpm (prop.md 7.4), thrust and torque, at the grid; its zero-thrust J."""
    js, cts, cps = ap.uiuc_runs("apce-10x5", (6707, 6710))
    ct0, cp0 = ap.interp(ap.E_RPM, ap.E_CT, 6708), ap.interp(ap.E_RPM, ap.E_CP, 6708)
    return normalised(js, cts, ct0), normalised(js, cps, cp0), ap.crossing(js, cts)


def mean_difference(key):
    diffs = []
    for k in range(len(J_GRID)):
        d = [f["3"][key][k] - f["2"][key][k] for f in FAMILIES.values() if f["3"][key][k] is not None and f["2"][key][k] is not None]
        diffs.append((sum(d) / len(d), min(d), max(d)) if d else None)
    return diffs


def fmt(v, spec="5.3f"):
    return format(v, spec) if v is not None else "  -  "


def main():
    p = print
    p(f"T-MOTOR's bench air (A): {RHO_BENCH:.3f} kg/m3 (25 degC, 101.325 kPa); the band {BENCH_RANGE_C[0]}-{BENCH_RANGE_C[1]} degC is "
      + " to ".join(f"{101325 / (287.053 * (273.15 + c)):.3f}" for c in BENCH_RANGE_C) + f" kg/m3; the tables' reference {RHO_REF} kg/m3; D {D} m")

    # 1. The rows reduced.
    p("\n1. The HQProp 10x5x3 on T-MOTOR's V3115 bench, each row at the bench air: C_T, C_P, kappa = Q / T, figure of merit")
    p("   motor        thr %    rpm   thrust g  torque N.m    C_T     C_P    kappa m   FM     used for")
    for r in tm_rows():
        use = ("C_T" if r["thr"] >= THRUST_FROM else "") + (" + kappa" if r["thr"] >= TORQUE_FROM else "")
        p(f"   {r['motor']:12s} {r['thr']:4d}  {r['rpm']:6.0f}   {r['grams']:6.0f}     {r['torque']:.2f}     {r['ct']:.4f}  {r['cp']:.4f}   "
          f"{r['kappa']:.4f}   {r['fm']:.3f}   {use or 'reported'}")

    # 2. The rule's table.
    p("\n2. The static table by the rule: each throttle step's three rows averaged (C_T from "
      f"{THRUST_FROM} %, kappa from {TORQUE_FROM} %), linear between, held past the ends")
    p("   step %   mean rpm    C_T   (three motors' half-spread)   kappa m (half-spread)   k_T at 1.225, N/(rad/s)^2")
    for s in steps():
        kap = f"{s['kappa']:.5f} (+-{100 * s['kappa_spread']:.1f} %)" if s["kappa"] else "  held      "
        p(f"   {s['thr']:4d}    {s['rpm']:7.0f}   {s['ct']:.4f}   (+-{100 * s['ct_spread']:.1f} %)                {kap}       {s['ct'] / ap.CT_PER_KT:.4e}")

    # 3. k_T and kappa at 9,000 rpm.
    p("\n3. At 9,000 rpm (drone.json's reference_rpm)")
    kt9, kap9 = TABLE.kt(9000), TABLE.kappa(9000)
    p(f"   the rule: C_T {TABLE.c_t(9000):.4f} at the bench air; k_T {kt9:.4e} N/(rad/s)^2 at 1.225 kg/m3; kappa {kap9:.5f} m")
    for label, celsius in (("15 degC (1.225: the bench as the reference air)", 15), ("25 degC (the rule)", 25), ("35 degC", 35)):
        t = Table(101325 / (287.053 * (273.15 + celsius)))
        p(f"   the bench at {label}: k_T {t.kt(9000):.4e} ({100 * (t.kt(9000) / kt9 - 1):+.1f} %)")
    raw = [r for r in tm_rows() if r["motor"] == "v3115-kv900" and r["thr"] == 50][0]
    p(f"   for comparison: the 900 KV's 50 % row as thrust / omega^2 with no density scaling {raw['grams'] * G / 1000 / (raw['rpm'] / RPM) ** 2:.3e} "
      f"(w27-propulsion's 3-blade (a), 2.07e-05); the 10x5E (D-158) {ap.corrected_kt(9000):.4e} / {ap.interp(ap.E_RPM, ap.KAPPA_E, 9000):.4f} m; "
      f"model 116 {ap.flown_kt(9000):.4e} / {ap.flown_kq(9000) / ap.flown_kt(9000):.4f} m")
    p(f"   three blades over the 10x5E at 9,000 rpm: k_T x{kt9 / ap.corrected_kt(9000):.3f}, kappa x{kap9 / ap.interp(ap.E_RPM, ap.KAPPA_E, 9000):.3f}")
    rey = (RHO_BENCH / RHO_REF) * (sutherland(288.15) / sutherland(298.15))
    p(f"   read at the equal Reynolds number (D-161): the bench's rpm is the reference air's rpm x {rey:.4f}, so the reference air's "
      f"9,000 rpm reads the bench at {9000 / rey:.0f} rpm: C_T {100 * (TABLE.c_t(9000 / rey) / TABLE.c_t(9000) - 1):+.2f} %")

    # 4. The other bench of the same prop.
    p("\n4. Flash Hobby's A3115 bench (motor-prop/flash-hobby-a3115-900kv.csv; 26 degC stated, the pressure assumed 101.325 kPa), "
      "against the rule's C_T at the row's rpm: reported, never asserted (no torque, no pressure)")
    for x in ap.rows("motor-prop/flash-hobby-a3115-900kv.csv"):
        if x["prop"] in ("HQ1050", "GF1050"):
            rpm = float(x["rpm"])
            ct = ap.ct_of(float(x["thrust_g"]) * G / 1000, rpm, FH_RHO)
            p(f"   {x['prop']:7s} {x['throttle_pct']:>3s} %  {rpm:6.0f} rpm  {float(x['thrust_g']):5.0f} g   C_T {ct:.4f}   "
              f"the rule {TABLE.c_t(rpm):.4f}   {100 * (ct / TABLE.c_t(rpm) - 1):+.1f} %")

    # 5. The blade count.
    p("\n5. The blade count, measured: one blade in a 2- and a 3-blade hub (UIUC volume 2), at the runs' speed")
    p("   prop            rpm   C_T0 2 / 3 blades (x)        C_P0 2 / 3 blades (x)       kappa x   zero-thrust J 2 / 3 (3 - 2)")
    for prop, f in FAMILIES.items():
        two, three = f["2"], f["3"]
        p(f"   {prop:14s} {two['rpm']:5.0f}   {two['ct0']:.4f} / {three['ct0']:.4f} (x{three['ct0'] / two['ct0']:.3f})   "
          f"{two['cp0']:.4f} / {three['cp0']:.4f} (x{three['cp0'] / two['cp0']:.3f})   x{(three['cp0'] / three['ct0']) / (two['cp0'] / two['ct0']):.3f}   "
          f"{two['j0']:.3f}{'*' if two['j0_x'] else ''} / {three['j0']:.3f}{'*' if three['j0_x'] else ''} ({three['j0'] - two['j0']:+.3f})")
    p("   * past the run's last row: the straight line through its last two rows (D)")
    for key, name in (("t", "thrust"), ("q", "torque (C_P over static C_P)")):
        p(f"   {name} over static, 2 blades / 3 blades / 3 - 2, at J " + "  ".join(f"{j:.1f}" for j in J_GRID))
        for prop, f in FAMILIES.items():
            p(f"     {prop:14s} " + "  ".join(f"{fmt(a)}/{fmt(b)}/{fmt(b - a if a is not None and b is not None else None, '+.3f')}"
                                             for a, b in zip(f["2"][key], f["3"][key])))
    e_t, e_q, e_j0 = e_ratios()
    dt, dq = mean_difference("t"), mean_difference("q")
    dj0 = [f["3"]["j0"] - f["2"]["j0"] for f in FAMILIES.values()]
    p("   the three families' mean 3 - 2 (and its range), thrust: " + "; ".join(
        f"J {j:.1f} {d[0]:+.3f} ({d[1]:+.3f} to {d[2]:+.3f})" for j, d in zip(J_GRID, dt) if d))
    p("   torque: " + "; ".join(f"J {j:.1f} {d[0]:+.3f} ({d[1]:+.3f} to {d[2]:+.3f})" for j, d in zip(J_GRID, dq) if d))
    p(f"   zero-thrust J, 3 - 2: {sum(dj0) / 3:+.3f} ({min(dj0):+.3f} to {max(dj0):+.3f})")
    p("   the 10x5E's measured ratios near 6,710 rpm (two blades) and with the mean 3 - 2 added (a proposal for 1.3d, A):")
    p("     J        " + "  ".join(f"{j:5.1f}" for j in J_GRID) + "   zero thrust")
    p("     thrust   " + "  ".join(fmt(v) for v in e_t) + f"   {e_j0:.3f}")
    p("     +3-2     " + "  ".join(fmt(v + d[0] if v is not None and d else None) for v, d in zip(e_t, dt)) + f"   {e_j0 + sum(dj0) / 3:.3f}")
    p("     torque   " + "  ".join(fmt(v) for v in e_q))
    p("     +3-2     " + "  ".join(fmt(v + d[0] if v is not None and d else None) for v, d in zip(e_q, dq)))

    # 6. The hover.
    pick3 = wp.Plant(f"the HQProp 10x5x3, measured, {wp.R_PICK} ohm", TABLE.kt, TABLE.kq, r=wp.R_PICK)
    p(f"\n6. The hover: static, out of ground effect, a full pack, 1.225 kg/m3, w27-propulsion's pick ({wp.R_PICK} ohm, D-069's packs); "
      f"the three-blade props add {1000 * PROPS_DELTA:.1f} g ({PROP_KG_3 * 1000:.1f} g against {PROP_KG_2 * 1000:.0f} g a prop)")
    p("   cargo  all-up    mixer %  duty %    rpm   motor A  bus A  bus V   watts   | the 16 g props' mass: mixer %   | w27 2.1: 10x5E / (a) / (b)")
    for c in wp.CARGO:
        h = pick3.hover(pick3.dry + PROPS_DELTA + c)
        h16 = pick3.hover(pick3.dry + c)
        p(f"   {c:.1f} kg {pick3.dry + PROPS_DELTA + c:6.3f}    {100 * h['mixer']:5.1f}   {100 * h['duty']:5.1f}  {h['rpm']:6.0f}   {h['amps']:5.1f}  "
          f"{h['bus']:5.1f}  {h['volts']:5.2f}  {h['watts']:6.0f}   |  {100 * h16['mixer']:5.1f}   ({100 * h16['mixer'] - NOTE_21[c][1]:+.1f} on (a))   "
          f"|  {NOTE_21[c][0]:.1f} / {NOTE_21[c][1]:.1f} / {NOTE_21[c][2]:.1f}")
    p("   (w27 2.1's 3-blade (a) took k_T 2.07e-5 and kappa 0.0178 flat, with no density scaling; (b) Flash Hobby's HQ1050 k_T with a borrowed kappa)")
    h = pick3.hover(pick3.dry + PROPS_DELTA + 1.7)
    for celsius in BENCH_RANGE_C:
        t = Table(101325 / (287.053 * (273.15 + celsius)))
        pl = wp.Plant("", t.kt, t.kq, r=wp.R_PICK)
        p(f"   at 1.7 kg with the bench at {celsius} degC: mixer {100 * pl.hover(pl.dry + PROPS_DELTA + 1.7)['mixer']:.1f} % (the rule {100 * h['mixer']:.1f})")
    p("   the class's band at 1.7 kg (heavy-quad-propulsion.md 4.1, mixer %): T-MOTOR 3115 on C10.5x5x3 at 22.2 V 45.8 (another prop); "
      "V3115 900 KV on HQ1050-3 at 24 V 42.6 and 640 KV at 32 V 44.0 (these very rows: not a check)")

    # 7. Full throttle.
    thrust, n, amps = pick3.full()
    p(f"\n7. Full throttle, static, a full pack: {thrust / G:.2f} kgf, {n:.0f} rpm (the rows reach {max(r['rpm'] for r in tm_rows()):.0f}), "
      f"{amps:.1f} A a motor; T/W " + ", ".join(f"{c:.1f} kg {thrust / ((pick3.dry + PROPS_DELTA + c) * G):.2f}" for c in wp.CARGO)
      + f"; w27 2.2's pick (two-blade): {wp.PLANTS['pick'].full()[0] / G:.2f} kgf at {wp.PLANTS['pick'].full()[1]:.0f} rpm")

    # 8. The lift-off.
    p("\n8. The lift-off off dry ground and on the wet hold (w27-propulsion's ground share, its section 7): mixer %, then stick % / OSD")
    p("   cargo  ground      mixer %   " + "   ".join(f"{n.split(',')[0]:>17s}" for _, _, n in wp.CURVES))
    for c in wp.CARGO:
        for hold in (0.0,) + wp.WET_HOLD_N:
            lo = pick3.hover(0, extra_n=wp.ground_ratio(c) * ((pick3.dry + PROPS_DELTA + c) * G + hold))
            cells = []
            for mid, expo, _ in wp.CURVES:
                stick, osd = wp.stick_for(mid, expo, lo["mixer"])
                cells.append(f"{stick:5.1f} / {osd:3d}" + (" in" if 20 <= osd <= 35 else "   "))
            p(f"   {c:.1f} kg {'dry' if hold == 0 else f'wet {hold:.0f} N':9s}  {100 * lo['mixer']:5.1f}     " + "   ".join(f"{x:>17s}" for x in cells))
    p("   'in': the OSD inside the pilot's 20-35; D-174 expected about OSD 25 at 1.7 kg, dry, on the default curve (100/48)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
