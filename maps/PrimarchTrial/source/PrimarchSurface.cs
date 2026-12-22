using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UO=UnityEngine.Object;
using N=System.Numerics.Vector3;
using R=System.Numerics.Quaternion;
namespace PrimarchAtelier;

internal static class Coords {
    internal static Vector3 Unity(N a)=>new Vector3(a.X,a.Y,a.Z);
    internal static Quaternion Unity(R a)=>new Quaternion(a.X,a.Y,a.Z,a.W);
    internal static N Numerics(Vector3 a)=>new N(a.x,a.y,a.z);
    internal static R Numerics(Quaternion q)=>new R(q.x,q.y,q.z,q.w);
    internal static void Destroy(UO? obj){if(obj!=null)UO.Destroy(obj);}
}
internal sealed class Wardrobe : IDisposable {
    internal readonly FigureData Data;
    internal readonly Material Paint;
    private readonly Texture2D?[] textures=new Texture2D?[2];
    private readonly Mesh?[] models=new Mesh?[3];
    internal static readonly Bounds SafeBounds=new Bounds(new Vector3(0,2.56f,0),new Vector3(10.8f,9.75f,11.4f));
    internal Wardrobe(FigureData data,Material? reference) {
        Data=data;
        try{
            Paint=CreatePaint(reference);
            Atelier.Info($"PT1 {data.Code} material {Paint.shader.name}, palette {data.Paints.Length}, bones {data.Bones.Length}.");
        }catch{Dispose();throw;}
    }
    private static byte U8(float v)=>(byte)Math.Clamp((int)MathF.Round(v),0,255);
    private Texture2D Make(int layer) {
        // Each column has a constant pigment. The second coordinate selects a
        // measured recess shade. Sampling cannot bleed across a texture atlas.
        const int width=128,height=64;
        var tex=new Texture2D(width,height,TextureFormat.RGBA32,false,layer==1);
        textures[layer]=tex;
        tex.name="PT "+Data.Code+" swatch "+layer;
        tex.filterMode=FilterMode.Point;tex.wrapMode=TextureWrapMode.Clamp;
        var pixels=new Il2CppStructArray<Color32>(width*height);
        for(int i=0;i<Data.Paints.Length;i++){
            FigureData.Pigment p=Data.Paints[i];
            for(int k=0;k<height;k++){
                float ao=k/63f,s=.65f+.35f*ao;
                float glow=Math.Min(1f,p.Light/173f);
                if(layer==0)s=Math.Min(1.17f,s+glow*.31f);
                Color32 c;
                switch(layer){
                    case 0: c=new Color32{r=U8(p.R*s),g=U8(p.G*s),b=U8(p.B*s),a=255};break;
                    default: c=new Color32{r=p.Metal,g=U8(255*(.32f+.68f*ao)),b=0,a=(byte)(255-p.Rough)};break;
                }
                pixels[k*width+i]=c;
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false,true);return tex;
    }
    private Material CreatePaint(Material? stock){
        // Never write to a stock material, texture or animation controller.
        Material? m=null;
        string[] keys={"_BaseColorMap","_UnlitColorMap","_BaseMap","_MainTex"};
        string? Accept(Material c){
            foreach(string k in keys)if(c.HasProperty(k))return k;
            return null;
        }
        string? chosen=null;
        // The game distinguishes opaque unit renderers from terrain decals via
        // a separate draw queue. Use a private instance with our own swatches.
        if(stock!=null&&stock.shader!=null&&stock.shader.isSupported&&
           stock.shader.name=="DoW/Models"&&stock.HasProperty("_BaseColorMap")){
            m=new Material(stock);chosen="_BaseColorMap";
            foreach(string slot in new[]{"_NormalMap","_DetailMap","_ColorMask","_DecalMap"})
                if(m.HasProperty(slot))m.SetTexture(slot,null!);
        }
        if(m==null)foreach(string id in new[]{"HDRP/Lit","HDRP/LitTessellation","HDRP/Unlit","Universal Render Pipeline/Lit","Universal Render Pipeline/Unlit"}){
            Shader s=Shader.Find(id);
            if(s==null||!s.isSupported)continue;
            m=new Material(s);chosen=Accept(m);
            if(chosen!=null)break;
            Coords.Destroy(m);m=null;
        }
        if(m==null&&stock!=null&&stock.shader!=null&&stock.shader.isSupported&&Accept(stock)!=null){
            m=new Material(stock);chosen=Accept(m);
            foreach(var slot in new[]{"_NormalMap","_BentNormalMap","_DetailMap","_CoatMaskMap","_HeightMap","_ColorMask","_DecalMap"})
                if(m.HasProperty(slot))m.SetTexture(slot,null!);
            m.DisableKeyword("_NORMALMAP");m.DisableKeyword("_DETAIL_MAP");
        }
        if(m==null||chosen==null)throw new InvalidOperationException("No supported opaque HDRP surface. Stock model retained.");
        try{
            m.name="PT1 "+Data.Code+" enamel";
            if(m.shader.name=="DoW/Models"){
                foreach(var k in new[]{"_BaseColorMap","_MaskMap"})if(m.HasProperty(k)){
                    m.SetTexture(k,Make(k=="_BaseColorMap"?0:1));
                    m.SetTextureScale(k,new Vector2(1,1));m.SetTextureOffset(k,new Vector2(0,0));
                }
                if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.white);
                m.renderQueue=2225;
                return m;
            }
            void F(string key,float value){if(m.HasProperty(key))m.SetFloat(key,value);}
            void Tint(string key,Color value){if(m.HasProperty(key))m.SetColor(key,value);}
            m.SetTexture(chosen,Make(0));m.SetTextureScale(chosen,new Vector2(1,1));m.SetTextureOffset(chosen,new Vector2(0,0));
            Tint("_BaseColor",Color.white);Tint("_Color",Color.white);Tint("_UnlitColor",Color.white);
            F("_AlphaCutoffEnable",0);F("_AlphaClip",0);F("_SurfaceType",0);F("_ZWrite",1);F("_Surface",0);
            // Reserve the same stencil bits as stock opaque units. Keep the native depth test.
            // Only the new material is ever modified.
            F("_Metallic",.415f);F("_Smoothness",.426f);F("_Glossiness",.426f);
            if(m.HasProperty("_MaskMap")){
                m.SetTexture("_MaskMap",Make(1));m.EnableKeyword("_MASKMAP");
                foreach(var field in new[]{"_MetallicRemap","_AORemap","_SmoothnessRemap"}){
                    F(field+"Min",0);F(field+"Max",field=="_SmoothnessRemap"?.89f:1f);
                }
            }
            // Use the scene's illumination and let the pigment carry the brightest
            // areas. HDRP builds can strip the emission-map variant and substitute white.
            m.DisableKeyword("_EMISSIVE_COLOR_MAP");
            Tint("_EmissiveColor",new Color(0f,0f,0f,1f));F("_UseEmissiveIntensity",0);
            F("_EmissiveIntensity",0);F("_EmissiveExposureWeight",1);
            F("_StencilRefGBuffer",10);F("_StencilWriteMaskGBuffer",15);
            F("_StencilRef",0);F("_StencilWriteMask",6);
            m.renderQueue=2225;
            return m;
        }catch{Coords.Destroy(m);throw;}
    }
    internal Mesh Get(int lod){
        if(models[lod]!=null)return models[lod]!;
        var input=Data.Levels[lod];
        int nv=input.Vertices.Length;
        var vertex=new Il2CppStructArray<Vector3>(nv);
        var normal=new Il2CppStructArray<Vector3>(nv);
        var tangent=new Il2CppStructArray<Vector4>(nv);
        var channel=new Il2CppStructArray<Vector2>(nv);
        var bones=new Il2CppStructArray<BoneWeight>(nv);
        for(int j=0;j<nv;j++){
            ref readonly var pt=ref input.Vertices[j];
            vertex[j]=Coords.Unity(pt.Pos);normal[j]=Coords.Unity(pt.Normal);
            N t=N.Normalize(N.Cross(MathF.Abs(pt.Normal.Y)<.85f?N.UnitY:N.UnitX,pt.Normal));
            tangent[j]=new Vector4(t.X,t.Y,t.Z,1);
            channel[j]=new Vector2((pt.Paint+.5f)/128f,((pt.Occlusion*63f/255f)+.5f)/64f);
            float w=pt.Mix/65535f;
            // Unity expects the largest influence first.
            bool greater=w>.5f;
            bones[j]=new BoneWeight{m_BoneIndex0=greater?pt.Second:pt.First,
                m_BoneIndex1=greater?pt.First:pt.Second,m_Weight0=greater?w:1-w,m_Weight1=greater?1-w:w};
        }
        var idx=new Il2CppStructArray<int>(input.Indices);
        var bind=new Il2CppStructArray<Matrix4x4>(Data.Bones.Length);
        for(int j=0;j<bind.Length;j++)bind[j]=Matrix4x4.Translate(Coords.Unity(-Data.Bones[j].Bind));
        var mesh=new Mesh();
        try{
            mesh.name=$"PT1 {Data.Code} L{lod}";
            mesh.vertices=vertex;mesh.normals=normal;mesh.tangents=tangent;mesh.uv=channel;
            mesh.bindposes=bind;mesh.boneWeights=bones;mesh.triangles=idx;mesh.bounds=SafeBounds;
            if(mesh.vertexCount!=nv||mesh.bindposes.Length!=Data.Bones.Length||!mesh.HasBoneWeights())
                throw new InvalidOperationException("Incomplete Unity mesh upload.");
            mesh.UploadMeshData(false);
            models[lod]=mesh;
            return mesh;
        }catch{Coords.Destroy(mesh);throw;}
    }
    public void Dispose(){
        foreach(var mesh in models)Coords.Destroy(mesh);
        Coords.Destroy(Paint);
        foreach(var tex in textures)Coords.Destroy(tex);
    }
}
