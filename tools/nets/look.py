"""Measure a captured picture against its baseline, by one stated measure (r0-safety-net 3.1, design decision 12).

On two 8-bit pictures of one size, the capture against the baseline, with luma Y = 0.299 R + 0.587 G + 0.114 B
of the decoded values as tools/reference/frame_metrics.py computes it (each channel a 32-bit float):

  M1  exact: the SHA-256 of the decoded R, G and B bytes (an alpha channel is not part of the picture)
  M2  luma: the capture's mean Y minus the baseline's, in code values
  M3  tile luma: the largest difference of mean Y over a 16 x 9 grid of tiles
  M4  tile chroma: the largest difference of mean R - Y or B - Y over the same tiles
  M5  fine structure along the lines: the mean absolute step of Y between neighbours in a line, over the
      picture's middle half (a quarter to three quarters of its width and of its height), the capture's
      over the baseline's
  M6  fine structure across the lines: the same between neighbours in a column
  M7  mean difference: the mean absolute difference of R, G and B; needs the baseline's picture
  M8  tile difference: the largest M7 over a 32 x 18 grid of tiles; needs the baseline's picture

A picture's fingerprint is its size, its M1 hash, its mean Y, its two structure figures and its tiles'
mean Y, R - Y and B - Y (16 x 9 x 3 = 432 numbers), rounded to 4 decimals. So M1 to M6 run anywhere
against committed numbers, and M7 and M8 only where the baseline's picture is at hand. Across two
adapters (or drivers, Unity versions or tiers) only M2 to M6 are given, for the record, and no verdict.

A capture is a folder of .png pictures, one a case, named by the case. A capture.json beside them says
what drew it; of it, only the adapter, the driver, the unity version and the tier are kept. A fingerprint
file holds the measure's version, those four values and the case names, never a path or a user name: it
is committed.

  fingerprint <folder> --out <file>
      writes the fingerprint of each case of a capture.
  classify <folder> <folder> <folder> [--out <file>]
      classes each case from three captures on one bench state: exact if the three are byte-identical,
      else noisy, its floor on each of M2 to M8 being the largest spread between two of them, rounded
      up (M5 and M6 as the ratio's distance from 1, either way). --out writes the first capture's
      fingerprints with each case's class and floor, and the tolerance's factor as null, which is set
      from the captures (task 5.2). Nothing is written when a case cannot be classed.
  compare <folder> --baseline <file> [--pictures <folder>]
      each case of a capture against the baseline's fingerprint, and against the baseline's picture in
      --pictures where it is there (its hash checked). A case passes when its hash is the baseline's, or
      when it is noisy and each measure is within the factor times its floor; it fails when an exact
      case's hash moved or a noisy one's measure is beyond. It is not comparable when its size or the
      capture's state differs from the baseline's, when the factor is null (not sized), when the
      baseline holds no class (a baseline written by `fingerprint`), and when the baseline lacks the
      case. A baseline case the capture lacks is listed as not captured: a core set is compared with
      the full set's fingerprints.

Exit codes, as tools/nets/names.py has them: 0 the same (compare: every case passes; classify: every case
exact), 1 different (compare: a case fails; classify: a case is noisy), 2 not comparable (nothing failed
but something gave no verdict, a baseline of another version of this measure, a folder it cannot read).
M7 and M8 that are not measured are printed so, never as passed. A noisy case's measures print their limits.

  python tools/nets/look.py fingerprint <folder> --out <file>
  python tools/nets/look.py classify <folder> <folder> <folder> [--out <file>]
  python tools/nets/look.py compare <folder> --baseline <file> [--pictures <folder>]
"""
import argparse
import hashlib
import json
import math
import statistics
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageMath, ImageStat

VERSION = 1                     # the measure's version: a baseline of another is not comparable
TILES = (16, 9)                 # M3, M4 and the fingerprint's tiles: columns, rows
FINE_TILES = (32, 18)           # M8's tiles
DECIMALS = 4                    # a fingerprint's numbers and a floor are rounded to these
CAPTURE_FILE = "capture.json"   # what drew a capture, beside its pictures
STATE = ("adapter", "driver", "unity", "tier")  # kept from it: another value than the baseline's gives no verdict
MEASURES = ("M1", "M2", "M3", "M4", "M5", "M6", "M7", "M8")
FLOORED = MEASURES[1:]          # a noisy case's floor and tolerance
ACROSS_STATES = ("M2", "M3", "M4", "M5", "M6")
PASS, FAIL, NOT_COMPARABLE = "pass", "fail", "not comparable"


class NotComparable(Exception):
    """A capture or a baseline that cannot be read as this measure reads it."""


# --- the measure ----------------------------------------------------------------------------------------------

def luma(rgb):
    """Y as tools/reference/frame_metrics.py has it: 32-bit float channels, 0.299 R + 0.587 G + 0.114 B."""
    r, g, b = (c.convert("F") for c in rgb.split())
    return ImageMath.lambda_eval(lambda a: a["r"] * 0.299 + a["g"] * 0.587 + a["b"] * 0.114, r=r, g=g, b=b)


def mean(img):
    """The mean of a one-band float image (an area average down to one pixel), as frame_metrics.py takes it."""
    return img.resize((1, 1), Image.BOX).getpixel((0, 0))


def grid(img, size):
    """The means of a one-band float image over a grid of tiles, row by row."""
    return img.resize(size, Image.BOX).get_flattened_data()


def structure(y):
    """The mean absolute step of Y to the next pixel along the line and across it, over the middle half."""
    w, h = y.size
    box = (w // 4, h // 4, 3 * w // 4, 3 * h // 4)
    middle = y.crop(box)

    def step(dx, dy):
        moved = y.crop((box[0] + dx, box[1] + dy, box[2] + dx, box[3] + dy))
        return mean(ImageMath.lambda_eval(lambda a: abs(a["m"] - a["n"]), m=middle, n=moved))
    return step(1, 0), step(0, 1)


def fingerprint(rgb):
    """What M1 to M6 need of a picture, its numbers rounded to DECIMALS."""
    y = luma(rgb)
    r, _, b = (c.convert("F") for c in rgb.split())
    ty, tr, tb = grid(y, TILES), grid(r, TILES), grid(b, TILES)
    tiles = [[round(ty[i], DECIMALS), round(tr[i] - ty[i], DECIMALS), round(tb[i] - ty[i], DECIMALS)]
             for i in range(len(ty))]
    return {"size": list(rgb.size), "sha256": hashlib.sha256(rgb.tobytes()).hexdigest(),
            "mean_y": round(mean(y), DECIMALS), "structure": [round(s, DECIMALS) for s in structure(y)],
            "tiles": [tiles[row * TILES[0]:(row + 1) * TILES[0]] for row in range(TILES[1])]}


def largest(values, columns):
    """The largest value of a grid and its tile, as (column, row)."""
    i = max(range(len(values)), key=values.__getitem__)
    return values[i], (i % columns, i // columns)


def ratio(capture, base):
    return 1.0 if capture == base else capture / base if base else math.inf


def measures(base, capture, base_picture=None, capture_picture=None):
    """M1 to M8 of a capture's fingerprint against the baseline's, and the tile of M3's, M4's and M8's
    largest. M7 and M8 are None, not measured, unless both pictures are given."""
    bt = [t for row in base["tiles"] for t in row]
    ct = [t for row in capture["tiles"] for t in row]
    m, where = {"M1": capture["sha256"] == base["sha256"], "M2": capture["mean_y"] - base["mean_y"]}, {}
    m["M3"], where["M3"] = largest([abs(c[0] - b[0]) for b, c in zip(bt, ct)], TILES[0])
    m["M4"], where["M4"] = largest([max(abs(c[1] - b[1]), abs(c[2] - b[2])) for b, c in zip(bt, ct)], TILES[0])
    m["M5"] = ratio(capture["structure"][0], base["structure"][0])
    m["M6"] = ratio(capture["structure"][1], base["structure"][1])
    m["M7"] = m["M8"] = None
    if base_picture is not None and capture_picture is not None:
        diff = ImageChops.difference(capture_picture, base_picture)
        m["M7"] = statistics.fmean(ImageStat.Stat(diff).mean)
        r, g, b = (c.convert("F") for c in diff.split())
        rgb = ImageMath.lambda_eval(lambda a: (a["r"] + a["g"] + a["b"]) / 3, r=r, g=g, b=b)
        m["M8"], where["M8"] = largest(grid(rgb, FINE_TILES), FINE_TILES[0])
    return m, where


def deviation(name, value):
    """How far a measure is from "the same": M5 and M6 by their ratio's distance from 1, either way."""
    if name in ("M5", "M6"):
        return math.inf if value in (0.0, math.inf) else max(value, 1 / value) - 1
    return abs(value)


def round_up(value):
    return math.ceil(value * 10 ** DECIMALS) / 10 ** DECIMALS if math.isfinite(value) else value


# --- captures and files ---------------------------------------------------------------------------------------

def read_capture(folder):
    """A capture's pictures by case, and the kept part of its capture.json."""
    folder = Path(folder)
    if not folder.is_dir():
        raise NotComparable(f"{folder.name}: not a folder")
    cases = {p.stem: p for p in sorted(folder.glob("*.png"))}
    if not cases:
        raise NotComparable(f"{folder.name}: no .png picture")
    drew = {}
    if (folder / CAPTURE_FILE).exists():
        try:
            drew = json.loads((folder / CAPTURE_FILE).read_text(encoding="utf-8-sig"))
        except (OSError, ValueError) as e:
            raise NotComparable(f"{folder.name}/{CAPTURE_FILE}: {e}") from None
    return cases, {k: drew[k] for k in STATE if k in drew}


def read_picture(path):
    try:
        with Image.open(path) as im:
            if im.mode not in ("RGB", "RGBA", "L"):
                raise NotComparable(f"{path.name}: mode {im.mode}, not an 8-bit picture")
            return im.convert("RGB")
    except OSError as e:
        raise NotComparable(f"{path.name}: {e}") from None


def read_baseline(path):
    try:
        data = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    except (OSError, ValueError) as e:
        raise NotComparable(f"{Path(path).name}: {e}") from None
    if data.get("measure") != VERSION:
        raise NotComparable(f"{Path(path).name} is of the measure's version {data.get('measure')}, "
                            f"this is version {VERSION}")
    return data


def write(path, data):
    """The file as JSON: a line for each case's figures, then one for each row of its tiles."""
    one = json.dumps
    lines = ["{"] + [f" {one(k)}: {one(v)}," for k, v in data.items() if k != "cases"] + [' "cases": {']
    cases = list(data["cases"].items())
    for i, (name, case) in enumerate(cases):
        figures = ", ".join(f"{one(k)}: {one(v)}" for k, v in case.items() if k != "tiles")
        rows = ",\n   ".join(one(row) for row in case["tiles"])
        lines.append(f'  {one(name)}: {{{figures}, "tiles": [\n   {rows}]}}' + ("," if i < len(cases) - 1 else ""))
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    Path(path).write_text("\n".join(lines + [" }", "}"]) + "\n", encoding="utf-8", newline="\n")


def state_differences(base, capture):
    return [f"{k} {base.get(k)!r} / {capture.get(k)!r}" for k in STATE if base.get(k) != capture.get(k)]


def show(m, where, limit):
    def one(k):
        v = m[k]
        if v is None:
            return f"{k} not measured"
        if k == "M1":
            return "M1 " + ("equal" if v else "differs")
        d = DECIMALS if k in limit else 3 if k in ("M5", "M6") else 2  # a limit is as fine as its floor
        text = f"{k} {v:+.{d}f}" if k == "M2" else f"{k} {v:.{d}f}"
        text += f" in tile {where[k]}" if k in where else ""
        if k in limit:
            text += (f" (limit {1 / (1 + limit[k]):.{d}f} to {1 + limit[k]:.{d}f})" if k in ("M5", "M6")
                     else f" (limit {limit[k]:.{d}f})")
        return text
    return " | ".join(one(k) for k in m)


def show_floor(floor):
    return " | ".join(f"{k} {v:.4f}" for k, v in floor.items())


# --- the commands ---------------------------------------------------------------------------------------------

def cmd_fingerprint(args):
    cases, state = read_capture(args.folder)
    write(args.out, {"measure": VERSION, "capture": state,
                     "cases": {name: fingerprint(read_picture(path)) for name, path in cases.items()}})
    print(f"fingerprinted {len(cases)} cases" + (f" ({', '.join(f'{k} {v}' for k, v in state.items())})"
                                                 if state else ""))
    return 0


def cmd_classify(args):
    captures = [read_capture(f) for f in args.folders]
    moved = [d for _, s in captures[1:] for d in state_differences(captures[0][1], s)]
    if moved:
        print("not comparable: the captures are of other states (first / other): " + "; ".join(moved))
        return 2
    classed, refused = {}, []
    for name in sorted(set().union(*(c for c, _ in captures))):
        paths = [c.get(name) for c, _ in captures]
        if None in paths:
            refused.append(f"{name}: not in capture " + ", ".join(str(i + 1) for i, p in enumerate(paths) if p is None))
            continue
        pictures = [read_picture(p) for p in paths]
        if len({p.size for p in pictures}) > 1:
            refused.append(f"{name}: of sizes " + ", ".join(f"{p.width}x{p.height}" for p in pictures))
            continue
        fps = [fingerprint(p) for p in pictures]
        case = classed[name] = fps[0]
        if len({f["sha256"] for f in fps}) == 1:
            case["class"] = "exact"
            print(f"{name}: exact")
            continue
        floor = dict.fromkeys(FLOORED, 0.0)
        for i, j in ((0, 1), (0, 2), (1, 2)):
            m, _ = measures(fps[i], fps[j], pictures[i], pictures[j])
            floor = {k: max(floor[k], deviation(k, m[k])) for k in FLOORED}
        case["class"], case["floor"] = "noisy", {k: round_up(v) for k, v in floor.items()}
        print(f"{name}: noisy, floor {show_floor(case['floor'])}")
    noisy = sum(c["class"] == "noisy" for c in classed.values())
    print(f"exact {len(classed) - noisy}, noisy {noisy}, not comparable {len(refused)}")
    for line in refused:
        print(f"  not comparable: {line}")
    if refused:
        return 2
    if args.out:
        write(args.out, {"measure": VERSION, "capture": captures[0][1], "factor": None, "cases": classed})
        print(f"written: {len(classed)} cases, the factor null")
    return 1 if noisy else 0


def limits(base, factor):
    """A noisy case's limit on each of M2 to M8's deviation, the factor times its floor; none when unsized."""
    if base is None or base.get("class") != "noisy" or factor is None:
        return {}
    return {k: factor * base["floor"][k] for k in FLOORED}


def judge(base, picture, base_picture, factor, moved):
    """A case's verdict, the reason, and its measures and their tiles (None when none were taken)."""
    if base is None:
        return NOT_COMPARABLE, "not in the baseline", None, None
    fp = fingerprint(picture)
    if fp["size"] != base["size"]:
        return NOT_COMPARABLE, "of size {}x{}, the baseline's {}x{}".format(*fp["size"], *base["size"]), None, None
    if moved:
        m, where = measures(base, fp)
        return NOT_COMPARABLE, "another state: M2 to M6 only", {k: m[k] for k in ACROSS_STATES}, where
    note = ""
    if base_picture is not None and hashlib.sha256(base_picture.tobytes()).hexdigest() != base["sha256"]:
        base_picture, note = None, "; the picture in --pictures is not the baseline's"
    m, where = measures(base, fp, base_picture, picture)
    if m["M7"] is None:
        note += "; M7 and M8 not measured"
    if m["M1"]:
        return PASS, "the baseline's hash" + note, m, where
    if base.get("class") == "exact":
        return FAIL, "an exact case's hash moved" + note, m, where
    if base.get("class") != "noisy":
        return NOT_COMPARABLE, "not classed: the baseline holds no class" + note, m, where
    if factor is None:
        return NOT_COMPARABLE, "not sized: the baseline's factor is null" + note, m, where
    limit = limits(base, factor)
    over = [k for k in FLOORED if m[k] is not None and deviation(k, m[k]) > limit[k]]
    if over:
        return FAIL, f"beyond {factor} x the floor on " + ", ".join(over) + note, m, where
    return PASS, f"within {factor} x the floor" + note, m, where


def cmd_compare(args):
    baseline = read_baseline(args.baseline)
    cases, state = read_capture(args.folder)
    pictures = read_capture(args.pictures)[0] if args.pictures else {}
    moved = state_differences(baseline.get("capture", {}), state)
    if moved:
        print("not comparable: another state than the baseline's (baseline / capture): " + "; ".join(moved))
    count = dict.fromkeys((PASS, FAIL, NOT_COMPARABLE), 0)
    for name, path in cases.items():
        base_picture = read_picture(pictures[name]) if name in pictures and not moved else None
        base = baseline["cases"].get(name)
        verdict, reason, m, where = judge(base, read_picture(path), base_picture, baseline.get("factor"), moved)
        count[verdict] += 1
        print(f"{name}: {verdict}: {reason}")
        if m is not None:
            print(f"  {show(m, where, {} if moved else limits(base, baseline.get('factor')))}")
    missing = sorted(set(baseline["cases"]) - set(cases))
    print(", ".join(f"{k} {v}" for k, v in count.items())
          + f"; not captured {len(missing)} of the baseline's {len(baseline['cases'])} cases")
    for name in missing:
        print(f"  not captured: {name}")
    return 1 if count[FAIL] else 2 if count[NOT_COMPARABLE] or moved else 0


def main(argv=None):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(errors="backslashreplace")
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    sub = parser.add_subparsers(dest="command", required=True)
    fp = sub.add_parser("fingerprint", help="write the fingerprint of each case of a capture")
    fp.add_argument("folder")
    fp.add_argument("--out", required=True)
    cl = sub.add_parser("classify", help="class each case from three captures: exact, or noisy with its floor")
    cl.add_argument("folders", nargs=3, metavar="folder")
    cl.add_argument("--out")
    cm = sub.add_parser("compare", help="compare a capture with a baseline's fingerprints and pictures")
    cm.add_argument("folder")
    cm.add_argument("--baseline", required=True)
    cm.add_argument("--pictures")
    args = parser.parse_args(argv)
    try:
        return {"fingerprint": cmd_fingerprint, "classify": cmd_classify, "compare": cmd_compare}[args.command](args)
    except NotComparable as e:
        print(f"not comparable: {e}")
        return 2


if __name__ == "__main__":
    sys.exit(main())
