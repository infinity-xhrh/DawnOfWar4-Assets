using UnitStreaming;
namespace KillaKans;

static class Garage
{
    static readonly WalkerData data=new("Kans",0x334e414b,32,5,11,120);
    internal static readonly ArtSet Art=new("KillaKans",Folder,Info,s=>Msg.LogWarning(s),
        11,1,data.Decode,Install,Release,HullSurface.Seal);
    internal static void Free()=>Art.Free();
    internal static bool Pump()=>Art.Pump();
    internal record Part(Mesh Mesh, Vector3 Pivot);
    internal static readonly Dictionary<string,Part> parts=new(StringComparer.OrdinalIgnoreCase);
    internal static Material enamel;
    static void Release(){
        Motion.Clear();enamel=null;parts.Clear();
    }
    static void Install(object chunk){
        switch(chunk){
            case Skeleton rig: Motion.Load(rig); break;
            case Geometry g:
                parts.Add(g.Name,new(Art.GPU.Model(g,Motion.Inverse),Upload.Point(g.Pivot)));
                break;
            case Raster map:
                enamel=Art.GPU.Keep(new Material(Art.GPU.Lit));
                enamel.name="KillaKans | plates";
                Art.Paint(enamel,map,enamel.name);
                enamel.SetColor("_BaseColor",Color.white);enamel.SetFloat("_Metallic",.24f);
                enamel.SetFloat("_Smoothness",.34f);
                Art.Seal(enamel,false);
                break;
            default: throw new InvalidDataException("Unexpected art item");
        }
    }
}
