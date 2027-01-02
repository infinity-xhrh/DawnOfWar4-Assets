// Stand-ins for engine data, only for the managed logic tests. Never compiled in the player DLL.
global using System;
global using System.Collections.Generic;
global using System.Linq;
global using KingArt.BattleLib;
global using KingArt.BattleLib.Combat;
global using KingArt.BattleLib.Public.Combat;
global using KingArt.BattleLib.Factions;
global using KingArt.BattleLib.Production;
global using KingArt.BattleLib.Entities;
global using KingArt.BattleLib.Navigation;
global using KingArt.BattleLib.Navigation.Steering;
global using KingArt.BattleLib.Messages.Public;
global using KingArt.BattleLib.Control.Commands;
global using static WraithKnight.Plugin;
using V=Vectrics.Vector2D;
[AttributeUsage(AttributeTargets.Class)]
sealed class HarmonyPatch:Attribute{public HarmonyPatch(Type t,string method){}}
class Game {public bool IsBattleRunning=true;public BattleSlotId LocalPlayerBattleSlotId=(BattleSlotId)1;}
class ServiceLocator {
 public static Game Game=new();
 public static T GetService<T>()where T:class=>Game as T;
}
readonly record struct Vector3(float x,float y,float z);
namespace WraithKnight {
 static class Factory{public static bool Active=true,Network=true;public static bool Ours(string s)=>s=="spm_wraithknight";}
 static class Plugin {
  public const string UnitKey="unit_spm_wraithknight_default";
  public static List<string> events=new();
  public static Logger Msg=new();
  public static void Info(string s)=>events.Add(s);
  public class Logger{
   public void LogWarning(string s)=>throw new Exception(s);
   public void LogError(string s)=>throw new Exception(s);
  }
 }
}
namespace Il2CppSystem.Collections.Generic {class List<T>:System.Collections.Generic.List<T>{}}
namespace Il2CppInterop.Runtime.InteropTypes.Arrays {class Il2CppReferenceArray<T>{public Il2CppReferenceArray(int n){}}}
namespace Vectrics {
 readonly record struct Vector2D(float X,float Y) {
  public static V operator +(V a,V b)=>new(a.X+b.X,a.Y+b.Y);
  public static V operator -(V a,V b)=>new(a.X-b.X,a.Y-b.Y);
  public static V operator *(V a,float k)=>new(a.X*k,a.Y*k);
  public static V operator /(V a,float k)=>new(a.X/k,a.Y/k);
 }
}
namespace KingArt.BattleLib.Messages.Public {enum IngameNotificationType{Other,ContentReveal}}
namespace KingArt.BattleLib.Control {class DeployReservistCommandExecutor{}}
namespace KingArt.BattleLib.Control.Executors {class TriggerNotificationReceivedCommandExecutor{}}
namespace KingArt.BattleLib.Control.Commands {
 record TriggerNotificationReceivedCommand(int OperatorId,int EntityId,IngameNotificationType Type,V Position,string Identifier);
 record DeployReservistCommand(int OperatorId,int DeployableReservistId,V Position,float RotationRadians);
}
namespace KingArt.BattleLib.Factions {
 enum BattleSlotId{None,A,B,C,D,E}
 record Person(Seat AssignedSlot,bool registeredHuman=true,int? op=null,int? configured=null,BattleSlotId? seat=null){
  public int Id=>op??(int)AssignedSlot.Id;
  public Config.OperatorConfig OperatorConfig=>registeredHuman?new Config.OperatorConfigs.HumanOperatorConfig(configured??Id,seat??AssignedSlot.Id):new Config.OperatorConfigs.AIOperatorConfig(Id,AssignedSlot.Id);
 }
 record Seat(BattleSlotId Id,bool human=true,int? member=null){
  public List<Person> RegisteredOperators=>new(){new Person(this,human,member)};
  public BattleSlotId BattleSlotId=>Id;public bool IsOperatedByHuman()=>human;
 }
 class Players{
  public bool artificial;
  // Seat 1 models the observed solo inconsistency between seat and operator.
  public Person GetOperator(int n)=>n switch{
   0=>new Person(new Seat(BattleSlotId.A,false,0),!artificial,0),
   >=1 and <=5=>new Person(new Seat((BattleSlotId)n,n!=5&&n!=1),n!=5),
   6=>new Person(new Seat(BattleSlotId.A),op:6,configured:1),
   7=>new Person(new Seat(BattleSlotId.A),op:7,seat:BattleSlotId.B),
   8=>new Person(new Seat(BattleSlotId.A),op:1),
   9=>new Person(new Seat(BattleSlotId.A,false,9),false,9),
   10=>new Person(new Seat(BattleSlotId.A),op:10),
   _=>null
  };
  public bool IsAlly(BattleSlotId a,BattleSlotId b)=>((int)a<3)==((int)b<3);
  public bool IsEnemy(BattleSlotId a,BattleSlotId b)=>!IsAlly(a,b);
 }
}
namespace KingArt.BattleLib.Data { class AbstractActionConfigData{} }
namespace KingArt.BattleLib.Config {
 record OperatorConfig(int Id,BattleSlotId BattleSlotId){public T TryCast<T>()where T:class=>this as T;}
}
namespace KingArt.BattleLib.Config.OperatorConfigs {
 record HumanOperatorConfig(int Id,BattleSlotId BattleSlotId):OperatorConfig(Id,BattleSlotId);
 record AIOperatorConfig(int Id,BattleSlotId BattleSlotId):OperatorConfig(Id,BattleSlotId);
}
namespace KingArt.BattleLib.Entities {
 class Unit{
  public int EntityId, VeterancyId=3;
  public int DamageModelId=>EntityId; public int UnitId=>EntityId;public int PathId=>EntityId;
  public string Identifier;public BattleSlotId BattleSlotId;public bool IsMarkedForDelayedDeath=false,SyncIsInReserve=false;
  public V Position;
  public List<IUnitMember> Members=new();
  public bool HasVehicleMember()=>Identifier==UnitKey;
  public void FinishedSpawning(){}public void FinishDeserialization(){}
 }
 class Vehicle{public string Identifier="spm_wraithknight";public int UnitEntityId=1;}
 class IUnitMember{
  public int EntityId,UnitEntityId;public int NavAgentId=>EntityId;
  public bool IsDead=false,IsDying=false;public V Position;
  public float MotionSpeedScale=1;public void SetSpeedScale(float x)=>MotionSpeedScale=x;
 }
}
namespace KingArt.BattleLib.Public.Combat {
 enum WeaponIterationMode{IncludeMembers}
 enum CombatInteractionType{Ranged}
 enum DamageFlags{InvulnerabilitySaveAsDamageReduction}
 record struct DamageCause(int Source){
  public enum DamageType{WeaponRanged}
  public static DamageCause NonVisual(int id)=>new(id);
 }
 class DamageModel{
  public int EntityId;public float MaxHealth=7800,CurrentHealth=7800;
  public void ApplyDamage(float v,int ap,int i,DamageFlags f,ref DamageCause src){
   CurrentHealth=Math.Max(0,CurrentHealth-v);Battle.hits.Add((src.Source,EntityId,v));
  }
 }
}
namespace KingArt.BattleLib.Combat {
 class UnitSystem{
  public Dictionary<int,Unit> data=new();public Dictionary<int,IUnitMember> members=new();
  public bool reverse;
  public int GetUnitCountForBattleSlotWithIdentifier(BattleSlotId s,string k)=>data.Values.Count(u=>u.BattleSlotId==s&&u.Identifier==k);
  public IEnumerable<int> GetUnitIds()=>reverse?data.Keys.Reverse():data.Keys;
  public Unit GetUnit(int id)=>data.GetValueOrDefault(id);
  public bool TryGetUnit(int id,out Unit u)=>data.TryGetValue(id,out u);
  public bool TryGetModel(int id,out IUnitMember m)=>members.TryGetValue(id,out m);
  public bool HasMemberInTransit(int id)=>false;
  public bool TryGetMemberDirection(int id,int m,out V p){p=new(1,0);return true;}
  public void StopUnitPath(int id){}public void StopUnitMovement(int id){}
  public void CreateVehicle(){}
  public void Teleport(int id,V p,V dir)=>data[id].Position=p;
  public void TeleportMember(int id,V p,V dir)=>members[id].Position=p;
  public bool TryGetMemberIds(int id,List<int> dst){dst.AddRange(data[id].Members.Select(m=>m.EntityId));return true;}
 }
 class Combat{
  public HashSet<int> disabled=new();
  public Dictionary<int,DamageModel> units=new();
  public DamageModel GetDamageModel(int id)=>units[id];
  public void DisableWeapons(int id,WeaponIterationMode m,CombatInteractionType t)=>disabled.Add(id);
  public void EnableWeapons(int id,WeaponIterationMode m,CombatInteractionType t)=>disabled.Remove(id);
 }
}
namespace KingArt.BattleLib.Navigation.Steering {
 class SteeringState{public float _MotionSpeed_k__BackingField=4;public float MotionSpeed=>_MotionSpeed_k__BackingField;}
}
namespace KingArt.BattleLib.Navigation {
 enum SteeringId{None}
 class SteeringPool{
  public Dictionary<SteeringId,SteeringState> data=new();
  public bool TryGetActive(SteeringId id,out SteeringState state)=>data.TryGetValue(id,out state);
 }
 class NavigationSystem{
  public SteeringPool _steering=new();
  public bool TryGetPathTarget(int id,out V p){p=default;return false;}
  public V LegalizePosition(V p,bool b)=>new(Math.Clamp(p.X,-200,200),Math.Clamp(p.Y,-200,200));
  public bool HasSteeringId(int id,out SteeringId x){x=(SteeringId)id;return _steering.data.ContainsKey(x);}
  public void AddSlowdown(SteeringId id,float x){Battle.slow.Add((id,x));}
 }
}
namespace KingArt.BattleLib.Production {
 enum DeploymentType{TerminatorTeleport}
 record Reservist(int UnitEntityId,BattleSlotId BattleSlotId){
  public bool DeploymentTriggered=>false;public bool ReadyToDeploy=>true;
 }
 class ReserveSystem{
  public int releases;
  public bool HasReserve(BattleSlotId s,out int id){id=(int)s;return true;}
  public bool IsUnitInReserve(int id)=>Battle.UnitSystem.GetUnit(id)?.SyncIsInReserve??false;
  public int GetDeployableForUnitEntityId(int id)=>id+300;
  public bool TryGetDeployableReservistModel(int did,out Reservist r){
   int id=did-300;r=IsUnitInReserve(id)?new(id,Battle.UnitSystem.GetUnit(id).BattleSlotId):null;
   return r!=null;
  }
  public void AddUnit(int id,params object[] args)=>Battle.UnitSystem.GetUnit(id).SyncIsInReserve=true;
  public void TriggerDeployment(int did,V p,float angle){
   var u=Battle.UnitSystem.GetUnit(did-300);
   if(!u.SyncIsInReserve)throw new Exception("Double release");
   u.SyncIsInReserve=false;u.Position=p;releases++;
  }
 }
}
namespace KingArt.BattleLib {
 class CancelSystem{public void CancelAllOrders(int id){}}
 class Spatial{public bool TryGetPosition(int id,out V p){p=Battle.UnitSystem.members[id].Position;return true;}}
 record Setup(Seat[] Slots);
 class Battle{
  public static Battle Instance=new();
  public Setup _battleSetup=new(Enumerable.Range(1,5).Select(x=>new Seat((BattleSlotId)x)).ToArray());
  public static UnitSystem UnitSystem=new();
  public static Combat.Combat CombatSystem=new();
  public static NavigationSystem NavigationSystem=new();
  public static Players BattleParticipantSystem=new();
  public static CancelSystem OrderSystem=new();
  public static ReserveSystem ReserveSystem=new();
  public static Spatial SpatialSystem=new();
  public static List<(int,int,float)> hits=new();
  public static List<(SteeringId,float)> slow=new();
  public static List<TriggerNotificationReceivedCommand> outgoing=new();
  public void RequestTriggerNotificationReceived(IngameNotificationType kind,int entity,V point,string key)=>
   outgoing.Add(new((int)ServiceLocator.Game.LocalPlayerBattleSlotId,entity,kind,point,key));
  public void ExecuteTick(){}
 }
}
