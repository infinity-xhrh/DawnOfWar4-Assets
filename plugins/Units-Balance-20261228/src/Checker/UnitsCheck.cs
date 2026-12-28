// Compile with the .NET Framework 4 compiler. No writes, networking or plug-in execution.
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using Microsoft.Win32;

static class UnitsCheck {
    public class Entry { public string path {get;set;} public string sha256 {get;set;} public string identity {get;set;} }
    public class Map { public string id {get;set;} public string title {get;set;} public string source {get;set;} public Entry[] files {get;set;} }
    public class Manifest { public string version {get;set;} public Entry[] required {get;set;} public Map[] maps {get;set;} }
    static readonly string[] Units={"CoopGateCompat","UnitFoundry","MekGunz","KillaKans","Solemnace","Kommandos","Tankbustas","MadDread","ImperialPaladin","Solaria","PhantomTitan"};
    static readonly string[] Incompatible={"RedMork","Morkanaut","BalanceRun","GateTest","KanSurfaceCheck","TexProbe"};
    static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
    static readonly SortedDictionary<string,string> Digests=new SortedDictionary<string,string>(StringComparer.Ordinal);
    static readonly Dictionary<string,string> Libraries=new Dictionary<string,string>(Ignore);
    static readonly HashSet<string> Payload=new HashSet<string>(Ignore);
    static string root;
    static int errors;
    static string Rel(string path){return path.Substring(root.Length).Replace('\\','/');}
    static string Resolve(string rel){
        if(String.IsNullOrWhiteSpace(rel)||Path.IsPathRooted(rel))throw new InvalidDataException("清单路径无效");
        var full=Path.GetFullPath(Path.Combine(root,rel));
        if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase)&&!Ignore.Equals(full,Path.GetFullPath(Path.Combine(root,"../version.txt"))))
            throw new InvalidDataException("清单路径越界");
        if(full.Length<248||full.StartsWith(@"\\?\"))return full;
        return full.StartsWith(@"\\")?@"\\?\UNC\"+full.Substring(2):@"\\?\"+full;
    }
    static string Hash(Stream stream){
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(stream)).Replace("-","");
    }
    static string Code(string s){using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(s)))return Hash(stream);}
    static void Fail(string s){errors++;Console.WriteLine("  [!] "+s);}
    static IEnumerable<string> Candidates(string requested,string here){
        if(!String.IsNullOrWhiteSpace(requested)){
            string dir=Path.GetFullPath(requested.Trim().Trim('"'));
            if(File.Exists(dir))dir=Path.GetDirectoryName(dir);
            yield return dir;yield return Path.Combine(dir,"DawnOfWar4");yield break;
        }
        yield return here;
        yield return Environment.CurrentDirectory;
        yield return Path.GetFullPath(Path.Combine(here,@"..\..\DawnOfWar4"));
        string steam=null;
        try{steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;}
        catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
        string game=@"steamapps\common\DawnOfWar4\DawnOfWar4";
        if(!String.IsNullOrEmpty(steam))yield return Path.Combine(steam,game);
        foreach(var d in DriveInfo.GetDrives())if(d.DriveType==DriveType.Fixed)
            yield return Path.Combine(d.Name,"SteamLibrary",game);
    }
    static bool FileOK(string rel,string expected,bool identity){
        var file=Resolve(rel);int count=errors;
        if(!File.Exists(file)){Fail("缺少文件  "+rel);return false;}
        string key=rel.Replace('\\','/').ToLowerInvariant(),value;
        if(!Digests.TryGetValue(key,out value)){
            if(identity)value=AssemblyName.GetAssemblyName(file).FullName;
            else using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))value=Hash(stream);
            Digests[key]=value;
        }
        if(expected!=null&&!Ignore.Equals(expected,value))Fail("版本或内容不一致  "+rel);
        return count==errors;
    }
    static bool Verify(Entry f){
        var id=!String.IsNullOrEmpty(f.identity);
        if(!id&&(f.sha256==null||f.sha256.Length!=64))throw new InvalidDataException("清单缺少校验值 "+f.path);
        return FileOK(f.path,id?f.identity:f.sha256,id);
    }
    static void Scan(){
        var folder=Resolve("BepInEx/plugins");
        if(!Directory.Exists(folder)){Fail("未安装 BepInEx 插件目录");return;}
        var suffixes=new[]{".dll",".mesh",".tex",".png",".lod",".mrk",".bin",".json",".bundle",".assetbundle",".cfg",".rgm",".rhka"};
        foreach(var path in Directory.EnumerateFiles(folder,"*",SearchOption.AllDirectories)){
            string rel=Rel(path),ext=Path.GetExtension(path).ToLowerInvariant();
            var parts=rel.Split('/');
            if(parts.Length>3&&Units.Contains(parts[2],Ignore)&&!Payload.Contains(rel))Fail("单位目录内有多余文件  "+rel);
            if(ext==".dll"){
                string id;
                try{id=AssemblyName.GetAssemblyName(path).Name;}catch(BadImageFormatException){id=Path.GetFileNameWithoutExtension(path);}
                if(Libraries.ContainsKey(id))Fail("重复插件  "+Libraries[id]+" 与 "+rel);
                else Libraries.Add(id,rel);
                if(Incompatible.Contains(id,Ignore))Fail("发现旧版或测试插件  "+rel);
            }
            if(suffixes.Contains(ext))FileOK(rel,null,false);
        }
        foreach(var u in Units){
            string id=u=="Solemnace"?"Trazyn":u;
            if(!Libraries.ContainsKey(id))Fail("缺少程序集  "+id);
        }
    }
    static bool Loader(){
        bool general=false,enabled=false,correct=false;
        string file=Resolve("doorstop_config.ini");if(!File.Exists(file))return false;
        foreach(var line in File.ReadLines(file)){
            string s=line.Split('#',';')[0].Trim().Replace(" ","").Replace('\\','/').ToLowerInvariant();
            if(s.StartsWith("["))general=s=="[general]";
            if(!general)continue;
            if(s.StartsWith("enabled="))enabled=s=="enabled=true";
            if(s.StartsWith("target_assembly="))correct=s=="target_assembly=bepinex/core/bepinex.unity.il2cpp.dll";
        }
        return enabled&&correct;
    }
    static int Run(string dir,string peer,string map){
        string here=AppDomain.CurrentDomain.BaseDirectory;
        var path=Candidates(dir,here).FirstOrDefault(d=>File.Exists(Path.Combine(d,"DawnOfWar4.exe")));
        if(path==null)throw new DirectoryNotFoundException("请将含 DawnOfWar4.exe 的游戏目录拖到联机核对.exe 上。");
        root=Path.GetFullPath(path).TrimEnd('\\','/')+"\\";
        var json=File.ReadAllText(Path.Combine(here,"checks.json"),Encoding.UTF8);
        var m=new JavaScriptSerializer().Deserialize<Manifest>(json);
        if(m==null||m.required==null||m.maps==null||m.maps.Length!=11)throw new InvalidDataException("请使用完整的 checks.json。");
        Console.WriteLine("战争黎明 IV · 十单位平衡版 "+m.version+"    游戏 7153.120364");
        Console.WriteLine("只读核对  "+root);
        foreach(var f in m.required){
            string rel=f.path.Replace('\\','/');
            if(rel.StartsWith("BepInEx/plugins/",StringComparison.OrdinalIgnoreCase))Payload.Add(rel);
            Verify(f);
        }
        if(Payload.Count!=48||Units.Any(u=>!Payload.Contains("BepInEx/plugins/"+u+"/"+(u=="Solemnace"?"Trazyn":u)+".dll")))
            throw new InvalidDataException("单位清单不完整");
        if(!Loader())Fail("请检查 doorstop_config.ini 中的 enabled 和 target_assembly。");
        Scan();
        if(errors==0)Console.WriteLine("10 个单位、联机组件、资源及依赖均已通过。共检测到 "+Libraries.Count+" 个插件 DLL。");
        else Console.WriteLine("基础检查未通过。请先处理上面的提示。");
        if(map!=null&&!m.maps.Any(g=>Ignore.Equals(g.id,map)))Fail("未识别的自制地图 "+map);
        int maps=0;
        foreach(var g in m.maps){
            var source=Resolve(g.source);
            bool has=Directory.Exists(source)||File.Exists(source)||Directory.Exists(Resolve("BepInEx/plugins/DoW4CustomMaps/maps/"+g.id));
            if(!has){if(Ignore.Equals(map,g.id))Fail("未安装指定地图 "+g.title);continue;}
            int old=errors;foreach(var e in g.files)Verify(e);
            if(errors==old){maps++;Console.WriteLine("  通过  "+g.title);}
            else Fail("地图文件、配方生成结果或配套插件异常  "+g.id);
        }
        Console.WriteLine("自制地图通过 "+maps+" / "+m.maps.Length+"。原版遭遇战可不装自制地图。");
        if(errors>0)return 2;
        var code=Code(String.Join("\n",Digests.Select(p=>p.Key+"="+p.Value)));
        Console.WriteLine("请和每位好友比对完整核对码。额外的插件、资源和地图也会计入。");
        Console.WriteLine(code);
        if(peer!=null&&!Ignore.Equals(code,peer.Trim())){Fail("双方文件核对码不同");return 3;}
        Console.WriteLine("本机文件一致。联机同步仍需在自建私人房间实测。");return 0;
    }
    public static int Main(string[] args){
        int result=1;try{
            // Deep custom-map template paths exceed MAX_PATH in some Steam libraries.
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
            Console.OutputEncoding=new UTF8Encoding(false);
            string rootDir=null,peer=null,map=null;
            for(int i=0;i<args.Length;i++){
                if(args[i]=="--no-pause")continue;
                if(args[i]=="--map"&&i+1<args.Length)map=args[++i];
                else if(args[i]=="--peer"&&i+1<args.Length)peer=args[++i];
                else if(rootDir==null&&!args[i].StartsWith("--"))rootDir=args[i];
                else throw new ArgumentException("用法  联机核对.exe 游戏目录 [--map 地图ID] [--peer 好友核对码] [--no-pause]");
            }
            result=Run(rootDir,peer,map);
        }catch(Exception e){Fail(e.Message);}
        if(!args.Contains("--no-pause")&&!Console.IsInputRedirected){Console.WriteLine("按回车退出。");Console.ReadLine();}
        return result;
    }
}
