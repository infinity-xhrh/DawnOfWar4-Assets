using UnityEngine;
namespace KhorneUnits;

internal static class HullSurface
{
    // Rendering layers share lighting, decal and game-specific stencil filters.
    // Preserve lighting and outline bits. Exclude only the ground groups.
    // Queue reported by both DoW/Models driver materials on game build
    // 7153.120364. Generic Geometry (2000) lets terrain tracks cover the hull.
    internal const int VehicleQueue = 2225;
    static uint vehicle,ground;
    static bool loaded;
    internal static uint VehicleLayers(uint source)
    {
        if(!loaded){
            vehicle=1u<<7;
            ground=(1u<<6)|(1u<<10)|(1u<<11);
            // 7153.120364 TagManager: Vehicles=7, Subterrain=6, Floor=10, Floor ManMade=11.
            loaded=true;
            Plugin.Msg.LogInfo($"Hull rendering layers 0x{source:X} -> 0x{Filter(source,vehicle,ground):X}, excluding ground 0x{ground:X}.");
        }
        return Filter(source,vehicle,ground);
    }
    internal static uint Filter(uint source,uint vehicles,uint terrain)=>(source|vehicles)&~terrain;

    // All writes apply to the private HDRP/Lit variants. Configure first so
    // HDRP derives matching depth/MV stencil masks during material validation.
    internal static bool Seal(Material mat,bool cutout)
    {
        void Scalar(string name,float value){
            if(mat.HasFloat(name))mat.SetFloat(name,value);
        }
        Scalar("_SurfaceType",0);
        Scalar("_RenderQueueType",1);
        // Wings and torn cloth use the source alpha test with opaque depth.
        Scalar("_AlphaCutoffEnable",cutout?1:0);
        Scalar("_AlphaCutoff",.47f);
        Scalar("_DoubleSidedEnable",cutout?1:0);
        Scalar("_DoubleSidedNormalMode",1);
        Scalar("_ZWrite",1);
        Scalar("_SrcBlend",1);
        Scalar("_DstBlend",0);
        Scalar("_AlphaSrcBlend",1);
        Scalar("_AlphaDstBlend",0);
        Scalar("_SupportDecals",0);
        Scalar("_ReceivesSSR",0);
        Scalar("_ReceivesSSRTransparent",0);
        Scalar("_AddPrecomputedVelocity",0);
        Scalar("_DepthOffsetEnable",0);
        Scalar("_RefractionModel",0);
        Scalar("_DistortionEnable",0);
        Scalar("_TransparentDepthPrepassEnable",0);
        Scalar("_TransparentDepthPostpassEnable",0);
        Scalar("_TransparentZWrite",0);
        mat.SetOverrideTag("RenderType","Opaque");
        bool valid=UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat);
        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if(cutout)mat.EnableKeyword("_ALPHATEST_ON");else mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ADD_PRECOMPUTED_VELOCITY");
        mat.EnableKeyword("_DISABLE_DECALS");
        mat.EnableKeyword("_DISABLE_SSR");
        mat.SetShaderPassEnabled("DistortionVectors",false);
        mat.SetShaderPassEnabled("TransparentDepthPrepass",false);
        mat.SetShaderPassEnabled("TransparentDepthPostpass",false);
        mat.SetShaderPassEnabled("MotionVectors",true);
        mat.SetShaderPassEnabled("DepthOnly",true);
        mat.SetShaderPassEnabled("GBuffer",true);
        // HDRP validation can normalise queue settings. Set the final queue
        // on every private variant, including emission and quality reloads.
        mat.renderQueue=VehicleQueue;
        if(mat.renderQueue!=VehicleQueue)
            throw new InvalidOperationException("Vehicle render queue was not applied to "+mat.name);
        return valid;
    }
}
