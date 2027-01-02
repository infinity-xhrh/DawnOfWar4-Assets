using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
namespace KhorneUnits;

internal enum Cue:byte {Select,Move,Attack,Halt,Withdraw,Charge,Melee,Pain,Death}

// KVA1 is authenticated against this assembly, including every recording and its
// event mapping. Only managed values cross this per-battle, one-slot queue.
internal sealed class VoiceStream
{
    internal const int Rate=24000,Types=3,PerType=24,Count=Types*PerType;
    internal const string FileName="KhorneVoices.kva";
    static readonly int[] offsets={0,3,7,11,13,15,17,20,22,24};
    internal static int Variants(Cue cue)=>offsets[(int)cue+1]-offsets[(int)cue];
    internal static int Slot(int type,Cue cue,int variant)=>type*PerType+offsets[(int)cue]+variant;
    internal sealed record Sample(int Type,Cue Cue,int Variant,uint Media,float[] PCM);
    readonly record struct Header(int Type,Cue Cue,int Variant,uint Media,int Frames,long Offset);
    readonly CancellationTokenSource stop=new();
    readonly BlockingCollection<object> ready=new(1);
    internal VoiceStream(string dir)
    {
        string path=Path.Combine(dir,FileName);
        new Thread(()=>Read(path)){IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal,Name="KU battle voice reader"}.Start();
    }
    internal void Stop(){stop.Cancel();while(ready.TryTake(out _)){}}
    internal bool Take(out object item)=>ready.TryTake(out item);
    void Read(string path)
    {
        var ct=stop.Token;
        try{
            try{Decode(path,x=>ready.Add(x,ct),ct);}
            catch(Exception e)when(!ct.IsCancellationRequested){ready.Add(e,ct);}
        }
        catch(OperationCanceledException)when(ct.IsCancellationRequested){}
        catch(Exception)when(ct.IsCancellationRequested){}
        finally{ready.CompleteAdding();}
    }
    internal static void Decode(string path,Action<Sample> deliver,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(file.Length!=VoiceHash.Bytes)throw new InvalidDataException("Voice bank length");
        using(var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256)){
            byte[] chunk=new byte[65536];
            int n;
            while((n=file.Read(chunk,0,chunk.Length))>0){
                ct.ThrowIfCancellationRequested();hash.AppendData(chunk,0,n);
            }
            if(Convert.ToHexString(hash.GetHashAndReset())!=VoiceHash.Digest)throw new InvalidDataException("Voice bank SHA-256");
        }
        file.Position=0;
        using var reader=new BinaryReader(file);
        var index=Index(reader);
        var buffer=new byte[index.Max(x=>x.Frames)*2];
        // Each unit gets the first response for each cue before any alternates.
        foreach(var entry in index.OrderBy(x=>x.Variant).ThenBy(x=>x.Cue).ThenBy(x=>x.Type))
        {
            ct.ThrowIfCancellationRequested();
            file.Position=entry.Offset;
            int size=entry.Frames*2;
            for(int at=0;at<size;){
                int got=file.Read(buffer,at,size-at);
                if(got==0)throw new EndOfStreamException();
                at+=got;
            }
            var packed=MemoryMarshal.Cast<byte,short>(buffer.AsSpan(0,size));
            var values=new float[entry.Frames];
            for(int j=0;j<values.Length;j++)values[j]=packed[j]*(1f/32768f);
            deliver(new(entry.Type,entry.Cue,entry.Variant,entry.Media,values));
        }
    }
    static Header[] Index(BinaryReader r)
    {
        var stream=r.BaseStream;
        if(!BitConverter.IsLittleEndian||r.ReadUInt32()!=0x3141564B||r.ReadInt32()!=Rate||
           r.ReadInt32()!=Types||r.ReadInt32()!=PerType)throw new InvalidDataException("KVA1 layout");
        var media=new HashSet<uint>();
        var index=new Header[Count];
        for(int kind=0;kind<Types;kind++)
        for(Cue cue=Cue.Select;cue<=Cue.Death;cue++)
        for(int v=0;v<Variants(cue);v++)
        {
            if(r.ReadByte()!=kind||r.ReadByte()!=(int)cue||r.ReadByte()!=v||r.ReadByte()!=0)
                throw new InvalidDataException("Voice event table");
            uint id=r.ReadUInt32();
            int frames=r.ReadInt32();
            if(id==0||!media.Add(id)||frames<Rate/10||frames>7*Rate||stream.Length-stream.Position<frames*2L+4)
                throw new InvalidDataException("Voice clip bounds");
            index[Slot(kind,cue,v)]=new(kind,cue,v,id,frames,stream.Position);
            stream.Position+=frames*2L;
        }
        if(r.ReadUInt32()!=0x444E4556||stream.Position!=stream.Length)throw new InvalidDataException("Voice bank trailer");
        return index;
    }
}
