using System;
using System.Threading;
using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using HarmonyLib;
using KingArt.BattleLib.Entities;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.UI.DataBindingItems.InGameHud.InfoCard;
using Assets.Code.UI.com.kingart.dow.ui.MVVM;
using UnityEngine;
using UnityEngine.UI;

namespace PrimarchAtelier;

// Player-facing identity is presentation only. Card rectangles are recycled by the game.
// Never write a texture into an Image component belonging to the game.
internal static class TrialCards {
    private sealed class Tile {
        internal int Seen,Which=-1;
        internal RectTransform Parent=null!;
        internal RawImage Paint=null!;
    }
    private static readonly string[] heroes={"罗伯特·基里曼","圣吉列斯","察合台可汗"};
    private static readonly string[] legions={"XIII · 极限战士","IX · 圣血天使","V · 白色疤痕"};
    private static readonly string[] arms={"帝皇之剑与统御之手","赤红之刃与双翼","大汗弯刀与赤色战袍"};
    private static readonly Dictionary<IntPtr,Tile> strip=new();
    private static readonly List<IntPtr> remove=new();
    private static readonly Texture2D?[] art=new Texture2D?[6];
    private static int seen,fail,panel=-1,saidMask=-1;
    private static float next;
    private static RectTransform? native;
    private static Tile? large;
    private static bool end;
    private static Snapshot? Active=>Atelier.Leaving||end||fail>=5?null:Volatile.Read(ref Atelier.Published);
    internal static void Bind(Harmony h) {
        void After(Type t,string target,string callback) {
            try{
                var method=AccessTools.Method(t,target)??throw new MissingMethodException(t.Name,target);
                h.Patch(method,postfix:new HarmonyMethod(typeof(TrialCards),callback));
            }catch(Exception e){Atelier.Warn("PT1 optional HUD hook "+target+" "+e.Message);}
        }
        After(typeof(UnitCardModuleViewModel),"Update",nameof(Bar));
        After(typeof(InfoCardViewModel),"RefreshSelection",nameof(Name));
        After(typeof(ContextMenuAnimatedPortraitBinding),"OnUpdate",nameof(Portrait));
        After(typeof(SelectedEntityContextMenuViewModel),"UpdateInfo",nameof(Detail));
    }
    private static void Fault(string place,Exception ex){
        if(++fail<=3)Atelier.Warn("PT1 HUD "+place+" "+ex);
        if(fail>=5)Stop();
    }
    internal static int Find(Snapshot state,int slot,int entity) {
        if(slot!=1||entity<=0)return -1;
        for(int i=0;i<3;i++){
            var a=state.Actors[i];
            if(a.Unit>0&&(a.Unit==entity||a.Model==entity))return i;
        }
        return -1;
    }
    private static Texture2D Read(int i){
        if(art[i]!=null)return art[i]!;
        string key="Atelier."+Atelier.Roles[i%3]+"."+(i<3?"card":"panel")+".png";
        using var stream=typeof(TrialCards).Assembly.GetManifestResourceStream(key)??throw new InvalidDataException(key);
        if(stream.Length<8||stream.Length>1500000)throw new InvalidDataException(key);
        using var reader=new BinaryReader(stream);
        var data=new Il2CppStructArray<byte>(reader.ReadBytes((int)stream.Length));
        var image=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name=key};
        try{
            if(!ImageConversion.LoadImage(image,data))throw new InvalidDataException(key);
            image.wrapMode=TextureWrapMode.Clamp;image.filterMode=FilterMode.Bilinear;
            image.Apply(false,true);art[i]=image;return image;
        }catch{Coords.Destroy(image);throw;}
    }
    private static void Erase(Tile? t) {
        if(t==null||t.Paint==null)return;
        t.Paint.gameObject.SetActive(false);Coords.Destroy(t.Paint.gameObject);
    }
    private static Texture2D? vignette;
    // The native dossier draws the last few text glyphs over the left edge
    // of the portrait. A short ink fade keeps that column readable.
    private static void Shadow(RectTransform parent){
        if(vignette==null){
            var px=new Il2CppStructArray<Color32>(64);
            for(int i=0;i<64;i++){
                float x=Math.Clamp((i-14)/49f,0f,1f);
                px[i]=new Color32{r=12,g=12,b=15,a=(byte)MathF.Round(253*(1-x*x*(3-2*x)))};
            }
            var tex=new Texture2D(64,1,TextureFormat.RGBA32,false,false){name="PT1 Text fade"};
            tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
            tex.SetPixels32(px);tex.Apply(false,true);vignette=tex;
        }
        var go=new GameObject("PT1 | Penumbra",Il2CppType.Of<RectTransform>());
        var r=go.GetComponent<RectTransform>();r.SetParent(parent,false);
        r.anchorMin=new Vector2(0,0);r.anchorMax=new Vector2(.292f,1);
        r.anchoredPosition=new Vector2(0,0);r.sizeDelta=new Vector2(0,0);
        var g=go.AddComponent<RawImage>();g.texture=vignette;g.raycastTarget=false;g.color=Color.white;
    }
    private static Tile New(RectTransform parent,bool detail) {
        var go=new GameObject(detail?"PT1 | Dossier":"PT1 | Legion",Il2CppType.Of<RectTransform>());
        try{
            go.SetActive(false);
            var r=go.GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=detail?new Vector2(.011f,.009f):new Vector2(.041f,.266f);
            r.anchorMax=detail?new Vector2(.99f,.994f):new Vector2(.958f,.895f);
            r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(0,0);r.sizeDelta=new Vector2(0,0);
            var paint=go.AddComponent<RawImage>();paint.raycastTarget=false;paint.color=Color.white;
            if(detail)Shadow(r);
            return new Tile{Parent=parent,Paint=paint};
        }catch{Coords.Destroy(go);throw;}
    }
    private static void Present(Tile t,int index) {
        if(t.Which!=index){t.Paint.texture=Read(index);t.Which=index;}
        t.Seen=seen;
        if(!t.Paint.gameObject.activeSelf)t.Paint.gameObject.SetActive(true);
    }
    internal static void Bar(UnitCardModuleViewModel __instance){
        var state=Active;
        if(state==null||__instance==null)return;
        try{
            float now=Time.unscaledTime;
            if(now<next||(int)__instance._owningBattleSlot!=1)return;
            next=now+.081f;seen++;int mask=0,items=0;
            void Scan(UnitCardQuickSelectionViewModel? g){
                if(g==null||g.Units==null)return;
                var units=g.Units;
                for(int i=0;i<units.Count;i++){
                    var u=units[i]?.TryCast<UnitCardViewModel>();
                    if(u==null)continue;
                    items++;
                    int ix=Find(state,(int)u.BattleSlotId,u.EntityId);
                    var rect=u.RectTransform;
                    if(ix<0||rect==null||!rect.gameObject.activeInHierarchy||rect.rect.width<1||rect.rect.height<1)continue;
                    IntPtr key=rect.Pointer;
                    if(!strip.TryGetValue(key,out var tile)||tile.Paint==null||tile.Parent!=rect){
                        Erase(tile);strip[key]=tile=New(rect,false);
                    }
                    Present(tile,ix);mask|=1<<ix;
                }
            }
            Scan(__instance.UnitUnGroups);
            var groups=__instance.UnitGroups;
            if(groups!=null)for(int i=0;i<groups.Count;i++)Scan(groups[i]);
            remove.Clear();
            foreach(var kv in strip)if(kv.Value.Seen!=seen)remove.Add(kv.Key);
            foreach(var k in remove){Erase(strip[k]);strip.Remove(k);}
            if(mask!=saidMask){saidMask=mask;Atelier.Info($"PT1 roster mask={mask} visible={strip.Count} cards={items}.");}
        }catch(Exception e){Fault("roster",e);}
    }
    internal static void Name(InfoCardViewModel __instance){
        var state=Active;
        if(state==null||__instance==null)return;
        try{
            int i=Find(state,(int)__instance._battleSlotId,__instance._mainSelectionEntityId);
            if(i<0)return;
            __instance.EntityName=heroes[i];
            __instance.EntityRole=legions[i];
            __instance.EntityDescription=arms[i]+"。试兵场沿用狮王的战斗数值和指令。";
        }catch(Exception e){Fault("name",e);}
    }
    private static void DrawDetail(){
        if(panel<0||native==null||!native.gameObject.activeInHierarchy){
            if(large!=null&&large.Paint!=null)large.Paint.gameObject.SetActive(false);
            return;
        }
        if(large==null||large.Paint==null||large.Parent!=native){
            Erase(large);large=New(native,true);
        }
        Present(large,3+panel);
    }
    internal static void Portrait(ContextMenuAnimatedPortraitBinding __instance){
        if(Active==null||__instance==null)return;
        try{
            var target=__instance.TargetImage;
            if(target==null||!target.gameObject.activeInHierarchy)return;
            var r=target.rectTransform;
            if(native!=r){native=r;DrawDetail();}
        }catch(Exception e){Fault("portrait",e);}
    }
    internal static void Detail(SelectedEntityContextMenuViewModel __instance){
        var state=Active;
        if(state==null||__instance==null)return;
        try{
            int ix=-1;var u=__instance.InfoCardModule;
            if(u!=null&&u.ShowInfoCard&&(u._entityType==EntityType.Unit||u._entityType==EntityType.Model||u._entityType==EntityType.Vehicle)){
                ix=Find(state,(int)u._battleSlotId,u._mainSelectionEntityId);
                if(ix>=0&&u.EntityName!=heroes[ix])Name(u);
            }
            if(ix!=panel){
                panel=ix;
                if(ix>=0)Atelier.Info($"PT1 dossier {Atelier.Roles[ix]} anchor={native!=null}.");
            }
            DrawDetail();
        }catch(Exception e){Fault("detail",e);}
    }
    internal static void Stop(){
        end=true;
        foreach(var t in strip.Values)Erase(t);
        strip.Clear();remove.Clear();Erase(large);native=null;large=null;
        for(int i=0;i<art.Length;i++){Coords.Destroy(art[i]);art[i]=null;}
        Coords.Destroy(vignette);vignette=null;
        panel=saidMask=-1;next=0;
    }
    internal static void Reset(){Stop();end=false;seen=fail=0;}
}