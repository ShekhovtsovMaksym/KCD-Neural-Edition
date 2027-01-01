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
echo ============================================================
echo  Restore the game to its state before KCD Neural Edition
echo ============================================================
echo.
echo This removes only files added by KCD Neural Edition and unchanged since installation,
echo and restores every pre-existing file (KCDDLSS.ini, AMDNR configuration, ...) from its verified backup.
echo User-modified files and unrelated mods are kept and reported.
echo.
set /p ANSWER="Continue? [y/N] "
if /i not "%ANSWER%"=="y" (
  echo Cancelled.
  pause
  exit /b 0
)
if not exist "results" mkdir "results"
"%EXE%" --restore --output "results\restore.json"
echo.
"%EXE%" --status
echo.
pause
exit /b 0
