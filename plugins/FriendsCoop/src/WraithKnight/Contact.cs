using static System.MathF;
using static WraithKnight.Skills;
using UnityEngine.Rendering.HighDefinition;
namespace WraithKnight;
sealed partial class Fx {
 readonly Light[] lampsFX=new Light[7];
 readonly bool[] lit=new bool[7];
 int contactId;
 void EmitLight(int slot,int id,Vector3 pos,float age,float gain){
  var curve=localCurves[id];
  if(age<0||age>=curve.life||lit[slot])return;
  lit[slot]=true;
  float u=age/curve.life;
  var lamp=lampsFX[slot];
  if(lamp==null){
   var obj=new GameObject("WK local "+id){layer=layer};obj.transform.SetParent(host.transform,false);
   lamp=lampsFX[slot]=obj.AddComponent<Light>();lamp.type=LightType.Point;lamp.shadows=LightShadows.None;
   if(obj.GetComponent<HDAdditionalLightData>()==null)obj.AddComponent<HDAdditionalLightData>();
   lamp.renderingLayerMask=unchecked((int)mask)|1;
   lamp.lightUnit=UnityEngine.Rendering.LightUnit.Candela;
  }
  lamp.transform.position=pos;lamp.range=Max(.1f,curve.At(0,u,6));
  lamp.color=new Color(curve.At(2,u,6),curve.At(3,u,6),curve.At(4,u,6));
  lamp.intensity=curve.At(1,u,6)*curve.At(5,u,6)*daylight*gain;
  lamp.enabled=true;

 }
 void BeginActions(){
  if(daylight<=0){
   float sun=0;
   foreach(var source in U.FindObjectsByType<Light>(FindObjectsSortMode.None)){
    if(source!=null&&source.enabled&&source.type==LightType.Directional)sun=Max(sun,source.intensity);
   }
   daylight=sun>0?Math.Clamp(sun,1500f,140000f):60000;
   Info($"ACT sun={sun} gain={daylight}");
  }
  Array.Clear(lit,0,lit.Length);
 }
 readonly Batch[] portal=new Batch[2];
 readonly Material[] stains=new Material[2];
 void EndActions(){
  vectors?.Flush();foreach(var q in portal)q?.Flush();
  foreach(var q in flashBatch)q?.Flush();
  for(int j=0;j<lit.Length;j++)if(!lit[j]&&lampsFX[j]!=null&&lampsFX[j].enabled)lampsFX[j].enabled=false;
 }
 void FreeActions(){
  vectors?.Free();foreach(var q in portal)q?.Free();foreach(var q in flashBatch)q?.Free();
  foreach(var m in stains)if(m!=null)U.Destroy(m);
 }
 void PrepareStain(int i){
   var q=localCurves[i==0?10354:10641];
   if(portal[i]==null){
    var mat=stains[i]=new Material(MaterialFor(Depth)){name="WK portal "+q.id};
    if(i==0){
     mat.SetTexture("_UnlitColorMap",groundPigment);mat.SetTexture("_EmissiveColorMap",groundPigment);
     mat.SetColor("_EmissiveColor",Color.clear);
     HDMaterial.ValidateMaterial(mat);mat.renderQueue=3000;
    }else VectorPass(mat,0,groundNormal);
    portal[i]=new Batch(host.transform,layer,mask,Haze,mat);
   }
 }
 void RiftGround(Vector3 p,float age){
  // Source decals 10354 and 10641 share fx_webportal_grnd.
  // Approximate normal-only terrain relief with a low strength screen-space vector.

  if(age<0||age>=30)return;
  for(int i=0;i<2;i++){
   var q=localCurves[i==0?10354:10641];float u=age/q.life;
   if(u>=1)continue;
   float alpha=q.At(5,u,6);if(alpha<.002f)continue;
   PrepareStain(i);
   if(i==0)stains[i].SetColor("_UnlitColor",new Color(q.At(2,u,6),q.At(3,u,6),q.At(4,u,6),alpha*.92f));
   else stains[i].SetFloat("_DistortionScale",alpha*5.1f);
   float r=q.At(0,u,6)*.56f;
   float rotation=i==0?.17453f:.01745f;
   Grid(p,XY(rotation)*r,XY(rotation+PI/2)*r,8,.27f);
   for(int y=0;y<8;y++)for(int x=0;x<8;x++){
    int j=y*9+x;
    portal[i].LensTile(patch[j],patch[j+9],patch[j+10],patch[j+1],x,y,.125f);
   }

  }
 }
}
