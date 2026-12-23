$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$installed=Resolve-Path ../DawnOfWar4/BepInEx/plugins/Solemnace
$release=Resolve-Path ./release/Solemnace
$expected=@('Trazyn.dll','bust.png','portrait.png','Solemnace.mesh')
foreach($file in $expected){
    $src=(Get-FileHash -LiteralPath (Join-Path $release $file)).Hash
    $dst=(Get-FileHash -LiteralPath (Join-Path $installed $file)).Hash
    if($src -ne $dst){throw "File differs: $file"}
    Write-Output "$src $file"
}
foreach($marker in 'trial.once','probe.once'){
 if(Test-Path (Join-Path $installed $marker)){throw 'Test marker'}
}
foreach($variant in 'Debug','Release'){
 $test=Join-Path "./bin/$variant/net6.0" Trazyn.dll
 if($variant -eq 'Debug' -and (Test-Path $test) -and (Get-FileHash $test).Hash -eq (Get-FileHash (Join-Path $installed 'Trazyn.dll')).Hash){throw 'Debug build installed'}
}
Add-Type -Path ../DawnOfWar4/BepInEx/core/Mono.Cecil.dll
$lib=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $release 'Trazyn.dll'))
try{
 if($lib.Name.Version.ToString(3) -ne '1.4.0'){throw 'Incorrect assembly version'}
 if(($lib.MainModule.GetType('Solemnace.Plugin').Fields | Where-Object Name -eq 'BaseDps').Constant -ne 200){throw 'DPS mismatch'}
 foreach($t in $lib.MainModule.GetTypes()){
  if($t.Name -in 'Trial','Probe','InspectGame'){throw "Debug class $t"}
  foreach($m in $t.Methods){
   if(!$m.HasBody){continue}
   foreach($ins in $m.Body.Instructions){
    if($ins.Operand -match '(::Quit\(|::StartSinglePlayerGameAsync|::CaptureScreenshot\(|::SetResource\(|trial.once|::SwitchFaction\(|::SpawnUnit\(|::UseAbility\(|::ProduceUnit\(|::Attack\(|::Move\(|probe.once)'){throw $ins}
   }
  }
 }
 Write-Output 'Release verified. No automatic game, battle setup, quit, or debug resource injection.'
}finally{$lib.Dispose()}
