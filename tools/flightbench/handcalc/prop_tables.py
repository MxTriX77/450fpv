"""w26-aero-validation 1.4 on the three-blade prop (D-174): drone.json's props tables, built by design 6.1's rule.

It builds k_t_n_per_rad2_s2, kappa_m, reference_rpm and the six arrays of drone.json's props block:
- the static table from the HQProp 10x5x3's rows on T-MOTOR's V3115 bench (prop/t-motor-hq-10x5x3-static.csv) by the rule
  written for three blades (prop3.md 7.2 and 7.7: each throttle step's three motors averaged, C_T from 20 %, kappa from 40 %),
  reduced at the bench's assumed air (A1) and put on the reference air's rpm axis at the equal Reynolds number (D-161);
- the inflow ratios from the APC 10x5E's measured runs near 6,710 rpm plus UIUC volume 2's mean three-minus-two-blade
  difference (prop3.md 7.5, A6).
It prints them as drone.json's lines, each value labelled, then the hover and the lift-off on them at w27-propulsion's 0.096
ohm (the hand's literals for fb --aero-validation motor-prop and the w27 spec's scenarios). drone.json is never edited by hand:
--write puts these lines in, --check fails unless the file holds them. Labels: published (P), measured (M), derived (D),
assumed (A).

    python tools/flightbench/handcalc/prop_tables.py            # the lines and the numbers
    python tools/flightbench/handcalc/prop_tables.py --check    # exit 1 unless drone.json holds the lines
    python tools/flightbench/handcalc/prop_tables.py --write    # write them into drone.json
"""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import aero_prop as ap        # noqa: E402  the data readers, the 10x5E's static rows, CT_PER_KT
import aero_prop3 as p3       # noqa: E402  the rule's steps, A1's air, the blade count's difference
import w27_propulsion as wp   # noqa: E402  the static plant, the pick's 0.096 ohm, the lift-off and the throttle curves

REFERENCE_RPM = 9000          # D: drone.json's reference_rpm, kept (the motors' asymmetry and the H-force refer to it)
RHO_REF, T_REF, T_BENCH = ap.RHO, 288.15, 298.15   # P: the tables' reference air, 15 degC; A1: the bench at 25 degC
# D-161: a bench row at n rpm in its air has the Reynolds number of n x REYNOLDS rpm in the reference air.
REYNOLDS = (p3.RHO_BENCH / RHO_REF) * (p3.sutherland(T_REF) / p3.sutherland(T_BENCH))
E_RUNS = (6707, 6710)         # M: the 10x5E's two runs near 6,710 rpm (uiuc-v1), the static row at 6,708 rpm
E_STATIC_RPM = 6708
KEYS = ("k_t_n_per_rad2_s2", "kappa_m", "reference_rpm", "static_rpm", "static_thrust_ratio", "static_torque_ratio",
        "inflow_advance_ratio", "inflow_thrust_ratio", "inflow_torque_ratio")


def sig(x, digits=4):
    return float(f"{x:.{digits - 1}e}")


def r4(x):
    return round(x, 4)


# --- the static table ------------------------------------------------------------------------------------------------
def static_table():
    """The rule's steps on the reference air's rpm axis, the reference point inserted: (rpm, C_T, kappa) each, the step's
    bench rpm and its means kept for the print."""
    steps = p3.steps()
    first_kappa = next(s["kappa"] for s in steps if s["kappa"])
    pts = [dict(rpm=round(s["rpm"] * REYNOLDS), bench=s["rpm"], thr=s["thr"], ct=s["ct"],
                kappa=s["kappa"] if s["kappa"] else first_kappa, held=not s["kappa"]) for s in steps]
    rpm, ct, kap = [x["rpm"] for x in pts], [x["ct"] for x in pts], [x["kappa"] for x in pts]
    ref = dict(rpm=REFERENCE_RPM, bench=REFERENCE_RPM / REYNOLDS, thr=None, ct=ap.interp(rpm, ct, REFERENCE_RPM),
               kappa=ap.interp(rpm, kap, REFERENCE_RPM), held=False)
    pts.append(ref)
    pts.sort(key=lambda x: x["rpm"])
    return pts, ref


# --- the inflow ratios ------------------------------------------------------------------------------------------------
def difference(key):
    """UIUC volume 2's mean three-minus-two-blade difference against J: 0 at J 0 (both ratios are 1 there), the grid's means,
    linear between, held past the grid's end (A)."""
    grid = [(0.0, 0.0)] + [(j, d[0]) for j, d in zip(p3.J_GRID, p3.mean_difference(key)) if d]
    js, ds = [g[0] for g in grid], [g[1] for g in grid]
    return lambda j: ap.interp(js, ds, j)


def inflow_table():
    """J from 0 through the 10x5E's merged runs (the lower run's rows below the upper run's first, so J only rises) to the
    three-blade line's zero thrust: (J, thrust ratio, torque ratio)."""
    lower = sorted((x for x in ap.rows("prop/uiuc-apce-10x5-advance.csv") if int(x["rpm"]) == E_RUNS[0]), key=lambda x: float(x["j"]))
    upper = sorted((x for x in ap.rows("prop/uiuc-apce-10x5-advance.csv") if int(x["rpm"]) == E_RUNS[1]), key=lambda x: float(x["j"]))
    start = float(upper[0]["j"])
    runs = [x for x in lower if float(x["j"]) < start] + upper
    ct0, cp0 = ap.interp(ap.E_RPM, ap.E_CT, E_STATIC_RPM), ap.interp(ap.E_RPM, ap.E_CP, E_STATIC_RPM)
    dt, dq = difference("t"), difference("q")
    out = [(0.0, 1.0, 1.0)]
    for x in runs:
        j = float(x["j"])
        t, q = float(x["ct"]) / ct0 + dt(j), float(x["cp"]) / cp0 + dq(j)
        if t <= 0:
            (ja, ta, qa) = out[-1]
            j0 = ja + (j - ja) * ta / (ta - t)
            out.append((j0, 0.0, qa + (q - qa) * (j0 - ja) / (j - ja)))
            return out, ct0, cp0
        out.append((j, t, q))
    raise ValueError("the runs end before zero thrust")


# --- the block -------------------------------------------------------------------------------------------------------------
def build():
    """drone.json's values for KEYS, as written (rounded), with the numbers the notes quote."""
    pts, ref = static_table()
    inflow, ct0, cp0 = inflow_table()
    ct_ref, kap_ref = ref["ct"], ref["kappa"]
    v = {
        "k_t_n_per_rad2_s2": sig(ct_ref / ap.CT_PER_KT),
        "kappa_m": sig(kap_ref),
        "reference_rpm": REFERENCE_RPM,
        "static_rpm": [x["rpm"] for x in pts],
        "static_thrust_ratio": [1 if x is ref else r4(x["ct"] / ct_ref) for x in pts],
        "static_torque_ratio": [1 if x is ref else r4(x["kappa"] * x["ct"] / (kap_ref * ct_ref)) for x in pts],
        "inflow_advance_ratio": [r4(j) for j, _, _ in inflow],
        "inflow_thrust_ratio": [r4(t) for _, t, _ in inflow],
        "inflow_torque_ratio": [r4(q) for _, _, q in inflow],
    }
    return v, dict(pts=pts, ref=ref, inflow=inflow, ct0=ct0, cp0=cp0)


def num(x):
    if isinstance(x, list):
        return "[" + ", ".join(num(y) for y in x) + "]"
    if isinstance(x, int) or float(x).is_integer():
        return str(int(x))
    if abs(x) < 1e-3:
        m, e = f"{x:.3e}".split("e")
        return f"{m}e{int(e)}"
    return repr(x)


def notes(v, n):
    pts, ref, inflow = n["pts"], n["ref"], n["inflow"]
    steps = [x for x in pts if x["thr"]]
    low, high = steps[0], steps[-1]
    first_k = next(x for x in steps if not x["held"])
    d = difference("t")
    dq = difference("q")
    rule = ("design 6.1's rule written for three blades (prop3.md 7.2, 7.7; D-174): the HQProp 10x5x3 (HQ1050-3) on T-MOTOR's "
            "Velox V3115 bench (400, 640 and 900 KV; the maker's specification table as ligpower.com prints it, measured), each "
            "throttle step's three rows averaged, reduced at the bench's assumed 1.184 kg/m³ (25 °C, 101.325 kPa: A1, none "
            "printed)")
    return {
        "k_t_n_per_rad2_s2": ("derived", f"C_T {ref['ct']:.4f} at {REFERENCE_RPM} rpm of the reference air (1.225 kg/m³) over "
                              f"4π²/(ρD⁴): {rule}, read at the equal Reynolds number (D-161: the reference air's {REFERENCE_RPM} rpm "
                              f"is the bench's {ref['bench']:.0f}). Its hold-out is Hobbywing's XRotor 3115 900KV sheet of the same "
                              "prop, its air stated (fb --aero-validation prop). Built by tools/flightbench/handcalc/prop_tables.py; "
                              "model 119's APC 10x4.5MR (computed, two blades) gave 1.40e-5"),
        "kappa_m": ("derived", f"the same rows' shaft torque over thrust at {REFERENCE_RPM} rpm: the three motors' Q/T averaged at each "
                    f"step from {first_k['thr']} % (0.18 N·m and up: the torque printed to 0.01 N·m), linear between; no hold-out "
                    "prints torque, so κ is not validated (prop3.md 9). Model 119's APC 10x4.5MR gave 0.0144"),
        "reference_rpm": ("derived", f"k_T and κ are the table's values at {REFERENCE_RPM} rpm, a point put on the steps' line "
                          "(the parser wants it one of static_rpm's); kept from model 119, so the motors' asymmetry and the "
                          "H-force keep their reference speed"),
        "static_rpm": ("derived", f"the rule's throttle steps ({low['thr']}–{high['thr']} %), each the three motors' mean rpm on the "
                       f"bench (measured: {low['bench']:.0f}–{high['bench']:.0f}) times {REYNOLDS:.4f}, the rpm of the same "
                       "Reynolds number in the reference air (D-161: 1.184 over 1.225 kg/m³ times the air's viscosity at 15 °C "
                       f"over 25 °C, Sutherland), rounded to 1 rpm; and {REFERENCE_RPM}, the reference"),
        "static_thrust_ratio": ("derived", f"C_T over its {ref['ct']:.4f} at {REFERENCE_RPM} rpm: the steps' means (measured), "
                                f"{low['ct']:.4f} at {low['rpm']} rpm to {high['ct']:.4f} at {high['rpm']}, linear between; held "
                                f"below {low['rpm']} and above {high['rpm']} (assumed: under 2.3 N a rotor below; above, past "
                                "the bench's fastest row)"),
        "static_torque_ratio": ("derived", f"C_P over its value at {REFERENCE_RPM} rpm (κ·C_T): κ held at the {first_k['thr']} % "
                                f"step's {first_k['kappa']:.5f} m below {first_k['rpm']} rpm (assumed: the torque there is 0.02–"
                                "0.10 N·m, printed to 0.01) and at the 100 % step's above"),
        "inflow_advance_ratio": ("derived", f"J = V/(nD) from 0 through the APC 10x5E's two measured runs near 6,710 rpm (UIUC "
                                 f"volume 1, m-selig.ae.illinois.edu: apce_10x5_kt0825_6707 below J {inflow_start(inflow):.3f}, "
                                 f"kt0826_6710 from it) to the three-blade line's zero thrust at J {inflow[-1][0]:.4f}, "
                                 "linear between them"),
        "inflow_thrust_ratio": ("derived", f"the 10x5E's C_T(J) over its static {n['ct0']:.4f} at 6708 rpm (measured, two "
                                f"blades) plus UIUC volume 2's mean three-minus-two-blade difference of three research props "
                                f"(DA4022 and DA4052 9×6.75, NR640 9-inch at 15°: {d(0.2):+.3f} at J 0.2 to {d(0.6):+.3f} at "
                                "0.6, linear from 0 at J 0 and held past 0.6): A6, assumed, since no three-blade 10-inch run "
                                "exists; not validated (prop3.md 7.5, 9). The same ratios are flown at every rpm (assumed)"),
        "inflow_torque_ratio": ("derived", f"the 10x5E's C_P(J) over its static {n['cp0']:.4f} at 6708 rpm (measured) plus the same "
                                f"props' mean difference ({dq(0.2):+.3f} at J 0.2 to {dq(0.6):+.3f} at 0.6): A6, assumed; the "
                                "torque falls later than the thrust, so the inflow costs power as momentum theory says"),
    }


def inflow_start(inflow):
    upper = min(float(x["j"]) for x in ap.rows("prop/uiuc-apce-10x5-advance.csv") if int(x["rpm"]) == E_RUNS[1])
    return upper


def lines():
    v, n = build()
    out = {}
    for key, (label, note) in notes(v, n).items():
        out[key] = f'    "{key}": {{"value": {num(v[key])}, "label": "{label}", "note": {json.dumps(note, ensure_ascii=False)}}},'
    return out


def props_span(text):
    rows = text.split("\n")
    start = next(i for i, x in enumerate(rows) if x == '  "props": {')
    end = next(i for i in range(start, len(rows)) if rows[i].startswith('    "blade": {'))
    return rows, start, end


def check(path=ap.DRONE):
    """The keys whose line in drone.json's props block is not the script's."""
    rows, start, end = props_span(path.read_text(encoding="utf-8"))
    want = lines()
    have = {k: next((x for x in rows[start:end] if x.startswith(f'    "{k}": ')), None) for k in KEYS}
    return [k for k in KEYS if have[k] != want[k]]


def write(path=ap.DRONE):
    text = path.read_text(encoding="utf-8")
    rows, start, end = props_span(text)
    want = lines()
    for i in range(start, end):
        for k in KEYS:
            if rows[i].startswith(f'    "{k}": '):
                rows[i] = want[k]
    path.write_bytes("\n".join(rows).encode("utf-8"))


# --- the hover and the lift-off on the built table ------------------------------------------------------------------------
def plant(v=None):
    """w27-propulsion's static plant on the built table at the pick's 0.096 ohm, on drone.json's dry mass (model 120: the
    23.3 g three-blade props)."""
    v = v or build()[0]
    kt = lambda rpm: v["k_t_n_per_rad2_s2"] * ap.interp(v["static_rpm"], v["static_thrust_ratio"], rpm)
    kq = lambda rpm: v["kappa_m"] * v["k_t_n_per_rad2_s2"] * ap.interp(v["static_rpm"], v["static_torque_ratio"], rpm)
    return wp.Plant(f"the HQProp 10x5x3 tables, {wp.R_PICK} ohm", kt, kq, r=wp.R_PICK)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    p = print
    v, n = build()
    if "--write" in sys.argv:
        write()
        p(f"wrote {len(KEYS)} lines of {ap.DRONE.relative_to(ap.ROOT).as_posix()}'s props block")
    if "--check" in sys.argv:
        bad = check()
        p(f"drone.json's props block: {'every line is the script' + chr(39) + 's' if not bad else 'differs at ' + ', '.join(bad)}")
        return 1 if bad else 0

    pts, ref = n["pts"], n["ref"]
    p(f"D-161: the bench's rpm at 1.184 kg/m3 and 25 degC is the reference air's rpm x {REYNOLDS:.4f} (1.225 kg/m3, 15 degC)")
    p("\n1. The static table (bench means: measured; the rpm axis: derived; the reference point: derived)")
    p("   step %  bench rpm  ref rpm    C_T     kappa m   thrust ratio  torque ratio")
    for x, t, q in zip(pts, v["static_thrust_ratio"], v["static_torque_ratio"]):
        p(f"   {x['thr'] if x['thr'] else 'ref':>5}   {x['bench']:7.0f}   {x['rpm']:6d}   {x['ct']:.4f}   {x['kappa']:.5f}{'*' if x['held'] else ' '}   "
          f"{t:.4f}        {q:.4f}")
    p("   * kappa held at the first torque step's (A)")
    p(f"   at {REFERENCE_RPM} rpm: C_T {ref['ct']:.5f}, k_T {v['k_t_n_per_rad2_s2']:.4e} N/(rad/s)^2, kappa {v['kappa_m']} m "
      f"(unrounded {ref['ct'] / ap.CT_PER_KT:.5e}, {ref['kappa']:.6f}); prop3.md 7.3 without the rebase: "
      f"{p3.TABLE.kt(9000):.4e}, {p3.TABLE.kappa(9000):.5f} ({100 * (v['k_t_n_per_rad2_s2'] / p3.TABLE.kt(9000) - 1):+.2f} %, "
      f"{100 * (v['kappa_m'] / p3.TABLE.kappa(9000) - 1):+.2f} %)")

    p("\n2. The inflow ratios (J 0 and the zero crossing: derived; the rows: the 10x5E measured plus the 3-2 difference, A6)")
    p("   J        thrust   torque")
    for j, t, q in zip(v["inflow_advance_ratio"], v["inflow_thrust_ratio"], v["inflow_torque_ratio"]):
        p(f"   {j:.4f}   {t:.4f}   {q:.4f}")
    js, ts = v["inflow_advance_ratio"], v["inflow_thrust_ratio"]
    slope = (ts[1] - ts[0]) / (js[1] - js[0])
    curve = ((ts[2] - ts[1]) / (js[2] - js[1]) - slope) / (0.5 * (js[2] - js[0]))
    vertex = -slope / curve if curve < 0 else float("nan")
    p(f"   {len(js)} points (model 119: 16). The descent branch Propulsion extends below J 0 (design 3h: the first segment's slope "
      f"{slope:+.3f}, the first two segments' curvature {curve:+.2f}) peaks at J {vertex:.3f}, thrust ratio "
      f"{1 + vertex * (slope + 0.5 * curve * vertex):.3f} (model 119's: J -0.350, 1.168)")

    p("\n3. drone.json's lines")
    for line in lines().values():
        p(line)

    pl = plant(v)
    p(f"\n4. The hover: static, out of ground effect, a full pack, 1.225 kg/m3, {wp.R_PICK} ohm, D-069's packs, drone.json's "
      f"{1000 * next(x for x in ap.SPEC['parts'] if x['name'] == 'prop_rr')['mass_kg']['value']:.1f} g props (dry {pl.dry:.3f} kg); the hand's literals for fb --aero-validation motor-prop (design 6.2)")
    p("   cargo  all-up   mixer %  duty %    rpm   motor A  bus A  bus V   watts  | w27 2.1 (a) / (b) | the class's band (P/D)")
    for c in wp.CARGO:
        h = pl.hover(pl.dry + c)
        p(f"   {c:.1f} kg {pl.dry + c:6.3f}   {100 * h['mixer']:6.2f}  {100 * h['duty']:6.2f}  {h['rpm']:6.0f}   {h['amps']:5.2f}  "
          f"{h['bus']:5.2f}  {h['volts']:5.2f}  {h['watts']:6.0f}  |  {p3.NOTE_21[c][1]:.1f} / {p3.NOTE_21[c][2]:.1f}       |  "
          + " / ".join(f"{b:.1f}" for b in wp.BAND[c]))
    thrust, rpm, amps = pl.full()
    p(f"   full throttle: {thrust / ap.G:.2f} kgf at {rpm:.0f} rpm, {amps:.1f} A a motor; thrust to weight "
      + ", ".join(f"{c:.1f} kg {thrust / ((pl.dry + c) * ap.G):.2f}" for c in wp.CARGO))

    p("\n5. The lift-off off dry ground and on the wet hold (w27-propulsion section 7's ground share): mixer %, stick % / OSD")
    p("   cargo  ground      mixer %   " + "   ".join(f"{c[2].split(',')[0]:>15s}" for c in wp.CURVES))
    for c in wp.CARGO:
        for hold in (0.0,) + wp.WET_HOLD_N:
            lo = wp.liftoff(pl, c, hold)
            cells = []
            for mid, expo, _ in wp.CURVES:
                stick, osd = wp.stick_for(mid, expo, lo["mixer"])
                cells.append(f"{stick:5.1f} / {osd:3d}" + (" in" if 20 <= osd <= 35 else "   "))
            p(f"   {c:.1f} kg {'dry' if hold == 0 else f'wet {hold:.0f} N':9s}  {100 * lo['mixer']:5.1f}     " + "   ".join(f"{x:>15s}" for x in cells))
    p("   'in': the OSD inside the pilot's 20-35 (the w27 spec: at 1.7 kg, dry, on the default 100/48)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
