// Windows .NET Framework 4.x. Read-only, offline. Build with csc /r:System.Web.Extensions.dll Check.cs
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Microsoft.Win32;

class Check
{
    public class FileRef { public string path {get;set;} public string sha256 {get;set;} }
    public class Map { public string title {get;set;} public bool oath {get;set;} public string plugin {get;set;} public string code {get;set;}
        public FileRef[] files {get;set;} public FileRef[] output {get;set;} }
    public class Manifest { public string release {get;set;} public string code {get;set;}
        public FileRef[] required {get;set;} public Map[] maps {get;set;} }
    static string root;
    static string here = AppDomain.CurrentDomain.BaseDirectory;
    static string[] dlls;
    static string Resolve(string path) { return Path.GetFullPath(Path.Combine(root,path)); }
    static string Hash(string path){
        using(var sha=SHA256.Create())
        using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    }
    static void Print(string s,ConsoleColor c){
        Console.ForegroundColor=c;
        Console.WriteLine(s);
        Console.ResetColor();
    }
    static void Warn(string s){ Print(s,ConsoleColor.Yellow); }
    static void Good(string s){ Print(s,ConsoleColor.Green); }
    static bool Verify(FileRef[] files){
        bool ok=true;
        foreach(var f in files){
            var p=Resolve(f.path);
            if(!File.Exists(p)){Warn("    缺少  "+f.path);ok=false;}
            else if(!String.Equals(f.sha256,Hash(p),StringComparison.OrdinalIgnoreCase)){
                Warn("    不符  "+f.path);ok=false;
            }
        }
        return ok;
    }
    static IEnumerable<string> Candidates(string requested){
        if(!String.IsNullOrWhiteSpace(requested)){
            string p=Path.GetFullPath(requested.Trim().Trim('"'));
            if(File.Exists(p))p=Path.GetDirectoryName(p);
            yield return p;
            yield return Path.Combine(p,"DawnOfWar4");
            yield break;
        }
        yield return here;
        string steam=null;
        try{steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;}
        catch(System.Security.SecurityException){}
        catch(UnauthorizedAccessException){}
        if(!String.IsNullOrEmpty(steam)){
            const string rel=@"steamapps\common\DawnOfWar4\DawnOfWar4";
            yield return Path.Combine(steam,rel);
            string vdf=Path.Combine(steam,@"steamapps\libraryfolders.vdf");
            if(File.Exists(vdf)){
                foreach(string line in File.ReadLines(vdf)){
                    var a=line.Split('"');
                    if(a.Length>=4 && a[1]=="path")yield return Path.Combine(a[3].Replace(@"\\",@"\"),rel);
                }
            }
        }
        foreach(var d in DriveInfo.GetDrives())
            if(d.DriveType==DriveType.Fixed)yield return Path.Combine(d.Name,@"SteamLibrary\steamapps\common\DawnOfWar4\DawnOfWar4");
    }
    static string AssemblyId(string f){
        try{return AssemblyName.GetAssemblyName(f).Name;}
        catch(BadImageFormatException){return Path.GetFileNameWithoutExtension(f);}
    }
    static bool One(string name){
        var found=dlls.Where(f=>String.Equals(AssemblyId(f),name,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(found.Length==1)return true;
        Warn("    重复或缺失  "+name+"  "+found.Length+" 份");
        foreach(var f in found)Console.WriteLine("    "+f);
        return false;
    }
    static int VerifyGame(string requested){
        root=Candidates(requested).FirstOrDefault(p=>File.Exists(Path.Combine(p,"DawnOfWar4.exe")));
        if(root==null)throw new Exception("找不到游戏，请把含 DawnOfWar4.exe 的文件夹拖到联机核对工具上。");
        string src=File.ReadAllText(Path.Combine(here,"checks.json"),Encoding.UTF8);
        var m=new JavaScriptSerializer().Deserialize<Manifest>(src);
        Console.WriteLine("本机游戏  "+root);
        Console.WriteLine("特战小子  "+m.release+"    本地只读核对");
        var ok=Verify(m.required);
        string cfg=Resolve("doorstop_config.ini");
        if(!File.Exists(cfg) || !File.ReadLines(cfg).Any(line=>line.Replace(" ","").Trim().Equals("enabled=true",StringComparison.OrdinalIgnoreCase))){
            Warn("未确认 Doorstop 已启用。");ok=false;
        }
        dlls=Directory.GetFiles(Resolve(@"BepInEx\plugins"),"*.dll",SearchOption.AllDirectories);
        var main=new[]{"Kommandos"};
        foreach(var n in main)ok=One(n) && ok;
        foreach(var group in dlls.GroupBy(AssemblyId,StringComparer.OrdinalIgnoreCase))
            if(group.Count()>1 && group.Key!="Kommandos")ok=One(group.Key) && ok;
        if(Directory.GetFiles(Resolve(@"BepInEx\plugins"),"trial.once",SearchOption.AllDirectories).Length>0 ||
           File.Exists(Resolve(@"BepInEx\plugins\Kommandos\trial.done"))){
            Warn("    插件目录含测试标记，请检查并换回相应的正式版。");ok=false;
        }
        if(ok)Good("基础检查通过  "+m.code);
        else Print("基础检查失败，请核对游戏与插件版本、旧文件及安装位置。",ConsoleColor.Red);
        int count=0;
        foreach(var map in m.maps){
            Console.WriteLine("\n"+map.title);
            if(!File.Exists(Resolve(map.files[0].path))){ Warn("    未安装或不完整");continue; }
            bool match=Verify(map.files) && One("DoW4CustomMaps");
            if(map.output.Length>0){
                if(map.output.Any(f=>File.Exists(Resolve(f.path))))match=Verify(map.output) && match;
                else {Warn("    配方图尚未生成。进主菜单后退出，再核对一次。");match=false;}
            }
            string rule=!String.IsNullOrEmpty(map.plugin)?map.plugin:(map.oath?"OathGuard":null);
            if(rule!=null)match=One(rule) && match;
            if(match){Good("    文件符合参考版本  "+map.code);count++;}
            else Warn("    地图或配套插件不符，先不要开此图。");
        }
        Console.WriteLine("\n符合参考版本的自制地图  {0} / {1}。原版遭遇战无需安装这些地图。",count,m.maps.Length);
        Console.WriteLine("全员应核对基础检查码、所选地图和其他影响对战的插件。房主请创建私人遭遇战。");
        foreach(var file in dlls.OrderBy(AssemblyId,StringComparer.OrdinalIgnoreCase))
            if(!main.Contains(Path.GetFileNameWithoutExtension(file)))
                Console.WriteLine("    "+Path.GetFileName(file)+"  "+Hash(file).Substring(0,12));
        return ok ? 0 : 2;
    }
    static int Main(string[] args){
        int code=1;
        try{
            Console.OutputEncoding=new UTF8Encoding(false);
            code=VerifyGame(args.FirstOrDefault(a=>a!="--no-pause"));
        }catch(Exception e){Warn(e.Message);}
        if(!args.Contains("--no-pause") && !Console.IsInputRedirected){
            Console.WriteLine("\n按回车退出。");
            Console.ReadLine();
        }
        return code;
    }
}


