"""Tests for the bench script's weak-PC profiles (r2-weak-pc, unit 1.19): tools/bench_profile.ps1.

The player is never started: a windowless Python stands in for it and writes the log lines Unity writes.
"""
import json
import shutil
import subprocess
import sys
from pathlib import Path

import pytest

PROFILES = Path(__file__).resolve().parents[1] / "bench_profile.ps1"
PWSH = shutil.which("pwsh")
PYTHONW = Path(sys.executable).with_name("pythonw.exe")
RTX, RADEON = "NVIDIA GeForce RTX 4050 Laptop GPU", "AMD Radeon(TM) 680M"

pytestmark = pytest.mark.skipif(sys.platform != "win32" or not PWSH or not PYTHONW.exists(), reason="needs Windows, pwsh and pythonw")

# argv: the adapters the stand-in sees, in its order and joined by "|", then the player's own arguments.
PLAYER = '''
import ctypes, sys, time
from ctypes import wintypes
args = sys.argv[2:]
index = int(args[args.index("-force-device-index") + 1]) if "-force-device-index" in args else 0
k = ctypes.WinDLL("kernel32")
k.GetCurrentProcess.restype = wintypes.HANDLE
k.GetProcessAffinityMask.argtypes = [wintypes.HANDLE, ctypes.POINTER(ctypes.c_size_t), ctypes.POINTER(ctypes.c_size_t)]
mask, system = ctypes.c_size_t(), ctypes.c_size_t()
k.GetProcessAffinityMask(k.GetCurrentProcess(), ctypes.byref(mask), ctypes.byref(system))
with open(args[args.index("-logFile") + 1], "w") as log:
    log.write(f"born with {mask.value}\\nDirect3D:\\n    Version:         Direct3D 12 [level 12.2]\\n"
              f"    Renderer:        {sys.argv[1].split('|')[index]} (ID=0x1681)\\n    Vendor:          X\\n")
time.sleep(60)
'''


def pwsh(script):
    """Runs the script after dot-sourcing the profiles and gives the JSON it prints."""
    r = subprocess.run([PWSH, "-NoProfile", "-Command", f"$ErrorActionPreference = 'Stop'; . '{PROFILES}'; {script}"],
                       capture_output=True, text=True, timeout=600)
    assert r.returncode == 0, r.stdout + r.stderr
    return json.loads(r.stdout)


def start(tmp_path, profile, order):
    """Starts the stand-in under a profile; it sees the adapters in the given order. Stops it and gives what was seen."""
    player, log = tmp_path / "player.py", tmp_path / "player.log"
    player.write_text(PLAYER)
    return pwsh(f"""
        $adapters = @([pscustomobject]@{{ Key = '{RTX}'; Value = $false }}, [pscustomobject]@{{ Key = '{RADEON}'; Value = $true }})
        $me = [Diagnostics.Process]::GetCurrentProcess(); $before = [long]$me.ProcessorAffinity
        $run = Start-BenchPlayer '{PYTHONW}' @('"{player}"', '"{'|'.join(order)}"', '-logFile', '"{log}"') (Get-BenchProfile {profile}) $adapters '{log}'
        $me.Refresh()
        $seen = @{{ ran = [bool]$run.Process; tried = @($run.Tried); restored = $before -eq [long]$me.ProcessorAffinity; all = $before }}
        if ($run.Process) {{
            $seen.mask = [long]$run.Process.ProcessorAffinity
            $seen.born = [long]((Get-Content '{log}' -TotalCount 1) -replace 'born with ')
            Stop-Process -Id $run.Process.Id -Force
        }}
        $seen | ConvertTo-Json""")


def test_the_profiles():
    got = pwsh("""@(@('S1'), @('W1'), @('W1', 0x0F), @('W2'), @('W3')) | ForEach-Object { Get-BenchProfile @_ } |
                  ForEach-Object { ,@($_.Name, $_.Mask, $_.Processors, $_.Workers, $_.Gpu) } | ConvertTo-Json""")
    assert got == [["S1", 0, 0, 0, ""], ["W1", 0x55, 4, 3, "discrete"], ["W1", 0x0F, 4, 3, "discrete"],
                   ["W2", 0, 0, 0, "built-in"], ["W3", 0xFF, 8, 7, "built-in"]]


@pytest.mark.parametrize("name", ["S1", "W2"])
def test_a_mask_is_refused_where_the_profile_keeps_every_processor(name):
    assert pwsh(f"try {{ Get-BenchProfile {name} 0x0F; $r = 'taken' }} catch {{ $r = 'refused' }}; $r | ConvertTo-Json") == "refused"


def test_the_job_workers_are_set_in_a_copy_and_the_build_is_untouched(tmp_path):
    data = tmp_path / "Latest" / "450fpv_Data"
    data.mkdir(parents=True)
    (tmp_path / "Latest" / "450fpv.exe").write_bytes(b"exe")
    boot = b"gfx-enable-gfx-jobs=1\njob-worker-count=15\nbuild-guid=ab\n"
    (data / "boot.config").write_bytes(boot)
    copy = tmp_path / "copy"
    exe = pwsh(f"Copy-BenchPlayer '{tmp_path / 'Latest' / '450fpv.exe'}' '{copy}' 3 | ConvertTo-Json")
    assert Path(exe) == copy / "450fpv.exe" and Path(exe).read_bytes() == b"exe"
    assert (copy / "450fpv_Data" / "boot.config").read_bytes() == b"gfx-enable-gfx-jobs=1\nbuild-guid=ab\njob-worker-count=3\n"
    assert (data / "boot.config").read_bytes() == boot
    pwsh(f"Remove-BenchPlayer '{copy}'; 1 | ConvertTo-Json")
    assert not copy.exists() and (data / "boot.config").exists()


def test_the_players_log_is_read(tmp_path):
    log = tmp_path / "player.log"
    head = "JobSystem: Creating JobQueue using job-worker-count value 3\n[D3D12 Device Filter] Processor Count: 16\nDirect3D:\n"
    log.write_text(head + f"    Version:         Direct3D 12 [level 12.2]\n    Renderer:        {RADEON} (ID=0x1681)\n    Vendor:          ATI\n")
    assert pwsh(f"Read-PlayerLog '{log}' | ConvertTo-Json") == {
        "Adapter": RADEON, "Api": "Direct3D 12 [level 12.2]", "Processors": "16", "Workers": "3"}
    log.write_text(head + "    Renderer:        AMD Rad")  # caught half written: no adapter yet, never a wrong one
    assert pwsh(f"Read-PlayerLog '{log}' | ConvertTo-Json")["Adapter"] == ""


@pytest.mark.parametrize("order", [[RTX, RADEON], [RADEON, RTX]])
def test_the_built_in_gpus_index_is_the_one_the_player_names(tmp_path, order):
    got = start(tmp_path, "W3", order)
    n = order.index(RADEON)
    assert got["ran"] and got["tried"] == [f"index {i}: {order[i]}" for i in range(n + 1)]
    assert got["mask"] == got["born"] == 0xFF & got["all"] and got["restored"]


def test_no_index_gives_the_built_in_gpu(tmp_path):
    got = start(tmp_path, "W2", [RTX, RTX])
    assert not got["ran"] and got["tried"] == [f"index 0: {RTX}", f"index 1: {RTX}"]


def test_w1_is_refused_on_the_built_in_gpu(tmp_path):
    assert start(tmp_path, "W1", [RTX, RADEON])["born"] == 0x55
    got = start(tmp_path, "W1", [RADEON, RTX])
    assert not got["ran"] and got["tried"] == [f"its own choice: {RADEON}"]
