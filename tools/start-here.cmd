@echo off
rem Convenience wrapper for tools\start-here.ps1 (all arguments are forwarded).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0start-here.ps1" %*
exit /b %errorlevel%
