using Joint=SkavenUnits.ArtStream.Joint;
using Track=SkavenUnits.ArtStream.Track;
namespace SkavenUnits;

// A visual state machine only. Individual speeds and aim are observations, never commands.
internal readonly record struct MotionInput(float Delta,float Distance,float Turn,bool Retreat,bool Charge,
    bool Aim,bool Fire,bool Melee,bool Hit,bool Down,bool Dead);

internal sealed class Motion
{
    readonly Track[] clips;
    readonly Joint[] pose,from;
    readonly int phase;
    readonly float scale;
    int track=-1,idle,strike;
    float pos,blend,time,cycle,shootTail,contact,turnTail,age;
    bool first=true;
    internal int Current=>track;
    internal float Normalized=>pos;
    internal bool InFire=>track==15;
    internal int Poses=>pose.Length;
    internal Motion(ArtStream.Rig rig,int id,float scale){
        clips=rig.Clips;phase=id&0x7fffffff;
        this.scale=scale;
        pose=new Joint[rig.Parents.Length];from=new Joint[pose.Length];
        idle=phase%3==0?1:0;strike=phase%3;
        cycle=age=(phase%29)/29f;
    }
    static float Wrap(float x)=>x-MathF.Floor(x);
    static float Shot(Track clip,float seconds){
        float window=Math.Max(.2f,clip.End-clip.Contact);
        return Math.Clamp((clip.Contact+Wrap(seconds/window)*window)/clip.Seconds,0,1);
    }
    void Switch(int next,float at,float duration=.145f)
    {
        if(next==track)return;
        if(!first)Array.Copy(pose,from,pose.Length);
        track=next;time=at;blend=first?1:0;blendDuration=duration;
    }
    float blendDuration=.145f;
    internal Joint[] Step(MotionInput m)
    {
        float dt=Math.Clamp(m.Delta,0,.25f);age+=dt;
        shootTail=m.Fire?.20f:Math.Max(0,shootTail-dt);
        contact=m.Melee?.30f:Math.Max(0,contact-dt);
        turnTail=Math.Max(0,turnTail-dt);
        float speed=dt>0?m.Distance/dt:0;
        bool moving=speed>.19f;
        bool armed=clips.Length>=17;
        if(m.Dead||m.Down){
            Switch(10+phase%2,0,.10f);
        }else if(m.Hit){
            Switch(9,0,.07f);
        }else if(m.Charge&&moving){
            Switch(4,0,.095f);
        }else if(contact>0&&(!moving||speed<1.25f)){
            if(track is >=6 and <=8&&pos>=.995f)strike=(strike+1)%3;
            int attack=6+strike;
            Switch(attack,Math.Max(0,clips[attack].Contact-.44f),.095f);
        }else if(armed&&shootTail>0){
            Switch(15,0,.09f);
        }else if(moving){
            Switch(m.Retreat||speed>2.65f?3:2,0);
        }else if(armed&&m.Aim){
            Switch(14,0);
        }else if(Math.Abs(m.Turn)>2.5f||turnTail>0){
            if(Math.Abs(m.Turn)>2.5f)turnTail=.12f;
            Switch(Math.Abs(m.Turn)>2.5f?(m.Turn<0?12:13):track,0,.09f);
        }else if(track==15||track==16&&time<.44f){
            Switch(16,0,.12f);
        }else if(m.Aim||m.Melee){
            Switch(5,0);
        }else{
            if(track is 0 or 1 && time>=clips[track].Seconds){
                idle=1-idle;
                Switch(idle,0,.23f);
            }else Switch(idle,first?age*clips[idle].Seconds:0);
        }
        var clip=clips[track];
        time+=dt;
        switch(track){
            case 2:case 3:case 4:
                cycle=Wrap(cycle+m.Distance/Math.Max(.35f,clip.Travel*scale*clip.Seconds));
                pos=cycle;break;
            case 10:case 11:pos=Math.Min(m.Down&&!m.Dead?.76f:1,time/clip.Seconds);break;
            case 6:case 7:case 8:case 9:pos=Math.Min(1,time/clip.Seconds);break;
            case 12:case 13:pos=Math.Min(.93f,time/Math.Min(.8f,clip.Seconds));break;
            case 14:pos=Math.Min(1,time/clip.Seconds);break;
            case 15:pos=Shot(clip,time);break;
            default:pos=Wrap(time/clip.Seconds);break;
        }
        first=false;
        blend=Math.Min(1,blend+dt/blendDuration);
        float weight=blend*blend*(3-2*blend);
        float f=pos*(clip.Frames-1);
        int a=Math.Min((int)f,clip.Frames-2);
        float mix=f-a;
        int start=a*pose.Length;
        for(int i=0;i<pose.Length;i++){
            var j=clip.Data[start+i].Blend(clip.Data[start+i+pose.Length],mix);
            pose[i]=blend>=1?j:from[i].Blend(j,weight);
        }
        return pose;
    }
}
