// Calls only the actual pack discovery method offline. Deserialization into
// IL2CPP native objects is deliberately left to the engine at startup.
using System;
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
class Check {
    const BindingFlags Static=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
    const BindingFlags Instance=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static void Verify(bool valid,string why) {if(!valid)throw new Exception(why);}
    static void Main(string[] args){
        string b=Path.GetFullPath(args[0]);
        string dir=Path.Combine(b,"plugins","DoW4CustomMaps");
        string maps=Path.Combine(dir,"maps");
        string scratch=Directory.CreateDirectory(Path.Combine(Path.GetFullPath(args[1]),"discovery")).FullName;
        Directory.SetCurrentDirectory(scratch);
        AppDomain.CurrentDomain.AssemblyResolve+=(_,e)=>{
            var key=new AssemblyName(e.Name).Name!;
            if(Path.GetFileName(key)!=key||key.EndsWith(".resources"))return null;
            foreach(var d in new[]{"core","interop"}){
                string p=Path.Combine(b,d,key+".dll");
                if(File.Exists(p))return Assembly.LoadFrom(p);
            }
            return null;
        };
        var a=Assembly.LoadFrom(Path.Combine(dir,"DoW4CustomMaps.dll"));
        var mt=a.GetType("DoW4CustomMaps.Maps",true)!;
        mt.GetMethod("Discover",Static)!.Invoke(null,new object[]{maps});
        var all=(IDictionary)mt.GetField("All",Static)!.GetValue(null)!;
        var files=(IDictionary)mt.GetField("Files",Static)!.GetValue(null)!;
        var target="Highlands_PrismSite_Custom_PrimarchTrial";
        Verify(all.Contains(target),"Trial missing");
        object m=all[target]!;
        string Get(string name)=>(string)m.GetType().GetField(name,Instance)!.GetValue(m)!;
        Verify(Get("Id")==target,"id mismatch");
        Verify(Get("ArtSource")=="Highlands_PrismSite_WaveDefense_01","key art");
        foreach(var label in new[]{"Scenario","Battlefield","BattlePlan"}){
            var raw=Get(label+"Json");
            var found=JsonDocument.Parse(raw).RootElement;
            Verify(found.GetProperty("Identifier").GetString()==target,label);
            var file=Path.Combine(maps,target,label.ToLowerInvariant()+".json");
            Verify(File.ReadAllText(file)==raw,"changed JSON");
        }
        Verify(files.Keys.Cast<string>().Any(f=>f.Contains("HL_PS_PT_3H_BP_01",StringComparison.OrdinalIgnoreCase)),"HQ template missing");
        Verify(all.Contains("Highlands_PrismSite_Custom_Defense4P20W"),"Original defense no longer discoverable");
        Console.WriteLine($"PASS real DoW4CustomMaps.Discover / {all.Count} folder maps / {files.Count} config objects / {Get("Title")} / {Get("ArtSource")}");
        Console.WriteLine(string.Join(" ",files.Keys.Cast<string>().Where(n=>n.Contains("HL_PS_PT",StringComparison.OrdinalIgnoreCase))));
    }
}