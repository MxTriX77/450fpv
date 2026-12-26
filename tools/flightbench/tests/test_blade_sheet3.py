"""w27-pilot-flight 1.9h-1 (and 1.3d, D-174): drone.json's blade sheet is the measured prop's (handcalc/blade_sheet3.py).

The reference sheet's chord, thickness and pitch at the stations, the published mass, and the zero-lift angle and profile drag that
give the props' static thrust and torque; the lost blade's numbers are the literals the sim suite asserts (PropDamageTests,
ShaftTests, DamageTests).
"""
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "handcalc"))

import blade_sheet3 as bs     # noqa: E402


def test_drone_json_holds_the_scripts_lines():
    assert bs.check() == []


def test_the_check_fails_a_wrong_sheet():
    root, mass, fit, shifted, rootless, edges = (" ".join(bs.faults(sheet)) for sheet in bs.known_wrongs().values())
    assert "the chord is not the reference's at 29 stations" in root and "weighs 24.59 g" in root and "elements" not in root
    assert mass == "the prop weighs 23.03 g for the published 23.3"
    assert fit.startswith("its elements give 24.60 N") and "weighs" not in fit
    assert "the chord is not the reference's at 39 stations" in shifted and "elements" not in shifted
    assert rootless == "its roots weigh 0.000 g a blade for the reference's 0.320 the prop weighs 24.26 g for the published 23.3"
    assert edges.startswith("the leading edge is not the reference's at 3") and "the trailing edge is not the reference's at 3" in edges and "chord" not in edges


def test_the_thickness_closes_the_published_mass():
    assert (bs.closed(0.685)[3], bs.closed(0.70)[3], bs.closed(0.75)[3]) == pytest.approx((1.026, 0.984, 0.859), abs=5e-4)
    assert 3 * bs.root_mass(0.685) == pytest.approx(0.96e-3, abs=5e-6)


def test_the_sections_give_the_static_point():
    ct, cq = bs.uniform(bs.BLADE["zero_lift_angle_rad"], bs.BLADE["profile_drag"])
    assert ct * bs.Q == pytest.approx(18.97, abs=0.01)
    assert cq * bs.R / ct == pytest.approx(0.01787, abs=1e-5)


def test_a_lost_blade_is_one_of_three():
    whole, gone = (bs.annular(tips, bs.BLADE["zero_lift_angle_rad"], bs.BLADE["profile_drag"]) for tips in ([1, 1, 1], [bs.X[0], 1, 1]))
    assert gone[0] / whole[0] == pytest.approx(0.769, abs=5e-4)
    assert gone[1] / whole[1] == pytest.approx(0.666, abs=5e-4)
    mass, first, _ = bs.lost(bs.X[0])
    assert (mass, first / mass) == pytest.approx((6.348e-3, 0.0544), rel=1e-3)
    pull = first * 781 ** 2
    loads, dents = bs.bearings(pull)
    assert (pull, *loads) == pytest.approx((211, 491, 281), abs=1)
    assert dents == pytest.approx((0.50e-6, 0.16e-6), abs=1e-8)
