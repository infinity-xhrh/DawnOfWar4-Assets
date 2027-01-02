using System.Collections.Concurrent;
using KingArt.BattleLib.Public.Combat;
using V=Vectrics.Vector2D;
using Squad=KingArt.BattleLib.Entities.Unit;
namespace WraithKnight;

internal sealed record State(int Tick,int Side,int Q,int W,int E,int Mode,int Start,V Origin,V Point,V Dir,V End,int Rift,V Center,float HP,int Fired,V Victim,V Heading) {
 internal int Remain(int i)=>Math.Max(0,(i==1?Q:i==2?W:E)-Tick);
 internal float Age=>(Tick-Start)/16f;
 internal float Vortex=>(Tick-Rift)/16f;
}
[HarmonyPatch(typeof(Battle),nameof(Battle.ExecuteTick))]
static class Skills {
 internal const float Leap=70.875f,Min=21.2625f,Slide=42.525f,Length=37.2f,Half=3.75f,Reach=56.7f,Radius=21.2625f,Land=11.34f;
 internal static readonly ConcurrentDictionary<int,State> Status=new();
 static readonly SortedSet<int> Watch=new();
 static readonly List<int> roster=new();
 static readonly List<KingArt.BattleLib.Factions.BattleSlotId> seats=new();
 static int priorCount=-1;
 internal static void Created(int id){
  if(!Factory.Active||id<=0)return;
  lock(gate){if(Factory.Active)Watch.Add(id);}
 }
 static void Recover(Battle battle,int tick){
  if(seats.Count==0&&battle?._battleSetup?.Slots!=null){
   foreach(var s in battle._battleSetup.Slots)if(s!=null)seats.Add(s.BattleSlotId);
   seats.Sort((x,y)=>((int)x).CompareTo((int)y));
  }
  // A scripted spawn or a restored match can omit the normal spawn callback.
  // Query a native count per seat. Only enumerate units on a change or infrequent audit.
  var units=Battle.UnitSystem;if(units==null)return;
  int count=0;
  foreach(var seat in seats)count+=units.GetUnitCountForBattleSlotWithIdentifier(seat,UnitKey);
  if(count==priorCount&&tick%90!=1)return;
  priorCount=count;
  if(count==0&&tick%90!=1)return;
  foreach(var key in units.GetUnitIds()){
   var unit=units.GetUnit(key);
   if(unit!=null&&unit.Identifier==UnitKey)Watch.Add(unit.EntityId);
  }
 }
 internal static void Spawned(Squad unit){
  if(!Factory.Active||unit==null||unit.Identifier!=UnitKey)return;
  Created(unit.EntityId);
 }
 static readonly Dictionary<int,Actor> actors=new();
 static readonly object gate=new();
 internal static void Clear(){lock(gate){seats.Clear();priorCount=-1;Webway.Clear();Guide.Reset();actors.Clear();Orders.Clear();Watch.Clear();roster.Clear();Status.Clear();}}
 internal static void Queue(int actor,int side,int action,Vector3 p)=>Orders.Send(actor,side,action,p);
 internal static float Mag(V v)=>MathF.Sqrt(v.X*v.X+v.Y*v.Y);
 internal static float Dot(V a,V b)=>a.X*b.X+a.Y*b.Y;
 internal static V Dir(V a)=>a/Math.Max(.0001f,Mag(a));
 internal static Vector3 World(V a,float h)=>new Vector3(a.X,h,-a.Y);
 static bool Get(int id,out Squad u)=>Battle.UnitSystem.TryGetUnit(id,out u)&&u!=null&&u.Identifier==UnitKey;
 static float Health(Squad u)=>Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth;
 static void Postfix(Battle __instance,int __0){
  if(!Factory.Active)return;
  lock(gate){
   if(!Factory.Active)return;
   try{
    Recover(__instance,__0);
    Webway.Step(__0);
    roster.Clear();roster.AddRange(Watch);
    foreach(int id in roster){
     if(!Get(id,out var u)||u.IsMarkedForDelayedDeath||Health(u)<=0){Watch.Remove(id);Status.TryRemove(id,out _);Guide.Forget(id);Webway.Gone(id);actors.Remove(id);continue;}
     if(!actors.TryGetValue(id,out var a))actors[id]=a=new Actor();
     if(Webway.Check(u,__0)){Status.TryRemove(id,out _);continue;}
     a.Update(u,__0);Guide.Walk(u,__0,Status[id].Mode==1);
    }
    Guide.Step(__0);

    // Keep the game's execution order across casts, reserve cards and keyboard orders.
    while(Orders.Take(out var o)){
     if(!Get(o.Actor,out var u)||(int)u.BattleSlotId!=o.Side||u.IsMarkedForDelayedDeath||Health(u)<=0)continue;
     if(o.Action>=OrderRules.Leave){Webway.Receive(u,o,__0);continue;}
     if(!u.SyncIsInReserve&&!Webway.Busy(o.Actor)&&actors.TryGetValue(o.Actor,out var a))a.Cast(u,__0,o.Action,o.Point);
    }
   }catch(Exception ex){Msg.LogError("Skill simulation "+ex);Watch.Clear();Orders.Clear();Status.Clear();actors.Clear();}
  }
 }
 sealed class Actor{
  int start=-1000,mode,rift=-1000,fired=-1000;V victim;
  readonly int[] cd=new int[4];
  V origin,point,dir,end,center;
  readonly HashSet<int> swept=new();
  readonly Il2CppSystem.Collections.Generic.List<int> members=new();
  readonly List<int> ordered=new();
  void Publish(Squad u,int t){
   V heading=default;
   if(mode==0&&Battle.NavigationSystem.TryGetPathTarget(u.PathId,out V goal))heading=goal-u.Position;
   Status[u.EntityId]=new(t,(int)u.BattleSlotId,cd[1],cd[2],cd[3],mode,start,origin,point,dir,end,rift,center,Health(u),fired,victim,heading);
  }
  internal void Cast(Squad u,int t,int action,V p){
   if(mode!=0||action<1||action>3||cd[action]>t||!float.IsFinite(p.X)||!float.IsFinite(p.Y))return;
   origin=u.Position;
   float d=Mag(p-origin);if(d<.15f)return;
   dir=Dir(p-origin);
   if(action==1){
    point=Battle.NavigationSystem.LegalizePosition(origin+dir*Math.Clamp(d,Min,Leap),false);
    if(Mag(point-origin)>Leap+1||Mag(point-origin)<Min-1){
     bool found=false;
     for(int j=0;j<12&&!found;j++){
      var candidate=Battle.NavigationSystem.LegalizePosition(origin+dir*(Min+1+j*3.8f),false);
      float span=Mag(candidate-origin);
      if(span>=Min-1&&span<=Leap&&Dot(Dir(candidate-origin),dir)>.92f){point=candidate;found=true;}
     }
     if(!found){Info("No safe landing");return;}
    }
    dir=Dir(point-origin);
    end=point;
    for(int j=1;j<=20;j++){
     V probe=point+dir*(Slide*j/20f);
     V legal=Battle.NavigationSystem.LegalizePosition(probe,false);
     if(Mag(legal-probe)>1.6f)break;
     end=legal;
    }
    if(Mag(end-point)>Slide+2)end=point;
    swept.Clear();
   }else if(action==2){point=end=origin+dir*Length;}
   else {point=end=origin+dir*Math.Min(d,Reach);center=point;rift=t+21;}
   mode=action;start=t;cd[action]=t+16*(action==1?45:action==2?60:40);
   Battle.OrderSystem.CancelAllOrders(u.EntityId);
   Battle.UnitSystem.StopUnitPath(u.UnitId);
   Battle.UnitSystem.StopUnitMovement(u.UnitId);
   Battle.CombatSystem.DisableWeapons(u.EntityId,WeaponIterationMode.IncludeMembers,CombatInteractionType.Ranged);
   Publish(u,t);
   Info($"Cast {u.EntityId} skill={mode} tick={t} from {origin} to {point} end {end}");
  }
  static void Hit(Squad src,Squad victim,float value,string label){
   var dm=Battle.CombatSystem.GetDamageModel(victim.DamageModelId);
   if(dm.CurrentHealth<=0)return;
   var cause=DamageCause.NonVisual(src.EntityId);

   dm.ApplyDamage(value,10,0,DamageFlags.InvulnerabilitySaveAsDamageReduction,ref cause);

  }
  internal void Update(Squad u,int t){
   int n=t-start,r=t-rift;
   bool land=mode==1&&n==40,slide=mode==1&&n>40&&n<=56,beam=mode==2&&n>=48&&n<76&&(n-48)%4==0,field=r>=0&&r<80;
   if(mode!=0){
    if(n>=(mode==1?62:mode==2?96:34)){Battle.CombatSystem.EnableWeapons(u.EntityId,WeaponIterationMode.IncludeMembers,CombatInteractionType.Ranged);mode=0;}
    else {
     Battle.UnitSystem.StopUnitMovement(u.UnitId);
     if((mode!=1||n<40)&&Mag(u.Position-origin)>.25f)Battle.UnitSystem.Teleport(u.UnitId,origin,dir);
    }
   }
   if(land||slide){
    float f=(n-40)/16f;
    var p=point+(end-point)*(f*(2-f));
    var valid=Battle.NavigationSystem.LegalizePosition(p,false);
    if(Mag(valid-p)<4)Battle.UnitSystem.Teleport(u.UnitId,valid,dir);

   }

   if(land||slide||beam||field){
    float radius=Radius*Math.Clamp((r+1)/64f,.07f,1);
    var others=new List<int>();
    foreach(var key in Battle.UnitSystem.GetUnitIds()){
     var e=Battle.UnitSystem.GetUnit(key);
     if(e!=null&&e.EntityId!=u.EntityId&&Battle.BattleParticipantSystem.IsEnemy(u.BattleSlotId,e.BattleSlotId))others.Add(e.EntityId);
    }
    others.Sort();
    int slideTarget=-1;float closest=62;
    foreach(int id in others){
     if(!Battle.UnitSystem.TryGetUnit(id,out Squad e)||Health(e)<=0)continue;
     var v=e.Position;
     if(slide&&(n==43||n==50)){
      var diff=v-u.Position;float distance=Mag(diff);
      if(distance>9&&distance<closest&&Dot(Dir(diff),dir)>.33f){slideTarget=id;closest=distance;}
     }
     if(field&&Mag(center-v)<radius){
      members.Clear();
      Battle.UnitSystem.TryGetMemberIds(id,members);
      bool heavy=e.HasVehicleMember();
      ordered.Clear();
      for(int mi=0;mi<members.Count;mi++)ordered.Add(members[mi]);
      ordered.Sort();
      foreach(int member in ordered){
       var nav=Battle.NavigationSystem;
       if(nav.HasSteeringId(member,out var steer))nav.AddSlowdown(steer,heavy?.5f:.84f);
       if(heavy||!Battle.SpatialSystem.TryGetPosition(member,out var position))continue;
       V toward=center-position;
       float d=Mag(toward);
       if(d<=1.6f||d>Radius+5)continue;
       var dest=nav.LegalizePosition(position+Dir(toward)*Math.Min(.86f,d-1.45f),false);
       if(Mag(dest-position)>1.35f||Mag(dest-center)>=d)continue;
       Battle.UnitSystem.TeleportMember(member,dest,Dir(toward));

      }

     }
     if(beam){
      var rel=v-origin;float along=Dot(rel,dir);
      if(along>=0&&along<=Length&&Math.Abs(rel.X*dir.Y-rel.Y*dir.X)<=Half)Hit(u,e,300,"Beam");
     }else if(land&&Mag(v-point)<=Land)Hit(u,e,120,"Land");
     else if(slide&&Mag(v-u.Position)<=4.6f&&swept.Add(id))Hit(u,e,30,"Slide");
    }
    if(slideTarget>=0&&Battle.UnitSystem.TryGetUnit(slideTarget,out Squad enemy)&&Health(enemy)>0){
     fired=t;victim=enemy.Position;Hit(u,enemy,65,"Slide cannon");
    }
   }
   Publish(u,t);
  }
 }
}

// Registration is tied to the simulation, including a restored unit.
// An invisible, delayed or failed model must never postpone its initial gate.
[HarmonyPatch(typeof(Squad),nameof(Squad.FinishedSpawning))]
static class Born {
 static void Postfix(Squad __instance)=>Skills.Spawned(__instance);
}
[HarmonyPatch(typeof(Squad),nameof(Squad.FinishDeserialization))]
static class Restored {
 static void Postfix(Squad __instance)=>Skills.Spawned(__instance);
}

[HarmonyPatch(typeof(KingArt.BattleLib.Combat.UnitSystem),nameof(KingArt.BattleLib.Combat.UnitSystem.CreateVehicle))]
static class VehicleBorn {
 static void Postfix(KingArt.BattleLib.Entities.Vehicle __result){
  if(Factory.Active&&__result!=null&&Factory.Ours(__result.Identifier))Skills.Created(__result.UnitEntityId);
 }
}
