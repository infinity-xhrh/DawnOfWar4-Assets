@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
title Dawn of War IV - Primarch Atelier - install
set "PYTHONUTF8=1"
set "PYTHONDONTWRITEBYTECODE=1"
set "PY=%USERPROFILE%\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe"
if exist "%PY%" goto localpy
where.exe /q py.exe
if not errorlevel 1 goto launch
where.exe /q python.exe
if errorlevel 1 goto missing
python.exe -B -X utf8 "%~dp0install.py" install
goto done
:launch
py.exe -3 -B -X utf8 "%~dp0install.py" install
goto done
:localpy
"%PY%" -B -X utf8 "%~dp0install.py" install
goto done
:missing
echo Python 3.9 or newer is required. No changes were made.
pause
exit /b 2
:done
set "RESULT=%ERRORLEVEL%"
echo.
if not "%RESULT%"=="0" echo Operation stopped. Please see the message above.
if not defined PT_BATCH_TEST pause
exit /b %RESULT%
