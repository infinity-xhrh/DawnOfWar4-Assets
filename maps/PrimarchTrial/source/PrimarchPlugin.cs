using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Combat;
using KingArt.BattleLib.Factions;

namespace PrimarchAtelier;

[BepInPlugin("local.dow4.primarch.atelier","Primarch Atelier","1.4.0")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Atelier : BasePlugin {
    internal const string Trial="Highlands_PrismSite_Custom_PrimarchTrial";
    internal const string Carrier="unit_spm_primarch_lion";
    internal const string Roles="GSK";
    internal const string Revision="7153.120364.";
    private static Atelier? self;
    internal static void Info(string s)=>self?.Log.LogInfo(s);
    internal static void Warn(string s)=>self?.Log.LogWarning(s);
    private static int last=-1,current,errors;
    internal static volatile bool Leaving;
    private static Session? game;
    internal static Snapshot? Published;
    internal static Task<FigureData[]>? Content;
    internal static bool Badges=true;
    private static FigureData[] ReadData(){
        var assembly=typeof(Atelier).Assembly;
        var data=new FigureData[3];
        for(int i=0;i<3;i++){
            char role=Roles[i];
            using var stream=assembly.GetManifestResourceStream($"Atelier.{role}.p4m")
                ?? throw new IOException("Missing character "+role);
            data[i]=new FigureData(stream,role);
        }
        return data;
    }
    public override void Load() {
        self=this;
        var path=Path.GetFullPath(Path.Combine(Paths.GameRootPath,"..","version.txt"));
        if(!File.Exists(path)||!File.ReadAllText(path).Trim().StartsWith(Revision,StringComparison.Ordinal)) {
            Warn("Dormant. This build requires the 7153.120364 actor hierarchy.");return;
        }
        if(!Config.Bind("Trial","Enabled",true,"Active on the standalone PrimarchTrial scenario only.").Value)return;
        Badges=Config.Bind("Trial","Nameplates",true,"Display a small individual nameplate above each friendly Primarch.").Value;
        var h=new Harmony("local.dow4.primarch.atelier");
        try {
            h.Patch(AccessTools.Method(typeof(Battle),"ComputeTick"),postfix:new HarmonyMethod(typeof(Atelier),nameof(Tick)));
            h.Patch(AccessTools.Method(typeof(Battle),"Dispose"),prefix:new HarmonyMethod(typeof(Atelier),nameof(DisposeBattle)));
            // Resolve game services only after the preloader has populated the IL2CPP caches.
            var camera=System.Reflection.Assembly.Load("KingArt.RTSCamera.Public").GetType("KingArt.Cameras.RTS.RTSCamera",true)!;
            var service=System.Reflection.Assembly.Load("Assembly-CSharp").GetType("KingArt.Application.ServiceGame",true)!;
            h.Patch(AccessTools.Method(camera,"OnLateUpdate"),postfix:new HarmonyMethod(typeof(Theatre),nameof(Theatre.Late)));
            h.Patch(AccessTools.Method(service,"LeaveBattle",Array.Empty<Type>()),prefix:new HarmonyMethod(typeof(Atelier),nameof(BeforeLeave)));
            {
                try{
                    var result=service.Assembly.GetType("KingArt.UI.ViewModels.MatchResultViewModel",true)!;
                    var arrival=AccessTools.Method(result,"OnPayloadReceived")??AccessTools.Method(result,"Prepare");
                    if(arrival==null)throw new MissingMethodException("Match result presenter");
                    h.Patch(arrival,prefix:new HarmonyMethod(typeof(Names),nameof(Names.Results)));
                }catch(Exception ex){Warn("PT1 result visibility unavailable. "+ex.Message);}
            }
            if(Config.Bind("Trial","Portraits",true,"Show portraits and names for the three friendly units in the trial.").Value){
                try{TrialCards.Bind(h);}catch(Exception e){Warn("PT1 optional portraits unavailable. "+e.Message);}
            }
            Info("PT1 ready. Only "+Trial+" can request these fittings.");
        }catch(Exception ex){
            h.UnpatchSelf();Warn("PT1 disabled during setup. "+ex);
        }
    }
    // Stop admission before native unloading starts. Pose sampling and the controller
    // can still receive a last camera frame while the world is being released.
    private static void BeforeLeave(){
        Leaving=true;Volatile.Write(ref Published,null);Theatre.Close();
    }
    private static void DisposeBattle(){
        Volatile.Write(ref Published,null);
        game=null;last=-1;errors=0;
    }
    // Simulation thread reads IDs only. No commands, unit edits, RNG, camera accesses or shared render writes.
    private static void Tick(int __0){
        if(__0<1||__0==last)return;
        try {
            if(last<0||__0<last) {
                DisposeBattle();
                if((Battle.ScenarioConfig?.Identifier??"")==Trial){
                    Leaving=false;game=new Session(++current);
                    Content??=Task.Run(ReadData);
                    Info("PT1 trial entered. Awaiting three slot-1 actors.");
                }
            }
            last=__0;
            if(!Leaving&&game!=null&&(__0%4==0||__0==1))game.Publish(__0);
        } catch(Exception ex) {
            last=__0;
            if(++errors<4)Warn("PT1 identity lookup "+ex);
            if(errors>=6){game=null;Volatile.Write(ref Published,null);}
        }
    }
}
internal readonly struct Identity : IEquatable<Identity> {
    internal readonly int Unit,Model;
    internal Identity(int id,int model){Unit=id;Model=model;}
    public bool Equals(Identity x)=>Unit==x.Unit&&Model==x.Model;
}
internal sealed class Snapshot {
    internal readonly int BattleId;
    internal readonly Identity[] Actors;
    internal Snapshot(int id,Identity[] actors) { BattleId=id;Actors=(Identity[])actors.Clone(); }
}
internal sealed class Session {
    private readonly int id;
    private readonly int[] pinned={-1,-1,-1};
    private readonly Identity[] found=new Identity[3];
    private readonly HashSet<int> seenMembers=new();
    private bool groups=true,fallbackShown,warning,complete;
    private readonly List<(int Id,int Model,float X,float Y)> candidates=new(3);
    internal Session(int num){id=num;}
    private int GroupMember(int ident,int model){
        if(!groups)return -1;
        try{
            var bp=Battle.BattlePlanSystem;
            for(int i=0;i<3;i++){
                if(!bp.GetScriptGroupBySUID(120101+i,out var g)||g==null)continue;
                if(g.HasMember(ident)||(model>0&&g.HasMember(model)))return i;
            }
        }catch(Exception ex){groups=false;Atelier.Warn("PT1 spawn groups unavailable. "+ex.Message);}
        return -1;
    }
    internal void Publish(int tick) {
        var us=Battle.UnitSystem;if(us==null)return;
        candidates.Clear();
        for(int i=0;i<3;i++)found[i]=new Identity(-1,-1);
        if(us.TryGetUnitsForBattleSlot((BattleSlotId)1,out var items)&&items!=null){
            for(int n=0;n<items.Count;n++){
                var uid=items[n];
                if(!string.Equals(us.GetUnitIdentifier(uid),Atelier.Carrier,StringComparison.Ordinal))continue;
                var unit=us.GetUnit(uid);if(unit==null)continue;
                int entity=us.GetUnitEntityId(uid);
                // The primarch has a distinct member (often a vehicle). Do not rely on
                // GetModelEntityIds(MainOnly), which can return an empty set on live 7153.
                int count=unit.MemberCount;
                int model=count>0?unit.GetMemberEntityId(0):-1;
                if(model>0&&seenMembers.Add(model))
                    Atelier.Info($"PT1 actor {entity} member {model}, members={count}.");
                candidates.Add((entity,model,unit.Position.X,unit.Position.Y));
                int role=Array.IndexOf(pinned,entity);
                if(role<0)role=GroupMember(entity,model);
                if(role<0)continue;
                pinned[role]=entity;found[role]=new Identity(entity,model);
            }
        }
        // Fallback for builds which populate the script group after spawning.
        // Only position-match at the three known opening pads. Never renumber survivors.
        if(tick<=150&&candidates.Count==3){
            for(int n=0;n<candidates.Count;n++){
                var x=candidates[n];if(Array.IndexOf(pinned,x.Id)>=0)continue;
                int slot=PadMatch(x.X,x.Y,pinned);
                if(slot<0)continue;
                pinned[slot]=x.Id;found[slot]=new Identity(x.Id,x.Model);
                if(!fallbackShown){Atelier.Info("PT1 using fixed map spawn pads.");fallbackShown=true;}
            }
        }
        var prev=Volatile.Read(ref Atelier.Published);
        bool changed=prev==null||prev.BattleId!=id;
        int total=0;
        for(int n=0;n<3;n++){
            if(found[n].Unit>0)total++;
            if(prev==null||!found[n].Equals(prev.Actors[n]))changed=true;
        }
        if(changed){
            Volatile.Write(ref Atelier.Published,new Snapshot(id,found));
            Atelier.Info($"PT1 tick {tick}, player actors {total}/3. G={found[0].Unit}/{found[0].Model} S={found[1].Unit}/{found[1].Model} K={found[2].Unit}/{found[2].Model}");
        }
        if(total==3)complete=true;
        if(!complete&&!warning&&tick>=180){
            warning=true;Atelier.Warn($"PT1 partial deployment. Unit candidates {candidates.Count}, bound groups {total}.");
        }
    }
    internal static int PadMatch(float x,float y,int[] used){
        float best=81;int winner=-1;
        for(int i=0;i<3;i++){
            if(used[i]>=0)continue;
            float dx=x-(i==0?182.5075f:i==1?197.7471f:214.5118f);
            float dy=y-(i==0?200.5248f:i==1?190.7043f:201.5373f);
            float m=dx*dx+dy*dy;
            if(m<best){best=m;winner=i;}
        }
        return winner;
    }
}
