using UnityEngine.Rendering;
namespace NurgleReserve;

internal sealed record Segment(int LookMask,int[] Bones,Mesh Mesh,Material Material);

// Only runs on the render thread. Keep the immutable tracks and shared GPU resources per type.
internal sealed class Materials:IDisposable {
    internal readonly List<Segment> Parts=new();
    internal readonly Sprite[] Cards=new Sprite[2];
    internal Animation Anim;
    readonly List<Texture2D> textures=new();
    readonly List<Material> finishes=new();
    readonly List<Mesh> meshes=new();
    Texture2D[,] maps;
    Material[,] variants;
    Matrix4x4[] inverse;
    internal bool Ready;
    internal bool Lost=>Ready&&(Parts.Count==0||textures.Any(t=>t==null)||finishes.Any(m=>m==null)||meshes.Any(m=>m==null)||Cards.Any(c=>c==null));

    internal void Accept(object item){
        switch(item){
            case Animation a:
                Anim=a;var rig=a.Rig;maps=new Texture2D[rig.Materials,3];variants=new Material[rig.Materials,2];
                inverse=new Matrix4x4[rig.Names.Length];
                for(int j=0;j<inverse.Length;j++){
                    var x=Matrix4x4.identity;
                    for(int i=0;i<12;i++)x[i/4,i%4]=rig.Inverse[j*12+i];
                    inverse[j]=x;
                }
                break;
            case Pixels t:Texture(t);break;
            case MeshBlock b:MeshPart(b);break;
            case Complete:
                if(Anim==null||Parts.Count!=Anim.Rig.Parts||Cards.Any(x=>x==null))throw new InvalidDataException("Incomplete GPU assembly");
                Ready=true;
                Info($"{Anim.Rig.Key} ready joints={inverse.Length} meshes={Parts.Count} textures={textures.Count} anims={Anim.Tracks.Count} queue={Parts[0].Material.renderQueue}");
                break;
            case Problem issue:throw new InvalidDataException(issue.Message);
            default:throw new InvalidDataException("Unknown model block");
        }
    }
    // Both decoders have already checked format, dimensions and exact byte
    // count. Unity copies the bytes synchronously within this call. Avoid
    // materializing a second multi-megabyte IL2CPP array for a single texture.
    internal static void UploadPixels(Texture2D tex,byte[] pixels){
        if(pixels.Length==0)throw new InvalidDataException("Empty texture");
        var handle=System.Runtime.InteropServices.GCHandle.Alloc(pixels,System.Runtime.InteropServices.GCHandleType.Pinned);
        try{tex.LoadRawTextureData(handle.AddrOfPinnedObject(),pixels.Length);}
        finally{handle.Free();}
        tex.Apply(false,true);
    }
    void Texture(Pixels item){
        var fmt=item.Channel switch {0=>TextureFormat.DXT1,1=>TextureFormat.DXT5,_=>TextureFormat.RGBA32};
        var tex=new Texture2D(item.Width,item.Height,fmt,item.Channel<3,item.Channel==1||item.Channel==2){
            name="NRV "+item.Name+" "+item.Channel,filterMode=FilterMode.Trilinear,
            anisoLevel=4,hideFlags=HideFlags.DontUnloadUnusedAsset
        };
        textures.Add(tex);
        if(item.Channel<3)tex.ignoreMipmapLimit=true;
        UploadPixels(tex,item.Data);
        if(item.Channel<3)maps[item.Index,item.Channel]=tex;
        else{
            var s=Sprite.Create(tex,new Rect(0,0,item.Width,item.Height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            s.hideFlags=HideFlags.DontUnloadUnusedAsset;s.name=tex.name;
            Cards[item.Channel-3]=s;
        }
    }
    Material Surface(int i,bool cutout){
        int a=cutout?1:0;
        if(variants[i,a]!=null)return variants[i,a];
        var shader=Shader.Find("HDRP/Lit");
        if(shader==null||!shader.isSupported)throw new InvalidOperationException("HDRP/Lit unavailable");
        var m=new Material(shader){name=maps[i,0].name+" finish",hideFlags=HideFlags.DontUnloadUnusedAsset};
        finishes.Add(m);
        m.SetTexture("_BaseColorMap",maps[i,0]);m.SetTexture("_NormalMap",maps[i,1]);m.SetTexture("_MaskMap",maps[i,2]);
        m.SetFloat("_NormalScale",.87f);m.SetFloat("_MetallicRemapMin",0);m.SetFloat("_MetallicRemapMax",.86f);
        m.SetFloat("_SmoothnessRemapMin",.095f);m.SetFloat("_SmoothnessRemapMax",.88f);
        m.SetColor("_BaseColor",new Color(1.08f,1.14f,1.03f,1));
        if(!HullSurface.Seal(m,cutout))throw new InvalidDataException("HDRP validation failed");
        m.EnableKeyword("_MASKMAP");m.EnableKeyword("_NORMALMAP");m.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
        return variants[i,a]=m;
    }
    void MeshPart(MeshBlock b){
        int vertices=b.Vertices.Length/12;var a=b.Vertices;var bytes=b.Skin;
        var v=new Vector3[vertices];var n=new Vector3[vertices];var uv=new Vector2[vertices];var tangents=new Vector4[vertices];var weights=new BoneWeight[vertices];
        for(int i=0;i<vertices;i++){
            int o=i*12,k=i*8;
            v[i]=new(a[o],a[o+1],a[o+2]);n[i]=new(a[o+3],a[o+4],a[o+5]);uv[i]=new(a[o+6],a[o+7]);
            tangents[i]=new(a[o+8],a[o+9],a[o+10],a[o+11]);
            weights[i]=new BoneWeight{boneIndex0=bytes[k],boneIndex1=bytes[k+1],boneIndex2=bytes[k+2],boneIndex3=bytes[k+3],
                weight0=bytes[k+4]/255f,weight1=bytes[k+5]/255f,weight2=bytes[k+6]/255f,weight3=bytes[k+7]/255f};
        }
        var m=new Mesh{name="NRV "+b.Name,hideFlags=HideFlags.DontUnloadUnusedAsset};
        meshes.Add(m);
        m.vertices=v;m.normals=n;m.tangents=tangents;m.uv=uv;
        m.triangles=Array.ConvertAll(b.Indices,x=>(int)x);
        m.bindposes=Array.ConvertAll(b.Palette,x=>inverse[x]);m.boneWeights=weights;
        m.RecalculateBounds();m.UploadMeshData(true);
        Parts.Add(new(b.Looks,b.Palette,m,Surface(b.Material,b.Cutout)));
    }
    public void Dispose(){
        Ready=false;
        foreach(var m in meshes)if(m!=null)U.Destroy(m);
        foreach(var m in finishes)if(m!=null)U.Destroy(m);
        foreach(var t in textures)if(t!=null)U.Destroy(t);
        foreach(var c in Cards)if(c!=null)U.Destroy(c);
        meshes.Clear();finishes.Clear();textures.Clear();Parts.Clear();Array.Clear(Cards);Anim=null;maps=null;variants=null;inverse=null;
    }
}
