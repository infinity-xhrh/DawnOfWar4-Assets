param([Parameter(Mandatory=$true)][string]$Game)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$src=Get-Content -LiteralPath "$project\Policy.cs" -Raw
$reference=Get-Content -LiteralPath "$project\..\..\FriendsUnits\src\CoopGateCompat\Policy.cs" -Raw
# Exercise the real capture/prepare/cleanup methods with in-memory lobby and slot data.
$plugin=Get-Content -LiteralPath "$project\Plugin.cs" -Raw
$first=$plugin.IndexOf('static bool Friends(',[StringComparison]::Ordinal)
$last=$plugin.IndexOf('public override void Load(',[StringComparison]::Ordinal)
if($first -lt 0 -or $last -le $first){throw 'Review the Solaria launch hooks'}
$setup=$plugin.Substring($first,$last-$first)
$test=@"
using System;
using System.Linq;
using System.Collections.Generic;
namespace SolariaGateTest {
using Policy=Walker;
$($src.Replace('namespace Solaria;','').Replace('static class Policy','static class Walker'))
$($reference.Replace('namespace CoopGateCompat;','').Replace('static class Policy','static class Gate'))
public static class Runner {
 enum GameSetupType{Multiplayer,Matchmaking}
 enum LobbyVisibility{Private,Public}
 enum LobbyType{Multiplayer,Matchmaking}
 enum Faction{SpaceMarine,Ork}
 class ScenarioConfig{public string Identifier;public int ScenarioType;}
 class BattlefieldConfig{public string Identifier;}
 class Settings{public LobbyType Type;public LobbyVisibility Visibility;}
 class Room{public Settings Settings=new();}
 class Manager{public Room Lobby=new();}
 class GameSetupConfig{
    public Manager KaosManager=new();
    public GameSetupType SetupType;
    public ScenarioConfig Scenario;
    public bool IsRankedGame,IsMultiplayer=true;
 }
 class GameSetupService{public GameSetupConfig CurrentSetup;}
 record Slot(int BattleSlotId,Faction ChosenFaction);
 record BattleSetup(int ScenarioModes,params Slot[] Slots);
 static GameSetupService service=new();
 static class ServiceLocator{internal static T GetService<T>()=>(T)(object)service;}
 static class Msg{
    public static void LogWarning(Exception ex)=>throw ex;
    public static void LogError(Exception ex)=>throw ex;
 }
 static void Info(object msg){}
 static class Factory{
    public static int[] Seats;
    public static void Start(int[] seats){if(Seats!=null)throw new Exception("double registration");Seats=seats;}
    public static void Stop(){Seats=null;}
 }
 static string starting;
$setup
 public static int Check(string name,int capability) {
   int tests=0;
   Action<bool> require=ok=>{tests++;if(!ok)throw new Exception(name+" assertion "+tests);};
   require(Walker.Allowed(name,name,9,false));
   require(Walker.Lobby(name,capability,true,false,true));
   require(Walker.Allowed(name,name,10,true,name));
   require(!Walker.Allowed(name,name,10,true,null));
   require(!Walker.Allowed(name,name,11,false,null));
   require(!Walker.Allowed(name,name,10,true,"unrelated"));
   require(!Walker.Allowed(name,"unrelated",9,false));
   require(!Walker.Lobby(name,capability,true,true,true));
   require(!Walker.Lobby(name,capability,true,false,false));
   require(!Walker.Lobby(name,9,false,false,false));
   foreach(string missing in new[]{null,"","   "}) {
      require(!Walker.Allowed(missing,missing,9,false));
      require(!Walker.Allowed(missing,missing,10,true,missing));
      require(!Walker.Lobby(missing,capability,true,false,true));
   }
   foreach(int m in Enumerable.Range(0,32))
    foreach(bool a in new[]{false,true})
    foreach(bool b in new[]{false,true})
    foreach(bool c in new[]{false,true}){
     require(Walker.Lobby(name,m,a,b,c)==Gate.Lobby(name,m,a,b,c));
     string confirmation=b?name:null;
     string scene=c?name:"other";
     require(Walker.Allowed(name,scene,m,a,confirmation)==Gate.Allowed(name,scene,m,a,confirmation));
    }
   var sceneConfig=new ScenarioConfig{Identifier=name,ScenarioType=capability};
   var field=new BattlefieldConfig{Identifier=name};
   var setup=service.CurrentSetup=new GameSetupConfig{Scenario=sceneConfig};
   var room=setup.KaosManager.Lobby.Settings;
   var multi=new BattleSetup(10,new Slot(7,Faction.SpaceMarine),new Slot(1,Faction.Ork),
                                new Slot(3,Faction.SpaceMarine),new Slot(7,Faction.SpaceMarine));
   foreach(bool ranked in new[]{false,true})
   foreach(bool matchmaking in new[]{false,true})
   foreach(bool otherType in new[]{false,true})
   foreach(bool publicRoom in new[]{false,true}){
      setup.IsRankedGame=ranked;
      setup.SetupType=matchmaking?GameSetupType.Matchmaking:GameSetupType.Multiplayer;
      room.Type=otherType?LobbyType.Matchmaking:LobbyType.Multiplayer;
      room.Visibility=publicRoom?LobbyVisibility.Public:LobbyVisibility.Private;
      bool allow=!ranked&&!matchmaking&&!otherType&&!publicRoom;
      Capture(service);
      require(starting==(allow?name:null));
      Prepare(sceneConfig,field,multi,true,false);
      require(allow?Factory.Seats.SequenceEqual(new[]{3,7}):Factory.Seats==null);
      require(starting==null);
   }
   service.CurrentSetup=new GameSetupConfig{Scenario=sceneConfig};
   Capture(service);
   service.CurrentSetup=null;
   Prepare(sceneConfig,field,multi,true,false);
   require(Factory.Seats.SequenceEqual(new[]{3,7}));
   Prepare(sceneConfig,field,multi,true,false);
   require(Factory.Seats==null);
   service.CurrentSetup=new GameSetupConfig{Scenario=sceneConfig};
   Capture(service);
   service.CurrentSetup.KaosManager.Lobby.Settings.Visibility=LobbyVisibility.Public;
   Prepare(sceneConfig,field,multi,true,false);
   require(Factory.Seats==null);
   service.CurrentSetup=new GameSetupConfig{Scenario=sceneConfig};
   Capture(service);
   Prepare(sceneConfig,field,multi,true,true);
   require(Factory.Seats==null);
   Prepare(sceneConfig,field,new BattleSetup(9,new Slot(5,Faction.SpaceMarine)),false,false);
   require(Factory.Seats.SequenceEqual(new[]{5}));
   Prepare(sceneConfig,field,new BattleSetup(9,new Slot(5,Faction.Ork)),false,false);
   require(Factory.Seats==null);
   Capture(service);
   End();End();
   require(starting==null&&Factory.Seats==null);
   return tests;
 }
}
}
"@
Add-Type -TypeDefinition $test
$suite=Get-Content -LiteralPath "$project\..\..\FriendsUnits\dist\checks.json" -Raw -Encoding UTF8|ConvertFrom-Json
$game=(Get-Item -LiteralPath $Game).FullName
$total=[SolariaGateTest.Runner]::Check("DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01",11)
foreach($map in $suite.maps){
 foreach($key in 'scenario','battlefield','battleplan'){
  $match=@((@($map.files)+@($map.output))|Where-Object {($_.path -replace '\\','/').EndsWith("/$key.json")})
  if($match.Count -ne 1){throw "No $key for $($map.id)"}
  $json=Get-Content -LiteralPath (Join-Path $game $match[0].path) -Raw -Encoding UTF8|ConvertFrom-Json
  if($json.Identifier -cne $map.id){throw $map.id}
  if($key -eq 'scenario'){$cap=$json.ScenarioType}
 }
 $total+=[SolariaGateTest.Runner]::Check($map.id,$cap)
}
"PASS $total offline assertions on 1 vanilla + $($suite.maps.Count) custom maps. Policy parity with CoopGateCompat, private lobby capture, sorted Space Marine seats, cleanup and consecutive starts. No network connections."
