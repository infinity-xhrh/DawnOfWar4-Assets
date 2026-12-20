using System;

namespace TrinityGuard {
// Units here are SCREEN pixels. No simulation, Unity, game data or random service.
// The same sampler is used by the offline motion checks and the in-game draw pass.
internal static class Drift {
    internal const int Limit=720, Groups=180, Period=10;
    internal struct Mote {
        internal float X,Y,SideX,SideY,TailX,TailY;
        internal byte R,G,B,A;
    }
    private static uint Mix(uint h) {
        unchecked{
            h^=h>>16; h*=0x7feb352du; h^=h>>15; h*=0x846ca68bu;
            return h^(h>>16);
        }
    }
    private static float N(uint bits,int offset)=>((bits>>offset)&255u)/255f;
    private static float Fade(float f){
        f=Math.Clamp(f,0f,1f);
        return f*f*(3-2*f);
    }
    // Budget only the projected, visible models. Never feed presentation back into combat.
    internal static int Budget(int groups)=>groups>=64?360:groups>=36?504:Limit;
    internal static float Interval(int groups)=>1f/(groups>=64?20:groups>=36?24:30);
    internal static int Count(float size,int groups){
        int available=Budget(groups)/Math.Max(1,groups);
        return Math.Min(available,Math.Clamp(4+(int)(size*.075f),4,18));
    }
    internal static Mote Sample(int id,int i,float clock,float size){
        // Each emitter has an independent phase. The position is resampled
        // only during the invisible part of a particle's lifetime.
        uint key=Mix(unchecked(((uint)id+13u)*0x9e3779b9u+((uint)i+1)*0x68bc21ebu));
        int rate=5+(int)(key%6);
        float cycle=(clock%Period)*(rate*.1f)+((key>>9)&65535u)*(1f/65536f);
        int birth=(int)cycle;
        float age=cycle-birth;
        uint a=Mix(unchecked(key+(uint)(birth%rate)*0x7f4a7c15u));
        uint b=Mix(a^0x5a38534bu);
        float side=((i^id)&1)==0?1f:-1f;
        float twist=3.1f+4.2f*N(a,0), angle=twist*age+6.2831853f*N(a,8);
        float radius=.042f+.078f*N(a,16), drift=.115f+.13f*N(b,0);
        float dx=side*(drift*(1.62f-2f*age)+radius*twist*MathF.Cos(angle));
        float rise=.65f+.46f*N(b,8);
        float dy=rise*(.76f+.48f*age);
        float x=side*(.151f+.238f*N(a,24)+drift*age*(1.62f-age)+radius*MathF.Sin(angle));
        float y=-.52f+.215f*N(b,16)+rise*age*(.76f+.24f*age);
        // Suppress highlights above the crown, including the health bar area.
        float opacity=Fade(age*5.7f)*Fade((1f-age)*2.9f)*Fade((.68f-y)*4.8f);
        float glint=N(b,24);
        float half=Math.Clamp(size*(.035f+.04f*glint),2.9f+glint*1.3f,16f)*(.83f+.17f*opacity);
        float stretch=1.02f+.64f*N(a,8)+.32f*glint;
        float f=half/MathF.Sqrt(dx*dx+dy*dy);
        var m=new Mote{X=x*size,Y=y*size,SideX=dy*f,SideY=-dx*f,TailX=dx*f*stretch,TailY=dy*f*stretch};
        switch((a>>12)%10){
            case 0:m.R=141;m.G=221;m.B=255;break;
            case 1:case 2:m.R=234;m.G=186;m.B=255;break;
            case 3:case 4:case 5:m.R=191;m.G=140;m.B=255;break;
            default:m.R=146;m.G=91;m.B=250;break;
        }
        m.A=(byte)(opacity*(147f+106f*glint)+.5f);
        return m;
    }
}
}
