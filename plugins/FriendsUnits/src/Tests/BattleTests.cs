global using static Solemnace.Plugin;
using System.Reflection;
using Solemnace;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Public.Combat;
using KingArt.BattleLib.Resources;

// Compile the shipping Relics hooks against in-memory combat and UI doubles.
// No game process, Unity objects or lobby connection involved.
internal static class BattleTests {
 static void Require(bool ok){if(!ok)throw new Exception("Unexpected isolated battle result");}
 static MethodInfo Hook(string name,string hook="Postfix")=>typeof(Relics)
   .GetNestedType(name,BindingFlags.NonPublic).GetMethod(hook,BindingFlags.NonPublic|BindingFlags.Static);
 static float Damage(int id,float amount){
  object[] args={Battle.CombatSystem.Models[id],amount};
  Hook("Transfer","Prefix").Invoke(null,args);
  return (float)args[1];
 }
 static string Peer(int local,bool reverse,bool hud){
  Relics.Reset();
  Battle.UnitSystem=new(); Battle.CombatSystem=new(); Battle.UpgradeSystem=new(); Battle.AbilitySystem=new();
  Vault.game=new(){LocalPlayerBattleSlotId=(BattleSlotId)local};
  Relics.SetSlots((reverse?new[]{4,1,4}:new[]{1,4}).Select(i=>(BattleSlotId)i));
  Unit[] units={new(100,1,Lord,0),new(400,4,Lord,0),new(200,2,Lord,0),
   new(103,1,"unit_nec_warrior_a",3),new(102,1,"unit_nec_warrior_a",-3),
   new(104,1,"unit_nec_warrior_a",41),new(401,4,"unit_nec_warrior_b",2),
   new(201,2,"unit_nec_warrior_a",1),new(105,1,"unit_nec_warrior_targetDummy",0)};
  foreach(var u in reverse?units.Reverse():units){
   Battle.UnitSystem.All.Add(u.EntityId,u);
   Battle.CombatSystem.Models.Add(u.EntityId,new(){EntityId=u.EntityId,CurrentHealth=100});
  }
  void Plan()=>Hook("Sim").Invoke(null,new object[]{new ResourceSystem()});
  if(hud)Hook("Ready").Invoke(null,null);
  Plan();Plan();
  Require(Battle.UpgradeSystem.Events.SequenceEqual(new[]{"1:a","1:b","1:c","1:d","4:a","4:b","4:c","4:d"}));
  if(hud)Require(Relics.owner==(local==1?100:local==4?400:-1));
  Require(Damage(200,20)==20 && Damage(102,12)==12);
  Require(Damage(100,120)==0 && Damage(400,15)==0);
  var models=Battle.CombatSystem.Models;
  Require(models[102].CurrentHealth==0 && models[103].CurrentHealth==80 && models[401].CurrentHealth==85);
  Require(Damage(100,100)==20 && models[104].CurrentHealth==100);
  Battle.AbilitySystem.Disabled=true; Plan();
  Require(Damage(400,12)==12);
  Battle.AbilitySystem.Disabled=false; Plan();
  Relics.Reset();Require(Damage(400,12)==12 && Relics.owner==-1);
  return string.Join("/",models.OrderBy(p=>p.Key).Select(p=>p.Value.CurrentHealth));
 }
 internal static void Run(){
  var host=Peer(1,false,true);
  Require(host==Peer(4,true,true));
  Require(host==Peer(3,true,true));
  Require(host==Peer(1,false,false));
  Console.WriteLine("PASS Relics hooks: two owners, other faction, no HUD, reversed entities, tied distances, spillover, unload");
 }
}
namespace KingArt.BattleLib.Factions {enum BattleSlotId {A=1,B,C,D}}
namespace KingArt.BattleLib.Resources {class ResourceSystem{public void Plan(){}}}
namespace KingArt.BattleLib.Messages.Public {}
namespace KingArt.BattleLib.Abilities {enum AbilityType { MultiStep }}
namespace KingArt.BattleLib.Upgrades {class UpgradeOptionModel{public enum UpgradeOptionStatus{Visible} public enum UpgradeOptionLockedReason{TemporarilyLocked}}}
namespace Vectrics {record struct Vector2D(float X,float Y);}
namespace KingArt.BattleLib.Entities {
 class Unit{
  public int EntityId,DamageModelId;public BattleSlotId BattleSlotId; public string Identifier;
  public bool IsMarkedForDelayedDeath=>false;
  public Vectrics.Vector2D Position;
  public Unit(int id,int slot,string name,float x){
   EntityId=DamageModelId=id;BattleSlotId=(BattleSlotId)slot;Identifier=name;Position=new(x,0);
  }
 }
}
namespace KingArt.BattleLib.Public.Combat {
 class DamageModel{
  public bool Enabled=>true;
  public int EntityId;
  public float CurrentHealth;
  public void DoDamageToHealth(float amount,ref float paid,int cause){paid=Math.Min(amount,CurrentHealth);CurrentHealth-=paid;}
 }
}
namespace Solemnace {
 class HarmonyPatch:Attribute { public HarmonyPatch(Type type,string name){} }
 static class Plugin{
  public const string Lord="unit_nec_trazyn_default";
  public static void Info(string s){}
  public static Log log=new();
 }
 class Log{ public void LogError(Exception ex)=>throw ex; }
 class Updater{public void Update(){}}
 class Game{
  public BattleSlotId LocalPlayerBattleSlotId;
  public bool IsBattleRunning=>true;
  public Game _battle=>this;
  public int CurrentTick=>6;
 }
 static class Vault{public static Game game;public static bool Active=>game!=null;}
 static class Portrait{public static void Bind(){}}
 static class Wargear{public const string StaffItem="a",Protection="b",Gallery="c",Surrogate="d",HostId="host",CollectorId="gallery";}
 class Units{
  public Dictionary<int,Unit> All=new();
  public bool TryGetUnitsForBattleSlot(BattleSlotId side,out int[] ids){
   ids=All.Values.Where(u=>u.BattleSlotId==side).Select(u=>u.EntityId).ToArray();return ids.Length!=0;
  }
  public string GetUnitIdentifier(int i)=>All[i].Identifier;
  public Unit GetUnit(int i)=>All[i];
  public bool TryGetUnit(int i,out Unit u)=>All.TryGetValue(i,out u);
 }
 class Combat{
  public Dictionary<int,DamageModel> Models=new();
  public bool TryGetDamageModel(int i,out DamageModel dm)=>Models.TryGetValue(i,out dm);
 }
 class Upgrades{
  public List<string> Events=new();
  public void SetUpgradeOptionStatus(BattleSlotId slot,string id,object status,object reason)=>Events.Add((int)slot+":"+id);
 }
 class Abilities{
  public bool Disabled;
  public bool HasAbility(object type,int id,string key,out int ability,bool active){ability=0;return !Disabled&&key==Wargear.HostId;}
 }
 static class Battle{
  public static Units UnitSystem;
  public static Combat CombatSystem;
  public static Upgrades UpgradeSystem;
  public static Abilities AbilitySystem;
 }
}
