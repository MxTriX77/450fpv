"""Replay a folder of flight logs on .NET and list each by index (r0-safety-net 2.5; design, decision 10; LOG-02,
LOG-04, LOG-05, TST-05).

Every *.flightlog file of the folder (not its subfolders) is listed by index, oldest first by modification time,
with its model, its world, the runtime that recorded it and the outcome. The first three are read from the log's
own header; the runtime's build stamp in parentheses is dropped, since it holds a date. A log of this checkout's
model (LogFormat.ModelVersion) is replayed on .NET by tools/replay, built once in Release, and its outcome is the
replay's exit code:

  Match       every record of a complete log matched bit for bit
  MatchCut    every whole record of a cut log matched, to its cut
  Diverged    a record or an event differs: the step and the field are printed
  Refused     nothing was replayed: the log's world, drone.json, tether.json, surfaces.json, physics materials or
              flight controller settings are not this checkout's (what follows the reason, a path or a hash, is cut)
  Unreadable  the log's header cannot be read
  Failed      the replay ended any other way: its exit code is printed

A log of another model, older or newer, is Refused without a replay: it is never a failure and never evidence. A
log whose model cannot be read is replayed all the same, and counts as one of this model.

It prints no log's file name or path, and none of the replay's own lines: the pilot's logs are private. The index
is the only handle; the folder sorted by modification time, oldest first, gives the same order.

  python tools/nets/replay_logs.py <folder>

Exit codes: 0 every log of the current model matched (a cut log matched to its cut counts); 1 a log of the current
model diverged, was refused, is unreadable or failed; 2 no evidence (no log of the current model) or not comparable
(no such folder, or the replay did not build).
"""
import argparse
import re
import struct
import subprocess
import sys
import time
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
REPLAY = "tools/replay"
LOG_FORMAT = "unity/Packages/com.fpv450.sim/Runtime/Log/LogFormat.cs"

# The log's layout, as the core writes it: LogStore.Extension, LogFormat.Magic, LogHeader's prologue (the magic, the
# format's version and the header's length) and the tags of the entries that follow it. Each entry is a tag, a
# length and its bytes; a text is its UTF-8 length and its bytes. Flight starts with the model, Host holds the
# build, the runtime and the ISA, World starts with the world's id.
EXTENSION = ".flightlog"
MAGIC = b"FPV450LG"
PROLOGUE = 16
MAX_HEADER = 64 << 20  # LogHeader.Read's plausible length
TAG_FLIGHT, TAG_HOST, TAG_WORLD = 1, 2, 3

# ReplayOutcome: the replay's exit codes.
OUTCOMES = {0: "Match", 1: "Diverged", 3: "Refused", 4: "Unreadable", 5: "MatchCut"}
PASSED = ("Match", "MatchCut")

MODEL = re.compile(r"\bpublic const int ModelVersion = (\d+);")
VERDICT = re.compile(r"(?:^|: )(match to the cut|match|diverged|refused|unreadable):? (.*)$")
STAMP = re.compile(r"\s*\(.*\)")


class NotComparable(Exception):
    """A folder or a replay the tool cannot use."""


def current_model(root=ROOT):
    m = MODEL.search((root / LOG_FORMAT).read_text(encoding="utf-8"))
    if not m:
        raise NotComparable(f"no ModelVersion in {LOG_FORMAT}")
    return int(m.group(1))


def text(entry, at):
    n = struct.unpack_from("<H", entry, at)[0]
    if at + 2 + n > len(entry):
        raise struct.error("a text runs past its entry")
    return entry[at + 2:at + 2 + n].decode("utf-8"), at + 2 + n


def header(path):
    """The log's model, world and recording runtime, as its header holds them; None for each it cannot read."""
    found = {}
    try:
        with open(path, "rb") as f:
            prologue = f.read(PROLOGUE)
            if len(prologue) < PROLOGUE or prologue[:len(MAGIC)] != MAGIC:
                return None, None, None
            body = f.read(min(struct.unpack_from("<I", prologue, 12)[0], MAX_HEADER))
        at = 0
        while at + 6 <= len(body) and len(found) < 3:
            tag, size = struct.unpack_from("<HI", body, at)
            entry = body[at + 6:at + 6 + size]
            at += 6 + size
            if tag == TAG_FLIGHT:
                found["model"] = struct.unpack_from("<i", entry)[0]
            elif tag == TAG_HOST:
                _, after_build = text(entry, 0)
                found["runtime"] = text(entry, after_build)[0]
            elif tag == TAG_WORLD:
                found["world"] = text(entry, 0)[0]
    except (OSError, struct.error, UnicodeDecodeError):
        pass
    return found.get("model"), found.get("world"), found.get("runtime")


def runtime_name(runtime):
    return " ".join(STAMP.sub(" ", runtime).split()) if runtime else "?"


def verdict(code, stdout):
    """The outcome and its detail, from the replay's exit code and its verdict line: the only line of it read."""
    outcome = OUTCOMES.get(code)
    if outcome is None:
        return "Failed", f"the replay exited {code}"
    detail = ""
    for line in stdout.splitlines():
        m = VERDICT.search(line.strip())
        if m:
            detail = m.group(2)
    if outcome in ("Refused", "Unreadable"):
        detail = detail.split(": ", 1)[0]  # what follows names a file or a hash
    return outcome, detail


def build_replay(root=ROOT):
    """Build tools/replay in Release; returns a function that replays one log: its exit code and its output."""
    run = subprocess.run(["dotnet", "build", str(root / REPLAY), "-c", "Release", "-getProperty:TargetPath"],
                         cwd=root, capture_output=True, text=True, errors="replace")
    lines = run.stdout.strip().splitlines()
    dll = lines[-1].strip() if lines else ""
    if run.returncode or not dll.endswith(".dll") or not Path(dll).is_file():
        raise NotComparable(f"tools/replay did not build (exit {run.returncode}): "
                            f"run dotnet build {REPLAY} -c Release to see why")

    def replay(log):
        r = subprocess.run(["dotnet", dll, str(log)], cwd=root, capture_output=True, text=True, encoding="utf-8",
                           errors="replace")
        return r.returncode, r.stdout
    return replay


def private(line, log, folder):
    """A guard: no field printed should hold the log's path or name, and none is let through."""
    for s in (str(log), log.as_posix(), str(folder), folder.as_posix(), log.name):
        line = line.replace(s, "<log>")
    return line


def replay_folder(folder, model, build, out=print):
    """List every log of folder, replaying those of model with the replay build() gives; returns the exit code."""
    start = time.monotonic()
    logs = sorted((p for p in folder.glob("*" + EXTENSION) if p.is_file()), key=lambda p: (p.stat().st_mtime_ns, p.name))
    heads = [header(p) for p in logs]
    replay = build() if any(h[0] is None or h[0] == model for h in heads) else None
    out(f"{len(logs)} logs; this checkout's model is {model}, and each log of it is replayed on .NET by {REPLAY}")
    ours, others = Counter(), 0
    for i, (log, (m, world, runtime)) in enumerate(zip(logs, heads), 1):
        if m is not None and m != model:
            outcome, detail = "Refused", "an older model" if m < model else "a newer model than this checkout's"
            others += 1
        else:
            outcome, detail = verdict(*replay(log))
            ours[outcome] += 1
        line = (f"#{i} model {'?' if m is None else m}, world '{world or '?'}', recorded on {runtime_name(runtime)}: "
                f"{outcome}" + (f": {detail}" if detail else ""))
        out(private(line, log, folder))
    tally = ", ".join(f"{n} {o}" for o, n in sorted(ours.items())) or "none"
    out(f"model {model}: {tally}; {others} of other models refused; {time.monotonic() - start:.1f} s")
    failed = sum(n for o, n in ours.items() if o not in PASSED)
    if not ours:
        out(f"no evidence: no log of model {model}")
    if failed:
        out(f"{failed} of {sum(ours.values())} logs of model {model} did not match")
        return 1
    if not ours:
        return 2
    out(f"every log of model {model} matched")
    return 0


def main(argv=None):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(errors="backslashreplace")
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("folder", help="a folder of flight logs (never printed)")
    args = parser.parse_args(argv)
    folder = Path(args.folder).resolve()
    try:
        if not folder.is_dir():
            raise NotComparable("the folder given is not a folder")
        return replay_folder(folder, current_model(), build_replay)
    except NotComparable as e:
        print(f"not comparable: {e}")
        return 2


if __name__ == "__main__":
    sys.exit(main())
