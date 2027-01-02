using UnitStreaming;
namespace Bloodthirster;

internal static class Garage
{
    internal static readonly ArtSet Art=new("Bloodthirster",Folder,Info,s=>Msg.LogWarning(s),
        1,7,RelicData.Decode,Install,Release,HullSurface.Seal,()=>Revision++);
    internal static Mesh Mesh;
    internal static readonly Material[] Finish=new Material[2];
    internal static RelicRig Rig;
    internal static int Revision {get;private set;}
    internal static Dictionary<string,RelicMesh.Marker> Marks;

    internal static bool Pump()=>Art.Pump();
    internal static void Free()=>Art.Free();
    static void Release()
    {
        Mesh=null;Rig=null;Array.Clear(Finish);Marks=null;
    }
    static void Install(object chunk)
    {
        if(chunk is RelicData.Model model)
        {
            Rig=model.Rig;
            Marks=model.Original.Markers;
            Mesh=Art.GPU.Model(model.Data,Upload.Bind(model.Original.Inverse));
            return;
        }
        var map=(Raster)chunk;
        int i=map.Index;
        if(map.Layer==0)Finish[i]=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Bloodthirster | "+i});
        var mat=Finish[i];
        Art.Paint(mat,map,mat.name,4);
        if(map.Layer!=(i==0?3:2))return;
        mat.SetFloat("_NormalScale",.70f);
        mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.86f);
        mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
        mat.SetColor("_BaseColor",Color.white);
        if(i==0)
        {
            mat.SetColor("_EmissiveColor",new Color(.014f,.0012f,.0003f,1));
            if(mat.HasProperty("_EmissiveExposureWeight"))mat.SetFloat("_EmissiveExposureWeight",0);
            mat.SetFloat("_DoubleSidedEnable",1);mat.SetFloat("_DoubleSidedNormalMode",1);
        }
        Art.Seal(mat,true,i==0);
    }
}
