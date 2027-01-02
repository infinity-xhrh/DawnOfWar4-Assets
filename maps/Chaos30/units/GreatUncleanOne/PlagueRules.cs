namespace GreatUncleanOne;

// One timing and shape definition for simulation, presentation and regression tests.
static class PlagueRules {
 internal const int Range=32, PulseCount=5, Aura=9, Blast=13, Cleave=5;
 internal const int SwordDps=185, SwordPen=10;
 internal static int SwingTicks(int cycle,int rate)=>Math.Max(2,(int)MathF.Round(Attack(cycle).time*rate));
 internal static float SwordImpact(int cycle,int rate)=>SwordDps*SwingTicks(cycle,rate)/(float)rate;
 internal const float CastSeconds=2.9f;
 internal static int PulseTick(int index,int hz)=>((4+index)*hz+2)/4; // 1.00 ... 2.00 s
 internal static bool Cone(float x,float y,float forwardX,float forwardY){
  float d2=x*x+y*y, dot=x*forwardX+y*forwardY;
  return d2<=Range*Range&&dot>=0&&4*dot*dot>=3*d2;
 }
 internal static bool Nearby(float x,float y,int radius)=>x*x+y*y<=radius*radius;
 internal static bool Closer(float d2,int id,float best,int other)=>
  d2<best||(d2==best&&(other<0||id<other));
 internal static bool Slice(float x,float y,float tx,float ty){
  return x*tx+y*ty>0&&Nearby(x-tx,y-ty,Cleave);
 }
 internal static (int clip,float time,float contact) Attack(int i)=> (i%5) switch {
  0=>(10,3.35f,.39f),1=>(11,3.7f,.59f),2=>(14,3.65f,.56f),3=>(13,5.4f,.40f),_=>(12,3.95f,.22f)
 };
}
