namespace KillaKans; internal static class HullSurface { internal static bool Seal(Material mat)
    {
        void Scalar(string name,float value){
            if(mat.HasFloat(name))mat.SetFloat(name,value);
        }
        Scalar("_SurfaceType",0);
        Scalar("_RenderQueueType",1);
        Scalar("_AlphaCutoffEnable",0);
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
        mat.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Geometry;
        bool valid=UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat);
        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ADD_PRECOMPUTED_VELOCITY");
        mat.EnableKeyword("_DISABLE_DECALS");
        mat.EnableKeyword("_DISABLE_SSR");
        mat.SetShaderPassEnabled("DistortionVectors",false);
        mat.SetShaderPassEnabled("TransparentDepthPrepass",false);
        mat.SetShaderPassEnabled("TransparentDepthPostpass",false);
        mat.SetShaderPassEnabled("MotionVectors",true);
        mat.SetShaderPassEnabled("DepthOnly",true);
        mat.SetShaderPassEnabled("GBuffer",true);
        return valid;
    }
}


