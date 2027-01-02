namespace Bloodthirster;

// All damage tests use squared distances on the battle plane. Tick boundaries
// are integer ratios of the 30 Hz clips to the current simulation frequency.
internal static class Rules
{
    internal const float LandingRadius=9,FireRadius=6.5f,Reach=10,TailReach=12;
    internal const float CastSeconds=6.625f;
    internal const int JumpSpeed=23;
    internal const int LandingDamage=325,FireDamage=195,SweepDamage=175,TailDamage=300;
    internal static int ReleaseFrame(int volley)=>volley switch {0=>45,1=>104,2=>164,_=>throw new ArgumentOutOfRangeException()};
    internal static int Clip(int hits)=>hits%3==2 ? ((hits/3)%2==0?27:26) : ((hits&1)==0?19:18);
    internal static int HitFrame(int clip)=>clip switch {19=>43,18=>38,27=>78,26=>79,_=>throw new ArgumentOutOfRangeException()};
    internal static int TickAt(int frame,int hz)=>(frame*hz+15)/30;
    // The move step traverses the legalized path at JumpSpeed. Compare
    // squared distances so even the last tick of a short leap is well defined.
    internal static int FlightTicks(float dx,float dy,int hz)
    {
        float distance=(dx*dx+dy*dy)*hz*hz;
        int n=1;
        while(n<3*hz && (n*JumpSpeed)*(n*JumpSpeed)<distance)n++;
        return n;
    }
    internal static (int Clip,float Phase,float Weight) Jump(int age,int flight,int hz)
    {
        int landing=hz+flight;
        // Allow a few frames to extend the wings even on a point-blank cast.
        int launch=Math.Min(hz,landing-hz/2);
        if(age<launch)return (12,age/(float)launch,Math.Min(1,age*8f/launch));
        if(age<landing)return (13,(age-launch)/(float)(landing-launch),1);
        float phase=Math.Min(1,(age-landing)/(2f*hz));
        return (11,phase,Math.Min(1,(1-phase)*8));
    }
    internal static bool Within(float x,float y,float radius)=>x*x+y*y<=radius*radius;
    internal static bool Arc(float aheadX,float aheadY,float x,float y)
    {
        float d2=x*x+y*y,axis=aheadX*aheadX+aheadY*aheadY,dot=aheadX*x+aheadY*y;
        return d2<=Reach*Reach && axis>.0001f && dot>=0 && 2*dot*dot>=axis*d2;
    }
}
