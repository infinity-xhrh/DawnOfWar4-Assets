// Isolated API doubles for the real Siege and Honours sources. This tests ordering
// and lifecycle only. Actual combat and health changes are checked on the game.
using System;
using System.Linq;
using System.Text.Json;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using ChaosGuard;
using KingArt.BattleLib;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.BattlePlan;
using Pack=Il2CppSystem.Collections.Generic.List<KingArt.BattleLib.Public.Stats.StatsHandle>;
namespace Il2CppSystem.Collections.Generic {public class List<T>:System.Collections.Generic.List<T>{}}
namespace KingArt.BattleLib.Public.Stats {public record StatsHandle(int Key);}
namespace KingArt.BattleLib.Factions {public enum BattleSlotId {Neutral=0,Player=1,Wave=5}}
namespace KingArt.BattleLib.Data {
    public class UnitSimulationData {
        public object VeterancySimulationData=new object();
        int health;
        public int GetMaxHealth()=>health;
        public static bool TryGetEntry(string name,out UnitSimulationData data){
            data=new UnitSimulationData{health=BattleBook.Roster.FirstOrDefault(x=>x.Unit==name).HP};
            return data.health>0||name==Honours.Troop||name==Honours.Captain;
        }
    }
}
namespace KingArt.BattleLib.Entities {
    public class Unit {
        public int EntityId,DamageModelId,StatsHandle,VeterancyId;
        public BattleSlotId BattleSlotId=BattleSlotId.Wave;
        public string Identifier="";
        public float CurrentHealth=10000,MaxHealth=10000;
        public bool HasTrack;
        public int Rank;
    }
}
namespace KingArt.BattleLib.BattlePlan {
    public class Script {public int ScriptGroupSUID;public readonly List<int> MemberEntityIds=new();public int MembersCount=>MemberEntityIds.Count;}
    public class UnitWaveGroupConfig {
        public Script ScriptGroupData=new();public string Identifier="";
        public int Delay;
        public UnitWaveGroupConfig Cast<T>()=>this;
        public UnitWaveGroupConfig WaveSpawns=>this;
        public List<string> Value=new();
    }
    public class WaveConfig {
        public string Identifier="";public int SpawnDelay;
        public readonly List<UnitWaveGroupConfig> WaveGroups=new();
    }
    public sealed class Plan {
        public Plan BattlePlanConfig=>this;public Plan Data=>this;
        public Plan[] WaveSequences=>new[]{this};
        public List<WaveConfig> Waves=new();
        public Dictionary<int,Script> Groups=new();
        public bool GetScriptGroupBySUID(int i,out Script g,out int id){id=i;g=Groups[i];return true;}
        public Script GetScriptGroup(int i)=>Groups[i];
        public void Load(JsonElement seq){
            foreach(var v in seq.GetProperty("Waves").EnumerateArray()){
                var w=new WaveConfig{Identifier=v.GetProperty("Identifier").GetString()!,SpawnDelay=v.GetProperty("SpawnDelay").GetInt32()};
                Waves.Add(w);
                foreach(var e in v.GetProperty("WaveGroups").EnumerateArray()){
                    var g=new UnitWaveGroupConfig{Identifier=e.GetProperty("Identifier").GetString()!,Delay=(int)e.GetProperty("SpawnDelay").GetProperty("Value").GetDouble()};
                    int gid=g.ScriptGroupData.ScriptGroupSUID=e.GetProperty("ScriptGroupData").GetProperty("ScriptGroupSUID").GetInt32();
                    Groups.Add(gid,g.ScriptGroupData);w.WaveGroups.Add(g);
                    foreach(var s in e.GetProperty("WaveSpawns").GetProperty("Value").EnumerateArray())g.Value.Add(s.GetProperty("UnitIdentifier").GetString()!);
                }
            }
        }
    }
}
namespace KingArt.BattleLib {
    public class Systems {
        public bool GameIsEnding;
        public Dictionary<int,Unit> Units=new();
        public bool TryGetDamageModel(int id,out Unit u)=>Units.TryGetValue(id,out u!);
        public bool TryGetUnit(int id,out Unit u)=>Units.TryGetValue(id,out u!);
        public bool HasVeterancy(int id,out int v){v=id;return Units[id].HasTrack;}
        public int CreateVeterancy(int id,int dmg,ref int handle,object z){
            if(Units[id].HasTrack||id==1||handle!=id)throw new Exception("duplicate or wrong target");
            Units[id].HasTrack=true;Test.Note($"create:{id}");return id;
        }
        public bool TryGetLevel(int v,out int rank,out int max){rank=Units[v].Rank;max=10;return Units[v].HasTrack;}
        public void SetToLevel(int id,int level){Units[id].Rank=level;Test.Note($"rank:{id}={level}");}
        public readonly HashSet<string> Global=new();
        public readonly Dictionary<int,(int id,string key)> Handles=new();
        int handle;
        public void ToggleBattleSlotBuff(BattleSlotId id,string key,bool enable){
            if(id!=BattleSlotId.Wave||!(enable?Global.Add(key):Global.Remove(key)))throw new Exception("slot effect double apply");
            Test.Note($"order:{key}:{enable}");
        }
        public void AddMultipleBuffs(int id,string key,Pack list){
            if(Handles.Values.Contains((id,key))||id==1)throw new Exception("effect stacking");
            Handles.Add(++handle,(id,key));list.Add(new(handle));Test.Note($"link:{id}:{key}");
        }
        public void RemoveBuffs(Pack list){
            foreach(var a in list){if(!Handles.Remove(a.Key))throw new Exception("twice removed");Test.Note($"del:{a.Key}");}
        }
        public void Kill(int id){
            Units[id].CurrentHealth=0;
            foreach(var k in Handles.Keys.Where(k=>Handles[k].id==id).ToArray())Handles.Remove(k);
        }
    }
    public static class Battle {
        public static Systems Sys=new();
        public static Systems OutcomeSystem=>Sys;public static Systems BuffSystem=>Sys;
        public static Systems CombatSystem=>Sys;public static Systems UnitSystem=>Sys;public static Systems VeterancySystem=>Sys;
        public static Plan BattlePlanSystem=new();
    }
}
namespace ChaosGuard {
    internal static class DraftPlugin {
        internal static void Info(string x)=>Test.Note(x);
        internal static void Warn(string x)=>throw new Exception(x);
        internal static void Error(string x)=>throw new Exception(x);
    }
    // Native stat computation is checked independently in the game. Here we
    // model the final values so simultaneous death/health threshold cases can run.
    internal static class Endurance {
        internal static void Chief(Unit u,int lane){
            var row=BattleBook.Balance.Single(r=>r.Unit==u.Identifier);
            if(row.Goal!=ChiefVitals.Target(lane)||row.Health*4!=row.Goal)throw new Exception("chief target");
            u.CurrentHealth=u.MaxHealth=row.Goal;
            Test.Note($"promote {u.EntityId} to {row.Goal}");
        }
    }
}
internal static class Test {
    static StringBuilder stream=new();
    static int now;
    internal static void Note(string text)=>stream.Append(now).Append(' ').AppendLine(text);
    static string Run(JsonElement seq,int variant,bool tied) {
        stream=new StringBuilder();
        var s=Battle.Sys=new Systems();
        var plan=Battle.BattlePlanSystem=new Plan();plan.Load(seq);
        ChiefVitals.Reset();Honours.Validate();
        s.Units.Add(1,new Unit{EntityId=1,BattleSlotId=BattleSlotId.Player});
        var ctrl=new Siege();int tick=1,next=2;
        List<Transmission> radio=new();
        void Drain(){while(Broadcast.Read(out var t))radio.Add(t);}
        for(int wave=1;wave<=30;wave++){
            var w=plan.Waves[wave-1];
            var scheduled=w.WaveGroups.GroupBy(g=>g.Delay*16).ToDictionary(g=>g.Key,g=>g.ToArray());
            int last=scheduled.Keys.Max();
            var chiefs=new int[3];var rows=new Dictionary<int,int>();var lanes=new Dictionary<int,int>();
            for(int age=-16*w.SpawnDelay;age<=last+(wave==30?640:32);age++){
                now=tick++;
                if(scheduled.TryGetValue(age,out var due)){
                    foreach(var g in due){
                        int lane=g.Identifier[4]-'0';
                        var list=g.ScriptGroupData.MemberEntityIds;
                        foreach(string key in g.Value){
                            int id=next++;
                            var u=new Unit{EntityId=id,Identifier=key,StatsHandle=id,DamageModelId=id};
                            s.Units.Add(id,u);list.Add(id);
                            int level=int.Parse(g.Identifier.Substring(7,2));
                            rows.Add(id,level);lanes.Add(id,lane);
                            if(g.Identifier[5]=='B')chiefs[lane]=id;
                        }
                        if(variant!=0){list.Reverse();list.Add(list[0]);list.Insert(0,1);}
                    }
                }
                if(wave==30&&age>=0){
                    if(age==224){s.Units[chiefs[1]].CurrentHealth=162500;s.Units[chiefs[2]].CurrentHealth=147000;}
                    if(!tied&&age==480)s.Units[chiefs[1]].CurrentHealth=75000;
                    for(int i=0;i<3;i++)if(age==(tied?224:780+32*i))s.Kill(chiefs[i]);
                }
                ctrl.Step(now,wave-1);
                // Drain once per tick, at 5 s intervals, or never until the very
                // end: graphics, camera and voice work have no feedback path.
                if(variant==0||variant==1&&tick%80==0)Drain();
                if(wave==30&&age>=0){
                    for(int i=0;i<3;i++){
                        var read=ChiefVitals.Read(i)??throw new Exception("missing HUD");
                        if(read.Id!=chiefs[i]||read.Max!=ChiefVitals.Target(i)||read.Health!=s.Units[chiefs[i]].CurrentHealth)throw new Exception($"wrong HUD {i} at {age} tied={tied} {read} actual={s.Units[chiefs[i]].CurrentHealth}");
                    }
                    foreach(var e in s.Handles.Values){
                        if(s.Units[chiefs[lanes[e.id]]].CurrentHealth<=0)throw new Exception("orphaned lane aura");
                    }
                    if(age==64&&s.Handles.Count!=2*rows.Count)throw new Exception("pulse at 4s");
                }
            }
            foreach(var row in rows)if(s.Units[row.Key].Rank!=row.Value||!s.Units[row.Key].HasTrack)throw new Exception("veterancy");
            if(s.Handles.Count!=0||s.Units[1].HasTrack)throw new Exception("leak");
            foreach(int id in rows.Keys)s.Kill(id);
        }
        ctrl.Step(++now,30);Drain();
        if(next!=634||s.Global.Count!=0||radio.Count!=37||radio.Count(x=>x.Type==1)!=30||radio.Count(x=>x.Type==3)!=3)throw new Exception("bad final");
        foreach(var t in radio)Note("voice "+t.ToString());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stream.ToString())));
    }
    static void Main(string[] args){
        using var doc=JsonDocument.Parse(File.ReadAllText(args[0]));
        var seq=doc.RootElement.GetProperty("Data").GetProperty("WaveSequences")[0];
        foreach(bool tied in new[]{false,true}){
            var hashes=new[]{Run(seq,0,tied),Run(seq,1,tied),Run(seq,2,tied),Run(seq,0,tied)};
            if(hashes.Distinct().Count()!=1)throw new Exception("event order changed");
            Console.WriteLine($"PASS simultaneous={tied} 4 replays of 632 squads, 37 radio cues, reversed memberships, duplicate & defender IDs, immediate/delayed/no display drain and restart. Events {hashes[0]}.");
        }
    }
}
