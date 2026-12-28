using System.Text.Json;
using CoopGateCompat;
var manifest=JsonDocument.Parse(File.ReadAllText("../../dist/checks.json"));
var maps=manifest.RootElement.GetProperty("maps").EnumerateArray().Select(m=>m.GetProperty("id").GetString()).ToList();
maps.Add("DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01");
void Verify(bool condition,string scene){
 if(!condition)throw new InvalidOperationException(scene);
}
foreach(string map in maps){
 Verify(Policy.Allowed(map,map,9,false),map);
 foreach(int modes in new[]{10,11}){
  Verify(Policy.Lobby(map,modes,true,false,true),map);
  Verify(!Policy.Lobby(map,modes,true,true,true),map);
  Verify(!Policy.Lobby(map,modes,true,false,false),map);
  Verify(!Policy.Lobby(map,modes,false,false,true),map);
  Verify(!Policy.Allowed(map,map,modes,true),map);
  Verify(!Policy.Allowed(map,map,modes,false),map);
  Verify(!Policy.Allowed(map,map,modes,true,"other"),map);
  Verify(!Policy.Allowed(map,"other",modes,true,map),map);
  Verify(Policy.Allowed(map,map,modes,true,map),map);
 }
 foreach(int modes in new[]{0,1,2,3,4,5,6,7,8,12,13,14,15,16,17,18,19,32,64,128})
  Verify(!Policy.Allowed(map,map,modes,false,map),map);
 Verify(!Policy.Allowed(map,map,9,true),map);
}
Console.WriteLine($"PASS offline admission rules for {maps.Count} scenarios, network flags, wrong lobbies, ranked and mismatched map IDs");
