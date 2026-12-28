using System.IO.Compression;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace Kommandos;

// Presentation-only resources. Never read by the simulation or setup hooks.
internal static class Garage
{
    internal static Mesh Mesh;
    internal static readonly Material[] Finish=new Material[3];
    static readonly List<Texture2D> maps=new();
    internal static RelicRig Rig;
    internal static Vector3 Muzzle;
    internal static int Revision {get;private set;}
    internal static bool Valid=>Mesh!=null&&Rig!=null&&Finish[0]!=null&&Finish[1]!=null&&Finish[2]!=null&&
        maps.Count==9&&maps[0]!=null&&maps[3]!=null&&maps[6]!=null;

    static Texture2D Read(BinaryReader r,int size,bool linear,string name)
    {
        var raw=r.ReadBytes(size*size*4);
        if(raw.Length!=size*size*4)throw new EndOfStreamException(name);
        int length=0;
        for(int n=size;n>0;n>>=1)length+=4*n*n;
        Array.Resize(ref raw,length);
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,linear){
            name=name,ignoreMipmapLimit=true,filterMode=FilterMode.Trilinear,anisoLevel=4};
        maps.Add(tex);
        tex.LoadRawTextureData(raw);tex.Apply(true,true);
        return tex;
    }

    internal static void Load()
    {
        if(Valid)return;
        Free();
        var shader=Shader.Find("HDRP/Lit");
        if(shader==null||!shader.isSupported)throw new InvalidOperationException("HDRP/Lit unavailable");
        Rig=RelicRig.Load(Folder);
        var source=new RelicMesh(Folder,Rig);
        Muzzle=new(source.Muzzle.X,source.Muzzle.Y,source.Muzzle.Z);
        int n=source.Parts.Sum(p=>p.Points.Length);
        var pos=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];var skin=new BoneWeight[n];
        var inverse=new Matrix4x4[RelicRig.Count];
        for(int i=0;i<inverse.Length;i++)
        {
            var m=source.Inverse[i];
            inverse[i]=new Matrix4x4(new(m.M11,m.M12,m.M13,0),new(m.M21,m.M22,m.M23,0),
                                      new(m.M31,m.M32,m.M33,0),new(m.M41,m.M42,m.M43,1));
        }
        int vertex=0;
        foreach(var part in source.Parts)
        {
            foreach(var v in part.Points)
            {
                pos[vertex]=new(v.Position.X,v.Position.Y,v.Position.Z);
                normals[vertex]=new(v.Normal.X,v.Normal.Y,v.Normal.Z);
                uv[vertex]=new(v.UV.X,v.UV.Y);
                skin[vertex++]=new BoneWeight{
                    boneIndex0=v.A,boneIndex1=v.B,boneIndex2=v.C,boneIndex3=v.D,
                    weight0=v.Wa/255f,weight1=v.Wb/255f,weight2=v.Wc/255f,weight3=v.Wd/255f};
            }
        }
        Mesh=new Mesh{name="Kommando | nob + mine + Speshul Shoota",vertices=pos,normals=normals,uv=uv,
            bindposes=inverse,boneWeights=skin,subMeshCount=3};
        int offset=0;
        for(int i=0;i<3;i++)
        {
            var part=source.Parts[i];
            var indices=part.Faces;
            for(int k=0;k<indices.Length;k++)indices[k]+=offset;
            Mesh.SetTriangles((Il2CppStructArray<int>)indices,i,false,0);
            offset+=part.Points.Length;
        }
        Mesh.RecalculateBounds();Mesh.RecalculateTangents();Mesh.UploadMeshData(true);

        using var reader=new BinaryReader(new GZipStream(File.OpenRead(Path.Combine(Folder,"Kommando.tex")),CompressionMode.Decompress));
        if(reader.ReadInt32()!=0x3158544b)throw new InvalidDataException("Kommando texture header");
        for(int i=0;i<3;i++)
        {
            int size=reader.ReadInt32();
            if(size!=(i==0?1024:i==1?256:512))throw new InvalidDataException("Kommando texture size");
            string part=source.Parts[i].Name;
            var mat=Finish[i]=new Material(shader){name="Kommando | "+part};
            mat.SetTexture("_BaseColorMap",Read(reader,size,false,part+" diffuse"));
            mat.SetTexture("_MaskMap",Read(reader,size,true,part+" metal"));
            mat.SetTexture("_NormalMap",Read(reader,size,true,part+" normal"));
            mat.SetFloat("_NormalScale",.70f);
            mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.86f);
            mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
            mat.SetColor("_BaseColor",Color.white);
            if(!HullSurface.Seal(mat))throw new InvalidDataException("HDRP material "+part);
            mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
        }
        Revision++;
        Info($"Loaded original RGM + RHKA | {n} vertices, {source.Parts.Sum(p=>p.Faces.Length)/3} triangles, {Rig.Names.Length} bones, {Rig.Tracks.Count} clips | queue={Finish[0].renderQueue}/{Finish[1].renderQueue}/{Finish[2].renderQueue}");
    }

    internal static void Free()
    {
        if(Mesh!=null)U.Destroy(Mesh);
        Mesh=null;Rig=null;
        for(int i=0;i<Finish.Length;i++){if(Finish[i]!=null)U.Destroy(Finish[i]);Finish[i]=null;}
        foreach(var map in maps)if(map!=null)U.Destroy(map);
        maps.Clear();
    }
}
