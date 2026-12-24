"""Run actual source sections with isolated slot, view and game setup doubles. No game launch."""
from pathlib import Path
import os, subprocess
here=Path(__file__).resolve().parent
root=here.parents[1]
test=here/'obj/Lobby'
test.mkdir(exist_ok=True,parents=True)
def src(rel):return (root/rel).read_text(encoding='utf-8-sig')
def part(s,start,end):
    i=s.index(start);return s[i:s.index(end,i)]
gate=src('_work/coopfix/source/CoopGateCompat/Plugin.cs')
hero=src('Trazyn/Hero.cs')
ui=src('Trazyn/Cabinet.cs')
kans=src('KillaKans/Plugin.cs')
(test/'NuGet.Config').write_text(src('KillaKans/NuGet.Config'))
(test/'Lobby.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net6.0</TargetFramework>
<CheckEolTargetFramework>false</CheckEolTargetFramework><ImplicitUsings>enable</ImplicitUsings>
<NuGetAudit>false</NuGetAudit></PropertyGroup></Project>''')
for n in ['Pair','Policy']:
    (test/(n+'.cs')).write_text(src('_work/coopfix/source/CoopGateCompat/'+n+'.cs'))
s=r'''
using CoopGateCompat;
using BattleSlotId=System.Int32;
using static Env;
enum GameSetupType{Skirmish,Multiplayer,Matchmaking}
enum LobbyType{Multiplayer,Matchmaking}
enum LobbyVisibility{Private,Public}
enum ScenarioModes{Singleplayer=1,Multiplayer=2,Skirmish=8}
enum Faction{Ork,Necron}
class Game{}
record ScenarioConfig(string Identifier){
 public int ScenarioType=11;
 public Dictionary<Faction,List<string>> FactionsAvailableHeroes=new(){{Faction.Necron,new(){Source,"hero2"}}};
}
record BattlefieldConfig(string Identifier);
record BattleSetup(int Pointer,ScenarioModes ScenarioModes,Slot[] Slots);
record Slot(int BattleSlotId,Faction ChosenFaction,List<string> ChosenHeroIdentifiers,int AIType=1);
class GameSetupService{public GameSetupConfig CurrentSetup;}
class ServiceLocator{
 public static GameSetupService instance=new();
 public static GameSetupService GetService<T>()=>instance;
}
class GameSetupConfig{
 public GameSetupType SetupType=GameSetupType.Multiplayer;
 public bool IsRankedGame=false;
 public bool IsMultiplayer=>SetupType!=GameSetupType.Skirmish;
 public ScenarioConfig Scenario=new("BarrenFrontline");
 public GameSetupConfig KaosManager=>this;
 public GameSetupConfig Lobby=>this;
 public GameSetupConfig Settings=>this;
 public LobbyType Type=LobbyType.Multiplayer;
 public LobbyVisibility Visibility=LobbyVisibility.Private;
}
class GameSetupSlot{
 public Slot BattleSetup=new(1,Faction.Necron,new(){Source});
 public bool IsOccupiedByLocalPlayer=true;
 public GameSetupService GameSetupService=ServiceLocator.instance;
 public void ChangeFactionHero(string id){
  BattleSetup.ChosenHeroIdentifiers.Clear();BattleSetup.ChosenHeroIdentifiers.Add(id);
 }
}
record PlayerSlotViewModel(GameSetupSlot AssignedSetupSlot);
record DropDownImageEntry(string Text,string TooltipTitle);
class HarmonyPatch:Attribute{public HarmonyPatch(Type t,string m){}}
class L{
 public void LogInfo(string s){}
 public void LogWarning(Exception e)=>throw e;
 public void LogError(object e)=>throw new Exception(e.ToString());
}
static class Env{
 public const string Source="unit_nec_chronomancuniq_default", Lord="unit_nec_trazyn_default";
 public static L log=new();
 public static void Info(string s){}
 public static bool PrivateRoom(GameSetupConfig config)=>Gate.Friends(config);
 public static bool Approved(BattleSetup setup)=>Gate.ThisBattle(setup);
}
class Mork{public static void Bind(){}public static void StartBattle(Game g){}public static void StopBattle(){}}
class Cart{public static void Bind(){}public static void StartBattle(){}public static void StopBattle(){}}
class Keys{public static int? local;}
class Portrait{public static void Bind(){}}
class Recruitment{public static void Install(){}}
class Relics{
 public static int[] selected;
 public static void SetSlots(List<int> s)=>selected=s.OrderBy(v=>v).ToArray();
}
class Gate{
''' +part(gate,'    static readonly Pair lifecycle','    public override void Load')+gate[gate.index('    static void Prepare('):]+r'''
class Vault {
 public static object hero=new();
 public static bool Make()=>true;
 static void Cleanup(){game=null;Relics.selected=Array.Empty<int>();}
 static Game game;
''' + part(hero,' internal static bool Local',' [HarmonyPatch(typeof(GameSetupService)')+part(hero,' static class Start {',' static void Cleanup()')+r'''
 public static void Begin(BattleSetup b,ScenarioConfig sc)=>Start.Prefix(new(),sc,b,true);
}
''' + part(ui,'[HarmonyPatch(typeof(PlayerSlotViewModel)','[HarmonyPatch(typeof(Updater)')+r'''
class Kans{
 public static int[] slots;
 static bool ready,failed=false;
 static void Stop(){slots=Array.Empty<int>();}
''' +part(kans,'  static void Prefix(BattleSetup __4,bool __5)','    if(unit==null)Define();')+r'''
    if(ready)throw new Exception();
   }catch{throw;}
 }
}
class Program{
 static void Check(bool b){if(!b)throw new Exception("Lobby assertion failed");}
 static void Main(){
  var service=ServiceLocator.instance;
  var config=service.CurrentSetup=new GameSetupConfig();
  var view=new PlayerSlotViewModel(new GameSetupSlot());
  var scene=config.Scenario;
  var ids=scene.FactionsAvailableHeroes[Faction.Necron];
  var slot=view.AssignedSetupSlot;
  List<string> state=null;
  Choices.Prefix(view,ref state);Check(ids.Count==3&&ids.Last()==Lord);Choices.Finalizer(state);
  Check(ids.Count==2);
  state=null;
  Check(!Pick.Prefix(view,new(Lord,""),ref state));
  Pick.Finalizer(state);
  Check(slot.BattleSetup.ChosenHeroIdentifiers.Single()==Lord && ids.Count==2);
  slot.IsOccupiedByLocalPlayer=false;
  Check(Choices.Visible(slot)&&!Choices.Eligible(slot));
  state=null;Check(!Pick.Prefix(view,new(Lord,""),ref state)&&state==null);
  config.Visibility=LobbyVisibility.Public;Check(Choices.Visible(slot));
  config.Visibility=LobbyVisibility.Private;Check(Choices.Visible(slot));
  config.IsRankedGame=true;Check(!Choices.Visible(slot));
  config.IsRankedGame=false;config.SetupType=GameSetupType.Matchmaking;Check(!Choices.Visible(slot));
  config.SetupType=GameSetupType.Multiplayer;
  config.Scenario=new("Highlands_PrismSite_Custom_Oath20");Check(Choices.Visible(slot));
  config.Scenario=new("Highlands_PrismSite_Custom_Trinity");Check(Choices.Visible(slot));
  config.Scenario=new("Highlands_PrismSite_Custom_PrimarchTrial");Check(Choices.Visible(slot));
  config.Scenario=new("BarrenFrontline");Check(Choices.Visible(slot));
  Slot[] all={slot.BattleSetup,new(2,Faction.Necron,new(){"hero2"}),new(3,Faction.Ork,new()),
   new(4,Faction.Necron,new(){Lord}),new(5,Faction.Ork,new())};
  foreach(int local in new[]{1,2,3,4,5}){
   Keys.local=local;
   service.CurrentSetup=config;
   Gate.Capture(service);
   if(local%2==0)service.CurrentSetup=null;
   var b=new BattleSetup(local,(ScenarioModes)10,local%2==0?all.Reverse().ToArray():all);
   Gate.Prepare(new(),scene,new(scene.Identifier),b,true,false);
   Check(Approved(b)&&!Approved(b with{Pointer=local+1}));
   Vault.Begin(b,scene);Kans.Prefix(b,true);
   Check(Relics.selected.SequenceEqual(new[]{1,4}) && Kans.slots.SequenceEqual(new[]{3,5}));
   Gate.End();Check(!Approved(b));
   service.CurrentSetup=null;
   Gate.Prepare(new(),scene,new(scene.Identifier),b,true,false);
   Check(!Approved(b));Vault.Begin(b,scene);Kans.Prefix(b,true);
   Check(Relics.selected.Length==0 && Kans.slots.Length==0);
  }
  Console.WriteLine("PASS lobby doubles: native hero list & click, remote read-only, public/private/ranked, all custom maps, five views, lobby discarded, one-shot consent, ordered Ork and Trazyn slots");
 }
}
'''
s=s.replace('Il2CppSystem.Collections.Generic.List','List').replace('KingArt.BattleLib.Factions.BattleSlotId','int')
for name in ['Friends','ThisBattle','Capture','Prepare','End','Prefix','Finalizer']:
 for ret in ('bool','void'):
    s=s.replace('static '+ret+' '+name+'(', 'public static '+ret+' '+name+'(')
(test/'Program.cs').write_text(s,encoding='utf-8')
os.environ.update(DOTNET_CLI_HOME=str(here/'obj/home'),DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
subprocess.run(['dotnet','run','--project','Lobby.csproj','-c','Release'],cwd=test,check=True)
