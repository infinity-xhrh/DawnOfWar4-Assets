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
namespace PrimarchAtelier;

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
    private GameObject? host,steel;
    private SkinnedMeshRenderer? skin;
    private MeshFilter? bladeMesh;
    private MeshRenderer? bladeSurface;
    private bool hidden,visible,reported,observed,steelError;
    private int detail=-1,updates,hand,head,knee;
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
            closeSeen=true;Atelier.Info($"PT1 {coat.Data.Code} L0 close view, {skin!.sharedMesh.vertexCount}v.");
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
        knee=data.Index("R_knee_JNT");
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
        effector=Find("eff_R_hand");
        root=inputs[head]!.parent;
        if(root==null)throw new InvalidOperationException("No Lion pose root.");
        original=ComponentAt<SkinnedMeshRenderer>(root.Find("main"))??ComponentAt<SkinnedMeshRenderer>(Find("main"))
            ??throw new InvalidOperationException("Missing native main surface.");
        if(original==null||original.sharedMesh==null)throw new InvalidOperationException("Lion streaming.");
        oldShield=ComponentAt<MeshRenderer>(inputs[data.Index("att_L_hand")]!.Find("shield"))??ComponentAt<MeshRenderer>(Find("shield"));
        oldBlade=ComponentAt<MeshRenderer>(inputs[hand]!.Find("sword"))??ComponentAt<MeshRenderer>(Find("sword"));
        if(oldShield==null||oldBlade==null)throw new InvalidOperationException("Missing shield or sword mount.");
        try{
            host=new GameObject("PT1 | "+data.Code+" | skin");host.SetActive(false);host.layer=original.gameObject.layer;
            var join=new Il2CppReferenceArray<Transform>(count);
            for(int i=0;i<count;i++){
                var pivot=new GameObject("PT1 "+data.Bones[i].Name);var temp=pivot.transform;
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
            Atelier.Info($"PT1 {data.Code} linked to {Id}, mounts 11/11, free offhand, donor main={original.sharedMesh.name} sword={oldBlade.name} shield={oldShield.name}.");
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
        if(!remove)ReleaseArc();
        if(hidden==remove)return;
        // No mutation of native mesh data, Transform, enabled state, colliders or shared materials.
        hidden=remove;
        if(original!=null)original.forceRenderingOff=remove;
        if(oldShield!=null)oldShield.forceRenderingOff=remove;
        // Guilliman uses the live blade under his flame. The other sword
        // hands can move independently, so never leave a second sword in the air.
        if(rig.Data.Code!='G'&&oldBlade!=null)oldBlade.forceRenderingOff=remove;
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

    // The controller creates its short-lived power-weapon object asynchronously.
    // Only its local visual child may follow our right wrist. Never move the two
    // game hand anchors, the weapon/collider, the source actor or the effect pool.
    private Transform? lightObject,lightParent,effector;
    private Vector3 lightRest;
    private Quaternion lightRot;
    private bool lightError,lightSeen;
    private int lightSlots=-1;
    private static bool PowerArc(string value) {
        return value.StartsWith("PowerWeapon_Sword_Primarch",StringComparison.OrdinalIgnoreCase);
    }
    private void ReleaseArc() {
        var t=lightObject;var p=lightParent;
        lightObject=null;lightParent=null;lightSlots=-1;
        if(t!=null&&p!=null&&t.parent==p)t.SetLocalPositionAndRotation(lightRest,lightRot);
    }
    private void GuideArc() {
        if(coat.Data.Code=='G'||lightError)return;
        try{
            var native=inputs[hand]!;
            if(lightObject!=null&&(lightParent==null||lightObject.parent!=lightParent||!lightObject.gameObject.activeInHierarchy))
                ReleaseArc();
            if(lightObject==null){
                if((updates&7)!=0)return;
                int slots=native.childCount+(effector==null?0:effector.childCount)+(oldBlade==null?0:oldBlade.transform.childCount)+root.childCount;
                if(slots==lightSlots&&updates%96!=0)return;
                lightSlots=slots;
                var tree=root.GetComponentsInChildren<Transform>(false);
                for(int j=0;j<tree.Length;j++){
                    var t=tree[j];if(t==null||!PowerArc(t.name)||!t.gameObject.activeInHierarchy)continue;
                    var owner=t.parent;
                    if(owner==null||!(owner==native||owner==effector||(oldBlade!=null&&owner==oldBlade.transform)))continue;
                    lightObject=t;lightParent=owner;lightRest=t.localPosition;lightRot=t.localRotation;
                    if(!lightSeen){Atelier.Info($"PT1 {coat.Data.Code} blade light {t.name} on {owner.name}.");lightSeen=true;}
                    break;
                }
                if(lightObject==null)return;
            }
            var parent=lightParent!;var wrist=joints[hand];
            var baseRot=Coords.Unity(rig.Data.Bones[hand].Axis);
            var delta=wrist.rotation*Coords.Unity(rig.LightAxis)*baseRot*Quaternion.Inverse(native.rotation);
            var goal=wrist.position+delta*(parent.TransformPoint(lightRest)-native.position);
            var angle=Quaternion.Inverse(parent.rotation)*delta*parent.rotation*lightRot;
            lightObject.SetLocalPositionAndRotation(parent.InverseTransformPoint(goal),angle);
        }catch(Exception ex){
            lightError=true;
            try{ReleaseArc();}catch{lightObject=null;lightParent=null;}
            Atelier.Warn("PT1 optional blade light "+ex.Message);
        }
    }
    private void Steel(){
        if(coat.Data.Code!='S'||steelError||oldBlade==null)return;
        try{
            // Reuse the local core mesh under Encarmine, following the retargeted
            // right hand. A missing or pooled renderer simply leaves our blade.
            var f=oldBlade.GetComponent<MeshFilter>();
            var src=f==null?null:f.sharedMesh;
            var mat=oldBlade.sharedMaterial;
            if(src==null||mat==null){
                if(steel!=null)steel.SetActive(false);return;
            }
            if(steel==null){
                steel=new GameObject("PT1 | Encarmine steel");
                steel.SetActive(false);steel.layer=original.gameObject.layer;
                steel.transform.SetParent(joints[hand],false);
                bladeMesh=steel.AddComponent<MeshFilter>();bladeSurface=steel.AddComponent<MeshRenderer>();
                bladeSurface.renderingLayerMask=original.renderingLayerMask;
                bladeSurface.shadowCastingMode=original.shadowCastingMode;
            }
            if(bladeMesh!.sharedMesh==src&&bladeSurface!.sharedMaterial==mat&&steel.activeSelf)return;
            var basis=Coords.Unity(rig.Data.Bones[hand].Axis);
            var parent=inputs[hand]!;
            var edge=oldBlade.transform;
            Vector3 shift=parent.InverseTransformPoint(edge.position);
            if(shift.magnitude>1f){steel.SetActive(false);return;}
            steel.transform.localScale=edge.localScale;
            steel.transform.SetLocalPositionAndRotation(basis*shift,basis*Quaternion.Inverse(parent.rotation)*edge.rotation);
            bladeMesh.sharedMesh=src;bladeSurface!.sharedMaterial=mat;
            steel.SetActive(true);
        }catch(Exception e){
            steelError=true;
            if(steel!=null)steel.SetActive(false);Atelier.Warn("PT1 optional steel core "+e.Message);
        }
    }
    internal void Refresh(EntityService entities,float dt){
        if(!Exists)throw new InvalidOperationException("Pooled model was removed.");
        if(!root.gameObject.activeInHierarchy||!original.enabled||!original.gameObject.activeInHierarchy||
           original.sharedMesh==null||!entities.IsVisibleInFogOfWar(Id,out bool fog)||fog){
            SetVisible(false);return;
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
        Vector3 world=root.position;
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
        if(!rig.Unshielded(seconds,pace,action)||!rig.Solve(seconds,pace,action)){SetVisible(false);return;}
        ChooseDetail();
        host!.transform.SetPositionAndRotation(world,rootRot);host.transform.localScale=root.lossyScale;
        for(int i=0;i<joints.Length;i++){
            var p=rig.Pose[i];joints[i].SetLocalPositionAndRotation(Coords.Unity(p.P),Coords.Unity(p.D));
        }
        if((updates&15)==0)Steel();
        SetVisible(true);GuideArc();
        if(!reported){
            firstHand=rig.Pose[hand];firstKnee=rig.Pose[knee];
            reported=true;Atelier.Info($"PT1 {coat.Data.Code} visible. L{detail} {skin!.sharedMesh.vertexCount}v, native carrier {Id}.");
        }else if(!observed){
            excursion=Math.Max(excursion,N.Distance(rig.Pose[hand].P,firstHand.P)+N.Distance(rig.Pose[knee].P,firstKnee.P));
            if(updates>=12&&excursion>.013f&&skin!.isVisible){
                observed=true;Atelier.Info($"PT1 {coat.Data.Code} rendered with live joint motion. displacement={excursion:F4}.");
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
    private static readonly Body?[] bodies=new Body?[3];
    private static readonly Wardrobe?[] material=new Wardrobe?[3];
    private static readonly float[] next=new float[3];
    private static readonly int[] issues=new int[3];
    private static int cameraFrame=-1,session=-1,failures;
    private static bool admitted,suspended;
    // Check only these three player IDs against the presentation table on each frame.
    // No interceptors run on the game's general model recycling paths.
    private static void Drop(int i) {
        var old=bodies[i];bodies[i]=null;next[i]=0;
        try{old?.Dispose();}catch(Exception ex){Atelier.Warn("PT1 restore "+ex.Message);}
    }
    internal static void Close() {
        if(session<0)return;
        session=-1;admitted=false;failures=0;suspended=false;
        for(int i=0;i<3;i++){
            Drop(i);issues[i]=0;
            try{material[i]?.Dispose();}catch{}
            material[i]=null;
        }
        try{TrialCards.Reset();}catch{}
        try{Names.Destroy();}catch{}
        Atelier.Info("PT1 detached. Native renderers restored.");
    }
    private static void Draw(int i,Identity pair,FigureData data,PuppetFactory factory,EntityService entities,float dt,float now) {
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
                        if(!entities.TryGetEntityInfo(child,out var ck,out var cs,out _)||(int)cs!=1)continue;
                        if(ck!=EntityType.Model&&ck!=EntityType.Vehicle&&ck!=EntityType.Unit)continue;
                        id=child;model=candidate;break;
                    }
                }
                if(model==null){
                    if(bodies[i]!=null)Drop(i);
                    if(++issues[i]==24||issues[i]==7)Atelier.Warn($"PT1 pending {pair.Unit}/{pair.Model} children [{kids}].");
                    next[i]=now+.18f;return;
                }
            }
        }
        if(!entities.TryGetEntityInfo(id,out var kind,out var seat,out string identifier)||(int)seat!=1||
            (kind!=EntityType.Unit&&kind!=EntityType.Model&&kind!=EntityType.Vehicle)||
            identifier==null||!identifier.EndsWith("_spm_primarch_lion",StringComparison.Ordinal)){
            if(bodies[i]!=null)Drop(i);
            if(++issues[i]==6)Atelier.Warn($"PT1 invalid candidate {pair.Unit}/{id} kind={kind} slot={(int)seat} label={identifier}.");
            next[i]=now+.13f;return;
        }
        if(bodies[i] is Body old&&(old.Key!=model.Pointer||old.Id!=id||!old.Exists))Drop(i);
        if(bodies[i]==null) {
            for(int j=0;j<3;j++)if(j!=i&&bodies[j]?.Key==model.Pointer)Drop(j);
            if(material[i]==null){
                var source=model.transform;
                if(source==null)return;
                if(issues[i]==0)Atelier.Info($"PT1 {data.Code} visual member {id} ({kind} / {identifier}), root {source.name}.");
                var stock=source.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if(stock==null||stock.sharedMaterial==null){if(++issues[i]==19)Atelier.Warn($"PT1 missing native surface for {source.name}");next[i]=now+.125f;return;}
                material[i]=new Wardrobe(data,stock.sharedMaterial);
            }
            bodies[i]=new Body(id,model,material[i]!);
            issues[i]=0;
        }
        bodies[i]!.Refresh(entities,dt);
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
            if(!t.IsCompletedSuccessfully){suspended=true;Atelier.Warn("PT1 mesh validation failed "+t.Exception);return;}
            var factory=PuppetFactory.Instance;var entities=factory?.EntityService;
            if(factory==null||entities==null){
                for(int i=0;i<3;i++)Drop(i);
                Names.Hide();return;
            }
            float now=Time.unscaledTime;float dt=Math.Clamp(Time.deltaTime,0f,.11f);
            for(int i=0;i<3;i++)try{
                Draw(i,current.Actors[i],t.Result[i],factory,entities,dt,now);
            }catch(Exception ex){
                Drop(i);next[i]=now+Math.Min(5f,.29f*(++issues[i]));
                if(issues[i]==1||issues[i]==5||issues[i]==20)Atelier.Warn($"PT1 {Atelier.Roles[i]} stream retry {issues[i]}. "+ex);
            }
            if(!admitted&&bodies[0]!=null&&bodies[1]!=null&&bodies[2]!=null){
                admitted=true;Atelier.Info("PT1 bound all 3 slot-1 actors. Enemy presentations are untouched.");
            }
            var camera=__instance.MainCamera;
            if(camera!=null&&camera.isActiveAndEnabled)foreach(var actor in bodies)actor?.Project(camera);
            if(Atelier.Badges){
                if(dt<=0||camera==null)Names.Hide();
                else Names.Place(camera,bodies);
            }
        }catch(Exception ex){
            if(++failures<=3)Atelier.Warn("PT1 presentation "+ex);
            if(failures>=5){Close();session=current.BattleId;suspended=true;}
        }
    }
}
