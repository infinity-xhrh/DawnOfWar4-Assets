using System.Collections.Concurrent;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

namespace NurgleReserve;

internal sealed record AssetSpec(string Key,int Bytes,int RawBytes,string Digest);
internal sealed record Skeleton(string Key,string[] Names,int[] Parents,float[] Inverse,int Looks,int Materials,int Parts);
[StructLayout(LayoutKind.Sequential,Pack=4)]
internal readonly record struct Joint(V Position,Q Rotation) {
    internal Joint Mix(Joint b,float t)=>new(V.Lerp(Position,b.Position,t),Q.Slerp(Rotation,b.Rotation,t));
}
internal sealed record Track(string Key,float Duration,float Distance,int Frames,Joint[] Keys);
internal sealed record Animation(Skeleton Rig,Dictionary<string,Track> Tracks);
internal sealed record Pixels(int Index,string Name,int Channel,int Width,int Height,byte[] Data);
internal sealed record MeshBlock(string Name,int Looks,int Material,bool Cutout,int[] Palette,float[] Vertices,byte[] Skin,ushort[] Indices);
internal sealed record Complete;
internal sealed record Problem(string Message);

// No engine references. A stream belongs to one load attempt in one match. Its outbox
// holds at most one pending item. Cancel never joins a worker from the Unity thread.
internal sealed class AssetReader {
    readonly CancellationTokenSource cancel=new();
    readonly BlockingCollection<object> box=new(1);
    internal int Buffered=>box.Count;
    internal volatile bool Stopped;
    internal AssetReader(AssetSpec spec,string folder){
        var t=new Thread(()=>Run(spec,folder)){Name="NRV "+spec.Key,IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal};
        t.Start();
    }
    void Run(AssetSpec spec,string folder){
        var token=cancel.Token;
        void Put(object item)=>box.Add(item,token);
        try{
#if DEBUG && !CHECKS
            if(Trial.On&&Trial.Slow&&spec.Key=="kugath"&&token.WaitHandle.WaitOne(5000))return;
#endif
            Decode(spec,folder,Put,token);
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception e){try{Put(new Problem(e.GetType().Name+" "+e.Message));}catch(OperationCanceledException){}}
        finally{Stopped=true;}
    }
    internal bool Take(out object item){
        if(cancel.IsCancellationRequested){item=null;return false;}
        return box.TryTake(out item);
    }
    internal void Cancel(){cancel.Cancel();while(box.TryTake(out _)){}}
    internal static void Decode(AssetSpec spec,string folder,Action<object> put,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        bool media=spec.Key=="projectiles.nfx"||spec.Key.EndsWith(".nva",StringComparison.Ordinal);
        using var stream=new FileStream(Path.Combine(folder,media?spec.Key:spec.Key+".nur"),FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
        if(stream.Length!=spec.Bytes||spec.RawBytes<100||spec.RawBytes>80*1024*1024)throw new InvalidDataException("Length "+spec.Key);
        using(var check=IncrementalHash.CreateHash(HashAlgorithmName.SHA256)){
            var segment=new byte[65536];
            int n;
            while((n=stream.Read(segment,0,segment.Length))!=0){ct.ThrowIfCancellationRequested();check.AppendData(segment,0,n);}
            if(!Convert.ToHexString(check.GetHashAndReset()).Equals(spec.Digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Content "+spec.Key);
        }
        stream.Position=0;
        if(media){MediaReader.Decode(stream,spec,put,ct);return;}
        using var z=new GZipStream(stream,CompressionMode.Decompress);
        using var input=new BinaryReader(z,Encoding.ASCII);
        int remaining=spec.RawBytes;
        void Read(Span<byte> buf){
            if(buf.Length>remaining)throw new InvalidDataException("Unpacked size");
            remaining-=buf.Length;
            while(!buf.IsEmpty){
                ct.ThrowIfCancellationRequested();
                int got=input.Read(buf[..Math.Min(65536,buf.Length)]);
                if(got<1)throw new EndOfStreamException(spec.Key);
                buf=buf[got..];
            }
        }
        T[] ArrayOf<T>(int n) where T:unmanaged{
            if(n<=0||n>remaining/System.Runtime.CompilerServices.Unsafe.SizeOf<T>())throw new InvalidDataException("Array "+spec.Key);
            var a=new T[n];Read(MemoryMarshal.AsBytes(a.AsSpan()));return a;
        }
        int Int(int min,int max){
            int val=input.ReadInt32();remaining-=4;
            if(val<min||val>max)throw new InvalidDataException($"Expected {min}..{max}, got {val}");
            return val;
        }
        string Name(){
            int n=input.ReadByte();remaining--;
            if(n==0||n>120)throw new InvalidDataException("Label");
            var b=ArrayOf<byte>(n);
            if(b.Any(v=>v<32||v>126))throw new InvalidDataException("Non ASCII");
            return Encoding.ASCII.GetString(b);
        }
        float Real(){
            remaining-=4;float v=input.ReadSingle();
            if(!float.IsFinite(v)||Math.Abs(v)>1024)throw new InvalidDataException("Float");
            return v;
        }
        int Dim(){
            var n=Int(32,1024);
            if((n&(n-1))!=0)throw new InvalidDataException("Texture dimensions");
            return n;
        }
        void Texture(int idx,string label,int slot,int w,int h){
            int length=0;
            for(int x=w,y=h;;x=Math.Max(1,x/2),y=Math.Max(1,y/2)){
                length+=slot<2?Math.Max(1,x/4)*Math.Max(1,y/4)*(slot==0?8:16):x*y*4;
                if(slot>2||(x==1&&y==1))break;
            }
            put(new Pixels(idx,label,slot,w,h,ArrayOf<byte>(Int(length,length))));
        }
        if(!BitConverter.IsLittleEndian||System.Runtime.CompilerServices.Unsafe.SizeOf<Joint>()!=28)throw new InvalidDataException("Layout");
        Int(0x3255524e,0x3255524e);
        if(Name()!=spec.Key)throw new InvalidDataException("Model name");
        int count=Int(8,320),clips=Int(6,40),variants=Int(1,4),mats=Int(1,12),parts=Int(1,60);
        var rig=new Skeleton(spec.Key,new string[count],new int[count],new float[count*12],variants,mats,parts);
        for(int i=0;i<count;i++){
            rig.Names[i]=Name();rig.Parents[i]=Int(i==0?-1:0,i-1);
            for(int j=0;j<12;j++)rig.Inverse[i*12+j]=Real();
        }
        var tracks=new Dictionary<string,Track>(StringComparer.Ordinal);
        for(int i=0;i<clips;i++){
            var key=Name();float duration=Real(),distance=Real();int frames=Int(2,601);
            if(duration<=0||duration>30||distance<0)throw new InvalidDataException("Duration "+key);
            var values=ArrayOf<Joint>(count*frames);
            foreach(var q in values){
                if(!(q.Position.LengthSquared()<100000&&q.Rotation.LengthSquared() is >.998f and <1.002f))
                    throw new InvalidDataException("Motion "+key);
            }
            tracks.Add(key,new(key,duration,distance,frames,values));
        }
        foreach(string k in new[]{"idle","rest","walk","left","right","strike","heavy","sweep","death","guard"})
            if(!tracks.ContainsKey(k))throw new InvalidDataException(k);
        if(spec.Key is "grinder" or "kugath"&&!tracks.ContainsKey("shoot"))throw new InvalidDataException("No ranged motion");
        put(new Animation(rig,tracks));
        for(int m=0;m<mats;m++){
            string label=Name();int w=Dim(),h=Dim();
            Texture(m,label,0,w,h);Texture(m,label,1,w,h);Texture(m,label,2,w/2,h/2);
        }
        int coverage=0;
        for(int p=0;p<parts;p++){
            string key=Name();
            int mask=Int(1,(1<<variants)-1),mat=Int(0,mats-1);bool alpha=Int(0,1)!=0;
            int k=Int(1,Math.Min(count,255)),vertices=Int(3,7500),indices=Int(3,300000);
            if(indices%3!=0)throw new InvalidDataException("Triangle count");
            var bones=ArrayOf<int>(k);
            var attr=ArrayOf<float>(vertices*12);
            var weights=ArrayOf<byte>(vertices*8);
            var faces=ArrayOf<ushort>(indices);
            if(bones.Any(x=>x<0||x>=count)||faces.Any(x=>x>=vertices)||attr.Any(x=>!float.IsFinite(x)||Math.Abs(x)>2048))
                throw new InvalidDataException("Mesh "+key);
            for(int j=0;j<weights.Length;j+=8){
                if(weights[j]>=k||weights[j+1]>=k||weights[j+2]>=k||weights[j+3]>=k||
                   weights[j+4]+weights[j+5]+weights[j+6]+weights[j+7]!=255)
                    throw new InvalidDataException("Weights "+key);
            }
            coverage|=mask;
            put(new MeshBlock(key,mask,mat,alpha,bones,attr,weights,faces));
        }
        if(coverage!=(1<<variants)-1)throw new InvalidDataException("Incomplete looks");
        for(int i=0;i<=1;i++)Texture(i,spec.Key,3+i,Int(16,512),Int(16,512));
        Int(0x32444e45,0x32444e45);
        if(remaining!=0||z.ReadByte()!=-1)throw new InvalidDataException("Trailer");
        put(new Complete());
    }
}
