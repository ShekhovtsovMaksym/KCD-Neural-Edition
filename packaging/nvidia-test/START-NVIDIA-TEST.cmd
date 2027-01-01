@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
set "EXE=%~dp0KCD-Neural-Edition.exe"
if not exist "%EXE%" (
  echo KCD-Neural-Edition.exe not found next to this script.
  pause
  exit /b 1
)
if not exist "results" mkdir "results"

echo ============================================================
echo  KCD Neural Edition - NVIDIA test pack (GeForce RTX)
echo ============================================================
echo.
echo [1/6] Detect game and hardware...
"%EXE%" --detect --output "results\detect.json"
if errorlevel 1 (
  echo.
  echo Game was not detected automatically. Pass it explicitly:
  echo   KCD-Neural-Edition.exe --detect --game-path "C:\path\to\KingdomComeDeliverance"
  pause
  exit /b 1
)

echo [2/6] Current status and last-run analysis...
"%EXE%" --status --output "results\status-before.json"

echo [3/6] Profiles and compatibility...
"%EXE%" --list-profiles --output "results\profiles.json"

echo [4/6] Backup of current game files (verified)...
"%EXE%" --backup --output "results\backup-now.json"

if /i "%~1"=="apply" (
  set "PROFILE=%~2"
  if "%PROFILE%"=="" set "PROFILE=nvidia-quality"
  echo.
  echo Applying profile %PROFILE% (adopting known KCDDLSS files if present)...
  "%EXE%" --install --profile "%PROFILE%" --adopt-existing --output "results\apply-%PROFILE%.json"
  if errorlevel 1 (
    echo Apply failed. Read the message above. Nothing was left half-applied.
    pause
    exit /b 1
  )
  if /i "%~3"=="run" (
    echo Launching the game. Play to the main menu, wait until upscaling is active, then close the game and run COLLECT-RESULTS.cmd.
    "%EXE%" --launch
  )
  goto :after_apply
)

echo [5/6] Dry-run: nvidia-quality (no changes)...
"%EXE%" --install --profile nvidia-quality --dry-run --adopt-existing --output "results\dryrun-nvidia-quality.json"

echo [6/6] Static verification...
"%EXE%" --verify --output "results\verify-before.json"

:after_apply
echo.
echo Done. Results are in the "results" folder next to this script.
echo To run the in-game test: launch the game, then close it and run COLLECT-RESULTS.cmd.
echo To undo everything: run RESTORE.cmd
echo.
if /i not "%~1"=="quiet" pause
exit /b 0
