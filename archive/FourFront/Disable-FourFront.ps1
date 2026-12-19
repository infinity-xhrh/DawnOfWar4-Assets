#Requires -Version 5.1
# Disable only an installation owned by Install-FourFront.ps1. Keep user changes and logs.
[CmdletBinding()]
param([string]$GameDir)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Resolve-FourFrontGame([string]$Location) {
    $roots = @()
    if ($Location) {
        $roots += (Get-Item -LiteralPath $Location -Force).FullName
    } else {
        $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 2272360'
        $roots += Get-ItemPropertyValue -LiteralPath $key -Name InstallLocation -ErrorAction SilentlyContinue
        $steam = Get-ItemPropertyValue -LiteralPath 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction SilentlyContinue
        if ($steam) {
            $roots += Join-Path $steam 'steamapps\common\DawnOfWar4'
            $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
            if ([IO.File]::Exists($vdf)) {
                foreach ($line in [IO.File]::ReadLines($vdf)) {
                    if ($line -match '^\s*"path"\s+"([^"]+)"') {
                        $roots += Join-Path ($Matches[1].Replace('\\','\')) 'steamapps\common\DawnOfWar4'
                    }
                }
            }
        }
    }
    $games = @(
        foreach ($root in $roots) {
            if (!$root) { continue }
            foreach ($folder in $root,(Join-Path $root 'DawnOfWar4')) {
                if ([IO.File]::Exists((Join-Path $folder 'DawnOfWar4.exe'))) {
                    [IO.Path]::GetFullPath($folder).TrimEnd('\')
                }
            }
        }
    ) | Sort-Object -Unique
    if (@($games).Count -ne 1 -or !$games) { throw 'Specify -GameDir pointing to the folder containing DawnOfWar4.exe.' }
    $game = [string]$games
    if ([IO.File]::GetAttributes($game) -band [IO.FileAttributes]::ReparsePoint) {
        throw 'Use the actual game directory, not a junction or symbolic link.'
    }
    foreach ($process in Get-Process -Name DawnOfWar4 -ErrorAction SilentlyContinue) {
        if (!$process.Path -or $process.Path -eq (Join-Path $game 'DawnOfWar4.exe')) {
            throw 'Close DawnOfWar4 before changing the installation.'
        }
    }
    return $game
}

# The destination must not already exist. File/Directory.Move cannot merge folders.
function Move-FourFrontItem([string]$From, [string]$To, [string]$Name) {
    $source = Join-Path $From $Name
    $dest = Join-Path $To $Name
    # A recently extracted DLL may still be open for a short time on Windows.
    # Retry only an intact source with no competing destination. Never merge.
    for ($attempt = 0; ; $attempt++) {
        try {
            if ([IO.Directory]::Exists($source)) { [IO.Directory]::Move($source, $dest) }
            else { [IO.File]::Move($source, $dest) }
            return
        } catch {
            $cause = $_.Exception.GetBaseException()
            if ($attempt -ge 20 -or
                !($cause -is [IO.IOException] -or $cause -is [UnauthorizedAccessException]) -or
                !(Test-Path -LiteralPath $source) -or (Test-Path -LiteralPath $dest)) { throw }
            if ($attempt -eq 0) { Write-Host "Waiting for Windows to release $Name..." }
            Start-Sleep -Milliseconds 500
        }
    }
}

$game = Resolve-FourFrontGame $GameDir
$items = @('winhttp.dll', 'doorstop_config.ini', '.doorstop_version', 'BepInEx', 'dotnet')
foreach ($name in $items) {
    $path = Join-Path $game $name
    if (!(Test-Path -LiteralPath $path) -or ([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Incomplete or linked installation. No files changed. Inspect $path"
    }
}
$marker = Join-Path $game 'BepInEx\.fourfront-install'
if (![IO.File]::Exists($marker) -or [IO.File]::ReadAllText($marker) -cne 'FourFront-793-v1') {
    throw 'No ownership marker for this installer. Leaving files in place.'
}
$expected = @{
    'winhttp.dll' = '0f39399eba05dea9419781187ae2a6b0555afcdf1859f1319b6213be7729013b'
    'dotnet\coreclr.dll' = '04377968c540f704aae92ecb0ec9bbfd5fddfe226dfca30aa3eeb52006a44fd8'
    'BepInEx\core\BepInEx.Unity.IL2CPP.dll' = 'bd556379b6ad83f5fdc57b768776c1138bad45eef491d18f832806d5f1ffecae'
}
foreach ($name in $expected.Keys) {
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $game $name)).Hash -ne $expected[$name]) {
        throw "Loader changed since installation. Leaving files in place. Inspect $name"
    }
}

$backup = Join-Path $game ('FourFront-disabled-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($backup)
$moved = @()
try {
    foreach ($name in $items) {
        Move-FourFrontItem $game $backup $name
        $moved = @($name) + $moved
    }
} catch {
    foreach ($name in $moved) {
        try { Move-FourFrontItem $backup $game $name }
        catch { Write-Warning "Rollback incomplete for $name. Inspect $backup before launching the game." }
    }
    throw
}
Write-Host "FourFront and BepInEx disabled. Backup including any other mods added to BepInEx: $backup"
