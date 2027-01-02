using System.Reflection;
using Assets.Code.Combat.Projectiles;
using Assets.Code.Gameplay.Projectiles;
using Shot=Assets.Code.Combat.Projectiles.ProjectileVisualPuppet;
using Phase=Assets.Code.Combat.Projectiles.Projectile.ProjectilePhase;
namespace NurgleReserve;

// A read-only projection of native shots. Hiding an owned renderer is reversible
// and limited to the interval where a custom mesh can be drawn. Never edit the
// projectile's type, target, velocity, transform, lifetime or damage model.
internal static class PlagueFX {
    sealed class Flight {
        internal Shot View;
        internal int Parent,Member,Layer,Id,Epoch,Frames;
        internal string Key;
        internal bool Nug=>Key=="kugath";
        internal bool Shown,Started,Flyby,Socket;
        internal Vector3 Start,Target,Hand,Last,Prev;
        internal float Age,Progress;
        internal GameObject Root;
        readonly List<(Renderer obj,bool off)> mask=new();
        internal void Mask(){
            var root=View._root;
            if(root==null)return;
            if(root!=Root){
                Restore();Root=root;
                foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
                    if(r==null)continue;
                    mask.Add((r,r.forceRenderingOff));r.forceRenderingOff=true;
                }
            }
        }
        internal void Restore(){
            foreach(var change in mask)if(change.obj!=null)change.obj.forceRenderingOff=change.off;
            mask.Clear();Root=null;
        }
    }
    sealed class Burst {
        internal Vector3 Origin;
        internal bool Nug;
        internal float Age;
        internal int Layer,Id;
    }
    struct Wisp {
        internal Vector3 P,Velocity;
        internal float Age,Life,W,H,Rotate,Spin,Gravity;
        internal int Row;
    }
    static PlagueArt art;
    static readonly Flight[] shots=new Flight[PlagueArt.Shots];
    static readonly Burst[] bursts=new Burst[PlagueArt.Bursts];
    static readonly Wisp[] wisps=new Wisp[168];
    static int count,active,tails,frame=-1,layer;
    static bool disabled;
    static Camera camera;
    internal static bool Warming=>!disabled&&art!=null&&art.Complete&&!art.Warmed;
    internal static bool Ready=>!disabled&&art!=null&&art.Warmed;
    internal static void Receive(object item){art??=new();art.Receive(item);}
    internal static void Warm()=>art.Warm();
    internal static void Disable(){
        disabled=true;
        for(int i=0;i<shots.Length;i++)if(shots[i]!=null)Drop(i);
        Array.Clear(bursts,0,bursts.Length);tails=count=0;
        art?.Dispose();art=null;
    }
    internal static void Clear(){
        Disable();disabled=false;frame=-1;camera=null;layer=active=0;
    }
    static string Key(Shot view)=>(view.Identifier??view.Config?.Identifier) switch {
        "proj_nrv_kugath"=>"kugath","proj_nrv_grinder"=>"grinder",_=>null
    };
    static int Find(Shot view){
        for(int i=0;i<shots.Length;i++)if(shots[i]?.View.Pointer==view.Pointer)return i;
        return -1;
    }
    static void Drop(int i){
        var s=shots[i];shots[i]=null;active--;
        try{s.Restore();}finally{art?.Stop(i);Voices.EndFlight(s.Id);}
    }
    internal static void Start(Shot view,int parent,bool init){
        if(!Active||disabled||view==null||art==null)return;
        try{
            var k=Key(view);
            if(k==null)return;
            int existing=Find(view);
            if(existing>=0){
                if((int)view.ProjectileId==shots[existing].Id){
                    if(parent>=0)shots[existing].Parent=parent;
                    return;
                }
                Drop(existing);
            }
            // Pooled native views can be shown again during teardown.
            if(view.Phase is Phase.Done or Phase.Intercepted)return;
            if(!Ready){
                return;
            }
            int i=Array.FindIndex(shots,x=>x==null);
            if(i<0)return;
            var s=shots[i]=new Flight{View=view,Epoch=Theatre.Epoch,Key=k,Parent=parent,Member=view.EntityId,
                Id=(int)view.ProjectileId,Start=view.StartPosition,Target=view.TargetPosition};
            active++;
        }catch(Exception e){Media.Warn(e);}
    }
    internal static void Hidden(Shot view){
        if(active==0)return;
        try{
            int i=Find(view);
            if(i<0)return;
            var shot=shots[i];
            if(view.Phase==Phase.Done){Land(i);return;}
            shot.Restore();shot.Shown=false;art.Stop(i);Voices.EndFlight(shot.Id);
        }catch(Exception e){Media.Warn(e);}
    }
    internal static void End(Shot view,bool finished){
        if(active==0)return;
        try{
            int i=Find(view);if(i<0)return;
            var s=shots[i];
            if(finished||view.Phase==Phase.Done)Land(i);else Drop(i);
        }catch(Exception e){Media.Warn(e);}
    }
    static void Land(int i){
        var s=shots[i];
        try{
            if(!s.Shown||!s.Started||s.Epoch!=Theatre.Epoch||s.View.Phase==Phase.Intercepted)return;
            // Use the native target for a normal termination, not the unit's
            // next position. For intercepted shots no second impact is created.
            // Read the last interpolated target, including movement on the
            // terminal tick. Preserve the previous point if a pool reset won.
            var final=s.View.TargetPosition;
            if(float.IsFinite(final.sqrMagnitude)&&(final-s.Target).sqrMagnitude<100)s.Target=final;
            var hit=s.Target;
            int n=Array.FindIndex(bursts,x=>x==null);
            if(n<0)return;
            bursts[n]=new Burst{Nug=s.Nug,Layer=s.Layer,Origin=hit,Id=s.Id};tails++;
            Voices.Effect(s.Key,s.Id,SoundCue.Impact,hit);
            for(int j=0;j<(s.Nug?16:14);j++){
                float a=(s.Id&31)+j*2.39996f,q=(j*31%17)/17f;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float size=(s.Nug?2.1f:1.6f)*(1+q);
                Emit(s.Nug?3:7,hit+dir*.17f,dir*(2.5f+q*6f)+Vector3.up*(3.5f+(j*7%9)),.55f+q*.32f,size,size*1.45f,a,2-q*4,25);
            }
        }finally{Drop(i);}
    }
    static void Emit(int row,Vector3 p,Vector3 v,float life,float w,float h,float rotation,float spin,float gravity){
        if(count>=wisps.Length)return;
        wisps[count++]=new Wisp{Row=row,P=p,Velocity=v,Life=life,W=w,H=h,Rotate=rotation,Spin=spin,Gravity=gravity};
    }
    static float Flat(Vector3 d){return Mathf.Sqrt(d.x*d.x+d.z*d.z);}
    static void FlightFrame(int i,float dt){
        var s=shots[i];var v=s.View;
        if(s.Epoch!=Theatre.Epoch||(int)v.ProjectileId!=s.Id||Key(v)!=s.Key){Drop(i);return;}
        if(v.Phase==Phase.Intercepted){Drop(i);return;}
        if(v.Phase==Phase.Done){Land(i);return;}
        if(!v.IsVisible||v._root==null||!v._root.activeInHierarchy){
            if(s.Shown)Hidden(v);
            return;
        }
        var native=v.Position;
        if(!float.IsFinite(native.sqrMagnitude)||!float.IsFinite(v.TargetPosition.sqrMagnitude))return;
        s.Start=v.StartPosition;s.Target=v.TargetPosition;
        var delta=s.Target-s.Start;
        float d=Flat(delta);
        if(d<.3f||d>150)return;
        var travel=native-s.Start;
        float t=Mathf.Clamp01((travel.x*delta.x+travel.z*delta.z)/(d*d));
        if(!s.Started){
            s.Socket=Theatre.ReleasePoint(s.Key,s.Parent,s.Member,out s.Hand,out s.Layer);
            if(!s.Socket){s.Layer=v._root.layer;s.Hand=s.Start;}
            layer=s.Layer;
            s.Started=true;s.Last=s.Hand;s.Prev=s.Hand;
            if(t<.38f){
                Voices.Effect(s.Key,s.Id,SoundCue.Launch,s.Hand);
                for(int j=0;j<5;j++){
                    float a=j*1.7f;
                    Emit(s.Nug?0:4,s.Hand,delta.normalized*(3+j)+new Vector3(Mathf.Cos(a)*1.5f,j*.55f,Mathf.Sin(a)*1.5f),.37f,2.3f,2.9f,a,-1,9);
                }
            }
        }
        s.Shown=true;
        float last=s.Progress;
        t=s.Progress=Mathf.Max(t,last);
        // IV owns the horizontal progress. Only the visible arc is offset to
        // leave the right hand instead of the fallback walker's missile tube.
        var pos=Vector3.Lerp(s.Hand,s.Target,t)+Vector3.up*(4*t*(1-t)*Mathf.Clamp(d*(s.Nug?.31f:.17f),1.8f,s.Nug?13:7));
        Vector3 dir=(s.Target-s.Hand)+Vector3.up*((4-8*t)*Mathf.Clamp(d*(s.Nug?.31f:.17f),1.8f,s.Nug?13:7));
        s.Age+=dt;
        art.DrawMissile(i,s.Nug,s.Layer,pos,dir,s.Age,t);
        s.Mask();
        if(t>.17f&&!s.Flyby){
            if(t<.8f)Voices.Effect(s.Key,s.Id,SoundCue.Flight,pos);
            s.Flyby=true;
        }else if(s.Flyby)Voices.FollowFlight(s.Id,pos);
        if(!s.Nug)art.Quad(4,pos,.10f+Mathf.Repeat(s.Age*1.4f,.41f),3.7f,4.4f,s.Age*2);
        if(s.Frames==0||(pos-s.Prev).sqrMagnitude>.46f){
            // Step in three dimensions so a low frame rate cannot turn the
            // rising part of a throw into a chain of detached smoke rings.
            int amount=Math.Clamp(Mathf.CeilToInt((pos-s.Prev).magnitude/.84f),1,10);
            for(int j=0;j<amount;j++){
                float a=(j+s.Frames*7)*1.65f;
                Vector3 origin=Vector3.Lerp(s.Prev,pos,(j+1f)/amount);
                float w=s.Nug?1.92f:2.1f;
                // Taper the cloud behind the solid body, keep the front readable.
                origin-=dir.normalized*(s.Nug?.92f:.7f);
                Emit(s.Nug?1:5,origin,Vector3.up*.75f,s.Nug?.50f:.70f,w,w,a,.87f,0);
                if((j&1)==0)Emit(s.Nug?0:4,origin,new Vector3(Mathf.Cos(a),.5f,Mathf.Sin(a))*1.28f,s.Nug?.4f:.60f,w*1.7f,w*2.45f,a,2f,12f);
            }
            s.Prev=pos;
        }
        s.Last=pos;s.Frames++;
    }
    static void BurstFrame(int i,float dt){
        var b=bursts[i];bool k=b.Nug;
        b.Age+=dt;
        float t=b.Age/(k?1.65f:1.24f),s=b.Age/.66f;
        if(t>=1){art.StopBurst(i);bursts[i]=null;tails--;return;}
        float size=k?5.2f:3.3f;
        if(s<1){
            float jump=4*s*(1-s);
            art.Splash(i,b.Layer,b.Origin+Vector3.up*(.37f+.88f*jump),Mathf.Sqrt(s)*size*1.92f,1.9f*size*jump,b.Id*11+s*30);
            art.Quad(k?0:4,b.Origin+Vector3.up*(.72f+1.35f*s),s,size*2.3f,size*2.3f,.7f*b.Id);
            art.Quad(k?1:5,b.Origin+Vector3.up*(.58f+1.7f*jump),s,size*1.48f,size*(1.06f+.66f*jump),.5f*s);
        }else art.StopBurst(i);
        for(int j=0;j<4;j++){
            float a=j*1.57f+(b.Id&7);
            var drift=new Vector3(Mathf.Cos(a)*t,.13f+t*(j%2==0?.48f:.23f),Mathf.Sin(a)*t);
            art.Quad(k?2:6,b.Origin+drift*size*.84f,t,(.33f+t)*size*1.41f,(.38f+t)*size*1.56f,a+.6f*t);
        }
    }
    internal static void Update(float elapsed){
        if(!Active||!Ready||frame==Time.frameCount)return;
        frame=Time.frameCount;
        try{
            if(active==0&&tails==0&&count==0){art.Empty();return;}
            if(art.Lost){Disable();Media.Warn(new InvalidOperationException("Projectile assets unloaded"));return;}
            if(camera==null||!camera.isActiveAndEnabled)camera=ServiceLocator.GetService<KingArt.RTSCamera.Public.ICameraManager>()?.MainCamera??Camera.main;
            if(camera==null)return;
            float dt=Math.Clamp(elapsed,0,.12f);
            art.Begin(camera,layer);
            for(int i=0;i<shots.Length;i++)if(shots[i]!=null)FlightFrame(i,dt);
            for(int i=0;i<bursts.Length;i++)if(bursts[i]!=null)BurstFrame(i,dt);
            for(int i=count-1;i>=0;i--){
                ref var w=ref wisps[i];
                w.Age+=dt;
                if(w.Age>=w.Life){wisps[i]=wisps[--count];continue;}
                float f=w.Age/w.Life,sc=.59f+f*.79f;
                w.Velocity.y-=w.Gravity*dt;w.P+=w.Velocity*dt;
                art.Quad(w.Row,w.P,f,w.W*sc,w.H*sc,w.Rotate+w.Spin*w.Age);
            }
            art.End();
        }catch(Exception e){Media.Warn(e);Disable();}
    }
}

[HarmonyPatch]
static class ShotInit {
    static MethodBase TargetMethod()=>typeof(Shot).GetMethods(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)
        .Single(m=>m.Name=="Init"&&m.GetParameters().Length==11);
    static void Postfix(Shot __instance,int __3)=>PlagueFX.Start(__instance,__3,true);
}
[HarmonyPatch(typeof(Shot),nameof(Shot.Show))]
static class ShotShown {static void Postfix(Shot __instance)=>PlagueFX.Start(__instance,-1,false);}
[HarmonyPatch(typeof(Shot),nameof(Shot.Hide))]
static class ShotHidden {static void Prefix(Shot __instance)=>PlagueFX.Hidden(__instance);}
[HarmonyPatch(typeof(Shot),"Finish")]
static class ShotFinish {static void Prefix(Shot __instance)=>PlagueFX.End(__instance,true);}
[HarmonyPatch(typeof(Shot),nameof(Shot.Destroy))]
static class ShotReturn {static void Prefix(Shot __instance)=>PlagueFX.End(__instance,false);}
[HarmonyPatch(typeof(ProjectileSystem),nameof(ProjectileSystem.Interpolate))]
static class ShotFrame {static void Postfix(float __1)=>PlagueFX.Update(__1);}
