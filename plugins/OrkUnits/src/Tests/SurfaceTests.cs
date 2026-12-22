using UnityEngine;
internal static class SurfaceTests
{
    public static void CheckBoth()
    {
        Verify(nameof(UnitFoundry),UnitFoundry.HullSurface.VehicleLayers,UnitFoundry.HullSurface.Seal);
        Verify(nameof(MekGunz),MekGunz.HullSurface.VehicleLayers,MekGunz.HullSurface.Seal);
    }
    static void Verify(string unit,Func<uint,uint> layers,Func<Material,bool> seal) {
        const uint ground=(1u<<6)|(1u<<10)|(1u<<11);
        for(uint lo=0;lo<65536;lo++){
            var bits=lo|0x84210000u;
            if(layers(bits)!=((bits|128u)&~ground))throw new Exception(unit+" layers");
        }
        foreach(var start in new[]{-1,2000,2225,3000}){
            var mat=new Material {renderQueue=start};
            for(int i=1;i<=2;i++){
                if(!seal(mat)||mat.renderQueue!=2225 || mat.calls!=i || mat.scalars["_SurfaceType"]!=0 ||
                   mat.scalars["_ZWrite"]!=1 || mat.scalars["_SupportDecals"]!=0 || !mat.keywords["_DISABLE_DECALS"] ||
                   mat.keywords["_SURFACE_TYPE_TRANSPARENT"] || mat.passes["TransparentDepthPrepass"] ||
                   !mat.passes["DepthOnly"] || !mat.passes["MotionVectors"] || !mat.passes["GBuffer"])
                   throw new Exception(unit+" bad depth, visibility or queue");
            }
        }
        var blocked=new Material {locked=true};
        try{seal(blocked);throw new Exception(unit+" ignored queue write failure");}
        catch(InvalidOperationException ex)when(ex.Message.StartsWith("Vehicle render queue")){}
        Console.WriteLine("PASS "+unit+" 65536 masks, 8 material loads and queue write failure");
    }
}
internal class TestLog {public void LogInfo(string msg){}}
namespace UnitFoundry {internal static class Plugin {public static TestLog Msg=new();}}
namespace MekGunz {internal static class Plugin {public static TestLog Msg=new();}}
namespace UnityEngine {
    internal sealed class Material {
        internal int current, calls;
        internal bool locked;
        internal string name=>"mock";
        internal int renderQueue{get=>current;set{if(!locked)current=value;}}
        internal Dictionary<string,float> scalars=new();
        internal Dictionary<string,bool> keywords=new(),passes=new();
        internal bool HasFloat(string k)=>true;
        internal void SetFloat(string k,float v)=>scalars[k]=v;
        internal void SetOverrideTag(string k,string v){
            if(k!="RenderType"||v!="Opaque")throw new Exception(k);
        }
        internal void DisableKeyword(string k)=>keywords[k]=false;
        internal void EnableKeyword(string k)=>keywords[k]=true;
        internal void SetShaderPassEnabled(string k,bool v)=>passes[k]=v;
    }
}
namespace UnityEngine.Rendering.HighDefinition {
    internal static class HDMaterial {
        internal static bool ValidateMaterial(Material m) {
            // Force a queue reset to catch assignments placed before HDRP validation.
            m.current=2000;
            m.calls++;
            return m.scalars["_ZWrite"]==1 && m.scalars["_SurfaceType"]==0;
        }
    }
}