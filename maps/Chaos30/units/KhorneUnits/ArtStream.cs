using System.Collections.Concurrent;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Vec=System.Numerics.Vector3;
using Quat=System.Numerics.Quaternion;

namespace KhorneUnits;

// A reader belongs to one battle, one type and one generation. No engine API in this file.
internal sealed class ArtStream
{
    [StructLayout(LayoutKind.Sequential,Pack=4)]
    internal readonly record struct Joint(Vec Position,Quat Rotation)
    {
        internal Joint Blend(Joint b,float t)=>new(Vec.Lerp(Position,b.Position,t),Quat.Lerp(Rotation,b.Rotation,t));
    }
    [StructLayout(LayoutKind.Sequential,Pack=4)]
    internal readonly record struct Skin(float W0,float W1,float W2,float W3,int A,int B,int C,int D);
    internal sealed record Track(float Seconds,float Stride,Joint[] Keys);
    internal sealed record Skeleton(string[] Names,int[] Parents,float[] Bind,Track[] Tracks,int[] Surfaces,bool[] Cutouts)
    {
        internal readonly bool[] UpperBody=FindUpper(Names,Parents);
        static bool[] FindUpper(string[] names,int[] parents)
        {
            var mask=new bool[names.Length];
            for(int i=0;i<names.Length;i++)
                mask[i]=names[i]=="spine_0"||(parents[i]>=0&&mask[parents[i]]);
            return mask;
        }
    }
    internal sealed record Part(int Index,byte[] Points,byte[] Normals,byte[] UVs,byte[] Tangents,Skin[] Skin,int[][] Faces);
    internal sealed record Map(int Index,int Layer,int Width,int Height,byte[] Data);
    internal sealed record Icon(byte[] Data);
    internal sealed record Surface(int Index);
    internal sealed class Done {}
    readonly BlockingCollection<object> queue=new(1);
    readonly CancellationTokenSource cancel=new();
    readonly string path;
    readonly int index;
    internal ArtStream(string dir,string stem,int type)
    {
        path=Path.Combine(dir,stem);index=type;
        new Thread(Work){IsBackground=true,Name="KU "+stem+" asset reader",Priority=System.Threading.ThreadPriority.BelowNormal}.Start();
    }
    internal void Stop(){cancel.Cancel();while(queue.TryTake(out _)){}}
    internal bool Take(out object item)=>queue.TryTake(out item);
    void Work()
    {
        var ct=cancel.Token;
        try
        {
            Decode(path,index,data=>queue.Add(data,ct),ct);
            queue.Add(new Done(),ct);
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested){}
        catch(Exception e){try{queue.Add(e,ct);}catch(OperationCanceledException){}}
        finally{queue.CompleteAdding();}
    }
    static void Require(bool condition,string section)
    {
        if(!condition)throw new InvalidDataException("KHU1 "+section);
    }
    static byte[] Read(BinaryReader r,int length,CancellationToken ct)
    {
        var bytes=new byte[length];
        int at=0;
        while(at<length)
        {
            ct.ThrowIfCancellationRequested();
            int n=r.BaseStream.Read(bytes,at,Math.Min(131072,length-at));
            if(n<=0)throw new EndOfStreamException("Truncated KHU1");
            at+=n;
        }
        return bytes;
    }
    static void Numbers(ReadOnlySpan<byte> b)
    {
        foreach(float value in MemoryMarshal.Cast<byte,float>(b))
            if(!float.IsFinite(value)||Math.Abs(value)>1024)throw new InvalidDataException("Invalid model data");
    }
    internal static int Bytes(int w,int h,int layer)
    {
        int total=0;
        for(;;)
        {
            total+=layer>=2?w*h*4:Math.Max(1,w/4)*Math.Max(1,h/4)*(layer==0?8:16);
            if(w==1&&h==1)return total;
            w=Math.Max(1,w/2);h=Math.Max(1,h/2);
        }
    }
    internal static void Decode(string prefix,int type,Action<object> put,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Require(BitConverter.IsLittleEndian&&type>=0&&type<3,"platform");
        var portrait=new FileInfo(prefix+".png");
        if(portrait.Exists && portrait.Length is >32 and <400000)
        {
            var png=File.ReadAllBytes(portrait.FullName);
            if(Convert.ToHexString(SHA256.HashData(png))==ArtHashes.Icon[type]&&
               png[0]==137&&png[1]==80&&png[2]==78&&png[3]==71&&
               System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16,4))<=512&&
               System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20,4))<=512)put(new Icon(png));
        }
        using var input=new FileStream(prefix+".khu",FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
        Require(input.Length is >0 and <=33554432,"file size");
        using var digest=SHA256.Create();
        using var checkedInput=new CryptoStream(input,digest,CryptoStreamMode.Read);
        using var r=new BinaryReader(new GZipStream(checkedInput,CompressionMode.Decompress,true));
        Require(r.ReadInt32()==0x3155484B&&r.ReadInt32()==type,"header");
        int joints=r.ReadInt32(),count=r.ReadInt32(),meshes=r.ReadInt32(),sets=r.ReadInt32(),mats=r.ReadInt32();
        Require((joints,count,meshes,sets,mats)==(type switch{0=>(116,24,1,4,6),1=>(52,21,3,5,5),_=>(58,21,3,4,5)}),"layout");
        var layers=new int[mats];var alpha=new bool[mats];
        for(int i=0;i<mats;i++){
            int tex=layers[i]=r.ReadInt32(),mode=r.ReadInt32();
            Require(tex>=0&&tex<sets&&mode is 0 or 1,"surface");alpha[i]=mode!=0;
        }
        var names=new string[joints];var parents=new int[joints];var bind=new float[12*joints];
        for(int i=0;i<joints;i++)
        {
            names[i]=Encoding.ASCII.GetString(Read(r,40,ct)).TrimEnd('\0');
            int parent=parents[i]=r.ReadInt32();
            Require(names[i].Length>0&&parent>=((i==0)?-1:0)&&parent<i,"hierarchy");
            var b=Read(r,48,ct);Numbers(b);MemoryMarshal.Cast<byte,float>(b).CopyTo(bind.AsSpan(i*12,12));
        }
        var tracks=new Track[count];int sum=0;
        for(int i=0;i<count;i++)
        {
            int frames=r.ReadInt32();float sec=r.ReadSingle(),travel=r.ReadSingle();
            Require(frames is >=2 and <=401&&(sum+=frames)<=4800&&sec is >0 and <21&&travel is >=0 and <50,"duration");
            var b=Read(r,joints*frames*28,ct);Numbers(b);
            var keys=MemoryMarshal.Cast<byte,Joint>(b).ToArray();
            foreach(var j in keys)Require(j.Rotation.LengthSquared() is >.999f and <1.001f,"quaternion");
            tracks[i]=new Track(sec,travel,keys);
        }
        put(new Skeleton(names,parents,bind,tracks,layers,alpha));
        for(int i=0;i<meshes;i++)
        {
            int n=r.ReadInt32(),total=r.ReadInt32();
            Require(n is >=3 and <=50000 && total is >=3 and <=200000 && total%3==0,"mesh");
            var pos=Read(r,12*n,ct);var norm=Read(r,12*n,ct);var uv=Read(r,8*n,ct);var tan=Read(r,16*n,ct);
            Numbers(pos);Numbers(norm);Numbers(uv);Numbers(tan);
            var b=Read(r,8*n,ct);var skin=new Skin[n];
            for(int j=0;j<n;j++)
            {
                int p=j*8;
                Require(b[p]<joints&&b[p+1]<joints&&b[p+2]<joints&&b[p+3]<joints&&
                    b[p+4]+b[p+5]+b[p+6]+b[p+7]==255,"weights");
                skin[j]=new Skin(b[p+4]/255f,b[p+5]/255f,b[p+6]/255f,b[p+7]/255f,b[p],b[p+1],b[p+2],b[p+3]);
            }
            var faces=new int[mats][];
            for(int j=0;j<mats;j++)
            {
                int len=r.ReadInt32();
                Require(len>0&&len<=total&&len%3==0,"index count");
                var f=faces[j]=MemoryMarshal.Cast<byte,int>(Read(r,len*4,ct)).ToArray();
                foreach(int k in f)Require(k>=0&&k<n,"vertex index");
                total-=len;
            }
            Require(total==0,"mesh remainder");
            put(new Part(i,pos,norm,uv,tan,skin,faces));
        }
        for(int i=0;i<sets;i++)
        {
            int countMaps=r.ReadInt32(),width=0,height=0;
            Require(countMaps==3,"maps");
            for(int layer=0;layer<countMaps;layer++)
            {
                int w=r.ReadInt32(),h=r.ReadInt32(),k=r.ReadInt32(),size=r.ReadInt32();
                int max=type==0&&i==0?2048:1024;
                Require(k==layer&&w>=64&&w<=max&&h>=64&&h<=max&&(w&(w-1))==0&&(h&(h-1))==0,"texture bounds");
                if(k==0){width=w;height=h;}
                Require(size==Bytes(w,h,k)&&w==(width>>(k/2))&&h==(height>>(k/2)),"mipmap layout");
                put(new Map(i,k,w,h,Read(r,size,ct)));
            }
            for(int j=0;j<mats;j++)if(layers[j]==i)put(new Surface(j));
        }
        Require(r.ReadInt32()==0x444E454B&&r.BaseStream.ReadByte()==-1,"end");
        Require(checkedInput.ReadByte()==-1&&Convert.ToHexString(digest.Hash)==ArtHashes.Model[type],"asset checksum");
    }
}
