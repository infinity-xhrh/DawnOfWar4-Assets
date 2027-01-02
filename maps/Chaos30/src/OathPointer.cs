using System;
using HarmonyLib;
using KingArt.Input;
using KingArt.Input.InputModes;
using UnityEngine;
using UnityEngine.InputSystem;
namespace ChaosGuard;

// The battlefield uses independent bindings as well as the Unity event system.
// Consume only a mouse gesture which began on our visible card surface. Never
// touch selection, commands, or hotkeys when the window is hidden or absent.
internal static class OathPointer {
    private static bool left,right,logged,failed;
    private static int lastLeft=-1,lastRight=-1;
    internal static void Setup(Harmony h){
        void Hook(Type t,string method,string prefix) {
            var m=AccessTools.Method(t,method);
            if(m==null){DraftPlugin.Warn("C30 missing input binding "+t.Name+"."+method);return;}
            h.Patch(m,prefix:new HarmonyMethod(typeof(OathPointer),prefix));
        }
        Hook(typeof(UnitSelectionInputMode),"LeftMouseButton",nameof(Left));
        Hook(typeof(BattleInput),"LeftMouseButton",nameof(Left));
        Hook(typeof(ConstructionPlacementInputMode),"LeftMouseButton",nameof(Left));
        Hook(typeof(UnitMovementInputMode),"RightMouseButton",nameof(Right));
        Hook(typeof(PickingSystem),"get_OverUI",nameof(Over));
        DraftPlugin.Info("C30 local draft input ready.");
    }
    internal static void MenuSetup(Harmony h){
        var t=typeof(KingArt.UI.ViewModels.InGameMenuViewModel);
        h.Patch(AccessTools.Method(t,"Prepare"),postfix:new HarmonyMethod(typeof(OathPointer),nameof(Opened)));
        h.Patch(AccessTools.Method(t,"Cleanup"),postfix:new HarmonyMethod(typeof(OathPointer),nameof(Closed)));
    }
    private static void Opened(){try{Board.Menu(true);}catch(Exception e){Fail(e);}}
    private static void Closed(){try{Board.Menu(false);}catch(Exception e){Fail(e);}}
    private static void Fail(Exception e) {
        if(failed)return;
        failed=true;DraftPlugin.Warn("C30 draft input "+e);
    }
    internal static void Reset(){left=right=false;lastLeft=lastRight=-1;logged=false;}
    private static bool IsPanel(){
        if(Board.Current==null||!Board.CanHover||!Application.isFocused)return false;
        var m=Mouse.current;if(m==null)return false;
        Vector2 p=m.position.ReadValue();
        p.y=Screen.height-p.y;
        return Board.Covers(p);
    }
    private static bool Over(ref bool __result){
        try {
            if(!IsPanel())return true;
            __result=true;return false;
        }catch(Exception e){Fail(e);return true;}
    }
    private static bool Gate(bool down,ref bool holding,ref int release,ref bool handled) {
        try{
            if(Board.Current==null){holding=false;release=-1;return true;}
            int frame=Time.frameCount;
            if(down) {
                holding=IsPanel();release=-1;
            } else if(holding){
                holding=false;
                release=frame;
            }
            if(!holding&&release!=frame)return true;
            if(!logged){logged=true;DraftPlugin.Info("C30 card input consumed by HUD.");}
            handled=true;
            return false;
        }catch(Exception e){Fail(e);return true;}
    }
    private static bool Left(bool __0,ref bool __result)=>Gate(__0,ref left,ref lastLeft,ref __result);
    private static bool Right(bool __0,ref bool __result)=>Gate(__0,ref right,ref lastRight,ref __result);
}
