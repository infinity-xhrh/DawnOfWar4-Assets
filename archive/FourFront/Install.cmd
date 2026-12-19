@echo off
setlocal
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install-FourFront.ps1"
set "result=%errorlevel%"
if not "%result%"=="0" echo Install failed. See the message above.
pause
exit /b %result%
