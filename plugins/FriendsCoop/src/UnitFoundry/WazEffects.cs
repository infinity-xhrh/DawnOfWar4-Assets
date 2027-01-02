using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
namespace UnitFoundry;

// One transient batch for every visible Mork, irrespective of squad count. Only
// the display reads this buffer. It never calls back into the combat engine.
internal static class WazEffects
{
    const int MaxQuads=192;
    static GameObject holder;
    static Material glow;
    static Mesh mesh;
    static MeshRenderer renderer;
    static Il2CppStructArray<V> points;
    static Il2CppStructArray<P> uv;
    static V right,up,eye;
    static int count,previous,limit;
    static bool broken,glowValid;
    static void Disable(Exception e)
    {
        if(!broken)Plugin.Msg.LogWarning("Wazmakka particles disabled: "+e.Message);
        broken=true;
        if(renderer!=null)renderer.enabled=false;
    }
    internal static void Release()
    {
        if(holder!=null)U.Destroy(holder);
        if(mesh!=null)U.Destroy(mesh);
        if(glow!=null)U.Destroy(glow);
        holder=null;mesh=null;glow=null;renderer=null;points=null;uv=null;
        count=previous=0;broken=glowValid=false;
    }
    internal static void Prepare(Texture2D atlas)
    {
        // Transparent unlit particles use a separate shader and pool from all
        // opaque Lit hulls. Do not alter the stock void shield or any game asset.
        try
        {
            var shader=Shader.Find("HDRP/Unlit");
            if(shader==null||!shader.isSupported)throw new InvalidDataException("HDRP/Unlit unavailable");
            atlas.wrapMode=TextureWrapMode.Clamp;
            glow=new Material(shader){name="Wazmakka / sparks",hideFlags=HideFlags.HideAndDontSave};
            void Number(string key,float n){if(glow.HasFloat(key))glow.SetFloat(key,n);}
            Number("_SurfaceType",1);Number("_BlendMode",1);Number("_RenderQueueType",5);
            Number("_AlphaCutoffEnable",0);Number("_DoubleSidedEnable",1);
            Number("_EnableFogOnTransparent",0);Number("_ZWrite",0);
            Number("_DistortionEnable",0);Number("_SupportDecals",0);
            Number("_TransparentDepthPrepassEnable",0);Number("_TransparentDepthPostpassEnable",0);
            Number("_TransparentZWrite",0);Number("_TransparentWritingMotionVec",0);
            Number("_EmissiveExposureWeight",0);
            if(!glow.HasProperty("_UnlitColorMap"))throw new InvalidDataException("No unlit color map");
            glow.SetTexture("_UnlitColorMap",atlas);
            glow.SetColor("_UnlitColor",new Color(1.1f,1.1f,1.1f,.94f));
            glow.SetOverrideTag("RenderType","Transparent");
            glowValid=HDMaterial.ValidateMaterial(glow);
            glow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");glow.EnableKeyword("_BLENDMODE_ADD");
            glow.EnableKeyword("_DISABLE_DECALS");
            glow.DisableKeyword("_BLENDMODE_ALPHA");glow.DisableKeyword("_ALPHATEST_ON");
            Number("_ZWrite",0);Number("_TransparentZWrite",0);
            Number("_CullMode",0);Number("_CullModeForward",0);Number("_TransparentCullMode",0);
            Number("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.One);Number("_DstBlend",(float)UnityEngine.Rendering.BlendMode.One);
            Number("_AlphaSrcBlend",(float)UnityEngine.Rendering.BlendMode.Zero);Number("_AlphaDstBlend",(float)UnityEngine.Rendering.BlendMode.One);
            glow.SetShaderPassEnabled("ForwardOnly",true);
            foreach(var pass in new[]{"MotionVectors","ShadowCaster","DistortionVectors","TransparentDepthPrepass","TransparentDepthPostpass","DepthForwardOnly","DepthOnly"})
                glow.SetShaderPassEnabled(pass,false);
            glow.renderQueue=3030;
        }catch(Exception e){Disable(e);}
    }
    // Keep the first HDRP shader validation and dynamic mesh creation on
    // separate frames. Release also handles cancellation between these steps.
    internal static void Attach(Texture2D atlas)
    {
        if(broken)return;
        try
        {
            holder=new GameObject("Wazmakka / local FXD3"){hideFlags=HideFlags.HideAndDontSave};
            mesh=new Mesh(){name="Ork FXD3",hideFlags=HideFlags.HideAndDontSave};
            mesh.MarkDynamic();
            points=new Il2CppStructArray<V>(MaxQuads*4);
            uv=new Il2CppStructArray<P>(MaxQuads*4);
            var faces=new int[MaxQuads*6];
            for(int i=0;i<MaxQuads;i++)
            {
                int v=i*4,k=i*6;
                faces[k]=v;faces[k+1]=v+2;faces[k+2]=v+1;
                faces[k+3]=v;faces[k+4]=v+3;faces[k+5]=v+2;
            }
            mesh.vertices=points;mesh.uv=uv;mesh.triangles=faces;
            mesh.bounds=new Bounds(V.zero,V.one*6000);
            holder.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=holder.AddComponent<MeshRenderer>();
            renderer.enabled=false;renderer.sharedMaterial=glow;
            renderer.receiveShadows=false;renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            Plugin.Msg.LogInfo($"FXD3 ready {atlas.width} {glow.shader.name}, validated={glowValid}, queue={glow.renderQueue}.");
        }catch(Exception e){Disable(e);}
    }
    internal static void Layers(int layer,uint mask)
    {
        if(holder!=null&&renderer!=null){holder.layer=layer;renderer.renderingLayerMask=mask;}
    }
    internal static void Begin(){count=0;}
    internal static bool BeginRig()
    {
        if(broken||renderer==null||count>=MaxQuads)return false;
        if(count==0)
        {
            var cam=Camera.main;
            var rot=cam!=null?cam.transform.rotation:Quaternion.Euler(58,160,0);
            eye=rot*V.forward;right=rot*V.right;up=rot*V.up;
        }
        limit=Math.Min(MaxQuads,count+65);
        return true;
    }
    internal static void Flush()
    {
        if(broken||renderer==null)return;
        try
        {
            // Keep the previous vertex count while hidden so the next shorter
            // burst clears every old quad before the renderer becomes visible.
            if(count==0){if(renderer.enabled)renderer.enabled=false;return;}
            for(int i=count*4;i<previous*4;i++)points[i]=V.zero;
            mesh.vertices=points;mesh.uv=uv;
            mesh.bounds=new Bounds(V.zero,V.one*6000);
            previous=count;
            if(!renderer.enabled)renderer.enabled=true;
        }catch(Exception e){Disable(e);}
    }
    static void Quad(int cell,V center,V x,V y,int frame)
    {
        if(count>=limit||!float.IsFinite(center.x+center.y+center.z+x.x+x.y+x.z+y.x+y.y+y.z))return;
        int rows=cell switch{1 or 5 or 6 or 14 or 15=>4,2 or 8 or 9 or 10=>2,_=>1};
        int cols=cell switch{2 or 8 or 9 or 10=>2,15=>5,_=>1};
        int f=Math.Abs(frame)%(rows*cols);
        float w=.25f/cols,h=.25f/rows;
        float left=(cell%4)*.25f+f%cols*w,bottom=1-(cell/4)*.25f-(f/cols+1)*h;
        const float inset=1.9f/1024;
        int j=count++*4;
        uv[j]=new P(left+inset,bottom+inset);uv[j+1]=new P(left+w-inset,bottom+inset);
        uv[j+2]=new P(left+w-inset,bottom+h-inset);uv[j+3]=new P(left+inset,bottom+h-inset);
        points[j]=center-x-y;points[j+1]=center+x-y;points[j+2]=center+x+y;points[j+3]=center-x+y;
    }
    internal static void Flash(int cell,V center,float width,float height,int frame=0)
    {
        if(width<=.04f||height<=.04f)return;
        Quad(cell,center,right*(width*.5f),up*(height*.5f),frame);
    }
    internal static void Disc(int cell,V center,float radius,int frame=0)
    {
        if(radius<=.02f)return;
        Quad(cell,center,V.right*radius,V.forward*radius,frame);
    }
    internal static void Beam(int cell,V a,V b,float width,int frame)
    {
        V d=b-a;
        if(d.sqrMagnitude<.0001f||width<=.01f)return;
        V side=V.Cross(eye,d);
        side=side.sqrMagnitude>.0001f?side.normalized:up;
        Quad(cell,(a+b)*.5f,d*.5f,side*(width*.5f),frame);
    }
}
