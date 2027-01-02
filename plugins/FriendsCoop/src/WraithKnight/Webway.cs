using KingArt.BattleLib.Production;
using Squad=KingArt.BattleLib.Entities.Unit;
using V=Vectrics.Vector2D;
using System.Collections.Concurrent;
using static WraithKnight.Skills;
namespace WraithKnight;

// Reserve and redeploy the same simulation entity. Level, wounds, population and
// cooldown deadlines remain owned by the game and the original Skills.Actor.
static class Webway {
 internal sealed record Gate(int Owner,int Start,V Point,V Direction,bool Out);
 sealed record Passenger(int Side,int Since,V Facing,V Point,int At=-1,bool Sent=false);
 static readonly ConcurrentDictionary<int,Passenger> aboard=new();
 internal static readonly ConcurrentDictionary<int,Gate> Gates=new();
 static readonly HashSet<int> seen=new();
 internal static bool AnyAboard=>!aboard.IsEmpty;
 static readonly ConcurrentDictionary<int,byte> returning=new();
 internal static bool Returned(int id)=>returning.ContainsKey(id);
 internal static bool Busy(int id)=>aboard.ContainsKey(id);
 internal static int First(int side){
  int best=-1,tick=int.MaxValue;
  foreach(var kv in aboard)if(kv.Value.Side==side&&kv.Value.At<0&&(kv.Value.Since<tick||(kv.Value.Since==tick&&kv.Key<best))){tick=kv.Value.Since;best=kv.Key;}
  return best;
 }
 internal static void Order(int id,int side,bool enter,Vector3 p)=>Orders.Send(id,side,enter?OrderRules.Return:OrderRules.Leave,p);
 internal static void Clear(){seen.Clear();Gates.Clear();aboard.Clear();returning.Clear();}
 internal static void Gone(int id){seen.Remove(id);Gates.TryRemove(id,out _);Gates.TryRemove(-id,out _);aboard.TryRemove(id,out _);returning.TryRemove(id,out _);}
 internal static bool Sent(int id)=>!aboard.TryGetValue(id,out var a)||a.Sent;
 internal static bool Leaving(int id,out Gate gate)=>Gates.TryGetValue(-id,out gate);
 static void Board(Squad u,int t,bool initial){
  int id=u.EntityId,side=(int)u.BattleSlotId;
  var rs=Battle.ReserveSystem;
  if(!rs.HasReserve(u.BattleSlotId,out _)||rs.IsUnitInReserve(id)||Battle.UnitSystem.HasMemberInTransit(id))return;
  var pos=u.Position;
  if(!Battle.UnitSystem.TryGetMemberDirection(id,0,out var dir)||Mag(dir)<.1f)dir=new V(0,-1);
  var token=new Passenger(side,t,dir,pos,initial?t+76:-1);
  Battle.OrderSystem.CancelAllOrders(id);
  Battle.UnitSystem.StopUnitPath(u.UnitId);Battle.UnitSystem.StopUnitMovement(u.UnitId);
  rs.AddUnit(id,DeploymentType.TerminatorTeleport,new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<KingArt.BattleLib.Data.AbstractActionConfigData>(0),true,false,false,"",0,0,0);
  if(!rs.IsUnitInReserve(id))return;
  Guide.Forget(id);aboard[id]=token;
  if(!initial)Gates.TryRemove(id,out _);
  Gates[initial?id:-id]=new(side,t,pos,dir,!initial);returning[id]=1;
  Log(initial?"initial":"out",u,t);
 }
 static void Log(string text,Squad u,int t){
  var m=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
  Info($"WEBWAY {text} tick={t} id={u.EntityId} hp={m.CurrentHealth}/{m.MaxHealth} pos={u.Position} slot={(int)u.BattleSlotId} vets={u.VeterancyId}");
 }
 static void Target(int id,Passenger a,V p,int t,float? rotation){
  if(a.At>=0||!float.IsFinite(p.X)||!float.IsFinite(p.Y))return;
  var legal=Battle.NavigationSystem.LegalizePosition(p,false);
  if(!float.IsFinite(legal.X)||!float.IsFinite(legal.Y)||Mag(legal-p)>10){Info("WEBWAY invalid terrain");return;}
  var facing=rotation is float angle?new V(MathF.Cos(angle),MathF.Sin(angle)):a.Facing;
  Gates[id]=new(a.Side,t,legal,facing,false);aboard[id]=a with{At=t+76,Point=legal,Facing=facing};
  Info($"WEBWAY gather tick={t} id={id} destination={legal} due={t+76}");
 }
 internal static void Step(int t){
  foreach(var kv in Gates)if(t-kv.Value.Start>=128)Gates.TryRemove(kv.Key,out _);
 }
 internal static void Receive(Squad u,Orders.Request cmd,int t){
  int id=u.EntityId;
  if(cmd.Action==OrderRules.Return){
   if(aboard.TryGetValue(id,out var a)&&a.Side==cmd.Side&&Battle.ReserveSystem.IsUnitInReserve(id))
    Target(id,a,cmd.Point,t,cmd.Angle);
  }else if(!Busy(id)&&Status.TryGetValue(id,out var s)&&s.Mode==0)Board(u,t,false);
 }
 internal static bool Check(Squad u,int t){
  int id=u.EntityId;
  if(seen.Add(id)&&!u.SyncIsInReserve)Board(u,t,true);
  if(!aboard.TryGetValue(id,out var a))return u.SyncIsInReserve;
  var rs=Battle.ReserveSystem;
  if(!rs.IsUnitInReserve(id)){
   if(u.SyncIsInReserve)return true;
   aboard.TryRemove(id,out _);Guide.Forget(id);
   Log("back",u,t);return false;
  }
  if(a.At>=0&&t>=a.At){
   var did=rs.GetDeployableForUnitEntityId(id);
   if(!a.Sent&&rs.TryGetDeployableReservistModel(did,out var r)&&r.ReadyToDeploy&&!r.DeploymentTriggered){
    aboard[id]=a with{Sent=true};
    // Gate visuals are never read back by simulation.
    rs.TriggerDeployment(did,a.Point,MathF.Atan2(a.Facing.Y,a.Facing.X));
    Log("deploy",u,t);
   }else if(t>a.At+36){aboard[id]=a with{At=-1,Sent=false};Info($"WEBWAY retry available {id}");}
  }
  return true;
 }
}
