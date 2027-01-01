@echo off
chcp 65001 >nul
setlocal enabledelayedexpansion
cd /d "%~dp0"
set "EXE=%~dp0KCD-Neural-Edition.exe"
if not exist "%EXE%" (
  echo KCD-Neural-Edition.exe not found next to this script.
  pause
  exit /b 1
)
if not exist "results" mkdir "results"
set "STAMP=%DATE:~-4%%DATE:~3,2%%DATE:~0,2%-%TIME:~0,2%%TIME:~3,2%%TIME:~6,2%"
set "STAMP=%STAMP: =0%"

echo Collecting diagnostics and status...
"%EXE%" --status --output "results\status-after.json"
"%EXE%" --verify --output "results\verify-after.json"
"%EXE%" --diagnose --output "results\diagnostics-%STAMP%.zip"
"%EXE%" --list-backups --output "results\backups.json"

set "PACK=nvidia-test-results-%STAMP%.zip"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Compress-Archive -Path 'results\*' -DestinationPath '%PACK%' -Force"
echo.
echo Results archive created: %CD%\%PACK%
echo The diagnostic ZIP inside is sanitized (user, host and personal paths are replaced with placeholders).
echo It contains no game binaries, no model weights and no saves. Review before sharing.
echo.
pause
exit /b 0
