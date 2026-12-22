# Rebuild in a fresh scratch directory. This never deploys to BepInEx.
[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$Game,
 [string]$Compiler,
 [string]$ReferencePack,
 [string]$Destination,
 [switch]$Test,
 [switch]$CheckDiscovery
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
if (-not $Destination) { $Destination=Join-Path ([IO.Path]::GetTempPath()) ('PrimarchAtelier-'+[Guid]::NewGuid().ToString('N')) }
if (Test-Path -LiteralPath $Destination) {throw 'Pass a new, non-existing -Destination folder.'}
$target=[IO.Path]::GetFullPath($Destination)
if (($target+'\').StartsWith(([IO.Path]::GetFullPath($gameRoot)+'\'),[StringComparison]::OrdinalIgnoreCase)) {throw 'Build outside the game directory.'}
$work=[IO.Directory]::CreateDirectory($target).FullName
$bin=[IO.Directory]::CreateDirectory((Join-Path $work 'out')).FullName
$common=@('-nologo','-nostdlib+','-nullable:enable','-langversion:10','-optimize+','-deterministic+')
$framework=@(Get-ChildItem -LiteralPath $ReferencePack -File -Filter '*.dll'|ForEach-Object {'-reference:"'+$_.FullName+'"'})
$native=@(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'references.txt') -Encoding UTF8|Where-Object {$_} |ForEach-Object {
 if ($_ -notmatch '^(core|interop)/[A-Za-z0-9_.-]+\.dll$') {throw 'Bad reference name.'}
 '-reference:"'+(Resolve-Path -LiteralPath (Join-Path $be $_)).Path+'"'
})
$plugin=@('PrimarchData','PrimarchPlugin','PrimarchStage','PrimarchSurface','PrimarchLabels','PrimarchCards')|ForEach-Object {'"'+(Join-Path $PSScriptRoot ($_+'.cs'))+'"'}
$embedded=@()
foreach($id in 'G','S','K'){
 $asset=Join-Path $bin ($id+'.p4m')
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('assets/'+$id+'.p4m')) -Destination $asset
 $embedded+='-resource:"'+$asset+'",Atelier.'+$id+'.p4m'
 foreach($format in 'card','panel'){
  $filename=$id+'.'+$format+'.png'
  $art=Join-Path $PSScriptRoot ('assets/'+$filename)
  $embedded+='-resource:"'+$art+'",Atelier.'+$filename
 }
 if($Test){Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('tests/'+$id+'.test')) -Destination $work}
}
function Invoke-AtelierCompiler([string]$UnitName,[string[]]$Sources,[switch]$Library) {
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
Invoke-AtelierCompiler 'PrimarchAtelier' ($native+$plugin+$embedded) -Library
Write-Output "Build completed in $bin. No files installed."
if($Test) {
 Invoke-AtelierCompiler 'Probe' @($plugin[0],('"'+(Join-Path $PSScriptRoot 'tests/Probe.cs')+'"'))
 & $dotnet (Join-Path $work 'Probe.dll') $work
 if ($LASTEXITCODE) {throw 'Solver test failed.'}
 Invoke-AtelierCompiler 'Lifecycle' ($plugin+$embedded+@(('"' + (Join-Path $PSScriptRoot 'tests/Adapters.cs') + '"'),('"' + (Join-Path $PSScriptRoot 'tests/Lifecycle.cs') + '"')))
 & $dotnet (Join-Path $work 'Lifecycle.dll') $work
 if ($LASTEXITCODE) {throw 'Adapter test failed.'}
}
if($CheckDiscovery) {
 Invoke-AtelierCompiler 'RealDiscovery' @(('"'+(Join-Path $PSScriptRoot 'tests/RealDiscovery.cs')+'"'))
 & $dotnet (Join-Path $work 'RealDiscovery.dll') $be $work
 if ($LASTEXITCODE) {throw 'Custom Maps discovery failed.'}
}
