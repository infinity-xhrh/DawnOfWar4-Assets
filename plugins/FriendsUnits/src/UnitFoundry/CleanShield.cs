using HarmonyLib;
using UnityEngine;
using U=UnityEngine.Object;
using View=Assets.Code.Entities.Shielding.ShieldingSystemService.ShieldedAreaRepresentation;

namespace UnitFoundry;

// Keep the native animation, damage flashes, shield pool and fog handling.
// Swap only refractive material slots owned by this particular shield instance.
internal sealed class CleanShield
{
    static readonly Dictionary<IntPtr,CleanShield> live=new();
    static readonly string[] Warp={"_Distortion","_DistortionEnable","_DistortionScale","_Distortion_Blur",
        "_Distortion_Intensity","_Distortion_On_Off","_Distortion_Strength","_RefractionStrength","_RefractionModel"};
    readonly List<(Renderer renderer,int index,Material stock,Material local)> slots=new();
    readonly Transform effect;
    ShieldRim band;
    int countdown;
    bool failed;
    readonly int unit;

    CleanShield(Transform effect,View view)
    {
        this.effect=effect;
        unit=view.OwnerEntityId;
        Plugin.Msg.LogInfo($"Shield view {unit}, radius {view.Radius}, hp {view.Health}/{view.MaxHealth}, effect {effect.name}.");
    }
    void Patch()
    {
        int inspected=0;
        foreach(var renderer in effect.GetComponentsInChildren<Renderer>(true))
        {
            if(renderer==null)continue;
            var materials=renderer.sharedMaterials;
            bool change=false;
            for(int i=0;i<materials.Length;i++)
            {
                var src=materials[i];
                if(src==null)continue;
                inspected++;
                if(slots.Any(x=>x.local==src) || !Warp.Any(name=>name!="_RefractionModel" && src.HasProperty(name)))continue;
                if(band==null && (renderer.name=="Sphere" || src.name.Contains("Shield_AMD_Large"))){
                    var filter=renderer.GetComponent<MeshFilter>();
                    if(filter!=null && filter.sharedMesh!=null)band=new ShieldRim(filter);
                    else Plugin.Msg.LogWarning("No shield mesh filter on "+renderer.name);
                }
                var local=new Material(src){name=src.name+" | Mork field",hideFlags=HideFlags.DontSave};
                foreach(var prop in Warp)
                    if(local.HasProperty(prop))local.SetFloat(prop,0f);
                if(local.HasProperty("_DepthsFadeSize"))local.SetFloat("_DepthsFadeSize",4.8f);
                if(local.HasProperty("_SupportDecals"))local.SetFloat("_SupportDecals",0);
                local.EnableKeyword("_DISABLE_DECALS");
                local.DisableKeyword("_DISTORTION_ON");
                local.SetShaderPassEnabled("DistortionVectors",false);
                local.SetShaderPassEnabled("Distortion",false);
                local.SetShaderPassEnabled("TransparentDepthPrepass",false);
                local.SetShaderPassEnabled("TransparentDepthPostpass",false);
                if(local.HasProperty("_ZWrite"))local.SetFloat("_ZWrite",0);
                if(local.HasProperty("_TransparentZWrite"))local.SetFloat("_TransparentZWrite",0);
                if(local.HasProperty("_TransparentDepthPrepassEnable"))local.SetFloat("_TransparentDepthPrepassEnable",0);
                if(local.HasProperty("_TransparentDepthPostpassEnable"))local.SetFloat("_TransparentDepthPostpassEnable",0);
                slots.Add((renderer,i,src,local));
                materials[i]=local;
                change=true;
                var old=src.HasProperty("_Distortion")?src.GetFloat("_Distortion"):-1f;
                var now=local.HasProperty("_Distortion")?local.GetFloat("_Distortion"):-1f;
                Plugin.Msg.LogInfo($"Shield {unit}: {renderer.name} {src.name} distortion {old} -> {now}, pass={local.GetShaderPassEnabled("DistortionVectors")}, stock unchanged.");
            }
            if(change)renderer.sharedMaterials=materials;
        }
        if(slots.Count==0 && !warned){
            warned=true;
            Plugin.Msg.LogWarning($"Shield {unit} waiting for distortion material, inspected {inspected}.");
        }
    }
    bool warned;
    void Restore()
    {
        band?.Return();band=null;
        foreach(var slot in slots)
        {
            try{
                if(slot.renderer!=null)
                {
                    var materials=slot.renderer.sharedMaterials;
                    if(slot.index<materials.Length && materials[slot.index]==slot.local)
                    {
                        materials[slot.index]=slot.stock;
                        slot.renderer.sharedMaterials=materials;
                    }
                }
                if(slot.local!=null)U.Destroy(slot.local);
            }catch(Exception e){Plugin.Msg.LogWarning("Shield material release "+e.Message);}
        }
        slots.Clear();
    }
    internal static void Sync(View view,Vector3 center)
    {
        var key=view.Pointer;
        var pooled=view._pooledEffect;
        if(pooled==null){Release(view);return;}
        var root=pooled.transform;
        root.position=center;
        if(!live.TryGetValue(key,out var state) || state.effect!=root){
            state?.Restore();
            state=new CleanShield(root,view);
            live[key]=state;
        }
        if(state.failed || --state.countdown>0)return;
        try{
            state.Patch();
            state.countdown=state.slots.Count==0?25:120;
        }catch(Exception e){state.failed=true;state.Restore();Plugin.Msg.LogError(e);}
    }
    internal static void Release(View view)
    {
        if(live.Remove(view.Pointer,out var binding))binding.Restore();
    }
    internal static void Clear()
    {
        foreach(var binding in live.Values)binding.Restore();
        live.Clear();
    }
}

[HarmonyPatch(typeof(View),nameof(View.DestroyVisualization))]
static class ReturnShieldEffect
{
    static void Prefix(View __instance)=>CleanShield.Release(__instance);
}
[HarmonyPatch(typeof(View),nameof(View.DeInit))]
static class RemoveShieldView
{
    static void Prefix(View __instance)=>CleanShield.Release(__instance);
}

