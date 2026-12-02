"""Tests for the shader variant report and its budget (r1-build-time, unit 1.03).

The logs are synthetic, in the shape Unity 6 writes them: no real build log is read or committed.
"""
import json
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import shader_report  # noqa: E402


def funnel(name, stage, kept, space="8"):
    return (f'  Pass "{name}" ({stage})\n'
            "    Target graphics API: d3d11\n"
            f"    Full variant space:         {space}\n"
            f"    After settings filtering:   {space}\n"
            f"    After built-in stripping:   {kept}\n"
            f"    After scriptable stripping: {kept}\n"
            "    Processed in 0.00 seconds\n")


def done(name, stage, wall, compiled, cpu, local=0, remote=0):
    return (f"  Pass {name} ({stage}, d3d11) finished in {wall:.2f} seconds. Local cache hits {local} (0.10s CPU time), "
            f"remote cache hits {remote} (0.00s CPU time), compiled {compiled} variants ({cpu:.2f}s CPU time), "
            "skipped 0 variants.\n")


BUILD_LOG = (
    "Launched and connected shader compiler UnityShaderCompiler.exe after 0.06 seconds\n"
    "Start importing Assets/T.shader using Guid(0) (ShaderImporter)"
    "Launched and connected shader compiler UnityShaderCompiler.exe after 0.07 seconds\n"
    'Compiling shader "Test/Heavy"\n'
    + funnel("ForwardLit", "vp", "24", space="55.296")
    + funnel("ForwardLit", "fp", "1.152", space="2.264.924.160")
    + funnel("", "fp", "4")
    + funnel("Meta", "fp", "0")
    + done("ForwardLit", "vp", 1.39, 20, 14.5, local=4)
    + "    [903s] 68 / 1152 variants ready\n"
    + done("ForwardLit", "fp", 900.0, 1152, 11520.25)
    + done("", "fp", 0.5, 0, 0.0, remote=4)
    + "Serialized binary data for shader Test/Heavy in 0.00s\n"
    'Compiling shader "Test/Utilities"\n'
    "    d3d11 (total internal programs: 0, unique: 0)\n"
    'Compiling compute shader "TestCompute"\n'
    "    starting stripping...\n"
    "    finished in 0.02 seconds. 2 of 2 variants left\n"
    "    finished in 0.04 seconds. Local cache hits 2, remote cache hits 0, compiled 0 variants\n"
    'Compiling shader "Test/Twin"\n'
    + funnel("Blit", "vp", "2") + funnel("Blit", "fp", "2")
    + funnel("Blit", "vp", "2") + funnel("Blit", "fp", "2")
    + done("Blit", "vp", 0.2, 2, 1.0) + done("Blit", "fp", 0.3, 2, 2.0)
    + done("Blit", "vp", 0.25, 2, 1.0) + done("Blit", "fp", 0.1, 2, 2.0)
)
# Test/Heavy: kept 24 + 1,152 + 4 = 1,180; compiled 1,172; cached 8; CPU-s 11,534.75; wall 900.
# Test/Twin: kept 8; compiled 8; CPU-s 6; wall 0.3. Totals: 1,188 kept, 1,180 compiled, 8 cached, 11,540.75 CPU-s.
TOTALS = "2 shaders: 1,188 variants kept after stripping, 1,180 compiled, 8 from the cache, 11,541 CPU-s"


def snippet(shader, pass_name, kind, keywords):
    return ("Cmd: compileSnippet\n"
            f"  insize=100 file=Assets/T.shader name={shader} pass={pass_name} ppOnly=0 stripLineD=0 buildPlatform=19 "
            f"rsLen=0 pKW=SHADER_API_DESKTOP uKW={' '.join(keywords)} dKW=FOG_LINEAR INSTANCING_ON flags=0 lang=3 "
            f"type={kind} platform=d3d11 reqs=1 mask=6 start=38 ok=1 outsize=1934\n\n")


@pytest.fixture
def log(tmp_path):
    path = tmp_path / "build.log"
    path.write_text(BUILD_LOG, encoding="utf-8")
    return path


def run(capsys, *argv):
    code = shader_report.main([str(a) for a in argv])
    return code, capsys.readouterr()


def test_parse_counts_each_pass_and_stage(log):
    shaders, launched = shader_report.parse_build_log(log)
    assert list(shaders) == ["Test/Heavy", "Test/Twin"]  # no passes, no row; compute shaders are not counted
    assert launched == 2  # one launch line is glued to an importer line
    heavy = shaders["Test/Heavy"]
    vp, fp, unnamed = heavy[("ForwardLit", "vp")], heavy[("ForwardLit", "fp")], heavy[("", "fp")]
    assert (vp.kept, vp.compiled, vp.cached, vp.cpu, vp.wall) == (24, 20, 4, 14.5, 1.39)
    assert (fp.kept, fp.compiled, fp.cached, fp.cpu) == (1152, 1152, 0, 11520.25)  # "1.152" is grouped, not 1.152
    assert (unnamed.kept, unnamed.compiled, unnamed.cached) == (4, 0, 4)
    assert heavy[("Meta", "fp")].kept == 0
    blit = shaders["Test/Twin"][("Blit", "vp")]
    assert (blit.count, blit.kept, blit.compiled, blit.cpu, blit.wall) == (2, 4, 4, 2.0, 0.25)


def test_report_totals_and_rows(log, capsys):
    code, out = run(capsys, log)
    assert code == 0
    lines = out.out.splitlines()
    assert lines[0] == TOTALS
    assert lines[1] == ("shader stage: 15.0 min of shader wall time; "
                        "96.2 min of CPU on each of the 2 compiler processes launched")
    assert "  Test/Heavy" in out.out and "    ForwardLit (fp)" in out.out and "    <unnamed> (fp)" in out.out
    assert "    Blit (vp) x2" in out.out
    assert "Meta" not in out.out  # a pass stripped to nothing has no row
    heavy = next(line for line in lines if line.endswith("  Test/Heavy")).split()
    assert heavy[:7] == ["1,180", "1,172", "8", "11,534.8", "99.9%", "9.84", "900.0"]
    assert out.out.index("Test/Heavy") < out.out.index("Test/Twin")  # by CPU-s


def test_top_keeps_the_totals(log, capsys):
    code, out = run(capsys, log, "--top", "1")
    assert code == 0
    assert out.out.splitlines()[0] == TOTALS
    assert "Test/Twin" not in out.out
    assert "... 1 more shader: 8 kept, 8 compiled, 6 CPU-s" in out.out


def test_compiler_logs_count_keywords_per_pass(log, tmp_path, capsys):
    (tmp_path / "shadercompiler-UnityShaderCompiler.exe-0.log").write_text(
        snippet("Test/Heavy", "ForwardLit", "Fragment", ["_CLUSTER_LIGHT_LOOP", "FOG_EXP"])
        + snippet("Test/Other", "ForwardLit", "Fragment", ["FOG_EXP"]), encoding="utf-8")
    (tmp_path / "shadercompiler-UnityShaderCompiler.exe-1.log").write_text(
        snippet("Test/Heavy", "ForwardLit", "Fragment", ["_CLUSTER_LIGHT_LOOP"])
        + snippet("Test/Heavy", "ForwardLit", "Vertex", [])
        + snippet("Test/Heavy", "", "Fragment", ["_LIGHT_COOKIES"]), encoding="utf-8")
    code, out = run(capsys, log, "--compiler-logs", tmp_path / "shadercompiler-*.log")
    assert code == 0
    keyword_lines = [line.strip() for line in out.out.splitlines() if "keywords in" in line]
    assert keyword_lines == [
        "keywords in 1 compiled programs: none",  # ForwardLit (vp), log order
        "keywords in 2 compiled programs: _CLUSTER_LIGHT_LOOP 2, FOG_EXP 1",  # ForwardLit (fp)
        "keywords in 1 compiled programs: _LIGHT_COOKIES 1",  # the unnamed pass
    ]


def test_missing_compiler_log_is_an_error(log, tmp_path, capsys):
    code, out = run(capsys, log, "--compiler-logs", tmp_path / "nothing-*.log")
    assert code == 2 and "compiler log not found" in out.err


@pytest.mark.parametrize("budget", [{}, {"variants": 1188, "cpu_s": 11541},
                                    {"note": "seed", "shaders": {"Test/Twin": {"variants": 8, "cpu_s": 6}, "Gone": {"variants": 0}}}])
def test_within_budget(log, tmp_path, capsys, budget):
    path = tmp_path / "budget.json"
    path.write_text(json.dumps(budget), encoding="utf-8")
    code, out = run(capsys, log, "--budget", path)
    assert code == 0 and "within the budget" in out.out


def test_over_budget_names_the_shaders(log, tmp_path, capsys):
    path = tmp_path / "budget.json"
    path.write_text(json.dumps({"variants": 1000, "cpu_s": 20000, "shaders": {"Test/Twin": {"cpu_s": 5}}}),
                    encoding="utf-8")
    code, out = run(capsys, log, "--budget", path)
    assert code == 1
    over = out.out[out.out.index("OVER BUDGET"):].splitlines()[1:]
    assert over == ["  variants kept 1,188 > 1,000; largest: Test/Heavy 1,180, Test/Twin 8",
                    "  Test/Twin: CPU-s 6 > 5"]


def test_unknown_budget_key_is_an_error(log, tmp_path, capsys):
    path = tmp_path / "budget.json"
    path.write_text(json.dumps({"variant": 1, "shaders": {"Test/Twin": {"cpu": 1}}}), encoding="utf-8")
    code, out = run(capsys, log, "--budget", path)
    assert code == 2
    assert "unknown budget keys: shaders/Test/Twin/cpu, variant" in out.err
    assert out.out == ""  # refused before the report


def test_log_without_shaders_is_an_error(tmp_path, capsys):
    path = tmp_path / "build.log"
    path.write_text("Exiting batchmode successfully now!\n", encoding="utf-8")
    code, out = run(capsys, path)
    assert code == 2 and "no 'Compiling shader' block" in out.err
