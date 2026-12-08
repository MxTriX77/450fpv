"""Tests for the folder replay (r0-safety-net 2.5; physics-nets: "Flights recorded by the player replay on .NET",
"A run's own logs match", "No log is no evidence", "No name is printed").

Every log is synthetic: a header written here in the layout the core writes, and nothing after it. The replay is
stubbed with output in the shape tools/replay prints, its file name, paths and hashes included: no dotnet runs.
"""
import os
import re
import struct
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import replay_logs  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
MODEL = 113
DOTNET = ".NET 10.0.9 X64"
PLAYER = "Mono Unity IL2CPP (stamp 02:07:22) X64"
CRASH = 0xE0434352  # an unhandled .NET exception on Windows


def text(s):
    b = s.encode("utf-8")
    return struct.pack("<H", len(b)) + b


def write_log(folder, name, model, world="floor", runtime=DOTNET, age=0):
    """A log's prologue and its Flight, Host and World entries, as LogHeader writes them; age orders the folder."""
    def entry(tag, payload):
        return struct.pack("<HI", tag, len(payload)) + payload
    body = (entry(1, struct.pack("<iQ", model, 0xAB)) + entry(2, text("1.0") + text(runtime) + text("x64"))
            + entry(3, text(world) + struct.pack("<Qi", 1, 3)))
    path = folder / name
    path.write_bytes(b"FPV450LG" + struct.pack("<II", 74, len(body)) + body + bytes(64))
    os.utime(path, (1_000_000 + age, 1_000_000 + age))
    return path


def said(log, code, verdict):
    """What tools/replay prints for log: its name and the repository's paths around the verdict line."""
    m, world, runtime = replay_logs.header(log)
    return code, (f"replay {log.name}: seed 0x00000000000000AB, model {m}, world '{world}' 0x0000000000000001, "
                  f"drone.json 0x0000000000000002; recorded by 1.0 on {runtime}, isa x64\n"
                  f"  drone.json D:\\clone\\assets-src\\drone\\drone.json: 0x0000000000000002\n"
                  f"  world '{world}' from the stub's floor: 0x0000000000000001\n"
                  f"{verdict}\n"
                  f"  note: recorded on runtime {runtime}, replayed on {DOTNET}\n"
                  f"  replayed in 0.50 s on {DOTNET}, isa x64; exit {code}\n")


MATCH = (0, "  match: 2000 steps and 3 events, bit for bit")
CUT = (5, "  match to the cut: 1500 steps and 2 events, bit for bit, to step 1499")
DIVERGED = (1, "  diverged at step 812 (t = 0.812 s), rotor.omega[2]: logged 1013.25, replayed 1013.5")


class Stub:
    """The replay: each log's exit code and verdict line, by its name; records which it was asked for."""

    def __init__(self, verdicts):
        self.verdicts, self.asked, self.built = verdicts, [], 0

    def build(self):
        self.built += 1
        return self.replay

    def replay(self, log):
        """A crash or an unreadable header prints no header line: those lines are given whole."""
        self.asked.append(log.name)
        code, line = self.verdicts[log.name]
        return (code, line.replace("<path>", str(log))) if code in (4, CRASH) else said(log, code, line)


def run(folder, stub, capsys, monkeypatch):
    monkeypatch.setattr(replay_logs, "current_model", lambda root=ROOT: MODEL)
    monkeypatch.setattr(replay_logs, "build_replay", stub.build)
    code = replay_logs.main([str(folder)])
    return code, capsys.readouterr().out


def lines(out):
    return [l for l in out.splitlines() if l.startswith("#")]


@pytest.mark.parametrize("verdict, outcome, detail", [
    (MATCH, "Match", "2000 steps and 3 events, bit for bit"),
    (CUT, "MatchCut", "1500 steps and 2 events, bit for bit, to step 1499"),
])
def test_a_run_s_own_logs_match(tmp_path, capsys, monkeypatch, verdict, outcome, detail):
    write_log(tmp_path, "flight-00000000000000ab-1.flightlog", MODEL, "hunter-09", PLAYER)
    stub = Stub({"flight-00000000000000ab-1.flightlog": verdict})
    code, out = run(tmp_path, stub, capsys, monkeypatch)
    assert lines(out) == [f"#1 model 113, world 'hunter-09', recorded on Mono Unity IL2CPP X64: {outcome}: {detail}"]
    assert f"model 113: 1 {outcome}; 0 of other models refused" in out
    assert "every log of model 113 matched" in out and code == 0


def test_a_divergence_fails_and_names_its_step_and_field(tmp_path, capsys, monkeypatch):
    write_log(tmp_path, "flight-00000000000000ab-2.flightlog", MODEL, age=2)
    write_log(tmp_path, "flight-00000000000000ab-1.flightlog", MODEL, age=1)
    stub = Stub({"flight-00000000000000ab-1.flightlog": MATCH, "flight-00000000000000ab-2.flightlog": DIVERGED})
    code, out = run(tmp_path, stub, capsys, monkeypatch)
    assert lines(out) == [
        "#1 model 113, world 'floor', recorded on .NET 10.0.9 X64: Match: 2000 steps and 3 events, bit for bit",
        "#2 model 113, world 'floor', recorded on .NET 10.0.9 X64: Diverged: at step 812 (t = 0.812 s), "
        "rotor.omega[2]: logged 1013.25, replayed 1013.5"]
    assert "1 of 2 logs of model 113 did not match" in out and code == 1


def test_an_older_model_is_refused_not_failed_and_is_no_evidence(tmp_path, capsys, monkeypatch):
    write_log(tmp_path, "flight-00000000000000ab-1.flightlog", MODEL - 3, "hunter-09", PLAYER)
    stub = Stub({})
    code, out = run(tmp_path, stub, capsys, monkeypatch)
    assert lines(out) == ["#1 model 110, world 'hunter-09', recorded on Mono Unity IL2CPP X64: Refused: an older model"]
    assert "model 113: none; 1 of other models refused" in out
    assert "no evidence: no log of model 113" in out and "matched" not in out
    assert code == 2 and stub.built == 0 and stub.asked == []


def test_an_older_model_beside_a_match_does_not_fail_the_match(tmp_path, capsys, monkeypatch):
    write_log(tmp_path, "flight-00000000000000ab-1.flightlog", MODEL - 1, age=1)
    write_log(tmp_path, "flight-00000000000000ab-2.flightlog", MODEL + 1, age=2)
    write_log(tmp_path, "flight-00000000000000ab-3.flightlog", MODEL, age=3)
    stub = Stub({"flight-00000000000000ab-3.flightlog": MATCH})
    code, out = run(tmp_path, stub, capsys, monkeypatch)
    assert [l.split(": ", 1)[1] for l in lines(out)] == [
        "Refused: an older model", "Refused: a newer model than this checkout's",
        "Match: 2000 steps and 3 events, bit for bit"]
    assert stub.asked == ["flight-00000000000000ab-3.flightlog"] and code == 0


def test_an_empty_folder_is_no_evidence(tmp_path, capsys, monkeypatch):
    (tmp_path / "notes.txt").write_text("not a log", encoding="utf-8")
    (tmp_path / "sub").mkdir()
    write_log(tmp_path / "sub", "flight-00000000000000ab-1.flightlog", MODEL)
    stub = Stub({})
    code, out = run(tmp_path, stub, capsys, monkeypatch)
    assert out.splitlines()[0].startswith("0 logs;") and lines(out) == []
    assert "no evidence: no log of model 113" in out and code == 2 and stub.built == 0


@pytest.mark.parametrize("verdict, outcome, detail", [
    ((3, "refused: this replay cannot open the world 'hunter-09': the map D:\\clone\\maps\\hunter-09\\placements.json "
         "cannot be loaded: a Git LFS pointer"), "Refused", "this replay cannot open the world 'hunter-09'"),
    ((3, "  refused: drone.json differs: the log was flown with drone.json 0x0000000000000002, this replay has "
         "0x0000000000000003"), "Refused", "drone.json differs"),
    ((CRASH, "Unhandled exception. System.IO.IOException: The process cannot access the file '<path>'"),
     "Failed", f"the replay exited {CRASH}"),
])
def test_any_other_outcome_of_this_model_fails(tmp_path, capsys, monkeypatch, verdict, outcome, detail):
    write_log(tmp_path, "flight-00000000000000ab-1.flightlog", MODEL)
    stub = Stub({"flight-00000000000000ab-1.flightlog": verdict})
    code, out = run(tmp_path, stub, capsys, monkeypatch)
    assert lines(out) == [f"#1 model 113, world 'floor', recorded on .NET 10.0.9 X64: {outcome}: {detail}"]
    assert "placements.json" not in out and "0x" not in out and code == 1


def test_a_log_whose_model_cannot_be_read_is_replayed_and_fails_unreadable(tmp_path, capsys, monkeypatch):
    log = tmp_path / "flight-00000000000000ab-1.flightlog"
    log.write_bytes(b"FPV4")
    stub = Stub({log.name: (4, "replay flight-00000000000000ab-1.flightlog: unreadable: the log is cut inside its "
                               "prologue, at byte 4")})
    code, out = run(tmp_path, stub, capsys, monkeypatch)
    assert lines(out) == ["#1 model ?, world '?', recorded on ?: Unreadable: the log is cut inside its prologue, at byte 4"]
    assert stub.asked == [log.name] and code == 1


def test_no_name_or_path_of_a_log_is_printed(tmp_path, capsys, monkeypatch):
    folder = tmp_path / "pilot-folder-q7"
    folder.mkdir()
    verdicts = {}
    for i, (model, verdict) in enumerate([(MODEL, MATCH), (MODEL, CUT), (MODEL, DIVERGED), (MODEL - 1, None),
                                          (MODEL, (3, "refused: the world differs: the log was flown on world 'x'")),
                                          (MODEL, (CRASH, "at Program.Main() in '<path>'"))]):
        name = f"flight-{0xC0FFEE00 + i:016x}-{i + 1}.flightlog"
        write_log(folder, name, model, "hunter-09", PLAYER, age=i)
        verdicts[name] = verdict
    code, out = run(folder, Stub(verdicts), capsys, monkeypatch)
    assert len(lines(out)) == 6 and code == 1
    for s in [str(tmp_path), tmp_path.as_posix(), folder.name, ".flightlog", *(Path(n).stem for n in verdicts)]:
        assert s not in out, s
    assert "stamp" not in out and "02:07:22" not in out  # the runtime's build stamp, which holds a date
    assert re.search(r"[A-Za-z]:\\|/[a-z]+/", out) is None, out


def test_the_tools_copy_of_the_log_layout_is_the_core_s():
    core = ROOT / "unity/Packages/com.fpv450.sim/Runtime/Log"
    store = (core / "LogStore.cs").read_text(encoding="utf-8")
    fmt = (core / "LogFormat.cs").read_text(encoding="utf-8")
    head = (core / "LogHeader.cs").read_text(encoding="utf-8")
    outcomes = (core / "FlightReplay.cs").read_text(encoding="utf-8")
    assert f'Extension = "{replay_logs.EXTENSION}";' in store
    magic = re.search(r"Magic = \{([^}]*)\}", fmt).group(1)
    assert bytes(int(b, 16) for b in magic.split(",")) == replay_logs.MAGIC
    assert f"PrologueSize = {replay_logs.PROLOGUE};" in head
    assert "uint length = BinaryPrimitives.ReadUInt32LittleEndian(prologue.AsSpan(12));" in head
    assert "TagFlight = 1, TagHost = 2, TagWorld = 3," in head
    for read in [r"ushort tag = r\.ReadUInt16\(\);\s+uint size = r\.ReadUInt32\(\);",
                 r"case TagFlight:\s+ModelVersion = r\.ReadInt32\(\);",
                 r"case TagHost:\s+Build = Text\(r\);\s+Runtime = Text\(r\);",
                 r"case TagWorld:\s+WorldId = Text\(r\);",
                 r"static string Text\(BinaryReader r\)\s+\{\s+int n = r\.ReadUInt16\(\);[^}]*Encoding\.UTF8\.GetString"]:
        assert re.search(read, head), read
    for value, name in replay_logs.OUTCOMES.items():
        assert f"{name} = {value}," in outcomes
    assert replay_logs.current_model() > 0
