using UnitStreaming;
namespace PlagueMarines;

internal static class Garage
{
    internal static readonly ArtSet Art=new("PlagueMarines",Folder,Info,s=>Msg.LogWarning(s),
        6,4,MarineData.Decode,Install,Release,HullSurface.Seal,()=>Revision++);
    internal static readonly Mesh[] Meshes=new Mesh[6];
    internal static Material Finish;
    internal static RelicRig Rig;
    internal static readonly Vector3[] Muzzle=new Vector3[2];
    static readonly Matrix4x4[][] inverse=new Matrix4x4[2][];
    internal static int Revision {get;private set;}
    internal static bool Pump()=>Art.Pump();
    internal static void Free()=>Art.Free();
    static void Release()
    {
        Array.Clear(Meshes);Array.Clear(Muzzle);Array.Clear(inverse);
        Finish=null;Rig=null;
    }
    static void Install(object chunk)
    {
        if(chunk is RelicRig rig)
        {
            Rig=rig;
            for(int w=0;w<2;w++){
                Muzzle[w]=Upload.Point(rig.Muzzle[w]);
                inverse[w]=Upload.Bind(rig.Inverse[w]);
            }
            return;
        }
        if(chunk is Geometry model)
        {
            Meshes[model.Index]=Art.GPU.Model(model,inverse[model.Index/3]);
            return;
        }
        var map=(Raster)chunk;
        if(map.Layer==0)Finish=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Plague Marines | oxidised brass"});
        var mat=Finish;
        Art.Paint(mat,map,"DG ",4);
        if(map.Layer!=3)return;
        mat.SetFloat("_NormalScale",.8f);
        mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.90f);
        mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
        mat.SetColor("_BaseColor",Color.white);
        mat.SetColor("_EmissiveColor",new Color(6f,5f,3f,1));
        Art.Seal(mat,true,true);
    }
}
