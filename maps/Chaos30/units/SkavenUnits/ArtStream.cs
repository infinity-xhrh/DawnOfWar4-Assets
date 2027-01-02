using System.Collections.Concurrent;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Vec=System.Numerics.Vector3;
using Quat=System.Numerics.Quaternion;
namespace SkavenUnits;
internal enum Cue {Select,Move,Attack,Halt,Withdraw,Melee,Pain,Death,Fire,Sustain,Release,Impact,Count}

// Only plain managed data can cross this queue. A worker, queue and token live for
// one battle. No Unity or Il2CppInterop reference is allowed in this file.
internal sealed class ArtStream
{
    [StructLayout(LayoutKind.Sequential,Pack=4)]
    internal readonly record struct Joint(Vec Position,Quat Rotation)
    {
        internal Joint Blend(Joint b,float t)=>new(Vec.Lerp(Position,b.Position,t),Quat.Lerp(Rotation,b.Rotation,t));
    }
    [StructLayout(LayoutKind.Sequential,Pack=4)]
    internal readonly record struct Skin(float W0,float W1,float W2,float W3,int A,int B,int C,int D);
    internal sealed record Track(int Frames,float Seconds,float Travel,float Contact,float End,Joint[] Data);
    internal readonly record struct Socket(int Bone,Vec Point);
    internal sealed record Rig(int[] Parents,float[] Inverse,Track[] Clips,Socket[] Muzzles);
    internal sealed record BodyPart(int Variant,byte[] Vertices,byte[] Normals,byte[] UV,byte[] Tangents,Skin[] Weights,int[] Triangles);
    internal sealed record Map(int Slot,int Width,int Height,int Format,byte[] Data);
    internal sealed record Complete;
    internal sealed record Atlas(byte[] Data);
    internal sealed record Sample(int Type,Cue Category,int Take,float[] Data);
    internal const int AudioHz=24000, Effects=-1,Voices=-2;
    internal sealed record Problem(string Message);
    internal sealed record Piece(int Type,object Value);
    readonly CancellationTokenSource stop=new();
    readonly BlockingCollection<Piece> output=new(1);
    readonly string dir;
    readonly Thread worker;
    internal bool Alive=>worker.IsAlive;
    internal int Count=>output.Count;
    internal bool Finished=>output.IsCompleted;
    internal bool Take(out Piece item)=>output.TryTake(out item);
    internal void Cancel(){stop.Cancel();while(output.TryTake(out _)){}}
    readonly int only;
    internal ArtStream(string directory,int only=-1)
    {
        dir=directory;this.only=only;
        worker=new Thread(Work){Name="Skaven model reader",Priority=System.Threading.ThreadPriority.BelowNormal,IsBackground=true};
        worker.Start();
    }
    void Work()
    {
        var token=stop.Token;
        try{
            void Media(int type,string filename,string digest){
                try{DecodeMedia(Path.Combine(dir,filename),type,digest,x=>output.Add(new Piece(type,x),token),token);}
                catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}
                catch(Exception e){output.Add(new Piece(type,new Problem(filename+" "+e.Message)),token);}
            }
            if(only<0)Media(Effects,"attack.skf",FlipBook.Digest);
            foreach(var d in Roster.All){
                if(only>=0&&only!=d.Index)continue;
                token.ThrowIfCancellationRequested();
                void Emit(object value)=>output.Add(new Piece(d.Index,value),token);
                try{
                    Decode(Path.Combine(dir,d.Id+".skv"),d.Index,Emit,token);
                    Emit(new Complete());
                }catch(OperationCanceledException) when(token.IsCancellationRequested){break;}
                catch(Exception e){Emit(new Problem(e.GetType().Name+" "+e.Message));}
            }
            if(only<0)Media(Voices,"battle.ska",VoiceHashes.Digest);
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}
        finally{output.CompleteAdding();}
    }
    static void Require(bool cond,string message){if(!cond)throw new InvalidDataException("SKV3 "+message);}
    static void Fill(Stream input,Span<byte> target,CancellationToken token)
    {
        while(!target.IsEmpty){
            token.ThrowIfCancellationRequested();
            int n=input.Read(target.Slice(0,Math.Min(131072,target.Length)));
            if(n==0)throw new EndOfStreamException("Incomplete SKV3 block");
            target=target.Slice(n);
        }
    }
    static byte[] Bytes(Stream input,int count,CancellationToken token)
    {
        var data=GC.AllocateUninitializedArray<byte>(count);
        Fill(input,data,token);
        return data;
    }
    static void Finite(ReadOnlySpan<byte> data)
    {
        foreach(float x in MemoryMarshal.Cast<byte,float>(data))Require(float.IsFinite(x)&&Math.Abs(x)<128,"float");
    }
    internal static int TextureSize(int w,int h,int fmt)
    {
        if(fmt==0)return checked(w*h*4);
        int len=0;
        for(;;){
            len+=Math.Max(1,w/4)*Math.Max(1,h/4)*(fmt==5?16:8);
            if(w==1&&h==1)return len;
            w=Math.Max(1,w/2);h=Math.Max(1,h/2);
        }
    }
    internal static int Variants(int type)=>type switch{2=>3,5=>2,6 or 7=>4,_=>1};
    internal static void Decode(string file,int type,Action<object> emit,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
        Require(input.Length is >=128 and <=16777216&&type is >=0 and <Roster.Count,"file size/index");
        Verify(input,AssetHashes.Sha256[type],token);
        using var stream=new GZipStream(input,CompressionMode.Decompress);
        Read(stream,type,emit,token);
    }
    static void Verify(FileStream input,string digest,CancellationToken token)
    {
        // Hold one read-only handle through both passes. This avoids keeping an
        // additional multi-MiB copy per type and supports cancellation during hashing.
        using(var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256)){
            byte[] window=System.Buffers.ArrayPool<byte>.Shared.Rent(65536);
            try{
                for(;;){
                    token.ThrowIfCancellationRequested();
                    int n=input.Read(window,0,65536);
                    if(n==0)break;
                    hash.AppendData(window,0,n);
                }
                Require(Convert.ToHexString(hash.GetHashAndReset()).Equals(digest,StringComparison.OrdinalIgnoreCase),"hash");
            }finally{System.Buffers.ArrayPool<byte>.Shared.Return(window);}
        }
        input.Position=0;
    }
    internal static void DecodeMedia(string file,int type,string digest,Action<object> emit,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
        Require(input.Length is >=128 and <=16777216,"media size");
        Verify(input,digest,token);
        using var stream=new GZipStream(input,CompressionMode.Decompress);
        ReadMedia(stream,type,emit,token);
    }
    internal static void ReadMedia(Stream stream,int type,Action<object> emit,CancellationToken token)
    {
        using var r=new BinaryReader(stream,System.Text.Encoding.ASCII,true);
        if(type==Effects){
            Require(r.ReadInt32()==0x31464b53&&r.ReadInt32()==2048&&r.ReadInt32()==FlipBook.Frames&&
                r.ReadInt32()==FlipBook.Layers,"effects header");
            int n=r.ReadInt32();
            Require(n==TextureSize(2048,2048,5),"effects texture");
            byte[] b=Bytes(stream,n,token);
            Require(stream.ReadByte()==-1,"effects trailer");
            emit(new Atlas(b));
            return;
        }
        Require(type==Voices&&r.ReadInt32()==0x31414b53&&r.ReadInt32()==AudioHz&&
           r.ReadInt32()==VoiceHashes.Count&&r.ReadInt32()==(int)Cue.Count,"audio header");
        var takes=new int[Roster.Count,(int)Cue.Count];
        int total=0;
        for(int i=0;i<VoiceHashes.Count;i++){
            token.ThrowIfCancellationRequested();
            int d=r.ReadInt32(),k=r.ReadInt32(),v=r.ReadInt32(),n=r.ReadInt32();
            Require((uint)d<Roster.Count&&(uint)k<(int)Cue.Count&&v>=0&&v<4&&v==takes[d,k]++&&
                n is >=1200 and <AudioHz*6&&(total+=n)<8000000,"audio sample");
            var raw=MemoryMarshal.Cast<byte,short>(Bytes(stream,2*n,token).AsSpan());
            var data=GC.AllocateUninitializedArray<float>(n);
            for(int j=0;j<n;j++)data[j]=raw[j]*(1f/32768f);
            emit(new Sample(d,(Cue)k,v,data));
        }
        for(int i=0;i<Roster.Count;i++)for(int j=0;j<(int)Cue.Count;j++)
            Require((j<=(int)Cue.Death||j==(int)Cue.Impact||Roster.All[i].Shoots)==(takes[i,j]>0),"audio completeness");
        Require(stream.ReadByte()==-1,"audio trailer");
    }
    internal static void Read(Stream stream,int type,Action<object> emit,CancellationToken token)
    {
        using var r=new BinaryReader(stream,System.Text.Encoding.ASCII,true);
        byte[] Get(int n)=>Bytes(stream,n,token);
        byte[] Floats(int n){var b=Get(4*n);Finite(b);return b;}
        Require(BitConverter.IsLittleEndian&&r.ReadInt32()==0x33564b53&&r.ReadInt32()==type,"magic");
        int bones=r.ReadInt32(),clips=r.ReadInt32(),variants=r.ReadInt32(),sockets=r.ReadInt32();
        Require(bones is >=10 and <=200&&clips==(type is 3 or 4 or 5?17:14)&&variants==Variants(type)
             &&sockets==(type switch{3=>3,4=>2,5=>1,_=>0}),"layout");
        var parents=new int[bones];var bind=new float[bones*12];
        for(int i=0;i<bones;i++){
            int p=parents[i]=r.ReadInt32();
            Require(i==0?p==-1:p>=0&&p<i,"parent");
            MemoryMarshal.Cast<byte,float>(Floats(12)).CopyTo(bind.AsSpan(i*12));
        }
        var tips=new Socket[sockets];
        for(int j=0;j<sockets;j++){
            int b=r.ReadInt32();Require(b>=0&&b<bones,"muzzle joint");
            tips[j]=new Socket(b,MemoryMarshal.Read<Vec>(Floats(3)));
        }
        var tracks=new Track[clips];int count=0;
        for(int i=0;i<clips;i++){
            int n=r.ReadInt32();float seconds=r.ReadSingle(),travel=r.ReadSingle(),hit=r.ReadSingle(),end=r.ReadSingle();
            Require(n is >=2 and <=512&&(count+=n)<=3600&&seconds is >0 and <=22&&travel is >=0 and <40&&
                   hit>=0&&hit<=end&&end<=seconds,"clip");
            var a=GC.AllocateUninitializedArray<Joint>(n*bones);
            var poses=MemoryMarshal.AsBytes(a.AsSpan());
            Fill(stream,poses,token);Finite(poses);
            foreach(var joint in a)Require(joint.Rotation.LengthSquared() is >.999f and <1.001f,"rotation");
            tracks[i]=new Track(n,seconds,travel,hit,end,a);
        }
        emit(new Rig(parents,bind,tracks,tips));
        for(int m=0;m<variants;m++){
            int n=r.ReadInt32(),total=r.ReadInt32();
            Require(n is >=3 and <=40000&&total is >=3 and <=180000&&total%3==0,"geometry counts");
            var pos=Floats(3*n);var normal=Floats(3*n);var uv=Floats(2*n);var tangent=Floats(4*n);
            var raw=Get(8*n);var weights=new Skin[n];
            for(int i=0;i<n;i++){
                int p=8*i;
                Require(raw[p]<bones&&raw[p+1]<bones&&raw[p+2]<bones&&raw[p+3]<bones&&
                    raw[p+4]+raw[p+5]+raw[p+6]+raw[p+7]==255,"skin");
                weights[i]=new Skin(raw[p+4]/255f,raw[p+5]/255f,raw[p+6]/255f,raw[p+7]/255f,raw[p],raw[p+1],raw[p+2],raw[p+3]);
            }
            var tri=GC.AllocateUninitializedArray<int>(total);
            Fill(stream,MemoryMarshal.AsBytes(tri.AsSpan()),token);
            foreach(int x in tri)Require(x>=0&&x<n,"triangle");
            emit(new BodyPart(m,pos,normal,uv,tangent,weights,tri));
        }
        int width=0,height=0;
        for(int j=0;j<5;j++){
            int w=r.ReadInt32(),h=r.ReadInt32(),fmt=r.ReadInt32(),n=r.ReadInt32();
            if(j==0){width=w;height=h;}
            int k=j>=2?2:1;
            Require((width is 1024 or 2048)&&(height is 1024 or 2048)&&
                (j==4?w==256&&h==256:w==width/k&&h==height/k)&&fmt==(j==4?0:j==3?1:5)&&n==TextureSize(w,h,fmt),"texture");
            emit(new Map(j,w,h,fmt,Get(n)));
        }
        Require(r.ReadInt32()==0x33444e45&&stream.ReadByte()==-1,"trailer");
    }
}
