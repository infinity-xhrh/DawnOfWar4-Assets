using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime;
using Obj=UnityEngine.Object;
namespace ChaosGuard;

// A local, non-interactive mission HUD. Its only input is a snapshot of the
// three enemy damage models. It never selects, pings or reveals their position.
internal static class ChiefHud {
    const int Gold=0xB59157,High=0xF0DDA8;
    const float Span=358,Gap=10,Width=Span*3+Gap*2;
    static readonly string[] Routes={"左路","中路","右路"};
    static readonly string[] Names={"斯奎奇鼠王","库噶斯 · 瘟父","斯卡布兰德"};
    static readonly string[] ArtName={"Skreech","Kugath","Skarbrand"};
    static readonly string[] Idle={"穿甲","披甲","重击"};
    static readonly string[] Active={"齐射","举盾","突进"};
    static readonly int[] Tints={0xBFE985,0xEBDD72,0xFF9E79};
    static readonly int[] Fill={0x729E37,0xBDA328,0xCB362A};
    static readonly Strip?[] rows=new Strip?[3];
    static GameObject? root;
    static RectTransform? rail;
    static Font? font;
    static int built,frame=-1,session=-1,errors;
    static bool visible;
    static Color Ink(int c,float a=1)=>new(((c>>16)&255)/255f,((c>>8)&255)/255f,(c&255)/255f,a);
    static RectTransform Box(Transform parent,string label,float x,float y,float w,float h){
        var go=new GameObject(label,Il2CppType.Of<RectTransform>());
        var t=go.GetComponent<RectTransform>();t.SetParent(parent,false);
        t.anchorMin=t.anchorMax=t.pivot=new Vector2(0,1);t.sizeDelta=new Vector2(w,h);
        t.anchoredPosition=new Vector2(x,-y);return t;
    }
    static Image Line(Transform p,float x,float y,float w,float h,int c,float a=1){
        var v=Box(p,"Inlay",x,y,w,h).gameObject.AddComponent<Image>();
        v.raycastTarget=false;v.color=Ink(c,a);return v;
    }
    static void Rivet(Transform p,float x,float y,float side,int c){
        var t=Line(p,x+side*.7071f,y,side,side,c).rectTransform;
        t.localRotation=Quaternion.Euler(0,0,-45);
    }
    static Text Words(Transform p,string value,float x,float y,float w,float h,int size,int c,TextAnchor side=TextAnchor.MiddleLeft){
        var t=Box(p,"Label",x,y,w,h).gameObject.AddComponent<Text>();
        t.raycastTarget=false;t.supportRichText=false;t.font=font;t.fontSize=size;t.text=value;
        t.alignment=side;t.color=Ink(c);t.horizontalOverflow=HorizontalWrapMode.Overflow;
        t.verticalOverflow=VerticalWrapMode.Overflow;return t;
    }
    sealed class Strip {
        const float Track=268;
        readonly int lane;
        readonly RectTransform frame,trail,bar,glint;
        readonly Text name,health,ratio,order;
        readonly RawImage icon;
        readonly Texture2D? tex;
        readonly Image lamp;
        readonly string max;
        ChiefReading? old;
        float ghost,full,delay;
        internal Strip(int i){
            lane=i;
            max=ChiefVitals.Target(i).ToString("N0",CultureInfo.InvariantCulture);
            frame=Box(rail!,"Lane "+i,i*(Span+Gap),0,Span,83);
            Line(frame,1,4,Span-2,78,0x090807,.96f);
            Line(frame,3,6,Span-6,74,0x231F1B,.97f);
            Line(frame,4,7,Span-8,72,0x0E0E0F,.92f);
            Line(frame,5,7,Span-10,28,Tints[i],.075f);
            Line(frame,1,2,Span-2,2,Gold);Line(frame,2,4,Span-4,1,0xF9DE95,.8f);
            Line(frame,1,80,Span-2,2,Gold);Line(frame,1,4,2,76,0x776243);
            Line(frame,Span-3,4,2,76,0x776243);
            // Re-use the local unit card portraits, with centre crop.
            Line(frame,5,6,69,72,High);Line(frame,6,7,67,70,0x141517);
            icon=Box(frame,"Commander",8,10,63,64).gameObject.AddComponent<RawImage>();
            tex=Art.Load(ArtName[i]);icon.texture=tex;icon.raycastTarget=false;icon.enabled=tex!=null;
            if(tex!=null){
                float r=tex.width/(float)tex.height;
                float w=Math.Min(1f,1/r),h=Math.Min(1f,r);
                icon.uvRect=new Rect((1-w)*.5f,(1-h)*.56f,w,h);
            }
            Line(frame,76,7,1,71,Gold,.7f);
            foreach(int side in new[]{0,1})foreach(int edge in new[]{0,1})
                Rivet(frame,side==0?2:69,edge==0?3:72,5,High);
            Words(frame,Routes[i],84,7,39,26,16,Tints[i]);
            Line(frame,124,12,1,16,Gold,.75f);
            name=Words(frame,Names[i],133,5,161,29,19,0xF7EACC);
            ratio=Words(frame,"",285,6,64,27,17,High,TextAnchor.MiddleRight);
            Line(frame,81,34,272,19,0x8A7142);
            Line(frame,82,35,270,17,0x260E0F);
            trail=Line(frame,83,36,Track,15,0xF3D993,.85f).rectTransform;
            bar=Line(frame,83,36,Track,15,Fill[i]).rectTransform;
            glint=Line(frame,83,36,Track,3,0xFFFFCA,.34f).rectTransform;
            Line(frame,83,48,Track,3,0x120607,.36f);
            for(int j=1;j<10;j++){
                float x=83+j*Track*.1f;
                Line(frame,x-1,36,j==5?2.7f:1.7f,15,0x110D0A,.86f);
                if(j==5)Line(frame,x-1,34,2,3,High);
            }
            health=Words(frame,"",84,51,193,28,17,0xF3E6CD);
            lamp=Line(frame,271,62,6,6,Tints[i]);lamp.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            order=Words(frame,"",280,52,68,26,16,Tints[i],TextAnchor.MiddleRight);
            frame.gameObject.SetActive(false);
        }
        internal void Dispose(){if(tex!=null)Obj.Destroy(tex);}
        static void Size(RectTransform t,float w)=>t.sizeDelta=new Vector2(w,t.sizeDelta.y);
        internal void Paint(ChiefReading? q){
            if(q==null){if(frame.gameObject.activeSelf)frame.gameObject.SetActive(false);old=null;return;}
            if(!ReferenceEquals(old,q)){
                if(old==null)frame.gameObject.SetActive(true);
                float pct=Math.Clamp(q.Health/(float)Math.Max(q.Max,1),0,1);
                full=Track*pct;
                if(old==null||ghost<full)ghost=full;
                if(old!=null&&q.Health<old.Health)delay=.16f;
                Size(bar,full);Size(glint,full);
                string cap=q.Max==ChiefVitals.Target(lane)?max:q.Max.ToString("N0",CultureInfo.InvariantCulture);
                health.text=q.Alive?q.Health.ToString("N0",CultureInfo.InvariantCulture)+" / "+cap:"首领阵亡";
                ratio.text=q.Alive?Math.Clamp((int)Math.Ceiling(100d*q.Health/q.Max),1,100)+"%":"0%";
                name.color=Ink(q.Alive?0xF7EACC:0x958B79);
                icon.color=q.Alive?Color.white:Ink(0x575453);
                lamp.color=Ink(q.Alive?Tints[lane]:0x5E5C58,q.Pulse?1:.48f);
                order.color=Ink(!q.Alive?0xADA395:q.Pulse?Tints[lane]:0xCDBB96);
                order.text=!q.Alive?"军令解除":q.Pulse?Active[lane]:Idle[lane];
                old=q;
            }
            if(delay>0)delay-=Time.unscaledDeltaTime;
            else if(ghost>full)ghost=Math.Max(full,ghost-Time.unscaledDeltaTime*Track*1.4f);
            Size(trail,ghost);
        }
    }
    static void Create(){
        session=DraftPlugin.Session;
        root=new GameObject("C30 | 三路首领",Il2CppType.Of<RectTransform>(),Il2CppType.Of<Canvas>());
        Obj.DontDestroyOnLoad(root);
        var c=root.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=73;
        var g=root.AddComponent<CanvasGroup>();g.interactable=false;g.blocksRaycasts=false;
        rail=Box(root.transform,"Siege",0,0,Width,83);
        font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",20);
        if(font!=null)Obj.DontDestroyOnLoad(font);
        root.SetActive(false);
    }
    internal static void Frame(){
        if(frame==Time.frameCount)return;frame=Time.frameCount;
        try{
            if(root!=null&&session!=DraftPlugin.Session)Close();
            if(!Readiness.Armed||!DraftPlugin.Active||Board.InMenu||DraftPlugin.LastClear<26){
                if(visible){visible=false;root?.SetActive(false);}
                return;
            }
            if(errors>=2)return;
            if(root==null)Create();
            if(built<3){
                rows[built]=new Strip(built);built++;
                if(built<3)return;
            }
            if(DraftPlugin.LastClear<29)return;
            if(ChiefVitals.Read(0)==null&&ChiefVitals.Read(1)==null&&ChiefVitals.Read(2)==null)return;
            float scale=Math.Min(Screen.width/1920f,Screen.height/1080f);
            rail!.localScale=new Vector3(scale,scale,1);
            rail.anchoredPosition=new Vector2((Screen.width-Width*scale)*.5f,-13*scale);
            for(int i=0;i<3;i++)rows[i]!.Paint(ChiefVitals.Read(i));
            if(!visible){root!.SetActive(true);visible=true;DraftPlugin.Info("C30 chief HUD displayed");}
        }catch(Exception e){if(++errors<=2)DraftPlugin.Warn("C30 chief HUD "+e);}
    }
    internal static void Close(){
        if(root!=null)Obj.Destroy(root);
        if(font!=null)Obj.Destroy(font);
        for(int i=0;i<3;i++){rows[i]?.Dispose();rows[i]=null;}
        built=0;errors=0;session=-1;root=null;rail=null;font=null;visible=false;
    }
}
