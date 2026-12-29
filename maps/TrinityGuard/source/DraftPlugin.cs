using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.BattlePlan;
using KingArt.BattleLib.Control;
using KingArt.BattleLib.Control.Commands;
using KingArt.BattleLib.Control.Executors;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Messages.Public;



namespace TrinityGuard {
[BepInPlugin("local.dow4.trinity.guard","Trinity Guard","5.1.1")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class DraftPlugin:BasePlugin {
    private static DraftPlugin? self;
    internal static void Info(string message)=>self?.Log.LogInfo(message);
    internal static void Warn(string message)=>self?.Log.LogWarning(message);
    internal static void Error(string message)=>self?.Log.LogError(message);
    private static Run? run;
    private static int lastTick=-1;
    private const string Map="Highlands_PrismSite_Custom_Trinity";
    public override void Load(){
        self=this;
        Board.SetUiThread();
        string version=Path.Combine(Paths.GameRootPath,"..","version.txt");
        if(!File.Exists(version)||!File.ReadAllText(version).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
            Log.LogWarning("游戏版本不匹配，誓约高原需要 7153.120364。");return;
        }
        var h=new Harmony("local.dow4.trinity.guard");
        h.Patch(AccessTools.Method(typeof(Battle),"ComputeTick"),postfix:new HarmonyMethod(typeof(DraftPlugin),nameof(Tick)));
        h.Patch(AccessTools.Method(typeof(Battle),"Dispose"),prefix:new HarmonyMethod(typeof(DraftPlugin),nameof(Reset)));
        h.Patch(AccessTools.Method(typeof(TriggerNotificationReceivedCommandExecutor),"Execute"),postfix:new HarmonyMethod(typeof(DraftPlugin),nameof(Receive)));
        var camera=System.Reflection.Assembly.Load("KingArt.RTSCamera.Public").GetType("KingArt.Cameras.RTS.RTSCamera",true)!;
        var service=System.Reflection.Assembly.Load("Assembly-CSharp").GetType("KingArt.Application.ServiceGame",true)!;
        h.Patch(AccessTools.Method(camera,"OnLateUpdate"),postfix:new HarmonyMethod(typeof(Board),nameof(Board.Gui)));
        h.Patch(AccessTools.Method(service,"LeaveBattle",Array.Empty<Type>()),prefix:new HarmonyMethod(typeof(Board),nameof(Board.Hide)));
#if OATH_CLIENT
        try{Figures.Atelier.Setup(h);}catch(Exception ex){Warn("TG5 figures unavailable. "+ex);}
        try{OathRoom.Setup(h);}catch(Exception ex){Error("TG5 defence lobby unavailable. "+ex);}
        try{OathPointer.Setup(h);}catch(Exception ex){Warn("TG5 local draft input unavailable. "+ex);}
        try{OathPointer.MenuSetup(h);}catch(Exception ex){Warn("TG5 in-game menu handling unavailable. "+ex);}
        try{OathStatus.Setup(h);}catch(Exception ex){Warn("TG5 HUD status unavailable. "+ex);}
#endif
        try {
            var mode=Config.Bind("LocalDisplay","Projection",2,"0 = off, 1 = armour tint only, 2 = tint and drifting motes on visible enemies. No gameplay effect.");
            Vox.Gain=Math.Clamp(Config.Bind("LocalDisplay","VoicePercent",65,"指挥官语音音量。设为 0 只看字幕。").Value,0,100)/100f;
            Vox.Show=Config.Bind("LocalDisplay","Comms",true,"显示左侧指挥官通讯与字幕。").Value;
            Projection.Setup(mode.Value);
        } catch(Exception e){Error("VFX unavailable. "+e.Message);}
        #if OATH_TEST
        Info("TG5 LOCAL REHEARSAL ONLY");
#else
        Info("TG5 ready for Trinity Guard. Only "+Map+" is enabled.");
#endif
    }
    private static void Reset() {
        run=null;lastTick=-1;Figures.Atelier.Clear();Broadcast.Reset();Board.Publish(null);Projection.Active=false;
    }
    private static void Tick(int __0){
        if(__0<=0||__0==lastTick)return;
        try {
            if(lastTick<0||__0<lastTick) {
                Reset();
                var map=Battle.ScenarioConfig?.Identifier??"";
#if OATH_TEST
                if(map=="Highlands_PrismSite_Custom_EclipseQA"&&!Battle.IsMultiplayerGame){
#else
                if(map==Map){
#endif
                    var session=new Run();
                    if(session.Bind(__0)){run=session;Projection.Active=true;}
                }
            }
            lastTick=__0;
            run?.Step(__0);
        }catch(Exception ex) {Reset();lastTick=__0;Error("TG5 inactive. "+ex);}
    }
    internal static void Send(string id) {
        if(run==null)return;
        // This is an ordinary content-reveal acknowledgement. Rewards are
        // never granted in the local UI. Wait for the executed game command.
        Battle.Instance.RequestTriggerNotificationReceived(IngameNotificationType.ContentReveal,-1,default(Vectrics.Vector2D),id);
        Info("Submitted "+id);
    }
    private static void Receive(TriggerNotificationReceivedCommand __0) {
        if(run==null||__0==null||__0.Type!=IngameNotificationType.ContentReveal)return;
        try {
            string id=__0.Identifier??"";
            if(!id.StartsWith("TG5.",StringComparison.Ordinal)||id.Length>24)return;
            var player=Battle.BattleParticipantSystem.GetOperator(__0.OperatorId);
            var slot=player?.AssignedSlot;
            if(slot==null||!slot.IsOperatedByHuman())return;
            run.Receive((int)slot.Id,id);
        }catch(Exception e){Error("Receipt rejected. "+e.Message);}
    }
}

internal sealed class Run {
    private const int Cleared=48966, Seconds=22;
    private readonly int[,] vars=new int[20,5];
    private readonly int[] windows=new int[20];
    private readonly Dictionary<string,int> actions=new(StringComparer.Ordinal);
    private readonly Seat[] seats=new Seat[5];
    private readonly string?[] pending=new string?[5];
    private int wave, local, current, expiry, lastSummary;
    private bool visible;
    private Siege? siege;
    private static string Label(int n,int seat)=>FormattableString.Invariant($"TG5_{n}_{seat}");
    private static string Key(int seat,string action)=>FormattableString.Invariant($"TG5_{seat}_{action}");
    private static int Get(int id) {
        if(!Battle.BattlePlanSystem.TryGetGlobalVariable(id,out var config)||config==null)throw new InvalidOperationException("Missing variable "+id);
        return config.Value.Cast<IntScriptingVariableValue>().Value;
    }
    private static void Set(int id,int n) {
        Battle.BattlePlanSystem.AdjustGlobalVariable(id,ScriptingVariableAdjustmentType.Set,new IntScriptingVariableValue(n));
    }
    private void Fire(int i,string key) {
        var action=new CallNamedTriggerAction(actions[Key(i,key)]);
        action.Execute();
    }
    internal bool Bind(int tick) {
        var data=Battle.BattlePlanSystem.BattlePlanConfig.Data;
        var globals=data.GlobalVariables;
        var look=new Dictionary<string,int>(StringComparer.Ordinal);
        string deck="";int marker=-1;
        for(int k=0;k<globals.Count;k++) {
            var row=globals[k];
            var name=row.Identifier??"";
            if(name.StartsWith("TG5_Deck_",StringComparison.Ordinal)){deck=name.Substring(9);marker=row.SUID;}
            else if(name.StartsWith("TG5_",StringComparison.Ordinal))look.Add(name,row.SUID);
        }
        if(marker<0||deck.Length!=6){DraftPlugin.Info("No TG5 map signature, skipping.");return false;}
        var waves=data.WaveSequences[0].Waves;
        if(waves.Count!=20)throw new InvalidOperationException("Expected 20 waves.");
        for(int i=1;i<=19;i++)windows[i]=16*Math.Min(Seconds,Math.Max(1,waves[i].SpawnDelay-1));
        for(int n=1;n<=19;n++)for(int j=0;j<5;j++)vars[n,j]=look[Label(n,j)];
        var triggers=data.Triggers;
        for(int k=0;k<triggers.Count;k++){
            var row=triggers[k];var name=row.Identifier??"";
            if(name.StartsWith("TG5_",StringComparison.Ordinal))actions.Add(name,row.SUID);
        }
        for(int i=1;i<=4;i++)foreach(var c in Library.All) {
            if(c.Mode=="U"&&!deck.Contains(c.Key[1]))continue;
            if(!actions.ContainsKey(Key(i,c.Key))||(c.Mode=="W"&&!actions.ContainsKey(Key(i,"End"+c.Key))))
                throw new InvalidOperationException("Missing map action "+Key(i,c.Key));
        }
        int seed=Get(marker);
        if(seed==0) {
            seed=Battle.Instance.RandomSeed;
            if(seed==0)seed=9371;
            Set(marker,seed);
        }
        for(int i=1;i<=4;i++)seats[i]=new Seat(i,seed,deck);
        current=tick;
        local=(int)Battle.BattleParticipantSystem.LocalBattleSlotId;
        visible=local>=1&&local<=4;
        int cleared=Math.Min(19,Get(Cleared));
        for(int n=1;n<=cleared;n++) {
            int started=Get(vars[n,0]);
            if(started==0)break;
            for(int i=1;i<=4;i++)seats[i].Restore(n,started,Get(vars[n,i]));
            wave=n;expiry=started+windows[wave];
        }
        DraftPlugin.Info($"TG5 linked at tick {tick}, local={local} actions={actions.Count} restored={wave}.");
        siege=new Siege();
        if(wave!=0)Push();
        return true;
    }
    internal void Receive(int i,string token) {
        if(i<1||i>4||pending[i]!=null||!seats[i].Accepts(token,out _))return;
        pending[i]=token;
        DraftPlugin.Info($"TG5 acknowledged slot {i} on wave {wave}.");
    }
    private void Push() {
        if(visible)Board.Publish(new Frame(seats[local],current,expiry,lastSummary));
    }
    private void Process(int i,int option,bool automatic) {
        var seat=seats[i];
        if(option==3){
            if(!seat.Roll())return;
            Set(vars[wave,i],-1);
            DraftPlugin.Info($"TG5 W{wave} P{i} reroll {seat.ListKeys()}");
        } else {
            int result=seat.Choose(option,k=>Fire(i,k));
            if(result==0)return;
            Set(vars[wave,i],result);
            DraftPlugin.Info($"TG5 W{wave} P{i} {(automatic?"auto":"pick")} {seat.Recent?.Key} bonus={seat.Bonus?.Key??"-"} code={result}");
            if(visible&&local==i)lastSummary=current+16*5;
        }
        if(i==local)Push();
    }
    internal void Step(int tick) {
        current=tick;
        int cleared=Get(Cleared);
        if(siege!=null)try{siege.Step(tick,cleared);}catch(Exception ex){
            siege=null;DraftPlugin.Error("TG5 siege "+ex);
        }
        if(cleared>=20||Battle.OutcomeSystem.GameIsEnding){Board.Publish(null);Projection.Active=false;return;}
        if(cleared<0||cleared<wave||cleared>wave+1)throw new InvalidOperationException("Unexpected clear counter "+cleared);
        if(wave>0){
            for(int i=1;i<=4;i++) {
                var seat=seats[i];
                var token=pending[i];pending[i]=null;
                if(!seat.Pending)continue;
                if(token!=null&&seat.Accepts(token,out int option))Process(i,option,false);
                if(seat.Pending&&(tick>=expiry||wave<cleared))Process(i,seat.Automatic(),true);
            }
        }
        if(wave<cleared) {
            wave=cleared;expiry=tick+windows[wave];
            Set(vars[wave,0],tick);
            for(int i=1;i<=4;i++){
                seats[i].Open(wave,tick,k=>Fire(i,k));
                DraftPlugin.Info($"TG5 W{wave} P{i} offer {seats[i].ListKeys()} at {tick}");
            }
            Push();
        }
        Board.Now=tick;
    }
}

// Immutable view on the main thread, never an authority over a draft.
internal sealed class Frame {
    internal readonly int Id,Wave,Start,End,SummaryUntil,Rolls,Limit;
    internal readonly Card[] Hand,Kept,Prizes;
    internal readonly Card? Recent,Bonus;
    internal readonly int[] Counts;
    internal readonly bool Reroll;
    internal readonly OathLedger Ledger;
    internal readonly string[] Requests;
    internal Frame(Seat s,int tick,int end,int show) {
        Ledger=new OathLedger(s);
        Id=s.Id;Wave=s.Wave;Start=s.Opened;End=end;SummaryUntil=show;Rolls=s.Rolls;Limit=s.Limit;
        Hand=s.Hand;Kept=s.Kept.ToArray();Prizes=s.Prizes.ToArray();Recent=s.Recent;Bonus=s.Bonus;
        Counts=(int[])s.Counts.Clone();Reroll=s.CanRoll;
        Requests=new[]{s.Request(0),s.Request(1),s.Request(2),s.Request(3)};
    }
}
}
