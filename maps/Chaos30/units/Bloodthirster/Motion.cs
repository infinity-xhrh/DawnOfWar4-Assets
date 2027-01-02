using Joint=Bloodthirster.RelicRig.Joint;
using Clip=Bloodthirster.RelicRig.Clip;
using V3=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

namespace Bloodthirster;

// Sample parent space at full RHKA precision. This includes authored scales
// on the wings, even when the animation has no explicit scale channels.
sealed class Motion
{
    internal const float Scale=.76f;
    readonly RelicRig rig;
    readonly Joint[] previous=new Joint[RelicRig.Count];
    float rest,travel,moveWeight,turnWeight,pivot,displayT,lastT,sampled,hitTime=2,stunTime;
    int action=-1,reaction=-1;
    bool backward,played;
    internal Motion(RelicRig rig,int id)
    {
        this.rig=rig;
        rest=(id%23)*.037f;
        if(rig.Ordered[17].Key!=@"navigation\idle_default_a" || rig.Ordered[41].Key!=@"ability\fireballs_combo_d" ||
           rig.Names[24]!="head_m")throw new InvalidDataException("Unexpected demon rig");
    }
    internal static Joint Blend(Joint a,Joint b,float f)=>f<=0?a:f>=1?b:
        new Joint(V3.Lerp(a.Position,b.Position,f),Q.Slerp(a.Rotation,b.Rotation,f),V3.Lerp(a.Scale,b.Scale,f));
    internal readonly struct Sample
    {
        readonly Joint[] values;
        readonly int first;
        readonly float fraction;
        internal Sample(Clip c,float t)
        {
            values=c.Samples;
            float k=(c.Frames-1)*Math.Clamp(t,0,1);
            int frame=Math.Min(c.Frames-2,(int)k);
            fraction=k-frame;first=frame*RelicRig.Count;
        }
        internal Joint At(int i)=>Blend(values[first+i],values[first+i+RelicRig.Count],fraction);
    }

    internal Simulation.Pose Update(Transform[] bones,float dt,float distance,float yaw,bool stunned,
                                      bool hit,bool dying,Simulation.Pose p,float deathTime=0)
    {
        float speed=Math.Abs(distance)/Math.Max(dt,.00001f);
        if(Math.Abs(distance)>.0005f)backward=distance<0;
        // In the source, the planted foot moves 3 units/second over a 104/30 s stride.
        travel=Mathf.Repeat(travel+Math.Abs(distance)/(10.4f*Scale),1);
        moveWeight=Mathf.MoveTowards(moveWeight,Mathf.Clamp01(speed/1.5f),dt*7);
        rest=Mathf.Repeat(rest+dt/12,1);
        turnWeight=Mathf.MoveTowards(turnWeight,Mathf.Clamp(yaw/(90*Math.Max(.0001f,dt)),-1,1),dt*8);
        pivot=Math.Abs(turnWeight)<.02f?0:Mathf.Repeat(pivot+Math.Abs(yaw)/90,1);
        var idle=new Sample(rig.Ordered[17],rest);
        var turn=new Sample(rig.Ordered[turnWeight>0?3:7],pivot);
        var gait=new Sample(rig.Ordered[backward?1:speed>4?0:2],travel);
        if(hit && hitTime>2 && p.Weight==0 && moveWeight<.25f)hitTime=0;
        hitTime+=dt;
        if(stunned)
        {
            if(reaction<0||reaction==21){stunTime=0;reaction=22;}
            stunTime+=dt;
            if(stunTime>=.5f)reaction=20;
            p=p with{Clip=reaction,T=reaction==22?stunTime*2:Mathf.Repeat((stunTime-.5f)*.5f,1),Weight=Mathf.Clamp01(stunTime*8)};
        }
        else if(reaction>=0)
        {
            if(reaction!=21){stunTime=0;reaction=21;}
            stunTime+=dt;
            if(stunTime<.5f)p=p with{Clip=21,T=stunTime*2,Weight=Mathf.Clamp01((.5f-stunTime)*8)};
            else reaction=-1;
        }
        else if(hitTime<1 && p.Weight==0)
            p=p with{Clip=23,T=hitTime,Weight=Mathf.Clamp01(Math.Min(hitTime,1-hitTime)*9)};
        if(dying)
        {
            p=p with{Clip=24,T=Mathf.Clamp01(deathTime/rig.Ordered[24].Seconds),Weight=Mathf.Clamp01(deathTime*8),Dead=true};
        }

        // Interpolate the 16 Hz snapshots. Keep loops and discontinuous steps separate.
        bool changed=action!=p.Clip;
        if(changed || p.T<lastT || p.T-lastT>.18f)
            displayT=sampled=lastT=p.T;
        else if(p.T!=lastT){sampled=displayT;lastT=p.T;}
        displayT=Mathf.MoveTowards(displayT,lastT,Math.Abs(lastT-sampled)*dt*16);
        if(p.Clip is >=20 and <=25)displayT=p.T;
        var special=new Sample(rig.Ordered[p.Clip],displayT);
        float transition=played&&changed&&p.Weight>.8f?.53f:1;
        for(int i=0;i<bones.Length;i++)
        {
            Joint pose=idle.At(i);
            if(Math.Abs(turnWeight)>.02f)pose=Blend(pose,turn.At(i),Math.Abs(turnWeight));
            if(moveWeight>0)pose=Blend(pose,gait.At(i),moveWeight);
            if(p.Weight>0)pose=Blend(pose,special.At(i),p.Weight);
            if(transition<1)pose=Blend(previous[i],pose,transition);
            var x=pose.Position;var q=pose.Rotation;var s=pose.Scale;
            bones[i].SetLocalPositionAndRotation(new(x.X,x.Y,x.Z),new(q.X,q.Y,q.Z,q.W));
            if(!played || previous[i].Scale!=s)bones[i].localScale=new(s.X,s.Y,s.Z);
            previous[i]=pose;
        }
        action=p.Clip;played=true;
        return p with{T=displayT};
    }
}
