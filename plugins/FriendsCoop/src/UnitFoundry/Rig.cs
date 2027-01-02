using Assets.Code.Gameplay.Vehicles;
using Assets.Code.BattleUtil;
using HarmonyLib;
using KingArt.Entities;
using UnitStreaming;
using UnityEngine;
using UnityEngine.Rendering;
using U=UnityEngine.Object;
namespace UnitFoundry;

// Rendering alone reads poses. No command, damage, hit, cooldown or owner registration runs here.
internal sealed partial class Rig:IDisposable
{
    internal readonly VehicleVisualPuppet Puppet;
    internal readonly int Owner;
    readonly Transform root,body;
    readonly Renderer[] native;
    readonly bool[] saved;
    readonly SkinnedMeshRenderer driver;
    readonly Transform[] bones=new Transform[Motion.Count];
    readonly LocalPose[] applied=new LocalPose[Motion.Count];
    readonly SkinnedMeshRenderer[] skins=new SkinnedMeshRenderer[8];
    readonly List<(Transform fx,Vector3 saved,Quaternion rot,int joint,Vector3 local)> sockets=new(16);
    readonly Transform[] plasma=new Transform[3];
    readonly int[] shotId=new int[3];
    readonly Vector3[] shotFrom=new Vector3[3],shotTo=new Vector3[3];
    bool visible,back;
    Vector3 last;
    float yaw,gait,idle,turn,pivot,walk,age,lastPhase,shownPhase,death,stun;
    int idleClip=17,cycle,shownClip=-1;
    internal bool TryCenter(out Vector3 center)
    {
        center=default;
        if(root==null || Puppet.UnitEntityId!=Owner)return false;
        center=root.position;return true;
    }

    internal Rig(VehicleVisualPuppet puppet)
    {
        Puppet=puppet;Owner=puppet.UnitEntityId;root=puppet.Model.transform;
        driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(driver==null)throw new InvalidOperationException("Mork missing native vehicle");
        native=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(x=>(Renderer)x)
            .Concat(root.GetComponentsInChildren<MeshRenderer>(true).Select(x=>(Renderer)x)).ToArray();
        saved=new bool[native.Length];
        var nodes=new Dictionary<string,Transform>(StringComparer.Ordinal);
        foreach(var node in root.GetComponentsInChildren<Transform>(true))nodes[node.name]=node;
        body=new GameObject("Morkanaut / Wazmakka").transform;
        body.gameObject.SetActive(false);body.SetParent(root,false);
        try
        {
            uint layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
            Markers.Set(driver.gameObject.layer,layers);
            WazEffects.Layers(driver.gameObject.layer,layers);
            for(int i=0;i<bones.Length;i++)
            {
                var joint=bones[i]=new GameObject(Motion.Names[i]).transform;
                int parent=Motion.Parent[i];joint.SetParent(parent<0?body:bones[parent],false);
            }
            for(int i=0;i<skins.Length;i++)
            {
                var go=new GameObject("Mork / "+MorkData.Parts[i]){layer=driver.gameObject.layer};
                go.transform.SetParent(body,false);
                var skin=skins[i]=go.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=Armour.Parts[i];skin.sharedMaterial=Armour.Paint[MorkData.Paint[i]];
                skin.rootBone=body;skin.bones=bones;skin.quality=SkinQuality.Bone4;
                skin.renderingLayerMask=layers;
                skin.lightProbeUsage=driver.lightProbeUsage;
                skin.receiveShadows=driver.receiveShadows;
                skin.shadowCastingMode=Armour.Shadows?driver.shadowCastingMode:ShadowCastingMode.Off;
                skin.skinnedMotionVectors=true;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
                skin.localBounds=new Bounds(new Vector3(0,5,0),new Vector3(29,26,29));
            }
            for(int i=0;i<plasma.Length;i++)
            {
                var go=new GameObject("Kustom Mega Blast"){layer=driver.gameObject.layer};
                go.SetActive(false);plasma[i]=go.transform;plasma[i].SetParent(body,false);
                go.AddComponent<MeshFilter>().sharedMesh=Armour.Bolt;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=Armour.Charge;
                r.renderingLayerMask=layers;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }
            // All offsets are relative to the bind frame of the corresponding DoW III barrel.
            void Fit(string key,int joint,float x,float y,float z)
            {
                if(nodes.TryGetValue(key,out var tr))
                    sockets.Add((tr,tr.localPosition,tr.localRotation,joint,new Vector3(x,y,z)-Motion.Bind[joint]));
            }
            for(int i=1;i<=6;i++)Fit("eff_weapon_gatling"+i,106,-.586f,7.563f,1.552f);
            Fit("eff_weapon_megaShoota",52,4.117f,6.303f,2.020f);
            Fit("eff_skorcha",4,0,5.69f,4.96f);
            for(int i=0;i<4;i++)
            {
                int joint=i<2?78+i:79+i;
                float x=i<2?-1.35f:-2.09f,y=(i&1)==0?10.30f:9.64f;
                Fit("eff_weapon_twinBigShoota_0"+(i+1),joint,x,y,-1.364f);
                Fit("eff_weapon_rokkitLauncha_0"+(i+1),joint,x,y,-1.05f);
            }
            idle=(Owner&15)/16f;
            Plugin.Msg.LogInfo($"Wazmakka owner={Owner} vehicle={puppet.EntityId} joints={bones.Length} sockets={sockets.Count}/16 layers={layers} at={Time.frameCount}");
        }
        catch{Dispose();throw;}
    }

    void Hide()
    {
        if(body!=null)body.gameObject.SetActive(false);
        if(visible)for(int i=0;i<native.Length;i++)if(native[i]!=null)native[i].forceRenderingOff=saved[i];
        foreach(var socket in sockets)
            if(socket.fx!=null)socket.fx.SetLocalPositionAndRotation(socket.saved,socket.rot);
        visible=false;
    }
    public void Dispose(){try{Hide();}finally{if(body!=null)U.Destroy(body.gameObject);}}
    internal bool Frame()
    {
        if(root==null || body==null || driver==null || Puppet.UnitEntityId!=Owner || Puppet.Model==null ||
           Puppet.Model.transform!=root || Puppet.Identifier!=Forge.V)return false;
        var entities=PuppetFactory.Instance?.EntityService;
        if(!driver.enabled||driver.sharedMesh==null||!driver.gameObject.activeInHierarchy||!Puppet.IsVisible||
           entities==null||!entities.IsVisibleInFogOfWar(Owner,out bool fog)||fog)
        {if(visible)Hide();return true;}
        if(!visible)
        {
            last=root.position;yaw=root.eulerAngles.y;
            for(int i=0;i<native.Length;i++)if(native[i]!=null)saved[i]=native[i].forceRenderingOff;
        }
        var state=Skills.View(Owner);
        float dt=Math.Clamp(Time.deltaTime,0,.08f);
        if(!visible||dt>0)Pose(state,dt);
        clock=Mathf.Repeat(clock+dt,3600);
        if(Puppet.IsEnabled!=EnablingState.Dying&&(state.HP>0||state.Away||
           state.FX.One.Born!=0||state.A.Start!=0||
           state.FX.GunAge is >=-.51f and <.38f||state.FX.LaunchAge is >=-.51f and <0||
           (state.Weight>0&&state.Clip is 33 or 38))&&WazEffects.BeginRig())DrawEffects(state);
        if(!visible)
        {
            body.gameObject.SetActive(true);visible=true;
            foreach(var renderer in native)if(renderer!=null)renderer.forceRenderingOff=true;
        }
        return true;
    }

    void Shell(int i,Skills.Bolt b,bool dying)
    {
        var shot=plasma[i];
        if(b.Start==0||dying)
        {
            if(shotId[i]!=0){shot.gameObject.SetActive(false);shotId[i]=0;}
            return;
        }
        if(shotId[i]!=b.Start)
        {
            int before=Array.IndexOf(shotId,b.Start);
            shotId[i]=b.Start;
            if(before>=0)
            {
                shotFrom[i]=shotFrom[before];shotTo[i]=shotTo[before];
            }
            else
            {
                var target=new Vectrics.Vector2D(b.DestinationX,b.DestinationY);
                shotTo[i]=new Vector3(b.DestinationX,BattlefieldUtilExtension.GetFloorHeight(target)+.35f,-b.DestinationY);
                shotFrom[i]=b.Phase<.12f?bones[52].TransformPoint(new Vector3(4.117f,6.303f,2.020f)-Motion.Bind[52]):
                    new Vector3(b.X,root.position.y+6,-b.Y);
            }
            shot.gameObject.SetActive(true);
        }
        float t=b.Phase;
        var delta=shotTo[i]-shotFrom[i];
        float curvature=Math.Min(8,delta.magnitude*.21f);
        float lift=4*curvature*t*(1-t);
        var direction=delta+Vector3.up*(4*curvature*(1-2*t));
        var q=direction.sqrMagnitude>.0001f?Quaternion.LookRotation(direction):Quaternion.identity;
        shot.SetPositionAndRotation(shotFrom[i]+delta*t+Vector3.up*lift,q*Quaternion.Euler(0,0,720*t));
        shot.localScale=Vector3.one*(1+Math.Min(.55f,Math.Max(0,(t-.85f)*4)));
    }

    void Pose(Skills.Frame s,float dt)
    {
        var now=root.position;
        float move=Vector3.Dot(now-last,root.forward),heading=root.eulerAngles.y;
        float angle=Mathf.DeltaAngle(yaw,heading);last=now;yaw=heading;
        if(Math.Abs(move)>2)move=0;
        if(Math.Abs(move)>.004f)back=move<0;
        float speed=Math.Abs(move)/Math.Max(.001f,dt);
        bool fast=speed>7.8f&&!back;
        gait=Mathf.Repeat(gait+Math.Abs(move)/(fast?15.4f:9.4f),1);
        walk=Mathf.MoveTowards(walk,Math.Min(1,speed/2.3f),dt*6);
        turn=Mathf.MoveTowards(turn,Math.Clamp(angle/Math.Max(dt,.001f)/78,-1,1),dt*8);
        if(Math.Abs(turn)>.04f)pivot=Mathf.Repeat(pivot+Math.Abs(angle)/90,1);
        else pivot=0;
        age+=dt;idle+=dt/Motion.Duration(idleClip);
        if(idle>=1)
        {
            idle-=1;
            idleClip=age>6 && cycle++%3==0 ? 14+(cycle/3)%3:17;
            age=0;
        }
        if(speed>.35f||Math.Abs(turn)>.2f){idleClip=17;age=0;}
        var rest=new Motion.Sample(idleClip,idle);
        var stride=new Motion.Sample(back?4:fast?3:5,gait);
        // Pivot_left_90 was exported as a stationary turn. The vehicle's own yaw supplies world rotation.
        var pivotPose=new Motion.Sample(10,turn<0?pivot:1-pivot);
        int clip=s.Clip;float phase=s.Phase,weight=s.Weight;
        bool dying=Puppet.IsEnabled==EnablingState.Dying;
        if(dying){death+=dt;clip=26;phase=Math.Min(1,death/Motion.Duration(26));weight=1;}
        else if(Puppet.IsEnabled==EnablingState.Disabled)
        {
            stun+=dt;clip=stun<.5f?23:21;phase=clip==23?stun*2:Mathf.Repeat(stun-.5f,1);weight=1;
        }
        else stun=0;
        if(clip!=shownClip || phase<lastPhase || !visible || dying || stun>0)shownPhase=phase;
        else shownPhase=Mathf.MoveTowards(shownPhase,phase,dt/Math.Max(.05f,Motion.Duration(clip))*1.4f);
        lastPhase=phase;shownClip=clip;
        var action=new Motion.Sample(clip,shownPhase);
        for(int j=0;j<bones.Length;j++)
        {
            var pose=walk>=1?stride.Joint(j):rest.Joint(j);
            if(walk<1)
            {
                if(Math.Abs(turn)>.04f)pose=pose.Mix(pivotPose.Joint(j),Math.Abs(turn));
                if(walk>0)pose=pose.Mix(stride.Joint(j),walk);
            }
            if(weight>0 && !(clip==0 && (j<49||j>56)))
            {
                bool legs=j==0||j is >=83 and <=104;
                pose=pose.Mix(action.Joint(j),legs&&!dying?weight*(1-walk*.87f):weight);
            }
            if(visible&&j!=62&&pose.Unchanged(in applied[j]))continue;
            var a=pose.Point;var b=pose.Turn;
            bones[j].SetLocalPositionAndRotation(new Vector3{x=a.X,y=a.Y,z=a.Z},new Quaternion{x=b.X,y=b.Y,z=b.Z,w=b.W});
            applied[j]=pose;
        }
        if(s.Away&&!dying)
        {
            var joint=bones[62];
            float floor=BattlefieldUtilExtension.GetFloorHeight(new Vectrics.Vector2D(s.X,s.Y));
            var target=new Vector3(s.X,floor+s.Height,-s.Y);
            joint.SetPositionAndRotation(target,Quaternion.Euler(s.Tilt,s.Yaw,0));
            skins[4].localBounds=new Bounds(body.InverseTransformPoint(target),new Vector3(13,13,13));
        }
        else if(wasAway)skins[4].localBounds=new Bounds(new Vector3(0,5,0),new Vector3(29,26,29));
        if(wasAway!=s.Away)skins[4].skinnedMotionVectors=false;
        else if(!skins[4].skinnedMotionVectors)skins[4].skinnedMotionVectors=true;
        wasAway=s.Away;
        Shell(0,s.A,dying);Shell(1,s.B,dying);Shell(2,s.C,dying);
        foreach(var entry in sockets)
        {
            var joint=bones[entry.joint];
            if(entry.fx!=null)entry.fx.SetPositionAndRotation(joint.TransformPoint(entry.local),joint.rotation);
        }
    }
    bool wasAway;
}

internal static class Hangar
{
    static readonly Vehicles<Rig> pool=new(id=>id==Forge.V,p=>new Rig(p));
    static bool failed;
    internal static Dictionary<IntPtr,Rig>.ValueCollection ActiveModels=>pool.Live.Values;
    internal static void Queue(VehicleVisualPuppet p,bool add){if(!failed)pool.ChangePuppet(p,add);}
    internal static void Clear(){failed=false;pool.Clear();Markers.Clear();Armour.Free();}
    internal static void Update(VehicleSystem system)
    {
        if(failed)return;
        try
        {
            if(Armour.Reload())Clear();
            var art=Armour.Art;
            pool.Update(system,art);
            if(art.Failed){pool.Clear();failed=true;return;}
            WazEffects.Begin();
            pool.Animate(art,rig=>rig.Frame());
            WazEffects.Flush();
            if(art.Ready)Markers.Update(system);
        }
        catch(Exception error){Clear();failed=true;Plugin.Msg.LogWarning("Mork visuals: "+error);}
    }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.CreateVisualPuppet))]
static class Spawn
{
    static void Postfix(VehicleVisualPuppet __result)
    {
        if(Forge.Active && __result!=null && __result.Identifier==Forge.V)Hangar.Queue(__result,true);
    }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.Reset))]
static class Recycle
{
    static void Prefix(VehicleVisualPuppet __instance)
    {
        if(Forge.Active && __instance.Identifier==Forge.V)Hangar.Queue(__instance,false);
    }
}
