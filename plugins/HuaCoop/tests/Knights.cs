using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Security.Cryptography;
#if PALADIN
using ImperialPaladin;
#else
using Solaria;
#endif
static class CheckKnight {
    static void Ensure(bool b){if(!b)throw new Exception("Knight regression");}
    static BinaryReader Read(string dir,string ext)=>new(new GZipStream(File.OpenRead(Path.Combine(dir,KnightStream.Stem+"."+ext)),CompressionMode.Decompress));
    static void Verify(string dir){
        using var mesh=Read(dir,"mesh");using var tex=Read(dir,"tex");
        int images=0,parts=0,frames=0;long bytes=0;
        Ensure(mesh.ReadInt32()==KnightStream.Magic&&mesh.ReadInt32()==KnightStream.Joints&&
            mesh.ReadInt32()==KnightStream.Tracks&&mesh.ReadInt32()==KnightStream.Pieces);
        KnightStream.Decode(dir,o=>{
            switch(o){
                case KnightStream.Rig rig:
                    for(int i=0;i<KnightStream.Joints;i++){
                        Ensure(rig.Names[i]==System.Text.Encoding.ASCII.GetString(mesh.ReadBytes(32)).TrimEnd('\0'));
                        Ensure(rig.Parent[i]==mesh.ReadInt32());
                        for(int j=0;j<3;j++)Ensure(rig.Bind[3*i+j]==mesh.ReadSingle());
                    }
                    foreach(var c in rig.Clips){
                        int n=mesh.ReadInt32();frames+=n;
                        Ensure(c.Length==n*KnightStream.Joints*28&&c.AsSpan().SequenceEqual(mesh.ReadBytes(c.Length)));
                    }
                    break;
                case KnightStream.Part p:
                    Ensure(p.Index==parts++);
                    int count=mesh.ReadInt32(),m=mesh.ReadInt32();
                    for(int i=0;i<count;i++){
                        for(int j=0;j<3;j++)Ensure(p.Pos[3*i+j]==mesh.ReadSingle());
                        for(int j=0;j<3;j++)Ensure(p.Norm[3*i+j]==mesh.ReadSingle());
                        for(int j=0;j<2;j++)Ensure(p.UV[2*i+j]==mesh.ReadSingle());
                    }
                    Ensure(MemoryMarshal.AsBytes(p.Tri.AsSpan()).SequenceEqual(mesh.ReadBytes(m*4)));
                    for(int i=0;i<count;i++){
                        for(int j=0;j<4;j++)Ensure(BitConverter.ToInt32(p.Skin,32*i+16+j*4)==mesh.ReadByte());
                        for(int j=0;j<4;j++)Ensure(BitConverter.ToSingle(p.Skin,32*i+j*4)==mesh.ReadByte()/255f);
                    }
                    break;
                case KnightStream.Map img:
                    int len=img.Edge*img.Edge*4;
                    Ensure(images==img.Index*3+img.Layer);
                    Ensure(img.Pixels.AsSpan(0,len).SequenceEqual(tex.ReadBytes(len)));
                    for(int i=len;i<img.Pixels.Length;i++)Ensure(img.Pixels[i]==0);
                    bytes+=len;images++;break;
                default:throw new Exception();
            }
        },CancellationToken.None);
        Ensure(images==KnightStream.Pieces*3&&parts==KnightStream.Pieces&&tex.BaseStream.ReadByte()==-1&&mesh.BaseStream.ReadByte()==-1);
        Console.WriteLine($"{KnightStream.Stem} verified all vertices / skin / clips / images: parts={parts}, frames={frames}, maps={images}, RGBA={bytes}");
    }
    static void Run(string dir) {
        var stream=new KnightStream(dir);
        int count=0;var time=Stopwatch.StartNew();
        try {
            for(;;){
                if(!stream.Take(out object item)){
                    if(time.Elapsed.TotalSeconds>=45)throw new TimeoutException();
                    Thread.Sleep(1);continue;
                }
                if(item is Exception e)throw e;
                if(item is KnightStream.Done)break;
                count++;
            }
            Ensure(count==1+KnightStream.Pieces*4);
        } finally {stream.Stop();}
    }
    static void Main(string[] args) {
        string dir=args[0];
        Verify(dir);
        double[] times=new double[3];
        for(int n=0;n<3;n++){
            var sw=Stopwatch.StartNew();KnightStream.Decode(dir,o=>{},CancellationToken.None);
            times[n]=sw.Elapsed.TotalMilliseconds;
        }
        Array.Sort(times);
        Console.WriteLine($"managed decode only: median {times[1]:F1} ms (3 runs, not a game frame)");
        for(int n=0;n<4;n++){var a=new KnightStream(dir);Thread.Sleep(3*n);a.Stop();}
        Run(dir);Run(dir);
        bool bad=false;
        try{Run(Path.Combine(dir,"no_such_folder"));}catch(DirectoryNotFoundException){bad=true;}
        Ensure(bad);
        bad=false;
        try{KnightStream.Decode(dir,_=>{},new CancellationToken(true));}catch(OperationCanceledException){bad=true;}
        Ensure(bad);
        if(args.Length>1){
            bad=false;
            try{Run(args[1]);}catch(InvalidDataException){bad=true;}catch(EndOfStreamException){bad=true;}
            Ensure(bad);
        }
        Console.WriteLine("PASS cancellation, battle restart, missing input, invalid data");
    }
}
