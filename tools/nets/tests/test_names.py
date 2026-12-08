"""Tests for the names comparer (r0-safety-net 1.1; refactor-baseline: "A new failure cannot hide",
"A test that stops running is seen").

Every result file is synthetic, written here in the shape its tool writes it: no real run is read.
"""
import sys
from pathlib import Path
from xml.sax.saxutils import quoteattr

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import names  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
P, F, S = names.PASS, names.FAIL, names.SKIP
# A parameterized name with a decimal point and a non-ASCII sign, as known-red.txt holds them.
TILTED = "Fpv450.Sim.Tests.ContactStepTests.AFinerStep(asphalt, 0.5 m/s tilted 10\u00b0)"
BASE = {"Fpv450.Sim.Tests.A.Holds": P, "Fpv450.Sim.Tests.A.Breaks": P, "Fpv450.Sim.Tests.B.WasRed": F,
        TILTED: F, "Fpv450.Sim.Tests.C.Explicit": S}
TRX_OUTCOME = {P: "Passed", F: "Failed", S: "NotExecuted"}
NUNIT_RESULT = {P: "Passed", F: "Failed", S: "Skipped"}
JUNIT_CHILD = {P: "", F: '<failure message="m">trace</failure>', S: '<skipped message="s" />'}


def split(full):
    """A fully qualified NUnit name as the TRX logger splits it: the class, and the test's name."""
    cls = full.split("(")[0].rsplit(".", 1)[0]
    return cls, full[len(cls) + 1:]


def trx(tests):
    units, results = [], []
    for i, (full, outcome) in enumerate(tests.items()):
        cls, name = split(full)
        units.append(f'<UnitTest name={quoteattr(name)} id="t{i}"><Execution id="e{i}" />'
                     f'<TestMethod adapterTypeName="executor://nunit3testexecutor/" className={quoteattr(cls)} '
                     f'name={quoteattr(name)} /></UnitTest>')
        results.append(f'<UnitTestResult executionId="e{i}" testId="t{i}" testName={quoteattr(name)} '
                       f'duration="00:00:00.0100000" outcome="{TRX_OUTCOME[outcome]}" />')
    return ('<?xml version="1.0" encoding="utf-8"?>\n'
            '<TestRun id="r" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
            f'<Results>{"".join(results)}</Results><TestDefinitions>{"".join(units)}</TestDefinitions>'
            '<ResultSummary outcome="Completed"><Counters total="0" /></ResultSummary></TestRun>')


def nunit(tests):
    cases = "".join(f'<test-case id="{i}" name="n" fullname={quoteattr(full)} result="{NUNIT_RESULT[o]}" '
                    f'duration="0.01" />' for i, (full, o) in enumerate(tests.items()))
    return ('<?xml version="1.0" encoding="utf-8"?>\n<test-run id="2" result="Failed"><test-suite type="Assembly" '
            f'name="Fpv450.Tests.dll"><test-suite type="TestFixture" name="Fixture">{cases}</test-suite>'
            '</test-suite></test-run>')


def junit(tests):
    cases = "".join(f'<testcase classname={quoteattr(split(full)[0])} name={quoteattr(split(full)[1])} '
                    f'time="0.01">{JUNIT_CHILD[o]}</testcase>' for full, o in tests.items())
    return f'<?xml version="1.0" encoding="utf-8"?>\n<testsuites><testsuite name="pytest">{cases}</testsuite></testsuites>'


def smoke(tests):
    """A player's log: the checks between the engine's own lines; a skipped check is not written."""
    lines = ["Initialize engine version: 6000", "[Smoke] the flights' wind: Calm"]
    for what, o in tests.items():
        if o != S:
            lines += [f"[Smoke] {'ok   ' if o == P else 'FAIL '}{what}", "(Filename: C:/build/Log.cpp Line: 9)", ""]
    failed = sum(o == F for o in tests.values())
    lines.append(f"[Smoke] {'PASS' if not failed else 'FAIL'}: {failed} checks failed, 0 errors logged")
    return "\r\n".join(lines) + "\r\n"


WRITERS = {"trx": trx, "nunit": nunit, "junit": junit, "smoke": smoke}


def write_run(tmp_path, fmt, tests, name="run"):
    path = tmp_path / f"{name}.{fmt}"
    path.write_text(WRITERS[fmt](tests), encoding="utf-8")
    return path


def shown(fmt, name):
    """A name as the comparer prints it: a smoke check's numbers are masked."""
    return names.mask(name) if fmt == "smoke" else name


def run_main(*argv):
    return names.main([str(a) for a in argv])


@pytest.fixture
def frozen(tmp_path):
    """A baseline frozen from the base run in a format: (roster, red list)."""
    def make(fmt, tests=BASE):
        roster, red = tmp_path / f"{fmt}.roster.txt", tmp_path / f"{fmt}.red.txt"
        assert run_main("freeze", "--format", fmt, "--roster", roster, "--red", red,
                        write_run(tmp_path, fmt, tests, "base")) == 0
        return roster, red
    return make


@pytest.mark.parametrize("fmt", sorted(WRITERS))
def test_the_base_run_compares_the_same(fmt, frozen, tmp_path, capsys):
    roster, red = frozen(fmt)
    capsys.readouterr()
    assert run_main("compare", "--format", fmt, "--roster", roster, "--red", red,
                    write_run(tmp_path, fmt, BASE, "again")) == 0
    assert "the same names" in capsys.readouterr().out


@pytest.mark.parametrize("fmt", sorted(WRITERS))
def test_one_fixed_and_one_broken_with_the_count_unchanged_are_both_named(fmt, frozen, tmp_path, capsys):
    roster, red = frozen(fmt)
    run = dict(BASE) | {"Fpv450.Sim.Tests.B.WasRed": P, "Fpv450.Sim.Tests.A.Breaks": F}
    assert sum(o == F for o in run.values()) == sum(o == F for o in BASE.values())
    capsys.readouterr()
    assert run_main("compare", "--format", fmt, "--roster", roster, "--red", red, write_run(tmp_path, fmt, run)) == 1
    out = capsys.readouterr().out
    assert f"new 1: failing, not in the red list\n  {shown(fmt, 'Fpv450.Sim.Tests.A.Breaks')}\n" in out
    assert f"fixed 1: in the red list, passing\n  {shown(fmt, 'Fpv450.Sim.Tests.B.WasRed')}\n" in out
    assert "different names: new 1, fixed 1, gone 0" in out


@pytest.mark.parametrize("fmt", ["trx", "nunit", "junit"])
def test_a_test_that_stops_running_is_named_as_gone(fmt, frozen, tmp_path, capsys):
    roster, red = frozen(fmt)
    deleted = {k: v for k, v in BASE.items() if k != "Fpv450.Sim.Tests.A.Holds"}
    capsys.readouterr()
    assert run_main("compare", "--format", fmt, "--roster", roster, "--red", red, write_run(tmp_path, fmt, deleted)) == 1
    out = capsys.readouterr().out
    assert "gone 1: in the baseline, not run\n  Fpv450.Sim.Tests.A.Holds\n" in out
    assert "new 0" in out and "fixed 0" in out


@pytest.mark.parametrize("fmt", ["trx", "nunit", "junit"])
def test_a_red_test_made_explicit_is_gone_not_fixed(fmt, frozen, tmp_path, capsys):
    roster, red = frozen(fmt)
    capsys.readouterr()
    assert run_main("compare", "--format", fmt, "--roster", roster, "--red", red,
                    write_run(tmp_path, fmt, BASE | {TILTED: S})) == 1
    out = capsys.readouterr().out
    assert f"gone 1: in the baseline, not run\n  {TILTED} (skipped)\n" in out
    assert "fixed 0" in out


@pytest.mark.parametrize("fmt", ["trx", "nunit", "junit"])
def test_an_added_test_is_reported_and_fails_only_when_it_fails(fmt, frozen, tmp_path, capsys):
    roster, red = frozen(fmt)
    capsys.readouterr()
    assert run_main("compare", "--format", fmt, "--roster", roster, "--red", red,
                    write_run(tmp_path, fmt, BASE | {"Fpv450.Sim.Tests.D.Fresh": P}, "passing")) == 0
    out = capsys.readouterr().out
    assert "added 1: run, not in the roster\n  Fpv450.Sim.Tests.D.Fresh\n" in out
    assert "the same names, 1 added" in out
    assert run_main("compare", "--format", fmt, "--roster", roster, "--red", red,
                    write_run(tmp_path, fmt, BASE | {"Fpv450.Sim.Tests.D.Fresh": F}, "failing")) == 1
    out = capsys.readouterr().out
    assert "new 1: failing, not in the red list\n  Fpv450.Sim.Tests.D.Fresh\n" in out


def test_trx_names_are_the_class_and_the_test_name(tmp_path):
    run = names.read_run("trx", write_run(tmp_path, "trx", BASE))
    assert run == BASE
    assert TILTED in run


def test_the_red_list_reads_known_red_s_format(tmp_path):
    """Comments, a parameterized name with a decimal point and a degree sign, and an unstable mark."""
    path = tmp_path / "known-red.txt"
    path.write_text("# The sim suite's known-red tests.\n# One fully qualified NUnit name a line.\n"
                    f"Fpv450.Sim.Tests.B.WasRed\n\n# a group's note\n{TILTED}\n~ Fpv450.Sim.Tests.E.Flaky\n",
                    encoding="utf-8")
    red, unstable = names.read_list(path)
    assert red == {"Fpv450.Sim.Tests.B.WasRed", TILTED, "Fpv450.Sim.Tests.E.Flaky"}
    assert unstable == {"Fpv450.Sim.Tests.E.Flaky"}


def test_the_committed_red_list_holds_only_names(tmp_path):
    """tools/simtests/known-red.txt reads as names, and a TRX that fails exactly them compares the same."""
    red, _ = names.read_list(ROOT / "tools" / "simtests" / "known-red.txt")
    assert red
    assert all(n and not n.startswith("#") and n.startswith("Fpv450.") for n in red)
    roster = tmp_path / "roster.txt"
    roster.write_text("\n".join(sorted(red)) + "\n", encoding="utf-8")
    assert run_main("compare", "--format", "trx", "--roster", roster, "--red", ROOT / "tools" / "simtests" / "known-red.txt",
                    write_run(tmp_path, "trx", {n: F for n in red})) == 0


def test_freeze_writes_sorted_lists_that_read_back(frozen):
    roster, red = frozen("trx")
    assert names.read_list(roster) == ({n for n, o in BASE.items() if o != S}, set())
    assert names.read_list(red) == ({"Fpv450.Sim.Tests.B.WasRed", TILTED}, set())
    body = [s for s in roster.read_text(encoding="utf-8").splitlines() if not s.startswith("#")]
    assert body == sorted(body)


def test_an_unstable_test_is_listed_with_both_results_and_either_compares_the_same(tmp_path, capsys):
    first = write_run(tmp_path, "trx", BASE | {"Fpv450.Sim.Tests.A.Holds": F}, "first")
    second = write_run(tmp_path, "trx", BASE, "second")
    roster, red = tmp_path / "roster.txt", tmp_path / "red.txt"
    assert run_main("freeze", "--format", "trx", "--roster", roster, "--red", red, first, second) == 0
    assert "unstable: Fpv450.Sim.Tests.A.Holds: fail, pass" in capsys.readouterr().out
    assert "~ Fpv450.Sim.Tests.A.Holds" in red.read_text(encoding="utf-8").splitlines()
    for run in (first, second):
        assert run_main("compare", "--format", "trx", "--roster", roster, "--red", red, run) == 0


def test_freeze_refuses_a_name_that_runs_in_some_runs_only(tmp_path, capsys):
    first = write_run(tmp_path, "trx", BASE, "first")
    second = write_run(tmp_path, "trx", BASE | {"Fpv450.Sim.Tests.A.Holds": S}, "second")
    roster = tmp_path / "roster.txt"
    assert run_main("freeze", "--format", "trx", "--roster", roster, "--red", tmp_path / "red.txt", first, second) == 1
    assert "  Fpv450.Sim.Tests.A.Holds: pass, skip" in capsys.readouterr().out
    assert not roster.exists()


def test_freeze_refuses_failures_without_a_red_list(tmp_path, capsys):
    roster = tmp_path / "roster.txt"
    assert run_main("freeze", "--format", "trx", "--roster", roster, write_run(tmp_path, "trx", BASE)) == 1
    assert "2 names fail and no --red is given" in capsys.readouterr().out
    assert not roster.exists()


def test_smoke_lines_are_held_with_their_numbers_masked(tmp_path, capsys):
    base = {"climbed 1.23 m on House": P, "the hover holds at -0.03 m/s": P, "armed on House": P,
            "seed 4471, 2 legs bent": P}
    roster, red = tmp_path / "smoke-lines.txt", tmp_path / "smoke-red.txt"
    assert run_main("freeze", "--format", "smoke", "--roster", roster, "--red", red,
                    write_run(tmp_path, "smoke", base, "base")) == 0
    lines = names.read_list(roster)[0]
    assert {"climbed <n> m on House", "the hover holds at <n> m/s", "seed <n>, <n> legs bent",
            "verdict: <n> checks failed, <n> errors logged"} <= lines
    other = {"climbed 1.31 m on House": P, "the hover holds at 0.02 m/s": P, "armed on House": P,
             "seed 9, 3 legs bent": P}
    assert run_main("compare", "--format", "smoke", "--roster", roster, "--red", red,
                    write_run(tmp_path, "smoke", other, "other")) == 0
    capsys.readouterr()
    cut = {k: v for k, v in other.items() if k != "armed on House"} | {"climbed 1.31 m on House": F}
    assert run_main("compare", "--format", "smoke", "--roster", roster, "--red", red,
                    write_run(tmp_path, "smoke", cut, "cut")) == 1
    out = capsys.readouterr().out
    assert "gone 1: in the baseline, not run\n  armed on House\n" in out
    assert "  climbed <n> m on House\n" in out and "  verdict: <n> checks failed, <n> errors logged\n" in out


def test_an_error_line_fails_the_smoke_verdict_by_name(tmp_path, capsys):
    """Every check passes but an error was logged: the verdict line is the name that moved."""
    roster = tmp_path / "smoke-lines.txt"
    base = write_run(tmp_path, "smoke", {"armed on House": P}, "base")
    assert run_main("freeze", "--format", "smoke", "--roster", roster, base) == 0
    errored = tmp_path / "errored.smoke"
    errored.write_text(base.read_text(encoding="utf-8").replace("0 checks failed, 0 errors", "0 checks failed, 1 errors")
                       .replace("[Smoke] PASS:", "[Smoke] FAIL:"), encoding="utf-8")
    capsys.readouterr()
    assert run_main("compare", "--format", "smoke", "--roster", roster, errored) == 1
    assert "new 1: failing, not in the red list\n  verdict: <n> checks failed, <n> errors logged\n" in capsys.readouterr().out


def test_the_walk_throwing_is_not_a_check(tmp_path):
    log = tmp_path / "threw.smoke"
    log.write_text("[Smoke] ok   menu shown\n[Smoke] FAIL: the walk threw System.Exception: x\n"
                   "[Smoke] FAIL: 0 checks failed, 1 errors logged\n", encoding="utf-8")
    assert names.read_run("smoke", log) == {"menu shown": P, "verdict: <n> checks failed, <n> errors logged": F}


def test_a_repeated_name_is_counted_by_occurrence(tmp_path):
    log = tmp_path / "repeat.smoke"
    log.write_text("[Smoke] ok   leg 1 shows\n[Smoke] FAIL leg 2 shows\n[Smoke] ok   leg 3 shows\n", encoding="utf-8")
    assert names.read_run("smoke", log) == {"leg <n> shows": P, "leg <n> shows [2]": F, "leg <n> shows [3]": P}


def test_shot_names_are_held_by_name(tmp_path, capsys):
    def shots(folder, stems):
        folder.mkdir()
        (folder / "flights").mkdir()
        (folder / "seq").mkdir()
        (folder / "seq" / "01_punch.png").write_bytes(b"")
        (folder / "flights" / "a.log").write_bytes(b"")
        for stem in stems:
            (folder / f"{stem}.png").write_bytes(b"")
        return folder
    base = shots(tmp_path / "base", ["01_menu", "02_hills_cruise_1", "03_hills_cruise_2", "04_play_house"])
    roster = tmp_path / "smoke-shots.txt"
    assert run_main("freeze", "--format", "shots", "--roster", roster, base) == 0
    assert names.read_list(roster)[0] == {"<n>_menu", "<n>_hills_cruise_<n>", "<n>_hills_cruise_<n> [2]", "<n>_play_house"}
    capsys.readouterr()
    cut = shots(tmp_path / "cut", ["01_menu", "02_hills_cruise_1", "03_play_house"])
    assert run_main("compare", "--format", "shots", "--roster", roster, cut) == 1
    assert "gone 1: in the baseline, not run\n  <n>_hills_cruise_<n> [2]\n" in capsys.readouterr().out


@pytest.mark.parametrize("fmt", ["trx", "nunit", "junit", "smoke", "shots"])
def test_a_result_that_cannot_be_read_is_not_comparable(fmt, tmp_path, capsys):
    roster = tmp_path / "roster.txt"
    roster.write_text("Fpv450.Sim.Tests.A.Holds\n", encoding="utf-8")
    empty = tmp_path / "empty.txt"
    empty.write_text("" if fmt == "smoke" else "<not-a-result />", encoding="utf-8")
    assert run_main("compare", "--format", fmt, "--roster", roster, empty) == 2
    assert capsys.readouterr().out.startswith("not comparable: ")
    assert run_main("compare", "--format", fmt, "--roster", roster, tmp_path / "missing") == 2


def test_the_cli_runs_as_a_script(tmp_path):
    import subprocess
    roster = tmp_path / "roster.txt"
    roster.write_text("Fpv450.Sim.Tests.A.Holds\n", encoding="utf-8")
    run = write_run(tmp_path, "nunit", {"Fpv450.Sim.Tests.A.Holds": P})
    r = subprocess.run([sys.executable, str(ROOT / "tools" / "nets" / "names.py"), "compare", "--format", "nunit",
                        "--roster", str(roster), str(run)], capture_output=True, text=True)
    assert r.returncode == 0, r.stdout + r.stderr
    assert "the same names" in r.stdout
