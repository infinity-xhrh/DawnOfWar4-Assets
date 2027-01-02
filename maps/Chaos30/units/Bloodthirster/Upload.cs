using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UObj=UnityEngine.Object;
namespace UnitStreaming;

// Main thread only. Keep track of allocations from the moment they are created.
// Partially built packages are never visible to an actor.
internal sealed class Upload
{
    readonly List<UObj> owned=new();
    readonly List<Material> materials=new();
    Shader shader;
    int quality = -1;
    internal int Maps { get; private set; }
    internal int Meshes { get; private set; }
    internal bool Valid => owned.Count!=0 && owned.All(x=>x!=null);
    internal Shader Lit
    {
        get {
            if(shader==null)
            {
                shader=Shader.Find("HDRP/Lit");
                if(shader==null || !shader.isSupported)throw new InvalidOperationException("Missing HDRP/Lit");
            }
            return shader;
        }
    }

    internal T Keep<T>(T obj) where T:UObj
    {
        owned.Add(obj);
        if(obj is Material mat)materials.Add(mat);
        // The first part can stand alone for several frames during scene streaming.
        obj.hideFlags=HideFlags.DontUnloadUnusedAsset;
        return obj;
    }

    internal void Finish(int meshes,int maps)
    {
        if(!Valid || Meshes!=meshes || Maps!=maps)throw new InvalidDataException("Incomplete unit resources");
        quality=QualitySettings.GetQualityLevel();
    }

    internal void RefreshQuality(Func<Material,bool> seal)
    {
        int level=QualitySettings.GetQualityLevel();
        foreach(var mat in materials)
        {
            if(level==quality && mat.renderQueue==2225 && mat.IsKeywordEnabled("_DISABLE_DECALS"))continue;
            if(!seal(mat))throw new InvalidDataException("Surface validation failed");
            if(mat.GetTexture("_MaskMap")!=null)mat.EnableKeyword("_MASKMAP");
            if(mat.GetTexture("_NormalMap")!=null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
            }
            if(mat.GetTexture("_EmissiveColorMap")!=null)mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
        }
        quality=level;
    }

    internal static Vector3 Point(System.Numerics.Vector3 v)=>new(v.X,v.Y,v.Z);
    internal static Matrix4x4[] Bind(System.Numerics.Matrix4x4[] values)
    {
        if(Marshal.SizeOf<Matrix4x4>()!=64)throw new InvalidDataException("Matrix layout");
        // System.Numerics has row vectors and Unity stores the transposed matrix
        // column-major. The 16 floats are in exactly the same memory order.
        return MemoryMarshal.Cast<System.Numerics.Matrix4x4,Matrix4x4>(values.AsSpan()).ToArray();
    }

    internal Mesh Model(Geometry data,Matrix4x4[] inverse=null)
    {
        if(Marshal.SizeOf<Vector3>()!=12 || Marshal.SizeOf<Vector2>()!=8 ||
           (data.Skin!=null && (inverse==null || Marshal.SizeOf<BoneWeight>()!=32 ||
            Marshal.OffsetOf<BoneWeight>("m_BoneIndex0").ToInt32()!=16 ||
            Marshal.OffsetOf<BoneWeight>("m_Weight0").ToInt32()!=0)))
            throw new InvalidDataException("Unexpected Unity interop layout");
        var mesh=Keep(new Mesh());
        mesh.name=data.Name;
        if(data.Positions.Length>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices=MemoryMarshal.Cast<System.Numerics.Vector3,Vector3>(data.Positions.AsSpan()).ToArray();
        mesh.normals=MemoryMarshal.Cast<System.Numerics.Vector3,Vector3>(data.Normals.AsSpan()).ToArray();
        mesh.uv=MemoryMarshal.Cast<System.Numerics.Vector2,Vector2>(data.UV.AsSpan()).ToArray();
        if(data.Skin!=null)
        {
            mesh.bindposes=inverse;
            mesh.boneWeights=MemoryMarshal.Cast<byte,BoneWeight>(data.Skin.AsSpan()).ToArray();
        }
        int groups=data.Faces.Length;
        if(groups==2 && data.Faces[1]==null)groups=1;
        mesh.subMeshCount=groups;
        for(int i=0;i<groups;i++)mesh.SetTriangles((Il2CppStructArray<int>)data.Faces[i],i,false,0);
        mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
        Meshes++;
        return mesh;
    }

    internal Action Deferred { get; private set; }
    internal Texture2D Image(Raster map,string name,int aniso=2)
    {
        var format=map.Kind switch {
            Pixels.BC1=>TextureFormat.DXT1, Pixels.BC3=>TextureFormat.DXT5,
            Pixels.R8=>TextureFormat.R8, _=>TextureFormat.RGBA32 };
        bool linear=map.Kind is Pixels.Linear or Pixels.R8 or Pixels.BC3;
        if(map.Bytes.Length!=Source.TextureBytes(map.Width,map.Height,map.Kind,map.Mips))
            throw new InvalidDataException("Pixel size");
        if(Deferred!=null)throw new InvalidOperationException("More than one map in a packet");
        var tex=Keep(new Texture2D(map.Width,map.Height,format,map.Mips,linear,true));
        tex.name=name;
        if(map.Mips){tex.ignoreMipmapLimit=true;tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=aniso;}
        // Unity copies immediately. Never hold a pointer across Apply or scene teardown.
        var pin=GCHandle.Alloc(map.Bytes,GCHandleType.Pinned);
        try { tex.LoadRawTextureData(pin.AddrOfPinnedObject(),map.Bytes.Length); }
        finally { pin.Free(); }
        bool generate=map.Mips && format is TextureFormat.RGBA32 or TextureFormat.R8;
        // Give large texture uploads their own frame. The next packet (including
        // completion) cannot be taken until Apply succeeds. No pinned data is retained.
        if(map.Bytes.Length>=4*1024*1024)Deferred=()=>{tex.Apply(generate,true);Deferred=null;};
        else tex.Apply(generate,true);
        Maps++;
        return tex;
    }

    internal void Clear()
    {
        Deferred=null;
        for(int i=owned.Count-1;i>=0;i--)if(owned[i]!=null)UObj.Destroy(owned[i]);
        owned.Clear();materials.Clear();shader=null;Maps=Meshes=0;quality=-1;
    }
}
