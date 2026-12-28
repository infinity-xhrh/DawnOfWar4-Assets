// .NET Framework 4.x, read-only. Build with csc /r:System.Web.Extensions.dll /codepage:65001 SolariaCheck.cs
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Reflection;
using System.Web.Script.Serialization;

class SolariaCheck {
    const string Unit=@"BepInEx\plugins\Solaria\";
    static readonly string[] Payload={"Solaria.dll","Solaria.mesh","Solaria.tex","portrait.png","bust.png"};
    public class FileRef { public string path {get;set;} public string sha256 {get;set;} public string identity {get;set;} }
    public class Map { public string id {get;set;} public string source {get;set;} public string title {get;set;} public FileRef[] files {get;set;} }
    public class Manifest {
        public string version {get;set;} public string[] payload {get;set;}
        public FileRef[] required {get;set;} public Map[] maps {get;set;}
        public string friendsVersion {get;set;} public FileRef[] friends {get;set;}
    }
    static string root;
    static string here=AppDomain.CurrentDomain.BaseDirectory;
    static SortedDictionary<string,string> files=new SortedDictionary<string,string>(StringComparer.Ordinal);
    static Dictionary<string,string> dlls=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static bool failed;
    static void Error(string text) {
        Console.ForegroundColor=ConsoleColor.Red;
        Console.WriteLine("  [!] "+text);
        Console.ResetColor();failed=true;
    }
    static string Resolve(string relative) {
        string f=Path.GetFullPath(Path.Combine(root,relative));
        if(!f.StartsWith(root,StringComparison.OrdinalIgnoreCase) &&
           !f.Equals(Path.GetFullPath(Path.Combine(root,@"..\version.txt")),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("清单路径越界");
        return f;
    }
    static string Hash(Stream s) {
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");
    }
    static void Validate(Manifest m) {
        if(m==null||m.payload==null||m.required==null||m.friends==null||m.maps==null||
           m.payload.Length!=Payload.Length||Payload.Except(m.payload).Any())
            throw new InvalidDataException("请使用同一发行包中的 Solaria-files.json。");
        foreach(var leaf in Payload){
            string rel=Unit+leaf;
            if(m.required.Count(f=>f.path==rel&&f.sha256!=null&&f.sha256.Length==64&&f.identity==null)!=1)
                throw new InvalidDataException("清单缺少资源校验值  "+rel);
        }
    }
    static bool Check(string relative,string expected) {
        string p=Resolve(relative);
        if(!File.Exists(p)){Error("缺少文件  "+relative);return false;}
        string key=relative.Replace('\\','/').ToLowerInvariant(),value;
        if(!files.TryGetValue(key,out value)) {
            if(key.StartsWith("bepinex/interop/")){
                var a=AssemblyName.GetAssemblyName(p);
                if(!String.Equals(a.Name,Path.GetFileNameWithoutExtension(p),StringComparison.OrdinalIgnoreCase)){
                    Error("依赖名不匹配  "+relative);return false;
                }
                value=a.FullName;
            }else using(var stream=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                value=Hash(stream);
            files[key]=value;
        }
        if(!String.IsNullOrEmpty(expected)&&!value.Equals(expected,StringComparison.OrdinalIgnoreCase)){
            Error("文件版本不符  "+relative);return false;
        }
        return true;
    }
    static void Plugins(Manifest m) {
        string folder=Resolve(@"BepInEx\plugins");
        if(!Directory.Exists(folder)){Error("未安装 BepInEx 插件目录");return;}
        var ext=new[]{".dll",".mesh",".tex",".png",".lod",".bin",".mrk",".json",".bundle",".assetbundle",".cfg"};
        foreach(string p in Directory.EnumerateFiles(folder,"*",SearchOption.AllDirectories)){
            string rel=p.Substring(root.Length),type=Path.GetExtension(p).ToLowerInvariant();
            if(rel.StartsWith(Unit,StringComparison.OrdinalIgnoreCase)&&
               !m.payload.Contains(rel.Substring(Unit.Length),StringComparer.OrdinalIgnoreCase))
                Error("帝国骑士·索拉利亚目录有多余文件  "+rel);
            if(type==".dll"){
                string id;
                try{id=AssemblyName.GetAssemblyName(p).Name;}catch(BadImageFormatException){id=Path.GetFileNameWithoutExtension(p);}
                if(dlls.ContainsKey(id))Error("重复插件  "+rel+"  /  "+dlls[id]);
                else dlls.Add(id,rel);
            }
            if(ext.Contains(type))Check(rel,null);
        }
        if(!dlls.ContainsKey("Solaria"))Error("未找到 Solaria 程序集");
    }
    // Solaria stands alone. CoopGateCompat itself requires all four older units.
    static void Friends(Manifest m,bool all){
        all=all||dlls.ContainsKey("CoopGateCompat");
        int n=0;
        var sets=m.friends.GroupBy(f=>Path.GetDirectoryName(f.path)).ToList();
        foreach(var group in sets){
            bool installed=group.Any(f=>f.path.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)
                &&dlls.ContainsKey(Path.GetFileNameWithoutExtension(f.path)));
            if(!all&&!installed&&!Directory.Exists(Resolve(group.Key)))continue;
            bool ok=true;
            foreach(var f in group)ok=Check(f.path,f.sha256)&&ok;
            if(ok)n++;
        }
        Console.WriteLine("好友包 "+m.friendsVersion+" 参考插件通过 "+n+" / "+sets.Count+
                          (all?"（检查全套）":"（仅检查已安装项）"));
    }
    static bool DoorstopEnabled(){
        string path=Resolve("doorstop_config.ini");
        if(!File.Exists(path))return false;
        bool general=false,enabled=false,loader=false;
        foreach(var raw in File.ReadLines(path)){
            string s=raw.Split('#',';')[0].Trim().Replace(" ","").Replace("\t","").Replace('/','\\').ToLowerInvariant();
            if(s.StartsWith("["))general=s=="[general]";
            if(!general)continue;
            if(s.StartsWith("enabled="))enabled=s=="enabled=true";
            if(s.StartsWith("target_assembly="))loader=s==@"target_assembly=bepinex\core\bepinex.unity.il2cpp.dll";
        }
        return enabled&&loader;
    }
    static int Run(string requested,string peer,string map,bool all) {
        string dir=String.IsNullOrEmpty(requested)?here:Path.GetFullPath(requested);
        if(File.Exists(dir))dir=Path.GetDirectoryName(dir);
        root=new[]{dir,Path.Combine(dir,"DawnOfWar4")}
            .FirstOrDefault(p=>File.Exists(Path.Combine(p,"DawnOfWar4.exe")));
        if(root==null)throw new DirectoryNotFoundException("将含 DawnOfWar4.exe 的文件夹拖到核对工具上，或将工具和清单放到游戏程序旁。");
        root=Path.GetFullPath(root).TrimEnd('\\','/')+"\\";
        string src=File.ReadAllText(Path.Combine(here,"Solaria-files.json"),Encoding.UTF8);
        var m=new JavaScriptSerializer().Deserialize<Manifest>(src);
        Validate(m);
        Console.WriteLine("帝国骑士·索拉利亚 "+m.version+"    本地文件核对    游戏 7153.120364");
        Console.WriteLine(root);
        foreach(var f in m.required)Check(f.path,f.identity??f.sha256);
        if(!DoorstopEnabled())Error("请检查 doorstop_config.ini 的 General 节、enabled 和 target_assembly");
        Plugins(m);
        if(!failed)Console.WriteLine("程序、依赖与索拉利亚资源通过，已扫描 "+dlls.Count+" 个插件 DLL。");
        Friends(m,all);
        int count=0;
        if(map!=null&&!m.maps.Any(a=>a.id==map))Error("未识别的自制地图  "+map);
        foreach(var g in m.maps){
            var p=Resolve(g.source);
            if(!File.Exists(p)&&!Directory.Exists(p)){
                if(map==g.id)Error("未安装指定的地图  "+g.id);
                continue;
            }
            bool ok=true;
            foreach(var e in g.files)ok=Check(e.path,e.sha256)&&ok;
            if(ok){Console.WriteLine("  通过  "+g.title);count++;}
            else Error("请检查地图、生成结果和配套插件  "+g.id);
        }
        Console.WriteLine("自制地图通过 "+count+" / "+m.maps.Length+"。原版地图无需安装自制地图。");
        if(failed)return 2;
        string data=String.Join("\n",files.Select(k=>k.Key+"="+k.Value)),code;
        using(var s=new MemoryStream(Encoding.UTF8.GetBytes(data)))code=Hash(s);
        Console.WriteLine("请和每位好友比对完整核对码。其他插件、资源或可选地图不同也会改变核对码。");
        Console.WriteLine(code);
        if(peer!=null&&!String.Equals(peer.Trim(),code,StringComparison.OrdinalIgnoreCase)){
            Error("双方文件核对码不同");return 3;
        }
        Console.WriteLine("本地文件检查通过。真实联机仍需在私人房间测试。");
        return 0;
    }
    static int Main(string[] args){
        int result=1;
        try{
            Console.OutputEncoding=new UTF8Encoding(false);
            string game=null,peer=null,map=null;
            bool friends=false;
            for(int j=0;j<args.Length;j++){
                if(args[j]=="--no-pause")continue;
                if(args[j]=="--friends")friends=true;
                else if(args[j]=="--peer"&&j+1<args.Length)peer=args[++j];
                else if(args[j]=="--map"&&j+1<args.Length)map=args[++j];
                else if(game==null&&!args[j].StartsWith("--"))game=args[j];
                else throw new ArgumentException("用法：SolariaCheck.exe 游戏目录 [--friends] [--map 地图ID] [--peer 核对码] [--no-pause]");
            }
            result=Run(game,peer,map,friends);
        }catch(Exception e){Error(e.Message);}
        if(!args.Contains("--no-pause")&&!Console.IsInputRedirected){Console.WriteLine("按回车退出。");Console.ReadLine();}
        return result;
    }
}
