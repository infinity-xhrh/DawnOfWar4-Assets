param([string]$BepInEx='',[string]$ReleaseDir='',[switch]$RequirePhantom,[switch]$RequireDread,[switch]$RequirePaladin,[switch]$RequireSolaria)
$ErrorActionPreference='Stop'
$base=Split-Path -Parent $PSScriptRoot
$bep=if($BepInEx){$BepInEx}else{Join-Path $base '..\DawnOfWar4\BepInEx'}
$release=if($ReleaseDir){$ReleaseDir}elseif(Test-Path -LiteralPath (Join-Path $base 'release\KillaKans')){Join-Path $base 'release\KillaKans'}else{Join-Path $base '..\dist\BepInEx\plugins\KillaKans'}
Add-Type -Path (Join-Path $bep 'core\Mono.Cecil.dll')
$vehicles=@('UnitFoundry','MekGunz','KillaKans')
$optional=[ordered]@{PhantomTitan=$RequirePhantom;MadDread=$RequireDread;ImperialPaladin=$RequirePaladin;Solaria=$RequireSolaria}
foreach($id in $optional.Keys){
    if($optional[$id] -or (Test-Path -LiteralPath (Join-Path $bep "plugins\$id\$id.dll"))){$vehicles+=$id}
}
foreach($id in $vehicles){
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
        if($id -in 'KillaKans','PhantomTitan','MadDread','ImperialPaladin','Solaria'){
            $load=$module.GetType("$id.Garage").Methods | Where-Object Name -eq 'Load'
            if(!($load.Body.Instructions | Where-Object { $_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'HullSurface' })) {throw 'Seal not called'}
            if($module.GetMemberReferences() | Where-Object {$_.Name -in 'SpawnUnit','StartSinglePlayerGameAsync','CaptureScreenshot'}) {throw 'Unexpected test references'}
        }
        if($id -in 'PhantomTitan','MadDread','ImperialPaladin','Solaria'){
            $layers=($module.GetType("$id.HullSurface").Methods | Where-Object Name -eq 'VehicleLayers').Body.Instructions
            $values=@($layers | Where-Object { $_.OpCode.Name -eq 'ldc.i4' } | ForEach-Object Operand)
            $ctor=($module.GetType("$id.Walker").Methods | Where-Object Name -eq '.ctor').Body.Instructions
            $filter=($module.GetType("$id.HullSurface").Methods | Where-Object Name -eq 'Filter').Body.Instructions.OpCode.Name
            if(128 -notin $values -or 3136 -notin $values -or
               (($filter -join ' ') -notmatch 'or ldarg.2 not and') -or
               !($ctor | Where-Object { $_.Operand.Name -eq 'VehicleLayers' }) -or
               !($ctor | Where-Object { $_.Operand.Name -eq 'set_renderingLayerMask' })){throw "$id vehicle layers failed"}
            if($module.GetType("$id.Trial") -or ($module.GetMemberReferences() | Where-Object {$_.Name -in 'SetResource','ProduceUnit','Quit','SetupGame','SetZoomRaw'})){throw "$id trial found"}
            if($id -in 'ImperialPaladin','Solaria'){
                if($id -eq 'Solaria'){
                    $calls=@($load.Body.Instructions|Where-Object { $_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'HullSurface' })
                    if($calls.Count -lt 2){throw 'Solaria normal and overheated materials must both be sealed'}
                    $fx=($module.GetType('Solaria.FireEffects').Methods|Where-Object Name -eq '.ctor').Body.Instructions
                    foreach($method in 'Seal','VehicleLayers','set_renderingLayerMask'){
                        if(!($fx|Where-Object { $_.Operand.Name -eq $method })){throw "Solaria effects missing $method"}
                    }
                }
                $prior=@($all | Where-Object Offset -lt $validate[0].Offset)
                foreach($k in '_ZWrite','_SupportDecals','_SurfaceType'){
                    $setter=@($prior|Where-Object Operand -eq $k)
                    $expected=if($k -eq '_ZWrite'){1}else{0}
                    if($setter.Count -ne 1 -or $setter[0].Next.OpCode.Name -ne 'ldc.r4' -or
                       $setter[0].Next.Operand -ne $expected){throw "$id incorrect material value for $k"}
                }
                if(!($all|Where-Object { $_.Operand -eq '_DISABLE_DECALS' -and $_.Next.Operand.Name -eq 'EnableKeyword' })){
                    throw "$id missing _DISABLE_DECALS"
                }
                foreach($pass in 'MotionVectors','DepthOnly','GBuffer'){
                    if(!($all | Where-Object { $_.Operand -eq $pass -and $_.Next.OpCode.Name -eq 'ldc.i4.1' -and
                                                $_.Next.Next.Operand.Name -eq 'SetShaderPassEnabled' })){
                        throw "$id disabled $pass"
                    }
                }
            }
            if($id -eq 'MadDread'){
                $calls=@($load.Body.Instructions | Where-Object { $_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'HullSurface' })
                if($calls.Count -lt 4){throw 'Mad Dread surface variants missing'}
                $markers=$module.GetType("$id.Markers")
                $driver=($markers.Methods | Where-Object Name -eq 'SetDriver').Body.Instructions
                $spawn=($markers.Methods | Where-Object Name -eq 'Spawn').Body.Instructions
                if(!($driver | Where-Object {$_.Operand.Name -eq 'VehicleLayers'}) -or
                   !($spawn | Where-Object {$_.Operand.Name -eq 'set_renderingLayerMask'})){throw 'Dread marker layers failed'}
            }
        }
        Write-Output "PASS $id $($assembly.Name.Version) validates HDRP, sets 2225 and verifies readback"
    } finally { $assembly.Dispose() }
}
foreach($id in (@('KillaKans')+@($optional.Keys))){
    if($id -notin $vehicles){continue}
    $dest=Join-Path $bep "plugins\$id"
    $ref=if($id -eq 'KillaKans'){$release}else{Join-Path $base "..\..\$id\dist\BepInEx\plugins\$id"}
    if(!(Test-Path -LiteralPath (Join-Path $ref "$id.dll") -PathType Leaf)){throw "Missing release DLL in $ref"}
    foreach($item in Get-ChildItem -LiteralPath $ref -File){
        if((Get-FileHash -LiteralPath (Join-Path $dest $item.Name)).Hash -ne (Get-FileHash -LiteralPath $item.FullName).Hash){throw "$id $($item.Name)"}
    }
}
Write-Output 'PASS installed files match the release package'
