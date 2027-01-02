using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Il2CppInterop.Runtime;
using UObj=UnityEngine.Object;
using Label=UnityEngine.UI.Text;

namespace ChaosGuard {
internal static class Board {
    private static volatile Frame? view;
    internal static volatile int Now;
    internal static void Publish(Frame? f){view=f;}
    private static Frame? drawn;
    private static Font? font,heading;
    private static Texture2D? sheet;
    private static int sprites;
    private static readonly List<RawImage> pictures=new();
    private static GameObject? root;
    private static readonly List<Image> panels=new();
    private static readonly List<Label> captions=new();
    private static readonly List<(Rect zone,int key)> hits=new();
    private static bool collapsed,archive;
    private static int count,images,labels,pressed,sent,errors,hover,previousSecond,lastWidth,lastHeight;
    private static float scale,x0,y0;
    private const int Back=0x131B21, Edge=0x806747, Light=0xF5EAD6, Brass=0xFFDC88, Gray=0xE3DFD8, Seal=0xFF8973;
    private static readonly int[] ink={0xC9EBFA,0xFFBFAC,0xFAD698};
    private static readonly int[] quality={0xEFECE1,0xF0D5FF,0xFFE093};
    internal static Frame? Current=>view;
    internal static bool IsPanelOpen=>archive||(!collapsed&&view!=null&&view.Hand.Length>0);
    internal static bool InMenu {get;private set;}
    internal static void Menu(bool visible){
        if(!DraftPlugin.Active||visible==InMenu)return;
        InMenu=visible;
        pressed=hover=0;
        previousSecond=-1;
        OathPointer.Reset();
        if(visible&&root!=null)root.SetActive(false);
        OathStatus.Menu(visible);
        DraftPlugin.Info("C30 menu "+(visible?"opened":"closed")+".");
    }
    internal static bool CanHover=>!InMenu&&view!=null&&root!=null&&root.activeInHierarchy;
    internal static bool Covers(Vector2 p) {
        if(drawn==null||view==null)return false;
        if(archive||(!collapsed&&drawn.Hand.Length!=0))return RectAt(0,0,1080,426).Contains(p);
        foreach(var hit in hits)if(hit.zone.Contains(p))return true;
        return false;
    }
    internal static Texture2D? Atlas=>sheet;
    internal static Font? Face=>font;
    internal static int Glyph(Card c)=>c.Key switch {
        "Heart"=>0, "Armour"=>1, "Shield" or "Veil" or "Aegis"=>2, "Grace" or "Halo"=>3,
        "Pierce" or "Rounds"=>4, "Fang" or "Fury" or "Rain"=>5, "Storm" or "Wrath"=>6,
        "Mend" or "Rite" or "Oil" or "Censer"=>7, "Supply" or "Cache"=>8, "Core" or "Flux"=>9,
        "Cog"=>15, "Forge"=>10,"Recovery"=>14,"Cross" or "Gamble"=>13,
        "UD" or "UG" or "UK" or "UP" or "UL" or "UO" or "UW" or "UX" or "UU"=>12, _=>11
    };
    private static Color Col(int rgb,float alpha=1)=>new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,alpha);
    private static Rect RectAt(float x,float y,float w,float h)=>new Rect(Mathf.Round(x0+scale*x),Mathf.Round(y0+scale*y),Mathf.Round(w*scale),Mathf.Round(h*scale));
    // Unity components and textures must be created on the presentation thread.
    // Queue only after the requested scenario has passed all slot checks.
    private static int uiThread, warm;
    internal static void SetUiThread()=>uiThread=Environment.CurrentManagedThreadId;
    internal static void RequestWarmup(){
        System.Threading.Interlocked.Exchange(ref warm,1);
        if(Environment.CurrentManagedThreadId==uiThread)Warmup("load");
    }
    private static void Warmup(string source){
        if(System.Threading.Interlocked.Exchange(ref warm,0)==0)return;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        try{
            Vox.Prime();
            long radio=clock.ElapsedMilliseconds;
            if(root==null){
                panels.Clear();captions.Clear();pictures.Clear();Build();root!.SetActive(false);
            }
            DraftPlugin.Info($"C30 preloaded on {source}: voice {radio} ms, cards {clock.ElapsedMilliseconds-radio} ms.");
        }catch(Exception e){
            // Keep gameplay alive and let the ordinary lazy path try again.
            try{if(root!=null)UObj.Destroy(root);root=null;}catch{}
            DraftPlugin.Warn("C30 drawing will initialise on demand. "+e.Message);
        }
    }
    private static void Build() {
        root=new GameObject("C30 | Player draft",Il2CppType.Of<RectTransform>(),Il2CppType.Of<Canvas>());
        UObj.DontDestroyOnLoad(root);
        // Hit-test only the actual card panel and buttons. The minimap and
        // battlefield outside the panel remain available while drafting.
        root.AddComponent<GraphicRaycaster>();
        var canvas=root.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
        font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",22);
        if(font!=null)UObj.DontDestroyOnLoad(font);
        sheet=Art.Load("Reliquary");
        try{
            heading=Font.CreateDynamicFontFromOSFont("STZhongsong",26);
            if(heading!=null&&heading!=font&&!heading.HasCharacter('圣')){
                UObj.Destroy(heading);heading=null;
            }
            if(heading!=null)UObj.DontDestroyOnLoad(heading);
        }catch{heading=null;}
        DraftPlugin.Info("C30 draw surface "+Screen.width+"x"+Screen.height+" font="+font?.name+" artwork="+(sheet!=null));
    }
    private static T Element<T>(List<T> pool,int index,Rect at,int rgb,float alpha) where T:Graphic {
        T? node=index<pool.Count?pool[index]:null;
        if(node==null) {
            var go=new GameObject("Plateau "+count,Il2CppType.Of<RectTransform>());
            go.transform.SetParent(root!.transform,false);
            node=go.AddComponent<T>();
            node.raycastTarget=false;
            var rt=go.GetComponent<RectTransform>();
            rt.pivot=rt.anchorMin=rt.anchorMax=new Vector2(0,1);
            if(index<pool.Count)pool[index]=node;else pool.Add(node);
        }
        var t=node.rectTransform;
        // Draw order, including reused labels, must match this exact layout.
        t.SetSiblingIndex(count++);
        t.anchoredPosition=new Vector2(at.x,-at.y);
        t.sizeDelta=new Vector2(at.width,at.height);
        node.color=Col(rgb,alpha);
        node.gameObject.SetActive(true);
        return node;
    }
    private static void Box(float x,float y,float w,float h,int color,float alpha=1){
        if(w>0&&h>0)Element(panels,images++,RectAt(x,y,w,h),color,alpha);
    }
    private static void Border(float x,float y,float w,float h,int frame,int core,float a=1){
        Box(x,y,w,h,frame);Box(x+1,y+1,w-2,h-2,core,a);
    }
    private static void Text(float x,float y,float w,float h,string s,int size,int color=Light,bool center=false,bool bold=false){
        Typeset(x+1.15f,y+1.3f,w,h,s,size,0x111114,center,bold);
        Typeset(x,y,w,h,s,size,color,center,bold);
    }
    private static void Typeset(float x,float y,float w,float h,string s,int size,int color,bool center,bool bold){
        var label=Element(captions,labels++,RectAt(x,y,w,h),color,1);
        label.font=bold&&heading!=null?heading:font;label.text=s;
        label.supportRichText=false;label.horizontalOverflow=HorizontalWrapMode.Overflow;
        label.verticalOverflow=VerticalWrapMode.Overflow;
        label.fontSize=Math.Max(8,Mathf.RoundToInt(size*scale));
        label.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        label.fontStyle=bold&&heading==null?FontStyle.Bold:FontStyle.Normal;
    }
    private static bool Hot(int key,float x,float y,float w,float h) {
        hits.Add((RectAt(x,y,w,h),key));
        return hover==key;
    }
    private static void Stamp(float sx,float sy,float sw,float sh,float x,float y,float w,float h,int tint=0xFFFFFF) {
        if(sheet==null){Border(x,y,w,h,Edge,Back);return;}
        var image=Element(pictures,sprites++,RectAt(x,y,w,h),tint,1);
        image.texture=sheet;
        image.raycastTarget=sy==0||sy==704;
        image.uvRect=new Rect((sx+.25f)/1080,(1024-sy-sh+.25f)/1024,(sw-.5f)/1080,(sh-.5f)/1024);
    }
    private static void Button(int key,float x,float y,float w,string s,bool enabled=true,bool red=false){
        bool hot=enabled&&Hot(key,x,y,w,40);
        int index=!enabled?2:red?hot?4:3:hot?1:0;
        Stamp(213*index,704,210,40,x,y,w,40);
        Text(x+6,y-1,w-12,40,s,w<125?16:17,hot?Light:enabled?0xF0E1BA:0x999689,true);
    }
    private static string Stack(int count)=>count>=8?count+" · 满":count+" / "+(count<4?"4":"8");
    private static string Hint(Card c,int n) {
        if(n>=8)return "两阶誓约均已激活";
        var target=Card.Path(c.School,n<4?4:8);
        return (n==3||n==7?"本次可达成    ":"再选 "+((n<4?4:8)-n)+" 次    ")+target.Effect;
    }
    private static void Panel(){
        // The atlas itself supplies a translucent plate. Never lay a second solid rectangle beneath it.
        Stamp(0,0,1080,426,0,0,1080,426);
        if(sheet!=null)Stamp(678,754,390,90,426,-27,228,53);
    }
    private static void Pick(Frame f,Card c,int i) {
        int x=30+i*344,y=79,w=332,h=262;
        bool hot=Hot(i+1,x,y,w,h);
        int rank=quality[c.Grade],accent=ink[c.School];
        if(hot)y-=3;
        Stamp(336*c.School,432,332,262,x,y,w,h);
        if(sheet!=null)Stamp(Glyph(c)*62,941,56,56,x+138,y+11,56,56);
        if(hot){
            Box(x+6,y+6,w-12,h-12,0xE8BC5C,.075f);
            for(int a=0;a<2;a++)for(int b=0;b<2;b++){
                Box(x+(a==0?15:w-64),y+(b==0?2:h-4),49,2,Brass);
                Box(x+(a==0?2:w-4),y+(b==0?16:h-49),2,33,Brass);
            }
        }
        Text(x+17,y+15,114,30,Card.Factions[c.School]+"  "+Stack(f.Counts[c.School]),15,accent,true);
        Text(x+213,y+15,101,30,c.Mode=="U"?"援军":Card.Rarity[c.Grade],15,rank,true);
        Text(x+10,y+76,w-20,39,c.Name,25,0xFFF5DD,true,true);
        Text(x+10,y+120,w-20,30,c.Effect,c.Effect.Length>17?16:18,Brass,true);
        Text(x+10,y+147,w-20,26,c.Duration,14,Gray,true);
        Text(x+8,y+181,w-16,26,c.Story,15,0xF0E9D9,true,true);
        var line=Hint(c,f.Counts[c.School]);
        Text(x+10,y+218,w-20,26,line,line.Length>21?13:14,accent,true);
    }
    private static void Cards(Frame f,int secs) {
        Panel();
        Text(51,24,268,40,"第 "+f.Wave+" 波已守住   /   "+"ABCD"[f.Id-1]+" 号位",17,0xF5EEDE);
        Text(445,22,190,44,"战地圣物",27,0xF7DFAB,true,true);
        Text(793,23,139,41,"剩余 "+secs+" 秒",17,secs<=5?Seal:Brass,true);
        Button(5,934,25,108,"收起");
        for(int i=0;i<3;i++)Pick(f,f.Hand[i],i);
        Text(48,353,571,28,"常驻圣物   "+f.Kept.Length+" / "+f.Limit+"      ·      本局上限 5",16,0xEAD4A2);
        Text(48,377,571,25,sent>Now?"已提交，等待对局确认…":"点击卡面领取。超时只选增益，援军须手动征调。",14,sent>Now?Brass:0xE7E5DF);
        Button(6,651,355,165,"查看誓约");
        Button(4,828,355,215,f.Reroll?"重新抽取    × "+f.Rolls:f.Rolls==0?"重抽次数已用尽":"本轮已重抽",f.Reroll,true);
        Box(29,403,1022,3,0x403830);
        Box(29,403,1022*Mathf.Clamp01((f.End-Now)/(float)Math.Max(1,f.End-f.Start)),3,secs<=5?Seal:0xD7AF67);
    }
    private static void Archive(Frame f,int secs) {
        Panel();
        Text(52,24,261,40,"第 "+f.Wave+" 波已守住   /   "+"ABCD"[f.Id-1]+" 号位",17,0xF5EEDE);
        Text(445,22,190,44,"我的誓约",27,0xF7DFAB,true,true);
        Button(6,813,25,228,f.Hand.Length!=0?"返回选牌    "+secs+" 秒":"返回战场",true,true);
        for(int path=0;path<3;path++) {
            int x=30+344*path;
            int n=f.Counts[path];
            Stamp(336*path,432,332,262,x,79,332,262);
            Text(x+17,94,114,30,Card.Factions[path],16,ink[path],true);
            Text(x+212,94,100,30,Stack(n),16,ink[path],true);
            for(int step=4;step<=8;step+=4) {
                var c=Card.Path(path,step);
                int y=step==4?153:254;
                Text(x+10,y,312,40,(n>=step?"已达成   ":step+" 枚   ")+c.Name,20,n>=step?Brass:Light,true,true);
                Text(x+12,y+48,308,26,c.Effect,15,n>=step?Brass:Gray,true);
                if(step==4)for(int j=0;j<8;j++)Box(x+64+26*j,y+80,21,4,j<n?ink[path]:0x393739);
            }
        }
        string items=string.Join("    ",f.Kept.Select(c=>c.Name));
        Text(39,351,993,26,"常驻 "+f.Kept.Length+" / "+f.Limit+"      "+(items.Length==0?"尚未领取":items),16,Light);
        string last=f.Recent==null?"第 6、11、15 波各解锁一个常驻格。":f.Recent.Info+"     ·     "+(f.Recent.Mode=="W"&&f.Hand.Length>0?"效果已结束":f.Recent.Duration);
        Text(39,378,990,25,(f.Recent==null?"常驻栏位     ":"上次获得     ")+last,15,Brass);
    }
    private static void Render(Frame f,int secs) {
        if(root==null){panels.Clear();captions.Clear();pictures.Clear();Build();}
        root!.SetActive(true);
        count=images=labels=sprites=0;hits.Clear();
        previousSecond=secs;lastWidth=Screen.width;lastHeight=Screen.height;
        scale=Mathf.Clamp(Mathf.Min(lastWidth/1640f,lastHeight/920f),.3f,4f);
        x0=(lastWidth-1080*scale)/2f;y0=lastHeight*.115f;
        if(archive)Archive(f,secs);
        else if(f.Hand.Length>0){
            if(collapsed)Button(5,434,0,212,"战利品三选一    "+secs+" 秒");
            else Cards(f,secs);
        }else{
            Button(6,f.Wave==29?1070:925,-52,158,"我的誓约  ·  "+f.Wave);
            if(Now<f.SummaryUntil&&f.Recent!=null){
                Stamp(0,754,660,90,210,3,660,90);
                Text(273,f.Bonus==null?23:9,534,42,f.Recent.Info+"   ·   "+f.Recent.Duration,16,Light,true);
                if(f.Bonus!=null)Text(273,45,534,31,"誓约达成   "+f.Bonus.Info,15,Brass,true);
            }
        }
        for(int i=sprites;i<pictures.Count;i++)pictures[i].gameObject.SetActive(false);
        for(int i=images;i<panels.Count;i++)panels[i].gameObject.SetActive(false);
        for(int i=labels;i<captions.Count;i++)captions[i].gameObject.SetActive(false);
    }
    internal static void Hide(){
        Aftermath.ClearVisuals();SelectionPicture.Clear();
        System.Threading.Interlocked.Exchange(ref warm,0);
        OathPointer.Reset();
        OathStatus.Close();
        Arsenal.Close();ChiefHud.Close();Vox.Close();Now=0;
        InMenu=false;view=null;drawn=null;hits.Clear();errors=0;hover=pressed=sent=0;
        collapsed=archive=false;
        if(root!=null){root.SetActive(false);UObj.Destroy(root);root=null;}
        if(heading!=null&&heading!=font)UObj.Destroy(heading);
        heading=null;
        if(font!=null){UObj.Destroy(font);font=null;}
        if(sheet!=null){UObj.Destroy(sheet);sheet=null;}
        panels.Clear();captions.Clear();pictures.Clear();
    }
    internal static void Gui(KingArt.Cameras.RTS.RTSCamera __instance){
        if(System.Threading.Volatile.Read(ref warm)!=0)Warmup("camera");
        Arsenal.Frame();ChiefHud.Frame();Vox.Frame();SelectionPicture.Frame();
        if(InMenu)return;
        OathStatus.Draw();
        var f=view;
        if(f==null||Now<f.Start) {
            if(drawn!=null){drawn=null;hits.Clear();if(root!=null)root.SetActive(false);}
            return;
        }
        if(errors>5)return;
        try{
            int secs=f.Hand.Length==0?(Now<f.SummaryUntil?1:0):Math.Max(0,(f.End-Now+15)/16);
            if(!ReferenceEquals(f,drawn)) {
                if(f.Wave!=drawn?.Wave||f.Start!=drawn?.Start){collapsed=false;archive=false;}
                if(f.Hand.Length==0)archive=false;
                pressed=0;sent=0;hover=0;
                Render(f,secs);drawn=f;return;
            }
            bool change=previousSecond!=secs||lastWidth!=Screen.width||lastHeight!=Screen.height;
            if(sent>0&&Now>=sent){sent=0;change=true;}
            var m=Mouse.current;
            if(m!=null&&Application.isFocused){
                var p=m.position.ReadValue();
                p.y=Screen.height-p.y;
                int key=0;
                foreach(var hit in hits)if(hit.zone.Contains(p)){key=hit.key;break;}
                if(key!=hover){hover=key;change=true;}
                if(m.leftButton.wasPressedThisFrame)pressed=key;
                if(m.leftButton.wasReleasedThisFrame){
                    int release=key==pressed?key:0;pressed=0;
                    if(release==5)collapsed=!collapsed;
                    else if(release==6)archive=!archive;
                    else if(release>=1&&release<=4&&sent<=Now) {
                        sent=Now+24;DraftPlugin.Send(f.Requests[release-1]);
                    }
                    if(release>0){change=true;hover=0;}
                }
            }else pressed=0;
            if(change)Render(f,secs);
        }catch(Exception ex){if(++errors<=3)DraftPlugin.Error("Display error. "+ex);}
    }
}
}
