using UnityEngine;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnitStreaming;
namespace UnitFoundry;

internal static class Armour
{
    static ArtSet art;
    static GraphicsProfile.Options quality;
    static int probe;
    internal static Mesh Bolt,Ring;
    static Texture2D atlas;
    static int hullPhase;
    internal static Material Charge,Brass;
    internal static readonly Mesh[] Parts=new Mesh[8];
    internal static readonly Material[] Paint=new Material[7];
    internal static bool Shadows=>quality.Shadows;
    internal static ArtSet Art=>art??=Start();
    static ArtSet Start()
    {
        quality=GraphicsProfile.Read();probe=Time.frameCount+90;
        var data=new MorkData(quality.Texture);
        return new ArtSet("UnitFoundry",Plugin.Folder,s=>Plugin.Msg.LogInfo(s),s=>Plugin.Msg.LogWarning(s),
            9,22,data.Decode,Install,Release,HullSurface.Seal,CheckModels);
    }
    static void CheckModels()
    {
        // Upload.Model accounts for seven attachments and two ordinary props.
        // Upload.Keep also owns the one separately staged skinned hull.
        if(hullPhase!=5||Parts.Any(x=>x==null)||Paint.Any(x=>x==null)||atlas==null||
           Bolt==null||Ring==null)throw new InvalidDataException("Incomplete Mork assembly");
    }
    internal static bool Reload()
    {
        if(Art.Purged())return true;
        if(!Art.Ready || Time.frameCount<probe)return false;
        probe=Time.frameCount+90;
        return GraphicsProfile.Read()!=quality;
    }
    static void OpenHull()
    {
        if(hullPhase!=0||
            Marshal.SizeOf<Vector3>()!=12||Marshal.SizeOf<Vector2>()!=8||Marshal.SizeOf<BoneWeight>()!=32||
            Marshal.OffsetOf<BoneWeight>("m_BoneIndex0").ToInt32()!=16||
            Marshal.OffsetOf<BoneWeight>("m_Weight0").ToInt32()!=0)
            throw new InvalidDataException("Unexpected chassis layout");
        Parts[0]=Art.GPU.Keep(new Mesh(){name=MorkData.Parts[0]});
        hullPhase=-1;
    }
    static void Positions(Geometry g)
    {
        if(hullPhase!=-1||g.Positions.Length>65535||g.Faces.Length!=1||g.Skin==null)
            throw new InvalidDataException("Unexpected chassis vertices");
        Parts[0].vertices=MemoryMarshal.Cast<System.Numerics.Vector3,Vector3>(g.Positions.AsSpan()).ToArray();
        hullPhase=1;
    }
    static void Attributes(Geometry g)
    {
        var mesh=Parts[0];
        mesh.normals=MemoryMarshal.Cast<System.Numerics.Vector3,Vector3>(g.Normals.AsSpan()).ToArray();
        mesh.uv=MemoryMarshal.Cast<System.Numerics.Vector2,Vector2>(g.UV.AsSpan()).ToArray();
        hullPhase=2;
    }
    static void Weights(Geometry g)
    {
        var mesh=Parts[0];
        mesh.bindposes=Motion.Inverse;
        mesh.boneWeights=MemoryMarshal.Cast<byte,BoneWeight>(g.Skin.AsSpan()).ToArray();
        hullPhase=3;
    }
    static void Faces(Geometry g)
    {
        var mesh=Parts[0];
        mesh.subMeshCount=1;
        mesh.SetTriangles((Il2CppStructArray<int>)g.Faces[0],0,false,0);
        mesh.RecalculateBounds();
        hullPhase=4;
    }
    static void FinishHull()
    {
        var mesh=Parts[0];
        mesh.RecalculateTangents();mesh.UploadMeshData(true);
        hullPhase=5;
    }
    static void Surface(Material mat)
    {
        mat.SetColor("_BaseColor",Color.white);
        mat.SetFloat("_NormalScale",.83f);
        mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.88f);
        mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",.93f);
        mat.SetColor("_EmissiveColor",Color.black);
    }
    static void Install(object item)
    {
        switch(item)
        {
            case Gear pin:Ring=Art.GPU.Model(pin.Mesh);break;
            case Gear.Paint:
                Brass=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Mork salvage"});
                Brass.SetColor("_BaseColor",new Color(1,.64f,.024f));
                Brass.SetColor("_EmissiveColor",new Color(2.7f,1.34f,.01f));
                Art.Seal(Brass,false);
                break;
            case Plasma p:Bolt=Art.GPU.Model(p.Mesh);break;
            case Plasma.Paint:
                Charge=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Mega Blast plasma"});
                Charge.SetColor("_BaseColor",new Color(1,.46f,.04f));
                Charge.SetColor("_EmissiveColor",new Color(14.7f,4.3f,.38f));
                Art.Seal(Charge,false);
                break;
            case Skeleton s: Motion.Load(s);break;
            case MorkData.HullStart:OpenHull();break;
            case Geometry hull when hull.Index==0:Positions(hull);break;
            case MorkData.HullNormals n when hullPhase==1:Attributes(n.Data);break;
            case MorkData.HullWeights w when hullPhase==2:Weights(w.Data);break;
            case MorkData.HullIndices f when hullPhase==3:Faces(f.Data);break;
            case MorkData.HullReady when hullPhase==4:FinishHull();break;
            case Geometry g:Parts[g.Index]=Art.GPU.Model(g,Motion.Inverse);break;
            case MorkData.FirstMaterial:
                Paint[0]=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Wazmakka 0"});break;
            case MorkData.FirstSurface:Surface(Paint[0]);break;
            case MorkData.FirstSeal:Art.Seal(Paint[0]);break;
            case MorkData.FxMaterial:WazEffects.Prepare(atlas);break;
            case MorkData.FxReady:WazEffects.Attach(atlas);break;
            case Raster sheet when sheet.Index==7:
                atlas=Art.GPU.Image(sheet,"Wazmakka FXD3",1);
                break;
            case Raster t:
                int i=t.Index;
                if(t.Layer==0&&i>0)Paint[i]=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Wazmakka "+i});
                var mat=Paint[i];Art.Paint(mat,t,mat.name);
                if(i>0&&t.Layer==2){Surface(mat);Art.Seal(mat);}
                break;
            default:throw new InvalidDataException("Unknown Wazmakka data");
        }
    }
    static void Release(){WazEffects.Release();atlas=null;hullPhase=0;Charge=Brass=null;Bolt=Ring=null;Motion.Clear();Array.Clear(Parts);Array.Clear(Paint);}
    internal static void Free(){art?.Free();art=null;}
}
