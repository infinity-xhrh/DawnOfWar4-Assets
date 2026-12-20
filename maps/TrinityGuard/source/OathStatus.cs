using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime;
using KingArt.BattleLib.Entities;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.UI.DataBindingItems.InGameHud.InfoCard;
using Assets.Code.UI.com.kingart.dow.ui.MVVM;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UObj=UnityEngine.Object;
using Label=UnityEngine.UI.Text;
namespace TrinityGuard;

// All work belongs to the local presentation. A badge is a non-interactive child of
// the game's own rect. It moves and clips with its parent instead of guessing screen
// coordinates. Badges never become in-game statuses or create network commands.
internal static class OathStatus {
    private sealed class Badge {
        internal RectTransform Parent=null!;
        internal RawImage Icon=null!;
        internal Canvas? Canvas;
        internal int Mark,Tone=-1;
        internal bool Detail;
    }
    private static readonly Dictionary<IntPtr,Badge> badges=new();
    private static readonly List<IntPtr> stale=new();
    private static int generation,detailEntity,detailFrame,errors,lastFrame=-1;
    private static RectTransform? portrait,context,viewport;
    private static float nextGroup;
    private static bool selected,barSeen,detailSeen,tooltipSeen;
    private static bool reviewed,portraitSeen;
    #if OATH_TEST
    private static int nextReport;
    #endif

    internal static void Menu(bool visible){
        if(visible&&popup!=null)popup.SetActive(false);
        foreach(var badge in badges.Values)if(badge.Icon!=null)badge.Icon.enabled=!visible;
        nextGroup=0;
    }
    private static bool Active=>!Board.InMenu&&Board.Current!=null&&Board.Atlas!=null&&Board.Face!=null&&errors<8;
    private static void Warn(string key,Exception ex){
        if(++errors<=4)DraftPlugin.Warn("TG5 status "+key+" "+ex);
    }
    internal static void Setup(Harmony h) {
        void After(Type type,string name,string handler) {
            var method=AccessTools.Method(type,name)??throw new MissingMethodException(type.Name,name);
            h.Patch(method,postfix:new HarmonyMethod(typeof(OathStatus),handler));
        }
        After(typeof(UnitCardModuleViewModel),"Update",nameof(Bar));
        After(typeof(SelectedEntityContextMenuViewModel),"UpdateInfo",nameof(Detail));
        After(typeof(ContextMenuAnimatedPortraitBinding),"OnUpdate",nameof(Portrait));
        After(typeof(InfoCardViewModel),"RefreshSelection",nameof(Selected));
        DraftPlugin.Info("TG5 local unit badges ready.");
    }
    private static void Selected(InfoCardViewModel __instance){
        if(Board.Current==null||__instance==null)return;
        try {
            if((int)__instance._battleSlotId!=5)return;
            var state=System.Threading.Volatile.Read(ref Figures.Atelier.Published);
            if(state==null)return;
            int entity=__instance._mainSelectionEntityId;
            if(entity<=0)return;
            bool Is(Figures.Identity info)=>info.Unit==entity||info.Model==entity;
            if(Is(state.Actors[0])){
                __instance.EntityName="罗伯特·基里曼";
                __instance.EntityRole="极限战士原体 · 战术统御";
                __instance.EntityDescription="本人和左路部队穿甲 +1。入场 4 秒后下令，之后每 24 秒齐射 8 秒，射速 +50%，技能冷却速度 +30%。击倒原体解除。";
            }else if(Is(state.Lion)){
                __instance.EntityName="莱昂·艾尔庄森";
                __instance.EntityRole="暗黑天使原体 · 帝皇之盾";
                __instance.EntityDescription="本人和中路部队护甲 +1。入场举盾 10 秒，生命降至 65% 和 30% 时各可再举盾 12 秒，承伤降低 20%。击倒原体解除。";
            }else if(Is(state.Actors[1])){
                __instance.EntityName="圣吉列斯";
                __instance.EntityRole="圣血天使原体 · 赤红之翼";
                __instance.EntityDescription="本人和右路部队近战伤害强化。每次突进 6 秒，移速 +3，间隔 14 秒。半血后间隔减至 7 秒。击倒原体解除。";
            }
        }catch(Exception e){Warn("selection",e);}
    }
    private static void Portrait(ContextMenuAnimatedPortraitBinding __instance){
        if(!Active)return;
        try {
            var image=__instance.TargetImage;
            if(image!=null&&image.gameObject.activeInHierarchy){
                portrait=image.rectTransform;
                if(!portraitSeen){portraitSeen=true;DraftPlugin.Info($"TG5 portrait rect {portrait.rect.width}x{portrait.rect.height}.");}
            }
        }catch(Exception e){Warn("portrait",e);}
    }
    private static void Detail(SelectedEntityContextMenuViewModel __instance){
        if(!Active)return;
        try{
            var ui=__instance.InfoCardModule;
            var f=Board.Current;
            selected=false;
            if(f==null||ui==null)return;
            var id=ui._mainSelectionEntityId;
            var kind=ui._entityType;
            context=__instance._contextMenuRectTransform;
            if(id<=0||!ui.ShowInfoCard||(int)ui._battleSlotId!=f.Id)return;
            if(kind!=EntityType.Unit&&kind!=EntityType.Model&&kind!=EntityType.Vehicle)return;
            detailEntity=id;detailFrame=Time.frameCount;selected=true;
            if(!detailSeen){
                DraftPlugin.Info($"TG5 local detail id={id} slot={f.Id} {kind}, root={context!=null}.");
                detailSeen=true;
            }
        }catch(Exception e){Warn("detail",e);}
    }
    private static void Bar(UnitCardModuleViewModel __instance){
        if(!Active)return;
        try {
            float now=Time.unscaledTime;
            if(now<nextGroup)return;
            nextGroup=now+.14f;
            var f=Board.Current;if(f==null)return;
            if((int)__instance._owningBattleSlot!=f.Id)return;
            generation++;
            viewport=__instance.ViewportTransform;
            int items=0,rects=0;
            void Scan(UnitCardQuickSelectionViewModel? group){
                if(group==null)return;
                var units=group.Units;if(units==null)return;
                for(int k=0;k<units.Count;k++){
                    var item=units[k]?.TryCast<UnitCardViewModel>();
                    if(item==null||item.EntityId<=0||(int)item.BattleSlotId!=f.Id)continue;
                    items++;
                    var rt=item.RectTransform;
                    if(rt==null||!rt.gameObject.activeInHierarchy||rt.rect.width<=1||rt.rect.height<=1)continue;
                    rects++;
                    Attach(rt,false,f);
                }
            }
            Scan(__instance.UnitUnGroups);
            var all=__instance.UnitGroups;
            if(all!=null)for(int j=0;j<all.Count;j++)Scan(all[j]);
            if(rects>0&&!barSeen){
                barSeen=true;DraftPlugin.Info($"TG5 unit bar attached {rects}/{items}, slot={f.Id}.");
            }
#if OATH_TEST
            if(rects==0&&nextReport++<2){
                DraftPlugin.Info($"TG5 unit bar diagnostic items={items} rects={rects} viewport={viewport!=null} groups={all?.Count}.");
                if(viewport!=null)Describe(viewport,0);
            }
#endif
            stale.Clear();
            foreach(var kv in badges)if(!kv.Value.Detail&&kv.Value.Mark!=generation)stale.Add(kv.Key);
            foreach(var id in stale)Remove(id);
        }catch(Exception ex){Warn("unit bar",ex);}
    }
#if OATH_TEST
    private static void Describe(RectTransform rt,int depth){
        if(depth>5)return;
        DraftPlugin.Info($"TG5 rect d{depth} {rt.name} size={rt.rect.width}x{rt.rect.height} children={rt.childCount}.");
        for(int j=0;j<Math.Min(2,rt.childCount);j++){
            var r=rt.GetChild(j).TryCast<RectTransform>();
            if(r!=null)Describe(r,depth+1);
        }
    }
#endif
    private static void Remove(IntPtr id){
        if(!badges.Remove(id,out var item))return;
        if(item.Icon!=null){item.Icon.gameObject.SetActive(false);UObj.Destroy(item.Icon.gameObject);}
    }
    private static void Paint(Badge badge,Frame f){
        if(badge.Icon==null)return;
        if(badge.Tone==f.Ledger.Tone&&badge.Icon.texture==Board.Atlas)return;
        badge.Icon.texture=Board.Atlas;badge.Tone=f.Ledger.Tone;
        badge.Icon.uvRect=UV(708+86*badge.Tone,850,80,80);
        badge.Icon.color=Color.white;
    }
    private static Rect UV(float x,float y,float w,float h)=>new Rect((x+.25f)/1080,(1024-y-h+.25f)/1024,(w-.5f)/1080,(h-.5f)/1024);
    private static void Attach(RectTransform rt,bool isDetail,Frame f) {
        IntPtr key=rt.Pointer;
        if(!badges.TryGetValue(key,out var badge)||badge.Icon==null||badge.Parent!=rt){
            Remove(key);
            var go=new GameObject("Oath | Seal",Il2CppType.Of<RectTransform>());
            var rect=go.GetComponent<RectTransform>();
            rect.SetParent(rt,false);
            var paint=go.AddComponent<RawImage>();paint.raycastTarget=false;
            badge=new Badge{Icon=paint,Detail=isDetail,Parent=rt,Canvas=rt.GetComponentInParent<Canvas>()?.rootCanvas};
            badges.Add(key,badge);
            float w=rt.rect.width,h=rt.rect.height;
            float r=isDetail?Math.Clamp(w*.17f,46f,74f):Math.Clamp(w*.49f,22f,62f);
            if(isDetail){
                rect.pivot=rect.anchorMin=rect.anchorMax=new Vector2(1,1);
                rect.anchoredPosition=new Vector2(-6,-3);
            }else{
                rect.pivot=rect.anchorMin=rect.anchorMax=new Vector2(1,.5f);
                rect.anchoredPosition=new Vector2(0,-h*.077f);
            }
            rect.sizeDelta=new Vector2(r,r);
            if(!reviewed){
                reviewed=true;
                DraftPlugin.Info($"TG5 badge {(isDetail?"detail":"bar")} parent {rt.name} {w:F1}x{h:F1} seal {r:F1}.");
            }
        }
        badge.Mark=generation;Paint(badge,f);
    }
    private static bool Contains(RectTransform rt,Canvas? canvas,Vector2 pos){
        Camera? camera=null;
        if(canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay)camera=canvas.worldCamera;
        return RectTransformUtility.RectangleContainsScreenPoint(rt,pos,camera!);
    }
    internal static void Draw(){
        if(!Active){if(badges.Count>0||popup!=null)Close(Board.Current==null);return;}
        int frame=Time.frameCount;if(lastFrame==frame)return;lastFrame=frame;
        try{
            var f=Board.Current;if(f==null)return;
            bool showDetail=selected&&detailEntity>0&&frame-detailFrame<=3;
            RectTransform? holder=null;
            if(showDetail){
                if(portrait!=null&&portrait.gameObject.activeInHierarchy&&portrait.rect.width>=10)holder=portrait;
                else if(context!=null&&context.gameObject.activeInHierarchy)holder=context;
            }
            if(holder!=null)Attach(holder,true,f);
            bool hover=false,fromBar=false;
            var m=Mouse.current;
            bool check=m!=null&&Application.isFocused&&Board.CanHover&&Time.deltaTime>0;
            Vector2 pos=check?m!.position.ReadValue():Vector2.zero;
            stale.Clear();
            foreach(var pair in badges){
                var x=pair.Value;
                if(x.Parent==null||x.Icon==null||(x.Detail&&holder!=x.Parent)){
                    stale.Add(pair.Key);continue;
                }
                if(x.Tone!=f.Ledger.Tone)Paint(x,f);
                if(!check||hover||!x.Icon.gameObject.activeInHierarchy)continue;
                if(!x.Detail&&viewport!=null&&!Contains(viewport,x.Canvas,pos))continue;
                if(Contains(x.Icon.rectTransform,x.Canvas,pos)){hover=true;fromBar=!x.Detail;}
            }
            foreach(var id in stale)Remove(id);
            if(hover)Show(f,pos,fromBar);
            else if(popup!=null&&popup.activeSelf)popup.SetActive(false);
        }catch(Exception e){Warn("frame",e);}
    }

    private static GameObject? popup;
    private static RectTransform? panel;
    private static Frame? drawn;
    private static readonly List<Image> lines=new();
    private static readonly List<Label> words=new();
    private static readonly List<RawImage> art=new();
    private static int boxes,labels,pics;
    private static float scale;
    private const int Width=488;
    private static Color Ink(int c,float a=1)=>new Color(((c>>16)&255)/255f,((c>>8)&255)/255f,(c&255)/255f,a);
    private static T Node<T>(List<T> pool,int i,float x,float y,float w,float h,int color,float alpha=1)where T:Graphic {
        if(i>=pool.Count){
            var go=new GameObject("Oath | Detail",Il2CppType.Of<RectTransform>());
            go.transform.SetParent(panel!,false);
            var g=go.AddComponent<T>();g.raycastTarget=false;pool.Add(g);
        }
        var item=pool[i];
        var rt=item.rectTransform;rt.SetAsLastSibling();
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
        rt.anchoredPosition=new Vector2(Mathf.Round(x*scale),-Mathf.Round(y*scale));
        rt.sizeDelta=new Vector2(Mathf.Round(w*scale),Mathf.Round(h*scale));
        item.color=Ink(color,alpha);item.gameObject.SetActive(true);return item;
    }
    private static void RectAt(float x,float y,float w,float h,int c,float a=1)=>Node(lines,boxes++,x,y,w,h,c,a);
    private static void Text(string message,float x,float y,float w,float h,int size,int color,bool bold=false,TextAnchor anchor=TextAnchor.MiddleLeft){
        var t=Node(words,labels++,x,y,w,h,color);
        t.text=message;t.font=Board.Face;t.fontSize=Math.Max(9,Mathf.RoundToInt(size*scale));
        t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;t.alignment=anchor;
        t.supportRichText=false;t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;
    }
    private static void Icon(Rect uv,float x,float y,float size){
        var tex=Node(art,pics++,x,y,size,size,0xffffff);
        tex.texture=Board.Atlas;tex.uvRect=uv;
    }
    private static void Layout(OathLedger l) {
        if(popup==null){
            popup=new GameObject("Oath | Tooltip",Il2CppType.Of<RectTransform>(),Il2CppType.Of<Canvas>());
            var canvas=popup.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32100;
            var inner=new GameObject("Oath | Ledger",Il2CppType.Of<RectTransform>());
            panel=inner.GetComponent<RectTransform>();panel.SetParent(popup.transform,false);
            panel.pivot=panel.anchorMin=panel.anchorMax=new Vector2(0,0);
            lines.Clear();words.Clear();art.Clear();
        }
        int h=l.Height,w=Width;
        panel!.sizeDelta=new Vector2(w*scale,h*scale);
        boxes=labels=pics=0;
        RectAt(0,0,w,h,0x14171B,.87f);
        RectAt(1,1,w-2,2,0xB3A894);
        RectAt(1,h-3,w-2,2,0x796649);
        RectAt(1,3,1,h-6,0x948472);RectAt(w-2,3,1,h-6,0x948472);
        RectAt(4,4,w-8,43,0x4B4641,.64f);
        RectAt(6,47,w-12,1,0xA9916C);
        Icon(UV(708+86*l.Tone,850,80,80),12,7,36);
        Text(l.Header,54,6,276,36,20,0xF7E3B4,true);
        Text("已守住 "+l.Round+" / 20 波",302,7,168,36,15,0xE8DDC6,false,TextAnchor.MiddleRight);
        Text(l.Note,18,52,452,24,14,0xD9DAD8);
        int y=81;
        foreach(var r in l.Rows){
            int tint=r.Tag=="限时"?0xFFC385:r.Tag=="清波"?0xB8DCEA:r.Tag=="誓约"?0xFFE29E:0xEFE6D5;
            RectAt(14,y-2,460,1,0x9A958A,.30f);
            Icon(UV(Board.Glyph(r.Card)*62,941,56,56),17,y+2,27);
            Text(r.Tag,51,y,41,31,14,tint,true);
            Text(r.Card.Name,94,y,128,31,16,0xF7F1E2);
            Text(r.Text,214,y,255,31,r.Text.Length>16?14:16,r.Card.Key=="Gamble"?0xFFB18D:tint,false,TextAnchor.MiddleRight);
            y+=35;
        }
        if(l.Rows.Length==0){
            Text("选择常驻或限时圣物后，在此查看其加成。",18,y,452,30,16,0xF6E9CB);y+=35;
        }
        RectAt(12,y,464,1,0x8B785C);
        Text(l.Rows.Length>0?l.Expiry:"即刻治疗、物资和援军不计为持续增益。",18,y+3,455,29,14,0xEDCE91);
        for(int i=boxes;i<lines.Count;i++)lines[i].gameObject.SetActive(false);
        for(int i=labels;i<words.Count;i++)words[i].gameObject.SetActive(false);
        for(int i=pics;i<art.Count;i++)art[i].gameObject.SetActive(false);
    }
    private static void Show(Frame f,Vector2 pos,bool fromBar) {
        var l=f.Ledger;
        int w=Screen.width,h=Screen.height;
        float k=Math.Clamp(Math.Min(w/1570f,h/895f),.72f,2.9f);
        k=Math.Min(k,Math.Min((w-24f)/Width,(h-24f)/l.Height));
        if(k<=0)return;
        if(drawn!=f||popup==null||Math.Abs(scale-k)>.001f){
            scale=k;Layout(l);drawn=f;
        }
        if(!popup!.activeSelf)popup.SetActive(true);
        float width=Width*k,height=l.Height*k;
        float x=pos.x-width-21*k;
        if(x<8)x=pos.x+22*k;
        float y=pos.y+(fromBar?77:25)*k;
        if(fromBar)y=Math.Max(h*.144f,y);
        float left=Math.Clamp(x,8,w-width-8),bottom=Math.Clamp(y,8,h-height-8);
        panel!.anchoredPosition=new Vector2(Mathf.Round(left),Mathf.Round(bottom));
        if(!tooltipSeen){
            DraftPlugin.Info($"TG5 status hovered. P{l.Id} W{l.Round} entries={l.Rows.Length}, bounds={left:F0},{bottom:F0} {width:F0}x{height:F0}.");
            tooltipSeen=true;
        }
    }
    internal static void Close(bool reset=true){
        try{
            stale.Clear();stale.AddRange(badges.Keys);foreach(var i in stale)Remove(i);
            if(popup!=null){popup.SetActive(false);UObj.Destroy(popup);}
        }catch(Exception e){DraftPlugin.Warn("TG5 status cleanup "+e.Message);}
        badges.Clear();stale.Clear();words.Clear();lines.Clear();art.Clear();
        context=portrait=viewport=panel=null;popup=null;drawn=null;
        tooltipSeen=reviewed=barSeen=detailSeen=portraitSeen=selected=false;
        nextGroup=generation=detailFrame=detailEntity=0;
        lastFrame=-1;if(reset)errors=0;
#if OATH_TEST
        nextReport=0;
#endif
    }
}
