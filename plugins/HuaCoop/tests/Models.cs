// Contract tests for real patch code with small in-memory doubles. The stock
// economy and Unity are not emulated. Purchases below model the data contract.
global using HarmonyLib;
global using HuaCoop;
global using KingArt.BattleLib.Resources;
global using KingArt.BattleLib.Data;
global using KingArt.BattleLib.Data.Conditions;
global using KingArt.BattleLib.Factions;
global using KingArt.BattleLib.BattlePlan;
global using KingArt.UI.ViewModels;
global using Il2CppInterop.Runtime.InteropTypes.Arrays;
global using U=Copy;
using System.Reflection;
using Slot=Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel;
using Rows=Il2CppSystem.Collections.ObjectModel.ObservableCollection<Assets.Code.UI.com.kingart.dow.ui.Party.PlayerSlotViewModel>;
namespace HarmonyLib {
    class HarmonyPatch:Attribute{public HarmonyPatch(Type type,string name){}}
    class HarmonyPriority:Attribute{public HarmonyPriority(int v){}}
    class HarmonyBefore:Attribute{public HarmonyBefore(string v){}}
    class HarmonyFinalizer:Attribute{}
    static class Priority{internal const int Last=0,First=800;}
}
namespace Il2CppSystem.Collections.Generic{class List<T>:System.Collections.Generic.List<T>{}}
namespace Il2CppSystem.Collections.ObjectModel{
    class ObservableCollection<T>:System.Collections.ObjectModel.ObservableCollection<T>{
        public IntPtr Pointer=Ptr.Next();
    }
}
namespace Il2CppInterop.Runtime.InteropTypes.Arrays {
    class Il2CppReferenceArray<T>:List<T>{
        public IntPtr Pointer=Ptr.Next();
        public int Length=>Count;
        public static implicit operator Il2CppReferenceArray<T>(T[] xs){
            var list=new Il2CppReferenceArray<T>();list.AddRange(xs);return list;
        }
    }
}
namespace Assets.Code.UI.com.kingart.dow.ui.Party{class PlayerSlotViewModel:Ptr{public bool Ready;}}
namespace KingArt.UI.ViewModels{
    class PartyLobbyViewModel:Ptr{
        internal GameSetupService _gameSetupService=new();
        internal Rows _playerSlots=new();
        public void RefreshPlayerSlots(){}
        public void RefreshGameSetupSlots(){}
        public void RefreshModuleSize(){}
    }
}
internal enum GameSetupType{Skirmish,Multiplayer,Other}
class GameSetupService{internal Setup CurrentSetup=new();}
class Setup{
    public GameSetupType SetupType=GameSetupType.Multiplayer;
    public int VisibleSlots=8;public bool IsRankedGame=false;
}
static class Plugin{
    public static Messages Msg=new();
    public class Messages{
        public void LogWarning(string x)=>throw new Exception(x);
        public void LogError(string x)=>throw new Exception(x);
        public void LogInfo(string x){}
    }
}
static class Extensions{
    public static T TryCast<T>(this object obj)where T:class=>obj as T;
    public static T Cast<T>(this object obj)=>(T)obj;
}
class Ptr{
    static int next;
    public static IntPtr Next()=>new IntPtr(++next);
    public IntPtr Pointer=Next();
}
class Box<T>:Ptr{public List<T> _list=new();}
namespace KingArt.BattleLib.Data.Overrides {class SkirmishOverrideCollection{}}
namespace KingArt.BattleLib.Factions {enum BattleSlotId{None}enum Faction{Ork,SpaceMarine}}
namespace KingArt.BattleLib.Data.Conditions {
    class AbstractConditionData{public bool Inverse,ValidateTargetInstead;public string UniqueId;}
    class HasVeterancyLevelConditionSimulationData:AbstractConditionData{public int Level;public bool CheckExactLevel;}
}
namespace KingArt.BattleLib.Messages.Public{
    class RelayMessage<T>{public T RelayedMessage{get;set;}}
    class UpgradeFinishedMessage{public int UpgradingEntityId{get;set;}public string UpgradeIdentifier{get;set;}}
}
namespace KingArt.BattleLib.Resources{
    enum ResourceType{Requisition,Power}
    record ResourceCost(ResourceType Key,int Value);
    class ResourceSystem{public void Plan(){}}
}
namespace KingArt.BattleLib.Upgrades {
    class UpgradeOptionModel{
        public enum UpgradeOptionStatus{Visible}
        public enum UpgradeOptionLockedReason{TemporarilyLocked}
    }
}
namespace KingArt.ListWrapper {
    class UpgradeSlotList:Box<UpgradeSlotData>{}
    class ConditionDataList:Box<HasVeterancyLevelConditonData>{}
    class UpgradeOptionList:Box<SlotUpgradeOptionData>{}
}
namespace KingArt.UI.DynamicElements.HealthBars {
    class UnitHealthBarViewModel{
        public float _healthDirtyDuration; public int EntityId{get;set;}
        public void UpdateHealthProgress(){}
        public void HandleUpgradeFinishedMessageFromManager(){}
    }
}
namespace KingArt.Localization.Internal.Text{class LocalizationTextManager{}}
class AddDefaultModelToUnitActionConfigData:Ptr {
    public string Id;public ActionSim SimulationData=new();
    public class ActionSim:Ptr{public int Amount;}
}
class UpgradeData:Ptr{
    public static readonly Dictionary<string,UpgradeData> DataByName=new();
    public Box<AddDefaultModelToUnitActionConfigData> UpgradeEffects=new();
    public string name,_identifier,DisplayName,LocaKeyNameOverride,LocaKeyDescriptionOverride;
    public bool HideIfConditionsFail;
    public Sim SimulationData=new();
    public class Sim:Ptr{
        public Faction Faction;public string SlotTag;public bool Removable;
        public object _skirmishOverrides,_cachedCombinedUpgradeCosts;public float _upgradeTime,RatingForSkirmishMultiplier;
        public int RatingForSkirmishAddition;public ResourceCost[] _upgradeCost;
        public float UpgradeTime=>_upgradeTime;public ResourceCost[] UpgradeCost=>_upgradeCost;
    }
    public void Register()=>DataByName.Add(_identifier,this);
}
static class Copy{
    public static readonly PartyLobbyView Only=new();
    public static T[] FindObjectsOfType<T>()=>new[]{(T)(object)Only};
    public static UpgradeData Instantiate(UpgradeData src){
        var data=new UpgradeData();
        data.UpgradeEffects._list.Add(new());
        return data;
    }
}
class HasVeterancyLevelConditonData{
    public string Id;public HasVeterancyLevelConditionSimulationData SimulationData;public bool DisplayInToolTip;
}
class SlotUpgradeOptionData{
    public UpgradeData Upgrade;public KingArt.ListWrapper.ConditionDataList UpgradeConditions;public UpgradeOptionSimulationData SimulationData;
}
namespace KingArt.BattleLib.Data {class UpgradeOptionSimulationData{public string UpgradeDataIdentifier;public AbstractConditionData[] Conditions;}}
enum UpgradeSlotType{Single}
class UpgradeSlotSimulationData{
    public string SlotTag,PreInstalledUpgradeIdentifier;public UpgradeSlotType SlotType;
    public List<UpgradeOptionSimulationData> AvailableUpgradeOptions;public bool IgnoreUpgradeActions;
}
class UpgradeSlotData{
    public string SlotTag;public UpgradeSlotType SlotType;public KingArt.ListWrapper.UpgradeOptionList AvailableUpgradeOptions;
    public bool IgnoreUpgradeActions;public UpgradeData PreInstalledUpgradeData;
}
class Multi<T>:List<T>{public void Remove(string key,T data)=>Remove(data);}
class UpgradeSlotsSimulationData{
    public Il2CppReferenceArray<UpgradeSlotSimulationData> UpgradeSlots;
    public static Multi<UpgradeSlotsSimulationData> DataByOwner=new();
    public static Multi<UpgradeSlotsSimulationData> AllEntries(string key)=>DataByOwner;
    public void Register(string key)=>DataByOwner.Add(this);
}
interface IAbstractSystemData{}
class UpgradeSlotsData:IAbstractSystemData{
    public string Id;public UpgradeSlotsSimulationData SimulationData;
    public KingArt.ListWrapper.UpgradeSlotList UpgradeSlots;
    internal static Multi<UpgradeSlotsData> DataByIdentifier=new();
    public void Register(List<UpgradeSlotsSimulationData> system,string key){
        system.Add(SimulationData);DataByIdentifier.Add(this);SimulationData.Register(key);
    }
}
class UnitData {
    public static Dictionary<string,UnitData> DataByName=new();
    public Box<IAbstractSystemData> UnitySystemData=new();
    public Sim SimulationData=new();
    public class Sim {public List<UpgradeSlotsSimulationData> SystemData=new();}
}
class UnitSimulationData{
    public static readonly HashSet<string> types=new();
    public static bool HasEntry(string key)=>types.Contains(key);
}
static class Battle{
    public static Catalog UpgradeSystem=new();
    public class Catalog{
        internal List<(int,string)> Offers=new();
        public void SetUpgradeOptionStatus(BattleSlotId seat,string key,object visible,object why)=>Offers.Add(((int)seat,key));
    }
}
namespace KingArt.BattleLib.BattlePlan{
    class IdentifierWaveSpawnScriptingConfig{public int SUID;public string UnitIdentifier;}
    class UnitWaveGroupConfig{
        public string Identifier="T03_0E_00_N1_02";public Rows WaveSpawns=new();
        public class Rows{public List<IdentifierWaveSpawnScriptingConfig> Value=new();}
    }
    class Wave{public List<UnitWaveGroupConfig> WaveGroups=new(){new()};}
    class BattlePlanConfig {
        public string Identifier=Reserves.Map;
        public Plan Data=new();
        public class Plan{public List<Sequence> WaveSequences=new(){new()};}
        public class Sequence{public List<Wave> Waves=Enumerable.Range(0,20).Select(_=>new Wave()).ToList();}
    }
}
class ModelTests {
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static void Seats(){
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        var pre=typeof(Lobby).GetMethod("Prefix",flags);var post=typeof(Lobby).GetMethod("Postfix",flags);
        var finish=typeof(Lobby).GetMethod("Finalizer",flags);
        var vm=new PartyLobbyViewModel();var bound=vm._playerSlots;
        var setup=vm._gameSetupService.CurrentSetup;
        int changes=0;bound.CollectionChanged+=(_,_)=>changes++;
        void Refresh(bool adjust=false,bool abort=false){
            object[] args={vm,false};pre.Invoke(null,args);
            bool expected=setup.VisibleSlots==8&&bound.Count==8&&!setup.IsRankedGame&&setup.SetupType!=GameSetupType.Other;
            Check((bool)args[1]==expected,"scope");
            while(vm._playerSlots.Count>6)vm._playerSlots.RemoveAt(6);
            while(vm._playerSlots.Count<6)vm._playerSlots.Add(new Slot());
            if(adjust)vm._playerSlots[1]=new Slot();
            if(!abort)post.Invoke(null,args);
            finish.Invoke(null,args);
            Check(vm._playerSlots==bound,"binding restored");
            if(abort)return;
            while(bound.Count<setup.VisibleSlots)bound.Add(new Slot());
        }
        Refresh();Check(bound.Count==8,"fill");var seventh=bound[6];var eighth=bound[7];
        changes=0;
        for(int i=0;i<2000;i++){
            bound[7].Ready=(i%2)!=0;
            Refresh(abort:i%37==0);
            Check(bound.Count==8&&bound[6]==seventh&&bound[7]==eighth&&bound[7].Ready==((i%2)!=0),"retained");
        }
        Check(changes==0,"structural churn");Refresh(true);Check(changes==1,"native replacement forwarded");
        setup.VisibleSlots=6;Refresh();Check(bound.Count==6,"return 6");
        setup.VisibleSlots=8;Refresh();setup.IsRankedGame=true;Refresh();
        setup.IsRankedGame=false;setup.SetupType=GameSetupType.Other;Refresh();
        Console.WriteLine("PASS 2000 simulated 6/8 refreshes including errors, no extra live rows, flags, native replacement and map change");
    }
    static void Upgrade(){
        var stock=new UpgradeData{_identifier="upg_ork_shootaboy_moremodels"};
        var act=new AddDefaultModelToUnitActionConfigData();act.SimulationData.Amount=2;
        stock.UpgradeEffects._list.Add(act);stock.Register();
        var unit=UnitData.DataByName[Bladeguard.Key]=new();
        var enable=typeof(Bladeguard).GetNestedType("Available",BindingFlags.NonPublic).GetMethod("Postfix",BindingFlags.NonPublic|BindingFlags.Static);
        for(int cycle=0;cycle<5;cycle++){
            var native=new UpgradeSlotsData{SimulationData=new(){UpgradeSlots=new[]{new UpgradeSlotSimulationData()}},UpgradeSlots=new()};
            native.UpgradeSlots._list.Add(new(){SlotTag="original"});
            var savedUI=native.UpgradeSlots;var savedSim=native.SimulationData.UpgradeSlots;
            int first=cycle%2;
            if(first>0)unit.UnitySystemData._list.Add(native);
            Bladeguard.Begin(new[]{1,3});enable.Invoke(null,null);enable.Invoke(null,null);
            Check(Battle.UpgradeSystem.Offers.Count==6,"once per seat");
            Battle.UpgradeSystem.Offers.Clear();
            var owner=(UpgradeSlotsData)unit.UnitySystemData._list.Single();
            var slots=owner.SimulationData.UpgradeSlots;
            Check(slots.Count==first+3&&owner.UpgradeSlots._list.Count==first+3,"slots");
            int[] ranks={3,5,7},added={1,1,2};
            for(int level=0;level<=10;level++){
                int members=3;
                for(int i=0;i<3;i++){
                    var y=owner.UpgradeSlots._list[first+i];
                    var x=slots[first+i];
                    var sim=x.AvailableUpgradeOptions.Single();
                    var condition=(HasVeterancyLevelConditionSimulationData)sim.Conditions.Single();
                    var def=UpgradeData.DataByName[sim.UpgradeDataIdentifier];
                    var cs=def.SimulationData.UpgradeCost;
                    Check(y.SlotTag==x.SlotTag&&y.SlotType==UpgradeSlotType.Single&&!x.IgnoreUpgradeActions,"single");
                    Check(y.AvailableUpgradeOptions._list.Single().Upgrade==def,"binding");
                    Check(cs.Select(z=>z.Value).SequenceEqual(new[]{Tier.All[i].Req,Tier.All[i].Power}),"pricing");
                    Check(condition.Level==ranks[i]&&!condition.Inverse&&!condition.CheckExactLevel,"gate");
                    int n=def.UpgradeEffects._list.Single().SimulationData.Amount;
                    Check(n==added[i]&&n>0,"add");
                    var paid=new HashSet<string>();
                    bool Buy(int req,int power){
                        if(level<condition.Level||req<cs[0].Value||power<cs[1].Value||!paid.Add(x.SlotTag))return false;
                        members+=n;return true;
                    }
                    Check(!Buy(0,999)&&!Buy(999,0),"insufficient budget");
                    Check(Buy(999,999)==(level>=condition.Level)&&!Buy(999,999),"duplicate or rank");
                }
                Check(members==(level<3?3:level<5?4:level<7?5:7),"members");
            }
            Bladeguard.End();Bladeguard.End();
            Check(unit.UnitySystemData._list.Count==first&&native.UpgradeSlots==savedUI&&native.SimulationData.UpgradeSlots==savedSim,"cleanup");
            Check(UpgradeSlotsSimulationData.DataByOwner.Count==0&&UpgradeSlotsData.DataByIdentifier.Count==0,"temporary cleanup");
            Check(stock.UpgradeEffects._list.Single().SimulationData.Amount==2,"template mutated");
            unit.UnitySystemData._list.Clear();
        }
        Console.WriteLine("PASS Bladeguard data contract, 55 level states, 2 resources, 3 independent one-use slots, 5 registration/restore cycles");
    }
    static void Waves(){
        var plan=new BattlePlanConfig();
        var nodes=new List<IdentifierWaveSpawnScriptingConfig>();
        foreach(var r in Reserves.Orders){
            UnitSimulationData.types.Add(r.Next);
            var row=new IdentifierWaveSpawnScriptingConfig{SUID=r.Id,UnitIdentifier=r.Old};
            plan.Data.WaveSequences[0].Waves[r.Wave-1].WaveGroups[0].WaveSpawns.Value.Add(row);nodes.Add(row);
        }
        for(int i=0;i<6;i++){
            Reserves.Begin(plan);
            Check(nodes.Select(n=>n.UnitIdentifier).SequenceEqual(Reserves.Orders.Select(r=>r.Next)),"swap");
            Reserves.End();
            Check(nodes.Select(n=>n.UnitIdentifier).SequenceEqual(Reserves.Orders.Select(r=>r.Old)),"restore");
        }
        nodes.Last().SUID=0;bool rejected=false;
        try{Reserves.Begin(plan);}catch(InvalidDataException){rejected=true;}
        Check(rejected&&nodes.Select(n=>n.UnitIdentifier).SequenceEqual(Reserves.Orders.Select(r=>r.Old)),"partial swap");
        Console.WriteLine("PASS 19 reserved spawns, 6 play/revert cycles and rejection of a changed battle plan");
    }
    static void Main(){Seats();ViewportChecks.Run();Upgrade();Waves();}
}
