using static System.MathF;
using UnityEngine.Rendering.HighDefinition;
namespace WraithKnight;
sealed partial class Fx {
 // fx_wraithknight_ranged_jump_wake. Birth locations are interpolated from the
 // two tracked toe paths; particles remain in the world after they are emitted.
 Light wakeLight;
 void EndWake(){if(wakeLight!=null&&wakeLight.enabled)wakeLight.enabled=false;}
 void Wake(float t,Vector3 along,Vector3 across,int index){
  var fade=Ease((1.325f-t)*5);
  Vector3 Location(float when){
   int k=Math.Min(index,(int)(when*60));
   return (skid[0,k]+skid[1,k])*.5f;
  }
  void Bank(int id,Drop[] schedule,int sign,int tone,float width){
   int j=0;foreach(var drop in schedule){
    float a=t-drop.At;if(a<0)break;
    int serial=id+j++;float u=a/art[id].duration;
    float rad=Rad(id,a)*drop.Scale*fade*width;
    if(rad<.01f)continue;
    var p=Location(drop.At);
    if(id is 2182 or 2558 or 2942){
     // The cyan edge travels with the braking front, not with every old dust sample.
     float reach=id==2942?1.62f:6.1f;
     var point=Vector3.Lerp(p,Location(t),id==2942?.9f:.32f)+up*(.38f+1.67f*u)-along*(reach*u);
     point+=across*((J(serial,7)-.5f)*u*4.1f);
     Card(id,tone,point,across*rad*sign,(along+up*.18f)*(rad*.62f),serial);
    }else{
     float d=drop.Speed*(1-Exp(-3*a))*.3333f;
     if(sign==0)p+=along*2.858f+across*((J(serial,4)-.5f)*7.18f);
     p+=across*(sign*(1.53f+d*.76f))+up*(.32f+d*J(serial,2)*.46f)-along*(d*.58f);
     Disk(id,tone,p,rad,serial*.76f+a*3,serial);
    }
   }
  }
  Bank(787,S375,0,Sun,.99f);Bank(1163,S375,0,Azure,.63f);
  Bank(2182,S1785,1,Faint,.52f);Bank(2558,S1785,-1,Faint,.52f);
  Bank(2942,S1785,1,Faint,.73f);
  Bank(3965,S3551,-1,Faint,.93f);Bank(4353,S3551,-1,Azure,.93f);
  Bank(5395,S4986,1,Faint,.93f);Bank(5783,S4986,1,Azure,.93f);
  Bank(6957,S6571,-1,Stone,1.05f);Bank(7814,S7428,1,Stone,1.05f);
  if(t<1.04f){
   var at=Location(t);
   float e=Ease(t*6)*Ease((1.04f-t)*4.0f);
   Card(2942,Cyan,at+up*.78f+along*2.4f,across*(6.67f*e),along*(2.82f*e));
   for(int side=-1;side<=1;side+=2){
    var toe=skid[side>0?0:1,index];
    Disk(1163,Cyan,toe+up*.65f,3.31f*e,t);
    Disk(4353,Cyan,toe+up*.36f+along*.95f,(1.94f+.23f*Sin(17*t+side))*e,t*4,side+1);
   }
  }
  // Accumulate overlapping 0.3 s lamps into one moving point light.
  float total=0,range=0;Vector3 sum=Vector3.zero;
  foreach(var e in S8285){
   float u=(t-e.At)/.3f;if(u<0||u>=1)continue;
   float energy=SampleRadius(Glow8317,u)*e.Scale;
   range=Max(range,17.447f*e.Scale);
   total+=energy;sum+=(Location(e.At)+up*1.87106f)*energy;
  }
  if(total<=.002f){EndWake();return;}
  if(wakeLight==null){
   var obj=new GameObject("WK Q 8317"){layer=layer};obj.transform.SetParent(host.transform,false);
   wakeLight=obj.AddComponent<Light>();wakeLight.type=LightType.Point;wakeLight.shadows=LightShadows.None;
   if(obj.GetComponent<HDAdditionalLightData>()==null)obj.AddComponent<HDAdditionalLightData>();
   wakeLight.renderingLayerMask=unchecked((int)mask)|1;
   wakeLight.lightUnit=UnityEngine.Rendering.LightUnit.Candela;
   wakeLight.color=new Color(150f/255,206f/255,1);
  }

  wakeLight.transform.position=sum/total;
  wakeLight.range=range*1.4f;
  wakeLight.intensity=total*(daylight>0?daylight:1500)*2.85f;wakeLight.enabled=true;
 }
}
