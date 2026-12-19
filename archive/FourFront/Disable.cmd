@echo off
setlocal
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Disable-FourFront.ps1"
set "result=%errorlevel%"
if not "%result%"=="0" echo Disable failed. See the message above.
pause
exit /b %result%
