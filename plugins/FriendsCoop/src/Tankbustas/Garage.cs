using UnitStreaming;
namespace Tankbustas;

static class Garage
{
    static readonly WalkerData data=new("Boy",0x314f4254,55,7,1,180);
    internal static readonly ArtSet Art=new("Tankbustas",Folder,Info,s=>Msg.LogWarning(s),
        1,1,data.Decode,Install,Release,HullSurface.Seal);
    internal static void Free()=>Art.Free();
    internal static bool Pump()=>Art.Pump();
    internal static Mesh mesh;
    internal static Material enamel;
    static void Release(){
        Motion.Clear();enamel=null;mesh=null;
    }
    static void Install(object chunk){
        switch(chunk){
            case Skeleton rig: Motion.Load(rig); break;
            case Geometry g:
                mesh=Art.GPU.Model(g,Motion.Inverse);
                break;
            case Raster map:
                enamel=Art.GPU.Keep(new Material(Art.GPU.Lit));
                enamel.name="Tankbustas | plates";
                Art.Paint(enamel,map,enamel.name);
                enamel.SetColor("_BaseColor",Color.white);enamel.SetFloat("_Metallic",.14f);
                enamel.SetFloat("_Smoothness",.34f);
                Art.Seal(enamel,false);
                break;
            default: throw new InvalidDataException("Unexpected art item");
        }
    }
}
