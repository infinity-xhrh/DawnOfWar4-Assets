using KingArt.BattleLib.Public.Combat;
using KingArt.BattleLib.Navigation;
using KingArt.BattleLib.Navigation.Steering;
using Squad=KingArt.BattleLib.Entities.Unit;
using Member=KingArt.BattleLib.Entities.IUnitMember;
using Side=KingArt.BattleLib.Factions.BattleSlotId;
using V=Vectrics.Vector2D;
using static WraithKnight.Skills;
namespace WraithKnight;

// Simulation thread owns the trails and modifiers. Render only immutable snapshots.
static class Guide {
 internal const float Width=20,Scale=1.25f,Protection=.70f;
 internal const int Life=96,Grace=48;
 internal readonly record struct Track(int Id,Side Team,V A,V B,int Born);
 internal readonly record struct Echo(int Owner,V Pos,bool Moving);
 internal sealed record View(int Time,Track[] Tracks,Echo[] Units);
 internal static volatile View Visual;
 static readonly List<Track> tracks=new();
 static readonly Dictionary<int,V> last=new();
 static readonly SortedDictionary<int,Boon> affected=new();
 static readonly Dictionary<int,V> samples=new();
 static readonly List<int> stale=new();
 static readonly List<Echo> echoes=new();
 static readonly Il2CppSystem.Collections.Generic.List<int> members=new();
 sealed class Boon{
  public int Expires,Owner;
  public bool Moving;

 }
 internal static void Clear(){changed.Clear();agents.Clear();marching.Clear();foot.Clear();Visual=null;last.Clear();samples.Clear();affected.Clear();tracks.Clear();}
 internal static void Forget(int id)=>last.Remove(id);
 internal static void Walk(Squad u,int t,bool leap){
  int id=u.EntityId;var to=u.Position;
  if(!last.TryGetValue(id,out var a)){last[id]=to;return;}
  var d=Mag(to-a);
  if(d<.82f)return;
  last[id]=to;
  if(!leap&&d>5)return;
  if(d>Leap+Slide+3)return;
  tracks.Add(new(id,u.BattleSlotId,a,to,t));

 }
 internal static bool Inside(V p,V a,V b){
  var v=b-a;float f=Math.Clamp(Dot(p-a,v)/Math.Max(.0001f,Dot(v,v)),0,1);
  var diff=p-(a+v*f);return Dot(diff,diff)<=Width*Width*.25f;
 }
 static readonly SortedSet<SteeringId> agents=new();
 static readonly SortedDictionary<SteeringId,(SteeringState state,float before)> changed=new();
 static readonly SortedDictionary<int,(float Before,int Squad)> marching=new();
 static readonly HashSet<int> foot=new();
 static readonly List<int> leave=new();
 static void Infantry(KingArt.BattleLib.Entities.IUnitMember member){
  if(member==null||member.IsDead||member.IsDying)return;
  var id=member.EntityId;
  if(Battle.NavigationSystem.HasSteeringId(member.NavAgentId,out var aid)){agents.Add(aid);return;}
  if(!Battle.UnitSystem.TryGetModel(id,out var model))return;
  foot.Add(id);
  float original=model.MotionSpeedScale;
  if(marching.TryGetValue(id,out var old)&&old.Squad==model.UnitEntityId&&Math.Abs(original-old.Before*Scale)<.0001f)return;
  if(original<=0||!float.IsFinite(original))return;
  marching[id]=(original,model.UnitEntityId);
  model.SetSpeedScale(original*Scale);

 }
 static void ClearFoot(){
  leave.Clear();foreach(var m in marching)if(!foot.Contains(m.Key))leave.Add(m.Key);
  foreach(var id in leave){
   var old=marching[id];marching.Remove(id);
   if(Battle.UnitSystem.TryGetModel(id,out var model)&&model.UnitEntityId==old.Squad&&Math.Abs(model.MotionSpeedScale-old.Before*Scale)<.0001f){
    model.SetSpeedScale(old.Before);

   }
  }
 }
 static void Collect(int id){
  if(Battle.NavigationSystem.HasSteeringId(id,out var agent))agents.Add(agent);
 }
 // Apply once between the navigation plan and integration, never changing a shared unit stat.
 [HarmonyPatch(typeof(NavigationSystem),"PlanSteering")]
 static class Speed {
  static void Prefix(NavigationSystem __instance){
   if(!Factory.Active||agents.Count==0||disabled)return;
   Restore();
   try{
    var pool=__instance._steering;
    foreach(var id in agents){
     if(!pool.TryGetActive(id,out var state)||state==null)continue;
     var orig=state.MotionSpeed;
     if(orig<=0||!float.IsFinite(orig))continue;
     changed[id]=(state,orig);
     state._MotionSpeed_k__BackingField=orig*Scale;

    }
   }catch(Exception e){Restore();Msg.LogError("Guide speed "+e);disabled=true;}
  }
 }
 [HarmonyPatch(typeof(NavigationSystem),"IntegrateSteering")]
 static class EndSpeed{
  static void Postfix(){if(Factory.Active)Restore();}
 }
 static void Restore(){
  foreach(var p in changed.Values){
   if(MathF.Abs(p.state.MotionSpeed-p.before*Scale)<.0001f)p.state._MotionSpeed_k__BackingField=p.before;
  }
  changed.Clear();
 }
 internal static bool Cover(int unit)=>affected.TryGetValue(unit,out var b)&&b.Moving;
 static bool disabled;static int stamp;
 internal static void Reset(){
  try{Restore();foot.Clear();if(marching.Count!=0&&Battle.Instance!=null&&Battle.UnitSystem!=null)ClearFoot();}
  catch(Exception ex){Msg.LogWarning("Guide release "+ex.Message);}
  finally{disabled=false;Clear();sorted.Clear();squads.Clear();}
 }
 static readonly List<int> squads=new();
 static readonly List<Member> sorted=new();

 internal static void Step(int t){
  if(disabled)return;
  try{Apply(t);}catch(Exception e){
   disabled=true;Msg.LogError("Guide "+e);

   foot.Clear();ClearFoot();Clear();
  }
 }
 static void Apply(int t){
  stamp=t;agents.Clear();foot.Clear();
  int n=0;while(n<tracks.Count&&t-tracks[n].Born>=Life)n++;
  if(n>0)tracks.RemoveRange(0,n);
  if(tracks.Count==0&&affected.Count==0){ClearFoot();Visual=null;samples.Clear();return;}
  echoes.Clear();
  squads.Clear();
  foreach(var key in Battle.UnitSystem.GetUnitIds()){
   var actor=Battle.UnitSystem.GetUnit(key);
   if(actor!=null&&!actor.SyncIsInReserve&&!actor.IsMarkedForDelayedDeath)squads.Add(actor.EntityId);
  }
  squads.Sort();
  foreach(int id in squads){
   if(!Battle.UnitSystem.TryGetUnit(id,out Squad u)||u==null)continue;
   var p=u.Position;
   bool moving=samples.TryGetValue(id,out var prev)&&Mag(p-prev)>.014f;
   samples[id]=p;
   affected.TryGetValue(id,out var b);
   for(int j=tracks.Count-1;j>=0;j--){
    var line=tracks[j];
    if(!Inside(p,line.A,line.B))continue;
    if(!line.Team.Equals(u.BattleSlotId)&&!Battle.BattleParticipantSystem.IsAlly(line.Team,u.BattleSlotId))continue;
    if(b==null){
     affected[id]=b=new();

    }
    b.Owner=line.Id;b.Expires=t+Grace;break;
   }
   if(b==null||t>=b.Expires)continue;
   b.Moving=moving;
   Collect(id);
   members.Clear();Battle.UnitSystem.TryGetMemberIds(id,members);
   for(int j=0;j<members.Count;j++)Collect(members[j]);
   var ms=u.Members;
   sorted.Clear();
   for(int j=0;j<ms.Count;j++){var part=ms[j];if(part!=null)sorted.Add(part);}
   sorted.Sort((a,b)=>a.EntityId.CompareTo(b.EntityId));
   foreach(var part in sorted)Infantry(part);
   sorted.Clear();
   echoes.Add(new(b.Owner,p,moving));

  }
  stale.Clear();
  foreach(var kv in affected)if(t>=kv.Value.Expires)stale.Add(kv.Key);
  foreach(var id in stale){
   affected.Remove(id);

  }
  ClearFoot();Visual=new(t,tracks.ToArray(),echoes.ToArray());
 }
}
[HarmonyPatch(typeof(DamageModel),"ApplyDamageTypeResistance")]
static class CoverFire{
 static void Postfix(DamageModel __instance,ref float __0,DamageCause.DamageType __1){
  if(!Factory.Active||__1!=DamageCause.DamageType.WeaponRanged||!Guide.Cover(__instance.EntityId))return;

  __0*=Guide.Protection;
 }
}
