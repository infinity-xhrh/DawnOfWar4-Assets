using System.Text;
using P2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;
using Matrix=System.Numerics.Matrix4x4;

namespace Bloodthirster;

// Relic Chunky 4.1, MRGM v8. Only the supplied demonboss body and armour
// layouts are accepted. Each chunk has its own vertex stream and joint palette.
internal sealed class RelicMesh
{
    public const string Armour="demonboss_standard_common.rgm";
    public readonly record struct Vertex(V3 Position,V3 Normal,P2 UV,
        int A,int B,int C,int D,byte Wa,byte Wb,byte Wc,byte Wd);
    public sealed record Part(string Name, Vertex[] Points, int[] Faces);
    public readonly Part[] Parts=new Part[2];
    public readonly Matrix[] Inverse=new Matrix[RelicRig.Count];
    public readonly record struct Marker(int Bone,V3 Offset);
    public readonly Dictionary<string,Marker> Markers=new(StringComparer.Ordinal);
    internal RelicMesh(string folder,RelicRig rig,CancellationToken token=default)
    {
        var loaded=new bool[RelicRig.Count];
        Array.Fill(Inverse,Matrix.Identity);
        Read(Path.Combine(folder,Armour),1204888);
        Require(Parts.All(p=>p!=null) && loaded.Count(x=>x)==132 && loaded[124],"incomplete palette");
        Require(Parts.Sum(p=>p.Points.Length)==17750 && Parts.Sum(p=>p.Faces.Length)==23080*3,"counts");
        Require(Markers.Count==33 && Markers["fx_eye_l"].Bone==24 && Markers["fx_tail_end"].Bone==124,"markers");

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
                    else if(tag=="DATAMRKS" && version==1)
                    {
                        Seek(start);
                        int count=Int();
                        Require(count==36,"marker count");
                        for(int i=0;i<count;i++)
                        {
                            string key=Str();
                            int len=Int();
                            Require(len>=0 && len<64,"anchor length");
                            string anchor=Encoding.ASCII.GetString(r.ReadBytes(len));
                            Skip(36);
                            V3 offset=new(-F(),F(),F());
                            Skip(4);
                            if(len==0)continue;
                            int index=Array.IndexOf(rig.Names,anchor);
                            Require(index>=0 && offset.LengthSquared()<512,"marker "+key);
                            Markers.Add(key,new(index,offset));
                        }
                        Require(r.BaseStream.Position==next,"marker block");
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
                Require(groups is 1 or 31,"groups");
                var tris=new List<int>();
                for(int i=0;i<groups;i++)
                {
                    int length=Int();
                    Require(length>0 && length<=41076 && length%3==0,"face count");
                    for(int n=0;n<length;n+=3)
                    {
                        int x=r.ReadUInt16(),y=r.ReadUInt16(),z=r.ReadUInt16();
                        tris.Add(z);tris.Add(y);tris.Add(x);
                    }
                    Skip(13);
                    Require(Str().StartsWith("geo_",StringComparison.Ordinal),"group name");
                }
                int channels=Int();
                Require(channels==9,"channels");
                for(int k=0;k<channels;k++)
                    Require(Int()==(k<6?k:k+2) && Int()==4 && Int()==(k==0?4:k<6?2:3),"vertex layout");
                int count=Int(),stride=Int();
                Require(count>0 && count<=9543 && stride==56 && tris.Max()<count,"vertices");
                int vb=(int)r.BaseStream.Position;
                Skip(count*stride);
                Require(Int()==3,"triangles");
                string material=Str();
                int slot=material switch {
                    "shd_demonboss"=>0,"armour"=>1,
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
                    Require(position.LengthSquared()<1800 && uv.LengthSquared()<36 && normal.LengthSquared()>.99f,"finite");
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
        if(!value) throw new InvalidDataException("Bloodthirster RGM: "+field);
    }
}
