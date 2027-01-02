using System.Collections.Concurrent;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
#if PALADIN
namespace ImperialPaladin;
#else
namespace Solaria;
#endif

// This file is also compiled into the offline regression tests. No engine,
// IL2CPP, plugin state or logging on the reader thread. A cancelled battle
// owns its own queue so late completions cannot reach the next battlefield.
internal sealed class KnightStream {
#if PALADIN
    internal const string Stem="Paladin";
    internal const int Joints=55, Tracks=33, Pieces=3, Magic=0x31504B49, MaxFrames=300;
    static int Size(int i)=>i==0?2048:512;
#else
    internal const string Stem="Solaria";
    internal const int Joints=57, Tracks=43, Pieces=5, Magic=0x314C4F53, MaxFrames=340;
    static int Size(int i)=>i==0?2048:i is 2 or 3?1024:512;
#endif
    internal record Rig(string[] Names,int[] Parent,float[] Bind,byte[][] Clips);
    internal record Part(int Index,float[] Pos,float[] Norm,float[] UV,int[] Tri,byte[] Skin);
    internal record Map(int Index,int Layer,int Edge,byte[] Pixels);
    internal sealed class Done {}
    readonly BlockingCollection<object> items=new(1);
    readonly CancellationTokenSource cancel=new();
    readonly string folder;
    internal KnightStream(string dir) {
        folder=dir;
        new Thread(Read){IsBackground=true,Name=Stem+" texture reader",Priority=System.Threading.ThreadPriority.BelowNormal}.Start();
    }
    internal bool Take(out object item)=>items.TryTake(out item);
    internal void Stop(){cancel.Cancel();while(items.TryTake(out _)){}}
    void Read(){
        var token=cancel.Token;
        try {Decode(folder,item=>items.Add(item,token),token);items.Add(new Done(),token);}
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception e){try {items.Add(e,token);}catch(OperationCanceledException){}}
        finally{items.CompleteAdding();}
    }
    static BinaryReader Open(string dir,string ext)=>new(new GZipStream(
        new FileStream(Path.Combine(dir,Stem+"."+ext),FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan),
        CompressionMode.Decompress));
    static byte[] ReadBlock(BinaryReader r,int count,CancellationToken ct,int total=0){
        var b=new byte[total==0?count:total];
        int at=0;
        while(at<count){
            ct.ThrowIfCancellationRequested();
            int got=r.BaseStream.Read(b,at,Math.Min(131072,count-at));
            if(got==0)throw new EndOfStreamException(Stem);
            at+=got;
        }
        return b;
    }
    internal static void Decode(string dir,Action<object> put,CancellationToken ct) {
        ct.ThrowIfCancellationRequested();
        if(!BitConverter.IsLittleEndian)throw new PlatformNotSupportedException();
        using(var r=Open(dir,"mesh")){
            if(r.ReadInt32()!=Magic||r.ReadInt32()!=Joints||r.ReadInt32()!=Tracks||r.ReadInt32()!=Pieces)
                throw new InvalidDataException(Stem+" mesh version");
            string[] names=new string[Joints];int[] parents=new int[Joints];float[] bind=new float[3*Joints];
            for(int i=0;i<Joints;i++){
                names[i]=Encoding.ASCII.GetString(ReadBlock(r,32,ct)).TrimEnd('\0');
                int p=parents[i]=r.ReadInt32();
                if(p>=i||p<(i==0?-1:0))throw new InvalidDataException("Skeleton");
                for(int j=0;j<3;j++)bind[i*3+j]=r.ReadSingle();
            }
#if PALADIN
            if(names[52]!="cup_r"||names[44]!="cup_l"||names[34]!="chestgun_vertical_r")
                throw new InvalidDataException("Paladin rig");
#endif
            byte[][] clips=new byte[Tracks][];
            for(int i=0;i<Tracks;i++){
                int frames=r.ReadInt32();
                if(frames<2||frames>MaxFrames)throw new InvalidDataException("Track length");
                clips[i]=ReadBlock(r,frames*Joints*28,ct);
            }
            put(new Rig(names,parents,bind,clips));
            for(int i=0;i<Pieces;i++){
                int n=r.ReadInt32(),m=r.ReadInt32();
                if(n<3||n>65000||m<3||m>250000||m%3!=0)throw new InvalidDataException("Mesh bounds");
                var v=MemoryMarshal.Cast<byte,float>(ReadBlock(r,n*32,ct));
                var pos=new float[n*3];var norm=new float[n*3];var uv=new float[n*2];
                for(int k=0;k<n;k++){
                    v.Slice(k*8,3).CopyTo(pos.AsSpan(k*3));
                    v.Slice(k*8+3,3).CopyTo(norm.AsSpan(k*3));
                    v.Slice(k*8+6,2).CopyTo(uv.AsSpan(k*2));
                }
                var tri=MemoryMarshal.Cast<byte,int>(ReadBlock(r,m*4,ct)).ToArray();
                foreach(int t in tri)if(t<0||t>=n)throw new InvalidDataException("Triangle index");
                byte[] ids=ReadBlock(r,n*8,ct),skin=new byte[n*32];
                var weights=MemoryMarshal.Cast<byte,float>(skin);
                var indices=MemoryMarshal.Cast<byte,int>(skin);
                for(int k=0;k<n;k++){
                    int sum=0;
                    for(int j=0;j<4;j++){
                        var bi=ids[8*k+j];var w=ids[8*k+j+4];
                        if(bi>=Joints)throw new InvalidDataException("Bone index");
                        indices[8*k+j+4]=bi;weights[8*k+j]=w/255f;sum+=w;
                    }
                    if(sum!=255)throw new InvalidDataException("Skin sum");
                }
                put(new Part(i,pos,norm,uv,tri,skin));
            }
            if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing mesh bytes");
        }
        using var tex=Open(dir,"tex");
        for(int i=0;i<Pieces;i++){
            int edge=Size(i),total=0;
            for(int s=edge;s>0;s>>=1)total+=s*s*4;
            for(int j=0;j<3;j++)put(new Map(i,j,edge,ReadBlock(tex,edge*edge*4,ct,total)));
        }
        if(tex.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing texture bytes");
    }
}
