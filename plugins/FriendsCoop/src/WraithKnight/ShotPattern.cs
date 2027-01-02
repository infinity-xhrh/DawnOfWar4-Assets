using System;
using static System.MathF;
namespace WraithKnight;

// Presentation only. Seed a local stream per launch. Never sample UnityEngine.Random.
internal static class ShotPattern {
 internal const float Speed=106.3125f, Last=3.72f;
 internal static float Flight(float distance)=>Math.Clamp(distance/Speed,.07f,.85f);
 internal static float Travel(float age,float delay)=>Math.Clamp(age/delay,0,1);
 internal static float Drag(float t)=>(1-Exp(-2.55f*t))/2.55f;
 internal static float Start(int family,int index)=>family==1?index*.10f:0;
 internal static float Smooth(float t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
 internal static float Seed(int seed,int stream){
  unchecked{
   uint z=(uint)seed*0x9e3779b9u+(uint)(stream+1)*0x7f4a7c15u;
   z=(z^(z>>16))*0x7feb352du;z=(z^(z>>15))*0x846ca68bu;
   return ((z^(z>>16))>>8)*(1f/16777216);
  }
 }
 internal readonly struct Ray {
  internal readonly float Angle,Depth,Speed,Size,A,B,C,Curve;
  internal Ray(int seed,int family,int index){
   int n=1+family*48+index*12;
   float R(int k)=>Seed(seed,n+k);
   Angle=family==0?Seed(seed,0)*Tau+index*Tau/3+(R(0)-.5f)*2.48f:R(0)*(PI+.3f)-.15f;
   Depth=family==0?-.37f+R(1)*.85f:-.48f+R(1);
   Size=family==0?(.65f+.33f*R(2))*Math.Min(1,.45f/Math.Max(.01f,-Sin(Angle))):.67f+R(2)*.45f;
   Speed=family==0?.05914f:family==1?4+26.26267f*R(3):7+24.75576f*R(3);
   A=family==0?.70f+R(4)*.2f:family==1?1.1f+.8f*R(4):.6f+.2f*R(4);
   B=.9f+.2f*R(5);C=.4f+.2f*R(6);Curve=R(7)*2-1;
  }
 }
}
