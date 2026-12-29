// Tiny doubles for the exact HDRP state mutated by Lease. Testing on hydrated
// value types here verifies both levels of the get / edit / assign-back pattern.
// No file under tests/ becomes part of the plugin.
using System;
namespace UnityEngine
{
    class Handle
    {
        public string name="Double";
        public nint Pointer=12;
        public bool Alive=true;
        public static implicit operator bool(Handle h) => h.Alive;
    }
    sealed class Camera : Handle
    {
        public int pixelWidth=2560,pixelHeight=1440;
    }
}
namespace UnityEngine.Rendering
{
    struct BitArray128 { public ulong data1,data2; }
    enum DynamicResolutionType { Hardware, Software }
    enum DynamicResUpscaleFilter { Bilinear, CatmullRom }
    sealed class GlobalDynamicResolutionSettings
    {
        public bool enabled,forceResolution;
        public float minPercentage=75,maxPercentage=100,forcedPercentage=95;
        public DynamicResolutionType dynResType;
        public DynamicResUpscaleFilter upsampleFilter;
        public GlobalDynamicResolutionSettings Copy() => (GlobalDynamicResolutionSettings)MemberwiseClone();
    }
}
namespace UnityEngine.Rendering.HighDefinition
{
    using UnityEngine.Rendering;
    sealed class Config
    {
        private GlobalDynamicResolutionSettings d=new();
        public GlobalDynamicResolutionSettings dynamicResolutionSettings {get=>d.Copy();set=>d=value.Copy();}
        public Config Copy()=>new(){dynamicResolutionSettings=d};
    }
    sealed class HDRenderPipelineAsset : Handle
    {
        private Config config=new();
        public Config m_RenderPipelineSettings {get=>config.Copy();set=>config=value.Copy();}
    }
    enum FrameSettingsField { ShadowMaps=20,ContactShadows=21,ScreenSpaceShadows=34,
         MotionBlur=82,DepthOfField=81,ChromaticAberration=86,FilmGrain=89,LensFlareScreenSpace=104,
         LensDistortion=85,Distortion=14,RoughDistortion=67 }
    struct Settings { public BitArray128 bitDatas; }
    struct Override { public BitArray128 mask; }
    sealed class HDAdditionalCameraData : Handle
    {
        public Settings m_RenderingPathCustomFrameSettings;
        public Override renderingPathCustomFrameSettingsOverrideMask;
        public bool customRenderingSettings,allowDynamicResolution,allowDeepLearningSuperSampling;
        public bool allowFidelityFX2SuperResolution=false;
        public enum SMAAQualityLevel { Low,High }
        public enum AntialiasingMode { SubpixelMorphologicalAntiAliasing }
        public SMAAQualityLevel SMAAQuality=SMAAQualityLevel.High;
        public AntialiasingMode antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
    }
    sealed class HDCamera
    {
        public enum HistoryChannel { RenderLoopHistory }
        public static bool TryGet(Camera c,out HDCamera result,int view,HistoryChannel channel)
        {
            result=new();
            return true;
        }
        public Settings frameSettings=new();
        public int actualWidth=2560, actualHeight=1440;
        public bool allowDynamicResolution=false;
    }
}
