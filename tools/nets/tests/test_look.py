"""Tests for the picture measure (r0-safety-net 3.1; look-baselines: "Two pictures are compared by one stated
measure"; refactor-baseline: "A check answers pass, fail or not comparable").

Every picture is made here, from seeded noise, and written into pytest's temporary folders: no capture is read.
"""
import getpass
import json
import random
import sys
from pathlib import Path

from PIL import Image, ImageFilter, ImageStat

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import look  # noqa: E402

REFERENCE_TOOLS = Path(__file__).resolve().parents[2] / "reference"
SMALL, FULL = (640, 360), (1920, 1080)  # at 1920 x 1080 a tile of M8's 32 x 18 grid is 60 x 60


def made(size=SMALL, seed=1):
    """Fine detail everywhere: seeded noise in code values 16 to 239, so a step of one never clips."""
    raw = random.Random(seed).randbytes(size[0] * size[1] * 3)
    return Image.frombytes("RGB", size, raw).point(lambda v: 16 + v * 223 // 255)


def jittered(picture, seed, count=20000):
    """The picture with `count` seeded code values moved by one: the spread of a noisy capture."""
    raw, rng = bytearray(picture.tobytes()), random.Random(seed)
    for _ in range(count):
        i = rng.randrange(len(raw))
        raw[i] += rng.choice((-1, 1))
    return Image.frombytes("RGB", picture.size, bytes(raw))


def capture(folder, pictures, **drew):
    """A capture's folder: each picture as <case>.png, and a capture.json when given what drew it."""
    folder.mkdir(parents=True)
    for name, picture in pictures.items():
        picture.save(folder / f"{name}.png", compress_level=1)
    if drew:
        (folder / "capture.json").write_text(json.dumps(drew), encoding="utf-8")
    return folder


def run(capsys, *argv):
    code = look.main([str(a) for a in argv])
    return code, capsys.readouterr().out


def fp_measures(base, picture, pictures=True):
    return look.measures(look.fingerprint(base), look.fingerprint(picture),
                         base if pictures else None, picture if pictures else None)


def test_luma_is_the_reference_tools():
    sys.path.insert(0, str(REFERENCE_TOOLS))
    import frame_metrics
    picture = made()
    assert look.luma(picture).tobytes() == frame_metrics.luma(picture).tobytes()


def test_a_picture_equals_itself(tmp_path, capsys):
    picture = made()
    m, _ = fp_measures(picture, picture.copy())
    assert m == {"M1": True, "M2": 0, "M3": 0, "M4": 0, "M5": 1, "M6": 1, "M7": 0, "M8": 0}

    base = capture(tmp_path / "base", {"card": picture})
    copy = capture(tmp_path / "copy", {"card": picture.copy()})
    assert run(capsys, "fingerprint", base, "--out", tmp_path / "base.json")[0] == 0
    code, out = run(capsys, "compare", copy, "--baseline", tmp_path / "base.json", "--pictures", base)
    print(out)
    assert code == 0, out
    assert "card: pass: the baseline's hash\n" in out
    assert "M1 equal | M2 +0.00 | M3 0.00 in tile (0, 0) | M4 0.00 in tile (0, 0) | M5 1.000 | M6 1.000 | " \
           "M7 0.00 | M8 0.00 in tile (0, 0)" in out


def test_one_code_value_everywhere_is_seen(tmp_path, capsys):
    picture = made()
    raised = picture.point(lambda v: v + 1)
    m, _ = fp_measures(picture, raised)
    assert m["M1"] is False and f"{m['M2']:.2f}" == "1.00"
    assert m["M7"] == 1 and m["M8"] == 1 and m["M4"] < 0.01

    base = [capture(tmp_path / f"base{i}", {"card": picture}) for i in range(3)]
    code, out = run(capsys, "classify", *base, "--out", tmp_path / "base.json")
    assert code == 0 and "card: exact" in out, out
    code, out = run(capsys, "compare", capture(tmp_path / "raised", {"card": raised}),
                    "--baseline", tmp_path / "base.json")
    print(out)
    assert code == 1, out
    assert "card: fail: an exact case's hash moved; M7 and M8 not measured" in out
    assert "M1 differs | M2 +1.00 |" in out


def test_a_softer_picture_is_seen():
    picture = made()
    m, _ = fp_measures(picture, picture.filter(ImageFilter.BoxBlur(1)))  # a 3 x 3 box
    print(m)
    assert m["M5"] < 0.9 and m["M6"] < 0.9
    assert abs(m["M2"]) <= 0.05


def test_a_small_thing_gone_is_found():
    picture = made(FULL)
    patch = (7 * 60, 5 * 60, 8 * 60, 6 * 60)  # 60 x 60, the tile (7, 5) of M8's grid
    flattened = picture.copy()
    flattened.paste(tuple(round(v) for v in ImageStat.Stat(picture.crop(patch)).mean), patch)
    m, where = fp_measures(picture, flattened)
    print(m, where)
    assert where["M8"] == (7, 5) and m["M8"] > 40
    assert abs(m["M2"]) <= 0.05 and m["M7"] < 0.2


def test_the_fingerprint_is_enough_for_six(tmp_path, capsys):
    picture = made()
    m, _ = fp_measures(picture, jittered(picture, 2), pictures=False)
    assert all(m[k] is not None for k in ("M1", "M2", "M3", "M4", "M5", "M6"))
    assert m["M7"] is None and m["M8"] is None

    base = capture(tmp_path / "base", {"card": picture})
    assert run(capsys, "fingerprint", base, "--out", tmp_path / "base.json")[0] == 0
    code, out = run(capsys, "compare", capture(tmp_path / "copy", {"card": picture.copy()}),
                    "--baseline", tmp_path / "base.json")
    print(out)
    assert code == 0, out
    assert "card: pass: the baseline's hash; M7 and M8 not measured\n" in out
    assert "M1 equal | M2 +0.00 |" in out and "| M7 not measured | M8 not measured" in out


def test_two_adapters_give_m2_to_m6_only(tmp_path, capsys):
    picture = made()
    base = capture(tmp_path / "base", {"card": picture}, adapter="GPU one", tier="High")
    other = capture(tmp_path / "other", {"card": picture.copy()}, adapter="GPU two", tier="High")
    assert run(capsys, "fingerprint", base, "--out", tmp_path / "base.json")[0] == 0
    code, out = run(capsys, "compare", other, "--baseline", tmp_path / "base.json", "--pictures", base)
    print(out)
    assert code == 2, out
    assert "not comparable: another state than the baseline's (baseline / capture): adapter 'GPU one' / " \
           "'GPU two'" in out
    assert "card: not comparable: another state: M2 to M6 only\n  M2 +0.00 | M3 0.00 in tile (0, 0) | " \
           "M4 0.00 in tile (0, 0) | M5 1.000 | M6 1.000\n" in out
    assert "M1" not in out and "M7" not in out and "M8" not in out


def test_a_fingerprint_holds_what_it_should_and_no_path(tmp_path, capsys):
    lines = Image.new("RGB", SMALL)
    for y in range(0, SMALL[1], 2):
        lines.paste((200, 120, 40), (0, y, SMALL[0], y + 1))  # a light line every other line
    fp = look.fingerprint(lines)
    assert fp["structure"][0] == 0 and fp["structure"][1] > 50, "along the lines nothing steps; across, each line"
    assert len([n for row in fp["tiles"] for t in row for n in t]) == 432

    folder = capture(tmp_path / "capture", {"card": lines, "night": made()}, adapter="GPU one", driver="1.2",
                     unity="6000.0", tier="High", out=str(tmp_path), user=getpass.getuser())
    code, out = run(capsys, "fingerprint", folder, "--out", tmp_path / "fp.json")
    assert code == 0 and "fingerprinted 2 cases (adapter GPU one, driver 1.2, unity 6000.0, tier High)" in out
    text = (tmp_path / "fp.json").read_text(encoding="utf-8")
    data = json.loads(text)
    assert data == {"measure": look.VERSION, "capture": {"adapter": "GPU one", "driver": "1.2", "unity": "6000.0",
                                                         "tier": "High"},
                    "cases": {"card": fp, "night": look.fingerprint(made())}}
    for private in (str(tmp_path), tmp_path.as_posix(), str(tmp_path).replace("\\", "\\\\"), getpass.getuser()):
        assert private not in text


def test_a_noisy_case_has_a_floor_and_a_tolerance(tmp_path, capsys):
    picture = made()
    base = [capture(tmp_path / f"base{i}", {"field": jittered(picture, i), "card": picture}) for i in range(3)]
    code, out = run(capsys, "classify", *base, "--out", tmp_path / "base.json")
    print(out)
    assert code == 1, out
    assert "card: exact\n" in out and "field: noisy, floor M2 " in out and "exact 1, noisy 1, not comparable 0" in out
    data = json.loads((tmp_path / "base.json").read_text(encoding="utf-8"))
    floor = data["cases"]["field"]["floor"]
    assert data["factor"] is None and list(floor) == ["M2", "M3", "M4", "M5", "M6", "M7", "M8"]
    assert all(v > 0 for v in floor.values())

    later = capture(tmp_path / "later", {"field": jittered(picture, 7)})
    code, out = run(capsys, "compare", later, "--baseline", tmp_path / "base.json", "--pictures", base[0])
    assert code == 2 and "field: not comparable: not sized: the baseline's factor is null\n" in out, out
    assert "not captured 1 of the baseline's 2 cases\n  not captured: card" in out

    data["factor"] = 2
    (tmp_path / "base.json").write_text(json.dumps(data), encoding="utf-8")
    code, out = run(capsys, "compare", later, "--baseline", tmp_path / "base.json", "--pictures", base[0])
    print(out)
    assert code == 0 and "field: pass: within 2 x the floor\n" in out, out
    assert out.count(" (limit ") == 7, "each measure prints its limit, M1 aside"

    soft = capture(tmp_path / "soft", {"field": picture.filter(ImageFilter.BoxBlur(1))})
    code, out = run(capsys, "compare", soft, "--baseline", tmp_path / "base.json")
    print(out)
    assert code == 1 and "field: fail: beyond 2 x the floor on " in out and "M5, M6" in out, out


def test_the_floor_is_the_largest_spread_of_any_two(tmp_path, capsys):
    picture = made()
    raised = [picture.point(lambda v, n=n: v + n) for n in (1, 0, 2)]  # the largest spread: captures 2 and 3
    folders = [capture(tmp_path / f"c{i}", {"field": p}) for i, p in enumerate(raised)]
    assert run(capsys, "classify", *folders, "--out", tmp_path / "base.json")[0] == 1
    floor = json.loads((tmp_path / "base.json").read_text(encoding="utf-8"))["cases"]["field"]["floor"]
    print(floor)
    assert floor["M7"] == 2 and floor["M8"] == 2 and 2 <= floor["M2"] <= 2.001 and 2 <= floor["M3"] <= 2.001


def test_the_tolerance_is_the_factor_times_the_floor(tmp_path, capsys):
    picture = made()
    floor = dict.fromkeys(("M2", "M3", "M4", "M5", "M6", "M7", "M8"), 0.6)
    case = {**look.fingerprint(picture), "class": "noisy", "floor": floor}
    raised = capture(tmp_path / "raised", {"card": picture.point(lambda v: v + 1)})  # M2 and M3 read 1.00
    for factor, code, verdict in ((2, 0, "pass: within 2 x the floor"),
                                  (1.5, 1, "fail: beyond 1.5 x the floor on M2, M3")):
        (tmp_path / "base.json").write_text(json.dumps({"measure": look.VERSION, "capture": {}, "factor": factor,
                                                        "cases": {"card": case}}), encoding="utf-8")
        result, out = run(capsys, "compare", raised, "--baseline", tmp_path / "base.json")
        print(out)
        assert result == code and f"card: {verdict}; M7 and M8 not measured\n" in out, out
    assert "M2 +1.0000 (limit 0.9000)" in out


def test_what_cannot_be_compared_is_not_passed(tmp_path, capsys):
    picture = made()
    base = capture(tmp_path / "base", {"card": picture})
    assert run(capsys, "fingerprint", base, "--out", tmp_path / "base.json")[0] == 0
    code, out = run(capsys, "compare", capture(tmp_path / "moved", {"card": jittered(picture, 1), "new": picture}),
                    "--baseline", tmp_path / "base.json")
    assert code == 2, out
    assert "card: not comparable: not classed: the baseline holds no class" in out
    assert "new: not comparable: not in the baseline" in out

    code, out = run(capsys, "compare", capture(tmp_path / "small", {"card": picture.resize((320, 180))}),
                    "--baseline", tmp_path / "base.json")
    assert code == 2 and "card: not comparable: of size 320x180, the baseline's 640x360" in out, out

    data = json.loads((tmp_path / "base.json").read_text(encoding="utf-8"))
    data["measure"] = look.VERSION + 1
    (tmp_path / "other.json").write_text(json.dumps(data), encoding="utf-8")
    code, out = run(capsys, "compare", base, "--baseline", tmp_path / "other.json")
    assert code == 2 and f"is of the measure's version {look.VERSION + 1}, this is version {look.VERSION}" in out

    two = [capture(tmp_path / f"c{i}", {"card": picture, **({"field": picture} if i else {})}) for i in range(3)]
    code, out = run(capsys, "classify", *two, "--out", tmp_path / "classes.json")
    assert code == 2 and "not comparable: field: not in capture 1" in out, out
    assert not (tmp_path / "classes.json").exists()
