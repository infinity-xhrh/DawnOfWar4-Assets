using System.Collections.Concurrent;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Entities.Control;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Public.Combat;
using Squad=KingArt.BattleLib.Entities.Unit;
using V=Vectrics.Vector2D;
namespace MadDread;

// Only ComputeTick and the simulation's post-armour damage hooks write game state.
// The presentation thread reads value copies, and never supplies combat input.
internal static class Simulation {
 internal readonly record struct Pose(int Clip,float Phase,float Weight,bool Rage,float Shield,float Fury);
 internal readonly record struct Hole(int Owner,BattleSlotId Side,V From,V To,int Until);
 internal readonly record struct Salvage(int Id,V Point,int Until);
 readonly record struct Push(int Start,V Point,V Direction);
 static readonly SortedDictionary<int,Push> pushed=new();
 static readonly ConcurrentDictionary<int,Pose> views=new();
 internal static volatile Hole[] Holes=Array.Empty<Hole>();
 internal static volatile Salvage[] SalvageSites=Array.Empty<Salvage>();
 internal static Pose View(int id)=>views.TryGetValue(id,out var p)?p:new(15,0,0,false,0,0);
 sealed class State {
  internal int Dig=-1,Exit=-1,Attack=-1,Hits,Target=-1,SpentUntil,PhaseUntil;
  internal V From;
  internal float Shield,Fury,DamageAtStart;
  internal bool Rage,Spent,Underground;
 }
 static readonly SortedDictionary<int,State> walkers=new();
 static readonly SortedDictionary<int,Hole> tunnels=new();
 static readonly SortedDictionary<int,Salvage> scrap=new();
 static readonly HashSet<int> fallen=new();
 static readonly List<Squad> roster=new();
 static readonly Dictionary<int,int> passed=new();
 static int tick=-1,hz=1;
 static bool failed;
 static float Sq(V a,V b){float x=a.X-b.X,y=a.Y-b.Y;return x*x+y*y;}
 static V Towards(V a,V b){
  float l=MathF.Sqrt(Sq(a,b));return l<.001f?new V(0,1):new V((b.X-a.X)/l,(b.Y-a.Y)/l);
 }
 static bool Live(Squad u)=>u!=null&&u.IsActive&&!u.IsMarkedForDelayedDeath&&u.MemberCount>0;
 static bool Enemy(Squad a,Squad b)=>a.EntityId!=b.EntityId&&Live(b)&&Battle.BattleParticipantSystem.IsEnemy(a.BattleSlotId,b.BattleSlotId);
 internal static void Clear(){
  tick=-1;failed=false;walkers.Clear();views.Clear();tunnels.Clear();scrap.Clear();passed.Clear();moves.Clear();roster.Clear();
  pushed.Clear();fallen.Clear();Holes=Array.Empty<Hole>();SalvageSites=Array.Empty<Salvage>();
 }
 // Intercept damage after armour. Damage spent on the barrier cannot be spent
 // twice. The remainder of the triggering blow does not shatter a new shield.
 [HarmonyPatch(typeof(DamageModel),"DoDamageToHealth")]
 static class Shield {
  static void Prefix(DamageModel __instance,ref float __0,ref float __2){
   if(!Factory.Active||failed||__0<=0||!walkers.TryGetValue(__instance.EntityId,out var state))return;
   if(state.Underground){__0=0;return;}
   if(state.Rage){
    state.Shield-=__0;
    if(state.Shield>0){__0=0;return;}
    state.Rage=false;__0=__instance.CurrentHealth+1;
    return;
   }
   if(state.Spent||__2>1||__instance.CurrentHealth-__0>1)return;
   state.DamageAtStart=DamageInStep(__instance,true);state.Shield=1250;state.Fury=0;state.Rage=state.Spent=true;
   state.SpentUntil=tick+25*hz;__2=Math.Max(__2,1f);
   __0=Math.Max(0,__instance.CurrentHealth-1);
   Info("Rampage: "+__instance.EntityId);
  }
 }
 static float DamageInStep(DamageModel dm,bool unfinished){
  if(dm.MetricsId==DamageMetricsId.Invalid)return 0;
  var outgoing=Battle.CombatSystem.GetDamageMetrics(dm.MetricsId).Outgoing;
  return unfinished?outgoing.AccumulatedAppliedDamage:outgoing.AppliedDamagePerTick;
 }
 static void Damage(Squad owner,Squad victim,float amount){
  var cause=DamageCause.NonVisual(owner.EntityId);
  Battle.CombatSystem.ApplyNonHitDamage(victim.DamageModelId,amount,10,1,0,ref cause);
 }
 static bool Displace(Squad u,V goal,V facing){
  var units=Battle.UnitSystem;var nav=Battle.NavigationSystem;
  var type=units.GetNavMeshType(u.UnitId);
  V legal=nav.LegalizePosition(goal,type);
  if(Sq(legal,goal)>16||!nav.IsLegalPosition(legal,type))return false;
  units.Teleport(u.UnitId,legal,facing);return true;
 }
 static void Emerge(Squad u,State s){
  var p=u.Position;
  s.Exit=tick;s.Underground=false;s.PhaseUntil=tick+2*hz;
  if(Sq(s.From,p)>36){
   tunnels[u.EntityId]=new(u.EntityId,u.BattleSlotId,s.From,p,tick+25*hz);
   Holes=tunnels.Values.ToArray();
  }
  Info($"Tunnel {u.EntityId} {s.From} -> {p}");
 }
 static void Impact(Squad u){
  var p=u.Position;int hit=0;
  foreach(var e in roster){
   if(!Enemy(u,e)||Sq(p,e.Position)>100)continue;
   var face=Towards(p,e.Position);
   Damage(u,e,70);hit++;
   if(Live(e)&&Battle.CombatSystem.GetDamageModel(e.DamageModelId).CurrentHealth>0)
    pushed[e.EntityId]=new(tick,e.Position,face);
  }
  Info($"Tunnel impact {u.EntityId}, hit {hit}");
 }
 static void PushBack(){
  var units=Battle.UnitSystem;
  foreach(int id in pushed.Keys.ToArray()){
   var push=pushed[id];int age=tick-push.Start;
   if(age>hz||!units.TryGetUnit(id,out Squad u)||!Live(u)){pushed.Remove(id);continue;}
   if(age==0)continue;
   var d=push.Direction;float travel=11f*age/hz;
   var goal=new V(push.Point.X+d.X*travel,push.Point.Y+d.Y*travel);
   // Do not cross walls or drag a unit back from a separate teleport.
   if(Sq(goal,u.Position)>9||!Battle.NavigationSystem.IsLegalPosition(goal,units.GetNavMeshType(u.UnitId))){
    pushed.Remove(id);continue;
   }
   units.Teleport(u.UnitId,goal,d);
  }
 }
 static bool Dig(Squad u,State s,out Pose pose){
  pose=default;
  int id=u.EntityId;var sys=Battle.AbilitySystem;
  bool active=sys.HasAbility(AbilityType.MultiStep,id,Tunnel,out var aid,false)&&sys.TryGetAbility(AbilityType.MultiStep,aid,out var ab)&&ab.State==AbilityState.Executing;
  if(s.Dig<0&&active){
   s.Dig=tick;s.Exit=-1;s.From=u.Position;s.Attack=-1;
  }
  if(s.Dig<0)return false;
  float age=(tick-s.Dig)/(float)hz;
  if(s.Exit<0&&(Sq(s.From,u.Position)>16||age>2.5f&&!active))Emerge(u,s);
  if(s.Exit>=0){
   if(tick-s.Exit==hz/2)Impact(u);
   float t=(tick-s.Exit)/(1.53333f*hz);
   if(t<1){pose=new(31,t,1,s.Rage,s.Shield,s.Fury);return true;}
   if(!active)s.Dig=s.Exit=-1;
   return false;
  }
  if(!active||age>8){s.Underground=false;s.Dig=-1;return false;}
  s.Underground=age>=1.35f;
  pose=age<1.5f?new(32,age/1.5f,1,s.Rage,s.Shield,s.Fury):new(33,Math.Min(.999f,(age-1.5f)/1f),1,s.Rage,s.Shield,s.Fury);
  return true;
 }
 static readonly Dictionary<int,(V Point,int At)> moves=new();
 [HarmonyPatch(typeof(KingArt.BattleLib.Public.Control.Orders.MoveToOrder),"Start")]
 static class MoveGoal {
  static void Postfix(KingArt.BattleLib.Public.Control.Orders.MoveToOrder __instance,int __0){
   if(!Factory.Active||tunnels.Count==0||failed)return;
   var target=__instance._targetPosition;
   if(!float.IsFinite(target.X)||!float.IsFinite(target.Y))return;
   moves[__0]=(target,tick);
#if DEBUG
   if(Trial.passenger==__0)Info($"Move start {__0} -> {target}");
#endif
  }
 }
 static void Ride(Hole hole){
  foreach(var u in roster){
   int id=u.EntityId;
   if(!Live(u)||u.BattleSlotId!=hole.Side&&!Battle.BattleParticipantSystem.IsAlly(u.BattleSlotId,hole.Side)||
    passed.GetValueOrDefault(id)>tick)continue;
   bool active=Battle.OrderSystem.HasActiveOrder(id,out var order);
   bool moving=active&&Battle.OrderSystem.GetType(order)==GivenOrderType.Move;
   V dest=default;
   bool known=moving&&Battle.OrderSystem.TryGetTargetPosition(order,out dest);
   bool cached=moves.TryGetValue(id,out var move);
#if DEBUG
   if(id==Trial.passenger&&tick%5==0)Info($"Traveller {id} at {u.Position}, active {active} move {moving} goal {known} {dest} cache {cached} {move}");
#endif
   if(!known){
    if(!cached||(active&&!moving)||(!active&&tick-move.At>3))continue;
    dest=move.Point;
   }
   if(!float.IsFinite(dest.X)||!float.IsFinite(dest.Y))continue;
   var a=hole.From;var b=hole.To;
   if(Sq(dest,b)<Sq(dest,a))(a,b)=(b,a);
   if(Sq(dest,a)>18||Sq(u.Position,a)>36)continue;
   var d=Towards(a,b);
   var goal=new V(b.X+2.6f*d.X,b.Y+2.6f*d.Y);
   if(!Battle.NavigationSystem.IsLegalPosition(goal,Battle.UnitSystem.GetNavMeshType(u.UnitId)))goal=b;
   if(!Displace(u,goal,d))continue;
   moves.Remove(id);Battle.OrderSystem.AddHaltOrder(id);passed[id]=tick+2*hz;
   Info($"Tunnel transit {id} {a} -> {goal}");
  }
 }
 static Squad Pick(Squad owner){
  float min=11*11;Squad best=null;
  foreach(var v in roster){
   if(!Enemy(owner,v))continue;
   float d=Sq(owner.Position,v.Position);
   if(d>121)continue;
   if(Battle.CombatSystem.IsGivenACurrentTarget(owner.EntityId,WeaponIterationMode.IncludeMembers,CombatInteractionType.Melee,v.DamageModelId,false))return v;
   if(d<min){min=d;best=v;}
  }
  return best;
 }
 static Pose Swing(Squad u,State s){
  bool engaged=Battle.CombatSystem.IsInCombat(u.EntityId,WeaponIterationMode.IncludeMembers,CombatInteractionType.Melee);
  if(s.Attack<0&&engaged){s.Attack=tick;s.Target=-1;}
  bool critical=s.Hits%6==5;
  float t=(tick-s.Attack)/((critical?3f:2f)*hz);
  if(s.Attack<0||t>=1){
   if(s.Attack>=0&&s.Target!=-1)s.Hits++;
   s.Attack=-1;
   return new(15,0,0,s.Rage,s.Shield,s.Fury);
  }
  if(t>=.42f&&s.Target<0&&engaged){
   var target=Pick(u);
   if(target!=null){
    var forward=Towards(u.Position,target.Position);
    s.Target=target.EntityId;
    foreach(var v in roster){
     if(!Enemy(u,v))continue;
     if(v.EntityId==s.Target){
      // The main target already takes the engine's continuous melee damage.
      if(critical)Damage(u,v,100);
      continue;
     }
     if(Sq(target.Position,v.Position)>(critical?36:12.25f))continue;
     var dir=Towards(u.Position,v.Position);
     if(critical||dir.X*forward.X+dir.Y*forward.Y>=.5f)Damage(u,v,critical?350:250);
    }
#if DEBUG
    Info($"Swing {u.EntityId} -> {s.Target} #{s.Hits+1} critical={critical} fury={s.Fury}");
#endif
   }
  }
  return new(critical?16:20-s.Hits%4,t,Math.Min(1,Math.Min(t,1-t)*12),s.Rage,s.Shield,s.Fury);
 }
 static void Advance(Squad u,State s){
  var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
  // A lethal hit can precede delayed removal by several simulation ticks.
  // Once health hits zero there must be no further effects from this unit.
  if(dm.CurrentHealth<=0){
   views.TryRemove(u.EntityId,out _);return;
  }
  if(tick<s.PhaseUntil){
   var nav=Battle.NavigationSystem;
   foreach(var m in u.Members)
    if(nav.HasSteeringId(m.EntityId,out var steering))nav.SetSteeringIgnoreAvoidanceVelocityThisTick(steering);
  }
  if(s.Rage){
   // DamageContainer commits and resets its accumulator once every tick.
   // Count the committed sample once, excluding hits before the lethal blow.
   s.Fury=Math.Min(1000,s.Fury+Math.Max(0,DamageInStep(dm,false)-s.DamageAtStart)*.6f);
   s.DamageAtStart=0;
  }
  if(s.Rage&&s.Fury>=1000&&dm.CurrentHealth>0){
   s.Rage=false;s.Shield=0;
   Battle.CombatSystem.ApplyHealing(u.DamageModelId,1375,UnitAttachmentTargeting.MainOnly);
   Info($"Rampage recovered {u.EntityId} HP={dm.CurrentHealth}");
  }
  if(s.Spent&&!s.Rage&&tick>=s.SpentUntil)s.Spent=false;
  if(Dig(u,s,out var pose)){views[u.EntityId]=pose;return;}
  if(!s.Rage&&dm.CurrentHealth<dm.MaxHealth*.95f&&scrap.Count>0){
   int nearest=-1;float limit=4.001f;
   foreach(var item in scrap.Values){
    if(item.Id==u.EntityId)continue;
    var d=Sq(u.Position,item.Point);
    if(d<limit){limit=d;nearest=item.Id;}
   }
   if(nearest!=-1){
    scrap.Remove(nearest);SalvageSites=scrap.Values.ToArray();
    Battle.CombatSystem.ApplyHealing(u.DamageModelId,300,UnitAttachmentTargeting.MainOnly);
    Info($"Scrap repaired {u.EntityId} HP={dm.CurrentHealth} wreck={nearest}");
   }
  }
  views[u.EntityId]=Swing(u,s);
 }
 // Track only actual vehicle deaths. Never turn a despawn, upgrade or fog change into loot.
 [HarmonyPatch(typeof(DamageModel),"DoDamageToHealth")]
 static class Loss {
  static void Postfix(DamageModel __instance){
   // Hits can keep resolving during the vehicle's dying animation, even
   // after its scrap has been collected. Remember the casualty separately.
   if(!Factory.Active||failed||__instance.CurrentHealth>0||fallen.Contains(__instance.EntityId))return;
   if(Battle.UnitSystem.TryGetUnit(__instance.EntityId,out Squad u)&&u.HasVehicleMember()&&fallen.Add(u.EntityId)){
    scrap[u.EntityId]=new(u.EntityId,u.Position,tick+hz*45);SalvageSites=scrap.Values.ToArray();
   }
  }
 }
 [HarmonyPatch(typeof(Battle),nameof(Battle.ComputeTick))]
 static class Clock{
  static void Prefix(Battle __instance,int __0){
   if(!Factory.Active||failed||tick==__0)return;
   try{
    if(tick<0)hz=SimulationConversionUtil.SecondsToTicks(1f);
    tick=__0;var units=__instance._unitSystem;
    if(units==null)return;
    if(tick%hz==0){
     foreach(int id in scrap.Keys.ToArray())if(scrap[id].Until<=tick){scrap.Remove(id);SalvageSites=scrap.Values.ToArray();}
     foreach(int id in moves.Keys.ToArray())if(tick-moves[id].At>hz*25)moves.Remove(id);
     foreach(int id in passed.Keys.ToArray())if(passed[id]<=tick)passed.Remove(id);
    }
    if(pushed.Count>0)PushBack();
    bool scan=walkers.Count>0||tunnels.Count>0;
    if(!scan){
     foreach(int slot in Factory.Seats)if(units.GetUnitCountForBattleSlotWithIdentifier((BattleSlotId)slot,UnitKey)>0){scan=true;break;}
     if(!scan)return;
    }
    roster.Clear();
    foreach(var id in units.GetUnitIds()){
     var u=units.GetUnit(id);if(Live(u))roster.Add(u);
    }
    roster.Sort((a,b)=>a.EntityId.CompareTo(b.EntityId));
    
    foreach(var u in roster)if(u.Identifier==UnitKey){
     if(walkers.TryAdd(u.EntityId,new State()))Info($"Simulation attached #{u.EntityId} @ {hz}Hz");
    }
    foreach(int id in walkers.Keys.ToArray()){
     if(units.TryGetUnit(id,out Squad u)&&Live(u)&&u.Identifier==UnitKey)Advance(u,walkers[id]);
     else {walkers.Remove(id);views.TryRemove(id,out _);}
    }
    foreach(int id in tunnels.Keys.ToArray()){
     var hole=tunnels[id];
     if(tick>=hole.Until){tunnels.Remove(id);Holes=tunnels.Values.ToArray();}
     else Ride(hole);
    }
   }catch(Exception e){failed=true;Msg.LogError("Mad Dread simulation stopped: "+e);}
  }
 }
}

