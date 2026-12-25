@echo off
setlocal
if "%~1"=="" (
 powershell.exe -NoProfile -File "%~dp0Check-Phantom.ps1"
) else (
 powershell.exe -NoProfile -File "%~dp0Check-Phantom.ps1" -Game "%~1"
)
set "result=%errorlevel%"
pause
exit /b %result%
