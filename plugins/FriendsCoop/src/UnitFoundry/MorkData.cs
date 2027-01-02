using System.Runtime.InteropServices;
using UnitStreaming;
using static UnitStreaming.Source;
namespace UnitFoundry;

// Worker-only reader. The model file contains a skeleton and eight independent skinned draws.
// Texture chains are BC1, BC3 and BC3. Decode no pixels or tangent-space maps during deployment.
internal sealed record MorkData(int Tier)
{
    internal const int Bones=114,Tracks=41,Packets=45;
    // The 14,498-vertex chassis is larger than all seven attachments combined.
    // One immutable buffer supplies the staged main-thread uploads.
    internal sealed record HullStart;
    internal sealed record HullNormals(Geometry Data);
    internal sealed record HullWeights(Geometry Data);
    internal sealed record HullIndices(Geometry Data);
    internal sealed record HullReady;
    internal sealed record FirstMaterial;
    internal sealed record FirstSurface;
    internal sealed record FirstSeal;
    internal sealed record FxMaterial;
    internal sealed record FxReady;
    internal static readonly string[] Parts={"Armour","Pilot","Mega Kannon","Arm","Rokkit fist","Mega blasta","Shootas","Generator"};
    internal static readonly int[] Paint={0,1,2,3,3,4,5,6};
    static readonly int[] Widths={2048,512,512,512,256,256,512};
    static readonly int[] Vertices={14498,2647,3132,946,2635,690,1413,1670};
    static readonly int[] Faces={15811,3939,3369,1027,2366,700,1376,1514};
    internal void Decode(Source src)
    {
        Check(Tier is >=0 and <=2,"Quality tier");
        using(var r=src.Gzip("Morkanaut.mrk"))
        {
            Check(src.Name(r,4)=="WZM1" && r.ReadInt32()==Bones && r.ReadInt32()==Tracks &&
                  r.ReadInt32()==Parts.Length,"Morkanaut WZM1 header");
            var names=new string[Bones];var parents=new int[Bones];var bind=new float[Bones*3];
            var keys=new HashSet<string>(StringComparer.Ordinal);
            for(int j=0;j<Bones;j++)
            {
                names[j]=src.Name(r,32);
                int p=parents[j]=r.ReadInt32();
                Check(keys.Add(names[j]) && p<j && p>=(j==0?-1:0),"Skeleton hierarchy");
                for(int k=0;k<3;k++) Check(MathF.Abs(bind[3*j+k]=Scalar(r))<32,"Bind position");
            }
            Check(names[44]=="forcefieldantennatop_l" && names[52]=="blastabarrel_l" &&
                  names[62]=="rokkitfist_r" && names[109]=="eyetraktor_r","Wazmakka skeleton");
            var clips=new byte[Tracks][];
            for(int k=0;k<Tracks;k++)
            {
                int frames=r.ReadInt32();
                Check(frames is >=2 and <=240,"Track length");
                clips[k]=src.Block(r,frames*Bones*28);
                var f=MemoryMarshal.Cast<byte,float>(clips[k].AsSpan());
                for(int j=0;j<f.Length;j+=7)
                {
                    float len=f[j+3]*f[j+3]+f[j+4]*f[j+4]+f[j+5]*f[j+5]+f[j+6]*f[j+6];
                    // The projectile clip detaches joint 62 at sample 15. Its authored
                    // travel reaches 63.19 m from the wrist, even on the original rig.
                    float radius=k==27&&j/7%Bones==62?64:32;
                    float d2=f[j]*f[j]+f[j+1]*f[j+1]+f[j+2]*f[j+2];
                    Check(MathF.Abs(len-1)<.001f && d2<radius*radius,"Joint pose");
                }
            }
            src.Post(new Skeleton(names,parents,bind,clips));
            src.Post(new HullStart());
            for(int i=0;i<Parts.Length;i++)
            {
                int n=r.ReadInt32(),m=r.ReadInt32();
                Check(n==Vertices[i]&&m==3*Faces[i],"Part dimensions");
                var mesh=new Geometry(n,i,Parts[i],skin:true);
                mesh.ReadVertices(src,r);mesh.ReadFaces(src,r,m);
                var skin=src.Block(r,n*8);
                for(int j=0;j<n;j++)
                {
                    int k=j*8;
                    mesh.Weight(j,Bones,skin[k],skin[k+1],skin[k+2],skin[k+3],skin[k+4],skin[k+5],skin[k+6],skin[k+7]);
                    Check(mesh.Positions[j].LengthSquared()<500 && mesh.Normals[j].LengthSquared() is >.98f and <1.02f,"Bounds");
                }
                src.Post(mesh);
                if(i==0)
                {
                    src.Post(new HullNormals(mesh));
                    src.Post(new HullWeights(mesh));
                    src.Post(new HullIndices(mesh));
                    src.Post(new HullReady());
                }
            }
            End(r);
        }
        using var tex=src.Gzip("Morkanaut.lod");
        Check(src.Name(tex,4)=="WZT2","Morkanaut WZT2 header");
        src.Post(new FirstMaterial());
        for(int i=0;i<Widths.Length;i++)
        {
            int width=Widths[i],size=Math.Max(128,width>>(2-Tier));
            for(int layer=0;layer<3;layer++)
            {
                var kind=layer==0?Pixels.BC1:Pixels.BC3;
                int length=TextureBytes(width,width,kind);
                Check(tex.ReadInt32()==width && tex.ReadInt32()==length,"Morkanaut mip chain");
                int skip=length-TextureBytes(size,size,kind);
                while(skip>0){src.Token.ThrowIfCancellationRequested();int bytes=Math.Min(skip,65536);
                    if(tex.ReadBytes(bytes).Length!=bytes)throw new EndOfStreamException();
                    skip-=bytes;}
                src.Texture(tex,i,layer,size,kind);
                if(i==0&&layer==2){src.Post(new FirstSurface());src.Post(new FirstSeal());}
            }
        }
        Check(src.Name(tex,4)=="FXD3" && tex.ReadInt32()==1024 &&
            tex.ReadInt32()==TextureBytes(1024,1024,Pixels.BC3),"Morkanaut FXD3 sheet");
        src.Texture(tex,7,0,1024,Pixels.BC3);
        End(tex);
        src.Post(new FxMaterial());
        src.Post(new FxReady());
        src.Post(Plasma.Make());src.Post(new Plasma.Paint());
        src.Post(Gear.Make());src.Post(new Gear.Paint());
    }
}
