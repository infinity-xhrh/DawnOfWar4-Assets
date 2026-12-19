[CmdletBinding()]
param(
    [string] $BepInEx = 'E:\Program Files (x86)\steamapps\common\DawnOfWar4\DawnOfWar4\BepInEx',
    [string] $CompilerCache = (Join-Path $PSScriptRoot '..\.build'),
    [switch] $Test
)
$ErrorActionPreference = 'Stop'
$cache = (Resolve-Path -LiteralPath $CompilerCache).Path
$compiler = (Get-Item -LiteralPath "$cache/csc/csc.dll").FullName
$dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
$refs = @(Get-ChildItem -LiteralPath "$cache/ref" -File -Filter '*.dll' | Sort-Object Name | ForEach-Object FullName)
if (!$refs.Count) { throw 'Missing .NET 6 reference assemblies' }
$libs = @(foreach ($name in 'BepInEx.Core','BepInEx.Unity.IL2CPP','Il2CppInterop.Runtime','SemanticVersioning','0Harmony') {
    (Get-Item -LiteralPath "$BepInEx/core/$name.dll").FullName
})
$libs += foreach ($name in 'Il2Cppmscorlib','UnityEngine.CoreModule','Unity.RenderPipelines.Core.Runtime','Unity.RenderPipelines.HighDefinition.Runtime') {
    (Get-Item -LiteralPath "$BepInEx/interop/$name.dll").FullName
}
[void][IO.Directory]::CreateDirectory("$PSScriptRoot/dist")
[void][IO.Directory]::CreateDirectory("$PSScriptRoot/.build")
function Build-CoopRenderTarget([string]$Output,[string]$Kind,[string[]]$Inputs,[string[]]$Dependencies) {
    $argsFile = "$PSScriptRoot/.build/$Kind.rsp"
    $lines = @('-nologo', '-nostdlib+', '-langversion:10', '-nullable:enable', '-optimize+', '-deterministic+', '-warnaserror+', "-target:$Kind", ('-out:"{0}"' -f $Output))
    $lines += foreach ($ref in $Dependencies) { '-reference:"{0}"' -f $ref }
    $lines += foreach ($src in $Inputs) { '"{0}"' -f $src }
    [IO.File]::WriteAllLines($argsFile, [string[]]$lines, [Text.Encoding]::UTF8)
    & $dotnet --roll-forward Major $compiler -noconfig "@$argsFile"
    if ($LASTEXITCODE) { throw "Build failed for $Output" }
}
$sources = @(Get-ChildItem -LiteralPath "$PSScriptRoot/src" -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
Build-CoopRenderTarget "$PSScriptRoot/dist/CoopRender.dll" library $sources ($refs+$libs)
Get-FileHash -LiteralPath "$PSScriptRoot/dist/CoopRender.dll" -Algorithm SHA256
if ($Test) {
    $runner = "$PSScriptRoot/.build/Tests"
    $testfiles = @("$PSScriptRoot/src/Policy.cs","$PSScriptRoot/src/Lease.cs","$PSScriptRoot/tests/RenderDoubles.cs","$PSScriptRoot/tests/Tests.cs")
    Build-CoopRenderTarget "$runner.dll" exe $testfiles $refs
    [IO.File]::WriteAllText("$runner.runtimeconfig.json", '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.0"}}}')
    & $dotnet --roll-forward Major "$runner.dll"
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
