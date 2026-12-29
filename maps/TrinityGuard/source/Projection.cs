using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using KingArt.Entities;
using KingArt.Dow.Pool;
using KingArt.BattleLib.Entities;
using KingArt.Cameras.RTS;
using Assets.Code.Entities;
using UnityEngine;
using UnityEngine.UI;
using UObj=UnityEngine.Object;

namespace TrinityGuard {
// This type only reads presentation data. No battle system, command, RNG,
// position or material asset is written. Both visual modes share the same DLL.
internal static class Projection {
    internal static volatile bool Active;
    private static int mode,shown,nframe=-1,faults,pass,liveCount;
    private static bool tried,reported,started,useEntityList;
    private static readonly EntityType[] relevant={EntityType.Model,EntityType.Vehicle,EntityType.Unit};
    private static float nextScan,nextImage;
    private static GameObject? overlay;
    private static Texture2D? mote;
    private static readonly List<RawImage> pool=new();
    private static readonly Dictionary<int,Figure> live=new();
    private static readonly Dictionary<IntPtr,int> reverse=new();
    private static readonly List<int> stale=new();
    private static Il2CppStructArray<int>? ids;
    private static readonly Dictionary<IntPtr,Slot[]> plans=new();
    private static MaterialPropertyBlock? scratch;
    private readonly struct Slot {
        internal readonly int Key;
        internal readonly Color Tint;
        internal Slot(int key,Color tint){Key=key;Tint=tint;}
    }
    private sealed class TintPart {
        internal readonly Renderer R;
        internal readonly MaterialPropertyBlock? Before;
        internal readonly Slot[] Mask;
        internal TintPart(Renderer r,Slot[] mask) {
            R=r;Mask=mask;
            if(mask.Length==0)return;
            Before=new MaterialPropertyBlock();
            R.GetPropertyBlock(Before);
            Paint();
        }
        internal void Paint(){
            if(Mask.Length==0||R==null)return;
            var b=scratch??=new MaterialPropertyBlock();
            R.GetPropertyBlock(b);
            foreach(var slot in Mask){
                var c=slot.Tint;
                // Preserve shader-specific alpha and avoid overwriting damage,
                // dissolve, selection or visibility fields with a blank block.
                var own=Before!.GetColor(slot.Key);
                if(own.a!=0||own.r!=0||own.g!=0||own.b!=0)c.a=own.a;
                b.SetColor(slot.Key,c);
            }
            R.SetPropertyBlock(b);
        }
        internal void Release(){
            if(Before==null||R==null||Mask.Length==0)return;
            var b=scratch??=new MaterialPropertyBlock();
            R.GetPropertyBlock(b);
            if(b.isEmpty)return;
            // A reused renderer may already have a fresh team property block.
            // Leave that block alone. Only remove colour slots still matching our override.
            bool changed=false;
            foreach(var slot in Mask){
                var c=b.GetColor(slot.Key);var tint=slot.Tint;
                if(Mathf.Abs(c.r-tint.r)+Mathf.Abs(c.g-tint.g)+Mathf.Abs(c.b-tint.b)>.001f)continue;
                var native=Before.GetColor(slot.Key);
                if(native.a==0&&native.r==0&&native.g==0&&native.b==0){
                    var m=R.sharedMaterial;
                    if(m!=null&&m.HasProperty(slot.Key))native=m.GetColor(slot.Key);
                }
                b.SetColor(slot.Key,native);changed=true;
            }
            if(changed)R.SetPropertyBlock(b);
        }
    }
    private sealed class Figure {
        internal readonly int Id;
        internal readonly ModelInstance Model;
        internal readonly List<TintPart> Parts=new();
        internal readonly IntPtr Key;
        internal int Seen,Level=int.MinValue;
        internal Renderer? Main;
        internal float Again;
        internal Figure(int id,ModelInstance m){Id=id;Model=m;Key=m.Pointer;}
        internal void Reset(){
            foreach(var item in Parts)try{item.Release();}catch{}
            Parts.Clear();Main=null;
        }
        internal void Update(float now){
            var t=Model.transform;
            if(t==null)return;
            var level=(int)Model.LODLevel;
            if(Level==level&&Main!=null){
                if(now>=Again){
                    Again=now+1.25f+(Id%9)*.03f;
                    foreach(var p in Parts)p.Paint();
                }
                return;
            }
            Reset();Level=level;
            float largest=-1;
            var rs=t.GetComponentsInChildren<Renderer>(true);
            for(int i=0;i<rs.Length;i++){
                var r=rs[i];
                if(r==null||(r.TryCast<SkinnedMeshRenderer>()==null&&r.TryCast<MeshRenderer>()==null))continue;
                var b=r.bounds;
                var d=b.extents.sqrMagnitude;
                if(d>900f)continue;
                var mask=Plan(r.sharedMaterial);
                Parts.Add(new TintPart(r,mask));
                if(d>largest&&r.enabled&&r.gameObject.activeInHierarchy){largest=d;Main=r;}
            }
            Again=now+1.8f+(Id%11)*.03f;
        }
        internal Renderer? VisiblePart(){
            if(Ready(Main))return Main;
            foreach(var p in Parts)if(Ready(p.R)){Main=p.R;return Main;}
            return null;
        }
        private static bool Ready(Renderer? r)=>r!=null&&r.isVisible&&r.enabled&&r.gameObject.activeInHierarchy;
    }
    private static Slot[] Plan(Material material) {
        if(material==null)return Array.Empty<Slot>();
        if(plans.TryGetValue(material.Pointer,out var hit))return hit;
        var result=new List<Slot>(6);
        bool Add(string key,float r,float g,float b) {
            int k=Shader.PropertyToID(key);
            if(!material.HasColor(k))return false;
            result.Add(new Slot(k,new Color(r,g,b,material.GetColor(k).a)));return true;
        }
        // Prefer the game's team-mask channels; multiplying both the base
        // and the team colours on the same shader would crush shadow detail.
        bool painted=Add("_ColorR",.296f,.132f,.495f);
        painted|=Add("_ColorG",.146f,.079f,.238f);
        painted|=Add("_ColorB",.62f,.31f,.92f);
        painted|=Add("_ColorA",.37f,.58f,.97f);
        if(!painted&&!Add("_BaseColorTint",.56f,.35f,1f)&&!Add("_BaseColor",.47f,.25f,.77f)
           &&!Add("_ColorTint",.48f,.3f,.82f))Add("_Color",.424f,.219f,.769f);
        Add("_RimColor",.87f,.38f,1.6f);
        Add("_FresnelColor",.49f,.54f,1.35f);
        Add("_EmissiveColor",.132f,.018f,.50f);
        Add("_EmissionColor",.145f,.023f,.56f);
        return plans[material.Pointer]=result.ToArray();
    }
    internal static void Setup(int choice){
        if(choice<1)return;
        // Admission and cleanup both happen in the camera callback.
        // No extra global dependencies on ModelFactory recycling.
        mode=Math.Min(2,choice);
        DraftPlugin.Info("TG5 projection mode "+mode+" (local graphics).");
    }
    private static void Untrack(int id) {
        if(!live.Remove(id,out var f))return;
        reverse.Remove(f.Key);f.Reset();nextImage=0;
    }
    private static void Attach(int id,ModelInstance m,float now){
        if(!live.TryGetValue(id,out var f)||f.Key!=m.Pointer){
            Untrack(id);
            if(reverse.TryGetValue(m.Pointer,out int old))Untrack(old);
            f=new Figure(id,m);live.Add(id,f);reverse[f.Key]=id;
        }
        if(f.Seen==pass)return;
        f.Seen=pass;
        try{f.Update(now);}catch(Exception ex){Warn(ex);}
    }
    private static bool Enemy(EntityService s,int id){
        if(id<0||!s.TryGetEntityInfo(id,out var kind,out var slot,out _)||(int)slot!=5)return false;
        return kind==EntityType.Model||kind==EntityType.Vehicle||kind==EntityType.Unit;
    }
    private static void Scan(PuppetFactory factory,EntityService entities,float now){
        var models=factory._modelFactory;
        if(models==null)return;
        pass++;
        if(!useEntityList)try{
            var source=models.TryCast<ModelFactory>()?._entityIdToModelInstance;
            if(source==null)useEntityList=true;
            else{
                int n=source.Count;
                if(n>50000)throw new InvalidOperationException("Unexpected presentation registry.");
                if(ids==null||ids.Length<n)ids=new Il2CppStructArray<int>(Math.Max(256,n+128));
                source.Keys.CopyTo(ids,0);
                for(int i=0;i<n;i++){
                    int id=ids[i];
                    if(Enemy(entities,id)&&source.TryGetValue(id,out var m)&&m!=null)Attach(id,m,now);
                }
            }
        }catch(Exception e){
            useEntityList=true;
            DraftPlugin.Info("TG5 projection using public registry. "+e.Message);
        }
        if(useEntityList){
            var table=models.EntityIdToModelInstance;
            if(table==null)return;
            foreach(var kind in relevant) {
                var batch=entities.GetEntitiesOfType(kind);
                if(batch==null)continue;
                int n=batch.Count;
                for(int i=0;i<n;i++){
                    int id=batch[i];
                    if(Enemy(entities,id)&&table.TryGetValue(id,out var m)&&m!=null)Attach(id,m,now);
                }
            }
        }
        stale.Clear();
        foreach(var kv in live)if(kv.Value.Seen!=pass)stale.Add(kv.Key);
        foreach(var key in stale)Untrack(key);
        if(!reported&&live.Count>0){
            int parts=0,overrides=0;
            foreach(var f in live.Values)foreach(var p in f.Parts){parts++;if(p.Mask.Length>0)overrides++;}
            if(parts>0){reported=true;DraftPlugin.Info($"TG5 projection attached to {live.Count} enemy models. Tintable meshes={overrides}/{parts}.");}
        }
    }
    private struct Anchor {
        internal int Id;
        internal float X,Y,Size;
    }
    private static readonly Anchor[] anchors=new Anchor[Drift.Groups];
    private static int activeMotes;
    private sealed class Dust {
        private readonly Il2CppStructArray<Vector3> pos=new(4*Drift.Limit);
        private readonly Il2CppStructArray<Color32> colors=new(4*Drift.Limit);
        private readonly CanvasRenderer layer;
        internal readonly Mesh Geometry;
        private int previous;
        internal Dust(GameObject pane,Texture2D texture){
            layer=pane.GetComponent<CanvasRenderer>();
            var mat=Canvas.GetDefaultCanvasMaterial();
            if(layer==null||mat==null)throw new InvalidOperationException("Canvas material unavailable.");
            layer.SetMaterial(mat,texture);
            layer.SetColor(new Color(1,1,1,1));
            var uv=new Il2CppStructArray<Vector2>(4*Drift.Limit);
            var faces=new Il2CppStructArray<int>(6*Drift.Limit);
            for(int i=0;i<Drift.Limit;i++){
                int j=i*4,k=i*6;
                uv[j]=new Vector2(0,0);uv[j+1]=new Vector2(0,1);
                uv[j+2]=new Vector2(1,1);uv[j+3]=new Vector2(1,0);
                faces[k]=j;faces[k+1]=j+1;faces[k+2]=j+2;
                faces[k+3]=j;faces[k+4]=j+2;faces[k+5]=j+3;
            }
            Geometry=new Mesh();
            try{
                Geometry.MarkDynamic();Geometry.vertices=pos;Geometry.uv=uv;
                Geometry.colors32=colors;Geometry.triangles=faces;
                layer.SetMesh(Geometry);
            }catch{UObj.Destroy(Geometry);throw;}
        }
        internal Span<Vector3> Positions=>pos.AsSpan();
        internal Span<Color32> Tints=>colors.AsSpan();
        internal static void Put(Span<Vector3> pos,Span<Color32> colors,int i,float cx,float cy,Drift.Mote m){
            int j=i*4;
            var col=new Color32{r=m.R,g=m.G,b=m.B,a=m.A};
            float x=cx+m.X,y=cy+m.Y, u=m.SideX,v=m.SideY, s=m.TailX,t=m.TailY;
            pos[j]=new Vector3(x-u-s,y-v-t,0);
            pos[j+1]=new Vector3(x-u+s,y-v+t,0);
            pos[j+2]=new Vector3(x+u+s,y+v+t,0);
            pos[j+3]=new Vector3(x+u-s,y+v-t,0);
            colors[j]=col;colors[j+1]=col;colors[j+2]=col;colors[j+3]=col;
        }
        internal void Submit(int count){
            if(count==0&&previous==0)return;
            if(previous>count){
                int n=4*(previous-count);
                Positions.Slice(4*count,n).Clear();
                Tints.Slice(4*count,n).Clear();
            }
            previous=count;
            Geometry.vertices=pos;Geometry.colors32=colors;
            Geometry.RecalculateBounds();
            layer.SetMesh(Geometry);
        }
    }
    private static Dust? dust;
    private static bool simple;
    private static bool Ensure(){
        if(overlay!=null)return true;
        if(!tried){tried=true;mote=Art.Load("Mote");}
        if(mote==null)return false;
        overlay=new GameObject("Oath | Shadow drift",Il2CppType.Of<RectTransform>(),Il2CppType.Of<Canvas>());
        UObj.DontDestroyOnLoad(overlay);
        var canvas=overlay.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=-12000;
        GameObject? pane=null;
        try{
            pane=new GameObject("Motes",Il2CppType.Of<RectTransform>(),Il2CppType.Of<CanvasRenderer>());
            var rect=pane.GetComponent<RectTransform>();rect.SetParent(overlay.transform,false);
            rect.anchorMin=rect.pivot=new Vector2(0,0);rect.anchorMax=new Vector2(1,1);
            rect.anchoredPosition=rect.sizeDelta=new Vector2(0,0);
            dust=new Dust(pane,mote);
        }catch(Exception err){
            if(pane!=null)UObj.Destroy(pane);
            simple=true;
            DraftPlugin.Info("TG5 particle mesh unavailable, small sprite pool enabled. "+err.Message);
        }
        return true;
    }
    // Compatibility path for players whose engine lacks the UI mesh API.
    private static void Small(int i,float cx,float cy,Drift.Mote m){
        if(pool.Count<=i){
            var go=new GameObject("Mote",Il2CppType.Of<RectTransform>());
            go.transform.SetParent(overlay!.transform,false);
            var node=go.AddComponent<RawImage>();
            node.texture=mote;node.raycastTarget=false;
            var rt=node.rectTransform;
            rt.anchorMin=rt.anchorMax=new Vector2(0,0);rt.pivot=new Vector2(.5f,.5f);
            pool.Add(node);
        }
        var image=pool[i];
        if(i>=activeMotes)image.gameObject.SetActive(true);
        image.color=new Color(m.R/255f,m.G/255f,m.B/255f,m.A/255f);
        var t=image.rectTransform;
        t.anchoredPosition=new Vector2(cx+m.X,cy+m.Y);
        float d=2f*MathF.Sqrt(m.SideX*m.SideX+m.SideY*m.SideY);
        t.sizeDelta=new Vector2(d,d*1.32f);
    }
    private static void Trim(int n,int motes=0){
        if(simple){
            for(int i=motes;i<activeMotes;i++)if(pool[i]!=null)pool[i].gameObject.SetActive(false);
        }else dust?.Submit(motes);
        activeMotes=motes;shown=n;
    }
#if OATH_CLIENT
#if OATH_TEST
    private static bool recordFog;
#endif
    internal static bool VisibleEnemy(EntityService entities,int member) {
        // Use the same visibility state the top-level unit supplies to the HUD.
        // All candidates already passed Renderer.isVisible and camera bounds.
        int unit=member;
        if(entities.TryGetTopEntity(member,out int top)&&top>0)unit=top;

        var visible=entities.GetEntitiesVisibility();
        int status=-1;
        if(visible!=null&&visible.TryGetValue(unit,out var state))status=(int)state.Status;
#if OATH_TEST
        if(!recordFog){
            bool known=entities.IsVisibleInFogOfWar(unit,out bool mist);
            bool child=entities.IsVisibleInFogOfWar(member,out bool shadow);
            DraftPlugin.Info($"TG5 projection member={member} child={child}/{shadow} top={unit} visible={known}/{mist} status={status}.");
            recordFog=true;
        }
#endif
        if(status>=0)return status==1;
        return entities.IsVisibleInFogOfWar(unit,out bool obscured)&&!obscured;
    }
#endif
    private static void DrawVisible(EntityService entities,Camera cam,float now){
        if(cam==null||!cam.isActiveAndEnabled||live.Count==0){Trim(0);return;}
        int w=Screen.width,h=Screen.height,k=0;
        var up=cam.transform.up;
        foreach(var f in live.Values){
            if(k>=Drift.Groups)break;
            var r=f.VisiblePart();
            if(r==null)continue;
            var b=r.bounds;
            var p=cam.WorldToViewportPoint(b.center);
            if(!(p.z>0&&p.x>=0&&p.x<=1&&p.y>=0&&p.y<=1))continue;
#if OATH_CLIENT
            if(!VisibleEnemy(entities,f.Id))continue;
#else
            if(!entities.IsVisibleInFogOfWar(f.Id,out bool fog)||fog)continue;
#endif
            var ext=b.extents;
            float size=Mathf.Max(.32f,Mathf.Max(ext.x,Mathf.Max(ext.y,ext.z)));
            var q=cam.WorldToViewportPoint(b.center+up*size);
            float d=Mathf.Abs(q.y-p.y)*h*2f;
            if(!(d>=4)||q.z<=0)continue;
            anchors[k++]=new Anchor{Id=f.Id,X=w*p.x,Y=h*p.y,Size=Mathf.Min(d,h*.25f)};
        }
        if(k==0||!Ensure()){Trim(0);return;}
        int used=0;
        // Resolve the native array span once per draw, not once for every vertex.
        Span<Vector3> positions=simple?default:dust!.Positions;
        Span<Color32> tints=simple?default:dust!.Tints;
        for(int j=0;j<k;j++){
            var a=anchors[j];
            int n=simple?Math.Min(6,360/k):Drift.Count(a.Size,k);
            for(int i=0;i<n;i++){
                var m=Drift.Sample(a.Id,i,now,a.Size);
                if(m.A<4)continue;
                if(simple)Small(used,a.X,a.Y,m);else Dust.Put(positions,tints,used,a.X,a.Y,m);
                used++;
            }
        }
        Trim(k,used);
        if(used>0&&liveCount==0){liveCount=k;DraftPlugin.Info("TG5 visible particle pass active. "+(simple?"Sprites":"Mesh"));}
    }
    private static void Warn(Exception e){
        if(++faults<=3)DraftPlugin.Error("Local projection: "+e.Message);
    }
    internal static void Draw(RTSCamera owner){
        if(mode==0)return;
        try{
            if(!Active){if(started)Close();return;}
            if(faults>8){Close();mode=0;return;}
            var frame=Time.frameCount;
            if(frame==nframe)return;
            nframe=frame;started=true;
            float now=Time.unscaledTime;
            var factory=PuppetFactory.Instance;
            var entities=factory?.EntityService;
            if(factory==null||entities==null){Trim(0);return;}
            if(now>=nextScan){nextScan=now+.36f;Scan(factory,entities,now);}
            if(mode==2&&now>=nextImage){
                DrawVisible(entities,owner.MainCamera,now);
                float step=Drift.Interval(shown);
                nextImage=(now-nextImage>step?now:nextImage)+step;
            }
        }catch(Exception e){Warn(e);try{Trim(0);}catch{}}
    }
    internal static void Close(){
        Active=false;
        try{
            foreach(var f in live.Values)f.Reset();
            if(overlay!=null){overlay.SetActive(false);UObj.Destroy(overlay);}
            if(dust!=null)UObj.Destroy(dust.Geometry);
            if(mote!=null)UObj.Destroy(mote);
        }catch(Exception e){Warn(e);}
        live.Clear();stale.Clear();reverse.Clear();plans.Clear();pool.Clear();
        ids=null;overlay=null;mote=null;dust=null;simple=false;activeMotes=0;scratch=null;tried=reported=started=useEntityList=false;
        shown=faults=pass=liveCount=0;nframe=-1;nextScan=nextImage=0;
    }
}
}
