"""Tests for the ledger check (r0-safety-net 1.1; refactor-baseline: "A move without a ledger line fails",
"A ratchet goes one way").

Each test commits synthetic baseline files and a synthetic ledger to a throwaway repository, with the
machine's hooks off, and checks the range between two of its commits.
"""
import json
import os
import subprocess
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import ledger  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
RED = "tools/simtests/known-red.txt"
BUDGET = "tools/nets/baseline/budgets/T/step.json"
GOLDEN = "tools/worldbench/golden/floor.txt"
HEADER = "# Refactor baseline\n\n## Ledger\n\n| Entry | Kind | Old | New | Evidence |\n|---|---|---|---|---|\n"


def budget(**medians):
    lines = {name: {"median": m, "tolerance": 1.03, "direction": d, "label": "measured"}
             for name, (m, d) in medians.items()}
    return json.dumps({"state": "T", "lines": lines}, indent=2) + "\n"


class Repo:
    def __init__(self, path):
        self.path = path
        hooks = path.parent / "no-hooks"
        hooks.mkdir(exist_ok=True)
        self.git("init", "-q", "-b", "line")
        self.git("config", "core.hooksPath", str(hooks))
        self.rows = []

    def git(self, *args):
        r = subprocess.run(["git", "-C", str(self.path), "-c", "user.name=t", "-c", "user.email=t@t",
                            "-c", "commit.gpgsign=false", *args], capture_output=True, text=True)
        assert r.returncode == 0, r.stderr
        return r.stdout.strip()

    def commit(self, files=(), rows=(), gone=()):
        """Write files, add ledger rows, delete files; commit; return the commit."""
        for rel, text in dict(files).items():
            (self.path / rel).parent.mkdir(parents=True, exist_ok=True)
            (self.path / rel).write_text(text, encoding="utf-8", newline="\n")
        self.rows += [f"| `{e}` | {k} | | | {ev} |" for e, k, ev in rows]
        (self.path / ledger.LEDGER).parent.mkdir(parents=True, exist_ok=True)
        (self.path / ledger.LEDGER).write_text(HEADER + "".join(r + "\n" for r in self.rows), encoding="utf-8")
        for rel in gone:
            (self.path / rel).unlink()
        self.git("add", "-A")
        self.git("commit", "-q", "--allow-empty", "-m", "c")
        return self.git("rev-parse", "HEAD")

    def check(self, base, head, capsys):
        code = ledger.main([f"{base}..{head}", "--repo", str(self.path)])
        return code, capsys.readouterr().out


def no_git_env(mp):
    """A hook's GIT_DIR or GIT_INDEX_FILE would point git at the outer repository."""
    for k in [k for k in os.environ if k.startswith("GIT_")]:
        mp.delenv(k)


@pytest.fixture(scope="module")
def shared(tmp_path_factory):
    """One repository for the module, its base commit made once (git is slow to start on Windows)."""
    with pytest.MonkeyPatch.context() as mp:
        no_git_env(mp)
        path = tmp_path_factory.mktemp("ledger") / "repo"
        path.mkdir()
        r = Repo(path)
        r.base = r.commit({RED: "# The sim suite's red names.\nFpv450.Sim.Tests.B.WasRed\n",
                           BUDGET: budget(step_mean_us=(400.0, "lower"), queries_per_s=(9000.0, "higher"),
                                          alloc_bytes=(0, "equal")),
                           GOLDEN: "# golden\nfloor.version 9\nfloor.a 0123456789abcdef\n",
                           "README.md": "x\n"},
                          rows=[(RED, "re-record", "an older row, kept from before the branch")])
        r.base_rows = list(r.rows)
        return r


@pytest.fixture
def repo(shared, monkeypatch):
    """The shared repository on a branch of its own, at the base commit."""
    no_git_env(monkeypatch)
    shared.git("checkout", "-q", "-f", "-B", "test", shared.base)
    shared.rows = list(shared.base_rows)
    return shared


def test_a_branch_that_moves_nothing_passes(repo, capsys):
    head = repo.commit({"README.md": "y\n"})
    code, out = repo.check(repo.base, head, capsys)
    assert code == 0, out
    assert "0 baseline entries moved; each has its ledger line" in out


def test_a_moved_entry_with_no_ledger_line_fails_and_is_named(repo, capsys):
    head = repo.commit({RED: "# The sim suite's red names.\nFpv450.Sim.Tests.B.WasRed\nFpv450.Sim.Tests.A.Breaks\n"})
    code, out = repo.check(repo.base, head, capsys)
    assert code == 1
    assert f"moved with no ledger line: {RED}\n    + Fpv450.Sim.Tests.A.Breaks\n" in out


def test_a_row_from_before_the_branch_does_not_cover_its_move(repo, capsys):
    """The base's ledger already names known-red.txt: only a row the branch adds counts."""
    head = repo.commit({GOLDEN: "# golden\nfloor.version 9\nfloor.a fedcba9876543210\n",
                        RED: "# The sim suite's red names.\n"})
    code, out = repo.check(repo.base, head, capsys)
    assert code == 1
    assert f"moved with no ledger line: {GOLDEN}\n    - floor.a 0123456789abcdef\n    + floor.a fedcba9876543210" in out
    assert f"moved with no ledger line: {RED}\n    - Fpv450.Sim.Tests.B.WasRed" in out


def test_a_moved_entry_with_its_ledger_line_passes(repo, capsys):
    head = repo.commit({GOLDEN: "# golden\nfloor.version 10\nfloor.a fedcba9876543210\n"},
                       rows=[(GOLDEN, "re-record", "docs/reviews/x.md, each case's cause")])
    code, out = repo.check(repo.base, head, capsys)
    assert code == 0, out
    assert "1 baseline entries moved; each has its ledger line" in out


def test_a_comment_only_change_is_not_a_move(repo, capsys):
    head = repo.commit({RED: "# The sim suite's red names, its header fixed.\n# More notes.\n\nFpv450.Sim.Tests.B.WasRed\n"})
    code, out = repo.check(repo.base, head, capsys)
    assert code == 0, out


def test_a_deleted_baseline_file_is_a_move(repo, capsys):
    head = repo.commit(gone=[GOLDEN])
    code, out = repo.check(repo.base, head, capsys)
    assert code == 1
    assert f"moved with no ledger line: {GOLDEN} (gone)" in out


def test_a_first_capture_needs_no_line(repo, capsys):
    """A new baseline file, or a new line in a budget, did not exist at the base: nothing moved."""
    head = repo.commit({"tools/nets/baseline/names/sim.roster.txt": "Fpv450.Sim.Tests.A.Holds\n",
                        BUDGET: budget(step_mean_us=(400.0, "lower"), queries_per_s=(9000.0, "higher"),
                                       alloc_bytes=(0, "equal"), p99_us=(900.0, "lower"))})
    code, out = repo.check(repo.base, head, capsys)
    assert code == 0, out


def test_each_budget_line_is_its_own_entry(repo, capsys):
    head = repo.commit({BUDGET: budget(step_mean_us=(410.0, "lower"), queries_per_s=(9000.0, "higher"),
                                       alloc_bytes=(0, "equal"))},
                       rows=[(f"{BUDGET}: queries_per_s", "instrument", "a row for another line")])
    code, out = repo.check(repo.base, head, capsys)
    assert code == 1
    assert f"moved with no ledger line: {BUDGET}: step_mean_us" in out
    assert "queries_per_s" not in out.split("moved with no ledger line:", 1)[1]


def test_a_row_naming_the_file_covers_its_lines(repo, capsys):
    head = repo.commit({BUDGET: budget(step_mean_us=(410.0, "lower"), queries_per_s=(8000.0, "higher"),
                                       alloc_bytes=(0, "equal"))},
                       rows=[(BUDGET, "instrument", "the bench's timer changed; captured again at the same commit")])
    code, out = repo.check(repo.base, head, capsys)
    assert code == 0, out
    assert "2 baseline entries moved" in out


@pytest.mark.parametrize("line, median, ok", [
    ("step_mean_us", 380.0, True), ("step_mean_us", 420.0, False),
    ("queries_per_s", 9500.0, True), ("queries_per_s", 8500.0, False),
])
def test_a_ratchet_goes_one_way(repo, capsys, line, median, ok):
    medians = {"step_mean_us": (400.0, "lower"), "queries_per_s": (9000.0, "higher"), "alloc_bytes": (0, "equal")}
    medians[line] = (median, medians[line][1])
    head = repo.commit({BUDGET: budget(**medians)}, rows=[(f"{BUDGET}: {line}", "ratchet", "docs/reviews/r.md, 5 runs")])
    code, out = repo.check(repo.base, head, capsys)
    assert code == (0 if ok else 1), out
    if not ok:
        assert f"a ratchet the wrong way: {BUDGET}: {line}: median" in out


def test_a_ratchet_that_widens_the_tolerance_fails(repo, capsys):
    text = budget(step_mean_us=(380.0, "lower"), queries_per_s=(9000.0, "higher"), alloc_bytes=(0, "equal"))
    head = repo.commit({BUDGET: text.replace('"tolerance": 1.03', '"tolerance": 1.2', 1)},
                       rows=[(f"{BUDGET}: step_mean_us", "ratchet", "docs/reviews/r.md")])
    code, out = repo.check(repo.base, head, capsys)
    assert code == 1
    assert "a ratchet moves the median only" in out


def test_an_equal_line_or_a_file_cannot_be_ratcheted(repo, capsys):
    head = repo.commit({BUDGET: budget(step_mean_us=(400.0, "lower"), queries_per_s=(9000.0, "higher"),
                                       alloc_bytes=(64, "equal")),
                        RED: "# The sim suite's red names.\n"},
                       rows=[(f"{BUDGET}: alloc_bytes", "ratchet", "e"), (RED, "ratchet", "a red test fixed")])
    code, out = repo.check(repo.base, head, capsys)
    assert code == 1
    assert f'{BUDGET}: alloc_bytes: a line whose direction is "equal" has no better value' in out
    assert f"{RED}: a ratchet moves a budget line, not a file" in out


def test_a_ledger_line_needs_a_known_kind_and_evidence(repo, capsys):
    head = repo.commit({GOLDEN: "# golden\nfloor.version 10\n"},
                       rows=[(GOLDEN, "because", "docs/reviews/x.md"), (GOLDEN, "re-record", "")])
    code, out = repo.check(repo.base, head, capsys)
    assert code == 1
    assert f'ledger line {GOLDEN}: kind "because" is not ratchet, re-record, instrument' in out
    assert f"ledger line {GOLDEN}: no evidence" in out


def test_the_base_side_is_the_merge_base(repo, capsys):
    """The line moved a baseline with its own row after the branch forked: the branch is not blamed."""
    line = repo.commit({GOLDEN: "# golden\nfloor.version 10\n"}, rows=[(GOLDEN, "re-record", "the line's own audit")])
    repo.git("checkout", "-q", "-B", "branch", repo.base)
    repo.rows = repo.rows[:1]
    head = repo.commit({"README.md": "branch\n"})
    code, out = repo.check(line, head, capsys)
    assert code == 0, out


def test_a_range_git_cannot_read_is_not_comparable(repo, capsys):
    assert repo.check(repo.base, "no-such-commit", capsys)[0] == 2
    assert ledger.main([repo.base, "--repo", str(repo.path)]) == 2


def test_the_cli_runs_as_a_script(repo):
    head = repo.commit({GOLDEN: "# golden\nfloor.version 10\n"})
    r = subprocess.run([sys.executable, str(ROOT / "tools" / "nets" / "ledger.py"), f"{repo.base}..{head}"],
                       cwd=repo.path, capture_output=True, text=True)
    assert r.returncode == 1, r.stdout + r.stderr
    assert f"moved with no ledger line: {GOLDEN}" in r.stdout
