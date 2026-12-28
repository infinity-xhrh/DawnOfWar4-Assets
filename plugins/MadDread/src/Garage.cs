using System.IO.Compression;
using System.Runtime.InteropServices;
namespace MadDread;

static class Garage {
 internal static readonly string[] Names={"Hull","Left drill","Right drill","Left klaw","Right klaw","Hydraulics","Tunnel mouth"};
 internal static readonly Mesh[] Parts=new Mesh[7];
 internal static readonly Material[] Finish=new Material[7];
 static readonly List<Texture2D> maps=new();
 internal static readonly Material[] Enraged=new Material[6];
 internal static Material Rim,Shadow;
 internal static Mesh Ring,Teeth;
 static Mesh Collar(){
  var points=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();
  void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
   int i=points.Count;
   points.AddRange(new[]{a,b,c,d});
   uv.AddRange(new[]{new Vector2(.1f,.1f),new Vector2(.3f,.1f),new Vector2(.3f,.3f),new Vector2(.1f,.3f)});
   indices.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
  }
  for(int n=0;n<24;n++){
   float step=Mathf.PI/12,start=step*n,end=start+step*(n%3==0?.7f:.94f);
   Vector3 P(float angle,float radius,float height)=>new(Mathf.Sin(angle)*radius,height,Mathf.Cos(angle)*radius);
   float h=n%3==0?.085f:.046f;
   var a=P(start,.78f,h);var b=P(start,1.02f,h);var c=P(end,1.02f,h);var d=P(end,.78f,h);
   Quad(a,b,c,d);
   Quad(b,P(start,1.06f,-.14f),P(end,1.06f,-.14f),c);
   Quad(a,d,P(end,.74f,-.11f),P(start,.74f,-.11f));
   Quad(a,P(start,.74f,-.11f),P(start,1.06f,-.14f),b);
   Quad(d,c,P(end,1.06f,-.14f),P(end,.74f,-.11f));
  }
  var mesh=new Mesh{name="Welded tunnel plates",vertices=points.ToArray(),uv=uv.ToArray(),triangles=indices.ToArray()};
  mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;
 }
 static bool ready;
 static BinaryReader Open(string ext)=>new(new GZipStream(File.OpenRead(Path.Combine(Folder,"Dread."+ext)),CompressionMode.Decompress));
 static Vector3 Vec(BinaryReader r)=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
 static Texture2D Map(BinaryReader r,int size,bool linear,string name){
  var raw=r.ReadBytes(size*size*4);
  if(raw.Length!=size*size*4)throw new EndOfStreamException(name);
  var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,linear){
   name=name,ignoreMipmapLimit=true,filterMode=FilterMode.Trilinear,anisoLevel=2};
  maps.Add(tex);
  int bytes=0;for(int n=size;n>0;n>>=1)bytes+=n*n*4;
  Array.Resize(ref raw,bytes);
  tex.LoadRawTextureData(raw);tex.Apply(true,true);
  return tex;
 }
 internal static void Load(){
  if(ready&&Parts[0]!=null&&Finish[0]!=null)return;
  Free();
  var shader=Shader.Find("HDRP/Lit");
  if(shader==null||!shader.isSupported)throw new InvalidOperationException("Missing HDRP/Lit");
  using var r=Open("mesh");
  if(r.ReadInt32()!=0x3144444D||r.ReadInt32()!=Motion.Count||r.ReadInt32()!=35||r.ReadInt32()!=Parts.Length)
   throw new InvalidDataException("Dread mesh header");
  Motion.Load(r);
  int triples=0,tris=0;
  for(int piece=0;piece<Parts.Length;piece++){
   int n=r.ReadInt32(),m=r.ReadInt32();
   if(n<3||n>65000||m<3||m>250000||m%3!=0)throw new InvalidDataException("Counts");
   tris+=m/3;
   var pos=new Vector3[n];var norm=new Vector3[n];var uv=new Vector2[n];
   var a=MemoryMarshal.Cast<byte,float>(r.ReadBytes(n*32));
   for(int k=0;k<n;k++){
    int i=k*8;pos[k]=new(a[i],a[i+1],a[i+2]);norm[k]=new(a[i+3],a[i+4],a[i+5]);uv[k]=new(a[i+6],a[i+7]);
   }
   var indices=MemoryMarshal.Cast<byte,int>(r.ReadBytes(m*4)).ToArray();
   if(indices.Length!=m||indices.Any(i=>i<0||i>=n))throw new InvalidDataException("Indices");
   var ids=r.ReadBytes(n*8);var weights=new BoneWeight[n];
   for(int k=0;k<n;k++){
    int x=k*8;
    if(ids[x]>=Motion.Count||ids[x+1]>=Motion.Count||ids[x+2]>=Motion.Count||ids[x+3]>=Motion.Count||
     ids[x+4]+ids[x+5]+ids[x+6]+ids[x+7]!=255)throw new InvalidDataException("Skin");
    if(ids[x+6]!=0)triples++;
    weights[k]=new BoneWeight{boneIndex0=ids[x],boneIndex1=ids[x+1],boneIndex2=ids[x+2],boneIndex3=ids[x+3],
     weight0=ids[x+4]/255f,weight1=ids[x+5]/255f,weight2=ids[x+6]/255f,weight3=ids[x+7]/255f};
   }
   var mesh=Parts[piece]=new Mesh{name="Dread "+Names[piece],vertices=pos,normals=norm,uv=uv,triangles=indices};
   mesh.bindposes=Motion.Inverse;mesh.boneWeights=weights;
   mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
  }
  using var textures=Open("tex");
  for(int i=0;i<Finish.Length;i++){
   var mat=Finish[i]=new Material(shader){name="Dread "+Names[i]};
   int sz=i==0?1024:512;
   mat.SetTexture("_BaseColorMap",Map(textures,sz,false,Names[i]+" finish"));
   mat.SetTexture("_MaskMap",Map(textures,sz,true,Names[i]+" mask"));
   mat.SetTexture("_NormalMap",Map(textures,sz,true,Names[i]+" details"));
   mat.SetFloat("_NormalScale",.8f);
   mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.92f);
   mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
   mat.SetColor("_BaseColor",i==6?new Color(.65f,.46f,.29f,1):Color.white);
   if(!HullSurface.Seal(mat))throw new InvalidDataException("HDRP queue");
   mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
  }
  for(int i=0;i<6;i++){
   var glow=Enraged[i]=new Material(Finish[i]){name="Rampage "+Names[i]};
   glow.SetTexture("_EmissiveColorMap",glow.GetTexture("_BaseColorMap"));
   glow.SetColor("_EmissiveColor",new Color(.28f,.028f,.002f,1));
   if(glow.HasProperty("_EmissiveExposureWeight"))glow.SetFloat("_EmissiveExposureWeight",0);
   HullSurface.Seal(glow);
   glow.EnableKeyword("_EMISSIVE_COLOR_MAP");
  }
  var v=new Vector3[49];var t=new int[48*3];
  for(int i=0;i<48;i++){
   float a=2*Mathf.PI*i/48;v[i+1]=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
   t[3*i+1]=i+1;t[3*i+2]=1+(i+1)%48;
  }
  Ring=new Mesh{name="Tunnel entrance",vertices=v,triangles=t};Ring.RecalculateNormals();Ring.RecalculateBounds();
  Teeth=Collar();
  Rim=new Material(shader);Rim.SetColor("_BaseColor",new Color(.95f,.4f,.035f,1));Rim.SetColor("_EmissiveColor",new Color(.2f,.045f,0,1));HullSurface.Seal(Rim);
  Shadow=new Material(shader);Shadow.SetColor("_BaseColor",new Color(.042f,.025f,.013f,1));Shadow.SetFloat("_Smoothness",0);HullSurface.Seal(Shadow);
  if(r.BaseStream.ReadByte()!=-1||textures.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing data");
  ready=true;Info($"Dread art: {tris} triangles, {triples} vertices with 3+ weights, 48 joints, 35 clips. HDRP queues {string.Join(",",Finish.Select(x=>x.renderQueue))}");
 }
 internal static void Free(){
  ready=false;
  if(Teeth!=null)U.Destroy(Teeth);
  if(Rim!=null)U.Destroy(Rim);if(Shadow!=null)U.Destroy(Shadow);if(Ring!=null)U.Destroy(Ring);
  foreach(var p in Parts)if(p!=null)U.Destroy(p);
  foreach(var p in Enraged)if(p!=null)U.Destroy(p);
  Array.Clear(Enraged);
  foreach(var p in Finish)if(p!=null)U.Destroy(p);
  foreach(var p in maps)if(p!=null)U.Destroy(p);
  Array.Clear(Parts);Array.Clear(Finish);maps.Clear();
 }
}
