using System.Text;
using P2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;
using Matrix=System.Numerics.Matrix4x4;

namespace Kommandos;

// Relic Chunky 4.1, MRGM v8. Only the supplied Kommando and Speshul Shoota
// layouts are accepted. Each chunk has its own vertex stream and joint palette.
internal sealed class RelicMesh
{
    public const string Armour="nob_kommando_common.rgm", Gun="speshulshoota_standard_common.rgm";
    public readonly record struct Vertex(V3 Position,V3 Normal,P2 UV,
        int A,int B,int C,int D,byte Wa,byte Wb,byte Wc,byte Wd);
    public sealed record Part(string Name, Vertex[] Points, int[] Faces);
    public readonly Part[] Parts=new Part[3];
    public readonly Matrix[] Inverse=new Matrix[RelicRig.Count];
    public V3 Muzzle {get;private set;}
    internal RelicMesh(string folder,RelicRig rig,CancellationToken token=default)
    {
        var loaded=new bool[RelicRig.Count];
        Array.Fill(Inverse,Matrix.Identity);
        Read(Path.Combine(folder,Armour),558676);
        Read(Path.Combine(folder,Gun),83182);
        Require(Parts.All(p=>p!=null) && loaded.Count(x=>x)==62 && !loaded[44],"incomplete palette");
        Require(Parts.Sum(p=>p.Points.Length)==10106 && Parts.Sum(p=>p.Faces.Length)==11902*3,"counts");
        Require(Muzzle.Z>1.4f && Muzzle.Z<1.5f,"missing fx_muzzle");

        void Read(string file,int size)
        {
            token.ThrowIfCancellationRequested();
            Require(new FileInfo(file).Length==size,"file size");
            byte[] data=File.ReadAllBytes(file);
            Require(data.Length==size && Encoding.ASCII.GetString(data,0,12)=="Relic Chunky" &&
                BitConverter.ToInt32(data,16)==4 && BitConverter.ToInt32(data,20)==1,"header");
            using var r=new BinaryReader(new MemoryStream(data,false));
            int Int()=>r.ReadInt32();
            float F()=>r.ReadSingle();
            void Seek(int at)=>r.BaseStream.Position=at;
            void Skip(int bytes)=>r.BaseStream.Position+=bytes;
            string Str()
            {
                int n=Int();
                Require(n>0 && n<=128,"name length");
                return Encoding.ASCII.GetString(r.ReadBytes(n)).TrimEnd('\0');
            }
            void Chunks(int begin,int end,int depth)
            {
                Require(depth<18,"nesting");
                for(int pos=begin;pos<end;)
                {
                    Seek(pos);
                    string tag=Encoding.ASCII.GetString(r.ReadBytes(8));
                    int version=Int(), bytes=Int(), name=Int();
                    int start=checked(pos+20+name);
                    int next=checked(start+bytes);
                    Require(name>=0 && bytes>=0 && next<=end,"chunk");
                    if(tag=="FOLDMRGM")
                    {
                        Seek(start);
                        Require(Encoding.ASCII.GetString(r.ReadBytes(8))=="DATADATA" && Int()==8,"stream version");
                        int payload=Int();
                        Require(Int()==0 && payload>0 && start+20+payload<=next,"stream");
                        Stream();
                        Require(r.BaseStream.Position<=start+20+payload,"stream boundary");
                    }
                    else if(tag=="DATAMRKS" && version==1 && size==83182)
                    {
                        const string marker="fx_muzzle";
                        int at=data.AsSpan(start,bytes).IndexOf(Encoding.ASCII.GetBytes(marker));
                        Require(at>=0,"gun marker");
                        Seek(start+at+marker.Length);
                        Require(Str()=="shotgunbarrel_r","barrel joint");
                        Skip(36);
                        Muzzle=new(-F(),F(),F());
                    }
                    else if(tag.StartsWith("FOLD",StringComparison.Ordinal))
                        Chunks(start,next,depth+1);
                    pos=next;
                }
            }
            void Stream()
            {
                Require(r.ReadByte()==0,"flags");
                int groups=Int();
                Require(groups is 1 or 4,"groups");
                var tris=new List<int>();
                for(int i=0;i<groups;i++)
                {
                    int length=Int();
                    Require(length>0 && length<=30000 && length%3==0,"face count");
                    for(int n=0;n<length;n+=3)
                    {
                        int x=r.ReadUInt16(),y=r.ReadUInt16(),z=r.ReadUInt16();
                        tris.Add(z);tris.Add(y);tris.Add(x);
                    }
                    Skip(13);
                    Require(Str().StartsWith("geo_",StringComparison.Ordinal),"group name");
                }
                int channels=Int();
                Require(channels is 7 or 9,"channels");
                for(int k=0;k<channels;k++)
                    Require(Int()==(k<6?k:k+2) && Int()==4 && Int()==(k==0?4:k<6?2:3),"vertex layout");
                int count=Int(),stride=Int();
                Require(count>0 && count<=8000 && stride==(channels==7?40:56) && tris.Max()<count,"vertices");
                int vb=(int)r.BaseStream.Position;
                Skip(count*stride);
                Require(Int()==3,"triangles");
                string material=Str();
                int slot=material switch {
                    "shd_nob_kommando_common"=>0,"stunmine_shd"=>1,"mat_speshulshoota_standard_common"=>2,
                    _=>throw new InvalidDataException(material)
                };
                Require(Parts[slot]==null,"duplicate material");
                int nBones=Int();
                Require(nBones>=2 && nBones<=RelicRig.Count,"palette");
                var ids=new int[nBones];
                for(int i=0;i<nBones;i++)
                {
                    Skip(48);
                    // The second 4x3 block is the inverse bind matrix. Reflect
                    // both basis and translation; System.Numerics uses row vectors.
                    Matrix m=new(F(),-F(),-F(),0, -F(),F(),F(),0, -F(),F(),F(),0, -F(),F(),F(),1);
                    string name=Str();
                    if(i==0){Require(name=="identity","identity");continue;}
                    int j=Array.IndexOf(rig.Names,name);
                    Require(j>=0 && Math.Abs(m.GetDeterminant()-1)<.001f,"bind "+name);
                    if(loaded[j]) Require(V3.Distance(Inverse[j].Translation,m.Translation)<.001f,"shared bind");
                    loaded[j]=true;ids[i]=j;Inverse[j]=m;
                }
                int end=(int)r.BaseStream.Position;
                var points=new Vertex[count];
                for(int k=0;k<count;k++)
                {
                    if((k&1023)==0)token.ThrowIfCancellationRequested();
                    Seek(vb+k*stride);
                    V3 position=new(-F(),F(),F());
                    int a=r.ReadByte(),b=r.ReadByte(),c=r.ReadByte(),d=r.ReadByte();
                    byte wc=r.ReadByte(),wb=r.ReadByte(),wa=r.ReadByte(),wd=r.ReadByte();
                    Require(wa+wb+wc+wd==255 && (wa==0||a!=0) && (wb==0||b!=0) &&
                        (wc==0||c!=0) && (wd==0||d!=0),"weight");
                    float z=r.ReadByte()*2-255, y=r.ReadByte()*2-255, x=r.ReadByte()*2-255;
                    V3 normal=V3.Normalize(new V3(-x,y,z));
                    Skip(9);
                    P2 uv=new(F(),1-F());
                    Require(position.LengthSquared()<64 && uv.LengthSquared()<36 && normal.LengthSquared()>.99f,"finite");
                    points[k]=new(position,normal,uv,ids[a],ids[b],ids[c],ids[d],wa,wb,wc,wd);
                }
                Parts[slot]=new Part(material,points,tris.ToArray());
                Seek(end);
            }
            Chunks(24,size,0);
        }
    }
    static void Require(bool value,string field)
    {
        if(!value) throw new InvalidDataException("Kommando RGM: "+field);
    }
}
