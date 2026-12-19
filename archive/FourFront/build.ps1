# Build from PowerShell with the .NET 6+ runtime. No SDK or game install required.
[CmdletBinding()]
param(
    [string] $CorePath,
    [switch] $Test
)

$ErrorActionPreference = 'Stop'
$cache = Join-Path $PSScriptRoot '.build'
$dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
[void][IO.Directory]::CreateDirectory($cache)
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Pin the full package, then extract just the matching files to a flat directory.
function Restore-FourFrontFiles([string]$Url, [string]$Sha256, [string]$Target, [string]$Match) {
    $file = Join-Path $cache ([IO.Path]::GetFileName($Url))
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        Write-Host "Downloading $Url"
        Invoke-WebRequest -Uri $Url -OutFile "$file.partial" -UseBasicParsing
        if ((Get-FileHash -LiteralPath "$file.partial" -Algorithm SHA256).Hash -ne $Sha256) {
            throw "SHA-256 mismatch for $Url"
        }
        Move-Item -LiteralPath "$file.partial" -Destination $file
    }
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $Sha256) {
        throw "Invalid cached archive. Remove $file and rebuild."
    }
    [void][IO.Directory]::CreateDirectory($Target)
    $archive = [IO.Compression.ZipFile]::OpenRead($file)
    try {
        foreach ($entry in $archive.Entries) {
            if ($entry.FullName -match $Match) {
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $Target $entry.Name), $true)
            }
        }
    } finally {
        $archive.Dispose()
    }
}

$nuget = 'https://api.nuget.org/v3-flatcontainer'
Restore-FourFrontFiles "$nuget/microsoft.net.compilers.toolset/4.8.0/microsoft.net.compilers.toolset.4.8.0.nupkg" `
    '37333f4f1e2ce55e621355d6da651dc23d4cb5f94a8f76b9478816e87f110ad9' "$cache/csc" `
    '^tasks/netcore/bincore/(csc\.[a-z.]+|Microsoft\.CodeAnalysis(\.CSharp)?\.dll|System\.[^/]+\.dll)$'
Restore-FourFrontFiles "$nuget/microsoft.netcore.app.ref/6.0.36/microsoft.netcore.app.ref.6.0.36.nupkg" `
    'f4b66056820517ca8dc94bbc91d26b6062eeb4c17f70bd8af361cddb2c30971f' "$cache/ref" '^ref/net6\.0/[^/]+\.dll$'
if (-not $CorePath) {
    $CorePath = Join-Path $cache 'core793'
    Restore-FourFrontFiles 'https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip' `
        '5b63d7d0e92a2448ccd13b738ff95ff1cc1026c6d718555d4df8e6c824953ac4' $CorePath `
        '^BepInEx/core/(BepInEx\.Core|BepInEx\.Unity\.IL2CPP|0Harmony|Il2CppInterop\.Runtime|SemanticVersioning)\.dll$'
}

$libraries = foreach ($name in 'BepInEx.Core', 'BepInEx.Unity.IL2CPP', '0Harmony') {
    (Get-Item -LiteralPath (Join-Path $CorePath "$name.dll")).FullName
}
foreach ($name in 'Il2CppInterop.Runtime', 'SemanticVersioning') {
    $file = Join-Path $CorePath "$name.dll"
    if (Test-Path -LiteralPath $file -PathType Leaf) { $libraries += (Get-Item -LiteralPath $file).FullName }
}
$references = @(Get-ChildItem -LiteralPath "$cache/ref" -Filter '*.dll' -File | Sort-Object Name | ForEach-Object FullName)
$references += $libraries
$source = @(Get-ChildItem -LiteralPath "$PSScriptRoot/src" -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
if (-not $source.Count) { throw 'Missing src/*.cs' }

function Build-FourFrontTarget([string]$Output, [string]$Kind, [string[]]$Files) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Output))
    $rsp = Join-Path $cache "$Kind.rsp"
    $lines = @('-nologo', '-nostdlib+', '-langversion:10', '-nullable:enable', '-optimize+', '-deterministic+',
               "-target:$Kind", ('-out:"{0}"' -f $Output))
    $lines += foreach ($ref in $references) { '-reference:"{0}"' -f $ref }
    $lines += ('-resource:"{0}",FourFront.TwinBeacons.json' -f (Join-Path $PSScriptRoot 'maps/TwinBeacons.json'))
    $lines += foreach ($inputFile in $Files) { '"{0}"' -f $inputFile }
    [IO.File]::WriteAllLines($rsp, [string[]]$lines, [Text.Encoding]::UTF8)
    & $dotnet --roll-forward Major "$cache/csc/csc.dll" -noconfig "@$rsp"
    if ($LASTEXITCODE -ne 0) { throw "C# compilation failed for $Output" }
    Write-Host "Built $Output"
}

Build-FourFrontTarget "$PSScriptRoot/dist/FourFront.dll" library $source
if ($Test) {
    $tests = @(Get-ChildItem -LiteralPath "$PSScriptRoot/tests" -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
    if (-not $tests.Count) { throw 'Missing tests/*.cs' }
    $runner = "$cache/tests/FourFrontTests"
    Build-FourFrontTarget "$runner.dll" exe ($source + $tests)
    Copy-Item -LiteralPath $libraries -Destination "$cache/tests" -Force
    $runtime = '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.0"}}}'
    [IO.File]::WriteAllText("$runner.runtimeconfig.json", $runtime)
    & $dotnet --roll-forward Major "$runner.dll"
    if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE" }
}
