using static System.MathF;
using static WraithKnight.ShotPattern;
namespace WraithKnight;

sealed partial class Fx {
 // Immutable launch and hit points. Only the flash remains attached to its own barrel.
 readonly record struct Bolt(Vector3 A,Vector3 B,float Born,float Delay,int Seed,int Side);
 readonly List<Bolt> bolts=new(6);
 int seed;
 internal void Shoot(Vector3 tip,Vector3 target,int side,int owner,bool contactOnly=false){
  float distance=Vector3.Distance(tip,target);
  if(!(distance<=120))return;
  int salt=unchecked(++seed*7919+owner*3571+side*157);
  if(bolts.Count>=6)bolts.RemoveAt(0);

  bolts.Add(new(tip,target,time,contactOnly||distance<=.01f?0:Flight(distance),salt,side));
 }
 static Vector3 Lateral(Vector3 d){
  var v=Vector3.Cross(d,Vector3.up);
  return v.sqrMagnitude>.0001f?v.normalized:Vector3.right;
 }
 void Shots(Vector3 l,Vector3 r){
  for(int j=bolts.Count-1;j>=0;j--){
   var s=bolts[j];float age=time-s.Born;
   if(age-s.Delay>Last){bolts.RemoveAt(j);continue;}
   Paint(s,s.Side==0?l:r,age);
  }
 }
}
