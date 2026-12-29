using KingArt.UI.ViewModels;
using Rows=Il2CppSystem.Collections.ObjectModel.ObservableCollection<Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel>;
namespace HuaCoop;

// CustomMaps fills the two extra seats in its RefreshPlayerSlots postfix. Native
// code otherwise shrinks the *bound* collection to six before each refill.
// Keep its six-row workspace private. Always run native refresh and all other
// player, readiness, assignment, team and ordering callbacks.
[HarmonyPatch(typeof(PartyLobbyViewModel),nameof(PartyLobbyViewModel.RefreshPlayerSlots))]
internal static class Lobby {
    const string Maps="narfman0.dow4.custommaps";
    [ThreadStatic] static Rows work;
    [ThreadStatic] static Rows binding;
    [ThreadStatic] static IntPtr active;
    static int restored;
    static bool warned;
    static void Warning(Exception ex){
        if(!warned){warned=true;Plugin.Msg.LogWarning("八席大厅将沿用地图加载器的刷新 "+ex.Message);}
    }
    [HarmonyBefore(Maps)]
    static void Prefix(PartyLobbyViewModel __instance,out bool __state) {
        __state=false;
        if(active!=IntPtr.Zero)return;
        try {
            var setup=__instance._gameSetupService?.CurrentSetup;
            if(setup==null||setup.VisibleSlots!=8||setup.IsRankedGame||
                setup.SetupType is not (GameSetupType.Skirmish or GameSetupType.Multiplayer))return;
            var live=__instance._playerSlots;
            if(live==null||live.Count!=8)return; // initial population belongs to CustomMaps
            work??=new Rows();
            work.Clear();
            for(int i=0;i<6;i++)work.Add(live[i]);
            binding=live;
            __instance._playerSlots=work;
            active=__instance.Pointer;
            __state=true;
        }catch(Exception ex){Warning(ex);}
    }
    static void Restore(PartyLobbyViewModel vm) {
        if(active==IntPtr.Zero||active!=vm.Pointer||binding==null)return;
        var live=binding;
        var fresh=vm._playerSlots;
        try {
            vm._playerSlots=live;
            if(fresh!=null&&fresh.Pointer!=live.Pointer&&fresh.Count==6&&live.Count==8){
                for(int i=0;i<6;i++){
                    var row=fresh[i];
                    if(row!=null&&live[i]?.Pointer!=row.Pointer)live[i]=row;
                }
                if(++restored==1)Plugin.Msg.LogInfo("八席大厅已保留第七、八行并完成原生刷新");
            }
        }catch(Exception ex){Warning(ex);}
        finally {
            active=IntPtr.Zero;binding=null;
            if(work!=null&&work.Pointer!=live.Pointer)work.Clear();
        }
    }
    // Restore before the map loader decides whether to add a row, or before
    // a nested assignment/layout pass measures the view.
    [HarmonyBefore(Maps),HarmonyPriority(Priority.First)]
    static void Postfix(PartyLobbyViewModel __instance,bool __state){if(__state)Restore(__instance);}
    [HarmonyFinalizer]
    static void Finalizer(PartyLobbyViewModel __instance,bool __state){if(__state)Restore(__instance);}
    [HarmonyPatch(typeof(PartyLobbyViewModel),nameof(PartyLobbyViewModel.RefreshGameSetupSlots))]
    static class Assignment {static void Prefix(PartyLobbyViewModel __instance)=>Restore(__instance);}
    [HarmonyPatch(typeof(PartyLobbyViewModel),nameof(PartyLobbyViewModel.RefreshModuleSize))]
    static class Layout {static void Prefix(PartyLobbyViewModel __instance)=>Restore(__instance);}
}
