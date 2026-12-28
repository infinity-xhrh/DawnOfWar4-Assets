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
  for(int flags=0;flags<16;flags++){
   bool multiplayer=(flags&1)!=0, ranked=(flags&2)!=0, hosted=(flags&4)!=0, isPrivate=(flags&8)!=0;
   Verify(Policy.Lobby(map,modes,multiplayer,ranked,hosted,isPrivate)==(flags==13),map+" lobby "+flags);
  }
  Verify(!Policy.Allowed(map,map,modes,true),map);
  Verify(!Policy.Allowed(map,map,modes,false),map);
  Verify(!Policy.Allowed(map,map,modes,true,"other"),map);
  Verify(!Policy.Allowed(map,"other",modes,true,map),map);
  Verify(Policy.Allowed(map,map,modes,true,map),map);
 }
 foreach(int modes in new[]{0,1,2,3,4,5,6,7,8,12,13,14,15,16,17,18,19,32,64,128})
  Verify(!Policy.Allowed(map,map,modes,false,map),map);
 Verify(!Policy.Allowed(map,map,9,true),map);
 Verify(!Policy.Allowed(null,null,9,false),map);
 Verify(!Policy.Allowed(map,"",9,false),map);
 Verify(!Policy.Lobby(map,9,true,false,true,true),map);
 Verify(!Policy.Lobby(" ",11,true,false,true,true),map);
}
Console.WriteLine($"PASS offline admission rules for {maps.Count} scenarios, {maps.Count*32} room combinations, network flags and mismatched map IDs");
