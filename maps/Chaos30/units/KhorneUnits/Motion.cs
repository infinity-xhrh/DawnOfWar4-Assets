using Joint=KhorneUnits.ArtStream.Joint;
namespace KhorneUnits;

// This sampler owns no simulation data. Move distance drives the stride, the native
// weapon chooses attack vs idle. Every key is in parent space including both grips.
sealed class Motion
{
    readonly ArtStream.Skeleton rig;
    readonly int phase;
    readonly Joint[] last;
    readonly float scale;
    int idle,attack=-1,cycle,swings;
    float rest,gait,turn,action,defence=-1,follow,dying=-1;
    bool fresh=true,wasHurt;
    float nextReaction;
    internal int Track {get;private set;}
    internal float TimeInTrack {get;private set;}
    internal Motion(ArtStream.Skeleton rig,int id,float scale)
    {
        this.rig=rig;this.scale=scale;
        last=new Joint[rig.Names.Length];phase=id&int.MaxValue;
        rest=(phase%17)/19f;gait=(phase%13)/13f;cycle=phase%4;
    }
    readonly struct Sample
    {
        readonly Joint[] frames;
        readonly int offset,joints;
        readonly float t;
        internal Sample(ArtStream.Skeleton rig,int clip,float phase)
        {
            frames=rig.Tracks[clip].Keys;joints=rig.Names.Length;
            int n=frames.Length/joints-1;
            float at=Math.Clamp(phase,0,1)*n;
            int frame=Math.Min((int)at,n-1);
            offset=frame*joints;t=at-frame;
        }
        internal Joint At(int bone)=>frames[offset+bone].Blend(frames[offset+bone+joints],t);
    }
    float Seconds(int i)=>rig.Tracks[i].Seconds;
    static float Wrap(float v)=>v-MathF.Floor(v);
    internal float DeathDuration=>Seconds(13+(phase&1));
    internal void Animate(Transform[] bones,float dt,float forward,float side,float yaw,bool running,bool charge,
                          bool melee,bool hurt,bool dead)
    {
        float distance=MathF.Sqrt(forward*forward+side*side);
        float speed=dt>0?distance/dt:0;
        int move=Math.Abs(side)>Math.Abs(forward)*1.25f?(side>0?10:9):
            forward<-.002f?8:charge?7:running||speed/scale>2.05f?6:5;
        if(speed>.14f)gait=Wrap(gait+distance/(scale*Math.Max(.45f,rig.Tracks[move].Stride)));
        if(Math.Abs(yaw)>.03f)turn=Wrap(turn+Math.Abs(yaw)/90f);
        float pivot=Math.Clamp(Math.Abs(yaw)/(Math.Max(dt,.001f)*92),0,1);
        float walking=Math.Clamp((speed-.05f)/.86f,0,1);
        if(pivot<.04f)turn=0;
        if(melee)follow=.85f;else follow=Math.Max(0,follow-dt);
        if(!dead)
        {
            if(attack>=0){
                action+=dt/Math.Clamp(Seconds(attack),1.2f,bones.Length>90?4.7f:3.6f);
                if(action>=1||(!melee&&walking>.6f&&action>.80f))attack=-1;
            }
            if(attack<0&&melee&&(!charge||walking<.82f))
            {
                attack=17+(phase+swings++)%(rig.Tracks.Length-17);
                action=0;defence=-1;
            }
            // Native IsTakingDamage can stay high for many seconds. React to
            // the transition, and never let it keep a moving fighter in recoil.
            nextReaction=Math.Max(0,nextReaction-dt);
            if(hurt&&!wasHurt&&defence<0&&attack<0&&nextReaction<=0&&!charge){
                defence=0;nextReaction=1.7f+(phase%7)*.09f;
            }
            wasHurt=hurt;
            if(defence>=0){defence+=dt/.86f;if(defence>=1)defence=-1;}
        }
        if(walking>.1f||pivot>.1f||attack>=0){idle=0;rest=0;}
        else if(follow>0&&idle<3){idle=3+(phase&1);rest=0;}
        rest+=dt/Seconds(idle);
        if(rest>=1){
            rest=Wrap(rest);idle=idle==0?1+cycle++%2:0;
        }
        var still=new Sample(rig,idle,rest);
        var rotate=new Sample(rig,yaw>0?12:11,turn);
        var step=new Sample(rig,move,gait);
        int spell=0;float weight=0,time=0;
        if(dead){
            dying=dying<0?0:dying+dt;spell=13+(phase&1);
            time=Math.Clamp(dying/DeathDuration,0,1);weight=1;
        }else if(attack>=0){
            spell=attack;time=action;weight=Math.Clamp(Math.Min(time,1-time)*11,0,1);
        }else if(defence>=0){
            spell=(phase&1)==1?15:16;time=defence;weight=Math.Clamp(Math.Min(time,1-time)*9,0,.8f);
        }
        var special=new Sample(rig,spell,time);
        Track=weight>.1f?spell:walking>.25f?move:pivot>.2f?(yaw>0?12:11):idle;
        TimeInTrack=weight>.1f?time:walking>.25f?gait:pivot>.2f?turn:rest;
        float locomotion=fresh?1:1-MathF.Exp(-dt*24);
        float intensive=fresh?1:1-MathF.Exp(-dt*36);
        for(int j=0;j<bones.Length;j++)
        {
            var a=still.At(j);
            if(pivot>.035f)a=a.Blend(rotate.At(j),pivot);
            if(walking>0)a=a.Blend(step.At(j),walking);
            // Use the original stride below the spine during moving attacks.
            // Weapons are parented to their hands, so both grips stay aligned.
            float local=dead||rig.UpperBody[j]?weight:weight*(1-walking);
            if(local>0)a=a.Blend(special.At(j),local);
            if(!fresh)a=last[j].Blend(a,local>0?intensive:locomotion);
            last[j]=a;
            var p=a.Position;var q=a.Rotation;
            bones[j].SetLocalPositionAndRotation(new Vector3(p.X,p.Y,p.Z),new Quaternion(q.X,q.Y,q.Z,q.W));
        }
        fresh=false;
    }
}
