param([switch]$Install,[switch]$NoBuild)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if(!$NoBuild){
 $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
 $env:DOTNET_CLI_HOME=Join-Path $PSScriptRoot 'obj\home'
 dotnet build PhantomTitan.csproj -c Release -v:q --nologo -p:NuGetAudit=false
 if($LASTEXITCODE){throw 'Release build failed'}
}
$game=(Get-Item -LiteralPath '..\DawnOfWar4').FullName
$plugin='BepInEx\plugins\PhantomTitan'
$out=Join-Path $PSScriptRoot 'release'
$dest=Join-Path $out $plugin
New-Item -ItemType Directory -Force -Path $dest|Out-Null
$payload='PhantomTitan.dll','Phantom.mesh','Phantom.tex','portrait.png','bust.png'
Copy-Item -LiteralPath '.\bin\Release\net6.0\PhantomTitan.dll' -Destination $dest
foreach($file in $payload[1..4]){Copy-Item -LiteralPath ".\payload\$file" -Destination $dest}
Copy-Item -LiteralPath '.\Checks\Check.ps1' -Destination "$out\Check-Phantom.ps1"
Copy-Item -LiteralPath '.\Checks\Check-Phantom.cmd','.\Phantom-README.txt' -Destination $out
function Read-Digest($base,$rel){[ordered]@{path=$rel;sha256=(Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $base $rel)).Hash}}
$required=@(
 foreach($file in $payload){Read-Digest $out "$plugin\$file"}
 foreach($file in '..\version.txt','winhttp.dll','DawnOfWar4.exe','GameAssembly.dll'){Read-Digest $game $file}
 foreach($file in '0Harmony','BepInEx.Core','BepInEx.Unity.IL2CPP','Il2CppInterop.Runtime','Il2CppInterop.HarmonySupport'){
   Read-Digest $game "BepInEx\core\$file.dll"
 }
 foreach($file in 'Assembly-CSharp','KingArt.BattleLib.Public','KingArt.GameCore.Internal','KingArt.GameCore.Public','Dow4.Data.Systems.Standalone','UnityEngine.CoreModule'){
   [ordered]@{path="BepInEx\interop\$file.dll";sha256=''}
 }
)
$ma='BepInEx\plugins\DoW4CustomMaps'
$maps=@(foreach($dir in Get-ChildItem -LiteralPath "$game\$ma\maps" -Directory|Sort-Object Name){
 $files=@(foreach($f in Get-ChildItem -LiteralPath $dir.FullName -Recurse -File|Sort-Object FullName){
    Read-Digest $game ($f.FullName.Substring($game.Length+1))
 })
 [ordered]@{id=$dir.Name;files=$files}
})
if($maps.Count -ne 9){throw 'Review new map list'}
[ordered]@{version='1.0.0';payload=$payload;required=$required;loader=@(Read-Digest $game "$ma\DoW4CustomMaps.dll");maps=$maps}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath "$out\Phantom-files.json" -Encoding UTF8
$all=@(Get-ChildItem -LiteralPath $out -File -Recurse)
if($all.Count -ne 9 -or (Get-ChildItem -LiteralPath $dest -File|Where-Object Name -NotIn $payload)){throw 'Review staging files'}
$zip=Join-Path $PSScriptRoot 'PhantomTitan-1.0.0.zip'
Compress-Archive -Path "$out\*" -DestinationPath $zip -Force
Get-FileHash -LiteralPath $zip|Format-List
if($Install){
 if(Get-ChildItem -Path "$game\$plugin\trial.*" -ErrorAction SilentlyContinue){throw 'Trial is pending or its results have not been collected.'}
 New-Item -ItemType Directory -Force -Path "$game\$plugin"|Out-Null
 foreach($file in $payload){Copy-Item -LiteralPath "$dest\$file" -Destination "$game\$plugin\$file"}
 & "$out\Check-Phantom.ps1" -Game $game
 & '..\KillaKans\Checks\VerifySurface.ps1'
}
