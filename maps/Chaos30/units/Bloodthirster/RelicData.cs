#if BLOODTHIRSTER
using Bloodthirster;
#else
using Kommandos;
#endif
namespace UnitStreaming;

// RGM and RHKA readers operate on System.Numerics only. Combine the original
// material ranges once on the worker, including their local index offsets.
internal static class RelicData
{
#if BLOODTHIRSTER
    const string file="Daemon.tex";
    const int magic=0x31544244;
    static readonly int[] sizes={2048,1024};
#else
    const string file="Kommando.tex";
    const int magic=0x3158544b;
    static readonly int[] sizes={1024,256,512};
#endif
    internal sealed record Model(RelicRig Rig,RelicMesh Original,Geometry Data);
    internal static void Decode(Source src)
    {
        src.Token.ThrowIfCancellationRequested();
        var rig=RelicRig.Load(src.Folder,src.Token);
        var source=new RelicMesh(src.Folder,rig,src.Token);
        int count=source.Parts.Sum(p=>p.Points.Length);
        var g=new Geometry(count,0,"Relic | "+source.Parts[0].Name,sizes.Length,true);
        int offset=0;
        for(int i=0;i<source.Parts.Length;i++)
        {
            var piece=source.Parts[i];
            var indices=g.Faces[i]=new int[piece.Faces.Length];
            for(int k=0;k<indices.Length;k++)
            {
                Source.Check((uint)piece.Faces[k]<piece.Points.Length,"RGM index");
                indices[k]=piece.Faces[k]+offset;
            }
            foreach(var v in piece.Points)
            {
                g.Vertex(offset,v.Position,v.Normal,v.UV);
                g.Weight(offset++,RelicRig.Count,v.A,v.B,v.C,v.D,v.Wa,v.Wb,v.Wc,v.Wd);
            }
        }
        src.Post(new Model(rig,source,g));
        using var tex=src.Gzip(file);
        Source.Check(tex.ReadInt32()==magic,"RGM texture header");
        for(int i=0;i<sizes.Length;i++)
        {
            int size=tex.ReadInt32();
            Source.Check(size==sizes[i],"RGM texture dimensions");
            src.Texture(tex,i,0,size,Pixels.Colour);
            src.Texture(tex,i,1,size,Pixels.Linear);
            src.Texture(tex,i,2,size,Pixels.Linear);
#if BLOODTHIRSTER
            if(i==0)src.Texture(tex,i,3,size,Pixels.R8);
#endif
        }
        Source.End(tex);
    }
}
