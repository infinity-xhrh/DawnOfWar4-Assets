using KingArt.UI.ViewModels;
using UnityEngine;
using UnityEngine.UI;

namespace HuaCoop;

// The stock list can be taller than the clipped viewport with eight seats.
// Leave its grid and hit testing native. Change the vertical pitch once, outside
// the layout calculations, and undo only the transform this instance owns.
[HarmonyPatch(typeof(PartyLobbyViewModel),"OnUpdate")]
internal static class SeatViewport {
    static ScrollRect list;
    static RectTransform fitted;
    static Vector3 before,after;
    static IntPtr owner;
    static int retry;
    static bool failed;
    internal static void Restore(){
        if(fitted&&fitted.localScale==after)fitted.localScale=before;
        list=null;fitted=null;owner=IntPtr.Zero;retry=0;
    }
    static ScrollRect Find(){
        foreach(var view in U.FindObjectsOfType<PartyLobbyView>()){
            if(!view||!view.gameObject.activeInHierarchy)continue;
            foreach(var s in view.GetComponentsInChildren<ScrollRect>(false)){
                if(s&&s.vertical&&s.viewport&&s.content&&s.name=="ScrollContainer"&&
                    s.content.name=="ScrollContentContainer"&&s.content.childCount==3&&
                    s.content.GetChild(0).name=="BG"&&s.content.pivot.y>.99f)return s;
            }
        }
        return null;
    }
    static void Postfix(PartyLobbyViewModel __instance){
        if(failed)return;
        try{
            var cfg=__instance._gameSetupService?.CurrentSetup;
            if(cfg==null||cfg.VisibleSlots!=8||cfg.IsRankedGame||
                cfg.SetupType is not (GameSetupType.Skirmish or GameSetupType.Multiplayer)){
                if(owner!=IntPtr.Zero)Restore();
                return;
            }
            if(owner!=__instance.Pointer){Restore();owner=__instance.Pointer;}
            int now=Time.frameCount;
            if(now<retry)return;
            retry=now+12;
            if(!list||!list.gameObject.activeInHierarchy||!list.content||
                (fitted&&fitted.Pointer!=list.content.Pointer)){
                Restore();owner=__instance.Pointer;retry=now+12;
                list=Find();if(!list)return;
            }
            if(!list.viewport)return;
            var content=list.content;
            float height=content.rect.height,area=list.viewport.rect.height;
            if(area<=0||height<=area+1||area/height<.72f){
                if(fitted)Restore();
                return;
            }
            if(fitted&&content.localScale!=after){Restore();return;}
            if(!fitted){
                if(Math.Abs(content.localScale.y-1f)>.001f)return;
                fitted=content;before=content.localScale;
            }
            float y=(area-2f)/height;
            if(Math.Abs(content.localScale.y-y)<.001f)return;
            after=new Vector3(before.x,y,before.z);
            list.StopMovement();
            content.localScale=after;
            var pos=content.anchoredPosition;
            content.anchoredPosition=new Vector2(pos.x,0f);
            Plugin.Msg.LogInfo($"八席同屏，列表高度 {height:F0}，可见区域 {area:F0}");
        }catch(Exception ex){
            failed=true;
            try{Restore();}catch{}
            Plugin.Msg.LogWarning("保留原生滚动布局 "+ex.GetType().Name);
        }
    }
}
