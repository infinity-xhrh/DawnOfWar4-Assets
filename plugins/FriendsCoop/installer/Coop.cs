// Windows x64 / .NET Framework 4.8. No game start, credentials, registry writes or process termination.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using System.Reflection;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("Dawn of War IV - Co-op package manager")]
[assembly:AssemblyVersion(ReleasePin.Numeric)]
[assembly:AssemblyFileVersion(ReleasePin.Numeric)]

internal static class Coop {
    #pragma warning disable 0649 // JavaScriptSerializer sets these fields from hash-checked file contents.
    public sealed class UnityInfo {
        public string name, url, version, sha256;
        public int size;
        public Dictionary<string,string> files;
    }
    public sealed class MapInfo { public string id,title; public bool generated; }
    public sealed class Spec {
        public string version, gameBuild, expectedCode, loader, unitPack;
        public int schema, pluginFiles, codeEntries;
        public Dictionary<string,string> game, files, package, versions;
        public UnityInfo unity;
        public MapInfo[] maps;
    }
    public sealed class Delta { public string name,commands,sha256; public int size; }
    public sealed class Layout { public string[] @base; public string baseSha256; public Delta[] maps; }
    public sealed class B1Item { public string path, identity, sha256; }
    public sealed class B1Map { public string id; public B1Item[] files; }
    public sealed class B1 { public B1Item[] required; public B1Map[] maps; }
    public sealed class Receipt { public string id, game, version, profile; public string[] previous; }
    #pragma warning restore 0649
    sealed class Stop : Exception {
        public readonly int Number;
        public readonly string Status;
        public Stop(int code,string status,string msg):base(msg){Number=code;Status=status;}
    }
    static readonly string Here=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
    static readonly string[] Owned={"BepInEx","dotnet",".doorstop_version","doorstop_config.ini","winhttp.dll"};
    const string Marker="BepInEx/CoopRelease.id";
    const string BepCfg="BepInEx/config/BepInEx.cfg";
    const string MapPrefix="BepInEx/plugins/DoW4CustomMaps/";
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false);
    static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=4000000};
    static readonly Dictionary<string,object> Report=new Dictionary<string,object>();
    static readonly List<string> Notes=new List<string>();
    static readonly HashSet<string> Verb=new HashSet<string>(new[]{"plan","install","verify","rollback","inspect","help"},CI);
    static Spec M;
    static B1 Baseline;
    static string Mode,Game,Parent,Store,ExplicitGame,Peer,Library,BackupId;
    static bool Replace,Interactive,Machine;
    // Only internal filesystem operations use extended paths. Keep the displayed path and command-line arguments conventional.
    static string Long(string path){
        if(path.StartsWith(@"\\?\"))return path;
        path=Path.GetFullPath(path);
        return path.StartsWith(@"\\")?@"\\?\UNC\"+path.Substring(2):@"\\?\"+path;
    }
    static string Combine(string a,string b){return Path.GetFullPath(Path.Combine(a,b.Replace('/','\\')));}
    static bool Within(string p,string parent){
        return p.StartsWith(parent.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    }
    static void Require(bool test,int code,string status,string why) { if(!test)throw new Stop(code,status,why); }
    static void Note(string line){ Notes.Add(line);if(!Machine)Console.WriteLine(line); }
    static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
    static string Sha(byte[] b){using(var h=SHA256.Create())return Hex(h.ComputeHash(b));}
    static string Hash(string f){
        using(var h=SHA256.Create())
        using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite,131072,FileOptions.SequentialScan))return Hex(h.ComputeHash(s));
    }
    static bool Match(string f,string expected){return File.Exists(f)&&CI.Equals(Hash(f),expected);}
    static void NoLink(string p){
        string n=Path.GetFullPath(p);
        for(;;){
            try{Require((File.GetAttributes(Long(n))&FileAttributes.ReparsePoint)==0,19,"unsafe_path","发现链接或挂载目录，未跟随 "+n);}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
            var up=Path.GetDirectoryName(n);
            if(String.IsNullOrEmpty(up)||up==n)return;
            n=up;
        }
    }
    static string Under(string root,string rel){
        Require(!String.IsNullOrWhiteSpace(rel)&&rel.IndexOf(':')<0&&!Path.IsPathRooted(rel)&&!rel.Replace('\\','/').Split('/').Any(x=>String.IsNullOrEmpty(x)||x=="."||x==".."||x.EndsWith(" ")||x.EndsWith(".")),19,"unsafe_path","无效相对路径 "+rel);
        string dest=Combine(root,rel);
        Require(Within(dest,root),19,"unsafe_path","路径越界 "+rel);
        return dest;
    }
    static IEnumerable<string> Files(string root) {
        NoLink(root);
        if(!Directory.Exists(root))yield break;
        var stack=new Stack<string>();stack.Push(root);
        while(stack.Count!=0){
            foreach(string item in Directory.EnumerateFileSystemEntries(stack.Pop())){
                var attributes=File.GetAttributes(item);
                Require((attributes&FileAttributes.ReparsePoint)==0,19,"unsafe_path","目录内有链接 "+item);
                if((attributes&FileAttributes.Directory)!=0)stack.Push(item);
                else yield return item;
            }
        }
    }
    static void TreeSafe(string root) {
        NoLink(root);
        if(Directory.Exists(root))foreach(string path in Files(Long(root))){}
    }
    static bool Exists(string path){return File.Exists(path)||Directory.Exists(path);}
    static void WriteNew(string path,byte[] bytes){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            stream.Write(bytes,0,bytes.Length);stream.Flush();
        }
    }
    static T Load<T>(string file){return Json.Deserialize<T>(File.ReadAllText(file,Utf8));}
    static void Checked(string file,string expected){
        NoLink(file);
        Require(Match(file,expected),15,"package_invalid","发行包文件缺失或内容不符 "+Path.GetFileName(file)+"。请重新完整解压同一版 ZIP。");
    }
    static void Package(){
        Require(File.Exists(Path.Combine(Here,"Coop.exe.config")),15,"package_invalid","缺少 Coop.exe.config。请完整解压发行 ZIP，保留同级目录和文件。");
        string f=Under(Here,"manifest.json");
        Checked(f,ReleasePin.Hash);
        M=Load<Spec>(f);
        Require(M.schema==1 && M.version==ReleasePin.Version && M.maps.Length==12 && M.versions.Count==25 && !M.versions.ContainsKey("PhantomTitan") && M.versions.ContainsKey("WraithKnight"),15,"package_invalid","清单版本不匹配");
        foreach(var kv in M.package) Checked(Under(Here,kv.Key),kv.Value);
        Baseline=Load<B1>(Under(Here,"tools/checks.json"));
        Report["expectedCode"]=M.expectedCode;
        Report["pluginFiles"]=M.pluginFiles;
        Report["dlls"]=M.versions.Count;
        Report["maps"]=M.maps.Length;
        Require(Baseline.maps.Select(x=>x.id).SequenceEqual(M.maps.Select(x=>x.id))&&
            Baseline.maps.Select(x=>x.id).Distinct(CI).Count()==12,15,"package_invalid","地图清单不一致");
        Report["unitPack"]=M.unitPack;
        Report["loader"]=M.loader;
        Report["gameBuild"]=M.gameBuild;
        Note("私人遭遇战好友版 v"+M.version+"  |  游戏 "+M.gameBuild+"  |  "+M.unitPack);
        Note("安装材料校验通过。共 "+M.pluginFiles+" 个插件及地图文件，"+M.versions.Count+" 个插件 DLL，"+M.maps.Length+" 张地图。");
    }
    static void ReadArgs(string[] args){
        Machine=args.Contains("--json");Interactive=args.Contains("--interactive")&&!Machine;
        Mode=args.Length==0?"help":args[0].ToLowerInvariant();
        if(Mode=="--help"||Mode=="-h")Mode="help";
        Require(Verb.Contains(Mode),2,"usage","可用命令 inspect, plan, install, verify, rollback, help");
        var seen=new HashSet<string>();
        for(int i=1;i<args.Length;i++){
            string arg=args[i];
            Require(seen.Add(arg),2,"usage","重复参数 "+arg);
            if(arg=="--interactive"||arg=="--json")continue;
            if(arg=="--replace"&&Mode=="install"){Replace=true;continue;}
            Require(i+1<args.Length && !args[i+1].StartsWith("--"),2,"usage","参数无效或缺少值 "+arg);
            string v=args[++i].Trim().Trim('"');
            Require(v.Length>0,2,"usage","未提供有效参数 "+arg);
            if(arg=="--game"&&Mode!="inspect")ExplicitGame=v;
            else if(arg=="--library"&&(Mode=="install"||Mode=="plan"))Library=Path.GetFullPath(v);
            else if(arg=="--profile"&&Mode=="verify")Profile=Path.GetFullPath(v).TrimEnd('\\');
            else if(arg=="--peer"&&Mode=="verify"){
                Require(Regex.IsMatch(v,"^[0-9a-fA-F]{64}$"),2,"usage","--peer 需要完整 64 位十六进制核对码");
                Peer=v.ToUpperInvariant();
            } else if(arg=="--backup"&&Mode=="rollback")BackupId=v;
            else throw new Stop(2,"usage","该命令不接受参数 "+arg);
        }
    }
    static IEnumerable<string> Candidates(){
        if(ExplicitGame!=null){yield return ExplicitGame;yield break;}
        string registry=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 2272360","InstallLocation",null) as string;
        if(!String.IsNullOrWhiteSpace(registry))yield return registry;
        string steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
        string relative=@"steamapps\common\DawnOfWar4";
        if(!String.IsNullOrWhiteSpace(steam)){
            yield return Path.Combine(steam,relative);
            string vdf=Path.Combine(steam,@"steamapps\libraryfolders.vdf");
            if(File.Exists(vdf))foreach(var line in File.ReadLines(vdf)){
                var m=Regex.Match(line,"^\\s*\"path\"\\s+\"([^\"]+)\"");
                if(m.Success)yield return Path.Combine(m.Groups[1].Value.Replace(@"\\",@"\"),relative);
            }
        }
        foreach(var drive in DriveInfo.GetDrives())if(drive.DriveType==DriveType.Fixed && drive.IsReady)
            foreach(var lib in new[]{"SteamLibrary","Steam",@"Program Files (x86)\Steam","Program Files (x86)"})
                yield return Path.Combine(drive.Name,lib,relative);
    }
    static void FindGame(){
        var found=new HashSet<string>(CI);
        foreach(string path in Candidates()){
            string raw=Path.GetFullPath(path);
            if(File.Exists(raw)&&CI.Equals(Path.GetFileName(raw),"DawnOfWar4.exe"))raw=Path.GetDirectoryName(raw);
            foreach(string d in new[]{raw,Path.Combine(raw,"DawnOfWar4")}){
                string dir=Path.GetFullPath(d).TrimEnd('\\');
                if(File.Exists(Path.Combine(dir,"DawnOfWar4.exe"))&&File.Exists(Path.Combine(dir,"GameAssembly.dll")))found.Add(dir);
            }
        }
        if(found.Count!=1 && Interactive && ExplicitGame==null){
            Console.WriteLine("请将含 DawnOfWar4.exe 的文件夹拖到窗口里，按回车。");
            ExplicitGame=(Console.ReadLine()??"").Trim().Trim('"');
            if(ExplicitGame.Length>0){FindGame();return;}
        }
        Require(found.Count==1,13,"game_not_unique","未唯一定位游戏。请用 --game 指向含 DawnOfWar4.exe 的文件夹。");
        Game=found.First();Parent=Path.GetDirectoryName(Game);
        Require(!String.IsNullOrEmpty(Parent),19,"unsafe_path","不能以磁盘根目录作为游戏目录");
        Store=Combine(Parent,"DoW4-Coop-Backups");
        NoLink(Game);NoLink(Store);
        Require(!CI.Equals(Game,Here)&&!Within(Here,Game)&&!Within(Here,Store)&&!Within(Game,Here)&&!Within(Store,Here),19,"unsafe_path","请把整合包解压到游戏与备份目录之外");
        Report["gameDir"]=Game; Report["backupRoot"]=Store;
        Note("游戏目录  "+Game);
    }
    static void GameVersion(){
        foreach(var kv in M.game){
            string p=Combine(Game,kv.Key);NoLink(p);
            Require(Match(p,kv.Value),14,"wrong_game","游戏文件与 "+M.gameBuild+" 不同 "+kv.Key+"。请确认游戏版本、Steam 完整性和安装路径。");
        }
    }
    static void Closed(){
        foreach(var proc in Process.GetProcessesByName("DawnOfWar4"))using(proc){
            bool busy=true;
            try{busy=CI.Equals(Path.GetFullPath(proc.MainModule.FileName),Combine(Game,"DawnOfWar4.exe"));}
            catch(InvalidOperationException){busy=!proc.HasExited;}catch(System.ComponentModel.Win32Exception){}
            Require(!busy,12,"game_running","请正常退出游戏后再操作。工具不会关闭进程。");
        }
    }
    static void LoaderConflicts(){
        foreach(string entry in new[]{"MelonLoader","version.dll","dinput8.dll","doorstop.dll","winmm.dll","dxgi.dll","BepInExPack"}){
            string p=Under(Game,entry);
            if(Exists(p))throw new Stop(19,"loader_conflict","检测到可能冲突的加载器或代理 "+entry+"，已保留。请先确认归属与兼容性。");
        }
    }
    static string[] Present(){
        var entries=new List<string>();
        foreach(string k in Owned){
            string item=Under(Game,k);NoLink(item);
            if(!Exists(item))continue;
            Require(Directory.Exists(item)==(k=="BepInEx"||k=="dotnet"),19,"unsafe_path","现有路径类型异常 "+item);
            TreeSafe(item);entries.Add(k);
        }
        return entries.ToArray();
    }
    static bool Settings(string path){
        if(!File.Exists(path))return false;
        string section="";bool door=false,target=false,source=false,update=false;
        foreach(var raw in File.ReadLines(path)){
            string line=raw.Split('#',';')[0].Trim().Replace(" ","").Replace('\\','/').ToLowerInvariant();
            if(line.StartsWith("[")){section=line;continue;}
            if(section=="[general]"){
                if(line.StartsWith("enabled="))door=line=="enabled=true";
                if(line.StartsWith("target_assembly="))target=line=="target_assembly=bepinex/core/bepinex.unity.il2cpp.dll";
            }
            if(section=="[il2cpp]"){
                if(line.StartsWith("unitybaselibrariessource="))source=line=="unitybaselibrariessource=https://unity.bepinex.dev/libraries/{version}.zip" || line=="unitybaselibrariessource="+M.unity.name;
                if(line.StartsWith("updateinteropassemblies="))update=line=="updateinteropassemblies=true";
            }
        }
        return path.EndsWith(".ini",StringComparison.OrdinalIgnoreCase)?door&&target:source&&update;
    }
    static string UnityPath(string root){return Under(root,"BepInEx/unity-libs/"+M.unity.name);}
    static List<string> Difference(string root,bool staging){
        root=Long(root);
        var bad=new List<string>();
        var listed=new HashSet<string>(M.files.Keys,CI);
        foreach(var kv in M.files){
            string p=Actual(root,kv.Key);
            if(!File.Exists(p))bad.Add("缺少 "+kv.Key);
            else if(!staging&&(kv.Key==BepCfg||kv.Key=="doorstop_config.ini")){
                if(!Settings(p))bad.Add("加载器配置不同 "+kv.Key);
            } else if(!staging&&kv.Key==MapsCfg) {
                if(!MapSettings(p))bad.Add("地图配置不同 "+kv.Key);
            } else if(!Match(p,kv.Value))bad.Add("内容不同 "+kv.Key);
        }
        foreach(string part in new[]{"BepInEx/plugins","BepInEx/patchers","BepInEx/core","dotnet"}){
            string folder=Profile!=null&&part.StartsWith("BepInEx/")?Long(Profile):root;
            foreach(var path in Files(Under(folder,part))){
                var rel=path.Substring(folder.Length+1).Replace('\\','/');
                if(!listed.Contains(rel))bad.Add("额外文件 "+rel);
            }
        }
        if(!Match(UnityPath(Profile==null?root:Long(Profile)),M.unity.sha256))bad.Add("缺少或损坏的 Unity 基础库 "+M.unity.name);
        return bad;
    }
    static void CheckDifferences(List<string> bad,int code,string status){
        if(bad.Count==0)return;
        Report["differences"]=bad.ToArray();
        throw new Stop(code,status,"有 "+bad.Count+" 处差异\n"+string.Join("\n",bad.Take(12)));
    }
    static byte[] GetUnity(){
        string source=Library;
        if(source==null){
            foreach(string candidate in new[]{UnityPath(Game),Under(Here,M.unity.name)}){
                NoLink(candidate);
                if(Match(candidate,M.unity.sha256)){source=candidate;break;}
            }
        }
        byte[] raw=null;
        if(source!=null){
            NoLink(source);
            Require(File.Exists(source)&&new FileInfo(source).Length==M.unity.size,16,"library_missing","指定的 Unity 基础库不存在或大小不符。");
            raw=File.ReadAllBytes(source);
            Note("复用本地 Unity 基础库 "+M.unity.name);
        } else {
            Note("下载 Unity 基础库 "+M.unity.name+"，约 3 MB。");
            try {
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                var request=(HttpWebRequest)WebRequest.Create(M.unity.url);
                request.Timeout=45000;request.ReadWriteTimeout=45000;request.UserAgent="DoW4-Coop/"+M.version;
                using(var resp=(HttpWebResponse)request.GetResponse())
                using(var stream=resp.GetResponseStream())
                using(var output=new MemoryStream()){
                    Require(resp.ResponseUri.Scheme=="https",16,"library_missing","Unity 库地址必须使用 HTTPS。");
                    var buffer=new byte[32768];
                    int n;
                    while((n=stream.Read(buffer,0,buffer.Length))>0){
                        Require(output.Length+n<=M.unity.size,16,"library_missing","Unity 库大小异常。");
                        output.Write(buffer,0,n);
                    }
                    raw=output.ToArray();
                }
            }catch(Exception e){throw new Stop(16,"library_missing","下载失败。可将核验过的 "+M.unity.name+" 放到 Coop.exe 旁，或使用 --library 指定文件。地址 "+M.unity.url+"\n"+e.Message);}
        }
        Require(raw.Length==M.unity.size&&CI.Equals(Sha(raw),M.unity.sha256),16,"library_invalid","Unity 基础库 SHA-256 校验未通过，未切换安装。");
        return raw;
    }
    static void Maps(string root){
        var data=Load<Layout>(Under(Here,"data/map-recipes.json"));
        using(var source=new MemoryStream()){
            foreach(string k in data.@base){
                byte[] b=File.ReadAllBytes(Under(root,MapPrefix+k));
                source.Write(b,0,b.Length);
            }
            byte[] basis=source.ToArray();
            Require(Sha(basis)==data.baseSha256,15,"package_invalid","誓约高原预设校验失败");
            foreach(var map in data.maps){
                Require(map.name.StartsWith(MapPrefix+"maps/",StringComparison.Ordinal) && M.files[map.name]==map.sha256 && map.size>0 && map.size<=4194304,15,"package_invalid","地图条目异常");
                byte[] output=new byte[map.size];
                using(var buffer=new MemoryStream(Convert.FromBase64String(map.commands)))
                using(var decoder=new DeflateStream(buffer,CompressionMode.Decompress))
                using(var reader=new BinaryReader(decoder)){
                    int pos=0;
                    while(pos<map.size){
                        int step=reader.ReadInt32(),size=Math.Abs(step);
                        Require(size>0&&size<=map.size-pos,15,"package_invalid","地图长度异常");
                        if(step<0){
                            byte[] part=reader.ReadBytes(size);
                            Require(part.Length==size,15,"package_invalid","地图配方不完整");
                            Buffer.BlockCopy(part,0,output,pos,size);
                        } else {
                            int from=reader.ReadInt32();
                            Require(from>=0&&from<=basis.Length-size,15,"package_invalid","地图索引异常");
                            Buffer.BlockCopy(basis,from,output,pos,size);
                        }
                        pos+=size;
                    }
                    Require(decoder.ReadByte()==-1 && Sha(output)==map.sha256,15,"package_invalid","生成地图的摘要不符 "+map.name);
                }
                WriteNew(Under(root,map.name),output);
            }
        }
    }
    static void Stage(string root,byte[] library){
        root=Long(root);
        Directory.CreateDirectory(root);
        NoLink(root);
        var seen=new HashSet<string>(CI);
        using(var zip=ZipFile.OpenRead(Under(Here,"data/payload.zip"))){
            foreach(var e in zip.Entries){
                string name=e.FullName;
                Require(M.files.ContainsKey(name)&&seen.Add(name)&&Owned.Contains(name.Split('/')[0]),15,"package_invalid","清单外的文件 "+name);
                string path=Under(root,name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using(var from=e.Open())
                using(var to=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))from.CopyTo(to);
            }
        }
        Maps(root);
        Directory.CreateDirectory(Under(root,"BepInEx/patchers"));
        WriteNew(UnityPath(root),library);
        CheckDifferences(Difference(root,true),15,"staging_invalid");
    }
    const string MapsCfg="BepInEx/config/narfman0.dow4.custommaps.cfg";
    static string Profile;
    static bool MapSettings(string p) {
        bool diag=false,local=false,group=false;
        foreach(var line in File.ReadLines(p)) {
            var x=line.Split('#',';')[0].Trim().Replace(" ","").ToLowerInvariant();
            if(x.StartsWith("["))group=x=="[general]";
            if(!group)continue;
            if(x.StartsWith("diagnostics="))diag=x=="diagnostics=true";
            if(x.StartsWith("localizehook="))local=x=="localizehook=true";
        }
        return diag&&local;
    }
    // In isolated mode Steam supplies the original game, Doorstop and runtime.
    // Only the BepInEx root follows the explicit target assembly.
    static string Actual(string root,string rel) {
        return Under(Profile!=null&&rel.StartsWith("BepInEx/",StringComparison.OrdinalIgnoreCase)?Long(Profile):root,rel);
    }
    static string Observed() {
        var rows=new SortedDictionary<string,string>(StringComparer.Ordinal);
        rows["@version"]=M.version;
        rows["@build"]=M.gameBuild;
        foreach(var kv in M.game)rows[kv.Key]=Hash(Combine(Game,kv.Key));
        foreach(var kv in M.files){
            string f=Actual(Long(Game),kv.Key);
            // Only settings that affect the loader and map generation are shared.
            // BepInEx rewrites comments and local display/log options on first boot.
            if(kv.Key==BepCfg||kv.Key=="doorstop_config.ini"||kv.Key==MapsCfg){
                bool ok=kv.Key==MapsCfg?MapSettings(f):Settings(f);
                Require(ok,17,"profile_mismatch","配置发生变化 "+kv.Key);
                rows[kv.Key]="settings-v1";
            }else rows[kv.Key]=Hash(f);
        }
        foreach(var f in Baseline.required.Where(x=>!String.IsNullOrEmpty(x.identity))){
            string key=f.path.Replace('\\','/');
            rows[key]=AssemblyName.GetAssemblyName(Under(Profile??Game,key)).FullName;
        }
        foreach(var map in Baseline.maps)foreach(var f in map.files){
            string key=f.path.Replace('\\','/');
            rows[key]=Hash(Actual(Long(Game),key));
        }
        foreach(var lib in M.unity.files){
            string key="BepInEx/unity-libs/"+lib.Key;
            rows[key]=Hash(Actual(Long(Game),key));
        }
        rows["BepInEx/unity-libs/"+M.unity.name]=Hash(UnityPath(Long(Profile??Game)));
        Require(rows.Count==M.codeEntries,15,"package_invalid","核对项数量不符");
        var code=Sha(Utf8.GetBytes(String.Concat(rows.Select(kv=>kv.Key+"\t"+kv.Value+"\n")))).ToUpperInvariant();
        Report["observedCode"]=code;
        Report["codeEntries"]=rows.Count;
        Require(code==M.expectedCode,17,"profile_mismatch","本机实测核对码不匹配，请核对整合包版本和文件。");
        return code;
    }
    static int Verify(){
        if(Profile==null)Present();
        else {
            NoLink(Profile);
            Require(!CI.Equals(Game,Profile)&&!Within(Profile,Game)&&!Within(Game,Profile),19,"unsafe_path","独立目录须位于游戏外。");
            TreeSafe(Under(Profile,"BepInEx"));TreeSafe(Under(Game,"dotnet"));
            Report["isolatedProfile"]=Profile;
        }
        CheckDifferences(Difference(Game,false),17,"profile_mismatch");
        var pending=new List<string>();var bad=new List<string>();
        foreach(var f in Baseline.required.Where(x=>!string.IsNullOrEmpty(x.identity))){
            string p=Under(Profile??Game,f.path);
            if(!File.Exists(p)){pending.Add(f.path);continue;}
            try{if(!CI.Equals(AssemblyName.GetAssemblyName(p).FullName,f.identity))bad.Add("接口版本不同 "+f.path);}
            catch(BadImageFormatException){bad.Add("程序集无法读取 "+f.path);}
        }
        int maps=0;
        foreach(var map in Baseline.maps){
            bool ok=true;
            foreach(var f in map.files){
                string path=Under(Long(Profile??Game),f.path);
                if(!File.Exists(path)){pending.Add(f.path);ok=false;}
                else if(!Match(path,f.sha256)){bad.Add("地图不符 "+f.path);ok=false;}
            }
            if(ok)maps++;
        }
        Report["mapsPassed"]=maps;
        var libraries=Under(Profile??Game,"BepInEx/unity-libs");
        foreach(var kv in M.unity.files){
            string p=Under(libraries,kv.Key);
            if(!File.Exists(p))pending.Add("unity-libs/"+kv.Key);
            else if(!Match(p,kv.Value))bad.Add("Unity 库不符 "+kv.Key);
        }
        foreach(var p in Files(libraries)){
            if(p.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)&&!M.unity.files.ContainsKey(Path.GetFileName(p)))bad.Add("其他 Unity 基础库 "+Path.GetFileName(p));
        }
        CheckDifferences(bad,17,"profile_mismatch");
        if(pending.Count>0){
            Report["missingGenerated"]=pending.ToArray();
            throw new Stop(10,"needs_game_start","安装文件齐全，首启生成项还缺 "+pending.Count+" 个。请从 Steam 启动到主菜单，正常退出，再执行 verify。已完成首启仍缺失时请检查 BepInEx/LogOutput.log。");
        }
        string observed=Observed();
        Report["code"]=observed;
        Note("本机核对通过。"+M.versions.Count+" 个插件 DLL，"+maps+" / "+M.maps.Length+" 张地图，加载器和依赖均已核验。");
        Note("本机完整联机核对码\n"+observed);
        if(Peer!=null){
            Report["peerMatch"]=Peer==observed;
            Require(Peer==observed,18,"peer_mismatch","对方的完整核对码不同，请先统一整合包与插件。");
            Note("好友提供的核对码与本机相同。");
        }
        Note("仅供私人遭遇战。此码不用于加入房间，文件一致不能保证实战同步。");
        return Finish(0,"verified");
    }
    static string NewId(){return DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",System.Globalization.CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N").Substring(0,10);}
    static bool Agree(string prompt){
        if(!Interactive)return false;
        Console.WriteLine(prompt+" 输入 Y 继续，其他输入取消。");
        return CI.Equals((Console.ReadLine()??"").Trim(),"Y");
    }
    static void MoveOne(string src,string dst,string rel){
        Require(Owned.Contains(rel),19,"unsafe_path","不是可管理的组件 "+rel);
        var a=Under(src,rel);var b=Under(dst,rel);
        NoLink(a);NoLink(b);
        Require(Exists(a)&&!Exists(b),19,"state_changed","目录状态发生变化，停止切换 "+rel);
        if(Directory.Exists(a))Directory.Move(a,b);else File.Move(a,b);
    }
    // Source and destination directories are on the same drive. The game executable and original game data are never moved.
    static void Exchange(string toSave,string fromLoad,string[] first,string[] second,Action check){
        var saved=new Stack<string>();var loaded=new Stack<string>();
        Directory.CreateDirectory(toSave);NoLink(toSave);NoLink(fromLoad);Closed();
        try {
            foreach(string k in first){MoveOne(Game,toSave,k);saved.Push(k);}
            foreach(string k in second){MoveOne(fromLoad,Game,k);loaded.Push(k);}
            check();
        }catch(Exception e){
            try{
                foreach(string k in loaded)MoveOne(Game,fromLoad,k);
                foreach(string k in saved)MoveOne(toSave,Game,k);
            }catch(Exception back){
                throw new Stop(20,"manual_recovery","切换中断，自动恢复未完成。请勿启动游戏。保留目录 "+toSave+" 与 "+fromLoad+" 并查看 receipt.json。\n"+e.Message+"\n"+back.Message);
            }
            throw new Stop(20,"transaction_reverted","切换未完成，已恢复原目录。\n"+e.Message);
        }
    }
    static string CurrentMarker(){
        string file=Under(Game,Marker);
        NoLink(file);
        if(!File.Exists(file))return null;
        Require(new FileInfo(file).Length<=100,19,"invalid_marker","安装标记异常，请先核查");
        string id=File.ReadAllText(file,Utf8).Trim();
        Require(Regex.IsMatch(id,"^[0-9]{8}-[0-9]{6}-[a-f0-9]{10}$"),19,"invalid_marker","安装标记格式异常");
        return id;
    }
    static void NonStock(){
        foreach(string s in new[]{"winhttp.dll","doorstop_config.ini",".doorstop_version"})
            if(File.Exists(Under(Game,s))&&!File.Exists(Under(Game,"BepInEx/core/BepInEx.Unity.IL2CPP.dll")))
                throw new Stop(19,"loader_conflict","检测到来源不明确的 "+s+"。请先确认是否安装了其他加载器。");
    }
    static int InstallOrPlan(){
        var before=Present();
        NonStock();
        bool current=before.Length==Owned.Length && Difference(Game,false).Count==0;
        string marker=CurrentMarker();
        Report["existingEntries"]=before;
        Report["currentFilesMatch"]=current;
        Report["requiresReplace"]=before.Length!=0&&!current;
        if(marker!=null)Report["activeBackup"]=marker;
        if(Library!=null){
            NoLink(Library);
            Require(Match(Library,M.unity.sha256),16,"library_invalid","指定的 Unity 基础库不存在或 SHA-256 不符。");
        }
        string from=Library??(Match(UnityPath(Game),M.unity.sha256)?UnityPath(Game):Under(Here,M.unity.name));
        Report["librarySource"]=Match(from,M.unity.sha256)?from:M.unity.url;
        if(Mode=="plan"){
            Note("只读计划。现有组件 "+(before.Length==0?"无":string.Join(", ",before)));
            if(current)Note("现有安装文件与此版一致。请用 verify 确认首启生成项和联机码。");
            else if(before.Length>0)Note("更新时将整套备份现有组件，包括旧插件、配置和缓存。备份位置 "+Store);
            else Note("计划为纯净游戏安装完整加载器、单位和地图。");
            return Finish(0,"planned");
        }
        Closed();
        if(current&&!Replace){
            Note("文件版本已对齐，无须重复安装。");
            if(marker!=null)Report["backupId"]=marker;
            return Verify();
        }
        if(before.Length!=0&&!Replace){
            Note("本次更新会将整个旧 BepInEx 目录（包括个人配置、非整合包插件）、dotnet 和入口文件移到独立备份，原版游戏与存档不变。");
            Note("将备份 "+string.Join(", ",before)+"\n备份目录 "+Store);
            Require(Agree("确认备份并切换到联机专用版吗？"),11,"replace_confirmation","未改动游戏。确认后用 install --replace 执行备份切换。");
        }
        long free=new DriveInfo(Path.GetPathRoot(Game)).AvailableFreeSpace;
        Require(free>=1073741824L,19,"not_enough_space","请在游戏盘保留至少 1 GiB 空间以生成安装文件和游戏接口。");
        byte[] lib=GetUnity();
        string id=NewId();string folder=Under(Store,id);
        Report["backupId"]=id;Report["backupDir"]=folder;
        Require(!Exists(folder),19,"state_changed","备份目录已存在");
        string next=Under(folder,"staged"),prev=Under(folder,"before");
        Directory.CreateDirectory(folder);NoLink(folder);
        Note("正在独立目录准备并核对安装文件。");
        Stage(next,lib);
        WriteNew(Under(next,Marker),Utf8.GetBytes(id));
        var receipt=new Receipt{id=id,game=Game,profile=ReleasePin.Hash,version=M.version,previous=before};
        WriteNew(Under(folder,"receipt.json"),Utf8.GetBytes(Json.Serialize(receipt)));
        GameVersion();LoaderConflicts();
        Require(before.SequenceEqual(Present(),CI)&&marker==CurrentMarker(),19,"state_changed","原目录已变化，未切换。");
        Exchange(prev,next,before,Owned,()=>{
            CheckDifferences(Difference(Game,true),17,"profile_mismatch");
            Require(CurrentMarker()==id,19,"state_changed","安装标记未写入");
            WriteNew(Under(folder,"installed.ok"),Utf8.GetBytes(id));
        });
        Report["installed"]=true;
        Note("安装文件已逐项核对。回退编号 "+id+"\n备份目录 "+folder);
        Note("第一次启动需要等待。请从 Steam 打开游戏，进入主菜单后正常退出，再运行 02 联机核对。");
        return Finish(10,"needs_game_start");
    }
    static int Rollback(){
        Closed();var active=CurrentMarker();
        Require(active!=null,19,"no_backup","未发现本工具的活动安装标记，未改动游戏。");
        Require(BackupId==null||BackupId==active,19,"backup_mismatch","只能回退当前一次安装。活动编号 "+active);
        string folder=Under(Store,active);NoLink(folder);
        var record=Under(folder,"receipt.json");NoLink(record);
        Require(File.Exists(record)&&File.Exists(Under(folder,"installed.ok"))&&!File.Exists(Under(folder,"restored.ok")),19,"no_backup","找不到完整的活动安装记录。");
        var rc=Load<Receipt>(record);
        Require(rc.game!=null&&CI.Equals(rc.game,Game)&&rc.id==active&&rc.profile==ReleasePin.Hash&&rc.version==M.version&&rc.previous!=null&&rc.previous.Distinct(CI).Count()==rc.previous.Length&&rc.previous.All(x=>Owned.Contains(x)),19,"backup_mismatch","请用创建此备份的同版整合包回退，勿跨游戏目录使用。");
        var prev=Under(folder,"before");
        TreeSafe(prev);
        Require(Directory.Exists(prev)&&new HashSet<string>(Directory.EnumerateFileSystemEntries(prev).Select(Path.GetFileName),CI).SetEquals(rc.previous),19,"backup_mismatch","备份项目不完整或已有变化，未执行回退。");
        var now=Present();
        Require(now.Contains("BepInEx"),19,"backup_mismatch","找不到当前安装");
        if(Interactive)Require(Agree("将保留当前模组目录并恢复安装前状态。编号 "+active+"。是否确认？"),11,"cancelled","已取消。");
        var parked=Under(folder,"replaced-"+NewId());
        Report["backupId"]=active;Report["parkedDir"]=parked;
        Require(!Exists(parked),19,"backup_mismatch","退回目录冲突");
        Exchange(parked,prev,now,rc.previous,()=>{
            Require(new HashSet<string>(Present(),CI).SetEquals(rc.previous),19,"restore_failed","回退检查不通过");
            WriteNew(Under(folder,"restored.ok"),Utf8.GetBytes(active));
        });
        Note("已恢复安装前的目录。换下来的文件保留在 "+parked);
        return Finish(0,"rolled_back");
    }
    static int Finish(int code,string status){
        Report["exitCode"]=code;Report["status"]=status;Report["ready"]=(status=="verified");
        Report["version"]=ReleasePin.Version;Report["command"]=Mode;Report["messages"]=Notes;
        if(Machine)Console.WriteLine(Json.Serialize(Report));
        return code;
    }
    static int Execute(string[] args){
        ReadArgs(args);
        if(Mode=="help"){
            Note("Coop.exe inspect | plan | install | verify | rollback\n--game 游戏目录  --json 输出单个 JSON 对象\ninstall 可选 --replace、--library ZIP，verify 可选 --peer 完整核对码、--profile 独立目录，rollback 可选 --backup 编号。\n返回 10 表示等待游戏首次生成文件，只有 verify 显示 verified 才算对码通过。");
            return Finish(0,"help");
        }
        Package();
        if(Mode=="inspect")return Finish(0,"package_valid");
        FindGame();
        string lockName="Local\\DoW4Coop-"+Sha(Utf8.GetBytes(Game.ToUpperInvariant())).Substring(0,24);
        using(var gate=new Mutex(false,lockName)){
            bool held=false;
            try{
                try{held=gate.WaitOne(0);}catch(AbandonedMutexException){held=true;}
                Require(held,19,"busy","同一游戏目录已有整合包工具在运行。");
                if(Mode=="rollback")return Rollback();
                GameVersion();LoaderConflicts();
                if(Mode=="verify")return Verify();
                return InstallOrPlan();
            }finally{if(held)gate.ReleaseMutex();}
        }
    }
    public static int Main(string[] args){
        AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
        AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
        Console.OutputEncoding=Utf8;
        try {return Execute(args);}
        catch(Stop e){Note(e.Message);return Finish(e.Number,e.Status);}
        catch(Exception e){Note("未完成。请检查目录、剩余空间和文件权限。\n"+e.GetBaseException().Message);return Finish(20,"error");}
    }
}
