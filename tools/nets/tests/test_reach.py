"""Tests for the reach of the pinned set (r0-safety-net 2.1; physics-nets: "The pinned flights' reach is measured and
published", "An unreached edit stops the unit", "New code must be flown too", "A hole is closed before the edit").

The collector's files are synthetic, written here in the shape Microsoft.CodeCoverage writes them, and the collector
itself is stubbed: no dotnet test runs. The diff check runs on a throwaway repository, with the machine's hooks off.
"""
import subprocess
import sys
from pathlib import Path
from xml.sax.saxutils import quoteattr

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import reach  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
WIN = "D:\\clone\\unity\\Packages\\com.fpv450.sim\\Runtime\\"


def cobertura(classes):
    """classes: [(type name, filename, [(method, [(line, hits)])])], as the collector writes them."""
    body = []
    for name, filename, methods in classes:
        ms = "".join(f'<method name={quoteattr(m)} signature="()"><lines>'
                     + "".join(f'<line number="{n}" hits="{h}" branch="False" />' for n, h in lines)
                     + "</lines></method>" for m, lines in methods)
        body.append(f'<class name={quoteattr(name)} filename={quoteattr(filename)}><methods>{ms}</methods>'
                    f'<lines /></class>')
    return ('<?xml version="1.0" encoding="utf-8"?><coverage version="1.9"><packages>'
            f'<package name="Fpv450.Sim"><classes>{"".join(body)}</classes></package></packages></coverage>')


def write(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8", newline="\n")
    return path


# ---- the pinned set ----

def test_blank_keeps_every_offset_and_hides_comments_strings_and_characters():
    src = ('class A { // { 0x0123456789ABCDEF\n'
           '  /* } */ string s = "}", t = $"{(b ? "}" : "{")} {{", u = @"a""}"; char c = \'}\', d = \'\\\'\';\n'
           '}\n')
    out = reach.blank(src)
    assert len(out) == len(src) and out.count("\n") == src.count("\n")
    assert out.count("{") == 1 and out.count("}") == 1, out
    assert "0x" not in out and "string s =" in out and "char c =" in out


def test_a_fixture_is_pinned_by_a_hash_literal_or_a_named_one(tmp_path):
    ns = "namespace Fpv450.Sim.Tests\n{\n%s\n}\n"
    write(tmp_path / "PinTests.cs", ns % (
        "    public sealed class PinTests\n    {\n        [Test]\n        public void Pinned() => "
        "Assert.That(Fly(), Is.EqualTo(0x384EF46138EBA04EUL));\n    }"))
    write(tmp_path / "Flights.cs", ns % (
        "    static class Flights\n    {\n        public const ulong PoweredHash = 0xB55BD5DCB5C7C252UL, "
        "RangeHash = 0x8106C2D393DFAA8DUL;\n    }"))
    write(tmp_path / "Sub" / "UsesTests.cs", ns % (
        "    public sealed class UsesTests\n    {\n        [TestCase(1)]\n        public void Named(int i) => "
        "Assert.That(Fly(i), Is.EqualTo(Flights.RangeHash));\n    }"))
    write(tmp_path / "FnvTests.cs", ns % (
        "    public sealed class FnvTests\n    {\n        [Test]\n        public void Twice()\n        {\n"
        "            ulong h = 0xCBF29CE484222325UL, g = 0x9E3779B97F4A7C15UL;\n"
        "            Assert.That(Fly(h), Is.EqualTo(Fly(g)));\n        }\n    }"))
    write(tmp_path / "CommentTests.cs", ns % (
        "    public sealed class CommentTests\n    {\n        // the old pin 0x3695FC49DCA906DC\n"
        "        /* and 0x1152D64875230761 */\n        [Test]\n        public void Old() => "
        "Assert.That(Text(), Is.EqualTo(\"0x557DEBE410FAEEA1\"));\n    }"))
    write(tmp_path / "HelperOnly.cs", ns % (
        "    public sealed class HelperOnly\n    {\n        public const ulong Pin = 0xDC85BA160EB0415CUL;\n    }"))
    fixtures = reach.pinned_fixtures(tmp_path)
    assert list(fixtures) == ["Fpv450.Sim.Tests.PinTests", "Fpv450.Sim.Tests.UsesTests"]
    assert fixtures["Fpv450.Sim.Tests.PinTests"] == ("PinTests.cs", ["0x384EF46138EBA04E at PinTests.cs:6"])
    assert fixtures["Fpv450.Sim.Tests.UsesTests"] == ("UsesTests.cs",
                                                      ["0x8106C2D393DFAA8D (Flights.RangeHash) at UsesTests.cs:6"])
    assert reach.test_filter(fixtures) == ("FullyQualifiedName~Fpv450.Sim.Tests.PinTests.|"
                                           "FullyQualifiedName~Fpv450.Sim.Tests.UsesTests.")


def test_a_source_whose_braces_do_not_balance_is_not_comparable(tmp_path):
    write(tmp_path / "Broken.cs", "class Broken\n{\n    [Test] public void T() { var s = \"\\\"; }\n}\n")
    with pytest.raises(reach.NotComparable, match="Broken.cs"):
        reach.pinned_fixtures(tmp_path)


def test_the_suite_s_own_pinned_set_and_hubs():
    fixtures = reach.pinned_fixtures(ROOT / reach.TESTS)
    for name in ("GoldenFlightTests", "LogHeaderPinTests", "MapWindTests", "WorldHashTests"):
        assert f"Fpv450.Sim.Tests.{name}" in fixtures
    assert "Fpv450.Sim.Tests.AeroTests" not in fixtures
    files = reach.core_files(ROOT)
    for hub in reach.HUBS:
        assert any(reach.fnmatch.fnmatchcase(f, hub) for f in files), f"the hub {hub} names no file of the core"


# ---- the collector's file ----

def test_cobertura_lines_by_core_file_and_source_method(tmp_path):
    xml = write(tmp_path / "c.xml", cobertura([
        ("Fpv450.Sim.Log.LogHeader", WIN + "Log\\LogHeader.cs",
         [("Encode", [(10, 1), (11, 0), (12, 0)]), ("<Encode>b__182_0", [(11, 0), (12, 1)])]),
        ("Fpv450.Sim.World.MapWorld.<>c__DisplayClass105_0", WIN + "World\\MapWorld.cs",
         [("<Load>b__0", [(40, 0)]), ("<.ctor>g__Excess|31_0", [(50, 1)])]),
        ("Fpv450.Sim.World.MapWorld.<Cells>d__12", WIN + "World\\MapWorld.cs", [("MoveNext", [(60, 1)])]),
        ("Fpv450.Sim.World.MapWorld.RegionCache", WIN + "World\\MapWorld.cs", [("Get", [(70, 0)])]),
        ("Fpv450.Sim.Tests.GoldenFlightTests", "D:\\clone\\unity\\Packages\\com.fpv450.sim\\Tests\\G.cs",
         [("Pinned", [(5, 1)])]),
        ("NUnit.Framework.Assert", "C:\\src\\Assert.cs", [("That", [(1, 1)])]),
    ]))
    lines = reach.read_cobertura(xml)
    assert set(lines) == {"Log/LogHeader.cs", "World/MapWorld.cs"}
    assert lines["Log/LogHeader.cs"] == {10: [True, "LogHeader.Encode"], 11: [False, "LogHeader.Encode"],
                                         12: [True, "LogHeader.Encode"]}
    assert lines["World/MapWorld.cs"] == {40: [False, "MapWorld.Load"], 50: [True, "MapWorld..ctor"],
                                          60: [True, "MapWorld.Cells"], 70: [False, "MapWorld.RegionCache.Get"]}


def test_an_unreadable_collector_file_is_not_comparable(tmp_path):
    with pytest.raises(reach.NotComparable):
        reach.read_cobertura(write(tmp_path / "c.xml", "<coverage><packages>"))


def test_the_report_gives_each_file_s_share_and_each_hub_method_s_unrun_lines():
    lines = {"Flight/FlightCore.cs": {10: [True, "FlightCore.Advance"], 11: [False, "FlightCore.Advance"],
                                      13: [False, "FlightCore.Advance"], 20: [True, "FlightCore.Advance"],
                                      21: [False, "FlightCore.Advance"], 30: [True, "FlightCore.Step"]},
             "Math/DetMath.cs": {5: [True, "DetMath.Cbrt"], 6: [False, "DetMath.Cbrt"]},
             "World/WakeGrid.cs": {7: [False, "WakeGrid.Rebuild"]}}
    m = {"fixtures": {"Fpv450.Sim.Tests.PinTests": ("PinTests.cs", ["0x0123456789ABCDEF at PinTests.cs:6"])},
         "lines": lines, "seconds": 61.4, "tests": "3 passed, 0 failed, 0 skipped of 3"}
    files = ["Flight/FlightCore.cs", "Flight/IClock.cs", "Math/DetMath.cs", "World/WakeGrid.cs"]
    crossed = {"Flight/FlightCore.cs": ["r2-step-phases 2.29", "r2-step-speed 2.12", "r2-step-speed 2.14"],
               "World/WakeGrid.cs": ["r2-law-switches 2.06"]}
    text = reach.report("abc", m, files, crossed, ["r2-step-speed 2.16: sim/** (a folder, not a file)"])
    assert "executed lines of the core: 4 of 9 (44.4 %)" in text
    assert "   50.0 %      3/6      Flight/FlightCore.cs" in text
    assert "      no code          Flight/IClock.cs" in text
    assert "Flight/FlightCore.cs  50.0 %  [hub; r2-step-phases 2.29; r2-step-speed 2.12, 2.14]" in text
    assert "  FlightCore.Advance  2/5  unrun: 11-13, 21" in text
    assert "FlightCore.Step" not in text.split("hub files")[1].split("r2-* fence entries")[0]
    assert "  (1 of 2 methods run on every line)" in text
    assert "World/WakeGrid.cs  0.0 %  [r2-law-switches 2.06]" in text
    assert "Math/DetMath.cs  " not in text  # neither a hub nor fenced
    assert "  r2-step-speed 2.16: sim/** (a folder, not a file)" in text
    assert "  Fpv450.Sim.Tests.PinTests (PinTests.cs): 0x0123456789ABCDEF at PinTests.cs:6" in text
    assert reach.executed_text(files, lines) == ("Flight/FlightCore.cs: 10, 20, 30\nFlight/IClock.cs: no code\n"
                                                 "Math/DetMath.cs: 5\nWorld/WakeGrid.cs: -\n")


def test_fences_are_crossed_by_file(tmp_path):
    write(tmp_path / "openspec/changes/r2-step-speed/tasks.md",
          "- [ ] 2.07 [physics-engineer] Cut the pass.\n"
          "  - **Files:** `sim/Tether/{FiberContacts,FiberLine}.cs` ⛓, `simtests/` (its tests)\n"
          "- [x] 2.13 [physics-engineer] The stems.\n"
          "  - **Files:** `sim/Contact/ContactModel*.cs` ⛓, `sim/Flight/` (the readers), `sim/**`, "
          "`sim/Flight/HostThreads.cs`, `app/App/AppFlow.cs` ⛓\n")
    write(tmp_path / "openspec/changes/r1-test-loop/tasks.md",
          "- [ ] 1.06 x\n  - **Files:** `sim/Wind/WindField.cs`\n")
    files = ["Contact/ContactModel.Tips.cs", "Contact/ContactModel.cs", "Tether/FiberLine.cs", "Wind/WindField.cs"]
    crossed, other = reach.fences(tmp_path, files)
    assert crossed == {"Tether/FiberLine.cs": ["r2-step-speed 2.07"],
                       "Contact/ContactModel.Tips.cs": ["r2-step-speed 2.13"],
                       "Contact/ContactModel.cs": ["r2-step-speed 2.13"]}
    assert other == ["r2-step-speed 2.07: sim/Tether/FiberContacts.cs (no file of the core today)",
                     "r2-step-speed 2.13: sim/Flight/ (a folder, not a file)",
                     "r2-step-speed 2.13: sim/** (a folder, not a file)",
                     "r2-step-speed 2.13: sim/Flight/HostThreads.cs (no file of the core today)"]


# ---- one measurement, the collector stubbed ----

def test_measure_runs_the_pinned_fixtures_under_the_collector(tmp_path, monkeypatch):
    write(tmp_path / reach.TESTS / "PinTests.cs", "class PinTests\n{\n    [Test] public void T() => "
          "Assert.That(F(), Is.EqualTo(0x384EF46138EBA04EUL));\n}\n")
    calls = []

    def run(cmd, cwd, **kw):
        calls.append(cmd)
        results = Path(cmd[cmd.index("--results-directory") + 1])
        write(results / "guid" / "user_MACHINE_stamp.cobertura.xml", cobertura(
            [("Fpv450.Sim.Math.DetMath", WIN + "Math\\DetMath.cs", [("Cbrt", [(81, 1), (83, 0)])])]))
        return subprocess.CompletedProcess(cmd, 0, "Passed!  - Failed:     0, Passed:     2, Skipped:     0, "
                                                   "Total:     2, Duration: 1 s - Fpv450.Sim.Tests.dll (net10.0)\n", "")

    monkeypatch.setattr(reach.subprocess, "run", run)
    m = reach.measure(tmp_path, tmp_path / "out")
    assert calls[0][:5] == ["dotnet", "test", str(tmp_path / "tools/simtests"), "-c", "Release"]
    assert calls[0][calls[0].index("--filter") + 1] == "FullyQualifiedName~PinTests."
    assert calls[0][calls[0].index("--collect") + 1] == "Code Coverage;Format=cobertura"
    assert m["lines"] == {"Math/DetMath.cs": {81: [True, "DetMath.Cbrt"], 83: [False, "DetMath.Cbrt"]}}
    assert m["tests"] == "2 passed, 0 failed, 0 skipped of 2"
    assert sorted(p.name for p in (tmp_path / "out").iterdir()) == ["coverage.cobertura.xml", "dotnet-test.log"]


@pytest.mark.parametrize("stdout, made, why", [
    ("error CS1002: ; expected\n", False, "no coverage"),
    ("No test matches the given testcase filter\nPassed!  - Failed: 0, Passed: 0, Skipped: 0, Total: 0\n", True,
     "the filter ran no test"),
])
def test_a_run_with_no_coverage_or_no_test_is_not_comparable(tmp_path, monkeypatch, stdout, made, why):
    write(tmp_path / reach.TESTS / "PinTests.cs", "class PinTests { [Test] public void T() { var h = 0x384EF46138EBA04E; } }")

    def run(cmd, cwd, **kw):
        if made:
            write(Path(cmd[cmd.index("--results-directory") + 1]) / "g" / "x.cobertura.xml", cobertura([]))
        return subprocess.CompletedProcess(cmd, 1, stdout, "")

    monkeypatch.setattr(reach.subprocess, "run", run)
    with pytest.raises(reach.NotComparable, match=why):
        reach.measure(tmp_path, tmp_path / "out")


# ---- the diff check, on a throwaway repository with a stubbed collector ----

UNRUN = "/*unrun*/"


def fake_measure(tree, out):
    """A collector: every line of the core with code is listed, and executed unless it holds /*unrun*/."""
    lines = {}
    for f in reach.core_files(tree):
        for n, text in enumerate((Path(tree) / reach.CORE / f).read_text(encoding="utf-8").splitlines(), 1):
            code = text.strip()
            if code and not code.startswith("//") and code not in "{}":
                lines.setdefault(f, {})[n] = [UNRUN not in code, "Core.Step"]
    return {"fixtures": {"T": ("T.cs", ["0x0123456789ABCDEF at T.cs:1"])}, "lines": lines, "seconds": 1.0,
            "tests": "1 passed, 0 failed, 0 skipped of 1"}


CORE_FILE = reach.CORE + "Flight/Core.cs"
BASE = "class Core\n{\n    void Step()\n    {\n        x = 1;\n        if (storm)\n            y = 2; /*unrun*/\n    }\n}\n"


class Repo:
    def __init__(self, path):
        self.path = path
        path.mkdir(parents=True)
        hooks = path.parent / "no-hooks"
        hooks.mkdir()
        self.git("init", "-q", "-b", "line")
        self.git("config", "core.hooksPath", str(hooks))

    def git(self, *args):
        r = subprocess.run(["git", "-C", str(self.path), "-c", "user.name=t", "-c", "user.email=t@t",
                            "-c", "commit.gpgsign=false", *args], capture_output=True, text=True)
        assert r.returncode == 0, r.stderr
        return r.stdout.strip()

    def commit(self, files):
        for rel, text in files.items():
            write(self.path / rel, text)
        self.git("add", *files)
        self.git("commit", "-q", "-m", "c")
        return self.git("rev-parse", "HEAD")


@pytest.fixture
def repo(tmp_path, monkeypatch):
    r = Repo(tmp_path / "repo")
    monkeypatch.setattr(reach, "ROOT", r.path)
    monkeypatch.setattr(reach, "measure", fake_measure)
    return r


def check(repo, rng, capsys):
    code = reach.main(["--diff", rng])
    out = capsys.readouterr().out
    assert not [p for p in repo.git("worktree", "list").splitlines()[1:]], "a scratch worktree was left behind"
    return code, out


def test_a_changed_line_no_pinned_flight_takes_fails_by_file_method_and_line(repo, capsys):
    base = repo.commit({CORE_FILE: BASE})
    head = repo.commit({CORE_FILE: BASE.replace("y = 2;", "y = 3;")})
    code, out = check(repo, f"{base}..{head}", capsys)
    assert code == 1
    assert "not executed at the base: Flight/Core.cs:7  Core.Step  | y = 2; /*unrun*/" in out
    assert "not executed at the head: Flight/Core.cs:7  Core.Step  | y = 3; /*unrun*/" in out
    assert "fail: 2 changed lines" in out


def test_new_code_no_pinned_flight_executes_fails_at_the_head(repo, capsys):
    base = repo.commit({CORE_FILE: BASE})
    head = repo.commit({CORE_FILE: BASE.replace("        x = 1;\n", "        x = 1;\n        z = 4; /*unrun*/\n"),
                        reach.CORE + "Flight/New.cs": "class New\n{\n    int A() => 1; /*unrun*/\n}\n"})
    code, out = check(repo, f"{base}..{head}", capsys)
    assert code == 1
    assert "base: no line removed or changed, not measured" in out
    assert "not executed at the head: Flight/Core.cs:6  Core.Step  | z = 4; /*unrun*/" in out
    assert "not executed at the head: Flight/New.cs:3  Core.Step" in out


def test_an_executed_change_and_a_comment_pass(repo, capsys):
    base = repo.commit({CORE_FILE: BASE})
    head = repo.commit({CORE_FILE: BASE.replace("x = 1;", "x = 5;").replace("    void Step", "    // flown\n    void Step"),
                        "tools/other.py": "print(1)\n"})
    code, out = check(repo, f"{base}..{head}", capsys)
    assert code == 0, out
    assert "pass: every changed line" in out


def test_a_hole_closed_on_the_base_passes(repo, capsys):
    repo.commit({CORE_FILE: BASE})
    flown = repo.commit({CORE_FILE: BASE.replace(" /*unrun*/", "")})  # a characterization flight now takes the branch
    head = repo.commit({CORE_FILE: BASE.replace(" /*unrun*/", "").replace("y = 2;", "y = 3;")})
    assert check(repo, f"{flown}..{head}", capsys)[0] == 0


def test_no_change_to_the_core_runs_nothing(repo, capsys, monkeypatch):
    base = repo.commit({CORE_FILE: BASE})
    head = repo.commit({"docs/notes.md": "x\n", reach.CORE + "Flight/Core.cs.meta": "guid: 1\n"})
    monkeypatch.setattr(reach, "measure", lambda *a: pytest.fail("measured"))
    code, out = check(repo, f"{base}..{head}", capsys)
    assert code == 0 and "no line of the core changed" in out


def test_the_working_tree_is_the_head_when_none_is_given(repo, capsys):
    base = repo.commit({CORE_FILE: BASE})
    write(repo.path / CORE_FILE, BASE.replace("y = 2;", "y = 9;"))
    code, out = check(repo, base, capsys)
    assert code == 1
    assert "(the working tree)" in out
    assert "not executed at the head: Flight/Core.cs:7  Core.Step  | y = 9; /*unrun*/" in out
    code, out = check(repo, f"{base}..", capsys)  # as git reads it: <base>..HEAD, the edit left out
    assert code == 0 and "no line of the core changed" in out


def test_a_bad_revision_or_a_failed_run_is_not_comparable(repo, capsys, monkeypatch):
    base = repo.commit({CORE_FILE: BASE})
    assert check(repo, f"{base}..nothing-here", capsys)[0] == 2
    head = repo.commit({CORE_FILE: BASE.replace("x = 1;", "x = 5;")})

    def broken(tree, out):
        raise reach.NotComparable("dotnet test exited 1 with no coverage")

    monkeypatch.setattr(reach, "measure", broken)
    code, out = check(repo, f"{base}..{head}", capsys)
    assert code == 2 and "not comparable: dotnet test exited 1" in out


def test_changed_lines_from_a_unified_diff():
    text = "\n".join([
        "diff --git a/x b/x",
        f"--- a/{reach.CORE}Flight/A.cs", f"+++ b/{reach.CORE}Flight/A.cs",
        "@@ -10,2 +10,3 @@", "@@ -30,2 +31,0 @@", "@@ -40,0 +42 @@", "@@ -50 +52 @@",
        f"--- a/{reach.CORE}Flight/Old.cs", f"+++ b/{reach.CORE}Flight/Renamed.cs", "@@ -3 +3 @@",
        "--- /dev/null", f"+++ b/{reach.CORE}Flight/Added.cs", "@@ -0,0 +1,2 @@",
        f"--- a/{reach.CORE}Flight/Gone.cs", "+++ /dev/null", "@@ -1,2 +0,0 @@",
        f"--- a/{reach.CORE}Flight/A.cs.meta", f"+++ b/{reach.CORE}Flight/A.cs.meta", "@@ -1 +1 @@",
        "--- a/tools/x.cs", "+++ b/tools/x.cs", "@@ -1 +1 @@", ""])
    base, head = reach.changed_lines(text)
    assert base == {"Flight/A.cs": {10, 11, 30, 31, 50}, "Flight/Old.cs": {3}, "Flight/Gone.cs": {1, 2}}
    assert head == {"Flight/A.cs": {10, 11, 12, 42, 52}, "Flight/Renamed.cs": {3}, "Flight/Added.cs": {1, 2}}
