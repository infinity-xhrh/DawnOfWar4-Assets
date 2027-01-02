using KingArt.Ui.Public.MVVM;
namespace NurgleReserve;

[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Terms {
    static bool Prefix(string __0,ref string __result){
        if(!Active||__0==null||!__0.Contains("_nrv_",StringComparison.Ordinal))return true;
        foreach(var p in Roster.Units){
            if(__0.Contains(p.MeleeId,StringComparison.Ordinal)){__result=p.Weapon;return false;}
            if(p.Ranged&&__0.Contains(p.RangedId,StringComparison.Ordinal)){__result=p.RangedWeapon;return false;}
            if(!__0.Contains(p.UnitId,StringComparison.Ordinal)&&!__0.Contains(p.MemberId,StringComparison.Ordinal))continue;
            __result=__0.EndsWith("_role",StringComparison.Ordinal)?p.Role:
                __0.Contains("desc",StringComparison.Ordinal)||__0.EndsWith("_text",StringComparison.Ordinal)||__0.EndsWith("_content",StringComparison.Ordinal)?p.Description:p.Name;
            return false;
        }
        return true;
    }
}
[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
    sealed record Card(ImageBinding Target,string Id,string Key,int Index);
    // These controls are pooled. Never write a late portrait to a recycled binding.
    static readonly Dictionary<IntPtr,Card> tracked=new();
    static readonly Queue<Card> repaint=new();
    internal static void Clear(){tracked.Clear();repaint.Clear();}
    internal static void Loaded(string key){
        foreach(var card in tracked.Values)if(card.Key==key&&repaint.Count<128)repaint.Enqueue(card);
    }
    internal static void Pump(){
        for(int i=0;i<4&&repaint.TryDequeue(out var card);i++){
            try{
                var target=card.Target;
                if(target==null||!tracked.TryGetValue(target.Pointer,out var current)||!ReferenceEquals(current,card))continue;
                if(target._value!=card.Id){tracked.Remove(target.Pointer);continue;}
                var art=Theatre.Get(card.Key);
                if(art!=null&&art.Cards[card.Index]!=null)target.AssignSprite(art.Cards[card.Index]);
            }catch(Exception e){Msg.LogDebug(e.Message);}
        }
    }
    static bool Prefix(ImageBinding __instance,string __0){
        if(!Active)return true;
        if(tracked.Count>0)tracked.Remove(__instance.Pointer);
        if(__0==null||!__0.StartsWith("NRV_",StringComparison.Ordinal))return true;
        bool full=__0.StartsWith("NRV_full_",StringComparison.Ordinal);
        string key=__0[(full?9:4)..];
        var p=Roster.Find(key);
        if(p==null||p.Key!=key)return true;
        int index=full?1:0;
        try{
            var art=Theatre.Get(key);
            __instance._value=__0;__instance._imageDirty=false;
            if(tracked.Count<128)tracked[__instance.Pointer]=new(__instance,__0,key,index);
            if(art==null)Theatre.Request(key);
            __instance.AssignSprite(art?.Cards[index]);return false;
        }catch(Exception e){Msg.LogDebug(e.Message);return true;}
    }
}
