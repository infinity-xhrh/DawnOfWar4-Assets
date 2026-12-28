param([Parameter(Mandatory=$true)][string]$Game,[switch]$Installed)
$ErrorActionPreference='Stop'
$src=Split-Path -Parent $PSScriptRoot
$game=(Get-Item -LiteralPath $Game).FullName
$plug=Join-Path $game 'BepInEx\plugins\Kommandos'
$built=Join-Path $src 'bin\Release\net6.0\Kommandos.dll'
$file=if($Installed){Join-Path $plug 'Kommandos.dll'}else{$built}
Add-Type -Path (Join-Path $game 'BepInEx\core\Mono.Cecil.dll')
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($file)
try{
 $module=$assembly.MainModule
 $calls=$module.GetMemberReferences()
 if($module.GetType('Kommandos.Trial') -or ($calls | Where-Object {$_.Name -in 'SpawnUnit','StartSinglePlayerGameAsync','CaptureScreenshot','SetResource','ProduceUnit','Quit','SetupGame','SetZoomRaw','SpawnStructure','StartProduction','FinishProduction','SetToLevel','VeterancyLevelUp','StartUpgrade','StartInstantUpgradeInternal'})){throw "Trial or production intervention in release"}
 $surface=$module.GetType('Kommandos.HullSurface')
 $seal=($surface.Methods | Where-Object Name -eq 'Seal').Body.Instructions
 $validate=$seal | Where-Object {$_.Operand.Name -eq 'ValidateMaterial'}
 $set=$seal | Where-Object {$_.Operand.Name -eq 'set_renderQueue'}
 $get=$seal | Where-Object {$_.Operand.Name -eq 'get_renderQueue'}
 if(!$validate -or !$set -or !$get -or $set.Offset -le $validate.Offset -or $set.Previous.Operand -ne 2225 -or $get.Offset -le $set.Offset){throw "Queue"}
 $mask=($surface.Methods | Where-Object Name -eq 'VehicleLayers').Body.Instructions
 $values=@($mask | Where-Object {$_.OpCode.Name -eq 'ldc.i4'} | ForEach-Object Operand)
 $filter=($surface.Methods | Where-Object Name -eq 'Filter').Body.Instructions.OpCode.Name
 $ctor=($module.GetType('Kommandos.Ork').Methods | Where-Object Name -eq '.ctor').Body.Instructions
 $load=($module.GetType('Kommandos.Garage').Methods | Where-Object Name -eq 'Load').Body.Instructions
 if(128 -notin $values -or 3136 -notin $values -or (($filter -join ' ') -notmatch 'or ldarg.2 not and') -or
   !($ctor | Where-Object {$_.Operand.Name -eq 'VehicleLayers'}) -or !($ctor | Where-Object {$_.Operand.Name -eq 'set_renderingLayerMask'}) -or
   !($load | Where-Object {$_.Operand.Name -eq 'Seal'})){throw "Surface"}
 $def=($module.GetType('Kommandos.Factory').Methods | Where-Object Name -eq 'Define').Body.Instructions
 if(($def | Where-Object {$_.Operand -eq 'unit_ork_kommando_base'}) -or !($def | Where-Object {$_.Operand.Name -eq 'CheckExit'})){throw "Missing exit template check"}
 $factory=$module.GetType('Kommandos.Factory')
 $balance=@{Health=2500;Armor=4;Range=32;Seconds=22;Population=5;Cycle=2;Direct=84;BlastPerMember=14;BladePerMinute=3300}
 foreach($key in $balance.Keys){
  $field=$factory.Fields | Where-Object Name -eq $key
  if(!$field -or !$field.HasConstant -or $field.Constant -ne $balance[$key]){throw "Stat mismatch $key"}
 }
 $ratings=@{LightInfantryMinDamage=150;LightInfantryMaxDamage=190;HeavyInfantryMinDamage=95;HeavyInfantryMaxDamage=130;VehicleMinDamage=25;VehicleMaxDamage=45;StructureMinDamage=30;StructureMaxDamage=50}
 foreach($key in $ratings.Keys){
  if(!($def | Where-Object {$_.Operand.Name -eq ("set_"+$key) -and $_.Previous.Operand -eq $ratings[$key]})){throw "Panel mismatch $key"}
 }
 $bayonet=($factory.Methods | Where-Object Name -eq 'Bayonet').Body.Instructions

 $prepare=($module.GetType('Kommandos.Plugin').Methods | Where-Object Name -eq 'Prepare').Body.Instructions
 $shot=($factory.Methods | Where-Object Name -eq 'SpeshulShoota').Body.Instructions
 if(!($shot | Where-Object {$_.Operand.Name -eq 'set_Damage' -and $_.Previous.Operand -eq 84}) -or
    !($bayonet | Where-Object {$_.Operand.Name -eq 'set_Damage' -and $_.Previous.Operand -eq 3300}) -or
    !($shot | Where-Object {$_.Operand.Name -eq 'set_DisabledInCombatStyle' -and $_.Previous.OpCode.Name -eq 'ldc.i4.1'}) -or
    !($shot | Where-Object {$_.Operand.Name -eq 'SecondsToTicks'})){throw 'Weapon stats'}
 Write-Output 'PASS 2500 HP, 4 armour, range 32, direct + scatter, blade DPM, four panel ratings'
 if($assembly.Name.Version.ToString() -ne '1.0.0.0' -or
    !($prepare | Where-Object {$_.Operand.Name -eq 'Allowed'}) -or
    !($def | Where-Object {$_.Operand.Name -eq 'set_InvisibleRange'}) -or
    !($def | Where-Object {$_.Operand.Name -eq 'set_ConcealedRange'}) -or
    !($shot | Where-Object {$_.Operand.Name -eq 'set_AreaDamageTarget' -and $_.Previous.OpCode.Name -eq 'ldc.i4.2'}) -or
    !($shot | Where-Object {$_.Operand.Name -eq 'set_AreaDamageShape' -and $_.Previous.OpCode.Name -eq 'ldc.i4.2'}) -or
    !($load | Where-Object {$_.Operand.DeclaringType.Name -eq 'RelicRig'}) -or
    !($load | Where-Object {$_.Operand.DeclaringType.Name -eq 'RelicMesh'})){throw 'Missing native combat or asset reader'}
 foreach($name in '_ZWrite','_SupportDecals','_SurfaceType'){
  $expected=if($name -eq '_ZWrite'){1}else{0}
  if(!($seal | Where-Object {$_.Operand -eq $name -and $_.Offset -lt $validate.Offset -and $_.Next.Operand -eq $expected})){throw $name}
 }
 foreach($name in 'DepthOnly','GBuffer','MotionVectors'){
  if(!($seal | Where-Object {$_.Operand -eq $name -and $_.Next.OpCode.Name -eq 'ldc.i4.1' -and $_.Next.Next.Operand.Name -eq 'SetShaderPassEnabled'})){throw $name}
 }
 if(!($seal | Where-Object {$_.Operand -eq '_DISABLE_DECALS' -and $_.Next.Operand.Name -eq 'EnableKeyword'})){throw 'Decals'}
 Write-Output "PASS $file $($assembly.Name.Version) material, layers, exit template, original RGM/RHKA, native camouflage, enemy cone, no debug driver"
}finally{$assembly.Dispose()}
if($Installed){
 $release=Join-Path $src '..\dist\BepInEx\plugins\Kommandos'
 foreach($leaf in 'Kommandos.dll','nob_kommando_common.rgm','speshulshoota_standard_common.rgm','nob_kommando_2hand_range.rhka','Kommando.tex','portrait.png','bust.png'){
  if((Get-FileHash -LiteralPath (Join-Path $plug $leaf)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $release $leaf)).Hash){throw $leaf}
 }
 if((Test-Path -LiteralPath (Join-Path $plug 'trial.once')) -or (Test-Path -LiteralPath (Join-Path $plug 'trial.done'))){throw "Trial marker"}
 Write-Output "PASS installed files match release"
}
