@echo off
setlocal
chcp 65001 >nul
set "PYTHONUTF8=1"
set "PYTHONDONTWRITEBYTECODE=1"
set "PYTHONIOENCODING=utf-8"
set "file=%~dp0kit\host.py"
set "runtime=%USERPROFILE%\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe"
if exist "%runtime%" goto bundled
where py.exe >nul 2>nul
if not errorlevel 1 goto pylauncher
python.exe -B -X utf8 "%file%" 
goto done
:pylauncher
py.exe -3 -B -X utf8 "%file%" 
goto done
:bundled
"%runtime%" -B -X utf8 "%file%" 
:done
set "ret=%errorlevel%"
if "%ret%"=="9009" echo Python 3.9+ required.
if not defined COOP_NO_PAUSE pause
exit /b %ret%
