using System;
using CoopRender;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

static class Tests
{
    static void Check(bool result)
    {
        if (!result) throw new InvalidOperationException("Test failed.");
    }

    static void Main()
    {
        Check(Profile.Target("CAM_Ingame_RTS"));
        Check(Profile.Target("CAM_Ingame_RTS(Clone)"));
        foreach(string ignored in new[]{"", "Worldmap_CAM", "Cam_Ingame_RTS", "CAM_Ingame_RTS_UI","Minimap"})
            Check(!Profile.Target(ignored));
        foreach(int scale in new[]{-1,0,49,50,67,75,100,101,500})
        {
            Check(Profile.Resolve(true,true,scale,true,true) == Profile.Original);
            Check(Profile.Resolve(false,false,scale,false,false) == Profile.Original);
            Check(Profile.Resolve(false,true,scale,true,false) == new Profile(scale is >=50 and <=100 ? scale:100,true,false));
        }
        var orig = new Bits(0x1234UL,0x98765432UL);
        for(int i = 0; i<128; i++)
        {
            var owned = default(Bits).With(i);
            Check(owned != default);
            Check(orig.Clear(owned).Merge(orig,owned)==orig);
            Check(orig.Set(owned).Merge(orig,owned)==orig);
            var changed = default(Bits).With((i+1)%128);
            Check(orig.Clear(owned).Set(changed).Merge(orig,owned)==orig.Set(changed));
        }
        Console.WriteLine("PASS: target selection, bypass, percent bounds, 128 HDRP override bit roundtrips, unrelated edits.");
        for(int k=0;k<64;k++)
            Roundtrip((k&1)!=0,(k&2)!=0,(k&4)!=0,(k&8)!=0,(k&16)!=0,(k&32)!=0);
        Console.WriteLine("PASS: 64 modeled HDRP apply/restore cases, pre-existing upscaler, independent toggles, camera destruction.");
    }

    static void Roundtrip(bool scale,bool shadow,bool post,bool custom,bool priorUpscaler,bool destroy)
    {
        var camera=new Camera();
        var data=new HDAdditionalCameraData
        {
            customRenderingSettings=custom,allowDynamicResolution=priorUpscaler,
            allowDeepLearningSuperSampling=priorUpscaler
        };
        var original=new BitArray128{data1=ulong.MaxValue,data2=ulong.MaxValue};
        data.m_RenderingPathCustomFrameSettings.bitDatas=original;
        var origMask=new BitArray128{data1=0x12345,data2=0xF00};
        data.renderingPathCustomFrameSettingsOverrideMask.mask=origMask;
        var asset=new HDRenderPipelineAsset();
        var profile=new Profile(scale ? 67 : 100,shadow,post);
        var lease=new Lease(camera,data,asset,profile);
        Check(lease.Matches(camera,data,asset,profile));
        lease.Apply();
        var d=asset.m_RenderPipelineSettings.dynamicResolutionSettings;
        Check(d.enabled==(scale && !priorUpscaler));
        Check(d.forcedPercentage==((scale&&!priorUpscaler)?67:95));
        Check(data.allowDynamicResolution==(scale||priorUpscaler));
        Check(((data.m_RenderingPathCustomFrameSettings.bitDatas.data1>>20)&1)==(shadow?0UL:1UL));
        Check(((data.m_RenderingPathCustomFrameSettings.bitDatas.data2>>(82-64))&1)==(post?0UL:1UL));
        Check(data.customRenderingSettings==(custom||post||shadow));
        Check(data.SMAAQuality==(post?HDAdditionalCameraData.SMAAQualityLevel.Low:HDAdditionalCameraData.SMAAQualityLevel.High));
        Check(lease.Measure().Contains("output=2560x1440"));
        if(destroy) {camera.Alive=false;data.Alive=false;}
        lease.Restore();
        var restored=asset.m_RenderPipelineSettings.dynamicResolutionSettings;
        Check(!restored.enabled && !restored.forceResolution && restored.forcedPercentage==95);
        Check(restored.minPercentage==75 && restored.maxPercentage==100);
        Check(restored.dynResType==DynamicResolutionType.Hardware && restored.upsampleFilter==DynamicResUpscaleFilter.Bilinear);
        if(destroy) return;
        Check(data.customRenderingSettings==custom && data.allowDynamicResolution==priorUpscaler);
        Check(data.m_RenderingPathCustomFrameSettings.bitDatas.Equals(original));
        Check(data.renderingPathCustomFrameSettingsOverrideMask.mask.Equals(origMask));
        Check(data.SMAAQuality==HDAdditionalCameraData.SMAAQualityLevel.High);
    }
}
