using static WraithKnight.Skills;
using static System.MathF;
using V=Vectrics.Vector2D;
namespace WraithKnight;
sealed partial class Fx{
 // The strip follows terrain. It lives independently of its owner during redeployment.
 static PathLight pathLight;
 static int lightStep;
 internal static void ClearLight(){lightStep=0;gates?.Dispose();gates=null;pathLight?.Dispose();pathLight=null;}
 internal static bool BindSceneEffects(Transform root){
  if(lightStep>=2)return false;
  int step=lightStep++;
  var sw=System.Diagnostics.Stopwatch.StartNew();
  try{
   Renderer driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
   if(driver==null)driver=root.GetComponentInChildren<MeshRenderer>(true);
   if(driver==null)throw new InvalidOperationException("Missing WK vehicle light layer");
   var mask=HullSurface.VehicleLayers(driver.renderingLayerMask);
   if(step==0)gates=new GateLight(driver.gameObject.layer,mask);
   else pathLight=new PathLight(driver.gameObject.layer,mask);
   Info($"WK shared light step={step} ms={sw.Elapsed.TotalMilliseconds:F2} frame={Time.frameCount}");
  }catch(Exception e){Preload.Warning(e);}
  return true;
 }
 internal static void UpdateLight(){
  pathLight?.Draw();ShowGates();
 }
 sealed class PathLight:IDisposable{
  readonly GameObject root=new("WK | Spirit paths");
  readonly Batch silk,glyph;
  readonly Material haze,edge;
  Guide.View drawn;
  internal PathLight(int layer,uint mask){
   Material Glow(Color c){
    var m=new Material(MaterialFor(Blue));
    m.SetColor(m.HasProperty("_UnlitColor")?"_UnlitColor":"_BaseColor",c);
    m.SetColor("_EmissiveColor",c);
    return m;
   }
   haze=Glow(new(.004f,.034f,.082f));edge=Glow(new(.04f,.29f,.59f));
   silk=new(root.transform,layer,mask,Blue,haze);
   glyph=new(root.transform,layer,mask,Blue,edge);
  }
  public void Dispose(){silk.Free();glyph.Free();U.Destroy(haze);U.Destroy(edge);U.Destroy(root);}
  readonly Dictionary<(float,float),float> ground=new(1024);
  Vector3 Flat(V a,float h=.21f){
   var p=World(a,0);
   var key=(p.x,p.z);
   if(!ground.TryGetValue(key,out float y)){
    if(ground.Count>=4096)ground.Clear();
    ground[key]=y=Ground.Height(p,0);
   }
   p.y=y+h;return p;
  }
  void Stroke(Vector3 a,Vector3 b,float w){
   var q=Vector3.Cross(Vector3.up,b-a).normalized*w*.5f;
   glyph.Add(a-q,a+q,b+q,b-q);
  }
  internal void Draw(){
   var g=ServiceLocator.GetService<Game>();if(g==null||!g.IsBattleRunning)return;
   var snap=Guide.Visual;if(ReferenceEquals(drawn,snap))return;drawn=snap;
   if(snap!=null){
    var here=g.LocalPlayerBattleSlotId;
    float dist=0;int from=-1;V travel=default;
    foreach(var tr in snap.Tracks){
     if((int)tr.Team!=(int)here&&!Battle.BattleParticipantSystem.IsAlly(here,tr.Team))continue;
     float f=Min(1,(Guide.Life-(snap.Time-tr.Born))/18f);
     var ab=tr.B-tr.A;float d=Mag(ab);
     int cuts=Math.Max(1,(int)Ceiling(d/2.6f));var t=Dir(ab);
     if(from!=tr.Id){travel=t;dist=0;from=tr.Id;}
     var next=Dot(t,travel)<-.12f?t:Dir(travel*.74f+t*.26f);
     var across=new V(-next.Y,next.X);
     var a=tr.A;
     for(int k=1;k<=cuts;k++){
      var b=tr.A+ab*((float)k/cuts);
      var p=Flat(a);var q=Flat(b);
      var w=across*(Guide.Width*.47f);var old=Dot(t,travel)<-.12f?w:new V(-travel.Y,travel.X)*(Guide.Width*.47f);
      travel=next;
      for(int sign=-1;sign<=1;sign+=2){
       var o=w*sign;
       var l=Flat(a+old*sign);var r=Flat(b+o);
       silk.Add(l,p,q,r);
       if(d/cuts>.24f&&Mag(old-w)<3.6f)Stroke(l,r,.19f*f);
      }
      dist+=d/cuts;
      if(dist>=6.3f){
       dist-=6.3f;
       var v=World(t,0);var n=World(across,0);
       var center=p+Vector3.up*.08f;
       float size=f*(.84f+.16f*Sin(snap.Time*.3f-tr.Born*.12f));
       var tip=center+v*(1.35f*size);var tail=center-v*(1.02f*size);
       for(int i=-1;i<=1;i+=2){
        var side=center+n*(.7f*size*i);
        Stroke(side,tip,.25f*size);Stroke(side,tail,.15f*size);
       }
       Stroke(tail,center-v*2.1f*size,.24f*size);
      }
      a=b;
     }
    }
    foreach(var e in snap.Units){
     if(!Skills.Status.TryGetValue(e.Owner,out var s)||s.Side!=(int)here)continue;
     var p=Flat(e.Pos,.42f);
     for(int k=0;k<3;k++){
      float a=k*Tau/3+snap.Time*.072f;
      var v=XY(a);var n=XY(a+1.57f);
      Stroke(p+v*1.92f,p+v*1.65f+n*.85f+Vector3.up*(e.Moving?.84f:.18f),.29f);
     }
    }
   }
   silk.Flush();glyph.Flush();
  }
 }
}
