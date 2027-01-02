using UnityEngine;
namespace UnitStreaming;

internal sealed class ArtSet
{
    static readonly string[] Channels={"_BaseColorMap","_MaskMap","_NormalMap","_EmissiveColorMap"};
    internal readonly Upload GPU=new();
    internal readonly ArtLoad Load;
    readonly Action clear;
    readonly Func<Material,bool> seal;
    readonly Action<object> install;
    readonly Action finish;
    readonly string folder;
    readonly int maps,meshes;
    readonly Action<Source> decode;

    internal ArtSet(string id, string path, Action<string> info, Action<string> warn,
                    int meshCount, int mapCount, Action<Source> read, Action<object> accept,
                    Action cleanup, Func<Material,bool> validate, Action done=null)
    {
        Load=new ArtLoad(id,info,warn);
        folder=path;meshes=meshCount;maps=mapCount;
        decode=read;install=accept;clear=cleanup;seal=validate;finish=done;
    }

    internal bool Ready=>Load.Ready;
    internal bool Failed=>Load.Failed;
    internal bool TryBind()=>Load.TryBind(Time.frameCount);
    internal T Bind<T>(Func<T> create)=>Load.Bind(Time.frameCount,create);
    internal void Paint(Material mat,Raster r,string name,int aniso=2) =>
        mat.SetTexture(Channels[r.Layer],GPU.Image(r,name+Channels[r.Layer],aniso));
    internal void Seal(Material mat,bool normal=true,bool emissive=false)
    {
        if(!seal(mat))throw new InvalidDataException("HDRP surface "+mat.name);
        if(normal)
        {
            mat.EnableKeyword("_MASKMAP");mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
        }
        if(emissive)mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
    }
    internal bool Pump(bool early=false)
    {
        if(!early)LoadingFrames.Interpolated=true;
        if(Ready)return true;
        if(Failed)return false;
        return Load.Pump(Time.frameCount,folder,decode,install,Finish,Release,GPU.Deferred);
    }
    void Finish()
    {
        GPU.Finish(meshes,maps);
        finish?.Invoke();
    }
    // Caller disposes actors before releasing their shared resources.
    internal bool Purged()
    {
        if(!Load.Check(Time.frameCount))return false;
        if(!GPU.Valid)return true;
        GPU.RefreshQuality(seal);
        return false;
    }
    void Release()
    {
        try{clear();}finally{GPU.Clear();}
    }
    internal void Free()
    {
        Load.Reset();
        Release();
    }
}
