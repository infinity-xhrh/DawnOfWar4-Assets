using UnityEngine;
using HarmonyLib;
using U=UnityEngine.Object;
using KingArt.Entities;
using Assets.Code.Gameplay.Vehicles;
using System.IO.Compression;
using System.Text;
namespace UnitFoundry;

internal static class Armour {
 internal record Piece(string Bone, Vector3 Pivot)
 {
    public readonly Mesh[] Level = new Mesh[5];
 }
 internal static Piece[] Pieces;
 internal static Material Paint,Energy,Optic;
 static Vector3 Read3(BinaryReader r)=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
 static Texture2D Map(BinaryReader r,int size,bool linear,string name){
  var raw=r.ReadBytes(size*size*4);
  if(raw.Length!=size*size*4)throw new InvalidDataException("Truncated texture");
  var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,linear){name=name,ignoreMipmapLimit=true,filterMode=FilterMode.Trilinear,anisoLevel=1};
  // Unity wants storage for the full mip chain even when regenerating it.
  int bytes=0;
  for(int n=size;n>0;n>>=1)bytes+=n*n*4;
  Array.Resize(ref raw,bytes);
  tex.LoadRawTextureData(raw);
  tex.Apply(true,true);return tex;
 }
 static Mesh Geometry(BinaryReader r,string name){
  var count=r.ReadInt32();var ni=r.ReadInt32();
  if(count is <3 or >250000 || ni is <3 or >800000 || ni%3!=0)throw new InvalidDataException("Geometry length");
  var p=new Vector3[count];var normals=new Vector3[count];var uv=new Vector2[count];
  // Read packed floats in bulk. Repeated native vector calls on every
  // vertex are expensive on the IL2CPP thread.
  var raw = r.ReadBytes(checked(count * 32));
  if (raw.Length != count * 32) throw new EndOfStreamException();
  var values = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(raw);
  for (var i = 0; i < count; i++)
  {
      var offset = 8 * i;
      ref var pos = ref p[i];
      ref var normal = ref normals[i];
      ref var st = ref uv[i];
      pos.x = values[offset]; pos.y = values[offset + 1]; pos.z = values[offset + 2];
      normal.x = values[offset + 3]; normal.y = values[offset + 4]; normal.z = values[offset + 5];
      st.x = values[offset + 6]; st.y = values[offset + 7];
      if (!(pos.x*pos.x + pos.y*pos.y + pos.z*pos.z < 260 &&
            normal.x*normal.x + normal.y*normal.y + normal.z*normal.z < 1.01f &&
            st.x >= 0 && st.x < 1 && st.y >= 0 && st.y < 1))
          throw new InvalidDataException("Invalid vertex");
  }
  var indexBytes = r.ReadBytes(checked(ni * 4));
  if (indexBytes.Length != ni * 4) throw new EndOfStreamException();
  var tri = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(indexBytes);
  foreach (var index in tri)
      if ((uint)index >= count) throw new InvalidDataException("Triangle index");
  var me=new Mesh{name="Red Mork / "+name};
  if(count>65535)me.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
  me.vertices=p;me.normals=normals;me.uv=uv;var cold=new List<int>();var lit=new List<int>();
  for(int i=0;i<tri.Length;i+=3){
   var st=uv[tri[i]];var tile=(int)(st.x*4)+4*(int)(st.y*4);
   var set=tile==9||tile==10?lit:cold;
   set.Add(tri[i]);set.Add(tri[i+1]);set.Add(tri[i+2]);
  }
  me.subMeshCount=lit.Count>0?2:1;
  me.SetTriangles(cold.ToArray(),0);if(lit.Count>0)me.SetTriangles(lit.ToArray(),1);
  me.RecalculateBounds();me.RecalculateTangents();me.UploadMeshData(true);
  return me;
 }
 internal static int Finest { get; private set; }=2;
 internal static bool Shadows { get; private set; }
 internal static int Revision { get; private set; }
 static Texture2D enamel, metal, normal;
 static int tier=-1,next;
 static bool warned;
 static BinaryReader Open(string ext,string magic,int index){
  using var file=File.OpenRead(Path.Combine(Plugin.Folder,"Morkanaut."+ext));
  using var header=new BinaryReader(file);
  if(Encoding.ASCII.GetString(header.ReadBytes(4))!=magic) throw new InvalidDataException("Wrong art version");
  file.Position=4+8*index;
  int start=header.ReadInt32(),size=header.ReadInt32();
  if(start<4 || size<16 || size>64*1024*1024 || start+(long)size>file.Length)
      throw new InvalidDataException("Invalid art chunk");
  file.Position=start;
  var chunk=new MemoryStream(header.ReadBytes(size),false);
  return new BinaryReader(new GZipStream(chunk,CompressionMode.Decompress));
 }
 static void MeshLevel(int level){
  if(Pieces!=null && Pieces.All(p=>p.Level[level]!=null))return;
  using var r=Open("lod","GEO1",level);
  var parts=Pieces??new Piece[15];
  for(int i=0;i<parts.Length;i++){
   var key=Encoding.ASCII.GetString(r.ReadBytes(24)).TrimEnd('\0');
   var pivot=Read3(r);
   var p=parts[i]??=new Piece(key,pivot);
   if(key!=p.Bone || (pivot-p.Pivot).sqrMagnitude>.00001f)throw new InvalidDataException("LOD pivot "+key);
   var me=Geometry(r,key+" LOD"+level);
   if(p.Level.Any(other=>other!=null && me.subMeshCount!=other.subMeshCount))throw new InvalidDataException("LOD materials "+key);
   p.Level[level]=me;
  }
  if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Extra geometry data");
  Pieces=parts;
 }
 static void Surface(int quality){
  if(quality==tier && Paint!=null && Energy!=null && Optic!=null && enamel!=null && metal!=null && (quality==0 || normal!=null))return;
  using var r=Open("mrk","TEX1",quality);
  int size=512<<quality;
  var baseTex=Map(r,size,false,"Chipped enamel");
  var mask=Map(r,size,true,"Iron, occlusion and smoothness");
  var dents=quality==0?null:Map(r,size,true,"Pitted metal");
  if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Extra texture data");
  var sh=Shader.Find("HDRP/Lit");
  if(sh==null||!sh.isSupported)throw new InvalidOperationException("HDRP/Lit unavailable");
  var mat=Paint!=null?Paint:new Material(sh){name="Mork / scarred red armour"};
  mat.SetTexture("_NormalMap",dents);
  mat.SetFloat("_NormalScale",dents!=null?.74f:0);
  mat.SetTexture("_BaseColorMap",baseTex);mat.SetColor("_BaseColor",Color.white);
  mat.EnableKeyword("_MASKMAP");mat.SetTexture("_MaskMap",mask);
  mat.SetFloat("_Metallic",.07f);mat.SetFloat("_Smoothness",.11f);
  // The shipped Lit variant may have the emissive texture keyword stripped.
  // Keep the hull non-emissive and the energy channels on their own draw.
  mat.SetColor("_EmissiveColor",Color.black);
  mat.DisableKeyword("_EMISSIVE_COLOR_MAP");
  mat.SetFloat("_MetallicRemapMin",0f);mat.SetFloat("_MetallicRemapMax",1f);
  mat.SetFloat("_SmoothnessRemapMin",0f);mat.SetFloat("_SmoothnessRemapMax",1f);
  bool validated=HullSurface.Seal(mat);
  mat.EnableKeyword("_MASKMAP");mat.DisableKeyword("_EMISSIVE_COLOR_MAP");
  mat.SetColor("_EmissiveColor",Color.black);

  if(dents!=null){mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");}
  else mat.DisableKeyword("_NORMALMAP");
  if(Energy==null)Energy=new Material(mat){name="Mork / ionised gas"};
  else Energy.CopyPropertiesFromMaterial(mat);
  // Material.CopyPropertiesFromMaterial need not copy pass enablement.
  bool energyValid=HullSurface.Seal(Energy);
  Energy.EnableKeyword("_MASKMAP");Energy.DisableKeyword("_EMISSIVE_COLOR_MAP");
  if(dents!=null){Energy.EnableKeyword("_NORMALMAP");Energy.EnableKeyword("_NORMALMAP_TANGENT_SPACE");}
  else Energy.DisableKeyword("_NORMALMAP");
  Energy.SetColor("_EmissiveColor",new Color(.001f,.115f,.216f,1f));
  if(Energy.HasProperty("_EmissiveExposureWeight"))Energy.SetFloat("_EmissiveExposureWeight",0f);
  // Use the same submesh for the four amber prongs and the eye's core at every LOD.
  if(Optic==null)Optic=new Material(Energy){name="Mork / traktor lens"};
  else Optic.CopyPropertiesFromMaterial(Energy);
  HullSurface.Seal(Optic);
  Optic.SetColor("_EmissiveColor",new Color(.32f,.172f,.014f,1f));
  if(Optic.HasProperty("_EmissiveExposureWeight"))Optic.SetFloat("_EmissiveExposureWeight",0f);
  if(enamel!=null)U.Destroy(enamel);
  if(metal!=null)U.Destroy(metal);
  if(normal!=null)U.Destroy(normal);
  enamel=baseTex;metal=mask;normal=dents;Paint=mat;tier=quality;
  Plugin.Msg.LogInfo($"Armour {size}px, mip levels={baseTex.mipmapCount}, normal={dents!=null}, opaque validated={validated}/{energyValid}, queues={mat.renderQueue}/{Energy.renderQueue}/{Optic.renderQueue}, depth={mat.GetFloat("_ZWrite")}, decals={mat.GetFloat("_SupportDecals")}, MV={mat.GetShaderPassEnabled("MotionVectors")}.");
 }
 static void Configure(GraphicsProfile.Options q){
  var timer=System.Diagnostics.Stopwatch.StartNew();
  for(int i=4;i>=q.Finest;i--)MeshLevel(i);
  Surface(q.Texture);
  Finest=q.Finest;Shadows=q.Shadows;Revision++;
  Plugin.Msg.LogInfo($"Quality LOD{Finest}-4, maps {512<<tier}, shadows={Shadows}, system mip limit {QualitySettings.globalTextureMipmapLimit}, setup {timer.ElapsedMilliseconds}ms.");
 }
 internal static void Load(){
  next=0;warned=false;
  Configure(GraphicsProfile.Read());
 }
 internal static void Poll(){
  if(--next>0 || warned)return;
  next=60;
  try{
   var q=GraphicsProfile.Read();
   if(q.Finest!=Finest || q.Texture!=tier || q.Shadows!=Shadows)Configure(q);
  }catch(Exception ex){warned=true;Plugin.Msg.LogWarning("Quality change ignored: "+ex);}
 }
}
