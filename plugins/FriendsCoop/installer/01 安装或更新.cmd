@echo off
setlocal
"%~dp0Coop.exe" install --interactive
set "RC=%ERRORLEVEL%"
pause
exit /b %RC%
