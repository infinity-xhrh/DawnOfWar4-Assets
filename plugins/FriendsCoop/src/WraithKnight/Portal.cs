using static WraithKnight.WkReader;
using System.IO.Compression;
using UnityEngine.Rendering.HighDefinition;
using static WraithKnight.Skills;
using V=Vectrics.Vector2D;
namespace WraithKnight;
sealed partial class Fx {
 // Geometry, skinning samples, DDS atlas UVs and billboard flags come from the six
 // EntranceStage assets. Their game clock is 8 s, with deployment at tick 76.
 static Face[][] entrance;
 static Texture2D atlas;
 static Material normalPortal,addPortal;
 internal static void UploadPortal(Portal portal){
  if(atlas==null)throw new InvalidDataException("No portal atlas");
  entrance=portal.Faces;
  Material Build(bool alpha){
   var m=new Material(MaterialFor(Blue)){hideFlags=HideFlags.DontUnloadUnusedAsset};
   var unlit=m.HasProperty("_UnlitColor");var c=Color.white*(alpha?.85f:1.25f);c.a=1;
   m.SetFloat("_BlendMode",alpha?0:1);
   m.SetTexture(unlit?"_UnlitColorMap":"_BaseColorMap",atlas);m.SetTexture("_EmissiveColorMap",atlas);
   m.SetColor(unlit?"_UnlitColor":"_BaseColor",c);m.SetColor("_EmissiveColor",alpha?Color.clear:c*.62f);
   HDMaterial.ValidateMaterial(m);m.EnableKeyword("_EMISSIVE_COLOR_MAP");m.renderQueue=alpha?3015:3016;
   return m;
  }
  normalPortal=Build(true);addPortal=Build(false);
  Info($"WK gate ready {atlas.width}x{atlas.height}, {entrance.Length} samples");
 }
 static void FreePortal(){
  if(normalPortal!=null)U.Destroy(normalPortal);
  if(addPortal!=null)U.Destroy(addPortal);
  if(atlas!=null)U.Destroy(atlas);
  normalPortal=addPortal=null;atlas=null;entrance=null;
 }
 static GateLight gates;
 internal static void ShowGates(){
  if(gates==null)return;gates.Draw();
 }
 sealed class GateLight:IDisposable{
  readonly GameObject host=new("WK | Webway");
  readonly Batch normal,add,preview;
  readonly Dictionary<int,(int start,GameObject root)> playing=new();
  readonly List<int> finished=new();
  readonly Dictionary<int,int> sounded=new();
  readonly AudioSource music;
  int musician;
  int stamp=-1;
  float clock;
  // The entrance reveal is a separate 2D cue. Its tail outlives the effect.
  void Reveal(int id,int start,int tick){
   if(tick<76||tick>=128||Sound.Reveal==null)return;
   if(sounded.TryGetValue(id,out var prior)&&prior==start)return;
   if(!Webway.Returned(id)||!Webway.Sent(id))return;
   sounded[id]=start;
   if(music.isPlaying)music.Stop();
   musician=id;music.clip=Sound.Reveal;music.Play();
   Info($"WK reveal id={id} age={tick} playing={music.isPlaying} channels={music.clip.channels} seconds={music.clip.length:F3}");
  }
  internal GateLight(int layer,uint mask){
   if(entrance==null||atlas==null)throw new InvalidOperationException("Portal pending");
   music=host.AddComponent<AudioSource>();music.playOnAwake=false;music.loop=false;
   music.spatialBlend=0;music.dopplerLevel=0;music.volume=.48f;
   normal=new(host.transform,layer,mask,Paper,normalPortal);
   add=new(host.transform,layer,mask,Paper,addPortal);
   preview=new(host.transform,layer,mask,Blue);
  }
  void Play(int id,int start,Vector3 p){
   if(playing.TryGetValue(id,out var prev)){
    if(prev.start==start)return;
    U.Destroy(prev.root);
   }
   if(id<0&&musician==-id&&music.isPlaying)music.Stop();
   var root=new GameObject("WK | transit cue");root.transform.position=p;
   new Sound(root).Play("EntrancePortalV5",.69f);playing[id]=(start,root);
  }
  public void Dispose(){
   foreach(var item in playing.Values)U.Destroy(item.root);playing.Clear();
   normal.Free();add.Free();preview.Free();U.Destroy(host);
  }
  internal void Draw(){
   var g=ServiceLocator.GetService<Game>();if(g==null||!g.IsBattleRunning)return;
   var cam=ServiceLocator.GetService<KingArt.RTSCamera.Public.ICameraManager>()?.MainCamera??Camera.main;
   if(cam==null)return;
   var right=cam.transform.right;var up=cam.transform.up;var look=cam.transform.forward;
   var now=g._battle.CurrentTick;
   if(stamp!=now){stamp=now;clock=Time.time;}
   int half=Time.time-clock>=.03125f?1:0;
   foreach(var pair in Webway.Gates){
    var gate=pair.Value;if(gate.Owner!=(int)g.LocalPlayerBattleSlotId)continue;
    int tick=now-gate.Start;
    if(tick<0||tick>=128)continue;
    var center=Ground.Place(World(gate.Point,0),7.28f);
    Play(pair.Key,gate.Start,center);
    if(!gate.Out)Reveal(pair.Key,gate.Start,tick);
    int sample=tick*2+half;
    int frame=gate.Out?255-sample:sample;

    var spin=Quaternion.LookRotation(World(gate.Direction,0),Vector3.up);
    foreach(var poly in entrance[frame]){
     var b=poly.Blend==1?normal:add;
     Vector3 V3(int j){var a=poly.V[j];return new Vector3(a.X,a.Y,a.Z);}
     Vector2 V2(int j){var a=poly.UV[j];return new Vector2(a.X,a.Y);}
     var pivot=(V3(0)+V3(1)+V3(2)+V3(3))*.25f;
     Vector3 P(int j){
      var pt=V3(j);
      if(poly.Billboard==0)return center+(spin*pt)*7.45f;
      var offset=pt-pivot;
      var xAxis=(V3(3)-V3(0)).normalized;var yAxis=(V3(0)-V3(1)).normalized;
      var rot=spin*xAxis;float theta=MathF.Atan2(Vector3.Dot(rot,up),Vector3.Dot(rot,right));
      var x=right*MathF.Cos(theta)+up*MathF.Sin(theta);var y=Vector3.Cross(look,x);
      return center+(spin*pivot+x*Vector3.Dot(offset,xAxis)+y*Vector3.Dot(offset,yAxis))*7.45f;
     }
     b.AddUV(P(0),P(1),P(2),P(3),V2(0),V2(1),V2(2),V2(3));
    }
   }
   finished.Clear();
   foreach(var kv in playing)if(now-kv.Value.start>168)finished.Add(kv.Key);
   foreach(int key in finished){U.Destroy(playing[key].root);playing.Remove(key);sounded.Remove(key);}
   if(Panel.ReturnPoint(out var pt)){
    for(int k=0;k<48;k++){
     var a=XY(k*MathF.Tau/48);var b=XY((k+1)*MathF.Tau/48);var o=Ground.Place(pt,.33f);
     preview.Add(o+a*5,o+a*5.44f,o+b*5.44f,o+b*5);
    }
   }
   normal.Flush();add.Flush();preview.Flush();
  }
 }
}
