using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;
namespace PrimarchAtelier;

// Screen-space labels have no raycaster or clickable region. They never take selection focus.
internal static class Names {
    private static GameObject? root;
    private static bool results;
    // The game retains the camera's last position under the outcome modal.
    // Turn off this overlay at the UI handoff, including when camera updates stop.
    internal static void Results(){
        TrialCards.Stop();
        if(results||root==null)return;
        results=true;
        try{Hide();Atelier.Info("PT1 nameplates off for results.");}catch(Exception ex){Atelier.Warn("PT1 result overlay "+ex.Message);}
    }
    private static Font? font;
    private static readonly RectTransform?[] nodes=new RectTransform?[3];
    private static readonly Vector2[] placed=new Vector2[3];
    private static readonly string[] Roman={"XIII","IX","V"};
    private static readonly string[] Name={"基里曼","圣吉列斯","察合台可汗"};
    private static readonly Color[] Mark={new Color(.37f,.69f,1f),new Color(.97f,.32f,.28f),new Color(.92f,.86f,.73f)};
    private static readonly Color gold=new Color(.89f,.724f,.438f,.95f);
    private static T Graphic<T>(Transform parent,string key,float x,float y,float w,float h,Color color)where T:UnityEngine.UI.Graphic{
        var o=new GameObject(key,Il2CppType.Of<RectTransform>());
        var rt=o.GetComponent<RectTransform>();rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(w,h);
        T g=o.AddComponent<T>();g.raycastTarget=false;g.color=color;return g;
    }
    private static void Label(Transform parent,string text,int x,int size,Color c){
        var t=Graphic<Text>(parent,text,x,.5f,91,21,c);
        t.text=text;t.font=font;t.fontSize=size;t.alignment=TextAnchor.MiddleCenter;
        t.supportRichText=false;t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;
    }
    private static void Build(){
        root=new GameObject("PT1 | Nameplates",Il2CppType.Of<RectTransform>(),Il2CppType.Of<Canvas>());
        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=55;
        font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",16);
        if(font==null)throw new InvalidOperationException("Chinese font unavailable.");
        for(int i=0;i<3;i++){
            var line=new GameObject("PT1 "+Name[i],Il2CppType.Of<RectTransform>());
            var g=line.GetComponent<RectTransform>();nodes[i]=g;g.SetParent(root.transform,false);
            g.anchorMin=g.anchorMax=new Vector2(0,0);g.pivot=new Vector2(.5f,.5f);g.sizeDelta=new Vector2(125,24);
            Graphic<Image>(g,"Back",0,0,118,23,new Color(.045f,.064f,.088f,.88f));
            Graphic<Image>(g,"Trim",0,-11,118,1,gold);
            Graphic<Image>(g,"Line",-28,0,1,13,new Color(.48f,.39f,.29f));
            Graphic<Image>(g,"Stripe",-59,0,3,23,Mark[i]);
            Label(g,Roman[i],-43,12,gold);Label(g,Name[i],15,14,new Color(.99f,.948f,.83f));
            line.SetActive(false);
        }
    }
    internal static void Hide(){if(root!=null&&root.activeSelf)root.SetActive(false);}
    internal static void Place(Camera cam,Body?[] actors){
        try{
            if(results||cam==null||!cam.isActiveAndEnabled){Hide();return;}
            if(root==null)Build();
            if(!root!.activeSelf)root.SetActive(true);
            int w=Screen.width,h=Screen.height;
            float s=Math.Clamp(h/1220f,.91f,1.79f);int used=0;
            for(int i=0;i<3;i++){
                var node=nodes[i]!;var a=actors[i];
                if(a==null||!a.Showing){node.gameObject.SetActive(false);continue;}
                // Bind to the feet, not the oscillating head. Allow for the game's
                // team icon above the health bar as well as the folded wing wrist.
                Vector3 v=cam.WorldToViewportPoint(a.Origin+new Vector3(0,4.17f,0));
                if(v.z<=0||v.x<.015f||v.x>.985f||v.y<.048f||v.y>.937f){node.gameObject.SetActive(false);continue;}
                var at=new Vector2(MathF.Round(v.x*w),MathF.Round(v.y*h+83*s));
                for(int step=0;step<2;step++)for(int j=0;j<used;j++){
                    if(Math.Abs(at.x-placed[j].x)<120*s&&Math.Abs(at.y-placed[j].y)<24*s)at.y=placed[j].y+25*s;
                }
                if(at.y>h-86*s||at.y<172*s||at.x<65*s||at.x>w-65*s){node.gameObject.SetActive(false);continue;}
                placed[used++]=at;node.localScale=new Vector3(s,s,1);node.anchoredPosition=at;
                if(!node.gameObject.activeSelf)node.gameObject.SetActive(true);
            }
        }catch(Exception ex){
            Atelier.Badges=false;Atelier.Warn("PT1 nameplates disabled. "+ex.Message);Destroy();
        }
    }
    internal static void Destroy(){
        results=false;Coords.Destroy(root);Coords.Destroy(font);root=null;font=null;
        for(int i=0;i<3;i++)nodes[i]=null;
    }
}
