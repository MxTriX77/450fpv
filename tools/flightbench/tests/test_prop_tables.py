"""w26-aero-validation 1.4 on the three-blade prop (D-174): drone.json's props tables are prop_tables.py's, digit for digit.

The script builds them from the digitised rows by design 6.1's rule (prop3.md 7.7, D-161's equal Reynolds number); drone.json
is never edited by hand. The literals at 9,000 rpm are the hand's (prop_tables.py section 1).
"""
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/flightbench/handcalc"))

import aero_prop3 as p3      # noqa: E402
import prop_tables as pt     # noqa: E402


def test_drone_json_holds_the_scripts_lines():
    assert pt.check() == []


def test_the_reference_values_are_the_hands():
    v, _ = pt.build()
    assert v["k_t_n_per_rad2_s2"] == 2.136e-5
    assert v["kappa_m"] == 0.01787
    assert v["reference_rpm"] == 9000


def test_the_table_is_its_steps_on_the_reference_airs_axis():
    v, n = pt.build()
    assert 0.9412 < pt.REYNOLDS < 0.9414
    ct9 = v["k_t_n_per_rad2_s2"] * p3.ap.CT_PER_KT
    for s in p3.steps():
        rpm = round(s["rpm"] * pt.REYNOLDS)
        ratio = v["static_thrust_ratio"][v["static_rpm"].index(rpm)]
        assert abs(ratio * ct9 / s["ct"] - 1) < 5e-4, s["thr"]   # the rounding only
    at = v["static_rpm"].index(9000)
    assert v["static_thrust_ratio"][at] == 1 and v["static_torque_ratio"][at] == 1
    assert v["static_rpm"] == sorted(set(v["static_rpm"]))


def test_the_inflow_runs_from_static_to_zero_thrust():
    v, _ = pt.build()
    js, ts, qs = v["inflow_advance_ratio"], v["inflow_thrust_ratio"], v["inflow_torque_ratio"]
    assert (js[0], ts[0], qs[0]) == (0, 1, 1)
    assert all(b > a for a, b in zip(js, js[1:]))
    assert ts[-1] == 0 and all(t > 0 for t in ts[:-1])
    assert 0.645 < js[-1] < 0.650   # prop3.md 7.5: about 0.648
