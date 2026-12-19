#Requires -Version 5.1
# Run from an extracted FourFront package outside of the game directory.
[CmdletBinding()]
param(
    [string]$GameDir,
    [string]$LoaderZip,
    [string]$PluginPath,
    [string]$PatchPath
)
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

function Assert-FourFrontHash([string]$Path, [string]$Expected) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Expected) {
        throw "Unexpected SHA256 for $Path"
    }
}

function Find-FourFrontPayload([string]$Explicit, [string[]]$Candidates) {
    if ($Explicit) { return (Get-Item -LiteralPath $Explicit -Force).FullName }
    foreach ($name in $Candidates) {
        $file = Join-Path $PSScriptRoot $name
        if ([IO.File]::Exists($file)) { return $file }
    }
    throw "Missing $($Candidates[0]). Extract the complete package first."
}

function Get-FourFrontLoader([string]$Temp) {
    $name = 'BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793+dbc82f0.zip'
    $sha = '5b63d7d0e92a2448ccd13b738ff95ff1cc1026c6d718555d4df8e6c824953ac4'
    $local = @($LoaderZip)
    if (!$LoaderZip) { $local = @((Join-Path $PSScriptRoot $name), (Join-Path $PSScriptRoot ".build\loader\$name")) }
    foreach ($file in $local) {
        if ([IO.File]::Exists($file) -or $LoaderZip) {
            $path = (Get-Item -LiteralPath $file -Force).FullName
            Assert-FourFrontHash $path $sha
            return $path
        }
    }

    $path = Join-Path $Temp $name
    $client = New-Object Net.WebClient
    $tls = [Net.ServicePointManager]::SecurityProtocol
    try {
        [Net.ServicePointManager]::SecurityProtocol = $tls -bor [Net.SecurityProtocolType]::Tls12
        try {
            Write-Host "Downloading BepInEx build 793 from builds.bepinex.dev..."
            $client.DownloadFile("https://builds.bepinex.dev/projects/bepinex_be/793/$($name.Replace('+','%2B'))", $path)
        } catch [Net.WebException] {
            # Public GitHub Actions artifact. Digest from
            # https://api.github.com/repos/BepInEx/BepInEx/actions/artifacts/13443608455
            Write-Host "Trying BepInEx's public GitHub Actions build via nightly.link (136.7 MB)..."
            $ci = Join-Path $Temp 'BepInEx_CI_793.zip'
            $client.DownloadFile('https://nightly.link/BepInEx/BepInEx/actions/artifacts/13443608455.zip', $ci)
            Assert-FourFrontHash $ci '66ba19f1a24f69cb0aac9440bebacfb61a592f8a74425320fa8835b42e4d72bc'
            $zip = [IO.Compression.ZipFile]::OpenRead($ci)
            try { [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($name), $path, $true) }
            finally { $zip.Dispose() }
        }
        Assert-FourFrontHash $path $sha
        return $path
    } finally {
        $client.Dispose()
        [Net.ServicePointManager]::SecurityProtocol = $tls
    }
}

$game = Resolve-FourFrontGame $GameDir
$version = Join-Path ([IO.Directory]::GetParent($game).FullName) 'version.txt'
if (![IO.File]::Exists($version) -or ([IO.File]::ReadAllLines($version) | Select-Object -First 1) -cne '7087.119646.2026-12-10T12-45-40') {
    throw "Unsupported build. Check the first line of $version"
}
if (![IO.File]::Exists((Join-Path $game 'GameAssembly.dll'))) { throw 'Missing GameAssembly.dll.' }
$items = @('dotnet', 'BepInEx', '.doorstop_version', 'doorstop_config.ini', 'winhttp.dll')
$conflicts = @([IO.Directory]::EnumerateFileSystemEntries($game) | Where-Object {
    [IO.Path]::GetFileName($_) -in ($items + @('MelonLoader', 'version.dll', 'dinput8.dll'))
})
if ($conflicts.Count) { throw "Existing loader or file conflict. No files changed: $($conflicts -join ', ')" }

$plugin = Find-FourFrontPayload $PluginPath @('BepInEx\plugins\FourFront\FourFront.dll', 'FourFront.dll', 'dist\FourFront.dll')
$patch = Find-FourFrontPayload $PatchPath @('BepInEx\core\LibCpp2IL.dll', 'LibCpp2IL.dll', '.build\wrappers\core793\LibCpp2IL.dll')
$config = Find-FourFrontPayload '' @('BepInEx\config\local.fourfront.cfg', 'local.fourfront.cfg')
$manifest = Join-Path $PSScriptRoot 'SHA256.txt'
if ([IO.File]::Exists($manifest)) {
    foreach ($payload in @($plugin,$patch,$config)) {
        $relative = $payload.Substring($PSScriptRoot.Length + 1).Replace('\','/')
        $lines = @([IO.File]::ReadLines($manifest) | Where-Object { $_.Replace('\','/') -match ('^[A-Fa-f0-9]{64}\s+\*?' + [regex]::Escape($relative) + '$') })
        if ($lines.Count -ne 1) { throw "Missing or ambiguous checksum for $relative" }
        Assert-FourFrontHash $payload $lines[0].Substring(0,64)
    }
}
Assert-FourFrontHash $patch 'e0b20bf08276b755d3376884e86695ff9bab937dee3a5f3361aaec4d1280f496'

Add-Type -AssemblyName System.IO.Compression.FileSystem
$stage = Join-Path $game ('.FourFront-install-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
$moved = @()
$cleanup = $true
try {
    $loader = Get-FourFrontLoader $stage
    $tree = Join-Path $stage 'loader'
    [IO.Compression.ZipFile]::ExtractToDirectory($loader, $tree)
    [IO.File]::Move((Join-Path $tree 'changelog.txt'), (Join-Path $tree 'BepInEx\changelog.txt'))
    [void][IO.Directory]::CreateDirectory((Join-Path $tree 'BepInEx\plugins\FourFront'))
    [void][IO.Directory]::CreateDirectory((Join-Path $tree 'BepInEx\config'))
    [IO.File]::Copy($patch, (Join-Path $tree 'BepInEx\core\LibCpp2IL.dll'), $true)
    [IO.File]::Copy($plugin, (Join-Path $tree 'BepInEx\plugins\FourFront\FourFront.dll'))
    [IO.File]::Copy($config, (Join-Path $tree 'BepInEx\config\local.fourfront.cfg'))
    $settings = @'
[Logging]
UnityLogListening = false

[Logging.Console]
Enabled = false

[IL2CPP]
UnityBaseLibrariesSource =
ScanMethodRefs = false
PreloadIL2CPPInteropAssemblies = false
'@
    [IO.File]::WriteAllText((Join-Path $tree 'BepInEx\config\BepInEx.cfg'), $settings + [Environment]::NewLine)
    [IO.File]::WriteAllText((Join-Path $tree 'BepInEx\.fourfront-install'), 'FourFront-793-v1')

    # Publish winhttp.dll last. All moves stay on the same volume.
    foreach ($name in $items) {
        Move-FourFrontItem $tree $game $name
        $moved = @($name) + $moved
    }
    Write-Host "Installed FourFront to $game. First startup may take several minutes."
} catch {
    foreach ($name in $moved) {
        try { Move-FourFrontItem $game $tree $name }
        catch { $cleanup = $false; Write-Warning "Rollback incomplete for $name. Keep $stage for inspection." }
    }
    throw
} finally {
    if ($cleanup -and [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($stage)) -eq $game -and
        [IO.Path]::GetFileName($stage) -match '^\.FourFront-install-[0-9a-f]{32}$' -and
        !([IO.File]::GetAttributes($stage) -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
