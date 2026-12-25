param([string]$Game=$PSScriptRoot,[string]$Peer,[string]$Map)
$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $Game).FullName
if(Test-Path -LiteralPath $root -PathType Leaf){$root=Split-Path -Parent $root}
if(Test-Path -LiteralPath (Join-Path $root 'DawnOfWar4\DawnOfWar4.exe')){$root=Join-Path $root DawnOfWar4}
if(!(Test-Path -LiteralPath (Join-Path $root 'DawnOfWar4.exe'))){throw 'Drag the folder containing DawnOfWar4.exe onto Check-Phantom.cmd.'}
$manifest=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Phantom-files.json') -Raw -Encoding UTF8|ConvertFrom-Json
$files=@{}
function Measure-LocalFile([string]$rel,[string]$want){
 $path=Join-Path $root $rel
 if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing $rel"}
 $key=$rel.Replace('\','/').ToLowerInvariant()
 if(!$files.ContainsKey($key)){$files[$key]=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
 if($want -and $files[$key] -ne $want){throw "Wrong file or version $rel"}
}
foreach($f in $manifest.required){Measure-LocalFile $f.path $f.sha256}
if(!(Select-String -LiteralPath (Join-Path $root 'doorstop_config.ini') -Pattern '^\s*enabled\s*=\s*true\b' -Quiet)){throw 'Doorstop is disabled.'}
$plugins=Join-Path $root 'BepInEx\plugins'
$names=@{}
foreach($item in Get-ChildItem -LiteralPath $plugins -File -Recurse){
 $rel=$item.FullName.Substring($root.Length+1)
 if($rel -like 'BepInEx\plugins\PhantomTitan\*' -and $item.Name -notin $manifest.payload){throw "Unexpected Titan file $rel"}
 if($item.Extension -eq '.dll'){
  $name=$item.BaseName
  try{$name=[Reflection.AssemblyName]::GetAssemblyName($item.FullName).Name}catch [BadImageFormatException]{}
  if($names.ContainsKey($name)){throw "Duplicate plugin $name in $rel and $($names[$name])"}
  $names[$name]=$rel
 }
 if($item.Extension -in '.dll','.mesh','.tex','.png','.lod','.bin','.mrk','.json','.bundle'){Measure-LocalFile $rel}
}
if(!$names.ContainsKey('PhantomTitan')){throw 'Missing PhantomTitan plugin.'}
$count=0
foreach($group in $manifest.maps){
 $id=$group.id
 $dir=Join-Path $plugins "DoW4CustomMaps\maps\$id"
 if(!(Test-Path -LiteralPath $dir)){
  if($Map -eq $id){throw "Missing selected map $id"}
  continue
 }
 if(!$names.ContainsKey('DoW4CustomMaps')){throw "Missing map loader for $id"}
 foreach($entry in $manifest.loader){Measure-LocalFile $entry.path $entry.sha256}
 foreach($entry in $group.files){Measure-LocalFile $entry.path $entry.sha256}
 $count++
 Write-Host "Map OK   $id"
}
if($Map -and $Map -notin $manifest.maps.id){throw 'Unknown custom map ID. Omit -Map for vanilla.'}
$paths=[string[]]@($files.Keys)
[Array]::Sort($paths,[StringComparer]::Ordinal)
$table=@(foreach($k in $paths){"$k=$($files[$k])"}) -join ([string][char]10)
$sha=[Security.Cryptography.SHA256]::Create()
try{$code=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($table))).Replace('-','')}finally{$sha.Dispose()}
Write-Host "OK  Phantom Titan $($manifest.version)  /  game 7153.120364  /  $($names.Count) DLLs  /  $count custom maps"
Write-Host 'Compare this code with every private lobby player'
Write-Output $code
if($Peer -and $Peer.Trim() -ne $code){throw 'Peer code differs. Compare installed plugins, versions, maps and resources.'}
if($Peer){Write-Host 'Peer file checks match. This is not a live network test.'}
