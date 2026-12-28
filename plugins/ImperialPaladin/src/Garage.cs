using System.IO.Compression;
using System.Runtime.InteropServices;
namespace ImperialPaladin;

static class Garage {
 internal static readonly string[] Names={"Carapace","Battle cannon","Reaper chainsword"};
 internal static readonly Mesh[] Parts=new Mesh[3];
 internal static readonly Material[] Finish=new Material[3];
 static readonly List<Texture2D> maps=new();
 static bool ready;
 static int quality;
 internal static void RefreshQuality(){
  if(!ready)return;
  int current=QualitySettings.GetQualityLevel();
  foreach(var mat in Finish){
   if(mat==null)continue;
   if(current==quality&&mat.renderQueue==HullSurface.VehicleQueue&&mat.IsKeywordEnabled("_DISABLE_DECALS"))continue;
   if(!HullSurface.Seal(mat))throw new InvalidDataException("HDRP reset");
   MapsOn(mat);
  }
  quality=current;
 }
 static void MapsOn(Material mat){
  mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
 }
 static BinaryReader Open(string ext)=>new(new GZipStream(File.OpenRead(Path.Combine(Folder,"Paladin."+ext)),CompressionMode.Decompress));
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
  if(r.ReadInt32()!=0x31504B49||r.ReadInt32()!=Motion.Count||r.ReadInt32()!=33||r.ReadInt32()!=Parts.Length)
   throw new InvalidDataException("Paladin mesh header");
  Motion.Load(r);
  if(Motion.Names[52]!="cup_r"||Motion.Names[44]!="cup_l"||Motion.Names[34]!="chestgun_vertical_r")
   throw new InvalidDataException("Incorrect Paladin rig");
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
   var mesh=Parts[piece]=new Mesh{name="Paladin "+Names[piece],vertices=pos,normals=norm,uv=uv,triangles=indices};
   mesh.bindposes=Motion.Inverse;mesh.boneWeights=weights;
   mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
  }
  using var textures=Open("tex");
  for(int i=0;i<Finish.Length;i++){
   var mat=Finish[i]=new Material(shader){name="Paladin "+Names[i]};
   int sz=i==0?2048:512;
   mat.SetTexture("_BaseColorMap",Map(textures,sz,false,Names[i]+" finish"));
   mat.SetTexture("_MaskMap",Map(textures,sz,true,Names[i]+" mask"));
   mat.SetTexture("_NormalMap",Map(textures,sz,true,Names[i]+" details"));
   mat.SetFloat("_NormalScale",.8f);
   mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.92f);
   mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
   mat.SetColor("_BaseColor",Color.white);
   if(!HullSurface.Seal(mat))throw new InvalidDataException("HDRP queue");
   MapsOn(mat);
  }
  if(r.BaseStream.ReadByte()!=-1||textures.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing data");
  quality=QualitySettings.GetQualityLevel();
  ready=true;Info($"Paladin art: {tris} triangles, {triples} vertices with 3+ weights, 55 joints, 33 clips. HDRP queues {string.Join(",",Finish.Select(x=>x.renderQueue))}");
 }
 internal static void Free(){
  ready=false;Motion.Clear();
  foreach(var p in Parts)if(p!=null)U.Destroy(p);
  foreach(var p in Finish)if(p!=null)U.Destroy(p);
  foreach(var p in maps)if(p!=null)U.Destroy(p);
  Array.Clear(Parts);Array.Clear(Finish);maps.Clear();
 }
}

