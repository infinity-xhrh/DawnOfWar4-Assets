using System.Text;
using V3=System.Numerics.Vector3;
using V2=System.Numerics.Vector2;
using Q=System.Numerics.Quaternion;
using M=System.Numerics.Matrix4x4;

namespace PlagueMarines;

// The identical decoder is used in the game and in the bind-pose regression
// tests. II/bake.py converts the coordinates once, including triangle winding.
internal sealed class RelicRig
{
    internal const int Count=47,Socket=46;
    internal readonly int[] Parents=new int[Count];
    internal readonly string[] Names=new string[Count];
    internal readonly record struct Joint(V3 Position,Q Rotation);
    internal sealed record Clip(string Key,int Frames,float Seconds,Joint[] Samples);
    internal readonly Clip[][] Tracks=new Clip[2][];
    internal readonly M[][] Inverse={new M[Count],new M[Count]};
    internal readonly V3[] Muzzle=new V3[2];
    internal readonly record struct Vertex(V3 Position,V3 Normal,V2 UV);
    internal readonly record struct Weight(byte A,byte B,byte C,byte D,byte Wa,byte Wb,byte Wc,byte Wd);
    internal sealed record Part(Vertex[] Points,Weight[] Skin,int[] Faces);
    internal readonly Part[] Models=new Part[6];

    internal static BinaryReader Open(string folder,string kind,string header,int count,int variants)
    {
        var r=UnitStreaming.Source.Packed(File.OpenRead(Path.Combine(folder,"Guard."+kind)));
        try{
            Check(Encoding.ASCII.GetString(r.ReadBytes(4))==header&&r.ReadInt32()==count&&r.ReadInt32()==variants,kind);
            return r;
        }catch{r.Dispose();throw;}
    }
    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException("Plague Marines II | "+message);
    }
    static string Name(BinaryReader r)=>Encoding.ASCII.GetString(r.ReadBytes(32)).TrimEnd('\0');
    static float F(BinaryReader r)
    {
        float f=r.ReadSingle();
        Check(float.IsFinite(f)&&Math.Abs(f)<1000,"coordinate");
        return f;
    }
    static V3 V(BinaryReader r)=>new(F(r),F(r),F(r));
    static M Matrix(BinaryReader r)=>new(F(r),F(r),F(r),0,F(r),F(r),F(r),0,F(r),F(r),F(r),0,F(r),F(r),F(r),1);
    internal RelicRig(string folder,CancellationToken token=default)
    {
        using(var r=Open(folder,"mesh","PMD2",Count,6))
        {
            for(int w=0;w<2;w++)
            {
                Inverse[w][Socket]=Matrix(r);Muzzle[w]=V(r);
            }
            for(int i=0;i<Count;i++)
            {
                Names[i]=Name(r);int p=Parents[i]=r.ReadInt32();
                Check(p<i&&p>=(i==0?-1:0)&&Names[i].Length>0,"hierarchy");
                var m=Matrix(r);
                if(i!=Socket)Inverse[0][i]=Inverse[1][i]=m;
            }
            Check(Names[Socket]=="bip01 r weapon"&&Names[12]=="bip01 spine","joint order");
            for(int s=0;s<Models.Length;s++)
            {
                token.ThrowIfCancellationRequested();
                int n=r.ReadInt32(),count=r.ReadInt32();
                Check(n is >=1000 and <=8192&&count is >=3000 and <=48000&&count%3==0,"mesh size");
                var points=new Vertex[n];var weights=new Weight[n];var indices=new int[count];
                for(int i=0;i<n;i++)points[i]=new(V(r),V(r),new(F(r),F(r)));
                for(int i=0;i<n;i++){
                    var v=weights[i]=new(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte(),
                                          r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                    Check(v.A<Count&&v.B<Count&&v.C<Count&&v.D<Count&&v.Wa+v.Wb+v.Wc+v.Wd==255,"skin");
                }
                for(int i=0;i<count;i++)Check((indices[i]=r.ReadUInt16())<n,"triangle");
                Models[s]=new(points,weights,indices);
            }
            Check(r.BaseStream.ReadByte()==-1,"trailing mesh data");
        }
        using(var r=Open(folder,"anim","PMA2",Count,2))
        {
            for(int w=0;w<2;w++)
            {
                int n=r.ReadInt32();Check(n==(w==0?20:13),"clip count");
                Tracks[w]=new Clip[n];
                for(int c=0;c<n;c++){
                    token.ThrowIfCancellationRequested();
                    string key=Name(r);int frames=r.ReadInt32();float duration=F(r);
                    Check(frames is >=2 and <=512&&duration>0&&duration<30,"clip length");
                    var samples=new Joint[frames*Count];
                    for(int k=0;k<samples.Length;k++){
                        var p=V(r);var q=new Q(F(r),F(r),F(r),F(r));
                        Check(Math.Abs(q.LengthSquared()-1)<.005,"quaternion");
                        samples[k]=new(p,q);
                    }
                    Tracks[w][c]=new(key,frames,duration,samples);
                }
                Check(Tracks[w][3].Key=="run"&&Tracks[w][6].Key=="fire_stand"&&Tracks[w][11].Key=="die_normal_b","track order");
            }
            Check(r.BaseStream.ReadByte()==-1,"trailing clip data");
        }
    }
}
