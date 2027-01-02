using KingArt.Application;
using KingArt.RTSCamera.Public;
using UnityEngine.Rendering;
using System.Runtime.InteropServices;
using V3=System.Numerics.Vector3;
using V2=System.Numerics.Vector2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace SkavenUnits;

// One draw per effect. The same BC3 atlas serves both nozzles, tracers,
// muzzle flashes, impacts, and melee accents. No late file reads or game damage.
internal sealed class Volley:IDisposable
{
    const int Limit=12;
    static readonly Stack<Panel> pool=new();
    static Material surface;
    static Texture2D atlas;
    static int created;
    static bool failed;
    static ICameraManager camera;
    static int frame=-1;
    static V3 right,up;
    sealed class Panel {
        internal readonly GameObject display;
        internal readonly Mesh mesh;
        internal readonly MeshRenderer renderer;
        internal readonly WarpJet sheet=new();
        readonly Il2CppStructArray<Vector3> vertices=new(WarpJet.Count);
        readonly Il2CppStructArray<Vector2> uv=new(WarpJet.Count);
        internal Panel(){
            display=new GameObject("Skaven | WH3 particles");display.SetActive(false);
            mesh=new Mesh{name="Skaven | emitter batch",hideFlags=HideFlags.DontUnloadUnusedAsset};mesh.MarkDynamic();
            mesh.vertices=vertices;mesh.uv=uv;
            mesh.colors32=Enumerable.Repeat(new Color32(255,255,255,255),WarpJet.Count).ToArray();
            mesh.triangles=WarpJet.Indices;
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(125,125,125));
            display.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=display.AddComponent<MeshRenderer>();
            renderer.receiveShadows=false;renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.sharedMaterial=surface;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        internal void Begin(Vector3 point){
            display.transform.position=point;
            sheet.Begin(right,up);
        }
        internal void Show(){
            sheet.End();
            sheet.Points.AsSpan().CopyTo(MemoryMarshal.Cast<Vector3,V3>(vertices.AsSpan()));
            sheet.UV.AsSpan().CopyTo(MemoryMarshal.Cast<Vector2,V2>(uv.AsSpan()));
            mesh.vertices=vertices;mesh.uv=uv;
            if(!display.activeSelf)display.SetActive(true);
        }
        internal void Dispose(){
            if(display!=null)U.Destroy(display);
            if(mesh!=null)U.Destroy(mesh);
        }
    }
    internal static unsafe void Load(ArtStream.Atlas pixels){
        atlas=new Texture2D(2048,2048,TextureFormat.DXT5,true,false){
            name="WH3 | Skaven flipbooks",hideFlags=HideFlags.DontUnloadUnusedAsset,
            filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,ignoreMipmapLimit=true,mipMapBias=-.44f};
        fixed(byte* p=pixels.Data)atlas.LoadRawTextureData((IntPtr)p,pixels.Data.Length);
        atlas.Apply(false,true);
    }
    static void Prepare(){
        // These two built-in Unlit passes both honor the alpha channel on
        // world meshes in IV's HDRP player. The generic HDRP/Unlit variant
        // in this build draws the whole cell, including its empty border.
        var shader=Shader.Find("UI/Default");
        if(shader==null||!shader.isSupported)shader=Shader.Find("Sprites/Default");
        if(shader==null||!shader.isSupported)throw new InvalidDataException("No transparent shader");
        var m=surface=new Material(shader){name="Skaven | WH3 translucent fire",hideFlags=HideFlags.DontUnloadUnusedAsset};
        m.SetTexture("_MainTex",atlas);
        if(m.HasProperty("_Color"))m.SetColor("_Color",new Color(1.34f,1.39f,1.19f,1));
        m.SetOverrideTag("RenderType","Transparent");m.renderQueue=3000;
        if(m.renderQueue!=3000)throw new InvalidDataException("Transparent draw order");
        Info($"Projectors ready {FlipBook.Frames} cells, {FlipBook.Layers} layers on {shader.name}");
    }
    // Only the private projector's impact presentation is replaced.
    // The simulation still owns the cone, hit points, statuses and death type.
    [HarmonyPatch(typeof(KingArt.VisualEffects.VisualEffectSystem),nameof(KingArt.VisualEffects.VisualEffectSystem.ApplyStatusEffectsToTarget))]
    static class WarpfireHit{
        static bool Prefix(WeaponSharedData __1){
            if(!Factory.Active||failed||created<Limit||__1==null)return true;
            if(__1.Identifier!=Roster.All[4].Far)return true;
            return false;
        }
    }
    internal static bool Warm(){
        if(failed||atlas==null||created>=Limit)return false;
        try{
            if(surface==null)Prepare();
            else{pool.Push(new Panel());created++;}
        }catch(Exception ex){Disable(ex);}
        return true;
    }
    internal static void Disable(Exception e){
        if(!failed)Msg.LogWarning("Optional attack display unavailable: "+e.Message);
        failed=true;
    }
    internal static void Clear(){
        while(pool.TryPop(out var p))p.Dispose();
        if(surface!=null)U.Destroy(surface);
        if(atlas!=null)U.Destroy(atlas);
        atlas=null;surface=null;camera=null;failed=false;created=0;frame=-1;
    }
    static V3 V(Vector3 p)=>new(p.x,p.y,p.z);
    readonly Definition d;
    readonly int phase,layer;
    readonly uint mask;
    Panel panel;
    bool bad;
    float time,on,tail;
    Vector3 lastPoint;
    bool seen;
    internal Volley(Definition def,int renderLayer,uint bits,int entity){
        d=def;phase=entity&31;layer=renderLayer;mask=HullSurface.VehicleLayers(bits);
    }
    internal bool Visible=>panel?.display!=null&&panel.display.activeSelf;
    internal void Hide(){
        on=tail=0;seen=false;
        if(panel==null)return;
        if(panel.display!=null){
            panel.display.SetActive(false);pool.Push(panel);
        }
        panel=null;
    }
    public void Dispose()=>Hide();
    bool Take(Vector3 position){
        if(failed||bad||surface==null)return false;
        if(panel==null){
            if(!pool.TryPop(out panel))return false;
            panel.display.layer=layer;panel.renderer.renderingLayerMask=mask;
        }
        if(frame!=Time.frameCount){
            camera??=ServiceLocator.GetService<ICameraManager>();
            var view=(camera?.MainCamera??Camera.main)?.transform;
            if(view==null)return false;
            frame=Time.frameCount;
            right=V(view.right);up=V(view.up);
        }
        panel.Begin(position);return true;
    }
    void Draw(){
        if(panel.sheet.Used>0)panel.Show();else Hide();
    }
    void Fault(Exception e){Hide();if(!bad)Msg.LogWarning("Effect "+d.Id+": "+e.Message);bad=true;}
    internal void Swipe(Transform[] bones,float age,int attack){
        try{
            if(age<0||age>=1){Hide();return;}
            Vector3 P(bool secondary){
                var (bone,offset)=WarpJet.Contact(d.Kind,attack,secondary);
                return bones[bone].TransformPoint(new Vector3(offset.X,offset.Y,offset.Z));
            }
            Vector3 point=P(false);
            if(panel==null&&pool.Count<=4)return;
            if(!Take(point))return;
            var prior=seen?lastPoint-point:Vector3.zero;
            panel.sheet.StrikeAt(d.Kind,V3.Zero,V(prior),age,phase*.73f);
            if(d.Kind==Kind.Verminking){
                var blade=P(true);
                panel.sheet.StrikeAt(d.Kind,V(blade-point),V(blade-point+prior),age,phase*.73f+2.4f);
            }
            lastPoint=point;seen=true;
            Draw();
        }catch(Exception e){Fault(e);}
    }
    internal void Update(ArtStream.Socket[] sockets,Transform[] bones,Transform muzzle,Vector3 destination,bool active,bool visible,float dt)
    {
        time=(time+dt)%2048;
        if(sockets.Length==0||bad||d.Flame&&sockets.Length!=2)return;
        try{
            if(seen)Hide();
            if(!visible||!active&&(!d.Flame||on==0||tail>.26f)){Hide();return;}
            if(active){on+=dt;tail=0;}else tail+=dt;
            var origin=Vector3.zero;
            for(int s=0;s<sockets.Length;s++){
                var mount=sockets[s];var a=mount.Point;
                var point=bones[mount.Bone].TransformPoint(new Vector3(a.X,a.Y,a.Z));
                Vector3 v=destination-point;
                float length=v.magnitude;
                if(!float.IsFinite(length)||length<.05f||length>d.Range*1.6f){Hide();return;}
                var f=v/length;
                if(muzzle!=null&&s==((int)(time*9)+phase)%sockets.Length)
                    muzzle.SetPositionAndRotation(point,Quaternion.LookRotation(f,Vector3.up));
                if(s==0){origin=point;if(!Take(origin))return;}
                var r=Vector3.Cross(Vector3.up,f).normalized;
                if(r.sqrMagnitude<.2f)r=Vector3.right;
                var u=Vector3.Cross(f,r);
                if(d.Flame)
                    panel.sheet.Flame(s,V(point-origin),V(f),V(r),V(u),Math.Min(d.Range,length+.67f),time,phase,on,tail);
                else panel.sheet.Gun(s,d.Kind==Kind.Cannons,V(point-origin),V(f),V(r),V(u),length,time,phase);
            }
            Draw();
        }catch(Exception e){Fault(e);}
    }
}
