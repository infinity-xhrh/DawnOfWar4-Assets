using UnitStreaming;
namespace GreatUncleanOne;

static class Garage
{
    static readonly WalkerData data=new("Plague",0x314F5547,91,24,3,241);
    internal static readonly ArtSet Art=new("GreatUncleanOne",Folder,Info,s=>Msg.LogWarning(s),
        3,9,data.Decode,Install,Release,HullSurface.Seal);
    internal static void Free()=>Art.Free();
    internal static bool Pump()=>Art.Pump();
    internal static readonly string[] Names={"Plague flesh","Horns","Plague sword"};
    internal static readonly Mesh[] Parts=new Mesh[3];
    internal static readonly Material[] Finish=new Material[3];
    static void Release(){
        Array.Clear(Parts);Array.Clear(Finish);Motion.Clear();
    }
    static void Install(object item){
        switch(item){
            case Skeleton rig: Motion.Load(rig); break;
            case Geometry g: Parts[g.Index]=Art.GPU.Model(g,Motion.Inverse);break;
            case Raster map: Paint(map);break;
            default: throw new InvalidDataException("Unexpected art item");
        }
    }
    static void Paint(Raster map){
        int i=map.Index;
        if(map.Layer==0)Finish[i]=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Plague "+Names[i]});
        var mat=Finish[i];
        Art.Paint(mat,map,Names[i],4);
        if(map.Layer!=1)return;
        mat.SetFloat("_NormalScale",.85f);
        mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.85f);
        mat.SetFloat("_SmoothnessRemapMin",.12f);mat.SetFloat("_SmoothnessRemapMax",.9f);
        mat.SetColor("_BaseColor",i==2?new Color(1.22f,1.18f,1.1f,1):new Color(1.06f,1.24f,1.05f,1));
        Art.Seal(mat);
    }
}
