// Drag two to four same-match .tsv files onto 04, or use --json and paths.
// Only compare completed, shared simulation samples. A stutter is not a verdict.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.IO;
using System.Web.Script.Serialization;

static class Compare {
    sealed class Sample {
        public string Total;
        public SortedDictionary<string,string> Systems=new SortedDictionary<string,string>(StringComparer.Ordinal);
    }
    sealed class Log {
        public string[] Header;
        public SortedDictionary<int,Sample> Rows=new SortedDictionary<int,Sample>();
        public int? Event;
        public int? Received;
        public int Worst;
        public int WorstTick;
        public int Warnings;
        public string Setup;
        public string Registry;
    }
    static int Num(string text){
        int value;
        if(!Int32.TryParse(text,System.Globalization.NumberStyles.AllowLeadingSign,System.Globalization.CultureInfo.InvariantCulture,out value))
            throw new InvalidDataException("无法识别的整数");
        return value;
    }
    static void Need(bool ok,string msg="诊断文件格式错误"){if(!ok)throw new InvalidDataException(msg);}
    static bool Label(string x){return Regex.IsMatch(x,@"\A[A-Za-z0-9_.+\-]{1,120}\z",RegexOptions.CultureInvariant);}
    static bool Hex(string x){return Regex.IsMatch(x,@"\A[A-F0-9]{8}\z",RegexOptions.CultureInvariant);}
    static Log Read(string n){
        var file=new FileInfo(n);
        Need(file.Exists && file.Length<=33554432 && file.Extension.Equals(".tsv",StringComparison.OrdinalIgnoreCase),"请使用 32 MiB 内的 Hua 诊断 TSV 文件");
        var log=new Log();
        using(var f=new StreamReader(file.FullName,new UTF8Encoding(false,true),true)){
            log.Header=(f.ReadLine()??"").Split('\t');
            Need(log.Header.Length==5&&log.Header[0]=="HUA1"&&log.Header.All(Label),"缺少 HUA1 文件头");
            Num(log.Header[4]);
            string line;int count=0;
            while((line=f.ReadLine())!=null){
                Need(++count<=100000&&line.Length<=65536,"诊断文件超出限制");
                var v=line.Split('\t');
                Need(v.Length>=3);
                if(v[0]=="S"){
                    Need(log.Setup==null&&v.Length==3&&Regex.IsMatch(v[1],@"\A[0-9.\-]{1,240}\z")&&Regex.IsMatch(v[2],@"\A[01]{8}\z"));
                    log.Setup=v[1];log.Registry=v[2];continue;
                }
                int tick=Num(v[1]);
                switch(v[0]){
                    case "C":
                        Need(tick>=0&&Hex(v[2])&&!log.Rows.ContainsKey(tick),"重复或无效的模拟采样");
                        var row=new Sample{Total=v[2]};
                        for(int i=3;i<v.Length;i++){
                            var key=v[i].Split('=');
                            Need(key.Length==2&&Label(key[0])&&Hex(key[1])&&!row.Systems.ContainsKey(key[0]));
                            row.Systems.Add(key[0],key[1]);
                        }
                        log.Rows.Add(tick,row);break;
                    case "F":
                        int ms=Num(v[2]);Need(v.Length==3&&ms>=0);
                        if(ms>log.Worst){log.Worst=ms;log.WorstTick=tick;}
                        break;
                    case "A":
                        int received=Num(v[2]);Need(v.Length==3&&tick>=0&&received>=0);
                        if(log.Event==null||tick<log.Event){log.Event=tick;log.Received=received;}
                        break;
                    case "E":Need(v.Length==3&&Label(v[2]));log.Warnings++;break;
                    default:throw new InvalidDataException("未知记录");
                }
            }
        }
        return log;
    }
    static readonly Dictionary<string,object> report=new Dictionary<string,object>();
    static int Done(int rc,string status,string summary,bool machine){
        report["status"]=status;report["description"]=summary;report["exitCode"]=rc;
        if(machine)Console.WriteLine(new JavaScriptSerializer().Serialize(report));
        else Console.WriteLine(summary);
        return rc;
    }
    static int Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        bool machine=args.Contains("--json");
        string[] paths=args.Where(x=>x!="--json").ToArray();
        if(paths.Length<2||paths.Length>4)return Done(2,"usage","请把同局 2 至 4 份 Hua-*.tsv 一起拖到诊断工具。第一份用房主的记录。",machine);
        try{
            Need(paths.Select(x=>Path.GetFullPath(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count()==paths.Length,"请使用不同玩家的文件");
            var files=paths.Select(Read).ToArray();
            if(!files.All(x=>x.Header.SequenceEqual(files[0].Header))||files[0].Header[3]=="unknown")
                return Done(3,"different_match","版本、地图或随机种子不一致，无法当作同一局比较。",machine);
            report["version"]=files[0].Header[1];report["map"]=files[0].Header[3];
            var info=files.Select((log,i)=>new {peer=i+1,samples=log.Rows.Count,asyncTick=log.Event,receivedTick=log.Received,
                peakOver100ms=log.Worst,peakTick=log.WorstTick,captureErrors=log.Warnings}).ToArray();
            report["peers"]=info;
            if(!machine){
                Console.WriteLine("联机对照  "+files[0].Header[1]+"  "+files[0].Header[3]);
                foreach(var p in info)Console.WriteLine("第 {0} 端  {1} 次采样，游戏报告失步 {2}，百毫秒以上最慢帧 {3}，采集错误 {4}",
                   p.peer,p.samples,p.asyncTick.HasValue?"T"+p.asyncTick+"（收到时 T"+p.receivedTick+"）":"未记录",
                   p.peakOver100ms==0?"未记录":p.peakOver100ms+" ms（T"+p.peakTick+"）",p.captureErrors);
            }
            bool setupDiff=files.Where(x=>x.Setup!=null).Select(x=>x.Setup).Distinct().Skip(1).Any();
            bool catalogDiff=files.Where(x=>x.Registry!=null).Select(x=>x.Registry).Distinct().Skip(1).Any();
            report["differentTeamsOrFactions"]=setupDiff;report["differentRegistrationFlags"]=catalogDiff;
            if(!machine&&setupDiff)Console.WriteLine("各端开局席位、阵营或队伍不同，请核对开局设置。");
            if(!machine&&catalogDiff)Console.WriteLine("各端载入时的单位或升级登记不同。请全员重启到同一版本后再比对。登记差异也可能来自前一局的缓存。");
            int? first=null,previous=null;int common=0,all=0;
            var differences=new SortedSet<string>(StringComparer.Ordinal);
            var ticks=files.SelectMany(x=>x.Rows.Keys).Distinct().OrderBy(x=>x);
            foreach(int t in ticks){
                var present=files.Where(x=>x.Rows.ContainsKey(t)).ToArray();
                if(present.Length<2)continue;
                common++;if(present.Length==files.Length)all++;
                if(first.HasValue)continue;
                var rows=present.Select(x=>x.Rows[t]).ToArray();
                foreach(string key in rows.SelectMany(x=>x.Systems.Keys).Distinct()){
                    var values=rows.Where(x=>x.Systems.ContainsKey(key)).Select(x=>x.Systems[key]);
                    if(values.Distinct().Skip(1).Any())differences.Add(key);
                }
                if(rows.Select(x=>x.Total).Distinct().Skip(1).Any()||differences.Count>0)first=t;
                else if(present.Length==files.Length)previous=t;
            }
            int? notified=files.Min(x=>x.Event);
            report["overlap"]=common;report["allPeersOverlap"]=all;report["firstObservedDifference"]=first;
            report["lastFullAgreementBeforeDifference"]=previous;report["gameReportedTick"]=notified;report["systems"]=differences.ToArray();
            if(first.HasValue)return Done(4,"diverged","最早观测到差异的采样为 T"+first+"。"+
              (previous.HasValue?"此前各端最后一致的采样为 T"+previous+"。":"")+
              (differences.Count>0?"可比子系统中出现差异的有 "+String.Join("、",differences)+"。":"子系统细节不足。")+
              "请结合游戏告警和同局操作排查，不能仅凭采样判定原因。",machine);
            if(notified.HasValue)return Done(5,"game_reported","游戏报告 T"+notified+" 失步，现有采样未捕获差异。请保留原始记录。",machine);
            if(setupDiff||catalogDiff)return Done(7,"setup_difference","开局环境有差异，现有样本不足以认定失步原因。",machine);
            if(all==0)return Done(6,"insufficient","各端没有共同采样。请核对版本与对局，采样不足无法下结论。",machine);
            return Done(0,"samples_match","各端共有 "+all+" 个相同的模拟刻样本，未观察到差异。请结合覆盖范围、告警和帧时间判断。",machine);
        }catch(Exception e){return Done(2,"invalid_trace",e is InvalidDataException?e.Message:"文件不可读或格式无效。",machine);}
    }
}
