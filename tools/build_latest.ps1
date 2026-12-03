# Build the newest playable 450fpv in its own worktree, with the full compile log.
# What it builds comes from tools/build_latest.json on origin/unity/main, so a stale checkout still builds the newest state.
# It removes its worktree afterwards, so only the codebase and unity\Builds\Latest stay on disk; -KeepWorktree keeps it for a faster next build.
# A tree whose tools/vendor/link.ps1 has -Unlink (W1 on) gets the vendor store linked after its checkout (the farmland, D-089), and loses the links
# before the next checkout and before the worktree is removed, so nothing is ever deleted through a junction into the store.
# -PlanFile builds from that plan file instead of origin/unity/main's, and -Out puts the build there instead of unity\Builds\Latest:
# to try a branch without touching the pilot's build.
# Usage: pwsh -File tools/build_latest.ps1 [-Repo C:\.dev\450fpv] [-NoSmoke] [-DryRun] [-KeepWorktree] [-PlanFile <json>] [-Out <folder>]
# The pilot double-clicks tools\build_latest.cmd, which fetches the trunk's copy of this script and runs it.
param(
    [string]$Repo = "C:\.dev\450fpv",
    [switch]$NoSmoke,
    [switch]$DryRun,
    [switch]$KeepWorktree,
    [string]$PlanFile,
    [string]$Out
)
$ErrorActionPreference = "Stop"
$started = Get-Date

function Step($text) { Write-Host ""; Write-Host "== $text" -ForegroundColor Cyan }
function Fail($text) { Write-Host ""; Write-Host "BUILD FAILED: $text" -ForegroundColor Red; Stop-Hub; exit 1 }
# A Unity Hub this script started is closed once Unity is done (or the build fails): left running it slows other GPU work.
# A Hub the pilot had open already is left alone.
$script:HubStarted = $false
function Stop-Hub {
    if (-not $script:HubStarted) { return }
    Get-Process -Name "Unity Hub" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    $script:HubStarted = $false
    Write-Host "closed Unity Hub (this script started it)"
}
function Invoke-Git { & git -C $script:Here @args; if ($LASTEXITCODE -ne 0) { Fail "git $($args -join ' ') exited $LASTEXITCODE" } }
# The vendor store's links in the worktree, by the tree's own tools/vendor/link.ps1. Only a script that can unlink (the
# farmland's, w1-farmland-world) is run: W0's has no parameters, so it would take -Unlink as an extra argument and link.
# A tree without one builds as before, with no links.
function Invoke-Link([switch]$Unlink) {
    $linker = Join-Path $Worktree "tools\vendor\link.ps1"
    if (-not (Test-Path $linker) -or -not (Get-Command $linker).Parameters.ContainsKey("Unlink")) {
        Write-Host "no tools\vendor\link.ps1 with -Unlink in this tree: no store links"; return
    }
    & (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File $linker @(if ($Unlink) { "-Unlink" }) | Out-Host
    if ($LASTEXITCODE -ne 0) { Fail "tools/vendor/link.ps1 $(if ($Unlink) { '-Unlink ' })exited $LASTEXITCODE in $Worktree" }
}

# The worktree sits beside the checkout that really holds the vendor store, on its drive: link.ps1 hard-links the store's
# files into the worktree, and a hard link can't cross drives ("cannot move the file to a different disk drive" when the
# store moved to D: behind a junction while the worktree stayed on C:).
$storeItem = Get-Item -LiteralPath (Join-Path $Repo "vendor") -Force -ErrorAction SilentlyContinue
$storeHome = if ($storeItem -and $storeItem.LinkType -eq "Junction") { Split-Path (Split-Path ([string]$storeItem.Target) -Parent) -Parent } else { Split-Path $Repo -Parent }
$Worktree = Join-Path $storeHome "450fpv-latest"
$OutRoot = if ($Out) { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out) } else { Join-Path $Repo "unity\Builds\Latest" }
$LogDir = Join-Path $Repo "unity\Logs"
$stamp = $started.ToString("yyyyMMdd-HHmmss")
$UnityLog = Join-Path $LogDir "build-latest-$stamp.log"
$Unity = if ($env:UNITY) { $env:UNITY } else { "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe" }

Step "Fetch"
$script:Here = $Repo
Invoke-Git fetch --prune origin
$planText = if ($PlanFile) { Get-Content -Raw $PlanFile } else { (& git -C $Repo show origin/unity/main:tools/build_latest.json 2>$null) -join "`n" }
if ($PlanFile) { Write-Host "note: the plan is $PlanFile, not origin/unity/main's" -ForegroundColor Yellow }
elseif (-not $planText) { $planText = Get-Content -Raw (Join-Path $Repo "tools\build_latest.json"); Write-Host "note: latest.json is not on origin/unity/main yet; using the local copy" -ForegroundColor Yellow }
$plan = $planText | ConvertFrom-Json
if (-not $plan) { Fail "could not read tools/build_latest.json" }
Write-Host "base:   $($plan.base) @ $(& git -C $Repo rev-parse --short origin/$($plan.base))"
foreach ($ref in $plan.merge) { Write-Host "merge:  $ref @ $(& git -C $Repo rev-parse --short origin/$ref)" }
Write-Host "method: $($plan.method)"
Write-Host "about:  $($plan.contents)"

Step "Worktree $Worktree"
if (-not (Test-Path $Worktree)) {
    Invoke-Git worktree add --detach $Worktree "origin/$($plan.base)"
} else {
    Invoke-Link -Unlink # a kept worktree: the last tree's links go before its checkout, so a tree without them builds without them
}
$script:Here = $Worktree
if (Test-Path (Join-Path $Worktree "unity\Temp\UnityLockfile")) {
    if (Get-Process -Name Unity -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Unity }) {
        Write-Host "note: a Unity editor is running; if it has $Worktree\unity open, close it first." -ForegroundColor Yellow
    }
}
if (Test-Path (Join-Path $Worktree ".git")) {
    & git -C $Worktree merge --abort 2>$null
    Invoke-Git checkout --force --detach "origin/$($plan.base)"
    Invoke-Git reset --hard "origin/$($plan.base)"
}
foreach ($ref in $plan.merge) {
    $subject = "chore: merge $ref for the latest build"
    & git -C $Worktree -c user.name="Build" -c user.email="build@450fpv.local" merge --no-ff --no-stat -m $subject "origin/$ref"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "conflicts:" -ForegroundColor Red
        & git -C $Worktree diff --name-only --diff-filter=U
        & git -C $Worktree merge --abort
        Fail "origin/$ref does not merge cleanly onto origin/$($plan.base); tell the orchestrator to update tools/build_latest.json"
    }
}
Invoke-Git log --oneline -1
Step "LFS"
Invoke-Git lfs pull
Step "Vendor store links"
Invoke-Link

Step "Machine"
$power = (Get-CimInstance -Namespace root/wmi -ClassName BatteryStatus -ErrorAction SilentlyContinue | Select-Object -First 1).PowerOnline
$freeGb = [math]::Round((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB, 1)
Write-Host "AC power: $(if ($power -eq $false) { 'NO (on battery: the laptop falls back to its iGPU)' } else { 'yes' })"
Write-Host "free RAM: $freeGb GB$(if ($freeGb -lt 2.5) { '  (under 2.5 GB: the build may fail)' })"
Write-Host "Unity:    $Unity"
if (-not (Test-Path $Unity)) { Fail "Unity not found at $Unity (set `$env:UNITY)" }
if (-not (Get-Process -Name "Unity Hub" -ErrorAction SilentlyContinue)) {
    Write-Host "starting Unity Hub (batchmode needs its licence)"
    Start-Process explorer.exe "shell:AppsFolder\UnityTechnologies.UnityHub_2vrhnee42bhxm!UnityHub"
    $script:HubStarted = $true
    Start-Sleep -Seconds 20
}

$unityArgs = @("-batchmode", "-quit", "-projectPath", (Join-Path $Worktree "unity"), "-buildTarget", "Win64",
    "-executeMethod", $plan.method, "-stackTraceLogType", "Full", "-logFile", "-") + @($plan.unity_args)
if ($DryRun) { Step "Dry run"; Write-Host "& `"$Unity`" $($unityArgs -join ' ')"; Stop-Hub; exit 0 }

Step "Sim core (dotnet build, detailed)"
& dotnet build (Join-Path $Worktree "tools\simcore") -c Release -v normal -nologo -clp:Summary | Out-Host
if ($LASTEXITCODE -ne 0) { Fail "the sim core does not compile (see above)" }

Step "Unity build (full log: $UnityLog)"
New-Item -ItemType Directory -Force $LogDir | Out-Null
& $Unity @unityArgs 2>&1 | Tee-Object -FilePath $UnityLog | Out-Host
$unityExit = $LASTEXITCODE
Stop-Hub

Step "Compile summary"
$log = Get-Content $UnityLog
$errors = $log | Select-String -Pattern "error CS\d+" | Select-Object -ExpandProperty Line -Unique
$warnings = $log | Select-String -Pattern "warning CS\d+" | Select-Object -ExpandProperty Line -Unique
Write-Host "C# errors:   $($errors.Count)"; $errors | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
Write-Host "C# warnings: $($warnings.Count)"; $warnings | Select-Object -First 40 | ForEach-Object { Write-Host "  $_" -ForegroundColor Yellow }
$log | Select-String -Pattern "Build Finished|Build completed|Build succeeded|Build failed|Result:|Total size|BuildPlayer|Exiting batchmode|exit code|Scripts have compiler errors|Exception" |
    Select-Object -Last 25 | ForEach-Object { Write-Host "  $($_.Line)" }
Write-Host "Unity exit code: $unityExit"
if ($unityExit -ne 0 -or $errors.Count -gt 0) { Fail "Unity build failed (exit $unityExit); full log: $UnityLog" }

Step "Shader variants"
# The build's shader variants and their compile cost (r1-build-time 1.03): a warning when over tools/shader_budget.json, never a failure.
$report = Join-Path $Worktree "tools\shader_report.py"
if (Test-Path $report) {
    & python $report $UnityLog --top 15 @(if (Test-Path ($budget = Join-Path $Worktree "tools\shader_budget.json")) { "--budget", $budget }) | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Host "warning: the shader report flagged this build (above); the build goes on" -ForegroundColor Yellow }
} else { Write-Host "no tools\shader_report.py in this tree: no report" }

Step "Copy to $OutRoot"
$built = Join-Path $Worktree "unity\$($plan.output_dir)"
if (-not (Test-Path (Join-Path $built $plan.exe))) { Fail "no $($plan.exe) in $built" }
if (Test-Path $OutRoot) { Remove-Item -Recurse -Force $OutRoot }
# IL2CPP writes its PDBs and generated C++ beside the player (*_BackUpThisFolder_ButDontShipItWithYourGame, ~1 GB): not copied.
robocopy $built $OutRoot /E /XD "*_BackUpThisFolder_ButDontShipItWithYourGame" /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Fail "copying $built to $OutRoot failed (robocopy $LASTEXITCODE)" }
Copy-Item $UnityLog (Join-Path $OutRoot "build.log")
$info = @("built $($started.ToString('yyyy-MM-dd HH:mm'))", "base $($plan.base) @ $(& git -C $Repo rev-parse --short origin/$($plan.base))") +
    @($plan.merge | ForEach-Object { "merge $_ @ $(& git -C $Repo rev-parse --short origin/$_)" }) +
    @("tree $(& git -C $Worktree rev-parse --short HEAD)", "method $($plan.method)", $plan.contents)
$info | Set-Content (Join-Path $OutRoot "BUILD-INFO.txt")
$exe = Join-Path $OutRoot $plan.exe

if (-not $KeepWorktree) {
    Step "Clean up"
    Invoke-Link -Unlink
    $script:Here = $Repo
    Invoke-Git worktree remove --force --force $Worktree
    Remove-Item -Force $UnityLog
    Write-Host "removed $Worktree and its Unity Library; the build and its log are in $OutRoot"
}

if (-not $NoSmoke -and $plan.smoke_args.Count -gt 0) {
    Step "Smoke test"
    $smokeLog = Join-Path $OutRoot "smoke.log" # a file, not stdout: the smoke test reads its own log (the D3D12 pipeline library's line)
    & $exe @($plan.smoke_args) -logFile $smokeLog 2>&1 | Out-Null
    $smokeExit = $LASTEXITCODE
    Select-String -LiteralPath $smokeLog -Pattern "Smoke|PASS|FAIL|Exception|error" | ForEach-Object { Write-Host "  $($_.Line)" }
    if ($smokeExit -ne 0) { Fail "the smoke test failed (exit $smokeExit); its log: $smokeLog" }
    # An exception can stop the smoke run with exit 0 (the farmland preview, 2026-11-12): only its PASS line counts.
    if (-not (Select-String -LiteralPath $smokeLog -Pattern '\[Smoke\] PASS' -Quiet)) { Fail "the smoke test never reached [Smoke] PASS; its log: $smokeLog" }
}

Step "Done in $([math]::Round(((Get-Date) - $started).TotalMinutes, 1)) min"
Write-Host "Run it: & `"$exe`"" -ForegroundColor Green
