using System.Collections.Concurrent;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Public.Combat;
using Squad=KingArt.BattleLib.Entities.Unit;
using V=Vectrics.Vector2D;
using static GreatUncleanOne.PlagueRules;

namespace GreatUncleanOne;

// No Unity objects, camera information or local-player state feed combat.
internal static class Simulation {
 internal readonly record struct Pose(int Clip,float Phase,float Weight,V Direction,bool Dying,bool Engaged);
 internal static Pose View(int id)=>displays.TryGetValue(id,out var p)?p:default;
 static readonly ConcurrentDictionary<int,Pose> displays=new();
 sealed class State {
  internal int Cast=-1, NextPulse, NextAura, AttackStart=-1, Strikes;
  internal bool Contact;
  internal V Aim;
 }
 readonly record struct Corpse(int Id,BattleSlotId Slot,V Position);
 static readonly SortedDictionary<int,Corpse> fallen=new();
 static readonly SortedDictionary<int,State> alive=new();
 static readonly SortedDictionary<int,int> expired=new();
 static readonly HashSet<int> deathsThisBattle=new();
 static Il2CppSystem.Collections.Generic.List<UnitId> bySeat;
 static readonly List<(int id,Squad squad)> targets=new();
 static readonly List<int> acting=new();
 static bool haveTargets;
 // Gather the world only on a hit, once per simulation tick. The cached integer
 // is used for sorting so a comparison never crosses the IL2CPP boundary.
 static List<(int id,Squad squad)> Targets(){
  if(haveTargets)return targets;
  haveTargets=true;
  var system=Battle.UnitSystem;
  foreach(var key in system.GetUnitIds()){
   var u=system.GetUnit(key);
   if(Live(u))targets.Add((u.EntityId,u));
  }
  targets.Sort((a,b)=>a.id.CompareTo(b.id));
  return targets;
 }
 static int tick=-1,hz=16;
 static bool failed;
 internal static void Clear(){
  tick=-1;failed=false;hz=16;
  displays.Clear();alive.Clear();fallen.Clear();expired.Clear();deathsThisBattle.Clear();targets.Clear();acting.Clear();bySeat=null;haveTargets=false;
 }
 static bool Live(Squad u)=>u!=null&&u.IsActive&&!u.IsMarkedForDelayedDeath&&u.MemberCount>0;
 static bool Enemy(BattleSlotId side,Squad other)=>Live(other)&&Battle.BattleParticipantSystem.IsEnemy(side,other.BattleSlotId);
 static V Aim(V p,V target){
  float x=target.X-p.X,y=target.Y-p.Y,r=MathF.Sqrt(x*x+y*y);
  return r>=.001f?new V(x/r,y/r):new V(0,1);
 }
 static void Hurt(int owner,Squad u,int points,int pen){
  var cause=DamageCause.NonVisual(owner);
  Battle.CombatSystem.ApplyNonHitDamage(u.DamageModelId,points,pen,1,0,ref cause);
 }
 static void Fell(int id,BattleSlotId side,V p){
  if(!deathsThisBattle.Add(id))return;
  fallen.Add(id,new(id,side,p));
  expired.Add(id,tick+6*hz);
  displays[id]=new(16+(id&1),0,1,default,true,false);
 }
 // Queue actual lethal damage. Removal, fog, recycling and unloading never trigger a burst.
 [HarmonyPatch(typeof(DamageModel),"DoDamageToHealth")]
 static class Fatal {
  static void Postfix(DamageModel __instance){
   if(!Factory.Active||failed||__instance.CurrentHealth>0)return;
   int id=__instance.EntityId;
   if(Battle.UnitSystem.TryGetUnit(id,out Squad u)&&u.Identifier==UnitKey)
    Fell(id,u.BattleSlotId,u.Position);
  }
 }
 static void Burst(Corpse dead){
  var center=dead.Position;
  foreach(var (_,other) in Targets()){
   int id=other.EntityId;
   if(id==dead.Id||!Live(other)||deathsThisBattle.Contains(id))continue;
   var pos=other.Position;
   if(!Nearby(pos.X-center.X,pos.Y-center.Y,Blast))continue;
   var dm=Battle.CombatSystem.GetDamageModel(other.DamageModelId);
   if(dm.CurrentHealth<=0)continue;
   bool enemy=Enemy(dead.Slot,other);
   bool ally=other.BattleSlotId==dead.Slot||Battle.BattleParticipantSystem.IsAlly(dead.Slot,other.BattleSlotId);
   if(enemy)Hurt(dead.Id,other,380,9);
   else if(ally&&dm.CurrentHealth<dm.MaxHealth)
    Battle.CombatSystem.ApplyHealing(other.DamageModelId,350,UnitAttachmentTargeting.MainOnly);
  }
 }
 static void Area(Squad u,V dir,bool breath){
  var center=u.Position;int owner=u.EntityId;var side=u.BattleSlotId;
  foreach(var (_,other) in Targets()){
   if(owner==other.EntityId||!Enemy(side,other))continue;
   var pos=other.Position;float x=pos.X-center.X,y=pos.Y-center.Y;
   if(!(breath?Cone(x,y,dir.X,dir.Y):Nearby(x,y,Aura)))continue;
   Hurt(owner,other,breath?95:18,breath?8:7);
  }
 }
 static void Slash(Squad u,int cycle){
  int owner=u.EntityId,target=-1;var center=u.Position;
  float tx=0,ty=0,best=196;
  var combat=Battle.CombatSystem;
  DamageModelId victim=default;
  // Keep the game's choice of target. If several members are locked, use the
  // closest unit and break exact ties by entity ID.
  foreach(var (_,other) in Targets()){
   int id=other.EntityId;
   if(id==owner||!Enemy(u.BattleSlotId,other))continue;
   var p=other.Position;float x=p.X-center.X,y=p.Y-center.Y,d2=x*x+y*y;
   if(Closer(d2,id,best,target)&&Battle.CombatSystem.IsGivenACurrentTarget(owner,WeaponIterationMode.IncludeMembers,
      CombatInteractionType.Melee,other.DamageModelId,false)){
    target=id;victim=other.DamageModelId;tx=x;ty=y;best=d2;
   }
  }
  if(target<0){
   // A building has a damage model but no squad. Melee reach is checked by the
   // native weapon against the structure's hull, not its distant center.
   target=combat.GetCurrentTargetEntityId(owner,WeaponIterationMode.IncludeMembers,CombatInteractionType.Melee,false);
   if(target<0||!Battle.StructureSystem.IsStructure(target,out var sid)||!combat.TryGetDamageModelId(target,out victim))return;
   var p=Battle.StructureSystem.GetStructurePosition(sid);
   tx=p.X-center.X;ty=p.Y-center.Y;
  }
  if(!combat.TryGetDamageModel(victim,out var model)||model.CurrentHealth<=0||
     !Battle.BattleParticipantSystem.IsEnemy(u.BattleSlotId,model.BattleSlotId))return;
  float points=SwordImpact(cycle,hz);
  var weapon=combat.GetWeapon(owner,WeaponIterationMode.IncludeMembers,Sword);
  var cause=DamageCause.Weapon(owner,weapon,Sword,CombatInteractionType.Melee,points);
  combat.ApplyNonHitDamage(victim,points,SwordPen,1,0,ref cause);
  foreach(var (_,other) in Targets()){
   if(other.EntityId==owner||other.EntityId==target||!Enemy(u.BattleSlotId,other))continue;
   var p=other.Position;
   if(!Slice(p.X-center.X,p.Y-center.Y,tx,ty))continue;
   Hurt(owner,other,180,9);
  }
 }
 static Pose Advance(Squad u,State s){
  int id=u.EntityId;
  if(tick>=s.NextAura){Area(u,default,false);s.NextAura=tick+hz;}
  var sys=Battle.AbilitySystem;
  if(sys.HasAbility(AbilityType.MultiStep,id,Bile,out var aid,false)&&
     sys.TryGetAbility(AbilityType.MultiStep,aid,out var ab)&&ab.State==AbilityState.Executing){
   if(s.Cast<0){
    s.Cast=tick;s.AttackStart=-1;s.NextPulse=0;s.Aim=Aim(u.Position,ab.TargetPosition);
   }
   int age=tick-s.Cast;
   while(s.NextPulse<PulseCount&&age>=PulseTick(s.NextPulse,hz)){
    Area(u,s.Aim,true);s.NextPulse++;
   }
   float t=Math.Clamp(age/(hz*CastSeconds),0,1);
   return new(15,t,Math.Clamp(Math.Min(t,1-t)*9,0,1),s.Aim,false,false);
  }
  s.Cast=-1;
  bool melee=Battle.CombatSystem.IsInCombat(id,WeaponIterationMode.IncludeMembers,CombatInteractionType.Melee);
  if(s.AttackStart<0&&melee){s.AttackStart=tick;s.Contact=false;}
  if(s.AttackStart<0)return default;
  var attack=Attack(s.Strikes);
  int duration=SwingTicks(s.Strikes,hz);
  float phase=(tick-s.AttackStart)/(duration-1f);
  if(phase>=1){s.AttackStart=-1;s.Strikes++;return default;}
  if(phase>=attack.contact&&!s.Contact){
   s.Contact=true;
   if(melee)Slash(u,s.Strikes);
  }
  return new(attack.clip,phase,Math.Clamp(Math.Min(phase,1-phase)*10,0,1),default,false,melee);
 }
 static void Compute(Battle battle,int now){
  if(tick<0)hz=Math.Max(1,SimulationConversionUtil.SecondsToTicks(1f));
  tick=now;
  var system=battle._unitSystem;
  if(system==null)return;
  if(expired.Count!=0){
   foreach(int id in expired.Keys.ToArray())if(expired[id]<=tick){
    expired.Remove(id);displays.TryRemove(id,out _);
   }
  }
  targets.Clear();haveTargets=false;
  foreach(int seat in Factory.Seats){
   var slot=(BattleSlotId)seat;
   if(system.GetUnitCountForBattleSlotWithIdentifier(slot,UnitKey)==0)continue;
   bySeat??=new Il2CppSystem.Collections.Generic.List<UnitId>();
   bySeat.Clear();system.GetUnitIds(UnitKey,slot,bySeat);
   for(int j=0;j<bySeat.Count;j++){
    int entity=system.GetUnitEntityId(bySeat[j]);
    if(alive.ContainsKey(entity)||deathsThisBattle.Contains(entity))continue;
    var u=system.GetUnit(bySeat[j]);
    if(!Live(u)||u.Identifier!=UnitKey)continue;
    alive.Add(entity,new State{NextAura=tick+hz});
   }
  }
  if(alive.Count==0&&fallen.Count==0)return;
  // The snapshot isolates chain deaths from this pass. Each new death is handled next tick.
  if(fallen.Count!=0){
   var pending=fallen.Values.ToArray();fallen.Clear();
   foreach(var dead in pending)Burst(dead);
  }
  acting.Clear();acting.AddRange(alive.Keys);
  foreach(int id in acting){
   if(deathsThisBattle.Contains(id)){alive.Remove(id);continue;}
   if(!system.TryGetUnit(id,out Squad u)||u.Identifier!=UnitKey||!Live(u)){
    alive.Remove(id);displays.TryRemove(id,out _);continue;
   }
   if(Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth<=0){Fell(id,u.BattleSlotId,u.Position);continue;}
   if(system.HasMemberInTransit(id)){displays[id]=default;continue;}
   displays[id]=Advance(u,alive[id]);
  }
 }
 [HarmonyPatch(typeof(Battle),nameof(Battle.ComputeTick))]
 static class Clock {
  static void Prefix(Battle __instance,int __0){
   if(!Factory.Active||failed||tick==__0)return;
   try{Compute(__instance,__0);}catch(Exception e){failed=true;Msg.LogError("Great Unclean One combat stopped: "+e);}
  }
 }
}
