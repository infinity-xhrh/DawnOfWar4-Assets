using System.Runtime.InteropServices;
using Stopwatch=System.Diagnostics.Stopwatch;
#if PALADIN
namespace ImperialPaladin;
#else
namespace Solaria;
#endif

// Motion and render data keep the exact B1 layout. Struct layout is checked
// before any bulk copy from the little-endian worker output.
static class Motion {
    internal const int Count=KnightStream.Joints;
    internal static string[] Names;internal static int[] Parent;internal static Vector3[] Bind;
    internal static readonly Matrix4x4[] Inverse=new Matrix4x4[Count];
    [StructLayout(LayoutKind.Sequential,Pack=4)]
    internal readonly struct Pose {
        internal readonly Vector3 Point;
        internal readonly Quaternion Turn;
        internal Pose(Vector3 p,Quaternion t){Point=p;Turn=t;}
        internal Pose Mix(Pose b,float t)=>new(Vector3.LerpUnclamped(Point,b.Point,t),Quaternion.SlerpUnclamped(Turn,b.Turn,t));
    }
    static readonly Pose[][] clips=new Pose[KnightStream.Tracks][];
#if PALADIN
    const int Offset=3;
#else
    const int Offset=0;
#endif
    internal static void Load(KnightStream.Rig rig){
        if(Marshal.SizeOf<Pose>()!=28||Marshal.SizeOf<Vector3>()!=12||Marshal.SizeOf<Vector2>()!=8||
           Marshal.SizeOf<BoneWeight>()!=32||Marshal.OffsetOf<BoneWeight>("m_BoneIndex0").ToInt32()!=16||
           Marshal.OffsetOf<BoneWeight>("m_Weight0").ToInt32()!=0)throw new InvalidDataException("Unexpected interop layout");
        Names=rig.Names;Parent=rig.Parent;
        Bind=MemoryMarshal.Cast<float,Vector3>(rig.Bind).ToArray();
        for(int i=0;i<Count;i++)Inverse[i]=Matrix4x4.Translate(-Bind[i]);
        for(int i=0;i<clips.Length;i++)clips[i]=MemoryMarshal.Cast<byte,Pose>(rig.Clips[i]).ToArray();
    }
    internal static void Clear(){Array.Clear(clips);Names=null;Bind=null;Parent=null;}
    internal static float Duration(int track)=>(clips[track-Offset].Length/Count-1)/30f;
    internal readonly struct Sample {
        readonly Pose[] clip;
        readonly int offset;
        readonly float t;
        internal Sample(int track,float phase){
            clip=clips[track-Offset];
            int n=clip.Length/Count-1;
            float at=Mathf.Clamp01(phase)*n;
            int k=Math.Min((int)at,n-1);
            offset=k*Count;t=at-k;
        }
        internal Pose Joint(int j)=>clip[offset+j].Mix(clip[offset+j+Count],t);
    }
}

static class Garage {
#if PALADIN
    internal static readonly string[] Names={"Carapace","Battle cannon","Reaper chainsword"};
    const int Parity=0;
#else
    internal static readonly string[] Names={"Solaria Armour","Heraldry","Avenger L","Avenger R","Ironstorm"};
    internal static readonly Material[] Hot=new Material[5];
    const int Parity=1;
#endif
    internal static readonly Mesh[] Parts=new Mesh[KnightStream.Pieces];
    internal static readonly Material[] Finish=new Material[KnightStream.Pieces];
    static readonly List<Texture2D> maps=new();
    static KnightStream stream;
    static Shader shader;
    static int frame=-1,quality;
    static bool ready,failed;
    static double peak;
    static int steps;
    static readonly string[] Channels={"_BaseColorMap","_MaskMap","_NormalMap"};
    static void Keywords(Material mat){
        mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
    }
    internal static void RefreshQuality(){
        if(!ready)return;
        int current=QualitySettings.GetQualityLevel();
        foreach(var mat in Finish){
            if(mat==null)continue;
            if(current==quality&&mat.renderQueue==HullSurface.VehicleQueue&&mat.IsKeywordEnabled("_DISABLE_DECALS"))continue;
            if(HullSurface.Seal(mat))Keywords(mat);
        }
#if !PALADIN
        if(current!=quality)foreach(var mat in Hot)if(mat!=null&&HullSurface.Seal(mat)){Keywords(mat);mat.EnableKeyword("_EMISSIVE_COLOR_MAP");}
#endif
        quality=current;
    }
    static void MeshStep(KnightStream.Part p){
        var mesh=Parts[p.Index]=new Mesh();
        mesh.name=KnightStream.Stem+" "+Names[p.Index];
        mesh.vertices=MemoryMarshal.Cast<float,Vector3>(p.Pos).ToArray();
        mesh.normals=MemoryMarshal.Cast<float,Vector3>(p.Norm).ToArray();
        mesh.uv=MemoryMarshal.Cast<float,Vector2>(p.UV).ToArray();
        mesh.triangles=p.Tri;
        mesh.bindposes=Motion.Inverse;
        mesh.boneWeights=MemoryMarshal.Cast<byte,BoneWeight>(p.Skin).ToArray();
        mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
    }
    static void ImageStep(KnightStream.Map m){
        int i=m.Index;
        if(m.Layer==0)Finish[i]=new Material(shader){name=KnightStream.Stem+" "+Names[i]};
        var mat=Finish[i];
        var tex=new Texture2D(m.Edge,m.Edge,TextureFormat.RGBA32,true,m.Layer!=0);
        maps.Add(tex);
        tex.name=Names[i]+Channels[m.Layer];tex.ignoreMipmapLimit=true;
        tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=2;
        // The native call copies the pixels synchronously. Never keep the
        // pointer across Apply, a frame, a cancellation or scene transition.
        var pin=GCHandle.Alloc(m.Pixels,GCHandleType.Pinned);
        try {tex.LoadRawTextureData(pin.AddrOfPinnedObject(),m.Pixels.Length);}
        finally {pin.Free();}
        tex.Apply(true,true);
        mat.SetTexture(Channels[m.Layer],tex);
        if(m.Layer!=2)return;
        mat.SetFloat("_NormalScale",.8f);
        mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.92f);
        mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
        mat.SetColor("_BaseColor",Color.white);
        if(!HullSurface.Seal(mat))throw new InvalidDataException("HDRP queue");
        Keywords(mat);
#if !PALADIN
        var glow=Hot[i]=new Material(mat){name="Overheated "+Names[i]};
        glow.SetTexture("_EmissiveColorMap",glow.GetTexture("_BaseColorMap"));
        glow.SetColor("_EmissiveColor",i is 2 or 3?new Color(.74f,.11f,.009f,1):new Color(.19f,.022f,.003f,1));
        if(glow.HasProperty("_EmissiveExposureWeight"))glow.SetFloat("_EmissiveExposureWeight",0);
        if(!HullSurface.Seal(glow))throw new InvalidDataException("Overheat queue");
        glow.EnableKeyword("_EMISSIVE_COLOR_MAP");
#endif
    }
    internal static bool Failed=>failed;
    internal static bool Purged=>ready&&(Parts[0]==null||Finish[0]==null||maps.Count==0||maps[0]==null);
    internal static bool Pump(){
        if(ready)return true;
        if(failed)return false;
        int now=Time.frameCount;
        if(now==frame||((now&1)!=Parity&&now-frame<4))return false;
        try{
            if(stream==null){
                frame=now;
                shader=Shader.Find("HDRP/Lit");
                if(shader==null||!shader.isSupported)throw new InvalidOperationException("Missing HDRP/Lit");
                stream=new KnightStream(Folder);
                return false;
            }
            if(!stream.Take(out var part))return false; // Never wait on I/O.
            frame=now;
            long at=Stopwatch.GetTimestamp();
            switch(part){
                case Exception e:throw new InvalidDataException("Knight reader",e);
                case KnightStream.Rig rig:Motion.Load(rig);break;
                case KnightStream.Part mesh:MeshStep(mesh);break;
                case KnightStream.Map map:ImageStep(map);break;
                case KnightStream.Done:
                    if(maps.Count!=Finish.Length*3||Parts.Any(x=>x==null)||Finish.Any(x=>x==null))
                        throw new InvalidDataException("Incomplete knight assets");
                    quality=QualitySettings.GetQualityLevel();ready=true;stream=null;
                    Info($"Knight art ready, steps={steps} peakUploadMs={peak:0.00}");return true;
                default:throw new InvalidDataException("Knight stream state");
            }
            steps++;peak=Math.Max(peak,(Stopwatch.GetTimestamp()-at)*1000.0/Stopwatch.Frequency);
        }catch(Exception ex){
            Free();failed=true;
            Msg.LogError("Knight graphics unavailable. Using stock puppet for this match. "+ex);
        }
        return false;
    }
    internal static void Free(){
        stream?.Stop();stream=null;shader=null;ready=failed=false;frame=-1;steps=0;peak=0;
        Motion.Clear();
        foreach(var p in Parts)if(p!=null)U.Destroy(p);
#if !PALADIN
        foreach(var p in Hot)if(p!=null)U.Destroy(p);
        Array.Clear(Hot);
#endif
        foreach(var p in Finish)if(p!=null)U.Destroy(p);
        foreach(var p in maps)if(p!=null)U.Destroy(p);
        Array.Clear(Parts);Array.Clear(Finish);maps.Clear();
    }
}
