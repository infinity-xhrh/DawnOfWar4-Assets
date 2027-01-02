using UnitStreaming;
namespace Kommandos;

internal static class Garage
{
    internal static readonly ArtSet Art=new("Kommandos",Folder,Info,s=>Msg.LogWarning(s),
        1,9,RelicData.Decode,Install,Release,HullSurface.Seal,()=>Revision++);
    internal static Mesh Mesh;
    internal static readonly Material[] Finish=new Material[3];
    internal static RelicRig Rig;
    internal static int Revision {get;private set;}
    internal static Vector3 Muzzle;

    internal static bool Pump()=>Art.Pump();
    internal static void Free()=>Art.Free();
    static void Release()
    {
        Mesh=null;Rig=null;Array.Clear(Finish);Muzzle=default;
    }
    static void Install(object chunk)
    {
        if(chunk is RelicData.Model model)
        {
            Rig=model.Rig;
            Muzzle=Upload.Point(model.Original.Muzzle);
            Mesh=Art.GPU.Model(model.Data,Upload.Bind(model.Original.Inverse));
            return;
        }
        var map=(Raster)chunk;
        int i=map.Index;
        if(map.Layer==0)Finish[i]=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Kommandos | "+i});
        var mat=Finish[i];
        Art.Paint(mat,map,mat.name,4);
        if(map.Layer!=2)return;
        mat.SetFloat("_NormalScale",.70f);
        mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.86f);
        mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
        mat.SetColor("_BaseColor",Color.white);
        Art.Seal(mat);
    }
}
