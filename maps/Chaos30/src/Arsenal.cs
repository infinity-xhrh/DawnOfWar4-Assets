using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
namespace ChaosGuard;

// The three large daemon/infantry modules now include the shared streaming pipeline.
// Only the Nurgle reserve still needs advance hints in wave order.
internal static class Arsenal {
    static readonly (int Clear,string Model)[] Requests={
        (2,"plaguebearers"),(4,"nurglings"),(6,"beast"),(8,"chosen"),(10,"grinder"),(23,"kugath")
    };
    static Action<string>? request;
    static int session=-1,frame=-1,cursor,lastHint=-1000;
    internal static void Install(){
        try{
            var asm=Assembly.Load("NurgleReserve");
            request=AccessTools.Method(asm.GetType("NurgleReserve.Reserve"),"PreloadArt").CreateDelegate<Action<string>>();
        }catch(Exception e){DraftPlugin.Warn("C30 plague prefetch unavailable "+e.Message);}
    }
    internal static void Close(){session=-1;cursor=0;lastHint=-1000;}
    internal static void Frame(){
        if(!DraftPlugin.Active||!Readiness.Armed){if(session!=-1)Close();return;}
        if(frame==Time.frameCount)return;frame=Time.frameCount;
        if(session!=DraftPlugin.Session){Close();session=DraftPlugin.Session;}
        int cleared=DraftPlugin.LastClear;
        if(request!=null&&cursor<Requests.Length&&cleared>=Requests[cursor].Clear&&frame-lastHint>=100){
            var model=Requests[cursor++].Model;lastHint=frame;
            try{request(model);DraftPlugin.Info($"C30 preload hint {model} after {cleared}");}
            catch(Exception e){DraftPlugin.Warn("C30 preload "+e.Message);}
            return;
        }
    }
}
