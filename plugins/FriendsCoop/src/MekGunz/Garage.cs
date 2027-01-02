using UnitStreaming;
using UnityEngine;
namespace MekGunz;

internal static class Garage
{
    internal record Part(string Name,Vector3 Pivot,Mesh Mesh,Material[] Paint);
    static readonly Part[][] levels={new Part[6],new Part[6],new Part[6]};
    static readonly Material[] finish=new Material[3];
    static ArtSet art;
    static int tier,nextCheck;
    internal static ArtSet Art=>art??=Create();
    internal static Part[] Level(int level)=>levels[level];
    static ArtSet Create()
    {
        tier=GraphicsProfile.Read().Texture;
        nextCheck=Time.frameCount+120;
        return new ArtSet("MekGunz",Plugin.Folder,s=>Plugin.Msg.LogInfo(s),s=>Plugin.Msg.LogWarning(s),
            18,2,new CartData(tier).Decode,Install,Release,HullSurface.Seal);
    }
    internal static bool Reload()
    {
        if(Art.Purged())return true;
        if(!Art.Ready||Time.frameCount<nextCheck)return false;
        nextCheck=Time.frameCount+120;
        return GraphicsProfile.Read().Texture!=tier;
    }
    static void Install(object item)
    {
        if(item is Geometry g)
        {
            var materials=g.Slots.Select(slot=>finish[slot]).ToArray();
            levels[g.Level][g.Index]=new Part(g.Name,Upload.Point(g.Pivot),Art.GPU.Model(g),materials);
            return;
        }
        int i=item is CartData.Glow?2:((Raster)item).Index;
        var m=finish[i]=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Mek Gunz | "+i});
        if(item is Raster map)Art.Paint(m,map,m.name);
        m.SetColor("_BaseColor",i==2?new Color(.02f,.62f,.87f,1):Color.white);
        m.SetFloat("_Metallic",.23f);m.SetFloat("_Smoothness",.32f);
        Art.Seal(m,false);
        m.SetColor("_EmissiveColor",i==2?new Color(.008f,.37f,.56f,1):Color.black);
        if(i==2&&m.HasProperty("_EmissiveExposureWeight"))m.SetFloat("_EmissiveExposureWeight",0);
    }
    static void Release()
    {
        foreach(var level in levels)Array.Clear(level);
        Array.Clear(finish);
    }
    internal static void Free(){art?.Free();art=null;}
}
