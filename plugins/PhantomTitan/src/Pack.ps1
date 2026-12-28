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
Copy-Item -LiteralPath '.\Checks\PhantomCheck.cs','.\Phantom-README.txt' -Destination $out
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /codepage:65001 /r:System.Web.Extensions.dll "/out:$out\PhantomCheck.exe" "$out\PhantomCheck.cs"
if($LASTEXITCODE){throw 'Checker build failed'}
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
$version=([xml](Get-Content -LiteralPath '.\PhantomTitan.csproj' -Raw)).Project.PropertyGroup.Version
$assembly=[Reflection.AssemblyName]::GetAssemblyName("$dest\PhantomTitan.dll")
if($assembly.Version.ToString(3) -ne $version){throw 'Version mismatch'}
$ref=Get-Content -LiteralPath '..\_exports\Friends-Units-2.2.0\checks.json' -Encoding UTF8 -Raw | ConvertFrom-Json
$ma='BepInEx\plugins\DoW4CustomMaps'
$maps=@(foreach($m in $ref.maps){
 $source=if($m.output.Count){"$ma\recipes\$($m.id).json"}else{"$ma\maps\$($m.id)"}
 $files=@($m.files)+@($m.output)
 foreach($f in $files){
    if((Read-Digest $game $f.path).sha256 -ne $f.sha256){throw "Map or rule plugin has changed: $($f.path)"}
 }
 [ordered]@{id=$m.id;title=$m.title;source=$source;files=$files}
})
$ids=@((Get-ChildItem -LiteralPath "$game\$ma\maps" -Directory).Name)+@((Get-ChildItem -LiteralPath "$game\$ma\recipes" -Filter *.json -File).BaseName)
if(Compare-Object $ids $maps.id){throw 'Review new map list'}
[ordered]@{version=$version;payload=$payload;required=$required;maps=$maps}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath "$out\Phantom-files.json" -Encoding UTF8
$all=@(Get-ChildItem -LiteralPath $out -File -Recurse)
if($all.Count -ne 9 -or (Get-ChildItem -LiteralPath $dest -File|Where-Object Name -NotIn $payload)){throw 'Review staging files'}
$zip=Join-Path $PSScriptRoot "PhantomTitan-$version.zip"
Compress-Archive -Path "$out\*" -DestinationPath $zip -Force
Get-FileHash -LiteralPath $zip|Format-List
if($Install){
 if(Get-ChildItem -Path "$game\$plugin\trial.*" -ErrorAction SilentlyContinue){throw 'Trial is pending or its results have not been collected.'}
 New-Item -ItemType Directory -Force -Path "$game\$plugin"|Out-Null
 foreach($file in $payload){Copy-Item -LiteralPath "$dest\$file" -Destination "$game\$plugin\$file"}
 & "$out\PhantomCheck.exe" $game --no-pause
 if($LASTEXITCODE){throw 'Installed files do not match'}
 & '..\KillaKans\Checks\VerifySurface.ps1'
}
