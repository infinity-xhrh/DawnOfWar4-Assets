using Assets.Code.Gameplay.Vehicles;
using Code.Gameplay.Weapons;
using KingArt.Entities;
namespace Bloodthirster;

sealed class Walker:IDisposable
{
    readonly VehicleVisualPuppet puppet;
    readonly int owner,member,revision;
    readonly Transform root,body;
    readonly Transform[] bones=new Transform[RelicRig.Count];
    readonly ChaosPortraits.BodyVisibility veil=new();
    readonly SkinnedMeshRenderer skin;
    readonly Motion motion;
    readonly Inferno effects;
    Vector3 last;
    float yaw,health,time;
    bool shown;
    int deathTick=-1;
    Vector3 deathOrigin;
    internal bool Falling=>deathTick>=0;
    internal int Unit=>owner;
    internal Walker(VehicleVisualPuppet p)
    {
        puppet=p;owner=p.UnitEntityId;member=p.EntityId;root=p.Model.transform;
        revision=Garage.Revision;
        Renderer driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(driver==null)driver=root.GetComponentInChildren<MeshRenderer>(true);
        if(driver==null)throw new InvalidOperationException("Missing driver renderer");
        body=new GameObject("Bloodthirster | demonboss_melee"){layer=driver.gameObject.layer}.transform;
        // Keep the rig separate from the pooled controller. On death the
        // controller is recycled in a fraction of a second, while the
        // authored fall takes 260 animation frames.
        body.gameObject.SetActive(false);
        Follow(0);
        motion=new Motion(Garage.Rig,owner);
        try
        {
            for(int i=0;i<bones.Length;i++)
            {
                int parent=Garage.Rig.Parents[i];
                var bone=bones[i]=new GameObject(Garage.Rig.Names[i]).transform;
                bone.SetParent(parent<0?body:bones[parent],false);
            }
            skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=Garage.Mesh;skin.bones=bones;skin.rootBone=body;
            skin.quality=SkinQuality.Bone4;skin.skinnedMotionVectors=true;
            skin.localBounds=new Bounds(new Vector3(0,12,0),new Vector3(68,43,62));
            skin.sharedMaterials=Garage.Finish;
            skin.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
            skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
            skin.shadowCastingMode=driver.shadowCastingMode;
            skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
            effects=new Inferno(driver,body,bones);
        }
        catch{Dispose();throw;}
    }
    void Follow(float lift)
    {
        body.SetPositionAndRotation(root.TransformPoint(Vector3.up*(Motion.Scale*.5f))+Vector3.up*lift,root.rotation);
        body.localScale=root.lossyScale*Motion.Scale;
    }
    void Unmask()=>veil.Restore();
    void Hide()
    {
        if(body!=null)body.gameObject.SetActive(false);
        Unmask();shown=false;
    }
    internal void Fall()
    {
        if(!shown||Falling||body==null||Simulation.Current<0)return;
        deathTick=Simulation.Current;
        deathOrigin=body.position;
    }
    internal void Detach()=>Unmask();
    internal bool Afterlife()
    {
        if(!Falling||body==null||skin==null||revision!=Garage.Revision)return false;
        float seconds=(Simulation.Current-deathTick)/(float)Math.Max(1,Simulation.Frequency);
        float duration=Garage.Rig.Ordered[24].Seconds;
        if(seconds<0 || seconds>duration+1.35f)
        {
            return false;
        }
        float lowering=Mathf.Clamp01((seconds-duration)/1.35f);
        body.position=deathOrigin-Vector3.up*(lowering*lowering*8);
        var sample=motion.Update(bones,MathF.Min(Time.deltaTime,.1f),0,0,false,false,true,default,seconds);
        effects.Frame(sample,time+seconds);
        return true;
    }
    public void Dispose()
    {
        if(shown)Hide();
        effects?.Dispose();
        if(body!=null)U.Destroy(body.gameObject);
    }
    internal bool Frame()
    {
        if(root==null||body==null||skin==null||puppet.Model==null||puppet.Model.transform!=root||
            puppet.EntityId!=member||puppet.UnitEntityId!=owner||!Factory.Ours(puppet.Identifier)||revision!=Garage.Revision)return false;
        var pose=Simulation.View(owner);
        if(puppet.IsEnabled==EnablingState.Dying||pose.Dead)Fall();
        if(Falling)return Afterlife();
        var service=PuppetFactory.Instance?.EntityService;
        if(!puppet.IsVisible||!root.gameObject.activeInHierarchy||service==null||
           !service.IsVisibleInFogOfWar(owner,out bool fog)||fog)
        {
            if(shown)Hide();
            return true;
        }
        if(!shown)
        {
            shown=true;last=root.position;yaw=root.eulerAngles.y;health=puppet._health;
            body.gameObject.SetActive(true);
        }
        veil.Maintain(root,body);
        float dt=Math.Clamp(Time.deltaTime,0,.1f);
        float distance=Vector3.Dot(root.position-last,root.forward);
        float turn=Mathf.DeltaAngle(yaw,root.eulerAngles.y);
        last=root.position;yaw=root.eulerAngles.y;
        if(Math.Abs(distance)>2 || dt<=0)distance=0;
        if(Math.Abs(turn)>50 || dt<=0)turn=0;
        bool hit=puppet._health<health-Math.Max(health*.015f,.001f);
        health=puppet._health;
        Follow(pose.Clip==13?MathF.Sin(pose.T*MathF.PI)*3.7f:0);
        bool stunned=puppet.IsEnabled==EnablingState.Disabled && pose.Clip is not (11 or 12 or 13 or 41);
        var displayed=motion.Update(bones,dt,distance,turn,stunned,hit,false,pose);
        time+=dt;
        effects.Frame(displayed,time);
        return true;
    }
}
