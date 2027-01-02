using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Watch=System.Diagnostics.Stopwatch;
namespace KhorneUnits;

// One global upload per frame across all three types. A pending actor never owns a reader.
internal sealed class Garage
{
    static readonly Garage[] kits=Roster.All.Select(k=>new Garage(k)).ToArray();
    internal static Garage For(Kind k)=>kits[k.Index];
    static int cursor,uptime=-1;
    readonly Kind kind;
    internal readonly Mesh[] Meshes;
    internal readonly Material[] Finish;
    readonly Texture2D[,] textures;
    internal ArtStream.Skeleton Rig;
    Matrix4x4[] inverse;
    internal GameObject Prototype {get;private set;}
    Transform[] prototypeBones;
    int nextBone;
    internal bool Ready,Failed;
    internal int Generation;
    int quality,check,retries;
    ArtStream reader;
    long start;
    static bool skinOK;
    Garage(Kind k)
    {
        kind=k;Meshes=new Mesh[k.Giant?1:3];Finish=new Material[k.Giant?6:5];
        textures=new Texture2D[k.Index==1?5:4,3];
    }
    static Il2CppStructArray<T> Native<T>(ReadOnlySpan<T> values) where T:unmanaged
    {
        var result=new Il2CppStructArray<T>(values.Length);
        values.CopyTo(result.AsSpan());
        return result;
    }
    static Il2CppStructArray<T> ArrayOf<T>(byte[] bytes) where T:unmanaged=>Native<T>(MemoryMarshal.Cast<byte,T>(bytes));
    void LoadRig(ArtStream.Skeleton rig)
    {
        Rig=rig;
        inverse=new Matrix4x4[rig.Names.Length];
        for(int i=0;i<inverse.Length;i++)
        {
            var value=Matrix4x4.identity;
            for(int y=0;y<3;y++)for(int x=0;x<4;x++)value[y,x]=rig.Bind[i*12+y*4+x];
            inverse[i]=value;
        }
        Prototype=new GameObject("KU "+kind.Art+" inactive rig");
        Prototype.SetActive(false);
        prototypeBones=new Transform[rig.Names.Length];nextBone=0;
    }
    void BuildSkeleton()
    {
        // The inactive template belongs to this battle. The clone remaps the
        // renderer's bone references without creating 116 managed game objects
        // and making as many individual SetParent calls on a unit's first frame.
        int until=Math.Min(nextBone+24,prototypeBones.Length);
        while(nextBone<until)
        {
            int i=nextBone++;int parent=Rig.Parents[i];
            var node=prototypeBones[i]=new GameObject(Rig.Names[i]).transform;
            node.SetParent(parent<0?Prototype.transform:prototypeBones[parent],false);
        }
        if(nextBone==prototypeBones.Length)
        {
            var skin=Prototype.AddComponent<SkinnedMeshRenderer>();
            skin.bones=prototypeBones;skin.rootBone=Prototype.transform;
            prototypeBones=null;
        }
    }
    object pending;
    int stage;
    void Geometry(ArtStream.Part p)
    {
        // No per-vertex managed -> native property setters. Verify Unity's contiguous skin layout once.
        if(!skinOK)
        {
            var probe=new[]{new ArtStream.Skin(.4f,.3f,.2f,.1f,9,4,1,3)};
            var value=MemoryMarshal.Cast<ArtStream.Skin,BoneWeight>(probe)[0];
            if(value.weight0!=.4f||value.weight3!=.1f||value.boneIndex0!=9||value.boneIndex3!=3)
                throw new InvalidDataException("Unity skin layout");
            // Leave the first mesh for the next frame after the one-time interop probe.
            skinOK=true;pending=p;return;
        }
        var mesh=Meshes[p.Index];
        switch(stage++)
        {
            case 0:
                pending=p;
                mesh=Meshes[p.Index]=new Mesh{name=kind.Art+" "+p.Index,hideFlags=HideFlags.DontUnloadUnusedAsset};
                break;
            case 1:
                mesh.vertices=ArrayOf<Vector3>(p.Points);mesh.normals=ArrayOf<Vector3>(p.Normals);
                break;
            case 2:
                mesh.uv=ArrayOf<Vector2>(p.UVs);mesh.tangents=ArrayOf<Vector4>(p.Tangents);
                break;
            case 3:
                mesh.bindposes=Native<Matrix4x4>(inverse);
                mesh.boneWeights=Native<BoneWeight>(MemoryMarshal.Cast<ArtStream.Skin,BoneWeight>(p.Skin));
                break;
            case 4:
                mesh.subMeshCount=p.Faces.Length;
                for(int j=0;j<p.Faces.Length;j++)mesh.SetTriangles(Native<int>(p.Faces[j]),j,false,0);
                mesh.RecalculateBounds();mesh.UploadMeshData(true);
                pending=null;stage=0;
                break;
        }
    }
    void Texture(ArtStream.Map map)
    {
        var fmt=map.Layer switch{0=>TextureFormat.DXT1,1=>TextureFormat.DXT5,_=>TextureFormat.RGBA32};
        var tex=textures[map.Index,map.Layer]=new Texture2D(map.Width,map.Height,fmt,true,map.Layer!=0){
            name=$"{kind.Art}_{map.Index}_{map.Layer}",hideFlags=HideFlags.DontUnloadUnusedAsset,ignoreMipmapLimit=true,
            filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat,anisoLevel=4};
        var pin=GCHandle.Alloc(map.Data,GCHandleType.Pinned);
        try{tex.LoadRawTextureData(pin.AddrOfPinnedObject(),map.Data.Length);}
        finally{pin.Free();}
        // Split loading from uploading large maps so a driver stall cannot
        // coincide with allocating and filling the CPU copy.
        if(map.Data.Length>=1048576)pending=tex;
        else tex.Apply(false,true);
    }
    void MaterialFor(int j)
    {
        int i=Rig.Surfaces[j];var mat=Finish[j];
        if(mat==null)
        {
            var shader=Shader.Find("HDRP/Lit");
            if(shader==null||!shader.isSupported)throw new InvalidOperationException("Missing HDRP/Lit");
            mat=Finish[j]=new Material(shader){name="Khorne "+kind.Art+" "+j,hideFlags=HideFlags.DontUnloadUnusedAsset};
        }
        mat.SetTexture("_BaseColorMap",textures[i,0]);mat.SetTexture("_NormalMap",textures[i,1]);
        mat.SetTexture("_MaskMap",textures[i,2]);mat.SetFloat("_NormalScale",.80f);
        mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.83f);
        mat.SetFloat("_SmoothnessRemapMin",.06f);mat.SetFloat("_SmoothnessRemapMax",.86f);
        mat.SetColor("_BaseColor",new Color(1.18f,1.08f,1.04f,1));
        mat.SetColor("_EmissiveColor",Color.black);
        if(!HullSurface.Seal(mat,Rig.Cutouts[j]))throw new InvalidDataException("Invalid HDRP material "+mat.name);
        mat.DisableKeyword("_EMISSIVE_COLOR_MAP");
        mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
    }
    int refresh;
    bool PumpOne()
    {
        if(Failed)return false;
        if(Ready)
        {
            if(refresh>0){MaterialFor(--refresh);return true;}
            if(--check>0)return false;
            check=70;
            for(int i=0;i<Finish.Length;i++)
            {
                var mat=Finish[i];int n=Rig.Surfaces[i];
                if(Prototype==null||mat==null||textures[n,0]==null||textures[n,1]==null||textures[n,2]==null||Meshes[i%Meshes.Length]==null)
                {
                    if(++retries>1)throw new InvalidDataException("Art resources repeatedly unloaded");
                    Free();return true;
                }
                if(mat.renderQueue!=HullSurface.VehicleQueue||!mat.IsKeywordEnabled("_DISABLE_DECALS")||!mat.IsKeywordEnabled("_NORMALMAP"))
                    refresh=Finish.Length;
            }
            int q=QualitySettings.GetQualityLevel();
            if(q!=quality){quality=q;refresh=Finish.Length;}
            return false;
        }
        if(reader==null)
        {
            start=Watch.GetTimestamp();
            reader=new ArtStream(Folder,kind.Art,kind.Index);return true;
        }
        if(prototypeBones!=null)
        {
            BuildSkeleton();
            return true;
        }
        object data=pending;
        if(data==null&&!reader.Take(out data))return false;
        var at=Watch.GetTimestamp();
        switch(data)
        {
            case Exception ex:throw ex;
            case ArtStream.Icon pic:Portrait.Upload(kind,pic.Data);break;
            case ArtStream.Skeleton rig:LoadRig(rig);break;
            case ArtStream.Part mesh:Geometry(mesh);break;
            case ArtStream.Map m:Texture(m);break;
            case Texture2D tex:tex.Apply(false,true);pending=null;break;
            case ArtStream.Surface mat:MaterialFor(mat.Index);break;
            case ArtStream.Done:
                if(Rig==null||Prototype==null||Finish.Any(x=>x==null)||Meshes.Any(x=>x==null))throw new InvalidDataException("Incomplete rig");
                reader.Stop();reader=null;quality=QualitySettings.GetQualityLevel();check=70;Ready=true;
                Info($"Ready {kind.Art} joints={Rig.Names.Length} motions={Rig.Tracks.Length} meshes={Meshes.Length} materials={Finish.Length} queue={Finish[0].renderQueue} ms={(Watch.GetTimestamp()-start)*1000d/Watch.Frequency:F1}");
                break;
            default:throw new InvalidDataException("Unexpected data");
        }
        return true;
    }
    internal static bool Pump()
    {
        int frame=Time.frameCount;
        if(frame==uptime)return false;
        uptime=frame;
        for(int j=0;j<3;j++)
        {
            var kit=kits[cursor];cursor=(cursor+1)%3;
            try{if(kit.PumpOne())return true;}
            catch(Exception e)
            {
                kit.Free();kit.Failed=true;Msg.LogWarning(kit.kind.Art+" keeping native visuals: "+e.Message);
                return true;
            }
        }
        return false;
    }
    void Free()
    {
        ReadyBlades.Invalidate(kind);
        Ready=false;Generation++;reader?.Stop();reader=null;Rig=null;inverse=null;refresh=stage=0;pending=null;
        if(Prototype!=null)U.Destroy(Prototype);
        Prototype=null;prototypeBones=null;nextBone=0;
        foreach(var mesh in Meshes)if(mesh!=null)U.Destroy(mesh);
        foreach(var mat in Finish)if(mat!=null)U.Destroy(mat);
        foreach(var t in textures)if(t!=null)U.Destroy(t);
        Array.Clear(Meshes);Array.Clear(Finish);Array.Clear(textures);
    }
    internal static void Clear()
    {
        foreach(var g in kits){g.Free();g.Failed=false;g.retries=0;}
        cursor=0;uptime=-1;
    }
}
