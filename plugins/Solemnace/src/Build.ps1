param([switch]$Trial,[switch]$Install)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:DOTNET_CLI_HOME="$PSScriptRoot/obj/home"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
$kind=if($Trial){'Debug'}else{'Release'}
& 'C:\Program Files\dotnet\dotnet.exe' build -c $kind --nologo -v:q -p:NuGetAudit=false
if($LASTEXITCODE){throw 'Build failed'}
if($Install){
 $folder='../DawnOfWar4/BepInEx/plugins/Solemnace'
 New-Item -ItemType Directory -Force $folder | Out-Null
 Copy-Item "bin/$kind/net6.0/Trazyn.dll" $folder
 if(Test-Path 'Solemnace.mesh'){Copy-Item Solemnace.mesh $folder}
 if(Test-Path 'portrait.png'){Copy-Item portrait.png $folder}
}
