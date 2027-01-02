using PlagueMarines;
namespace UnitStreaming;

internal static class MarineData
{
    internal static void Decode(Source src)
    {
        src.Token.ThrowIfCancellationRequested();
        var rig=new RelicRig(src.Folder,src.Token);
        src.Post(rig);
        for(int i=0;i<rig.Models.Length;i++)
        {
            var part=rig.Models[i];
            var g=new Geometry(part.Points.Length,i,"Plague Marine II | "+i,skin:true);
            for(int k=0;k<part.Points.Length;k++)
            {
                var p=part.Points[k];var b=part.Skin[k];
                g.Vertex(k,p.Position,p.Normal,p.UV);
                g.Weight(k,RelicRig.Count,b.A,b.B,b.C,b.D,b.Wa,b.Wb,b.Wc,b.Wd);
            }
            g.Faces[0]=part.Faces;
            src.Post(g);
        }
        using var tex=RelicRig.Open(src.Folder,"tex","PMT2",1024,4);
        for(int i=0;i<4;i++)src.Texture(tex,0,i,1024,i==0?Pixels.Colour:Pixels.Linear);
        Source.End(tex);
    }
}
