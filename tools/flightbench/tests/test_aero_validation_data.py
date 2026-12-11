"""w26-aero-validation: the digitised rows keep their format and agree with themselves.

Every CSV under tools/flightbench/data/aero-validation/ is held to that folder's README (the comment keys, one header row,
every row ending in its source and locator, numbers that parse), and each source's rows to the checks its own columns
allow: an efficiency is its thrust over its power, a power its volts times its amps, a computed thrust its coefficient at
the file's density. The checks catch a mistyped or misplaced row; they say nothing about the flight model.
"""
import csv
import math
import re
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parents[3]
DATA = ROOT / "tools/flightbench/data/aero-validation"
FILES = sorted(DATA.rglob("*.csv"))
KEYS = ("source", "url", "what", "conditions", "label", "read")
TEXT = ("prop", "motor", "operation", "source", "locator")
DIAMETER = 0.254
APC_RHO = 1.226   # kg/m3: the density APC's files reduce with (their thrust over their coefficient: 1.2254 to 1.2266)


def load(path):
    """The comment keys, the header and the rows (as dicts of text) of a data file."""
    raw = path.read_bytes()
    assert b"\r" not in raw and raw.endswith(b"\n"), "LF line ends and a final newline"
    lines = raw.decode("utf-8").splitlines()
    comments = [x for x in lines if x.startswith("#")]
    body = lines[len(comments):]
    assert comments and not any(x.startswith("#") for x in body), "the comment lines come first"
    keys = {}
    for line in comments:
        m = re.fullmatch(r"# ([a-z]+): (.+)", line)
        assert m, f"a comment line is '# key: text': {line[:40]}"
        keys[m.group(1)] = m.group(2)
    assert not any('"' in x for x in body), "no quotes"
    return keys, body[0].split(","), [dict(zip(body[0].split(","), x.split(","))) for x in body[1:]], body


def number(row, column):
    return float(row[column])


def rows_of(name):
    return load(DATA / name)[2]


def test_there_is_data():
    assert len(FILES) >= 12


@pytest.mark.parametrize("path", FILES, ids=lambda p: p.relative_to(DATA).as_posix())
def test_a_file_keeps_the_format(path):
    keys, header, rows, body = load(path)
    for key in KEYS:
        assert key in keys, f"the '{key}' line"
    assert keys["label"].split()[0].rstrip(",") in ("measured", "published", "derived")
    source = keys["source"].split(",")[0]
    assert re.fullmatch(r"[a-z0-9-]+", source), "the source line starts with the rows' short id"
    assert header[-2:] == ["source", "locator"] and len(set(header)) == len(header)
    assert all(re.fullmatch(r"[a-z][a-z0-9_]*", x) for x in header), "snake case"
    assert rows, "rows"
    for line, row in zip(body[1:], rows):
        assert len(line.split(",")) == len(header), f"a field for every column: {line[:60]}"
        assert row["source"] == source and row["locator"].strip()
        for column in header:
            if column not in TEXT and row[column] != "":
                assert math.isfinite(float(row[column])), f"{column} is a number: {row[column]}"


@pytest.mark.parametrize("name", ("prop/uiuc-apce-10x5-advance.csv", "prop/uiuc-apcsf-10x4.7-advance.csv",
                                  "prop/uiuc-v2-blades-advance.csv"))
def test_a_tunnel_runs_efficiency_is_its_coefficients(name):
    for row in rows_of(name):
        j, ct, cp, eta = (number(row, c) for c in ("j", "ct", "cp", "eta"))
        if ct >= 0.02:   # below it the four-place coefficients' rounding is a larger share than the check's worth
            assert eta == pytest.approx(j * ct / cp, abs=0.006)
        assert row["locator"].endswith(f"_{row['rpm']}.txt")


def test_the_tunnels_static_rows_rise_in_speed():
    for name in ("prop/uiuc-apce-10x5-static.csv", "prop/uiuc-apcsf-10x4.7-static.csv"):
        speeds = [number(r, "rpm") for r in rows_of(name)]
        assert speeds == sorted(speeds) and len(speeds) == 16


def test_the_blade_count_pairs_are_one_blade_in_two_hubs():
    static, runs = rows_of("prop/uiuc-v2-blades-static.csv"), rows_of("prop/uiuc-v2-blades-advance.csv")
    for prop in ("da4022-9x6.75", "da4052-9x6.75", "nr640-9-15deg"):
        for blades in ("2", "3"):
            speeds = [number(r, "rpm") for r in static if r["prop"] == prop and r["blades"] == blades]
            assert speeds == sorted(speeds) and len(speeds) >= 18
            assert len({r["rpm"] for r in runs if r["prop"] == prop and r["blades"] == blades}) == 2
    for row in static + runs:   # the 3-blade hub's files carry "_3b_" in their names
        assert ("_3b_" in row["locator"]) == (row["blades"] == "3") and row["locator"].startswith(row["prop"].split("-")[0])


def test_t_motors_v3115_rows_agree_with_themselves():
    rows = rows_of("prop/t-motor-hq-10x5x3-static.csv")
    motors = ("v3115-kv400", "v3115-kv640", "v3115-kv900")
    assert [(r["motor"], int(r["throttle_pct"])) for r in rows] == [(m, t) for m in motors for t in range(10, 101, 10)]
    misprinted = {("v3115-kv900", "60", "supply_current_a"), ("v3115-kv400", "60", "efficiency_g_per_w"),
                  ("v3115-kv400", "70", "efficiency_g_per_w")}   # the file's note names them
    for row in rows:
        key = (row["motor"], row["throttle_pct"])
        volts, amps, power, thrust = (number(row, c) for c in ("supply_v", "supply_current_a", "power_electric_w", "thrust_g"))
        # The power is volts x amps, the volts printed to the volt (within 0.6 V: 23.48 V reads 24 at the 900 KV's 70 %) and
        # the watts to the watt; the thrust per watt is printed to 0.1.
        assert (abs(power - volts * amps) <= 0.6 * amps + 0.5) != (key + ("supply_current_a",) in misprinted)
        given = number(row, "efficiency_g_per_w")
        assert (abs(given - thrust / power) <= 0.05 + thrust * 0.5 / power ** 2) != (key + ("efficiency_g_per_w",) in misprinted)
        if int(row["throttle_pct"]) >= 40:   # 0.18 N.m and up: the torque's rounding under 3 %
            assert 0.017 < number(row, "torque_nm") / (thrust * 9.80665 / 1000) < 0.019


def test_hobbywings_rows_agree_with_themselves():
    rows = rows_of("prop/hobbywing-xrotor-3115-hq-10x5x3-static.csv")
    assert [int(r["throttle_pct"]) for r in rows] == list(range(40, 101, 10))
    for row, after in zip(rows, rows[1:] + [None]):
        amps, power, thrust = (number(row, c) for c in ("supply_current_a", "power_electric_w", "thrust_g"))
        # The power is the block's 24 V times the current printed to 0.1 A (half a step is 1.2 W), the watts to the watt;
        # the thrust per watt is printed to 0.01.
        assert abs(power - number(row, "supply_v") * amps) <= 24 * 0.05 + 0.5
        assert number(row, "efficiency_g_per_w") == pytest.approx(thrust / power, abs=0.005 + thrust * 0.5 / power ** 2)
        if after:
            assert number(after, "rpm") > number(row, "rpm") and number(after, "thrust_g") > thrust


def test_a_computed_static_thrust_is_its_coefficient():
    for row in rows_of("prop/apc-computed-static.csv"):
        n = number(row, "rpm") / 60
        thrust = number(row, "ct") * APC_RHO * n * n * DIAMETER ** 4
        # The four-place coefficient, and newtons converted from pounds printed to three places.
        assert number(row, "thrust_n") == pytest.approx(thrust, abs=0.004 + 0.0007 * thrust)
        torque = number(row, "cp") * APC_RHO * n * n * DIAMETER ** 5 / (2 * math.pi)
        assert number(row, "torque_nm") == pytest.approx(torque, abs=0.0006 + 0.002 * torque)


def test_a_computed_block_starts_static_and_ends_at_zero_thrust():
    blocks = {}
    for row in rows_of("prop/apc-computed-advance.csv"):
        blocks.setdefault((row["prop"], row["rpm"]), []).append(row)
    assert len(blocks) == 9
    for block in blocks.values():
        given = [r for r in block if r["ct"] != ""]   # two blocks end in a row the served file leaves blank
        assert len(block) == 30 and len(given) >= 29 and number(block[0], "j") == 0 and abs(number(given[-1], "ct")) < 0.004
        for row in block:   # j = V / (n D), the speed in miles an hour
            assert number(row, "j") == pytest.approx(number(row, "v_mph") * 0.44704 / (number(row, "rpm") / 60 * DIAMETER), abs=0.0006)


def test_maxons_rows_agree_with_themselves():
    rows = rows_of("prop/maxon-apc-10x4.5mr-static.csv")
    assert len(rows) == 26
    for row in rows:
        thrust, efficiency = number(row, "thrust_g"), number(row, "efficiency_g_per_w")
        if row["power_electric_w"]:
            power = number(row, "power_electric_w")
            assert efficiency == pytest.approx(thrust / power, abs=0.06 + thrust * 0.5 / power ** 2)
            assert number(row, "supply_current_a") == pytest.approx(power / 22.2, abs=0.2)
        torque_per_thrust = number(row, "torque_mnm") / 1000 / (thrust * 9.80665 / 1000)
        assert 0.015 < torque_per_thrust < 0.019


def test_scorpions_watts_are_volts_times_amps():
    for row in rows_of("prop/scorpion-apc-10x5e-static.csv"):
        amps = number(row, "motor_current_a")
        assert number(row, "power_input_w") == pytest.approx(number(row, "input_v") * amps, abs=0.05 * amps + 0.1)


def test_flash_hobbys_rows_agree_with_themselves():
    rows = rows_of("motor-prop/flash-hobby-a3115-900kv.csv")
    assert [r["prop"] for r in rows] == ["FH1050"] * 6 + ["GF1050"] * 6 + ["HQ1050"] * 6
    for row in rows:
        power = number(row, "power_electric_w")
        assert power == pytest.approx(number(row, "supply_v") * number(row, "supply_current_a"), abs=0.6)
        assert number(row, "efficiency_g_per_w") == pytest.approx(number(row, "thrust_g") / power, abs=0.006)


def test_t_motors_power_is_the_shafts():
    rows = rows_of("motor-prop/t-motor-3115-900kv.csv")
    assert [int(r["throttle_pct"]) for r in rows] == list(range(10, 101, 10))
    for row in rows:
        speed, power, thrust = number(row, "rpm") * math.pi / 30, number(row, "power_shaft_w"), number(row, "thrust_g")
        assert power == pytest.approx(number(row, "torque_nm") * speed, abs=0.005 * speed + 0.5)   # the torque's rounding
        assert number(row, "efficiency_g_per_w") == pytest.approx(thrust / power, abs=0.006 + thrust * 0.5 / power ** 2)
        assert power < number(row, "supply_v") * number(row, "supply_current_a")
