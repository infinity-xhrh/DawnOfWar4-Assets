using System.IO.Compression;
using System.Runtime.InteropServices;
namespace PhantomTitan;

static class Garage {
 internal static readonly string[] Names={"Alaitoc Standard","Wraithcannon L","Wraithcannon R"};
 internal static readonly Mesh[] Parts=new Mesh[Names.Length];
 internal static readonly Material[] Finish=new Material[Names.Length];
 internal static readonly Vector3[] Tip=new Vector3[2],Axis=new Vector3[2];
 static readonly float[,] recoil=new float[2,17];
 static readonly List<Texture2D> maps=new();
 static bool ready;
 static BinaryReader Open(string ext)=>new(new GZipStream(File.OpenRead(Path.Combine(Folder,"Phantom."+ext)),CompressionMode.Decompress));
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
 internal static float Kick(int side,float t){
  float k=Math.Clamp(30*t,0,16);int lo=Math.Min((int)k,15);
  return Mathf.Lerp(recoil[side,lo],recoil[side,lo+1],k-lo);
 }
 internal static void Load(){
  if(ready&&Parts[0]!=null&&Finish[0]!=null)return;
  Free();
  var shader=Shader.Find("HDRP/Lit");
  if(shader==null||!shader.isSupported)throw new InvalidOperationException("Missing HDRP/Lit");
  using var r=Open("mesh");
  if(r.ReadInt32()!=0x31544850||r.ReadInt32()!=Motion.Count||r.ReadInt32()!=6||r.ReadInt32()!=Parts.Length)
   throw new InvalidDataException("Phantom mesh header");
  Motion.Load(r);
  if(Motion.Names[25]!="armcannonbarrel_l"||Motion.Names[48]!="armcannonbarrel_r")throw new InvalidDataException("Barrel joints");
  for(int j=0;j<2;j++){
   Tip[j]=Vec(r);Axis[j]=Vec(r);
   for(int i=0;i<17;i++)recoil[j,i]=r.ReadSingle();
  }
  int triples=0,tris=0,vertices=0;
  for(int piece=0;piece<Parts.Length;piece++){
   int n=r.ReadInt32(),m=r.ReadInt32();
   if(n<3||n>65000||m<3||m>250000||m%3!=0)throw new InvalidDataException("Counts");
   tris+=m/3;vertices+=n;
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
   var mesh=Parts[piece]=new Mesh{name="Phantom "+Names[piece],vertices=pos,normals=norm,uv=uv,triangles=indices};
   mesh.bindposes=Motion.Inverse;mesh.boneWeights=weights;
   mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
  }
  if(vertices!=14884||tris!=18518||triples!=88)throw new InvalidDataException("Expected the complete Standard model and paired Wraithcannons");
  using var textures=Open("tex");
  if(textures.ReadInt32()!=0x32585450)throw new InvalidDataException("Alaitoc texture header");
  for(int i=0;i<Finish.Length;i++){
   var mat=Finish[i]=new Material(shader){name="Phantom "+Names[i]};
   int sz=i==0?2048:512;
   mat.SetTexture("_BaseColorMap",Map(textures,sz,false,Names[i]+" paint"));
   mat.SetTexture("_MaskMap",Map(textures,sz,true,Names[i]+" mask"));
   mat.SetTexture("_NormalMap",Map(textures,sz,true,Names[i]+" details"));
   mat.SetTexture("_EmissiveColorMap",Map(textures,sz,false,Names[i]+" light"));
   mat.SetColor("_BaseColor",new Color(1.0f,1.12f,1.315f,1));
   mat.SetFloat("_NormalScale",.84f);
   mat.SetFloat("_Metallic",i==0?.34f:.56f);
   mat.SetFloat("_Smoothness",.52f);
   mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",1);
   mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
   if(mat.HasProperty("_EmissiveExposureWeight"))mat.SetFloat("_EmissiveExposureWeight",0);
   HullSurface.Seal(mat);
   mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
   mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
   mat.SetColor("_EmissiveColor",new Color(.067f,.075f,.0815f,1));
  }
  if(r.BaseStream.ReadByte()!=-1||textures.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing data");
  ready=true;Info($"Phantom art: {tris} triangles, {triples} vertices with 3+ weights, 67 joints, 6 motions + 2 recoil. HDRP queues {string.Join(",",Finish.Select(x=>x.renderQueue))}");
 }
 internal static void Free(){
  ready=false;
  foreach(var p in Parts)if(p!=null)U.Destroy(p);
  foreach(var p in Finish)if(p!=null)U.Destroy(p);
  foreach(var p in maps)if(p!=null)U.Destroy(p);
  Array.Clear(Parts);Array.Clear(Finish);maps.Clear();
 }
}
