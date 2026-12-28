@echo off
setlocal DisableDelayedExpansion
for /f "tokens=2 delims=:" %%i in ('chcp') do set "oldcp=%%i"
chcp 65001 >nul
set "game=%~1"
set "result=1"
if not defined game (
    echo 请把含 DawnOfWar4.exe 的游戏目录拖到 Check-All.cmd 上。
    goto finish
)
set "root=%~dp0Checks"
set "sub="
if exist "%~dp0Pack.ps1" (
    set "root=%~dp0.."
    set "sub=\dist"
)
set "result=0"
for %%u in (Kommandos Tankbustas) do (
    echo.
    echo ----- %%u -----
    "%root%\%%u%sub%\联机核对.exe" "%game%" --no-pause
    if errorlevel 1 set "result=2"
)
for %%u in (MadDread ImperialPaladin PhantomTitan Solaria) do (
    echo.
    echo ----- %%u -----
    if "%%u"=="PhantomTitan" (
        "%root%\%%u%sub%\PhantomCheck.exe" "%game%" --no-pause
    ) else (
        "%root%\%%u%sub%\%%uCheck.exe" "%game%" --no-pause
    )
    if errorlevel 1 set "result=2"
)
echo.
if "%result%"=="0" (
    echo 六项基础检查通过。请核对所选地图，并让所有玩家比对最后一项 Solaria 的完整核对码。
    echo 使用自制地图时，确认上面的通过列表中有该图。原版遭遇战无需自制地图。
) else (
    echo 至少一项检查失败。请先检查上面的提示，修复后再开局。
)
:finish
if /i not "%~2"=="--no-pause" pause
if defined oldcp chcp %oldcp% >nul
exit /b %result%
