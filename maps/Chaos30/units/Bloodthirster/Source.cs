using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using V3 = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

namespace UnitStreaming;

internal enum Pixels { Colour, Linear, R8, BC1, BC3, Emission }
internal sealed record Raster(int Index, int Layer, int Width, int Height, Pixels Kind, byte[] Bytes, bool Mips = true);
internal sealed record Skeleton(string[] Names, int[] Parents, float[] Bind, byte[][] Clips);

// All values produced here are ordinary .NET data. The arrays passed to Post are
// never mutated again by the worker. Index groups are separate Unity submeshes.
internal sealed class Geometry
{
    internal readonly string Name;
    internal readonly int Index, Level;
    internal readonly V3 Pivot;
    internal readonly V3[] Positions, Normals;
    internal readonly V2[] UV;
    internal readonly int[][] Faces;
    internal readonly int[] Slots;
    internal readonly byte[] Skin;
    internal Geometry(int n, int index, string name, int groups=1, bool skin=false, V3 pivot=default, int level=0)
    {
        if (n is < 3 or > 300000 || groups is < 1 or > 8) throw new InvalidDataException("Mesh size");
        Name=name; Index=index; Pivot=pivot; Level=level;
        Positions = new V3[n]; Normals = new V3[n]; UV = new V2[n];
        Faces = new int[groups][]; Slots = new int[groups];
        if (skin) Skin = new byte[checked(n*32)];
    }

    internal void Vertex(int i, V3 pos, V3 norm, V2 uv)
    {
        if (!float.IsFinite(pos.LengthSquared()+norm.LengthSquared()+uv.LengthSquared()))
            throw new InvalidDataException("Vertex coordinate");
        Positions[i]=pos; Normals[i]=norm; UV[i]=uv;
    }

    internal void Weight(int i, int count, int a,int b,int c,int d,byte x,byte y,byte z,byte w)
    {
        if ((uint)a>=count || (uint)b>=count || (uint)c>=count || (uint)d>=count || x+y+z+w!=255)
            throw new InvalidDataException("Invalid skin");
        SkinValues(i,a,b,c,d,x/255f,y/255f,z/255f,w/255f);
    }

    internal void SkinValues(int i,int a,int b,int c,int d,float x,float y,float z,float w)
    {
        var data=Skin.AsSpan(i*32,32);
        var weight=MemoryMarshal.Cast<byte,float>(data);
        var index=MemoryMarshal.Cast<byte,int>(data);
        weight[0]=x; weight[1]=y; weight[2]=z; weight[3]=w;
        index[4]=a; index[5]=b; index[6]=c; index[7]=d;
    }

    internal void ReadVertices(Source src,BinaryReader r,bool hull=false)
    {
        var values=MemoryMarshal.Cast<byte,float>(src.Block(r, Positions.Length*32));
        for(int j=0;j<Positions.Length;j++)
        {
            int k=j*8;
            Vertex(j,new(values[k],values[k+1],values[k+2]),new(values[k+3],values[k+4],values[k+5]),
                   new(values[k+6],values[k+7]));
            if(hull && (Positions[j].LengthSquared()>=260 || Normals[j].LengthSquared()>=1.01f ||
                       UV[j].X<0 || UV[j].X>=1 || UV[j].Y<0 || UV[j].Y>=1))
                throw new InvalidDataException("Hull vertex");
        }
    }

    internal void ReadFaces(Source src,BinaryReader r,int count,int group=0,int max=250000)
    {
        if(count<3 || count>max || count%3!=0)throw new InvalidDataException("Face count");
        var indices=MemoryMarshal.Cast<byte,int>(src.Block(r,count*4)).ToArray();
        foreach(int index in indices)if((uint)index>=Positions.Length)throw new InvalidDataException("Vertex index");
        Faces[group]=indices;
    }

    internal void SplitLight(int first,int second)
    {
        var lit=new List<int>(); var matte=new List<int>();
        var tri=Faces[0];
        for(int j=0;j<tri.Length;j+=3)
        {
            var st=UV[tri[j]];
            int tile=(int)(st.X*4)+4*(int)(st.Y*4);
            var group=tile==first||tile==second ? lit : matte;
            group.Add(tri[j]); group.Add(tri[j+1]); group.Add(tri[j+2]);
        }
        Faces[0]=matte.ToArray();
        if(lit.Count>0)Faces[1]=lit.ToArray();
    }
}

internal sealed class Source
{
    internal readonly string Folder;
    internal readonly CancellationToken Token;
    readonly Action<object> post;
    internal Source(string folder, Action<object> put, CancellationToken token)
    {
        if(!BitConverter.IsLittleEndian)throw new PlatformNotSupportedException("Little-endian assets");
        Folder=folder; post=put; Token=token;
    }

    internal void Post(object value)
    {
        Token.ThrowIfCancellationRequested();
        post(value);
    }

    internal byte[] Block(BinaryReader r,int n,int padded=0)
    {
        if(n<=0 || n>96*1024*1024 || padded>96*1024*1024 || padded!=0&&padded<n)
            throw new InvalidDataException("Invalid block");
        var b=new byte[padded==0?n:padded];
        int at=0;
        while(at<n)
        {
            Token.ThrowIfCancellationRequested();
            int count=r.BaseStream.Read(b,at,Math.Min(131072,n-at));
            if(count==0)throw new EndOfStreamException("Truncated art");
            at+=count;
        }
        return b;
    }

    internal static void End(BinaryReader r)
    {
        if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Unexpected trailing data");
    }

    internal static void Check(bool valid,string label)
    {
        if(!valid)throw new InvalidDataException(label);
    }

    internal BinaryReader Gzip(string file)
    {
        Token.ThrowIfCancellationRequested();
        var f=new FileStream(Path.Combine(Folder,file), FileMode.Open, FileAccess.Read, FileShare.Read,
                             65536,FileOptions.SequentialScan);
        return Packed(f);
    }

    // .NET 6 can return EOF after a complete deflate body even if the gzip trailer
    // was cut off. Validate ISIZE against the decoded length as well as the CRC
    // and exact model layout checked by the runtime and the individual readers.
    internal static BinaryReader Packed(Stream compressed)
    {
        try
        {
            Check(compressed.Length is >=18 and <=67108864,"Archive size");
            compressed.Seek(-4,SeekOrigin.End);
            int size;
            using(var tail=new BinaryReader(compressed,Encoding.UTF8,true))size=tail.ReadInt32();
            Check(size is >0 and <=268435456,"Unpacked size");
            compressed.Position=0;
            return new BinaryReader(new BufferedStream(new SizedGzip(compressed,size),65536));
        }
        catch { compressed.Dispose(); throw; }
    }
    sealed class SizedGzip:Stream
    {
        readonly GZipStream input;
        int left;
        internal SizedGzip(Stream source,int size)
        {
            input=new GZipStream(source,CompressionMode.Decompress);left=size;
        }
        public override int Read(Span<byte> bytes)
        {
            if(bytes.IsEmpty)return 0;
            int n=input.Read(bytes);
            left-=n;
            Check(left>=0 && (n!=0 || left==0),"Gzip length or trailer mismatch");
            return n;
        }
        public override int Read(byte[] bytes,int offset,int count)=>Read(bytes.AsSpan(offset,count));
        public override bool CanRead=>true;
        public override bool CanSeek=>false;
        public override bool CanWrite=>false;
        public override void Flush(){}
        public override long Length=>throw new NotSupportedException();
        public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long length)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if(disposing)input.Dispose();
            base.Dispose(disposing);
        }
    }

    internal string Name(BinaryReader r,int length)
    {
        var key=Encoding.ASCII.GetString(Block(r,length)).TrimEnd('\0');
        Check(key.Length!=0,"Missing part name");
        return key;
    }

    internal static float Scalar(BinaryReader r)
    {
        float f=r.ReadSingle();
        Check(float.IsFinite(f),"Non-finite coordinate");
        return f;
    }
    internal static V3 Point(BinaryReader r)=>new(Scalar(r),Scalar(r),Scalar(r));

    internal static int TextureBytes(int w,int h,Pixels kind,bool mips=true)
    {
        Check(w is >0 and <=4096 && h is >0 and <=4096 && (w&(w-1))==0 && (h&(h-1))==0,"Texture size");
        int total=0;
        while(true)
        {
            total+=kind is Pixels.BC1 or Pixels.BC3
                ? Math.Max(1,w/4)*Math.Max(1,h/4)*(kind==Pixels.BC1?8:16)
                : w*h*(kind==Pixels.R8?1:4);
            if(!mips || w==1 && h==1)return total;
            w=Math.Max(1,w/2);h=Math.Max(1,h/2);
        }
    }

    internal void Texture(BinaryReader r,int index,int layer,int width,Pixels kind,int height=0)
    {
        if(height==0)height=width;
        int total=TextureBytes(width,height,kind);
        int stored=kind is Pixels.BC1 or Pixels.BC3 ? total : TextureBytes(width,height,kind,false);
        Post(new Raster(index,layer,width,height,kind,Block(r,stored,total)));
    }
}
