"""w27-pilot-flight 1.3d, second part (D-174): drone.json's blade sheet is the hand script's (handcalc/blade_sheet3.py).

The prop's 5-inch helix at the stations, and the zero-lift angle and profile drag that give the props' static thrust and torque;
the lost blade's numbers are the literals the sim suite asserts (PropDamageTests, ShaftTests, DamageTests).
"""
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "handcalc"))

import blade_sheet3 as bs     # noqa: E402


def test_drone_json_holds_the_scripts_lines():
    assert bs.check() == []


def test_the_sections_give_the_static_point():
    v = bs.values()
    ct, cq = bs.uniform(v["zero_lift_angle_rad"], v["profile_drag"])
    assert ct * bs.Q == pytest.approx(18.97, abs=0.01)
    assert cq * bs.R / ct == pytest.approx(0.01787, abs=1e-5)


def test_a_lost_blade_is_one_of_three():
    v = bs.values()
    whole, gone = (bs.annular(tips, v["zero_lift_angle_rad"], v["profile_drag"]) for tips in ([1, 1, 1], [bs.X[0], 1, 1]))
    assert gone[0] / whole[0] == pytest.approx(0.756, abs=5e-4)
    assert gone[1] / whole[1] == pytest.approx(0.655, abs=5e-4)
    mass, first, _ = bs.lost(bs.X[0])
    assert (mass, first / mass) == pytest.approx((6.67e-3, 0.0550), rel=1e-3)
    pull = first * 781 ** 2
    loads, dents = bs.bearings(pull)
    assert (pull, *loads) == pytest.approx((224, 522, 298), abs=1)
    assert dents == pytest.approx((0.57e-6, 0.19e-6), abs=1e-8)
