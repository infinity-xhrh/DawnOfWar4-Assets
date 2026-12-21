using UnityEngine;
using KingArt.Settings;
namespace UnitFoundry;

// Unity quality level can still be "medium" with every individual quality slider low.
internal static class GraphicsProfile
{
    internal record struct Options(int Finest, int Texture, bool Shadows);
    static bool warned;
    static int Detail(string raw,int fallback) => raw?.Trim().ToLowerInvariant() switch {
        "very_low" or "verylow" or "lowest" or "low" or "off" => 0,
        "medium" or "normal" => 1,
        "high" or "ultra" or "highest" or "very_high" or "veryhigh" => 2,
        _ => fallback
    };
    internal static Options Read(){
        int budget=Math.Clamp(2-QualitySettings.globalTextureMipmapLimit,0,2);
        try{
            var g=AntiAliasingQualitySetter.GraphicSettingsManager;
            if(g!=null){
                int texture=Detail(g._textureQualitySetting?.Value,budget);
                int model=Detail(g._modelQualitySetting?.Value,budget);
                int shadow=Detail(g._shadowQualitySetting?.Value,model);
                bool close=g._modelLOD0Setting?.BoolValue ?? model==2;
                return new(model==0?2:model==1||!close?1:0, Math.Min(texture,budget), shadow!=0);
            }
        }catch(Exception ex){
            if(!warned){Plugin.Msg.LogWarning("Using mipmap limit for quality: "+ex.Message);warned=true;}
        }
        return new(2-budget,budget,budget>0);
    }
}


