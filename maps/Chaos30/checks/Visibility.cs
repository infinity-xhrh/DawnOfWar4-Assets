// Test-only stand-ins for Renderer and Transform. Production code is compiled verbatim.
#nullable disable
using System;
using System.Linq;
using System.Collections.Generic;
using ChaosPortraits;
using ChaosGuard;
using UnityEngine;
namespace ChaosGuard { internal static class DraftPlugin { internal static void Warn(string x)=>throw new Exception(x); } }
namespace UnityEngine {
    public static class Time { public static int frameCount; public static float unscaledTime; }
    public class Transform {
        static int serial=0;
        readonly int id=++serial;
        internal Transform parent;
        internal string name="";
        internal IntPtr Pointer=>new IntPtr(id);
        internal bool activeInHierarchy=true;
        internal readonly List<Renderer> list=new();
        internal Transform gameObject=>this;
        internal int childCount=>list.Count;
        internal int GetInstanceID()=>id;
        internal bool IsChildOf(Transform t)=>t==this||parent!=null&&parent.IsChildOf(t);
        internal T[] GetComponentsInChildren<T>(bool all)=>list.OfType<T>().ToArray();
        internal T Add<T>(int id,bool off=false)where T:Renderer,new(){
            var r=new T{Id=id,forceRenderingOff=off,transform=new Transform{parent=this}};
            list.Add(r);return r;
        }
    }
    public class Renderer {
        internal int Id;
        internal Transform transform;
        internal bool forceRenderingOff;
        internal bool enabled=true;
        internal int GetInstanceID()=>Id;
        internal T TryCast<T>()where T:class=>this as T;
    }
    public class SkinnedMeshRenderer:Renderer{}
    public class MeshRenderer:Renderer{}
    public class ParticleSystemRenderer:Renderer{}
}
internal static class Visibility {
    static void Check(bool test){if(!test)throw new Exception("Visual ownership regression");}
    static void Handoffs(){
        var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
        var providers=(Dictionary<string,Func<string,bool>>)typeof(ArtTransfer).GetField("providers",flags).GetValue(null);
        var cases=new (string module,string body)[]{
            ("SkavenUnits","md_skv_clanrat_spears"),
            ("KhorneUnits","md_neutral_bloodletters"),
            ("KhorneUnits","md_neutral_khorne_chosen"),
            ("NurgleReserve","md_nrv_nurglings"),
            ("NurgleReserve","veh_nrv_beast"),
            ("NurgleReserve","veh_nrv_grinder"),
            ("NurgleReserve","veh_nrv_kugath"),
            ("PlagueMarines","md_c30_plaguemarines_launcher"),
            ("PlagueMarines","md_c30_plaguemarines_bolter"),
            ("Bloodthirster","neutral_bloodthirster"),
            ("GreatUncleanOne","c30_greatuncleanone")
        };
        int n=0;
        foreach(var c in cases)foreach(int fps in new[]{8,24,60,144,240}){
            var slot=new IntPtr(900);var peer=new IntPtr(901);
            var a=new Transform();var b=new Transform();
            int loads=0;
            bool ready=false;
            providers.Clear();
            providers[c.module]=id=>{Check(id==c.body);loads++;return ready;};
            Time.frameCount=0;Time.unscaledTime=0;
            // Never mask a host when a rig was still warming up. Also
            // exercise recycled object addresses and late release of A.
            Check(!ArtTransfer.Cover(slot,101,c.body,a));
            Time.frameCount=5*fps;Time.unscaledTime=5;ready=true;
            Check(!ArtTransfer.Cover(slot,101,c.body,a)&&loads==1);
            ArtTransfer.Forget(slot);
            for(int f=0;f<fps*2+25;f++){
                Time.frameCount=5*fps+f;Time.unscaledTime=5+f/(float)fps;
                bool covered=ArtTransfer.Cover(slot,101,c.body,a);
                if(f<2)Check(covered);
                if(f>=18||f>=2&&f*4>=fps)Check(!covered);
                n++;
            }
            Check(loads==2&&ArtTransfer.Cover(slot,101,c.body,b));
            Check(ArtTransfer.Cover(peer,127,c.body,a));
            ArtTransfer.Forget(slot);
            Check(ArtTransfer.Cover(peer,127,c.body,a)&&loads==4);
            Check(ArtTransfer.Cover(peer,128,c.body,a)&&loads==5);
            ArtTransfer.Clear();ready=false;
            Check(!ArtTransfer.Cover(peer,128,c.body,a)&&loads==6);
            ArtTransfer.Clear();
        }
        Console.WriteLine("PASS actual ArtTransfer: 6 providers, 11 IDs, 5 FPS profiles, "+n+" handoff frames, five second delay, owner/root changes, independent cleanup, fresh match.");
        // Reproduce the second eight-member charge. The old timer released
        // members 3148 and 3149 at ages 6 and 7, just before their handoff.
        var pending=typeof(ArtTransfer).GetField("fitting",flags);
        foreach(string type in new[]{"md_neutral_bloodletters","md_neutral_khorne_chosen"})
        foreach(int fps in new[]{5,8,16,24,60,144,240}){
            var slot=new IntPtr(3006);
            var root=new Transform();
            bool ready=true,queued=true;
            providers.Clear();
            providers["KhorneUnits"]=id=>id==type&&ready;
            Func<IntPtr,int,string,IntPtr,bool> active=(p,m,id,r)=>queued&&p==slot&&m==3148&&id==type&&r==root.Pointer;
            pending.SetValue(null,active);
            for(int f=0;f<=22;f++){
                Time.frameCount=f;Time.unscaledTime=f/(float)fps;
                Check(ArtTransfer.Cover(slot,3148,type,root)==(f<18));
            }
            ArtTransfer.Forget(slot);
            Check(ArtTransfer.Cover(slot,3148,type,root));
            Time.frameCount+=7;Time.unscaledTime+=.46f;
            Check(ArtTransfer.Cover(slot,3148,type,root));
            queued=false;
            Check(!ArtTransfer.Cover(slot,3148,type,root));
            queued=true;ready=false;
            Check(!ArtTransfer.Cover(slot,3149,type,root));
            Check(!ArtTransfer.Cover(slot,3148,type,new Transform()));
            Check(!ArtTransfer.Cover(slot,3148,type,root));
            ready=true;
            Time.frameCount+=50;Time.unscaledTime+=5;
            Check(!ArtTransfer.Cover(slot,3148,type,root));
            ArtTransfer.Clear();
        }
        pending.SetValue(null,null);providers.Clear();
        Console.WriteLine("PASS queued infantry: 2 kinds, 7 FPS profiles, pose change, handoff, cancellation, failed or late art, 18-frame hard stop.");
    }
    static void Main(){
        Handoffs();
        for(int pass=0;pass<128;pass++){
            var root=new Transform();var rig=new Transform{parent=root};
            var native=root.Add<SkinnedMeshRenderer>(11);
            var disabled=root.Add<MeshRenderer>(12,true);
            var fx=root.Add<ParticleSystemRenderer>(13);
            var own=rig.Add<SkinnedMeshRenderer>(14);root.list.Add(own);
            var first=new BodyVisibility();var next=new BodyVisibility();
            first.Maintain(root,null);
            Check(first.Count==0&&!native.forceRenderingOff&&disabled.forceRenderingOff);
            rig.activeInHierarchy=false;first.Maintain(root,rig);
            Check(!native.forceRenderingOff&&disabled.forceRenderingOff);
            rig.activeInHierarchy=true;first.Maintain(root,rig);
            Check(first.Count==2&&native.forceRenderingOff&&!own.forceRenderingOff&&!fx.forceRenderingOff);
            for(int i=0;i<80;i++){
                native.forceRenderingOff=false;
                first.Maintain(root,rig);
                Check(native.forceRenderingOff);
            }
            var extra=root.Add<MeshRenderer>(15);
            first.Maintain(root,rig);Check(extra.forceRenderingOff);
            next.Maintain(root,rig,true);
            first.Restore();first.Restore();
            Check(native.forceRenderingOff&&extra.forceRenderingOff&&fx.forceRenderingOff);
            root.list.Remove(extra);
            next.Maintain(root,rig,true);Check(!extra.forceRenderingOff);
            // Reuse an instance number, but not the same Unity object.
            root.list.Remove(native);var other=root.Add<MeshRenderer>(11);
            for(int i=0;i<18;i++)next.Maintain(root,rig,true);
            Check(other.forceRenderingOff&&!native.forceRenderingOff);
            var future=new Transform();var model=future.Add<SkinnedMeshRenderer>(17);
            next.Maintain(future,rig);
            Check(!other.forceRenderingOff&&!fx.forceRenderingOff&&disabled.forceRenderingOff&&model.forceRenderingOff);
            next.Maintain(future,null);
            Check(!model.forceRenderingOff&&next.Count==0);
            next.Maintain(future,rig);
            Check(model.forceRenderingOff);
            next.Maintain(null,rig);
            Check(!model.forceRenderingOff);
            next.Restore();Check(!model.forceRenderingOff&&next.Count==0&&first.Count==0);
        }
        for(int p=0;p<512;p++){
            var pool=new AftermathPool();
            var root=new Transform();var otherRoot=new Transform();
            var fallback=root.Add<SkinnedMeshRenderer>(14);
            var weapon=root.Add<MeshRenderer>(18);
            var lod=root.Add<SkinnedMeshRenderer>(24);lod.enabled=false;
            var body=new Transform{parent=root,name="Plague Marine | II HKX"};
            var replacement=body.Add<SkinnedMeshRenderer>(17);root.list.Add(replacement);
            var fx=root.Add<ParticleSystemRenderer>(27);
            var living=new BodyVisibility();
            var owner=new IntPtr(19);
            var other=new IntPtr(27);
            living.Maintain(root,body);
            pool.Cover(owner,30,root,true);
            Check(!fallback.enabled&&!weapon.enabled&&!lod.enabled&&fx.enabled&&replacement.enabled);
            living.Restore();
            Check(!fallback.forceRenderingOff&&!fallback.enabled);
            // The animation system enables one of the Ork host meshes every frame.
            for(int i=0;i<45;i++){
                fallback.enabled=true;
                pool.Cover(owner,30,root,true);Check(!fallback.enabled);
            }
            var late=root.Add<MeshRenderer>(26);
            pool.Cover(owner,30,root,true);Check(!late.enabled);
            // Same GameObject transferred before the old owner is destroyed.
            pool.Cover(other,31,root,true);pool.Drop(owner);Check(pool.Count==1&&!late.enabled);
            // Original animation can be restored on this host in the same rendered frame.
            pool.Reclaim(root);Check(pool.Count==0&&fallback.enabled&&weapon.enabled&&late.enabled);
            Check(!lod.enabled&&replacement.enabled&&fx.enabled);
            var skv=otherRoot.Add<SkinnedMeshRenderer>(99);
            pool.Cover(other,32,otherRoot,false);Check(!skv.enabled);
            var skv2=otherRoot.Add<MeshRenderer>(99);otherRoot.list.Remove(skv);
            for(int i=0;i<17;i++)pool.Cover(other,32,otherRoot,false);
            Check(skv.enabled&&!skv2.enabled);
            pool.Cover(other,33,root,true);Check(skv2.enabled&&!fallback.enabled);
            pool.Cover(other,34,null,true);Check(fallback.enabled&&!lod.enabled);
            pool.Cover(other,35,otherRoot,false);pool.Cover(owner,36,root,true);
            pool.Reset();pool.Reset();Check(pool.Count==0&&skv2.enabled&&weapon.enabled&&!lod.enabled&&replacement.enabled);
        }
        Console.WriteLine("PASS actual AftermathPool: 512 death, handoff, reuse and cleanup cycles, 23040 flag resets. Native LOD, particles, attached marine, duplicate release and late equipment verified.");
        Console.WriteLine("PASS actual BodyVisibility code: 128 ownership transfers, 10240 visibility resets, absent rig, inactive rig, late renderer, particle filtering, ID reuse, overlapping leases, restore and restart.");
    }
}
