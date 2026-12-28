param([Parameter(Mandatory=$true)][string]$Game)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$src=Get-Content -LiteralPath "$project\Policy.cs" -Raw
$reference=Get-Content -LiteralPath "$project\..\..\FriendsUnits\src\CoopGateCompat\Policy.cs" -Raw
$test=@"
using System;
using System.Linq;
namespace GateTest {
$($src.Replace('namespace PhantomTitan;','').Replace('static class Policy','static class Titan'))
$($reference.Replace('namespace CoopGateCompat;','').Replace('static class Policy','static class Gate'))
public static class Runner {
 public static int Check(string name,int capability) {
   int tests=0;
   Action<bool> require=ok=>{tests++;if(!ok)throw new Exception(name+" assertion "+tests);};
   require(Titan.Allowed(name,name,9,false));
   require(Titan.Lobby(name,capability,true,false,true));
   require(Titan.Allowed(name,name,10,true,name));
   require(!Titan.Allowed(name,name,10,true,null));
   require(!Titan.Allowed(name,name,11,false,null));
   require(!Titan.Allowed(name,name,10,true,"unrelated"));
   require(!Titan.Allowed(name,"unrelated",9,false));
   require(!Titan.Lobby(name,capability,true,true,true));
   require(!Titan.Lobby(name,capability,true,false,false));
   require(!Titan.Lobby(name,9,false,false,false));
   foreach(int m in Enumerable.Range(0,32))
    foreach(bool a in new[]{false,true})
    foreach(bool b in new[]{false,true})
    foreach(bool c in new[]{false,true}){
     require(Titan.Lobby(name,m,a,b,c)==Gate.Lobby(name,m,a,b,c));
     string confirmation=b?name:null;
     string scene=c?name:"other";
     require(Titan.Allowed(name,scene,m,a,confirmation)==Gate.Allowed(name,scene,m,a,confirmation));
    }
   return tests;
 }
}
}
"@
Add-Type -TypeDefinition $test
$suite=Get-Content -LiteralPath "$project\..\dist\Phantom-files.json" -Raw -Encoding UTF8|ConvertFrom-Json
$game=(Get-Item -LiteralPath $Game).FullName
$total=[GateTest.Runner]::Check("DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01",11)
foreach($map in $suite.maps){
 foreach($key in 'scenario','battlefield','battleplan'){
  $match=@($map.files|Where-Object {($_.path -replace '\\','/').EndsWith("/$key.json")})
  if($match.Count -ne 1){throw "No $key for $($map.id)"}
  $json=Get-Content -LiteralPath (Join-Path $game $match[0].path) -Raw -Encoding UTF8|ConvertFrom-Json
  if($json.Identifier -cne $map.id){throw $map.id}
  if($key -eq 'scenario'){$cap=$json.ScenarioType}
 }
 $total+=[GateTest.Runner]::Check($map.id,$cap)
}
"PASS $total offline checks on 1 vanilla + $($suite.maps.Count) custom map IDs against CoopGateCompat. No network connections."
