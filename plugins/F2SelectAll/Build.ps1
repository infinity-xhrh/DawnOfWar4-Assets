# Rebuild in a fresh scratch directory. This never deploys to BepInEx.
[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$Game,
 [string]$Compiler,
 [string]$ReferencePack,
 [string]$Destination,
 [switch]$Test
)
$ErrorActionPreference='Stop'
$gameRoot=(Resolve-Path -LiteralPath $Game).Path
if (-not (Test-Path -LiteralPath (Join-Path $gameRoot 'DawnOfWar4.exe'))) {
 $gameRoot=Join-Path $gameRoot 'DawnOfWar4'
}
$be=(Resolve-Path -LiteralPath (Join-Path $gameRoot 'BepInEx')).Path
if (-not (Test-Path -LiteralPath (Join-Path $gameRoot 'DawnOfWar4.exe'))) {throw 'Game folder must contain DawnOfWar4.exe.'}
if ((Get-Content -LiteralPath (Join-Path $gameRoot '../version.txt') -Encoding UTF8 -Raw).Trim() -notlike '7153.120364.*') {throw 'The plug-in targets game build 7153.120364.'}
$dotnet=(Get-Command 'dotnet.exe' -ErrorAction Stop).Source
if (-not $Compiler) {
 $sdks=& $dotnet --list-sdks | ForEach-Object {
  if($_ -match '^(\d+\.\d+\.\d+(?:-\S+)?) \[(.+)\]') { Join-Path $Matches[2] ($Matches[1]+'/Roslyn/bincore/csc.dll') }
 }
 if (-not $sdks) {throw 'Provide -Compiler C:\path\to\Roslyn\bincore\csc.dll or install a .NET SDK.'}
 $Compiler=$sdks | Select-Object -Last 1
}
if (-not $ReferencePack) {
 $root=Join-Path (Split-Path -Parent $dotnet) 'packs/Microsoft.NETCore.App.Ref'
 $dirs=Get-ChildItem -LiteralPath $root -Directory -Filter '6.*' | Sort-Object {[version]$_.Name} -Descending
 if (-not $dirs) {throw 'Specify -ReferencePack pointing to a .NET 6 ref/net6.0 directory.'}
 $ReferencePack=Join-Path ($dirs | Select-Object -First 1).FullName 'ref/net6.0'
}
$Compiler=(Resolve-Path -LiteralPath $Compiler).Path
$ReferencePack=(Resolve-Path -LiteralPath $ReferencePack).Path
if (-not (Test-Path -LiteralPath (Join-Path $ReferencePack 'System.Runtime.dll'))) {throw 'Missing .NET 6 reference assemblies.'}
if (-not $Destination) { $Destination=Join-Path ([IO.Path]::GetTempPath()) ('F2SelectAll-'+[Guid]::NewGuid().ToString('N')) }
if (Test-Path -LiteralPath $Destination) {throw 'Pass a new, non-existing -Destination folder.'}
$target=[IO.Path]::GetFullPath($Destination)
if (($target+'\').StartsWith(([IO.Path]::GetFullPath($gameRoot)+'\'),[StringComparison]::OrdinalIgnoreCase)) {throw 'Build outside the game directory.'}
$work=[IO.Directory]::CreateDirectory($target).FullName
$bin=[IO.Directory]::CreateDirectory((Join-Path $work 'out')).FullName
$common=@('-nologo','-nostdlib+','-nullable:enable','-langversion:10','-optimize+','-deterministic+')
$framework=@(Get-ChildItem -LiteralPath $ReferencePack -File -Filter '*.dll'|ForEach-Object {'-reference:"'+$_.FullName+'"'})
$native=@(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'src/references.txt') -Encoding UTF8|Where-Object {$_} |ForEach-Object {
 if ($_ -notmatch '^(core|interop)/[A-Za-z0-9_.-]+\.dll$') {throw 'Bad reference name.'}
 '-reference:"'+(Resolve-Path -LiteralPath (Join-Path $be $_)).Path+'"'
})
function Invoke-CardCompiler([string]$UnitName,[string[]]$Sources,[switch]$Library) {
 $kind=if($Library){'library'}else{'exe'}
 $path=if($Library){$bin}else{$work}
 $rsp=Join-Path $work ($UnitName+'.rsp')
 $out=Join-Path $path ($UnitName+'.dll')
 $lines=$common+('-target:'+$kind)+$framework+$Sources+('-out:"'+$out+'"')
 [IO.File]::WriteAllLines($rsp,[string[]]$lines,[Text.UTF8Encoding]::new($true))
 & $dotnet --roll-forward Major $Compiler ("@"+$rsp)
 if ($LASTEXITCODE) { throw "C# compile failed for $UnitName" }
 if (-not $Library) {
  [IO.File]::WriteAllText((Join-Path $path ($UnitName+'.runtimeconfig.json')),'{"runtimeOptions":{"tfm":"net6.0","rollForward":"Major","framework":{"name":"Microsoft.NETCore.App","version":"6.0.0"}}}')
 }
}
$src=Join-Path $PSScriptRoot 'src'
$core='"'+(Join-Path $src 'Selection.cs')+'"'
$entry='"'+(Join-Path $src 'Plugin.cs')+'"'
Invoke-CardCompiler 'F2SelectAll' ($native+@($core,$entry)) -Library
Write-Output "Built in $bin. No files installed."
if ($Test) {
 $tester='"'+(Join-Path $PSScriptRoot 'tests/SelectionTests.cs')+'"'
 Invoke-CardCompiler 'SelectionTests' @($core,$tester)
 & $dotnet (Join-Path $work 'SelectionTests.dll')
 if ($LASTEXITCODE) {throw 'Unit tests failed.'}
}
Get-FileHash -LiteralPath (Join-Path $bin 'F2SelectAll.dll') -Algorithm SHA256
