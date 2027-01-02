using Joint=PlagueMarines.RelicRig.Joint;
using Clip=PlagueMarines.RelicRig.Clip;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

namespace PlagueMarines;

// Independent pose clocks. These drive local skinning only. No target, hit or
// combat timing is ever derived from an animation sample.
internal sealed class Motion
{
    internal const float ModelScale=1.18f;
    readonly Clip[] tracks;
    readonly bool heavy;
    readonly int phase;
    float rest,travel,walk,aim,swing,work,swingTime,workTime,age,shot=12f;
    bool firing;
    int idle,strike,variation,burst;
    internal Motion(RelicRig rig,int entity,int weapon)
    {
        tracks=rig.Tracks[weapon];heavy=weapon!=0;
        int offset=entity&0x7fffffff;
        phase=offset%3;strike=phase;idle=phase;
        rest=offset%29/29f*tracks[idle].Seconds;travel=offset%19/19f;
    }
    internal static Joint Mix(Joint a,Joint b,float t)=>t>=1?b:t<=0?a:
        new(V.Lerp(a.Position,b.Position,t),Q.Slerp(a.Rotation,b.Rotation,t));
    readonly struct Sample
    {
        readonly Joint[] frames;
        readonly int index;
        readonly float mix;
        public Sample(Clip clip,float t)
        {
            frames=clip.Samples;
            int last=clip.Frames-1;
            float at=Math.Clamp(t,0,1)*last;
            int n=Math.Min((int)at,last-1);
            index=n*RelicRig.Count;mix=at-n;
        }
        public Joint At(int j)=>Mix(frames[index+j],frames[index+j+RelicRig.Count],mix);
    }
    static float Towards(float v,float goal,float dt)=>v+Math.Clamp(goal-v,-dt,dt);
    Sample At(int key,float seconds)=>new(tracks[key],seconds/tracks[key].Seconds);
    Sample Loop(int key,float seconds)=>At(key,seconds%tracks[key].Seconds);
    internal void Animate(Transform[] bones,float dt,float distance,bool retreat,bool targeting,bool shooting,
                          bool melee,bool assisting,bool dying,bool prone)
    {
        if(shooting&&shot>(heavy?4.8f:2.25f)&&(!firing||shot>(heavy?5.99f:2.99f)))
        {
            shot=0;burst=(burst+1)%3;
        }
        firing=shooting;
        float speed=distance/Math.Max(.0001f,dt);
        float cycle=heavy?6:3;
        walk=Towards(walk,Math.Min(speed*.58f,1),dt*9);
        aim=Towards(aim,!melee&&(targeting||shot<cycle||shooting)?1:0,dt*10);
        swing=Towards(swing,melee?1:0,dt*8);
        work=Towards(work,assisting&&!heavy?1:0,dt*6);
        workTime=work>0?workTime+dt:0;
        travel=(travel+distance/(ModelScale*(retreat?6f:4.8f)))%1;
        rest+=dt;
        if(rest>=tracks[idle].Seconds){
            rest-=tracks[idle].Seconds;
            idle=!heavy&&aim>.1f?16:(phase+(++variation))%3;
        }
        if(swing>0){
            swingTime+=dt;
            if(swingTime>=tracks[8+strike].Seconds){swingTime-=tracks[8+strike].Seconds;strike=(strike+1)%3;}
        }else swingTime=0;
        var stand=At(idle,rest);
        var run=new Sample(tracks[retreat?4:3],travel);
        var runAim=!heavy?new Sample(tracks[13],travel):default;
        var ready=Loop(5,age);
        int shootKey=heavy||burst==0?6:13+burst;
        float length=tracks[shootKey].Seconds;
        var recoil=At(shootKey,shot);
        float reloadTime=shot-length;
        float reloadDuration=heavy?3f:.98f;
        float loading=Math.Clamp(Math.Min(reloadTime*9,(reloadDuration-reloadTime)*8),0,1);
        var load=new Sample(tracks[7],reloadTime/reloadDuration);
        var slash=At(8+strike,swingTime);
        var repair=work>0?(workTime<.4f?At(17,workTime):Loop(18,workTime-.4f)):default;
        var fall=At(11+phase%2,age);
        for(int i=0;i<bones.Length;i++)
        {
            var pose=stand.At(i);
            if(dying||prone)pose=fall.At(i);
            else
            {
                if(aim>0)
                {
                    var attack=shot<length?recoil.At(i):ready.At(i);
                    if(loading>0)attack=Mix(attack,load.At(i),loading);
                    pose=Mix(pose,attack,aim);
                }
                if(walk>0){
                    var step=run.At(i);
                    if(!heavy&&aim>0&&!retreat)step=Mix(step,runAim.At(i),aim);
                    pose=Mix(pose,step,walk);
                }
                if(swing>0)pose=Mix(pose,slash.At(i),swing*(1-walk));
                if(work>0)pose=Mix(pose,repair.At(i),work*(1-walk));
            }
            var p=pose.Position;var q=pose.Rotation;
            bones[i].SetLocalPositionAndRotation(new(p.X,p.Y,p.Z),new(q.X,q.Y,q.Z,q.W));
        }
        shot+=dt;age+=dt;
    }
}
