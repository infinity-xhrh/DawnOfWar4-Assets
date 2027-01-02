param([switch]$RequirePaladin,[switch]$RequireSolaria,[switch]$RequireGreatUncleanOne,
      [string]$StreamProfile,[string]$WraithKnight,[string]$FriendsManifest)
$ErrorActionPreference='Stop'
$base=Split-Path -Parent $PSScriptRoot
if(!$StreamProfile -or !$FriendsManifest){throw 'Provide -StreamProfile <BepInEx> and -FriendsManifest <manifest.json>'}
$bep=(Get-Item -LiteralPath $StreamProfile).FullName
Add-Type -Path (Join-Path $bep 'core\Mono.Cecil.dll')
$streaming=[bool]$StreamProfile
if($streaming){$bep=(Get-Item -LiteralPath $StreamProfile).FullName}
$paladin=Join-Path $base '..\ImperialPaladin\release\BepInEx\plugins\ImperialPaladin'
$vehicles=@('UnitFoundry','MekGunz','KillaKans','PhantomTitan','MadDread')
if($FriendsManifest){
    if(!$streaming){throw 'Specify the BepInEx folder with -StreamProfile'}
    $kit=Get-Content -LiteralPath $FriendsManifest -Raw -Encoding UTF8 | ConvertFrom-Json
    if($kit.versions.WraithKnight -ne '0.5.1' -or $kit.versions.PhantomTitan -or
       $kit.maps.Count -ne 12 -or (Test-Path -LiteralPath "$bep\plugins\PhantomTitan")){
        throw 'Expected the standalone Luoyu roster'
    }
    $WraithKnight=Join-Path $bep 'plugins\WraithKnight\WraithKnight.dll'
    $vehicles=@($vehicles | Where-Object {$_ -ne 'PhantomTitan'})
}
if($RequirePaladin -or (Test-Path -LiteralPath "$paladin\ImperialPaladin.dll") -or
   (Test-Path -LiteralPath "$bep\plugins\ImperialPaladin\ImperialPaladin.dll")){$vehicles+='ImperialPaladin'}
$solaria=Join-Path $base '..\Solaria\release\BepInEx\plugins\Solaria'
if($RequireSolaria -or (Test-Path -LiteralPath "$bep\plugins\Solaria\Solaria.dll")){$vehicles+='Solaria'}
$guo=Join-Path $base '..\GreatUncleanOne\release\BepInEx\plugins\GreatUncleanOne'
if($RequireGreatUncleanOne -or (Test-Path -LiteralPath "$bep\plugins\GreatUncleanOne\GreatUncleanOne.dll")){$vehicles+='GreatUncleanOne'}
if(Test-Path -LiteralPath "$bep\plugins\Bloodthirster\Bloodthirster.dll"){$vehicles+='Bloodthirster'}
if($streaming){
    $vehicles+='Solemnace','PlagueMarines','Kommandos','Tankbustas'
    if($WraithKnight){$vehicles+='WraithKnight'}
}
$actors=@{UnitFoundry='Rig';MekGunz='Cart';KillaKans='Kan';Solemnace='Effigy';PlagueMarines='Marine';Kommandos='Ork';Tankbustas='Ork'}
foreach($id in $vehicles){
    $dll=if($id -eq 'Solemnace'){'Trazyn'}else{$id}
    $file=if($id -eq 'WraithKnight'){$WraithKnight}else{Join-Path $bep "plugins\$id\$dll.dll"}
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
        if($streaming){
            $loader=if($id -eq 'UnitFoundry'){'Armour'}elseif($id -eq 'Solemnace'){'Art'}else{'Garage'}
            $methods=($module.GetType("$id.$loader").Methods | Where-Object HasBody).Body.Instructions
            $direct=@($methods | Where-Object {$_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'HullSurface'})
            if($direct.Count -lt 1){throw "$id cannot reach HullSurface.Seal"}
            if($id -in 'ImperialPaladin','Solaria'){
                $load=$module.GetType("$id.Garage").Methods | Where-Object Name -eq 'ImageStep'
                $calls=@($load.Body.Instructions|Where-Object {$_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'HullSurface'})
                if($calls.Count -lt 1){throw "$id missing RC2 texture sealing"}
            }elseif($id -eq 'WraithKnight'){
                if(!($methods|Where-Object {$_.Operand.Name -eq 'Validate' -and $_.Operand.DeclaringType.Name -eq 'Garage'})){throw 'WK surface not applied'}
            }else{
                if(!($direct|Where-Object {$_.OpCode.Name -eq 'ldftn'})){throw "$id lost surface delegate"}
                $invoke=($module.GetType('UnitStreaming.ArtSet').Methods | Where-Object Name -eq 'Seal').Body.Instructions
                $quality=($module.GetType('UnitStreaming.Upload').Methods | Where-Object Name -eq 'RefreshQuality').Body.Instructions
                if(!($invoke|Where-Object {$_.Operand.Name -eq 'Invoke'}) -or !($quality|Where-Object {$_.Operand.Name -eq 'Invoke'})){throw "$id surface or quality callback absent"}
                $variants=@($methods|Where-Object {$_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'ArtSet'})
                if($id -eq 'UnitFoundry' -and $FriendsManifest){
                    # Mork III uses ArtSet.Seal for brass, charge and both paint paths.
                    $install=($module.GetType('UnitFoundry.Armour').Methods | Where-Object Name -eq 'Install').Body.Instructions
                    $seals=@($install | Where-Object {$_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'ArtSet'})
                    if($seals.Count -ne 4 -or $variants.Count -ne 4){throw 'Missing Mork III finish'}
                }elseif($id -eq 'UnitFoundry'){
                    if(@($direct|Where-Object {$_.OpCode.Name -eq 'call'}).Count -ne 3){throw "$id paint/energy/optic missing"}
                }elseif(!$variants.Count -or ($id -eq 'Solemnace' -and $variants.Count -lt 2)){throw "$id missing surface variant"}
            }
            if($module.GetMemberReferences()|Where-Object {$_.Name -in 'SpawnUnit','StartSinglePlayerGameAsync','CaptureScreenshot'}){throw "$id contains test references"}
        }elseif($id -in 'KillaKans','PhantomTitan' ,'MadDread','ImperialPaladin','Solaria','GreatUncleanOne','Bloodthirster'){
            $load=$module.GetType("$id.Garage").Methods | Where-Object Name -eq 'Load'
            if(!($load.Body.Instructions | Where-Object { $_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'HullSurface' })) {throw 'Seal not called'}
            if($module.GetMemberReferences() | Where-Object {$_.Name -in 'SpawnUnit','StartSinglePlayerGameAsync','CaptureScreenshot'}) {throw 'Unexpected test references'}
        }
        if($streaming -or $id -in 'PhantomTitan','MadDread','ImperialPaladin','Solaria','GreatUncleanOne','Bloodthirster'){
            $layers=($module.GetType("$id.HullSurface").Methods | Where-Object Name -eq 'VehicleLayers').Body.Instructions
            $values=@($layers | Where-Object { $_.OpCode.Name -eq 'ldc.i4' } | ForEach-Object Operand)
            $actor=if($actors[$id]){$actors[$id]}else{'Walker'}
            $ctor=($module.GetType("$id.$actor").Methods | Where-Object Name -eq '.ctor').Body.Instructions
            if($id -eq 'KillaKans'){
                $link=$module.GetType("KillaKans.Kan").Methods | Where-Object Name -like '<.ctor>g__Link*'
                if(!$link -or !($ctor|Where-Object {$_.Operand.Name -eq $link.Name})){throw 'Killa Kans missing Link'}
                $ctor=@($ctor)+@($link.Body.Instructions)
            }
            $filter=($module.GetType("$id.HullSurface").Methods | Where-Object Name -eq 'Filter').Body.Instructions.OpCode.Name
            if(128 -notin $values -or 3136 -notin $values -or
               (($filter -join ' ') -notmatch 'or ldarg.2 not and') -or
               !($ctor | Where-Object { $_.Operand.Name -eq 'VehicleLayers' }) -or
               !($ctor | Where-Object { $_.Operand.Name -eq 'set_renderingLayerMask' })){throw "$id vehicle layers failed"}
            # UnitFoundry's original WorkshopMenu relays the player's click to this native command.
            $commands=@($module.GetMemberReferences() | Where-Object Name -eq 'ProduceUnit')
            $workshop=$id -eq 'UnitFoundry' -and $commands.Count -eq 1 -and $commands[0].DeclaringType.Name -eq 'ProductionModuleViewModel'
            if(($commands.Count -and !$workshop) -or $module.GetType("$id.Trial") -or ($module.GetMemberReferences() | Where-Object {$_.Name -in 'SetResource','Quit','SetupGame','SetZoomRaw'})){throw "$id trial found"}
            if($id -eq 'GreatUncleanOne'){
                $fx=($module.GetType('GreatUncleanOne.Miasma').Methods | Where-Object Name -eq '.ctor').Body.Instructions
                foreach($method in 'Seal','VehicleLayers','set_renderingLayerMask'){
                    if(!($fx | Where-Object { $_.Operand.Name -eq $method })){throw "Great Unclean One effects missing $method"}
                }
            }
            if($id -eq 'Bloodthirster'){
                $fx=($module.GetType('Bloodthirster.Inferno').Methods | Where-Object Name -eq '.ctor').Body.Instructions
                foreach($method in 'Seal','VehicleLayers','set_renderingLayerMask'){
                    if(!($fx | Where-Object { $_.Operand.Name -eq $method })){throw "Bloodthirster effects missing $method"}
                }
                $pairs=@('Inferno Frame')
                if(!$streaming){$pairs+='Garage RefreshQuality'}
                foreach($pair in $pairs){
                    $type,$method=$pair -split ' '
                    $refresh=($module.GetType("$id.$type").Methods | Where-Object Name -eq $method).Body.Instructions
                    if(!($refresh | Where-Object { $_.Operand.Name -eq 'Seal' })){throw "$id material reload missing in $pair"}
                }
            }
            if($streaming -or $id -in 'ImperialPaladin','Solaria','GreatUncleanOne','Bloodthirster'){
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
                $calls=if($streaming){$variants}else{@($load.Body.Instructions | Where-Object { $_.Operand.Name -eq 'Seal' -and $_.Operand.DeclaringType.Name -eq 'HullSurface' })}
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
if($FriendsManifest){
    $files=@($kit.files.PSObject.Properties | Where-Object Name -like 'BepInEx/plugins/*')
    if($files.Count -ne 231 -or $kit.pluginFiles -ne $files.Count){throw 'Unexpected Friends profile'}
    foreach($entry in $files){
        $relative=$entry.Name.Substring('BepInEx/'.Length)
        if($relative.Contains('..') -or (Get-FileHash -LiteralPath (Join-Path $bep $relative)).Hash -ne $entry.Value){
            throw "Friends file mismatch $relative"
        }
    }
    Write-Output "PASS $($vehicles.Count) vehicle modules and $($files.Count) packaged files"
    return
}
if($streaming){
    $root=(Get-Item "$base\..").FullName
    $lock=Get-Content "$root\UnitStreaming\Checks\baseline.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach($unit in $lock.PSObject.Properties){
        $folder=$unit.Name;$project=$unit.Value.proj
        if($project -eq 'KhorneUnits'){continue}
        foreach($item in $unit.Value.files.PSObject.Properties){
            $digest=$item.Value
            if($item.Name -eq "$project.dll"){
                $digest=(Get-FileHash -LiteralPath "$root\_work\streaming-1231\artifacts\bin\$project\release\$project.dll").Hash
            }
            if((Get-FileHash -LiteralPath "$bep\plugins\$folder\$($item.Name)").Hash -ne $digest){throw "$folder $($item.Name) digest mismatch"}
        }
    }
    Write-Output 'PASS stream profile matches the isolated Release build and original resources'
    return
}
$dest=Join-Path $bep 'plugins\KillaKans'
foreach($item in Get-ChildItem -LiteralPath (Join-Path $base 'release\KillaKans') -File){
    if((Get-FileHash -LiteralPath (Join-Path $dest $item.Name)).Hash -ne (Get-FileHash -LiteralPath $item.FullName).Hash){throw $item.Name}
}
$titan=Join-Path $base '..\PhantomTitan\release\BepInEx\plugins\PhantomTitan'
foreach($leaf in 'PhantomTitan.dll','Phantom.mesh','Phantom.tex','portrait.png','bust.png'){
    if((Get-FileHash -LiteralPath (Join-Path $bep "plugins\PhantomTitan\$leaf")).Hash -ne (Get-FileHash -LiteralPath (Join-Path $titan $leaf)).Hash){throw $leaf}
}
$mad=Join-Path $base '..\MadDread\release\BepInEx\plugins\MadDread'
foreach($leaf in 'MadDread.dll','Dread.mesh','Dread.tex','portrait.png','bust.png'){
    if((Get-FileHash -LiteralPath (Join-Path $bep "plugins\MadDread\$leaf")).Hash -ne (Get-FileHash -LiteralPath (Join-Path $mad $leaf)).Hash){throw $leaf}
}
if('ImperialPaladin' -in $vehicles){
    $manifest=Get-Content -LiteralPath "$base\..\ImperialPaladin\release\ImperialPaladin-files.json" -Encoding UTF8 -Raw | ConvertFrom-Json
    foreach($leaf in $manifest.payload){
        $active=(Get-FileHash -LiteralPath (Join-Path $bep "plugins\ImperialPaladin\$leaf")).Hash
        $staged=(Get-FileHash -LiteralPath (Join-Path $paladin $leaf)).Hash
        $listed=($manifest.required | Where-Object path -eq "BepInEx\plugins\ImperialPaladin\$leaf").sha256
        if($active -ne $staged -or $active -ne $listed){throw "ImperialPaladin package mismatch $leaf"}
    }
}
if('Solaria' -in $vehicles){
    $manifest=Get-Content -LiteralPath "$base\..\Solaria\release\Solaria-files.json" -Encoding UTF8 -Raw | ConvertFrom-Json
    foreach($leaf in $manifest.payload){
        $active=(Get-FileHash -LiteralPath (Join-Path $bep "plugins\Solaria\$leaf")).Hash
        $staged=(Get-FileHash -LiteralPath (Join-Path $solaria $leaf)).Hash
        $listed=($manifest.required | Where-Object { ($_.path -replace '/','\') -eq "BepInEx\plugins\Solaria\$leaf" }).sha256
        if($active -ne $staged -or $active -ne $listed){throw "Solaria package mismatch $leaf"}
    }
}
if('GreatUncleanOne' -in $vehicles){
    $manifest=Get-Content -LiteralPath "$base\..\GreatUncleanOne\release\GreatUncleanOne-files.json" -Encoding UTF8 -Raw | ConvertFrom-Json
    if($manifest.payload.Count -ne 8){throw 'Great Unclean One file list missing'}
    foreach($leaf in $manifest.payload){
        $active=(Get-FileHash -LiteralPath "$bep\plugins\GreatUncleanOne\$leaf").Hash
        $staged=(Get-FileHash -LiteralPath "$guo\$leaf").Hash
        $listed=($manifest.required | Where-Object { ($_.path -replace '/','\') -eq "BepInEx\plugins\GreatUncleanOne\$leaf" }).sha256
        if($active -ne $staged -or $active -ne $listed){throw "Great Unclean One package mismatch $leaf"}
    }
}
Write-Output 'PASS installed files match the release package'
