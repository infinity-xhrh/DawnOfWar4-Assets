using System.Collections.Concurrent;
using Assets.Code.Gameplay.Vehicles;
using KingArt.Audio;
using KingArt.Events;
namespace WraithKnight;

// Suppresses all audio owned by the replaced Redemptor Dreadnought / Castellan
// weapon donors (VO shouts, footsteps, engine rumble, idle noises, stock sources).
static class Silence {
 static readonly ConcurrentDictionary<int,byte> ids=new();

 static void Note(string kind,int id){}

 internal static void Track(int unitId,int vehicleId){
  if(unitId>0)ids[unitId]=1;
  if(vehicleId>0)ids[vehicleId]=1;
 }
 internal static bool IsOurs(int id)=>id>0&&ids.ContainsKey(id);
 internal static bool IsOurShout(ShoutDatabase.Result r)=>
  r!=null&&(IsOurs(r.EntityId)||r.FullIdentifier==UnitKey||r.FullIdentifier==VehicleKey);
 internal static void Clear(){ids.Clear();

 }
 internal static void MuteStockSources(Transform root,Transform body){
  if(root==null)return;
  foreach(var src in root.GetComponentsInChildren<AudioSource>(true)){
   if(src==null)continue;
   if(body!=null&&src.transform.IsChildOf(body))continue;
   src.mute=true;src.volume=0f;src.playOnAwake=false;src.Stop();src.enabled=false;
   Note("AudioSource:"+src.name,0);
  }
 }
 [HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.StartAudio))]
 static class MuteStartAudio{
  static bool Prefix(VehicleVisualPuppet __instance){
   if(!Factory.Active||__instance==null||!Factory.Ours(__instance.Identifier))return true;
   Track(__instance.UnitEntityId,__instance.EntityId);
   Note("StartAudio",__instance.EntityId);return false;
  }
 }
 [HarmonyPatch(typeof(UnitMovementsSoundModule),"HandleWalkerFootGrounded")]
 static class MuteFootsteps{
  static bool Prefix(WalkerFootGroundedEvent __0){
   if(!Factory.Active||__0==null||!IsOurs(__0.MemberEntityId))return true;
   Note("Footstep",__0.MemberEntityId);return false;
  }
 }
 [HarmonyPatch(typeof(UnitMovementsSoundModule),"RegisterEntity")]
 static class MuteMoveReg{
  static bool Prefix(int __0,int __1){
   if(!Factory.Active||!(IsOurs(__0)||IsOurs(__1)))return true;
   Note("MoveRegister",__1);return false;
  }
 }
 [HarmonyPatch(typeof(UnitMovementsSoundModule),"OnStartMoving")]
 static class MuteMoveStart{
  static bool Prefix(int __0,int __1){
   if(!Factory.Active||!(IsOurs(__0)||IsOurs(__1)))return true;
   Note("MoveStart",__1);return false;
  }
 }
 [HarmonyPatch(typeof(VehicleEngineSoundModule),"RegisterEntity")]
 static class MuteEngineReg{
  static bool Prefix(int __0,int __1){
   if(!Factory.Active||!(IsOurs(__0)||IsOurs(__1)))return true;
   Note("VehicleEngine",__1);return false;
  }
 }
 [HarmonyPatch(typeof(ModelEngineSoundModule),"RegisterEntity")]
 static class MuteModelEngineReg{
  static bool Prefix(int __0,int __1){
   if(!Factory.Active||!(IsOurs(__0)||IsOurs(__1)))return true;
   Note("ModelEngine",__1);return false;
  }
 }
 [HarmonyPatch(typeof(UnitIdleSoundModule),"MaybeStartUnitIdleTracking")]
 static class MuteIdle{
  static bool Prefix(int __0){
   if(!Factory.Active||!IsOurs(__0))return true;
   Note("UnitIdle",__0);return false;
  }
 }
 [HarmonyPatch(typeof(ShoutDirector),"RequestPlayEntityShout")]
 static class MuteShout{
  static bool Prefix(ShoutDatabase.Result __0,ref bool __result){
   if(!Factory.Active||!IsOurShout(__0))return true;
   Note("Shout:"+__0.ShoutId,__0.EntityId);__result=false;return false;
  }
 }
}
