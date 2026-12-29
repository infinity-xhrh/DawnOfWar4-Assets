# Windows, PowerShell 7, .NET SDK 9 with the .NET 6 targeting pack.
# Build from source into .build only. Never install from this script.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$BepInEx)
$ErrorActionPreference = 'Stop'
$base = (Get-Item -LiteralPath $BepInEx).FullName
foreach ($relative in 'core\BepInEx.Core.dll','interop\UnityEngine.CoreModule.dll') {
    if (!(Test-Path -LiteralPath (Join-Path $base $relative) -PathType Leaf)) {
        throw "Missing $relative under $base"
    }
}
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot '.build'
$null = New-Item -ItemType Directory -Force -Path $out
# Building the gate also builds UnitFoundry, MekGunz, KillaKans and Trazyn.
foreach ($id in 'CoopGateCompat','Kommandos','Tankbustas','MadDread','ImperialPaladin','Solaria','PhantomTitan') {
    $project = Join-Path $src "$id\$id.csproj"
    dotnet build $project --configuration Release --artifacts-path $out --nologo -m:1 "-p:Base=$base" -p:UseSharedCompilation=false
    if ($LASTEXITCODE) { throw "Build failed for $id" }
}
$manifest = Get-Content -Raw -LiteralPath "$PSScriptRoot\dist\checks.json" -Encoding UTF8 | ConvertFrom-Json
foreach ($module in $manifest.modules) {
    $name = $module.assembly
    $binary = Join-Path $out "bin\$name\release\$name.dll"
    $version = [Reflection.AssemblyName]::GetAssemblyName($binary).Version.ToString(3)
    if ($version -ne $module.version) { throw "Version mismatch for $name" }
    Write-Output "OK $name $version"
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$checker = Join-Path $out '联机核对.exe'
& $compiler /nologo /optimize+ /codepage:65001 /r:System.Web.Extensions.dll "/out:$checker" "$src\Checker\UnitsCheck.cs"
if ($LASTEXITCODE) { throw 'Checker build failed' }
Copy-Item -LiteralPath "$PSScriptRoot\dist\checks.json" -Destination $out -Force
Write-Output "OK $out"
