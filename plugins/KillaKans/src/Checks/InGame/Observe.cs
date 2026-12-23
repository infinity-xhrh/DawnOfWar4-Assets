using Assets.Code.Gameplay.Vehicles;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.GameCore;
using KingArt.GameLib;
using UnityEngine;

namespace KanSurfaceVerification;

// Optional diagnostic assembly, excluded from the plugin and ZIP. Only reads
// renderers in a local match the player has already started.
[BepInPlugin("local.orks.kan.surfacecheck","Kan Surface Check","1.0.1")]
[BepInDependency("local.orks.killakans")]
public sealed class Observe:BasePlugin {
 static BepInEx.Logging.ManualLogSource msg;
 static int ticks;
 public override void Load(){
  msg=Log;
  new Harmony("local.orks.kan.surfacecheck").Patch(AccessTools.Method(typeof(VehicleSystem),"Interpolate"),postfix:new HarmonyMethod(typeof(Observe),nameof(Postfix)));
 }
 static void Postfix(VehicleSystem __instance){
  if(++ticks%120!=0)return;
  var g=ServiceLocator.GetService<Game>();
  if(g==null||!g.IsBattleRunning||g.IsMultiplayerGame||g.State.ToString()!="LocalPlaying")return;
  foreach(var pair in __instance._puppetsByEntityId){
   var p=pair.Value;
   if(p==null||!p.IsVisible||p.Model==null||p.Identifier?.StartsWith("ork_killakan_",StringComparison.Ordinal)!=true)continue;
   var model=p.Model.transform.Find("Killa Kan");
   if(model==null||!model.gameObject.activeInHierarchy)continue;
   int n=0,bad=0;
   foreach(var r in model.GetComponentsInChildren<Renderer>(true)){
    var mat=r.sharedMaterial;
    if(mat==null||mat.name!="Kan | red enamel"||mat.renderQueue!=2225||mat.GetFloat("_ZWrite")!=1||
       mat.GetFloat("_SupportDecals")!=0||(r.renderingLayerMask&3136u)!=0||(r.renderingLayerMask&128u)==0)bad++;
    n++;
   }
   msg.LogInfo($"Kan {p.EntityId} renderers={n} queue/depth/layer mismatches={bad}");
  }
 }
}
