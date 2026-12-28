using System.IO.Compression;
using System.Runtime.InteropServices;
namespace Tankbustas;

static class Garage {
 internal static Mesh mesh;
 internal static Material enamel;
 static Texture2D atlas;
 static BinaryReader Data(string name)=>new(new GZipStream(File.OpenRead(Path.Combine(Folder,name)),CompressionMode.Decompress));
 internal static void Load(){
  if(mesh!=null&&enamel!=null&&atlas!=null)return;
  Free();
  var shader=Shader.Find("HDRP/Lit");
  if(shader==null||!shader.isSupported)throw new Exception("HDRP/Lit unavailable");
  using var tex=Data("Boy.tex");
  var raw=tex.ReadBytes(4194304);
  if(raw.Length!=4194304)throw new InvalidDataException("Atlas");
  Array.Resize(ref raw,5592404);
  atlas=new Texture2D(1024,1024,TextureFormat.RGBA32,true,false){name="Tankbusta | armour",ignoreMipmapLimit=true,filterMode=FilterMode.Trilinear,anisoLevel=2};
  atlas.LoadRawTextureData(raw);atlas.Apply(true,true);
  enamel=new Material(shader){name="Tankbusta | plates"};
  enamel.SetTexture("_BaseColorMap",atlas);enamel.SetColor("_BaseColor",Color.white);
  enamel.SetFloat("_Metallic",.14f);enamel.SetFloat("_Smoothness",.34f);
  HullSurface.Seal(enamel);
  using var r=Data("Boy.mesh");
  if(r.ReadInt32()!=0x314f4254)throw new InvalidDataException("Boy header");
  int n=r.ReadInt32(),m=r.ReadInt32();
  if(n!=5916||m!=20541)throw new InvalidDataException("Geometry");
  Motion.Load(r);
  var pos=new Vector3[n];var norm=new Vector3[n];var uv=new Vector2[n];
  var a=MemoryMarshal.Cast<byte,float>(r.ReadBytes(n*32));
  for(int k=0;k<n;k++){
   int i=k*8;pos[k]=new(a[i],a[i+1],a[i+2]);norm[k]=new(a[i+3],a[i+4],a[i+5]);uv[k]=new(a[i+6],a[i+7]);
  }
  var tris=MemoryMarshal.Cast<byte,int>(r.ReadBytes(m*4)).ToArray();
  if(tris.Length!=m||tris.Any(v=>v<0||v>=n))throw new InvalidDataException("Indices");
  var ids=r.ReadBytes(n*8);
  var weights=new BoneWeight[n];
  for(int k=0;k<n;k++){
   int i=k*8;
   if(ids[i]>=55||ids[i+1]>=55||ids[i+2]>=55||ids[i+3]>=55||
      ids[i+4]+ids[i+5]+ids[i+6]+ids[i+7]!=255)throw new InvalidDataException("Skin weights");
   weights[k]=new BoneWeight{boneIndex0=ids[i],boneIndex1=ids[i+1],boneIndex2=ids[i+2],boneIndex3=ids[i+3],
    weight0=ids[i+4]/255f,weight1=ids[i+5]/255f,weight2=ids[i+6]/255f,weight3=ids[i+7]/255f};
  }
  mesh=new Mesh{name="Tankbusta | four rokkits",vertices=pos,normals=norm,uv=uv,triangles=tris,bindposes=Motion.Inverse,boneWeights=weights};
  mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
  Info($"Tankbusta rig ready | 55 bones / {m/3} triangles / 7 clips | queue={enamel.renderQueue}");
 }
 internal static void Free(){
  if(mesh!=null)U.Destroy(mesh);
  if(enamel!=null)U.Destroy(enamel);
  if(atlas!=null)U.Destroy(atlas);
  mesh=null;atlas=null;enamel=null;
 }
}
