"""Hand numbers for w27-pilot-flight 1.11: the dirt in a motor's gap, re-derived (docs/reviews/w27-dirt.md).

It prints every number the note states and every literal the units' tests assert, from drone.json and surfaces.json as they
are, with the blade sheet, the motor, the ESC's start and the two heat nodes of w27_grinding.py (imported, not copied):

  1. the line's law (Contact/MotorHealth.cs at model 128), reproduced first: the gap, the shares, the time to pack, the drag;
  2. the motor's openings and pockets, drawn (tools/blender/generators/drone.py) and as drone.json's internals state them;
  3. the throw: where a blade's carved soil goes, and how near the motor it can pass;
  4. the air's route: the dust a carve frees, the blade roots, the vents, the bell's own pumping, the share that reaches the gap;
  5. grain sizes: what can enter a 0.3 mm gap, and a grain that wedges against the ESC's start;
  6. what loose grains do in a turning gap: the spin's hold, the drag's bound, the collisional stress, the clearing;
  7. wet soil: where dust stops, how far a plastic soil is pressed into a slit, what the bell's own load can push in;
  8. the wear on the magnets' face;
  9. the outcomes on each soil, the line's law beside the derived one, with the motor's heat;
 10. the literals for the build units' tests.

It flies nothing and is no part of the sim. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_dirt.py
"""
import contextlib
import io
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import w27_grinding as G  # noqa: E402  the blade sheet's kerf, the motor under the firmware's limit, the two heat nodes

A = G.A
IN = G.IN
RPM = G.RPM
N_C = G.N_C
RADIUS = G.RADIUS
BLADES = G.BLADES

# --- the motor, from drone.json's internals (each labelled there) ------------------------------------------------------------
RS = IN["stator_diameter_m"] / 2                    # P: the stator's radius
HS = IN["stator_band_m"][1] - IN["stator_band_m"][0]  # P: its stack's height
GAP = IN["gap_m"]                                   # A: the air gap
RC = G.MOTOR_D / 2                                  # P: the can's outside radius
AO = IN["open_area_m2"]                             # A: the openings (its note: 376 mm² of top vents, 58 mm² of lip slit)
FACE = 2 * math.pi * RS * HS                        # D: the stator's face
VG = FACE * GAP                                     # D: the gap's volume
R_FACE = RS + GAP                                   # D: the magnets' face
R_MID = RS + GAP / 2
R_BACK = R_FACE + IN["magnet_thickness_m"]          # D: the back iron's inside
R_IN = RC - IN["can_thickness_m"]                   # D: the can's inside (drone.json's 36.6 mm)
A_GAP = math.pi * (R_FACE ** 2 - RS ** 2)           # D: the gap's mouth, an annulus
PARTICLE = G.SURF["constants"]["particle_density_kg_m3"]["value"]   # P: 2650 kg/m³

# --- the drawn bell (tools/blender/generators/drone.py, _motor and _vents; assets-src/drone/D01_legs_on.json) -----------------
HUB_R = G.BL["hub_diameter_m"] / 2                  # P: the prop's hub, Ø18 mm, on the bell's top
HUB_H = G.BL["hub_thickness_m"]                     # P: 9.1 mm
DRAWN_VENT = (0.006 + 0.003, RC - 0.004)            # M (the drawing): six vents between r_boss + 3 mm and R - 4 mm
DRAWN_VENT_SHARE = 0.5                              # M: six vents and six spokes of 30° each
DRAWN_ROOF = 0.0015                                 # M: the vents are sunk 1.5 mm to the stator (the roof's thickness)
DRAWN_SLIT = 0.002                                  # M: the bell's lip stands 2 mm above the base at LOD0 and LOD1
DRAWN_BASE_R = 0.034 / 2                            # M: motor.base_d_m
JSON_VENT = (0.006, R_IN)                           # A: open_area_m2's note: between a 12 mm boss and the can's inside
JSON_VENT_SHARE = 0.4                               # A: "40 % open (a spoked top, assumed)"
JSON_SLIT = 0.0005                                  # A: "0.5 mm high (assumed)"
NUT, SHAFT_END = 0.003, 0.007                       # M: drone.py's NUT_H_M and SHAFT_M (letter T)

# --- the air and the grains ---------------------------------------------------------------------------------------------------
RHO_AIR = 1.225                                     # P: the reference air, 15 °C
MU_AIR = G.NU_AIR * RHO_AIR                         # P: ContactSpec's air at 15 °C, Pa·s
CD = 0.6                                            # P: a sharp-edged opening's discharge coefficient (0.60-0.62)

# The named values of the derived law (each assumed or published, with its bound; section 4 and the note's section 9).
DUST_SHARE = (0.14, 0.20, 0.27)                     # P: Mirzamostafa et al. 1998: 14-27 % of the mass abraded from clods is under 100 µm
DUST_MEDIAN, DUST_GSD = 20e-6, 2.5                  # A: the dust's mass-median grain and its geometric spread (bound 5-50 µm)
ROOT_INFLOW = (0.2, 0.4, 1.0)                       # A: the air's axial speed over the vents against the disc's mean (hub wake)
CORE_SWIRL = (0.3, 0.5, 1.0)                        # P/A: the air inside turns at half the bell's speed (Couette's mean); 1 is the bound
SLOT_OPENING = (0.002, 0.001)                       # A: a slot's opening between two tooth tips, 2 mm wide, 1 mm to the copper
SLOT_AREA, SLOT_FILL = 157e-6, 0.35                 # A: drone.json's copper note: 157 mm² of slot, a hand-wound fill of 0.35
ROOF_FREE = 0.6                                     # A: the share of the bell's room above the stator the end turns leave free
MU_FACE = 0.6                                       # A: dry crust's kinetic friction on a smooth part; each soil's own in the law (0.4-0.65)
RLP, RCP = 0.55, 0.64                               # P: random loose and close packing of spheres (Scott 1960; Onoda and Liniger 1990)
QUARTZ_CRUSH = 100e6                                # P (recalled): a 0.3 mm quartz grain's crushing stress, the order of 100 MPa
CLAY = 20.0                                         # A: a silt loam's clay, % (USDA: 0-27 %)
PLATING_H, PLATING_T = 3.0e9, 15e-6                 # P (recalled): Ni-Cu-Ni on sintered NdFeB, about HV 300, 15-25 µm
K_ABRASIVE = 1e-3                                   # P (recalled): Rabinowicz's three-body abrasive wear coefficient, 3e-4 to 3e-3
SCRAPE_K = 3e-3                                     # D: ContactSpec.ScrapeWearCoefficient
FIELD_SOILS = ("dry_crust", "meadow_sod", "weeds", "tilled", "burnt_field", "belt_bare", "belt_straw", "crater_spoil", "dirt_track",
               "yard_litter")
LEVELS = ("dry", "wet", "saturated")


def section(title):
    print()
    print(title)
    print("-" * len(title))


def quiet(f, *args):
    """A w27_grinding function's return without its print."""
    with contextlib.redirect_stdout(io.StringIO()):
        return f(*args)


def soil(name, level="dry"):
    return G.soil(name, level)


# --- 1. the line's law -------------------------------------------------------------------------------------------------------
def line_share(d):
    """MotorHealth.Share: A_open/(2π·d²), d at least the can's radius, at most a half."""
    r = max(d, RC)
    return min(0.5, AO / (2 * math.pi * r * r))


def line_pack(sink=0.1, dz=1e-4):
    """A disc sinking at sink m/s from the surface: the depth, the volume carved and the time at which the line's shares have
    filled the gap (PropStrikes' carve at the kerf's volume, MotorHealth.Carve at the carve's mid radius)."""
    z = volume = entered = 0.0
    while entered < VG and z < RADIUS:
        z += dz
        s = G.groove_sums(z - dz / 2)[0]
        rc = 0.5 * ((RADIUS - z) + RADIUS)
        volume += s * dz
        entered += s * dz * line_share(rc - RC)
    return z, volume, z / sink, entered / volume


def line():
    section("1. The line's law, reproduced (Contact/MotorHealth.cs, model 128; the carve's volume the groove's kerf)")
    rho = soil("dry_crust")["bulk_density_kg_m3"]
    print(f"  the gap: the stator's face {FACE * 1e4:.2f} cm² × {GAP * 1e3:.1f} mm = {VG * 1e6:.3f} cm³, {VG * rho * 1e3:.2f} g of dry crust at its bulk "
          f"density, {VG * PARTICLE * 1e3:.2f} g at its solids (the cap)")
    z, v, t, mean = line_pack()
    print(f"  a disc sinking at 0.1 m/s into dry crust packs it at {z * 1e3:.1f} mm, after {v * 1e6:.1f} cm³ = {v * rho * 1e3:.0f} g carved, "
          f"{t:.2f} s; the mean share {mean * 100:.2f} %")
    for depth in (0.005, 0.020, 0.040):
        sh = line_share(0.5 * ((RADIUS - depth) + RADIUS) - RC)
        rate = G.groove_sums(depth)[0] * 0.1
        print(f"    held {depth * 1e3:.0f} mm deep: the share {sh * 100:.2f} %, {VG / sh * 1e6:.0f} cm³ = {VG / sh * rho * 1e3:.0f} g to pack; at 0.1 m/s of "
              f"feed {rate * 1e6:.1f} cm³/s, {VG / sh / rate:.2f} s")
    print("  the drag as it bridges, c·A_face·r_s, and packed to its solids, + μ·c·N_c·A_face·r_s (N·m):")
    print("    soil            dry: bridged / packed     wet                 saturated")
    for name in FIELD_SOILS:
        cells = []
        for level in LEVELS:
            s = soil(name, level)
            c, mu = s["cohesion_pa"], s["friction_kinetic"]
            cells.append(f"{c * FACE * RS:5.3f} / {c * FACE * RS + mu * c * N_C * FACE * RS:5.3f}")
        print(f"    {name:14s}  {cells[0]}             {cells[1]}       {cells[2]}")
    duty, mixer, amps, w_h, v = G.hover()
    print(f"  the bell's scrape, V = k·F·s/(c·N_c) with k {SCRAPE_K}, its share A_open/(2π·R_can²) = {line_share(0) * 100:.1f} % (a contact on the "
          "band is nearer its openings than the can's radius):")
    for name in ("dry_crust", "dirt_track", "meadow_sod"):
        s = soil(name)
        for load in (5.0, 13.0, 22.0):
            for w, tag in ((1094 / RPM, "the idle"), (w_h, "the hover")):
                rate = SCRAPE_K * load * w * RC / (s["cohesion_pa"] * N_C)
                print(f"    {name:11s} {load:4.0f} N at {tag}'s {w * RPM:5.0f} rpm: {rate * 1e6:6.2f} cm³/s scraped, the gap packs in "
                      f"{VG / (rate * line_share(0)):5.2f} s")


# --- 2. the motor's openings and pockets ---------------------------------------------------------------------------------------
def annulus(r0, r1):
    return math.pi * (r1 * r1 - r0 * r0)


def geometry():
    section("2. The motor: its gap, its openings and its pockets (drone.json's internals; the drawn bell beside them)")
    print(f"  radii, mm: stator {RS * 1e3:.1f}, magnets' face {R_FACE * 1e3:.1f}, back iron {R_BACK * 1e3:.1f}, can inside {R_IN * 1e3:.1f}, "
          f"outside {RC * 1e3:.1f}; the stack {IN['stator_band_m'][0] * 1e3:.0f}-{IN['stator_band_m'][1] * 1e3:.0f} mm above the base, the bell "
          f"{IN['bell_band_m'][0] * 1e3:.0f}-{IN['bell_band_m'][1] * 1e3:.0f} mm")
    print(f"  the gap's mouth: an annulus {GAP * 1e3:.1f} mm wide, {A_GAP * 1e6:.1f} mm² at each end of {HS * 1e3:.0f} mm; its length is "
          f"{HS / GAP:.0f} times its width")
    dv = DRAWN_VENT_SHARE * annulus(*DRAWN_VENT)
    jv = JSON_VENT_SHARE * annulus(*JSON_VENT)
    jv_clear = JSON_VENT_SHARE * annulus(max(JSON_VENT[0], HUB_R), JSON_VENT[1])
    print(f"  top vents: drawn {dv * 1e6:.0f} mm² (r {DRAWN_VENT[0] * 1e3:.1f}-{DRAWN_VENT[1] * 1e3:.1f} mm, half open); drone.json's "
          f"{jv * 1e6:.0f} mm² (r {JSON_VENT[0] * 1e3:.1f}-{JSON_VENT[1] * 1e3:.1f} mm, 40 % open), {jv_clear * 1e6:.0f} mm² of it outside the prop's "
          f"Ø{HUB_R * 2e3:.0f} mm hub, which sits on the bell's top")
    ds, js = 2 * math.pi * RC * DRAWN_SLIT, 2 * math.pi * RC * JSON_SLIT
    print(f"  the lip's slit: drawn {DRAWN_SLIT * 1e3:.1f} mm, {ds * 1e6:.0f} mm² (the base Ø{DRAWN_BASE_R * 2e3:.0f} mm under a bell Ø{RC * 2e3:.1f} mm: it "
          f"faces outward, not down); drone.json's {JSON_SLIT * 1e3:.1f} mm, {js * 1e6:.0f} mm²; open_area_m2 {AO * 1e6:.0f} mm² = {jv * 1e6:.0f} + {js * 1e6:.0f}")
    roof_h = IN["bell_band_m"][1] - DRAWN_ROOF - IN["stator_band_m"][1]
    pocket = annulus(R_FACE, R_BACK) * roof_h
    low = annulus(R_FACE, R_BACK) * (IN["stator_band_m"][0] - IN["bell_band_m"][0])
    room = math.pi * R_BACK ** 2 * roof_h
    print(f"  above the stack the bell's wall runs {roof_h * 1e3:.1f} mm on to its roof: a ring outside the magnets' face, "
          f"{pocket * 1e6:.2f} cm³ ({pocket / VG:.1f} gaps), at a larger radius than the gap; below the stack {low * 1e6:.2f} cm³; the room above "
          f"the stack {room * 1e6:.1f} cm³ with the end turns in it")
    print(f"  the prop's blades turn {HUB_H / 2 * 1e3:.2f} mm above the bell's top (the hub's half thickness); above the hub the nut "
          f"{NUT * 1e3:.0f} mm and the shaft's end {SHAFT_END * 1e3:.0f} mm: upside down the bell's top meets the ground only when the hub is buried, its face "
          f"{HUB_H * 1e3:.1f} mm in and the shaft's end {(HUB_H + NUT + SHAFT_END) * 1e3:.1f} mm")
    return dv, jv, roof_h, pocket


# --- 3. the throw ----------------------------------------------------------------------------------------------------------------
def throw():
    section("3. The throw: a blade's carved soil leaves along its motion and never nears the hub (D)")
    duty, mixer, amps, w_h, v = G.hover()
    xs = G.BL["stations_r_over_r"]
    print("  a section at r moves at ω·r along the tangent; soil it strikes leaves between its face's normal (no friction: u·sin θ,")
    print("  across the disc toward the motor's side) and its own velocity (carried: u along the tangent); δ = atan μ is the cone between:")
    print("    r/R     r mm   θ°     at the hover: u m/s   off the face: m/s, of it along the axis   at 5140 rpm: u, off the face")
    for k in (39, 36, 33, 29, 24):
        r, th = xs[k] * RADIUS, G.BL["section_angle_rad"][k]
        u, u2 = w_h * r, 5140 / RPM * r
        print(f"    {xs[k]:5.3f}  {r * 1e3:5.1f}  {math.degrees(th):4.1f}        {u:5.1f}               {u * math.sin(th):5.1f}, {u * math.sin(th) * math.cos(th):5.1f}"
              f"                       {u2:5.1f}, {u2 * math.sin(th):5.1f}")
    mu = soil("dry_crust")["friction_kinetic"]
    print(f"  dry crust's μ {mu}: the cone is {math.degrees(math.atan(mu)):.0f}° wide. Every direction in it has a part along the tangent and none "
          "toward the hub, so the soil's distance from the axis only grows from the r it was carved at:")
    print("    depth mm   the carve's inner radius r_m, mm   clear of the can by, mm   to meet the can a grain must leave within, ° of straight inward   "
          "the line's share there, %")
    for depth in (0.005, 0.020, 0.040, 0.0644, 0.100):
        rm = RADIUS - depth
        print(f"     {depth * 1e3:5.1f}            {rm * 1e3:6.1f}                      {(rm - RC) * 1e3:6.1f}                         "
              f"{math.degrees(math.asin(RC / rm)):4.1f}                                      {line_share(0.5 * (rm + RADIUS) - RC) * 100:5.2f}")
    print("  (the throw lies 90° from straight inward, less the few degrees a swept edge tilts its face; this blade's tip is swept back, outward)")
    print(f"  the direct share of a carve's soil into the bell's openings is 0 at every depth short of {(RADIUS - RC) * 1e3:.0f} mm, where the bell "
          "itself is in the ground. What reaches the motor comes by the air, or by the bell's own contact.")


# --- 4. the air's route ------------------------------------------------------------------------------------------------------------
def inflow(w, w_h):
    """The disc's mean induced speed (momentum, static) and its flow, at w from the hover's."""
    vih = math.sqrt(G.MASS * A.G / 4 / (2 * RHO_AIR * A.AREA))
    return vih * w / w_h, vih * w / w_h * A.AREA


def pump(w, swirl, vent, slit, alone=False):
    """The bell as a fan: the air inside turns at swirl·ω, so the lip's slit at R_can stands ½ρ(swirl·ω)²(R_can² − r_v²) under
    the vents at their mean radius r_v. In series: the vents and the slit (orifices, C_d), and between them the gap (a slit
    0.3 mm wide, laminar: 12·μ·L·v/g², with 1.5 heads of entry and exit) beside the slots' openings (ducts, f·Re = 62).
    alone: the whole head across the gap alone (the bound). Returns the head, the gap's speed and flow, the bell's flow."""
    rv = math.sqrt((max(JSON_VENT[0], HUB_R) ** 2 + JSON_VENT[1] ** 2) / 2)
    head = 0.5 * RHO_AIR * (swirl * w) ** 2 * (RC ** 2 - rv ** 2)

    def speed(dp, lin):
        # lin·v + 0.75·ρ·v² = dp
        a, b = 0.75 * RHO_AIR, lin
        return (-b + math.sqrt(b * b + 4 * a * dp)) / (2 * a)

    lin_gap = 12 * MU_AIR * HS / GAP ** 2
    a_so = IN["stator_slots"] * SLOT_OPENING[0] * SLOT_OPENING[1]
    dh = 2 * SLOT_OPENING[0] * SLOT_OPENING[1] / (SLOT_OPENING[0] + SLOT_OPENING[1])
    lin_so = 31 * MU_AIR * HS / dh ** 2
    if alone:
        vg = speed(head, lin_gap)
        return head, vg, vg * A_GAP, vg * A_GAP
    lo, hi = 0.0, head
    for _ in range(60):
        dp = 0.5 * (lo + hi)
        q = A_GAP * speed(dp, lin_gap) + a_so * speed(dp, lin_so)
        rest = head - dp - 0.5 * RHO_AIR * (q / (CD * vent)) ** 2 - 0.5 * RHO_AIR * (q / (CD * slit)) ** 2
        lo, hi = (dp, hi) if rest > 0 else (lo, dp)
    vg = speed(dp, lin_gap)
    return head, vg, vg * A_GAP, q


def below(d):
    """The dust's share by mass under grain size d (a lognormal by mass, DUST_MEDIAN and DUST_GSD)."""
    z = math.log(d / DUST_MEDIAN) / math.log(DUST_GSD)
    return 0.5 * (1 + math.erf(z / math.sqrt(2)))


def route(which, w=None, show=False):
    """The share of a carve's dust that reaches the gap, E: which 0 the least, 1 the law's values, 2 the adverse bound.
    Two paths: grains the air carries over the bell's top and through a vent, landing on the stack's top, of which the gap's
    mouth takes its share of that top's openings; and fines that follow the bell's own pumped air into the gap. The blade
    roots over the vents strike most of those grains and throw them on, along their own motion and off their faces toward
    the bell's top 4.55 mm below: they are taken as no filter (assumed, the adverse end)."""
    duty, mixer, amps, w_h, v = G.hover()
    w = w or w_h
    vi, qd = inflow(w, w_h)
    root = ROOT_INFLOW[which]
    v_ax = root * vi
    # the roof's spokes: a vent ψ wide is open to a grain that needs t_roof/v_ax to cross the roof
    psi = JSON_VENT_SHARE * 2 * math.pi / 6
    p_spoke = max(0.0, 1 - w * DRAWN_ROOF / v_ax / psi)
    voids = SLOT_AREA * (1 - SLOT_FILL)
    mouth = A_GAP / (A_GAP + voids)
    carried = root * p_spoke * (AO / A.AREA) * mouth
    jv = JSON_VENT_SHARE * annulus(max(JSON_VENT[0], HUB_R), JSON_VENT[1])
    slit = 2 * math.pi * RC * JSON_SLIT
    swirl = CORE_SWIRL[which]
    head, vg, qg, qb = pump(w, swirl, jv, slit, alone=which == 2)
    # the bell's room above the stack is a centrifuge: a grain there drifts outward at τ_p·(swirl·ω)²·r and is caught on the
    # wall above the magnets unless the air takes it to the gap's mouth first
    roof_h = IN["bell_band_m"][1] - DRAWN_ROOF - IN["stator_band_m"][1]
    stay = ROOF_FREE * math.pi * R_BACK ** 2 * roof_h / qb
    drift = R_FACE - math.sqrt((max(JSON_VENT[0], HUB_R) ** 2 + JSON_VENT[1] ** 2) / 2)
    cut = math.sqrt(18 * MU_AIR * max(drift, 1e-4) / (PARTICLE * (swirl * w) ** 2 * R_MID * stay))
    fine = 1.0 if which == 2 else below(cut)
    pumped = fine * qg / qd
    if show:
        print(f"    {('the least', 'the law', 'the bound')[which]:9s}  the air over the vents {root:3.1f} × {vi:4.1f} m/s; past the roof's spokes {p_spoke:4.2f}; the "
              f"vents' share of the disc {AO / A.AREA:.2e}; the mouth's share of the stack's top {mouth:4.2f}: carried {carried:8.2e}")
        kept = "every grain taken as fine" if which == 2 else f"grains over {cut * 1e6:4.2f} µm stay in the roof, {fine * 100:6.3f} % of the dust is finer"
        print(f"               swirl {swirl:3.1f}: head {head:5.1f} Pa, the gap's air {vg:4.2f} m/s, {qg * 1e6:5.1f} cm³/s of the bell's {qb * 1e6:6.1f} "
              f"(the disc's {qd * 1e3:.0f} l/s); {kept}: pumped {pumped:8.2e}")
    return carried + pumped, carried, pumped, (p_spoke, mouth, vg, qg, qb, cut, fine)


def air():
    section("4. The air's route: dust from the carve, over the bell, into the gap (D; the named values A, the dust's share P)")
    duty, mixer, amps, w_h, v = G.hover()
    vi, qd = inflow(w_h, w_h)
    h_root = 0.5 * (G.station_height(0) + G.station_height(1))
    print(f"  the hover: {w_h * RPM:.0f} rpm, the disc's induced speed {vi:.1f} m/s (momentum), {qd * 1e3:.0f} l/s through {A.AREA * 1e4:.0f} cm²; "
          f"the spokes' passing and the air's speed both go with ω, so the carried share does not")
    print("  all of a carve's dust is taken to pass once through its own rotor's disc, evenly (the bound: upright it must come")
    print("  back round with the wash; on its back the inflow crosses the carve first)")
    print(f"  the blade roots over the vents are {h_root * 1e3:.1f} mm tall across the flow (the sheet's two inmost stations) and pass "
          f"{BLADES * w_h / (2 * math.pi):.0f} times a second: a grain slower than {BLADES * h_root * w_h / (2 * math.pi):.1f} m/s is struck there, and "
          "thrown on toward the bell's top (no filter is taken)")
    print(f"  the gap as a duct: {12 * MU_AIR * HS / GAP ** 2:.0f} Pa for each m/s (laminar; its Taylor number at the hover "
          f"{w_h * RS * GAP / G.NU_AIR * math.sqrt(GAP / RS):.0f}, under 41.2)")
    out = [route(k, show=True) for k in (0, 1, 2)]
    print("  the share of a carve's DUST that reaches the gap, E = carried + pumped:")
    print(f"    the least {out[0][0]:.2e}, the law's {out[1][0]:.2e}, the bound {out[2][0]:.2e}")
    w_full = 11912 / RPM
    print(f"  at full throttle's {w_full * RPM:.0f} rpm the law's E is {route(1, w_full)[0]:.2e} and the bound {route(2, w_full)[0]:.2e} "
          "(the pumped part grows with ω: the gap's air is viscous)")
    print("  the share of a carve's SOIL that is dust: dry, the published 14-27 % of what is broken off clods (the law 20 %); its")
    print("  ceiling is the soil's silt and clay, 1 - sand_share; wet or saturated, none (section 7)")
    print("    soil            silt+clay   of the carved soil into the gap: least / the law / the bound     the line (20 mm deep)   g carved to "
          "bridge the gap: the law / the bound / the line")
    for name in FIELD_SOILS:
        s = soil(name)
        ceiling = 1 - s["sand_share"]
        least, law, bound = DUST_SHARE[0] * out[0][0], DUST_SHARE[1] * out[1][0], ceiling * out[2][0]
        fill = VG * s["bulk_density_kg_m3"]
        ln = line_share(0.5 * ((RADIUS - 0.020) + RADIUS) - RC)
        print(f"    {name:14s}   {ceiling:4.2f}      {least:8.1e} / {law:8.1e} / {bound:8.1e}                    {ln:8.1e}          "
              f"{fill / law:8.1f} kg / {fill / bound * 1e3:6.0f} g / {fill / ln * 1e3:4.0f} g")
    print("  by the drone's pose: upright, a vent's grains land on the stack's top (the mouth's share above); on its side or on its")
    print("  back they fall to the turning roof or wall and are thrown to the ring outside the magnets, so only the pumped fines reach")
    print(f"  the gap: {DUST_SHARE[1] * out[1][2]:.1e} of the soil by the law's values, {out[2][2]:.1e} at the bound. The law flies the upright's for every pose.")
    return out


# --- 5. grain sizes ---------------------------------------------------------------------------------------------------------------
def start_torque():
    """The start's torque past Kt·I0 on a held rotor, N·m, by firmware (w27_grinding's)."""
    e, r = G.bus_at_rest()
    return {name: G.KT * (f["beg"] / 255 * e / G.R - G.I0) for name, f in G.FIRMWARES.items()}


def grains():
    section("5. Grain sizes: what can enter a 0.3 mm gap, and a grain that wedges (P the classes, D the rest)")
    print(f"  clay under 2 µm, silt 2-50 µm, sand 0.05-2 mm (USDA), stones from 2 mm: the gap passes clay, silt and the sand under "
          f"{GAP * 1e3:.1f} mm; the table's stones (3.5-35 mm) never enter, nor do clods until they are broken")
    print(f"  a grain between two walls locks only if its long side is within 1/cos(atan μ) of the gap: at μ {MU_FACE} between "
          f"{GAP * 1e3:.2f} and {GAP / math.cos(math.atan(MU_FACE)) * 1e3:.2f} mm, lying thinner than the gap to have entered")
    force = QUARTZ_CRUSH * GAP ** 2
    hold = MU_FACE * force * RS
    starts = start_torque()
    print(f"  such a quartz grain crushes at about {force:.0f} N ({QUARTZ_CRUSH / 1e6:.0f} MPa on its own section): to drive through it the rotor "
          f"needs {MU_FACE * force:.1f} N at the gap, {hold:.3f} N·m, and {force * 30e-6 * 1e3:.2f} mJ")
    duty, mixer, amps, w_h, v = G.hover()
    print(f"    a turning rotor holds {0.5 * G.J_ROTOR * w_h ** 2:.1f} J at the hover and {0.5 * G.J_ROTOR * (1094 / RPM) ** 2:.2f} J at the idle: it "
          "crushes the grain and turns on (the grit a pilot hears)")
    for name, t in starts.items():
        print(f"    a start on {name:14s} gives {t:5.3f} N·m past Kt·I0: {'it crushes ' + str(int(t / hold)) + ' such grain(s)' if t >= hold else 'one such grain holds it'}")
    return starts


# --- 6. loose grains in a turning gap ---------------------------------------------------------------------------------------------
def spin_drag(mass, w, mu=MU_FACE):
    """The most a loose layer of mass kg in the gap can drag at w: its whole centrifugal weight borne on a sliding face,
    μ·m·ω²·r̄, at the stator's radius; μ the soil's kinetic friction on a smooth part (surfaces.json)."""
    return mu * mass * w * w * R_MID * RS


def bagnold(d, w, nu):
    """Bagnold 1954's grain-inertia stresses in a gap sheared at ω·r_s/g with grains d at the solid share nu (recalled
    constants: P = 0.042·ρ_s·(λ·d)²·γ̇², T = 0.32·P; λ = 1/((ν_max/ν)^⅓ − 1)). Returns P, T (Pa) and his number."""
    lam = 1 / ((RCP / nu) ** (1 / 3) - 1)
    rate = w * RS / GAP
    p = 0.042 * PARTICLE * (lam * d) ** 2 * rate ** 2
    return p, 0.32 * p, PARTICLE * d * d * math.sqrt(lam) * rate / MU_AIR


def turning(humps):
    section("6. Loose grains in a turning gap: only the spin holds them, so their drag goes with ω² and cannot stop a rotor (D)")
    duty, mixer, amps, w_h, v = G.hover()
    rho = soil("dry_crust")["bulk_density_kg_m3"]
    fill = VG * rho
    print(f"  the gap filled loose is {fill * 1e3:.2f} g of dry crust's dust ({rho / PARTICLE:.2f} solid; loose and close packings {RLP} and {RCP})")
    print("  grains that turn with the bell are pressed outward: on the magnets' face inside the stack, and above it in the ring")
    print("  outside that face, never inward into the gap. A cylinder's face gives them no push along the axis, so a layer stays")
    print(f"  where it lands (its slope of repose would hold {HS / 2 * math.tan(math.radians(33)) * 1e3:.1f} mm of it at the middle of a "
          f"{HS * 1e3:.0f} mm face; the gap allows {GAP * 1e3:.1f})")
    print("    rpm      ω²·r, m/s² (g)      a full layer's pressure on the magnets, kPa   its most drag, N·m   heat, W   the line's c·A·r_s")
    rows = ((2030, "the hump at stick 0.4"), (5140, "a grind's order, hover's command"), (w_h * RPM, "the hover"),
            (9945, "a grind's order, full command"), (11912, "full throttle, static"))
    line_drag = soil("dry_crust")["cohesion_pa"] * FACE * RS
    for rpm, tag in rows:
        w = rpm / RPM
        acc = w * w * R_MID
        t = spin_drag(fill, w)
        print(f"    {rpm:6.0f}   {acc:7.0f} ({acc / A.G:5.0f})          {rho * acc * GAP / 1e3:5.2f}                                 {t:6.4f}             "
              f"{t * w:5.1f}     {line_drag:5.3f}   {tag}")
    p_h = rho * w_h * w_h * R_MID * GAP
    print(f"  a cake the spin has pressed keeps a strength of a quarter to a half of that pressure (a cohesive powder's flow function,")
    print(f"  2 to 4: recalled): at the hover {p_h / 4e3:.1f}-{p_h / 2e3:.1f} kPa, {p_h / 4 * FACE * RS:.3f}-{p_h / 2 * FACE * RS:.3f} N·m over the whole face, inside the "
          f"bound's {spin_drag(fill, w_h):.3f} (μ {MU_FACE} of the same pressure)")
    print("  against the torque the motor has left for a load under the low-rpm limit (w27_grinding's hump), each at its own speed:")
    for command, (free, af, t, best, a) in humps.items():
        w = best / RPM
        d = spin_drag(fill, w)
        print(f"    command {command:5.3f}: {t:5.3f} N·m at {best} rpm; the full layer's most drag there {d:6.4f} N·m, {d / t * 100:4.2f} %; the line's "
              f"{line_drag:5.3f} N·m, {line_drag / t * 100:3.0f} %")
    print("  if the gap were held full and sheared through (it is not: its ends are open), Bagnold's collisional stress, at the")
    print(f"  loose fill's {rho / PARTICLE:.2f} solid:")
    print("    grain µm    at the hover: P kPa, drag N·m, his number     at 5140 rpm: drag N·m     at 2030 rpm: drag N·m     the layer clears in, ms")
    nu = rho / PARTICLE
    for d in (5e-6, 20e-6, 60e-6):
        p, t, n = bagnold(d, w_h, nu)
        t2, t3 = bagnold(d, 5140 / RPM, nu)[1], bagnold(d, 2030 / RPM, nu)[1]
        clear = (HS / 2) / (w_h * RS / GAP * d)
        print(f"     {d * 1e6:4.0f}          {p / 1e3:7.2f}   {t * FACE * RS:6.3f}   {n:8.0f}                {t2 * FACE * RS:6.3f}                    "
              f"{t3 * FACE * RS:6.3f}                    {clear * 1e3:6.1f}")
    print(f"  at rest a full dry layer bears its weight alone: μ·m·g·r_s = {MU_FACE * fill * A.G * RS:.1e} N·m")
    print("  that stress also falls with ω², and it throws the layer out of the gap's open ends at the grains' own speed γ̇·d, in")
    print("  milliseconds, down to a layer that no longer fills it. No loose fill binds a turning rotor.")
    return fill


# --- 7. wet soil -------------------------------------------------------------------------------------------------------------------
def wet(starts):
    section("7. Wet soil: no dust; a plastic soil enters only where the bell's own load presses it (P the threshold, D the rest)")
    wp = 0.0014 * CLAY ** 2 + 0.17 * CLAY
    print(f"  Fécan et al. 1999, Eq. 14: grains are bound by water films past w' = 0.0014·clay² + 0.17·clay = {wp:.1f} % by mass at "
          f"{CLAY:.0f} % clay (5.6 % at 27 %)")
    water = G.SURF["wetting"]["water_content_wet"]["value"]
    print("    soil            water by mass: wet %, saturated %     the erosion threshold's ratio (Eq. 15): wet, saturated")
    for name in ("dry_crust", "meadow_sod", "tilled", "dirt_track"):
        d, s = soil(name), soil(name, "saturated")
        ww = water * 1000 / d["bulk_density_kg_m3"] * 100
        ws = (s["bulk_density_kg_m3"] - d["bulk_density_kg_m3"]) / d["bulk_density_kg_m3"] * 100
        ratio = lambda x: math.sqrt(1 + 1.21 * (x - wp) ** 0.68)
        print(f"    {name:14s}       {ww:4.1f}        {ws:4.1f}                             {ratio(ww):4.2f}, {ratio(ws):4.2f}")
    print("  the wet and saturated sets hold 4 to 14 times that: their carved soil leaves as crumbs and clots, not dust (the law: none)")
    plug = N_C * GAP / 2
    print(f"  a plastic soil pressed at its own bearing pressure c·N_c enters a slit of width g only to L = N_c·g/2 = {plug * 1e3:.2f} mm, whatever "
          f"its strength (c·N_c·g = 2·c·L): {plug / HS * 100:.0f} % of the gap's length from a mouth")
    a_top = math.pi * RC ** 2
    print(f"  the bell's top, {a_top * 1e6:.0f} mm², under a load F presses the soil at F/A_top; a soil yields to it only if c·N_c is "
          "less. So what the load can push into the gap, sheared by the turning magnets, drags at most")
    k_wet = FACE * RS / (N_C * a_top)
    k_dry = 0.5 * MU_FACE * FACE / a_top * RS
    k_scrape = MU_FACE * RC
    print(f"    wet, c ≤ F/(A_top·N_c):  T ≤ F·A_face·r_s/(N_c·A_top) = F × {k_wet * 1e3:.2f} mm")
    print(f"    dry, grains carrying F/A_top from the mouth to the open end: T ≤ ½·μ·F·A_face·r_s/A_top = F × {k_dry * 1e3:.2f} mm")
    print(f"    the bell's scrape, which the sim charges already at the can's radius: μ·F·R_can = F × {k_scrape * 1e3:.2f} mm "
          f"(a top face's own lever is ⅔·R: F × {MU_FACE * 2 / 3 * RC * 1e3:.2f} mm)")
    print(f"    so the gap adds at most {k_wet / k_scrape * 100:.0f} % (wet) or {k_dry / k_scrape * 100:.0f} % (dry) of the scrape's drag, only while "
          "an opening bears on the soil, and nothing when the load is gone")
    duty, mixer, amps, w_h, v = G.hover()
    rate = w_h * RS / GAP
    mix = ", ".join(f"{d * 1e6:.0f} µm in {HS ** 2 / (2 * 0.05 * d * d * rate):.0f} s" for d in (20e-6, 60e-6))
    print(f"    the dry row is fed from the mouth by the grains' own shear mixing, D about 0.05·d²·γ̇ (recalled), γ̇ {rate:.0f} /s at the hover: "
          f"it fills {HS * 1e3:.0f} mm of {mix}")
    print("  at rest, a plastic soil that fills the gap holds c·A_face·r_s, and the room under the roof c·(2π/3)(r_o³ − r_i³); the starts give "
          + ", ".join(f"{t:.4f} N·m ({n})" for n, t in starts.items()) + ":")
    k_roof = 2 * math.pi / 3 * (R_IN ** 3 - JSON_VENT[0] ** 3)
    hub_a = math.pi * HUB_R ** 2
    reach = HUB_H
    quarter = G.MASS * A.G / 4
    pressed = quarter + A.k_t(11912 / RPM, 1.0) * (11912 / RPM) ** 2
    print(f"  the loads: a quarter of the drone's weight, {quarter:.1f} N, and that with a rotor's own full thrust pressing it down, {pressed:.1f} N")
    print(f"    soil, level              c kPa   the gap N·m   the roof N·m   a bell bearing 22 / {pressed:.0f} N fails it?   the hub's face sinks at {quarter:.0f} / {pressed:.0f} N, mm   held against")
    for name in ("dirt_track", "dry_crust", "yard_litter", "burnt_field", "meadow_sod", "weeds", "tilled"):
        for level in ("wet", "saturated"):
            s = soil(name, level)
            c = s["cohesion_pa"]
            gap_t, roof_t = c * FACE * RS, c * k_roof
            fails = " / ".join("yes" if f / a_top > c * N_C else "no " for f in (22.0, pressed))
            sink = [f / hub_a / s["tip_resistance_pa"] * G.Z_REF for f in (quarter, pressed)]
            held = [n for n, t in starts.items() if t < gap_t]
            print(f"    {name:12s} {level:9s}   {c / 1e3:5.1f}     {gap_t:5.3f}         {roof_t:5.3f}          {fails}                      "
                  f"{sink[0] * 1e3:5.1f} / {sink[1] * 1e3:5.1f}                     {', '.join(held) if held else 'none: every start turns it'}"
                  + (f" (by {(gap_t / starts['Bluejay 0.21'] - 1) * 100:.0f} %)" if held == ['Bluejay 0.21'] and gap_t < 1.1 * starts['Bluejay 0.21'] else ""))
    print(f"  the bell's top reaches the soil only when the hub's face is {reach * 1e3:.1f} mm in (a stopped prop's blades bear before that): under "
          "the drone's weight on tilled soil alone, whose hold is the least; with a rotor's full thrust pressing it down, on every saturated set")
    print(f"  but the track, where the gap's drag is at most F × {k_wet * 1e3:.2f} mm = {k_wet * pressed:.3f} N·m. A stiffer mud gets in only by a crash's own force.")
    return k_wet, k_dry, k_scrape, k_roof


# --- 8. the wear ---------------------------------------------------------------------------------------------------------------------
def wear(fill):
    section("8. The wear on the magnets' face: Archard under the layer's own weight (P the law and the coefficient's range)")
    duty, mixer, amps, w_h, v = G.hover()
    face_m = 2 * math.pi * R_FACE * HS
    for rpm in (5140, w_h * RPM, 11912):
        w = rpm / RPM
        load = fill * w * w * R_MID
        rate = K_ABRASIVE * load * w * RS / PLATING_H
        print(f"    {rpm:6.0f} rpm: a full layer bears {load:5.1f} N and slides {w * RS:4.1f} m/s: {rate * 1e9:6.4f} mm³/s, {rate / face_m * 1e6:6.4f} µm/s; "
              f"the {PLATING_T * 1e6:.0f} µm plating in {PLATING_T / (rate / face_m):6.0f} s")
    print("  a flight's dirt does not reach the magnets' steel: the plating outlasts every grind here by ten times or more")


# --- 9. the outcomes ------------------------------------------------------------------------------------------------------------------
def mill(name, level, depth, sink, command, duty, amps_h, drag=None):
    """w27_grinding's balance: the speed and current of one rotor milling, the other three at the hover; drag(w), N·m, is
    the gap's dirt beside the mill."""
    e, r = G.bus_at_rest()
    others = 3 * duty * amps_h
    s = soil(name, level)
    q, rho = s["cohesion_pa"] * N_C, s["bulk_density_kg_m3"]
    sx, sxr, sr, srr = G.groove_sums(depth)
    load = lambda w: q * sx * sink / w + rho * w * sxr * sink + (drag(w) if drag else 0.0)
    free = next(x for x in range(20000, 100, -10) if G.motor(x / RPM, command, G.FLOWN, others, e, r)[3] >= 0)
    for x in range(free, 180, -5):
        d, a, vb, t = G.motor(x / RPM, command, G.FLOWN, others, e, r)
        if t >= load(x / RPM):
            return x, a, rho * sx * sink, t
    return None, None, rho * sx * sink, None


def heat_times(amps, w, extra=0.0, after=0.0, start=None):
    """The two nodes at a held current and speed (w27_grinding.heat_run's law), with extra W of the dirt's drag into the
    rest of the motor from `after` s: the times a coil shorts (the mean at the cut-through less a margin of 25 and of 5 K,
    no coil shorted before), the motor fails (its coil shorted at a margin of 15 K), the magnets pass their maximum."""
    first = heat_pass(amps, w, extra, after, start, short=False)
    first["fail"] = heat_pass(amps, w, extra, after, start, short=True).get("fail", float("nan"))
    if first["fail"] != first["fail"]:
        del first["fail"]
    return first


def heat_pass(amps, w, extra, after, start, short):
    cut, tmax = IN["insulation_breakdown_c"], IN["magnet_max_temperature_c"]
    tw, ts = start if start else (G.T_AIR, G.T_AIR)
    dt, t, keep, peak = 0.005, 0.0, 1.0, ts
    hit = {}
    rwa = G.RW20 * (1 + G.ALPHA * (G.T_AIR - 20))
    while t < 600 and "fail" not in hit:
        th_w, th_s = tw - G.T_AIR, ts - G.T_AIR
        g, _ = G.ambient(th_s, w, 0.0)
        air_g = G.end_turns(w)
        if short and tw >= cut - 15:
            keep = 1 - 1 / G.SLOTS
        loop = G.loop_heat(w, tw, ts, peak) if keep < 1 else 0.0
        q = keep * amps * amps * dt
        rise = q * G.RW20 * G.ALPHA
        a11, a12, b1 = G.CW + dt * (G.GWS + air_g) - rise, -dt * G.GWS, G.CW * th_w + q * rwa + loop * dt
        a21, a22 = -dt * G.GWS, G.CS + dt * (G.GWS + g)
        b2 = G.CS * th_s + (G.KT * G.I0 * w + (extra if t >= after else 0.0)) * dt
        det = a11 * a22 - a12 * a21
        tw, ts = G.T_AIR + (b1 * a22 - a12 * b2) / det, G.T_AIR + (a11 * b2 - a21 * b1) / det
        peak = max(peak, ts)
        t += dt
        for key, level, value in (("s25", cut - 25, tw), ("s15", cut - 15, tw), ("s5", cut - 5, tw), ("fail", cut, tw), ("mag", tmax, ts)):
            if key not in hit and value >= level:
                hit[key] = t
    return hit


def outcomes(shares, fill_crust, humps, k):
    section("9. The outcomes: the line's law beside the derived one, with the motor's heat (D)")
    duty, mixer, amps_h, w_h, v = G.hover()
    e_law, e_bound = shares[1][0], shares[2][0]
    k_wet, k_dry, k_scrape, k_roof = k
    f = lambda hit, key: f"{hit[key]:5.1f}" if key in hit else "never"
    z, vol, t_sink, mean = line_pack()
    share20 = line_share(0.5 * ((RADIUS - 0.020) + RADIUS) - RC)
    print("  9.1 One rotor milling 20 mm deep at 0.1 m/s of feed, the other three at the hover, from the air's 15 °C.")
    rpm0, a0, rate0, _ = mill("dry_crust", "dry", 0.020, 0.10, duty, duty, amps_h)
    print(f"  (dry crust at the hover's command: {a0:.1f} A, {a0 * a0 * G.RW20 * (1 + G.ALPHA * (G.T_AIR - 20)):.0f} W in the copper at 15 °C; the soil arrives at "
          f"{rate0 * DUST_SHARE[1] * e_law * 1e6:.1f} mg/s by the law's values and {rate0 * 0.8 * e_bound * 1e6:.0f} mg/s at the bound, and a 20 µm layer "
          f"would clear at {VG * soil('dry_crust')['bulk_density_kg_m3'] / ((HS / 2) / (w_h * RS / GAP * 20e-6)) * 1e3:.0f} g/s)")
    print(f"  The line: the gap packs {t_sink:.2f} s into a sink from the surface, {VG / share20 / (G.groove_sums(0.020)[0] * 0.1):.2f} s held 20 mm deep, on every "
          "soil (its shares are of volume); then its drag joins the mill's load.")
    print("  More soil then packs it to its solids, at 1.83 fills for dry crust (ρ_p/ρ_b): \"packed\" is that drag beside the mill.")
    print("  Derived: \"rubs from\" is the gap bridged, by the law's values and at the bound; a bind is a load no speed holds.")
    print("    soil, level              command    rpm      A    g/s   | the line: bridged N·m, then; packed N·m, then                     "
          "| derived: rubs from s (law / bound), drag N·m, then      | a coil shorts s (margin 25-5 K), the motor fails s; the same with the bound's dirt")
    for name in FIELD_SOILS:
        for level in LEVELS:
            for command in (duty, 1.0):
                rpm, a, rate, torque = mill(name, level, 0.020, 0.10, command, duty, amps_h)
                s = soil(name, level)
                tag = f"    {name:12s} {level:9s}   {command:5.3f}"
                if rpm is None:
                    print(f"{tag}   no speed holds the mill: the rotor stops and the ESC's start decides (w27-grinding 3.2)")
                    continue
                w = rpm / RPM
                rho, c = s["bulk_density_kg_m3"], s["cohesion_pa"]
                fill = VG * rho
                line_drag = c * FACE * RS
                packed_drag = line_drag * (1 + s["friction_kinetic"] * N_C)
                then = []
                for dd in (line_drag, packed_drag):
                    held = mill(name, level, 0.020, 0.10, command, duty, amps_h, drag=lambda x: dd)
                    then.append("the rotor stops " if held[0] is None else f"{held[0]:5d} rpm {held[1]:5.1f} A")
                line_then = f"{then[0]};  {packed_drag:5.3f}   {then[1]}"
                dusty = level == "dry"
                plain = heat_times(a, w)
                if dusty:
                    first = (fill / (rate * DUST_SHARE[1] * e_law), fill / (rate * (1 - s["sand_share"]) * e_bound))
                    mu = s["friction_kinetic"]
                    rub = mill(name, level, 0.020, 0.10, command, duty, amps_h, drag=lambda x: spin_drag(fill, x, mu))
                    drag = spin_drag(fill, rub[0] / RPM, mu)
                    dirty = heat_times(rub[1], rub[0] / RPM, drag * rub[0] / RPM, first[1])
                    derived = f"{first[0]:6.0f} / {first[1]:5.1f}   {drag:6.4f}   {rub[0]:5d} rpm {rub[1]:5.1f} A, no bind"
                    with_dirt = f"{f(dirty, 's25')}-{f(dirty, 's5')}  {f(dirty, 'fail')}"
                else:
                    derived = "never: no dust            as it mills, no bind    "
                    with_dirt = "the same"
                print(f"{tag}   {rpm:5d}  {a:5.1f}  {rate * 1e3:5.1f}   |  {line_drag:5.3f}   {line_then}   |  {derived}       "
                      f"|  {f(plain, 's25')}-{f(plain, 's5')}  {f(plain, 'fail')}    {with_dirt}")
    print("  9.2 A crash from 1 m. What a rotor carves and a bell scrapes is the run's; per unit of it:")
    for name in ("dry_crust", "meadow_sod", "dirt_track"):
        s = soil(name)
        fill = VG * s["bulk_density_kg_m3"]
        for grams in (10.0, 100.0):
            m = grams / 1e3
            print(f"    {name:11s} dry, {grams:5.0f} g carved by a rotor: the line puts {min(1.0, m * share20 / fill) * 100:5.1f} % of a fill in its gap; "
                  f"derived {m * DUST_SHARE[1] * e_law / fill * 100:5.3f} % by the law's values, {m * (1 - s['sand_share']) * e_bound / fill * 100:5.2f} % at the bound")
    print("    wet or saturated: none by the air. The line's scrape packs a gap in 0.1-3 s of a turning bell on the ground (section 1);")
    print("    derived, a scrape frees dust as a carve does and its load presses soil in only as section 7 bounds. A rotor that has")
    print("    stopped holds no loose dirt: it starts. A plastic soil rammed in by the crash holds it as section 7's table says.")
    print("  9.3 The drone on its back under throttle (the pilot's case, D-186): rotors turning in the ground from the start, from")
    tw0, ts0, _ = G.heat_run(amps_h, w_h, 1800, dt=0.05)
    print(f"  the hover's temperatures ({tw0:.0f} / {ts0:.0f} °C). The heat is w27-grinding 5.2's; the dirt is beside it:")
    print("    load                                             A     rpm   a coil shorts s (25-5 K)   the motor fails s   the loose dirt's most drag N·m, of the torque left")
    for command, (free, af, t, best, a) in humps.items():
        if command < 0.4:
            continue
        hit = heat_times(a, best / RPM, start=(tw0, ts0))
        d = spin_drag(fill_crust, best / RPM)
        print(f"    the most a grind can ask, command {command:5.3f}       {a:6.1f}  {best:5d}      {f(hit, 's25')}-{f(hit, 's5')}              {f(hit, 'fail')}"
              f"                 {d:6.4f}, {d / t * 100:4.2f} %")
    for level in ("dry", "saturated"):
        for sink, command in ((0.10, duty), (0.30, duty), (0.10, 1.0), (0.30, 1.0)):
            rpm, a, rate, torque = mill("dirt_track", level, 0.020, sink, command, duty, amps_h)
            tag = f"    {level + ' track, 20 mm at':26s} {sink:4.2f} m/s, cmd {command:5.3f}"
            if rpm is None:
                print(f"{tag}   no speed holds it: the rotor stops")
                continue
            hit = heat_times(a, rpm / RPM, start=(tw0, ts0))
            d = spin_drag(VG * soil("dirt_track", level)["bulk_density_kg_m3"], rpm / RPM, soil("dirt_track")["friction_kinetic"]) if level == "dry" else 0.0
            print(f"{tag}   {a:6.1f}  {rpm:5d}      {f(hit, 's25')}-{f(hit, 's5')}              {f(hit, 'fail')}"
                  f"                 {d:6.4f}" + ("" if level == "dry" else " (no dust)"))
    s = soil("dirt_track")
    full = s["cohesion_pa"] * FACE * RS * (1 + s["friction_kinetic"] * N_C)
    print(f"    a bell bearing 22 N on the ground: its scrape, as flown, {k_scrape * 22:.3f} N·m; the gap under that load at most "
          f"{k_wet * 22:.3f} N·m more (wet) or {k_dry * 22:.3f} (dry), while it bears")
    print(f"    the line: each gap packs within a second of its bell or its prop meeting the soil (dirt track, dry: {full:.2f} N·m")
    print("    packed), past every torque above: the rotor stops, the ESC's start cannot turn it, and the motor stays cold")


def slide_speed(depth=0.020, sink=0.10):
    """The slide (m/s) of a disc depth deep along its own plane that cuts what it cuts sinking at sink there (groove_sums' two kerfs)."""
    sx, _, sr, _ = G.groove_sums(depth)
    return sink * sx / sr


def flown_mill(name, level, command, full, seconds, depth=0.020, sink=0.10):
    """A rotor milling on as it is flown (HeatScenarios.Milled): slid at slide_speed at a command, the other three at the hover's, its gap
    clean or full. The balance follows the heat: the copper's rise over 15 °C on the whole chain's resistance, the magnets' reversible
    loss on Kt, the two nodes on that current (backward Euler at 5 ms, the balance every 50 ms), the dirt's drag times ω into the rest;
    and the packs' two pairs sag under the four motors (cell_model.Packs), half a second of hover before the ground. A pass pays its fling
    at the speed it enters with, ω² + E/J for the mean's ω² (its E lost and won back in each third of a turn: w27_grinding.py's fed); under
    4,000 rpm a blade pays along its way, at the speed it has there (w27-pilot-flight 1.9d, w27_grinding.py's SLOW). Returns
    {s: (rpm, A)} at 0, 1 and 10 s, and the time the winding's mean passes the cut-through less 25 K (nan: not in seconds)."""
    duty, _, amps_h, _, _ = G.hover()
    others = 3 * duty * amps_h
    cells, p = G.cells()
    _, _, sr, srr = G.groove_sums(depth)
    slide = slide_speed(depth, sink)
    s = soil(name, level)
    q, rho, mu = s["cohesion_pa"] * N_C, s["bulk_density_kg_m3"], s["friction_kinetic"]
    fill = VG * rho
    rub = (lambda w: spin_drag(fill, w, mu)) if full else (lambda w: 0.0)

    def balance(tw, ts, peak, bus):
        e, r = bus
        kt = G.KT * (1 + IN["magnet_remanence_coefficient_per_k"] * (ts - G.T_AIR + max(0.0, peak - IN["magnet_max_temperature_c"])))
        chain = G.R + G.RW20 * G.ALPHA * (tw - G.T_AIR)

        def net(w):
            d = min(command, G.run_limit(G.FLOWN, w * RPM) / 255)
            v = e - r * others
            for _ in range(30):
                amps = (d * v - kt * w) / chain
                v = e - r * (others + d * max(amps, 0))
            load = q * sr * slide / w + rho * w * srr * slide
            load = (load / (1 - rho * srr * slide * G.PASS / w / G.J_ROTOR) if w >= G.SLOW else load) + rub(w)
            return kt * amps - G.KT * G.I0 - A.k_q(w, 1.0) * w * w - load, amps

        lo, hi = 2500 / RPM, 20000 / RPM          # past the hump, where the balance falls with speed
        for _ in range(40):
            mid = (lo + hi) / 2
            lo, hi = (mid, hi) if net(mid)[0] >= 0 else (lo, mid)
        return lo, net(lo)[1]

    tw = ts = peak = G.T_AIR
    packs = G.CM.Packs(cells, p["series"]["value"], p["parallel"]["value"], p["cell_capacity_ah"]["value"], tw, tw, 1.0)
    lift = G.MASS * 9.80665 / 4
    packs.step(4 * duty * amps_h, lift, 0.5)
    w, a = balance(tw, ts, peak, packs.bus())
    at, dt = {0: (w * RPM, a)}, 0.005
    rwa = G.RW20 * (1 + G.ALPHA * (G.T_AIR - 20))
    for k in range(1, round(seconds / dt) + 1):
        th_w, th_s = tw - G.T_AIR, ts - G.T_AIR
        heat = a * a * dt
        a11, a12 = G.CW + dt * (G.GWS + G.end_turns(w)) - heat * G.RW20 * G.ALPHA, -dt * G.GWS
        a22 = G.CS + dt * (G.GWS + G.ambient(th_s, w, 0.0)[0])
        b1 = G.CW * th_w + heat * rwa
        b2 = G.CS * th_s + (G.KT * G.I0 * w + rub(w) * w) * dt
        det = a11 * a22 - a12 * a12
        tw, ts = G.T_AIR + (b1 * a22 - a12 * b2) / det, G.T_AIR + (a11 * b2 - a12 * b1) / det
        peak = max(peak, ts)
        if k % 10 == 0:
            packs.step(others + command * a, lift, 10 * dt)
            w, a = balance(tw, ts, peak, packs.bus())
        if k in (200, 2000):
            at[k // 200] = (w * RPM, a)
        if tw >= IN["insulation_breakdown_c"] - 25:
            return at, k * dt
    return at, float("nan")


def flown():
    print(f"  9.4 The same mill as it is flown, slid at {slide_speed():.4f} m/s: the current follows the heat and the pack's sag, where 9.1 holds the cold")
    print("  motor's. Its rpm and A after 1 s, and the time a coil shorts at a margin of 25 K, its gap clean and full from the start:")
    duty = G.hover()[0]
    for name, level, command in (("dry_crust", "dry", duty), ("dry_crust", "dry", 1.0), ("dry_crust", "saturated", duty), ("meadow_sod", "dry", duty),
                                 ("dirt_track", "dry", duty), ("dirt_track", "saturated", duty)):
        at, clean = flown_mill(name, level, command, False, 200)
        full = f"{flown_mill(name, level, command, True, 200)[1]:5.1f} s" if level == "dry" else "no dust"
        print(f"    {name:11s} {level:9s} {command:5.3f}   {at[1][0]:5.0f} rpm {at[1][1]:5.1f} A   {clean:5.1f} s   {full}")


# --- 10. the literals ---------------------------------------------------------------------------------------------------------------
def literals(shares, k):
    section("10. The literals for the build units' tests")
    duty, mixer, amps, w_h, v = G.hover()
    k_wet, k_dry, k_scrape, k_roof = k
    p_spoke, mouth = shares[1][3][0], shares[1][3][1]
    print(f"  1.11a: the gap {VG * 1e9:.1f} mm³; the dust's share {DUST_SHARE[1]}; a vent's passage {ROOT_INFLOW[1]} × {p_spoke:.3f} = {ROOT_INFLOW[1] * p_spoke:.3f}; the "
          f"mouth's share {mouth:.3f}; the openings over the disc {AO / A.AREA:.3e}: E = {shares[1][1]:.3e} (with the pumped fines {shares[1][0]:.3e}); so of dry "
          f"soil carved or scraped {DUST_SHARE[1] * shares[1][1]:.3e} enters, of wet or saturated 0")
    for name in ("dry_crust", "meadow_sod", "dirt_track"):
        s = soil(name)
        fill = VG * s["bulk_density_kg_m3"]
        row = ", ".join(f"{spin_drag(fill, rpm / RPM, s['friction_kinetic']):.4f} at {rpm:.0f}" for rpm in (1094, 2030, 5140, w_h * RPM, 11912))
        print(f"    {name:11s}: the loose fill {fill * 1e6:.1f} mg, μ {s['friction_kinetic']}; bridged, its drag N·m at rpm: {row}; the known-wrong (the line) "
              f"{s['cohesion_pa'] * FACE * RS:.3f} at every speed")
    s = soil("dry_crust")
    fill = VG * s["bulk_density_kg_m3"]
    print(f"    10 g of dry crust carved: {10e-3 * DUST_SHARE[1] * shares[1][0] * 1e9:.1f} µg in the gap (the line: "
          f"{10e-3 * line_share(0.5 * ((RADIUS - 0.020) + RADIUS) - RC) * 1e6:.1f} mg at 20 mm); past the fill nothing is kept: "
          f"{fill * 1e6:.1f} mg after any amount")
    scraped = SCRAPE_K * 13.0 * (7768 / RPM) * RC / (s["cohesion_pa"] * N_C) * s["bulk_density_kg_m3"]
    print(f"    a bell bearing 13 N on dry crust at 7768 rpm scrapes {scraped * 1e3:.3f} g/s: {scraped * DUST_SHARE[1] * shares[1][0] * 1e9:.1f} µg/s into the gap")
    print(f"    the heat: the drag times ω into the rest of the motor, {spin_drag(fill, w_h) * w_h:.1f} W at the hover and "
          f"{spin_drag(fill, 11912 / RPM) * 11912 / RPM:.1f} W at 11912 rpm, bridged")
    for sink in (0.07, 0.12):                 # over 4,000 rpm to the end, by passes; and under it from the start, along each blade's way
        clean, full = (flown_mill("dry_crust", "dry", duty, x, 10, sink=sink)[0] for x in (False, True))
        print(f"    a grind with its gap full, dry crust 20 mm deep slid at {slide_speed(sink=sink):.4f} m/s (a sink of {sink} m/s there) at the hover's command {duty:.4f}: clean "
              + ", ".join(f"{clean[k][0]:.0f} rpm {clean[k][1]:.1f} A" for k in (0, 1, 10)) + " cold, after 1 s and after 10 s; the full gap's rub takes "
              + ", ".join(f"{clean[k][0] - full[k][0]:.0f}" for k in (0, 1, 10)) + " rpm of it")
    print(f"  1.11b: a plastic soil's reach into the gap {N_C * GAP / 2 * 1e3:.3f} mm; the load's bound F × {k_wet * 1e3:.3f} mm (wet), "
          f"F × {k_dry * 1e3:.3f} mm (dry); at rest c × {FACE * RS * 1e6:.3f} cm³ in the gap and c × {k_roof * 1e6:.3f} cm³ under the roof")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    print("w27-pilot-flight 1.11, the dirt in a motor's gap: hand numbers (docs/reviews/w27-dirt.md)")
    line()
    geometry()
    throw()
    shares = air()
    starts = grains()
    humps = quiet(G.hump)
    fill = turning(humps)
    k = wet(starts)
    wear(fill)
    outcomes(shares, fill, humps, k)
    flown()
    literals(shares, k)
    return 0


if __name__ == "__main__":
    sys.exit(main())
