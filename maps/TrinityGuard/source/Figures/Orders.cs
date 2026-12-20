using System;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UObj=UnityEngine.Object;
namespace TrinityGuard.Figures;

// One dynamic batch at 30 Hz, clipped by the caller to the player's line of sight.
internal sealed class Orders:IDisposable {
    const int Cap=288;
    readonly Il2CppStructArray<Vector3> xyz=new(4*Cap);
    readonly Il2CppStructArray<Color32> ink=new(4*Cap);
    readonly GameObject root;
    readonly CanvasRenderer layer;
    readonly Mesh mesh;
    int count,old;
    float next,t;
    struct P {
        public float X,Y;
        public P(float x,float y){X=x;Y=y;}
    }
    public Orders(){
        root=new GameObject("TG5 | Order signals",Il2CppType.Of<RectTransform>(),Il2CppType.Of<Canvas>());
        var canvas=root.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=-11800;
        var pane=new GameObject("Command",Il2CppType.Of<RectTransform>(),Il2CppType.Of<CanvasRenderer>());
        var rect=pane.GetComponent<RectTransform>();rect.SetParent(root.transform,false);
        rect.anchorMin=rect.pivot=new Vector2(0,0);rect.anchorMax=new Vector2(1,1);
        rect.anchoredPosition=rect.sizeDelta=new Vector2(0,0);
        layer=pane.GetComponent<CanvasRenderer>();
        layer.SetMaterial(Canvas.GetDefaultCanvasMaterial(),Texture2D.whiteTexture);
        layer.SetColor(new Color(1,1,1,1));
        var uv=new Il2CppStructArray<Vector2>(4*Cap);
        var ids=new Il2CppStructArray<int>(6*Cap);
        for(int i=0;i<Cap;i++){
            int a=i*4,b=i*6;
            ids[b]=a;ids[b+1]=a+1;ids[b+2]=a+2;ids[b+3]=a;ids[b+4]=a+2;ids[b+5]=a+3;
        }
        mesh=new Mesh();mesh.MarkDynamic();mesh.vertices=xyz;mesh.uv=uv;mesh.colors32=ink;mesh.triangles=ids;
    }
    internal void Hide(){if(root!=null&&root.activeSelf)root.SetActive(false);}
    internal bool Begin(){
        if(!root.activeSelf){root.SetActive(true);next=0;}
        float now=Time.unscaledTime;if(now<next)return false;
        next=now+.032f;t=Time.time;count=0;return true;
    }
    void Stroke(P a,P b,float width,int color,float power){
        if(count>=Cap)return;
        float x=b.X-a.X,y=b.Y-a.Y,inv=width*.5f/MathF.Sqrt(x*x+y*y+.001f);
        float dx=-y*inv,dy=x*inv;
        int j=(count++)*4;
        xyz[j]=new(a.X-dx,a.Y-dy,0);xyz[j+1]=new(a.X+dx,a.Y+dy,0);
        xyz[j+2]=new(b.X+dx,b.Y+dy,0);xyz[j+3]=new(b.X-dx,b.Y-dy,0);
        ink[j]=ink[j+1]=ink[j+2]=ink[j+3]=new Color32{r=(byte)(color>>16),g=(byte)(color>>8),b=(byte)color,a=(byte)Math.Clamp(255*power,0,255)};
    }
    internal void Draw(float x,float y,float radius,int lane,bool on){
        float r=radius;
        int hue=lane==0?0x53B8FF:lane==1?0x64F5B1:0xFF7059;
        int core=lane==0?0xC7ECFF:lane==1?0xE5FFD5:0xFFDF99;
        float d=Math.Clamp(r*.054f,1.5f,4.5f);
        P At(float u,float v)=>new(x+u*r,y+v*r);
        P Around(float a,float scale)=>At(MathF.Cos(a)*scale,.54f*MathF.Sin(a)*scale);
        float glow=on?.78f+.12f*MathF.Sin(t*6):.37f;
        // Marks occupy the edge of the base ring, leaving the central model clear.
        for(int j=0;j<24;j++){
            if(j%6==0)continue;
            float a=(j+.08f)*.2617994f,rot=lane==0?t*.49f:0;
            var p=Around(a+rot,1);var q=Around(a+rot+.248f,1);
            Stroke(p,q,2.45f*d,hue,.22f*glow);Stroke(p,q,d*.66f,hue,glow);
        }
        if(lane==0){
            // Three converging fire-control reticles.
            for(int j=0;j<3;j++){
                float a=t*.69f+j*2.0944f;
                float extent=1.21f+(on?.12f*(1f-Mathf.Repeat(t*1.6f,1)):.17f);
                Stroke(Around(a,extent),Around(a,.82f),d,core,glow);
                Stroke(Around(a-.17f,extent),Around(a+.17f,extent),d*.96f,hue,glow);
                if(on)for(int k=0;k<4;k++){
                    float b=a-.15f-k*.098f;
                    Stroke(Around(b,1.16f),Around(b-.087f,1.16f),d*1.28f,core,glow*(1-.21f*k));
                }
            }
        }else if(lane==1){
            // Interlocking shield plates rise in a shallow half-dome.
            float up=Mathf.Repeat(t*.68f,1);
            for(int j=0;j<8;j++){
                float a=j*.785398f;
                P l=Around(a+.077f,1.18f),q=Around(a+.70f,1.18f);
                float height=on?.39f+.19f*(.5f+.5f*MathF.Cos(t*3+j)): .105f;
                P top=new((l.X+q.X)/2,(l.Y+q.Y)/2+r*height);
                Stroke(l,top,d*.84f,hue,glow*.68f);Stroke(top,q,d*.84f,core,glow*.68f);
                if(on)Stroke(new(l.X,l.Y+up*r*.3f),new(q.X,q.Y+up*r*.3f),d*1.6f,hue,glow*.5f*(1-up));
            }
        }else{
            // Paired trails peel upwards from the two outer pinions.
            for(int sign=-1;sign<=1;sign+=2){
                for(int k=0;k<5;k++){
                    float f=Mathf.Repeat(t*(on?1.25f:.44f)-.087f*k,1);
                    float h=.13f*k;
                    P a=At(sign*(.84f+h+.33f*f),-.18f+.22f*k+.27f*f);
                    P b=At(sign*(1.18f+h+.5f*f),.04f+.24f*k+.68f*f);
                    Stroke(a,b,d*2.15f,hue,glow*(1-f)*.42f);
                    Stroke(a,b,d*.76f,k%2==0?core:hue,glow*(1-f));
                }
            }
        }
    }
    internal void End(){
        if(count==0&&old==0)return;
        for(int i=4*count;i<4*old;i++){xyz[i]=default;ink[i]=default;}
        mesh.vertices=xyz;mesh.colors32=ink;mesh.RecalculateBounds();layer.SetMesh(mesh);old=count;
    }
    public void Dispose(){Hide();if(root!=null)UObj.Destroy(root);if(mesh!=null)UObj.Destroy(mesh);}
}
