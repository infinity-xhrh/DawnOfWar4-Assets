using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Watch=System.Diagnostics.Stopwatch;
namespace SkavenUnits;

// One bounded stream, one upload across all eight types per rendered frame.
internal sealed class Garage
{
    static readonly Garage[] kits=Roster.All.Select(d=>new Garage(d)).ToArray();
    internal static Garage For(Definition d)=>kits[d.Index];
    static ArtStream reader;
    static int lastFrame=-1,probe;
    static long started;
    static bool skinOK;
    internal readonly Definition Def;
    internal readonly Mesh[] Meshes;
    internal Material Finish;
    internal Sprite Icon;
    readonly Texture2D[] maps=new Texture2D[5];
    internal ArtStream.Rig Rig;
    Matrix4x4[] inverse;
    internal bool Ready,Failed;
    internal int Generation;
    int quality;
    internal GameObject Prototype;
    Transform[] template;
    ArtStream.Joint[] resting;
    int built;
    static Garage preparing;
    // Preserve inactive geometry only. No tickets, motions, native puppets, transforms
    // from the stock unit or previous battle can be carried into a new binding.
    internal sealed record Shell(GameObject Model,Transform Body,SkinnedMeshRenderer Skin,Transform[] Bones);
    readonly Stack<Shell> spare=new();
    bool assembled;
    internal Shell Borrow()
    {
        while(spare.TryPop(out var shell)){
            if(shell.Model!=null&&shell.Body!=null&&shell.Skin!=null){
                return shell;
            }
            if(shell.Model!=null)U.Destroy(shell.Model);
        }
        var model=U.Instantiate(Prototype);
        try{
            var body=model.transform;
            body.localScale=Vector3.one*Actor.ScaleFor(Def);
            var skin=model.GetComponent<SkinnedMeshRenderer>();Transform[] bones=skin.bones;
            if(bones.Length!=Rig.Parents.Length||skin.rootBone!=body||bones[0]==null||bones[0].parent!=body)
                throw new InvalidDataException("Unresolved skeleton");
            return new Shell(model,body,skin,bones);
        }catch{U.Destroy(model);throw;}
    }
    internal void Return(Shell shell,int age)
    {
        if(shell?.Model==null)return;
        shell.Model.SetActive(false);
        if(Ready&&age==Generation&&shell.Skin!=null&&spare.Count<Def.Members*2)spare.Push(shell);
        else U.Destroy(shell.Model);
    }
    ArtStream.BodyPart building;
    int meshPhase;
    // One inactive hierarchy per type. Instantiate reuses its bone references by
    // Unity's internal remapping. Never rebuild the hierarchy in the spawn callback.
    void StepTemplate()
    {
        if(assembled){
            // Validate and cache a single inactive copy on a separate upload frame.
            var shell=Borrow();
            spare.Push(shell);Ready=true;preparing=null;
            Info($"Ready {Def.Id} joints={Rig.Parents.Length} clips={Rig.Clips.Length} meshes={Meshes.Length} queue={Finish.renderQueue} ms={(Watch.GetTimestamp()-started)*1000d/Watch.Frequency:F1}");
            return;
        }
        if(Prototype==null){
            Prototype=new GameObject("Skaven | "+Def.Id){hideFlags=HideFlags.DontUnloadUnusedAsset};
            Prototype.SetActive(false);
            template=new Transform[Rig.Parents.Length];
        }
        int end=Math.Min(built+20,template.Length);
        while(built<end){
            int parent=Rig.Parents[built];
            var t=new GameObject("sv"+built).transform;
            t.SetParent(parent<0?Prototype.transform:template[parent],false);
            var pos=resting[built].Position;var rot=resting[built].Rotation;
            t.SetLocalPositionAndRotation(new Vector3(pos.X,pos.Y,pos.Z),new Quaternion(rot.X,rot.Y,rot.Z,rot.W));
            template[built++]=t;
        }
        if(built<template.Length)return;
        resting=null;
        var skin=Prototype.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=Meshes[0];skin.bones=template;skin.rootBone=Prototype.transform;
        skin.skinnedMotionVectors=true;skin.sharedMaterial=Finish;
        float extent=Def.Kind==Kind.Verminking?13:Def.Body==Body.Monster?8:6;
        skin.localBounds=new Bounds(new Vector3(0,Def.Kind==Kind.Verminking?2.5f:1,0),new Vector3(extent,extent,extent));
        skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
        assembled=true;
    }
    Garage(Definition d){Def=d;Meshes=new Mesh[ArtStream.Variants(d.Index)];}
    internal static void Begin(){
        started=Watch.GetTimestamp();
        reader=new ArtStream(Folder);
    }
    // Copy contiguous buffers once. Il2Cpp's implicit managed array conversion
    // otherwise runs a bounds-checked setter for every byte of a BC atlas.
    static Il2CppStructArray<T> Native<T>(ReadOnlySpan<T> values) where T:unmanaged
    {
        var result=new Il2CppStructArray<T>(values.Length);
        values.CopyTo(result.AsSpan());
        return result;
    }
    static Il2CppStructArray<T> ArrayOf<T>(byte[] bytes) where T:unmanaged=>Native<T>(MemoryMarshal.Cast<byte,T>(bytes));
    void LoadRig(ArtStream.Rig rig)
    {
        Rig=rig;
        resting=new Motion(rig,0,Actor.ScaleFor(Def)).Step(default);
        inverse=new Matrix4x4[rig.Parents.Length];
        for(int i=0;i<inverse.Length;i++){
            int j=i*12;var b=rig.Inverse;
            inverse[i]=new Matrix4x4(new(b[j],b[j+4],b[j+8],0),new(b[j+1],b[j+5],b[j+9],0),
               new(b[j+2],b[j+6],b[j+10],0),new(b[j+3],b[j+7],b[j+11],1));
        }
    }
    void Geometry(ArtStream.BodyPart p)
    {
        if(!skinOK){
            var test=new[]{new ArtStream.Skin(.4f,.3f,.2f,.1f,9,4,1,3)};
            var value=MemoryMarshal.Cast<ArtStream.Skin,BoneWeight>(test)[0];
            if(value.weight0!=.4f||value.weight3!=.1f||value.boneIndex0!=9||value.boneIndex3!=3)
                throw new InvalidDataException("Unity skin layout");
            skinOK=true;
        }
        var mesh=Meshes[p.Variant]=new Mesh{name=Def.Id+" "+p.Variant,hideFlags=HideFlags.DontUnloadUnusedAsset};
        mesh.vertices=ArrayOf<Vector3>(p.Vertices);
        building=p;meshPhase=1;preparing=this;
    }
    // Keep only one full attribute upload (or finalisation) per frame.
    // Mesh binding is deferred until all channels and the index buffer exist.
    void ContinueGeometry()
    {
        var p=building;var mesh=Meshes[p.Variant];
        switch(meshPhase++){
            case 1:mesh.normals=ArrayOf<Vector3>(p.Normals);return;
            case 2:mesh.uv=ArrayOf<Vector2>(p.UV);return;
            case 3:mesh.tangents=ArrayOf<Vector4>(p.Tangents);return;
            case 4:
                mesh.bindposes=Native<Matrix4x4>(inverse);
                mesh.boneWeights=Native<BoneWeight>(MemoryMarshal.Cast<ArtStream.Skin,BoneWeight>(p.Weights));
                return;
            case 5:
                mesh.subMeshCount=1;
                mesh.SetTriangles(Native<int>(p.Triangles),0,false,0);
                return;
            case 6:
                mesh.RecalculateBounds();mesh.UploadMeshData(true);
                meshPhase=0;building=null;preparing=null;
                return;
            default:throw new InvalidOperationException("Mesh upload phase");
        }
    }
    unsafe void Texture(ArtStream.Map map)
    {
        if(map.Slot==4&&Icon!=null&&maps[4]!=null)return;
        if(map.Slot==3)return; // viewer-only emission mask
        var fmt=map.Format switch{1=>TextureFormat.DXT1,5=>TextureFormat.DXT5,_=>TextureFormat.RGBA32};
        var tex=maps[map.Slot]=new Texture2D(map.Width,map.Height,fmt,map.Format!=0,map.Slot is 1 or 2 or 3){
            name=$"{Def.Id}_{map.Slot}",hideFlags=HideFlags.DontUnloadUnusedAsset,
            filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
        if(map.Format!=0)tex.ignoreMipmapLimit=true;
        // Unity copies a pinned BC payload synchronously. No second full-size IL2CPP byte array.
        fixed(byte* p=map.Data)tex.LoadRawTextureData((IntPtr)p,map.Data.Length);
        tex.Apply(false,true);
        if(map.Slot==4){
            Icon=Sprite.Create(tex,new Rect(0,0,map.Width,map.Height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            Icon.name=Def.Face;Icon.hideFlags=HideFlags.DontUnloadUnusedAsset;
            Portrait.Refresh(Def);
        }
    }
    void Surface()
    {
        if(Finish==null){
            var shader=Shader.Find("HDRP/Lit");
            if(shader==null||!shader.isSupported)throw new InvalidOperationException("Missing HDRP/Lit");
            Finish=new Material(shader){name="Skaven "+Def.Id,hideFlags=HideFlags.DontUnloadUnusedAsset};
        }
        var mat=Finish;
        mat.SetTexture("_BaseColorMap",maps[0]);mat.SetTexture("_NormalMap",maps[1]);mat.SetTexture("_MaskMap",maps[2]);
        mat.SetFloat("_NormalScale",.78f);mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.84f);
        mat.SetFloat("_SmoothnessRemapMin",.03f);mat.SetFloat("_SmoothnessRemapMax",.85f);
        mat.SetColor("_BaseColor",new Color(1.15f,1.1f,1.05f,1));
        // The retail low-quality HDRP variant ignores the emissive mask, which
        // otherwise makes the whole skinned mesh glow. Warpstone is in albedo.
        mat.SetColor("_EmissiveColor",Color.black);
        if(!HullSurface.Seal(mat,true))throw new InvalidDataException("Invalid HDRP material "+mat.name);
        mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
        mat.DisableKeyword("_EMISSIVE_COLOR_MAP");
        quality=QualitySettings.GetQualityLevel();
    }
    void Accept(object value)
    {
        switch(value){
            case ArtStream.Problem bad:throw new InvalidDataException(bad.Message);
            case ArtStream.Rig rig:LoadRig(rig);break;
            case ArtStream.BodyPart p:Geometry(p);break;
            case ArtStream.Map t:Texture(t);break;
            case ArtStream.Complete:
                if(Rig==null||Meshes.Any(m=>m==null)||maps.Where((_,i)=>i!=3).Any(m=>m==null))throw new InvalidDataException("Incomplete kit");
                Surface();
                preparing=this;
                break;
            default:throw new InvalidDataException("Unknown block");
        }
    }
    static int needs;
    bool retried;
    internal bool Renew(){
        if(!Plugin.C30||!Ready||retried)return false;
        if(Prototype!=null&&Finish!=null&&Meshes.All(m=>m!=null)&&
           maps[0]!=null&&maps[1]!=null&&maps[2]!=null)return false;
        retried=true;
        Free(true);
        needs|=1<<Def.Index;
        Info($"C30 reloading only {Def.Id} after visual invalidation");
        return true;
    }
    void Fail(Exception ex)
    {
        Failed=true;Free();
        Msg.LogWarning(Def.Id+" uses native appearance: "+ex.Message);
    }
    internal static bool Pump()
    {
        int frame=Time.frameCount;
        if(frame==lastFrame)return false;
        lastFrame=frame;
        if(Volley.Warm()||Voices.Warm())return true;
        if(preparing!=null){
            var kit=preparing;
            int phase=kit.meshPhase;
            try{if(phase>0)kit.ContinueGeometry();else kit.StepTemplate();}catch(Exception e){preparing=null;kit.Fail(e);}
            return true;
        }
        if(reader!=null&&reader.Take(out var item)){
            if(item.Type<0){
                try{
                    if(item.Value is ArtStream.Problem error)throw new InvalidDataException(error.Message);
                    if(item.Value is ArtStream.Atlas texture)Volley.Load(texture);
                    else if(item.Value is ArtStream.Sample sample)Voices.Load(sample);
                }catch(Exception e){
                    if(item.Type==ArtStream.Voices)Voices.Disable(e);else Volley.Disable(e);
                }
                return true;
            }
            var g=kits[item.Type];
            if(!g.Failed){
                try{g.Accept(item.Value);}catch(Exception ex){g.Fail(ex);}
            }
            return true;
        }
        if(needs!=0&&(reader==null||reader.Finished&&!reader.Alive)){
            for(int i=0;i<kits.Length;i++)if((needs&(1<<i))!=0){
                needs&=~(1<<i);
                try{reader=new ArtStream(Folder,i);}catch(Exception ex){kits[i].Fail(ex);}
                return true;
            }
        }
        if((frame&7)==0){
            var g=kits[probe];probe=(probe+1)%kits.Length;
            if(g.Ready)try{
                if(g.Renew())return true;
                if(g.Prototype==null||g.Finish==null||g.Meshes.Any(m=>m==null)||g.maps.Where((_,i)=>i!=3).Any(m=>m==null))
                    throw new InvalidOperationException("Resource invalidated");
                if(g.quality!=QualitySettings.GetQualityLevel()||g.Finish.renderQueue!=HullSurface.VehicleQueue||
                   !g.Finish.IsKeywordEnabled("_DISABLE_DECALS")||!g.Finish.IsKeywordEnabled("_NORMALMAP")){
                    g.Surface();return true;
                }
            }catch(Exception e){g.Fail(e);}
        }
        return false;
    }
    void Free(bool preserveCard=false)
    {
        bool retain=preserveCard&&Icon!=null&&maps[4]!=null;
        var card=retain?maps[4]:null;
        Ready=false;Generation++;Rig=null;inverse=null;
        while(spare.TryPop(out var shell))if(shell.Model!=null)U.Destroy(shell.Model);
        assembled=false;
        if(Prototype!=null)U.Destroy(Prototype);
        Prototype=null;template=null;resting=null;built=0;building=null;meshPhase=0;
        foreach(var mesh in Meshes)if(mesh!=null)U.Destroy(mesh);
        if(!retain&&Icon!=null)U.Destroy(Icon);
        if(Finish!=null)U.Destroy(Finish);
        foreach(var tex in maps)if(tex!=null&&tex!=card)U.Destroy(tex);
        Finish=null;if(!retain)Icon=null;
        Array.Clear(Meshes);Array.Clear(maps);if(retain)maps[4]=card;
    }
    internal static void Clear()
    {
        preparing=null;
        var prior=reader;reader=null;prior?.Cancel();
        needs=0;
        foreach(var g in kits){g.Free();g.Failed=false;g.retried=false;}
        lastFrame=-1;probe=0;
    }
}
