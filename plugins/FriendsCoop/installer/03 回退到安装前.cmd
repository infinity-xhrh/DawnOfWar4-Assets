@echo off
setlocal
"%~dp0Coop.exe" rollback --interactive
set "RC=%ERRORLEVEL%"
pause
exit /b %RC%
