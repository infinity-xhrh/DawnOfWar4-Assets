# Read-only metadata checks. No plugin or game binary is executed.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Core,
      [Parameter(Mandatory)][string]$Interop,
      [Parameter(Mandatory)][string]$Built,
      [string]$CoreRuntime,
      [string]$TrinitySource)
$ErrorActionPreference='Stop'
Add-Type -LiteralPath (Join-Path $Core 'Mono.Cecil.dll')
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
foreach($dir in @($Built,$Interop,$Core,$CoreRuntime)){
    if($dir){$resolver.AddSearchDirectory((Get-Item -LiteralPath $dir).FullName)}
}
$settings=[Mono.Cecil.ReaderParameters]::new()
$settings.AssemblyResolver=$resolver
function Read-CandidateAssembly([string]$Path){
    return [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Get-Item -LiteralPath $Path).FullName,$settings)
}
function Get-CandidateTypes($Type){
    $Type
    foreach($child in $Type.NestedTypes){Get-CandidateTypes $child}
}
$versions=@{
    HuaCoop='1.1.0';ImperialPaladin='1.1.1';Solaria='1.1.1';TrinityGuard='5.2.0'
    Kommandos='1.1.1';Tankbustas='1.2.1';MadDread='1.1.1'
}
$assemblyCount=0
$references=0
$patches=0
foreach($name in ($versions.Keys|Sort-Object)){
    $assembly=Read-CandidateAssembly (Join-Path $Built "$name.dll")
    try{
        if($assembly.Name.Name -cne $name -or $assembly.Name.Version.ToString(3) -ne $versions[$name]){throw "Unexpected version for $name"}
        foreach($member in $assembly.MainModule.GetMemberReferences()){
            if($member.DeclaringType.Scope.Name -match '^(mscorlib|System|netstandard|Microsoft)'){continue}
            $ref=$member.Resolve()
            if(!$ref){throw ("Cannot resolve "+$name+" "+$member.FullName)}
            $references++
        }
        $count=0
        foreach($top in $assembly.MainModule.Types){
            foreach($t in (Get-CandidateTypes $top)){
                foreach($attr in $t.CustomAttributes){
                    if($attr.AttributeType.FullName -eq 'BepInEx.BepInPlugin'){
                        if($attr.ConstructorArguments[2].Value -ne $versions[$name]){throw "$name BepInEx version"}
                        $count++
                    }
                    if($attr.AttributeType.FullName -ne 'HarmonyLib.HarmonyPatch' -or $attr.ConstructorArguments.Count -lt 2){continue}
                    $target=$attr.ConstructorArguments[0].Value
                    $method=$attr.ConstructorArguments[1].Value
                    if($method -isnot [string] -or $target -isnot [Mono.Cecil.TypeReference]){continue}
                    $decl=$target.Resolve()
                    while($decl -and $decl.Methods.Name -notcontains $method){
                        if(!$decl.BaseType){$decl=$null;break}
                        $decl=$decl.BaseType.Resolve()
                    }
                    if(!$decl){throw "Hook target missing for $name $target $method"}
                    $patches++
                }
            }
        }
        if($count -ne 1){throw "Expected a single plugin attribute in $name"}
        if($name -eq 'TrinityGuard' -and $TrinitySource){
            $embedded=@{}
            foreach($line in (Get-Content -LiteralPath (Join-Path $TrinitySource 'TrinityGuard.rsp.in') -Encoding UTF8)){
                if($line -match '^-resource:"\{src\}/([^"]+)",(.+)$'){$embedded[$Matches[2]]=Join-Path $TrinitySource $Matches[1]}
            }
            if($assembly.MainModule.Resources.Count -ne 7 -or $embedded.Count -ne 7){throw 'Expected 7 embedded assets'}
            foreach($resource in $assembly.MainModule.Resources){
                $stream=$resource.GetResourceStream()
                try{
                    $got=(Get-FileHash -Algorithm SHA256 -InputStream $stream).Hash
                    $expect=(Get-FileHash -Algorithm SHA256 -LiteralPath $embedded[$resource.Name]).Hash
                    if($got -ne $expect){throw ("Changed resource "+$resource.Name)}
                }finally{$stream.Dispose()}
            }
        }
        Write-Output "OK $name $($versions[$name])"
        $assemblyCount++
    }finally{$assembly.Dispose()}
}
$glib=Read-CandidateAssembly (Join-Path $Interop 'KingArt.GameLib.Public.dll')
try{
    $game=$glib.MainModule.GetType('KingArt.GameLib.Game')
    $entry=@($game.Methods|Where-Object {$_.Name -eq 'SetupBattle'})
    if($entry.Count -ne 1 -or $entry[0].Parameters.Count -ne 9){throw 'Incorrect game setup signature'}
    if(($entry[0].Parameters|ForEach-Object {$_.ParameterType.Name}) -join ',' -ne 'MessageLog,ScenarioConfig,BattlefieldConfig,BattlePlanConfig,BattleSetup,Boolean,Boolean,Int32,Int32'){throw 'Unsupported battle parameters'}
    if($game.Methods.Name -notcontains 'OnAsyncErrorReceived'){throw 'Missing local error callback'}
}finally{$glib.Dispose()}
Write-Output "PASS $assemblyCount assemblies, $references external references, $patches declared patches"
