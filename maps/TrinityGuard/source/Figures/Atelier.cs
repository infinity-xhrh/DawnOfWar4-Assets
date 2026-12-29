using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Entities;
namespace TrinityGuard.Figures;

internal readonly struct Identity : IEquatable<Identity> {
    internal readonly int Unit,Model;
    internal Identity(int id,int model){Unit=id;Model=model;}
    public bool Equals(Identity x)=>Unit==x.Unit&&Model==x.Model;
    internal static Identity Resolve(int id) {
        if(id<=0||!Battle.UnitSystem.TryGetUnit(id,out Unit unit)||unit==null||unit.Identifier!=Honours.Lion)return default;
        return new Identity(id,unit.MemberCount>0?unit.GetMemberEntityId(0):-1);
    }
}
internal sealed class Snapshot {
    internal readonly int BattleId;
    internal readonly Identity[] Actors;
    internal readonly Identity Lion;
    internal readonly byte Powers;
    internal Snapshot(int id,Identity g,Identity l,Identity s,byte powers) { BattleId=id;Actors=new[]{g,s};Lion=l;Powers=powers; }
}

internal static class Atelier {
    internal const string Roles="GS";
    internal const bool Heraldry=true;
    internal static bool Badges=true;
    internal static volatile bool Leaving;
    internal static Task<FigureData[]>? Content;
    internal static Snapshot? Published;
    static int session;
    internal static void Info(string s)=>DraftPlugin.Info(s);
    internal static void Warn(string s)=>DraftPlugin.Warn(s);
    private static FigureData[] ReadData(){
        var assembly=typeof(Atelier).Assembly;
        var data=new FigureData[2];
        for(int i=0;i<data.Length;i++){
            char role=Roles[i];
            using var stream=assembly.GetManifestResourceStream($"Trinity.{role}.p4m")
                ?? throw new IOException("Missing character "+role);
            data[i]=new FigureData(stream,role);
        }
        return data;
    }
    internal static void Setup(Harmony h){
        var camera=System.Reflection.Assembly.Load("KingArt.RTSCamera.Public").GetType("KingArt.Cameras.RTS.RTSCamera",true)!;
        var service=System.Reflection.Assembly.Load("Assembly-CSharp").GetType("KingArt.Application.ServiceGame",true)!;
        h.Patch(AccessTools.Method(camera,"OnLateUpdate"),postfix:new HarmonyMethod(typeof(Theatre),nameof(Theatre.Late)));
        h.Patch(AccessTools.Method(service,"LeaveBattle",Array.Empty<Type>()),prefix:new HarmonyMethod(typeof(Atelier),nameof(BeforeLeave)));
        var view=service.Assembly.GetType("KingArt.UI.ViewModels.MatchResultViewModel",true)!;
        var arrival=AccessTools.Method(view,"OnPayloadReceived")??AccessTools.Method(view,"Prepare");
        if(arrival!=null)h.Patch(arrival,prefix:new HarmonyMethod(typeof(Atelier),nameof(Results)));
    }
    static void Results(){
        if(Volatile.Read(ref Published)!=null)Names.Results();
    }
    static void BeforeLeave(){Leaving=true;Clear();Theatre.Close();}
    internal static void Begin(){session++;Leaving=false;Clear();}
    internal static void Prime(){Content??=Task.Run(ReadData);}
    internal static void Clear(){Volatile.Write(ref Published,null);}
    internal static void Publish(int g,int l,int s,byte powers){
        if(Leaving)return;
        Prime();
        var a=Identity.Resolve(g);var b=Identity.Resolve(l);var c=Identity.Resolve(s);
        var old=Volatile.Read(ref Published);
        if(old!=null&&old.BattleId==session&&old.Actors[0].Equals(a)&&old.Actors[1].Equals(c)&&old.Lion.Equals(b)&&old.Powers==powers)return;
        Volatile.Write(ref Published,new Snapshot(session,a,b,c,powers));
    }
}
