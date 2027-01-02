@echo off
setlocal
"%~dp0Coop.exe" verify --interactive
set "RC=%ERRORLEVEL%"
pause
exit /b %RC%
