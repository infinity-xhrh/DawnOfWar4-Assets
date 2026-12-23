param([string]$BepInEx='',[string]$ReleaseDir='')
$ErrorActionPreference='Stop'
$base=Split-Path -Parent $PSScriptRoot
$bep=if($BepInEx){$BepInEx}else{Join-Path $base '..\DawnOfWar4\BepInEx'}
$release=if($ReleaseDir){$ReleaseDir}elseif(Test-Path -LiteralPath (Join-Path $base 'release\KillaKans')){Join-Path $base 'release\KillaKans'}else{Join-Path $base '..\dist\BepInEx\plugins\KillaKans'}
Add-Type -Path (Join-Path $bep 'core\Mono.Cecil.dll')
foreach($id in 'UnitFoundry','MekGunz','KillaKans'){
    $file=Join-Path $bep "plugins\$id\$id.dll"
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($file)
    try {
        $module=$assembly.MainModule
        $seal=$module.GetType("$id.HullSurface").Methods | Where-Object Name -eq 'Seal'
        $all=@($seal.Body.Instructions)
        $validate=@($all | Where-Object { $_.Operand.Name -eq 'ValidateMaterial' })
        $set=@($all | Where-Object { $_.Operand.Name -eq 'set_renderQueue' })
        $get=@($all | Where-Object { $_.Operand.Name -eq 'get_renderQueue' })
        if($validate.Count -ne 1 -or $set.Count -ne 1 -or $get.Count -ne 1 -or
           $set[0].Offset -le $validate[0].Offset -or $set[0].Previous.Operand -ne 2225 -or
           $get[0].Offset -le $set[0].Offset) {throw "Queue order failed in $id"}
        if($id -eq 'KillaKans'){
            $load=$module.GetType('KillaKans.Garage').Methods | Where-Object Name -eq 'Load'
            if(!($load.Body.Instructions | Where-Object { $_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'HullSurface' })) {throw 'Seal not called'}
            if($module.GetMemberReferences() | Where-Object {$_.Name -in 'SpawnUnit','StartSinglePlayerGameAsync','CaptureScreenshot'}) {throw 'Unexpected test references'}
        }
        Write-Output "PASS $id $($assembly.Name.Version) validates HDRP, sets 2225 and verifies readback"
    } finally { $assembly.Dispose() }
}
$dest=Join-Path $bep 'plugins\KillaKans'
foreach($item in Get-ChildItem -LiteralPath $release -File){
    if((Get-FileHash -LiteralPath (Join-Path $dest $item.Name)).Hash -ne (Get-FileHash -LiteralPath $item.FullName).Hash){throw $item.Name}
}
Write-Output 'PASS installed files match the release package'
