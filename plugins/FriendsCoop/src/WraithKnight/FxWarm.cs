using System.Diagnostics;
using UnityEngine.Rendering.HighDefinition;
namespace WraithKnight;

sealed partial class Fx {
 // All Unity objects stay on the render thread. Cache only while this walker lives.
 int nextWarm;
 static int lastFrame=-1;
 static long budgetStart;
 const int MaxJobs=1;
 static int jobs;
 Light Lamp(string label,Color tint){
  var obj=new GameObject("WK "+label){layer=layer};
  obj.transform.SetParent(host.transform,false);
  var light=obj.AddComponent<Light>();light.enabled=false;
  light.type=LightType.Point;light.shadows=LightShadows.None;
  if(obj.GetComponent<HDAdditionalLightData>()==null)obj.AddComponent<HDAdditionalLightData>();
  light.renderingLayerMask=unchecked((int)mask)|1;
  light.lightUnit=UnityEngine.Rendering.LightUnit.Candela;
  light.color=tint;return light;
 }
 bool Warm(int i){
  if(i<batches.Length){B(i);return true;}
  i-=batches.Length;
  if(i<shapes.Length){
   int slot=i<kinds.Length?i:Array.IndexOf(kinds,3);
   if(slot>=0&&(i>=kinds.Length||kinds[slot]!=3))
    shapes[i]??=new StreamDraw(host.transform,layer,mask,slot);
   return true;
  }
  i-=shapes.Length;
  if(i<4)pulseBatch[i]??=new Batch(host.transform,layer,mask,Haze,pulseMats[i]);
  else if(i<8)flashBatch[i-4]??=new Batch(host.transform,layer,mask,Paper,InkFor(i-4));
  else if(i==8)PrepareVector();
  else if(i<11)PrepareStain(i-9);
  else if(i<15)hot[i-11]??=Lamp("beam "+i,Color.white);
  else if(i<22)lampsFX[i-15]??=Lamp("local "+i,Color.white);
  else if(i<25)transient[i-22]??=Lamp("pulse "+i,i==22?Hue5406:i==23?Hue9193:Hue10960);
  else if(i==25)wakeLight??=Lamp("wake",new Color(150f/255,206f/255,1));
  else return false;
  return true;
 }
 internal void WarmStep(){
  if(nextWarm<0||!SpellReady||!CoreReady)return;
  int frame=Time.frameCount;
  if(lastFrame!=frame){lastFrame=frame;budgetStart=Stopwatch.GetTimestamp();jobs=0;}
  try{
   while(jobs<MaxJobs&&(jobs==0||Stopwatch.GetTimestamp()-budgetStart<Stopwatch.Frequency/1000)){
    jobs++;
    if(!Warm(nextWarm)){
     Info($"WK warm visuals ready jobs={nextWarm}");
     nextWarm=-1;break;
    }
    nextWarm++;
   }
  }catch(Exception ex){
   Msg.LogWarning($"WK warm skipped at {nextWarm}: {ex}");nextWarm=-1;
  }
 }
}
