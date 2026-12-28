using Assets.Code.BattleUtil;
using V=Vectrics.Vector2D;
using KingArt.Entities;
namespace MadDread;

// Local presentation of both tunnel mouths. There are no colliders or
// gameplay objects here. The movement order continues to hit ordinary terrain.
static class Markers {
 static readonly Dictionary<(int,int),GameObject> objects=new();
 static readonly HashSet<(int,int)> keep=new();
 static int layer=-1;
 static uint mask;
 static float refresh;
 internal static void SetDriver(Renderer source){
  layer=source.gameObject.layer;mask=HullSurface.VehicleLayers(source.renderingLayerMask);
 }
 static void Spawn(int id,int end,V point,float scale){
  var key=(id,end);keep.Add(key);
  if(objects.TryGetValue(key,out var old)&&old!=null)return;
  var obj=new GameObject(end<2?"Mad Dread • Tunnel":"Mad Dread • Scrap"){layer=layer};
  obj.transform.position=new Vector3(point.X,BattlefieldUtilExtension.GetFloorHeight(point)+.05f,-point.Y);
  obj.transform.localScale=Vector3.one*scale;
  obj.AddComponent<MeshFilter>().sharedMesh=Garage.Parts[6];
  var mesh=obj.AddComponent<MeshRenderer>();mesh.sharedMaterial=Garage.Finish[6];mesh.renderingLayerMask=mask;
  if(end<2){
   for(int j=0;j<3;j++){
    var crown=new GameObject("Excavator ring"){layer=layer};var t=crown.transform;t.SetParent(obj.transform,false);
    t.localPosition=new Vector3(0,j==0?.95f:1.01f,0);t.localScale=Vector3.one*(j==1?2.88f:4);
    crown.AddComponent<MeshFilter>().sharedMesh=j==2?Garage.Teeth:Garage.Ring;
    var rim=crown.AddComponent<MeshRenderer>();rim.sharedMaterial=j==0?Garage.Rim:j==1?Garage.Shadow:Garage.Finish[4];rim.renderingLayerMask=mask;
   }
  }else{
   mesh.sharedMaterial=Garage.Finish[4];
   var gear=new GameObject("Salvaged gear"){layer=layer};var t=gear.transform;t.SetParent(obj.transform,false);
   t.localRotation=Quaternion.Euler(-17,31,20);t.localPosition=new Vector3(0,1.2f,0);t.localScale=Vector3.one*3.7f;
   gear.AddComponent<MeshFilter>().sharedMesh=Garage.Teeth;
   var plates=gear.AddComponent<MeshRenderer>();plates.sharedMaterial=Garage.Finish[1];plates.renderingLayerMask=mask;
  }
  objects[key]=obj;
 }
 internal static void Update(Assets.Code.Gameplay.Vehicles.VehicleSystem system){
  if(layer<0||Time.unscaledTime<refresh||Garage.Parts[6]==null)return;
  refresh=Time.unscaledTime+.13f;
  keep.Clear();
  var svc=PuppetFactory.Instance?.EntityService;
  foreach(var h in Simulation.Holes){
   if(svc==null||!svc.IsAlly(h.Owner))continue;
   Spawn(h.Owner,0,h.From,.55f);Spawn(h.Owner,1,h.To,.55f);
  }
  var vision=system.VisionService;
  if(vision!=null)foreach(var spare in Simulation.SalvageSites){
   var p=spare.Point;
   if(vision.IsPositionKnown(new Vector2(p.X,-p.Y)))Spawn(spare.Id,2,p,.27f);
  }
  foreach(var key in objects.Keys.ToArray())if(!keep.Contains(key)){U.Destroy(objects[key]);objects.Remove(key);}
 }
 internal static void Clear(){
  foreach(var o in objects.Values)if(o!=null)U.Destroy(o);
  objects.Clear();keep.Clear();refresh=0;layer=-1;
 }
}
