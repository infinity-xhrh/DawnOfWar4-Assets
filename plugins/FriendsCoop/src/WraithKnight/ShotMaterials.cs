using UnityEngine.Rendering.HighDefinition;
using KingArt.VisualWeapon;
using KingArt.VFX;
using static System.MathF;
namespace WraithKnight;
// Clone before changing any visual asset. The weapon and projectile simulation objects stay intact.
static class ShotVisuals {
 static ImpactVFXAssignment Empty(ImpactVFXAssignment source){
  if(source==null)return null;
  var copy=U.Instantiate(source);
  if(copy==null||copy.Pointer==source.Pointer)throw new InvalidOperationException("Shared VFX");
  copy.ImpactAssignments=new ImpactMaterialAssignment[0];
  return copy;
 }
 internal static void Isolate(WeaponSharedData w,ProjectileData round,string key){
  var template=w.VisualWeapon;
  if(template==null)return;
  try{
   var visual=U.Instantiate(template);
   if(visual==null||visual.Pointer==template.Pointer)throw new InvalidOperationException("Shared weapon FX");
   visual.name="WK local "+key;
   visual.ShurikenWeaponEffectConfigs=new WeaponEffectConfig[0];
   visual.VFXGraphWeaponEffectConfigs=new WeaponEffectConfig[0];
   visual._shurikenWeaponEffectConfigs=null;
   visual._visualEffectWeaponEffects=null;
   visual.ShurikenImpactEffectsAssignments=Empty(template.ShurikenImpactEffectsAssignments);
   visual.VisualEffectImpactAssignments=Empty(template.VisualEffectImpactAssignments);
   visual.AdditionalImpactChance=0;
   visual.DecalImpactAssignments=Empty(template.DecalImpactAssignments);
   visual.DecalVFXAssignments=null;
   var quiet=Empty(round.ShurikenImpactEffectAssignment);
   w.VisualWeapon=visual;
   round.ShurikenImpactEffectAssignment=quiet;
   round.DecalEffect=Empty(round.DecalEffect);round.DecalVFXAssignments=null;
   Info("Local cannon visuals "+key);
  }catch(Exception ex){Msg.LogWarning("Kept native weapon visuals "+ex.Message);}
 }
}
