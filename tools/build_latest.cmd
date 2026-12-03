@echo off
rem The pilot's latest build, by double-click (docs/tooling.md section 7).
rem Fetches the trunk's newest tools\build_latest.ps1 and runs it: it builds the newest playable state
rem into unity\Builds\Latest, then this offers to start the game. Extra arguments go to the script (e.g. -NoSmoke).
setlocal
for %%I in ("%~dp0..") do set "REPO=%%~fI"
set "PS=powershell"
where pwsh >nul 2>nul && set "PS=pwsh"
set "SCRIPT=%TEMP%\450fpv-build-latest.ps1"
git -C "%REPO%" fetch -q origin || goto :failed
git -C "%REPO%" show origin/unity/main:tools/build_latest.ps1 > "%SCRIPT%" || goto :failed
%PS% -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" -Repo "%REPO%" %*
if errorlevel 1 goto :failed
echo.
choice /c YN /m "Start 450fpv now"
if errorlevel 2 exit /b 0
start "" "%REPO%\unity\Builds\Latest\450fpv.exe"
exit /b 0

:failed
echo.
echo The build did not finish: the red lines above say why.
pause
exit /b 1
