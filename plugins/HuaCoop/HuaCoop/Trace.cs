using System.Collections.Concurrent;
using System.Text;
using Assets.Code.Gameplay.Vehicles;

namespace HuaCoop;

// Read existing game checksums only. This code never asks a validator to run,
// changes a checksum, broadcasts anything, touches orders or sets debug flags.
internal static class Trace {
    const string Version="1.1.0-rc.2";
    static volatile Session current;
    static int last=-1,frame=-1,clock=-1;
    internal static string Label(string value){
        if(string.IsNullOrEmpty(value)||value.Length>120)return "unknown";
        foreach(char c in value)if(!(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-' or '.' or '+'))return "unknown";
        return value;
    }
    internal static void Begin(string scene,bool online,int seed){
        if(!online)return;
        try{
            last=frame=clock=-1;
            current=new Session(Path.Combine(Paths.BepInExRootPath,"dumps","HuaCoop"),Label(scene),seed);
        }catch(Exception e){Plugin.Msg.LogWarning("无法创建本地诊断 "+e.GetType().Name);}
    }
    // Potential starting differences, never used to steer the simulation.
    // Only numeric faction / team values and a fixed list of registry flags.
    internal static void Catalog(BattleSetup setup){
        var s=current;if(s==null)return;
        try{
            var entries=new SortedDictionary<int,string>();
            foreach(var slot in setup.Slots){
                int index=(int)slot.BattleSlotId;
                if(index>0)entries[index]=$"{index}-{(int)slot.ChosenFaction}-{(int)slot.ChosenTeam}";
            }
            var code=new StringBuilder();
            foreach(string unit in Reserves.Orders.Select(r=>r.Next).Distinct().OrderBy(x=>x,StringComparer.Ordinal))
                code.Append(UnitSimulationData.HasEntry(unit)?'1':'0');
            foreach(var t in Tier.All)code.Append(UpgradeData.DataByName.ContainsKey(t.Key)?'1':'0');
            s.Add("S\t"+string.Join(".",entries.Values)+"\t"+code);
        }catch(Exception e){s.Add("E\t0\t"+e.GetType().Name);}
    }
    internal static void End(){
        var old=current;current=null;old?.Finish();
    }
    sealed class Session {
        readonly BlockingCollection<string> queue=new(256);
        readonly string folder,name;
        internal Session(string dir,string scene,int seed){
            folder=dir;
            name="Hua-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff",System.Globalization.CultureInfo.InvariantCulture)+".tsv";
            queue.Add($"HUA1\t{Version}\t7153.120364\t{scene}\t{seed}");
            new Thread(Write){IsBackground=true,Name="Hua local diagnostics",Priority=ThreadPriority.BelowNormal}.Start();
        }
        internal void Add(string line){
            try{queue.TryAdd(line);}catch(InvalidOperationException){}
        }
        internal void Finish(){queue.CompleteAdding();}
        void Write(){
            try{
                Directory.CreateDirectory(folder);
                using var file=new StreamWriter(new FileStream(Path.Combine(folder,name),FileMode.CreateNew,
                    FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
                foreach(string row in queue.GetConsumingEnumerable()){
                    file.WriteLine(row);file.Flush();
                }
            }catch(Exception e){Plugin.Msg.LogWarning("诊断文件未写入 "+e.GetType().Name);}
        }
    }
    static bool Sample(int tick)=>tick>=0&&(tick<96||tick%16==0);
    static void Check(Battle battle,int tick){
        var s=current;
        if(s==null||tick<=last||!Sample(tick))return;
        try{
            uint sum=0;
            bool got=battle.TryGetChecksum(tick,ref sum);
            ChecksumCollection data;
            bool detail=battle.TryGetDetailedChecksumForTick(tick,out data)&&data!=null&&data.Tick==tick;
            if(!got){
                if(!detail)return;
                sum=data.Checksum;
            }
            var line=new StringBuilder(640).Append("C\t").Append(tick).Append('\t').Append(sum.ToString("X8"));
            if(detail&&data.Checksums!=null){
                foreach(var kv in data.Checksums){
                    string key=Label(kv.Key);
                    if(key!="unknown")line.Append('\t').Append(key).Append('=').Append(kv.Value.ToString("X8"));
                }
            }
            last=tick;s.Add(line.ToString());
        }catch(Exception ex){s.Add("E\t"+tick+"\t"+ex.GetType().Name);last=tick;}
    }
    [HarmonyPatch(typeof(Battle),nameof(Battle.ComputeTick))]
    static class Tick{
        [HarmonyPriority(Priority.Last-150)]
        static void Postfix(Battle __instance,int __0){
            if(current==null)return;
            Volatile.Write(ref clock,__0);
            Check(__instance,__0-1);Check(__instance,__0);
        }
    }
    [HarmonyPatch(typeof(Battle),nameof(Battle.ComputeChecksum))]
    static class Results{
        static void Postfix(Battle __instance,int __0){
            if(current==null)return;
            Check(__instance,__0);
        }
    }
    [HarmonyPatch(typeof(Game),nameof(Game.OnAsyncErrorReceived))]
    static class Failure{
        static void Prefix(int __0,int __1){
            var s=current;if(s==null)return;
            s.Add($"A\t{__0}\t{__1}");
            Plugin.Msg.LogWarning($"游戏报告失步，起点 {__0}，收到时 {__1}。请保存各端 BepInEx/dumps/HuaCoop 中的同局文件。");
        }
    }
    // This is only a visual symptom. It is never used to infer a simulation error.
    [HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.Interpolate))]
    static class Frames{
        static void Postfix(){
            var s=current;if(s==null)return;
            int f=UnityEngine.Time.frameCount;
            if(frame==f)return;frame=f;
            int ms=(int)(UnityEngine.Time.unscaledDeltaTime*1000f);
            if(ms>=100)s.Add($"F\t{Volatile.Read(ref clock)}\t{ms}");
        }
    }
}
