using System;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.Serialization;
using S=KingArt.BattleLib.Util.BattleSerializationUtil;
using F=KingArt.GameCore.Utils.FileUtil;
using Newtonsoft.Json;
[BepInPlugin("local.dow4.defense.read","Local defense layout","1.0.0")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class DefenseRead : BasePlugin {
 const string id="Highlands_PrismSite_WaveDefense_01";
 static readonly string dir=Path.Combine(Paths.BepInExRootPath,"CoopPlateau","7153.120364");
 static bool ran;
 static void Msg(string txt)=>File.AppendAllText(Path.Combine(dir,"inspect.txt"),txt+"\n");
 static void Save(string folder,string tag,Il2CppSystem.Object obj){
    if(obj==null) throw new InvalidDataException(tag);
    var text=JsonConvert.SerializeObject(obj,S.SerializerSettings);
    File.WriteAllText(Path.Combine(folder,tag+".json"),text); Msg(tag+" "+text.Length);
 }
 static void Done(ConfigService __instance){
   if(ran)return; ran=true;
   try{
     Save(dir,"scenario",S.LoadScenarioConfig(id,true,false));
     Save(dir,"battlefield",S.LoadBattlefieldConfig(id,true,false));
     Save(dir,"battleplan",S.LoadBattlePlanConfig(id));
     var raw=F.ReadAllText(@"\\config\ScriptingTemplates\BaseTemplates\HL_PS_WD_01_BP_Template_01.json");
     if(string.IsNullOrWhiteSpace(raw)) throw new InvalidDataException("empty template");
     File.WriteAllText(Path.Combine(dir,"basetemplate.json"),raw);
     File.WriteAllText(Path.Combine(dir,"ready.txt"),id);
     Msg("complete");
   }catch(Exception ex){Msg(ex.ToString());}
 }
 public override void Load(){
   if(!File.ReadAllText(Path.Combine(Paths.GameRootPath,"..","version.txt")).StartsWith("7153.120364.",StringComparison.Ordinal) || File.Exists(Path.Combine(dir,"ready.txt"))) return;
   Directory.CreateDirectory(dir); Msg("install");
   new Harmony("local.dow4.defense.read").Patch(AccessTools.Method(typeof(ConfigService),"InitAvailableScenarios"),postfix:new HarmonyMethod(typeof(DefenseRead),"Done"));
 }
}
