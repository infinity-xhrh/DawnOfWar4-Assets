using static WraithKnight.WkReader;
using System.Runtime.InteropServices;
namespace WraithKnight;

static class Garage {
 internal static readonly string[] Names=WkReader.Names;
 internal static readonly Mesh[] Parts=new Mesh[Names.Length];
 internal static readonly Material[] Finish=new Material[Names.Length];
 internal static readonly Vector3[] Tip=new Vector3[2],Axis=new Vector3[2];
 static readonly float[,] recoil=new float[2,17];
 static readonly List<Texture2D> maps=new();
 static bool ready;
 internal static bool Ready=>ready&&Parts[0]!=null&&Finish[0]!=null;
 internal static void Rig(RawGarage g){
   Motion.CommitRaw(g.motion);
   for(int j=0;j<2;j++){
    Tip[j]=new(g.tips[j*3],g.tips[j*3+1],g.tips[j*3+2]);
    Axis[j]=new(g.axes[j*3],g.axes[j*3+1],g.axes[j*3+2]);
    for(int i=0;i<17;i++)recoil[j,i]=g.recoil[j,i];
   }
 }
 internal static void Part(RawPart p){
   if(Marshal.SizeOf<Vector3>()!=12||Marshal.SizeOf<Vector2>()!=8||Marshal.SizeOf<BoneWeight>()!=32||
      Marshal.OffsetOf<BoneWeight>("m_BoneIndex0").ToInt32()!=16||Marshal.OffsetOf<BoneWeight>("m_Weight0").ToInt32()!=0)
    throw new InvalidDataException("Mesh layout");
   var mesh=Parts[p.Index]=new Mesh{name="Wraithknight "+Names[p.Index],hideFlags=HideFlags.DontUnloadUnusedAsset};
   mesh.vertices=MemoryMarshal.Cast<float,Vector3>(p.Pos.AsSpan()).ToArray();
   mesh.normals=MemoryMarshal.Cast<float,Vector3>(p.Norm.AsSpan()).ToArray();
   mesh.uv=MemoryMarshal.Cast<float,Vector2>(p.UV.AsSpan()).ToArray();
   mesh.triangles=p.Indices;mesh.bindposes=Motion.Inverse;
   mesh.boneWeights=MemoryMarshal.Cast<byte,BoneWeight>(p.Skin.AsSpan()).ToArray();
   mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
 }
 internal static void Texture(RawTex rt){
   if(maps.Count!=3*rt.part+rt.slot)throw new InvalidDataException("Texture order");
   var tex=new Texture2D(rt.size,rt.size,TextureFormat.RGBA32,true,rt.linear,true){
    name=rt.name,ignoreMipmapLimit=true,filterMode=FilterMode.Trilinear,anisoLevel=8,mipMapBias=-.5f,hideFlags=HideFlags.DontUnloadUnusedAsset};
   maps.Add(tex);
   Preload.Upload(tex,rt.mips);
 }
 internal static void MaterialStep(int i){
  var shader=Shader.Find("HDRP/Lit");
  if(shader==null||!shader.isSupported)throw new InvalidOperationException("Missing HDRP/Lit");
  {
   var mat=Finish[i]=new Material(shader){name="Wraithknight "+Names[i],hideFlags=HideFlags.DontUnloadUnusedAsset};
   var paint=maps[i*3];
   mat.SetTexture("_BaseColorMap",paint);
   mat.SetTexture("_MaskMap",maps[i*3+1]);
   mat.SetTexture("_NormalMap",maps[i*3+2]);
   mat.SetColor("_BaseColor",new Color(.96f,1.14f,1.14f));
   if(mat.HasProperty("_NormalMapSpace"))mat.SetFloat("_NormalMapSpace",0f);
   mat.SetFloat("_NormalScale",1.16f);
   mat.SetFloat("_Metallic",i==0?.20f:.55f);
   mat.SetFloat("_Smoothness",.55f);
   mat.SetFloat("_MetallicRemapMin",.02f);mat.SetFloat("_MetallicRemapMax",i==0?.39f:.62f);
   mat.SetFloat("_SmoothnessRemapMin",.20f);mat.SetFloat("_SmoothnessRemapMax",.86f);
   if(mat.HasProperty("_AORemapMin"))mat.SetFloat("_AORemapMin",.25f);
   if(mat.HasProperty("_AORemapMax"))mat.SetFloat("_AORemapMax",1f);
   mat.SetTexture("_EmissiveColorMap",paint);
   mat.SetColor("_EmissiveColor",new Color(.003f,.009f,.017f));
   if(mat.HasProperty("_EmissiveExposureWeight"))mat.SetFloat("_EmissiveExposureWeight",0f);
   if(mat.HasProperty("_EmissiveColorLDR"))mat.SetColor("_EmissiveColorLDR",Color.black);
   if(mat.HasProperty("_EmissiveIntensity"))mat.SetFloat("_EmissiveIntensity",0f);
   Validate(mat);
  }
  if(i==Finish.Length-1){
   if(maps.Count!=9||Finish.Any(m=>m==null)||Parts.Any(p=>p==null)||!Motion.Loaded)throw new InvalidDataException("Incomplete rig");
   ready=true;
   Info($"Wraithknight art: 18518 triangles, 88 vertices with 3+ weights, 67 joints, 40 source tracks. HDRP queues {string.Join(",",Finish.Select(x=>x.renderQueue))}");
  }
 }
 internal static void Validate(Material mat){
   HullSurface.Seal(mat);
   mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
   mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
 }
 internal static float Kick(int side,float t){
  float k=Math.Clamp(30*t,0,16);int lo=Math.Min((int)k,15);
  return Mathf.Lerp(recoil[side,lo],recoil[side,lo+1],k-lo);
 }
 internal static void Free(){
  ready=false;Motion.Free();
  foreach(var p in Parts)if(p!=null)U.Destroy(p);
  foreach(var p in Finish)if(p!=null)U.Destroy(p);
  foreach(var p in maps)if(p!=null)U.Destroy(p);
  Array.Clear(Parts);Array.Clear(Finish);maps.Clear();
 }
}
