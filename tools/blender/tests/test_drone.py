"""generators.drone (p5-drone task 1.3): the prop-tips scenario (DRN-02), every drawn part against the component spec
it reads (DRN-03: drone.json), D-050's layout (the coil beneath on its plate, the bottle on top strapped through
its plate) whichever way the spec places them, both variants, the payload and payout settings, closed solids with
outward normals, LODs, determinism, the palettes against their recipes, and the metadata against schema 1."""
import copy
import csv
import json
import math
from pathlib import Path

import pytest

from generators import drone
from lib import geometry, meta
from lib import params as params_lib

REPO = Path(__file__).resolve().parents[3]
VARIANTS = ("D01_legs_on", "D01_legs_off")
BOTTLE = "D01_bottle"  # the bottle alone, which the player scales to the setup's payload
MM = 0.001
SEAM = drone.SEAM_M


def load(variant):
    return json.loads((REPO / "assets-src" / "drone" / f"{variant}.json").read_text(encoding="utf-8"))


def loaded(variant="D01_legs_on", kg=1.0):
    """A legs variant carrying a bottle of `kg` drawn in (the variants' own params carry none)."""
    return dict(load(variant), payload_kg=kg)


@pytest.fixture(scope="module")
def spec():
    return json.loads((REPO / "assets-src" / "drone" / "drone.json").read_text(encoding="utf-8"))


@pytest.fixture(scope="module")
def built():
    return {v: drone.build(load(v)) for v in VARIANTS}


def layout_parts(params, q=0):
    layout = drone.Layout(drone.load_spec(params), params)
    return layout, drone.part_meshes(params, layout, q)


def bounds(mesh):
    return mesh.bounds()


def volume(mesh):
    """The enclosed volume over the faces, each taken with its stated outward normal (test_solids.volume)."""
    total = 0.0
    for indices, normal, _, _ in mesh.faces:
        pts = [mesh.vertices[i] for i in indices]
        n = [0.0, 0.0, 0.0]
        for a, b in zip(pts, pts[1:] + pts[:1]):
            n[0] += (a[1] - b[1]) * (a[2] + b[2])
            n[1] += (a[2] - b[2]) * (a[0] + b[0])
            n[2] += (a[0] - b[0]) * (a[1] + b[1])
        along = sum(n[a] * normal[a] for a in range(3))
        centroid = [sum(p[a] for p in pts) / len(pts) for a in range(3)]
        total += 0.5 * math.copysign(1.0, along) * sum(centroid[a] * n[a] for a in range(3))
    return total / 3


def d050_spec(spec, tmp_path, legs_off_moves=None):
    """The spec with D-050's layout as the physics engineer will set it (assumed figures for the test): the coil in
    its canister beneath the bottom plate as the spec has them, a 1.5 l bottle fore-aft on the upper plate."""
    s = copy.deepcopy(spec)
    for p in s["parts"]:
        if p["name"] == "payload":
            p["position_m"]["value"] = [0.0, 0.0745, -0.01]
            p["axis"]["value"] = [0, 0, 1]
            p["diameter_m"]["value"] = 0.088
            p["length_m"]["value"] = 0.30
    s["legs_off"]["moved"] = legs_off_moves or {}
    path = tmp_path / "drone_d050.json"
    path.write_text(json.dumps(s), encoding="utf-8")
    return str(path)


# --- params -----------------------------------------------------------------------------------------------------

@pytest.mark.parametrize("variant", VARIANTS + (BOTTLE,))
def test_params_conform(variant):
    assert params_lib.validate(drone, load(variant)) == []


@pytest.mark.parametrize("change, words", [
    (lambda p: p.update(payload_kg=3.5), "outside the spec's setting"),
    (lambda p: p.update(layout="legs_up"), "legs_off or bottle"),
    (lambda p: p["arm"].update(width_m=0.032, mount_width_m=0.028), "narrower"),
    (lambda p: p["bottle"].update(cap_d_m=0.020), "neck, its cap and its body"),
    (lambda p: p["coil"].update(cap_d_m=0.085), "hole, the core, the rear cap"),
    (lambda p: p["canister"].update(bore_d_m=0.019), "bore, its tube, the cone's collar"),
    (lambda p: p["canister"].update(mouth_d_m=0.016), "mouth must flare"),
    (lambda p: p["canister"].update(hanger_front_m=0.2), "hangers (front before rear)"),
    (lambda p: p["coil"].update(hoop_d_m=0.105), "inside the canister's body"),
    (lambda p: p["lod"].update(lod3_switch_m=8.0), "must increase"),
    (lambda p: p["prop"]["planform"].insert(1, p["prop"]["planform"][0]), "must increase inside (0, 1]"),
    (lambda p: p["prop"]["planform"].pop(), "must end at r / R = 1 with a chord of 0"),
    (lambda p: p["prop"]["planform"][5].__setitem__(1, 0.0), "chords must lie within"),
    (lambda p: p["prop"]["planform"][5].__setitem__(3, 0.02), "leading edge ahead of its trailing edge"),
    (lambda p: p["prop"].update(planform=[[0.10, 0.016], [1.0, 0.0]]), "at least three"),
])
def test_check_refuses_inconsistent_params(change, words):
    p = load("D01_legs_on")
    change(p)
    assert any(words in problem for problem in params_lib.validate(drone, p))


def test_check_holds_the_bottle_layout_to_the_specs_part(spec, tmp_path):
    p = dict(load(BOTTLE), payload_kg=0.5)  # the prefab is the spec's part; the player scales it
    assert any("must be its mass_kg" in problem for problem in params_lib.validate(drone, p))
    s = copy.deepcopy(spec)
    s["legs_off"]["moved"] = {"payload": {"value": [0.0, 0.07, 0.0], "label": "assumed"}}
    path = tmp_path / "moved.json"
    path.write_text(json.dumps(s), encoding="utf-8")
    p = dict(load(BOTTLE), spec=str(path))
    assert any("leaves the payload in place" in problem for problem in params_lib.validate(drone, p))


# --- the prop-tips scenario (DRN-02) ------------------------------------------------------------------------------

@pytest.mark.parametrize("variant", VARIANTS)
def test_prop_tips(variant, spec):
    """WHEN the built LOD0 is measured THEN tip to tip is 0.574 +-0.005 m nose-first and 0.706 +-0.005 m on the
    diagonal, each prop's tip at the spec's radius."""
    layout, parts = layout_parts(load(variant))
    spans = drone.prop_spans(parts, layout)
    assert spans["nose_first"] == pytest.approx(0.574, abs=0.005)
    assert spans["diagonal"] == pytest.approx(0.706, abs=0.005)
    R = spec["props"]["diameter_m"]["value"] / 2
    assert spans["radii"] == pytest.approx([R] * 4, abs=1e-5)  # the end's outermost point, and nothing beyond it
    print(f"{variant}: nose-first {spans['nose_first']:.4f} m, diagonal {spans['diagonal']:.4f} m")


def prop_sheet():
    """docs/reviews/prop-root-sheet.md's CSV block, a dict a row: the blade as measured."""
    text = (REPO / "docs" / "reviews" / "prop-root-sheet.md").read_text(encoding="utf-8")
    block = text.split("```csv", 1)[1].split("```", 1)[0]
    return [{k: float(v) for k, v in row.items()} for row in csv.DictReader(block.strip().splitlines())]


@pytest.mark.parametrize("variant", VARIANTS + (BOTTLE,))
def test_the_drawn_props_are_the_blade_sheets(variant, spec):
    """w27-pilot-flight 1.3c and 1.9h-1 (D-174): the drawn props are the sim's blade sheet (drone.json props.blade, what
    the flight's PropView draws and the strikes fly): its blade count, its chord at every station within 0.01 mm and
    its hub, the HQ1050-3's 18 x 9.1 mm; its planform the measured one's every row, both edges with it, plus the end's
    sharp trailing corner; T's tips at rr 11.8 and fl 13.0 deg."""
    p = load(variant)["prop"]
    blade = {k: drone.value(v) for k, v in spec["props"]["blade"].items()}
    assert drone.value(spec["props"]["blades"]) == 3
    for x, c in zip(blade["stations_r_over_r"], blade["chord_m"]):
        assert drone.blade_planform(x, p)[0] == pytest.approx(c, abs=1e-5), x
    assert (p["hub_d_m"], p["hub_h_m"]) == (blade["hub_diameter_m"], blade["hub_thickness_m"]) == (0.018, 0.0091)
    assert (p["rest_deg"]["rr"], p["rest_deg"]["fl"]) == (11.8, 13.0)
    rows = [[row[0] * 127] + [v * 1000 for v in row[1:]] for row in p["planform"]]
    corner = rows.pop(-2)  # the sheet's outline: 126.7 mm out, 2.7 behind the line
    assert (corner[0], corner[3]) == pytest.approx((126.7, -2.7), abs=1e-3)
    sheet = [[row[k] for k in ("r_mm", "chord_mm", "le_mm", "te_mm")] for row in prop_sheet()]
    assert len(rows) == len(sheet) == 36
    for row, want in zip(rows, sheet):
        assert row == pytest.approx(want, abs=1e-3)


@pytest.mark.parametrize("spin", [1.0, -1.0])
def test_the_drawn_blade_is_the_measured_one_section_by_section(spin, spec):
    """The mesh itself, both hands, against drone.json's thickness and angle and prop-root-sheet.md's edges: at every
    row the chord within 0.01 mm of the planform's, both edges seen from above within 0.15 mm of where the photos put
    them, the leading edge ahead and the chord line at the spec's angle, the greatest thickness the spec's; the root's
    top level with the hub's just outside its rim, its inner end hidden in the hub; a blunt end, its last section over 4 mm wide
    0.3 mm short of the outermost point."""
    p = load("D01_legs_on")["prop"]
    blade = {k: drone.value(v) for k, v in spec["props"]["blade"].items()}
    m, R = drone.Mesh(), 0.127
    drone._blade(m, 0, (0.0, 0.0, 0.0), R, 0.0, spin, p, blade)  # along +x: a cw (+1) spin moves it towards -z
    sections = {}
    for x, y, z in m.vertices:
        sections.setdefault(round(x * 1000, 2), set()).add((-spin * z, y))
    root, end = min(sections), max(sections)
    assert max(math.hypot(root / 1000, ahead) for ahead, _ in sections[root]) < p["hub_d_m"] / 2
    assert max(y for _, y in sections[root]) < p["hub_h_m"] / 2
    assert end == 127.0 and len(sections[end]) == 1  # the outermost point
    checked = 0
    for row in prop_sheet()[:-1]:
        x = row["r_mm"] / 127
        c, _, _ = drone.blade_planform(x, p)
        t, angle = drone.blade_sheet(x, blade)
        section = sections[round(row["r_mm"], 2)]
        cd, nn = (math.cos(angle), math.sin(angle)), (-math.sin(angle), math.cos(angle))
        along = [a * cd[0] + y * cd[1] for a, y in section]
        assert max(along) - min(along) == pytest.approx(c, abs=1e-5), row["r_mm"]
        nose = max(section, key=lambda v: v[0] * cd[0] + v[1] * cd[1])
        tail = [v for v in section if v[0] * cd[0] + v[1] * cd[1] < min(along) + 1e-9]
        assert len(tail) == 2  # the trailing edge's own thickness
        te = [sum(v[k] for v in tail) / 2 for k in range(2)]
        assert (nose[0] * 1000, te[0] * 1000) == pytest.approx((row["le_mm"], row["te_mm"]), abs=0.15), row["r_mm"]
        assert math.atan2(nose[1] - te[1], nose[0] - te[0]) == pytest.approx(angle, abs=1e-4)
        assert math.degrees(angle) == pytest.approx(row["pitch_deg"], abs=0.5), row["r_mm"]
        at_30 = [v[0] * nn[0] + v[1] * nn[1] for v in section
                 if abs(max(along) - (v[0] * cd[0] + v[1] * cd[1]) - 0.3 * c) < 1e-6]
        assert len(at_30) == 2 and max(at_30) - min(at_30) == pytest.approx(t, rel=1e-3), row["r_mm"]
        checked += 1
    assert checked == 35
    last = [a for a, _ in sections[126.7]]
    assert max(last) - min(last) > 0.004
    assert max(y for _, y in sections[10.0]) == pytest.approx(p["hub_h_m"] / 2, abs=2e-4)
    assert volume(m) > 0 and m.triangles() < 700


def test_three_blades_at_120_deg_their_tips_at_the_rest_angles(spec):
    """Each prop's tips (its farthest points, at R) lie 120 deg apart at its rest angle, less where the end's outermost
    point stands behind the radial line (1 mm, 0.45 deg)."""
    params = load("D01_legs_on")
    layout, parts = layout_parts(params)
    R, end = layout.prop_d / 2, params["prop"]["planform"][-1]
    for i, corner in enumerate(drone.CORNERS):
        hub = layout.hubs[i]
        tips = sorted(math.degrees(math.atan2(v[2] - hub[2], v[0] - hub[0])) % 360
                      for v in parts[f"prop_{corner}"].vertices
                      if abs(math.hypot(v[0] - hub[0], v[2] - hub[2]) - R) < 1e-5)
        assert len(tips) == 3, corner
        rest = params["prop"]["rest_deg"][corner] - math.degrees(layout.spins[i] * math.atan2(end[2], R))
        for k, tip in enumerate(sorted((rest + 120 * k) % 360 for k in range(3))):
            assert tips[k] == pytest.approx(tip, abs=1e-6), corner


@pytest.mark.parametrize("q, off", [(0, 1e-9), (1, 0.0007), (2, 0.0021)])
def test_each_lods_blade_keeps_the_planform(q, off):
    """What a LOD's fewer sections cut off the blade's edges, against the rows' own lines."""
    p = load("D01_legs_on")["prop"]
    stations = [drone.ROOT_AT * p["hub_d_m"] / 0.254, *drone.blade_stations(q, p), 1.0]
    worst = 0.0
    for a, b in zip(stations, stations[1:]):
        ends = drone.blade_planform(a, p), drone.blade_planform(b, p)
        for f in (k / 50 for k in range(51)):
            want = drone.blade_planform(min(a + f * (b - a), 1.0), p)
            worst = max(worst, *(abs(ends[0][k] + f * (ends[1][k] - ends[0][k]) - want[k]) for k in (1, 2)))
    assert worst < off


# --- the parts against the spec (DRN-03) ---------------------------------------------------------------------------

def part(spec, name):
    p = next(p for p in spec["parts"] if p["name"] == name)
    return {k: drone.value(v) for k, v in p.items()}


@pytest.mark.parametrize("variant", VARIANTS)
def test_motors_legs_and_packs_are_their_parts(variant, spec):
    layout, parts = layout_parts(load(variant))
    for corner in drone.CORNERS:
        mo = part(spec, f"motor_{corner}")
        (x, y, z), r, L = mo["position_m"], mo["diameter_m"] / 2, mo["length_m"]
        lo, hi = bounds(parts[f"motor_{corner}"])
        assert lo == pytest.approx((x - r, y - L / 2, z - r), abs=MM) and hi == pytest.approx((x + r, y + L / 2, z + r), abs=MM)
        if layout.has(f"leg_{corner}"):  # its tube drawn in two, the stub and the leg (p7g-legs 1.5)
            leg = part(spec, f"leg_{corner}")
            (x, y, z), r, L = leg["position_m"], leg["diameter_m"] / 2, leg["length_m"]
            lo, hi = bounds(geometry.merged([parts[f"stub_{corner}"], parts[f"leg_{corner}"]]))
            assert lo == pytest.approx((x - r, y - L / 2, z - r), abs=MM)
            assert hi == pytest.approx((x + r, y + L / 2, z + r), abs=MM)
    for side in ("left", "right"):
        pk = part(spec, f"pack_{side}")
        lo, hi = drone.box_extent(pk)
        assert bounds(parts[f"pack_{side}"]) == (pytest.approx(lo, abs=1e-9), pytest.approx(hi, abs=1e-9))


def test_four_separate_legs_each_end_in_their_own_tip(spec, built):
    """w17-four-legs 1.2 (D-117: 'in life it is simply four legs'): no skid, T-joint or skid capsule is left in the spec
    or the drawing; each leg's tube runs down to its own tip, the tube's open cut end, which stands on level ground
    where photo W stands it (1.5: y -0.234); one support a corner sits on that tip (a sphere of the tube's radius, its
    lowest point the tip), and the leg's capsule ends there; the legs-off build drops the legs with their sockets (1.5:
    the stand's posts stand where the sockets sit); the free length runs from the clamp's bottom to the tip. Model
    103's file stays beside it, its skids and T-joints whole, for the kept audits."""
    names = {p["name"] for p in spec["parts"]}
    assert not {n for n in names if n.startswith(("skid_", "tjoint_"))}
    assert "tjoint" not in spec["legs"]
    assert spec["legs_off"]["removed"] == [f"{k}_{c}" for k in ("leg", "clamp") for c in drone.CORNERS]
    shapes = spec["contacts"]["shapes"]
    assert not [s for s in shapes if s["role"] == "skid"]
    supports = [s for s in shapes if s["role"] == "support"]
    assert [(s["name"], s["part"], s["corner"]) for s in supports] == \
        [(f"support_{c}", f"leg_{c}", c) for c in drone.CORNERS]  # one a corner, in the sim's order
    params = load("D01_legs_on")
    layout = drone.Layout(drone.load_spec(params), params)
    foot_r = spec["legs"]["foot_radius_m"]["value"]
    for c, s in zip(drone.CORNERS, supports):
        leg = part(spec, f"leg_{c}")
        (x, y, z), r, L = leg["position_m"], leg["diameter_m"] / 2, leg["length_m"]
        tip = drone.leg_tip(layout, c)
        assert tip == pytest.approx((x, y - L / 2, z), abs=1e-12) and tip[1] == pytest.approx(-0.234, abs=1e-12)
        assert s["radius_m"]["value"] == foot_r == r  # the tip is the tube's own end
        assert s["a_m"]["value"] == pytest.approx([x, tip[1] + r, z], abs=1e-12)  # its lowest point the tip
        capsule = next(t for t in shapes if t["name"] == f"leg_{c}")
        assert capsule["b_m"]["value"] == pytest.approx(s["a_m"]["value"], abs=1e-12)  # the capsule ends at the tip
        clamp = part(spec, f"clamp_{c}")
        free = clamp["position_m"][1] - clamp["size_m"][1] / 2 - tip[1]
        assert spec["legs"]["tube"]["free_length_m"]["value"] == pytest.approx(free, abs=1e-12)
    b = built["D01_legs_on"]
    for q in range(4):
        mesh = {r["kind"]: r["mesh"] for r in b["readable"] if r["lod"] == q}
        assert not [k for k in mesh if k.startswith(("skid_", "tjoint_"))]
        lowest = min(v[1] for m in [b["lods"][q]] + list(mesh.values()) for v in m.vertices)
        assert lowest == pytest.approx(-0.234, abs=1e-12)  # nothing drawn below the tips
        for c in drone.CORNERS:
            x, ty, z = drone.leg_tip(layout, c)
            r = part(spec, f"leg_{c}")["diameter_m"] / 2
            ring = [v for v in mesh[f"leg_{c}"].vertices if abs(v[1] - ty) < 1e-12]
            radii = sorted({round(math.hypot(v[0] - x, v[2] - z), 9) for v in ring})
            # open at LOD0 and 1, the tube's 1 mm ring round its bore, which runs BORE_M up; a closed polygon further out
            assert radii == ([round(r - 0.001, 9), round(r, 9)] if q <= 1 else [round(r, 9)]), f"LOD{q} {c}"
            if q <= 1:
                assert any(abs(v[1] - (ty + drone.BORE_M)) < 1e-12 for v in mesh[f"leg_{c}"].vertices)
    fixture = json.loads((REPO / "assets-src" / "drone" / "drone_skids.json").read_text(encoding="utf-8"))
    kept = {p["name"] for p in fixture["parts"]}
    assert {"skid_right", "skid_left"} | {f"tjoint_{c}" for c in drone.CORNERS} <= kept and "tjoint" in fixture["legs"]
    assert len([s for s in fixture["contacts"]["shapes"] if s["role"] == "skid"]) == 4


def test_the_legs_are_photo_ws(spec):
    """w17-four-legs 1.5 (D-119; the spec's 'The legs are the photo's'): each leg stands on its arm's diagonal at photo
    W's 0.86-0.92 of the hub's distance, its tip 1.15-1.22 hub distances below the props' plane, its tube 5.9-6.9 mm
    across (W's readings with their errors, at the frame's scale), vertical, the four alike."""
    hub = math.hypot(part(spec, "motor_rr")["position_m"][0], part(spec, "motor_rr")["position_m"][2])
    plane = drone.value(spec["motors"][0]["position_m"])[1]
    legs = [part(spec, f"leg_{c}") for c in drone.CORNERS]
    for leg in legs:
        x, y, z = leg["position_m"]
        assert abs(abs(x) - abs(z)) < 1e-12 and 0.86 <= math.hypot(x, z) / hub <= 0.92
        assert 1.15 <= (plane - (y - leg["length_m"] / 2)) / hub <= 1.22
        assert 0.0059 <= leg["diameter_m"] <= 0.0069 and leg["axis"] == [0, 1, 0]
    assert len({(leg["diameter_m"], leg["length_m"], leg["position_m"][1]) for leg in legs}) == 1


def test_clamps_follow_their_parts(spec):
    params = load("D01_legs_on")
    layout, parts = layout_parts(params)
    for corner in drone.CORNERS:
        clamp = part(spec, f"clamp_{corner}")
        clo, chi = bounds(parts[f"clamp_{corner}"])
        centre = [(clo[a] + chi[a]) / 2 for a in (0, 2)]
        assert centre == pytest.approx([clamp["position_m"][0], clamp["position_m"][2]], abs=MM)
        bottom, top = drone.clamp_span(params, layout, corner)
        assert chi[1] >= top - 1e-9 and top == pytest.approx(drone.plate_heights(params, layout)[0][1])
        assert bottom >= drone.box_extent(clamp)[0][1] - 1e-9


@pytest.mark.parametrize("variant", VARIANTS)
def test_arms_and_plates(variant, spec):
    params = load(variant)
    layout, parts = layout_parts(params)
    t = params["arm"]["thickness_m"]
    for i, corner in enumerate(drone.CORNERS):
        arm = part(spec, f"arm_{corner}")
        d, r_in, y = drone._arm_axis(arm)
        hub = spec["motors"][i]["position_m"]["value"]
        r_m = math.hypot(hub[0], hub[2])
        along = [v[0] * d[0] + v[2] * d[2] for v in parts[f"arm_{corner}"].vertices]
        assert min(along) == pytest.approx(math.hypot(arm["position_m"][0], arm["position_m"][2]) - arm["length_m"] / 2,
                                           abs=1e-9)
        assert max(along) == pytest.approx(r_m + params["arm"]["mount_width_m"] / 2, abs=MM)
        lo, hi = bounds(parts[f"arm_{corner}"])
        assert (lo[1], hi[1]) == pytest.approx((y - t / 2, y + t / 2), abs=1e-9)
    pl = part(spec, "plates")
    lo, hi = bounds(parts["plates"])
    (cx, _, cz), (sx, sy, sz) = pl["position_m"], pl["size_m"]
    assert (lo[0], lo[2], hi[0], hi[2]) == pytest.approx((cx - sx / 2, cz - sz / 2, cx + sx / 2, cz + sz / 2), abs=1e-9)
    assert hi[1] - lo[1] == pytest.approx(sy, abs=1e-9)  # the frame's 34 mm
    assert lo[1] == pytest.approx(-t / 2 - params["plates"]["bottom_m"])  # the bottom plate under the arms


@pytest.mark.parametrize("variant", VARIANTS)
def test_coil_is_its_part_end_to_end(variant, spec):
    params = load(variant)
    layout, parts = layout_parts(params)
    coil = layout.part("coil")
    f, d = drone.mount_frame(params, layout, "coil")
    c = coil["position_m"]
    local = [((v[0] - c[0]) * f.u[0] + (v[1] - c[1]) * f.u[1] + (v[2] - c[2]) * f.u[2],
              (v[0] - c[0]) * f.v[0] + (v[1] - c[1]) * f.v[1] + (v[2] - c[2]) * f.v[2],
              (v[0] - c[0]) * f.w[0] + (v[1] - c[1]) * f.w[1] + (v[2] - c[2]) * f.w[2]) for v in parts["coil"].vertices]
    assert min(p[2] for p in local) == pytest.approx(-coil["length_m"] / 2, abs=1e-9)
    assert max(p[2] for p in local) == pytest.approx(coil["length_m"] / 2, abs=1e-9)
    assert max(math.hypot(p[0], p[1]) for p in local) == pytest.approx(params["coil"]["hoop_d_m"] / 2, abs=1e-9)
    rp, _ = drone.coil_radii(params, layout)
    assert rp == pytest.approx(coil["diameter_m"] / 2)  # the full pack is the part's diameter
    can = layout.part("canister")  # the spool and its pack inside the canister's body
    fc, _ = drone.mount_frame(params, layout, "canister")
    for v in parts["coil"].vertices + parts["coil_pack"].vertices:
        d = [v[a] - can["position_m"][a] for a in range(3)]
        along = sum(d[a] * fc.w[a] for a in range(3))
        assert abs(along) < can["length_m"] / 2
        assert math.sqrt(max(0.0, sum(x * x for x in d) - along * along)) < can["diameter_m"] / 2


def _local(f, c, vertices):
    return [tuple(sum((v[a] - c[a]) * axis[a] for a in range(3)) for axis in (f.u, f.v, f.w)) for v in vertices]


def _capsule_bounds(shapes):
    lo, hi = [math.inf] * 3, [-math.inf] * 3
    for s in shapes:
        ends = [s["a_m"]["value"]] + ([s["b_m"]["value"]] if "b_m" in s else [])
        r = s["radius_m"]["value"]
        for a in range(3):
            lo[a] = min(lo[a], min(e[a] for e in ends) - r)
            hi[a] = max(hi[a], max(e[a] for e in ends) + r)
    return lo, hi


@pytest.mark.parametrize("variant", VARIANTS)
def test_canister_is_its_part_and_its_nozzle_the_lines_exit(variant, spec, built):
    """The class's canister (docs/reference-notes/spool-exit-and-rear.md): the part's body end to end and its
    diameter, a clear shell of canister.wall_m hollow round the coil (D-086), the cone aft of it on its axis and the
    nozzle bent 20.5 deg further down at the collar, so the line leaves its tip 27.5 deg down (D-086's 25-30 deg); hung
    as photo W shows it (D-148, w24-flight-fixes 1.2): its axis 7 deg rear-down and its lowest point 65 +- 14 mm over
    the legs' tips (51-79 mm); the nozzle's tip the metadata's port and the flight's nozzle capsule's end, inside the
    class's measured band: 0.03-0.08 m aft of the rear motors' axis, 0.12-0.20 m below the arm plane; the hangers up to
    the bottom plate, the body clear of the packs, the flight's canister contacts round the drawn canister."""
    params = load(variant)
    layout, parts = layout_parts(params)
    can, k = layout.part("canister"), params["canister"]
    f, _ = drone.mount_frame(params, layout, "canister")
    assert abs(sum(f.v[a] * f.w[a] for a in range(3))) < 1e-12 and f.v[1] < 0  # down, square to the tilted axis
    fn, (zt, zb, zs) = drone.nozzle_frame(params, layout)
    zt0, zn, zr, zf = drone.canister_stations(params, layout)
    assert fn.origin == pytest.approx(f.at(0, 0, zn), abs=1e-12) and fn.u == pytest.approx(f.u, abs=1e-12)
    assert math.degrees(math.acos(sum(fn.w[a] * f.w[a] for a in range(3)))) == pytest.approx(20.5, abs=1e-9)
    assert math.degrees(math.asin(f.w[1])) == pytest.approx(7.0, abs=1e-6)  # W's lie, rear-down
    R, t = can["diameter_m"] / 2, k["wall_m"]
    body = _local(f, can["position_m"], parts["canister"].vertices)
    nozzle = _local(fn, fn.origin, parts["canister"].vertices)
    picked = [i for i, (n, b) in enumerate(zip(nozzle, body))  # aft of the collar: the nozzle alone
              if b[2] < zn - 1e-9 or n[2] < zb + 1e-9 and math.hypot(n[0], n[1]) <= k["mouth_d_m"] / 2 + 1e-9]
    on_nozzle = [nozzle[i] for i in picked]
    assert min(n[2] for n in on_nozzle) == pytest.approx(zt, abs=1e-12) == -k["nozzle_m"]
    assert max(math.hypot(n[0], n[1]) for n in on_nozzle) == pytest.approx(k["mouth_d_m"] / 2, abs=1e-9)
    assert min(r for r in (math.hypot(n[0], n[1]) for n in on_nozzle) if r > 1e-9) == pytest.approx(
        k["bore_d_m"] / 2, abs=1e-9)  # an open bore
    rest = [b for i, b in enumerate(body) if i not in set(picked)]  # the cone and the shell
    assert max(b[2] for b in rest) == pytest.approx(can["length_m"] / 2, abs=1e-9)
    assert min(b[2] for b in rest) == pytest.approx(zn, abs=1e-9) and zt0 == zn - k["nozzle_m"]
    assert max(math.hypot(b[0], b[1]) for b in rest) == pytest.approx(R, abs=1e-9)
    # hollow: the shell's inner wall at R - t and its inner lid t behind the front face, nothing else inside the body
    inside = [b for b in rest if zr + 1e-9 < b[2] < zf - 1e-9 and math.hypot(b[0], b[1]) < R - SEAM - 1e-9]
    assert inside and all(math.hypot(b[0], b[1]) == pytest.approx(R - t, abs=1e-9) or
                          b[2] == pytest.approx(zf - t, abs=1e-9) for b in inside)
    shell = {slot for indices, _, _, slot in parts["canister"].faces if any(body[i][2] > zr + 1e-6 for i in indices)}
    assert shell == {"shell"}  # the body, its lid and seam all the clear shell

    tip, out = drone.fiber_exit(params, layout)
    assert built[variant]["ports"] == [{"id": drone.EXIT, "position": list(tip), "direction": list(out),
                                        "max_diameter_m": k["bore_d_m"]}]
    rear = min(h[2] for h in layout.hubs)
    assert 0.03 <= rear - tip[2] <= 0.08 and 0.12 <= -tip[1] <= 0.20
    assert out[0] == 0.0 and out[2] < 0 and math.degrees(math.asin(-out[1])) == pytest.approx(27.5, abs=1e-9)
    assert tip == pytest.approx((0, -0.156953, -0.237288), abs=1e-6)  # drone.json's nozzle tip on W's hang (w24 1.2)
    # model 74's exit direction, kept: the chord of drone.json's coil_nozzle (its ends to 1e-6 m over 0.057 m: 2e-6 off 27.5)
    assert out == pytest.approx((0, -0.4617504, -0.8870099), abs=3e-6)
    if variant == "D01_legs_on":  # W's clearance: the canister's lowest drawn point over the legs' tips (y -0.234)
        lowest = min(v[1] for name in ("canister", "canister_mount", "coil") for v in parts[name].vertices)
        assert 0.051 <= lowest + 0.234 <= 0.079 and lowest + 0.234 == pytest.approx(0.065, abs=0.0005)

    shapes = {s["name"]: s for s in spec["contacts"]["shapes"]}
    flight = [shapes[n] for n in ("coil", "coil_aft", "coil_fore", "coil_cone", "coil_nozzle")]
    assert all(s["part"] == "canister" for s in flight)
    a, b, r = (shapes["coil_nozzle"][n]["value"] for n in ("a_m", "b_m", "radius_m"))
    chord = [a[i] - b[i] for i in range(3)]
    end = [a[i] + chord[i] / math.dist(a, b) * r for i in range(3)]
    assert end == pytest.approx(list(tip), abs=2e-6) and r == pytest.approx(k["mouth_d_m"] / 2)
    a, b, r = (shapes["coil"][n]["value"] for n in ("a_m", "b_m", "radius_m"))
    assert math.dist(a, b) + 2 * r == pytest.approx(can["length_m"], abs=2e-6) and r == can["diameter_m"] / 2
    assert [(a[i] + b[i]) / 2 for i in range(3)] == pytest.approx(can["position_m"], abs=2e-6)
    lo, hi = bounds(parts["canister"])  # the flight's shapes round the drawn canister: the body's flat ends' rims
    clo, chi = _capsule_bounds(flight)  # lie R(sqrt 2 - 1) = 21 mm inside the capsule, AST-05's 5 cm
    assert all(abs(clo[i] - lo[i]) < 0.022 and abs(chi[i] - hi[i]) < 0.022 for i in range(3)), (clo, lo, chi, hi)

    bottom, _, _ = drone.plate_heights(params, layout)
    assert bounds(parts["canister_mount"])[1][1] == pytest.approx(bottom[0], abs=1e-9)  # the hangers on the plate
    for side in ("left", "right"):  # under the packs and their straps
        plo, phi = drone.box_extent(layout.part(f"pack_{side}"))
        inside = [v for v in parts["canister"].vertices
                  if all(plo[i] - drone.STRAP_T_M < v[i] < phi[i] + drone.STRAP_T_M for i in range(3))]
        assert inside == [], side
    gallery = [s for s in drone._canister_shapes(params, layout) if s["shape"] == "cylinder"]
    glo = [min(s["center"][i] - s["height"] / 2 * abs(_axis(s)[i])
               - s["radius"] * math.sqrt(max(0.0, 1 - _axis(s)[i] ** 2)) for s in gallery) for i in range(3)]
    ghi = [max(s["center"][i] + s["height"] / 2 * abs(_axis(s)[i])
               + s["radius"] * math.sqrt(max(0.0, 1 - _axis(s)[i] ** 2)) for s in gallery) for i in range(3)]
    assert glo == pytest.approx(lo, abs=0.002) and ghi == pytest.approx(hi, abs=0.002)  # the noclip's, mm-close


def _axis(shape):
    """A collision cylinder's axis: local +Y turned by its quaternion."""
    x, y, z, w = shape["rotation"]
    return (2 * (x * y - w * z), 1 - 2 * (x * x + z * z), 2 * (y * z + w * x))


@pytest.mark.parametrize("variant", VARIANTS)
def test_the_coil_pack_is_its_own_readable_mesh_holding_what_the_payout_moves(variant, built):
    """p7d-tether 1.14: the player's CoilPack moves every vertex on the pack's outer surface (within the ribs' depth
    under the full pack's radius, between its rear face and the hoop: CoilShape.D01's band, its 0.1 mm tolerance) as
    the line pays out, and only the metadata's readable parts are imported readable. So each LOD's pack is its own
    mesh, <variant>_LOD<n>_coil_pack, holding every such vertex, all but its two rims, and the LOD itself none."""
    params = load(variant)
    layout = drone.Layout(drone.load_spec(params), params)
    f, _ = drone.mount_frame(params, layout, "coil")
    c = layout.part("coil")["position_m"]
    rp, (_, z1, z2, _) = drone.coil_radii(params, layout)
    tol, rib = 1e-4, params["coil"]["rib_depth_m"]

    def on_pack(v):
        d = [v[a] - c[a] for a in range(3)]
        z = sum(d[a] * f.w[a] for a in range(3))
        r = math.hypot(sum(d[a] * f.u[a] for a in range(3)), sum(d[a] * f.v[a] for a in range(3)))
        return z1 - tol <= z <= z2 + tol and rp - rib - tol <= r <= rp + tol

    b = built[variant]
    packs = [r for r in b["readable"] if r["kind"] == "coil_pack"]  # beside the legs' parts on legs-on
    assert [r["lod"] for r in packs] == list(range(4))
    for q, (lod, readable) in enumerate(zip(b["lods"], packs)):
        pack = readable["mesh"]
        others = [r["mesh"] for r in b["readable"] if r["lod"] == q and r["kind"] != "coil_pack"]
        assert not any(on_pack(v) for m in [lod] + others for v in m.vertices), \
            f"LOD{q}: a vertex the payout moves outside the pack"
        assert sum(on_pack(v) for v in pack.vertices) == len(pack.vertices) - 2 * drone.COIL_SEGMENTS[q], f"LOD{q}"
        assert set(pack.slots()) == {"plastic"}
    data = meta.assemble("D01", variant, "drone", params, b, {s: f"drone_{s}" for s in drone.PALETTES})
    assert [r["name"] for r in data["readable"] if r["kind"] == "coil_pack"] == \
        [f"{variant}_LOD{q}_coil_pack" for q in range(4)]


def test_each_legs_parts_are_their_own_readable_meshes_cut_where_the_sim_cuts(spec, built):
    """p7g-legs 1.5: the player draws each leg from PoseFrame (turned by its set about its clamp's edge, a stub when
    broken, gone when detached, the pieces it dropped), so on legs-on each corner's parts are their own readable
    meshes per LOD, <variant>_LOD<n>_<kind>_<corner> in the sim's corner order, and the body draws none of them: the
    stub in the clamp above the clamp part's underside (DroneSpec.BuildLegDamage's Clamp) and the leg below it down to
    its tip (w17-four-legs 1.2: no T-joint or skid half any more); all in asset space."""
    params = load("D01_legs_on")
    layout = drone.Layout(drone.load_spec(params), params)
    b = built["D01_legs_on"]
    assert spec["legs"]["parts"] == [f"leg_{c}" for c in drone.CORNERS]  # the sim's corner order, rear right first
    kinds = [(q, f"{k}_{c}") for q in range(4) for c in drone.CORNERS for k in ("stub", "leg")]
    assert [(r["lod"], r["kind"]) for r in b["readable"] if r["kind"] != "coil_pack"] == kinds
    data = meta.assemble("D01", "D01_legs_on", "drone", params, b, {s: f"drone_{s}" for s in drone.PALETTES})
    assert [r["name"] for r in data["readable"] if r["kind"] != "coil_pack"] == \
        [f"D01_legs_on_LOD{q}_{k}" for q, k in kinds]
    assert not [r for r in built["D01_legs_off"]["readable"] if r["kind"] != "coil_pack"]
    for q in range(4):
        mesh = {r["kind"]: r["mesh"] for r in b["readable"] if r["lod"] == q}
        body = b["lods"][q].vertices
        for c in drone.CORNERS:
            leg, clamp = part(spec, f"leg_{c}"), part(spec, f"clamp_{c}")
            (x, y, z), r, L = leg["position_m"], leg["diameter_m"] / 2, leg["length_m"]
            edge = clamp["position_m"][1] - clamp["size_m"][1] / 2
            assert drone.clamp_edge(layout, c) == pytest.approx((x, edge, z), abs=1e-12)
            for kind, (bottom, top) in (("stub", (edge, y + L / 2)), ("leg", (y - L / 2, edge))):
                lo, hi = bounds(mesh[f"{kind}_{c}"])  # the tube's polygon across, exactly its span along
                assert (lo[1], hi[1]) == pytest.approx((bottom, top), abs=1e-12), f"LOD{q} {kind}_{c}"
                assert (lo[0], lo[2], hi[0], hi[2]) == pytest.approx((x - r, z - r, x + r, z + r),
                                                                     abs=r * (1 - math.cos(math.pi / 4)) + 1e-9)
            assert not any(abs(v[1] - edge) < 1e-9 and math.hypot(v[0] - x, v[2] - z) < r - 1e-6
                           for v in mesh[f"stub_{c}"].vertices), "the stub is open at the edge"
            assert not any(math.hypot(v[0] - x, v[2] - z) < r - 1e-6 and v[1] < edge - 1e-9 for v in body), \
                f"LOD{q}: the body draws {c}'s leg"


def test_payout_shrinks_the_pack_to_the_core():
    params = load("D01_legs_on")
    layout = drone.Layout(drone.load_spec(params), params)
    for payout, expected in ((0.0, layout.part("coil")["diameter_m"] / 2), (1.0, params["coil"]["core_d_m"] / 2)):
        p = dict(params, payout=payout)
        assert drone.coil_radii(p, layout)[0] == pytest.approx(expected)
    half = drone.coil_radii(dict(params, payout=0.5), layout)[0]
    R, rc = layout.part("coil")["diameter_m"] / 2, params["coil"]["core_d_m"] / 2
    assert half * half - rc * rc == pytest.approx((R * R - rc * rc) / 2)  # the wound volume halves


@pytest.mark.parametrize("variant", VARIANTS)
@pytest.mark.parametrize("kg", [0.1, 0.5, 1.0, 1.5, 2.0])
def test_bottle_holds_its_water(variant, kg):
    """D-050: a plain PET bottle sized by its water. The mass build's part is the water as a solid cylinder (about
    1000 kg/m3), scaled by the cube root of the mass; the drawn bottle is that part's diameter, centred on it, and
    holds its volume below the cap, so its water follows the setup's mass."""
    params = loaded(variant, kg)
    layout, parts = layout_parts(params)
    pay = layout.scaled_payload()
    f, _ = drone.mount_frame(params, layout, "payload")
    c = pay["position_m"]
    local = [tuple(sum((v[a] - c[a]) * axis[a] for a in range(3)) for axis in (f.u, f.v, f.w))
             for v in parts["bottle"].vertices]
    s, length = layout.payload_scale, drone.bottle_length(params, layout) * layout.payload_scale
    assert min(p[2] for p in local) == pytest.approx(-length / 2, abs=1e-9)
    assert max(p[2] for p in local) == pytest.approx(length / 2, abs=1e-9)
    assert max(math.hypot(p[0], p[1]) for p in local) == pytest.approx(pay["diameter_m"] / 2, abs=1e-9)
    water = math.pi * (pay["diameter_m"] / 2) ** 2 * pay["length_m"]
    file_part = layout.part("payload")
    profile = drone._profile_points(params, file_part["diameter_m"] / 2, length / s, 0, ring=False)
    assert s ** 3 * drone.water_volume(profile[:-4]) == pytest.approx(water, rel=1e-9)  # base to the cap's foot
    assert water == pytest.approx(kg / 1000.0, rel=0.01)  # about 1 l a kilogram (the spec's part)
    assert volume(parts["bottle"]) == pytest.approx(water, rel=0.02)  # its 32-gon, with the cap and ring
    capsule = next(sh for sh in drone.load_spec(params)["contacts"]["shapes"] if sh["name"] == "payload")
    reach = math.dist(capsule["a_m"]["value"], capsule["b_m"]["value"]) + 2 * capsule["radius_m"]["value"]
    assert length == pytest.approx(reach * s, abs=0.005 * s)  # the flight's capsule end to end, 0.26 m at 1 kg


def test_d050_layout_hangs_the_coil_and_straps_the_bottle_on_top(spec, tmp_path):
    """D-050: the coil beneath, mounted on the bottom plate's underside; the bottle on the upper plate, its straps
    passing under that plate; the upper plate's top left clear for it."""
    for variant in VARIANTS:
        params = dict(loaded(variant), spec=d050_spec(spec, tmp_path))
        layout, parts = layout_parts(params)
        bottom, top, upper = drone.plate_heights(params, layout)
        f, d = drone.mount_frame(params, layout, "canister")
        assert f.v[1] < 0 and abs(sum(f.v[a] * f.w[a] for a in range(3))) < 1e-12
        assert bounds(parts["canister_mount"])[1][1] == pytest.approx(bottom[0], abs=1e-9)
        assert bounds(parts["canister"])[1][1] < bottom[0] and bounds(parts["coil"])[1][1] < bottom[0]
        fb, db = drone.mount_frame(params, layout, "payload")
        assert fb.v == (0.0, 1.0, 0.0) and bounds(parts["bottle"])[0][1] > upper[1]
        assert bounds(parts["bottle_straps"])[0][1] == pytest.approx(upper[0] - drone.STRAP_T_M, abs=1e-6)
        clutter = [v for v in parts["electronics"].vertices if v[1] > upper[1] + 1e-9]
        assert clutter == []  # nothing of the electronics on the upper plate's top
        plate = layout.part("plates")
        for station in drone.bottle_strap_stations(params, layout):
            z = fb.at(0, 0, station)[2]
            assert abs(z - plate["position_m"][2]) < plate["size_m"][2] / 2  # the straps pass through the plate
        built = drone.build(params)
        assert meta.validate(meta.assemble("D01", variant, "drone", params, built,
                                           {s: f"drone_{s}" for s in drone.PALETTES}),
                             meta.load_physics_materials(REPO)) == []


def test_legs_off_drops_the_legs_and_moves_what_the_spec_moves(spec):
    params = load("D01_legs_off")
    layout, parts = layout_parts(params)
    for name in spec["legs_off"]["removed"]:
        assert not layout.has(name) and name not in parts
    for name, centre in spec["legs_off"]["moved"].items():
        expected = centre["value"]
        if name == "payload":
            continue  # moved, then scaled from its moved centre (test_payload_mass_scales_the_bottle)
        assert layout.part(name)["position_m"] == pytest.approx(expected)
    for corner in drone.CORNERS:  # each socket leaves with its leg (w17-four-legs 1.5: the stand's posts stand there)
        assert f"clamp_{corner}" not in parts and f"arm_{corner}" in parts


@pytest.mark.parametrize("kg", [0.1, 0.5, 2.0])
def test_payload_mass_scales_the_bottle_as_the_mass_build_and_zero_leaves_it_off(kg):
    """DroneSpec.ScaleAwayFromArmPlane: the part's size times s = (m / m0)^(1/3), its face toward the arm plane kept,
    so the centre moves away from the arms when heavier and towards them when lighter; the drawn bottle, its straps
    and its shapes are the spec-mass bottle scaled so about that face, which is what the player does to D01_bottle."""
    params = loaded()
    base = drone.Layout(drone.load_spec(params), params)
    layout = drone.Layout(drone.load_spec(params), loaded(kg=kg))
    pay0 = base.part("payload")
    s = (kg / pay0["mass_kg"]) ** (1 / 3)
    assert layout.payload_scale == pytest.approx(s)
    pay = layout.scaled_payload()
    assert pay["diameter_m"] == pytest.approx(pay0["diameter_m"] * s) and pay["length_m"] == pytest.approx(
        pay0["length_m"] * s)
    dy = pay["position_m"][1] - pay0["position_m"][1]
    assert dy == pytest.approx(math.copysign(1, pay0["position_m"][1]) * (s - 1) * pay0["diameter_m"] / 2)
    assert pay["position_m"][1] - pay["diameter_m"] / 2 == pytest.approx(pay0["position_m"][1] - pay0["diameter_m"] / 2)
    pivot = drone.bottle_pivot(params, base)
    prefab = drone.build(load(BOTTLE))
    parts = drone.part_meshes(loaded(kg=kg), layout, 0)
    drawn = parts["bottle"].vertices + parts["bottle_straps"].vertices
    assert len(drawn) == len(prefab["lods"][0].vertices)
    for v, w in zip(drawn, prefab["lods"][0].vertices):  # the prefab at localPosition pivot, localScale s
        assert v == pytest.approx(tuple(pivot[a] + s * w[a] for a in range(3)), abs=1e-12)
    shapes = drone.build(loaded(kg=kg))["collision"][-3:]
    for got, ref in zip(shapes, prefab["collision"]):
        assert got["center"] == pytest.approx([pivot[a] + s * ref["center"][a] for a in range(3)], abs=1e-12)
        assert got["radius"] == pytest.approx(ref["radius"] * s) and got["height"] == pytest.approx(ref["height"] * s)
    empty = loaded(kg=0.0)
    layout, parts = layout_parts(empty)
    assert not layout.has("payload") and "bottle" not in parts and "bottle_straps" not in parts
    assert len(drone.build(empty)["collision"]) == len(drone.build(params)["collision"]) - 3
    assert empty == dict(load("D01_legs_on"))  # the legs variants carry no bottle: it is D01_bottle's


def test_bottle_variant_is_the_bottle_alone_from_where_it_sits():
    """D01_bottle: the bottle and its straps at the spec's 1 kg, their origin where the bottle meets the upper plate
    (the face the mass build keeps), so one prefab serves every payload of the setup."""
    params = load(BOTTLE)
    built = drone.build(params)
    layout = drone.Layout(drone.load_spec(params), params)
    pivot = drone.bottle_pivot(params, layout)
    _, _, upper = drone.plate_heights(params, layout)
    assert pivot == pytest.approx((0.0, upper[1], 0.0), abs=1e-12)  # on the upper plate's top, over the centre
    pay = layout.part("payload")
    assert pivot[1] == pytest.approx(pay["position_m"][1] - pay["diameter_m"] / 2, abs=1e-12)
    lod0 = built["lods"][0]
    assert set(lod0.slots()) == {"bottle", "strap"}
    bottle = drone.part_meshes(params, layout, 0)["bottle"]
    assert bottle.bounds()[0][1] == pytest.approx(pivot[1], abs=1e-12)  # drawn in place, moved by build only
    assert lod0.bounds()[0][1] == pytest.approx(-params["plates"]["upper_m"] - drone.STRAP_T_M, abs=1e-9)
    assert [round(c["center"][1] - (pay["position_m"][1] - pivot[1]), 9) for c in built["collision"]] == [0, 0, 0]
    tris = [m.triangles() for m in built["lods"]]
    assert tris == sorted(tris, reverse=True) and len(set(tris)) == 4 and tris[0] < 2000
    assert built["snag"] == [] and len(built["collision"]) == 3
    assert built["cull_distance_m"] == 120.0  # its 0.256 m under two pixels at the feed's 935 px/rad
    data = meta.assemble("D01", BOTTLE, "drone", params, built, {s: f"drone_{s}" for s in drone.PALETTES})
    assert meta.validate(data, meta.load_physics_materials(REPO)) == []


# --- solids, LODs, determinism ------------------------------------------------------------------------------------

def test_parts_are_closed_solids_with_outward_normals(spec):
    params = loaded()
    layout, parts = layout_parts(params)
    pk = part(spec, "pack_right")
    outline = drone._rounded_rect(0.0, 0.0, pk["size_m"][0], pk["size_m"][1], params["pack"]["corner_r_m"], 4)
    area = 0.5 * abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(outline, outline[1:] + outline[:1])))
    assert volume(parts["pack_right"]) == pytest.approx(area * pk["size_m"][2])
    leg = part(spec, "leg_rr")
    n, r, foot = 12, leg["diameter_m"] / 2, leg["position_m"][1] - leg["length_m"] / 2

    def prism(radius, length):
        return n / 2 * radius ** 2 * math.sin(2 * math.pi / n) * length

    # the free length below the clamp's edge, both its ends the tube's 10 mm bores (at the edge and at the tip); the
    # stub above is open at the edge
    assert volume(parts["leg_rr"]) == pytest.approx(prism(r, drone.clamp_edge(layout, "rr")[1] - foot)
                                                    - 2 * prism(r - 0.001, drone.BORE_M))
    for name in ("motor_rr", "prop_fl", "bottle", "plates", "clamp_rr", "leg_fl"):
        assert volume(parts[name]) > 0, name
    assert volume(geometry.merged([parts["coil"], parts["coil_pack"]])) > 0  # the spool, its pack its own mesh
    assert volume(parts["canister"]) > 0


@pytest.mark.parametrize("variant", VARIANTS)
def test_four_lods_lighter_each_and_the_same_size(variant, built):
    b = built[variant]
    tris = [m.triangles() + sum(r["mesh"].triangles() for r in b["readable"] if r["lod"] == q)
            for q, m in enumerate(b["lods"])]  # what each LOD draws, its coil pack with it
    assert len(tris) == 4 and tris == sorted(tris, reverse=True) and len(set(tris)) == 4
    assert tris[0] < 25000 and tris[3] < 600  # AST-08: a hero asset; the far LOD a few hundred
    lo0, hi0 = b["lods"][0].bounds()
    for m in b["lods"][1:]:
        lo, hi = m.bounds()
        assert lo == pytest.approx(lo0, abs=0.015) and hi == pytest.approx(hi0, abs=0.015)
    assert b["switch_distances_m"] == [0.0, 3.0, 10.0, 35.0] and b["cull_distance_m"] == 330.0
    for m in b["lods"] + [r["mesh"] for r in b["readable"]]:
        assert m.smooth == set(m.slots())


def test_build_is_deterministic():
    a, b = drone.build(load("D01_legs_on")), drone.build(load("D01_legs_on"))
    assert [m.vertices for m in a["lods"]] == [m.vertices for m in b["lods"]]
    assert [m.faces for m in a["lods"]] == [m.faces for m in b["lods"]]
    assert [(r["lod"], r["mesh"].vertices, r["mesh"].faces) for r in a["readable"]] ==         [(r["lod"], r["mesh"].vertices, r["mesh"].faces) for r in b["readable"]]
    assert a["collision"] == b["collision"] and a["snag"] == b["snag"]


def test_no_face_is_degenerate(built):
    for b in built.values():
        for mesh in b["lods"] + [r["mesh"] for r in b["readable"]]:
            for indices, _, _, _ in mesh.faces:
                assert len(set(indices)) == len(indices) >= 3
                pts = [mesh.vertices[i] for i in indices]
                n = [0.0, 0.0, 0.0]
                for p, q in zip(pts, pts[1:] + pts[:1]):
                    n[0] += (p[1] - q[1]) * (p[2] + q[2])
                    n[1] += (p[2] - q[2]) * (p[0] + q[0])
                    n[2] += (p[0] - q[0]) * (p[1] + q[1])
                assert math.sqrt(sum(c * c for c in n)) > 1e-12


# --- materials and metadata -----------------------------------------------------------------------------------------

def test_palettes_match_their_recipes_and_the_catalog():
    catalog = json.loads((REPO / "assets-src" / "catalog.json").read_text(encoding="utf-8"))["assets"]["D01"]
    assert catalog["generator"] == "drone" and catalog["variants"] == list(VARIANTS) + [BOTTLE]
    assert set(catalog["materials"]) == set(drone.PALETTES)
    for slot, columns in drone.PALETTES.items():
        recipe = json.loads((REPO / "assets-src" / "materials" / f"{catalog['materials'][slot]}.json")
                            .read_text(encoding="utf-8"))
        assert recipe["kind"] == "palette" and tuple(recipe["colours"]) == columns


@pytest.mark.parametrize("variant", VARIANTS)
def test_metadata_validates(variant, built):
    params = load(variant)
    data = meta.assemble("D01", variant, "drone", params, built[variant], {s: f"drone_{s}" for s in drone.PALETTES})
    assert meta.validate(data, meta.load_physics_materials(REPO)) == []
    kinds = [s["kind"] for s in data["snag"]]
    if variant == "D01_legs_on":
        assert kinds.count("hook") == 2 and kinds.count("edge") == 4  # the ties' tails; the four legs
    else:
        assert kinds == ["hook", "hook"]  # the cable ties' tails
    physics = {m["slot"]: m["physics"] for m in data["materials"]}
    assert physics["metal"] == "steel" and physics["carbon"] == "carbon_composite"
    assert "carbon_composite" in {c["material"] for c in data["collision"]}
    assert all(s["material"] == "carbon_composite" for s in data["snag"] if s["kind"] == "edge")  # the legs
    assert not any(c["landable"] for c in data["collision"])
