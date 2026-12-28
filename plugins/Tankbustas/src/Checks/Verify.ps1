param([Parameter(Mandatory=$true)][string]$Game,[switch]$Installed)
$ErrorActionPreference='Stop'
$src=Split-Path -Parent $PSScriptRoot
$game=(Get-Item -LiteralPath $Game).FullName
$plug=Join-Path $game 'BepInEx\plugins\Tankbustas'
$built=Join-Path $src 'bin\Release\net6.0\Tankbustas.dll'
$file=if($Installed){Join-Path $plug 'Tankbustas.dll'}else{$built}
Add-Type -Path (Join-Path $game 'BepInEx\core\Mono.Cecil.dll')
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($file)
try{
 $module=$assembly.MainModule
 $calls=$module.GetMemberReferences()
 if($module.GetType('Tankbustas.Trial') -or ($calls | Where-Object {$_.Name -in 'SpawnUnit','StartSinglePlayerGameAsync','CaptureScreenshot','SetResource','ProduceUnit','Quit','SetupGame','SetZoomRaw','SpawnStructure','StartProduction','FinishProduction','SetToLevel','VeterancyLevelUp','StartUpgrade','StartInstantUpgradeInternal'})){throw "Trial or production intervention in release"}
 $surface=$module.GetType('Tankbustas.HullSurface')
 $seal=($surface.Methods | Where-Object Name -eq 'Seal').Body.Instructions
 $validate=$seal | Where-Object {$_.Operand.Name -eq 'ValidateMaterial'}
 $set=$seal | Where-Object {$_.Operand.Name -eq 'set_renderQueue'}
 $get=$seal | Where-Object {$_.Operand.Name -eq 'get_renderQueue'}
 if(!$validate -or !$set -or !$get -or $set.Offset -le $validate.Offset -or $set.Previous.Operand -ne 2225 -or $get.Offset -le $set.Offset){throw "Queue"}
 $mask=($surface.Methods | Where-Object Name -eq 'VehicleLayers').Body.Instructions
 $values=@($mask | Where-Object {$_.OpCode.Name -eq 'ldc.i4'} | ForEach-Object Operand)
 $filter=($surface.Methods | Where-Object Name -eq 'Filter').Body.Instructions.OpCode.Name
 $ctor=($module.GetType('Tankbustas.Ork').Methods | Where-Object Name -eq '.ctor').Body.Instructions
 $load=($module.GetType('Tankbustas.Garage').Methods | Where-Object Name -eq 'Load').Body.Instructions
 if(128 -notin $values -or 3136 -notin $values -or (($filter -join ' ') -notmatch 'or ldarg.2 not and') -or
   !($ctor | Where-Object {$_.Operand.Name -eq 'VehicleLayers'}) -or !($ctor | Where-Object {$_.Operand.Name -eq 'set_renderingLayerMask'}) -or
   !($load | Where-Object {$_.Operand.Name -eq 'Seal'})){throw "Surface"}
 $def=($module.GetType('Tankbustas.Factory').Methods | Where-Object Name -eq 'Define').Body.Instructions
 if(($def | Where-Object {$_.Operand -eq 'unit_ork_tankbustas_base'}) -or !($def | Where-Object {$_.Operand.Name -eq 'CheckExit'})){throw "Missing exit template check"}
 $factory=$module.GetType('Tankbustas.Factory')
 $keys=($factory.Methods | Where-Object Name -eq '.cctor').Body.Instructions | Where-Object {$_.OpCode.Name -eq 'ldstr'} | ForEach-Object Operand
 $options=($factory.Methods | Where-Object Name -eq 'ConfigureExpansions').Body.Instructions
 $seat=($module.GetType('Tankbustas.Factory/EnableExpansions').Methods | Where-Object Name -eq 'Postfix').Body.Instructions
 if($assembly.Name.Version.ToString() -ne '1.1.0.0' -or
    'upg_ork_tankbustas_moremodels_1' -notin $keys -or 'upg_ork_tankbustas_moremodels_2' -notin $keys -or
    !($def | Where-Object {$_.Operand.Name -eq 'ConfigureExpansions'}) -or
    !($options | Where-Object {$_.Operand.Name -eq 'set_Amount' -and $_.Previous.OpCode.Name -eq 'ldc.i4.2' -and $_.Operand.DeclaringType.Name -eq 'AddDefaultModelToUnitActionConfigSimulationData'}) -or
    !($seat | Where-Object {$_.Operand.Name -eq 'SetUpgradeOptionStatus'})){throw "Missing +2 squad upgrades or per-seat options"}
 Write-Output "PASS $file $($assembly.Name.Version) queue, layer, exit template, two +2 upgrades, no trial or manual production hooks."
}finally{$assembly.Dispose()}
if($Installed){
 $release=Join-Path $src '..\dist\BepInEx\plugins\Tankbustas'
 foreach($leaf in 'Tankbustas.dll','Boy.mesh','Boy.tex','portrait.png','bust.png'){
  if((Get-FileHash -LiteralPath (Join-Path $plug $leaf)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $release $leaf)).Hash){throw $leaf}
 }
 if((Test-Path -LiteralPath (Join-Path $plug 'trial.once')) -or (Test-Path -LiteralPath (Join-Path $plug 'trial.done'))){throw "Trial marker"}
 Write-Output "PASS installed files match release"
}
