using Joint=Kommandos.RelicRig.Joint;
using Clip=Kommandos.RelicRig.Clip;
using P3=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

namespace Kommandos;

// All pose data comes from the local Havok pack. Blend in parent space so the
// two hands, reloading barrel, grenades and backpack share the same hierarchy.
internal sealed class Motion
{
    internal const float ModelScale=1.04f;
    readonly Clip[] idle,slash,running;
    readonly Clip run,sprint,fire,aim,reload,reloadRun,loadMoving,sneaky,stagger,cheer;
    float workTime,workWeight;
    float restTime,travel,speedWeight,aimWeight,meleeWeight,swingTime,fired=10,hitTime=10,enterTime=10;
    int idleTrack,strike;
    bool wasShooting,wasHidden,wasStaggered;
    readonly int phase;
    internal Motion(RelicRig rig,int entity)
    {
        Clip Get(string key)=>rig.Tracks[key];
        idle=new[]{Get(@"navigation\idle_default_a"),Get(@"navigation\idle_flavour_a"),
                   Get(@"navigation\idle_flavour_b"),Get(@"navigation\idle_flavour_c")};
        slash=new[]{Get(@"melee_combat\attack_basic_a"),Get(@"melee_combat\attack_basic_b")};
        running=new[]{Get(@"navigation\run_flavour_a"),Get(@"navigation\run_flavour_b"),Get(@"navigation\run_flavour_c")};
        run=Get(@"navigation\run_default_a");sprint=Get(@"navigation\sprint_default_a");
        aim=Get(@"range_combat\aim_center_a");fire=Get(@"range_combat\fire_center_a");
        reload=Get(@"range_combat\reload_default_a");reloadRun=Get(@"navigation\run_reload_a");
        loadMoving=Get(@"range_combat\reload_running_a");
        if(rig.Names[11]!="spine1_m" || rig.Parents[11]!=0)throw new InvalidDataException("Kommando spine");
        sneaky=Get(@"ability\sneaky_default_a");stagger=Get(@"damage\stun_enter_a");
        cheer=Get(@"ability\cheer_channel_a");
        restTime=(entity%23)/23f*idle[0].Seconds;travel=entity%13/13f;
        phase=entity%3;
    }
    internal static Joint Mix(Joint a,Joint b,float t)=>t>=1?b:t<=0?a:
        new(P3.Lerp(a.Position,b.Position,t),Q.Slerp(a.Rotation,b.Rotation,t));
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

    static float Towards(float value,float goal,float step)=>value+Math.Clamp(goal-value,-step,step);
    int variation;
    internal void Animate(Transform[] bones,float dt,float distance,bool retreat,bool targeting,bool shooting,
                          bool melee,bool concealed,bool shoved,bool assisting=false)
    {
        if(shooting && !wasShooting && fired>.65f)
        {
            fired=0;
#if DEBUG
            Plugin.Info("RHKA fire_center_a");
#endif
        }
        if(!wasHidden && concealed)enterTime=0;
        if(!wasStaggered && shoved)hitTime=0;
        wasStaggered=shoved;wasShooting=shooting;wasHidden=concealed;
        float speed=distance/Math.Max(.0001f,dt);
        speedWeight=Towards(speedWeight,Math.Min(speed*.48f,1),dt*9);
        aimWeight=Towards(aimWeight,(!melee&&(targeting||fired<Factory.Cycle))?1:0,dt*10);
        meleeWeight=Towards(meleeWeight,melee?1:0,dt*8);
        workWeight=Towards(workWeight,assisting?1:0,dt*6);
        workTime=workWeight>0?(workTime+dt)%cheer.Seconds:0;
        // The planted ankle travels backwards at 5.99 / 8.99 model units per
        // second in the two 30 Hz source cycles. Drive that phase by distance.
        travel=(travel+distance/(ModelScale*(retreat?9f:6f)))%12;
        bool calm=!targeting && !melee && fired>=Factory.Cycle && speedWeight<.1f;
        if(!calm && idleTrack!=0){idleTrack=0;restTime=0;}
        restTime+=dt;
        if(restTime>=idle[idleTrack].Seconds)
        {
            restTime-=idle[idleTrack].Seconds;
            idleTrack=calm&&idleTrack==0?1+(phase+variation++)%3:0;
        }
        if(meleeWeight>0)
        {
            swingTime+=dt;
            if(swingTime>=slash[strike].Seconds){swingTime-=slash[strike].Seconds;strike^=1;}
        }
        else swingTime=0;

        var stand=new Sample(idle[idleTrack],restTime/idle[idleTrack].Seconds);
        // The two-cycle variants share their first and last pose with the run.
        float stride=travel%1;
        var walk=retreat?new Sample(sprint,stride):fired<Factory.Cycle?new Sample(reloadRun,stride):
            travel%4<2?new Sample(run,stride):new Sample(running[((int)travel/4+phase)%3],(travel%4-2)*.5f);
        var ready=new Sample(aim,(restTime%aim.Seconds)/aim.Seconds);
        var recoil=new Sample(fire,fired/fire.Seconds);
        float reloadTime=(fired-fire.Seconds)/(Factory.Cycle-fire.Seconds);
        var load=new Sample(reload,reloadTime);
        var movingLoad=new Sample(loadMoving,reloadTime);
        var strikePose=new Sample(slash[strike],swingTime/slash[strike].Seconds);
        var workPose=workWeight>0?new Sample(cheer,workTime/cheer.Seconds):default;
        var sneak=new Sample(sneaky,enterTime/sneaky.Seconds);
        var hit=new Sample(stagger,hitTime/stagger.Seconds);
        float sneakWeight=calm&&enterTime<sneaky.Seconds?1:0;
        float hitWeight=Math.Clamp((stagger.Seconds+.17f-hitTime)/.17f,0,1);
        float loading=Math.Clamp(Math.Min((fired-fire.Seconds)*9,(Factory.Cycle-fired)*7),0,1);

        for(int i=0;i<bones.Length;i++)
        {
            var pose=stand.At(i);
            if(sneakWeight>0)pose=sneak.At(i);
            if(aimWeight>0)
            {
                var attack=fired<fire.Seconds?recoil.At(i):ready.At(i);
                if(loading>0)attack=Mix(attack,load.At(i),loading);
                pose=Mix(pose,attack,aimWeight);
            }
            if(speedWeight>0)
            {
                var step=walk.At(i);
                // Keep the lower body on the distance cycle while the upper
                // body and both hands follow the RHKA reload as one action.
                if(i>=11 && loading>0 && !retreat)step=Mix(step,movingLoad.At(i),loading);
                pose=Mix(pose,step,speedWeight);
            }
            if(meleeWeight>0)pose=Mix(pose,strikePose.At(i),meleeWeight*(1-speedWeight));
            if(workWeight>0)pose=Mix(pose,workPose.At(i),workWeight*(1-speedWeight));
            if(hitWeight>0)pose=Mix(pose,hit.At(i),hitWeight);
            var p=pose.Position;var q=pose.Rotation;
            bones[i].SetLocalPositionAndRotation(new(p.X,p.Y,p.Z),new(q.X,q.Y,q.Z,q.W));
        }
        fired+=dt;hitTime+=dt;enterTime+=dt;
    }
}
