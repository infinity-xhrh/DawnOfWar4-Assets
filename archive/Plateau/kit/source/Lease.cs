using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Field=UnityEngine.Rendering.HighDefinition.FrameSettingsField;
using SMAA=UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.SMAAQualityLevel;

namespace CoopRender;

// Snapshot and amend only presentation settings. All calls run on the main thread.
internal sealed class Lease
{
    private readonly Camera camera;
    private readonly HDAdditionalCameraData data;
    private readonly HDRenderPipelineAsset asset;
    private readonly Profile profile;
    private readonly bool custom;
    private readonly Bits flags, mask;
    private readonly SMAA smaa;
    private Bits owned;
    private bool loweredAA;
    private bool scaling;
    private GlobalDynamicResolutionSettings? before;

    internal Lease(Camera camera, HDAdditionalCameraData data, HDRenderPipelineAsset asset, Profile profile)
    {
        this.camera=camera;
        this.data=data;
        this.asset=asset;
        this.profile=profile;
        custom=data.customRenderingSettings;
        flags=Read(data.m_RenderingPathCustomFrameSettings.bitDatas);
        mask=Read(data.renderingPathCustomFrameSettingsOverrideMask.mask);
        smaa=data.SMAAQuality;
    }

    internal bool Matches(Camera c,HDAdditionalCameraData d,HDRenderPipelineAsset a,Profile p) =>
        camera && data && asset && camera.Pointer==c.Pointer && data.Pointer==d.Pointer &&
        asset.Pointer==a.Pointer && profile==p;

    private static Bits Read(BitArray128 x) => new(x.data1,x.data2);
    private static BitArray128 Write(Bits x) => new() { data1=x.Low,data2=x.High };
    private void Disable(params Field[] fields)
    {
        foreach(var f in fields) owned=owned.With((int)f);
    }
    private void SetFrameSettings(Bits values,Bits overrides)
    {
        var frame=data.m_RenderingPathCustomFrameSettings;
        var selection=data.renderingPathCustomFrameSettingsOverrideMask;
        frame.bitDatas=Write(values);
        selection.mask=Write(overrides);
        data.m_RenderingPathCustomFrameSettings=frame;
        data.renderingPathCustomFrameSettingsOverrideMask=selection;
    }

    internal string Apply()
    {
        if(profile.Shadows)
            Disable(Field.ShadowMaps,Field.ContactShadows,Field.ScreenSpaceShadows);
        if(profile.Post)
        {
            Disable(Field.MotionBlur,Field.DepthOfField,Field.ChromaticAberration,
                Field.FilmGrain,Field.LensFlareScreenSpace,Field.LensDistortion,
                Field.Distortion,Field.RoughDistortion);
            if(data.antialiasing==HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing &&
               smaa!=SMAA.Low)
            {
                loweredAA=true;
                data.SMAAQuality=SMAA.Low;
            }
        }
        if(owned!=default)
        {
            SetFrameSettings(flags.Clear(owned),custom ? mask.Set(owned) : owned);
            if(!custom) data.customRenderingSettings=true;
        }
        string scaleStatus="unchanged";
        if(profile.Percent<100)
        {
            // Preserve DLSS / FSR and user-selected dynamic resolutions.
            if(data.allowDynamicResolution || data.allowDeepLearningSuperSampling ||
               data.allowFidelityFX2SuperResolution)
                scaleStatus="skipped (camera already permits upscaling)";
            else
            {
                // Interop returns boxed copies of these nested HDRP structs. Assign both
                // copies back, without invoking the pipeline-recreation API.
                var settings=asset.m_RenderPipelineSettings;
                before=settings.dynamicResolutionSettings;
                var d=settings.dynamicResolutionSettings;
                d.enabled=true;
                d.dynResType=DynamicResolutionType.Software;
                d.upsampleFilter=DynamicResUpscaleFilter.CatmullRom;
                d.forceResolution=true;
                d.forcedPercentage=profile.Percent;
                d.minPercentage=profile.Percent;
                d.maxPercentage=profile.Percent;
                settings.dynamicResolutionSettings=d;
                scaling=true;
                asset.m_RenderPipelineSettings=settings;
                data.allowDynamicResolution=true;
                scaleStatus=profile.Percent+"%";
            }
        }
        return $"Camera={camera.name} asset={asset.name} scale={scaleStatus} shadowsOff={profile.Shadows} postLite={profile.Post}";
    }

    internal void Restore()
    {
        try
        {
            if(scaling && asset && before!=null)
            {
                var settings=asset.m_RenderPipelineSettings;
                var d=settings.dynamicResolutionSettings;
                if(IsOurs(d))
                {
                    d.enabled=before.enabled;
                    d.dynResType=before.dynResType;
                    d.upsampleFilter=before.upsampleFilter;
                    d.forceResolution=before.forceResolution;
                    d.forcedPercentage=before.forcedPercentage;
                    d.minPercentage=before.minPercentage;
                    d.maxPercentage=before.maxPercentage;
                    settings.dynamicResolutionSettings=d;
                    asset.m_RenderPipelineSettings=settings;
                }
            }
        }
        finally
        {
            if(data)
            {
                if(scaling && !data.allowDeepLearningSuperSampling && !data.allowFidelityFX2SuperResolution)
                    data.allowDynamicResolution=false;
                if(loweredAA && data.SMAAQuality==SMAA.Low) data.SMAAQuality=smaa;
                if(owned!=default)
                {
                    Bits v=Read(data.m_RenderingPathCustomFrameSettings.bitDatas);
                    Bits m=Read(data.renderingPathCustomFrameSettingsOverrideMask.mask);
                    if(!custom) data.customRenderingSettings=false;
                    SetFrameSettings(v.Merge(flags,owned),custom ? m.Merge(mask,owned) : mask);
                }
            }
        }
    }

    private bool IsOurs(GlobalDynamicResolutionSettings d) =>
        d.enabled && d.forceResolution && d.dynResType==DynamicResolutionType.Software &&
        d.forcedPercentage==profile.Percent && d.minPercentage==profile.Percent &&
        d.maxPercentage==profile.Percent && d.upsampleFilter==DynamicResUpscaleFilter.CatmullRom;

    internal string Measure()
    {
        var f=data.m_RenderingPathCustomFrameSettings;
        var bits=Read(f.bitDatas);
        var overrides=Read(data.renderingPathCustomFrameSettingsOverrideMask.mask);
        string On(Field field)
        {
            var bit=default(Bits).With((int)field);
            return overrides.Clear(bit)==overrides?"default":(bits.Clear(bit)!=bits).ToString();
        }
        return $"RTS output={camera.pixelWidth}x{camera.pixelHeight} dynamic={data.allowDynamicResolution} shadows={On(Field.ShadowMaps)} motionBlur={On(Field.MotionBlur)} aa={data.antialiasing}/{data.SMAAQuality}";
    }
}
