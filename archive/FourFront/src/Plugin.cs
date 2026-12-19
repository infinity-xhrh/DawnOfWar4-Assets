using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using static FourFront.Api;
using static FourFront.Plan;

namespace FourFront;

[BepInPlugin(Plugin.Key,"FourFront",Plugin.Release)]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin : BasePlugin
{
    public const string Key="local.fourfront";
    internal const string Release="0.3.0";
    static Plugin? instance;
    static bool standalone, privateEnabled, online, audit;
    static readonly Session session=new();
    static string selected="";
    static LiveSeat[]? opening;
    static Variant? variant;
    static Deployment? deployment;
    static TwinOpening? twin;
    static Units? units;
    static object? currentBattle;
    static (float Req,float Power)[]? initial;
    static string report="";
    static bool loaded;
    static bool monitor;
    static string StatusFile => Path.Combine(Paths.ConfigPath,"FourFront-status.txt");

    static void Status(string line,bool reset=false)
    {
        report=(reset ? "" : report)+line+Environment.NewLine;
        try { File.WriteAllText(StatusFile,report,Encoding.UTF8); }
        catch(Exception e) { instance?.Log.LogWarning(e.Message); }
        instance?.Log.LogInfo(line);
    }

    public override void Load()
    {
        instance=this;
        var harmony = new Harmony(Key);
        try
        {
            string version=File.ReadLines(Path.Combine(Paths.GameRootPath,"..","version.txt")).First().Trim();
            Require(version==Plan.Version,"仅支持 7087.119646，此版本未启用");
            standalone=Config.Bind("Mode","Standalone",true,
                "Use experimental 6-to-8 conversion. Disable if using another seat mod.").Value;
            privateEnabled=Config.Bind("Mode","Private",true,
                "Enable only a private, non-ranked game explicitly named FF44.").Value;
            var service=Game("KingArt.Application.ServiceGame");
            var battle=Game("KingArt.BattleLib.Battle");
            HarmonyMethod Patch(string fn)
            {
                var patch = new HarmonyMethod(typeof(Plugin).GetMethod(fn,BindingFlags.Static|BindingFlags.NonPublic)!);
                if (fn==nameof(Prepare)) patch.priority=Priority.Last;
                return patch;
            }
            void Hook(Type type,string name,int count,string fn) =>
                harmony.Patch(Method(type,name,count),prefix:Patch(fn));
            Hook(service,"LeaveBattle",0,nameof(Clear));
            Hook(service,"StartReplay",7,nameof(Clear));
            Hook(service,"StartLocal",8,nameof(Local));
            Hook(service,"StartClient",8,nameof(Online));
            if(privateEnabled)
            {
                var rooms=Game("Assets.Code.GameSetupService");
                Hook(rooms,"OnGameStarted",1,nameof(Room));
                Hook(rooms,"OnGameStartedAsync",2,nameof(Room));
            }
            if(standalone) {
                Hook(Game("KingArt.BattleLib.Control.Actions.SpawnStructureAction"),"Execute",0,nameof(Capture));
                Hook(Game("KingArt.BattleLib.Control.Actions.SpawnUnitAction"),"Execute",0,nameof(CaptureUnit));
                Hook(Game("KingArt.BattleLib.Control.Actions.SpawnUnitAction"),"Spawn",0,nameof(CaptureUnit));
                void Label(string type,string method,int args,string fn) {
                    try { harmony.Patch(Method(Game(type),method,args),postfix:Patch(fn)); }
                    catch(Exception ex) { Log.LogWarning(ex.GetBaseException().Message); }
                }
                Label("KingArt.UI.DataBindingItems.ScenarioSelection.ScenarioSelectionItemViewModel","ReLocalize",0,nameof(Title));
                Label("KingArt.UI.ViewModels.ScenarioSelectionViewModel","SetSelectScenario",1,nameof(Detail));
                Label("Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.ScenarioSelection.ScenarioSelectorModuleViewModel","SetSelectScenario",2,nameof(Detail));
                Label("KingArt.UI.ViewModels.ScenarioSetupViewModel","SetSelectScenario",2,nameof(SetupTitle));
                Label("KingArt.UI.ViewModels.ScenarioSetupViewModel","UpdateLocalizationText",0,nameof(SetupTitle));
            }
            harmony.Patch(Method(battle,"ComputeTick",1),
                prefix:standalone ? Patch(nameof(BeforeTick)) : null,postfix:Patch(nameof(AfterTick)));
            // The service creates the operator list during client setup. Work on the
            // final setup passed to the actual battle, not an incomplete lobby snapshot.
            Hook(Game("KingArt.GameLib.Game"),"SetupBattle",9,nameof(Prepare));
            loaded=true;
            Status("FourFront "+Release+" 已加载 · "+(standalone ? "独立扩图实验" : "社区八席检查")+
                   (privateEnabled ? " · 允许 FF44 私人房" : " · 仅单机演练"),true);
        }
        catch(Exception e)
        {
            loaded=false;
            Log.LogError(e);
            Status("未启用 · "+e.GetBaseException().Message,true);
            try { harmony.UnpatchSelf(); } catch(Exception ex) { Log.LogError(ex); }
        }
    }

    static void Title(object __instance)=>Rename(__instance,"_scenarioConfig","ScenarioTitle");
    static void Detail(object __instance)=>Rename(__instance,"_selectedScenarioConfig","ScenarioName");
    static void SetupTitle(object __instance)=>Rename(__instance,"_scenarioConfig","ScenarioName");
    static void Rename(object vm,string field,string key)
    {
        try {
            if(loaded && Maybe(vm,field) is object c && Text(c,"Identifier").Equals(Factory,StringComparison.OrdinalIgnoreCase))
                Set(vm,key,TwinBeacons.Map.Name+" · 钢铁迷宫");
        } catch(Exception e) {instance?.Log.LogWarning(e.GetBaseException().Message);}
    }
    static void Restore()
    {
        twin=null; units=null;currentBattle=null;initial=null;
        audit=monitor=false; deployment=null; opening=null;
        var old=variant; variant=null;
        try { old?.Restore(); }
        catch(Exception e) { loaded=false; Status("恢复配置失败，请重启游戏 · "+e.GetBaseException().Message); }
    }
    static void Clear() { session.Clear(); selected=""; Restore(); }

    static void Room(object __instance)
    {
        if(!loaded) return;
        try
        {
            if(!session.FromRoom(__instance,privateEnabled,Environment.TickCount64))
            {
                Status("已跳过本局。联机只在指定地图、名为 FF44 的非排位私人新房间启用。",true);
                return;
            }
            Status("已识别 FF44 私人房，等待新对局 · "+session.Map,true);
        }
        catch(Exception e) { session.Clear(); Status("无法确定私人房，跳过 · "+e.GetBaseException().Message,true); }
    }

    static void Online(object __0,bool __7) => Begin(__0,true,__7);
    static void Local(object __0,bool __5) => Begin(__0,false,__5);
    static void Begin(object scenario,bool multiplayer,bool saved)
    {
        Restore();
        if(!loaded) { session.Clear(); return; }
        try
        {
            var id=Text(scenario,"Identifier");
            instance?.Log.LogInfo($"Start {id} multiplayer={multiplayer} saved={saved}");
            if(standalone && !id.Equals(Factory,StringComparison.OrdinalIgnoreCase)) { session.Clear(); return; }
            if(session.Start(id,multiplayer,saved,Environment.TickCount64))
                Status("等待战斗初始化 · "+session.Map,true);
            else Status("当前对局未启用 FourFront。请核对模式、地图、房名和隐私设置。",true);
        }
        catch(Exception e) { session.Clear(); Status("跳过初始化 · "+e.GetBaseException().Message,true); }
    }

    static void Prepare(object __1,object __4,bool __5,bool __6,int __8)
    {
        if(!loaded || audit || variant!=null || session.Map.Length==0) return;
        try
        {
            selected=Text(__1,"Identifier");
            instance?.Log.LogInfo($"SetupBattle {selected} multiplayer={__5} saved={__6} tick={__8}");
            Require(session.Consume(selected,__5,__6,__8,Environment.TickCount64),"房间或地图变更、加载超时或非新开局");
            string mode=Text(__4,"ScenarioModes");
            Require(!mode.Contains("Campaign") && !mode.Contains("Crusade") && !mode.Contains("TheLastStand"),
                    "只支持新建遭遇战");
            online=__5;
            int n=Items(Call(__4,"GetPlayableSlots")).Length;
            Status(selected+" · "+(online ? "FF44 私人房" : "单机演练")+" · 初始可玩席位 "+n,true);
            if(n==8 || !standalone)
            {
                Status("等待社区插件部署，仅读取结果");
            }
            else
            {
                Require(n==6,"没有检测到原生六席，未修改本局");
                bool custom=selected.Equals(Factory,StringComparison.OrdinalIgnoreCase);
                void Trace(string line)=>instance?.Log.LogInfo(line);
                var candidate=new Variant(__1,__4,online,Game("KingArt.BattleLib.Config.OperatorConfigs.AIOperatorConfig"),
                    Trace,custom);
                candidate.Commit();
                variant=candidate;
                monitor=!online;
                if(custom) {
                    twin=new TwinOpening(candidate,Trace);
                    units=new Units(candidate.Match,candidate.Id,Trace);
                    Status(TwinBeacons.Map.Name);
                } else deployment=new Deployment(candidate) { Trace=Trace };
                Status($"已准备八席，等待引擎创建八个总部。第四位为原 {candidate.Match.Fourth.Id} 号位");
            }
            audit=true;
        }
        catch(Exception e) { instance?.Log.LogError(e); Clear(); Status("未能应用 · "+e.GetBaseException().Message); }
    }

    static void Capture(object __instance)
    {
        if(audit && twin!=null) {
            try { if(currentBattle!=null) Sample(currentBattle,"structure"); twin.Capture(__instance); } catch(Exception e) { Failed(e); }
            return;
        }
        if(!audit || deployment==null || deployment.Complete) return;
        try { deployment.Capture(__instance); }
        catch(Exception e) { Failed(e); }
    }
    static void CaptureUnit(object __instance)
    {
        if(!audit || units==null || units.Complete)return;
        try {
            if(currentBattle!=null) Sample(currentBattle,"unit");
            units.Capture(__instance);
        } catch(Exception e) { Failed(e); }
    }
    static bool sampling;
    static void Sample(object battle,string stage)
    {
        if(initial!=null || sampling || variant==null || twin==null || twin.Complete)return;
        try {
            sampling=true;
            var system=Get(battle,"ResourceSystem");
            var get=Method(system.GetType(),"GetResource",2);
            var kind=get.GetParameters()[1].ParameterType;
            var match=variant!;
            float Value(int i,string name)=>Convert.ToSingle(get.Invoke(system,new[]{match.Id(i),Enum.Parse(kind,name)}));
            var amounts=Enumerable.Range(1,8).Select(i=>(Req:Value(i,"Requisition"),Power:Value(i,"Power"))).ToArray();
            if(amounts.All(f=>f.Req>0)){
                initial=amounts;
                Status($"开局资源采样阶段 {stage}，征调 "+string.Join(" / ",amounts.Select(r=>r.Req)));
            }
        } catch(Exception ex){instance?.Log.LogWarning(ex.GetBaseException().Message);}
        finally {sampling=false;}
    }
    static void Failed(Exception e)
    {
        instance?.Log.LogError(e);
        audit=false;
        Status("开局检查失败，请退出本局 · "+e.GetBaseException().Message);
    }
    static void BeforeTick(object __instance,int __0)
    {
        if(audit && twin!=null) {currentBattle=__instance; if(__0==0)Sample(__instance,"tick 0");}
        if(!audit || deployment==null || deployment.Complete) return;
        try
        {
            if(__0<2) instance?.Log.LogInfo("Deployment tick "+__0);
            Require(__0<=30,"错过开局检查窗口");
            if(!deployment.TryFinish(__instance))
                Require(__0<6,"未捕获完整的六组开局建筑，停止扩展");
        }
        catch(Exception e) { Failed(e); }
    }
    static void AfterTick(object __instance,int __0)
    {
        if(monitor && __0 is 5 or 100 or 300 or 600 or 1200 or 2400)
        {
            try
            {
                var units=Check.UnitCounts(__instance);
                Status($"模拟步 {__0}，第 1 至 8 席单位数  "+string.Join(" / ",units));
                if(__0==2400) monitor=false;
            }
            catch(Exception e) { monitor=false; instance?.Log.LogWarning(e); }
        }
        if(!audit || deployment is { Complete:false }) return;
        try
        {
            if(twin!=null && !twin.Finish(__instance)) {
                Require(__0<5,"未捕获开局建筑");
                return;
            }
            if(units!=null && !units.Complete)
            {
                if(!units.Finish(__instance)) {
                    Require(__0<2,"未能确认原有席位的初始单位");
                    return;
                }
            }
            Require(__0<=30,"错过开局检查窗口");
            if(opening==null)
            {
                if (__0<10 && Items(Call(Get(__instance,"BattleSetup"),"GetPlayableSlots")).Length!=8) return;
                var rows=Check.Read(__instance);
                if(initial!=null)rows=rows.Select(r=>r with {Requisition=initial[r.Id-1].Req,Power=initial[r.Id-1].Power}).ToArray();
                if(rows.Any(x=>x.Hqs==0) && __0<10) return;
                Status(string.Join(Environment.NewLine,rows.Select(x=>FormattableString.Invariant(
                    $"席 {x.Id}  队 {x.Team}  {(x.Human ? "玩家" : "AI")}  {x.Faction}  总部 {x.Hqs}  ({x.At.X:F1}, {x.At.Y:F1})  征调 {x.Requisition:F1}  电力 {x.Power:F1}"))));
                opening=rows;
            }
            if(!Check.Planners(__instance,opening))
            {
                Require(__0<30,"本机未能确认每个 AI 都有独立的控制逻辑");
                return;
            }
            audit=false;
            Status("已确认每个 AI 的独立控制器，共 "+opening.Count(r=>r.Ai)+" 个");
            if(twin!=null)
            {
                var counts=Check.UnitCounts(__instance);
                Status("初始单位数 "+string.Join(" / ",counts));
                Require(counts.All(n=>n>0),"存在缺少开局部队的席位");
                Require(variant!=null && variant.Match.Donors.Select((s,i)=>counts[s.Id-1]==counts[6+i]).All(x=>x),
                    "新增席位初始编队数与原阵营不符");
            }
            string result=Check.Validate(opening,online,variant?.Match);
            Status(result+"\n开局核对码 "+Check.Fingerprint(selected,opening));
        }
        catch(Exception e) { Failed(e); }
    }
}
