using System;
using System.Collections.Generic;
using System.Threading;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using KingArt.Entities;
using KingArt.Dow.Pool;
using KingArt.BattleLib.Entities;
using KingArt.Cameras.RTS;
using Assets.Code.Entities;
using UnityEngine;
using N=System.Numerics.Vector3;
using R=System.Numerics.Quaternion;
namespace TrinityGuard.Figures;

// Detached, presentation-only objects. Never add bones to the optimized native Animator.
// Pooled actors retain controllers, material assets, sockets, hit zones, collision, VFX and selection.
internal sealed class Body : IDisposable {
    internal readonly IntPtr Key;
    internal readonly int Id;
    internal readonly ModelInstance Model;
    private readonly Wardrobe coat;
    private readonly RigSolver rig;
    private readonly Transform root;
    private readonly SkinnedMeshRenderer original;
    private readonly Transform?[] inputs;
    private readonly Transform[] joints;
    private readonly MeshRenderer? oldShield, oldBlade;
    private GameObject? host,crest;
    private SkinnedMeshRenderer? skin;
    private MeshFilter? badgeMesh;
    private MeshRenderer? badgeSurface;
    private bool hidden,visible,reported,observed,crestError,admitted;
    private int detail=-1,updates,hand,head,forearm,knee;
    private float seconds,pace,action,excursion,sinceSample;
    private Vector3 prevWorld;
    private Frame prevHand,firstHand,firstKnee;
    private static T? ComponentAt<T>(Transform? t) where T:Component=>t==null?null:t.GetComponent<T>();
    internal Vector3 Origin=>root.position;
    private bool close;
    // The engine can cap its own LOD even at the nearest camera setting. A tall
    // on-screen figure may use L0; hysteresis prevents swapping around the limit.
    internal void Project(Camera cam) {
        if(!Showing||cam==null)return;
        Vector3 p=Origin;Vector3 v=cam.WorldToViewportPoint(p);
        if(v.z<=0||v.x<-.09f||v.x>1.09f||v.y<-.08f||v.y>1.16f){close=false;return;}
        float height=cam.WorldToViewportPoint(p+new Vector3(0,3.1f,0)).y-v.y;
        bool next=height>(close?.106f:.120f);
        if(next==close)return;
        close=next;ChooseDetail();
        if(close&&!closeSeen){
            closeSeen=true;Atelier.Info($"TG5 {coat.Data.Code} L0 close view, {skin!.sharedMesh.vertexCount}v.");
        }
    }
    private bool closeSeen;
    internal bool Showing=>visible&&skin!=null&&skin.enabled&&host!=null&&host.activeInHierarchy;
    internal bool Exists=>root!=null&&original!=null&&host!=null&&skin!=null;
    internal Body(int id,ModelInstance model,Wardrobe wardrobe) {
        Id=id;Model=model;Key=model.Pointer;coat=wardrobe;rig=new RigSolver(coat.Data);
        var data=rig.Data;
        int count=data.Bones.Length;
        joints=new Transform[count];inputs=new Transform?[count];
        hand=data.Index("att_R_hand");head=data.Index("head_JNT");
        knee=data.Index("R_knee_JNT");forearm=data.Index("L_elbow_JNT");
        Transform t=model.transform;
        if(t==null)throw new InvalidOperationException("Model has not loaded.");
        var lookup=new Dictionary<string,Transform>(StringComparer.Ordinal);
        var children=t.GetComponentsInChildren<Transform>(true);
        for(int n=0;n<children.Length;n++){
            var child=children[n];if(child==null)continue;
            lookup.TryAdd(child.name,child);
        }
        Transform? Find(string name){
            if(lookup.TryGetValue(name,out var tr)&&tr!=null)return tr;
            return t.Find(name);
        }
        for(int i=0;i<count;i++){
            var b=data.Bones[i];if(!b.Native)continue;
            inputs[i]=Find(b.Name);
            if(inputs[i]==null)throw new InvalidOperationException("Missing native socket "+b.Name);
        }
        root=inputs[head]!.parent;
        if(root==null)throw new InvalidOperationException("No Lion pose root.");
        original=ComponentAt<SkinnedMeshRenderer>(root.Find("main"))??ComponentAt<SkinnedMeshRenderer>(Find("main"))
            ??throw new InvalidOperationException("Missing native main surface.");
        if(original==null||original.sharedMesh==null)throw new InvalidOperationException("Lion streaming.");
        oldShield=ComponentAt<MeshRenderer>(inputs[data.Index("att_L_hand")]!.Find("shield"))??ComponentAt<MeshRenderer>(Find("shield"));
        oldBlade=ComponentAt<MeshRenderer>(inputs[hand]!.Find("sword"))??ComponentAt<MeshRenderer>(Find("sword"));
        if(oldShield==null||oldBlade==null)throw new InvalidOperationException("Missing shield or sword mount.");
        try{
            host=new GameObject("TG5 | "+data.Code+" | skin");host.SetActive(false);host.layer=original.gameObject.layer;
            var join=new Il2CppReferenceArray<Transform>(count);
            for(int i=0;i<count;i++){
                var pivot=new GameObject("TG5 "+data.Bones[i].Name);var temp=pivot.transform;
                temp.SetParent(host.transform,false);temp.localPosition=Coords.Unity(data.Bones[i].Bind);
                joints[i]=temp;join[i]=temp;
            }
            skin=host.AddComponent<SkinnedMeshRenderer>();
            skin.enabled=false;skin.rootBone=host.transform;skin.bones=join;
            skin.sharedMaterial=coat.Paint;
            skin.shadowCastingMode=original.shadowCastingMode;skin.receiveShadows=original.receiveShadows;
            skin.renderingLayerMask=original.renderingLayerMask;skin.lightProbeUsage=original.lightProbeUsage;
            skin.quality=SkinQuality.Bone2;skin.updateWhenOffscreen=false;
            ChooseDetail();
            if(skin.sharedMesh==null||skin.bones.Length!=count)throw new InvalidOperationException("Bone or mesh upload not accepted.");
            prevWorld=root.position;
            prevHand=rig.Pose[hand];
            seconds=data.Code=='G'?.31f:data.Code=='S'?.82f:.61f;
            Atelier.Info($"TG5 {data.Code} linked to {Id}, mounts 11/11, donor main={original.sharedMesh.name} sword={oldBlade.name} shield={oldShield.name}.");
        }catch{Dispose();throw;}
    }
    private void ChooseDetail(){
        int v=(int)Model.LODLevel;int n=close||v>=3?0:v==1?2:1;
        if(n==detail&&skin!.sharedMesh!=null)return;
        skin!.sharedMesh=coat.Get(n);
        skin.localBounds=Wardrobe.SafeBounds;
        detail=n;
    }
    private void SetStock(bool remove){
        if(hidden==remove)return;
        // No mutation of native mesh data, Transform, enabled state, colliders or shared materials.
        hidden=remove;
        if(original!=null)original.forceRenderingOff=remove;
        if(oldShield!=null)oldShield.forceRenderingOff=remove;
        // Preserve the actual in-game steel under the flame and the angel's sword.
        // The curved dao takes the place of the straight sword on the Khan alone.
        if(rig.Data.Code=='K'&&oldBlade!=null)oldBlade.forceRenderingOff=remove;
    }
    private void SetVisible(bool show){
        if(show==visible)return;
        if(show){
            host!.SetActive(true);skin!.enabled=true;
            SetStock(true);
        }else{
            SetStock(false);
            if(skin!=null)skin.enabled=false;
            if(host!=null)host.SetActive(false);
        }
        visible=show;
    }
    private void Heraldry(){
        if(!Atelier.Heraldry||crestError||oldShield==null)return;
        try{
            // A live reference to the stock shield is used as a small left vambrace badge.
            // It is neither extracted nor serialized. Refresh on the game's own LOD changes.
            var f=oldShield.GetComponent<MeshFilter>();
            var src=f==null?null:f.sharedMesh;
            var mat=oldShield.sharedMaterial;
            if(src==null||mat==null){
                if(crest!=null)crest.SetActive(false);return;
            }
            if(crest==null){
                crest=new GameObject("TG5 | Lion heraldry");
                crest.layer=original.gameObject.layer;crest.transform.SetParent(joints[forearm],false);
                badgeMesh=crest.AddComponent<MeshFilter>();badgeSurface=crest.AddComponent<MeshRenderer>();
                badgeSurface.renderingLayerMask=original.renderingLayerMask;
                badgeSurface.shadowCastingMode=original.shadowCastingMode;
            }
            if(badgeMesh!.sharedMesh==src&&badgeSurface!.sharedMaterial==mat&&crest.activeSelf)return;
            var b=src.bounds;
            float extent=MathF.Max(b.size.x,MathF.Max(b.size.y,b.size.z));
            if(!(extent>.025f&&extent<26)){crest.SetActive(false);return;}
            float size=(coat.Data.Code=='G'?.439f:coat.Data.Code=='K'?.394f:.323f)/extent;
            var h=rig.Data.Bones[rig.Data.Index("att_L_hand")];
            var q=Coords.Unity(h.Axis);
            var contact=Coords.Unity((h.Bind-rig.Data.Bones[forearm].Bind)*.48f)+new Vector3(-.184f,0,.037f);
            var local=crest.transform;
            local.localScale=new Vector3(size,size,size);
            local.SetLocalPositionAndRotation(contact-q*(b.center*size),q);
            badgeMesh.sharedMesh=src;badgeSurface!.sharedMaterial=mat;
            crest.SetActive(true);
            if(!admitted){admitted=true;Atelier.Info($"TG5 {coat.Data.Code} linked original shield {src.name} to the left bracer.");}
        }catch(Exception e){
            crestError=true;
            if(crest!=null)crest.SetActive(false);Atelier.Warn("TG5 optional heraldry "+e.Message);
        }
    }
    internal void Refresh(EntityService entities,float dt,Camera? view){
        if(!Exists)throw new InvalidOperationException("Pooled model was removed.");
        if(!root.gameObject.activeInHierarchy||!original.enabled||!original.gameObject.activeInHierarchy||
           original.sharedMesh==null||!Projection.VisibleEnemy(entities,Id)){
            SetVisible(false);return;
        }
        // Avoid driving an entire second skeleton well outside the camera.
        // Keep a broad margin for the sword, extended wings and ground shadows.
        Vector3 world=root.position;
        if(view!=null&&view.isActiveAndEnabled){
            var p=view.WorldToViewportPoint(world);
            if(p.z<=0||p.x<-.32f||p.x>1.32f||p.y<-.38f||p.y>1.38f){
                prevWorld=world;sinceSample=0;close=false;SetVisible(false);return;
            }
        }
        var rootRot=root.rotation;var inv=Quaternion.Inverse(rootRot);
        for(int i=0;i<inputs.Length;i++){
            if(!rig.Data.Bones[i].Native)continue;
            var s=inputs[i];
            if(s==null)throw new InvalidOperationException("A live socket has been recycled.");
            if(s.parent==root)rig.Sample(i,Coords.Numerics(s.localPosition),Coords.Numerics(s.localRotation));
            else rig.Sample(i,Coords.Numerics(root.InverseTransformPoint(s.position)),Coords.Numerics(inv*s.rotation));
        }
        if((rig.Pose[head].P-rig.Pose[rig.Data.Index("root_JNT")].P).LengthSquared()<.035f){
            SetVisible(false);return;
        }
        if(dt>0f){
            float speed=Math.Clamp((world-prevWorld).magnitude/(dt*3.2f),0f,1f);
            if(updates==0)speed=0;
            pace+=(speed-pace)*Math.Clamp(dt*7f,0f,1f);
            // Distance models advance in steps. A short window avoids interpreting a
            // skipped frame or a swinging arm in the walk cycle as a sword attack.
            sinceSample+=dt;
            if(updates==0){prevHand=rig.Pose[hand];sinceSample=0;}
            if(sinceSample>=.065f){
                float velocity=N.Distance(rig.Pose[hand].P,prevHand.P)/sinceSample;
                float hit=Math.Clamp((velocity-2.1f)*.213f,0f,1f);
                action+=(hit-action)*(1f-MathF.Exp(-sinceSample*(hit>action?9f:4.9f)));
                sinceSample=0;prevHand=rig.Pose[hand];
            }
            seconds+=dt;
        }
        prevWorld=world;
        if(!rig.Solve(seconds,pace,action)){SetVisible(false);return;}
        ChooseDetail();
        host!.transform.SetPositionAndRotation(world,rootRot);host.transform.localScale=root.lossyScale;
        for(int i=0;i<joints.Length;i++){
            var p=rig.Pose[i];joints[i].SetLocalPositionAndRotation(Coords.Unity(p.P),Coords.Unity(p.D));
        }
        if((updates&15)==0)Heraldry();
        SetVisible(true);
        if(!reported){
            firstHand=rig.Pose[hand];firstKnee=rig.Pose[knee];
            reported=true;Atelier.Info($"TG5 {coat.Data.Code} visible. L{detail} {skin!.sharedMesh.vertexCount}v, native carrier {Id}.");
        }else if(!observed){
            excursion=Math.Max(excursion,N.Distance(rig.Pose[hand].P,firstHand.P)+N.Distance(rig.Pose[knee].P,firstKnee.P));
            if(updates>=12&&excursion>.013f&&skin!.isVisible){
                observed=true;Atelier.Info($"TG5 {coat.Data.Code} rendered with live joint motion. displacement={excursion:F4}.");
            }
        }
        updates++;
    }
    public void Dispose() {
        try{SetStock(false);}finally{
            if(host!=null){host.SetActive(false);Coords.Destroy(host);host=null;}
            visible=false;
        }
    }
}

internal static class Theatre {
    private static readonly Body?[] bodies=new Body?[2];
    private static readonly Wardrobe?[] material=new Wardrobe?[2];
    private static readonly float[] next=new float[2];
    private static readonly int[] issues=new int[2];
    private static int cameraFrame=-1,session=-1,failures;
    private static bool admitted,suspended;
    // Check only these two escort commander IDs against the presentation table on each frame.
    // No interceptors run on the game's general model recycling paths.
    private static void Drop(int i) {
        var old=bodies[i];bodies[i]=null;next[i]=0;
        try{old?.Dispose();}catch(Exception ex){Atelier.Warn("TG5 restore "+ex.Message);}
    }
    internal static void Close() {
        if(session<0)return;
        session=-1;admitted=false;failures=0;suspended=false;
        for(int i=0;i<2;i++){
            Drop(i);issues[i]=0;
            try{material[i]?.Dispose();}catch{}
            material[i]=null;
        }
        try{Names.Destroy();}catch{}
        Atelier.Info("TG5 detached. Native renderers restored.");
    }
    private static void Draw(int i,Identity pair,FigureData data,PuppetFactory factory,EntityService entities,float dt,float now,Camera? view) {
        if(pair.Unit<=0){if(bodies[i]!=null)Drop(i);return;}
        if(now<next[i])return;
        var table=factory._modelFactory?.EntityIdToModelInstance;
        if(table==null){Drop(i);return;}
        int id=pair.Model>0?pair.Model:pair.Unit;
        if(!table.TryGetValue(id,out var model)||model==null){
            id=pair.Unit;
            if(!table.TryGetValue(id,out model)||model==null){
                string kids="";
                if(entities.TryGetSubEntities(pair.Unit,out var parts)&&parts!=null){
                    for(int part=0;part<parts.Count;part++){
                        int child=parts[part];kids+=child+",";
                        if(!table.TryGetValue(child,out var candidate)||candidate==null)continue;
                        if(!entities.TryGetEntityInfo(child,out var ck,out var cs,out _)||(int)cs!=5)continue;
                        if(ck!=EntityType.Model&&ck!=EntityType.Vehicle&&ck!=EntityType.Unit)continue;
                        id=child;model=candidate;break;
                    }
                }
                if(model==null){
                    if(bodies[i]!=null)Drop(i);
                    if(++issues[i]==24||issues[i]==7)Atelier.Warn($"TG5 pending {pair.Unit}/{pair.Model} children [{kids}].");
                    next[i]=now+.18f;return;
                }
            }
        }
        if(!entities.TryGetEntityInfo(id,out var kind,out var seat,out string identifier)||(int)seat!=5||
            (kind!=EntityType.Unit&&kind!=EntityType.Model&&kind!=EntityType.Vehicle)||
            identifier==null||(!identifier.EndsWith("_spm_primarch_lion",StringComparison.Ordinal)&&!identifier.EndsWith("_spm_primarch_lion_tls_enemy",StringComparison.Ordinal))){
            if(bodies[i]!=null)Drop(i);
            if(++issues[i]==6)Atelier.Warn($"TG5 invalid candidate {pair.Unit}/{id} kind={kind} slot={(int)seat} label={identifier}.");
            next[i]=now+.13f;return;
        }
        if(bodies[i] is Body old&&(old.Key!=model.Pointer||old.Id!=id||!old.Exists))Drop(i);
        if(bodies[i]==null) {
            for(int j=0;j<2;j++)if(j!=i&&bodies[j]?.Key==model.Pointer)Drop(j);
            // The native model is pooled. While in fog, out of view or dying
            // its root may exist without the skinned children.
            var source=model.transform;
            var stock=source==null?null:source.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if(stock==null||stock.sharedMaterial==null||stock.rootBone==null){
                next[i]=now+.125f;return;
            }
            material[i]??=new Wardrobe(data,stock.sharedMaterial);
            bodies[i]=new Body(id,model,material[i]!);
            issues[i]=0;
        }
        bodies[i]!.Refresh(entities,dt,view);
    }
    internal static void Late(RTSCamera __instance){
        var current=Volatile.Read(ref Atelier.Published);
        if(current==null||Atelier.Leaving){if(session>=0)Close();return;}
        try{
            if(session!=current.BattleId){Close();session=current.BattleId;}
            if(suspended)return;
            int frame=Time.frameCount;if(frame==cameraFrame)return;cameraFrame=frame;
            var t=Atelier.Content;
            if(t==null||!t.IsCompleted)return;
            if(!t.IsCompletedSuccessfully){suspended=true;Atelier.Warn("TG5 mesh validation failed "+t.Exception);return;}
            var factory=PuppetFactory.Instance;var entities=factory?.EntityService;
            if(factory==null||entities==null){
                for(int i=0;i<2;i++)Drop(i);
                Names.Hide();return;
            }
            var camera=__instance.MainCamera;
            float now=Time.unscaledTime;float dt=Math.Clamp(Time.deltaTime,0f,.11f);
            for(int i=0;i<2;i++)try{
                Draw(i,current.Actors[i],t.Result[i],factory,entities,dt,now,camera);
            }catch(InvalidOperationException ex) when(ex.Message.StartsWith("Missing native socket ",StringComparison.Ordinal)){
                Drop(i);next[i]=now+.18f;
                if(++issues[i]==32)Atelier.Warn("TG5 waiting for full rig "+Atelier.Roles[i]+" "+ex.Message);
            }catch(Exception ex){
                Drop(i);next[i]=now+Math.Min(5f,.29f*(++issues[i]));
                if(issues[i]==1||issues[i]==5||issues[i]==20)Atelier.Warn($"TG5 {Atelier.Roles[i]} stream retry {issues[i]}. "+ex);
            }
            if(!admitted&&bodies[0]!=null&&bodies[1]!=null){
                admitted=true;Atelier.Info("TG5 bound both wing commanders in slot 5.");
            }
            if(camera!=null&&camera.isActiveAndEnabled)foreach(var actor in bodies)actor?.Project(camera);
#if OATH_TEST
            Siege.LocalCamera(__instance,current,factory,entities);
#endif
            if(Atelier.Badges){
                if(dt<=0||camera==null)Names.Hide();
                else Names.Place(camera,bodies,current,factory,entities);
            }
        }catch(Exception ex){
            if(++failures<=3)Atelier.Warn("TG5 presentation "+ex);
            if(failures>=5){Close();session=current.BattleId;suspended=true;}
        }
    }
}
