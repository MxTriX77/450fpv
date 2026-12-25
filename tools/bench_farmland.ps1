# The farmland's PLT-07 benchmark (w6-farmland-look 1.2). Runs a review player's -farmbench (FarmlandBench: Explore opened as
# the menu does, then the scripted path over the village, a tree belt and an open field, through the feed and in noclip, in a
# 1920x1080 window with vsync off) and adds what only the OS sees: AC power, the power plan and mode, the CPU's and GPU's
# clocks while it runs, the process's GPU memory and its RAM, and the other heavy processes (a quiet machine has none).
# The player writes its window to HKCU\Software\450fpv on quit; that key is saved first and put back after, byte for byte.
# -Profile runs it as a weaker PC would (bench_profile.ps1): W1 is 4 threads, W2 the built-in GPU, W3 both, with 8 threads; S1,
# the default, is this machine as it is. W1 and W3 run a copy of the player's folder (its boot.config sets Unity's job workers),
# removed after. A run that was not on its profile fails. -Affinity 0x0F replaces W1's or W3's mask. -PlantBench runs the
# player's -plantbench flight instead of the path (its options go in -Extra). -DryRun prints every profile and starts nothing.
# Usage: pwsh -File tools/bench_farmland.ps1 [-Exe <450fpv.exe>] [-Out <folder>] [-Runs feed,noclip] [-Extra '<player args>']
#        [-Profile S1|W1|W2|W3] [-Affinity <mask>] [-PlantBench] [-DryRun]
param(
    [string]$Exe = (Join-Path $PSScriptRoot "..\unity\Builds\Windows-Review\450fpv.exe"),
    [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) "450fpv-farmbench"),
    [string]$Runs = "feed,noclip",
    [string]$Extra = "",
    [int]$TimeoutS = 900,
    [ValidateSet("S1", "W1", "W2", "W3")][string]$Profile = "S1",
    [long]$Affinity = 0,
    [switch]$PlantBench,
    [switch]$DryRun
)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "bench_profile.ps1")
function Fail($text) { Write-Host "BENCH FAILED: $text" -ForegroundColor Red; exit 1 }
if (-not (Test-Path $Exe)) { Fail "no player at $Exe (build one with: Unity -batchmode -quit -projectPath unity -executeMethod Fpv450.Build.Windows -review)" }
$Exe = (Resolve-Path $Exe).Path
try { $bench = Get-BenchProfile $Profile $Affinity } catch { Fail $_ }
$adapters = [BenchNative]::Adapters()
$builtIn = @($adapters | Where-Object Value | ForEach-Object Key) -join ", "
if ($bench.Gpu -eq "built-in" -and -not $builtIn) { Fail "$Profile needs a built-in GPU, and Windows lists none" }
New-Item -ItemType Directory -Force $Out | Out-Null
$stamp = (Get-Date).ToString("yyyyMMdd-HHmmss")
$name = if ($PlantBench) { "plantbench-$stamp" } else { "farmbench-$stamp" }
$json = Join-Path $Out "$name.json"
$plants = Join-Path $Out $name
$log = Join-Path $Out "$name.log"
$smi = Join-Path $Out "$name-gpu.csv"
$copyTo = Join-Path ([IO.Path]::GetTempPath()) "450fpv-player-$stamp"
$regKey = "HKCU\Software\450fpv"
$regSaved = Join-Path $Out "$name-hkcu.reg"
$benchArgs = if ($PlantBench) { @("-plantbench", $plants) } else { @("-farmbench", $json, "-benchruns", $Runs) }
$playerArgs = $benchArgs + @("-windowed", "-vsync", "0", "-logFile", $log) + ($Extra -split " " | Where-Object { $_ })
$allProcessors = [long][Diagnostics.Process]::GetCurrentProcess().ProcessorAffinity
function Format-Profile($b) {
    "$($b.Name): processors $(if ($b.Mask) { "$(Format-Mask $b.Mask) ($($b.Processors))" } else { "all, $(Format-Mask $allProcessors) ($([Environment]::ProcessorCount))" }), " +
    "job workers $(if ($b.Workers) { $b.Workers } else { "Unity's own" }), GPU $(if ($b.Gpu) { "the $($b.Gpu) one" } else { "the player's own choice" })"
}

# The machine: power (PLT-07: AC only), the plan and Windows' power mode, the CPU and GPU, and who else is busy.
$battery = Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue
$ac = if (-not $battery) { "no battery (desktop)" } elseif ($battery.BatteryStatus -eq 2) { "AC" } else { "BATTERY (status $($battery.BatteryStatus)): not budget evidence" }
$plan = ((powercfg /getactivescheme) -join " ") -replace "^Power Scheme GUID:\s*", ""
$overlay = (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes" -ErrorAction SilentlyContinue).ActiveOverlayAcPowerScheme
$modes = @{ "961cc777-2547-4f9d-8174-7d86181b8a7a" = "Best power efficiency"; "00000000-0000-0000-0000-000000000000" = "Balanced";
            "3af9b8d9-7c97-431d-ad78-34a8bfea439f" = "Better performance"; "ded574b5-45a0-4f42-8737-46345c09c238" = "Best performance" }
$mode = if (-not $overlay) { "Balanced (no overlay set)" } elseif ($modes.ContainsKey($overlay)) { "$($modes[$overlay]) ($overlay)" } else { "unknown ($overlay)" }
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
$gpu = (& nvidia-smi --query-gpu=name,driver_version,clocks.max.graphics,clocks.max.memory,enforced.power.limit,power.max_limit --format=csv,noheader,nounits 2>$null) -split ",\s*"
# Windows' power mode sets the laptop GPU's power limit: the dev machine's RTX 4050 is held at 20 W of its 65 W in
# "Best power efficiency" (measured 2026-11-12), so the limit in force is printed with the mode.
$gpuInfo = if ($gpu.Count -ge 6) { "$($gpu[0]), driver $($gpu[1]), max $($gpu[2]) / $($gpu[3]) MHz, power limit $($gpu[4]) W in force of $($gpu[5]) W" } else { "nvidia-smi gave nothing" }
$busy = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match '^(Unity|blender|dotnet|450fpv|python|pwsh)$' -and $_.Id -ne $PID } |
          ForEach-Object { "$($_.ProcessName)#$($_.Id)" })
Write-Host "power:   $ac; plan $plan; mode $mode"
Write-Host "cpu:     $($cpu.Name.Trim()), $($cpu.MaxClockSpeed) MHz base"
Write-Host "gpu:     $gpuInfo"
Write-Host "others:  $(if ($busy.Count) { $busy -join ', ' } else { 'none (quiet)' })"
Write-Host "adapters: $(($adapters | ForEach-Object { "$($_.Key)$(if ($_.Value) { ' (built in)' })" }) -join ', ')"

if ($DryRun) {
    foreach ($n in "S1", "W1", "W2", "W3") {
        $b = if ($n -eq $Profile) { $bench } else { Get-BenchProfile $n }
        $runExe = if ($b.Workers) { Join-Path $copyTo (Split-Path $Exe -Leaf) } else { $Exe }
        Write-Host ""
        Write-Host (Format-Profile $b)
        if ($b.Workers) { Write-Host "  copy:  $(Split-Path $Exe) -> $copyTo, its boot.config with job-worker-count=$($b.Workers), removed after the run" }
        Write-Host "  line:  $runExe $($playerArgs -join ' ')$(if ($b.Gpu -eq 'built-in') { ' -force-device-index <n>' })"
        if ($b.Gpu -eq "built-in") { Write-Host "  n:     each of 0..$($adapters.Count - 1) until the player's log names $builtIn; none does: the run fails" }
        if ($b.Gpu -eq "discrete") { Write-Host "  check: the run fails if the player's log names $builtIn" }
    }
    Write-Host ""
    Write-Host "dry run: no player started, nothing copied"
    exit 0
}
Write-Host "profile: $(Format-Profile $bench)"

# The pilot's window prefs, put back after the run.
& reg export $regKey $regSaved /y 2>$null | Out-Null
$hadKey = $LASTEXITCODE -eq 0

$p = $null; $run = $null; $smiProc = $null; $exit = "NOT STARTED"; $seconds = 0; $maskSeen = 0L; $workersSeen = 0
$vramMax = 0.0; $sharedMax = 0.0; $gpuMemMax = 0.0; $wsMax = 0.0; $privMax = 0.0; $mhz = New-Object System.Collections.Generic.List[double]
try {
    $runExe = if ($bench.Workers) { Copy-BenchPlayer $Exe $copyTo $bench.Workers } else { $Exe }
    $smiProc = Start-Process nvidia-smi -PassThru -WindowStyle Hidden -ArgumentList @(
        "--query-gpu=timestamp,pstate,clocks.gr,clocks.mem,power.draw,utilization.gpu,temperature.gpu",
        "--format=csv,noheader,nounits", "-lms", "500", "-f", $smi)
    $t0 = Get-Date
    $run = Start-BenchPlayer $runExe $playerArgs $bench $adapters $log
    $p = $run.Process
    while ($p -and -not $p.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $TimeoutS) {
        try {
            $p.Refresh()
            if ($p.WorkingSet64 -gt $wsMax) { $wsMax = $p.WorkingSet64 }
            if ($p.PrivateMemorySize64 -gt $privMax) { $privMax = $p.PrivateMemorySize64 }
            $maskSeen = [long]$p.ProcessorAffinity
            $workersSeen = [math]::Max($workersSeen, (Get-JobWorkerThreads $p.Id))
        } catch { }
        $c = Get-Counter -ErrorAction SilentlyContinue -SampleInterval 1 -MaxSamples 1 -Counter @(
            "\GPU Process Memory(pid_$($p.Id)_*)\Dedicated Usage",
            "\GPU Process Memory(pid_$($p.Id)_*)\Shared Usage",
            "\Processor Information(_Total)\% Processor Performance",
            "\Processor Information(_Total)\Processor Frequency")
        if ($c) {
            $s = $c.CounterSamples
            $v = ($s | Where-Object { $_.Path -like "*gpu process memory*dedicated usage" } | Measure-Object CookedValue -Sum).Sum
            $sv = ($s | Where-Object { $_.Path -like "*gpu process memory*shared usage" } | Measure-Object CookedValue -Sum).Sum
            if ($v -gt $vramMax) { $vramMax = $v }
            if ($sv -gt $sharedMax) { $sharedMax = $sv }
            if ($v + $sv -gt $gpuMemMax) { $gpuMemMax = $v + $sv }
            $perf = ($s | Where-Object { $_.Path -like "*% processor performance" }).CookedValue
            $freq = ($s | Where-Object { $_.Path -like "*processor frequency" }).CookedValue
            if ($perf -and $freq) { $mhz.Add($freq * $perf / 100) }
        }
    }
    if ($p) { if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force; $exit = "TIMEOUT" } else { $exit = $p.ExitCode } }
    $seconds = [int]((Get-Date) - $t0).TotalSeconds
} finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    if ($smiProc) { Stop-Process -Id $smiProc.Id -ErrorAction SilentlyContinue }
    if ($hadKey) { & reg delete $regKey /f 2>$null | Out-Null; & reg import $regSaved 2>$null | Out-Null }
    else { & reg delete $regKey /f 2>$null | Out-Null }
    if ($bench.Workers) { Remove-BenchPlayer $copyTo }
}
$check = Join-Path $Out "$name-hkcu-after.reg"
& reg export $regKey $check /y 2>$null | Out-Null
$prefsBack = if ($hadKey) { (Get-FileHash $check).Hash -eq (Get-FileHash $regSaved).Hash } else { $LASTEXITCODE -ne 0 }
Remove-Item $check -ErrorAction SilentlyContinue

Write-Host "player:  exit $exit after $seconds s; log $log; HKCU prefs put back: $prefsBack"
if ($run.Tried) { Write-Host "adapter: $($run.Tried -join '; ')" }
if (-not $p) { Fail "$Profile needs the $($bench.Gpu) GPU, and the player did not run on it ($($run.Tried -join '; ')); see $log" }
$done = if ($PlantBench) { Test-Path (Join-Path $plants "*plantbench.json") } else { Test-Path $json }
if ($exit -ne 0 -or -not $done) { Fail "the player did not finish (exit $exit); see $log" }

# What the player says it ran on, and whether that was the profile.
$seen = Read-PlayerLog $log
$workersSaid = if ($seen.Workers) { "$($seen.Workers) by its log" } else { "none named in its log" }
$offProfile = @()
if ($bench.Mask -and $maskSeen -ne $bench.Mask) { $offProfile += "affinity $(Format-Mask $maskSeen), not $(Format-Mask $bench.Mask)" }
if ($bench.Workers) {
    if ($seen.Workers -and [int]$seen.Workers -ne $bench.Workers) { $offProfile += "its log has $($seen.Workers) job workers, not $($bench.Workers)" }
    if ($workersSeen -and $workersSeen -ne $bench.Workers) { $offProfile += "$workersSeen job worker threads, not $($bench.Workers)" }
}

$r = if (-not $PlantBench) { Get-Content -Raw $json | ConvertFrom-Json }

# The clocks while it ran: the GPU's graphics clock, utilisation, power and temperature; the CPU's effective clock.
$g = @(Get-Content $smi -ErrorAction SilentlyContinue | ForEach-Object { $f = $_ -split ",\s*"; if ($f.Count -ge 7 -and $f[2] -match '^\d') {
        [pscustomobject]@{ pstate = $f[1]; gr = [double]$f[2]; mem = [double]$f[3]; w = [double]$f[4]; util = [double]$f[5]; temp = [double]$f[6] } } })
function Med($xs) { $a = @($xs | Sort-Object); if ($a.Count) { $a[[int][math]::Floor($a.Count / 2)] } else { 0 } }
$busyG = @($g | Where-Object { $_.util -ge 50 })
$gpuClock = if ($busyG.Count) { "graphics $(Med $busyG.gr) MHz median ($(($busyG.gr | Measure-Object -Minimum).Minimum)-$(($busyG.gr | Measure-Object -Maximum).Maximum)), memory $(Med $busyG.mem) MHz, $(Med $busyG.w) W, $(Med $busyG.util) % busy, $(($busyG.temp | Measure-Object -Maximum).Maximum) C max, $(($busyG.pstate | Sort-Object -Unique) -join '/')" } else { "no samples" }
$cpuClock = if ($mhz.Count) { "{0:0} MHz effective median ({1:0}-{2:0})" -f (Med $mhz), ($mhz | Measure-Object -Minimum).Minimum, ($mhz | Measure-Object -Maximum).Maximum } else { "no samples" }

$vramMB = $vramMax / 1MB; $sharedMB = $sharedMax / 1MB; $gpuMemMB = $gpuMemMax / 1MB; $wsMB = $wsMax / 1MB; $privMB = $privMax / 1MB
$lines = @(
    "# $(if ($PlantBench) { 'Plant' } else { 'Farmland' }) benchmark $stamp",
    "",
    "- profile: $(Format-Profile $bench)",
    "- affinity read back from the player: $(Format-Mask $maskSeen)",
    "- the player saw: $($seen.Adapter), $($seen.Api); $(if ($seen.Processors) { $seen.Processors } else { 'no count of' }) processors; job workers: $workersSaid, $workersSeen threads",
    "- power: $ac; plan $plan; mode $mode",
    "- cpu: $($cpu.Name.Trim()); $cpuClock",
    "- gpu: $gpuInfo; $gpuClock",
    "- others running: $(if ($busy.Count) { $busy -join ', ' } else { 'none (quiet)' })",
    "- GPU memory: peak dedicated $([math]::Round($vramMB)) MB, peak shared $([math]::Round($sharedMB)) MB, peak of the two together $([math]::Round($gpuMemMB)) MB")
if ($r) {
    $lines += @(
        "- player: $($r.gpu), $($r.screen), vsync $($r.vsync), quality $($r.quality), battery $($r.battery); path $($r.path_m) m",
        "- Explore to the first frame: $($r.load_s) s (PLT-06: 20 s)")
}
$lines += "- peak dedicated VRAM $([math]::Round($vramMB)) MB (PLT-05: 4608), peak RAM $([math]::Round($wsMB)) MB working set, $([math]::Round($privMB)) MB private (PLT-05: 8192)"
if ($r) {
    $lines += @(
        "",
        "| Run | Frames | Average | 1 % low | Worst frame | CPU main / render | Wait to present | GPU (FrameTimingManager) | Draw calls (max) | Triangles (max) | Unity system MB | Render |",
        "|---|---|---|---|---|---|---|---|---|---|---|---|")
    foreach ($x in $r.runs) {
        $lines += "| $($x.name) | $($x.frames) in $($x.seconds) s | $($x.average_fps) fps ($($x.mean_ms) ms) | $($x.low1_fps) fps ($($x.p99_ms) ms) | $($x.worst_ms) ms | $($x.cpu_main_ms) / $($x.cpu_render_ms) ms | $($x.present_wait_ms) ms | $($x.gpu_ftm_ms) ms$(if ($x.feed) { ' (output camera only)' }) | $($x.draw_calls) ($($x.draw_calls_max)) | $($x.triangles_m) M ($([math]::Round($x.triangles_max / 1e6, 2)) M) | $($x.unity_system_mb) | $($x.render) |"
    }
    $lines += ""
    foreach ($x in $r.runs) {
        $ok = if ($x.feed) { $x.low1_fps -ge 60 -and $x.average_fps -ge 100 } else { $x.low1_fps -ge 60 }
        $lines += "- PLT-02 $($x.name): $(if ($ok) { 'met' } else { 'NOT met' }) ($(if ($x.feed) { '1 % low >= 60 and average >= 100 fps' } else { '1 % low >= 60 fps' }))"
    }
    $lines += "- PLT-05: $(if ($vramMB -le 4608 -and $wsMB -le 8192) { 'met' } else { 'NOT met' }); PLT-06: $(if ($r.load_s -le 20) { 'met' } else { 'NOT met' })"
}
else { $lines += "- the player's results and its flight's log: $plants" }
if ($offProfile) { $lines += "- NOT ON THE PROFILE: $($offProfile -join '; ')" }
$report = Join-Path $Out "$name.md"
$lines | Set-Content $report
$lines | ForEach-Object { Write-Host $_ }
Write-Host ""
Write-Host "report: $report"
if ($offProfile) { Fail "the run was not on ${Profile}: $($offProfile -join '; ')" }
