// Standalone copy of UnitStreaming/Shared/CardPixels.cs for the WraithKnight profile.
using System.Threading;
using System.Buffers.Binary;
using System.IO.Compression;
namespace UnitStreaming;

// The 27 pinned UI images are non-interlaced RGBA8 PNGs. Keep this worker
// independent of Unity, GDI, native handles and the render-thread sprite cache.
internal sealed record CardPixels(string Name,int Width,int Height,byte[] Rgba)
{
    static readonly uint[] Table=MakeTable();
    static uint[] MakeTable()
    {
        var table=new uint[256];
        for(uint j=0;j<256;j++){
            uint c=j;
            for(int i=0;i<8;i++)c=(c&1)==0?c>>1:(c>>1)^0xedb88320u;
            table[j]=c;
        }
        return table;
    }
    static uint Checksum(ReadOnlySpan<byte> input)
    {
        uint c=0xffffffff;
        foreach(byte b in input)c=(c>>8)^Table[(c^b)&255];
        return ~c;
    }
    static int Paeth(int left,int up,int corner)
    {
        int a=Math.Abs(up-corner),b=Math.Abs(left-corner),c=Math.Abs(left+up-2*corner);
        return a<=b&&a<=c ? left : b<=c ? up : corner;
    }
    static void Fill(Stream stream,Span<byte> target,CancellationToken token)
    {
        while(!target.IsEmpty){
            token.ThrowIfCancellationRequested();
            int n=stream.Read(target[..Math.Min(65536,target.Length)]);
            if(n==0)throw new EndOfStreamException("Incomplete PNG");
            target=target[n..];
        }
    }
    internal static CardPixels Read(string path,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var f=File.OpenRead(path);
        if(f.Length is < 57 or > 2097152)throw new InvalidDataException("PNG length");
        byte[] bytes=new byte[(int)f.Length];
        Fill(f,bytes,token);
        uint U(int i)=>BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(i,4));
        if(U(0)!=0x89504e47||U(4)!=0x0d0a1a0a||U(8)!=13||U(12)!=0x49484452||
           U(24)!=0x08060000||bytes[28]!=0)throw new InvalidDataException("Expected non-interlaced RGBA8");
        int width=(int)U(16),height=(int)U(20);
        if(width is <1 or >1024||height is <1 or >1024)throw new InvalidDataException("PNG dimensions");
        using var blocks=new MemoryStream(bytes.Length);
        int index=8;
        while(true){
            token.ThrowIfCancellationRequested();
            if(bytes.Length-index<12||U(index)>bytes.Length-index-12)throw new InvalidDataException("PNG chunk length");
            int n=(int)U(index);
            uint type=U(index+4);
            if(Checksum(bytes.AsSpan(index+4,n+4))!=U(index+8+n))throw new InvalidDataException("PNG chunk CRC");
            if(type==0x49444154)blocks.Write(bytes,index+8,n);
            if(type==0x49454e44){
                if(n!=0||index+12!=bytes.Length)throw new InvalidDataException("PNG end");
                break;
            }
            index+=n+12;
        }
        blocks.Position=0;
        using var z=new ZLibStream(blocks,CompressionMode.Decompress);
        int stride=width*4;
        int total=stride*height;
        for(int w=width,h=height;w>1||h>1;){
            w=Math.Max(1,w/2);h=Math.Max(1,h/2);total+=w*h*4;
        }
        var rgba=new byte[total];
        var scan=new byte[stride+1];
        // PNG rows are top-down, LoadRawTextureData starts at the bottom row.
        for(int row=height-1;row>=0;row--){
            Fill(z,scan,token);
            int dst=row*stride;
            for(int x=0;x<stride;x++){
                int a=x<4?0:rgba[dst+x-4],b=row==height-1?0:rgba[dst+x+stride];
                int c=x<4||row==height-1?0:rgba[dst+x+stride-4];
                int v=scan[0] switch {0=>0,1=>a,2=>b,3=>(a+b)>>1,4=>Paeth(a,b,c),
                                      _=>throw new InvalidDataException("PNG filter")};
                rgba[dst+x]=unchecked((byte)(scan[x+1]+v));
            }
        }
        if(z.ReadByte()!=-1)throw new InvalidDataException("Extra PNG rows");
        return new CardPixels(Path.GetFileNameWithoutExtension(path),width,height,rgba);
    }
    internal static void Produce(string folder,string[] names,Action<object> post,CancellationToken token)
    {
        foreach(string name in names){
            try{post(Read(Path.Combine(folder,name+".png"),token));}
            catch(Exception e)when(e is IOException or InvalidDataException){post(e);}
        }
    }
}
