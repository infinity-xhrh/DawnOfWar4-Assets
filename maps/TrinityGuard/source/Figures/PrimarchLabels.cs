using System;
using Assets.Code.Entities;
using KingArt.Entities;
using KingArt.Dow.Pool;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;
namespace TrinityGuard.Figures;

// Screen-space labels have no raycaster or clickable region. They never take selection focus.
internal static class Names {
    private static GameObject? root;
    private static bool results;
    // The game retains the camera's last position under the outcome modal.
    // Turn off this overlay at the UI handoff, including when camera updates stop.
    internal static void Results(){
        if(results||root==null)return;
        results=true;
        try{Hide();Atelier.Info("TG5 nameplates off for results.");}catch(Exception ex){Atelier.Warn("TG5 result overlay "+ex.Message);}
    }
    private static Font? font;
    private static readonly RectTransform?[] nodes=new RectTransform?[3];
    private static readonly Vector2[] placed=new Vector2[3];
    private static readonly string[] Roman={"XIII","IX","I"};
    private static readonly string[] Name={"基里曼","圣吉列斯","狮王"};
    private static readonly Color[] Mark={new Color(.37f,.69f,1f),new Color(.97f,.32f,.28f),new Color(.39f,.93f,.69f)};
    private static readonly Color gold=new Color(.89f,.724f,.438f,.95f);
    private static T Graphic<T>(Transform parent,string key,float x,float y,float w,float h,Color color)where T:UnityEngine.UI.Graphic{
        var o=new GameObject(key,Il2CppType.Of<RectTransform>());
        var rt=o.GetComponent<RectTransform>();rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(w,h);
        T g=o.AddComponent<T>();g.raycastTarget=false;g.color=color;return g;
    }
    private static Orders? sigils;
    private static readonly Text?[] Tags=new Text?[3];
    private static readonly string[] Idle={"基里曼  ·  穿甲","圣吉列斯  ·  赤刃","狮王  ·  披甲"};
    private static readonly string[] Active={"基里曼  ·  齐射","圣吉列斯  ·  突进","狮王  ·  举盾"};
    private static Text Label(Transform parent,string text,int x,int size,Color c){
        var t=Graphic<Text>(parent,text,x,.5f,91,21,c);
        t.text=text;t.font=font;t.fontSize=size;t.alignment=TextAnchor.MiddleCenter;
        t.supportRichText=false;t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;return t;
    }
    private static void Build(){
        root=new GameObject("TG5 | Nameplates",Il2CppType.Of<RectTransform>(),Il2CppType.Of<Canvas>());
        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=55;
        font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",16);
        if(font==null)throw new InvalidOperationException("Chinese font unavailable.");
        for(int i=0;i<3;i++){
            var line=new GameObject("TG5 "+Name[i],Il2CppType.Of<RectTransform>());
            var g=line.GetComponent<RectTransform>();nodes[i]=g;g.SetParent(root.transform,false);
            g.anchorMin=g.anchorMax=new Vector2(0,0);g.pivot=new Vector2(.5f,.5f);g.sizeDelta=new Vector2(171,24);
            Graphic<Image>(g,"Back",0,0,166,23,new Color(.045f,.064f,.088f,.88f));
            Graphic<Image>(g,"Trim",0,-11,166,1,gold);
            Graphic<Image>(g,"Line",-48,0,1,13,new Color(.48f,.39f,.29f));
            Graphic<Image>(g,"Stripe",-83,0,3,23,Mark[i]);
            Label(g,Roman[i],-65,12,gold);Tags[i]=Label(g,Idle[i],17,14,new Color(.99f,.948f,.83f));
            line.SetActive(false);
        }
    }
    internal static void Hide(){sigils?.Hide();if(root!=null&&root.activeSelf)root.SetActive(false);}
    internal static void Place(Camera cam,Body?[] actors,Snapshot snap,PuppetFactory factory,EntityService entities){
        try{
            if(Board.InMenu||results||cam==null||!cam.isActiveAndEnabled){Hide();return;}
            if(root==null)Build();
            if(!root!.activeSelf)root.SetActive(true);
            int w=Screen.width,h=Screen.height;
            float s=Math.Clamp(h/1220f,.91f,1.79f);int used=0;
            sigils??=new Orders();bool draw=sigils.Begin();
            for(int i=0;i<3;i++){
                var node=nodes[i]!;
                int lane=i==0?0:i==1?2:1;
                bool on=(snap.Powers&(1<<lane))!=0;
                Vector3 origin;
                if(i<2){
                    var a=actors[i];
                    if(a==null||!a.Showing){node.gameObject.SetActive(false);continue;}
                    origin=a.Origin;
                }else{
                    var id=snap.Lion.Model>0?snap.Lion.Model:snap.Lion.Unit;
                    var table=factory._modelFactory?.EntityIdToModelInstance;
                    if(id<=0||table==null||!table.TryGetValue(id,out var model)||model==null||
                       !entities.TryGetEntityInfo(id,out _,out var slot,out var identifier)||(int)slot!=5||
                       identifier==null||!identifier.Contains("_spm_primarch_lion",StringComparison.Ordinal)||
                       !Projection.VisibleEnemy(entities,id)||model.transform==null||!model.transform.gameObject.activeInHierarchy){
                        node.gameObject.SetActive(false);continue;
                    }
                    origin=model.transform.position;
                }
                // Bind to the feet, not the oscillating head. Allow for the game's
                // team icon above the health bar as well as the folded wing wrist.
                Vector3 v=cam.WorldToViewportPoint(origin+new Vector3(0,4.17f,0));
                if(v.z<=0||v.x<.015f||v.x>.985f||v.y<.048f||v.y>.937f){node.gameObject.SetActive(false);continue;}
                var text=on?Active[i]:Idle[i];
                if(Tags[i]!.text!=text){Tags[i]!.text=text;Tags[i]!.color=on?Mark[i]:new Color(.99f,.948f,.83f);}
                if(draw){
                    var basePos=cam.WorldToViewportPoint(origin);
                    var step=cam.WorldToViewportPoint(origin+new Vector3(0,3.15f,0));
                    float radius=Math.Clamp((step.y-basePos.y)*h*.68f,15*s,121*s);
                    if(basePos.y>.155f)sigils.Draw(w*basePos.x,h*basePos.y,radius,lane,on);
                }
                var at=new Vector2(MathF.Round(v.x*w),MathF.Round(v.y*h+83*s));
                for(int step=0;step<3;step++)for(int j=0;j<used;j++){
                    if(Math.Abs(at.x-placed[j].x)<171*s&&Math.Abs(at.y-placed[j].y)<24*s)at.y=placed[j].y+25*s;
                }
                if(at.y>h-86*s||at.y<172*s||at.x<88*s||at.x>w-88*s){node.gameObject.SetActive(false);continue;}
                placed[used++]=at;node.localScale=new Vector3(s,s,1);node.anchoredPosition=at;
                if(!node.gameObject.activeSelf)node.gameObject.SetActive(true);
            }
            if(draw)sigils.End();
        }catch(Exception ex){
            Atelier.Badges=false;Atelier.Warn("TG5 nameplates disabled. "+ex.Message);Destroy();
        }
    }
    internal static void Destroy(){
        results=false;sigils?.Dispose();sigils=null;Coords.Destroy(root);Coords.Destroy(font);root=null;font=null;
        for(int i=0;i<3;i++){nodes[i]=null;Tags[i]=null;}
    }
}
