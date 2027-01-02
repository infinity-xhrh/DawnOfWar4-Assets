using UnityEngine.Rendering;
namespace NurgleReserve;

// At most 32 transforms or two skin components are allocated per step,
// even when several pending units become visible on the same frame.
internal sealed class Body:IDisposable {
    readonly Materials type;
    readonly Transform[] bones;
    readonly int look,layer;
    readonly uint mask;
    readonly ShadowCastingMode shadow;
    readonly LightProbeUsage probes;
    readonly bool receive;
    int built,part;
    internal Motion Player {get;private set;}
    private readonly List<SkinnedMeshRenderer> attached=new();
    internal void Bind(Renderer driver,int seed){
        if(!Fitted||Root==null||driver==null||attached.Count==0)throw new InvalidOperationException("Standby body invalid");
        int nativeLayer=driver.gameObject.layer;
        var layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
        Root.gameObject.layer=nativeLayer;
        var shadows=driver.shadowCastingMode;
        var probes=driver.lightProbeUsage;
        var receive=driver.receiveShadows;
        foreach(var mesh in attached){
            if(mesh==null||mesh.sharedMesh==null)throw new InvalidOperationException("Standby mesh invalid");
            mesh.gameObject.layer=nativeLayer;mesh.renderingLayerMask=layers;
            mesh.shadowCastingMode=shadows;mesh.lightProbeUsage=probes;mesh.receiveShadows=receive;
        }
        Player=new Motion(type.Anim,seed);
    }
    internal readonly Transform Root;
    internal bool Fitted {get;private set;}
    internal int Look=>look;
    internal Body(Materials data,int variant,int seed,Renderer driver){
        type=data;var rig=type.Anim.Rig;
        bones=new Transform[rig.Names.Length];look=variant%rig.Looks;
        layer=driver!=null?driver.gameObject.layer:0;
        mask=HullSurface.VehicleLayers(driver!=null?driver.renderingLayerMask:1u);
        receive=driver==null||driver.receiveShadows;
        probes=driver!=null?driver.lightProbeUsage:LightProbeUsage.BlendProbes;
        shadow=driver!=null?driver.shadowCastingMode:ShadowCastingMode.On;
        Player=new(type.Anim,seed);
        Root=new GameObject("NRV "+rig.Key){layer=layer}.transform;
        Root.gameObject.SetActive(false);Root.localScale=Vector3.one*ViewSize.Scale(rig.Key);
    }
    internal bool Fit(){
        if(Fitted)return true;
        var rig=type.Anim.Rig;
        if(built<bones.Length){
            int end=Math.Min(built+32,bones.Length);
            for(;built<end;built++){
                var t=bones[built]=new GameObject(rig.Names[built]).transform;
                var parent=rig.Parents[built];t.SetParent(parent<0?Root:bones[parent],false);
            }
            return false;
        }
        int made=0;
        while(part<type.Parts.Count&&made<2){
            var p=type.Parts[part++];
            if((p.LookMask&(1<<look))==0)continue;
            var go=new GameObject(p.Mesh.name){layer=layer};go.transform.SetParent(Root,false);
            var skin=go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=p.Mesh;skin.rootBone=Root;
            skin.bones=Array.ConvertAll(p.Bones,k=>bones[k]);
            skin.quality=SkinQuality.Bone4;
            skin.skinnedMotionVectors=true;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
            float d=rig.Key switch {"kugath"=>15,"beast"=>10,"grinder"=>9,_=>5};
            skin.localBounds=new Bounds(new Vector3(0,d*.26f,0),Vector3.one*(2*d));
            attached.Add(skin);skin.sharedMaterial=p.Material;skin.renderingLayerMask=mask;
            skin.receiveShadows=receive;skin.shadowCastingMode=shadow;skin.lightProbeUsage=probes;
            made++;
        }
        if(part<type.Parts.Count)return false;
        Apply(Player.Step(0,0,0,0,Cue.Rest));Fitted=true;return true;
    }
    internal void Apply(Joint[] joints){
        for(int j=0;j<joints.Length;j++){
            var p=joints[j].Position;var q=joints[j].Rotation;
            bones[j].SetLocalPositionAndRotation(new Vector3(p.X,p.Y,p.Z),new Quaternion(q.X,q.Y,q.Z,q.W));
        }
    }
    internal void At(string name,float phase)=>Apply(Player.Pose(type.Anim.Tracks[name],phase));
    internal Vector3 Release(bool rider){
        // The WH3 throw peaks at frames 70-73/114, bombard at frame 18/82.
        Apply(Player.Release(rider));
        int i=Array.IndexOf(type.Anim.Rig.Names,rider?"rider_hand_right":"hand_right");
        if(i<0||bones[i]==null)throw new InvalidDataException("Missing release joint");
        return bones[i].position+Root.forward*(rider?.48f:.86f)+Vector3.up*(rider?.43f:.05f);
    }
    public void Dispose(){if(Root!=null){Root.gameObject.SetActive(false);U.Destroy(Root.gameObject);}}
}
