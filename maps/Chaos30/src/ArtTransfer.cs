using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace ChaosGuard;

// A living model can enter a paired attack or stumble before the actor queues
// have run for the frame. The handoff is local and short. Leave a native
// placeholder when the correct art has not loaded or fitting fails.
internal static class ArtTransfer {
    private sealed record Opening(int Member,IntPtr Root,string Body,int Frame,float Start,bool Ready);
    private static readonly Dictionary<IntPtr,Opening> opened=new();
    private static readonly Dictionary<string,Func<string,bool>> providers=new(StringComparer.Ordinal);
    private static Func<IntPtr,int,string,IntPtr,bool>? fitting;
    internal static void Install(){
        foreach(var name in new[]{"SkavenUnits","NurgleReserve","KhorneUnits","PlagueMarines","Bloodthirster","GreatUncleanOne"}){
            try{
                var t=Assembly.Load(name).GetType(name+".C30Visuals",true)!;
                providers[name]=t.GetMethod("Loaded",BindingFlags.Public|BindingFlags.Static)!.CreateDelegate<Func<string,bool>>();
                if(name=="KhorneUnits")fitting=t.GetMethod("Fitting",BindingFlags.Public|BindingFlags.Static)!.CreateDelegate<Func<IntPtr,int,string,IntPtr,bool>>();
            }catch(Exception ex){DraftPlugin.Warn("C30 local display status "+name+": "+ex.Message);}
        }
    }
    private static bool Loaded(string id){
        var mod=id switch {
            "c30_greatuncleanone"=>"GreatUncleanOne",
            "neutral_bloodthirster"=>"Bloodthirster",
            "md_c30_plaguemarines_bolter" or "md_c30_plaguemarines_launcher"=>"PlagueMarines",
            _ when id.StartsWith("md_skv_",StringComparison.Ordinal)=>"SkavenUnits",
            _ when id.StartsWith("md_neutral_",StringComparison.Ordinal)=>"KhorneUnits",
            _=>"NurgleReserve"
        };
        return providers.TryGetValue(mod,out var f)&&f(id);
    }
    internal static void Forget(IntPtr key)=>opened.Remove(key);
    internal static void Clear()=>opened.Clear();
    internal static bool Cover(IntPtr owner,int member,string id,Transform root){
        int frame=Time.frameCount;
        float now=Time.unscaledTime;
        if(!opened.TryGetValue(owner,out var item)||item.Member!=member||item.Root!=root.Pointer||item.Body!=id){
            item=new(member,root.Pointer,id,frame,now,Loaded(id));opened[owner]=item;
        }
        int age=frame-item.Frame;
        if(!item.Ready||age<0||age>=18)return false;
        if(age<2||now-item.Start<.25f)return true;
        // Release on handoff/cancellation. Never extend the mask for an
        // unloaded model, a failed fitting, a different owner or a recycled root.
        return (id is "md_neutral_bloodletters" or "md_neutral_khorne_chosen")
            &&fitting?.Invoke(owner,member,id,item.Root)==true;
    }
}
